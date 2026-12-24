using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;

namespace CasaEngine.Framework.Scene.CameraShakes;

/// <summary>One shake of one camera (ADR-0417), pooled by <see cref="CameraShakeSystem"/>.</summary>
internal sealed class CameraShake : CameraOffsetLayer
{
    private CameraShakeSettings _settings;

    /// <summary>The system that made this shake.</summary>
    public required CameraShakeSystem System { get; init; }

    public CameraComponent Camera { get; private set; }

    /// <summary>True when the world advances the shake; false when a cutscene gives its time.</summary>
    public bool AdvancesWithWorld { get; private set; }

    /// <summary>False until the first update of the world that follows the start: this one shows the shake at its start.</summary>
    public bool HasStarted { get; set; }

    /// <summary>The time since the start.</summary>
    public double Time { get; private set; }

    /// <summary>True from the end of the shake: its offset is zero, and its last step may still be drawn.</summary>
    public bool IsOver { get; private set; }

    /// <summary>True when the shake is over and nothing of it is left to draw.</summary>
    public bool IsDone => IsOver && IsAtRest;

    /// <summary>True from the start of the shake until it leaves its camera.</summary>
    public bool IsHeld { get; private set; }

    /// <summary>Changes each time the shake is given back, so that an older handle becomes stale.</summary>
    public int Generation { get; private set; }

    public void Take(CameraComponent camera, in CameraShakeSettings settings, bool advancesWithWorld, RenderInterpolationClock clock)
    {
        _settings = settings;
        Camera = camera;
        AdvancesWithWorld = advancesWithWorld;
        HasStarted = false;
        Time = 0d;
        IsOver = false;
        IsHeld = true;
        Attach(clock);
        camera.AddOffset(this);
    }

    public void SetTime(double seconds)
    {
        Time = seconds;
        IsOver |= seconds >= _settings.Seconds;
        Offset = IsOver ? default : CameraShakeLaw.Evaluate(in _settings, seconds);
    }

    /// <summary>Ends the shake where it is: the logic has no offset any more, and a render clock draws the way back to it.</summary>
    public void End()
    {
        IsOver = true;
        Offset = default;
    }

    /// <summary>Leaves the camera at once.</summary>
    public void GiveBack()
    {
        IsHeld = false;
        Generation++;
        Detach();
        Camera.RemoveOffset(this);
        Camera = null;
    }
}
