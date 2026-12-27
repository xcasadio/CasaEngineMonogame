using System;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.EditorServices.ScreenEditor.Xaml;

namespace CasaEngine.Editor.Controls;

/// <summary>Copy and paste of the editor panels, which say why they fail.</summary>
internal static class EditorClipboard
{
    /// <summary>Writes <paramref name="text"/> to the system clipboard; a failure is logged as a warning.</summary>
    public static void Copy(string text, Action<string> write = null, Action<string> warn = null)
    {
        write ??= System.Windows.Forms.Clipboard.SetText;
        try
        {
            write(text);
        }
        catch (Exception exception)
        {
            (warn ?? Logs.WriteWarning)($"The text could not be copied to the clipboard: {exception.Message}");
        }
    }

    /// <summary>Reads the screen node of the editor's node clipboard; false, with a warning, when it holds none.</summary>
    public static bool TryReadScreenNode(string content, out UIScreenDocument document, Action<string> warn = null)
    {
        string cause;
        try
        {
            document = new UIScreenXamlParser().Parse(content);
            if (document.Root != null)
            {
                return true;
            }

            cause = "it holds no element";
        }
        catch (Exception exception)
        {
            cause = exception.Message;
        }

        document = null;
        (warn ?? Logs.WriteWarning)($"The copied element could not be pasted: {cause}.");
        return false;
    }
}
