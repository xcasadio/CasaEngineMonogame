using System.Collections;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Scripting.Coroutines;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.DebugTools;

/// <summary>The running coroutines and the cutscene, read as texts.</summary>
public sealed class ScriptReadoutTests
{
    private const float Step = 0.1f;

    private readonly World _world = new() { Name = "Level" };
    private double _now;
    private int _reads;
    private long _frame;

    private ScriptReadouts Readouts() => new(() =>
    {
        _reads++;
        return _world;
    }, () => _now);

    [Fact]
    public void AWait_IsDescribed_WithItsOwnerAndItsTime()
    {
        var readouts = Readouts();
        Assert.Equal("No coroutine is running.", readouts.CoroutinesText());

        _world.CoroutineManager.StartCoroutine(Wait(), this, "open the door");
        Run();
        _now = 1;
        var text = readouts.CoroutinesText();

        Assert.Contains("open the door", text);
        Assert.Contains("WaitForSeconds", text);
        Assert.Contains("s left", text);
    }

    [Fact]
    public void ACutscene_IsDescribed_WhileItPlaysAndOnceItIsOver()
    {
        var readouts = Readouts();
        Assert.Equal("No cutscene.", readouts.CutsceneText());

        var root = new SequenceCutsceneActionData();
        root.Actions.Add(new WaitCutsceneActionData { Seconds = 0.3f });
        _world.CutsceneDirector.Play(new CutsceneAsset { Name = "Intro", RootAction = root });
        Run();
        _now = 1;
        Assert.StartsWith("Intro: Playing", readouts.CutsceneText());

        for (int i = 0; i < 20; i++)
        {
            Run();
        }

        _now = 2;
        Assert.Equal("Intro: Completed", readouts.CutsceneText());
    }

    [Fact]
    public void NothingIsComputed_UntilItIsRead_AndAtMostFourTimesASecond()
    {
        var readouts = Readouts();
        Assert.Equal(0, _reads);

        readouts.CoroutinesText();
        _now = 0.1;
        readouts.CoroutinesText();
        Assert.Equal(1, _reads);

        _now = 0.3;
        readouts.CoroutinesText();
        Assert.Equal(2, _reads);
    }

    private void Run() => _world.CoroutineManager.Update(new CoroutineUpdateContext(Step, Step, 1f, ++_frame));

    private static IEnumerator Wait()
    {
        yield return new WaitForSeconds(5f);
    }
}
