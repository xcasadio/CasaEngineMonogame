using Microsoft.Xna.Framework;

namespace CasaEngine.Core.Math;

public class LocalTransform
{
    private Vector3 _position;
    private Quaternion _orientation;
    private Vector3 _scale;
    private Matrix _localMatrixWithScale;
    private Matrix _localMatrixNoScale;
    private bool _localMatrixChanged = true;
    private LocalTransformRenderState _render;

    public Matrix LocalMatrixWithScale
    {
        get
        {
            if (_render != null && _render.Scope.IsRenderScopeOpen)
            {
                return _render.Drawn().MatrixWithScale;
            }

            UpdateMatrix();
            return _localMatrixWithScale;
        }
    }

    public Matrix LocalMatrixNoScale
    {
        get
        {
            if (_render != null && _render.Scope.IsRenderScopeOpen)
            {
                return _render.Drawn().MatrixNoScale;
            }

            UpdateMatrix();
            return _localMatrixNoScale;
        }
    }

    public Vector3 Position
    {
        get => _render != null && _render.Scope.IsRenderScopeOpen ? _render.Drawn().Position : _position;
        set
        {
            TransformWriteGuard.ThrowIfScopeOpen();
            if (_position == value)
            {
                return;
            }

            _position = value;
            SetDirtyMatrix();
            PositionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public Quaternion Orientation
    {
        get => _render != null && _render.Scope.IsRenderScopeOpen ? _render.Drawn().Orientation : _orientation;
        set
        {
            TransformWriteGuard.ThrowIfScopeOpen();
            if (_orientation == value)
            {
                return;
            }

            _orientation = value;
            SetDirtyMatrix();
            OrientationChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public Vector3 Scale
    {
        get => _render != null && _render.Scope.IsRenderScopeOpen ? _render.Drawn().Scale : _scale;
        set
        {
            TransformWriteGuard.ThrowIfScopeOpen();
            if (_scale == value)
            {
                return;
            }

            _scale = value;
            SetDirtyMatrix();
            ScaleChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public LocalTransform()
    {
        _scale = Vector3.One;
        _orientation = Quaternion.Identity;
        _position = Vector3.Zero;
        SetDirtyMatrix();
    }

    public LocalTransform(LocalTransform other)
    {
        CopyFrom(other);
    }

    public void CopyFrom(LocalTransform other)
    {
        Scale = other._scale;
        Orientation = other._orientation;
        Position = other._position;
        SetDirtyMatrix();
    }

    private void SetDirtyMatrix()
    {
        _localMatrixChanged = true;
    }

    private void UpdateMatrix()
    {
        if (_localMatrixChanged)
        {
            var translation = Matrix.CreateTranslation(_position);
            var scale = Matrix.CreateScale(_scale);
            var rotation = Matrix.CreateFromQuaternion(_orientation);
            _localMatrixWithScale = scale * rotation * translation;
            _localMatrixNoScale = rotation * translation;
            _localMatrixChanged = false;
        }
    }

    /// <summary>The render scope this transform is attached to (ADR-0350), or null.</summary>
    public IRenderScope RenderScope => _render?.Scope;

    internal Vector3 LogicPosition => _position;

    internal Quaternion LogicOrientation => _orientation;

    internal Vector3 LogicScale => _scale;

    /// <summary>
    /// Attaches this transform to <paramref name="scope"/> (ADR-0350): from now on it keeps its state before and after each
    /// step of its clock, and returns their interpolation while the scope is open. The state before and after start equal
    /// to the current state. Returns the state to register on the clock.
    /// </summary>
    internal IRenderInterpolated AttachRenderScope(IRenderScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        _render = new LocalTransformRenderState(scope, this);
        return _render;
    }

    /// <summary>Detaches this transform from its render scope; returns the state to unregister, or null.</summary>
    internal IRenderInterpolated DetachRenderScope()
    {
        var render = _render;
        _render = null;
        return render;
    }

    /// <summary>
    /// The states of the last committed step of the render scope, before (<paramref name="previous"/>) and after
    /// (<paramref name="current"/>) it; false when this transform is not attached to a render scope.
    /// </summary>
    internal bool TryGetRenderStates(out RenderTransformSample previous, out RenderTransformSample current)
    {
        if (_render == null)
        {
            previous = default;
            current = default;
            return false;
        }

        _render.GetStates(out previous, out current);
        return true;
    }

    /// <summary>Puts back states read by <see cref="TryGetRenderStates"/>; nothing when this transform is not attached to a render scope.</summary>
    internal void RestoreRenderStates(in RenderTransformSample previous, in RenderTransformSample current)
    {
        _render?.SetStates(previous, current);
    }

    /// <summary>The logic state, read outside any render scope.</summary>
    internal RenderTransformSample LogicSample => new(_position, _orientation, _scale);

    /// <summary>Sets the state before and after the last step to the current state: the next drawing does not interpolate.</summary>
    public void ResetRenderInterpolation()
    {
        _render?.Reset(this);
    }

    public event EventHandler PositionChanged;
    public event EventHandler OrientationChanged;
    public event EventHandler ScaleChanged;
}
/// <summary>The state of a <see cref="LocalTransform"/> before and after the last step of its clock (ADR-0350).</summary>
internal sealed class LocalTransformRenderState : IRenderInterpolated
{
    private readonly LocalTransform _transform;
    private Vector3 _previousPosition;
    private Quaternion _previousOrientation;
    private Vector3 _previousScale;
    private Vector3 _currentPosition;
    private Quaternion _currentOrientation;
    private Vector3 _currentScale;
    private int _drawnVersion = -1;
    private float _drawnAlpha;
    private DrawnTransform _drawn;

    public LocalTransformRenderState(IRenderScope scope, LocalTransform transform)
    {
        Scope = scope;
        _transform = transform;
        Reset(transform);
    }

    public IRenderScope Scope { get; }

    public void CaptureStep(bool keepPrevious, float fromAlpha)
    {
        if (!keepPrevious)
        {
            if (fromAlpha >= 1f)
            {
                _previousPosition = _currentPosition;
                _previousOrientation = _currentOrientation;
                _previousScale = _currentScale;
            }
            else
            {
                // A step committed before the drawing reached the last one: draw on from where the drawing is.
                _previousPosition = Vector3.Lerp(_previousPosition, _currentPosition, fromAlpha);
                _previousOrientation = Quaternion.Slerp(_previousOrientation, _currentOrientation, fromAlpha);
                _previousScale = Vector3.Lerp(_previousScale, _currentScale, fromAlpha);
            }
        }

        ReadCurrent(_transform);
        _drawnVersion = -1;
    }

    public void Reset(LocalTransform transform)
    {
        ReadCurrent(transform);
        _previousPosition = _currentPosition;
        _previousOrientation = _currentOrientation;
        _previousScale = _currentScale;
        _drawnVersion = -1;
    }

    public void GetStates(out RenderTransformSample previous, out RenderTransformSample current)
    {
        previous = new RenderTransformSample(_previousPosition, _previousOrientation, _previousScale);
        current = new RenderTransformSample(_currentPosition, _currentOrientation, _currentScale);
    }

    public void SetStates(in RenderTransformSample previous, in RenderTransformSample current)
    {
        (_previousPosition, _previousOrientation, _previousScale) = (previous.Position, previous.Orientation, previous.Scale);
        (_currentPosition, _currentOrientation, _currentScale) = (current.Position, current.Orientation, current.Scale);
        _drawnVersion = -1;
    }

    /// <summary>The drawn state, computed once per render scope and alpha.</summary>
    public ref readonly DrawnTransform Drawn()
    {
        float alpha = Scope.Alpha;
        if (_drawnVersion != Scope.RenderScopeVersion || _drawnAlpha != alpha)
        {
            var position = Vector3.Lerp(_previousPosition, _currentPosition, alpha);
            var orientation = Quaternion.Slerp(_previousOrientation, _currentOrientation, alpha);
            var scale = Vector3.Lerp(_previousScale, _currentScale, alpha);
            var rotation = Matrix.CreateFromQuaternion(orientation);
            var translation = Matrix.CreateTranslation(position);
            _drawn = new DrawnTransform(
                position,
                orientation,
                scale,
                Matrix.CreateScale(scale) * rotation * translation,
                rotation * translation);
            _drawnVersion = Scope.RenderScopeVersion;
            _drawnAlpha = alpha;
        }

        return ref _drawn;
    }

    private void ReadCurrent(LocalTransform transform)
    {
        // Read outside any scope: the logic state.
        _currentPosition = transform.LogicPosition;
        _currentOrientation = transform.LogicOrientation;
        _currentScale = transform.LogicScale;
    }
}

/// <summary>A drawn local transform and its matrices.</summary>
internal readonly record struct DrawnTransform(Vector3 Position, Quaternion Orientation, Vector3 Scale, Matrix MatrixWithScale, Matrix MatrixNoScale);

/// <summary>A local transform at one step of a render clock: position, orientation and scale.</summary>
internal readonly record struct RenderTransformSample(Vector3 Position, Quaternion Orientation, Vector3 Scale)
{
    /// <summary>The local matrix with scale, composed as the drawn transform is.</summary>
    public Matrix ToMatrix() => Matrix.CreateScale(Scale) * Matrix.CreateFromQuaternion(Orientation) * Matrix.CreateTranslation(Position);

    /// <summary>The state between <paramref name="from"/> and <paramref name="to"/> at <paramref name="amount"/>, blended as a step drawn on from there.</summary>
    public static RenderTransformSample Blend(in RenderTransformSample from, in RenderTransformSample to, float amount)
    {
        return amount >= 1f
            ? to
            : new RenderTransformSample(
                Vector3.Lerp(from.Position, to.Position, amount),
                Quaternion.Slerp(from.Orientation, to.Orientation, amount),
                Vector3.Lerp(from.Scale, to.Scale, amount));
    }
}
