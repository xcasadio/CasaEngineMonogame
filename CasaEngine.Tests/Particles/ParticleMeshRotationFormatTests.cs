using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Particles.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The rotation settings of mesh particles in a version 8 file and their validation (ADR-0408).</summary>
public sealed class ParticleMeshRotationFormatTests
{
    private static readonly Vector3Range Range = new(new Vector3(-10, 0, 5), new Vector3(20, 0, 5));

    private static readonly (string Path, Action<ParticleEmitterDefinition> Set)[] Settings =
    {
        ("initial.mesh_rotation_degrees", emitter => emitter.GetOrAddModule<MeshRotationModule>().RotationDegrees = Range),
        ("initial.mesh_angular_velocity", emitter => emitter.GetOrAddModule<MeshRotationModule>().AngularVelocity = Range),
        ("simulation.mesh_angular_damping", emitter => emitter.GetOrAddModule<MeshRotationModule>().AngularDamping = 0.5f),
        ("simulation.mesh_angular_velocity_over_lifetime", emitter => emitter.GetOrAddModule<MeshRotationModule>().AngularVelocityOverLife = FloatCurve.FadeOut()),
        ("collision.angular_retention", emitter => emitter.FindModule<GroundModule>().AngularRetention = 0.25f),
        ("renderer.mesh_alignment", emitter => emitter.FindModule<DrawModule>().MeshAlignment = ParticleMeshAlignment.CameraPlane),
    };

    public static TheoryData<int> SettingIndices => new(Enumerable.Range(0, Settings.Length));

    private static ParticleEffectAsset Asset()
    {
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Name = "Debris", Modules = { new RateModule(), new GroundModule() } };
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        emitter.FindModule<DrawModule>().RenderMode = ParticleRenderMode.Mesh;
        emitter.FindModule<DrawModule>().ModelAssetId = new Guid("9362ae40-4662-4088-b112-b986ad9fa1d0");
        asset.Emitters.Add(emitter);
        return asset;
    }

    private static JObject Save(ParticleEffectAsset asset)
    {
        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node);
        return node;
    }

    private static string LoadError(JObject node)
        => Assert.Throws<JsonSerializationException>(() => new ParticleEffectAsset().Load(node)).Message;

    [Theory]
    [MemberData(nameof(SettingIndices))]
    public void EachSetting_AloneNeedsVersion8_AndIsReadBack(int index)
    {
        ParticleEffectAsset asset = Asset();
        JObject without = Save(asset);
        Assert.Equal(3, (int)without["version"]!);
        Assert.Null(without.SelectToken("emitters[0]." + Settings[index].Path));

        Settings[index].Set(asset.Emitters[0]);
        Assert.Empty(asset.Validate());
        JObject saved = Save(asset);
        Assert.Equal(8, (int)saved["version"]!);
        Assert.NotNull(saved.SelectToken("emitters[0]." + Settings[index].Path));
        var loaded = new ParticleEffectAsset();
        loaded.Load(saved);
        Assert.True(JToken.DeepEquals(saved, Save(loaded)));
        // Nothing else was written for it.
        saved.SelectToken("emitters[0]." + Settings[index].Path)!.Parent!.Remove();
        saved["version"] = saved["schema_version"] = 3;
        Assert.True(JToken.DeepEquals(without, saved));

        JObject old = Save(asset);
        old["version"] = 7;
        Assert.Equal($"emitters[0].{Settings[index].Path}: requires particle version 8.", LoadError(old));
    }

    [Theory]
    [MemberData(nameof(SettingIndices))]
    public void EachSetting_IsRefusedOutsideMeshMode_UntilItIsCleared(int index)
    {
        ParticleEffectAsset asset = Asset();
        ParticleEmitterDefinition emitter = asset.Emitters[0];
        Settings[index].Set(emitter);
        emitter.FindModule<DrawModule>().RenderMode = ParticleRenderMode.Billboard;
        emitter.FindModule<DrawModule>().ModelAssetId = Guid.Empty;
        string key = Settings[index].Path.Split('.')[1];

        Assert.Equal($"Emitter 'Debris': {key} requires Mesh render mode.", Assert.Single(asset.Validate()));
        Assert.Contains($"{key} requires Mesh render mode.", Assert.Throws<ArgumentException>(() => new ParticleEmitterRuntime(emitter)).Message);
        Assert.Contains($"{key} requires Mesh render mode.", LoadError(Save(asset)));

        emitter.ClearMeshRotation();
        Assert.Empty(asset.Validate());
        Assert.Equal(3, (int)Save(asset)["version"]!);
    }

    [Theory]
    [InlineData("initial.mesh_rotation_degrees.min.x", 30, "emitters[0].initial.mesh_rotation_degrees: min must not be above max on any axis.")]
    [InlineData("initial.mesh_angular_velocity.max.z", "NaN", "emitters[0].initial.mesh_angular_velocity.max.z: expected a finite single-precision number.")]
    [InlineData("simulation.mesh_angular_damping", -1, "emitters[0].renderer: mesh_angular_damping must be finite and non-negative.")]
    [InlineData("collision.angular_retention", 1.5, "emitters[0].collision: angular_retention must be in [0, 1].")]
    [InlineData("renderer.mesh_alignment", "camera", "emitters[0].renderer.mesh_alignment: must be emitter, velocity, camera_plane, but is \"camera\".")]
    public void ABadValue_IsRefusedWithItsPath(string path, object value, string message)
    {
        ParticleEffectAsset asset = Asset();
        foreach (var (_, set) in Settings)
        {
            set(asset.Emitters[0]);
        }
        JObject node = Save(asset);
        ((JProperty)node.SelectToken("emitters[0]." + path)!.Parent!).Value = JToken.FromObject(value);

        Assert.Equal(message, LoadError(node));
    }
}
