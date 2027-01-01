using System;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Remote;

namespace CasaEngine.Editor.Remote;

/// <summary>The checks the editing commands share.</summary>
internal static class EditorRemoteGuards
{
    public static void RequireEditable(IEditorRemoteHost host)
    {
        if (host.IsPlaySessionActive)
        {
            throw new RemoteRefusedException(RemoteErrorReasons.PlayModeActive, "The editor is in play mode: call play.stop first.");
        }
    }

    public static void RequireSavedParent(SceneComponent parent)
    {
        if (EditorSavedComponents.IsRefusedParent(parent, out SceneComponent savedParent, out string reason))
        {
            throw new RemoteArgumentException(savedParent == null ? reason : $"{reason} Give parent_component_id {savedParent.Id} instead.");
        }
    }

    public static EntityComponent RequireComponent(Entity entity, Guid id)
        => RemoteWorldModel.FindComponent(entity, id)
            ?? throw new RemoteRefusedException(RemoteErrorReasons.NotFound, $"No component {id} on entity {entity.Id}.");

    /// <summary>The new component of a "component.add" call, and where it goes on <paramref name="entity"/>.</summary>
    public static EntityComponent CreateComponentToAdd(RemoteCall call, Entity entity, out SceneComponent parent, out ComponentPlacement placement)
    {
        string typeName = call.GetString("type", 128);
        if (!EditorWorldOperations.TryCreateComponent(typeName, out EntityComponent component))
        {
            throw new RemoteArgumentException($"'{typeName}' is not a component type of component.types.");
        }

        parent = null;
        if (call.GetOptionalGuid("parent_component_id") is { } parentId)
        {
            parent = RequireComponent(entity, parentId) as SceneComponent
                ?? throw new RemoteArgumentException("The parent component is not a SceneComponent.");
            placement = component is SceneComponent
                ? ComponentPlacement.Child
                : throw new RemoteArgumentException($"'{typeName}' is not a SceneComponent and cannot have a parent component.");
            RequireSavedParent(parent);
        }
        else if (component is SceneComponent)
        {
            placement = entity.RootComponent == null
                ? ComponentPlacement.Root
                : throw new RemoteArgumentException("The entity already has a root SceneComponent: give parent_component_id.");
        }
        else
        {
            placement = ComponentPlacement.List;
        }

        return component;
    }
}
