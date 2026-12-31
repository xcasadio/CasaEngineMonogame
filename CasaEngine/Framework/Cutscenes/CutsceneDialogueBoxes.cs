using CasaEngine.Core.Logging;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// The dialogue boxes a play of a <see cref="CutsceneDirector"/> opened (ADR-0569), among <see cref="World.DialogueBoxes"/>. They end
/// with the play. A play never takes the box of a script or of another play. A box the game closed, or whose view went away, is no
/// longer the one of the play, even when the game opens another of the same name.
/// </summary>
internal sealed class CutsceneDialogueBoxes
{
    private readonly World _world;
    private readonly Dictionary<string, DialogueScreen> _boxes = new(StringComparer.Ordinal);

    public CutsceneDialogueBoxes(World world)
    {
        _world = world;
    }

    /// <summary>
    /// Shows a line in the box of the action, which opens when it is not open. The action gives everything the box has, or its default
    /// from <see cref="DialogueBoxes.DefaultOptions"/>: a box that is open keeps nothing of its previous line.
    /// </summary>
    /// <param name="acceptsInput">Whether the box waits for the player.</param>
    /// <param name="screen">The box, or null when no view shows this world: a warning is logged then.</param>
    /// <param name="failure">Why the play cannot show the line, when this returns false; it reads after "ShowDialogue: ".</param>
    public bool TryShow(ShowDialogueCutsceneActionData action, DialogueLine line, bool acceptsInput, out DialogueScreen screen, out string failure)
    {
        DialogueBoxes boxes = _world.DialogueBoxes;
        screen = null;
        DialogueScreen open = boxes.Find(action.Box);
        if (open != null && !IsHeld(action.Box, open))
        {
            failure = NotOwned(action.Box);
            return false;
        }

        DialogueBoxOptions defaults = boxes.DefaultOptions;
        Rectangle? placement = action.Placement ?? defaults.Placement;
        DialogueAnchor anchor = placement == null ? defaults.Anchor : null;
        try
        {
            if (open != null && placement == null && anchor == null)
            {
                open.Placement = null;
                open.Anchor = null;
            }

            screen = boxes.Show(action.Box, line, new DialogueBoxOptions
            {
                Placement = placement,
                Anchor = anchor,
                AcceptsInput = acceptsInput,
                BlocksPlayer = action.BlocksPlayer,
                CharactersPerSecond = GetCharactersPerSecond(action),
            });
        }
        catch (Exception exception)
        {
            failure = $"the box '{action.Box}' cannot show its line: {exception.Message}";
            return false;
        }

        if (screen != null)
        {
            _boxes[action.Box] = screen;
        }

        failure = null;
        return true;
    }

    /// <summary>The typing speed of an action: its own, else the one of the default options, else 0.</summary>
    public float GetCharactersPerSecond(ShowDialogueCutsceneActionData action)
        => action.CharactersPerSecond ?? _world.DialogueBoxes.DefaultOptions.CharactersPerSecond ?? 0f;

    /// <summary>True while the box is open and shows this line.</summary>
    public bool IsShowing(string name, DialogueScreen screen, DialogueLine line)
        => ReferenceEquals(_world.DialogueBoxes.Find(name), screen) && ReferenceEquals(screen.Presenter.CurrentLine, line);

    /// <summary>
    /// Closes the box of that name with its closing animation. Without such a box, a warning is logged. False, with a reason that reads
    /// after "CloseDialogue: ", when the box is not one of the play. An exception of a handler of the game is logged: the play goes on.
    /// </summary>
    public bool TryClose(string name, out string failure)
    {
        failure = null;
        DialogueScreen open = _world.DialogueBoxes.Find(name);
        if (open == null)
        {
            Logs.WriteWarning($"CloseDialogue: no dialogue box '{name}' is open.");
            return true;
        }

        if (!IsHeld(name, open))
        {
            failure = NotOwned(name);
            return false;
        }

        _boxes.Remove(name);
        CloseBox(name, open);
        return true;
    }

    /// <summary>
    /// Closes the boxes of the play, at its end. An exception of a handler of the game is logged, so that the end of the play goes on.
    /// </summary>
    public void CloseAll()
    {
        while (_boxes.Count > 0)
        {
            string name;
            DialogueScreen screen;
            using (Dictionary<string, DialogueScreen>.Enumerator boxes = _boxes.GetEnumerator())
            {
                boxes.MoveNext();
                (name, screen) = boxes.Current;
            }

            _boxes.Remove(name);
            if (ReferenceEquals(_world.DialogueBoxes.Find(name), screen))
            {
                CloseBox(name, screen);
            }
        }
    }

    // The box is off, or plays its closing animation, before a handler of the game runs.
    private static void CloseBox(string name, DialogueScreen screen)
    {
        try
        {
            screen.Close();
        }
        catch (Exception exception)
        {
            Logs.WriteException(new Exception($"A handler threw while the dialogue box '{name}' of a cutscene closed.", exception));
        }
    }

    private static string NotOwned(string name) => $"the box '{name}' is open and was not opened by this play.";

    private bool IsHeld(string name, DialogueScreen screen)
        => _boxes.TryGetValue(name, out DialogueScreen held) && ReferenceEquals(held, screen);
}
