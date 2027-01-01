using System;
using System.IO;
using CasaEngine.Editor.Runtime;

public class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        var automationOptions = CasaEngine.Editor.EditorAutomationOptions.Parse(args);
        try
        {
            using var game = new CasaEngine.Editor.GameEditor(automationOptions);
            game.Run();
        }
        catch (Exception ex)
        {
            string preferredPath = !string.IsNullOrWhiteSpace(automationOptions.DiagnosticsOutputPath)
                ? automationOptions.DiagnosticsOutputPath
                : Path.Combine(Environment.CurrentDirectory, EditorCrashReport.FileName);

            EditorCrashReport.Write(ex, preferredPath, Path.GetDirectoryName(EditorPreferencesStore.DefaultFilePath));
            throw;
        }
    }
}