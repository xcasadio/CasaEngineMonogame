using CasaEngine.Framework.Cutscenes;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// What the editor preview says when a cutscene that declares roles cannot start (ADR-0302). The preview plays the asset
/// without bindings, so the director refuses it as Invalid and its validation messages name each role that is not bound.
/// </summary>
public static class CutscenePreviewRoleReport
{
    private const string RolePathPrefix = "roles[";

    /// <summary>
    /// The error messages about the roles (the ones whose path is <c>roles[i]</c>) followed by the reason a preview shows
    /// them, or an empty string when the messages say nothing about a role. A cutscene that is invalid for another reason
    /// is reported as before.
    /// </summary>
    public static string Describe(IReadOnlyList<CutsceneValidationMessage> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);

        var text = new System.Text.StringBuilder();
        for (int index = 0; index < messages.Count; index++)
        {
            var message = messages[index];
            if (message.Severity == CutsceneValidationSeverity.Error && message.Path.StartsWith(RolePathPrefix, StringComparison.Ordinal))
            {
                text.Append(message.Message).Append(' ');
            }
        }

        return text.Length == 0 ? string.Empty : text.Append("The preview does not bind roles to entities.").ToString();
    }
}
