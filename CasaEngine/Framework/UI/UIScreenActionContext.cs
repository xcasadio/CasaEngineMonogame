using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Framework.UserSettings;

namespace CasaEngine.Framework.UI;

/// <summary>
/// What a <see cref="DataDrivenScreen"/> asks of the game to check and run its actions (ADR-0078). These are
/// delegates so that a test can stand in for the game: a <see cref="UIRoot"/> cannot exist without a graphics device.
/// </summary>
public sealed class UIScreenActionContext
{
    /// <summary>
    /// The game, for the class an envelope names (<see cref="DataDrivenScreen.Game"/>, ADR-0480). The screen itself never reads
    /// it. Null when the host gives none.
    /// </summary>
    public CasaEngineGame Game { get; init; }

    /// <summary>True when the name or id designates a screen asset of the project.</summary>
    public required Func<string, bool> ScreenExists { get; init; }

    /// <summary>True when the file name designates a catalogued world.</summary>
    public required Func<string, bool> WorldExists { get; init; }

    /// <summary>Takes a hold on the sound asset the name or id designates. Throws when there is none.</summary>
    public required Func<string, AssetHandle<SoundAsset>> AcquireSound { get; init; }

    /// <summary>True when the screen is at the top of its stack.</summary>
    public required Func<IUIScreen, bool> IsTopScreen { get; init; }

    /// <summary>Opens the screen the name or id designates, on top of the others.</summary>
    public required Action<string> OpenScreen { get; init; }

    /// <summary>
    /// Opens the screen the name or id designates with a value by name of parameter (ADR-0474), on top of the others. Null, or
    /// <see cref="ReadScreenParameters"/> null, when the host cannot: an envelope whose <c>open_screen</c> gives parameters
    /// then fails at load.
    /// </summary>
    public Action<string, IReadOnlyDictionary<string, string>> OpenScreenWithParameters { get; init; }

    /// <summary>
    /// The parameters declared by the screen the name or id designates, one that <see cref="ScreenExists"/> knows. Only asked
    /// for a screen that is given parameters.
    /// </summary>
    public Func<string, IReadOnlyList<UIScreenParameterData>> ReadScreenParameters { get; init; }

    /// <summary>Closes the screen.</summary>
    public required Action<IUIScreen> CloseScreen { get; init; }

    /// <summary>Asks for the world the file name designates.</summary>
    public required Action<string> ChangeWorld { get; init; }

    /// <summary>Plays the sound.</summary>
    public required Action<SoundAsset> PlaySound { get; init; }

    /// <summary>Quits the game.</summary>
    public required Action Quit { get; init; }

    /// <summary>Starts the screen fade a checked <c>fade_screen</c> action describes (ADR-0081).</summary>
    public required Action<UIScreenActionData> StartFade { get; init; }

    /// <summary>
    /// True while a screen fade runs. A suspended list asks this every frame, so the host keeps one delegate for the
    /// lifetime of the context.
    /// </summary>
    public required Func<bool> IsFadeRunning { get; init; }

    /// <summary>
    /// The resolution the screen's XAML is written at, when the project scales its screens to it (ADR-0079), or null
    /// to leave the window as the XAML declares it.
    /// </summary>
    public Point? DesignResolution { get; init; }

    /// <summary>
    /// Takes a hold on the bitmap font the name or id designates, which gives its family to the UI (ADR-0079). Throws
    /// when there is none. Left null by a host that offers no fonts: an envelope that declares one then fails at load.
    /// </summary>
    public Func<string, IDisposable> AcquireFont { get; init; }

    /// <summary>
    /// True when the project reads its UI through a mapping (ADR-0080). Only that path reports a Cancel nothing
    /// consumed, so an envelope with a <c>cancel_command</c> fails at load without it.
    /// </summary>
    public bool HasUIInputMapping { get; init; }

    /// <summary>
    /// True when the UI input mapping has an entry of that name. Null means the project has no UI input mapping.
    /// </summary>
    public Func<string, bool> InputExists { get; init; }

    /// <summary>
    /// True only on the frame the named entry of the UI input mapping went from released to pressed. Null means the
    /// project has no UI input mapping.
    /// </summary>
    public Func<string, bool> WasInputPressed { get; init; }

    /// <summary>
    /// The active settings of the player (ADR-0462), or null when the project declares none: an envelope that uses one then
    /// fails at load.
    /// </summary>
    public UserSettingsService UserSettings { get; init; }

    /// <summary>
    /// True when the gamepad of that number, from 1 to 4, is connected. Null when the host reads none: an envelope that asks
    /// for one then fails at load.
    /// </summary>
    public Func<int, bool> IsGamePadConnected { get; init; }

    /// <summary>Where the screens with <c>remember_state</c> keep their state, one per game. Null refuses such a screen.</summary>
    internal ScreenMemory Memory { get; init; }
}
