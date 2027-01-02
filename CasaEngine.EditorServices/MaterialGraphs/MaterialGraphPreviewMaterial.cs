using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials;
using CasaEngine.Framework.Materials.Compilation;
using CasaEngine.Framework.Materials.Definitions;
using CasaEngine.Framework.Materials.Runtime;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.EditorServices.MaterialGraphs;

/// <summary>
/// The runtime material of a preview: the one of a material that keeps every default of the type, with an effect that is
/// stored under an id of its own and that no file holds.
/// </summary>
public static class MaterialGraphPreviewMaterial
{
    public static ParameterMaterial Create(ProjectMaterialDefinition type, Guid effectId)
        => MaterialCompiler.CreatePreviewMaterial(type, effectId);

    /// <summary>
    /// Writes the defaults of the settings of the graph, found by their keys in the type the material was made from. They show
    /// at the next frame, without a compilation.
    /// </summary>
    public static void SetValues(ParameterMaterial material, ProjectMaterialDefinition type, MaterialGraph graph)
    {
        ArgumentNullException.ThrowIfNull(material);
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(graph);

        foreach (var node in graph.Nodes)
        {
            if (node.Default == null || node.Key == null || !MaterialGraphNodeTypes.IsParameter(node.Type))
            {
                continue;
            }

            for (int i = 0; i < type.Parameters.Count; i++)
            {
                var parameter = type.Parameters[i];
                if (parameter.Key == node.Key && parameter.Type == node.Default.Type && parameter.Type != MaterialPropertyType.Texture)
                {
                    material.SetValue(i, node.Default);
                }
            }
        }
    }

    /// <summary>False once the manager has freed the effect, which nothing holds until it is first drawn.</summary>
    public static bool HasEffect(AssetContentManager assets, Guid effectId) => assets.IsCached<Effect>(effectId);
}
