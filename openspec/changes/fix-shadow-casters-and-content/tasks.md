# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée créée depuis `main`.

Plan approuvé par l'auteur le 2026-12-23. Ordre des chantiers : après `fix-editor-data-loss`, avant `fix-child-entity-world-pose`.

Validation commune, non répétée : le build des solutions touchées (`dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`), les tests ciblés cités, les tests `[GpuFact]` en série, et `python -I Tools/check_docs.py --strict` quand un document change. Chaque test nouveau est lancé une fois **avant** le correctif, et son échec est noté sous la tâche.

Les trois groupes sont indépendants.

## 1. Ombres des objets hors champ

- [x] ✅ 1.1 Ajouter le chemin de soumission des casters seuls, sans l'appeler encore (design, décisions 2 et 3). Commit : `feat(rendering): add a caster-only submission path for the shadow map`.
  - Fichiers : `Entity.cs`, `SceneComponent.cs`, `StaticModelSubMeshComponent.cs`, `SkinnedMeshComponent.cs`, `StaticMeshRendererComponent.cs`, `SkinnedMeshRendererComponent.cs`, `RenderContext`, `ShadowPass.cs`.
  - Tests, nouveau `CasaEngine.Tests/Rendering/ShadowCasterSubmissionTests.cs` : une entité avec maillage, sprite et particules ne soumet que le maillage, dans la liste des casters ; `CastShadows` faux, entité inactive ou cachée, couche d'arrière-plan : rien ; la liste est vide après la vue et après une exception ; le numéro de soumission des objets visibles ne change pas.
  - Builds : les deux solutions.
  - Documentation impact: None, le chemin n'est pas encore appelé.
  - Fait le 2026-12-23. Aucun test rouge possible : le chemin est nouveau, les tests ne compilaient pas avant. Les deux solutions buildent (0 erreur) ; 69 tests ciblés verts (nouveaux, `RenderInterpolationDrawPath`, `DrawHiddenEntities`, `DepthWarpCulling`, `SkinnedMaterialRenderClock`, `AllocationWindowGuard`).
  - Écart noté dans `design.md` (décision 2) : les composants dont `Draw` ne dessine pas les enfants redéfinissent aussi `SubmitShadowCasters`.
- [x] ✅ 1.2 S10-D15 : interroger l'index avec le volume de la lumière (décisions 1 et 2), avec l'ADR (`Proposed`) et son index. Commit : `fix(rendering): cast shadows from objects outside the camera frustum`.
  - Fichiers : `World.cs`, `ShadowPass.cs` (recherche de la lumière partagée).
  - Tests : dans la même classe, un caster derrière la caméra est dans la liste des casters et pas dans celle de la couleur ; un objet visible n'y est pas en double ; ombres inactives ou aucune lumière à ombres : aucune deuxième requête ; projection perspective ; depth warp actif ; zéro allocation par image après la première, avec `AllocationWindow`. `[GpuFact]` : la carte d'ombre contient le caster statique, puis le skinné, hors champ, avec le skinné vidé avant puis après le statique ; l'image couleur ne montre pas l'objet, mais son ombre. Verts sans changement : `DepthWarpCullingTests`, `DrawHiddenEntitiesTests`.
  - Docs : `docs/engine/render-pipeline.md:206`, `docs/engine/shadow-settings.md`, `docs/architecture/render-pipeline.md:158, 225, 280`, `docs/architecture/models.md:82-83`, `docs/documentation-coverage.md`.
  - Fait le 2026-12-23. Rouge avant le correctif : 5 échecs sur 18 (maillage derrière la caméra en orthographique et en perspective, maillage caché derrière la caméra, depth warp, comptage des casters dans le test sans allocation : 16 attendus, 0 obtenu). Vert après : dossiers `Rendering` et `Scene` plus `AllocationWindowGuard`, 3032/3032 ; `ShadowCasterGpuTests` 2/2 (tests écrits sur le chemin de 1.1, non vus rouges).
  - `ShadowPipelineCoverageTests` : l'assertion sur le texte de `ShadowPass.cs` suit le test `Enabled`, déplacé dans `TryCreateShadowLight`.
  - Décision : ADR-0429 (`Proposed`).
  - Après relecture (2026-12-24) : tests ajoutés (placement et pose du caster skinné avec et sans interpolation ; `World.Draw` jusqu'aux listes de casters, statique et skinné, rouge avec l'appel de `World.cs` neutralisé, 7 échecs sur 22 ; zéro allocation avec le skinné, son vidage et le depth warp ; `[GpuFact]` sans allocation au vidage de la vue). Verts : 85/85 ciblés, 10/10 GPU. La limite de la méthode `internal` est écrite dans l'ADR (voir « Points ouverts »).
