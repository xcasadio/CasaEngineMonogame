using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>A draw error stops a play session of the editor, and is logged once elsewhere. The logs are global state.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GameDrawExceptionTests : IDisposable
{
    private readonly ErrorLogger _logger = new();

    public GameDrawExceptionTests() => Logs.AddLogger(_logger);

    public void Dispose() => Logs.RemoveLogger(_logger);

    [Fact]
    public void OutsidePlay_AnErrorOfEveryDraw_IsLoggedOnce_AndTheGameGoesOn()
    {
        var (rig, scopes) = NewRig(GameplayExecutionPolicies.Runtime);

        for (int frame = 0; frame < 10; frame++)
        {
            Draw(rig);
        }

        Assert.Contains("broken draw", Assert.Single(_logger.Errors));
        Assert.Empty(scopes);
    }

    [Fact]
    public void DuringPlay_TheErrorLeavesTheDraw_AfterTheRenderScopesAreClosed()
    {
        var (rig, scopes) = NewRig(GameplayExecutionPolicies.EditorSimulation);

        var exception = Assert.Throws<InvalidOperationException>(() => Draw(rig));

        Assert.Equal("broken draw", exception.Message);
        Assert.Empty(scopes);
    }

    [Fact]
    public void OnlyThePlayPolicies_PropagateDrawExceptions()
    {
        Assert.True(GameplayExecutionPolicies.EditorSimulation.PropagatesDrawExceptions);
        Assert.True(GameplayExecutionPolicies.EditorFullGame.PropagatesDrawExceptions);
        Assert.False(GameplayExecutionPolicies.Runtime.PropagatesDrawExceptions);
        Assert.False(GameplayExecutionPolicies.EditorPreview.PropagatesDrawExceptions);
        Assert.False(GameplayExecutionPolicies.EditorLivePreview.PropagatesDrawExceptions);
    }

    // A game without a device: the failing component draws before the pipeline, so nothing reaches the graphics device.
    private static (HeadlessGameRig Rig, List<World> Scopes) NewRig(GameplayExecutionPolicy policy)
    {
        var rig = new HeadlessGameRig(policy);
        var scopes = new List<World>();
        rig.Set(typeof(CasaEngineGame), "_renderScopeWorlds", scopes);
        rig.Set(typeof(CasaEngineGame), "_renderPipeline", RuntimeHelpers.GetUninitializedObject(typeof(RenderPipeline)));
        var view = HeadlessGameRig.NewView("main");
        view.World = HeadlessGameRig.NewWorld("drawn");
        rig.Manager.ViewManager.Add(view);
        rig.Game.Components.Add(new FailingDrawable());
        return (rig, scopes);
    }

    private static void Draw(HeadlessGameRig rig)
        => typeof(CasaEngineGame).GetMethod("Draw", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(rig.Game, System.Reflection.BindingFlags.DoNotWrapExceptions, null, new object[] { HeadlessGameRig.Time() }, null);

    private sealed class FailingDrawable : IGameComponent, IDrawable
    {
        public int DrawOrder => 0;
        public bool Visible => true;
        public event EventHandler<EventArgs>? DrawOrderChanged { add { } remove { } }
        public event EventHandler<EventArgs>? VisibleChanged { add { } remove { } }
        public void Initialize() { }
        public void Draw(GameTime gameTime) => throw new InvalidOperationException("broken draw");
    }

    private sealed class ErrorLogger : ILogger
    {
        public List<string> Errors { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) { }
        public void WriteError(string msg) => Errors.Add(msg);
    }
}
