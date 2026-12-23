using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Spatial;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Audio;
using Microsoft.Xna.Framework;
using Xunit;
using NumericsVector3 = System.Numerics.Vector3;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// An attach point is an empty named node of the glTF, child of a skin bone (ADR-0381 D1): the reader makes it a joint of the
/// skeleton that is not in the skin palette, and every action that cites a bone finds it by its name, with the translation and
/// the rotation of the node as an offset from its bone. The probe has two skin bones, "root" at the origin and "arm" one meter
/// along X under it, and the empty node "tip_socket" two meters along X under "arm", turned 90 degrees about Z. The clip
/// "Swing" turns "arm" 90 degrees about Y in one second. The entity is four meters in front of the listener, at (0, 0, -4).
/// </summary>
public sealed class AttachPointJointTests
{
    private const string Socket = "tip_socket";
    private const int Rate = 4;
    private static readonly Guid SoundAssetId = Guid.Parse("5a0c3f1e-7d2b-4c61-9e8a-0b4d6f2a1c37");
    private static readonly AudioVoiceHandle FirstVoice = new(0, 0);
    private static readonly Vector3 EntityPosition = new(0f, 0f, -4f);

    /// <summary>The socket at bind: (1 + 2, 0, 0) in the model, five meters from the listener.</summary>
    private static readonly Vector3 SocketAtBind = new(3f, 0f, -4f);

    /// <summary>The socket at the end of "Swing": the arm turned 90 degrees about Y carries (2, 0, 0) to (0, 0, -2).</summary>
    private static readonly Vector3 SocketAfterSwing = new(1f, 0f, -6f);

    [Fact]
    public void TheEmptyNode_IsAJointOutOfTheSkinPalette()
    {
        string path = CreateAttachPointGltfProbe();
        try
        {
            RiggedModel model = new GltfRiggedModelReader().LoadAsset(path);
            Assert.NotNull(model);

            SkeletonDefinition skeleton = model.SkeletonDefinition;
            Assert.True(skeleton.TryGetJointIndex(Socket, out int socket));
            Assert.True(skeleton.TryGetJointIndex("arm", out int arm));
            Assert.True(skeleton.TryGetJointIndex("root", out int root));
            Assert.Equal(-1, skeleton.Joints[socket].SkinPaletteIndex);
            Assert.True(skeleton.Joints[arm].SkinPaletteIndex >= 0);
            Assert.True(skeleton.Joints[root].SkinPaletteIndex >= 0);
            Assert.Equal(arm, skeleton.Joints[socket].ParentIndex);

            // The skin palette has its dummy slot 0, then the two bones of the skin, and not the socket.
            Assert.Equal(new[] { "DummyBone0", "root", "arm" }, model.FlatListToBoneNodes.Select(node => node.Name).ToArray());
        }
        finally
        {
            DeleteProbeDirectory(path);
        }
    }

