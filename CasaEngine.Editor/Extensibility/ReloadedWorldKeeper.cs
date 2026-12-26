using CasaEngine.Core.Serialization;
using System;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Engine;
using CasaEngine.Framework.Scene.World;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Extensibility;

/// <summary>
/// The world the author edits, when the code of the project cannot open it (ADR-0406): an empty world is shown in its place until a
/// reload opens it or another world replaces it. A world that was being edited keeps its content here, with its unsaved changes; one
/// that never opened has only its file.
/// </summary>
internal sealed class ReloadedWorldKeeper
{
    // Null for a world that never opened: its file is read again, and is never written from here.
    private JObject _content;
    private string _fileName;
    private World _placeholder;

    /// <summary>True while <paramref name="currentWorld"/> only stands for a world that could not be opened.</summary>
    public bool IsWaiting(World currentWorld) => _placeholder != null && ReferenceEquals(_placeholder, currentWorld);

    /// <summary>Takes the content of the world before it is closed; what already waits is kept instead of its placeholder.</summary>
    /// <exception cref="InvalidOperationException">The world cannot be written; nothing is changed.</exception>
    public void Capture(World currentWorld)
    {
        if (IsWaiting(currentWorld))
        {
            return;
        }

        var content = currentWorld == null ? null : EditorWorldPlaySnapshot.Capture(currentWorld);
        Forget();
        _content = content;
        _fileName = currentWorld?.FileName;
    }

    /// <summary>
    /// Opens a world from its file. After a failure it is the one that waits, unless the content of another one already does: that
    /// content may have unsaved changes, so it stays.
    /// </summary>
    /// <param name="currentWorld">The world shown before.</param>
    /// <param name="open">Makes the world of the file the current one and loads it.</param>
    /// <param name="showPlaceholder">Shows an empty world after a failure, and returns it.</param>
    /// <returns>Null, or why the world could not be opened.</returns>
    public string TryOpen(string fileName, World currentWorld, Action open, Func<World> showPlaceholder)
    {
        try
        {
            open();
            Forget();
            return null;
        }
        catch (Exception exception)
        {
            if (!IsWaiting(currentWorld) || _content == null)
            {
                Forget();
                _fileName = fileName;
            }

            return ShowPlaceholder(fileName, exception, showPlaceholder);
        }
    }

    /// <summary>True when unsaved changes may be in what waits.</summary>
    public bool KeepsContent(World currentWorld) => IsWaiting(currentWorld) && _content != null;

    /// <summary>Opens the world that waits, or was captured, if there is one.</summary>
    /// <param name="open">Makes a world the current one and loads it.</param>
    /// <param name="showPlaceholder">Shows an empty world after a failure, and returns it.</param>
    /// <returns>Null, or why the world could not be opened.</returns>
    public string TryRestore(Action<World> open, Func<World> showPlaceholder)
    {
        if (_content == null && _fileName == null)
        {
            return null;
        }

        try
        {
            var content = _content == null
                ? JsonHelper.ParseObject(File.ReadAllText(Path.Combine(EngineEnvironment.ProjectPath, _fileName)))
                : (JObject)_content.DeepClone();
            open(EditorWorldPlaySnapshot.CreatePlayWorld(content, _fileName));
            Forget();
            return null;
        }
        catch (Exception exception)
        {
            return ShowPlaceholder(_fileName, exception, showPlaceholder);
        }
    }

    /// <summary>
    /// Opens the waiting world again when the project has no code to build, for instance once its file is repaired. False when no
    /// world waits: nothing is opened.
    /// </summary>
    /// <param name="currentWorld">The world shown now.</param>
    /// <param name="open">Makes a world the current one and loads it.</param>
    /// <param name="showPlaceholder">Shows an empty world after a failure, and returns it.</param>
    /// <param name="error">Null, or why the world could not be opened.</param>
    public bool TryRetry(World currentWorld, Action<World> open, Func<World> showPlaceholder, out string error)
    {
        error = null;
        if (!IsWaiting(currentWorld))
        {
            return false;
        }

        error = TryRestore(open, showPlaceholder);
        return true;
    }

    /// <summary>
    /// Writes the waiting content to the file of its world, as saving the opened world would. A world that never opened is not
    /// written.
    /// </summary>
    /// <param name="defaultFileName">The file of a world that has none.</param>
    public void Save(string defaultFileName)
    {
        if (_content != null)
        {
            EditorAssetWriterService.SaveDocument(string.IsNullOrWhiteSpace(_fileName) ? defaultFileName : _fileName, _content);
        }
    }

    public void Forget()
    {
        _content = null;
        _fileName = null;
        _placeholder = null;
    }

    private string ShowPlaceholder(string fileName, Exception exception, Func<World> showPlaceholder)
    {
        Logs.WriteError($"The world '{fileName}' could not be opened: {exception}");
        _placeholder = showPlaceholder();
        return exception.GetBaseException().Message;
    }
}
