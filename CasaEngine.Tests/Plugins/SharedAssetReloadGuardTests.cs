using CasaEngine.Editor.Extensibility;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.Plugins;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Assets;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>A shared asset changed by a viewport handle and not saved refuses the reload of the plugins (ADR-0406).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SharedAssetReloadGuardTests : IDisposable
{
    private readonly PluginTestProject _project = new();
    private readonly PluginManager _manager = new() { FailurePolicy = PluginFailurePolicy.Continue };
    private readonly PendingSharedAssetEdits _edits = new();
    private readonly EditorPluginReloadCoordinator _coordinator;
    private readonly SharedAssetReloadGuard _guard;
    private string _refusal;

    public SharedAssetReloadGuardTests()
    {
        _project.AddPlugin("Guarded", PluginTestProject.ReportingPlugin("Guarded"));
        _manager.Load(_project.Settings, _project.Path);
        _project.Events.Clear();
        _coordinator = new EditorPluginReloadCoordinator(_manager, new EditorPluginModuleLoader(_manager));
        _guard = new SharedAssetReloadGuard(_edits, _coordinator);
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
        _manager.Unload();
        _project.Dispose();
    }

    [Fact]
    public void AModifiedAsset_RefusesTheReload_AndNothingStops()
    {
        new SharedValue(_edits, "Track").Change(1);

        Assert.False(Reload());

        Assert.Contains("Track", _refusal);
        Assert.Empty(_project.Events);
        Assert.Equal(LoadedPluginState.Loaded, _manager.Plugins[0].State);
    }

    [Fact]
    public void TwoModifiedAssets_AreBothNamed()
    {
        new SharedValue(_edits, "Track").Change(1);
        new SharedValue(_edits, "Walk path").Change(1);

        Assert.False(Reload());

        Assert.Contains("Track, Walk path", _refusal);
    }

    [Fact]
    public void AnAssetBackToItsOriginalContent_IsAccepted_AndForgotten()
    {
        var asset = new SharedValue(_edits, "Track");
        asset.Change(1);
        asset.Change(0);

        Assert.True(Reload());

        Assert.Null(_refusal);
        Assert.Contains("Guarded start", _project.Events);
        Assert.Equal(0, _edits.Count);
        Assert.Equal(0, asset.Holds);
    }

    [Fact]
    public void AfterTheChangeIsGivenUp_TheReloadIsAccepted()
    {
        new SharedValue(_edits, "Track").Change(1);
        Assert.False(Reload());

        _edits.DiscardAll();

        Assert.True(Reload());
    }

    private bool Reload()
    {
        _refusal = null;
        return _coordinator.TryReload(_project.Settings, _project.Path, _guard.Release, () => { }, message => _refusal = message);
    }

    private sealed class SharedValue
    {
        private readonly PendingSharedAssetEdits _edits;
        private readonly ViewportSharedAsset _asset;
        private int _value;

        public SharedValue(PendingSharedAssetEdits edits, string name)
        {
            _edits = edits;
            var id = Guid.NewGuid();
            // An asset of the project: one that left it does not count.
            AssetCatalog.AddInternal(new AssetInfo(id) { Name = name, FileName = name + ".spline" });
            _asset = new ViewportSharedAsset(id, name, this, () =>
            {
                Holds++;
                return new Hold(this);
            });
        }

        public int Holds { get; private set; }

        public void Change(int value)
        {
            _edits.Record(_asset, new State(this, _value));
            _value = value;
            _edits.NoteCommitted(_asset.AssetId, new State(this, value));
        }

        private sealed class Hold(SharedValue owner) : IDisposable
        {
            public void Dispose() => owner.Holds--;
        }

        private sealed class State(SharedValue owner, int value) : IViewportHandleState
        {
            private int Value => value;

            public bool ContentEquals(IViewportHandleState other) => other is State state && state.Value == value;

            public void Restore() => owner._value = value;
        }
    }
}
