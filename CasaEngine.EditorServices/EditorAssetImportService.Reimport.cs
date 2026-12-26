using CasaEngine.Core.Serialization;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.Import;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CasaEngine.EditorServices;

public static partial class EditorAssetImportService
{
    /// <summary>
    /// Computes the reimport of a static model from <paramref name="originalPath"/>, without writing anything (ADR-0514). The model
    /// keeps its files and asset ids; a material, a choice of material or an image the author changed is kept, and so is every file
    /// the source no longer has. Null, with the reason in <paramref name="error"/>, when nothing can be reimported.
    /// </summary>
    /// <param name="sourceCopyId">The asset of the copy of the source in the project.</param>
    /// <param name="originalPath">The file to read; it may be that copy.</param>
    public static ModelReimportPlan? PlanStaticModelReimport(Guid sourceCopyId, string originalPath, out string? error,
        ILegacyMaterialImportProfile? legacyMaterialImportProfile = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(originalPath);
        try
        {
            return ComputeStaticModelReimport(sourceCopyId, originalPath, out error, legacyMaterialImportProfile);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            error = NotReimported(originalPath, exception);
            return null;
        }
    }

    // A file of the project or of the source can hold anything: whatever fails, nothing was written and the author reads why.
    private static string NotReimported(string originalPath, Exception exception)
    {
        Logs.WriteException(exception);
        return $"'{Path.GetFileName(originalPath)}' is not reimported: {exception.Message}";
    }

    private static ModelReimportPlan? ComputeStaticModelReimport(Guid sourceCopyId, string originalPath, out string? error,
        ILegacyMaterialImportProfile? legacyMaterialImportProfile)
    {
        LastModelImportRefusal = null;
        LastModelImportWarning = null;
        error = null;

        if (!TryOpenReimport(sourceCopyId, originalPath, out var context, out error))
        {
            return null;
        }

        var (projectDirectory, source, copyPath, record, _, fileName, _) = context!;
        var modelEntry = record == null
            ? AssetCatalog.GetByFileName(GetRelativeProjectPath(Path.ChangeExtension(copyPath, Constants.FileNameExtensions.StaticModel)))
            : record.Products.Where(product => product.Role == ImportedProductRole.StaticModel)
                .Select(product => AssetCatalog.Get(product.AssetId))
                .FirstOrDefault(entry => entry != null);
        if (modelEntry == null || !File.Exists(Path.Combine(projectDirectory, modelEntry.FileName)))
        {
            error = $"'{fileName}' is not reimported: the static model of '{source.FileName}' cannot be found.";
            return null;
        }

        if (record == null && (error = WhyTheModelIsAGuess(context!, modelEntry)) != null)
        {
            return null;
        }

        if (RefuseModelImport(originalPath, GltfExternalFiles.FindBroken(originalPath)))
        {
            error = LastModelImportRefusal;
            return null;
        }

        var readErrors = new List<string>();
        var missingTextures = new List<string>();
        var riggedModel = ReadModelForImport(originalPath, out string? temporaryGlbPath, out string readFilePath, readErrors,
            missingTextures);
        try
        {
            if (riggedModel != null && RefuseModelImport(originalPath, MissingFilesBeside(originalPath, missingTextures)))
            {
                error = LastModelImportRefusal;
                return null;
            }

            if (riggedModel == null)
            {
                RefuseUnreadModel(originalPath, readFilePath, readErrors);
                error = LastModelImportRefusal;
                return null;
            }

            if (IsRig(riggedModel))
            {
                RefuseModelImport(originalPath, ["it now has a skeleton or an animation, and a static model cannot become a rigged one"]);
                error = LastModelImportRefusal;
                return null;
            }

            var result = ConvertOrRefuse(riggedModel, originalPath, readFilePath, legacyMaterialImportProfile);
            if (result == null)
            {
                error = LastModelImportRefusal;
                return null;
            }

            return new StaticModelReimport(context!, modelEntry, result)
                .Plan(originalPath, LastModelImportWarning);
        }
        finally
        {
            riggedModel?.Dispose();
            if (temporaryGlbPath != null)
            {
                TryDeleteFile(temporaryGlbPath);
            }
        }
    }

    private sealed record ReimportContext(string ProjectDirectory, AssetInfo Source, string CopyPath, ImportSourceRecord? Record,
        IReadOnlyList<ImportSourceRecord> Records, string FileName, int NextSlotFloor);

    // What both kinds of reimport need before they read the source.
    private static bool TryOpenReimport(Guid sourceCopyId, string originalPath, out ReimportContext? context, out string? error)
    {
        context = null;
        error = null;
        string projectDirectory = EngineEnvironment.ProjectPath
            ?? throw new InvalidOperationException("Project path is not configured.");
        var source = AssetCatalog.Get(sourceCopyId);
        if (source == null)
        {
            error = "The source of the model has no catalog entry.";
            return false;
        }

        string copyPath = Path.Combine(projectDirectory, source.FileName);
        string fileName = Path.GetFileName(originalPath);
        if (!File.Exists(originalPath))
        {
            error = $"'{fileName}' is not reimported: the file does not exist.";
            return false;
        }

        // The copy takes the bytes of the source and keeps its name.
        if (!string.Equals(Path.GetExtension(originalPath), Path.GetExtension(copyPath), StringComparison.OrdinalIgnoreCase))
        {
            error = $"'{fileName}' is not reimported: its extension differs from the one of '{source.FileName}' in the project.";
            return false;
        }

        if (!ImportSourceStore.TryLoadRecords(projectDirectory, out var records, out string? recordError))
        {
            error = $"'{fileName}' is not reimported. {recordError}";
            return false;
        }

        var record = records.FirstOrDefault(candidate => candidate.SourceId == sourceCopyId);
        // A record without products only reserves numbers: an import that was stopped left it.
        context = new ReimportContext(projectDirectory, source, copyPath, record?.Products.Count > 0 ? record : null, records, fileName,
            record?.NextSlotIndex ?? 0);
        return true;
    }

