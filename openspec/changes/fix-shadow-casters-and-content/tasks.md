# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée créée depuis `main`.

Plan approuvé par l'auteur le 2026-12-23. Ordre des chantiers : après `fix-editor-data-loss`, avant `fix-child-entity-world-pose`.

Validation commune, non répétée : le build des solutions touchées (`dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`), les tests ciblés cités, les tests `[GpuFact]` en série, et `bash Tools/check-docs.sh --strict` quand un document change. Chaque test nouveau est lancé une fois **avant** le correctif, et son échec est noté sous la tâche.

Les trois groupes sont indépendants.

## 1. Ombres des objets hors champ

- [ ] ⏳ 1.1 Ajouter le chemin de soumission des casters seuls, sans l'appeler encore (design, décisions 2 et 3). Commit : `feat(rendering): add a caster-only submission path for the shadow map`.
  - Fichiers : `Entity.cs`, `SceneComponent.cs`, `StaticModelSubMeshComponent.cs`, `SkinnedMeshComponent.cs`, `StaticMeshRendererComponent.cs`, `SkinnedMeshRendererComponent.cs`, `RenderContext`, `ShadowPass.cs`.
  - Tests, nouveau `CasaEngine.Tests/Rendering/ShadowCasterSubmissionTests.cs` : une entité avec maillage, sprite et particules ne soumet que le maillage, dans la liste des casters ; `CastShadows` faux, entité inactive ou cachée, couche d'arrière-plan : rien ; la liste est vide après la vue et après une exception ; le numéro de soumission des objets visibles ne change pas.
  - Builds : les deux solutions.
  - Documentation impact: None, le chemin n'est pas encore appelé.
- [ ] ⏳ 1.2 S10-D15 : interroger l'index avec le volume de la lumière (décisions 1 et 2), avec l'ADR (`Proposed`) et son index. Commit : `fix(rendering): cast shadows from objects outside the camera frustum`.
  - Fichiers : `World.cs`, `ShadowPass.cs` (recherche de la lumière partagée).
  - Tests : dans la même classe, un caster derrière la caméra est dans la liste des casters et pas dans celle de la couleur ; un objet visible n'y est pas en double ; ombres inactives ou aucune lumière à ombres : aucune deuxième requête ; projection perspective ; depth warp actif ; zéro allocation par image après la première, avec `AllocationWindow`. `[GpuFact]` : la carte d'ombre contient le caster statique, puis le skinné, hors champ, avec le skinné vidé avant puis après le statique ; l'image couleur ne montre pas l'objet, mais son ombre. Verts sans changement : `DepthWarpCullingTests`, `DrawHiddenEntitiesTests`.
  - Docs : `docs/engine/render-pipeline.md:206`, `docs/engine/shadow-settings.md`, `docs/architecture/render-pipeline.md:158, 225, 280`, `docs/architecture/models.md:82-83`, `docs/documentation-coverage.md`.
- [ ] ⏳ 1.3 Montrer et mesurer. Ajouter un caster hors champ à `StaticShadowValidationDemo`, lancer les démos qui activent les ombres (dont `EnvironmentShowcaseDemo` et une démo à maillage skinné), et noter sous la tâche les draw calls et le temps CPU avant et après. Vérifier aussi la vue de l'éditeur, avec des entités cachées. Commit : `feat(demos): show the shadow of an off-screen caster`. Docs : la page des démos si la description change. La tâche reste 🧪 tant que l'auteur n'a pas vu la démo.

## 2. Préréglages de particules

- [ ] 🧪 2.1 S19-D17 : corriger les préréglages de l'éditeur (décision 5). Commit : `fix(editor): make the particle presets visible`.
  - Fichiers : `GameEditor.cs`, nouveau `ParticleEmitterPresets.cs` dans `CasaEngine.Editor`.
  - Tests, nouveau `CasaEngine.Tests/Particles/ParticleEmitterPresetsTests.cs` : pour chaque préréglage, simuler ; l'alpha d'une particule est supérieur à 0 au milieu de sa vie ; `StartColor` a un alpha non nul à t = 0.
  - À la main : créer chaque effet dans l'éditeur ; l'aspect est validé par l'auteur (🧪 jusque-là).
  - Docs : `docs/engine/particles.md:9, 208-209`, `docs/editor/particles-editor.md:191`, `docs/tutorials/particles.md:134-138`, avec la façon de corriger un ancien fichier ; captures si elles montrent un effet vide.
  - Fait : préréglages extraits dans `ParticleEmitterPresets` puis corrigés. Rouge avant le correctif : 6 des 8 cas de `ParticleEmitterPresetsTests` (Default, Fire Loop, Smoke Puff ; alpha à la naissance et à mi-vie), Spark Burst vert ; 77/77 verts après, avec `ParticleAssetInspectorPanelTests` et `EditorRemoteParticleCommandsTests`. Capture du tutoriel reprise.
  - À la main, par l'auteur : l'aspect (🧪). Les préréglages n'ont pas de texture : leurs particules sont des carrés magenta et blancs (voir Points ouverts).
