using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.AI.Navigation;

public sealed class WanderSteeringBehaviorRuntime : SteeringBehaviorRuntime
{
    // The wander direction is drawn once per sixtieth of a second, whatever the update rate (ADR-0589).
    private const float DrawInterval = 1f / 60f;
    private const int MaxDrawsPerUpdate = 4;
    // Part of an interval by which the accumulated time may fall short, so that rounding does not skip a draw.
    private const float DrawTolerance = 0.001f;

    private float _drawTime;
    private readonly Random _random;
    private Vector3 _wanderTarget;

    public WanderSteeringBehaviorRuntime(string name = "wander", float weight = 1.0f)
        : this(new Random(), name, weight)
    {
    }

    internal WanderSteeringBehaviorRuntime(Random random, string name = "wander", float weight = 1.0f)
        : base(name, weight)
    {
        _random = random;
        float theta = (float)(_random.NextDouble() * MathHelper.TwoPi);
        _wanderTarget = new Vector3(MathF.Cos(theta), MathF.Sin(theta), 0.0f);
    }

    public float Distance { get; set; } = 72.0f;

    public float Radius { get; set; } = 36.0f;

    public float JitterPerSecond { get; set; } = 30.0f;

    public Vector3 WanderTarget => _wanderTarget;

    public Vector3 LastTargetPosition { get; private set; }

    protected override Vector3 Calculate(SteeringAgentKinematics kinematics, SteeringAgentComponent agent, float elapsedTime)
    {
        float jitter = Math.Max(0.0f, JitterPerSecond) * DrawInterval;
        _drawTime += Math.Max(0.0f, elapsedTime);
        for (int draw = 0; draw < MaxDrawsPerUpdate && _drawTime >= DrawInterval * (1f - DrawTolerance); draw++)
        {
            _drawTime -= DrawInterval;
            _wanderTarget += new Vector3(
                ((float)_random.NextDouble() * 2.0f - 1.0f) * jitter,
                ((float)_random.NextDouble() * 2.0f - 1.0f) * jitter,
                0.0f);
            KeepOnCircle();
        }

        // The time beyond the draws of this update is dropped.
        if (_drawTime >= DrawInterval * (1f - DrawTolerance))
        {
            _drawTime = 0f;
        }

        // Also without a draw: the radius may have changed, and the first target is not yet on the circle.
        KeepOnCircle();

        Vector3 forward = kinematics.Forward.LengthSquared() > float.Epsilon
            ? Vector3.Normalize(kinematics.Forward)
            : Vector3.Right;

        Vector3 circleCenter = kinematics.Position + forward * Distance;
        LastTargetPosition = circleCenter + _wanderTarget;
        return LastTargetPosition - kinematics.Position;
    }

    private void KeepOnCircle()
    {
        if (_wanderTarget.LengthSquared() <= float.Epsilon)
        {
            _wanderTarget = Vector3.UnitX;
        }

        _wanderTarget.Normalize();
        _wanderTarget *= Math.Max(1.0f, Radius);
    }

    public override SteeringBehaviorRuntime Clone()
    {
        return new WanderSteeringBehaviorRuntime(Name, Weight)
        {
            IsEnabled = IsEnabled,
            Distance = Distance,
            Radius = Radius,
            JitterPerSecond = JitterPerSecond,
        };
    }
}