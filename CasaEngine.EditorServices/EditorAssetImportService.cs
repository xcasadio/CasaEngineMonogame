using CasaEngine.Core.Serialization;
using System.Globalization;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Engine.Geometry;
using CasaEngine.EditorServices.Import;
using CasaEngine.EditorServices.Tiled;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using System.Text;
using ColorSpace = CasaEngine.Framework.Rendering.ColorSpace;
using Size = CasaEngine.Core.Math.Size;

namespace CasaEngine.EditorServices;

public static partial class EditorAssetImportService
{
    private const string InvalidImageReason = "an image of the file is empty or is not an image";

    public static TiledMapImportResult? LastTiledMapImportResult { get; private set; }

    /// <summary>
    /// Why the last <see cref="ImportFile(string, string, ILegacyMaterialImportProfile?, EditorAssetImportOptions)"/> imported nothing
    /// from a <c>.gltf</c> that cites a buffer or an image that cannot be imported (missing, unreadable, truncated, not a PNG or JPEG,
    /// absolute path) or whose texture only has a format the reader does not take, or from any model source the reader of the runtime
    /// refuses or the static converter makes no model of; null otherwise. The caller that copied the file into the project takes
    /// that copy back.
    /// </summary>
    public static string? LastModelImportRefusal { get; private set; }

    /// <summary>
    /// What the last <see cref="ImportFile(string, string, ILegacyMaterialImportProfile?, EditorAssetImportOptions)"/> produced or
    /// reused, for <see cref="ImportSourceStore"/> (ADR-0513); empty for a file that is not a model.
    /// </summary>
    public static IReadOnlyList<ImportedProduct> LastImportProducts => Products;

    private static readonly List<ImportedProduct> Products = new();

    /// <summary>What the last model import left out of its source, for the author to read; null when nothing was.</summary>
    public static string? LastModelImportWarning { get; private set; }

    // What the recording of the caller had created before this import: none of it is created by this one.
    private static readonly HashSet<string> CreatedBefore = new(StringComparer.OrdinalIgnoreCase);

    public static bool ImportFile(
        string sourceFilePath,
        string destinationFilePath,
        ILegacyMaterialImportProfile? legacyMaterialImportProfile = null)
        => ImportFile(sourceFilePath, destinationFilePath, legacyMaterialImportProfile, new EditorAssetImportOptions());

    /// <summary>
    /// Imports a file like <see cref="ImportFile(string, string, ILegacyMaterialImportProfile?)"/>, with import options.
    /// The material template of the options only applies to the materials of static models (ADR-0112).
    /// </summary>
    public static bool ImportFile(
        string sourceFilePath,
        string destinationFilePath,
        ILegacyMaterialImportProfile? legacyMaterialImportProfile,
        EditorAssetImportOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationFilePath);
        ArgumentNullException.ThrowIfNull(options);

        bool catalogChanged = EnsureFileAssetRegistered(destinationFilePath);
        LastTiledMapImportResult = null;
        LastModelImportRefusal = null;
        Products.Clear();
        LastModelImportWarning = null;

        // Tells which products this import created; the recording of the caller, when there is one, goes on.
        using var ownRecording = EditorCreatedPaths.Current == null ? EditorCreatedPaths.Record() : null;
        CreatedBefore.Clear();
        CreatedBefore.UnionWith(EditorCreatedPaths.Current!.Files);

        if (TiledMapImporter.IsMapFileSupported(sourceFilePath))
        {
            LastTiledMapImportResult = ImportTiledMap(sourceFilePath, destinationFilePath);
            return true;
        }

        if (!IsModelSource(sourceFilePath))
        {
            return catalogChanged;
        }

        // Before the read: the reader accepts some files whose images are cut short.
        if (RefuseModelImport(sourceFilePath, GltfExternalFiles.FindBroken(sourceFilePath)))
        {
            return catalogChanged;
        }

        // One read, by the reader of the runtime (ADR-0298): a rig becomes skeleton, clip and skinned mesh assets, anything
        // else a static model. A source no model is made of is not imported: neither the game nor the editor could show it.
        var readErrors = new List<string>();
        RiggedModel? riggedModel = ReadModelForImport(sourceFilePath, out string? temporaryGlbPath, out string readFilePath, readErrors);

        try
        {
            if (riggedModel == null)
            {
                RefuseUnreadModel(sourceFilePath, readFilePath, readErrors);
                return catalogChanged;
            }

            if (IsRig(riggedModel))
            {
                // Only the .gltf is copied into the project, and the game reads the geometry of a rig from there.
                if (temporaryGlbPath == null && GltfExternalFiles.CitesFiles(sourceFilePath))
                {
                    temporaryGlbPath = CreateTemporaryGlbPath();
                    GltfExternalFiles.PackIntoGlb(sourceFilePath, temporaryGlbPath);
                }

                ImportSeparatedAnimationAssets(destinationFilePath, riggedModel, temporaryGlbPath);
                return true;
            }

            StaticModelImportResult? result = ConvertOrRefuse(riggedModel, sourceFilePath, readFilePath, legacyMaterialImportProfile);
            return result == null ? catalogChanged : WriteStaticModel(result, destinationFilePath, options) || catalogChanged;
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

    // Whatever the reader's reason. It names the file it read, which is the temporary .glb of a converted source.
    private static void RefuseUnreadModel(string sourceFilePath, string readFilePath, List<string> readErrors)
    {
        string reason = ReadReason(readErrors).Replace(readFilePath, sourceFilePath);
        List<string> images = reason == InvalidImageReason ? GltfExternalFiles.FindNotImages(sourceFilePath) : [];
        if (images.Count == 0 && IsTextureReason(reason))
        {
            images = GltfExternalFiles.FindUnsupported(sourceFilePath);
        }

        RefuseModelImport(sourceFilePath, images.Count > 0 ? images : [reason]);
    }

    private static StaticModelImportResult? ConvertOrRefuse(RiggedModel riggedModel, string sourceFilePath, string readFilePath,
        ILegacyMaterialImportProfile? legacyMaterialImportProfile)
    {
        var conversionErrors = new List<string>();
        StaticModelImportResult? result;
        using (Logs.CaptureErrors(conversionErrors))
        {
            result = RiggedModelToStaticModelConverter.Convert(riggedModel, readFilePath, legacyMaterialImportProfile);
        }

        if (result == null)
        {
            RefuseModelImport(sourceFilePath, [ReadReason(conversionErrors).Replace(readFilePath, sourceFilePath)]);
        }

        return result;
    }

    // Whether the reader refuses for a texture, so that an image it does not support is the cause and is named instead of the
    // reason. A file may hold such an image and be refused for something else.
    private static bool IsTextureReason(string reason)
    {
        if (reason == InvalidImageReason || reason.Contains("texture image is missing or empty", StringComparison.Ordinal))
        {
            return true;
        }

        return reason.Contains("'EXT_texture_webp'", StringComparison.Ordinal)
               || reason.Contains("'KHR_texture_basisu'", StringComparison.Ordinal)
               || reason.Contains("'MSFT_texture_dds'", StringComparison.Ordinal);
    }

    // Records why nothing is imported from this source, for the caller to take its copy back; false with nothing to say.
    private static bool RefuseModelImport(string sourceFilePath, List<string> faults)
    {
        if (faults.Count == 0)
        {
            return false;
        }

        LastModelImportRefusal = $"'{Path.GetFileName(sourceFilePath)}' is not imported: {string.Join(", ", faults).TrimEnd('.')}.";
        Logs.WriteError(LastModelImportRefusal);
        return true;
    }

    // The reader returns right after the error that makes it refuse, so that one is the last. An exception is logged with its type
    // and its call stack: only its message is kept, without the advice SharpGLTF ends it with.
    private static string ReadReason(List<string> readErrors)
    {
        if (readErrors.Count == 0)
        {
            return "the glTF reader of the runtime refuses it";
        }

        string line = readErrors[^1].Split('\n')[0].Trim();
        int type = line.IndexOf("Exception: ", StringComparison.Ordinal);
        line = type < 0 ? line : line[(type + "Exception: ".Length)..];
        int advice = line.IndexOf("Model generated by", StringComparison.Ordinal);
        line = advice < 0 ? line : line[..advice];

        // Two messages of SharpGLTF that do not say what is wrong. The first one has both causes.
        const string Extensions = "Extensions: ";
        if (line.StartsWith(Extensions, StringComparison.Ordinal))
        {
            return $"the glTF extension '{line[Extensions.Length..].Trim()}' is not supported, or is used without being listed in extensionsUsed";
        }

        return line.Contains("Must be a valid image", StringComparison.Ordinal) ? InvalidImageReason : line;
    }

    private static bool WriteStaticModel(StaticModelImportResult result, string destinationFilePath, EditorAssetImportOptions options)
    {
        var model = result.Model;
        if (model.RootNode == null && model.Meshes.Count == 0)
        {
            return false;
        }

        var importedTextureAssets = ImportTextureAssets(result.Materials, destinationFilePath, options.MaterialTemplate, result.EmbeddedImages);
        ApplyDiffuseTextureSlots(model, importedTextureAssets.DiffuseTextureAssetIdsByMaterialIndex);

        string staticModelFullPath = Path.ChangeExtension(destinationFilePath, Constants.FileNameExtensions.StaticModel);
        string staticModelRelativePath = GetRelativeProjectPath(staticModelFullPath);
        string staticModelName = Path.GetFileNameWithoutExtension(staticModelFullPath);

        model.Name = staticModelName;
        model.FileName = staticModelRelativePath;

        // Read before the materials are chosen: the model is still without them, and so is what it is compared with.
        var ownMaterialIds = FindMaterialsOfTheSameModel(staticModelFullPath, SerializeAsset(model, Guid.Empty, staticModelName));
        ApplyMaterialImports(model, result.Materials, importedTextureAssets, destinationFilePath, options.MaterialTemplate, ownMaterialIds);

        string staticModelDirectory = Path.GetDirectoryName(staticModelFullPath)!;
        EditorCreatedPaths.CreateDirectory(staticModelDirectory);
        var staticModelAsset = SaveImportedDocument(
            staticModelDirectory,
            Path.GetFileName(staticModelFullPath),
            staticModelName,
            SerializeAsset(model, Guid.Empty, staticModelName),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        NoteProduct(staticModelAsset.Id, ImportedProductRole.StaticModel, staticModelName);
        foreach (var mesh in model.Meshes)
        {
            NoteProduct(mesh.MaterialAssetId, ImportedProductRole.Part, mesh.SlotName);
        }

        return true;
    }

    public static TiledMapImportResult ImportTiledMap(string sourceFilePath, string destinationFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationFilePath);

        EnsureFileAssetRegistered(destinationFilePath);

        var tiledMap = new TiledMapImporter().Import(sourceFilePath);
        return ImportTiledMapDocument(tiledMap, destinationFilePath, null);
    }

    /// <summary>
    /// Imports a Tiled JSON map (.tmj) from its text, without reading any file of the source. Produces the same assets as
    /// <see cref="ImportTiledMap"/> given the same map, tilesets and images.
    /// The bytes returned by <paramref name="readImage"/> are written to the destination texture file, also when the logical image
    /// path is that destination path (the path entry skips the copy in that case). They are not written when the image comes from
    /// elsewhere and the folder already holds the same bytes under its name or a numbered one: that file is reused. A file with
    /// another content at another path is not overwritten: the image takes a free name.
    /// The resolver must return a non-null <see cref="TiledTilesetReference"/> whose tile size and FirstGid match the request: a null
    /// return throws <see cref="InvalidOperationException"/> ("The resolver returned no tileset for '&lt;source&gt;'."), a FirstGid
    /// mismatch throws <see cref="InvalidOperationException"/>, a tile size mismatch <see cref="NotSupportedException"/>. An exception
    /// thrown by the resolver propagates unchanged (a caller that wants the path entry's <see cref="FileNotFoundException"/> throws it itself).
    /// </summary>
    /// <param name="mapJsonText">The text of the .tmj.</param>
    /// <param name="mapFilePath">The logical path of the map, used to resolve the relative tileset and image paths.</param>
    /// <param name="resolveExternalTileset">Returns the import model of an external tileset (see <see cref="TiledMapImporter.ReadTilesetJson"/>).</param>
    /// <param name="readImage">Receives <see cref="TiledTilesetReference.ImageFilePath"/> and returns the image bytes, or null when the image does not exist.</param>
    /// <param name="destinationFilePath">The destination .tmj path in the project; the imported assets are written next to it.</param>
    public static TiledMapImportResult ImportTiledMapContent(
        string mapJsonText,
        string mapFilePath,
        Func<TiledExternalTilesetRequest, TiledTilesetReference> resolveExternalTileset,
        Func<string, byte[]?> readImage,
        string destinationFilePath)
    {
        ArgumentNullException.ThrowIfNull(mapJsonText);
        ArgumentException.ThrowIfNullOrWhiteSpace(mapFilePath);
        ArgumentNullException.ThrowIfNull(resolveExternalTileset);
        ArgumentNullException.ThrowIfNull(readImage);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationFilePath);

        EnsureFileAssetRegistered(destinationFilePath);

        var tiledMap = TiledMapImporter.ImportJson(mapJsonText, mapFilePath, resolveExternalTileset);
        return ImportTiledMapDocument(tiledMap, destinationFilePath, readImage);
    }

