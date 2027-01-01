using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.ExceptionServices;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace CasaEngine.Tests.UI.Backend;

/// <summary>Minimal, non-visible <see cref="Game"/> used only to obtain a real, GPU-backed <see cref="GraphicsDevice"/>.<para/>
/// Ported from <c>MGUI.Tests/Integration/GpuDeviceHost.cs</c>. Constructing a <see cref="GraphicsDeviceManager"/> and calling
/// <see cref="Game.RunOneFrame"/> is enough to create the device without ever showing the window (MonoGame's SDL platform only
/// shows it from <c>RunLoop()</c>, which backs <see cref="Game.Run()"/>). The back buffer is <see cref="BackBufferWidth"/> x
/// <see cref="BackBufferHeight"/>.</summary>
internal sealed class HeadlessGame : Game, IObservableUpdate
{
    public const int BackBufferWidth = 256;
    public const int BackBufferHeight = 192;

    public GraphicsDeviceManager Gdm { get; }

    // IObservableUpdate: required by the UI render host, never raised: these GPU tests draw directly through a draw transaction.
    public event EventHandler<TimeSpan> PreviewUpdate;
    public event EventHandler<EventArgs> EndUpdate;

    /// <summary>Runs first in each Update, for a test that drives the game loop with <see cref="Game.Tick"/>.</summary>
    public Action UpdateStarted { get; set; }

    /// <summary>Runs after each presentation, for a test that drives the game loop with <see cref="Game.Tick"/>.</summary>
    public Action FramePresented { get; set; }

    public HeadlessGame()
    {
        Gdm = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = BackBufferWidth,
            PreferredBackBufferHeight = BackBufferHeight,
            PreferredDepthStencilFormat = DepthFormat.Depth24Stencil8,
            // The profile of the engine (CasaEngineGame): MonoGame refuses occlusion queries in Reach (ADR-0262).
            GraphicsProfile = GraphicsProfile.HiDef,
            SynchronizeWithVerticalRetrace = false,
        };
        Content.RootDirectory = "Content";
        IsFixedTimeStep = false;
    }

    protected override void Update(GameTime gameTime)
    {
        UpdateStarted?.Invoke();
        base.Update(gameTime);
    }

    protected override void EndDraw()
    {
        base.EndDraw();
        FramePresented?.Invoke();
    }
}

/// <summary>Owns the single dedicated thread that every real-GPU test of <see cref="CasaEngine.Tests"/> must use.<para/>
/// MonoGame records the thread that first touches it as its "UI thread" and <c>GraphicsDevice</c> draw calls throw on any other
/// thread, so all MonoGame work (device creation, drawing, GetData, disposal)
/// goes through <see cref="Invoke(Action)"/> on one long-lived background thread, whichever thread xunit runs a test on. The
/// same thread runs the actions MonoGame queues for its UI thread (<c>Threading.Run()</c>) and processes the events of the
/// SDL window it owns, after each work item and while idle.</summary>
internal sealed class GpuDeviceHost
{
    public static readonly GpuDeviceHost Instance = new();

    private readonly BlockingCollection<Action> _work = new();
    private readonly Thread _thread;
    private readonly Lazy<MissingDevice> _probe;

    private const int IdlePumpIntervalMilliseconds = 20;
    private const int ExitTimeoutMilliseconds = 2000;

    private HeadlessGame _game;
    private Action _pumpMonoGameQueue;
    private Func<int> _pumpSdlEvents;

    private GpuDeviceHost()
    {
        // SDL's raw-input joystick driver makes Windows queue one input handle per report of every HID game device to the
        // thread that owns the SDL window. A test never reads a physical device, and a work item that keeps this thread busy
        // delays PumpSdlEvents: with the driver on, the USER objects of the process still grow during a long work item
        // (docs/audits/testhost-user-object-exhaustion.md). SDL reads the hint from the environment when it starts.
        Environment.SetEnvironmentVariable("SDL_JOYSTICK_RAWINPUT", "0");

        _thread = new Thread(RunLoop) { IsBackground = true, Name = "CasaEngine-GPU-Test-Thread" };
        _thread.Start();
        _probe = new Lazy<MissingDevice>(Probe, LazyThreadSafetyMode.ExecutionAndPublication);
        AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
    }

    /// <summary>Closes the work queue so that the GPU thread disposes the game, its device and its window, and waits for it,
    /// but never longer than <see cref="ExitTimeoutMilliseconds"/>: the exit of the test process must not hang on it.</summary>
    private void OnProcessExit(object sender, EventArgs e)
    {
        _work.CompleteAdding();
        _thread.Join(ExitTimeoutMilliseconds);
    }

