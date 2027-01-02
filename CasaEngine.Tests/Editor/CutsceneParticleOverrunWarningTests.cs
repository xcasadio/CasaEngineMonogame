using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>ADR-0657: the editor warns about a particle change that nothing waits for and that outlasts the cutscene.</summary>
public sealed class CutsceneParticleOverrunWarningTests
{
    private static SetParticleParameterCutsceneActionData Change(float seconds, bool wait = false)
        => new() { EntityName = "Torch", Parameter = "density", Value = 2f, Duration = seconds, Wait = wait };

    private static WaitCutsceneActionData Wait(float seconds) => new() { Seconds = seconds };

    private static string[] Warnings(params CutsceneActionData[] actions)
    {
        var root = new SequenceCutsceneActionData();
        root.Actions.AddRange(actions);
        var asset = new CutsceneAsset { RootAction = root };
        var document = CutsceneReadOnlyDocumentBuilder.Build(asset);
        Assert.DoesNotContain(document.ValidationMessages, message => message.Severity == CutsceneValidationSeverity.Error);
        return document.ValidationMessages.Where(message => message.Message.Contains("past the end", StringComparison.Ordinal))
            .Select(message => message.Path).ToArray();
    }

    [Fact]
    public void AChangeLongerThanWhatRemains_IsNamed()
        => Assert.Equal(new[] { "root_action.actions[1]" }, Warnings(Wait(1f), Change(3f), Wait(1f)));

    [Fact]
    public void AChangeThatEndsInTime_OrIsWaitedFor_IsNotReported()
    {
        Assert.Empty(Warnings(Change(2f), Wait(2f)));
        Assert.Empty(Warnings(Wait(1f), Change(3f, wait: true)));
        Assert.Empty(Warnings(Change(0f)));
    }

    [Fact]
    public void AChangeInARepeat_IsMeasuredFromItsLastLap()
    {
        var repeat = new RepeatCutsceneActionData { Count = 3 };
        repeat.Actions.Add(Change(2f));
        repeat.Actions.Add(Wait(1f));

        Assert.Equal(new[] { "root_action.actions[0].actions[0]" }, Warnings(repeat));
    }

    [Fact]
    public void AChangeTakenOverByALaterOne_IsNotReported()
    {
        Assert.Empty(Warnings(Change(10f), Wait(2f), Change(0f), Wait(1f)));
        Assert.Empty(Warnings(Change(10f), Change(1f), Wait(1f)));

        var other = new SetParticleParameterCutsceneActionData { EntityName = "Torch", Parameter = "heat", Value = 1f };
        Assert.Equal(new[] { "root_action.actions[0]" }, Warnings(Change(10f), Wait(2f), other, Wait(1f)));
    }

    [Fact]
    public void NothingIsReported_WhenAnActionOfUnknownLengthRunsBesideTheChange()
    {
        var late = new SequenceCutsceneActionData();
        late.Actions.Add(Wait(5f));
        late.Actions.Add(Change(3f));
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(new WaitSignalCutsceneActionData { Name = "go" });
        parallel.Actions.Add(late);

        Assert.Empty(Warnings(parallel, Wait(1f)));
    }

    [Fact]
    public void AChangeAfterAnActionOfUnknownLength_IsStillNamed()
        => Assert.Equal(new[] { "root_action.actions[1]" },
            Warnings(new WaitSignalCutsceneActionData { Name = "go" }, Change(3f), Wait(1f)));

    [Fact]
    public void NothingIsReported_WhenTheEndCannotBeKnownBeforePlaying()
    {
        Assert.Empty(Warnings(Change(3f), new WaitSignalCutsceneActionData { Name = "go" }));

        var endless = new RepeatCutsceneActionData { Count = 0 };
        endless.Actions.Add(Wait(1f));
        Assert.Empty(Warnings(Change(3f), endless));
    }
}
