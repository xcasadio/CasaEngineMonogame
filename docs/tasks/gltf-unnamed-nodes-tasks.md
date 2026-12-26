# Plan agent IA — Nœuds glTF sans nom

Plan d'exécution du chantier « le lecteur glTF du runtime nomme à la lecture les nœuds qui n'ont pas de nom, au lieu de refuser le fichier ». Proposition d'ADR : [ADR-0291](../decisions/0291-the-gltf-reader-names-the-nodes-that-have-no-name.md).

L'auteur a demandé ce chantier le 2026-12-05 (« Oui et exécutes en Auto », réponse à la proposition de nommer à la lecture les nœuds sans nom) : plan approuvé et lancé le même jour, en mode AUTO.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Un fichier `.gltf` ou `.glb` dont un nœud n'a pas de nom se charge par `GltfRiggedModelReader` : le nœud reçoit un nom stable et unique dans le modèle, l'articulation correspondante du squelette porte ce nom, et ses canaux d'animation s'y rattachent. Les nœuds qui ont un nom le gardent. Un test le prouve.

## État vérifié du dépôt (2026-12-05, `main` = `bc32e684`)

- Le format glTF ne rend pas `name` obligatoire sur un nœud ; SharpGLTF rend `null` pour un nœud sans nom.
- `GltfRiggedModelReader.BuildNodeRecursive` recopie le nom tel quel, ou une chaîne vide (`CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs:206`). Chaque nœud de la scène devient un nœud du modèle (`FlatListToAllNodes`), puis une articulation du squelette (`RiggedModel.BuildSkeletonDefinition`, `CasaEngine/Framework/Rendering/Models/RiggedModel.cs:915-945`).
- `SkeletonDefinition` refuse une articulation dont le nom est vide ou fait d'espaces, et deux articulations du même nom (`CasaEngine/Framework/Animations/SkeletonDefinition.cs:31-49`) : il range les articulations par nom. Le chargement d'un fichier avec un nœud sans nom échoue donc (« Joint at index N has no name. »).
- Les articulations sont retrouvées par nom : pistes des assets d'animation (`AnimationAssetDataConverter.cs:101`), profils de retarget (`RetargetProfileAssetDataConverter.cs:20-25`), verrouillage des pieds (`FootLockFoot.cs:43`).
- Les canaux d'animation glTF visent un nœud par son index ; le lecteur les rattache au nœud du modèle par `nodeMap` et leur donne le nom de ce nœud (`GltfRiggedModelReader.cs:582-586`).
- Quand la scène a plusieurs nœuds de tête, le lecteur ajoute une racine synthétique nommée `__GltfRoot__` (`:150-168`). Un nom généré commence par `node-` et ne peut pas la rencontrer ; un vrai nœud nommé `__GltfRoot__` la rencontre déjà aujourd'hui (hors périmètre).
- Le lecteur statique (`GltfStaticModelReader`) ne construit pas de squelette : il n'est pas concerné.
- Le chantier `chantier/glb-preview-runtime` (ADR-0290, non fusionné) nomme les nœuds de sa fixture de test pour contourner ce refus.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Un nœud sans nom (nom absent, vide ou fait d'espaces) reçoit à la lecture le nom `node-<index>`, où `<index>` est l'index du nœud dans le tableau `nodes` du fichier. |
| D2 | Si ce nom est déjà pris par un nom du fichier ou par un autre nom généré, le lecteur ajoute `_<n>`, avec le plus petit `n` à partir de 1 qui rend le nom libre. |
| D3 | Un nœud qui a un nom le garde, inchangé. Deux nœuds qui portent le même vrai nom restent refusés (hors périmètre). |
| D4 | Le lecteur écrit une ligne d'information par fichier qui a des nœuds sans nom, avec leur nombre. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/gltf-unnamed-nodes`**, créée depuis `main` (`bc32e684`), worktree `CasaEngineMonogame-gltf-names`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois**, icône mise à jour, note de validation, **un commit par tâche** qui inclut ce fichier, message en anglais `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** ; sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build** (`dotnet build CasaEngine.Editor.MonoGame.sln`, `dotnet build CasaEngine.MonoGame.sln`) et **tests** (`dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`) avant ✅.
- `git add` fichier par fichier. Plan en français ; code, commits, docs de `docs/` et ADR en anglais.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

## Validation globale

- Les deux solutions compilent sans erreur.
- `CasaEngine.Tests` vert, nouveaux tests compris.
- `python -I Tools/check_docs.py --strict` sans erreur.

---

## Phase 0 — Décision

### ✅ T0.1 — Plan et proposition d'ADR

- Objectif : ce plan et ADR-0291, indexés.
- Fichiers : ce plan, `docs/tasks/README.md`, `docs/decisions/0291-the-gltf-reader-names-the-nodes-that-have-no-name.md`, `docs/decisions/README.md`.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(tasks): plan naming the glTF nodes that have no name`

## Phase 1 — Lecteur

### ✅ T1.1 — Le lecteur nomme les nœuds sans nom

- Objectif : D1 → D4.
- Fichiers : `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs`, `CasaEngine.Tests/Animation/GltfRiggedModelReaderTests.cs`.
- Étapes :
  1. Avant de construire l'arbre, calculer le nom de chaque nœud du fichier : les vrais noms d'abord, puis les noms générés dans l'ordre des index.
  2. `BuildNodeRecursive` prend ce nom au lieu de `gltfNode.Name ?? string.Empty`.
  3. Tests : un fichier avec un nœud sans nom, un nœud au nom vide d'espaces, un nœud dont le vrai nom est le nom qu'on aurait généré pour un autre, et un canal d'animation sur un nœud sans nom. Le modèle se charge ; les noms valent D1 et D2 ; les vrais noms sont inchangés ; le clip a une piste sur l'articulation au nom généré.
- Validation : build des deux solutions ; tests du lecteur verts ; `CasaEngine.Tests` entier.
- Commit : `feat(gltf): name the nodes that have no name when reading a model`
- Note (2026-12-05) : `GltfRiggedModelReader.NameNodes` calcule les noms avant l'arbre ; la ligne d'information porte le chemin du fichier. Test `LoadAsset_NamesTheNodesThatHaveNoName_AndBindsTheirAnimationChannels` ; contre-essai : avec l'ancienne ligne (`gltfNode.Name ?? string.Empty`), il échoue sur « Joint at index 0 has no name. ». `dotnet build CasaEngine.Editor.MonoGame.sln` et `CasaEngine.MonoGame.sln` : 0 erreur ; `CasaEngine.Tests` : 10 912 / 10 912.

### ✅ T1.2 — Documentation et ADR acceptée

- Objectif : la règle écrite là où on lit le comportement du lecteur ; ADR-0291 `Accepted` après la vérification indépendante.
- Fichiers : `docs/engine/skinned-mesh-animation.md`, l'ADR et son index, ce plan, l'index des plans.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(gltf): record how unnamed glTF nodes are named`
- Note (2026-12-05) : section « Node names » de `docs/engine/skinned-mesh-animation.md`. Vérificateur indépendant : CONFIRMED (39/39 tests du lecteur rejoués ; sondes : nom généré face à un vrai nom placé plus loin, racine synthétique, nœud hors de la scène, chaîne de suffixes, nom vide, doublon de vrais noms toujours refusé, import de l'éditeur cohérent). Avertissements P4, reportés : le compte de la ligne d'information inclut les nœuds sans nom hors de la scène, absents du modèle ; un vrai nom porté par un nœud hors de la scène peut faire suffixer un nom généré (conforme à D2). Changement de comportement attendu : à l'import de l'éditeur, un fichier animé à nœuds sans nom, qui retombait en modèle statique après l'exception, s'importe désormais en modèle animé.

## Points ouverts

- Aucun.

## Suites (hors périmètre)

- Après la fusion de ce chantier et de `chantier/glb-preview-runtime`, la fixture `CasaEngine.Tests/Editor/GltfPreviewFixture.cs` n'a plus besoin de nommer ses nœuds.
- Deux nœuds au même vrai nom restent refusés ; les renommer à la lecture serait une autre décision.
