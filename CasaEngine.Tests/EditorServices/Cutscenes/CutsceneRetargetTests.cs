using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>Changing the entity of an action from the timeline (ADR-0314, P6): entity and time in one entry, refusals named.</summary>
public sealed class CutsceneRetargetTests
{
    private sealed class Rig
    {
        public required CutsceneEditSession Session { get; init; }

        public required AtCutsceneActionData At { get; init; }

        public required PlayClipCutsceneActionData Clip { get; init; }

        public required WaitCutsceneActionData Wait { get; init; }
    }

    // Parallel [ At 0.5 [ PlayClip $self ], Wait ]: the clip can be placed in time, the Wait has no entity.
    private static Rig CreateRig()
    {
        var clip = new PlayClipCutsceneActionData { EntityName = "$self", Clip = "Swing" };
        var at = new AtCutsceneActionData { Seconds = 0.5f };
        at.Actions.Add(clip);
        var wait = new WaitCutsceneActionData { Seconds = 1f };
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(at);
        parallel.Actions.Add(wait);
        var asset = new CutsceneAsset { RootAction = parallel };
        asset.Roles.AddRange(["self", "target"]);
        return new Rig { Session = new CutsceneEditSession(asset), At = at, Clip = clip, Wait = wait };
    }

    [Fact]
    public void ARoleToAnotherRole_ChangesTheEntityAndTheTime_InOneEntry_AndUndoGivesBothBack()
    {
        var rig = CreateRig();

        var command = CutsceneRetarget.TryCreate(rig.Session, rig.Clip, "$target", 1.0, out string error);

        Assert.NotNull(command);
        Assert.Equal(string.Empty, error);
        command!.Execute();
        Assert.Equal("$target", rig.Clip.EntityName);
        Assert.Equal(1.0f, rig.At.Seconds);

        command.Undo();
        Assert.Equal("$self", rig.Clip.EntityName);
        Assert.Equal(0.5f, rig.At.Seconds);
    }

    [Fact]
    public void ARoleToANamedEntity_AtTheSameTime_ChangesOnlyTheEntity()
    {
        var rig = CreateRig();

        var command = CutsceneRetarget.TryCreate(rig.Session, rig.Clip, "Prop", 0.5, out _);

        Assert.NotNull(command);
        command!.Execute();
        Assert.Equal("Prop", rig.Clip.EntityName);
        Assert.Equal(0.5f, rig.At.Seconds);
    }

    [Fact]
    public void AnActionWithoutAnEntity_IsRefused()
    {
        var rig = CreateRig();

        Assert.Null(CutsceneRetarget.TryCreate(rig.Session, rig.Wait, "$target", null, out string error));
        Assert.Equal("A Wait has no entity: it cannot change row.", error);
    }

    [Fact]
    public void TheSameEntityAtTheSameTime_IsRefused_AndAnEmptyEntityToo()
    {
        var rig = CreateRig();

        Assert.Null(CutsceneRetarget.TryCreate(rig.Session, rig.Clip, "$self", 0.5, out string same));
        Assert.Contains("already targets '$self'", same, StringComparison.Ordinal);
        Assert.Null(CutsceneRetarget.TryCreate(rig.Session, rig.Clip, " ", null, out string empty));
        Assert.Equal("The row has no entity to give to the action.", empty);
    }

    [Fact]
    public void ATimeTheActionCannotTake_RefusesTheWholeChange()
    {
        var rig = CreateRig();

        Assert.Null(CutsceneRetarget.TryCreate(rig.Session, rig.Clip, "$target", -1.0, out string error));
        Assert.Equal("$self", rig.Clip.EntityName);
        Assert.Equal("The time must be a number of seconds, not below 0.", error);
    }
}
