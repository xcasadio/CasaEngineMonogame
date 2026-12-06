# Plan agent IA — Modes de mélange additif et soustractif des matériaux des modèles glTF

Les décisions D1 → D5 ci-dessous ont été arbitrées avec l'auteur le 2026-12-06 : **ce plan les applique, il ne les rediscute pas**.

Plan approuvé par l'auteur le 2026-12-06.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Un matériau d'un modèle glTF à squelette (`GltfRiggedModelReader`, `SkinnedMeshRendererComponent`) peut déclarer un mode de mélange **additif** (`dst' = dst + src`) ou **soustractif** (`dst' = dst − src`, borné à 0), en plus des modes `OPAQUE`, `MASK` et `BLEND` du glTF. Le moteur dessine ces maillages dans la file transparente avec l'état de mélange correspondant. C'est l'équivalent du mode de mélange des matériaux 3D des moteurs courants (par exemple `blend_mode` Add / Subtract de `BaseMaterial3D` dans Godot, `BlendOp RevSub` dans Unity), et il reprend les états déjà employés par les sprites (`SpriteBlendMode.Additive`, `SpriteBlendMode.Subtractive`).

## État vérifié du dépôt (2026-12-06)

- `main` est à `1868831d`, le commit épinglé par le projet qui utilise ce moteur (`git log --oneline -1`).
- `GltfRiggedMaterialReader.cs:70-84` traduit `alphaMode` en `RiggedMaterialAlphaMode` (`Opaque`, `Mask`, `Blend`, `RiggedModelMaterial.cs:7-12`) ; il ne lit ni les `extras` des matériaux ni d'extension de mélange (`:29-49`, `:187-190`).
- `SkinnedMaterialCoverage.cs:8-101` classe un maillage en `Legacy`, `Opaque`, `Mask` ou `Blend` ; un maillage `Blend` passe par la file transparente (`SkinnedMeshRendererComponent.cs:578-589`, `RiggedModel.cs:521-551`) avec `BlendState.AlphaBlend` et `DepthStencilState.DepthRead` (`SkinnedMeshRendererComponent.cs:690-703`, `RiggedModel.cs:568-600`).
- Le shader `CasaEngine/Content/Shaders/skinEffect.fx` prémultiplie la couleur par l'alpha quand `SkinnedPremultiplyOutput` vaut 1 (`:169`, `:478-481`, `:557`). Le renderer met ce drapeau à 1 seulement si l'état choisi est l'instance `BlendState.AlphaBlend` elle-même (`SkinnedMeshRendererComponent.cs:776-777`, `ReferenceEquals`) ; le dessin immédiat le met à 1 quand `coverage.IsBlend` (`RiggedModel.cs:587`).
- Le dépassement de profondeur (`SkinnedMeshRendererComponent.cs:443-447`) et les projeteurs d'ombre (`:606-610`) ignorent tout maillage `Blend` ; aucun autre chemin de dessin des modèles à squelette ne lit `IsBlend` (relecture du 2026-12-06).
- Un modèle lu par le lecteur glTF porte toujours un `ImportedMaterial` (matériau par défaut si le glTF n'en a pas) : sa couverture n'est jamais `Legacy`, qui exige `imported is null` (`SkinnedMaterialCoverage.cs:69`).
- Les états additif et soustractif existent pour les sprites : `SpriteBlendMode.cs:8-40`, états en cache dans `SpriteRendererComponent.cs:118-138` (`ReverseSubtract`, `One` / `One`, alpha `Add`, `Zero` / `One`).
- Tests existants des lecteurs et du rendu : `CasaEngine.Tests/Animation/GltfRiggedModelReaderTests.cs`, `Graphics/GltfStaticModelReaderTests.cs`, `Rendering/SpriteRendererComponentBlendModeTests.cs`, `Rendering/ViewTransparentQueueTests.cs`, `Editor/GltfModelPreviewRuntimeParityGpuTests.cs`.
- Changements préexistants de l'auteur dans l'arbre de travail : `Projects/PixelUiSample/.casaeditor/` et `Projects/SpriteCutsceneSample/.casaeditor/`, non suivis ; ne jamais les indexer.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | L'auteur demande que le moteur sache dessiner un modèle 3D en mélange soustractif, comme un moteur moderne ; l'additif vient avec, par symétrie avec `SpriteBlendMode`. |
| D2 | Le mode se déclare dans le glTF par les `extras` du matériau : `"extras": { "blend_mode": "additive" }` ou `"subtractive"`, sur un matériau `alphaMode: BLEND`. Sans clé, ou avec `"alpha"`, rien ne change. Une autre valeur fait échouer la lecture du modèle avec un message clair. (ADR-0288.) |
| D3 | Couleur de la source : la sortie du shader prémultipliée par l'alpha, comme pour `BLEND` : `dst' = dst + rgb · a` (additif) ou `dst' = dst − rgb · a` (soustractif, borné à 0). L'alpha de la cible est conservé. |
| D4 | Les maillages additifs et soustractifs passent par la file transparente existante, triés avec les autres, en `DepthRead`. |
| D5 | Périmètre : les modèles à squelette (`GltfRiggedModelReader`, chemins de dessin de `SkinnedMeshRendererComponent` et de `RiggedModel`). Les modèles statiques (`GltfStaticModelReader`) sont hors périmètre. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/mesh-material-blend-modes`**, créée depuis `main` (`1868831d`). Si `main` diffère, s'arrêter et demander la base à l'auteur. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** (`dotnet build CasaEngine.MonoGame.sln`, et `CasaEngine.Editor.MonoGame.sln` si l'éditeur est touché) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, commits, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (états de mélange en cache statique, comme les sprites) ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement nouveau.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, dont les nouveaux.
- Démo : un monde de démonstration montre, sur un fond de couleur connue, un disque soustractif (le fond s'assombrit de la couleur du disque) et un disque additif ; une capture montre les valeurs attendues.

---

## Phase 0 — Format

### ✅ T0.1 — ADR et lecture du mode de mélange

- Objectif : le lecteur glTF à squelette lit `extras.blend_mode` d'un matériau et le porte dans `RiggedModelMaterial`.
- Fichiers : `docs/decisions/0288-a-rigged-material-declares-additive-or-subtractive-blending.md` (nouveau, `Status: Accepted` avec l'approbation de ce plan) et l'index `docs/decisions/README.md` ; `CasaEngine/Framework/Rendering/Models/RiggedModelMaterial.cs` (nouvel enum `RiggedMaterialBlendMode` : `Alpha`, `Additive`, `Subtractive`, et le champ du matériau, `Alpha` par défaut) ; `CasaEngine/Framework/Assets/Animations/GltfRiggedMaterialReader.cs` ; `CasaEngine.Tests/Animation/GltfRiggedModelReaderTests.cs`.
- Étapes :
  1. Écrire l'ADR-0288 (D2, D3, D4, D5, renvoi aux équivalents des moteurs cités dans l'Objectif).
  2. Lire `extras.blend_mode` sur les matériaux `BLEND` ; valeur inconnue, ou clé sur un matériau non `BLEND` : échec de lecture avec un message qui nomme le matériau.
  3. Tests : chaque valeur lue ; absence de clé = `Alpha` ; valeur inconnue et matériau non `BLEND` refusés.
- Validation : build et tests verts.
- Commit : `feat(gltf): read the blend mode of rigged model materials`
- Validation (2026-12-06) : `dotnet build` des deux solutions, 0 erreur, aucun avertissement dans les fichiers touchés ; `GltfRiggedModelReaderTests` 50/50 (dont 11 nouveaux cas : chaque valeur, absence de clé, clé étrangère, matériaux par défaut, valeur inconnue, valeur non texte, clé sur `OPAQUE` et `MASK`). Suite complète : 10 924 à 10 926 sur 10 927 selon le passage ; les échecs (`WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, `EvaluatingTheSegments_AllocatesNothing`, `ASuspendedHistory_RefusesTheEntry_…`) changent d'un passage à l'autre, ne touchent pas le code modifié et passent seuls (88/88) : instabilité de la suite parallèle, préexistante à ce chantier.

