using CasaEngine.Tests.UI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Configuration;

/// <summary>A project file travels with its project: none of the repository names a path of one machine.</summary>
public sealed class ProjectFilePathTests
{
    [Fact]
    public void NoProjectFileOfTheRepositoryHoldsAnAbsolutePath()
    {
        var root = DemoScreenXamlTests.RepositoryRoot();
        var separator = Path.DirectorySeparatorChar;
        var files = Directory.EnumerateFiles(Path.Combine(root, "Projects"), "*.json", SearchOption.AllDirectories)
            .Append(Path.Combine(root, "CasaEngine.Demos", "Content", "DemosGame.json"))
            .Where(file => !file.Contains($"{separator}bin{separator}") && !file.Contains($"{separator}obj{separator}"));

        var projects = 0;
        var offenders = new List<string>();
        foreach (var file in files)
        {
            if (JToken.Parse(File.ReadAllText(file)) is not JObject document || document["ProjectName"] == null)
            {
                continue;
            }

            projects++;
            offenders.AddRange(document.DescendantsAndSelf()
                .OfType<JValue>()
                .Where(value => value.Type == JTokenType.String && Path.IsPathFullyQualified((string)value!))
                .Select(value => $"{Path.GetRelativePath(root, file)}: {value.Path} = {value}"));
        }

        Assert.True(projects > 10, $"Only {projects} project files were found.");
        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }
}
