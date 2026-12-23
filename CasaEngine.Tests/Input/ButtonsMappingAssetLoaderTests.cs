using CasaEngine.EditorServices;
using CasaEngine.Engine.Input;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Input;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Input;

[Collection(ProjectEnvironmentCollection.Name)]
public class ButtonsMappingAssetLoaderTests
{
    [Fact]
    public void AssetLoaderRegistry_RegistersButtonsMappingLoader()
    {
        var assetContentManager = new AssetContentManager();

        // Would throw InvalidOperationException("IAssetLoader not found for the type ...")
        // before ButtonsMapping was registered in AssetLoaderRegistry.
        var exception = Record.Exception(() => AssetLoaderRegistry.RegisterLoaders(assetContentManager));

        Assert.Null(exception);
    }

    [Fact]
    public void AssetLoader_LoadsRealRPGDemoButtonsMappingFile()
    {
        var repoRoot = FindRepoRoot();
        var filePath = Path.Combine(repoRoot, "Projects", "RPGDemo", "buttonsMapping.buttonsMapping");

        var jsonDocument = JObject.Parse(File.ReadAllText(filePath));
        var buttonsMapping = new ButtonsMapping();
        buttonsMapping.Load(jsonDocument);

        Assert.Equal(5, buttonsMapping.Buttons.Count);
        Assert.Contains(buttonsMapping.Buttons, button => button.Name == "Action");
        Assert.Contains(buttonsMapping.Buttons, button => button.Name == "MoveUp");
        Assert.Contains(buttonsMapping.Buttons, button => button.Name == "MoveDown");
        Assert.Contains(buttonsMapping.Buttons, button => button.Name == "MoveLeft");
        Assert.Contains(buttonsMapping.Buttons, button => button.Name == "MoveRight");
    }

