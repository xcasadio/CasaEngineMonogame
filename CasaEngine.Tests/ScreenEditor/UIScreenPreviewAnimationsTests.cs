using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.ScreenEditor.Preview;
using CasaEngine.EditorServices.ScreenEditor.Session;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.ScreenEditor;

/// <summary>
/// The screen editor and the <c>ui_animations</c> / <c>input_commands</c> fields of a <c>.uiscreen</c>: both are kept by
/// the open then save flow, and the preview reads, plays and resets the animations without running any command
/// (<see cref="UIScreenPreviewAnimations"/>, <see cref="UIScreenPreviewPanel"/>), on a headless desktop.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class UIScreenPreviewAnimationsTests : IDisposable
{
    private const string Xaml = """
<?xml version="1.0" encoding="utf-8"?>
<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="0" Top="0" Width="320" Height="200" WindowStyle="None">
  <StackPanel Orientation="Vertical">
    <TextBlock Name="lblTitle" Text="Menu" />
    <Button Name="btnPlain" Content="Plain" />
  </StackPanel>
</Window>
""";

    private static readonly TimeSpan TenthOfASecond = TimeSpan.FromSeconds(0.1);

    private readonly string _root = Directory.CreateTempSubdirectory("ui-screen-preview-animations-").FullName;
    private readonly string _assetPath;
    private readonly string _xamlPath;

    public UIScreenPreviewAnimationsTests()
    {
        _assetPath = Path.Combine(_root, "menu.uiscreen");
        _xamlPath = Path.Combine(_root, "menu.xaml");
        File.WriteAllText(_xamlPath, Xaml);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    // ---- Conservation by the open then save flow ----

    [Fact]
    public void AScreenWithAnimationsAndInputCommands_OpenedThenSavedByTheEditor_KeepsBothArrays()
    {
        var animations = new JArray(
            Animation("intro", FadeIn(), completedCommand: "Leave"),
            Animation("blink", Property("Opacity", "Single", "1", "0", element: "btnPlain")));
        var inputCommands = new JArray(new JObject { ["input"] = "Start", ["command"] = "Leave" });
        WriteEnvelope(animations, inputCommands);
        byte[] envelopeBefore = File.ReadAllBytes(_assetPath);
        string previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = _root;
            var session = new UIScreenEditorSession();
            session.Open(ReadAsset(), _assetPath);
            session.Document!.Root!.SetProperty("Width", "330");
            session.MarkDirty();
            session.Save();
            session.Reload();

            // The save of a screen writes its XAML only: the envelope is left as it was.
            Assert.Equal(envelopeBefore, File.ReadAllBytes(_assetPath));
            Assert.Contains("330", File.ReadAllText(_xamlPath));

            // The asset the editor holds writes both arrays back identical when the envelope itself is written.
            Assert.True(EditorAssetWriterService.TrySerializeAsset(session.CurrentAsset!, out JObject written));
            Assert.True(JToken.DeepEquals(animations, written["ui_animations"]), written.ToString());
            Assert.True(JToken.DeepEquals(inputCommands, written["input_commands"]), written.ToString());
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousProjectPath;
        }
    }

    [Fact]
    public void AScreenWithAnimationsAndInputCommands_SavedFromThePreviewPanel_KeepsItsEnvelope()
    {
        WriteEnvelope(
            new JArray(Animation("intro", FadeIn(), completedCommand: "Leave")),
            new JArray(new JObject { ["input"] = "Start", ["command"] = "Leave" }));
        byte[] envelopeBefore = File.ReadAllBytes(_assetPath);
        var panel = NewPanel(out _);

        panel.LoadAsset(ReadAsset(), _assetPath);
        panel.CurrentDocument!.Root!.SetProperty("Width", "330");

        Assert.True(panel.TrySaveDocument(out string error), error);
        Assert.Equal(envelopeBefore, File.ReadAllBytes(_assetPath));
    }

    // ---- The check used by the preview ----

    [Fact]
    public void AnAnimationOnAnElementTheXamlDoesNotHave_IsReportedByName_AndCannotBePlayed()
    {
        WriteEnvelope(new JArray(
            Animation("intro", FadeIn()),
            Animation("outro", Property("Opacity", "Single", "1", "0", element: "lblMissing"))));
        var panel = NewPanel(out _);

        panel.LoadAsset(ReadAsset(), _assetPath);

        var entries = panel.AnimationsForTests.Entries;
        Assert.Equal(2, entries.Count);
        Assert.True(entries[0].CanPlay);
        Assert.Null(entries[0].Error);
        Assert.False(entries[1].CanPlay);
        Assert.StartsWith("Animation 'outro': ", entries[1].Error);
        Assert.Contains("lblMissing", entries[1].Error);
        Assert.Contains("Animation 'outro': ", panel.StatusTextForTests);
        Assert.Equal((true, true), panel.AnimationControlsForTests);

        panel.SelectNextAnimationForTests();
        Assert.Equal((true, false), panel.AnimationControlsForTests);

        panel.PlaySelectedAnimationForTests();
        Assert.False(panel.AnimationsForTests.IsPlaying);
    }

    [Fact]
    public void APropertyTheElementDoesNotHave_IsReportedWithTheElementNameOfTheDocument()
    {
        WriteEnvelope(new JArray(Animation("intro", Property("TextBlock.TextProgress", "Double", "0", "1", element: "btnPlain"))));
        var panel = NewPanel(out _);

        panel.LoadAsset(ReadAsset(), _assetPath);

        var entry = Assert.Single(panel.AnimationsForTests.Entries);
        Assert.Equal(
            "Animation 'intro': root animates 'TextBlock.TextProgress', which element 'btnPlain', a MGButton, does not have.",
            entry.Error);
    }

    [Fact]
    public void AScreenWithoutAnimations_ShowsNoAnimationControls()
    {
        WriteEnvelope();
        var panel = NewPanel(out _);

        panel.LoadAsset(ReadAsset(), _assetPath);

        Assert.Empty(panel.AnimationsForTests.Entries);
        Assert.Equal((false, false), panel.AnimationControlsForTests);
    }

    // ---- Play and reset ----

    [Fact]
    public void Play_AdvancesWithTheDesktopClock_AndRunsNoCommand()
    {
        WriteEnvelope(
            new JArray(Animation("intro", FadeIn(), completedCommand: "Leave")),
            new JArray(new JObject { ["input"] = "Start", ["command"] = "Leave" }));
        var panel = NewPanel(out var desktop);
        panel.LoadAsset(ReadAsset(), _assetPath);
        var title = Title(panel);

        panel.PlaySelectedAnimationForTests();
        desktop.Animations.Update(TimeSpan.Zero);
        Advance(desktop, 5);

        Assert.True(panel.AnimationsForTests.IsPlaying);
        Assert.Equal(0.5f, title.Opacity, 0.0001f);

        Advance(desktop, 6);
        Assert.False(panel.AnimationsForTests.IsPlaying);
        Assert.Equal(1f, title.Opacity, 0.0001f);
    }

    [Fact]
    public void Reset_RebuildsThePreviewWithTheDocumentValues_AndDropsTheAnimation()
    {
        WriteEnvelope(new JArray(Animation("intro", Property("Opacity", "Single", "1", "0.2", element: "lblTitle"))));
        var panel = NewPanel(out var desktop);
        panel.LoadAsset(ReadAsset(), _assetPath);
        var formerTitle = Title(panel);
        var formerAnimation = panel.AnimationsForTests.Entries[0].Animation;

        panel.PlaySelectedAnimationForTests();
        desktop.Animations.Update(TimeSpan.Zero);
        Advance(desktop, 5);
        Assert.Equal(0.6f, formerTitle.Opacity, 0.0001f);

        panel.ResetAnimationForTests();

        var title = Title(panel);
        Assert.NotSame(formerTitle, title);
        Assert.Equal(1f, title.Opacity);
        Assert.False(formerAnimation.IsActive);
        Assert.False(panel.AnimationsForTests.IsPlaying);
        Assert.Equal(0, desktop.Animations.ActiveCount);
        Assert.Equal((true, true), panel.AnimationControlsForTests);
    }

    [Fact]
    public void ADocumentEdit_DropsThePlayingAnimation()
    {
        WriteEnvelope(new JArray(Animation("intro", FadeIn())));
        var panel = NewPanel(out var desktop);
        panel.LoadAsset(ReadAsset(), _assetPath);
        var formerAnimation = panel.AnimationsForTests.Entries[0].Animation;

        panel.PlaySelectedAnimationForTests();
        desktop.Animations.Update(TimeSpan.Zero);
        Advance(desktop, 2);
        panel.LoadDocumentDirectly(panel.CurrentDocument!);

        Assert.False(formerAnimation.IsActive);
        Assert.Equal(0, desktop.Animations.ActiveCount);
        Assert.NotSame(formerAnimation, panel.AnimationsForTests.Entries[0].Animation);
    }

    // ---- Helpers ----

    private static void Advance(MGDesktop desktop, int tenths)
    {
        for (int i = 0; i < tenths; i++)
        {
            desktop.Animations.Update(TenthOfASecond);
        }
    }

    private static MGElement Title(UIScreenPreviewPanel panel)
    {
        var document = panel.CurrentDocument!;
        var titleNode = document.Root!.Children[0].Children[0];
        Assert.Equal("lblTitle", titleNode.Name);
        return FindByText(panel.ShownPreviewWindowForTests, "Menu");
    }

    private static MGElement FindByText(MGElement element, string text)
    {
        if (element is MGTextBlock block && block.Text == text)
        {
            return block;
        }

        foreach (var child in element.GetChildren())
        {
            var found = FindByText(child, text);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    private static UIScreenPreviewPanel NewPanel(out MGDesktop desktop)
    {
        (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 400, 300);
        desktop.Windows.Add(window);
        return new UIScreenPreviewPanel(window) { VirtualResolutionSource = () => null };
    }

    private UIScreenAsset ReadAsset()
    {
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(File.ReadAllText(_assetPath)));
        asset.FileName = "menu.uiscreen";
        return asset;
    }

    private void WriteEnvelope(JArray animations = null, JArray inputCommands = null)
    {
        var envelope = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "menu",
            ["source_xaml_file"] = "menu.xaml",
            ["theme_name"] = "",
            ["preview_resolution"] = new JObject { ["x"] = 1280, ["y"] = 720 },
            ["resource_files"] = new JArray(),
            ["ui_commands"] = new JArray(new JObject
            {
                ["name"] = "Leave",
                ["actions"] = new JArray(new JObject { ["type"] = "quit" }),
            }),
        };

        if (animations != null)
        {
            envelope["ui_animations"] = animations;
        }

        if (inputCommands != null)
        {
            envelope["input_commands"] = inputCommands;
        }

        File.WriteAllText(_assetPath, envelope.ToString());
    }

    private static JObject Animation(string name, JObject root, string completedCommand = null)
    {
        var animation = new JObject { ["name"] = name, ["animation"] = new JObject { ["version"] = 1, ["root"] = root } };
        if (completedCommand != null)
        {
            animation["completed_command"] = completedCommand;
        }

        return animation;
    }

    private static JObject Property(string path, string valueType, string from, string to, string duration = "00:00:01", string element = null)
    {
        var node = new JObject
        {
            ["kind"] = "Property",
            ["path"] = path,
            ["valueType"] = valueType,
            ["duration"] = duration,
            ["from"] = from,
            ["to"] = to,
        };

        if (element != null)
        {
            node["element"] = element;
        }

        return node;
    }

    private static JObject FadeIn() => Property("Opacity", "Single", "0", "1", element: "lblTitle");
}
