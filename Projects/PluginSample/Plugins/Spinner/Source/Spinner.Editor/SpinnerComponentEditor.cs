using CasaEngine.Editor.Extensibility;
using MGUI.Core.UI.Inspector;

namespace Spinner.Editor;

/// <summary>Shows the speed in two units. Both write the same property, and each change can be undone.</summary>
public sealed class SpinnerComponentEditor : IComponentEditor
{
    public void Build(InspectorBuilder builder, IComponentEditorContext context)
    {
        var spinner = (SpinnerComponent)context.Component;
        var category = builder.Category("Spinner");
        category.Property("Degrees per second", context.CreateProperty(
            "Degrees per second", () => spinner.DegreesPerSecond, value => spinner.DegreesPerSecond = value));
        category.Property("Turns per minute", context.CreateProperty(
            "Turns per minute", () => spinner.DegreesPerSecond / 6f, value => spinner.DegreesPerSecond = value * 6f));
    }
}
