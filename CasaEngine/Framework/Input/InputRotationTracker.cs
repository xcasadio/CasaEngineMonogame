namespace CasaEngine.Framework.Input;

/// <summary>
/// Follows the direction that four actions give, on eight positions, and keeps its last turns in one sense. A change of more
/// than 90 degrees or a change of sense starts again. No direction at all is not a position: it is skipped.
/// </summary>
internal sealed class InputRotationTracker
{
    // The most turns a rotation needs: its largest angle by turns of 45 degrees.
    private const int Capacity = InputSequenceValidator.MaxDegrees / InputSequenceValidator.DegreesStep;

    // Whether each action is held, and the place of the four directions in it.
    private readonly bool[] _isHeld;
    private readonly int _up;
    private readonly int _down;
    private readonly int _left;
    private readonly int _right;

    // A ring of the last turns, all in the same sense: their size in eighths, and when the direction before was left.
    private readonly int[] _sizes = new int[Capacity];
    private readonly double[] _startedAt = new double[Capacity];
    private int _count;
    private InputRotationSense _sense;

    // The last direction, from 0 (up) clockwise to 7, -1 when there is none yet, and when it was left for no direction.
    private int _direction = -1;
    private double _leftAt = double.NaN;

    public InputRotationTracker(bool[] isHeld, int up, int down, int left, int right)
    {
        _isHeld = isHeld;
        _up = up;
        _down = down;
        _left = left;
        _right = right;
    }

    /// <summary>The number of turns seen since the start. It names the last one.</summary>
    public long TurnCount { get; private set; }

    /// <summary>True for the place of one of the four directions.</summary>
    public bool IsDirection(int action) => action == _up || action == _down || action == _left || action == _right;

    /// <summary>Starts again, as if no direction had been seen.</summary>
    public void Forget()
    {
        _count = 0;
        _direction = -1;
        _leftAt = double.NaN;
    }

    /// <returns>True when the direction turned on this update.</returns>
    public bool Update(double now)
    {
        int direction = ReadDirection();
        if (direction < 0)
        {
            if (double.IsNaN(_leftAt))
            {
                _leftAt = now;
            }

            return false;
        }

        double startedAt = double.IsNaN(_leftAt) ? now : _leftAt;
        _leftAt = double.NaN;
        int previous = _direction;
        _direction = direction;
        if (previous < 0 || previous == direction)
        {
            return false;
        }

        int eighths = (direction - previous + 8) % 8;
        var sense = eighths <= 4 ? InputRotationSense.Clockwise : InputRotationSense.CounterClockwise;
        int size = eighths <= 4 ? eighths : 8 - eighths;
        if (size > 2)
        {
            _count = 0;
            return false;
        }

        if (sense != _sense)
        {
            _count = 0;
            _sense = sense;
        }

        int slot = (int)(TurnCount % Capacity);
        _sizes[slot] = size;
        _startedAt[slot] = startedAt;
        TurnCount++;
        _count = Math.Min(_count + 1, Capacity);
        return true;
    }

    /// <summary>
    /// True when the last turns make at least <paramref name="degrees"/> in this sense, the first of them started at
    /// <paramref name="earliest"/> or later, and all of them after the turn named <paramref name="lastUsedTurn"/>.
    /// </summary>
    public bool HasTurned(InputRotationSense sense, int degrees, double earliest, long lastUsedTurn)
    {
        if (sense != _sense)
        {
            return false;
        }

        long available = Math.Min(_count, TurnCount - lastUsedTurn);
        int angle = 0;
        for (long i = 0; i < available; i++)
        {
            int slot = (int)((TurnCount - 1 - i) % Capacity);
            if (_startedAt[slot] < earliest)
            {
                return false;
            }

            angle += _sizes[slot] * InputSequenceValidator.DegreesStep;
            if (angle >= degrees)
            {
                return true;
            }
        }

        return false;
    }

    private int ReadDirection()
    {
        int x = (_isHeld[_right] ? 1 : 0) - (_isHeld[_left] ? 1 : 0);
        int y = (_isHeld[_up] ? 1 : 0) - (_isHeld[_down] ? 1 : 0);
        return (x, y) switch
        {
            (0, 1) => 0,
            (1, 1) => 1,
            (1, 0) => 2,
            (1, -1) => 3,
            (0, -1) => 4,
            (-1, -1) => 5,
            (-1, 0) => 6,
            (-1, 1) => 7,
            _ => -1,
        };
    }
}
