# Restructuration des documents : tri des plans de `docs/tasks/`

Rapport de la tâche T1.1 de [docs-restructure-tasks.md](../tasks/docs-restructure-tasks.md), figé au 2026-11-30. Deux parties : le classement de chaque plan (règle P6 du plan), puis la copie mot pour mot de chaque cellule « Reste à faire » du tableau de `ai-agent/README.md` à `98ac0f57`, avant que l'index ne soit raccourci.

## Règle de classement

- **terminé** : aucune tâche non ✅ dans le plan, et la cellule du tableau dit le chantier fait sans nommer d'autre reste que l'archivage. Ces plans sont réduits à un résumé (T3.1).
- **actif** : le plan porte au moins une tâche ⏳, 🚧, 🧪 ou ⚠️, une case non cochée, ou n'a pas de statut de tâche (backlog).
- **à trancher** (point ouvert O1) : aucune tâche non ✅, mais la cellule nomme un reste (fusion, push, recette, ADR à valider) ou ne dit pas le chantier clos. Ces plans restent intacts ; l'auteur décide.

Les statuts sont comptés par script sur les titres de tâche et les lignes de tableau de tâches ; la cellule est celle du tableau, qui peut être plus ancienne que le dépôt.

## Classement

| Plan | Classe | ✅ | Non ✅ | Cases ouvertes | Preuve |
|---|---|---|---|---|---|
| `SCREEN_EDITOR_REFACTOR_TASKS.md` | actif | 0 | 0 | 0 | aucun statut de tâche lisible (backlog ou format ancien) ; voir la cellule |
| `animation-logical-end-clock-tasks.md` | à trancher | 4 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `animation2d-editor-agent-plan.md` | actif | 21 | 3 | 0 | tâches non ✅ dans le plan |
| `animation2d-modernization-tasks.md` | actif | 4 | 19 | 0 | tâches non ✅ dans le plan |
| `asset-handles-migration-tasks.md` | actif | 9 | 6 | 0 | tâches non ✅ dans le plan |
| `audio-modern-tasks.md` | actif | 49 | 16 | 0 | tâches non ✅ dans le plan |
| `audio-system-tasks.md` | actif | 26 | 4 | 0 | tâches non ✅ dans le plan |
| `bepu-physics-migration-tasks.md` | actif | 0 | 0 | 0 | aucun statut de tâche lisible (backlog ou format ancien) ; voir la cellule |
| `bound-screens-tasks.md` | actif | 20 | 1 | 0 | tâches non ✅ dans le plan |
| `camera-depth-range-tasks.md` | actif | 4 | 1 | 0 | tâches non ✅ dans le plan |
| `casaengine-mgui-backend-extensibility-tasks.md` | actif | 3 | 3 | 0 | tâches non ✅ dans le plan |
| `casaengine-mgui-renderer-tasks.md` | actif | 6 | 7 | 0 | tâches non ✅ dans le plan |
| `character-controller-tasks.md` | actif | 17 | 1 | 0 | tâches non ✅ dans le plan |
| `cutscene-editor-live-preview-tasks.md` | actif | 8 | 1 | 0 | tâches non ✅ dans le plan |
| `cutscene-implementation-plan.md` | actif | 15 | 2 | 0 | tâches non ✅ dans le plan |
| `data-driven-navigation-tasks.md` | actif | 8 | 1 | 0 | tâches non ✅ dans le plan |
| `demo-browser-split-tasks.md` | actif | 8 | 6 | 0 | tâches non ✅ dans le plan |
| `demos-camera-help-keyboard-tasks.md` | actif | 3 | 1 | 0 | tâches non ✅ dans le plan |
| `demos-main-menu-tasks.md` | actif | 10 | 1 | 0 | tâches non ✅ dans le plan |
| `docs-restructure-tasks.md` | actif | 3 | 17 | 0 | ce chantier |
| `draw-order-emissive-shadow-tasks.md` | à trancher | 4 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `e19g2a-psx-semi-tasks.md` | à trancher | 4 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `e19g2b-free-quads-tasks.md` | à trancher | 3 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `e19g2b2-corner-track-tasks.md` | à trancher | 2 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `e19g2c-backdrop-stp-tasks.md` | à trancher | 3 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `e19g2d-overlay-blend-tasks.md` | à trancher | 3 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `e19g2e-effect-quads-tasks.md` | à trancher | 2 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `e19h1b3-min-move-distance-tasks.md` | à trancher | 2 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `e19k2-layer-mask-tasks.md` | à trancher | 2 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `e19la-music-loop-start-tasks.md` | actif | 4 | 1 | 0 | tâches non ✅ dans le plan |
| `e19m2-cellular-binary-tasks.md` | à trancher | 3 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `e19m3-cellular-order-tasks.md` | à trancher | 4 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `e19s-virtual-resolution-tasks.md` | à trancher | 6 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `e19s2-ui-clip-view-space-tasks.md` | à trancher | 3 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `editor-default-names-tasks.md` | actif | 1 | 3 | 0 | tâches non ✅ dans le plan |
| `editor-mgui-dark-theme-plan.md` | actif | 32 | 2 | 0 | tâches non ✅ dans le plan |
| `editor-undo-redo-tasks.md` | actif | 11 | 14 | 0 | tâches non ✅ dans le plan |
| `editor-unsaved-documents-tasks.md` | actif | 5 | 4 | 0 | tâches non ✅ dans le plan |
| `field-move-to-contact-tasks.md` | terminé | 3 | 0 | 0 | cellule : seul reste nommé « l'archivage » |
| `field-movement-obstacles-tasks.md` | à trancher | 5 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `gameplay-mode-implementation-plan.md` | actif | 14 | 2 | 0 | tâches non ✅ dans le plan |
| `gltf-import-migration-tasks.md` | actif | 0 | 1 | 0 | tâches non ✅ dans le plan |
| `lighting-ambient-shadow-tasks.md` | à trancher | 10 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `low-latency-audio-output-tasks.md` | actif | 5 | 1 | 0 | tâches non ✅ dans le plan |
| `mgui-message-boxes-tasks.md` | actif | 5 | 5 | 0 | tâches non ✅ dans le plan |
| `mgui-native-dark-theme-plan.md` | actif | 10 | 2 | 0 | tâches non ✅ dans le plan |
| `mgui-slider-nonalloc-tasks.md` | actif | 16 | 1 | 0 | tâches non ✅ dans le plan |
| `offline-world-writer-tasks.md` | terminé | 3 | 0 | 0 | cellule : « il ne reste rien à faire, l'archivage de ce plan revient à l'auteur » |
| `oriented-sprites-tasks.md` | terminé | 10 | 0 | 0 | cellule : « toutes les tâches ✅ ; fusionné dans `main` […] Chantier terminé : plan à archiver » |
| `origin-main-integration-3-tasks.md` | à trancher | 6 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `origin-main-integration-tasks.md` | actif | 4 | 2 | 0 | tâches non ✅ dans le plan |
| `pbr-clearcoat-ssao-fxaa-tasks.md` | actif | 9 | 1 | 0 | tâches non ✅ dans le plan |
| `pbr-ggx-back-facing-tasks.md` | actif | 1 | 1 | 0 | tâches non ✅ dans le plan |
| `pbr-rendering-tasks.md` | actif | 27 | 4 | 0 | tâches non ✅ dans le plan |
| `pixel-ui-screens-tasks.md` | actif | 7 | 1 | 0 | tâches non ✅ dans le plan |
| `play-in-editor-tasks.md` | actif | 0 | 2 | 0 | tâches non ✅ dans le plan |
| `psx-spu-capture-conformance-tasks.md` | terminé | 7 | 0 | 0 | cellule : « Fait. Fusionné dans `main` le 2026-11-07 », écoute acceptée par l'auteur |
| `racinggame-car-profile-parity-plan.md` | à trancher | 9 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `render-fidelity-tasks.md` | actif | 6 | 1 | 0 | tâches non ✅ dans le plan |
| `rpgdemo-collision-keyframes-migration.md` | actif | 0 | 0 | 0 | aucun statut de tâche lisible (backlog ou format ancien) ; voir la cellule |
| `save-game-service-tasks.md` | à trancher | 7 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `screen-fade-actions-tasks.md` | actif | 7 | 1 | 0 | tâches non ✅ dans le plan |
| `screen-open-and-focus-markers-tasks.md` | à trancher | 23 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `script-types-full-name-tasks.md` | actif | 7 | 1 | 0 | tâches non ✅ dans le plan |
| `shader-source-hot-reload-tasks.md` | actif | 0 | 0 | 0 | aucun statut de tâche lisible (backlog ou format ancien) ; voir la cellule |
| `shadow-filter-taps-tasks.md` | à trancher | 3 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `shadow-normal-offset-tasks.md` | à trancher | 3 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `simple-cameras-and-behaviours-tasks.md` | à trancher | 33 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `skinned-vertex-colour-step-animation-tasks.md` | actif | 11 | 1 | 0 | tâches non ✅ dans le plan |
| `sky-environment-implementation-plan.md` | actif | 25 | 1 | 0 | tâches non ✅ dans le plan |
| `sound-exclusion-groups-tasks.md` | terminé | 6 | 0 | 0 | cellule : « Fait. […] Recette acceptée par l'auteur le 2026-11-17 » |
| `sprite-cutscene-actions-tasks.md` | à trancher | 12 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `sprite-draw-order-tasks.md` | à trancher | 8 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `static-model-import-tasks.md` | actif | 0 | 0 | 1 | tâches non ✅ dans le plan |
| `static-model-tangents-tasks.md` | à trancher | 2 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `text-line-box-tasks.md` | actif | 7 | 1 | 0 | tâches non ✅ dans le plan |
| `texture-asset-mipmaps-tasks.md` | à trancher | 2 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `tilemap-modernization-tasks.md` | actif | 1 | 11 | 0 | tâches non ✅ dans le plan |
| `tilemap-render-spaces-tasks.md` | actif | 11 | 7 | 0 | tâches non ✅ dans le plan |
| `timed-screen-cutscenes-tasks.md` | à trancher | 10 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `ui-integration.md` | actif | 0 | 0 | 42 | tâches non ✅ dans le plan |
| `video-playback-tasks.md` | à trancher | 16 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `video-sprite-runs-to-end-tasks.md` | à trancher | 7 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `world-game-mode-inspector-tasks.md` | actif | 4 | 1 | 0 | tâches non ✅ dans le plan |
| `world-render-buffer-tasks.md` | à trancher | 10 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `world-video-and-any-key-tasks.md` | à trancher | 9 | 0 | 0 | toutes les tâches ✅, mais la cellule nomme un reste ou ne dit pas le chantier clos |
| `yarn-extension-points-tasks.md` | terminé | 8 | 0 | 0 | cellule : seul reste nommé « archivage » |
| `yarn-spinner-integration-agent-plan.md` | actif | 9 | 9 | 0 | tâches non ✅ dans le plan |

