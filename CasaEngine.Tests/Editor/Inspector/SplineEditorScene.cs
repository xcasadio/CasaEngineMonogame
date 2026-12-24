#nullable enable
using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Splines;
using CasaEngine.Tests.Editor.ViewportHandles;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>A closed spline of four points in the Inspector, for the tests of its channels, ranges and markers.</summary>
internal sealed class SplineEditorScene : IDisposable
{
    private readonly SplineHandleScene _scene = new(usesEditorState: true);
    private Spline _original = new();

    public SplineEditorScene()
    {
        for (int index = 0; index < 4; index++)
        {
            Spline.AddPoint(new SplinePoint(new Vector3(index, index % 2, -0f)));
        }

        Spline.Closed = true;
        SplineComponent component = _scene.AddComponent();
        Editor = Assert.IsType<SplineComponentEditor>(ComponentEditorRegistry.Create(null, component, historyContext: _scene.Context));
        Tree = Editor.BuildTree();
    }

    public Spline Spline => _scene.Spline;

    public SplineComponentEditor Editor { get; }

    public InspectorTree Tree { get; private set; }

    /// <summary>Builds the rows from the current curve, which becomes the content an undo must give back.</summary>
    public void Build()
    {
        Tree = Editor.BuildTree();
        _original = Spline.Clone();
    }

    public IInspectorProperty<T> Property<T>(string id)
    {
        Assert.True(Tree.TryFind(id, out InspectorNode node), id);
        return Assert.IsAssignableFrom<IInspectorProperty<T>>(node.Property);
    }

    public void AssertOneEntry()
    {
        Assert.False(Spline.ContentEquals(_original));
        _scene.History.Undo();
        AssertUnchanged();
    }

    public void AssertUnchanged()
    {
        Assert.True(Spline.ContentEquals(_original));
        Assert.False(_scene.Stack.CanUndo);
    }

    public void Dispose() => _scene.Dispose();
}