## Phase 1 — Rendu

### ✅ T1.1 — États de mélange additif et soustractif des maillages

- Objectif : un maillage `Blend` dont le matériau est `Additive` ou `Subtractive` est dessiné avec l'état correspondant, dans la file transparente.
- Fichiers : `CasaEngine/Framework/Rendering/Models/SkinnedMaterialCoverage.cs`, `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs` (choix de `blendOverride`, `:690-703`), `CasaEngine/Framework/Rendering/Models/RiggedModel.cs` (`DrawImmediateMesh`, `:568-600`), éventuellement un fichier d'états partagés avec les sprites s'il évite une duplication sans toucher à l'API publique des sprites ; tests GPU dans `CasaEngine.Tests/Rendering/`.
- Étapes :
  1. Porter le mode dans la couverture du maillage.
  2. Choisir l'état : `Additive` = `Add`, `One` / `One` ; `Subtractive` = `ReverseSubtract`, `One` / `One` ; alpha `Add`, `Zero` / `One` ; en cache statique.
  3. Les deux chemins de dessin (renderer et dessin immédiat de `RiggedModel`) appliquent le même choix et restaurent l'état.
  4. Prémultiplication (D3) : `SkinnedPremultiplyOutput` vaut 1 pour `Alpha`, `Additive` et `Subtractive` sur les deux chemins. Dans le renderer, la condition `ReferenceEquals(blendOverride, BlendState.AlphaBlend)` (`SkinnedMeshRendererComponent.cs:776-777`) est remplacée par une condition sur le mode du maillage, sans changer le résultat pour les cas existants (surcharges de matériau comprises).
  5. Tests GPU, sur chacun des deux chemins (file transparente du renderer, `DrawTransparent` / `DrawRiggedMesh` ; dessin immédiat de `RiggedModel`) : sur un fond uni de couleur connue, un maillage soustractif puis un additif, de couleur connue et d'alpha strictement entre 0 et 1, donnent par canal `fond − rgb · a` borné à 0 et `fond + rgb · a` borné à 1, à une tolérance d'un pas de quantification ; l'alpha de la cible est inchangé. L'éclairage est fixé pour que la couleur de sortie du shader soit connue (`skinEffect.fx:463-477`), dans le même espace de couleur que les tests GPU existants. Un maillage `Alpha` garde son résultat d'avant.
