#nullable enable
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Splines;

namespace CasaEngine.Editor.ViewportHandles.Splines;

/// <summary>The content of a curve at one moment. It refers to the curve and to a copy of it, not to the component.</summary>
internal sealed class SplineHandleState : IViewportHandleState
{
    private readonly Spline _spline;
    private readonly Spline _content;

    public SplineHandleState(Spline spline)
    {
        _spline = spline;
        _content = spline.Clone();
    }

    public bool ContentEquals(IViewportHandleState other)
        => other is SplineHandleState state && ReferenceEquals(_spline, state._spline) && _content.ContentEquals(state._content);

    public void Restore() => _spline.CopyFrom(_content);
}
