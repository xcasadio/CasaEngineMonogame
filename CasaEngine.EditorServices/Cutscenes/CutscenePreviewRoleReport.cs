using CasaEngine.Framework.Cutscenes;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// What the editor preview says when a cutscene cannot start because the game would have to give it something (ADR-0302,
/// ADR-0303). The preview plays the asset without bindings and without play parameters, so the director refuses it as Invalid
/// and its validation messages name each role that is not bound and each play parameter that is not supplied.
/// </summary>
public static class CutscenePreviewRoleReport
{
    private const string RolePathPrefix = "roles[";

    // The start of the message of the director for a play parameter that a MoveRelative names and nobody supplied.
    private const string ParameterMessagePrefix = "Play parameter '";

    /// <summary>
    /// The error messages about the roles (the ones whose path is <c>roles[i]</c>) followed by the reason a preview shows
    /// them, then the error messages about the play parameters followed by their reason; an empty string when the messages say
    /// nothing about a role or a play parameter. A cutscene that is invalid for another reason is reported as before.
    /// </summary>
    public static string Describe(IReadOnlyList<CutsceneValidationMessage> messages)
    {
        return Describe(messages, bindingUsed: false);
    }

    /// <summary>
    /// As <see cref="Describe(IReadOnlyList{CutsceneValidationMessage})"/>; when <paramref name="bindingUsed"/> is true, the play
    /// used the binding of a demo world (ADR-0313), and the reasons say that this binding lacks the role or the parameter.
    /// </summary>
    public static string Describe(IReadOnlyList<CutsceneValidationMessage> messages, bool bindingUsed)
    {
        ArgumentNullException.ThrowIfNull(messages);

        var text = new System.Text.StringBuilder();
        Append(text, messages, IsRoleMessage, bindingUsed
            ? "The Cutscene Binding of the preview world does not bind this role."
            : "The preview does not bind roles to entities.");
        Append(text, messages, IsParameterMessage, bindingUsed
            ? "The Cutscene Binding of the preview world does not give this play parameter."
            : "The preview does not supply play parameters.");
        return text.ToString().TrimEnd();
    }

    private static bool IsRoleMessage(CutsceneValidationMessage message)
        => message.Path.StartsWith(RolePathPrefix, StringComparison.Ordinal);

    private static bool IsParameterMessage(CutsceneValidationMessage message)
        => message.Message.StartsWith(ParameterMessagePrefix, StringComparison.Ordinal);

    private static void Append(System.Text.StringBuilder text, IReadOnlyList<CutsceneValidationMessage> messages, Func<CutsceneValidationMessage, bool> isAbout, string reason)
    {
        int start = text.Length;
        for (int index = 0; index < messages.Count; index++)
        {
            var message = messages[index];
            if (message.Severity == CutsceneValidationSeverity.Error && isAbout(message))
            {
                text.Append(message.Message).Append(' ');
            }
        }

        if (text.Length == start)
        {
            return;
        }

        text.Append(reason);
        text.Append(' ');
    }
}
