using CasaEngine.EditorServices.Publishing;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Publishing;

/// <summary>Integration tests: they run a real `dotnet build` on small C# projects.</summary>
public sealed class PublishScriptsTests : IDisposable
{
    private const string Csproj = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net9.0</TargetFramework>
          </PropertyGroup>
          {0}
        </Project>
        """;

    private readonly string _folder = Directory.CreateTempSubdirectory("casaengine-publish-scripts-").FullName;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    [Fact]
    public void AStepAfterTheBuildDoesNotRunAndNothingOfTheProjectChanges()
    {
        using var project = GameProject("Code/Sample.Scripts.csproj");
        project.Write("Code/Sample.Scripts.csproj", string.Format(Csproj, """
            <Target Name="CopyIntoTheProject" AfterTargets="PostBuildEvent">
              <Copy SourceFiles="$(TargetPath)" DestinationFolder="$(MSBuildProjectDirectory)\.." />
            </Target>
            """));
        project.Write("Code/Script.cs", "namespace Sample; public class Script { }");
        var before = Snapshot(project.Root);

        var (game, warnings) = Publish(project);

        Assert.True(File.Exists(Path.Combine(game, "Sample.Scripts.dll")));
        Assert.Empty(Directory.GetFiles(game, "*.pdb", SearchOption.AllDirectories));
        Assert.Empty(warnings);
        Assert.Equal(before, Snapshot(project.Root));
    }

    // ',' separates two path maps and '=' a folder from its name: both are legal in a folder name.
    [Fact]
    public void AScriptBuildsWhenAFolderOfTheBuildHasACommaAndAnEqualSign()
    {
        using var project = GameProject("Code/Sample.Scripts.csproj");
        project.Write("Code/Sample.Scripts.csproj", string.Format(Csproj, ""));
        project.Write("Code/Script.cs", "namespace Sample; public class Script { }");
        var plan = PublishPlan.Create(project.ProjectFile);
        var game = Path.Combine(_folder, "Game");
        PublishGameFolder.Write(plan, game);
        var engine = Directory.CreateDirectory(Path.Combine(_folder, "engine")).FullName;

        PublishScripts.Build(plan, game, new PublishScriptsOptions(Path.Combine(_folder, "a,b=c; 100%"), engine, engine));

        Assert.True(File.Exists(Path.Combine(game, "Sample.Scripts.dll")));
    }

    [Fact]
    public void AScriptThatDoesNotCompileStopsThePublication()
    {
        using var project = GameProject("Code/Sample.Scripts.csproj");
        project.Write("Code/Sample.Scripts.csproj", string.Format(Csproj, ""));
        project.Write("Code/Script.cs", "namespace Sample; public class Script { this is wrong }");

        var error = Assert.Throws<PublishException>(() => Publish(project));

        Assert.Contains("error CS", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ADependencyTheEngineDoesNotProvideIsReported()
    {
        using var project = GameProject("Code/Sample.Scripts.csproj");
        project.Write("Helper/Helper.csproj", string.Format(Csproj, ""));
        project.Write("Helper/Help.cs", "namespace Help; public class Helper { }");
        project.Write("Code/Sample.Scripts.csproj", string.Format(Csproj,
            """<ItemGroup><ProjectReference Include="..\Helper\Helper.csproj" /></ItemGroup>"""));
        project.Write("Code/Script.cs", "namespace Sample; public class Script : Help.Helper { }");

        var (_, warnings) = Publish(project);

        Assert.Contains(warnings, warning => warning.Contains("Helper.dll", StringComparison.Ordinal));
    }

    [Fact]
    public void AnAssemblyWithoutCSharpProjectIsPublishedAsItIsWithAWarning()
    {
        using var project = GameProject(csproj: null, dll: "Libraries/Sample.Scripts.dll");
        project.Write("Libraries/Sample.Scripts.dll", "library");

        var (game, warnings) = Publish(project);

        Assert.Equal("library", File.ReadAllText(Path.Combine(game, "Sample.Scripts.dll")));
        Assert.False(File.Exists(Path.Combine(game, "Libraries", "Sample.Scripts.dll")));
        Assert.Contains(warnings, warning => warning.Contains("Sample.Scripts.dll", StringComparison.Ordinal));
    }

    [Fact]
    public void AMissingAssemblyStopsThePublication()
    {
        using var project = GameProject(csproj: null);

        var error = Assert.Throws<PublishException>(() => Publish(project));

        Assert.Contains("Sample.Scripts.dll", error.Message, StringComparison.Ordinal);
    }

    private static PublishProject GameProject(string? csproj, string dll = "Sample.Scripts.dll")
    {
        var project = new PublishProject();
        var settings = new JObject { ["ProjectName"] = "Sample", ["GameplayDllName"] = dll };
        if (csproj != null)
        {
            settings["GameplayCsprojName"] = csproj;
        }

        project.Write("Sample.json", settings.ToString());
        return project;
    }

    private (string Game, IReadOnlyList<string> Warnings) Publish(PublishProject project)
    {
        var plan = PublishPlan.Create(project.ProjectFile);
        var game = Path.Combine(_folder, "Game");
        PublishGameFolder.Write(plan, game);
        var engine = Directory.CreateDirectory(Path.Combine(_folder, "engine")).FullName;
        var warnings = PublishScripts.Build(plan, game, new PublishScriptsOptions(Path.Combine(_folder, "work"), engine));
        return (game, warnings);
    }

    private static string[] Snapshot(string root) => Directory
        .EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories)
        .Select(path => File.Exists(path) ? $"{path}|{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)))}" : path)
        .Order(StringComparer.Ordinal)
        .ToArray();
}
