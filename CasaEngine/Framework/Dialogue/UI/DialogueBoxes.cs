using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Dialogue.Presentation;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.Yarn;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.UI;

namespace CasaEngine.Framework.Dialogue.UI;

/// <summary>
/// The named dialogue boxes of a world and the values their lines show (ADR-0569): <see cref="Scene.World.World.DialogueBoxes"/>.
/// A box opens on the active view of the game. It is never modal and has no close button. It has its own
/// <see cref="DialogueService"/>, which <see cref="DialogueScreen.Presenter"/> gives.
/// <para/>
/// A box closes and is forgotten when the world is cleared, and when its view goes away, which happens when another world is
/// installed. <see cref="Values"/> is kept until the world is cleared: a game that resumes a sleeping world opens its boxes again on
/// <see cref="GameManager.WorldResumed"/>.
/// </summary>
public sealed class DialogueBoxes
{
    private readonly Scene.World.World _world;
    private readonly Dictionary<string, Box> _boxes = new(StringComparer.Ordinal);
    private DialogueBoxOptions _defaultOptions = new();
    private bool _isMissingInputReported;

    internal DialogueBoxes(Scene.World.World world)
    {
        _world = world;
    }

    /// <summary>Gives the interface the boxes open on, in place of the active view of the game: a preview of the editor sets it. When it
    /// gives null, no box opens, without a warning.</summary>
    internal Func<IUIViewRuntime> ViewSource { get; set; }

    /// <summary>The values the lines of these boxes show with <c>[value=name/]</c>.</summary>
    public DialogueValues Values { get; } = new();

