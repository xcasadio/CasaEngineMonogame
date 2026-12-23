# Plan agent IA — Marches d'os sur les os du squelette seulement

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

Plan d'exécution du besoin posé par l'auteur le 2026-12-23 : une marche d'os d'effet (`bone_walks`, [ADR-0358](../decisions/0358-effect-anchors-root-axes-and-bone-walks.md)) sur `bones: "skin"` ne tire que les os du squelette, jamais un nœud qui ne sert qu'à attacher (par exemple un joint d'arme ajouté au squelette pour y fixer une arme). Les options et les points ouverts ci-dessous sont **à faire trancher par l'auteur** : rien n'est codé avant l'approbation du plan.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Le moteur sait qu'un joint de squelette est un **point d'attache déclaré** même quand il est dans la palette de la peau (il porte des sommets pondérés, comme la primitive rigide d'une arme). La valeur `"skin"` de `bones` (marches d'os) ne prend plus que les **os du squelette** : les joints de la palette qui ne sont pas des points d'attache. Les points d'attache restent citables par leur nom partout (`bone`, liste explicite `bones`), et la peau, le rendu et l'animation ne changent pas.

Le chantier livre : la marque dans le glTF (`extras` du nœud) et dans l'asset de squelette séparé, un seul prédicat « os du squelette » utilisé par la marche d'os, la liste des joints de l'éditeur et le dessin des joints, les tests, un sample, la documentation, une ADR, la recette sur captures, une vérification indépendante. Ce qu'il ne livre pas est dans « Hors périmètre ».

## Équivalent moderne

- **Unreal** sépare les os du squelette (`Bones`) des **sockets**, points nommés déclarés sur le Skeleton ou le Skeletal Mesh, attachés à un os, qui ne participent pas à la peau ; on attache une arme à un socket (`AttachToComponent(Parent, Rules, SocketName)`, déjà cité par ADR-0358). La data interface Skeletal Mesh de Niagara expose séparément les os filtrés et les sockets filtrés.
- **Godot 4** distingue les os d'un `Skeleton3D` des `BoneAttachment3D`, nœuds enfants qui suivent un os sans en être un.
- **Unity** n'a pas de socket : un point d'attache est un `Transform` enfant d'un os, hors des `bones` du `SkinnedMeshRenderer`.
- **Choix du plan** : la marque d'un point d'attache est une donnée de l'asset (le nœud glTF, ou le squelette séparé), comme un socket d'Unreal est une donnée du squelette, et non un filtre écrit dans chaque effet ni une règle implicite de hiérarchie. Le jeu ne contourne rien : il écrit `bones: "skin"` et obtient les os du squelette.
- **Écart assumé** : chez Unreal un socket ne porte pas de sommets ; ici un point d'attache déclaré peut rester dans la palette de la peau (une primitive rigide d'arme pondérée sur lui), parce que le fichier source l'y met. Le moteur ne déplace pas la géométrie : il ne fait que classer le joint. La voie la plus proche d'Unreal (l'arme en maillage séparé, entité enfant posée sur un point d'attache, ADR-0334, ADR-0336, ADR-0354) reste ouverte au producteur du fichier ; elle ne relève pas du moteur.
- **Références à revérifier en T0.1 avant de les citer dans l'ADR** (ne pas les citer sans les avoir lues) : spécification glTF 2.0, `skins` et `extras` (<https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html>) ; sockets d'Unreal (<https://dev.epicgames.com/documentation/en-us/unreal-engine/skeletal-mesh-sockets-in-unreal-engine>) ; `BoneAttachment3D` de Godot (<https://docs.godotengine.org/en/stable/classes/class_boneattachment3d.html>) ; propriétés personnalisées exportées en `extras` par Blender (<https://docs.blender.org/manual/en/latest/addons/import_export/scene_gltf2.html>).

## État vérifié du dépôt (2026-12-23)

Worktree `D:/development/repo/CasaEngineMonogame-skin-walk`, branche `chantier/skin-walk-bones` créée depuis `0dbbce38d` (`main` du moteur indiqué par la coordination). Une intégration d'`origin` est en cours ailleurs et déplace les ADR locales vers 0345..0386 : les numéros cités ici sont ceux de `0dbbce38d`, et le numéro de l'ADR de ce plan est **à attribuer**.

- **Candidats `"skin"` aujourd'hui** : `VisualEffectRuntime.TryResolveBoneWalk` prend les joints dont `SkinPaletteIndex >= 0`, triés par palette croissante (`CasaEngine/Framework/Effects/VisualEffectRuntime.cs:1029-1042`) ; une liste `bones` explicite est résolue par nom (`:1043-1054`) ; une liste vide de candidats est refusée (`:1057-1061`).
- **Palette** : le lecteur glTF donne une palette à chaque joint d'une `skin` du fichier, dans l'ordre de parcours de l'arbre (`GltfRiggedModelReader.cs:137-150` collecte les joints et leurs matrices inverses, `BuildNodeRecursive` attribue `BoneShaderFinalTransformIndex`, `:367-375`), après le faux os `DummyBone0` de palette 0 (`:316-325`). `RiggedModel.CreateSkeletonDefinition` copie cet index dans `SkinPaletteIndex`, ou −1 pour un nœud qui n'est pas un joint (`CasaEngine/Framework/Rendering/Models/RiggedModel.cs:940-965`).
- **Point d'attache aujourd'hui** (ADR-0354 D1) : un nœud vide nommé, hors des joints de la `skin`, donc `SkinPaletteIndex == -1` ; test `AttachPointJointTests.TheEmptyNode_IsAJointOutOfTheSkinPalette` (`CasaEngine.Tests/Cutscenes/AttachPointJointTests.cs:43-64`). Un tel nœud est déjà exclu de `"skin"`.
- **Cas du besoin** : un fichier dont la `skin` liste, après les os, un joint racine qui ne sert qu'à porter une arme, avec la primitive de l'arme pondérée rigidement sur ce joint. Ce joint a une palette ≥ 1 : il est candidat de `"skin"` (n + 1 candidats au lieu de n). Rien dans le moteur ne permet aujourd'hui de le distinguer d'un os.
- **Mêmes tests ailleurs** : la liste des joints de l'éditeur classe « os » ou « point » par `SkinPaletteIndex >= 0` (`CasaEngine.EditorServices/Cutscenes/PreviewJointLookup.cs:47`, `PreviewJoint.IsSkinBone`, libellé `(point)`) ; le dessin des joints aussi (`CasaEngine.Editor/Runtime/Overlays/EditorJointOverlayCollector.cs:161` et `:190`) ; la surbrillance des candidats d'une marche dans l'éditeur d'effets passe par `PreviewJoint.IsSkinBone` (`CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs:2578-2604`). La peau, elle, lit `SkinPaletteIndex` pour le rendu et l'animation (`SkinnedMeshRenderPose.cs:532`, `SkinnedMeshAnimationRuntime.cs:698`) : ces deux lectures ne doivent pas changer.
- **Précédent des `extras`** : le lecteur lit déjà des `extras` glTF, `duration_seconds` d'une animation (ADR-0323, `GltfRiggedModelReader.cs:736-765`, valeur invalide : erreur journalisée et modèle refusé) et `blend_mode` d'un matériau (`GltfRiggedMaterialReader.cs:205-230`). Aucun `extras` de nœud n'est lu aujourd'hui (`rg -n "Extras" CasaEngine/Framework`). Que `SharpGLTF.Schema2.Node` expose `Extras` comme `Animation` et `Material` est **à vérifier en T1.1** (même famille de classes, non lu ici).
- **Squelette séparé** : `SkeletonAsset` sérialise `name`, `parent_index`, `local_bind_transform`, `inverse_bind_matrix`, `skin_palette_index` par joint (`CasaEngine/Framework/Assets/Animations/SkeletonAsset.cs:73-98`) ; `AnimationAssetDataConverter` passe de l'un à l'autre (`AnimationAssetDataConverter.cs:10-30` et `:73-90`) ; l'import de l'éditeur crée cet asset depuis le modèle (`CasaEngine.EditorServices/EditorAssetImportService.cs:541`).
- **Type public** : `SkeletonJointDefinition` est un `record struct` positionnel public à cinq champs (`CasaEngine/Framework/Animations/SkeletonJointDefinition.cs`), construit en deux endroits hors tests (`RiggedModel.cs:959`, `AnimationAssetDataConverter.cs:81`) et dans plusieurs tests.
- **Tirages épinglés** : `VisualEffectBoneWalkTests.SkinRanks_OfAGltfModel_AreThePalettesMinusOne` (rang r = palette r + 1 sur `Soldier.glb`) et `AnchorDrawsSample_DrawsTheBonesItsReadmeLists` (49 os, rangs et noms tirés pour les graines 1 et 7) (`CasaEngine.Tests/Effects/VisualEffectBoneWalkTests.cs:325-390`). Ces fichiers n'ont aucun point d'attache dans la palette : ces tests doivent passer sans changement.
- **Samples** : `Projects/SkinnedAnimationSample` contient `AttachPointRig` (généré par `Tools/generate-attach-points-sample.py`, nœud `tip_socket` hors peau) et `Effects/AnchorDraws.vfx` (marche `sparks` sur `Soldier.glb`) ; documentés dans `Projects/SkinnedAnimationSample/README.md`.
- **Documentation** : `docs/engine/visual-effects.md:156` (ligne `bones`), `:376` et `:404` ; `docs/engine/skinned-mesh-animation.md` (lecture glTF, `extras`) ; `docs/editor/world-viewport-joints-and-attach-points.md` (points d'attache).
- Arbre de travail propre à la création du worktree ; aucune modification de l'auteur.

## Options pour reconnaître un point d'attache

| Option | Principe | Pour | Contre |
|---|---|---|---|
| **A (recommandée)** | Marque explicite par joint : `extras.attach_point: true` sur le nœud glTF, champ `attach_point` du joint dans le squelette séparé. Un nœud hors `skin` reste un point d'attache, comme aujourd'hui. | Donnée de l'asset, comme un socket d'Unreal ; écrite par n'importe quel outil qui sait écrire des `extras` (Blender les écrit depuis les propriétés personnalisées, à revérifier) ; additif : un fichier sans la clé ne change pas ; même mécanisme que `duration_seconds` et `blend_mode`. | Une clé propre au moteur dans le glTF. |
| B | Règle de hiérarchie : seuls les joints du sous-arbre de `skin.skeleton`, ou de la racine commune des os, sont des os. | Aucune clé nouvelle. | Implicite et fragile : `skin.skeleton` est facultatif en glTF, un point d'attache sous un os passerait pour un os, un fichier à plusieurs racines changerait de classement sans que l'auteur l'ait voulu ; contraire à la règle « pas de supposition ». |
| C | Joint sans sommet pondéré = point d'attache. | Automatique. | Ne règle pas le besoin : le joint d'arme porte la primitive de l'arme. Changerait aussi le classement de fichiers existants (un os sans poids existe dans des squelettes ordinaires). |
| D | Filtre dans l'effet (`exclude_bones`, ou liste `bones` écrite par modèle). | Aucun changement d'asset de modèle. | Écarté par la décision de l'auteur du 2026-12-23 (le moteur distingue, pas l'effet) ; liste propre à chaque modèle ; le jeu contournerait la feature. |

## Décisions proposées

À approuver par l'auteur ; chacune renvoie au point ouvert qui la porte.

| Réf | Décision proposée |
|---|---|
| D1 | Option A (O1). La clé du nœud glTF est `extras.attach_point` (booléen) et celle du joint du squelette séparé `attach_point` (booléen, écrite seulement quand elle est vraie) (O2). |
| D2 | Un joint est un **point d'attache** s'il n'a pas de palette (`SkinPaletteIndex < 0`, ADR-0354 D1 inchangé) ou s'il est marqué. Un joint est un **os du squelette** sinon. La marque ne change ni la palette, ni la pose, ni la peau, ni l'animation, ni la résolution par nom (`bone`). |
| D3 | `SkeletonJointDefinition` reçoit un sixième champ positionnel facultatif `bool IsDeclaredAttachPoint = false` et deux propriétés calculées `IsAttachPoint` et `IsSkeletonBone` (O3). Changement additif : les appels existants compilent sans changement. |
| D4 | `bones: "skin"` prend les os du squelette (D2), par palette croissante. Le rang reste un rang dans cette liste (ADR-0358) ; « rang r = palette r + 1 » ne vaut plus que jusqu'au premier point d'attache marqué de la palette. Une liste `bones` explicite peut toujours nommer un point d'attache (O4). Aucun os du squelette : refus existant, message mis à jour. |
| D5 | Compatibilité : un fichier sans la clé donne les mêmes candidats, donc les mêmes tirages, pour toute graine ; les tests épinglés de l'état vérifié passent sans changement. Le format `.vfx` ne change pas (pas de version 8 pour ce chantier). Un `SkeletonAsset` sans point marqué garde ses octets. |
| D6 | Valeurs invalides : `extras.attach_point` non booléen est une erreur journalisée avec le chemin du fichier et le nom du nœud, et le modèle est refusé, comme `duration_seconds` (ADR-0323) ; `attach_point: false` sur un nœud hors `skin` est refusé de même (il ne peut pas devenir un os) (O5). |
| D7 | L'éditeur classe avec le même prédicat : liste des joints (`(point)`), dessin des joints (axes au lieu d'un segment d'os), surbrillance des candidats d'une marche `"skin"` (O6). Aucun contrôle d'édition de la marque dans ce chantier (Hors périmètre). |
| D8 | Une nouvelle ADR (« numéro à attribuer ») ; ADR-0358 reçoit une ligne « Amended by » et sa phrase de numérotation renvoie à la nouvelle ADR, ADR-0354 une ligne « Extended by ». |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/skin-walk-bones`**, créée depuis `0dbbce38d`. Ne jamais committer sur `main`. Si `main` a bougé au lancement, demander la base à la coordination.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL) et lue. Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` ; `dotnet build CasaEngine.Editor.MonoGame.sln` pour T3) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite. **Disque D: presque plein** : vérifier la place libre avant un build, nettoyer seulement ses propres `bin/` et `obj/` de ce worktree, jamais ceux d'un autre ; si la place manque, ⚠️ Blocked et demander.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- **Dépôt public** : aucun fichier, commit, test, sample ni ADR ne nomme un jeu, une décompilation ou un projet de jeu particulier. Le cas d'usage s'écrit « a weapon joint added to the skin for attachment ». Avant chaque commit : `git show HEAD | grep -niE '<motif du coordinateur>'` sans résultat.
- **Pas d'entrée synthétique** : aucune recette ni capture par clic ou touche simulés (`SendInput`) ; l'éditeur se pilote par le contrôle à distance (`casa-editor`, ADR-0092) et se capture par sa commande de capture ou par fenêtre.
- **Durées** : toute durée de sample ou de test est écrite en secondes.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (la marque est lue au chargement, le prédicat est un champ) ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, pas de nouvel avertissement.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent ; `VisualEffectBoneWalkTests`, `AttachPointJointTests`, `AttachPointSampleDataTests`, `AuthoringAssetJsonSerializerTests` sans changement de leurs attendus.
- `bash Tools/check-docs.sh --strict` sans erreur.
- Smoke : le sample de T4 dans l'éditeur, aperçu de l'effet sur son rig, la surbrillance des candidats n'inclut pas le joint marqué et le joint est listé `(point)` ; en jeu, aucune étincelle ne se pose sur le joint marqué sur les graines testées.

