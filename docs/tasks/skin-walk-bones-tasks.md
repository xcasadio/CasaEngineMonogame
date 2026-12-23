# Plan agent IA — Marches d'os sur les os du squelette seulement

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

Plan d'exécution du besoin posé par l'auteur le 2026-12-23 : une marche d'os d'effet (`bone_walks`, ADR-0385, ex-0358) sur `bones: "skin"` ne tire que les os du squelette, jamais un nœud qui ne sert qu'à attacher (par exemple un joint d'arme ajouté au squelette pour y fixer une arme). Révision 1 du 2026-12-23 : les réserves R1 à R9 de la vérification du plan (SKIN-WALK-BONES-PV, APPROVE WITH RESERVATIONS) sont appliquées. **Approuvé le 2026-12-23 par la coordination** sur le plan au commit `cab433452`, après la vérification du plan (APPROVE WITH RESERVATIONS, R1 à R9 appliquées), avec O2, O4, O5 (option a), O6 et O8 à leur recommandation. **Feu vert de l'auteur le 2026-12-23**, transmis par la coordination : « lance les deux en parallele ». L'exécution va de T0.0 à la recette (T4.3), puis s'arrête.

Les ADR sont citées en texte, sans lien, et avec leurs numéros de `main` `932d703f9` : la branche part de `0dbbce38d`, où elles portent d'anciens numéros, jusqu'à la fusion de T0.0. Les liens se posent dans les documents écrits après T0.0.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Le moteur sait qu'un joint de squelette est un **point d'attache déclaré** même quand il est dans la palette de la peau (il porte des sommets pondérés, comme la primitive rigide d'une arme). La valeur `"skin"` de `bones` (marches d'os) ne prend plus que les **os du squelette** : les joints de la palette qui ne sont pas des points d'attache. Les points d'attache restent citables par leur nom partout (`bone`, liste explicite `bones`). La peau, le rendu et l'animation ne changent pas.

Le chantier livre :
- la marque dans le glTF (`extras` du nœud) et dans l'asset de squelette séparé (`.skeleton`) ;
- un seul prédicat « os du squelette », utilisé par la marche d'os, la liste des joints de l'éditeur et le dessin des joints ;
- les tests, un sample, la documentation, l'ADR-0395, la recette sur captures et une vérification indépendante.

Ce qu'il ne livre pas est dans « Hors périmètre ».

## Équivalent moderne

- **Unreal** sépare les os du squelette (`Bones`) des **sockets**. Un socket est un point nommé, déclaré sur le Skeleton ou le Skeletal Mesh et attaché à un os, qui ne participe pas à la peau. On attache une arme à un socket (`AttachToComponent(Parent, Rules, SocketName)`, déjà cité par ADR-0385). La data interface Skeletal Mesh de Niagara expose à part les os filtrés et les sockets filtrés.
- **Godot 4** distingue les os d'un `Skeleton3D` des `BoneAttachment3D`, nœuds enfants qui suivent un os sans en être un.
- **Unity** n'a pas de socket : un point d'attache est un `Transform` enfant d'un os, hors des `bones` du `SkinnedMeshRenderer`.
- **Choix du plan** : la marque d'un point d'attache est une donnée de l'asset (le nœud glTF, ou le squelette séparé), comme un socket d'Unreal est une donnée du squelette. Ce n'est ni un filtre écrit dans chaque effet, ni une règle implicite de hiérarchie. Le jeu ne contourne rien : il écrit `bones: "skin"` et obtient les os du squelette.
- **Écart assumé** : chez Unreal, un socket ne porte pas de sommets. Ici, un point d'attache déclaré peut rester dans la palette de la peau (une primitive rigide d'arme pondérée sur lui), parce que le fichier source l'y met. Le moteur ne déplace pas la géométrie : il classe seulement le joint. La voie la plus proche d'Unreal reste ouverte au producteur du fichier : l'arme en maillage séparé, entité enfant posée sur un point d'attache (ADR-0361, ADR-0363, ADR-0381). Elle ne relève pas du moteur.
- **Références à revérifier en T0.1 avant de les citer dans l'ADR** (ne pas les citer sans les avoir lues) :
  - spécification glTF 2.0, `skins` et `extras` : <https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html> ;
  - sockets d'Unreal : <https://dev.epicgames.com/documentation/en-us/unreal-engine/skeletal-mesh-sockets-in-unreal-engine> ;
  - `BoneAttachment3D` de Godot : <https://docs.godotengine.org/en/stable/classes/class_boneattachment3d.html> ;
  - propriétés personnalisées exportées en `extras` par Blender : <https://docs.blender.org/manual/en/latest/addons/import_export/scene_gltf2.html>.
- **À vérifier aussi en T0.1, sans les citer d'ici là** : le filtrage d'os de Niagara par les régions d'échantillonnage déclarées sur le Skeletal Mesh (également une donnée de l'asset), et le drapeau « Deform » des os de Blender (précédent voisin).

## État vérifié du dépôt (2026-12-23)

Worktree `D:/development/repo/CasaEngineMonogame-skin-walk`, branche `chantier/skin-walk-bones` créée depuis `0dbbce38d`. Le `main` local du moteur est maintenant `932d703f9` (fusion de `977287a20` et du travail sur les ancres et le HDR). T0.0 le fusionne avant tout code. Les numéros de ligne ci-dessous sont ceux de `932d703f9` (`git show 932d703f9:<chemin>`), sauf mention.

- **Candidats `"skin"` aujourd'hui** : `VisualEffectRuntime.TryResolveBoneWalk` (`CasaEngine/Framework/Effects/VisualEffectRuntime.cs:999`) :
  - prend les joints dont `SkinPaletteIndex >= 0` (`:1047`), triés par palette croissante (`:1053`) ;
  - résout par nom une liste `bones` explicite (branche `else` de `:1042`) ;
  - refuse une liste vide de candidats (« has no skin bone to draw », `:1071`).
- **Palette** : le lecteur glTF donne une palette à chaque joint d'une `skin` du fichier, dans l'ordre de parcours de l'arbre.
  - Il collecte les joints et leurs matrices inverses (`GltfRiggedModelReader.cs:139-150`).
  - `BuildNodeRecursive` attribue `BoneShaderFinalTransformIndex` (`:367-375`), après le faux os `DummyBone0` de palette 0 (`:316-325`).
  - `DummyBone0` n'entre que dans `FlatListToBoneNodes` : ce n'est pas un joint du squelette.
  - `RiggedModel.BuildSkeletonDefinition` (privée, `CasaEngine/Framework/Rendering/Models/RiggedModel.cs:938`) copie cet index dans `SkinPaletteIndex`, ou −1 pour un nœud qui n'est pas un joint.
