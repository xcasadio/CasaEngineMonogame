using System.Reflection;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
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

    [Fact]
    public void A_Damaged_Animation_Does_Not_Open_And_A_Warning_Gives_The_File_And_The_Cause()
    {
        string path = Path.Combine(_projectDirectory, "damaged.anim2d");
        File.WriteAllText(path, "{ \"parts\": [ ");
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        bool opened;
        try
        {
            opened = Animation2dAssetInspectorPanel.TryLoadAsset(path, out _);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.False(opened);
        var warning = Assert.Single(logger.Warnings);
        Assert.Contains(path, warning);
        Assert.Contains("line 1", warning);
    }

    [Fact]
    public void Looping_AndSlowing_ThePreview_DoNotTouchTheAsset()
    {
        Rig rig = Open();
        AnimationType type = rig.Animation.AnimationType;

        rig.Panel.Transport.SetLoop(!rig.Panel.Transport.Loop);
        rig.Panel.Transport.SetSpeed(0.25f);

        Assert.Equal(type, rig.Animation.AnimationType);
        Assert.False(rig.Panel.IsModified);
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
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
        var animation = new Animation2dData { Name = "walk" };
        if (withContent)
        {
            animation.Parts.Add(new Animation2dPartData { Id = "hero", Name = "Hero", DefaultPosition = new Vector2(1f, 2f), DefaultRotation = 15f, DefaultDrawOrder = 3 });
            var track = new Animation2dTrackData { LaneId = "hero", Name = "Move", TargetPartId = "hero", Property = Animation2dTrackProperty.Position };
            track.PositionKeyframes.Add(new Animation2dVector2KeyframeData(0f, new Vector2(10f, 20f)));
            track.PositionKeyframes.Add(new Animation2dVector2KeyframeData(1f, new Vector2(30f, 40f)));
            animation.Tracks.Add(track);
        }

        return Open(animation, Path.Combine(_projectDirectory, "walk.anim2d"));
    }

    private static Rig Open(Animation2dData animation, string path)
    {
        var harness = ContentBrowserViewTestHarness.Create(900, 900, surfaceHeight: 1600);
        var panel = new Animation2dAssetInspectorPanel(harness.Window, null!, null!, null!);
        panel.SetHistoryContextId(HistoryId);
        MGElement content = panel.CreateInspectorContent();
        harness.Window.SetContent(content);
        panel.LoadAsset(animation, path);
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
    public void The_Status_Message_Shows_A_Track_Name_With_Brackets_As_It_Is()
    {
        var rig = Open();
        rig.Animation.Parts[0].Name = "[b]Hero";
        rig.Animation.Tracks[0].Name = "[b]Move";
        rig.Panel.LoadAsset(rig.Animation, Path.Combine(_projectDirectory, "walk.anim2d"));

        Invoke(rig, "DeleteTrack", 0);

        var status = (MGTextBlock)typeof(Animation2dAssetInspectorPanel)
            .GetField("_statusText", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(rig.Panel)!;
        string shown = string.Concat(status.Runs.OfType<MGUI.Core.UI.Text.MGTextRunText>().Select(run => run.Text));
        Assert.StartsWith("Deleted track ", shown);
        Assert.Contains("[b]", shown);
        Assert.DoesNotContain("\\", shown);
    }

    [Fact]
    public void The_Status_Message_Is_In_The_Inspector()
    {
        var rig = Open();
        Invoke(rig, "DeleteTrack", 0);
        rig.Harness.AdvanceFrame(0);

        var status = (MGTextBlock)typeof(Animation2dAssetInspectorPanel)
            .GetField("_statusText", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(rig.Panel)!;
        Assert.NotNull(status.Parent);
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
    public void Collision_Timeline_Survives_Inspector_History_And_Save_Reopen()
    {
        const string fileName = "guard.anim2d";
        var clip = new Animation2dData { Name = "guard", AssetId = Guid.NewGuid(), FileName = fileName, EventTrackName = "Cues" };
        var part = new Animation2dPartData { Id = "body", Name = "Body", DefaultSpriteId = Guid.NewGuid(), DefaultFlipX = true };
        clip.Parts.Add(part);
        var corners = new Animation2dTrackData { LaneId = "quad", Name = "Quad", TargetPartId = part.Id, Property = Animation2dTrackProperty.Corners };
        var activeCorner = new Animation2dCornersKeyframeData(0.125f, true, new(-2, 1), new(3, 2), new(-4, -1), new(5, -2), new(-1, 2));
        var disabledCorner = new Animation2dCornersKeyframeData(0.375f, false, default, default, default, default, default);
        corners.CornerKeyframes.AddRange([activeCorner, disabledCorner]);
        clip.Tracks.Add(corners);
        var cue = new AnimationEventAsset(0.5f, "Cue", part.DefaultSpriteId, part.Id);
        clip.Events.Add(cue);
        var collision = new Animation2dCollisionKeyframeData { TimeSeconds = 0.25f };
        var size = new Vector3(2f, 3f, 1f);
        var position = new Vector3(1f, 2f, 0f);
        var rotation = Quaternion.CreateFromYawPitchRoll(0.25f, 0f, 0f);
        collision.Fixtures.Add(new ColliderFixture(new Box { Size = size })
        {
            LocalPosition = position,
            LocalRotation = rotation,
            ProfileName = CollisionProfileNames.AttackVolume,
            Tag = "blade",
        });
        clip.CollisionKeyframes.Add(collision);
        clip.CollisionKeyframes.Add(new Animation2dCollisionKeyframeData { TimeSeconds = 0.75f });

        var rig = Open(clip, Path.Combine(_projectDirectory, fileName));
        Assert.True(Prop<AnimationType>(rig, "animation/type").TrySetValue(AnimationType.Loop));
        AssertState(AnimationType.Loop, fromHistory: true);
        Stack().Undo();
        AssertState(AnimationType.Once, fromHistory: true);
        Stack().Redo();
        AssertState(AnimationType.Loop, fromHistory: true);

        Assert.True(rig.Panel.TrySaveLoadedAsset(out string error), error);
        Assert.True(rig.Panel.ReloadFromDisk());
        AssertState(AnimationType.Loop, fromHistory: false);

        void AssertState(AnimationType type, bool fromHistory)
        {
            var actual = rig.Animation;
            Assert.Equal(type, actual.AnimationType);
            Assert.Equal(new[] { 0.25f, 0.75f }, actual.CollisionKeyframes.Select(key => key.TimeSeconds));
            var fixture = Assert.Single(actual.CollisionKeyframes[0].Fixtures);
            Assert.Equal(size, Assert.IsType<Box>(fixture.Shape).Size);
            Assert.Equal(position, fixture.LocalPosition);
            Assert.Equal(rotation, fixture.LocalRotation);
            Assert.Equal(CollisionProfileNames.AttackVolume, fixture.ProfileName);
            Assert.Equal("blade", fixture.Tag);
            Assert.Empty(actual.CollisionKeyframes[1].Fixtures);
            Assert.Equal(clip.Id, actual.Id);
            Assert.Equal(fromHistory ? clip.AssetId : clip.Id, actual.AssetId);
            Assert.Equal(fileName, actual.FileName);
            Assert.Equal(clip.Name, actual.Name);
            Assert.Equal("Cues", actual.EventTrackName);
            var actualPart = Assert.Single(actual.Parts);
            Assert.Equal(part.Id, actualPart.Id);
            Assert.Equal(part.Name, actualPart.Name);
            Assert.Equal(part.DefaultSpriteId, actualPart.DefaultSpriteId);
            Assert.True(actualPart.DefaultFlipX);
            var actualTrack = Assert.Single(actual.Tracks);
            Assert.Equal(corners.Name, actualTrack.Name);
            Assert.Equal(part.Id, actualTrack.TargetPartId);
            Assert.Equal(new[] { activeCorner, disabledCorner }, actualTrack.CornerKeyframes);
            if (fromHistory)
            {
                Assert.Equal("quad", actualTrack.LaneId);
            }

            Assert.Equal(cue, Assert.Single(actual.Events));
        }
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

    // Keys A, B and C at 0, 1 and 2 seconds: the moved key replaces the one at its new time, and no other is lost.
    [Theory]
    [InlineData(Animation2dTrackProperty.Sprite)]
    [InlineData(Animation2dTrackProperty.Position)]
    [InlineData(Animation2dTrackProperty.Visible)]
    [InlineData(Animation2dTrackProperty.DrawOrder)]
    [InlineData(Animation2dTrackProperty.FlipX)]
    [InlineData(Animation2dTrackProperty.FlipY)]
    [InlineData(Animation2dTrackProperty.Rotation)]
    public void A_Keyframe_Moved_Onto_Another_Replaces_It_And_One_Undo_Puts_Both_Back(Animation2dTrackProperty property)
    {
        foreach (var (count, moved, target) in new[] { (2, 0, 1), (2, 1, 0), (3, 0, 1), (3, 0, 2), (3, 2, 0), (3, 2, 1), (3, 1, 0), (3, 1, 2) })
        {
            EditorHistoryService.Current.Remove(Context);
            var animation = new Animation2dData { Name = "walk" };
            animation.Parts.Add(new Animation2dPartData { Id = "hero", Name = "Hero" });
            var track = new Animation2dTrackData { LaneId = "hero", Name = "Lane", TargetPartId = "hero", Property = property };
            animation.Tracks.Add(track);
            for (var key = 0; key < count; key++)
            {
                AddKey(track, key);
            }

            string[] before = Keys(track);
            var rig = Open(animation, Path.Combine(_projectDirectory, "walk.anim2d"));
            Invoke(rig, "SelectEvent", moved);

            Assert.True(Prop<float>(rig, "event/time").TrySetValue(target));

            var expected = new List<string>();
            for (var time = 0; time < count; time++)
            {
                if (time != moved)
                {
                    expected.Add($"{time}:{before[time == target ? moved : time].Split(':')[1]}");
                }
            }

            Assert.Equal(expected, Keys(rig.Animation.Tracks[0]));

            Stack().Undo();
            Assert.Equal(before, Keys(rig.Animation.Tracks[0]));
            Assert.False(Stack().CanUndo);
        }
    }

    private static void AddKey(Animation2dTrackData track, int key)
    {
        switch (track.Property)
        {
            case Animation2dTrackProperty.Sprite:
                track.SpriteKeyframes.Add(new Animation2dGuidKeyframeData(key, new Guid(key + 1, 0, 0, new byte[8])));
                break;
            case Animation2dTrackProperty.Position:
                track.PositionKeyframes.Add(new Animation2dVector2KeyframeData(key, new Vector2(10 + key, 0f)));
                break;
            case Animation2dTrackProperty.Visible:
                track.VisibleKeyframes.Add(new Animation2dBoolKeyframeData(key, key == 0));
                break;
            case Animation2dTrackProperty.DrawOrder:
                track.DrawOrderKeyframes.Add(new Animation2dIntKeyframeData(key, 10 + key));
                break;
            case Animation2dTrackProperty.Rotation:
                track.RotationKeyframes.Add(new Animation2dFloatKeyframeData(key, 10 + key));
                break;
            default:
                track.FlipKeyframes.Add(new Animation2dBoolKeyframeData(key, key == 0));
                break;
        }
    }

    private static string[] Keys(Animation2dTrackData track) => track.Property switch
    {
        Animation2dTrackProperty.Sprite => track.SpriteKeyframes.Select(key => $"{key.TimeSeconds}:{key.Value}").ToArray(),
        Animation2dTrackProperty.Position => track.PositionKeyframes.Select(key => $"{key.TimeSeconds}:{key.Value.X}").ToArray(),
        Animation2dTrackProperty.Visible => track.VisibleKeyframes.Select(key => $"{key.TimeSeconds}:{key.Value}").ToArray(),
        Animation2dTrackProperty.DrawOrder => track.DrawOrderKeyframes.Select(key => $"{key.TimeSeconds}:{key.Value}").ToArray(),
        Animation2dTrackProperty.Rotation => track.RotationKeyframes.Select(key => $"{key.TimeSeconds}:{key.Value}").ToArray(),
        _ => track.FlipKeyframes.Select(key => $"{key.TimeSeconds}:{key.Value}").ToArray(),
    };

    [Fact]
    public void An_Event_Moved_Onto_An_Identical_One_Leaves_One_And_One_Undo_Puts_Both_Back()
    {
        var sound = new AnimationEventSoundAsset(Guid.NewGuid(), 0.5f);
        var rig = OpenEvents(
            new AnimationEventAsset(0f, "Step", Guid.Empty, "hero") { Sound = sound },
            new AnimationEventAsset(1f, "Step", Guid.Empty, "hero") { Sound = sound with { } });
        Invoke(rig, "SelectEvent", 0);

        Assert.True(Prop<float>(rig, "event/time").TrySetValue(1f));

        var kept = Assert.Single(rig.Animation.Events);
        Assert.Equal(1f, kept.TimeSeconds);
        Assert.Equal(sound, kept.Sound);
        Assert.Equal(1f, Prop<float>(rig, "event/time").GetValue());

        Stack().Undo();
        Assert.Equal(new[] { 0f, 1f }, rig.Animation.Events.Select(animationEvent => animationEvent.TimeSeconds));
        Assert.False(Stack().CanUndo);
    }

    [Theory]
    [InlineData("Jump", 1f)]
    [InlineData("Step", 0.25f)]
    public void Two_Different_Events_Moved_To_The_Same_Time_Both_Stay(string name, float volume)
    {
        var soundId = Guid.NewGuid();
        var moved = new AnimationEventAsset(0f, name, Guid.Empty, "hero") { Sound = new AnimationEventSoundAsset(soundId, volume) };
        var other = new AnimationEventAsset(1f, "Step", Guid.Empty, "hero") { Sound = new AnimationEventSoundAsset(soundId, 1f) };
        var rig = OpenEvents(moved, other);
        Invoke(rig, "SelectEvent", 0);

        Assert.True(Prop<float>(rig, "event/time").TrySetValue(1f));

        Assert.Equal(2, rig.Animation.Events.Count);
        Assert.Contains(moved with { TimeSeconds = 1f }, rig.Animation.Events);
        Assert.Contains(other, rig.Animation.Events);
    }

    private static object DisplayItem(Rig rig, int index)
        => ((System.Collections.IList)typeof(Animation2dAssetInspectorPanel)
            .GetField("_timelineDisplayEvents", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(rig.Panel)!)[index]!;

    private static AnimationEventAsset SelectedEvent(Rig rig)
    {
        var index = (int)typeof(Animation2dAssetInspectorPanel)
            .GetField("_selectedEventIndex", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(rig.Panel)!;
        object item = DisplayItem(rig, index);
        return (AnimationEventAsset)item.GetType().GetProperty("Event")!.GetValue(item)!;
    }

    private static AnimationEventAsset Step(float time, float? volume = null, string name = "Step", Guid sprite = default)
        => new(time, name, sprite, "hero")
        {
            Sound = volume == null ? null : new AnimationEventSoundAsset(new Guid("11111111-1111-1111-1111-111111111111"), volume.Value),
        };

    [Theory]
    [InlineData("paste")]
    [InlineData("duplicate")]
    public void A_Copy_That_Differs_By_Its_Sound_Alone_Is_Added_And_An_Identical_One_Is_Not(string gesture)
    {
        var rig = OpenEvents(Step(0f, 0.5f), Step(1f, 1f));

        void Copy(float time)
        {
            if (gesture == "paste")
            {
                Invoke(rig, "OnTimelineEventCopied", 0);
                Invoke(rig, "OnTimelineEventPasted", 0, 0, time);
            }
            else
            {
                Invoke(rig, "DuplicateTimelineDisplayEvent", DisplayItem(rig, 0), time);
            }
        }

        Copy(0.00005f);
        Assert.Equal(2, rig.Animation.Events.Count);

        Copy(1f);
        Assert.Equal(3, rig.Animation.Events.Count);
        Assert.Contains(Step(1f, 0.5f), rig.Animation.Events);
        Assert.Contains(Step(1f, 1f), rig.Animation.Events);
    }

    [Fact]
    public void A_New_Event_Is_Added_Beside_One_That_Has_A_Sound_But_Not_Twice()
    {
        var rig = OpenEvents(Step(1f, 0.5f, "NewEvent"));

        Invoke(rig, "InsertPersistedEvent", 0, 1f);
        Assert.Equal(2, rig.Animation.Events.Count);

        Invoke(rig, "InsertPersistedEvent", 0, 1.00005f);
        Assert.Equal(2, rig.Animation.Events.Count);
    }

    [Fact]
    public void An_Event_Moved_Within_The_Same_Instant_As_Its_Twin_Leaves_The_Twin()
    {
        var rig = OpenEvents(Step(0f), Step(1f));
        Invoke(rig, "SelectEvent", 0);

        Assert.True(Prop<float>(rig, "event/time").TrySetValue(1.00005f));

        Assert.Equal(Step(1f), Assert.Single(rig.Animation.Events));
        Assert.Equal(Step(1f), SelectedEvent(rig));
    }

    [Theory]
    [InlineData("type", null, 1)]
    [InlineData("type", 0.5f, 2)]
    [InlineData("sprite", null, 1)]
    [InlineData("sprite", 0.5f, 2)]
    public void A_Type_Or_Sprite_Change_That_Makes_A_Twin_Keeps_One(string field, float? volume, int expected)
    {
        var sprite = Guid.NewGuid();
        var other = Step(1f);
        var changed = field == "type" ? Step(1f, volume, "Jump") : Step(1f, volume, sprite: sprite);
        var rig = OpenEvents(other, changed);
        Invoke(rig, "SelectEvent", 1);

        if (field == "type")
        {
            Invoke(rig, "ApplyPersistedSelectedEventName", DisplayItem(rig, 1), "Step");
        }
        else
        {
            Invoke(rig, "ApplySelectedEventSprite", DisplayItem(rig, 1), Guid.Empty);
        }

        Assert.Equal(expected, rig.Animation.Events.Count);
        Assert.Equal(Step(1f, volume), SelectedEvent(rig));

        Stack().Undo();
        Assert.Equal(2, rig.Animation.Events.Count);
        Assert.Contains(other, rig.Animation.Events);
        Assert.Contains(changed, rig.Animation.Events);
        Assert.False(Stack().CanUndo);
    }

    [Fact]
    public void The_Selection_Stays_On_The_Moved_Event_When_Another_Differs_By_Its_Sound_Alone()
    {
        var rig = OpenEvents(Step(1f, 1f), Step(2f, 0.5f));
        Invoke(rig, "SelectEvent", 1);

        Assert.True(Prop<float>(rig, "event/time").TrySetValue(1f));

        Assert.Equal(2, rig.Animation.Events.Count);
        Assert.Equal(Step(1f, 0.5f), SelectedEvent(rig));
    }

    private Rig OpenEvents(params AnimationEventAsset[] events)
    {
        var animation = new Animation2dData { Name = "walk" };
        animation.Parts.Add(new Animation2dPartData { Id = "hero", Name = "Hero" });
        animation.Events.AddRange(events);
        return Open(animation, Path.Combine(_projectDirectory, "walk.anim2d"));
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
