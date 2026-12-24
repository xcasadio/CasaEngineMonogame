using System;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;

namespace CasaEngine.Editor.Extensibility;

/// <summary>What one plugin sees of the open world and of the selection. Stopping it removes the subscribers of the plugin.</summary>
internal sealed class EditorSession : IEditorSession
{
    private readonly EditorSelection _selection;
    private readonly Func<World> _getEditWorld;
    private readonly Func<bool> _isPlaying;
    private Entity _reportedEntity;
    private EntityComponent _reportedComponent;

    public EditorSession(EditorSelection selection, Func<World> getEditWorld, Func<bool> isPlaying)
    {
        _selection = selection ?? throw new ArgumentNullException(nameof(selection));
        _getEditWorld = getEditWorld ?? throw new ArgumentNullException(nameof(getEditWorld));
        _isPlaying = isPlaying ?? throw new ArgumentNullException(nameof(isPlaying));
        _reportedEntity = selection.SelectedEntity;
        _reportedComponent = selection.SelectedComponent;
        _selection.SelectionChanged += OnEntityChanged;
        _selection.ComponentSelectionChanged += OnComponentChanged;
    }

    public World EditWorld => _getEditWorld();

    public Entity SelectedEntity => _selection.SelectedEntity;

    public EntityComponent SelectedComponent => _selection.SelectedComponent;

    public bool IsPlaying => _isPlaying();

    public event Action SelectionChanged;

    public void Stop()
    {
        _selection.SelectionChanged -= OnEntityChanged;
        _selection.ComponentSelectionChanged -= OnComponentChanged;
        SelectionChanged = null;
        _reportedEntity = null;
        _reportedComponent = null;
    }

    private void OnEntityChanged(Entity entity) => Report();

    private void OnComponentChanged(EntityComponent component) => Report();

    // The selection raises one event for the entity and one for the component: a change of both is reported once.
    private void Report()
    {
        if (ReferenceEquals(_reportedEntity, SelectedEntity) && ReferenceEquals(_reportedComponent, SelectedComponent))
        {
            return;
        }

        _reportedEntity = SelectedEntity;
        _reportedComponent = SelectedComponent;
        foreach (Action handler in SelectionChanged?.GetInvocationList() ?? [])
        {
            try
            {
                handler();
            }
            catch (Exception exception)
            {
                // The selection of the editor, and the handlers of the others, go on.
                Logs.WriteError($"Plugin module '{handler.Method.Module.Assembly.GetName().Name}': its handler of the selection failed: {exception}");
            }
        }
    }
}
