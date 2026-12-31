# Tasks

Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done, ⚠️ Blocked. Branche `feat/cutscene-group-visibility`, base `8741947ee`. Un commit par tâche, qui met ce fichier à jour. Tests ciblés ; la suite complète revient au relecteur. Accord du coordinateur du 2026-12-25.

- [x] ✅ 1. Attacher à l'horloge du directeur l'entité visée par `SetVisible`. Validation : directeur à 15 pas, 60 images par seconde, sol sans horloge, chaque image contrôlée ; entité déjà sur une autre horloge ; détachement après la lecture. Commit : `fix(cutscenes): draw SetVisible with the step it changes at`
- [x] ✅ 2. Cacher un groupe de rendu : `RenderGroupSystem.Hide` et `Show`, dessin, ombres, lumières. Validation : les scénarios de `render-group-visibility`, zéro allocation. Commit : `feat(rendering): hide and show a render group`
- [x] ✅ 3. `SetVisible` sur un groupe : données, fichier, validation, exécution, fin, éditeur, documentation. Validation : les scénarios de `cutscene-actions`, éditeur, les deux builds. Commit : `feat(cutscenes): show and hide a render group with SetVisible`
- [x] ✅ 4. La même règle pour `ShowSprite`, `HideSprite` et `FadeEntity`, sur la branche `feat/effect-captures` à la demande du coordinateur (2026-12-25). Validation : sprite montré, caché et replacé, chaque image contrôlée ; fondu instantané et de deux pas sur un corps sans horloge, captures immédiate et différée. Commit : `fix(cutscenes): draw sprites and fades with the step they change at`
- [x] ✅ 5. Réserves de la relecture : visibilité attachée seule, cible vide lue comme absente. Validation : entité déplacée par le jeu à chaque image, avec et sans pas après la lecture ; bascule des deux cibles dans l'éditeur, enregistrée et relue ; lens flare, film de fond et occulteur de caméra d'un groupe caché. Commits : `fix(cutscenes): attach only the visibility of what SetVisible changes`, `fix(cutscenes): read an empty target of SetVisible as absent`, `test(rendering): cover the flare, the film and the occluder of a hidden group`
- [x] ✅ 6. La règle de la tâche 5 pour `ShowSprite`, `HideSprite` et `FadeEntity`. Validation : sprite et corps que le jeu déplace, anime ou teinte à chaque image ; geste pendant un fondu ; placement qui coupe le corps ; valeur écrite par le jeu après la fin, sans pas. Commit : `fix(cutscenes): attach only what sprites and fades change`

## Suite

- Recette de l'auteur, puis ADR-0463 à `Accepted` et archivage après `add-render-group-tint`.
