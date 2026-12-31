using CasaEngine.Core.Math;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.RenderGroups;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Effects;

/// <summary>
/// The drawn state of a mesh, particles, trail or beam element of a visual effect that is drawn at the render time of a clock (ADR-0378):
/// its visibility and the values of its effect draw, kept at the two last committed steps of the clock. The transform of the
/// root of the element is interpolated by the clock itself (ADR-0350); these values are drawn by step, without interpolation,
/// except those that are a motion of the mesh, drawn between the two steps: a texture offset whose track is not a step
/// (ADR-0414) and the time of a morph clip (ADR-0410).
/// A particles element also keeps its living particles at the two steps, so that the particles drawn are those of the drawn
/// step, placed by the drawn root. A trail element keeps, at the two steps, the view of its ring of samples, the time of its
/// effect and the values of its tracks; its ring is not copied (ADR-0380). A beam element draws its far end, its age, its visible
/// length and its texture offset between the two steps (ADR-0416). The tint of a render group (ADR-0436) and a screen
/// veil (ADR-0434) have no entity: they keep their own steps, and this state only holds them until their last step was drawn.
/// </summary>
/// <remarks>
/// At every commit that is not at the same instant as the previous one, the state before takes the state after, whatever the
/// alpha the drawing started from, and the state after takes the logic state: a state by step moves one step forward at each
/// commit and never back. A commit at the same instant keeps the state before. Inside the render scope of the clock the state
/// after is drawn once <see cref="RenderInterpolationClock.Alpha"/> reaches 1, the state before until then; outside the scope,
/// the logic state. Allocates nothing once built.
/// </remarks>
internal sealed class EffectElementRenderState : IRenderInterpolated
{
    private readonly Scene.World.World _world;
    private readonly StaticModelEffectDraw _draw;
    private readonly ParticleSystemComponent _particles;
    private readonly ParticleRuntimeInstance _particleInstance;
    private ParticleRenderSnapshot _previousParticles;
    private ParticleRenderSnapshot _currentParticles;
    private readonly EffectTrailComponent _trail;
    private EffectTrailDrawnState _previousTrail;
    private EffectTrailDrawnState _currentTrail;
    private readonly EffectBeamComponent _beam;
    private EffectBeamDrawnState _previousBeam;
    private EffectBeamDrawnState _currentBeam;
    private StepState _previous;
    private StepState _current;
    private BoundingBox _previousBounds;
    private BoundingBox _currentBounds;
    private RenderTransformSample _previousBoundsRoot;
    private RenderTransformSample _currentBoundsRoot;
    private readonly bool _clockWasInWorld;
    private bool _placed;
    private bool _released;

    public EffectElementRenderState(Scene.World.World world, RenderInterpolationClock clock, VisualEffectRuntime effect, Entity entity, StaticModelEffectDraw draw, ParticleSystemComponent particles,
        EffectTrailComponent trail = null, EffectBeamComponent beam = null)
    {
        _world = world;
        Clock = clock;
        Effect = effect;
        Entity = entity;
        _draw = draw;
        _particles = particles;
        _trail = trail;
        _beam = beam;
        _clockWasInWorld = IsClockInWorld();
        _current = ReadLogic();
        _previous = _current;
        if (trail != null)
        {
            _currentTrail = trail.ReadLogic();
            _previousTrail = _currentTrail;
        }
        if (beam != null)
        {
            _currentBeam = beam.ReadLogic();
            _previousBeam = _currentBeam;
        }
        if (particles?.RuntimeInstance is { } instance)
        {
            // The buffers of both steps are allocated here, at the capacity of every emitter: capturing allocates nothing.
            _particleInstance = instance;
            _previousParticles = new ParticleRenderSnapshot(instance);
            _currentParticles = new ParticleRenderSnapshot(instance);
            _currentParticles.Capture(instance);
            _previousParticles.Capture(instance);
        }
    }

    /// <summary>The clock the element is drawn on.</summary>
    public RenderInterpolationClock Clock { get; }

    /// <summary>The effect of the element; null for the tint of a cutscene action.</summary>
    public VisualEffectRuntime Effect { get; }