- **Point d'attache aujourd'hui** (ADR-0381, ex-0354) :
  - D1 : « An attach point is an empty named node of the glTF, child of a bone; it is cited by the existing `bone` key. No format changes; no key is added or renamed. »
  - D5 : « A joint is a **bone** when `SkinPaletteIndex >= 0`, a **point** otherwise. »
  - « Alternatives considered » : « Attach points declared outside the glTF (in the `.model` or a new asset), or a new `socket` key: a format change the author refused. »
  - ADR-0385 (ligne 11) donne la même règle (« a joint is a skin bone when its `SkinPaletteIndex` is 0 or more, an attach point otherwise »).
  - Test `AttachPointJointTests.TheEmptyNode_IsAJointOutOfTheSkinPalette` (`CasaEngine.Tests/Cutscenes/AttachPointJointTests.cs:45`).
  - Un nœud vide hors `skin` est donc déjà exclu de `"skin"`.
- **Cas du besoin** : un fichier dont la `skin` liste, après les os, un joint racine qui ne sert qu'à porter une arme, avec la primitive de l'arme pondérée rigidement sur ce joint. Ce joint a une palette ≥ 1 : il est candidat de `"skin"` (n + 1 candidats au lieu de n). Rien dans le moteur ne permet aujourd'hui de le distinguer d'un os.
- **Mêmes tests ailleurs** :
  - la liste des joints de l'éditeur classe « os » ou « point » par `SkinPaletteIndex >= 0` (`CasaEngine.EditorServices/Cutscenes/PreviewJointLookup.cs:47`, `PreviewJoint.IsSkinBone`, libellé `(point)`) ;
  - le dessin des joints aussi (`CasaEngine.Editor/Runtime/Overlays/EditorJointOverlayCollector.cs:161` et `:190`) ;
  - la surbrillance des candidats d'une marche passe par `PreviewJoint.IsSkinBone` (`VisualEffectAssetInspectorPanel.AddBoneWalkCandidates`, `CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs:2646-2667`) ;
  - la clé de cache de la liste des joints des cutscenes aussi (`CasaEngine.Editor/Controls/CutsceneDetailsPanel.cs:295`, `|b` ou `|p`) ;
  - la peau, elle, lit `SkinPaletteIndex` pour le rendu et l'animation (`SkinnedMeshRenderPose.cs:532`, `SkinnedMeshAnimationRuntime.cs:698`), seuls autres lecteurs hors tests. Ces deux lectures ne doivent pas changer.
- **Précédent des `extras`** : le lecteur lit déjà des `extras` glTF.
  - `duration_seconds` d'une animation (ADR-0350, ex-0323, `GltfRiggedModelReader.cs:736-765`) ; une valeur invalide est une erreur journalisée et le modèle est refusé.
  - `blend_mode` d'un matériau (`GltfRiggedMaterialReader.cs:205-230`).
  - Aucun `extras` de nœud n'est lu aujourd'hui.
  - `SharpGLTF.Schema2.Node` expose `Extras` (`System.Text.Json.Nodes.JsonNode`, lecture et écriture, par `LogicalChildOfRoot` → `ExtraProperties`), vérifié par la vérification du plan sur SharpGLTF.Core 1.0.6 (`Directory.Packages.props:24`). C'est le type que lit `TryReadAnimationDuration`.
- **Squelette séparé** :
  - `SkeletonAsset` sérialise par joint `name`, `parent_index`, `local_bind_transform`, `inverse_bind_matrix` et `skin_palette_index` (`CasaEngine/Framework/Assets/Animations/SkeletonAsset.cs:73-98`), lus par `?.Value<T>()`. L'asset n'a pas de champ de version, et `Load` est un `void` sans canal d'erreur (un mauvais type lève l'exception de Newtonsoft).
  - `AnimationAssetDataConverter` passe de l'un à l'autre (`CreateSkeletonAsset`, `AnimationAssetDataConverter.cs:10-30` ; `CreateSkeletonDefinition`, `:73-90`).
  - L'import de l'éditeur crée cet asset depuis le modèle (`CasaEngine.EditorServices/EditorAssetImportService.cs:542`).
  - **Au runtime, le squelette séparé remplace celui du modèle** (`SkinnedMesh.ApplySeparatedAnimationAssets`, `SkinnedMesh.cs:115`, puis `RiggedModel.OverrideRuntimeAnimationAssets`, `RiggedModel.cs:816-830`). Cette méthode refuse un nombre de joints ou un nom différent par `InvalidOperationException`, et ne compare rien d'autre.
- **Type public** : `SkeletonJointDefinition` est un `record struct` positionnel public à cinq champs (`CasaEngine/Framework/Animations/SkeletonJointDefinition.cs`, `SkinPaletteIndex = -1` par défaut). Il est construit en deux endroits hors tests (`RiggedModel.cs:959`, `AnimationAssetDataConverter.cs:81`) et environ 60 fois dans les tests.
- **Tirages épinglés** : ces fichiers n'ont aucun point d'attache dans la palette, donc ces tests doivent passer sans changement (`CasaEngine.Tests/Effects/VisualEffectBoneWalkTests.cs`) :
  - `SkinRanks_OfAGltfModel_AreThePalettesMinusOne` (`:327`, rang r = palette r + 1 sur `Soldier.glb`) ;
  - `AnchorDrawsSample_DrawsTheBonesItsReadmeLists` (`:363`, 49 os, rangs et noms tirés pour les graines 1 et 7).
- **Tests de l'éditeur existants** : `CasaEngine.Tests/EditorServices/PreviewJointLookupTests.cs`, `CasaEngine.Tests/Editor/JointOverlayTests.cs`, `CasaEngine.Tests/Editor/CutsceneDetailsPanelTests.cs`.
- **Samples** : `Projects/SkinnedAnimationSample`, documentés dans `Projects/SkinnedAnimationSample/README.md` :
  - `AttachPointRig`, généré par `Tools/generate-attach-points-sample.py`, avec le nœud `tip_socket` hors peau ;
  - `Effects/AnchorDraws.vfx`, marche `sparks` sur `Soldier.glb`.
