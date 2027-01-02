using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.MaterialGraphs;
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
internal sealed class MaterialGraphPanel : IDisposable
{
    private readonly MGWindow _window;
    private readonly MaterialGraphDocumentMapper _mapper = new();
    private readonly Func<MaterialGraph, string, string, CancellationToken, Task<MaterialGraphBuild>> _build;
    private MGGraphView _view;
    private MGDockPanel _content;
    private GraphDocument _document = new();
    private Guid _shaderAssetId;
    private Guid _definitionAssetId;
    private string _readOnlyReason;
    private Task<MaterialGraphBuild> _pending;
    private CancellationTokenSource _cancellation;
    private MaterialGraphBuild _lastBuild;

    public MaterialGraphPanel(MGWindow window, EditorHistoryService history, EditorHistoryContext context,
        Func<MaterialGraph, string, string, CancellationToken, Task<MaterialGraphBuild>> build = null)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _build = build ?? MaterialGraphBuild.CreateAsync;
        Commands = new MaterialGraphCommandStack(history, context, () => _readOnlyReason != null);
        Inspector = new MaterialGraphInspector(this, window);
    }

    /// <summary>The generated files are written, or the reason they are not is known.</summary>
    public event Action<MaterialGraphPanel, MaterialGraphGeneration> Generated;

    public MaterialGraphCommandStack Commands { get; }

    public MaterialGraphInspector Inspector { get; }

    /// <summary>Applies the text being typed in the Inspector, which makes it an unsaved change.</summary>
    public void CommitPendingEdit() => Inspector.CommitPendingEdit();

    public string FullPath { get; private set; }

    public string RelativePath { get; private set; }

    public string ReadOnlyReason => _readOnlyReason;

    public bool IsGenerating => _pending != null;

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

        _content.TryAddChild(View, Dock.Bottom);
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
            graph = MaterialGraphJsonSerializer.Load(File.ReadAllText(fullPath), relative);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            errorMessage = exception.Message;
            return false;
        }

        FullPath = fullPath;
        RelativePath = relative;
        _shaderAssetId = graph.ShaderAssetId;
        _definitionAssetId = graph.DefinitionAssetId;
        _readOnlyReason = graph.ReadOnlyReason;
        _document = _mapper.ToDocument(graph);
        _document.Compatibility = new MaterialGraphCompatibility(_mapper);
        _document.GraphChanged += (_, _) => Inspector.Invalidate();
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

        if (!File.Exists(FullPath))
        {
            errorMessage = $"'{RelativePath}' is no longer there: it was renamed, moved or deleted. Close this graph and open it again.";
            return false;
        }

        var graph = ToGraph();
        try
        {
            SafeFileWrite.Write(FullPath, Encoding.UTF8.GetBytes(MaterialGraphJsonSerializer.Save(graph)));
            CancelGeneration();
            _cancellation = new CancellationTokenSource();
            string workFolder = Path.Combine(EngineEnvironment.ProjectPath, ".cache", "material-graphs");
            _pending = _build(graph, RelativePath, workFolder, _cancellation.Token);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            errorMessage = exception.Message;
            return false;
        }

        return true;
    }

    /// <summary>Saves the graph as one that never generated anything: it then gets files of its own.</summary>
    public bool TrySaveWithOwnFiles(out string errorMessage)
    {
        _shaderAssetId = Guid.Empty;
        _definitionAssetId = Guid.Empty;
        return TrySave(out errorMessage);
    }

    /// <summary>Writes the generated files over the ones changed by hand, which the author agreed to lose.</summary>
    public void ReplaceEditedFiles()
    {
        if (_lastBuild != null && _pending == null)
        {
            Write(_lastBuild, replaceEditedFiles: true);
        }
    }

    /// <summary>Called on the game thread each update: writes what a finished compilation gave.</summary>
    public void Update()
    {
        Inspector.Update();
        if (_pending is { IsCompleted: true })
        {
            CompleteGeneration();
        }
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
            Write(pending.GetAwaiter().GetResult(), replaceEditedFiles: false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Logs.WriteError($"Material graph '{RelativePath}': its effect was not generated: {exception.Message}");
        }
    }

    private void Write(MaterialGraphBuild build, bool replaceEditedFiles)
    {
        _lastBuild = build;
        var result = MaterialGraphFiles.Save(build, replaceEditedFiles);
        _shaderAssetId = build.Graph.ShaderAssetId;
        _definitionAssetId = build.Graph.DefinitionAssetId;
        Generated?.Invoke(this, new MaterialGraphGeneration(build, result));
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
        CompleteGeneration();
        CancelGeneration();
        Generated = null;
    }
}
