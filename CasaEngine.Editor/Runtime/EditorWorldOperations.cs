using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;

using CasaEngine.Framework.Particles.Authoring;

namespace CasaEngine.Editor.Runtime;

/// <summary>Where a component sits in its entity.</summary>
internal enum ComponentPlacement
{
    /// <summary>In the entity's component list.</summary>
    List,

    /// <summary>The entity's root <see cref="SceneComponent"/>.</summary>
    Root,

    /// <summary>A child of another <see cref="SceneComponent"/>.</summary>
    Child,
}

/// <summary>
/// The world edits of the entity and details panels, shared with the remote commands (ADR-0092, plan P6). Every
/// change is one undoable entry in the given history context. The optional selection callbacks run inside the
/// command, on execute, undo and redo, as the panels did.
/// </summary>
internal static class EditorWorldOperations
{
    /// <summary>
    /// The components "Add Component" and component.add offer, by display name: the concrete component types of the assemblies
    /// <see cref="ElementFactory"/> resolves names in (the non-collectible assemblies and the registered gameplay script
    /// assembly), with a public parameterless constructor and not marked <c>[Browsable(false)]</c>. Built at every call, so
    /// that a reloaded or unregistered script assembly is never offered, and that no old script assembly stays loaded. This
    /// is the only way the remote commands create a component (security review S6).
    /// </summary>
    public static IReadOnlyDictionary<string, Type> ComponentTypes => CreateComponentTypeLookup();

    public static bool AddEntity(EditorHistoryContext context, World world, Entity entity, Entity parent, Entity selectionAfterUndo, Action<Entity> select = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(entity);

        if (!CanChangeHierarchy(world, parent))
        {
            return false;
        }

        // The entity keeps its own flags on this first entry; redo gives back the ones it had when undo removed it (ADR-0252).
        var placement = new EntityWorldPlacement(entity, parent);
        Execute(
            context,
            "Add Entity",
            () =>
            {
                if (!CanChangeHierarchy(world, parent)) return;
                placement.Enter(world);
                select?.Invoke(entity);
            },
            () =>
            {
                if (!CanChangeHierarchy(world, entity.Parent)) return;
                placement.Leave(world);
                select?.Invoke(selectionAfterUndo);
            });
        return true;
    }

    public static bool DuplicateEntity(EditorHistoryContext context, World world, Entity duplicate, Entity parent, Entity selectionAfterUndo, Action<Entity> select = null, Entity source = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(duplicate);

        if (!CanChangeHierarchy(world, parent) || !CanChangeHierarchy(world, source?.Parent))
        {
            return false;
        }

        EntityReference duplicateReference = null;
        if (EditorWorldEditingService.GetReferencedBranchAssetId(world, source) is Guid assetId)
        {
            if (world.Game?.AssetContentManager == null)
            {
                throw new InvalidOperationException($"Cannot duplicate referenced entity '{source.Name}': no asset content manager is available.");
            }
            duplicateReference = EntityReference.CreateFromAssetInfo(new AssetInfo(assetId) { Name = duplicate.Name }, world.Game.AssetContentManager);
            var duplicateTransform = duplicate.RootComponent?.LocalTransform;
            duplicate = duplicateReference.Entity;
            duplicate.Name = duplicateReference.Name;
            if (duplicateTransform != null)
            {
                duplicateReference.InitialLocalTransform.CopyFrom(duplicateTransform);
                duplicate.RootComponent?.CopyLocalTransformFrom(duplicateTransform);
            }
        }

        var placement = new EntityWorldPlacement(duplicate, parent);
        Execute(
            context,
            "Duplicate Entity",
            () =>
            {
                if (!CanChangeHierarchy(world, parent) || !CanChangeHierarchy(world, source?.Parent)) return;
                if (duplicateReference != null)
                {
                    EditorWorldEditingService.AddEntityReference(world, duplicateReference);
                    duplicateReference = null;
                }
                else
                {
                    placement.Enter(world);
                }
                select?.Invoke(duplicate);
            },
            () =>
            {
                if (!CanChangeHierarchy(world, duplicate.Parent)) return;
                placement.Leave(world);
                select?.Invoke(selectionAfterUndo);
            });
        return true;
    }

    public static bool DeleteEntity(EditorHistoryContext context, World world, Entity entity, Action<Entity> select = null)
    {
        ArgumentNullException.ThrowIfNull(entity);
        return DeleteEntities(context, world, [entity], select);
    }

