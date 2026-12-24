using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Timeline;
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
/// The version 12 settings of a mesh element in the Inspector of a <c>.vfx</c>: each one edited, undone and redone as one entry of
/// the history, saved and opened again (ADR-0415, ADR-0414).
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectMeshViewInspectorTests : IDisposable
{
    private const string HistoryId = "visual-effect-mesh-view-inspector-tests";
    private const string Resources = "elements/element0/resources";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.VisualEffect, HistoryId);

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-vfx-view-" + Guid.NewGuid().ToString("N"));

    public VisualEffectMeshViewInspectorTests()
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

    private string FilePath => Path.Combine(_projectDirectory, "view.vfx");

    private VisualEffectAssetInspectorPanel Open(VisualEffectAsset asset = null)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 900);
        desktop.Windows.Add(window);

        if (asset == null)
        {
            asset = new VisualEffectAsset { Name = "view", DurationSeconds = 1.0 };
            asset.Elements.Add(new VisualEffectMeshElement
            {
                Name = "sky",
                ModelAssetId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                Anchor = new EffectAnchorData { Position = Vector3.Zero },
            });
        }

        var panel = new VisualEffectAssetInspectorPanel(window, null, null);
        panel.SetHistoryContextId(HistoryId);
        _ = panel.CreateInspectorContent();
        panel.LoadAsset(asset, FilePath);
        return panel;
    }

    private static VisualEffectMeshElement Mesh(VisualEffectAssetInspectorPanel panel)
        => Assert.IsType<VisualEffectMeshElement>(panel.Asset!.Elements[0]);

    private static IInspectorProperty<T> Row<T>(VisualEffectAssetInspectorPanel panel, string path)
        => InspectorAdoptionAssert.Property<T>(panel.Inspector!, path);

    [Fact]
    public void ThePriority_ShowsInTheBackgroundOnly_AndLeavesWithTheLayerInOneEntry()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, Resources + "/background_priority"));

        Assert.True(Row<MeshRenderLayer>(panel, Resources + "/render_layer").TrySetValue(MeshRenderLayer.Background));
        panel.FlushPendingRefresh();
        Assert.True(Row<int>(panel, Resources + "/background_priority").TrySetValue(4));
        Assert.Equal((MeshRenderLayer.Background, 4), (Mesh(panel).RenderLayer, Mesh(panel).BackgroundPriority));

        Assert.True(Row<MeshRenderLayer>(panel, Resources + "/render_layer").TrySetValue(MeshRenderLayer.Default));
        panel.FlushPendingRefresh();
        Assert.Equal((MeshRenderLayer.Default, 0), (Mesh(panel).RenderLayer, Mesh(panel).BackgroundPriority));
        Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, Resources + "/background_priority"));
        Assert.True(panel.Asset!.Validate().IsValid, string.Join("; ", panel.Asset.Validate().Errors));

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal((MeshRenderLayer.Background, 4), (Mesh(panel).RenderLayer, Mesh(panel).BackgroundPriority));
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal((MeshRenderLayer.Background, 0), (Mesh(panel).RenderLayer, Mesh(panel).BackgroundPriority));
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal((MeshRenderLayer.Default, 0), (Mesh(panel).RenderLayer, Mesh(panel).BackgroundPriority));
    }

    [Fact]
    public void TheLayer_IsSavedAndOpenedAgain()
    {
        using (VisualEffectAssetInspectorPanel panel = Open())
        {
            Assert.True(Row<MeshRenderLayer>(panel, Resources + "/render_layer").TrySetValue(MeshRenderLayer.Background));
            panel.FlushPendingRefresh();
            Assert.True(Row<int>(panel, Resources + "/background_priority").TrySetValue(-2));
            Assert.True(panel.TrySaveLoadedAsset(out string error), error);
        }

        Assert.Contains("\"version\": 12", File.ReadAllText(FilePath), StringComparison.Ordinal);
        Assert.True(VisualEffectAssetInspectorPanel.TryLoadAsset(FilePath, out VisualEffectAsset reopened, out string loadError), loadError);
        using VisualEffectAssetInspectorPanel again = Open(reopened);
        Assert.Equal(-2, Row<int>(again, Resources + "/background_priority").GetValue());
    }

    [Fact]
    public void ATextureOffset_IsAnimatedInTheInspectorAndOnTheTimeline_UndoneSavedAndOpenedAgain()
    {
        const string track = "elements/element0/tracks/track_uv_offset";
        using (VisualEffectAssetInspectorPanel panel = Open())
        {
            Assert.True(panel.AddTrack(0, VisualEffectProperty.UvOffset));
            panel.FlushPendingRefresh();
            Assert.True(panel.AddTimelineKey(0, VisualEffectProperty.UvOffset, 0.5));
            panel.FlushPendingRefresh();
            Assert.True(Row<Vector2>(panel, track + "/key1/value").TrySetValue(new Vector2(1.5f, -2f)));
            Assert.True(Row<double>(panel, track + "/key1/time").TrySetValue(1.0));
            panel.FlushPendingRefresh();
            Assert.Equal(new EffectTrackKey(1.0, new Vector4(1.5f, -2f, 0f, 0f)), Mesh(panel).FindTrack(VisualEffectProperty.UvOffset)!.Keys[1]);

            // The timeline shows the track and its two keys.
            TimelineModel timeline = VisualEffectTimelineProjection.Build(panel);
            Guid trackId = panel.GetTimelineTrackId(0, VisualEffectProperty.UvOffset);
            Assert.Contains(timeline.Tracks, candidate => candidate.Id == trackId && candidate.Label.Contains("uv_offset", StringComparison.Ordinal));
            Assert.Equal(2, timeline.Items.Count(item => item.TrackId == trackId));

            // A flipbook owns the coordinates of the texture: refused while the track is there.
            Assert.False(Row<bool>(panel, "elements/element0/flipbook/enabled").TrySetValue(true) && Mesh(panel).Flipbook != null);
            Assert.Null(Mesh(panel).Flipbook);

            EditorHistoryService.Current.SetActiveContext(Context);
            Assert.True(EditorHistoryService.Current.Undo());
            Assert.Equal(0.5, Mesh(panel).FindTrack(VisualEffectProperty.UvOffset)!.Keys[1].Time);
            Assert.True(EditorHistoryService.Current.Undo());
            Assert.Equal(Vector4.Zero, Mesh(panel).FindTrack(VisualEffectProperty.UvOffset)!.Keys[1].Value);
            Assert.True(EditorHistoryService.Current.Redo());
            Assert.True(EditorHistoryService.Current.Redo());
            Assert.True(panel.TrySaveLoadedAsset(out string error), error);
        }

        Assert.Contains("\"version\": 12", File.ReadAllText(FilePath), StringComparison.Ordinal);
        Assert.True(VisualEffectAssetInspectorPanel.TryLoadAsset(FilePath, out VisualEffectAsset reopened, out string loadError), loadError);
        using VisualEffectAssetInspectorPanel again = Open(reopened);
        Assert.Equal(new Vector2(1.5f, -2f), Row<Vector2>(again, track + "/key1/value").GetValue());
    }
}
