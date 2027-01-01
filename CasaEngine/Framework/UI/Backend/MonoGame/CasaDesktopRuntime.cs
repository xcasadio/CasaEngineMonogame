using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using MGUI.Backend.MonoGame;
using MGUI.Shared.Assets;
using MGUI.Shared.Helpers;
using MGUI.Shared.Input;
using MGUI.Shared.Rendering;
using MGUI.Shared.Text;
using MGUI.Shared.Text.Engines;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.UI.Backend.MonoGame.Assets;

namespace CasaEngine.Framework.UI.Backend.MonoGame;

/// <summary>The UI runtime of the engine: it keeps its own input and no list of views, and draws with the <see cref="MainRenderer"/> of MGUI, which
/// it creates to draw only (ADR-0639).</summary>
public sealed class CasaDesktopRuntime : IMonoGameDesktopBackend
{
    /// <summary>The draw transaction, the drawing resources and the text engine. Internal for the tests of the drawing.</summary>
    internal MainRenderer Renderer { get; }

    public CasaMonoGameBackendOptions Options { get; }
    public IRenderHost Host { get; }
    public IRawInputSource RawInputSource { get; }
    public IUISurface Surface { get; }

    public GraphicsDevice GraphicsDevice => Host.GraphicsDevice;

    /// <summary>The content the default asset provider loads from.</summary>
    public ContentManager Content { get; }

    public FontManager FontManager => Renderer.FontManager;
    public string DefaultFontFamily => FontManager.DefaultFontFamily;
    public IUIAssetProvider AssetProvider { get; }

    /// <summary>The text engine of the renderer: the one that measures the text is the one that draws it.</summary>
    public ITextMeasurementEngine TextEngine
    {
        get => Renderer.TextEngine;
        set => Renderer.TextEngine = value;
    }

    public event EventHandler<EventArgs<ITextMeasurementEngine>> TextEngineChanged;
    public event EventHandler<EventArgs> EndUpdate;

    public InputTracker Input { get; }
    public UpdateBaseArgs UpdateArgs { get; private set; }

    private TimeSpan _previousUpdateTimeSpan = TimeSpan.Zero;

    public Texture2D ScrollMarker => Renderer.ScrollMarker;

    public CasaDesktopRuntime(
        IRenderHost host,
        IRawInputSource rawInputSource = null,
        IUISurface surface = null,
        IUIAssetProvider assetProvider = null,
        CasaMonoGameBackendOptions options = null)
    {
        ArgumentNullException.ThrowIfNull(host);

        Options = options ?? CasaMonoGameBackendOptions.Default;
        Host = host;
        RawInputSource = ResolveInputSource(host, rawInputSource);
        Surface = surface ?? new CasaBackBufferSurface(host);
        //  The surface of the runtime: without it the renderer takes the size of the window, not the one of the view.
        Renderer = MainRenderer.CreateForDrawingOnly(host, Surface, assetProvider ?? Options.AssetProvider);
        Content = new ContentManager(host, "Content");
        AssetProvider = assetProvider ?? Options.AssetProvider ?? new CasaUIAssetProvider(Content, FontManager, Options.AssetContentManager, Options.AudioService);
        Renderer.TextEngineChanged += (_, e) => TextEngineChanged?.Invoke(this, e);
        if (Options.TextEngine != null)
        {
            TextEngine = Options.TextEngine;
        }

        Input = new InputTracker();

        Host.PreviewUpdate += (_, elapsed) =>
        {
            UpdateArgs = new UpdateBaseArgs(
                elapsed,
                elapsed.Subtract(_previousUpdateTimeSpan),
                RawInputSource.GetMouseState(),
                RawInputSource.GetKeyboardState());
            _previousUpdateTimeSpan = elapsed;
            if (RawInputSource is IWindowTextInputSource textInputSource)
            {
                textInputSource.DrainTextInput(Input.Keyboard);
            }

            Input.Update(UpdateArgs);
        };

        Host.EndUpdate += (_, _) =>
        {
            Input.Mouse.UpdateHandlers();
            Input.Keyboard.UpdateHandlers();
            EndUpdate?.Invoke(this, EventArgs.Empty);
        };
    }

    public Rectangle GetViewport(int margin) => Surface.GetBounds().GetCompressed(margin);

    /// <summary>The draw transaction of the renderer of this runtime: see <see cref="MainRenderer.BeginDrawTransaction(DrawSettings, bool)"/>.</summary>
    /// <exception cref="InvalidOperationException">The transaction is already open: dispose it first.</exception>
    public IUIDrawTransaction BeginDrawTransaction(DrawSettings settings, bool deferBegin)
        => Renderer.BeginDrawTransaction(settings, deferBegin);

    /// <summary>Required by <see cref="IUIDesktopRuntime"/>, called by <c>MGDesktop</c> with its view. The runtime keeps no list of views: nothing
    /// read it, and a list held by the runtime kept every registered view alive.</summary>
    public void RegisterView(IUIView view)
    {
        ArgumentNullException.ThrowIfNull(view);
    }

    public SolidColorTexture GetOrCreateSolidColorTexture(Color color)
        => Renderer.GetOrCreateSolidColorTexture(color);

    public Texture2D GetOrCreateWhiteCircleTexture(float desiredRadius, int? minimumRadius = null, int? maximumRadius = null)
        => Renderer.GetOrCreateWhiteCircleTexture(desiredRadius, minimumRadius, maximumRadius);

    private static IRawInputSource ResolveInputSource(IRenderHost host, IRawInputSource rawInputSource)
    {
        if (rawInputSource != null)
        {
            return rawInputSource;
        }

        if (host is IRawInputSource hostInputSource)
        {
            return hostInputSource;
        }

        throw new ArgumentNullException(nameof(rawInputSource),
            $"{nameof(CasaDesktopRuntime)} requires an explicit {nameof(IRawInputSource)} when the supplied {nameof(IRenderHost)} does not implement {nameof(IRawInputSource)}.");
    }
}