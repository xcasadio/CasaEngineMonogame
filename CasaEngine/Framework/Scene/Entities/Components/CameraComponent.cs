using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Scene.CameraShakes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// A camera that a <see cref="Rendering.RenderView"/> can look through. It tells its world when it stops being active
/// (<see cref="EntityComponent.OnDisable"/>): the game manager then moves a view whose camera went away to another active
/// camera of the world (ADR-0260).
/// </summary>
public abstract class CameraComponent : SceneComponent
{
    /// <summary>The near plane of a camera that carries no depth range when it joins a world.</summary>
    public const float DefaultNearPlane = 1.0f;

    /// <summary>The far plane of a camera that carries no depth range when it joins a world.</summary>
    public const float DefaultFarPlane = 1000.0f;

    protected Matrix _viewMatrix;
    protected Matrix _projectionMatrix;
    protected Viewport _viewport;
    protected float _viewDistance; // distance between the camera and the near far clip plane

    // The position and size the camera was authored with: those of its file, or the ones it first got from the window.
    // The window then resizes _viewport, but a save writes these.
    private Rectangle? _authoredBounds;
    protected bool _needToComputeProjectionMatrix;
    protected bool _needToComputeViewMatrix;

    /// <summary>
    /// The number of cuts of this camera (ADR-0394 D11): raised by <see cref="SceneComponent.ResetInterpolation"/> on the camera
    /// or on the root of its entity, and by the cut of a camera shot of a cutscene, with or without a clock. A reader compares it
    /// with the value it last saw: after a cut the next picture has no continuity with the previous one.
    /// </summary>
    internal int CutCount { get; private set; }

    /// <summary>Notes a cut of this camera: see <see cref="CutCount"/>.</summary>
    internal void NoteCut() => CutCount = unchecked(CutCount + 1);

    /// <summary>Takes back the last <see cref="NoteCut"/>, when the camera returns to where it was before any picture of it.</summary>
    internal void ForgetCut() => CutCount = unchecked(CutCount - 1);

    // The offsets of the view, one per shake; null until the first one (ADR-0417).
    private List<CameraOffsetLayer> _offsets;

    /// <summary>
    /// The eye of <see cref="UnshakenViewMatrix"/>: what the light sort and the probe choice are given, and the shaders with the
    /// shakes added (ADR-0417). It leaves <see cref="SceneComponent.Position"/> under a scaled parent, which the view ignores (ADR-0432).
    /// </summary>
    internal Vector3 EyePosition => WorldMatrixNoScale.Translation;

    /// <summary>
    /// The view to draw with: that of the pose of the camera, offset by its shakes (ADR-0417). Without a shake it is exactly
    /// <see cref="UnshakenViewMatrix"/>. The transform of the camera never holds a shake.
    /// </summary>
    public Matrix ViewMatrix
    {
        get
        {
            CameraShakeOffset shake = ShakeOffset;
            return shake.IsZero ? UnshakenViewMatrix : UnshakenViewMatrix * shake.ToViewMatrix();
        }
    }

    /// <summary>
    /// The sum of the shakes of this camera, in its axes: inside the render scope of the clock of a shake, the drawn offset of
    /// this shake.
    /// </summary>
    internal CameraShakeOffset ShakeOffset
    {
        get
        {
            CameraShakeOffset sum = default;
            if (_offsets != null)
            {
                for (int index = 0; index < _offsets.Count; index++)
                {
                    sum += _offsets[index].Drawn;
                }
            }

            return sum;
        }
    }

    internal void AddOffset(CameraOffsetLayer offset) => (_offsets ??= new List<CameraOffsetLayer>(4)).Add(offset);

    internal void RemoveOffset(CameraOffsetLayer offset) => _offsets.Remove(offset);

    /// <summary>The view of the pose of the camera, without its shakes: for a decision that must not flicker with them.</summary>
    internal Matrix UnshakenViewMatrix
    {
        get
        {
            if (TryGetPresentedLocalMatrix(out var presented))
            {
                return Matrix.Invert(ComposeWorldMatrixNoScale(presented));
            }

            if (_needToComputeViewMatrix || IsViewOutOfDate())
            {
                ComputeViewMatrix();
                _needToComputeViewMatrix = false;
            }

            return _viewMatrix;
        }
    }

    public Matrix ProjectionMatrix
    {
        get
        {
            if (TryGetPresentedProjection(out var projection))
            {
                return projection;
            }

            if (_needToComputeProjectionMatrix || IsProjectionOutOfDate())
            {
                ComputeProjectionMatrix();
                _needToComputeProjectionMatrix = false;
            }

            return _projectionMatrix;
        }
    }

    public Viewport Viewport => _viewport;

    /// <summary>What a save writes: the authored position and size of the viewport with its current depth range.</summary>
    internal Viewport AuthoredViewport => _authoredBounds is { } bounds
        ? new Viewport(bounds) { MinDepth = _viewport.MinDepth, MaxDepth = _viewport.MaxDepth }
        : _viewport;

    public float ViewDistance => _viewDistance;

