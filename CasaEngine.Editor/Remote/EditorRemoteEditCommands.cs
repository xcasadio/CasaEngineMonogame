using System;
using System.ComponentModel;
using System.IO;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Remote;

namespace CasaEngine.Editor.Remote;

/// <summary>
/// Remote commands that change the project (ADR-0092, plan T3.1). World edits are one undoable entry each in the
/// world history context, whatever panel has the focus, and every command is refused during play mode (plan P5).
/// </summary>
internal static class EditorRemoteEditCommands
{
    /// <summary>History context of the remote world edits and of history.undo / history.redo (plan P5).</summary>
    public static readonly EditorHistoryContext WorldContext = new(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);

    public const double WorldLoadTimeoutSeconds = 60;

    private const string GuidSchema = "{\"type\":\"string\",\"description\":\"GUID\"}";

    public static void Register(RemoteCommandRegistry registry, IEditorRemoteHost host)
    {
        registry.Register(new RemoteCommand(
            "world.create",
            "Creates <name>.world at the project root, adds it to the asset catalog and opens it. Refused when the current world has unsaved changes. Not undoable.",
            "{\"type\":\"object\",\"properties\":{\"name\":{\"type\":\"string\",\"description\":\"Letters, digits, space, '_' or '-', 64 characters at most.\"}},\"required\":[\"name\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                RequireSaved(host);
                string name = call.GetString("name", 64);
                if (!EditorRemoteValidation.IsValidWorldName(name))
                {
                    throw new RemoteArgumentException($"'{name}' is not a valid world name.");
                }

                string fileName = EditorRemoteValidation.GetWorldFileName(name);
                if (!EditorRemoteValidation.TryResolveInsideProject(host.ProjectDirectory, fileName, out string fullPath, out string linkPath))
                {
                    if (linkPath != null)
                    {
                        throw EditorRemoteValidation.LinkRefusal(fileName, linkPath);
                    }

                    throw new RemoteRefusedException(RemoteErrorReasons.NotFound, "No project is open.");
                }

                if (File.Exists(fullPath))
                {
                    throw new RemoteRefusedException(RemoteErrorReasons.InvalidArgument, $"'{fileName}' already exists.");
                }

                if (!host.CreateWorld(name, fileName, out string error) || !host.BeginOpenWorld(fullPath))
                {
                    throw new RemoteRefusedException(RemoteErrorReasons.Failed, error ?? $"'{fileName}' could not be opened.");
                }

                DeferUntilWorldLoaded(call, host, fileName);
            }));

