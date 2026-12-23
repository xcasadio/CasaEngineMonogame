using System;
using CasaEngine.Editor.History;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;

namespace CasaEngine.Editor.Controls.ComponentEditors;

public static class ComponentEditorRegistry
{
    private static readonly (Type ComponentType, Func<MGWindow, EntityComponent, Action, ComponentEditorBase> Factory)[] Registrations =
    [
        (typeof(StaticModelComponent), (window, component, refreshRequested) => new StaticModelComponentEditor(window, (StaticModelComponent)component, refreshRequested)),
        (typeof(StaticModelSubMeshComponent), (window, component, _) => new StaticModelSubMeshComponentEditor(window, (StaticModelSubMeshComponent)component)),
        (typeof(LightComponent), (window, component, refreshRequested) => new LightComponentEditor(window, (LightComponent)component, refreshRequested)),
        (typeof(CutsceneBindingComponent), (window, component, refreshRequested) => new CutsceneBindingComponentEditor(window, (CutsceneBindingComponent)component, refreshRequested)),
        (typeof(TargetGroupCameraComponent), (window, component, refreshRequested) => new TargetGroupCameraComponentEditor(window, (TargetGroupCameraComponent)component, refreshRequested)),
        (typeof(CameraComponent), (window, component, _) => new CameraComponentEditor(window, (CameraComponent)component)),
        (typeof(PhysicsBaseComponent), (window, component, _) => new PhysicsComponentEditor(window, (PhysicsBaseComponent)component)),
        (typeof(AnimatedSpriteComponent), (window, component, refreshRequested) => new AnimatedSpriteComponentEditor(window, (AnimatedSpriteComponent)component, refreshRequested)),
        (typeof(SceneComponent), (window, component, _) => new TransformComponentEditor(window, (SceneComponent)component)),
        (typeof(CharacterControllerComponent), (window, component, _) => new CharacterControllerComponentEditor(window, (CharacterControllerComponent)component)),
        (typeof(EntityComponent), (window, component, _) => new GenericComponentEditor(window, component)),
    ];

    public static ComponentEditorBase Create(
        MGWindow window,
        EntityComponent component,
        Action refreshRequested = null,
        EditorHistoryContext? historyContext = null)
    {
        foreach (var registration in Registrations)
        {
            if (registration.ComponentType.IsInstanceOfType(component))
            {
                var editor = registration.Factory(window, component, refreshRequested);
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