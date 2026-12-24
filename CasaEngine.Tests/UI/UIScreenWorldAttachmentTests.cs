using CasaEngine.EditorServices;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using MGUI.Shared.Assets;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>
/// The <c>world_attachments</c> field of a screen envelope (ADR-0435): read, written back, and checked when the screen is
/// loaded, on a headless desktop.
/// </summary>
public sealed class UIScreenWorldAttachmentTests : IDisposable
{
    private const string Badge = """<TextBlock Name="badge" Text="12" Visibility="Hidden" />""";

    private readonly string _root = Directory.CreateTempSubdirectory("world-attachments-").FullName;
    private readonly string _envelopePath;
    private readonly List<FakeVideo> _videos = new();
    private readonly MGDesktop _desktop;

    public UIScreenWorldAttachmentTests()
    {
        _envelopePath = Path.Combine(_root, "hud.uiscreen");
        var inner = HeadlessUiTestHarness.NewDesktop().Runtime.AssetProvider;
        (_desktop, _) = HeadlessUiTestHarness.NewDesktop(1024, 768, new VideoProvider(inner, _videos));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void AnEntryWithOnlyAnElement_TakesTheDefaults()
    {
        var asset = Read("""[{ "element": "badge" }]""");

        var attachment = Assert.Single(asset.WorldAttachments);
        Assert.Equal("badge", attachment.Element);
        Assert.Equal(UIWorldAttachmentSettings.Default, attachment.Settings);
        Assert.Equal(new Vector2(0.5f), attachment.PreviewPoint);
        Assert.Empty(asset.WorldAttachmentFormatErrors);
        Assert.Empty(asset.WorldAttachmentPreviewErrors);
    }

    [Fact]
    public void EveryField_RoundTrips()
    {
        const string entries = """
            [
              {
                "element": "badge",
                "pivot": [0.5, 1.0],
                "offset": [0.0, -4.5],
                "bounds": { "mode": "clamp", "left": 8.0, "top": 6.0, "right": 4.0, "bottom": 2.0 },
                "when_target_lost": "keep",
                "preview_point": [0.25, 0.75]
              },
              { "element": "marker", "bounds": { "mode": "hide" } },
              { "element": "plain" }
            ]
            """;

        var asset = Read(entries);

        Assert.Empty(asset.WorldAttachmentFormatErrors);
        Assert.Equal(
            new UIWorldAttachmentSettings(new Vector2(0.5f, 1f), new Vector2(0f, -4.5f), UIWorldAttachmentBoundsMode.Clamp,
                new UIWorldAttachmentMargins(8f, 6f, 4f, 2f), UIWorldTargetLostMode.Keep),
            asset.WorldAttachments[0].Settings);
        Assert.Equal(new Vector2(0.25f, 0.75f), asset.WorldAttachments[0].PreviewPoint);
        Assert.Equal(UIWorldAttachmentBoundsMode.Hide, asset.WorldAttachments[1].Settings.BoundsMode);

        var written = Write(asset)["world_attachments"];
        Assert.True(JToken.DeepEquals(JArray.Parse(entries), written), written?.ToString());
    }

    [Fact]
    public void AnEnvelopeWithoutTheField_IsWrittenBackIdentical()
    {
        var asset = new UIScreenAsset();
        asset.Load(Envelope(null));
        var before = Write(asset);

        Assert.False(before.ContainsKey("world_attachments"));

        var again = new UIScreenAsset();
        again.Load(before);
        Assert.Equal(before.ToString(), Write(again).ToString());
    }

    [Fact]
    public void ReadingAgain_ForgetsTheEntriesOfTheFirstRead()
    {
        var asset = Read("""[{ "element": "badge", "pivot": 3 }]""");

        asset.Load(Envelope(null));

        Assert.Empty(asset.WorldAttachments);
        Assert.Empty(asset.WorldAttachmentFormatErrors);
    }

    [Theory]
    [InlineData("""{ "element": "badge" }""", "must be an array")]
    [InlineData("""["badge"]""", "world_attachments[0] must be an object")]
    [InlineData("""[{ }]""", "world_attachments[0].element")]
    [InlineData("""[{ "element": "" }]""", "world_attachments[0].element")]
    [InlineData("""[{ "element": 4 }]""", "world_attachments[0].element must be a string")]
    [InlineData("""[{ "element": "badge" }, { "element": "badge" }]""", "world_attachments[1].element names 'badge' a second time")]
    [InlineData("""[{ "element": "badge", "pivot": [0.5, 1.5] }]""", "world_attachments[0].pivot")]
    [InlineData("""[{ "element": "badge", "pivot": [0.5] }]""", "world_attachments[0].pivot")]
    [InlineData("""[{ "element": "badge", "pivot": "center" }]""", "world_attachments[0].pivot")]
    [InlineData("""[{ "element": "badge", "offset": [1, "2"] }]""", "world_attachments[0].offset")]
    [InlineData("""[{ "element": "badge", "bounds": "clamp" }]""", "world_attachments[0].bounds must be an object")]
    [InlineData("""[{ "element": "badge", "bounds": { "mode": "wrap" } }]""", "'wrap'")]
    [InlineData("""[{ "element": "badge", "bounds": { "mode": "clamp", "left": -1 } }]""", "world_attachments[0].bounds.left")]
    [InlineData("""[{ "element": "badge", "bounds": { "mode": "clamp", "top": "8" } }]""", "world_attachments[0].bounds.top")]
    [InlineData("""[{ "element": "badge", "when_target_lost": "stay" }]""", "'stay'")]
    [InlineData("""[{ "element": "badge", "when_target_lost": true }]""", "world_attachments[0].when_target_lost must be a string")]
    public void AMalformedField_RefusesTheScreen_AndNamesTheEnvelope(string entries, string expected)
    {
        string message = LoadFails(Badge, entries);

        Assert.Contains(_envelopePath, message);
        Assert.Contains(expected, message);
    }

    [Theory]
    [InlineData("""<TextBlock Name="other" Text="12" />""", "badge", "does not declare")]
    [InlineData("""<TextBlock Name="badge" Text="12" />""", "badge", "Visible")]
    [InlineData("""<TextBlock Name="badge" Text="12" Visibility="Collapsed" />""", "badge", "Collapsed")]
    [InlineData("""<TextBlock Name="badge" Text="12" />""", "root", "a window")]
    [InlineData("""<TextBlock Name="badge" Text="12" Visibility="Hidden" ExitEffect="Fade" />""", "badge", "enter or exit effect")]
    [InlineData("""<TextBlock Name="badge" Text="12" Visibility="Hidden" EnterEffect="Scale" />""", "badge", "enter or exit effect")]
    [InlineData("""<TextBlock Name="badge" Text="12" Visibility="Hidden"><TextBlock.Transitions><Transition Property="RenderTransform.Translation" Duration="0.2" /></TextBlock.Transitions></TextBlock>""", "badge", "transition")]
    [InlineData("""<TextBlock Name="badge" Text="12" Visibility="Hidden"><TextBlock.VisualStates><VisualStateDefinition Name="Hover"><Setter Property="RenderTransform.Translation" Value="4,0" /></VisualStateDefinition></TextBlock.VisualStates></TextBlock>""", "badge", "'Hover'")]
    public void AnElementThatCannotBeAttached_RefusesTheScreen_AndIsNamed(string content, string element, string expected)
    {
        string message = LoadFails(content, $$"""[{ "element": "{{element}}" }]""");

        Assert.Contains(_envelopePath, message);
        Assert.Contains($"'{element}'", message);
        Assert.Contains(expected, message);
    }

    [Fact]
    public void AnAttachedElementInsideAnother_RefusesTheScreen_AndNamesBoth()
    {
        string message = LoadFails(
            """<StackPanel Name="group" Visibility="Hidden"><TextBlock Name="badge" Text="12" Visibility="Hidden" /></StackPanel>""",
            """[{ "element": "badge" }, { "element": "group" }]""");

        Assert.Contains("'badge'", message);
        Assert.Contains("'group'", message);
    }

    [Fact]
    public void EffectsOnAChild_AndOtherEffectsOnTheElement_AreAccepted()
    {
        const string content = """
            <StackPanel Name="badge" Visibility="Hidden">
              <StackPanel.Transitions><Transition Property="Opacity" Duration="0.2" /></StackPanel.Transitions>
              <TextBlock Name="child" Text="12" ExitEffect="Fade">
                <TextBlock.Transitions><Transition Property="RenderTransform.Translation" Duration="0.2" /></TextBlock.Transitions>
              </TextBlock>
            </StackPanel>
            """;

        Assert.NotNull(BuildCodeScreen(content, """[{ "element": "badge" }]"""));
    }

    [Theory]
    [InlineData("""{ "element": "badge", "preview_point": [2, 0] }""")]
    [InlineData("""{ "element": "badge", "preview_point": "center" }""")]
    public void AMalformedPreviewPoint_LoadsInTheGame_AndIsReportedApart(string entry)
    {
        var asset = Read($"[{entry}]");

        Assert.NotNull(BuildCodeScreen(Badge, $"[{entry}]"));
        Assert.Empty(asset.WorldAttachmentFormatErrors);
        Assert.Contains("world_attachments[0].preview_point", Assert.Single(asset.WorldAttachmentPreviewErrors));
        Assert.Equal(new Vector2(0.5f), asset.WorldAttachments[0].PreviewPoint);
    }

    /// <summary>A screen written in C# never read the command fields, and still does not refuse their errors.</summary>
    [Fact]
    public void ACodeScreen_WithAnErrorInAnotherField_LoadsAsBefore()
    {
        var envelope = Envelope("""[{ "element": "badge" }]""");
        envelope["ui_commands"] = "not an array";

        var screen = BuildCodeScreen(Badge, envelope, out var asset);

        Assert.NotEmpty(asset.CommandFormatErrors);
        Assert.NotNull(screen);
    }

    [Fact]
    public void ARefusedElement_GivesBackTheVideosOfTheScreen()
    {
        LoadFails("""<StackPanel><Video Name="vid" SourceName="clip" /><TextBlock Name="badge" Text="12" /></StackPanel>""",
            """[{ "element": "badge" }]""");

        Assert.True(Assert.Single(_videos).IsDisposed);
    }

    [Fact]
    public void AFormatError_BuildsNoVideo()
    {
        LoadFails("""<StackPanel><Video Name="vid" SourceName="clip" /><TextBlock Name="badge" Text="12" Visibility="Hidden" /></StackPanel>""",
            """[{ "element": "badge", "pivot": 1 }]""");

        Assert.Empty(_videos);
    }

    [Fact]
    public void ANamedAnimation_ThatMovesAnAttachedElement_IsRefused()
    {
        var envelope = Envelope("""[{ "element": "badge" }]""");
        envelope["ui_animations"] = new JArray(Slide("badge"));

        string message = Assert.Throws<InvalidOperationException>(() => BuildDataDrivenScreen(Badge, envelope)).Message;

        Assert.Contains(_envelopePath, message);
        Assert.Contains("'slide'", message);
        Assert.Contains("'badge'", message);
    }

    [Fact]
    public void ANamedAnimation_ThatMovesAChild_OrFadesTheElement_IsAccepted()
    {
        const string content = """<StackPanel Name="badge" Visibility="Hidden"><TextBlock Name="child" Text="12" /></StackPanel>""";
        var envelope = Envelope("""[{ "element": "badge" }]""");
        envelope["ui_animations"] = new JArray(Slide("child"), Fade("badge"));

        Assert.NotNull(BuildDataDrivenScreen(content, envelope));
    }

    [Theory]
    [InlineData("RenderTransform.Translation")]
    [InlineData("rendertransform.translation")]
    public void AnAnimateAction_ThatMovesAnAttachedElement_IsRefused(string property)
    {
        var envelope = Envelope("""[{ "element": "badge" }]""");
        envelope["ui_commands"] = new JArray(Animate("badge", property, new JArray(4, 0)));

        string message = Assert.Throws<InvalidOperationException>(() => BuildDataDrivenScreen(Badge, envelope)).Message;

        Assert.Contains(_envelopePath, message);
        Assert.Contains("'badge'", message);
        Assert.Contains("attached to the world", message);
    }

    [Fact]
    public void AnAnimateAction_OnAChild_OrOnTheOpacity_IsAccepted()
    {
        const string content = """<StackPanel Name="badge" Visibility="Hidden"><TextBlock Name="child" Text="12" /></StackPanel>""";
        var envelope = Envelope("""[{ "element": "badge" }]""");
        envelope["ui_commands"] = new JArray(
            Animate("child", "RenderTransform.Translation", new JArray(4, 0)),
            Animate("badge", "Opacity", 1));

        Assert.NotNull(BuildDataDrivenScreen(content, envelope));
    }

    private static JObject Animate(string target, string property, JToken to) => new()
    {
        ["name"] = $"Move {target} {property}",
        ["actions"] = new JArray(new JObject
        {
            ["type"] = "animate", ["target"] = target, ["property"] = property, ["to"] = to, ["duration_seconds"] = 1,
        }),
    };

    private static JObject Slide(string element) => Animation("slide", "RenderTransform.Translation", "Vector2", "-20,0", "0,0", element);

    private static JObject Fade(string element) => Animation("fade", "Opacity", "Single", "0", "1", element);

    private static JObject Animation(string name, string path, string valueType, string from, string to, string element) => new()
    {
        ["name"] = name,
        ["animation"] = new JObject
        {
            ["version"] = 1,
            ["root"] = new JObject
            {
                ["kind"] = "Property", ["path"] = path, ["valueType"] = valueType, ["duration"] = "00:00:01",
                ["from"] = from, ["to"] = to, ["element"] = element,
            },
        },
    };

    private static JObject Envelope(string? entries)
    {
        var envelope = new JObject
        {
            ["id"] = "3f2b9e5c-9a1d-4f0b-9c3a-6d7e8f901234",
            ["name"] = "hud",
            ["source_xaml_file"] = "hud.xaml",
        };

        if (entries != null)
        {
            envelope["world_attachments"] = JToken.Parse(entries);
        }

        return envelope;
    }

    private static UIScreenAsset Read(string entries)
    {
        var asset = new UIScreenAsset();
        asset.Load(Envelope(entries));
        return asset;
    }

    private static JObject Write(UIScreenAsset asset)
    {
        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out var document));
        return document;
    }

    private string LoadFails(string content, string entries)
        => Assert.Throws<InvalidOperationException>(() => BuildCodeScreen(content, entries)).Message;

    private CodeScreen BuildCodeScreen(string content, string entries) => BuildCodeScreen(content, Envelope(entries), out _);

    private CodeScreen BuildCodeScreen(string content, JObject envelope, out UIScreenAsset asset)
    {
        asset = LoadAsset(content, envelope);
        var screen = new CodeScreen(asset, _envelopePath);
        _desktop.Windows.Add(screen.BuildWindow(_desktop));
        return screen;
    }

    private DataDrivenScreen BuildDataDrivenScreen(string content, JObject envelope)
    {
        var context = new UIScreenActionContext
        {
            ScreenExists = _ => false,
            WorldExists = _ => false,
            AcquireSound = _ => throw new NotSupportedException(),
            IsTopScreen = _ => true,
            OpenScreen = _ => { },
            CloseScreen = _ => { },
            ChangeWorld = _ => { },
            PlaySound = _ => { },
            Quit = () => { },
            StartFade = _ => { },
            IsFadeRunning = () => false,
            HasUIInputMapping = true,
        };

        var screen = new DataDrivenScreen(LoadAsset(content, envelope), _envelopePath, context);
        _desktop.Windows.Add(screen.BuildWindow(_desktop));
        return screen;
    }

    private UIScreenAsset LoadAsset(string content, JObject envelope)
    {
        File.WriteAllText(Path.Combine(_root, "hud.xaml"), $"""
            <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Name="root" Left="0" Top="0" Width="320" Height="200">
            {content}
            </Window>
            """);

        var asset = new UIScreenAsset();
        asset.Load(envelope);
        return asset;
    }

    private sealed class CodeScreen(UIScreenAsset asset, string path) : XamlUIScreenBase(asset, path)
    {
        public override UILayer Layer => UILayer.HUD;

        protected override void OnWindowLoaded(MGWindow window)
        {
        }
    }

    private sealed class VideoProvider(IUIAssetProvider inner, List<FakeVideo> videos) : IUIAssetProvider
    {
        public IUIImageResource LoadImage(string assetName) => inner.LoadImage(assetName);

        public bool TryLoadImage(string assetName, out IUIImageResource image) => inner.TryLoadImage(assetName, out image);

        public bool TryCreateVideo(string name, out IUIVideo video)
        {
            var created = new FakeVideo();
            videos.Add(created);
            video = created;
            return true;
        }
    }

    private sealed class FakeVideo : IUIVideo
    {
        public bool IsDisposed { get; private set; }

        public IUIImageResource CurrentImage => null!;

        public Rectangle? CurrentSourceRect => null;

        public bool IsEnded => false;

        public void Advance(TimeSpan elapsed)
        {
        }

        public void Restart()
        {
        }

        public void Dispose() => IsDisposed = true;
    }
}
