using CasaEngine.Framework.Particles.Serialization;
using Microsoft.Xna.Framework;
using Setting = CasaEngine.Framework.Particles.Authoring.EmitterModuleSetting;

namespace CasaEngine.Framework.Particles.Authoring;

// The settings of each module type, in the order a file writes them.
internal static class EmitterModuleSettings
{
    private static (string Name, T Value)[] Names<T>() where T : struct, Enum
        => Array.ConvertAll(Enum.GetValues<T>(), static value => (value.ToString(), value));

    internal static readonly Setting[] Rate =
    [
        Setting.Of<RateModule, float>("rate", "Rate", static m => m.Rate, static (m, v) => m.Rate = v, 0),
    ];

    internal static readonly Setting[] Bursts =
    [
        Setting.Of<BurstsModule, List<ParticleBurst>>("bursts", "Bursts", static m => m.Bursts, static (m, v) =>
        {
            m.Bursts.Clear();
            m.Bursts.AddRange(v);
        }),
    ];

    internal static readonly Setting[] Particle =
    [
        Setting.Of<ParticleModule, FloatRange>("lifetime", "Lifetime", static m => m.Lifetime, static (m, v) => m.Lifetime = v, 0),
        Setting.Of<ParticleModule, FloatRange>("speed", "Speed", static m => m.Speed, static (m, v) => m.Speed = v),
        Setting.Of<ParticleModule, FloatRange>("rotation", "Rotation", static m => m.Rotation, static (m, v) => m.Rotation = v),
        Setting.Of<ParticleModule, FloatRange>("angular_velocity", "Angular Velocity", static m => m.AngularVelocity, static (m, v) => m.AngularVelocity = v),
        Setting.Of<ParticleModule, Vector2Range>("size", "Size", static m => m.Size, static (m, v) => m.Size = v),
        Setting.Of<ParticleModule, bool>("uniform_size", "Uniform Size", static m => m.UniformSize, static (m, v) => m.UniformSize = v),
        Setting.Of<ParticleModule, ColorGradient>("start_color", "Start Color", static m => m.StartColor, static (m, v) => m.StartColor = v),
    ];

    internal static readonly Setting[] Shape =
    [
        Setting.Of<ShapeModule, ParticleShapeType>("shape_type", "Shape", static m => m.ShapeType, static (m, v) => m.ShapeType = v, Names<ParticleShapeType>()),
        Setting.Of<ShapeModule, Vector3>("size", "Size", static m => m.Size, static (m, v) => m.Size = v, 0),
        Setting.Of<ShapeModule, float>("radius", "Radius", static m => m.Radius, static (m, v) => m.Radius = v, 0),
        Setting.Of<ShapeModule, float>("angle_degrees", "Angle", static m => m.AngleDegrees, static (m, v) => m.AngleDegrees = v, 0, 180),
        Setting.Of<ShapeModule, bool>("emit_from_shell", "Emit from Shell", static m => m.EmitFromShell, static (m, v) => m.EmitFromShell = v),
        Setting.Of<ShapeModule, float>("arc_degrees", "Arc", static m => m.ArcDegrees, static (m, v) => m.ArcDegrees = v, 0, 360),
        Setting.Of<ShapeModule, Vector3>("rotation_degrees", "Rotation", static m => m.RotationDegrees, static (m, v) => m.RotationDegrees = v),
        Setting.Of<ShapeModule, bool>("direction_from_angle", "Direction from Angle", static m => m.DirectionFromAngle, static (m, v) => m.DirectionFromAngle = v),
    ];

    internal static readonly Setting[] AddVelocity =
    [
        Setting.Of<AddVelocityModule, Vector3Range>("velocity", "Velocity", static m => m.Velocity, static (m, v) => m.Velocity = v),
        Setting.Of<AddVelocityModule, DiscreteFloatRange>("x_grid", "X Grid", static m => m.XGrid, static (m, v) => m.XGrid = v),
        Setting.Of<AddVelocityModule, DiscreteFloatRange>("y_grid", "Y Grid", static m => m.YGrid, static (m, v) => m.YGrid = v),
        Setting.Of<AddVelocityModule, DiscreteFloatRange>("z_grid", "Z Grid", static m => m.ZGrid, static (m, v) => m.ZGrid = v),
    ];

    internal static readonly Setting[] Flip =
    [
        Setting.Of<FlipModule, float>("x_probability", "X Probability", static m => m.XProbability, static (m, v) => m.XProbability = v, 0, 1),
        Setting.Of<FlipModule, float>("y_probability", "Y Probability", static m => m.YProbability, static (m, v) => m.YProbability = v, 0, 1),
    ];

