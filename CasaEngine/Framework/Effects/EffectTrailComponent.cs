using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Effects;

/// <summary>
/// The root of the entity of a trail element (ADR-0380): it draws the living segments of the trail as quads of the particle
/// renderer, sorted together as one object (ADR-0590). The corners are in world coordinates: the transform of this component is not applied.
/// A runtime component, built by the visual effect runtime: it is neither saved nor copied.
/// </summary>
internal sealed partial class EffectTrailComponent : SceneComponent
{
    /// <summary>The fixed render queue of a trail: the default of a particle renderer.</summary>
    internal const int TrailRenderQueue = 3000;

    private readonly VisualEffectTrailElement _trail;
    private ParticleRendererComponent _reservedRenderer;

    public EffectTrailComponent(VisualEffectTrailElement trail, EffectTrailSamples samples)
    {
        _trail = trail;
        Samples = samples;
        Blend = trail.Blend;
        AllocateCurves();
    }

    /// <summary>The samples of the trail.</summary>
    public EffectTrailSamples Samples { get; }

    /// <summary>The draw order of the effect (<see cref="VisualEffectAsset.DrawOrder"/>).</summary>
    internal int DrawOrder { get; init; }

    /// <summary>The time of the effect at the last update of the logic.</summary>
    public double LogicTime { get; set; }

    /// <summary>The colour of the <c>color</c> track, rgb; white without track.</summary>
    public Vector3 ColorMultiplier { get; set; } = Vector3.One;

    /// <summary>The value of the <c>opacity</c> track; 1 without track.</summary>
    public float Opacity { get; set; } = 1f;

    /// <summary>The blend mode, alpha or additive.</summary>
    public RiggedMaterialBlendMode Blend { get; set; }

    /// <summary>The drawn state of the element on a render clock, or null (ADR-0378).</summary>
    internal EffectElementRenderState EffectRenderState { get; set; }

    /// <summary>The number of segments submitted by the last draw.</summary>
    internal int LastSubmittedSegmentCount { get; private set; }

    private EffectTrailComponent(EffectTrailComponent other) : base(other)
    {
        _trail = other._trail;
        Samples = new EffectTrailSamples(other._trail.MaxSamples, other._trail.SegmentLifetimeSeconds);
        Blend = other.Blend;
        ColorMultiplier = other.ColorMultiplier;
        Opacity = other.Opacity;
        DrawOrder = other.DrawOrder;
        JitterSeed = other.JitterSeed;
        AllocateCurves();
    }

    /// <summary>A copy without samples: only the runtime of the effect feeds a trail, so a copy draws nothing.</summary>
    public override EntityComponent Clone() => new EffectTrailComponent(this);

    public override void InitializeWithWorld(Scene.World.World world)
    {
        base.InitializeWithWorld(world);
        if (_reservedRenderer == null && world.Game?.GetGameComponent<ParticleRendererComponent>() is { } renderer)
        {
            // One packet and one quad per segment, the state before the last commit included: drawing allocates nothing.
            renderer.ReserveCapacity(PacketCapacity, QuadCapacity);
            renderer.ReserveExplicitQuads(QuadCapacity);
            _reservedRenderer = renderer;
        }
    }

    public override void Detach()
    {
        if (_reservedRenderer != null)
        {
            _reservedRenderer.ReleaseCapacity(PacketCapacity, QuadCapacity);
            _reservedRenderer.ReleaseExplicitQuads(QuadCapacity);
            _reservedRenderer = null;
        }

        base.Detach();
    }

    /// <summary>The samples of the ribbon are world coordinates: an origin shift moves them with its group (ADR-0323).</summary>
    internal override void OnEntityShifted(Vector3 offset)
    {
        base.OnEntityShifted(offset);
        Samples.Translate(offset);
        TranslateLine(offset);
        IsBoundingBoxDirty = true;
    }

    public override BoundingBox GetBoundingBox() => TryGetLivingBounds(out BoundingBox bounds) ? bounds : base.GetBoundingBox();

