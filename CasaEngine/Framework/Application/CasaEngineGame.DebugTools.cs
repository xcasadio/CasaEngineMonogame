using CasaEngine.Framework.DebugTools;
using Microsoft.Xna.Framework.Graphics;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using System.Diagnostics;

namespace CasaEngine.Framework.Application;

public partial class CasaEngineGame
{
    private DebugToolRegistry _debugTools;

    /// <summary>The debug tools of this game. Those a game adds during a session leave with it.</summary>
    public DebugToolRegistry DebugTools => _debugTools ??= CreateDebugTools();

    /// <summary>Shapes and texts drawn in the world from the code of the game; does nothing while the tools are off.</summary>
    public DebugDraw DebugDraw => _debugDraw ??= new DebugDraw(this);

    private DebugDraw _debugDraw;

    /// <summary>
    /// The remote access of a game run alone (ADR-0504), pumped at the start of each update, paused or not, so that a
    /// command still runs while nothing is simulated. Null while the access is off.
    /// </summary>
    internal Action PumpRemoteAccess { get; set; }

    /// <summary>
    /// The second hook of the remote access: called twice per draw while the back buffer holds the frame, before (false) and
    /// after (true) what the tools draw. Null while the access is off.
    /// </summary>
    internal Action<bool> RemoteFrameDrawn { get; set; }

    /// <summary>What the debug tools take from the game this frame; the input component and the view interfaces read it.</summary>
    internal DebugInputCapture DebugInputCapture { get; set; }

#if CASAENGINE_DEBUG_TOOLS
    /// <summary>Made with the registry, which holds its tools.</summary>
    internal global::CasaEngine.Framework.DebugTools.Internal.FreeCamera FreeCamera { get; set; }

    /// <summary>Made with the registry, which holds its tools.</summary>
    internal global::CasaEngine.Framework.DebugTools.Internal.ErrorPause ErrorPause { get; set; }

    /// <summary>Made with the registry, which holds its tools.</summary>
    internal global::CasaEngine.Framework.DebugTools.Internal.RenderDebugTools RenderDebug { get; set; }

    internal global::CasaEngine.Framework.DebugTools.Internal.EngineDrawTools EngineDraw { get; set; }

    internal global::CasaEngine.Framework.DebugTools.Internal.DebugDrawStore DebugDrawStore { get; set; }

    internal global::CasaEngine.Framework.DebugTools.Internal.EntityOverlay EntityOverlay { get; set; }

    /// <summary>Made with the registry, which holds its tools.</summary>
    internal global::CasaEngine.Framework.DebugTools.Internal.UIInspector UIInspector { get; set; }

    /// <summary>Made with the registry, which holds its tools.</summary>
    internal global::CasaEngine.Framework.DebugTools.Internal.MeasurementTools Measurement { get; set; }

    private global::CasaEngine.Framework.DebugTools.Internal.DebugToolsMenu _debugMenu;
    private global::CasaEngine.Framework.DebugTools.Internal.FrameRecorder _frameRecorder;

    /// <summary>
    /// Records the steps of the frames of this game while set (ADR-0506). A frame goes from its first update to the end of
    /// the next draw.
    /// </summary>
    internal global::CasaEngine.Framework.DebugTools.Internal.FrameRecorder FrameRecorder
    {
        get => _frameRecorder;
        set
        {
            if (!ReferenceEquals(_frameRecorder, value))
            {
                _frameRecorder?.Abandon();
                _frameRecorder = value;
            }
        }
    }

    /// <summary>What the in-game menu lives in; a test gives one without a window.</summary>
    internal Func<global::CasaEngine.Framework.DebugTools.Internal.IDebugMenuHost> CreateDebugMenuHost { get; set; }

    // What the menu took at its last reading of the devices: it holds until the next one.
    private DebugInputCapture _menuCapture;
#endif

    /// <summary>Where the interface of the window is shown, empty without one.</summary>
    internal Rectangle WindowUIArea => _windowUISurface?.ViewportRect ?? Rectangle.Empty;

