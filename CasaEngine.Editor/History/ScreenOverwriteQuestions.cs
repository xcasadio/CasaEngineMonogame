using System;
using System.Collections.Generic;

namespace CasaEngine.Editor.History;

/// <summary>
/// The questions asked before a save overwrites screen files that another program changed, and what is said when
/// screens stay unsaved. Pure: the conflict test and the question itself are injected, so it is tested without MGUI.
/// </summary>
internal static class ScreenOverwriteQuestions
{
    public static void Run(IEnumerable<string> screens, Func<string, bool> isInConflict,
        Action<string, Action<bool>> ask, Action proceed)
    {
        var waiting = new Queue<string>();
        foreach (string screen in screens)
        {
            if (isInConflict(screen))
            {
                waiting.Enqueue(screen);
            }
        }

        AskNext();

        void AskNext()
        {
            if (waiting.TryDequeue(out string screen))
            {
                Ask(screen);
            }
            else
            {
                proceed();
            }
        }

        // A "Yes" covers the version the question was about: if the files changed since, the question comes back.
        void Ask(string screen) => ask(screen, overwrite =>
        {
            if (overwrite && isInConflict(screen))
            {
                Ask(screen);
            }
            else
            {
                AskNext();
            }
        });
    }

    /// <summary>Null when every document was saved.</summary>
    public static string DescribeUnsaved(IReadOnlyList<string> documentNames)
        => documentNames.Count == 0
            ? null
            : $"Not saved: {string.Join(", ", documentNames)}. See logs.read for the reason, or save in the editor."
              + " A file changed on disk is only overwritten from there.";
}