    /// <summary>
    /// Deletes entities as one undoable entry; false, without an entry, when one of them is in a referenced hierarchy.
    /// A single deletion selects the parent, and its undo the entity.
    /// </summary>
    /// <param name="restoreSelection">Selects again what was selected before, for the undo of a deletion of several entities.</param>
    public static bool DeleteEntities(EditorHistoryContext context, World world, IReadOnlyList<Entity> entities, Action<Entity> select = null,
        Action restoreSelection = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        var deletions = new List<EntityWorldPlacement>(entities.Count);
        for (int index = 0; index < entities.Count; index++)
        {
            var entity = entities[index];
            deletions.Add(new EntityWorldPlacement(entity, entity.Parent));
        }

        if (!CanDeleteEntities(world, deletions))
        {
            return false;
        }

        Entity nextSelection = deletions.Count == 1 ? deletions[0].Parent : null;
        string description = deletions.Count == 1 ? "Delete Entity" : $"Delete {deletions.Count} Entities";

        Execute(
            context,
            description,
            () =>
            {
                if (!CanDeleteEntities(world, deletions)) return;
                for (int index = 0; index < deletions.Count; index++)
                {
                    deletions[index].Leave(world);
                }

                select?.Invoke(nextSelection);
            },
            () =>
            {
                if (!CanDeleteEntities(world, deletions)) return;
                // The reverse of the order they left, so that each one finds its place back.
                for (int index = deletions.Count - 1; index >= 0; index--)
                {
                    deletions[index].Enter(world);
                }

                if (deletions.Count > 1 && restoreSelection != null)
                {
                    restoreSelection();
                }
                else
                {
                    select?.Invoke(deletions.Count == 1 ? deletions[0].Entity : null);
                }
            });
        return true;
    }

    private static bool CanDeleteEntities(World world, IReadOnlyList<EntityWorldPlacement> deletions)
    {
        foreach (var deletion in deletions)
        {
            if (!CanChangeHierarchy(world, deletion.Parent) || !CanChangeHierarchy(world, deletion.Entity.Parent))
            {
                return false;
            }
        }

        return true;
    }

    private static bool CanChangeHierarchy(World world, Entity entity)
    {
        if (EditorWorldEditingService.GetReferencedBranchAssetId(world, entity) == null)
        {
            return true;
        }

        CasaEngine.Core.Logging.Logs.WriteWarning("[Editor] Cannot change a referenced hierarchy. Edit the source entity asset instead.");
        return false;
    }

    /// <summary>
    /// Sets whether the game draws <paramref name="entity"/> at start (<see cref="Entity.IsVisible"/>, the <c>is_visible</c>
    /// field, ADR-0129). One undoable entry; false, without an entry, when the value does not change. <paramref name="afterApply"/>
    /// runs after execute, undo and redo so the views can refresh.
    /// </summary>
    public static bool SetEntityVisibleInGame(EditorHistoryContext context, Entity entity, bool isVisible, Action afterApply = null)
    {
        ArgumentNullException.ThrowIfNull(entity);

        bool previous = entity.IsVisible;
        if (previous == isVisible)
        {
            return false;
        }

        Execute(
            context,
            "Change Entity Visibility",
            () =>
            {
                entity.IsVisible = isVisible;
                afterApply?.Invoke();
            },
            () =>
            {
                entity.IsVisible = previous;
                afterApply?.Invoke();
            });
        return true;
    }

    /// <summary>
    /// Moves <paramref name="entity"/> under <paramref name="newParent"/>, or to the world root when it is null (ADR-0093
    /// P8). Refused, without a history entry, for a cycle (the entity itself or one of its descendants as parent), a
    /// destroyed parent or an unchanged parent. The entity keeps its local transform, its enabled and visible state and
    /// its components; Undo puts it back under its previous parent. Redo checks the rule again and skips the move when
    /// it no longer holds.
    /// </summary>
    public static bool TryReparentEntity(EditorHistoryContext context, World world, Entity entity, Entity newParent, out string error, Action<Entity> select = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(entity);

        error = CheckReparent(world, entity, newParent);
        if (error != null)
        {
            return false;
        }

        Entity previousParent = entity.Parent;
        Execute(
            context,
            "Reparent Entity",
            () =>
            {
                if (MoveEntity(world, entity, newParent)) select?.Invoke(entity);
            },
            () =>
            {
                if (MoveEntity(world, entity, previousParent)) select?.Invoke(entity);
            });
        return true;
    }

