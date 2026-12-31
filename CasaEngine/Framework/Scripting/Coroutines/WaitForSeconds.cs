namespace CasaEngine.Framework.Scripting.Coroutines;

/// <summary>
/// Waits until the deltas of the updates add up to <see cref="Duration"/>, within a microsecond. The remaining time is kept
/// in double precision (ADR-0392), so that a long wait at a fixed step ends on the update a sum of exact deltas would, and a
/// wait of any length ends. Once it has ended, the same instance yielded again waits its whole duration again (ADR-0586);
/// two coroutines must not wait on one instance at the same time, since they would count it down together.
/// </summary>
public sealed class WaitForSeconds : ICoroutineInstruction
{
    private const double CompletionEpsilon = 0.000001d;
    private double _remainingTime;
    private bool _hasEnded;

    public WaitForSeconds(float duration)
    {
        Duration = duration;
        _remainingTime = duration;
    }

    public float Duration { get; }

    public float RemainingTime => (float)_remainingTime;

    public bool IsCompleted(CoroutineUpdateContext context)
    {
        if (_hasEnded)
        {
            _remainingTime = Duration;
        }

        _remainingTime -= context.DeltaTime;
        _hasEnded = _remainingTime <= CompletionEpsilon;
        return _hasEnded;
    }
}