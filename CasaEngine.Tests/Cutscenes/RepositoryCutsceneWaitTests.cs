using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// No <c>.cutscene</c> of the repository (samples, demos) writes a delay with a <c>Wait</c> before an action: a <c>Wait</c>
/// only holds an end there (ADR-0542).
/// </summary>
public sealed class RepositoryCutsceneWaitTests
{
    public static TheoryData<string> Cutscenes
    {
        get
        {
            var root = RepositoryRoot();
            var data = new TheoryData<string>();
            foreach (var path in Directory.EnumerateFiles(root, "*.cutscene", SearchOption.AllDirectories).OrderBy(path => path, StringComparer.Ordinal))
            {
                var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
                if (!relative.Split('/').Any(segment => segment is "bin" or "obj" or ".git" or ".claude"))
                {
                    data.Add(relative);
                }
            }

            return data;
        }
    }

    [Fact]
    public void TheRepository_HoldsCutscenes()
    {
        // The search finds the files: an empty list would let the guard pass.
        Assert.True(Cutscenes.Count >= 26, $"Only {Cutscenes.Count} cutscenes were found.");
    }

    [Theory]
    [MemberData(nameof(Cutscenes))]
    public void EveryCutscene_HasNoWaitBeforeAnAction(string relative)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, JObject.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), relative))));

        Assert.Equal(0, CutsceneWaitPlacement.CountBeforeAction(asset.RootAction!));
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("CasaEngine repository root was not found.");
    }
}