    private static string CheckReparent(World world, Entity entity, Entity newParent)
    {
        if (ReferenceEquals(entity.Parent, newParent))
        {
            return "The entity already has this parent.";
        }

        if (EditorWorldEditingService.GetReferencedBranchAssetId(world, entity) != null ||
            EditorWorldEditingService.GetReferencedBranchAssetId(world, newParent) != null)
        {
            return "Cannot change a referenced hierarchy. Edit the source entity asset or keep the reference at the world root.";
        }

        if (newParent == null)
        {
            return null;
        }

        if (newParent.ToBeRemoved)
        {
            return "The new parent is deleted.";
        }

        for (Entity ancestor = newParent; ancestor != null; ancestor = ancestor.Parent)
        {
            if (ReferenceEquals(ancestor, entity))
            {
                return "An entity cannot be moved under itself or one of its children.";
            }
        }

        return null;
    }

    private static bool MoveEntity(World world, Entity entity, Entity parent)
    {
        // Undo and Redo replay the move: check again, a later edit may have made it a cycle (Entity.AddChild checks nothing).
        if (ReferenceEquals(entity.Parent, parent))
        {
            return false;
        }

        string error = CheckReparent(world, entity, parent);
        if (error != null)
        {
            CasaEngine.Core.Logging.Logs.WriteWarning($"[Editor] Reparent of '{entity.Name}' skipped: {error}");
            return false;
        }

        // Leaving destroys the entity; its enabled and visible flags come back after it has entered under its new
        // parent (ADR-0252), so the move keeps the entity's own state.
        var flags = EditorWorldEditingService.LeaveWorld(world, entity);
        EditorWorldEditingService.EnterWorld(world, entity, parent, flags);
        return true;
    }

    /// <summary>
    /// Sets (or, with <see cref="Guid.Empty"/>, clears) the material override of a static model slot, as the static model
    /// editor does (ADR-0093 P6). Returns false, without a history entry, when nothing changes.
    /// </summary>
    /// <param name="applied">Run with the change and its redo, in the same entry: a selection that goes with it.</param>
    /// <param name="reverted">Run with its undo.</param>
    public static bool SetMaterialOverride(EditorHistoryContext context, StaticModelComponent component, StaticModelMaterialSlot slot,
        Guid materialAssetId, Action applied = null, Action reverted = null)
    {
        ArgumentNullException.ThrowIfNull(component);
        if (!EditorMaterialOverrideChange.Changes(component, slot, materialAssetId))
        {
            return false;
        }

        var (apply, restore) = EditorMaterialOverrideChange.Of(component, slot, materialAssetId);
        Execute(
            context,
            "Edit Static Model Material",
            () =>
            {
                apply();
                applied?.Invoke();
            },
            () =>
            {
                restore();
                reverted?.Invoke();
            });
        return true;
    }

    /// <summary>
    /// Gives a particle component its value of a parameter, as one history entry; the default of the effect removes the value
    /// of the entity. Returns false when the history refuses changes.
    /// </summary>
    public static bool SetParticleParameter(
        EditorHistoryContext context,
        ParticleSystemComponent component,
        ParticleParameter parameter,
        ParticleParameterValue value,
        string description)
    {
        if (EditorHistoryService.Current.RefuseWhileSuspended(description))
        {
            return false;
        }

        string name = parameter.Name;
        ParticleParameterValue? previous = EditorParticleParameterOverrides.Stored(component, name);
        ParticleParameterValue? next = EditorParticleParameterOverrides.ToStored(parameter, value);
        if (previous == next)
        {
            return true;
        }

        EditorHistoryService.Current.Execute(context, new EditorDelegateCommand(
            description,
            () => EditorParticleParameterOverrides.Apply(component, name, next),
            () => EditorParticleParameterOverrides.Apply(component, name, previous)));
        return true;
    }

    /// <summary>
    /// Removes a value a particle component keeps for a parameter, whatever the effect declares, as one history entry.
    /// Returns false when the component keeps none or the history refuses changes.
    /// </summary>
    public static bool RemoveParticleParameter(EditorHistoryContext context, ParticleSystemComponent component, string name, string description)
    {
        ParticleParameterValue? previous = EditorParticleParameterOverrides.Stored(component, name);
        if (previous == null || EditorHistoryService.Current.RefuseWhileSuspended(description))
        {
            return false;
        }

        EditorHistoryService.Current.Execute(context, new EditorDelegateCommand(
            description,
            () => EditorParticleParameterOverrides.Apply(component, name, null),
            () => EditorParticleParameterOverrides.Apply(component, name, previous)));
        return true;
    }

