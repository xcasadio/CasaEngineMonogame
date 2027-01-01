using System.Reflection;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Dialogue.Presentation;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.DataBinding;
using MGUI.Core.UI.Text;
using MGUI.Core.UI.XAML;
using MGUI.Shared.Helpers;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Dialogue.UI;

/// <summary>
/// The framework's dialogue box.
/// <para/>
/// Its tree is declared in <c>DialogueScreen.xaml</c>, shipped as an <b>embedded resource</b> of this
/// assembly rather than as a project asset: the screen belongs to the engine, so it cannot be the asset of
/// any one game. That is how MGUI ships its own <c>BuiltInThemes.xaml</c>.
/// <para/>
/// A project may replace that markup with its own <c>.uiscreen</c> asset, named by
/// <see cref="ProjectSettings.DialogueScreenAsset"/> and read through the asset manager given to the
/// constructor that takes one. Once that replacement is loaded it is always used (D14): the elements it drives
/// -- a <c>StackPanel</c> <c>pnlContent</c>, a <c>TextBlock</c> <c>lblLine</c>, a <c>StackPanel</c>
/// <c>pnlChoices</c>, and (only when <see cref="ShowCloseButton"/> is true) a <c>Button</c> <c>btnClose</c> --
/// are looked up tolerantly. A missing or mistyped element is simply not shown: the line, the choices, the close
/// button, or the content panel's preferred width, whichever depends on it. It may also declare the look of the answers, a
/// <c>Button</c> <c>btnChoice</c> in <c>pnlChoices</c> that each answer copies (ADR-0613). Each such problem is logged as one
/// warning per window build, naming the setting and every problem found. Only a load failure (unresolvable id or
/// name, missing file, unreadable envelope, markup that fails to load) falls back to the embedded markup, which
/// declares every element and so never has a problem to report.
/// </summary>
public sealed class DialogueScreen : XamlUIScreenBase, IUIScreenSubmitHandler, IScreenStackObserver
{
    private const string XamlResourceName = "CasaEngine.Framework.Dialogue.UI.DialogueScreen.xaml";

    private const string ContentPanelName = "pnlContent";
    private const string LineTextName = "lblLine";
    private const string ChoicesPanelName = "pnlChoices";
    private const string ChoiceTemplateName = "btnChoice";
    private const string CloseButtonName = "btnClose";
    private const string TailLeftName = "imgTailLeft";
    private const string TailRightName = "imgTailRight";

    /// <summary>The frame of the chosen answer is 2 pixels thick (MGUI ADR-0062): one more keeps it off the text.</summary>
    private const int ChoiceVerticalPadding = 3;

    private readonly IDialoguePresenter _presenter;
    private readonly Action _requestClose;
    private readonly string _fontFamily;

    // The project's replacement markup (ProjectSettings.DialogueScreenAsset), held from construction to Dispose;
    // null when the project names none or it could not be acquired.
    private readonly string _replacementName;
    private readonly AssetHandle<UIScreenAsset> _replacementHandle;
    private readonly string _replacementFilePath;

    private MGStackPanel _contentPanel;
    private MGTextBlock _lineText;
    // The text of the current line as the text block is given it, its space attributes turned into tags.
    private string _blockLineText = string.Empty;
    private MGStackPanel _choicesPanel;
    private readonly List<MGButton> _choiceButtons = new();

    // The button of the replacement markup each answer copies, or null: the answers then have the look made in code.
    private ContentTemplate _choiceTemplate;
    private bool _isChoiceTextChecked;
    private MGButton _closeButton;
    private bool _subscribed;
    private bool _blocksPlayer = true;

    // The focus of a non-modal box that shows choices (ADR-0569): it asks for it until it gets it, and gives it back.
    private bool _isSubmitScreen;
    private bool _isChoiceFocusWanted;

    // A new list: the focus goes to its first marked answer, even when MGUI gave it to another button of the box.
    private bool _isFirstMarkWanted;
    private bool _hasTakenFocus;
    private int _lastFocusedChoice;

    // The last answer the player saw marked. A focus that does not show, as the one a mouse press gives, moves only the field above.
    private int _markedChoice;
    private bool _isChoiceFocusShown;
    private MGElement _focusBeforeChoices;
    private bool _wasFocusShownBeforeChoices;

    // The last press of Submit moved the box on, or goes on to its focused element.
    private bool _usesSubmit;

    // Hidden after it was shown: removed from its stack, so a later Close has nothing to close (ADR-0446).
    private bool _hidden;
    private bool _isGone;

    // While ContinueRequested runs, the end of the dialogue (the presenter closing) is held so that the box keeps its last line
    // for its closing animation; it is applied after the handlers when the box is not closing.
    private bool _continuing;
    private bool _heldDialogueEnd;

    // The reveal of the current line (ADR-0421): its schedule, reused from line to line, the line it was built for, and the
    // time elapsed since it started, in ticks so that the sum of the frames is exact.
    private static readonly IReadOnlyList<DialogueMarkupAttribute> NoAttributes = Array.Empty<DialogueMarkupAttribute>();
    private readonly DialogueRevealSchedule _reveal = new();
    private DialogueLine _revealLine;
    private long _revealTicks;
    private int _speakerCharacters;
    private bool _isRevealing;
    private float _charactersPerSecond;

    // The line shown when it has live values, and whether the markup already declared the size of its text block stable.
    private readonly DialogueValueLine _valueLine = new();
    private DialogueValues _values = new();
    private bool _isLineFootprintStable;

    // The placement on a world point (ADR-0423). _isLaidOutAnchored says which of the two layouts the window has now.
    private DialogueAnchor _anchor;
    private DialogueTailSide _tailSide;
    private MGElement _tailLeft;
    private MGElement _tailRight;

    // Where the markup puts each tail, given back when the box is no longer anchored or the tail no longer shown.
    private MonoGame.Extended.Thickness _tailLeftMargin;
    private MonoGame.Extended.Thickness _tailRightMargin;
    private HorizontalAlignment _tailLeftAlignment;
    private HorizontalAlignment _tailRightAlignment;
    private bool _isLaidOutAnchored;
    private Vector2 _pivot = new(0.5f, 1f);
    private Rectangle? _placement;
    private bool _isTooHighReported;
    private int _screenMargin = 8;
    private int _minWidth = 320;
    private int _maxWidth = 720;

    // The opening and closing animations (ADR-0424), played in Update over elapsed time. The window scales from its top left
    // corner, so an offset of its place keeps the pivot still: _offsetX and _offsetY are the part of Left and Top that the
    // current scale adds, taken off before any layout and put back after it.
    private const float SmallestScale = 0.001f;
    private DialogueWindowAnimation _openAnimation;
    private DialogueWindowAnimation _closeAnimation;
    private AnimationPhase _phase;
    private long _phaseTicks;
    private long _phaseDurationTicks;
    private float _phaseFromScale;
    private float _phaseFromOpacity;
    private float _phaseToScale;
    private float _phaseToOpacity;
    private MGUI.Core.UI.Animation.Easing.IUIEasingFunction _phaseEasing;
    private float _animatedScale = 1f;
    private float _animatedOpacity = 1f;
    private float _baseScale = 1f;
    private float _baseOpacity = 1f;
    private int _offsetX;
    private int _offsetY;

    // True from the start of OnWindowLoaded: before it, a change of the design scale only scales the window.
    private bool _isWindowLoaded;

    private enum AnimationPhase
    {
        None,
        Opening,
        Closing,
    }

    /// <summary>
    /// Whether the window carries its own "Close" button. Default true, so every existing caller keeps
    /// the behaviour it had. A game whose dialogue boxes are dismissed by a gameplay button (and whose
    /// own dialogue director owns the open/closed state) sets this to false: an extra UI affordance
    /// there closes the window behind that director's back, leaving the box logically open and any
    /// control flags it posted still set. Read once, when the window is built.
    /// </summary>
    public bool ShowCloseButton { get; init; } = true;

    /// <summary>The box of <see cref="DialogueBoxes"/>: the embedded markup shows no title bar. A replacement markup keeps the one it
    /// declares, without the closing cross, since these boxes have no close button at all.</summary>
    internal bool HidesTitleBar { get; init; }

    public DialogueScreen(IDialoguePresenter presenter)
        : this(presenter, static () => { })
    {
    }

    public DialogueScreen(IDialoguePresenter presenter, Action requestClose)
        : this(presenter, requestClose, fontFamily: null)
    {
    }

