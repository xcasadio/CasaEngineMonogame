namespace CasaEngine.Framework.UI;

/// <summary>A screen that needs to know when it takes the keys of its <see cref="ScreenStack"/> (<see cref="ScreenStack.InputScreen"/>).</summary>
internal interface IInputScreenObserver
{
    /// <summary>Called when the stack changes and at each of its updates, also when nothing changed, and for a frozen screen.</summary>
    void OnInputScreenChanged(bool isInputScreen);
}
