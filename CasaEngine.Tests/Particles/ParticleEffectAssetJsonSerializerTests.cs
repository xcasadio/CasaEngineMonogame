using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.Particles;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using CasaEngine.Tests.Serialization;
using Xunit;

namespace CasaEngine.Tests.Particles;

[Collection(ProjectEnvironmentCollection.Name)]
public class ParticleEffectAssetJsonSerializerTests
{
    private static readonly Guid SampleProjectSmokePuffAssetId = Guid.Parse("4cbd68f9-ad8e-4f5f-9ad7-8a0c85a1da61");
    private static readonly Guid SampleProjectSparkBurstAssetId = Guid.Parse("5d8e9d4b-bf9b-43df-994d-74a275dbff3f");
    private static readonly Guid SampleProjectFireLoopAssetId = Guid.Parse("ddf1d19a-70e9-4f2b-873e-357146e7a96d");

    [Fact]
    public void SaveLoad_RoundTripsEmitterModules()
    {
        var textureAssetId = Guid.NewGuid();
        var asset = CreateAsset(textureAssetId);
        var node = new JObject();

        ParticleEffectAssetJsonWriter.Save(asset, node);

        var loaded = new ParticleEffectAsset();
        loaded.Load(node);

        Assert.Equal(asset.Id, loaded.Id);
        Assert.Equal("SparkBurst", loaded.Name);
        Assert.Equal(ParticleEffectAsset.CurrentVersion, loaded.Version);
        Assert.Single(loaded.Emitters);

        ParticleEmitterDefinition emitter = loaded.Emitters[0];
        Assert.Equal("Sparks", emitter.Name);
        Assert.False(emitter.Looping);
        Assert.Equal(2.5f, emitter.Duration);
        Assert.Equal(128, emitter.MaxParticles);
        Assert.Equal(12.0f, emitter.FindModule<RateModule>().Rate);
        Assert.Single(emitter.GetOrAddModule<BurstsModule>().Bursts);
        Assert.Equal(20, emitter.GetOrAddModule<BurstsModule>().Bursts[0].CountMin);
        Assert.Equal(30, emitter.GetOrAddModule<BurstsModule>().Bursts[0].CountMax);
        Assert.Equal(ParticleShapeType.Cone, emitter.GetOrAddModule<ShapeModule>().ShapeType);
        Assert.Equal(20.0f, emitter.GetOrAddModule<ShapeModule>().AngleDegrees);
        Assert.Equal(new Vector3(1.0f, 2.0f, 3.0f), emitter.GetOrAddModule<ShapeModule>().Size);
        Assert.Equal(new FloatRange(0.25f, 0.75f), emitter.FindModule<ParticleModule>().Lifetime);
        Assert.Equal(new Vector2(0.5f, 0.5f), emitter.FindModule<ParticleModule>().Size.Min);
        Assert.Equal(ParticleSimulationSpace.World, emitter.SimulationSpace);
        Assert.Equal(0.5f, emitter.GetOrAddModule<DragModule>().Drag);
        Assert.Equal(0.25f, emitter.GetOrAddModule<AlphaOverLifeModule>().Curve.Evaluate(0.75f));
        Assert.Equal(textureAssetId, emitter.FindModule<DrawModule>().TextureAssetId);
        Assert.Equal(4, emitter.GetOrAddModule<FlipbookModule>().Columns);
        Assert.Equal(2, emitter.GetOrAddModule<FlipbookModule>().Rows);
        Assert.Equal(7, emitter.GetOrAddModule<FlipbookModule>().FrameCount);
        Assert.True(emitter.GetOrAddModule<FlipbookModule>().RandomStartFrame);
        Assert.Equal(12.0f, emitter.GetOrAddModule<FlipbookModule>().FramesPerSecond);
        Assert.Equal(0.5f, emitter.GetOrAddModule<FlipbookModule>().FrameOverLifetime.Evaluate(0.5f));
        Assert.Equal(ParticleBlendMode.Additive, emitter.FindModule<DrawModule>().BlendMode);
        Assert.Equal(ParticleSortMode.Distance, emitter.FindModule<DrawModule>().SortMode);
        Assert.True(emitter.FindModule<DrawModule>().AlwaysVisible);
    }

