using System.Globalization;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>
/// The content that shows a registry, the same in the in-game menu and in the editor: a search field over the tools by id and
/// title, one inspector row per tool under its category, and a line for a refused action. It reads and writes through the
/// registry only; call <see cref="Update"/> each frame while it is shown.
/// </summary>
internal sealed class DebugToolsPanel
{
    private readonly MGWindow _window;
    private readonly DebugToolRegistry _registry;
    private readonly MGTextBlock _status;

    // What the last write or run of a tool answered, until one is accepted.
    private readonly Dictionary<string, string> _refusals = new(StringComparer.Ordinal);
    private readonly List<(DebugTool Tool, MGButton Button)> _actions = [];
    private string _searchText = string.Empty;
    private int _version = -1;
    private bool _isFilterChanged;

    public DebugToolsPanel(MGWindow window, DebugToolRegistry registry)
    {
        _window = window;
        _registry = registry;

        var search = new MGTextBox(window, 256)
        {
            AcceptsReturn = false,
            AcceptsTab = false,
            MinLines = 1,
            MaxLines = 1,
            WrapText = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            PlaceholderText = "Search",
        };
        search.TextChanged += (_, e) => SearchText = e.NewValue;

        _status = new MGTextBlock(window, string.Empty) { WrapText = true };
        Inspector = new MGInspector(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        var root = new MGDockPanel(window);
        root.TryAddChild(search, Dock.Top);
        root.TryAddChild(_status, Dock.Bottom);
        root.TryAddChild(Inspector, Dock.Top);
        Root = root;
    }

    public MGElement Root { get; }

    public MGInspector Inspector { get; }

    /// <summary>Keeps the tools whose id or title contains this text, case ignored.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            value ??= string.Empty;
            if (!string.Equals(_searchText, value, StringComparison.Ordinal))
            {
                _searchText = value;
                _isFilterChanged = true;
            }
        }
    }

    public void Update()
    {
        if (_version != _registry.Version || _isFilterChanged)
        {
            Rebuild();
        }

        for (int i = 0; i < _actions.Count; i++)
        {
            _actions[i].Button.IsEnabled = IsAvailable(_actions[i].Tool);
        }

        Inspector.RefreshValues();
    }

    private void Rebuild()
    {
        _version = _registry.Version;
        _isFilterChanged = false;
        _actions.Clear();

        var builder = new InspectorBuilder();
        var tools = _registry.Tools;
        for (int i = 0; i < tools.Count; i++)
        {
            var tool = tools[i];
            if (tool.Id.Contains(_searchText, StringComparison.OrdinalIgnoreCase)
                || tool.Title.Contains(_searchText, StringComparison.OrdinalIgnoreCase))
            {
                Add(builder.Category(tool.Category.Replace('/', ' ')), tool);
            }
        }

        Inspector.Tree = builder.Build();
    }

    private void Add(InspectorNodeBuilder category, DebugTool tool)
    {
        switch (tool)
        {
            case DebugToggle:
                Property(category, tool, new InspectorProperty<bool>(
                    () => Read(tool) is { Kind: DebugToolKind.Toggle } value && value.AsBool(),
                    value => Set(tool, DebugToolValue.Toggle(value))));
                break;
            case DebugNumber number:
                // No range for the editor: a value out of bounds goes to the registry, which says why it is refused.
                Property(category, tool, new InspectorProperty<float>(
                        () => Read(tool) is { Kind: DebugToolKind.Number } value ? value.AsNumber() : 0f,
                        value => Set(tool, DebugToolValue.Number(value))),
                    string.Create(CultureInfo.InvariantCulture,
                        $"{tool.Help} From {number.Minimum} to {number.Maximum} {number.Unit}"));
                break;
            case DebugChoice choice:
                string editorKey = "debug.choice:" + tool.Id;
                Inspector.EditorRegistry.Register<int>(editorKey, window => new DebugChoiceEditor(window, choice.Options));
                Property(category, tool, new InspectorProperty<int>(
                    () => Read(tool) is { Kind: DebugToolKind.Choice } value ? value.AsChoice() : -1,
                    value => Set(tool, DebugToolValue.Choice(value))).WithEditorKey(editorKey));
                break;
            case DebugVector:
                Property(category, tool, new InspectorProperty<Vector3>(
                    () => Read(tool) is { Kind: DebugToolKind.Vector } value ? value.AsVector() : default,
                    value => Set(tool, DebugToolValue.Vector(value))));
                break;
            case DebugReadout:
                Property(category, tool, new InspectorProperty<string>(() => Read(tool).AsText()));
                break;
            case DebugAction:
                var button = new MGButton(_window, _ => Run(tool))
                {
                    HorizontalAlignment = HorizontalAlignment.Left,
                };
                button.SetContent(new MGTextBlock(_window, "Run"));
                _actions.Add((tool, button));
                category.CustomRow(tool.Id, button, tool.Title, spansRow: false, toolTip: tool.Help);
                break;
        }
    }

    private void Property<T>(InspectorNodeBuilder category, DebugTool tool, InspectorProperty<T> property, string toolTip = null)
        => category.Property(tool.Id,
            property.WithIsEnabled(() => IsAvailable(tool)).WithErrorMessage(() => Message(tool)),
            tool.Title, toolTip ?? tool.Help);

    private DebugToolValue Read(DebugTool tool) => _registry.Read(tool);

    private bool IsAvailable(DebugTool tool) => _registry.UnavailableReason(tool) == null;

    private string Message(DebugTool tool)
        => _registry.UnavailableReason(tool) ?? (_refusals.TryGetValue(tool.Id, out var refusal) ? refusal : null);

    private bool Set(DebugTool tool, in DebugToolValue value) => Accept(tool, _registry.TrySet(tool, value));

    private void Run(DebugTool tool)
    {
        var result = _registry.TryRun(tool);
        Accept(tool, result);
        _status.Text = result.Succeeded ? string.Empty : result.Error;
    }

    private bool Accept(DebugTool tool, DebugToolResult result)
    {
        if (result.Succeeded)
        {
            _refusals.Remove(tool.Id);
        }
        else
        {
            _refusals[tool.Id] = result.Error;
        }

        return result.Succeeded;
    }
}
