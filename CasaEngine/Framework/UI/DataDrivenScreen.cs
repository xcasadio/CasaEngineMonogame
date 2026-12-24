using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Framework.UserSettings;
using CasaEngine.Framework.Video;
using MGUI.Core.UI;
using MGUI.Core.UI.Animation;
using MGUI.Core.UI.Animation.Composition;
using MGUI.Core.UI.Animation.Easing;
using MGUI.Core.UI.Animation.Targets;
using MGUI.Shared.Assets;
using MGUI.Shared.Input.Keyboard;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.UI;

/// <summary>
/// A screen with no code of its own: everything it does comes from its <c>.uiscreen</c> envelope, which is what a
/// project without a gameplay DLL has (ADR-0078). Its buttons reach the commands of the envelope through their
/// <c>CommandName</c>.
/// <para/>
/// <b>Invalid data fails here, at load:</b> the checks of <see cref="OnWindowLoaded"/> throw an
/// <see cref="InvalidOperationException"/> naming the envelope. The caller that built the screen disposes it then,
/// since it never reached a stack.
/// <para/>
/// <b>A command never runs inside MGUI's input handling,</b> because an action can change the screen stack: a click
/// or a Submit is remembered and <see cref="Update"/> runs it.
/// <para/>
/// <b>Nobody owns this screen once it is pushed,</b> so <see cref="Hide"/> disposes it: it cannot be pushed again.
/// <para/>
/// <b>When the project scales its screens,</b> the XAML is written in design pixels and the window follows the integer
/// factor of the view (ADR-0079).
/// <para/>
/// <b>Navigation comes from the envelope too</b> (ADR-0080): the focus can wrap at the ends, and a Cancel nothing
/// consumed and a focus move can each run a command.
/// <para/>
/// <b>A command can wait for a screen fade</b> (ADR-0081) <b>or for the animations of its elements</b> (ADR-0334):
/// <see cref="Update"/> then goes on with its list on a later frame. Meanwhile no other command runs, and while the
/// screen is at the top <see cref="UIRoot"/> stops the navigation of the keyboard and the gamepad, which leaves a focus
/// that exists in place.
/// <para/>
/// <b>Named animations come from the envelope too</b> (<c>ui_animations</c>, ADR-0345): each is read and checked once
/// at load, <c>play_animation</c> starts one without holding the list, they advance with the time of the desktop's
/// animation clock, and the end of one can run a command, under the same rule as a click. Closing the screen stops them.
/// <para/>
/// <b>A named input can run a command</b> (<c>input_commands</c>, ADR-0345): an entry of the UI input mapping that is no
/// navigation action runs its command on its press, under the same rule as a click. <see cref="Update"/> reads the
/// inputs before the ends of animations, so a press wins over an animation that ends on the same frame.
/// <para/>
/// <b>An element can pick one option among several</b> (<c>selectors</c>, ADR-0463), a setting of the player or a state of
/// this screen: see <see cref="ScreenSelectors"/>. A command can save, reload or reset the settings of the player, and the
/// result of a save or a reload chooses the command that follows it. With <c>remember_state</c> the screen finds its focus
/// and its states again the next time it opens, see <see cref="ScreenMemory"/>.
/// <para/>
/// <b>The caller can give values to the screen</b> (<c>parameters</c>, ADR-0474), which choose what it shows, its default
/// focus, the command it opens with and the settings it is on: see <see cref="ScreenParameters"/>.
/// <para/>
/// <b>The envelope can name a class of the game</b> (<c>screen_class_name</c>, ADR-0480), derived from this one: the data keeps
/// the layout, the commands and the animations, and the class holds the rules.
/// </summary>
public class DataDrivenScreen : XamlUIScreenBase
{
    // Null only between the creation of a class by its name and Open.
    private UIScreenActionContext _context;

    // The values the caller gave, null when it gave none, then those of the screen once it is loaded (ADR-0474).
    private IReadOnlyDictionary<string, string> _givenParameters;
    private ScreenParameters _parameters;

    // Held for the screen's lifetime, so that a sound plays without a load in the middle of a menu.
    private readonly Dictionary<string, AssetHandle<SoundAsset>> _sounds = new(StringComparer.Ordinal);

    // Held for the screen's lifetime: the family of a font must stay known to the UI while the screen shows it.
    private readonly List<IDisposable> _fonts = new();

    // What may take the focus, in order of preference. Emptied once the question is settled.
    private readonly List<MGElement> _focusCandidates = new();

    // The candidate that takes the focus even from another window: the one the screen remembers, or its class chose.
    private MGElement _preferredFocus;

    // True only inside OnLoaded.
    private bool _isLoadingClass;
    private UIScreenCommandData _pendingCommand;

    // The command whose list has begun and not ended, and the action it goes on with. Outside the call that runs it,
    // this is a list waiting for a fade.
    private UIScreenCommandData _runningCommand;
    private int _nextActionIndex;

    // The command a save or a reload of the settings chose by its result, null once it begins (ADR-0463).
    private UIScreenCommandData _resultCommand;

    // Set when a list begins, until its class is told (see OnCommand): a list that waits goes on without telling it again.
    private bool _isCommandBeginning;

    // True only inside the call that runs actions: a Hide outside it, a wait included, disposes at once.
    private bool _isRunningCommand;
    private bool _wasHiddenByItsCommand;

    // The entries of ui_commands the envelope names, null when it names none.
    private UIScreenCommandData _cancelCommand;
    private UIScreenCommandData _moveCommand;
    private UIScreenCommandData _onOpenCommand;

    private bool _isFocusWrapPending;

    // The ends the focus wrap joined, null before that.
    private MGElement _firstWrapped;
    private MGElement _lastWrapped;

    // The Video elements of the window, collected at load and disposed with the screen: each holds a player that owns
    // a texture and an open file.
    private readonly List<MGVideo> _videos = new();

    // Set when the screen leaves its stack (Hide): its videos no longer play, whatever disposes them later.
    private bool _hasLeftTheStack;

    // The animation of each animate action, built at load and started each time the action runs (ADR-0334).
    private readonly Dictionary<UIScreenActionData, (MGElement Element, UIAnimation Animation)> _animationsByAction = new();

    // The same animations, for the wait to look at without enumerating a dictionary.
    private readonly List<UIAnimation> _animations = new();
    // Set by the first Update, which reads no input command (see ReadInputCommands).
    private bool _hasReadInputs;

    // The pairs of focus_markers, resolved at load: element, then marker.
    private readonly List<(MGElement Element, MGElement Marker)> _focusMarkers = new();

    // The focus the markers last showed, and whether they were last hidden for a wait (ADR-0335).
    private MGElement _markedFocus;
    private bool _areMarkersHiddenForAWait;

    // Where the focus was at the last Update, whichever window held it.
    private MGElement _lastFocused;

    // The last named element of this window that held the focus. Followed only when the screen remembers its state.
    private string _lastOwnFocus;

    // What this screen left the last time it closed, null without remember_state or the first time (ADR-0463).
    private ScreenMemory.Entry _remembered;

    // Set on the frame the default focus is asked for: MGUI applies it on the next one, and that change is no move.
    private bool _isDefaultFocusArriving;

    // Where the XAML puts the window, in design pixels. The window's own Left and Top hold the scaled position.
    private Point _designTopLeft;

    // The animations of ui_animations by name, read once at load and kept for the screen's lifetime: playing one again
    // starts the same instance over, which raises no Cancelled.
    private readonly Dictionary<string, ScreenAnimation> _namedAnimations = new(StringComparer.Ordinal);

    // The animations that have a completed command, in declaration order, so Update walks them without an enumerator.
    private readonly List<ScreenAnimation> _completingAnimations = new();

    // The pairs of input_commands, resolved at load: entry of the UI input mapping, then the command it runs.
    private string[] _inputNames = Array.Empty<string>();
    private UIScreenCommandData[] _inputCommands = Array.Empty<UIScreenCommandData>();

    // Null when the envelope declares none.
    private ScreenSelectors _selectors;

    // Null when the envelope declares none.
    private ScreenInputBindingRows _bindingRows;

    /// <summary>
    /// For the class an envelope names in <c>screen_class_name</c> (ADR-0480), which needs a public constructor without
    /// parameters. The engine gives the envelope next: nothing of the screen can be used in a constructor.
    /// </summary>
    protected DataDrivenScreen()
    {
    }

    /// <summary>Builds the screen from a catalogued asset, held for the screen's lifetime.</summary>
    /// <exception cref="InvalidOperationException">No screen asset of that id or name can be resolved.</exception>
    public DataDrivenScreen(AssetContentManager assetContentManager, string assetIdOrName, UIScreenActionContext context)
        : this(assetContentManager, assetIdOrName, context, null)
    {
    }

