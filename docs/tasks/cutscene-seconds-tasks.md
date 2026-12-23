# Plan agent IA — Cutscenes en secondes : suppression de `WaitFrames` et `FadeScreenFrames`, format version 2

« **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay. »

Plan du chantier demandé par l'auteur le 2026-12-23 : « il faut supprimer WaitFrames, FadeScreenFrames. Les séquences fonctionnent en terme de temps et non en nombre de frame comme dans les moteurs modernes. »
Les décisions D1 à D3 ci-dessous viennent des réponses de l'auteur du 2026-12-23 : **ce plan les applique, il ne les rediscute pas**. Les décisions D4 et suivantes sont proposées : elles reprennent les recommandations des points ouverts et ne valent qu'une fois le plan approuvé.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Plus aucune durée de cutscene n'est comptée en images (frames) : toute durée de séquence est en secondes, comme dans Unity Timeline, Unreal Sequencer et Godot AnimationPlayer. Le chantier :

- supprime les actions `WaitFrames` et `FadeScreenFrames`, leurs classes, leur lecture, leur validation, leur exécution et leurs lignes d'éditeur, ainsi que les deux surcharges `ScreenEffectService.StartFadeFrames` (étape 3 d'ADR-0341) ;
- passe le format `.cutscene` en **version 2** ; un fichier en version 1 est mis à niveau au chargement (runtime et éditeur), les images converties en secondes à une cadence déclarée ; l'éditeur réécrit le fichier en version 2 à la sauvegarde ;
- garantit qu'un directeur piloté par le jeu (ADR-0304) garde exactement le nombre de pas qu'avait l'action en images, sans dérive ;
- met en secondes la timeline et les lignes de l'éditeur (les images ne restent qu'en unité d'affichage et d'aimantation) ;
- met à jour validateur, tests, samples, documentation et ADR ; recette sur captures ; vérification indépendante ;
- fixe l'ordre de fusion avec `chantier/screen-fade-game-clock` (ADR-0361) et `chantier/screen-effect-belowui-coverage` (ADR-0364).

## État vérifié du dépôt (2026-12-23)

Bases lues :

- `main` local du moteur = `0dbbce38d` (base de la branche `chantier/cutscene-seconds` créée pour ce plan, worktree `D:/development/repo/CasaEngineMonogame-cutscene-seconds`).
- `origin/main` du moteur = `77bbb39fd` (lu par `git show origin/main:<chemin>`). Il contient déjà **ADR-0340** (forme explicite de `FadeScreen` : `from`, `to`, `layer`, volet ; démarrage de la rampe dans la mise à jour où l'action est atteinte) et **ADR-0341** (étapes 1 et 2 : `[Obsolete]`, avertissement du validateur, actions retirées du menu d'ajout, démos et samples migrés ; étape 3, la suppression, en attente). Une intégration d'`origin/main` dans le `main` local est en cours chez le coordinateur : les numéros des ADR locales au-delà de 0344 vont changer. **Les références `fichier:ligne` ci-dessous valent pour `origin/main` `77bbb39fd` sauf mention `(local 0dbbce38d)` ; T0.1 les revérifie sur la base intégrée.**
- Arbre de travail propre ; aucun changement préexistant de l'auteur.

Faits :

- `CutsceneAsset.CurrentVersion = 1` (`CasaEngine/Framework/Cutscenes/CutsceneAsset.cs:9`). Le chargeur accepte `0 < version <= CurrentVersion` et refuse une version plus récente (`CutsceneAssetJsonSerializer.cs:44-50`, `CanMigrate`) ; aucune mise à niveau n'existe : il ne fait que réécrire `asset.Version = CurrentVersion`.
- Un fichier v1 ne déclare aucune cadence. ADR-0088 définit une image comme une mise à jour du jeu ; sur un directeur piloté par le jeu, `WaitFrames` compte des pas du directeur (ADR-0304 D3). La cadence voulue dépend donc du directeur qui joue le fichier, inconnu au chargement : c'est pourquoi ADR-0341 P18 refusait tout convertisseur automatique. La réponse (2) de l'auteur du 2026-12-23 remplace ce point : mise à niveau au chargement à une cadence déclarée.
- Cadence de référence existante : 60. `CutsceneTimelineProjection.FramesPerSecond = 60.0` (`CasaEngine.EditorServices/Cutscenes/CutsceneTimelineProjection.cs:12`) convertit déjà les images en secondes dans la timeline (éléments marqués « estimés ») ; la relecture par pas de l'aperçu avance de 1/60 s (`CutscenePreviewTransport.cs:15`) ; `DisplayRateSettings.DefaultFixedStepsPerSecond = 60d` est le pas fixe par défaut d'un projet (`CasaEngine/Framework/Application/DisplayRateSettings.cs:10`, `ProjectSettings.FixedStepsPerSecond`).
- Pas d'un directeur piloté par le jeu : `StepsFor(seconds) = max(1, ceil(seconds × rate − 0,001))` (`CutsceneDirector.cs:75-79`, ADR-0304 P2) ; le temps de la partie est `PlayElapsedFrames / StepsPerSecond`, calculé depuis le compte et jamais accumulé (`CutsceneDirector.cs:717`). Une attente en secondes y devient `WaitForFrames(StepsFor(s))` ; un geste interpole par pas écoulés sur pas totaux (`CutsceneActionCoroutineFactory.cs`, `WaitFor` et `GestureProgress`, local 0dbbce38d `:1163-1173`).
- Les durées sont lues en `float` (`GetSingle`, `CutsceneAssetJsonSerializer.cs:534-629`). Pour N/R stocké en `float`, l'erreur relative est d'environ 6×10⁻⁸ : `ceil(N + δ − 0,001)` vaut N tant que N × 6×10⁻⁸ < 0,001, soit N < environ 16 700 pas (calcul, à confirmer par le test de T0.2) ; au-delà, un pas de plus est possible.
- Directeur du monde : `Wait` passe par `WaitForSeconds`, qui soustrait le delta en `float` avec une tolérance de 10⁻⁶ s (`CasaEngine/Framework/Scripting/Coroutines/WaitForSeconds.cs`) ; la rampe en secondes de `ScreenEffectService` accumule `_fadeElapsed` en `float` (`ScreenEffectService.cs:463`). Une durée de N/60 s sur un monde à pas fixe de 1/60 s peut donc finir une mise à jour plus tard ou plus tôt que N images quand N est grand (non mesuré : T0.2 le caractérise).
- `FadeScreen` forme explicite (ADR-0340) : mêmes clés que `FadeScreenFrames` (`from`, `to`, `layer`, `blend_mode`, `wipe_edge`, `wipe_from`, `wipe_to`) plus `duration_seconds` et le masque d'ADR-0343 ; refusée sur un directeur piloté par le jeu (ADR-0340, `CutsceneDirector.GetWorldTimeReason`). La forme couleur seule (`r`, `g`, `b`) démarre une mise à jour plus tard (ADR-0340 P2).
- Le contrôle de fidélité de l'éditeur compare le JSON du fichier à celui qu'écrirait une sauvegarde (`CasaEngine.EditorServices/Cutscenes/CutsceneLoadFidelity.cs`, ADR-0134) : sans adaptation, une mise à niveau apparaîtrait comme une perte.
- Branches liées : `chantier/screen-fade-game-clock` (9 commits sur `0dbbce38d`, ADR-0361 `Proposed`, non fusionnée) pose `FadeScreen` et `FadeScreenFrames` pas à pas sur un directeur piloté par le jeu ; `chantier/screen-effect-belowui-coverage` (2 commits de plan sur `0dbbce38d`, ADR-0364) prévoit dans sa démo des effets « posés par `SetOverlay` ou `StartFadeFrames` à 0 image » (T0.1 de son plan).