    [Fact]
    public void PlaySound_StartsAtTheSocket_AndFollowsTheClipWithFollow()
    {
        var fixture = new Fixture();
        string path = CreateAttachPointGltfProbe();
        try
        {
            SkinnedMeshComponent mesh = fixture.AddRig(path);
            AssertNear(SocketAtBind, SocketWorld(mesh).Translation);
            Assert.True(mesh.PlayAnimation("Swing", false));
            CutsceneDirector director = fixture.World.RuntimeSystems.CreateCutsceneDirector(Rate);
            var sequence = new SequenceCutsceneActionData();
            sequence.Actions.Add(new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor", Bone = Socket, Follow = true });
            sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 100f });
            director.Play(new CutsceneAsset { Name = "Socket", RootAction = sequence });

            director.Step();
            fixture.Service.Update(0.016f);

            // Five meters away: a gain of 1 / 5, heard on the right.
            Assert.Equal(1, fixture.Backend.PlayCount);
            AudioVoiceParameters started = fixture.Backend.GetParameters(FirstVoice);
            Assert.Equal(1f / SocketAtBind.Length(), started.Volume, 0.01f);
            Assert.True(started.Pan > 0.5f);

            // The clip turns the arm: the followed voice goes with the socket, to (1, 0, -6), almost straight ahead.
            mesh.Update(1f);
            AssertNear(SocketAfterSwing, SocketWorld(mesh).Translation);
            director.Step();
            fixture.Service.Update(0.016f);

            AudioVoiceParameters followed = fixture.Backend.GetParameters(FirstVoice);
            Assert.Equal(1f / SocketAfterSwing.Length(), followed.Volume, 0.01f);
            Assert.True(followed.Pan < started.Pan);
        }
        finally
        {
            DeleteProbeDirectory(path);
        }
    }

    [Fact]
    public void PlayEffect_PlacesItsElementOnTheSocket()
    {
        var fixture = new Fixture();
        string path = CreateAttachPointGltfProbe();
        try
        {
            SkinnedMeshComponent mesh = fixture.AddRig(path);
            Assert.True(mesh.PlayAnimation("Swing", false));
            mesh.Update(1f);
            VisualEffectMeshElement element = fixture.Mesh();
            element.Anchor = null;
            Guid effectId = fixture.Add(Effect(element), "socket-effect");
            CutsceneDirector director = fixture.World.RuntimeSystems.CreateCutsceneDirector(Rate);
            var action = new PlayEffectCutsceneActionData { EffectAssetId = effectId, EntityName = "Actor", Bone = Socket, Wait = false };
            var sequence = new SequenceCutsceneActionData();
            sequence.Actions.Add(action);
            sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 100f });
            director.Play(new CutsceneAsset { Name = "Socket", RootAction = sequence });

            director.Step();

            Assert.Equal(CutsceneRuntimeState.Playing, director.GetDebugSnapshot().State);
            AssertNear(SocketAfterSwing, Assert.Single(fixture.Elements()).RootComponent!.LocalPosition);
        }
        finally
        {
            DeleteProbeDirectory(path);
        }
    }

    [Fact]
    public void AnEffectAnchor_InheritsThePositionAndTheRotationOfTheSocket()
    {
        var fixture = new Fixture();
        string path = CreateAttachPointGltfProbe();
        try
        {
            SkinnedMeshComponent mesh = fixture.AddRig(path);
            Assert.True(mesh.PlayAnimation("Swing", false));
            mesh.Update(1f);
            VisualEffectMeshElement element = fixture.Mesh();
            element.Anchor = new EffectAnchorData { Target = "Actor", Bone = Socket, InheritBoneRotation = true, Follow = false };
            CutsceneDirector director = fixture.World.RuntimeSystems.CreateCutsceneDirector(Rate);

            Assert.True(director.PlayEffect(Effect(element)) > 0, director.LastEffectFailure);

            SceneComponent placed = Assert.Single(fixture.Elements()).RootComponent!;
            Matrix socket = SocketWorld(mesh);
            Assert.True(socket.Decompose(out _, out Quaternion socketRotation, out Vector3 socketPosition));
            AssertNear(SocketAfterSwing, socketPosition);
            AssertNear(socketPosition, placed.LocalPosition);
            AssertNear(socketRotation, placed.LocalOrientation);

            // The node turns X to Y about Z, then the arm turns about Y, which keeps Y and carries -X to Z.
            AssertNear(Vector3.UnitY, Vector3.Transform(Vector3.UnitX, placed.LocalOrientation));
            AssertNear(Vector3.UnitZ, Vector3.Transform(Vector3.UnitY, placed.LocalOrientation));
        }
        finally
        {
            DeleteProbeDirectory(path);
        }
    }

    [Fact]
    public void AMisspelledSocket_FailsTheActionNamingTheActionTheEntityAndTheBone()
    {
        var fixture = new Fixture();
        string path = CreateAttachPointGltfProbe();
        try
        {
            fixture.AddRig(path);
            CutsceneDirector director = fixture.World.RuntimeSystems.CreateCutsceneDirector(Rate);
            director.Play(new CutsceneAsset
            {
                Name = "Socket",
                RootAction = new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor", Bone = "tip_sockte" },
            });

            director.Step();

            CutsceneDebugSnapshot snapshot = director.GetDebugSnapshot();
            Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
            Assert.Equal("PlaySound: bone 'tip_sockte' was not found in the skeleton of entity 'Actor'.", snapshot.ActiveActionStopReason);
            Assert.Equal(0, fixture.Backend.PlayCount);
        }
        finally
        {
            DeleteProbeDirectory(path);
        }
    }

    /// <summary>The world matrix of the socket in the logical pose, the one the actions read.</summary>
    private static Matrix SocketWorld(SkinnedMeshComponent mesh)
    {
        SkeletonPoseModel pose = mesh.CurrentModelPose;
        Assert.True(pose.Skeleton.TryGetJointIndex(Socket, out int socket));
        return pose.GetTransform(socket) * mesh.WorldMatrixWithScale;
    }

    private static VisualEffectAsset Effect(params VisualEffectElement[] elements)
    {
        var effect = new VisualEffectAsset { Name = "socket", DurationSeconds = 10.0 };
        effect.Elements.AddRange(elements);
        return effect;
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < 1e-5f, $"expected {expected}, got {actual}");
    }

    private static void AssertNear(Quaternion expected, Quaternion actual)
    {
        // q and -q are the same rotation.
        float dot = Math.Abs(Quaternion.Dot(Quaternion.Normalize(expected), Quaternion.Normalize(actual)));
        Assert.True(1f - dot < 1e-5f, $"expected {expected}, got {actual}");
    }

    /// <summary>
    /// The probe of the class summary: a triangle weighted to "arm" on the node "body", the skin [root, arm] with identity
    /// inverse bind matrices except the translation of "arm", and the empty node "tip_socket" under "arm".
    /// </summary>
    internal static string CreateAttachPointGltfProbe()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        byte[] positionBytes = FloatBytes(1f, 0f, 0f, 2f, 0f, 0f, 1f, 1f, 0f);
        byte[] jointBytes = [1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0];
        byte[] weightBytes = FloatBytes(1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f);
        byte[] indexBytes = [0, 0, 1, 0, 2, 0, 0, 0];
        byte[] inverseBindBytes = FloatBytes(
            1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f,
            1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f, 0f, -1f, 0f, 0f, 1f);
        byte[] timeBytes = FloatBytes(0f, 1f);
        float half = MathF.Sqrt(0.5f);
        // Rotation of "arm" about Y: identity, then 90 degrees.
        byte[] rotationBytes = FloatBytes(0f, 0f, 0f, 1f, 0f, half, 0f, half);

        var buffer = new MemoryStream();
        int positionOffset = AppendToBuffer(buffer, positionBytes);
        int jointOffset = AppendToBuffer(buffer, jointBytes);
        int weightOffset = AppendToBuffer(buffer, weightBytes);
        int indexOffset = AppendToBuffer(buffer, indexBytes);
        int inverseBindOffset = AppendToBuffer(buffer, inverseBindBytes);
        int timeOffset = AppendToBuffer(buffer, timeBytes);
        int rotationOffset = AppendToBuffer(buffer, rotationBytes);
        string encodedBuffer = Convert.ToBase64String(buffer.ToArray());
        string socketRotation = $"[ 0.0, 0.0, {half.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}, {half.ToString("R", System.Globalization.CultureInfo.InvariantCulture)} ]";

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0, 3 ] } ],
          "nodes": [
            { "name": "root", "children": [ 1 ] },
            { "name": "arm", "translation": [ 1.0, 0.0, 0.0 ], "children": [ 2 ] },
            { "name": "tip_socket", "translation": [ 2.0, 0.0, 0.0 ], "rotation": {{socketRotation}} },
            { "name": "body", "mesh": 0, "skin": 0 }
          ],
          "skins": [ { "joints": [ 0, 1 ], "inverseBindMatrices": 4 } ],
          "meshes": [
            { "name": "Arm", "primitives": [ { "attributes": { "POSITION": 0, "JOINTS_0": 1, "WEIGHTS_0": 2 }, "indices": 3 } ] }
          ],
          "animations": [
            {
              "name": "Swing",
              "channels": [ { "sampler": 0, "target": { "node": 1, "path": "rotation" } } ],
              "samplers": [ { "input": 5, "output": 6, "interpolation": "LINEAR" } ]
            }
          ],
          "buffers": [
            { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": {{buffer.Length}} }
          ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": {{positionOffset}}, "byteLength": {{positionBytes.Length}}, "target": 34962 },
            { "buffer": 0, "byteOffset": {{jointOffset}}, "byteLength": {{jointBytes.Length}}, "target": 34962 },
            { "buffer": 0, "byteOffset": {{weightOffset}}, "byteLength": {{weightBytes.Length}}, "target": 34962 },
            { "buffer": 0, "byteOffset": {{indexOffset}}, "byteLength": 6, "target": 34963 },
            { "buffer": 0, "byteOffset": {{inverseBindOffset}}, "byteLength": {{inverseBindBytes.Length}} },
            { "buffer": 0, "byteOffset": {{timeOffset}}, "byteLength": {{timeBytes.Length}} },
            { "buffer": 0, "byteOffset": {{rotationOffset}}, "byteLength": {{rotationBytes.Length}} }
          ],
          "accessors": [
            { "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3", "max": [ 2.0, 1.0, 0.0 ], "min": [ 1.0, 0.0, 0.0 ] },
            { "bufferView": 1, "byteOffset": 0, "componentType": 5121, "count": 3, "type": "VEC4" },
            { "bufferView": 2, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC4" },
            { "bufferView": 3, "byteOffset": 0, "componentType": 5123, "count": 3, "type": "SCALAR", "max": [ 2 ], "min": [ 0 ] },
            { "bufferView": 4, "byteOffset": 0, "componentType": 5126, "count": 2, "type": "MAT4" },
            { "bufferView": 5, "byteOffset": 0, "componentType": 5126, "count": 2, "type": "SCALAR", "max": [ 1.0 ], "min": [ 0.0 ] },
            { "bufferView": 6, "byteOffset": 0, "componentType": 5126, "count": 2, "type": "VEC4" }
          ]
        }
        """;

        string gltfPath = Path.Combine(directory, "attach_point.gltf");
        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    /// <summary>A skinned mesh component on the probe at <paramref name="path"/>, read by the glTF reader, with its bind pose.</summary>
    internal static SkinnedMeshComponent CreateRig(string path)
    {
        RiggedModel model = new GltfRiggedModelReader().LoadAsset(path);
        Assert.NotNull(model);
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(model);
        return new SkinnedMeshComponent { SkinnedMesh = skinnedMesh };
    }

    private static byte[] FloatBytes(params float[] values)
    {
        var bytes = new byte[values.Length * sizeof(float)];
        Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
        return bytes;
    }

    private static int AppendToBuffer(MemoryStream buffer, byte[] data)
    {
        while (buffer.Length % 4 != 0)
        {
            buffer.WriteByte(0);
        }

        int offset = (int)buffer.Length;
        buffer.Write(data);
        return offset;
    }

    internal static void DeleteProbeDirectory(string modelPath)
    {
        string? directory = Path.GetDirectoryName(modelPath);
        if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// A world whose game serves assets by id (a model for the mesh elements, the sound, the effects) and the audio service of
    /// the fake backend, with the listener at the origin looking toward -Z and a spatial sound of reference distance one, so a
    /// voice d meters away plays at a gain of 1 / d.
    /// </summary>
    private sealed class Fixture
    {
        private readonly Dictionary<Guid, AssetInfo> _infos = new();
        private readonly Dictionary<Type, Dictionary<string, object>> _assets = new();
        private readonly object _listenerSource = new();

        public Fixture()
        {
            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, new GameComponentCollection());
            Manager = new AssetContentManager
            {
                RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => _infos.GetValueOrDefault(id)),
            };
            SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), Manager);

            var provider = new FakeAudioClipProvider();
            Service = new AudioService(Backend) { ClipProvider = provider };
            Service.SetListener(_listenerSource, AudioListenerPose.Create(NumericsVector3.Zero, new NumericsVector3(0f, 0f, -1f), NumericsVector3.UnitY));
            var sound = new SoundAsset
            {
                Name = "clip",
                AudioFileAssetId = provider.Register(new FakeAudioClip("clip")),
                SpatialMode = AudioSpatialMode.Spatial3D,
                DistanceModel = AudioDistanceModel.InverseDistanceClamped,
                ReferenceDistance = 1f,
                MaxDistance = float.MaxValue,
                RolloffFactor = 1f,
            };
            Add(sound, "sound", SoundAssetId);
            var audioComponent = (AudioSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(AudioSystemComponent));
            SetBackingField(audioComponent, nameof(AudioSystemComponent.Service), Service);
            SetBackingField(game, nameof(CasaEngineGame.AudioSystemComponent), audioComponent);

            World = new World();
            SetBackingField(World, nameof(World.Game), game);
            ModelId = Add(new StaticModel(), "model");
        }

        public World World { get; }

        public AssetContentManager Manager { get; }

        public FakeAudioBackend Backend { get; } = new();

        public AudioService Service { get; }

        public Guid ModelId { get; }

        /// <summary>The probe read by the glTF reader, on the root of the entity "Actor" at <see cref="EntityPosition"/>.</summary>
        public SkinnedMeshComponent AddRig(string path)
        {
            SkinnedMeshComponent mesh = CreateRig(path);
            mesh.LocalPosition = EntityPosition;
            World.Entities.Add(new Entity { Name = "Actor", RootComponent = mesh });
            return mesh;
        }

        public VisualEffectMeshElement Mesh() => new() { StartSeconds = 0.0, ModelAssetId = ModelId };

        public Guid Add<T>(T asset, string name, Guid? assetId = null)
            where T : class
        {
            Guid id = assetId ?? Guid.NewGuid();
            string fileName = $"{name}-{id:N}.asset";
            _infos[id] = new AssetInfo(id) { Name = name, FileName = fileName };
            if (!_assets.TryGetValue(typeof(T), out Dictionary<string, object> map))
            {
                map = new Dictionary<string, object>();
                _assets[typeof(T)] = map;
                Manager.RegisterAssetLoader(typeof(T), new MapLoader(map));
            }

            map[fileName] = asset;
            return id;
        }

        /// <summary>The entities of the elements of the effects, in the order they entered the world.</summary>
        public List<Entity> Elements()
            => World.Entities.Where(entity => entity.Name != null && entity.Name.StartsWith("Effect '", StringComparison.Ordinal)).ToList();
    }

    private sealed class MapLoader : IAssetLoader
    {
        private readonly Dictionary<string, object> _map;

        public MapLoader(Dictionary<string, object> map) => _map = map;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => _map[Path.GetFileName(fileName)];

        public bool IsFileSupported(string fileName) => true;
    }

    private static void SetBackingField(object instance, string propertyName, object value)
    {
        FieldInfo? field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }
}