- [ ] 🧪 2.2 S19-D17 : corriger la démo (décision 5). Commit : `fix(demos): make the fire and smoke particles visible`.
  - Fichiers : `ParticleSystemDemo.cs` (289, 376).
  - Test : pas de test unitaire, la démo construit ses émetteurs dans une scène ; lancer `ParticleSystemDemo` et comparer une capture avant et après.
  - Docs : la page des démos, si elle signale le défaut.
  - Fait : Spark Burst et Smoke Puff ont un `StartColor` blanc et leur dégradé dans `ColorOverLifetime`, sans `AlphaOverLifetime`. Build des démos propre ; captures avant et après à 1,5 s et 3,3 s : les étincelles, absentes avant, se voient. Images de la doc reprises.
  - À la main, par l'auteur : l'aspect (🧪) ; la fumée reste un nuage blanc (voir Points ouverts).
- [ ] 🧪 2.3 S19-D17 : retirer Fire, Smoke et Magic de « Start Gradient », boutons et valeurs texte (décision 5). Commit : `fix(editor): refuse the invisible presets as a start gradient`.
  - Fichiers : `ParticleAssetInspectorPanel.cs` (`AddGradientRow`, `CreateGradientEditor`, `TryApplyGradientPreset`).
  - Test, dans `ParticleAssetInspectorPanelTests` : la ligne « Start Gradient » n'a plus ces trois boutons et garde White, Spark, Ember et Reset ; « Color Lifetime » les a tous.
  - Test, dans `EditorRemoteParticleCommandsTests` : `particle.set_property` refuse `fire`, `smoke`, `magic` et `magicblue` pour `startgradient` et ses deux synonymes, avec un message qui cite `colorlifetime` ; l'asset et l'historique ne changent pas ; `spark`, `ember`, `white` et une couleur restent acceptés ; `colorlifetime=fire` aussi (test existant). `--set-particle-property` passe par la même commande.
  - Docs : `docs/editor/particles-editor.md`, `docs/editor/editor-remote-control.md:128, 202, 218`, `docs/tutorials/particles.md` si elle fait cliquer un de ces boutons.
  - Fait : boutons retirés de « Start Gradient » ; `startgradient` et ses synonymes refusent `fire`, `smoke`, `magic`, `magicblue`. Rouge avant : 7 cas de `ParticleAssetInspectorPanelTests` ; 89/89 verts après, avec les tests des préréglages et des commandes à distance. Les tests du refus sont dans `ParticleAssetInspectorPanelTests`, pas dans `EditorRemoteParticleCommandsTests` : l'hôte factice de ce dernier n'exécute pas l'inspecteur, où le refus est écrit ; ils passent par `TryApplyPropertyValue` avec `EditorRemoteParticleCommands.Validate`, le chemin de `particle.set_property`.
  - À la main, par l'auteur : voir les deux lignes de dégradé dans l'inspecteur (🧪).

## 3. Tuiles cassables

- [ ] 🧪 3.1 S17-D1 : un corps par cellule cassable (décision 6). Commit : `fix(tilemap): give each breakable cell its own collision body`.
  - Fichiers : `TileMapComponent.cs` (`RebuildCollisionChunkForType`).
  - Tests, dans `TileMapBreakableTileTests` : trois cellules cassables voisines donnent trois corps, et retirer la tuile du corps du milieu ne vide que la cellule du milieu ; des cellules pleines voisines restent fusionnées, même mêlées à des cassables ; `Blocked` et `NoContactResponse`. Les tests existants qui supposent un rectangle fusionné d'herbe sont adaptés, avec la raison notée. Verts sans changement : `TileMapCollisionChunkTests`, `TileMapCollisionLifecycleTests`, `TileMapCollisionPlacementTests`.
  - À la main : RPGDemo, `map_1_1`, couper l'herbe à l'épée et à la pierre ; la touffe frappée disparaît.
  - Docs : `docs/engine/tilemaps.md:38, 210`, `docs/architecture/tilemaps.md:139-141` ; relire `docs/tutorials/tile-map.md`.
  - Fait : une cellule cassable sans volume rectangulaire a son propre corps. Rouge avant le correctif : 3 cas (trois cellules cassables en `NoContactResponse` et `Blocked`, murs mêlés à une cassable) ; le cas du coup large passait déjà, la reconstruction laissant le second contact atteindre le rectangle restant. 132/132 tests `TileMap` verts après, sans adaptation des tests existants. Les volumes de tuile avaient déjà un corps par cellule.
  - À la main, par l'auteur : RPGDemo, `map_1_1`, couper l'herbe à l'épée et à la pierre (🧪). Aucune automatisation existante ne pilote le joueur de RPGDemo.