    /// <summary>
    /// Puts a particle asset on an entity, as dropping it on the entity does (ADR-0093 P6): an existing particle system
    /// component takes the asset, otherwise a new one is attached. One undoable entry; returns the component.
    /// </summary>
    public static ParticleSystemComponent DropParticleAsset(
        EditorHistoryContext context,
        Entity entity,
        Guid particleAssetId,
        Action<EntityComponent> select = null,
        Action restoreSelection = null)
    {
        ArgumentNullException.ThrowIfNull(entity);
        var existing = entity.GetComponent<ParticleSystemComponent>();
        if (existing != null)
        {
            Guid previousAssetId = existing.ParticleEffectAssetId;
            Execute(
                context,
                "Update Particle System Component",
                () =>
                {
                    EditorParticleSystemComponentService.ApplyParticleAsset(entity, existing, particleAssetId);
                    select?.Invoke(existing);
                },
                () =>
                {
                    EditorParticleSystemComponentService.ApplyParticleAsset(entity, existing, previousAssetId);
                    restoreSelection?.Invoke();
                });
            return existing;
        }

        var component = EditorParticleSystemComponentService.CreateParticleComponent(particleAssetId, Microsoft.Xna.Framework.Vector3.Zero);
        var attachment = EditorParticleSystemComponentService.CreateAttachment(entity);
        Execute(
            context,
            "Add Particle System Component",
            () =>
            {
                EditorParticleSystemComponentService.AttachComponent(entity, component, attachment);
                select?.Invoke(component);
            },
            () =>
            {
                EditorParticleSystemComponentService.DetachComponent(entity, component, attachment);
                restoreSelection?.Invoke();
            });
        return component;
    }

    /// <summary>Returns false, without a history entry, when the name does not change.</summary>
    public static bool RenameEntity(EditorHistoryContext context, Entity entity, string name, Action<Entity> select = null)
    {
        ArgumentNullException.ThrowIfNull(entity);
        string previousName = entity.Name;
        if (string.Equals(previousName, name, StringComparison.Ordinal))
        {
            return false;
        }

        Execute(
            context,
            "Rename Entity",
            () =>
            {
                entity.Name = name;
                select?.Invoke(entity);
            },
            () =>
            {
                entity.Name = previousName;
                select?.Invoke(entity);
            });
        return true;
    }

    /// <summary>Creates a component of an allowed type (<see cref="ComponentTypes"/>); false for any other name.</summary>
    public static bool TryCreateComponent(string typeName, out EntityComponent component)
    {
        component = null;
        if (string.IsNullOrWhiteSpace(typeName) || !ComponentTypes.TryGetValue(typeName, out Type type))
        {
            return false;
        }

        component = (EntityComponent)Activator.CreateInstance(type);
        return true;
    }

    /// <summary>
    /// Adds <paramref name="component"/> at <paramref name="placement"/>; <paramref name="parent"/> is required for
    /// <see cref="ComponentPlacement.Child"/>. Undo puts everything back as it was.
    /// </summary>
    public static void AddComponent(
        EditorHistoryContext context,
        Entity entity,
        EntityComponent component,
        ComponentPlacement placement,
        SceneComponent parent,
        EntityComponent selectionAfterUndo,
        Action<EntityComponent> select = null)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(component);
        ValidatePlacement(entity, component, placement, parent);

