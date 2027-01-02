using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration;
using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Graph;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Controls;

/// <summary>What a save of a graph document did once its effect is compiled.</summary>
internal sealed record MaterialGraphGeneration(MaterialGraphBuild Build, MaterialGraphSaveResult Result);

/// <summary>
/// The document of a <c>.materialgraph</c> file: the graph view, its history and its save. A save writes the graph at once
/// and compiles beside the game thread; <see cref="Update"/> writes the effect and the material type when they are ready.
/// </summary>
internal sealed partial class MaterialGraphPanel : IDisposable
{
    private readonly MGWindow _window;
    private readonly MaterialGraphDocumentMapper _mapper = new();
    private readonly Func<MaterialGraph, string, string, CancellationToken, Task<MaterialGraphBuild>> _build;
    private MGGraphView _view;
    private MGDockPanel _content;
    private GraphDocument _document = new();
    // The content last read or written: anything else on disk is another program's change.
    private string _fileVersion;
    private string _projectPath;
    private Guid _catalogId;
    // The ids a graph had before it asked for files of its own.
    private (Guid Shader, Guid Definition)? _previousIds;
    private Guid _shaderAssetId;
    private Guid _definitionAssetId;
    private string _readOnlyReason;
    private Task<MaterialGraphBuild> _pending;
    private CancellationTokenSource _cancellation;
    private MaterialGraphBuild _lastBuild;
    private int _pendingRequest;
    private int _lastBuildRequest;

