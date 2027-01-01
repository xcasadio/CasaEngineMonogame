using System.Text;
using Xunit;

namespace CasaEngine.Tests.Assets;

/// <summary>
/// Every font file the content projects of this repository ship must be one that may be redistributed: its license text is
/// shipped in the same folder, and its <c>name</c> table does not name Microsoft or Monotype as the manufacturer
/// (ADR-0600). The fonts of MGUI have the same test in MGUI.
/// </summary>
public class ShippedFontsTests
{
    private const int ManufacturerNameId = 8;

    private static readonly string[] ContentProjects =
    {
        Path.Combine("CasaEngine", "Content", "Content.mgcb"),
        Path.Combine("CasaEngine.Editor", "Content", "Content.mgcb"),
        Path.Combine("CasaEngine.Demos", "Content", "Content.mgcb"),
        Path.Combine("CasaEngine.Launcher", "Content", "Content.mgcb"),
        Path.Combine("Projects", "SandBoxGame", "Content", "Content.mgcb")
    };

    /// <summary>The <c>/copy:source[;destination]</c> entries of a content project.</summary>
    private static List<(string Source, string Destination)> ReadCopies(string mgcbPath)
    {
        var copies = new List<(string, string)>();
        string folder = Path.GetDirectoryName(mgcbPath)!;

        foreach (string line in File.ReadLines(mgcbPath))
        {
            if (!line.StartsWith("/copy:", StringComparison.Ordinal))
            {
                continue;
            }

            string[] parts = line.Substring("/copy:".Length).Trim().Split(';');
            copies.Add((Path.GetFullPath(Path.Combine(folder, parts[0])), parts[^1].Replace('\\', '/')));
        }

        return copies;
    }

    private static IEnumerable<(string Project, string Source, string Destination, List<(string Source, string Destination)> Copies)> ShippedFonts()
    {
        foreach (string project in ContentProjects)
        {
            var copies = ReadCopies(Path.Combine(RepositoryRoot(), project));
            foreach (var (source, destination) in copies)
            {
                if (Path.GetExtension(destination).ToLowerInvariant() is ".ttf" or ".otf")
                {
                    yield return (project, source, destination, copies);
                }
            }
        }
    }

    [Fact]
    public void EveryShippedFontHasItsLicenseTextShippedInTheSameFolder()
    {
        var failures = new List<string>();
        int fonts = 0;

        foreach (var (project, _, destination, copies) in ShippedFonts())
        {
            fonts++;
            string folder = Path.GetDirectoryName(destination)!;
            string fontName = Path.GetFileNameWithoutExtension(destination);
            bool licensed = copies.Any(x => Path.GetExtension(x.Destination) == ".txt"
                && Path.GetDirectoryName(x.Destination) == folder
                && fontName.StartsWith(Path.GetFileNameWithoutExtension(x.Destination), StringComparison.OrdinalIgnoreCase)
                && File.Exists(x.Source) && new FileInfo(x.Source).Length > 0);

            if (!licensed)
            {
                failures.Add($"{project}: '{destination}' is shipped without its license text in the same folder");
            }
        }

        Assert.NotEqual(0, fonts);
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void NoShippedFontComesFromMicrosoftOrMonotype()
    {
        var failures = new List<string>();

        foreach (var (project, source, destination, _) in ShippedFonts())
        {
            string manufacturer = ReadName(File.ReadAllBytes(source), ManufacturerNameId) ?? string.Empty;
            if (manufacturer.Contains("Microsoft", StringComparison.OrdinalIgnoreCase)
                || manufacturer.Contains("Monotype", StringComparison.OrdinalIgnoreCase))
            {
                failures.Add($"{project}: '{destination}' has the manufacturer '{manufacturer}'");
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    /// <summary>Reads an English (United States) Windows entry of the TrueType <c>name</c> table.</summary>
    private static string? ReadName(byte[] font, int nameId)
    {
        int ReadUInt16(int offset) => (font[offset] << 8) | font[offset + 1];
        int ReadInt32(int offset) => (ReadUInt16(offset) << 16) | ReadUInt16(offset + 2);

        int tableCount = ReadUInt16(4);
        for (int i = 0; i < tableCount; i++)
        {
            int record = 12 + 16 * i;
            if (Encoding.ASCII.GetString(font, record, 4) != "name")
            {
                continue;
            }

            int table = ReadInt32(record + 8);
            int nameCount = ReadUInt16(table + 2);
            int strings = table + ReadUInt16(table + 4);
            for (int j = 0; j < nameCount; j++)
            {
                int entry = table + 6 + 12 * j;
                if (ReadUInt16(entry) == 3 && ReadUInt16(entry + 4) == 0x409 && ReadUInt16(entry + 6) == nameId)
                {
                    return Encoding.BigEndianUnicode.GetString(font, strings + ReadUInt16(entry + 10), ReadUInt16(entry + 8));
                }
            }
        }

        return null;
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
