#nullable enable

using CasaEngine.Core.Logging;
using CasaEngine.Editor;
using CasaEngine.Editor.Log;
using CasaEngine.Engine.Environment;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Docking.Controls;
using MGUI.Core.UI.Docking.DockLayout;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The exit code of an automation run, read from a real editor built without its constructor: every requested step that is not
/// done gives 1, however many lines the log holds afterwards.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorAutomationExitCodeTests : IDisposable
{
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("casa-automation-");
    private readonly UninitializedGameEditor _editor = new();

    public EditorAutomationExitCodeTests()
    {
        EngineEnvironment.ProjectPath = _folder.FullName;
        EditorDiagnosticsBuffer.Clear();
        _editor.PrepareUpdate();
        _editor.Set("_automationPlaySmokeResults", new List<string>());
    }

    public void Dispose()
    {
        EditorDiagnosticsBuffer.Clear();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        _editor.Dispose();
        _folder.Delete(true);
    }

    [Fact]
    public void A_Run_Without_A_Failed_Step_Exits_With_Zero()
    {
        EditorDiagnosticsBuffer.Append(LogVerbosity.Warning, "[Automation] Kept 'x': it changed after the automation wrote it (remote control).");

        Assert.Equal(EditorAutomationOutcome.Success, ExitCode());
    }

    [Theory]
    [InlineData("TryApplyAutomationContentFolderSelection", "--content-folder", "../outside")]
    public void A_Refused_Step_Exits_With_One(string step, string option, string value)
    {
        _editor.Set("_automationOptions", EditorAutomationOptions.Parse([option, value]));

        _editor.Call(step, TimeSpan.Zero);

        Assert.Equal(EditorAutomationOutcome.Failure, ExitCode());
    }

    [Fact]
    public void An_Unknown_Panel_Exits_With_One()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 480);
        _editor.Set("_dockHost", new MGDockHost(window) { LayoutModel = new DockLayoutModel(new DockTabGroupNode()) });
        _editor.Set("_automationOptions", EditorAutomationOptions.Parse(["--activate-panel", "nope"]));

        _editor.Call("TryApplyAutomationDockPanelActivation", TimeSpan.Zero);

        Assert.Equal(EditorAutomationOutcome.Failure, ExitCode());
    }

    [Theory]
    [InlineData("TryApplyAutomationAssetOpen", "--open-asset", "../outside.material")]
    [InlineData("TryApplyAutomationParticleAssetCreate", "--create-particle-preset", "nope")]
    public void A_Refused_Asset_Step_Exits_With_One(string step, string option, string value)
    {
        string[] arguments = option == "--create-particle-preset"
            ? ["--create-particle-asset", "Particles", option, value]
            : [option, value];
        _editor.Set("_automationOptions", EditorAutomationOptions.Parse(arguments));

        _editor.Call(step, TimeSpan.Zero);

        Assert.Equal(EditorAutomationOutcome.Failure, ExitCode());
    }

    [Fact]
    public void An_Undo_Smoke_On_An_Asset_That_Did_Not_Open_Exits_With_One()
    {
        _editor.Set("_automationOptions", EditorAutomationOptions.Parse(["--document-undo-smoke"]));
        _editor.Set("_automationAssetOpenAttempted", true);

        _editor.Call("TryApplyAutomationDocumentUndoSmoke", TimeSpan.Zero);

        Assert.Equal(EditorAutomationOutcome.Failure, ExitCode());
    }

    [Fact]
    public void A_Failure_Stays_After_More_Lines_Than_The_Log_Keeps()
    {
        _editor.Set("_automationOptions", EditorAutomationOptions.Parse(["--open-asset", "../outside.material"]));
        _editor.Call("TryApplyAutomationAssetOpen", TimeSpan.Zero);

        for (int i = 0; i < 300; i++)
        {
            EditorDiagnosticsBuffer.Append(LogVerbosity.Info, $"line {i}");
        }

        Assert.Equal(EditorAutomationOutcome.Failure, ExitCode());
    }

    private int ExitCode() => (int)_editor.Call("ComputeAutomationExitCode")!;
}
