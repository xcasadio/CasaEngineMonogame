using System.Reflection;
using CasaEngine.Framework.Scene.World;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Architecture;

/// <summary>
/// ADR-0527: the runtime loads and the editor saves. The compiled runtime may only save or write files where one of the
/// two lists below says so. <see cref="Allowed"/> holds the permanent exceptions; <see cref="Remaining"/> the deviations
/// still to remove, which only shrinks. A line that no code matches any more fails the test too.
/// </summary>
public sealed class RuntimeWriteRuleTests
{
    // The reason, then the findings it allows. These stay.
    private static readonly Dictionary<string, string[]> Allowed = new()
    {
        ["Opens a file for reading"] =
        [
            "read CasaEngine.Engine.Physics.CollisionTriangleMeshFormat.Load(String) -> new FileStream",
            "read CasaEngine.Framework.Assets.Loaders.CompiledEffectCacheFile.HashFile(String) -> new FileStream",
            "read CasaEngine.Framework.Assets.Loaders.CompiledEffectCacheFile.ReadByteCode(String, String, UInt16) -> new FileStream",
            "read CasaEngine.Framework.Audio.AssetContentManagerAudioClipProvider.OpenStream(Guid) -> new FileStream",
            "read CasaEngine.Framework.Video.MdecVideoAsset.Load(String) -> new FileStream",
            "read CasaEngine.Framework.Video.MdecVideoPlayer..ctor(GraphicsDevice, MdecVideoAsset, Action<MdecVideoPlayer>, AudioService, String, Object) -> new FileStream",
            "read CasaEngine.Framework.Video.MdecVideoPlayer.CreateAudio() -> new FileStream",
        ],
        ["Player's save game (ADR-0044)"] =
        [
            "read CasaEngine.Framework.SaveGames.SaveGameFileStorage.TryRead(String, ref Byte[]) -> new FileStream",
            "write CasaEngine.Framework.SaveGames.JsonSaveGameArchive.WriteFile(ISaveGameData, List<KeyValuePair<String, String>>) -> new StreamWriter",
            "write CasaEngine.Framework.SaveGames.SaveGameFileStorage.Delete(String) -> File.Delete",
            "write CasaEngine.Framework.SaveGames.SaveGameFileStorage.DeleteTemporaryFile(String) -> File.Delete",
            "read CasaEngine.Framework.SaveGames.SaveGameFileStorage.TryGetLastWriteTimeUtc(String, ref DateTime) -> File.OpenHandle",
            "write CasaEngine.Framework.SaveGames.SaveGameFileStorage.Write(String, Action<Stream>) -> Directory.CreateDirectory",
            "write CasaEngine.Framework.SaveGames.SaveGameFileStorage.Write(String, Action<Stream>) -> File.Move",
            "write CasaEngine.Framework.SaveGames.SaveGameFileStorage.Write(String, Action<Stream>) -> new FileStream",
            "fills CasaEngine.Framework.SaveGames.JsonSaveGameArchive.AddField(String, JToken)",
            "fills CasaEngine.Framework.SaveGames.JsonSaveGameArchive.WriteArrayElementCore(Int32, Int64, SaveGameIntegerKind)",
            "fills CasaEngine.Framework.SaveGames.JsonSaveGameArchive.WriteFile(ISaveGameData, List<KeyValuePair<String, String>>)",
        ],
        ["Snapshot of the character controller, kept in memory"] =
        [
            "save CasaEngine.Framework.Scene.Entities.Components.CharacterControllerInputSnapshot.Save()",
            "save CasaEngine.Framework.Scene.Entities.Components.CharacterControllerInputSnapshot.SaveVector2(Vector2)",
            "save CasaEngine.Framework.Scene.Entities.Components.CharacterControllerStateSnapshot.Save()",
            "save CasaEngine.Framework.Scene.Entities.Components.CharacterControllerStateSnapshot.SaveQuaternion(Quaternion)",
            "save CasaEngine.Framework.Scene.Entities.Components.CharacterControllerStateSnapshot.SaveVector2(Vector2)",
            "save CasaEngine.Framework.Scene.Entities.Components.CharacterControllerStateSnapshot.SaveVector3(Vector3)",
        ],
        ["The state a script gives to the editor"] =
        [
            "save CasaEngine.Framework.Scripting.GameplayProxy.Save(JObject)",
            "save CasaEngine.Framework.Scripting.IGameplayProxy.Save(JObject)",
        ],
        ["Converting an older document while loading it"] =
        [
            "fills CasaEngine.Framework.Audio.Mixing.AudioMixerAssetJsonSerializer.MigrateToCurrent(JObject)",
            "fills CasaEngine.Framework.Cutscenes.Serialization.CutsceneAssetUpgrader.Upgrade(JObject, ref CutsceneUpgradeReport)",
            "fills CasaEngine.Framework.Cutscenes.Serialization.CutsceneAssetUpgrader.UpgradeAction(JObject, String, Double, String, List<CutsceneUpgradeIssue>, ref Int32)",
            "fills CasaEngine.Framework.Scene.Cameras.CameraTrackAssetUpgrader.PerSecond(JToken, UInt32, UInt32)",
            "fills CasaEngine.Framework.Scene.Cameras.CameraTrackAssetUpgrader.Upgrade(JObject, String)",
        ],
        ["Reading: the document in memory holds what was read"] =
        [
            "fills CasaEngine.Framework.Assets.Data.TypedDataJson.ReadObject(JsonElement)",
            "fills CasaEngine.Framework.Materials.Serialization.MaterialSlotOverrideJsonSerializer.Load(MaterialSlotOverride, JObject)",
            "fills CasaEngine.Framework.Scene.Entities.Components.UnresolvedComponent.Load(JObject)",
        ],
        ["The log"] =
        [
            "write CasaEngine.Core.Logging.FileLogger..ctor(String) -> new StreamWriter",
        ],
        ["The player's display settings"] =
        [
            "write CasaEngine.Framework.Application.DisplaySettingsPersistence.Save(String, DisplaySettings) -> Directory.CreateDirectory",
            "write CasaEngine.Framework.Application.DisplaySettingsPersistence.Save(String, DisplaySettings) -> File.WriteAllText",
            "fills CasaEngine.Framework.Application.DisplaySettingsPersistence.Save(String, DisplaySettings)",
        ],
        ["Only reads: the FileStream is opened without a FileAccess"] =
        [
            "write CasaEngine.Framework.Assets.Loaders.EffectLoader.LoadAsset(String, AssetContentManager) -> new FileStream",
            "write CasaEngine.Framework.Assets.Loaders.Texture2DLoader.LoadAsset(String, AssetContentManager) -> new FileStream",
        ],
#if CASAENGINE_DEBUG_TOOLS
        ["Debug export: diagnostic data only, outside the project, absent without the debug tools"] =
        [
            "write CasaEngine.Framework.DebugTools.Internal.DebugOutputFolder.NewFile(String, String, DateTime, String[]) -> Directory.CreateDirectory",
            "write CasaEngine.Framework.DebugTools.Internal.MeasurementTools.Export() -> File.WriteAllText",
        ],
#endif
    };

