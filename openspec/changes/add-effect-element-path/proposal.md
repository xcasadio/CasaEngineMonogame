# Proposal

## Why

Un projectile, une orbe ou une charge d'énergie va d'un point à un autre : de la main du lanceur à sa cible, ou au centre d'un groupe. Une ancre d'effet n'a qu'une source, et la piste `position` est en mètres fixes (`VisualEffectRuntime.ApplyPosition`, ADR-0396) : elle ne peut pas dire « à la moitié du chemin », ni suivre une cible qui bouge. Le jeu devrait donc calculer la trajectoire lui-même et déplacer une entité.

Équivalents modernes : un nœud qui suit un chemin par une part de 0 à 1 et s'oriente le long de lui ([PathFollow3D](https://docs.godotengine.org/en/stable/classes/class_pathfollow3d.html) de Godot, `progress_ratio` et `rotation_mode`) ; un projectile vers une cible, un faisceau entre deux acteurs dans Unreal.

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## What Changes

- **`end_anchor`** d'un `mesh` ou d'un `particles` : une seconde ancre complète, à côté d'`anchor`. L'élément va de la première à la seconde.
- **Piste `path_progress`** : la part du chemin, 0 au départ et 1 à l'arrivée. Sans elle, l'avance est linéaire sur la vie de l'élément.
- **`path`**, facultatif : `speed` (vitesse constante, à la place de la piste), `at_arrival` (`hold` ou `end`), `arc`, `wave`, `orient`.
- Clés de la version 12.
- Éditeur : la seconde ancre, le trajet et sa piste ; une seconde entité d'aperçu pour voir le chemin.

### Faits vérifiés

- Une ancre sait déjà lire une entité, un os, un point d'attache, une position fixe ou **le centre de plusieurs entités** (`targets`), avec `follow` vrai ou faux (`VisualEffectElements.cs`, `EffectAnchorData`).
- Rien n'empêche deux ancres de viser deux os d'une même entité : chacune résout sa source seule (`VisualEffectRuntime.BuildAnchor`, `:860`).
- L'aperçu lie tous les rôles à une seule entité (`docs/engine/visual-effects.md`, « Preview ») : départ et arrivée y seraient confondus.

### Hors périmètre

- Un chemin à plusieurs points, une spline dessinée dans l'éditeur, l'évitement d'obstacles.
- Un impact déclenché par l'arrivée : la durée est connue des données, ou l'élément s'arrête seul (`at_arrival: end`).
- Un trait ou un arc électrique tendu entre deux points : l'élément `beam` du chantier des particules.
- Un ruban derrière l'élément : le `trail` de ce même chantier, qui suit un élément.

## Coordination

- **`end_anchor` est la clé commune de toute seconde ancre d'un élément.** L'élément `beam` du chantier des particules la reprend, avec le même lecteur, la même validation et le même groupe d'inspecteur. Elle est livrée par la première tâche de ce changement.
- Fichiers partagés : ceux que cite `add-effect-mesh-background-layer`.

## Capabilities

### New Capabilities

- `effect-element-path` : trajet d'un élément entre deux ancres.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : un nouveau `EffectPath.cs`, `VisualEffectElements.cs`, `VisualEffectRuntime.cs`, `VisualEffectValidator.cs`, `VisualEffectAssetJsonSerializer.cs`.
- **Éditeur** : `VisualEffectAssetEditing.cs`, `VisualEffectAssetInspectorPanel.cs`, `VisualEffectTimelineProjection.cs`, `VisualEffectPreviewPlayback.cs`, `VisualEffectPreviewViewport.cs`.
- **Tests** : `CasaEngine.Tests/Effects/`, `CasaEngine.Tests/EditorServices/Effects/`.

## Documentation Impact

- **Engine** : `docs/engine/visual-effects.md` (seconde ancre, trajet, limites).
- **Editor** : la rubrique « Editor » du même document (seconde entité d'aperçu).
- **Architecture** : aucun changement.
- **Tutorials** : aucun changement.
- **ADR** : [ADR-0411](../../../docs/decisions/0411-effect-elements-travel-between-two-anchors.md), `Proposed`.
- **Screenshots** : une capture du sample.
- **Examples** : `Projects/SkinnedAnimationSample/Effects/AnchorPath.vfx`.
- **Documentation validation** : `docs/documentation-coverage.md` et les contrôles de `Tools/check_docs.py`.