        registry.Register(new RemoteCommand(
            "world.open",
            "Opens a world of the asset catalog by its project-relative file (e.g. 'Level1.world'). Refused when the current world has unsaved changes. Not undoable.",
            "{\"type\":\"object\",\"properties\":{\"file\":{\"type\":\"string\",\"description\":\"Project-relative .world file.\"}},\"required\":[\"file\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                RequireSaved(host);
                string file = call.GetString("file", 260).Replace('\\', '/');
                string linkPath = null;
                if (!file.EndsWith(".world", StringComparison.OrdinalIgnoreCase)
                    || !EditorRemoteValidation.TryResolveInsideProject(host.ProjectDirectory, file, out string fullPath, out linkPath))
                {
                    throw linkPath != null
                        ? EditorRemoteValidation.LinkRefusal(file, linkPath)
                        : new RemoteArgumentException($"'{file}' is not a .world file inside the project.");
                }

                if (!host.BeginOpenWorld(fullPath))
                {
                    throw new RemoteRefusedException(RemoteErrorReasons.NotFound, $"'{file}' is not a world of the asset catalog, or could not be opened: see logs.read.");
                }

                DeferUntilWorldLoaded(call, host, file);
            }));

        registry.Register(new RemoteCommand(
            "project.save",
            "Saves the project and the current world. Fails if anything could not be written.",
            null,
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                if (string.IsNullOrWhiteSpace(host.ProjectFilePath))
                {
                    throw new RemoteRefusedException(RemoteErrorReasons.NotFound, "No project is open.");
                }

                if (!host.SaveProject(out string error))
                {
                    throw new RemoteRefusedException(RemoteErrorReasons.Failed, error ?? "The project was not saved.");
                }

                call.Succeed(new { saved = true });
            }));

        registry.Register(new RemoteCommand(
            "entity.create",
            "Creates an entity, at the root of the world or under a parent entity. Returns its id. Undoable.",
            "{\"type\":\"object\",\"properties\":{\"name\":{\"type\":\"string\"},\"parent_id\":" + GuidSchema + "},\"required\":[\"name\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                World world = EditorRemoteReadCommands.RequireWorld(host);
                string name = EditorRemoteValidation.ValidateEntityName(call.GetString("name", EditorRemoteValidation.MaxEntityNameLength));
                Entity parent = call.GetOptionalGuid("parent_id") is { } parentId ? EditorRemoteReadCommands.RequireEntity(host, parentId) : null;
                var entity = new Entity { Name = name };

                if (!EditorWorldOperations.AddEntity(WorldContext, world, entity, parent, host.SelectedEntity, e => host.Select(e, null)))
                {
                    throw new RemoteRefusedException(RemoteErrorReasons.Failed, "Cannot change a referenced hierarchy. Edit the source entity asset instead.");
                }
                Completed(call, host, new { entity_id = entity.Id });
            }));

        registry.Register(new RemoteCommand(
            "entity.delete",
            "Deletes an entity and its children. Undoable.",
            EntitySchema(),
            readOnly: false,
            destructive: true,
            call =>
            {
                RequireEditable(host);
                World world = EditorRemoteReadCommands.RequireWorld(host);
                Entity entity = EditorRemoteReadCommands.RequireEntity(host, call.GetGuid("entity_id"));

                if (!EditorWorldOperations.DeleteEntity(WorldContext, world, entity, e => host.Select(e, null)))
                {
                    throw new RemoteRefusedException(RemoteErrorReasons.Failed, "Cannot change a referenced hierarchy. Edit the source entity asset instead.");
                }
                Completed(call, host, new { deleted = true });
            }));

        registry.Register(new RemoteCommand(
            "entity.rename",
            "Renames an entity. Undoable.",
            "{\"type\":\"object\",\"properties\":{\"entity_id\":" + GuidSchema + ",\"name\":{\"type\":\"string\"}},\"required\":[\"entity_id\",\"name\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                Entity entity = EditorRemoteReadCommands.RequireEntity(host, call.GetGuid("entity_id"));
                string name = EditorRemoteValidation.ValidateEntityName(call.GetString("name", EditorRemoteValidation.MaxEntityNameLength));

                bool changed = EditorWorldOperations.RenameEntity(WorldContext, entity, name, e => host.Select(e, null));
                Completed(call, host, new { changed });
            }));

        registry.Register(new RemoteCommand(
            "entity.reparent",
            "Moves an entity under another entity, or to the world root when parent_id is omitted or null. Keeps its local transform. Refuses cycles. Undoable.",
            "{\"type\":\"object\",\"properties\":{\"entity_id\":" + GuidSchema + ",\"parent_id\":{\"type\":[\"string\",\"null\"],\"description\":\"GUID of the new parent; null or omitted for the world root.\"}},\"required\":[\"entity_id\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                World world = EditorRemoteReadCommands.RequireWorld(host);
                Entity entity = EditorRemoteReadCommands.RequireEntity(host, call.GetGuid("entity_id"));
                Entity parent = call.GetOptionalGuid("parent_id") is { } parentId ? EditorRemoteReadCommands.RequireEntity(host, parentId) : null;
                if (!EditorWorldOperations.TryReparentEntity(WorldContext, world, entity, parent, out string error, e => host.Select(e, null)))
                {
                    throw new RemoteArgumentException(error);
                }

                Completed(call, host, new { entity_id = entity.Id, parent_id = parent?.Id });
            }));

        registry.Register(new RemoteCommand(
            "entity.duplicate",
            "Duplicates an entity next to it. Returns the new id. Undoable.",
            EntitySchema(),
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                World world = EditorRemoteReadCommands.RequireWorld(host);
                Entity source = EditorRemoteReadCommands.RequireEntity(host, call.GetGuid("entity_id"));
                Entity duplicate = source.Clone();
                duplicate.Name = EditorRemoteValidation.ValidateEntityName(TruncateName(source.Name + " Copy"));
                Guid duplicateId = Guid.Empty;

                if (!EditorWorldOperations.DuplicateEntity(WorldContext, world, duplicate, source.Parent, source, e =>
                    {
                        duplicateId = e.Id;
                        host.Select(e, null);
                    }, source))
                {
                    throw new RemoteRefusedException(RemoteErrorReasons.Failed, "Cannot change a referenced hierarchy. Edit the source entity asset instead.");
                }
                Completed(call, host, new { entity_id = duplicateId });
            }));

        registry.Register(new RemoteCommand(
            "component.add",
            "Adds a component of a type from component.types. With parent_component_id the new SceneComponent becomes its child; without it a SceneComponent becomes the root, refused if the entity already has one; other components go in the component list. Returns its id. Undoable.",
            "{\"type\":\"object\",\"properties\":{\"entity_id\":" + GuidSchema + ",\"type\":{\"type\":\"string\"},\"parent_component_id\":" + GuidSchema + "},\"required\":[\"entity_id\",\"type\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                Entity entity = EditorRemoteReadCommands.RequireEntity(host, call.GetGuid("entity_id"));
                string typeName = call.GetString("type", 128);
                if (!EditorWorldOperations.TryCreateComponent(typeName, out EntityComponent component))
                {
                    throw new RemoteArgumentException($"'{typeName}' is not a component type of component.types.");
                }

                SceneComponent parent = null;
                ComponentPlacement placement;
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

                EditorWorldOperations.AddComponent(WorldContext, entity, component, placement, parent, host.SelectedComponent, c => host.Select(entity, c));
                Completed(call, host, new { component_id = component.Id, placement = placement.ToString().ToLowerInvariant() });
            }));

        registry.Register(new RemoteCommand(
            "component.remove",
            "Removes a component. Refused for a SceneComponent that has children. Undoable: undo puts it back at the same place.",
            "{\"type\":\"object\",\"properties\":{\"entity_id\":" + GuidSchema + ",\"component_id\":" + GuidSchema + "},\"required\":[\"entity_id\",\"component_id\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: true,
            call =>
            {
                RequireEditable(host);
                Entity entity = EditorRemoteReadCommands.RequireEntity(host, call.GetGuid("entity_id"));
                EntityComponent component = RequireComponent(entity, call.GetGuid("component_id"));
                if (!EditorWorldOperations.TryRemoveComponent(WorldContext, entity, component, out string error, c => host.Select(entity, c)))
                {
                    throw new RemoteArgumentException(error);
                }

                Completed(call, host, new { removed = true });
            }));

        registry.Register(new RemoteCommand(
            "property.set",
            "Sets an editable component property (see entity.get): numbers, true/false, strings, [x,y,z] vectors, [r,g,b(,a)] colours, GUID strings, enum names. Undoable.",
            "{\"type\":\"object\",\"properties\":{\"entity_id\":" + GuidSchema + ",\"component_id\":" + GuidSchema + ",\"property\":{\"type\":\"string\"},\"value\":{}},\"required\":[\"entity_id\",\"component_id\",\"property\",\"value\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                Entity entity = EditorRemoteReadCommands.RequireEntity(host, call.GetGuid("entity_id"));
                EntityComponent component = RequireComponent(entity, call.GetGuid("component_id"));
                string propertyName = call.GetString("property", 128);
                PropertyDescriptor property = EditorPropertyRules.FindEditableProperty(component, propertyName)
                    ?? throw new RemoteArgumentException($"'{propertyName}' is not an editable property of this component (see entity.get).");
                object value = RemoteValueConversion.Convert(call.GetArgument("value"), property.PropertyType, propertyName);

                bool changed = EditorWorldOperations.SetProperty(
                    WorldContext,
                    $"Edit {RemoteWorldModel.GetTypeName(component)} {property.DisplayName}",
                    component,
                    property,
                    value);
                if (!changed && EditorAssetChoice.IsRefusable(component, property.Name) && !Equals(property.GetValue(component), value))
                {
                    throw new RemoteArgumentException($"The choice is refused, {EditorAssetChoice.Refusal(component)}.");
                }

                Completed(call, host, new { changed });
            }));

        registry.Register(new RemoteCommand(
            "selection.set",
            "Selects an entity, and optionally one of its components, in the editor. Without entity_id clears the selection.",
            "{\"type\":\"object\",\"properties\":{\"entity_id\":" + GuidSchema + ",\"component_id\":" + GuidSchema + "},\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                Entity entity = call.GetOptionalGuid("entity_id") is { } entityId ? EditorRemoteReadCommands.RequireEntity(host, entityId) : null;
                EntityComponent component = null;
                if (call.GetOptionalGuid("component_id") is { } componentId)
                {
                    component = entity != null
                        ? RequireComponent(entity, componentId)
                        : throw new RemoteArgumentException("component_id needs entity_id.");
                }

                host.Select(entity, component);
                call.Succeed(new { entity_id = entity?.Id, component_id = component?.Id });
            }));

        registry.Register(new RemoteCommand(
            "history.undo",
            "Undoes the last change of a history, whatever panel has the focus: the world (default), the open panel of a material, particle, UI screen or entity asset (context = its asset id), or the Content Browser (context content_browser: its file operations and reimports).",
            HistorySchema,
            readOnly: false,
            destructive: false,
            call => StepHistory(call, host, undo: true)));

        registry.Register(new RemoteCommand(
            "history.redo",
            "Redoes the last undone change of a history: the world (default), the open panel of a material, particle, UI screen or entity asset (context = its asset id), or the Content Browser (context content_browser).",
            HistorySchema,
            readOnly: false,
            destructive: false,
            call => StepHistory(call, host, undo: false)));
    }

    private static string EntitySchema()
        => "{\"type\":\"object\",\"properties\":{\"entity_id\":" + GuidSchema + "},\"required\":[\"entity_id\"],\"additionalProperties\":false}";

    private static void RequireEditable(IEditorRemoteHost host)
    {
        if (host.IsPlaySessionActive)
        {
            throw new RemoteRefusedException(RemoteErrorReasons.PlayModeActive, "The editor is in play mode: call play.stop first.");
        }
    }

    private static void RequireSaved(IEditorRemoteHost host)
    {
        if (host.HasUnsavedWorldChanges)
        {
            throw new RemoteRefusedException(RemoteErrorReasons.UnsavedChanges, "The current world has unsaved changes: call project.save first.");
        }
    }

    private static void RequireSavedParent(SceneComponent parent)
    {
        if (EditorSavedComponents.IsRefusedParent(parent, out SceneComponent savedParent, out string reason))
        {
            throw new RemoteArgumentException(savedParent == null ? reason : $"{reason} Give parent_component_id {savedParent.Id} instead.");
        }
    }

    private static EntityComponent RequireComponent(Entity entity, Guid id)
        => RemoteWorldModel.FindComponent(entity, id)
            ?? throw new RemoteRefusedException(RemoteErrorReasons.NotFound, $"No component {id} on entity {entity.Id}.");

    private static void Completed<T>(RemoteCall call, IEditorRemoteHost host, T result)
    {
        host.RefreshWorldViews();
        call.Succeed(result);
    }

    private const string HistorySchema =
        "{\"type\":\"object\",\"properties\":{\"context\":{\"type\":\"string\",\"description\":\"'world' (default), 'content_browser', or the asset id of an open material, particle, UI screen or entity asset panel.\"}},\"additionalProperties\":false}";

    private static void StepHistory(RemoteCall call, IEditorRemoteHost host, bool undo)
    {
        RequireEditable(host);
        string contextArgument = call.GetOptionalString("context", 64) ?? "world";
        EditorHistoryContext context;
        if (string.Equals(contextArgument, "world", StringComparison.Ordinal))
        {
            context = WorldContext;
        }
        else if (string.Equals(contextArgument, "content_browser", StringComparison.Ordinal))
        {
            context = EditorHistoryContext.ContentBrowser;
        }
        else if (!Guid.TryParse(contextArgument, out Guid assetId))
        {
            throw new RemoteArgumentException("Argument 'context' must be 'world', 'content_browser' or an asset id.");
        }
        else if (!host.TryGetAssetHistoryContext(assetId, out context))
        {
            // Only the context of an open panel: never create one (security review S2-10).
            throw new RemoteRefusedException(RemoteErrorReasons.NotFound, $"No open material, particle, UI screen or entity asset panel for asset {assetId}.");
        }

        // The command acts on the stack itself: it follows the same rule as EditorHistoryService.Undo and Redo.
        if (EditorHistoryService.Current.CancelInteractiveEdit())
        {
            Completed(call, host, new { done = false, cancelled_edit = true });
            return;
        }

        if (!EditorHistoryService.Current.TryGet(context, out EditorHistoryStack stack) || (undo ? !stack.CanUndo : !stack.CanRedo))
        {
            call.Succeed(new { done = false });
            return;
        }

        string description = undo ? stack.UndoDescription : stack.RedoDescription;
        host.TakeReimportStepResult();
        if (!(undo ? stack.TryUndo(out string refusal) : stack.TryRedo(out refusal)))
        {
            // The entry stays where it was.
            refusal ??= host.TakeReimportStepResult()?.Error;
            string reason = refusal == null ? null : EditorRemoteReimportCommands.HidePaths(refusal, host.ProjectDirectory, null);
            if ((undo ? stack.UndoRefusedForGood : stack.RedoRefusedForGood) != null)
            {
                // Forgetting an entry is a choice of the author: the editor asks, a remote caller cannot.
                reason += $"\nThis step cannot be done as the files are now. Use the editor: Edit > {(undo ? "Undo" : "Redo")} offers to forget it.";
            }

            call.Succeed(new { done = false, description, reason });
            return;
        }

        if (context.Equals(WorldContext))
        {
            Completed(call, host, new { done = true, description });
            return;
        }

        host.RefreshAfterHistory(context);
        if (host.TakeReimportStepResult() is { } step)
        {
            // A step that was done may still say that the model cannot be loaded.
            string error = step.Error == null ? null : EditorRemoteReimportCommands.HidePaths(step.Error, host.ProjectDirectory, null);

            call.Succeed(new { done = true, description, warning = error });
            return;
        }

        call.Succeed(new { done = true, description });
    }

    private static void DeferUntilWorldLoaded(RemoteCall call, IEditorRemoteHost host, string fileName)
    {
        string expected = fileName.Replace('\\', '/');
        call.Defer(
            c =>
            {
                World world = host.CurrentWorld;
                if (world == null || !string.Equals(world.FileName?.Replace('\\', '/'), expected, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                c.Succeed(new { world_name = world.Name, file = expected });
                return true;
            },
            WorldLoadTimeoutSeconds);
    }

    private static string TruncateName(string name)
        => name.Length <= EditorRemoteValidation.MaxEntityNameLength ? name : name[..EditorRemoteValidation.MaxEntityNameLength];
}
