using CasaEngine.Core.Math;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Interpolation;

namespace CasaEngine.Framework.Effects;

/// <summary>
/// The drawn state of a mesh or particles element of a visual effect that is drawn at the render time of a clock (ADR-0351):
/// its visibility and the values of its effect draw, kept at the two last committed steps of the clock. The transform of the
/// root of the element is interpolated by the clock itself (ADR-0323); these values are drawn by step, without interpolation.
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
    private StepState _previous;
    private StepState _current;
    private bool _released;

    public EffectElementRenderState(Scene.World.World world, RenderInterpolationClock clock, VisualEffectRuntime effect, Entity entity, StaticModelEffectDraw draw)
    {
        _world = world;
        Clock = clock;
        Effect = effect;
        Entity = entity;
        _draw = draw;
        _current = ReadLogic();
        _previous = _current;
    }

    /// <summary>The clock the element is drawn on.</summary>
    public RenderInterpolationClock Clock { get; }

    /// <summary>The effect of the element.</summary>
    public VisualEffectRuntime Effect { get; }

    /// <summary>The entity of the element, destroyed when the element is released.</summary>
    public Entity Entity { get; }

    /// <summary>The particle effect the element holds, given back when the element is released. Null for a mesh element.</summary>
    public AssetHandle<ParticleEffectAsset> ParticleHandle { get; set; }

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
        return true;
    }

    void IRenderInterpolated.CaptureStep(bool keepPrevious, float fromAlpha)
    {
        // fromAlpha only shortens the interpolation of the transform: a state by step never goes back (ADR-0351).
        if (!keepPrevious)
        {
            _previous = _current;
        }

        _current = ReadLogic();
    }

    /// <summary>The logic of the element ended: it is hidden in its logic state and waits for the commits that draw its last step.</summary>
    public void MarkEnded()
    {
        LogicVisible = false;
        EndCommitCount = Clock.CommitCount;
        ClockWasInWorldAtEnd = IsClockInWorld();
    }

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

        ParticleHandle?.Dispose();
        ParticleHandle = null;
    }

    private StepState Selected() => Clock.Alpha >= 1f ? _current : _previous;

    private StepState ReadLogic() => new(LogicVisible, _draw != null ? _draw.LogicValues : default);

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

    private readonly record struct StepState(bool Visible, StaticModelEffectDrawValues Values);
}
