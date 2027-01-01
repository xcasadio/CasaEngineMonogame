using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.ParallaxLayers;

/// <summary>
/// The movement a parallax layer makes alone (ADR-0612 D6): the integral of a speed that stays, or that goes to another one in a
/// straight line. The integral of the line is exact, so the same time gives the same place however it is cut. In double, for a
/// layer that scrolls for hours.
/// </summary>
internal struct LayerScroll
{
    private double _x;
    private double _y;
    private Vector2 _speed;
    private Vector2 _startSpeed;
    private Vector2 _targetSpeed;
    private float _duration;
    private double _elapsed;

    /// <summary>The distance covered, in world units, less the whole cells <see cref="Advance"/> took out of it.</summary>
    public readonly Vector2 Distance => new((float)_x, (float)_y);

    /// <summary>The speed now, in world units per second. Writing it replaces a transition.</summary>
    public Vector2 Speed
    {
        readonly get => _speed;
        set
        {
            _speed = value;
            _duration = 0f;
        }
    }

    /// <summary>True while the speed changes.</summary>
    public readonly bool IsChangingSpeed => _duration > 0f;

    /// <summary>True when the layer neither scrolls nor has scrolled.</summary>
    public readonly bool IsStill => _speed == Vector2.Zero && _duration <= 0f && _x == 0.0 && _y == 0.0;

    /// <summary>Goes from the speed now to <paramref name="speed"/> in <paramref name="seconds"/>; at once for 0.</summary>
    public void ChangeSpeed(Vector2 speed, float seconds)
    {
        if (seconds <= 0f)
        {
            Speed = speed;
            return;
        }

        _startSpeed = _speed;
        _targetSpeed = speed;
        _duration = seconds;
        _elapsed = 0.0;
    }

    public void Reset()
    {
        _x = 0.0;
        _y = 0.0;
    }

    /// <summary>
    /// Advances by <paramref name="seconds"/>. On an axis where <paramref name="cell"/> is above 0 the image comes back every
    /// cell: the distance stays below one.
    /// </summary>
    public void Advance(float seconds, Vector2 cell)
    {
        double steady = seconds;
        if (_duration > 0f)
        {
            double from = _elapsed;
            double to = Math.Min(from + seconds, _duration);
            steady = from + seconds - to;

            // The integral of start + (target - start) t / duration.
            double time = to - from;
            double gained = (to * to - from * from) / (2.0 * _duration);
            _x += _startSpeed.X * time + ((double)_targetSpeed.X - _startSpeed.X) * gained;
            _y += _startSpeed.Y * time + ((double)_targetSpeed.Y - _startSpeed.Y) * gained;
            _elapsed = to;
            if (to >= _duration)
            {
                Speed = _targetSpeed;
            }
            else
            {
                _speed = Vector2.Lerp(_startSpeed, _targetSpeed, (float)(to / _duration));
            }
        }

        _x = Wrap(_x + _speed.X * steady, cell.X);
        _y = Wrap(_y + _speed.Y * steady, cell.Y);
    }

    private static double Wrap(double distance, float cell) => cell > 0f ? Math.IEEERemainder(distance, cell) : distance;
}