    /// <param name="fontFamily">
    /// Name of a font family previously registered with the desktop's text engine (e.g. via a
    /// bitmap font registered through <c>FontStashSharpTextEngine.AddStaticFont</c>). When null
    /// or empty, the screen falls back to the theme's default TTF font family.
    /// </param>
    public DialogueScreen(IDialoguePresenter presenter, Action requestClose, string fontFamily)
        : base(EmbeddedXaml())
    {
        ArgumentNullException.ThrowIfNull(presenter);
        ArgumentNullException.ThrowIfNull(requestClose);

        _presenter = presenter;
        _requestClose = requestClose;
        _fontFamily = fontFamily;
    }

    /// <summary>
    /// Builds the dialogue box from the project's replacement markup when
    /// <see cref="ProjectSettings.DialogueScreenAsset"/> (read from
    /// <paramref name="assetContentManager"/>'s runtime context) names one, and from the embedded markup
    /// otherwise, or when the replacement cannot be used (logged). The replacement is held until
    /// <see cref="Dispose"/>.
    /// </summary>
    /// <param name="fontFamily">As in <see cref="DialogueScreen(IDialoguePresenter, Action, string)"/>.</param>
    public DialogueScreen(IDialoguePresenter presenter, Action requestClose, string fontFamily, AssetContentManager assetContentManager)
        : this(presenter, requestClose, fontFamily)
    {
        ArgumentNullException.ThrowIfNull(assetContentManager);

        _replacementName = assetContentManager.RuntimeContext?.ProjectSettings?.DialogueScreenAsset;
        if (string.IsNullOrWhiteSpace(_replacementName))
        {
            _replacementName = null;
            return;
        }

        try
        {
            _replacementHandle = AcquireScreenAsset(assetContentManager, _replacementName, out _replacementFilePath, readFromProjectFile: true);
        }
        catch (Exception ex) when (IsMarkupFailure(ex))
        {
            ReportFallback($"it cannot be loaded ({ex.GetType().Name}: {ex.Message})");
        }
    }

    /// <summary>The project's replacement markup is in use: it was acquired, and the window built from it kept.
    /// False before the window is built.</summary>
    internal bool UsesReplacementMarkupForTests { get; private set; }

    /// <summary>What gives the box its lines and its choices: the presenter given to the constructor. A
    /// <see cref="Yarn.YarnDialogueRunner"/> takes it to play a dialogue in this box.</summary>
    public IDialoguePresenter Presenter => _presenter;

    /// <summary>The box starts to close; <see cref="Closed"/> tells the end of it. Not raised again while it closes.</summary>
    internal event Action Closing;

    /// <summary>The box will not come back: it is disposed, or its view went away. Raised once until the box is shown again.</summary>
    internal event Action Gone;

    /// <summary>Called each time the box leaves its view, whoever takes it off: <see cref="DialogueBoxes"/> forgets it then.</summary>
    internal Action Hidden { get; set; }

    /// <summary>
    /// The speed at which a line is typed, in characters per second of elapsed time (ADR-0421). 0, the default, shows the
    /// whole line at once, as before. The <c>[speed=c]…[/speed]</c> and <c>[pause=s/]</c> attributes of a line change it
    /// locally (<see cref="DialogueRevealSchedule"/>); the speaker is visible from the start. Read when a line is shown, and when
    /// the box is shown again (<see cref="Show"/>), which starts the reveal of its line over.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative, infinite or not a number.</exception>
    public float CharactersPerSecond
    {
        get => _charactersPerSecond;
        set
        {
            if (!(value >= 0f) || !float.IsFinite(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The speed of the reveal must be a finite number of characters per second, 0 or more.");
            }

            _charactersPerSecond = value;
        }
    }

    /// <summary>
    /// The numbers the line shows with <c>[value=name/]</c> (ADR-0569), read again at each update: the game sets them when it
    /// likes. The box has its own by default; several boxes may share one.
    /// </summary>
    public DialogueValues Values
    {
        get => _values;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _values = value;
        }
    }

    /// <summary>True while the current line is being typed: some of its characters are not visible yet.</summary>
    public bool IsRevealing => _isRevealing;

    /// <summary>
    /// Raised once per line when all its characters are visible, whether the reveal reached its end, was completed by
    /// <see cref="CompleteReveal"/>, or the line was shown at once. Not raised for an empty line.
    /// </summary>
    public event EventHandler RevealCompleted;

    /// <summary>
    /// Whether the box acts on the UI submit action itself (ADR-0446): true by default. While it is the top screen, shows no
    /// choice and does not open or close, a press of <c>Submit</c> of the project's UI input mapping shows the whole line being
    /// typed; on a whole line it raises <see cref="ContinueRequested"/>, or closes the box (<see cref="Close"/>) when that event
    /// has no subscriber. One press does one thing. False lets the press go on as before. Without a UI input mapping the box
    /// never gets the action, whatever this says.
    /// </summary>
    public bool ContinueOnSubmit { get; set; } = true;

    /// <summary>
    /// Raised when the player asks to go on from a whole line (<see cref="ContinueOnSubmit"/>): the game shows the next line or
    /// closes the box. With no subscriber, the press closes the box. While the handlers run, the end of the dialogue (the
    /// presenter closing) does not empty the box: a handler that closes it plays the closing animation on the last line, and a
    /// box left open is refreshed after the handlers.
    /// </summary>
    public event EventHandler ContinueRequested;

    /// <summary>
    /// Raised each time the box asks to close, right after the action given to the constructor: at the end of its closing
    /// animation, during <see cref="Close"/> without one, or when its window is closed.
    /// </summary>
    public event EventHandler Closed;

    /// <summary>
    /// The index of the marked answer (ADR-0613), or -1 when the box shows none. It is the last one the player saw marked: it stays
    /// while another element of the box, such as the close button, has the focus, and while a mouse press leaves no mark.
    /// </summary>
    public int MarkedChoice => _choiceButtons.Count == 0 ? -1 : _markedChoice;

    /// <summary>
    /// Raised when the mark goes from an answer to another (ADR-0613), with the keyboard or the gamepad: the place for a cursor sound.
    /// Not raised when a list opens, is replaced or closes, by a hover or a click, nor when the box gets the focus back on the same
    /// answer. Raised last in the update of the box: a handler may choose an answer, show another list or close the box. Two moves
    /// read before the same update make one event, and a confirm read before it can make it missed.
    /// </summary>
    public event EventHandler<DialogueMarkedChoiceChangedEventArgs> MarkedChoiceChanged;

    /// <inheritdoc/>
    public bool HandleSubmit()
    {
        if (!ContinueOnSubmit || Window == null || _phase != AnimationPhase.None || _presenter.HasChoices)
        {
            // Under a non-modal box, another box may hold the focus: the press goes on only to an element of this one.
            _usesSubmit = HasFocusInside();
            return !Modal && !_usesSubmit;
        }

        _usesSubmit = true;
        if (_isRevealing)
        {
            FinishReveal();
            return true;
        }

        EventHandler continueRequested = ContinueRequested;
        if (continueRequested != null)
        {
            _continuing = true;
            _heldDialogueEnd = false;
            try
            {
                continueRequested(this, EventArgs.Empty);
            }
            finally
            {
                _continuing = false;
            }

            if (_heldDialogueEnd)
            {
                _heldDialogueEnd = false;
                if (_subscribed && _phase != AnimationPhase.Closing)
                {
                    RefreshPresentation();
                }
            }

            return true;
        }

        Close();
        return true;
    }

    /// <summary>Shows every character of the line being typed at once. Does nothing when no line is being typed.</summary>
    public void CompleteReveal()
    {
        if (_isRevealing)
        {
            FinishReveal();
        }
    }

    /// <summary>
    /// The world point the box follows (ADR-0423), or null, the default: the box is then between 320 and 720 pixels wide,
    /// centred and bottom-anchored, as before. With an anchor, the box is as wide as its whole text between
    /// <see cref="MinWidth"/> and <see cref="MaxWidth"/>, and every update puts its <see cref="Pivot"/> on the projection
    /// of the point, kept <see cref="ScreenMargin"/> pixels inside the screen. A point that does not project (behind the
    /// camera, no camera) leaves the box where it last was.
    /// </summary>
    /// <exception cref="InvalidOperationException">The box has a <see cref="Placement"/>.</exception>
    public DialogueAnchor Anchor
    {
        get => _anchor;
        set
        {
            if (ReferenceEquals(_anchor, value))
            {
                return;
            }

            if (value != null && _placement != null)
            {
                throw new InvalidOperationException("A dialogue box has a Placement or an Anchor, not both. Set Placement to null first.");
            }

            _anchor = value;
            ResizeToFitContent();
        }
    }

