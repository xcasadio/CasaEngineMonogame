using CasaEngine.EditorServices.Plugins;
using CasaEngine.Engine.Plugins;
using Xunit;

namespace CasaEngine.Tests.Plugins;

// The reload as the editor runs it in the background.
public sealed partial class EditorPluginReloadCoordinatorTests
{
    [Fact]
    public async Task TheWork_LoadsWhatItBuilt_AndSeesASourceSavedMeanwhile()
    {
        Reload();
        _project.Events.Clear();
        var work = PrepareWork(out _);

        await Task.Run(() => work.Compile(CancellationToken.None));
        Assert.Equal(new[] { "build" }, _project.Events);
        Assert.False(work.HasSourcesChanged());
        File.WriteAllText(Path.Combine(_project.Path, "Plugins", "Reloaded", "Source", "Added.cs"), "class Added { }");
        Assert.True(work.HasSourcesChanged());

        Assert.True(work.Load());
        Assert.Equal(new[] { "build", "release", "Reloaded stop", "Reloaded undo", "Reloaded start", "restore" }, _project.Events);
    }

    [Fact]
    public async Task TheWorkOfAModuleThatDoesNotBuild_KeepsTheCurrentPlugins()
    {
        Reload();
        _project.Events.Clear();
        _buildFails = true;
        var work = PrepareWork(out _);

        await Task.Run(() => work.Compile(CancellationToken.None));

        Assert.False(work.HasSourcesChanged());
        Assert.False(work.Load());
        Assert.Equal(new[] { "build" }, _project.Events);
        Assert.Equal(LoadedPluginState.Loaded, Assert.Single(_manager.Plugins).State);
    }

    [Fact]
    public async Task TheWorkOfABuildThatCannotRun_IsReported()
    {
        Reload();
        _buildError = new IOException("the disk is full");
        var work = PrepareWork(out var refusals);

        await Task.Run(() => work.Compile(CancellationToken.None));

        Assert.False(work.Load());
        Assert.Contains("the disk is full", Assert.Single(refusals));
    }

    private PluginReloadWork PrepareWork(out List<string> refusals)
    {
        var said = new List<string>();
        refusals = said;
        return new PluginReloadWork(_coordinator, _coordinator.PrepareReload(_project.Settings, _project.Path), _project.Settings,
            _project.Path, () => _project.Events.Add("release"), () => _project.Events.Add("restore"), () => true, said.Add);
    }
}