## 4. Intégration

- [ ] ⏳ 4.1 Valider l'ensemble : les deux builds, la suite par groupes sous le chien de garde (`bash Tools/test-resources/run-test-groups.sh`, aucun autre `testhost` en cours), les tests graphiques en série, `openspec validate --all`, `bash Tools/check-docs.sh --strict`. Faire relire le code par un agent `general-purpose` sur opus et les documents par `doc-verifier`. Noter les sorties et les verdicts sous la tâche. Commit : `docs(openspec): record the validation of the shadow and content fixes`.

## Exécution en parallèle

Demande de l'auteur du 2026-12-23. Règles communes :

- Au plus 4 workers à la fois, relecteurs compris, et un commit par tâche, fait par un seul worker après réunion des parties.
- Dans une tâche : fixer d'abord les signatures nouvelles, puis code et tests s'écrivent en même temps dans des fichiers différents. Le test tourne une fois sur le code d'avant, le correctif vient ensuite. Un seul build à la fois par worktree.
- La documentation se prépare pendant le code et se corrige sur le diff final. Build, tests verts, relecture du diff, puis commit restent dans cet ordre.
- `docs/decisions/README.md`, `docs/documentation-coverage.md` et ce `tasks.md` : un seul worker les écrit à la fois, juste avant son commit.
- Les tests graphiques passent en série sur la machine. La suite complète tourne une seule fois, dans la tâche d'intégration, jamais dans deux worktrees à la fois.

Dans chaque tâche :

| Tâche | En même temps | Pas en même temps |
|---|---|---|
| 1.1 | Une fois les signatures internes fixées : parcours (`Entity.cs`, `SceneComponent.cs`, deux composants) ; renderer statique et `ShadowPass.cs` ; renderer skinné ; tests | Build et tests, après réunion des parties |
| 1.2 | Tests CPU ; test graphique ; texte de l'ADR ; doc | `World.cs` et la recherche de lumière de `ShadowPass.cs` : un seul worker. Exécution des tests graphiques, en série |
| 1.3 | Scène de la démo ; doc | Les mesures avant et après, seules sur la machine |
| 2.1 | Tests ; extraction puis correction ; doc | Extraire avant de corriger |
| 2.2 | Rien d'utile : deux lignes et une capture | - |
| 2.3 | Tests des boutons ; tests de la commande ; doc | `ParticleAssetInspectorPanel.cs` : un seul worker |
| 3.1 | Tests ; code ; doc | La vérification dans RPGDemo, à la fin |
| 4.1 | Relecture du code et des documents | Builds, puis suite complète, seuls sur la machine |

Lots possibles dans des worktrees distincts, sans fichier de code ni de test en commun (indication) :

| Lot | Tâches, dans l'ordre | Fichiers de code |
|---|---|---|
| A | 1.1, 1.2, 1.3 | Ceux du rendu, `World.cs`, `Entity.cs`, `SceneComponent.cs`, `StaticShadowValidationDemo.cs` |
| B | 2.1, 2.2, 2.3 | `GameEditor.cs`, `ParticleEmitterPresets.cs`, `ParticleSystemDemo.cs`, `ParticleAssetInspectorPanel.cs` |
| C | 3.1 | `TileMapComponent.cs` |

- 2.1 et 2.3 corrigent les mêmes pages sur les particules : même lot.
- 1.3 et 2.2 peuvent toucher la page des démos (`docs/engine/demos-and-samples.md`) : un seul worker l'écrit à la fois.
- Seul le lot A a des tests graphiques.
- 4.1 attend la réunion des lots.

## Points ouverts

P1 et P2 ont été tranchées par l'auteur le 2026-12-23 (`design.md`, décision 5).

- P3 (non bloquant, à l'auteur) : les quatre préréglages de l'éditeur, Spark Burst compris, n'ont pas de texture ; le moteur dessine alors la texture de repli magenta et blanche (`ParticleRendererComponent.ResolveTexture`, ADR-0380). Ils sont visibles mais laids, et la couleur du dégradé s'y lit mal. Faut-il un autre chantier pour leur donner une texture ou un billboard blanc ?
- P4 (non bloquant, à l'auteur) : la fumée de la démo, en `BlendMode.Alpha`, se dessine comme un nuage blanc alors que son dégradé va du gris foncé au gris clair ; c'était déjà le cas avant ce lot. Hypothèse non vérifiée : couleur non prémultipliée sous `BlendState.AlphaBlend`. Hors de ce changement.

## Workflow follow-up

- Recette de l'auteur sur 1.3, 2.1, 2.2, 2.3 et 3.1.
- Passage de l'ADR de `Proposed` à `Accepted`.
- `openspec archive fix-shadow-casters-and-content` après la fusion.
