using System.Diagnostics;
using System.Text;
using CasaEngine.EditorServices.Scripting;
using Xunit;

namespace CasaEngine.Tests.Scripting;

/// <summary>A build that runs on while the editor is used: what is edited meanwhile, and the builds of the same project.</summary>
public sealed class EditorScriptBuildTurnTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("casa-build-turn-").FullName;

    private string Csproj => Path.Combine(_directory, "FixtureScripts.csproj");

    private string Source => Path.Combine(_directory, "Script.cs");

    public EditorScriptBuildTurnTests()
    {
        File.WriteAllText(Csproj, """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup></Project>""");
        File.WriteAllText(Source, SourceWith("first-version"));
    }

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

    // MSBuild compares dates: a source saved while the compiler ran is older than the assembly it wrote.
    [Fact]
    public void ASourceSavedDuringABuild_IsCompiledByTheNextOne()
    {
        string edited = Path.Combine(_directory, "edited.txt");
        File.WriteAllText(edited, SourceWith("second-version"));
        // Saved after the build started and before its assembly was written: "copy" keeps the date it is given here.
        string compiler = Compiler($"pushd \"{_directory}\"\r\ncopy /b edited.txt+,, edited.txt >nul\r\npopd\r\n"
            + $"dotnet %*\r\nif errorlevel 1 exit /b 1\r\ncopy /y \"{edited}\" \"{Source}\" >nul");

        var first = Build(compiler);
        Assert.True(first.Success, string.Join(Environment.NewLine, first.Errors));
        Assert.True(File.GetLastWriteTimeUtc(Source) > File.GetLastWriteTimeUtc(first.OutputAssemblyPath!));

        var second = Build("dotnet");

        Assert.True(second.Success, string.Join(Environment.NewLine, second.Errors));
        Assert.True(File.ReadAllBytes(second.OutputAssemblyPath!).AsSpan().IndexOf(Encoding.Unicode.GetBytes("second-version")) >= 0);
    }

    // They share obj.
    [Fact]
    public async Task TwoBuildsOfTheSameProject_RunOneAfterTheOther()
    {
        string trace = Path.Combine(_directory, "trace.txt");
        string compiler = Compiler($"echo start>>\"{trace}\"\r\nping -n 3 127.0.0.1 >nul\r\necho end>>\"{trace}\"\r\nexit /b 1");

        await Task.WhenAll(Task.Run(() => Build(compiler)), Task.Run(() => Build(compiler)));

        Assert.Equal(new[] { "start", "end", "start", "end" }, File.ReadAllLines(trace).Select(line => line.Trim()));
    }

    // The editor was closed, or another one is open: the compiler it left still writes in obj.
    [Fact]
    public void ABuildWaitsForTheCompilerAnotherEditorLeft()
    {
        using var left = Process.Start(new ProcessStartInfo("ping", "-n 6 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!;
        left.BeginOutputReadLine();
        Directory.CreateDirectory(Path.Combine(_directory, "obj"));
        File.WriteAllLines(Path.Combine(_directory, "obj", "FixtureScripts.csproj.casaeditor-build"),
            [left.Id.ToString(), left.StartTime.ToUniversalTime().Ticks.ToString()]);

        Build(Compiler("exit /b 1"));

        Assert.True(left.HasExited, "The build ran beside the one that was still running.");
    }

    private static string SourceWith(string text) => $$"""public class Script { public string Value => "{{text}}"; }""";

    private string Compiler(string script)
    {
        string path = Path.Combine(_directory, $"compiler-{Guid.NewGuid():N}.cmd");
        File.WriteAllText(path, "@echo off\r\n" + script + "\r\n");
        return path;
    }

    private ScriptBuildResult Build(string compiler)
        => EditorScriptBuildService.BuildWithCompiler(compiler, Csproj, Path.Combine(_directory, "build-output"));
}