- Validation : build et tests verts ; le test GPU de parité aperçu / runtime (`GltfModelPreviewRuntimeParityGpuTests`) reste vert.
- Commit : `feat(rendering): draw additive and subtractive rigged meshes`
- Validation (2026-12-06) : `SkinnedMaterialCoverage` porte le mode du matériau source `BLEND` et donne `SourceBlendState` (états additif et soustractif en cache statique, alpha `Add` `Zero`/`One`) ; le renderer et `RiggedModel.DrawImmediateMesh` l'appliquent ; prémultiplication du renderer : `coverage.IsSourceBlend || ReferenceEquals(blendOverride, BlendState.AlphaBlend)`, identique à l'ancienne règle pour tout cas existant. Pas de fichier d'états partagé avec les sprites : leurs états sont privés à `SpriteRendererComponent`, les partager aurait touché ce composant. Tests GPU `SkinnedMeshBlendModeGpuTests` (2 tests, cible 8 bits, fond (204, 38, 128, 64), couleur prémultipliée (0,4 ; 0,2 ; 0,1)) : renderer (liste propre et file de la vue par `DrawTransparent`, deux modes de skinning, matériaux diffus et PBR) et dessin immédiat (deux modes) ; bornes à 1 et à 0 atteintes, alpha de la cible égal à l'octet, cas `Alpha` égal à l'ancien résultat, états du device rendus ; une mutation (soustractif → état additif) les fait échouer. `SceneDepthPrepassGpuTests`, `GltfModelPreviewRuntimeParityGpuTests` et le lecteur restent verts. Build des deux solutions : 0 erreur, aucun avertissement nouveau. Suite complète : 10 928 / 10 929, l'échec (`OpenAlCallbackDeviceLossTests…`) passe seul : instabilité déjà notée en T0.1. Vérificateur indépendant : CONFIRMED ; ses deux remarques P4 (cible HDR flottante non bornée, états statiques liés au premier device, comme les sprites) sont notées dans l'ADR-0288.

