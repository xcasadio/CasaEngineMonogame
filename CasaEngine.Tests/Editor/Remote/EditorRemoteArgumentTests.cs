using System.Text.Json;
using System.Text.RegularExpressions;
using CasaEngine.Editor.Remote;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Remote;
using Xunit;

namespace CasaEngine.Tests.Editor.Remote;

/// <summary>
/// An argument a command does not declare is refused (ADR-0623), so every argument a command reads must be in its schema.
/// </summary>
public sealed class EditorRemoteArgumentTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-arguments-" + Guid.NewGuid().ToString("N"));
    private readonly EditorRemoteControl _control;

    public EditorRemoteArgumentTests()
        => _control = new EditorRemoteControl(new RemoteTestHost(), Path.Combine(_directory, "discovery"));

    [Fact]
    public void EveryCommand_RefusesAnUnknownArgument_AndNamesTheAcceptedOnes()
    {
        var ignored = new List<string>();
        foreach (RemoteCommand command in _control.Registry.Commands)
        {
            var call = new RemoteCall(new RemoteRequest
            {
                Id = 1,
                Method = command.Name,
                Params = JsonDocument.Parse("{\"no_such_argument\":1}").RootElement.Clone(),
            });

            _control.Dispatcher.ExecuteNow(call);

            RemoteError? error = call.IsCompleted ? call.Completion.Result.Error : null;
            if (error == null || !error.Message.Contains("no_such_argument", StringComparison.Ordinal)
                || !Accepted(command).All(name => error.Message.Contains(name, StringComparison.Ordinal)))
            {
                ignored.Add(command.Name);
            }
        }

        Assert.True(ignored.Count == 0, "LIST ignored by: " + string.Join(", ", ignored));
    }

    [Fact]
    public void EveryArgumentACommandReads_IsInItsSchema()
    {
        string root = RepositoryRoot();
        var sources = new[] { Path.Combine(root, "CasaEngine.Editor", "Remote"), Path.Combine(root, "CasaEngine.Remote") }
            .SelectMany(folder => Directory.GetFiles(folder, "*.cs"))
            .ToDictionary(file => file, File.ReadAllText);
        var missing = new List<string>();
        int checkedReads = 0;

        foreach (RemoteCommand command in _control.Registry.Commands)
        {
            var reads = new SortedSet<string>(StringComparer.Ordinal);
            foreach ((string text, string file) in RegistrationsOf(command.Name, sources.Values))
            {
                CollectReads(text, file, sources.Values, new HashSet<string>(), reads);
            }

            checkedReads += reads.Count;
            missing.AddRange(reads.Except(Accepted(command)).Select(name => $"{command.Name}: {name}"));
        }

        Assert.True(missing.Count == 0, "LIST not in the schema: " + string.Join(", ", missing));
        // The scan finds the reads: without this, a change of style would make the test pass on nothing.
        Assert.True(checkedReads > 60, $"Only {checkedReads} reads were found in the sources.");
    }

    private static IEnumerable<string> Accepted(RemoteCommand command)
        => command.InputSchema.TryGetProperty("properties", out JsonElement properties)
            ? properties.EnumerateObject().Select(property => property.Name)
            : Enumerable.Empty<string>();

    // The text of one registration: from its 'new RemoteCommand(' to the next one or the next member.
    private static IEnumerable<(string Text, string File)> RegistrationsOf(string name, IEnumerable<string> sources)
    {
        foreach (string source in sources)
        {
            foreach (Match start in Regex.Matches(source, @"new RemoteCommand\(\s*(?:""(?<literal>[^""]+)""|(?<constant>\w+))"))
            {
                string declared = start.Groups["literal"].Success
                    ? start.Groups["literal"].Value
                    : Regex.Match(source, $@"const string {start.Groups["constant"].Value}\s*=\s*""([^""]+)""").Groups[1].Value;
                if (declared == name)
                {
                    yield return (Until(source, start.Index + start.Length, @"new RemoteCommand\(|\r?\n    (private|internal|public) "), source);
                }
            }
        }
    }

    private static void CollectReads(string text, string file, IEnumerable<string> sources, HashSet<string> visited, SortedSet<string> reads)
    {
        // call.GetString("name"), call.HasArgument("name"), and a helper given the name: ReadVector(call, "name").
        foreach (Match read in Regex.Matches(text, @"(?:\bcall\.\w+\(|\w+\(call,\s*)""(?<name>[a-z_0-9]+)"""))
        {
            reads.Add(read.Groups["name"].Value);
        }

        foreach (Match helper in Regex.Matches(text, @"\b(?<method>[A-Z]\w+)\(call\b"))
        {
            string method = helper.Groups["method"].Value;
            if (!visited.Add(method))
            {
                continue;
            }

            // Two files may name a helper alike: the one of the caller's file wins.
            IEnumerable<string> declaring = Declarations(method, file).Any() ? new[] { file } : sources;
            foreach (string source in declaring)
            {
                foreach (int start in Declarations(method, source))
                {
                    CollectReads(Until(source, start, @"\r?\n    \}\r?\n|;\r?\n\r?\n"), source, sources, visited, reads);
                }
            }
        }
    }

    private static IEnumerable<int> Declarations(string method, string source)
        => Regex.Matches(source, $@"static [^\r\n=]*\b{method}\(RemoteCall call\b").Select(match => match.Index + match.Length);

    private static string Until(string source, int start, string pattern)
    {
        Match end = new Regex(pattern).Match(source, start);
        return end.Success ? source[start..end.Index] : source[start..];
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

    public void Dispose()
    {
        _control.Dispose();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}
