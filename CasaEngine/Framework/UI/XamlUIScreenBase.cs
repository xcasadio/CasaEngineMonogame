using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Framework.Video;
using MGUI.Core.UI;
using MGUI.Core.UI.Animation;
using MGUI.Core.UI.Animation.Targets;
using MGUI.Core.UI.XAML;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.UI;

/// <summary>
/// Base class for a screen whose control tree is declared in XAML instead of built in C#.
/// <para/>
/// The division of labour: the XAML owns what is static -- the tree, the names, the layout, the styles --
/// and the code owns what changes: values, visibility, positions that depend on the resolution, and event
/// subscriptions. A subclass implements <see cref="OnWindowLoaded"/>, looks its controls up by name through
/// <see cref="FindControl{T}"/>, and keeps what it found in fields. It must never look a control up by name
/// from <see cref="UIScreenBase.Update"/>: that runs every frame.
/// <para/>
/// <b>Why <see cref="BuildWindow"/> takes an <see cref="MGDesktop"/>:</b> so it can be tested. A
/// <see cref="UIRoot"/> is sealed around a MonoGame backend and cannot be built without a graphics device,
/// so <see cref="OnInitialize"/> does nothing but hand this method the desktop it already holds. Tests drive
/// <see cref="BuildWindow"/> directly on a headless desktop, the way the dialogue screen's tests already do.
/// </summary>
public abstract class XamlUIScreenBase : UIScreenBase, IDisposable
{
    private readonly UIScreenAsset _asset;
    private readonly string _assetFilePath;
    private readonly XamlDocumentSource _source;
    private readonly string _themeName;

    // The bounds the screen last saw, from the build or from NotifyScreenBounds.
    private Rectangle _lastScreenBounds;

    // The design scale (ADR-0447): the top left corner of a window that follows it, read in design pixels at build.
    private Point _designTopLeft;
    private bool _hasDesignTopLeft;

    // Set only by the constructor that acquires its envelope through the asset manager (ADR-0037,
    // ADR-0038); null for a screen built from a caller-supplied asset or an embedded document, which own
    // nothing here to give back.
    private readonly AssetHandle<UIScreenAsset> _assetHandle;

    // The entries of world_attachments, resolved once the window is loaded.
    private UIWorldAttachmentSlot[] _worldAttachments = Array.Empty<UIWorldAttachmentSlot>();
    private bool _hasWarnedOfNoCamera;

    /// <summary>The window built from the XAML, or null until the screen has been initialized.</summary>
    protected MGWindow Window { get; private set; }

    /// <summary>
    /// The resolution the view's screens are written at (ADR-0079, ADR-0447), or null when the project does not set
    /// <c>ScaleUI</c>. Set by <see cref="ScreenStack"/> before the window is built and with every
    /// <see cref="ScreenStack.NotifyScreenBounds"/>; a test that builds the window itself sets it first.
    /// </summary>
    internal Point? DesignResolution { get; set; }

    /// <summary>
    /// The whole factor from design pixels to pixels of the desktop (ADR-0447): that of
    /// <see cref="VirtualResolutionLayout.Compute"/> on the bounds of the desktop and <see cref="DesignResolution"/>, 1 without
    /// one. Computed when the window is built and when the bounds or the resolution change; read by any screen, applied
    /// only to one that <see cref="FollowsDesignScale"/>.
    /// </summary>
    public int DesignScale { get; private set; } = 1;

    /// <summary>The scale the markup gives the window (<see cref="MGWindow.Scale"/> once loaded), which the design scale
    /// multiplies for a screen that follows it. 1 until the window is built.</summary>
    protected float MarkupScale { get; private set; } = 1f;

    /// <summary>
    /// Whether the window is drawn at the design scale (ADR-0447): false by default, so that a screen written before keeps
    /// its look. A screen that returns true is drawn at <see cref="MarkupScale"/> times <see cref="DesignScale"/>, and its
    /// <c>Left</c> and <c>Top</c> are read as design pixels (see <see cref="PlaceAtDesignScale"/>). Read when the window is built.
    /// </summary>
    protected virtual bool FollowsDesignScale => false;

    /// <summary>The envelope this screen was built from, or null for a screen built from a bare XAML document.</summary>
    protected UIScreenAsset Asset => _asset;

