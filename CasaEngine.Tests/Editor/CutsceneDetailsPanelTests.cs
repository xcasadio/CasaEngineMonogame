using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Engine.Physics;
using CasaEngine.Core.Time;
using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Tests.ContentBrowser;
using CasaEngine.Tests.Editor.Inspector;
using Microsoft.Xna.Framework;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The typed fields of the Inspector view of a cutscene document (ADR-0136), on panels without a preview and without a
/// graphics device: the field of each kind of property, the writes through the document as single history entries, the
/// refusals with their reason, and the text typed and not validated that is written before another action is shown.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutsceneDetailsPanelTests : IDisposable
{
    private const string ContextId = CasaEngine.Editor.Workspaces.EditorPanelIds.CutsceneAssetDocumentPrefix + "details";

    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Cutscene, ContextId);

    private readonly string _projectDirectory;
    private readonly string _previousProjectPath;
    private readonly List<CutsceneAssetInspectorPanel> _panels = [];

    public CutsceneDetailsPanelTests()
    {
        _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-cutscene-details-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_projectDirectory);

        _previousProjectPath = EngineEnvironment.ProjectPath;
        EngineEnvironment.ProjectPath = _projectDirectory;
        AssetCatalog.ClearInternal();
    }

    public void Dispose()
    {
        foreach (var panel in _panels)
        {
            panel.Dispose();
        }

        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        EditorDirtyStateService.Current.Remove(Context);

        EngineEnvironment.ProjectPath = _previousProjectPath;
        AssetCatalog.ClearInternal();

        try
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
        catch (IOException)
        {
            // A temporary folder left behind is harmless.
        }
    }

    private sealed class Rig
    {
        public required CutsceneAssetInspectorPanel Document { get; init; }

        public required CutsceneDetailsPanel Details { get; init; }

        public required CutsceneEditSession Session { get; init; }

        public SequenceCutsceneActionData Root => (SequenceCutsceneActionData)Session.Asset.RootAction!;

        public T Add<T>(string type) where T : CutsceneActionData
        {
            Assert.Null(Document.AddAction(type));
            return (T)Document.SelectedAction!;
        }

        public required ContentBrowserViewTestHarness Harness { get; init; }

        public MGInspector Inspector => Details.Inspector!;

        public IInspectorProperty<T> Property<T>(string key)
            => InspectorAdoptionAssert.Property<T>(Inspector, "properties/" + key);

        public bool Has(string key) => Inspector.Tree.TryFind("properties/" + key, out _);

        public int PropertyCount()
        {
            return Inspector.Tree.TryFind("properties", out InspectorNode category)
                ? category.Children.Count(child => child.Kind == InspectorNodeKind.Property)
                : 0;
        }

        public IInspectorValueEditor Editor(string key)
        {
            Assert.True(Inspector.Tree.TryFind("properties/" + key, out InspectorNode node));
            Assert.True(Inspector.TryGetRow(node, out InspectorRow row), $"The row of '{key}' is not built.");
            return row.Editor!;
        }

        public MGTextBox TextBox(string key) => InspectorAdoptionAssert.TextBoxOf(Editor(key));

        /// <summary>Types a text in a field and leaves it uncommitted: the field has the focus, as when the author is typing.</summary>
        public void Type(string key, string text) => InspectorAdoptionAssert.TypeWithoutEnter(Editor(key), text);

        /// <summary>Types a text in a field and validates it, as Enter does.</summary>
        public void TypeAndEnter(string key, string text)
        {
            Type(key, text);
            Editor(key).CommitPendingEdit();
            Harness.Desktop.ClearFocusedKeyboardHandler();
            Harness.AdvanceFrame(32);
        }
    }

    /// <summary>A cutscene with one Wait of 1.5 s, bound to a details panel; the history starts empty.</summary>
    private Rig Open(JObject? action = null)
    {
        var document = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "Details",
            ["type"] = "CutsceneAsset",
            ["version"] = 2,
            ["schema_version"] = 2,
            ["root_action"] = new JObject
            {
                ["type"] = "Sequence",
                ["actions"] = new JArray { action ?? new JObject { ["type"] = "Wait", ["seconds"] = 1.5 } },
            },
        };
        string fullPath = Path.Combine(_projectDirectory, "Details.cutscene");
        File.WriteAllText(fullPath, document.ToString());

        Assert.True(CutsceneAssetInspectorPanel.TryLoadAsset(fullPath, out var session));
        Assert.NotNull(session);

        var harness = ContentBrowserViewTestHarness.Create(900, 900);
        var panel = new CutsceneAssetInspectorPanel(harness.Window);
        _panels.Add(panel);
        panel.SetHistoryContextId(ContextId);
        panel.LoadAsset(session, fullPath);

        var details = new CutsceneDetailsPanel(harness.Window);
        harness.Window.SetContent(details.CreateContent());
        details.SetEditorPanel(panel);
        return new Rig { Document = panel, Details = details, Session = session, Harness = harness };
    }

    private static void ClearHistory()
    {
        EditorHistoryService.Current.Clear(Context);
        EditorHistoryService.Current.SetActiveContext(Context);
    }

    private static bool CanUndo()
    {
        EditorHistoryService.Current.SetActiveContext(Context);
        return EditorHistoryService.Current.CanUndo;
    }

    private static void Undo()
    {
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
    }

    /// <summary>Asserts that exactly one entry was made since <see cref="ClearHistory"/>, by undoing it.</summary>
    private static void UndoTheOnlyEntry()
    {
        Undo();
        Assert.False(CanUndo());
    }

    private static IEnumerable<string> Texts(MGElement? element)
        => element == null ? [] : element.TraverseVisualTree().OfType<MGTextBlock>().Select(text => text.Text ?? string.Empty);

    // M-3: a loss of one point holds while that point is as loaded, for every reader of the losses.
    [Fact]
    public void TheLossOfAnEditedPoint_IsNoLongerReported_AndItsActionCanBeCopied()
    {
        var rig = Open(JObject.Parse("""
            { "type": "FollowPath", "entity": "Walker", "points": [
              { "time": 0, "position": { "x": 0, "y": 0, "z": 0 }, "speed": 3 },
              { "time": 1, "position": { "x": 1, "y": 0, "z": 0 } } ] }
            """));
        var path = (FollowPathCutsceneActionData)rig.Root.Actions[0];
        rig.Document.SelectAction(path);
        Assert.Contains(Texts(rig.Details.Content), text => text.Contains("Load loss"));
        Assert.Equal(1, rig.Document.IssueCount);

        Assert.Null(rig.Document.SetFollowPathPoints(
            path, FollowPathEditing.TrySetPosition(path.Points, 0, new Vector3(9f, 0f, 0f), out _)!, "Move"));

        Assert.Equal(0, rig.Document.IssueCount);
        Assert.DoesNotContain(Texts(rig.Details.Content), text => text.Contains("Load loss"));
        Assert.Null(CutsceneClipboard.GetCopyRefusal(rig.Session, path));
        Assert.Null(InsertCutsceneActionCommand.GetDuplicateRefusal(rig.Session, path));
        rig.Document.SelectAction(null);
        Assert.DoesNotContain(Texts(rig.Details.Content), text => text.Contains("Load loss"));
    }

    [Fact]
    public void TheViewIsOneInspector_WithItsCategories_AndNoHandMadeRowOutsideIt()
    {
        var rig = Open();
        var content = rig.Details.Content!;

        Assert.Same(rig.Inspector, InspectorAdoptionAssert.SingleInspector(content));
        InspectorAdoptionAssert.NoHandMadeRowsOutsideTheInspector(content);
        Assert.Equal(["roles", "validation", "playmode"], InspectorAdoptionAssert.CategoryIds(rig.Inspector));

        var wait = (WaitCutsceneActionData)rig.Root.Actions[0];
        rig.Document.SelectAction(wait);
        InspectorAdoptionAssert.NoHandMadeRowsOutsideTheInspector(content);
        Assert.Equal(["properties", "messages"], InspectorAdoptionAssert.CategoryIds(rig.Inspector));
    }

    [Fact]
    public void EveryKindOfPropertyGetsItsEditor()
    {
        var rig = Open();

        var wait = (WaitCutsceneActionData)rig.Root.Actions[0];
        rig.Document.SelectAction(wait);
        Assert.Equal(2, rig.PropertyCount());
        Assert.Equal(1.5f, rig.Property<float>("seconds").GetValue());

        rig.Add<MoveToCutsceneActionData>(CutsceneActionTypes.MoveTo);
        rig.Property<string>("entity");
        rig.Property<Vector3>("destination");
        rig.Property<float>("stopping_distance");

        rig.Add<PlayMusicCutsceneActionData>(CutsceneActionTypes.PlayMusic);
        rig.Property<string>("sound_asset_id");
        rig.Property<float>("fade_in_seconds");
        rig.Property<bool>("crossfade");

        // The three channels of the fade are one colour property; the duration and the blend mode follow, then the seven
        // keys of the explicit form (ADR-0340, sort_order from ADR-0391) and the five keys of a transition through a mask (ADR-0343).
        rig.Add<FadeScreenCutsceneActionData>(CutsceneActionTypes.FadeScreen);
        rig.Property<Color>("r,g,b");
        Assert.False(rig.Has("r"));
        Assert.False(rig.Has("g"));
        Assert.False(rig.Has("b"));
        rig.Property<float>("duration_seconds");
        rig.Property<SpriteBlendMode>("blend_mode");
        foreach (string key in new[] { "from", "to", "layer", "sort_order", "wipe_edge", "wipe_from", "wipe_to", "mask", "mask_from", "mask_to", "mask_softness" })
        {
            Assert.True(rig.Has(key), key);
        }

        rig.Property<bool>("mask_invert");
        Assert.Equal(15, rig.PropertyCount());

        // A nullable value shows its default and is not overridden until the action holds a value; a nullable number shows no value.
        rig.Add<ShowSpriteCutsceneActionData>(CutsceneActionTypes.ShowSprite);
        Assert.True(rig.Property<Color>("color").CanResetToDefault == rig.Property<Color>("color").IsOverridden);
        Assert.False(rig.Property<float?>("x").CanResetToDefault);
        Assert.Null(rig.Property<float?>("x").GetValue());
        Assert.False(rig.Property<string>("sprite").CanResetToDefault);
    }

    [Fact]
    public void AnOptionalEnumeration_ShowsNone_WhileUnset_AndNoneClearsIt()
    {
        var rig = Open();
        var fade = rig.Add<FadeScreenCutsceneActionData>(CutsceneActionTypes.FadeScreen);
        var wipeEdge = rig.Property<CutsceneChoice>("wipe_edge");

        // Unset: the list shows "(none)", not the first name of the enumeration, and the label is not bold.
        Assert.Null(fade.WipeEdge);
        Assert.Equal("(none)", wipeEdge.GetValue().Label);
        Assert.False(wipeEdge.IsOverridden);
        Assert.Equal(
            new[] { "(none)", "Left", "Right", "Top", "Bottom" },
            ((ICutsceneChoiceSource)wipeEdge).Choices.Select(choice => choice.Label).ToArray());

        ClearHistory();
        Assert.True(wipeEdge.TrySetValue(new CutsceneChoice("Top", "Top")));
        Assert.Equal(ScreenWipeEdge.Top, fade.WipeEdge);
        Assert.Equal("Top", wipeEdge.GetValue().Label);
        Assert.True(wipeEdge.IsOverridden);

        Assert.True(wipeEdge.TrySetValue(new CutsceneChoice("(none)", string.Empty)));
        Assert.Null(fade.WipeEdge);
        Assert.Equal("(none)", wipeEdge.GetValue().Label);

        // The layer, another optional enumeration, follows the same rule.
        Assert.Equal("(none)", rig.Property<CutsceneChoice>("layer").GetValue().Label);
    }

    [Fact]
    public void TheTracksOfAnAnimateTransform_AreEditedKeyByKey_EachInOneHistoryEntry()
    {
        var rig = Open();
        var animate = rig.Add<AnimateTransformCutsceneActionData>(CutsceneActionTypes.AnimateTransform);
        Assert.Equal(["properties", "tracks", "messages"], InspectorAdoptionAssert.CategoryIds(rig.Inspector));
        Assert.Equal(3, rig.PropertyCount());
        Assert.False(InspectorAdoptionAssert.HasNode(rig.Inspector, "tracks/track_scale"));

        // Two keys on the scale; the rows follow the document.
        ClearHistory();
        Assert.Null(rig.Document.EditTracks(animate, "Animate", tracks => EffectTrackEditing.TryAddTrack(tracks, VisualEffectProperty.Scale) ? null : "no"));
        Assert.Null(rig.Document.EditTracks(animate, "Add key", tracks => EffectTrackEditing.TryAddKey(tracks, VisualEffectProperty.Scale, null, out _, out string error) ? null : error));
        EffectTrack Scale() => animate.FindTrack(VisualEffectProperty.Scale)!;
        Assert.True(InspectorAdoptionAssert.HasNode(rig.Inspector, "tracks/track_scale/key1"));
        Assert.False(InspectorAdoptionAssert.HasNode(rig.Inspector, "tracks/track_scale/key1/curve"));

        ClearHistory();
        Assert.True(InspectorAdoptionAssert.Property<float>(rig.Inspector, "tracks/track_scale/key0/value").TrySetValue(0.5f));
        Assert.Equal(0.5f, Scale().Keys[0].Value.X);
        UndoTheOnlyEntry();
        Assert.Equal(1f, Scale().Keys[0].Value.X);

        ClearHistory();
        Assert.True(InspectorAdoptionAssert.Property<double>(rig.Inspector, "tracks/track_scale/key1/time").TrySetValue(0.8));
        Assert.Equal(0.8d, animate.DurationSeconds);
        UndoTheOnlyEntry();
        Assert.Equal(VisualEffectAssetEditing.DefaultKeySpacingSeconds, animate.DurationSeconds);

        ClearHistory();
        Assert.True(InspectorAdoptionAssert.Property<CutsceneKeyCurve>(rig.Inspector, "tracks/track_scale/key0/curve").TrySetValue(CutsceneKeyCurve.Accelerate));
        Assert.Equal(EffectTrackInterpolation.Accelerate, Scale().Keys[0].Interpolation);
        UndoTheOnlyEntry();
        Assert.Null(Scale().Keys[0].Interpolation);
    }

    [Fact]
    public void ThePointsOfAFollowPath_AreEditedOneByOne_EachInOneHistoryEntry()
    {
        var rig = Open();
        var path = rig.Add<FollowPathCutsceneActionData>(CutsceneActionTypes.FollowPath);
        Assert.Equal(["properties", "path", "points", "messages"], InspectorAdoptionAssert.CategoryIds(rig.Inspector));
        Assert.True(InspectorAdoptionAssert.HasNode(rig.Inspector, "points/point1/position"));

        ClearHistory();
        Assert.True(InspectorAdoptionAssert.Property<Vector3>(rig.Inspector, "points/point1/position").TrySetValue(new Vector3(4f, 0f, 2f)));
        Assert.Equal(new Vector3(4f, 0f, 2f), path.Points[1].Position);
        Assert.Equal(Vector3.Zero, path.Points[0].Position);
        UndoTheOnlyEntry();
        Assert.Equal(Vector3.UnitX, path.Points[1].Position);

        ClearHistory();
        Assert.True(InspectorAdoptionAssert.Property<float>(rig.Inspector, "points/point1/time").TrySetValue(2.5f));
        Assert.Equal(2.5f, path.Points[1].Time);
        UndoTheOnlyEntry();

        ClearHistory();
        Assert.True(InspectorAdoptionAssert.Property<string>(rig.Inspector, "points/point0/event").TrySetValue("step"));
        Assert.Equal("step", path.Points[0].Event!.Name);
        UndoTheOnlyEntry();
        Assert.Null(path.Points[0].Event);

        // Out of order: refused under its row, nothing written.
        ClearHistory();
        var time = InspectorAdoptionAssert.Property<float>(rig.Inspector, "points/point1/time");
        Assert.False(time.TrySetValue(0f));
        Assert.Equal("The time must be greater than 0 s, the time of the point before it.", time.ErrorMessage);
        Assert.Equal(1f, path.Points[1].Time);
        Assert.False(CanUndo());
    }

    [Fact]
    public void TypingOneComponentOfAPoint_KeepsTheTwoOthersAsTheFileHoldsThem()
    {
        var rig = Open();
        var path = rig.Add<FollowPathCutsceneActionData>(CutsceneActionTypes.FollowPath);
        var held = new Vector3(1f, 0.123456f, -0.654321f);
        Assert.Null(rig.Document.SetFollowPathPoints(path, FollowPathEditing.TrySetPosition(path.Points, 1, held, out _)!, "Set"));

        Assert.True(InspectorAdoptionAssert.Property<Vector3>(rig.Inspector, "points/point1/position").TrySetValue(new Vector3(2.00004f, held.Y, held.Z)));

        Assert.Equal(new Vector3(2f, held.Y, held.Z), path.Points[1].Position);
    }

    [Fact]
    public void ChoosingAPointOfALongPath_UnfoldsItAndScrollsToIt_AndLeavesTheGroupsOfTheUser()
    {
        var rig = Open();
        var path = rig.Add<FollowPathCutsceneActionData>(CutsceneActionTypes.FollowPath);
        var points = FollowPathEditing.Copy(path.Points);
        while (points.Count < 60)
        {
            points = FollowPathEditing.Append(points);
        }

        Assert.Null(rig.Document.SetFollowPathPoints(path, points, "Set"));
        rig.Harness.AdvanceFrame(16);

        bool IsOpen(int index)
        {
            Assert.True(rig.Inspector.Tree.TryFind("points/point" + index, out InspectorNode node));
            return rig.Inspector.IsExpanded(node);
        }

        void Choose(int index)
        {
            Assert.True(rig.Document.SelectKey(new CutsceneMovementKey(path, CutsceneMovementKeyKind.Point, index)));
            for (int frame = 0; frame < 4; frame++)
            {
                rig.Harness.AdvanceFrame(32 + (16 * frame));
            }
        }

        Assert.DoesNotContain(Enumerable.Range(0, 60), IsOpen);
        Assert.True(rig.Inspector.Tree.TryFind("points/point2", out InspectorNode openedByTheUser));
        rig.Inspector.SetExpanded(openedByTheUser, true);

        Choose(50);
        Assert.True(IsOpen(50));
        float offset = rig.Inspector.ScrollViewer.VerticalOffset;
        Assert.True(offset > 0f);

        Choose(48);
        Assert.True(IsOpen(48));
        Assert.False(IsOpen(50));
        Assert.True(IsOpen(2));

        // A point added and chosen in the same frame, as a button of the preview does, is in view once the rows are rebuilt.
        var longer = FollowPathEditing.TryInsertAt(path.Points, 5.5f, out int added, out _)!;
        Assert.Null(rig.Document.SetFollowPathPoints(path, longer, "Insert"));
        Choose(added);
        float afterInsert = rig.Inspector.ScrollViewer.VerticalOffset;
        Assert.True(rig.Document.SelectKey(null));
        rig.Inspector.ScrollViewer.ScrollToTop();
        Choose(added);
        Assert.Equal(rig.Inspector.ScrollViewer.VerticalOffset, afterInsert);

        // Nothing is chosen anew: the view stays where the user puts it.
        rig.Inspector.ScrollViewer.ScrollToTop();
        rig.Harness.AdvanceFrame(200);
        Assert.Equal(0f, rig.Inspector.ScrollViewer.VerticalOffset);
    }

    [Fact]
    public void AChosenPoint_IsUnfolded_AndMalformedPointsHaveNoRow()
    {
        var rig = Open();
        var path = rig.Add<FollowPathCutsceneActionData>(CutsceneActionTypes.FollowPath);
        Assert.True(rig.Inspector.Tree.TryFind("points/point1", out InspectorNode node));
        rig.Inspector.SetExpanded(node, false);

        Assert.True(rig.Document.SelectKey(new CutsceneMovementKey(path, CutsceneMovementKeyKind.Point, 1)));
        Assert.True(rig.Inspector.IsExpanded(node));

        path.FormatErrors["points"] = "points is wrong";
        Assert.NotNull(rig.Document.SetFollowPathPoints(path, FollowPathEditing.Append(path.Points), "Add a point"));
        rig.Details.CommitPendingText();
        Assert.False(InspectorAdoptionAssert.HasNode(rig.Inspector, "points/point0"));
        Assert.Equal(2, path.Points.Count);
    }

    [Fact]
    public void ARefusedKey_IsExplainedUnderItsRow_AndWritesNothing()
    {
        var rig = Open();
        var animate = rig.Add<AnimateTransformCutsceneActionData>(CutsceneActionTypes.AnimateTransform);
        Assert.Null(rig.Document.EditTracks(animate, "Animate", tracks => EffectTrackEditing.TryAddTrack(tracks, VisualEffectProperty.Scale) ? null : "no"));
        ClearHistory();

        var value = InspectorAdoptionAssert.Property<float>(rig.Inspector, "tracks/track_scale/key0/value");
        Assert.False(value.TrySetValue(0f));
        Assert.Equal("A scale must be above zero.", value.ErrorMessage);
        Assert.False(CanUndo());
        Assert.Equal(1f, animate.FindTrack(VisualEffectProperty.Scale)!.Keys[0].Value.X);

        Assert.True(value.TrySetValue(2f));
        Assert.Null(value.ErrorMessage);
    }

    [Fact]
    public void TypingANumberAndValidatingItMakesOneHistoryEntry()
    {
        var rig = Open();
        var wait = (WaitCutsceneActionData)rig.Root.Actions[0];
        rig.Document.SelectAction(wait);
        ClearHistory();

        Assert.Equal("1.5", rig.TextBox("seconds").Text);

        rig.TypeAndEnter("seconds", "1.25");

        Assert.Equal(1.25f, wait.Seconds);
        Assert.True(rig.Document.IsDirty);
        Assert.Equal("1.25", rig.TextBox("seconds").Text);
        UndoTheOnlyEntry();
        Assert.Equal(1.5f, wait.Seconds);
        Assert.Equal("1.5", rig.TextBox("seconds").Text);
    }

    [Fact]
    public void ARefusedValueIsExplainedUnderTheRow_AndTheEditorShowsTheValueAgain()
    {
        var rig = Open();
        var wait = (WaitCutsceneActionData)rig.Root.Actions[0];
        rig.Document.SelectAction(wait);
        ClearHistory();

        var property = rig.Property<float>("seconds");
        Assert.Null(property.ErrorMessage);

        Assert.False(property.TrySetValue(-1f));
        Assert.Contains("at least 0", property.ErrorMessage);

        Assert.Equal(1.5f, wait.Seconds);
        Assert.Equal("1.5", rig.TextBox("seconds").Text);
        Assert.False(CanUndo());

        // The reason goes when a value is accepted.
        Assert.True(property.TrySetValue(2f));
        Assert.Null(property.ErrorMessage);
        Assert.Equal(2f, wait.Seconds);
    }

    [Fact]
    public void TheExclusiveLimitOfTheSpeedIsRespected()
    {
        var rig = Open();
        var move = rig.Add<MoveSpriteCutsceneActionData>(CutsceneActionTypes.MoveSprite);
        ClearHistory();

        var property = rig.Property<float?>("speed");
        Assert.False(property.TrySetValue(0f));
        Assert.Contains("greater than 0", property.ErrorMessage);
        Assert.False(CanUndo());

        Assert.True(property.TrySetValue(1f));
        Assert.Equal(1f, move.Speed);
        UndoTheOnlyEntry();
    }

    [Fact]
    public void TheResetOfANullableProperty_GivesItNoValue_AndUndoes()
    {
        var rig = Open();
        var move = rig.Add<MoveSpriteCutsceneActionData>(CutsceneActionTypes.MoveSprite);
        var property = rig.Property<float?>("x");
        Assert.False(property.CanResetToDefault);

        Assert.True(property.TrySetValue(5f));
        Assert.Equal(5f, move.X);
        Assert.True(property.CanResetToDefault);
        Assert.True(property.IsOverridden);

        ClearHistory();
        property.ResetToDefault();

        Assert.Null(move.X);
        Assert.False(property.CanResetToDefault);
        Assert.Null(property.GetValue());
        UndoTheOnlyEntry();
        Assert.Equal(5f, move.X);
    }

    [Fact]
    public void AnUnsetOptionalNumber_ShowsEmpty_AndAnEmptyTextClearsIt()
    {
        var rig = Open();
        var move = rig.Add<MoveSpriteCutsceneActionData>(CutsceneActionTypes.MoveSprite);
        Assert.IsType<EditorOptionalNumberValueEditor<float>>(rig.Editor("x"));
        Assert.Equal(string.Empty, rig.TextBox("x").Text);

        ClearHistory();
        rig.TypeAndEnter("x", "5");
        Assert.Equal(5f, move.X);
        Assert.Equal("5", rig.TextBox("x").Text);
        UndoTheOnlyEntry();
        Assert.Null(move.X);

        rig.TypeAndEnter("x", "5");
        ClearHistory();
        rig.TypeAndEnter("x", "");
        Assert.Null(move.X);
        Assert.Equal(string.Empty, rig.TextBox("x").Text);
        UndoTheOnlyEntry();
        Assert.Equal(5f, move.X);
    }

    [Fact]
    public void AnUnreadableOptionalNumber_IsRefused_WithAMessageUnderItsRow()
    {
        var rig = Open();
        var move = rig.Add<MoveSpriteCutsceneActionData>(CutsceneActionTypes.MoveSprite);
        ClearHistory();

        rig.TypeAndEnter("x", "abc");

        Assert.Null(move.X);
        Assert.False(CanUndo());
        Assert.Equal(string.Empty, rig.TextBox("x").Text);
        Assert.Equal("'abc' is not a number.", rig.Editor("x").InputErrorMessage);
        Assert.True(rig.Inspector.Tree.TryFind("properties/x", out InspectorNode node));
        Assert.True(rig.Inspector.TryGetRow(node, out InspectorRow row));
        Assert.Equal("'abc' is not a number.", row.ErrorMessage);

        rig.TypeAndEnter("x", "2");
        Assert.Equal(2f, move.X);
        Assert.Null(rig.Editor("x").InputErrorMessage);
    }

    [Fact]
    public void LoadingAnotherCutscene_WritesTheTypedValueToTheCutsceneItWasTypedFor()
    {
        var rig = Open();
        var move = rig.Add<MoveSpriteCutsceneActionData>(CutsceneActionTypes.MoveSprite);
        rig.Type("x", "7");

        string fullPath = Path.Combine(_projectDirectory, "Details.cutscene");
        Assert.True(CutsceneAssetInspectorPanel.TryLoadAsset(fullPath, out var next));
        rig.Document.LoadAsset(next!, fullPath);

        Assert.Equal(7f, move.X);
        Assert.Same(next, rig.Document.Session);
        var reloadedRoot = (SequenceCutsceneActionData)next!.Asset.RootAction!;
        Assert.Single(reloadedRoot.Actions);
    }

    [Fact]
    public void TheEnumerationAndTheFlagWriteThroughTheDocument()
    {
        var rig = Open();
        var fade = rig.Add<FadeScreenCutsceneActionData>(CutsceneActionTypes.FadeScreen);
        ClearHistory();

        Assert.True(rig.Property<SpriteBlendMode>("blend_mode").TrySetValue(SpriteBlendMode.Additive));
        Assert.Equal(SpriteBlendMode.Additive, fade.BlendMode);
        UndoTheOnlyEntry();
        Assert.Equal(SpriteBlendMode.Opaque, fade.BlendMode);
        Assert.Equal(SpriteBlendMode.Opaque, rig.Property<SpriteBlendMode>("blend_mode").GetValue());

        var music = rig.Add<PlayMusicCutsceneActionData>(CutsceneActionTypes.PlayMusic);
        ClearHistory();
        bool before = music.Crossfade;
        Assert.True(rig.Property<bool>("crossfade").TrySetValue(!before));
        Assert.Equal(!before, music.Crossfade);
        UndoTheOnlyEntry();
        Assert.Equal(before, music.Crossfade);
        Assert.Equal(before, rig.Property<bool>("crossfade").GetValue());
    }

    [Fact]
    public void TheFadeColorIsOneProperty_AndOneEntryThatWritesTheThreeChannels()
    {
        var rig = Open();
        var fade = rig.Add<FadeScreenCutsceneActionData>(CutsceneActionTypes.FadeScreen);
        ClearHistory();

        Assert.True(rig.Property<Color>("r,g,b").TrySetValue(new Color(10, 20, 30)));

        Assert.Equal((byte)10, fade.R);
        Assert.Equal((byte)20, fade.G);
        Assert.Equal((byte)30, fade.B);
        UndoTheOnlyEntry();
        Assert.Equal((byte)0, fade.R);
        Assert.Equal((byte)0, fade.G);
        Assert.Equal((byte)0, fade.B);
    }

    [Fact]
    public void TheVectorIsWrittenAsAWhole_InOneEntry()
    {
        var rig = Open();
        var move = rig.Add<MoveToCutsceneActionData>(CutsceneActionTypes.MoveTo);
        ClearHistory();

        Assert.True(rig.Property<Vector3>("destination").TrySetValue(new Vector3(3, 0, -4.5f)));

        Assert.Equal(new Vector3(3, 0, -4.5f), move.Destination);
        UndoTheOnlyEntry();
        Assert.Equal(Vector3.Zero, move.Destination);
        Assert.Equal(Vector3.Zero, rig.Property<Vector3>("destination").GetValue());
    }

    [Fact]
    public void TextTypedAndNotValidatedIsWrittenBeforeAnotherActionIsShown()
    {
        var rig = Open();
        var wait = (WaitCutsceneActionData)rig.Root.Actions[0];
        var move = rig.Add<MoveToCutsceneActionData>(CutsceneActionTypes.MoveTo);
        rig.Document.SelectAction(wait);
        ClearHistory();

        rig.Type("seconds", "9");
        Assert.False(CanUndo());

        rig.Document.SelectAction(move);

        Assert.Equal(9f, wait.Seconds);
        Assert.Same(move, rig.Details.BuiltFor);
        UndoTheOnlyEntry();
        Assert.Equal(1.5f, wait.Seconds);
    }

    [Fact]
    public void TextTypedAndNotValidatedIsCommittedBeforeTheDocumentIsAskedToClose()
    {
        var rig = Open();
        var wait = (WaitCutsceneActionData)rig.Root.Actions[0];
        rig.Document.SelectAction(wait);
        ClearHistory();

        rig.Type("seconds", "9");
        Assert.False(CanUndo());

        rig.Details.CommitPendingText();

        // The close question reads the dirty state right after: the typed value now counts as a change.
        Assert.Equal(9f, wait.Seconds);
        Assert.True(rig.Document.IsDirty);
        Assert.Same(wait, rig.Details.BuiltFor);
        Assert.Equal("9", rig.TextBox("seconds").Text);
    }

    [Fact]
    public void APathOrientationTheEngineWouldRefuse_IsSaidAsSoonAsItIsChosen()
    {
        var rig = Open(new JObject
        {
            ["type"] = "FollowPath",
            ["entity"] = "box",
            ["points"] = new JArray { new JObject { ["time"] = 0, ["position"] = new JObject { ["x"] = 0, ["y"] = 0, ["z"] = 0 } } },
        });
        using var physicsWorld = new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new Identity3dZUpSimulationSpacePolicy());
        var world = new CasaEngine.Framework.Scene.World.World();
        typeof(CasaEngine.Framework.Scene.World.World).GetProperty("PhysicsWorld")!.SetValue(world, physicsWorld);
        var box = new Entity { Name = "box", RootComponent = new PlainSceneComponent() };
        world.AddEntity(box);
        world.Update(FrameTime.FromElapsedTime(0f));
        var action = rig.Root.Actions[0];
        Assert.True(rig.Document.SelectAction(action));
        const string reason = "is parallel to the vertical axis of the world";

        rig.Document.SetPreviewWorldForTests(world, CutscenePreviewBinding.None);
        Assert.DoesNotContain(Texts(rig.Details.MessagesStack), text => text.Contains(reason, StringComparison.Ordinal));

        var orient = CutsceneActionPropertyEditor.FindProperty(action, "orient")!;
        Assert.Null(rig.Document.SetProperty(action, orient, FollowPathOrientation.Path));
        Assert.Contains(Texts(rig.Details.MessagesStack), text => text.Contains(reason, StringComparison.Ordinal));

        // A forward axis that lies in the plane can be turned.
        box.RootComponent.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.PiOver2);
        rig.Document.SetPreviewWorldForTests(world, CutscenePreviewBinding.None);
        Assert.DoesNotContain(Texts(rig.Details.MessagesStack), text => text.Contains(reason, StringComparison.Ordinal));
    }

    private sealed class PlainSceneComponent : SceneComponent
    {
        public PlainSceneComponent()
        {
        }

        private PlainSceneComponent(PlainSceneComponent other) : base(other)
        {
        }

        public override PlainSceneComponent Clone() => new(this);
    }

    [Fact]
    public void TheMessagesOfTheSelectedActionAreListedAndFollowTheEdits()
    {
        var rig = Open();
        rig.Add<MoveToCutsceneActionData>(CutsceneActionTypes.MoveTo);

        Assert.Contains(Texts(rig.Details.MessagesStack), text => text.Contains("MoveTo.entity", StringComparison.Ordinal));

        Assert.True(rig.Property<string>("entity").TrySetValue("hero"));

        Assert.DoesNotContain(Texts(rig.Details.MessagesStack), text => text.Contains("MoveTo.entity", StringComparison.Ordinal));
    }

    [Fact]
    public void WithoutASelectionTheCutsceneIsShown_WithItsPlayModeAsReadOnlyProperties()
    {
        var rig = Open();
        Assert.Null(rig.Document.SelectedAction);
        Assert.False(rig.Inspector.Tree.TryFind("properties", out _));
        Assert.Contains(Texts(rig.Details.Content), text => text.Contains("Editor play mode", StringComparison.Ordinal));
        Assert.Contains(Texts(rig.Details.Content), text => text.Contains("Validation", StringComparison.Ordinal));

        var state = InspectorAdoptionAssert.Property<string>(rig.Inspector, "playmode/state");
        Assert.NotEqual(string.Empty, state.GetValue());
        Assert.False(state.TrySetValue("x") && state.GetValue() == "x" && state.CanResetToDefault);

        rig.Add<WaitCutsceneActionData>(CutsceneActionTypes.Wait);
        Assert.Equal(2, rig.PropertyCount());

        rig.Details.SetEditorPanel(null);
        Assert.Null(rig.Details.Document);
        Assert.False(rig.Inspector.Tree.TryFind("properties", out _));

        // The panel left the document: a later selection does not rebuild it.
        rig.Document.SelectAction(null);
        Assert.False(rig.Inspector.Tree.TryFind("properties", out _));
        Assert.Contains(Texts(rig.Details.Content), text => text.Contains("No cutscene is open", StringComparison.Ordinal));
    }

    [Fact]
    public void ABranchOfARandomChoice_ShowsItsWeightAndItsShare()
    {
        var rig = Open();
        var choice = rig.Add<RandomChoiceCutsceneActionData>(CutsceneActionTypes.RandomChoice);
        var first = rig.Add<EventCutsceneActionData>(CutsceneActionTypes.Event);
        rig.Document.SelectAction(choice);
        rig.Add<EventCutsceneActionData>(CutsceneActionTypes.Event);
        Assert.Equal(2, choice.Actions.Count);
        rig.Document.SelectAction(first);

        var weight = InspectorAdoptionAssert.Property<float>(rig.Inspector, "branch/weight");
        var share = InspectorAdoptionAssert.Property<string>(rig.Inspector, "branch/share");
        Assert.Equal("50 %", share.GetValue());
        Assert.True(weight.TrySetValue(3f));
        Assert.Equal(3f, first.Weight);
        Assert.Equal("75 %", share.GetValue());
        Assert.False(weight.TrySetValue(-1f));
        Assert.Equal(3f, first.Weight);

        // Out of the choice the action is no branch any more: the group goes, although the same action stays selected.
        EditorHistoryService.Current.Execute(Context, new MoveCutsceneActionCommand(rig.Session, first, rig.Root, 0));
        Assert.Same(first, rig.Document.SelectedAction);
        Assert.False(rig.Inspector.Tree.TryFind("branch", out _));
    }

    [Fact]
    public void TheFieldsKeepTheirProperties_WhenTheDocumentChangesInPlace()
    {
        var rig = Open();
        var wait = (WaitCutsceneActionData)rig.Root.Actions[0];
        rig.Document.SelectAction(wait);

        var property = rig.Property<float>("seconds");
        Assert.True(property.TrySetValue(2f));

        // Same property object: an edit refills the fields, it does not replace them.
        Assert.Same(property, rig.Property<float>("seconds"));
        Assert.Equal("2", rig.TextBox("seconds").Text);
    }

    [Fact]
    public void TheCutsceneViewListsTheRoles_AndOffersARowToDeclareANewOne()
    {
        var rig = Open();
        Assert.Contains(Texts(rig.Details.Content), text => text.Contains("Roles", StringComparison.Ordinal));
        Assert.Empty(rig.Details.RoleRows);
        Assert.True(rig.Details.NewRoleRow!.IsNew);

        rig.Details.NewRoleRow.TextBox.SetText("attacker");
        rig.Details.NewRoleRow.Activate();

        Assert.Equal(["attacker"], rig.Session.Asset.Roles);
        var row = Assert.Single(rig.Details.RoleRows);
        Assert.Equal("attacker", row.TextBox.Text);
        Assert.False(row.IsNew);
        Assert.Equal(string.Empty, rig.Details.NewRoleRow!.TextBox.Text);
    }

    [Fact]
    public void DeclaringARole_IsOneHistoryEntry_AndABadNameIsRefusedUnderTheRow()
    {
        var rig = Open();
        ClearHistory();

        var newRow = rig.Details.NewRoleRow!;
        newRow.TextBox.SetText("two words");
        newRow.Activate();

        Assert.Empty(rig.Session.Asset.Roles);
        Assert.False(CanUndo());
        Assert.Contains("is not an identifier", rig.Details.NewRoleRow!.ErrorText, StringComparison.Ordinal);

        rig.Details.NewRoleRow!.TextBox.SetText("target");
        rig.Details.NewRoleRow.Activate();
        Assert.Equal(["target"], rig.Session.Asset.Roles);

        UndoTheOnlyEntry();
        Assert.Empty(rig.Session.Asset.Roles);
        Assert.Empty(rig.Details.RoleRows);
    }

    [Fact]
    public void RenamingARole_UpdatesTheReferencesOfTheActions_InOneEntry()
    {
        var rig = Open();
        Assert.Null(rig.Document.AddRole("attacker"));
        var move = rig.Add<MoveToCutsceneActionData>(CutsceneActionTypes.MoveTo);
        Assert.True(rig.Property<string>("entity").TrySetValue("$attacker"));
        rig.Document.SelectAction(null);
        ClearHistory();

        var row = Assert.Single(rig.Details.RoleRows);
        row.TextBox.SetText("striker");
        row.Flush();

        Assert.Equal(["striker"], rig.Session.Asset.Roles);
        Assert.Equal("$striker", move.EntityName);
        Assert.Equal("striker", Assert.Single(rig.Details.RoleRows).TextBox.Text);

        UndoTheOnlyEntry();
        Assert.Equal(["attacker"], rig.Session.Asset.Roles);
        Assert.Equal("$attacker", move.EntityName);
    }

    [Fact]
    public void ARenameToADeclaredName_IsRefused_AndTheTextGoesBack()
    {
        var rig = Open();
        Assert.Null(rig.Document.AddRole("attacker"));
        Assert.Null(rig.Document.AddRole("target"));
        ClearHistory();

        var row = rig.Details.RoleRows[0];
        row.TextBox.SetText("target");
        row.Flush();

        Assert.Equal(["attacker", "target"], rig.Session.Asset.Roles);
        Assert.False(CanUndo());
        Assert.Equal("attacker", row.TextBox.Text);
        Assert.Equal("Role 'target' is already declared.", row.ErrorText);
    }

    [Fact]
    public void ARoleThatAnActionTargets_CannotBeRemoved_OnceFreeItCan()
    {
        var rig = Open();
        Assert.Null(rig.Document.AddRole("attacker"));
        var move = rig.Add<MoveToCutsceneActionData>(CutsceneActionTypes.MoveTo);
        Assert.True(rig.Property<string>("entity").TrySetValue("$attacker"));
        rig.Document.SelectAction(null);
        ClearHistory();

        var row = Assert.Single(rig.Details.RoleRows);
        row.Activate();

        Assert.Equal(["attacker"], rig.Session.Asset.Roles);
        Assert.False(CanUndo());
        Assert.StartsWith("Role 'attacker' is used by 1 action(s)", row.ErrorText, StringComparison.Ordinal);

        rig.Document.SelectAction(move);
        Assert.True(rig.Property<string>("entity").TrySetValue("Hero"));
        rig.Document.SelectAction(null);
        ClearHistory();

        Assert.Single(rig.Details.RoleRows).Activate();

        Assert.Empty(rig.Session.Asset.Roles);
        Assert.Empty(rig.Details.RoleRows);
        UndoTheOnlyEntry();
        Assert.Equal(["attacker"], rig.Session.Asset.Roles);
    }

    [Fact]
    public void TheEntityChoice_OffersTheRolesBeforeTheEntitiesOfThePreview()
    {
        var rig = Open();
        Assert.Empty(rig.Document.GetEntityChoices());

        Assert.Null(rig.Document.AddRole("attacker"));
        Assert.Null(rig.Document.AddRole("target"));

        Assert.Equal(["$attacker", "$target"], rig.Document.GetEntityChoices());
    }

    [Fact]
    public void ARoleEdit_IsRefusedDuringAPlaySession()
    {
        var rig = Open();
        EditorHistoryService.Current.IsSuspended = true;

        Assert.Equal("Cutscene edits are disabled during a play session.", rig.Document.AddRole("attacker"));
        Assert.Empty(rig.Session.Asset.Roles);
    }

    [Fact]
    public void AChangeOfTheRoles_RebuildsTheFieldsOfTheSelectedAction_SoTheEntityChoiceFollows()
    {
        var rig = Open();
        rig.Add<MoveToCutsceneActionData>(CutsceneActionTypes.MoveTo);
        var before = rig.Property<string>("entity");

        Assert.Null(rig.Document.AddRole("attacker"));

        Assert.NotSame(before, rig.Property<string>("entity"));
    }
}
