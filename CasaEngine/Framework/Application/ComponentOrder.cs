namespace CasaEngine.Framework.Application;

public enum ComponentUpdateOrder
{
    DebugManager,
    Input,
    GUI,
    Manipulator,
    ScreenManagerComponent,
    ScreenLogComponent,
    Renderer2dComponent,
    Renderer3dComponent,
    Line3dComponent,
    MeshComponent,
    SkinnedMeshComponent,
    ParticleComponent,
    Physics,
    DebugPhysics,
    Default,
    CasaEngineEditor,

    // Appended so the existing values keep their order. Updating the audio last in the frame is
    // harmless: it only tops up streaming buffers and advances volume ramps.
    Audio,

    // The screen effect overlay must submit after the world/gameplay components have run their
    // Update (which is when the DLL pushes this frame's fade/tint state to the service) - see
    // CasaEngineGame.Update: GameManager.UpdateWorld runs before every GameComponent's Update, so
    // ordering only needs to place this after Audio, not before it.
    ScreenEffects,

    // ScrollingLayerComponent advances its service here, after the DLL has pushed this frame's scroll/ticks from
    // GameManager.UpdateWorld; it submits from Draw (ADR-0581). Appended to keep existing enum values stable.
    ScrollingLayers,

    // Same reasoning as ScrollingLayers for CellularLayerComponent.
    CellularLayers,

    // EffectQuadComponent resolves its sheets here and submits from Draw (ADR-0581). The sprite pass sorts by each quad's sort key.
    EffectQuads,

    // Same reasoning as EffectQuads - FrozenFrameComponent only follows the service the DLL pushes to from GameManager.UpdateWorld
    // (registration, retention flag, target view); it queues nothing in the sprite pass. Appended last to keep existing enum values stable.
    FrozenFrames,

    // Same reasoning as FrozenFrames - ScreenFeedbackComponent only points the pass at the active view; the pass runs in the render pipeline.
    // Appended last to keep existing enum values stable.
    ScreenFeedback,

    // Same reasoning as FrozenFrames - ScreenTransitionComponent only follows the service the DLL pushes to from GameManager.UpdateWorld.
    // Appended last to keep existing enum values stable.
    ScreenTransitions
}

public enum ComponentDrawOrder
{
    DebugManager,
    GUIBegin,
    MeshComponent,
    SkinnedMeshComponent,
    Renderer2dComponent,
    Renderer3dComponent,
    Line3dComponent,
    ParticleComponent,
    DebugPhysics,
    Manipulator,
    GUI,
    ScreenLogComponent
}