    [Fact]
    public void Loader_SupportsParticleExtensionAndLoadsAsset()
    {
        string fileName = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + Constants.FileNameExtensions.Particle);
        try
        {
            var asset = CreateAsset(Guid.Empty);
            var node = new JObject();
            ParticleEffectAssetJsonWriter.Save(asset, node);
            File.WriteAllText(fileName, node.ToString(Formatting.Indented));

            var loader = new ParticleEffectAssetLoader();
            object? loaded = loader.LoadAsset(fileName, new AssetContentManager());

            Assert.True(loader.IsFileSupported(fileName));
            var loadedAsset = Assert.IsType<ParticleEffectAsset>(loaded);
            Assert.Equal("SparkBurst", loadedAsset.Name);
            Assert.Single(loadedAsset.Emitters);
        }
        finally
        {
            if (File.Exists(fileName))
            {
                File.Delete(fileName);
            }
        }
    }

    [Fact]
    public void Loader_WritesTheProblemsOfAnEffectOnce_WithItsFile()
    {
        string fileName = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + Constants.FileNameExtensions.Particle);
        try
        {
            var asset = CreateAsset(Guid.Empty);
            asset.Emitters[0].MaxParticles = 0;
            var node = new JObject();
            ParticleEffectAssetJsonWriter.Save(asset, node);
            File.WriteAllText(fileName, node.ToString(Formatting.Indented));
            using var warnings = WarningCapture.Start();

            Assert.NotNull(new ParticleEffectAssetLoader().LoadAsset(fileName, new AssetContentManager()));

            Assert.Single(warnings.Containing(fileName));
        }
        finally
        {
            File.Delete(fileName);
        }
    }

    [Fact]
    public void SampleProjectParticleAssets_LoadThroughAssetContentManager()
    {
        string repositoryRoot = FindRepositoryRoot();
        string sampleProjectPath = Path.Combine(repositoryRoot, "Projects", "SampleProject");
        string? oldProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            AssetCatalog.Load(Path.Combine(sampleProjectPath, "AssetInfos.json"));
            EngineEnvironment.ProjectPath = sampleProjectPath;

            var assetContentManager = new AssetContentManager();
            assetContentManager.RegisterAssetLoader(typeof(ParticleEffectAsset), new ParticleEffectAssetLoader());

            AssertSampleParticleAsset(assetContentManager, SampleProjectSmokePuffAssetId, "SmokePuff_Minimal", "Smoke Puff", 64);
            AssertSampleParticleAsset(assetContentManager, SampleProjectSparkBurstAssetId, "SparkBurst_Additive", "Spark Burst", 96);
            AssertSampleParticleAsset(assetContentManager, SampleProjectFireLoopAssetId, "FireLoop_Minimal", "Fire Loop", 128);
        }
        finally
        {
            EngineEnvironment.ProjectPath = oldProjectPath;
        }
    }

    private static void AssertSampleParticleAsset(AssetContentManager assetContentManager, Guid assetId, string expectedName, string expectedEmitterName, int expectedMaxParticles)
    {
        ParticleEffectAsset asset = assetContentManager.LoadCopy<ParticleEffectAsset>(assetId);

        Assert.Equal(expectedName, asset.Name);
        Assert.Single(asset.Emitters);
        Assert.Equal(expectedEmitterName, asset.Emitters[0].Name);
        Assert.Equal(expectedMaxParticles, asset.Emitters[0].MaxParticles);
    }

    [Fact]
    public void CanMigrate_RejectsFutureVersions()
    {
        Assert.True(ParticleEffectAssetJsonSerializer.CanMigrate(ParticleEffectAsset.CurrentVersion));
        Assert.False(ParticleEffectAssetJsonSerializer.CanMigrate(ParticleEffectAsset.CurrentVersion + 1));
        for (int version = 1; version <= 10; version++)
        {
            Assert.True(ParticleEffectAssetJsonSerializer.CanMigrate(version));
        }
        Assert.Contains("supported version 10", Assert.Throws<InvalidOperationException>(
            () => ParticleEffectAssetJsonSerializer.Load(new ParticleEffectAsset(), new JObject { ["version"] = 11 })).Message);
    }

    [Fact]
    public void BillboardPivotRoundTripsInV5AndClearingItRestoresTheMinimumVersion()
    {
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() } };
        asset.Emitters.Add(emitter);
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        emitter.Modules.Add(new GroundModule { RestSpeed = 0f });
        emitter.FindModule<DrawModule>().BillboardPivot = new Vector2(0.25f, -0.5f);

        JObject document = Save(asset);
        Assert.Equal(5, (int)document["version"]!);
        Assert.Equal(5, (int)document["schema_version"]!);
        var loaded = new ParticleEffectAsset();
        loaded.Load(document);
        Assert.Equal(emitter.FindModule<DrawModule>().BillboardPivot, loaded.Emitters[0].FindModule<DrawModule>().BillboardPivot);
        Assert.Equal(0f, loaded.Emitters[0].FindModule<GroundModule>().RestSpeed);

        loaded.Emitters[0].FindModule<DrawModule>().BillboardPivot = new Vector2(BitConverter.Int32BitsToSingle(int.MinValue), 0f);
        JObject cleared = Save(loaded);
        Assert.Equal(4, (int)cleared["version"]!);
        Assert.Null(cleared["emitters"]![0]!["renderer"]!["billboard_pivot"]);
    }

    [Theory]
    [InlineData(4, "{\"x\":0,\"y\":0}", "requires particle version 5")]
    [InlineData(5, "null", "finite numeric x and y")]
    [InlineData(5, "{\"x\":0}", "finite numeric x and y")]
    [InlineData(5, "{\"x\":\"0\",\"y\":0}", "finite numeric x and y")]
    [InlineData(5, "{\"x\":1e100,\"y\":0}", "finite numeric x and y")]
    public void BillboardPivotRejectsInvalidDataWithItsPath(int version, string pivot, string reason)
    {
        var document = JObject.Parse($"{{\"version\":{version},\"emitters\":[{{\"renderer\":{{\"billboard_pivot\":{pivot}}}}}]}}");
        var error = Assert.Throws<JsonSerializationException>(
            () => ParticleEffectAssetJsonSerializer.Load(new ParticleEffectAsset(), document));
        Assert.StartsWith("emitters[0].renderer.billboard_pivot:", error.Message);
        Assert.Contains(reason, error.Message);
    }

    [Fact]
    public void AnEntryThatIsNotAnObject_IsReportedBeforeItIsIgnored()
    {
        var document = JObject.Parse("""
            {"version":2,"emitters":[{
              "emission":{"bursts":[null,{"time":1}]},
              "simulation":{"size_over_lifetime":{"keys":[7]},"color_over_lifetime":{"color_keys":["red"],"alpha_keys":[true]}}}]}
            """);
        var logger = new CollectedWarnings();
        Logs.AddLogger(logger);
        var asset = new ParticleEffectAsset();
        try
        {
            ParticleEffectAssetJsonSerializer.Load(asset, document, allowIncompleteConfiguration: true);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Single(asset.Emitters[0].GetOrAddModule<BurstsModule>().Bursts);
        foreach (var entry in new[] { "bursts[0]", "keys[0]", "color_keys[0]", "alpha_keys[0]" })
        {
            Assert.Contains(logger.Warnings, warning => warning.Contains(entry));
        }
    }

    private sealed class CollectedWarnings : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    [Fact]
    public void MeshAndNonfinitePivotsAreRejectedByAuthoringValidation()
    {
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() } };
        asset.Emitters.Add(emitter);
        emitter.FindModule<DrawModule>().BillboardPivot = new Vector2(float.NaN, 0f);
        Assert.Contains(asset.Validate(), error => error.Contains("billboard_pivot") && error.Contains("finite"));

        emitter.FindModule<DrawModule>().RenderMode = ParticleRenderMode.Mesh;
        emitter.FindModule<DrawModule>().ModelAssetId = Guid.NewGuid();
        emitter.FindModule<DrawModule>().BillboardPivot = new Vector2(0.25f, 0f);
        Assert.Contains(asset.Validate(), error => error.Contains("Mesh") && error.Contains("billboard_pivot"));
        Assert.Contains("billboard_pivot", Assert.Throws<JsonSerializationException>(
            () => new ParticleEffectAsset().Load(Save(asset))).Message);
    }

    private static JObject Save(ParticleEffectAsset asset)
    {
        var document = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, document);
        return document;
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.25f)]
    public void GroundRestSpeed_UsesVersionFourOnlyForAnExplicitValue(float speed)
    {
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule(), new GroundModule { RestSpeed = speed } } };
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        asset.Emitters.Add(emitter);

        JObject document = Save(asset);
        Assert.Equal(4, (int)document["version"]!);
        Assert.Equal(4, (int)document["schema_version"]!);
        Assert.Equal(speed, (float)document["emitters"]![0]!["collision"]!["rest_speed"]!);
        var loaded = new ParticleEffectAsset();
        loaded.Load(document);
        Assert.Equal(speed, loaded.Emitters[0].FindModule<GroundModule>().RestSpeed);

        loaded.Emitters[0].FindModule<GroundModule>().RestSpeed = null;
        Assert.Equal(3, (int)Save(loaded)["version"]!);
        Assert.Null(Save(loaded)["emitters"]![0]!["collision"]!["rest_speed"]);
        loaded.Emitters[0].Modules.RemoveAll(module => module is GroundModule);
        Assert.Equal(3, (int)Save(loaded, preserveEditorIds: true)["version"]!);
        JObject legacy = Save(loaded);
        Assert.Equal(2, (int)legacy["version"]!);
        ParticleEffectAssetJsonSerializer.MigrateToCurrent(legacy);
        Assert.Equal(ParticleEffectAsset.CurrentVersion, (int)legacy["version"]!);
        Assert.Equal(ParticleEffectAsset.CurrentVersion, (int)legacy["schema_version"]!);
        loaded.Load(legacy);
        Assert.Equal(2, (int)Save(loaded)["version"]!);

        static JObject Save(ParticleEffectAsset value, bool preserveEditorIds = false)
        {
            var node = new JObject();
            ParticleEffectAssetJsonWriter.Save(value, node, preserveEditorIds);
            return node;
        }
    }

    [Theory]
    [InlineData(1, "0")]
    [InlineData(2, "0")]
    [InlineData(3, "0")]
    [InlineData(4, "-1")]
    [InlineData(4, "null")]
    [InlineData(4, "\"0\"")]
    [InlineData(4, "1e100")]
    public void GroundRestSpeed_ReportsInvalidFieldsEvenWhenLoadingAnEditorDraft(int version, string literal)
    {
        var node = JObject.Parse("""{"emitters":[{"collision":{"ground_height":0}}]}""");
        node["version"] = version;
        node["emitters"]![0]!["collision"]!["rest_speed"] = JToken.Parse(literal);
        var error = Assert.Throws<Newtonsoft.Json.JsonSerializationException>(
            () => ParticleEffectAssetJsonSerializer.Load(new ParticleEffectAsset(), node, allowIncompleteConfiguration: true));
        Assert.Contains("emitters[0].collision.rest_speed", error.Message);
    }

    [Theory]
    [InlineData("mesh_yaw_degrees")]
    [InlineData("x")]
    [InlineData("y")]
    [InlineData("z")]
    public void DiscreteOverridesRequireVersionThreeAndRemovalRestoresVersionTwo(string setting)
    {
        var asset = new ParticleEffectAsset { Version = 1 };
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() } };
        asset.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() } });
        asset.Emitters.Add(emitter);
        var grid = new DiscreteFloatRange(-0.75f, 0.25f, 7);
        SetGrid(emitter, grid);

        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node);
        Assert.Equal(3, (int)node["version"]!);
        Assert.Equal(3, (int)node["schema_version"]!);
        JToken initial = node["emitters"]![1]!["initial"]!;
        JToken written = setting == "mesh_yaw_degrees" ? initial[setting]! : initial["velocity_add_grid"]![setting]!;
        Assert.True(JToken.DeepEquals(JObject.Parse("""{ "origin": -0.75, "step": 0.25, "count": 7 }"""), written));

        var reloaded = new ParticleEffectAsset();
        reloaded.Load(node);
        var rewritten = new JObject();
        ParticleEffectAssetJsonWriter.Save(reloaded, rewritten);
        Assert.True(JToken.DeepEquals(node, rewritten));

        SetGrid(reloaded.Emitters[1], null);
        ParticleEffectAssetJsonWriter.Save(reloaded, rewritten);
        Assert.Equal(2, (int)rewritten["version"]!);
        Assert.Equal(2, (int)rewritten["schema_version"]!);
        JToken cleared = rewritten["emitters"]![1]!["initial"]!;
        Assert.Null(cleared["mesh_yaw_degrees"]);
        Assert.Null(cleared["velocity_add_grid"]);

        void SetGrid(ParticleEmitterDefinition target, DiscreteFloatRange value)
        {
            switch (setting)
            {
                case "mesh_yaw_degrees": target.GetOrAddModule<MeshRotationModule>().YawDegrees = value; break;
                case "x": target.GetOrAddModule<AddVelocityModule>().XGrid = value; break;
                case "y": target.GetOrAddModule<AddVelocityModule>().YGrid = value; break;
                default: target.GetOrAddModule<AddVelocityModule>().ZGrid = value; break;
            }
        }
    }

    [Theory]
    [InlineData(3, """{ "mesh_yaw_degrees": { "origin": 0, "step": 1, "count": 1.5 } }""", "mesh_yaw_degrees.count")]
    [InlineData(3, """{ "mesh_yaw_degrees": { "step": 1, "count": 2 } }""", "mesh_yaw_degrees.origin")]
    [InlineData(3, """{ "mesh_yaw_degrees": { "origin": 0, "step": "1", "count": 2 } }""", "mesh_yaw_degrees.step")]
    [InlineData(3, """{ "velocity_add_grid": { "y": { "origin": 1, "step": 0, "count": 1 } } }""", "velocity_add_grid.y")]
    [InlineData(3, """{ "velocity_add_grid": { "x": { "origin": 1, "step": 1, "count": 2147483648 } } }""", "velocity_add_grid.x.count")]
    [InlineData(3, """{ "velocity_add_grid": {} }""", "velocity_add_grid")]
    [InlineData(2, """{ "mesh_yaw_degrees": { "origin": 0, "step": 1, "count": 2 } }""", "mesh_yaw_degrees")]
    public void InvalidGridReportsTheEmitterAndField(int version, string initial, string path)
    {
        var node = new JObject { ["version"] = version, ["emitters"] = new JArray(new JObject { ["initial"] = JObject.Parse(initial) }) };
        var error = Assert.Throws<JsonSerializationException>(() => ParticleEffectAssetJsonSerializer.Load(new ParticleEffectAsset(), node));
        Assert.Contains($"emitters[0].initial.{path}", error.Message);
    }

    private static ParticleEffectAsset CreateAsset(Guid textureAssetId)
    {
        var asset = new ParticleEffectAsset
        {
            Name = "SparkBurst",
        };

        var emitter = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            Name = "Sparks",
            Duration = 2.5f,
            Looping = false,
            StartDelay = 0.1f,
            MaxParticles = 128,
        };

        emitter.GetOrAddModule<RateModule>().Rate = 12.0f;
        emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst
        {
            Time = 0.2f,
            CountMin = 20,
            CountMax = 30,
        });
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Cone;
        emitter.GetOrAddModule<ShapeModule>().Size = new Vector3(1.0f, 2.0f, 3.0f);
        emitter.GetOrAddModule<ShapeModule>().Radius = 0.75f;
        emitter.GetOrAddModule<ShapeModule>().AngleDegrees = 20.0f;
        emitter.FindModule<ParticleModule>().Lifetime = new FloatRange(0.25f, 0.75f);
        emitter.FindModule<ParticleModule>().Size = new Vector2Range(new Vector2(0.5f, 0.5f), new Vector2(2.0f, 2.0f));
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        emitter.GetOrAddModule<DragModule>().Drag = 0.5f;
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.FadeOut();
        emitter.FindModule<DrawModule>().TextureAssetId = textureAssetId;
        emitter.GetOrAddModule<FlipbookModule>().Columns = 4;
        emitter.GetOrAddModule<FlipbookModule>().Rows = 2;
        emitter.GetOrAddModule<FlipbookModule>().FrameCount = 7;
        emitter.GetOrAddModule<FlipbookModule>().RandomStartFrame = true;
        emitter.GetOrAddModule<FlipbookModule>().FramesPerSecond = 12.0f;
        emitter.GetOrAddModule<FlipbookModule>().FrameOverLifetime = FloatCurve.FadeIn();
        emitter.FindModule<DrawModule>().BlendMode = ParticleBlendMode.Additive;
        emitter.FindModule<DrawModule>().SortMode = ParticleSortMode.Distance;
        emitter.FindModule<DrawModule>().AlwaysVisible = true;

        asset.Emitters.Add(emitter);
        return asset;
    }

    [Theory]
    [InlineData("null")]
    [InlineData("42")]
    [InlineData("\"Sparks\"")]
    [InlineData("[]")]
    public void Load_RefusesAnEmitterThatIsNotAnObject_AndNamesItsRank(string entry)
    {
        var node = JObject.Parse($$"""{ "version": 2, "emitters": [ { "name": "Kept" }, {{entry}} ] }""");

        var exception = Assert.Throws<JsonSerializationException>(() => ParticleEffectAssetJsonSerializer.Load(new ParticleEffectAsset(), node));

        Assert.Contains("emitters[1]", exception.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Load_DoesNotCallAVersionBelowOneNewer(int version)
    {
        var node = JObject.Parse($$"""{ "version": {{version}}, "emitters": [] }""");

        var exception = Assert.Throws<InvalidOperationException>(() => ParticleEffectAssetJsonSerializer.Load(new ParticleEffectAsset(), node));

        Assert.DoesNotContain("newer", exception.Message);
        Assert.Contains($"version {version}", exception.Message);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate CasaEngineMonogame repository root.");
    }
}