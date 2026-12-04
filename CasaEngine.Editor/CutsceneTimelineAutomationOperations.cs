using System.Globalization;
using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices.Cutscenes;

namespace CasaEngine.Editor;

/// <summary>
/// The <c>resize</c> and <c>speed</c> operations of the <c>--cutscene-edit-ops</c> automation option (ADR-0177, P17). They do
/// what the timeline and the transport row do, without any mouse or keyboard input. <c>GameEditor</c> calls them from its
/// dispatch of the operations, and the tests call them directly. Each returns <c>done</c> or <c>refused: why</c>.
/// </summary>
internal static class CutsceneTimelineAutomationOperations
{
    private const string Done = "done";

    /// <summary>
    /// <c>resize:&lt;seconds&gt;</c>: writes the declared duration of the selected action, as a drag of the right edge of its bar
    /// would. Refused when the duration is not a number, when no action is selected, and when the document refuses it (an action
    /// without a declared duration, a duration that does not change, a play session of the editor).
    /// </summary>
    public static string Resize(CutsceneAssetInspectorPanel document, CutsceneEditOperation operation)
    {
        if (!CutsceneEditOperation.TryParseSeconds(operation.Argument, out double seconds))
        {
            return "refused: resize needs a duration in seconds, as resize:<seconds>";
        }

        var selected = document.SelectedAction;
        if (selected == null)
        {
            return "refused: no action is selected to resize";
        }

        string? refusal = document.ResizeActionTo(selected, seconds);
        return refusal == null ? Done : $"refused: {refusal}";
    }

    /// <summary>
    /// <c>speed:&lt;factor&gt;</c>: sets the playback speed of the document. Refused when the factor is not a number or is not
    /// one of <see cref="CutscenePreviewTransport.SupportedSpeeds"/>.
    /// </summary>
    public static string SetSpeed(CutsceneAssetInspectorPanel document, CutsceneEditOperation operation)
    {
        if (string.IsNullOrWhiteSpace(operation.Argument)
            || !float.TryParse(operation.Argument, NumberStyles.Float, CultureInfo.InvariantCulture, out float speed)
            || !document.SetPreviewSpeed(speed))
        {
            return "refused: speed needs one of 0.25, 0.5, 1 and 2, as speed:<factor>";
        }

        return Done;
    }
}
