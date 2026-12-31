using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Effects;

/// <summary>
/// The root of the entity of a beam element (ADR-0416): it is placed at the first end of the beam, and draws the beam and its
/// branches as one packet of the particle renderer, one object sorted at the middle of the beam (ADR-0590). A runtime component,
/// built by the visual effect runtime: it is neither saved nor copied.
/// </summary>
internal sealed class EffectBeamComponent : SceneComponent
{
    /// <summary>The fixed render queue of a beam: the default of a particle renderer.</summary>
    internal const int BeamRenderQueue = 3000;

    private readonly VisualEffectBeamElement _beam;
    private readonly uint _seed;
    private readonly Vector3 _up;
    private readonly bool _wrapsTexture;
    private readonly int _maxQuads;
    private ParticleRendererComponent _reservedRenderer;

    /// <param name="seed">The seed of the element (<see cref="EffectBeamShape.GetElementSeed"/>).</param>
    /// <param name="up">The up of the world, of length 1.</param>
    public EffectBeamComponent(VisualEffectBeamElement beam, uint seed, Vector3 up)
    {
        _beam = beam;
        _seed = seed;
        _up = up;
        // Only a texture that goes past its own edges: a stretched one keeps them clamped, so its two ends do not mix.
        _wrapsTexture = beam.TextureMode == VisualEffectBeamTextureMode.Tile || beam.FindTrack(VisualEffectProperty.UvOffset) != null;
        _maxQuads = EffectBeamShape.GetMaxQuads(beam);
        Blend = beam.Blend;
    }

    /// <summary>The draw order of the effect (<see cref="VisualEffectAsset.DrawOrder"/>).</summary>
    internal int DrawOrder { get; init; }

    /// <summary>The way from the first end, where the root is, to the second one.</summary>
    public Vector3 Span { get; set; }

    /// <summary>The time since the declared start of the element, in seconds.</summary>
    public double Age { get; set; }

    /// <summary>The part of the beam that is drawn, 0 to 1.</summary>
    public float VisibleLength { get; set; } = 1f;

    /// <summary>True when a track that is a step gave <see cref="VisibleLength"/> its value at this step.</summary>
    public bool VisibleLengthJumps { get; set; }

    /// <summary>What is added to the texture coordinates, x along the beam.</summary>
    public Vector2 UvOffset { get; set; }

    /// <summary>True when a track that is a step gave <see cref="UvOffset"/> its value at this step.</summary>
    public bool UvOffsetJumps { get; set; }

    /// <summary>The colour of the <c>color</c> track, above 1 allowed (ADR-0397); white without track.</summary>
    public Vector3 ColorMultiplier { get; set; } = Vector3.One;

    /// <summary>The value of the <c>opacity</c> track; 1 without track.</summary>
    public float Opacity { get; set; } = 1f;

    public RiggedMaterialBlendMode Blend { get; set; }

    /// <summary>The drawn state of the element on a render clock, or null (ADR-0378).</summary>
    internal EffectElementRenderState EffectRenderState { get; set; }

    /// <summary>The number of quads submitted by the last draw.</summary>
    internal int LastSubmittedQuadCount { get; private set; }

    private EffectBeamComponent(EffectBeamComponent other) : base(other)
    {
        _beam = other._beam;
        _seed = other._seed;
        _up = other._up;
        _wrapsTexture = other._wrapsTexture;
        _maxQuads = other._maxQuads;
        Blend = other.Blend;
        DrawOrder = other.DrawOrder;
    }

    /// <summary>A copy without its second end: only the runtime of the effect places a beam, so a copy draws nothing.</summary>
    public override EntityComponent Clone() => new EffectBeamComponent(this);

    public override void InitializeWithWorld(Scene.World.World world)
    {
        base.InitializeWithWorld(world);
        if (_reservedRenderer == null && world.Game?.GetGameComponent<ParticleRendererComponent>() is { } renderer)
        {
            // One packet, and every quad the shape can have: drawing allocates nothing.
            renderer.ReserveCapacity(1, _maxQuads);
            renderer.ReserveExplicitQuads(_maxQuads);
            _reservedRenderer = renderer;
        }
    }

