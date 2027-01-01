#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The editor draws with premultiplied alpha (the SpriteBatch and MGUI default, and the overlay shaders that give the vertex colour
/// as it is): a translucent colour written with a component above its alpha adds light instead of tinting. Such a colour is written
/// with <c>Color.FromNonPremultiplied</c>.
/// </summary>
public sealed class EditorTranslucentColorTests
{
    private static readonly Regex Literal = new(
        @"(?:new\s+(?:Microsoft\.Xna\.Framework\.)?Color|\bColor\s+\w+\s*=\s*new)\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*\)",
        RegexOptions.Compiled);

    [Fact]
    public void NoEditorColourHasAComponentAboveItsAlpha()
    {
        string root = RepositoryRoot();
        var wrong = new List<string>();
        foreach (string file in Directory.EnumerateFiles(Path.Combine(root, "CasaEngine.Editor"), "*.cs", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(root, file);
            if (relative.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            {
                continue;
            }

            string[] lines = File.ReadAllLines(file);
            for (int index = 0; index < lines.Length; index++)
            {
                foreach (Match match in Literal.Matches(lines[index]))
                {
                    int[] parts = Enumerable.Range(1, 4).Select(group => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture)).ToArray();
                    if (parts[0] > parts[3] || parts[1] > parts[3] || parts[2] > parts[3])
                    {
                        wrong.Add($"{relative}:{index + 1} {match.Value}");
                    }
                }
            }
        }

        Assert.True(wrong.Count == 0, "Not premultiplied:" + Environment.NewLine + string.Join(Environment.NewLine, wrong));
    }

    private static string RepositoryRoot()
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "CasaEngine.Editor.MonoGame.sln")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException("The repository was not found above " + AppContext.BaseDirectory);
    }
}
