namespace CasaEngine.Framework.Rendering.ScreenTransitions;

/// <summary>
/// The screen transition shown now, and the moment of it (ADR-0456). The game owns the clock: it pushes the elapsed time each time its own logic advances, so a
/// transition follows its pauses and its loadings. Nothing stops by itself: after its end a transition keeps its last state until <see cref="Clear"/>, across a change of world.
/// </summary>
/// <remarks>
/// A transition with <see cref="ScreenTransition.NeedsImage"/> draws the image of <see cref="FrozenFrames.FrozenFrameService"/>, which the game requests and
/// releases. As long as there is no image, the live view stays shown, then the backdrop alone once the transition has ended.
/// </remarks>
public sealed class ScreenTransitionService
{
    /// <summary>The transition shown, or null.</summary>
    public ScreenTransition Current { get; private set; }

    /// <summary>The moment of <see cref="Current"/> that is shown.</summary>
    public float ElapsedSeconds { get; private set; }

    /// <summary>The number that every random choice of the transition comes from: the same seed gives the same picture.</summary>
    public int Seed { get; private set; }

    /// <summary>True when <see cref="Current"/> has reached its end; false without a transition.</summary>
    public bool HasEnded => Current != null && ElapsedSeconds >= Current.Seconds;

    /// <summary>Shows <paramref name="transition"/> at the moment <paramref name="elapsedSeconds"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="transition"/> is null.</exception>
    /// <exception cref="ArgumentException">The delays of <paramref name="transition"/> do not fit in its length.</exception>
    public void Show(ScreenTransition transition, float elapsedSeconds, int seed = 0)
    {
        ArgumentNullException.ThrowIfNull(transition);
        if (!ReferenceEquals(transition, Current))
        {
            transition.Validate();
        }

        Current = transition;
        ElapsedSeconds = Math.Max(elapsedSeconds, 0f);
        Seed = seed;
    }

    /// <summary>Shows the live view again.</summary>
    public void Clear()
    {
        Current = null;
        ElapsedSeconds = 0f;
        Seed = 0;
    }
}
