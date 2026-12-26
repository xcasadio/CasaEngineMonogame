using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices.Import;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Rendering.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SharpGLTF.Schema2;
using System.Text;

namespace CasaEngine.EditorServices;

public static partial class EditorAssetImportService
{
    /// <summary>
    /// Computes the reimport of a rigged model from <paramref name="originalPath"/>, without writing anything (ADR-0514). The
    /// geometry, the skeleton and the movement of the clips follow the source; the events of the clips and of the <c>.model</c>,
    /// its default clip and the clips added by hand are kept. Every file keeps its asset id, and none is removed. Null, with the
    /// reason in <paramref name="error"/>, when nothing can be reimported.
    /// </summary>
    /// <param name="sourceCopyId">The asset of the copy of the source in the project.</param>
    /// <param name="originalPath">The file to read; it may be that copy.</param>
    public static ModelReimportPlan? PlanRiggedModelReimport(Guid sourceCopyId, string originalPath, out string? error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(originalPath);
        try
        {
            return ComputeRiggedModelReimport(sourceCopyId, originalPath, out error);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            error = NotReimported(originalPath, exception);
            return null;
        }
    }

    private static ModelReimportPlan? ComputeRiggedModelReimport(Guid sourceCopyId, string originalPath, out string? error)
    {
        LastModelImportRefusal = null;
        LastModelImportWarning = null;
        if (!TryOpenReimport(sourceCopyId, originalPath, out var context, out error))
        {
            return null;
        }

        var (projectDirectory, source, copyPath, record, _, fileName, _) = context!;
        var modelEntry = record == null
            ? AssetCatalog.GetByFileName(GetRelativeProjectPath(Path.ChangeExtension(copyPath, Constants.FileNameExtensions.Model)))
            : record.Products.Where(product => product.Role == ImportedProductRole.Model)
                .Select(product => AssetCatalog.Get(product.AssetId))
                .FirstOrDefault(entry => entry != null);
        if (modelEntry == null || !File.Exists(Path.Combine(projectDirectory, modelEntry.FileName)))
        {
            error = $"'{fileName}' is not reimported: the rigged model of '{source.FileName}' cannot be found.";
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
        RiggedModel? riggedModel = null;
        string? temporaryGlbPath = null;
        try
        {
            var missingTextures = new List<string>();
            riggedModel = ReadModelForImport(originalPath, out temporaryGlbPath, out string readFilePath, readErrors, missingTextures);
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

            if (!IsRig(riggedModel) || riggedModel.SkeletonDefinition == null)
            {
                RefuseModelImport(originalPath, ["it no longer has a skeleton or an animation, and a rigged model cannot become a static one"]);
                error = LastModelImportRefusal;
                return null;
            }

            // As the import does: the game reads the geometry of a rig as one file (ADR-0517).
            if (temporaryGlbPath == null && GltfExternalFiles.CitesFiles(originalPath))
            {
                temporaryGlbPath = CreateTemporaryGlbPath();
                GltfExternalFiles.PackIntoGlb(originalPath, temporaryGlbPath);
            }

            return new RiggedModelReimport(context!, modelEntry, riggedModel, originalPath, temporaryGlbPath)
                .Plan(LastModelImportWarning, out error);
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

    // One reimport of a rigged model.
    private sealed class RiggedModelReimport : ModelReimport
    {
        private readonly AssetInfo _model;
        private readonly RiggedModel _riggedModel;
        private readonly string _originalPath;

        // The converted or packed geometry; null when the game reads the source itself.
        private readonly string? _glbPath;

        public RiggedModelReimport(ReimportContext context, AssetInfo model, RiggedModel riggedModel, string originalPath,
            string? glbPath)
            : base(context)
        {
            _model = model;
            _riggedModel = riggedModel;
            _originalPath = originalPath;
            _glbPath = glbPath;
        }

        public ModelReimportPlan? Plan(string? warning, out string? error)
        {
            error = null;
            var oldModel = JsonHelper.ParseObject(File.ReadAllText(FullPath(_model)));
            var oldAsset = new SkinnedMeshAsset();
            SkinnedMeshAssetJsonSerializer.Load(oldAsset, oldModel);
            byte[]? newCopy = IsSameFullPath(_originalPath, _copyPath) ? null : File.ReadAllBytes(_originalPath);
            // Converting the same source again may give other bytes: whether it changed is read from the source and its copy.
            bool isSameConvertedSource = newCopy != null && AssimpToGltfConverter.RequiresConversion(_originalPath)
                && SameContent(_copyPath, newCopy);

            var skeletonAsset = AnimationAssetDataConverter.CreateSkeletonAsset(_riggedModel.SkeletonDefinition);
            var skeleton = AnimationAssetDataConverter.CreateSkeletonDefinition(skeletonAsset);
            var chosenSkeleton = SkeletonOfTheAuthor(oldAsset.SkeletonAssetId);
            Guid skeletonId = PlanSkeleton(oldAsset.SkeletonAssetId, skeletonAsset, chosenSkeleton);
            string? refusal = chosenSkeleton == null ? null : SkeletonFault(chosenSkeleton, skeleton);
            if (refusal != null)
            {
                RefuseModelImport(_originalPath, [refusal]);
                error = LastModelImportRefusal;
                return null;
            }

            var clipIds = PlanClips(oldAsset, skeletonId, skeleton, out refusal);
            if (refusal != null)
            {
                RefuseModelImport(_originalPath, [refusal]);
                error = LastModelImportRefusal;
                return null;
            }

            var listed = ListClips(oldAsset, clipIds, skeletonId, skeleton);
            Guid geometryId = PlanGeometry(oldAsset.GeometryAssetId, isSameConvertedSource && _files.Count == 0);
            NoteModelEvents(oldAsset, listed, skeleton);
            PlanModel(oldModel, oldAsset, skeletonId, geometryId, listed, clipIds);
            KeepAbsentProducts();
            if (newCopy != null)
            {
                // Last: until it is written, the copy tells the next reimport that this one was not finished.
                Write(_copyPath, newCopy);
            }

            var record = new ImportSourceRecord(_source.Id,
                _record?.MaterialTemplate ?? new EditorAssetImportOptions().MaterialTemplate.ToString(),
                _products.DistinctBy(product => (product.AssetId, product.Role, product.SourceName)).ToList(),
                _nextSlotFloor);
            if (_record != null && record.Products.ToHashSet().SetEquals(_record.Products))
            {
                record = _record;
            }

            return new ModelReimportPlan(_files.Values.ToList(), _added, record, _report, warning);
        }

        // ---- skeleton ----

        // The skeleton the .model uses when it is not the one of the import: it is the author's link. Without a record, only a
        // skeleton with the name the import gives is taken for the one of the import.
        private AssetInfo? SkeletonOfTheAuthor(Guid linkedId)
        {
            var linked = AssetCatalog.Get(linkedId);
            if (linked == null || !File.Exists(FullPath(linked)))
            {
                return null;
            }

            if (_record == null)
            {
                return IsNumberedCopy(FullPath(linked), Path.Combine(_directory, _baseName + Constants.FileNameExtensions.Skeleton))
                    ? null
                    : linked;
            }

            var recorded = _record.Products.FirstOrDefault(product => product.Role == ImportedProductRole.Skeleton);
            return recorded == null || recorded.AssetId == linkedId ? null : linked;
        }

        // Why the geometry of the source cannot be animated with that skeleton (the rule the game applies at load); null when it can.
        private string? SkeletonFault(AssetInfo chosen, SkeletonDefinition source)
        {
            var asset = new SkeletonAsset();
            asset.Load(JsonHelper.ParseObject(File.ReadAllText(FullPath(chosen))));
            var skeleton = AnimationAssetDataConverter.CreateSkeletonDefinition(asset);
            bool fits = skeleton.Count == source.Count && Enumerable.Range(0, skeleton.Count).All(index =>
                skeleton.GetJoint(index).Name == source.GetJoint(index).Name
                && skeleton.GetJoint(index).IsDeclaredAttachPoint == source.GetJoint(index).IsDeclaredAttachPoint);
            return fits ? null : $"the model uses the skeleton '{chosen.FileName}', chosen by the author, and its bones are not those of the source";
        }

        private Guid PlanSkeleton(Guid oldSkeletonId, SkeletonAsset skeletonAsset, AssetInfo? chosen)
        {
            var recorded = _record?.Products.FirstOrDefault(product => product.Role == ImportedProductRole.Skeleton);
            if (chosen != null)
            {
                _report.Notes.Add($"The model uses '{chosen.FileName}', chosen by the author: it is kept and not written.");
                if (recorded == null)
                {
                    return chosen.Id;
                }
            }

            var entry = AssetCatalog.Get(recorded?.AssetId ?? oldSkeletonId);
            if (entry != null && File.Exists(FullPath(entry)))
            {
                var old = new SkeletonAsset();
                old.Load(JsonHelper.ParseObject(File.ReadAllText(FullPath(entry))));
                var names = skeletonAsset.Joints.Select(joint => joint.Name).ToHashSet(StringComparer.Ordinal);
                var gone = old.Joints.Select(joint => joint.Name).Where(name => !names.Contains(name)).ToList();
                if (gone.Count > 0)
                {
                    _report.Notes.Add($"Bones that are not in the source any more: {string.Join(", ", gone)}.");
                }
            }

            var (target, content, created) = PlanDocument(entry,
                Path.Combine(_directory, _baseName + Constants.FileNameExtensions.Skeleton),
                skeletonEntry => Serialize(SerializeAsset(skeletonAsset, skeletonEntry.Id, skeletonEntry.Name)));
            _products.Add(new ImportSourceProduct(target.Id, ImportedProductRole.Skeleton, _baseName,
                ImportSourceStore.ComputeHash(target.FileName, content), created));
            return chosen?.Id ?? target.Id;
        }

        // ---- clips ----

        // The clips of the source, in its order: the clip of before when there is one, else a new file.
        private List<(Guid OldId, Guid Id)> PlanClips(SkinnedMeshAsset oldAsset, Guid skeletonId, SkeletonDefinition skeleton,
            out string? refusal)
        {
            refusal = null;
            var clips = new List<(Guid OldId, Guid Id)>(_riggedModel.AnimationClips.Count);
            var namesSeen = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var clipIndex = 0; clipIndex < _riggedModel.AnimationClips.Count; clipIndex++)
            {
                var animationClip = _riggedModel.AnimationClips[clipIndex];
                string sourceName = animationClip.Name ?? string.Empty;
                namesSeen.TryGetValue(sourceName, out int order);
                namesSeen[sourceName] = order + 1;
                if (order == 1)
                {
                    _report.Notes.Add($"The source has several clips named '{sourceName}': they are matched in their order.");
                }

                string baseName = string.IsNullOrWhiteSpace(sourceName)
                    ? $"{_baseName}_{clipIndex + 1}"
                    : $"{_baseName}_{SanitizeFileName(sourceName)}";
                AssetInfo? entry = MatchClip(oldAsset, sourceName, order, baseName);
                var asset = AnimationAssetDataConverter.CreateAnimationClipAsset(
                    AnimationClipCompressor.Compress(animationClip, AnimationClipCompressionSettings.Default), skeletonId);
                var oldDocument = entry != null && File.Exists(FullPath(entry))
                    ? JsonHelper.ParseObject(File.ReadAllText(FullPath(entry)))
                    : null;

                byte[] Build(AssetInfo clipEntry)
                {
                    var document = SerializeAsset(asset, clipEntry.Id, clipEntry.Name);
                    if (oldDocument != null)
                    {
                        KeepWhatTheSourceDoesNotGive(oldDocument, document);
                    }

                    return Serialize(document);
                }

                Guid oldId = entry?.Id ?? Guid.Empty;
                var (target, content, created) = PlanDocument(entry,
                    Path.Combine(_directory, baseName + Constants.FileNameExtensions.SkeletonAnimation), Build);
                refusal = LoadFault(JsonHelper.ParseObject(Encoding.UTF8.GetString(content)), skeleton);
                if (refusal != null)
                {
                    return clips;
                }

                if (entry != null)
                {
                    _claimed.Add(entry.Id);
                }

                if (entry != null && target == entry && oldDocument != null)
                {
                    NoteReplacedMovement(entry, oldDocument, JsonHelper.ParseObject(Encoding.UTF8.GetString(content)));
                }

                _products.Add(new ImportSourceProduct(target.Id, ImportedProductRole.Clip, sourceName,
                    ImportSourceStore.ComputeHash(target.FileName, content), created));
                clips.Add((oldId, target.Id));
            }

            return clips;
        }

        private AssetInfo? MatchClip(SkinnedMeshAsset oldAsset, string sourceName, int order, string baseName)
        {
            if (_record != null)
            {
                var recorded = _record.Products
                    .Where(product => product.Role == ImportedProductRole.Clip && product.SourceName == sourceName)
                    .Skip(order)
                    .FirstOrDefault();
                return recorded == null ? null : AssetCatalog.Get(recorded.AssetId);
            }

            // Without a record, the clip of the model that has the name the import would have given.
            var named = oldAsset.AnimationClipAssetIds.Where(id => !_claimed.Contains(id))
                .Select(AssetCatalog.Get)
                .Where(entry => entry != null)
                .Select(entry => (Entry: entry!, Stem: Path.GetFileNameWithoutExtension(entry!.FileName)))
                .ToList();
            var exact = named.FirstOrDefault(clip => string.Equals(clip.Stem, baseName, StringComparison.OrdinalIgnoreCase));
            return exact.Entry ?? named.FirstOrDefault(clip => clip.Stem.StartsWith(baseName + "_", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(clip.Stem.AsSpan(baseName.Length + 1), out _)).Entry;
        }

        // The source wins over a movement corrected by hand in the clip: the author is told.
        private void NoteReplacedMovement(AssetInfo entry, JObject oldDocument, JObject document)
        {
            if (JToken.DeepEquals(oldDocument["joint_tracks"], document["joint_tracks"]))
            {
                return;
            }

            var recorded = _record?.Products.FirstOrDefault(product => product.AssetId == entry.Id);
            if (recorded == null)
            {
                _report.Notes.Add($"The movement of '{entry.FileName}' is replaced by the one of the source.");
            }
            else if (ImportSourceStore.ComputeHash(FullPath(entry), File.ReadAllBytes(FullPath(entry))) != recorded.Hash)
            {
                _report.Notes.Add($"'{entry.FileName}' was changed by hand since the last import: its movement is now the one of the source. Its events are kept.");
            }
        }

        // The events, and any key the import does not write, are the author's.
        private static void KeepWhatTheSourceDoesNotGive(JObject oldDocument, JObject document)
        {
            if (oldDocument["events"] is { } events)
            {
                document["events"] = events.DeepClone();
            }

            foreach (var property in oldDocument.Properties())
            {
                if (document[property.Name] == null && property.Name != "loop_period_seconds")
                {
                    document[property.Name] = property.Value.DeepClone();
                }
            }
        }

        // Why the game could not load this clip with that skeleton; null when it can.
        private static string? LoadFault(JObject document, SkeletonDefinition skeleton)
        {
            try
            {
                var clip = new AnimationClipAsset();
                clip.Load(document);
                AnimationAssetDataConverter.CreateAnimationClip(clip, skeleton);
                return null;
            }
            catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or FormatException)
            {
                return exception.Message;
            }
        }

        // The clip list of the model: the one of before without what no longer loads, then the new clips.
        private List<Guid> ListClips(SkinnedMeshAsset oldAsset, List<(Guid OldId, Guid Id)> clipIds, Guid skeletonId,
            SkeletonDefinition skeleton)
        {
            var oldIds = oldAsset.AnimationClipAssetIds.ToList();
            if (oldAsset.DefaultAnimationClipAssetId != Guid.Empty && !oldIds.Contains(oldAsset.DefaultAnimationClipAssetId))
            {
                oldIds.Insert(0, oldAsset.DefaultAnimationClipAssetId);
            }

            var listed = new List<Guid>();
            foreach (var oldId in oldIds)
            {
                // The new id is listed already when a stopped reimport wrote the model.
                var fromSource = clipIds.FirstOrDefault(clip => clip.OldId == oldId || clip.Id == oldId);
                if (fromSource.Id != Guid.Empty)
                {
                    listed.Add(fromSource.Id);
                    continue;
                }

                var entry = AssetCatalog.Get(oldId);
                if (entry == null || !File.Exists(FullPath(entry)))
                {
                    _report.Notes.Add($"Clip {oldId} is taken out of the model: its file cannot be found.");
                    continue;
                }

                var document = JsonHelper.ParseObject(File.ReadAllText(FullPath(entry)));
                string? fault = (string?)document["skeleton_asset_id"] == skeletonId.ToString()
                    ? LoadFault(document, skeleton)
                    : "it is on another skeleton";
                if (fault == null)
                {
                    listed.Add(oldId);
                }
                else
                {
                    _report.Notes.Add($"'{entry.FileName}' is taken out of the model, its file is kept: {fault}");
                }
            }

            listed.AddRange(clipIds.Where(clip => clip.OldId == Guid.Empty).Select(clip => clip.Id));
            return listed.Distinct().ToList();
        }

        private void NoteModelEvents(SkinnedMeshAsset oldAsset, List<Guid> listed, SkeletonDefinition skeleton)
        {
            var names = _riggedModel.AnimationClips.Select(clip => clip.Name).ToHashSet(StringComparer.Ordinal);
            foreach (var clipEvents in oldAsset.AnimationEvents)
            {
                if (!names.Contains(clipEvents.ClipName))
                {
                    _report.Notes.Add($"The events the model adds to clip '{clipEvents.ClipName}' are kept, but the source no longer has that clip.");
                }

                var lostBones = clipEvents.Events
                    .Select(animationEvent => animationEvent.Sound?.BoneName)
                    .Where(bone => !string.IsNullOrEmpty(bone) && !skeleton.TryGetJointIndex(bone, out _))
                    .Distinct()
                    .ToList();
                if (lostBones.Count > 0)
                {
                    _report.Notes.Add($"The events the model adds to clip '{clipEvents.ClipName}' place a sound on a bone that is gone: {string.Join(", ", lostBones)}.");
                }
            }
        }

        // ---- geometry and model ----

        private Guid PlanGeometry(Guid oldGeometryId, bool keepFile)
        {
            var current = AssetCatalog.Get(oldGeometryId);
            bool isTheCopy = current?.Id == _source.Id;
            if (isTheCopy && _glbPath == null)
            {
                return _source.Id;
            }

            string glbName = Path.Combine(_directory, _baseName + ".glb");
            // The geometry of the import: the one of the record, or without a record one that has the name the import gives.
            var own = _record == null
                ? current != null && !isTheCopy && IsNumberedCopy(FullPath(current), glbName) ? current : null
                : _record.Products.Where(product => product.Role == ImportedProductRole.Geometry)
                    .Select(product => AssetCatalog.Get(product.AssetId))
                    .FirstOrDefault(entry => entry != null);
            var left = current != null && !isTheCopy && current.Id != own?.Id ? current : null;
            if (own != null)
            {
                string path = FullPath(own);
                bool exists = File.Exists(path);
                bool mayWrite = !exists || IsOwnFile(own.Id) && !_sharedIds.Contains(own.Id);
                bool keep = keepFile && exists && SameEmbeddedImages(path, _glbPath);
                byte[] wanted = keep ? File.ReadAllBytes(path) : ReadGlb();
                if (mayWrite || SameContent(path, wanted))
                {
                    if (exists && !SameContent(path, wanted))
                    {
                        NoteReplacedGeometry(own);
                    }

                    Write(path, wanted);
                    if (left != null)
                    {
                        _report.Notes.Add($"The model used '{left.FileName}', which is left as it is: it uses '{own.FileName}' again.");
                    }

                    AddGeometry(own, ImportSourceStore.ComputeHash(path, wanted), IsOwnFile(own.Id) || !exists);
                    return own.Id;
                }

                left = own;
            }

            // The .glb a stopped reimport wrote: the model already names the id it was to take.
            string? orphan = IsUnknownId(oldGeometryId) ? Candidates(glbName).FirstOrDefault() : null;
            string freePath = orphan ?? FreePath(glbName);
            var target = Register(freePath, _baseName, orphan == null ? null : oldGeometryId);
            byte[] content = ReadGlb();
            Write(freePath, content);
            _report.Added.Add(target.FileName);
            if (left != null)
            {
                NoteLeftAlone(target, left);
            }

            AddGeometry(target, ImportSourceStore.ComputeHash(freePath, content), true);
            return target.Id;
        }

        // The conversion of the source wins over a .glb retouched by hand: the author is told.
        private void NoteReplacedGeometry(AssetInfo entry)
        {
            var recorded = _record?.Products.FirstOrDefault(product => product.AssetId == entry.Id);
            if (recorded == null)
            {
                _report.Notes.Add($"'{entry.FileName}' is replaced by the conversion of the source.");
            }
            else if (ImportSourceStore.ComputeHash(FullPath(entry), File.ReadAllBytes(FullPath(entry))) != recorded.Hash)
            {
                _report.Notes.Add($"'{entry.FileName}' was changed by hand since the last import: it is now the conversion of the source.");
            }
        }

        private void AddGeometry(AssetInfo target, string hash, bool created)
        {
            _products.Add(new ImportSourceProduct(target.Id, ImportedProductRole.Geometry, Path.GetFileName(target.FileName), hash, created));
        }

        // The geometry as one .glb, for a model whose geometry is not its copy of the source.
        private byte[] ReadGlb()
        {
            if (_glbPath != null)
            {
                return File.ReadAllBytes(_glbPath);
            }

            if (string.Equals(Path.GetExtension(_originalPath), ".glb", StringComparison.OrdinalIgnoreCase))
            {
                return File.ReadAllBytes(_originalPath);
            }

            string packed = CreateTemporaryGlbPath();
            try
            {
                GltfExternalFiles.PackIntoGlb(_originalPath, packed);
                return File.ReadAllBytes(packed);
            }
            finally
            {
                TryDeleteFile(packed);
            }
        }

        // hero.glb or hero_2.glb, the names the import gives.
        private static bool IsNumberedCopy(string path, string firstPath)
        {
            string stem = Path.GetFileNameWithoutExtension(path);
            string first = Path.GetFileNameWithoutExtension(firstPath);
            return string.Equals(Path.GetExtension(path), Path.GetExtension(firstPath), StringComparison.OrdinalIgnoreCase)
                && IsSameFullPath(Path.GetDirectoryName(path)!, Path.GetDirectoryName(firstPath)!)
                && (string.Equals(stem, first, StringComparison.OrdinalIgnoreCase)
                    || stem.StartsWith(first + "_", StringComparison.OrdinalIgnoreCase) && int.TryParse(stem.AsSpan(first.Length + 1), out _));
        }

        // A converted source holds its images inside the .glb: an image file the source cites may have changed on its own.
        private static bool SameEmbeddedImages(string glbPath, string? newGlbPath)
        {
            if (newGlbPath == null)
            {
                return false;
            }

            var before = ModelRoot.Load(glbPath).LogicalImages;
            var after = ModelRoot.Load(newGlbPath).LogicalImages;
            return before.Count == after.Count
                && before.Zip(after).All(pair => pair.First.Content.Content.Span.SequenceEqual(pair.Second.Content.Content.Span));
        }

        private void PlanModel(JObject oldModel, SkinnedMeshAsset oldAsset, Guid skeletonId, Guid geometryId, List<Guid> listed,
            List<(Guid OldId, Guid Id)> clipIds)
        {
            Guid defaultClip = oldAsset.DefaultAnimationClipAssetId;
            var replaced = clipIds.FirstOrDefault(clip => clip.OldId == defaultClip && defaultClip != Guid.Empty);
            if (replaced.Id != Guid.Empty)
            {
                defaultClip = replaced.Id;
            }

            if (defaultClip != Guid.Empty && !listed.Contains(defaultClip))
            {
                defaultClip = listed.FirstOrDefault();
            }

            var target = _model;
            byte[] content = File.ReadAllBytes(FullPath(_model));
            bool created = IsOwnFile(_model.Id);
            if (skeletonId != oldAsset.SkeletonAssetId || geometryId != oldAsset.GeometryAssetId
                || defaultClip != oldAsset.DefaultAnimationClipAssetId || !listed.SequenceEqual(oldAsset.AnimationClipAssetIds))
            {
                byte[] Build(AssetInfo entry)
                {
                    var document = (JObject)oldModel.DeepClone();
                    if (entry != _model)
                    {
                        document["id"] = entry.Id.ToString();
                        document["name"] = entry.Name;
                    }

                    document["skeleton_asset_id"] = skeletonId.ToString();
                    document["geometry_asset_id"] = geometryId.ToString();
                    if (defaultClip == Guid.Empty)
                    {
                        document.Remove("default_animation_clip_asset_id");
                    }
                    else
                    {
                        document["default_animation_clip_asset_id"] = defaultClip.ToString();
                    }

                    document["animation_clip_asset_ids"] = new JArray(listed.Select(id => (object)id.ToString()).ToArray());
                    return Serialize(document);
                }

                (target, content, created) = PlanDocument(_model, FullPath(_model), Build, isTheModel: true);
            }

            _products.Add(new ImportSourceProduct(target.Id, ImportedProductRole.Model, target.Name,
                ImportSourceStore.ComputeHash(target.FileName, content), created));
        }
    }
}
