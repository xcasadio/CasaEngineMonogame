namespace CasaEngine.Processes;

/// <summary>Windows did not finish creating a process, now or for an earlier start: nothing was started.</summary>
public sealed class ProcessStartTimeoutException : TimeoutException
{
    public ProcessStartTimeoutException(string message)
        : base(message)
    {
    }
}
