using CasaEngine.Core.Logging;
using System.ComponentModel;
using CasaEngine.Core.Serialization;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ParallaxLayers;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Engine.Geometry;
using CasaEngine.Framework.Physics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

[DisplayName("Static Sprite")]
public class StaticSpriteComponent : SceneComponent, ICollideableComponent, IComponentDrawable, IBoundingBoxable
{
    private Sprite _sprite;
    private SpriteData _spriteData;

    /// <summary>False while no sprite is loaded: nothing is drawn then.</summary>
    internal bool HasSprite => _spriteData != null;

    // Name read from the data. It is resolved in InitializeWithWorld, once the world (and so the asset manager) is known:
    // Load runs before the component is attached to its entity.
    private string _spriteDataName;
    private Guid _spriteAssetId = Guid.Empty;
    // True when the id is a choice, of the author or of the file: only then is it saved. Else the file keeps the name only.
    private bool _isAssetChosen;
    // The asset the name gave when nothing was chosen: going back to it is going back to no choice.
    private Guid _assetOfName;
    // Between InitializeWithWorld and Detach, when a chosen asset can be loaded.
    private bool _isInWorld;

    // ADR-0037: the sprite data is a shared asset, held through a counted handle for as long as the
    // component references it and given back in ReleaseSpriteAssetHandles (InitializeWithWorld's reset,
    // a reload, and Detach). The Sprite itself is disposed there too: it holds the sheet texture.
    private AssetHandle<SpriteData> _spriteDataHandle;
    private SpriteRendererComponent _spriteRendererComponent;
    private DepthSortable2DComponent _depthSortable2DComponent;
    private readonly List<(Collision2d, PhysicsBody)> _collisionObjects = new();

    // In the order of _collisionObjects: the rotation of the volume at the last update, and the scale its shape was built
    // with.
    private readonly List<(float Rotation, Vector3 Scale)> _collisionSizes = new();

    // True while bodies are wanted but the sprite has no size on an axis: Update builds them once it has one.
    private bool _collisionsAwaitSize;

    // A body built once a sprite of no size has one starts at whatever size it had then. Such a sprite follows its scale from
    // then on, through the bodies it rebuilds too.
    private bool _followsScale;

    // Motion in progress (C2): straight line to the target at a constant speed, advanced in Update by the received time.
    private bool _isMoving;
    private Vector3 _moveStart;
    private Vector2 _moveDirection;
    private Vector2 _moveTarget;
    private float _moveSpeed;
    private float _moveDistance;
    private float _moveElapsed;

    // Tint in progress (C2): linear from the start colour to the target over the duration.
    private bool _isTinting;
    private Color _tintStart;
    private Color _tintTarget;
    private float _tintDuration;
    private float _tintElapsed;
    private IPhysicsWorld _physicsWorldContext;
    private float _colorScale = 1f;
    private SpriteBillboardMode _billboard;

    public PhysicsType PhysicsType { get; }

    public HashSet<Collision> Collisions { get; } = new();

    /// <summary>Tint passed to the renderer. White (no tint) by default.</summary>
    public Color Color { get; set; } = Color.White;

    /// <summary>
    /// Blend mode of the whole sprite. <see cref="SpriteBlendMode.Opaque"/> (the default) keeps the plain draw path;
    /// any other mode is applied to the whole sprite, without the per-texel semi-transparency of <see cref="SpritePsxSemiTransparency"/>,
    /// and makes a sprite without a sort key <see cref="Translucent"/>.
    /// </summary>
    public SpriteBlendMode BlendMode { get; set; } = SpriteBlendMode.Opaque;

    /// <summary>
    /// Order among sprites of the same z (ADR-0131): at equal z the smaller value is drawn first, so the larger one is drawn
    /// over it. 0 by default, which keeps the plain draw calls. No effect on a sprite sorted by a sort key.
    /// </summary>
    public int DrawOrder { get; set; }

    /// <summary>
    /// A sprite that blends over what lies behind it (ADR-0170): it tests depth without writing it, and is drawn after the
    /// sprites that are not translucent. A sprite sorted by a sort key keeps the place of its key (ADR-0571). False by default.
    /// Without a sort key, a <see cref="BlendMode"/> other than <see cref="SpriteBlendMode.Opaque"/> has the same effect.
    /// </summary>
    public bool Translucent { get; set; }

    /// <summary>
    /// Draws the sprite with the screen texel snap (ADR-0301): the texel of each pixel is chosen from the position of the pixel
    /// on the screen, on the grid the sprite projects to. Sprites at different depths that project to the same rectangle with
    /// the same texel size then pick the same texel at every pixel, at any non-integer scale. A sprite that does not project to
    /// an axis-aligned rectangle with a constant texel size is drawn without the snap, with one warning. False by default.
    /// </summary>
    public bool ScreenTexelSnap { get; set; }

