# Plan agent IA — Aperçu d'un glTF par le chemin du runtime

Plan d'exécution du chantier « l'aperçu en lecture seule d'un `.glb` ou d'un `.gltf` dans l'éditeur rend le modèle comme le runtime le charge ». ADR : [ADR-0290](../decisions/0290-the-gltf-preview-draws-the-model-the-runtime-loads.md) (`Accepted` le 2026-12-05).

Les décisions D1 → D4 ci-dessous ont été arbitrées avec l'auteur le 2026-12-05 (« Prendre les recommandations », réponse aux questions Q1 → Q5) : **ce plan les applique, il ne les rediscute pas**. Plan approuvé le 2026-12-05 ; l'exécution attend que l'auteur dise de la lancer.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Un fichier glTF ouvert dans l'aperçu en lecture seule de l'éditeur (ADR-0120) est lu par le même lecteur que le runtime (`ModelLoader` → `GltfRiggedModelReader`) et dessiné par le même composant (`SkinnedMeshComponent`). Un modèle avec couleurs de sommet (`COLOR_0`), image intégrée et squelette s'y affiche avec les mêmes couleurs qu'au runtime, sous le même éclairage. Un test automatisé le prouve.

Le chantier ne change ni le lecteur statique, ni l'import en `.staticModel`, ni aucun format d'asset (« Hors périmètre »).

## État vérifié du dépôt (2026-12-05, `main` = `bc32e684`)