    /// <summary>True if a real <see cref="GraphicsDevice"/> could be created in this process. Probed once, lazily: the first
    /// read creates the game, its SDL window and the device. Test discovery must never read it, or every test process would own
    /// a window, even one that runs no graphics test.</summary>
    public bool IsAvailable => _probe.Value == null;

    /// <summary>Null when <see cref="IsAvailable"/>; otherwise why the device could not be created. Reading it probes the device
    /// like <see cref="IsAvailable"/>, with the same rule: never during test discovery.</summary>
    public MissingDevice MissingDevice => _probe.Value;

    /// <summary>The real device backing every GPU test in this process. Only valid inside an <see cref="Invoke(Action)"/> callback.</summary>
    public GraphicsDevice GraphicsDevice => _game.GraphicsDevice;

    /// <summary>The game backing <see cref="GraphicsDevice"/>. Only valid inside an <see cref="Invoke(Action)"/> callback.</summary>
    public HeadlessGame Game => _game;

    // MonoGame 3.8.5.1 exposes no public getter for vertex bindings.
    public static VertexBuffer BoundVertexBuffer(GraphicsDevice device)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        var bindings = typeof(GraphicsDevice).GetField("_vertexBuffers", flags)!.GetValue(device)!;
        if ((int)bindings.GetType().GetProperty("Count", flags)!.GetValue(bindings)! == 0)
        {
            return null;
        }

        var get = bindings.GetType().GetMethod("Get", flags, new[] { typeof(int) })!;
        return ((VertexBufferBinding)get.Invoke(bindings, new object[] { 0 })!).VertexBuffer;
    }

    private MissingDevice Probe()
    {
        try
        {
            InvokeOnGpuThread(() =>
            {
                _game = new HeadlessGame();
                _game.RunOneFrame();
                if (_game.GraphicsDevice == null)
                {
                    throw new InvalidOperationException($"{nameof(HeadlessGame)}.{nameof(HeadlessGame.GraphicsDevice)} was still null after {nameof(Game.RunOneFrame)}().");
                }
            });
            return null;
        }
        catch (Exception ex)
        {
            return MissingDevice.After(ex);
        }
    }

    /// <summary>Runs <paramref name="action"/> on the dedicated GPU thread and blocks the caller until it completes,
    /// re-throwing any exception on the calling thread. The first call creates the device; it throws when none can be created.</summary>
    public void Invoke(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (!IsAvailable)
        {
            throw new InvalidOperationException(MissingDevice.SkipReason);
        }

        InvokeOnGpuThread(action);
    }

    private void InvokeOnGpuThread(Action action)
    {

        ExceptionDispatchInfo capturedError = null;
        using ManualResetEventSlim done = new(false);

        _work.Add(() =>
        {
            try
            {
                // The device is shared: what a test leaves on it reaches the next one. A SpriteBatch or the interface of the engine
                // leaves the scissor test on, and MonoGame then limits Clear to the viewport.
                if (_game?.GraphicsDevice is { } device)
                {
                    device.RasterizerState = RasterizerState.CullCounterClockwise;
                }

                action();
            }
            catch (Exception ex)
            {
                capturedError = ExceptionDispatchInfo.Capture(ex);
            }
            finally
            {
                done.Set();
            }
        });

        done.Wait();
        capturedError?.Throw();
    }

    /// <summary>Runs <paramref name="func"/> on the dedicated GPU thread and returns its result on the caller.</summary>
    public T Invoke<T>(Func<T> func)
    {
        ArgumentNullException.ThrowIfNull(func);
        T result = default;
        Invoke(() => { result = func(); });
        return result;
    }

    private void RunLoop()
    {
        while (!_work.IsCompleted)
        {
            if (_work.TryTake(out Action action, IdlePumpIntervalMilliseconds))
            {
                action();
            }

            PumpMonoGameQueue();
        }

        // The queue was closed by OnProcessExit: the game is disposed on the thread that created it.
        _game?.Dispose();
        _game = null;
    }

    /// <summary>Runs the actions MonoGame queued for its UI thread. The finalizer of a GPU resource that a test did not dispose
    /// (a <see cref="RenderTarget2D"/> for instance) blocks until this thread runs its deletion; without this pump a test that
    /// calls <c>GC.WaitForPendingFinalizers()</c> deadlocks the whole run.</summary>
    private void PumpMonoGameQueue()
    {
        if (_game == null)
        {
            return;
        }

        _pumpMonoGameQueue ??= ResolveMonoGameQueuePump();
        _pumpMonoGameQueue();
        PumpSdlEvents();
    }

    /// <summary>Processes the Windows messages of the SDL window this thread owns. <c>RunOneFrame()</c> never enters
    /// MonoGame's run loop, so nothing else does it, and unprocessed input messages each hold a USER object of the test
    /// process, whose quota of 10 000 takes the Windows shell down when it is reached
    /// (docs/audits/testhost-user-object-exhaustion.md).</summary>
    private void PumpSdlEvents()
    {
        _pumpSdlEvents ??= ResolveSdlEventPump();
        _pumpSdlEvents();
    }

    // MonoGame 3.8.5.1 keeps SDL_PumpEvents in a static delegate field of its internal Sdl type; its delegate returns an int.
    private static Func<int> ResolveSdlEventPump()
    {
        var pump = typeof(Game).Assembly
            .GetType("Sdl", throwOnError: true)
            .GetField("PumpEvents", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            ?.GetValue(null) as Delegate
            ?? throw new InvalidOperationException("MonoGame's Sdl.PumpEvents was not found: the GPU test thread cannot process the events of its window.");
        return (Func<int>)Delegate.CreateDelegate(typeof(Func<int>), pump, pump.GetType().GetMethod("Invoke")!);
    }

    private static Action ResolveMonoGameQueuePump()
    {
        var method = typeof(Game).Assembly
            .GetType("Microsoft.Xna.Framework.Threading", throwOnError: true)
            .GetMethod("Run", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, Type.EmptyTypes)
            ?? throw new InvalidOperationException("MonoGame's Threading.Run() was not found: the GPU test thread cannot run the actions queued for it.");
        return method.CreateDelegate<Action>();
    }
}

