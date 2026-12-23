# Plan agent IA — Cutscenes et pistes caméra en secondes : suppression de `WaitFrames` et `FadeScreenFrames`, clés de piste en secondes, mise à niveau des anciens fichiers

« **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay. »

Plan du chantier demandé par l'auteur le 2026-12-23. Les décisions D1 à D4 viennent de ses réponses, recopiées ci-dessous telles qu'elles ont été reçues : **ce plan les applique, il ne les rediscute pas**. Les décisions D5 à D19 reprennent les recommandations O1 à O15 de la première version de ce plan (`e685617f6`), approuvées avec les réserves R1 à R9 de la vérification CUTSCENE-SECONDS-PV le 2026-12-23. La partie « pistes caméra » (D4, D20, D21) et la couche d'écran de `FadeScreen` (D22) ont été revérifiées par CUTSCENE-SECONDS-PV2 (APPROVE avec les réserves R10 à R13 et un addendum sur O22) ; les décisions D23 à D29 reprennent les points O16 à O22 tels que le vérificateur les recommande, avec ces réserves appliquées.

**Statut** : « approuvé par le coordinateur sur CUTSCENE-SECONDS-PV et PV2, 2026-12-23; exécution sur accord de l'auteur, après l'intégration d'origin ». **Lancé** par l'auteur le 2026-12-23 (« lance », ci-dessous), après l'intégration d'`origin/main` dans le `main` local (`977287a20`).

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Réponses de l'auteur (2026-12-23), telles que reçues

- **Demande** (en français, mot pour mot) : « il faut supprimer WaitFrames, FadeScreenFrames. Les séquences fonctionnent en terme de temps et non en nombre de frame comme dans les moteurs modernes. »
- **Réponses (1) à (3)**, transmises par le coordinateur en anglais, mot pour mot :
  - (1) « scope: every action and key counted in frames — the plan first inventories all of them (WaitFrames, FadeScreenFrames and any other duration in frames: cutscene actions, effect or particle keys if any, timeline, editor) and replaces them all by durations in seconds »
  - (2) « migration: version upgrade on load, as Unity or Unreal do when a format changes — the reader converts frames to seconds at a declared rate and the editor rewrites the file in the new format (the game's converter will write seconds directly, in a separate game plan) »
  - (3) « the branch `chantier/screen-fade-game-clock` (ADR-0388, not merged) keeps only `FadeScreen` in seconds stepped on the game clock and drops its `FadeScreenFrames` part; it is paused until this plan is approved, then aligned on it; ADR-0388 is corrected »
- **Lancement** (2026-12-23), transmis par le coordinateur, mot pour mot : « lance ».
- **Réponse à R1 (point O6 de la première version, clés des pistes caméra)** : en français, mot pour mot, « Les passer en secondes » ; précision transmise par le coordinateur, mot pour mot : « camera track keys move to seconds too, like Unity Timeline: each key carries a time in seconds and the rate is only for display ».

## Objectif

Plus aucune durée de séquence ni aucune clé de séquence n'est comptée en images (frames) : toute durée et tout instant de clé sont en secondes, comme dans Unity Timeline, Unreal Sequencer et Godot AnimationPlayer. Le chantier :

- supprime les actions `WaitFrames` et `FadeScreenFrames`, leurs classes, leur lecture, leur validation, leur exécution et leurs lignes d'éditeur, ainsi que les deux surcharges `ScreenEffectService.StartFadeFrames` (étape 3 d'ADR-0341) ;
- passe le format `.cutscene` en **version 2** ; un fichier en version 1 (ou sans version) est mis à niveau au chargement (runtime et éditeur), les images converties en secondes à 60 par seconde ; l'éditeur réécrit le fichier en version 2 à la sauvegarde ;
- passe le format `.cameratrack` en **version 2** : chaque clé porte un instant en secondes, la cadence ne sert plus qu'à l'affichage ; un fichier en version 1 (sans version aujourd'hui) est mis à niveau au chargement (instant = `frame × denominator / numerator` à la cadence déclarée dans le fichier) ;
- garantit, avec une borne prouvée, qu'un directeur piloté par le jeu (ADR-0304) garde exactement les pas qu'il avait avec les images, pour les durées comme pour les clés de piste ;
- met en secondes la timeline et les lignes de l'éditeur (les images ne restent qu'en unité d'affichage et d'aimantation) ;
- porte sur l'action en secondes `FadeScreen` (forme explicite) les clés `layer` et `sort_order` de la couche d'écran (D22), pour qu'aucune capacité ne se perde quand `FadeScreenFrames`, seule action de cutscene qui choisissait sa couche sur la base locale, disparaît ; `sort_order` absent = comportement d'aujourd'hui ;
- met à jour validateur, tests, samples, documentation et ADR ; recette sur captures ; vérification indépendante ;
- fixe l'ordre de fusion avec `chantier/screen-fade-game-clock` (ADR-0388) et `chantier/screen-effect-belowui-coverage` (ADR-0391).

## État vérifié du dépôt (2026-12-23, revérifié en T0.1 sur la base intégrée)

Bases lues :

- **Base (T0.1)** : `main` du moteur intégré avec `origin/main` `2a872be57` et poussé, `977287a20` (MGUI `b40f4ceb9`), fusionné dans `chantier/cutscene-seconds` par `5348a708b` (worktree `D:/development/repo/CasaEngineMonogame-cutscene-seconds`). Les ADR locales y sont décalées de +27 (0319 à 0360 → 0346 à 0387) ; celles d'`origin` (0319 à 0345) gardent leur numéro. Avant T0.1, la branche partait de `0dbbce38d`.
- `origin/main` du moteur = `77bbb39fd` à l'écriture de la première version, puis `2a872be57`, intégré dans la base. Il contient **ADR-0340** (forme explicite de `FadeScreen`), **ADR-0341** (étapes 1 et 2 de la dépréciation des actions en images) et **ADR-0344** (`WaitSignal`). Ces trois ADR sont dans la base intégrée.
- **Depuis T0.1, toutes les références `fichier:ligne` des sections A à G valent pour la base intégrée `977287a20`** (commandes de l'inventaire relancées, chaque entrée relue).
- Arbre de travail propre ; aucun changement préexistant de l'auteur.

Faits, cutscenes :

- `CutsceneAsset.CurrentVersion = 1` (`CasaEngine/Framework/Cutscenes/CutsceneAsset.cs:9`). Le chargeur lit `node["version"] ?? CurrentVersion` et refuse une version plus récente (`CutsceneAssetJsonSerializer.cs:45-51`) ; aucune mise à niveau n'existe. L'écriture met aussi `schema_version` = `CurrentVersion` (`:20-21`), que rien ne relit.
- Un fichier v1 ne déclare aucune cadence ; aucun écrivain n'a jamais produit de clé de cadence dans un `.cutscene`. ADR-0088 définit une image comme une mise à jour du jeu ; sur un directeur piloté, `WaitFrames` compte des pas du directeur (ADR-0304 D3).
- Cadence de référence : 60. `CutsceneTimelineProjection.FramesPerSecond = 60.0` (`CasaEngine.EditorServices/Cutscenes/CutsceneTimelineProjection.cs:12`) ; aperçu par pas de 1/60 s (`CutscenePreviewTransport.cs:15`) ; `DisplayRateSettings.DefaultFixedStepsPerSecond = 60d` et `DisplayRateSettings.ToTicks` (pas fixe réel de 166 667 ticks, `CasaEngine/Framework/Application/DisplayRateSettings.cs:10` et `:66`).
- Pas d'un directeur piloté : `StepsFor(seconds) = max(1, ⌈seconds × rate − 0,001⌉)` (`CutsceneDirector.cs:182-186`) ; temps de la partie = `PlayElapsedFrames / StepsPerSecond`, recalculé depuis le compte (`CutsceneDirector.cs:1351`).
- Durées lues en `float` (`GetSingle`, `CutsceneAssetJsonSerializer.cs:652-765`). **Mesuré par la vérification** (simulation `float32`) : avec ε = 0,001, `StepsFor(fl32(N/R))` vaut N jusqu'à N = 30 727 (R = 15, 30, 60), 25 613 (R = 25, 50), 49 152 (R = 24) ; la borne suffisante est N ≤ 0,001 × 2²⁴ ≈ 16 777.
- Directeur du monde : `WaitForSeconds` soustrait le delta en `float` avec une tolérance de 10⁻⁶ s ; la rampe en secondes de `ScreenEffectService` accumule `_fadeElapsed` en `float` et finit sur `_fadeElapsed >= _fadeDuration` **sans tolérance** (`ScreenEffectService.cs:463-467`). **Mesuré par la vérification** (N de 1 à 4000, plus 36 000, 100 000 et 216 000) : en `float`, plus de 3300 écarts au compte de mises à jour attendu (dès N = 109 ou 692 selon le delta) ; en `double` avec 10⁻⁶ s, 0 écart pour `Wait` ; pour la rampe en `double` sans tolérance, 26 écarts avec un delta de fl32(1/60), 0 avec une tolérance de 10⁻⁶ s.
- `FadeScreen` forme explicite (ADR-0340) : mêmes clés que `FadeScreenFrames` plus `duration_seconds` et le masque d'ADR-0343 ; `layer` y prend `BelowUI` par défaut (`StartExplicitScreenFade`, `CutsceneActionCoroutineFactory.cs:1253-1258`), alors que `FadeScreenFrames` exige `layer` et `blend_mode` (`CutsceneValidator.cs:193-194`). Elle finit sur l'horloge du service (`WaitForScreenRampInstruction`), `FadeScreenFrames` sur `WaitForFrames(N)` de la coroutine. Refusée sur un directeur piloté (ADR-0340).
- Lecteurs d'un `.cutscene` : `CutsceneAsset`, `CutscenePreviewSession`, `CutsceneActionCatalog` (clone) et `CutsceneBindingSlots` (compagnons lus sur disque) passent tous par `CutsceneAssetJsonSerializer.Load`.
- Le contrôle de fidélité de l'éditeur compare le JSON du fichier à celui qu'écrirait une sauvegarde (`CutsceneLoadFidelity.cs`, ADR-0134).

Faits, pistes caméra :

- Format `.cameratrack` (`CasaEngine/Framework/Scene/Cameras/CameraTrackAsset.cs:68-85`) : `frame_rate` {`numerator`, `denominator`} obligatoire, `interpolation` (`step`, `linear`, `hermite`), `keys[]` avec `frame` (entier ≥ 0, strictement croissant), pose, et pour Hermite des tangentes **par image** (`:79`, `:117`, Catmull-Rom espacé par les images des clés `:323` et `:335`) et des quaternions de contrôle. **Aucune clé de version.**
- Temps d'une piste : autonome, `position = _time × numerator / denominator` (`CameraTrackComponent.cs:120`), clé `floor(position)`, fin quand `floor(position) > LastFrame` (`:394-438`) ; pilotée par un directeur, `position = step × numerator / (denominator × StepsPerSecond)`, recalculée depuis le compte, fin au pas dont le suivant atteint `LastFrame + 1` (`:451-482`, ADR-0352) ; sur l'horloge d'une vidéo, la clé de l'**index de l'image** de la vidéo (`ApplyClock(_clock.CurrentFrameIndex)`) et, en linéaire ou Hermite, `PositionFrames` de la vidéo (`:520-575`) : sur une vidéo, `frame_rate` n'est pas lu. Lecture au temps de rendu par position en images (`:122-150`, ADR-0350 D7), appelée aussi par `PerspectiveCameraComponent.cs:448` (`TrySampleRenderTrack`).
- API publique en images : `CameraTrackKey.Frame` (`CameraTrackAsset.cs:55-64`), `FrameRateNumerator`, `FrameRateDenominator` (`:152-155`), `LastFrame` (`:166`), `TrySample(int frame, …)` (`:442`), `TrySample(double frame, …)` (`:470`).
- Fichiers : 7 `.cameratrack`, cadences relevées en T0.1 :
  - `Projects/VideoCameraTrackSample/Tracks/orbit.cameratrack` (15/1, `step`, 60 clés, dernière image 59) et `orbit-smooth.cameratrack` (15/1, `hermite`, 5 clés, dernière image 59), sur l'horloge de `Videos/clip.mdecvideo`, 15 images par seconde : **cadences égales** (6 de la section « Correspondance », D25). Ces deux fichiers sont **générés** par `CasaEngine.Tests/Video/VideoCameraTrackSampleTrack.cs` et comparés octet pour octet par `VideoCameraTrackSampleDataTests` (README du sample) : T3.1 change le générateur.
  - `CasaEngine.Demos/Content/Cameras/driven_demo_optics` (15/1, `hermite`), `driven_follow_orbit`, `driven_front_hold` et `driven_side_tracking` (15/1, `linear`), joués par `CutsceneDrivenCameraDemo` sur un directeur piloté à 15 pas par seconde (`CutsceneDrivenCameraDemo.cs:47`, `:172`), ou en autonome pour `driven_demo_optics`.
  - `CasaEngine.Demos/Content/Cameras/follow_dolly` (10/1, `linear`, 3 clés, dernière image 80), jouée par le directeur du monde dans `CutsceneCameraFollowDemo` (`:39`, `:295`). Aucun écrivain de `.cameratrack` dans le moteur ; aucun inspecteur ni document de piste dans l'éditeur (`rg "cameratrack|CameraTrackAsset"` dans `CasaEngine.Editor` et `CasaEngine.EditorServices` ne donne que le nom du type d'asset, `CutsceneReferenceOptions.cs:30`) ; la timeline place `PlayCameraTrack` comme durée mesurée (`CutsceneTimelineProjection.cs:224-225`).