## Inventaire des durées comptées en images

Commandes : `rg -n "WaitFrames|FadeScreenFrames|StartFadeFrames|FramesPerSecond|CutsceneDurationUnit.Frames|\"frames\""` sur les sources (`git grep` sur `origin/main`) ; `rg -n -o '"[a-z_]*(frame|step|tick)[a-z_]*"'` sur les sérialiseurs ; lecture de chaque occurrence. Colonne « Sort » : **Supprimé**, **Converti** (devient des secondes), **Gardé** (affichage, aimantation, diagnostic ou mécanisme interne, avec la raison), **Hors périmètre** (pas une durée de séquence).

### A. Runtime des cutscenes (`CasaEngine/Framework/Cutscenes/`)

| # | Emplacement | Ce qui compte en images | Sort |
|---|---|---|---|
| A1 | `WaitFramesCutsceneActionData.cs:8-10` | classe de l'action, `Frames` (`int?`) | Supprimé (T1.3) |
| A2 | `FadeScreenFramesCutsceneActionData.cs:14-16` | classe de l'action, `Frames` et le volet | Supprimé (T1.3) |
| A3 | `CutsceneActionTypes.cs:16-17` | constantes `WaitFrames`, `FadeScreenFrames` | Supprimé (T1.3) |
| A4 | `Serialization/CutsceneAssetJsonSerializer.cs:191-213` (écriture), `:562-563` (aiguillage), `:717-726` (`LoadWaitFrames`, `LoadFadeScreenFrames`), `:981` (`ReadFrames`, clé `frames`) | écriture et lecture de `frames` | Supprimé ; la lecture v1 passe par la mise à niveau (T1.1) |
| A5 | `CutsceneActionCoroutineFactory.cs:198-240` | `WaitForFrames(frames)`, `StartFadeFrames`, attente de `frames` | Supprimé (T1.3) |
| A6 | `CutsceneValidator.cs:161-175`, `:503` (`DeprecatedFramesMessage`), `:511` (`ValidateFrames`), `:628-630` (`ValidateWipe` de `FadeScreenFrames`) | validation de `frames`, avertissement d'ADR-0341 | Supprimé ; un type inconnu porte le message de migration (T1.3) |
| A7 | `CutsceneDirector.cs:570` | raison de refus de `FadeScreenFrames` sur un directeur piloté | Supprimé (T1.3) |
| A8 | `CutsceneDirector.cs:183` `PlayElapsedFrames` ; `CutsceneActionNotification.cs:6-20` et `CutsceneEventNotification.cs:6-28` `ElapsedFrames` (local 0dbbce38d) | compteur de mises à jour ou de pas | Gardé : diagnostic, comme `Time.frameCount` (ADR-0341 P16) ; base exacte du temps d'un directeur piloté |
| A9 | `CutsceneDirector.StepsFor` (`:75-79`) | secondes → pas, tolérance 0,001 pas | Gardé, tolérance étendue à la précision du `float` stocké (T1.4, O3) |
| A10 | `CasaEngine/Framework/Scripting/Coroutines/WaitForFrames.cs` | instruction qui attend N mises à jour | Gardé : mécanisme d'une attente exacte en pas (ADR-0341 P16) ; plus aucune donnée ne l'atteint directement |
| A11 | `CutsceneAsset.cs:9` `CurrentVersion = 1` | version du format | Converti : 2 (T1.1) |

### B. Effets d'écran

