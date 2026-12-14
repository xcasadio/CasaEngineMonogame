using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.ScreenFeedback;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Color = Microsoft.Xna.Framework.Color;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// ADR-0288: the game supplies a full-screen effect with a history, and the engine runs it at the end of the rendering of
/// the target view, after the user interface. A 2D scene with flat areas and a user interface element of four bands is
/// played by a script counted in turns (one turn is one <see cref="Update"/>, one draw and one <see cref="PostDraw"/>)
/// through the proof effect <c>Shaders/ScreenFeedbackProof</c>: a fixed similarity read with point sampling, mixed 0.5 / 0.5
/// with the history. The back buffer is read in process (<see cref="GraphicsDevice.GetBackBufferData{T}(T[])"/>, never a
/// capture of the desktop) at every turn from 9 to 26 and each step is predicted from the reading of the turn before it by
/// the same rule as the effect (texel rounded down, read at its centre). The colours the demo poses are never the
/// prediction source: the colour pipeline (the tonemap of the HDR one) transforms them.
/// </summary>
/// <remarks>
/// <para>
/// Run it from the <c>CasaEngine.Demos</c> folder (the working folder is mandatory) with
/// <c>CASAENGINE_START_DEMO="Screen feedback demo"</c>, <c>CASAENGINE_DEMO_COLOR_PIPELINE</c> (<c>Legacy</c> or
/// <c>LinearHdr</c>) and <c>CASAENGINE_DEMO_PIXELS_PATH</c> naming the report file: the demo then writes the report, one PNG
/// per reading beside it, sets the exit code (0 when every check holds) and closes itself. Without the pixels variable it
/// plays the script once and stays on the last scene.
/// </para>
/// <para>
/// Turns: 9 reads the live scene without the pass (fingerprint A), 10 turns the retention on, 11 reads again (fingerprint
/// B), 12 starts the pass and steps (step 1, empty history), 13 holds, 14 and 15 step, 16 and 17 hold, 18 steps, 19 holds,
/// 20 requests a frozen-frame capture and shows it (the pass still active), 21 stops the pass (the frozen image is what is
/// shown), 22 releases the frozen frame (the live scene), 23 starts again and steps, 24 stops, 25 turns the retention off,
/// 26 reads the last fingerprint.
/// </para>
/// <para>
/// ADR-0289: with <c>CASAENGINE_DEMO_VIEW=Buffered</c> the view is a buffered virtual resolution view (<c>BufferedFit</c>),
/// drawn into the render target of its surface at 320 x 240 and shown by its presenter, which upscales it linearly. The
/// readings are then taken in process in that render target (the presented back buffer is not the image the pass worked on)
/// and the same predictions hold at the virtual size. The frozen frame never retains such a view, so the turns that turn the
/// retention on, request a capture and release the frame do nothing there, and the checks that depend on them are not made.
/// </para>
/// <para>
/// ADR-0294: with <c>CASAENGINE_DEMO_VIEW=Buffered</c> and <c>CASAENGINE_DEMO_SCOPE</c> set to <c>Window</c> or <c>View</c>, the
/// window is 800 x 480, which does not have the aspect of the virtual resolution (320 x 240 is presented at 640 x 480): the
/// presenter leaves black bands of 80 pixels on each side. The pass starts with that scope. In the <c>Window</c> scope the
/// effect covers the whole window, bands included, so the readings are taken in the back buffer at the window size and the
/// same predictions hold at that size; the bands must hold the effect while it lasts and be black again before and after. In
/// the <c>View</c> scope the readings are those of the buffered view, and the back buffer is read as well to check that the
/// bands stay black. The scope and the rectangle where the presenter poses the image are written to the log and the report.
/// </para>
/// </remarks>
public class ScreenFeedbackDemo : Demo
{
    private const int VirtualWidth = 320;
    private const int VirtualHeight = 240;
    private const int WindowWidth = 640;
    private const int WindowHeight = 480;

    // ADR-0294: a window of another aspect than the virtual resolution, so that the presenter leaves bands.
    private const int BandsWindowWidth = 800;

    // The constants of Shaders/ScreenFeedbackProof.fx: s = c + [A -B; B A] * (p - c) + T.
    private const double SimilarityA = 0.93;
    private const double SimilarityB = 0.11;
    private const double TranslationX = 6.0;
    private const double TranslationY = -4.0;

