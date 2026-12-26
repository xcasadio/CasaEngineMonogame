#nullable enable
using System;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Editor.ViewportHandles;

/// <summary>
/// The handle selected in the world viewport, a state beside <see cref="EditorSelection"/> (ADR-0398): its entity stays
/// selected and its component is the selected component. A refresh of the same selection keeps it.
/// </summary>
public sealed class ViewportHandleSelection
{
    private readonly Func<Entity?> _getSelectedEntity;
    private readonly Action<EntityComponent> _selectComponent;

    public static ViewportHandleSelection Current { get; } = new(
        () => EditorSelection.Current.SelectedEntity,
        component => EditorSelection.Current.SetSelectedComponent(component));

    /// <summary>Internal for the tests, which need a selection of their own; the editor uses <see cref="Current"/>.</summary>
    internal ViewportHandleSelection(Func<Entity?> getSelectedEntity, Action<EntityComponent> selectComponent)
    {
        _getSelectedEntity = getSelectedEntity;
        _selectComponent = selectComponent;
    }

    public event Action? Changed;

    /// <summary>The component of the selected handle, or null.</summary>
    public EntityComponent? Component { get; private set; }

    public ViewportHandleId? Handle { get; private set; }

    public bool HasHandle => Handle.HasValue;

    /// <summary>The selected handle when it belongs to <paramref name="component"/>, else null.</summary>
    public ViewportHandleId? GetHandle(EntityComponent component) => ReferenceEquals(Component, component) ? Handle : null;

    /// <summary>Selects a handle and its component; the entity of the component is then the selected one.</summary>
    public void Select(EntityComponent component, ViewportHandleId handle)
    {
        ArgumentNullException.ThrowIfNull(component);

        // The handle first: the change of component makes the views refresh, and they must already see it.
        bool changed = !ReferenceEquals(Component, component) || Handle != handle;
        Component = component;
        Handle = handle;
        _selectComponent(component);
        if (changed)
        {
            Changed?.Invoke();
        }
    }

    /// <summary>Selects a component without any of its handles.</summary>
    public void SelectComponent(EntityComponent component)
    {
        Clear();
        _selectComponent(component);
    }

    public void Clear()
    {
        if (!Handle.HasValue)
        {
            return;
        }

        Component = null;
        Handle = null;
        Changed?.Invoke();
    }

    /// <summary>
    /// Follows a change or a refresh of the entity and component selection. The handle is dropped when another entity or another
    /// component is selected; the same entity without a selected component, which a refresh goes through, keeps it.
    /// </summary>
    public void Synchronize(Entity? selectedEntity, EntityComponent? selectedComponent)
    {
        if (Component == null)
        {
            return;
        }

        if (selectedEntity == null
            || !ReferenceEquals(Component.Owner, selectedEntity)
            || (selectedComponent != null && !ReferenceEquals(selectedComponent, Component)))
        {
            Clear();
        }
    }

    /// <summary>
    /// Drops the handle when its component left the world or when <paramref name="target"/>, the target of its component, is null
    /// or has no such handle any more. Allocates nothing.
    /// </summary>
    public void Validate(IViewportHandleTarget? target)
    {
        if (Component == null || !Handle.HasValue)
        {
            return;
        }

        if (!IsInWorld(Component) || target == null || !target.TryGetHandle(Handle.Value, out _))
        {
            Clear();
        }
    }

    /// <summary>
    /// Puts the handle of a history entry back when its entity is still selected. A null handle drops the one of that component.
    /// </summary>
    internal void RestoreFromHistory(EntityComponent component, ViewportHandleId? handle)
    {
        if (component.Owner == null || !ReferenceEquals(_getSelectedEntity(), component.Owner))
        {
            return;
        }

        if (handle.HasValue)
        {
            Select(component, handle.Value);
        }
        else if (ReferenceEquals(Component, component))
        {
            Clear();
        }
    }

    /// <summary>True when the component belongs to an entity that is in a world and is not being removed.</summary>
    internal static bool IsInWorld(EntityComponent component)
        => component.Owner is { World: not null, ToBeRemoved: false };
}
