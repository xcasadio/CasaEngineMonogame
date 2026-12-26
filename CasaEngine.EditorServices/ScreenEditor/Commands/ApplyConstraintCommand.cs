using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.EditorServices.ScreenEditor.Layout;

namespace CasaEngine.EditorServices.ScreenEditor.Commands;

/// <summary>
/// Reversible command that applies a <see cref="DesignConstraint"/> to a node by
/// writing the appropriate HorizontalAlignment / VerticalAlignment properties and
/// removing or keeping explicit Width / Height values.
/// </summary>
public sealed class ApplyConstraintCommand : IUIScreenCommand
{
    private readonly UIScreenNode _node;
    private readonly DesignConstraint _constraint;

    // Snapshots of previous values for undo, null for a property the node did not have
    private readonly (string? Value, UIScreenBindingValue? Binding, string ValueType)? _prevHAlignment;
    private readonly (string? Value, UIScreenBindingValue? Binding, string ValueType)? _prevVAlignment;
    private readonly (string? Value, UIScreenBindingValue? Binding, string ValueType)? _prevWidth;
    private readonly (string? Value, UIScreenBindingValue? Binding, string ValueType)? _prevHeight;

    public string Description => "Apply responsive constraint";

    public ApplyConstraintCommand(UIScreenNode node, DesignConstraint constraint)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(constraint);

        _node = node;
        _constraint = constraint;

        _prevHAlignment = Snapshot(node, "HorizontalAlignment");
        _prevVAlignment = Snapshot(node, "VerticalAlignment");
        _prevWidth      = Snapshot(node, "Width");
        _prevHeight     = Snapshot(node, "Height");
    }

    public void Execute()
    {
        var ha = _constraint.ToHorizontalAlignment();
        var va = _constraint.ToVerticalAlignment();

        if (ha != null)
        {
            _node.SetProperty("HorizontalAlignment", ha);
        }

        if (va != null)
        {
            _node.SetProperty("VerticalAlignment", va);
        }

        // For Stretch/Auto axes, remove explicit size so layout drives it
        if (_constraint.Width != ConstraintAxis.Fixed)
        {
            _node.RemoveProperty("Width");
        }

        if (_constraint.Height != ConstraintAxis.Fixed)
        {
            _node.RemoveProperty("Height");
        }
    }

    public void Undo()
    {
        RestoreProperty("HorizontalAlignment", _prevHAlignment);
        RestoreProperty("VerticalAlignment",   _prevVAlignment);
        RestoreProperty("Width",               _prevWidth);
        RestoreProperty("Height",              _prevHeight);
    }

    private static (string? Value, UIScreenBindingValue? Binding, string ValueType)? Snapshot(UIScreenNode node, string name)
        => node.Properties.TryGetValue(name, out var property) ? (property.SerializedValue, property.Binding, property.ValueType) : null;

    private void RestoreProperty(string name, (string? Value, UIScreenBindingValue? Binding, string ValueType)? previous)
    {
        // A property with no value and no binding is not written: removing it is the same document.
        if (previous is { } state && (state.Value != null || state.Binding != null))
        {
            _node.SetProperty(name, null).Restore(state.Value, state.Binding, state.ValueType);
        }
        else
        {
            _node.RemoveProperty(name);
        }
    }
}
