using CasaEngine.Editor;
using Xunit;

namespace CasaEngine.Tests.Editor;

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
}
