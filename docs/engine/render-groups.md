# Render groups

> **Status:** Implemented
> **Verified against:** `f883a1e5e`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** A marker names the render group of the models of an entity and of the entities under it; an effect, a cutscene or game code tints the whole group with a colour and an amount, a cutscene or game code hides it, and the tint or the hide leaves with the source that gave it.
> **Code:** `CasaEngine/Framework/Scene/Entities/Components/RenderGroupComponent.cs`, `CasaEngine/Framework/Scene/RenderGroups/` (`RenderGroupSystem`, `RenderGroupTint`, `RenderGroupHide`), `CasaEngine/Content/Shaders/GroupTint.fxh`, `CasaEngine/Framework/Cutscenes/TintGroupCutsceneActionData.cs`, `CasaEngine/Framework/Effects/VisualEffectElements.cs` (`VisualEffectGroupTintElement`), `CasaEngine.Demos/Demos/RenderGroupTintDemo.cs`

Decision: [ADR-0436](../decisions/0436-render-groups-carry-a-tint.md). Use it to darken or colour a whole scenery during an action while the characters, the effects and the interface keep their colours.

## Use

Put a **Render Group** component on the root entity of the scenery and name its group:

```json
{ "type": "RenderGroupComponent", "group": "scenery" }
```

- The marker covers the static and skinned models of its entity and of all the entities under it. The nearest marker wins.
- A marker with an empty name takes its entity, and what is under it, out of the group of its parents.
- An entity belongs to one group. Several entities of a world can name the same group.
- Names are compared exactly. A tint on a group that no entity names gives one warning; the play goes on.

Then tint the group from one of three sources.

**A cutscene**, with [`TintGroup`](cutscene_commandes_sequentielles_async_coroutine.md#tintgroup-adr-0436):

```json
{ "type": "TintGroup", "group": "scenery", "color": [ 0.02, 0.03, 0.12 ], "amount": 0.85, "seconds": 1, "interpolation": "ease" }
```

**A visual effect**, with a [`group_tint`](visual-effects.md#group-tint) element, whose colour and amount are two tracks.

**Game code**, with a handle:

```csharp
RenderGroupSystem groups = world.RuntimeSystems.RenderGroups;
RenderGroupTintHandle tint = groups.AddTint("scenery", new Vector3(0.02f, 0.03f, 0.12f), 0.5f);
groups.SetTint(tint, new Vector3(0.02f, 0.03f, 0.12f), 0.85f);
// ...
groups.RemoveTint(tint);
```

## Hide a group

[ADR-0463](../decisions/0463-a-cutscene-hides-a-render-group-and-shows-it-with-its-step.md). Use it to take a whole scenery away during an action. A cutscene does it with [`SetVisible`](cutscene_commandes_sequentielles_async_coroutine.md#presence-of-an-entity-adr-0346):

```json
{ "type": "SetVisible", "group": "scenery", "visible": false }
```

Game code does it with a handle:

```csharp
RenderGroupHideHandle hide = world.RuntimeSystems.RenderGroups.Hide("scenery");
// ...
world.RuntimeSystems.RenderGroups.Show(hide);
```

- An entity is drawn when it is visible (`Entity.IsVisible`, its parents included) and its group is not hidden. Nothing is written on the members: one that the game hides, before or meanwhile, stays hidden when the group comes back.
- The group of an entity is read when it is drawn: an entity that enters the group meanwhile is hidden, one that leaves it is drawn.
- The hide covers everything the entity draws (sprites, particles and films included), its shadows and its lights. Its logic, its animations, its physics and its sounds go on.
- A child that a marker puts in another group, or in none, is still drawn. Give an empty marker to a light that must stay on.
- A group is hidden while one source hides it. `Show` ends one hide and no other.
- `IsVisibleInHierarchy` and `OnVisibilityChanged` do not tell about a hidden group. An editing view that draws hidden entities draws it too, and the picking, the icons and the entity list of the editor ignore it.
- An interface attached to an entity of the world does not follow the group, as it does not follow `IsVisible`.
- With a render clock, the group leaves and comes back with the poses of the same step.

## Rules

- **Law.** The colour of a texel is `texel x lerp(modulation, colour, amount)`, in display colours, before the decoding of the linear pipeline: the rule of the base tint of a skinned mesh ([ADR-0296](../decisions/0296-per-component-base-colour-tint-for-skinned-meshes.md)). The modulation is the tint of an unlit material, the vertex colour of a lit one (1 without vertex colours), the base colour factor of a PBR one. A skinned mesh takes the tint of its group after its own.
- **An amount of 1 is not a flat colour.** It gives `texel x colour`: the texture stays visible unless the colour is black. On a `LitForward` material it gives `texel x colour x DiffuseColor`: `DiffuseColor` is a factor of the light, which the tint does not change.
- **Added light stays.** Specular highlights, emission and reflections are added after the tint and are not tinted: a shiny object keeps its highlight on a black target. The reflectance of a PBR metal is its base colour, so its highlight takes the tint with it.
- **Several tints on a group** apply one after the other, in the order in which they were added. Removing one gives back the picture without it, exactly. Nothing is saved nor written in a material.
- **Render time.** A tint that belongs to a director with a render clock is drawn by step, with the bodies of the same step ([ADR-0378](../decisions/0378-visual-effects-drawn-at-the-render-time-of-their-clock.md)). A normal end leaves after its last step was drawn; a stop, a failure, a replacement or `World.Clear` leaves at once.
- **Cost.** A world without a tint pays one test per model. A tinted group keeps its instanced batches: the tint is part of their key. Nothing is allocated per frame.

## Limits

- Sprites, tiles, particles, trails, the models drawn by an effect, the sky, the lights, the interface and videos are not tinted.
- A project shader (`.fx` of a project) that does not declare the `GroupTint` constant is drawn untinted, with one note that names the material. To take the tint, include `GroupTint.fxh` and apply it to the modulation.
- An effect played on a director without a render clock shows its tint one step before the interpolated bodies, as its other values.

## Demo and tests

- "Render group tint" (see [demos-check-notes.md](demos-check-notes.md#render-group-tint)): one marker on the root of a scenery, a lamp taken out of it, a character that is not in it.
- Tests: `RenderGroupComponentTests`, `RenderGroupSystemTests`, `RenderGroupHideTests`, `RenderGroupTintGpuTests`, `VisualEffectGroupTintTests`, `VisualEffectGroupTintFormatTests`, `TintGroupCutsceneActionTests`, `TintGroupEditingTests`.
