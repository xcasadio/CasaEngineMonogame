# Proposal

## Why

Un jeu couvre souvent l'écran d'un voile : un éclair additif, une suite d'éclairs, un voile coloré tenu pendant une action, un fondu au noir sous l'interface. Unity le fait avec des images plein écran ou des volumes animés par une Timeline, Unreal avec la piste de fondu du Sequencer, Godot avec des `ColorRect` animés. Plusieurs voiles peuvent s'y superposer.

CasaEngine a un seul voile d'écran à la fois. De plus, une cutscene dont le jeu avance l'horloge ne peut pas jouer de fondu du tout.

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

### Faits vérifiés (`b59012862`)

- `CutsceneDirector.GetWorldTimeReason` refuse `FadeScreen` sur une horloge avancée par le jeu : le service avance la rampe aux mises à jour du monde.
- `FadeScreen` porte déjà les couleurs, la durée en secondes, le mélange, la couche, l'ordre, le balayage et l'image de dégradé (ADR-0340, ADR-0343, ADR-0391). Il ne manque donc que l'horloge du jeu.
- `ScreenEffectService` garde un seul état de voile (`CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs`). `ScreenEffectComponent` le dessine comme quad du monde, couche d'écran ou couche après l'interface.
- Le service et son composant sont uniques pour le jeu et dessinent sur `ViewManager.ActiveView`. Un voile d'effet a donc besoin de son monde.
- `SpriteBlendMode` additif et soustractif sont Un/Un : ils ignorent l'alpha (`SpriteBlendMode.cs:25-39`).
- `RenderView.RegisterScreenLayer` ne garantit pas l'ordre de deux couches de même rang et le signale (`RenderView.cs:295-325`).
- `ICutsceneEffectHost.ScreenEffects` donne déjà un service séparé à un aperçu.
- La branche `chantier/screen-fade-game-clock` (`9c5385f0b`) contient neuf commits sur `0dbbce38d`, 473 commits en arrière. Elle traite aussi `FadeScreenFrames`, supprimée depuis (ADR-0392). Son ADR y porte le numéro 0361, pris ici par une autre décision.

### Reprise de la branche en pause : réécriture

La branche n'est pas fusionnée. Une fusion ramènerait une action supprimée, un ADR au mauvais numéro et un code écrit contre un service dont la rampe a changé. On reporte, à la main et par tâches :

- repris : la pose d'un voile à une avancée donnée (`PoseFade`), le fondu tenu par le directeur (`CutsceneSteppedScreenFade`), la pose de la cible par `RaiseEnded` et le contrat de pas ;
- repris et réécrits en secondes : les tests de `ManualClockScreenFadeTests` et de `ScreenEffectServicePoseTests` ;
- ajouté : la forme explicite avec `sort_order`, et l'image de dégradé ;
- abandonné : tout ce qui touche `FadeScreenFrames`, dont le commit `5e1c54435`.

La branche reste en place, intacte. Ce changement réalise la tâche T5.1 de `docs/tasks/cutscene-seconds-tasks.md`.

## What Changes

- **`FadeScreen` sur une horloge avancée par le jeu** : accepté sous toutes ses formes, posé aux pas du directeur.
- **Plusieurs voiles** : `ScreenEffectService` tient, en plus de son voile principal, des voiles indépendants, chacun dessiné dans toutes les vues de son monde et dans aucune autre.
- **Élément `screen_veil` du `.vfx`** : pistes de couleur et d'opacité, avec mélange, couche et ordre. Une suite d'éclairs ou un voile tenu sont des clés.
- **Éditeur** : édition, timeline, annulation, enregistrement et aperçu de l'élément.
- **Démo, documentation et ADR-0434** (`Proposed`).

Aucun changement incompatible : le voile principal, son API et `FadeScreen` gardent leur comportement sur l'horloge du monde.

### Hors périmètre

- Une image de l'écran redessinée avec un décalage, ou capturée.
- Un voile limité à une partie du monde.
- Une image de dégradé sur un `screen_veil` : aucun besoin ne la demande, et `FadeScreen` l'a déjà.
- Une nouvelle action de cutscene : `PlayEffect` joue un effet qui porte des voiles.
- Les autres actions refusées sur une horloge avancée par le jeu.

## Capabilities

### New Capabilities

- `screen-veils` : fondu au pas de l'horloge du jeu, voiles multiples, élément `screen_veil`.

### Modified Capabilities

Aucune : l'exigence « Actions d'écran et de monde » de `cutscene-actions` reste vraie telle quelle.

## Impact

- **Runtime** : `CasaEngine/Framework/Rendering/ScreenEffects/`, `CasaEngine/Framework/Application/Components/ScreenEffectComponent.cs`, `CutsceneDirector.cs`, `CutsceneActionCoroutineFactory.cs`, nouveau `CutsceneSteppedScreenFade.cs`.
- **Effets** : les mêmes fichiers `.vfx` que `add-render-group-tint`, à la même version de format.
- **Éditeur** : `CutsceneScreenFadeOverlay.cs`, `VisualEffectPreviewViewport.cs`, `VisualEffectAssetInspectorPanel.cs`, `CasaEngine.EditorServices/Effects/`.
- **Tests** : `CasaEngine.Tests/Cutscenes/`, `CasaEngine.Tests/Rendering/`, tests des effets et de l'éditeur.
- Aucune nouvelle dépendance.

## Documentation Impact

- **Engine** : `docs/engine/screen-effects.md`, `visual-effects.md`, `cutscenes.md`, `cutscene_commandes_sequentielles_async_coroutine.md`, `backdrop-layers-and-screen-effects.md`.
- **Editor** : `docs/editor/cutscene-editor.md` si l'aperçu y est décrit ; la section de l'éditeur de `docs/engine/visual-effects.md`.
- **Architecture** : `docs/architecture/backdrop-layers-and-screen-effects.md`.
- **Tutorials** : aucun ; les pages moteur portent les exemples.
- **ADR** : ADR-0434, `Proposed`, et l'index. Il complète ADR-0304 P4.
- **Screenshots** : la démo avec deux voiles sous l'interface.
- **Examples** : l'éclair de `CutsceneManualClockDemo`, la démo « Screen veils ».
- **Documentation validation** : `python -I Tools/check_docs.py --strict` ; lignes S18 et S22 de `docs/documentation-coverage.md`.
