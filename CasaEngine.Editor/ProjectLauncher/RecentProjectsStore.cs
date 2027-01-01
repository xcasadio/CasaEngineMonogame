using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Runtime;
using Newtonsoft.Json;

namespace CasaEngine.Editor.ProjectLauncher;

/// <summary>
/// The list of recently opened projects, kept with the user preferences so that it does not depend on the folder the
/// editor is started from. A list written by an earlier editor in the current folder is taken over once and left there.
/// </summary>
internal sealed class RecentProjectsStore
{
    public const string FileName = "mostRecentProjects.json";

    private readonly string _filePath;
    private readonly string _previousFilePath;
    private readonly Action<string> _warn;

    public RecentProjectsStore(string filePath, string previousFilePath = FileName, Action<string> warn = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = filePath;
        _previousFilePath = previousFilePath;
        _warn = warn ?? Logs.WriteWarning;
    }

    /// <summary>
    /// The folder of the list: the one of the user preferences. At start-up the list opens before the preferences
    /// store exists, so the folder is then the one that store will use; an automated run never gets the user's.
    /// </summary>
    public static string DirectoryFor(EditorPreferencesStore preferences, bool hasAutomation)
        => Path.GetDirectoryName(preferences?.FilePath ?? EditorPreferencesStore.FilePathFor(hasAutomation));

    public List<string> Load()
    {
        if (File.Exists(_filePath))
        {
            return Read(_filePath) ?? new List<string>();
        }

        if (!File.Exists(_previousFilePath))
        {
            return new List<string>();
        }

        var previous = Read(_previousFilePath);
        if (previous == null)
        {
            return new List<string>();
        }

        Save(previous);
        return previous;
    }

    public void Save(IEnumerable<string> projects)
    {
        try
        {
            var json = JsonConvert.SerializeObject(projects.Distinct().ToList(), Formatting.Indented);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_filePath)));
            File.WriteAllText(_filePath, json);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _warn($"The recent projects could not be written to '{_filePath}': {exception.Message}");
        }
    }

    /// <summary>Puts <paramref name="project"/> at the head of the list.</summary>
    public void Remember(string project)
    {
        var projects = Load();
        projects.Remove(project);
        projects.Insert(0, project);
        Save(projects);
    }

    private List<string> Read(string path)
    {
        try
        {
            return JsonConvert.DeserializeObject<List<string>>(File.ReadAllText(path)) ?? new List<string>();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            _warn($"The recent projects could not be read from '{path}': {exception.Message}");
            return null;
        }
    }
}
