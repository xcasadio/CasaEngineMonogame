using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// The tint in progress of a sprite component: linear from the start colour to the target over a duration, in the time the
/// component receives. Shared by <see cref="StaticSpriteComponent"/> and <see cref="AnimatedSpriteComponent"/>. Allocates nothing.
/// </summary>
internal struct SpriteTint
{
    private Color _start;
    private Color _target;
    private float _duration;
    private float _elapsed;

    /// <summary>True while the tint has not ended nor been stopped.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Starts a tint from <paramref name="current"/>, in place of the one in progress, and returns the colour to show now.</summary>
    public Color Start(Color current, Color target, float duration)
    {
        if (!(duration >= 0.0f) || float.IsInfinity(duration))
        {
            throw new ArgumentOutOfRangeException(nameof(duration), duration, "The duration must be a finite number of at least 0.");
        }

        if (duration == 0.0f)
        {
            IsActive = false;
            return target;
        }

        _start = current;
        _target = target;
        _duration = duration;
        _elapsed = 0.0f;
        IsActive = true;
        return current;
    }

    public void Stop()
    {
        IsActive = false;
    }

    /// <summary>Advances an active tint and returns its colour, exactly the target at the end.</summary>
    public Color Advance(float elapsedTime)
    {
        _elapsed += elapsedTime;
        if (_elapsed >= _duration)
        {
            IsActive = false;
            return _target;
        }

        var t = _elapsed / _duration;
        return new Color(
            LerpChannel(_start.R, _target.R, t),
            LerpChannel(_start.G, _target.G, t),
            LerpChannel(_start.B, _target.B, t),
            LerpChannel(_start.A, _target.A, t));
    }

    private static byte LerpChannel(byte from, byte to, float t)
    {
        return (byte)MathF.Round(from + (to - from) * t, MidpointRounding.AwayFromZero);
    }
}
