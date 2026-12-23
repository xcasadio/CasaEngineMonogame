using CasaEngine.Editor.Runtime;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The "Grid" button of the main world viewport and its <c>viewport.show_grid</c> preference
/// (docs/tasks/editor-camera-scale-tasks.md, P5 and P7): the main view hides its grid on request, the previews
/// always draw theirs.
/// </summary>
public sealed class GridVisibilityTests
{
    // ---- The rule of the view ----

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    [InlineData(false, false, true)]
    public void ShouldDrawGrid_IsFalse_OnlyForTheMainViewWithTheButtonOff(bool showGizmoToolbar, bool showGrid, bool expected)
    {
        Assert.Equal(expected, GridViewRules.ShouldDrawGrid(showGizmoToolbar, showGrid));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ShouldDrawAxis_IsFalse_OnlyDuringPlay(bool isPlayModeActive, bool expected)
    {
        Assert.Equal(expected, GridViewRules.ShouldDrawAxis(isPlayModeActive));
    }

    // ---- The preference ----

    [Fact]
    public void ThePreference_IsOnByDefault()
    {
        Assert.True(EditorPreferences.Default.Viewport.ShowGrid);
        Assert.True(EditorPreferencesSerializer.TryRead(string.Empty, null, out var read));
        Assert.True(read.Viewport.ShowGrid);
    }

    [Fact]
    public void ThePreference_IsWrittenAndRead()
    {
        var off = new EditorPreferences { Viewport = new ViewportPreferences { ShowGrid = false } };

        string json = EditorPreferencesSerializer.Write(off);

        Assert.Contains("\"show_grid\": false", json);
        Assert.True(EditorPreferencesSerializer.TryRead(json, null, out var read));
        Assert.False(read.Viewport.ShowGrid);
        Assert.Equal(off, read);
    }

    [Fact]
    public void ThePreference_KeepsItsDefault_WhenTheKeyIsMissing_AndWarnsWhenItIsMistyped()
    {
        var warnings = new List<string>();

        Assert.True(EditorPreferencesSerializer.TryRead("{ \"viewport\": { \"show_hidden_entities\": false } }", warnings.Add, out var missing));
        Assert.True(missing.Viewport.ShowGrid);
        Assert.False(missing.Viewport.ShowHiddenEntities);
        Assert.Empty(warnings);

        Assert.True(EditorPreferencesSerializer.TryRead("{ \"viewport\": { \"show_grid\": \"no\" } }", warnings.Add, out var mistyped));
        Assert.True(mistyped.Viewport.ShowGrid);
        Assert.Single(warnings);
    }

    [Fact]
    public void ThePreference_SurvivesTheClamp_AndDoesNotTouchTheHiddenEntitiesSetting()
    {
        var off = new EditorPreferences { Viewport = new ViewportPreferences { ShowGrid = false } };

        EditorPreferences clamped = off.Clamp();

        Assert.False(clamped.Viewport.ShowGrid);
        Assert.True(clamped.Viewport.ShowHiddenEntities);
    }
}
