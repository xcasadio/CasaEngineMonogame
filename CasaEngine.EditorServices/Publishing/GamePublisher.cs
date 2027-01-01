using CasaEngine.EditorServices.Dependencies;

namespace CasaEngine.EditorServices.Publishing;

/// <param name="EngineFolder">The root of the engine sources.</param>
/// <param name="RunSeconds">How long the published game is tried; 0 does not start it.</param>
public sealed record GamePublishRequest(string ProjectFile, string OutputFolder, string EngineFolder, int RunSeconds = 0);

/// <summary>What the launcher publication must produce: the executable of the game and the engine, in <paramref name="OutputFolder"/>.</summary>
public sealed record LauncherPublication(
    string EngineFolder, string GameName, string? IconPath, string WorkFolder, string OutputFolder,
    CancellationToken Cancellation = default);

/// <summary>What a publication did, for the author of the game.</summary>
public sealed record GamePublishReport(string OutputFolder, PublishPlan Plan, IReadOnlyList<string> Warnings)
{
    private const int WarningsInSummary = 8;

    /// <summary>The asset report of the published project, or null when it could not be made (a warning says why).</summary>
    public AssetReport? Assets { get; init; }

    /// <summary>What the author is told at the end: where the game is, and the first warnings.</summary>
    public string Summary()
    {
        var summary = $"The game is published in\n{OutputFolder}";
        if (Warnings.Count == 0)
        {
            return summary;
        }

        var shown = string.Concat(Warnings.Take(WarningsInSummary).Select(warning => $"- {warning}\n"));
        var more = Warnings.Count > WarningsInSummary ? $"and {Warnings.Count - WarningsInSummary} more, in the log." : string.Empty;
        return $"{summary}\n\n{Warnings.Count} warning{(Warnings.Count > 1 ? "s" : string.Empty)}:\n{shown}{more}".TrimEnd();
    }
}

/// <summary>
/// Publishes a project into a folder that runs on its own (ADR-0602). The work is done in <c>&lt;output&gt;.work</c>; the folder
/// takes its name only when it is complete, so a previous publication stays until the new one is in place; meanwhile it is
/// <c>&lt;output&gt;.previous</c>. Only an empty folder
/// or a publication of the same game that holds nothing else is ever replaced.
/// </summary>
public sealed class GamePublisher
{
    public const string MarkerFileName = PublicationFolder.MarkerFileName;

    private const string WorkMarkerFileName = ".casaengine-publication-work";
    private const string PreviousSuffix = ".previous";

    private readonly Func<string, CompiledEffect>? _compileEffect;
    private readonly Action<LauncherPublication> _publishLauncher;
    private readonly Func<string, int, string, CancellationToken, int?> _startGame;
    private readonly Action<string, string> _moveFolder;

    /// <param name="compileEffect">Compiles an effect source; required when the project has one.</param>
    /// <param name="publishLauncher">Replaces <c>dotnet publish</c> in the tests.</param>
    /// <param name="startGame">Replaces the start of the published game in the tests.</param>
    /// <param name="moveFolder">Replaces <see cref="Directory.Move"/> in the tests.</param>
    public GamePublisher(
        Func<string, CompiledEffect>? compileEffect = null, Action<LauncherPublication>? publishLauncher = null,
        Func<string, int, string, CancellationToken, int?>? startGame = null, Action<string, string>? moveFolder = null)
    {
        _moveFolder = moveFolder ?? Directory.Move;
        _compileEffect = compileEffect;
        _publishLauncher = publishLauncher ?? LauncherPublisher.Publish;
        _startGame = startGame ?? PublishChecks.StartGame;
    }