    // readImage null: the images are files, read and copied from disc. Otherwise the bytes come from readImage.
    private static TiledMapImportResult ImportTiledMapDocument(
        TiledMapImportDocument tiledMap,
        string destinationFilePath,
        Func<string, byte[]?>? readImage)
    {
        var mapBaseName = Path.GetFileNameWithoutExtension(destinationFilePath);
        var importedAssetsDirectory = Path.GetDirectoryName(destinationFilePath)!;
        EditorCreatedPaths.CreateDirectory(importedAssetsDirectory);

        var importedTexturesBySourcePath = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var usedTextureFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var usedTileSetFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tileSetAssetIds = new List<Guid>(tiledMap.Tilesets.Count);
        var createdAssetFileNames = new List<string>(tiledMap.Tilesets.Count + 4);

        for (var tilesetIndex = 0; tilesetIndex < tiledMap.Tilesets.Count; tilesetIndex++)
        {
            var tiledTileset = tiledMap.Tilesets[tilesetIndex];
            var textureAssetId = ImportTexture(
                tiledTileset.ImageFilePath,
                importedAssetsDirectory,
                mapBaseName,
                importedTexturesBySourcePath,
                usedTextureFileNames,
                true,
                readImage);

            if (textureAssetId == Guid.Empty)
            {
                throw new FileNotFoundException("Unable to import Tiled tileset image.", tiledTileset.ImageFilePath);
            }

            var tileSetFileName = CreateTileSetFileName(mapBaseName, tiledTileset.Name, tiledMap.Tilesets.Count == 1);
            var tileSetAssetName = CreateTileSetAssetName(mapBaseName, tiledTileset.Name, tiledMap.Tilesets.Count == 1, tilesetIndex);
            var tileSetData = CreateTileSetData(tiledTileset, new AssetInfo(Guid.Empty) { Name = tileSetAssetName }, textureAssetId);
            var tileSet = SaveImportedDocument(
                importedAssetsDirectory,
                tileSetFileName,
                tileSetAssetName,
                SerializeAsset(tileSetData, Guid.Empty, tileSetAssetName),
                usedTileSetFileNames);
            tileSetAssetIds.Add(tileSet.Id);
            createdAssetFileNames.Add(tileSet.FileName);
        }

        var tileMapData = CreateTileMapData(tiledMap, new AssetInfo(Guid.Empty) { Name = mapBaseName }, tileSetAssetIds);
        var tileMapRelativePath = SaveImportedDocument(
            importedAssetsDirectory,
            mapBaseName + Constants.FileNameExtensions.TileMap,
            mapBaseName,
            SerializeAsset(tileMapData, Guid.Empty, mapBaseName),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)).FileName;

        EditorAssetCatalogService.Save();

        createdAssetFileNames.Insert(0, tileMapRelativePath);

        foreach (var importedTextureAssetId in importedTexturesBySourcePath.Values)
        {
            var textureAssetInfo = AssetCatalog.Get(importedTextureAssetId);
            if (textureAssetInfo != null)
            {
                createdAssetFileNames.Add(textureAssetInfo.FileName);
            }
        }

