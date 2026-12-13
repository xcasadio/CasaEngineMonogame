using CasaEngine.Editor.Controls;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>Checks shared by the adoption tests of the Inspector views (ADR-0314): the content holds one <see cref="MGInspector"/>,
/// and no editing control of a property row sits outside it.</summary>
internal static class InspectorAdoptionAssert
{
    /// <summary>The only <see cref="MGInspector"/> of <paramref name="content"/>; fails when there is none or several.</summary>
    public static MGInspector SingleInspector(MGElement content)
    {
        var found = new List<MGInspector>();
        Collect(content, found, outsideInspector: null);
        Assert.Single(found);
        return found[0];
    }

    /// <summary>Fails when a text box, a check box, a slider, a combo box or an asset selector is in <paramref name="content"/> outside
    /// the inspector: a hand-made property row. <paramref name="allowedTextBoxes"/> text boxes are tolerated, for the ones of the
    /// toolbar of a panel (the name of the entity), which are not property rows.</summary>
    public static void NoHandMadeRowsOutsideTheInspector(MGElement content, int allowedTextBoxes = 0)
    {
        var outside = new List<MGElement>();
        Collect(content, null, outside);
        int textBoxes = outside.Count(element => element is MGTextBox);
        Assert.True(
            outside.Count - Math.Min(textBoxes, allowedTextBoxes) == 0,
            "Hand-made rows outside the inspector: " + string.Join(", ", outside.Select(element => element.GetType().Name)));
    }

    /// <summary>The property of the node <paramref name="id"/> ("category/group/name"), as <typeparamref name="T"/>.</summary>
    public static IInspectorProperty<T> Property<T>(MGInspector inspector, string id)
    {
        Assert.True(inspector.Tree.TryFind(id, out InspectorNode node), $"No node '{id}'.");
        Assert.Equal(InspectorNodeKind.Property, node.Kind);
        return Assert.IsAssignableFrom<IInspectorProperty<T>>(node.Property);
    }

    /// <summary>The text box inside an editor (a number, a string, a vector axis...): its element, or the first one below it.</summary>
    public static MGTextBox TextBoxOf(IInspectorValueEditor editor)
        => editor.Element as MGTextBox ?? editor.Element.TraverseVisualTree().OfType<MGTextBox>().First();

    /// <summary>Gives the keyboard to the text box of <paramref name="editor"/> and types <paramref name="text"/> without validating it.</summary>
    public static void TypeWithoutEnter(IInspectorValueEditor editor, string text)
    {
        var box = TextBoxOf(editor);
        box.Focus();
        box.SetText(text);
        Assert.True(editor.IsEditing);
    }

    /// <summary>True when the tree of <paramref name="inspector"/> has the node <paramref name="id"/>.</summary>
    public static bool HasNode(MGInspector inspector, string id) => inspector.Tree.TryFind(id, out _);

    /// <summary>A new value editor of the property of the node <paramref name="id"/>, bound to it and showing its value: what a row of the
    /// inspector would hold, without needing the row to be in the viewport. Bind it again (call this again) to see a value changed later.</summary>
    public static TEditor BindEditor<TEditor>(MGInspector inspector, string id)
        where TEditor : class, IInspectorValueEditor
    {
        Assert.True(inspector.Tree.TryFind(id, out InspectorNode node), $"No node '{id}'.");
        IInspectorValueEditor editor = inspector.CreateValueEditor(node.Property);
        editor.Bind(node.Property);
        editor.Refresh(true);
        return Assert.IsType<TEditor>(editor);
    }

    public static IReadOnlyList<string> CategoryIds(MGInspector inspector)
        => inspector.Tree.Roots.Where(node => node.Kind == InspectorNodeKind.Category).Select(node => node.Id).ToList();

    private static void Collect(MGElement element, List<MGInspector> inspectors, List<MGElement> outsideInspector)
    {
        if (element is MGInspector inspector)
        {
            inspectors?.Add(inspector);
            return;
        }

        if (outsideInspector != null
            && (element is MGTextBox or MGCheckBox or MGSlider or AssetSelector || element.GetType().Name.StartsWith("MGComboBox", StringComparison.Ordinal)))
        {
            outsideInspector.Add(element);
        }

        foreach (MGElement child in element.GetVisualTreeChildren(true, true))
        {
            Collect(child, inspectors, outsideInspector);
        }
    }
}