    /// <summary>The box of the living segments at the last update of the logic, in world coordinates; false without a segment.</summary>
    internal bool TryGetLivingBounds(out BoundingBox bounds)
    {
        if (IsLine)
        {
            return TryGetLineBounds(out bounds);
        }

        EffectTrailView view = Samples.Logic;
        int segments = Samples.CountLivingSegments(view, LogicTime);
        if (segments == 0)
        {
            bounds = default;
            return false;
        }

        Samples.Get(view, 0, out Vector3 basePosition, out Vector3 tipPosition, out _);
        bounds = new BoundingBox(Vector3.Min(basePosition, tipPosition), Vector3.Max(basePosition, tipPosition));
        for (int age = 1; age <= segments; age++)
        {
            Samples.Get(view, age, out basePosition, out tipPosition, out _);
            bounds.Min = Vector3.Min(bounds.Min, Vector3.Min(basePosition, tipPosition));
            bounds.Max = Vector3.Max(bounds.Max, Vector3.Max(basePosition, tipPosition));
        }

        if (_trail.Smoothing != null)
        {
            var margin = new Vector3(GetCurveMargin(view));
            bounds.Min -= margin;
            bounds.Max += margin;
        }

        return true;
    }

    public override void Draw(float elapsedTime)
    {
        base.Draw(elapsedTime);
        LastSubmittedSegmentCount = 0;

        // A trail drawn on a clock is shown by the drawn state of its element, not by the visibility of its entity (ADR-0378).
        if (EffectRenderState is { IsDrawnVisible: false } || Owner?.World?.CurrentRenderFrame is not { } frame)
        {
            return;
        }

        ParticleRendererComponent renderer = _reservedRenderer ?? Owner.World.Game?.GetGameComponent<ParticleRendererComponent>();
        if (renderer == null)
        {
            return;
        }

        EffectTrailDrawnState drawn = ReadLogic();
        if (EffectRenderState != null && EffectRenderState.TryGetDrawnTrail(out EffectTrailDrawnState stepState))
        {
            // Inside the render scope of its clock: the samples and values of the drawn step, aged at the time of that step.
            drawn = stepState;
        }

        using (renderer.OpenGroup(DrawOrder))
        {
            LastSubmittedSegmentCount = IsLine
                ? SubmitLine(renderer, in drawn, new ParticleView(in frame))
                : _trail.Smoothing != null
                    ? SubmitSmoothedBand(renderer, in drawn, frame.CameraPosition)
                    : Submit(renderer, Samples.Readable(drawn.View), drawn.Time, drawn.ColorMultiplier, drawn.Opacity, drawn.Blend,
                        frame.CameraPosition);
        }
    }

    /// <summary>The state the logic gives the trail at its last update: the samples it keeps, its time and the values of its tracks.</summary>
    internal EffectTrailDrawnState ReadLogic() => new(Samples.Logic, LogicTime, ColorMultiplier, Opacity, Blend, Head);

    private int Submit(ParticleRendererComponent renderer, EffectTrailView view, double time, Vector3 color, float opacity,
        RiggedMaterialBlendMode blend, Vector3 cameraPosition)
    {
        int segments = Samples.CountLivingSegments(view, time);
        var corners = new ParticleExplicitQuad();
        float factor = GetColorFactor(color);
        color /= factor;
        for (int segment = 0; segment < segments; segment++)
        {
            BuildQuad(_trail, Samples, view, segment, time, color, opacity, ref corners);
            Vector3 center = (corners.Position0 + corners.Position1 + corners.Position2 + corners.Position3) * 0.25f;
            ParticleRenderPacket packet = CreatePacket(center, blend, factor, Vector3.DistanceSquared(center, cameraPosition), segment);
            renderer.SubmitExplicitQuad(in packet, in corners);
        }

        return segments;
    }

    // ADR-0397: the light of a colour above 1 goes to the HDR factor of the packet, the 8-bit corners keep its part.
    private static float GetColorFactor(Vector3 color) => MathF.Max(1f, MathF.Max(color.X, MathF.Max(color.Y, color.Z)));