    // Without a record, the model is found by its name: another source may have made it. Null when no other one can have.
    private static string? WhyTheModelIsAGuess(ReimportContext context, AssetInfo model)
    {
        var holder = context.Records.FirstOrDefault(other => other.Products.Any(product => product.AssetId == model.Id
            && product.Role is ImportedProductRole.StaticModel or ImportedProductRole.Model));
        if (holder != null)
        {
            return $"'{context.FileName}' is not reimported: '{model.FileName}' was made by '{AssetCatalog.Get(holder.SourceId)?.FileName ?? holder.SourceId.ToString()}'.";
        }

        string modelPath = Path.Combine(context.ProjectDirectory, model.FileName);
        var geometry = Guid.TryParse((string?)JsonHelper.ParseObject(File.ReadAllText(modelPath))["geometry_asset_id"], out var geometryId)
            ? AssetCatalog.Get(geometryId)
            : null;
        // The .glb geometry is left out only when it is proven to be the conversion of this source: it may be a source of the
        // author. A .glb packed from a .gltf carries no mark, only the Assimp conversion of the other formats does.
        string? converted = geometry != null && string.Equals(Path.GetExtension(geometry.FileName), ".glb", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(Path.GetExtension(context.CopyPath), ".gltf", StringComparison.OrdinalIgnoreCase)
            && context.Records.All(other => other.SourceId != geometry.Id)
            && IsAssimpConversion(Path.Combine(context.ProjectDirectory, geometry.FileName))
            ? Path.Combine(context.ProjectDirectory, geometry.FileName)
            : null;
        var others = Directory.EnumerateFiles(Path.GetDirectoryName(context.CopyPath)!)
            .Where(path => !IsSameFullPath(path, context.CopyPath)
                && string.Equals(Path.GetFileNameWithoutExtension(path), Path.GetFileNameWithoutExtension(context.CopyPath), StringComparison.OrdinalIgnoreCase)
                && IsModelSource(path)
                && (converted == null || !IsSameFullPath(path, converted)))
            // A source with a record of its own says what it made, and this model is not part of it. The .glb the model reads
            // is named all the same: a reimport would write over it.
            .Where(path => AssetCatalog.GetByFileName(Path.GetRelativePath(context.ProjectDirectory, path)) is not { } entry
                || IsGlbGeometry(entry)
                || context.Records.All(other => other.SourceId != entry.Id))
            .Select(path => $"'{Path.GetFileName(path)}'")
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return others.Count == 0
            ? null
            : $"'{context.FileName}' is not reimported: nothing says which source made '{model.FileName}', and {string.Join(", ", others)} may have too. Import '{context.FileName}' again to make a new model.";

        bool IsGlbGeometry(AssetInfo entry)
            => entry.Id == geometry?.Id && string.Equals(Path.GetExtension(entry.FileName), ".glb", StringComparison.OrdinalIgnoreCase);
    }

    // Whether the JSON chunk of the .glb names Assimp as its generator. False for a file that cannot be read as a .glb.
    private static bool IsAssimpConversion(string glbPath)
    {
        try
        {
            using var reader = new BinaryReader(File.OpenRead(glbPath));
            if (reader.ReadUInt32() != 0x46546C67) // "glTF"
            {
                return false;
            }

            reader.ReadUInt64(); // version and total length
            int length = reader.ReadInt32();
            if (reader.ReadUInt32() != 0x4E4F534A || length < 0 || length > reader.BaseStream.Length - reader.BaseStream.Position) // "JSON"
            {
                return false;
            }

            return JsonHelper.ParseObject(Encoding.UTF8.GetString(reader.ReadBytes(length)))["asset"] is JObject asset
                && ((string?)asset["generator"])?.StartsWith("Open Asset Import Library", StringComparison.Ordinal) == true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }

    // A first import makes do with a placeholder or a plain material; a reimport would put it in place of what is there.
    private static List<string> MissingFilesBeside(string originalPath, IEnumerable<string> missingTextures)
    {
        var missing = missingTextures.Distinct().Select(texture => $"the texture '{texture}' cannot be found").ToList();
        if (string.Equals(Path.GetExtension(originalPath), ".obj", StringComparison.OrdinalIgnoreCase))
        {
            missing.AddRange(MissingMaterialLibraries(originalPath).Select(name => $"the material file '{name}' cannot be found"));
        }

        return missing;
    }

    // As Assimp reads an .obj: "mtllib" in lower case at the start of the line, then the rest of the line as one file name,
    // and the .mtl with the name of the .obj when that file cannot be opened.
    private static IEnumerable<string> MissingMaterialLibraries(string objPath)
    {
        string directory = Path.GetDirectoryName(Path.GetFullPath(objPath))!;
        if (File.Exists(Path.ChangeExtension(objPath, ".mtl")))
        {
            yield break;
        }

        foreach (var line in File.ReadLines(objPath))
        {
            if (line.Length < 8 || !line.StartsWith("mtllib", StringComparison.Ordinal) || line[6] is not (' ' or '\t'))
            {
                continue;
            }

            string name = line[7..].TrimStart(' ', '\t');
            // Several libraries on one line are not read by Assimp: nothing is lost while each of them is there.
            if (name.Length > 0 && !File.Exists(Path.Combine(directory, name))
                && !name.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).All(word => File.Exists(Path.Combine(directory, word))))
            {
                yield return name.TrimEnd();
            }
        }
    }

    // A texture a material of the source uses.
    private sealed record SourceTexture(int MaterialIndex, string Property, string Path, bool IsCube);

    private sealed record Slot(int Index, Guid MaterialId);

    // What a reimport plans, whatever the kind of model. Nothing here writes.
    private abstract class ModelReimport
    {
        protected readonly string _projectDirectory;
        protected readonly AssetInfo _source;
        protected readonly string _copyPath;
        protected readonly ImportSourceRecord? _record;
        protected readonly int _nextSlotFloor;
        protected readonly string _directory;
        protected readonly string _baseName;

        // The assets another source also produced: never written over, a reimport must not guess whose they are.
        protected readonly HashSet<Guid> _sharedIds;

        protected readonly Dictionary<string, FileContent> _files = new(StringComparer.OrdinalIgnoreCase);
        protected readonly List<AssetInfo> _added = new();
        protected readonly HashSet<string> _reserved = new(StringComparer.OrdinalIgnoreCase);
        protected readonly List<ImportSourceProduct> _products = new();
        protected readonly ModelReimportReport _report = new();
        protected readonly HashSet<Guid> _claimed = new();

        protected ModelReimport(ReimportContext context)
        {
            _projectDirectory = context.ProjectDirectory;
            _source = context.Source;
            _copyPath = context.CopyPath;
            _record = context.Record;
            _nextSlotFloor = context.NextSlotFloor;
            _directory = Path.GetDirectoryName(_copyPath)!;
            _baseName = Path.GetFileNameWithoutExtension(_copyPath);
            _sharedIds = context.Records.Where(other => other.SourceId != _source.Id)
                .SelectMany(other => other.Products)
                .Where(product => product.Role != ImportedProductRole.Part)
                .Select(product => product.AssetId)
                .ToHashSet();
        }

        // What the source no longer has stays, and so does what is remembered of it.
        protected void KeepAbsentProducts()
        {
            var present = _products.Select(product => product.AssetId).ToHashSet();
            foreach (var product in _record?.Products ?? [])
            {
                if (product.Role == ImportedProductRole.Part || present.Contains(product.AssetId) || _claimed.Contains(product.AssetId)
                    || AssetCatalog.Get(product.AssetId) is not { } entry)
                {
                    continue;
                }

                _products.Add(product);
                _report.Unused.Add(entry.FileName);
            }
        }

        // ---- files ----

        // Whether the record says the import made the file of this asset.
        protected bool Made(Guid assetId) => _record?.Products.Any(product => product.AssetId == assetId && product.Created) == true;

        // For a file that is the model itself: without a record nothing says who made it, and it is taken for the import's.
        protected bool IsOwnFile(Guid assetId) => _record == null || Made(assetId);

        protected void NoteLeftAlone(AssetInfo made, AssetInfo left)
        {
            // It leaves this record: the new one takes its place.
            _claimed.Add(left.Id);
            _report.Notes.Add($"'{made.FileName}' was created: '{left.FileName}' is used by another imported model or was not made by this import, and is left as it is.");
        }

        // A file of the model: written in place when it holds that already or may be written over, else a new one. The model
        // itself is what worlds use: only who made it counts, not who else reads it.
        protected (AssetInfo Target, byte[] Content, bool Created) PlanDocument(AssetInfo? entry, string newPath,
            Func<AssetInfo, byte[]> build, bool isTheModel = false)
        {
            if (entry != null)
            {
                string path = FullPath(entry);
                byte[] current = build(entry);
                bool exists = File.Exists(path);
                bool own = IsOwnFile(entry.Id);
                if (!exists || SameContent(path, current) || own && (isTheModel || !_sharedIds.Contains(entry.Id)))
                {
                    Write(path, current);
                    return (entry, current, own || !exists);
                }
            }

            var target = Adopt(newPath, Path.GetFileNameWithoutExtension!, build, out var content);
            if (target == null)
            {
                string freePath = FreePath(newPath);
                target = Register(freePath, Path.GetFileNameWithoutExtension(freePath));
                content = build(target);
                Write(freePath, content);
                _report.Added.Add(target.FileName);
            }

            if (entry != null)
            {
                NoteLeftAlone(target, entry);
                if (isTheModel)
                {
                    _report.Notes.Add($"The worlds that use '{entry.FileName}' still show it, not '{target.FileName}'.");
                }
            }

            return (target, content, true);
        }

        // A file a stopped reimport wrote and did not catalog holds its id: it takes it back instead of being doubled. Only a
        // file that holds exactly what the import writes under that id is taken.
        protected AssetInfo? Adopt(string firstPath, Func<string, string> nameOf, Func<AssetInfo, byte[]> build, out byte[] content)
        {
            foreach (var path in Candidates(firstPath))
            {
                if (TryReadUncataloged(path, "id") is not { } id)
                {
                    continue;
                }

                var entry = Entry(id, path, nameOf(path));
                content = build(entry);
                if (SameContent(path, content))
                {
                    _reserved.Add(path);
                    _added.Add(entry);
                    _report.Added.Add(entry.FileName);
                    return entry;
                }
            }

            content = [];
            return null;
        }

        // The files FreePath would pass over: hero.material, hero_2.material, ...
        protected IEnumerable<string> Candidates(string firstPath)
        {
            string stem = Path.Combine(Path.GetDirectoryName(firstPath)!, Path.GetFileNameWithoutExtension(firstPath));
            string path = firstPath;
            for (int suffix = 2; File.Exists(path); suffix++)
            {
                if (!_reserved.Contains(path) && AssetCatalog.GetByFileName(Path.GetRelativePath(_projectDirectory, path)) == null)
                {
                    yield return path;
                }

                path = $"{stem}_{suffix}{Path.GetExtension(firstPath)}";
            }
        }

        // The asset id a document of an uncataloged file holds under this key, when no asset has it.
        protected Guid? TryReadUncataloged(string path, string key)
        {
            try
            {
                return File.Exists(path) && AssetCatalog.GetByFileName(Path.GetRelativePath(_projectDirectory, path)) == null
                       && Guid.TryParse((string?)JsonHelper.ParseObject(File.ReadAllText(path))[key], out var id) && IsUnknownId(id)
                    ? id
                    : null;
            }
            catch (JsonException)
            {
                // Not a file the import wrote.
                return null;
            }
        }

        protected bool IsUnknownId(Guid id) => id != Guid.Empty && AssetCatalog.Get(id) == null && _added.All(entry => entry.Id != id);

        protected string FullPath(AssetInfo entry) => Path.Combine(_projectDirectory, entry.FileName);

        // A content the file does not hold yet.
        protected void Write(string path, byte[] content)
        {
            if (SameContent(path, content))
            {
                return;
            }

            bool exists = File.Exists(path);
            _files[Path.GetFullPath(path)] = new FileContent(Path.GetFullPath(path), content);
            if (exists)
            {
                _report.Updated.Add(Path.GetRelativePath(_projectDirectory, path));
            }
        }

        private AssetInfo Entry(Guid id, string path, string name)
        {
            string relativePath = Path.GetRelativePath(_projectDirectory, path);
            return new AssetInfo(id)
            {
                Name = name,
                FileName = relativePath,
                AssetType = AssetInfo.InferAssetType(relativePath),
            };
        }

        protected AssetInfo Register(string path, string name, Guid? id = null)
        {
            var entry = Entry(id ?? Guid.NewGuid(), path, name);
            _added.Add(entry);
            return entry;
        }

        // No file, no directory, no catalog entry and not already planned: the new file writes over nothing.
        protected string FreePath(string path)
        {
            string stem = Path.Combine(Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path));
            string extension = Path.GetExtension(path);
            string candidate = path;
            int suffix = 2;
            while (File.Exists(candidate) || Directory.Exists(candidate)
                   || AssetCatalog.GetByFileName(Path.GetRelativePath(_projectDirectory, candidate)) != null
                   || !_reserved.Add(candidate))
            {
                candidate = $"{stem}_{suffix++}{extension}";
            }

            return candidate;
        }

        // As the recorded hashes see it: the line endings of the engine text files do not count.
        protected static bool SameContent(string path, byte[] content)
            => File.Exists(path)
               && ImportSourceStore.ComputeHash(path, File.ReadAllBytes(path)) == ImportSourceStore.ComputeHash(path, content);

        // The bytes SaveDocument would write.
        protected static byte[] Serialize(JObject document)
        {
            var text = new StringWriter();
            using (var writer = new JsonTextWriter(text) { Formatting = Formatting.Indented })
            {
                document.WriteTo(writer);
            }

            return new UTF8Encoding(false).GetBytes(text.ToString());
        }
    }

