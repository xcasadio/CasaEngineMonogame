using CasaEngine.EditorServices.Animations;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Rendering.Models;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

[Collection(ProjectEnvironmentCollection.Name)]
public class AnimationAssetLoaderTests
{
    [Fact]
    public void AssetLoaderRegistry_LoadsSkeletonClipAndModernModelWrapper()
    {
        string projectDirectory = CreateTempDirectory();
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = projectDirectory;
            EditorAssetCatalogService.Clear();

            Guid skeletonAssetId = Guid.NewGuid();
            Guid clipAssetId = Guid.NewGuid();
            Guid modelAssetId = Guid.NewGuid();
            Guid geometryAssetId = Guid.NewGuid();

            var skeletonAsset = new SkeletonAsset
            {
                Name = "HeroSkeleton",
                FileName = "Animation/Hero.skeleton",
            };
            skeletonAsset.Joints.Add(new SkeletonJointAsset
            {
                Name = "Root",
                ParentIndex = -1,
                LocalBindTransform = BoneTransform.Identity,
                InverseBindMatrix = Microsoft.Xna.Framework.Matrix.Identity,
                SkinPaletteIndex = 0,
            });

            var clipAsset = new AnimationClipAsset
            {
                Name = "Idle",
                FileName = "Animation/Hero_Idle.skeletonAnim",
                SkeletonAssetId = skeletonAssetId,
                DurationSeconds = 1.0f,
            };
            var jointTrack = new AnimationJointTrackAsset
            {
                JointName = "Root",
            };
            jointTrack.TranslationKeyframes.Add(new Vector3AnimationKeyframeAsset(0f, Microsoft.Xna.Framework.Vector3.Zero));
            jointTrack.TranslationKeyframes.Add(new Vector3AnimationKeyframeAsset(1.0f, new Microsoft.Xna.Framework.Vector3(1f, 0f, 0f)));
            clipAsset.JointTracks.Add(jointTrack);
            clipAsset.Events.Add(new AnimationEventAsset(0.5f, "Step"));

            JObject skeletonDocument = new();
            SkeletonAssetJsonWriter.Save(skeletonAsset, skeletonDocument);
            skeletonDocument["id"] = skeletonAssetId.ToString();
            skeletonDocument["name"] = skeletonAsset.Name;

            JObject clipDocument = new();
            AnimationClipAssetJsonWriter.Save(clipAsset, clipDocument);
            clipDocument["id"] = clipAssetId.ToString();
            clipDocument["name"] = clipAsset.Name;

            var modelDocument = new JObject
            {
                ["id"] = modelAssetId.ToString(),
                ["name"] = "Hero",
                ["skeleton_asset_id"] = skeletonAssetId.ToString(),
                ["geometry_asset_id"] = geometryAssetId.ToString(),
                ["default_animation_clip_asset_id"] = clipAssetId.ToString(),
                ["animation_clip_asset_ids"] = new JArray(clipAssetId.ToString()),
            };

            WriteDocument(projectDirectory, skeletonAsset.FileName, skeletonDocument);
            WriteDocument(projectDirectory, clipAsset.FileName, clipDocument);
            WriteDocument(projectDirectory, "Hero.model", modelDocument);

            EditorAssetCatalogService.Add(new AssetInfo(skeletonAssetId)
            {
                Name = skeletonAsset.Name,
                FileName = skeletonAsset.FileName,
                AssetType = AssetInfo.InferAssetType(skeletonAsset.FileName),
            });
            EditorAssetCatalogService.Add(new AssetInfo(clipAssetId)
            {
                Name = clipAsset.Name,
                FileName = clipAsset.FileName,
                AssetType = AssetInfo.InferAssetType(clipAsset.FileName),
            });
            EditorAssetCatalogService.Add(new AssetInfo(modelAssetId)
            {
                Name = "Hero",
                FileName = "Hero.model",
                AssetType = AssetInfo.InferAssetType("Hero.model"),
            });
            EditorAssetCatalogService.Add(new AssetInfo(geometryAssetId)
            {
                Name = "HeroRaw",
                FileName = "Hero.fbx",
                AssetType = AssetInfo.InferAssetType("Hero.fbx"),
            });

            var assetContentManager = new AssetContentManager();
            AssetLoaderRegistry.RegisterLoaders(assetContentManager);

            // Shared instances: the clip must reference the very skeleton the manager hands out.
            var skeletonDefinition = assetContentManager.Acquire<SkeletonDefinition>(skeletonAssetId).Asset;
            var animationClip = assetContentManager.Acquire<AnimationClip>(clipAssetId).Asset;
            var skinnedMesh = assetContentManager.LoadCopy<SkinnedMesh>(modelAssetId);

            Assert.Equal(1, skeletonDefinition.Count);
            Assert.Equal("Root", skeletonDefinition.GetJoint(0).Name);
            Assert.Equal(1.0f, animationClip.DurationSeconds);
            Assert.True(ReferenceEquals(animationClip.Skeleton, skeletonDefinition));
            Assert.True(animationClip.TryGetJointTrack(0, out var runtimeTrack));
            Assert.NotNull(runtimeTrack);
            Assert.Equal(geometryAssetId, skinnedMesh.RiggedModelAssetId);
            Assert.Equal(skeletonAssetId, skinnedMesh.SkeletonAssetId);
            Assert.Equal(clipAssetId, skinnedMesh.DefaultAnimationClipAssetId);
            Assert.Single(skinnedMesh.AnimationClipAssetIds);
            Assert.Equal(clipAssetId, skinnedMesh.AnimationClipAssetIds[0]);

            // ADR-0037: a clip loaded as an asset holds its skeleton, and gives it back when it is freed.
            var heldAssets = new AssetContentManager();
            AssetLoaderRegistry.RegisterLoaders(heldAssets);
            var clipHold = heldAssets.Acquire<AnimationClip>(clipAssetId);
            var skeletonHold = heldAssets.Acquire<SkeletonDefinition>(skeletonAssetId);
            Assert.Same(skeletonHold.Asset, clipHold.Asset.Skeleton);

            clipHold.Dispose();
            Assert.Equal(1, heldAssets.CollectUnreferenced()); // the clip; the skeleton is still held
            skeletonHold.Dispose();
            Assert.Equal(1, heldAssets.CollectUnreferenced()); // now the skeleton
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(projectDirectory, recursive: true);
        }
    }

    [Fact]
    public void AKeyWithoutAValue_IsIgnored_WithOneWarningForTheFile()
    {
        var document = JObject.Parse("""
            { "id": "c0000000-0000-0000-0000-000000000001", "name": "Walk", "duration_seconds": 1,
              "joint_tracks": [ { "joint_name": "Root",
                "translation_keyframes": [ { "time_seconds": 0 } ],
                "rotation_keyframes": [],
                "scale_keyframes": [ { "time_seconds": 0 }, { "time_seconds": 1, "value": { "x": 2, "y": 2, "z": 2 } }, { "value": { "x": 1, "y": 1, "z": 1 } } ] } ] }
            """);
        var asset = new AnimationClipAsset { FileName = "Walk.skeletonAnim" };

        var warnings = CaptureWarnings(() => asset.Load(document));

        var track = Assert.Single(asset.JointTracks);
        Assert.Empty(track.TranslationKeyframes);
        Assert.Equal(2, track.ScaleKeyframes.Count);
        var warning = Assert.Single(warnings);
        Assert.Contains("Walk.skeletonAnim", warning);
        Assert.Contains("scale_keyframes.value", warning);
        Assert.Contains("scale_keyframes.time_seconds", warning);
        Assert.Contains("translation_keyframes.value", warning);
    }

    [Fact]
    public void AJointWithMissingValues_KeepsTheDefaults_WithOneWarningNamingTheFile()
    {
        string directory = CreateTempDirectory();
        try
        {
            string path = Path.Combine(directory, "Hero.skeleton");
            File.WriteAllText(path, """
                { "id": "c0000000-0000-0000-0000-000000000002", "name": "Hero",
                  "joints": [ { "name": "Root", "parent_index": -1, "skin_palette_index": 0,
                    "local_bind_transform": { "translation": { "x": 0, "y": 0, "z": 0 }, "rotation": { "x": 0, "y": 0, "z": 0, "w": 1 } } } ] }
                """);
            SkeletonDefinition skeleton = null;

            var warnings = CaptureWarnings(() => skeleton = (SkeletonDefinition)new SkeletonDefinitionLoader().LoadAsset(path, null));

            Assert.Equal(Microsoft.Xna.Framework.Vector3.One, skeleton.GetBindLocalTransform(0).Scale);
            var warning = Assert.Single(warnings);
            Assert.Contains(path, warning);
            Assert.Contains("local_bind_transform.scale", warning);
            Assert.Contains("inverse_bind_matrix", warning);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ACompleteSkeletonAndClip_AreReadWithoutAWarning()
    {
        var skeletonAsset = new SkeletonAsset { Name = "Hero" };
        skeletonAsset.Joints.Add(new SkeletonJointAsset
        {
            Name = "Root",
            ParentIndex = -1,
            LocalBindTransform = BoneTransform.Identity,
            InverseBindMatrix = Microsoft.Xna.Framework.Matrix.Identity,
            SkinPaletteIndex = 0,
        });
        var skeletonDocument = new JObject();
        SkeletonAssetJsonWriter.Save(skeletonAsset, skeletonDocument);
        var clipAsset = new AnimationClipAsset { Name = "Walk" };
        var track = new AnimationJointTrackAsset { JointName = "Root" };
        track.ScaleKeyframes.Add(new Vector3AnimationKeyframeAsset(0f, Microsoft.Xna.Framework.Vector3.One));
        clipAsset.JointTracks.Add(track);
        var clipDocument = new JObject();
        AnimationClipAssetJsonWriter.Save(clipAsset, clipDocument);

        var warnings = CaptureWarnings(() =>
        {
            new SkeletonAsset().Load(JObject.Parse(skeletonDocument.ToString()));
            new AnimationClipAsset().Load(JObject.Parse(clipDocument.ToString()));
        });

        Assert.Empty(warnings);
    }

    private static List<string> CaptureWarnings(Action action)
    {
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            action();
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        return logger.Warnings;
    }

    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    private static string CreateTempDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static void WriteDocument(string projectDirectory, string relativePath, JObject document)
    {
        string fullPath = Path.Combine(projectDirectory, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, document.ToString());
    }
}