    /// <summary>Once per update, before anything reads the devices.</summary>
    internal void UpdateDebugInputCapture()
    {
        var capture = DebugInputCapture.None;
#if CASAENGINE_DEBUG_TOOLS
        capture = _menuCapture;
        if (FreeCamera is { IsCapturing: true })
        {
            capture |= DebugInputCapture.Keyboard | DebugInputCapture.Mouse;
        }
#endif
        DebugInputCapture = capture;
    }

    /// <summary>
    /// What the tools do with the devices, before the game receives them. <paramref name="keyboard"/> and
    /// <paramref name="mouse"/> are what the input router gives the game: a game run alone reads the window itself instead, so
    /// that the tools still answer while a modal screen of the game takes the devices from the game.
    /// </summary>
    internal void UpdateDebugTools(KeyboardState keyboard, MouseState mouse)
    {
#if CASAENGINE_DEBUG_TOOLS
        // Under a host, its router says which panel types and points.
        if ((_debugTools?.IsEnabled == true || _debugMenu != null || FreeCamera is { IsOn: true })
            && GameManager.Host == null && RuntimeContext.WindowInputSource is { } window)
        {
            var snapshot = window.GetSnapshot();
            keyboard = snapshot.KeyboardState;
            mouse = snapshot.MouseState;
        }

        ReadDebugMenuInput(keyboard, mouse);
        if (UIInspector != null)
        {
            // Under a host the devices are those of a view; its context knows where the mouse is in the window.
            UIInspector.Pointer = GameManager.Host != null && !InputComponent.CurrentViewInputContext.ViewId.IsEmpty
                ? InputComponent.CurrentViewInputContext.ScreenPosition
                : mouse.Position;
        }

        // Before the draw: the views of a world loaded in this update take the state with them.
        RenderDebug?.Update();
        EngineDraw?.Update();

        if (FreeCamera is { IsOn: true })
        {
            // The camera does not receive what the menu takes.
            bool hasInput = (_menuCapture & DebugInputCapture.Mouse) == 0 && IsGivenToTheGame();
            var cameraKeyboard = (_menuCapture & DebugInputCapture.Keyboard) == 0 ? WithoutHeldDebugKeys(keyboard) : default;
            FreeCamera.Update(cameraKeyboard, mouse, hasInput, SimulationClock.RealElapsedSeconds);
        }
#endif
    }

    [Conditional("CASAENGINE_DEBUG_TOOLS")]
    private void RunRemoteCommands() => PumpRemoteAccess?.Invoke();

    [Conditional("CASAENGINE_DEBUG_TOOLS")]
    private void ShowFrameToRemote(bool withTools) => RemoteFrameDrawn?.Invoke(withTools);

    [Conditional("CASAENGINE_DEBUG_TOOLS")]
    private void BeginRecordedUpdate()
    {
#if CASAENGINE_DEBUG_TOOLS
        if (_frameRecorder == null)
        {
            return;
        }

        // A step left open: an exception left the loop in the middle of that frame.
        if (_frameRecorder.HasOpenStep)
        {
            _frameRecorder.EndFrame();
        }

        if (_frameRecorder.IsInFrame)
        {
            FrameProfiler.Attach(_frameRecorder);
        }
        else
        {
            _frameRecorder.BeginFrame();
        }
#endif
    }

    // Between the update and the draw, what runs on this thread is not part of the game: the editor updates its previews there.
    [Conditional("CASAENGINE_DEBUG_TOOLS")]
    private void EndRecordedUpdate()
    {
#if CASAENGINE_DEBUG_TOOLS
        if (_frameRecorder != null)
        {
            FrameProfiler.Detach(_frameRecorder);
        }
#endif
    }

    [Conditional("CASAENGINE_DEBUG_TOOLS")]
    private void BeginRecordedDraw()
    {
#if CASAENGINE_DEBUG_TOOLS
        if (_frameRecorder is { IsInFrame: true })
        {
            FrameProfiler.Attach(_frameRecorder);
        }
#endif
    }

