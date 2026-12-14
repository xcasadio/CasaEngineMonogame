using System;
using CasaEngine.Editor.Controls;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Inspector;

/// <summary>
/// Gives the <see cref="MGInspector"/> of a document view its remembered state: the expanded groups and the label column width
/// kept under a key (the kind of the document, "texture", "staticmodel"...) in <see cref="EditorInspectorSettings"/>. The settings
/// are the ones shared by every inspector of the editor, written by the editor (<see cref="EntityDetailsPanel.SaveSharedInspectorSettingsWhenDue"/>).
/// </summary>
internal static class DocumentInspectorSettings
{
    /// <summary>Applies the remembered state of <paramref name="key"/> to <paramref name="inspector"/>, and remembers the label
    /// column width the user drags it to. Call it again after the project changed: the settings are the ones of the current project.</summary>
    public static void Attach(MGInspector inspector, string key)
    {
        ArgumentNullException.ThrowIfNull(inspector);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        EditorInspectorSettings settings = EntityDetailsPanel.GetSharedInspectorSettings();
        inspector.ExpansionStore = settings.GetExpansionStore(key);
        if (settings.TryGetLabelColumnWidth(key, out int width))
        {
            inspector.LabelColumnWidth = width;
        }
    }

    /// <summary>Remembers the label column width of <paramref name="inspector"/> under <paramref name="key"/> when it changes.</summary>
    public static void RememberLabelColumnWidth(MGInspector inspector, string key)
    {
        ArgumentNullException.ThrowIfNull(inspector);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        inspector.LabelColumnWidthChanged += (_, _) =>
        {
            if (inspector.LabelColumnWidth > 0)
            {
                EntityDetailsPanel.GetSharedInspectorSettings().SetLabelColumnWidth(key, inspector.LabelColumnWidth);
            }
        };
    }
}
