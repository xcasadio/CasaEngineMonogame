using System.ComponentModel;
using CasaEngine.Core.Inspection;
using CasaEngine.Core.Serialization;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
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

    // Name read from the data. It is resolved in InitializeWithWorld, once the world (and so the asset manager) is known:
    // Load runs before the component is attached to its entity.
    private string _spriteDataName;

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

    // Motion in progress (C2): straight line to the target at a constant speed, advanced in Update by the received time.
    private bool _isMoving;
    private Vector3 _moveStart;
    private Vector2 _moveDirection;
    private Vector2 _moveTarget;
    private float _moveSpeed;
    private float _moveDistance;
    private float _moveElapsed;

    private SpriteTint _tint;
    private IPhysicsWorld _physicsWorldContext;
    private float _colorScale = 1f;

    public PhysicsType PhysicsType { get; }

    public HashSet<Collision> Collisions { get; } = new();

    /// <summary>Tint passed to the renderer. White (no tint) by default.</summary>
    public Color Color { get; set; } = Color.White;

    /// <summary>
    /// Blend mode of the whole sprite. <see cref="SpriteBlendMode.Opaque"/> (the default) keeps the plain draw path;
    /// any other mode is applied to the whole sprite, without the per-texel semi-transparency of <see cref="SpritePsxSemiTransparency"/>.
    /// </summary>
    public SpriteBlendMode BlendMode { get; set; } = SpriteBlendMode.Opaque;

    /// <summary>
    /// Order among sprites of the same z (ADR-0131): at equal z the smaller value is drawn first, so the larger one is drawn
    /// over it. 0 by default, which keeps the plain draw calls. No effect on a sprite sorted by a sort key.
    /// </summary>
    public int DrawOrder { get; set; }

    /// <summary>
    /// A sprite that blends over what lies behind it (ADR-0170): it is drawn after the sprites that are not, the farthest
    /// first, and tests depth without writing it. False by default. No effect on a sprite sorted by a sort key.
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

    public SpriteEffects SpriteEffect { get; set; }

    /// <summary>
    /// How the sprite is turned when it is drawn (ADR-0467). <see cref="SpriteOrientationMode.World"/> by default: the sprite
    /// follows the world transform of its component (ADR-0151). The modes that face the camera are computed for each view, when
    /// it is drawn, and change neither the transform of the component nor its collisions.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is <see cref="SpriteOrientationMode.Planar"/>, which a static
    /// sprite does not have, or is unknown.</exception>
    public SpriteOrientationMode OrientationMode
    {
        get => _orientationMode;
        set
        {
            if (!IsSupportedOrientationMode(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "A static sprite is oriented by World, FaceCamera or FaceCameraUpright.");
            }

            if (_orientationMode != value)
            {
                _orientationMode = value;
                IsBoundingBoxDirty = true;
            }
        }
    }

    private SpriteOrientationMode _orientationMode = SpriteOrientationMode.World;

    /// <summary>
    /// How much nearer to the camera the sprite is for the depth test, in units of the world; 0 by default (ADR-0470). Its picture
    /// on the screen, its transform, its bounds and its sort order do not change. It lets a sprite show whole although its picture
    /// goes below the ground, and it covers any object that stands less than this distance in front of it. The offset is reduced
    /// when it would take the sprite past the near plane of the camera.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative, infinite or not a number.</exception>
    [InspectorRange(0.0, float.MaxValue)]
    [InspectorStep(0.1)]
    public float DepthOffset
    {
        get => _depthOffset;
        set => _depthOffset = SpriteOrientation.IsValidDepthOffset(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The depth offset of a sprite is a finite distance, 0 or more.");
    }

    private float _depthOffset;

    private static bool IsSupportedOrientationMode(SpriteOrientationMode mode)
    {
        return mode == SpriteOrientationMode.World || SpriteOrientation.FacesCamera(mode);
    }

    /// <summary>Name of the sprite read from the data, until the sprite itself is resolved in <see cref="InitializeWithWorld"/>.</summary>
    internal string PendingSpriteDataName => _spriteDataName;

    /// <summary>
    /// Optional asset ID used to pre-configure the sprite when creating an entity
    /// via drag-and-drop. Loaded during <see cref="InitializeWithWorld"/>.
    /// </summary>
    public Guid SpriteAssetId { get; set; } = Guid.Empty;

    public StaticSpriteComponent()
    {

    }

    public StaticSpriteComponent(StaticSpriteComponent other) : base(other)
    {
        _spriteData = other._spriteData;
        _spriteDataName = other._spriteDataName;
        SpriteAssetId = other.SpriteAssetId;
        Color = other.Color;
        BlendMode = other.BlendMode;
        DrawOrder = other.DrawOrder;
        Translucent = other.Translucent;
        ScreenTexelSnap = other.ScreenTexelSnap;
        _colorScale = other._colorScale;
        _orientationMode = other._orientationMode;
        _depthOffset = other._depthOffset;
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

        if (_sprite != null)
        {
            AddCollisions();
            return;
        }

        if (!string.IsNullOrEmpty(_spriteDataName))
        {
            LoadSpriteData(_spriteDataName);
        }
        else if (SpriteAssetId != Guid.Empty)
        {
            _spriteDataHandle = Owner.World.Game.AssetContentManager.Acquire<SpriteData>(SpriteAssetId);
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
    public bool IsTinting => _tint.IsActive;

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
        Color = _tint.Start(Color, target, duration);
    }

    /// <summary>Stops the motion in progress, if any, where the sprite is.</summary>
    public void StopMove()
    {
        _isMoving = false;
    }

    /// <summary>Stops the tint in progress, if any, on the current colour.</summary>
    public void StopTint()
    {
        _tint.Stop();
    }

    /// <summary>Stops both the motion and the tint. A show or a hide of the sprite does this.</summary>
    public void StopMotionAndTint()
    {
        _isMoving = false;
        _tint.Stop();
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

    public override void Update(float elapsedTime)
    {
        if (_isMoving)
        {
            AdvanceMove(elapsedTime);
        }

        if (_tint.IsActive)
        {
            Color = _tint.Advance(elapsedTime);
        }

        foreach (var (collision2d, collisionObject) in _collisionObjects)
        {
            PlaceBody(collisionObject, collision2d);
        }

        // After the pose: a new shape takes its bounds from it.
        ResizeTurnedBodies();

        base.Update(elapsedTime);
    }

    public override BoundingBox GetBoundingBox()
    {
        if (_spriteData != null && SpriteOrientation.FacesCamera(_orientationMode))
        {
            var radius = SpriteOrientation.ComputeRadius(SpriteDataBoundsCalculator.CalculateLocalBounds(_spriteData), new Vector2(Scale.X, Scale.Y));
            return SpriteOrientation.ComputeFacingBounds(this, radius);
        }

        if (_spriteData != null)
        {
            return SpriteDataBoundsCalculator.CalculateLocalBounds(_spriteData).Transform(WorldMatrixWithScale);
        }

        const float length = 0.5f;
        return new BoundingBox(Vector3.One * -length, Vector3.One * length).Transform(WorldMatrixWithScale);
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
    /// sort key; any other goes through the z of its transform, then its draw order.
    /// </summary>
    internal void Submit(Rectangle scissorRectangle)
    {
        var firstEntry = _spriteRendererComponent.QueuedCount;
        QueueSprite(scissorRectangle);
        if (_depthOffset > 0f && Owner?.World?.CurrentRenderFrame is { } view)
        {
            //  The entry keeps its matrix, so its order, its bounds and its picture (ADR-0470).
            var plane = SpriteOrientation.ComputePlane(_orientationMode, this, view);
            var radius = SpriteOrientation.ComputeRadius(SpriteDataBoundsCalculator.CalculateLocalBounds(_spriteData), Vector2.One);
            _spriteRendererComponent.BringNearer(firstEntry,
                SpriteDepthOffset.Create(in plane, _depthOffset, radius, 1, new ViewBasis(view.View), view.Projection));
        }
    }

    private void QueueSprite(Rectangle scissorRectangle)
    {
        if (SpriteOrientation.FacesCamera(_orientationMode))
        {
            SubmitFacing(scissorRectangle);
            return;
        }

        Matrix worldTransform = WorldMatrixWithScale;
        if (_depthSortable2DComponent != null)
        {
            var sortKey = _depthSortable2DComponent.BuildSortKey(Position, Owner.World.CurrentRenderFrame);
            _spriteRendererComponent.DrawSprite(_sprite, in worldTransform, Color, ColorScale, in sortKey, BlendMode, scissorRectangle,
                drawDebug: true, ScreenTexelSnap ? this : null);
            return;
        }

        _spriteRendererComponent.DrawSprite(_sprite, in worldTransform, Color, ColorScale, BlendMode, DrawOrder, Translucent, scissorRectangle,
            drawDebug: true, ScreenTexelSnap ? this : null);
    }

    //  The sprite in the plane that faces the camera of the view being drawn (ADR-0467), with the settings of the other mode.
    private void SubmitFacing(Rectangle scissorRectangle)
    {
        var frame = Owner?.World?.CurrentRenderFrame;
        var plane = SpriteOrientation.ComputePlane(_orientationMode, this, in frame);
        if (_depthSortable2DComponent != null)
        {
            var sortKey = _depthSortable2DComponent.BuildSortKey(Position, frame);
            _spriteRendererComponent.DrawFacingSprite(_sprite, in plane, Color, ColorScale, in sortKey, BlendMode, scissorRectangle,
                drawDebug: true, ScreenTexelSnap ? this : null);
            return;
        }

        _spriteRendererComponent.DrawFacingSprite(_sprite, in plane, Color, ColorScale, BlendMode, plane.Translation.Z, DrawOrder, Translucent,
            scissorRectangle, drawDebug: true, ScreenTexelSnap ? this : null);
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

        Color = element.ContainsKey("color") ? ReadColor(element["color"]) : Color.White;
        BlendMode = SpriteBlending.ReadBlendMode(element, nameof(StaticSpriteComponent));
        DrawOrder = element.ContainsKey("draw_order") ? ReadDrawOrder(element["draw_order"]) : 0;
        Translucent = SpriteBlending.ReadTranslucent(element, nameof(StaticSpriteComponent));
        ColorScale = element.ContainsKey("color_scale") ? ReadColorScale(element["color_scale"]) : 1f;
        ScreenTexelSnap = element.ContainsKey("screen_texel_snap") && ReadScreenTexelSnap(element["screen_texel_snap"]);
        OrientationMode = element.ContainsKey("orientation_mode")
            ? SpriteOrientation.ReadMode(element["orientation_mode"], nameof(StaticSpriteComponent), Array.FindAll(Enum.GetValues<SpriteOrientationMode>(), IsSupportedOrientationMode))
            : SpriteOrientationMode.World;
        DepthOffset = SpriteOrientation.ReadDepthOffset(element, nameof(StaticSpriteComponent));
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

    private static int ReadDrawOrder(JToken token)
    {
        // An integer outside the Int64 range is held as a BigInteger: it falls through to the error below.
        if (token is JValue { Type: JTokenType.Integer, Value: long value } && value is >= int.MinValue and <= int.MaxValue)
        {
            return (int)value;
        }

        throw new InvalidDataException(
            $"{nameof(StaticSpriteComponent)}: invalid 'draw_order' {token.ToString(Newtonsoft.Json.Formatting.None)}: expected a JSON integer.");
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

    /// <summary>Resolves a sprite data by its catalog name, then holds it through a handle (P6).</summary>
    private void LoadSpriteData(string spriteDataName)
    {
        var assetContentManager = Owner.World.Game.AssetContentManager;

        var assetInfo = AssetCatalog.Get(spriteDataName);
        if (assetInfo == null)
        {
            RemoveCollisions();
            ReleaseSpriteAssetHandles();
            _spriteData = null;
            throw new InvalidDataException($"{nameof(StaticSpriteComponent)}: sprite '{spriteDataName}' is not in the asset catalog.");
        }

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
        _spriteDataName = spriteDataName;
        if (_spriteData.AssetId != Guid.Empty)
        {
            SpriteAssetId = _spriteData.AssetId;
        }

        _sprite = newSprite;
        RemoveCollisions();
        AddCollisions();
        IsBoundingBoxDirty = true;
    }

    public bool ReloadSpriteAsset(Guid spriteAssetId, SpriteData spriteData)
    {
        ArgumentNullException.ThrowIfNull(spriteData);

        bool isMatchingSprite = SpriteAssetId == spriteAssetId
            || (_spriteData != null
                && (_spriteData.AssetId == spriteAssetId
                    || _spriteData.Id == spriteAssetId
                    || string.Equals(_spriteData.Name, spriteData.Name, StringComparison.Ordinal)));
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
        if (spriteData.AssetId != Guid.Empty)
        {
            SpriteAssetId = spriteData.AssetId;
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
    /// (ADR-0250: never a second set).
    /// </summary>
    private void AddCollisions()
    {
        if (_spriteData == null || _physicsWorldContext == null || _collisionObjects.Count > 0 || !IsActiveInWorld)
        {
            return;
        }

        foreach (var collisionShape in _spriteData.CollisionShapes)
        {
            var bodyScale = GetBodyScale(collisionShape);
            var collisionObject = SpriteCollisionHelper.CreateCollisionBody(collisionShape, bodyScale,
                WorldMatrixNoScale, _physicsWorldContext, this);
            if (collisionObject != null)
            {
                PlaceBody(collisionObject, collisionShape);
                _physicsWorldContext.AddCollisionObject(collisionObject);
                _collisionObjects.Add(new(collisionShape, collisionObject));
                _collisionSizes.Add((collisionShape.Rotation, bodyScale));
            }
        }
    }

    // A box is symmetric: a mirrored sprite needs the size of its scale, not its sign. A volume with a rotation of its own
    // takes that size along its turned axes.
    private Vector3 GetBodyScale(Collision2d collision2d)
    {
        var scale = LocalScale;
        if (collision2d.Rotation != 0f && collision2d.Shape is ShapeRectangle)
        {
            var drawnWorld = WorldMatrixWithScale;
            if (SpriteCollisionHelper.TryGetTurnedBox(in drawnWorld, scale, collision2d.Rotation, out _, out var turnedScale))
            {
                return turnedScale;
            }
        }

        return new Vector3(MathF.Abs(scale.X), MathF.Abs(scale.Y), MathF.Abs(scale.Z));
    }

    // A size under this is zero: a quarter turn leaves a rounding residue where the scale of an axis is zero.
    private const float NullBodyScale = 1e-6f;

    // The place of a body follows its volume at every update, its size is fixed by its shape. Under an uneven scale a new
    // angle changes the size: the body takes another shape and stays in the simulation, so its contacts go on.
    private void ResizeTurnedBodies()
    {
        for (var i = 0; i < _collisionObjects.Count; i++)
        {
            var (collision2d, collisionObject) = _collisionObjects[i];
            var (rotation, builtScale) = _collisionSizes[i];
            if (collision2d.Rotation == rotation)
            {
                continue;
            }

            // Compared with the shape, not with the last angle: small steps do not add up.
            var scale = GetBodyScale(collision2d);

            // No size on an axis, under a zero scale: a shape cannot take it. The angle stays unrecorded, so the body is
            // resized once the scale is back, even if the angle no longer changes.
            if (scale.X <= NullBodyScale || scale.Y <= NullBodyScale || scale.Z <= NullBodyScale)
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
        SpriteCollisionHelper.UpdateBodyTransformation(in drawnWorld, Orientation,
            collisionObject, collision2d, _spriteData.Origin);
    }

    /// <summary>
    /// Removes every collision body from the simulation, clears the collision data of this component, disposes the bodies
    /// (which gives back their shape to the cache) and empties the list.
    /// </summary>
    public void RemoveCollisions()
    {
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
        if (spriteDataName == null)
        {
            return;
        }

        LoadSpriteData(spriteDataName);
    }

}