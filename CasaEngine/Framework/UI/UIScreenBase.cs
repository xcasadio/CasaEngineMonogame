using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.UI;

/// <summary>
/// Convenience base class for <see cref="IUIScreen"/> implementations.
/// Subclasses implement <see cref="OnInitialize"/> to build their windows and
/// bind data; all other lifecycle methods are virtual no-ops by default.
/// </summary>
public abstract class UIScreenBase : IUIScreen, IUIScreenInputPolicy
{
    /// <inheritdoc/>
    public abstract UILayer Layer { get; }

    /// <inheritdoc/>
    public virtual bool IsModal => false;

    /// <inheritdoc/>
    public virtual bool BlocksViewsBelow => IsModal;

    /// <summary>False by default: the screen does not suspend the navigation (ADR-0449).</summary>
    public virtual bool IsNavigationSuspended => false;

    /// <summary><see cref="UIScreenNavigationDirections.All"/> by default (ADR-0449).</summary>
    public virtual UIScreenNavigationDirections NavigationDirections => UIScreenNavigationDirections.All;

    /// <summary>
    /// Whether the screen takes the keys when it is the topmost one that does (ADR-0569): true by default. False leaves the
    /// keyboard and the gamepad to the screens under it.
    /// </summary>
    public virtual bool AcceptsInput { get; set; } = true;

    /// <summary>
    /// Whether the player of the view reads no device while the screen is open, although it is not modal (ADR-0569): false by
    /// default.
    /// </summary>
    public virtual bool BlocksPlayer { get; set; }

    /// <summary>The <see cref="UIRoot"/> this screen was initialised with.</summary>
    protected UIRoot Root { get; private set; }

    private bool _initialized;

    /// <summary>
    /// Override this to build <see cref="MGWindow"/> instances, bind data sources,
    /// and set up event subscriptions. Called once on first push.
    /// </summary>
    protected abstract void OnInitialize(UIRoot root);

    // ---- IUIScreen ----

    /// <inheritdoc/>
    public void Initialize(UIRoot root)
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        Root = root;
        OnInitialize(root);
    }

    /// <inheritdoc/>
    public virtual void Show() { }

    /// <inheritdoc/>
    public virtual void Hide() { }

    /// <inheritdoc/>
    public virtual void Update(GameTime gameTime) { }

    /// <inheritdoc/>
    public abstract IEnumerable<MGWindow> GetWindows();
}
