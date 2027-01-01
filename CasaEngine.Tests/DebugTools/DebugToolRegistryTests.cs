using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.Rendering;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.Audio;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

[Collection(ProjectEnvironmentCollection.Name)]
public class DebugToolRegistryTests
{
    private sealed class CapturingLogger : ILogger
    {
        public List<string> Errors { get; } = [];

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) { }
        public void WriteError(string msg) => Errors.Add(msg);
    }

    private sealed class Model
    {
        public bool Flag;
        public float Speed = 1f;
        public int Choice;
        public Vector3 Position;
        public int Runs;
    }

    [Fact]
    public void AnAvailabilityThatThrows_IsAReason_LoggedOncePerTool()
    {
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        var registry = new DebugToolRegistry();
        var tool = new DebugToggle("test.broken", "Broken", "Test", "Throws.", () => false, _ => { })
        {
            Unavailable = () => throw new InvalidOperationException("boom"),
        };
        registry.Register(tool);

        string first = registry.UnavailableReason(tool);
        string second = registry.UnavailableReason(tool);
        Logs.RemoveLogger(logger);

        Assert.Contains("boom", first);
        Assert.Equal(first, second);
        Assert.Single(logger.Errors, error => error.Contains("test.broken"));
    }

    [Fact]
    public void AToolThatWasThereBeforeTheSession_AndWasRemovedDuringIt_ComesBack()
    {
        var model = new Model();
        var registry = new DebugToolRegistry();
        var first = Toggle(model, "test.first");
        var second = Toggle(model, "test.second");
        registry.Register(first);
        registry.Register(second);
        registry.BeginSession();

        registry.Unregister(first);
        registry.Register(Toggle(model, "test.first"));
        int version = registry.Version;
        registry.EndSession();

        Assert.Equal([first, second], registry.Tools);
        Assert.True(registry.TryFind("test.first", out var found));
        Assert.Same(first, found);
        Assert.NotEqual(version, registry.Version);
    }

    private static DebugToggle Toggle(Model model, string id = "test.flag")
        => new(id, "Flag", "Test", "A flag.", () => model.Flag, value => model.Flag = value);

    private static DebugNumber Number(Model model, string id = "test.speed")
        => new(id, "Speed", "Test", "A speed.", 0.05f, 1f, "x", () => model.Speed, value => model.Speed = value);

    private static DebugChoice Choice(Model model)
        => new("test.choice", "Choice", "Test", "A choice.", ["first", "second"], () => model.Choice, value => model.Choice = value);

    private static DebugVector Vector(Model model)
        => new("test.position", "Position", "Test", "A position.", () => model.Position, value => model.Position = value);

    private static DebugAction Action(Model model)
        => new("test.run", "Run", "Test", "An action.", count => model.Runs += count, 600, () => false);

    [Fact]
    public void ANewRegistry_IsOffWithTheMenuOnF10()
    {
        var registry = new DebugToolRegistry();

        Assert.True(registry.IsAvailable);
        Assert.False(registry.IsEnabled);
        Assert.Equal(Keys.F10, registry.MenuKey);
        Assert.Empty(registry.Tools);
    }

    [Fact]
    public void ADuplicateId_IsRefusedAndTheFirstToolStays()
    {
        var registry = new DebugToolRegistry();
        var first = Toggle(new Model());
        registry.Register(first);
        int version = registry.Version;

        var error = Assert.Throws<ArgumentException>(() => registry.Register(Toggle(new Model())));

        Assert.Contains("test.flag", error.Message);
        Assert.Same(first, Assert.Single(registry.Tools));
        Assert.Equal(version, registry.Version);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Test.Flag")]
    [InlineData("test..flag")]
    [InlineData(".test")]
    [InlineData("test flag")]
    public void AnInvalidId_IsRefused(string id)
    {
        var registry = new DebugToolRegistry();

        Assert.Throws<ArgumentException>(() => registry.Register(Toggle(new Model(), id)));
        Assert.Empty(registry.Tools);
    }

    [Fact]
    public void AnInvalidDescription_IsRefused()
    {
        var registry = new DebugToolRegistry();

        Assert.Throws<ArgumentException>(() => registry.Register(new DebugToggle("a.b", " ", "Test", "Help.", () => false, _ => { })));
        Assert.Throws<ArgumentException>(() => registry.Register(new DebugNumber("a.b", "A", "Test", "Help.", 1f, 1f, "", () => 1f, _ => { })));
        Assert.Throws<ArgumentException>(() => registry.Register(new DebugNumber("a.b", "A", "Test", "Help.", 0f, float.PositiveInfinity, "", () => 1f, _ => { })));
        Assert.Throws<ArgumentException>(() => registry.Register(new DebugChoice("a.b", "A", "Test", "Help.", [], () => 0, _ => { })));
        Assert.Throws<ArgumentException>(() => registry.Register(new DebugChoice("a.b", "A", "Test", "Help.", ["x", "x"], () => 0, _ => { })));
        Assert.Throws<ArgumentException>(() => registry.Register(new DebugAction("a.b", "A", "Test", "Help.", _ => { }, 0)));
        Assert.Empty(registry.Tools);
    }

    [Fact]
    public void EveryKind_ReadsAndWritesItsValue()
    {
        var model = new Model();
        var registry = new DebugToolRegistry();
        var toggle = Toggle(model);
        var number = Number(model);
        var choice = Choice(model);
        var vector = Vector(model);
        var readout = new DebugReadout("test.text", "Text", "Test", "A text.", () => "hello");
        var action = Action(model);
        foreach (var tool in new DebugTool[] { toggle, number, choice, vector, readout, action })
        {
            registry.Register(tool);
        }

        Assert.True(registry.TrySet(toggle, DebugToolValue.Toggle(true)).Succeeded);
        Assert.True(registry.TrySet(number, DebugToolValue.Number(0.25f)).Succeeded);
        Assert.True(registry.TrySet(choice, DebugToolValue.Choice(1)).Succeeded);
        Assert.True(registry.TrySet(vector, DebugToolValue.Vector(new Vector3(1, 2, 3))).Succeeded);
        Assert.True(registry.TryRun(action, 3).Succeeded);

        Assert.True(registry.Read(toggle).AsBool());
        Assert.Equal(0.25f, registry.Read(number).AsNumber());
        Assert.Equal(1, registry.Read(choice).AsChoice());
        Assert.Equal(new Vector3(1, 2, 3), registry.Read(vector).AsVector());
        Assert.Equal("hello", registry.Read(readout).AsText());
        Assert.Equal(DebugToolKind.Action, registry.Read(action).Kind);
        Assert.Equal(3, model.Runs);
        Assert.True(registry.TryFind("test.speed", out var found));
        Assert.Same(number, found);
    }

    [Fact]
    public void AWrongKind_ChangesNothing()
    {
        var model = new Model();
        var registry = new DebugToolRegistry();
        var toggle = Toggle(model);
        var readout = new DebugReadout("test.text", "Text", "Test", "A text.", () => "hello");
        registry.Register(toggle);
        registry.Register(readout);

        Assert.False(registry.TrySet(toggle, DebugToolValue.Number(1f)).Succeeded);
        Assert.False(registry.TrySet(readout, DebugToolValue.Text("other")).Succeeded);
        Assert.False(registry.TryRun(toggle).Succeeded);
        Assert.False(model.Flag);
    }

    [Theory]
    [InlineData(3f)]
    [InlineData(0.01f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void ANumberOutOfItsBounds_IsRefusedWithTheBoundsAndTheCurrentValue(float value)
    {
        var model = new Model { Speed = 0.5f };
        var registry = new DebugToolRegistry();
        var number = Number(model);
        registry.Register(number);

        var result = registry.TrySet(number, DebugToolValue.Number(value));

        Assert.False(result.Succeeded);
        Assert.Contains("0.05", result.Error);
        Assert.Contains("1", result.Error);
        Assert.Contains("0.5", result.Error);
        Assert.Equal(0.5f, model.Speed);
    }

    [Fact]
    public void ANonFiniteVector_AnUnknownChoiceAndABadCount_AreRefused()
    {
        var model = new Model();
        var registry = new DebugToolRegistry();
        var vector = Vector(model);
        var choice = Choice(model);
        var action = Action(model);
        registry.Register(vector);
        registry.Register(choice);
        registry.Register(action);

        Assert.False(registry.TrySet(vector, DebugToolValue.Vector(new Vector3(0, float.NaN, 0))).Succeeded);
        var refused = registry.TrySet(choice, DebugToolValue.Choice(2));
        Assert.False(refused.Succeeded);
        Assert.Contains("second", refused.Error);
        Assert.False(registry.TrySet(choice, DebugToolValue.Choice(-1)).Succeeded);
        Assert.False(registry.TryRun(action, 0).Succeeded);
        Assert.False(registry.TryRun(action, 601).Succeeded);
        Assert.Equal(Vector3.Zero, model.Position);
        Assert.Equal(0, model.Choice);
        Assert.Equal(0, model.Runs);
    }

    [Fact]
    public void AnUnavailableTool_IsNotChangedAndSaysWhy()
    {
        var model = new Model();
        var registry = new DebugToolRegistry();
        var toggle = new DebugToggle("test.flag", "Flag", "Test", "A flag.", () => model.Flag, value => model.Flag = value)
        {
            Unavailable = () => "No session runs.",
        };
        registry.Register(toggle);

        var result = registry.TrySet(toggle, DebugToolValue.Toggle(true));

        Assert.False(result.Succeeded);
        Assert.Contains("No session runs.", result.Error);
        Assert.False(model.Flag);
    }

    [Fact]
    public void AToolThatIsNotRegistered_IsRefused()
    {
        var registry = new DebugToolRegistry();
        var model = new Model();
        registry.Register(Toggle(model));

        Assert.False(registry.TrySet(Toggle(model), DebugToolValue.Toggle(true)).Succeeded);
        Assert.False(model.Flag);
    }

    [Fact]
    public void AToolThatThrows_GivesAnErrorAndIsLoggedOnce()
    {
        var registry = new DebugToolRegistry();
        var toggle = new DebugToggle("test.broken", "Broken", "Test", "Throws.",
            () => throw new InvalidOperationException("read broke"), _ => throw new InvalidOperationException("write broke"));
        var action = new DebugAction("test.boom", "Boom", "Test", "Throws.", _ => throw new InvalidOperationException("run broke"), 1);
        registry.Register(toggle);
        registry.Register(action);
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            var set = registry.TrySet(toggle, DebugToolValue.Toggle(true));
            var run = registry.TryRun(action);
            var read = registry.Read(toggle);
            registry.Read(toggle);

            Assert.False(set.Succeeded);
            Assert.Contains("write broke", set.Error);
            Assert.False(run.Succeeded);
            Assert.Contains("run broke", run.Error);
            Assert.Equal(DebugToolKind.Readout, read.Kind);
            Assert.Contains("read broke", read.AsText());
            Assert.Equal(1, logger.Errors.Count(error => error.Contains("test.broken")));
            Assert.Equal(1, logger.Errors.Count(error => error.Contains("test.boom")));
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }
    }

    [Fact]
    public void TwoRegistries_AreIndependent()
    {
        var first = new DebugToolRegistry();
        var second = new DebugToolRegistry();
        var firstModel = new Model();
        var secondModel = new Model();
        var toggle = Toggle(firstModel);
        first.Register(toggle);
        second.Register(Toggle(secondModel));

        first.TrySet(toggle, DebugToolValue.Toggle(true));

        Assert.True(firstModel.Flag);
        Assert.False(secondModel.Flag);
        Assert.NotSame(new HeadlessGameRig().Game.DebugTools, new HeadlessGameRig().Game.DebugTools);
    }

    [Fact]
    public void TheEndOfASession_RemovesTheToolsOfTheGameAndResetsThoseOfTheEngine()
    {
        var engine = new Model { Speed = 0.5f };
        var registry = new DebugToolRegistry();
        var toggle = Toggle(engine, "engine.flag");
        var number = Number(engine, "engine.speed");
        registry.Register(toggle);
        registry.Register(number);

        registry.BeginSession();
        var game = Toggle(new Model(), "game.flag");
        registry.Register(game);
        registry.TrySet(toggle, DebugToolValue.Toggle(true));
        registry.TrySet(number, DebugToolValue.Number(1f));
        int version = registry.Version;
        registry.EndSession();

        Assert.Equal([toggle, number], registry.Tools);
        Assert.False(registry.TryFind("game.flag", out _));
        Assert.NotEqual(version, registry.Version);
        Assert.False(engine.Flag);
        Assert.Equal(0.5f, engine.Speed);
    }

    [Fact]
    public void WithoutASession_TheEndDoesNothing()
    {
        var registry = new DebugToolRegistry();
        registry.Register(Toggle(new Model()));

        registry.EndSession();

        Assert.Single(registry.Tools);
    }

    [Fact]
    public void TheEndOfASession_KeepsNoReferenceToTheGame()
    {
        var registry = new DebugToolRegistry();
        registry.BeginSession();
        var reference = RegisterGameTool(registry);

        registry.EndSession();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(reference.IsAlive);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference RegisterGameTool(DebugToolRegistry registry)
    {
        var model = new Model();
        var toggle = Toggle(model, "game.flag");
        registry.Register(toggle);
        registry.Read(toggle);
        return new WeakReference(model);
    }

    [Fact]
    public void TheSessionOfAHostedGame_IsTheScopeOfTheToolsOfTheGame()
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.EditorFullGame);
        var view = HeadlessGameRig.NewView("Main");
        rig.Manager.ViewManager.Add(view);
        rig.AddServices(new FakeAudioBackend());
        rig.Game.OutputDevices = null;

        rig.Game.BeginGameSession(new HeadlessGameRig.StandInHost(view));
        rig.Game.DebugTools.Register(Toggle(new Model(), "game.flag"));
        rig.Game.EndGameSession();

        Assert.False(rig.Game.DebugTools.TryFind("game.flag", out _));
    }

    [Fact]
    public void ToolsOff_TheHooksOfTheFrame_CostNoAllocation()
    {
        var game = new HeadlessGameRig().Game;
        _ = game.DebugTools;
        var time = HeadlessGameRig.Time();
        Frame();

        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 1000; frame++)
        {
            Frame();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Same(time, game.SimulationClock.BeginFrame(time, 0f));

        void Frame()
        {
            game.SimulationClock.BeginFrame(time, 0f);
            game.UpdateDebugInputCapture();
            game.UpdateDebugTools(default, default);
            game.UpdateDebugMenu(time);
            game.DrawDebugMenu();
        }
    }

    [Fact]
    public void ToolsOff_CostNoAllocationPerFrame()
    {
        var game = new HeadlessGameRig().Game;
        var registry = game.DebugTools;
        registry.Register(Toggle(new Model(), "game.flag"));
        int seen = 0;

        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 1000; frame++)
        {
            if (game.DebugTools.IsEnabled)
            {
                seen++;
            }

            seen += game.DebugTools.Version + game.DebugTools.Tools.Count;
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(seen > 0);
    }
}
