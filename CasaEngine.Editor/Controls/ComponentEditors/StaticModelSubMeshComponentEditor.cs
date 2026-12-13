using System;
using System.Collections.Generic;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>The Inspector of a static model sub-mesh component: the mesh it renders, as read-only properties.</summary>
public sealed class StaticModelSubMeshComponentEditor : TransformComponentEditor
{
    private static readonly HashSet<string> StaticModelSubMeshExcludedPropertyNames = new(TransformExcludedPropertyNames, StringComparer.OrdinalIgnoreCase)
    {
        nameof(StaticModelSubMeshComponent.ModelMesh),
        nameof(StaticModelSubMeshComponent.PropertyOverrides),
    };

    private StaticModelSubMeshComponent StaticModelSubMeshComponent => (StaticModelSubMeshComponent)Component;

    public StaticModelSubMeshComponentEditor(MGWindow window, StaticModelSubMeshComponent component)
        : base(window, component)
    {
    }

    protected override void AddAdditionalSections(InspectorBuilder builder)
    {
        AddMeshCategory(builder);
        AddGenericSection(builder, StaticModelSubMeshComponent, "Properties", StaticModelSubMeshExcludedPropertyNames);
    }

    private void AddMeshCategory(InspectorBuilder builder)
    {
        var category = builder.Category("Mesh");
        var modelMesh = StaticModelSubMeshComponent.ModelMesh;
        if (modelMesh == null)
        {
            category.CustomRow("Message", CreateMessage("Mesh and material metadata become available once the static model is loaded in the world."), spansRow: true);
            return;
        }

        // Read when the tree is built, as the former rows were: nothing is formatted again at each refresh.
        string name = string.IsNullOrWhiteSpace(modelMesh.Name) ? "<unnamed>" : modelMesh.Name;
        string material = FormatAssetReference(modelMesh.MaterialAssetId);
        string texture = FormatAssetReference(modelMesh.TextureAssetId);
        int materialIndex = modelMesh.MaterialIndex;
        int subMaterialCount = modelMesh.SubMeshes.Count;

        category.Property("Mesh", new InspectorProperty<string>(() => name), "Mesh");
        category.Property("Material", new InspectorProperty<string>(() => material), "Material");
        category.Property("Texture", new InspectorProperty<string>(() => texture), "Texture");
        category.Property("MaterialIndex", new InspectorProperty<int>(() => materialIndex), "Material Index");

        if (subMaterialCount > 0)
        {
            category.Property("SubMaterialCount", new InspectorProperty<int>(() => subMaterialCount), "Sub Material Count");
        }
    }
}
