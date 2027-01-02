using System;
using CasaEngine.Editor.Extensibility;
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.Editor.History;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;

namespace CasaEngine.Editor.Controls.ComponentEditors;

public static class ComponentEditorRegistry
{
    private static readonly (Type ComponentType, Func<MGWindow, EntityComponent, Action, ComponentEditorBase> Factory)[] Registrations =
    [
        (typeof(StaticModelComponent), (window, component, refreshRequested) => new StaticModelComponentEditor(window, (StaticModelComponent)component, refreshRequested)),
        (typeof(StaticModelSubMeshComponent), (window, component, refreshRequested) => new StaticModelSubMeshComponentEditor(window, (StaticModelSubMeshComponent)component, refreshRequested)),
        (typeof(SkinnedMeshComponent), (window, component, refreshRequested) => new SkinnedMeshComponentEditor(window, (SkinnedMeshComponent)component, refreshRequested)),
        (typeof(LightComponent), (window, component, refreshRequested) => new LightComponentEditor(window, (LightComponent)component, refreshRequested)),
        (typeof(CutsceneBindingComponent), (window, component, refreshRequested) => new CutsceneBindingComponentEditor(window, (CutsceneBindingComponent)component, refreshRequested)),
        (typeof(CameraComponent), (window, component, _) => new CameraComponentEditor(window, (CameraComponent)component)),
        (typeof(PhysicsBaseComponent), (window, component, _) => new PhysicsComponentEditor(window, (PhysicsBaseComponent)component)),
        (typeof(SplineComponent), (window, component, _) => new SplineComponentEditor(window, (SplineComponent)component)),
        (typeof(SteeringAgentComponent), (window, component, _) => new SteeringAgentComponentEditor(window, (SteeringAgentComponent)component)),
        (typeof(NavigationAgentComponent), (window, component, _) => new NavigationAgentComponentEditor(window, (NavigationAgentComponent)component)),
        (typeof(ParallaxLayerComponent), (window, component, _) => new ParallaxLayerComponentEditor(window, (ParallaxLayerComponent)component)),
        (typeof(ParticleSystemComponent), (window, component, _) => new ParticleSystemComponentEditor(window, (ParticleSystemComponent)component)),
        (typeof(SceneComponent), (window, component, _) => new TransformComponentEditor(window, (SceneComponent)component)),
        (typeof(EntityComponent), (window, component, _) => new GenericComponentEditor(window, component)),
    ];

    public static ComponentEditorBase Create(
        MGWindow window,
        EntityComponent component,
        Action refreshRequested = null,
        EditorHistoryContext? historyContext = null)
    {
        var pluginEntry = component == null ? null : EditorExtensionRegistries.Current.ComponentEditors.Find(component.GetType());
        foreach (var registration in Registrations)
        {
            if (registration.ComponentType.IsInstanceOfType(component))
            {
                // Both types are bases of the component: the plugin's is as close, or closer, when it derives from the other.
                var editor = pluginEntry != null && registration.ComponentType.IsAssignableFrom(pluginEntry.ComponentType)
                    ? new PluginComponentEditor(window, component, refreshRequested, pluginEntry)
                    : registration.Factory(window, component, refreshRequested);
                if (historyContext.HasValue)
                {
                    editor.HistoryContext = historyContext.Value;
                }

                return editor;
            }
        }

        var fallbackEditor = new GenericComponentEditor(window, component);
        if (historyContext.HasValue)
        {
            fallbackEditor.HistoryContext = historyContext.Value;
        }

        return fallbackEditor;
    }
}