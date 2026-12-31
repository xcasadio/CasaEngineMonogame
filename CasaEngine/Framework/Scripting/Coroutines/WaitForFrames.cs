namespace CasaEngine.Framework.Scripting.Coroutines;

/// <summary>
/// Waits for <see cref="FrameCount"/> updates. Once it has ended, the same instance yielded again waits as many updates again
/// (ADR-0586); two coroutines must not wait on one instance at the same time, since they would count it down together.
/// </summary>
public sealed class WaitForFrames : ICoroutineInstruction
{
    private int _remainingFrames;
    private bool _hasEnded;

    public WaitForFrames(int frameCount)
    {
        FrameCount = frameCount;
        _remainingFrames = frameCount;
    }

    public int FrameCount { get; }
    public int RemainingFrames => _remainingFrames;

    public bool IsCompleted(CoroutineUpdateContext context)
    {
        if (_hasEnded)
        {
            _remainingFrames = FrameCount;
        }

        _remainingFrames--;
        _hasEnded = _remainingFrames <= 0;
        return _hasEnded;
    }
}