    /// <summary>Path of the file <see cref="Asset"/> was read from, or null when <see cref="Asset"/> is.</summary>
    protected string AssetFilePath => _assetFilePath;

    /// <summary>Builds the screen from a catalogued asset.</summary>
    /// <param name="assetFilePath">Path of the envelope file <paramref name="asset"/> was read from.</param>
    protected XamlUIScreenBase(UIScreenAsset asset, string assetFilePath)
    {
        _asset = asset ?? throw new ArgumentNullException(nameof(asset));

        if (string.IsNullOrWhiteSpace(assetFilePath))
        {
            throw new ArgumentException("A UIScreen asset file path is required to resolve its XAML file.", nameof(assetFilePath));
        }

        _assetFilePath = assetFilePath;
    }

    /// <summary>Builds the screen from a XAML document, for a screen that has no catalogued asset.</summary>
    protected XamlUIScreenBase(XamlDocumentSource source, string themeName = null)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _themeName = themeName;
    }

    /// <summary>
    /// Builds the screen from a catalogued asset, acquired through <paramref name="assetContentManager"/>
    /// and held for the screen's lifetime (ADR-0037, ADR-0038). The screen must be disposed to give the
    /// hold back; <see cref="Dispose"/> does that.
    /// </summary>
    /// <param name="assetIdOrName">
    /// The screen asset's id, resolved by <paramref name="assetContentManager"/>, or -- when it does not parse as
    /// a <see cref="Guid"/> -- its name in <see cref="AssetCatalog"/>. Mirrors the resolution
    /// <see cref="CasaEngine.Framework.UI.Backend.MonoGame.Assets.CasaUIAssetProvider"/> already applies to
    /// image sources (ADR-0038).
    /// </param>
    /// <exception cref="InvalidOperationException">No screen asset of that id or name can be resolved.</exception>
    protected XamlUIScreenBase(AssetContentManager assetContentManager, string assetIdOrName)
        : this(assetContentManager, assetIdOrName, readFromProjectFile: false)
    {
    }

    // A name read from a file of the project is not a lookup by game code (AssetCatalog.ReportNameLookups).
    private protected XamlUIScreenBase(AssetContentManager assetContentManager, string assetIdOrName, bool readFromProjectFile)
    {
        _assetHandle = AcquireScreenAsset(assetContentManager, assetIdOrName, out _assetFilePath, readFromProjectFile);
        _asset = _assetHandle.Asset;
    }

    /// <summary>
    /// Acquires a screen envelope by id or name, the way the asset-manager constructor does, and gives the full path
    /// of its file (the base its XAML file is resolved from).
    /// </summary>
    /// <exception cref="InvalidOperationException">No screen asset of that id or name can be resolved.</exception>
    internal static AssetHandle<UIScreenAsset> AcquireScreenAsset(
        AssetContentManager assetContentManager, string assetIdOrName, out string assetFilePath, bool readFromProjectFile)
    {
        ArgumentNullException.ThrowIfNull(assetContentManager);

        if (string.IsNullOrWhiteSpace(assetIdOrName))
        {
            throw new ArgumentException("A UIScreen asset id or name is required.", nameof(assetIdOrName));
        }

        // An id is resolved by the asset manager itself (its runtime context: the project's catalogue in a game),
        // so a manager given its own catalogue -- a test's -- needs nothing from the global one. Only a name is
        // looked up in the catalogue, the manager having no lookup by name.
        if (!Guid.TryParse(assetIdOrName, out var assetId))
        {
            var assetInfo = (readFromProjectFile ? AssetCatalog.Find(assetIdOrName) : AssetCatalog.Get(assetIdOrName))
                ?? throw new InvalidOperationException($"No screen asset '{assetIdOrName}' is registered in this project.");
            assetId = assetInfo.Id;
        }

        var handle = assetContentManager.Acquire<UIScreenAsset>(assetId);
        assetFilePath = assetContentManager.ResolveAssetFullPath(handle.Asset.FileName);
        return handle;
    }

    /// <summary>
    /// Loads the XAML and hands the window to <see cref="OnWindowLoaded"/>. This is the whole of the screen's
    /// construction, and the seam a test drives instead of <see cref="OnInitialize"/>.
    /// </summary>
    /// <exception cref="XamlLoaderException">The document failed to parse, validate, or attach.</exception>
    /// <exception cref="InvalidOperationException"><c>world_attachments</c> is invalid (ADR-0435).</exception>
    public MGWindow BuildWindow(MGDesktop desktop)
    {
        if (desktop == null)
        {
            throw new ArgumentNullException(nameof(desktop));
        }

        // Before the load: nothing is built then, so there is nothing to give back.
        if (_asset is { WorldAttachmentFormatErrors.Count: > 0 })
        {
            throw InvalidWorldAttachments(string.Join(" ", _asset.WorldAttachmentFormatErrors), null);
        }

        Window = LoadWindow(desktop);
        _lastScreenBounds = desktop.ValidScreenBounds;
        DesignScale = ComputeDesignScale(_lastScreenBounds, DesignResolution);
        MarkupScale = Window.Scale;
        if (FollowsDesignScale)
        {
            PlaceAtDesignScale(_lastScreenBounds);
        }
        ResolveWorldAttachments();

        OnWindowLoaded(Window);
        return Window;
    }

    /// <summary>The whole factor of <paramref name="designResolution"/> in <paramref name="bounds"/>, 1 without a resolution.</summary>
    internal static int ComputeDesignScale(Rectangle bounds, Point? designResolution)
        => designResolution is { X: > 0, Y: > 0 } design
            ? VirtualResolutionLayout.Compute(bounds.Width, bounds.Height, design.X, design.Y).Scale
            : 1;

    /// <summary>
    /// Draws the window of a screen that <see cref="FollowsDesignScale"/> at <see cref="MarkupScale"/> times
    /// <see cref="DesignScale"/>, its top left corner, read in design pixels at build, multiplied by the design scale, as a
    /// data-driven screen does (ADR-0079). Called when the window is built, before <see cref="OnWindowLoaded"/>, then
    /// whenever <see cref="DesignScale"/> changes, from the update. A screen that places its window itself overrides it.
    /// Without a design resolution (no <c>ScaleUI</c>), a window placed by alignment is left as its markup places it, as a
    /// data-driven screen is.
    /// </summary>
    /// <exception cref="InvalidOperationException">The view has a design resolution and the window is placed by alignment,
    /// which ignores the scale.</exception>
    protected virtual void PlaceAtDesignScale(Rectangle bounds)
    {
        if (Window.HasScreenPlacement)
        {
            if (DesignResolution is not { X: > 0, Y: > 0 })
            {
                return;
            }

            throw new InvalidOperationException(
                $"Screen '{GetType().Name}' follows the design scale, so its window cannot be placed by alignment: declare its Left and Top.");
        }

        if (!_hasDesignTopLeft)
        {
            _designTopLeft = Window.TopLeft;
            _hasDesignTopLeft = true;
        }

        // Written before the scale, which builds its transforms from them (as DataDrivenScreen does).
        Window.Left = _designTopLeft.X * DesignScale;
        Window.Top = _designTopLeft.Y * DesignScale;
        Window.Scale = MarkupScale * DesignScale;
        Window.ValidateWindowSizeAndPosition();
    }

    private void ResolveWorldAttachments()
    {
        if (_asset == null || _asset.WorldAttachments.Count == 0)
        {
            return;
        }

        try
        {
            _worldAttachments = UIWorldAttachmentSlot.Resolve(_asset.WorldAttachments, Window);
        }
        catch (InvalidOperationException exception)
        {
            // The load created the players of the videos, and no subclass has seen the window to dispose them.
            foreach (var video in Window.TraverseVisualTree<MGVideo>())
            {
                (video.Video as MdecVideoPlayer)?.StopSound();
                video.Dispose();
            }

            throw InvalidWorldAttachments(exception.Message, exception);
        }
    }

    private InvalidOperationException InvalidWorldAttachments(string problem, Exception innerException)
        => new($"UIScreen asset '{_assetFilePath}': {problem}", innerException);

    /// <summary>
    /// Attaches an element of <c>world_attachments</c> to a point of the world, an entity or a bone (ADR-0435). The element shows
    /// on the next frame drawn, at a constant size, and follows its anchor until it is detached, attached to something else, or
    /// the screen leaves its stack. Attaching allocates nothing.
    /// </summary>
    /// <param name="elementName">The name of the element, as <c>world_attachments</c> gives it.</param>
    /// <param name="anchor">What the element follows.</param>
    /// <exception cref="InvalidOperationException">The screen is not loaded, <c>world_attachments</c> has no such element, or the
    /// entity has no such bone. What the element was attached to is then kept.</exception>
    public UIWorldAttachment AttachToWorld(string elementName, in UIWorldAnchor anchor)
    {
        if (Window == null)
        {
            throw new InvalidOperationException($"Screen '{GetType().Name}' attached element '{elementName}' to the world before its XAML was loaded.");
        }

        foreach (var slot in _worldAttachments)
        {
            if (string.Equals(slot.Name, elementName, StringComparison.Ordinal))
            {
                AttachToWorld(slot, in anchor);
                return new UIWorldAttachment(slot);
            }
        }

        throw new InvalidOperationException(
            $"Screen '{GetType().Name}' attached element '{elementName}' to the world, which 'world_attachments' of '{SourceDescription}' does not declare.");
    }

    private void AttachToWorld(UIWorldAttachmentSlot slot, in UIWorldAnchor anchor)
    {
        try
        {
            slot.Attach(in anchor);
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException($"UIScreen '{SourceDescription}': element '{slot.Name}' cannot be attached: {exception.Message}", exception);
        }
    }

    /// <summary>Puts the attached elements at their place. Called by <see cref="ScreenStack"/> between the layout and the draw.</summary>
    internal void PlaceWorldAttachments(in Matrix viewProjection, Rectangle surface)
    {
        foreach (var slot in _worldAttachments)
        {
            slot.Place(in viewProjection, surface, SourceDescription);
        }
    }

    /// <summary>Hides the attached elements: the interface is drawn without a camera.</summary>
    internal void HideWorldAttachments()
    {
        foreach (var slot in _worldAttachments)
        {
            if (!slot.IsAttached)
            {
                continue;
            }

            slot.HideForThisFrame();
            if (!_hasWarnedOfNoCamera)
            {
                _hasWarnedOfNoCamera = true;
                Logs.WriteWarning($"UIScreen '{SourceDescription}': its elements attached to the world stay hidden, its interface is drawn without a camera.");
            }
        }
    }

    /// <summary>Ends every attachment and lets go of the entities. The elements can be attached again.</summary>
    internal void EndWorldAttachments()
    {
        foreach (var slot in _worldAttachments)
        {
            slot.End();
        }
    }

    /// <summary>True when <paramref name="element"/> is an entry of <c>world_attachments</c>, attached now or not.</summary>
    private protected bool IsWorldAttachment(MGElement element) => Array.Exists(_worldAttachments, slot => ReferenceEquals(slot.Element, element));

    /// <summary>
    /// The name of the element of <c>world_attachments</c> whose place <paramref name="root"/> animates, or null. The attachment
    /// writes that place on each frame (ADR-0435), so a screen refuses the animation.
    /// </summary>
    private protected string FindWorldAttachmentMovedBy(UIAnimation root)
    {
        foreach (var slot in _worldAttachments)
        {
            if (UIScreenAnimationReader.Animates(root, Window, slot.Element, UIBuiltInAnimationTargets.Paths.RenderTransformTranslation))
            {
                return slot.Name;
            }
        }

        return null;
    }

    /// <summary>
    /// Tells the screen the bounds of its desktop (the view's rectangle, view-local) as they are now. Calls
    /// <see cref="OnScreenBoundsChanged"/> when they differ from the ones the screen last saw, and does nothing before
    /// the window is built. <see cref="UIRoot"/> calls it every frame through <see cref="ScreenStack.NotifyScreenBounds"/>,
    /// including for screens frozen under a modal one.
    /// </summary>
    public void NotifyScreenBounds(Rectangle bounds) => NotifyScreenBounds(bounds, DesignResolution);

    /// <summary>
    /// The same, with the view's design resolution (ADR-0447), which <see cref="ScreenStack"/> passes: when
    /// <see cref="DesignScale"/> changes, a screen that <see cref="FollowsDesignScale"/> is placed again
    /// (<see cref="PlaceAtDesignScale"/>) before <see cref="OnScreenBoundsChanged"/>. Allocation-free: every frame.
    /// </summary>
    internal void NotifyScreenBounds(Rectangle bounds, Point? designResolution)
    {
        DesignResolution = designResolution;
        if (Window == null)
        {
            return;
        }

        int designScale = ComputeDesignScale(bounds, designResolution);
        bool scaleChanged = designScale != DesignScale;
        bool boundsChanged = bounds != _lastScreenBounds;
        if (!scaleChanged && !boundsChanged)
        {
            return;
        }

        _lastScreenBounds = bounds;
        DesignScale = designScale;
        if (scaleChanged && FollowsDesignScale)
        {
            PlaceAtDesignScale(bounds);
        }

        if (boundsChanged)
        {
            OnScreenBoundsChanged(bounds);
        }
    }

    /// <summary>
    /// Called when the bounds of the screen's desktop change after the window was built -- the window was resized and
    /// the view with it (ADR-0048). <see cref="OnWindowLoaded"/> saw the bounds at load time; place whatever depends
    /// on them again here. Called from the update, never from a draw.
    /// </summary>
    protected virtual void OnScreenBoundsChanged(Rectangle bounds)
    {
    }

    /// <summary>
    /// Loads the window from the document this screen was built with. A screen whose markup a project may replace
    /// (<see cref="CasaEngine.Framework.Dialogue.UI.DialogueScreen"/>) overrides it to try its replacement first.
    /// </summary>
    /// <exception cref="XamlLoaderException">The document failed to parse, validate, or attach.</exception>
    protected virtual MGWindow LoadWindow(MGDesktop desktop)
        => _asset != null
            ? UIScreenLoader.Load(desktop, _asset, _assetFilePath)
            : UIScreenLoader.Load(desktop, _source, _themeName);

    /// <summary>
    /// Called once, right after the XAML has been loaded. Look the controls up by name here, keep them in
    /// fields, and subscribe to what the screen needs.
    /// </summary>
    protected abstract void OnWindowLoaded(MGWindow window);

    /// <summary>
    /// Finds a control the XAML is expected to declare, and says precisely what is wrong when it does not.
    /// <para/>
    /// This exists because <see cref="MGWindow.TryGetElementByName{T}"/> answers false for two different
    /// mistakes -- a name that is absent, and a name that belongs to another kind of control -- and answers
    /// with a null a screen would only trip over later, far from the cause.
    /// </summary>
    /// <exception cref="InvalidOperationException">The screen is not loaded, the name is absent, or it names
    /// a control of another type.</exception>
    protected T FindControl<T>(string name) where T : MGElement
    {
        if (Window == null)
        {
            throw new InvalidOperationException($"Screen '{GetType().Name}' looked up control '{name}' before its XAML was loaded.");
        }

        if (!Window.TryGetElementByName(name, out MGElement element))
        {
            throw new InvalidOperationException(
                $"Screen '{GetType().Name}' expects a control named '{name}', which '{SourceDescription}' does not declare.");
        }

        if (element is not T typed)
        {
            throw new InvalidOperationException(
                $"Screen '{GetType().Name}' expects '{name}' to be a {typeof(T).Name}, but '{SourceDescription}' " +
                $"declares it as a {element.GetType().Name}.");
        }

        return typed;
    }

    /// <summary>What to call the XAML document in an error message.</summary>
    private string SourceDescription
        => _asset != null
            ? _assetFilePath
            : _source.FilePath ?? _source.DisplayName ?? "the screen's XAML";

    /// <inheritdoc/>
    protected override void OnInitialize(UIRoot root)
    {
        BuildWindow(root.Desktop);
    }

    /// <inheritdoc/>
    public override IEnumerable<MGWindow> GetWindows()
    {
        if (Window != null)
        {
            yield return Window;
        }
    }

    /// <summary>
    /// Takes the window's data bindings out of MGUI's registry, and gives back the hold this screen took on its
    /// envelope when it was built through the asset-manager constructor. MGUI keeps every binding in a static
    /// registry until it is removed, and a binding left there keeps its element, the window and the data context
    /// reachable after the screen is gone. A screen built from a caller-supplied asset or an embedded document holds
    /// no envelope. Idempotent, like <see cref="AssetHandle{T}.Dispose"/>.
    /// </summary>
    public virtual void Dispose()
    {
        EndWorldAttachments();
        Window?.RemoveDataBindings(IncludeChildren: true);
        _assetHandle?.Dispose();
    }
}