    // One reimport of a static model.
    private sealed class StaticModelReimport : ModelReimport
    {
        private readonly AssetInfo _model;
        private readonly StaticModelImportResult _result;
        private readonly ImportedMaterialTemplate _template;
        private IReadOnlyList<ImportSourceProduct> _formerImages = [];

        public StaticModelReimport(ReimportContext context, AssetInfo model, StaticModelImportResult result)
            : base(context)
        {
            _model = model;
            _result = result;
            _template = Enum.TryParse(context.Record?.MaterialTemplate, out ImportedMaterialTemplate template)
                ? template
                : new EditorAssetImportOptions().MaterialTemplate;
        }

        public ModelReimportPlan Plan(string originalPath, string? warning)
        {
            byte[]? newCopy = IsSameFullPath(originalPath, _copyPath) ? null : File.ReadAllBytes(originalPath);
            // Converting the same source again may give other bytes: whether it changed is read from the source and its copy.
            bool isSameConvertedSource = newCopy != null && AssimpToGltfConverter.RequiresConversion(originalPath)
                && SameContent(_copyPath, newCopy);

            var oldModel = JsonHelper.ParseObject(File.ReadAllText(FullPath(_model)));
            var oldSlots = ReadSlots(oldModel);
            if (_record == null)
            {
                _formerImages = ImagesOfTheModel(oldSlots);
            }

            var sourceMaterialIds = PlanMaterials(PlanTextures(oldModel, out var textureIds), textureIds, oldModel, oldSlots);
            int nextSlotIndex = AssignSlots(sourceMaterialIds, oldSlots);
            PlanModel(textureIds, isSameConvertedSource && _files.Count == 0);
            KeepAbsentProducts();
            if (_record == null)
            {
                NameUnusedOfTheModel(oldSlots);
            }

            if (newCopy != null)
            {
                // Last: until it is written, the copy tells the next reimport that this one was not finished.
                Write(_copyPath, newCopy);
            }

            var record = new ImportSourceRecord(_source.Id, _template.ToString(), _products.DistinctBy(product => (product.AssetId, product.Role, product.SourceName)).ToList(), nextSlotIndex);
            if (_record != null && record.NextSlotIndex == _record.NextSlotIndex
                && record.Products.ToHashSet().SetEquals(_record.Products))
            {
                // Nothing to remember that is new: the file of the records is left as it is.
                record = _record;
            }

            return new ModelReimportPlan(_files.Values.ToList(), _added, record, _report, warning);
        }