    /// <summary>
    /// The rectangle the box fills (ADR-0569), or null, the default. In pixels of the design resolution from the top left corner
    /// of the view, drawn at <see cref="XamlUIScreenBase.DesignScale"/>, so pixels of the view in a project that does not scale
    /// its UI. The box stays whole on the screen. A text too high for it makes the box grow downwards, with one warning: nothing
    /// is cut.
    /// </summary>
    /// <exception cref="InvalidOperationException">The box has an <see cref="Anchor"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The width or the height is not positive.</exception>
    public Rectangle? Placement
    {
        get => _placement;
        set
        {
            if (_placement == value)
            {
                return;
            }

            if (value is { } rectangle)
            {
                if (_anchor != null)
                {
                    throw new InvalidOperationException("A dialogue box has a Placement or an Anchor, not both. Set Anchor to null first.");
                }

                if (rectangle.Width <= 0 || rectangle.Height <= 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(value), value, "The placement must have a positive width and height.");
                }
            }

            _placement = value;
            _isTooHighReported = false;
            ResizeToFitContent();
        }
    }

    /// <summary>The point of the box put on the anchored point, in fractions of its width and height: (0.5, 1), the default, is
    /// the middle of its bottom edge, so the box stands above the point.</summary>
    public Vector2 Pivot
    {
        get => _pivot;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The pivot must be finite.");
            }

            _pivot = value;
            RemoveAnimationOffset();
            PlaceAtAnchor();
            ApplyAnimationOffset();
        }
    }

    /// <summary>The design pixels kept between an anchored box and the edges of the screen, drawn at the design scale (ADR-0447).
    /// 8 by default.</summary>
    public int ScreenMargin
    {
        get => _screenMargin;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _screenMargin = value;
            RemoveAnimationOffset();
            PlaceAtAnchor();
            ApplyAnimationOffset();
        }
    }

    /// <summary>The narrowest an anchored box gets, in pixels of the box (design pixels, times the scale of its markup when it
    /// has one; ADR-0447). 320 by default. Read when a line is laid out.</summary>
    public int MinWidth
    {
        get => _minWidth;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _minWidth = value;
        }
    }

    /// <summary>The widest an anchored box gets, in pixels of the box as <see cref="MinWidth"/>, and never more than the screen. 720
    /// by default. Read when a line is laid out.</summary>
    public int MaxWidth
    {
        get => _maxWidth;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            _maxWidth = value;
        }
    }

    /// <summary>
    /// The side whose tail is shown (ADR-0423), chosen by the game: <c>imgTailLeft</c> for <see cref="DialogueTailSide.Left"/>,
    /// <c>imgTailRight</c> for <see cref="DialogueTailSide.Right"/>, none for <see cref="DialogueTailSide.None"/>, the
    /// default. Either element may be left out of a replacement markup: it is then simply not shown. While the box is anchored
    /// and its point projects, the tail shown is moved along its row so that its tip stands under the anchored point, as far as
    /// the width of the box allows (a box held at the edge of the screen included); its tip is the lowest point of a
    /// <c>Polygon</c> or <c>Polyline</c>, the middle of any other element. Without an anchor, the tail stays where the markup
    /// puts it.
    /// </summary>
    public DialogueTailSide TailSide
    {
        get => _tailSide;
        set
        {
            _tailSide = value;
            ApplyTail();
        }
    }

    /// <summary>Advances the reveal of the current line by the elapsed time of the frame, and follows the anchor.</summary>
    public override void Update(GameTime gameTime)
    {
        ArgumentNullException.ThrowIfNull(gameTime);
        TimeSpan elapsed = gameTime.ElapsedGameTime;

        // The reveal gets only the time past the end of the opening.
        TimeSpan revealElapsed = _phase == AnimationPhase.Opening
            ? TimeSpan.FromTicks(Math.Max(0L, elapsed.Ticks - (_phaseDurationTicks - _phaseTicks)))
            : elapsed;
        if (AdvanceAnimation(elapsed))
        {
            return;
        }

        RefreshValues();
        if (_phase != AnimationPhase.Opening)
        {
            AdvanceReveal(revealElapsed);
        }

        RemoveAnimationOffset();
        PlaceAtAnchor();
        ApplyAnimationOffset();
        FocusChoices();
    }

    void IScreenStackObserver.OnSubmitScreenChanged(bool isSubmitScreen)
    {
        if (isSubmitScreen && !_isSubmitScreen)
        {
            _isChoiceFocusWanted = true;
        }

        _isSubmitScreen = isSubmitScreen;
    }

    void IScreenStackObserver.OnViewClosed() => RaiseGone();

    private void RaiseGone()
    {
        if (!_isGone)
        {
            _isGone = true;
            Gone?.Invoke();
        }
    }

    /// <summary>
    /// Gives the focus to the first marked choice of a box that takes the keys (<see cref="IDialoguePresenter.InitialChoiceIndex"/>),
    /// or to the choice it had when it takes them again. MGUI gives a new window no focus while another
    /// one has it, and refuses it to a button it has not updated yet: asked at each update until the box has it. Allocates only
    /// while it asks.
    /// </summary>
    private void FocusChoices()
    {
        if (!_isSubmitScreen || _choiceButtons.Count == 0 || Window == null)
        {
            return;
        }

        if (HasFocusInside() && !(_isFirstMarkWanted && IsFocusGivenByDefault()))
        {
            _isChoiceFocusWanted = false;
            _isFirstMarkWanted = false;
            _isChoiceFocusShown = Window.GetDesktop().IsFocusShown;
            int focused = _choiceButtons.IndexOf(Window.GetDesktop().FocusedKeyboardHandler as MGButton);
            if (focused >= 0)
            {
                _lastFocusedChoice = focused;
                if (_isChoiceFocusShown)
                {
                    MarkChoice(focused);
                }
            }

            return;
        }

        if (!_isChoiceFocusWanted)
        {
            return;
        }

        if (!_hasTakenFocus)
        {
            _hasTakenFocus = true;
            _focusBeforeChoices = Window.GetDesktop().FocusedKeyboardHandler;
            _wasFocusShownBeforeChoices = Window.GetDesktop().IsFocusShown;
        }

        _choiceButtons[_lastFocusedChoice].RestoreFocus(_isChoiceFocusShown);
    }

    // The focus MGUI gives a window by itself goes to its first button: the first answer, or another element of the box. On any other answer,
    // the player or the game put it there, and it stays.
    private bool IsFocusGivenByDefault()
    {
        int focused = _choiceButtons.IndexOf(Window.GetDesktop().FocusedKeyboardHandler as MGButton);
        return focused <= 0 && focused != _lastFocusedChoice;
    }

    // The handlers come last: they may change the list or close the box.
    private void MarkChoice(int index)
    {
        if (index == _markedChoice)
        {
            return;
        }

        int previous = _markedChoice;
        _markedChoice = index;
        MarkedChoiceChanged?.Invoke(this, new DialogueMarkedChoiceChangedEventArgs(previous, index, _presenter.Choices[index]));
    }

    /// <summary>Takes the focus off choices that leave a non-modal box, and gives it back to what had it. A button only taken out
    /// of its panel keeps the focus for ever; MGUI takes it from a collapsed one at its next update.</summary>
    private void GiveFocusBack()
    {
        if (!_hasTakenFocus)
        {
            return;
        }

        bool hadFocus = HasFocusInside();
        for (int i = 0; i < _choiceButtons.Count; i++)
        {
            _choiceButtons[i].Visibility = Visibility.Collapsed;
        }

        MGElement focusBefore = _focusBeforeChoices;
        _hasTakenFocus = false;
        _focusBeforeChoices = null;
        if (hadFocus)
        {
            focusBefore?.RestoreFocus(_wasFocusShownBeforeChoices);
        }
    }

    // The box may open or close while another screen has the keys: a click, or a key MGUI reads itself, then chooses nothing.
    private void SelectChoice(int index)
    {
        if (!IsNavigationSuspended)
        {
            _presenter.SelectChoice(index);
        }
    }

    // A visible element of this box has the focus.
    private bool HasFocusInside()
        => Window?.GetDesktop().FocusedKeyboardHandler is { Visibility: Visibility.Visible } focused
           && ReferenceEquals(focused.SelfOrParentWindow, Window);

    /// <summary>
    /// How the box opens when it is shown (ADR-0424), or null, the default: it appears at once, as before. The box grows from
    /// the animation's scale and opacity to full ones about its pivot (<see cref="Pivot"/> when anchored, the middle of its
    /// bottom edge otherwise), and the reveal of the line starts at the end. A line shown at once is visible while it opens.
    /// </summary>
    public DialogueWindowAnimation OpenAnimation
    {
        get => _openAnimation;
        set => _openAnimation = value;
    }

    /// <summary>How <see cref="Close"/> closes the box (ADR-0424), or null, the default: it asks to close at once.</summary>
    public DialogueWindowAnimation CloseAnimation
    {
        get => _closeAnimation;
        set => _closeAnimation = value;
    }

    /// <summary>Whether the box suspends the navigation of the UI while it opens or closes (ADR-0449), so that a press then
    /// neither moves the focus nor presses a choice. True by default.</summary>
    public bool SuspendNavigationWhileAnimating { get; set; } = true;

    /// <summary>True while the opening animation plays.</summary>
    public bool IsOpening => _phase == AnimationPhase.Opening;

    /// <summary>True while the closing animation plays, between <see cref="Close"/> and the request to close.</summary>
    public bool IsClosing => _phase == AnimationPhase.Closing;

    /// <summary>
    /// Whether the box waits for keys (ADR-0569): true by default. Among the boxes that wait, the last opened takes the keys,
    /// and gives them back when it closes or stops waiting. It says which screen takes the keys; <see cref="ContinueOnSubmit"/>
    /// says what the box does with <c>Submit</c> once it has them. A box that shows choices always waits: this then reads true.
    /// </summary>
    public override bool AcceptsInput
    {
        get => base.AcceptsInput || _presenter.HasChoices;
        set => base.AcceptsInput = value;
    }

    /// <summary>
    /// Whether an open non-modal box keeps the player of its view from reading the keyboard, the mouse and the gamepad
    /// (ADR-0569): true by default. A cutscene can still be skipped. A box that shows choices always blocks: this then reads true.
    /// Not used by a modal box, which has its own rule (<see cref="Modal"/>).
    /// </summary>
    public override bool BlocksPlayer
    {
        get => _blocksPlayer || _presenter.HasChoices;
        set => _blocksPlayer = value;
    }

    // A non-modal box leaves the devices to the game: the press it uses is not for the game too.
    bool IUIScreenSubmitHandler.HidesSubmitFromGame => !Modal && _usesSubmit;

    /// <summary>All the directions, but none for a non-modal box that shows no choice or does not have the focus yet: they would
    /// move the focus of another box.</summary>
    public override UIScreenNavigationDirections NavigationDirections
        => Modal || (_presenter.HasChoices && HasFocusInside()) ? UIScreenNavigationDirections.All : UIScreenNavigationDirections.None;

    /// <inheritdoc/>
    public override bool IsNavigationSuspended => SuspendNavigationWhileAnimating && _phase != AnimationPhase.None;

    /// <summary>
    /// Closes the box: plays <see cref="CloseAnimation"/> from the current scale and opacity, then asks to close (the action
    /// given to the constructor); without a closing animation, asks at once. The box's own close button goes through here.
    /// Does nothing while the closing animation plays, or once the box was hidden (removed from its stack).
    /// </summary>
    public void Close()
    {
        if (_phase == AnimationPhase.Closing || _hidden)
        {
            return;
        }

        Closing?.Invoke();
        if (_closeAnimation == null || Window == null || _closeAnimation.DurationSeconds <= 0d)
        {
            StopAnimation();
            RequestClose();
            return;
        }

        StartPhase(AnimationPhase.Closing, _closeAnimation, _animatedScale, _animatedOpacity, _closeAnimation.Scale, _closeAnimation.Opacity);
    }

    public override UILayer Layer => UILayer.Modal;

    /// <summary>
    /// Whether the box freezes the screens under it and keeps the keyboard and the mouse from the game: true by default, as
    /// before. False lets the other boxes go on writing and animating (ADR-0569); a modal screen opened above still freezes it.
    /// Turn <see cref="ShowCloseButton"/> off as well when the player moves meanwhile: MGUI gives the focus to a lone button on
    /// the first key pressed, which takes the keyboard from the game.
    /// </summary>
    public bool Modal { get; set; } = true;

    /// <inheritdoc/>
    public override bool IsModal => Modal;

    /// <summary>Minimum (and initial) window height; the window then GROWS to fit its content -
    /// a wrapped multi-line text plus visible choice buttons overflowed the previous fixed 150 px
    /// (user-reported: the second choice button was clipped out of the window).</summary>
    internal const int MinWindowHeight = 150;
    private const int TopMargin = 20;
    private const int BottomMargin = 48;

    // The box without an anchor, in pixels of the box: between these widths, the room of the screen less the side margin.
    private const int UnanchoredMinWidth = 320;
    private const int UnanchoredMaxWidth = 720;
    private const int UnanchoredSideMargin = 80;
    private const int ContentPanelInset = 36;

    // From the room of the screen in pixels of the box, at the scale it is drawn at, and never wider than that room.
    private int UnanchoredWidth(Rectangle bounds)
    {
        int room = Math.Max(1, (int)(bounds.Width / _baseScale));
        return Math.Min(room, Math.Min(UnanchoredMaxWidth, Math.Max(UnanchoredMinWidth, room - UnanchoredSideMargin)));
    }

    // Never negative: a view may have no real size yet on its first frame. The box is laid out again with the size.
    private static int ContentPanelWidth(int width) => Math.Max(1, width - ContentPanelInset);

    // A length of the box in pixels of the desktop, at the scale it is drawn at when its animation is full.
    private int ToDesktopPixels(int length) => (int)MathF.Round(length * _baseScale);

    // The margin to the edges of the screen of an anchored box, in pixels of the desktop.
    private int ScreenMarginPixels => _screenMargin * DesignScale;

    private static XamlDocumentSource EmbeddedXaml()
        => XamlDocumentSource.FromString(
            GeneralUtils.ReadEmbeddedResourceAsString(Assembly.GetExecutingAssembly(), XamlResourceName),
            "DialogueScreen.xaml");

    /// <summary>The box follows the design scale of its view (ADR-0447): it is drawn at the scale of its markup times that factor,
    /// and its widths, margins and place are in pixels of the box.</summary>
    protected override bool FollowsDesignScale => true;

    /// <summary>Takes the new design scale: the scale the box is drawn at, then its layout, which depends on it. The box places
    /// itself, so the place of its markup is not read.</summary>
    protected override void PlaceAtDesignScale(Rectangle bounds)
    {
        _baseScale = MarkupScale * DesignScale;
        if (!_isWindowLoaded)
        {
            Window.Scale = _baseScale;
            return;
        }

        ApplyAnimationFrame(_animatedScale, _animatedOpacity);
        ResizeToFitContent();
    }

    /// <summary>The view changed size: the box is laid out and placed again in it.</summary>
    protected override void OnScreenBoundsChanged(Rectangle bounds) => ResizeToFitContent();

    protected override void OnWindowLoaded(MGWindow window)
    {
        _isWindowLoaded = true;
        _baseScale = window.Scale;
        _baseOpacity = window.Opacity;
        Rectangle bounds = window.Desktop.ValidScreenBounds;
        int width = UnanchoredWidth(bounds);

        window.WindowWidth = width;
        window.Left = bounds.X + (bounds.Width - ToDesktopPixels(width)) / 2;
        window.Top = bounds.Y + Math.Max(ToDesktopPixels(TopMargin), bounds.Height - ToDesktopPixels(MinWindowHeight + BottomMargin));
        window.WindowClosed += (_, _) =>
        {
            if (_phase != AnimationPhase.Closing)
            {
                Closing?.Invoke();
            }

            RequestClose();
        };

        // Tolerant lookups: a missing or mistyped element (only ever possible from a replacement markup -- the
        // embedded one declares all four) leaves the matching field null, and the part it drives is simply not
        // shown. FindContractProblems already logged the reason when this window came from a replacement.
        _contentPanel = TryFindElement<MGStackPanel>(window, ContentPanelName);
        if (_contentPanel != null)
        {
            _contentPanel.PreferredWidth = ContentPanelWidth(width);
        }

        _lineText = TryFindElement<MGTextBlock>(window, LineTextName);
        if (_lineText != null)
        {
            ApplyFontFamily(_lineText);
            _isLineFootprintStable = _lineText.HasStableTextFootprint;
        }

        _choicesPanel = TryFindElement<MGStackPanel>(window, ChoicesPanelName);
        _tailLeft = TryFindElement<MGElement>(window, TailLeftName);
        _tailRight = TryFindElement<MGElement>(window, TailRightName);
        if (_tailLeft != null)
        {
            _tailLeftMargin = _tailLeft.Margin;
            _tailLeftAlignment = _tailLeft.HorizontalAlignment;
        }

        if (_tailRight != null)
        {
            _tailRightMargin = _tailRight.Margin;
            _tailRightAlignment = _tailRight.HorizontalAlignment;
        }

        ApplyTail();

        if (ShowCloseButton)
        {
            _closeButton = TryFindElement<MGButton>(window, CloseButtonName);
            _closeButton?.AddCommandHandler((_, _) => Close());
        }
        else
        {
            // Taken out of the tree rather than hidden, so it is genuinely not built into the layout and
            // CloseButtonForTests stays null, as callers that turn it off rely on. A replacement markup may leave
            // it out altogether, declare it somewhere other than a direct child of pnlContent, or as another type
            // entirely -- none of that is a contract problem when the box shows no close button, so it is only
            // ever hidden, never reported.
            if (window.TryGetElementByName(CloseButtonName, out MGElement closeButton))
            {
                if (_contentPanel != null && closeButton.Parent == _contentPanel)
                {
                    _contentPanel.TryRemoveChild(closeButton);
                }
                else
                {
                    closeButton.Visibility = Visibility.Collapsed;
                }
            }

            _closeButton = null;
        }

        if (HidesTitleBar)
        {
            window.IsCloseButtonVisible = false;
        }

        RefreshPresentation();
    }

    /// <summary>Looks a control up by name, tolerantly: null when the window declares no such name, or declares
    /// it as another type. Unlike <see cref="XamlUIScreenBase.FindControl{T}"/>, this never throws -- the caller
    /// decides what a missing or mistyped element means for the part it drives.</summary>
    private static T TryFindElement<T>(MGWindow window, string name) where T : MGElement
        => window.TryGetElementByName(name, out MGElement element) && element is T typed ? typed : null;

    /// <summary>Tries the project's replacement markup first, and falls back to the embedded markup, with a
    /// warning, only when it fails to load (see the class summary). Once loaded, it is always used: any contract
    /// problem it has is logged, but does not reject it (D14).</summary>
    protected override MGWindow LoadWindow(MGDesktop desktop)
    {
        if (_replacementHandle != null)
        {
            try
            {
                MGWindow window = UIScreenLoader.Load(desktop, _replacementHandle.Asset, _replacementFilePath, TakeChoiceTemplate);
                HideChoiceTemplateLeftInWindow(window);
                IReadOnlyList<string> problems = FindContractProblems(window, ShowCloseButton);
                if (problems.Count > 0)
                {
                    ReportContractProblems(problems);
                }

                UsesReplacementMarkupForTests = true;
                return window;
            }
            catch (Exception ex) when (IsMarkupFailure(ex))
            {
                ReportFallback($"it cannot be loaded ({ex.GetType().Name}: {ex.Message})");
            }
        }

        UsesReplacementMarkupForTests = false;
        _choiceTemplate = null;
        MGWindow embedded = base.LoadWindow(desktop);
        if (HidesTitleBar)
        {
            embedded.IsTitleBarVisible = false;
        }

        return embedded;
    }

    /// <summary>Takes <c>btnChoice</c> out of the parsed replacement markup, so that the window never shows it, and keeps it as the
    /// template of the answers when it can be one (ADR-0613).</summary>
    private void TakeChoiceTemplate(Window document)
    {
        _choiceTemplate = null;
        _isChoiceTextChecked = false;
        if (!document.TryTakeDescendant(ChoiceTemplateName, out Element found, out Element parent))
        {
            return;
        }

        string problem = FindChoiceTemplateProblem(found, parent);
        if (problem != null)
        {
            ReportChoiceTemplate(problem);
            return;
        }

        // Its copies live in one window, which refuses two elements of the same name (MGUI ADR-0013).
        found.Name = null;
        _choiceTemplate = new ContentTemplate { Content = found };
    }

    private static string FindChoiceTemplateProblem(Element found, Element parent)
    {
        if (parent.Name != ChoicesPanelName)
        {
            return $"it is not directly inside '{ChoicesPanelName}'";
        }

        if (found is not Button)
        {
            return $"it is a {found.GetType().Name}, not a Button";
        }

        if (found.GetDescendants().FirstOrDefault(x => x.Name != null) is { } named)
        {
            return $"it holds an element named '{named.Name}', and an answer is a copy: a name can only be used once";
        }

        foreach (string property in new[] { nameof(Element.IsEnabled), nameof(Element.Visibility), nameof(Element.IsHitTestVisible) })
        {
            if (found.IsSetByBindingOrResource(property))
            {
                return $"a binding or a resource sets its {property}, which could take an answer away from the player";
            }
        }

        return null;
    }

    // An element held otherwise than as a child, such as a header, cannot be taken out of the document.
    private void HideChoiceTemplateLeftInWindow(MGWindow window)
    {
        if (window.TryGetElementByName(ChoiceTemplateName, out MGElement left))
        {
            left.Visibility = Visibility.Collapsed;
            ReportChoiceTemplate($"it is not directly inside '{ChoicesPanelName}'");
        }
    }

    private void ReportChoiceTemplate(string problem)
        => Logs.WriteWarning(
            $"DialogueScreen: '{ChoiceTemplateName}' of the project's dialogue screen '{_replacementName}' (ProjectSettings.DialogueScreenAsset) "
            + $"is not used: {problem}. The answers keep the built-in look.");

    /// <summary>Gives back the project's replacement markup, then what the base class holds.</summary>
    public override void Dispose()
    {
        _replacementHandle?.Dispose();
        base.Dispose();
        RaiseGone();
    }

    /// <summary>Every element the replacement markup is missing, or declares with the wrong type -- empty when it
    /// declares them all correctly (the embedded markup always does). <c>btnClose</c> only counts when
    /// <paramref name="showCloseButton"/> is true: a box with no close button has nothing to say about it,
    /// wherever it is or whatever type it is declared as.</summary>
    internal static IReadOnlyList<string> FindContractProblems(MGWindow window, bool showCloseButton)
    {
        var problems = new List<string>();
        AddElementProblem<MGStackPanel>(window, ContentPanelName, "StackPanel", problems);
        AddElementProblem<MGTextBlock>(window, LineTextName, "TextBlock", problems);
        AddElementProblem<MGStackPanel>(window, ChoicesPanelName, "StackPanel", problems);

        if (showCloseButton)
        {
            AddElementProblem<MGButton>(window, CloseButtonName, "Button", problems);
        }

        return problems;
    }

    /// <summary>Appends a problem for <paramref name="name"/> when the window declares no such element, or
    /// declares it as something other than <typeparamref name="T"/>. Goes through the untyped
    /// <see cref="MGWindow.TryGetElementByName(string, out MGElement)"/> plus its own type test, rather than the
    /// generic overload, so a wrong-type problem can name the actual type found.</summary>
    private static void AddElementProblem<T>(MGWindow window, string name, string xamlType, List<string> problems) where T : MGElement
    {
        if (!window.TryGetElementByName(name, out MGElement found))
        {
            problems.Add($"it declares no '{name}' (a {xamlType})");
            return;
        }

        if (found is not T)
        {
            problems.Add($"it declares '{name}' as a {found.GetType().Name}, not a {xamlType}");
        }
    }

    // What a broken or missing replacement can throw: an unresolvable id or name, no source file, an unreadable or
    // malformed envelope, or markup that fails to parse, validate or attach. Anything else is a programming error
    // and propagates.
    private static bool IsMarkupFailure(Exception ex)
        => ex is InvalidOperationException or IOException or UnauthorizedAccessException
            or Newtonsoft.Json.JsonException or XamlLoaderException;

    private void ReportFallback(string reason)
        => Logs.WriteWarning(
            $"DialogueScreen: the project's dialogue screen '{_replacementName}' (ProjectSettings.DialogueScreenAsset) "
            + $"is not used: {reason}. The built-in dialogue box is used instead.");

    /// <summary>One warning per window build, naming the setting and every contract problem the replacement has
    /// (D14): the replacement is still used, but those parts are not shown.</summary>
    private void ReportContractProblems(IReadOnlyList<string> problems)
        => Logs.WriteWarning(
            $"DialogueScreen: the project's dialogue screen '{_replacementName}' (ProjectSettings.DialogueScreenAsset) "
            + $"is used, but {string.Join("; ", problems)}. Those parts are not shown.");

    public override void Show()
    {
        if (!_subscribed)
        {
            _presenter.PresentationChanged += OnDialoguePresentationChanged;
            _subscribed = true;
        }

        _hidden = false;
        _isGone = false;

        // A box shown again starts its line over, at the speed set meanwhile, even when the presenter still holds the same line.
        _revealLine = null;
        RefreshPresentation();

        if (_openAnimation != null && Window != null)
        {
            StartPhase(AnimationPhase.Opening, _openAnimation, _openAnimation.Scale, _openAnimation.Opacity, 1f, 1f);
        }
        else
        {
            StopAnimation();
        }
    }

    public override void Hide()
    {
        if (_subscribed)
        {
            _presenter.PresentationChanged -= OnDialoguePresentationChanged;
            _subscribed = false;
        }

        _hidden = true;
        Hidden?.Invoke();
    }

    private void OnDialoguePresentationChanged(object sender, DialoguePresentationChangedEventArgs args)
    {
        if (_continuing && args.CurrentState == DialogueRuntimeState.Closed)
        {
            _heldDialogueEnd = true;
            return;
        }

        _heldDialogueEnd = false;
        RefreshPresentation();
    }

    private void RefreshPresentation()
    {
        RefreshLine();
        RefreshChoices();
        ResizeToFitContent();
    }

    /// <summary>Grows (or shrinks back to <see cref="MinWindowHeight"/>) the window so the current
    /// line and every choice button are inside it, keeping it bottom-anchored.
    /// <see cref="MGWindow.ApplySizeToContent"/> clamps growth by the room BELOW the current Top, so
    /// the window is measured from the top of the screen first and re-anchored after.</summary>
    private void ResizeToFitContent()
    {
        if (Window == null)
        {
            return;
        }

        RemoveAnimationOffset();
        if (_anchor != null)
        {
            ResizeAnchored();
        }
        else if (_placement is { } placement)
        {
            ResizeInRectangle(placement);
        }
        else
        {
            ResizeUnanchored();
        }

        ApplyAnimationOffset();
    }

    /// <summary>The box without an anchor: between 320 and 720 pixels of the box wide, centred, bottom-anchored, all of it in
    /// pixels of the box drawn at its scale (ADR-0447), so that at scale 1 it is where it always was. Placed again from the current
    /// bounds, which follow the view.</summary>
    private void ResizeUnanchored()
    {
        Rectangle bounds = Window.GetDesktop().ValidScreenBounds;
        LeaveAnchoredLayout();

        int width = UnanchoredWidth(bounds);
        if (Window.WindowWidth != width)
        {
            Window.WindowWidth = width;
        }

        if (_contentPanel != null && _contentPanel.PreferredWidth != ContentPanelWidth(width))
        {
            _contentPanel.PreferredWidth = ContentPanelWidth(width);
        }

        int top = bounds.Y + ToDesktopPixels(TopMargin);
        Window.Left = bounds.X + (bounds.Width - ToDesktopPixels(width)) / 2;
        Window.Top = top;
        Window.ApplySizeToContent(
            SizeToContent.Height,
            MinHeight: MinWindowHeight,
            MaxHeight: Math.Max(MinWindowHeight, (int)(bounds.Height / _baseScale) - TopMargin - BottomMargin),
            UpdateLayoutImmediately: true);
        Window.Top = Math.Max(top, bounds.Bottom - ToDesktopPixels(BottomMargin) - DrawnHeight);
        Window.ValidateWindowSizeAndPosition();
    }

    /// <summary>The box in its <see cref="Placement"/>, measured from the top left of the screen so that nothing clamps it. Its size
    /// is in pixels of the box, which its markup may scale (<see cref="MGWindow.Scale"/>).</summary>
    private void ResizeInRectangle(Rectangle placement)
    {
        Rectangle bounds = Window.GetDesktop().ValidScreenBounds;
        LeaveAnchoredLayout();
        if (_contentPanel != null)
        {
            _contentPanel.PreferredWidth = null;
        }

        int roomHeight = Math.Max(1, (int)(bounds.Height / _baseScale));
        int width = Math.Clamp((int)MathF.Round(placement.Width * DesignScale / _baseScale), 1, Math.Max(1, (int)(bounds.Width / _baseScale)));
        int height = Math.Clamp((int)MathF.Round(placement.Height * DesignScale / _baseScale), 1, roomHeight);
        Window.Left = bounds.X;
        Window.Top = bounds.Y;
        Window.ApplySizeToContent(
            SizeToContent.WidthAndHeight,
            MinWidth: width,
            MinHeight: height,
            MaxWidth: width,
            MaxHeight: roomHeight,
            UpdateLayoutImmediately: true);
        if (Window.WindowHeight > height && !_isTooHighReported)
        {
            _isTooHighReported = true;
            Logs.WriteWarning(
                $"DialogueScreen: the text is higher than its Placement {placement}: the box grows from {height} to {Window.WindowHeight} pixels.");
        }

        Window.Left = ClampInside(bounds.X + placement.X * DesignScale, bounds.X, bounds.Right - DrawnWidth);
        Window.Top = ClampInside(bounds.Y + placement.Y * DesignScale, bounds.Y, bounds.Bottom - DrawnHeight);
        Window.ValidateWindowSizeAndPosition();
    }

    // The tails an anchored box aimed go back where the markup puts them.
    private void LeaveAnchoredLayout()
    {
        if (!_isLaidOutAnchored)
        {
            return;
        }

        _isLaidOutAnchored = false;
        RestoreTail(_tailLeft, _tailLeftMargin, _tailLeftAlignment);
        RestoreTail(_tailRight, _tailRightMargin, _tailRightAlignment);
    }

    /// <summary>The layout of an anchored box: as wide as its whole text between the two bounds, as high as its content, measured
    /// from the top left of the screen so that nothing clamps it, then put on the anchored point. The bounds are in pixels of the
    /// box before the scale of its markup (<see cref="MGWindow.Scale"/>), which the room on the screen is divided by.</summary>
    private void ResizeAnchored()
    {
        Rectangle bounds = Window.GetDesktop().ValidScreenBounds;
        int margin = ScreenMarginPixels;
        int maxWidth = Math.Max(1, Math.Min(_maxWidth, (int)((bounds.Width - 2 * margin) / _baseScale)));
        int minWidth = Math.Min(_minWidth, maxWidth);
        int maxHeight = Math.Max(1, (int)((bounds.Height - 2 * margin) / _baseScale));
        _isLaidOutAnchored = true;

        if (_contentPanel != null)
        {
            _contentPanel.PreferredWidth = null;
        }

        // The point of the pivot before the new size: a point that does not project keeps it there.
        Vector2 previousPivot = new(
            Window.Left + _pivot.X * DrawnWidth,
            Window.Top + _pivot.Y * DrawnHeight);

        // Measured from the top left, so that nothing clamps it.
        Window.Left = bounds.X;
        Window.Top = bounds.Y;
        Window.ApplySizeToContent(
            SizeToContent.WidthAndHeight,
            MinWidth: minWidth,
            MinHeight: 0,
            MaxWidth: maxWidth,
            MaxHeight: maxHeight,
            UpdateLayoutImmediately: true);
        if (!PlaceAtAnchor())
        {
            PutPivotAt(previousPivot, bounds);
        }
    }

    // The size of the box on the screen at full animation: its layout size times the scale of its markup.
    private int DrawnWidth => (int)MathF.Round(Window.WindowWidth * _baseScale);

    private int DrawnHeight => (int)MathF.Round(Window.WindowHeight * _baseScale);

    /// <summary>Puts the pivot of an anchored box on the projection of its point, inside the screen; false, the box left where it
    /// is, when the point does not project. Allocation-free: every update.</summary>
    private bool PlaceAtAnchor()
    {
        if (_anchor == null || Window == null)
        {
            return false;
        }

        CameraComponent camera = _anchor.Camera ?? Root?.View?.Camera;
        if (camera == null || !_anchor.TryGetWorldPoint(out Vector3 worldPoint))
        {
            return false;
        }

        Rectangle bounds = Window.GetDesktop().ValidScreenBounds;
        if (!UIWorldProjection.TryProject(camera, bounds, worldPoint, out Vector2 position))
        {
            return false;
        }

        PutPivotAt(position, bounds);
        AimTail(position.X);
        return true;
    }

    /// <summary>Moves the tail shown along its row so that its tip stands under <paramref name="pointX"/>, within the row. Its row
    /// (the slot its parent gives it) is read from the last layout, relative to the window, so it does not depend on where the
    /// window is now. Allocation-free; the margin is written only when it changes.</summary>
    private void AimTail(float pointX)
    {
        MGElement tail = _tailSide switch
        {
            DialogueTailSide.Left => _tailLeft,
            DialogueTailSide.Right => _tailRight,
            _ => null,
        };
        if (tail == null)
        {
            return;
        }

        Rectangle slot = tail.AllocatedBounds;
        int tailWidth = tail.LayoutBounds.Width;
        if (slot.Width <= 0 || tailWidth <= 0)
        {
            return; // not laid out yet: the next update aims it
        }

        if (tail.HorizontalAlignment != HorizontalAlignment.Left)
        {
            tail.HorizontalAlignment = HorizontalAlignment.Left;
        }

        float tipInWindow = (pointX - Window.Left) / _baseScale;
        float slotInWindow = slot.Left - Window.LayoutBounds.Left;
        int margin = (int)MathF.Round(tipInWindow - slotInWindow - TipOffset(tail, tailWidth));
        margin = Math.Clamp(margin, 0, Math.Max(0, slot.Width - tailWidth));

        MonoGame.Extended.Thickness current = tail.Margin;
        if (current.Left != margin || current.Right != 0)
        {
            tail.Margin = new MonoGame.Extended.Thickness(margin, current.Top, 0, current.Bottom);
        }
    }

    // The tip of a tail from its left edge: the lowest point of a shape made of points, the middle of any other element.
    private static float TipOffset(MGElement tail, int tailWidth)
    {
        if (tail is MGPolyline shape && shape.Points.Count > 0)
        {
            IReadOnlyList<Vector2> points = shape.Points;
            float minX = points[0].X;
            float maxX = points[0].X;
            Vector2 lowest = points[0];
            for (int i = 1; i < points.Count; i++)
            {
                Vector2 point = points[i];
                minX = Math.Min(minX, point.X);
                maxX = Math.Max(maxX, point.X);
                if (point.Y > lowest.Y)
                {
                    lowest = point;
                }
            }

            // The element is wider than its points by the padding of its stroke, on each side.
            float padding = (tailWidth - MathF.Ceiling(maxX - minX)) / 2f;
            return lowest.X - minX + padding;
        }

        return tailWidth / 2f;
    }

    private static void RestoreTail(MGElement tail, MonoGame.Extended.Thickness margin, HorizontalAlignment alignment)
    {
        if (tail == null)
        {
            return;
        }

        if (!tail.Margin.Equals(margin))
        {
            tail.Margin = margin;
        }

        if (tail.HorizontalAlignment != alignment)
        {
            tail.HorizontalAlignment = alignment;
        }
    }

    /// <summary>Puts the pivot of the box on <paramref name="position"/>, kept <see cref="ScreenMargin"/> pixels inside the screen with
    /// the size it is drawn at.</summary>
    private void PutPivotAt(Vector2 position, Rectangle bounds)
    {
        int width = DrawnWidth;
        int height = DrawnHeight;
        int margin = ScreenMarginPixels;
        int left = ClampInside((int)MathF.Round(position.X - _pivot.X * width), bounds.X + margin, bounds.Right - margin - width);
        int top = ClampInside((int)MathF.Round(position.Y - _pivot.Y * height), bounds.Y + margin, bounds.Bottom - margin - height);

        if (Window.Left != left)
        {
            Window.Left = left;
        }

        if (Window.Top != top)
        {
            Window.Top = top;
        }
    }

    private void StartPhase(AnimationPhase phase, DialogueWindowAnimation animation, float fromScale, float fromOpacity, float toScale, float toOpacity)
    {
        _phase = phase;
        _phaseTicks = 0;
        _phaseDurationTicks = TimeSpan.FromSeconds(animation.DurationSeconds).Ticks;
        _phaseFromScale = fromScale;
        _phaseFromOpacity = fromOpacity;
        _phaseToScale = toScale;
        _phaseToOpacity = toOpacity;
        _phaseEasing = animation.EasingFunction;
        if (_phaseDurationTicks <= 0)
        {
            EndPhase();
            return;
        }

        ApplyAnimationFrame(fromScale, fromOpacity);
    }

    /// <summary>Moves the animation on by <paramref name="elapsed"/>; true when it ended a closing and asked to close, so that
    /// nothing else of the frame runs.</summary>
    private bool AdvanceAnimation(TimeSpan elapsed)
    {
        if (_phase == AnimationPhase.None)
        {
            return false;
        }

        _phaseTicks += Math.Max(0L, elapsed.Ticks);
        if (_phaseTicks >= _phaseDurationTicks)
        {
            return EndPhase();
        }

        float amount = _phaseEasing.Ease((float)((double)_phaseTicks / _phaseDurationTicks));
        ApplyAnimationFrame(
            _phaseFromScale + (_phaseToScale - _phaseFromScale) * amount,
            _phaseFromOpacity + (_phaseToOpacity - _phaseFromOpacity) * amount);
        return false;
    }

    // An opening ends on the full box and lets the reveal start; a closing ends on its last values and asks to close.
    private bool EndPhase()
    {
        AnimationPhase phase = _phase;
        _phase = AnimationPhase.None;
        ApplyAnimationFrame(_phaseToScale, _phaseToOpacity);
        if (phase != AnimationPhase.Closing)
        {
            return false;
        }

        RequestClose();
        return true;
    }

    /// <summary>
    /// Ends at once what the box is doing: a box that opens is open and its line is whole; one that closes asks to close. For a preview
    /// that jumps to another time.
    /// </summary>
    internal void Settle()
    {
        if (_phase != AnimationPhase.None && EndPhase())
        {
            return;
        }

        CompleteReveal();
    }

    private void RequestClose()
    {
        _requestClose();
        Closed?.Invoke(this, EventArgs.Empty);
    }

    private void StopAnimation()
    {
        _phase = AnimationPhase.None;
        ApplyAnimationFrame(1f, 1f);
    }

    // The window scales from its top left corner: the offset added to Left and Top keeps the pivot where the full box has it.
    private void ApplyAnimationFrame(float scale, float opacity)
    {
        _animatedScale = scale;
        _animatedOpacity = opacity;
        if (Window == null)
        {
            return;
        }

        RemoveAnimationOffset();
        Window.Scale = _baseScale * Math.Max(SmallestScale, scale);
        Window.Opacity = _baseOpacity * opacity;
        ApplyAnimationOffset();
    }

    private void RemoveAnimationOffset()
    {
        if (Window == null || (_offsetX == 0 && _offsetY == 0))
        {
            return;
        }

        Window.Left -= _offsetX;
        Window.Top -= _offsetY;
        _offsetX = 0;
        _offsetY = 0;
    }

    private void ApplyAnimationOffset()
    {
        if (Window == null || _animatedScale == 1f)
        {
            return;
        }

        Vector2 pivot = _anchor != null ? _pivot : new Vector2(0.5f, 1f);
        float shrink = _baseScale * (1f - Math.Max(SmallestScale, _animatedScale));
        _offsetX = (int)MathF.Round(shrink * pivot.X * Window.WindowWidth);
        _offsetY = (int)MathF.Round(shrink * pivot.Y * Window.WindowHeight);
        Window.Left += _offsetX;
        Window.Top += _offsetY;
    }

    internal (int Left, int Top) LayoutPositionForTests => Window == null ? default : (Window.Left - _offsetX, Window.Top - _offsetY);

    // A box wider or higher than the room keeps its first edge inside.
    private static int ClampInside(int value, int min, int max) => max < min ? min : Math.Clamp(value, min, max);

    private void ApplyTail()
    {
        // The tail no longer shown goes back where the markup puts it; the one shown is aimed by the next placement.
        if (_tailSide != DialogueTailSide.Left)
        {
            RestoreTail(_tailLeft, _tailLeftMargin, _tailLeftAlignment);
        }

        if (_tailSide != DialogueTailSide.Right)
        {
            RestoreTail(_tailRight, _tailRightMargin, _tailRightAlignment);
        }

        if (_tailLeft != null)
        {
            _tailLeft.Visibility = _tailSide == DialogueTailSide.Left ? Visibility.Visible : Visibility.Collapsed;
        }

        if (_tailRight != null)
        {
            _tailRight.Visibility = _tailSide == DialogueTailSide.Right ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    internal MGWindow WindowForTests => Window;
    internal IReadOnlyList<MGButton> ChoiceButtonsForTests => _choiceButtons;
    internal MGButton CloseButtonForTests => _closeButton;

    // The markup that draws a name character for character. It is escaped with the '[' of the closing tag that follows it, so
    // that a backslash at its end does not escape that tag; that '[' is then taken off with its own backslash.
    private static string WrittenAsShown(string name) => FTTokenizer.EscapeMarkdown(name + "[")[..^2];

    private void RefreshLine()
    {
        DialogueLine line = _presenter.CurrentLine;
        bool isNewLine = !ReferenceEquals(line, _revealLine);

        // DialogueService refuses a line with an invalid speed or pause before it changes anything (ADR-0421). Another
        // presenter may still hand one over: the box then warns once and shows the line whole, since a subscriber that threw
        // would leave that presenter half changed.
        string speaker = line.Speaker.Length == 0 ? string.Empty : $"[b]{WrittenAsShown(line.Speaker)}[/b]\n";
        if (isNewLine)
        {
            _valueLine.Clear();
            if (DialogueRevealSchedule.TryValidate(line.Text, line.Attributes, out string error))
            {
                _reveal.Reset(line.Text, line.Attributes, _charactersPerSecond);
                // [space=n/] of the line becomes the space tag of the text block, which counts no character (DialogueTextBlockMarkup),
                // and [value=name/] a block of the text block, which counts one (DialogueValueLine).
                _blockLineText = _lineText == null ? line.Text : _valueLine.Reset(speaker, line.Text, line.Attributes, _lineText);
            }
            else
            {
                Logs.WriteWarning($"DialogueScreen: {error} The line is shown whole.");
                _reveal.Reset(line.Text, NoAttributes, 0f);
                _blockLineText = line.Text;
            }
        }

        if (_lineText != null)
        {
            // A value that changes keeps the size of the text: the layout of the box is not done again for it.
            _lineText.HasStableTextFootprint = _isLineFootprintStable || _valueLine.HasValues;
            if (_valueLine.HasValues)
            {
                _valueLine.Refresh(_values, warns: false, out _);
                _lineText.SetText(_valueLine.Text, MGTextInvalidationMode.ReflowLocal);
            }
            else
            {
                _lineText.SetText(speaker + _blockLineText, MGTextInvalidationMode.ReflowLocal);
            }
        }

        if (isNewLine)
        {
            StartReveal(line);
        }
    }

    /// <summary>Shows the values of the line as they are now. The box is laid out again only when one takes another room. Allocation-free
    /// while the text shown stays the same: every update.</summary>
    private void RefreshValues()
    {
        if (!_valueLine.HasValues || !_valueLine.Refresh(_values, warns: true, out bool isRoomChanged))
        {
            return;
        }

        _lineText.SetText(_valueLine.Text, MGTextInvalidationMode.ReflowLocal);
        if (isRoomChanged)
        {
            ResizeToFitContent();
        }
    }

    /// <summary>Starts the reveal of a line whose schedule was just built: typed when it lasts, shown at once otherwise.</summary>
    private void StartReveal(DialogueLine line)
    {
        _revealLine = line;
        _revealTicks = 0;
        // Counted with the '[' that follows it in the markup, so that the backslashes at the end of the name count as drawn.
        _speakerCharacters = DialogueRevealSchedule.CountCharacters(WrittenAsShown(line.Speaker) + "[") - 1;

        if (_reveal.DurationSeconds > 0d)
        {
            _isRevealing = true;
            ApplyVisibleCharacters(_reveal.VisibleCharactersAt(0d));
            return;
        }

        _isRevealing = false;
        if (_lineText != null)
        {
            _lineText.MaxVisibleCharacters = null;
        }

        if (!line.IsEmpty)
        {
            RevealCompleted?.Invoke(this, EventArgs.Empty);
        }
    }

    private void AdvanceReveal(TimeSpan elapsed)
    {
        if (!_isRevealing)
        {
            return;
        }

        _revealTicks += Math.Max(0L, elapsed.Ticks);
        double seconds = TimeSpan.FromTicks(_revealTicks).TotalSeconds;
        if (_reveal.IsCompleteAt(seconds))
        {
            FinishReveal();
            return;
        }

        ApplyVisibleCharacters(_reveal.VisibleCharactersAt(seconds));
    }

    private void FinishReveal()
    {
        _isRevealing = false;
        if (_lineText != null)
        {
            _lineText.MaxVisibleCharacters = null;
        }

        RevealCompleted?.Invoke(this, EventArgs.Empty);
    }

    // The text block counts the speaker's characters first (its tags and line break count none), then those of the line.
    private void ApplyVisibleCharacters(int lineCharacters)
    {
        if (_lineText != null)
        {
            _lineText.MaxVisibleCharacters = _speakerCharacters + lineCharacters;
        }
    }

    internal int? VisibleCharacterLimitForTests => _lineText?.MaxVisibleCharacters;

    internal string LineTextForTests => _lineText?.Text;

    private void RefreshChoices()
    {
        if (_choicesPanel == null)
        {
            return;
        }

        GiveFocusBack();
        foreach (MGButton button in _choiceButtons)
        {
            _choicesPanel.TryRemoveChild(button);
        }

        ForgetChoiceButtons();

        if (!_presenter.HasChoices)
        {
            _choicesPanel.Visibility = Visibility.Collapsed;
            return;
        }

        IReadOnlyList<string> labels = _presenter.Choices;
        if (_choiceTemplate != null)
        {
            CreateButtonsFromTemplate(labels);
        }

        if (_choiceTemplate == null)
        {
            for (int i = 0; i < labels.Count; i++)
            {
                _choiceButtons.Add(CreateButton(labels[i], i));
            }
        }

        foreach (MGButton button in _choiceButtons)
        {
            _choicesPanel.TryAddChild(button);
        }

        _choicesPanel.Visibility = Visibility.Visible;
        _lastFocusedChoice = Math.Clamp(_presenter.InitialChoiceIndex, 0, labels.Count - 1);
        _markedChoice = _lastFocusedChoice;
        _isChoiceFocusWanted = true;
        _isFirstMarkWanted = true;

        // A new list marks an answer, whatever the player used to open it.
        _isChoiceFocusShown = true;
    }

    // The bindings of a template live in a table of the interface, which would keep the buttons for ever.
    private void ForgetChoiceButtons()
    {
        foreach (MGButton button in _choiceButtons)
        {
            button.RemoveDataBindings(IncludeChildren: true);
        }

        _choiceButtons.Clear();
    }

    private MGButton CreateButton(string label, int index)
    {
        var button = new MGButton(Window, _ => SelectChoice(index))
        {
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        button.Padding = new(button.Padding.Left, Math.Max(ChoiceVerticalPadding, button.Padding.Top),
            button.Padding.Right, Math.Max(ChoiceVerticalPadding, button.Padding.Bottom));
        ApplyFontFamily(button.SetContent(label));
        return button;
    }

    /// <summary>One copy of the template per answer. A list the player could not answer is never shown: a copy that cannot be built, is
    /// disabled, hidden or out of the reach of the mouse or the focus gives up the template, for the whole list and the next ones, with one warning.
    /// The own state of the button is read, not the one it takes from its parents: the panel is still collapsed here.</summary>
    private void CreateButtonsFromTemplate(IReadOnlyList<string> labels)
    {
        for (int i = 0; i < labels.Count; i++)
        {
            int choiceIndex = i;
            MGElement built = null;
            MGButton button;
            try
            {
                button = (MGButton)_choiceTemplate.GetContent(Window, _choicesPanel, new DialogueChoiceItem(labels[i], i), x => built = x);
            }
            catch (Exception ex)
            {
                // Any exception: what the markup of a project declares is only converted here, such as a brush whose texture is missing,
                // and the question has to be answered whatever it is.
                GiveUpChoiceTemplate(built, $"an answer cannot be made with it ({ex.GetType().Name}: {ex.Message})");
                return;
            }

            if (!button.IsEnabled || button.Visibility != Visibility.Visible || !button.IsHitTestVisible || !button.CanHandleKeyboardInput)
            {
                GiveUpChoiceTemplate(button, "an answer made with it is disabled, hidden, or out of the reach of the mouse or the focus");
                return;
            }

            MGTextBlock text = button.Content == null ? button.SetContent(labels[i]) : button.Content as MGTextBlock;
            if (text != null)
            {
                text.Text = labels[i];
                ApplyFontFamily(text);
            }
            else if (!_isChoiceTextChecked)
            {
                ReportUnboundChoiceTemplate(button);
            }

            _isChoiceTextChecked = true;
            button.AddCommandHandler((_, _) => SelectChoice(choiceIndex));
            _choiceButtons.Add(button);
        }
    }

    private void GiveUpChoiceTemplate(MGElement lastBuilt, string problem)
    {
        ReportChoiceTemplate(problem);
        _choiceTemplate = null;
        lastBuilt?.RemoveDataBindings(IncludeChildren: true);
        ForgetChoiceButtons();
    }

    // The engine writes the answer in a TextBlock only. In another content with no binding, every answer would be the same.
    private void ReportUnboundChoiceTemplate(MGButton button)
    {
        HashSet<object> parts = new(button.TraverseVisualTree());
        if (!DataBindingManager.Bindings.Any(x => parts.Contains(x.TargetObject)))
        {
            Logs.WriteWarning(
                $"DialogueScreen: '{ChoiceTemplateName}' of the project's dialogue screen '{_replacementName}' (ProjectSettings.DialogueScreenAsset) "
                + "never shows the text of an answer: its content is not a TextBlock and has no binding. Bind a text inside it to the answer: "
                + "Text=\"{dataBinding:MGBinding Path=Text, Mode=OneTime}\".");
        }
    }

    private void ApplyFontFamily(MGTextBlock textBlock)
    {
        if (!string.IsNullOrEmpty(_fontFamily))
        {
            textBlock.FontFamily = _fontFamily;
        }
    }
}
