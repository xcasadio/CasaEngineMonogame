using CasaEngine.Editor;
using CasaEngine.Editor.Log;
using CasaEngine.Engine.Environment;
using Xunit;

namespace CasaEngine.Tests.Editor;

[Collection(ProjectEnvironmentCollection.Name)]
public class EditorAutomationOutcomeTests
{
    [Theory]
    [InlineData(new[] { "--save-project", "--projet" }, true)]
    [InlineData(new[] { "--projet" }, false)]
    [InlineData(new[] { "--save-project" }, false)]
    public void StartFailed_OnlyInAnAutomationRunWithAnUnreadableOption(string[] args, bool expected)
    {
        Assert.Equal(expected, EditorAutomationOutcome.StartFailed(EditorAutomationOptions.Parse(args)));
    }

    [Fact]
    public void ComputeExitCode_IsZero_WhenEveryStepSucceeded()
    {
        Assert.Equal(EditorAutomationOutcome.Success, EditorAutomationOutcome.ComputeExitCode(stepFailed: false, new[] { "PASS - play session started" }, timedOut: false));
    }

    [Fact]
    public void ComputeExitCode_IsOne_WhenARequestedStepFailed()
    {
        Assert.Equal(EditorAutomationOutcome.Failure, EditorAutomationOutcome.ComputeExitCode(stepFailed: true, Array.Empty<string>(), timedOut: false));
    }

    [Fact]
    public void ComputeExitCode_IsOne_WhenAPlaySmokeCheckFailed()
    {
        Assert.Equal(EditorAutomationOutcome.Failure, EditorAutomationOutcome.ComputeExitCode(stepFailed: false, new[] { "PASS - a", "FAIL - play never reached running state" }, timedOut: false));
    }

    [Fact]
    public void ComputeExitCode_IsTwo_WhenTheRunTimedOutWithoutAFailedStep()
    {
        Assert.Equal(EditorAutomationOutcome.TimedOut, EditorAutomationOutcome.ComputeExitCode(stepFailed: false, Array.Empty<string>(), timedOut: true));
    }

    [Fact]
    public void ComputeExitCode_IsOne_WhenTheRunTimedOutWithAStepNotDone()
    {
        Assert.Equal(EditorAutomationOutcome.Failure, EditorAutomationOutcome.ComputeExitCode(stepFailed: true, Array.Empty<string>(), timedOut: true));
    }

    /// <summary>A binary file the automation edited is restored only while it still holds what the automation wrote.</summary>
    [Theory]
    [InlineData(true, false, "original")]
    [InlineData(true, true, "changed by the author")]
    [InlineData(false, true, "changed by the author")]
    public void Restore_OfAnImage_KeepsAChangeMadeAfterTheAutomationWroteIt(bool automationWrote, bool authorChanged, string expected)
    {
        string directory = Path.Combine(Path.GetTempPath(), "casa-automation-restore-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string fullPath = Path.Combine(directory, "hero.texture");
        string diagnostics = Path.Combine(directory, "diagnostics.txt");
        string previousProjectPath = EngineEnvironment.ProjectPath;
        EngineEnvironment.ProjectPath = directory;
        using var editor = new UninitializedGameEditor();
        try
        {
            editor.PrepareUpdate();
            editor.Set("_automationOptions", EditorAutomationOptions.Parse(["--diagnostics-out", diagnostics]));
            File.WriteAllText(fullPath, "original");
            var snapshots = (Dictionary<string, byte[]>)editor.Get("_automationEditedFileByteSnapshots")!;
            snapshots.Add(fullPath, File.ReadAllBytes(fullPath));
            if (automationWrote)
            {
                File.WriteAllText(fullPath, "written by the automation");
                editor.Call("RecordAutomationWrittenFile", fullPath);
            }

            if (authorChanged)
            {
                File.WriteAllText(fullPath, "changed by the author");
            }

            editor.Call("RestoreAutomationEditedFilesIfNeeded");

            Assert.Equal(expected, File.ReadAllText(fullPath));
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousProjectPath;
            EditorDiagnosticsBuffer.Clear();
            Directory.Delete(directory, recursive: true);
        }
    }
}