    /// <summary>The entity of the element, destroyed when the element is released. Null for the tint of a render group and for a screen veil.</summary>
    public Entity Entity { get; }

    /// <summary>The particle effect the element holds, given back when the element is released. Null for a mesh element.</summary>
    public AssetHandle<ParticleEffectAsset> ParticleHandle { get; set; }

    /// <summary>
    /// True when the texture offset of the draw is interpolated between the two steps (ADR-0414), but across a jump
    /// (<see cref="UvOffsetJumps"/>); false draws it by step.
    /// </summary>
    public bool InterpolatesUvOffset { get; init; }

    /// <summary>True when the texture offset of the logic jumped to its value at this step, by a curve that is a step (ADR-0437, ADR-0414).</summary>
    public bool UvOffsetJumps { get; set; }

    /// <summary>
    /// True when the element plays a morph clip: its time, not its weights, is interpolated between the two steps, so the shapes the
    /// clip has between them are drawn and a clip that loops is folded after the interpolation (ADR-0410).
    /// </summary>
    public bool InterpolatesMorphTime { get; init; }

    /// <summary>The tint of a render group, removed when the element is released (ADR-0436). Stale for every other element.</summary>
    public RenderGroupTintHandle GroupTint { get; init; }

    /// <summary>The hide of a render group a play held, ended when this state is released (ADR-0463). Stale for every element.</summary>
    public RenderGroupHideHandle GroupHide { get; init; }

    /// <summary>The screen veil of the element, removed when the element is released (ADR-0434). Null for every other element.</summary>
    public ScreenVeil Veil { get; init; }

    /// <summary>The image the effect gives back when this state is released (ADR-0568). Null for every element.</summary>
    public EffectCaptureState Capture { get; init; }

    /// <summary>The service that holds <see cref="Veil"/>.</summary>
    public ScreenEffectService VeilService { get; init; }

    /// <summary>The visibility of the logic: started, shown by its visible track and not ended.</summary>
    public bool LogicVisible { get; set; }

    /// <summary>The number of commits of the clock when the logic of the element ended; set when it waits for its release.</summary>
    public int EndCommitCount { get; private set; }

    /// <summary>True when the clock belonged to the world when the logic of the element ended.</summary>
    public bool ClockWasInWorldAtEnd { get; private set; }

    /// <summary>The visibility to draw: the state by step inside the render scope of the clock, the logic state outside.</summary>
    public bool IsDrawnVisible => Clock.IsRenderScopeOpen ? Selected().Visible : LogicVisible;

    /// <summary>The values of the effect draw to draw inside the render scope of the clock; false outside, where the logic values are drawn.</summary>
    public bool TryGetDrawnValues(out StaticModelEffectDrawValues values)
    {
        if (!Clock.IsRenderScopeOpen)
        {
            values = default;
            return false;
        }

        values = Selected().Values;
        float alpha = Math.Min(Clock.Alpha, 1f);
        if (InterpolatesUvOffset && !_current.UvOffsetJumps)
        {
            values = values with { UvTransform = Vector4.Lerp(_previous.Values.UvTransform, _current.Values.UvTransform, alpha) };
        }

        if (InterpolatesMorphTime)
        {
            values = values with { MorphTime = Lerp(_previous.Values.MorphTime, _current.Values.MorphTime, alpha) };
        }

        return true;
    }

    /// <summary>
    /// The particles to draw inside the render scope of the clock, those of the drawn step, with the colour factor of the element
    /// at that step (ADR-0397); false outside, where the living particles of the logic are drawn, and for an element whose
    /// particle instance is no longer the one it was built with.
    /// </summary>
    public bool TryGetDrawnParticles(out ParticleRenderSnapshot snapshot, out Vector3 colorScale)
    {
        if (!Clock.IsRenderScopeOpen || _particleInstance == null || !ReferenceEquals(_particles.RuntimeInstance, _particleInstance))
        {
            snapshot = null;
            colorScale = Vector3.One;
            return false;
        }

        snapshot = Clock.Alpha >= 1f ? _currentParticles : _previousParticles;
        colorScale = Selected().ColorScale;
        return true;
    }