        return new TiledMapImportResult(createdAssetFileNames, tiledMap.Warnings);
    }

    private static TileSetData CreateTileSetData(TiledTilesetReference tiledTileset, AssetInfo tileSetAssetInfo, Guid textureAssetId)
    {
        var tileSetData = new TileSetData
        {
            Name = tileSetAssetInfo.Name,
            FileName = tileSetAssetInfo.FileName,
            SpriteSheetAssetId = textureAssetId,
            TileSize = new Size(tiledTileset.TileWidth, tiledTileset.TileHeight),
        };

        for (var tileIndex = 0; tileIndex < tiledTileset.TileCount; tileIndex++)
        {
            var column = tileIndex % tiledTileset.Columns;
            var row = tileIndex / tiledTileset.Columns;
            TileData tileData;
            if (tiledTileset.AnimationsByTileId.TryGetValue(tileIndex, out var animationFrames))
            {
                var animatedTileData = new AnimatedTileData();
                for (var frameIndex = 0; frameIndex < animationFrames.Count; frameIndex++)
                {
                    var animationFrame = animationFrames[frameIndex];
                    animatedTileData.Frames.Add(new AnimatedTileFrameData
                    {
                        TileId = animationFrame.TileId,
                        DurationMilliseconds = animationFrame.DurationMilliseconds,
                    });
                }

                tileData = animatedTileData;
            }
            else
            {
                tileData = new StaticTileData
                {
                    Location = new Rectangle(
                        column * tiledTileset.TileWidth,
                        row * tiledTileset.TileHeight,
                        tiledTileset.TileWidth,
                        tiledTileset.TileHeight),
                };
            }

            tileData.Id = tileIndex;
            tileData.CollisionType = TileCollisionType.None;
            tileData.IsBreakable = false;

            if (tileData is AnimatedTileData animatedTileDataWithLocation)
            {
                animatedTileDataWithLocation.Location = new Rectangle(
                    column * tiledTileset.TileWidth,
                    row * tiledTileset.TileHeight,
                    tiledTileset.TileWidth,
                    tiledTileset.TileHeight);
            }

            if (tiledTileset.CollisionByTileId.TryGetValue(tileIndex, out var collision))
            {
                tileData.CollisionType = TileCollisionType.Blocked;
                tileData.CollisionShape = new Collision2d
                {
                    //The tile runtime picks its own profile from the tile collision type.
                    ProfileName = string.Empty,
                    LocalPosition = GetCollisionPosition(collision),
                    Rotation = collision.Rotation,
                    Shape = new ShapeRectangle(collision.Width, collision.Height),
                };
            }

            if (tiledTileset.CustomPropertiesByTileId.TryGetValue(tileIndex, out var customProperties))
            {
                CopyCustomProperties(customProperties, tileData.CustomProperties);
            }

            tileSetData.AddTile(tileData);
        }

        return tileSetData;
    }

    // Tiled turns a rectangle around its top left corner, Collision2d around its centre: the position is the one which,
    // turned around the centre, covers what Tiled shows.
    private static Vector2 GetCollisionPosition(TiledTileCollision collision)
    {
        if (collision.Rotation == 0f)
        {
            return new Vector2(collision.X, collision.Y);
        }

        var (sin, cos) = MathF.SinCos(MathHelper.ToRadians(collision.Rotation));
        var halfWidth = collision.Width / 2f;
        var halfHeight = collision.Height / 2f;
        return new Vector2(
            collision.X + halfWidth * cos - halfHeight * sin - halfWidth,
            collision.Y + halfWidth * sin + halfHeight * cos - halfHeight);
    }

    private static TileMapData CreateTileMapData(TiledMapImportDocument tiledMap, AssetInfo tileMapAssetInfo, IReadOnlyList<Guid> tileSetAssetIds)
    {
        var tileMapData = new TileMapData
        {
            Name = tileMapAssetInfo.Name,
            FileName = tileMapAssetInfo.FileName,
            MapSize = new Size(tiledMap.Width, tiledMap.Height),
        };
        for (var tileSetIndex = 0; tileSetIndex < tileSetAssetIds.Count; tileSetIndex++)
        {
            tileMapData.TileSetDataAssetIds.Add(tileSetAssetIds[tileSetIndex]);
        }

        CopyCustomProperties(tiledMap.CustomProperties, tileMapData.CustomProperties);

        foreach (var tiledLayer in tiledMap.Layers)
        {
            var layerData = new TileMapLayerData
            {
                Name = tiledLayer.Name,
                zOffset = tiledLayer.ZOffset,
                tiles = new List<int>(tiledLayer.Tiles),
                tileSources = new List<int>(tiledLayer.TileSourceIndices),
                tileFlags = new List<TileCellFlags>(tiledLayer.TileFlags),
            };
            CopyCustomProperties(tiledLayer.CustomProperties, layerData.CustomProperties);
            tileMapData.Layers.Add(layerData);
        }

        foreach (var tiledObjectLayer in tiledMap.ObjectLayers)
        {
            var objectLayerData = new TileMapObjectLayerData
            {
                Name = tiledObjectLayer.Name,
                zOffset = tiledObjectLayer.ZOffset,
            };
            CopyCustomProperties(tiledObjectLayer.CustomProperties, objectLayerData.CustomProperties);

            for (var objectIndex = 0; objectIndex < tiledObjectLayer.Objects.Count; objectIndex++)
            {
                var tiledObject = tiledObjectLayer.Objects[objectIndex];
                var objectData = new TileMapObjectData
                {
                    Id = tiledObject.Id,
                    Name = string.IsNullOrWhiteSpace(tiledObject.Name) ? null : tiledObject.Name,
                    Type = string.IsNullOrWhiteSpace(tiledObject.Type) ? null : tiledObject.Type,
                    X = tiledObject.X,
                    Y = tiledObject.Y,
                    Width = tiledObject.Width,
                    Height = tiledObject.Height,
                };
                CopyCustomProperties(tiledObject.CustomProperties, objectData.CustomProperties);
                objectLayerData.Objects.Add(objectData);
            }

            tileMapData.ObjectLayers.Add(objectLayerData);
        }

        tileMapData.Validate();
        return tileMapData;
    }

    private static void CopyCustomProperties(Dictionary<string, string> source, Dictionary<string, string> destination)
    {
        foreach (var customProperty in source)
        {
            destination[customProperty.Key] = customProperty.Value;
        }
    }

    private static string CreateTileSetFileName(string mapBaseName, string tiledTilesetName, bool isSingleTileset)
    {
        return (isSingleTileset ? mapBaseName : SanitizeFileName(tiledTilesetName)) + Constants.FileNameExtensions.TileSet;
    }

    private static string CreateTileSetAssetName(string mapBaseName, string tiledTilesetName, bool isSingleTileset, int tilesetIndex)
    {
        if (isSingleTileset)
        {
            return mapBaseName + "_TileSet";
        }

        var sanitizedTilesetName = SanitizeFileName(tiledTilesetName);
        if (string.IsNullOrWhiteSpace(sanitizedTilesetName) || string.Equals(sanitizedTilesetName, "Material", StringComparison.Ordinal))
        {
            sanitizedTilesetName = $"Tileset_{tilesetIndex + 1}";
        }

        return $"{mapBaseName}_{sanitizedTilesetName}";
    }

    internal static bool IsModelSource(string sourceFilePath)
    {
        return new GltfRiggedModelReader(null, null).IsFileSupported(sourceFilePath) || AssimpToGltfConverter.RequiresConversion(sourceFilePath);
    }

    // The animations of morph weights are not among those of the model (GltfRiggedModelReader.ReadMorphTargets): a file that has no
    // other animation and no skeleton is a static model (ADR-0410).
    private static bool IsRig(RiggedModel riggedModel)
    {
        bool hasRealBones = riggedModel.NumberOfBonesInUse > 1;
        bool hasAnimations = riggedModel.AnimationClips.Count > 0 || riggedModel.OriginalAnimations.Count > 0;
        return hasRealBones || hasAnimations;
    }

    /// <summary>
    /// Reads a model source with the glTF reader of the runtime, converting a non-glTF source to a temporary <c>.glb</c> first
    /// (<paramref name="temporaryGlbPath"/>, deleted by the caller). The reader also reads the meshes no node uses and the
    /// materials no primitive uses, which the static model keeps. Returns null, after logging why, when the reader refuses the file.
    /// </summary>
    private static RiggedModel? ReadModelForImport(string sourceFilePath, out string? temporaryGlbPath, out string readFilePath,
        List<string>? readErrors = null, ICollection<string>? missingTextures = null)
    {
        var reader = new GltfRiggedModelReader(null, null)
        {
            ReadUnplacedMeshes = true,
            ReadUnusedMaterials = true,
            ReadMorphTargets = true,
        };

        temporaryGlbPath = null;
        readFilePath = sourceFilePath;
        if (!reader.IsFileSupported(sourceFilePath))
        {
            temporaryGlbPath = CreateTemporaryGlbPath();
            AssimpToGltfConverter.Convert(sourceFilePath, temporaryGlbPath, out string? warning, missingTextures);
            LastModelImportWarning = warning;
            readFilePath = temporaryGlbPath;
        }

        RiggedModel? riggedModel;
        try
        {
            using (Logs.CaptureErrors(readErrors ?? []))
            {
                riggedModel = reader.LoadAsset(readFilePath);
            }
        }
        catch (Exception exception)
        {
            readErrors?.Add(exception.Message);
            Logs.WriteError($"Model '{sourceFilePath}' could not be read, nothing is imported: {exception.Message}");
            return null;
        }

        if (riggedModel == null)
        {
            Logs.WriteError($"Model '{sourceFilePath}' is refused by the glTF reader of the runtime (see the error above), nothing is imported.");
        }

        return riggedModel;
    }

    /// <summary>
    /// The static model and the imported materials <see cref="ImportFile(string, string, ILegacyMaterialImportProfile?, EditorAssetImportOptions)"/>
    /// builds from a source file that is not imported as a rig, before any texture or material asset is written; null when the
    /// glTF reader of the runtime refuses the file. Writes no file: tooling reads a model source through it the way the import does
    /// (ADR-0320).
    /// </summary>
    public static StaticModelImportResult? ReadStaticModel(string sourceFilePath, ILegacyMaterialImportProfile? legacyMaterialImportProfile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);
        RiggedModel? riggedModel = ReadModelForImport(sourceFilePath, out string? temporaryGlbPath, out string readFilePath);
        try
        {
            return riggedModel == null
                ? null
                : RiggedModelToStaticModelConverter.Convert(riggedModel, readFilePath, legacyMaterialImportProfile);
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

    private static string CreateTemporaryGlbPath()
    {
        string temporaryDirectory = Path.Combine(Path.GetTempPath(), "CasaEngineImport");
        Directory.CreateDirectory(temporaryDirectory);
        return Path.Combine(temporaryDirectory, Guid.NewGuid().ToString("N") + ".glb");
    }

    private static void TryDeleteFile(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
        catch
        {
            // Best-effort cleanup of the temporary conversion artifact.
        }
    }

    /// <summary>
    /// Writes the skeleton, animation clip and skinned mesh assets of <paramref name="riggedModel"/> next to
    /// <paramref name="destinationFilePath"/>. The runtime reads the geometry as glTF only: when the source was
    /// converted, or is a <c>.gltf</c> that cites other files (ADR-0517), <paramref name="convertedGlbPath"/> is kept next to the
    /// source as <c>&lt;name&gt;.glb</c>, registered
    /// in the catalog, and becomes the geometry of the skinned mesh; otherwise the source itself is the geometry.
    /// </summary>
    private static void ImportSeparatedAnimationAssets(string destinationFilePath, RiggedModel riggedModel, string? convertedGlbPath)
    {
        ArgumentNullException.ThrowIfNull(riggedModel);

        string modelBaseName = Path.GetFileNameWithoutExtension(destinationFilePath);
        string geometryFullPath = destinationFilePath;
        if (convertedGlbPath != null)
        {
            geometryFullPath = SaveConvertedGeometry(convertedGlbPath, Path.ChangeExtension(destinationFilePath, ".glb"));
            EnsureFileAssetRegistered(geometryFullPath);
        }

        string geometryRelativePath = GetRelativeProjectPath(geometryFullPath);
        var geometryAssetInfo = AssetCatalog.GetByFileName(geometryRelativePath)
            ?? EnsureAssetInfo(geometryRelativePath, modelBaseName);
        if (convertedGlbPath != null)
        {
            NoteProduct(geometryAssetInfo.Id, ImportedProductRole.Geometry, Path.GetFileName(geometryFullPath));
        }

        Guid skeletonAssetId = Guid.Empty;
        string animationDirectory = Path.GetDirectoryName(destinationFilePath)!;
        EditorCreatedPaths.CreateDirectory(animationDirectory);
        string modelFullPath = Path.ChangeExtension(destinationFilePath, Constants.FileNameExtensions.Model);
        var ownAnimationIds = FindAnimationAssetsOfTheSameModel(modelFullPath, geometryAssetInfo.Id);
        var usedAnimationFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (riggedModel.SkeletonDefinition != null)
        {
            var skeletonAsset = AnimationAssetDataConverter.CreateSkeletonAsset(riggedModel.SkeletonDefinition);
            skeletonAssetId = SaveImportedDocument(
                animationDirectory,
                modelBaseName + Constants.FileNameExtensions.Skeleton,
                modelBaseName,
                SerializeAsset(skeletonAsset, Guid.Empty, modelBaseName),
                usedAnimationFileNames,
                ownAnimationIds.Contains).Id;
            NoteProduct(skeletonAssetId, ImportedProductRole.Skeleton, modelBaseName);
        }

        var clipAssetIds = new List<Guid>(riggedModel.AnimationClips.Count);
        for (var clipIndex = 0; clipIndex < riggedModel.AnimationClips.Count; clipIndex++)
        {
            var animationClip = riggedModel.AnimationClips[clipIndex];
            string clipBaseName = string.IsNullOrWhiteSpace(animationClip.Name)
                ? $"{modelBaseName}_{clipIndex + 1}"
                : $"{modelBaseName}_{SanitizeFileName(animationClip.Name)}";
            var compressedClip = AnimationClipCompressor.Compress(animationClip, AnimationClipCompressionSettings.Default);
            var clipAsset = AnimationAssetDataConverter.CreateAnimationClipAsset(compressedClip, skeletonAssetId);
            clipAssetIds.Add(SaveImportedDocument(
                animationDirectory,
                clipBaseName + Constants.FileNameExtensions.SkeletonAnimation,
                clipBaseName,
                SerializeAsset(clipAsset, Guid.Empty, clipBaseName),
                usedAnimationFileNames,
                ownAnimationIds.Contains).Id);
            NoteProduct(clipAssetIds[^1], ImportedProductRole.Clip, animationClip.Name ?? string.Empty);
        }

        string modelAssetName = Path.GetFileNameWithoutExtension(modelFullPath);
        var skinnedMeshAsset = new SkinnedMeshAsset
        {
            SkeletonAssetId = skeletonAssetId,
            GeometryAssetId = geometryAssetInfo.Id,
            DefaultAnimationClipAssetId = clipAssetIds.Count > 0 ? clipAssetIds[0] : Guid.Empty,
        };

        for (var clipIndex = 0; clipIndex < clipAssetIds.Count; clipIndex++)
        {
            skinnedMeshAsset.AnimationClipAssetIds.Add(clipAssetIds[clipIndex]);
        }

        // A model with events the author added has another content: it is left as it is (ADR-0445).
        var modelAsset = SaveImportedDocument(
            animationDirectory,
            Path.GetFileName(modelFullPath),
            modelAssetName,
            SerializeAsset(skinnedMeshAsset, Guid.Empty, modelAssetName),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        NoteProduct(modelAsset.Id, ImportedProductRole.Model, modelAssetName);
    }

    private static void NoteProduct(Guid assetId, string role, string sourceName)
    {
        if (assetId != Guid.Empty)
        {
            // A part names a material, noted with its own product.
            bool created = false;
            if (role != ImportedProductRole.Part && AssetCatalog.Get(assetId) is { } entry)
            {
                string path = Path.GetFullPath(Path.Combine(EngineEnvironment.ProjectPath, entry.FileName));
                created = EditorCreatedPaths.Current?.Created(path) == true && !CreatedBefore.Contains(path);
            }

            Products.Add(new ImportedProduct(assetId, role, sourceName, created));
        }
    }

    private static void NoteTexture(Guid imageId, Guid wrapperId, string sourceTexturePath)
    {
        NoteProduct(imageId, ImportedProductRole.Image, Path.GetFileName(sourceTexturePath));
        NoteProduct(wrapperId, ImportedProductRole.Texture, Path.GetFileName(sourceTexturePath));
    }

    // The converted geometry goes to the file of that name, or of a numbered copy of it, that holds the same bytes, else
    // to a free name: a .glb of the same base name is never written over.
    private static string SaveConvertedGeometry(string convertedGlbPath, string geometryPath)
    {
        string directory = Path.GetDirectoryName(geometryPath)!;
        EditorCreatedPaths.CreateDirectory(directory);
        byte[] converted = File.ReadAllBytes(convertedGlbPath);
        string? identical = FindNumberedSuite(directory, Path.GetFileName(geometryPath))
            .FirstOrDefault(path => converted.AsSpan().SequenceEqual(File.ReadAllBytes(path)));
        if (identical != null)
        {
            return identical;
        }

        string freePath = Path.Combine(directory, CreateUniqueImportedFileName(
            Path.GetFileName(geometryPath), directory, new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        EditorCreatedPaths.Write(freePath, () => File.Copy(convertedGlbPath, freePath));
        return freePath;
    }

    // Skeleton and clips are shared only with the model that already uses them, as materials are: a file of the numbered
    // suite of the model that has the same geometry.
    private static HashSet<Guid> FindAnimationAssetsOfTheSameModel(string modelFullPath, Guid geometryAssetId)
    {
        var assetIds = new HashSet<Guid>();
        foreach (var path in FindNumberedSuite(Path.GetDirectoryName(modelFullPath)!, Path.GetFileName(modelFullPath)))
        {
            var model = new SkinnedMeshAsset();
            try
            {
                SkinnedMeshAssetJsonSerializer.Load(model, JsonHelper.ParseObject(File.ReadAllText(path)));
            }
            catch (Exception exception) when (exception is Newtonsoft.Json.JsonException or FormatException or ArgumentException or InvalidOperationException)
            {
                continue;
            }

            if (model.GeometryAssetId == geometryAssetId)
            {
                assetIds.Add(model.SkeletonAssetId);
                assetIds.UnionWith(model.AnimationClipAssetIds);
            }
        }

        return assetIds;
    }

    public static bool EnsureFileAssetRegistered(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        string relativeFilePath = GetRelativeProjectPath(filePath);
        if (SafeFileWrite.IsLeftover(filePath) || AssetCatalog.GetByFileName(relativeFilePath) != null)
        {
            return false;
        }

        EnsureAssetInfo(relativeFilePath, Path.GetFileName(filePath));
        return true;
    }

    private static ImportedTextureAssets ImportTextureAssets(
        IReadOnlyList<StaticModelImportedMaterial> materials,
        string destinationSourceFilePath,
        ImportedMaterialTemplate materialTemplate,
        IReadOnlyDictionary<string, StaticModelEmbeddedImage>? embeddedImages = null)
    {
        string modelBaseName = Path.GetFileNameWithoutExtension(destinationSourceFilePath);
        string texturesDirectory = Path.GetDirectoryName(destinationSourceFilePath)!;
        EditorCreatedPaths.CreateDirectory(texturesDirectory);

        var importedTexturesBySourcePath = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var importedCubeTexturesBySourcePath = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var usedTextureFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var diffuseTextureAssetIdsByMaterialIndex = new Dictionary<int, Guid>();
        var normalTextureAssetIdsByMaterialIndex = new Dictionary<int, Guid>();
        var reflectionTextureAssetIdsByMaterialIndex = new Dictionary<int, Guid>();
        var metallicRoughnessTextureAssetIdsByMaterialIndex = new Dictionary<int, Guid>();
        var occlusionTextureAssetIdsByMaterialIndex = new Dictionary<int, Guid>();
        var emissiveTextureAssetIdsByMaterialIndex = new Dictionary<int, Guid>();

        // An image the source file embeds (ADR-0299): its bytes are written next to the model as '<model>-image-<index>.png'
        // or '.jpg', then imported like an external image. Any other path is an image file.
        Guid ImportModelTexture(string sourceTexturePath)
        {
            if (embeddedImages != null && embeddedImages.TryGetValue(sourceTexturePath, out var embeddedImage))
            {
                return ImportTexture(
                    Path.Combine(texturesDirectory, $"{modelBaseName}-image-{embeddedImage.ImageIndex}{embeddedImage.Extension}"),
                    texturesDirectory,
                    modelBaseName,
                    importedTexturesBySourcePath,
                    usedTextureFileNames,
                    true,
                    _ => embeddedImage.Content,
                    isEmbeddedImage: true);
            }

            return ImportTexture(
                sourceTexturePath,
                texturesDirectory,
                modelBaseName,
                importedTexturesBySourcePath,
                usedTextureFileNames,
                true);
        }

        void ImportPbrTexture(string? sourceTexturePath, int materialIndex, Dictionary<int, Guid> textureAssetIdsByMaterialIndex)
        {
            if (string.IsNullOrWhiteSpace(sourceTexturePath))
            {
                return;
            }

            Guid textureAssetId = ImportModelTexture(sourceTexturePath);

            if (textureAssetId != Guid.Empty)
            {
                textureAssetIdsByMaterialIndex[materialIndex] = textureAssetId;
            }
        }

        foreach (var material in materials)
        {
            if (!string.IsNullOrWhiteSpace(material.DiffuseTextureFilePath))
            {
                Guid textureAssetId = ImportModelTexture(material.DiffuseTextureFilePath);

                if (textureAssetId != Guid.Empty)
                {
                    diffuseTextureAssetIdsByMaterialIndex[material.MaterialIndex] = textureAssetId;
                }
            }

            if (!string.IsNullOrWhiteSpace(material.NormalTextureFilePath))
            {
                Guid textureAssetId = ImportModelTexture(material.NormalTextureFilePath);

                if (textureAssetId != Guid.Empty)
                {
                    normalTextureAssetIdsByMaterialIndex[material.MaterialIndex] = textureAssetId;
                }
            }

            if (materialTemplate == ImportedMaterialTemplate.LitPbr)
            {
                ImportPbrTexture(material.MetallicRoughnessTextureFilePath, material.MaterialIndex, metallicRoughnessTextureAssetIdsByMaterialIndex);
                ImportPbrTexture(material.OcclusionTextureFilePath, material.MaterialIndex, occlusionTextureAssetIdsByMaterialIndex);
                ImportPbrTexture(material.EmissiveTextureFilePath, material.MaterialIndex, emissiveTextureAssetIdsByMaterialIndex);
            }

            if (material.UsesReflection
                && !string.IsNullOrWhiteSpace(material.ReflectionTextureFilePath))
            {
                Guid textureAssetId = ImportTextureCube(
                    material.ReflectionTextureFilePath,
                    texturesDirectory,
                    modelBaseName,
                    importedCubeTexturesBySourcePath,
                    usedTextureFileNames,
                    true);

                if (textureAssetId != Guid.Empty)
                {
                    reflectionTextureAssetIdsByMaterialIndex[material.MaterialIndex] = textureAssetId;
                }
            }
        }

        return new ImportedTextureAssets(
            diffuseTextureAssetIdsByMaterialIndex,
            normalTextureAssetIdsByMaterialIndex,
            reflectionTextureAssetIdsByMaterialIndex,
            metallicRoughnessTextureAssetIdsByMaterialIndex,
            occlusionTextureAssetIdsByMaterialIndex,
            emissiveTextureAssetIdsByMaterialIndex);
    }

    private static void ApplyDiffuseTextureSlots(StaticModel model, Dictionary<int, Guid> diffuseTextureAssetIdsByMaterialIndex)
    {
        foreach (var mesh in model.Meshes)
        {
            if (mesh.MaterialIndex >= 0
                && diffuseTextureAssetIdsByMaterialIndex.TryGetValue(mesh.MaterialIndex, out var textureAssetId))
            {
                mesh.TextureAssetId = textureAssetId;
            }
        }
    }

    private static void ApplyMaterialImports(
        StaticModel model,
        IReadOnlyList<StaticModelImportedMaterial> materials,
        ImportedTextureAssets importedTextureAssets,
        string destinationSourceFilePath,
        ImportedMaterialTemplate materialTemplate,
        IReadOnlySet<Guid> reusableMaterialIds)
    {
        string modelBaseName = Path.GetFileNameWithoutExtension(destinationSourceFilePath);
        string materialsDirectory = Path.GetDirectoryName(destinationSourceFilePath)!;
        EditorCreatedPaths.CreateDirectory(materialsDirectory);

        var materialAssetIdsByMaterialIndex = new Dictionary<int, Guid>();
        var usedMaterialFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var importedMaterial in materials)
        {
            string materialFileName = SanitizeFileName(importedMaterial.DisplayName) + Constants.FileNameExtensions.Material;
            string materialAssetName = $"{modelBaseName}_{Path.GetFileNameWithoutExtension(materialFileName)}";

            MaterialAsset material = materialTemplate == ImportedMaterialTemplate.LitPbr
                ? CreateLitPbrMaterial(importedMaterial, importedTextureAssets, materialAssetName)
                : CreateLitDiffuseMaterial(importedMaterial, importedTextureAssets, materialAssetName);

            var materialAsset = SaveImportedDocument(
                materialsDirectory,
                materialFileName,
                materialAssetName,
                SerializeAsset(material, Guid.Empty, materialAssetName),
                usedMaterialFileNames,
                reusableMaterialIds.Contains);
            materialAssetIdsByMaterialIndex[importedMaterial.MaterialIndex] = materialAsset.Id;
            NoteProduct(materialAsset.Id, ImportedProductRole.Material, importedMaterial.DisplayName);
        }

        foreach (var mesh in model.Meshes)
        {
            if (mesh.MaterialIndex >= 0
                && materialAssetIdsByMaterialIndex.TryGetValue(mesh.MaterialIndex, out var materialAssetId))
            {
                mesh.MaterialAssetId = materialAssetId;
            }
        }
    }

    private static MaterialAsset CreateLitDiffuseMaterial(
        StaticModelImportedMaterial importedMaterial,
        ImportedTextureAssets importedTextureAssets,
        string assetName)
    {
        LegacyImportedMaterialPresentation presentation = LegacyImportedMaterialPresentationResolver.Resolve(importedMaterial);
        var material = new MaterialAsset("lit-diffuse")
        {
            Name = assetName,
            Queue = presentation.Queue,
            RasterizerStateName = presentation.DisableBackfaceCulling
                ? "CullNone"
                : MaterialAsset.DefaultRasterizerStateName,
            SamplerStateName = "AnisotropicWrap",
        };
        material.SetPropertyValue("diffuse_color", MaterialValue.FromColor(ResolveImportedBaseColor(importedMaterial)));
        material.SetPropertyValue("ambient_color", MaterialValue.FromVector3(presentation.AmbientColor));
        material.SetPropertyValue("emissive_color", MaterialValue.FromVector3(presentation.EmissiveColor));
        material.SetPropertyValue("specular_color", MaterialValue.FromVector3(importedMaterial.SpecularColor));
        material.SetPropertyValue("specular_power", MaterialValue.FromFloat(importedMaterial.SpecularPower));
        material.SetPropertyValue("alpha_cutoff", MaterialValue.FromFloat(presentation.AlphaCutoff));

        if (importedTextureAssets.DiffuseTextureAssetIdsByMaterialIndex.TryGetValue(importedMaterial.MaterialIndex, out var diffuseTextureAssetId))
        {
            material.SetPropertyValue("base_color_texture", MaterialValue.FromTextureId(diffuseTextureAssetId));
        }

        if (importedTextureAssets.NormalTextureAssetIdsByMaterialIndex.TryGetValue(importedMaterial.MaterialIndex, out var normalTextureAssetId))
        {
            material.SetPropertyValue("normal_texture", MaterialValue.FromTextureId(normalTextureAssetId));
        }

        if (importedMaterial.UsesReflection
            && importedTextureAssets.ReflectionTextureAssetIdsByMaterialIndex.TryGetValue(importedMaterial.MaterialIndex, out var reflectionTextureAssetId))
        {
            material.SetPropertyValue("reflection_texture", MaterialValue.FromTextureId(reflectionTextureAssetId));
        }

        return material;
    }

    // Every key of the lit-pbr definition that the glTF material carries is written explicitly (ADR-0112); a texture the material
    // does not have produces no texture key. The base colour and the emissive colour are encoded to display colours.
    private static MaterialAsset CreateLitPbrMaterial(
        StaticModelImportedMaterial importedMaterial,
        ImportedTextureAssets importedTextureAssets,
        string assetName)
    {
        RenderQueue queue = importedMaterial.AlphaMode switch
        {
            StaticModelAlphaMode.Mask => RenderQueue.AlphaTest,
            StaticModelAlphaMode.Blend => RenderQueue.Transparent,
            _ => RenderQueue.Opaque,
        };

        var material = new MaterialAsset("lit-pbr")
        {
            Name = assetName,
            Queue = queue,
            RasterizerStateName = importedMaterial.DoubleSided
                ? "CullNone"
                : MaterialAsset.DefaultRasterizerStateName,
            SamplerStateName = "AnisotropicWrap",
        };

        Color linearBaseColor = ResolveImportedBaseColor(importedMaterial);
        material.SetPropertyValue("base_color", MaterialValue.FromColor(new Color(
            EncodeToDisplay(linearBaseColor.R / 255.0f),
            EncodeToDisplay(linearBaseColor.G / 255.0f),
            EncodeToDisplay(linearBaseColor.B / 255.0f),
            linearBaseColor.A / 255.0f)));
        material.SetPropertyValue("metallic", MaterialValue.FromFloat(importedMaterial.MetallicFactor));
        material.SetPropertyValue("roughness", MaterialValue.FromFloat(importedMaterial.RoughnessFactor));
        material.SetPropertyValue("emissive_color", MaterialValue.FromVector3(new Vector3(
            EncodeToDisplay(importedMaterial.EmissiveColor.X),
            EncodeToDisplay(importedMaterial.EmissiveColor.Y),
            EncodeToDisplay(importedMaterial.EmissiveColor.Z))));
        material.SetPropertyValue("occlusion_strength", MaterialValue.FromFloat(importedMaterial.OcclusionStrength));
        material.SetPropertyValue("normal_scale", MaterialValue.FromFloat(importedMaterial.NormalScale));
        material.SetPropertyValue("alpha_cutoff", MaterialValue.FromFloat(importedMaterial.AlphaCutoff));

        // KHR_materials_clearcoat (ADR-0115): the two keys are written only for a material that has a clear coat, so every other
        // imported material keeps the file it had before.
        if (importedMaterial.ClearCoatFactor > 0.0f)
        {
            material.SetPropertyValue("clear_coat", MaterialValue.FromFloat(importedMaterial.ClearCoatFactor));
            material.SetPropertyValue("clear_coat_roughness", MaterialValue.FromFloat(importedMaterial.ClearCoatRoughnessFactor));
        }

        int materialIndex = importedMaterial.MaterialIndex;
        SetTextureIfImported(material, "base_color_texture", importedTextureAssets.DiffuseTextureAssetIdsByMaterialIndex, materialIndex);
        SetTextureIfImported(material, "normal_texture", importedTextureAssets.NormalTextureAssetIdsByMaterialIndex, materialIndex);
        SetTextureIfImported(material, "metallic_roughness_texture", importedTextureAssets.MetallicRoughnessTextureAssetIdsByMaterialIndex, materialIndex);
        SetTextureIfImported(material, "occlusion_texture", importedTextureAssets.OcclusionTextureAssetIdsByMaterialIndex, materialIndex);
        SetTextureIfImported(material, "emissive_texture", importedTextureAssets.EmissiveTextureAssetIdsByMaterialIndex, materialIndex);
        return material;
    }

    // glTF 2.0, "Alpha Coverage" (alphaMode): in the OPAQUE mode the alpha value of the base colour is ignored and the rendered output
    // is fully opaque. The material runtime treats a colour alpha below 255 as transparent, so an OPAQUE material is written with an
    // alpha of 255; MASK and BLEND keep the alpha of the factor. The decision reads the alpha mode, never the render queue: the queue
    // of the lit-diffuse path comes from legacy hints.
    private static Color ResolveImportedBaseColor(StaticModelImportedMaterial importedMaterial)
    {
        Color baseColor = importedMaterial.DiffuseColor;
        return importedMaterial.AlphaMode == StaticModelAlphaMode.Opaque
            ? new Color(baseColor.R, baseColor.G, baseColor.B, byte.MaxValue)
            : baseColor;
    }

    private static void SetTextureIfImported(
        MaterialAsset material,
        string propertyKey,
        Dictionary<int, Guid> textureAssetIdsByMaterialIndex,
        int materialIndex)
    {
        if (textureAssetIdsByMaterialIndex.TryGetValue(materialIndex, out var textureAssetId))
        {
            material.SetPropertyValue(propertyKey, MaterialValue.FromTextureId(textureAssetId));
        }
    }

    // glTF factors are linear; lit-pbr stores display colours that the shader decodes with the 2.2 power (ColorSpace).
    private static float EncodeToDisplay(float linearValue)
        => MathF.Pow(Math.Clamp(linearValue, 0.0f, 1.0f), 1.0f / ColorSpace.DisplayGamma);

    private static Guid ImportTexture(
        string sourceTexturePath,
        string texturesDirectory,
        string modelBaseName,
        Dictionary<string, Guid> importedTexturesBySourcePath,
        HashSet<string> usedTextureFileNames,
        bool avoidExistingDestinationFileCollisions = false,
        Func<string, byte[]?>? readImage = null,
        bool isEmbeddedImage = false)
    {
        if (importedTexturesBySourcePath.TryGetValue(sourceTexturePath, out var existingTextureAssetId))
        {
            return existingTextureAssetId;
        }

        // readImage null: the source is a file; otherwise its bytes come from readImage.
        byte[]? imageBytes = null;
        if (readImage == null)
        {
            if (!File.Exists(sourceTexturePath))
            {
                return Guid.Empty;
            }
        }
        else
        {
            imageBytes = readImage(sourceTexturePath);
            if (imageBytes == null)
            {
                return Guid.Empty;
            }
        }

        if (!Texture2DLoader.IsTextureFile(sourceTexturePath))
        {
            return Guid.Empty;
        }

        // An image already at its destination stays there, even when the wrapper name of its base name is taken: only
        // its wrapper needs another name. Renaming the image would copy it again on each import.
        string inPlacePath = Path.Combine(texturesDirectory, Path.GetFileName(sourceTexturePath));
        // An embedded image has no file of its own: its path only names it, so it is never already in place.
        bool isInPlace = !isEmbeddedImage && IsSameFullPath(sourceTexturePath, inPlacePath);
        bool keepInPlaceWithOtherWrapper = isInPlace
            && IsTextureWrapperOfAnotherImage(inPlacePath)
            && usedTextureFileNames.Add(Path.GetFileName(inPlacePath));
        // An image imported from elsewhere reuses the copy the folder already holds, numbered or not.
        string? identicalImagePath = avoidExistingDestinationFileCollisions && !isInPlace
            ? FindIdenticalImage(texturesDirectory, Path.GetFileName(sourceTexturePath), sourceTexturePath, imageBytes)
            : null;

        string copiedTextureFileName;
        if (keepInPlaceWithOtherWrapper || identicalImagePath != null)
        {
            copiedTextureFileName = Path.GetFileName(identicalImagePath ?? inPlacePath);
            usedTextureFileNames.Add(copiedTextureFileName);
        }
        else
        {
            copiedTextureFileName = avoidExistingDestinationFileCollisions
                ? CreateUniqueImportedFileName(Path.GetFileName(sourceTexturePath), texturesDirectory,
                    isEmbeddedImage ? null : sourceTexturePath, usedTextureFileNames, IsTextureWrapperOfAnotherImage)
                : CreateUniqueImportedFileName(Path.GetFileName(sourceTexturePath), usedTextureFileNames);
        }

        string copiedTextureFullPath = Path.Combine(texturesDirectory, copiedTextureFileName);
        if (identicalImagePath != null)
        {
            // Already there, byte for byte.
        }
        else if (imageBytes != null)
        {
            // Content mode: the returned bytes are the source of truth, always written (an existing file is overwritten),
            // even when the logical image path is the destination path.
            EditorCreatedPaths.Write(copiedTextureFullPath, () => File.WriteAllBytes(copiedTextureFullPath, imageBytes));
        }
        else if (!IsSameFullPath(sourceTexturePath, copiedTextureFullPath))
        {
            EditorCreatedPaths.Write(copiedTextureFullPath,
                () => File.Copy(sourceTexturePath, copiedTextureFullPath, !avoidExistingDestinationFileCollisions));
        }

        string copiedTextureRelativePath = GetRelativeProjectPath(copiedTextureFullPath);
        string rawTextureAssetName = $"{modelBaseName}_{copiedTextureFileName}";
        var rawTextureAssetInfo = EnsureAssetInfo(copiedTextureRelativePath, rawTextureAssetName);

        // An import never rewrites a .texture that is there (ADR-0532): one that samples the image is used as it is, with
        // its sampler, and any other keeps its file while the image gets a wrapper of another name.
        var existingWrapper = FindTextureWrapperOf(copiedTextureFullPath, passOverUnopenable: true)
            ?? RegisterUncatalogedTextureWrapper(copiedTextureFullPath,
                $"{modelBaseName}_{Path.GetFileNameWithoutExtension(copiedTextureFileName)}");
        if (existingWrapper != null)
        {
            importedTexturesBySourcePath[sourceTexturePath] = existingWrapper.Id;
            NoteTexture(rawTextureAssetInfo.Id, existingWrapper.Id, sourceTexturePath);
            return existingWrapper.Id;
        }

        string wrapperPath = Path.ChangeExtension(copiedTextureFullPath, Constants.FileNameExtensions.Texture);
        if (File.Exists(wrapperPath) || Directory.Exists(wrapperPath))
        {
            string freeWrapperPath = GetFreeTextureWrapperPath(copiedTextureFullPath);
            Logs.WriteWarning($"'{wrapperPath}' is left as it is: the image gets '{Path.GetFileName(freeWrapperPath)}'.");
            wrapperPath = freeWrapperPath;
        }

        string wrapperRelativePath = GetRelativeProjectPath(wrapperPath);

        string wrapperAssetName = $"{modelBaseName}_{Path.GetFileNameWithoutExtension(wrapperRelativePath)}";
        var wrapperAssetInfo = EnsureAssetInfo(wrapperRelativePath, wrapperAssetName);

        var wrapperDocument = CreateTextureWrapperDocument(wrapperAssetInfo.Id, wrapperAssetInfo.Name, rawTextureAssetInfo.Id);
        EditorAssetWriterService.SaveDocument(wrapperRelativePath, wrapperDocument);

        importedTexturesBySourcePath[sourceTexturePath] = wrapperAssetInfo.Id;
        NoteTexture(rawTextureAssetInfo.Id, wrapperAssetInfo.Id, sourceTexturePath);
        return wrapperAssetInfo.Id;
    }

    private static Guid ImportTextureCube(
        string sourceTexturePath,
        string texturesDirectory,
        string modelBaseName,
        Dictionary<string, Guid> importedTexturesBySourcePath,
        HashSet<string> usedTextureFileNames,
        bool avoidExistingDestinationFileCollisions = false)
    {
        if (importedTexturesBySourcePath.TryGetValue(sourceTexturePath, out var existingTextureAssetId))
        {
            return existingTextureAssetId;
        }

        if (!File.Exists(sourceTexturePath)
            || !TextureCubeLoader.IsTextureCubeFile(sourceTexturePath))
        {
            return Guid.Empty;
        }

        string copiedTextureFileName = avoidExistingDestinationFileCollisions
            ? CreateUniqueImportedFileName(Path.GetFileName(sourceTexturePath), texturesDirectory, sourceTexturePath, usedTextureFileNames)
            : CreateUniqueImportedFileName(Path.GetFileName(sourceTexturePath), usedTextureFileNames);
        string copiedTextureFullPath = Path.Combine(texturesDirectory, copiedTextureFileName);
        if (!IsSameFullPath(sourceTexturePath, copiedTextureFullPath))
        {
            EditorCreatedPaths.Write(copiedTextureFullPath,
                () => File.Copy(sourceTexturePath, copiedTextureFullPath, !avoidExistingDestinationFileCollisions));
        }

        string copiedTextureRelativePath = GetRelativeProjectPath(copiedTextureFullPath);
        string assetName = $"{modelBaseName}_{Path.GetFileNameWithoutExtension(copiedTextureFileName)}";
        var assetInfo = EnsureAssetInfo(copiedTextureRelativePath, assetName);

        importedTexturesBySourcePath[sourceTexturePath] = assetInfo.Id;
        NoteProduct(assetInfo.Id, ImportedProductRole.Image, Path.GetFileName(sourceTexturePath));
        return assetInfo.Id;
    }

    private static JObject CreateTextureWrapperDocument(Guid assetId, string assetName, Guid rawTextureAssetId)
    {
        var rootObject = new JObject
        {
            ["id"] = assetId.ToString(),
            ["name"] = assetName,
            ["texture_asset_id"] = rawTextureAssetId.ToString(),
        };

        var samplerStateObject = new JObject();
        SamplerState.AnisotropicWrap.Save(samplerStateObject);
        rootObject["sampler_state"] = samplerStateObject;
        return rootObject;
    }

    // An import never rewrites a file of another content. The document goes to the file of that name, or of a numbered
    // copy of it, that already holds it: nothing is written then. Else it takes a free name, and the asset name takes the
    // same number. A catalogue entry without a file is free, and keeps its id.
    private static AssetInfo SaveImportedDocument(
        string directory,
        string fileName,
        string assetName,
        JObject document,
        HashSet<string> usedFileNames,
        Func<Guid, bool>? isReusable = null)
    {
        var identical = FindIdenticalDocument(directory, fileName, document, usedFileNames, isReusable);
        string chosenFileName = identical?.FileName ?? CreateUniqueImportedFileName(fileName, directory, usedFileNames);
        string relativePath = GetRelativeProjectPath(Path.Combine(directory, chosenFileName));
        string chosenName = assetName
            + Path.GetFileNameWithoutExtension(chosenFileName)[Path.GetFileNameWithoutExtension(fileName).Length..];

        if (identical != null)
        {
            usedFileNames.Add(chosenFileName);
            var reused = AssetCatalog.GetByFileName(relativePath);
            if (reused != null)
            {
                return reused;
            }

            var restored = new AssetInfo(identical.Value.Id)
            {
                Name = chosenName,
                FileName = relativePath,
                AssetType = AssetInfo.InferAssetType(relativePath),
            };
            EditorAssetCatalogService.Add(restored);
            return restored;
        }

        var assetInfo = EnsureAssetInfo(relativePath, chosenName);
        document["id"] = assetInfo.Id.ToString();
        document["name"] = assetInfo.Name;
        EditorAssetWriterService.SaveDocument(relativePath, document);
        return assetInfo;
    }

    // The file of that name or of its numbered suite that holds the same document, id and name set aside, lowest number
    // first; null when there is none. A file without a catalogue entry is reusable only under its own, still free, id.
    private static (string FileName, Guid Id)? FindIdenticalDocument(
        string directory,
        string fileName,
        JObject document,
        HashSet<string> usedFileNames,
        Func<Guid, bool>? isReusable)
    {
        if (!Directory.Exists(directory))
        {
            return null;
        }

        var content = ReadContent(document.ToString());
        foreach (var path in FindNumberedSuite(directory, fileName))
        {
            string name = Path.GetFileName(path);
            if (usedFileNames.Contains(name))
            {
                continue;
            }

            JObject existing;
            try
            {
                existing = JsonHelper.ParseObject(File.ReadAllText(path));
            }
            catch (Newtonsoft.Json.JsonException)
            {
                continue;
            }

            string? existingId = existing["id"]?.Value<string>();
            existing.Remove("id");
            existing.Remove("name");
            if (!JToken.DeepEquals(content, existing))
            {
                continue;
            }

            var entry = AssetCatalog.GetByFileName(GetRelativeProjectPath(path));
            if (entry != null)
            {
                if (isReusable?.Invoke(entry.Id) == false)
                {
                    continue;
                }

                return (name, entry.Id);
            }

            if (Guid.TryParse(existingId, out Guid id) && id != Guid.Empty && AssetCatalog.Get(id) == null && isReusable?.Invoke(id) != false)
            {
                return (name, id);
            }
        }

        return null;
    }

    // A material file is shared only with the model that already uses it: two models that describe a material alike keep
    // one each, so that retouching one does not change the other. "That model" is a file of the numbered suite of the
    // destination that holds the imported model, the choice of materials set aside.
    private static HashSet<Guid> FindMaterialsOfTheSameModel(string staticModelFullPath, JObject document)
    {
        var materialIds = new HashSet<Guid>();
        string directory = Path.GetDirectoryName(staticModelFullPath)!;
        if (!Directory.Exists(directory))
        {
            return materialIds;
        }

        var content = ReadContent(document.ToString());
        TakeMaterialIds(content, null);
        foreach (var path in FindNumberedSuite(directory, Path.GetFileName(staticModelFullPath)))
        {
            JObject existing;
            try
            {
                existing = ReadContent(File.ReadAllText(path));
            }
            catch (Newtonsoft.Json.JsonException)
            {
                continue;
            }

            var usedIds = new List<Guid>();
            TakeMaterialIds(existing, usedIds);
            if (JToken.DeepEquals(content, existing))
            {
                materialIds.UnionWith(usedIds);
            }
        }

        return materialIds;
    }

    private static void TakeMaterialIds(JObject document, List<Guid>? materialIds)
    {
        foreach (var property in document.DescendantsAndSelf().OfType<JProperty>().Where(p => p.Name == "material_asset_id").ToList())
        {
            if (Guid.TryParse(property.Value.Value<string>(), out Guid id) && id != Guid.Empty)
            {
                materialIds?.Add(id);
            }

            property.Remove();
        }
    }

    // Parsed from its text, as a file is: numbers then compare alike.
    private static JObject ReadContent(string documentText)
    {
        var content = JsonHelper.ParseObject(documentText);
        content.Remove("id");
        content.Remove("name");
        return content;
    }

    private static List<string> FindNumberedSuite(string directory, string fileName)
    {
        string baseName = Path.GetFileNameWithoutExtension(fileName);
        string extension = Path.GetExtension(fileName);
        var candidates = new List<(int Number, string Path)>();
        foreach (var path in Directory.GetFiles(directory))
        {
            string name = Path.GetFileName(path);
            if (string.Equals(name, fileName, StringComparison.OrdinalIgnoreCase))
            {
                candidates.Add((0, path));
            }
            else if (TryReadCopyNumber(name, baseName, extension, out int number))
            {
                candidates.Add((number, path));
            }
        }

        candidates.Sort((first, second) => first.Number.CompareTo(second.Number));
        return candidates.ConvertAll(candidate => candidate.Path);
    }

    private static string CreateUniqueImportedFileName(string fileName, HashSet<string> usedFileNames)
    {
        string baseName = Path.GetFileNameWithoutExtension(fileName);
        string extension = Path.GetExtension(fileName);
        string candidate = fileName;
        int suffix = 2;

        while (!usedFileNames.Add(candidate))
        {
            candidate = $"{baseName}_{suffix++}{extension}";
        }

        return candidate;
    }

    private static string CreateUniqueImportedFileName(string fileName, string targetDirectory, HashSet<string> usedFileNames)
    {
        string baseName = Path.GetFileNameWithoutExtension(fileName);
        string extension = Path.GetExtension(fileName);
        string candidate = fileName;
        int suffix = 2;

        while (!usedFileNames.Add(candidate) || File.Exists(Path.Combine(targetDirectory, candidate)) || Directory.Exists(Path.Combine(targetDirectory, candidate)))
        {
            candidate = $"{baseName}_{suffix++}{extension}";
        }

        return candidate;
    }

    private static string CreateUniqueImportedFileName(string fileName, string targetDirectory, string? sourceFilePath, HashSet<string> usedFileNames,
        Func<string, bool>? isRefused = null)
    {
        string baseName = Path.GetFileNameWithoutExtension(fileName);
        string extension = Path.GetExtension(fileName);
        string candidate = fileName;
        int suffix = 2;

        while (!usedFileNames.Add(candidate)
               || IsExistingDifferentPath(Path.Combine(targetDirectory, candidate), sourceFilePath)
               || isRefused?.Invoke(Path.Combine(targetDirectory, candidate)) == true)
        {
            candidate = $"{baseName}_{suffix++}{extension}";
        }

        return candidate;
    }

    // The wrapper of an image has its path with the extension changed: images that differ only by their extension
    // would share it, and the second import would rewrite the wrapper of the first.
    private static bool IsTextureWrapperOfAnotherImage(string imagePath)
    {
        string wrapperPath = Path.ChangeExtension(imagePath, Constants.FileNameExtensions.Texture);
        return File.Exists(wrapperPath) && !IsTextureWrapperOf(wrapperPath, imagePath);
    }

    // False when the sampled image cannot be told: such a wrapper is not ours to rewrite or to reuse.
    private static bool IsTextureWrapperOf(string wrapperPath, string imagePath)
    {
        try
        {
            var imageId = JsonHelper.ParseObject(File.ReadAllText(wrapperPath))["texture_asset_id"]?.ToString();
            var image = Guid.TryParse(imageId, out Guid id) ? AssetCatalog.Get(id) : null;
            return image != null && IsSameFullPath(Path.Combine(EngineEnvironment.ProjectPath, image.FileName), imagePath);
        }
        catch (Newtonsoft.Json.JsonException)
        {
            return false;
        }
    }

    // The wrapper of the base name of the image has to be read: it decides whether another file is written. One of another
    // name that cannot be opened is passed over.
    private static bool IsReadableTextureWrapperOf(string wrapperPath, string imagePath, string ownWrapperPath)
    {
        try
        {
            return IsTextureWrapperOf(wrapperPath, imagePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            && !IsSameFullPath(wrapperPath, ownWrapperPath))
        {
            return false;
        }
    }

    // A .texture of the base name of the image that samples it but has no catalogue entry, as one copied into the folder:
    // it gets an entry under its own id while that id is free. Its file is not written.
    private static AssetInfo? RegisterUncatalogedTextureWrapper(string imagePath, string assetName)
    {
        string wrapperPath = Path.ChangeExtension(imagePath, Constants.FileNameExtensions.Texture);
        string relativePath = GetRelativeProjectPath(wrapperPath);
        if (!File.Exists(wrapperPath)
            || AssetCatalog.GetByFileName(relativePath) != null
            || !IsTextureWrapperOf(wrapperPath, imagePath))
        {
            return null;
        }

        var document = JsonHelper.ParseObject(File.ReadAllText(wrapperPath));
        if (!Guid.TryParse(document["id"]?.ToString(), out var id) || id == Guid.Empty || AssetCatalog.Get(id) != null)
        {
            return null;
        }

        string? name = document["name"]?.ToString();
        var wrapper = new AssetInfo(id)
        {
            Name = string.IsNullOrWhiteSpace(name) ? assetName : name,
            FileName = relativePath,
            AssetType = AssetInfo.InferAssetType(relativePath),
        };
        EditorAssetCatalogService.Add(wrapper);
        return wrapper;
    }

    // The catalogued wrapper of the image in its folder: the one of its base name, else the first one in name order.
    private static AssetInfo? FindTextureWrapperOf(string imagePath, bool passOverUnopenable = false)
    {
        var wrapperPaths = Directory.GetFiles(Path.GetDirectoryName(imagePath)!, "*" + Constants.FileNameExtensions.Texture);
        string ownWrapperPath = Path.ChangeExtension(imagePath, Constants.FileNameExtensions.Texture);
        Array.Sort(wrapperPaths, (first, second) =>
        {
            int byOwnName = IsSameFullPath(second, ownWrapperPath).CompareTo(IsSameFullPath(first, ownWrapperPath));
            return byOwnName != 0 ? byOwnName : StringComparer.OrdinalIgnoreCase.Compare(first, second);
        });
        foreach (var wrapperPath in wrapperPaths)
        {
            var wrapper = AssetCatalog.GetByFileName(GetRelativeProjectPath(wrapperPath));
            if (wrapper != null && (passOverUnopenable
                    ? IsReadableTextureWrapperOf(wrapperPath, imagePath, ownWrapperPath)
                    : IsTextureWrapperOf(wrapperPath, imagePath)))
            {
                return wrapper;
            }
        }

        return null;
    }

    // 'base_2.ext' is how a Tiled or model import numbers a copy, 'base (1).ext' how the Content Browser does.
    private static bool TryReadCopyNumber(string name, string baseName, string extension, out int number)
    {
        number = 0;
        if (!name.StartsWith(baseName, StringComparison.OrdinalIgnoreCase)
            || !name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)
            || name.Length <= baseName.Length + extension.Length)
        {
            return false;
        }

        ReadOnlySpan<char> suffix = name.AsSpan(baseName.Length, name.Length - baseName.Length - extension.Length);
        if (suffix.StartsWith("_"))
        {
            suffix = suffix[1..];
        }
        else if (suffix.StartsWith(" (") && suffix.EndsWith(")"))
        {
            suffix = suffix[2..^1];
        }
        else
        {
            return false;
        }

        return int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }

    /// <summary>
    /// The image of <paramref name="directory"/> that already holds the content of <paramref name="sourcePath"/>, under
    /// its name or under a numbered copy of it (<c>wood_2.png</c>, <c>wood (1).png</c>); null when there is none.
    /// </summary>
    public static string? FindIdenticalImage(string directory, string sourcePath)
        => FindIdenticalImage(directory, Path.GetFileName(sourcePath), sourcePath, null);

    // The file of that name or of its numbered suite ("wood.png", "wood_2.png"...) holding the same bytes as the
    // source, lowest number first. Lengths are compared before any content is read.
    private static string? FindIdenticalImage(string directory, string fileName, string sourcePath, byte[]? sourceBytes)
    {
        if (!Directory.Exists(directory))
        {
            return null;
        }

        long length = sourceBytes?.Length ?? new FileInfo(sourcePath).Length;
        foreach (var candidate in FindNumberedSuite(directory, fileName))
        {
            if (new FileInfo(candidate).Length != length)
            {
                continue;
            }

            sourceBytes ??= File.ReadAllBytes(sourcePath);
            if (File.ReadAllBytes(candidate).AsSpan().SequenceEqual(sourceBytes))
            {
                return candidate;
            }
        }

        return null;
    }

    private static string GetFreeTextureWrapperPath(string imagePath)
    {
        string basePath = Path.Combine(Path.GetDirectoryName(imagePath)!, Path.GetFileNameWithoutExtension(imagePath));
        string candidate;
        int suffix = 2;
        do
        {
            candidate = $"{basePath}_{suffix++}{Constants.FileNameExtensions.Texture}";
        }
        while (File.Exists(candidate) || Directory.Exists(candidate));

        return candidate;
    }

    // A null source: every existing path is another one.
    private static bool IsExistingDifferentPath(string candidatePath, string? sourceFilePath)
    {
        return (File.Exists(candidatePath) || Directory.Exists(candidatePath))
            && (sourceFilePath == null || !IsSameFullPath(candidatePath, sourceFilePath));
    }

    private static bool IsSameFullPath(string firstPath, string secondPath)
    {
        return string.Equals(Path.GetFullPath(firstPath), Path.GetFullPath(secondPath), StringComparison.OrdinalIgnoreCase);
    }

    private static string SanitizeFileName(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "Material";
        }

        var invalidChars = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(value.Length);
        foreach (char character in value)
        {
            bool isInvalid = false;
            foreach (char invalidChar in invalidChars)
            {
                if (character == invalidChar)
                {
                    isInvalid = true;
                    break;
                }
            }

            builder.Append(isInvalid || char.IsWhiteSpace(character)
                ? '_'
                : character);
        }

        return builder.ToString();
    }

    private static AssetInfo EnsureAssetInfo(string relativeFilePath, string assetName)
    {
        var existing = AssetCatalog.GetByFileName(relativeFilePath);
        if (existing != null)
        {
            return existing;
        }

        var assetInfo = new AssetInfo(Guid.NewGuid())
        {
            Name = string.IsNullOrWhiteSpace(assetName)
                ? Path.GetFileNameWithoutExtension(relativeFilePath)
                : assetName,
            FileName = relativeFilePath,
            AssetType = AssetInfo.InferAssetType(relativeFilePath),
        };

        EditorAssetCatalogService.Add(assetInfo);
        return assetInfo;
    }

    private static JObject SerializeAsset(object asset, Guid assetId, string assetName)
    {
        if (!EditorAssetJsonSerializer.TrySerialize(asset, out var rootObject))
        {
            throw new InvalidOperationException($"Asset type '{asset.GetType().FullName}' is not supported by the editor serializer.");
        }

        rootObject["id"] = assetId.ToString();
        rootObject["name"] = assetName;
        return rootObject;
    }

    private static string GetRelativeProjectPath(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(EngineEnvironment.ProjectPath))
        {
            throw new InvalidOperationException("Project path is not configured.");
        }

        return Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
    }

    private sealed class ImportedTextureAssets
    {
        public ImportedTextureAssets(
            Dictionary<int, Guid> diffuseTextureAssetIdsByMaterialIndex,
            Dictionary<int, Guid> normalTextureAssetIdsByMaterialIndex,
            Dictionary<int, Guid> reflectionTextureAssetIdsByMaterialIndex,
            Dictionary<int, Guid> metallicRoughnessTextureAssetIdsByMaterialIndex,
            Dictionary<int, Guid> occlusionTextureAssetIdsByMaterialIndex,
            Dictionary<int, Guid> emissiveTextureAssetIdsByMaterialIndex)
        {
            DiffuseTextureAssetIdsByMaterialIndex = diffuseTextureAssetIdsByMaterialIndex;
            NormalTextureAssetIdsByMaterialIndex = normalTextureAssetIdsByMaterialIndex;
            ReflectionTextureAssetIdsByMaterialIndex = reflectionTextureAssetIdsByMaterialIndex;
            MetallicRoughnessTextureAssetIdsByMaterialIndex = metallicRoughnessTextureAssetIdsByMaterialIndex;
            OcclusionTextureAssetIdsByMaterialIndex = occlusionTextureAssetIdsByMaterialIndex;
            EmissiveTextureAssetIdsByMaterialIndex = emissiveTextureAssetIdsByMaterialIndex;
        }

        public Dictionary<int, Guid> MetallicRoughnessTextureAssetIdsByMaterialIndex { get; }

        public Dictionary<int, Guid> OcclusionTextureAssetIdsByMaterialIndex { get; }

        public Dictionary<int, Guid> EmissiveTextureAssetIdsByMaterialIndex { get; }

        public Dictionary<int, Guid> DiffuseTextureAssetIdsByMaterialIndex { get; }

        public Dictionary<int, Guid> NormalTextureAssetIdsByMaterialIndex { get; }

        public Dictionary<int, Guid> ReflectionTextureAssetIdsByMaterialIndex { get; }
    }
}