    [Fact]
    public void AssetContentManager_LoadsButtonsMappingThroughCatalog()
    {
        string projectDirectory = CreateTempDirectory();
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = projectDirectory;
            EditorAssetCatalogService.Clear();

            var repoRoot = FindRepoRoot();
            var sourceFilePath = Path.Combine(repoRoot, "Projects", "RPGDemo", "buttonsMapping.buttonsMapping");
            var sourceDocument = JObject.Parse(File.ReadAllText(sourceFilePath));
            Guid assetId = Guid.Parse(sourceDocument["id"]!.Value<string>()!);
            string relativeFileName = "buttonsMapping.buttonsMapping";

            File.Copy(sourceFilePath, Path.Combine(projectDirectory, relativeFileName));

            EditorAssetCatalogService.Add(new AssetInfo(assetId)
            {
                Name = sourceDocument["name"]!.Value<string>()!,
                FileName = relativeFileName,
                AssetType = AssetInfo.InferAssetType(relativeFileName),
            });

            var assetContentManager = new AssetContentManager();
            AssetLoaderRegistry.RegisterLoaders(assetContentManager);

            var buttonsMapping = assetContentManager.LoadCopy<ButtonsMapping>(assetId);

            Assert.Equal(5, buttonsMapping.Buttons.Count);
            Assert.Contains(buttonsMapping.Buttons, button => button.Name == "MoveRight");
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(projectDirectory, recursive: true);
        }
    }

    [Fact]
    public void AMappingWithoutTheRepeatFields_LoadsNulls_AndDoesNotGainThemWhenSaved()
    {
        var mapping = new ButtonsMapping();
        mapping.Load(JObject.Parse(File.ReadAllText(Path.Combine(FindRepoRoot(), "Projects", "RPGDemo", "buttonsMapping.buttonsMapping"))));

        Assert.Null(mapping.RepeatInitialDelayMs);
        Assert.Null(mapping.RepeatIntervalMs);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(mapping, out var document));
        Assert.False(document.ContainsKey("repeat_initial_delay_ms"));
        Assert.False(document.ContainsKey("repeat_interval_ms"));
    }

    [Fact]
    public void TheRepeatFields_RoundTrip_EachOnItsOwn()
    {
        var original = WithIdentity("""{ "buttons": [], "repeat_initial_delay_ms": 333 }""");
        var mapping = new ButtonsMapping();
        mapping.Load(original);

        Assert.Equal(333, mapping.RepeatInitialDelayMs);
        Assert.Null(mapping.RepeatIntervalMs);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(mapping, out var document));
        Assert.Equal(333, document["repeat_initial_delay_ms"]!.Value<int>());
        Assert.False(document.ContainsKey("repeat_interval_ms"));

        var both = new ButtonsMapping();
        both.Load(WithIdentity("""{ "buttons": [], "repeat_initial_delay_ms": 0, "repeat_interval_ms": 66 }"""));
        Assert.True(EditorAssetJsonSerializer.TrySerialize(both, out var bothDocument));

        var reloaded = new ButtonsMapping();
        reloaded.Load(bothDocument);
        Assert.Equal(0, reloaded.RepeatInitialDelayMs);
        Assert.Equal(66, reloaded.RepeatIntervalMs);
    }

    [Theory]
    [InlineData("""{ "buttons": [], "repeat_initial_delay_ms": "120" }""", "repeat_initial_delay_ms")]
    [InlineData("""{ "buttons": [], "repeat_initial_delay_ms": 1.5 }""", "repeat_initial_delay_ms")]
    [InlineData("""{ "buttons": [], "repeat_interval_ms": true }""", "repeat_interval_ms")]
    [InlineData("""{ "buttons": [], "repeat_interval_ms": null }""", "repeat_interval_ms")]
    public void ARepeatFieldThatIsNotAnInteger_FailsTheLoad_NamingTheField(string json, string field)
    {
        var mapping = new ButtonsMapping();

        var error = Assert.Throws<InvalidDataException>(() => mapping.Load(WithIdentity(json)));

        Assert.Contains(field, error.Message);
    }

    [Fact]
    public void AnEntryWithoutAdditionalBindings_HasNone_AndDoesNotGainTheKeyWhenSaved()
    {
        var mapping = new ButtonsMapping();
        mapping.Load(JObject.Parse(File.ReadAllText(Path.Combine(FindRepoRoot(), "Projects", "RPGDemo", "buttonsMapping.buttonsMapping"))));

        Assert.All(mapping.Buttons, button => Assert.Empty(button.AdditionalBindings));

        Assert.True(EditorAssetJsonSerializer.TrySerialize(mapping, out var document));
        Assert.All((JArray)document["buttons"]!, button => Assert.False(((JObject)button).ContainsKey("additional_bindings")));
    }

    [Fact]
    public void AdditionalBindings_LoadKeysButtonsAndHalfAxes_InOrder_AndRoundTrip()
    {
        var mapping = new ButtonsMapping();
        mapping.Load(MappingWithEntry("""
            [
              { "input_device": "Keyboard", "key": "Enter" },
              { "input_device": "GamePad", "key": "None", "game_pad_button": "Start", "mouse_button": "LeftButton" },
              { "analog_axis": "LeftStickY", "invert": true, "dead_zone": 0.5 },
              { "analog_axis": "Triggers" }
            ]
            """));

        AssertBindings(mapping.Buttons[0].AdditionalBindings);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(mapping, out var document));
        var reloaded = new ButtonsMapping();
        reloaded.Load(document);

        AssertBindings(reloaded.Buttons[0].AdditionalBindings);
        Assert.Equal(InputDevices.Keyboard, reloaded.Buttons[0].KeyButton.InputDevice);
        Assert.Equal(Keys.Z, reloaded.Buttons[0].KeyButton.Key);

        static void AssertBindings(IReadOnlyList<InputBinding> bindings)
        {
            Assert.Equal(4, bindings.Count);

            Assert.False(bindings[0].IsHalfAxis);
            Assert.Equal(InputDevices.Keyboard, bindings[0].KeyButton.InputDevice);
            Assert.Equal(Keys.Enter, bindings[0].KeyButton.Key);

            Assert.False(bindings[1].IsHalfAxis);
            Assert.Equal(InputDevices.GamePad, bindings[1].KeyButton.InputDevice);
            Assert.Equal(Buttons.Start, bindings[1].KeyButton.GamePadButton);

            Assert.True(bindings[2].IsHalfAxis);
            Assert.Equal(AnalogAxis.LeftStickY, bindings[2].AnalogAxis);
            Assert.True(bindings[2].Invert);
            Assert.Equal(0.5f, bindings[2].DeadZone);

            Assert.True(bindings[3].IsHalfAxis);
            Assert.Equal(AnalogAxis.Triggers, bindings[3].AnalogAxis);
            Assert.False(bindings[3].Invert);
            Assert.Equal(InputBinding.DefaultDeadZone, bindings[3].DeadZone);
        }
    }

    [Theory]
    [InlineData("{}", "additional_bindings")]
    [InlineData("[ 3 ]", "additional_bindings[0]")]
    [InlineData("""[ { "key": "Enter" } ]""", "input_device")]
    [InlineData("""[ { "input_device": "Keyboard" } ]""", "'key'")]
    [InlineData("""[ { "input_device": "GamePad" } ]""", "'game_pad_button'")]
    [InlineData("""[ { "input_device": "Keyboard", "key": "NotAKey" } ]""", "additional_bindings[0].key")]
    [InlineData("""[ { "input_device": "Keyboard", "key": "13" } ]""", "additional_bindings[0].key")]
    [InlineData("""[ { "input_device": "Keyboard", "key": "Enter" }, { "analog_axis": "MouseX" } ]""", "additional_bindings[1].analog_axis")]
    [InlineData("""[ { "analog_axis": "LeftStickX", "dead_zone": 0 } ]""", "dead_zone")]
    [InlineData("""[ { "analog_axis": "LeftStickX", "dead_zone": 1.5 } ]""", "dead_zone")]
    [InlineData("""[ { "analog_axis": "LeftStickX", "dead_zone": "0.5" } ]""", "dead_zone")]
    [InlineData("""[ { "analog_axis": "LeftStickX", "invert": 1 } ]""", "invert")]
    [InlineData("""[ { "analog_axis": "LeftStickX", "release_threshold": 0 } ]""", "release_threshold is 0")]
    [InlineData("""[ { "analog_axis": "LeftStickX", "release_threshold": 1.5 } ]""", "release_threshold is 1.5")]
    [InlineData("""[ { "analog_axis": "LeftStickX", "release_threshold": "0.5" } ]""", "release_threshold must be a number")]
    [InlineData("""[ { "analog_axis": "LeftStickX", "input_device": "GamePad" } ]""", "both")]
    public void AMalformedAdditionalBinding_FailsTheLoad_NamingTheEntryAndTheKey(string bindings, string expected)
    {
        var mapping = new ButtonsMapping();

        var error = Assert.Throws<InvalidDataException>(() => mapping.Load(MappingWithEntry(bindings)));

        Assert.Contains("'Submit'", error.Message);
        Assert.Contains(expected, error.Message);
    }

    [Theory]
    [InlineData(false, 0.5f, 0.49f, false)]
    [InlineData(false, 0.5f, 0.5f, true)]
    [InlineData(false, 0.5f, 1f, true)]
    [InlineData(false, 0.5f, -1f, false)]
    [InlineData(true, 0.5f, -0.5f, true)]
    [InlineData(true, 0.5f, 0.9f, false)]
    public void AHalfAxis_IsHeld_WhenItsSignedValueReachesTheThreshold(bool invert, float deadZone, float value, bool expected)
    {
        var binding = InputBinding.ForHalfAxis(AnalogAxis.LeftStickX, invert, deadZone);

        Assert.Equal(expected, binding.IsHeldAt(value));
    }

    // ADR-0338: the release threshold of a half axis.

    [Fact]
    public void AHalfAxis_HasTheDefaultReleaseThreshold_WhenTheFileGivesNone_AndReadsTheOneItGives()
    {
        var mapping = new ButtonsMapping();
        mapping.Load(MappingWithEntry("""
            [
              { "analog_axis": "LeftStickY", "dead_zone": 0.5 },
              { "analog_axis": "LeftStickX", "dead_zone": 0.8, "release_threshold": 0.5 },
              { "analog_axis": "Triggers", "release_threshold": 1 }
            ]
            """));

        var bindings = mapping.Buttons[0].AdditionalBindings;
        Assert.Equal(0.75f, InputBinding.DefaultReleaseThreshold);
        Assert.Equal(InputBinding.DefaultReleaseThreshold, bindings[0].ReleaseThreshold);
        Assert.Equal(0.375f, bindings[0].ReleasePoint);
        Assert.Equal(0.5f, bindings[1].ReleaseThreshold);
        Assert.Equal(0.4f, bindings[1].ReleasePoint, 5);
        Assert.Equal(1f, bindings[2].ReleaseThreshold);
    }

    [Fact]
    public void AReleaseThreshold_IsWrittenBack_OnlyWhenItIsNotTheDefault()
    {
        var mapping = new ButtonsMapping();
        mapping.Load(MappingWithEntry("""
            [
              { "analog_axis": "LeftStickY", "dead_zone": 0.5 },
              { "analog_axis": "LeftStickX", "dead_zone": 0.5, "release_threshold": 0.5 }
            ]
            """));

        Assert.True(EditorAssetJsonSerializer.TrySerialize(mapping, out var document));

        var written = (JArray)document["buttons"]![0]!["additional_bindings"]!;
        Assert.False(((JObject)written[0]).ContainsKey("release_threshold"));
        Assert.Equal(0.5f, written[1]["release_threshold"]!.Value<float>());

        var reloaded = new ButtonsMapping();
        reloaded.Load(document);
        Assert.Equal(InputBinding.DefaultReleaseThreshold, reloaded.Buttons[0].AdditionalBindings[0].ReleaseThreshold);
        Assert.Equal(0.5f, reloaded.Buttons[0].AdditionalBindings[1].ReleaseThreshold);
    }

    [Theory]
    [InlineData(false, 0.4f, false, false)]
    [InlineData(false, 0.4f, true, true)]
    [InlineData(false, 0.375f, true, true)]
    [InlineData(false, 0.37f, true, false)]
    [InlineData(false, 0.5f, false, true)]
    [InlineData(true, -0.4f, true, true)]
    [InlineData(true, -0.37f, true, false)]
    public void AHeldHalfAxis_IsReleasedOnlyBelowItsReleasePoint(bool invert, float value, bool wasHeld, bool expected)
    {
        var binding = InputBinding.ForHalfAxis(AnalogAxis.LeftStickX, invert, 0.5f, 0.75f);

        Assert.Equal(expected, binding.IsHeldAt(value, wasHeld));
    }

    [Fact]
    public void AReleaseThresholdOfOne_ReleasesAtThePressThreshold()
    {
        var binding = InputBinding.ForHalfAxis(AnalogAxis.LeftStickX, false, 0.5f, 1f);

        Assert.True(binding.IsHeldAt(0.5f, true));
        Assert.False(binding.IsHeldAt(0.49f, true));
    }

    [Fact]
    public void AHalfAxis_RefusesAReleaseThresholdOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => InputBinding.ForHalfAxis(AnalogAxis.LeftStickX, false, 0.5f, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => InputBinding.ForHalfAxis(AnalogAxis.LeftStickX, false, 0.5f, 1.01f));
        Assert.Throws<ArgumentOutOfRangeException>(() => InputBinding.ForHalfAxis(AnalogAxis.LeftStickX, false, 0.5f, float.NaN));
    }

    [Fact]
    public void AHalfAxis_RefusesAMouseAxis_AndAThresholdOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => InputBinding.ForHalfAxis(AnalogAxis.MouseWheel, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => InputBinding.ForHalfAxis(AnalogAxis.LeftStickX, false, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => InputBinding.ForHalfAxis(AnalogAxis.LeftStickX, false, 1.01f));
        Assert.Throws<ArgumentOutOfRangeException>(() => InputBinding.ForHalfAxis(AnalogAxis.LeftStickX, false, float.NaN));
    }

    private static JObject MappingWithEntry(string additionalBindings)
    {
        var entry = JObject.Parse("""
            {
              "id": "6b3d1b0e-6c3c-4c55-9a55-0d7f5f0c2a11",
              "name": "Submit",
              "game_pad_number": "One",
              "button_behavior": "DigitalInput",
              "analog_axis": "MouseX",
              "invert": false,
              "dead_zone": 0.75,
              "key_button": { "key": "Z", "game_pad_button": "None", "mouse_button": "LeftButton", "input_device": "Keyboard" },
              "alternative_key_button": { "key": "None", "game_pad_button": "A", "mouse_button": "LeftButton", "input_device": "GamePad" }
            }
            """);
        entry["additional_bindings"] = JToken.Parse(additionalBindings);

        var document = WithIdentity("""{ "buttons": [] }""");
        ((JArray)document["buttons"]!).Add(entry);
        return document;
    }

    // ObjectBase.Load requires both keys.
    private static JObject WithIdentity(string json)
    {
        var document = JObject.Parse(json);
        document["id"] = "15eedf05-d2ad-4a26-b7f2-1f95c482fb17";
        document["name"] = "Mapping";
        return document;
    }

    private static string CreateTempDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Directory.Packages.props")))
        {
            dir = dir.Parent;
        }

        return dir!.FullName;
    }
}
