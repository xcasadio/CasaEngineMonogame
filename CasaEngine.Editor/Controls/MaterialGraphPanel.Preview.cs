using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Configuration;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Controls;

// The preview, Apply, and what is wrong or costly in the graph (design D9, D10). Nothing here writes a file of the project.
internal sealed partial class MaterialGraphPanel
{
    private const long AutoApplyDelayMilliseconds = 500;

    private MaterialGraphPreview _preview;
    private Task<MaterialGraphBuild> _applying;
    private CancellationTokenSource _applyCancellation;
    private MaterialGraphValidation _validation;
    private List<MaterialGraphError> _compileErrors = new();
    // What the last compilation was asked for: the part of the graph that changes the effect.
    private string _requestedLogic;
    private bool _changed;
    private bool _applyNeeded;
    private long _changedAt;
    // The order the compilations were asked in: a save that ends after a later Apply must not bring the older effect back.
    private int _requests;
    private int _applyingRequest;
    private int _shownRequest;

    private MGTextBlock _messages;
    private MGTextBlock _cost;
    private MGBorder _center;
    private MGElement _codeView;
    private MGTextBlock _code;

    /// <summary>Compiles for the preview after a pause in the changes (step 0.2 of the change measured that it is short enough).</summary>
    public bool AutoApply { get; set; }

    public TimeSpan AutoApplyDelay { get; set; } = TimeSpan.FromMilliseconds(AutoApplyDelayMilliseconds);

    public MaterialGraphPreview Preview => _preview;

    /// <summary>The last compilation the preview shows, or null before the first one that succeeds.</summary>
    public MaterialGraphBuild AppliedBuild { get; private set; }

    public bool IsApplying => _applying != null;

    /// <summary>The errors, then the warnings, of the graph and of its last compilation.</summary>
    public IReadOnlyList<string> Messages { get; private set; } = [];

    public string CostText { get; private set; } = string.Empty;

    /// <summary>The textures and the settings that reach the surface.</summary>
    public int TextureCount { get; private set; }

    public int SettingCount { get; private set; }

    /// <summary>
    /// Compiles the graph as it is now for the preview; the latest request wins. False when the graph cannot be compiled:
    /// its errors are on its nodes, and the preview keeps the last valid effect.
    /// </summary>
    public bool Apply()
    {
        CommitPendingEdit();
        return ApplyWhatTheGraphHolds();
    }

    // Auto apply leaves the text being typed alone: only a request of the author commits it.
    private bool ApplyWhatTheGraphHolds()
    {
        Refresh();
        _changed = false;
        CancelApply();
        // A graph that cannot be compiled keeps the request, for when it is fixed.
        _applyNeeded = _readOnlyReason == null && !_validation.CanGenerate;
        ShowProblems();
        if (_readOnlyReason != null || !_validation.CanGenerate)
        {
            return false;
        }

        try
        {
            _applyCancellation = new CancellationTokenSource();
            string workFolder = Path.Combine(EngineEnvironment.ProjectPath, ".cache", "material-graphs");
            _applying = _build(ToGraph(), RelativePath, workFolder, _applyCancellation.Token);
            _applyingRequest = ++_requests;
        }
        catch (Exception exception) when (IsRecoverable(exception))
        {
            ReportGenerationFailure(exception);
            return false;
        }

        return true;
    }

    /// <summary>Waits for the compilation of the last Apply and shows it.</summary>
    public void CompleteApply()
    {
        var applying = _applying;
        if (applying == null)
        {
            return;
        }

        _applying = null;
        try
        {
            Show(applying.GetAwaiter().GetResult(), _applyingRequest);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception) when (IsRecoverable(exception))
        {
            ReportGenerationFailure(exception);
        }
    }

    private void Show(MaterialGraphBuild build, int request)
    {
        if (request < _shownRequest)
        {
            return;
        }

        _shownRequest = request;
        // What the validation refuses is shown from the graph as it is now, which may be fixed since.
        _compileErrors = build.RefusedByValidation ? [] : build.Errors.ToList();
        if (build.Succeeded)
        {
            AppliedBuild = build;
            _preview?.Show(build.Type, build.ByteCode);
            _preview?.SetValues(ToGraph());
            if (_code != null)
            {
                _code.Text = build.Effect;
            }
        }

        ShowProblems();
    }

    private void OnGraphChanged()
    {
        _changed = true;
        _changedAt = Environment.TickCount64;
        Inspector.Invalidate();
    }

    private void UpdatePreview(GameTime gameTime)
    {
        if (_changed)
        {
            _changed = false;
            Refresh();
        }

        if (_applying is { IsCompleted: true })
        {
            CompleteApply();
        }

        if (AutoApply && _applyNeeded && _validation.CanGenerate
            && Environment.TickCount64 - _changedAt >= (long)AutoApplyDelay.TotalMilliseconds)
        {
            ApplyWhatTheGraphHolds();
        }

        if (gameTime != null)
        {
            _preview?.Update(gameTime);
        }
    }

    // A value of a setting shows at once; what changes the effect waits for an Apply.
    private void Refresh()
    {
        var graph = ToGraph();
        _validation = MaterialGraphValidation.Validate(graph);
        string logic = LogicOf(graph);
        if (logic != _requestedLogic)
        {
            _requestedLogic = logic;
            _applyNeeded = true;
        }

        _preview?.SetValues(graph);
        ShowProblems();
    }

