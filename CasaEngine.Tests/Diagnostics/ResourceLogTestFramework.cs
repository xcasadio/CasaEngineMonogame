using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using Xunit.Abstractions;
using Xunit.Sdk;

[assembly: Xunit.TestFramework("CasaEngine.Tests.Diagnostics.ResourceLogTestFramework", "CasaEngine.Tests")]

namespace CasaEngine.Tests.Diagnostics;

/// <summary>The test framework of this assembly: it deletes the temporary folder of the run (<see cref="TestTempRoot"/>)
/// when the assembly has run, before the runner can end the process.<para/>
/// For diagnostic, when the environment variable <see cref="LogPathVariable"/> holds a file path, writes one CSV
/// line per executed test with the USER and GDI objects of the test process before and after the test. Without the
/// variable nothing is sampled and no file is written.<para/>
/// The counters belong to the whole process, so a per-test difference only means something when the tests do not run in
/// parallel (<c>-- xUnit.ParallelizeTestCollections=false xUnit.MaxParallelThreads=1</c>).</summary>
public sealed class ResourceLogTestFramework : XunitTestFramework
{
    public const string LogPathVariable = "CASAENGINE_TEST_RESOURCE_LOG";

    public ResourceLogTestFramework(IMessageSink messageSink)
        : base(messageSink)
    {
    }

    protected override ITestFrameworkExecutor CreateExecutor(AssemblyName assemblyName)
    {
        string logPath = Environment.GetEnvironmentVariable(LogPathVariable);
        if (string.IsNullOrWhiteSpace(logPath) || !OperatingSystem.IsWindows())
        {
            logPath = null;
        }

        return new CasaExecutor(assemblyName, SourceInformationProvider, DiagnosticMessageSink, logPath);
    }

    private sealed class CasaExecutor : XunitTestFrameworkExecutor
    {
        private readonly string _logPath;

        public CasaExecutor(AssemblyName assemblyName, ISourceInformationProvider sourceInformationProvider, IMessageSink diagnosticMessageSink, string logPath)
            : base(assemblyName, sourceInformationProvider, diagnosticMessageSink)
        {
            _logPath = logPath;
        }

        protected override void RunTestCases(IEnumerable<IXunitTestCase> testCases, IMessageSink executionMessageSink, ITestFrameworkExecutionOptions executionOptions)
        {
            if (TestTempRoot.PurgeWarning != null)
            {
                // Shown by the runner because xunit.runner.json turns the diagnostic messages on.
                DiagnosticMessageSink.OnMessage(new DiagnosticMessage(TestTempRoot.PurgeWarning));
            }

            IMessageSink sink = _logPath == null ? executionMessageSink : new ResourceLogSink(executionMessageSink, _logPath);
            base.RunTestCases(testCases, new TempCleanupSink(sink), executionOptions);
        }
    }

    private sealed class TempCleanupSink : Xunit.LongLivedMarshalByRefObject, IMessageSink
    {
        private readonly IMessageSink _inner;

        public TempCleanupSink(IMessageSink inner)
        {
            _inner = inner;
        }

        public bool OnMessage(IMessageSinkMessage message)
        {
            if (message is ITestAssemblyFinished)
            {
                // A test that leaves a video player or a reader open still holds its file: the finalizers close those
                // handles, otherwise the file cannot be deleted. An assembly loaded from the folder stays locked.
                GC.Collect();
                GC.WaitForPendingFinalizers();
                TestTempRoot.Delete();
            }

            return _inner.OnMessage(message);
        }
    }

    private sealed class ResourceLogSink : Xunit.LongLivedMarshalByRefObject, IMessageSink
    {
        private const uint GdiObjects = 0;
        private const uint UserObjects = 1;
        private const uint GdiObjectsPeak = 2;
        private const uint UserObjectsPeak = 4;

        private readonly IMessageSink _inner;
        private readonly object _gate = new();
        private readonly Dictionary<ITest, (uint User, uint Gdi)> _started = new();
        private readonly StreamWriter _writer;
        private readonly IntPtr _process;
        private readonly int _processId;

        public ResourceLogSink(IMessageSink inner, string logPath)
        {
            _inner = inner;
            // The pseudo-handle of kernel32 never closes; Process.Handle closes when its Process object is collected.
            _process = GetCurrentProcess();
            _processId = Environment.ProcessId;
            _writer = new StreamWriter(logPath, append: false) { AutoFlush = true };
            _writer.WriteLine("timestamp,pid,test,user_before,user_after,user_delta,gdi_before,gdi_after,gdi_delta,user_peak,gdi_peak");
        }

        public bool OnMessage(IMessageSinkMessage message)
        {
            switch (message)
            {
                case ITestStarting starting:
                    lock (_gate)
                    {
                        _started[starting.Test] = (GetGuiResources(_process, UserObjects), GetGuiResources(_process, GdiObjects));
                    }

                    break;
                case ITestFinished finished:
                    WriteLine(finished.Test);
                    break;
                case ITestAssemblyFinished:
                    lock (_gate)
                    {
                        _writer.Dispose();
                    }

                    break;
            }

            return _inner.OnMessage(message);
        }

        private void WriteLine(ITest test)
        {
            lock (_gate)
            {
                if (!_started.Remove(test, out (uint User, uint Gdi) before))
                {
                    return;
                }

                uint user = GetGuiResources(_process, UserObjects);
                uint gdi = GetGuiResources(_process, GdiObjects);
                string name = test.DisplayName.Replace("\"", "\"\"");
                _writer.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{DateTimeOffset.Now:o},{_processId},\"{name}\",{before.User},{user},{(long)user - before.User},{before.Gdi},{gdi},{(long)gdi - before.Gdi},{GetGuiResources(_process, UserObjectsPeak)},{GetGuiResources(_process, GdiObjectsPeak)}"));
            }
        }

        [DllImport("user32.dll")]
        private static extern uint GetGuiResources(IntPtr process, uint flags);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();
    }
}
