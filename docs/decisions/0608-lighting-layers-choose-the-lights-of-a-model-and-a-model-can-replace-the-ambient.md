# ADR-0608: Lighting layers choose the lights of a model, and a model can replace the ambient

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/add-lighting-layers/` (decisions 1 to 8 of `design.md`).

## Context

- The lights are collected once per view, at most 8 of each kind, and uploaded once per shader change. Every model of a view gets the same lights and the same ambient colour.
- A game whose models each have their own lights and ambient cannot be drawn, and quickly needs more than 8 directional lights in one world.
- The lit shaders can already use a flat ambient colour in place of the environment cube (`UseFlatAmbientSource`), without a change to the reflections.

How modern engines do it (official pages read on 2027-01-01):

- **Direct lights**: a mask on the light and on the model, one shared layer is enough. Unity has [Rendering Layers](https://docs.unity.com/en-us/engine/6000.0/manual/lighting-overview/lighting/rendering-layers/introduction), Unreal [Lighting Channels](https://dev.epicgames.com/documentation/en-us/unreal-engine/using-lighting-channels-in-unreal-engine) (3, channel 0 by default), Godot `light_cull_mask` ([Light3D](https://docs.godotengine.org/en/stable/classes/class_light3d.html)).
- **Ambient**: none of the pages read filters it by those layers. The channels of Unreal are "Not available on Sky Lights" ([Light Properties](https://dev.epicgames.com/documentation/unreal-engine/light-properties-in-unreal-engine)). Unity sets it per renderer, up to values the renderer provides itself ([LightProbeUsage](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/rendering/lightprobeusage)). A Godot material can refuse it (`disable_ambient_light`, [BaseMaterial3D](https://docs.godotengine.org/en/stable/classes/class_basematerial3d.html)).

## Decision

- **A mask of 16 layers on lights and on static and skinned models.** A light reaches a model when the masks share a layer. Both default to layer 1, as in Unreal. In Godot a light reaches every layer by default, so isolating a model would mean restricting the sun as well.
- **The lights are chosen per mask, on the CPU.** The cap of 8 of each kind applies per mask and per view, not per model: two models with the same mask share the same lights, still ranked by their distance to the camera. No shader changes. A change of mask uploads the lights again, not the environment.
- **A model can replace the ambient of the world with a colour.** It covers the flat colour, its intensity and the diffuse light of the environment cube, not the reflections. It is three constants set at the draw and put back for the next model, so it never uploads the lights again.
- **Shadow casting does not follow the layers.** A model that the shadow light does not reach receives no shadow from it, and still casts one as `cast_shadows` says.
- **A component property comes complete**: read, copied, saved and shown in the inspector in the same task, because the inspector shows any public property by itself while the file is written key by key.
- **Additive keys**, `lighting_layers` and `ambient_override`, written only when they differ from the default. The light structs built by code without a mask are on the default layer.

Rejected:

- A light of type "Ambient" filtered by the layers: no engine above does it, and it needs a rule for several of them.
- Testing the mask in the shaders: every pixel pays, and the cap of 8 per view stays.
- Reusing the render groups (ADR-0436): an entity has one group, used to tint and to hide.

## Consequences

- Models side by side can have their own lights and ambient, set in the inspector. A world without these settings gives the same image and the same file.
- Each change of mask between two draws uploads the light constants again. The cost is to be measured by the chantier; draws are not sorted by mask.
- A model moved to layer 2 alone also loses the sun; it keeps it by staying on layer 1 as well.
- A world with more than 8 directional lights now computes the shadow map of a caster beyond the eighth, which was ignored before. Its image does not change.
- A view still has one shadow light. A model lit by its own directional light receives no shadow from it.
- Layers have no names, and do not filter reflections, probes or the sky.
