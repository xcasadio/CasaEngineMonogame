# Plan agent IA — Un seul lecteur glTF pour le jeu et l'éditeur

Plan d'exécution du chantier « un lecteur glTF unique pour le jeu et l'éditeur », demandé par l'auteur le 2026-12-09.
Les décisions D1 à D10 viennent de l'auteur (2026-12-09). Aucune question ne reste ouverte. Le démarrage attend l'accord explicite de l'auteur.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

La demande part de trois faits observés dans l'éditeur sur un monde d'un projet de jeu (une caméra, quatre `SkinnedMeshComponent` sur des `.model` qui nomment des `.glb`) :

1. Avertissement « optional glTF extension 'KHR_materials_unlit' is not supported by this reader », dans l'éditeur comme dans le jeu.
2. En Play dans l'éditeur, chaque modèle lève `InvalidCastException: Unable to cast object of type 'RiggedModel' to type 'SkinnedMesh'` ; il ne reste que la caméra. Le jeu lancé hors éditeur affiche ces modèles.
3. En édition, les modèles sont dessinés presque noirs, alors qu'ils sont en couleur dans le jeu.

**L'étude du 2026-12-09 montre que ni 2 ni 3 ne viennent d'un double lecteur glTF** (preuves ci-dessous) : le monde d'édition, le Play et le jeu lisent déjà ces `.glb` par le même lecteur (`ModelLoader` → `GltfRiggedModelReader`). Le plan livre donc :

- **Phase 1** : la correction de 2 (l'éditeur écrit le mauvais identifiant d'asset pour un `SkinnedMeshComponent`) ;
- **Phase 2** : la correction de 3 (le cache de l'environnement résolu d'une vue survit à un changement de monde) ;
- **Phase 3** : le lecteur glTF unique voulu par l'auteur (D1) : l'import d'un `.gltf`/`.glb` en `.staticModel`, seul chemin qui construit encore un modèle à partir d'un glTF par un autre lecteur, passe par le lecteur du runtime, et `GltfStaticModelReader` disparaît.

- **Phase 4** : un `.staticModel` importé d'un glTF garde ses couleurs de sommet et ses images intégrées (D4), ce qui change son format et les shaders des modèles statiques (ADR-0299).

Les phases 1 et 2 sont indépendantes et petites ; la phase 3 l'est aussi des deux premières ; la phase 4 suit la phase 3.

## État vérifié du dépôt (2026-12-09)

Base : `main` = `80f5b44c`. Branche `chantier/gltf-single-reader`, worktree `D:/development/repo/CasaEngineMonogame-gltf-single-reader`. Arbre de travail propre à la création.

### Inventaire des chemins de lecture glTF/GLB

| Chemin | Qui lit | Lecteur | Produit | Cache |
|---|---|---|---|---|
| Runtime et éditeur, asset `RiggedModel` d'un `.gltf`/`.glb` (via un `.model`) | `SkinnedMesh.Initialize` → `AssetContentManager.Acquire<RiggedModel>(id du .glb)` (`CasaEngine/Framework/Rendering/Models/SkinnedMesh.cs:34-37`) | `ModelLoader` (`CasaEngine/Framework/Assets/Loaders/ModelLoader.cs:16-29`) → `GltfRiggedModelReader` | `RiggedModel` | partagé, clé = id du `.glb` (`AssetContentManager.cs:72-86`) |
| Monde : `SkinnedMeshComponent` → `.model` | `SkinnedMeshComponent.InitializeWithWorld` → `Acquire<SkinnedMesh>(SkinnedMeshAssetId)` (`SkinnedMeshComponent.cs:308-313`) | `AssetLoader<SkinnedMesh>` (JSON, `AssetLoaderRegistry.cs:43`) | `SkinnedMesh` | partagé, clé = id du `.model` |
| Aperçu en lecture seule d'un `.gltf`/`.glb` (ADR-0290) | `AssetPreviewPanel.cs:613` → `GltfModelPreview.Load` (`CasaEngine.Editor/Controls/GltfModelPreview.cs:25`) | `new ModelLoader().LoadAsset` → `GltfRiggedModelReader` | `RiggedModel` | aucun : l'aperçu possède le modèle |
| Fiche d'information d'un `.gltf`/`.glb` | `AssetPreviewReader` (`CasaEngine.EditorServices/AssetPreview/AssetPreviewReader.cs:674-720`) | lecture de l'en-tête GLB et du JSON (`System.Text.Json`), pas de géométrie | lignes de texte (version, longueur, compteurs) | aucun |
| Import éditeur, découpe squelette + animations | `EditorAssetImportService.TryImportSeparatedAnimationAssets` (`EditorAssetImportService.cs:376-432`) | `new GltfRiggedModelReader(null, null)` | `RiggedModel`, puis assets d'animation | aucun |
| Import éditeur en `.staticModel` | `EditorAssetImportService.cs:59-65`, `ReadStaticModelWithConversion` (`:437-456`) | **`GltfStaticModelReader`** (`CasaEngine/Framework/Assets/Loaders/GltfStaticModelReader.cs`) | `StaticModelImportResult` → fichier `.staticModel` (géométrie en JSON) | aucun |
| Import d'un format non glTF | `AssimpToGltfConverter` (`CasaEngine.EditorServices/Import/AssimpToGltfConverter.cs`) | Assimp écrit un GLB intermédiaire, que le convertisseur **relit lui-même avec SharpGLTF** (`ReadContext.ReadBinarySchema2`, `:112-115`), corrige (`RestoreMaterialProperties`) et réécrit (`SaveGLB`) ; ne construit aucun modèle | `.glb` temporaire, relu ensuite par l'un des deux lecteurs ci-dessus | aucun |
| Démos | `LoadFromFile<RiggedModel>` (`CasaEngine.Demos/Demos/AnimationBlendDemo.cs:236-238`, `SoldierLocomotionModelFactory.cs:33`) | `ModelLoader` → `GltfRiggedModelReader` | `RiggedModel` | aucun |

- Aucune miniature de modèle : `ThumbnailCache` et ses rendus ne traitent que les sprites et les particules (`CasaEngine.Editor/ContentBrowser/Services/`).
- Au runtime, un `.staticModel` est lu par `AssetLoader<StaticModel>` (JSON) ; aucun glTF n'y est relu.
- Conclusion : **seul l'import en `.staticModel` construit un modèle à partir d'un glTF par un second lecteur.** Deux autres codes ouvrent un glTF sans construire de modèle : `AssetPreviewReader` (compteurs) et `AssimpToGltfConverter` (glTF vers glTF) ; voir Q4. `GltfStaticModelReader` ignore `COLOR_0`, ne lit pas les images intégrées et ne lit pas de squelette (ADR-0290, Consequences). `StaticModelMesh` stocke des `VertexPositionNormalTexture`/`VertexPositionNormalTextureTangent` sans couleur (`StaticModelMesh.cs:16-17`).
- **Repli actuel de l'import** : quand `GltfRiggedModelReader` refuse un fichier, l'import le relit avec `GltfStaticModelReader` (`EditorAssetImportService.cs:402-412`). Le lecteur du runtime renvoie `null` (`GltfRiggedModelReader.cs:86-104`) quand : `extensionsRequired` contient une extension autre que `KHR_materials_specular`, `KHR_materials_clearcoat` ou `KHR_mesh_quantization` (`GltfRiggedMaterialReader.cs:32-41`, `:231-233`) ; un matériau échoue à la validation de `GltfRiggedMaterialReader.TryRead` : image ni PNG ni JPEG (par exemple DDS ou TGA, que `AssimpToGltfConverter.ResolveAsset` intègre tels quels depuis un FBX, `AssimpToGltfConverter.cs:381-397`), référence d'image ou d'échantillonneur invalide, index `TEXCOORD` invalide, image illisible, mode de mélange `extras` invalide ou sans `alphaMode` BLEND, facteur non fini, textures clear-coat avec `KHR_materials_clearcoat` requis (`GltfRiggedMaterialReader.cs:85-91`, `:170-183`, `:218-225`, `:238-240`, `:269-273`, `:306-321`, `:325-328`, `:340-343`, `:365-368`). Le lecteur statique accepte tous ces fichiers : il ne contrôle pas les extensions, borne les facteurs, ignore les `extras` de mélange et garde les chemins de textures externes de tout format (`GltfStaticModelReader.cs:42-95`, `:174-219`, `:269-294`). **Tous ces fichiers s'importent donc aujourd'hui en `.staticModel`** ; après la phase 3, ils suivront la réponse à Q6.
- L'avertissement du point 1 vient de `GltfRiggedMaterialReader.cs:43-47`, dans le seul lecteur du runtime : il est le même dans l'éditeur et le jeu, et ne change pas le rendu (le lecteur ignore l'extension, le matériau est rendu avec l'éclairage).

