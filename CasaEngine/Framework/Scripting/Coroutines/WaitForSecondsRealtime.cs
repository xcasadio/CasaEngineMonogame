namespace CasaEngine.Framework.Scripting.Coroutines;

/// <summary>
/// Waits until the unscaled deltas of the updates add up to <see cref="Duration"/>, within a microsecond. The remaining time is kept
/// in double precision, as in <see cref="WaitForSeconds"/> (ADR-0392). Once it has ended,
/// the same instance yielded again waits its whole duration again (ADR-0586); two coroutines must not wait on one instance
/// at the same time, since they would count it down together.
/// </summary>
public sealed class WaitForSecondsRealtime : ICoroutineInstruction
{
    private const double CompletionEpsilon = 0.000001d;
    private double _remainingTime;
    private bool _hasEnded;

    public WaitForSecondsRealtime(float duration)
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

        _remainingTime -= context.UnscaledDeltaTime;
        _hasEnded = _remainingTime <= CompletionEpsilon;
        return _hasEnded;
    }
}