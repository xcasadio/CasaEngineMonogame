using System.Text.Json;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Remote;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Xunit;
using CasaEngine.Remote;

namespace CasaEngine.Tests.Editor.Remote;

/// <summary>ADR-0093, task T2.3: particle creation, the particle and module commands and the particle drop.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorRemoteParticleCommandsTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-remote-particle-" + Guid.NewGuid().ToString("N"));
    private readonly RemoteTestHost _host;
    private readonly EditorRemoteControl _control;
    private readonly List<Guid> _catalogEntries = new();

    public EditorRemoteParticleCommandsTests()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "project", "Particles"));
        _host = new RemoteTestHost { ProjectDirectory = Path.Combine(_directory, "project") };
        _control = new EditorRemoteControl(_host, Path.Combine(_directory, "discovery"));
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(EditorRemoteEditCommands.WorldContext);
    }

    public void Dispose()
    {
        _control.Dispose();
        EditorHistoryService.Current.Remove(EditorRemoteEditCommands.WorldContext);
        foreach (Guid id in _catalogEntries)
        {
            AssetCatalog.RemoveInternal(id, out _);
        }

        Directory.Delete(_directory, recursive: true);
    }

    private Guid Catalog(string fileName, string name = null)
    {
        Guid id = Guid.NewGuid();
        AssetCatalog.AddInternal(id, name ?? "remote-particle-test-" + id.ToString("N"), fileName);
        _catalogEntries.Add(id);
        string path = Path.Combine(_host.ProjectDirectory!, fileName.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{}");
        return id;
    }

    private RemoteResponse Call(string method, object parameters = null)
    {
        var call = new RemoteCall(new RemoteRequest
        {
            Id = 1,
            Method = method,
            Params = parameters == null ? null : RemoteMessageCodec.ToElement(parameters),
        });
        _control.Dispatcher.Enqueue(call);
        _control.Pump();
        Assert.True(call.IsCompleted);
        return call.Completion.Result;
    }

    private static JsonElement Ok(RemoteResponse response)
    {
        Assert.True(response.Error == null, response.Error?.ToString());
        return response.Result!.Value;
    }

    [Fact]
    public void Create_AFileThatCannotBeWritten_IsARefusal_NotABadArgument()
    {
        _host.ParticleWriteError = "'Particles/X.particle' could not be written: access denied";

        RemoteError error = Call("particle.create", new { name = "X" + Guid.NewGuid().ToString("N")[..8], folder = "Particles" }).Error!;

        Assert.Equal(RemoteErrorReasons.Failed, error.Data!.Reason);
        Assert.NotEqual(RemoteErrorCodes.InvalidParams, error.Code);
        Assert.Contains("access denied", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_GoesThroughTheChecksOfP4()
    {
        string name = "RemoteSpark" + Guid.NewGuid().ToString("N")[..8];

        Ok(Call("particle.create", new { name, folder = "Particles", preset = "spark" }));

        Assert.Equal(("Particles" + Path.DirectorySeparatorChar + name + ".particle", "spark"), Assert.Single(_host.CreatedParticles));
        Assert.Equal(RemoteErrorCodes.InvalidParams, Call("particle.create", new { name = "X", folder = "../out" }).Error!.Code);
    }

    /// <summary>
    /// Plan P7, security review S4-1: a folder with an empty segment, or a segment ending with a dot or a space, is refused
    /// before any file-system access and before the host, even when Windows would resolve it to a real folder.
    /// </summary>
    [Theory]
    [InlineData("Particles/../Particles")]
    [InlineData("Particles/./Sub")]
    [InlineData("Particles//Sub")]
    [InlineData("Particles.")]
    [InlineData("Particles ")]
    [InlineData("Particles/...")]
    [InlineData("Particles/ /Sub")]
    public void Create_RefusesAFolderWithAnEmptySegmentOrASegmentEndingWithADotOrASpace(string folder)
    {
        Directory.CreateDirectory(Path.Combine(_host.ProjectDirectory!, "Particles", "Sub"));
        string name = "RemoteSpark" + Guid.NewGuid().ToString("N")[..8];

        RemoteResponse response = Call("particle.create", new { name, folder, preset = "spark" });

        Assert.Equal(RemoteErrorCodes.InvalidParams, response.Error!.Code);
        Assert.Contains("is not a valid folder", response.Error.Message);
        Assert.Empty(_host.CreatedParticles);
        Assert.Equal(0, _host.CatalogSaves);
        Assert.Empty(Directory.GetFiles(_host.ProjectDirectory!, "*", SearchOption.AllDirectories));
        Assert.DoesNotContain(AssetCatalog.AssetInfos, info => string.Equals(info.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Plan P7: the root ('', '.', '/', '//'), a plain folder and a folder with a dot inside its name are accepted as before.</summary>
    [Theory]
    [InlineData("", "")]
    [InlineData(".", "")]
    [InlineData("/", "")]
    [InlineData("//", "")]
    [InlineData("Particles", "Particles/")]
    [InlineData("Particles/v1.2", "Particles/v1.2/")]
    [InlineData("Particles/.hidden", "Particles/.hidden/")]
    public void Create_AcceptsTheRootAPlainFolderAndAFolderWithADotInside(string folder, string expectedPrefix)
    {
        Directory.CreateDirectory(Path.Combine(_host.ProjectDirectory!, "Particles", "v1.2"));
        Directory.CreateDirectory(Path.Combine(_host.ProjectDirectory!, "Particles", ".hidden"));
        string name = "RemoteSpark" + Guid.NewGuid().ToString("N")[..8];

        JsonElement result = Ok(Call("particle.create", new { name, folder, preset = "spark" }));

        string expectedFile = expectedPrefix + name + ".particle";
        Assert.Equal(expectedFile, result.GetProperty("file").GetString());
        Assert.Equal((expectedFile.Replace('/', Path.DirectorySeparatorChar), "spark"), Assert.Single(_host.CreatedParticles));
    }

    [Fact]
    public void SetProperty_PassesTheAddressAndTheValueAsText()
    {
        Guid id = Catalog("Particles/Fire.particle");

        Ok(Call("particle.set_property", new { asset = id.ToString(), property = "emitter0.modules[3].rate", value = 500 }));
        Ok(Call("particle.set_property", new { asset = id.ToString(), property = "emitter0.modules[0].lifetime", value = new { min = 1, max = 2 } }));
        Ok(Call("particle.set_property", new { asset = id.ToString(), property = "emitter0.name", value = "Flames" }));

        Assert.Equal(
            [(id, "emitter0.modules[3].rate", "500"), (id, "emitter0.modules[0].lifetime", "{\"min\":1,\"max\":2}"), (id, "emitter0.name", "Flames")],
            _host.ParticleSets);
    }

    [Fact]
    public void SetProperty_AnswersTheWarningOfThePanel()
    {
        Guid id = Catalog("Particles/Fire.particle");

        JsonElement answer = Ok(Call("particle.set_property", new { asset = id.ToString(), property = "emitter0.modules[3].enabled", value = false }));

        Assert.Equal("something stops", answer.GetProperty("warning").GetString());
    }

    [Fact]
    public void ModuleCommands_ReachThePanel_AndAnswerTheAddress()
    {
        Guid id = Catalog("Particles/Fire.particle");

        JsonElement added = Ok(Call("particle.add_module", new { asset = id.ToString(), emitter = 0, type = "vortex" }));
        JsonElement removed = Ok(Call("particle.remove_module", new { asset = id.ToString(), emitter = 0, module = 3 }));
        JsonElement moved = Ok(Call("particle.move_module", new { asset = id.ToString(), emitter = 1, module = 3, direction = "up" }));

        Assert.Equal("emitter0.modules[4]", added.GetProperty("address").GetString());
        Assert.Equal("something stops", removed.GetProperty("warning").GetString());
        Assert.Equal("emitter1.modules[2]", moved.GetProperty("address").GetString());
        Assert.Equal(["add 0 vortex", "remove 0 3", "move 1 3 -1"], _host.ParticleModuleCalls);
    }

    [Fact]
    public void The_Parameter_Commands_Reach_The_Panel_And_Refuse_With_Its_Message()
    {
        Guid id = Catalog("Particles/Parameters.particle");

        Ok(Call("particle.add_parameter", new { asset = id.ToString(), name = "density", type = "number" }));
        Ok(Call("particle.remove_parameter", new { asset = id.ToString(), name = "density" }));

        Assert.Equal(["add parameter density number", "remove parameter density"], _host.ParticleModuleCalls);
        _host.ParticleRefusal = "'density' is read by a setting";
        RemoteError error = Call("particle.remove_parameter", new { asset = id.ToString(), name = "density" }).Error!;
        Assert.Equal(RemoteErrorCodes.InvalidParams, error.Code);
        Assert.Contains("read by a setting", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SetProperty_WithAnExplicitNull_UnbindsASetting()
    {
        Guid id = Catalog("Particles/Unbind.particle");

        // Written as text: the test codec drops a null member of an object.
        Ok(Call("particle.set_property", JsonDocument.Parse(
            $"{{\"asset\":\"{id}\",\"property\":\"emitter0.modules[1].bindings.rate\",\"value\":null}}").RootElement));

        Assert.Equal("null", Assert.Single(_host.ParticleSets).Item3);

        foreach (string limit in new[] { "min", "max" })
        {
            Ok(Call("particle.set_property", JsonDocument.Parse(
                $"{{\"asset\":\"{id}\",\"property\":\"parameters[0].{limit}\",\"value\":null}}").RootElement));
            Assert.Equal("null", _host.ParticleSets[^1].Item3);
        }
    }

    [Fact]
    public void ModuleCommands_RefuseABadArgumentOrARefusedChange()
    {
        Guid id = Catalog("Particles/Fire.particle");
        string asset = id.ToString();

        Assert.Equal(RemoteErrorCodes.InvalidParams, Call("particle.remove_module", new { asset, emitter = 0, module = -1 }).Error!.Code);
        Assert.Equal(RemoteErrorCodes.InvalidParams, Call("particle.move_module", new { asset, emitter = 0, module = 1, direction = "left" }).Error!.Code);
        Assert.Empty(_host.ParticleModuleCalls);

        _host.ParticleRefusal = "emitter0.modules[12].rate: emitter 0 has no module 12.";
        RemoteResponse response = Call("particle.set_property", new { asset, property = "emitter0.modules[12].rate", value = 1 });
        Assert.Equal(RemoteErrorCodes.InvalidParams, response.Error!.Code);
        Assert.Contains("emitter0.modules[12].rate", response.Error.Message);
    }

    [Fact]
    public void Get_DescribesTheStacks()
    {
        Guid id = Catalog("Particles/Fire.particle");
        var effect = new ParticleEffectAsset { Name = "Fire" };
        effect.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule { Rate = 12f } }, Name = "Flames", MaxParticles = 64 });
        _host.ParticleAsset = effect;

        JsonElement result = Ok(Call("particle.get", new { asset = id.ToString() }));

        JsonElement emitter = Assert.Single(result.GetProperty("emitters").EnumerateArray());
        Assert.Equal(64, emitter.GetProperty("max_particles").GetInt32());
        Assert.Equal("Local", emitter.GetProperty("simulation_space").GetString());
        JsonElement rate = emitter.GetProperty("modules").EnumerateArray().Single(module => module.GetProperty("type").GetString() == "rate");
        Assert.Equal("emitter0.modules[3]", rate.GetProperty("address").GetString());
        Assert.True(rate.GetProperty("enabled").GetBoolean());
        Assert.False(rate.GetProperty("fixed").GetBoolean());
        Assert.Equal(12f, rate.GetProperty("settings").GetProperty("rate").GetSingle());
        Assert.Contains(rate.GetProperty("keys").EnumerateArray(), key => key.GetString() == "rate");
    }

    [Fact]
    public void SetEntityParameter_KeepsTheValue_RemovesItWithNull_AndRefusesAWrongValue()
    {
        var effect = new ParticleEffectAsset { Name = "fire" };
        effect.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() } });
        effect.Parameters.Add(new ParticleParameter { Name = "density" });
        var component = new ParticleSystemComponent();
        var entity = new Entity { Name = "Torch", RootComponent = component };
        component.SetParticleEffectAsset(effect, 1u);
        var world = new World { Name = "Level" };
        CasaEngine.EditorServices.EditorWorldEditingService.AttachEntity(world, entity, null);
        _host.CurrentWorld = world;
        string id = entity.Id.ToString();

        Ok(Call("particle.set_entity_parameter", new { entity_id = id, parameter = "density", value = 2.5 }));
        Assert.Equal(2.5f, component.ParameterOverrides["density"].Number);

        Assert.Equal(RemoteErrorCodes.InvalidParams, Call("particle.set_entity_parameter", new { entity_id = id, parameter = "density", value = "two" }).Error!.Code);
        Assert.Equal(RemoteErrorCodes.InvalidParams, Call("particle.set_entity_parameter", new { entity_id = id, parameter = "missing", value = 1 }).Error!.Code);
        Assert.Equal(2.5f, component.ParameterOverrides["density"].Number);

        // Written as text: the test codec drops a null member.
        Ok(Call("particle.set_entity_parameter", JsonDocument.Parse($"{{\"entity_id\":\"{id}\",\"parameter\":\"density\",\"value\":null}}").RootElement));
        Assert.Empty(component.ParameterOverrides);
        Assert.True(Ok(Call("history.undo")).GetProperty("done").GetBoolean());
        Assert.Equal(2.5f, component.ParameterOverrides["density"].Number);

        // A value the entity keeps for a name the effect no longer declares can only be removed.
        component.ParameterOverrides["gone"] = ParticleParameterValue.From(3f);
        Assert.Equal(RemoteErrorCodes.InvalidParams, Call("particle.set_entity_parameter", new { entity_id = id, parameter = "gone", value = 1 }).Error!.Code);
        Ok(Call("particle.set_entity_parameter", JsonDocument.Parse($"{{\"entity_id\":\"{id}\",\"parameter\":\"gone\",\"value\":null}}").RootElement));
        Assert.False(component.ParameterOverrides.ContainsKey("gone"));
        Assert.True(Ok(Call("history.undo")).GetProperty("done").GetBoolean());
        Assert.Equal(3f, component.ParameterOverrides["gone"].Number);
    }

    [Fact]
    public void Drop_AddsAParticleSystem_AndIsUndoable()
    {
        Guid id = Catalog("Particles/Fire.particle");
        var world = new World { Name = "Level" };
        var entity = new Entity { Name = "Torch" };
        CasaEngine.EditorServices.EditorWorldEditingService.AttachEntity(world, entity, null);
        _host.CurrentWorld = world;

        Ok(Call("particle.drop", new { entity_id = entity.Id.ToString(), asset = id.ToString() }));

        var component = entity.GetComponent<ParticleSystemComponent>();
        Assert.NotNull(component);
        Assert.Equal(id, component!.ParticleEffectAssetId);
        Assert.True(Ok(Call("history.undo")).GetProperty("done").GetBoolean());
        Assert.Null(entity.GetComponent<ParticleSystemComponent>());

        Guid material = Catalog("Materials/Stone.material");
        Assert.Equal(RemoteErrorCodes.InvalidParams, Call("particle.drop", new { entity_id = entity.Id.ToString(), asset = material.ToString() }).Error!.Code);
    }
}
