using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using CasaEngine.Core.Logging;

namespace CasaEngine.Editor.Runtime;

/// <summary>
/// Tells in the Logs tab that a shader source does not compile, with its file, line and message, once per save and per message,
/// and tells when it is loaded again. The full compiler output stays in the editor diagnostics. On the game thread.
/// </summary>
internal sealed class ShaderCompileLog
{
    private static readonly Regex ErrorLine = new(
        @"(?<file>(?:[A-Za-z]:)?[^:\r\n]*?)\((?<line>\d+)(?:,\d+(?:-\d+|,\d+,\d+)?)?\)\s*:\s*(?<message>[^\r\n]+)",
        RegexOptions.Compiled);

    // The save and the error already told for each failing source: a second compilation of the same files says nothing.
    // The error counts too: a file locked during the save must not hide the error that the next compilation finds.
    private readonly Dictionary<string, (long SaveStamp, string Output)> _failing = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="source">The source that was compiled, as the message names it.</param>
    /// <param name="saveStamp">Changes when one of the files of the source is saved again.</param>
    /// <param name="compilerOutput">The diagnostics of the compiler.</param>
    /// <param name="hasLastValid">True when a shader compiled earlier is still the one drawn.</param>
    public void Failed(string source, long saveStamp, string compilerOutput, bool hasLastValid)
    {
        if (_failing.TryGetValue(source, out var told) && told == (saveStamp, compilerOutput))
        {
            return;
        }

        _failing[source] = (saveStamp, compilerOutput);
        string consequence = hasLastValid
            ? "The last valid shader stays displayed."
            : "No valid version of this shader is available.";
        Logs.WriteError($"Shader {Describe(source, compilerOutput)} {consequence}");
    }

    public void Succeeded(string source)
    {
        if (_failing.Remove(source))
        {
            Logs.WriteInfo($"Shader {source} compiles again.");
        }
    }

    public void Clear() => _failing.Clear();

    /// <summary>The newest write time of the files, in ticks; a missing file counts for nothing.</summary>
    public static long SaveStamp(IEnumerable<string> paths)
    {
        long stamp = 0;
        foreach (string path in paths)
        {
            if (File.Exists(path))
            {
                stamp = Math.Max(stamp, File.GetLastWriteTimeUtc(path).Ticks);
            }
        }

        return stamp;
    }

    // ShaderCompiler starts its message with "Compile shader <full path>: ", which names the source a second time.
    private static string WithoutSourcePath(string source, string output)
    {
        string name = Regex.Escape(Path.GetFileName(source));
        return Regex.Replace(output, $@"^(?:Compile shader )?(?:(?:[A-Za-z]:)?[^:]*?{name}\s*:\s*)+", string.Empty, RegexOptions.IgnoreCase);
    }

    private static string Sentence(string text)
    {
        text = text.TrimEnd('.');
        return text.EndsWith('!') || text.EndsWith('?') ? text : text + ".";
    }

    private static string Describe(string source, string compilerOutput)
    {
        string output = compilerOutput ?? string.Empty;
        Match first = null;
        foreach (Match match in ErrorLine.Matches(output))
        {
            first ??= match;
            if (match.Groups["message"].Value.Contains("error", StringComparison.OrdinalIgnoreCase))
            {
                first = match;
                break;
            }
        }

        if (first == null)
        {
            return Sentence($"{source}: {WithoutSourcePath(source, output.ReplaceLineEndings(" ").Trim())}");
        }

        // The error may be in an include: name that file, not only the source that was compiled.
        string file = Path.GetFileName(first.Groups["file"].Value.Trim());
        string where = string.Equals(file, Path.GetFileName(source), StringComparison.OrdinalIgnoreCase)
            ? source
            : $"{source}, in {file}";
        return Sentence($"{where} line {first.Groups["line"].Value}: {first.Groups["message"].Value.Trim()}");
    }
}