- **Documentation** :
  - `docs/engine/visual-effects.md` : `:167` (ligne `bones`), `:169` (le rang écrit en fonction de la palette), `:401` et `:431` ;
  - `docs/engine/skinned-mesh-animation.md` (lecture glTF, `extras`) ;
  - `docs/editor/world-viewport-joints-and-attach-points.md` (points d'attache).
- **Contrôle des docs** : `Tools/check-docs.sh --strict` ne termine pas en 30 minutes sur ce poste (deux essais le 2026-12-23). On utilise le portage Python des autres chantiers moteur (règles d'exécution). Sur ce worktree à `0cf2d4d9f`, il relève 7 `BROKEN-LINK` de `docs/tasks/inspector-undo-tasks.md` vers `../../MGUI/…`. Ces violations existaient avant ce chantier et n'ont pas de rapport avec lui (sous-module MGUI non extrait dans ce worktree).
- Arbre de travail propre ; aucune modification de l'auteur.

## Options pour reconnaître un point d'attache

| Option | Principe | Pour | Contre |
|---|---|---|---|
| **A (retenue, D1)** | Marque explicite par joint : `extras.attach_point: true` sur le nœud glTF, champ `attach_point` du joint dans le `.skeleton`. Un nœud hors `skin` reste un point d'attache, comme aujourd'hui. | Donnée de l'asset, comme un socket d'Unreal. Écrite par n'importe quel outil qui sait écrire des `extras` (Blender les écrit depuis les propriétés personnalisées, à revérifier). Additive : un fichier sans la clé ne change pas. Même mécanisme que `duration_seconds` et `blend_mode`. | Une clé propre au moteur dans le glTF et le `.skeleton`, que l'auteur avait refusée dans ADR-0381 ; il lève ce refus (D0). |
| B | Règle de hiérarchie : seuls les joints du sous-arbre de `skin.skeleton`, ou de la racine commune des os, sont des os. | Aucune clé nouvelle. | Implicite et fragile. `skin.skeleton` est facultatif en glTF. Un point d'attache sous un os passerait pour un os. Un fichier à plusieurs racines changerait de classement sans que l'auteur l'ait voulu. Contraire à la règle « pas de supposition ». |
| C | Joint sans sommet pondéré = point d'attache. | Automatique. | Ne règle pas le besoin : le joint d'arme porte la primitive de l'arme. Changerait aussi le classement de fichiers existants (un os sans poids existe dans des squelettes ordinaires). |
| D | Filtre dans l'effet (`exclude_bones`, ou liste `bones` écrite pour chaque modèle). | Aucun changement d'asset de modèle. | Écarté par la décision de l'auteur du 2026-12-23 : c'est le moteur qui distingue, pas l'effet. La liste serait propre à chaque modèle, et le jeu contournerait la feature. |

## Décisions

Toutes les décisions sont tranchées : D0 par la réponse de l'auteur du 2026-12-23, D3 et D6 par la coordination (R4, R8), les autres par l'approbation du plan par la coordination le 2026-12-23, au point ouvert qui les porte. Ce plan les applique, il ne les rediscute pas.

| Réf | Décision | État |
|---|---|---|
| D0 | **L'auteur lève le refus écrit dans ADR-0381.** Ce refus porte sur « a new `socket` key », c'est-à-dire un point d'attache déclaré hors de la forme du nœud vide, et D1 y ajoute « No format changes; no key is added or renamed ». L'auteur le lève pour une clé déclarée `attach_point`, dans les `extras` du nœud glTF et dans le `.skeleton`. Réponse de l'auteur du 2026-12-23, mot pour mot : « Lever le refus ». ADR-0381 (D1 et D5) et ADR-0385 (sa règle du skin bone, ligne 11) reçoivent « Amended by ADR-0395 ». | Tranchée (auteur, 2026-12-23) |
| D1 | Option A. La clé du nœud glTF est `extras.attach_point` (booléen). Celle du joint du `.skeleton` est `attach_point` (booléen), écrite seulement quand elle est vraie (O2). | Tranchée (D0 ; nom par O2, approbation du 2026-12-23) |
| D2 | Un joint est un **point d'attache** s'il n'a pas de palette (`SkinPaletteIndex < 0`, règle d'ADR-0381) ou s'il est marqué. Sinon, c'est un **os du squelette**. La marque ne change ni la palette, ni la pose, ni la peau, ni l'animation, ni la résolution par nom (`bone`). | Tranchée (approbation du 2026-12-23) |
| D3 | `SkeletonJointDefinition` reçoit une **propriété non positionnelle** `public bool IsDeclaredAttachPoint { get; init; }` (défaut `false`), et deux propriétés calculées : `IsAttachPoint => SkinPaletteIndex < 0 \|\| IsDeclaredAttachPoint` et `IsSkeletonBone => !IsAttachPoint`. Le constructeur positionnel à cinq paramètres et `Deconstruct` ne changent pas : aucune rupture de source ni binaire, et la DLL de jeu n'a pas à être recompilée. L'égalité du `record struct` inclut la propriété. Les constructions qui marquent un joint écrivent `new SkeletonJointDefinition(…) { IsDeclaredAttachPoint = … }`. | Tranchée (coordination, R4) |
| D4 | `bones: "skin"` prend les os du squelette (D2), par palette croissante. Le rang reste un rang dans cette liste (ADR-0385). « Rang r = palette r + 1 » ne vaut plus que jusqu'au premier point d'attache marqué de la palette. Une liste `bones` explicite peut toujours nommer un point d'attache (O4). Si aucun os du squelette ne reste, le refus existant s'applique, avec un message mis à jour. | Tranchée (approbation du 2026-12-23) |
| D5 | Compatibilité : un fichier sans la clé donne les mêmes candidats, donc les mêmes tirages, pour toute graine. Les tests épinglés de l'état vérifié passent sans changement. Le format `.vfx` ne change pas (pas de nouvelle version pour ce chantier). Un `.skeleton` sans point marqué garde ses octets. Limite écrite dans l'ADR : un moteur plus ancien ignore la clé et prend le joint marqué pour un os. | Tranchée (approbation du 2026-12-23) |
| D6 | Valeurs : `extras.attach_point` non booléen est une erreur journalisée avec le chemin du fichier et le nom du nœud, et le modèle est refusé, comme `duration_seconds` (ADR-0350). `attach_point: false` sur un nœud hors `skin` est **accepté sans effet** : `false` veut dire « pas de déclaration », et le nœud reste un point par son absence de palette. Dans le `.skeleton`, une valeur non booléenne lève une `InvalidDataException` qui nomme l'asset et le joint (T1.2). | Tranchée (coordination, R8) |
| D7 | Cohérence entre le modèle et le `.skeleton` : au runtime, le `.skeleton` remplace le squelette du modèle (`OverrideRuntimeAnimationAssets`). Un `.skeleton` dont la marque d'un joint diffère de celle du joint de même nom du modèle est **refusé**, comme un nom différent : `InvalidOperationException` avec le nom du joint et les deux valeurs (O5). Le refus vaut dans les deux sens : marque absente du `.skeleton`, ou présente dans le seul `.skeleton`. Sinon, un `.skeleton` importé avant que la marque n'arrive dans le glTF ferait tirer le joint d'arme sans rien dire. | Tranchée (O5, approbation du 2026-12-23) |
| D8 | L'éditeur classe avec le même prédicat : liste des joints (`(point)`), clé de cache de `CutsceneDetailsPanel`, dessin des joints (axes au lieu d'un segment d'os), surbrillance des candidats d'une marche `"skin"` (O6). Ce chantier n'ajoute aucun contrôle pour éditer la marque (Hors périmètre). | Tranchée (O6, approbation du 2026-12-23) |
| D9 | Nouvelle **ADR-0395**, `docs/decisions/0395-declared-attach-points-are-not-skeleton-bones.md`. ADR-0381 et ADR-0385 reçoivent une ligne « Amended by ADR-0395 », et la phrase de chacune sur la règle de palette renvoie à ADR-0395. | Tranchée (numéro, vérification du plan R3) |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/skin-walk-bones`**, créée depuis `0dbbce38d`, puis mise sur `932d703f9` par la fusion de T0.0, avant tout code. Ne jamais committer sur `main`. Si le `main` local a encore bougé au lancement, demander à la coordination quoi fusionner.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL) et lue. Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` ; `dotnet build CasaEngine.Editor.MonoGame.sln` pour T0.0 et T3). **Tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- **Disque D: presque plein** : vérifier la place libre avant un build. Ne nettoyer que ses propres `bin/` et `obj/` de ce worktree, jamais ceux d'un autre. Si la place manque, ⚠️ Blocked et demander.
- **Contrôle des docs** : `python -I C:/Users/casad/AppData/Local/Temp/orca-wave1/pc-exec/cdpy/checkdocs.py D:/development/repo/CasaEngineMonogame-skin-walk`, le portage Python de `Tools/check-docs.sh` utilisé par les autres chantiers moteur. Attendu : aucune violation nouvelle. Les 7 `BROKEN-LINK` de `docs/tasks/inspector-undo-tasks.md` vers MGUI existaient avant ce chantier.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- **Dépôt public** : aucun fichier, commit, test, sample ni ADR ne nomme un jeu, une décompilation ou un projet de jeu particulier. Le cas d'usage s'écrit « a weapon joint added to the skin for attachment ». Avant chaque commit, la recherche du motif fourni par la coordination dans `git show HEAD` ne doit rien trouver.
- **Pas d'entrée synthétique** : aucune recette ni capture par clic ou touche simulés (`SendInput`). L'éditeur se pilote par le contrôle à distance (`casa-editor`, ADR-0092) et se capture par sa commande de capture ou par fenêtre.
- **Durées** : toute durée de sample ou de test est écrite en secondes.
- Rappel moteur :
  - pas d'allocation, de LINQ ni de closure dans les chemins chauds (la marque est lue au chargement, et le prédicat est une propriété calculée sur un champ) ;
  - le runtime ne dépend pas de l'éditeur ;
  - la sérialisation reste additive.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, pas de nouvel avertissement.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent. Les attendus de `VisualEffectBoneWalkTests`, `AttachPointJointTests`, `AttachPointSampleDataTests` et `AuthoringAssetJsonSerializerTests` ne changent pas.
