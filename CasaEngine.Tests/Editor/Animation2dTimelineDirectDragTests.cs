using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Shared.Input.Mouse;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// In the Animation2D timeline, one gesture selects an item that was not selected and moves it, as in the clip and cutscene timelines.
/// The history and the project path are global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class Animation2dTimelineDirectDragTests : IDisposable
{
    private const string HistoryId = "animation2d-timeline-drag-tests";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Animation2d, HistoryId);

    // The lanes of the animation of the tests, in the order of the timeline.
    private const int HeroLane = 0;
    private const int SwordLane = 1;
    private const int EventLane = 2;

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Directory.CreateTempSubdirectory("casa-anim2d-drag-").FullName;

    private ContentBrowserViewTestHarness _harness = null!;
    private Animation2dAssetInspectorPanel _panel = null!;
    private TimelineControl _timeline = null!;
    private int _time = 100;

    public Animation2dTimelineDirectDragTests()
    {
        EngineEnvironment.ProjectPath = _projectDirectory;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
    }

    // An undo replaces the document of the panel: it is read from the panel each time.
    private Animation2dData Animation => _panel.LoadedAnimationData;

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        Directory.Delete(_projectDirectory, recursive: true);
    }

    [Fact]
    public void AnUnselectedEvent_OnAnotherLane_IsSelectedAndMovedByOneDrag()
    {
        Open();

        Drag(EventLane, 0.5f, 0.2f);

        Assert.Equal(0.2f, Animation.Events[0].TimeSeconds, 0.03f);
        AssertSelectedAt(EventLane, 0.2f);
        AssertOneHistoryEntry(() => Animation.Events[0].TimeSeconds, 0.5f);
    }

    [Fact]
    public void AnUnselectedSpriteKey_OnAnotherLane_IsSelectedAndMovedByOneDrag()
    {
        Open();

        Drag(SwordLane, 0.5f, 0.8f);

        Assert.Equal(0.8f, Animation.Tracks[1].SpriteKeyframes[0].TimeSeconds, 0.03f);
        AssertSelectedAt(SwordLane, 0.8f);
        AssertOneHistoryEntry(() => Animation.Tracks[1].SpriteKeyframes[0].TimeSeconds, 0.5f);
    }

    [Fact]
    public void AnUnselectedPositionKey_OnTheSelectedLane_IsMovedByOneDrag()
    {
        Open();
        Click(HeroLane, 2f);

        Drag(HeroLane, 1f, 0.7f);

        Assert.Equal(0.7f, Animation.Tracks[0].PositionKeyframes[1].TimeSeconds, 0.03f);
        AssertSelectedAt(HeroLane, 0.7f);
        AssertOneHistoryEntry(() => Animation.Tracks[0].PositionKeyframes[1].TimeSeconds, 1f);
    }

    [Fact]
    public void AClick_SelectsTheItem_AndMovesNothing()
    {
        Open();

        Click(EventLane, 0.5f);

        Assert.Equal(0.5f, Animation.Events[0].TimeSeconds);
        AssertSelectedAt(EventLane, 0.5f);
        Assert.False(EditorHistoryService.Current.TryGet(Context, out EditorHistoryStack stack) && stack.CanUndo);
    }

    private void Open()
    {
        var animation = new Animation2dData { Name = "walk" };
        animation.Parts.Add(new Animation2dPartData { Id = "hero", Name = "Hero" });
        animation.Parts.Add(new Animation2dPartData { Id = "sword", Name = "Sword" });

        var move = new Animation2dTrackData { LaneId = "hero", Name = "Move", TargetPartId = "hero", Property = Animation2dTrackProperty.Position };
        move.PositionKeyframes.Add(new Animation2dVector2KeyframeData(0f, Vector2.Zero));
        move.PositionKeyframes.Add(new Animation2dVector2KeyframeData(1f, Vector2.One));
        animation.Tracks.Add(move);

        var sprite = new Animation2dTrackData { LaneId = "sword", Name = "Sprite", TargetPartId = "sword", Property = Animation2dTrackProperty.Sprite };
        sprite.SpriteKeyframes.Add(new Animation2dGuidKeyframeData(0.5f, Guid.NewGuid()));
        animation.Tracks.Add(sprite);

        animation.Events.Add(new AnimationEventAsset(0.5f, "Ping"));

        _harness = ContentBrowserViewTestHarness.Create(900, 400);
        _panel = new Animation2dAssetInspectorPanel(_harness.Window, null!, null!, null!);
        _panel.SetHistoryContextId(HistoryId);
        // As in the editor, the panel has its Inspector: a selection rebuilds it.
        _panel.CreateInspectorContent();
        _harness.Window.SetContent(_panel.CreateTimelineContent());
        _panel.LoadAsset(animation, Path.Combine(_projectDirectory, "walk.anim2d"));
        _timeline = (TimelineControl)typeof(Animation2dAssetInspectorPanel)
            .GetField("_timelineControl", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_panel)!;
        NextFrame();
        NextFrame();
    }

    private void NextFrame(Point? position = null, MouseButton? button = null) => _harness.AdvanceFrame(_time += 16, position, button);

    private Point ScreenPoint(int lane, float timeSeconds)
    {
        var viewport = (MGElement)typeof(TimelineControl).GetField("_viewport", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_timeline)!;
        Rectangle bounds = !viewport.ActualLayoutBounds.IsEmpty ? viewport.ActualLayoutBounds : viewport.LayoutBounds;
        int x = bounds.Left + TimelineControlMetrics.TimeAreaPaddingLeft + (int)MathF.Round(_timeline.ViewTransform.TimeToViewportX(timeSeconds));
        return viewport.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, new Point(x, _timeline.GetTrackBounds(bounds, lane).Center.Y));
    }

    private void Click(int lane, float timeSeconds)
    {
        Point point = ScreenPoint(lane, timeSeconds);
        NextFrame(point);
        NextFrame(point, MouseButton.Left);
        NextFrame(point);
        NextFrame(point);
    }

    private void Drag(int lane, float fromSeconds, float toSeconds)
    {
        Point from = ScreenPoint(lane, fromSeconds);
        Point to = ScreenPoint(lane, toSeconds);
        NextFrame(from);
        NextFrame(from, MouseButton.Left);
        const int steps = 8;
        for (int step = 1; step <= steps; step++)
        {
            NextFrame(new Point(from.X + ((to.X - from.X) * step / steps), from.Y), MouseButton.Left);
        }

        NextFrame(to, MouseButton.Left);
        NextFrame(to);
        NextFrame(to);
    }

    private void AssertSelectedAt(int lane, float timeSeconds)
    {
        Assert.NotNull(_timeline.ViewState.SelectedItemId);
        TimelineItem selected = Assert.Single(_timeline.Model!.Items, item => item.Id == _timeline.ViewState.SelectedItemId);
        Assert.Equal(lane, _timeline.GetTrackIndex(selected.TrackId));
        Assert.Equal(timeSeconds, selected.StartTime, 0.03f);
    }

    private static void AssertOneHistoryEntry(Func<float> time, float timeBefore)
    {
        Assert.True(EditorHistoryService.Current.TryGet(Context, out EditorHistoryStack stack));
        Assert.True(stack.CanUndo);
        stack.Undo();
        Assert.Equal(timeBefore, time());
        Assert.False(stack.CanUndo);
    }
}
