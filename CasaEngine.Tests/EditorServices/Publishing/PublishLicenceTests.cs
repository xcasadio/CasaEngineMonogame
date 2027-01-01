using System.Diagnostics;
using CasaEngine.EditorServices.Publishing;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Publishing;

/// <summary>What the launcher ships has its licence text in the engine.</summary>
public sealed class PublishLicenceTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("casaengine-licences-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    // The packages are those a restore of the launcher resolves, as a publication does; a new dependency fails here.
    [Fact]
    public void EveryPackageAndRuntimePackOfTheLauncherHasItsLicence()
    {
        var engine = LauncherPublisher.FindEngineFolder(AppContext.BaseDirectory)!;
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        foreach (var argument in new[]
                 {
                     "restore", Path.Combine(engine, "CasaEngine.Launcher", "CasaEngine.Launcher.csproj"), "-r", "win-x64",
                     "-p:SelfContained=true", "-p:CasaEngineDebugTools=false", "--artifacts-path", _folder,
                     "--disable-build-servers",
                 })
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(TimeSpan.FromSeconds(50)), "The restore of the launcher takes too long.");
        Assert.True(process.ExitCode == 0, output.Result + errors.Result);

        var assets = Path.Combine(_folder, "obj", "CasaEngine.Launcher", "project.assets.json");
        var shipped = PublishLicences.ShippedLibraries(assets).ToList();
        Assert.Contains("MonoGame.Framework.DesktopGL", shipped);
        // Runtime packs are not libraries of a restore: the launcher is published for .NET and its desktop part.
        shipped.Add("Microsoft.NETCore.App.Runtime.win-x64");
        shipped.Add("Microsoft.WindowsDesktop.App.Runtime.win-x64");

        Assert.Empty(PublishLicences.Missing(engine, shipped));
    }

    [Fact]
    public void AShippedLibraryWithoutItsLicenceStopsThePublicationNamingIt()
    {
        var engine = Path.Combine(_folder, "engine");
        var game = Directory.CreateDirectory(Path.Combine(_folder, "game")).FullName;
        Directory.CreateDirectory(engine);
        File.WriteAllText(Path.Combine(engine, "LICENSE"), "engine licence");
        File.WriteAllText(Path.Combine(game, "Sample.deps.json"), """
            {
              "targets": { ".NETCoreApp,Version=v9.0/win-x64": {
                "Some.Package/1.0": { "runtime": { "lib/Some.Package.dll": {} } },
                "runtimepack.Some.Runtime/9.0": { "native": { "some.dll": {} } },
                "Build.Only/1.0": { }
              } },
              "libraries": {
                "Some.Package/1.0": { "type": "package" },
                "runtimepack.Some.Runtime/9.0": { "type": "runtimepack" },
                "Build.Only/1.0": { "type": "package" }
              }
            }
            """);

        var error = Assert.Throws<PublishException>(() => PublishLicences.Copy(engine, game));

        Assert.Contains("Licences/ThirdParty/Some.Package.txt", error.Message);
        Assert.Contains("Licences/ThirdParty/Some.Runtime.txt", error.Message);
        Assert.DoesNotContain("Build.Only", error.Message);
    }

    [Fact]
    public void AFontShippedWithoutItsLicenceStopsThePublication()
    {
        var engine = Path.Combine(_folder, "engine");
        var game = Path.Combine(_folder, "game");
        Directory.CreateDirectory(engine);
        Directory.CreateDirectory(Path.Combine(game, "Content", "Fonts", "JetBrainsMono"));
        File.WriteAllText(Path.Combine(engine, "LICENSE"), "engine licence");

        var error = Assert.Throws<PublishException>(() => PublishLicences.Copy(engine, game));

        Assert.Contains("OFL.txt", error.Message);
    }

    [Theory]
    [InlineData("Content/Fonts/LiberationSans-Regular.ttf")]
    [InlineData("Content/Fonts/Sans/10_Normal.xnb")]
    public void ALiberationFontShippedWithoutItsLicenceStopsThePublication(string font)
    {
        var engine = Path.Combine(_folder, "engine");
        var game = Path.Combine(_folder, "game");
        Directory.CreateDirectory(engine);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(game, font))!);
        File.WriteAllText(Path.Combine(game, font), "font");
        File.WriteAllText(Path.Combine(engine, "LICENSE"), "engine licence");

        var error = Assert.Throws<PublishException>(() => PublishLicences.Copy(engine, game));

        Assert.Contains("LiberationSans.txt", error.Message);
    }
}
