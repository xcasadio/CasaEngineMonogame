using System.Collections.Generic;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// What is kept of a selected generated sub mesh, taken while it is attached, to find it again after its model was read again:
/// the model rebuilds its sub meshes, and the old instances belong to nothing (ADR-0515).
/// </summary>
internal readonly struct ComponentSelectionMemo
{
    private readonly EntityComponent _component;
    private readonly StaticModelComponent _model;
    private readonly int _occurrence;

    private ComponentSelectionMemo(EntityComponent component, StaticModelComponent model, int occurrence)
    {
        _component = component;
        _model = model;
        _occurrence = occurrence;
    }

    public static ComponentSelectionMemo Capture(EntityComponent component)
    {
        if (component is not StaticModelSubMeshComponent { IsGeneratedFromModel: true } subMesh)
        {
            return default;
        }

        var model = FindModel(subMesh);
        if (model == null)
        {
            return default;
        }

        var sameName = new List<StaticModelSubMeshComponent>();
        CollectSubMeshes(model, subMesh.Name, sameName);
        return new ComponentSelectionMemo(subMesh, model, sameName.IndexOf(subMesh));
    }

    /// <summary>
    /// The component to select in place of <paramref name="selected"/>: itself while it is still a part of its model, else the sub mesh
    /// of the same name, else the model.
    /// </summary>
    public EntityComponent Resolve(EntityComponent selected)
    {
        if (_model == null || !ReferenceEquals(selected, _component) || FindModel((SceneComponent)selected) == _model)
        {
            return selected;
        }

        var sameName = new List<StaticModelSubMeshComponent>();
        CollectSubMeshes(_model, selected.Name, sameName);
        return sameName.Count > 0 ? sameName[System.Math.Clamp(_occurrence, 0, sameName.Count - 1)] : _model;
    }

    private static StaticModelComponent FindModel(SceneComponent component)
    {
        for (var current = component.Parent; current != null; current = current.Parent)
        {
            if (current is StaticModelComponent model)
            {
                return model;
            }
        }

        return null;
    }

    private static void CollectSubMeshes(SceneComponent parent, string name, List<StaticModelSubMeshComponent> found)
    {
        foreach (var child in parent.Children)
        {
            if (child is StaticModelSubMeshComponent { IsGeneratedFromModel: true } subMesh)
            {
                if (subMesh.Name == name)
                {
                    found.Add(subMesh);
                }

                CollectSubMeshes(subMesh, name, found);
            }
        }
    }
}