- [ ] 🧪 1.3 Montrer et mesurer. Ajouter un caster hors champ à `StaticShadowValidationDemo`, lancer les démos qui activent les ombres (dont `EnvironmentShowcaseDemo` et une démo à maillage skinné), et noter sous la tâche les draw calls et le temps CPU avant et après. Vérifier aussi la vue de l'éditeur, avec des entités cachées. Commit : `feat(demos): show the shadow of an off-screen caster`. Docs : la page des démos si la description change. La tâche reste 🧪 tant que l'auteur n'a pas vu la démo.
  - Fait le 2026-12-23 : la démo ajoute, hors de sa configuration de mesure, un sol devant la caméra et une boîte au-dessus du champ ; la capture montre son ombre sur ce sol après le correctif, rien avant.
  - Mesures « avant → après » (appel de `SubmitOffScreenShadowCasters` désactivé pour « avant », même scène ; images 101 à 700). Machine non calme (autres workers) : **les temps CPU ne sont pas fiables**, ils varient dans les deux sens sur les démos dont le travail n'a pas changé.

    | Démo | Draw calls | `drawCpuMs` |
    | --- | --- | --- |
    | Static shadow validation | 12 → 13 | 0,194 → 0,211 |
    | Environment showcase | 4 → 4 | 0,226 → 0,269 |
    | Skinned mesh | 49 → 49 | 0,585 → 0,557 |
    | Skeletal animation blending | 7 → 7 | 0,574 → 0,514 |
    | Depth warp | 195 → 195 | 0,835 → 0,915 |
    | Depth offset | 5 → 5 | 0,369 → 0,243 |
    | PBR material | 56 → 56 | 0,633 → 0,813 |
    | UV scroll | 12 → 12 | 0,319 → 0,299 |

  - Captures : identiques au pixel près pour Environment showcase et Depth offset ; les écarts des démos animées sont du même ordre qu'entre deux captures du même build, donc non comparables.
  - **Reste à faire à la main** : la vue de l'éditeur avec des entités cachées. Sur une copie de `SampleProject`, l'éditeur lancé avec `--screenshot-out` est resté figé deux fois (un thread, 0 s de CPU), sans capture. Seuls les tests unitaires couvrent les entités cachées (`ShadowCasterSubmissionTests`).

## 2. Préréglages de particules