/// <summary>Like <see cref="FactAttribute"/>, but skips (rather than fails) when no real <see cref="GraphicsDevice"/> can be
/// created in this process, e.g. a headless CI agent with no GPU or display. The device is probed when the test runs, not when
/// the attribute is built: xunit builds every attribute during discovery, in every test process.</summary>
[XunitTestCaseDiscoverer("CasaEngine.Tests.UI.Backend.GpuFactDiscoverer", "CasaEngine.Tests")]
public sealed class GpuFactAttribute : FactAttribute
{
}

/// <summary>Builds the test case of a <see cref="GpuFactAttribute"/>.</summary>
public sealed class GpuFactDiscoverer : FactDiscoverer
{
    public GpuFactDiscoverer(IMessageSink diagnosticMessageSink)
        : base(diagnosticMessageSink)
    {
    }

    protected override IXunitTestCase CreateTestCase(ITestFrameworkDiscoveryOptions discoveryOptions, ITestMethod testMethod, IAttributeInfo factAttribute)
    {
        return new GpuTestCase(DiagnosticMessageSink, discoveryOptions.MethodDisplayOrDefault(), discoveryOptions.MethodDisplayOptionsOrDefault(), testMethod);
    }
}

/// <summary>Builds the test cases of a <see cref="CasaEngine.Tests.Video.GpuTheoryAttribute"/>.</summary>
public sealed class GpuTheoryDiscoverer : TheoryDiscoverer
{
    public GpuTheoryDiscoverer(IMessageSink diagnosticMessageSink)
        : base(diagnosticMessageSink)
    {
    }

    protected override IEnumerable<IXunitTestCase> CreateTestCasesForDataRow(ITestFrameworkDiscoveryOptions discoveryOptions, ITestMethod testMethod, IAttributeInfo theoryAttribute, object[] dataRow)
    {
        yield return new GpuTestCase(DiagnosticMessageSink, discoveryOptions.MethodDisplayOrDefault(), discoveryOptions.MethodDisplayOptionsOrDefault(), testMethod, dataRow);
    }

    protected override IEnumerable<IXunitTestCase> CreateTestCasesForTheory(ITestFrameworkDiscoveryOptions discoveryOptions, ITestMethod testMethod, IAttributeInfo theoryAttribute)
    {
        yield return new GpuTheoryTestCase(DiagnosticMessageSink, discoveryOptions.MethodDisplayOrDefault(), discoveryOptions.MethodDisplayOptionsOrDefault(), testMethod);
    }
}