    /// <exception cref="PublishException">The publication cannot be made; nothing of the previous one changed.</exception>
    /// <exception cref="OperationCanceledException">It was cancelled before the output was replaced.</exception>
    public GamePublishReport Publish(
        GamePublishRequest request, Action<string>? progress = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.OutputFolder))
        {
            throw new PublishException("No output folder was given.");
        }

        var plan = PublishPlan.Create(request.ProjectFile);
        var output = Path.TrimEndingDirectorySeparator(Path.GetFullPath(request.OutputFolder));
        var engine = Path.GetFullPath(request.EngineFolder);
        var codeFolders = PublishScripts.FindModules(plan)
            .Where(module => module.CsprojPath != null)
            .Select(module => Path.GetDirectoryName(module.CsprojPath)!)
            .ToList();
        ThrowIfNotApart(output, codeFolders.Prepend(plan.ProjectFolder));
        ThrowIfOutputNotReplaceable(plan, output);
        // Known from the plan: said before the minutes of a build.
        PublishChecks.ThrowIfCatalogueFileMissing(plan.ProjectFolder);

        // A sibling of the output, so the moves at the end stay on one disk.
        var work = Path.Combine(
            Path.GetDirectoryName(output) ?? output, Path.GetFileName(output).Replace("'", "_") + ".work");
        ThrowIfThePathCannotBeCompiled([engine, work, .. codeFolders]);
        var running = CreateWorkFolder(work);
        try
        {
            // The proof that the project stays as it is: its folder and those of its C# projects.
            var sources = codeFolders.Prepend(plan.ProjectFolder).ToList();
            var before = PublishChecks.Snapshot(sources);
            var game = Path.Combine(work, "publication");

            progress?.Invoke($"Publishing the launcher as '{plan.Settings.Name}'...");
            _publishLauncher(new LauncherPublication(
                engine, plan.Settings.Name, plan.Settings.IconPath, Path.Combine(work, "launcher"), game, cancellation));
            cancellation.ThrowIfCancellationRequested();

            PublishChecks.ThrowIfDebugTools(game, engine);

            progress?.Invoke("Writing the Game folder...");
            var gameFolder = Path.Combine(game, "Game");
            PublishGameFolder.Write(plan, gameFolder, _compileEffect);
            MakeWritable(game);

            PublishChecks.ThrowIfCatalogueFileMissing(gameFolder);
            PublishChecks.ThrowIfScreenBoundToAbsolutePath(gameFolder);

            progress?.Invoke("Building the scripts and plugins...");
            IReadOnlyList<string> warnings =
            [
                .. LeftOutWarnings(plan),
                .. PublishScripts.Build(plan, gameFolder, new PublishScriptsOptions(Path.Combine(work, "scripts"), game, engine, cancellation)),
            ];

            var assets = ReportAssets(plan, gameFolder, cancellation, ref warnings);

            PublishLicences.Copy(engine, game);
            foreach (var symbols in Directory.GetFiles(game, "*.pdb", SearchOption.AllDirectories))
            {
                File.Delete(symbols);
            }

            // A copy keeps the read-only mark of its source, and a later publication could not remove it.
            MakeWritable(game);
            PublicationFolder.WriteMarker(game, plan.Settings.Name);

            if (request.RunSeconds > 0)
            {
                progress?.Invoke($"Starting the published game for {request.RunSeconds}s...");
                // On a copy: what the game writes or rewrites while it is tried does not go out.
                var trial = Path.Combine(work, "trial");
                CopyFolder(game, trial);
                PublishChecks.ThrowIfTheGameFails(
                    Path.Combine(trial, plan.Settings.Name + ".exe"), request.RunSeconds, Path.Combine(work, "game-log.txt"),
                    (executable, seconds, logFile) => _startGame(executable, seconds, logFile, cancellation));
            }

            PublishChecks.ThrowIfChanged(before, PublishChecks.Snapshot(sources));
            // The last moment: the replacement itself is not interrupted.
            cancellation.ThrowIfCancellationRequested();

            progress?.Invoke("Replacing the output folder...");
            // Looked at again: a file may have been put there while the publication was made.
            var previousEntries = PublicationFolder.ReadReplaceable(output, plan.Settings.Name);
            if (Replace(game, output, previousEntries) is { } left)
            {
                warnings = [.. warnings, left];
            }

            return new GamePublishReport(output, plan, warnings) { Assets = assets };
        }
        finally
        {
            running.Dispose();
            DeleteIfPossible(work);
        }
    }

    // It informs only: a publication does not fail on it.
    private static AssetReport? ReportAssets(
        PublishPlan plan, string gameFolder, CancellationToken cancellation, ref IReadOnlyList<string> warnings)
    {
        try
        {
            // The assemblies this publication has just built, not those the editor last built.
            var assemblies = PublishScripts.FindModules(plan)
                .Select(module => PublishScripts.PublishedPath(plan, gameFolder, module))
                .ToList();
            return AssetReport.Create(plan.ProjectFile, assemblies, cancellation: cancellation);
        }
        catch (Exception exception) when (exception is PublishException or IOException or UnauthorizedAccessException)
        {
            warnings = [.. warnings, $"The asset report could not be made: {exception.Message}"];
            return null;
        }
    }

    // Secrets first. A module of the project is published by its build, so it is not one of the files left out.
    private static IEnumerable<string> LeftOutWarnings(PublishPlan plan)
    {
        // With the dependency list that a build puts beside a module.
        var modules = PublishScripts.FindModules(plan)
            .SelectMany(module => new[] { module.AssemblyPath, Path.ChangeExtension(module.AssemblyPath, ".deps.json") })
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return plan.SecretFields
            .Select(field =>
                $"project.json is published with what its name says is a key or a password, in '{field}': remove it before giving the game away.")
            .Concat(plan.Secrets.Select(file => $"Not published, it may hold a key or a password: {file}"))
            .Concat(plan.IncludeWarnings)
            .Concat(plan.Links.Select(folder => $"Not published, a link is not followed: {folder}"))
            .Concat(plan.Unknown
                .Where(file => !modules.Contains(Path.GetFullPath(Path.Combine(plan.ProjectFolder, file))))
                .Select(file => $"Not published, the engine does not read this type (name it in 'Include' of publish.json to ship it): {file}"));
    }

    private static void ThrowIfOutputNotReplaceable(PublishPlan plan, string output)
    {
        if (File.Exists(output))
        {
            throw new PublishException($"The output is a file: {output}");
        }

        if (Directory.Exists(output + PreviousSuffix) || File.Exists(output + PreviousSuffix))
        {
            throw new PublishException(
                $"'{output + PreviousSuffix}' holds an older publication, or something else: move or remove it.");
        }

        PublicationFolder.ReadReplaceable(output, plan.Settings.Name);
    }

    // The compiler refuses a path map with an apostrophe (CS8101), and the map is what keeps two publications identical.
    private static void ThrowIfThePathCannotBeCompiled(IEnumerable<string> folders)
    {
        var folder = folders.FirstOrDefault(path => path.Contains('\''));
        if (folder != null)
        {
            throw new PublishException(
                $"The game cannot be built in or from a folder whose path has an apostrophe: {folder}. Rename that folder, or choose another one.");
        }
    }

    // Where the folders really are: a junction can lead the output into the sources.
    private static void ThrowIfNotApart(string output, IEnumerable<string> sources)
    {
        var target = RealPath(output);
        foreach (var source in sources)
        {
            var real = RealPath(source);
            if (IsSameOrInside(target, real) || IsSameOrInside(real, target))
            {
                throw new PublishException(
                    $"The output folder must be apart from the folder of the project and those of its C# projects: {output} and {source}");
            }
        }
    }

    private static string RealPath(string path)
    {
        var directory = new DirectoryInfo(Path.GetFullPath(path));
        if (directory.Parent == null)
        {
            return directory.FullName;
        }

        var parent = RealPath(directory.Parent.FullName);
        var here = new DirectoryInfo(Path.Combine(parent, directory.Name));
        return here.LinkTarget != null && here.ResolveLinkTarget(returnFinalTarget: true) is { } end
            ? RealPath(end.FullName)
            : here.FullName;
    }

    private static void MakeWritable(string folder)
    {
        foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories))
        {
            file.IsReadOnly = false;
        }
    }

    private static void CopyFolder(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, directory)));
        }

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            File.Copy(file, Path.Combine(target, Path.GetRelativePath(source, file)));
        }
    }

    private static bool IsSameOrInside(string path, string folder)
    {
        var parent = Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar;
        return (Path.TrimEndingDirectorySeparator(path) + Path.DirectorySeparatorChar)
            .StartsWith(parent, StringComparison.OrdinalIgnoreCase);
    }

    // The marker of the work folder, held open while the publication runs: another one cannot take the folder from under it.
    private static FileStream CreateWorkFolder(string work)
    {
        PublicationFolder.ThrowIfLink(work);
        if (Directory.Exists(work))
        {
            // Left by a run that was stopped: only such a folder is removed.
            if (!File.Exists(Path.Combine(work, WorkMarkerFileName)))
            {
                throw new PublishException($"'{work}' exists and is not the work folder of a publication: remove or rename it.");
            }

            try
            {
                using var stopped = new FileStream(
                    Path.Combine(work, WorkMarkerFileName), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException exception)
            {
                throw new PublishException($"A publication into this output is already running: {work}", exception);
            }

            DeleteTree(work);
        }

        Directory.CreateDirectory(work);
        return new FileStream(Path.Combine(work, WorkMarkerFileName), FileMode.CreateNew, FileAccess.Write, FileShare.None);
    }

    /// <returns>A warning when something of the previous publication could not be removed.</returns>
    private string? Replace(string publication, string output, IReadOnlyDictionary<string, string> previousEntries)
    {
        var previous = output + PreviousSuffix;
        var movedAside = false;
        try
        {
            if (Directory.Exists(output))
            {
                _moveFolder(output, previous);
                movedAside = true;
            }

            _moveFolder(publication, output);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            var kept = movedAside && !TryMove(previous, output) ? $" The previous publication is kept in {previous}" : string.Empty;
            throw new PublishException(
                $"The output folder cannot be replaced; is the game still running? {exception.Message}{kept}", exception);
        }

        return movedAside && !PublicationFolder.Remove(previous, previousEntries)
            ? $"Part of the previous publication could not be removed and is kept in {previous}: remove it before publishing again."
            : null;
    }

    private bool TryMove(string from, string to)
    {
        try
        {
            _moveFolder(from, to);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // A copy keeps the read-only mark of its source, and a publication that failed left them so: they would stop the removal
    // half way. Nothing is changed or removed through a link.
    private static void DeleteTree(string folder)
    {
        var everything = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", everything))
        {
            file.IsReadOnly = false;
        }

        Directory.Delete(folder, recursive: true);
    }

    private static void DeleteIfPossible(string folder)
    {
        try
        {
            DeleteTree(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The next publication removes it: it holds the marker of a work folder.
        }
    }
}