    public override void Detach()
    {
        if (_reservedRenderer != null)
        {
            _reservedRenderer.ReleaseCapacity(1, _maxQuads);
            _reservedRenderer.ReleaseExplicitQuads(_maxQuads);
            _reservedRenderer = null;
        }

        base.Detach();
    }

    /// <summary>The box of every shape the beam can have between its two ends, so it does not change with the jitter.</summary>
    public override BoundingBox GetBoundingBox()
    {
        Vector3 start = WorldMatrixWithScale.Translation;
        Vector3 end = start + Span;
        var margin = new Vector3(EffectBeamShape.GetMargin(_beam, Span.Length()));
        return new BoundingBox(Vector3.Min(start, end) - margin, Vector3.Max(start, end) + margin);
    }

    /// <summary>The state the logic gives the beam at its last update.</summary>
    internal EffectBeamDrawnState ReadLogic()
        => new(Span, Age, VisibleLength, VisibleLengthJumps, UvOffset, UvOffsetJumps, ColorMultiplier, Opacity, Blend);

    /// <summary>What the shape depends on now: inside the render scope of its clock, at the drawn time.</summary>
    internal EffectBeamPose GetDrawnPose(out EffectBeamDrawnState drawn)
    {
        drawn = ReadLogic();
        if (EffectRenderState != null && EffectRenderState.TryGetDrawnBeam(out EffectBeamDrawnState between))
        {
            drawn = between;
        }

        // The root is drawn between its two steps too.
        Vector3 start = WorldMatrixWithScale.Translation;
        return new EffectBeamPose(_seed, start, start + drawn.Span, _up, drawn.Age, drawn.VisibleLength);
    }

    public override void Draw(float elapsedTime)
    {
        base.Draw(elapsedTime);
        LastSubmittedQuadCount = 0;

        // A beam drawn on a clock is shown by the drawn state of its element, not by the visibility of its entity (ADR-0378).
        if (EffectRenderState is { IsDrawnVisible: false } || Owner?.World?.CurrentRenderFrame is not { } frame)
        {
            return;
        }

        ParticleRendererComponent renderer = _reservedRenderer ?? Owner.World.Game?.GetGameComponent<ParticleRendererComponent>();
        if (renderer != null)
        {
            using (renderer.OpenGroup(DrawOrder))
            {
                LastSubmittedQuadCount = Submit(renderer, new ParticleView(in frame));
            }
        }
    }