---

## Phase 0 — Décision

### ⏳ T0.1 — ADR « os du squelette et points d'attache déclarés »

- Objectif : enregistrer D1 à D8 tels qu'approuvés, avec les références modernes lues et citées.
- Fichiers : `docs/decisions/<numéro à attribuer>-declared-attach-points-are-not-skeleton-bones.md` (titre indicatif), `docs/decisions/README.md` ; `docs/decisions/0358-effect-anchors-root-axes-and-bone-walks.md` et `docs/decisions/0354-editor-shows-and-lists-model-joints.md` (une ligne de renvoi chacune, au numéro de `main` au moment de l'exécution).
- Étapes :
  1. Demander à la coordination le numéro de l'ADR (intégration d'`origin` en cours) ; à défaut, `Status: Proposed` et numéro laissé « à attribuer » dans le nom et le texte, et la tâche reste 🧪.
  2. Lire les quatre références de « Équivalent moderne » ; ne citer que celles lues ; écrire l'écart assumé.
  3. Écrire Context, Decision (D1 à D8), Consequences (compatibilité des tirages, nouveau rang après un point marqué, clé glTF propre au moteur).
- Validation : `bash Tools/check-docs.sh --strict` ; relecture D-23.
- Commit : `docs(adr): declared attach points are not skeleton bones`

