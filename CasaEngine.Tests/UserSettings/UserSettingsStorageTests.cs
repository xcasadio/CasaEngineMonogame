using CasaEngine.Framework.SaveGames;
using Xunit;

namespace CasaEngine.Tests.UserSettings;

/// <summary>The storage of the saves, opened on the folder and the extension of the player settings (ADR-0396).</summary>
public sealed class UserSettingsStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "CasaEngine-UserSettingsStorage-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void TheTwoKinds_NeverShareAFolderOrAFile()
    {
        var saves = new SaveGameFileStorage(() => _root, () => "My Game");
        var settings = new SaveGameFileStorage(() => _root, () => "My Game", UserFileKind.UserSettings);

        Assert.True(settings.Write("settings", new byte[] { 1 }).IsSuccess);

        Assert.True(File.Exists(Path.Combine(_root, "My Game", "UserSettings", "settings.json")));
        Assert.Equal(SaveGameStorageStatus.NotFound, saves.TryRead("settings", out _).Status);
        Assert.True(saves.EnumerateSlots(out var slots).IsSuccess);
        Assert.Empty(slots);
        Assert.True(settings.EnumerateSlots(out var files).IsSuccess);
        Assert.Equal(new[] { "settings" }, files);
    }

    [Fact]
    public void TheMessages_NameTheKind()
    {
        var settings = new SaveGameFileStorage(() => _root, () => null, UserFileKind.UserSettings);

        var message = Assert.Throws<InvalidOperationException>(() => settings.ResolveFolderPath()).Message;

        Assert.StartsWith("User settings: ProjectSettings.ProjectName is not set", message);
        Assert.Contains("the user-settings folder", message);
    }
}
