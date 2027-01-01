using System.Collections.Generic;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Framework.Scene.World;

namespace CasaEngine.Editor.PlayMode;

/// <summary>
/// Keeps what was selected when a play session started and selects it again when the session stops. The view shows the world
/// of the game in between, which empties the selection; the edited world itself is set aside and comes back as it was.
/// </summary>
internal sealed class PlaySelectionKeeper
{
    private World _world;
    private Entity _entity;
    private EntityComponent _component;
    private IReadOnlyList<ITransformableObject> _viewSelection = [];

    public void Capture(EditorSelection selection, IReadOnlyList<ITransformableObject> viewSelection)
    {
        _world = selection.SelectedWorld;
        _entity = selection.SelectedEntity;
        _component = selection.SelectedComponent;
        _viewSelection = viewSelection;
    }

    /// <summary>
    /// Selects again what still is in <paramref name="world"/>, the view first so that it keeps the objects besides the
    /// edited one, then forgets it.
    /// </summary>
    public void Restore(EditorSelection selection, World world, System.Action<IReadOnlyList<ITransformableObject>> restoreView)
    {
        if (world != null)
        {
            var viewSelection = new List<ITransformableObject>(_viewSelection.Count);
            for (var i = 0; i < _viewSelection.Count; i++)
            {
                if (_viewSelection[i] is EntityComponent { Owner: { } owner } && IsIn(world, owner))
                {
                    viewSelection.Add(_viewSelection[i]);
                }
            }

            if (viewSelection.Count > 0)
            {
                restoreView(viewSelection);
            }

            if (_component?.Owner is { } componentOwner && IsIn(world, componentOwner))
            {
                selection.SetSelectedComponent(_component);
            }
            else if (_entity != null && IsIn(world, _entity))
            {
                selection.SetSelectedEntity(_entity);
            }
            else if (_entity == null && ReferenceEquals(_world, world))
            {
                selection.SetSelectedWorld(world);
            }
        }

        _world = null;
        _entity = null;
        _component = null;
        _viewSelection = [];
    }

    private static bool IsIn(World world, Entity entity)
    {
        while (entity.Parent != null)
        {
            entity = entity.Parent;
        }

        return world.Entities.Contains(entity);
    }
}