    internal static readonly Setting[] MeshRotation =
    [
        Setting.Of<MeshRotationModule, DiscreteFloatRange>("yaw_degrees", "Yaw", static m => m.YawDegrees, static (m, v) => m.YawDegrees = v),
        Setting.Of<MeshRotationModule, Vector3Range>("rotation_degrees", "Rotation", static m => m.RotationDegrees, static (m, v) => m.RotationDegrees = v),
        Setting.Of<MeshRotationModule, Vector3Range>("angular_velocity", "Angular Velocity", static m => m.AngularVelocity, static (m, v) => m.AngularVelocity = v),
        Setting.Of<MeshRotationModule, float>("angular_damping", "Angular Damping", static m => m.AngularDamping, static (m, v) => m.AngularDamping = v, 0),
        Setting.Of<MeshRotationModule, FloatCurve>("angular_velocity_over_lifetime", "Angular Velocity over Life", static m => m.AngularVelocityOverLife, static (m, v) => m.AngularVelocityOverLife = v),
    ];

    internal static readonly Setting[] Gravity =
    [
        Setting.Of<GravityModule, Vector3>("acceleration", "Acceleration", static m => m.Acceleration, static (m, v) => m.Acceleration = v),
    ];

    private static readonly Setting Center = Setting.Of<ForceModule, Vector3>("center", "Center", static m => m.Center, static (m, v) => m.Center = v);
    private static readonly Setting Axis = Setting.Of<ForceModule, Vector3>("axis", "Axis", static m => m.Axis, static (m, v) => m.Axis = v);
    private static readonly Setting Strength = Setting.Of<ForceModule, FloatRange>("strength", "Strength", static m => m.Strength, static (m, v) => m.Strength = v);
    private static readonly Setting OverLifetime = Setting.Of<ForceModule, FloatCurve>("over_lifetime", "Over Life", static m => m.OverLifetime, static (m, v) => m.OverLifetime = v);

    private static readonly Setting From = Setting.Of<ForceModule, ParticleForceOrigin>(
        "from", "From", static m => m.From, static (m, v) => m.From = v, ParticleEffectAssetJsonSerializer.ForceOriginNames);

    private static readonly Setting Space = Setting.Of<ForceModule, ParticleSimulationSpace>(
        "space", "Space", static m => m.Space, static (m, v) => m.Space = v, ParticleEffectAssetJsonSerializer.ForceSpaceNames);

    // Attraction and radial.
    internal static readonly Setting[] ForceFromPointOrAxis = [Center, Axis, From, Strength, OverLifetime];

    // Vortex and orbit.
    internal static readonly Setting[] ForceAroundAxis = [Center, Axis, Strength, OverLifetime];

    internal static readonly Setting[] Directional = [Axis, Space, Strength, OverLifetime];

    internal static readonly Setting[] Drag =
    [
        Setting.Of<DragModule, float>("drag", "Drag", static m => m.Drag, static (m, v) => m.Drag = v, 0),
    ];

    internal static readonly Setting[] Move = [];

    internal static readonly Setting[] SpeedOverLife =
    [
        Setting.Of<SpeedOverLifeModule, FloatCurve>("curve", "Curve", static m => m.Curve, static (m, v) => m.Curve = v),
    ];

    internal static readonly Setting[] Ground =
    [
        Setting.Of<GroundModule, float>("ground_height", "Height", static m => m.GroundHeight, static (m, v) => m.GroundHeight = v),
        Setting.Of<GroundModule, float>("restitution", "Restitution", static m => m.Restitution, static (m, v) => m.Restitution = v, 0, 1),
        Setting.Of<GroundModule, float>("tangential_retention", "Tangential Retention", static m => m.TangentialRetention, static (m, v) => m.TangentialRetention = v, 0, 1),
        Setting.Of<GroundModule, float>("angular_retention", "Angular Retention", static m => m.AngularRetention, static (m, v) => m.AngularRetention = v, 0, 1),
        Setting.Of<GroundModule, int>("contact_limit", "Contact Limit", static m => m.ContactLimit, static (m, v) => m.ContactLimit = v, 0),
        Setting.Of<GroundModule, float?>("rest_speed", "Rest Speed", static m => m.RestSpeed, static (m, v) => m.RestSpeed = v, 0),
        Setting.Of<GroundModule, DiscreteFloatRange>("jitter_x", "Jitter X", static m => m.JitterX, static (m, v) => m.JitterX = v),
        Setting.Of<GroundModule, DiscreteFloatRange>("jitter_y", "Jitter Y", static m => m.JitterY, static (m, v) => m.JitterY = v),
        Setting.Of<GroundModule, DiscreteFloatRange>("jitter_z", "Jitter Z", static m => m.JitterZ, static (m, v) => m.JitterZ = v),
    ];