    // A pixel whose source coordinate is closer than this to an integer, on either axis, may round either way on the GPU.
    private const double GeometryMargin = 1.0 / 64.0;

    private const int FirstReadingTurn = 9;
    private const int LastReadingTurn = 26;

    private static readonly Color[] MarkerColours =
    {
        new(250, 40, 40), new(40, 250, 40), new(40, 40, 250), new(250, 250, 40),
    };

    private CasaEngineGame _game;
    private bool _buffered;
    private ScreenFeedbackScope? _scope;
    private ScreenFeedbackOptions _options = ScreenFeedbackOptions.Default;
    private int _windowWidth = WindowWidth;
    private VirtualResolutionSettings _previousVirtualResolution;
    private DisplaySettings _previousDisplay;
    private Texture2D _pixel;
    private Effect _effect;
    private FrozenFrameScene _scene;
    private int _turn = -1;
    private readonly Dictionary<int, Reading> _readings = new();
    private bool _reported;
    private bool _loaded;

    public override string Title => "Screen feedback demo";

    // The demo compares its own back buffer with its own predictions: nothing else may be drawn over the scene.
    public override bool ReadsItsOwnImage => true;

    public override string Description =>
        "The game supplies a full-screen effect that reads the image of the view and its own previous output, and the " +
        "engine runs it after the user interface. This demo plays a scripted sequence of steps and held tours through a " +
        "proof effect and checks the back buffer by itself against an exact prediction; there is nothing to press.";

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The picture, user interface included, is moved and blended with its previous output at each step, and holds between steps.",
        "The result of the checks is written to log.txt (result=PASS).",
        "No help panel here: the demo reads its own image, so the app draws nothing over it. Esc returns to the menu.",
    };

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        var world = game.GameManager.CurrentWorld;
        _buffered = string.Equals(Environment.GetEnvironmentVariable("CASAENGINE_DEMO_VIEW"), "Buffered", StringComparison.OrdinalIgnoreCase);
        _scope = null;
        _options = ScreenFeedbackOptions.Default;
        _windowWidth = WindowWidth;
        var scopeName = Environment.GetEnvironmentVariable("CASAENGINE_DEMO_SCOPE");
        if (!string.IsNullOrWhiteSpace(scopeName))
        {
            if (_buffered && Enum.TryParse<ScreenFeedbackScope>(scopeName, true, out var scope))
            {
                _scope = scope;
                _options = new ScreenFeedbackOptions { Scope = scope };
                _windowWidth = BandsWindowWidth;
            }
            else
            {
                Logs.WriteWarning($"[{Title}] CASAENGINE_DEMO_SCOPE ('{scopeName}') is ignored: it needs CASAENGINE_DEMO_VIEW=Buffered and the value Window or View.");
            }
        }

        // The demos have no virtual resolution; this one plays in a world that has one. Put back in Clean.
        _previousVirtualResolution = game.RuntimeContext.ProjectSettings.VirtualResolution;
        game.RuntimeContext.ProjectSettings.VirtualResolution = new VirtualResolutionSettings
        {
            Width = VirtualWidth,
            Height = VirtualHeight,
            Mode = _buffered ? VirtualResolutionMode.BufferedFit : new VirtualResolutionSettings().Mode,
        };

        // 640 x 480 is k = 2 of the virtual resolution: the view covers the whole window; 800 x 480 leaves bands. Put back in Clean.
        _previousDisplay = game.GetDisplaySettings();
        game.ApplyDisplaySettings(
            new DisplaySettings(_windowWidth, WindowHeight, false, _previousDisplay.IsVSyncEnabled),
            persistToProjectSettings: false);

        _pixel = new Texture2D(game.GraphicsDevice, 1, 1);
        _pixel.SetData(new[] { Color.White });

        _effect = game.Content.Load<Effect>("Shaders/ScreenFeedbackProof");

        _scene = new FrozenFrameScene(game.SpriteRendererComponent, _pixel);
        var entity = new Entity { Name = "Screen feedback scene" };
        entity.RootComponent = _scene;
        world.AddEntity(entity);

        game.FrozenFrameComponent.Service.Release();
        game.ScreenFeedbackComponent.Service.Stop();

        _turn = -1;
        _loaded = false;
        _reported = false;
        _readings.Clear();
    }

    public override void ConfigureSceneLighting(CasaEngine.Framework.Scene.World.World world)
    {
        // A 2D scene: no light.
    }

    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        var entity = new Entity();
        var camera = new Camera2dComponent();
        entity.AddComponent(camera);
        entity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity);

        return camera;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        // The per-view UI runtime exists once the world is loaded, so the element is pushed here (same ordering as
        // FrozenFrameDemo).
        _game!.GameManager.ViewManager.GetActiveUIView()?.PushScreen(new ScreenFeedbackMarkerScreen());
        _scene!.Palette = FrozenFramePalettes.A;
        _turn = -1;
        _loaded = true;
    }

    public override void Update(GameTime gameTime)
    {
        var game = _game;
        if (game == null || _scene == null || _effect == null)
        {
            return;
        }

        // The world loads at the end of the first update of the demo: until InitializeCamera has run there is no turn to count.
        if (!_loaded)
        {
            return;
        }

        _turn++;

        var feedback = game.ScreenFeedbackComponent.Service;
        var frozen = game.FrozenFrameComponent.Service;

        switch (_turn)
        {
            case 10:
                frozen.RetainLastFrame = !_buffered;
                break;
            case 12:
                feedback.Start(_effect, _options);
                feedback.Step();
                LogScope(game);
                break;
            case 14:
            case 15:
            case 18:
                feedback.Step();
                break;
            case 20:
                // The capture is of the tour before, which showed the output of the last step.
                if (!_buffered)
                {
                    frozen.RequestCapture();
                    frozen.ShowBase();
                }

                break;
            case 21:
                feedback.Stop();
                break;
            case 22:
                frozen.Release();
                break;
            case 23:
                feedback.Start(_effect, _options);
                feedback.Step();
                break;
            case 24:
                feedback.Stop();
                break;
            case 25:
                frozen.RetainLastFrame = false;
                break;
        }
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        if (_turn < FirstReadingTurn || _turn > LastReadingTurn || _reported || _readings.ContainsKey(_turn))
        {
            return;
        }

        var device = game.GraphicsDevice;
        var view = game.GameManager.ViewManager.ActiveView;
        var rect = view?.Surface.ViewportRect ?? Rectangle.Empty;

        // A buffered view is read in the render target of its surface: the back buffer shows it upscaled. In the window scope
        // the effect works on the whole window, so the reading is the back buffer.
        int width;
        int height;
        byte[] data;
        if (_buffered && _scope != ScreenFeedbackScope.Window && view?.Surface.RenderTarget is { } target)
        {
            width = target.Width;
            height = target.Height;
            data = new byte[width * height * 4];
            target.GetData(data);
        }
        else
        {
            width = device.PresentationParameters.BackBufferWidth;
            height = device.PresentationParameters.BackBufferHeight;
            data = new byte[width * height * 4];
            device.GetBackBufferData(data);
        }

        // With a scope chosen, the bands of the back buffer are counted: pixels outside the rectangle where the presenter poses
        // the image that are not black.
        var presented = (view?.Presenter as VirtualResolutionPresenter)?.PresentedRect ?? Rectangle.Empty;
        var bandPixels = -1;
        if (_scope != null)
        {
            var window = new byte[device.PresentationParameters.BackBufferWidth * device.PresentationParameters.BackBufferHeight * 4];
            device.GetBackBufferData(window);
            bandPixels = CountBandPixels(window, device.PresentationParameters.BackBufferWidth, device.PresentationParameters.BackBufferHeight, presented);
            if (_scope == ScreenFeedbackScope.Window)
            {
                data = window;
                width = device.PresentationParameters.BackBufferWidth;
                height = device.PresentationParameters.BackBufferHeight;
            }
        }

        _readings[_turn] = new Reading(_turn, width, height, rect, data, Convert.ToHexString(SHA256.HashData(data)), presented, bandPixels);

        if (_turn == LastReadingTurn)
        {
            _reported = true;
            WriteReport(game);
        }
    }

    public override void Clean()
    {
        var game = _game;
        if (game != null)
        {
            game.ScreenFeedbackComponent.Service.Stop();

            var frozen = game.FrozenFrameComponent.Service;
            frozen.Release();
            frozen.RetainLastFrame = false;

            game.RuntimeContext.ProjectSettings.VirtualResolution = _previousVirtualResolution;
            var current = game.GetDisplaySettings();
            if (current.Width != _previousDisplay.Width || current.Height != _previousDisplay.Height)
            {
                game.ApplyDisplaySettings(_previousDisplay, persistToProjectSettings: false);
            }
        }

        _pixel?.Dispose();
        _pixel = null;
        _scene = null;
        _effect = null;
        _readings.Clear();
        _game = null;
    }

    // ---- Report ---------------------------------------------------------------------------------------------------

    private sealed record Reading(
        int Turn, int Width, int Height, Rectangle View, byte[] Data, string Hash, Rectangle Presented = default, int BandPixels = -1);

    private static int CountBandPixels(byte[] window, int width, int height, Rectangle presented)
    {
        var count = 0;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (x >= presented.X && x < presented.Right)
                {
                    continue;
                }

                var i = (y * width + x) * 4;
                if (window[i] != 0 || window[i + 1] != 0 || window[i + 2] != 0)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private void LogScope(CasaEngineGame game)
    {
        if (_scope == null)
        {
            return;
        }

        var presented = (game.GameManager.ViewManager.ActiveView?.Presenter as VirtualResolutionPresenter)?.PresentedRect ?? Rectangle.Empty;
        var device = game.GraphicsDevice.PresentationParameters;
        Logs.WriteInfo(string.Create(CultureInfo.InvariantCulture,
            $"[{Title}] pass started with scope={_scope} window={device.BackBufferWidth}x{device.BackBufferHeight} presentedRect=({presented.X},{presented.Y},{presented.Width},{presented.Height}) virtual={VirtualWidth}x{VirtualHeight}"));
    }

    private sealed record Prediction(
        int Pixels, int Excluded, int Ties, int TiesOffFloor, int Mismatches, int MarkerSources, string First);

    private void WriteReport(CasaEngineGame game)
    {
        var report = new StringBuilder();
        var failures = new List<string>();
        void Line(string text) => report.AppendLine(text);
        void Check(string id, bool ok, string text)
        {
            Line(string.Create(CultureInfo.InvariantCulture, $"{(ok ? "OK  " : "FAIL")} {id} {text}"));
            if (!ok)
            {
                failures.Add(id);
            }
        }

        var mode = game.GameManager.CurrentWorld.EnvironmentSettings.ColorPipeline.Mode;
        Line($"demo={Title} view={(_buffered ? "Buffered" : "BackBuffer")} scope={(_scope?.ToString() ?? "default")} pipeline={mode} window={_windowWidth}x{WindowHeight} virtual={VirtualWidth}x{VirtualHeight} geometryMargin=1/64 texel, ties compared at +-1, everything else octet for octet");
        for (var turn = FirstReadingTurn; turn <= LastReadingTurn; turn++)
        {
            var r = _readings[turn];
            Line(string.Create(CultureInfo.InvariantCulture,
                $"turn={turn} backbuffer={r.Width}x{r.Height} view=({r.View.X},{r.View.Y},{r.View.Width},{r.View.Height}) hash={r.Hash}"));
        }

        var fingerprintA = _readings[9].Hash;
        var fingerprintB = _readings[11].Hash;
        Line($"fingerprintA (no pass, retention off, turn 9)={fingerprintA}");
        Line($"fingerprintB (no pass, retention on, turn 11)={fingerprintB}");

        // G0: the view covers the image read, so the coordinates of the effect are the coordinates of the reading: the whole
        // back buffer, or the whole render target of the surface of a buffered view (at the virtual size).
        var windowScope = _scope == ScreenFeedbackScope.Window;
        var expectedWidth = windowScope ? _windowWidth : _buffered ? VirtualWidth : WindowWidth;
        var expectedHeight = windowScope ? WindowHeight : _buffered ? VirtualHeight : WindowHeight;
        var whole = true;
        foreach (var r in _readings.Values)
        {
            var viewWidth = windowScope ? VirtualWidth : r.Width;
            var viewHeight = windowScope ? VirtualHeight : r.Height;
            whole &= r.View == new Rectangle(0, 0, viewWidth, viewHeight) && r.Width == expectedWidth && r.Height == expectedHeight;
        }

        Check("G0", whole, windowScope
            ? $"the reading is the whole {expectedWidth}x{expectedHeight} back buffer (the window scope) at every reading, the view being {VirtualWidth}x{VirtualHeight}"
            : $"the view covers the whole {expectedWidth}x{expectedHeight} {(_buffered ? "render target of its surface" : "back buffer")} at every reading");

        if (_scope != null)
        {
            CheckBands(Check, Line, windowScope);
        }

        // Without the pass the image is the live image, with the retention on or off.
        Check("L1", fingerprintA == fingerprintB, "the live image is the same with the retention off (turn 9) and on (turn 11)");
        Check("L2", _readings[22].Hash == fingerprintB, "turn 22 (frozen frame released after the pass) is the live image again");
        Check("L3", _readings[24].Hash == fingerprintB,
            "turn 24 (Stop at this turn, no frozen frame) is the live image at the same tour");
        Check("L4", _readings[26].Hash == fingerprintA, "turn 26 (retention off again, pass stopped) is fingerprint A");

        // P6: the same scene without any pass call, built at the base commit of the work (a throwaway worktree), gave this
        // fingerprint; the harness passes it in the variable to compare with.
        var reference = Environment.GetEnvironmentVariable("CASAENGINE_SCREEN_FEEDBACK_REFERENCE_HASH");
        if (!_buffered && !string.IsNullOrWhiteSpace(reference))
        {
            Check("P6", string.Equals(reference.Trim(), fingerprintA, StringComparison.OrdinalIgnoreCase) && fingerprintA == fingerprintB,
                $"the scene without the pass has the fingerprint {reference.Trim()} of the build without the pass, retention off and on");
        }

        // The pass changes the image.
        Check("S0", _readings[12].Hash != fingerprintB && _readings[18].Hash != fingerprintB && _readings[12].Hash != _readings[18].Hash,
            "the steps change the image, and step 4 differs from step 1");

        // Steps: each is predicted from the reading of the tour before it.
        CheckStep(Check, Line, "E1", "step 1 (turn 12, empty history)", _readings[11], _readings[12], historyValid: false);
        CheckStep(Check, Line, "E2", "step 2 (turn 14) from turn 13", _readings[13], _readings[14], historyValid: true);
        CheckStep(Check, Line, "E3", "step 3 (turn 15) from turn 14, two steps in a row", _readings[14], _readings[15], historyValid: true);
        CheckStep(Check, Line, "E4", "step 4 (turn 18) from turn 17, after two held tours", _readings[17], _readings[18], historyValid: true);

        // Held tours: the last output is shown as it is.
        CheckSame(Check, "H1", "turn 13 (held) equals turn 12 (step 1)", _readings[13], _readings[12]);
        CheckSame(Check, "H2", "turn 16 (held) equals turn 15 (step 3)", _readings[16], _readings[15]);
        CheckSame(Check, "H3", "turn 17 (held) equals turn 15 (step 3): the effect did not advance", _readings[17], _readings[15]);
        CheckSame(Check, "H4", "turn 19 (held) equals turn 18 (step 4)", _readings[19], _readings[18]);
        CheckSame(Check, "H5", "turn 20 (held, capture requested and shown) equals turn 19", _readings[20], _readings[19]);

        // The frozen-frame capture made during the pass is the image shown at the tour before the request.
        if (_buffered)
        {
            // No frozen frame on a view drawn into its own target (ADR-0289): stopping the pass gives the live image back.
            Check("C3", _readings[21].Hash == fingerprintB, "turn 21 (pass stopped, no frozen frame on a buffered view) is the live image");
        }
        else
        {
            CheckSame(Check, "C1", "turn 21 (pass stopped, frozen image shown) equals turn 19, the image the pass displayed", _readings[21], _readings[19]);
            Check("C2", _readings[21].Hash != fingerprintB, "turn 21 is not the live image (the capture holds the pass output, not the scene)");
        }

        // A new start begins again from an empty history.
        CheckSame(Check, "R1", "turn 23 (new Start and step) equals turn 12 (step 1 again, empty history)", _readings[23], _readings[12]);

        Line(failures.Count == 0 ? "result=PASS" : "result=FAIL " + string.Join(",", failures));
        Logs.WriteInfo($"[{Title}] report{Environment.NewLine}{report}");

        var path = Environment.GetEnvironmentVariable("CASAENGINE_DEMO_PIXELS_PATH");
        if (!string.IsNullOrWhiteSpace(path))
        {
            var full = Path.GetFullPath(path);
            File.WriteAllText(full, report.ToString());
            foreach (var r in _readings.Values)
            {
                SavePng(game, r, Path.ChangeExtension(full, null) + $"-turn{r.Turn:D2}.png");
            }

            Environment.ExitCode = failures.Count == 0 ? 0 : 1;
            game.Exit();
        }
    }

    /// <summary>ADR-0294: the bands hold the effect while it lasts in the window scope, and are black otherwise.</summary>
    private void CheckBands(Action<string, bool, string> check, Action<string> line, bool windowScope)
    {
        var presented = _readings[9].Presented;
        check("W0", presented.Width > 0 && presented.Width < _windowWidth,
            string.Create(CultureInfo.InvariantCulture, $"the presenter leaves bands: image posed at ({presented.X},{presented.Y},{presented.Width},{presented.Height}) in a window of {_windowWidth}x{WindowHeight}"));

        for (var turn = FirstReadingTurn; turn <= LastReadingTurn; turn++)
        {
            line(string.Create(CultureInfo.InvariantCulture, $"turn={turn} bandPixelsNotBlack={_readings[turn].BandPixels}"));
        }

        // The turns that show the effect: the steps and the held tours of the first run (12 to 20). The others show the live
        // image (the pass is not started, or stopped).
        var covered = true;
        var black = true;
        for (var turn = FirstReadingTurn; turn <= LastReadingTurn; turn++)
        {
            var shown = turn >= 12 && turn <= 20 || turn == 23;
            covered &= !shown || _readings[turn].BandPixels > 0;
            black &= (shown && windowScope) || _readings[turn].BandPixels == 0;
        }

        if (windowScope)
        {
            check("W1", covered, "the bands hold the effect on every tour where the pass shows its output (turns 12 to 20 and 23)");
            check("W2", black, "the bands are black on every tour without the pass (turns 9 to 11, 21, 22, 24 to 26)");
        }
        else
        {
            check("W3", black, "in the view scope the bands stay black on every tour, the pass running or not");
        }
    }

    private static void CheckSame(Action<string, bool, string> check, string id, string text, Reading a, Reading b)
    {
        var differing = 0;
        var first = -1;
        for (var i = 0; i < a.Data.Length; i += 4)
        {
            if (a.Data[i] != b.Data[i] || a.Data[i + 1] != b.Data[i + 1]
                || a.Data[i + 2] != b.Data[i + 2] || a.Data[i + 3] != b.Data[i + 3])
            {
                if (differing == 0)
                {
                    first = i / 4;
                }

                differing++;
            }
        }

        var where = differing == 0
            ? string.Empty
            : string.Create(CultureInfo.InvariantCulture, $", first at ({first % a.Width},{first / a.Width})");
        check(id, a.Width == b.Width && a.Height == b.Height && differing == 0,
            string.Create(CultureInfo.InvariantCulture, $"{text} ({a.Data.Length / 4} pixels compared, {differing} differ{where})"));
    }

    private void CheckStep(
        Action<string, bool, string> check, Action<string> line, string id, string text,
        Reading history, Reading result, bool historyValid)
    {
        var p = Predict(history, result, historyValid);
        line(string.Create(CultureInfo.InvariantCulture,
            $"{id} pixels={p.Pixels} excludedForGeometry={p.Excluded} ties={p.Ties} (off the rounded-down value: {p.TiesOffFloor}) compared={p.Pixels - p.Excluded} mismatches={p.Mismatches} sourcesInTheInterfaceElement={p.MarkerSources}"));
        // Only the first step reads the live image, where the interface element still has its own colours.
        check(id, p.Mismatches == 0 && p.Excluded < p.Pixels / 4 && (historyValid || p.MarkerSources > 0),
            string.Create(CultureInfo.InvariantCulture,
                $"{text}: {p.Mismatches} mismatch(es) over {p.Pixels - p.Excluded} compared pixels ({p.Excluded} excluded for geometry, {p.Ties} ties at +-1), {p.MarkerSources} pixel(s) whose source is the interface element{p.First}"));
    }

    /// <summary>
    /// The effect of Shaders/ScreenFeedbackProof.fx on the reading of the tour before the step: the source coordinate of
    /// every pixel, its texel rounded down and clamped, the mix 0.5 / 0.5 with the pixel of the history when it is valid.
    /// </summary>
    private static Prediction Predict(Reading history, Reading result, bool historyValid)
    {
        var width = history.Width;
        var height = history.Height;
        var centreX = width * 0.5;
        var centreY = height * 0.5;
        int excluded = 0, ties = 0, tiesOffFloor = 0, mismatches = 0, markerSources = 0;
        var first = string.Empty;

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var dx = x + 0.5 - centreX;
                var dy = y + 0.5 - centreY;
                var sx = centreX + SimilarityA * dx - SimilarityB * dy + TranslationX;
                var sy = centreY + SimilarityB * dx + SimilarityA * dy + TranslationY;

                if (Math.Abs(sx - Math.Round(sx)) < GeometryMargin || Math.Abs(sy - Math.Round(sy)) < GeometryMargin)
                {
                    excluded++;
                    continue;
                }

                var tx = Math.Clamp((int)Math.Floor(sx), 0, width - 1);
                var ty = Math.Clamp((int)Math.Floor(sy), 0, height - 1);
                var source = (ty * width + tx) * 4;
                var here = (y * width + x) * 4;

                if (IsMarkerColour(history.Data, source))
                {
                    markerSources++;
                }

                var tie = false;
                var offFloor = false;
                var bad = false;
                for (var c = 0; c < 3; c++)
                {
                    int expectedFloor;
                    if (historyValid)
                    {
                        var sum = history.Data[here + c] + history.Data[source + c];
                        expectedFloor = sum >> 1;
                        if ((sum & 1) != 0)
                        {
                            tie = true;
                        }
                    }
                    else
                    {
                        expectedFloor = history.Data[source + c];
                    }

                    var read = result.Data[here + c];
                    var isTieChannel = historyValid && ((history.Data[here + c] + history.Data[source + c]) & 1) != 0;
                    var tolerance = isTieChannel ? 1 : 0;
                    if (isTieChannel && read != expectedFloor)
                    {
                        offFloor = true;
                    }

                    if (Math.Abs(read - expectedFloor) > tolerance)
                    {
                        bad = true;
                    }
                }

                if (tie)
                {
                    ties++;
                    if (offFloor)
                    {
                        tiesOffFloor++;
                    }
                }

                if (bad)
                {
                    if (mismatches == 0)
                    {
                        first = string.Create(CultureInfo.InvariantCulture,
                            $", first mismatch at ({x},{y}) source ({tx},{ty}) read=({result.Data[here]},{result.Data[here + 1]},{result.Data[here + 2]}) history=({history.Data[here]},{history.Data[here + 1]},{history.Data[here + 2]}) sourceColour=({history.Data[source]},{history.Data[source + 1]},{history.Data[source + 2]})");
                    }

                    mismatches++;
                }
            }
        }

        return new Prediction(width * height, excluded, ties, tiesOffFloor, mismatches, markerSources, first);
    }

    private static bool IsMarkerColour(byte[] data, int offset)
    {
        for (var i = 0; i < MarkerColours.Length; i++)
        {
            if (data[offset] == MarkerColours[i].R && data[offset + 1] == MarkerColours[i].G && data[offset + 2] == MarkerColours[i].B)
            {
                return true;
            }
        }

        return false;
    }

    private static void SavePng(CasaEngineGame game, Reading reading, string path)
    {
        using var texture = new Texture2D(game.GraphicsDevice, reading.Width, reading.Height, false, SurfaceFormat.Color);
        texture.SetData(reading.Data);
        using var stream = File.Create(path);
        texture.SaveAsPng(stream, reading.Width, reading.Height);
    }
}