- Contrôle des docs (portage Python, règles d'exécution) : aucune violation nouvelle.
- Smoke dans l'éditeur, lancé avec `--remote` et piloté par le contrôle à distance : ouvrir le sample de T4.1 et prévisualiser l'effet sur son rig. La surbrillance des candidats n'inclut pas le joint marqué, et ce joint est listé `(point)`.
- Smoke en jeu : le sample n'a ni DLL de gameplay ni écran, et le Launcher le démarre sur `DefaultWorld.world` (`Projects/SkinnedAnimationSample/README.md:3`). Lancer le Launcher sur `Projects/SkinnedAnimationSample/SkinnedAnimationSample.json` par la ligne de commande, que T4.3 écrit dans sa note de validation. Capturer sa fenêtre par handle, sans entrée synthétique. Attendu : le monde se charge sans erreur avec le nouveau rig catalogué. Les tirages se prouvent par le journal des os tirés (test de T4.1 et éditeur) : sur les graines testées, aucune étincelle ne se pose sur le joint marqué.

---

## Phase 0 — Base et décision

### ✅ T0.0 — Fusionner le `main` du moteur

- Objectif : mettre la branche sur le `main` local du moteur `932d703f9` (il contient `977287a20` et le travail sur les ancres et le HDR) avant tout code. Les numéros d'ADR (0381, 0385, 0395) et les lignes de « État vérifié » deviennent ceux de la branche.
- Étapes :
  1. Vérifier que `main` du moteur est toujours `932d703f9`. Sinon, demander à la coordination quoi fusionner.
  2. `git merge --no-ff 932d703f9` dans `chantier/skin-walk-bones`. Un conflit n'est possible que sur `docs/tasks/README.md` et ce plan : garder les deux contenus.
  3. Build des deux solutions et tests complets.
  4. Revérifier les lignes de « État vérifié » sur la branche fusionnée, et corriger ce plan si une ligne a bougé.
- Validation : `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`, `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (même résultat que sur `932d703f9`, échecs instables connus nommés), contrôle des docs.
- Commit : commit de fusion `merge: integrate engine main 932d703f9 into chantier/skin-walk-bones`, plus la mise à jour de ce plan dans le même commit ou juste après, avec `docs(tasks): skin walk bones plan after the main merge`.
- Fait (2026-12-23) : `main` du moteur toujours à `932d703f9` ; fusion `--no-ff` dans la branche, un seul conflit, `docs/tasks/README.md` (la version de `main`, plus la ligne de ce plan). MGUI extrait à `b40f4ceb9`, NvgSharp à `9c0da031d`, depuis des clones locaux, sans toucher à la configuration partagée.
- Validation : `dotnet build` des deux solutions et du projet de tests, 0 erreur. Suite complète en trois parts disjointes : 15 165 tests, 15 163 réussis, 2 échecs instables déjà notés dans d'autres plans (`OpenAlCallbackDeviceLossTests`, un délai ; `EditorRemoteServerTests.NetworkRedirectorClient_IsDroppedWithoutAnAnswer`), réussis relancés seuls. Contrôle des docs : 0 violation (les 7 `BROKEN-LINK` vers MGUI disparaissent, le sous-module étant extrait).
- Lignes de « État vérifié » relues sur la branche fusionnée : exactes. Le format `.vfx` de `main` est à la version 10 : la mention « pas de version 8 » de D5 devient « pas de nouvelle version ».
- `AGENTS.md` de `main` demande maintenant un changement OpenSpec pour un nouveau chantier ; un plan déjà ouvert dans `docs/tasks/` y reste, donc celui-ci ne change pas de forme.

### ✅ T0.1 — ADR-0395 « Declared attach points are not skeleton bones »

- Objectif : enregistrer D0 à D9 tels qu'approuvés, avec les références modernes lues et citées.
- Fichiers :
  - `docs/decisions/0395-declared-attach-points-are-not-skeleton-bones.md` ;
  - `docs/decisions/README.md` ;
  - `docs/decisions/0381-editor-shows-and-lists-model-joints.md` et `docs/decisions/0385-effect-anchors-root-axes-and-bone-walks.md` : la ligne « Amended by ADR-0395 » sous `Status`, et un renvoi dans la phrase de la règle de palette (D1 et D5 d'ADR-0381, ligne 11 d'ADR-0385).
- Étapes :
  1. Vérifier que 0395 est libre dans `docs/decisions/` après T0.0. Sinon, demander le numéro à la coordination.
  2. Lire les références de « Équivalent moderne » et ne citer que celles qui ont été lues. Écrire l'écart assumé.
  3. Écrire :
     - Context : le refus d'ADR-0381, cité mot pour mot ;
     - Decision : D0 à D9, avec la réponse de l'auteur « Lever le refus » du 2026-12-23 ;
     - Consequences : compatibilité des tirages, rang décalé après un point marqué, clé propre au moteur, moteur plus ancien qui ignore la clé, refus d'un `.skeleton` incohérent.
- Validation : contrôle des docs ; relecture D-23.
- Commit : `docs(adr): declared attach points are not skeleton bones`
- Validation (2026-12-23) : contrôle des docs sans violation ; contrôle D-23 des lignes ajoutées fait au commit. L'ADR cite la spécification glTF, Unreal, Godot, Unity et Blender ; la page Niagara ne se lit pas sans JavaScript et n'est donc pas citée ; l'adresse Blender du plan répond 404, l'ADR donne l'adresse actuelle.

---

## Phase 1 — Lecture et modèle de données

### ✅ T1.1 — Marque dans le squelette en mémoire et dans le lecteur glTF

- Objectif : un joint marqué `extras.attach_point: true` sort du lecteur avec `IsDeclaredAttachPoint`. Rien d'autre ne change.
- Fichiers :
  - `CasaEngine/Framework/Animations/SkeletonJointDefinition.cs` ;
  - `CasaEngine/Framework/Rendering/Models/RiggedModel.cs` (champ du nœud `RiggedModelNode`, et `BuildSkeletonDefinition`) ;
  - `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs` ;
  - tests : `CasaEngine.Tests/Animation/GltfAttachPointMarkTests.cs` (nouveau).
- Étapes :
  1. Ajouter à `SkeletonJointDefinition` la propriété `init` `IsDeclaredAttachPoint` et les propriétés calculées `IsAttachPoint` et `IsSkeletonBone` (D3), avec une doc XML courte. Ne toucher ni aux paramètres positionnels ni à `Deconstruct`.
  2. Lire la clé dans `BuildNodeRecursive` sur le modèle de `TryReadAnimationDuration` (`Node.Extras` est un `JsonNode`) :
     - clé absente → `false` ;
     - booléen → sa valeur, `false` sur un nœud hors `skin` compris, sans effet (D6) ;
     - autre valeur → erreur journalisée avec le fichier et le nœud, et modèle refusé.
  3. Poser la propriété dans `BuildSkeletonDefinition` par un initialiseur.
  4. Tests :
     - un joint de palette marqué donne `IsAttachPoint`, sa palette est inchangée et `TryGetJointIndex` le trouve ;
     - la peau rend les mêmes matrices de palette qu'un fichier identique sans la clé ;
     - une valeur non booléenne fait rendre `null` à `LoadAsset` ;
     - `false` sur un nœud hors `skin` est accepté et le nœud reste un point ;
     - un fichier sans la clé donne les mêmes `SkeletonJointDefinition` qu'avant, comparées champ par champ, sur `Soldier.glb` et sur le rig des points d'attache.
- Validation : build `CasaEngine.MonoGame.sln` ; `dotnet test` filtré sur les nouveaux tests, puis la suite complète.
- Commit : `feat(animation): read declared attach points from glTF node extras`
- Validation (2026-12-23) : solution principale et projet de tests construits sans erreur ; 9 tests ajoutés (`GltfAttachPointMarkTests`), 15 174 tests verts, 0 échec.

### ✅ T1.2 — Marque dans le `.skeleton` et cohérence avec le modèle

- Objectif : le squelette séparé garde la marque à l'import et la relit. Un squelette sans marque garde ses octets. Un `.skeleton` incohérent avec son modèle est refusé (D7).
- Fichiers :
  - `CasaEngine/Framework/Assets/Animations/SkeletonAsset.cs` :
    - nouveau champ `SkeletonJointAsset.IsDeclaredAttachPoint` ;
    - `SaveJoint` écrit `attach_point: true` seulement si la marque est vraie ;
    - `LoadJoint` lit l'absence de la clé comme `false`. Une valeur non booléenne lève une `InvalidDataException` qui nomme l'asset et le joint. `Load` est un `void` : l'exception remonte par l'appelant actuel de `Load` (le chargement des assets). T1.2 vérifie que cet appelant la journalise avec le chemin de l'asset, sans l'avaler, et le note sous la tâche.
  - `CasaEngine/Framework/Assets/Animations/AnimationAssetDataConverter.cs` : la marque passe dans les deux sens.
  - `CasaEngine/Framework/Rendering/Models/RiggedModel.cs` : `OverrideRuntimeAnimationAssets` compare aussi la marque déclarée, joint par joint, et refuse un écart par `InvalidOperationException` avec le nom du joint et les deux valeurs.
  - Tests : `CasaEngine.Tests/Animation/AuthoringAssetJsonSerializerTests.cs`, `CasaEngine.Tests/Animation/SkinnedMeshComponentAssetHandleTests.cs` ou un nouveau fichier voisin.
- Étapes :
  1. Ajouter le champ et sa sérialisation additive.
  2. Passer la marque dans `CreateSkeletonAsset` et `CreateSkeletonDefinition`.
  3. Ajouter la comparaison dans `OverrideRuntimeAnimationAssets`.
  4. Tests :
     - aller-retour avec et sans marque ;
     - le JSON d'un squelette sans marque est identique, à l'octet près, à celui d'avant ;
     - `attach_point: "yes"` lève une `InvalidDataException` qui nomme le joint ;
     - un `.skeleton` sans marque sur un modèle marqué est refusé avec le nom du joint, et l'inverse aussi ;
     - un `.skeleton` et un modèle qui ont la même marque sont acceptés, et `"skin"` exclut le joint.
- Validation : build ; `dotnet test`.
- Commit : `feat(animation): keep declared attach points in skeleton assets`
- Validation (2026-12-23) : solution principale et projet de tests construits sans erreur ; 10 tests ajoutés (`SkeletonAttachPointMarkTests`). Suite complète : 15 184 tests exécutés, un échec, `OpenAlCallbackDeviceLossTests` (temporisation, déjà vu sur la branche de base), vert relancé seul. Un premier passage a été écarté : la carte graphique était indisponible et les tests GPU avaient été sautés.
- Le refus d'une valeur non booléenne n'est pas avalé en silence : `SkeletonDefinitionLoader` attrape l'exception, l'écrit au journal avec le chemin du fichier et rend `null`.
- L'exclusion de la marche `"skin"` est vérifiée ici par `IsSkeletonBone` ; la marche elle-même l'est en T2.1.

---

## Phase 2 — Marches d'os

### ✅ T2.1 — `"skin"` ne prend que les os du squelette

- Objectif : D4 et D5 dans le runtime.
- Fichiers :
  - `CasaEngine/Framework/Effects/VisualEffectRuntime.cs` : filtre `IsSkeletonBone` au lieu de `SkinPaletteIndex >= 0`, et message « has no skeleton bone to draw » ;
  - `CasaEngine.Tests/Effects/VisualEffectBoneWalkTests.cs` : nouveaux cas.
- Étapes :
  1. Remplacer le test du filtre et garder le tri par palette. Ne rien changer à la liste explicite.
  2. Tests :
     - un rig dont la palette a un joint marqué en dernier donne n candidats, jamais le joint marqué, et les rangs 0 à n − 1 sont ceux d'avant pour les mêmes os ;
     - un joint marqué au milieu de la palette décale d'un les rangs suivants, et ce décalage est épinglé ;
     - une liste explicite qui nomme le joint marqué peut le tirer ;
     - si tous les joints de palette sont marqués, le départ de l'effet est refusé avec le message ;
     - les tirages épinglés existants ne changent pas (leurs attendus ne sont pas modifiés).
  3. Vérifier qu'aucun chemin chaud n'alloue : le filtre s'applique au départ de l'effet, comme aujourd'hui.
- Validation : build ; `dotnet test` complet.
- Commit : `feat(effects): bone walks over the skin take skeleton bones only`
- Validation (2026-12-23) : solution principale et projet de tests construits sans erreur ; 7 cas ajoutés dans `VisualEffectBoneWalkTests.cs`. Suite complète : total 15191 executed 15191 failed 1 still red 0 -> OK ; CasaEngine.Tests.Audio.OpenAlCallbackDeviceLossTests.After_the_device_is_lost_game_commands_beyond_the_ring_capacity_do_not_wait_and_the_backend_stays_available. Un test en échec a été relancé seul et est vert (`still red 0`).
- Le message de refus d'un squelette sans candidat devient « has no skeleton bone to draw ».

---

## Phase 3 — Éditeur

### ✅ T3.1 — Un seul prédicat dans l'éditeur

- Objectif : D8. Le joint marqué apparaît comme un point partout où l'éditeur classe les joints.
- Fichiers :
  - `CasaEngine.EditorServices/Cutscenes/PreviewJointLookup.cs` : `IsSkinBone` = `IsSkeletonBone` ;
  - `CasaEngine.Editor/Runtime/Overlays/EditorJointOverlayCollector.cs` (`:161`, `:190`) ;
  - tests existants : `CasaEngine.Tests/EditorServices/PreviewJointLookupTests.cs`, `CasaEngine.Tests/Editor/JointOverlayTests.cs`, `CasaEngine.Tests/Editor/CutsceneDetailsPanelTests.cs`.
- Étapes :
  1. Remplacer les trois tests `SkinPaletteIndex >= 0` par le prédicat.
  2. Vérifier que deux lecteurs suivent sans changement de code, puisqu'ils lisent `PreviewJoint.IsSkinBone` :
     - `VisualEffectAssetInspectorPanel.AddBoneWalkCandidates` ;
     - la clé de cache de `CutsceneDetailsPanel.cs:295` (`|b` ou `|p`).
  3. Tests :
     - le joint marqué est listé `(point)` ;
     - il est compté dans les points de l'overlay, et non dans les os ;
     - la clé de cache de `CutsceneDetailsPanel` change quand un joint passe d'os à point ;
     - un rig sans marque garde ses listes, ses comptes et sa clé.
- Validation : build `CasaEngine.Editor.MonoGame.sln` ; `dotnet test`.
- Commit : `feat(editor): list and draw declared attach points as points`
- Validation (2026-12-23) : solutions principale et éditeur et projet de tests construits sans erreur ; 7 cas ajoutés. Suite complète : total 15198 executed 15198 failed 0 still red 0 -> OK.
- `AddBoneWalkCandidates` et la clé de cache de `CutsceneDetailsPanel` suivent sans changement de code, un test pour chacun. Le test de la clé est dans `CutsceneJointRowsTests.cs`, qui a déjà les mondes d'aperçu, et non dans `CutsceneDetailsPanelTests.cs`.

---

## Phase 4 — Sample, documentation, recette, vérification

### ✅ T4.1 — Sample

- Objectif : un rig dont la peau contient un joint d'accessoire marqué, et un effet qui marche sur `"skin"`.
- Fichiers :
  - `Tools/generate-skin-walk-sample.py` (nouveau), sur le modèle de `generate-attach-points-sample.py`, avec des identifiants dérivés des chemins ;
  - `Projects/SkinnedAnimationSample/Models/SkinWalk/…` : un rig glTF avec une colonne de trois os et un joint racine `prop` dans la `skin`, une boîte pondérée rigidement sur lui et `extras.attach_point: true` ;
  - son `.model` et son `.entity` de prévisualisation ;
  - `Effects/SkinWalkSparks.vfx` : marche `uniform` sur `"skin"`, trois éléments de `PreviewSparks` à 0, 0,4 et 0,8 s ;
  - `AssetInfos.json` et `Projects/SkinnedAnimationSample/README.md` ;
  - test `CasaEngine.Tests/Scene/SkinWalkSampleDataTests.cs` (nouveau) : le rig charge, `prop` est un point de palette, l'effet est valide, et ses tirages pour deux graines épinglées ne citent jamais `prop`.
- Étapes : écrire le script, le lancer, committer ses sorties, documenter le scénario et la commande de régénération.
- Validation : build ; `dotnet test` ; lancer le sample une fois dans l'éditeur et une fois en jeu (captures en T4.3).
- Commit : `feat(samples): skin walk sample with a declared attach point`
- Validation (2026-12-23) : solution principale et projet de tests construits sans erreur ; script lancé deux fois, mêmes fichiers. Suite complète : total 15205 executed 15205 failed 0 still red 0 -> OK.
- Tirages épinglés pour les graines 1 et 5 : `middle, middle, upper` et `middle, lower, upper`. Sans la marque, les deux graines tirent `lower, prop, prop` (même test).
- Ce test est dans `VisualEffectBoneWalkTests.cs`, à côté de celui d'`AnchorDraws`, car il a besoin du montage privé de cette classe. `SkinWalkSampleDataTests.cs` garde le rig, l'effet et le catalogue. `VisualEffectTrailFormatTests` liste tous les `.vfx` de `Projects/` : le nouveau y est ajouté.
- Lancement dans l'éditeur et en jeu : captures de T4.3.

### ✅ T4.2 — Documentation

- Objectif : documenter la clé, le prédicat, la cohérence avec le `.skeleton` et le nouveau sens de `"skin"`.
- Fichiers :
  - `docs/engine/visual-effects.md` : ligne `bones` (`:167`), phrase du rang écrit en fonction de la palette (`:169`), `:401` et `:431` ;
  - `docs/engine/skinned-mesh-animation.md` : ajouter `attach_point` des nœuds à la section des `extras` glTF lus, et le refus d'un `.skeleton` incohérent ;
  - `docs/editor/world-viewport-joints-and-attach-points.md` : le point d'attache déclaré dans la peau ;
  - en-têtes `Verified against` mis à jour.
- Validation : contrôle des docs.
- Commit : `docs(engine): declared attach points and skeleton bone walks`
- Validation (2026-12-23) : contrôle des docs sans violation. En-têtes `Verified against` à `097131b4e` ; seules les parties sur les joints et les marches ont été relues contre le code.

### ✅ T4.3 — Recette sur captures

- Objectif : montrer à l'auteur que les tirages ne prennent pas le joint marqué.
- Étapes :
  1. Lancer l'éditeur avec `--remote`. Par le contrôle à distance, ouvrir `SkinWalkSparks.vfx` et choisir le rig du sample comme entité de prévisualisation. Capturer la vue : surbrillance des candidats, et joint `prop` listé `(point)`.
  2. Jouer l'effet pour deux graines. Capturer aux instants 0,1, 0,5 et 0,9 s, et joindre le journal des os tirés (`TryGetDrawnBone`, test de T4.1).
  3. Non-régression de `AnchorDraws.vfx` sur `Soldier.glb` : comparer les journaux d'os tirés avant et après le chantier, pour les graines 1 et 7. Ils sont déterministes à graine égale et doivent être identiques. Les captures aux mêmes instants servent seulement au contrôle visuel ; on n'exige pas d'images identiques au pixel près.
  4. Smoke en jeu : lancer le Launcher sur le sample par la ligne de commande, et écrire cette ligne dans la note de validation. Capturer sa fenêtre par handle, sans entrée synthétique ; le monde doit se charger sans erreur.
  5. Ranger les captures et les journaux hors dépôt, et donner leur chemin à la coordination. La tâche reste 🧪 jusqu'à la réponse de l'auteur.
- Validation : captures par fenêtre ou par la commande de capture, jamais par entrée synthétique ; journaux d'os tirés identiques à l'étape 3.
- Commit : `docs(tasks): skin walk bones recipe captures` (mise à jour du plan seulement)
- Validation (2026-12-23) : 11 captures, chacune avec un vrai périphérique graphique et une vraie image, faites par la commande de capture de l'éditeur ou par handle, sans entrée synthétique. Positions des étincelles relevées par les diagnostics : graine 1 `middle, middle, upper`, graine 5 `middle, lower, upper` ; sans la marque, graine 1 `lower, prop, prop`.
- Écart à l'étape 1 : l'aperçu d'un `.vfx` ne se pilote ni par le contrôle à distance ni par les options d'automatisation. Les captures viennent de l'aperçu d'une cutscene, sur des copies du projet hors dépôt. La surbrillance des candidats de la marche n'est donc pas capturée ; elle est couverte par un test de T3.1. Le joint `prop` listé `(point)` est capturé dans l'inspecteur d'une action.
- Étape 3 : os tirés par `AnchorDraws.vfx` identiques avant et après, graines 1 et 7 (test épinglé, lancé sur `b25713cf6` puis après le chantier). Pas de capture de cet effet.
- Étape 4 : `CasaEngine.Launcher/bin/Debug/net9.0-windows/CasaEngine.Launcher.exe Projects/SkinnedAnimationSample/SkinnedAnimationSample.json` (chemins depuis la racine du dépôt) ; le monde `DefaultWorld` se charge sans erreur, avec un avertissement : il n'a pas de caméra. Ce monde montre le soldat, pas le nouveau rig.
- Les captures ont montré un rig gris et trop épais : couleurs passées dans les sommets et colonne amincie, dans un commit à part. Suite complète après ce changement : total 15205 executed 15205 failed 1 still red 0 -> OK.
- **Recette acceptée par l'auteur le 2026-12-23**, transmise par la coordination : « oui à tout » (recette bonne, fusion après la vérification). ADR-0395 reste `Proposed`.

### ✅ T4.4 — Vérification indépendante

- Objectif : faire revoir le diff complet de la branche par un vérificateur qui n'a pas écrit le code.
- Étapes : la coordination lance le vérificateur (modèle opus) avec ce plan et le diff. Points à vérifier :
  - tirages inchangés sans marque ;
  - aucun changement de palette ni de peau ;
  - refus des valeurs invalides, et `false` hors `skin` sans effet ;
  - refus d'un `.skeleton` incohérent ;
  - sérialisation additive, et API sans rupture (propriété `init`) ;
  - prédicat unique ;
  - D-23 ;
  - aucune allocation nouvelle par pas.
- Validation : rapport CONFIRMED, ou réserves appliquées.
- Commit : `docs(tasks): record skin walk bones verification`
- Verdict (2026-12-23) : **CONFIRMED WITH RESERVES**, sur le tip `d1b14d3de`, trois réserves de sévérité faible, sans effet sur le comportement. Toutes sont appliquées :
  1. l'ADR, la documentation et ce plan disent qu'une marque présente dans le seul `.skeleton` est refusée ;
  2. l'aide de l'éditeur, le message du validateur, la documentation XML et les commentaires parlent des os du squelette ; un test vérifie l'aide et un autre le message. Deux commentaires de même sens, non cités par le vérificateur, sont corrigés aussi (`EditorJointWireOverlayRenderer.cs`, `CutsceneActionProperty.cs`) ;
  3. l'avertissement CS8632 de `SkinWalkSampleDataTests.cs` est retiré ; aucune ligne ajoutée par la branche ne donne d'avertissement.
- Validation après les réserves : les deux solutions construites sans erreur ; 208 tests ciblés verts ; suite complète : 15 205 exécutés, aucun sauté, un échec, `OpenAlCallbackDeviceLossTests` (temporisation, instable aussi sur `main` d'après le vérificateur), vert relancé seul ; contrôle des docs sans violation.

---

## Points ouverts

Tous les points sont tranchés : O1 par l'auteur, O3 et O10 par la coordination, O7 et O9 par la vérification du plan, O2, O4, O5 (option a), O6 et O8 à leur recommandation par l'approbation de la coordination du 2026-12-23. Un nouveau point se note ici pendant l'exécution.

| Réf | Sujet | Recommandation ou réponse | Tâche concernée |
|---|---|---|---|
| O1 | Comment le moteur reconnaît un point d'attache qui est dans la palette : marque explicite (A), hiérarchie (B), absence de poids (C) ou filtre dans l'effet (D). Le refus d'une nouvelle clé dans ADR-0381 était en jeu. | **Tranché : A.** L'auteur lève le refus d'ADR-0381, le 2026-12-23 : « Lever le refus » (D0). | T0.1, T1.1 |
| O2 | Nom et forme de la clé : `extras.attach_point` (booléen) sur le nœud et `attach_point` dans le `.skeleton`, ou une chaîne de rôle ouverte à d'autres rôles (`extras.joint_role: "attach_point"`). | **Tranché (approbation du 2026-12-23) :** **Booléen `attach_point`** : il n'y a qu'un besoin, et la clé suit le style `snake_case` de `duration_seconds` et `blend_mode`. Un rôle plus riche se fera s'il apparaît. | T1.1, T1.2 |
| O3 | API : sixième paramètre positionnel de `SkeletonJointDefinition`, ou propriété `init` non positionnelle. | **Tranché (coordination, R4) : propriété `init` non positionnelle** (D3). Constructeur et `Deconstruct` inchangés, aucune rupture. | T1.1 |
| O4 | Une liste `bones` explicite peut-elle nommer un point d'attache ? | **Tranché (approbation du 2026-12-23) :** **Oui** : une liste est un choix de l'auteur de l'effet, comme les sockets filtrés de Niagara. Seule la valeur `"skin"` filtre. | T2.1 |
| O5 | Marque du `.skeleton` différente de celle du modèle : (a) refus, comme un nom différent ; (b) avertissement ; (c) le `.skeleton` prime, et c'est documenté. | **Tranché (approbation du 2026-12-23) :** **(a) refus**, avec le nom du joint et les deux valeurs (D7) : un `.skeleton` ancien ne fait pas tirer le joint d'arme sans rien dire, et la règle suit celle des noms. | T1.2 |
| O6 | L'éditeur montre-t-il le joint marqué comme un point (liste, clé de cache, dessin, surbrillance des candidats) ? | **Tranché (approbation du 2026-12-23) :** **Oui** : un seul prédicat. Sinon, l'aperçu surligne un candidat que le runtime ne tire pas. | T3.1 |
| O7 | `SharpGLTF.Schema2.Node` expose-t-il `Extras` ? | **Levé** : oui, `JsonNode`, SharpGLTF.Core 1.0.6 (vérification du plan). | T1.1 |
| O8 | Sample : un nouveau rig et un nouveau script, ou un joint marqué ajouté au rig `AttachPointRig` existant. | **Tranché (approbation du 2026-12-23) :** **Nouveau rig et nouveau script** : `AttachPointRig`, ses tests et son README restent identiques. | T4.1 |
| O9 | Numéro de l'ADR. | **Tranché : ADR-0395**, après la fusion de T0.0 (vérification du plan, R3). | T0.1 |
| O10 | Valeurs de `attach_point` : `false` sur un nœud hors `skin`, valeur non booléenne. | **Tranché (coordination, R8)** : `false` hors `skin` est accepté sans effet, une valeur non booléenne est refusée (D6). | T1.1, T1.2 |

## Hors périmètre

- Un contrôle de l'éditeur pour poser ou retirer la marque d'un joint : la marque vient du glTF, et le `.skeleton` la recopie à l'import. Une marque écrite dans le seul JSON du `.skeleton` est refusée (D7). À proposer dans un plan d'éditeur de squelette s'il est demandé.
- Des sockets au sens d'Unreal, déclarés sur le modèle sans nœud dans le fichier (position et rotation éditées dans l'asset du modèle).
- Le déplacement de la géométrie d'un point d'attache hors de la peau (maillage séparé posé sur le point) : c'est l'affaire du producteur du fichier.
- Un changement du format `.vfx`, des lois de marche (`uniform`, `walk`), de la graine ou de l'ordre des tirages (ADR-0385).
- Le classement des joints pour d'autres usages (reciblage, masques d'animation) : ils lisent `SkinPaletteIndex` et ne changent pas.