/// <summary>The categories every graphics test carries, so that <c>dotnet test --filter "Category!=Graphics"</c> leaves them
/// out and <c>--filter "Category=Graphics"</c> runs them alone. Both name the same tests today: the only native window of the
/// tests is the one of <see cref="GpuDeviceHost"/>.</summary>
internal static class GpuTestTraits
{
    public const string Category = "Category";
    public const string Graphics = "Graphics";
    public const string NativeWindow = "NativeWindow";

    public static void AddTo(Dictionary<string, List<string>> traits)
    {
        if (!traits.TryGetValue(Category, out List<string> values))
        {
            values = new List<string>();
            traits[Category] = values;
        }

        values.Add(Graphics);
        values.Add(NativeWindow);
    }
}

/// <summary>Reports a graphics test case as one skipped test whose displayed name carries the cause. The name is composed when
/// the test runs: the discovered name, the full name used by the filters and the identifier of the test case do not change.</summary>
internal static class GpuTestSkip
{
    public static Task<RunSummary> ReportAsync(XunitTestCase testCase, MissingDevice missing, object[] constructorArguments, IMessageBus messageBus, ExceptionAggregator aggregator, CancellationTokenSource cancellationTokenSource)
    {
        return new XunitTestCaseRunner(testCase, missing.NameSkippedTest(testCase.DisplayName), missing.SkipReason, constructorArguments, testCase.TestMethodArguments, messageBus, aggregator, cancellationTokenSource).RunAsync();
    }
}

/// <summary>A test case that creates the device when it runs and reports itself skipped when there is none.</summary>
public sealed class GpuTestCase : XunitTestCase
{
    [Obsolete("Called by the de-serializer; should only be called by deriving classes for de-serialization purposes")]
    public GpuTestCase()
    {
    }

    public GpuTestCase(IMessageSink diagnosticMessageSink, TestMethodDisplay defaultMethodDisplay, TestMethodDisplayOptions defaultMethodDisplayOptions, ITestMethod testMethod, object[] testMethodArguments = null)
        : base(diagnosticMessageSink, defaultMethodDisplay, defaultMethodDisplayOptions, testMethod, testMethodArguments)
    {
    }

    protected override void Initialize()
    {
        base.Initialize();
        GpuTestTraits.AddTo(Traits);
    }

    public override Task<RunSummary> RunAsync(IMessageSink diagnosticMessageSink, IMessageBus messageBus, object[] constructorArguments, ExceptionAggregator aggregator, CancellationTokenSource cancellationTokenSource)
    {
        if (string.IsNullOrEmpty(SkipReason) && GpuDeviceHost.Instance.MissingDevice is { } missing)
        {
            return GpuTestSkip.ReportAsync(this, missing, constructorArguments, messageBus, aggregator, cancellationTokenSource);
        }

        return base.RunAsync(diagnosticMessageSink, messageBus, constructorArguments, aggregator, cancellationTokenSource);
    }
}

/// <summary>Like <see cref="GpuTestCase"/>, for a theory whose data rows are enumerated when it runs.</summary>
public sealed class GpuTheoryTestCase : XunitTheoryTestCase
{
    [Obsolete("Called by the de-serializer; should only be called by deriving classes for de-serialization purposes")]
    public GpuTheoryTestCase()
    {
    }

    public GpuTheoryTestCase(IMessageSink diagnosticMessageSink, TestMethodDisplay defaultMethodDisplay, TestMethodDisplayOptions defaultMethodDisplayOptions, ITestMethod testMethod)
        : base(diagnosticMessageSink, defaultMethodDisplay, defaultMethodDisplayOptions, testMethod)
    {
    }

    protected override void Initialize()
    {
        base.Initialize();
        GpuTestTraits.AddTo(Traits);
    }

    public override Task<RunSummary> RunAsync(IMessageSink diagnosticMessageSink, IMessageBus messageBus, object[] constructorArguments, ExceptionAggregator aggregator, CancellationTokenSource cancellationTokenSource)
    {
        if (GpuDeviceHost.Instance.MissingDevice is { } missing)
        {
            // The theory runner enumerates the data rows before it looks at a skip reason: report the whole theory as one skipped test.
            return GpuTestSkip.ReportAsync(this, missing, constructorArguments, messageBus, aggregator, cancellationTokenSource);
        }

        return base.RunAsync(diagnosticMessageSink, messageBus, constructorArguments, aggregator, cancellationTokenSource);
    }
}

/// <summary>All real-GPU tests share one device and one thread, so they must not run concurrently with each other.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class GpuDeviceCollection
{
    public const string Name = "CasaEngine real-GPU rendering";
}
