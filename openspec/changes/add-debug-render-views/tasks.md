# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Taille : S petite, M moyenne.

- **Builds** : les deux solutions, sans erreur, et `CasaEngine.csproj` avec `-p:CasaEngineDebugTools=false` dans un dossier à part.
- **Test rouge d'abord** : le test cité est écrit et échoue avant le code. Les tests d'image sont des `[GpuFact]`, en série, et vérifient aussi que l'outil remis rend l'image d'origine et l'état du `GraphicsDevice`.
- **Tests ciblés** : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`. Suite complète en 5.2 seulement.
- **Documentation** : dans le commit de la tâche, avec `README.md` et `docs/documentation-coverage.md`.

## Voies et dépendances

| Voie | Tâches | Attend |
|---|---|---|
| État et effets | 1.1, puis 1.2 | fusion d'`integration/audit-majors` ; tâche 2.2 d'`add-debug-measurements` |
| Fil de fer | 2.1 | 1.2 |
| Vues | 3.1, puis 3.2, puis 3.3 | rien pour 3.1 ; 2.1 pour 3.2 |
| Tri figé | 4.1 | 1.1, fusion de `fix/dynamic-body-drawn-pose`, pas en même temps que le groupe 2 d'`add-debug-game-inspection` |
| Fin | 5.1, 5.2 | tout |

3.1 (shaders) peut partir tout de suite. Une fois 1.1 faite, 4.1 avance à côté de 1.2 puis 2.1, qui se suivent : elles touchent les mêmes renderers.

## 1. Effets et familles

- [x] ✅ 1.1 Ajouter `RenderDebugState` et les interrupteurs d'effets (M ; D1, D2, D6). Test rouge : `RenderDebugStateTests.cs` : monde et cache inchangés, effet absent indisponible, exposition animée par le jeu gardée, nouveau monde, fin de session, zéro octet au repos ; `[GpuFact]` par effet. Ajouter `RenderDebugTools` à `Tools/publish-launcher.sh`. Docs : ADR-0508, guide `debug-tools.md` du moteur. Commit : `feat(debug): switch the effects of a view off`
- [ ] 🧪 1.2 Ajouter les interrupteurs par famille (M ; D3). Test rouge : `[GpuFact]` par famille, statique et skinné ; ombre gardée ; files vides après cent images cachées ; menu visible sans l'interface du jeu. Docs : guide. Commit : `feat(debug): hide a family of draws` — reste à voir à l'écran : le menu des outils visible sur un jeu dont l'interface est masquée (avec 5.1)

## 2. Fil de fer

- [x] ✅ 2.1 Ajouter `render.view` avec `Normal` et `Wireframe` sur les deux chemins (M ; D4). Test rouge : `[GpuFact]`, un quadrilatère statique et skinné : bords peints, centre vide, biais de profondeur et faces cachées gardés, aucun état créé par image. Docs : guide. Commit : `feat(debug): show the triangles of a scene`

## 3. Vues de contrôle

- [x] ✅ 3.1 Ajouter `DebugView.fx`, ses techniques skinnées, et supprimer les deux techniques sans appelant (M ; D4). Test rouge : test de couverture des shaders, chaque technique existe et compile ; silhouette égale à celle du shader ordinaire, trous et deux modes de déformation compris. Docs : ADR-0509, `materials-and-shaders.md`. Commit : `feat(shaders): add the debug view shader`
  - Fait : shader, techniques, ADR-0509 et docs ; tests de couverture rouges (6/6) puis verts ; les deux solutions construisent ; `DebugViewShaderGpuTests` (4) verts, et le test statique tombe quand la découpe alpha est retirée du shader.
  - Variante instanciée retirée le 2026-12-25 avec le rendu instancié du moteur (ADR-0519, décision de l’auteur) : `DebugView.fx` n’a que les techniques statiques.
- [x] ✅ 3.2 Ajouter `Unlit`, `Normals` et `Depth`, avec `render.depth_range` et `render.view_skipped` (M ; D4). Test rouge : `[GpuFact]`, couleur attendue d'une normale connue et d'une distance connue, statique et skinné ; shader de projet compté ; aucun effet après la scène. Docs : guide. Commit : `feat(debug): show albedo, normals and depth`
- [ ] ⚠️ 3.3 Ajouter `Lighting only`, `No texture` et `Overdraw` (M ; D4). Test rouge : `[GpuFact]`, texture sans effet sur l'image, éclairage gardé, matériau non modifié, une à trois couches de plus en plus claires. Docs : guide, planche des vues. Commit : `feat(debug): show lighting alone and overdraw`

  - Bloquée (2026-12-25), point ouvert : D4 demande pour `Lighting only` et `No texture` le matériau d'origine avec une texture blanche, mais le spec exige que les trous d'une texture découpée restent des trous ; une texture blanche (alpha 1) les bouche, car la découpe lit l'alpha de cette texture. Choix attendu : (a) un paramètre uniforme dans les shaders de matériau qui blanchit le RVB du texel et garde son alpha, sans nouvelle technique ; (b) une copie blanche de chaque texture découpée, gardant son alpha, faite par l'outil ; (c) les matériaux découpés gardent leur texture et comptent dans `render.view_skipped`.

## 4. Tri figé

- [ ] ⏳ 4.1 Ajouter `render.freeze_visible` (S ; D5). Test rouge : `FrozenVisibilityTests.cs` : objet hors champ jamais dessiné après rotation, indisponible sans caméra libre, levé avec elle, ombres suivant leur règle, deux vues. Docs : guide. Commit : `feat(debug): freeze the visible set and look around it`

## 5. Démo et validation

- [ ] ⏳ 5.1 Compléter `DebugToolsDemo` : feuillage découpé, surfaces transparentes, bloom, occlusion et brouillard (S). Validation : démo lancée, une capture par vue, toutes regardées. Docs : `demos-and-samples.md`. Commit : `feat(demos): cover every debug view in the debug tools demo`
- [ ] ⏳ 5.2 Validation finale : builds ; suite complète par groupes sous le chien de garde, graphiques en série, aucun autre `testhost` ; `Tools/publish-launcher.sh` ; `openspec validate --all` ; `bash Tools/check-docs.sh --strict` ; relecture par un agent indépendant, documents par `doc-verifier`. Commit : `docs(openspec): record the validation of the debug render views`

## Essais à l'écran de l'auteur, en une fois, dans la démo

- **E1** Couper puis remettre chaque effet et chaque famille.
- **E2** Passer toutes les vues : elles se lisent sans explication.
- **E3** Figer les objets visibles, puis tourner autour.
- **E4** Dans l'éditeur, hors du Play puis en Play : mêmes outils, rien ne reste après Stop.

## Workflow follow-up

- Archiver après la fusion et les essais, avec `openspec-archive-change`.
