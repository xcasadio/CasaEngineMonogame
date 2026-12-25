namespace CasaEngine.Framework.Input;

/// <summary>The devices that hold an action.</summary>
[Flags]
internal enum InputSources
{
    None = 0,
    Keyboard = 1,
    Mouse = 2,
    GamePad = 4,
    All = Keyboard | Mouse | GamePad,
}
