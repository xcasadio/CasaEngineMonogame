using CasaEngine.EditorServices;
using CasaEngine.Framework.Gameplay;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>A gameplay mode saved by the editor is loaded by the engine as it was.</summary>
public sealed class GameplayModeAssetRoundTripTests
{
    [Theory]
    [InlineData("Game.Rules.CaptureTheFlag")]
    [InlineData("")]
    public void AGameplayMode_ComesBack(string modeClassName)
    {
        var mode = new GameplayModeAsset { Name = "rules", ModeClassName = modeClassName };

        Assert.True(EditorAssetWriterService.TrySerializeAsset(mode, out var saved));
        var loaded = new GameplayModeAsset();
        loaded.Load(saved);

        Assert.Equal(mode.Id, loaded.Id);
        Assert.Equal("rules", loaded.Name);
        Assert.Equal(modeClassName, loaded.ModeClassName);
    }
}
