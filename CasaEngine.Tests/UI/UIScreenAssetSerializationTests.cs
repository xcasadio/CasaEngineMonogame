using CasaEngine.EditorServices;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.UI.MGUI;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>
/// Pins the optional <c>design_time_data_file</c> field of the <c>.uiscreen</c> envelope (ADR-0038): an
/// envelope that never had it loads and saves unchanged, and the field round-trips when present.
/// </summary>
public class UIScreenAssetSerializationTests
{
    private const string EnvelopeWithoutDesignTimeData = """
        {
          "id": "3f2b9e5c-9a1d-4f0b-9c3a-6d7e8f901234",
          "name": "MainMenu",
          "source_xaml_file": "MainMenu.xaml",
          "theme_name": "Default",
          "preview_resolution": { "x": 1280, "y": 720 },
          "resource_files": ["Shared.xaml"]
        }
        """;

    [Fact]
    public void AnEnvelopeWithoutTheField_Loads_WithAnEmptyDefault()
    {
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(EnvelopeWithoutDesignTimeData));

        Assert.Equal(string.Empty, asset.DesignTimeDataFile);
        // Every other optional field still loads the same way.
        Assert.Equal("MainMenu.xaml", asset.SourceXamlFile);
        Assert.Equal("Default", asset.ThemeName);
        Assert.Equal(1280, asset.PreviewResolution.X);
        Assert.Equal(720, asset.PreviewResolution.Y);
        Assert.Equal(new[] { "Shared.xaml" }, asset.ResourceFiles);
    }

    [Fact]
    public void AnEnvelopeWithoutTheField_SavedAgain_DoesNotGainIt()
    {
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(EnvelopeWithoutDesignTimeData));

        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out var document));

        Assert.False(document.ContainsKey("design_time_data_file"));
    }

    [Fact]
    public void ANewAsset_WithNoDesignTimeDataFile_IsNotSerialized()
    {
        var asset = new UIScreenAsset();

        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out var document));

        Assert.False(document.ContainsKey("design_time_data_file"));
    }

    [Fact]
    public void TheField_RoundTrips_ThroughLoadAndSave()
    {
        var saved = new UIScreenAsset
        {
            SourceXamlFile = "MainMenu.xaml",
            DesignTimeDataFile = "MainMenu.designtime.json",
        };

        Assert.True(EditorAssetJsonSerializer.TrySerialize(saved, out var document));
        Assert.Equal("MainMenu.designtime.json", document["design_time_data_file"]?.Value<string>());

        var loaded = new UIScreenAsset();
        loaded.Load(document);

        Assert.Equal("MainMenu.designtime.json", loaded.DesignTimeDataFile);

        // And a second round trip keeps it, the way any other field would.
        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var secondDocument));
        var reloaded = new UIScreenAsset();
        reloaded.Load(secondDocument);
        Assert.Equal("MainMenu.designtime.json", reloaded.DesignTimeDataFile);
    }

    private const string EnvelopeWithCommands = """
        {
          "id": "3f2b9e5c-9a1d-4f0b-9c3a-6d7e8f901234",
          "name": "MainMenu",
          "source_xaml_file": "MainMenu.xaml",
          "is_modal": true,
          "default_focus": "btnPlay",
          "ui_commands": [
            {
              "name": "Play",
              "actions": [
                { "type": "play_sound", "target": "Confirm" },
                { "type": "open_screen", "target": "Options" },
                { "type": "change_world", "target": "Level1.world" },
                { "type": "close_screen" },
                { "type": "quit" }
              ]
            }
          ]
        }
        """;

    [Fact]
    public void AnEnvelopeWithoutTheCommandFields_Loads_WithEmptyDefaults()
    {
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(EnvelopeWithoutDesignTimeData));

        Assert.False(asset.IsModal);
        Assert.Equal(string.Empty, asset.DefaultFocus);
        Assert.Empty(asset.UICommands);
        Assert.Empty(asset.CommandFormatErrors);
    }

    [Fact]
    public void AnEnvelopeWithoutTheCommandFields_SavedAgain_DoesNotGainThem()
    {
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(EnvelopeWithoutDesignTimeData));

        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out var document));

        Assert.False(document.ContainsKey("is_modal"));
        Assert.False(document.ContainsKey("default_focus"));
        Assert.False(document.ContainsKey("ui_commands"));
    }

    [Fact]
    public void TheCommandFields_Load_InTheirWrittenOrder()
    {
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(EnvelopeWithCommands));

        Assert.True(asset.IsModal);
        Assert.Equal("btnPlay", asset.DefaultFocus);
        Assert.Empty(asset.CommandFormatErrors);

        var command = Assert.Single(asset.UICommands);
        Assert.Equal("Play", command.Name);
        Assert.Equal(
            new[]
            {
                (UIScreenActionType.PlaySound, "Confirm"),
                (UIScreenActionType.OpenScreen, "Options"),
                (UIScreenActionType.ChangeWorld, "Level1.world"),
                (UIScreenActionType.CloseScreen, string.Empty),
                (UIScreenActionType.Quit, string.Empty),
            },
            command.Actions.Select(action => (action.Type, action.Target)));
    }

    [Fact]
    public void TheCommandFields_RoundTrip_ThroughLoadAndSave()
    {
        var original = JObject.Parse(EnvelopeWithCommands);
        var loaded = new UIScreenAsset();
        loaded.Load(original);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));

        Assert.True(JToken.DeepEquals(original["is_modal"], document["is_modal"]));
        Assert.True(JToken.DeepEquals(original["default_focus"], document["default_focus"]));
        Assert.True(JToken.DeepEquals(original["ui_commands"], document["ui_commands"]));
    }

    [Fact]
    public void AnActionOfAnUnknownType_IsKept_WithEverythingItCarried()
    {
        var action = JObject.Parse("""{ "type": "shake_screen", "target": "x", "duration": 12, "from": { "a": 1 } }""");
        var loaded = new UIScreenAsset();
        loaded.Load(EnvelopeWith(action));

        var data = Assert.Single(Assert.Single(loaded.UICommands).Actions);
        Assert.Equal(UIScreenActionType.Unknown, data.Type);
        Assert.Empty(loaded.CommandFormatErrors);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));
        Assert.True(JToken.DeepEquals(action, document["ui_commands"]![0]!["actions"]![0]));
    }

    [Fact]
    public void AnActionWithNoType_IsUnknown_AndKept()
    {
        var action = JObject.Parse("""{ "target": "x" }""");
        var loaded = new UIScreenAsset();
        loaded.Load(EnvelopeWith(action));

        Assert.Equal(UIScreenActionType.Unknown, Assert.Single(Assert.Single(loaded.UICommands).Actions).Type);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));
        Assert.True(JToken.DeepEquals(action, document["ui_commands"]![0]!["actions"]![0]));
    }

    [Theory]
    [InlineData("""{ "is_modal": "yes" }""", "'is_modal'")]
    [InlineData("""{ "default_focus": 3 }""", "'default_focus'")]
    [InlineData("""{ "ui_commands": {} }""", "'ui_commands'")]
    [InlineData("""{ "ui_commands": [ 3 ] }""", "ui_commands[0]")]
    [InlineData("""{ "ui_commands": [ { "name": 3 } ] }""", "ui_commands[0].name")]
    [InlineData("""{ "ui_commands": [ { "name": "a", "actions": 3 } ] }""", "ui_commands[0].actions")]
    [InlineData("""{ "ui_commands": [ { "name": "a", "actions": [ 3 ] } ] }""", "ui_commands[0].actions[0]")]
    [InlineData("""{ "ui_commands": [ { "actions": [ { "type": 3 } ] } ] }""", "ui_commands[0].actions[0].type")]
    [InlineData("""{ "ui_commands": [ { "actions": [ { "type": "quit", "target": 3 } ] } ] }""", "ui_commands[0].actions[0].target")]
    public void AMalformedCommandField_DoesNotThrowFromLoad_AndIsReportedWithItsPlace(string json, string location)
    {
        var asset = new UIScreenAsset();

        asset.Load(WithIdentity(json));

        Assert.Contains(asset.CommandFormatErrors, error => error.Contains(location, StringComparison.Ordinal));
    }

    private const string FadeAction = """
        { "type": "fade_screen", "layer": "AboveUI", "blend_mode": "Subtractive", "from": [ 0, 0, 0 ], "to": [ 255, 128, 64 ], "duration_seconds": 0.25 }
        """;

    [Fact]
    public void AFade_Loads_EveryField()
    {
        var loaded = new UIScreenAsset();
        loaded.Load(EnvelopeWith(JObject.Parse(FadeAction)));

        Assert.Empty(loaded.CommandFormatErrors);

        var action = Assert.Single(Assert.Single(loaded.UICommands).Actions);
        Assert.Equal(UIScreenActionType.FadeScreen, action.Type);
        Assert.Equal(ScreenEffectLayer.AboveUI, action.Layer);
        Assert.Equal(SpriteBlendMode.Subtractive, action.BlendMode);
        Assert.Equal(new Color(0, 0, 0, 255), action.From);
        Assert.Equal(new Color(255, 128, 64, 255), action.To);
        Assert.Equal(0.25f, action.DurationSeconds);
    }

    [Fact]
    public void AFade_RoundTrips_ThroughLoadAndSave()
    {
        var action = JObject.Parse(FadeAction);
        var loaded = new UIScreenAsset();
        loaded.Load(EnvelopeWith(action));

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));

        Assert.True(JToken.DeepEquals(action, document["ui_commands"]![0]!["actions"]![0]));
    }

    [Fact]
    public void AFadeWithAnOrder_Loads_AndRoundTrips()
    {
        var action = JObject.Parse("""
            { "type": "fade_screen", "layer": "BelowUI", "sort_order": -40, "blend_mode": "AlphaBlend", "from": [ 0, 0, 0 ], "to": [ 0, 0, 0 ], "duration_seconds": 0.5 }
            """);
        var loaded = new UIScreenAsset();
        loaded.Load(EnvelopeWith(action));

        Assert.Empty(loaded.CommandFormatErrors);
        Assert.Equal(-40, Assert.Single(Assert.Single(loaded.UICommands).Actions).SortOrder);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));
        Assert.True(JToken.DeepEquals(action, document["ui_commands"]![0]!["actions"]![0]));
    }

    [Fact]
    public void AFadeWithoutAnOrder_HasNone_AndIsWrittenWithoutTheKey()
    {
        var loaded = new UIScreenAsset();
        loaded.Load(EnvelopeWith(JObject.Parse(FadeAction)));

        Assert.Null(Assert.Single(Assert.Single(loaded.UICommands).Actions).SortOrder);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));
        Assert.Null(document["ui_commands"]![0]!["actions"]![0]!["sort_order"]);
    }

    [Fact]
    public void AnAlphaFade_RoundTrips_WithItsFourthValue()
    {
        var action = JObject.Parse("""
            { "type": "fade_screen", "layer": "BelowUI", "blend_mode": "AlphaBlend", "from": [ 0, 0, 0, 0 ], "to": [ 0, 0, 0, 255 ], "duration_seconds": 2 }
            """);
        var loaded = new UIScreenAsset();
        loaded.Load(EnvelopeWith(action));

        var data = Assert.Single(Assert.Single(loaded.UICommands).Actions);
        Assert.Equal(new Color(0, 0, 0, 0), data.From);
        Assert.Equal(new Color(0, 0, 0, 255), data.To);
        Assert.Equal(2f, data.DurationSeconds);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));

        var written = document["ui_commands"]![0]!["actions"]![0]!;
        Assert.True(JToken.DeepEquals(action["from"], written["from"]));
        Assert.Equal(new JArray(0, 0, 0), written["to"], JToken.EqualityComparer);
    }

    [Fact]
    public void AWait_RoundTrips_WithItsTypeAlone()
    {
        var action = JObject.Parse("""{ "type": "wait_fade" }""");
        var loaded = new UIScreenAsset();
        loaded.Load(EnvelopeWith(action));

        Assert.Equal(UIScreenActionType.WaitFade, Assert.Single(Assert.Single(loaded.UICommands).Actions).Type);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));
        Assert.True(JToken.DeepEquals(action, document["ui_commands"]![0]!["actions"]![0]));
    }

    [Fact]
    public void AFadeWithNoFields_InventsNone()
    {
        var loaded = new UIScreenAsset();
        loaded.Load(EnvelopeWith(JObject.Parse("""{ "type": "fade_screen" }""")));

        Assert.Empty(loaded.CommandFormatErrors);

        var action = Assert.Single(Assert.Single(loaded.UICommands).Actions);
        Assert.Null(action.Layer);
        Assert.Null(action.BlendMode);
        Assert.Null(action.From);
        Assert.Null(action.To);
        Assert.Null(action.DurationSeconds);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));
        Assert.Equal(new[] { "type" }, ((JObject)document["ui_commands"]![0]!["actions"]![0]!).Properties().Select(property => property.Name));
    }

    [Fact]
    public void TheFadeFields_OfAnotherAction_AreNotRead()
    {
        var loaded = new UIScreenAsset();
        loaded.Load(EnvelopeWith(JObject.Parse("""{ "type": "quit", "layer": 3, "from": "x" }""")));

        Assert.Empty(loaded.CommandFormatErrors);
        Assert.Null(Assert.Single(Assert.Single(loaded.UICommands).Actions).Layer);
    }

    [Theory]
    [InlineData("""{ "layer": "Above" }""", ".layer")]
    [InlineData("""{ "layer": 1 }""", ".layer")]
    [InlineData("""{ "layer": "1" }""", ".layer")]
    [InlineData("""{ "layer": "aboveui" }""", ".layer")]
    [InlineData("""{ "blend_mode": "Multiply" }""", ".blend_mode")]
    [InlineData("""{ "blend_mode": 3 }""", ".blend_mode")]
    [InlineData("""{ "from": "black" }""", ".from")]
    [InlineData("""{ "from": [ 0, 0 ] }""", ".from")]
    [InlineData("""{ "from": [ 0, 0, 0, 0, 0 ] }""", ".from")]
    [InlineData("""{ "from": [ 0, 0, 256 ] }""", ".from")]
    [InlineData("""{ "to": [ -1, 0, 0 ] }""", ".to")]
    [InlineData("""{ "to": [ 0.5, 0, 0 ] }""", ".to")]
    [InlineData("""{ "to": [ "0", 0, 0 ] }""", ".to")]
    [InlineData("""{ "duration_seconds": "1" }""", ".duration_seconds")]
    [InlineData("""{ "sort_order": 1.5 }""", ".sort_order")]
    [InlineData("""{ "sort_order": "100" }""", ".sort_order")]
    [InlineData("""{ "sort_order": 3000000000 }""", ".sort_order")]
    [InlineData("""{ "sort_order": null }""", ".sort_order")]
    public void AMalformedFadeField_IsReportedWithItsPlace(string field, string location)
    {
        var action = JObject.Parse("""{ "type": "fade_screen" }""");
        action.Merge(JObject.Parse(field));
        var loaded = new UIScreenAsset();

        loaded.Load(EnvelopeWith(action));

        Assert.Contains(loaded.CommandFormatErrors, error => error.Contains("actions[0]" + location, StringComparison.Ordinal));
    }

    private const string AnimateAction = """
        { "type": "animate", "target": "Choices", "property": "RenderTransform.Translation", "from": [ -16, 0 ], "to": [ 0, 0.5 ], "duration_seconds": 0.25, "delay_seconds": 0.5, "easing": "QuadOut" }
        """;

    [Fact]
    public void AnAnimation_Loads_EveryField()
    {
        var loaded = new UIScreenAsset();
        loaded.Load(EnvelopeWith(JObject.Parse(AnimateAction)));

        Assert.Empty(loaded.CommandFormatErrors);

        var action = Assert.Single(Assert.Single(loaded.UICommands).Actions);
        Assert.Equal(UIScreenActionType.Animate, action.Type);
        Assert.Equal("Choices", action.Target);
        Assert.Equal("RenderTransform.Translation", action.Property);
        Assert.True(action.AnimationFrom!.IsArray);
        Assert.Equal(new[] { -16f, 0f }, action.AnimationFrom.Components);
        Assert.Equal(new[] { 0f, 0.5f }, action.AnimationTo!.Components);
        Assert.Equal(0.25f, action.DurationSeconds);
        Assert.Equal(0.5f, action.DelaySeconds);
        Assert.Equal("QuadOut", action.Easing);
        Assert.Null(action.From);
        Assert.Null(action.To);
    }

    [Fact]
    public void AnAnimation_RoundTrips_ThroughLoadAndSave()
    {
        var action = JObject.Parse(AnimateAction);
        var loaded = new UIScreenAsset();
        loaded.Load(EnvelopeWith(action));

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));

        Assert.True(JToken.DeepEquals(action, document["ui_commands"]![0]!["actions"]![0]));
    }

    [Fact]
    public void AnAnimationOfANumber_AndOfAColour_RoundTrip_WithTheirShape()
    {
        var opacity = JObject.Parse("""{ "type": "animate", "target": "Title", "property": "Opacity", "from": 0, "to": 1, "duration_seconds": 2 }""");
        var tint = JObject.Parse("""{ "type": "animate", "target": "Logo", "property": "Image.TextureColor", "to": [ 255, 128, 0, 64 ], "duration_seconds": 0.5 }""");
        var loaded = new UIScreenAsset();
        var envelope = EnvelopeWith(opacity);
        ((JArray)envelope["ui_commands"]![0]!["actions"]!).Add(tint);
        loaded.Load(envelope);

        var actions = Assert.Single(loaded.UICommands).Actions;
        Assert.False(actions[0].AnimationFrom!.IsArray);
        Assert.Equal(new[] { 1f }, actions[0].AnimationTo!.Components);
        Assert.Null(actions[1].AnimationFrom);
        Assert.Null(actions[1].DelaySeconds);
        Assert.Equal(string.Empty, actions[1].Easing);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));

        var written = (JArray)document["ui_commands"]![0]!["actions"]!;
        Assert.Equal(JTokenType.Integer, written[0]!["from"]!.Type);
        Assert.Equal(new JArray(255, 128, 0, 64), written[1]!["to"], JToken.EqualityComparer);
        Assert.False(((JObject)written[1]!).ContainsKey("from"));
        Assert.False(((JObject)written[1]!).ContainsKey("delay_seconds"));
        Assert.False(((JObject)written[1]!).ContainsKey("easing"));
    }

    [Fact]
    public void AWaitForAnimations_RoundTrips_WithItsTypeAlone()
    {
        var action = JObject.Parse("""{ "type": "wait_animations" }""");
        var loaded = new UIScreenAsset();
        loaded.Load(EnvelopeWith(action));

        Assert.Equal(UIScreenActionType.WaitAnimations, Assert.Single(Assert.Single(loaded.UICommands).Actions).Type);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));
        Assert.True(JToken.DeepEquals(action, document["ui_commands"]![0]!["actions"]![0]));
    }

    [Fact]
    public void AnAnimationWithNoFields_InventsNone()
    {
        var loaded = new UIScreenAsset();
        loaded.Load(EnvelopeWith(JObject.Parse("""{ "type": "animate" }""")));

        Assert.Empty(loaded.CommandFormatErrors);

        var action = Assert.Single(Assert.Single(loaded.UICommands).Actions);
        Assert.Equal(string.Empty, action.Property);
        Assert.Null(action.AnimationFrom);
        Assert.Null(action.AnimationTo);
        Assert.Null(action.DurationSeconds);
        Assert.Null(action.DelaySeconds);
        Assert.Equal(string.Empty, action.Easing);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));
        Assert.Equal(new[] { "type" }, ((JObject)document["ui_commands"]![0]!["actions"]![0]!).Properties().Select(property => property.Name));
    }

    [Fact]
    public void TheAnimationFields_OfAFade_AreNotRead()
    {
        var loaded = new UIScreenAsset();
        loaded.Load(EnvelopeWith(JObject.Parse("""{ "type": "fade_screen", "property": 3, "easing": 4, "delay_seconds": "x" }""")));

        Assert.Empty(loaded.CommandFormatErrors);
        var action = Assert.Single(Assert.Single(loaded.UICommands).Actions);
        Assert.Equal(string.Empty, action.Property);
        Assert.Null(action.DelaySeconds);
    }

    [Theory]
    [InlineData("""{ "property": 3 }""", ".property")]
    [InlineData("""{ "from": "zero" }""", ".from")]
    [InlineData("""{ "from": [] }""", ".from")]
    [InlineData("""{ "to": [ 0, "1" ] }""", ".to")]
    [InlineData("""{ "to": true }""", ".to")]
    [InlineData("""{ "duration_seconds": "1" }""", ".duration_seconds")]
    [InlineData("""{ "delay_seconds": [ 1 ] }""", ".delay_seconds")]
    [InlineData("""{ "easing": 2 }""", ".easing")]
    public void AMalformedAnimationField_IsReportedWithItsPlace(string field, string location)
    {
        var action = JObject.Parse("""{ "type": "animate" }""");
        action.Merge(JObject.Parse(field));
        var loaded = new UIScreenAsset();

        loaded.Load(EnvelopeWith(action));

        Assert.Contains(loaded.CommandFormatErrors, error => error.Contains("actions[0]" + location, StringComparison.Ordinal));
    }

    [Fact]
    public void LoadingAgain_ForgetsThePreviousCommandFields()
    {
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(EnvelopeWithCommands));

        asset.Load(WithIdentity("""{ "is_modal": 3 }"""));
        Assert.Empty(asset.UICommands);
        Assert.False(asset.IsModal);
        Assert.Equal(string.Empty, asset.DefaultFocus);
        Assert.Single(asset.CommandFormatErrors);

        asset.Load(JObject.Parse(EnvelopeWithoutDesignTimeData));
        Assert.Empty(asset.CommandFormatErrors);
    }

    [Fact]
    public void AnEnvelopeWithoutFonts_LoadsAnEmptyList_AndDoesNotGainTheKeyWhenSaved()
    {
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(EnvelopeWithoutDesignTimeData));

        Assert.Empty(asset.Fonts);
        Assert.Empty(asset.CommandFormatErrors);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out var document));
        Assert.False(document.ContainsKey("fonts"));
    }

    [Fact]
    public void Fonts_RoundTrip_InTheirWrittenOrder()
    {
        var original = WithIdentity("""{ "fonts": [ "title-font", "3f2b9e5c-9a1d-4f0b-9c3a-6d7e8f901235" ] }""");
        var loaded = new UIScreenAsset();
        loaded.Load(original);

        Assert.Equal(new[] { "title-font", "3f2b9e5c-9a1d-4f0b-9c3a-6d7e8f901235" }, loaded.Fonts);
        Assert.Empty(loaded.CommandFormatErrors);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));
        Assert.True(JToken.DeepEquals(original["fonts"], document["fonts"]));
    }

    [Fact]
    public void AnEmptyFontList_IsNotWrittenBack()
    {
        var loaded = new UIScreenAsset();
        loaded.Load(WithIdentity("""{ "fonts": [] }"""));

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));

        Assert.False(document.ContainsKey("fonts"));
    }

    [Theory]
    [InlineData("""{ "fonts": "title-font" }""", "'fonts'")]
    [InlineData("""{ "fonts": {} }""", "'fonts'")]
    [InlineData("""{ "fonts": null }""", "'fonts'")]
    [InlineData("""{ "fonts": [ 3 ] }""", "fonts[0]")]
    [InlineData("""{ "fonts": [ "a", null ] }""", "fonts[1]")]
    public void AMalformedFontList_DoesNotThrowFromLoad_AndIsReportedWithItsPlace(string json, string location)
    {
        var asset = new UIScreenAsset();

        asset.Load(WithIdentity(json));

        Assert.Contains(asset.CommandFormatErrors, error => error.Contains(location, StringComparison.Ordinal));
    }

    [Fact]
    public void LoadingAgain_ForgetsThePreviousFonts()
    {
        var asset = new UIScreenAsset();
        asset.Load(WithIdentity("""{ "fonts": [ "title-font" ] }"""));

        asset.Load(JObject.Parse(EnvelopeWithoutDesignTimeData));

        Assert.Empty(asset.Fonts);
    }

    [Fact]
    public void AnEnvelopeWithoutTheNavigationFields_LoadsDefaults_AndDoesNotGainThemWhenSaved()
    {
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(EnvelopeWithoutDesignTimeData));

        Assert.Equal(UIScreenFocusWrap.None, asset.FocusWrap);
        Assert.Equal(string.Empty, asset.CancelCommand);
        Assert.Equal(string.Empty, asset.MoveCommand);
        Assert.Equal(string.Empty, asset.OnOpenCommand);
        Assert.Empty(asset.CommandFormatErrors);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out var document));
        Assert.False(document.ContainsKey("focus_wrap"));
        Assert.False(document.ContainsKey("cancel_command"));
        Assert.False(document.ContainsKey("move_command"));
        Assert.False(document.ContainsKey("on_open_command"));
    }

    [Fact]
    public void TheOpenCommand_RoundTrips()
    {
        var original = WithIdentity("""{ "on_open_command": "Open" }""");

        var loaded = new UIScreenAsset();
        loaded.Load(original);
        Assert.Equal("Open", loaded.OnOpenCommand);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));
        Assert.True(JToken.DeepEquals(original["on_open_command"], document["on_open_command"]));
    }

    [Fact]
    public void TheFocusMarkers_RoundTrip_AndAreNotWrittenWhenThereAreNone()
    {
        var original = WithIdentity("""{ "focus_markers": [ { "element": "btnStart", "marker": "cursorStart" } ] }""");

        var loaded = new UIScreenAsset();
        loaded.Load(original);
        Assert.Equal("btnStart", Assert.Single(loaded.FocusMarkers).Element);
        Assert.Equal("cursorStart", loaded.FocusMarkers[0].Marker);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));
        Assert.True(JToken.DeepEquals(original["focus_markers"], document["focus_markers"]));

        var empty = new UIScreenAsset();
        empty.Load(JObject.Parse(EnvelopeWithoutDesignTimeData));
        Assert.True(EditorAssetJsonSerializer.TrySerialize(empty, out var emptyDocument));
        Assert.False(emptyDocument.ContainsKey("focus_markers"));
    }

    [Theory]
    [InlineData("""{ "focus_markers": "cursor" }""", "'focus_markers'")]
    [InlineData("""{ "focus_markers": [ "cursor" ] }""", "focus_markers[0]")]
    [InlineData("""{ "focus_markers": [ { "element": 1, "marker": "cursor" } ] }""", "focus_markers[0].element")]
    public void AMalformedFocusMarker_IsReported(string envelope, string expected)
    {
        var asset = new UIScreenAsset();
        asset.Load(WithIdentity(envelope));

        Assert.Contains(asset.CommandFormatErrors, error => error.Contains(expected));
    }

    [Fact]
    public void AnOpenCommandThatIsNotAString_IsReported()
    {
        var asset = new UIScreenAsset();
        asset.Load(WithIdentity("""{ "on_open_command": 1 }"""));

        Assert.Contains(asset.CommandFormatErrors, error => error.Contains("'on_open_command'"));
    }

    [Theory]
    [InlineData("vertical", UIScreenFocusWrap.Vertical)]
    [InlineData("horizontal", UIScreenFocusWrap.Horizontal)]
    public void TheNavigationFields_RoundTrip(string name, UIScreenFocusWrap expected)
    {
        var original = WithIdentity(
            $$"""{ "focus_wrap": "{{name}}", "cancel_command": "Back", "move_command": "Tick" }""");
        var loaded = new UIScreenAsset();
        loaded.Load(original);

        Assert.Equal(expected, loaded.FocusWrap);
        Assert.Equal("Back", loaded.CancelCommand);
        Assert.Equal("Tick", loaded.MoveCommand);
        Assert.Empty(loaded.CommandFormatErrors);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));
        Assert.True(JToken.DeepEquals(original["focus_wrap"], document["focus_wrap"]));
        Assert.True(JToken.DeepEquals(original["cancel_command"], document["cancel_command"]));
        Assert.True(JToken.DeepEquals(original["move_command"], document["move_command"]));
    }

    [Theory]
    [InlineData("""{ "focus_wrap": "both" }""", "'focus_wrap'")]
    [InlineData("""{ "focus_wrap": "Vertical" }""", "'focus_wrap'")]
    [InlineData("""{ "focus_wrap": 1 }""", "'focus_wrap'")]
    [InlineData("""{ "focus_wrap": null }""", "'focus_wrap'")]
    [InlineData("""{ "cancel_command": 3 }""", "'cancel_command'")]
    [InlineData("""{ "move_command": true }""", "'move_command'")]
    public void AMalformedNavigationField_DoesNotThrowFromLoad_AndIsReportedWithItsPlace(string json, string location)
    {
        var asset = new UIScreenAsset();

        asset.Load(WithIdentity(json));

        Assert.Contains(asset.CommandFormatErrors, error => error.Contains(location, StringComparison.Ordinal));
        Assert.Equal(UIScreenFocusWrap.None, asset.FocusWrap);
    }

    [Fact]
    public void LoadingAgain_ForgetsThePreviousNavigationFields()
    {
        var asset = new UIScreenAsset();
        asset.Load(WithIdentity("""{ "focus_wrap": "vertical", "cancel_command": "Back", "move_command": "Tick" }"""));

        asset.Load(JObject.Parse(EnvelopeWithoutDesignTimeData));

        Assert.Equal(UIScreenFocusWrap.None, asset.FocusWrap);
        Assert.Equal(string.Empty, asset.CancelCommand);
        Assert.Equal(string.Empty, asset.MoveCommand);
    }

    [Fact]
    public void AnEnvelopeWithoutFillView_LoadsFalse_AndDoesNotGainTheKeyWhenSaved()
    {
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(EnvelopeWithoutDesignTimeData));

        Assert.False(asset.FillView);
        Assert.Empty(asset.CommandFormatErrors);
        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out var document));
        Assert.False(document.ContainsKey("fill_view"));
    }

    [Fact]
    public void FillView_LoadsTrue_AndRoundTrips()
    {
        var original = WithIdentity("""{ "fill_view": true }""");
        var asset = new UIScreenAsset();
        asset.Load(original);

        Assert.True(asset.FillView);
        Assert.Empty(asset.CommandFormatErrors);
        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out var document));
        Assert.True(JToken.DeepEquals(original["fill_view"], document["fill_view"]));
    }

    [Fact]
    public void FillViewFalse_IsNotWrittenBack()
    {
        var asset = new UIScreenAsset();
        asset.Load(WithIdentity("""{ "fill_view": false }"""));

        Assert.False(asset.FillView);
        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out var document));
        Assert.False(document.ContainsKey("fill_view"));
    }

    [Theory]
    [InlineData("""{ "fill_view": "yes" }""")]
    [InlineData("""{ "fill_view": 1 }""")]
    public void AFillViewThatIsNotABoolean_IsReported_AndLoadsFalse(string json)
    {
        var asset = new UIScreenAsset();
        asset.Load(WithIdentity(json));

        Assert.False(asset.FillView);
        Assert.Contains(asset.CommandFormatErrors, error => error.Contains("'fill_view'", StringComparison.Ordinal));
    }

    [Fact]
    public void LoadingAgain_ForgetsThePreviousFillView()
    {
        var asset = new UIScreenAsset();
        asset.Load(WithIdentity("""{ "fill_view": true }"""));

        asset.Load(JObject.Parse(EnvelopeWithoutDesignTimeData));

        Assert.False(asset.FillView);
    }

    private const string AnimationEntries = """
        {
          "ui_animations": [
            {
              "name": "Intro",
              "animation": {
                "version": 1,
                "root": {
                  "kind": "Storyboard",
                  "children": [
                    { "kind": "Property", "element": "logo", "path": "RenderTransform.Translation", "valueType": "Vector2", "duration": "00:00:00.2", "from": "-320,0", "to": "0,0", "easing": "Linear" },
                    { "kind": "Sequence", "element": "press", "repeatCount": 25, "children": [ { "kind": "Delay", "duration": "00:00:00.4" } ] }
                  ]
                }
              },
              "completed_command": "Exit"
            },
            { "name": "Bare", "animation": { "version": 1, "root": { "kind": "Delay", "duration": "00:00:01" } } }
          ],
          "input_commands": [ { "input": "start", "command": "Exit" } ]
        }
        """;

    [Fact]
    public void AnEnvelopeWithoutAnimationsOrInputCommands_LoadsEmptyLists_AndDoesNotGainTheKeysWhenSaved()
    {
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(EnvelopeWithoutDesignTimeData));

        Assert.Empty(asset.UIAnimations);
        Assert.Empty(asset.InputCommands);
        Assert.Empty(asset.CommandFormatErrors);
        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out var document));
        Assert.False(document.ContainsKey("ui_animations"));
        Assert.False(document.ContainsKey("input_commands"));
    }

    [Fact]
    public void AnimationsAndInputCommands_Load_InTheirWrittenOrder()
    {
        var asset = new UIScreenAsset();
        asset.Load(WithIdentity(AnimationEntries));

        Assert.Empty(asset.CommandFormatErrors);
        Assert.Equal(new[] { "Intro", "Bare" }, asset.UIAnimations.Select(animation => animation.Name));
        Assert.Equal("Exit", asset.UIAnimations[0].CompletedCommand);
        Assert.Equal(string.Empty, asset.UIAnimations[1].CompletedCommand);
        Assert.Equal("Storyboard", (string)asset.UIAnimations[0].Animation["root"]!["kind"]);
        var inputCommand = Assert.Single(asset.InputCommands);
        Assert.Equal("start", inputCommand.Input);
        Assert.Equal("Exit", inputCommand.Command);
    }

    [Fact]
    public void AnimationsAndInputCommands_RoundTrip_WithTheAnimationDocumentUnchanged()
    {
        var source = WithIdentity(AnimationEntries);
        var asset = new UIScreenAsset();
        asset.Load(source);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out var document));

        Assert.True(JToken.DeepEquals(source["ui_animations"], document["ui_animations"]));
        Assert.True(JToken.DeepEquals(source["input_commands"], document["input_commands"]));
    }

    [Fact]
    public void AnAnimationEntryWithNoDocument_LoadsANullDocument_AndIsWrittenBackWithoutOne()
    {
        var asset = new UIScreenAsset();
        asset.Load(WithIdentity("""{ "ui_animations": [ { "name": "Empty" } ] }"""));

        Assert.Empty(asset.CommandFormatErrors);
        Assert.Null(Assert.Single(asset.UIAnimations).Animation);
        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out var document));
        Assert.True(JToken.DeepEquals(JArray.Parse("""[ { "name": "Empty" } ]"""), document["ui_animations"]));
    }

    [Theory]
    [InlineData("""{ "ui_animations": {} }""", "'ui_animations'")]
    [InlineData("""{ "ui_animations": [ 3 ] }""", "ui_animations[0]")]
    [InlineData("""{ "ui_animations": [ { "name": 3 } ] }""", "ui_animations[0].name")]
    [InlineData("""{ "ui_animations": [ { "name": "a", "animation": 3 } ] }""", "ui_animations[0].animation")]
    [InlineData("""{ "ui_animations": [ { "name": "a", "completed_command": 3 } ] }""", "ui_animations[0].completed_command")]
    [InlineData("""{ "input_commands": {} }""", "'input_commands'")]
    [InlineData("""{ "input_commands": [ 3 ] }""", "input_commands[0]")]
    [InlineData("""{ "input_commands": [ { "input": 3 } ] }""", "input_commands[0].input")]
    [InlineData("""{ "input_commands": [ { "input": "start", "command": 3 } ] }""", "input_commands[0].command")]
    public void AMalformedAnimationOrInputCommandField_DoesNotThrowFromLoad_AndIsReportedWithItsPlace(string json, string location)
    {
        var asset = new UIScreenAsset();

        asset.Load(WithIdentity(json));

        Assert.Contains(asset.CommandFormatErrors, error => error.Contains(location, StringComparison.Ordinal));
    }

    [Fact]
    public void APlayAnimationAction_RoundTrips_WithItsTarget()
    {
        var action = JObject.Parse("""{ "type": "play_animation", "target": "Intro" }""");
        var asset = new UIScreenAsset();
        asset.Load(EnvelopeWith(action));

        Assert.Equal(UIScreenActionType.PlayAnimation, asset.UICommands[0].Actions[0].Type);
        Assert.Equal("Intro", asset.UICommands[0].Actions[0].Target);
        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out var document));
        Assert.True(JToken.DeepEquals(action, document["ui_commands"]![0]!["actions"]![0]));
    }

    [Fact]
    public void LoadingAgain_ForgetsThePreviousAnimationsAndInputCommands()
    {
        var asset = new UIScreenAsset();
        asset.Load(WithIdentity(AnimationEntries));

        asset.Load(JObject.Parse(EnvelopeWithoutDesignTimeData));

        Assert.Empty(asset.UIAnimations);
        Assert.Empty(asset.InputCommands);
    }

    [Fact]
    public void HidingTheMarkersWhileBlocked_IsFalseWithoutTheKey_RoundTripsWhenTrue_AndIsNotWrittenWhenFalse()
    {
        var without = new UIScreenAsset();
        without.Load(WithIdentity("{}"));
        Assert.False(without.HideFocusMarkersWhileBlocked);
        Assert.True(EditorAssetJsonSerializer.TrySerialize(without, out var withoutDocument));
        Assert.False(withoutDocument.ContainsKey("hide_focus_markers_while_blocked"));

        var with = new UIScreenAsset();
        with.Load(WithIdentity("""{ "hide_focus_markers_while_blocked": true }"""));
        Assert.True(with.HideFocusMarkersWhileBlocked);
        Assert.True(EditorAssetJsonSerializer.TrySerialize(with, out var withDocument));
        Assert.True(withDocument["hide_focus_markers_while_blocked"]!.Value<bool>());

        var off = new UIScreenAsset();
        off.Load(WithIdentity("""{ "hide_focus_markers_while_blocked": false }"""));
        Assert.True(EditorAssetJsonSerializer.TrySerialize(off, out var offDocument));
        Assert.False(offDocument.ContainsKey("hide_focus_markers_while_blocked"));
    }

    [Theory]
    [InlineData("""{ "hide_focus_markers_while_blocked": "true" }""")]
    [InlineData("""{ "hide_focus_markers_while_blocked": 1 }""")]
    public void AHideFocusMarkersKeyThatIsNotABoolean_IsReported_AndLoadsFalse(string json)
    {
        var loaded = new UIScreenAsset();
        loaded.Load(WithIdentity(json));

        Assert.False(loaded.HideFocusMarkersWhileBlocked);
        Assert.Contains(loaded.CommandFormatErrors, error => error.Contains("'hide_focus_markers_while_blocked' must be a boolean", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("vertical", UIScreenNavigationDirections.Vertical)]
    [InlineData("horizontal", UIScreenNavigationDirections.Horizontal)]
    public void NavigationDirections_RoundTrip(string name, UIScreenNavigationDirections expected)
    {
        var loaded = new UIScreenAsset();
        loaded.Load(WithIdentity($$"""{ "navigation_directions": "{{name}}" }"""));

        Assert.Empty(loaded.CommandFormatErrors);
        Assert.Equal(expected, loaded.NavigationDirections);
        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));
        Assert.Equal(name, document["navigation_directions"]!.Value<string>());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "navigation_directions": "all" }""")]
    public void AllDirections_AreTheDefault_AndAreNotWritten(string json)
    {
        var loaded = new UIScreenAsset();
        loaded.Load(WithIdentity(json));

        Assert.Empty(loaded.CommandFormatErrors);
        Assert.Equal(UIScreenNavigationDirections.All, loaded.NavigationDirections);
        Assert.True(EditorAssetJsonSerializer.TrySerialize(loaded, out var document));
        Assert.False(document.ContainsKey("navigation_directions"));
    }

    [Theory]
    [InlineData("""{ "navigation_directions": "Vertical" }""", "'navigation_directions' is 'Vertical'")]
    [InlineData("""{ "navigation_directions": "diagonal" }""", "'navigation_directions' is 'diagonal'")]
    [InlineData("""{ "navigation_directions": 1 }""", "'navigation_directions' must be a string")]
    public void AMalformedNavigationDirections_IsReported_AndLoadsAll(string json, string expected)
    {
        var loaded = new UIScreenAsset();
        loaded.Load(WithIdentity(json));

        Assert.Equal(UIScreenNavigationDirections.All, loaded.NavigationDirections);
        Assert.Contains(loaded.CommandFormatErrors, error => error.Contains(expected, StringComparison.Ordinal));
    }

    private static JObject EnvelopeWith(JObject action)
    {
        var envelope = WithIdentity("{}");
        envelope["ui_commands"] = new JArray(new JObject { ["name"] = "Later", ["actions"] = new JArray(action) });
        return envelope;
    }

    // ObjectBase.Load requires both keys.
    private static JObject WithIdentity(string json)
    {
        var envelope = JObject.Parse(json);
        envelope["id"] = "3f2b9e5c-9a1d-4f0b-9c3a-6d7e8f901234";
        envelope["name"] = "MainMenu";
        return envelope;
    }
}