- [ ] 🧪 2.1 S19-D17 : corriger les préréglages de l'éditeur (décision 5). Commit : `fix(editor): make the particle presets visible`.
  - Fichiers : `GameEditor.cs`, nouveau `ParticleEmitterPresets.cs` dans `CasaEngine.Editor`.
  - Tests, nouveau `CasaEngine.Tests/Particles/ParticleEmitterPresetsTests.cs` : pour chaque préréglage, simuler ; l'alpha d'une particule est supérieur à 0 au milieu de sa vie ; `StartColor` a un alpha non nul à t = 0.
  - À la main : créer chaque effet dans l'éditeur ; l'aspect est validé par l'auteur (🧪 jusque-là).
  - Docs : `docs/engine/particles.md:9, 208-209`, `docs/editor/particles-editor.md:191`, `docs/tutorials/particles.md:134-138`, avec la façon de corriger un ancien fichier ; captures si elles montrent un effet vide.
  - Fait : préréglages extraits dans `ParticleEmitterPresets` puis corrigés. Rouge avant le correctif : 6 des 8 cas de `ParticleEmitterPresetsTests` (Default, Fire Loop, Smoke Puff ; alpha à la naissance et à mi-vie), Spark Burst vert ; 77/77 verts après, avec `ParticleAssetInspectorPanelTests` et `EditorRemoteParticleCommandsTests`. Capture du tutoriel reprise.
  - Captures à plusieurs instants (`%TEMP%/shadow-bc/shots/editor-after-t-<préréglage>-<secondes>-final.png`, planche `editor-after-t-sheet.png`), prises avec un saut dans l'aperçu ajouté le temps de la capture et non committé : Fire Loop passe du jaune à l'orange, au rouge puis au brun et s'éteint ; l'émetteur par défaut passe du cyan au bleu-violet, sans extinction visible (P4) ; Smoke Puff est gris et rétrécit. Les captures `editor-after-<préréglage>-final.png` ne montrent que le pas de naissance (P5).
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

