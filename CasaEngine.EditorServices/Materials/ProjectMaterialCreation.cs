using CasaEngine.Framework.Materials.Definitions;
using CasaEngine.Framework.Materials.Runtime;

namespace CasaEngine.EditorServices.Materials;

/// <summary>A new material, as the editor and the remote commands create it.</summary>
public static class ProjectMaterialCreation
{
    public static MaterialAsset Create(string definitionId, string name, string relativeFile)
    {
        var material = new MaterialAsset(definitionId)
        {
            Name = name,
            FileName = relativeFile,
        };
        material.AssetId = material.Id;

        // A surface that lets the scene through would cast the solid shadow of its model.
        var surface = material.GetRequiredDefinition().Project?.Surface;
        if (surface is MaterialSurfaceMode.Transparent or MaterialSurfaceMode.Additive)
        {
            material.CastShadows = false;
        }

        return material;
    }
}