    // The task of the change separate-saving-from-runtime, then the deviations it removes.
    private static readonly Dictionary<string, string[]> Remaining = new()
    {
        ["3.1"] =
        [
            "write CasaEngine.Framework.Configuration.Project.ProjectSettingsHelper.Save(String, ProjectSettings) -> Directory.CreateDirectory",
            "write CasaEngine.Framework.Configuration.Project.ProjectSettingsHelper.Save(String, ProjectSettings) -> File.WriteAllText",
            "fills CasaEngine.Framework.Configuration.Project.ProjectSettingsHelper.Save(String, ProjectSettings)",
        ],
        ["4.1"] =
        [
            "save CasaEngine.Framework.Dialogue.Serialization.DialogueAssetJsonSerializer.Save(DialogueAsset, JObject)",
        ],
        ["4.2"] =
        [
            "save CasaEngine.Framework.Materials.Serialization.MaterialAssetJsonSerializer.Save(MaterialAsset, JObject)",
            "save CasaEngine.Framework.Materials.Serialization.MaterialInstanceDataJsonSerializer.Save(MaterialInstanceData, JObject)",
            "save CasaEngine.Framework.Materials.Serialization.MaterialSlotOverrideJsonSerializer.Save(MaterialSlotOverride, JObject)",
            "save CasaEngine.Framework.Materials.Serialization.MaterialValueJsonSerializer.Save(MaterialPropertyType, MaterialValue)",
            "save CasaEngine.Framework.Materials.Serialization.MaterialValueJsonSerializer.SaveColor(Color)",
            "save CasaEngine.Framework.Materials.Serialization.MaterialValueJsonSerializer.SaveTyped(MaterialValue)",
            "save CasaEngine.Framework.Materials.Serialization.MaterialValueJsonSerializer.SaveVector2(Vector2)",
            "save CasaEngine.Framework.Materials.Serialization.MaterialValueJsonSerializer.SaveVector3(Vector3)",
            "save CasaEngine.Framework.Materials.Serialization.MaterialValueJsonSerializer.SaveVector4(Vector4)",
        ],
        ["4.3"] =
        [
            "save CasaEngine.Framework.Assets.Animations.AnimationAuthoringJsonSerialization.SaveBoneTransform(BoneTransform)",
            "save CasaEngine.Framework.Assets.Animations.AnimationAuthoringJsonSerialization.SaveMatrix(Matrix)",
            "save CasaEngine.Framework.Assets.Animations.AnimationAuthoringJsonSerialization.SaveQuaternion(Quaternion)",
            "save CasaEngine.Framework.Assets.Animations.AnimationAuthoringJsonSerialization.SaveVector3(Vector3)",
            "save CasaEngine.Framework.Assets.Animations.AnimationClipAssetJsonSerializer.Save(AnimationClipAsset, JObject)",
            "save CasaEngine.Framework.Assets.Animations.AnimationClipAssetJsonSerializer.SaveEvent(AnimationEventAsset)",
            "save CasaEngine.Framework.Assets.Animations.AnimationClipAssetJsonSerializer.SaveInterpolation(JObject, String, AnimationInterpolationMode)",
            "save CasaEngine.Framework.Assets.Animations.AnimationClipAssetJsonSerializer.SaveJointTrack(AnimationJointTrackAsset)",
            "save CasaEngine.Framework.Assets.Animations.AnimationClipAssetJsonSerializer.SaveQuaternionKeyframes(IReadOnlyList<QuaternionAnimationKeyframeAsset>)",
            "save CasaEngine.Framework.Assets.Animations.AnimationClipAssetJsonSerializer.SaveVector3Keyframes(IReadOnlyList<Vector3AnimationKeyframeAsset>)",
            "save CasaEngine.Framework.Assets.Animations.AnimationEventAssetJsonSerializer.Save(AnimationEventAsset)",
            "save CasaEngine.Framework.Assets.Animations.AnimationEventAssetJsonSerializer.SaveSound(AnimationEventSoundAsset)",
            "save CasaEngine.Framework.Assets.Animations.SkeletonAssetJsonSerializer.Save(SkeletonAsset, JObject)",
            "save CasaEngine.Framework.Assets.Animations.SkeletonAssetJsonSerializer.SaveJoint(SkeletonJointAsset)",
            "save CasaEngine.Framework.Assets.Animations.SkinnedMeshAssetJsonSerializer.Save(SkinnedMeshAsset, JObject)",
        ],
        ["4.4"] =
        [
            "save CasaEngine.Framework.Rendering.Environment.ColorPipelineSettings.Save(JObject)",
            "save CasaEngine.Framework.Rendering.Environment.DepthWarpSettings.Save(JObject)",
            "save CasaEngine.Framework.Rendering.Environment.FogSettings.Save(JObject)",
            "save CasaEngine.Framework.Rendering.Environment.PhysicalAtmosphereSettingsJsonSerializer.Save(PhysicalAtmosphereSettings)",
            "save CasaEngine.Framework.Rendering.Environment.PhysicalAtmosphereSettingsJsonSerializer.SaveColor(Color)",
            "save CasaEngine.Framework.Rendering.Environment.PhysicalAtmosphereSettingsJsonSerializer.SaveVector3(Vector3)",
            "save CasaEngine.Framework.Rendering.Environment.ProceduralSkySettingsJsonSerializer.Save(ProceduralSkySettings)",
            "save CasaEngine.Framework.Rendering.Environment.ProceduralSkySettingsJsonSerializer.SaveColor(Color)",
            "save CasaEngine.Framework.Rendering.Environment.WorldEnvironmentSettings.Save(JObject)",
            "save CasaEngine.Framework.Rendering.Environment.WorldEnvironmentSettings.SaveColor(Color)",
            "save CasaEngine.Framework.Rendering.Environment.WorldEnvironmentSettings.SaveVector3(Vector3)",
            "save CasaEngine.Framework.Rendering.Shadows.ShadowSettings.Save(JObject)",
            "save CasaEngine.Framework.Rendering.Shadows.ShadowSettings.SaveIfNotDefault(JObject, String, Single, Single)",
        ],
        ["4.5"] =
        [
            "save CasaEngine.Framework.Assets.Animations.RetargetProfileAssetJsonSerializer.Save(RetargetProfileAsset, JObject)",
            "save CasaEngine.Framework.Assets.Animations.RetargetProfileAssetJsonSerializer.SaveMapping(RetargetJointMappingAsset)",
            "save CasaEngine.Framework.Rendering.Environment.EnvironmentAssetJsonSerializer.Save(EnvironmentAsset, JObject)",
            "save CasaEngine.Framework.Rendering.Environment.EnvironmentAssetJsonSerializer.SaveVector3(Vector3)",
        ],
        ["4.6"] =
        [
            "save CasaEngine.Framework.Rendering.Models.StaticMorphJsonSerializer.SaveClips(StaticModel, JObject)",
            "save CasaEngine.Framework.Rendering.Models.StaticMorphJsonSerializer.SaveMesh(StaticModelMesh, JObject)",
            "save CasaEngine.Framework.Rendering.Models.StaticMorphJsonSerializer.SaveNode(StaticModelNode, JObject)",
            "save CasaEngine.Framework.Rendering.Models.StaticMorphJsonSerializer.SaveWeights(StaticMorphWeights)",
            "save CasaEngine.Framework.Scene.Entities.Components.SkinnedMeshTextureFlipbookJsonSerializer.Save(SkinnedMeshComponent, JObject)",
            "save CasaEngine.Framework.Scene.Entities.Components.SkinnedMeshTextureFlipbookJsonSerializer.Write(SkinnedMeshTextureFlipbook)",
        ],
        ["5.1"] =
        [
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.Save(ParticleEffectAsset, JObject)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.Save(ParticleEffectAsset, JObject, Boolean)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveCollision(ParticleGroundCollisionModule)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveColor(Color)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveColorGradient(ColorGradient)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveDiscreteRange(DiscreteFloatRange)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveEmission(ParticleEmissionModule)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveEmitter(ParticleEmitterDefinition, JObject)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveFlipbook(ParticleFlipbookModule)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveFloatCurve(FloatCurve)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveFloatRange(FloatRange)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveForce(ParticleForce)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveInitial(ParticleInitialModule)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveRenderer(ParticleRendererModule)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveShape(ParticleShapeModule)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveSimulation(ParticleSimulationModule)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveSubEmitters(ParticleEmitterDefinition, JObject)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveTrail(ParticleTrailModule)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveVector2(Vector2)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveVector2Range(Vector2Range)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveVector3(Vector3)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.SaveVector3Range(Vector3Range)",
            "save CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.WriteVersion(JObject, Int32)",
        ],
        ["5.3"] =
        [
            "save CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer.Save(VisualEffectAsset, JObject)",
            "save CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer.SaveAnchor(EffectAnchorData)",
            "save CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer.SaveBoneWalk(VisualEffectBoneWalk)",
            "save CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer.SaveCameraAnchor(EffectCameraAnchorData)",
            "save CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer.SaveColor(Vector4)",
            "save CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer.SaveElement(VisualEffectElement)",
            "save CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer.SaveEndAnchorAndPath(JObject, IVisualEffectPathElement)",
            "save CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer.SaveKeyValue(VisualEffectProperty, EffectTrackKind, Vector4)",
            "save CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer.SaveMeshFlipbook(VisualEffectMeshFlipbook)",
            "save CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer.SaveMeshMorph(VisualEffectMeshMorph)",
            "save CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer.SavePath(EffectPathData)",
            "save CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer.SaveTrack(VisualEffectProperty, EffectTrack)",
            "save CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer.SaveTrail(VisualEffectTrailElement, JObject)",
            "save CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer.SaveUnlessZero(JObject, String, Single)",
            "save CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer.SaveVector3(Vector3)",
        ],
        ["5.4"] =
        [
            "save CasaEngine.Framework.Cutscenes.Serialization.CutsceneAssetJsonSerializer.Save(CutsceneAsset, JObject)",
            "save CasaEngine.Framework.Cutscenes.Serialization.CutsceneAssetJsonSerializer.SaveAction(CutsceneActionData)",
            "save CasaEngine.Framework.Cutscenes.Serialization.CutsceneAssetJsonSerializer.SaveActions(List<CutsceneActionData>)",
            "save CasaEngine.Framework.Cutscenes.Serialization.CutsceneAssetJsonSerializer.SaveAnimateTransform(AnimateTransformCutsceneActionData, JObject)",
            "save CasaEngine.Framework.Cutscenes.Serialization.CutsceneAssetJsonSerializer.SaveCameraShake(CameraShakeCutsceneActionData, JObject)",
            "save CasaEngine.Framework.Cutscenes.Serialization.CutsceneAssetJsonSerializer.SaveCameraShotOrbit(CameraShotOrbitData)",
            "save CasaEngine.Framework.Cutscenes.Serialization.CutsceneAssetJsonSerializer.SaveCameraShotPoint(CameraShotPointData)",
            "save CasaEngine.Framework.Cutscenes.Serialization.CutsceneAssetJsonSerializer.SaveColor(Color)",
            "save CasaEngine.Framework.Cutscenes.Serialization.CutsceneAssetJsonSerializer.SaveFadeScreen(FadeScreenCutsceneActionData, JObject)",
            "save CasaEngine.Framework.Cutscenes.Serialization.CutsceneAssetJsonSerializer.SaveFollowPath(FollowPathCutsceneActionData, JObject)",
            "save CasaEngine.Framework.Cutscenes.Serialization.CutsceneAssetJsonSerializer.SaveVector3(Vector3)",
        ],
    };