        // ---- textures ----

        private List<SourceTexture> ListTextures()
        {
            var textures = new List<SourceTexture>();
            void Add(int materialIndex, string property, string? path, bool isCube = false)
            {
                if (!string.IsNullOrWhiteSpace(path))
                {
                    textures.Add(new SourceTexture(materialIndex, property, path, isCube));
                }
            }

            foreach (var material in _result.Materials)
            {
                Add(material.MaterialIndex, "base_color_texture", material.DiffuseTextureFilePath);
                Add(material.MaterialIndex, "normal_texture", material.NormalTextureFilePath);
                if (_template == ImportedMaterialTemplate.LitPbr)
                {
                    Add(material.MaterialIndex, "metallic_roughness_texture", material.MetallicRoughnessTextureFilePath);
                    Add(material.MaterialIndex, "occlusion_texture", material.OcclusionTextureFilePath);
                    Add(material.MaterialIndex, "emissive_texture", material.EmissiveTextureFilePath);
                }

                if (material.UsesReflection)
                {
                    Add(material.MaterialIndex, "reflection_texture", material.ReflectionTextureFilePath, isCube: true);
                }
            }

            return textures;
        }

        // A texture path of the source, with what uses it and the image of the import it is matched to.
        private sealed class SourceImage(string path, string sourceName, byte[] content, bool embedded, List<SourceTexture> uses)
        {
            public string Path { get; } = path;
            public string SourceName { get; } = sourceName;
            public byte[] Content { get; } = content;
            public bool Embedded { get; } = embedded;
            public List<SourceTexture> Uses { get; } = uses;
            public bool IsCube => Uses.Any(use => use.IsCube);
            public ImportSourceProduct? Match { get; set; }
        }

        // A material of the model before the reimport, and whether the author changed it since the import.
        private sealed record OldMaterial(JObject Document, bool Retouched);

        // The wrapper (or the cube image) each texture of the source takes; textureIds by material and property.
        private List<SourceTexture> PlanTextures(JObject oldModel, out Dictionary<(int, string), Guid> textureIds)
        {
            var textures = ListTextures();
            textureIds = new Dictionary<(int, string), Guid>();
            var oldMaterials = OldMaterialDocuments(oldModel);
            var images = new List<SourceImage>();

            foreach (var path in textures.Select(texture => texture.Path).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var uses = textures.Where(texture => string.Equals(texture.Path, path, StringComparison.OrdinalIgnoreCase)).ToList();
                bool embedded = _result.EmbeddedImages.TryGetValue(path, out var embeddedImage);
                if (!embedded && !File.Exists(path))
                {
                    continue;
                }

                byte[] content = embedded ? embeddedImage!.Content : File.ReadAllBytes(path);
                string sourceName = embedded
                    ? $"{_baseName}-image-{embeddedImage!.ImageIndex}{embeddedImage.Extension}"
                    : Path.GetFileName(path);
                images.Add(new SourceImage(path, sourceName, content, embedded, uses));
            }

            MatchImages(images, oldMaterials);

            var idByPath = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
            var wrapperByImage = new Dictionary<Guid, Guid>();
            foreach (var image in images)
            {
                var asset = PlanImage(image);
                if (image.IsCube)
                {
                    idByPath[image.Path] = asset.Id;
                    continue;
                }

                foreach (var use in image.Uses)
                {
                    textureIds[(use.MaterialIndex, use.Property)] = WrapperFor(use, asset, image.SourceName, oldMaterials, wrapperByImage);
                }
            }

            foreach (var texture in textures)
            {
                if (texture.IsCube && idByPath.TryGetValue(texture.Path, out var id))
                {
                    textureIds[(texture.MaterialIndex, texture.Property)] = id;
                }
            }

            return textures;
        }

        // By content first, for every image, then by the name of a file, then by the material and use that sample it.
        private void MatchImages(List<SourceImage> images, Dictionary<int, OldMaterial> oldMaterials)
        {
            var candidates = (_record?.Products ?? _formerImages)
                .Where(product => product.Role == ImportedProductRole.Image && AssetCatalog.Get(product.AssetId) != null)
                .ToList();

            void Match(Func<SourceImage, IEnumerable<ImportSourceProduct>, ImportSourceProduct?> find)
            {
                foreach (var image in images.Where(image => image.Match == null))
                {
                    image.Match = find(image, candidates.Where(product => !_claimed.Contains(product.AssetId)));
                    if (image.Match != null)
                    {
                        _claimed.Add(image.Match.AssetId);
                    }
                }
            }

            Match((image, free) =>
            {
                string hash = ImportSourceStore.ComputeHash(image.SourceName, image.Content);
                return free.FirstOrDefault(product => product.Hash == hash
                    || SameContent(FullPath(AssetCatalog.Get(product.AssetId)!), image.Content));
            });
            // The name of an embedded image holds its number in the file, which changes when an image is added before it.
            Match((image, free) => image.Embedded
                ? null
                : free.FirstOrDefault(product => string.Equals(product.SourceName, image.SourceName, StringComparison.OrdinalIgnoreCase)));
            // What a material the author changed samples says less than what the others sample: every other first.
            foreach (bool retouched in new[] { false, true })
            {
                Match((image, free) => MatchByUse(free.ToList(),
                    image.Uses.Where(use => oldMaterials.TryGetValue(use.MaterialIndex, out var old) && old.Retouched == retouched),
                    oldMaterials));
            }
        }

