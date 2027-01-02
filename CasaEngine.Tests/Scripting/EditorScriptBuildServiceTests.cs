using System.Diagnostics;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.Scripting;
using Xunit;

namespace CasaEngine.Tests.Scripting;

/// <summary>
/// Integration tests: they run a real `dotnet build` on a minimal fixture csproj.
/// </summary>
public class EditorScriptBuildServiceTests
{
    private static string CreateFixtureProject(string sourceCode)
    {
        string directory = Path.Combine(Path.GetTempPath(), "casa-script-build-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        File.WriteAllText(Path.Combine(directory, "FixtureScripts.csproj"), """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net9.0</TargetFramework>
              </PropertyGroup>
            </Project>
            """);
        File.WriteAllText(Path.Combine(directory, "Script.cs"), sourceCode);
        return directory;
    }

    private static void DeleteDirectory(string path)
    {
        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    [Fact]
    public void Build_ValidProject_ProducesTheAssembly()
    {
        string directory = CreateFixtureProject("namespace Fixture; public class Script { public int Value => 42; }");
        try
        {
            var result = EditorScriptBuildService.Build(
                Path.Combine(directory, "FixtureScripts.csproj"),
                Path.Combine(directory, "build-output"));

            Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
            Assert.NotNull(result.OutputAssemblyPath);
            Assert.True(File.Exists(result.OutputAssemblyPath));
            Assert.EndsWith("FixtureScripts.dll", result.OutputAssemblyPath);
            // The marker of a running build goes with the build.
            Assert.False(File.Exists(Path.Combine(result.BuildDirectory, EditorScriptBuildService.RunningMarkerName)));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Build_SyntaxError_ReportsDiagnostics()
    {
        string directory = CreateFixtureProject("namespace Fixture; public class Script { this is not valid csharp }");
        try
        {
            var result = EditorScriptBuildService.Build(
                Path.Combine(directory, "FixtureScripts.csproj"),
                Path.Combine(directory, "build-output"));

            Assert.False(result.Success);
            Assert.Null(result.OutputAssemblyPath);
            Assert.NotEmpty(result.Errors);
            Assert.Contains(result.Errors, error => error.Contains("error CS", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Build_ProjectUnderAFolderWithMsBuildCharacters_WritesIntoItsBuildFolder()
    {
        string parent = Path.Combine(Path.GetTempPath(), "casa-script-build-" + Guid.NewGuid().ToString("N"));
        string directory = Path.Combine(parent, "100% a;c");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "FixtureScripts.csproj"),
                "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup></Project>");
            File.WriteAllText(Path.Combine(directory, "Script.cs"), "public class Script { }");

            var result = EditorScriptBuildService.Build(
                Path.Combine(directory, "FixtureScripts.csproj"),
                Path.Combine(directory, "build-output"));

            Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
            Assert.Equal(result.BuildDirectory, Path.GetDirectoryName(result.OutputAssemblyPath));
            Assert.Equal(new[] { directory }, Directory.GetDirectories(parent));
        }
        finally
        {
            DeleteDirectory(parent);
        }
    }

    // MSBuild reads "%20" in the path of a project as a space, whatever is escaped: a plain dotnet build fails too.
    [Fact]
    public void Build_ProjectUnderAPercentEncodedFolder_IsRefusedWithAMessage()
    {
        string parent = Path.Combine(Path.GetTempPath(), "casa-script-build-" + Guid.NewGuid().ToString("N"));
        string directory = Path.Combine(parent, "a%20b");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "FixtureScripts.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />");

            var result = EditorScriptBuildService.Build(
                Path.Combine(directory, "FixtureScripts.csproj"),
                Path.Combine(directory, "build-output"));

            Assert.False(result.Success);
            Assert.Contains("'%' followed by two hexadecimal digits", Assert.Single(result.Errors));
            Assert.Equal(new[] { directory }, Directory.GetDirectories(parent));
        }
        finally
        {
            DeleteDirectory(parent);
        }
    }

    [Fact]
    public void Build_PercentEncodedCsprojNameInAPlainFolder_Builds()
    {
        string directory = Path.Combine(Path.GetTempPath(), "casa-script-build-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "G%20H.csproj"),
                "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup></Project>");
            File.WriteAllText(Path.Combine(directory, "Script.cs"), "public class Script { }");

            var result = EditorScriptBuildService.Build(
                Path.Combine(directory, "G%20H.csproj"),
                Path.Combine(directory, "build-output"));

            Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Build_WithoutCompatibleSdk_ReportsWhatDotnetSaid()
    {
        string directory = CreateFixtureProject("namespace Fixture; public class Script { }");
        try
        {
            File.WriteAllText(Path.Combine(directory, "global.json"), """{ "sdk": { "version": "999.0.100", "rollForward": "disable" } }""");

            var result = EditorScriptBuildService.Build(
                Path.Combine(directory, "FixtureScripts.csproj"),
                Path.Combine(directory, "build-output"));

            Assert.False(result.Success);
            string error = Assert.Single(result.Errors);
            Assert.StartsWith("dotnet build exited with code ", error);
            Assert.Contains("999.0.100", error);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    // A host that finds no SDK lists the installed ones on the output and gives the reason on the error output. The two
    // are read apart, so the list may arrive first: it must not push the reason out of the reported lines.
    [Fact]
    public void Build_LongOutputBeforeTheErrorOutput_StillReportsTheErrorOutput()
    {
        string directory = CreateFixtureProject("namespace Fixture; public class Script { }");
        try
        {
            string compiler = Path.Combine(directory, "compiler.cmd");
            File.WriteAllText(compiler, "@echo off\r\n"
                + "for /L %%i in (1,1,20) do echo installed SDK %%i\r\n"
                + "ping -n 2 127.0.0.1 >nul\r\n"
                + "echo A compatible SDK was not found. 1>&2\r\n"
                + "echo Requested SDK version: 999.0.100 1>&2\r\n"
                + "exit /b 1\r\n");

            var result = EditorScriptBuildService.BuildWithCompiler(
                compiler,
                Path.Combine(directory, "FixtureScripts.csproj"),
                Path.Combine(directory, "build-output"));

            Assert.False(result.Success);
            string error = Assert.Single(result.Errors);
            Assert.StartsWith("dotnet build exited with code 1. A compatible SDK was not found. Requested SDK version: 999.0.100", error);
            Assert.Contains("installed SDK 8", error);
            Assert.DoesNotContain("installed SDK 9", error);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Build_CompilerThatCannotBeStarted_FailsWithAMessage()
    {
        string directory = CreateFixtureProject("namespace Fixture; public class Script { }");
        try
        {
            var result = EditorScriptBuildService.BuildWithCompiler(
                Path.Combine(directory, "no-such-compiler.exe"),
                Path.Combine(directory, "FixtureScripts.csproj"),
                Path.Combine(directory, "build-output"));

            Assert.False(result.Success);
            Assert.Null(result.OutputAssemblyPath);
            Assert.Contains("dotnet could not be started", Assert.Single(result.Errors));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    // The ping outlives the compiler and keeps its output open, as a build server can.
    [Fact]
    public void Build_OutputHeldOpenAfterTheCompilerEnded_ReturnsWithWhatWasReceived()
    {
        string directory = CreateFixtureProject("namespace Fixture; public class Script { }");
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            string compiler = Path.Combine(directory, "compiler.cmd");
            File.WriteAllText(compiler, "@echo off\r\n"
                + "for /L %%i in (1,1,500) do echo Script.cs(%%i,1): error CS0001: number %%i\r\n"
                + "start /b ping -n 20 127.0.0.1\r\n"
                + "exit /b 1\r\n");
            var watch = Stopwatch.StartNew();

            var result = EditorScriptBuildService.BuildWithCompiler(
                compiler,
                Path.Combine(directory, "FixtureScripts.csproj"),
                Path.Combine(directory, "build-output"));

            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(15), $"The build returned after {watch.Elapsed}.");
            Assert.False(result.Success);
            Assert.Equal(500, result.Errors.Count);
            Assert.Contains(logger.Lines, line => line.Contains("output", StringComparison.Ordinal));
        }
        finally
        {
            Logs.RemoveLogger(logger);
            DeleteDirectory(directory);
        }
    }

    private sealed class WarningLogger : ILogger
    {
        public List<string> Lines { get; } = [];

        public void Close()
        {
        }

        public void WriteTrace(string msg)
        {
        }

        public void WriteDebug(string msg)
        {
        }

        public void WriteInfo(string msg)
        {
        }

        public void WriteWarning(string msg) => Lines.Add(msg);

        public void WriteError(string msg)
        {
        }
    }

    // Failed, cancelled or interrupted by an exception: a build without a result to load keeps no folder.
    [Theory]
    [InlineData("fails")]
    [InlineData("cancelled")]
    [InlineData("throws")]
    public void Build_WithoutAnAssemblyToLoad_LeavesNoFolder(string end)
    {
        string directory = CreateFixtureProject("public class Script { }");
        try
        {
            using var cancellation = new CancellationTokenSource();
            Action<Process> started = _ =>
            {
                if (end == "cancelled")
                {
                    cancellation.Cancel();
                }
                else if (end == "throws")
                {
                    throw new InvalidOperationException("on purpose");
                }
            };

            Exception failure = Record.Exception(() => BuildWithAFailingCompiler(directory, cancellation.Token, started));

            Assert.Equal(end != "fails", failure != null);
            Assert.Empty(Directory.GetDirectories(Path.Combine(directory, "build-output")));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    // A name made of the time alone is shared by two builds of the same millisecond, which a test cannot provoke for sure.
    [Fact]
    public void Build_NamesItsFolderAfterItsStartAndAnIdentifierOfItsOwn()
    {
        string directory = CreateFixtureProject("public class Script { }");
        try
        {
            var result = BuildWithAFailingCompiler(directory, CancellationToken.None, started: null);

            Assert.Matches("^[0-9]{8}-[0-9]{6}-[0-9]{3}-[0-9a-f]{32}$", Path.GetFileName(result.BuildDirectory));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    private static ScriptBuildResult BuildWithAFailingCompiler(string directory, CancellationToken cancellation, Action<Process> started)
    {
        string compiler = Path.Combine(directory, "compiler.cmd");
        File.WriteAllText(compiler, "@echo off\r\nexit /b 1\r\n");
        return EditorScriptBuildService.BuildWithCompiler(
            compiler, Path.Combine(directory, "FixtureScripts.csproj"), Path.Combine(directory, "build-output"),
            cancellation: cancellation, started: started);
    }

    [Fact]
    public void Build_MissingCsproj_FailsCleanly()
    {
        string directory = Path.Combine(Path.GetTempPath(), "casa-script-build-" + Guid.NewGuid().ToString("N"));
        try
        {
            var result = EditorScriptBuildService.Build(
                Path.Combine(directory, "DoesNotExist.csproj"),
                Path.Combine(directory, "build-output"));

            Assert.False(result.Success);
            Assert.NotEmpty(result.Errors);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }
}
