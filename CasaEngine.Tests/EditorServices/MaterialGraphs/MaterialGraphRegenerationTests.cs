using System.Text.RegularExpressions;
using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Assets;
using CasaEngine.Tests.Rendering;
using Xunit;

namespace CasaEngine.Tests.EditorServices.MaterialGraphs;

/// <summary>Generating again the graphs of an older template, on request (design D8).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class MaterialGraphRegenerationTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("casa-graph-regen").FullName;
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;

    public MaterialGraphRegenerationTests()
    {
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _folder;
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_folder, true);
    }

    [Fact]
    public void OnlyTheGraphsOfAnOlderTemplateAreFound_AndNothingIsWritten()
    {
        Save("Old.materialgraph");
        Save("Current.materialgraph");
        MakeOlder("Old.fx");
        File.WriteAllText(Path.Combine(_folder, "Broken.materialgraph"), "{");
        var before = Snapshot();

        Assert.Equal(["Old.materialgraph"], MaterialGraphRegeneration.FindOutdated());

        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void Regenerating_UpdatesTheEffect_LeavesWhatWasChangedByHandAndNamesIt()
    {
        Save("Old.materialgraph");
        Save("Edited.materialgraph");
        MakeOlder("Old.fx");
        MakeOlder("Edited.fx");
        File.AppendAllText(Path.Combine(_folder, "Edited.fx"), "// by hand\n");
        string edited = File.ReadAllText(Path.Combine(_folder, "Edited.fx"));
        var regeneration = new MaterialGraphRegeneration(MaterialGraphRegeneration.FindOutdated());

        regeneration.Complete();

        Assert.Equal(edited, File.ReadAllText(Path.Combine(_folder, "Edited.fx")));
        Assert.DoesNotContain("template: 0", File.ReadAllText(Path.Combine(_folder, "Old.fx")));
        Assert.Contains("Regenerated 1 of 2", regeneration.Summary);
        Assert.Contains("Edited.fx", regeneration.Summary);
        Assert.Equal(["Edited.materialgraph"], MaterialGraphRegeneration.FindOutdated());
    }

    [Fact]
    public void AGraphThatNoLongerCompiles_IsNamedWithItsReason()
    {
        Save("Old.materialgraph");
        MakeOlder("Old.fx");
        var regeneration = new MaterialGraphRegeneration(MaterialGraphRegeneration.FindOutdated(),
            (graph, file, folder, token) => Task.FromResult(MaterialGraphBuild.Create(graph, file, folder,
                _ => throw new InvalidOperationException("the compiler says no"))));

        regeneration.Complete();

        Assert.Contains("Regenerated 0 of 1", regeneration.Summary);
        Assert.Contains("Old.materialgraph: the compiler says no", regeneration.Summary);
    }

    [Fact]
    public void LeavingTheProject_WritesNothingMore()
    {
        Save("Old.materialgraph");
        MakeOlder("Old.fx");
        string effect = File.ReadAllText(Path.Combine(_folder, "Old.fx"));
        var regeneration = new MaterialGraphRegeneration(MaterialGraphRegeneration.FindOutdated());
        EngineEnvironment.ProjectPath = Path.Combine(_folder, "Elsewhere");

        Assert.True(regeneration.Update());

        EngineEnvironment.ProjectPath = _folder;
        Assert.Equal(effect, File.ReadAllText(Path.Combine(_folder, "Old.fx")));
    }

    private void Save(string file)
        => MaterialGraphFiles.Save(MaterialGraphBuild.Create(MaterialGraphSamples.Shield(), file, Path.Combine(_folder, ".cache")));

    // The version is in the header, which the hash of the content does not cover.
    private void MakeOlder(string effect)
    {
        string path = Path.Combine(_folder, effect);
        File.WriteAllText(path, Regex.Replace(File.ReadAllText(path), "// template: \\d+", "// template: 0"));
    }

    private List<string> Snapshot()
        => Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories)
            .Select(path => path + ":" + File.ReadAllText(path)).Order().ToList();
}