    // Not at the presentation: a hosted game, as under the editor, is drawn and never presents.
    [Conditional("CASAENGINE_DEBUG_TOOLS")]
    private void EndRecordedFrame()
    {
#if CASAENGINE_DEBUG_TOOLS
        if (_frameRecorder?.EndFrame() == true && Measurement is { } measurement
            && ReferenceEquals(measurement.Recorder, _frameRecorder))
        {
            measurement.AfterFrame();
        }
#endif
    }

    // The draws of the game and those of the tools are told apart by the difference of the totals of the device.
    [Conditional("CASAENGINE_DEBUG_TOOLS")]
    private void BeginMeasuredGameDraw()
    {
#if CASAENGINE_DEBUG_TOOLS
        if (Measurement is { IsOn: true } measurement)
        {
            measurement.BeginGameDraw(global::CasaEngine.Framework.DebugTools.Internal.DrawTotals.Of(GraphicsDevice.Metrics));
        }
#endif
    }

    [Conditional("CASAENGINE_DEBUG_TOOLS")]
    private void EndMeasuredGameDraw()
    {
#if CASAENGINE_DEBUG_TOOLS
        if (Measurement is { IsOn: true } measurement)
        {
            measurement.EndGameDraw(global::CasaEngine.Framework.DebugTools.Internal.DrawTotals.Of(GraphicsDevice.Metrics));
        }
#endif
    }

    [Conditional("CASAENGINE_DEBUG_TOOLS")]
    private void EndMeasuredToolDraw()
    {
#if CASAENGINE_DEBUG_TOOLS
        if (Measurement is { IsOn: true } measurement)
        {
            measurement.EndToolDraw(global::CasaEngine.Framework.DebugTools.Internal.DrawTotals.Of(GraphicsDevice.Metrics));
        }
#endif
    }

#if CASAENGINE_DEBUG_TOOLS
    private bool IsInterfaceHidden => RenderDebug is { HidesInterface: true };
#else
    private bool IsInterfaceHidden => false;
#endif

    internal void ResetEngineDraw()
    {
#if CASAENGINE_DEBUG_TOOLS
        EngineDraw?.Reset();
#endif
    }

    /// <summary>Once the session of the tools is over, for the switches it may have given back.</summary>
    internal void ForgetDebugDrawings()
    {
#if CASAENGINE_DEBUG_TOOLS
        DebugDrawStore?.Clear();
#endif
    }

    private bool HasDebugTexts()
#if CASAENGINE_DEBUG_TOOLS
        => DebugDrawStore is { Count: > 0 } || EntityOverlay is { HasSomething: true };
#else
        => false;
#endif

    private void DrawDebugTextsOf(global::CasaEngine.Framework.Rendering.RenderView view, global::CasaEngine.Framework.Rendering.RenderFrame frame)
    {
#if CASAENGINE_DEBUG_TOOLS
        DebugDrawStore?.DrawTexts(view, in frame, _renderPipeline?.DebugOverlay);
        EntityOverlay?.Draw(view, in frame, _renderPipeline?.DebugOverlay);
#endif
    }

    private void DrawEngineDebugFor(global::CasaEngine.Framework.Rendering.RenderView view)
    {
#if CASAENGINE_DEBUG_TOOLS
        EngineDraw?.RenderForView(view);
        DebugDrawStore?.RenderForView(view);
#endif
    }

    internal void ResetFreeCamera()
    {
#if CASAENGINE_DEBUG_TOOLS
        FreeCamera?.Reset();
#endif
    }

#if CASAENGINE_DEBUG_TOOLS
    // Under a host, typing in one of its panels is not for the game.
    private bool IsGivenToTheGame()
    {
        var context = InputComponent.CurrentViewInputContext;
        if (context.ViewId.IsEmpty)
        {
            return !context.IsFallback || GameManager.Host == null;
        }

        var views = GameManager.GameViews;
        for (int index = 0; index < views.Count; index++)
        {
            if (views[index].Id.Equals(context.ViewId))
            {
                return true;
            }
        }

        return false;
    }
#endif

