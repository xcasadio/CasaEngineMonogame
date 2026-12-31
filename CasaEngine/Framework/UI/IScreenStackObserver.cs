namespace CasaEngine.Framework.UI;

/// <summary>A screen that needs to know what happens to its place in its <see cref="ScreenStack"/>.</summary>
internal interface IScreenStackObserver
{
    /// <summary>Whether the screen is the one that gets <c>Submit</c> (<see cref="ScreenStack.SubmitScreen"/>). Called when the
    /// stack changes and at each of its updates, also when nothing changed, and for a frozen screen.</summary>
    void OnSubmitScreenChanged(bool isSubmitScreen);

    /// <summary>The screen was popped because its view went away (<see cref="ScreenStack.CloseView"/>).</summary>
    void OnViewClosed();
}
