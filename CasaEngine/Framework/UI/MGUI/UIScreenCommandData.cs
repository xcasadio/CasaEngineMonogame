using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.UI.MGUI;

/// <summary>What one step of a <see cref="UIScreenCommandData"/> does (ADR-0078).</summary>
public enum UIScreenActionType
{
    /// <summary>
    /// A type this engine does not know. Kept so that saving an envelope does not lose it, and refused when the
    /// screen loads.
    /// </summary>
    Unknown,

    /// <summary>Opens the screen named by <see cref="UIScreenActionData.Target"/> on top of this one.</summary>
    OpenScreen,

    /// <summary>Closes the screen that runs the action.</summary>
    CloseScreen,

    /// <summary>Loads the world file named by <see cref="UIScreenActionData.Target"/>.</summary>
    ChangeWorld,

    /// <summary>Plays the sound asset named by <see cref="UIScreenActionData.Target"/>.</summary>
    PlaySound,

    /// <summary>Quits the game.</summary>
    Quit,

    /// <summary>Starts a screen fade from the fade fields of <see cref="UIScreenActionData"/> (ADR-0081).</summary>
    FadeScreen,

    /// <summary>Holds the rest of the list until no screen fade runs (ADR-0081).</summary>
    WaitFade,

    /// <summary>
    /// Starts an animation of the element named by <see cref="UIScreenActionData.Target"/>, from the animation fields of
    /// <see cref="UIScreenActionData"/> (ADR-0334).
    /// </summary>
    Animate,

    /// <summary>Holds the rest of the list until no animation started by the screen's <see cref="Animate"/> actions is active (ADR-0334).</summary>
    WaitAnimations,

    /// <summary>
    /// Starts the animation of <see cref="UIScreenAsset.UIAnimations"/> named by <see cref="UIScreenActionData.Target"/>;
    /// the list goes on at once (ADR-0345).
    /// </summary>
    PlayAnimation,

    /// <summary>
    /// Writes the settings of the player to their file, then runs the command of the result (ADR-0463). The last action of
    /// its list.
    /// </summary>
    SaveSettings,

    /// <summary>
    /// Gives the settings of the player the values of their file, then runs the command of the result (ADR-0463). The last
    /// action of its list.
    /// </summary>
    ReloadSettings,

    /// <summary>Gives the setting of the player named by <see cref="UIScreenActionData.Target"/> its default back (ADR-0463).</summary>
    ResetSetting,
}

/// <summary>The names of <see cref="UIScreenActionType"/> in a <c>.uiscreen</c> file.</summary>
public static class UIScreenActionTypeNames
{
    public const string OpenScreen = "open_screen";
    public const string CloseScreen = "close_screen";
    public const string ChangeWorld = "change_world";
    public const string PlaySound = "play_sound";
    public const string Quit = "quit";
    public const string FadeScreen = "fade_screen";
    public const string WaitFade = "wait_fade";
    public const string Animate = "animate";
    public const string WaitAnimations = "wait_animations";
    public const string PlayAnimation = "play_animation";
    public const string SaveSettings = "save_settings";
    public const string ReloadSettings = "reload_settings";
    public const string ResetSetting = "reset_setting";

    /// <summary>The type a file name stands for, <see cref="UIScreenActionType.Unknown"/> when it stands for none.</summary>
    public static UIScreenActionType Parse(string name)
        => name switch
        {
            OpenScreen => UIScreenActionType.OpenScreen,
            CloseScreen => UIScreenActionType.CloseScreen,
            ChangeWorld => UIScreenActionType.ChangeWorld,
            PlaySound => UIScreenActionType.PlaySound,
            Quit => UIScreenActionType.Quit,
            FadeScreen => UIScreenActionType.FadeScreen,
            WaitFade => UIScreenActionType.WaitFade,
            Animate => UIScreenActionType.Animate,
            WaitAnimations => UIScreenActionType.WaitAnimations,
            PlayAnimation => UIScreenActionType.PlayAnimation,
            SaveSettings => UIScreenActionType.SaveSettings,
            ReloadSettings => UIScreenActionType.ReloadSettings,
            ResetSetting => UIScreenActionType.ResetSetting,
            _ => UIScreenActionType.Unknown,
        };