    /// <summary>
    /// True while the in-game menu of the debug tools is shown. It then holds the keyboard: a game that reads the devices itself,
    /// outside <c>InputComponent</c>, leaves the keys alone.
    /// </summary>
    public bool IsDebugMenuOpen
#if CASAENGINE_DEBUG_TOOLS
        => _debugMenu?.IsOpen == true;
#else
        => false;
#endif

    /// <summary>The keyboard without the keys the closed menu still holds.</summary>
    internal KeyboardState WithoutHeldDebugKeys(in KeyboardState keyboard)
#if CASAENGINE_DEBUG_TOOLS
        => _debugMenu?.WithoutHeldKeys(keyboard) ?? keyboard;
#else
        => keyboard;
#endif

    /// <summary>The real keyboard and mouse of the frame, for the menu key; sets <see cref="DebugInputCapture"/>.</summary>
    internal void ReadDebugMenuInput(in KeyboardState keyboard, in MouseState mouse)
    {
#if CASAENGINE_DEBUG_TOOLS
        // Off, the tools answer no key and nothing is created.
        if (_debugMenu == null)
        {
            if (_debugTools?.IsEnabled != true || ExecutionPolicy.UseExternalViewManagement)
            {
                return;
            }

            _debugMenu = new global::CasaEngine.Framework.DebugTools.Internal.DebugToolsMenu(
                this, CreateDebugMenuHost ?? (() => new global::CasaEngine.Framework.DebugTools.Internal.UIRootMenuHost(this)));
            if (UIInspector != null)
            {
                UIInspector.IsCoveredByMenu = _debugMenu.CoversPoint;
            }
        }

        _menuCapture = _debugMenu.UpdateInput(keyboard, mouse);
        UpdateDebugInputCapture();
#endif
    }

#if CASAENGINE_DEBUG_TOOLS
    internal global::CasaEngine.Framework.DebugTools.Internal.DebugToolsTabs DebugMenuTabs => _debugMenu?.Tabs;
#endif

    internal void UpdateDebugMenu(GameTime realTime)
    {
#if CASAENGINE_DEBUG_TOOLS
        _debugMenu?.Update(realTime);
#endif
    }

    internal void DrawDebugMenu()
    {
#if CASAENGINE_DEBUG_TOOLS
        DrawFrameCurve();

        // The menu is drawn over the frame of the inspected element.
        UIInspector?.Draw();
        _debugMenu?.Draw();
#endif
    }

#if CASAENGINE_DEBUG_TOOLS
    // Over the whole window, whatever the views of the world, and without their own debug overlay setting.
    private void DrawFrameCurve()
    {
        if (Measurement is not { IsCurveShown: true } measurement || _renderPipeline?.DebugOverlay is not { } overlay)
        {
            return;
        }

        var device = GraphicsDevice;
        using var guard = new GraphicsStateGuard(device);
        var viewport = new Rectangle(0, 0, device.PresentationParameters.BackBufferWidth, device.PresentationParameters.BackBufferHeight);
        device.Viewport = new Viewport(viewport);
        overlay.DrawCurve(measurement.CurveSamples(), global::CasaEngine.Framework.DebugTools.Internal.MeasurementTools.CurveCapacity, measurement.HitchMilliseconds,
            measurement.CurveText(), viewport);
    }
#endif

    internal void DisposeDebugMenu()
    {
#if CASAENGINE_DEBUG_TOOLS
        ErrorPause?.Dispose();
        UIInspector?.Dispose();
        _debugMenu?.Dispose();
        _debugMenu = null;
        _menuCapture = DebugInputCapture.None;
#endif
    }

    private DebugToolRegistry CreateDebugTools()
    {
        var registry = new DebugToolRegistry();
#if CASAENGINE_DEBUG_TOOLS
        global::CasaEngine.Framework.DebugTools.Internal.BuiltInDebugTools.Register(this, registry);
#endif
        return registry;
    }
}
