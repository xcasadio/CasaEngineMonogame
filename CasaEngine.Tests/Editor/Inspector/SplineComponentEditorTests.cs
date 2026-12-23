#nullable enable
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.ViewportHandles.Splines;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Splines;
using CasaEngine.Tests.Editor.ViewportHandles;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Editor.ViewportHandles.SplineHandleScene;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>ADR-0395: the spline section of the Inspector. The editor history, selection and pending assets are global state.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SplineComponentEditorTests : IDisposable
{
    private readonly SplineHandleScene _scene = new(usesEditorState: true);
    private readonly SplineComponent _component;

    public SplineComponentEditorTests()
    {
        _scene.Spline.AddPoint(new SplinePoint(new Vector3(0f, 0f, 0f)));
        _scene.Spline.AddPoint(new SplinePoint(new Vector3(4f, 3f, 0f)));
        _scene.Spline.AddPoint(new SplinePoint(new Vector3(8f, 0f, 2f)));
        _scene.Spline.AddPoint(new SplinePoint(new Vector3(9f, -3f, 5f)));
        _component = _scene.AddComponent();
    }

    public void Dispose() => _scene.Dispose();

    private SplineComponentEditor Editor(EditorHistoryContext? context = null)
        => Assert.IsType<SplineComponentEditor>(ComponentEditorRegistry.Create(null, _component, historyContext: context ?? _scene.Context));

    private static IInspectorProperty<T> Property<T>(InspectorTree tree, string id)
    {
        Assert.True(tree.TryFind(id, out InspectorNode node), id);
        return Assert.IsAssignableFrom<IInspectorProperty<T>>(node.Property);
    }

    [Fact]
    public void TheSelectedPoint_IsWrittenAsOneEntry()
    {
        _scene.Selection.Select(_component, Point(1));
        Spline original = _scene.Spline.Clone();
        InspectorTree tree = Editor().BuildTree();
        Assert.Equal("Point 1", Property<string>(tree, "Spline/Selected").GetValue());
        var position = Property<Vector3>(tree, "Spline/Position");
        Assert.Equal(new Vector3(4f, 3f, 0f), position.GetValue());

        var kinds = new List<SplineChangeKind>();
        _component.SplineChanged += (_, kind) => kinds.Add(kind);
        Assert.True(position.TrySetValue(new Vector3(5f, 3f, 0f)));

        Assert.Equal(new Vector3(5f, 3f, 0f), position.GetValue());
        Assert.Equal(1, kinds.Count(kind => kind == SplineChangeKind.Committed));
        Assert.Single(_scene.Pending.GetModifiedAssets());
        _scene.History.Undo();
        Assert.True(_scene.Spline.ContentEquals(original));
        Assert.False(_scene.Stack.CanUndo);

        // The same value again adds nothing.
        Assert.True(position.TrySetValue(new Vector3(4f, 3f, 0f)));
        Assert.False(_scene.Stack.CanUndo);
    }

    [Fact]
    public void ARefusedValue_LeavesTheCurve_AndShowsTheError()
    {
        _scene.Selection.Select(_component, Point(1));
        Spline original = _scene.Spline.Clone();
        var position = Property<Vector3>(Editor().BuildTree(), "Spline/Position");

        Assert.False(position.TrySetValue(new Vector3(float.NaN, 0f, 0f)));

        Assert.Contains("finite", position.ErrorMessage);
        Assert.True(_scene.Spline.ContentEquals(original));
        Assert.False(_scene.Stack.CanUndo);
        Assert.False(_scene.Spline.IsEditing);
        Assert.True(position.TrySetValue(Vector3.One));
        Assert.Equal(string.Empty, position.ErrorMessage);
    }

    [Fact]
    public void ToBezier_KeepsTheShape_InOneEntry()
    {
        Spline original = _scene.Spline.Clone();
        var interpolation = Property<SplineInterpolation>(Editor().BuildTree(), "Spline/Interpolation");

        Assert.True(interpolation.TrySetValue(SplineInterpolation.Bezier));

        Assert.Equal(SplineInterpolation.Bezier, _scene.Spline.Interpolation);
        for (int segment = 0; segment < original.SegmentCount; segment++)
        {
            for (float t = 0f; t <= 1f; t += 0.125f)
            {
                Assert.True(Vector3.Distance(original.EvaluatePosition(segment, t), _scene.Spline.EvaluatePosition(segment, t)) < 1e-4f);
            }
        }

        _scene.History.Undo();
        Assert.True(_scene.Spline.ContentEquals(original));
        Assert.False(_scene.Stack.CanUndo);
    }

    [Fact]
    public void ToBezier_KeepsTheTangentsThatExist()
    {
        var point = new SplinePoint(new Vector3(4f, 3f, 0f), Vector3.UnitZ, Vector3.UnitY);
        _scene.Spline.SetPoint(1, point);

        Property<SplineInterpolation>(Editor().BuildTree(), "Spline/Interpolation").TrySetValue(SplineInterpolation.Bezier);

        Assert.Equal(point, _scene.Spline.GetPoint(1));
        Assert.Equal(Vector3.Zero, _scene.Spline.GetPoint(2).TangentIn);
    }

    [Fact]
    public void ATangentField_ChangesOneSideOnly()
    {
        _scene.Spline.Interpolation = SplineInterpolation.Bezier;
        _scene.Spline.SetPoint(1, new SplinePoint(Vector3.Zero, -Vector3.UnitX, Vector3.UnitX));
        _scene.Selection.Select(_component, new ViewportHandleId(SplineHandleTarget.TangentInKind, 1));

        Assert.True(Property<Vector3>(Editor().BuildTree(), "Spline/TangentIn").TrySetValue(Vector3.UnitZ));

        Assert.Equal(Vector3.UnitZ, _scene.Spline.GetPoint(1).TangentIn);
        Assert.Equal(Vector3.UnitX, _scene.Spline.GetPoint(1).TangentOut);
    }

    [Fact]
    public void TheRows_AreStale_AfterAnInsertionOrAnotherHandle()
    {
        _scene.Selection.Select(_component, Point(1));
        SplineComponentEditor editor = Editor();
        InspectorTree tree = editor.BuildTree();
        Assert.False(editor.NeedsRebuild);

        // A moved point keeps its rows.
        _scene.Spline.SetPointPosition(1, Vector3.One);
        Assert.False(editor.NeedsRebuild);

        _scene.Selection.Select(_component, Point(2));
        Assert.True(editor.NeedsRebuild);
        tree = editor.BuildTree();
        Assert.False(editor.NeedsRebuild);

        Assert.True(editor.RunAction(ViewportHandleAction.InsertAfterId));
        Assert.True(editor.NeedsRebuild);

        // A text still typed in the old rows does not reach the point that took the place.
        Spline inserted = _scene.Spline.Clone();
        Assert.False(Property<Vector3>(tree, "Spline/Position").TrySetValue(new Vector3(77f, 0f, 0f)));
        Assert.True(_scene.Spline.ContentEquals(inserted));

        tree = editor.BuildTree();
        Assert.Equal("Point 3", Property<string>(tree, "Spline/Selected").GetValue());
        Assert.Equal(5, Property<int>(tree, "Spline/Points").GetValue());

        editor.BuildTree();
        _component.SplineAssetId = Guid.Empty;
        Assert.True(editor.NeedsRebuild);
    }

    [Fact]
    public void ARefusedAction_ShowsItsReason()
    {
        SplineComponentEditor editor = Editor();
        var points = Property<int>(editor.BuildTree(), "Spline/Points");

        Assert.False(editor.RunAction(ViewportHandleAction.DeleteId));

        Assert.Equal("Select a point or a marker first.", points.ErrorMessage);
        Assert.True(editor.RunAction("toggle_closed"));
        Assert.Equal(string.Empty, points.ErrorMessage);
        Assert.True(_scene.Spline.Closed);
    }

    [Fact]
    public void InTheEntityEditor_TheCurveIsReadOnly()
    {
        _scene.Selection.Select(_component, Point(1));
        SplineComponentEditor editor = Editor(new EditorHistoryContext(EditorHistoryContextKind.Entity, "spline-entity"));
        InspectorTree tree = editor.BuildTree();

        Assert.True(Property<Vector3>(tree, "Spline/Position").IsReadOnly);
        Assert.True(Property<SplineInterpolation>(tree, "Spline/Interpolation").IsReadOnly);
        Assert.True(tree.TryFind("Spline/Message", out InspectorNode message));
        Assert.Contains("from a world", message.DisplayName);
        Assert.False(editor.RunAction("toggle_closed"));
        Assert.False(_scene.Spline.Closed);
    }

    [Fact]
    public void TheUses_CountTheComponentsOfTheWorld()
    {
        Assert.Equal("1 component of this world", Property<string>(Editor().BuildTree(), "Spline/Uses").GetValue());

        _scene.AddComponent();
        SplineComponent other = _scene.AddComponent();
        other.RuntimeSpline = new Spline();

        Assert.Equal(2, Editor().CountUses());
    }

    [Fact]
    public void WithoutSpline_AMessageSaysSo()
    {
        _component.SplineAssetId = Guid.Empty;
        InspectorTree tree = Editor().BuildTree();

        Assert.True(tree.TryFind("Spline/Message", out InspectorNode message));
        Assert.Contains("no spline", message.DisplayName);
        Assert.True(tree.TryFind("Spline/SplineAssetId", out _));
        Assert.False(tree.TryFind("Spline/Points", out _));
    }

    [Fact]
    public void ThePanel_BuildsTheRowsAgain()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);
        var panel = new EntityDetailsPanel(window, includeComponentTree: false) { HistoryContext = _scene.Context };
        panel.CreateContent();
        panel.SyncSelection(_component.Owner, _component);
        Assert.False(panel.ComponentInspector.Tree.TryFind("Spline/Position", out _));
        Assert.True(panel.ComponentInspector.Tree.TryFind("Spline/Actions", out _));

        InspectorTree before = panel.ComponentInspector.Tree;
        panel.Update();
        Assert.Same(before, panel.ComponentInspector.Tree);

        _scene.Selection.Select(_component, Point(2));
        panel.Update();
        Assert.Equal(new Vector3(8f, 0f, 2f), Property<Vector3>(panel.ComponentInspector.Tree, "Spline/Position").GetValue());
    }
}
