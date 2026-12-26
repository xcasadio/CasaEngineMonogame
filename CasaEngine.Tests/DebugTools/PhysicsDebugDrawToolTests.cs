using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Tests.Application;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

[Collection(ProjectEnvironmentCollection.Name)]
public class PhysicsDebugDrawToolTests
{
    private const string Id = "physics.debug_draw";

    private static (CasaEngineGame Game, PhysicsDebugViewRendererComponent View, DebugTool Tool) NewGame()
    {
        var rig = new HeadlessGameRig();
        var view = new PhysicsDebugViewRendererComponent(rig.Game);
        rig.Set(typeof(CasaEngineGame), "<PhysicsDebugViewRendererComponent>k__BackingField", view);
        Assert.True(rig.Game.DebugTools.TryFind(Id, out var tool));
        return (rig.Game, view, tool);
    }

    [Fact]
    public void TheDebugView_IsOffWhenItIsMade()
    {
        var (game, view, tool) = NewGame();

        Assert.False(view.DisplayPhysics);
        Assert.False(game.DebugTools.Read(tool).AsBool());
    }

    [Fact]
    public void TheTool_ReadsWhatTheGameWritesAndWritesTheComponent()
    {
        var (game, view, tool) = NewGame();

        view.DisplayPhysics = true;
        Assert.True(game.DebugTools.Read(tool).AsBool());

        Assert.True(game.DebugTools.TrySet(tool, DebugToolValue.Toggle(false)).Succeeded);
        Assert.False(view.DisplayPhysics);
    }

    [Fact]
    public void BeforeTheGameIsInitialized_TheToolIsUnavailable()
    {
        var game = new HeadlessGameRig().Game;
        Assert.True(game.DebugTools.TryFind(Id, out var tool));

        var result = game.DebugTools.TrySet(tool, DebugToolValue.Toggle(true));

        Assert.False(result.Succeeded);
        Assert.False(game.DebugTools.Read(tool).AsBool());
    }
}
