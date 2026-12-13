#nullable enable

using System;
using CasaEngine.Editor.Controls.Timeline;
using MGUI.Core.UI;
using MGUI.Shared.Input.Keyboard;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Editor.Controls.Cutscenes;

/// <summary>What a key of the cutscene timeline asked the document to do (ADR-0280, P12 and P14).</summary>
internal enum CutsceneTimelineKeyAction
{
    PlayPause,
    GoToStart,
    GoToEnd,
    StepForward,
    StepBack,
    NudgeForward,
    NudgeBack,
}

/// <summary>
/// The last request made from the keyboard while the timeline has the focus: its kind, the time it aims at when it has one,
/// and whether the document accepted it (with the reason when it did not).
/// </summary>
internal sealed record CutsceneTimelineKeyRequest(CutsceneTimelineKeyAction Action, double? TargetSeconds, bool Accepted, string? Refusal);

/// <summary>
/// The generic timeline control, with the keys of the cutscene timeline (ADR-0280, P13). The left and right arrows reach an element
/// as navigation actions that MGUI takes before any key event: this control treats them itself, as the world viewport does, so
/// that the focus stays on the timeline and does not go to a neighbour. The space bar, Home and End reach it as key events, after
/// the shortcuts of the generic control. Both ways end in one method of the panel, which says whether the key is taken.
/// </summary>
internal sealed class CutsceneTimelineControl : TimelineControl
{
    private readonly Func<Keys, bool, bool> _handleKey;

    /// <param name="handleKey">Receives a key and whether Alt is down, and returns true when the key is taken.</param>
    internal CutsceneTimelineControl(MGWindow window, int trackRowHeight, Func<Keys, bool, bool> handleKey)
        : base(window, verticalScroll: true, preciseHitTest: true, trackRowHeight: trackRowHeight, rulerDragScrub: true, keepGrabOffset: true, trackChange: true, multiSelect: true)
    {
        ArgumentNullException.ThrowIfNull(handleKey);
        _handleKey = handleKey;
        KeyboardHandler.Pressed += OnKeyPressed;
    }

    public override bool TryHandleNavigationAction(UINavigationAction action)
    {
        // A key of the list is always taken, whether the document accepts the request or not: the timeline keeps the focus.
        return action switch
        {
            UINavigationAction.MoveLeft => _handleKey(Keys.Left, KeyboardHandler.Tracker.IsAltDown),
            UINavigationAction.MoveRight => _handleKey(Keys.Right, KeyboardHandler.Tracker.IsAltDown),
            _ => false,
        };
    }

    private void OnKeyPressed(object? sender, BaseKeyPressedEventArgs e)
    {
        if (e.IsHandled || e.Key is not (Keys.Space or Keys.Home or Keys.End))
        {
            return;
        }

        if (_handleKey(e.Key, KeyboardHandler.Tracker.IsAltDown))
        {
            e.SetHandledBy(this, false);
        }
    }
}
