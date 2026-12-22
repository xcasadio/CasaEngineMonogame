using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The dissolve of a bound meshes element in the Inspector of a <c>.vfx</c> (ADR-0359): its noise size, its tracks added, edited,
/// undone and redone through the history, an edge colour typed above 1, and the effect saved and opened again.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectDissolveInspectorTests : IDisposable
{
    private const string HistoryId = "visual-effect-dissolve-inspector-tests";
    private const string Binding = "elements/element0/binding";
    private const string Tracks = "elements/element0/tracks";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.VisualEffect, HistoryId);

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-vfx-dissolve-" + Guid.NewGuid().ToString("N"));

    public VisualEffectDissolveInspectorTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        if (Directory.Exists(_projectDirectory))
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
    }

    private string FilePath => Path.Combine(_projectDirectory, "dissolve.vfx");

    private VisualEffectAssetInspectorPanel Open(VisualEffectAsset? asset = null)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 900);
        desktop.Windows.Add(window);

        if (asset == null)
        {
            asset = new VisualEffectAsset { Name = "dissolve", DurationSeconds = 1.0 };
            asset.Elements.Add(new VisualEffectBoundMeshesElement { Name = "body", Target = "Hero" });
        }

        var panel = new VisualEffectAssetInspectorPanel(window, null, null);
        panel.SetHistoryContextId(HistoryId);
        _ = panel.CreateInspectorContent();
        panel.LoadAsset(asset, FilePath);
        return panel;
    }

    private static VisualEffectBoundMeshesElement Bound(VisualEffectAssetInspectorPanel panel)
        => Assert.IsType<VisualEffectBoundMeshesElement>(panel.Asset!.Elements[0]);

    [Fact]
    public void TheNoiseSize_IsARowOfTheBinding_EditedThroughTheHistory()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        IInspectorProperty<float> cells = InspectorAdoptionAssert.Property<float>(panel.Inspector!, Binding + "/dissolve_noise_cells");
        Assert.Equal(SkinnedDissolve.DefaultNoiseCells, cells.GetValue());

        Assert.True(cells.TrySetValue(12.5f));
        Assert.Equal(12.5f, Bound(panel).DissolveNoiseCells);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(SkinnedDissolve.DefaultNoiseCells, Bound(panel).DissolveNoiseCells);
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(12.5f, Bound(panel).DissolveNoiseCells);
    }

    [Fact]
    public void TheDissolveTracks_AreAdded_EditedUndoneAndRedone()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Assert.True(panel.AddTrack(0, VisualEffectProperty.DissolveAmount));
        Assert.True(panel.AddTrack(0, VisualEffectProperty.DissolveEdgeColor));
        Assert.True(panel.AddTrack(0, VisualEffectProperty.DissolveEdgeWidth));
        panel.FlushPendingRefresh();

        IInspectorProperty<float> amount = InspectorAdoptionAssert.Property<float>(panel.Inspector!, Tracks + "/track_dissolve_amount/key0/value");
        Assert.Equal(0f, amount.GetValue());
        Assert.Equal(0.09f, InspectorAdoptionAssert.Property<float>(panel.Inspector!, Tracks + "/track_dissolve_edge_width/key0/value").GetValue());
        Assert.Equal(new Vector3(1f, 0.43f, 0.2f), InspectorAdoptionAssert.Property<Vector3>(panel.Inspector!, Tracks + "/track_dissolve_edge_color/key0/value").GetValue());

        Assert.True(amount.TrySetValue(0.5f));
        Assert.Equal(0.5f, Bound(panel).FindTrack(VisualEffectProperty.DissolveAmount)!.Keys[0].Value.X);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(0f, Bound(panel).FindTrack(VisualEffectProperty.DissolveAmount)!.Keys[0].Value.X);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Null(Bound(panel).FindTrack(VisualEffectProperty.DissolveEdgeWidth));
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.NotNull(Bound(panel).FindTrack(VisualEffectProperty.DissolveEdgeWidth));
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(0.5f, Bound(panel).FindTrack(VisualEffectProperty.DissolveAmount)!.Keys[0].Value.X);
    }

    [Fact]
    public void AnEdgeColourAboveOne_IsTypedAsNumbers_ForTheEdgeTrackOnly()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Assert.True(panel.AddTrack(0, VisualEffectProperty.DissolveEdgeColor));
        Assert.True(panel.AddTrack(0, VisualEffectProperty.TintColor));
        panel.FlushPendingRefresh();

        IInspectorProperty<Vector3> components = InspectorAdoptionAssert.Property<Vector3>(panel.Inspector!, Tracks + "/track_dissolve_edge_color/key0/value_components");
        Assert.True(components.TrySetValue(new Vector3(3f, 1.2f, 0.5f)));
        Assert.Equal(new Vector4(3f, 1.2f, 0.5f, 0f), Bound(panel).FindTrack(VisualEffectProperty.DissolveEdgeColor)!.Keys[0].Value);
        Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, Tracks + "/track_tint_color/key0/value_components"));
        Assert.True(panel.Asset!.Validate().IsValid, string.Join("; ", panel.Asset.Validate().Errors));
    }

    [Fact]
    public void ADissolve_IsSavedAndOpenedAgain()
    {
        VisualEffectAsset saved;
        using (VisualEffectAssetInspectorPanel panel = Open())
        {
            Assert.True(panel.AddTrack(0, VisualEffectProperty.DissolveAmount));
            Assert.True(panel.AddTrack(0, VisualEffectProperty.DissolveEdgeColor));
            panel.FlushPendingRefresh();
            Assert.True(InspectorAdoptionAssert.Property<float>(panel.Inspector!, Binding + "/dissolve_noise_cells").TrySetValue(4f));
            Assert.True(InspectorAdoptionAssert.Property<Vector3>(panel.Inspector!, Tracks + "/track_dissolve_edge_color/key0/value_components").TrySetValue(new Vector3(2f, 0.5f, 0f)));
            Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
            saved = panel.Asset!;
        }

        Assert.True(VisualEffectAssetInspectorPanel.TryLoadAsset(FilePath, out VisualEffectAsset? reopened, out string loadError), loadError);
        Assert.Equal(VisualEffectAsset.CurrentVersion, reopened!.Version);
        VisualEffectBoundMeshesElement bound = Assert.IsType<VisualEffectBoundMeshesElement>(Assert.Single(reopened.Elements));
        Assert.Equal(4f, bound.DissolveNoiseCells);
        Assert.Equal(new Vector4(2f, 0.5f, 0f, 0f), bound.FindTrack(VisualEffectProperty.DissolveEdgeColor)!.Keys[0].Value);
        Assert.Equal(0f, bound.FindTrack(VisualEffectProperty.DissolveAmount)!.Keys[0].Value.X);
        Assert.Contains("\"version\": 8", File.ReadAllText(FilePath), StringComparison.Ordinal);

        using VisualEffectAssetInspectorPanel again = Open(reopened);
        Assert.Equal(4f, InspectorAdoptionAssert.Property<float>(again.Inspector!, Binding + "/dissolve_noise_cells").GetValue());
        Assert.Equal(saved.Elements.Count, again.Asset!.Elements.Count);
    }
}