    // Neither the places nor the names, the bounds and the defaults of the settings, nor the comments.
    private static string LogicOf(MaterialGraph graph)
    {
        var logic = new StringBuilder().Append(graph.Surface).Append(graph.TwoSided);
        foreach (var node in graph.Nodes)
        {
            logic.Append('|').Append(node.Id).Append(node.Type).Append(node.Key).Append(node.EmptyTexture).Append(node.Filter).Append(node.Wrap);
            foreach (var (port, value) in node.Inputs.OrderBy(input => input.Key, StringComparer.Ordinal))
            {
                logic.Append(port).Append(MaterialGraphDocumentMapper.Encode(value));
            }
        }

        foreach (var link in graph.Links)
        {
            logic.Append('|').Append(link.From).Append(link.Output).Append(link.To).Append(link.Input);
        }

        return logic.ToString();
    }

    private void ShowProblems()
    {
        if (_validation == null)
        {
            return;
        }

        var errors = new HashSet<string>(StringComparer.Ordinal);
        var warnings = new HashSet<string>(StringComparer.Ordinal);
        var messages = new List<string>();
        foreach (var problem in _validation.Problems.Where(problem => problem.Blocks))
        {
            errors.Add(problem.NodeId);
            messages.Add("Error: " + Describe(problem.NodeId, problem.Port, problem.Message));
        }

        foreach (var error in _compileErrors)
        {
            errors.Add(error.NodeId);
            messages.Add("Error: " + Describe(error.NodeId, null, error.Message));
        }

        foreach (var problem in _validation.Problems.Where(problem => !problem.Blocks))
        {
            warnings.Add(problem.NodeId);
            messages.Add("Warning: " + Describe(problem.NodeId, problem.Port, problem.Message));
        }

        // What only a compilation knows, such as its count of instructions.
        foreach (string warning in AppliedBuild?.Warnings ?? [])
        {
            if (_validation.Problems.All(problem => problem.Message != warning))
            {
                messages.Add("Warning: " + warning);
            }
        }

        Messages = messages;
        int textures = TextureCount = _validation.Reached.Count(node => node.Type == MaterialGraphNodeTypes.Texture);
        int settings = SettingCount = _validation.Reached.Count(node => MaterialGraphNodeTypes.IsParameter(node.Type));
        string instructions = AppliedBuild == null ? "-" : AppliedBuild.AddedInstructions.ToString(System.Globalization.CultureInfo.InvariantCulture);
        CostText = $"Added instructions: {instructions}   Textures: {textures}/{MaterialGraphValidation.MaxTextures}   Settings: {settings}";
        // Without Auto apply nothing else tells that what is shown is not the graph on screen.
        if (!AutoApply && _applyNeeded)
        {
            CostText += "   Preview out of date: press Apply";
        }

        MarkNodes(errors, warnings);
        if (_messages != null)
        {
            _messages.Text = string.Join("\n", Messages);
            _cost.Text = CostText;
        }
    }

    private string Describe(string nodeId, string port, string message)
    {
        var node = nodeId == null ? null : _document.Nodes.FirstOrDefault(candidate => ToGraphId(candidate.Id) == nodeId);
        return node == null ? message : port == null ? $"{node.Title}: {message}" : $"{node.Title}, {port}: {message}";
    }

    private void MarkNodes(HashSet<string> errors, HashSet<string> warnings)
    {
        bool changed = false;
        foreach (var node in _document.Nodes)
        {
            string id = ToGraphId(node.Id);
            changed |= Mark(node.EditorMetadata, "HasError", errors.Contains(id));
            changed |= Mark(node.EditorMetadata, "HasWarning", warnings.Contains(id));
        }

        if (changed)
        {
            _view?.SynchronizeDocument();
        }
    }

    private static bool Mark(IDictionary<string, string> metadata, string key, bool marked)
    {
        if (!marked)
        {
            return metadata.Remove(key);
        }

        if (metadata.ContainsKey(key))
        {
            return false;
        }

        metadata[key] = "true";
        return true;
    }

    private void CancelApply()
    {
        _applyCancellation?.Cancel();
        _applyCancellation?.Dispose();
        _applyCancellation = null;
        _applying = null;
    }

    private MGElement CreateToolbar()
    {
        var toolbar = new MGWrapPanel(_window, Orientation.Horizontal) { Spacing = 8, Margin = new MonoGame.Extended.Thickness(4) };
        toolbar.TryAddChild(EditorPanelControls.CreateTextButton(_window, "Apply", () => Apply(), 70));

        var auto = new MGCheckBox(_window) { VerticalAlignment = VerticalAlignment.Center, IsChecked = AutoApply };
        auto.SetContent(new MGTextBlock(_window, "Auto apply"));
        auto.OnCheckStateChanged += (_, args) => AutoApply = args.NewValue == true;
        toolbar.TryAddChild(auto);

        if (_preview != null)
        {
            toolbar.TryAddChild(MaterialPreviewViewport.CreateShapeSelector(_window, () => _preview.Shape, shape => _preview.Shape = shape));
        }

        toolbar.TryAddChild(EditorPanelControls.CreateTextButton(_window, "Code", ToggleCode, 70));
        _cost = new MGTextBlock(_window, CostText) { VerticalAlignment = VerticalAlignment.Center };
        toolbar.TryAddChild(_cost);
        return toolbar;
    }

    /// <summary>Shows the generated effect instead of the graph, read only.</summary>
    private void ToggleCode()
    {
        if (_codeView == null)
        {
            // Plain text: the code holds brackets, which the formatting of a text block would read.
            _code = new MGTextBlock(_window, AppliedBuild?.Effect ?? "Apply a valid graph to see its effect.", AllowsInlineFormatting: false)
            {
                WrapText = true,
                Margin = new MonoGame.Extended.Thickness(6),
            };
            var scroll = new MGScrollViewer(_window);
            scroll.SetContent(_code);
            _codeView = scroll;
        }

        bool showsCode = ReferenceEquals(_center.Content, _codeView);
        _center.SetContent(showsCode ? View : _codeView);
    }
}