    /// <summary>
    /// Factor of the red, green and blue channels of <see cref="Color"/> on the texture (ADR-0171), from
    /// <see cref="SpriteRendererComponent.MinColorScale"/> to <see cref="SpriteRendererComponent.MaxColorScale"/>. 1 by
    /// default; above 1 the sprite is brighter than its texture, saturating in the render target.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is NaN or outside 0..2.</exception>
    public float ColorScale
    {
        get => _colorScale;
        set
        {
            if (!SpriteRendererComponent.IsValidColorScale(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The colour scale must be a number from 0 to 2.");
            }

            _colorScale = value;
        }
    }

    /// <summary>
    /// How the sprite turns toward the camera when drawn (ADR-0452). <see cref="SpriteBillboardMode.None"/> (the default)
    /// draws it with its world transform; <see cref="SpriteBillboardMode.FaceCamera"/> draws it, in each view, with the
    /// rotation of the camera of that view, its world position and scale kept. Only the drawing changes: the transform, the
    /// collisions and the sort key of the component do not. Its bounding box then holds the quad in any orientation.
    /// </summary>
    public SpriteBillboardMode Billboard
    {
        get => _billboard;
        set
        {
            if (_billboard == value)
            {
                return;
            }

            _billboard = value;
            IsBoundingBoxDirty = true;
        }
    }

    /// <summary>The data of the sprite shown; null while none is resolved.</summary>
    internal SpriteData LoadedSpriteData => _spriteData;

    /// <summary>Name of the sprite read from the data, until the sprite itself is resolved in <see cref="InitializeWithWorld"/>.</summary>
    internal string PendingSpriteDataName => _spriteDataName;

    /// <summary>The asset id the world file keeps (ADR-0524), <see cref="Guid.Empty"/> when it keeps the name only.</summary>
    internal Guid ChosenSpriteAssetId => _isAssetChosen ? _spriteAssetId : Guid.Empty;

    /// <summary>
    /// The sprite asset shown. Set on a component that is in a world, it loads at once (ADR-0524); outside a world it is
    /// loaded during <see cref="InitializeWithWorld"/>. <see cref="Guid.Empty"/> shows nothing.
    /// </summary>
    public Guid SpriteAssetId
    {
        get => _spriteAssetId;
        set => SelectSpriteAsset(value);
    }

    public StaticSpriteComponent()
    {

    }

    public StaticSpriteComponent(StaticSpriteComponent other) : base(other)
    {
        _spriteData = other._spriteData;
        _spriteDataName = other._spriteDataName;
        _spriteAssetId = other._spriteAssetId;
        _isAssetChosen = other._isAssetChosen;
        _assetOfName = other._assetOfName;
        Color = other.Color;
        BlendMode = other.BlendMode;
        DrawOrder = other.DrawOrder;
        Translucent = other.Translucent;
        ScreenTexelSnap = other.ScreenTexelSnap;
        _colorScale = other._colorScale;
        _billboard = other._billboard;
    }

    protected override void InitializePrivate()
    {
        base.InitializePrivate();
    }

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);

        // ADR-0250: a repeated entry gives back the collisions of the previous one, in the physics world that holds them,
        // before taking the physics world of this entry.
        RemoveCollisions();

        _spriteRendererComponent = Owner.World.Game.GetGameComponent<SpriteRendererComponent>();
    _depthSortable2DComponent = Owner.GetComponent<DepthSortable2DComponent>();
        _physicsWorldContext = Owner.World.PhysicsWorld;
        _isInWorld = true;

        if (_sprite != null)
        {
            AddCollisions();
            return;
        }