        // The image asset of the match, up to date or left alone, else a new one.
        private AssetInfo PlanImage(SourceImage source)
        {
            if (source.Match is not { } match)
            {
                return AddImage(source, null);
            }

            var image = AssetCatalog.Get(match.AssetId)!;
            string path = FullPath(image);
            byte[]? current = File.Exists(path) ? File.ReadAllBytes(path) : null;
            string recordedHash = match.Hash;

            bool created = Made(image.Id);
            bool untouched = current != null && ImportSourceStore.ComputeHash(path, current) == match.Hash;
            if (current == null || SameContent(path, source.Content))
            {
                if (current == null)
                {
                    Write(path, source.Content);
                    created = true;
                }

                recordedHash = ImportSourceStore.ComputeHash(source.SourceName, source.Content);
            }
            else if (!untouched)
            {
                _report.Kept.Add(image.FileName);
            }
            else if (_sharedIds.Contains(image.Id) || !created)
            {
                return AddImage(source, image);
            }
            else
            {
                Write(path, source.Content);
                recordedHash = ImportSourceStore.ComputeHash(source.SourceName, source.Content);
            }

            _products.Add(new ImportSourceProduct(image.Id, ImportedProductRole.Image, source.SourceName, recordedHash, created));
            return image;
        }

        // Starts from the .texture the material already uses: the link the author gave it is theirs, whatever the images of
        // the source are now named or numbered.
        private Guid WrapperFor(SourceTexture use, AssetInfo image, string sourceName, Dictionary<int, OldMaterial> oldMaterials,
            Dictionary<Guid, Guid> wrapperByImage)
        {
            if (oldMaterials.TryGetValue(use.MaterialIndex, out var material)
                && TryReadTexture(material.Document, use.Property, out var usedId)
                && ImageOfWrapper(usedId) is var sampled && sampled != Guid.Empty && AssetCatalog.Get(sampled) != null)
            {
                var used = AssetCatalog.Get(usedId)!;
                var product = RecordedTexture(usedId);
                bool retargeted = product != null && IsRetargeted(product);
                if (sampled == image.Id && !retargeted)
                {
                    KeepWrapper(used, sourceName, product?.Hash ?? ImportSourceStore.ComputeHash(FullPath(used)));
                    return usedId;
                }

                // Without a record the materials are kept as they are: so is what they use.
                if (retargeted || _record == null)
                {
                    KeepWrapper(used, sourceName, product?.Hash ?? string.Empty);
                    if (_report.Kept.Contains(used.FileName) == false)
                    {
                        _report.Kept.Add(used.FileName);
                        _report.Notes.Add($"'{used.FileName}' samples another image than the one of the source: it is kept.");
                    }

                    return usedId;
                }
            }

            if (!wrapperByImage.TryGetValue(image.Id, out var wrapperId))
            {
                wrapperId = wrapperByImage[image.Id] = WrapperOf(image, sourceName);
            }

            return wrapperId;
        }

        private void KeepWrapper(AssetInfo wrapper, string sourceName, string hash)
        {
            _claimed.Add(wrapper.Id);
            _products.Add(new ImportSourceProduct(wrapper.Id, ImportedProductRole.Texture, sourceName, hash, Made(wrapper.Id)));
        }

        private ImportSourceProduct? RecordedTexture(Guid wrapperId)
            => _record?.Products.FirstOrDefault(product => product.Role == ImportedProductRole.Texture && product.AssetId == wrapperId);

        // Whether the author made a .texture of the import sample another image than the one the import gave it.
        private bool IsRetargeted(ImportSourceProduct wrapper)
        {
            Guid sampled = ImageOfWrapper(wrapper.AssetId);
            return sampled != Guid.Empty && AssetCatalog.Get(sampled) != null && ImageGivenTo(wrapper) != sampled;
        }

        // The image the import gave a recorded .texture: the one it samples while unchanged; else the one that gives back the
        // recorded content, or one of those that have the name the record holds.
        private Guid ImageGivenTo(ImportSourceProduct wrapper)
        {
            var entry = AssetCatalog.Get(wrapper.AssetId)!;
            string path = FullPath(entry);
            Guid sampled = ImageOfWrapper(wrapper.AssetId);
            byte[] content = File.ReadAllBytes(path);
            if (ImportSourceStore.ComputeHash(path, content) == wrapper.Hash)
            {
                return sampled;
            }

            var images = _record!.Products.Where(product => product.Role == ImportedProductRole.Image).ToList();
            string text = Encoding.UTF8.GetString(content);
            var given = images.FirstOrDefault(image => ImportSourceStore.ComputeHash(path,
                Encoding.UTF8.GetBytes(text.Replace(sampled.ToString(), image.AssetId.ToString(), StringComparison.OrdinalIgnoreCase))) == wrapper.Hash);
            if (given != null)
            {
                return given.AssetId;
            }

            var named = images.Where(image => image.SourceName == wrapper.SourceName).ToList();
            return named.Any(image => image.AssetId == sampled) ? sampled : named.FirstOrDefault()?.AssetId ?? Guid.Empty;
        }

        private ImportSourceProduct? MatchByUse(List<ImportSourceProduct> candidates, IEnumerable<SourceTexture> uses,
            Dictionary<int, OldMaterial> oldMaterials)
        {
            foreach (var use in uses)
            {
                if (!oldMaterials.TryGetValue(use.MaterialIndex, out var material)
                    || !TryReadTexture(material.Document, use.Property, out var textureId))
                {
                    continue;
                }

                Guid imageId = textureId;
                if (!use.IsCube)
                {
                    var product = RecordedTexture(textureId);
                    imageId = product != null && ImageOfWrapper(textureId) != Guid.Empty ? ImageGivenTo(product) : ImageOfWrapper(textureId);
                }

                if (candidates.FirstOrDefault(product => product.AssetId == imageId) is { } found)
                {
                    return found;
                }
            }

            return null;
        }

        // As SerializeAsset writes it: the property holds the asset id as a string.
        private static bool TryReadTexture(JObject material, string property, out Guid textureId)
        {
            textureId = Guid.Empty;
            return (material["properties"] as JObject)?[property] is JValue { Type: JTokenType.String } value
                && Guid.TryParse((string?)value, out textureId);
        }

