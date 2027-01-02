using System;
using System.Collections.Generic;
using System.Text;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Materials;
using CasaEngine.Framework.Materials.Definitions;
using CasaEngine.Framework.Materials.Runtime;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Graph;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The Inspector of a graph document: the values of the selected node, or those of the surface while nothing is selected.
/// Each change goes through the command stack of the graph, so it is one entry of the history.
/// </summary>
internal sealed class MaterialGraphInspector
{
    private readonly MaterialGraphPanel _panel;
    private readonly MGWindow _window;
    private MGDockPanel _root;
    private MGTextBlock _header;
    private MGInspector _inspector;
    private GraphNodeModel _node;
    private string _shape;
    private bool _isStale = true;

    public MaterialGraphInspector(MaterialGraphPanel panel, MGWindow window)
    {
        _panel = panel;
        _window = window;
    }

    /// <summary>The inspector control, once <see cref="CreateContent"/> built it.</summary>
    internal MGInspector Control => _inspector;

    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        _header = new MGTextBlock(_window, string.Empty) { Margin = new Thickness(8, 6, 8, 4), WrapText = true };
        _inspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            EditorRegistry = Inspector.EditorInspectorOptions.CreateEditorRegistry(),
            Margin = new Thickness(6, 0, 6, 6),
            // The names are short: the default column cuts the longest choice of a list.
            LabelColumnWidth = 130,
        };
        _root = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _root.TryAddChild(_header, Dock.Top);
        _root.TryAddChild(_inspector, Dock.Top);

        _isStale = true;
        Update();
        return _root;
    }

    /// <summary>The graph changed: the rows are read again at the next <see cref="Update"/>.</summary>
    public void Invalidate() => _isStale = true;

    public void CommitPendingEdit() => _inspector?.CommitPendingEdit();

    /// <summary>Follows the selection and the graph. Allocates only when one of them changed.</summary>
    public void Update()
    {
        if (_inspector == null)
        {
            return;
        }

        var node = ShownNode(out int selected);
        if (!_isStale && ReferenceEquals(node, _node))
        {
            return;
        }

        _isStale = false;
        string shape = Shape(node);
        if (ReferenceEquals(node, _node) && shape == _shape)
        {
            _inspector.RefreshValues();
            return;
        }

        _inspector.CommitPendingEdit();
        _node = node;
        _shape = shape;
        _header.Text = node == null
            ? $"{selected} nodes selected"
            : EditorMarkup.Bold(Describe(node)?.Label ?? node.NodeType);
        _inspector.Tree = node == null ? InspectorTree.Empty : Build(node);
    }

    // The selected node; the surface while nothing is selected; none for several nodes.
    private GraphNodeModel ShownNode(out int selected)
    {
        var view = _panel.View;
        selected = view.SelectedNodeIds.Count;
        if (selected == 1)
        {
            foreach (var id in view.SelectedNodeIds)
            {
                return view.Document.TryGetNode(id);
            }
        }

        if (selected > 1)
        {
            return null;
        }

        foreach (var node in view.Document.Nodes)
        {
            if (node.NodeType == MaterialGraphNodeTypes.Surface)
            {
                return node;
            }
        }

        return null;
    }

    private static MaterialGraphNodeDescription Describe(GraphNodeModel node)
        => MaterialGraphNodeDescription.TryGet(node.NodeType, out var description) ? description : null;

    // What decides which rows there are: the node, and for each input whether a wire feeds it.
    private string Shape(GraphNodeModel node)
    {
        if (node == null)
        {
            return string.Empty;
        }

        var shape = new StringBuilder(node.Id.ToString());
        foreach (var port in node.Ports)
        {
            if (port.Direction == GraphPortDirection.Input)
            {
                shape.Append(IsConnected(port) ? '1' : '0');
            }
        }

        return shape.ToString();
    }

    private bool IsConnected(GraphPortModel port)
    {
        foreach (var edge in _panel.View.Document.Edges)
        {
            if (edge.TargetPortId == port.Id)
            {
                return true;
            }
        }

        return false;
    }

    private InspectorTree Build(GraphNodeModel node)
    {
        var builder = new InspectorBuilder();
        switch (node.NodeType)
        {
            case MaterialGraphNodeTypes.Surface:
                var surface = builder.Category("surface", "Surface");
                surface.Property("surface", Enumeration(node, MaterialGraphDocumentMapper.SurfaceProperty, MaterialSurfaceMode.Opaque), "Surface");
                surface.Property("two_sided", Property(
                    () => Read(node, MaterialGraphDocumentMapper.TwoSidedProperty) == "true",
                    value => Set(node, MaterialGraphDocumentMapper.TwoSidedProperty, value ? "true" : "false")), "Two sided");
                break;
            case MaterialGraphNodeTypes.Number:
                var number = Setting(builder, node);
                number.Property("default", Property(
                    () => MaterialGraphDocumentMapper.Decode(Read(node, MaterialGraphDocumentMapper.DefaultProperty)) is { } value
                          && value.TryGetFloat(out float read) ? read : 0f,
                    value => float.IsFinite(value)
                             && Set(node, MaterialGraphDocumentMapper.DefaultProperty, MaterialGraphDocumentMapper.Encode(MaterialValue.FromFloat(value)))), "Default");
                number.Property("min", Bound(node, MaterialGraphDocumentMapper.MinProperty), "Minimum");
                number.Property("max", Bound(node, MaterialGraphDocumentMapper.MaxProperty), "Maximum");
                break;
            case MaterialGraphNodeTypes.Color:
                Setting(builder, node).Property("default", Property(
                    () => MaterialGraphDocumentMapper.Decode(Read(node, MaterialGraphDocumentMapper.DefaultProperty)) is { } value
                          && value.TryGetColor(out var read) ? read : Color.White,
                    value => Set(node, MaterialGraphDocumentMapper.DefaultProperty, MaterialGraphDocumentMapper.Encode(MaterialValue.FromColor(value)))), "Default");
                break;
            case MaterialGraphNodeTypes.Texture:
                var texture = Setting(builder, node);
                texture.Property("empty_texture", Enumeration(node, MaterialGraphDocumentMapper.EmptyTextureProperty, ProjectMaterialEmptyTexture.White), "Without a texture");
                texture.Property("filter", Enumeration(node, MaterialGraphDocumentMapper.FilterProperty, MaterialGraphTextureFilter.Linear), "Filter");
                texture.Property("wrap", Enumeration(node, MaterialGraphDocumentMapper.WrapProperty, MaterialGraphTextureWrap.Wrap), "Wrap");
                break;
        }

        BuildInputs(builder, node);
        return builder.Build();
    }

    // The values of the inputs that no wire feeds.
    private void BuildInputs(InspectorBuilder builder, GraphNodeModel node)
    {
        var description = Describe(node);
        if (description == null)
        {
            return;
        }

        InspectorNodeBuilder? inputs = null;
        foreach (var input in description.Inputs)
        {
            if (input.DefaultsToUv || input.Default == null)
            {
                continue;
            }

            var port = FindInput(node, input.Label);
            if (port == null || IsConnected(port))
            {
                continue;
            }

            inputs ??= builder.Category("inputs", "Inputs");
            string key = MaterialGraphDocumentMapper.InputPropertyPrefix + input.Name;
            MaterialValue Shown() => MaterialGraphDocumentMapper.Decode(Read(node, key)) ?? input.Default;
            switch (Shown().Type)
            {
                case MaterialPropertyType.Float:
                    inputs.Value.Property(input.Name, Property(
                            () => Shown().TryGetFloat(out float read) ? read : 0f,
                            value => float.IsFinite(value) && SetInput(node, key, input, MaterialValue.FromFloat(value)))
                        .WithDefaultValue(input.Default.TryGetFloat(out float number) ? number : 0f), input.Label);
                    break;
                case MaterialPropertyType.Vector2:
                    inputs.Value.Property(input.Name, Property(
                        () => Shown().TryGetVector2(out var read) ? read : Vector2.Zero,
                        value => float.IsFinite(value.X) && float.IsFinite(value.Y)
                                 && SetInput(node, key, input, MaterialValue.FromVector2(value))), input.Label);
                    break;
                case MaterialPropertyType.Color:
                    inputs.Value.Property(input.Name, Property(
                        () => Shown().TryGetColor(out var read) ? read : Color.White,
                        value => SetInput(node, key, input, MaterialValue.FromColor(value))), input.Label);
                    break;
            }
        }
    }

    private static GraphPortModel FindInput(GraphNodeModel node, string label)
    {
        foreach (var port in node.Ports)
        {
            if (port.Direction == GraphPortDirection.Input && port.Name == label)
            {
                return port;
            }
        }

        return null;
    }

    // The name materials show, and the key they store their values under, which never changes.
    private InspectorNodeBuilder Setting(InspectorBuilder builder, GraphNodeModel node)
    {
        var setting = builder.Category("setting", "Setting");
        setting.Property("name", Property(
            () => Read(node, MaterialGraphDocumentMapper.NameProperty) ?? string.Empty,
            value => Rename(node, value)), "Name");
        setting.Property("key", new InspectorProperty<string>(() => Read(node, MaterialGraphDocumentMapper.KeyProperty) ?? string.Empty), "Key");
        return setting;
    }

    // A read-only graph gives rows that cannot be edited.
    private InspectorProperty<T> Property<T>(Func<T> getter, Func<T, bool> setter)
        => new(getter, _panel.ReadOnlyReason == null ? setter : null);

    private InspectorProperty<TEnum> Enumeration<TEnum>(GraphNodeModel node, string key, TEnum fallback) where TEnum : struct, Enum
        => Property(
            () => Enum.TryParse<TEnum>(Read(node, key), out var value) ? value : fallback,
            value => EqualityComparer<TEnum>.Default.Equals(
                         value, Enum.TryParse<TEnum>(Read(node, key), out var current) ? current : fallback)
                     || Set(node, key, value.ToString()));

    private InspectorProperty<float?> Bound(GraphNodeModel node, string key)
        => Property<float?>(
            () => float.TryParse(Read(node, key), System.Globalization.CultureInfo.InvariantCulture, out float read) ? read : null,
            value => (value == null || float.IsFinite(value.Value))
                     && Set(node, key, value?.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));

    private static string Read(GraphNodeModel node, string key) => node.Properties.GetValueOrDefault(key);

    // Typing the value a port already has writes nothing.
    private bool SetInput(GraphNodeModel node, string key, MaterialGraphPort input, MaterialValue value)
        => value.Equals(MaterialGraphDocumentMapper.Decode(Read(node, key)) ?? input.Default)
           || Set(node, key, MaterialGraphDocumentMapper.Encode(value));

    private bool Rename(GraphNodeModel node, string name)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return false;
        }

        return name == Read(node, MaterialGraphDocumentMapper.NameProperty)
               || _panel.Commands.Execute(_panel.View.Document, new RenameCommand(node.Id, name));
    }

    private bool Set(GraphNodeModel node, string key, string value)
        => value == Read(node, key)
           || _panel.Commands.Execute(_panel.View.Document, new SetNodePropertyCommand(node.Id, key, value));

    /// <summary>The name of a setting is also the title of its node.</summary>
    internal sealed class RenameCommand : IGraphCommand
    {
        private readonly Guid _nodeId;
        private readonly string _name;
        private readonly SetNodePropertyCommand _property;
        private string _previousTitle;

        public RenameCommand(Guid nodeId, string name)
        {
            _nodeId = nodeId;
            _name = name;
            _property = new SetNodePropertyCommand(nodeId, MaterialGraphDocumentMapper.NameProperty, name);
        }

        public string Name => "Rename Setting";

        public bool Execute(GraphDocument document)
        {
            var node = document.TryGetNode(_nodeId);
            if (node == null)
            {
                return false;
            }

            _previousTitle = node.Title;
            node.Title = _name;
            if (_property.Execute(document))
            {
                return true;
            }

            node.Title = _previousTitle;
            return false;
        }

        public bool Undo(GraphDocument document)
        {
            var node = document.TryGetNode(_nodeId);
            if (node == null)
            {
                return false;
            }

            node.Title = _previousTitle;
            return _property.Undo(document);
        }
    }
}
