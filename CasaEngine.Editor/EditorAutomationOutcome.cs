using System;
using System.Collections.Generic;

namespace CasaEngine.Editor;

/// <summary>
/// The process exit code of an editor automation run, so that a script can check its outcome without parsing the
/// diagnostics: 0 when every requested step succeeded, 1 when one failed, 2 when the run timed out.
/// </summary>
internal static class EditorAutomationOutcome
{
    public const int Success = 0;
    public const int Failure = 1;
    public const int TimedOut = 2;

    /// <param name="stepFailed">A requested step was not done (<c>GameEditor.ReportAutomationStep</c>).</param>
    public static int ComputeExitCode(bool stepFailed, IReadOnlyList<string> playSmokeResults, bool timedOut)
    {
        if (timedOut)
        {
            return TimedOut;
        }

        if (stepFailed)
        {
            return Failure;
        }

        for (int i = 0; i < playSmokeResults.Count; i++)
        {
            if (playSmokeResults[i] != null && playSmokeResults[i].StartsWith("FAIL", StringComparison.Ordinal))
            {
                return Failure;
            }
        }

        return Success;
    }
}