    /// <summary>The samples and values of the trail to draw inside the render scope of the clock; false outside, where the logic is drawn.</summary>
    public bool TryGetDrawnTrail(out EffectTrailDrawnState drawn)
    {
        if (!Clock.IsRenderScopeOpen || _trail == null)
        {
            drawn = default;
            return false;
        }

        drawn = Clock.Alpha >= 1f ? _currentTrail : _previousTrail;
        return true;
    }

    /// <summary>The values of the beam to draw inside the render scope of the clock; false outside, where the logic is drawn.</summary>
    public bool TryGetDrawnBeam(out EffectBeamDrawnState drawn)
    {
        if (!Clock.IsRenderScopeOpen || _beam == null)
        {
            drawn = default;
            return false;
        }

        drawn = EffectBeamDrawnState.Between(in _previousBeam, in _currentBeam, Clock.Alpha);
        return true;
    }

    void IRenderInterpolated.CaptureStep(bool keepPrevious, float fromAlpha)
    {
        // fromAlpha only shortens the interpolation of the transform and of the motions of a mesh (a texture offset, a morph clip):
        // a state by step never goes back (ADR-0378).
        if (!keepPrevious)
        {
            // A motion draws on from where the drawing is, as the transform; before its birth the element drew nothing.
            bool wasDrawn = _previous.Visible;
            StaticModelEffectDrawValues drawn = _current.Values;
            if (wasDrawn && fromAlpha < 1f)
            {
                if (InterpolatesUvOffset && !_current.UvOffsetJumps)
                {
                    drawn = drawn with { UvTransform = Vector4.Lerp(_previous.Values.UvTransform, drawn.UvTransform, fromAlpha) };
                }

                if (InterpolatesMorphTime)
                {
                    drawn = drawn with { MorphTime = Lerp(_previous.Values.MorphTime, drawn.MorphTime, fromAlpha) };
                }
            }

            // Drawn on from between the two steps before, the place it starts from is in the box of both, even when the first one was
            // hidden. The samples of a trail are drawn where they are.
            _previousBounds = fromAlpha < 1f && _trail == null ? BoundingBox.CreateMerged(_previousBounds, _currentBounds) : _currentBounds;
            _previousBoundsRoot = _currentBoundsRoot;
            _previous = _current with { Values = drawn };
            if (_particleInstance != null)
            {
                (_previousParticles, _currentParticles) = (_currentParticles, _previousParticles);
            }

            _previousTrail = _currentTrail;
            if (_beam != null)
            {
                _previousBeam = wasDrawn ? EffectBeamDrawnState.Between(in _previousBeam, in _currentBeam, fromAlpha) : _currentBeam;
            }
        }

        bool jumped = keepPrevious && _current.UvOffsetJumps;
        _current = ReadLogic();
        _current = _current with { UvOffsetJumps = _current.UvOffsetJumps || jumped };
        if (_trail != null)
        {
            _currentTrail = _trail.ReadLogic();
        }

        if (_beam != null)
        {
            EffectBeamDrawnState logic = _beam.ReadLogic();
            _currentBeam = logic with
            {
                VisibleLengthJumps = logic.VisibleLengthJumps || (keepPrevious && _currentBeam.VisibleLengthJumps),
                UvOffsetJumps = logic.UvOffsetJumps || (keepPrevious && _currentBeam.UvOffsetJumps),
            };
        }

        if (HasCapturedParticles)
        {
            _currentParticles.Capture(_particleInstance);
        }

        CaptureBounds();
    }

    // The element is drawn on its way from the state before to the state after until the next commit, so it holds the box of both in
    // the spatial index. A state before that was not shown is drawn nowhere, an element shown at neither does not move.
    private void CaptureBounds()
    {
        _placed |= _current.Visible;
        if (Entity == null || Entity.ToBeRemoved || !_placed)
        {
            return;
        }

        ReadBounds();
        if (!_previous.Visible && !_current.Visible)
        {
            return;
        }

        BoundingBox drawn = _currentBounds;
        if (_previous.Visible)
        {
            drawn = BoundingBox.CreateMerged(drawn, _previousBounds);
            if (HasCapturedParticles && Entity.RootComponent.LocalTransform.TryGetRenderStates(out RenderTransformSample from, out RenderTransformSample to))
            {
                // The particles of the state before are carried by the root to its state after, where the living ones may be less spread.
                // They are measured at both places again: a root without a size at one of them has no inverse to go back by.
                if (from != _previousBoundsRoot)
                {
                    _previousParticles.ExpandByLocalSpace(ref drawn, _particleInstance, from.ToMatrix());
                }

                if (to != _previousBoundsRoot)
                {
                    _previousParticles.ExpandByLocalSpace(ref drawn, _particleInstance, to.ToMatrix());
                }
            }
        }

        _world.HoldSpatialBounds(Entity, drawn);
    }