---

## Phase 1 — Lecture et modèle de données

### ⏳ T1.1 — Marque dans le squelette en mémoire et dans le lecteur glTF

- Objectif : un joint marqué `extras.attach_point: true` sort du lecteur avec `IsDeclaredAttachPoint`, sans autre changement.
- Fichiers : `CasaEngine/Framework/Animations/SkeletonJointDefinition.cs`, `CasaEngine/Framework/Rendering/Models/RiggedModel.cs` (champ du nœud et `CreateSkeletonDefinition`), `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs`, tests `CasaEngine.Tests/Animation/GltfAttachPointMarkTests.cs` (nouveau).
- Étapes :
  1. Vérifier que `SharpGLTF.Schema2.Node` expose `Extras` (sinon ⚠️ Blocked, question en O7).
  2. Ajouter `IsDeclaredAttachPoint` (dernier paramètre, défaut `false`) et les propriétés `IsAttachPoint => SkinPaletteIndex < 0 || IsDeclaredAttachPoint`, `IsSkeletonBone => !IsAttachPoint`, avec une doc XML courte.
  3. Lire la clé dans `BuildNodeRecursive` sur le modèle de `TryReadAnimationDuration` : absente → `false` ; booléen → sa valeur ; autre → erreur et modèle refusé (D6) ; `false` sur un nœud hors `skin` → erreur et modèle refusé (D6, selon O5).
  4. Tests : joint de palette marqué → `IsAttachPoint`, palette inchangée, `TryGetJointIndex` le trouve, la peau rend les mêmes matrices de palette qu'un fichier identique sans la clé ; valeur non booléenne → `LoadAsset` rend `null` ; fichier sans clé → mêmes `SkeletonJointDefinition` qu'avant (comparaison champ par champ sur `Soldier.glb` et le rig des points d'attache).
- Validation : build `CasaEngine.MonoGame.sln` ; `dotnet test` filtré sur les nouveaux tests, puis suite complète.
- Commit : `feat(animation): read declared attach points from glTF node extras`

### ⏳ T1.2 — Marque dans l'asset de squelette séparé

- Objectif : le squelette séparé garde la marque à l'import et la relit ; un squelette sans marque garde ses octets.
- Fichiers : `CasaEngine/Framework/Assets/Animations/SkeletonAsset.cs` (`SkeletonJointAsset.IsDeclaredAttachPoint`, `SaveJoint` écrit `attach_point: true` seulement si vrai, `LoadJoint` lit l'absence comme `false`, valeur non booléenne refusée avec contexte), `CasaEngine/Framework/Assets/Animations/AnimationAssetDataConverter.cs` (deux sens), tests dans `CasaEngine.Tests/Animation/AuthoringAssetJsonSerializerTests.cs`.
- Étapes :
  1. Ajouter le champ et sa sérialisation additive.
  2. Passer la marque dans `CreateSkeletonAsset` et `CreateSkeletonDefinition`.
  3. Tests : aller-retour avec et sans marque ; JSON d'un squelette sans marque identique à l'octet près à celui d'avant ; `attach_point: "yes"` refusé avec le nom du joint.
- Validation : build ; `dotnet test`.
- Commit : `feat(animation): keep declared attach points in skeleton assets`

---

## Phase 2 — Marches d'os

### ⏳ T2.1 — `"skin"` ne prend que les os du squelette

- Objectif : D4 et D5 dans le runtime.
- Fichiers : `CasaEngine/Framework/Effects/VisualEffectRuntime.cs` (filtre `IsSkeletonBone` au lieu de `SkinPaletteIndex >= 0`, message « has no skeleton bone to draw »), `CasaEngine.Tests/Effects/VisualEffectBoneWalkTests.cs` (nouveaux cas).
- Étapes :
  1. Remplacer le test du filtre ; garder le tri par palette ; ne rien changer à la liste explicite.
  2. Tests : un rig dont la palette a un joint marqué en dernier → n candidats, jamais le joint marqué, rangs 0 à n − 1 égaux aux rangs d'avant pour les mêmes os ; un joint marqué au milieu de la palette → les rangs suivants décalés d'un, épinglé ; liste explicite qui nomme le joint marqué → tirable ; tous les joints de palette marqués → refus au départ de l'effet avec le message ; tirages épinglés existants inchangés (pas de modification de leurs attendus).
  3. Vérifier qu'aucun chemin chaud n'alloue (le filtre est au départ de l'effet, comme aujourd'hui).
- Validation : build ; `dotnet test` complet.
- Commit : `feat(effects): bone walks over the skin take skeleton bones only`

---

## Phase 3 — Éditeur

### ⏳ T3.1 — Un seul prédicat dans l'éditeur

- Objectif : D7 ; le joint marqué apparaît comme un point partout où l'éditeur classe les joints.
- Fichiers : `CasaEngine.EditorServices/Cutscenes/PreviewJointLookup.cs` (`IsSkinBone` = `IsSkeletonBone`), `CasaEngine.Editor/Runtime/Overlays/EditorJointOverlayCollector.cs` (`:161`, `:190`), tests de `PreviewJointLookup` et de l'overlay s'ils existent (sinon un test dans `CasaEngine.Tests/Editor/`).
- Étapes :
  1. Remplacer les trois tests `SkinPaletteIndex >= 0` par le prédicat.
  2. Vérifier que `VisualEffectAssetInspectorPanel.AddBoneWalkCandidates` suit sans changement (il lit `PreviewJoint.IsSkinBone`).
  3. Tests : le joint marqué est listé `(point)`, compté dans les points de l'overlay et pas dans les os ; un rig sans marque garde ses listes et comptes.
- Validation : build `CasaEngine.Editor.MonoGame.sln` ; `dotnet test`.
- Commit : `feat(editor): list and draw declared attach points as points`

---

## Phase 4 — Sample, documentation, recette, vérification

### ⏳ T4.1 — Sample

- Objectif : un rig dont la peau contient un joint d'accessoire marqué, et un effet qui marche sur `"skin"`.
- Fichiers : `Tools/generate-skin-walk-sample.py` (nouveau, sur le modèle de `generate-attach-points-sample.py`, identifiants dérivés des chemins), `Projects/SkinnedAnimationSample/Models/SkinWalk/…` (rig glTF : une colonne de trois os et un joint racine `prop` dans la `skin`, avec une boîte pondérée rigidement sur lui et `extras.attach_point: true`), son `.model`, son `.entity` de prévisualisation, `Effects/SkinWalkSparks.vfx` (marche `uniform` sur `"skin"`, trois éléments de `PreviewSparks` à 0, 0,4 et 0,8 s), `AssetInfos.json`, `Projects/SkinnedAnimationSample/README.md`, test `CasaEngine.Tests/Scene/SkinWalkSampleDataTests.cs` (nouveau : le rig charge, `prop` est un point de palette, l'effet valide, ses tirages pour deux graines épinglées ne citent jamais `prop`).
- Étapes : écrire le script, le lancer, committer ses sorties, documenter le scénario et la commande de régénération.
- Validation : build ; `dotnet test` ; lancement du sample dans l'éditeur et en jeu une fois (captures en T4.3).
- Commit : `feat(samples): skin walk sample with a declared attach point`

### ⏳ T4.2 — Documentation

- Objectif : documenter la clé, le prédicat et le nouveau sens de `"skin"`.
- Fichiers : `docs/engine/visual-effects.md` (ligne `bones` `:156`, `:376`, `:404`), `docs/engine/skinned-mesh-animation.md` (section des `extras` glTF lus : ajouter `attach_point` des nœuds), `docs/editor/world-viewport-joints-and-attach-points.md` (point d'attache déclaré dans la peau), en-têtes `Verified against` mis à jour.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(engine): declared attach points and skeleton bone walks`

### ⏳ T4.3 — Recette sur captures

- Objectif : montrer à l'auteur que les tirages ne prennent pas le joint marqué.
- Étapes :
  1. Lancer l'éditeur avec `--remote`, ouvrir `SkinWalkSparks.vfx` par le contrôle à distance, choisir le rig du sample comme entité de prévisualisation, capturer la vue (surbrillance des candidats, joint `prop` listé `(point)`).
  2. Jouer l'effet pour deux graines, capturer aux instants 0,1, 0,5 et 0,9 s ; joindre le journal des os tirés (`TryGetDrawnBone`, test de T4.1).
  3. Capturer `AnchorDraws.vfx` sur `Soldier.glb` avant et après le chantier aux mêmes instants : images identiques attendues (fichier sans marque).
  4. Ranger les captures hors dépôt et donner leur chemin à la coordination ; la tâche reste 🧪 jusqu'à la réponse de l'auteur.
- Validation : captures par fenêtre ou commande de capture, jamais par entrée synthétique.
- Commit : `docs(tasks): skin walk bones recipe captures` (mise à jour du plan seulement)

### ⏳ T4.4 — Vérification indépendante

- Objectif : une revue par un vérificateur qui n'a pas écrit le code, sur le diff complet de la branche.
- Étapes : la coordination lance le vérificateur (modèle opus) avec ce plan et le diff ; points à vérifier : compatibilité des tirages sans marque, aucun changement de palette ni de peau, refus des valeurs invalides, sérialisation additive, prédicat unique, D-23, pas d'allocation nouvelle par pas.
- Validation : rapport CONFIRMED ou réserves appliquées.
- Commit : `docs(tasks): record skin walk bones verification`

---

## Points ouverts

À trancher par l'auteur avant l'approbation ; chaque point porte une recommandation.

| Réf | Sujet | Recommandation | Tâche concernée |
|---|---|---|---|
| O1 | Comment le moteur reconnaît un point d'attache qui est dans la palette : marque explicite (A), hiérarchie (B), absence de poids (C), filtre dans l'effet (D). | **A** : donnée de l'asset comme un socket d'Unreal, additive, seule à couvrir le joint d'arme pondéré sans supposition. | T0.1, T1.1 |
| O2 | Nom et forme de la clé : `extras.attach_point` (booléen) sur le nœud, `attach_point` dans le squelette séparé ; ou une chaîne de rôle (`extras.joint_role: "attach_point"`) ouverte à d'autres rôles. | **Booléen `attach_point`** : un seul besoin, même style `snake_case` que `duration_seconds` et `blend_mode` ; un rôle plus riche se fera s'il apparaît. | T1.1, T1.2 |
| O3 | API : sixième champ positionnel de `SkeletonJointDefinition` (additif, mais la signature du constructeur change pour un appelant binaire) ou table à part dans `SkeletonDefinition`. | **Champ positionnel facultatif** : les deux constructions du moteur et les tests compilent sans changement, la donnée reste avec le joint ; signaler la rupture binaire dans le rapport. | T1.1 |
| O4 | Une liste `bones` explicite peut-elle nommer un point d'attache ? | **Oui** : une liste est un choix de l'auteur de l'effet, comme les sockets filtrés de Niagara ; seule la valeur `"skin"` filtre. | T2.1 |
| O5 | `attach_point: false` sur un nœud hors `skin`, et valeur non booléenne. | **Refus du modèle avec un message** dans les deux cas, comme `duration_seconds` : une marque qui ne peut pas être tenue est une erreur d'asset. | T1.1 |
| O6 | L'éditeur montre-t-il le joint marqué comme un point (liste, dessin, surbrillance des candidats) ? | **Oui** : un seul prédicat, sinon l'aperçu surligne un candidat que le runtime ne tire pas. | T3.1 |
| O7 | Si `SharpGLTF.Schema2.Node` n'expose pas `Extras` dans la version utilisée. | **⚠️ Blocked et question** : ne pas lire le JSON brut à côté de SharpGLTF sans accord. | T1.1 |
| O8 | Sample : nouveau rig et nouveau script, ou ajout d'un joint marqué au rig `AttachPointRig` existant. | **Nouveau rig et nouveau script** : `AttachPointRig`, ses tests et son README restent identiques. | T4.1 |
| O9 | Numéro de l'ADR pendant l'intégration d'`origin` (ADR locales déplacées vers 0345..0386). | **Le demander à la coordination en T0.1** ; à défaut, « à attribuer » et T0.1 en 🧪. | T0.1 |

## Hors périmètre

- Un contrôle de l'éditeur pour poser ou retirer la marque d'un joint : la marque vient du fichier source ou du JSON du squelette séparé. À proposer dans un plan d'éditeur de squelette s'il est demandé.
- Des sockets au sens d'Unreal déclarés sur le modèle sans nœud dans le fichier (position et rotation éditées dans l'asset du modèle).
- Le déplacement de la géométrie d'un point d'attache hors de la peau (maillage séparé posé sur le point) : affaire du producteur du fichier.
- Un changement du format `.vfx`, des lois de marche (`uniform`, `walk`), de la graine ou de l'ordre des tirages (ADR-0358).
- Le classement des joints pour d'autres usages (reciblage, masques d'animation) : ils lisent `SkinPaletteIndex` et ne changent pas.
