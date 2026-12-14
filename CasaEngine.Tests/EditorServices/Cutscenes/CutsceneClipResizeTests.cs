using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>Resizing the bar of a PlayClip writes its speed (ADR-0314, P7).</summary>
public sealed class CutsceneClipResizeTests
{
    private static (CutsceneEditSession Session, PlayClipCutsceneActionData Clip) CreateSession(bool loop = false, float startSeconds = 0f)
    {
        var clip = new PlayClipCutsceneActionData { EntityName = "$self", Clip = "Swing", Loop = loop, StartSeconds = startSeconds };
        var root = new SequenceCutsceneActionData();
        root.Actions.Add(clip);
        return (new CutsceneEditSession(new CutsceneAsset { RootAction = root }), clip);
    }

    [Fact]
    public void ResizingTheBar_WritesTheSpeed_FromTheClipLengthOverTheAlignedDuration_AndUndoGivesItBack()
    {
        var (session, clip) = CreateSession();

        var command = CutsceneActionDuration.TryCreateClipResize(session, clip, 0.75, 1.5, out string error);

        Assert.NotNull(command);
        Assert.Equal(string.Empty, error);
        command!.Execute();
        Assert.Equal(2f, clip.Speed, 4);
        command.Undo();
        Assert.Equal(1f, clip.Speed);
    }

    [Fact]
    public void AFixedStart_IsTakenOffTheClipLength()
    {
        var (session, clip) = CreateSession(startSeconds: 0.5f);

        CutsceneActionDuration.TryCreateClipResize(session, clip, 0.5, 1.5, out _)!.Execute();

        Assert.Equal(2f, clip.Speed, 4);
    }

    [Fact]
    public void AClipThatLoops_HasNoRightEdge_AndIsRefused()
    {
        var (session, clip) = CreateSession(loop: true);

        Assert.False(CutsceneActionDuration.ResizesClipSpeed(clip));
        Assert.True(CutsceneActionDuration.ResizesClipSpeed(new PlayClipCutsceneActionData()));
        Assert.False(CutsceneActionDuration.ResizesClipSpeed(new WaitCutsceneActionData()));
        Assert.Null(CutsceneActionDuration.TryCreateClipResize(session, clip, 1.0, 1.5, out string error));
        Assert.Equal("A clip that loops has no end: it cannot be resized.", error);
    }

    [Fact]
    public void AnUnknownClipLength_IsRefusedAtTheRelease()
    {
        var (session, clip) = CreateSession();

        Assert.Null(CutsceneActionDuration.TryCreateClipResize(session, clip, 1.0, null, out string error));
        Assert.StartsWith("The length of the clip is not known", error, StringComparison.Ordinal);
        Assert.Equal(1f, clip.Speed);
    }

    [Fact]
    public void TheSameSpeed_OrAStartPastTheEnd_IsRefused()
    {
        var (session, clip) = CreateSession();
        Assert.Null(CutsceneActionDuration.TryCreateClipResize(session, clip, 1.5, 1.5, out string same));
        Assert.Equal("The clip already has this duration.", same);

        var (pastSession, past) = CreateSession(startSeconds: 2f);
        Assert.Null(CutsceneActionDuration.TryCreateClipResize(pastSession, past, 1.0, 1.5, out string after));
        Assert.Equal("The clip starts at or after its end: there is nothing to resize.", after);
    }
}
