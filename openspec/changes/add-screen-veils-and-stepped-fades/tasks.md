# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked. Branche `chantier/scene-tint-and-cutscene-tracks`, après `add-render-group-tint`. Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests ciblés par tâche ; la suite entière une seule fois, à la fin de `add-camera-shake`. Feu vert du coordinateur reçu le 2026-12-24, avec les corrections de la vérification.

## 1. Fondu au pas

- [ ] ⏳ 1.1 Reporter `PoseFade` avec ses trois surcharges : pleine vue, balayage, dégradé (design, décision 1). Validation : `ScreenEffectServicePoseTests` réécrits ; mêmes octets que `Update` à la même avancée ; bornes ; zéro allocation. Build runtime. Commit : `feat(rendering): pose a screen fade at a given progress`
- [ ] ⏳ 1.2 Accepter `FadeScreen` sur l'horloge du jeu, avec la pose de la cible par `RaiseEnded` (design, décisions 1 et 2). Validation : `ManualClockScreenFadeTests` réécrits en secondes ; les trois formes ; durée nulle ; pas retenu ; plusieurs pas par image ; arrêt, échec, remplacement, `World.Clear`, libération du directeur ; image du dégradé rendue ; sans service ; zéro allocation. Build runtime et tests ciblés. Commit : `feat(cutscenes): step screen fades on a game-driven clock`

## 2. Voiles

- [ ] ⏳ 2.1 Ajouter les voiles indépendants au service et leur dessin (design, décision 3). Validation : tests d'image des trois mélanges, de l'ordre à rang égal et différent, avec le voile principal, sous caméra 2D et perspective, après l'interface ; opacité en additif et en soustractif ; deux vues d'un même monde, deux mondes, monde endormi puis repris, `World.Clear` ; voile principal inchangé, son quad sous caméra 2D compris quand un voile est à l'ordre par défaut ; zéro allocation. Build runtime et tests ciblés. Commit : `feat(rendering): draw several screen veils`
- [ ] ⏳ 2.2 Ajouter l'élément `screen_veil` : données, lecture, écriture, validation, exécution, temps de rendu (design, décisions 4 et 5). Validation : aller-retour, une erreur par règle, fichier ancien réécrit à l'octet, trois éclairs, voile tenu, arrêt, effet sans ancre dessiné au pas de l'horloge du directeur, sans service. Build runtime et tests ciblés. Commit : `feat(effects): add the screen veil element`

## 3. Éditeur

- [ ] ⏳ 3.1 Éditer et prévisualiser `screen_veil` (design, décision 6). Validation : ajout, réglage, annulation, enregistrement, timeline, aperçu `.vfx` et aperçu de cutscene. Build éditeur et tests ciblés ; 🧪 jusqu'à la recette de l'auteur. Commit : `feat(editor): edit and preview screen veil elements`

## 4. Démo et documentation

- [ ] ⏳ 4.1 Ajouter un éclair à `CutsceneManualClockDemo` et la démo « Screen veils », compléter la documentation de `proposal.md` (règle de choix, pas d'avance et `from` de `FadeScreen`, éclair en deux fondus, voile qui reste sur sa cible), et noter T5.1 faite dans `docs/tasks/cutscene-seconds-tasks.md`. Validation : démos lancées, captures par le jeu lui-même, contrôle de la documentation vert ; 🧪 jusqu'à la recette de l'auteur. Commit : `docs(rendering): document and demonstrate screen veils`

## Workflow follow-up

- Recette de l'auteur : démos et aperçus.
- ADR-0398 de `Proposed` à `Accepted`, puis `openspec archive add-screen-veils-and-stepped-fades`, après la fusion.
- Sort de la branche `chantier/screen-fade-game-clock` : décision de l'auteur.
