using System.Globalization;
using System.Text.Json;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary>Two periods compared, and the export of the measures.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class MeasurementComparisonTests : IDisposable
{
    private sealed class WorkComponent : EntityComponent
    {
        public Action Work { get; set; } = () => { };
        public override void Update(float elapsedTime) => Work();
        public override EntityComponent Clone() => new WorkComponent();
    }

    private readonly HeadlessGameRig _rig = new(GameplayExecutionPolicies.EditorFullGame);
    private readonly WorkComponent _component = new();
    private readonly DebugToolRegistry _tools = new() { IsEnabled = true };
    private readonly string _folder = Path.Combine(AppContext.BaseDirectory, "debug-tools-export-" + Guid.NewGuid().ToString("N"));
    private long _clock = 1;
    private int _frame;

    public MeasurementComparisonTests()
    {
        var view = HeadlessGameRig.NewView("Main");
        view.UIView = new FirstScreenTests.StubUIViewRuntime();
        _rig.Manager.ViewManager.Add(view);
        var world = HeadlessGameRig.NewWorld("First", "Camera");
        var entity = new Entity { Name = "Scripted" };
        entity.AddComponent(_component);
        world.AddEntity(entity);
        view.World = world;
        _rig.Manager.SetWorldToLoad(world);
        _rig.Game.Measurement = new MeasurementTools(
            _rig.Game, () => _clock, 1000, () => new DateTime(2026, 12, 25, 12, 30, 45));
        _rig.Game.Measurement.OutputFolder = _folder;
        _rig.Game.Measurement.ReadDevice = () => new MeasuredDevice("Test card", 640, 360, true);
        _rig.Game.Measurement.Register(_tools);
        Frame();
        Set("perf.period_seconds", DebugToolValue.Number(1));
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void AClearlyShorterStep_GivesTheDifference_AndNamesTheStep()
    {
        Measure("perf.measure_a", 10);
        Measure("perf.measure_b", 4);

        string comparison = Read("perf.comparison");

        Assert.Contains("Frame: observed difference -6.000 ms (B minus A, in median).", comparison);
        Assert.Contains("update/world/entities: -6.000 ms", comparison);
        Assert.Contains("Vertical sync is on", comparison);
    }

    [Fact]
    public void TheSameFrames_GiveTheirSpreadAndNoVerdict()
    {
        Measure("perf.measure_a", 10);
        Measure("perf.measure_b", 10);

        string comparison = Read("perf.comparison");
        Assert.Contains("median 10.00 ms, half of the frames between 10.00 and 10.00 ms", comparison);
        Assert.Contains("Frame: observed difference 0.000 ms (B minus A, in median).", comparison);
        Assert.DoesNotContain("prov", comparison);
        Assert.DoesNotContain("significant", comparison);
        Assert.DoesNotContain("update/world/entities:", comparison);
    }

    [Fact]
    public void ARestartOfTheMeasure_GivesAAndBUp_SinceTheirStepsMayNotMatch()
    {
        Measure("perf.measure_a", 10);
        Set("perf.measure", DebugToolValue.Toggle(false));
        Set("perf.measure", DebugToolValue.Toggle(true));

        Measure("perf.measure_b", 10);

        string comparison = Read("perf.comparison");
        Assert.Contains("A and B were given up: the measure was restarted.", comparison);
        Assert.DoesNotContain("Frame:", comparison);
    }

    [Fact]
    public void AWorldChange_GivesThePeriodUp_AndItsReasonIsSaid()
    {
        Assert.True(Run("perf.measure_a").Succeeded);
        Work(10);
        Frame();

        _rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("Second", "Camera"));
        Frame();

        Assert.Contains("Period A was given up: the world changed.", Read("perf.comparison"));
        Assert.False(IsPending("perf.measure_a"));
    }

    [Fact]
    public void APause_GivesThePeriodUp()
    {
        Assert.True(Run("perf.measure_a").Succeeded);
        Frame();

        _rig.Game.SimulationClock.Pause();
        Frame();

        Assert.Contains("given up: the game was paused.", Read("perf.comparison"));
    }

    [Fact]
    public void APeriod_IsPendingUntilItsTimeIsOver()
    {
        Assert.True(Run("perf.measure_a").Succeeded);
        Work(100);
        Frame();
        Assert.True(IsPending("perf.measure_a"));

        for (var i = 0; i < 10; i++)
        {
            Frame();
        }

        Assert.False(IsPending("perf.measure_a"));
    }

    [Fact]
    public void TheExport_WritesDotsInTheOutputFolderOnly_AndReadsBackTheSame()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        try
        {
            Measure("perf.measure_a", 10);

            Assert.True(Run("perf.export").Succeeded);

            string[] files = Read("perf.last_export").Split('\n');
            Assert.Equal(2, files.Length);
            Assert.All(files, file => Assert.Equal(_folder, Path.GetDirectoryName(file)));
            string[] lines = File.ReadAllLines(files[0]);
            Assert.StartsWith("set,frame,frame_ms,update", lines[0]);
            string[] a = lines.Where(line => line.StartsWith("A,", StringComparison.Ordinal)).ToArray();
            Assert.NotEmpty(a);
            Assert.All(a, line => Assert.Equal(lines[0].Split(',').Length, line.Split(',').Length));
            Assert.Equal(10f, float.Parse(a[1].Split(',')[2], CultureInfo.InvariantCulture));
            using var json = JsonDocument.Parse(File.ReadAllText(files[1]));
            Assert.Equal("Test card", json.RootElement.GetProperty("graphics_adapter").GetString());
            Assert.Equal(640, json.RootElement.GetProperty("width").GetInt32());
            var set = json.RootElement.GetProperty("sets")[1];
            Assert.Equal("A", set.GetProperty("name").GetString());
            Assert.Equal(a.Length, set.GetProperty("frames").GetInt32());
            Assert.Equal(10f, set.GetProperty("median_ms").GetSingle());

            Assert.True(Run("perf.export").Succeeded);
            Assert.DoesNotContain(files[0], Read("perf.last_export").Split('\n'));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    // Frames of a given work, one in five a millisecond longer, until the period is over.
    private void Measure(string id, int milliseconds)
    {
        _frame = 0;
        Assert.True(Run(id).Succeeded);
        for (var guard = 0; IsPending(id) && guard < 2000; guard++)
        {
            Work(milliseconds + (_frame++ % 5 == 4 ? 1 : 0));
            Frame();
        }

        Assert.False(IsPending(id));
    }

    private void Work(int milliseconds) => _component.Work = () => _clock += milliseconds;

    private void Frame()
    {
        _rig.Update();
        _rig.Draw();
    }

    private DebugTool Find(string id)
    {
        Assert.True(_tools.TryFind(id, out var tool), id);
        return tool;
    }

    private void Set(string id, DebugToolValue value) => Assert.True(_tools.TrySet(Find(id), value).Succeeded);

    private DebugToolResult Run(string id) => _tools.TryRun(Find(id));

    private bool IsPending(string id) => _tools.IsPending((DebugAction)Find(id), out _);

    private string Read(string id)
    {
        _clock += 300;
        return _tools.Read(Find(id)).AsText();
    }
}
