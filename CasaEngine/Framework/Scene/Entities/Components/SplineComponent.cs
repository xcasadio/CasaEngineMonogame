using System.ComponentModel;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Math.Geometry;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Places a <see cref="Splines.Spline"/> in the world: the one of a <c>.spline</c> asset, or one made by code
/// (<see cref="RuntimeSpline"/>). It draws nothing. The curve of an asset is shared: every component that places it, and the
/// editor, see the same instance, so a game that changes its curve sets a <see cref="Splines.Spline.Clone"/> as
/// <see cref="RuntimeSpline"/> (ADR-0392).
/// <para/>
/// The points are in the local space of the component. A reader compares <see cref="Revision"/> once per update, and builds a
/// preview while <see cref="IsEditing"/> is true, everything otherwise. After a preview it also builds everything once
/// <see cref="IsEditing"/> is false, even if the revision did not move (<see cref="Splines.Spline"/>).
/// </summary>
[DisplayName("Spline")]
public class SplineComponent : SceneComponent
{
    // Steps per segment of the sampled curve the bounds hold.
    private const int BoundsStepsPerSegment = 32;

    private Guid _splineAssetId = Guid.Empty;
    private Spline _runtimeSpline;

    // Set between InitializeWithWorld and Detach: only then does the component hold its asset and listen to its curve.
    private bool _isInWorld;
    private AssetContentManager _assetContentManager;
    private AssetHandle<SplineAsset> _splineHandle;
    private Spline _followedSpline;

    private Spline _boundsSpline;
    private int _boundsRevision;
    private BoundingBox _localBounds;

    public SplineComponent()
    {
    }

    protected SplineComponent(SplineComponent other)
        : base(other)
    {
        _splineAssetId = other._splineAssetId;
        _runtimeSpline = other._runtimeSpline;
    }

    /// <summary>The <c>.spline</c> asset to place. It is held while the component is in a world, and may be changed there.</summary>
    [SerializedProperty("spline_asset_id")]
    public Guid SplineAssetId
    {
        get => _splineAssetId;
        set
        {
            if (_splineAssetId == value)
            {
                return;
            }

            _splineAssetId = value;
            if (_isInWorld)
            {
                var previous = Spline;
                ReleaseAsset();
                AcquireAsset();
                OnSplineMayBeReplaced(previous);
            }
        }
    }

    /// <summary>
    /// The curve placed by the component: <see cref="RuntimeSpline"/> when it is set, otherwise the one of the asset. Null
    /// without either, outside a world, and when the asset cannot be loaded.
    /// </summary>
    [Browsable(false)]
    public Spline Spline => _runtimeSpline ?? (_splineHandle is { IsDisposed: false } ? _splineHandle.Asset.Spline : null);

    /// <summary>
    /// A curve of this component alone, which takes precedence over the asset; null to come back to the asset. Never saved. A
    /// clone of the component refers to the same curve.
    /// </summary>
    [Browsable(false)]
    public Spline RuntimeSpline
    {
        get => _runtimeSpline;
        set
        {
            var previous = Spline;
            _runtimeSpline = value;
            OnSplineMayBeReplaced(previous);
        }
    }

    /// <summary>
    /// Moves when the curve changes while the component is in a world, and when another curve takes its place. Compare it for
    /// equality only.
    /// </summary>
    [Browsable(false)]
    public int Revision { get; private set; }

    /// <summary>True while an edit session is open on the curve.</summary>
    [Browsable(false)]
    public bool IsEditing => Spline?.IsEditing ?? false;

    /// <summary>
    /// Relays <see cref="Splines.Spline.Changed"/> while the component is in a world, and reports
    /// <see cref="SplineChangeKind.Committed"/> when another curve takes the place of the current one, the first one included.
    /// Raise a flag there, do not rebuild. Nothing is raised when the component leaves its world.
    /// </summary>
    public event Action<SplineComponent, SplineChangeKind> SplineChanged;

    /// <summary>Draws nothing: its box only marks its place (ADR-0274).</summary>
    internal override bool DrawsContent => false;

    public override SplineComponent Clone() => new(this);

    /// <summary>A position on the curve, in world space. Allocates nothing.</summary>
    /// <exception cref="InvalidOperationException">The component has no curve.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The place is not on the curve.</exception>
    public Vector3 EvaluateWorldPosition(SplineLocation location)
    {
        var spline = Spline ?? throw new InvalidOperationException($"The spline component '{Name}' has no spline.");
        return Vector3.Transform(spline.EvaluatePosition(location), WorldMatrixWithScale);
    }