    private void ReadBounds()
    {
        _currentBounds = Entity.GetBoundingBox();
        _currentBoundsRoot = Entity.RootComponent.LocalTransform.LogicSample;
    }

    // False for an element without particles, or whose particle instance is no longer the one it was built with.
    private bool HasCapturedParticles => _particleInstance != null && ReferenceEquals(_particles.RuntimeInstance, _particleInstance);

    /// <summary>The element was placed without interpolation: it is not drawn on from where it waited before.</summary>
    public void ResetBounds()
    {
        _placed = true;
        ReadBounds();
        _previousBounds = _currentBounds;
    }

    /// <summary>The logic of the element ended: it is hidden in its logic state and waits for the commits that draw its last step.</summary>
    public void MarkEnded()
    {
        LogicVisible = false;
        _world.RuntimeSystems.RenderGroups.SetTint(GroupTint, Vector3.One, 0f);
        _world.RuntimeSystems.RenderGroups.SetHidden(GroupHide, false);
        if (Veil != null)
        {
            Veil.Opacity = 0f;
        }

        Capture?.End();
        EndCommitCount = Clock.CommitCount;
        ClockWasInWorldAtEnd = IsClockInWorld();
    }

    /// <summary>True once the world released the clock of the element, which it had when the element was built: nothing draws it between two steps any more.</summary>
    public bool IsClockReleased => _clockWasInWorld && !IsClockInWorld();

    /// <summary>
    /// True once the last step of the element was drawn: two commits after the end of its logic (the first one draws the step
    /// before the end, the second one the end itself), or once its clock left the world it belonged to.
    /// </summary>
    public bool IsDrawnToItsEnd => Clock.CommitCount - EndCommitCount >= 2 || (ClockWasInWorldAtEnd && !IsClockInWorld());

    /// <summary>Destroys the entity of the element, gives its particle effect back and leaves the clock. Does nothing twice.</summary>
    public void Release()
    {
        if (_released)
        {
            return;
        }

        _released = true;
        LogicVisible = false;
        Clock.Detach(this);
        if (Entity != null && !Entity.ToBeRemoved && CutsceneActionCoroutineFactory.IsEntityInWorld(_world, Entity))
        {
            Entity.Destroy();
        }

        _world.RuntimeSystems.RenderGroups.RemoveTint(GroupTint);
        _world.RuntimeSystems.RenderGroups.Show(GroupHide);
        VeilService?.RemoveVeil(Veil);
        Capture?.Release();
        ParticleHandle?.Dispose();
        ParticleHandle = null;

        // The samples of a trail were kept for its last drawn step (ADR-0380).
        _trail?.Samples.Clear();
    }

    // Exact at both ends, so that a clip is drawn at the very time of a step.
    private static double Lerp(double from, double to, float amount) => amount >= 1f ? to : from + (to - from) * amount;

    private StepState Selected() => Clock.Alpha >= 1f ? _current : _previous;

    private StepState ReadLogic() => new(LogicVisible, _draw != null ? _draw.LogicValues : default, _particles?.ColorScale ?? Vector3.One, UvOffsetJumps);

    private bool IsClockInWorld()
    {
        IReadOnlyList<RenderInterpolationClock> clocks = _world.RuntimeSystems.RenderInterpolationClocks;
        for (int index = 0; index < clocks.Count; index++)
        {
            if (ReferenceEquals(clocks[index], Clock))
            {
                return true;
            }
        }

        return false;
    }

    private readonly record struct StepState(bool Visible, StaticModelEffectDrawValues Values, Vector3 ColorScale, bool UvOffsetJumps);
}