    [Fact]
    public void TheRuntimeSavesNothingOutsideTheListedPlaces()
    {
        var found = RuntimeWriteScanner.Scan(typeof(World).Assembly.GetTypes());

        var allowed = Allowed.Values.SelectMany(findings => findings).ToList();
        var remaining = Remaining.Values.SelectMany(findings => findings).ToList();
        var listed = allowed.Concat(remaining).ToHashSet();
        var unlisted = found.Where(finding => !listed.Contains(finding)).ToList();
        var stale = listed.Where(finding => !found.Contains(finding)).Order(StringComparer.Ordinal).ToList();

        Assert.True(unlisted.Count == 0,
            "The runtime saves or writes where ADR-0527 does not allow it. Move the writer to CasaEngine.EditorServices:\n"
            + string.Join("\n", unlisted));
        Assert.True(stale.Count == 0, "No code matches these lines any more, remove them:\n" + string.Join("\n", stale));
        Assert.Equal(allowed.Count + remaining.Count, listed.Count);
    }

    [Fact]
    public void TheScannerSeesTheWaysAWriteCanBeHidden()
    {
        var samples = new[] { typeof(Samples) }
            .Concat(typeof(Samples).GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public));
        var found = RuntimeWriteScanner.Scan(samples);

        var prefix = typeof(Samples).FullName;
        var expected = new[]
        {
            $"fills {prefix}..cctor()",
            $"fills {prefix}.Fill(JObject)",
            $"fills {prefix}.IntoAList(List<JObject>)",
            $"fills {prefix}.ToDocument()",
            $"fills {prefix}.get_Document()",
            $"fills {prefix}+Sink.CasaEngine.Tests.Architecture.RuntimeWriteRuleTests.ISink.Put(JObject)",
            $"fills {prefix}.SaveLater()",
            $"fills {prefix}.SaveMany()",
            $"read {prefix}.Reads(String) -> new FileStream",
            $"read {prefix}.ReadsByHandle(String) -> File.OpenHandle",
            $"save {prefix}.SaveParameter(JObject)",
            $"save {prefix}.SaveParameter(JObject, List<Int32>)",
            $"save {prefix}.SerializeResult(Int32)",
            $"save {prefix}.UsesALocalFunction(JObject)",
            $"write {prefix}.AsAMethodGroup() -> File.Delete",
            $"write {prefix}.InALambda(String, Int32[]) -> File.WriteAllText",
            $"write {prefix}.InALocalFunction(String) -> Directory.CreateDirectory",
            $"write {prefix}.InAnAsyncMethod(String) -> new StreamWriter",
            $"write {prefix}.InAnIterator(String) -> File.Copy",
            $"write {prefix}.Writes(String) -> new FileStream",
            $"write {prefix}.Writes(List<String>) -> File.Delete",
        };