    /// <summary>The file name of <paramref name="type"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="type"/> has no name of its own.</exception>
    public static string ToName(UIScreenActionType type)
        => type switch
        {
            UIScreenActionType.OpenScreen => OpenScreen,
            UIScreenActionType.CloseScreen => CloseScreen,
            UIScreenActionType.ChangeWorld => ChangeWorld,
            UIScreenActionType.PlaySound => PlaySound,
            UIScreenActionType.Quit => Quit,
            UIScreenActionType.FadeScreen => FadeScreen,
            UIScreenActionType.WaitFade => WaitFade,
            UIScreenActionType.Animate => Animate,
            UIScreenActionType.WaitAnimations => WaitAnimations,
            UIScreenActionType.PlayAnimation => PlayAnimation,
            UIScreenActionType.SaveSettings => SaveSettings,
            UIScreenActionType.ReloadSettings => ReloadSettings,
            UIScreenActionType.ResetSetting => ResetSetting,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "This action type has no name in a file."),
        };
}

/// <summary>Which way the focus of a screen wraps at its ends (ADR-0080).</summary>
public enum UIScreenFocusWrap
{
    /// <summary>The focus stops at the ends.</summary>
    None,

    /// <summary>Up from the first element reaches the last, down from the last reaches the first.</summary>
    Vertical,

    /// <summary>Left from the first element reaches the last, right from the last reaches the first.</summary>
    Horizontal,
}

/// <summary>The names of <see cref="UIScreenFocusWrap"/> in a <c>.uiscreen</c> file.</summary>
public static class UIScreenFocusWrapNames
{
    public const string Vertical = "vertical";
    public const string Horizontal = "horizontal";

    /// <summary>Reads a file name. <see cref="UIScreenFocusWrap.None"/> has no name.</summary>
    /// <returns>False when the name stands for no way of wrapping.</returns>
    public static bool TryParse(string name, out UIScreenFocusWrap focusWrap)
    {
        switch (name)
        {
            case Vertical:
                focusWrap = UIScreenFocusWrap.Vertical;
                return true;

            case Horizontal:
                focusWrap = UIScreenFocusWrap.Horizontal;
                return true;

            default:
                focusWrap = UIScreenFocusWrap.None;
                return false;
        }
    }

    /// <summary>The file name of <paramref name="focusWrap"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="focusWrap"/> has no name of its own.</exception>
    public static string ToName(UIScreenFocusWrap focusWrap)
        => focusWrap switch
        {
            UIScreenFocusWrap.Vertical => Vertical,
            UIScreenFocusWrap.Horizontal => Horizontal,
            _ => throw new ArgumentOutOfRangeException(nameof(focusWrap), focusWrap, "This value has no name in a file."),
        };
}

/// <summary>The directions that move the focus of a screen, read through a UI input mapping (ADR-0337).</summary>
public enum UIScreenNavigationDirections
{
    /// <summary>Up, down, left and right.</summary>
    All,

    /// <summary>Up and down; left and right send nothing.</summary>
    Vertical,

    /// <summary>Left and right; up and down send nothing.</summary>
    Horizontal,
}

/// <summary>The names of <see cref="UIScreenNavigationDirections"/> in a <c>.uiscreen</c> file.</summary>
public static class UIScreenNavigationDirectionsNames
{
    public const string All = "all";
    public const string Vertical = "vertical";
    public const string Horizontal = "horizontal";

    /// <summary>Reads a file name.</summary>
    /// <returns>False when the name stands for no set of directions.</returns>
    public static bool TryParse(string name, out UIScreenNavigationDirections directions)
    {
        switch (name)
        {
            case All:
                directions = UIScreenNavigationDirections.All;
                return true;

            case Vertical:
                directions = UIScreenNavigationDirections.Vertical;
                return true;

            case Horizontal:
                directions = UIScreenNavigationDirections.Horizontal;
                return true;

            default:
                directions = UIScreenNavigationDirections.All;
                return false;
        }
    }