Total : 50 actif, 6 terminé, 32 à trancher.

## Cellules « Reste à faire », mot pour mot

120 lignes du tableau, dans l'ordre du tableau. Les chemins sont ceux d'origine (relatifs à `ai-agent/`).

### `tasks/archive/iris-fix-integration-tasks.md`

Clos le 2026-11-26 ; `9603ca1d` livré par l'avance rapide de `main` sur le commit de clôture. PBR suspendu sur `feature/skinned-pbr` (`62417869`). 8 879 tests réussis, builds sans erreur, comparaison des sphères identique à l'octet ; aucun push. Réserves des captures de démarrage et des données glTF consignées dans le plan.

### `tasks/render-fidelity-tasks.md`

Approuvé par l'auteur le 2026-11-21. **Clos le 2026-11-22 sans T3**, sur décision de l'auteur. T0 ✅ ; T1 ✅ (clé `ambient_color`, ADR-0154 `Proposed`) ; T2 ✅ close sans rien appliquer (la forme à garde ne compile pas en `ps_3_0`, gain nul à la mesure dans le jeu) ; T4 ✅ (projection en perspective de l'ombre, ADR-0155 `Proposed`) ; T5 ✅ (réglages `brightness`, `contrast`, `color_offset`, ADR-0156 `Proposed`) ; T6 ✅ (8458 tests, vérification indépendante d'ensemble CONFIRMED, parité du jeu à l'octet). **Reste T3 ⚠️** (composant de lens flare) : détail prêt et relu, en attente de l'audit du cycle de vie des composants ; à reprendre dans un chantier à part. Points ouverts O7, O8, O10 à O12 et la validation des ADR 0154 à 0156 à l'auteur. Travail poussé le 2026-11-23 (`origin/main` = `abcb2942b`).

### `tasks/archive/render-fidelity-origin-main-tasks.md`

Approuvé par l'auteur le 2026-11-22. E0 ✅ (tests : 8458 sur la branche, 8562 à la cible, 8706 attendus après la fusion). E1 ✅ (ADR renumérotées 0154 à 0156). E2 ✅ (fusion `9e72d34c5`, 8706 tests, vérification indépendante CONFIRMED). **Clos et archivé le 2026-11-22** (E3). **Poussé le 2026-11-23** à la demande de l'auteur, après la fusion d'`origin/main` `f1676b747` : `origin/main` = `abcb2942b`.

### `tasks/simple-cameras-and-behaviours-tasks.md`

Approuvé le 2026-11-19. Tranche 1 (caméra perspective posée par sa transformation, décalage de l'image) faite, recettée et fusionnée dans `main` le 2026-11-19 (`ae2a42be`). Tranche 2 (orbite et suivi 2D en composants, visée par la caméra simple ; éditeur, aperçus, démos) : faite le 2026-11-19 sur `chantier/camera-behaviours`, vérifiée (un défaut trouvé et corrigé, puis CONFIRMED), recettée par l'auteur le 2026-11-19 après correction de la pose de départ d'une démo, fusionnée dans `main` le 2026-11-19 (`851bfa93`). Tranches 3 (retrait des anciennes caméras, migration de deux fichiers, fusion de `Camera3dComponent`) et 4 (caméra 2D posée par sa transformation, 14 mondes) : approuvées le 2026-11-19 (mode AUTO). Tranche 3 faite sur `chantier/camera-removal` le 2026-11-19, non fusionnée ; T3.3 et T3.8 🧪 : **recette de l'auteur à faire** (démo « World made in the editor », `Projects/SampleProject`). Tranche 4 faite sur `chantier/camera-2d-pose` le 2026-11-19, non fusionnée ; Tranches 3 et 4 recettées par l'auteur sur captures le 2026-11-21, rebasées sur `main` le 2026-11-21 (ADR-0149 et ADR-0150), vérifiées, puis fusionnées dans `main` le 2026-11-21 par avance rapide, sur demande de l'auteur. Chantier terminé : plan à archiver. Tranche 3 cadrée

### `tasks/oriented-sprites-tasks.md`

Approuvé le 2026-11-21 (mode AUTO). Fait le 2026-11-21 sur `chantier/oriented-sprites`, recette de l'auteur OK le 2026-11-21 sur captures ; toutes les tâches ✅ ; fusionné dans `main` le 2026-11-21 par avance rapide. Chantier terminé : plan à archiver

### `tasks/camera-depth-range-tasks.md`

Approuvé le 2026-11-22 (mode AUTO). Fait le 2026-11-22 sur `chantier/camera-depth-range`, vérification indépendante CONFIRMED ; scène acceptée par l'auteur sur captures le 2026-11-22 ; reste l'essai des champs de l'éditeur (T1.2). Fusionné dans `main` et poussé le 2026-11-22

### `tasks/skinned-vertex-colour-step-animation-tasks.md`

Approuvé le 2026-11-23 (mode AUTO). Fait le 2026-11-23 sur `chantier/skinned-vertex-colour-step-animation` depuis `abcb2942`, vérification indépendante CONFIRMED après un correctif ; reste la recette de l'auteur sur la démo (T3.2). Fusionné dans `main` et poussé le 2026-11-23

### `tasks/archive/remote-path-segments-tasks.md`

Branche `chantier/remote-path-segments` (sur `9d15c42b8`) : plan relu en sécurité (aucun P0 ni P1, S5-1 à S5-9 traités) puis par le `plan-verifier` (READY), **approuvé par l'auteur le 2026-11-19** (« Approuvé »), exécuté en mode `AUTO` : T0.1 à T3.1 ✅ (sur l'ancien code, lecture hors du projet prouvée par une référence d'asset, `world.open` et `--open-asset` ; correctif `40681136e`, 73 lignes de test, `CasaEngine.Tests` 8314/8314 ; tout refusé sur l'éditeur corrigé, parcours 185/185, contrat des 54 commandes et smokes inchangés ; jeu compilé, M9 identique) ; vérification indépendante **CONFIRMED** (une condition documentaire d'abord réfutée, corrigée, puis revérifiée). T4.2 : archivé par le commit qui porte cette ligne, celui que le plan avance sur `main` et pousse (fait si cette ligne est lue sur `origin/main`). Pour l'auteur : O3 (noms réservés de Windows) et O4 (nom court 8.3 en dernière position d'un drapeau de dossier de l'automatisation, résidu existant, mineur). **Terminé, archivé le 2026-11-19**

### `tasks/archive/origin-main-integration-2-tasks.md`

Branche `chantier/integrate-origin-main-2` (depuis `chantier/entity-asset-remote` `ce3604758`) : plan écrit le 2026-11-19, relu en sécurité (aucun P0 ni P1, S4-1 à S4-9 traités) puis par le `plan-verifier` (enveloppe READY à la seconde passe ; première tranche READY à la relecture de clôture), approuvé par l'auteur le même jour (« Approuvé en mode auto ») et exécuté : T0.1 à T4.1 ✅ ; fusion sans réparation, `CasaEngine.Tests` 8241/8241, aucun test perdu, parcours dans l'éditeur lancé et smokes d'automatisation tenus, contrat des 54 commandes inchangé, jeu compilé sans adaptation, parité tenue (76 images identiques à la référence de M1), vérification indépendante **CONFIRMED**. T4.2 ✅ : plan `entity-asset-remote` archivé, `main` avancé et **poussé le 2026-11-19** (`origin/main` = `f82f213fc`, contrôlé par `git ls-remote`). ADR-0144 et 0145 acceptées par l'auteur le même jour. O4 (le contrôle des liens ne voit pas un segment finissant par un point ou une espace) a été repris par le plan `remote-path-segments-tasks.md`, archivé lui aussi. **Terminé, archivé le 2026-11-19**

### `tasks/archive/entity-asset-remote-tasks.md`

Branche `chantier/entity-asset-remote` (depuis `main` `1ed32d862`) : plan relu en sécurité et READY, approuvé par l'auteur le 2026-11-19 (« Approuvé et en mode auto »), exécuté le même jour : T0.1 à T4.1 ✅ ; `CasaEngine.Tests` 6620/6620, smokes d'automatisation identiques à la référence, parcours dans l'éditeur lancé 132/132, vérification indépendante **CONFIRMED** ; ADR-0145 `Proposed`. Tranche du jeu : l'éditeur enregistre `PlayerCar.entity`, le fichier diffère de celui de l'outil par huit valeurs (O3, O5) : écart admis par l'auteur le 2026-11-19, le fichier de l'outil reste la référence. Suites décidées par l'auteur le 2026-11-19 : phrase de l'ADR-0145 corrigée (elle reste `Proposed`) ; refus de `..` dans le dossier d'une création, à faire (O6) ; `main` avancé en local à `be750e7db` ; **push bloqué (O7)** : `origin/main` a reçu 197 commits d'ailleurs et porte déjà les ADR-0128 à 0143 ; intégration faite par le plan `origin-main-integration-2-tasks.md`, refus de `..` compris (sa T1.4). ADR-0145 acceptée par l'auteur le 2026-11-19. **Terminé, archivé le 2026-11-19**

### `tasks/shadow-filter-taps-tasks.md`

Branche `chantier/shadow-filter-taps` (depuis `main` `8ddcb31b0`) : T0 à T2 ✅ (2026-11-18), vérification indépendante **CONFIRMED** ; restent à l'auteur les constats O2 à O4, l'ADR-0127, l'avance de `main` et le push

### `tasks/offline-world-writer-tasks.md`

Branche `chantier/offline-world-writer` (depuis `main` `da32906e2`) : plan approuvé par l'auteur le 2026-11-18 ; T0 à T2 ✅ (T1 `de9770f10`, vérification indépendante **CONFIRMED**, ADR-0144 `Proposed`) ; ADR-0144 acceptée par l'auteur le 2026-11-19, `main` avancé et poussé le même jour avec l'intégration d'`origin/main` (`f82f213fc`) ; il ne reste rien à faire, l'archivage de ce plan revient à l'auteur

### `tasks/shadow-normal-offset-tasks.md`

T0 à T2 ✅ (2026-11-18), vérification indépendante **CONFIRMED** ; remonté dans `main` le 2026-11-18 à la demande de l'auteur (`8ddcb31b0`) ; reste le push

### `tasks/draw-order-emissive-shadow-tasks.md`

T0 à T3 ✅ (2026-11-17), vérification indépendante **CONFIRMED** ; remonté dans `main` le 2026-11-18 à la demande de l'auteur ; restent le push et la validation des ADR-0125 et 0126

### `tasks/archive/known-defects-gltf-alpha-probe-tasks.md`

Exécuté et clos le 2026-11-17 sur `chantier/known-defects-gltf-alpha-probe` : T0 à T3 ✅, plan archivé. Fusionné dans `main` par `e8d65a6fa` et poussé le 2026-11-17. Rien ne reste

### `tasks/texture-asset-mipmaps-tasks.md`

T1, T2 ✅ (2026-11-17). Fusionné dans `main` par `b9cc2ef23` et poussé le 2026-11-17. Reste : validation de l'ADR par l'auteur

### `tasks/static-model-tangents-tasks.md`

Exécuté le 2026-11-16 (ADR-0123). Fusionné dans `main` par `76d87d455` et poussé le 2026-11-17. Reste : validation de l'ADR par l'auteur

### `tasks/demos-camera-help-keyboard-tasks.md`

Approuvé et exécuté le 2026-11-15 sur `chantier/demos-camera-help-keyboard`, non fusionné. T1.1, T2.1, T3.1 ✅ ; T3.2 🧪 (appui réel sur les touches AZERTY par l’auteur). Trouvé en route et corrigé : contenu `EditorWorld` non copié (`f2f7f2b6`). ADR-0095, ADR-0096.

### `tasks/lighting-ambient-shadow-tasks.md`

Branche `chantier/racinggame-lighting` : E0, E1, E2, E7, E8, E3, E4, E5, E5b, E6 ✅ (E3 → E6 exécutées sur la demande de l'auteur du 2026-11-14)

### `tasks/archive/editor-remote-control-2-tasks.md`

Approuvé le 2026-11-14 (« continue en mode AUTO », P13 « durcir »), relu en sécurité et par le `plan-verifier`. **Terminé le 2026-11-14**, archivé. Toutes les tâches ✅. Vérification : REFUTED (F1 : restauration d’un fichier dont l’édition était refusée) puis CONFIRMED après correction ; A3 (liens de dossier) et avis P4 reportés. Recette de l’auteur acceptée (« Recette ok fais la suite »). Rebasée sur `main` `f6f8006a` puis fusionnée (fast-forward) le 2026-11-14, non poussée. `CasaEngine.Editor.MonoGame.sln` 0 erreur, `CasaEngine.Tests` 5453/5453 (5449 + 4 tests glTF de `main`).

### `tasks/archive/editor-remote-control-tasks.md`

Plan relu en sécurité et READY, approuvé et exécuté le 2026-11-14 (« lance le plan complet »). **Terminé le 2026-11-14**, archivé. Toutes les tâches ✅. Smoke de bout en bout réussi (CLI et MCP contre l’éditeur lancé), deux défauts trouvés et corrigés (récursion du panneau des entités au Play, découverte sans projet). Vérification : REFUTED (F1 : le MCP gardait le tube) puis CONFIRMED après correction ; avis P3/P4 reportés. `CasaEngine.Tests` 5356/5356. Recette de l’auteur acceptée (« recette ok »). Fusionné dans `main` (fast-forward `8e668edc`) le 2026-11-14, non poussé.

### `tasks/archive/demos-onboarding-tasks.md`

Plan écrit le 2026-11-14 (D1 à D10 arbitrées), approuvé le 2026-11-14 (« Approuvé, lance-le », P1 à P7 compris), mode AUTO, branche `chantier/demos-onboarding` depuis `chantier/unreal-viewport-camera` `e3617e1f` (D10). **Terminé le 2026-11-14**, recette de l'auteur comprise (T3.2, T6.1). O1 à O4 levés. Build 0 erreur, `CasaEngine.Tests` 5137/5137, cycle des démos PASS (33 démos), passe `verifier` CONFIRMED. Fusionnée dans `main` (local) le 2026-11-14 à la demande de l'auteur, après fusion de `main` dans la branche (5167 tests, cycle PASS) ; push à faire par l'auteur. Remarques du vérificateur : A1 et A2 corrigées le 2026-11-14, A3 laissée sur décision de l'auteur ; contrôles de « Frozen frame » et doc PSX corrigés le même jour.

### `tasks/archive/editor-mouse-preferences-tasks.md`

Plan relu READY et approuvé le 2026-11-14 (« Oui, lance-le »), worktree `D:\development\repo\CasaEngineMonogame-prefs`, branche `chantier/editor-mouse-preferences` depuis `e3617e1f`. **Terminé le 2026-11-14**, archivé. Toutes les tâches ✅, vérificateur neuf CONFIRMED à la troisième passe (F1 et F2 corrigés, avis P4 reportés), recette de l’auteur acceptée (« recette ok ») après l’ajout d’une barre de défilement au panneau. `CasaEngine.Tests` 5141/5141. Non fusionné, non poussé ; ADR-0091 à revérifier si `demos-onboarding` (ADR-0090) arrive après.

### `tasks/archive/unreal-viewport-camera-tasks.md`

Approuvé le 2026-11-14, branche `chantier/unreal-viewport-camera` depuis `main` `778f6aa8`. **Terminé le 2026-11-14**, archivé. Toutes les tâches ✅, vérificateur neuf CONFIRMED (A1 corrigé, A2 à A5 reportés), recette de l'auteur acceptée (« recette ok »). `CasaEngine.Tests` 5111/5111. Non fusionné, non poussé. Suite demandée : panneau de réglages souris de l’éditeur avec fichier JSON.

### `tasks/low-latency-audio-output-tasks.md`

Plan écrit le 2026-11-17, branche `chantier/low-latency-audio-output` depuis `main` `00b24bca`. Deux relectures neuves : REVISE corrigé, puis READY. L'auteur approuve et lance le plan le même jour (« J'approuve et lance »). T0.1, T1.1, T1.3 et T1.4 ✅ ; T1.2 🧪 (essai manuel de la perte du périphérique) après la réponse à O1 (« Garder 22 ms »). Le vérificateur neuf rend CONFIRMED. `CasaEngine.Tests` passe 5674 sur 5674. T2.1 ✅ : recette de l'auteur acceptée le 2026-11-17 (« Oui, recette OK »). L'essai de perte du périphérique est reporté par l'auteur. Fusionné en local dans `main` le 2026-11-17 à la demande de l'auteur (« Oui, fusionne »), en avance rapide, non poussé.

### `tasks/video-sprite-runs-to-end-tasks.md`

Plan écrit le 2026-11-12, branche `chantier/video-sprite-runs-to-end` depuis `main` `fd831709`. Une relecture neuve rend READY. L’auteur approuve et lance le plan le même jour (« J’approuve et lance »), en mode AUTO. Toutes les tâches ✅. Le vérificateur neuf rend CONFIRMED. `CasaEngine.Tests` passe 5647 sur 5647. T3.2 ✅ : recette de l’auteur acceptée le 2026-11-16 (« recette OK »). Fusionné en local dans `main` avant la recette, non poussé.

### `tasks/sprite-draw-order-tasks.md`

Plan écrit le 2026-11-10, branche `chantier/sprite-draw-order` depuis `main` `e93a4049`. Trois relectures neuves rendent REVISE, et chaque point est corrigé ; aucune ne rend READY. L’auteur approuve le plan le même jour (« J’approuve le plan »), puis le lance (« Oui, lance-le »). Toutes les tâches ✅. Vérificateur neuf CONFIRMED. `CasaEngine.Tests` 5604/5604. T3.2 ✅ : recette de l’auteur acceptée le 2026-11-10 (« Recette OK »). Non fusionné, non poussé.

### `tasks/world-video-and-any-key-tasks.md`

Plan écrit le 2026-11-09, branche `chantier/world-video-and-any-key` depuis `main` `5600f4d3`. Trois relectures neuves rendent REVISE, et chaque point est corrigé ; aucune ne rend READY. L’auteur approuve le plan le même jour (« J’approuve le plan »), puis le lance (« Oui, lance-le »). Toutes les tâches ✅. Vérificateur neuf : REFUTED sur un P2, corrigé en T3.3, puis CONFIRMED. `CasaEngine.Tests` 5541/5541. T4.2 ✅ : recette de l’auteur acceptée le 2026-11-10 (« Recette OK »). Non fusionné, non poussé.

### `tasks/sprite-cutscene-actions-tasks.md`

Plan écrit le 2026-11-09, branche `chantier/sprite-cutscene-actions` depuis `main` `da5c75af`. Trois relectures neuves rendent REVISE, et chaque point est corrigé ; aucune ne rend READY. L’auteur approuve le plan le même jour (« J’approuve le plan »), puis le lance (« Oui, lance-le »). Toutes les tâches ✅. Sample vu au Launcher. Vérificateur neuf CONFIRMED, avis P4 en T4.1. `CasaEngine.Tests` 5440/5440. T4.2 ✅ : recette de l’auteur acceptée le 2026-11-09 (« Recette OK »). Non fusionné, non poussé.

### `tasks/video-playback-tasks.md`

Plan écrit, relu (REVISE corrigé, puis READY) et approuvé le 2026-11-08 (« Oui, lance-le »), branche `chantier/video-playback` depuis `main` `778f6aa8`, branche MGUI `chantier/video-element` depuis `a3c42cb0`. Toutes les tâches ✅. Vérificateur neuf REFUTED sur un P2 (vidéos d’un XAML en échec), corrigé en T4.4, puis vérification de clôture CONFIRMED, avis P4 en T5.1. `CasaEngine.Tests` 5243/5243, `MGUI.Tests` 3243/3243. T5.2 ✅ : recette de l’auteur acceptée le 2026-11-09 (« Recette OK »), saut au clavier compris, et écart des quatre tests existants modifiés accepté. Fusionné en local dans `main` du moteur et dans `develop` de MGUI. Non poussé.

### `tasks/timed-screen-cutscenes-tasks.md`

Plan écrit, relu READY et approuvé le 2026-11-08 (« Oui, lance-le »), branche `chantier/timed-screen-cutscenes` depuis `main` `147c3d64`. T0.1 à T2.2 ✅ (ADR-0088), sample `Projects/TimedScreenSample` vu au Launcher, `CasaEngine.Tests` 5007/5007. T3.1 ✅ : vérificateur neuf REFUTED sur un point (F1, comportement d’une cutscene en échec), gardé par l’auteur et écrit dans D5 (O3), C8 amendé confirmé (O2), puis relecture de clôture CONFIRMED. T3.2 ✅ : recette de l’auteur acceptée le 2026-11-08 (« Recette OK »). Fusionné dans `main` en local. ADR renumérotée ADR-0088 (avant ADR-0087) à l’intégration d’`origin/main` le 2026-11-08. Non poussé.

### `tasks/world-render-buffer-tasks.md`

Plan approuvé et exécuté le 2026-11-08, branche `chantier/world-render-buffer` depuis `main` `7ac0133e`. Toutes les tâches ✅. Le nouveau sample `Projects/BufferedResolutionSample` est mesuré au Launcher par captures (facteur entier au plus proche, bandes, agrandissement libre), et la recette de l'auteur est acceptée le 2026-11-08 (« tout est OK »). Vérificateur neuf CONFIRMED, avis P3 et P4 en O6 à O9. `CasaEngine.Tests` 4905/4905, tests GPU compris. ADR-0087. Fusionné dans `main` en local le 2026-11-08. ADR renumérotée ADR-0087 (avant ADR-0086) à l’intégration d’`origin/main` le 2026-11-08. Non poussé.

### `tasks/screen-open-and-focus-markers-tasks.md`

Plan écrit et exécuté le 2026-11-01 (mode autonome, choix délégués par l'auteur), branche `chantier/screen-open-and-focus-markers` depuis `chantier/screen-fade-actions` `c5ffe054`. Toutes les tâches ✅, dont T3.1 (le temps de démarrage d'un monde ne mange plus le fondu d'ouverture), T4.1 (revue d'ADR-0082 : un marqueur qui cache son élément est refusé au chargement), la phase 5 (constats restants des revues d'E2, E3 et E4) et la phase 6 (deux constats sur MGUI) et la phase 7 (deux formes de `focus_markers` refusées au chargement, popup du sample déplacé, exemple de fondu neutre remesuré, documents corrigés d'après la dernière revue, limites connues écrites et mesurées, fenêtre ouverte par commande dessinée à l'image suivante, écrit et mesuré, pointeur sur `chantier/navigation-input-suspension` `a3c42cb0`). `CasaEngine.Tests` 4742/4742, `MGUI.Tests` 3226/3226, Launcher sur le sample et sur un projet à pas fixe. Un point ouvert non corrigé sur `focus_markers`. Non fusionné, non poussé.

### `tasks/screen-fade-actions-tasks.md`

Plan écrit et exécuté le 2026-10-31 et le 2026-11-01 (mode autonome, choix délégués par l'auteur), branche `chantier/screen-fade-actions` depuis `chantier/data-driven-navigation` `fc4359b1`, pointeur MGUI sur `chantier/navigation-input-suspension` `62498f75`, qui contient `chantier/image-blend-mode`, à fusionner dans `develop`. T0.1 à T1.2, T2.2, T2.3, T3.1 ✅ (T3.1 : l'arrêt de la navigation se déduit de la pile à chaque image, ADR-0025 de MGUI) ; T2.1 🧪 : manette réelle pendant un fondu à vérifier par l'auteur, le reste est prouvé sur le Launcher (curseur soustractif exact au pixel, fondu au-dessus de l'UI, touches sans effet et focus intact pendant l'attente, sur les deux chemins, monde noir ensuite). `CasaEngine.Tests` 4668/4668, `MGUI.Tests` 3225/3225.

### `tasks/data-driven-navigation-tasks.md`

Plan écrit et exécuté le 2026-10-31 (mode autonome, choix délégués par l'auteur), branche `chantier/data-driven-navigation` depuis `chantier/pixel-ui-screens` `e60fb10a`. T0.1 à T1.5, T2.2, T2.3 ✅ ; T2.1 🧪 : son du déplacement et manette à vérifier par l'auteur, le reste est prouvé sur le Launcher au clavier et à la souris (bouclage aux deux bouts, touches de la mapping, annuler, touche tenue, refus au chargement). `CasaEngine.Tests` 4599/4599. MGUI inchangé. ADR-0080. Aucun vérificateur neuf. Non fusionné, non poussé.

### `tasks/pixel-ui-screens-tasks.md`

Plan écrit et exécuté le 2026-10-31 (mode autonome, choix délégués par l'auteur), branche `chantier/pixel-ui-screens` depuis `main` `c19ad673`. T0.1 à T1.4, T2.2, T3.1 ✅ ; T2.1 🧪 : manette à vérifier par l'auteur, le reste est prouvé sur le Launcher à 960x540, 1280x720, 1000x600 et par redimensionnement, mesure des captures comprise. `CasaEngine.Tests` 4512/4512. MGUI inchangé. ADR-0079. Aucun vérificateur neuf. Non fusionné, non poussé.

### `tasks/archive/data-driven-screen-flow-tasks.md`

Approuvé le 2026-10-31 (« Go E1, recos O1-O7 »), branche `chantier/data-driven-screen-flow` depuis `main` `92d8e847`. **Fusionné dans `main` le 2026-10-31** à la demande de l'auteur. Non poussé. **Terminé le 2026-10-31**, archivé. Toutes les tâches ✅, recette de l'auteur déclarée faite (détail du son et de la manette non précisé). Gestes souris et clavier rejoués sur le Launcher. Quatre passages de vérification : trois REFUTED corrigés, le dernier **CONFIRMED**, aucun P0–P2 (avis P3 et P4 notés dans T3.1). `CasaEngine.Tests` 4470/4470. ADR-0078.

### `tasks/script-types-full-name-tasks.md`

Approuvé le 2026-10-16 (« fais toutes les tâches »), branche `chantier/script-types-full-name` depuis `main` `781d3527`. O2 tranchée le 2026-10-17 (parent D-R-10/D-R-11 : aperçu tolérant, inspecteur restauré). T0.1, T1.1, T1.2, T2.1, T3.1, T4.1, T5.1 ✅ ; T3.2 (ligne Script de l'inspecteur) 🧪 : recette de l'auteur dans l'éditeur lancé. ADR-0075. **Fusionné le 2026-10-17 dans `main` (fusion `a611ff57`, branche d'intégration `chantier/merge-script-types-into-main` au-dessus de `9a1f50f8`)**, à la demande de l'auteur, avant le plan `world-game-mode-inspector-tasks.md` ; les deux `.sln` 0 erreur, `CasaEngine.Tests` 4314/4314. Non poussé.

### `tasks/world-game-mode-inspector-tasks.md`

Approuvé le 2026-10-17 (« Fais toutes les tâches »), branche `chantier/world-game-mode-inspector` depuis `main` `a611ff57`. T0, T1, T2, T3 ✅ ; T4 🧪 : recette de l'auteur dans l'éditeur lancé (liste dans T4). Vérificateur frais **CONFIRMED**, aucun P0–P2 (avis P3 et P4 reportés en O1, O2) ; O1 corrigé à part (`chantier/dirty-state-history-clear`, `7185d96e`). ADR-0077 (numéroté ADR-0076 jusqu'à la fusion). **Fusionné le 2026-10-17 dans `main` (fusions `cf5106e0` et `bcab4ab2`, branche d'intégration `chantier/merge-o3-dirty-state` au-dessus de `1c49709a`)**, à la demande de l'auteur ; les deux `.sln` 0 erreur, `CasaEngine.Tests` 4368/4368. Non poussé.

### `tasks/demos-main-menu-tasks.md`

Approuvé et exécuté le 2026-10-08 (mode AUTO, branche `chantier/demos-main-menu` depuis `main` `07e354d0`) : T0.1, T1.1, T2.1, T2.2, T3.1, T4.1 ✅ ; T2.3 🧪 (Échap, Select, Entrée, A, flèches, croix directionnelle, double-clic et sélection au retour à vérifier par l'auteur). Trois vérificateurs frais **CONFIRMED**, aucun P0–P2 (avis P3 et P4 reportés en O3 à O8). `CASAENGINE_DEMO_CYCLE` : 97 étapes `PASS`. `CasaEngine.Tests` 4149/4149. **Fusionné le 2026-10-08 dans `main` (fusion `252deaaf`)**, à la demande de l'auteur. Phase 5 (suivi des avis, branche `chantier/demos-main-menu-advisories` depuis `a7363b94`) : O3, O6, O7, O4, O5 corrigés (T5.1 → T5.4 ✅, parcours `PASS`, preuves par mutation ; `MainMenuScreen` testé par fichiers liés, `CasaEngine.Tests` 4159/4159). **Phase 5 fusionnée le 2026-10-08 dans `chantier/demos-main-menu` (`ba994b0f`) puis dans `main` (fusion `a5de743b`)**, à la demande de l'auteur. Non poussé.

### `tasks/editor-default-names-tasks.md`

Exécuté le 2026-10-09 (mode AUTO, branche `chantier/rgce-editor-project`, commits `3dbe7c0f6` à `1d7a46e45`) : T1.4 ✅ ; T1.1 à T1.3 🧪, car chacune attend un geste de l'auteur dans l'éditeur (O1). Vérification de clôture **CONFIRMED** : `CasaEngine.Tests` 4407/4407, quatre mutations détectées, aucun P0 à P2. Points ouverts : O3 (P3), O4 (P4) et O5 (racine `Window` enveloppée : duplication refusée le 2026-10-09 sur décision de l'auteur, collage sans cible à trancher). O2 (enveloppe `MGStackPanel` préexistante) corrigé le 2026-10-09. Consommateur : plan `rgce-element-naming-tasks.md` de RacingGame.

### `tasks/text-line-box-tasks.md`

Exécuté le 2026-10-08 (mode AUTO, branche `chantier/fss-line-height` depuis `main` `2bcb1856`, MGUI `chantier/text-line-box` depuis `develop` `18b2c14a`, tête `23c232b5`) : T0.1 à T2.1 et T2.3 ✅, T2.2 🧪 (timeline de l'éditeur et `MGUI.Samples` à regarder par l'auteur). Vérificateur frais **CONFIRMED**, aucun P0–P2 (avis P3 et P4 reportés en O3 à O6). `MGUI.Tests` 3197/3197, `CasaEngine.Tests` 4151/4151. Rupture d'API : `UseExactScale` et le paramètre `Exact` supprimés (O1, O2). **Fusionné le 2026-10-08 dans `develop` de MGUI (`3db3c769`) et dans `main` (fusion `7f5d72b1`)**, à la demande de l'auteur. Non poussé.

### `tasks/demo-browser-split-tasks.md`

Approuvé et exécuté le 2026-10-06 (mode AUTO, branche `chantier/demo-browser` depuis `main` `19aa21fe`, worktree `.claude/worktrees/demo-browser`) : T0.1, T1.1, T1.2, T2.1, T2.2, T3.2, T5.1, T5.3 ✅ ; T3.1, T4.1 à T4.4 et T5.2 🧪 (gestes réels à faire par l'auteur : clic, Entrée, poignée, F1, clavier). Vérificateur frais **CONFIRMED**, aucun P0–P2 (avis P4 : A1 corrigé, A2 et A3 reportés en O5, O6). `CasaEngine.Tests` 4151/4151, 7 sondes PASS identiques à la référence. Questions ouvertes : O3 (FOV à 1024x768), O4 (replier aussi pour les cinq autres démos PSX ?). **Fusionné le 2026-10-08 dans `chantier/e19-suite2` (`f86a981b`) et dans `main` (fusion `44581be4`)**, à la demande de l'auteur. Non poussé.

### `tasks/e19la-music-loop-start-tasks.md`

T1.1 à T1.3 ✅ le 2026-10-08 (tests rouges d'abord `674549cc`, code, documentation, ADR-0072) ; T2 (profondeur de file par défaut 3 → 24, ADR-0073) ✅ le 2026-10-08 ; T3 (démo, touche `Q`) ✅ le 2026-10-08 (écoute validée par l'auteur). Fusionné dans `main` le 2026-10-08 avec la pile e19. Non poussé.

### `tasks/archive/mgui-desktop-frame-nonalloc-tasks.md`

Questions tranchées le 2026-11-14 (D2 à D5) et le 2026-11-15 (D6 parties de la fenêtre, D7 `ClipScope` réutilisable). T0.1 ✅ (banc de mesure, MGUI `a0058265`). Tâches T1.0 à T4.1 réécrites par fixture de l'inventaire le 2026-11-15, plan relu READY. T1.0, T1.1 ✅ (MGUI `1cb1442e`) et T3.1 ✅ (`ClipScope` réutilisable, MGUI `f9c2a408`, vérifié CONFIRMED). T1.2 ✅ (bureau sans fenêtre, `Update` à 0 octet sur toutes les fixtures, MGUI `fda5cd1f`, O6 répondu). T1.3 à T1.5 ✅ (fenêtre, barre de titre et conteneurs à 0 octet au repos et en glissement, MGUI `43c398b0`) ; T2.1 ✅ (layout après changement de texte à 0 octet, MGUI `0af01881`) ; T3.2 ✅ ; suite O7 (T3.3 à T3.6, ADR-0097) ✅ : le runtime possède sa transaction, `CreateDrawTransaction` renommé `BeginDrawTransaction` (ADR-0028 de MGUI), image réelle du moteur à 0 octet sur GPU réel ; T4.1 ✅ ; deux vérifications CONFIRMED. suite O8 (T3.7, T3.8, ADR-0029 de MGUI) ✅ : `DrawSettings` sans cache d'inverse, jumeaux du réarmement retirés, vérification CONFIRMED. **Terminé et accepté par l'auteur le 2026-11-15, archivé.** Constats reportés corrigés après acceptation (`DrawSettings` scellé, paire de variantes lâchée quand les réglages changent, noms de clip gardés, trous des tests de zéro fermés). Suite à planifier : poignées à génération pour `ClipScope` et la transaction (second `Dispose` d'une référence périmée) ; transaction du `MainRenderer` de MGUI ; clip à stencil (1112 octets par paire), `SetDrawSettingsTemporary` (112), `SetTransformTemporary` (304) ; `MGGrid` avec sélection ou cellules qui changent de bornes ; `MGDockHost` avec séparations, panneaux masqués, aperçu de dépôt, et 32 octets par image après un changement de texte ; fenêtre en `SizeToContent` (488 à 1422) ; familles non mesurées (listes, arbres, onglets, menus, défilement, saisie). Branche `chantier/mgui-nonalloc` fusionnée le 2026-11-15 à la demande de l'auteur dans `main` (moteur) et `develop` (MGUI), non poussée.

### `tasks/archive/mgui-text-nonalloc-tasks.md`

Questions tranchées le 2026-11-14 (D2 à D6), plan relu READY. **Terminé et accepté par l'auteur le 2026-11-15, archivé** : T0.1 à T4.1 ✅ (texte sans balise, texte à balises, révélation et bornes à zéro allocation, vérifiés CONFIRMED, MGUI `06b5c965`). Corrigé après acceptation : le balisage ne dépend plus de la culture du processus (MGUI `e25b540e`). Corrigé ensuite (MGUI `67b74d2d`) : décalage d'ombre écrit avec une virgule, balise fermante sans ouverture, opacité du soulignement appliquée une fois. `[` sans balise valide rendu littéral (MGUI `907b76f0`, MGUI ADR-0030, vérification CONFIRMED) : plus aucun balisage ne lève. Règle ajoutée pour borner la lecture et validée par l'auteur le 2026-11-15 : une balise ne contient plus de `[`. Branche `chantier/mgui-nonalloc` fusionnée le 2026-11-15 à la demande de l'auteur dans `main` (moteur) et `develop` (MGUI), non poussée.

### `tasks/archive/mgui-nonalloc-suite-tasks.md`

**Terminé le 2026-11-17**, archivé. Phases 0 à 5 faites ; deux vérifications indépendantes de la phase 5 CONFIRMED (T5.4, T5.9) ; `MGUI.Tests` 3990 et `CasaEngine.Tests` 6124 verts, aucun sauté ; ADR de MGUI 0031 à 0037. Phases 0 à 4 et T5.1 à T5.3 fusionnées le 2026-11-16, T5.4 à T5.10 fusionnées en avance rapide le 2026-11-17 (`chantier/mgui-nonalloc-phase5`) dans `develop` (MGUI) et `main` (moteur), à la demande de l'auteur ; push à faire par l'auteur, MGUI d'abord. Smoke à l'œil par l'auteur. Reste ouvert hors plan : O16, `DrawSolidPolygon` de MonoGame.Extended alloue encore à chaque polygone.

### `tasks/archive/mgui-polygon-triangulation-tasks.md`

Plan écrit et approuvé le 2026-11-17 (P1 à P6, chemin convexe sous preuve d'identité, D2), exécuté le même jour sur `chantier/mgui-polygon-triangulation` (moteur et MGUI) : T1.1 à T1.4 ✅, vérification indépendante CONFIRMED. `FillPolygon` et `FillRectangle` en primitives à 0 octet dans les deux backends (ellipse de 32 segments : 3968 avant), mêmes sommets envoyés au lot que `DrawSolidPolygon`. ADR-0038 de MGUI. `MGUI.Tests` 4006, `CasaEngine.Tests` 6129 verts, aucun sauté. Smoke à l'œil validé par l'auteur. **Terminé le 2026-11-17**, archivé ; fusionné en avance rapide dans `develop` (MGUI) et `main` (moteur) à la demande de l'auteur ; push à faire par l'auteur, MGUI d'abord.

### `tasks/archive/mgui-draw-nonalloc-finish-tasks.md`

Plan écrit, relu READY, approuvé et exécuté le 2026-11-17 sur `chantier/mgui-draw-nonalloc-finish` (moteur et MGUI) : T0.1 à T2.2 ✅. Chaque tâche contestée par trois relecteurs indépendants (T1.2 réfutée une fois, corrigée, recontrôlée), vérification finale CONFIRMED. Contour d'un polygone, géométrie de clip des formes, triangle de `MGRatingControl`, `Progress` et `Scan` de `MGHighlightBorderBrush`, survol d'onglet de dock : tous à 0 octet. `MGUI.Tests` 5284, `CasaEngine.Tests` 6135 verts, aucun sauté. Smoke à l'œil validé par l'auteur. **Terminé le 2026-11-17**, archivé ; fusionné en avance rapide dans `develop` (MGUI) et `main` (moteur) à la demande de l'auteur ; push à faire par l'auteur, MGUI d'abord.

### `tasks/mgui-slider-nonalloc-tasks.md`

Exécuté le 2026-10-06 (mode AUTO) : T1.1–T1.11 ✅ (MGUI `chantier/mgui-slider-nonalloc`, tête `c77e014`, ADR-0022 de MGUI, numérotée 0021 sur sa branche et renumérotée à la fusion dans `develop` après l'ADR-0021 de la luminosité d'image), T2.1 ✅ (pointeur), T2.2 🧪 (glissement visuel dans l'éditeur à faire par l'auteur), T3.1–T3.2 ✅ (plans séparés écrits, questions posées), T4.1 ✅ (`verifier` frais : CONFIRMED, aucun constat P0–P2, trois avis P4 reportés). Ni push ni merge.

### `tasks/mgui-message-boxes-tasks.md`

Approuvé et exécuté le 2026-09-25 (mode AUTO). T0.1, T1.2, T2.1, T2.2, T4.1 ✅. Vérificateurs frais **CONFIRMED** sur T1.2 + T3.1 puis sur tout le chantier, aucun constat P0–P2 (avis P4 reportés : O5–O9). `MGUI.Tests` 3083/3083, `CasaEngine.Tests` 1931/1931. Sortie automatisée avec un écran modifié vérifiée dans l'éditeur réel. Reste 🧪 pour l'auteur : T1.1 (page « MessageBox » du Compendium), T2.3 (suppressions, Properties, messages du lanceur), T3.1 (chaque geste de fermeture d'un écran modifié), T3.2 (File > Exit et croix de la fenêtre, chaque réponse), T3.3 (ouvrir un monde avec le monde courant modifié). O4 corrigé et fusionné dans `develop` de MGUI (`c831b53`). **Chantier fusionné** le 2026-09-25 à la demande de l'auteur : MGUI dans `develop` (`7a801e8`, ADR renumérotée 0041), moteur dans `main` (`60635e0e`, après intégration de `main` et du chantier audio : les deux solutions sans erreur, `CasaEngine.Tests` 1957/1957). Push de `develop` (MGUI) et de `main` (moteur) à faire par l'auteur : le hook du dépôt refuse tout `git push`.

### `tasks/archive/audio-stereo-voices-mute-tasks.md`

Plan écrit le 2026-09-25, **Terminé le 2026-09-26**, archivé. T1–T3 ✅ en mode AUTO, vérificateur **CONFIRMED** ; `CasaEngine.Tests` 1914/1914 à la clôture. Validé en jeu par l'auteur le 2026-09-26 (recette T5.3 du plan parent : Launcher et éditeur). Reportés : O1 (P3, `GetVoiceStereoGains` répond encore après `Stop`) et O2 (P4). Consommateur : plan parent `docs/plan-audio-mix-exact-muet.md` (T1.1 à T1.4).

### `tasks/bound-screens-tasks.md`

Approuvé le 2026-09-24 (mode AUTO) ; phases 1 à 7 faites. **Phase 8 faite** (réponses de l'auteur D13 à D18), chaque tâche vérifiée CONFIRMED : T6.2 dialogue incomplet, T4.4 « Save » enregistre les écrans (prouvé sur les écrans d'Alundra par B6), T4.5 confirmation avant de perdre un écran modifié, T4.6 Ctrl+S. Vérifications visuelles de l'auteur faites le 2026-09-24 (T2.3, T4.3, T4.5, T4.6). T4.7 (le titre d'un onglet, dont le `*` d'un document modifié, suit son panneau) vérifiée CONFIRMED, en 🧪 pour le coup d'œil de l'auteur après une vraie saisie. Points à arbitrer par l'auteur : O3, O5 (O6 tranché par D13) ; merges MGUI develop, moteur main, parent main faits en local (D16), push par l'auteur. Consommateur : plan parent `docs/plan-bound-screens.md` (B1–B6).

### `tasks/asset-handles-migration-tasks.md`

Approuvé et exécuté les 2026-09-21 et 2026-09-22 (mode AUTO) : T0.1–T4.1, T7.1–T9.1 ✅ ; recette Alundra 389 → 390 → 389 tenue (M2 du plan parent) ; vérificateur final **CONFIRMED** sans constat P0–P2 (une remarque P3 et deux P4 reportées, O3–O5). `CasaEngine.Tests` 1780/1781 (seul échec préexistant, corrigé sur `main`). Reste : T3.1, T3.2, T4.2, T4.3, T5.1, T6.1 🧪 (vérifications visuelles de l'auteur : démos, éditeur, matériaux, environnements), puis archivage. Branche empilée sur `chantier/asset-handles`. Consommateur : plan parent `docs/plan-migration-handles.md`.

### `tasks/archive/asset-handles-tasks.md`

Plan écrit le 2026-09-21, **Terminé le 2026-09-21**, archivé. T0.1–T4.1 ✅ en mode AUTO, vérificateur de clôture **CONFIRMED** sans constat P0–P2 (quatre avis P4 reportés). `CasaEngine.Tests` 1738/1739, le seul échec étant préexistant et hors périmètre (docking de l'éditeur, signalé à part) ; `MGUI.Tests` 2989/2989. Recette Alundra D5.f passée : font3 chargée une seule fois et gardée à travers le changement de carte. Restent à l'auteur : le merge de `chantier/asset-handles` ici et dans MGUI, et la recette en jeu D6 du plan parent. Né d'un défaut trouvé en jeu par le portage Alundra (textes de l'inventaire hors de `font3` après un changement de carte) ; la recette visible est la tranche D5.f du plan parent.

### `tasks/archive/xaml-runtime-bridge-tasks.md`

**Terminé le 2026-09-20**, archivé. Treize tâches ✅/🧪, verifier de clôture **CONFIRMED** sans aucun constat P0–P2, suite 1687 / 1686 verts (+54, 0 régression). Né d'une règle d'auteur : la structure des écrans se déclare en XAML, le code retrouve par nom et pousse les valeurs. `grep "new MGWindow("` ne rend plus rien dans le runtime. ADR-0035. Tranché par l'auteur : l'enveloppe est `.uiscreen`, l'éditeur gagne sa route de document, et les quatre `.screen` hérités sont relevés puis supprimés. **Restent à valider à l'œil par l'auteur** (rien de cela ne passe par la suite) : double-clic sur un `.uiscreen` dans l'éditeur, chargement de RPGDemo sans avertissement de catalogue, les neuf écrans en jeu, et une vue de moins de 460 px de haut pour clore l'avis A1. Reste ouvert : O4 (`ResourceFiles` sans consommateur), O6 (la constante `.screen` devenue morte : rupture d'API, décision de l'auteur), O7 (harnais de tests dupliqués), et les trois manques de MGUI du [rapport dédié](audits/mgui-gaps-from-xaml-screens.md).

### `tasks/archive/screen-effect-above-ui-tasks.md`

**Terminé le 2026-09-20**, archivé. Six tâches ✅, verifier de clôture CONFIRMED, smoke validé en jeu par l'auteur. ADR-0033 et ADR-0034. Reste ouvert, décision d'architecture de l'auteur : quelles phases de l'image un voile plein écran doit couvrir, la couche par défaut étant dépassée par les composants dessinés en phase 3 (environ 7 000 pixels mesurés). Deux avis à garder au bump du pointeur : le paramètre optionnel ajouté est compatible en source mais pas en binaire, et le voile ignore désormais la profondeur inconditionnellement, donc un fondu soustractif assombrit des sprites qu'il épargnait.

### `tasks/play-in-editor-tasks.md`

Terminé et mergé dans `main` : toutes les tâches ✅, validations exécutées via l'automation `--play-smoke` (SampleProject + RPGDemo, 2026-08-18). Reste humain : ressenti clavier/manette en jeu. Analyse : [analysis-play-in-editor.md](audits/analysis-play-in-editor.md).

### `tasks/pbr-rendering-tasks.md`

Plan écrit le 2026-11-14, remplace [l'ancien plan](tasks/archive/pbr-rendering-implementation-plan.md) archivé sans exécution. Exécution autonome demandée par l'auteur. Branche `chantier/pbr-rendering`. Phases 0 à 10 faites (2026-11-15), documentation dans [pbr-rendering.md](../docs/engine/pbr-rendering.md). **Reste, donc plan non archivé** : T1.7, T4.4, T8.2, T10.1 en 🧪 (vérifications à l'œil ou à la main de l'auteur) et les points ouverts O1, O3, O4, O12, O13, O14, O15. Fusionné avec `origin/main` le 2026-11-15 (ADR renumérotés, aujourd'hui 0098 à 0112 après quatre fusions, base `Legacy` ré-épinglée sous T0.2).

### `tasks/pbr-clearcoat-ssao-fxaa-tasks.md`

Plan écrit le 2026-11-15, exécution autonome demandée par l'auteur. Branche `chantier/pbr-clearcoat-ssao-fxaa`. Partie jeu hors plan. Phases 0 à 4 faites le 2026-11-16, non archivé : T4.1 reste 🧪 (touches `F` et `O` jamais pressées dans la démo). Documentation dans [pbr-rendering.md](../docs/engine/pbr-rendering.md) et [color-pipeline.md](../docs/engine/color-pipeline.md).

### `tasks/ui-integration.md`

Réconcilié avec le code le 2026-09-06 : 35 cases cochées avec preuve, 42 restent ouvertes (câblage per-view de `ViewMouseViewport`, World UI, game screen states, démo d'intégration).

### `tasks/archive/tilemap-depth-settings-tasks.md`

**Terminé le 2026-09-07**, archivé. Quatre tâches ✅, moteur 1618 verts, portage 815 inchangé, verifier CONFIRMED sur les 484 `.tileMap` réels (bit-identique sans métadonnée). Étape 6 explicitement non faite ; moitié « erreur » de l'étape 1 reportée (D4). Quatre avis P4 dans la clôture, dont : une couche sans `name` n'avertit jamais.

### `tasks/tilemap-modernization-tasks.md`

Validations 🧪 sur les phases 1–9 ; phase 10 (streaming) ⏳ ; outils éditeur (palette, paint, undo, overlays) ⏳ ; un point ⚠️ « non terminé en attente de choix d'architecture ».

### `tasks/tilemap-render-spaces-tasks.md`

Phases A–F livrées et mergées dans `main` ; restent les validations visuelles 🧪 A3, B2, C3, D3, E2, E3, E4 (démos, overlay debug, viewport 2D de l'éditeur, persistance de l'état de vue 2D).

### `tasks/editor-undo-redo-tasks.md`

Phases 3–7 en 🚧/🧪 : screen editor, world editor, material editor, content browser, stabilisation.

### `tasks/gltf-import-migration-tasks.md`

Statuts réconciliés avec le code le 2026-11-14 : tout est ✅ sauf E4, 🧪 : le défaut du 2026-11-15 (un modèle animé importé d’un FBX ne se chargeait pas) est corrigé (ADR-0094) et l’import rejoué ; reste le geste dans la fenêtre et la parité R1. Validation E4 lancée ce jour (builds, 5359 tests, trois démos skinnées, import de `Soldier.fbx`, `kid_*.FBX` et `Car.x` par le service d'import) ; un bug corrigé (nœud glTF écrit en matrice). Mergé dans `main` local le 2026-11-14, push par l'auteur.

### `tasks/yarn-spinner-integration-agent-plan.md`

Tâches 12–18 ⏳ (lignes multiples, choix, variables, commandes, cutscenes, doc) ; tâches 2/4/5/6 en 🧪.

### `tasks/yarn-extension-points-tasks.md`

Approuvé et exécuté le 2026-09-27 (mode ASK, branche `chantier/yarn-extension-points`) : T0.1–T2.2 ✅. Vérificateur de clôture REFUTED sur un seul constat (F1, P2 : trois lignes de validation sans test), corrigé par `ef8889ba`, revérification ciblée **CONFIRMED** (chaque test échoue quand on casse son comportement). `CasaEngine.Tests` 1991/1991. Deux avis P4 reportés (O5, O6). Consommateur : plan parent `docs/plan-e15-yarn.md` (E15.a). Mergé dans `main` le 2026-09-28 (`793d1ee8`). Reste : archivage.

### `tasks/save-game-service-tasks.md`

Approuvé le 2026-09-28 (mode ASK, branche `chantier/save-game-service`) : T0.1 à T4.2 ✅, vérification de clôture **CONFIRMED** (aucun P0-P2, trois P4 reportés O6-O8). `CasaEngine.Tests` 2355/2355. Reste : merge par l'auteur, puis archivage. Consommateur : plan parent `docs/plan-e16-etat-partie.md` (E16.b à E16.e).

### `tasks/field-move-to-contact-tasks.md`

Approuvé et exécuté le 2026-09-29 (mode ASK, branche `chantier/field-move-to-contact`) : T0.1, T1.1, T1.2 ✅, `CasaEngine.Tests` 2375/2375, verifier frais **CONFIRMED** (P4 seulement, signalés dans le plan). Recette en jeu du parent validée le 2026-10-01. Mergé dans `main` par l'auteur le 2026-10-01 (`74e97293`). Reste : l'archivage. Consommateur : plan parent `docs/plan-e19-opcodes.md` (E19.a2).

### `tasks/animation-logical-end-clock-tasks.md`

Livré le 2026-10-01 sur la branche `chantier/animation-logical-end-clock` (partie de `main` `74e97293`) : T0.1 à T3.1 faites, `CasaEngine.Tests` 2405/2405, verifier frais **CONFIRMED** avec le parent (P4 seulement, signalés dans le plan). Reste la recette en jeu du parent (E19.c2 C8), puis le merge par l'auteur (moteur d'abord). Consommateur : plan parent `docs/plan-e19-opcodes.md` (E19.c2).

### `tasks/field-movement-obstacles-tasks.md`

Approuvé par l'auteur le 2026-10-02 (sans démo moteur) ; branche `chantier/field-movement-obstacles`, partie de `chantier/animation-logical-end-clock` `f205683a`, non mergée. Exécuté le 2026-10-02 : T0.1, T1.1, T1.2, T1.3, T2.1 ✅, `CasaEngine.Tests` 2441/2441 ; reste la vérification fraîche et le merge par l'auteur (moteur d'abord). Consommateur : plan parent `docs/plan-e19-opcodes.md` (E19.d2b).

### `tasks/e19s-virtual-resolution-tasks.md`

Approuvé le 2026-10-03 (plan parent §1.2q READY, travail dans le moteur autorisé par l'auteur) ; branche `chantier/e19s-virtual-resolution`, partie de `main` `22228ffd`, non mergée. Consommateur : plan parent `docs/plan-e19-opcodes.md` (E19.s).

### `tasks/e19k2-layer-mask-tasks.md`

Approuvé le 2026-10-03 (plan parent §1.2k.2 READY, travail dans le moteur autorisé par l'auteur) ; branche `chantier/e19k2-layer-mask`, partie de `chantier/e19s-virtual-resolution` `dfaed7a6`, non mergée. Consommateur : plan parent `docs/plan-e19-opcodes.md` (E19.k2).

### `tasks/e19m2-cellular-binary-tasks.md`

Approuvé le 2026-10-03 (plan parent §1.2s.3 READY, travail dans le moteur autorisé par l'auteur) ; branche `chantier/e19m2-cellular-binary`, partie de `chantier/e19k2-layer-mask` `987f0c7f`, non mergée. Consommateur : plan parent `docs/plan-e19-opcodes.md` (E19.m2).

### `tasks/e19g2a-psx-semi-tasks.md`

Approuvé le 2026-10-03 (plan parent §1.2o.2 READY, travail dans le moteur autorisé par l'auteur) ; branche `chantier/e19g2a-psx-semi`, partie de `chantier/e19m2-cellular-binary` `61358ac0`, non mergée. Consommateur : plan parent `docs/plan-e19-opcodes.md` (E19.g G2a).

### `tasks/e19m3-cellular-order-tasks.md`

Approuvé le 2026-10-03 (plan parent §1.2s.4 READY, relecture n°2, travail dans le moteur autorisé par l'auteur) ; branche `chantier/e19m3-cellular-order`, partie de `chantier/e19g2a-psx-semi` `b5a9fbcf`, non mergée. Consommateur : plan parent `docs/plan-e19-opcodes.md` (E19.m3).

### `tasks/e19g2c-backdrop-stp-tasks.md`

Approuvé le 2026-10-05 (plan parent §1.2o.3 READY, travail dans le moteur autorisé par l'auteur) ; branche `chantier/e19g2c-backdrop-stp`, partie de `chantier/e19m3-cellular-order` `a885f226`, non mergée. Consommateur : plan parent `docs/plan-e19-opcodes.md` (E19.g G2c).

### `tasks/e19g2d-overlay-blend-tasks.md`

Approuvé le 2026-10-05 (plan parent §1.2o.4 READY, relecture n°2, travail dans le moteur autorisé par l'auteur) ; branche `chantier/e19g2d-overlay-blend`, partie de `main` `ebeb81c9`, non mergée. Consommateur : plan parent `docs/plan-e19-opcodes.md` (E19.g G2d).

### `tasks/e19s2-ui-clip-view-space-tasks.md`

Approuvé le 2026-10-05 (plan parent §1.2q.1 READY, relecture n°2, travail dans le moteur autorisé par l'auteur le 2026-10-03) ; branche `chantier/e19s2-ui-clip-view-space`, partie de `chantier/e19g2c-backdrop-stp` `3b05301f`, non mergée. Consommateur : plan parent `docs/plan-e19-opcodes.md` (E19.s2).

### `tasks/e19h1b3-min-move-distance-tasks.md`

Approuvé le 2026-10-06 (plan parent §1.2n.1d READY, relecture n°2, approuvé par l'auteur) ; branche `chantier/e19h1b3-min-move-distance`, partie de `chantier/e19g2d-overlay-blend` `33324030`, non mergée. Consommateur : plan parent `docs/plan-e19-opcodes.md` (E19.h1b3).

### `tasks/e19g2b-free-quads-tasks.md`

Approuvé le 2026-10-06 (plan parent §1.2o.5, relecture de clôture READY, approuvé par l'auteur) ; branche `chantier/e19g2b-free-quads`, partie de `chantier/e19g2d-adr-renumber` `face4b1e` (règle R-BR), non mergée. Consommateur : plan parent `docs/plan-e19-opcodes.md` (E19.g G2b-1).

### `tasks/e19g2b2-corner-track-tasks.md`

Approuvé le 2026-10-06 (plan parent §1.2o.5 G2b-2, relecture de clôture READY, approuvé par l'auteur) ; exécuté sur `chantier/e19-suite2` (branche d'intégration de l'auteur, tient lieu de `chantier/e19g2b2-corner-track`), non mergée. Consommateur : plan parent `docs/plan-e19-opcodes.md` (E19.g G2b-2, G2b-3).

### `tasks/e19g2e-effect-quads-tasks.md`

Approuvé (plan parent E19.g G2e relu READY sur deux angles, travail dans le moteur autorisé par l'auteur le 2026-10-03) ; exécuté sur `chantier/e19-suite2` (branche d'intégration de l'auteur), non mergée. Consommateur : plan parent `docs/plan-e19-opcodes.md` (E19.g G3c).

### `tasks/audio-modern-tasks.md`

Approuvé le 2026-10-05 (mode AUTO jusqu'à T1.8, worktree `.claude/worktrees/audio-modern`, branche `chantier/audio-modern` depuis `main` `3e0770d6`). **Tranche S1 (socle) terminée le 2026-10-05** : T0.1 à T1.9 ✅, recette de l'auteur (démo, éditeur, Alundra) « test OK », le mixeur logiciel est le backend par défaut (`CASAENGINE_AUDIO_BACKEND=MonoGame` pour revenir en arrière). Deux vérificateurs frais **CONFIRMED** (avant et après la fusion `e19` et la bascule), aucun P0–P2, avis reportés O6–O9 ; stress 60 s sous ramasse-miettes forcé : 0 sous-alimentation (quatre passages) ; `CasaEngine.Tests` 2735/2735. Pile `e19` intégrée à la demande de l'auteur (`5d048882`, O10) : la branche ne peut entrer dans `main` qu'avec ou après cette pile. **Tranche S2 (temps réel, streaming) terminée le 2026-10-05**, vérificateur **CONFIRMED** (ADR-0056) ; T2.6 (changement de périphérique) en pause. **Tranche S3 (formats) le 2026-10-05** : Ogg résident et ADPCM (ADR-0057) ; T3.1 🧪 (écoute d'un `.ogg` dans l'inspecteur de l'éditeur, par l'auteur) ; Ogg en streaming (O11) et MP3/FLAC/Opus (O13) en attente de l'auteur. **Tranche X1 (SPU PSX logiciel) terminée le 2026-10-06**, vérificateur **CONFIRMED** (ADR-0058) ; tables matérielles fournies par l'appelant en attendant O12, lectures ambiguës de psx-spx en O19. **Tranche S4 (bus et effets) terminée le 2026-10-06**, vérificateur **CONFIRMED** au cinquième passage après quatre correctifs d'ordre dans les fondus (F1, N1, R1, V1/V2), ADR-0059 ; T5.6 🧪 (écoute de la démo par l'auteur) ; choix à confirmer en O22, avis reporté O25. S5 en pause sur les questions O23 ; S6 découpée : **S6a (mesure des niveaux et panneau « Audio » de l'éditeur) terminée le 2026-10-06**, vérificateur **CONFIRMED** (ADR-0060), T6.2 🧪 (coup d'œil de l'auteur au panneau) ; S6b en pause sur O24 ; X3 en pause (O4, O16) ; X2, X4, X5 relèvent du dépôt parent. **Fusionné dans `main` le 2026-10-06** à la demande de l'auteur (après intégration d'`origin/main`, non poussé). **Réponses de l'auteur du 2026-10-06** (D5 à D30, ADR-0061) : S5, S6b et les tables du SPU débloquées (détail à écrire et relire) ; séquenceur abandonné (musique en WAV) ; T2.6 abandonnée ; musique en WAV (X2/X4 non lancées) ; **tranche T7 (tables par défaut du SPU, réglage de projet du limiteur) terminée**, vérificateur CONFIRMED (ADR-0062) ; **tranche S5a (variations aléatoires dans le `.sound`, priorités et vol de voix) terminée**, vérificateur CONFIRMED après un correctif de test (ADR-0063), T8.5 et T8.6 🧪 (inspecteur, touches V, J, H de la démo) ; **tranche S5b (écouteur, sons 2D et 3D d'après OpenAL 1.1, Doppler, paramètres de jeu, émetteur en composant de scène) terminée**, vérificateur CONFIRMED après un correctif du mixeur (ADR-0064), T9.3, T9.8 et T9.9 🧪, questions O29 à O33 ; **tranche S6b (asset de mixeur `.audioMixer` désigné par le réglage `AudioMixerAsset`, panneau de mixage éditable avec solo, effets, départs et ducking, niveau de la sortie dans le temps, inspecteur de son avec les bus de l'asset et le dessin du fichier) terminée**, vérificateur CONFIRMED (ADR-0067), T10.3 et T10.5 à T10.9 🧪 (éditeur lancé), questions O34 à O40 ; toutes les tranches débloquées sont faites ; autres choix de O22 revus après écoute. `CasaEngine.Tests` 4067/4067.

### `tasks/SCREEN_EDITOR_REFACTOR_TASKS.md`

Backlog de refactor complet.

### `tasks/animation2d-editor-agent-plan.md`

V1.11 (build, tests et smoke de la tranche V1) ⚠️ ; V3.1 (controller + graphe 2D) et V3.2 (intégration gameplay, extensions UI) ⏳.

### `tasks/animation2d-modernization-tasks.md`

Tâches 1.1 → 5.2 en 🧪 (validations à faire).

### `tasks/shader-source-hot-reload-tasks.md`

T04.02 ⏳, T05.01 🧪, T06.01–T06.02 ⏳ (tests + smoke test documenté).

### `tasks/racinggame-car-profile-parity-plan.md`

9.1–9.3 ⏳ : nettoyage des reliquats, documentation, clôture.

### `tasks/casaengine-mgui-renderer-tasks.md`

T06–T12 en 🧪 (validations ciblées).

### `tasks/casaengine-mgui-backend-extensibility-tasks.md`

Phases 4–6 en 🧪 (Apos, NvgSharp, durcissement final).

### `tasks/mgui-native-dark-theme-plan.md`

T10 🧪 (suite de tests complète), T11 🧪 (smoke visuel manuel).

### `tasks/editor-mgui-dark-theme-plan.md`

T7.2/T7.3 🧪 (validation visuelle manuelle + perf).

### `tasks/cutscene-implementation-plan.md`

Tâches 11 et 16 en 🧪 (validation visuelle utilisateur) ; tests bloqués par des erreurs de compilation de `CasaEngine.Tests`.

### `tasks/sky-environment-implementation-plan.md`

ENV-009 🧪 (centraliser la source de lighting au niveau environnement).

### `tasks/gameplay-mode-implementation-plan.md`

Tâches 6 et 15 ⚠️ (validations finales V1/V2 bloquées).

### `tasks/static-model-import-tasks.md`

Task 6.2 : tester l'import via l'éditeur. Références périmées annotées le 2026-09-06 (projets WPF et importeurs Assimp supprimés, voir ADR-0019).

### `tasks/character-controller-tasks.md`

V3.3 (locomotion avancée) ⚠️ bloquée.

### `tasks/bepu-physics-migration-tasks.md`

Les 4 tranches sont ✅ et mergées dans `main`. Reste : smoke visuel manuel de l'overlay debug physique (TileMapDemo/éditeur) 🧪. Décisions : ADR-0008, ADR-0009.

### `tasks/rpgdemo-collision-keyframes-migration.md`

Script + assets migrés ✅, test ✅, mergé dans `main`. Reste : validation visuelle manuelle in-game 🧪 (attaque à l'épée, herbe, octopus).

### `tasks/archive/editor-infinite-view-distance-tasks.md`

**Terminé le 2026-10-09**, archivé. T1.1 à T1.3 ✅ sur `chantier/rgce-editor-project`, non fusionnée. Vérification indépendante à deux angles : CONFIRMED. `CasaEngine.Tests` : 4 357 sur 4 357. ADR-0121. Reste : le contrôle manuel de l'auteur (molette, cadrage, gizmo, aller-retour en mode Play), et deux P3 et deux P4 reportés (note de T1.3).

### `tasks/archive/rgce-editor-project-engine-tasks.md`

Plan écrit le 2026-10-08, **terminé le 2026-10-08**, archivé. T1 à T9 ✅ en mode AUTO sur `chantier/rgce-editor-project`, non fusionnée. Le premier vérificateur a rendu REFUTED sur une promesse de la doc (restauration octet pour octet d'un `.texture`) ; après correction, le contre-vérificateur a rendu **CONFIRMED**. `CasaEngine.Tests` : 4 317 sur 4 317. ADR-0118, 0119 et 0120. Avis reportés : deux P3 et deux P4, listés dans la note de T9.

### `tasks/audio-system-tasks.md`

Mergé dans `main` ; 4 tâches en 🧪 (L5.2 et M6.4 : validation à l'oreille de la démo ; E8.2 et E8.3 : click-through éditeur, Create Sound et inspecteur `.sound`). Analyse et décisions : [analysis-audio-system.md](audits/analysis-audio-system.md), ADR-0001 et ADR-0002 ; doc : [audio-system.md](../docs/engine/audio-system.md).

### `tasks/psx-spu-capture-conformance-tasks.md`

Fait. Fusionné dans `main` le 2026-11-07, avec le `main` distant (`chantier/main-integration`). Écoute d'`AudioDemo` acceptée par l'auteur le même jour (T3.1).

### `tasks/sound-exclusion-groups-tasks.md`

Fait. Phases 0 à 2 codées sur `chantier/sound-exclusion-groups`, fusionnées dans `main` le 2026-11-07 avant leur recette. Recette acceptée par l'auteur le 2026-11-17 : clic dans l'éditeur et écoute (T1.4, T2.1).

### `tasks/archive/cutscene-property-editing-tasks.md`

Terminé et archivé le 2026-11-19. Toutes les tâches ✅ : recette de l'auteur acceptée (« recette OK »), arbitrages P acceptés en bloc (« Acceptés en bloc »). Fusionné dans `main` et poussé.

### `tasks/archive/cutscene-editor-preview-tasks.md`

Terminé et archivé le 2026-11-19. Toutes les tâches ✅ : recette de l'auteur acceptée (« recette OK »), arbitrages P acceptés en bloc (« Acceptés en bloc »). Fusionné dans `main` et poussé.

### `tasks/archive/cutscene-editor-outliner-details-tasks.md`

Terminé et archivé le 2026-11-19. Toutes les tâches ✅ : recette de l'auteur acceptée (« recette OK »), arbitrages P acceptés en bloc (« Acceptés en bloc »). Fusionné dans `main` et poussé.

### `tasks/archive/cutscene-editor-timeline-tasks.md`

Terminé et archivé le 2026-11-19. Toutes les tâches ✅ : recette de l'auteur acceptée (« recette OK »), arbitrages P acceptés en bloc (« Acceptés en bloc »). Fusionné dans `main` et poussé.

### `tasks/archive/cutscene-editor-transport-tasks.md`

Terminé et archivé le 2026-11-19. Toutes les tâches ✅ : recette de l'auteur acceptée (« recette OK »), arbitrages P acceptés en bloc (« Acceptés en bloc »). Fusionné dans `main` et poussé.

### `tasks/archive/cutscene-editor-structure-tasks.md`

Terminé et archivé le 2026-11-19. Toutes les tâches ✅ : recette de l'auteur acceptée (« recette OK »), arbitrages P acceptés en bloc (« Acceptés en bloc »). Fusionné dans `main` et poussé.

### `tasks/archive/cutscene-editor-placement-tasks.md`

Terminé et archivé le 2026-11-19. Toutes les tâches ✅ : recette de l'auteur acceptée (« recette OK »), arbitrages P acceptés en bloc (« Acceptés en bloc »). Fusionné dans `main` et poussé.

### `tasks/archive/cutscene-editor-fidelity-tasks.md`

Terminé et archivé le 2026-11-19. Toutes les tâches ✅ : recette de l'auteur acceptée (« recette OK »), arbitrages P acceptés en bloc (« Acceptés en bloc »). Fusionné dans `main` et poussé.

### `tasks/archive/cutscene-editor-recette.md`

Faite par l'auteur : recette acceptée le 2026-11-19 (« recette OK »). Un écart signalé (fermeture d'un document modifié sans question), traité par `editor-unsaved-documents-tasks.md` ; un clic du milieu qui ferme un onglet reste non expliqué. Archivée.

### `tasks/cutscene-editor-live-preview-tasks.md`

Plan écrit le 2026-11-19, branche `chantier/cutscene-live-preview`, worktree `D:\development\repo\CasaEngineMonogame-cutscene`. Approuvé par l'auteur le 2026-11-19 (« Approuvé en mode auto »), exception P19 comprise. T0.1 à T3.1 ✅ : `CasaEngine.Tests` 8094/8094, lancements de validation de l'éditeur conformes ; T3.2 (recette de l'auteur) ⏳. Fusionné dans `main` et poussé le 2026-11-20 par la troisième intégration d'`origin/main`, à la demande de l'auteur, avant la recette ; ADR-0146 reste `Proposed`.

### `tasks/origin-main-integration-3-tasks.md`

Plan écrit le 2026-11-20 à la demande de l'auteur (« Merge et pousse », « Tout réunir puis pousser »), branche `chantier/integrate-origin-main-3`. Trois relectures REVISE corrigées, puis READY. T0.1 à T3.2 ✅ : deux fusions sans conflit dans du code, ADR des caméras renumérotées, deux solutions à 0 erreur, `CasaEngine.Tests` 8431/8431, aucun test perdu (comptage par fichier), vérification indépendante CONFIRMED, contrôle des noms commit par commit. `main` avancé et poussé le 2026-11-20 après le dernier commit du plan. Reste : confirmation de P1 à P9 par l'auteur ; la session des caméras doit reprendre ce `main` et renuméroter ses deux ADR de branche (+3).

### `tasks/editor-unsaved-documents-tasks.md`

Plan approuvé d'avance le 2026-11-19 (mode autonome), branche `chantier/cutscene-property-editing`. Phases 0 à 3 exécutées ; builds des deux solutions à 0 erreur, 6640 tests verts, lancement de contrôle fait (sortie automatisée code 0, rien enregistré). Reste la recette de l'auteur.

### `tasks/origin-main-integration-tasks.md`

Plan approuvé d'avance le 2026-11-19 (mode autonome). Phases 0 à 3.1 exécutées ; builds à 0 erreur, 8031 tests du moteur et 5301 de MGUI verts, aucun test perdu (0 écart sur 4 arbres), lancement de contrôle fait (code 0). Reste T3.2 (avance de `main`), le clic réel de T2.1 et la confirmation de l'écart à P4 sur `.claude/settings.json`.

### `tasks/archive/mgui-package-alignment-tasks.md`

**Terminé le 2026-09-13**, archivé ; mergé dans `main` le 2026-09-14 (non poussé), verifier CONFIRMED. O1 (Content Browser dessiné en blocs blancs) est corrigé le 2026-09-14 sur la branche `fix/ui-primitive-blend-state` : `CasaDrawStateController` passe désormais le blend state résolu à `PrimitiveBatch.Begin`, comme MGUI `df22af7`. Reste à trancher O2 (test `EditorThemeAsset_Disables_Docking_Accent_Bars` en échec sur la partie `Accent` du docking MGUI). Dans MGUI, `casaengine/pin-fontstashsharp` (`0f7eb16`, le commit que référence CasaEngine) est mergée dans `develop` (`23cab97`), non poussé : pousser `develop` de MGUI avant `main`.