        Assert.Equal(expected.Order(StringComparer.Ordinal), found);
    }

    private interface ISink
    {
        void Put(JObject node);
    }

    private static class Samples
    {
        private static readonly Action<JObject> Stored = node => node["a"] = 1;

        public static JObject Document
        {
            get
            {
                var node = new JObject();
                node.Add("a", 1);
                return node;
            }
        }

        public static void Fill(JObject node) => node["a"] = 1;

        public static JObject ToDocument() => new(new JProperty("a", 1));

        public static void IntoAList(List<JObject> nodes) => nodes[0]["a"] = 1;

        public static Task<JObject> SaveLater() => Task.FromResult(new JObject { ["a"] = 1 });

        public static IEnumerable<JObject> SaveMany()
        {
            yield return new JObject { ["a"] = 1 };
        }

        public static void SaveParameter(JObject node) => node["a"] = 1;

        public static void SaveParameter(JObject node, List<int> values) => node["a"] = values.Count;

        public static JArray SerializeResult(int count) => new(count);

        public static void UsesALocalFunction(JObject node)
        {
            WriteInto(node);

            static void WriteInto(JObject target) => target["a"] = 1;
        }

        public static void InALambda(string path, int[] values)
        {
            foreach (var value in values.Select(v => v + path.Length))
            {
                Action write = () => File.WriteAllText(path, value.ToString());
                write();
            }
        }

        public static void InALocalFunction(string path)
        {
            Create();

            void Create() => Directory.CreateDirectory(path);
        }

        public static async Task InAnAsyncMethod(string path)
        {
            await Task.Yield();
            using var writer = new StreamWriter(path);
        }

        public static IEnumerable<int> InAnIterator(string path)
        {
            yield return 1;
            File.Copy(path, path + ".copy");
        }

        public static Action<string> AsAMethodGroup() => File.Delete;

        public static void Reads(string path)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        }

        public static void ReadsByHandle(string path)
        {
            using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        }

        public static void Writes(string path)
        {
            using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        }

        public static void Writes(List<string> paths)
        {
            foreach (var path in paths)
            {
                File.Delete(path);
            }
        }

        public sealed class Sink : ISink
        {
            void ISink.Put(JObject node) => node["a"] = 1;
        }
    }
}
