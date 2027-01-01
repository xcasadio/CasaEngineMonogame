using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CasaEngine.EditorServices.Scripting;

/// <summary>
/// Waits for a child process that must not outlive what started it: a cancellation stops it with its own children, and
/// Windows stops it when this process ends, however it ends (a job that closes with its last handle).
/// </summary>
internal static class ChildProcess
{
    private const int KillOnJobClose = 0x2000;
    private const int ExtendedLimitInformationClass = 9;

    private static readonly Lazy<IntPtr> Job = new(CreateKillOnCloseJob);

    /// <param name="process">A process that has just been started.</param>
    /// <returns>False when it still runs after <paramref name="timeoutMilliseconds"/>.</returns>
    /// <exception cref="OperationCanceledException">The wait was cancelled; the process and its children are stopped.</exception>
    public static bool WaitForExit(Process process, int timeoutMilliseconds, CancellationToken cancellation)
    {
        Adopt(process);
        using var registration = cancellation.Register(() => Kill(process));
        var exited = process.WaitForExit(timeoutMilliseconds);
        if (cancellation.IsCancellationRequested)
        {
            process.WaitForExit();
            cancellation.ThrowIfCancellationRequested();
        }

        return exited;
    }

    public static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or AggregateException)
        {
            // It has ended by itself.
        }
    }

    // Best effort: when Windows refuses, the cancellation above still stops the process.
    private static void Adopt(Process process)
    {
        try
        {
            if (Job.Value != IntPtr.Zero)
            {
                AssignProcessToJobObject(Job.Value, process.Handle);
            }
        }
        catch (InvalidOperationException)
        {
        }
    }

    private static IntPtr CreateKillOnCloseJob()
    {
        var job = CreateJobObject(IntPtr.Zero, null);
        var limits = new ExtendedLimitInformation { BasicLimitInformation = { LimitFlags = KillOnJobClose } };
        return job != IntPtr.Zero
            && SetInformationJobObject(job, ExtendedLimitInformationClass, ref limits, Marshal.SizeOf<ExtendedLimitInformation>())
            ? job
            : IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BasicLimitInformation
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public int LimitFlags;
        public UIntPtr MinimumWorkingSetSize;
        public UIntPtr MaximumWorkingSetSize;
        public int ActiveProcessLimit;
        public UIntPtr Affinity;
        public int PriorityClass;
        public int SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ExtendedLimitInformation
    {
        public BasicLimitInformation BasicLimitInformation;
        public IoCounters IoInfo;
        public UIntPtr ProcessMemoryLimit;
        public UIntPtr JobMemoryLimit;
        public UIntPtr PeakProcessMemoryUsed;
        public UIntPtr PeakJobMemoryUsed;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateJobObject(IntPtr attributes, string? name);

    [DllImport("kernel32.dll")]
    private static extern bool SetInformationJobObject(IntPtr job, int informationClass, ref ExtendedLimitInformation information, int length);

    [DllImport("kernel32.dll")]
    private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
}