        // Without a record, the images the materials of the model sample: kept where the author left them, never doubled.
        private List<ImportSourceProduct> ImagesOfTheModel(Dictionary<string, Slot> oldSlots)
        {
            var images = new Dictionary<Guid, ImportSourceProduct>();
            foreach (var materialId in oldSlots.Values.Select(slot => slot.MaterialId).Distinct())
            {
                if (AssetCatalog.Get(materialId) is not { } entry || !File.Exists(FullPath(entry))
                    || JsonHelper.ParseObject(File.ReadAllText(FullPath(entry)))["properties"] is not JObject properties)
                {
                    continue;
                }

                foreach (var value in properties.PropertyValues())
                {
                    if (value.Type != JTokenType.String || !Guid.TryParse((string?)value, out var textureId))
                    {
                        continue;
                    }

                    Guid imageId = ImageOfWrapper(textureId);
                    imageId = imageId == Guid.Empty ? textureId : imageId;
                    if (AssetCatalog.Get(imageId) is { } image && File.Exists(FullPath(image))
                        && !image.FileName.EndsWith(Constants.FileNameExtensions.Texture, StringComparison.OrdinalIgnoreCase))
                    {
                        images[imageId] = new ImportSourceProduct(imageId, ImportedProductRole.Image,
                            Path.GetFileName(image.FileName), string.Empty, false);
                    }
                }
            }

            return images.Values.ToList();
        }

        // Without a record nothing is remembered of what the source no longer has: it is named all the same.
        private void NameUnusedOfTheModel(Dictionary<string, Slot> oldSlots)
        {
            var used = _products.Select(product => product.AssetId).Concat(_claimed).ToHashSet();
            var former = oldSlots.Values.Select(slot => slot.MaterialId).Concat(_formerImages.Select(image => image.AssetId));
            foreach (var id in former.Distinct())
            {
                if (!used.Contains(id) && AssetCatalog.Get(id) is { } entry)
                {
                    _report.Unused.Add(entry.FileName);
                }
            }
        }

        private Guid ImageOfWrapper(Guid wrapperId)
        {
            var wrapper = AssetCatalog.Get(wrapperId);
            if (wrapper == null || !File.Exists(FullPath(wrapper)))
            {
                return Guid.Empty;
            }

            return Guid.TryParse(JsonHelper.ParseObject(File.ReadAllText(FullPath(wrapper)))["texture_asset_id"]?.Value<string>(), out var id)
                ? id
                : Guid.Empty;
        }

        // The .texture of an image is never written over: it keeps its sampler.
        private Guid WrapperOf(AssetInfo image, string sourceName)
        {
            var recorded = (_record?.Products ?? [])
                .Where(product => product.Role == ImportedProductRole.Texture && !_claimed.Contains(product.AssetId))
                .FirstOrDefault(product => ImageOfWrapper(product.AssetId) == image.Id && !IsRetargeted(product));
            var wrapper = recorded != null ? AssetCatalog.Get(recorded.AssetId) : FindTextureWrapperOf(FullPath(image));
            if (recorded == null && wrapper != null && RecordedTexture(wrapper.Id) is { } other && IsRetargeted(other))
            {
                wrapper = null;
            }

            if (wrapper == null)
            {
                return AddWrapper(image.Id, FullPath(image), sourceName);
            }

            _claimed.Add(wrapper.Id);
            _products.Add(new ImportSourceProduct(wrapper.Id, ImportedProductRole.Texture, sourceName,
                recorded?.Hash ?? ImportSourceStore.ComputeHash(FullPath(wrapper)), Made(wrapper.Id)));
            return wrapper.Id;
        }

        private AssetInfo AddImage(SourceImage source, AssetInfo? shared)
        {
            var (path, image, created) = AdoptImage(Path.Combine(_directory, source.SourceName), source.Content);
            if (image == null)
            {
                path = FreePath(Path.Combine(_directory, source.SourceName));
                image = Register(path, $"{_baseName}_{Path.GetFileName(path)}");
                Write(path, source.Content);
                created = true;
            }

            _report.Added.Add(image.FileName);
            if (shared != null)
            {
                NoteLeftAlone(image, shared);
            }

            _products.Add(new ImportSourceProduct(image.Id, ImportedProductRole.Image, source.SourceName,
                ImportSourceStore.ComputeHash(path, source.Content), created));
            return image;
        }

        // An image a stopped reimport left. Its .texture, not cataloged either, says which id it had and that the import made
        // it; without one the file may be the author's: it is taken but never written over.
        private (string Path, AssetInfo? Image, bool Created) AdoptImage(string firstPath, byte[] content)
        {
            foreach (var path in Candidates(firstPath))
            {
                if (!SameContent(path, content))
                {
                    continue;
                }

                var id = TryReadUncataloged(Path.ChangeExtension(path, Constants.FileNameExtensions.Texture), "texture_asset_id");
                _reserved.Add(path);
                return (path, Register(path, $"{_baseName}_{Path.GetFileName(path)}", id), id != null);
            }

            return (firstPath, null, false);
        }

        private Guid AddWrapper(Guid imageId, string imagePath, string sourceName)
        {
            string firstPath = Path.ChangeExtension(imagePath, Constants.FileNameExtensions.Texture);
            byte[] Build(AssetInfo entry) => Serialize(CreateTextureWrapperDocument(entry.Id, entry.Name, imageId));
            var wrapper = Adopt(firstPath, path => $"{_baseName}_{Path.GetFileNameWithoutExtension(path)}", Build, out var content);
            string path = wrapper == null ? FreePath(firstPath) : FullPath(wrapper);
            if (wrapper == null)
            {
                wrapper = Register(path, $"{_baseName}_{Path.GetFileNameWithoutExtension(path)}");
                content = Build(wrapper);
                Write(path, content);
                _report.Added.Add(wrapper.FileName);
            }

            _products.Add(new ImportSourceProduct(wrapper.Id, ImportedProductRole.Texture, sourceName, ImportSourceStore.ComputeHash(path, content), true));
            return wrapper.Id;
        }

        // ---- materials ----

        // The material each material of the old model came from, by the number of the source material, for the images.
        private Dictionary<int, OldMaterial> OldMaterialDocuments(JObject oldModel)
        {
            var documents = new Dictionary<int, OldMaterial>();
            var oldSlots = ReadSlots(oldModel);
            var meshes = _result.Model.Meshes;
            var namesSeen = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var material in _result.Materials)
            {
                namesSeen.TryGetValue(material.DisplayName, out int order);
                namesSeen[material.DisplayName] = order + 1;
                var record = RecordedMaterial(material.DisplayName, order);
                var id = record?.AssetId
                    ?? meshes.Where(mesh => mesh.MaterialIndex == material.MaterialIndex)
                        .Select(mesh => oldSlots.TryGetValue(mesh.SlotName, out var slot) ? slot.MaterialId : Guid.Empty)
                        .FirstOrDefault(candidate => candidate != Guid.Empty);
                var entry = AssetCatalog.Get(id);
                if (entry != null && File.Exists(FullPath(entry)))
                {
                    byte[] content = File.ReadAllBytes(FullPath(entry));
                    documents[material.MaterialIndex] = new OldMaterial(JsonHelper.ParseObject(File.ReadAllText(FullPath(entry))),
                        record == null || ImportSourceStore.ComputeHash(FullPath(entry), content) != record.Hash);
                }
            }