- **Runtime.** `ModelLoader` est le seul chargeur d'asset pour `.gltf` et `.glb` : il appelle toujours `GltfRiggedModelReader` (`CasaEngine/Framework/Assets/Loaders/ModelLoader.cs:9-22`). Un `.glb` est utilisé au jeu à travers un `.model` (`SkinnedMesh`), dont `geometry_asset_id` nomme le `.glb` (`CasaEngine/Framework/Rendering/Models/SkinnedMesh.cs:33-36`, `:64-71`), dessiné par `SkinnedMeshComponent`. Un modèle sans squelette passe par le même chemin.
- **Ce que lit `GltfRiggedModelReader`** (`CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs:307-399`) : `POSITION`, `NORMAL` (normales lisses générées si absentes), `TEXCOORD_0`, `TANGENT` (lues, pas générées, pas normalisées), `COLOR_0` (encodé en couleur d'affichage, ADR-0157), `JOINTS_0`/`WEIGHTS_0`, le squelette et les animations. Ses matériaux (`GltfRiggedMaterialReader.cs`) lisent les images par `image.Content`, intégrées ou externes, PNG ou JPEG seulement (`:270-305`), avec le sampler ; une extension requise non prise en charge fait échouer la lecture (`:29-49`). Il lui faut un `GraphicsDevice` pour créer la texture de couleur de base (`:328-333`, `content?.GraphicsDevice`).
- **Ce que lit `GltfStaticModelReader`** (`CasaEngine/Framework/Assets/Loaders/GltfStaticModelReader.cs`) : positions, normales (générées si absentes), `TEXCOORD_0`, `TANGENT` (normalisées, `:388-410`), la hiérarchie de nœuds et les canaux PBR du matériau (ADR-0112). Il **ignore** `COLOR_0` (sommets `VertexPositionNormalTexture` ou `VertexPositionNormalTextureTangent`, `:313-373`), **saute les images intégrées** (ne garde que le chemin d'une image externe, `:278-307`), ne lit ni squelette ni animation (en-tête `:15-21`).
- **Usages de `GltfStaticModelReader`** (`rg -n "GltfStaticModelReader" -g "*.cs"`) :
  - `CasaEngine.Editor/Controls/AssetPreviewPanel.cs:612` : l'aperçu en lecture seule d'un `.gltf`/`.glb`, montré par `ModelPreviewViewport`, qui pose un `LitDiffuseMaterial` gris (205, 205, 212) sur chaque maillage sans matériau (`ModelPreviewViewport.cs:261-286`). **C'est l'écart à corriger.**
  - `CasaEngine.EditorServices/EditorAssetImportService.cs:59` et `:437` : l'import d'un fichier modèle en `.staticModel` (et la conversion Assimp → `.glb` avant lecture, ADR-0019). Les textures externes deviennent des assets `.texture`, les matériaux des assets `material` (ADR-0112, ADR-0123).
  - Tests : `CasaEngine.Tests/Graphics/GltfStaticModelReaderTests.cs`, `CasaEngine.Tests/EditorServices/AssimpToGltfConverterTests.cs:50`.
- **Usages de `GltfRiggedModelReader`** : `ModelLoader.cs:21` (runtime), `EditorAssetImportService.cs:378` (import d'un modèle animé en `.model`, squelette et clips séparés), tests (`GltfRiggedModelReaderTests.cs`, `SoldierGlbRegressionTests.cs:21`, `RigidCharacterDemoDataTests.cs:157`, `EditorAssetImportServiceTests.cs:727`).
- **`ModelPreviewViewport`** sert à deux endroits : l'aperçu en lecture seule (`AssetPreviewPanel.cs:628`) et le document `.staticModel` (`StaticModelAssetDocumentPanel.cs:137`). Il ne sait montrer qu'un `StaticModel` (`ShowModel(StaticModel)`, `:177-204`).
- **Un aperçu par le chemin du runtime existe déjà** : `AnimationClipPreviewPanel` montre un `SkinnedMesh` par un `SkinnedMeshComponent` dans un monde d'aperçu (`CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs:103`, `:596-631`), avec la même classe d'hôte de vue que `ModelPreviewViewport` (`MguiPreviewViewHost`, copiée dans les deux fichiers).
- `SkinnedMesh.SetRiggedModel` (`SkinnedMesh.cs:84-87`) pose un `RiggedModel` sans prendre de handle : `SkinnedMesh.Dispose` ne le libère pas (`:48-61`). L'aperçu qui le charge doit le libérer lui-même.
- `SkinnedMeshComponent.GetBoundingBox` existe (`SkinnedMeshComponent.cs:297-315`) : le cadrage de la caméra d'aperçu peut s'en servir.
- **ADR-0120** a décidé : « A raw glTF shows in neutral gray: its images are not engine materials. » Ce chantier remplace cette conséquence (ADR-0290 l'amende).
- `CasaEngine.Tests` référence `CasaEngine.Editor` (`CasaEngine.Tests.csproj:58`) et a des tests GPU `[GpuFact]` (par exemple `CasaEngine.Tests/Video/VideoViewBackgroundGpuTests.cs`). Aucun test ne couvre aujourd'hui `AssetPreviewPanel`, `ModelPreviewViewport` ni `AnimationClipPreviewPanel`.
- Les `.glb` suivis par git ne contiennent pas de `COLOR_0` (ADR-0157). Les tests du lecteur animé écrivent leurs `.glb` en dossier temporaire (`GltfRiggedModelReaderTests.cs:406`, `:1316-1343`).
- Arbre de travail : branche `chantier/glb-preview-runtime` créée depuis `main` `bc32e684`, dans le worktree `CasaEngineMonogame-glb-preview`. Le checkout principal du moteur a deux dossiers non suivis (`Projects/PixelUiSample/.casaeditor/`, `Projects/SpriteCutsceneSample/.casaeditor/`) qui ne concernent pas ce chantier.

## Comment d'autres moteurs évitent cet écart

Ce que disent les documentations lues, puis ce qu'on en retient.

- **Unity.** Un fichier source est transformé par **un seul importeur par extension** en assets natifs rangés dans la base d'assets ; glTFast s'inscrit comme importeur par défaut des `.gltf`/`.glb` (ScriptedImporter) et produit des prefabs natifs ([glTFast, Editor Import](https://docs.unity3d.com/Packages/com.unity.cloud.gltfast@6.2/manual/ImportEditor.html)). Deux importeurs pour la même extension entrent en conflit ; la documentation demande d'en reléguer un en « alternative » ([glTFast, Project Setup](https://docs.unity3d.com/Packages/com.unity.cloud.gltfast@6.9/manual/ProjectSetup.html)).
- **Unreal.** Interchange lit le fichier par un traducteur (nœuds intermédiaires), applique une pile de pipelines, puis des factories créent les assets (Static Mesh, Skeletal Mesh, textures, matériaux) ; le traducteur glTF couvre textures, matériaux, maillages statiques et squelettiques ([Importing assets using Interchange](https://dev.epicgames.com/documentation/en-us/unreal-engine/importing-assets-using-interchange-in-unreal-engine), [Interchange import reference](https://dev.epicgames.com/documentation/en-us/unreal-engine/interchange-import-reference-in-unreal-engine)).
- **Godot.** Le `.glb` est importé en scène Godot ; le fichier d'origine n'est jamais réécrit, Godot ne sauvegarde que son propre format de scène ([Import configuration](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/importing_3d_scenes/import_configuration.html)).
- **Ce qu'on en retient** (lecture de l'agent, pas une citation) : dans les trois moteurs, l'aperçu montre l'asset **déjà importé**, rendu par le moteur, et non une seconde lecture du fichier source par un autre lecteur. Dans CasaEngine, l'asset que le runtime tire d'un `.glb` est le `RiggedModel` de `ModelLoader` : l'aperçu doit montrer celui-là. Aucune page lue ne décrit explicitement le code de l'aperçu de ces moteurs.

## Options étudiées

| Option | Ce qui change | Modèles statiques du décor (`.staticModel`, textures externes, tangentes) | Tests | Samples |
|---|---|---|---|---|
| **A — l'aperçu passe par le chemin du runtime** (recommandée) | `AssetPreviewPanel` charge le fichier par `ModelLoader` avec le gestionnaire d'assets de l'éditeur, enveloppe le `RiggedModel` dans un `SkinnedMesh` et le montre par un `SkinnedMeshComponent`. | Inchangés : l'import en `.staticModel` et son document gardent le lecteur statique et `ModelPreviewViewport`. Dans l'aperçu d'un `.glb`, les textures externes apparaissent (le lecteur animé les lit par `image.Content`) ; les tangentes absentes ne sont pas générées, comme au runtime. | Nouveaux tests : choix du lecteur, données du modèle montré, test GPU aperçu = runtime. Tests existants inchangés. | Aucun sample à changer ; recette dans l'éditeur sur un `.glb` avec couleurs de sommet. |
| B — un seul lecteur glTF, le statique en sous-ensemble | Une lecture commune des primitives (positions, normales, UV, tangentes, `COLOR_0`, images) partagée par les deux lecteurs. | `StaticModelMesh` gagne une couleur de sommet : nouveau format de sommet, `LitPbr.fx` ne lit pas de couleur de sommet aujourd'hui (ADR-0157, « Not covered »), sérialisation du `.staticModel` changée (§9.7 : note de migration obligatoire). Les images intégrées devraient devenir des assets `.texture` à l'import. | Beaucoup de tests du lecteur statique et de l'import à revoir ; tests de shader. | Samples à vérifier tous. |
| C — A puis B | A d'abord, B en chantier séparé. | Comme A, puis comme B. | Comme A, puis B. | Comme A, puis B. |

B règle un autre problème (un `.staticModel` importé perd aussi ses couleurs de sommet et ses images intégrées) mais ne règle pas seul l'écart : l'aperçu resterait un `StaticModel` rendu par un autre composant et un autre shader que le runtime. A règle l'écart à la racine avec le moins de changements. C laisse B à une décision séparée de l'auteur.

## Décisions verrouillées

Arbitrées le 2026-12-05 : l'auteur a pris les recommandations de l'agent pour Q1 → Q5.

| Réf | Décision |
|---|---|
| D1 | Option A : l'aperçu en lecture seule d'un `.gltf`/`.glb` charge le modèle par `ModelLoader` (le chargeur du runtime) avec le gestionnaire d'assets de l'éditeur et le dessine par un `SkinnedMeshComponent`, sans matériau posé par l'aperçu. (Q1) |
| D2 | Le modèle est montré dans sa pose de liaison, sans animation jouée. (Q2) |
| D3 | L'éclairage reste l'environnement neutre de l'aperçu (`PreviewEnvironmentFactory.CreateNeutralPreview`) : « mêmes couleurs qu'au runtime » se mesure à éclairage égal. (Q3) |
| D4 | Si le lecteur du runtime refuse le fichier, l'aperçu affiche le message d'erreur et ne dessine rien, comme le runtime ; pas de repli sur le lecteur statique gris. (Q4) |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/glb-preview-runtime`**, créée depuis `main` (`bc32e684`). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.Editor.MonoGame.sln`) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé.
- Si le code est écrit mais qu'une vérification visuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Le changement est côté éditeur (`CasaEngine.Editor`) : aucun fichier de `CasaEngine/` (runtime) n'est modifié, sauf si une tâche le justifie et le note.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.Editor.MonoGame.sln` et `dotnet build CasaEngine.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous verts, nouveaux tests compris.
- `python -I Tools/check_docs.py --strict` : sans erreur.
- Smoke manuel : dans l'éditeur, ouvrir en aperçu le `.glb` de test (couleurs de sommet, image intégrée, squelette) : il s'affiche en couleurs, l'image visible, cadré ; fermer l'onglet ne laisse ni texture ni modèle (journal sans erreur).

---

## Phase 0 — Décision

### ✅ T0.1 — Plan et proposition d'ADR

- Objectif : ce plan et ADR-0290 `Proposed`, indexés.
- Fichiers : `docs/tasks/gltf-preview-runtime-path-tasks.md`, `docs/tasks/README.md`, `docs/decisions/0290-the-gltf-preview-draws-the-model-the-runtime-loads.md`, `docs/decisions/README.md`.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(tasks): plan the glTF preview through the runtime loader`
- Note : `bash Tools/check-docs.sh --strict` : 0 violation (2026-12-05).

## Phase 1 — Aperçu par le chemin du runtime

### ✅ T1.1 — Fixture et tests du modèle montré

- Objectif : un `.glb` de test écrit en dossier temporaire par SharpGLTF, avec un nœud de squelette et un `skin`, un maillage avec `COLOR_0` non blanc, une image PNG intégrée sur la couleur de base ; et des tests qui échouent tant que l'aperçu passe par le lecteur statique.
- Fichiers : `CasaEngine.Tests/Editor/GltfPreviewModelTests.cs` (nom à confirmer contre l'organisation des tests existants), éventuellement une aide de fixture partagée si `GltfRiggedModelReaderTests` en a déjà une réutilisable.
- Étapes :
  1. Reprendre la façon dont `GltfRiggedModelReaderTests` écrit ses `.glb` (`:406`, `:1316-1343`).
  2. Tester la fonction de chargement de l'aperçu (introduite en T1.2) : le modèle rendu est un `RiggedModel`, ses maillages ont `HasVertexColors`, une texture de couleur de base, un squelette ; ses sommets égalent ceux que rend `ModelLoader.LoadAsset` sur le même fichier.
- Validation : les tests compilent et échouent pour la bonne raison avant T1.2 (noté), passent après.
- Commit : regroupé avec T1.2 si les tests ne compilent pas sans l'API qu'elle introduit (noté dans la tâche).
- Note (2026-12-05) : regroupé avec T1.2, les tests appellent `GltfModelPreview`, qu'elle introduit ; ils n'ont donc pas pu échouer avant elle. Fixture : `CasaEngine.Tests/Editor/GltfPreviewFixture.cs` (SharpGLTF Toolkit) ; le côté jeu (dossier de projet, `.glb` et `.model` au catalogue, chargeurs du moteur, monde) : `GltfPreviewRuntimeScope.cs` ; tests : `GltfModelPreviewTests.cs`. Fait appris : le lecteur animé refuse un nœud sans nom (`SkeletonDefinition`, « Joint at index N has no name ») ; `SceneBuilder` laisse des nœuds sans nom, la fixture les nomme.

### ✅ T1.2 — L'aperçu charge par `ModelLoader` et dessine par `SkinnedMeshComponent`

- Objectif : D1, D2, D4.
- Fichiers : `CasaEngine.Editor/Controls/AssetPreviewPanel.cs`, `CasaEngine.Editor/Controls/ModelPreviewViewport.cs`.
- Étapes :
  1. Dans `AssetPreviewPanel.BuildModelPreview`, remplacer `new GltfStaticModelReader().Read(...)` par `new ModelLoader().LoadAsset(path, _editorRuntime.AssetContentManager)` ; un résultat `null` ou sans maillage donne le message d'état (D4), le journal porte déjà l'erreur du lecteur.
  2. Dans `ModelPreviewViewport`, ajouter une méthode qui montre un `RiggedModel` : un `SkinnedMesh` avec `SetRiggedModel`, un `SkinnedMeshComponent` dans le monde d'aperçu, sans matériau posé (le rendu par défaut du runtime s'applique), même cadrage que `ShowModel` par la boîte englobante du composant. `ShowModel(StaticModel)` et le document `.staticModel` restent inchangés.
  3. Vérifier dans le code de `SkinnedMeshComponent` et de `RiggedModel` si une animation démarre seule ; si oui, l'arrêter en pose de liaison (D2) et le noter.
  4. `ReleaseModel` libère le `RiggedModel` (le `SkinnedMesh` ne le possède pas, `SkinnedMesh.cs:84-87`) à la fermeture de l'onglet, avant ou après le retrait de l'entité selon l'ordre qu'exige le code lu (noté).
- Validation : build des deux solutions ; tests de T1.1 verts ; `CasaEngine.Tests` entier vert.
- Commit : `feat(editor): preview glTF files through the runtime model loader`
- Note (2026-12-05) : nouvel utilitaire `CasaEngine.Editor/Controls/GltfModelPreview.cs` (`Load`, `CreateComponent`) ; `ModelPreviewViewport.ShowSkinnedModel` ; le champ du composant cadré devient un `PrimitiveComponent`. Étape 3 : aucune animation ne démarre seule (`SkinnedMeshAnimationRuntime` calcule la pose de liaison à sa construction et ne joue rien). Étape 4 : `Dispose` du panneau libère la vue (le monde d'aperçu détache l'entité) puis le `RiggedModel`. Aucun fichier de `CasaEngine/` touché. Validation : `dotnet build CasaEngine.Editor.MonoGame.sln` et `CasaEngine.MonoGame.sln` 0 erreur ; `CasaEngine.Tests` 10 913 / 10 915, les 2 échecs (`CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, `VideoSpriteComponentGpuTests.InitializeWithWorld_WhenTheFirstPictureCannotBeDecoded_…`) passent seuls deux fois de suite, hors du périmètre.

### ✅ T1.3 — Test GPU : l'aperçu égale le runtime

- Objectif : la preuve du critère de fin.
- Fichiers : `CasaEngine.Tests/Editor/GltfPreviewRuntimeParityGpuTests.cs` (nom à confirmer).
- Étapes :
  1. `[GpuFact]` : rendre la fixture de T1.1 par le chemin de l'aperçu (T1.2) et par un monde de runtime où une entité porte un `SkinnedMeshComponent` sur un `.model` qui nomme le même `.glb` (chargement par le gestionnaire d'assets), à environnement, caméra et taille égaux.
  2. Comparer les pixels : égalité exacte attendue, ou écart maximal à justifier dans la note de la tâche ; contre-essai : le rendu de l'ancien chemin (lecteur statique + gris) diffère sur la zone colorée.
- Validation : test vert sur la machine de l'auteur (GPU) ; contre-essai noté.
- Commit : `test(editor): prove the glTF preview matches the runtime render`
- Note (2026-12-05) : `CasaEngine.Tests/Editor/GltfModelPreviewRuntimeParityGpuTests.cs`. Côté jeu : une entité dont le `SkinnedMeshComponent` nomme le `.model` (catalogue → `SkinnedMesh.Initialize` → `Acquire<RiggedModel>` → `ModelLoader`) ; côté aperçu : `GltfModelPreview.Load` et `CreateComponent`. Les deux passent par `SkinnedMeshComponent.Draw` et le vrai `Flush` du `SkinnedMeshRendererComponent`, même caméra, même cible 64 × 64, ambiante (1, 1, 1). Égalité exacte des pixels ; le pixel de gauche porte la couleur de sommet (R ≫ G, B), celui de droite le texel bleu de l'image intégrée. Contre-essai : avec un `LitDiffuseMaterial` gris (205, 205, 212) posé par l'aperçu, le test échoue (« Collections differ ») ; code restauré ensuite. Vert sur la machine de l'auteur (GPU présent, test non ignoré).

### ✅ T1.4 — Documentation

- Objectif : la doc décrit le nouveau comportement.
- Fichiers : `docs/editor/asset-documents.md` (section de l'aperçu), `docs/decisions/0290-…` (code et tests réels), ADR-0120 inchangée (les ADR acceptées ne se réécrivent pas ; ADR-0290 l'amende).
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(editor): describe the glTF preview through the runtime loader`
- Note (2026-12-05) : section « glTF model preview » de `docs/editor/asset-documents.md`, ligne « Model » du tableau, en-tête ; ADR-0290 : code et tests réels, statut `Proposed` jusqu'à T2.1. `bash Tools/check-docs.sh --strict` : 0 violation.

## Phase 2 — Recette

### ✅ T2.1 — Recette de l'auteur dans l'éditeur

- Objectif : smoke manuel de la « Validation globale », sur la fixture copiée dans un projet d'essai et sur un `.glb` de l'auteur.
- Validation : regard de l'auteur. La tâche reste 🧪 jusque-là ; ADR-0290 passe en `Accepted` sur sa décision.
- Commit : `docs(tasks): record the glTF preview acceptance`
- Note (2026-12-05) : vérification indépendante (rôle `verifier`) sur `4b01b534` : **CONFIRMED**, aucun constat P0 à P2. Constats P4 reportés : l'aperçu vivant dans l'éditeur n'a pas été regardé (c'est cette recette) ; le test de parité ne restaure pas les états du device partagé (aucun échec observé) ; `ModelPreviewViewport.Model` et `SkinnedModel` ne s'effacent pas l'un l'autre quand un même viewport change de type de modèle (aucun appelant ne le fait). Reste : le regard de l'auteur dans l'éditeur, puis le passage d'ADR-0290 en `Accepted`.
- Recette (2026-12-05) : captures par l'automatisation de l'éditeur (`--open-asset`, `--screenshot-out`) sur le projet de l'auteur, éditeur de `main` contre éditeur de cette branche : un personnage `.glb` (couleurs de sommet, image intégrée, squelette) passe du gris à ses couleurs ; un décor `.glb` à cinq images passe du gris à ses textures. Réponse de l'auteur : « Oui ». ADR-0290 passe en `Accepted`. Constats hors périmètre, identiques avant et après : le personnage apparaît à l'envers (l'aperçu ne tourne pas le modèle) ; le décor est sombre, son extension `KHR_materials_unlit` n'étant pas lue par le lecteur du runtime.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| Q1 | Option A (aperçu par le chemin du runtime), B (un seul lecteur, le statique en sous-ensemble) ou C (A puis B en chantier séparé) ? Recommandation : A, B consigné comme suite possible. **Réponse du 2026-12-05 : A ; B reste une suite possible, hors de ce plan (D1).** | tout le plan |
| Q2 | Animation dans l'aperçu : pose de liaison (recommandé), première image du premier clip, ou lecture d'un clip avec un choix (hors de ce plan) ? **Réponse du 2026-12-05 : pose de liaison (D2).** | T1.2 |
| Q3 | « Mêmes couleurs qu'au runtime » mesuré à éclairage égal, avec l'éclairage neutre de l'aperçu (recommandé), ou faut-il un aperçu avec les lumières d'un monde ? **Réponse du 2026-12-05 : éclairage neutre de l'aperçu, mesure à éclairage égal (D3).** | T1.3 |
| Q4 | Fichier que le lecteur du runtime refuse (extension requise non prise en charge, image ni PNG ni JPEG) : message d'erreur sans rendu, comme le runtime (recommandé), ou repli sur l'ancien rendu gris ? **Réponse du 2026-12-05 : message d'erreur sans rendu (D4).** | T1.2 |
| Q5 | ADR-0290 amende la conséquence « A raw glTF shows in neutral gray » d'ADR-0120 : d'accord ? Le numéro 0290 est le suivant de `main` au 2026-12-05 ; à revérifier avant la fusion si d'autres chantiers en ajoutent. **Réponse du 2026-12-05 : d'accord ; ADR-0290 reste `Proposed` jusqu'à la recette T2.1.** | T0.1 |

## Hors périmètre

- Le lecteur statique et l'import en `.staticModel` : un `.staticModel` importé d'un `.glb` perd toujours ses couleurs de sommet et ses images intégrées (option B, chantier séparé si l'auteur le veut).
- `LitPbr.fx` et la couleur de sommet des maillages statiques (ADR-0157, « Not covered »).
- La lecture des animations dans l'aperçu, le choix d'un clip, et la mise en commun des deux `MguiPreviewViewHost` copiés (`ModelPreviewViewport`, `AnimationClipPreviewPanel`).
- La génération des tangentes absentes par le lecteur animé.