    public MaterialGraphPanel(MGWindow window, EditorHistoryService history, EditorHistoryContext context,
        Func<MaterialGraph, string, string, CancellationToken, Task<MaterialGraphBuild>> build = null,
        Func<MaterialGraphPreview> createPreview = null)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _build = build ?? MaterialGraphBuild.CreateAsync;
        Commands = new MaterialGraphCommandStack(history, context, () => _readOnlyReason != null);
        Inspector = new MaterialGraphInspector(this, window);
        _preview = createPreview?.Invoke();
        AutoApply = _preview != null;
    }

    /// <summary>The generated files are written, or the reason they are not is known.</summary>
    public event Action<MaterialGraphPanel, MaterialGraphGeneration> Generated;

    /// <summary>A save was accepted but nothing could be generated from it, for the given reason.</summary>
    public event Action<MaterialGraphPanel, string> NotGenerated;

    public MaterialGraphCommandStack Commands { get; }

    public MaterialGraphInspector Inspector { get; }

    /// <summary>Applies the text being typed in the Inspector, which makes it an unsaved change.</summary>
    public void CommitPendingEdit() => Inspector.CommitPendingEdit();

    public string FullPath { get; private set; }

    public string RelativePath { get; private set; }

    public string ReadOnlyReason => _readOnlyReason;

    /// <summary>
    /// Puts <see cref="FullPath"/> and <see cref="RelativePath"/> where the asset is now: the content browser can rename or
    /// move it while it is open. False, with a message, when it cannot be told (see <see cref="OpenAssetFile"/>).
    /// </summary>
    public bool TryFollowFile(out string errorMessage)
    {
        errorMessage = null;
        if (RelativePath == null || _projectPath != EngineEnvironment.ProjectPath)
        {
            return true;
        }

        string relative = RelativePath;
        if (!OpenAssetFile.TryFollow(_catalogId, ref relative, out errorMessage))
        {
            return false;
        }

        relative = relative.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        if (!string.Equals(relative, RelativePath, StringComparison.Ordinal))
        {
            RelativePath = relative;
            FullPath = Path.Combine(_projectPath, relative);
        }

        return true;
    }

    /// <summary>The author has just answered not to overwrite the changed file: the refused save need not say so again.</summary>
    public bool OverwriteDeclined { get; set; }

    public bool IsGenerating => _pending != null;

    /// <summary>Why the compilation of the last save wrote nothing, outside the errors of the graph; null when it did.</summary>
    public string GenerationFailure { get; private set; }

    /// <summary>What the last save generated, or null before its compilation ends.</summary>
    public MaterialGraphGeneration LastGeneration { get; private set; }

    public MGGraphView View
    {
        get
        {
            if (_view == null)
            {
                _view = new MGGraphView(_window)
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    NodePalette = MaterialGraphDocumentMapper.CreatePalette(),
                    Commands = Commands,
                    ReplaceSingleInputConnections = true,
                    SnapToGrid = true,
                    // The grid only helps to align: it must not compete with the nodes.
                    GridLineBrush = new MGSolidFillBrush(Color.White * 0.025f),
                    MajorGridLineBrush = new MGSolidFillBrush(Color.White * 0.05f),
                    EdgeBrush = new MGSolidFillBrush(new Color(110, 140, 175)),
                };
                _view.Document = _document;
            }

            return _view;
        }
    }

    public MGElement CreateContent()
    {
        if (_content != null)
        {
            return _content;
        }

        _content = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        if (_readOnlyReason != null)
        {
            _content.TryAddChild(new MGTextBlock(_window, _readOnlyReason) { WrapText = true, Margin = new MonoGame.Extended.Thickness(6) }, Dock.Top);
        }

        _content.TryAddChild(CreateToolbar(), Dock.Top);
        _messages = new MGTextBlock(_window, string.Join("\n", Messages), AllowsInlineFormatting: false)
        {
            WrapText = true,
            Margin = new MonoGame.Extended.Thickness(6, 2),
        };
        var messageScroll = new MGScrollViewer(_window) { MaxHeight = 96 };
        messageScroll.SetContent(_messages);
        _content.TryAddChild(messageScroll, Dock.Bottom);
        if (_preview != null)
        {
            var preview = _preview.CreateContent();
            preview.PreferredWidth = 340;
            _content.TryAddChild(preview, Dock.Right);
        }

        _center = new MGBorder(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _center.SetContent(View);
        _content.TryAddChild(_center, Dock.Bottom);
        return _content;
    }

    /// <summary>Reads the graph of a file of the project. A file that cannot be read gives the reason and changes nothing.</summary>
    public bool TryLoad(string fullPath, out string errorMessage)
    {
        errorMessage = null;
        string relative = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        MaterialGraph graph;
        try
        {
            FullPath = fullPath;
            _fileVersion = ReadExternalVersion();
            graph = MaterialGraphJsonSerializer.Load(File.ReadAllText(fullPath), relative);
            _document = _mapper.ToDocument(graph);
        }
        catch (Exception exception) when (IsRecoverable(exception))
        {
            errorMessage = $"Material graph '{relative}' cannot be opened: {exception.Message}";
            return false;
        }

        RelativePath = relative;
        _projectPath = EngineEnvironment.ProjectPath;
        _catalogId = OpenAssetFile.CatalogIdOf(relative);
        _shaderAssetId = graph.ShaderAssetId;
        _definitionAssetId = graph.DefinitionAssetId;
        _readOnlyReason = graph.ReadOnlyReason;
        if (_readOnlyReason == null && _mapper.UnreadableLink is { } link)
        {
            // A save would lose the link.
            _readOnlyReason = $"Material graph '{relative}': the link from '{link.From}.{link.Output}' to '{link.To}.{link.Input}' "
                + "names a port that does not exist. It is shown without that link and is not saved: fix the file and open it again.";
        }

        _document.Compatibility = new MaterialGraphCompatibility(_mapper);
        _document.GraphChanged += (_, _) => OnGraphChanged();
        // The first update checks the graph, and compiles it for the preview without waiting.
        _changed = true;
        _changedAt = 0;
        if (_view != null)
        {
            _view.Document = _document;
        }

        return true;
    }

    /// <summary>The id a node of the view has in the file.</summary>
    public string ToGraphId(Guid nodeId) => _mapper.NodeIdOf(nodeId);

    public MaterialGraph ToGraph()
    {
        var graph = _mapper.ToGraph(_document);
        graph.ShaderAssetId = _shaderAssetId;
        graph.DefinitionAssetId = _definitionAssetId;
        return graph;
    }

    /// <summary>True when the graph names generated files of its own.</summary>
    public bool NamesGeneratedFiles => _shaderAssetId != Guid.Empty || _definitionAssetId != Guid.Empty;

    /// <summary>
    /// True when the generated files the graph names are those of another graph, as the ones a copy names: the ones of an
    /// original are never given away.
    /// </summary>
    public bool CanGenerateOwnFiles => NamesGeneratedFiles && !IsOwnFile(_shaderAssetId) && !IsOwnFile(_definitionAssetId);

    /// <summary>What the file holds now, or null when it is gone.</summary>
    public string ReadExternalVersion()
    {
        try
        {
            return File.Exists(FullPath) ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(FullPath))) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Held by another program: what it holds is unknown, so it counts as changed.
            return "unreadable";
        }
    }

    /// <summary>True when another program changed the file since it was read or written here.</summary>
    public bool HasExternalConflict()
        => _readOnlyReason == null && TryFollowFile(out _) && ReadExternalVersion() is { } version && version != _fileVersion;

    /// <summary>The author agreed to lose this version of the file.</summary>
    public void AcceptExternalVersion(string version) => _fileVersion = version;

    /// <summary>
    /// Writes the graph, then starts the generation of its effect and material type. A graph that is only shown is not written.
    /// </summary>
    public bool TrySave(out string errorMessage)
    {
        errorMessage = null;
        CommitPendingEdit();
        if (_readOnlyReason != null)
        {
            errorMessage = _readOnlyReason;
            return false;
        }

        if (!TryFollowFile(out errorMessage))
        {
            return false;
        }

        if (!File.Exists(FullPath))
        {
            errorMessage = $"'{RelativePath}' is no longer there: it was renamed, moved or deleted. Give the file its old name and "
                + "place back, then save again. Closing this graph without saving loses its changes.";
            return false;
        }

        var graph = ToGraph();
        LastGeneration = null;
        GenerationFailure = null;
        try
        {
            if (HasExternalConflict())
            {
                errorMessage = $"'{RelativePath}' changed on disk since it was loaded. Save it in the editor and answer Yes to overwrite it.";
                return false;
            }

            WriteGraphFile(graph);
            CancelGeneration();
            _cancellation = new CancellationTokenSource();
            string workFolder = Path.Combine(EngineEnvironment.ProjectPath, ".cache", "material-graphs");
            _pending = _build(graph, RelativePath, workFolder, _cancellation.Token);
            _pendingRequest = ++_requests;
        }
        catch (Exception exception) when (IsRecoverable(exception))
        {
            errorMessage = exception.Message;
            return false;
        }

        return true;
    }

    /// <summary>Saves the graph as one that never generated anything: it then gets files of its own.</summary>
    public bool TrySaveWithOwnFiles(out string errorMessage)
    {
        var previous = (_shaderAssetId, _definitionAssetId);
        _shaderAssetId = Guid.Empty;
        _definitionAssetId = Guid.Empty;
        if (!TrySave(out errorMessage))
        {
            (_shaderAssetId, _definitionAssetId) = previous;
            return false;
        }

        _previousIds = previous;
        return true;
    }

    /// <summary>
    /// Writes the generated files over the ones changed by hand, which the author agreed to lose. The answer can come after the
    /// document is closed, but not after its project is left.
    /// </summary>
    public void ReplaceEditedFiles()
    {
        if (_lastBuild == null || _pending != null || _projectPath != EngineEnvironment.ProjectPath)
        {
            return;
        }

        try
        {
            Write(_lastBuild, _lastBuildRequest, replaceEditedFiles: true);
        }
        catch (Exception exception) when (IsRecoverable(exception))
        {
            ReportGenerationFailure(exception);
        }
    }

    /// <summary>Called on the game thread each update: writes what a finished compilation gave.</summary>
    public void Update(GameTime gameTime = null)
    {
        Inspector.Update();
        if (_pending is { IsCompleted: true })
        {
            CompleteGeneration();
        }

        UpdatePreview(gameTime);
    }

    /// <summary>Waits for the compilation of the last save, so that closing or leaving loses nothing of it.</summary>
    public void CompleteGeneration()
    {
        var pending = _pending;
        if (pending == null)
        {
            return;
        }

        _pending = null;
        try
        {
            Write(pending.GetAwaiter().GetResult(), _pendingRequest, replaceEditedFiles: false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception) when (IsRecoverable(exception))
        {
            ReportGenerationFailure(exception);
        }
    }

    // A file, the disk or the compiler must not close the editor and lose the other documents.
    private static bool IsRecoverable(Exception exception) => exception is not (OutOfMemoryException or StackOverflowException);

    private void ReportGenerationFailure(Exception exception)
    {
        GenerationFailure = $"Material graph '{RelativePath}': its effect was not generated: {exception.Message}";
        Logs.WriteError(GenerationFailure);
        NotGenerated?.Invoke(this, GenerationFailure);
    }

    private void Write(MaterialGraphBuild build, int request, bool replaceEditedFiles)
    {
        _lastBuild = build;
        _lastBuildRequest = request;
        // Renamed, moved or deleted since the save: writing would bring the old file back, beside the new one.
        if (!TryFollowFile(out _) || build.GraphFile != RelativePath || !File.Exists(FullPath))
        {
            SkipGeneration($"Material graph '{build.GraphFile}' is no longer there: nothing was generated.");
            return;
        }

        // The second half writes the graph too: it must not undo a change made while the effect compiled.
        if (HasExternalConflict())
        {
            SkipGeneration($"Material graph '{RelativePath}' changed on disk while its effect compiled: nothing was generated.");
            return;
        }

        MaterialGraphSaveResult result;
        try
        {
            result = MaterialGraphFiles.Save(build, replaceEditedFiles);
        }
        finally
        {
            _fileVersion = ReadExternalVersion();
        }

        _shaderAssetId = build.Graph.ShaderAssetId;
        _definitionAssetId = build.Graph.DefinitionAssetId;
        if (_previousIds is { } previous && result.Refusal != null)
        {
            var graph = build.Snapshot;
            graph.ShaderAssetId = _shaderAssetId = previous.Shader;
            graph.DefinitionAssetId = _definitionAssetId = previous.Definition;
            WriteGraphFile(graph);
        }

        _previousIds = null;
        // What was saved is what the preview shows, unless a later Apply is still compiling.
        if (_applying == null)
        {
            Show(build, request);
        }

        LastGeneration = new MaterialGraphGeneration(build, result);
        Generated?.Invoke(this, LastGeneration);
    }

    private void SkipGeneration(string reason)
    {
        GenerationFailure = reason;
        Logs.WriteWarning(reason);
        NotGenerated?.Invoke(this, reason);
    }

    private void WriteGraphFile(MaterialGraph graph)
    {
        SafeFileWrite.Write(FullPath, Encoding.UTF8.GetBytes(MaterialGraphJsonSerializer.Save(graph)));
        _fileVersion = ReadExternalVersion();
    }

    // A generated file is this graph's when it carries its name and lies beside it. One lying elsewhere is another graph's
    // when any other graph of the project names it: that one is the original, under this name or a new one, and this its copy.
    private bool IsOwnFile(Guid id)
    {
        if (AssetCatalog.Get(id)?.FileName is not { } file
            || !string.Equals(Path.GetFileNameWithoutExtension(file), Path.GetFileNameWithoutExtension(FullPath), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string beside = Path.GetFullPath(Path.Combine(EngineEnvironment.ProjectPath,
            Path.ChangeExtension(file, Constants.FileNameExtensions.MaterialGraph)));
        return string.Equals(beside, Path.GetFullPath(FullPath), StringComparison.OrdinalIgnoreCase) || !AnotherGraphNamesThem();
    }

    private bool AnotherGraphNamesThem()
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        string self = Path.GetFullPath(FullPath);
        string cache = Path.GetFullPath(Path.Combine(EngineEnvironment.ProjectPath, ".cache")) + Path.DirectorySeparatorChar;
        foreach (string file in Directory.EnumerateFiles(EngineEnvironment.ProjectPath,
                     "*" + Constants.FileNameExtensions.MaterialGraph, options))
        {
            string graph = Path.GetFullPath(file);
            if (!string.Equals(graph, self, StringComparison.OrdinalIgnoreCase)
                && !graph.StartsWith(cache, StringComparison.OrdinalIgnoreCase)
                && MaterialGraphFiles.NamesFiles(graph, _shaderAssetId, _definitionAssetId))
            {
                return true;
            }
        }

        return false;
    }

    private void CancelGeneration()
    {
        _cancellation?.Cancel();
        _cancellation?.Dispose();
        _cancellation = null;
        _pending = null;
    }

    public void Dispose()
    {
        _preview?.Dispose();
        _preview = null;
        CancelApply();
        CompleteGeneration();
        CancelGeneration();
        Generated = null;
        NotGenerated = null;
    }
}