            return documents;
        }

        private ImportSourceProduct? RecordedMaterial(string name, int order)
        {
            return (_record?.Products ?? [])
                .Where(product => product.Role == ImportedProductRole.Material && product.SourceName == name)
                .Skip(order)
                .FirstOrDefault();
        }

        private Dictionary<int, Guid> PlanMaterials(List<SourceTexture> textures, Dictionary<(int, string), Guid> textureIds,
            JObject oldModel, Dictionary<string, Slot> oldSlots)
        {
            var imported = new ImportedTextureAssets(
                TexturesOf("base_color_texture", textureIds),
                TexturesOf("normal_texture", textureIds),
                TexturesOf("reflection_texture", textureIds),
                TexturesOf("metallic_roughness_texture", textureIds),
                TexturesOf("occlusion_texture", textureIds),
                TexturesOf("emissive_texture", textureIds));
            var ids = new Dictionary<int, Guid>();
            var usedIds = new HashSet<Guid>();
            var namesSeen = new Dictionary<string, int>(StringComparer.Ordinal);

            foreach (var material in _result.Materials)
            {
                namesSeen.TryGetValue(material.DisplayName, out int order);
                namesSeen[material.DisplayName] = order + 1;
                if (order == 1)
                {
                    _report.Notes.Add($"The source has several materials named '{material.DisplayName}': they are matched in their order.");
                }

                var recorded = RecordedMaterial(material.DisplayName, order);
                Guid matched = recorded?.AssetId ?? Guid.Empty;
                if (_record == null)
                {
                    // Without a record, the material of a part that carries it.
                    matched = _result.Model.Meshes.Where(mesh => mesh.MaterialIndex == material.MaterialIndex)
                        .Select(mesh => oldSlots.TryGetValue(mesh.SlotName, out var slot) ? slot.MaterialId : Guid.Empty)
                        .FirstOrDefault(id => id != Guid.Empty && !usedIds.Contains(id));
                }

                var entry = matched == Guid.Empty ? null : AssetCatalog.Get(matched);
                ids[material.MaterialIndex] = entry == null
                    ? AddMaterial(material, imported, null)
                    : UpdateMaterial(material, imported, entry, recorded?.Hash ?? string.Empty);
                usedIds.Add(ids[material.MaterialIndex]);
            }

            return ids;
        }

        private static Dictionary<int, Guid> TexturesOf(string property, Dictionary<(int, string), Guid> textureIds)
        {
            return textureIds.Where(pair => pair.Key.Item2 == property).ToDictionary(pair => pair.Key.Item1, pair => pair.Value);
        }

        private byte[] MaterialContent(StaticModelImportedMaterial material, ImportedTextureAssets textures, Guid id, string name)
        {
            MaterialAsset asset = _template == ImportedMaterialTemplate.LitPbr
                ? CreateLitPbrMaterial(material, textures, name)
                : CreateLitDiffuseMaterial(material, textures, name);
            return Serialize(SerializeAsset(asset, id, name));
        }

        private Guid UpdateMaterial(StaticModelImportedMaterial material, ImportedTextureAssets textures, AssetInfo entry,
            string recordedHash)
        {
            string path = FullPath(entry);
            byte[] content = MaterialContent(material, textures, entry.Id, entry.Name);
            byte[]? current = File.Exists(path) ? File.ReadAllBytes(path) : null;

            bool created = Made(entry.Id);
            bool untouched = current != null && recordedHash.Length > 0 && ImportSourceStore.ComputeHash(path, current) == recordedHash;
            if (current == null || SameContent(path, content))
            {
                if (current == null)
                {
                    Write(path, content);
                    created = true;
                }

                recordedHash = ImportSourceStore.ComputeHash(path, content);
            }
            else if (!untouched)
            {
                if (RepairDeadLinks(current, content) is not { } repaired)
                {
                    _report.Kept.Add(entry.FileName);
                }
                else
                {
                    Write(path, repaired);
                    _report.Notes.Add($"'{entry.FileName}' used a texture the catalog does not know: that link is repaired.");
                    if (ImportSourceStore.ComputeHash(path, repaired) == ImportSourceStore.ComputeHash(path, content))
                    {
                        recordedHash = ImportSourceStore.ComputeHash(path, content);
                    }
                    else
                    {
                        _report.Kept.Add(entry.FileName);
                    }
                }
            }
            else if (_sharedIds.Contains(entry.Id) || !created)
            {
                return AddMaterial(material, textures, entry);
            }
            else
            {
                Write(path, content);
                recordedHash = ImportSourceStore.ComputeHash(path, content);
            }

            _claimed.Add(entry.Id);
            _products.Add(new ImportSourceProduct(entry.Id, ImportedProductRole.Material, material.DisplayName, recordedHash, created));
            return entry.Id;
        }

        // An id the catalog does not know is what a stopped reimport wrote, not a choice of the author: it takes what the
        // source gives now, the rest of the material stays. Null when there is no such id.
        private byte[]? RepairDeadLinks(byte[] current, byte[] computed)
        {
            var document = JsonHelper.ParseObject(Encoding.UTF8.GetString(current).TrimStart('\uFEFF'));
            if (document["properties"] is not JObject properties)
            {
                return null;
            }

            var dead = properties.Properties()
                .Where(property => property.Value.Type == JTokenType.String && Guid.TryParse((string?)property.Value, out var id) && IsUnknownId(id))
                .ToList();
            if (dead.Count == 0)
            {
                return null;
            }

            var wanted = JsonHelper.ParseObject(Encoding.UTF8.GetString(computed))["properties"] as JObject;
            foreach (var property in dead)
            {
                if (wanted?[property.Name] is { } value)
                {
                    property.Value = value.DeepClone();
                }
                else
                {
                    property.Remove();
                }
            }

            return Serialize(document);
        }

