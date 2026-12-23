# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée créée depuis `main`.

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

- [ ] ⏳ 2.1 S19-D17 : corriger les préréglages de l'éditeur (décision 5). Commit : `fix(editor): make the particle presets visible`.
  - Fichiers : `GameEditor.cs`, nouveau `ParticleEmitterPresets.cs` dans `CasaEngine.Editor`.
  - Tests, nouveau `CasaEngine.Tests/Particles/ParticleEmitterPresetsTests.cs` : pour chaque préréglage, simuler ; l'alpha d'une particule est supérieur à 0 au milieu de sa vie ; `StartColor` a un alpha non nul à t = 0.
  - À la main : créer chaque effet dans l'éditeur ; l'aspect est validé par l'auteur (🧪 jusque-là).
  - Docs : `docs/engine/particles.md:9, 208-209`, `docs/editor/particles-editor.md:191`, `docs/tutorials/particles.md:134-138`, avec la façon de corriger un ancien fichier ; captures si elles montrent un effet vide.
- [ ] ⏳ 2.2 S19-D17 : corriger la démo (décision 5). Commit : `fix(demos): make the fire and smoke particles visible`.
  - Fichiers : `ParticleSystemDemo.cs` (289, 376).
  - Test : pas de test unitaire, la démo construit ses émetteurs dans une scène ; lancer `ParticleSystemDemo` et comparer une capture avant et après.
  - Docs : la page des démos, si elle signale le défaut.

## 3. Tuiles cassables

- [ ] ⏳ 3.1 S17-D1 : un corps par cellule cassable (décision 6). Commit : `fix(tilemap): give each breakable cell its own collision body`.
  - Fichiers : `TileMapComponent.cs` (`RebuildCollisionChunkForType`).
  - Tests, dans `TileMapBreakableTileTests` : trois cellules cassables voisines donnent trois corps, et retirer la tuile du corps du milieu ne vide que la cellule du milieu ; des cellules pleines voisines restent fusionnées, même mêlées à des cassables ; `Blocked` et `NoContactResponse`. Les tests existants qui supposent un rectangle fusionné d'herbe sont adaptés, avec la raison notée. Verts sans changement : `TileMapCollisionChunkTests`, `TileMapCollisionLifecycleTests`, `TileMapCollisionPlacementTests`.
  - À la main : RPGDemo, `map_1_1`, couper l'herbe à l'épée et à la pierre ; la touffe frappée disparaît.
  - Docs : `docs/engine/tilemaps.md:38, 210`, `docs/architecture/tilemaps.md:139-141` ; relire `docs/tutorials/tile-map.md`.

## 4. Intégration

- [ ] ⏳ 4.1 Valider l'ensemble : les deux builds, la suite par groupes sous le chien de garde (`bash Tools/test-resources/run-test-groups.sh`, aucun autre `testhost` en cours), les tests graphiques en série, `openspec validate --all`, `bash Tools/check-docs.sh --strict`. Faire relire le code par un agent `general-purpose` sur opus et les documents par `doc-verifier`. Noter les sorties et les verdicts sous la tâche. Commit : `docs(openspec): record the validation of the shadow and content fixes`.

## Points ouverts

- P1 (boutons de « Start Gradient ») ne bloque aucune tâche. Texte et proposition : `design.md`, Open Questions.

## Workflow follow-up

- Recette de l'auteur sur 1.3, 2.1, 2.2 et 3.1.
- Passage de l'ADR de `Proposed` à `Accepted`.
- `openspec archive fix-shadow-casters-and-content` après la fusion.
