using CasaEngine.Engine.Plugins;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>The rules of the <c>.casaplugin</c> format (ADR-0393): each broken rule gives an error that names the file and the field.</summary>
public sealed class PluginManifestReaderTests : IDisposable
{
    private const string Runtime = """ "Runtime": { "Assembly": "Binaries/Runtime/A.dll" } """;
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-plugin-manifest-");

    [Fact]
    public void ACompleteManifest_IsRead_WithAbsolutePaths()
    {
        var manifest = Read("""
            {
              "FormatVersion": 1, "Id": "Sample.Weather", "DisplayName": "Weather", "Dependencies": ["Sample.Spinner", "sample.spinner"],
              "Runtime": { "Assembly": "Binaries/Runtime/Weather.Runtime.dll", "Csproj": "../Shared/Weather.Runtime.csproj" },
              "Editor": { "Assembly": "Binaries/Editor/Weather.Editor.dll" }
            }
            """);

        Assert.Equal(("Sample.Weather", "Weather"), (manifest.Id, manifest.DisplayName));
        Assert.Equal(new[] { "Sample.Spinner" }, manifest.Dependencies);
        Assert.Equal(_root.FullName, manifest.Directory);
        Assert.Equal(Path.Combine(_root.FullName, "Binaries", "Runtime", "Weather.Runtime.dll"), manifest.Runtime.AssemblyPath);
        Assert.Equal("Weather.Runtime", manifest.Runtime.AssemblyName);
        Assert.Equal(Path.Combine(_root.Parent!.FullName, "Shared", "Weather.Runtime.csproj"), manifest.Runtime.CsprojPath);
        Assert.True(manifest.HasEditorModule);
    }

    [Fact]
    public void AManifestWithOnePart_IsValid_AndTheIdIsTheDefaultDisplayName()
    {
        var runtimeOnly = Read($$"""{ "FormatVersion": 1, "Id": "A", {{Runtime}} }""");
        Assert.Equal("A", runtimeOnly.DisplayName);
        Assert.False(runtimeOnly.HasEditorModule);
        Assert.Null(runtimeOnly.Runtime.CsprojPath);

        // The game does not look into the editor section, whatever it contains.
        var editorOnly = Read("""{ "FormatVersion": 1, "Id": "A", "Editor": { "Assembly": "../Missing.dll" } }""");
        Assert.Null(editorOnly.Runtime);
        Assert.True(editorOnly.HasEditorModule);
    }

    [Fact]
    public void AnUnknownKey_IsIgnored()
        => Assert.Equal("A", Read($$"""{ "FormatVersion": 1, "Id": "A", "Author": "Me", {{Runtime}} }""").Id);

    [Theory]
    [InlineData("""{ "Id": "A", RUNTIME }""", "FormatVersion")]
    [InlineData("""{ "FormatVersion": "1", "Id": "A", RUNTIME }""", "FormatVersion")]
    [InlineData("""{ "FormatVersion": 1, RUNTIME }""", "'Id'")]
    [InlineData("""{ "FormatVersion": 1, "Id": "", RUNTIME }""", "'Id'")]
    [InlineData("""{ "FormatVersion": 1, "Id": "1A", RUNTIME }""", "'Id'")]
    [InlineData("""{ "FormatVersion": 1, "Id": "A B", RUNTIME }""", "'Id'")]
    [InlineData("""{ "FormatVersion": 1, "Id": "A\n", RUNTIME }""", "'Id'")]
    [InlineData("""{ "FormatVersion": 1, "Id": "A", "DisplayName": 3, RUNTIME }""", "DisplayName")]
    [InlineData("""{ "FormatVersion": 1, "Id": "A", "Dependencies": "B", RUNTIME }""", "Dependencies")]
    [InlineData("""{ "FormatVersion": 1, "Id": "A", "Dependencies": ["B", 3], RUNTIME }""", "Dependencies[1]")]
    [InlineData("""{ "FormatVersion": 1, "Id": "A", "Dependencies": ["B/C"], RUNTIME }""", "Dependencies[0]")]
    [InlineData("""{ "FormatVersion": 1, "Id": "A" }""", "at least one module")]
    [InlineData("""{ "FormatVersion": 1, "Id": "A", "Runtime": "A.dll" }""", "'Runtime'")]
    [InlineData("""{ "FormatVersion": 1, "Id": "A", "Runtime": {} }""", "Runtime.Assembly")]
    [InlineData("""{ "FormatVersion": 1, "Id": "A", "Runtime": { "Assembly": "../Other/Other.dll" } }""", "Runtime.Assembly")]
    [InlineData("""{ "FormatVersion": 1, "Id": "A", "Runtime": { "Assembly": "C:/Other/Other.dll" } }""", "Runtime.Assembly")]
    [InlineData("""{ "FormatVersion": 1, "Id": "A", "Runtime": { "Assembly": "A.dll", "Csproj": 1 } }""", "Runtime.Csproj")]
    [InlineData("""{ "FormatVersion": 1, "Id": "A", "Id": "B", RUNTIME }""", "Id")]
    [InlineData("""[]""", "JSON")]
    public void ABrokenRule_IsAnErrorThatNamesTheFileAndTheField(string json, string field)
    {
        var error = Assert.Throws<InvalidDataException>(() => Read(json.Replace("RUNTIME", Runtime, StringComparison.Ordinal)));

        Assert.Contains(ManifestPath, error.Message);
        Assert.Contains(field, error.Message);
    }

    [Fact]
    public void AnUnknownVersion_IsRefusedWithBothVersions()
    {
        var error = Assert.Throws<InvalidDataException>(() => Read($$"""{ "FormatVersion": 2, "Id": "A", {{Runtime}} }"""));

        Assert.Contains("version 2", error.Message);
        Assert.Contains("version 1", error.Message);
    }

    [Fact]
    public void AMissingManifest_IsAnErrorThatNamesIt()
        => Assert.Contains(ManifestPath, Assert.Throws<InvalidDataException>(() => PluginManifestReader.Read(ManifestPath)).Message);

    private string ManifestPath => Path.Combine(_root.FullName, "Test.casaplugin");

    private PluginManifest Read(string json)
    {
        File.WriteAllText(ManifestPath, json);
        return PluginManifestReader.Read(ManifestPath);
    }

    public void Dispose() => _root.Delete(recursive: true);
}
