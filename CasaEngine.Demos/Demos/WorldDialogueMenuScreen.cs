using System;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// The menu of <see cref="WorldDialogueDemo"/>: a screen written in code that declares, through
/// <see cref="IUIScreenInputPolicy"/> (ADR-0449), a vertical navigation, and the navigation suspended while it fades in. It
/// closes on the UI cancel action (<see cref="IUIScreenCancelHandler"/>, ADR-0420), which reaches it only once the fade is over.
/// Its tree lives in <c>Content/Screens/world-dialogue-menu.xaml</c>; it shows what it declares in <c>lblState</c>.
/// </summary>
internal sealed class WorldDialogueMenuScreen : XamlUIScreenBase, IUIScreenCancelHandler
{
    private const double FadeSeconds = 1.5;

    private readonly Action _requestClose;
    private MGWindow? _window;
    private MGTextBlock? _state;
    private double _fadeElapsed = FadeSeconds;
    private int _presses;
    private bool _wasSuspended = true;

    public WorldDialogueMenuScreen(Action requestClose)
        : base(DemoScreenXaml.Source("world-dialogue-menu.xaml"))
    {
        _requestClose = requestClose;
    }

    public override UILayer Layer => UILayer.Menu;

    public override bool IsModal => false;

    public override bool IsNavigationSuspended => _fadeElapsed < FadeSeconds;

    public override UIScreenNavigationDirections NavigationDirections => UIScreenNavigationDirections.Vertical;

    /// <summary>Closes the menu, as its close button does. Called only while the fade is over: the navigation is suspended before.</summary>
    public bool HandleCancel()
    {
        _requestClose();
        return true;
    }

    public override void Show()
    {
        _fadeElapsed = 0d;
        _presses = 0;
        _wasSuspended = !IsNavigationSuspended;
        Apply();
    }

    public override void Update(GameTime gameTime)
    {
        _fadeElapsed = Math.Min(FadeSeconds, _fadeElapsed + gameTime.ElapsedGameTime.TotalSeconds);
        Apply();
    }

    protected override void OnWindowLoaded(MGWindow window)
    {
        _window = window;
        _state = FindControl<MGTextBlock>("lblState");
        FindControl<MGButton>("btnFirst").AddCommandHandler((_, _) => Press());
        FindControl<MGButton>("btnSecond").AddCommandHandler((_, _) => Press());
        FindControl<MGButton>("btnClose").AddCommandHandler((_, _) => _requestClose());
        Apply();
    }

    private void Press()
    {
        _presses++;
        _wasSuspended = !IsNavigationSuspended;
        Apply();
    }

    // The text changes only when the suspension does or a button is pressed, so a frame of the fade allocates nothing for it.
    private void Apply()
    {
        if (_window == null)
        {
            return;
        }

        _window.Opacity = (float)(_fadeElapsed / FadeSeconds);
        bool suspended = IsNavigationSuspended;
        if (_state != null && suspended != _wasSuspended)
        {
            _wasSuspended = suspended;
            _state.Text = (suspended ? "Fading in: navigation suspended." : "Navigation: vertical.") + $" Presses: {_presses}";
        }
    }
}