    private ParticleRenderPacket CreatePacket(Vector3 position, RiggedMaterialBlendMode blend, float colorFactor, float distanceSquared, int index)
    {
        var packet = new ParticleRenderPacket
        {
            Position = position,
            Color = Color.White,
            Alpha = 1f,
            TextureAssetId = _trail.TextureAssetId ?? Guid.Empty,
            BlendMode = blend switch
            {
                RiggedMaterialBlendMode.Additive => ParticleBlendMode.Additive,
                RiggedMaterialBlendMode.Subtractive => ParticleBlendMode.Subtractive,
                _ => ParticleBlendMode.Alpha,
            },
            SortMode = ParticleSortMode.Distance,
            RenderMode = ParticleRenderMode.Billboard,
            DepthTest = true,
            DepthWrite = false,
            RenderQueue = TrailRenderQueue,
            Layer = 0,
            ParticleIndex = index,
            // R1: a trail packet does not go through the extractor, the only one that computes the distance.
            DistanceToCameraSquared = distanceSquared,
        };
        if (colorFactor > 1f)
        {
            packet.ColorScale = new Vector3(colorFactor);
        }

        return packet;
    }

    /// <summary>
    /// The four corners of the segment <paramref name="segment"/> of <paramref name="view"/> (0 is the most recent), their texture
    /// coordinates and their colours: corner 0 and 3 at the most recent sample (base, tip), corner 1 and 2 at the older one (base,
    /// tip). The colour of a corner is the age gradient at the age of its sample, times the colour and opacity of the tracks.
    /// </summary>
    internal static void BuildQuad(VisualEffectTrailElement trail, EffectTrailSamples samples, EffectTrailView view, int segment,
        double time, Vector3 color, float opacity, ref ParticleExplicitQuad quad)
    {
        samples.Get(view, segment, out Vector3 newerBase, out Vector3 newerTip, out double newerTime);
        samples.Get(view, segment + 1, out Vector3 olderBase, out Vector3 olderTip, out double olderTime);
        double lifetime = samples.SegmentLifetimeSeconds;
        float newerAge = (float)Math.Clamp((time - newerTime) / lifetime, 0.0, 1.0);
        float olderAge = (float)Math.Clamp((time - olderTime) / lifetime, 0.0, 1.0);

        VisualEffectUvRect uv = trail.UvRect;
        float newerU;
        float olderU;
        if (trail.TextureMode == VisualEffectTrailTextureMode.RepeatPerSegment)
        {
            newerU = uv.U0;
            olderU = uv.U1;
        }
        else
        {
            newerU = MathHelper.Lerp(uv.U0, uv.U1, newerAge);
            olderU = MathHelper.Lerp(uv.U0, uv.U1, olderAge);
        }

        Color newerColor = CornerColor(trail, newerAge, color, opacity);
        Color olderColor = CornerColor(trail, olderAge, color, opacity);
        quad.Position0 = newerBase;
        quad.Position1 = olderBase;
        quad.Position2 = olderTip;
        quad.Position3 = newerTip;
        quad.TextureCoordinate0 = new Vector2(newerU, uv.V0);
        quad.TextureCoordinate1 = new Vector2(olderU, uv.V0);
        quad.TextureCoordinate2 = new Vector2(olderU, uv.V1);
        quad.TextureCoordinate3 = new Vector2(newerU, uv.V1);
        quad.Color0 = newerColor;
        quad.Color1 = olderColor;
        quad.Color2 = olderColor;
        quad.Color3 = newerColor;
    }

    private static Color CornerColor(VisualEffectTrailElement trail, float normalizedAge, Vector3 color, float opacity)
    {
        Vector4 age = trail.AgeColorStart is { } start && trail.AgeColorEnd is { } end
            ? Vector4.Lerp(start, end, normalizedAge)
            : Vector4.One;
        return new Color(
            MathHelper.Clamp(age.X * color.X, 0f, 1f),
            MathHelper.Clamp(age.Y * color.Y, 0f, 1f),
            MathHelper.Clamp(age.Z * color.Z, 0f, 1f),
            MathHelper.Clamp(age.W * opacity, 0f, 1f));
    }
}

/// <summary>What a trail draws at one step: the view of its samples, the time of its effect and the values of its tracks.</summary>
internal readonly record struct EffectTrailDrawnState(EffectTrailView View, double Time, Vector3 ColorMultiplier, float Opacity,
    RiggedMaterialBlendMode Blend, EffectTrailHead Head = default);
