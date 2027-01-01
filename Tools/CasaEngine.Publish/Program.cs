using CasaEngine.EditorServices.Dependencies;
using CasaEngine.EditorServices.Publishing;
using CasaEngine.Shaders;

const string Usage = "Usage: casa-publish <project.json> <output-folder> [--no-run] [--run-seconds <n>] [--engine <engine-folder>]\n"
    + "       casa-publish report <project.json>";

if (args.Length > 0 && args[0] == "report")
{
    if (args.Length != 2)
    {
        Console.Error.WriteLine(Usage);
        return 2;
    }

    return AssetReportCommand.Run(args[1], Console.Out, Console.Error, ProjectEffectCache.ReadSources);
}

var paths = new List<string>();
string? engine = null;
var runSeconds = 10;
for (var index = 0; index < args.Length; index++)
{
    if (args[index] == "--engine" && index + 1 < args.Length)
    {
        engine = args[++index];
    }
    else if (args[index] == "--no-run")
    {
        runSeconds = 0;
    }
    else if (args[index] == "--run-seconds" && index + 1 < args.Length && int.TryParse(args[index + 1], out var seconds) && seconds > 0)
    {
        runSeconds = seconds;
        index++;
    }
    else if (args[index].StartsWith("--", StringComparison.Ordinal))
    {
        Console.Error.WriteLine($"Unknown or incomplete option '{args[index]}'.{Environment.NewLine}{Usage}");
        return 2;
    }
    else
    {
        paths.Add(args[index]);
    }
}

if (paths.Count != 2)
{
    Console.Error.WriteLine(Usage);
    return 2;
}

engine ??= LauncherPublisher.FindEngineFolder(AppContext.BaseDirectory);
if (engine == null)
{
    Console.Error.WriteLine($"The sources of the engine are not above this program: give them with --engine.{Environment.NewLine}{Usage}");
    return 2;
}

using var cancellation = new CancellationTokenSource();
var publisher = new GamePublisher(source =>
{
    try
    {
        var compiled = ShaderCompiler.Compile(source, string.Empty, TargetPlatform.DesktopGL, cancellation: cancellation.Token);
        return new CompiledEffect(compiled.ByteCode, compiled.Logs);
    }
    catch (InvalidOperationException exception)
    {
        return new CompiledEffect(null, exception.Message);
    }
});

// Ctrl+C stops the builds and the game this started, and removes the work folder.
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

try
{
    var report = publisher.Publish(
        new GamePublishRequest(paths[0], paths[1], engine, runSeconds), Console.WriteLine, cancellation.Token);
    Print("Left out", report.Plan.Excluded);
    Print("Removed from the catalogue", report.Plan.RemovedAssets);
    Print("Published but not in the catalogue", report.Plan.Unlisted);
    Print("Warnings", report.Warnings);
    foreach (var line in report.Assets?.Lines() ?? [])
    {
        Console.WriteLine(line);
    }

    Console.WriteLine($"Published in {report.OutputFolder}");
    return 0;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Publication cancelled; any previous publication is unchanged.");
    return 1;
}
catch (Exception exception) when (exception is PublishException or IOException or UnauthorizedAccessException or TimeoutException)
{
    Console.Error.WriteLine($"Publication failed: {exception.Message}");
    return 1;
}
catch (Exception exception)
{
    // Not foreseen: the exit code stays that of a failure, and the whole trace is what to report.
    Console.Error.WriteLine($"Publication failed on an unexpected error: {exception}");
    return 1;
}

static void Print(string title, IReadOnlyList<string> lines)
{
    if (lines.Count == 0)
    {
        return;
    }

    Console.WriteLine($"{title} ({lines.Count}):");
    foreach (var line in lines)
    {
        Console.WriteLine($"  {line}");
    }
}
