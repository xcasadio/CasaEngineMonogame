using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices.ScreenEditor.Preview;
using CasaEngine.EditorServices.ScreenEditor.Xaml;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.ScreenEditor;

/// <summary>
/// The <c>parameters</c> of a screen in the preview of the screen editor (ADR-0413, <see cref="UIScreenPreviewParameters"/>), on a
/// headless desktop.
/// </summary>
public sealed class UIScreenPreviewParametersTests : IDisposable
{
    private const string Xaml = """
        <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="0" Top="0" Width="320" Height="200" WindowStyle="None">
          <StackPanel Orientation="Vertical">
            <TextBlock Name="title1" Text="First" />
            <TextBlock Name="title2" Text="Second" />
            <TextBlock Name="late" Text="Late" />
          </StackPanel>
        </Window>
        """;

    private const string Player = """
        { "name": "player", "default": "one", "options": [ { "value": "one", "markers": [ "title1" ] }, { "value": "two", "markers": [ "title2" ] } ] }
        """;

    private const string Arrival = """
        { "name": "arrival", "default": "back", "options": [ { "value": "back" }, { "value": "first", "markers": [ "late" ] } ] }
        """;

    private readonly string _root = Directory.CreateTempSubdirectory("ui-screen-preview-parameters-").FullName;
    private readonly string _assetPath;

    public UIScreenPreviewParametersTests()
    {
        _assetPath = Path.Combine(_root, "menu.uiscreen");
        File.WriteAllText(Path.Combine(_root, "menu.xaml"), Xaml);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void ThePreview_StartsWithTheDefaults_AndShowsTheElementsOfTheChosenValue()
    {
        var panel = Load(Player, Arrival);
        Assert.Equal("First", Shown(panel));
        Assert.Equal(new[] { "one", "back" }, Labels(panel));

        Press(panel, 0);
        Assert.Equal("Second", Shown(panel));
        Press(panel, 1);
        Assert.Equal("Second Late", Shown(panel));
        Assert.Equal(new[] { "two", "first" }, Labels(panel));

        Press(panel, 0);
        Assert.Equal("First Late", Shown(panel));
    }

    [Fact]
    public void AChoice_ChangesNeitherTheDocumentNorTheAsset()
    {
        var panel = Load(Player);
        var serializer = new UIScreenXamlSerializer();
        string before = serializer.Serialize(panel.CurrentDocument!);

        Press(panel, 0);

        Assert.Equal(before, serializer.Serialize(panel.CurrentDocument!));
        Assert.DoesNotContain("Visibility", before);
    }

    [Fact]
    public void AChoice_IsKeptWhenThePreviewIsRebuilt()
    {
        var panel = Load(Player);
        Press(panel, 0);

        panel.RefreshPreviewOnly();

        Assert.Equal("Second Late", Shown(panel));
        Assert.Equal(new[] { "two" }, Labels(panel));
    }

    [Fact]
    public void AScreenWithoutParameters_ShowsNoChoice()
    {
        var panel = Load();

        Assert.Empty(panel.ParameterButtonsForTests);
        Assert.Equal("First Second Late", Shown(panel));
    }

    [Fact]
    public void AMarkerTheScreenDoesNotHave_IsReported()
    {
        var panel = Load(Player.Replace("title2", "nobody"));

        Assert.Contains("Parameter 'player', value 'two': the screen has no element 'nobody'.", panel.StatusTextForTests);
        Assert.Single(panel.ParameterButtonsForTests);
    }

    // ---- Helpers ----

    private UIScreenPreviewPanel Load(params string[] parameters)
    {
        var envelope = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "menu",
            ["source_xaml_file"] = "menu.xaml",
            ["preview_resolution"] = new JObject { ["x"] = 1280, ["y"] = 720 },
            ["parameters"] = new JArray(parameters.Select(JObject.Parse)),
        };
        File.WriteAllText(_assetPath, envelope.ToString());
        var asset = new UIScreenAsset();
        asset.Load(envelope);
        asset.FileName = "menu.uiscreen";

        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 400, 300);
        desktop.Windows.Add(window);
        var panel = new UIScreenPreviewPanel(window) { VirtualResolutionSource = () => null };
        panel.LoadAsset(asset, _assetPath);
        return panel;
    }

    private static void Press(UIScreenPreviewPanel panel, int index)
        => Assert.True(panel.ParameterButtonsForTests[index].TryHandleNavigationAction(UINavigationAction.Submit));

    private static string[] Labels(UIScreenPreviewPanel panel)
        => panel.ParameterButtonsForTests.Select(button => ((MGTextBlock)button.Content).Text).ToArray();

    private static string Shown(UIScreenPreviewPanel panel)
        => string.Join(" ", TextBlocks(panel.ShownPreviewWindowForTests).Where(block => block.Visibility == Visibility.Visible).Select(block => block.Text));

    private static IEnumerable<MGTextBlock> TextBlocks(MGElement element)
    {
        if (element is MGTextBlock block)
        {
            yield return block;
        }

        foreach (var child in element.GetChildren())
        {
            foreach (var found in TextBlocks(child))
            {
                yield return found;
            }
        }
    }
}
