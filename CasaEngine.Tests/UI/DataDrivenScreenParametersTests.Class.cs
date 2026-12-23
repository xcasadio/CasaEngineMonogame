using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Tests.Scripting;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>The class a screen names in <c>screen_class_name</c> (ADR-0426). The test assembly stands for the one of the game.</summary>
public sealed partial class DataDrivenScreenParametersTests
{
    [Fact]
    public void AScreenThatNamesItsClass_IsAnInstanceOfIt_AndHoldsItsEnvelopeUntilItCloses()
    {
        var (assets, screen) = Create(Classed(typeof(RuledScreen).FullName));

        Assert.IsType<RuledScreen>(screen);
        _windows[screen] = screen.BuildWindow(_desktop);
        Show(screen);
        Click(screen, "btnReset");
        Assert.Equal("quit", Assert.Single(_calls));
        Assert.Equal(0, assets.CollectUnreferenced());

        Close(screen);
        Assert.Equal(1, assets.CollectUnreferenced());
    }

    [Fact]
    public void AScreenWithoutClass_IsADataDrivenScreen()
        => Assert.Equal(typeof(DataDrivenScreen), Create(Classed(null)).Screen.GetType());

    [Theory]
    [InlineData("Game.Missing", "no public top-level type has this full name")]
    [InlineData("CasaEngine.Tests.Scripting.StatefulEntityScriptStub", "is not a CasaEngine.Framework.UI.DataDrivenScreen")]
    public void AWrongClass_FailsTheOpening_AndGivesTheEnvelopeBack(string className, string expected)
    {
        var assets = Assets(Classed(className), out var id);

        string error = Assert.Throws<ScriptTypeResolutionException>(() => DataDrivenScreen.Create(assets, id, Context(_players.Service), null)).Message;

        Assert.Contains("screen_class_name", error);
        Assert.Contains(className, error);
        Assert.Contains("menu.uiscreen", error);
        Assert.Contains(expected, error);
        Assert.Equal(1, assets.CollectUnreferenced());
    }

    [Fact]
    public void AClassThatIsNoText_FailsTheLoad()
    {
        var envelope = Envelope("");
        envelope["screen_class_name"] = 3;

        Assert.Contains("'screen_class_name' must be a string", LoadFails(envelope));
    }

    [Fact]
    public void AClassBuiltByCode_SaysItHasNoEnvelope()
        => Assert.Contains("has no envelope", Assert.Throws<InvalidOperationException>(() => new RuledScreen().BuildWindow(_desktop)).Message);

    [Theory]
    [InlineData(null)]
    [InlineData("Game.ModeSelectScreen")]
    public void TheClass_IsWrittenOnlyWhenTheScreenNamesOne(string? className)
    {
        Assert.True(EditorAssetJsonSerializer.TrySerialize(Load(Classed(className)), out var document));

        Assert.Equal(className, (string?)document["screen_class_name"]);
        Assert.Equal(className != null, document.ContainsKey("screen_class_name"));
        Assert.Equal(className ?? "", Load(document).ScreenClassName);
    }

    private static JObject Classed(string? className, string parameters = "")
    {
        var envelope = Opener("""{ "type": "quit" }""", parameters);
        if (className != null)
        {
            envelope["screen_class_name"] = className;
        }

        return envelope;
    }

    private AssetContentManager Assets(JObject envelope, out string id)
    {
        var asset = Load(envelope);
        asset.FileName = "menu.uiscreen";
        var assets = new AssetContentManager { RuntimeContext = new EngineRuntimeContext(new ProjectSettings(), _root, _ => null) };
        assets.Register(asset.Id, asset).Dispose();
        id = asset.Id.ToString();
        return assets;
    }

    private (AssetContentManager Assets, DataDrivenScreen Screen) Create(JObject envelope, CasaEngineGame? game = null, params (string Name, string Value)[] parameters)
    {
        var assets = Assets(envelope, out string id);
        return (assets, DataDrivenScreen.Create(assets, id, Context(_players.Service), parameters.ToDictionary(pair => pair.Name, pair => pair.Value)));
    }
}

/// <summary>A class of a game, found by its full name like the ones of a gameplay assembly.</summary>
public class RuledScreen : DataDrivenScreen
{
}
