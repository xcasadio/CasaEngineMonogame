# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked. Branche `chantier/scene-tint-and-cutscene-tracks`, après `add-entity-transform-track`. Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests ciblés par tâche ; la suite entière une seule fois, en 4.1, pour les quatre changements de la branche. Feu vert du coordinateur reçu le 2026-12-24, avec les corrections de la vérification.

## 1. Runtime

- [x] ✅ 1.1 Relever les lecteurs de la vue et de l'œil dans le rendu, puis ajouter la couche de décalage à la caméra et à `RenderFrameFactory` (design, décision 1) ; `CameraOccluderSystem` lit l'œil et la vue sans secousse. Validation : vue identique au bit près sans secousse ; œil et vue cohérents ; position, cible et plans inchangés ; caméra enfant ; pose présentée ; désignation à la souris ; un décor à la limite du masquage garde sa visibilité pendant une secousse. Build runtime et tests des caméras. Commit : `feat(rendering): add an additive view offset to cameras`
- [x] ✅ 1.2 Écrire la loi et le système des secousses, avec l'API de jeu (design, décisions 2 et 4). Validation : les deux formes, l'enveloppe, les bornes, la fin exacte, la graine, la somme, deux cadences, la pause, la poignée périmée, la caméra retirée, `World.Clear` ; zéro allocation. Build runtime et tests ciblés. Commit : `feat(rendering): add camera shakes`
- [x] ✅ 1.3 Ajouter l'action `CameraShake`, sur les deux horloges et au temps de rendu (design, décisions 3 et 5). Validation : aller-retour, une erreur par règle, `wait` vrai et faux, plan et piste en cours, coupe, arrêt, échec, remplacement, pas retenu, interpolation. Build runtime et tests ciblés. Commit : `feat(cutscenes): add the CameraShake action`

## 2. Éditeur

- [ ] 🧪 2.1 Éditer et prévisualiser `CameraShake` (design, décision 6). Validation : catalogue, propriétés, résumé, durée, timeline, annulation, enregistrement, aperçu. Build éditeur et tests ciblés ; 🧪 jusqu'à la recette de l'auteur. Commit : `feat(editor): edit CameraShake cutscene actions`

## 3. Démo et documentation

- [ ] 🧪 3.1 Ajouter la démo « Camera shake » sur un plan qui suit une entité, et la documentation de `proposal.md`. Validation : démo lancée, captures par le jeu lui-même, contrôle de la documentation vert ; 🧪 jusqu'à la recette de l'auteur. Commit : `docs(cutscenes): document and demonstrate camera shakes`

## 4. Intégration de la branche

- [ ] 🧪 4.1 Pour les quatre changements : les deux builds complets ; après l'accord du coordinateur, la suite entière par `Tools/test-resources/run-test-groups.sh`, par groupes, sans autre `testhost` sur la machine ; les quatre changements valides avec `openspec validate --strict`, et aucun nouvel échec de `--all --strict`, qui en a sept avant la branche ; le contrôle de la documentation ; puis la vérification indépendante. Validation : sorties et verdict notés ici. Commit : `docs(openspec): record the final checks of the cutscene tracks`

Résultats du 2026-12-24, sur `80bdc726c` (`main` `85dc1f232` intégré par `7961c6f92`) :

- Les deux builds complets : 0 erreur.
- Suite entière, groupe par groupe, sans parallélisme, sous la surveillance des objets USER (20 au plus) : 16 500 tests, 0 échec, 0 ignoré. Le groupe `Diagnostics` ne contient aucun test. Les tests tournent dans `dotnet` (`RunConfiguration.DotNetHostPath`), avec un script équivalent à `run-test-groups.sh`, car un `.exe` neuf reste suspendu sur cette machine.
- `openspec validate --strict` : les quatre changements valides. `--all --strict` : 13 valides, 7 en échec, les sept d'avant la branche.
- Contrôle de la documentation : une seule ancre morte, dans `docs/engine/demos-check-notes.md`, présente avant la branche.
- Vérification indépendante de `80bdc726c` : approuvée avec réserves, aucune bloquante. Corrigées : le retour de deux transformations qui se chevauchent (`433004524`), trois comportements sans test (`0e4b674f7`), les textes (`4715cfed7`).
- `main` `51ff01a49` (modules de particules) intégré par `79a848d7d` : les deux builds à 0 erreur, groupes `Cutscenes`, `EditorServices`, `Scene`, `Rendering`, `Effects`, `Particles` et panneaux d'éditeur des cutscenes, des effets et des particules à 0 échec, tests graphiques en série. La suite entière n'a pas été relancée.
- Reste la vérification de ces changements.

## Workflow follow-up

- Recette de l'auteur : démo et aperçu.
- ADR-0417 de `Proposed` à `Accepted`, puis `openspec archive add-camera-shake`, en dernier des quatre.
