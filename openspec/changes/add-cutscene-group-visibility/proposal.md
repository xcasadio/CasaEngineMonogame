# Proposal

## Why

Une cutscene cache souvent tout un décor d'un coup, puis le rend. Unity le fait avec une piste d'activation sur l'objet racine dans la Timeline, Unreal avec la visibilité d'un calque ou d'un groupe d'acteurs. CasaEngine n'a que `SetVisible` sur une entité, et ce qu'elle change n'apparaît pas toujours sur la même image que le reste du pas.

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

### Faits vérifiés (`8741947ee`)

- `SetVisible` écrit `Entity.IsVisible` et n'attache rien à l'horloge de rendu du directeur (`CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:1059-1077`). Les gestes appellent `CutsceneDirector.AttachForRendering`.
- Une entité sans horloge change de visibilité à l'image du pas ; une entité attachée, une teinte et un élément d'effet changent un pas plus tard, avec les poses (ADR-0378, ADR-0436). À 15 pas par seconde, un décor caché par `SetVisible` disparaît 67 ms avant l'effet qui le remplace.
- `RenderGroupSystem.GetGroup` donne le groupe d'une entité : le marqueur le plus proche, sur elle puis sur ses parents.
- `Entity.Draw`, `Entity.SubmitShadowCasters` et `WorldLightCollector` quittent le sous-arbre d'une entité cachée.
- Aucun échantillon ni démo du dépôt ne joue `SetVisible` sur un directeur muni d'une horloge de rendu.

## What Changes

- **Même image** : `SetVisible` sur une entité attache sa visibilité, et elle seule, à l'horloge de rendu du directeur.
- **Même règle partout** : `ShowSprite` et `HideSprite` attachent la visibilité de leur entité, `FadeEntity` l'opacité et le mélange de son maillage, et rien d'autre.
- **Groupe** : `SetVisible` accepte `group` à la place de `entity`. Le groupe entier est caché, membres présents ou à venir, sans écrire `IsVisible`.
- **Code de jeu** : `RenderGroupSystem.Hide` et `Show`, avec une poignée.
- **Éditeur** : champ `group`, résumé, ligne « Render groups » de la timeline, document en lecture seule.

Un fichier existant se lit, se joue et s'enregistre à l'identique. Un moteur plus ancien refuse `SetVisible` avec `group` seul : la clé `entity` lui manque.

### Hors périmètre

- Cacher un groupe depuis un élément de `.vfx`.
- Un fondu de tout un groupe.
- `PlayVideoSprite` et `StartVideoSprite` : un film suit son propre temps, avec son son.
- L'image, la couleur et le mélange d'un sprite déjà visible, qu'un sprite ne garde pas par pas.

## Capabilities

### New Capabilities

- `render-group-visibility` : masquage d'un groupe par une source, combinaison, dessin au pas.

### Modified Capabilities

- `cutscene-actions` : `SetVisible` sur une entité ou un groupe ; `ShowSprite`, `HideSprite` et `FadeEntity` dessinés avec leur pas.

## Impact

- **Runtime** : `CasaEngine/Framework/Scene/RenderGroups/`, `Entity.cs`, `WorldLightCollector.cs`, trois lecteurs de la visibilité dessinée, `CasaEngine/Framework/Cutscenes/`, `EffectElementRenderState.cs`.
- **Éditeur** : `CasaEngine.EditorServices/Cutscenes/`.
- Aucune dépendance, aucun format en version nouvelle.

## Documentation Impact

- **Engine** : `cutscene_commandes_sequentielles_async_coroutine.md`, `render-groups.md`, `render-interpolation.md`.
- **Editor** : `docs/editor/cutscene-editor.md`.
- **ADR** : ADR-0463, `Proposed`, et l'index.
- **Tutorials**, **Architecture**, **Screenshots** : aucun.
