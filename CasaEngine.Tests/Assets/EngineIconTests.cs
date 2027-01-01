using Xunit;

namespace CasaEngine.Tests.Assets;

/// <summary>
/// The programs of this repository carry the icon of the engine, on the executable and on the window (ADR-0612). The
/// MonoGame logo came from two places: the .ico of the project templates, and the window of a program that embeds no
/// <c>Icon.bmp</c>. The programs of MGUI are not read here.
/// </summary>
public class EngineIconTests
{
    private static readonly string[] Programs =
    {
        Path.Combine("CasaEngine.Launcher", "CasaEngine.Launcher.csproj"),
        Path.Combine("CasaEngine.Editor", "CasaEngine.Editor.csproj"),
        Path.Combine("CasaEngine.Demos", "CasaEngine.Demos.csproj"),
        Path.Combine("Projects", "SandBoxGame", "SandBoxGame.csproj")
    };

    [Fact]
    public void TheIcon_HoldsEverySize()
    {
        byte[] icon = File.ReadAllBytes(Path.Combine(RepositoryRoot(), "Branding", "CasaEngine.ico"));

        int count = BitConverter.ToUInt16(icon, 4);
        // A directory entry is 16 bytes after the 6 bytes of the header; 0 stands for 256.
        var sizes = Enumerable.Range(0, count).Select(i => icon[6 + i * 16] == 0 ? 256 : icon[6 + i * 16]).ToArray();

        Assert.Equal(new[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 }, sizes);
    }

    [Fact]
    public void EveryProgram_CarriesTheIconOnItsExecutableAndItsWindow()
    {
        foreach (string program in Programs)
        {
            string text = File.ReadAllText(Path.Combine(RepositoryRoot(), program));

            Assert.True(text.Contains("Branding\\CasaEngine.ico</ApplicationIcon>", StringComparison.Ordinal),
                $"{program} does not use the engine icon.");
            Assert.True(text.Contains("<EmbeddedResource Include=\"$(ApplicationIcon)\" LogicalName=\"Icon.bmp\" />", StringComparison.Ordinal),
                $"{program} leaves the MonoGame logo on its window.");
        }
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return directory!.FullName;
    }
}
