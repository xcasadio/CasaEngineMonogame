using CasaEngine.Framework.UserSettings;
using Xunit;

namespace CasaEngine.Tests.UserSettings;

/// <summary>The active values of the player settings (ADR-0406), without a file.</summary>
public class UserSettingsServiceTests
{
    private static UserSettingsService Service(out List<string> changes)
    {
        var asset = new UserSettingsAsset();
        asset.Add(UserSettingDefinition.Choice("game.speed", new[] { "slow", "normal", "fast" }, "normal"));
        asset.Add(UserSettingDefinition.Boolean("game.hints", true));
        var service = new UserSettingsService();
        service.Declare(asset);
        var names = new List<string>();
        service.SettingChanged += names.Add;
        changes = names;
        return service;
    }

    [Fact]
    public void EverySetting_StartsAtItsDefault()
    {
        var service = Service(out _);

        Assert.Equal("normal", service.GetValue("game.speed"));
        Assert.True(service.GetBoolean("game.hints"));
        Assert.Equal("true", service.GetValue("game.hints"));
        Assert.Equal(new[] { "game.speed", "game.hints" }, service.Settings.Select(setting => setting.Name));
    }

    [Fact]
    public void AChange_IsReadAtOnce_AndRaisesTheEventOnce_AfterTheValueIsActive()
    {
        var service = Service(out var changes);
        string seen = null;
        service.SettingChanged += name => seen = service.GetValue(name);

        service.SetValue("game.speed", "fast");

        Assert.Equal("fast", service.GetValue("game.speed"));
        Assert.Equal("fast", seen);
        Assert.Equal(new[] { "game.speed" }, changes);
    }

    [Fact]
    public void TheValueItAlreadyHas_RaisesNothing()
    {
        var service = Service(out var changes);

        service.SetValue("game.speed", "normal");
        service.SetBoolean("game.hints", true);
        service.Reset("game.speed");
        service.ResetAll();

        Assert.Empty(changes);
    }

    [Fact]
    public void ABoolean_IsChangedByItsTypeOrByItsText()
    {
        var service = Service(out var changes);

        service.SetBoolean("game.hints", false);
        Assert.Equal("false", service.GetValue("game.hints"));
        service.SetValue("game.hints", "true");
        Assert.True(service.GetBoolean("game.hints"));
        Assert.Equal(new[] { "game.hints", "game.hints" }, changes);
    }

    [Fact]
    public void Reset_GivesTheDefaultBack_AndLeavesTheOthersAlone()
    {
        var service = Service(out var changes);
        service.SetValue("game.speed", "slow");
        service.SetBoolean("game.hints", false);
        changes.Clear();

        service.Reset("game.speed");

        Assert.Equal("normal", service.GetValue("game.speed"));
        Assert.False(service.GetBoolean("game.hints"));
        Assert.Equal(new[] { "game.speed" }, changes);

        service.ResetAll();
        Assert.True(service.GetBoolean("game.hints"));
        Assert.Equal(new[] { "game.speed", "game.hints" }, changes);
    }

    [Fact]
    public void AnUnknownName_ARefusedValue_AndAWrongType_Throw_AndChangeNothing()
    {
        var service = Service(out var changes);

        Assert.Contains("game.sped", Assert.Throws<ArgumentException>(() => service.GetValue("game.sped")).Message);
        Assert.Throws<ArgumentException>(() => service.SetValue("game.sped", "fast"));
        Assert.Throws<ArgumentException>(() => service.Reset("game.sped"));
        Assert.Throws<ArgumentException>(() => service.GetDefinition("game.sped"));
        Assert.Contains("slow, normal, fast", Assert.Throws<ArgumentException>(() => service.SetValue("game.speed", "Fast")).Message);
        Assert.Throws<ArgumentException>(() => service.SetValue("game.speed", null));
        Assert.Throws<ArgumentException>(() => service.GetBoolean("game.speed"));
        Assert.Throws<ArgumentException>(() => service.SetBoolean("game.speed", true));
        Assert.False(service.IsDeclared("game.sped"));
        Assert.True(service.IsDeclared("game.speed"));

        Assert.Equal("normal", service.GetValue("game.speed"));
        Assert.Empty(changes);
    }

    [Fact]
    public void DeclaringAgain_StartsFromTheDefaults_AndDropsTheSubscribersOfTheGameThatEnded()
    {
        var service = Service(out var changes);
        var other = new UserSettingsAsset();
        other.Add(UserSettingDefinition.Boolean("other", false));

        service.Declare(other);
        service.SetBoolean("other", true);

        Assert.Empty(changes);
        Assert.False(service.IsDeclared("game.speed"));

        service.Declare(null);
        Assert.Empty(service.Settings);
    }

    [Fact]
    public void ReadingAValue_AllocatesNothing()
    {
        var service = Service(out _);
        service.GetValue("game.speed");
        service.GetBoolean("game.hints");
        int read = 0;

        var before = AllocationWindow.Start();

        for (int i = 0; i < 1000; i++)
        {
            read += service.GetValue("game.speed").Length;
            read += service.GetBoolean("game.hints") ? 1 : 0;
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(7000, read);
    }
}