    /// <summary>Builds the screen from a catalogued asset, held for the screen's lifetime, with values for its parameters.</summary>
    /// <param name="assetContentManager">What holds the envelope.</param>
    /// <param name="assetIdOrName">Id or catalogue name of the screen.</param>
    /// <param name="context">What the screen asks of the game.</param>
    /// <param name="parameters">A value by name of parameter (ADR-0474). One left out takes its default; null gives none.</param>
    /// <exception cref="InvalidOperationException">No screen asset of that id or name can be resolved.</exception>
    public DataDrivenScreen(
        AssetContentManager assetContentManager, string assetIdOrName, UIScreenActionContext context, IReadOnlyDictionary<string, string> parameters)
        : base(assetContentManager, assetIdOrName)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _givenParameters = parameters;
    }

    /// <summary>Builds the screen from an envelope the caller read.</summary>
    /// <param name="asset">The envelope.</param>
    /// <param name="assetFilePath">Path of the file <paramref name="asset"/> was read from.</param>
    /// <param name="context">What the screen asks of the game.</param>
    public DataDrivenScreen(UIScreenAsset asset, string assetFilePath, UIScreenActionContext context)
        : this(asset, assetFilePath, context, null)
    {
    }

    /// <summary>Builds the screen from an envelope the caller read, with values for its parameters.</summary>
    /// <param name="asset">The envelope.</param>
    /// <param name="assetFilePath">Path of the file <paramref name="asset"/> was read from.</param>
    /// <param name="context">What the screen asks of the game.</param>
    /// <param name="parameters">A value by name of parameter (ADR-0474). One left out takes its default; null gives none.</param>
    public DataDrivenScreen(UIScreenAsset asset, string assetFilePath, UIScreenActionContext context, IReadOnlyDictionary<string, string> parameters)
        : base(asset, assetFilePath)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _givenParameters = parameters;
    }

    /// <summary>
    /// Creates the screen of a catalogued asset, held for its lifetime: an instance of the class its <c>screen_class_name</c>
    /// names, or a plain <see cref="DataDrivenScreen"/> (ADR-0480).
    /// </summary>
    /// <param name="parameters">A value by name of parameter (ADR-0474), or null.</param>
    /// <exception cref="InvalidOperationException">No screen asset of that id or name can be resolved.</exception>
    /// <exception cref="ScriptTypeResolutionException">The class does not exist, cannot be created, or is no <see cref="DataDrivenScreen"/>.</exception>
    internal static DataDrivenScreen Create(
        AssetContentManager assetContentManager, string assetIdOrName, UIScreenActionContext context, IReadOnlyDictionary<string, string> parameters)
    {
        ArgumentNullException.ThrowIfNull(context);

        var handle = AcquireScreenAsset(assetContentManager, assetIdOrName, out string assetFilePath);
        try
        {
            var screen = CreateInstance(handle.Asset);
            screen.GiveAsset(handle, assetFilePath);
            screen._context = context;
            screen._givenParameters = parameters;
            return screen;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    private static DataDrivenScreen CreateInstance(UIScreenAsset asset)
    {
        if (string.IsNullOrWhiteSpace(asset.ScreenClassName))
        {
            return new DataDrivenScreen();
        }

        // Null only inside the tolerance of the editor preview of a world, where a missing script is a warning: a screen
        // without its class would be another screen.
        return ElementFactory.CreateScriptObject<DataDrivenScreen>(asset.ScreenClassName, UIScreenAsset.ScreenClassNameKey, asset)
            ?? throw new InvalidOperationException(
                $"UIScreen asset '{asset.FileName}': its class '{asset.ScreenClassName}' cannot be created.");
    }

    /// <inheritdoc/>
    public override UILayer Layer => IsModal ? UILayer.Modal : UILayer.Menu;

    /// <inheritdoc/>
    public override bool IsModal => Asset is { IsModal: true };

    /// <summary>The directions that move the focus while this screen is at the top (ADR-0337).</summary>
    public UIScreenNavigationDirections NavigationDirections => Asset.NavigationDirections;

    /// <summary>
    /// True while a list of actions waits for a screen fade or for the screen's animations, frozen under a modal screen
    /// or not. See <see cref="ScreenStack.IsNavigationSuspended"/> (ADR-0081, ADR-0334). Also while the command of a result
    /// waits for the next frame, see <see cref="Update"/>, and while two rows of <c>input_binding_rows</c> play their exchange
    /// (ADR-0464).
    /// </summary>
    public bool IsCommandSuspended => _runningCommand != null || _resultCommand != null || _bindingRows is { IsExchanging: true };

    /// <summary>True while a selector of this screen holds the focus. See <see cref="ScreenStack.IsHorizontalCaptured"/>.</summary>
    internal bool IsSelectorFocused => _selectors != null && _selectors.IsOn(Window.Desktop.FocusedKeyboardHandler);

    /// <summary>Moves the option of the focused selector, by -1 for left or 1 for right.</summary>
    internal void StepFocusedSelector(int direction) => _selectors?.Step(Window.Desktop.FocusedKeyboardHandler, direction);

    /// <summary>
    /// Holds the fonts of the envelope, then loads the window. <see cref="OnWindowLoaded"/> would be too late: a text
    /// element resolves its family while the XAML loads, and one nobody holds falls back to the default font for good.
    /// </summary>
    /// <exception cref="InvalidOperationException">A font cannot be held, or the screen has no envelope.</exception>
    protected sealed override MGWindow LoadWindow(MGDesktop desktop)
    {
        if (_context == null)
        {
            throw new InvalidOperationException(
                $"Screen '{GetType().FullName}' has no envelope: name this class in the '{UIScreenAsset.ScreenClassNameKey}' of a .uiscreen and open that screen.");
        }

        HoldFonts();

        // A Video element creates its player while the XAML is built. If a later element fails, OnWindowLoaded never
        // runs and nothing collects those players: the scope lets this load dispose them.
        if (desktop.Resources.AssetProvider is not IUIVideoCreationScope scope)
        {
            return base.LoadWindow(desktop);
        }

        var created = new List<IUIVideo>();
        scope.BeginVideoCreationScope(created);
        try
        {
            return base.LoadWindow(desktop);
        }
        catch
        {
            foreach (var video in created)
            {
                video.Dispose();
            }

            throw;
        }
        finally
        {
            scope.EndVideoCreationScope();
        }
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">The envelope is invalid.</exception>
    protected sealed override void OnWindowLoaded(MGWindow window)
    {
        // First, so that any failure below still lets Dispose release the players the XAML load created.
        CollectVideos(window);

        if (Asset.CommandFormatErrors.Count > 0)
        {
            throw InvalidEnvelope(string.Join(" ", Asset.CommandFormatErrors));
        }

        ReadParameters(window);
        ReadAnimations(window);
        RegisterCommands(window);
        ResolveNavigationCommands();
        ResolveInputCommands();
        FindMemory();
        CollectFocusCandidates(window);
        CheckButtons(window);
        CheckVideos();
        ResolveFocusMarkers(window);
        ReadSelectors(window);
        ReadInputBindingRows(window);
        PrepareDesignScale(window);
        _isFocusWrapPending = Asset.FocusWrap != UIScreenFocusWrap.None;
        TellTheClassItIsLoaded();
        StartOnOpenCommand();
    }

    private void TellTheClassItIsLoaded()
    {
        _isLoadingClass = true;
        try
        {
            OnLoaded();
        }
        finally
        {
            _isLoadingClass = false;
        }
    }

    // ---- For the class an envelope names (ADR-0480) ----

    /// <summary>The game: its services, its inputs, its worlds. Null when the host of the screen gives none, as in a test.</summary>
    protected CasaEngineGame Game => _context?.Game;

    /// <summary>
    /// Called once, when the envelope is checked and the window built, before the <c>on_open_command</c> and the first frame.
    /// The screen is not on its stack yet. Look the controls up here with <see cref="XamlUIScreenBase.FindControl{T}"/>. Does
    /// nothing by default.
    /// </summary>
    protected virtual void OnLoaded()
    {
    }

    /// <summary>
    /// Called each time a command of the envelope begins, before its actions, whatever started it. A command without actions is a
    /// signal to this class. Not called again when the list goes on after a wait. Does nothing by default.
    /// </summary>
    /// <param name="name">The name of the command in <c>ui_commands</c>.</param>
    protected virtual void OnCommand(string name)
    {
    }

    /// <summary>The value the screen was opened with for this parameter, or its default (ADR-0474).</summary>
    /// <exception cref="InvalidOperationException">The envelope does not declare the parameter, or the screen is not loaded.</exception>
    protected string GetParameter(string name)
    {
        RequireLoaded();
        try
        {
            return _parameters.ValueOf(name);
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException($"UIScreen asset '{AssetFilePath}': {exception.Message}", exception);
        }
    }

    /// <summary>
    /// Chooses the element that takes the focus when the screen opens, before the one the screen remembers and its
    /// <c>default_focus</c>. These stay the next choices while the element cannot take the focus.
    /// </summary>
    /// <exception cref="InvalidOperationException">Called outside <see cref="OnLoaded"/>, or the element is missing or cannot take the focus.</exception>
    protected void SetDefaultFocus(string elementName)
    {
        if (!_isLoadingClass)
        {
            throw new InvalidOperationException($"Screen '{GetType().Name}' can choose its default focus only in {nameof(OnLoaded)}.");
        }

        var element = FindControl<MGElement>(elementName);
        if (!element.CanHandleKeyboardInput)
        {
            throw new InvalidOperationException(
                $"Screen '{GetType().Name}' chooses the default focus '{elementName}', a {element.GetType().Name} that cannot take the focus.");
        }

        _preferredFocus = element;
        _focusCandidates.Insert(0, element);
    }

    /// <summary>
    /// Asks for a command of the envelope under the rule of a click: it begins at the next <see cref="Update"/> of this class.
    /// </summary>
    /// <returns>False when the screen takes no input: it is not at the top, a command runs or waits, or another one is already asked for.</returns>
    /// <exception cref="InvalidOperationException">The envelope does not declare the command, or the screen is not loaded.</exception>
    protected bool TryRunCommand(string name)
    {
        RequireLoaded();
        var command = DeclaredCommand(name)
            ?? throw InvalidEnvelope($"The class of the screen runs command '{name}', which 'ui_commands' does not declare.");

        if (_pendingCommand != null || !AcceptsInput())
        {
            return false;
        }

        _pendingCommand = command;
        return true;
    }

    /// <summary>
    /// Plays an animation of <c>ui_animations</c>, from its beginning when it already plays. It is no command: it blocks no input,
    /// and animations of different elements or properties play together. Its <c>completed_command</c> runs at its end as after a
    /// <c>play_animation</c>. Does nothing once the screen has closed.
    /// </summary>
    /// <exception cref="InvalidOperationException">The envelope does not declare the animation, or the screen is not loaded.</exception>
    protected void PlayAnimation(string name)
    {
        var animation = RequireAnimation(name);
        if (!_hasLeftTheStack)
        {
            animation.Play(Window);
        }
    }

    /// <summary>
    /// Stops an animation of <c>ui_animations</c>, which can play again. The properties go back to the values they had before it,
    /// and its <c>completed_command</c> does not run. Does nothing when the animation does not play.
    /// </summary>
    /// <exception cref="InvalidOperationException">The envelope does not declare the animation, or the screen is not loaded.</exception>
    protected void StopAnimation(string name) => RequireAnimation(name)?.Cancel();

    private ScreenAnimation RequireAnimation(string name)
    {
        RequireLoaded();

        // Closing empties the names: the calls that come later are no fault of the data.
        return _namedAnimations.TryGetValue(name, out var animation) || _hasLeftTheStack
            ? animation
            : throw InvalidEnvelope($"The class of the screen names animation '{name}', which 'ui_animations' does not declare.");
    }

    private void RequireLoaded()
    {
        if (_parameters == null)
        {
            throw new InvalidOperationException($"Screen '{GetType().Name}' is used before {nameof(OnLoaded)}.");
        }
    }

    /// <inheritdoc/>
    protected override void OnScreenBoundsChanged(Rectangle bounds) => ApplyDesignScale(bounds);

    /// <summary>
    /// Gives the default focus, sets the wrap up, and runs the command a click, a Submit, a Cancel, a focus move, the
    /// press of a named input or the end of an animation left, or goes on with the one waiting for a fade. A move is
    /// looked at first: the default focus it must not count is only asked for afterwards. The inputs are read before
    /// the ends of animations: both reach this frame, as the desktop raises the end while it updates, and the first one
    /// <see cref="Remember"/> keeps wins.
    /// <para/>
    /// The command of the result of a save or a reload runs on the same frame as that one. If it saves or reloads too, the
    /// command of its own result waits for the next frame: a screen that retries for ever does not freeze the game.
    /// </summary>
    public override void Update(GameTime gameTime)
    {
        KeepModalWindowInFront();
        WatchFocusMove();
        ApplyDefaultFocus();
        ApplyFocusWrap();

        // Before the markers, which an exchange that begins or ends hides or shows on this frame.
        UpdateInputBindingRows();
        ShowFocusMarkers();
        _selectors?.ApplyClick();
        ReadInputCommands();
        TakeAnimationCompletions();

        if (!TryBegin(ref _resultCommand))
        {
            TryBegin(ref _pendingCommand);
        }

        if (_runningCommand != null)
        {
            RunCommand();

            if (TryBegin(ref _resultCommand))
            {
                RunCommand();
            }

            // Again, so that a wait that began or ended in this list shows on this frame, not on the next one. Only for
            // that: an action that moved the focus leaves the markers as they were until the next frame (ADR-0082).
            ShowFocusMarkers(onlyWhenTheWaitChanged: true);
        }
    }

    /// <summary>
    /// Tells the screen a Cancel reached it with nothing having consumed it. It then runs the <c>cancel_command</c> of
    /// its envelope on its next <see cref="Update"/>, under the same rule as a click. While a row of
    /// <c>input_binding_rows</c> is taken, it releases that row instead (ADR-0464).
    /// </summary>
    public void ReportCancel()
    {
        if (_bindingRows is { IsHolding: true })
        {
            _bindingRows.RememberCancel();
            return;
        }

        if (_cancelCommand != null)
        {
            Remember(_cancelCommand);
        }
    }

    /// <summary>
    /// Skips the videos of the screen that are playing and can be skipped. <see cref="UIRoot"/> asks this of the screen
    /// at the top when a Submit or a Cancel is pressed.
    /// </summary>
    /// <returns>True when at least one video was skipped.</returns>
    public bool SkipVideos()
    {
        bool isSkipped = false;

        for (int i = 0; i < _videos.Count; i++)
        {
            if (_videos[i].Skip())
            {
                isSkipped = true;

                // The host owns the sound of a video (ADR-0039): a skipped video must not go on playing it. The element
                // keeps its player, so the property is read here, after the skip.
                (_videos[i].Video as MdecVideoPlayer)?.StopSound();
            }
        }

        return isSkipped;
    }

    /// <summary>How many <c>Video</c> elements the window holds.</summary>
    internal int VideoCount => _videos.Count;

    /// <summary>
    /// True while a video of the screen is still playing: it has neither ended nor been skipped. A video whose source
    /// the game could not resolve does not play, so it does not hold the <c>PlayVideo</c> cutscene action back.
    /// </summary>
    internal bool IsAnyVideoPlaying
    {
        get
        {
            if (_hasLeftTheStack)
            {
                return false;
            }

            for (int i = 0; i < _videos.Count; i++)
            {
                if (_videos[i].IsPlaying)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Disposes the screen, or leaves that to the end of the command when one of its actions closed it: the actions
    /// after the closing one still need the sounds.
    /// </summary>
    public override void Hide()
    {
        // Before the window closes, which gives the focus away. Once: a second Hide has nothing left to read.
        if (!_hasLeftTheStack)
        {
            KeepMemory();
        }

        _hasLeftTheStack = true;
        _selectors?.Detach();
        _bindingRows?.Detach();
        StopAnimations();
        CloseWindow();

        if (_isRunningCommand)
        {
            _wasHiddenByItsCommand = true;
            return;
        }

        Dispose();
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        _runningCommand = null;
        _resultCommand = null;
        _selectors?.Detach();
        _bindingRows?.Detach();
        StopAnimations();
        _namedAnimations.Clear();
        _completingAnimations.Clear();

        foreach (var sound in _sounds.Values)
        {
            sound.Dispose();
        }

        _sounds.Clear();

        for (int i = 0; i < _fonts.Count; i++)
        {
            _fonts[i].Dispose();
        }

        _fonts.Clear();
        for (int i = 0; i < _animations.Count; i++)
        {
            _animations[i].Cancel();
        }

        _animations.Clear();
        _animationsByAction.Clear();
        _focusMarkers.Clear();
        _markedFocus = null;
        _lastFocused = null;
        _hasLeftTheStack = true;

        for (int i = 0; i < _videos.Count; i++)
        {
            // Stopped before the element disposes the player, which stops it too: the element drops its reference then.
            (_videos[i].Video as MdecVideoPlayer)?.StopSound();
            _videos[i].Dispose();
        }

        _videos.Clear();
        base.Dispose();
    }

    private void HoldFonts()
    {
        for (int i = 0; i < Asset.Fonts.Count; i++)
        {
            string font = Asset.Fonts[i];

            if (_context.AcquireFont == null)
            {
                throw InvalidEnvelope($"'fonts' names '{font}', but this host offers no fonts.");
            }

            try
            {
                _fonts.Add(_context.AcquireFont(font));
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException($"UIScreen asset '{AssetFilePath}': font '{font}' cannot be loaded.", exception);
            }
        }
    }

    /// <summary>First, because the other fields depend on it. The markers are set here, before anything of the screen runs.</summary>
    private void ReadParameters(MGWindow window)
    {
        try
        {
            _parameters = ScreenParameters.Read(Asset, _givenParameters);
            _parameters.ShowMarkers(Asset, window);
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException($"UIScreen asset '{AssetFilePath}': {exception.Message}", exception);
        }
    }

    /// <summary>Every text a field can have, see <see cref="ScreenParameters.TextsOf"/>.</summary>
    private List<(string Value, string Text, bool IsCurrent)> TextsOf(string field, string text, UIScreenParameterChoiceData choice)
    {
        try
        {
            return _parameters.TextsOf(field, text, choice);
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException($"UIScreen asset '{AssetFilePath}': {exception.Message}", exception);
        }
    }

    /// <summary>
    /// Before the commands, whose <c>play_animation</c> actions name these animations. Each document is read once, on
    /// the window, whose elements exist only once the XAML is loaded.
    /// </summary>
    private void ReadAnimations(MGWindow window)
    {
        foreach (var data in Asset.UIAnimations)
        {
            if (string.IsNullOrWhiteSpace(data.Name))
            {
                throw InvalidEnvelope("An animation in 'ui_animations' has no name.");
            }

            if (_namedAnimations.ContainsKey(data.Name))
            {
                throw InvalidEnvelope($"Animation '{data.Name}' is declared twice.");
            }

            UIScreenCommandData completedCommand = null;
            if (!string.IsNullOrWhiteSpace(data.CompletedCommand))
            {
                completedCommand = DeclaredCommand(data.CompletedCommand) ?? throw InvalidEnvelope(
                    $"Animation '{data.Name}' names completed command '{data.CompletedCommand}', which 'ui_commands' does not declare.");
            }

            UIAnimation root;
            try
            {
                root = UIScreenAnimationReader.Read(data, window);
            }
            catch (InvalidOperationException exception)
            {
                throw new InvalidOperationException($"UIScreen asset '{AssetFilePath}': {exception.Message}", exception);
            }

            if (FindWorldAttachmentMovedBy(root) is { } attached)
            {
                throw InvalidEnvelope($"Animation '{data.Name}' moves element '{attached}', which is attached to the world ('world_attachments'): animate a child of it.");
            }

            var animation = new ScreenAnimation(root, completedCommand);
            _namedAnimations.Add(data.Name, animation);

            if (completedCommand != null)
            {
                _completingAnimations.Add(animation);
            }
        }
    }

    /// <summary>The entry of <c>ui_commands</c> of that name, null when there is none.</summary>
    private UIScreenCommandData DeclaredCommand(string name)
    {
        foreach (var command in Asset.UICommands)
        {
            if (command.Name == name)
            {
                return command;
            }
        }

        return null;
    }

    /// <summary>
    /// Cancels the animations still running and lets go of their completion, without waiting for MGUI:
    /// <see cref="ScreenStack"/> takes the window off the desktop's list directly, which does not promise MGUI cancels
    /// them. A cancelled animation runs no command.
    /// </summary>
    private void StopAnimations()
    {
        foreach (var animation in _namedAnimations.Values)
        {
            animation.Stop();
        }
    }

    private void RegisterCommands(MGWindow window)
    {
        var resources = window.GetResources();

        foreach (var command in Asset.UICommands)
        {
            if (string.IsNullOrWhiteSpace(command.Name))
            {
                throw InvalidEnvelope("A command in 'ui_commands' has no name.");
            }

            if (resources.Commands.ContainsKey(command.Name))
            {
                throw InvalidEnvelope($"Command '{command.Name}' is declared twice.");
            }

            foreach (var action in command.Actions)
            {
                PrepareAction(window, command, action);
            }

            CheckSettingsResult(command);
            CheckWaits(command);
            resources.AddCommand(command.Name, _ => Remember(command));
        }
    }

    private void ResolveNavigationCommands()
    {
        _cancelCommand = FindCommand("cancel_command", Asset.CancelCommand);
        _moveCommand = FindCommand("move_command", Asset.MoveCommand);

        if (_cancelCommand != null && !_context.HasUIInputMapping)
        {
            throw InvalidEnvelope("'cancel_command' needs a project with a UIInputMapping: nothing else reports a Cancel.");
        }

        if (Asset.NavigationDirections != UIScreenNavigationDirections.All && !_context.HasUIInputMapping)
        {
            throw InvalidEnvelope("'navigation_directions' needs a project with a UIInputMapping: only its reader leaves a direction out.");
        }

        foreach (var (_, name, isCurrent) in TextsOf("'on_open_command'", Asset.OnOpenCommand, Asset.OnOpenCommandByParameter))
        {
            var command = FindCommand("on_open_command", name);
            CheckOnOpenCommand(command);

            if (isCurrent)
            {
                _onOpenCommand = command;
            }
        }
    }

    /// <summary>
    /// Checks <c>input_commands</c> and resolves each pair once. An entry of the UI input mapping that names a navigation
    /// action is refused: <see cref="UINavigationInput"/> already reads it, and one press must not do two things.
    /// </summary>
    private void ResolveInputCommands()
    {
        var inputCommands = Asset.InputCommands;
        if (inputCommands.Count == 0)
        {
            return;
        }

        if (_context.InputExists == null || _context.WasInputPressed == null)
        {
            throw InvalidEnvelope("'input_commands' needs a project with a UIInputMapping: nothing else reads a named input.");
        }

        var names = new string[inputCommands.Count];
        var commands = new UIScreenCommandData[inputCommands.Count];

        for (int i = 0; i < inputCommands.Count; i++)
        {
            var pair = inputCommands[i];

            if (string.IsNullOrWhiteSpace(pair.Input))
            {
                throw InvalidEnvelope($"input_commands[{i}] names no input.");
            }

            if (UINavigationInput.IsNavigationEntryName(pair.Input))
            {
                throw InvalidEnvelope(
                    $"'input_commands' names input '{pair.Input}', a navigation action of the UI: navigation actions cannot run an input command.");
            }

            if (!_context.InputExists(pair.Input))
            {
                throw InvalidEnvelope($"'input_commands' names input '{pair.Input}', which the UI input mapping does not declare.");
            }

            if (string.IsNullOrWhiteSpace(pair.Command))
            {
                throw InvalidEnvelope($"'input_commands' gives input '{pair.Input}' no command.");
            }

            names[i] = pair.Input;
            commands[i] = DeclaredCommand(pair.Command) ?? throw InvalidEnvelope(
                $"'input_commands' gives input '{pair.Input}' command '{pair.Command}', which 'ui_commands' does not declare.");
        }

        _inputNames = names;
        _inputCommands = commands;
    }

    /// <summary>
    /// Hands the command of each named input pressed on this frame to <see cref="Remember"/>. Not on the screen's first
    /// <see cref="Update"/>: a screen opened by a command gets it on the frame that command ran, and the press of that
    /// frame belongs to the screen that opened it. An input held since then gives nothing until it is pressed again.
    /// </summary>
    private void ReadInputCommands()
    {
        if (!_hasReadInputs)
        {
            _hasReadInputs = true;
            return;
        }

        for (int i = 0; i < _inputNames.Length; i++)
        {
            if (_context.WasInputPressed(_inputNames[i]))
            {
                Remember(_inputCommands[i]);
            }
        }
    }

    /// <summary>
    /// Hands the completed command of each animation that ended since the last update to <see cref="Remember"/>. An end
    /// is consumed whether <see cref="Remember"/> keeps it or not: it never runs later.
    /// </summary>
    private void TakeAnimationCompletions()
    {
        for (int i = 0; i < _completingAnimations.Count; i++)
        {
            if (_completingAnimations[i].TakeCompletion() is { } command)
            {
                Remember(command);
            }
        }
    }

    /// <summary>
    /// The screen is not on the stack yet when this command starts, so nothing here may change the stack or the world:
    /// what that would do has no meaning before the screen exists for the game.
    /// </summary>
    private void CheckOnOpenCommand(UIScreenCommandData command)
    {
        if (command == null)
        {
            return;
        }

        foreach (var action in command.Actions)
        {
            if (action.Type is not (UIScreenActionType.PlaySound or UIScreenActionType.FadeScreen or UIScreenActionType.WaitFade
                or UIScreenActionType.Animate or UIScreenActionType.WaitAnimations or UIScreenActionType.PlayAnimation))
            {
                throw InvalidEnvelope(
                    $"'on_open_command' names '{command.Name}', which has a '{UIScreenActionTypeNames.ToName(action.Type)}' action: only 'play_sound', 'fade_screen', 'wait_fade', 'animate', 'wait_animations' and 'play_animation' can run when a screen opens.");
            }
        }
    }

    /// <summary>
    /// Runs here and not in <see cref="Update"/> because loading is the one place every way of opening a screen goes
    /// through, so the fade runs from the frame the screen opens. No frame order asks for this on most screens: a first
    /// screen gets its first update before its first draw, and a screen opened by <c>open_screen</c> gets it on the
    /// frame it opens, inside the loop of <see cref="ScreenStack.Update"/>. For a fade it changes one case, a screen
    /// that gets no update on the frame it opens: the overlay still draws on that frame, which has no window of this
    /// screen in any case, see the limits of ADR-0082. The caller disposes the screen if an action throws.
    /// </summary>
    private void StartOnOpenCommand()
    {
        if (_onOpenCommand != null)
        {
            _runningCommand = _onOpenCommand;
            _nextActionIndex = 0;
            _isCommandBeginning = true;
            RunCommand();
        }
    }

    /// <summary>The command a field names, or null when it names none.</summary>
    private UIScreenCommandData FindCommand(string field, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        foreach (var command in Asset.UICommands)
        {
            if (command.Name == name)
            {
                return command;
            }
        }

        throw InvalidEnvelope($"'{field}' names command '{name}', which 'ui_commands' does not declare.");
    }

    /// <summary>Checks one action, and takes the hold a sound needs or builds the animation an <c>animate</c> starts.</summary>
    private void PrepareAction(MGWindow window, UIScreenCommandData command, UIScreenActionData action)
    {
        if (action.TargetByParameter != null && action.Type != UIScreenActionType.ResetSetting)
        {
            throw InvalidEnvelope(
                $"Command '{command.Name}' has a '{UIScreenActionTypeNames.ToName(action.Type)}' action whose target depends on a parameter: only the one of 'reset_setting' can.");
        }

        if (action.Parameters.Count > 0 && action.Type != UIScreenActionType.OpenScreen)
        {
            throw InvalidEnvelope(
                $"Command '{command.Name}' gives 'parameters' to '{UIScreenActionTypeNames.ToName(action.Type)}': only 'open_screen' takes them.");
        }

        switch (action.Type)
        {
            case UIScreenActionType.OpenScreen:
                RequireTarget(command, action);
                if (!_context.ScreenExists(action.Target))
                {
                    throw InvalidEnvelope($"Command '{command.Name}' opens screen '{action.Target}', which does not exist.");
                }

                CheckGivenParameters(command, action);
                break;

            case UIScreenActionType.ChangeWorld:
                RequireTarget(command, action);
                if (!_context.WorldExists(action.Target))
                {
                    throw InvalidEnvelope($"Command '{command.Name}' loads world '{action.Target}', which is not catalogued.");
                }

                break;

            case UIScreenActionType.PlaySound:
                RequireTarget(command, action);
                HoldSound(command, action.Target);
                break;

            case UIScreenActionType.CloseScreen:
            case UIScreenActionType.Quit:
            case UIScreenActionType.WaitFade:
            case UIScreenActionType.WaitAnimations:
                RefuseTarget(command, action);
                break;

            case UIScreenActionType.Animate:
                RequireTarget(command, action);
                PrepareAnimation(window, command, action);
                break;

            case UIScreenActionType.FadeScreen:
                RefuseTarget(command, action);
                CheckFade(command, action);
                break;

            case UIScreenActionType.SaveSettings:
            case UIScreenActionType.ReloadSettings:
                RefuseTarget(command, action);
                RequireSettings(command, action);
                break;

            case UIScreenActionType.ResetSetting:
                if (action.TargetByParameter == null)
                {
                    RequireTarget(command, action);
                }

                RequireSettings(command, action);
                foreach (var (_, setting, _) in TextsOf($"The target of 'reset_setting' in command '{command.Name}'", action.Target, action.TargetByParameter))
                {
                    if (!_context.UserSettings.IsDeclared(setting))
                    {
                        throw InvalidEnvelope($"Command '{command.Name}' resets setting '{setting}', which the project does not declare.");
                    }
                }

                break;

            case UIScreenActionType.PlayAnimation:
                RequireTarget(command, action);
                if (!_namedAnimations.ContainsKey(action.Target))
                {
                    throw InvalidEnvelope($"Command '{command.Name}' plays animation '{action.Target}', which 'ui_animations' does not declare.");
                }

                break;

            default:
                throw InvalidEnvelope(
                    $"Command '{command.Name}' has an action of unknown type: {action.UnknownData?.ToString(Newtonsoft.Json.Formatting.None)}.");
        }
    }

    /// <summary>
    /// Reads only the declaration of the other screen, and only when the action gives values: two screens can open each other,
    /// and the others cost nothing more.
    /// </summary>
    private void CheckGivenParameters(UIScreenCommandData command, UIScreenActionData action)
    {
        if (action.Parameters.Count == 0)
        {
            return;
        }

        if (_context.OpenScreenWithParameters == null || _context.ReadScreenParameters == null)
        {
            throw InvalidEnvelope(
                $"Command '{command.Name}' opens screen '{action.Target}' with parameters, which needs a host that opens screens with parameters.");
        }

        if (ScreenParameters.FindProblem(_context.ReadScreenParameters(action.Target), action.Parameters) is { } problem)
        {
            throw InvalidEnvelope($"Command '{command.Name}' opens screen '{action.Target}' with {problem}.");
        }
    }

    private void RequireTarget(UIScreenCommandData command, UIScreenActionData action)
    {
        if (string.IsNullOrWhiteSpace(action.Target))
        {
            throw InvalidEnvelope(
                $"Command '{command.Name}' has a '{UIScreenActionTypeNames.ToName(action.Type)}' action with no target.");
        }
    }

    private void RefuseTarget(UIScreenCommandData command, UIScreenActionData action)
    {
        if (!string.IsNullOrWhiteSpace(action.Target))
        {
            throw InvalidEnvelope(
                $"Command '{command.Name}' gives the target '{action.Target}' to '{UIScreenActionTypeNames.ToName(action.Type)}', which takes none.");
        }
    }

    private void RequireSettings(UIScreenCommandData command, UIScreenActionData action)
    {
        if (_context.UserSettings == null)
        {
            throw InvalidEnvelope(
                $"Command '{command.Name}' has a '{UIScreenActionTypeNames.ToName(action.Type)}' action, but the project declares no player settings.");
        }
    }

    /// <summary>A fade has no default: a field the file left out is an error, and the load reported any other.</summary>
    private void CheckFade(UIScreenCommandData command, UIScreenActionData action)
    {
        RequireFadeField(command, action.Layer.HasValue, "layer");
        RequireFadeField(command, action.BlendMode.HasValue, "blend_mode");
        RequireFadeField(command, action.From.HasValue, "from");
        RequireFadeField(command, action.To.HasValue, "to");
        RequireFadeField(command, action.DurationSeconds.HasValue, "duration_seconds");

        float duration = action.DurationSeconds.Value;
        if (!float.IsFinite(duration) || duration < 0f)
        {
            throw InvalidEnvelope($"Command '{command.Name}' has a 'fade_screen' action with a 'duration_seconds' of {duration}: it must be zero or more.");
        }
    }

    private void RequireFadeField(UIScreenCommandData command, bool hasValue, string field)
    {
        if (!hasValue)
        {
            throw InvalidEnvelope($"Command '{command.Name}' has a 'fade_screen' action with no '{field}'.");
        }
    }

    /// <summary>
    /// Builds the animation once (ADR-0334). The path must be registered, apply to the element and animate a
    /// <c>float</c>, a <c>Vector2</c> or a <c>Color</c>; the values must have the form of that type.
    /// </summary>
    private void PrepareAnimation(MGWindow window, UIScreenCommandData command, UIScreenActionData action)
    {
        UIEngineAnimationTargets.EnsureRegistered();

        string where = $"Command '{command.Name}' has an 'animate' action on '{action.Target}'";

        if (!window.TryGetElementByName(action.Target, out MGElement element))
        {
            throw InvalidEnvelope($"{where}, which the XAML does not declare.");
        }

        if (string.IsNullOrWhiteSpace(action.Property))
        {
            throw InvalidEnvelope($"{where} with no 'property'.");
        }

        if (!UIAnimationTargets.IsRegistered(action.Property))
        {
            throw InvalidEnvelope($"{where} with the property '{action.Property}', which is not an animation path. Known paths: {string.Join(", ", UIAnimationTargets.Paths)}.");
        }

        if (!UIAnimationTargets.IsApplicable(action.Property, element))
        {
            throw InvalidEnvelope(
                $"{where} with the property '{action.Property}', which does not apply to a {element.GetType().Name}: it animates a {UIAnimationTargets.GetOwnerType(action.Property)?.Name}.");
        }

        if (action.AnimationTo == null)
        {
            throw InvalidEnvelope($"{where} with no 'to'.");
        }

        if (action.DurationSeconds is not { } duration)
        {
            throw InvalidEnvelope($"{where} with no 'duration_seconds'.");
        }

        CheckSeconds(where, "duration_seconds", duration);
        float delay = action.DelaySeconds ?? 0f;
        CheckSeconds(where, "delay_seconds", delay);

        IUIEasingFunction easing = UIEasing.Linear;
        if (!string.IsNullOrEmpty(action.Easing) && !UIEasing.TryGet(action.Easing, out easing))
        {
            throw InvalidEnvelope($"{where} with the easing '{action.Easing}', which is unknown. Known easings: {string.Join(", ", UIEasing.Names)}.");
        }

        var valueType = UIAnimationTargets.GetValueType(action.Property);
        UIAnimation animation;

        if (valueType == typeof(float))
        {
            animation = BuildAnimation(action, easing, ReadNumber(where, "from", action.AnimationFrom), ReadNumber(where, "to", action.AnimationTo).Value);
        }
        else if (valueType == typeof(Vector2))
        {
            animation = BuildAnimation(action, easing, ReadVector2(where, "from", action.AnimationFrom), ReadVector2(where, "to", action.AnimationTo).Value);
        }
        else if (valueType == typeof(Color))
        {
            animation = BuildAnimation(action, easing, ReadColor(where, "from", action.AnimationFrom), ReadColor(where, "to", action.AnimationTo).Value);
        }
        else
        {
            throw InvalidEnvelope(
                $"{where} with the property '{action.Property}', which animates a {valueType?.Name}: only a float, a Vector2 or a Color path can be animated from a screen.");
        }

        animation.Duration = TimeSpan.FromSeconds(duration);
        animation.Delay = TimeSpan.FromSeconds(delay);

        // The element is the one the action names, not the owner of the animation: it is given when the animation starts.
        if (string.Equals(action.Property, UIBuiltInAnimationTargets.Paths.RenderTransformTranslation, StringComparison.OrdinalIgnoreCase)
            && IsWorldAttachment(element))
        {
            throw InvalidEnvelope($"{where} with the property '{action.Property}', but the element is attached to the world ('world_attachments'): animate a child of it.");
        }

        _animationsByAction.Add(action, (element, animation));
        _animations.Add(animation);
    }

    private static UIAnimation BuildAnimation<T>(UIScreenActionData action, IUIEasingFunction easing, T? from, T to)
        where T : struct
    {
        var animation = new UIPropertyAnimation<T>(action.Property) { To = to, Easing = easing };
        if (from is { } start)
        {
            animation.From = start;
        }

        return animation;
    }

    private void CheckSeconds(string where, string field, float seconds)
    {
        if (!float.IsFinite(seconds) || seconds < 0f)
        {
            throw InvalidEnvelope($"{where} with a '{field}' of {seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}: it must be zero or more.");
        }
    }

    private float? ReadNumber(string where, string field, UIScreenAnimationValue value)
    {
        if (value == null)
        {
            return null;
        }

        if (value.IsArray || !float.IsFinite(value.Components[0]))
        {
            throw InvalidEnvelope($"{where}: '{field}' must be a number for this property.");
        }

        return value.Components[0];
    }

    private Vector2? ReadVector2(string where, string field, UIScreenAnimationValue value)
    {
        if (value == null)
        {
            return null;
        }

        if (!value.IsArray || value.Components.Count != 2 || !float.IsFinite(value.Components[0]) || !float.IsFinite(value.Components[1]))
        {
            throw InvalidEnvelope($"{where}: '{field}' must be [x, y] for this property.");
        }

        return new Vector2(value.Components[0], value.Components[1]);
    }

    private Color? ReadColor(string where, string field, UIScreenAnimationValue value)
    {
        if (value == null)
        {
            return null;
        }

        bool isColor = value.IsArray && value.Components.Count is 3 or 4;
        var channels = new byte[] { 0, 0, 0, byte.MaxValue };

        for (int i = 0; isColor && i < value.Components.Count; i++)
        {
            float channel = value.Components[i];
            isColor = channel >= 0f && channel <= 255f && channel == MathF.Floor(channel);
            channels[i] = isColor ? (byte)channel : (byte)0;
        }

        if (!isColor)
        {
            throw InvalidEnvelope($"{where}: '{field}' must be [r, g, b] or [r, g, b, a], each a whole number from 0 to 255, for this property.");
        }

        return new Color(channels[0], channels[1], channels[2], channels[3]);
    }

    /// <summary>
    /// Only what surely leaves the screen running may come before a wait: a modal screen opened by the list freezes
    /// this one, and a list that closed it, changed the world or quit has nobody left to resume it. It would die with
    /// no sign. A non-modal screen would not stop it and is refused all the same: this reads the type of the action,
    /// not the screen it opens.
    /// </summary>
    private void CheckWaits(UIScreenCommandData command)
    {
        UIScreenActionData blocker = null;

        foreach (var action in command.Actions)
        {
            if (action.Type is UIScreenActionType.WaitFade or UIScreenActionType.WaitAnimations)
            {
                if (blocker != null)
                {
                    throw InvalidEnvelope(
                        $"Command '{command.Name}' has a '{UIScreenActionTypeNames.ToName(action.Type)}' after '{UIScreenActionTypeNames.ToName(blocker.Type)}': only 'play_sound', 'fade_screen', 'animate', 'play_animation' and 'reset_setting' can come before a wait.");
                }
            }
            else if (action.Type is not (UIScreenActionType.PlaySound or UIScreenActionType.FadeScreen or UIScreenActionType.Animate
                or UIScreenActionType.PlayAnimation or UIScreenActionType.ResetSetting))
            {
                blocker ??= action;
            }
        }
    }

    /// <summary>
    /// A save or a reload ends its list: what follows depends on its result, and a list has no condition. The command of the
    /// result needs the screen to be there still, so nothing before may close it, freeze it or leave the world.
    /// </summary>
    private void CheckSettingsResult(UIScreenCommandData command)
    {
        UIScreenActionData leaving = null;

        for (int i = 0; i < command.Actions.Count; i++)
        {
            var action = command.Actions[i];
            string name = UIScreenActionTypeNames.ToName(action.Type);
            bool hasResult = action.Type is UIScreenActionType.SaveSettings or UIScreenActionType.ReloadSettings;

            if (!hasResult)
            {
                if (action.Type is UIScreenActionType.OpenScreen or UIScreenActionType.CloseScreen or UIScreenActionType.ChangeWorld or UIScreenActionType.Quit)
                {
                    leaving ??= action;
                }

                continue;
            }

            if (i < command.Actions.Count - 1)
            {
                throw InvalidEnvelope($"Command '{command.Name}' has an action after '{name}', which must be the last one: its result commands go on.");
            }

            if (action.Type == UIScreenActionType.SaveSettings && action.NotFoundCommand.Length > 0)
            {
                throw InvalidEnvelope($"Command '{command.Name}' gives a 'not_found_command' to 'save_settings': only 'reload_settings' can miss its file.");
            }

            bool hasResultCommand = CheckResultCommand(command, "succeeded_command", action.SucceededCommand)
                | CheckResultCommand(command, "failed_command", action.FailedCommand)
                | CheckResultCommand(command, "not_found_command", action.NotFoundCommand);

            if (hasResultCommand && leaving != null)
            {
                throw InvalidEnvelope(
                    $"Command '{command.Name}' has a '{name}' with a result command after '{UIScreenActionTypeNames.ToName(leaving.Type)}': the screen may not be there to run it.");
            }
        }
    }

    /// <returns>False when the field names no command.</returns>
    private bool CheckResultCommand(UIScreenCommandData command, string field, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        return DeclaredCommand(name) != null
            ? true
            : throw InvalidEnvelope($"Command '{command.Name}' names '{name}' as its '{field}', which 'ui_commands' does not declare.");
    }

    private void HoldSound(UIScreenCommandData command, string target)
    {
        if (_sounds.ContainsKey(target))
        {
            return;
        }

        try
        {
            _sounds.Add(target, _context.AcquireSound(target));
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(
                $"UIScreen asset '{AssetFilePath}': command '{command.Name}' plays sound '{target}', which cannot be loaded.",
                exception);
        }
    }

    /// <summary>
    /// Without <c>default_focus</c> the candidates are the buttons, in order: which of them can take the focus is only
    /// known once the layout has run. Components are skipped because the window's close button is one.
    /// </summary>
    private void CollectFocusCandidates(MGWindow window)
    {
        // First, so it wins over the others on the frame they can all take the focus. An element that no longer can leaves
        // them the place.
        if (_remembered?.Focus is { } focus && window.TryGetElementByName(focus, out MGElement remembered) && remembered.CanHandleKeyboardInput)
        {
            _preferredFocus = remembered;
            _focusCandidates.Add(remembered);
        }

        if (!HasDefaultFocus)
        {
            _focusCandidates.AddRange(window.TraverseVisualTree<MGButton>(
                includeComponents: false, includeToolTips: false, includeContextMenus: false));
            return;
        }

        foreach (var (value, name, isCurrent) in TextsOf("'default_focus'", Asset.DefaultFocus, Asset.DefaultFocusByParameter))
        {
            if (!window.TryGetElementByName(name, out MGElement element))
            {
                throw InvalidEnvelope($"'default_focus' names '{name}', which the XAML does not declare.");
            }

            if (!element.CanHandleKeyboardInput)
            {
                throw InvalidEnvelope($"'default_focus' names '{name}', a {element.GetType().Name} that cannot take the focus.");
            }

            if (_parameters.FindHidingMarker(element, Asset.DefaultFocusByParameter, value) is { } marker)
            {
                string when = value == null ? "for every value of the parameters" : $"for the value '{value}'";
                throw InvalidEnvelope($"'default_focus' names '{name}' {when}, but the marker '{marker}' of 'parameters' hides it then.");
            }

            if (isCurrent)
            {
                _focusCandidates.Add(element);
            }
        }
    }

    private bool HasDefaultFocus => Asset.DefaultFocusByParameter != null || !string.IsNullOrWhiteSpace(Asset.DefaultFocus);

    /// <summary>
    /// A button that names no command is legal. One that names a command nobody declared would be a button that does
    /// nothing, with no sign why. The lookup goes through the resources so that a command the host registered counts.
    /// </summary>
    private void CheckButtons(MGWindow window)
    {
        foreach (var button in window.TraverseVisualTree<MGButton>())
        {
            if (!string.IsNullOrEmpty(button.CommandName) && !button.GetResources().TryGetCommand(button.CommandName, out _))
            {
                throw InvalidEnvelope($"A button names command '{button.CommandName}', which 'ui_commands' does not declare.");
            }
        }
    }

    /// <summary>
    /// A video that names a command nobody declared is refused, like a button: the command would never run, with no
    /// sign why.
    /// </summary>
    private void CheckVideos()
    {
        foreach (var video in _videos)
        {
            CheckVideoCommand(video, "ended", video.EndedCommandName);
            CheckVideoCommand(video, "skipped", video.SkippedCommandName);
        }
    }

    private void CollectVideos(MGWindow window)
    {
        foreach (var video in window.TraverseVisualTree<MGVideo>())
        {
            _videos.Add(video);
        }
    }

    private void CheckVideoCommand(MGVideo video, string whenRun, string commandName)
    {
        if (!string.IsNullOrEmpty(commandName) && !video.GetResources().TryGetCommand(commandName, out _))
        {
            throw InvalidEnvelope($"A video names command '{commandName}' for when it is {whenRun}, which 'ui_commands' does not declare.");
        }
    }

    /// <summary>
    /// Every marker starts hidden: no focus has arrived yet, and Hidden keeps its place in the layout. The pairs are
    /// checked against each other once all of them are resolved.
    /// </summary>
    private void ResolveFocusMarkers(MGWindow window)
    {
        foreach (var pair in Asset.FocusMarkers)
        {
            if (!window.TryGetElementByName(pair.Element, out MGElement element))
            {
                throw InvalidEnvelope($"'focus_markers' names element '{pair.Element}', which the XAML does not declare.");
            }

            if (!element.CanHandleKeyboardInput)
            {
                throw InvalidEnvelope($"'focus_markers' names element '{pair.Element}', a {element.GetType().Name} that cannot take the focus.");
            }

            if (!window.TryGetElementByName(pair.Marker, out MGElement marker))
            {
                throw InvalidEnvelope($"'focus_markers' names marker '{pair.Marker}', which the XAML does not declare.");
            }

            _focusMarkers.Add((element, marker));
        }

        for (int i = 0; i < _focusMarkers.Count; i++)
        {
            CheckFocusMarker(i);
            _focusMarkers[i].Marker.Visibility = Visibility.Hidden;
        }
    }

    private void FindMemory()
    {
        if (!Asset.RemembersState)
        {
            return;
        }

        _remembered = _context.Memory != null
            ? _context.Memory.Find(Asset.Id, _parameters.MemoryKey)
            : throw InvalidEnvelope("'remember_state' needs a host that keeps the state of its screens.");

        // A screen closed before the focus arrives keeps what it remembered.
        _lastOwnFocus = _remembered?.Focus;
    }

    private void KeepMemory()
    {
        if (Asset.RemembersState && _context.Memory != null && Window != null)
        {
            FollowOwnFocus(Window.Desktop.FocusedKeyboardHandler);
            _context.Memory.Keep(Asset.Id, new ScreenMemory.Entry(_lastOwnFocus, _selectors?.ReadStates()), _parameters.MemoryKey);
        }
    }

    private void FollowOwnFocus(MGElement focused)
    {
        if (Asset.RemembersState && focused != null && !string.IsNullOrEmpty(focused.Name) && focused.SelfOrParentWindow == Window)
        {
            _lastOwnFocus = focused.Name;
        }
    }

    private void ReadSelectors(MGWindow window)
    {
        try
        {
            _selectors = ScreenSelectors.Read(Asset, window, _context, _parameters, DeclaredCommand, AcceptsInput, Remember, _remembered?.States);
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException($"UIScreen asset '{AssetFilePath}': {exception.Message}", exception);
        }
    }

    private void ReadInputBindingRows(MGWindow window)
    {
        try
        {
            _bindingRows = ScreenInputBindingRows.Read(Asset, window, _context, _parameters, _namedAnimations, AcceptsInput);
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException($"UIScreen asset '{AssetFilePath}': {exception.Message}", exception);
        }
    }

    /// <summary>
    /// A taken row leaves the navigation, so the ends the wrap joins may change with it. The focus the rows give is no move of
    /// the player, like the default one.
    /// </summary>
    private void UpdateInputBindingRows()
    {
        if (_bindingRows != null && _bindingRows.Update(out bool givesFocus))
        {
            _isDefaultFocusArriving |= givesFocus;
            JoinFocusWrapAgain();
        }
    }

    /// <summary>
    /// Refuses the two shapes that would make a marker lie with no error. A marker named twice: <see cref="ShowFocusMarkers"/>
    /// writes it pair by pair, so only the last pair would drive it. A marker that is, or holds, the element of any pair:
    /// hiding it would hide that element too, and would take its keyboard input (ADR-0082).
    /// </summary>
    private void CheckFocusMarker(int index)
    {
        var marker = _focusMarkers[index].Marker;
        string markerName = Asset.FocusMarkers[index].Marker;

        for (int i = 0; i < _focusMarkers.Count; i++)
        {
            if (i != index && _focusMarkers[i].Marker == marker)
            {
                throw InvalidEnvelope(
                    $"'focus_markers' names marker '{markerName}' in two pairs, for elements '{Asset.FocusMarkers[index].Element}' and '{Asset.FocusMarkers[i].Element}': only the last pair would drive it.");
            }

            if (marker.IsSelfOrAncestorOf(_focusMarkers[i].Element))
            {
                throw InvalidEnvelope(
                    $"'focus_markers' names marker '{markerName}', which is element '{Asset.FocusMarkers[i].Element}' or contains it: hiding the marker would hide that element too.");
            }
        }
    }

    /// <summary>
    /// Writes only when the focus changed, or when a wait that hides the markers began or ended (ADR-0335): this runs
    /// every frame, and a marker is not expected to change otherwise. This reads the focus rather than listening to
    /// <see cref="MGDesktop.FocusedKeyboardHandlerChanged"/>, which also fires for a screen frozen under a modal one:
    /// that screen gets no <see cref="Update"/>, so it keeps its markers.
    /// </summary>
    private void ShowFocusMarkers(bool onlyWhenTheWaitChanged = false)
    {
        if (_focusMarkers.Count == 0)
        {
            return;
        }

        var focused = Window.Desktop.FocusedKeyboardHandler;
        bool isHiddenForAWait = Asset.HideFocusMarkersWhileBlocked && IsCommandSuspended;
        bool hasTheWaitChanged = isHiddenForAWait != _areMarkersHiddenForAWait;

        if (!hasTheWaitChanged && (onlyWhenTheWaitChanged || focused == _markedFocus))
        {
            return;
        }

        _markedFocus = focused;
        _areMarkersHiddenForAWait = isHiddenForAWait;

        for (int i = 0; i < _focusMarkers.Count; i++)
        {
            var (element, marker) = _focusMarkers[i];
            marker.Visibility = !isHiddenForAWait && element == focused ? Visibility.Visible : Visibility.Hidden;
        }
    }

    /// <summary>
    /// A window placed by alignment is refused: <see cref="MGWindow.ApplyScreenPlacement"/> computes its position from
    /// its size in screen pixels, which ignores the scale.
    /// </summary>
    private void PrepareDesignScale(MGWindow window)
    {
        if (Asset.FillView)
        {
            PrepareFill(window);
            return;
        }

        if (_context.DesignResolution == null)
        {
            return;
        }

        if (window.HasScreenPlacement)
        {
            throw InvalidEnvelope("A window placed by alignment cannot follow the design resolution: declare its Left and Top.");
        }

        _designTopLeft = window.TopLeft;
        ApplyDesignScale(window.Desktop.ValidScreenBounds);
    }

    /// <summary>
    /// A screen that fills the view (ADR-0278) sizes its window itself, with or without a design resolution. MGUI clamps
    /// <see cref="MGWindow.WindowWidth"/> and <see cref="MGWindow.WindowHeight"/> to the element's size bounds, which a
    /// window gets by default and which cannot be told from bounds its XAML declared: all four are cleared, whatever
    /// their origin, so that the window always takes the size of the view.
    /// </summary>
    private void PrepareFill(MGWindow window)
    {
        if (window.HasScreenPlacement)
        {
            throw InvalidEnvelope("A window that fills the view ('fill_view') cannot be placed by alignment: its place is the view.");
        }

        window.MinWidth = null;
        window.MinHeight = null;
        window.MaxWidth = null;
        window.MaxHeight = null;
        ApplyFill(window.Desktop.ValidScreenBounds);
    }

    /// <summary>
    /// The window takes the whole view in design pixels at the whole factor of the design resolution, 1 without one
    /// (<see cref="VirtualResolutionLayout.ComputeFill"/>). The position and the size are written before the scale, as in
    /// <see cref="ApplyDesignScale"/>, then validated so that the elements move in the same frame.
    /// </summary>
    private void ApplyFill(Rectangle bounds)
    {
        int scale = _context.DesignResolution is { } design
            ? VirtualResolutionLayout.Compute(bounds.Width, bounds.Height, design.X, design.Y).Scale
            : 1;
        var fill = VirtualResolutionLayout.ComputeFill(bounds.Width, bounds.Height, scale);
        Window.Left = bounds.X + fill.Origin.X;
        Window.Top = bounds.Y + fill.Origin.Y;
        Window.WindowWidth = fill.DesignSize.X;
        Window.WindowHeight = fill.DesignSize.Y;
        Window.Scale = scale;
        Window.ValidateWindowSizeAndPosition();
    }

    /// <summary>
    /// <see cref="MGWindow.Scale"/> scales from the window's top-left corner and leaves that corner in screen pixels,
    /// so the position is scaled here. It is written first, because <see cref="MGWindow.Scale"/> builds its transforms
    /// from it. Writing it does not move the elements, and the bounds change after the desktop's update: without the
    /// validation, the next frame would draw them under the new transform at their old place.
    /// </summary>
    private void ApplyDesignScale(Rectangle bounds)
    {
        if (Asset.FillView)
        {
            ApplyFill(bounds);
            return;
        }

        if (_context.DesignResolution is not { } design)
        {
            return;
        }

        int scale = VirtualResolutionLayout.Compute(bounds.Width, bounds.Height, design.X, design.Y).Scale;
        Window.Left = _designTopLeft.X * scale;
        Window.Top = _designTopLeft.Y * scale;
        Window.Scale = scale;
        Window.ValidateWindowSizeAndPosition();
    }

    /// <summary>
    /// Closes the window through MGUI, so that the focus leaves it at once, before the screen is disposed.
    /// <see cref="ScreenStack"/> releases the focus of every screen as well, without the close events. <c>CanCloseWindow</c> only speaks for
    /// the user's close button, not for the screen.
    /// <para/>
    /// A window with an exit effect, its own or its theme's, gives the focus away while it is still on the desktop, and
    /// could give it to one of its own elements, which no key press would take back since <see cref="ScreenStack"/>
    /// removes the window right after this. Disabled, none of them is a candidate. The effect does not show.
    /// </summary>
    private void CloseWindow()
    {
        if (Window != null)
        {
            Window.CanCloseWindow = true;
            Window.IsEnabled = false;
            Window.TryCloseWindow();
        }
    }

    /// <summary>
    /// MGUI raises a window that is clicked, so a click on a frozen screen would bury the modal one under a window that
    /// drops its clicks, and nothing could close it any more. Runs before the frame is drawn, so nothing shows.
    /// </summary>
    private void KeepModalWindowInFront()
    {
        if (IsModal && _context.IsTopScreen(this))
        {
            Window.Desktop.BringToFront(Window);
        }
    }

    /// <summary>
    /// Asking for the focus before the target can receive keyboard input loses the request, and the frame that
    /// becomes true is not known in advance (<c>XamlCommandFocusTests</c>), hence the polling. It stops at the first
    /// candidate able to take the focus.
    /// </summary>
    private void ApplyDefaultFocus()
    {
        for (int i = 0; i < _focusCandidates.Count; i++)
        {
            var candidate = _focusCandidates[i];
            if (((IKeyboardHandlerHost)candidate).CanReceiveKeyboardInput())
            {
                if (candidate == _preferredFocus || HasDefaultFocus || IsFocusHeldByAnotherWindow())
                {
                    candidate.Focus(KeyboardFocusSource.Programmatic);
                    _isDefaultFocusArriving = true;
                }

                _focusCandidates.Clear();
                return;
            }
        }
    }

    /// <summary>
    /// Waits for the focus, because the list of <see cref="MGDesktop.GetFocusableElements"/> starts from the window that
    /// holds it. Runs once, and again when a row of <c>input_binding_rows</c> is taken or released: an element shown or enabled
    /// later is not in the list. MGUI tries a neighbour before its
    /// geometry, and goes back to its geometry when the neighbour can no longer take the focus.
    /// </summary>
    private void ApplyFocusWrap()
    {
        if (!_isFocusWrapPending || Window.Desktop.FocusedKeyboardHandler?.SelfOrParentWindow != Window)
        {
            return;
        }

        _isFocusWrapPending = false;

        var elements = Window.Desktop.GetFocusableElements();
        if (elements.Count < 2)
        {
            return;
        }

        bool isVertical = Asset.FocusWrap == UIScreenFocusWrap.Vertical;
        var first = elements[0];
        var last = elements[elements.Count - 1];
        first.NavigationNeighbors[isVertical ? NavigationDirection.Up : NavigationDirection.Left] = last;
        last.NavigationNeighbors[isVertical ? NavigationDirection.Down : NavigationDirection.Right] = first;
        _firstWrapped = first;
        _lastWrapped = last;
    }

    private void JoinFocusWrapAgain()
    {
        if (Asset.FocusWrap == UIScreenFocusWrap.None)
        {
            return;
        }

        bool isVertical = Asset.FocusWrap == UIScreenFocusWrap.Vertical;
        _firstWrapped?.NavigationNeighbors.Remove(isVertical ? NavigationDirection.Up : NavigationDirection.Left);
        _lastWrapped?.NavigationNeighbors.Remove(isVertical ? NavigationDirection.Down : NavigationDirection.Right);
        _firstWrapped = null;
        _lastWrapped = null;
        _isFocusWrapPending = true;
        ApplyFocusWrap();
    }

    /// <summary>
    /// Compares the focus with the last frame's rather than subscribing to it: this sees a move on any input path, and
    /// MGUI keeps the source of a focus change to itself. A focus that comes from nothing or from another window is an
    /// arrival, not a move, and the mouse does not count.
    /// </summary>
    private void WatchFocusMove()
    {
        var focused = Window.Desktop.FocusedKeyboardHandler;
        var previous = _lastFocused;
        bool isDefaultFocus = _isDefaultFocusArriving;

        _lastFocused = focused;
        _isDefaultFocusArriving = false;
        FollowOwnFocus(focused);

        if (_moveCommand != null
            && !isDefaultFocus
            && focused != previous
            && previous?.SelfOrParentWindow == Window
            && focused?.SelfOrParentWindow == Window
            && Window.Desktop.ActiveInputMode != UIInputMode.Pointer)
        {
            Remember(_moveCommand);
        }
    }

    /// <summary>
    /// Stands in for <see cref="WatchFocusMove"/> on a frame a modal screen freezes this one. MGUI's navigation can
    /// still move the focus here, when that screen has nothing to focus or after a click on this one brought the focus
    /// here, and the first <see cref="Update"/> after it would take that for a move of its own frame. A move nothing
    /// watched runs no <c>move_command</c>.
    /// </summary>
    /// <remarks>
    /// It also drops the ends of animations of that frame: a frozen screen is not at the top, so the rule of a click
    /// drops their commands, as it did when an end went to <see cref="Remember"/> at once.
    /// </remarks>
    internal void FollowFocusWhileFrozen()
    {
        _lastFocused = Window.Desktop.FocusedKeyboardHandler;
        _isDefaultFocusArriving = false;
        FollowOwnFocus(_lastFocused);
        _selectors?.ForgetClick();
        _bindingRows?.ForgetInput();

        for (int i = 0; i < _completingAnimations.Count; i++)
        {
            _completingAnimations[i].TakeCompletion();
        }
    }

    /// <summary>
    /// A screen that names no focus only takes it from another screen: MGUI gives none to a window opened while another
    /// one holds it, keyboard navigation stays inside the focused window, and a command below the top is dropped, so
    /// this screen could only be reached with the mouse. Otherwise the focus is left to MGUI.
    /// </summary>
    private bool IsFocusHeldByAnotherWindow()
        => Window.Desktop.FocusedKeyboardHandler is { } focused && focused.SelfOrParentWindow != Window;

    /// <summary>
    /// A screen frozen under a modal one receives no <see cref="Update"/>: a click kept for it would run when the
    /// modal one closes, so a click off the top of the stack is dropped. So is anything that arrives while a list
    /// waits for a fade, which also settles a second confirm during that fade.
    /// </summary>
    private void Remember(UIScreenCommandData command)
    {
        if (_pendingCommand == null && AcceptsInput())
        {
            _pendingCommand = command;
        }
    }

    private bool AcceptsInput() => !IsCommandSuspended && _context.IsTopScreen(this);

    /// <summary>Makes the command of <paramref name="next"/> the running one, and empties it. False when it holds none.</summary>
    private bool TryBegin(ref UIScreenCommandData next)
    {
        if (next == null)
        {
            return false;
        }

        _runningCommand = next;
        _nextActionIndex = 0;
        _isCommandBeginning = true;
        next = null;
        return true;
    }

    /// <summary>
    /// Runs the running command from where it stopped. An action that throws ends the list: it is not resumed on the
    /// next frame.
    /// </summary>
    private void RunCommand()
    {
        bool isWaiting = false;
        _isRunningCommand = true;

        try
        {
            if (_isCommandBeginning)
            {
                _isCommandBeginning = false;
                OnCommand(_runningCommand.Name);
            }

            isWaiting = RunUntilWait();
        }
        finally
        {
            _isRunningCommand = false;

            if (!isWaiting)
            {
                _runningCommand = null;
            }

            if (_wasHiddenByItsCommand)
            {
                Dispose();
            }
        }
    }

    /// <returns>True when the list stopped on a fade or on animations that are still running.</returns>
    private bool RunUntilWait()
    {
        var actions = _runningCommand.Actions;

        while (_nextActionIndex < actions.Count)
        {
            var action = actions[_nextActionIndex];

            if (action.Type == UIScreenActionType.WaitFade && _context.IsFadeRunning())
            {
                return true;
            }

            if (action.Type == UIScreenActionType.WaitAnimations && IsAnyAnimationActive())
            {
                return true;
            }

            _nextActionIndex++;
            Execute(action);
        }

        return false;
    }

    private void Execute(UIScreenActionData action)
    {
        switch (action.Type)
        {
            case UIScreenActionType.OpenScreen:
                if (action.Parameters.Count > 0)
                {
                    _context.OpenScreenWithParameters(action.Target, action.Parameters);
                }
                else
                {
                    _context.OpenScreen(action.Target);
                }

                break;

            case UIScreenActionType.CloseScreen:
                _context.CloseScreen(this);
                break;

            case UIScreenActionType.ChangeWorld:
                _context.ChangeWorld(action.Target);
                break;

            case UIScreenActionType.PlaySound:
                _context.PlaySound(_sounds[action.Target].Asset);
                break;

            case UIScreenActionType.Quit:
                _context.Quit();
                break;

            case UIScreenActionType.FadeScreen:
                _context.StartFade(action);
                break;

            case UIScreenActionType.Animate:
                var (element, animation) = _animationsByAction[action];
                element.Animations.Start(animation);
                break;

            case UIScreenActionType.PlayAnimation:
                // An action after the one that closed the screen: its animations are stopped for good.
                if (!_hasLeftTheStack)
                {
                    _namedAnimations[action.Target].Play(Window);
                }

                break;

            case UIScreenActionType.SaveSettings:
                _resultCommand = DeclaredCommand(
                    _context.UserSettings.Save() == UserSettingsSaveStatus.Saved ? action.SucceededCommand : action.FailedCommand);
                break;

            case UIScreenActionType.ReloadSettings:
                _resultCommand = DeclaredCommand(_context.UserSettings.Reload() switch
                {
                    UserSettingsLoadStatus.Loaded => action.SucceededCommand,
                    UserSettingsLoadStatus.NotFound => action.NotFoundCommand,
                    _ => action.FailedCommand,
                });
                break;

            case UIScreenActionType.ResetSetting:
                string resetSetting = _parameters.TextOf(action.Target, action.TargetByParameter);
                _context.UserSettings.Reset(resetSetting);

                // An action after the one that closed the screen has no row left to release.
                if (!_hasLeftTheStack && _bindingRows != null && _bindingRows.ReleaseAfterReset(resetSetting))
                {
                    JoinFocusWrapAgain();
                }

                break;

            // WaitFade and WaitAnimations do nothing here: reaching this line means nothing they wait for runs.
        }
    }

    /// <summary>True while an animation an <c>animate</c> of this screen started is delayed, running or paused.</summary>
    private bool IsAnyAnimationActive()
    {
        for (int i = 0; i < _animations.Count; i++)
        {
            if (_animations[i].IsActive)
            {
                return true;
            }
        }

        return false;
    }

    private InvalidOperationException InvalidEnvelope(string problem)
        => new($"UIScreen asset '{AssetFilePath}': {problem}");

    /// <summary>
    /// One animation of <c>ui_animations</c>, with its completion subscribed once, at load. The end only marks the
    /// animation as completed: MGUI raises it while the desktop updates, before the screen's <see cref="Update"/>, which
    /// takes it after the inputs and hands the completed command to <see cref="Remember"/>, under the same rule as a click.
    /// </summary>
    internal sealed class ScreenAnimation
    {
        private readonly UIAnimation _root;
        private readonly UIScreenCommandData _completedCommand;
        private bool _isCompleted;

        public ScreenAnimation(UIAnimation root, UIScreenCommandData completedCommand)
        {
            _root = root;
            _completedCommand = completedCommand;

            if (_completedCommand != null)
            {
                _root.Completed += OnCompleted;
            }
        }

        /// <summary>True while the animation is delayed, running or paused.</summary>
        public bool IsActive => _root.IsActive;

        /// <summary>True when the animation ends with a command.</summary>
        public bool HasCompletedCommand => _completedCommand != null;

        /// <summary>True when the animation, or a part of it, repeats without end.</summary>
        public bool IsEndless => RepeatsForEver(_root);

        private static bool RepeatsForEver(UIAnimation animation)
            => animation.RepeatForever || (animation is UIAnimationGroup group && group.Children.Any(RepeatsForEver));

        /// <summary>
        /// Starts the animation, or starts it over from its beginning when it runs: on the element its root names, else
        /// on the window. The list of actions goes on at once.
        /// </summary>
        public void Play(MGWindow window) => (_root.Owner ?? window).Animations.Start(_root);

        /// <summary>Stops the run, and forgets an end the screen has not taken yet. The animation can play again.</summary>
        public void Cancel()
        {
            if (_root.IsActive)
            {
                _root.Cancel();
            }

            _isCompleted = false;
        }

        /// <summary>Stops the animation for good: its next end would run no command.</summary>
        public void Stop()
        {
            if (_root.IsActive)
            {
                _root.Cancel();
            }

            if (_completedCommand != null)
            {
                _root.Completed -= OnCompleted;
            }

            _isCompleted = false;
        }

        /// <summary>The completed command when the animation ended since the last call, else null. Clears the end.</summary>
        public UIScreenCommandData TakeCompletion()
        {
            if (!_isCompleted)
            {
                return null;
            }

            _isCompleted = false;
            return _completedCommand;
        }

        private void OnCompleted(object sender, EventArgs e) => _isCompleted = true;
    }
}