    internal static readonly Setting[] Damping =
    [
        Setting.Of<DampingModule, Vector3>("damping", "Damping", static m => m.Damping, static (m, v) => m.Damping = v, 0),
    ];

    internal static readonly Setting[] SizeOverLife =
    [
        Setting.Of<SizeOverLifeModule, FloatCurve>("curve", "Curve", static m => m.Curve, static (m, v) => m.Curve = v),
    ];

    internal static readonly Setting[] AlphaOverLife =
    [
        Setting.Of<AlphaOverLifeModule, FloatCurve>("curve", "Curve", static m => m.Curve, static (m, v) => m.Curve = v),
    ];

    internal static readonly Setting[] ColorOverLife =
    [
        Setting.Of<ColorOverLifeModule, ColorGradient>("gradient", "Gradient", static m => m.Gradient, static (m, v) => m.Gradient = v),
    ];

    internal static readonly Setting[] Draw =
    [
        Setting.Of<DrawModule, ParticleRenderMode>("render_mode", "Render Mode", static m => m.RenderMode, static (m, v) => m.RenderMode = v, Names<ParticleRenderMode>()),
        Setting.Of<DrawModule, Guid>("texture_asset_id", "Texture", static m => m.TextureAssetId, static (m, v) => m.TextureAssetId = v),
        Setting.Of<DrawModule, Guid>("model_asset_id", "Model", static m => m.ModelAssetId, static (m, v) => m.ModelAssetId = v),
        Setting.Of<DrawModule, ParticleMeshAlignment>("mesh_alignment", "Mesh Alignment", static m => m.MeshAlignment, static (m, v) => m.MeshAlignment = v, ParticleEffectAssetJsonSerializer.MeshAlignmentNames),
        Setting.Of<DrawModule, ParticleBlendMode>("blend_mode", "Blend Mode", static m => m.BlendMode, static (m, v) => m.BlendMode = v, Names<ParticleBlendMode>()),
        Setting.Of<DrawModule, ParticleSortMode>("sort_mode", "Sort Mode", static m => m.SortMode, static (m, v) => m.SortMode = v, Names<ParticleSortMode>()),
        Setting.Of<DrawModule, bool>("depth_test", "Depth Test", static m => m.DepthTest, static (m, v) => m.DepthTest = v),
        Setting.Of<DrawModule, bool>("depth_write", "Depth Write", static m => m.DepthWrite, static (m, v) => m.DepthWrite = v),
        Setting.Of<DrawModule, int>("render_queue", "Render Queue", static m => m.RenderQueue, static (m, v) => m.RenderQueue = v, 0),
        Setting.Of<DrawModule, int>("layer", "Layer", static m => m.Layer, static (m, v) => m.Layer = v),
        Setting.Of<DrawModule, bool>("always_visible", "Always Visible", static m => m.AlwaysVisible, static (m, v) => m.AlwaysVisible = v),
        Setting.Of<DrawModule, float>("camera_offset", "Camera Offset", static m => m.CameraOffset, static (m, v) => m.CameraOffset = v),
        Setting.Of<DrawModule, Vector2>("billboard_pivot", "Billboard Pivot", static m => m.BillboardPivot, static (m, v) => m.BillboardPivot = v),
        Setting.Of<DrawModule, float>("length_scale", "Length Scale", static m => m.LengthScale, static (m, v) => m.LengthScale = v, 0),
        Setting.Of<DrawModule, float>("speed_scale", "Speed Scale", static m => m.SpeedScale, static (m, v) => m.SpeedScale = v, 0),
        Setting.Of<DrawModule, Color>("stretch_front_color", "Stretch Front Color", static m => m.StretchFrontColor, static (m, v) => m.StretchFrontColor = v),
        Setting.Of<DrawModule, Color>("stretch_back_color", "Stretch Back Color", static m => m.StretchBackColor, static (m, v) => m.StretchBackColor = v),
    ];

