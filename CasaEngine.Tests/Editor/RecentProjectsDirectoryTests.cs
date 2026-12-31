using CasaEngine.Editor.ProjectLauncher;
using CasaEngine.Editor.Runtime;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The project list opens at start-up, before the editor runtime and its preferences exist (no <c>--project</c>),
/// and again from the File menu, after they do.
/// </summary>
public sealed class RecentProjectsDirectoryTests
{
    [Fact]
    public void BeforeThePreferencesExist_TheDirectoryIsTheOneOfTheUserPreferences()
    {
        Assert.Equal(
            Path.GetDirectoryName(EditorPreferencesStore.DefaultFilePath),
            RecentProjectsStore.DirectoryFor(preferences: null, hasAutomation: false));
    }

    [Fact]
    public void BeforeThePreferencesExist_AutomationStaysOutOfTheUserFolder()
    {
        string directory = RecentProjectsStore.DirectoryFor(preferences: null, hasAutomation: true);

        Assert.NotEqual(Path.GetDirectoryName(EditorPreferencesStore.DefaultFilePath), directory);
        Assert.StartsWith(Path.GetTempPath(), directory, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnceThePreferencesExist_TheListIsBesideThem(bool hasAutomation)
    {
        var preferences = new EditorPreferencesStore(Path.Combine(Path.GetTempPath(), "casa-preferences", "editor.preferences.json"));

        Assert.Equal(
            Path.Combine(Path.GetTempPath(), "casa-preferences"),
            RecentProjectsStore.DirectoryFor(preferences, hasAutomation));
    }
}
