using System.Runtime.InteropServices;

namespace CasaEngine.Tests.UI.Backend;

/// <summary>Why this process has no graphics device, as shown by the graphics tests it skips. Only built once the creation of
/// the device has failed, so never during test discovery (see <see cref="GpuDeviceHost.MissingDevice"/>).</summary>
internal sealed class MissingDevice
{
    /// <summary>The most USER objects a process may own (<c>USERProcessHandleQuota</c>, Windows default).</summary>
    internal const uint ProcessObjectLimit = 10_000;

    /// <summary>The most USER objects all the processes of a session were seen to own on Windows 11. Windows does not
    /// document the figure.</summary>
    internal const uint SessionObjectLimit = 52_428;

    private const uint UserObjects = 1; // GR_USEROBJECTS
    private static readonly IntPtr WholeSession = new(-2); // GR_GLOBAL

    private readonly string _cause;

    internal MissingDevice(Exception error, uint processObjects, uint sessionObjects)
    {
        bool outOfWindowObjects = IsNearlyFull(processObjects, ProcessObjectLimit) || IsNearlyFull(sessionObjects, SessionObjectLimit);
        _cause = outOfWindowObjects
            ? "GPU TEST NOT RUN: Windows is out of window objects"
            : "GPU TEST NOT RUN: no graphics device (no GPU or no display?)";

        SkipReason = $"{_cause}. USER objects: {processObjects} of {ProcessObjectLimit} in this process, {sessionObjects} of about {SessionObjectLimit} in the session.{Environment.NewLine}{error}";
    }

    /// <summary>The cause, the USER objects in use and the error.</summary>
    public string SkipReason { get; }

    /// <summary>To call as soon as the device could not be created: it counts the USER objects in use now.</summary>
    public static MissingDevice After(Exception error)
    {
        return OperatingSystem.IsWindows()
            ? new MissingDevice(error, GetGuiResources(GetCurrentProcess(), UserObjects), GetGuiResources(WholeSession, UserObjects))
            : new MissingDevice(error, 0, 0);
    }

    /// <summary>The display name of a skipped test, with the cause: by default <c>dotnet test</c> prints the name of a skipped
    /// test and not its reason.</summary>
    public string NameSkippedTest(string displayName) => $"{displayName} - {_cause}";

    private static bool IsNearlyFull(uint count, uint limit) => count >= limit * 9 / 10;

    [DllImport("user32.dll")]
    private static extern uint GetGuiResources(IntPtr process, uint flags);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();
}