        private Guid AddMaterial(StaticModelImportedMaterial material, ImportedTextureAssets textures, AssetInfo? shared)
        {
            string firstPath = Path.Combine(_directory, SanitizeFileName(material.DisplayName) + Constants.FileNameExtensions.Material);
            byte[] Build(AssetInfo asset) => MaterialContent(material, textures, asset.Id, asset.Name);
            var entry = Adopt(firstPath, path => $"{_baseName}_{Path.GetFileNameWithoutExtension(path)}", Build, out var content);
            string path = entry == null ? FreePath(firstPath) : FullPath(entry);
            if (entry == null)
            {
                entry = Register(path, $"{_baseName}_{Path.GetFileNameWithoutExtension(path)}");
                content = Build(entry);
                Write(path, content);
                _report.Added.Add(entry.FileName);
            }

            if (shared != null)
            {
                NoteLeftAlone(entry, shared);
            }

            _products.Add(new ImportSourceProduct(entry.Id, ImportedProductRole.Material, material.DisplayName, ImportSourceStore.ComputeHash(path, content), true));
            return entry.Id;
        }

        // ---- parts and model ----

        private static Dictionary<string, Slot> ReadSlots(JObject model)
        {
            var slots = new Dictionary<string, Slot>(StringComparer.OrdinalIgnoreCase);
            foreach (var mesh in model["meshes"] as JArray ?? new JArray())
            {
                var parts = mesh["sub_meshes"] is JArray { Count: > 0 } subMeshes ? subMeshes.ToList() : [mesh];
                foreach (var part in parts)
                {
                    Guid.TryParse((string?)part["material_asset_id"], out var material);
                    slots.TryAdd((string?)part["slot_name"] ?? string.Empty, new Slot((int?)part["material_slot_index"] ?? -1, material));
                }
            }

            return slots;
        }

        // A known part keeps its number and the material the author chose for it; a new one takes a number never used.
        private int AssignSlots(Dictionary<int, Guid> sourceMaterialIds, Dictionary<string, Slot> oldSlots)
        {
            int highest = oldSlots.Count == 0 ? -1 : oldSlots.Values.Max(slot => slot.Index);
            int next = Math.Max(_nextSlotFloor, highest + 1);
            var formerNames = MatchParts(oldSlots);

            foreach (var mesh in _result.Model.Meshes)
            {
                Guid sourceMaterial = sourceMaterialIds.GetValueOrDefault(mesh.MaterialIndex);
                Guid chosen = sourceMaterial;
                string formerName = formerNames.GetValueOrDefault(mesh.SlotName, mesh.SlotName);
                if (oldSlots.TryGetValue(formerName, out var old))
                {
                    mesh.MaterialSlotIndex = old.Index >= 0 ? old.Index : next++;
                    if (IsAuthorChoice(formerName, old))
                    {
                        chosen = old.MaterialId;
                        if (formerName != mesh.SlotName && chosen != sourceMaterial)
                        {
                            _report.Notes.Add($"Part '{mesh.SlotName}' keeps the material chosen for it, '{MaterialName(chosen)}'; the source now gives it '{MaterialName(sourceMaterial)}'.");
                        }
                    }
                }
                else
                {
                    mesh.MaterialSlotIndex = next++;
                }

                mesh.MaterialAssetId = chosen;
                if (sourceMaterial != Guid.Empty)
                {
                    _products.Add(new ImportSourceProduct(sourceMaterial, ImportedProductRole.Part, mesh.SlotName, string.Empty, false));
                }
            }

            int highestNow = _result.Model.Meshes.Count == 0 ? -1 : _result.Model.Meshes.Max(mesh => mesh.MaterialSlotIndex);
            return next > highestNow + 1 ? next : 0;
        }

        // Without a record nothing says what the import gave: the material of the part is taken for the author's.
        private bool IsAuthorChoice(string partName, Slot old)
        {
            // An id the catalog does not know is what a stopped reimport wrote in the model, not a choice.
            if (old.MaterialId != Guid.Empty && AssetCatalog.Get(old.MaterialId) == null)
            {
                return false;
            }

            var imported = _record?.Products.FirstOrDefault(product => product.Role == ImportedProductRole.Part
                && string.Equals(product.SourceName, partName, StringComparison.OrdinalIgnoreCase));
            return imported == null || imported.AssetId != old.MaterialId;
        }

        // The name of a part holds the one of its material. A part that is gone and one that is new with the same name apart
        // from the material are the same part, when there is one of each; else nothing is guessed. New names to former ones.
        private Dictionary<string, string> MatchParts(Dictionary<string, Slot> oldSlots)
        {
            var names = _result.Model.Meshes.Select(mesh => mesh.SlotName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var gone = oldSlots.Keys.Where(name => !names.Contains(name)).ToList();
            var added = names.Where(name => !oldSlots.ContainsKey(name)).ToList();
            var formerNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in added)
            {
                string baseName = WithoutMaterial(name);
                var former = gone.Where(other => string.Equals(WithoutMaterial(other), baseName, StringComparison.OrdinalIgnoreCase)).ToList();
                if (former.Count == 1 && added.Count(other => string.Equals(WithoutMaterial(other), baseName, StringComparison.OrdinalIgnoreCase)) == 1)
                {
                    formerNames[name] = former[0];
                    _report.Notes.Add($"Part '{former[0]}' is now '{name}' in the source: it keeps its number.");
                }
            }

            foreach (var name in added.Where(name => !formerNames.ContainsKey(name)))
            {
                _report.Notes.Add($"Part '{name}' is new in the source.");
            }

            foreach (var name in gone.Where(name => !formerNames.ContainsValue(name)))
            {
                var old = oldSlots[name];
                string lost = old.MaterialId != Guid.Empty && IsAuthorChoice(name, old)
                    ? $" The material chosen for it, '{MaterialName(old.MaterialId)}', is not given to another part."
                    : string.Empty;
                _report.Notes.Add($"Part '{name}' is not in the source any more.{lost}");
            }

            return formerNames;
        }

        // "Body [Paint] 2" without its material: "Body 2".
        private static string WithoutMaterial(string partName) => Regex.Replace(partName, @" \[[^\]]*\](?=( \d+)?$)", string.Empty);

        private string MaterialName(Guid id)
            => (_added.FirstOrDefault(entry => entry.Id == id) ?? AssetCatalog.Get(id))?.FileName ?? id.ToString();

        private void PlanModel(Dictionary<(int, string), Guid> textureIds, bool keepFile)
        {
            var model = _result.Model;
            ApplyDiffuseTextureSlots(model, TexturesOf("base_color_texture", textureIds));

            byte[] Build(AssetInfo entry)
            {
                model.Name = entry.Name;
                model.FileName = entry.FileName;
                return Serialize(SerializeAsset(model, entry.Id, entry.Name));
            }

            var (target, content, created) = keepFile
                ? (_model, File.ReadAllBytes(FullPath(_model)), IsOwnFile(_model.Id))
                : PlanDocument(_model, FullPath(_model), Build, isTheModel: true);
            _products.Add(new ImportSourceProduct(target.Id, ImportedProductRole.StaticModel, target.Name,
                ImportSourceStore.ComputeHash(target.FileName, content), created));
        }
    }
}
