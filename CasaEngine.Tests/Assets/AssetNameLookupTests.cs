using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio.Mixing;
using Xunit;

namespace CasaEngine.Tests.Assets;

/// <summary>The warning for game code that looks an asset up by name (ADR-0603).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class AssetNameLookupTests : IDisposable
{
    private readonly RecordingLogger _logger = new();
    private readonly Guid _id = Guid.NewGuid();
    private readonly string _name = "lookup_sword_" + Guid.NewGuid().ToString("N");

    public AssetNameLookupTests()
    {
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(_id, _name, _name + ".sound");
        Logs.AddLogger(_logger);
    }

    public void Dispose()
    {
        AssetCatalog.ReportNameLookups = false;
        AssetCatalog.ClearInternal();
    }

    private IReadOnlyList<string> Warnings => _logger.Warnings.Where(line => line.Contains(_name, StringComparison.Ordinal)).ToList();

    [Fact]
    public void Ten_lookups_of_a_name_give_the_asset_ten_times_and_one_warning()
    {
        AssetCatalog.ReportNameLookups = true;

        for (var index = 0; index < 10; index++)
        {
            Assert.Equal(_id, AssetCatalog.Get(_name).Id);
        }

        Assert.Single(Warnings);
    }

    [Fact]
    public void A_lookup_by_file_name_is_reported_once_and_so_is_an_unknown_name()
    {
        AssetCatalog.ReportNameLookups = true;

        Assert.Equal(_id, AssetCatalog.GetByFileName(_name + ".sound").Id);
        Assert.Equal(_id, AssetCatalog.GetByFileName(_name + ".sound").Id);
        Assert.Null(AssetCatalog.Get(_name + "_absent"));

        Assert.Equal(2, Warnings.Count);
    }

    [Fact]
    public void Nothing_is_reported_by_default()
    {
        AssetCatalog.Get(_name);
        AssetCatalog.GetByFileName(_name + ".sound");

        Assert.Empty(Warnings);
    }

    [Fact]
    public void A_name_read_from_a_project_file_is_not_reported()
    {
        AssetCatalog.ReportNameLookups = true;

        Assert.Equal(_id, AssetCatalog.Find(_name).Id);
        Assert.Equal(_id, AssetCatalog.FindByFileName(_name + ".sound").Id);
        Assert.Equal(_id, GameManager.FindSoundAsset(_name).Id);
        Assert.False(GameManager.IsWorldAsset(_name + ".sound"));

        Assert.Empty(Warnings);
    }

    [Fact]
    public void A_name_given_to_the_public_mixer_helper_is_reported()
    {
        AssetCatalog.ReportNameLookups = true;

        Assert.True(ProjectAudioMixer.TryResolveAssetId(_name, out var id));

        Assert.Equal(_id, id);
        Assert.Single(Warnings);
    }

    [Fact]
    public void A_world_asked_by_a_script_is_reported_and_one_asked_by_the_engine_is_not()
    {
        AssetCatalog.ReportNameLookups = true;
        var manager = new GameManager(null);

        manager.RequestWorld(_name + ".sound");
        Assert.Empty(Warnings);

        manager.SetWorldToLoad(_name + ".sound");
        Assert.Single(Warnings);
    }

    [Fact]
    public void An_inactive_report_allocates_nothing()
    {
        AssetCatalog.Get(_name);
        var before = GC.GetAllocatedBytesForCurrentThread();

        for (var index = 0; index < 1000; index++)
        {
            AssetCatalog.Get(_name);
            AssetCatalog.GetByFileName(_name);
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }
}