        Execute(
            context,
            "Add Component",
            () =>
            {
                Attach(entity, component, placement, parent);
                select?.Invoke(component);
            },
            () =>
            {
                Detach(entity, component, placement, parent);
                select?.Invoke(selectionAfterUndo);
            });
    }

    /// <summary>Where <paramref name="component"/> sits in <paramref name="entity"/>; false when it is not one of its components.</summary>
    public static bool TryGetPlacement(Entity entity, EntityComponent component, out ComponentPlacement placement, out SceneComponent parent)
    {
        placement = ComponentPlacement.List;
        parent = null;
        if (entity == null || component == null || !ReferenceEquals(component.Owner, entity))
        {
            return false;
        }

        if (component is SceneComponent sceneComponent)
        {
            if (sceneComponent.Parent != null)
            {
                placement = ComponentPlacement.Child;
                parent = sceneComponent.Parent;
                return true;
            }

            if (ReferenceEquals(entity.RootComponent, sceneComponent))
            {
                placement = ComponentPlacement.Root;
                return true;
            }
        }

        return entity.Components.Contains(component);
    }

    /// <summary>
    /// Removes <paramref name="component"/> (plan P5): refused for a <see cref="SceneComponent"/> that has children,
    /// allowed for the root without children. Undo puts it back at the same place.
    /// </summary>
    public static bool TryRemoveComponent(
        EditorHistoryContext context,
        Entity entity,
        EntityComponent component,
        out string error,
        Action<EntityComponent> select = null)
    {
        if (!TryGetPlacement(entity, component, out ComponentPlacement placement, out SceneComponent parent))
        {
            error = "The component does not belong to the entity.";
            return false;
        }

        if (component is SceneComponent { Children.Count: > 0 })
        {
            error = "The component has child components: remove them first.";
            return false;
        }

        error = null;
        Execute(
            context,
            "Remove Component",
            () =>
            {
                Detach(entity, component, placement, parent);
                select?.Invoke(parent ?? entity.RootComponent);
            },
            () =>
            {
                Attach(entity, component, placement, parent);
                select?.Invoke(component);
            });
        return true;
    }

    /// <summary>Sets a property as the inspector does; false, without a history entry, when the value does not change.</summary>
    public static bool SetProperty(EditorHistoryContext context, string description, object target, PropertyDescriptor property, object newValue, Action afterApply = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(property);

        object currentValue = property.GetValue(target);
        if (Equals(currentValue, newValue))
        {
            return false;
        }

        if (EditorAssetChoice.IsRefusable(target, property.Name))
        {
            if (EditorHistoryService.Current.RefuseWhileSuspended(description))
            {
                return false;
            }

            property.SetValue(target, newValue);
            if (!Equals(property.GetValue(target), newValue))
            {
                return false;
            }

            afterApply?.Invoke();
            EditorHistoryService.Current.Execute(context, EditorAssetChoice.Applied(
                description,
                target,
                () =>
                {
                    property.SetValue(target, newValue);
                    afterApply?.Invoke();
                },
                () =>
                {
                    property.SetValue(target, currentValue);
                    afterApply?.Invoke();
                }));
            return true;
        }

        Execute(
            context,
            description,
            () =>
            {
                property.SetValue(target, newValue);
                afterApply?.Invoke();
            },
            () =>
            {
                property.SetValue(target, currentValue);
                afterApply?.Invoke();
            });
        return true;
    }

    private static void Execute(EditorHistoryContext context, string description, Action execute, Action undo)
    {
        EditorHistoryService.Current.Execute(context, new EditorDelegateCommand(description, execute, undo));
    }

    private static void ValidatePlacement(Entity entity, EntityComponent component, ComponentPlacement placement, SceneComponent parent)
    {
        switch (placement)
        {
            case ComponentPlacement.Child when component is not SceneComponent || parent == null:
                throw new ArgumentException("A child component must be a SceneComponent with a parent SceneComponent.", nameof(placement));
            case ComponentPlacement.Child when EditorSavedComponents.IsRefusedParent(parent, out _, out string reason):
                throw new ArgumentException(reason, nameof(parent));
            case ComponentPlacement.Root when component is not SceneComponent || entity.RootComponent != null:
                throw new ArgumentException("A root component must be a SceneComponent, on an entity without a root.", nameof(placement));
        }
    }

    private static void Attach(Entity entity, EntityComponent component, ComponentPlacement placement, SceneComponent parent)
    {
        switch (placement)
        {
            case ComponentPlacement.Child:
                parent.AddChildComponent((SceneComponent)component);
                break;
            case ComponentPlacement.Root:
                entity.RootComponent = (SceneComponent)component;
                break;
            default:
                entity.AddComponent(component);
                break;
        }

        // No Initialize or InitializeWithWorld here: the three placements above enter the component themselves when
        // the entity is initialized and in a world, once (ADR-0250).
    }

    private static void Detach(Entity entity, EntityComponent component, ComponentPlacement placement, SceneComponent parent)
    {
        switch (placement)
        {
            case ComponentPlacement.Child:
                parent.RemoveChildComponent((SceneComponent)component);
                break;
            case ComponentPlacement.Root:
                if (ReferenceEquals(entity.RootComponent, component))
                {
                    entity.RootComponent = null;
                }
                else
                {
                    // No longer the root (replaced since): fall back to the component list, as the details panel did.
                    entity.RemoveComponent(component);
                }

                break;
            default:
                entity.RemoveComponent(component);
                break;
        }
    }

    private static IReadOnlyDictionary<string, Type> CreateComponentTypeLookup()
    {
        return ElementFactory.GetDerivedTypesFrom<EntityComponent>()
            .Where(type => type.GetConstructor(Type.EmptyTypes) != null
                && IsAddableComponentType(type))
            .Select(type => new
            {
                Type = type,
                Name = type.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName ?? type.Name,
            })
            .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().Type, StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsAddableComponentType(Type type)
    {
        //  An unresolved component only stands for a component of unknown type found in a file (ADR-0119).
        //  A sub-mesh is generated by its Static Model; one added by hand draws nothing. It is still loaded and saved.
        return type != typeof(UnresolvedComponent)
               && type != typeof(StaticModelSubMeshComponent)
               && type.GetCustomAttribute<BrowsableAttribute>()?.Browsable != false;
    }
}
