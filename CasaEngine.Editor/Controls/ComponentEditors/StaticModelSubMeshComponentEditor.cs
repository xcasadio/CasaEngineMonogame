using System;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>
/// The Inspector of a static model sub-mesh component: the mesh it renders, and the material of each of its parts. A generated
/// sub-mesh keeps nothing, so the rows read and write the material overrides of the model that generated it (ADR-0538).
/// </summary>
public sealed class StaticModelSubMeshComponentEditor : ComponentEditorBase
{
    private StaticModelSubMeshComponent StaticModelSubMeshComponent => (StaticModelSubMeshComponent)Component;

    public StaticModelSubMeshComponentEditor(MGWindow window, StaticModelSubMeshComponent component, Action refreshRequested = null)
        : base(window, component, refreshRequested)
    {
    }

    protected override void BuildInspector(InspectorBuilder builder)
    {
        var category = builder.Category("Mesh");
        var modelMesh = StaticModelSubMeshComponent.ModelMesh;
        if (modelMesh == null)
        {
            category.CustomRow("Message", CreateMessage("Mesh and material metadata become available once the static model is loaded in the world."), spansRow: true);
            return;
        }

        // Read when the tree is built: nothing is formatted again at each refresh.
        string name = string.IsNullOrWhiteSpace(modelMesh.Name) ? "<unnamed>" : modelMesh.Name;
        category.Property("Mesh", new InspectorProperty<string>(() => name), "Mesh");

        AddMaterialsCategory(builder, modelMesh);
    }

    private void AddMaterialsCategory(InspectorBuilder builder, StaticModelMesh modelMesh)
    {
        var category = builder.Category("Materials");
        var model = FindOwningModel();
        var hasRow = false;
        if (model?.StaticModel != null)
        {
            var slots = model.GetMaterialSlots();
            for (int i = 0; i < slots.Count; i++)
            {
                if (ReferenceEquals(slots[i].Mesh, modelMesh))
                {
                    AddMaterialSlotGroup(category, $"Slot{i}", model, slots[i], RefreshRequested);
                    hasRow = true;
                }
            }
        }

        if (!hasRow)
        {
            category.CustomRow("Message", CreateMessage("This mesh is not a part of a Static Model: its material cannot be chosen here."), spansRow: true);
        }
    }

    // The model that generated this sub-mesh, which keeps the chosen materials; null for a sub-mesh made otherwise.
    private StaticModelComponent FindOwningModel()
    {
        if (!StaticModelSubMeshComponent.IsGeneratedFromModel)
        {
            return null;
        }

        for (var current = StaticModelSubMeshComponent.Parent; current != null; current = current.Parent)
        {
            if (current is StaticModelComponent model)
            {
                return model;
            }
        }

        return null;
    }
}
