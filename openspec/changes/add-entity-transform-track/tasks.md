# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked. Branche `chantier/scene-tint-and-cutscene-tracks`, après `add-screen-veils-and-stepped-fades`. Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests ciblés par tâche ; la suite entière une seule fois, à la fin de `add-camera-shake`. Feu vert du coordinateur reçu le 2026-12-24, avec les corrections de la vérification.

## 1. Runtime

- [x] ✅ 1.1 Ajouter la loi par clé et les lois `accelerate` et `decelerate` à `EffectTrack`, avec leur lecture et leur écriture partagées (design, décision 3). Validation : valeurs aux bornes et au milieu, au temps et au pas ; aller-retour ; refus sur une piste de booléens ou de choix ; fichier ancien réécrit à l'octet ; zéro allocation. Build runtime et tests des effets. Commit : `feat(effects): let a track key choose the curve of its segment`
- [x] ✅ 1.2 Ajouter l'action `AnimateTransform` : données, lecture, écriture, validation (design, décisions 1 et 2). Validation : aller-retour, une erreur par règle. Build runtime et tests ciblés. Commit : `feat(cutscenes): add the AnimateTransform action format`
- [x] ✅ 1.3 Exécuter l'action (design, décisions 2, 4, 5 et 6). Validation : trois propriétés, seules et ensemble ; deux axes de décalage ; entité enfant ; horloge du monde à deux cadences ; horloge du jeu ; placement ; fin exacte ; `keep` et `restore` à la fin, à l'arrêt, à l'échec d'une branche, au remplacement et à `World.Clear` ; avec une horloge de rendu, dernière clé dessinée puis retour en coupe au pas suivant ; entité refusée ou retirée ; zéro allocation par pas. Build runtime et tests ciblés. Commit : `feat(cutscenes): animate an entity transform from keyed tracks`

## 2. Éditeur

- [ ] ⏳ 2.1 Partager l'éditeur de clés et l'étendre à la loi par clé, dans l'inspecteur `.vfx` (design, décision 7). Validation : tests existants de l'inspecteur, loi par clé, annulation. Build éditeur ; 🧪 jusqu'à la recette de l'auteur. Commit : `feat(editor): edit the curve of a track key`
- [ ] ⏳ 2.2 Éditer `AnimateTransform` : catalogue, propriétés, résumé, durée, timeline, document en lecture seule. Validation : ajout, réglage, annulation, enregistrement, aperçu. Build éditeur et tests ciblés ; 🧪 jusqu'à la recette de l'auteur. Commit : `feat(editor): edit AnimateTransform cutscene actions`

## 3. Démo et documentation

- [ ] ⏳ 3.1 Ajouter la démo « Entity transform track » et la documentation de `proposal.md`. Validation : démo lancée, captures par le jeu lui-même, contrôle de la documentation vert ; 🧪 jusqu'à la recette de l'auteur. Commit : `docs(cutscenes): document and demonstrate entity transform tracks`

## Workflow follow-up

- Recette de l'auteur : démo, éditeur de clés, aperçu.
- ADR-0405 de `Proposed` à `Accepted`, puis `openspec archive add-entity-transform-track`, après celui de `add-render-group-tint`.