- [ ] 🧪 4.1 Valider l'ensemble : les deux builds, la suite par groupes sous le chien de garde (`bash Tools/test-resources/run-test-groups.sh`, aucun autre `testhost` en cours), les tests graphiques en série, `openspec validate --all`, `python -I Tools/check_docs.py --strict`. Faire relire le code par un agent `general-purpose` sur opus et les documents par `doc-verifier`. Noter les sorties et les verdicts sous la tâche. Commit : `docs(openspec): record the validation of the shadow and content fixes`.
  - Réunion du 2026-12-24 sur `fix/shadow-casters-and-content` : `main` (`b15bc3589`), lot A (`da16b8ca6`) puis lot B-C (`9c0903a83`). Deux conflits : `StaticMeshRendererComponent.Flush` (comptage des occulteurs de caméra de `main` et casters d'ombre du lot A, les deux gardés) et les « Points ouverts » (renumérotés P3 à P6). MGUI `3bb259bbb`. ADR-0429 absent de `main` avant la fusion, aucun numéro en double.
  - Vert : les deux solutions et `CasaEngine.Tests` buildent (0 erreur) ; tests ciblés hors Graphics (`Rendering`, `Scene`, `TileMap`, `Particles`, `Physics`, `ParticleAssetInspectorPanelTests`, `EditorRemoteParticleCommandsTests`) 4247/4247 ; `ShadowCasterGpuTests` et `ShadowFilterTapsGpuTests` 10/10 en série ; `openspec validate --all` 14/14 (avertissements de longueur seulement).
  - **`check-docs.sh --strict` : pas de verdict**, arrêté à la limite de 2 heures (machine partagée), non relancé. Contrôle partiel à la place : les 1197 liens relatifs des 19 documents modifiés par rapport à `main` pointent vers un fichier existant.
  - Reste : la suite complète (après réunion avec les correctifs de l'éditeur d'écrans), `check-docs.sh --strict`, la relecture des documents par `doc-verifier`.
  - Réunion avec les correctifs de l'éditeur d'écrans : Sur la réunion `integration/screen-editor-and-shadows` (`d80145737` : `954519ad7` et `59c852d13`, sans conflit, MGUI `3bb259bbb`, aucun numéro d'ADR en double), le 2026-12-24 : les deux solutions et `CasaEngine.Tests` buildent (0 erreur) ; suite complète par `run-test-groups.sh`, tests graphiques compris et en série, de 4 h 46 à 5 h 05 : **15 904 tests, 15 904 réussis**, 0 échec, 0 ignoré, aucun hôte arrêté (`Diagnostics` n'a pas de test, d'où le code 1 du script) ; pics de l'hôte de test 18 objets USER et 16 GDI ; `openspec validate --all` 15/15 (avertissements de longueur). Contrôle des docs `--strict` : 0 violation, par `check_docs_fast.py` (portage rapide hors dépôt, pas le script `Tools/check-docs.sh`). Reste la relecture des documents par `doc-verifier` et les essais à la main.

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

- **P3 (non bloquante, pour l'auteur)** : faut-il ouvrir `SceneComponent.SubmitShadowCasters` aux jeux (`protected internal virtual`, ajout d'API publique) ? Elle reste `internal` : un composant de jeu qui saute `base.Draw` sous condition ne montre rien à l'écran, mais ses maillages projettent encore leur ombre quand l'entité sort du champ (ADR-0429).
- **P4 (non bloquant, pour l'auteur)** : les quatre préréglages de l'éditeur, Spark Burst compris, n'ont pas de texture ; le moteur dessine alors la texture de repli magenta et blanche (`ParticleRendererComponent.ResolveTexture`, ADR-0228, E5). Ils sont visibles mais laids, et la couleur du dégradé s'y lit mal. Faut-il un autre chantier pour leur donner une texture ou un billboard blanc ?
- **P5 (pour l'auteur)** : en `BlendMode.Alpha`, la couleur d'une particule n'est jamais prémultipliée. Cause : `ParticleRenderPacketExtractor.ApplyTint` ne multiplie pas le RGB par l'alpha, ni `PS_Main` de `TexturedPrimitive.fx`, et `ParticleRendererComponent.GetBlendState` rend `BlendState.AlphaBlend`, qui attend une couleur prémultipliée (comportement de MonoGame, non vérifié dans le dépôt). Effet : l'alpha qui baisse n'éteint pas la couleur, elle s'ajoute à pleine force. Concerne la fumée de la démo (nuage blanc), Smoke Puff (masqué en fin de vie par sa taille qui va à 0) et l'émetteur par défaut de l'éditeur (mode Alpha par défaut, sans courbe de taille : en fin de vie son bleu reste à pleine force puis disparaît d'un coup). Fire Loop et les étincelles, en `Additive`, s'éteignent. Préexistant au lot ; les préréglages corrigés le rendent visible. Options : (a) prémultiplier dans l'extracteur ou le shader pour le mode `Alpha` ; (b) utiliser `BlendState.NonPremultiplied` ; (c) laisser. (a) et (b) changent le rendu de tout effet `Alpha` existant dont une particule a un alpha inférieur à 1.
- **P6 (pour l'auteur)** : en lecture par pas, une particule naît avec `StartColor` seul, donc en blanc opaque pendant un pas (1/60 s dans l'aperçu), avant de prendre son dégradé. Cause : `FixedParticleEmitterRuntimeModules.Initialize` (`ParticleRuntimeModuleInterfaces.cs`) n'évalue ni `ColorOverLifetime(0)` ni `AlphaOverLifetime(0)`, et `ParticleEmitterRuntime.Step` simule les vivantes avant d'émettre. Touche l'aperçu de l'éditeur et les effets visuels, qui lisent par pas ; pas `Update`, le chemin du jeu et de la démo, qui simule après avoir émis. Introduit par 2.1 pour les préréglages (leur `StartColor` avait un alpha nul). Options : (a) évaluer les deux dégradés à la naissance dans `Initialize` ; (b) simuler à l'âge 0 les particules nées dans `Step` ; (c) accepter. (a) et (b) changent, pour tout effet existant lu par pas, la première image d'une particule dont `ColorOverLifetime(0)` n'est pas blanc ou `AlphaOverLifetime(0)` n'est pas 1.

## Workflow follow-up

- Recette de l'auteur sur 1.3, 2.1, 2.2, 2.3 et 3.1.
- Passage de l'ADR de `Proposed` à `Accepted`.
- `openspec archive fix-shadow-casters-and-content` après la fusion.