| # | Emplacement | Ce qui compte en images | Sort |
|---|---|---|---|
| B1 | `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs:378-441` | `StartFadeFrames` (deux surcharges, `[Obsolete]` d'ADR-0341) | Supprimé (T1.3) |
| B2 | `ScreenEffectService.cs:32-33`, `:341`, `:440-441`, `:454-459` | `_fadeFrameCount`, `_fadeFrameStep`, branche image d'`Update` | Supprimé (T1.3) |
| B3 | `ScreenEffectService.cs:463` | rampe en secondes accumulée en `float` | Converti en accumulation `double` si O4 est approuvé (T1.5) |
| B4 | `ScreenEffectService.cs:65`, `:84`, `:445`, commentaires XML qui citent `StartFadeFrames` | documentation du code | Mis à jour (T1.3) |

### C. Éditeur (`CasaEngine.EditorServices/Cutscenes/`, `CasaEngine.Editor/`)

| # | Emplacement | Ce qui compte en images | Sort |
|---|---|---|---|
| C1 | `CutsceneActionCatalog.cs:65-72`, `:92-93` | création des deux actions (non proposées au menu, encore créables) | Supprimé (T2.1) |
| C2 | `CutsceneActionDuration.cs:14` (`CutsceneDurationUnit.Frames`), `:20`, `:70-73` (clé `frames`), `:100-112` (`AlignToFrames`), `:241` (valeur `int` d'images) | durée déclarée en images | Supprimé ; toute durée déclarée est en secondes, alignée sur la cadence d'aimantation (T2.1) |
| C3 | `CutsceneActionPropertyEditor.cs:73-74`, `:177-191` | lignes `frames`, `from`, `to`, `layer`, `blend_mode`, volet de `FadeScreenFrames` ; ligne `frames` de `WaitFrames` | Supprimé (T2.1) |
| C4 | `CutsceneActionSummary.cs:21`, `:38` | résumé « N frames » | Supprimé (T2.1) |
| C5 | `CutsceneReadOnlyDocumentBuilder.cs:104-108`, `:262` | propriété `frames` de la vue en lecture seule | Supprimé (T2.1) |
| C6 | `CutsceneTimelineProjection.cs:184`, `:200`, `:1078` (`FramesToSeconds`) | projection des images à 60 par seconde, éléments « estimés » | Supprimé (T2.1) |
| C7 | `CutsceneTimelineProjection.cs:12` `FramesPerSecond = 60.0` ; `CutscenePlacement.cs:64`, `:353` ; `CutsceneGroupEdit.cs:13`, `:50` ; `CutsceneActionDuration.cs:27` | cadence d'alignement des temps glissés | Gardé : cadence d'**aimantation et d'affichage** seulement ; doc XML réécrite (T2.1) ; pas de renommage d'API publique (AGENTS §9.8) |
| C8 | `CasaEngine.Editor/Controls/CutsceneTimelinePanel.cs:190`, `:734`, `:1119` ; `Controls/Cutscenes/CutsceneTimelineEditPolicy.cs:21-64` ; `CutsceneAssetInspectorPanel.cs:825` | aimantation et pas d'image de la timeline | Gardé (aimantation, affichage) ; vérifié par T2.3 |
| C9 | `CutscenePreviewTransport.cs:15` `StepSeconds = 1/60` ; `CutsceneAssetInspectorPanel.cs:1499` bouton « +1 frame » ; `EditorAutomationOptions.CutscenePreviewStepFrames` et `GameEditor.cs:10442-10484` (local 0dbbce38d) | pas de l'aperçu, en image d'affichage | Gardé : pas d'image d'affichage, comme les boutons d'image suivante de Timeline et de Sequencer |
| C10 | `CasaEngine.Editor/Controls/Timeline/TimelineTimeUnit.cs:6` `Frames`, `TimelineTickCalculator.cs:10` | unité d'affichage de la règle | Gardé (affichage) |
| C11 | Ouverture d'un `.cutscene` dans l'éditeur, `CutsceneLoadFidelity.cs`, `CutsceneSaveGuard.cs` | fidélité comparée au fichier brut | Converti : comparaison au JSON mis à niveau, avis de mise à niveau, sauvegarde en v2 (T2.2) |

### D. Démos, samples, tests

| # | Emplacement | Sort |
|---|---|---|
| D1 | `CasaEngine.Demos/Demos/CutsceneManualClockDemo.PlacementCut.cs:223`, `:235` (local 0dbbce38d : `WaitFrames` de `PlacementWaitSteps` et `PlacementHoldSteps`) | Converti : `Wait` de N / `StepsPerSecond` s, même nombre de pas (règle d'ADR-0341 étape 2) (T1.2) |
| D2 | `CasaEngine.Demos/Demos/CutsceneManualClockDemo.cs:375` (local 0dbbce38d : `WaitFrames` de `int.MaxValue`) | Déjà migré sur `origin/main` vers `WaitSignal` (ADR-0344) ; T0.1 vérifie le résultat de l'intégration |
| D3 | `Projects/TimedScreenSample/Cutscenes/first.cutscene`, `second.cutscene` | Déjà migrés en secondes sur `origin/main` ; réécrits en version 2 (T3.1) |
| D4 | Tous les `.cutscene` de `Projects/` et des démos | Réécrits en version 2 (T3.1) |
| D5 | Tests sur `origin/main` : `CasaEngine.Tests/Cutscenes/FrameCutsceneActionsTests.cs` (44 occurrences), `Rendering/ScreenEffects/ScreenEffectServiceTests.cs` (25), `EditorServices/Cutscenes/CutsceneActionDurationTests.cs` (10), `CutsceneActionCatalogTests.cs` (6), `CutsceneReadOnlyDocumentBuilderTests.cs` (5), `CutsceneActionPropertyMetadataTests.cs` (4), `Editor/CutsceneTimelinePanelTests.cs` (3), `Rendering/ScreenEffects/ScreenTransitionMaskTests.cs` (2), `CutsceneTimelineSnapTests.cs` (2), `CutsceneTimelineProjectionTests.cs` (2), `CutsceneActionPropertyEditorTests.cs` (2), `Editor/EditorAutomationOptionsTests.cs` (2), `Cutscenes/ManualClockCutsceneDirectorTests.cs` (2) | Convertis ou remplacés par des tests d'équivalence et de mise à niveau (T1.2, T1.3, T2.1) |
| D6 | Tests locaux (local 0dbbce38d), dont l'état après intégration est à relire en T0.1 : `CameraShotCutsceneActionTests`, `CutsceneEffectHostTests`, `ExitOnInputCutsceneActionTests`, `ManualClockCameraTrackTests`, `ManualClockParallelTests`, `ManualClockPlacementClipCutTests`, `ManualClockPlacementCutTests`, `ManualClockPlayClipTests`, `ManualClockRenderInterpolationTests`, `PlayClipStartPlaybackTests`, `ScreenAndWorldCutsceneActionsTests`, `Editor/CutsceneDocumentOperationsTests`, `CutscenePlacementCommandTests`, `CutscenePreviewEffectHostTests`, `SetCutsceneActionPropertyCommandTests`, `Effects/SkinnedMaterialRenderClockBaselineTests`, `ScreenEffects/ScreenEffectComponentSubmissionTests`, `Scene/WorldStartupCutsceneTests` | Convertis (T1.2) |

### E. Documentation

| # | Emplacement (`origin/main`) | Sort |
|---|---|---|
| E1 | `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md:54`, `:67`, `:214`, `:219`, `:294` | Lignes des deux actions retirées ; section version 2 et mise à niveau ajoutée ; renvoi de couleur (`:294`) vers `FadeScreen` |
| E2 | `docs/engine/screen-effects.md:65-83`, `:95`, `:113`, `:266`, `:310-320` | `StartFadeFrames` retiré ; la table de migration (`:310-320`) devient la description de la mise à niveau automatique |
| E3 | `docs/editor/cutscene-editor.md:28`, `:30`, `:109-110`, `:187`, `:190`, `:216`, `:280-281`, `:370`, `:415` | Actions retirées ; durées en secondes ; avis de mise à niveau ; `:415` (écart image entre lecture et recherche) réécrit |
| E4 | `docs/engine/data-driven-screens.md:355-390` | Exemples `WaitFrames` et `FadeScreenFrames` remplacés par `Wait` et `FadeScreen` explicite |
| E5 | `openspec/specs/cutscene-actions/spec.md:11`, `:103-115`, `:146-152` | Nombre de types d'action, exigences `WaitFrames` et `FadeScreenFrames` retirées, scénario de mise à niveau v1 ; selon les règles du dossier `openspec/` lues au lancement de T3.2 |
| E6 | `Projects/TimedScreenSample/README.md` | Version 2 |
| E7 | `docs/decisions/README.md` | Nouvelle ADR indexée ; ADR-0088, ADR-0172 et ADR-0341 restent inchangées (lecture seule), la nouvelle ADR dit ce qu'elle remplace |
| E8 | `docs/tasks/*.md` et `docs/audits/*.md` qui citent ces actions (historique) | Hors périmètre : plans et audits historiques non modifiés |

### F. Clés d'assets vérifiées, hors périmètre

| # | Emplacement | Pourquoi ce n'est pas une durée de séquence en images |
|---|---|---|
| F1 | `CasaEngine/Framework/Scene/Cameras/CameraTrackAsset.cs:187-230`, `:602-611` : `frame_rate` (`numerator`, `denominator`) et `keys[].frame` | Clés d'une courbe échantillonnée à une cadence **déclarée dans le fichier**, alignée sur les images de la vidéo qu'elle accompagne ; son temps est `frame × denominator / numerator` secondes, indépendant des mises à jour du jeu (O6) |
| F2 | `.vfx` (`VisualEffectAssetJsonSerializer.cs`) : `duration_seconds`, `start_seconds`, `end_seconds`, `segment_lifetime_seconds` ; `frames_per_second`, `start_frame`, `frames_per_page` du flipbook ; `step_start`, `step_min`, `step_max`, interpolation `step` | Durées déjà en secondes ; les « frames » du flipbook sont des cases d'image et leur cadence d'affichage ; `step_*` désignent une pose de début de pas, des rangs d'os, un mode d'interpolation |
| F3 | `.particle` (`ParticleEffectAssetJsonSerializer.cs:774-830`) : `frame_count`, `frames_per_second`, `random_start_frame`, `frame_over_lifetime` ; `step` d'une grille discrète | Cases de flipbook ; pas de grille d'échantillonnage |
| F4 | Animations 2D (`duration` en secondes), import Tiled (millisecondes), `.uiscreen` `duration_seconds`, `World.character_motion_fixed_step` (secondes) | Déjà en temps |
| F5 | `AnimatedSpriteComponent.SetLogicalTickRate` / `AdvanceLogicalTicks` | API d'horloge pilotée par le jeu, comme `CutsceneDirector.Step()` ; pas une donnée |
| F6 | Audio (`frames` = trames PCM), vidéo (`PositionFrames` = images de la vidéo), `RiggedModel`/`GltfRiggedModelReader` (échantillonnage interne d'animation) | Pas des durées de séquence |

**Taille de l'inventaire** : 11 entrées runtime (A), 4 effets d'écran (B), 11 éditeur (C), 6 démos, samples et lots de tests (D, 31 fichiers de test au total), 8 documents (E) ; 6 familles vérifiées hors périmètre (F). À supprimer ou convertir : 2 actions, 2 surcharges publiques, 1 unité de durée de l'éditeur, 1 version de format.

## Équivalent moderne

- **Unity Timeline** : clips et durées en secondes (`double`) ; `TimelineAsset.editorSettings.frameRate` sert seulement à l'affichage et à l'aimantation ; en mode `DirectorUpdateMode.Manual`, le jeu fait avancer le `PlayableDirector` en temps (https://docs.unity3d.com/ScriptReference/Playables.DirectorUpdateMode.Manual.html). Mise à niveau des assets : lus dans l'ancien format, réécrits à la sauvegarde (`FormerlySerializedAs`, réimport).
- **Unreal Sequencer** : temps sur une résolution de ticks, `DisplayRate` pour l'affichage et l'aimantation ; la version d'un package est lue (`FCustomVersion`) et l'asset est mis à niveau au chargement puis réécrit par une sauvegarde (ou le commandlet `ResavePackages`).
- **Godot AnimationPlayer** : longueur et clés en secondes ; `Animation.step` n'est qu'un pas d'aimantation de l'éditeur ; `advance(delta)` en mode manuel.
- **Conséquence pour ce plan** : la donnée est en secondes ; une cadence n'apparaît que pour l'affichage, l'aimantation, le pas d'un aperçu et le pas d'un directeur piloté par le jeu ; un ancien format est mis à niveau au chargement et réécrit par l'éditeur. Écart assumé : la cadence de la mise à niveau v1 est une constante documentée, car le fichier v1 ne la déclare pas (O1).

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | **Périmètre** (auteur, 2026-12-23) : toute action et toute clé comptée en images est inventoriée, puis remplacée par une durée en secondes ; l'inventaire ci-dessus est la liste. |
| D2 | **Migration** (auteur, 2026-12-23) : mise à niveau de version au chargement, comme Unity ou Unreal quand un format change ; le lecteur convertit les images en secondes à une cadence déclarée ; l'éditeur réécrit le fichier dans le nouveau format. Le convertisseur d'un jeu écrira directement des secondes (plan séparé, côté jeu). Remplace ADR-0341 P18 (« aucun convertisseur automatique »). |
| D3 | **Branche du fondu au pas** (auteur, 2026-12-23) : `chantier/screen-fade-game-clock` ne garde que `FadeScreen` en secondes posé au pas de l'horloge du jeu et abandonne sa partie `FadeScreenFrames` ; elle est en pause jusqu'à l'approbation de ce plan, puis alignée sur lui ; ADR-0361 est corrigée. |
| D4 | *Proposée (O1)* : cadence de la mise à niveau = clé racine facultative `frames_per_second` d'un fichier v1 si elle existe, sinon la constante documentée 60. |
| D5 | *Proposée* : la mise à niveau est une transformation JSON v1 → v2 faite par le runtime (`CasaEngine`) avant la lecture ; l'éditeur l'utilise aussi ; le runtime n'écrit rien (AGENTS §9.9). `WaitFrames` de N → `Wait` de `seconds` = N / R ; `FadeScreenFrames` → `FadeScreen` forme explicite (ADR-0340) avec les mêmes `from`, `to`, `layer`, `blend_mode`, `wipe_edge`, `wipe_from`, `wipe_to` et `duration_seconds` = N / R ; les autres actions sont recopiées telles quelles ; la conversion descend dans tous les conteneurs. |
| D6 | *Proposée (O3)* : règle des pas d'un directeur piloté par le jeu inchangée (ADR-0304 P2), tolérance étendue à la précision du `float` stocké, pour que N / R redonne exactement N pas pour tout N. |

## Correspondance secondes → pas d'un directeur piloté par le jeu

Contrat à garder (ADR-0304, ADR-0306, ADR-0361) et à tester :

1. **Conversion une seule fois.** Au démarrage d'une action de durée s > 0, le directeur calcule N = `StepsFor(s)` = max(1, ⌈s × R − ε⌉) pas, R = `StepsPerSecond`. Une durée nulle dure 0 pas : l'action suivante tourne au même pas (comme `WaitFrames` 0 et `FadeScreenFrames` 0). Rien ne s'accumule pendant l'action : l'attente décompte des pas entiers (`WaitForFrames(N)`), un geste et un fondu posent la progression k / N calculée depuis le compte de pas.
2. **Tolérance ε (O3).** Aujourd'hui ε = 0,001 pas. Proposé : ε = 0,001 + s × R × 2⁻²², soit environ deux ulp du `float` de s convertis en pas. Ainsi `(float)(N / R)` redonne N pour tout N ≥ 1 (critère vérifié par T1.4 pour R ∈ {15, 24, 25, 30, 50, 60} et N de 1 à 10⁷ par échantillons et aux bornes). Une valeur qui diffère de N / R de moins que la précision du `float` ne peut de toute façon pas être distinguée de N / R.
3. **Aucune dérive.** Le temps de la partie est `PlayElapsedFrames / StepsPerSecond` calculé depuis le compte (`CutsceneDirector.cs:717`), jamais une somme de deltas. Un `Sequence` de durées multiples de 1/R finit exactement au pas de la somme ; une durée qui n'est pas un multiple de 1/R est arrondie par action (pas par séquence), comme aujourd'hui (O14).
4. **Pas tenu.** Une image du jeu sans `Step()` ne fait rien avancer : temps, attentes, gestes, fondus et pistes restent au dernier pas (ADR-0304 D3, ADR-0361 D4) ; le dessin peut interpoler entre deux pas (ADR-0323). Plusieurs `Step()` dans une image avancent d'autant de pas.
5. **Équivalence avec le format v1.** Un fichier v1 joué par un directeur à R = cadence de mise à niveau donne, après mise à niveau, exactement les mêmes pas qu'avant pour `WaitFrames` (N pas). Pour `FadeScreenFrames`, refusé aujourd'hui sur un tel directeur (`CutsceneDirector.cs:570`), le contrat est celui d'ADR-0361 D2 appliqué à `FadeScreen` : N pas, progression k / N. À une autre cadence R′, N images déclarées à R durent ⌈N × R′ / R − ε⌉ pas (documenté).
6. **Directeur du monde (O4).** Les durées y suivent le temps écoulé à l'échelle de temps, comme `Wait` aujourd'hui ; ce n'est plus un compte de mises à jour (changement voulu : ADR-0088 « une image est une mise à jour » ne vaut plus pour les séquences). Proposé : accumulation en `double` dans `WaitForSeconds` et dans la rampe en secondes de `ScreenEffectService`, avec la tolérance existante de 10⁻⁶ s, pour qu'un monde à pas fixe de 1/R garde les mêmes comptes de mises à jour qu'en v1 jusqu'à au moins une heure de durée.

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/cutscene-seconds`**, créée depuis `main`. Elle a été créée sur `0dbbce38d` pour écrire ce plan ; avant tout code, T0.1 la replace sur le `main` local intégré, dont l'auteur ou le coordinateur donne le commit (A-15). Ne jamais committer sur `main`.
- **Rien ne démarre sans accord** : l'approbation du plan ne vaut pas lancement ; l'auteur ou le coordinateur dit quand commencer.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- **Aucune entrée synthétique** : la recette passe par le pilotage à distance de l'éditeur (`--remote`, ADR-0092) et des captures par handle de fenêtre, jamais par des clics ou touches simulés.
- **Dépôt public** : aucun plan, ADR, commit ni fichier ne nomme un projet extérieur, un jeu ou une décompilation ; un besoin se décrit de façon générique.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; changement de format documenté avec sa mise à niveau.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun nouvel avertissement CS0618 (les API obsolètes ont disparu).
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout passe, dont les tests de mise à niveau, d'équivalence v1/v2 et de pas.
- `rg -n "WaitFrames|FadeScreenFrames|StartFadeFrames|CutsceneDurationUnit.Frames" --glob "!docs/tasks/**" --glob "!docs/audits/**" --glob "!docs/decisions/**"` : seules restent la mise à niveau v1 (et ses tests) et la documentation de la mise à niveau.
- `bash Tools/check-docs.sh --strict` : propre.
- Recette sur captures (T4.1) : un fichier v1 ouvert dans l'éditeur montre ses durées en secondes et l'avis de mise à niveau ; sauvé, il est en version 2 ; `TimedScreenSample` et la démo d'horloge pilotée jouent comme avant.

---

## Phase 0 — Base, caractérisation, décision

### ⏳ T0.1 — Base intégrée et inventaire revérifié

- Objectif : placer la branche sur le `main` local intégré et rafraîchir l'inventaire.
- Fichiers : ce plan.
- Étapes :
  1. Demander le commit de base (intégration d'`origin/main` terminée) ; recréer ou rebaser `chantier/cutscene-seconds` dessus (le seul commit est ce plan).
  2. Relancer les commandes de l'inventaire ; corriger les `fichier:ligne`, retirer ce que l'intégration a déjà migré (D2, D3, tests locaux de D6), ajouter ce qui manque.
  3. Noter le numéro définitif de l'ADR donné par le coordinateur (voir T0.3).
- Validation : `git log -1` de la base noté ici ; inventaire relu entrée par entrée.
- Commit : `docs(tasks): rebase the cutscene seconds plan on the integrated main`

### ⏳ T0.2 — Tests de caractérisation

- Objectif : fixer, avant tout changement, ce que donnent aujourd'hui les actions en images et leurs équivalents en secondes, pour prouver ensuite que la mise à niveau ne change rien.
- Fichiers : `CasaEngine.Tests/Cutscenes/CutsceneSecondsEquivalenceTests.cs` (nouveau), éventuellement `CasaEngine.Tests/Cutscenes/StepsForPrecisionTests.cs` (nouveau).
- Étapes :
  1. Directeur piloté à R ∈ {30, 60} : `WaitFrames` N et `Wait` (float)(N / R) donnent le même pas de fin, pour N ∈ {0, 1, 2, 59, 60, 61, 3600, 16 000, 20 000, 100 000} ; consigner les N où ce n'est pas le cas aujourd'hui (attendu : au-delà d'environ 16 700).
  2. Directeur du monde, pas fixe de 1/60 s (`float` exact et 166 667 ticks) : `WaitFrames` N contre `Wait` N / 60, et `FadeScreenFrames` N contre `FadeScreen` explicite N / 60 (valeur posée à chaque mise à jour, mise à jour de fin), pour N ∈ {0, 1, 2, 30, 60, 600, 3600} ; consigner les écarts.
  3. Écrire les écarts mesurés sous la tâche.
- Validation : `dotnet test --filter` des nouveaux tests ; ils passent en décrivant l'état d'aujourd'hui (les cas d'écart sont marqués comme tels).
- Commit : `test(cutscenes): characterize frame actions against their seconds equivalents`

### ⏳ T0.3 — ADR (numéro à attribuer)

- Objectif : enregistrer la décision. L'ADR-0365 avait été réservée ; l'intégration renumérote les ADR locales au-delà de 0344 : le numéro est donné par le coordinateur après l'intégration (noté `ADR-XXXX` dans ce plan). Une seule ADR suffit ; s'il en faut une seconde (par exemple pour O4), la demander.
- Fichiers : `docs/decisions/XXXX-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md` (nouveau), `docs/decisions/README.md`.
- Contenu : contexte (inventaire résumé, ADR-0088, ADR-0172, ADR-0304, ADR-0340, ADR-0341, ADR-0361) ; équivalent moderne avec URL ; décisions D1 à D6 et les recommandations approuvées des points ouverts ; ce que l'ADR remplace : l'unité image d'ADR-0088 et d'ADR-0172, ADR-0341 P18 (convertisseur) et l'étape 3 d'ADR-0341 (faite ici, sur demande de l'auteur) ; l'amendement d'ADR-0304 P2 (ε) si O3 est approuvé ; conséquences (format v2, rupture de l'API publique annoncée par ADR-0341, échelle de temps appliquée aux anciennes attentes en images sur le directeur du monde).
- Validation : skill `adr` ; `bash Tools/check-docs.sh --strict`.
- Commit : `docs(decisions): record seconds-only cutscene durations and the version 1 upgrade (ADR-XXXX)`

---

## Phase 1 — Runtime

### ⏳ T1.1 — Format version 2 et mise à niveau v1 au chargement

- Objectif : `CutsceneAsset.CurrentVersion = 2` ; un fichier v1 est transformé en JSON v2 avant la lecture.
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneAsset.cs`, `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs`, `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetUpgrader.cs` (nouveau, runtime), tests `CasaEngine.Tests/Cutscenes/CutsceneAssetUpgradeTests.cs` (nouveau) et fichiers d'exemple d'entrée et de sortie à côté des tests.
- Étapes :
  1. Constante documentée `CutsceneAsset.Version1FramesPerSecond = 60` (O1) ; clé racine facultative `frames_per_second` d'un v1 (nombre fini > 0), lue seulement par la mise à niveau.
  2. `CutsceneAssetUpgrader.Upgrade(JObject source, out CutsceneUpgradeReport report)` : copie profonde, version 1 → 2, conversions de D5 dans tous les conteneurs (le parcours suit les clés de conteneurs lues par le sérialiseur : à relever dans son code au lancement). `seconds` et `duration_seconds` écrits comme le `float` que relira le chargeur (O13). Le rapport donne la cadence utilisée, la source (clé ou constante) et le nombre d'actions converties.
  3. Action en images mal formée (`frames` absent, non entier ou négatif ; `from` ou `to` absents) : laissée telle quelle ; elle se lit ensuite comme un type inconnu dont le message nomme la cause et la conversion attendue (O2).
  4. `Load` appelle la mise à niveau pour une version 1, garde le rapport sur l'asset (`CutsceneAsset.UpgradedFrom`, lecture seule, non sérialisé) ; une version 2 n'est pas transformée ; une version > 2 reste refusée.
- Validation : tests d'entrée et de sortie (chaque action, conteneurs imbriqués, cadence par clé et par défaut, actions mal formées, version 2 inchangée, version 3 refusée) ; aller-retour : v1 → chargement → sauvegarde → JSON v2 ; recharger et ressauver redonne le même JSON octet pour octet ; build et tests.
- Commit : `feat(cutscenes): upgrade version 1 cutscene files to seconds on load`

### ⏳ T1.2 — Migration des utilisateurs restants des actions en images

- Objectif : plus aucun test, démo ni sample n'utilise `WaitFrames`, `FadeScreenFrames` ou `StartFadeFrames`, sauf les tests qui seront supprimés en T1.3 avec ces API ; le build reste vert car les types existent encore.
- Fichiers : la liste D1 et D6 revérifiée en T0.1 ; `ScreenEffectServiceTests`, `ScreenTransitionMaskTests` pour les cas qui ne testent pas la rampe en images elle-même.
- Étapes : règle d'ADR-0341 étape 2 : `WaitFrames` de N sur un directeur piloté → `Wait` de N / `StepsPerSecond` (même nombre de pas) ; une attente infinie → `WaitSignal` jamais signalé (ADR-0344) ; ailleurs `Wait` en secondes ou attente adaptée au test ; `FadeScreenFrames` → `FadeScreen` explicite ; `StartFadeFrames(…, 0, …)` → `SetOverlay` ou `StartFade(…, 0f, …)`. Les assertions de pas ne changent pas.
- Validation : build ; tests ; démo d'horloge pilotée lancée une fois (sortie identique au journal de référence noté avant la tâche).
- Commit : `refactor(cutscenes): move the remaining frame-counted users to seconds`

### ⏳ T1.3 — Suppression des actions et de l'API en images

- Objectif : étape 3 d'ADR-0341.
- Fichiers : A1 à A7, B1, B2, B4 ; `FrameCutsceneActionsTests.cs` (supprimé, ses cas utiles déplacés dans les tests d'équivalence de T0.2 réécrits contre la v2) ; cas de rampe en images de `ScreenEffectServiceTests.cs` supprimés.
- Étapes :
  1. Supprimer classes, constantes, branches du sérialiseur, de la fabrique, du validateur et du directeur, et `StartFadeFrames` avec ses champs.
  2. Un fichier v2 qui contient `WaitFrames` ou `FadeScreenFrames` se lit comme un type inconnu ; le validateur donne une erreur qui nomme le remplaçant (`Wait`, `FadeScreen` forme explicite) et la mise à niveau v1.
  3. Les tests d'équivalence de T0.2 deviennent : v1 mis à niveau contre v2 écrit à la main, mêmes pas et mêmes valeurs.
- Validation : build sans CS0618 ; tests ; `rg` de la validation globale.
- Commit : `feat(cutscenes): remove the frame-counted actions and screen fade frames API`

### ⏳ T1.4 — Pas exacts des durées en secondes (si O3 approuvé)

- Objectif : N / R stocké en `float` donne exactement N pas pour tout N.
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs` (`StepsFor`), tests `StepsForPrecisionTests.cs`, `ManualClockCutsceneDirectorTests.cs`.
- Étapes : tolérance de la section « Correspondance » ; tests sur R et N listés ; tests du pas tenu (aucun `Step()` → aucune valeur ne bouge), de plusieurs `Step()` par image et de la durée nulle (même pas).
- Validation : build ; tests ; les cas d'écart consignés en T0.2 passent.
- Commit : `fix(cutscenes): keep exact step counts for second durations stored as float`

### ⏳ T1.5 — Précision des durées en secondes sur le directeur du monde (si O4 approuvé)

- Objectif : à pas fixe de 1/R, une durée de N / R s finit sur la même mise à jour que N images.
- Fichiers : `CasaEngine/Framework/Scripting/Coroutines/WaitForSeconds.cs`, `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs` (accumulation interne en `double`, sans changement d'API) ; tests.
- Validation : cas de T0.2 étape 2 sans écart jusqu'à N = 3600 (et 216 000 pour `Wait`) ; aucune allocation dans `Update` (tests d'allocation existants) ; build ; tests.
- Commit : `fix(coroutines): accumulate second waits and screen fade ramps in double precision`

---

## Phase 2 — Éditeur

### ⏳ T2.1 — Services d'édition en secondes

- Objectif : C1 à C7.
- Fichiers : `CutsceneActionCatalog.cs`, `CutsceneActionDuration.cs`, `CutsceneActionPropertyEditor.cs`, `CutsceneActionSummary.cs`, `CutsceneReadOnlyDocumentBuilder.cs`, `CutsceneTimelineProjection.cs`, doc XML de `CutscenePlacement.cs`, `CutsceneGroupEdit.cs` ; leurs tests (D5).
- Étapes : retirer l'unité `Frames` et les deux actions ; plus aucun élément « estimé » pour une durée en images ; la constante 60 est décrite comme cadence d'aimantation et d'affichage.
- Validation : build éditeur ; tests des services.
- Commit : `refactor(editor): edit every cutscene duration in seconds`

### ⏳ T2.2 — Ouverture d'un fichier v1, avis et réécriture en v2

- Objectif : D2 côté éditeur.
- Fichiers : chargement du document de cutscene (fichiers lus au lancement : `CutsceneEditSession.cs`, `CutsceneLoadFidelity.cs`, `CutsceneSaveGuard.cs`, `EditorAssetWriterService.cs`), panneau qui affiche l'état du document ; tests.
- Étapes :
  1. La fidélité compare le JSON **mis à niveau** à la sauvegarde : une mise à niveau n'est pas une perte.
  2. Un document ouvert depuis un v1 est marqué modifié et affiche un avis : « Upgraded from version 1 at <R> frames per second (<source>); save to write version 2. » ; rien n'est écrit sans sauvegarde de l'auteur (O8).
  3. La sauvegarde écrit la v2 ; la réouverture n'affiche plus d'avis.
- Validation : tests (ouvrir un v1 → modifié, avis, aucune perte ; sauver → JSON v2 attendu ; rouvrir → aucun avis) ; build ; aperçu de l'avis par capture (T4.1).
- Commit : `feat(editor): upgrade version 1 cutscenes on open and save them as version 2`

### ⏳ T2.3 — Timeline et lignes en secondes

- Objectif : C8 à C10 vérifiés : toute ligne de durée et toute barre de la timeline sont en secondes ; les images ne servent qu'à l'aimantation, à l'affichage de la règle et au pas « +1 frame ».
- Fichiers : `CutsceneTimelinePanel.cs`, `CutsceneTimelineEditPolicy.cs`, `CutsceneAssetInspectorPanel.cs` si nécessaire ; `CutsceneTimelinePanelTests.cs`.
- Validation : tests de la timeline (redimensionner un `Wait` et un `FadeScreen` écrit des secondes alignées sur 1/60 s) ; build ; sample de l'éditeur ouvert une fois.
- Commit : `test(editor): pin the cutscene timeline to seconds with frame snapping only`

---

## Phase 3 — Samples et documentation

### ⏳ T3.1 — Samples réécrits en version 2

- Objectif : D3 et D4.
- Fichiers : tous les `.cutscene` de `Projects/` et des démos (liste par `fd -e cutscene`) ; test de garde (nouveau) : chaque `.cutscene` du dépôt est en version 2 et ne passe pas par la mise à niveau.
- Étapes : réécriture par l'éditeur (pilotage à distance : ouvrir, sauver) ou, si le pilotage ne couvre pas l'ouverture d'un asset de cutscene, par le service d'écriture des assets dans un test d'outillage ; diff relu fichier par fichier (seuls `version`, `schema_version` et les durées converties changent).
- Validation : test de garde ; `TimedScreenSample` lancé une fois ; build ; tests.
- Commit : `chore(samples): rewrite the sample cutscenes as version 2`

### ⏳ T3.2 — Documentation

- Objectif : E1 à E7.
- Fichiers : la liste E ; en-têtes `Verified against` mis à jour.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(cutscenes): describe seconds-only durations and the version 1 upgrade`

---

## Phase 4 — Recette et vérification

### ⏳ T4.1 — Recette de l'auteur sur captures

- Objectif : montrer le résultat sans entrée synthétique.
- Étapes : éditeur lancé avec `--remote` ; ouverture d'un fichier v1 d'essai (copie temporaire hors du dépôt, avec un `WaitFrames` et un `FadeScreenFrames` avec volet) ; captures par handle : timeline en secondes, détails du `Wait` et du `FadeScreen` mis à niveau, avis de mise à niveau ; sauvegarde ; capture après réouverture ; captures de `TimedScreenSample` et de la démo d'horloge pilotée aux mêmes instants qu'avant le chantier.
- Validation : captures et journaux rangés hors du dépôt, chemins notés ici ; tâche en 🧪 jusqu'à l'accord de l'auteur.
- Commit : `docs(tasks): record the cutscene seconds recipe captures`

### ⏳ T4.2 — Vérification indépendante

- Objectif : relecture du diff complet par un agent `verifier` (modèle opus) contre ce plan, l'ADR et les règles moteur (format, API publique, runtime et éditeur séparés, allocations), plus relance du build, des tests et des `rg` de la validation globale.
- Validation : verdict écrit sous la tâche ; chaque écart corrigé dans un commit dédié ou noté en point ouvert.
- Commit : `docs(tasks): record the independent verification of cutscene seconds`

---

## Phase 5 — Alignement des autres branches (hors de cette branche)

### ⏳ T5.1 — `chantier/screen-fade-game-clock` alignée (session de cette branche)

- Objectif : D3. Exécutée sur sa branche, par sa session, après l'approbation de ce plan.
- Étapes : abandonner le pas à pas de `FadeScreenFrames` (commit `5e1c54435` et ses tests dans `ManualClockScreenFadeTests.cs`) ; garder `FadeScreen` (forme couleur seule et forme explicite d'ADR-0340) posé au pas avec F = `StepsFor(duration_seconds)` ; corriger ADR-0361 (D1 et D2 ne citent plus `FadeScreenFrames` ; la conséquence « la timeline montre encore `frames` à 60 par seconde » disparaît ; l'acceptation de la forme explicite sur un directeur piloté remplace son refus par ADR-0340, ce que l'ADR dit) ; tests en secondes : un `FadeScreen` de N / R s à R pas par seconde donne exactement les valeurs k / N attendues par ADR-0361 D2.
- Commit (sur cette branche) : `refactor(cutscenes): keep only second-based screen fades on a game-driven clock`

### ⏳ T5.2 — `chantier/screen-effect-belowui-coverage`

- Objectif : sa démo ne dépend pas de `StartFadeFrames` : les états posés « à 0 image » utilisent `SetOverlay` ou `StartFade(…, 0f, …)`. Note à transmettre à sa session ; aucun changement de code ici.

## Ordre de fusion

Recommandation (O10) :

1. Intégration d'`origin/main` dans le `main` local (en cours, coordinateur) : apporte ADR-0340, ADR-0341, ADR-0344 et la migration des démos et samples.
2. `chantier/screen-fade-game-clock`, alignée par T5.1 (sans `FadeScreenFrames`) et rebasée sur le `main` intégré : petit diff, déjà écrit ; il donne le contrat de pas des fondus que ce chantier teste ensuite.
3. `chantier/cutscene-seconds` (ce plan), rebasé sur le résultat de 2 : retire les types, passe le format en v2 ; ses tests d'équivalence incluent les fondus au pas.
4. `chantier/screen-effect-belowui-coverage` : à n'importe quel moment, à condition que sa démo n'appelle pas `StartFadeFrames` (T5.2) ; recouvrement seulement textuel (`docs/engine/screen-effects.md`, `docs/decisions/README.md`, `docs/tasks/README.md`). Si elle fusionne après 3, le compilateur refuse tout appel restant à `StartFadeFrames`.

---

## Points ouverts

À trancher avant le lancement ; chaque point porte une recommandation.

| Réf | Sujet | Recommandation | Tâche concernée |
|---|---|---|---|
| O1 | D'où vient la cadence de la mise à niveau v1 : fichier, directeur ou défaut documenté ? | **Clé racine facultative `frames_per_second` d'un v1 si elle existe, sinon la constante 60.** Le directeur est exclu : un asset est chargé une fois, avant toute partie, et peut être joué par plusieurs directeurs ; l'éditeur le charge sans directeur ; une mise à niveau doit être déterministe au chargement. Le réglage de projet `FixedStepsPerSecond` est exclu : le chargeur n'y a pas accès et la cadence d'un directeur piloté n'est pas celle des mises à jour du projet. 60 est la cadence à laquelle l'éditeur montre déjà les images, celle de son aperçu et le pas fixe par défaut d'un projet. La clé permet à l'auteur d'un contenu écrit pour une autre cadence de la déclarer avant d'ouvrir le fichier. | T1.1 |
| O2 | Action en images mal formée dans un v1. | **Laissée non convertie**, lue comme type inconnu avec un message qui dit pourquoi elle n'a pas été convertie : aucune erreur n'est perdue (une conversion vers `Wait` donnerait 0 s en silence). | T1.1 |
| O3 | Précision : durée stockée en `float`. | **Étendre la tolérance de `StepsFor`** (≈ deux ulp du `float` en pas), qui amende ADR-0304 P2 sans changer de type ; plutôt que de passer `Wait.Seconds` et `DurationSeconds` en `double`, qui romprait l'API publique de toutes les actions. | T1.4 |
| O4 | Directeur du monde : garder les mêmes comptes de mises à jour à pas fixe. | **Oui** : accumulation interne en `double` dans `WaitForSeconds` et la rampe de `ScreenEffectService`, sans changement d'API ; sinon un ancien fichier long peut finir une mise à jour plus tard. | T1.5 |
| O5 | La forme couleur seule de `FadeScreen` démarre une mise à jour plus tard (ADR-0340 P2). | **Hors de ce chantier** : ce n'est pas une durée en images et la mise à niveau ne produit que la forme explicite ; à proposer à part au regard de la règle moderne. | — |
| O6 | Clés `frame` et `frame_rate` des pistes caméra. | **Gardées** : courbe échantillonnée à une cadence déclarée dans le fichier, alignée sur la vidéo qu'elle suit ; son temps est en secondes et ne dépend pas des mises à jour du jeu, comme les numéros d'image à une cadence déclarée de Sequencer. Documenté dans l'ADR. À rouvrir si l'auteur veut des clés en secondes. | — |
| O7 | Compteurs et pas d'affichage (`PlayElapsedFrames`, `ElapsedFrames`, `WaitForFrames`, « +1 frame », `CutscenePreviewStepFrames`, `TimelineTimeUnit.Frames`). | **Gardés** : diagnostic, mécanisme interne ou affichage (ADR-0341 P16) ; aucun n'est une durée de séquence. | — |
| O8 | Éditeur à l'ouverture d'un v1. | **Document marqué modifié et avis ; écriture seulement à la sauvegarde de l'auteur** ; pas d'outil de réécriture en masse dans ce chantier (les samples sont réécrits par T3.1). | T2.2 |
| O9 | Condition de l'étape 3 d'ADR-0341 (« l'auteur confirme que les projets hors du dépôt ont migré »). | **Remplie par la demande du 2026-12-23** : avec la mise à niveau au chargement, un ancien fichier hors du dépôt se lit encore ; seul le code qui construit ces classes doit changer, ce que le plan côté jeu prévoit. | T1.3 |
| O10 | Ordre de fusion. | Celui de la section « Ordre de fusion » : intégration, fondu au pas aligné, ce chantier, voile `BelowUI` à tout moment sans `StartFadeFrames`. | T5.1, T5.2 |
| O11 | Journal au runtime quand un v1 est mis à niveau. | **Aucun journal au runtime** (le chargement d'un asset n'a pas à avertir le joueur) ; l'avis est dans l'éditeur et l'asset garde `UpgradedFrom` pour qui veut le lire. | T1.1 |
| O12 | Cadence d'affichage et d'aimantation par asset (comme `editorSettings.frameRate` de Unity). | **Reportée** : 60 reste la cadence d'aimantation de l'éditeur ; une clé par asset est un ajout séparé. | — |
| O13 | Écriture des secondes converties. | **Le `float` que relira le chargeur**, en représentation la plus courte (par exemple `0.016666668`) : l'aller-retour est exact et idempotent. | T1.1 |
| O14 | Durées non multiples de 1/R sur un directeur piloté. | **Arrondi par action inchangé** (ADR-0304 P2) ; documenté ; pas d'avertissement du validateur, qui ne connaît pas la cadence du directeur. | T1.4, T3.2 |
| O15 | Numéro de l'ADR. | Attribué par le coordinateur après l'intégration (ADR-0365 réservée avant la renumérotation) ; une seule ADR prévue. | T0.3 |

## Hors périmètre

- Le convertisseur d'un jeu et son code : plan séparé côté jeu, qui écrit des secondes en version 2.
- Les pistes caméra (`frame`, `frame_rate`), les flipbooks et les autres clés de F.
- Le démarrage tardif de la forme couleur seule de `FadeScreen` (O5).
- Une cadence d'affichage par asset (O12) et un outil de réécriture en masse (O8).
- Les plans et audits historiques de `docs/tasks/` et `docs/audits/`, et les ADR existantes, qui ne sont pas modifiés.