### Cause du point 2 (Play : `RiggedModel` au lieu de `SkinnedMesh`)

- Le Play de l'éditeur copie le monde d'édition en le sérialisant en JSON puis en le relisant (`EditorWorldPlaySnapshot.Capture`, `CasaEngine.EditorServices/PlayMode/EditorWorldPlaySnapshot.cs:14-21`, via `EditorEntityJsonSerializer.SaveWorld`).
- Ce sérialiseur écrit pour un `SkinnedMeshComponent` : `node.Add("skinned_mesh_id", component.SkinnedMesh?.RiggedModelAssetId ?? Guid.Empty)` (`CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:844`), c'est-à-dire **l'id du `.glb`**, pas `component.SkinnedMeshAssetId` (l'id du `.model`). Le runtime lit ce champ comme l'id d'un `SkinnedMesh` (`SkinnedMeshComponent.cs:420-423`).
- À l'entrée en Play, `Acquire<SkinnedMesh>(id du .glb)` trouve dans le cache partagé l'objet que le monde d'édition y a mis sous cet id : le `RiggedModel` chargé par `SkinnedMesh.Initialize` → `Acquire<RiggedModel>(id du .glb)`. Le cast `(T)cached` (`AssetContentManager.cs:78`) lève l'`InvalidCastException`.
- Hors éditeur, le monde est lu du fichier `.world`, dont `skinned_mesh_id` vaut l'id du `.model` : pas d'erreur.
- Même sérialiseur pour l'enregistrement d'un monde (`EditorWorldWriter.SaveWorld`, `EditorWorldWriter.cs:9-12`) : **enregistrer depuis l'éditeur un monde qui contient un `SkinnedMeshComponent` y écrit l'id du `.glb`** ; le jeu ne pourrait plus charger ce modèle (`AssetLoader<SkinnedMesh>` lirait un `.glb` comme du JSON). Déduit du code, non mesuré (aucun enregistrement n'a été fait pendant l'étude).
- Aucun test ne couvre `skinned_mesh_id` (`rg skinned_mesh_id CasaEngine.Tests` : vide). Aucun `.world` ni `.entity` du dépôt ne contient `skinned_mesh_id`.
- **Mesure** (2026-12-09, éditeur de `80f5b44c` piloté par `casa-editor`, sur une copie du projet) : `play.start` → `world.entities` ne liste que `camera` ; le journal contient quatre `InvalidCastException ... SkinnedMeshComponent.cs:line 310`.

### Cause du point 3 (rendu d'édition sombre)

- `RenderPipeline` résout l'environnement d'une vue par `EnvironmentResolver.Resolve(view)` (`RenderPipeline.cs:495`), qui renvoie d'abord la valeur en cache de la vue (`EnvironmentResolver.cs:18-26`).
- Le cache (`ResolvedEnvironmentCache.TryGet`, `CasaEngine/Framework/Rendering/Environment/ResolvedEnvironmentCache.cs:13-34`) compare `source.IsDirty`, la présence d'un override, `World.EnvironmentSettings.Version`, la version de l'override et la couleur de fond. **Il ne compare ni l'instance du monde, ni celle de ses réglages d'environnement, ni celle de l'override.**
- Un monde qui vient d'être lu a `Version == 0` et `IsDirty == false` : `WorldEnvironmentSettings.Load` appelle `ResetToDefaults` qui remet `IsDirty` à `false` sans toucher `_version` (`WorldEnvironmentSettings.cs:79-101`, `:103-…`) ; seul `MarkDirty` incrémente la version (`:233-237`).
- L'éditeur garde la même `RenderView` et change son monde (`_renderView.World = desiredWorld`, `CasaEngine.Editor/Controls/WorldViewportPanel.cs:2305`). Après l'ouverture d'un second monde, la vue garde donc l'environnement résolu du premier. Ici, le premier monde ouvert par l'éditeur est le monde de départ du projet, sans `ambient_color` : ambiance par défaut 0,05 (`WorldEnvironmentSettings.cs:94`, `EnvironmentResolver.LegacyAmbientColor`). Le monde ouvert ensuite demande une ambiance de 1 ; il est dessiné avec 0,05.
- **Mesures** (même éditeur, même copie, mêmes échelles 1/250) : (a) monde de départ puis `world.open` du monde : modèles presque noirs ; l'image multipliée par 12 montre les textures et couleurs attendues, donc un facteur d'environ 1/12 à 1/20 ; (b) même monde déclaré monde de départ du projet (seul changement, dans la copie) : modèles en couleur. Désactiver la réception des ombres ne change aucun pixel.
- Le défaut est dans le runtime (`CasaEngine`) : un jeu qui garde une vue et change de monde peut aussi le rencontrer. Non mesuré dans le jeu.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Un seul lecteur glTF pour le jeu et l'éditeur (auteur, 2026-12-09). |
| D2 | La phase 3 reste dans ce chantier ; les phases 1 et 2 sont exécutées et recettées d'abord (réponse à Q1, 2026-12-09). |
| D3 | `GltfStaticModelReader` est supprimé, pas marqué `[Obsolete]` ; rupture d'API publique signalée dans le rapport (Q2). |
| D4 | Un `.staticModel` importé d'un glTF gagne les couleurs de sommet et les images intégrées (Q3) : phase 4. |
| D5 | `KHR_materials_unlit` n'est pas pris en charge dans ce chantier ; c'est une suite notée (Q5, « plus tard »). |
| D6 | Un glTF que le lecteur du runtime refuse est refusé par l'import, qui affiche l'erreur du lecteur (Q6, réponse (a)). |
| D7 | `AssetPreviewReader` et `AssimpToGltfConverter` restent tels quels : « lecteur unique » désigne le code qui construit un modèle à partir d'un glTF (Q4). |
| D8 | Couleurs de sommet du `.staticModel` : tableau facultatif `colors` par mesh, couleur d'affichage RGBA ; absent, le mesh se dessine comme avant (blanc) ; les `.staticModel` existants se lisent sans migration (Q7). |
| D9 | `LitForward.fx` et `LitPbr.fx` multiplient la couleur de base par la couleur de sommet, comme les modèles à squelette (ADR-0157) ; les passes d'ombre et de profondeur l'ignorent (Q8). |
| D10 | Les images intégrées d'un glTF sont écrites à l'import en fichiers PNG ou JPEG à côté du modèle et déclarées comme des `.texture`, comme les images externes (Q9). |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/gltf-single-reader`**, créée depuis `main` (`80f5b44c`). Ne jamais committer sur `main`. Si `main` a bougé avant l'exécution, demander la base à l'auteur.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build** `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` avant tout ✅ ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- Le dépôt est public : aucun document, commit ni ADR ne nomme le jeu ni le projet de l'auteur ; parler d'« un projet de jeu ».
- Aucune donnée du projet de l'auteur (images, captures) n'entre dans le dépôt. Les vérifications sur son projet se font sur une copie dans un dossier temporaire, effacée ensuite, avec un éditeur lancé à part (`--remote`) ; ne fermer que ce qui a été lancé.
- **Langue** : ce plan en français ; code, commits, `docs/` et ADR en anglais.
- Rappel moteur : `ResolvedEnvironmentCache.TryGet` est appelé à chaque image : comparaison de références seulement, aucune allocation.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous verts, nouveaux tests compris.
- Recette éditeur sur une copie du projet de l'auteur : ouvrir le monde de départ, puis le monde aux quatre modèles ; les modèles sont en couleur ; `play.start` garde les cinq entités, sans `InvalidCastException` au journal ; `play.stop` revient à l'édition.
- Démos des modèles à squelette (`LoadingAModelDemo`, `AnimationBlendDemo`) : inchangées.

---

## Phase 1 — Le Play et l'enregistrement gardent le `.model` d'un composant (point 2)

### ✅ T1.1 — Écrire `SkinnedMeshAssetId` dans `skinned_mesh_id`

- Objectif : le sérialiseur de l'éditeur écrit l'id de l'asset `SkinnedMesh` du composant, comme le runtime le lit.
- Fichiers : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` (`SaveSkinnedMeshComponent`) ; `CasaEngine.Tests/EditorServices/EditorWorldPlaySnapshotTests.cs` (ou un fichier de test voisin).
- Étapes :
  1. Remplacer `component.SkinnedMesh?.RiggedModelAssetId ?? Guid.Empty` par `component.SkinnedMeshAssetId`.
  2. Test : un `SkinnedMeshComponent` avec `SkinnedMeshAssetId = A` et un `SkinnedMesh` dont `RiggedModelAssetId = B` ; `EditorWorldPlaySnapshot.Capture` écrit `skinned_mesh_id == A` ; `CreatePlayWorld` relit `SkinnedMeshAssetId == A`. Le test échoue avant le changement.
  3. Test : un composant sans `SkinnedMeshAssetId` (mesh posé en code, comme `AnimationClipPreviewPanel.cs:611`) écrit `Guid.Empty`.
- Validation : build des deux solutions ; tests ; le nouveau test échoue sur `80f5b44c` et passe après.
- Commit : `fix(editor): save the skinned mesh asset id of a skinned mesh component`
- Note de validation (2026-12-09) : build des deux solutions sans erreur ; `dotnet test` 11 018/11 018. Les deux tests ajoutés à `EditorWorldPlaySnapshotTests` échouent sans le correctif (`skinned_mesh_id` vaut l'id du modèle à squelette) et passent avec. Ils écrivent l'entité par `EditorEntityJsonSerializer.SaveWorld(world, references, node)`, le sérialiseur du Play et de l'enregistrement, sans l'ajouter au monde : l'ajout initialise le composant contre un monde sans jeu. Un premier passage complet a échoué sur `CutsceneDropTargetResolverTests.TheCalculationAllocatesNothing`, qui passe seul et au passage suivant : test d'allocation sans rapport avec ce changement.
- Sous-modules `MGUI` et `NvgSharp` du worktree initialisés depuis les copies locales (`-c protocol.file.allow=always`), configuration partagée inchangée.

### ✅ T1.2 — Recette du Play dans l'éditeur

- Objectif : prouver la correction sur le cas de l'auteur.
- Étapes : éditeur de la branche lancé à part sur une copie du projet de l'auteur ; ouvrir le monde aux quatre modèles ; `play.start` ; `world.entities` liste les cinq entités ; `logs.read` sans `InvalidCastException` ; `play.stop`. Supprimer la copie.
- Validation : sortie de `casa-editor` notée sous la tâche (sans nom du jeu).
- Commit : `docs(tasks): record the play check of skinned mesh components`
- Note de validation (2026-12-09) : éditeur de la branche (`c6c7141c`) lancé à part sur une copie du projet de l'auteur, monde aux quatre modèles ouvert, `play.start` : `world.entities` donne la caméra et les quatre modèles, plus trois entités d'ombre créées par le script du monde ; aucune erreur ni `InvalidCastException` au journal ; `play.stop` revient aux cinq entités d'édition. Sur `80f5b44c`, le même essai ne gardait que la caméra. Copie supprimée, éditeur fermé.
- Vérification indépendante de la phase 1 (2026-12-09) : **CONFIRMED** (échec sans le correctif reproduit, 11 018/11 018, seul lecteur et seul écrivain de `skinned_mesh_id` vérifiés). Avertissement P3 reporté en O3.

---

## Phase 2 — L'environnement d'une vue suit son monde (point 3)

### ✅ T2.1 — Lier le cache de l'environnement résolu aux instances

- Objectif : une vue qui change de monde, ou d'override, résout de nouveau son environnement.
- Fichiers : `CasaEngine/Framework/Rendering/Environment/ResolvedEnvironmentCache.cs` ; nouveau test `CasaEngine.Tests/Rendering/ResolvedEnvironmentCacheTests.cs`.
- Étapes :
  1. `Store` garde la référence des `WorldEnvironmentSettings` du monde et celle de l'override ; `TryGet` exige `ReferenceEquals` des deux, en plus des contrôles actuels. Pas d'allocation.
  2. Test : une `RenderView` sur un monde A (réglages par défaut, ambiance 0,05) résolue une fois ; `view.World = B`, B lu d'un JSON avec `ambient_color` (1, 1, 1) (`Version == 0`, `IsDirty == false`) ; `EnvironmentResolver.Resolve(view).AmbientColor == (1, 1, 1)`. Le test échoue avant le changement.
  3. Test : deux overrides distincts de même version : changer l'override de la vue change le résultat.
- Validation : build ; tests ; le test de l'étape 2 échoue sur `80f5b44c` et passe après. Si `EnvironmentResolver.Resolve` ne peut pas tourner sans `GraphicsDevice` dans un test, tester `ResolvedEnvironmentCache` seul et le noter.
- Commit : `fix(rendering): resolve the environment again when a view changes world`
- Note de validation (2026-12-09) : `ResolvedEnvironmentCache` garde les instances des réglages résolus (monde et surcharge) et les compare par `ReferenceEquals`. Trois tests dans `CasaEngine.Tests/Rendering/ResolvedEnvironmentCacheTests.cs` : changer de monde, ou de surcharge, à version égale et sans `IsDirty`, résout de nouveau (les deux échouent sans le correctif : ambiance 0,05 ou 0,25 gardée au lieu de 1) ; sans changement, le cache sert la valeur gardée. Build des deux solutions sans erreur ; `dotnet test` 11 019/11 021, les deux échecs (`EditorRemoteServerTests.NetworkRedirectorClient_IsDroppedWithoutAnAnswer`, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`) passent seuls, 40/40 : sensibles à la charge, sans lien.

### 🧪 T2.2 — Recette du rendu d'édition

- Étapes : éditeur de la branche lancé à part sur une copie du projet de l'auteur, avec son monde de départ d'origine ; `world.open` du monde aux quatre modèles ; mêmes échelles de 1/250 par `property.set` ; `capture.viewport`. Les modèles sont en couleur, comme quand ce monde est le monde de départ. Vérifier aussi un aller-retour Play/Stop. Captures gardées dans le dossier temporaire et montrées à l'auteur, jamais committées.
- Validation : accord de l'auteur sur les captures ; sinon 🧪.
- Commit : `docs(tasks): record the editor render check after a world change`
- Note de validation (2026-12-09) : éditeur de la branche (`abf6b046`) lancé à part sur une copie du projet de l'auteur, monde de départ d'origine ; `world.open` du monde aux quatre modèles, échelles de 1/250, `capture.viewport` : la vue d'édition est en couleur, identique à la capture prise quand ce monde est le monde de départ ; sur `80f5b44c`, la même suite donnait une vue presque noire. Après Play puis Stop, la vue d'édition reste en couleur ; aucune erreur au journal. La capture prise pendant le Play montre la vue de la caméra du jeu, scène minuscule au centre : elle ne permet pas de juger le rendu et sort du périmètre de cette tâche. Captures dans le dossier temporaire de la session, non committées. 🧪 jusqu'au regard de l'auteur.

---

## Phase 3 — Un seul lecteur glTF (D1)

Préalable : phases 1 et 2 recettées (D2).

### ✅ T3.1 — Figer la sortie actuelle de l'import en `.staticModel`

- Objectif : des fichiers de référence qui prouvent que l'import ne change pas (hors ce que Q3 décide).
- Fichiers : `CasaEngine.Tests/Graphics/` (nouveau test et fichiers de référence de sortie, à partir des glTF de test déjà utilisés par `GltfStaticModelReaderTests`, 15 usages, et `AssimpToGltfConverterTests`).
- Étapes :
  1. Pour chaque fichier d'entrée de test, écrire le `.staticModel` et la liste des matériaux importés (`StaticModelImportedMaterial`) produits par le chemin actuel, de façon déterministe ; les comparer octet à octet.
  2. Ajouter deux entrées construites par le test, refusées aujourd'hui par le lecteur du runtime et importées par le repli statique : (a) `extensionsRequired` contient `KHR_texture_transform` ; (b) un matériau dont la texture de couleur de base est une image intégrée ni PNG ni JPEG. Résultat actuel attendu pour chacune : un `.staticModel` ; résultat après T3.3 : celui que Q6 décide (références remplacées dans le commit de T3.3, écarts nommés sous la tâche).
- Validation : tests verts sur le code actuel.
- Commit : `test(import): pin the static model output of the glTF import`
- Note de validation (2026-12-09) : `StaticModelImportOutputTests` lit chaque source par `EditorAssetImportService.ReadStaticModelForImport` (nouvelle entrée interne, le chemin de lecture de `ImportFile` sans écriture d'asset) et compare le modèle sérialisé par `EditorAssetJsonSerializer` et la liste des matériaux importés aux fichiers de `CasaEngine.Tests/Graphics/StaticModelImportReferences/`. L'`id` et le nom du modèle sont retirés : l'import les remplace par ceux de l'asset (le nom d'une source convertie est celui d'un fichier temporaire). Dix-sept sources construites par le test, dont des cas où les deux lecteurs diffèrent (mesh partagé par deux nœuds, matériau et mesh inutilisés, nœuds sans nom, deux racines, nœud en matrice, tangentes, textures externes, image PNG intégrée, deux OBJ convertis par Assimp). Sortie stable sur trois passages ; 17/17.
- Écart avec l'étape 2 : (a) est `refused-required-texture-transform`. Pour (b), une image intégrée BMP (`unreadable-embedded-bmp`) n'est pas lue par SharpGLTF : l'import actuel n'écrit rien (modèle vide), elle ne prouve donc pas le repli. Le cas réel visé par Q6, une texture DDS ou TGA référencée par le modèle, est `refused-external-dds` : image externe DDS, importée aujourd'hui avec son chemin. Les deux restent dans le jeu de sources.

### 🧪 T3.2 — Table d'équivalence des deux lecteurs

- Objectif : savoir, champ par champ, si un `RiggedModel` lu par `GltfRiggedModelReader` porte tout ce que l'import statique utilise : noms et hiérarchie des nœuds et des meshes (`BuildNode`, `ApplyReadableMeshName`), transformations, positions, normales (dont les normales lissées générées), UV, tangentes, métadonnées des matériaux (couleurs, chemins de textures externes, canaux PBR, `ResolveSpecularPower`, profil `ILegacyMaterialImportProfile`), noms d'affichage des matériaux.
- Fichiers : section « Table d'équivalence » ajoutée à ce plan.
- Étapes : lire les deux lecteurs ; pour chaque champ : identique, manquant ou différent. Un manque se comble par un ajout au `RiggedModel` ou au lecteur (additif, sans changement de format d'asset) ; si un manque demande un changement de format ou de comportement du runtime, ⚠️ Blocked et question.
- Validation : table relue par l'auteur si elle contient un écart.
- Commit : `docs(tasks): map the static import fields onto the rigged reader`
- Note (2026-12-09) : table ci-dessous. Un écart reste (image principale de format étendu) ; 🧪 jusqu'à la relecture de l'auteur, le travail continue en mode AUTO.

### Table d'équivalence (T3.2, 2026-12-09)

Lecture de `GltfStaticModelReader` (S) et de `GltfRiggedModelReader` avec `GltfRiggedMaterialReader` (R) au commit `29939e82`. « Identique » : même valeur pour tout fichier que R accepte. « Ajout » : R garde aujourd'hui moins que ce que S utilise ; le manque se comble par un champ ou une option ajouté à R ou au `RiggedModel`, sans changer ce que le runtime lit ni le format d'un asset. Le convertisseur de T3.3 reproduit la mise en forme de S (noms lisibles, matériaux importés, profil `ILegacyMaterialImportProfile`), qui ne relève pas du lecteur.

| Champ utilisé par l'import statique | S | R | Verdict |
|---|---|---|---|
| Positions | accesseur `POSITION` tel quel | idem | Identique |
| Normales | `NORMAL` si autant que de sommets, sinon normales lissées générées (même algorithme, avant l'inversion de l'ordre des sommets) | idem (remplit d'abord, puis régénère si le nombre diffère) | Identique |
| UV | `TEXCOORD_0`, sans retournement | idem | Identique |
| Indices | `GetTriangleIndices`, ordre A, C, B | idem (`int` au lieu de `uint`) | Identique |
| Tangentes | seulement si `TANGENT` a autant d'entrées que de sommets ; `xyz` normalisé, `w` gardé | `xyz` brut dans `VertexPositionTextureNormalTangentWeights.Tangent`, `w` perdu, accesseur partiel accepté | Ajout : `RiggedModelMesh.SourceTangents` (`Vector4[]`, `null` sans accesseur complet), rempli tel que lu |
| Un mesh par primitive, liste dans l'ordre des meshes glTF, partagé par les nœuds qui l'utilisent | oui | un `RiggedModelMesh` par couple (nœud, primitive), dans l'ordre de parcours des nœuds | Ajout : `RiggedModelMesh.SourceMeshIndex` et `SourcePrimitiveIndex` ; le convertisseur garde la première occurrence de chaque couple et range par index glTF |
| Meshes qu'aucun nœud n'utilise | dans la liste des meshes | absents | Ajout : option du lecteur `ReadUnplacedMeshes`, fausse par défaut, qui les range dans `RiggedModel.UnplacedMeshes` (jamais dessinés) ; l'import l'active |
| Matériaux : liste de tous les matériaux du fichier, index = index glTF | oui | seulement ceux des primitives lues | Ajout : option du lecteur `ReadUnusedMaterials`, fausse par défaut, qui lit les autres dans `RiggedModel.UnusedMaterials` ; un matériau inutilisé que la validation refuse est écarté avec un avertissement au lieu de refuser le fichier (le runtime lit ce fichier) |
| Index d'un matériau | index glTF | `RiggedModelMesh.MaterialIndex` = index glTF ; `RiggedModelMaterial` ne le porte pas | Ajout : `RiggedModelMaterial.SourceIndex` (-1 pour le matériau par défaut) |
| Nom d'un nœud | nom du fichier, vide s'il n'en a pas | `node-<index>` pour un nœud sans nom (ADR-0291) | Ajout : `RiggedModelNode.SourceName`, nom du fichier tel quel |
| Racine | un seul nœud racine : lui ; sinon nœud synthétique `Root` | un seul : lui ; sinon `__GltfRoot__` | Identique au nom près : le convertisseur nomme `Root` |
| Transformation d'un nœud | TRS de `LocalTransform.GetDecomposed()` | matrice `LocalMatrix` | Ajout : `RiggedModelNode.SourceTranslation`, `SourceRotation`, `SourceScale`, les mêmes TRS (décomposer la matrice en XNA ne redonne pas les mêmes flottants) |
| Couleur de base | facteur, octets par `ClampByte` (une valeur au-dessus de 1 est prise comme un octet) | facteur `Vector4` borné à [0, 1] avec un avertissement ; fichier refusé si non fini | Identique dans [0, 1] (même formule dans le convertisseur). Écart hors de [0, 1], valeur que glTF interdit : R borne |
| Métal, rugosité | facteurs bornés ; sans canal : métal 1 (0 si unlit), rugosité 1 | idem, mais sans canal R garde ses valeurs par défaut sans le dire | Ajout : `RiggedModelMaterial.HasMetallicRoughness` ; la puissance spéculaire de S vaut 16 sans ce canal, la conversion de la rugosité sinon |
| Émissif, échelle de normale, occlusion, clear coat, mode alpha, seuil, double face | lus ; clear coat borné, émissif et force d'occlusion gardés tels quels | lus et bornés avec un avertissement ; fichier refusé si non fini | Identique dans les bornes de glTF. Écart pour un émissif ou une force d'occlusion au-dessus de 1, valeurs que glTF interdit : R borne |
| Chemins des textures externes (couleur, normale, métal-rugosité, occlusion, émissive) | `Content.SourcePath` de l'image principale, ou fichier du même nom à côté du modèle ; rien pour une image intégrée | octets de l'image, sans chemin ; image de repli si l'image principale est d'un format étendu | Ajout : `RiggedMaterialImage.SourcePath`. Écart restant : une image principale de format étendu (`EXT_texture_webp`, optionnelle) donnait à S le chemin du `.webp`, R garde l'image de repli ; le convertisseur donne le chemin de l'image que R a lue |
| Nom d'affichage d'un matériau | nom nettoyé, sinon nom du fichier de la texture de couleur, sinon `Material <n>` | — | Convertisseur, avec le chemin ajouté ci-dessus |
| Fichiers refusés par R | importés | refusés | Q6 (D6) : l'import refuse |

Aucun manque ne demande de changer ce que le runtime lit ni un format d'asset : les deux options sont fausses par défaut, les champs ajoutés ne servent qu'à l'import. Coût mémoire au runtime : `SourceTangents` double les tangentes d'un mesh qui en a ; les autres champs sont par nœud ou par matériau.

### 🧪 T3.3 — L'import statique lit par le lecteur du runtime

- Objectif : `EditorAssetImportService` lit un glTF une seule fois, par `GltfRiggedModelReader`, puis décide : découpe squelette + animations (comme aujourd'hui) ou `.staticModel`, construit depuis le `RiggedModel` par un convertisseur côté éditeur.
- Fichiers : `CasaEngine.EditorServices/EditorAssetImportService.cs` ; nouveau `CasaEngine.EditorServices/Import/RiggedModelToStaticModelConverter.cs` (nom à confirmer en T3.2) ; ajouts éventuels de T3.2 dans `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs` et `CasaEngine/Framework/Rendering/Models/RiggedModel.cs`.
- Étapes : convertisseur `RiggedModel` → `StaticModelImportResult` ; une lecture par import (aujourd'hui : une tentative en lecteur à squelette puis une lecture statique) ; conversion Assimp inchangée.
- Validation : build ; tests ; les références de T3.1 sont identiques, sauf les deux entrées refusées par le lecteur du runtime (T3.1, étape 2), qui suivent Q6 (et les écarts que Q3 aurait décidés), listés sous la tâche ; import d'un `.glb` et d'un `.fbx` des démos dans l'éditeur.
- Commit : `refactor(import): read glTF files for static models through the runtime reader`
- Note de validation (2026-12-09) : `EditorAssetImportService.ImportFile` lit un modèle une seule fois, par `GltfRiggedModelReader` avec `ReadUnplacedMeshes` et `ReadUnusedMaterials` ; un squelette ou des animations donnent les assets séparés comme avant, sinon `RiggedModelToStaticModelConverter` (`CasaEngine.EditorServices/Import/`) construit le modèle statique. Un fichier que le lecteur refuse n'est pas importé et l'erreur est écrite au journal (D6). Ajouts au lecteur et au modèle, tous de la table de T3.2 : `SourceName`, `SourceTranslation`, `SourceRotation`, `SourceScale` (nœud), `SourceMeshIndex`, `SourcePrimitiveIndex`, `SourceTangents` (mesh), `SourceIndex`, `HasMetallicRoughness` (matériau), `SourcePath` (image), `UnplacedMeshes`, `UnusedMaterials`, les deux options fausses par défaut ; `SyntheticRootName` devient `internal`.
- Références de T3.1 : les quatorze sources que le lecteur accepte donnent une sortie identique. Trois références changent : `refused-required-texture-transform` et `refused-external-dds` passent de « importé » à « refusé » (Q6) ; `unreadable-embedded-bmp` passe de « modèle vide » à « refusé » (rien n'était importé, rien ne l'est). Nouveaux tests `GltfRiggedModelReaderSourceTests` : options fausses par défaut, mesh et matériaux inutilisés lus sur demande, matériau inutilisé refusé écarté sans refuser le fichier, champs source.
- Build des deux solutions sans erreur ; `dotnet test` 11 041/11 041. Les tests existants de `EditorAssetImportServiceTests` importent par `ImportFile` un OBJ (conversion Assimp, modèle statique) et `Soldier.glb` (squelette) : verts. Le dépôt n'a pas de FBX.
- 🧪 : l'import dans l'éditeur lui-même reste à la recette de l'auteur ; le pilotage à distance n'a pas de commande d'import et cette session n'envoie aucune entrée à une fenêtre.
- Correction de la table de T3.2 : R borne un facteur hors limites avec un avertissement (il ne refuse qu'un facteur non fini). Écarts nommés dans la table pour une couleur de base, un émissif ou une force d'occlusion hors de [0, 1], valeurs que glTF interdit.

### ✅ T3.4 — Retirer `GltfStaticModelReader`

- Objectif : plus aucun second lecteur qui construit un modèle à partir d'un glTF (les exceptions de Q4 restent : elles ne construisent pas de modèle).
- Fichiers : `CasaEngine/Framework/Assets/Loaders/GltfStaticModelReader.cs` (supprimé, ou `[Obsolete]` selon Q2) ; `CasaEngine.Tests/Graphics/GltfStaticModelReaderTests.cs` (tests reportés sur le convertisseur) ; docs qui le citent (`rg GltfStaticModelReader docs`).
- Validation : build ; tests ; `rg "GltfStaticModelReader" --glob "*.cs"` vide (ou seulement l'attribut `[Obsolete]`).
- Commit : `refactor(import): remove the static glTF reader`
- Note de validation (2026-12-09) : `GltfStaticModelReader.cs` supprimé (D3, rupture d'API publique : la classe était publique). Ses tests deviennent `StaticModelImportReadTests` et lisent par `EditorAssetImportService.ReadStaticModelForImport`, sauf le test de `IsFileSupported`, retiré avec la classe. `AssimpToGltfConverterTests` lit le `.glb` converti par `GltfRiggedModelReader`. `rg "GltfStaticModelReader" --glob "*.cs"` : vide. Docs à jour : `docs/engine/pbr-rendering.md`, `docs/editor/asset-documents.md` ; les plans et ADR passés qui le citent restent tels quels (historiques). Build des deux solutions sans erreur ; `dotnet test` 11 040/11 040.

### 🧪 T3.5 — Documentation et ADR de la phase 3

- Fichiers : `docs/decisions/0298-one-gltf-reader-for-the-game-and-the-editor.md` (→ `Accepted` après la recette de l'auteur), `docs/decisions/README.md`, docs d'import qui citent le lecteur statique, `docs/tasks/README.md`.
- Validation : `python -I Tools/check_docs.py --strict`.
- Commit : `docs(import): record the single glTF reader`
- Vérifications (2026-12-09) : phase 3 réfutée sur un point P2 (ci-dessous), corrigée, puis confirmée par une revérification neuve ; phase 4 confirmée (identité au bit près des pixels LitPbr sans couleur, ancien `.xnb` contre nouveau).
- Correction après la vérification de la phase 3 (2026-12-09, commit `fix(import): read a skewed node matrix again`) : le lecteur du runtime levait une exception sur un nœud dont la `matrix` n'a pas de forme TRS (cisaillée, interdite par glTF 2.0), à cause de la décomposition ajoutée en T3.3, même sans les options de l'import ; avant, ce fichier se chargeait par `LocalMatrix`. La décomposition échouée laisse maintenant `RiggedModelNode.HasSourceTransform` à faux et le fichier se charge comme avant ; le convertisseur refuse un tel modèle (erreur dans le journal, rien d'importé), comme l'ancien lecteur statique qui levait une exception. Test : `GltfRiggedModelReaderSourceTests.LoadAsset_ReadsASkewedNodeMatrix_WithoutSourceTransform`.
- Note (2026-12-09) : ADR-0298 complété (code, champs ajoutés, deux options du lecteur, écarts restants, tests) ; reste `Proposed` jusqu'à la recette de l'auteur (T3.3 dans l'éditeur, table de T3.2), d'où 🧪. Index des plans à jour. Docs d'import : voir T3.4.

---

## Phase 4 — Couleurs de sommet et images intégrées dans le `.staticModel` (D4)

Préalable : phase 3 terminée (le `.staticModel` est construit depuis le `RiggedModel`). Le format d'asset change de façon additive (AGENTS.md §9.7) : ADR-0299.

État vérifié (2026-12-09) :

- `StaticModelMesh` lit `vertices` (`VertexPositionNormalTexture`) et un tableau facultatif `tangents` (ADR-0123) ; son vertex buffer est en `VertexPositionNormalTexture` ou `VertexPositionNormalTextureTangent` (`StaticModelMesh.cs:16-17`, `:110-126`, `:175-176`, `:242-…`). L'éditeur écrit ces tableaux (`EditorAssetJsonSerializer.cs:836-840`). Aucun type de sommet position + normale + UV + couleur n'existe dans le dépôt.
- Le choix des variantes suit le vertex buffer : `RenderFeatureResolver.HasVertexColor(StaticModelMesh)` ajoute `ShaderFeature.VertexColor` si la déclaration porte un élément `Color` (`RenderFeatureResolver.cs:59-73`, `:166-168`).
- `LitForward.fx` a déjà des techniques `_VertexColor`, qui font `Diffuse *= DecodeColor4(vin.Color)` (`LitForward.fx:267-384`, `:754-777`), choisies par `LitDiffuseMaterial.GetTechniqueName` et `ShaderVariantLibrary.ResolveLitForwardTechnique` (`LitDiffuseMaterial.cs:56-86`, `ShaderVariantLibrary.cs:220-235`). Les techniques `_NormalMap` et `_Reflection` n'ont pas de variante `_VertexColor` (`LitForward.fx:779-782`, `LitDiffuseMaterial.cs:62-75`).
- `LitPbr.fx` n'a aucune entrée de couleur de sommet (`LitPbr.fx:697-702` ; ADR-0157, « Not covered ») ; `LitPbrMaterial.GetTechniqueName` et `ShaderVariantLibrary.ResolveLitPbrTechnique` l'ignorent.
- Le `RiggedModel` porte la couleur de sommet encodée en couleur d'affichage (`VertexPositionTextureNormalTangentWeights.Color`, `RiggedModelMesh.HasVertexColors` ; ADR-0157) et les octets des images intégrées (`RiggedMaterialImage`, champ privé `_content`, `RiggedModelMaterial.cs:67-77`).
- L'import ne crée de `.texture` que pour les chemins d'images externes (`ImportTextureAssets`, `EditorAssetImportService.cs:590-…`).

### ✅ T4.1 — Couleurs de sommet dans le format du `.staticModel`

- Objectif : D8.
- Fichiers : `CasaEngine/Framework/Rendering/Models/StaticModelMesh.cs` ; deux types de sommet nouveaux dans `CasaEngine/Framework/Rendering/Models/` (position, normale, UV, couleur ; et la même chose avec tangente) ; `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` ; tests `CasaEngine.Tests/Graphics/`.
- Étapes :
  1. Tableau facultatif `colors` par mesh : une entrée `[r, g, b, a]` (octets 0-255, couleur d'affichage) par sommet, dans l'ordre de `vertices`. Un nombre d'entrées différent du nombre de sommets est refusé au chargement avec le nom du mesh.
  2. Avec `colors`, le vertex buffer porte un élément `Color` ; sans, il est exactement celui d'aujourd'hui.
  3. Écriture par l'éditeur seulement si le mesh a des couleurs.
- Validation : build ; tests : aller-retour JSON avec et sans `colors` (sans : JSON et déclaration de sommet identiques à avant) ; refus d'un nombre faux ; `RenderFeatureResolver` donne `VertexColor` avec, pas sans.
- Commit : `feat(rendering): let a static model mesh carry vertex colours`
- Note de validation (2026-12-09) : `VertexPositionNormalTextureColor` (pas 36) et `VertexPositionNormalTextureTangentColor` (pas 52), couleur après les éléments existants. `StaticModelMesh` : `SetColors`, `GetColors`, `HasVertexColors` ; `SetData` retire les couleurs ; `colors` refusé au chargement (erreur avec le nom du mesh, mesh chargé sans couleurs) pour un nombre faux ou une entrée qui n'est pas quatre octets. `RenderFeatureResolver` donne `VertexColor` par `HasVertexColors`, avant même `Initialize`. Tests : `StaticModelVertexColorSerializationTests` (9). Build des deux solutions sans erreur ; `dotnet test` 11 047/11 049, les deux échecs (`OpenAlCallbackDeviceLossTests…ring_capacity…`, `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate`) passent seuls (31/31), fragiles sous charge.

### ✅ T4.2 — `LitForward.fx` : couleur de sommet avec normal map et réflexion

- Objectif : D9 pour toutes les techniques de `LitForward` qu'un modèle statique peut prendre.
- Fichiers : `CasaEngine/Content/Shaders/LitForward.fx` ; `CasaEngine/Framework/Materials/Runtime/LitDiffuseMaterial.cs` ; tests.
- Étapes : variantes `_VertexColor` de `LitForward_PixelLighting_Texture_NormalMap`, `LitForward_PixelLighting_Reflection`, `_Texture_Reflection` et `_Texture_NormalMap_Reflection`, avec le même `DecodeColor4(vin.Color)` que les techniques existantes ; `GetTechniqueName` les choisit quand `VertexColor` est présent.
- Validation : build (compilation des shaders comprise) ; tests : noms de techniques pour chaque combinaison ; tests `[GpuFact]` par le vrai `Flush` du rendu statique : couleur de sommet blanche = mêmes pixels que sans couleur ; couleur rouge = pixel rouge attendu.
- Commit : `feat(rendering): read vertex colours in every lit forward technique of static meshes`
- Note de validation (2026-12-09) : quatre techniques `_VertexColor` (normal map, réflexion, réflexion texturée, normal map avec réflexion) ; nouveau `VSBasicPixelLightingTxTanVc` (entrée `VSInputNmTxTanVc` dans `Structures.fxh`), les deux autres reprennent les vertex shaders `_Vc` existants ; mêmes pixel shaders. `GetTechniqueName` ajoute `_VertexColor` à toutes les techniques. Le test qui figeait l'ancien choix (`GetTechniqueName_KeepsMaterialSpecificVariantsAheadOfCanonicalVertexColor`) devient `…TakesTheVertexColorVariantOfMaterialSpecificTechniques` ; `ColorPipelineShaderCoverageTests` compte un décodage de plus. `StaticMeshVertexColorGpuTests` (6 cas, vrai `Flush` du rendu statique) : couleur blanche = pixel sans couleur, rouge = rouge gardé, vert et bleu à zéro ; `ShaderTechniqueCoverageTests` vérifie que chaque nom demandé existe dans `LitForward.fx`. Build des deux solutions sans erreur (shaders compris) ; `dotnet test` 11 060/11 060.

### ✅ T4.3 — `LitPbr.fx` : couleur de sommet

- Objectif : D9 pour `LitPbr`, par le vrai chemin de sélection des techniques.
- Fichiers : `CasaEngine/Content/Shaders/LitPbr.fx` ; `CasaEngine/Framework/Materials/Runtime/LitPbrMaterial.cs` ; `CasaEngine/Framework/Rendering/Shaders/ShaderVariantLibrary.cs` ; `CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs` ; tests.
- État vérifié : pour un tirage opaque ou alpha-test sans normal map, la technique vient seulement de la table d'alias de `ShaderVariantLibrary` (`ResolveLitPbrTechnique`, `ShaderVariantLibrary.cs:236-237`) : `LitPbrMaterial.RequiresMaterialTechniqueSelection` ne demande la technique au matériau qu'avec `NormalMap` ou `Transparent` (`LitPbrMaterial.cs:124-128`), et `ApplyTechnique` retombe sans bruit sur la technique sans couleur (`ShaderVariantLibrary.cs:242-267`). `ValidateLitPbrTechniques` liste en dur les techniques que le matériau nomme lui-même (`StaticMeshRendererComponent.cs:241-269`).
- Étapes :
  1. `LitPbr.fx` : variante `_VertexColor` des six techniques (`LitPbr`, `_AlphaTest`, `_NormalMap`, `_NormalMap_AlphaTest`, `_Transparent`, `_NormalMap_Transparent`) : couleur de base × `DecodeColor4(couleur de sommet)`, alpha compris, comme `COLOR_0` multiplie la couleur de base dans la spécification glTF 2.0 (https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html#meshes-overview, attribut `COLOR_n`). Les passes d'ombre et de profondeur ne changent pas (D9).
  2. `ResolveLitPbrTechnique` : un nom canonique qui contient `VertexColor` donne `LitPbr_VertexColor` ou `LitPbr_AlphaTest_VertexColor`.
  3. `LitPbrMaterial.GetTechniqueName` : la variante `_VertexColor` des six techniques quand `VertexColor` est présent.
  4. `ValidateLitPbrTechniques` : la liste attendue contient les nouvelles techniques que le matériau nomme lui-même.
- Validation : build (compilation des shaders comprise) ; tests de noms ; tests `[GpuFact]` par le vrai `Flush` du rendu statique, ou au moins par `RenderShaderSelector` avec la bibliothèque de variantes puis `RequiresMaterialTechniqueSelection`/`SelectTechnique` (modèle : `CasaEngine.Tests/Rendering/LitPbrTransparentGpuTests.cs:157-190`), pour un mesh statique avec un élément `Color` en opaque, alpha-test, transparent et normal map : le nom de la technique choisie est la variante `_VertexColor` ; couleur blanche = mêmes pixels que sans couleur ; rouge = rouge. Le test opaque échoue avec les seules techniques `.fx` ajoutées (il choisit `LitPbr`) et passe après les étapes 2 à 4.
- Commit : `feat(rendering): read vertex colours in the lit pbr techniques`
- Note de validation (2026-12-09) : six techniques `_VertexColor` (vertex shaders `VSLitPbrVc` et `VSLitPbrTangentVc`, mêmes pixel shaders) ; les six pixel shaders multiplient la couleur de base par `Diffuse`, que les vertex shaders sans couleur laissent à 1 (produit exact, pixels inchangés). La couleur de sommet est une couleur d'affichage multipliée avant le décodage, comme le chemin à squelette (`skinEffect.fx`, `baseColor *= input.Color`). `ResolveLitPbrTechnique`, `LitPbrMaterial.GetTechniqueName` et `ValidateLitPbrTechniques` suivent. Trois tests figeaient l'ancien choix et sont mis à jour : `PbrShaderCoverageTests` (douze techniques), `LitPbrShaderGpuTests` (`VertexColor` → `LitPbr_VertexColor`, et `LitPbr_AlphaTest_VertexColor` choisie par la seule table d'alias), `ShaderTechniqueCoverageTests`. `StaticMeshVertexColorGpuTests.VertexColours_MultiplyTheBaseColour_InLitPbr` (6 cas par le vrai `Flush`) : blanc = sans couleur, rouge = rouge, alpha de sommet ½ = moitié de la couleur en transparent, alpha sous le seuil = pixel découpé en alpha-test. Build des deux solutions sans erreur ; `dotnet test` 11 070/11 071, l'échec `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (fragile sous charge) sans lien.

### ✅ T4.4 — L'import garde couleurs de sommet et images intégrées

- Objectif : D8 et D10 à l'import d'un glTF en `.staticModel`.
- Fichiers : convertisseur de T3.3 (`CasaEngine.EditorServices/Import/`) ; `CasaEngine.EditorServices/EditorAssetImportService.cs` ; accès additif aux octets d'une image intégrée (`RiggedMaterialImage`, en lecture seule) ; références de T3.1.
- Étapes :
  1. Un mesh `HasVertexColors` écrit `colors` (déjà en couleur d'affichage dans le `RiggedModel`, sans nouvel encodage).
  2. Une image intégrée est écrite à côté du modèle sous `<modèle>-image-<index>.png` ou `.jpg` selon ses octets, puis suit le chemin des images externes (`.texture`, emplacement dans le matériau). Nom déjà pris : suffixe comme l'import le fait aujourd'hui pour les textures.
- Validation : build ; tests ; références de T3.1 : les seuls écarts sont les `colors` et les textures des entrées qui en ont (listés sous la tâche) ; une entrée de test avec `COLOR_0` et une avec une image intégrée ajoutées aux références.
- Commit : `feat(import): keep vertex colours and embedded images of glTF static models`
- Note de validation (2026-12-09) : le convertisseur écrit `colors` pour un mesh `HasVertexColors` (couleur d'affichage du lecteur, arrondie à l'octet). Une image intégrée PNG ou JPEG (d'après ses octets) reçoit le chemin `<modèle>-image-<index>.png|.jpg` à côté du modèle et ses octets vont dans `StaticModelImportResult.EmbeddedImages` ; `ImportTextureAssets` les écrit sous `<nom de destination>-image-<index>` puis les importe comme une image externe (`.texture`, emplacement dans le matériau). Le nom affiché d'un matériau vient toujours d'une image externe seulement : il ne change pas. Octets d'une image : `RiggedMaterialImage.CopyContent` (interne, copie). Références de T3.1 : seuls écarts `embedded-png` (texture et image intégrée) et `obj-textured-quad` (Assimp intègre la texture de l'OBJ dans le `.glb` temporaire ; l'ancien lecteur la perdait, l'import la garde maintenant) ; nouvelle entrée `vertex-colors` (`COLOR_0`) ; le dump nomme une image intégrée par son index (le nom d'un `.glb` temporaire est aléatoire). `StaticModelImportEmbeddedImageTests` : `ImportFile` écrit `crate-image-0.png` (mêmes octets), son `.texture`, l'id de texture dans le mesh et le matériau, et `colors`. Build des deux solutions sans erreur ; `dotnet test` 11 073/11 073.

### 🧪 T4.5 — Démo

- Objectif : sample obligatoire pour une feature visible (AGENTS.md §6).
- Fichiers : `CasaEngine.Demos/` : un petit `.gltf` écrit pour le dépôt (quelques triangles colorés par sommet, une image intégrée faite pour le dépôt) importé en `.staticModel`, montré en `LitForward` et en `LitPbr`.
- Validation : la démo se lance ; capture montrée à l'auteur.
- Commit : `feat(demos): show a static model with vertex colours and an embedded image`
- Note (2026-12-09) : `StaticModelVertexColorsDemo` (thème Rendering). `Content/StaticModels/painted_tiles.gltf` est écrit pour le dépôt (grille 2 × 2, neuf `COLOR_0`, damier 8 × 8 gris intégré en PNG, tous deux générés par script) ; `painted_tiles.staticModel` et `painted_tiles-image-0.png` sont la sortie non retouchée de `EditorAssetImportService.ImportFile` sur ce fichier (passée par un test jetable, supprimé). Copiés par `Content.mgcb`, chargés par chemin ; la démo donne aux meshes un `LitDiffuseMaterial` à gauche, un `LitPbrMaterial` à droite. La démo se lance (`CASAENGINE_START_DEMO`, capture automatique, sortie 0) ; la capture montre les couleurs fondues sur le damier, identiques des deux côtés (premier essai : PBR surexposé par l'ambiant du matériau ajouté à celui de la scène ; ambiant du matériau remis à zéro). Note de contrôle dans `docs/engine/demos-check-notes.md`. 🧪 : capture à montrer à l'auteur.

### 🧪 T4.6 — Documentation et ADR-0299

- Fichiers : `docs/decisions/0299-a-static-model-keeps-the-vertex-colours-and-embedded-images-of-its-gltf-source.md` (→ `Accepted` après la recette de l'auteur), `docs/decisions/README.md`, docs du format `.staticModel` et du rendu statique.
- Validation : `python -I Tools/check_docs.py --strict`.
- Commit : `docs(rendering): record vertex colours and embedded images of static models`
- Note (2026-12-09) : ADR-0299 complété (« Implementation notes ») ; `docs/editor/asset-documents.md` décrit `colors` et l'import des images intégrées ; index des plans à jour. ADR-0299 reste `Proposed` jusqu'à la recette de l'auteur (démo de T4.5), d'où 🧪.

## Questions à l'auteur (toutes répondues le 2026-12-09)

| Réf | Question | Recommandation |
|---|---|---|
| Q1 ✅ D2 | Les points 2 et 3 ne viennent pas d'un double lecteur. Garder la phase 3 (lecteur unique pour l'import en `.staticModel`) dans ce chantier, ou la séparer ? | La garder (D1), mais exécuter et faire recetter les phases 1 et 2 d'abord : elles corrigent ce que l'auteur voit. |
| Q2 ✅ D3 | `GltfStaticModelReader` est une classe publique du runtime : la supprimer ou la marquer `[Obsolete]` ? | La supprimer : D1 demande un seul lecteur et aucun code du dépôt ne s'en sert hors de l'import ; le noter comme rupture d'API publique dans le rapport. |
| Q3 ✅ D4 | Un `.staticModel` importé d'un glTF doit-il gagner ce que le lecteur du runtime lit en plus (couleurs de sommet, images intégrées) ? | Non dans ce chantier : sortie identique (T3.1), sauf les fichiers de Q6. Les couleurs de sommet changent le format du `.staticModel` et le shader `LitPbr.fx` (ADR-0157 « Not covered ») : chantier séparé. |
| Q4 ✅ D7 | Deux codes ouvrent un glTF sans en faire un modèle : la fiche d'information d'un `.glb` dans l'éditeur (`AssetPreviewReader`, qui n'en lit que des nombres : version, taille, nombre de meshes…) et la conversion d'un FBX ou d'un OBJ en `.glb` à l'import (`AssimpToGltfConverter`, qui relit le `.glb` écrit par Assimp pour y remettre des propriétés de matériaux). Peuvent-ils rester tels quels, le « lecteur unique » désignant seulement le code qui construit un modèle ? | Non : aucun des deux ne construit de modèle ; le premier lit des compteurs, le second transforme un glTF en glTF avant la lecture par le lecteur unique. Exceptions écrites dans l'ADR. |
| Q5 ✅ D5 | Prendre en charge `KHR_materials_unlit` (point 1) ? | Hors de ce chantier : l'avertissement ne change pas le rendu ; à décider avec un besoin visible. |
| Q7 ✅ D8 | Couleurs de sommet dans le `.staticModel` : un tableau facultatif `colors` par mesh (couleur d'affichage RGBA), absent = blanc, de sorte que les `.staticModel` existants se lisent sans migration ? | Oui. |
| Q8 ✅ D9 | Quels shaders des modèles statiques lisent la couleur de sommet, et comment ? | `LitForward.fx` et `LitPbr.fx`, couleur de sommet multipliée par la couleur de base, comme pour les modèles à squelette (ADR-0157) ; les autres passes (ombre, profondeur) l'ignorent. |
| Q9 ✅ D10 | Images intégrées : les écrire à l'import en fichiers PNG/JPEG à côté du modèle, déclarés comme des `.texture` comme les images externes ? | Oui. |
| Q6 ✅ D6 | Un glTF que le lecteur du runtime refuse (extension requise non lue, ou matériau refusé : image ni PNG ni JPEG comme une texture DDS ou TGA venue d'un FBX, `extras` de mélange invalides, facteur non fini, référence invalide) s'importe aujourd'hui en `.staticModel` par le repli sur le lecteur statique. Après la phase 3 : (a) l'import le refuse et affiche l'erreur du lecteur ; (b) l'import le refuse avec un avertissement et garde le fichier source copié ; (c) autre. | (a) : comme l'aperçu (ADR-0290, « a file the runtime loader refuses shows the error ») et le jeu, qui ne pourraient pas le lire non plus. |

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Le jeu change-t-il de monde sur une même vue sans repasser par le cache ? Le défaut du point 3 est dans le runtime ; la correction peut changer le rendu d'un monde qui profitait sans le savoir d'un environnement périmé. À regarder sur le projet de l'auteur après T2.1. | T2.2 |
| O2 | Les mondes déjà enregistrés depuis l'éditeur avec un `SkinnedMeshComponent` portent l'id du `.glb` dans `skinned_mesh_id`. Aucun dans le dépôt ; à vérifier dans les projets de l'auteur. Pas de migration automatique prévue. | T1.1 |
| O3 | Le constructeur de copie `SkinnedMeshComponent(SkinnedMeshComponent other)` (`SkinnedMeshComponent.cs:268-298`, utilisé par `Clone` et `Entity(Entity)`) copie `SkinnedMesh` mais pas `SkinnedMeshAssetId` : un composant cloné puis enregistré écrit un id vide. Antérieur à ce chantier ; aucun chemin d'enregistrement d'un clone trouvé. Différé, hors périmètre. | — |
| O4 | Un glTF sans squelette dont deux nœuds portent le même nom est refusé par le lecteur du runtime (« Joint name … is duplicated », contrôle antérieur à ce chantier) ; l'ancien lecteur statique l'importait. D6 le refuse désormais ; Q6 ne citait pas ce cas. À confirmer par l'auteur : garder le refus, ou faire accepter ces noms par le lecteur du runtime dans un chantier à part. | T3.3 |
| O5 | Écarts P4 relevés par la vérification, différés : un nœud racine unique réellement nommé `__GltfRoot__` est pris pour la racine ajoutée par le lecteur (son nom, sa TRS et son mesh sont perdus) ; un `alphaCutoff` négatif (interdit par glTF) devient 0 au lieu d'être gardé, comme les autres facteurs bornés de la table de T3.2. | T3.3 |
| O6 | Relevé P4 de la vérification de la phase 4, différé : une image intégrée a pour clé `<dossier source>/<nom source>-image-<index>.<ext>` ; si le même glTF référence aussi une image externe portant exactement ce nom, elle prend les octets de l'image intégrée. Un fichier existant `<destination>-image-<n>.png` est réécrit sans suffixe (mode contenu de `ImportTexture`, voulu pour la réimportation). Les deux demandent un nom de fichier forcé. | T4.4 |
| O7 | Relevé P4 : aucun test ne dessine un mesh statique coloré dans les passes d'ombre et de profondeur (shaders inchangés, seul un élément `Color` s'ajoute en fin de sommet). Un matériau `Unlit` ignore toujours la couleur de sommet, comme avant ce chantier. | T4.2, T4.3 |

## Suites notées

- `KHR_materials_unlit` : prise en charge par le lecteur du runtime, dans un chantier ultérieur (D5).

## Hors périmètre

- `KHR_materials_unlit` (suite notée, D5) et les autres extensions non lues.
- Toute autre lacune du sérialiseur de l'éditeur pour `SkinnedMeshComponent` (teintes, mélange, etc.) : non vérifiée ici.
- La lecture glTF du runtime elle-même (`GltfRiggedModelReader`) : inchangée hors ajouts additifs de T3.2.
