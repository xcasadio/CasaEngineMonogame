using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>The screen of the edges of PixelUiSample, whose parameter chooses how it arrives.</summary>
public sealed partial class DataDrivenScreenParametersTests
{
    [Fact]
    public void TheEdgesScreenOfTheSample_IsShownBeforeTheFirstFrame_OnlyWhenItsParameterSaysSo()
    {
        var animated = BuildSampleEdges(null);
        var still = BuildSampleEdges(new Dictionary<string, string> { ["arrival"] = "still" });

        // No frame has run: each command has set the state the screen starts from.
        Assert.Equal((0f, 1f), (Element(animated, "Corners").Opacity, Element(still, "Corners").Opacity));
        Assert.Equal((Visibility.Visible, Visibility.Hidden), (Element(animated, "lblAnimated").Visibility, Element(animated, "lblStill").Visibility));
        Assert.Equal((Visibility.Hidden, Visibility.Visible), (Element(still, "lblAnimated").Visibility, Element(still, "lblStill").Visibility));

        Show(still);
        Assert.Equal(1f, Element(still, "Corners").Opacity);
        Close(still);

        Show(animated);
        Frames(60);
        Assert.Equal(1f, Element(animated, "Corners").Opacity);
        Click(animated, "btnAgain");
        Assert.Equal("open:Edges arrival=still", Assert.Single(_calls));
    }

    private DataDrivenScreen BuildSampleEdges(IReadOnlyDictionary<string, string>? parameters)
    {
        string path = Path.Combine(FindRepositoryRoot(), "Projects", "PixelUiSample", "Screens", "edges.uiscreen");
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(File.ReadAllText(path)));
        _targets["Edges"] = asset;
        var screen = new DataDrivenScreen(asset, path, Context(_players.Service), parameters);
        _windows[screen] = screen.BuildWindow(_desktop);
        return screen;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("CasaEngine repository root was not found.");
    }
}
