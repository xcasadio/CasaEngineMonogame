using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Xunit;

namespace CasaEngine.Tests.UI.Backend;

/// <summary>
/// The thread of <see cref="GpuDeviceHost"/> must read the message queue of the window it owns, or the messages pile up, each
/// input message holding a USER object (docs/architecture/test-resource-safety.md). The test posts its own messages, so it
/// needs no controller and fails as soon as the host stops pumping, which <see cref="GpuDeviceHostResourceTests"/> cannot
/// show while SDL's raw-input joystick driver is off.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class GpuDeviceHostWindowTests
{
    private const int MessageCount = 100;
    private const int TimeoutMilliseconds = 10_000;

    // Several idle intervals of the host: the pump that follows its last work item is over when the messages are posted.
    private const int SettleMilliseconds = 200;

    private const string SdlWindowClass = "SDL_app";
    private const uint NullMessage = 0; // WM_NULL
    private const uint KeepMessages = 0; // PM_NOREMOVE

    [GpuFact]
    public void IdleHost_ReadsTheMessagesOfItsWindow()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        IntPtr window = GpuDeviceHost.Instance.Invoke(FindSdlWindowOfThisThread);
        Assert.True(window != IntPtr.Zero, $"The GPU test thread owns no window of the class {SdlWindowClass}.");
        Thread.Sleep(SettleMilliseconds);

        // An identifier no window procedure knows: the messages have no effect.
        uint message = RegisterWindowMessage("CasaEngine.Tests.GpuDeviceHostWindowTests");
        Assert.NotEqual(0u, message);
        for (int i = 0; i < MessageCount; i++)
        {
            Assert.True(PostMessage(window, message, IntPtr.Zero, IntPtr.Zero), "The queue of the GPU test thread refused a message.");
        }

        // Windows delivers a sent message only when the receiving thread reads its queue: an answer proves that the idle host does.
        bool answered = SendMessageTimeout(window, NullMessage, IntPtr.Zero, IntPtr.Zero, 0, TimeoutMilliseconds, out _) != IntPtr.Zero;
        Assert.True(answered, $"The idle GPU test thread did not read its message queue in {TimeoutMilliseconds} ms: the messages of its window pile up.");

        // One pump of SDL may stop before the end of the queue when messages arrive while it runs; the next ones finish.
        var elapsed = Stopwatch.StartNew();
        while (GpuDeviceHost.Instance.Invoke(() => PeekMessage(out _, window, message, message, KeepMessages)))
        {
            Assert.True(elapsed.ElapsedMilliseconds < TimeoutMilliseconds, $"The GPU test thread left posted messages in its queue for {TimeoutMilliseconds} ms.");
        }
    }

    private static IntPtr FindSdlWindowOfThisThread()
    {
        IntPtr found = IntPtr.Zero;
        EnumThreadWindows(GetCurrentThreadId(), (window, _) =>
        {
            var name = new StringBuilder(64);
            GetClassName(window, name, name.Capacity);
            if (name.ToString() != SdlWindowClass)
            {
                return true;
            }

            found = window;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    private delegate bool WindowVisitor(IntPtr window, IntPtr state);

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public IntPtr Window;
        public uint Id;
        public IntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int X;
        public int Y;
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumThreadWindows(uint threadId, WindowVisitor visitor, IntPtr state);

    [DllImport("user32.dll", EntryPoint = "GetClassNameW", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);

    [DllImport("user32.dll", EntryPoint = "RegisterWindowMessageW", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);

    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
    private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);

    [DllImport("user32.dll", EntryPoint = "PeekMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PeekMessage(out Message message, IntPtr window, uint firstMessage, uint lastMessage, uint options);
}
