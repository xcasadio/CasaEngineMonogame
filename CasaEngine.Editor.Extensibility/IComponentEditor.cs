using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Extensibility;

/// <summary>Describes the details of one component. When it throws, the editor logs the error and shows the generic details.</summary>
public interface IComponentEditor
{
    /// <summary>Adds the sections of the component to <paramref name="builder"/>, one category each.</summary>
    void Build(InspectorBuilder builder, IComponentEditorContext context);
}