    private int Submit(ParticleRendererComponent renderer, in ParticleView view)
    {
        EffectBeamPose pose = GetDrawnPose(out EffectBeamDrawnState drawn);
        Span<RibbonPoint> buffer = stackalloc RibbonPoint[EffectBeamShape.GetMaxPoints(VisualEffectBeamElement.MaxSegments)];
        Span<RibbonPoint> branchBuffer = stackalloc RibbonPoint[EffectBeamShape.GetMaxPoints(VisualEffectBeamElement.MaxSegments)];
        EffectBeamLine line = EffectBeamShape.BuildBeam(_beam, in pose, buffer);
        if (line.Count < 2)
        {
            return 0;
        }

        // The corners have 8 bits: the strongest intensity of the gradient goes to the packet, its part to the corners (ADR-0397).
        float peak = _beam.ColorOverLength is { } gradient ? ParticleRibbonExtractor.GetPeakIntensity(gradient) : 1f;
        float opacity = MathHelper.Clamp(drawn.Opacity, 0f, 1f);
        // The texture repeats, so whole turns are left out: the coordinates stay small and exact.
        Vector2 offset = _wrapsTexture ? new Vector2(drawn.UvOffset.X - MathF.Floor(drawn.UvOffset.X), drawn.UvOffset.Y) : Vector2.Zero;

        // The branches first: turning the beam to the camera keeps its line, but they read it as it was built.
        int first = -1;
        int quads = 0;
        for (int branch = 0; branch < (_beam.Branches?.Count ?? 0); branch++)
        {
            EffectBeamLine branchLine = EffectBeamShape.BuildBranch(_beam, in pose, branch, buffer[..line.Count], branchBuffer, out float start);
            if (branchLine.Count >= 2)
            {
                Span<RibbonPoint> points = branchBuffer[..branchLine.Count];
                Color color = GetColor(start, peak, opacity);
                for (int index = 0; index < points.Length; index++)
                {
                    points[index].Color = color;
                }

                Write(points, in branchLine, in view);
            }
        }

        Span<RibbonPoint> beamPoints = buffer[..line.Count];
        for (int index = 0; index < beamPoints.Length; index++)
        {
            beamPoints[index].Color = GetColor(beamPoints[index].Age, peak, opacity);
        }

        Write(beamPoints, in line, in view);
        Vector3 middle = (pose.Start + pose.End) * 0.5f;
        var packet = new ParticleRenderPacket
        {
            Position = middle,
            Color = Color.White,
            Alpha = 1f,
            ColorScale = peak * drawn.ColorMultiplier,
            TextureAssetId = _beam.TextureAssetId ?? Guid.Empty,
            WrapsTextureAlong = _wrapsTexture,
            BlendMode = drawn.Blend switch
            {
                RiggedMaterialBlendMode.Additive => ParticleBlendMode.Additive,
                RiggedMaterialBlendMode.Subtractive => ParticleBlendMode.Subtractive,
                _ => ParticleBlendMode.Alpha,
            },
            SortMode = ParticleSortMode.Distance,
            DepthTest = true,
            DepthWrite = false,
            RenderQueue = BeamRenderQueue,
            Layer = 0,
            DistanceToCameraSquared = Vector3.DistanceSquared(middle, view.CameraPosition),
        };
        packet.SetExplicitQuads(first, quads);
        renderer.Submit(in packet);
        return quads;

        void Write(Span<RibbonPoint> points, in EffectBeamLine shape, in ParticleView sight)
        {
            RibbonGeometry.Orient(points, in sight, null);
            EffectBeamShape.WriteQuads(_beam, in shape, points, offset, renderer.ExplicitQuads.Add(points.Length - 1, out int added));
            first = first < 0 ? added : first;
            quads += points.Length - 1;
        }
    }

    private Color GetColor(float place, float peak, float opacity)
    {
        if (_beam.ColorOverLength is not { } gradient)
        {
            return new Color(1f, 1f, 1f, opacity);
        }

        Vector4 color = gradient.Evaluate(place).ToVector4();
        float part = peak > 0f ? gradient.EvaluateIntensity(place) / peak : 1f;
        return new Color(new Vector4(color.X * part, color.Y * part, color.Z * part, color.W * opacity));
    }
}

/// <summary>What a beam draws at one step; its first end is the root of its element, which the clock interpolates.</summary>
internal readonly record struct EffectBeamDrawnState(Vector3 Span, double Age, float VisibleLength, bool VisibleLengthJumps, Vector2 UvOffset,
    bool UvOffsetJumps, Vector3 ColorMultiplier, float Opacity, RiggedMaterialBlendMode Blend)
{
    /// <summary>
    /// The state between two steps: the end, the age, and the visible length and texture offset that did not jump are on their way,
    /// everything else is that of the drawn step.
    /// </summary>
    public static EffectBeamDrawnState Between(in EffectBeamDrawnState previous, in EffectBeamDrawnState current, float amount)
    {
        if (amount >= 1f)
        {
            return current;
        }

        return previous with
        {
            Span = Vector3.Lerp(previous.Span, current.Span, amount),
            Age = previous.Age + (current.Age - previous.Age) * amount,
            VisibleLength = current.VisibleLengthJumps ? previous.VisibleLength : MathHelper.Lerp(previous.VisibleLength, current.VisibleLength, amount),
            UvOffset = current.UvOffsetJumps ? previous.UvOffset : Vector2.Lerp(previous.UvOffset, current.UvOffset, amount),
        };
    }
}