    public float NearPlane
    {
        get => TryGetPresentedDepthRange(out var near, out _) ? near : _viewport.MinDepth;
        set
        {
            _viewport.MinDepth = Math.Clamp(value, 0.001f, Math.Max(0.0011f, _viewport.MaxDepth - 0.001f));
            _viewDistance = _viewport.MaxDepth - _viewport.MinDepth;
            _needToComputeProjectionMatrix = true;
        }
    }

    public float FarPlane
    {
        get => TryGetPresentedDepthRange(out _, out var far) ? far : _viewport.MaxDepth;
        set
        {
            _viewport.MaxDepth = Math.Max(value, _viewport.MinDepth + 0.001f);
            _viewDistance = _viewport.MaxDepth - _viewport.MinDepth;
            _needToComputeProjectionMatrix = true;
        }
    }

    protected CameraComponent()
    {
        _needToComputeProjectionMatrix = true;
        _needToComputeViewMatrix = true;
    }

    protected CameraComponent(CameraComponent other) : base(other)
    {
        _needToComputeProjectionMatrix = true;
        _needToComputeViewMatrix = true;

        _viewport = other._viewport;
        _authoredBounds = other._authoredBounds;
        _viewDistance = other._viewDistance;
    }

    protected override void InitializePrivate()
    {
        base.InitializePrivate();
    }

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);

        _viewport.Width = Owner.World.Game.ScreenSizeWidth;
        _viewport.Height = Owner.World.Game.ScreenSizeHeight;
        KeepAuthoredBounds();

        // The camera keeps the depth range it already carries, loaded from its data or set through NearPlane and
        // FarPlane. A camera that carries none (0 and 0, a camera created by code or an old file) gets the default.
        if (!IsValidDepthRange(_viewport.MinDepth, _viewport.MaxDepth))
        {
            if (_viewport.MinDepth != 0f || _viewport.MaxDepth != 0f)
            {
                Logs.WriteWarning(
                    $"Camera '{Name}' of entity '{Owner?.Name}': the depth range {_viewport.MinDepth}..{_viewport.MaxDepth} is not valid " +
                    $"(the near plane must be above 0 and the far plane above the near plane). The camera uses {DefaultNearPlane}..{DefaultFarPlane}.");
            }

            _viewport.MinDepth = DefaultNearPlane;
            _viewport.MaxDepth = DefaultFarPlane;
        }

        _viewDistance = _viewport.MaxDepth - _viewport.MinDepth;
        _needToComputeProjectionMatrix = true;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        Owner?.World?.NotifyCameraDeactivated(this);
    }

    /// <summary>
    /// True when a camera can keep this depth range: the near plane above 0 and the far plane above the near plane.
    /// An infinite far plane is valid; a NaN is not.
    /// </summary>
    public static bool IsValidDepthRange(float nearPlane, float farPlane)
    {
        return nearPlane > 0f && farPlane > nearPlane;
    }

    /// <summary>
    /// True when the view must be recomputed although nothing set the flag: for a camera whose view follows a state it is
    /// not told about, such as the world transform of its component. Consulted at each read of <see cref="ViewMatrix"/>.
    /// </summary>
    protected virtual bool IsViewOutOfDate()
    {
        return false;
    }

    /// <summary>
    /// True when the projection must be recomputed although nothing set the flag: for a camera whose projection follows a state
    /// it is not told about. Consulted at each read of <see cref="ProjectionMatrix"/>.
    /// </summary>
    protected virtual bool IsProjectionOutOfDate()
    {
        return false;
    }

    internal virtual bool TryGetPresentedDepthRange(out float near, out float far)
    {
        near = far = default;
        return false;
    }

    internal virtual bool TryGetPresentedProjection(out Matrix projection)
    {
        projection = default;
        return false;
    }

    protected abstract void ComputeProjectionMatrix();
    protected abstract void ComputeViewMatrix();
    public abstract void SetPositionAndTarget(Vector3 position, Vector3 target);

    public override void OnScreenResized(int width, int height)
    {
        _viewport.Width = width;
        _viewport.Height = height;
        _needToComputeProjectionMatrix = true;
    }

    /// <summary>Draws nothing: its box only marks its place (ADR-0274).</summary>
    internal override bool DrawsContent => false;

    /// <summary>A small box on the camera itself (ADR-0152): it follows the world transform of the camera.</summary>
    public override BoundingBox GetBoundingBox()
    {
        return new BoundingBox(-Vector3.One, Vector3.One).Transform(WorldMatrixNoScale);
    }

    // What the messages about the data of this camera call it.
    private protected string MessageOwner => $"{GetType().Name} '{Name}' of entity '{Entity.LoadingEntity}'";

    public override void Load(JObject element)
    {
        base.Load(element);
        _viewport = element.ReadOptional("viewport", MessageOwner, JsonHelper.GetViewPort, _viewport);
        _viewDistance = _viewport.MaxDepth - _viewport.MinDepth;
        KeepAuthoredBounds();
    }

    // Only the first real size counts: an empty one says nothing about what the author wants.
    private void KeepAuthoredBounds()
    {
        if (_authoredBounds == null && _viewport.Width > 0 && _viewport.Height > 0)
        {
            _authoredBounds = _viewport.Bounds;
        }
    }

}