- Branches liées (au 2026-12-23, avant l'intégration ; leurs ADR renumérotées par le coordinateur) : `chantier/screen-fade-game-clock` (9 commits sur `0dbbce38d`, ADR-0388, ex-0361, `Proposed`) ; `chantier/screen-effect-belowui-coverage` (5 commits sur `0dbbce38d` au 2026-12-23, dont `62f012b95`, amendement « ordre explicite des couches d'écran » ; ADR-0391, ex-0364, numéro fixé après l'intégration), dont la démo prévoit des effets posés « par `SetOverlay` ou `StartFadeFrames` à 0 image ».
- Ordre des couches d'écran (plan BelowUI, `62f012b95`, décision de l'auteur du 2026-12-23 sur son R1) : `ScreenEffectService.SortOrder` (`int?`, nouveau) ; null = l'ordre vient de `Layer` (`BelowUI` → ordre nommé `Veil` = 100 ; `AboveUI` → chemin `IPostUIOverlay` d'aujourd'hui) ; non null = le voile est une couche d'écran à cet ordre, quelle que soit `Layer` ; `Clear` laisse `SortOrder` tel quel ; ordres nommés proposés `Veil` = 100, `Screen2D` = 200, `Interface` = 1000 (noms fixés par son ADR) ; clé `sort_order` facultative sur l'action UI `fade_screen`. Son point O8 renvoie à ce plan la clé de cutscene : « Le plan `chantier/cutscene-seconds`, qui définit la forme en secondes du fondu à couche, porte `layer` et `sort_order` ensemble ». Sur la base intégrée, la forme explicite de `FadeScreen` a la clé `layer` (ADR-0340) et aucune action de cutscene n'a de clé d'ordre ; `ScreenEffectService.SortOrder` n'y est pas (`rg SortOrder ScreenEffectService.cs` : rien), il vient de la fusion BelowUI. Aucune branche en cours autre que l'intégration ne touche `CameraTrackAsset.cs` ou `CameraTrackComponent.cs` (`git diff --name-only 0dbbce38d...<branche>` sur les branches non fusionnées).

## Inventaire des durées et des clés comptées en images

Commandes (relancées en T0.1 sur `977287a20`) : `rg -n "\bWaitFrames|\bFadeScreenFrames|\bStartFadeFrames\b|FramesPerSecond|CutsceneDurationUnit.Frames|\"frames\""` sur les sources (la borne de mot seulement à gauche garde les noms de classe `WaitFramesCutsceneActionData` et `FadeScreenFramesCutsceneActionData`) ; `rg -n -o '"[a-z_]*(frame|step|tick|rate)[a-z_]*"'` sur les sérialiseurs ; `rg -n "FrameRateNumerator|FrameRateDenominator|LastFrame|TrySample|\.Frame\b"` pour les pistes ; lecture de chaque occurrence. Colonne « Sort » : **Supprimé**, **Converti** (devient des secondes), **Gardé** (affichage, aimantation, diagnostic ou mécanisme interne, avec la raison), **Hors périmètre** (pas une durée ni une clé de séquence).

### A. Runtime des cutscenes (`CasaEngine/Framework/Cutscenes/`)

| # | Emplacement | Ce qui compte en images | Sort |
|---|---|---|---|
| A1 | `WaitFramesCutsceneActionData.cs:7-13` | classe de l'action, `Frames` (`int?`) | Supprimé (T1.3) |
| A2 | `FadeScreenFramesCutsceneActionData.cs:13-25` | classe de l'action, `Frames` et le volet | Supprimé (T1.3) |
| A3 | `CutsceneActionTypes.cs:16-17` | constantes `WaitFrames`, `FadeScreenFrames` | Supprimé (T1.3) |
| A4 | `Serialization/CutsceneAssetJsonSerializer.cs:222-245` (écriture), `:681-682` (aiguillage), `:853-866` (`LoadWaitFrames`, `LoadFadeScreenFrames`), `:1437-1438` (`ReadFrames`, clé `frames`) | écriture et lecture de `frames` | Supprimé ; la lecture v1 passe par la mise à niveau (T1.1) |
| A5 | `CutsceneActionCoroutineFactory.cs:200-244` | `WaitForFrames(frames)`, `StartFadeFrames`, attente de `frames` | Supprimé (T1.3) |
| A6 | `CutsceneValidator.cs:183-199`, `:705` (`DeprecatedFramesMessage`), `:713` (`ValidateFrames`), `:830-832` (`ValidateWipe` de `FadeScreenFrames`) | validation de `frames`, avertissement d'ADR-0341 | Supprimé ; un type inconnu porte le message de migration (T1.3) |
| A7 | `CutsceneDirector.cs:730` | raison de refus de `FadeScreenFrames` sur un directeur piloté | Supprimé (T1.3) |
| A8 | `CutsceneDirector.cs:304` `PlayElapsedFrames` ; `CutsceneActionNotification.cs:10-20` et `CutsceneEventNotification.cs:12-28` `ElapsedFrames` | compteur de mises à jour ou de pas | Gardé : diagnostic, comme `Time.frameCount` (ADR-0341 P16) ; base exacte du temps d'un directeur piloté |
| A9 | `CutsceneDirector.StepsFor` (`:182-186`) | secondes → pas, tolérance 0,001 pas | Gardé, tolérance étendue à la précision du `float` stocké (T1.4, D7) |
| A10 | `CasaEngine/Framework/Scripting/Coroutines/WaitForFrames.cs` | instruction qui attend N mises à jour | Gardé : mécanisme d'une attente exacte en pas (ADR-0341 P16) ; plus aucune donnée ne l'atteint directement |
| A11 | `CutsceneAsset.cs:9` `CurrentVersion = 1` | version du format | Converti : 2 (T1.1) |
| A12 | `FadeScreenCutsceneActionData.cs` (forme explicite d'ADR-0340 : `Layer`, pas d'ordre), lecture, écriture, validation et exécution de la forme explicite (`StartExplicitScreenFade`, `CutsceneActionCoroutineFactory.cs:1253-1258`) | choix de couche porté jusqu'ici aussi par `FadeScreenFrames` ; aucune clé d'ordre | Ajouté : clé `sort_order` sur la forme explicite, `layer` gardé (T1.8, D22) |

### B. Effets d'écran