    /// <summary>The file name of <paramref name="directions"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="directions"/> has no name.</exception>
    public static string ToName(UIScreenNavigationDirections directions)
        => directions switch
        {
            UIScreenNavigationDirections.All => All,
            UIScreenNavigationDirections.Vertical => Vertical,
            UIScreenNavigationDirections.Horizontal => Horizontal,
            _ => throw new ArgumentOutOfRangeException(nameof(directions), directions, "This value has no name in a file."),
        };

    /// <summary>True when <paramref name="directions"/> lets the direction <paramref name="isVertical"/> describes move the focus.</summary>
    public static bool Accepts(UIScreenNavigationDirections directions, bool isVertical)
        => directions == UIScreenNavigationDirections.All
           || (directions == UIScreenNavigationDirections.Vertical) == isVertical;
}

/// <summary>One step of a <see cref="UIScreenCommandData"/>.</summary>
public sealed class UIScreenActionData
{
    public UIScreenActionType Type { get; set; }

    /// <summary>What the action applies to, empty for the types that take nothing.</summary>
    public string Target { get; set; } = string.Empty;

    /// <summary>
    /// The <see cref="Target"/> of a <see cref="UIScreenActionType.ResetSetting"/> for each value of a parameter of the screen
    /// (ADR-0474); <see cref="Target"/> then only holds the one of the default value. Null when the file writes a plain name.
    /// </summary>
    public UIScreenParameterChoiceData TargetByParameter { get; set; }

    /// <summary>
    /// The values an <see cref="UIScreenActionType.OpenScreen"/> gives to the parameters of the screen it opens, by the name
    /// of the parameter (ADR-0474). A parameter left out takes its default.
    /// </summary>
    public OrderedDictionary<string, string> Parameters { get; } = new(StringComparer.Ordinal);

    /// <summary>Where a <see cref="UIScreenActionType.FadeScreen"/> draws. Null when the file does not say.</summary>
    public ScreenEffectLayer? Layer { get; set; }

    /// <summary>
    /// The explicit order of a <see cref="UIScreenActionType.FadeScreen"/> among the screen-space layers of the view
    /// (<c>sort_order</c>, optional, ADR-0391). Null when the file does not say: the order then follows from <see cref="Layer"/>.
    /// </summary>
    public int? SortOrder { get; set; }

    /// <summary>How a <see cref="UIScreenActionType.FadeScreen"/> blends. Null when the file does not say.</summary>
    public SpriteBlendMode? BlendMode { get; set; }

    /// <summary>The overlay a <see cref="UIScreenActionType.FadeScreen"/> starts from. Null when the file does not say.</summary>
    public Color? From { get; set; }

    /// <summary>The overlay a <see cref="UIScreenActionType.FadeScreen"/> ends on. Null when the file does not say.</summary>
    public Color? To { get; set; }

    /// <summary>
    /// How long a <see cref="UIScreenActionType.FadeScreen"/> or an <see cref="UIScreenActionType.Animate"/> lasts. Null
    /// when the file does not say.
    /// </summary>
    public float? DurationSeconds { get; set; }

    /// <summary>
    /// The path of <c>UIAnimationTargets</c> an <see cref="UIScreenActionType.Animate"/> animates, such as <c>Opacity</c>
    /// (ADR-0334). Empty when the file does not say.
    /// </summary>
    public string Property { get; set; } = string.Empty;

    /// <summary>
    /// The value an <see cref="UIScreenActionType.Animate"/> starts from. Null when the file does not say: the
    /// animation then starts from the current value.
    /// </summary>
    public UIScreenAnimationValue AnimationFrom { get; set; }

    /// <summary>The value an <see cref="UIScreenActionType.Animate"/> ends on. Null when the file does not say.</summary>
    public UIScreenAnimationValue AnimationTo { get; set; }

    /// <summary>How long an <see cref="UIScreenActionType.Animate"/> waits before it starts. Null when the file does not say: no delay.</summary>
    public float? DelaySeconds { get; set; }

    /// <summary>
    /// The name of the easing of an <see cref="UIScreenActionType.Animate"/>, a name of <c>UIEasing</c>. Empty when the
    /// file does not say: <c>Linear</c>.
    /// </summary>
    public string Easing { get; set; } = string.Empty;

