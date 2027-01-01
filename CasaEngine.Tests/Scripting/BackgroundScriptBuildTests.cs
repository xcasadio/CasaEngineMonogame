using CasaEngine.EditorServices.Scripting;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Application;
using Xunit;

namespace CasaEngine.Tests.Scripting;

/// <summary>A build away from the thread of the editor: its result is given once, or never when it was abandoned.</summary>
public sealed class BackgroundScriptBuildTests
{
    [Fact]
    public void TheResultIsGivenOnce()
    {
        var build = new BackgroundScriptBuild<string>();
        build.Start(() => "built");

        Assert.Equal("built", Wait(build, out var error));
        Assert.Null(error);
        Assert.False(build.IsRunning);
        Assert.False(build.TryTakeResult(out _, out _));
    }

    [Fact]
    public void ASecondBuildIsRefused_WhileOneRuns()
    {
        using var end = new ManualResetEventSlim();
        var build = new BackgroundScriptBuild<string>();
        build.Start(() => Blocked(end));

        Assert.Throws<InvalidOperationException>(() => build.Start(() => "second"));

        end.Set();
        Assert.Equal("first", Wait(build, out _));
    }

    [Fact]
    public void AnAbandonedResult_IsDiscarded_AndNeverGiven()
    {
        using var end = new ManualResetEventSlim();
        using var discarded = new ManualResetEventSlim();
        var build = new BackgroundScriptBuild<string>();
        build.Start(() => Blocked(end));

        build.Abandon(result => discarded.Set());
        Assert.False(build.IsRunning);
        build.Start(() => "next");
        end.Set();

        Assert.True(discarded.Wait(TimeSpan.FromSeconds(30)));
        Assert.Equal("next", Wait(build, out _));
    }

    [Fact]
    public void ABuildThatCannotRun_GivesItsReason()
    {
        var build = new BackgroundScriptBuild<string>();
        build.Start(() => throw new IOException("the disk is full"));

        Assert.Null(Wait(build, out var error));
        Assert.Equal("the disk is full", error);
    }

    private static string Blocked(ManualResetEventSlim end)
    {
        end.Wait(TimeSpan.FromSeconds(30));
        return "first";
    }

    private static string? Wait(BackgroundScriptBuild<string> build, out string? error)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        string? result;
        while (!build.TryTakeResult(out result, out error))
        {
            Assert.True(DateTime.UtcNow < deadline, "The build did not end.");
            Thread.Sleep(10);
        }

        return result;
    }
}

// Changes the global project settings: serialized collection.
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ScriptCompileStepTests
{
    // Another project may be open by the time the compiler runs.
    [Fact]
    public async Task TheCompileStep_ReadsOnlyItsRequest()
    {
        var root = Directory.CreateTempSubdirectory("casa-compile-step-");
        string previousCsproj = GameSettings.ProjectSettings.GameplayCsprojName;
        string previousDll = GameSettings.ProjectSettings.GameplayDllName;
        string previousPath = EngineEnvironment.ProjectPath;
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, "Game.csproj"),
                """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup></Project>""");
            File.WriteAllText(Path.Combine(root.FullName, "Script.cs"), "public class Script { }");
            EngineEnvironment.ProjectPath = root.FullName;
            GameSettings.ProjectSettings.GameplayCsprojName = "Game.csproj";
            GameSettings.ProjectSettings.GameplayDllName = "Game.dll";
            var request = EditorScriptReloadCoordinator.PrepareBuild();
            Assert.NotNull(request);

            EngineEnvironment.ProjectPath = Path.Combine(root.FullName, "another");
            GameSettings.ProjectSettings.GameplayCsprojName = "Other.csproj";
            GameSettings.ProjectSettings.GameplayDllName = "Other.dll";
            var result = await Task.Run(() => EditorScriptReloadCoordinator.Compile(request));

            Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
            Assert.StartsWith(Path.Combine(root.FullName, ".casaeditor", "script-build"), result.OutputAssemblyPath);
            Assert.EndsWith("Game.dll", result.OutputAssemblyPath);
            // Installed by the last step only.
            Assert.False(File.Exists(Path.Combine(root.FullName, "Game.dll")));
            Assert.Empty(Directory.GetFiles(Path.Combine(root.FullName, ".casaeditor", "script-build")));
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousPath;
            GameSettings.ProjectSettings.GameplayCsprojName = previousCsproj;
            GameSettings.ProjectSettings.GameplayDllName = previousDll;
            try
            {
                root.Delete(recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