        // The id names one asset, a name may be shared by several: the id wins when the catalog knows it.
        var chosenAsset = _spriteAssetId != Guid.Empty ? AssetCatalog.Get(_spriteAssetId) : null;
        if (chosenAsset != null)
        {
            LoadSpriteData(chosenAsset);
        }
        else if (!string.IsNullOrEmpty(_spriteDataName))
        {
            LoadSpriteData(_spriteDataName);
        }
        else if (_spriteAssetId != Guid.Empty)
        {
            _spriteDataHandle = Owner.World.Game.AssetContentManager.Acquire<SpriteData>(_spriteAssetId);
            _spriteData = _spriteDataHandle.Asset;
            _sprite = Sprite.Create(_spriteData, Owner.World.Game.AssetContentManager);
            AddCollisions();
            IsBoundingBoxDirty = true;
        }
    }

    public override void Detach()
    {
        // ADR-0250: the bodies leave the simulation (and give back their shape) while the physics world is still known:
        // a body left behind would make the contact dispatch read a component without owner (audit L39).
        RemoveCollisions();
        ReleaseSpriteAssetHandles();
        _physicsWorldContext = null;
        _isInWorld = false;
        base.Detach();
    }

    /// <summary>Gives back the sprite data hold and disposes the sprite (its sheet texture hold with it).</summary>
    private void ReleaseSpriteAssetHandles()
    {
        _sprite?.Dispose();
        _sprite = null;
        _spriteDataHandle?.Dispose();
        _spriteDataHandle = null;
    }

    public override StaticSpriteComponent Clone()
    {
        return new StaticSpriteComponent(this);
    }

    /// <summary>True while a motion started by <see cref="StartMove"/> has not arrived nor been stopped.</summary>
    public bool IsMoving => _isMoving;

    /// <summary>True while a tint started by <see cref="StartTint"/> has not ended nor been stopped.</summary>
    public bool IsTinting => _isTinting;

    /// <summary>
    /// Moves the sprite from its current X and Y to the target at a constant speed, in world units per second of the
    /// time received by <see cref="Update"/> (so the scaled game time). Z does not change. The target is set exactly on
    /// arrival. Replaces a motion in progress. A target equal to the current position is set at once.
    /// </summary>
    public void StartMove(Vector2 target, float speed)
    {
        if (!(speed > 0.0f) || float.IsInfinity(speed))
        {
            throw new ArgumentOutOfRangeException(nameof(speed), speed, "The speed must be a finite number greater than 0.");
        }

        if (!float.IsFinite(target.X) || !float.IsFinite(target.Y))
        {
            throw new ArgumentOutOfRangeException(nameof(target), target, "The target must be finite.");
        }

        var start = Position;
        var delta = target - new Vector2(start.X, start.Y);
        var distance = delta.Length();
        if (distance <= 0.0f)
        {
            _isMoving = false;
            Position = new Vector3(target.X, target.Y, start.Z);
            return;
        }

        _moveStart = start;
        _moveTarget = target;
        _moveDirection = delta / distance;
        _moveDistance = distance;
        _moveSpeed = speed;
        _moveElapsed = 0.0f;
        _isMoving = true;
    }

    /// <summary>
    /// Changes <see cref="Color"/> linearly from its current value to the target over the duration in seconds of the
    /// time received by <see cref="Update"/>. The target is set exactly at the end; a duration of 0 sets it at once.
    /// Replaces a tint in progress.
    /// </summary>
    public void StartTint(Color target, float duration)
    {
        if (!(duration >= 0.0f) || float.IsInfinity(duration))
        {
            throw new ArgumentOutOfRangeException(nameof(duration), duration, "The duration must be a finite number of at least 0.");
        }

        if (duration == 0.0f)
        {
            _isTinting = false;
            Color = target;
            return;
        }

        _tintStart = Color;
        _tintTarget = target;
        _tintDuration = duration;
        _tintElapsed = 0.0f;
        _isTinting = true;
    }

    /// <summary>Stops the motion in progress, if any, where the sprite is.</summary>
    public void StopMove()
    {
        _isMoving = false;
    }

    /// <summary>Stops the tint in progress, if any, on the current colour.</summary>
    public void StopTint()
    {
        _isTinting = false;
    }

    /// <summary>Stops both the motion and the tint. A show or a hide of the sprite does this.</summary>
    public void StopMotionAndTint()
    {
        _isMoving = false;
        _isTinting = false;
    }

    /// <summary>
    /// The start and the target of a motion in progress are world positions, so they travel with the entity (ADR-0323):
    /// the motion goes on from the shifted position toward the shifted target instead of snapping back by the offset.
    /// </summary>
    internal override void OnEntityShifted(Vector3 offset)
    {
        base.OnEntityShifted(offset);
        if (!_isMoving)
        {
            return;
        }

        _moveStart += offset;
        _moveTarget += new Vector2(offset.X, offset.Y);
    }

    private void AdvanceMove(float elapsedTime)
    {
        _moveElapsed += elapsedTime;
        var travelled = _moveSpeed * _moveElapsed;
        var z = _moveStart.Z;
        if (travelled >= _moveDistance)
        {
            _isMoving = false;
            Position = new Vector3(_moveTarget.X, _moveTarget.Y, z);
            return;
        }

        Position = new Vector3(_moveStart.X + _moveDirection.X * travelled, _moveStart.Y + _moveDirection.Y * travelled, z);
    }

    private void AdvanceTint(float elapsedTime)
    {
        _tintElapsed += elapsedTime;
        if (_tintElapsed >= _tintDuration)
        {
            _isTinting = false;
            Color = _tintTarget;
            return;
        }

        var t = _tintElapsed / _tintDuration;
        Color = new Color(
            LerpChannel(_tintStart.R, _tintTarget.R, t),
            LerpChannel(_tintStart.G, _tintTarget.G, t),
            LerpChannel(_tintStart.B, _tintTarget.B, t),
            LerpChannel(_tintStart.A, _tintTarget.A, t));
    }

    private static byte LerpChannel(byte from, byte to, float t)
    {
        return (byte)MathF.Round(from + (to - from) * t, MidpointRounding.AwayFromZero);
    }

    internal override void OnMovedByPhysics()
    {
        base.OnMovedByPhysics();

        foreach (var (collision2d, collisionObject) in _collisionObjects)
        {
            PlaceBody(collisionObject, collision2d);
        }
    }

    public override void Update(float elapsedTime)
    {
        if (_isMoving)
        {
            AdvanceMove(elapsedTime);
        }

        if (_isTinting)
        {
            AdvanceTint(elapsedTime);
        }

        foreach (var (collision2d, collisionObject) in _collisionObjects)
        {
            PlaceBody(collisionObject, collision2d);
        }

        if (_collisionsAwaitSize && HasSize())
        {
            AddCollisions();
        }

        // After the pose: a new shape takes its bounds from it.
        ResizeBodies();

        base.Update(elapsedTime);
    }

    public override BoundingBox GetBoundingBox()
    {
        const float length = 0.5f;
        var local = _spriteData != null
            ? SpriteDataBoundsCalculator.CalculateLocalBounds(_spriteData)
            : new BoundingBox(Vector3.One * -length, Vector3.One * length);
        var world = WorldMatrixWithScale;
        return _billboard == SpriteBillboardMode.FaceCamera ? GetFaceCameraBounds(local, in world) : local.Transform(world);
    }

    /// <summary>
    /// The box that holds <paramref name="local"/> in any orientation about the origin of <paramref name="world"/> (ADR-0452):
    /// a cube around the world position, of half side the largest distance from the origin to a corner of the local box
    /// scaled by the lengths of the world axes.
    /// </summary>
    internal static BoundingBox GetFaceCameraBounds(BoundingBox local, in Matrix world)
    {
        float scaleX = new Vector3(world.M11, world.M12, world.M13).Length();
        float scaleY = new Vector3(world.M21, world.M22, world.M23).Length();
        float scaleZ = new Vector3(world.M31, world.M32, world.M33).Length();
        float x = MathF.Max(MathF.Abs(local.Min.X), MathF.Abs(local.Max.X)) * scaleX;
        float y = MathF.Max(MathF.Abs(local.Min.Y), MathF.Abs(local.Max.Y)) * scaleY;
        float z = MathF.Max(MathF.Abs(local.Min.Z), MathF.Abs(local.Max.Z)) * scaleZ;
        float radius = MathF.Sqrt(x * x + y * y + z * z);
        var extent = new Vector3(radius);
        return new BoundingBox(world.Translation - extent, world.Translation + extent);
    }

    // Draw does not draw the children, so the shadow walk does not visit them either.
    internal override void SubmitShadowCasters()
    {
    }

    public override void Draw(float elapsedTime)
    {
        if (_spriteData == null || _sprite?.Texture?.Resource == null)
        {
            return;
        }

        Submit(_spriteRendererComponent.GraphicsDevice.ScissorRectangle);
    }

    /// <summary>
    /// Queues the sprite on the renderer, placed by the world transform of this component: position, orientation and
    /// scale, parents included (ADR-0151). A sprite sorted by a <see cref="DepthSortable2DComponent"/> goes through its
    /// sort key; any other goes through the z of its transform, then its draw order. In <see cref="SpriteBillboardMode.FaceCamera"/>
    /// the renderer replaces the rotation by the one of the camera of each view at its flush, the mirrors kept (ADR-0452). A
    /// mirrored sprite is drawn two sided (ADR-0457). The root sprite of an entity with a <see cref="ParallaxLayerComponent"/>
    /// is queued where the view being drawn shows the layer, and not at all when that view cannot show it (ADR-0612).
    /// </summary>
    internal void Submit(Rectangle scissorRectangle)
    {
        Matrix worldTransform = WorldMatrixWithScale;
        bool faceCamera = _billboard == SpriteBillboardMode.FaceCamera;
        bool mirrorX = false;
        bool mirrorY = false;
        if (faceCamera)
        {
            GetScaleMirrors(out mirrorX, out mirrorY);
        }

        bool isMoved = false;
        bool isRepeated = false;
        Vector3 shift = Vector3.Zero;
        LayerRepeat repeat = default;
        if (ActingLayer is { } layer && Owner.World?.CurrentRenderFrame is { } frame)
        {
            isRepeated = layer.IsRepeated;
            if (!TryPlaceLayer(layer, in frame, ref worldTransform, out shift, out repeat))
            {
                return;
            }

            isMoved = true;
        }

        // As for a tile map (ADR-0440): a negative determinant winds the quad the other way. Facing the camera, the drawn
        // matrix keeps the X and Y mirrors only: one of them alone winds the quad the other way.
        _spriteRendererComponent.SubmissionTwoSided = faceCamera ? mirrorX != mirrorY : worldTransform.Determinant() < 0f;
        try
        {
            Queue(in worldTransform, scissorRectangle, faceCamera, mirrorX, mirrorY, isMoved);
            if (isMoved)
            {
                _spriteRendererComponent.SetLastSpriteLayerShift(shift);
            }

            if (isRepeated)
            {
                _spriteRendererComponent.RepeatLastSprite(in repeat);
            }
        }
        finally
        {
            _spriteRendererComponent.SubmissionTwoSided = false;
        }
    }

    // The mirrors of the scales that the world matrix composes, axis by axis, rotations aside (ADR-0452). An attachment of
    // absolute scale ends the chain: nothing above it scales what is under it.
    internal void GetScaleMirrors(out bool mirrorX, out bool mirrorY)
    {
        mirrorX = false;
        mirrorY = false;
        for (SceneComponent component = this; component != null; component = component.SpatialParent)
        {
            var scale = component.LocalScale;
            mirrorX ^= scale.X < 0f;
            mirrorY ^= scale.Y < 0f;
            if (component is BoneAttachmentComponent { AbsoluteScale: true })
            {
                break;
            }
        }
    }

    // The layer that moves or repeats this sprite, or null.
    private ParallaxLayerComponent ActingLayer
        => Owner?.ParallaxLayer is { IsNeutral: false } layer && ReferenceEquals(Owner.RootComponent, this) ? layer : null;

    /// <summary>
    /// The movement, in the world, from the place of this sprite to where <paramref name="frame"/> shows it: zero for a sprite
    /// that is not a parallax layer (ADR-0612).
    /// </summary>
    /// <returns>False when the view gives the layer no place: nothing is drawn.</returns>
    internal bool TryGetLayerShift(in RenderFrame frame, out Vector3 shift)
    {
        shift = Vector3.Zero;
        return ActingLayer is not { } layer || TryGetLayerShift(layer, in frame, WorldMatrixWithScale, out shift);
    }

    private bool TryGetLayerShift(ParallaxLayerComponent layer, in RenderFrame frame, in Matrix worldTransform, out Vector3 shift)
    {
        shift = Vector3.Zero;

        // The place is measured without the shakes of the camera, and so is the plane of a sprite that faces it.
        Vector3 axisX;
        Vector3 axisY;
        if (_billboard == SpriteBillboardMode.FaceCamera)
        {
            GetCameraAxes(frame.UnshakenView, out axisX, out axisY);
        }
        else
        {
            // The axes of the sprite as it is drawn; a mirror turns the image over, not the settings of the layer.
            Matrix turned = WorldMatrixNoScale;
            axisX = worldTransform.Right * MathF.Sign(Vector3.Dot(worldTransform.Right, turned.Right));
            axisY = worldTransform.Up * MathF.Sign(Vector3.Dot(worldTransform.Up, turned.Up));
        }

        return LayerPlane.TryCreate(worldTransform.Translation, axisX, axisY, out LayerPlane plane)
            && layer.TryGetShift(in plane, in frame, out shift);
    }

    // Moves the sprite where the view shows the layer, and finds the quad of its copies when it is repeated. False when there is
    // nothing to draw in this view.
    private bool TryPlaceLayer(ParallaxLayerComponent layer, in RenderFrame frame, ref Matrix worldTransform, out Vector3 shift,
        out LayerRepeat repeat)
    {
        repeat = default;
        if (!TryGetLayerShift(layer, in frame, in worldTransform, out shift))
        {
            return false;
        }

        worldTransform.Translation += shift;
        GetDrawnAxes(in frame, in worldTransform, out Vector3 texelX, out Vector3 texelY);
        Rectangle source = _spriteData.PositionInTexture;
        Point origin = _spriteData.Origin;
        if (layer.IsRepeated)
        {
            layer.CheckImageSize(source.Width * texelX.Length(), source.Height * texelY.Length());
            return LayerPlane.TryCreate(worldTransform.Translation, texelX, texelY, out LayerPlane drawnPlane)
                && LayerPlacement.TryGetVisibleArea(in drawnPlane, frame.View, frame.Projection, out LayerVisibleArea area)
                && LayerRepeat.TryCreate(in area, drawnPlane.Origin, texelX, texelY, origin, source.Size, layer.RepeatSize, ScreenTexelSnap, out repeat);
        }

        Vector3 corner = worldTransform.Translation - texelX * origin.X + texelY * origin.Y;
        return !LayerPlacement.IsOutOfView(corner, texelX * source.Width, -texelY * source.Height, frame.ViewProjection);
    }

    // The movement, in the world, for one texel to the right and one to the top of the image, as the view draws it.
    private void GetDrawnAxes(in RenderFrame frame, in Matrix worldTransform, out Vector3 texelX, out Vector3 texelY)
    {
        texelX = worldTransform.Right;
        texelY = worldTransform.Up;
        if (_billboard == SpriteBillboardMode.FaceCamera)
        {
            float width = texelX.Length();
            float height = texelY.Length();
            GetScaleMirrors(out bool mirrorX, out bool mirrorY);
            GetCameraAxes(frame.View, out texelX, out texelY);
            texelX *= mirrorX ? -width : width;
            texelY *= mirrorY ? -height : height;
        }
    }

    // The right and the top of a view are the first two columns of its matrix.
    private static void GetCameraAxes(in Matrix view, out Vector3 right, out Vector3 up)
    {
        right = new Vector3(view.M11, view.M21, view.M31);
        up = new Vector3(view.M12, view.M22, view.M32);
    }

    private void Queue(in Matrix worldTransform, Rectangle scissorRectangle, bool faceCamera, bool mirrorX, bool mirrorY, bool isMoved)
    {
        object screenTexelOwner = ScreenTexelSnap ? this : null;
        if (_depthSortable2DComponent != null)
        {
            var sortKey = _depthSortable2DComponent.BuildSortKey(isMoved ? worldTransform.Translation : Position, Owner.World.CurrentRenderFrame);
            _spriteRendererComponent.DrawSprite(_sprite, in worldTransform, Color, ColorScale, in sortKey, BlendMode, scissorRectangle,
                drawDebug: true, screenTexelOwner, faceCamera, mirrorX, mirrorY, Translucent);
            return;
        }

        // A blended sprite is translucent without having to say so (ADR-0571); with a sort key it keeps its flag alone.
        bool translucent = Translucent || BlendMode != SpriteBlendMode.Opaque;
        _spriteRendererComponent.DrawSprite(_sprite, in worldTransform, Color, ColorScale, BlendMode, DrawOrder, translucent, scissorRectangle,
            drawDebug: true, screenTexelOwner, faceCamera, mirrorX, mirrorY);
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        AddCollisions();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        RemoveCollisions();
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        var spriteDataName = element["spriteDataName"]?.GetString();
        _spriteDataName = string.IsNullOrEmpty(spriteDataName) || string.Equals(spriteDataName, "null", StringComparison.CurrentCultureIgnoreCase)
            ? null
            : spriteDataName;
        // Only written when the name does not identify the asset (ADR-0524).
        _spriteAssetId = element["sprite_asset_id"]?.GetGuid() ?? Guid.Empty;
        _isAssetChosen = _spriteAssetId != Guid.Empty;
        _assetOfName = Guid.Empty;

        Color = element.ContainsKey("color") ? ReadColor(element["color"]) : Color.White;
        BlendMode = element.ContainsKey("blend_mode") ? ReadBlendMode(element["blend_mode"]) : SpriteBlendMode.Opaque;
        DrawOrder = element.ContainsKey("draw_order") ? ReadDrawOrder(element["draw_order"], nameof(StaticSpriteComponent)) : 0;
        Translucent = element.ContainsKey("translucent") && ReadTranslucent(element["translucent"]);
        ColorScale = element.ContainsKey("color_scale") ? ReadColorScale(element["color_scale"]) : 1f;
        ScreenTexelSnap = element.ContainsKey("screen_texel_snap") && ReadScreenTexelSnap(element["screen_texel_snap"]);
        Billboard = element.ContainsKey("billboard") ? ReadBillboard(element["billboard"]) : SpriteBillboardMode.None;
    }

    private static SpriteBillboardMode ReadBillboard(JToken token)
    {
        if (token.Type == JTokenType.String)
        {
            var name = token.Value<string>();
            foreach (var candidate in Enum.GetValues<SpriteBillboardMode>())
            {
                if (string.Equals(candidate.ToString(), name, StringComparison.Ordinal))
                {
                    return candidate;
                }
            }
        }

        throw new InvalidDataException(
            $"{nameof(StaticSpriteComponent)}: invalid 'billboard' {token.ToString(Newtonsoft.Json.Formatting.None)}: expected one of {string.Join(", ", Enum.GetNames<SpriteBillboardMode>())}.");
    }

    private static bool ReadScreenTexelSnap(JToken token)
    {
        if (token.Type == JTokenType.Boolean)
        {
            return token.Value<bool>();
        }

        throw new InvalidDataException(
            $"{nameof(StaticSpriteComponent)}: invalid 'screen_texel_snap' {token.ToString(Newtonsoft.Json.Formatting.None)}: expected a JSON boolean.");
    }

    private static float ReadColorScale(JToken token)
    {
        if (token.Type is JTokenType.Integer or JTokenType.Float)
        {
            var value = token.Value<double>();
            if (value >= SpriteRendererComponent.MinColorScale && value <= SpriteRendererComponent.MaxColorScale)
            {
                return (float)value;
            }
        }

        throw new InvalidDataException(
            $"{nameof(StaticSpriteComponent)}: invalid 'color_scale' {token.ToString(Newtonsoft.Json.Formatting.None)}: expected a JSON number from 0 to 2.");
    }

    private static bool ReadTranslucent(JToken token)
    {
        if (token.Type == JTokenType.Boolean)
        {
            return token.Value<bool>();
        }

        throw new InvalidDataException(
            $"{nameof(StaticSpriteComponent)}: invalid 'translucent' {token.ToString(Newtonsoft.Json.Formatting.None)}: expected a JSON boolean.");
    }

    internal static int ReadDrawOrder(JToken token, string component)
    {
        // An integer outside the Int64 range is held as a BigInteger: it falls through to the error below.
        if (token is JValue { Type: JTokenType.Integer, Value: long value } && value is >= int.MinValue and <= int.MaxValue)
        {
            return (int)value;
        }

        throw new InvalidDataException(
            $"{component}: invalid 'draw_order' {token.ToString(Newtonsoft.Json.Formatting.None)}: expected a JSON integer.");
    }

    private static Color ReadColor(JToken token)
    {
        if (token is not JObject node
            || !TryReadChannel(node, "r", out var r) || !TryReadChannel(node, "g", out var g)
            || !TryReadChannel(node, "b", out var b) || !TryReadChannel(node, "a", out var a))
        {
            throw new InvalidDataException(
                $"{nameof(StaticSpriteComponent)}: invalid 'color' {token.ToString(Newtonsoft.Json.Formatting.None)}: expected an object with the integer keys r, g, b, a, each from 0 to 255.");
        }

        return new Color(r, g, b, a);
    }

    private static bool TryReadChannel(JObject node, string key, out byte value)
    {
        value = 0;
        if (!node.TryGetValue(key, out var token) || token.Type != JTokenType.Integer)
        {
            return false;
        }

        var channel = token.Value<long>();
        if (channel is < 0 or > 255)
        {
            return false;
        }

        value = (byte)channel;
        return true;
    }

    private static SpriteBlendMode ReadBlendMode(JToken token)
    {
        if (token.Type == JTokenType.String)
        {
            var name = token.Value<string>();
            foreach (var candidate in Enum.GetValues<SpriteBlendMode>())
            {
                if (string.Equals(candidate.ToString(), name, StringComparison.Ordinal))
                {
                    return candidate;
                }
            }
        }

        throw new InvalidDataException(
            $"{nameof(StaticSpriteComponent)}: invalid 'blend_mode' {token.ToString(Newtonsoft.Json.Formatting.None)}: expected one of {string.Join(", ", Enum.GetNames<SpriteBlendMode>())}.");
    }

    private void SelectSpriteAsset(Guid spriteAssetId)
    {
        if (spriteAssetId == _spriteAssetId)
        {
            return;
        }

        var isChoice = spriteAssetId != Guid.Empty && spriteAssetId != _assetOfName;
        var assetInfo = spriteAssetId != Guid.Empty ? AssetCatalog.Get(spriteAssetId) : null;
        if (_isInWorld && assetInfo != null)
        {
            var wasChosen = _isAssetChosen;
            _isAssetChosen = true;
            try
            {
                LoadSpriteData(assetInfo);
                _spriteAssetId = spriteAssetId;
                _isAssetChosen = isChoice;
            }
            catch (Exception exception)
            {
                _isAssetChosen = wasChosen;
                Logs.WriteError($"{nameof(StaticSpriteComponent)}: the asset '{assetInfo.Name}' cannot be shown as a sprite, the current one is kept: {exception.Message}");
            }

            return;
        }

        // Nothing can be loaded now: what was shown is no longer the choice.
        RemoveCollisions();
        ReleaseSpriteAssetHandles();
        _spriteData = null;
        _spriteAssetId = spriteAssetId;
        _isAssetChosen = isChoice;
        _spriteDataName = assetInfo?.Name;
        IsBoundingBoxDirty = true;
    }

    /// <summary>Resolves a sprite data by its catalog name, then holds it through a handle (P6).</summary>
    private void LoadSpriteData(string spriteDataName)
    {
        var assetInfo = AssetCatalog.Find(spriteDataName);
        if (assetInfo == null)
        {
            RemoveCollisions();
            ReleaseSpriteAssetHandles();
            _spriteData = null;
            throw new InvalidDataException($"{nameof(StaticSpriteComponent)}: sprite '{spriteDataName}' is not in the asset catalog.");
        }

        LoadSpriteData(assetInfo);
    }

    private void LoadSpriteData(AssetInfo assetInfo)
    {
        var assetContentManager = Owner.World.Game.AssetContentManager;

        // The new sprite is made before the current one is given back: a sprite that fails to load leaves the current one in place.
        var newHandle = assetContentManager.Acquire<SpriteData>(assetInfo.Id);
        Sprite newSprite;
        try
        {
            newSprite = Sprite.Create(newHandle.Asset, assetContentManager);
        }
        catch
        {
            newHandle.Dispose();
            throw;
        }

        ReleaseSpriteAssetHandles();
        _spriteDataHandle = newHandle;
        _spriteData = newHandle.Asset;
        _spriteDataName = assetInfo.Name;
        if (!_isAssetChosen)
        {
            _spriteAssetId = assetInfo.Id;
            _assetOfName = assetInfo.Id;
        }

        _sprite = newSprite;
        RemoveCollisions();
        AddCollisions();
        IsBoundingBoxDirty = true;
    }

    public bool ReloadSpriteAsset(Guid spriteAssetId, SpriteData spriteData)
    {
        ArgumentNullException.ThrowIfNull(spriteData);

        // By catalog id only: two files can hold the same id in their content.
        bool isMatchingSprite = SpriteAssetId == spriteAssetId
            || (_spriteData != null && _spriteData.AssetId == spriteAssetId);
        if (!isMatchingSprite)
        {
            return false;
        }

        // spriteData is supplied directly by the reload service, not resolved through Acquire here: give
        // back whatever sprite data hold this component took itself, so it does not keep pinning a stale
        // instance the manager may have already replaced.
        _spriteDataHandle?.Dispose();
        _spriteDataHandle = null;
        _spriteData = spriteData;
        if (spriteData.AssetId != Guid.Empty && !_isAssetChosen)
        {
            _spriteAssetId = spriteData.AssetId;
        }

        RemoveCollisions();

        var assetContentManager = Owner?.World?.Game?.AssetContentManager;
        if (assetContentManager != null)
        {
            _sprite?.Dispose();
            _sprite = Sprite.Create(spriteData, assetContentManager);
        }

        AddCollisions();

        IsBoundingBoxDirty = true;
        return true;
    }

    /// <summary>
    /// Builds the collision bodies of the sprite data and inserts them in the physics world. Does nothing without sprite
    /// data or physics world (before the entry, after a <see cref="Detach"/>), while the component is not active in its world
    /// (ADR-0257: <see cref="OnEnable"/> builds them, <see cref="OnDisable"/> removes them), or when the bodies already exist
    /// (ADR-0250: never a second set). A sprite whose local scale is zero on an axis gets them at the first
    /// <see cref="Update"/> where it is not (ADR-0457).
    /// </summary>
    private void AddCollisions()
    {
        if (_spriteData == null || _physicsWorldContext == null || _collisionObjects.Count > 0 || !IsActiveInWorld)
        {
            return;
        }

        // A shape cannot take a zero scale.
        _collisionsAwaitSize = !HasSize();
        if (_collisionsAwaitSize)
        {
            _followsScale = true;
            return;
        }

        foreach (var collisionShape in _spriteData.CollisionShapes)
        {
            var measured = TryGetBodyScale(collisionShape, out var bodyScale);
            var collisionObject = SpriteCollisionHelper.CreateCollisionBody(collisionShape, bodyScale,
                WorldMatrixNoScale, _physicsWorldContext, this);
            if (collisionObject != null)
            {
                PlaceBody(collisionObject, collisionShape);
                _physicsWorldContext.AddCollisionObject(collisionObject);
                _collisionObjects.Add(new(collisionShape, collisionObject));
                // A turned box that cannot be measured keeps an angle no volume has, so that it is resized once it can.
                _collisionSizes.Add((measured ? collisionShape.Rotation : float.NaN, bodyScale));
            }
        }
    }

    // A box is symmetric: a mirrored sprite needs the size of its scale, not its sign. A volume with a rotation of its own
    // takes that size along its turned axes; false when a flat axis of the drawn matrix leaves them unknown.
    private bool TryGetBodyScale(Collision2d collision2d, out Vector3 bodyScale)
    {
        var scale = LocalScale;
        bodyScale = new Vector3(MathF.Abs(scale.X), MathF.Abs(scale.Y), MathF.Abs(scale.Z));
        if (collision2d.Rotation != 0f && collision2d.Shape is ShapeRectangle)
        {
            var drawnWorld = WorldMatrixWithScale;
            if (!SpriteCollisionHelper.TryGetTurnedBox(in drawnWorld, scale, collision2d.Rotation, out _, out var turnedScale))
            {
                return false;
            }

            bodyScale = turnedScale;
        }

        return true;
    }

    // A size under this is zero: a quarter turn leaves a rounding residue where the scale of an axis is zero.
    private const float NullBodyScale = 1e-6f;

    private bool HasSize()
    {
        var scale = LocalScale;
        return MathF.Abs(scale.X) > NullBodyScale && MathF.Abs(scale.Y) > NullBodyScale && MathF.Abs(scale.Z) > NullBodyScale;
    }

    // The place of a body follows its volume at every update, its size is fixed by its shape. Under an uneven scale a new
    // angle changes the size: the body takes another shape and stays in the simulation, so its contacts go on. So does a
    // body built late when the scale changes. Nothing is reshaped, nor allocated, while the size stays.
    private void ResizeBodies()
    {
        for (var i = 0; i < _collisionObjects.Count; i++)
        {
            var (collision2d, collisionObject) = _collisionObjects[i];
            var (rotation, builtScale) = _collisionSizes[i];
            if (!_followsScale && collision2d.Rotation == rotation)
            {
                continue;
            }

            // Compared with the shape, not with the last angle: small steps do not add up.
            var measured = TryGetBodyScale(collision2d, out var scale);

            // No size on an axis, under a zero scale: a shape cannot take it. The angle stays unrecorded, so the body is
            // resized once the scale is back, even if the angle no longer changes.
            if (!measured || scale.X <= NullBodyScale || scale.Y <= NullBodyScale || scale.Z <= NullBodyScale)
            {
                continue;
            }

            if (Vector3.DistanceSquared(builtScale, scale) > 1e-8f)
            {
                collisionObject.Reshape(_physicsWorldContext.SpacePolicy.Lower(collision2d.Shape), scale);
                builtScale = scale;
            }

            _collisionSizes[i] = (collision2d.Rotation, builtScale);
        }
    }

    // The volume follows the matrix the sprite is drawn with, so a turned sprite or a turned parent turns it too
    // (ADR-0432).
    private void PlaceBody(PhysicsBody collisionObject, Collision2d collision2d)
    {
        var drawnWorld = WorldMatrixWithScale;
        var orientation = SpriteCollisionHelper.TryGetMirroredParentOrientation(this, in drawnWorld, 1f, 1f, out var mirrored)
            ? Quaternion.CreateFromRotationMatrix(mirrored)
            : Orientation;
        SpriteCollisionHelper.UpdateBodyTransformation(in drawnWorld, orientation,
            collisionObject, collision2d, _spriteData.Origin);
    }

    /// <summary>
    /// Removes every collision body from the simulation, clears the collision data of this component, disposes the bodies
    /// (which gives back their shape to the cache) and empties the list.
    /// </summary>
    public void RemoveCollisions()
    {
        _collisionsAwaitSize = false;
        if (_collisionObjects.Count == 0)
        {
            return;
        }

        for (int i = 0; i < _collisionObjects.Count; i++)
        {
            var collisionObject = _collisionObjects[i].Item2;
            _physicsWorldContext?.RemoveCollisionObject(collisionObject);
            collisionObject.Dispose();
        }

        _collisionObjects.Clear();
        _collisionSizes.Clear();
        _physicsWorldContext?.ClearCollisionDataFrom(this);
    }

    public void TryLoadSpriteData(string spriteDataName)
    {
        AssetCatalog.ReportNameLookup(spriteDataName);
        TryLoadSpriteDataFromFile(spriteDataName);
    }

    // For a name read from a file of the project, a cutscene for instance.
    internal void TryLoadSpriteDataFromFile(string spriteDataName)
    {
        if (spriteDataName == null)
        {
            return;
        }

        // A sprite asked by name replaces the chosen asset.
        var wasChosen = _isAssetChosen;
        _isAssetChosen = false;
        try
        {
            LoadSpriteData(spriteDataName);
        }
        catch
        {
            _isAssetChosen = wasChosen;
            throw;
        }
    }

}