## Phase 2 — Démo

### ✅ T2.1 — Démo des modes de mélange des maillages

- Objectif : une démo minimale visible (règle des samples, `AGENTS.md` §6).
- Fichiers : un monde ou une scène de démonstration dans un sample existant qui charge des glTF, ou un nouveau sample minimal si aucun ne convient ; le `.glb` de démo généré par du code de test ou écrit à la main (formes simples, aucune donnée tierce).
- Étapes :
  1. Un plan de couleur connue, un disque soustractif et un disque additif au-dessus.
  2. Une capture de la démo montre les valeurs attendues au centre de chaque disque.
- Validation : la démo se lance ; capture jointe à la note de validation ; 🧪 jusqu'à ce que l'auteur la voie.
- Commit : `feat(samples): show additive and subtractive mesh materials`
- Validation (2026-12-06) : démo « Mesh blend modes » (`CasaEngine.Demos/Demos/MeshBlendModesDemo.cs`), enregistrée en dernier dans `DemosGame.cs` (aucun index existant ne bouge) sous le thème Rendering. Contenu : `Content/SkinnedMesh/blend_discs.gltf` (plan opaque gris, disque rouge soustractif, disque bleu additif, alpha 0,5, `COLOR_0`, buffer en base64, écrit par un script jetable non versionné) et `blend_discs.model`, entrées dans `AssetInfos.json` et `Content.mgcb` ; ambiante blanche seule. Lancée par l'agent (`CASAENGINE_START_DEMO=Mesh blend modes`, `CASAENGINE_CAPTURE_SCREENSHOT_PATH`), capture 1024 × 768 hors dépôt : plan (128, 128, 128), centre du disque soustractif (0, 128, 128), centre du disque additif (128, 128, 255), valeurs attendues exactes. Tests `MeshBlendModesDemoDataTests` (2) : catalogue et copie du contenu, modes, alpha et couleurs lus par le lecteur. Docs : `docs/engine/demos-check-notes.md` (section de la démo), `demos-main-menu.md`, `pbr-rendering.md` (section Transparency). Build des deux solutions : 0 erreur ; suite : 10 930 / 10 931, l'échec (`Sampling_allocates_nothing`) passe seul, même instabilité qu'en T0.1 ; `Tools/check-docs.sh --strict` : 0 violation. 🧪 jusqu'à ce que l'auteur voie la démo. Clos le 2026-12-06 : l'auteur demande la fusion (« Fusionnes et continue les taches »).

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| — | Aucun. (L'ancien O1 sur le pipeline `Legacy` est levé par la lecture de `SkinnedMaterialCoverage.cs:69`, voir « État vérifié ».) | — |

## Hors périmètre

- Les modèles statiques (`GltfStaticModelReader`) : même besoin possible, chantier à part.
- Les modes multiplicatifs ou au quart (`dst + src / 4`) : non demandés.
- Les surcharges de matériau par composant (`materialOverride`) : leur état de mélange reste celui d'aujourd'hui.