    /// <summary>The unit direction of travel in world space; false without a curve or where it has no direction. Allocates nothing.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The place is not on the curve.</exception>
    public bool TryEvaluateWorldDirection(SplineLocation location, out Vector3 direction)
    {
        var spline = Spline;
        if (spline != null && spline.TryEvaluateDirection(location, out var localDirection))
        {
            direction = Vector3.TransformNormal(localDirection, WorldMatrixWithScale);
            float length = direction.Length();
            if (length > 0f && float.IsFinite(length))
            {
                direction /= length;
                return true;
            }
        }

        direction = Vector3.Zero;
        return false;
    }

    /// <summary>The box of the sampled curve; the small default box when there is no segment.</summary>
    public override BoundingBox GetBoundingBox()
    {
        var spline = Spline;
        if (spline == null || spline.SegmentCount == 0)
        {
            return base.GetBoundingBox();
        }

        if (!ReferenceEquals(_boundsSpline, spline) || _boundsRevision != spline.Revision)
        {
            _localBounds = ComputeLocalBounds(spline);
            _boundsSpline = spline;
            _boundsRevision = spline.Revision;
        }

        return _localBounds.Transform(WorldMatrixWithScale);
    }

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);

        var assetContentManager = world.Game?.AssetContentManager;
        if (_isInWorld && ReferenceEquals(_assetContentManager, assetContentManager))
        {
            // Entered again without leaving: the asset is held, or its error is already reported.
            return;
        }

        ReleaseAsset();
        _isInWorld = true;
        _assetContentManager = assetContentManager;
        AcquireAsset();

        // A curve set by code may have changed before the component listened to it: reported as a replacement too.
        OnSplineMayBeReplaced(previous: null);
    }

    /// <summary>Gives the asset back and stops listening to the curve. A curve set by code is kept.</summary>
    public override void Detach()
    {
        var previous = Spline;
        ReleaseAsset();
        _isInWorld = false;
        _assetContentManager = null;
        Follow(null);
        ForgetBounds();
        if (!ReferenceEquals(previous, Spline))
        {
            MoveRevision();
        }

        base.Detach();
    }

    private void AcquireAsset()
    {
        if (_splineAssetId == Guid.Empty)
        {
            return;
        }

        try
        {
            if (_assetContentManager == null)
            {
                throw new InvalidOperationException("The world has no asset manager.");
            }

            _splineHandle = _assetContentManager.Acquire<SplineAsset>(_splineAssetId);
        }
        catch (Exception exception)
        {
            // Reported, not thrown: the world goes on loading, and the Inspector may set any identifier.
            Logs.WriteError($"The spline component '{Name}' of the entity '{Owner?.Name}' cannot load the spline asset '{_splineAssetId}': {exception.Message}");
        }
    }

    private void ReleaseAsset()
    {
        _splineHandle?.Dispose();
        _splineHandle = null;
    }

    private void OnSplineMayBeReplaced(Spline previous)
    {
        var spline = Spline;
        Follow(_isInWorld ? spline : null);
        if (!ReferenceEquals(previous, spline))
        {
            ForgetBounds();
            MoveRevision();
            RaiseSplineChanged(SplineChangeKind.Committed);
        }
    }

    private void Follow(Spline spline)
    {
        if (ReferenceEquals(_followedSpline, spline))
        {
            return;
        }

        if (_followedSpline != null)
        {
            _followedSpline.Changed -= OnFollowedSplineChanged;
        }

        _followedSpline = spline;
        if (spline != null)
        {
            spline.Changed += OnFollowedSplineChanged;
        }
    }

    private void OnFollowedSplineChanged(Spline spline, SplineChangeKind kind)
    {
        MoveRevision();
        RaiseSplineChanged(kind);
    }

    // Every handler sees the change, as with Spline.Changed.
    private void RaiseSplineChanged(SplineChangeKind kind)
    {
        var errors = new SplineHandlerErrors();
        foreach (var handler in Delegate.EnumerateInvocationList(SplineChanged))
        {
            try
            {
                handler(this, kind);
            }
            catch (Exception exception)
            {
                errors.Add(exception);
            }
        }

        errors.ThrowIfAny();
    }

    private void MoveRevision()
    {
        unchecked
        {
            Revision++;
        }

        MarkBoundingBoxDirty();
    }

    // The cache would otherwise keep a curve nobody uses any more.
    private void ForgetBounds() => _boundsSpline = null;

    private static BoundingBox ComputeLocalBounds(Spline spline)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (int segment = 0; segment < spline.SegmentCount; segment++)
        {
            for (int step = 0; step <= BoundsStepsPerSegment; step++)
            {
                var position = spline.EvaluatePosition(segment, step / (float)BoundsStepsPerSegment);
                min = Vector3.Min(min, position);
                max = Vector3.Max(max, position);
            }
        }

        return new BoundingBox(min, max);
    }
}
