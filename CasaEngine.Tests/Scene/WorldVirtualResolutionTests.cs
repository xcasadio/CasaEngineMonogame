using CasaEngine.EditorServices;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Scene.World;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The optional <c>virtual_resolution</c> object of a <c>.world</c> (ADR-0087): written only when the world declares it,
/// read back with the same values, absent after a reload of a document without it, refused at load when invalid with
/// the world and the key named, and kept by the play-mode snapshot.
/// </summary>
public class WorldVirtualResolutionTests
{
    private static JObject SavedWorld(World world)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveWorld(world, node);
        return node;
    }

    [Theory]
    [InlineData(VirtualResolutionMode.IntegerFit)]
    [InlineData(VirtualResolutionMode.BufferedIntegerFit)]
    [InlineData(VirtualResolutionMode.BufferedFit)]
    [InlineData(VirtualResolutionMode.NativeFit)]
    [InlineData(VirtualResolutionMode.LayeredIntegerFit)]
    public void SaveThenLoad_RoundTripsTheBlock(VirtualResolutionMode mode)
    {
        var world = new World
        {
            Name = "W",
            VirtualResolution = new VirtualResolutionSettings { Width = 640, Height = 480, Mode = mode },
        };

        var node = SavedWorld(world);

        Assert.Equal(640, (int?)node["virtual_resolution"]?["width"]);
        Assert.Equal(480, (int?)node["virtual_resolution"]?["height"]);
        Assert.Equal(mode.ToString(), (string?)node["virtual_resolution"]?["mode"]);

        var loaded = new World();
        loaded.Load(node);

        Assert.NotNull(loaded.VirtualResolution);
        Assert.Equal(640, loaded.VirtualResolution.Width);
        Assert.Equal(480, loaded.VirtualResolution.Height);
        Assert.Equal(mode, loaded.VirtualResolution.Mode);
        Assert.False(loaded.VirtualResolution.ScaleUI);
    }

    [Fact]
    public void AWorldWithoutTheBlock_WritesNoKey_AndLoadsNull()
    {
        var node = SavedWorld(new World { Name = "W" });

        Assert.False(node.ContainsKey("virtual_resolution"));

        var loaded = new World();
        loaded.Load(node);
        Assert.Null(loaded.VirtualResolution);
    }

    [Fact]
    public void ABlockWithoutTheMode_LoadsIntegerFit()
    {
        var node = SavedWorld(new World { Name = "W" });
        node["virtual_resolution"] = new JObject { ["width"] = 320, ["height"] = 240 };

        var loaded = new World();
        loaded.Load(node);

        Assert.Equal(VirtualResolutionMode.IntegerFit, loaded.VirtualResolution.Mode);
    }

    [Fact]
    public void AReload_WithoutTheBlock_DropsThePreviousOne()
    {
        var withBlock = SavedWorld(new World
        {
            Name = "W",
            VirtualResolution = new VirtualResolutionSettings { Width = 320, Height = 240 },
        });
        var without = SavedWorld(new World { Name = "W" });

        var world = new World();
        world.Load(withBlock);
        Assert.NotNull(world.VirtualResolution);

        world.Load(without);
        Assert.Null(world.VirtualResolution);
    }

    [Theory]
    [InlineData("320", "width")]
    [InlineData("{ \"height\": 240 }", "width")]
    [InlineData("{ \"width\": 320 }", "height")]
    [InlineData("{ \"width\": 0, \"height\": 240 }", "width")]
    [InlineData("{ \"width\": 320, \"height\": -1 }", "height")]
    [InlineData("{ \"width\": \"320\", \"height\": 240 }", "width")]
    [InlineData("{ \"width\": 320.5, \"height\": 240 }", "width")]
    [InlineData("{ \"width\": 320, \"height\": 240, \"mode\": \"Stretch\" }", "mode")]
    [InlineData("{ \"width\": 320, \"height\": 240, \"mode\": 1 }", "mode")]
    public void AnInvalidBlock_FailsNamingTheWorldAndTheKey(string json, string key)
    {
        var node = SavedWorld(new World { Name = "Broken" });
        node["virtual_resolution"] = JToken.Parse(json);

        var error = Assert.Throws<InvalidDataException>(() => new World().Load(node));

        Assert.Contains("Broken", error.Message);
        Assert.Contains("virtual_resolution", error.Message);
        if (json.TrimStart().StartsWith('{'))
        {
            Assert.Contains(key, error.Message);
        }
    }

    // ADR-0333 D9: a layered world draws with the legacy colour pipeline only.
    [Theory]
    [InlineData("{ \"mode\": \"LinearHdr\" }", "color_pipeline.mode")]
    [InlineData("{ \"ssao_enabled\": true }", "color_pipeline.ssao_enabled")]
    [InlineData("{ \"anti_aliasing\": \"Fxaa\" }", "color_pipeline.anti_aliasing")]
    public void ALayeredWorld_WithAnHdrEnvironment_FailsNamingTheWorldAndTheKey(string colorPipeline, string key)
    {
        var node = SavedWorld(new World { Name = "Layered" });
        node["environment"] = new JObject { ["color_pipeline"] = JObject.Parse(colorPipeline) };
        node["virtual_resolution"] = new JObject { ["width"] = 320, ["height"] = 224, ["mode"] = "LayeredIntegerFit" };

        var error = Assert.Throws<InvalidDataException>(() => new World().Load(node));

        Assert.Contains("Layered", error.Message);
        Assert.Contains(key, error.Message);
        Assert.Contains("LayeredIntegerFit", error.Message);
    }

    [Fact]
    public void ALayeredWorld_WithTheLegacyPipeline_Loads_AndAnotherModeKeepsItsHdrEnvironment()
    {
        var layered = SavedWorld(new World { Name = "W" });
        layered["environment"] = new JObject { ["color_pipeline"] = new JObject { ["mode"] = "Legacy" } };
        layered["virtual_resolution"] = new JObject { ["width"] = 320, ["height"] = 224, ["mode"] = "LayeredIntegerFit" };
        var world = new World();
        world.Load(layered);
        Assert.Equal(VirtualResolutionMode.LayeredIntegerFit, world.VirtualResolution.Mode);

        var native = SavedWorld(new World { Name = "W" });
        native["environment"] = new JObject { ["color_pipeline"] = new JObject { ["mode"] = "LinearHdr" } };
        native["virtual_resolution"] = new JObject { ["width"] = 320, ["height"] = 224, ["mode"] = "NativeFit" };
        world.Load(native);
        Assert.Equal(VirtualResolutionMode.NativeFit, world.VirtualResolution.Mode);
    }

    // ADR-0333 D6: the editor writes the block of a layered world back exactly as it read it, and the play-mode snapshot keeps it.
    [Fact]
    public void TheEditor_WritesALayeredBlockBackAsItWasRead_AndThePlayModeKeepsIt()
    {
        var block = new JObject { ["width"] = 320, ["height"] = 224, ["mode"] = "LayeredIntegerFit" };
        var node = SavedWorld(new World { Name = "W" });
        node["virtual_resolution"] = block.DeepClone();

        var loaded = new World { FileName = "W.world" };
        loaded.Load(node);
        var saved = SavedWorld(loaded);

        Assert.True(JToken.DeepEquals(block, saved["virtual_resolution"]), saved["virtual_resolution"]?.ToString());

        var playWorld = EditorWorldPlaySnapshot.CreatePlayWorld(loaded);
        Assert.Equal(VirtualResolutionMode.LayeredIntegerFit, playWorld.VirtualResolution.Mode);
        Assert.Equal(320, playWorld.VirtualResolution.Width);
        Assert.Equal(224, playWorld.VirtualResolution.Height);
    }

    [Fact]
    public void ThePlayModeSnapshot_KeepsTheBlock()
    {
        var editWorld = new World
        {
            Name = "W",
            FileName = "W.world",
            VirtualResolution = new VirtualResolutionSettings { Width = 640, Height = 480, Mode = VirtualResolutionMode.BufferedFit },
        };

        var playWorld = EditorWorldPlaySnapshot.CreatePlayWorld(editWorld);

        Assert.NotNull(playWorld.VirtualResolution);
        Assert.Equal(640, playWorld.VirtualResolution.Width);
        Assert.Equal(480, playWorld.VirtualResolution.Height);
        Assert.Equal(VirtualResolutionMode.BufferedFit, playWorld.VirtualResolution.Mode);
    }

    [Fact]
    public void TheWindowMode_LoadsNoResolution_AndMarksTheWorld()
    {
        var node = SavedWorld(new World { Name = "W" });
        node["virtual_resolution"] = new JObject { ["mode"] = "Window" };

        var loaded = new World();
        loaded.Load(node);

        Assert.Null(loaded.VirtualResolution);
        Assert.True(loaded.UsesWindowResolution);
    }

    [Fact]
    public void AReload_WithoutTheWindowMode_DropsIt()
    {
        var node = SavedWorld(new World { Name = "W" });
        node["virtual_resolution"] = new JObject { ["mode"] = "Window" };
        var world = new World();
        world.Load(node);

        world.Load(SavedWorld(new World { Name = "W" }));

        Assert.False(world.UsesWindowResolution);
    }

    [Theory]
    [InlineData("{ \"mode\": \"Window\", \"width\": 320 }")]
    [InlineData("{ \"mode\": \"Window\", \"height\": 240 }")]
    [InlineData("{ \"mode\": \"Window\", \"width\": 320, \"height\": 240 }")]
    public void TheWindowMode_WithASize_FailsNamingTheWorldAndTheKey(string json)
    {
        var node = SavedWorld(new World { Name = "Broken" });
        node["virtual_resolution"] = JToken.Parse(json);

        var error = Assert.Throws<InvalidDataException>(() => new World().Load(node));

        Assert.Contains("Broken", error.Message);
        Assert.Contains("virtual_resolution", error.Message);
        Assert.Contains("Window", error.Message);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsTheWindowMode()
    {
        var node = SavedWorld(new World { Name = "W", UsesWindowResolution = true });

        var block = Assert.IsType<JObject>(node["virtual_resolution"]);
        Assert.Equal("Window", (string?)block["mode"]);
        Assert.False(block.ContainsKey("width"));
        Assert.False(block.ContainsKey("height"));

        var loaded = new World();
        loaded.Load(node);
        Assert.True(loaded.UsesWindowResolution);
        Assert.Null(loaded.VirtualResolution);
    }

    [Fact]
    public void TheWindowMode_WithoutScaleUI_KeepsItOff_AndDoesNotWriteIt()
    {
        var node = SavedWorld(new World { Name = "W", UsesWindowResolution = true });
        var world = new World();
        world.Load(node);

        Assert.False(world.ScalesUIInWindow);
        Assert.Equal("""{"mode":"Window"}""", node["virtual_resolution"]!.ToString(Newtonsoft.Json.Formatting.None));
    }

    [Fact]
    public void SaveThenLoad_RoundTripsScaleUI_AndAReloadDropsIt()
    {
        var node = SavedWorld(new World { Name = "W", UsesWindowResolution = true, ScalesUIInWindow = true });
        Assert.Equal("""{"mode":"Window","scale_ui":true}""", node["virtual_resolution"]!.ToString(Newtonsoft.Json.Formatting.None));

        var world = new World();
        world.Load(node);
        Assert.True(world.UsesWindowResolution);
        Assert.True(world.ScalesUIInWindow);
        Assert.Null(world.VirtualResolution);

        world.Load(SavedWorld(new World { Name = "W", UsesWindowResolution = true }));
        Assert.False(world.ScalesUIInWindow);
    }

    [Theory]
    [InlineData("{ \"width\": 320, \"height\": 240, \"scale_ui\": true }")]
    [InlineData("{ \"width\": 320, \"height\": 240, \"mode\": \"NativeFit\", \"scale_ui\": false }")]
    [InlineData("{ \"mode\": \"Window\", \"scale_ui\": \"yes\" }")]
    [InlineData("{ \"mode\": \"Window\", \"scale_ui\": 1 }")]
    public void ScaleUI_InAnotherModeOrNotABoolean_FailsNamingTheWorldAndTheKey(string json)
    {
        var node = SavedWorld(new World { Name = "Broken" });
        node["virtual_resolution"] = JToken.Parse(json);

        var error = Assert.Throws<InvalidDataException>(() => new World().Load(node));

        Assert.Contains("Broken", error.Message);
        Assert.Contains("virtual_resolution.scale_ui", error.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScaleUI_InAProjectWithoutADesignResolution_FailsNamingTheWorldAndTheKey(bool hasUnscaledResolution)
    {
        var world = new World { Name = "Broken", UsesWindowResolution = true, ScalesUIInWindow = true };
        var project = hasUnscaledResolution ? new VirtualResolutionSettings { Width = 320, Height = 240 } : null;

        var error = Assert.Throws<InvalidDataException>(() => WorldVirtualResolutionReader.ThrowIfNoDesignResolution(world, project));

        Assert.Contains("Broken", error.Message);
        Assert.Contains("virtual_resolution.scale_ui", error.Message);
    }

    [Fact]
    public void TheDesignResolutionIsRequired_OnlyByAWorldThatScalesItsUI()
    {
        var scaled = new VirtualResolutionSettings { Width = 320, Height = 240, ScaleUI = true };

        WorldVirtualResolutionReader.ThrowIfNoDesignResolution(new World { UsesWindowResolution = true, ScalesUIInWindow = true }, scaled);
        WorldVirtualResolutionReader.ThrowIfNoDesignResolution(new World { UsesWindowResolution = true }, null);
        WorldVirtualResolutionReader.ThrowIfNoDesignResolution(new World(), null);
        WorldVirtualResolutionReader.ThrowIfNoDesignResolution(null, null);
    }

    [Fact]
    public void ThePlayModeSnapshot_KeepsTheWindowMode()
    {
        var editWorld = new World { Name = "W", FileName = "W.world", UsesWindowResolution = true, ScalesUIInWindow = true };

        var playWorld = EditorWorldPlaySnapshot.CreatePlayWorld(editWorld);

        Assert.True(playWorld.UsesWindowResolution);
        Assert.True(playWorld.ScalesUIInWindow);
        Assert.Null(playWorld.VirtualResolution);
    }
}
