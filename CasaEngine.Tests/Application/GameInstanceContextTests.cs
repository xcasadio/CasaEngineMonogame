using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using Xunit;

namespace CasaEngine.Tests.Application;

/// <summary>What a game instance receives at its start, and how a host gives the object.</summary>
public class GameInstanceContextTests
{
    private sealed class EmptyGameInstance : GameInstance
    {
    }

    private static CasaEngineGame NewGame() => (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));

    [Fact]
    public void TheContext_NeverGivesNullArgumentsNorANullProjectPath()
    {
        var context = new GameInstanceContext(NewGame(), null!, null!, GameStartMode.FullGame, isInEditor: false);

        Assert.Empty(context.LaunchArguments);
        Assert.Equal(string.Empty, context.ProjectPath);
    }

    [Fact]
    public void TheContext_GivesWhatItReceived()
    {
        var game = NewGame();

        var context = new GameInstanceContext(game, ["--track", "2"], "C:/Project", GameStartMode.OpenWorld, isInEditor: true);

        Assert.Same(game, context.Game);
        Assert.Equal(["--track", "2"], context.LaunchArguments);
        Assert.Equal("C:/Project", context.ProjectPath);
        Assert.Equal(GameStartMode.OpenWorld, context.StartMode);
        Assert.True(context.IsInEditor);
    }

    [Fact]
    public void TheContext_NeedsAGame()
    {
        Assert.Throws<ArgumentNullException>(() => new GameInstanceContext(null!, [], string.Empty, GameStartMode.FullGame, false));
    }

    [Fact]
    public void TheFactory_IsNullByDefault_AndIsCopiedByClone()
    {
        var context = new EngineRuntimeContext(new ProjectSettings(), string.Empty, _ => null);
        Assert.Null(context.GameInstanceFactory);

        Func<GameInstance> factory = () => new EmptyGameInstance();
        context.GameInstanceFactory = factory;

        Assert.Same(factory, context.Clone().GameInstanceFactory);
        Assert.Same(factory, context.CloneWithWindowInputSource(null!).GameInstanceFactory);
    }
}
