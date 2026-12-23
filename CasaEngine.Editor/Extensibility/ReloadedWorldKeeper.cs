using System;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Scene.World;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Extensibility;

/// <summary>
/// The content of the edited world while the plugins are reloaded (ADR-0393). The new code can fail to open it: an empty world is then
/// shown in its place, and the content is kept, with its unsaved changes, until a reload opens it or another world replaces it.
/// </summary>
internal sealed class ReloadedWorldKeeper
{
    private JObject _content;
    private string _fileName;
    private World _placeholder;

    /// <summary>True while <paramref name="currentWorld"/> only stands for a world that could not be opened.</summary>
    public bool IsWaiting(World currentWorld) => _content != null && _placeholder != null && ReferenceEquals(_placeholder, currentWorld);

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

    /// <summary>Opens the captured world again, if there is one.</summary>
    /// <param name="open">Makes a world the current one and loads it.</param>
    /// <param name="showPlaceholder">Shows an empty world after a failure, and returns it.</param>
    /// <returns>Null, or why the world could not be opened.</returns>
    public string TryRestore(Action<World> open, Func<World> showPlaceholder)
    {
        if (_content == null)
        {
            return null;
        }

        try
        {
            open(EditorWorldPlaySnapshot.CreatePlayWorld((JObject)_content.DeepClone(), _fileName));
            Forget();
            return null;
        }
        catch (Exception exception)
        {
            Logs.WriteError($"The world '{_fileName}' could not be opened again after the reload of the plugins: {exception}");
            _placeholder = showPlaceholder();
            return exception.GetBaseException().Message;
        }
    }

    /// <summary>Writes the waiting content to the file of its world, as saving the opened world would.</summary>
    /// <param name="defaultFileName">The file of a world that has none.</param>
    public void Save(string defaultFileName)
        => EditorAssetWriterService.SaveDocument(string.IsNullOrWhiteSpace(_fileName) ? defaultFileName : _fileName, _content);

    public void Forget()
    {
        _content = null;
        _fileName = null;
        _placeholder = null;
    }
}
