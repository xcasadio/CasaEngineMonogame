namespace CasaEngine.Framework.Scripting.Coroutines;

/// <summary>
/// Waits until the unscaled deltas of the updates add up to <see cref="Duration"/>, within a microsecond. Once it has ended,
/// the same instance yielded again waits its whole duration again (ADR-0586); two coroutines must not wait on one instance
/// at the same time, since they would count it down together.
/// </summary>
public sealed class WaitForSecondsRealtime : ICoroutineInstruction
{
    private const float CompletionEpsilon = 0.000001f;
    private float _remainingTime;
    private bool _hasEnded;

    public WaitForSecondsRealtime(float duration)
    {
        Duration = duration;
        _remainingTime = duration;
    }

    public float Duration { get; }
    public float RemainingTime => _remainingTime;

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