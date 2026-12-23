using CasaEngine.Framework.UI;
using MGUI.Core.UI.XAML;

namespace CasaEngine.GameInstanceSample;

/// <summary>A modal menu written in code, which gives the keyboard back to the game when it closes.</summary>
internal abstract class MenuScreenBase : XamlUIScreenBase
{
    protected MenuScreenBase(string document, string name)
        : base(XamlDocumentSource.FromString(document, name))
    {
    }

    public override UILayer Layer => UILayer.Menu;

    public override bool IsModal => true;

    /// <summary>
    /// The screen stack takes the window off the desktop without closing it: the clicked button would keep the keyboard focus,
    /// and <c>PlayerInput</c> would read no key. Closing the window releases the focus.
    /// </summary>
    public override void Hide()
    {
        if (Window != null)
        {
            Window.CanCloseWindow = true;
            Window.IsEnabled = false;
            Window.TryCloseWindow();
        }
    }
}
