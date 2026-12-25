using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Rendering;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary>The drawings of scripts: how long they live, where they show, what turns them off.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class DebugDrawTests
{
    private readonly HeadlessGameRig _rig = new(GameplayExecutionPolicies.Runtime);
    private readonly DebugToolRegistry _tools;
    private readonly Line3dRendererComponent _lines;

    public DebugDrawTests()
    {
        _lines = new Line3dRendererComponent(_rig.Game);
        _rig.Set(typeof(CasaEngineGame), "<Line3dRendererComponent>k__BackingField", _lines);
        _rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
        _rig.UpdateWorld();
        _rig.Update();
        _tools = _rig.Game.DebugTools;
        _tools.IsEnabled = true;
    }

    private DebugDraw Draw => _rig.Game.DebugDraw;

    private RenderView View => _rig.Manager.GameViews[0];

    [Theory]
    [InlineData(30)]
    [InlineData(120)]
    public void ADrawing_LivesItsSecondsOfGameTime_AtAnyRate(int framesPerSecond)
    {
        float step = 1f / framesPerSecond;
        Draw.Line(Vector3.Zero, Vector3.One, Color.Red, new DebugDrawOptions(Seconds: 0.5f));

        float elapsed = 0f;
        while (Rendered(View) > 0 && elapsed < 2f)
        {
            _rig.Manager.UpdateWorld(new GameTime(TimeSpan.FromSeconds(elapsed), TimeSpan.FromSeconds(step)));
            elapsed += step;
        }

        Assert.InRange(elapsed, 0.5f - step, 0.5f + step);
    }

    [Fact]
    public void ADrawingWithoutDuration_LivesUntilTheNextFrameOfTheGame()
    {
        Draw.Line(Vector3.Zero, Vector3.One, Color.Red);
        Assert.Equal(1, Rendered(View));
        // No frame simulated, as in pause: it stays.
        Assert.Equal(1, Rendered(View));

        _rig.UpdateWorld();

        Assert.Equal(0, Rendered(View));
    }

    [Fact]
    public void EveryViewOfTheGame_ShowsTheDrawings()
    {
        var second = HeadlessGameRig.NewView("Second");
        _rig.Manager.ViewManager.Add(second);
        ((List<RenderView>)_rig.Manager.GameViews).Add(second);
        Draw.Box(new BoundingBox(Vector3.Zero, Vector3.One), Color.Red);

        Assert.Equal(12, Rendered(View));
        Assert.Equal(12, Rendered(second));
    }

    [Fact]
    public void Shapes_AreMadeOfLines()
    {
        Draw.Sphere(Vector3.Zero, 1f, Color.Red);
        Draw.Axes(Matrix.Identity, 1f);
        Draw.Text(Vector3.Zero, "text", Color.White);

        Assert.Equal(72 + 3, Rendered(View));
    }

    [Fact]
    public void ACategory_HasItsSwitch_AndAWrongNameGoesToOther()
    {
        Draw.Line(Vector3.Zero, Vector3.One, Color.Red, new DebugDrawOptions(Category: "ai"));
        Draw.Line(Vector3.Zero, Vector3.One, Color.Red, new DebugDrawOptions(Category: "Not A Name"));
        Draw.Line(Vector3.Zero, Vector3.One, Color.Red);
        Assert.True(_tools.TryFind("draw.script.ai", out var ai));
        Assert.True(_tools.TryFind("draw.script.other", out _));

        Assert.True(_tools.TrySet(ai, DebugToolValue.Toggle(false)).Succeeded);

        Assert.Equal(2, Rendered(View));
    }

    [Fact]
    public void TheDrawingsWithoutRoom_AreCounted()
    {
        for (int i = 0; i < DebugDrawStore.Capacity + 5; i++)
        {
            Draw.Line(Vector3.Zero, Vector3.One, Color.Red);
        }

        Assert.True(_tools.TryFind("draw.lost_shapes", out var lost));
        Assert.Equal("5", _tools.Read(lost).AsText());
        Assert.Equal(DebugDrawStore.Capacity, Rendered(View));
    }

    [Fact]
    public void WithTheToolsOff_NothingIsKeptNorAllocated()
    {
        Draw.Line(Vector3.Zero, Vector3.One, Color.Red, new DebugDrawOptions(Seconds: 10f));
        _tools.IsEnabled = false;
        var draw = Draw;
        var options = new DebugDrawOptions(Seconds: 1f, Category: "ai");
        var box = new BoundingBox(Vector3.Zero, Vector3.One);
        Assert.False(draw.IsActive);
        draw.Box(in box, Color.Red, in options);

        var before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            draw.Line(Vector3.Zero, Vector3.One, Color.Red, in options);
            draw.Box(in box, Color.Red, in options);
            draw.Sphere(Vector3.Zero, 1f, Color.Red, in options);
            draw.Text(Vector3.Zero, "text", Color.Red, in options);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(0, Rendered(View));
    }

    [Theory]
    [InlineData(0f, 0f, -5f, true, 320f, 180f)]
    [InlineData(0f, 0f, 5f, false, 0f, 0f)]
    public void AText_IsPlacedWhereItsPositionIsSeen(float x, float y, float z, bool seen, float pixelX, float pixelY)
    {
        var projection = Matrix.CreateLookAt(Vector3.Zero, Vector3.Forward, Vector3.Up)
                         * Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver2, 16f / 9f, 0.1f, 100f);

        Assert.Equal(seen, DebugDrawStore.TryProject(new Vector3(x, y, z), projection, 640, 360, out var pixel));
        Assert.Equal(new Vector2(pixelX, pixelY), pixel);
    }

    private int Rendered(RenderView view)
    {
        int before = _lines.PendingLineCount;
        _rig.Game.DebugDrawStore.RenderForView(view);
        return _lines.PendingLineCount - before;
    }
}
