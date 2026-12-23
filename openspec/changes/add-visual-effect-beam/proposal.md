# Proposal

## Why

Aucun élément de `.vfx` ne relie deux points. Un arc électrique entre deux mains, un éclair vers une cible ou un rayon tendu demandent aujourd'hui du code de jeu, ou un maillage étiré qui ne suit pas ses deux bouts.

Équivalent moderne : le faisceau de Niagara, un Ribbon Renderer dont le module `Beam Emitter Setup` donne le début et la fin, et dont la documentation fait un éclair ([How to Create a Beam Effect](https://dev.epicgames.com/documentation/unreal-engine/how-to-create-a-beam-effect-in-niagara-for-unreal-engine)).

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## What Changes

- **Un nouvel élément `beam`** de `.vfx` : un ruban entre deux ancres, avec largeur et couleur le long du faisceau, texture et mélange.
- **Un écart latéral aléatoire** de ses points intérieurs, tiré de nouveau à intervalle régulier : l'arc électrique. Sans écart, c'est un rayon droit.
- **Des branches** facultatives, qui partent du faisceau.
- **Format** : la nouvelle version de `.vfx` partagée avec les rubans de ce chantier.
- **Éditeur** : ajout, réglages, annulation, sauvegarde et aperçu.
- **Démonstration** : un arc entre les deux mains d'un personnage et un éclair vers un autre, dans `EffectAssetDemo`.

### Faits vérifiés

- Les types d'élément sont `mesh`, `particles`, `bound_meshes` et `trail` (`VisualEffectElements.cs`, ADR-0380).
- Un élément a une seule ancre aujourd'hui (`VisualEffectElements.cs`).
- Le faisceau peut réutiliser la géométrie, la gigue rejouable et le paquet à plusieurs quads d'`add-particle-ribbons-and-stretch`.

### Hors périmètre

- Un faisceau qui s'arrête sur un obstacle, ou qui éclaire la scène.
- Plus d'un niveau de branches.

## Coordination

Le chantier des éléments d'effet ajoute un trajet entre deux ancres. La seconde ancre du faisceau doit s'écrire comme la sienne. Recommandation : il fusionne en premier, ce changement reprend son nom de clé et son lecteur. Sinon, la clé proposée est `end_anchor`.

## Capabilities

### New Capabilities

- `visual-effect-beams` : élément qui relie deux points.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `VisualEffectElements.cs`, `VisualEffectAsset.cs`, `VisualEffectRuntime.cs`, `VisualEffectValidator.cs`, `VisualEffectAssetJsonSerializer.cs`, `EffectElementRenderState.cs`, un nouveau composant de faisceau.
- **Éditeur** : `VisualEffectAssetInspectorPanel.cs`, `VisualEffectAssetEditing.cs`.
- **Tests** : `CasaEngine.Tests/Effects/`.

## Documentation Impact

- **Engine** : `docs/engine/visual-effects.md`.
- **Editor** : les rubriques d'éditeur de `docs/engine/visual-effects.md`.
- **Architecture** : aucun changement.
- **Tutorials** : aucun changement.
- **ADR** : [ADR-0416](../../../docs/decisions/0416-visual-effect-beam-element.md), `Proposed`.
- **Screenshots** : arc avec branches, rayon droit.
- **Examples** : `EffectAssetDemo`, `Projects/SkinnedAnimationSample/Effects`.
- **Documentation validation** : `docs/documentation-coverage.md` et les contrôles de `Tools/check-docs.sh`.