    /// <summary>What a box takes, when it opens, for the options that are not given. Changing it leaves the open boxes as they are.</summary>
    public DialogueBoxOptions DefaultOptions
    {
        get => _defaultOptions;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            CheckPlace(value, nameof(value));
            _defaultOptions = value;
        }
    }

    /// <summary>Shows a line written with its markup, as <see cref="YarnLineTextParser.Parse"/> reads it. See
    /// <see cref="Show(string, DialogueLine, DialogueBoxOptions)"/>.</summary>
    public DialogueScreen Show(string name, string text, DialogueBoxOptions options = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Show(name, YarnLineTextParser.Parse(text), options);
    }

    /// <summary>
    /// Shows <paramref name="line"/> in the box <paramref name="name"/>: opens it, or shows the next line when it is open. The options
    /// given to an open box apply before the line, except the font and the opening animation. A box that is closing is taken off,
    /// and a new one opens.
    /// </summary>
    /// <returns>The box, or null with a warning when it cannot open: no active view of the game shows this world, or the world is
    /// cleared.</returns>
    /// <exception cref="FormatException">The markup of the line is invalid: nothing changes.</exception>
    /// <exception cref="ArgumentException">The name is empty, or the options have a placement and an anchor: nothing changes.</exception>
    public DialogueScreen Show(string name, DialogueLine line, DialogueBoxOptions options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(line);
        CheckPlace(options, nameof(options));
        DialogueRevealSchedule.Validate(line);

        if (_boxes.TryGetValue(name, out Box box))
        {
            if (!box.Screen.IsClosing)
            {
                Apply(box.Screen, options);
                ReportMissingInput(name, box.Screen);
                box.Service.ShowLine(line);
                return box.Screen;
            }

            TakeOff(box);
        }

        return Open(name, line, options);
    }

    /// <summary>The open box of this name, or null. A box that is closing is no longer found.</summary>
    public DialogueScreen Find(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return _boxes.TryGetValue(name, out Box box) && !box.Screen.IsClosing ? box.Screen : null;
    }

    /// <summary>Closes the box of this name with its closing animation (<see cref="DialogueScreen.Close"/>).</summary>
    /// <returns>False when no box of this name is open.</returns>
    public bool Close(string name)
    {
        DialogueScreen screen = Find(name);
        screen?.Close();
        return screen != null;
    }

    /// <summary>Ends at once what every box is doing (<see cref="DialogueScreen.Settle"/>).</summary>
    internal void Settle()
    {
        if (_boxes.Count == 0)
        {
            return;
        }

        foreach (Box box in _boxes.Values.ToArray())
        {
            box.Screen.Settle();
        }
    }

    /// <summary>Takes every box off at once and forgets the values: the world is cleared.</summary>
    internal void Clear()
    {
        while (_boxes.Count > 0)
        {
            using Dictionary<string, Box>.ValueCollection.Enumerator boxes = _boxes.Values.GetEnumerator();
            boxes.MoveNext();
            TakeOff(boxes.Current);
        }

        Values.Clear();
    }

    private DialogueScreen Open(string name, DialogueLine line, DialogueBoxOptions options)
    {
        CasaEngineGame game = _world.Game;
        bool isCleared = _world.IsBeingCleared || _world.IsCleared;
        IUIViewRuntime view = isCleared ? null : ViewSource != null ? ViewSource() : game?.GameManager?.GetActiveGameView(_world)?.UIView;
        if (view == null && ViewSource != null && !isCleared)
        {
            return null;
        }

        if (view == null)
        {
            Logs.WriteWarning(isCleared
                ? $"DialogueBoxes: the box '{name}' is not shown: the world is cleared."
                : $"DialogueBoxes: the box '{name}' is not shown: no active view of the game shows the world '{_world.Name}'.");
            return null;
        }

        var box = new Box(name, view);
        string fontFamily = options?.FontFamily ?? _defaultOptions.FontFamily;
        Action requestClose = () => TakeOff(box);
        box.Screen = game.AssetContentManager == null
            ? new DialogueScreen(box.Service, requestClose, fontFamily) { ShowCloseButton = false, HidesTitleBar = true }
            : new DialogueScreen(box.Service, requestClose, fontFamily, game.AssetContentManager) { ShowCloseButton = false, HidesTitleBar = true };
        box.Screen.Modal = false;
        box.Screen.Values = Values;
        box.Screen.OpenAnimation = options?.OpenAnimation ?? _defaultOptions.OpenAnimation;
        Apply(box.Screen, _defaultOptions);
        Apply(box.Screen, options);
        ReportMissingInput(name, box.Screen);

        // Its view takes its screens off when it goes away.
        box.Screen.Hidden = () => Forget(box);
        box.Service.ShowLine(line);
        _boxes.Add(name, box);
        try
        {
            view.PushScreen(box.Screen);
        }
        catch
        {
            // The push may fail once the box is on the stack.
            TakeOff(box);
            throw;
        }

        return box.Screen;
    }

    private void TakeOff(Box box)
    {
        box.View.RemoveScreen(box.Screen);
        Forget(box);
    }

    /// <summary>The box left its view. Does nothing the second time. An exception of a handler of the end of the dialogue is logged:
    /// the view goes on taking the box off, and the other boxes after it.</summary>
    private void Forget(Box box)
    {
        if (box.IsForgotten)
        {
            return;
        }

        // First: a handler of the end of the dialogue may open a box of the same name.
        box.IsForgotten = true;
        _boxes.Remove(box.Name);

        // Stops the runner that plays in the box, if any, which closes the service. A handler of that end may have started another
        // dialogue on it, which goes on.
        bool isEndTold = false;
        void OnStateChanged(object sender, DialogueStateChangedEventArgs e) => isEndTold |= e.CurrentState == DialogueRuntimeState.Closed;
        box.Service.StateChanged += OnStateChanged;
        try
        {
            box.Screen.Dispose();
        }
        catch (Exception exception)
        {
            // The handler that threw was told the end, if that is what it was called for.
            isEndTold |= box.Service.State == DialogueRuntimeState.Closed;
            ReportHandler(box, exception);
        }

        box.Service.StateChanged -= OnStateChanged;
        if (isEndTold)
        {
            return;
        }

        try
        {
            box.Service.Close();
        }
        catch (Exception exception)
        {
            ReportHandler(box, exception);
        }
    }

    private static void ReportHandler(Box box, Exception exception)
        => Logs.WriteException(new Exception($"A handler threw at the end of the dialogue of the box '{box.Name}'.", exception));

    private void ReportMissingInput(string name, DialogueScreen screen)
    {
        if (_isMissingInputReported || !screen.AcceptsInput || _world.Game?.UIInputMapping != null)
        {
            return;
        }

        _isMissingInputReported = true;
        Logs.WriteWarning(
            $"DialogueBoxes: the box '{name}' waits for keys, but the project has no UIInputMapping: no key continues its lines. Set UIInputMapping in the project, or AcceptsInput to false.");
    }

    private static void Apply(DialogueScreen screen, DialogueBoxOptions options)
    {
        if (options == null)
        {
            return;
        }

        if (options.Placement != null)
        {
            screen.Anchor = null;
            screen.Placement = options.Placement;
        }
        else if (options.Anchor != null)
        {
            screen.Placement = null;
            screen.Anchor = options.Anchor;
        }

        // Not "?? the value of the screen": both read true while the box shows choices, whatever they were set to.
        if (options.AcceptsInput is { } acceptsInput)
        {
            screen.AcceptsInput = acceptsInput;
        }

        if (options.BlocksPlayer is { } blocksPlayer)
        {
            screen.BlocksPlayer = blocksPlayer;
        }

        screen.CharactersPerSecond = options.CharactersPerSecond ?? screen.CharactersPerSecond;
        screen.CloseAnimation = options.CloseAnimation ?? screen.CloseAnimation;
    }

    private static void CheckPlace(DialogueBoxOptions options, string parameterName)
    {
        if (options is { Placement: not null, Anchor: not null })
        {
            throw new ArgumentException("The options of a dialogue box have a Placement or an Anchor, not both.", parameterName);
        }
    }

    /// <summary>One open box.</summary>
    private sealed class Box(string name, IUIViewRuntime view)
    {
        public string Name { get; } = name;
        public IUIViewRuntime View { get; } = view;
        public DialogueService Service { get; } = new();
        public DialogueScreen Screen { get; set; }
        public bool IsForgotten { get; set; }
    }
}