| # | Emplacement | Ce qui compte en images | Sort |
|---|---|---|---|
| B1 | `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs:385-441` | `StartFadeFrames` (deux surcharges, `[Obsolete]` d'ADR-0341) | Supprimé (T1.3) |
| B2 | `ScreenEffectService.cs:32-33`, `:341`, `:440-441`, `:454-459` | `_fadeFrameCount`, `_fadeFrameStep`, branche image d'`Update` | Supprimé (T1.3) |
| B3 | `ScreenEffectService.cs:463-467` | rampe en secondes accumulée en `float`, fin sans tolérance | Converti : accumulation `double`, fin à 10⁻⁶ s près (T1.5, D8) |
| B4 | `ScreenEffectService.cs:65`, `:84`, `:445`, commentaires XML qui citent `StartFadeFrames` | documentation du code | Mis à jour (T1.3) |

### C. Éditeur des cutscenes (`CasaEngine.EditorServices/Cutscenes/`, `CasaEngine.Editor/`)

| # | Emplacement | Ce qui compte en images | Sort |
|---|---|---|---|
| C1 | `CutsceneActionCatalog.cs:70-77`, `:97-98` | création des deux actions (non proposées au menu, encore créables) | Supprimé (T2.1) |
| C2 | `CutsceneActionDuration.cs:8` (`CutsceneDurationUnit`, dont `Frames`), `:20`, `:71-74` (clé `frames`), `:103-113` (`AlignToFrames`), `:242` (valeur `int` d'images) | durée déclarée en images | Supprimé ; toute durée déclarée est en secondes, alignée sur la cadence d'aimantation (T2.1) |
| C3 | `CutsceneActionPropertyEditor.cs:74-75`, `:182-196` | lignes `frames`, `from`, `to`, `layer`, `blend_mode`, volet de `FadeScreenFrames` ; ligne `frames` de `WaitFrames` | Supprimé (T2.1) |
| C4 | `CutsceneActionSummary.cs:21`, `:38` | résumé « N frames » | Supprimé (T2.1) |
| C5 | `CutsceneReadOnlyDocumentBuilder.cs:104-108`, `:338-340` | propriété `frames` de la vue en lecture seule | Supprimé (T2.1) |
| C6 | `CutsceneTimelineProjection.cs:184-203`, `:1085` (`FramesToSeconds`) | projection des images à 60 par seconde, éléments « estimés » | Supprimé (T2.1) |
| C7 | `CutsceneTimelineProjection.cs:12` `FramesPerSecond = 60.0` ; `CutscenePlacement.cs:64`, `:353` ; `CutsceneGroupEdit.cs:13`, `:50` ; `CutsceneActionDuration.cs:27` | cadence d'alignement des temps glissés | Gardé : cadence d'**aimantation et d'affichage** seulement ; doc XML réécrite (T2.1) ; pas de renommage d'API publique (AGENTS §9.8) |
| C8 | `CasaEngine.Editor/Controls/CutsceneTimelinePanel.cs:190`, `:734`, `:1119` ; `Controls/Cutscenes/CutsceneTimelineEditPolicy.cs:21-64` ; `CutsceneAssetInspectorPanel.cs:890` | aimantation et pas d'image de la timeline | Gardé (aimantation, affichage) ; vérifié par T2.3 |
| C9 | `CutscenePreviewTransport.cs:15` `StepSeconds = 1/60` ; `CutsceneAssetInspectorPanel.cs:1565` bouton « +1 frame » ; `EditorAutomationOptions.CutscenePreviewStepFrames` (`EditorAutomationOptions.cs:63`) et `GameEditor.cs:10442` | pas de l'aperçu, en image d'affichage | Gardé : pas d'image d'affichage, comme les boutons d'image suivante de Timeline et de Sequencer |
| C10 | `CasaEngine.Editor/Controls/Timeline/TimelineTimeUnit.cs:6` `Frames`, `TimelineTickCalculator.cs:10` | unité d'affichage de la règle | Gardé (affichage) |
| C11 | Ouverture d'un `.cutscene` dans l'éditeur, `CutsceneLoadFidelity.cs`, `CutsceneSaveGuard.cs` | fidélité comparée au fichier brut | Converti : comparaison au JSON mis à niveau, avis de mise à niveau, sauvegarde en v2 (T2.2) |

### D. Démos, samples, tests des cutscenes

| # | Emplacement | Sort |
|---|---|---|
| D1 | `CasaEngine.Demos/Demos/CutsceneManualClockDemo.PlacementCut.cs:223`, `:235` (`WaitFramesCutsceneActionData` de `PlacementWaitSteps` = 10 et `PlacementHoldSteps` = 20, `:39-40`), seul utilisateur restant hors tests (T0.1) | Converti : `Wait` de N / `StepsPerSecond` s, même nombre de pas (règle d'ADR-0341 étape 2) (T1.2) |
| D2 | `CasaEngine.Demos/Demos/CutsceneManualClockDemo.cs:376` | **Migré par l'intégration** : `WaitSignal` `idle.never` (ADR-0344) ; rien à faire |
| D3 | `Projects/TimedScreenSample/Cutscenes/first.cutscene`, `second.cutscene` | Migrés en secondes par l'intégration ; aucun `.cutscene` du dépôt n'a plus de clé `frames` ni d'action en images (T0.1) ; réécrits en version 2 (T3.1) |
| D4 | Tous les `.cutscene` de `Projects/` et des démos | Réécrits en version 2 (T3.1) |
| D5 | Tests de la base intégrée (T0.1, `rg -c "\bWaitFrames|\bFadeScreenFrames|\bStartFadeFrames\b|CutsceneDurationUnit\.Frames"`, 19 fichiers) : `CasaEngine.Tests/Cutscenes/FrameCutsceneActionsTests.cs` (41 occurrences), `Rendering/ScreenEffects/ScreenEffectServiceTests.cs` (21), `EditorServices/Cutscenes/CutsceneActionDurationTests.cs` (7), `Cutscenes/ManualClockPlacementCutTests.cs` (6), `EditorServices/Cutscenes/CutsceneReadOnlyDocumentBuilderTests.cs` (5), `CutsceneActionCatalogTests.cs` (5), `CutsceneActionPropertyMetadataTests.cs` (4), `Cutscenes/CameraShotCutsceneActionTests.cs` (3), `Rendering/ScreenEffects/ScreenTransitionMaskTests.cs` (2), `Editor/EditorAutomationOptionsTests.cs` (2), `Editor/CutsceneTimelinePanelTests.cs` (2), `EditorServices/Cutscenes/CutsceneTimelineProjectionTests.cs` (2), `CutsceneActionPropertyEditorTests.cs` (2), `Cutscenes/ManualClockRenderInterpolationTests.cs` (2), `Cutscenes/ManualClockCutsceneDirectorTests.cs` (2), `Effects/SkinnedMaterialRenderClockBaselineTests.cs` (1), `EditorServices/Cutscenes/CutsceneTimelineSnapTests.cs` (1), `Cutscenes/ManualClockPlacementClipCutTests.cs` (1), `Cutscenes/ManualClockCameraTrackTests.cs` (1) | Convertis ou remplacés par des tests d'équivalence et de mise à niveau (T1.2, T1.3, T2.1) |
| D6 | Tests de la liste locale de la première version qui n'utilisent plus ces API sur la base intégrée (T0.1) : `CutsceneEffectHostTests`, `ExitOnInputCutsceneActionTests`, `ManualClockParallelTests`, `ManualClockPlayClipTests`, `PlayClipStartPlaybackTests`, `ScreenAndWorldCutsceneActionsTests`, `Editor/CutsceneDocumentOperationsTests`, `CutscenePlacementCommandTests`, `CutscenePreviewEffectHostTests`, `SetCutsceneActionPropertyCommandTests`, `ScreenEffects/ScreenEffectComponentSubmissionTests`, `Scene/WorldStartupCutsceneTests` | Rien à faire ; relancés avec la suite complète |

### E. Documentation

| # | Emplacement (base intégrée, T0.1) | Sort |
|---|---|---|
| E1 | `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md:54`, `:67`, `:85`, `:97`, `:227`, `:241`, `:349`, et la fin d'une piste pilotée (section `PlayCameraTrack`) | Lignes des deux actions retirées ; section version 2 et mise à niveau ; fin d'une piste pilotée en secondes ; renvoi de couleur (`:349`) vers `FadeScreen` ; clés `layer` et `sort_order` de `FadeScreen` (D22) |
| E2 | `docs/engine/screen-effects.md:65-83`, `:95`, `:113`, `:137`, `:266-280`, `:310-320`, `:357` | `StartFadeFrames` retiré ; la table de migration (`:310-320`) devient la description de la mise à niveau automatique ; l'action de cutscene `FadeScreen` cite `sort_order` à côté de la clé `sort_order` de `fade_screen` (plan BelowUI) |
| E3 | `docs/editor/cutscene-editor.md:28`, `:30`, `:107-110`, `:122`, `:190`, `:193`, `:219`, `:281-284`, `:373`, `:439`, `:492` | Actions retirées ; durées en secondes ; avis de mise à niveau ; l'écart image entre lecture et recherche réécrit |
| E4 | `docs/engine/data-driven-screens.md:455-490` | Exemples `WaitFrames` et `FadeScreenFrames` remplacés par `Wait` et `FadeScreen` explicite |
| E5 | `openspec/specs/cutscene-actions/spec.md:11`, `:103-115`, `:146-152` | Nombre de types d'action, exigences `WaitFrames` et `FadeScreenFrames` retirées, scénario de mise à niveau v1 ; selon les règles du dossier `openspec/` lues au lancement de T3.2 |
| E6 | `Projects/TimedScreenSample/README.md`, `Projects/VideoCameraTrackSample/README.md` | Version 2 des deux formats |
| E7 | `docs/engine/camera-behaviour-components.md:67`, `:72`, `:88-132` (format `.cameratrack`), `docs/engine/video.md` (piste sur l'horloge d'une vidéo), `docs/engine/render-interpolation.md` (lecture au temps de rendu) | Clés en secondes, version 2, mise à niveau, cadence d'affichage |
| E8 | `docs/decisions/README.md` | Nouvelles ADR indexées ; ADR-0088, ADR-0172, ADR-0266, ADR-0348, ADR-0350, ADR-0352 et ADR-0341 restent inchangées (lecture seule), les nouvelles ADR disent ce qu'elles remplacent |
| E9 | `docs/tasks/*.md` et `docs/audits/*.md` qui citent ces actions ou ces clés (historique) | Hors périmètre : plans et audits historiques non modifiés |

### G. Pistes caméra

| # | Emplacement | Ce qui compte en images | Sort |
|---|---|---|---|
| G1 | `CameraTrackAsset.cs:55-64` `CameraTrackKey(int frame, …)`, `Frame` | instant d'une clé en index d'image | Converti : `TimeSeconds` (`double`) (T1.6) |
| G2 | `CameraTrackAsset.cs:72-84` (doc du format), `:187-190` (`frame_rate` obligatoire), `:230` (ordre par `frame`), `:600-611` (`ReadKey`, clé `frame`) | format v1 | Converti : format v2 (`version`, `time_seconds`, `duration_seconds`, `frame_rate` facultatif d'affichage) et mise à niveau v1 (T1.6) |
| G3 | `CameraTrackAsset.cs:79`, `:117`, `:258` (`ReadHermite`), `:314-335` (Catmull-Rom espacé en images) | tangentes Hermite par image | Converti : tangentes par seconde, Catmull-Rom espacé en secondes ; mise à niveau × `numerator / denominator` (T1.6) |
| G4 | `CameraTrackAsset.cs:152-155` `FrameRateNumerator`, `FrameRateDenominator` ; `:166` `LastFrame` | cadence de temps, fin en images | Converti : cadence d'affichage seulement (`DisplayFrameRate`, facultative) ; `DurationSeconds` (T1.6, O17) |
| G5 | `CameraTrackAsset.cs:442` `TrySample(int frame, …)`, `:470` `TrySample(double frame, …)` | échantillonnage par image | Converti : `TrySampleAt(double seconds, …)` ; les deux surcharges en images retirées (T1.6, O17) |
| G6 | `CameraTrackComponent.cs:120` `StandaloneTrackPosition`, `:122-150` (présentation et lecture au temps de rendu par position en images) | temps de rendu en images | Converti : en secondes (T1.7) |
| G7 | `CameraTrackComponent.cs:394-438` (`UpdateTrack` autonome : `floor(_time × rate)`, fin après `LastFrame`) | clé et fin en images | Converti : clé à l'instant, fin à `DurationSeconds` (T1.7) |
| G8 | `CameraTrackComponent.cs:451-482` (`PoseDriven`, `PositionAtStep`) | pas d'un directeur piloté → images | Converti : pas → secondes, règle exacte de la section « Correspondance » (T1.7) |
| G9 | `CameraTrackComponent.cs:342`, `:520-575` (`ApplyClock(CurrentFrameIndex)`, `PositionFrames`) | index d'image de la vidéo pris comme image de la piste | Converti : instant de l'image de la vidéo (`index × denominator / numerator` de la vidéo) et `PositionSeconds` (T1.7, O18) |
| G10 | `CasaEngine.Demos/Demos/CutsceneDrivenCameraDemo.cs:337` (`LastFrame`, `TrySample(double)`) | lecture de démo en images | Converti (T1.7) |
| G11 | Les 7 `.cameratrack` listés plus haut | fichiers v1 | Réécrits en version 2 (T3.1, O19) |
| G12 | Tests (base intégrée, T0.1 : les mêmes 11 fichiers ; les autres résultats de la commande sont des `FrameRateNumerator` de `MdecVideoAsset` et des `LastFrame` sans rapport) : `Scene/CameraTrackAssetTests`, `Video/CameraTrackComponentTests`, `Video/CameraTrackTestRig`, `Video/VideoCameraTrackSampleDataTests`, `Video/VideoCameraTrackSampleTrack`, `Cutscenes/CameraTrackKeyRuntimeTests`, `Cutscenes/ManualClockCameraFollowTests`, `Cutscenes/ManualClockCameraTrackTests`, `Cutscenes/PlayCameraTrackFollowRenderInterpolationTests`, `Cutscenes/PlayCameraTrackFollowRuntimeTests`, `Rendering/RenderInterpolationDrawPathTests` (liste de `rg -l "frame_rate|CameraTrackAsset|LastFrame|FrameRateNumerator|CameraTrackKey\("`) | Convertis ; tests de mise à niveau et d'équivalence ajoutés (T1.6, T1.7) |
| G13 | Éditeur | aucune ligne en images : pas d'inspecteur ni de document de piste ; `PlayCameraTrack` est une durée mesurée de la timeline | Gardé tel quel ; voir O20 |

### F. Clés d'assets vérifiées, hors périmètre

| # | Emplacement | Pourquoi ce n'est pas une durée ni une clé de séquence en images |
|---|---|---|
| F2 | `.vfx` (`VisualEffectAssetJsonSerializer.cs`) : `duration_seconds`, `start_seconds`, `end_seconds`, `segment_lifetime_seconds` ; `frames_per_second`, `start_frame`, `frames_per_page` du flipbook ; `step_start`, `step_min`, `step_max`, interpolation `step` | Durées déjà en secondes ; les « frames » du flipbook sont des cases d'image et leur cadence ; `step_*` désignent une pose de début de pas, des rangs d'os, un mode d'interpolation |
| F3 | `.particle` (`ParticleEffectAssetJsonSerializer.cs:774-830`) : `frame_count`, `frames_per_second`, `random_start_frame`, `frame_over_lifetime` ; `step` d'une grille discrète | Cases de flipbook ; pas de grille d'échantillonnage |
| F4 | Animations 2D (clés en `time_seconds`, `EditorAssetJsonSerializer.cs:269`, `:327`), import Tiled (millisecondes), `.uiscreen` `duration_seconds`, `World.character_motion_fixed_step` (secondes) | Déjà en temps |
| F5 | `AnimatedSpriteComponent.SetLogicalTickRate` / `AdvanceLogicalTicks` | API d'horloge pilotée par le jeu, comme `CutsceneDirector.Step()` ; pas une donnée |
| F6 | Audio (`frames` = trames PCM), vidéo (`PositionFrames`, `CurrentFrameIndex` = images de la vidéo, `.mdecvideo`), `RiggedModel`/`GltfRiggedModelReader` (échantillonnage interne d'animation) | Pas des durées de séquence ; la cadence d'une vidéo est celle de ses images |

(La famille F1 de la première version, les pistes caméra, est devenue la section G sur réponse de l'auteur.)

**Taille de l'inventaire** (T0.1) : 12 entrées runtime (A), 4 effets d'écran (B), 11 éditeur (C), 6 démos, samples et lots de tests des cutscenes (D ; 19 fichiers de test à convertir, D2 et D6 sans travail), 9 documents (E), 13 pistes caméra (G, 7 fichiers et 11 fichiers de test) : **55 entrées** ; 5 familles vérifiées hors périmètre (F). À supprimer ou convertir : 2 actions, 2 surcharges publiques de `ScreenEffectService`, 1 unité de durée de l'éditeur, 2 versions de format, 7 membres publics de `CameraTrackAsset` et `CameraTrackKey`.

## Équivalent moderne

- **Unity Timeline** : clips, clés et durées en secondes (`double`) ; `TimelineAsset.editorSettings.frameRate` sert seulement à l'affichage et à l'aimantation ; une `AnimationClip` garde ses clés en secondes avec un `frameRate` d'échantillonnage ; en mode `DirectorUpdateMode.Manual`, le jeu fait avancer le `PlayableDirector` en temps (https://docs.unity3d.com/ScriptReference/Playables.DirectorUpdateMode.Manual.html). Mise à niveau des assets : lus dans l'ancien format, réécrits à la sauvegarde.
- **Unreal Sequencer** : temps sur une résolution de ticks, `DisplayRate` pour l'affichage et l'aimantation ; la version d'un package est lue (`FCustomVersion`) et l'asset est mis à niveau au chargement puis réécrit par une sauvegarde (ou le commandlet `ResavePackages`).
- **Godot AnimationPlayer** : longueur et clés en secondes ; `Animation.step` n'est qu'un pas d'aimantation de l'éditeur ; `advance(delta)` en mode manuel.
- **Conséquence pour ce plan** : la donnée est en secondes ; une cadence n'apparaît que pour l'affichage, l'aimantation, le pas d'un aperçu et le pas d'un directeur piloté par le jeu ; un ancien format est mis à niveau au chargement et réécrit par l'éditeur ou l'outillage. Écart assumé : la cadence de la mise à niveau v1 d'un `.cutscene` est une constante documentée, car le fichier ne la déclare pas (D5) ; celle d'un `.cameratrack` v1 est celle que le fichier déclare.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | **Périmètre** (auteur, réponse 1) : toute action et toute clé comptée en images est inventoriée, puis remplacée par une durée ou un instant en secondes ; l'inventaire ci-dessus est la liste. |
| D2 | **Migration** (auteur, réponse 2) : mise à niveau de version au chargement ; le lecteur convertit les images en secondes à une cadence déclarée ; l'éditeur réécrit le fichier dans le nouveau format. Le convertisseur d'un jeu écrit directement des secondes (plan séparé, côté jeu, pour les `.cutscene` comme pour les `.cameratrack`). Remplace ADR-0341 P18 (« aucun convertisseur automatique »), ce que l'ADR dit. |
| D3 | **Branche du fondu au pas** (auteur, réponse 3) : `chantier/screen-fade-game-clock` ne garde que `FadeScreen` en secondes posé au pas de l'horloge du jeu et abandonne sa partie `FadeScreenFrames` ; en pause jusqu'à l'approbation de ce plan, puis alignée sur lui ; ADR-0388 corrigée. |
| D4 | **Pistes caméra** (auteur, réponse à R1) : les clés des pistes caméra passent en secondes, comme dans Unity Timeline : chaque clé porte un instant en secondes et la cadence ne sert plus qu'à l'affichage. |
| D5 | **Cadence de la mise à niveau d'un `.cutscene` v1** (O1) : la constante documentée `CutsceneAsset.Version1FramesPerSecond = 60`. La clé racine `frames_per_second` est lue **seulement** dans un v1 (nombre fini > 0), pour déclarer une autre cadence ; dans un v2, elle est une erreur de validation. Elle est documentée et testée. Le directeur est exclu (un asset est chargé une fois, avant toute partie, joué par plusieurs directeurs, ouvert par l'éditeur sans directeur) ; le réglage `FixedStepsPerSecond` est exclu (le chargeur n'y a pas accès, et la cadence d'un directeur piloté n'est pas celle du projet). **Conséquence (R8)** : un v1 écrit pour un directeur piloté à R′ ≠ 60 pas par seconde change de durée d'un facteur R′/60 ; un tel contenu doit déclarer `frames_per_second` avant d'être ouvert, ou être régénéré directement en v2. |
| D6 | **Action v1 non convertible** (O2, élargi par R3) : une action v1 qui a une `FormatErrors`, ou à qui il manque une clé que le validateur v1 exige (`frames` ; pour `FadeScreenFrames` aussi `from`, `to`, `layer`, `blend_mode`, et la cohérence du volet), reste non convertie ; elle se lit comme un type inconnu dont le message donne la cause et la conversion attendue. Aucune erreur ne devient une action valide en silence (le `FadeScreen` explicite prendrait `BelowUI` par défaut). |
| D7 | **Pas exacts des durées** (O3, borne de R4) : `StepsFor(s) = max(1, ⌈s × R − ε⌉)` avec ε = 0,001 + s × R × 2⁻²² ; il redonne N pour `fl32(N / R)`, prouvé pour N ≤ 3 × 10⁶ (mesuré exact jusqu'à 3 403 683 pour R = 25 ou 50, 3 665 822 pour R = 24, 3 731 368 pour R = 15, 30 ou 60) ; au-delà, ± 1 pas, documenté ; au-delà de 2²³ pas, l'ulp du `float` dépasse un pas et aucune tolérance ne suffit. Amende ADR-0304 P2. Pas de passage des durées en `double` dans l'API. |
| D8 | **Directeur du monde** (O4, tolérance de R5) : accumulation interne en `double` dans `WaitForSeconds` et dans la rampe en secondes de `ScreenEffectService`, avec une fin à 10⁻⁶ s près pour les deux (la rampe n'en a pas aujourd'hui) ; aucune API ne change. L'ADR dit que le changement de `WaitForSeconds` vaut pour **toutes** les coroutines du moteur. |
| D9 | **Forme couleur seule de `FadeScreen`** (O5) : son démarrage une mise à jour plus tard (ADR-0340 P2) n'est pas traité ici. |
| D10 | **Compteurs et pas d'affichage** (O7) : `PlayElapsedFrames`, `ElapsedFrames`, `WaitForFrames`, « +1 frame », `CutscenePreviewStepFrames`, `TimelineTimeUnit.Frames` gardés. |
| D11 | **Éditeur à l'ouverture d'un v1** (O8) : document marqué modifié et avis ; écriture seulement à la sauvegarde de l'auteur ; pas d'outil de réécriture en masse des cutscenes. Les compagnons lus par `CutsceneBindingSlots` sont mis à niveau en mémoire et jamais réécrits. |
| D12 | **Étape 3 d'ADR-0341** (O9) : sa condition (« l'auteur confirme que les projets hors du dépôt ont migré ») est remplie par la demande de l'auteur du 2026-12-23, citée mot pour mot et datée dans l'ADR, et par la mise à niveau, qui fait encore lire les anciens fichiers. |
| D13 | **Ordre de fusion** (O10, souplesse de R9) : voir la section « Ordre de fusion ». |
| D14 | **Journal** (O11) : aucun journal au runtime pour une mise à niveau ; l'avis est dans l'éditeur ; l'asset garde `UpgradedFrom`. |
| D15 | **Cadence d'aimantation par asset de cutscene** (O12) : reportée ; 60 reste la cadence d'aimantation de l'éditeur. |
| D16 | **Écriture des secondes converties d'un `.cutscene`** (O13) : le `float` que relira le chargeur, en représentation la plus courte (`0.016666668`) ; aller-retour exact et idempotent. |
| D17 | **Durées non multiples de 1/R** (O14) : arrondi par action inchangé ; documenté ; pas d'avertissement du validateur. |
| D18 | **Version absente** (R2) : un fichier sans `version` est un v1, donc mis à niveau ; si `version` manque mais `schema_version` est là, `schema_version` est lu ; `schema_version` reste écrit, égal à `version`, et n'a pas d'autre rôle. La même règle vaut pour un `.cameratrack` (qui n'a aujourd'hui ni l'une ni l'autre). |
| D19 | **ADR** (O15, sur la demande d'ADR supplémentaire) : deux ADR, numérotées par le coordinateur après l'intégration : **ADR-0392** (ex-0365) et **ADR-0393** : l'une pour les durées de cutscene et le `.cutscene` v2, l'autre pour les clés de piste caméra en secondes et le `.cameratrack` v2. |
| D20 | (PV2, R10) — **Format `.cameratrack` v2** : `version` = 2 ; chaque clé porte `time_seconds` (nombre fini ≥ 0, `double`, strictement croissant) au lieu de `frame` ; `duration_seconds` **obligatoire** (nombre fini ≥ instant de la dernière clé) donne la fin de la piste ; un v2 sans `duration_seconds` est refusé (D23) ; `frame_rate` devient facultatif et ne sert qu'à l'affichage et à l'aimantation (jamais lu pour le temps) ; tangentes Hermite par seconde ; quaternions de contrôle inchangés. Dans un v2, `frame` est une erreur. Les `double` (`time_seconds`, `duration_seconds`, tangentes) s'écrivent en représentation aller-retour la plus courte, comme D16 pour les `float` (R11). |
| D21 | (PV2) — **Mise à niveau d'un `.cameratrack` v1** : `time_seconds = frame × denominator / numerator`, calculé et écrit en `double` ; `duration_seconds = (dernière frame + 1) × denominator / numerator`, pour que la dernière clé reste montrée une image entière, comme en v1 ; tangentes données × `numerator / denominator` ; `frame_rate` recopié comme cadence d'affichage. Écrit par l'outillage (T2.4), le fichier v2 garde ces `double` en représentation aller-retour la plus courte : la v2 relue depuis le fichier est égale bit pour bit à la mise à niveau en mémoire, ce que T1.6 et T2.4 testent (R11) ; sans cela, la preuve de la section « Correspondance », qui porte sur fl64(f × d / n), ne vaudrait pas pour le fichier réécrit. Un v1 invalide reste refusé avec le message d'aujourd'hui. |
| D22 | (PV2 ; coordinateur, 2026-12-23, en ligne avec la décision de l'auteur sur l'ordre explicite des couches d'écran du plan BelowUI) — **Couche et ordre d'écran sur `FadeScreen`** : la forme explicite de `FadeScreen` (ADR-0340) garde `layer` et gagne `sort_order` (entier signé de 32 bits, facultatif). `sort_order` fait partie des clés qui mettent l'action en forme explicite (comme `layer`, O22). Au premier pas ou à la mise à jour où l'action démarre, elle pose `ScreenEffectService.SortOrder` puis `ScreenEffectService.Layer` (`BelowUI` par défaut), dans l'ordre de la tâche T1.4 du plan BelowUI (sans effet sur le résultat, le choix du chemin étant fait dans `Update`) : pour `SortOrder`, la valeur de `sort_order`, ou **null quand la clé est absente**, c'est-à-dire l'ordre déduit de `Layer`, le comportement d'aujourd'hui ; ainsi le résultat ne dépend pas d'un fondu précédent, comme le veut ADR-0340. La mise à niveau d'un `FadeScreenFrames` v1 n'écrit pas de `sort_order`. La forme couleur seule ne pose ni `Layer` ni `SortOrder` : elle hérite de ceux qu'a laissés un `FadeScreen` explicite précédent, comme elle hérite déjà de `Layer`, `Clear` ne remettant ni l'un ni l'autre ; ce comportement ne change pas ici (D9) et il est documenté et testé (D29). Dépend de `ScreenEffectService.SortOrder`, livré par `chantier/screen-effect-belowui-coverage` (T1.8). |
| D23 | **Fin d'une piste v2** (O16, R10) : `duration_seconds` obligatoire en v2, écrit par la mise à niveau (`(L + 1) × d / n`, D21) et par l'écrivain de T2.4. Raison (PV2) : avec la règle de fin pilotée héritée de la v1 (finir au pas dont le suivant atteint la fin), une fin par défaut égale à l'instant de la dernière clé poserait cette clé un pas trop tôt sur un directeur piloté, alors qu'en autonome elle serait posée à son instant ; les deux modes divergeraient. |
| D24 | **API des pistes** (O17) : `CameraTrackKey.TimeSeconds`, `CameraTrackAsset.DurationSeconds`, `DisplayFrameRate` (facultative) et `TrySampleAt(double seconds, …)` remplacent l'API en images, sans membres `[Obsolete]` ; rupture d'API publique annoncée dans l'ADR. |
| D25 | **Piste et vidéo de cadences différentes** (O18) : la v2 suit le temps (instant de l'image de la vidéo) ; l'écart avec la v1, qui prenait l'index de l'image quelle que soit la cadence de la piste, est documenté ; T0.1 relève les cadences des samples ; justification corrigée par R12 (section « Correspondance », point 6). |
| D26 | **Réécriture des `.cameratrack`** (O19) : un écrivain dans `CasaEngine.EditorServices` et une opération du pilotage à distance de l'éditeur (T2.4), sans interface utilisateur. |
| D27 | **Durée d'une piste dans la timeline** (O20) : reportée. |
| D28 | **Tolérances des pistes** (O21) : ε_k = 10⁻⁶ pas sur un directeur piloté, 10⁻⁶ s en autonome et sur une vidéo, dans la borne numérateur ≤ 10⁵, x ≤ 10⁹ pas. |
| D29 | **`sort_order` et forme couleur seule** (O22 et addendum de PV2) : `sort_order` met l'action en forme explicite ; absent = `SortOrder` posé à null au démarrage, comme la clé `sort_order` de `fade_screen` ; la forme couleur seule ne pose ni `Layer` ni `SortOrder` et hérite de ceux d'un `FadeScreen` explicite précédent, sans changement ici (D9) ; écrit dans l'ADR et dans `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`, testé en T1.8. |

## Correspondance secondes → pas d'un directeur piloté par le jeu

### Durées de cutscene (contrat à garder : ADR-0304, ADR-0306, ADR-0388)

1. **Conversion une seule fois.** Au démarrage d'une action de durée s > 0, le directeur calcule N = `StepsFor(s)` pas, R = `StepsPerSecond`. Une durée nulle dure 0 pas : l'action suivante tourne au même pas (comme `WaitFrames` 0 et `FadeScreenFrames` 0). Rien ne s'accumule pendant l'action : l'attente décompte des pas entiers, un geste et un fondu posent k / N depuis le compte de pas.
2. **Tolérance (D7).** ε = 0,001 + s × R × 2⁻²². Preuve (vérification) : soit s_f = fl32(N/R) ; |s_f × R − N| ≤ N × 2⁻²⁴. ⌈s_f × R − ε⌉ = N si et seulement si s_f × R − N ≤ ε < 1 − (N − s_f × R). La première condition tient toujours (ε ≥ s × R × 2⁻²² ≥ 4 × N × 2⁻²⁴ à l'arrondi près) ; la seconde exige 0,001 + 5 N × 2⁻²⁴ < 1, soit N < ≈ 3,35 × 10⁶. Borne retenue : **exact pour N ≤ 3 × 10⁶** (13,9 h à 60 pas par seconde) ; ± 1 pas au-delà, documenté.
3. **Aucune dérive.** Le temps de la partie est `PlayElapsedFrames / StepsPerSecond`, jamais une somme de deltas ; la fonction (s, R) → N est entière et déterministe : les rejeux sont identiques. Un `Sequence` de durées multiples de 1/R finit au pas de la somme ; sinon l'arrondi est par action (D17).
4. **Pas tenu.** Une image sans `Step()` ne fait rien avancer (ADR-0304 D3, ADR-0388 D4) ; le dessin peut interpoler entre deux pas (ADR-0350). Plusieurs `Step()` dans une image avancent d'autant de pas.
5. **Équivalence avec le v1.** À R = 60 (ou à la cadence déclarée par `frames_per_second`), `WaitFrames` N mis à niveau dure N pas pour N ≤ 3 × 10⁶. `FadeScreenFrames`, refusé aujourd'hui sur un tel directeur, suit ADR-0388 D2 appliqué à `FadeScreen`. À une autre cadence R′, N images déclarées à R durent ⌈N × R′ / R − ε⌉ pas (D5).
6. **Directeur du monde (D8).** Les durées suivent le temps écoulé à l'échelle de temps. Avec D8, à pas fixe (166 667 ticks, et delta fl32(1/60)), `Wait` et la rampe de fondu finissent sur la même mise à jour que N images, mesuré sans écart jusqu'à N = 216 000 par la vérification ; T0.2 et T1.5 le prouvent en C#.
7. **Attente « infinie ».** Un v1 `WaitFrames` de `int.MaxValue` devient 35 791 394 s : sur le monde en `float`, l'attente ne finit jamais (l'ulp, 4 s, dépasse le delta) ; avec D8, elle finit au bout d'environ 414 jours ; à 15 pas par seconde, environ 537 millions de pas. C'est équivalent en pratique ; documenté ; la forme moderne est `WaitSignal` (ADR-0344).

### Clés de piste caméra (contrat à garder : ADR-0352 P2 et P3)

Notations : piste à n / d images par seconde (`numerator`, `denominator`, entiers), directeur à S pas par seconde, clé v1 à l'image f, dernière clé L.

1. **v1 aujourd'hui.** Le pas s montre la plus grande clé f ≤ s × n / (d × S) (`PositionAtStep`) ; la clé f apparaît au pas a_f = ⌈f × d × S / n⌉ ; la piste finit au pas s tel que s + 1 = ⌈(L + 1) × d × S / n⌉.
2. **v2.** Instant t_f = fl64(f × d / n). Le pas s montre la dernière clé dont l'instant vérifie t × S ≤ s + ε_k, avec ε_k = 10⁻⁶ pas : la clé apparaît au pas b_f = max(0, ⌈t_f × S − ε_k⌉). La piste finit au pas s tel que s + 1 = max(1, ⌈D × S − ε_k⌉), D = `duration_seconds`. Tout est recalculé depuis le compte de pas, jamais accumulé. Linéaire et Hermite : u = (s/S − t_k) / (t_{k+1} − t_k), en `double`.
3. **Preuve d'égalité a_f = b_f.** Soit x = f × d × S / n (rationnel exact) ; x × n est entier, donc x = m + r / n avec m entier et r ∈ {0, …, n − 1}. L'erreur de t_f × S en `double` est ≤ x × 2⁻⁵¹. Si r = 0 : a_f = m et b_f = ⌈m ± x × 2⁻⁵¹ − ε_k⌉ = m dès que x × 2⁻⁵¹ < ε_k, soit x < 2,2 × 10⁹ pas. Si r ≥ 1 : x ∈ [m + 1/n, m + 1 − 1/n], a_f = m + 1, et b_f = m + 1 dès que ε_k + x × 2⁻⁵¹ < 1/n. **Borne retenue : égalité exacte pour un numérateur n ≤ 10⁵ et x ≤ 10⁹ pas** (193 jours à 60 pas par seconde) ; la même preuve vaut pour la fin, avec (L + 1) à la place de f. Un v1 de numérateur > 10⁵ se lit encore, sans garantie d'égalité au pas près (documenté). **Référence des tests (R12)** : a_f est l'image exacte, alors que la v1 calcule `PositionAtStep` en `double` avec son propre arrondi (`CameraTrackComponent.cs:479-482`) ; l'égalité visée est celle du comportement de la v1, donc T0.2 étape 3 et T1.7 comparent la v2 au code v1 réel, pas seulement à ⌈f × d × S / n⌉.
4. **Valeurs.** Piste `step` : clés identiques pas pour pas. Linéaire et Hermite : u ne diffère de la fraction v1 que de l'arrondi du `double` ; les poses, en `float`, sont égales à la précision du `float` près (tolérance de test 10⁻⁶ en position et champ de vision, produit scalaire des rotations ≥ 1 − 10⁻⁶).
5. **Autonome.** v2 montre la dernière clé d'instant ≤ `_time` + 10⁻⁶ s et finit quand `_time` ≥ D − 10⁻⁶ s. Avec des deltas réels (166 667 ticks ou fl32(1/60)), `_time` est au-dessus de la grille exacte après chaque mise à jour, donc la fenêtre de tolérance ne change rien ; T0.2 et T1.7 le testent jusqu'à 216 000 mises à jour pour n / d ∈ {15, 24, 30, 60}.
6. **Horloge d'une vidéo (O18).** v2 prend l'instant de l'image de la vidéo, i × d_v / n_v, et `PositionSeconds` en linéaire. Si la cadence de la piste égale celle de la vidéo, l'instant de la clé f et celui de l'image i = f sont le même `double` (mêmes entiers, même calcul ; une même cadence écrite avec d'autres entiers ne s'en écarte que de l'arrondi du `double`), et deux images voisines sont séparées de bien plus que 10⁻⁶ s : chaque image montre la clé de son index, comme en v1. La preuve 3 ne sert pas ici, S n'étant pas entier pour une cadence comme 30000/1001 (R12). Si elles diffèrent, la v1 ignorait la cadence de la piste (clé de l'index de l'image) : la v2 suit le temps, ce qui change le résultat ; c'est voulu (D4), documenté, et T0.1 relève les cadences des samples.

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/cutscene-seconds`**, créée depuis `main`. Elle a été créée sur `0dbbce38d` pour écrire ce plan ; avant tout code, T0.1 la replace sur le `main` local intégré, dont l'auteur ou le coordinateur donne le commit (A-15). Ne jamais committer sur `main`.
- **Rien ne démarre sans accord** : l'approbation du plan ne vaut pas lancement ; l'exécution attend la fin de l'intégration d'`origin/main` et l'ordre du coordinateur.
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

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun nouvel avertissement CS0618.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout passe, dont les tests de mise à niveau, d'équivalence v1/v2 et de pas, pour les deux formats.
- Recherche à bornes de mot (R6, corrigée en T0.1 : la borne de droite manquait les noms de classe `WaitFramesCutsceneActionData` et `FadeScreenFramesCutsceneActionData`) : `rg -n "\bWaitFrames|\bFadeScreenFrames|\bStartFadeFrames\b|CutsceneDurationUnit\.Frames|\bFrameRateNumerator\b|\bFrameRateDenominator\b" --glob "*.cs" --glob "*.cutscene" --glob "*.cameratrack" --glob "*.md" --glob "!docs/tasks/**" --glob "!docs/audits/**" --glob "!docs/decisions/**"` : seules restent les deux mises à niveau v1, leurs tests et la documentation des mises à niveau (les noms `_automationCutsceneOpWaitFrames` et `AutomationInputMaxWaitFrames` de `GameEditor.cs` ne sont pas retenus par la borne de gauche ; `FrameRateNumerator` et `FrameRateDenominator` de `MdecVideoAsset`, cadence d'une vidéo (F6), restent) ; `rg -n "\"frame\"\s*:" --glob "*.cameratrack"` : aucun fichier.
- `bash Tools/check-docs.sh --strict` : propre ; s'il ne finit pas sur Windows (comme le 2026-12-23), son portage Python, qui applique les mêmes règles (fichiers, liens, violations), sert de contrôle, et le résultat est noté.
- Recette sur captures (T4.1) : un `.cutscene` v1 et un `.cameratrack` v1 d'essai se chargent, montrent des secondes et donnent les mêmes images aux mêmes instants ; sauvés ou réécrits, ils sont en version 2.

---

## Phase 0 — Base, caractérisation, décision

### ✅ T0.1 — Base intégrée et inventaire revérifié

- Objectif : placer la branche sur le `main` local intégré et rafraîchir l'inventaire.
- Fichiers : ce plan.
- Étapes :
  1. Demander le commit de base (intégration d'`origin/main` terminée) ; recréer ou rebaser `chantier/cutscene-seconds` dessus (les seuls commits sont ce plan).
  2. Relancer les commandes de l'inventaire ; corriger les `fichier:ligne` (A à G), retirer ce que l'intégration a déjà migré (D2, D3, tests locaux de D6), ajouter ce qui manque ; relever la cadence de chaque `.cameratrack` et celle de la vidéo qu'il suit, s'il en suit une (6 de la section « Correspondance », O18).
  3. Noter les numéros définitifs des deux ADR donnés par le coordinateur.
- Validation : `git log -1` de la base noté ici ; inventaire relu entrée par entrée.
- Commit : `docs(tasks): rebase the cutscene seconds plan on the integrated main`
- **Fait (2026-12-23)** : base `977287a20` (`main` du moteur intégré avec `origin/main` `2a872be57` et poussé, MGUI `b40f4ceb9`), fusionnée dans la branche par `5348a708b` (seul conflit : la table de `docs/tasks/README.md`, résolue en gardant les deux côtés). Inventaire relancé et relu entrée par entrée ; `fichier:ligne` mis à jour pour A à G. Écarts trouvés : D2 et D3 migrés par l'intégration ; D1 reste (`WaitFramesCutsceneActionData`, que la recherche à bornes de mot des deux côtés manquait : recherche de la validation globale corrigée) ; 19 fichiers de test à convertir au lieu de 31 ; G12 inchangé (11 fichiers) ; cadences relevées (piste et vidéo du sample à 15 images par seconde, égales) ; les deux `.cameratrack` du sample sont produits par un générateur de test comparé octet pour octet, ce que T3.1 suit désormais. ADR : ADR-0392 et ADR-0393 pour ce chantier ; ADR-0391 pour BelowUI ; ADR-0388 pour le fondu au pas ; numéros locaux cités décalés de +27 (0321 → 0348, 0323 → 0350, 0325 → 0352), ceux d'`origin` (0340, 0341, 0343, 0344) inchangés. Lancement de l'auteur noté en tête. Documentation seulement : pas de build ni de tests requis ; portage Python de `check-docs` : 826 fichiers, 2471 liens, 0 violation (sous-modules MGUI et NvgSharp initialisés dans le worktree depuis les objets locaux).

### ✅ T0.2 — Tests de caractérisation

- Objectif : fixer, avant tout changement, ce que donnent aujourd'hui les durées et les clés en images, pour prouver ensuite que les mises à niveau ne changent rien.
- Fichiers : `CasaEngine.Tests/Cutscenes/CutsceneSecondsEquivalenceTests.cs`, `CasaEngine.Tests/Cutscenes/StepsForPrecisionTests.cs`, `CasaEngine.Tests/Video/CameraTrackSecondsEquivalenceTests.cs` (nouveaux).
- Étapes :
  1. Directeur piloté à R ∈ {15, 24, 25, 30, 50, 60} : `WaitFrames` N contre `Wait` fl32(N / R), N aux bornes de la vérification (30 727 et 30 728, 25 613 et 25 614, 49 152 et 49 153) et à 1, 2, 59, 60, 61, 3600 ; consigner les écarts d'aujourd'hui.
  2. Directeur du monde, pas fixe de **166 667 ticks** (le pas réel, `DisplayRateSettings.ToTicks`) et delta fl32(1/60) : `WaitFrames` N contre `Wait` N / 60 ; `FadeScreenFrames` N contre `FadeScreen` explicite N / 60 en comparant la valeur posée à chaque mise à jour, la mise à jour de fin **et la mise à jour où démarre l'action suivante** (R7) ; N ∈ {0, 1, 2, 30, 60, 109, 241, 482, 497, 600, 692, 964, 3600}.
  3. Pistes caméra : pour n / d ∈ {15/1, 24/1, 30/1, 60/1, 30000/1001} et S ∈ {15, 30, 60}, pas d'apparition de chaque clé et pas de fin d'une piste `step`, `linear` et `hermite` pilotée ; en autonome aux deux deltas, mise à jour d'apparition de chaque clé et de fin ; sur l'horloge d'une vidéo de même cadence, clé de chaque image.
  4. Écrire les écarts mesurés sous la tâche.
- Validation : `dotnet test --filter` des nouveaux tests ; ils décrivent l'état d'aujourd'hui (les cas d'écart sont marqués comme tels).
- Commit : `test(cutscenes): characterize frame-counted durations and camera track keys`
- **Fait (2026-12-23)** : `StepsForPrecisionTests` (3 tests), `CutsceneSecondsEquivalenceTests` (4 tests, 26 cas du monde), `CameraTrackSecondsEquivalenceTests` (3 tests, 45 cas pilotés, 16 autonomes, 5 cadences de vidéo) : 119 cas, tous verts. Suite complète sans `--no-build` : 15 163 / 15 163, 0 échec. Écarts mesurés aujourd'hui :
  - **Directeur piloté** : `WaitFrames` N et `Wait` (float) N / R finissent au même pas pour N ∈ {0, 1, 2, 59, 60, 61, 3600} et R ∈ {15, 24, 25, 30, 50, 60} ; `StepsFor` donne N jusqu'à 30 727 (R = 15, 30, 60), 49 152 (24), 25 613 (25, 50), et N + 1 juste au-dessus ; à 25 614 pas, `Wait` dure un pas de plus à R = 25 et 50, comme prévu.
  - **Directeur du monde** (166 667 ticks, puis fl32(1/60)) : `WaitFrames` et `FadeScreenFrames` tiennent leur contrat (action suivante à la mise à jour N + 1, fondu fini à N). `Wait` N / 60 finit une mise à jour plus tard pour N ∈ {692, 964, 3600} (les deux deltas) et N ∈ {109, 241} (fl32(1/60)) ; le `FadeScreen` explicite finit, et l'action suivante démarre, une mise à jour plus tard pour N ∈ {241, 692, 964, 3600} (ticks) et N ∈ {60, 109, 241, 692, 964, 3600} (fl32(1/60)). **L'alpha diffère d'au plus 1 (un pas de l'alpha 8 bits)** à quelques mises à jour (au plus 7 pour un N), même quand les fins coïncident : le delta n'est pas exactement 1/60 et les deux rampes arrondissent différemment ; ce n'est pas un écart d'accumulation, et T1.5 le garde (tolérance de 1 sur l'alpha, fins et débuts sans écart).
  - **Pistes caméra** : le code v1 suit exactement la règle rationnelle (apparition de la clé f au pas ⌈f d S / n⌉, fin au pas ⌈(L + 1) d S / n⌉ − 1 ; en autonome, mise à jour ⌈f d / (n δ)⌉ et fin à ⌈(L + 1) d / (n δ)⌉), position lue dans le composant, arrondi `double` de `PositionAtStep` compris (R12) : **aucun écart** pour n / d ∈ {15, 24, 30, 60, 30000/1001}, S ∈ {15, 30, 60}, `step`, `linear` et `hermite`, ni en autonome aux deux deltas jusqu'à la clé 899 (3600 mises à jour à 15 images par seconde). Les 216 000 mises à jour restent à T1.7. Sur l'horloge d'une vidéo, la clé de chaque image est déjà fixée par `CameraTrackComponentGpuTests` ; les instants des images, en `double`, sont à plus d'une microseconde les uns des autres jusqu'à 216 000 images pour les cinq cadences (argument de R12).

### ✅ T0.3 — Deux ADR (ADR-0392 et ADR-0393)

- Objectif : D19.
- Fichiers : `docs/decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md`, `docs/decisions/0393-camera-track-keys-are-seconds.md` (nouveaux), `docs/decisions/README.md`.
- Contenu de la première : contexte (inventaire A à E, ADR-0088, ADR-0172, ADR-0304, ADR-0340, ADR-0341, ADR-0388) ; équivalent moderne avec URL ; D1 à D3, D5 à D18 ; la demande de l'auteur citée mot pour mot et datée (D12) ; ce qu'elle remplace : l'unité image d'ADR-0088 et d'ADR-0172, ADR-0341 P18 et l'étape 3 d'ADR-0341 ; l'amendement d'ADR-0304 P2 (D7, avec la borne) ; D8 et sa portée sur toutes les coroutines ; D22 et D29 (clés `layer` et `sort_order` de `FadeScreen`, absent = ordre déduit de `Layer` ; la forme couleur seule ne pose ni `Layer` ni `SortOrder` et hérite de ceux d'un `FadeScreen` explicite précédent), en renvoyant à l'ADR de l'ordre des couches d'écran du plan BelowUI (ADR-0391, ex-0364) ; conséquences (format v2, rupture d'API annoncée par ADR-0341, échelle de temps appliquée aux anciennes attentes sur le directeur du monde, facteur R′/60 de D5).
- Contenu de la seconde : D4, D20, D21 et D23 à D28 (points O16 à O21 approuvés par PV2) ; la preuve de la section « Correspondance » ; ce qu'elle remplace dans ADR-0266 (« sampled by frame index »), ADR-0348 (tangentes par image), ADR-0350 D7 (position en images) et ADR-0352 P2 et P3 (position en images) ; ADR-0369 et ADR-0370 (lectures des pistes au temps de rendu et aux commits) relues pour toute position en images ; conséquences (rupture d'API de `CameraTrackAsset`, piste et vidéo de cadences différentes).
- Validation : skill `adr` ; contrôle des index et des liens.
- Commit : `docs(decisions): record seconds-only cutscene durations and camera track keys`
- **Fait (2026-12-23)** : ADR-0392 et ADR-0393 écrites (`Proposed`) d'après D1 à D29, avec les mesures de T0.2 ; index mis à jour (deux lignes, et « amended by » ajouté dans la colonne d'état de l'index pour ADR-0088, ADR-0172, ADR-0266, ADR-0304, ADR-0340, ADR-0341, ADR-0348, ADR-0350, ADR-0352, ADR-0369 et ADR-0370, comme l'index le fait déjà ; les fichiers de ces ADR ne sont pas modifiés). ADR-0369 et ADR-0370 relues : elles échantillonnent la piste à une position fractionnaire en images, donc ADR-0393 les amende sur l'unité. Base : la branche contient aussi `932d703f9` (fusion `6b4e16a7d`, demandée par le coordinateur), sur laquelle `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` compilent sans erreur et la suite complète passe (15 284 / 15 284). Portage Python de `check-docs` : 831 fichiers, 2508 liens, 0 violation.

---

## Phase 1 — Runtime

**Ordre d'exécution (décision du coordinateur, 2026-12-23)** : T2.1 est faite après T1.2 et avant T1.3, avec le même contenu. T1.3 retire les types des actions en images et `StartFadeFrames`, que six fichiers de `CasaEngine.EditorServices` utilisent encore (`CutsceneActionSummary`, `CutsceneActionPropertyEditor`, `CutsceneActionCatalog`, `CutsceneActionDuration`, `CutsceneReadOnlyDocumentBuilder`, `CutsceneTimelineProjection`) ; faite avant T2.1, T1.3 ne compilerait pas. Avant T1.3, vérifier aussi que les samples et les démos (fichiers `.cutscene` et usages C# des types retirés et de `StartFadeFrames`) sont migrés, pour que les deux solutions compilent à chaque commit.

**T1.6 et T1.7 en un seul commit (décision du coordinateur, 2026-12-23)** : T1.6 retire l'API en images de `CameraTrackAsset` (`Frame`, `LastFrame`, `FrameRateNumerator`, `FrameRateDenominator`, les deux `TrySample`), et ses appelants (`CameraTrackComponent` : autonome, horloge d'une vidéo, `PoseDriven`, rendu ; `CutsceneDrivenCameraDemo` ; les tests) ne passent en secondes qu'en T1.7 : faite seule, T1.6 ne compilerait pas. Des membres en images temporaires, qui devraient lever une exception pour un v2 sans `frame_rate`, n'apporteraient rien. Les deux tâches sont donc faites ensemble, dans un seul commit dont le message décrit les deux parties ; les validations des deux tâches restent dues et leurs notes restent séparées. Revue des tâches restantes pour le même problème : aucune autre ne casse le build seule (T2.2 dépend de T1.1, T2.4 de T1.6, T3.1 de T2.4, déjà dans cet ordre). Une conséquence de l'ordre sans changement de contenu : T2.1 étant faite avant T1.8, la ligne `sort_order` de `FadeScreen` dans `CutsceneActionPropertyEditor`, sa propriété dans `CutsceneReadOnlyDocumentBuilder` et son résumé dans `CutsceneActionSummary`, prévus « si T1.8 est faite » en T2.1, sont faits en T1.8.

### ✅ T1.1 — `.cutscene` version 2 et mise à niveau v1 au chargement

- Objectif : `CutsceneAsset.CurrentVersion = 2` ; un v1 est transformé en JSON v2 avant la lecture.
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneAsset.cs`, `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs`, `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetUpgrader.cs` (nouveau, runtime), `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs` (refus de `frames_per_second` en v2), tests `CasaEngine.Tests/Cutscenes/CutsceneAssetUpgradeTests.cs` (nouveau) et fichiers d'exemple d'entrée et de sortie.
- Étapes :
  1. Version lue selon D18 ; constante `Version1FramesPerSecond = 60` et clé `frames_per_second` selon D5.
  2. `CutsceneAssetUpgrader.Upgrade(JObject source, out CutsceneUpgradeReport report)` : copie profonde, version 1 → 2, conversions dans tous les conteneurs (parcours des clés de conteneur relevées dans le sérialiseur au lancement) : `WaitFrames` N → `Wait` `seconds` = N / R ; `FadeScreenFrames` → `FadeScreen` explicite avec les mêmes `from`, `to`, `layer`, `blend_mode`, `wipe_edge`, `wipe_from`, `wipe_to` et `duration_seconds` = N / R ; secondes écrites selon D16 ; le rapport donne la cadence, sa source et le nombre d'actions converties.
  3. Actions non convertibles selon D6.
  4. `Load` appelle la mise à niveau pour un v1 et garde `CutsceneAsset.UpgradedFrom` (lecture seule, non sérialisé) ; un v2 n'est pas transformé ; une version > 2 reste refusée.
- Validation : tests (chaque action, conteneurs imbriqués, cadence par clé et par défaut, `frames_per_second` refusé en v2, version absente, `schema_version` seul, actions non convertibles une par clé manquante ou mal formée, version 2 inchangée, version 3 refusée) ; aller-retour v1 → chargement → sauvegarde → JSON v2 ; recharger et ressauver redonne le même JSON octet pour octet ; build et tests.
- Commit : `feat(cutscenes): upgrade version 1 cutscene files to seconds on load`
- **Fait (2026-12-23)** : `CutsceneAssetUpgrader` (runtime, public) lit la version (`version`, puis `schema_version`, sinon 1), fait une copie profonde, passe `version` et `schema_version` à 2, retire `frames_per_second` et convertit `WaitFrames` et `FadeScreenFrames` dans `root_action` et dans chaque tableau `actions`, à toute profondeur. Les causes de refus sont celles du sérialiseur (`ReadNumber`, `ReadInteger`, `ReadEnum` et `ReadColor` passés de `private` à `internal`). Une cadence invalide est une erreur du validateur, et aucune action n'est alors convertie. `frames_per_second` en v2 est une erreur du validateur. `CutsceneAsset` porte `UpgradedFrom`, `UpgradeReport` et `FramesPerSecondError` (non sauvés). Écarts : les fichiers d'exemple d'entrée et de sortie sont écrits dans le test (`CutsceneAssetUpgradeTests`, chaînes v1 et v2 comparées par `JToken.DeepEquals`), pas en fichiers séparés. Une action non convertible reste telle quelle dans le JSON mis à niveau, et sa cause est dans `UpgradeReport.NotConverted`. Après T1.3, son type est inconnu et la sauvegarde n'en garde que le type (perte de clés) : T2.2 doit en tenir compte. Tests existants adaptés : `FrameCutsceneActionsTests`, `CutsceneRolesTests` et `CutsceneTimelinePanelTests` (fixtures passées en version 2), `CameraTrackCutsceneActionTests` (attend `CutsceneAsset.CurrentVersion`), et `CutsceneSaveFingerprintTests` (12 empreintes reprises : pour chaque fichier, le texte sauvé avec `version` et `schema_version` remis à 1 redonne l'ancienne empreinte, donc le seul changement est le numéro de version). Validation : `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` compilent sans erreur ; suite complète 15 314 / 15 314 (un premier passage avait vu échouer `OpenAlCallbackDeviceLossTests`, un test de temps sans lien avec T1.1, qui passe au second) ; portage Python de `check-docs` : 831 fichiers, 2508 liens, 0 violation.

### ✅ T1.2 — Migration des utilisateurs restants des actions en images

- Objectif : plus aucun test, démo ni sample n'utilise `WaitFrames`, `FadeScreenFrames` ou `StartFadeFrames`, sauf les tests supprimés en T1.3 avec ces API ; le build reste vert car les types existent encore.
- Fichiers : D1 et les tests de D5 (liste de T0.1) qui ne testent pas les actions ou la rampe en images elles-mêmes, dont `ScreenEffectServiceTests` et `ScreenTransitionMaskTests` pour ces cas.
- Étapes : règle d'ADR-0341 étape 2 : `WaitFrames` N sur un directeur piloté → `Wait` N / `StepsPerSecond` ; attente infinie → `WaitSignal` jamais signalé ; ailleurs `Wait` en secondes ; `FadeScreenFrames` → `FadeScreen` explicite ; `StartFadeFrames(…, 0, …)` → `SetOverlay` ou `StartFade(…, 0f, …)`. Les assertions de pas ne changent pas.
- Validation : build ; tests ; démo d'horloge pilotée lancée une fois (journal identique à la référence notée avant la tâche).
- Commit : `refactor(cutscenes): move the remaining frame-counted users to seconds`
- **Fait (2026-12-23)** : D1 converti (`Wait` de `PlacementWaitSteps / (float)StepsPerSecond` et `PlacementHoldSteps / (float)StepsPerSecond` s, soit 10 et 20 pas à 15 par seconde). Tests runtime convertis en `Wait` de N / R s, R étant la cadence du directeur piloté du test (`CameraShotCutsceneActionTests` à 30, `ManualClockCameraTrackTests` à 10, `ManualClockPlacementCutTests`, `ManualClockPlacementClipCutTests`, `ManualClockRenderInterpolationTests` et `SkinnedMaterialRenderClockBaselineTests` à 15), sans changer une assertion de pas. Dans `ScreenEffectServiceTests`, les tests qui posent seulement un volet (`EveryOtherOverlay_ResetsTheCoverageToTheWholeView` pour ses poses, `GetCoveredArea_*`) passent à `StartFade(…, 0f, …)`. `EditorAutomationOptionsTests` lit `--cutscene-add-action Wait`. Restent pour T1.3 les tests qui prouvent les actions ou la rampe en images elles-mêmes : `FrameCutsceneActionsTests`, `CutsceneSecondsEquivalenceTests` (comparaison images contre secondes), le refus de `FadeScreenFrames` sur un directeur piloté (`ManualClockCutsceneDirectorTests`), les tests `StartFadeFrames_*`, `WipeFrames_*`, `*FrameRamp*` et les lignes en images de `RampSerial_ChangesWithEveryOverlayRampAndClear`, de `EveryOtherOverlay_…` et de `ScreenTransitionMaskTests`. Les tests de l'éditeur sont pour T2.1 et T2.3. Validation : `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` compilent sans erreur ; tests ciblés 475 / 475 ; suite complète 15 314 / 15 314, aucun test ignoré (un premier passage, lancé à tort pendant un `REPLAY` d'un autre worker, avait vu échouer le test de temps `OpenAlCallbackDeviceLossTests`) ; portage Python de `check-docs` : 831 fichiers, 2508 liens, 0 violation. Démo : la référence, lancée avant le changement (11:10, `CASAENGINE_PLACEMENT_CUT_SAMPLE=1`), écrit `[PlacementCut] placement at step 10` à chacune de ses 7 lectures, sans erreur. Un premier lancement après le changement (11:37) n'a écrit aucun journal : depuis 11:08, la session Windows manquait d'objets USER (plus de 51 000, presque tous dans des processus étrangers) et les fenêtres OpenGL ne démarraient pas (constat du coordinateur). Relancée à 12:16:44, avec 25 305 objets USER dans la session (seuil du coordinateur : 30 000), la démo a chargé ses assets et fait tourner sa boucle de jeu. Son journal est identique à la référence, horodatages et GUID d'entités mis à part : `placement at step 10` à chacune de ses 7 lectures, sans erreur.

### ✅ T1.3 — Suppression des actions et de l'API en images

- Objectif : étape 3 d'ADR-0341 (D12).
- Fichiers : A1 à A7, B1, B2, B4 ; `FrameCutsceneActionsTests.cs` (supprimé, ses cas utiles déplacés dans les tests d'équivalence) ; cas de rampe en images de `ScreenEffectServiceTests.cs` supprimés.
- Étapes : supprimer classes, constantes, branches du sérialiseur, de la fabrique, du validateur et du directeur, et `StartFadeFrames` avec ses champs ; un v2 qui contient `WaitFrames` ou `FadeScreenFrames` se lit comme un type inconnu, avec une erreur qui nomme le remplaçant et la mise à niveau v1 ; les tests d'équivalence comparent un v1 mis à niveau à un v2 écrit à la main (mêmes pas, mêmes valeurs, même mise à jour de début de l'action suivante).
- Validation : build sans CS0618 ; tests ; recherche à bornes de mot de la validation globale.
- Commit : `feat(cutscenes): remove the frame-counted actions and screen fade frames API`
- **Fait (2026-12-23, après T2.1)** : avant de commencer, aucun `.cutscene` du dépôt n'avait d'action en images ni de clé `frames`, et aucun code hors des tests (démos, samples, éditeur) n'utilisait les types retirés ni `StartFadeFrames`. Retirés : `WaitFramesCutsceneActionData`, `FadeScreenFramesCutsceneActionData`, les constantes `CutsceneActionTypes.WaitFrames` et `FadeScreenFrames`, leurs branches du sérialiseur (écriture, aiguillage, `LoadWaitFrames`, `LoadFadeScreenFrames`, `ReadFrames`), de la fabrique de coroutines et de `CutsceneDirector.GetWorldTimeReason`, la validation des images (`ValidateFrames`, `DeprecatedFramesMessage`, la surcharge de `ValidateWipe`), et, dans `ScreenEffectService`, les deux `StartFadeFrames`, `_fadeFrameCount`, `_fadeFrameStep` et la branche en images d'`Update`. La doc XML qui les citait est réécrite. `CutsceneAssetUpgrader` ne dépend que des noms des types et des lecteurs génériques du sérialiseur : la mise à niveau v1 reste entière. Validation : un `WaitFrames` ou un `FadeScreenFrames` se lit comme un type inconnu, dont l'erreur nomme le remplaçant en secondes et la mise à niveau v1. Pour une action v1 non convertible (D6), `CutsceneValidator` ajoute, à son chemin, l'erreur du rapport de mise à niveau (cause et conversion attendue). Tests : `FrameCutsceneActionsTests` supprimé. Ses contrats d'exécution passent dans `CutsceneSecondsEquivalenceTests`, réécrit : un v1 mis à niveau contre un v2 écrit à la main, sur un directeur piloté (R ∈ {15, 24, 25, 30, 50, 60}, N jusqu'à 3600 et 25 614) et sur le directeur du monde (aux deux deltas : mêmes mises à jour de fin et de début de l'action suivante, mêmes alphas, mêmes couvertures d'un volet, fondu sans service fini à la première mise à jour). Les valeurs mesurées en T0.2 sont gardées, et l'alpha est comparé à la rampe en images recalculée dans le test, avec les mêmes sommes d'écarts qu'en T0.2. Cas de rampe en images de `ScreenEffectServiceTests` supprimés (`StartFadeFrames_*`, `WipeFrames_*`, `*FrameRamp*`), lignes en images de `RampSerial_…`, `EveryOtherOverlay_…` et `ScreenTransitionMaskTests` retirées ou passées en secondes. `ManualClockCutsceneDirectorTests` n'a plus le refus de `FadeScreenFrames`. Les tests de mise à niveau attendent un type inconnu pour une action non convertie, ainsi que les deux erreurs ; un test vérifie qu'une action en images dans un v2 est un type inconnu qui nomme son remplaçant. Les listes de types des tests de l'éditeur n'ont plus de filtre. Incident : un redémarrage de la machine (12:54) puis un arrêt de session ont laissé six fichiers de test remplis d'octets nuls ; ils ont été remis à `HEAD` et leurs modifications refaites. Risque gardé pour T2.2 : sauvé depuis l'éditeur, un type inconnu ne garde que son type. Validation : `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` compilent sans erreur, sans avertissement CS0618 sur ces API (le seul CS0618 du build, `RenderTarget2D.IsContentLost`, existait déjà) ; tests ciblés (cutscenes, effets d'écran, services et timeline de l'éditeur) 2 784 / 2 784. Un premier passage de la suite complète a vu planter son hôte de test après 12 535 tests réussis, au milieu des fuites d'objets USER de la machine ; relancée avec `SDL_JOYSTICK_RAWINPUT=0` pour ce seul processus (consigne du coordinateur) et `--blame`, la suite complète passe : 15 228 / 15 228, aucun test ignoré. La recherche à bornes de mot de la validation globale ne trouve plus, dans le code et les samples, que `CutsceneAssetUpgrader`, le message du validateur qui nomme le remplaçant, et les tests (`CutsceneAssetUpgradeTests`, `CutsceneSecondsEquivalenceTests`, les deux noms refusés de `CutsceneActionCatalogTests`) ; la documentation Markdown relève de T3.2. Portage Python de `check-docs` : 831 fichiers, 2508 liens, 0 violation.

### ✅ T1.4 — Pas exacts des durées en secondes

- Objectif : D7.
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs` (`StepsFor`), `StepsForPrecisionTests.cs`, `ManualClockCutsceneDirectorTests.cs`.
- Étapes : tolérance de D7 ; tests pour R ∈ {15, 24, 25, 30, 50, 60} aux bornes mesurées, à 3 × 10⁶ et juste au-dessus des seuils mesurés (± 1 pas attendu, documenté) ; pas tenu, plusieurs `Step()` par image, durée nulle.
- Validation : build ; tests ; les écarts consignés en T0.2 sous 3 × 10⁶ disparaissent.
- Commit : `fix(cutscenes): keep exact step counts for second durations stored as float`
- **Fait (2026-12-23)** : `CutsceneDirector.StepsFor` prend la tolérance de D7, ε = 0,001 + x × 2⁻²² avec x = s × R, en deux constantes nommées ; sa doc XML donne la borne (exact jusqu'à 3 × 10⁶ pas à toute cadence, un pas de moins possible au-delà, rien à faire au-delà de 2²³ pas). `StepsForPrecisionTests` est réécrit : pour R ∈ {15, 24, 25, 30, 50, 60}, la valeur à 3 × 10⁶, la dernière valeur exacte mesurée (3 731 367 à 15, 30 et 60 ; 3 665 821 à 24 ; 3 403 682 à 25 et 50) et, juste au-dessus, un pas de moins ; chaque N de 1 à 3 × 10⁶ redonne N à chaque cadence ; une durée en `double` de N / R redonne N ; une durée un peu au-dessus d'un pas dure le pas suivant ; une durée nulle, négative ou minuscule dure un pas. Ces bornes sont celles de la simulation `float` faite avant le code : toutes les erreurs au-delà sont de −1 pas, jamais plus. `ManualClockCutsceneDirectorTests` gagne un test : un `Wait` nul laisse l'action suivante tourner au même pas, et un `Wait` de 25 614 pas à 25 pas par seconde (un pas de trop avant D7) finit au pas 25 614, avec des images qui tiennent le pas (le monde avance, aucun `Step()`) et d'autres qui font trois `Step()`. L'écart consigné en T0.2 disparaît : dans `CutsceneSecondsEquivalenceTests`, un `Wait` de 25 614 pas dure 25 614 pas à toutes les cadences, mis à niveau ou écrit à la main (25 615 avant à 25 et 50). Validation : `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` compilent sans erreur ; tests des cutscenes 1 360 / 1 360 ; suite complète (`SDL_JOYSTICK_RAWINPUT=0`) 15 232 / 15 233, le seul échec, `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_game_commands_beyond_the_ring_capacity_do_not_wait_and_the_backend_stays_available` (une commande a attendu 39 ms, test sensible au timing, sans lien avec les cutscenes), passe seul trois fois sur trois ; portage Python de `check-docs` : 831 fichiers, 2508 liens, 0 violation.

### ✅ T1.5 — Précision des durées en secondes sur le directeur du monde

- Objectif : D8.
- Fichiers : `CasaEngine/Framework/Scripting/Coroutines/WaitForSeconds.cs`, `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs` (accumulation interne en `double`, fin à 10⁻⁶ s près) ; tests.
- Validation : cas de T0.2 étape 2 sans écart de mise à jour de fin ni de début de l'action suivante, aux deux deltas, jusqu'à N = 3600 pour la rampe et 216 000 pour `Wait` ; l'alpha reste à 1 près de celui de `FadeScreenFrames`, comme mesuré en T0.2 ; tests d'allocation existants ; build ; tests.
- Commit : `fix(coroutines): accumulate second waits and screen fade ramps in double precision`
- **Fait (2026-12-23)** : `WaitForSeconds` garde son reste en `double` (fin à 10⁻⁶ s près, comme avant ; `RemainingTime` reste un `float`, arrondi du reste) ; la rampe en secondes de `ScreenEffectService` garde son temps écoulé en `double` et finit à 10⁻⁶ s près de sa durée (`FadeCompletionEpsilon`), ce qu'elle ne faisait pas. Aucune API ne change. `WaitForSecondsRealtime` n'est pas dans D8 et garde son reste en `float`, écrit dans `docs/engine/coroutines_specifications.md`. Tests : `SecondsPrecisionTests` (nouveau) : aux deux deltas (166 667 ticks et fl32(1/60)), chaque attente de N soixantièmes stockée en `float`, N de 0 à 3600, finit à la mise à jour N (au moins la première), et de même de 3600 à 216 000 par pas de 997 et à 215 999 et 216 000 ; chaque rampe de N soixantièmes, N de 1 à 3600, finit à la mise à jour N sur sa cible ; une attente de 600 000 s, qu'un reste en `float` ne ferait jamais décroître au delta de 1/60, finit. `CutsceneSecondsEquivalenceTests` sur le directeur du monde : aux deux deltas et pour les 13 durées de T0.2, le `WaitFrames` mis à niveau et le `Wait` écrit à la main font tourner l'action suivante à la mise à jour N + 1, et le `FadeScreenFrames` mis à niveau et le `FadeScreen` explicite finissent à la mise à jour N (au moins la première) avec l'action suivante à N + 1 : le contrat des actions en images retirées, sans les écarts d'une mise à jour mesurés en T0.2 (à 60, 109, 241, 692, 964 et 3600 soixantièmes selon le delta). L'alpha reste à 1 près de la rampe en images recalculée ; les sommes d'écarts changent (par exemple 3 au lieu de 6 à 600 soixantièmes au delta fl32(1/60)) et sont fixées dans le test. Validation : `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` compilent sans erreur ; tests ciblés (cutscenes, effets d'écran, masques, coroutines, précision) 1 524 / 1 524, dont les tests d'allocation de ces systèmes ; suite complète (`SDL_JOYSTICK_RAWINPUT=0`) 15 238 / 15 240 : les deux échecs, `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_…` (une commande a attendu) et `LoadTimeDiscardGameLoopTests.WithTheDiscard_NoFrameCatchesUp` (une mise à jour de plus, dépassement de `Thread.Sleep` noté dans le test), sensibles au timing d'une machine chargée et sans lien avec ces deux classes, passent seuls trois fois sur trois ; portage Python de `check-docs` : 831 fichiers, 2509 liens, 0 violation.

### ⏳ T1.6 — `.cameratrack` version 2 et mise à niveau v1 au chargement

- Objectif : D20, D21, D23, D24, D18 pour les pistes.
- Fichiers : `CasaEngine/Framework/Scene/Cameras/CameraTrackAsset.cs`, `CasaEngine/Framework/Scene/Cameras/CameraTrackAssetUpgrader.cs` (nouveau, runtime), `CasaEngine/Framework/Assets/Loaders/CameraTrackAssetLoader.cs` si nécessaire ; tests `CasaEngine.Tests/Scene/CameraTrackAssetTests.cs`, `CameraTrackAssetUpgradeTests.cs` (nouveau).
- Étapes :
  1. Lecture v2 : `time_seconds`, `duration_seconds`, `frame_rate` d'affichage, tangentes par seconde, Catmull-Rom espacé en secondes ; validation avec le nom de l'asset, l'index de la clé et le champ, comme aujourd'hui ; `frame` refusé en v2.
  2. Mise à niveau v1 → JSON v2 selon D21, avant la lecture ; `CameraTrackAsset.UpgradedFrom`.
  3. API (O17) : `CameraTrackKey.TimeSeconds`, `CameraTrackAsset.DurationSeconds`, `DisplayFrameRate` (facultative, numérateur et dénominateur), `TrySampleAt(double seconds, out CameraTrackPose)` ; `Frame`, `LastFrame`, `FrameRateNumerator`, `FrameRateDenominator` et les deux `TrySample` en images sont retirés, pour que le compilateur trouve chaque appelant (une surcharge `TrySample(double)` qui changerait d'unité sans changer de signature est exclue).
- Validation : tests d'entrée et de sortie (chaque interpolation, tangentes données et calculées, profondeur, version absente, v2 avec `frame` refusé, v2 sans `duration_seconds` refusé, `duration_seconds` < dernière clé refusé) ; mise à niveau en mémoire égale bit pour bit à la v2 écrite puis relue (`time_seconds`, `duration_seconds`, tangentes, R11) ; échantillonnage v1 et v2 équivalent aux instants de T0.2 étape 3 ; build ; tests.
- Commit : `feat(cameras): key camera tracks in seconds and upgrade version 1 tracks on load`

### ⏳ T1.7 — Lecture des pistes en secondes : autonome, vidéo, directeur piloté, rendu

- Objectif : G6 à G10 selon la section « Correspondance », clés de piste.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/CameraTrackComponent.cs`, `CasaEngine.Demos/Demos/CutsceneDrivenCameraDemo.cs` ; tests G12 et `CameraTrackSecondsEquivalenceTests.cs`.
- Étapes : autonome (instant et fin à 10⁻⁶ s près) ; horloge d'une vidéo (instant de l'image et `PositionSeconds`) ; `PoseDriven` (pas → secondes, ε_k = 10⁻⁶ pas, fin à `DurationSeconds`) ; présentation et lecture au temps de rendu en secondes (ADR-0350 D7) ; aucun calcul nouveau par image qui alloue.
- Validation : tests d'équivalence de T0.2 étape 3 sans écart dans la borne prouvée (numérateur ≤ 10⁵, x ≤ 10⁹ pas), comparés au code v1 réel (R12) ; `RetainTerminalTrackFollow`, posé à la fin pilotée (`CameraTrackComponent.cs:454-461`), suit la nouvelle fin sans autre changement, vérifié par les tests de suivi existants ; tests de suivi et d'interpolation de rendu existants ; démo de caméra pilotée lancée une fois ; build ; tests.
- Commit : `feat(cameras): play camera tracks on seconds with exact steps on a game-driven director`

### ⏳ T1.8 — Couche et ordre d'écran sur `FadeScreen` en secondes

- Objectif : D22 ; aucune capacité de `FadeScreenFrames` ne se perd.
- Préalable : `ScreenEffectService.SortOrder` est dans la base de la branche (fusion de `chantier/screen-effect-belowui-coverage`). Sinon la tâche passe en ⚠️ Blocked avec la question dans « Points ouverts » ; les autres tâches n'en dépendent pas.
- Fichiers : `CasaEngine/Framework/Cutscenes/FadeScreenCutsceneActionData.cs` (`SortOrder`, `int?`), `Serialization/CutsceneAssetJsonSerializer.cs` (clé `sort_order`, écrite seulement quand elle est donnée), `CutsceneValidator.cs` (entier de 32 bits ; mal formé = erreur qui nomme l'action et la clé), `CutsceneActionCoroutineFactory.cs` (forme explicite : pose `SortOrder` puis `Layer` à son démarrage) ; si `chantier/screen-fade-game-clock` est déjà fusionnée, `CutsceneSteppedScreenFade.cs` pose aussi l'ordre à son premier pas ; `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` (la forme couleur seule ne pose ni `Layer` ni `SortOrder` et en hérite, D29) ; tests.
- Validation : tests (sans `sort_order` : `SortOrder` null posé, même image qu'aujourd'hui ; avec `sort_order` : `SortOrder` posé, sous les deux types de caméra, ordre de dessin tenu avec les ordres nommés `Veil`, `Screen2D`, `Interface` ; un fondu précédent avec un ordre ne fuit pas dans un fondu sans clé ; `sort_order` non entier ou hors de `int` refusé ; aller-retour du JSON ; un `FadeScreenFrames` v1 mis à niveau n'a pas de `sort_order` ; un `FadeScreen` explicite avec `sort_order` puis un `FadeScreen` couleur seule : la forme couleur seule garde le `Layer` et le `SortOrder` laissés, inchangés, D9 et D29) ; build ; tests.
- Commit : `feat(cutscenes): let a seconds screen fade choose its screen layer order`

---

## Phase 2 — Éditeur

### ✅ T2.1 — Services d'édition des cutscenes en secondes

- Objectif : C1 à C7.
- Fichiers : `CutsceneActionCatalog.cs`, `CutsceneActionDuration.cs`, `CutsceneActionPropertyEditor.cs`, `CutsceneActionSummary.cs`, `CutsceneReadOnlyDocumentBuilder.cs`, `CutsceneTimelineProjection.cs`, doc XML de `CutscenePlacement.cs`, `CutsceneGroupEdit.cs` ; leurs tests (D5 de l'inventaire).
- Étapes : retirer l'unité `Frames` et les deux actions ; plus aucun élément « estimé » pour une durée en images ; la constante 60 est décrite comme cadence d'aimantation et d'affichage ; si T1.8 est faite, ligne `sort_order` (entier facultatif, bouton `x` qui le remet à absent) de `FadeScreen` dans `CutsceneActionPropertyEditor.cs`, propriété dans `CutsceneReadOnlyDocumentBuilder.cs`, ordre dans le résumé de `CutsceneActionSummary.cs` quand il est donné.
- Validation : build éditeur ; tests des services.
- Commit : `refactor(editor): edit every cutscene duration in seconds`
- **Fait (2026-12-23, avant T1.3 sur décision du coordinateur)** : `CutsceneActionCatalog.Create` refuse `WaitFrames` et `FadeScreenFrames` (`ArgumentException`, comme un type inconnu). `CutsceneActionPropertyEditor`, `CutsceneActionSummary`, `CutsceneReadOnlyDocumentBuilder` et `CutsceneTimelineProjection` n'ont plus de branche pour ces deux actions, donc plus aucun élément « estimé » pour une durée en images (`IsEstimated` reste pour une durée non mesurée). `CutsceneDurationUnit` ne garde que `Seconds` : la signature de `TryGetProperty` ne change pas (pas de renommage d'API publique), et un redimensionnement écrit toujours des secondes alignées sur 1/60 s. Écart à C2 : `AlignToFrames`, public, est gardé. Il ne compte plus une durée en images mais le nombre de pas d'aimantation de 1/60 s, que `AlignSeconds` utilise ; sa doc XML le dit. Docs XML de C7 réécrites (cadence d'aimantation et d'affichage : `CutsceneTimelineProjection.FramesPerSecond`, `CutscenePlacement.FramesPerSecond`, `CutsceneActionDuration.FramesPerSecond`, `CutsceneGroupEdit`), ainsi que `CutsceneTimelineItem.IsEstimated` et `CutsceneAssetInspectorPanel.ResizeActionTo`. T1.8 n'est pas faite : pas de ligne `sort_order`. Tests : les listes de types des tests de l'éditeur (`CutsceneActionCatalogTests`, `CutsceneActionPropertyEditorTests`, `CutsceneActionPropertyMetadataTests`) écartent les deux actions jusqu'à T1.3, qui retire leurs constantes. Les cas en images sont supprimés (`Build_ShowsTheFieldsOfTheFrameActions`, `TheEndOfAWaitFrames_IsACandidate`, `Frames_AreConvertedAtSixtyPerSecond_AndEstimated`, `DraggingTheRightEdgeOfAWaitFrames_WritesANumberOfFrames`), ou convertis en secondes quand ils couvrent un comportement qui reste : redimensionnement d'un `Wait` à 0,26 s → 16/60 s ; `FadeScreen` explicite à volet, dont seule la durée change ; analyse d'un entier sur `Repeat.count`. Validation : `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` compilent sans erreur ; tests ciblés de l'éditeur 1 339 / 1 339 ; suite complète 15 284 / 15 285, lancée verrou absent et sans autre testhost de `CasaEngine.Tests`. Le seul échec, `GroundRegionEventTests.ARemovedRegionRaisesAnExit_AndKeepsItsPlaceInTheOrder` (« Character controller must be attached to an entity »), est hors des cutscenes : sa classe passe seule trois fois sur trois (15 / 15), donc l'échec dépend de l'ordre ou du parallélisme de la suite ; il est signalé au coordinateur. Portage Python de `check-docs` : 831 fichiers, 2508 liens, 0 violation.

### ⏳ T2.2 — Ouverture d'un `.cutscene` v1, avis et réécriture en v2

- Objectif : D2 et D11 côté éditeur.
- Fichiers : chargement du document de cutscene (lus au lancement : `CutsceneEditSession.cs`, `CutsceneLoadFidelity.cs`, `CutsceneSaveGuard.cs`, `EditorAssetWriterService.cs`), panneau qui affiche l'état du document ; tests.
- Étapes : la fidélité compare le JSON **mis à niveau** à la sauvegarde ; un document ouvert depuis un v1 est marqué modifié et affiche « Upgraded from version 1 at <R> frames per second (<source>); save to write version 2. » ; rien n'est écrit sans sauvegarde de l'auteur ; la sauvegarde écrit la v2 ; la réouverture n'affiche plus d'avis ; les compagnons de `CutsceneBindingSlots` sont mis à niveau en mémoire et jamais réécrits.
- Validation : tests (ouvrir un v1 → modifié, avis, aucune perte ; sauver → JSON v2 attendu ; rouvrir → aucun avis ; compagnon v1 → lu, fichier inchangé) ; build ; capture de l'avis (T4.1).
- Commit : `feat(editor): upgrade version 1 cutscenes on open and save them as version 2`

### ⏳ T2.3 — Timeline et lignes en secondes

- Objectif : C8 à C10 vérifiés : toute ligne de durée et toute barre de la timeline sont en secondes ; les images ne servent qu'à l'aimantation, à l'affichage de la règle et au pas « +1 frame ».
- Fichiers : `CutsceneTimelinePanel.cs`, `CutsceneTimelineEditPolicy.cs`, `CutsceneAssetInspectorPanel.cs` si nécessaire ; `CutsceneTimelinePanelTests.cs`.
- Validation : tests de la timeline (redimensionner un `Wait` et un `FadeScreen` écrit des secondes alignées sur 1/60 s) ; build ; éditeur ouvert une fois.
- Commit : `test(editor): pin the cutscene timeline to seconds with frame snapping only`

### ⏳ T2.4 — Écriture des `.cameratrack` v2 par l'outillage

- Objectif : D2 pour les pistes, qui n'ont pas de document d'éditeur (G13, O19).
- Fichiers : `CasaEngine.EditorServices/Cameras/CameraTrackAssetJsonWriter.cs` (nouveau, côté outillage, AGENTS §9.9), une opération du pilotage à distance de l'éditeur qui réécrit en v2 une piste nommée ou toutes les pistes v1 du projet ouvert (fichiers lus au lancement : le serveur de pilotage d'ADR-0092 et sa documentation) ; tests.
- Validation : tests (v1 → réécrit → relu égal bit pour bit à la mise à niveau en mémoire, `double` en représentation aller-retour la plus courte, R11 ; `duration_seconds` toujours écrit, D23 ; v2 → réécrit à l'identique) ; build éditeur.
- Commit : `feat(editor): rewrite version 1 camera tracks as version 2`

---

## Phase 3 — Samples et documentation

### ⏳ T3.1 — Samples réécrits en version 2

- Objectif : D3, D4 de l'inventaire et G11.
- Fichiers : tous les `.cutscene` et `.cameratrack` de `Projects/` et des démos (liste par `fd -e cutscene -e cameratrack`) ; tests de garde (nouveaux) : chaque fichier de ces deux types du dépôt est en version 2 et ne passe pas par une mise à niveau.
- Étapes : `.cutscene` réécrits par l'éditeur (pilotage à distance : ouvrir, sauver) ou, si le pilotage ne couvre pas l'ouverture d'une cutscene, par le service d'écriture des assets dans un test d'outillage ; `.cameratrack` des démos par l'opération de T2.4 ; `orbit.cameratrack` et `orbit-smooth.cameratrack` par leur générateur `CasaEngine.Tests/Video/VideoCameraTrackSampleTrack.cs`, passé en v2, puisque `VideoCameraTrackSampleDataTests` les compare octet pour octet (T0.1) ; diff relu fichier par fichier (seuls la version, les durées et les instants convertis changent).
- Validation : tests de garde ; `TimedScreenSample` et `VideoCameraTrackSample` lancés une fois ; build ; tests.
- Commit : `chore(samples): rewrite the sample cutscenes and camera tracks as version 2`

### ⏳ T3.2 — Documentation

- Objectif : E1 à E8.
- Fichiers : la liste E ; en-têtes `Verified against` mis à jour.
- Validation : `bash Tools/check-docs.sh --strict` (ou contrôle à la main de ses règles, raison écrite).
- Commit : `docs(cutscenes): describe seconds-only durations, camera track keys and the version 1 upgrades`

---

## Phase 4 — Recette et vérification

### ⏳ T4.1 — Recette de l'auteur sur captures

- Objectif : montrer le résultat sans entrée synthétique.
- Étapes : éditeur lancé avec `--remote` ; un `.cutscene` v1 d'essai (copie temporaire hors du dépôt, avec un `WaitFrames` et un `FadeScreenFrames` avec volet) ouvert : captures par handle de la timeline en secondes, des détails du `Wait` et du `FadeScreen` mis à niveau et de l'avis ; sauvegarde ; capture après réouverture ; un `.cameratrack` v1 d'essai réécrit par l'opération de T2.4 ; captures de `TimedScreenSample`, `VideoCameraTrackSample` et de la démo de caméra pilotée aux mêmes instants qu'avant le chantier.
- Validation : captures et journaux rangés hors du dépôt, chemins notés ici ; tâche en 🧪 jusqu'à l'accord de l'auteur.
- Commit : `docs(tasks): record the cutscene seconds recipe captures`

### ⏳ T4.2 — Vérification indépendante

- Objectif : relecture du diff complet par un agent `verifier` (modèle opus) contre ce plan, les deux ADR et les règles moteur (formats, API publique, runtime et éditeur séparés, allocations), plus relance du build, des tests et des recherches de la validation globale.
- Validation : verdict écrit sous la tâche ; chaque écart corrigé dans un commit dédié ou noté en point ouvert.
- Commit : `docs(tasks): record the independent verification of cutscene seconds`

---

## Phase 5 — Alignement des autres branches (hors de cette branche)

### ⏳ T5.1 — `chantier/screen-fade-game-clock` alignée (session de cette branche)

- Objectif : D3. Exécutée sur sa branche, par sa session, après l'approbation de ce plan.
- Étapes : abandonner le pas à pas de `FadeScreenFrames` (commit `5e1c54435` et ses tests dans `ManualClockScreenFadeTests.cs`) ; rebaser sur le `main` intégré, dont la base `0dbbce38d` n'a ni ADR-0340, ni ADR-0341, ni ADR-0343 : **le pas à pas doit alors couvrir aussi la forme explicite de `FadeScreen` et son masque** (R9), ce qui n'est pas un petit diff ; garder `FadeScreen` (forme couleur seule et forme explicite) posé au pas avec F = `StepsFor(duration_seconds)`, la forme explicite posant à son premier pas `SortOrder` puis `Layer` comme D22 (si `SortOrder` est dans sa base) ; corriger ADR-0388 (D1 et D2 ne citent plus `FadeScreenFrames` ; la conséquence « la timeline montre encore `frames` à 60 par seconde » disparaît ; l'acceptation de la forme explicite sur un directeur piloté remplace son refus par ADR-0340, ce que l'ADR dit) ; tests en secondes : un `FadeScreen` de N / R s à R pas par seconde donne exactement les valeurs k / N d'ADR-0388 D2.
- Commit (sur cette branche) : `refactor(cutscenes): keep only second-based screen fades on a game-driven clock`

### ⏳ T5.2 — `chantier/screen-effect-belowui-coverage`

- Objectif : sa démo ne dépend pas de `StartFadeFrames` : les états posés « à 0 image » utilisent `SetOverlay` ou `StartFade(…, 0f, …)`. Son point O8 est tenu par D22 et T1.8 : aucune clé de cutscene n'est ajoutée sur sa branche. Note à transmettre à sa session ; aucun changement de code ici.

## Ordre de fusion

Revu le 2026-12-23 pour l'ordre explicite des couches d'écran : le plan BelowUI (`62f012b95`) fusionne avant `chantier/screen-fade-game-clock`, qui attend sa démo de flash (son O11), et livre `ScreenEffectService.SortOrder`, dont T1.8 dépend.

1. Intégration d'`origin/main` dans le `main` local (en cours, coordinateur) : apporte ADR-0340, ADR-0341, ADR-0343, ADR-0344 et la migration des démos et samples.
2. `chantier/screen-effect-belowui-coverage` : sa démo n'appelle pas `StartFadeFrames` (T5.2) ; recouvrement avec ce plan seulement textuel (`docs/engine/screen-effects.md`, `docs/decisions/README.md`, `docs/tasks/README.md`) ; elle apporte `SortOrder`.
3. `chantier/screen-fade-game-clock`, alignée par T5.1, avec `main` fusionné dedans comme le prévoit le plan BelowUI : elle donne le contrat de pas des fondus que ce chantier teste ensuite ; son fondu au pas pose aussi `SortOrder` s'il est donné (T5.1).
4. `chantier/cutscene-seconds` (ce plan), sur le résultat de 3. La fusion de `chantier/screen-effect-belowui-coverage` précède T1.8 : T1.8 n'est exécutée qu'après elle (R13).

**Inversions permises.** Si T5.1 n'est pas prête quand ce chantier l'est (R9), les étapes 3 et 4 s'inversent : ce chantier fusionne avant (le fondu explicite reste refusé sur un directeur piloté, comme sur `origin/main`), puis T5.1 se fait dessus, sans aucune trace de `FadeScreenFrames`, et son fondu au pas pose `SortOrder` puis `Layer` comme l'action du monde. Si le plan BelowUI n'est pas fusionné quand ce chantier l'est, seule T1.8 attend (⚠️ Blocked) ; le reste de ce chantier fusionne sans elle, puis T1.8 est faite dans un chantier court sur la base qui contient `SortOrder`. Les parties « pistes caméra » ne recoupent aucune autre branche en cours.

---

## Points ouverts

Aucun. O1 à O15 sont tranchés par CUTSCENE-SECONDS-PV (D5 à D19), O16 à O22 par CUTSCENE-SECONDS-PV2 et son addendum (D23 à D29), avec les réserves R10 à R13 appliquées. Une question qui apparaît pendant l'exécution s'écrit ici et met la tâche en ⚠️ Blocked.

## Hors périmètre

- Le convertisseur d'un jeu et son code : plan séparé côté jeu, qui écrit directement des secondes en version 2 pour les `.cutscene` et les `.cameratrack`.
- Les flipbooks, particules et autres clés de la section F.
- Le démarrage tardif de la forme couleur seule de `FadeScreen` (D9).
- Une cadence d'affichage par asset de cutscene (D15), un outil de réécriture en masse des cutscenes (D11), un éditeur de pistes caméra et la durée déclarée d'une piste dans la timeline (O20).
- Les plans et audits historiques de `docs/tasks/` et `docs/audits/`, et les ADR existantes, qui ne sont pas modifiés.
