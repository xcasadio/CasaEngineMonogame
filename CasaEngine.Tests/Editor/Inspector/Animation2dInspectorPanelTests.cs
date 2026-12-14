using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Engine.Environment;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The Inspector of a <c>.anim2d</c> document shows the animation type, then the part of the selected lane or the selected timeline item,
/// in one <see cref="MGInspector"/> (ADR-0315, plan T1.8); every value is an entry of the editor history, and undo and redo put it back.
/// The panel runs without a runtime here: there is no preview world, only the document and the Inspector. The project path and the
/// editor history are global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class Animation2dInspectorPanelTests : IDisposable
{
    private const string HistoryId = "animation2d-panel-tests";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Animation2d, HistoryId);

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-anim2d-panel-" + Guid.NewGuid().ToString("N"));

    public Animation2dInspectorPanelTests()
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

    private sealed class Rig
    {
        public ContentBrowserViewTestHarness Harness { get; init; } = null!;

        public Animation2dAssetInspectorPanel Panel { get; init; } = null!;

        public MGElement Content { get; init; } = null!;

        public Animation2dData Animation => Panel.LoadedAnimationData;
    }

    private Rig Open(bool withContent = true)
    {
        var harness = ContentBrowserViewTestHarness.Create(900, 900, surfaceHeight: 1600);
        var animation = new Animation2dData { Name = "walk" };
        if (withContent)
        {
            animation.Parts.Add(new Animation2dPartData { Id = "hero", Name = "Hero", DefaultPosition = new Vector2(1f, 2f), DefaultRotation = 15f, DefaultDrawOrder = 3 });
            var track = new Animation2dTrackData { LaneId = "hero", Name = "Move", TargetPartId = "hero", Property = Animation2dTrackProperty.Position };
            track.PositionKeyframes.Add(new Animation2dVector2KeyframeData(0f, new Vector2(10f, 20f)));
            track.PositionKeyframes.Add(new Animation2dVector2KeyframeData(1f, new Vector2(30f, 40f)));
            animation.Tracks.Add(track);
        }

        var panel = new Animation2dAssetInspectorPanel(harness.Window, null!, null!, null!);
        panel.SetHistoryContextId(HistoryId);
        MGElement content = panel.CreateInspectorContent();
        harness.Window.SetContent(content);
        panel.LoadAsset(animation, Path.Combine(_projectDirectory, "walk.anim2d"));
        return new Rig { Harness = harness, Panel = panel, Content = content };
    }

    private static MGInspector Inspector(Rig rig) => InspectorAdoptionAssert.SingleInspector(rig.Content);

    private static IInspectorProperty<T> Prop<T>(Rig rig, string id) => InspectorAdoptionAssert.Property<T>(Inspector(rig), id);

    private static void Invoke(Rig rig, string method, params object[] arguments)
    {
        MethodInfo info = typeof(Animation2dAssetInspectorPanel).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!;
        info.Invoke(rig.Panel, arguments);
    }

    private static EditorHistoryStack Stack()
    {
        Assert.True(EditorHistoryService.Current.TryGet(Context, out var stack));
        return stack;
    }

    [Fact]
    public void The_Inspector_Shows_The_Type_And_The_Part_Of_The_Selected_Lane_In_An_Inspector_Control()
    {
        var rig = Open();

        MGInspector inspector = Inspector(rig);
        Assert.Same(rig.Panel.Inspector, inspector);
        InspectorAdoptionAssert.NoHandMadeRowsOutsideTheInspector(rig.Content);
        Assert.True(inspector.IsSearchBoxVisible);
        Assert.Equal(new[] { "animation", "part" }, InspectorAdoptionAssert.CategoryIds(inspector));

        Assert.Equal(AnimationType.Once, Prop<AnimationType>(rig, "animation/type").GetValue());
        Assert.Equal("Hero", Prop<string>(rig, "part/name").GetValue());
        Assert.Equal(Guid.Empty, Prop<Guid>(rig, "part/sprite").GetValue());
        Assert.Equal(Animation2dAssetInspectorPanel.SpriteEditorKey, Prop<Guid>(rig, "part/sprite").EditorKey);
        Assert.Equal(1f, Prop<float>(rig, "part/positionx").GetValue());
        Assert.Equal(2f, Prop<float>(rig, "part/positiony").GetValue());
        Assert.Equal(15f, Prop<float>(rig, "part/rotation").GetValue());
        Assert.Equal(3, Prop<int>(rig, "part/draworder").GetValue());
        Assert.True(Prop<bool>(rig, "part/visible").GetValue());
        Assert.False(Prop<bool>(rig, "part/flipx").GetValue());
        Assert.False(Prop<bool>(rig, "part/flipy").GetValue());
        Assert.False(rig.Panel.IsDirty);
    }

    [Fact]
    public void Every_Part_Value_Is_One_History_Entry_That_Undo_And_Redo_Put_Back()
    {
        var rig = Open();

        Assert.True(Prop<float>(rig, "part/positionx").TrySetValue(1f));
        Assert.False(EditorHistoryService.Current.TryGet(Context, out _));

        Assert.True(Prop<float>(rig, "part/positionx").TrySetValue(9f));
        Assert.Equal(new Vector2(9f, 2f), rig.Animation.Parts[0].DefaultPosition);
        Assert.True(rig.Panel.IsModified);
        Assert.False(rig.Panel.IsDirty);
        Assert.Equal("Update part X position", Stack().UndoDescription);

        Assert.True(Prop<string>(rig, "part/name").TrySetValue(" Knight "));
        Assert.True(Prop<bool>(rig, "part/flipx").TrySetValue(true));
        Assert.True(Prop<int>(rig, "part/draworder").TrySetValue(8));
        Assert.Equal("Knight", rig.Animation.Parts[0].Name);
        Assert.True(rig.Animation.Parts[0].DefaultFlipX);
        Assert.Equal(8, rig.Animation.Parts[0].DefaultDrawOrder);
        Assert.True(Prop<AnimationType>(rig, "animation/type").TrySetValue(AnimationType.Loop));
        Assert.Equal(AnimationType.Loop, rig.Animation.AnimationType);

        var undone = 0;
        var stack = Stack();
        while (stack.CanUndo)
        {
            stack.Undo();
            undone++;
        }

        Assert.Equal(5, undone);
        Assert.Equal(new Vector2(1f, 2f), rig.Animation.Parts[0].DefaultPosition);
        Assert.Equal("Hero", rig.Animation.Parts[0].Name);
        Assert.False(rig.Animation.Parts[0].DefaultFlipX);
        Assert.Equal(3, rig.Animation.Parts[0].DefaultDrawOrder);
        Assert.Equal(AnimationType.Once, rig.Animation.AnimationType);
        Assert.False(rig.Panel.IsModified);
        Assert.Equal(1f, Prop<float>(rig, "part/positionx").GetValue());

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(new Vector2(9f, 2f), rig.Animation.Parts[0].DefaultPosition);
        Assert.Equal(9f, Prop<float>(rig, "part/positionx").GetValue());
        Assert.True(rig.Panel.IsModified);
    }

    [Fact]
    public void The_Modified_Mark_Follows_The_History_And_Its_Save_Point()
    {
        var rig = Open();
        var stack = () => Stack();

        // Edit, then undo: back to the file.
        Assert.True(Prop<float>(rig, "part/positionx").TrySetValue(9f));
        Assert.True(rig.Panel.IsModified);
        stack().Undo();
        Assert.False(rig.Panel.IsModified);

        // Edit, save, undo: the document differs from the file.
        stack().Redo();
        Assert.True(rig.Panel.TrySaveLoadedAsset(out string error), error);
        Assert.False(rig.Panel.IsModified);
        stack().Undo();
        Assert.True(rig.Panel.IsModified);

        // Then redo: back to what was saved.
        stack().Redo();
        Assert.False(rig.Panel.IsModified);
        Assert.False(rig.Panel.IsDirty);
    }

    [Fact]
    public void A_Selected_Keyframe_Shows_Its_Time_And_Values_And_Writes_Them_With_Undo()
    {
        var rig = Open();
        Invoke(rig, "SelectEvent", 1);

        Assert.Equal(new[] { "animation", "event" }, InspectorAdoptionAssert.CategoryIds(Inspector(rig)));
        Assert.Equal(1f, Prop<float>(rig, "event/time").GetValue());
        Assert.Equal(0d, Prop<float>(rig, "event/time").Metadata.Minimum);
        Assert.Equal(30f, Prop<float>(rig, "event/posx").GetValue());
        Assert.Equal(40f, Prop<float>(rig, "event/posy").GetValue());

        Assert.True(Prop<float>(rig, "event/posy").TrySetValue(55f));
        Assert.Equal(55f, rig.Animation.Tracks[0].PositionKeyframes[1].Value.Y);
        Assert.Equal("Update position Y", Stack().UndoDescription);
        Assert.Equal(55f, Prop<float>(rig, "event/posy").GetValue());

        // A negative time is refused and writes nothing.
        Assert.False(Prop<float>(rig, "event/time").TrySetValue(-1f));
        Assert.Equal(1f, rig.Animation.Tracks[0].PositionKeyframes[1].TimeSeconds);

        Assert.True(Prop<float>(rig, "event/time").TrySetValue(2f));
        Assert.Equal(2f, rig.Animation.Tracks[0].PositionKeyframes[1].TimeSeconds);

        var stack = Stack();
        stack.Undo();
        Assert.Equal(1f, rig.Animation.Tracks[0].PositionKeyframes[1].TimeSeconds);
        stack.Undo();
        Assert.Equal(40f, rig.Animation.Tracks[0].PositionKeyframes[1].Value.Y);
        Assert.False(rig.Panel.IsModified);
    }

    [Fact]
    public void An_Empty_Animation_Offers_Add_Track_As_A_Row_Of_The_Host_And_Adding_It_Is_Undoable()
    {
        var rig = Open(withContent: false);

        Assert.Equal(new[] { "animation", "selection" }, InspectorAdoptionAssert.CategoryIds(Inspector(rig)));
        Assert.True(Inspector(rig).Tree.TryFind("selection/addtrack", out InspectorNode node));
        Assert.Equal(InspectorNodeKind.CustomRow, node.Kind);
        MGButton button = Assert.IsType<MGButton>(node.CustomElement);

        rig.Harness.AdvanceFrame(0);
        rig.Harness.AdvanceFrame(16);
        var bounds = button.ActualLayoutBounds;
        Assert.False(bounds.IsEmpty);
        rig.Harness.AdvanceFrame(32, bounds.Center);
        rig.Harness.Click(48, bounds.Center);

        Assert.Single(rig.Animation.Parts);
        Assert.Equal("Add track", Stack().UndoDescription);
        Stack().Undo();
        Assert.Empty(rig.Animation.Parts);
    }
}
