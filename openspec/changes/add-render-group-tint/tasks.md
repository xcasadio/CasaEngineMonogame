# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked. Branche `chantier/scene-tint-and-cutscene-tracks`, base `b59012862`. Les quatre changements de la branche s'exécutent dans cet ordre : `add-render-group-tint`, `add-screen-veils-and-stepped-fades`, `add-entity-transform-track`, `add-camera-shake`. Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests ciblés par tâche (`dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~..."`) ; la suite entière une seule fois, à la fin de `add-camera-shake`. Feu vert du coordinateur reçu le 2026-12-24, avec les corrections de la vérification.

## 1. Runtime

- [x] ✅ 1.1 Initialiser les sous-modules MGUI et NvgSharp, relire les lignes citées, puis écrire `RenderGroupComponent`, `RenderGroupSystem` et la composition des contributions (design, décisions 1 et 2). Validation : tests de l'appartenance (enfant, exclusion, second marqueur, entité déplacée d'un parent à l'autre), de la composition à une, deux et trois contributions, de la poignée périmée, de `World.Clear` ; zéro allocation. Build runtime. Commit : `feat(rendering): add render groups with tint contributions`
- [x] ✅ 1.2 Teinter les modèles à squelette par leur groupe (design, décision 3). Validation : teinte du composant seule, du groupe seule, des deux ; valeurs du pas dessiné ; image inchangée sans contribution. Build runtime et tests ciblés. Commit : `feat(rendering): tint skinned meshes by render group`
- [x] ✅ 1.3 Ajouter `GroupTint.fxh`, la constante dans `UnlitTexture.fx`, son écriture dans `RenderPass` et `InstanceBatcher`, et la clé d'instanciation (design, décisions 3 et 4). Validation : shaders compilés pour OpenGL et DirectX ; tests GPU au neutre bit à bit, en `Legacy` et `LinearHdr`, noir à 1, cible grise à 1 (texture encore visible), modèle d'effet intact, couche d'arrière-plan, transparent, lots conservés, note d'un shader de projet. Les deux builds. Commit : `feat(rendering): tint unlit static models by render group`
- [x] ✅ 1.4 Teinter `LitForward.fx` (design, décision 3), et lever l'hypothèse de `COLOR0`. Validation : les deux profils ; neutre bit à bit, avec et sans couleur de sommet ; noir à 1 ; cible au-dessus de 1. Les deux builds. Commit : `feat(rendering): tint lit static models by render group`
- [x] ✅ 1.5 Teinter `LitPbr.fx` (design, décision 3). Validation : les deux profils ; neutre bit à bit sur les six pixel shaders ; noir à 1 ; lumière ajoutée inchangée. Les deux builds. Commit : `feat(rendering): tint PBR static models by render group`
- [x] ✅ 1.6 Dessiner les contributions au temps de rendu (design, décision 5). Validation : états par pas, plusieurs commits par image, retrait différé à la fin, retrait immédiat à l'arrêt, pause ; zéro allocation. Build runtime et tests ciblés. Commit : `feat(rendering): draw render group tints at the render time of their clock`

## 2. Effets et cutscenes

- [x] ✅ 2.1 Ajouter l'élément `group_tint` : données, lecture, écriture, version, validation, exécution (design, décision 6). Validation : aller-retour, une erreur par règle, fichier de version 10 réécrit à l'octet, arrêt, fin, boucle, effet sans ancre dessiné au pas de l'horloge du directeur, groupe absent. Build runtime et tests ciblés. Commit : `feat(effects): add the group tint element`
- [x] ✅ 2.2 Ajouter l'action `TintGroup` (design, décision 7). Validation : aller-retour, validation, horloge du monde et horloge du jeu, nouvelle cible en cours de rampe, couleur seule, quantité seule, couleur changée au milieu d'une rampe de quantité qui continue, durée nulle, arrêt, échec d'une branche, lecture de remplacement. Build runtime et tests ciblés. Commit : `feat(cutscenes): add the TintGroup action`

## 3. Éditeur

- [x] ✅ 3.1 Éditer et prévisualiser `group_tint`, avec le sol témoin (design, décision 8). Validation : ajout, réglage, annulation, enregistrement, timeline, aperçu. Build éditeur et tests ciblés ; 🧪 jusqu'à la recette de l'auteur. **Recette acceptée par l'auteur le 2026-12-24**, sur les captures `vfx-tint2-final.png` (aperçu avec le sol témoin teinté, inspecteur et timeline de l'effet). Commit : `feat(editor): edit and preview group tint elements`
- [x] ✅ 3.2 Éditer et prévisualiser `TintGroup`, et vérifier le composant dans l'inspecteur générique. Validation : catalogue, propriétés, résumé, durée, barre de timeline, document en lecture seule, annulation. Build éditeur et tests ciblés ; 🧪 jusqu'à la recette de l'auteur. **Recette acceptée par l'auteur le 2026-12-24**, sur les captures `cutscene-tint-final.png` (aperçu, inspecteur et timeline de l'action) et `group-final.png` (composant Render Group dans l'inspecteur générique). Commit : `feat(editor): edit TintGroup cutscene actions`

## 4. Démo et documentation

- [x] ✅ 4.1 Ajouter la démo « Render group tint » et la documentation de `proposal.md`, avec les deux limites de la règle d'ADR-0296 : la lumière ajoutée (spéculaire, émission, réflexion) reste, et la quantité 1 donne `texel × couleur`. Validation : démo lancée, captures par le jeu lui-même, contrôle de la documentation vert ; 🧪 jusqu'à la recette de l'auteur. **Recette acceptée par l'auteur le 2026-12-24.** Commit : `docs(rendering): document and demonstrate render group tints`

## Workflow follow-up

- Recette de l'auteur : démo, aperçus et inspecteurs.
- ADR-0436 de `Proposed` à `Accepted`, puis `openspec archive add-render-group-tint` en premier des quatre, après la fusion : le nombre d'actions reconnues suit cet ordre.
