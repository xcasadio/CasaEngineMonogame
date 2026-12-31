#nullable enable

using System;
using MGUI.Core.UI;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Editor.Controls.Timeline.Playback;

/// <summary>Space in the focused viewport of a document plays or pauses its preview, with the timeline closed too (ADR-0550).</summary>
internal static class TimelineViewportKey
{
    /// <summary>
    /// <paramref name="playPause"/> is read at each press; null means the viewport has nothing to play and leaves the key alone.
    /// The arrows stay with the camera.
    /// </summary>
    public static void Attach(MGElement viewport, Func<Action?> playPause)
    {
        viewport.KeyboardHandler.Pressed += (_, e) =>
        {
            if (e.IsHandled || e.Key != Keys.Space || viewport.KeyboardHandler.Tracker.IsControlDown || playPause() is not { } action)
            {
                return;
            }

            var desktop = viewport.GetDesktop();
            if (desktop.ShouldCaptureGameplayInput() || desktop.ActiveModalWindows.Count > 0)
            {
                return;
            }

            action();
            e.SetHandledBy(viewport, false);
        };
    }
}