    internal static readonly Setting[] Flipbook =
    [
        Setting.Of<FlipbookModule, int>("columns", "Columns", static m => m.Columns, static (m, v) => m.Columns = v, 1),
        Setting.Of<FlipbookModule, int>("rows", "Rows", static m => m.Rows, static (m, v) => m.Rows = v, 1),
        Setting.Of<FlipbookModule, int>("frame_count", "Frame Count", static m => m.FrameCount, static (m, v) => m.FrameCount = v, 1),
        Setting.Of<FlipbookModule, bool>("random_start_frame", "Random Start Frame", static m => m.RandomStartFrame, static (m, v) => m.RandomStartFrame = v),
        Setting.Of<FlipbookModule, float>("frames_per_second", "Frames per Second", static m => m.FramesPerSecond, static (m, v) => m.FramesPerSecond = v, 0),
        Setting.Of<FlipbookModule, FloatCurve>("frame_over_lifetime", "Frame over Life", static m => m.FrameOverLifetime, static (m, v) => m.FrameOverLifetime = v),
        Setting.Of<FlipbookModule, ParticleFlipbookAnimation>("animation", "Animation", static m => m.Animation, static (m, v) => m.Animation = v,
            Array.ConvertAll(Enum.GetValues<ParticleFlipbookAnimation>(), static value => (ParticleEffectAssetJsonSerializer.GetFlipbookAnimationName(value), value))),
        Setting.Of<FlipbookModule, ParticleFlipbookRowMode>("row_mode", "Row Mode", static m => m.RowMode, static (m, v) => m.RowMode = v,
            Array.ConvertAll(Enum.GetValues<ParticleFlipbookRowMode>(), static value => (ParticleEffectAssetJsonSerializer.GetFlipbookRowModeName(value), value))),
        Setting.Of<FlipbookModule, int>("row", "Row", static m => m.Row, static (m, v) => m.Row = v, 0),
    ];

    internal static readonly Setting[] Ribbon =
    [
        Setting.Of<RibbonModule, float>("lifetime_seconds", "Lifetime", static m => m.LifetimeSeconds, static (m, v) => m.LifetimeSeconds = v, 0),
        Setting.Of<RibbonModule, float>("min_vertex_distance", "Min Vertex Distance", static m => m.MinVertexDistance, static (m, v) => m.MinVertexDistance = v, 0),
        Setting.Of<RibbonModule, int>("max_points", "Max Points", static m => m.MaxPoints, static (m, v) => m.MaxPoints = v, RibbonModule.MinPoints, RibbonModule.MaxPointsLimit),
        Setting.Of<RibbonModule, float>("width", "Width", static m => m.Width, static (m, v) => m.Width = v, 0),
        Setting.Of<RibbonModule, FloatCurve>("width_over_trail", "Width over Trail", static m => m.WidthOverTrail, static (m, v) => m.WidthOverTrail = v),
        Setting.Of<RibbonModule, ColorGradient>("color_over_trail", "Color over Trail", static m => m.ColorOverTrail, static (m, v) => m.ColorOverTrail = v),
        Setting.Of<RibbonModule, Guid>("texture_asset_id", "Texture", static m => m.TextureAssetId, static (m, v) => m.TextureAssetId = v),
        Setting.Of<RibbonModule, RibbonTextureMode>("texture_mode", "Texture Mode", static m => m.TextureMode, static (m, v) => m.TextureMode = v, ParticleEffectAssetJsonSerializer.RibbonTextureModeNames),
        Setting.Of<RibbonModule, RibbonAlignment>("alignment", "Alignment", static m => m.Alignment, static (m, v) => m.Alignment = v, ParticleEffectAssetJsonSerializer.RibbonAlignmentNames),
        Setting.Of<RibbonModule, Vector3>("width_axis", "Width Axis", static m => m.WidthAxis, static (m, v) => m.WidthAxis = v),
        Setting.Of<RibbonModule, float>("jitter", "Jitter", static m => m.Jitter, static (m, v) => m.Jitter = v, 0),
        Setting.Of<RibbonModule, float>("jitter_interval_seconds", "Jitter Interval", static m => m.JitterIntervalSeconds, static (m, v) => m.JitterIntervalSeconds = v, 0),
        Setting.Of<RibbonModule, bool>("inherit_particle_color", "Inherit Particle Color", static m => m.InheritParticleColor, static (m, v) => m.InheritParticleColor = v),
        Setting.Of<RibbonModule, bool>("die_with_particle", "Die with Particle", static m => m.DieWithParticle, static (m, v) => m.DieWithParticle = v),
        Setting.Of<RibbonModule, bool>("draw_particle", "Draw Particle", static m => m.DrawParticle, static (m, v) => m.DrawParticle = v),
        Setting.Of<RibbonModule, RibbonSmoothing>("smoothing", "Smoothing", static m => m.Smoothing, static (m, v) => m.Smoothing = v),
    ];
}