    /// <summary>
    /// Name of the entry of <see cref="UIScreenAsset.UICommands"/> run when a <see cref="UIScreenActionType.SaveSettings"/>
    /// or a <see cref="UIScreenActionType.ReloadSettings"/> succeeded. Empty runs nothing.
    /// </summary>
    public string SucceededCommand { get; set; } = string.Empty;

    /// <summary>The same, when it failed: the disk refused, or the file is damaged.</summary>
    public string FailedCommand { get; set; } = string.Empty;

    /// <summary>The same, when a <see cref="UIScreenActionType.ReloadSettings"/> found no file.</summary>
    public string NotFoundCommand { get; set; } = string.Empty;

    /// <summary>
    /// The JSON an <see cref="UIScreenActionType.Unknown"/> action was read from, written back as it was. Null for
    /// every other type.
    /// </summary>
    public JObject UnknownData { get; set; }
}

/// <summary>
/// A value of an <see cref="UIScreenActionType.Animate"/> as the file writes it (ADR-0334): a number, or an array of
/// numbers. What it means depends on the type of the animated path, which is only known when the screen loads: a
/// number for a <c>float</c>, <c>[x, y]</c> for a <c>Vector2</c>, <c>[r, g, b]</c> or <c>[r, g, b, a]</c> from 0 to 255
/// for a <c>Color</c>.
/// </summary>
public sealed class UIScreenAnimationValue
{
    private readonly float[] _components;

    /// <summary>A number.</summary>
    public UIScreenAnimationValue(float number)
    {
        _components = new[] { number };
        IsArray = false;
    }

    /// <summary>An array of numbers.</summary>
    public UIScreenAnimationValue(IReadOnlyList<float> components)
    {
        ArgumentNullException.ThrowIfNull(components);
        _components = new float[components.Count];
        for (int i = 0; i < _components.Length; i++)
        {
            _components[i] = components[i];
        }

        IsArray = true;
    }

    /// <summary>False for a number, true for an array of numbers.</summary>
    public bool IsArray { get; }

    /// <summary>The number, or the numbers of the array, in order.</summary>
    public IReadOnlyList<float> Components => _components;
}

/// <summary>
/// A named list of actions a button reaches through its <c>CommandName</c> (ADR-0078). The list runs in order, with no
/// conditions. It can only wait for a screen fade (ADR-0081) or for the animations of its screen (ADR-0334).
/// </summary>
public sealed class UIScreenCommandData
{
    public string Name { get; set; } = string.Empty;

    public List<UIScreenActionData> Actions { get; } = new();
}

/// <summary>Two XAML names: <see cref="Marker"/> is visible only while <see cref="Element"/> holds the focus (ADR-0082).</summary>
public sealed class UIScreenFocusMarkerData
{
    public string Element { get; set; } = string.Empty;

    public string Marker { get; set; } = string.Empty;
}

/// <summary>
/// A named animation of a screen built from its envelope alone: <see cref="Animation"/> is a document in MGUI's
/// animation format (<c>UIAnimationSerializer</c>), kept as read so that saving the envelope writes it back unchanged.
/// The screen reads it once its XAML is loaded, since only then do the elements it names exist.
/// </summary>
public sealed class UIScreenAnimationData
{
    public string Name { get; set; } = string.Empty;

    /// <summary>The animation document, null when the entry has none.</summary>
    public JObject Animation { get; set; }

    /// <summary>Name of the entry of <see cref="UIScreenAsset.UICommands"/> run when the animation completes. Empty runs nothing.</summary>
    public string CompletedCommand { get; set; } = string.Empty;
}

/// <summary>A named input of the project's UI mapping that runs a command when it is pressed.</summary>
public sealed class UIScreenInputCommandData
{
    /// <summary>Name of an entry of the project's UI <c>ButtonsMapping</c>.</summary>
    public string Input { get; set; } = string.Empty;

    /// <summary>Name of the entry of <see cref="UIScreenAsset.UICommands"/> the input runs.</summary>
    public string Command { get; set; } = string.Empty;
}
