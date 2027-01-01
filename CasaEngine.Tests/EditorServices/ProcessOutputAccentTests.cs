using System.Globalization;
using System.Text;
using CasaEngine.EditorServices.Publishing;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Shaders;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>What the compilers write is read in their own encoding, whatever the one of this program.</summary>
public sealed class ProcessOutputAccentTests : IDisposable
{
    private const string Said = "Jeton « this » non valide dans une déclaration";

    private readonly string _directory = Directory.CreateTempSubdirectory("casa-accents-").FullName;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    // dotnet writes UTF-8 when its output is redirected.
    [Fact]
    public void TheErrorsOfTheScripts_KeepTheirAccents()
    {
        string csproj = Path.Combine(_directory, "FixtureScripts.csproj");
        File.WriteAllText(csproj, "<Project />");
        File.WriteAllText(Path.Combine(_directory, "said.txt"), $"Script.cs(1,1): error CS1519: {Said}\r\n", new UTF8Encoding(false));
        string compiler = Path.Combine(_directory, "compiler.cmd");
        File.WriteAllText(compiler, $"@echo off\r\ntype \"{Path.Combine(_directory, "said.txt")}\"\r\nexit /b 1\r\n");

        var result = EditorScriptBuildService.BuildWithCompiler(compiler, csproj, Path.Combine(_directory, "build-output"));

        Assert.Contains(Said, Assert.Single(result.Errors));
    }

    [Fact]
    public void TheErrorsOfTheLauncher_KeepTheirAccents()
    {
        string project = Path.Combine(_directory, "Failing.proj");
        File.WriteAllText(project, $"""<Project><Target Name="Build"><Error Text="{Said}" /></Target></Project>""", new UTF8Encoding(false));

        var exception = Assert.Throws<PublishException>(
            () => LauncherPublisher.Run(["msbuild", project, "-nologo"], _directory, CancellationToken.None));

        Assert.Contains(Said, exception.Message);
    }

    // mgfxc writes in the code page of the console it is given, the OEM one of the system.
    [Fact]
    public void TheMessagesOfTheShaderCompiler_KeepTheirAccents()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var console = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
        const string name = "Le fichier 'été.fx' est introuvable";
        string said = Path.Combine(_directory, "said.txt");
        File.WriteAllBytes(said, console.GetBytes(name));

        ProcessLauncher.Run("cmd.exe", $"/c type \"{said}\"", out string output, out _);

        Assert.Equal(name, output);
    }
}
