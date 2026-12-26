# Plan agent IA — Joints d'un modèle vus dans l'aperçu et choisis dans une liste

Plan d'exécution du chantier demandé par l'auteur le 2026-12-21 : un point d'attache nommé d'un modèle à squelette reste un nœud vide nommé du glTF, enfant d'un os (voie existante, rien ne change au format). L'éditeur apprend à **montrer les joints** (os de peau et nœuds sans peau, les « points ») sur le modèle dans l'aperçu, et à **les proposer dans une liste** là où un inspecteur demande aujourd'hui un nom d'os en texte libre.
Les décisions D1 → D9 ci-dessous ont été arbitrées le 2026-12-21 : D1 à D4 par l'auteur ; D5, D6 et D8 approuvées par le coordinateur, par délégation de l'auteur, sur recommandation de la vérification du plan ; D7 approuvée de même après sa correction (pas de repli sur `SkeletonDefinition`) ; D9 tirée des validateurs (correction C1 de la vérification). Les points ouverts O1 à O10 sont tranchés en (a) par le coordinateur le même jour. **Ce plan les applique, il ne les rediscute pas.**

**Approbation** : plan approuvé le 2026-12-21 par le coordinateur, par délégation de l'auteur (« Approuvé les plan de manière autonome »), après APPROVE de la revue de clôture (PV2). Les deux réserves de PV2 sont appliquées ci-dessous : R1 (T1.2 étape 4, rôle lié filtré comme le runtime) et R2 (D9 et T2.2 étape 3, repli texte sous `targets` rempli).

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

- Un test fige la voie existante : un nœud vide nommé du glTF, enfant d'un os de peau, est un joint que `PlaySound` et `PlayEffect` (ancre d'élément `.vfx` comprise) trouvent par son nom, avec son décalage de position et de rotation.
- La vue standard (`WorldViewportPanel`, ADR-0307) gagne un bouton « Joints » qui dessine les joints des modèles à squelette du monde montré : segments des os de peau, repère distinct pour les nœuds sans peau, et mise en évidence des joints cités par l'action ou l'élément sélectionné.
- Les champs « Bone » des actions de cutscene `PlaySound`, `PlayEffect`, `PlayCameraTrack` et `CameraShot` (points `eye` et `focus`), et ceux des ancres d'éléments et de `velocity_frame` de l'inspecteur `.vfx`, deviennent une liste des joints du modèle lié quand l'aperçu le connaît. Ils restent du texte libre quand l'entité n'est liée qu'au `Play()` du jeu.
- Aucun format ne change : `.cutscene`, `.vfx`, `.model`, glTF et mondes restent identiques bit pour bit après ouverture, choix d'une valeur déjà présente et sauvegarde.
- Un sample de recette (modèle avec un point, effet, cutscene liée dans un monde de démonstration) et des captures.

## État vérifié du dépôt (2026-12-21)

Branche `chantier/model-attach-points` créée depuis `main` local `0a7d6145e` (`git rev-parse main HEAD` = `0a7d6145e`), arbre propre.

**Voie runtime existante (rien à changer)**
- Chaque nœud de la scène glTF devient un nœud du modèle, avec ou sans maillage ni peau : `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs:342-394` (ajout à `FlatListToAllNodes` l.381, parcours des `VisualChildren` l.384-393) ; nom donné par `NameNodes` l.252-289 (ADR-0291).
- Chaque nœud devient un joint de `SkeletonDefinition` : `CasaEngine/Framework/Rendering/Models/RiggedModel.cs:935-964` ; un nœud qui n'est pas un os de peau a `SkinPaletteIndex = -1` (l.961, champ de `CasaEngine/Framework/Animations/SkeletonJointDefinition.cs:5-10`) : c'est ce qui distingue un os de peau d'un nœud sans peau.
- Un joint sans piste garde son bind local (`CasaEngine/Framework/Animations/AnimationClipSampler.cs:27-31`) et sa pose modèle vaut `local × parent` (`CasaEngine/Framework/Animations/SkeletonPoseModel.cs:48-77`).
- Toutes les citations d'os passent par `CutsceneActionCoroutineFactory.TryGetJointSource` (`CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:1332-1360`) → `SkeletonDefinition.TryGetJointIndex` (`CasaEngine/Framework/Animations/SkeletonDefinition.cs:96-100`) : `PlaySound` (l.1301-1325), `CameraShot` (l.1449-1456), `PlayCameraTrack` (l.1590-1598), ancres `.vfx` (`CasaEngine/Framework/Effects/VisualEffectRuntime.cs:879-885`), `velocity_frame` (l.927-929). Le maillage lu est celui que `PlayClip` animerait : `RootComponent as SkinnedMeshComponent ?? GetComponent<SkinnedMeshComponent>()` (l.1337).
- Un test charge déjà des nœuds vides comme joints trouvés par nom : `CasaEngine.Tests/Animation/GltfRiggedModelReaderTests.cs:1270-1292` (probe l.1768-1800). Aucun test ne fait le chemin complet « nœud vide enfant d'un os de peau → `PlaySound`/`PlayEffect` ».
- Un modèle à squelette et clips séparés (`.skeleton` + `.skeletonAnim`, `SkinnedMesh.ApplySeparatedAnimationAssets`, `CasaEngine/Framework/Rendering/Models/SkinnedMesh.cs:87-116`) exige que le squelette séparé ait les mêmes nœuds, dans le même ordre et sous les mêmes noms (`RiggedModel.cs:818-829`). Le `Soldier` du sample suit ce chemin (`Projects/SkinnedAnimationSample/Models/Soldier.skeleton`).

**Éditeur : vue des joints**
- Aucune vue des joints dans l'éditeur. `SkeletonDebugVisualizer` (`CasaEngine/Framework/Animations/SkeletonDebugVisualizer.cs:23-67`) dessine segments et axes de tous les joints sans distinguer os de peau et nœuds, par un `Line3dRendererComponent` ; seuls `CasaEngine.Demos/Demos/AnimationIkDemo.cs:315` et `SkeletalAnimationBlendingDemo.cs:384` l'appellent.
- `AnimationClipPreviewPanel` lit les joints posés seulement pour cadrer (`CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs:397-415`).
- La vue standard dessine ses overlays dans `WorldViewportPanel.RenderEditorVectorOverlay` (`CasaEngine.Editor/Controls/WorldViewportPanel.cs:3087-3108`), renderers créés dans `EnsureEditorOverlays` (l.3020-3052) ; modèle d'un renderer de lignes sans allocation : `CasaEngine.Editor/Runtime/Overlays/EditorHiddenEntityWireOverlayRenderer.cs` (tableau de sommets fixe, `GraphicsStateGuard`, `DebugPrimitiveColor`). Bouton de barre et préférence persistée : « Hid. » / `ShowHiddenEntities` (`WorldViewportPanel.cs:199, 315, 349-361, 2280` ; `CasaEngine.Editor/Runtime/EditorPreferences.cs:34`).
- La même vue sert le monde, l'aperçu `.vfx` (`CasaEngine.Editor/Controls/VisualEffectPreviewViewport.cs`), l'aperçu des cutscenes (`CasaEngine.Editor/Runtime/CutscenePreviewSession.cs`), l'aperçu des modèles (`CasaEngine.Editor/Controls/ModelPreviewViewport.cs`, `ShowSkinnedModel`) et celui des clips.
- Aucun overlay ne dessine de texte en 3D (pas de `SpriteFont`/`DrawString` dans `WorldViewportPanel.cs` ni dans `Runtime/Overlays/`).

**Éditeur : champs « Bone »**
- Cutscene : `bone` est une propriété `Text` sans sémantique pour `PlaySound` (`CasaEngine.EditorServices/Cutscenes/CutsceneActionPropertyEditor.cs:135`), `PlayCameraTrack` (l.216), `PlayEffect` (l.293) et les points de `CameraShot` (`eye.bone`, `focus.bone`, l.346). Les sémantiques existantes sont dans `CutsceneActionProperty.cs:42-75` (`Entity`, assets…).
- Le panneau de détails fait déjà une liste de choix pour la sémantique `Entity` à partir du monde d'aperçu, avec `(none)`, une valeur absente gardée et marquée `(missing)`, et un repli en texte quand il n'y a rien à choisir (`CasaEngine.Editor/Controls/CutsceneDetailsPanel.cs:400-409, 503-597`, ADR-0136).
- L'aperçu lie les rôles à des entités du monde de démonstration (`CasaEngine.EditorServices/Cutscenes/CutscenePreviewBindings.cs:82-140`, ADR-0313) ; `CutscenePreviewBinding.ResolveEntityName` donne l'entité d'un `$rôle` (l.63-76) ; même schéma déjà utilisé pour la durée des clips : `CutsceneClipDurations.Find(world, binding.ResolveEntityName(entity), clip)` (`CutscenePreviewSession.cs:76`, `CasaEngine.EditorServices/Cutscenes/CutsceneClipDurations.cs:23-40`).
- `.vfx` : `bone` en texte libre pour l'ancre d'élément (`CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs:1510-1518`) et pour `velocity_frame` (l.1415-1418). La cible change avec `rebuild: true` (l.1492-1498). L'aperçu lie tous les rôles à une seule entité de doublure (`CasaEngine.EditorServices/Effects/VisualEffectPreviewPlayback.cs:180-188`) ; changer de doublure reconstruit l'inspecteur (`VisualEffectAssetInspectorPanel.cs:1067-1077`). Le clip d'aperçu est déjà une liste tirée de la doublure, avec `(missing)` (`PreviewClipProperty`, l.1943-2000 ; `PreviewClipLookup`, `CasaEngine.EditorServices/Cutscenes/PreviewClipLookup.cs:14-60`).
- Forme `targets` (centre de plusieurs entités) : le runtime applique un même `bone` à chaque entité de la liste et ignore `target` (`CutsceneActionCoroutineFactory.cs:1425-1457` pour `CameraShot`, `VisualEffectRuntime.cs:862-891` pour l'ancre), mais les deux validateurs refusent `bone` sans `target` : `"<point>.bone needs target."` (`CasaEngine/Framework/Cutscenes/CutsceneValidator.cs:572-575`) et `"bone needs target."` (`CasaEngine/Framework/Effects/VisualEffectValidator.cs:232-241`) ; une seule source parmi `position`, `target` et `targets` est admise (`CutsceneValidator.cs:565-570`). Un `bone` sous `targets` n'est donc jamais valide. L'inspecteur `.vfx` ne montre la ligne `bone` que sous `target` (`VisualEffectAssetInspectorPanel.cs:1490-1518`, ligne `targets` l.1532-1536) ; le détail des cutscenes montre toujours `eye.bone` et `focus.bone` (`CutsceneActionPropertyEditor.cs:343-346`).
- Le runtime ne lit que `CurrentModelPose.Skeleton` et échoue sans pose (« has no animated pose », `CutsceneActionCoroutineFactory.cs:1344-1349`).
- Le détail des cutscenes ne reconstruit pas la ligne d'une action déjà construite : `OnDocumentChanged` ne fait que `RefreshValues` pour la même action sélectionnée et les mêmes rôles (`CutsceneDetailsPanel.cs:200-216`), `OnRuntimeDisplayChanged` ne reconstruit que sans action sélectionnée (l.218-224) ; les choix d'une liste sont figés à la construction de la propriété (l.546-597). Le chemin `names` de `CreateChoiceProperty` construit chaque choix avec libellé = valeur (l.556-561) et relit la valeur courante en `new CutsceneChoice(text, text)` (l.576-579).
- Dans l'inspecteur `.vfx`, `target` de l'ancre reconstruit l'inspecteur (`rebuild: true`, l.1492-1498), mais pas `child_path` de l'ancre (l.1502-1507), ni `target` et `child_path` de `velocity_frame` (l.1408-1414).
- Préférences de l'éditeur : `CasaEngine.Editor/Runtime/EditorPreferencesSerializer.cs` (clé `show_hidden_entities`, l.18, lue et écrite l.53 et l.123). Banc d'allocation des tests : `CasaEngine.Tests/AllocationWindow.cs`, déjà utilisé par des tests d'éditeur (`EditorCameraFrustumTests.cs`, `AudioMixerPanelTests.cs`).
- La descente `child_path` d'une ancre est une méthode privée du runtime (`VisualEffectRuntime.TryResolveTarget`, `VisualEffectRuntime.cs:696-745`) ; `CasaEngine` donne ses internes à `CasaEngine.EditorServices` (`CasaEngine/InternalsVisibleTo.EditorServices.cs:3`).
- `SkinnedMeshComponent.SkeletonDefinition` et `CurrentModelPose` sont publics (`CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:215-217`) ; la pose de rendu interpolée est privée (`_renderPose`, l.24).

**Sample**
- `Projects/SkinnedAnimationSample` porte les `.vfx`, cutscenes et le monde de démonstration (`DemoWorld.world`, `CutsceneBindingComponent` l.151) ; il n'a pas de `.sound`. Les sources glTF d'un sample se génèrent par un script Python de `Tools/` (`Tools/generate-particle-events-sample.py`, mode d'emploi `Projects/SkinnedAnimationSample/README.md:91-95`).

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Un point d'attache est un nœud vide nommé du glTF, enfant d'un os ; il se cite par la clé `bone` existante. Aucun format ne change, aucune clé n'est ajoutée ni renommée (auteur, 2026-12-21). |
| D2 | L'aperçu montre les os et les points du modèle (auteur, 2026-12-21). |
| D3 | Les champs « Bone » des inspecteurs `.vfx` (ancre, `velocity_frame`) et des actions `PlaySound`, `PlayEffect`, `CameraShot`, `PlayCameraTrack` deviennent une liste des joints du modèle lié quand il est connu, avec repli en texte quand l'entité n'est liée qu'au `Play()` (auteur, 2026-12-21). |
| D4 | Le test qui fige « nœud vide cité par `PlaySound`/`PlayEffect` » est une tâche du plan (option donnée par l'auteur, 2026-12-21). |
| D5 | Un joint est un **os** quand `SkinPaletteIndex >= 0`, un **point** sinon. La liste affiche `name` pour un os et `name (point)` pour un point ; la valeur écrite est toujours le nom seul (coordinateur, 2026-12-21). |
| D6 | Liste stricte comme celle des entités (ADR-0136) : `(none)` écrit la valeur vide, une valeur que le modèle lié n'a pas reste telle quelle, marquée `(missing)`, jamais effacée. Pas de saisie libre quand une liste existe (coordinateur, 2026-12-21). |
| D7 | Les joints proposés sont ceux que le runtime lirait : maillage de `PreviewClipLookup.FindSkinnedMesh`, squelette `CurrentModelPose.Skeleton`, dans l'ordre du squelette. **Sans pose, pas de liste** (repli texte), comme le runtime qui échoue sans pose ; pas de repli sur `SkeletonDefinition` (coordinateur, 2026-12-21, après correction C3). |
| D8 | L'overlay lit la pose logique (`CurrentModelPose`), celle que `TryGetJointSource` résout, et la matrice `WorldMatrixWithScale` du maillage. Il est désactivé par défaut et persisté par une préférence de vue (`ShowJoints`, clé `show_joints`) (coordinateur, 2026-12-21). |
| D9 | Forme `targets` : un `bone` n'y est jamais valide (les validateurs exigent `target` seul). Quand `targets` n'est pas vide, aucune liste n'est proposée : le détail des cutscenes garde le champ texte de `eye.bone`/`focus.bone`, avec le message actuel du validateur ; l'inspecteur `.vfx` montre la ligne `bone` dès que `target` est rempli (`VisualEffectAssetInspectorPanel.cs:1490, 1510-1518`), même si `targets` l'est aussi (cas invalide signalé par le validateur, `VisualEffectValidator.cs:221-225`) : dans ce cas la ligne reste en texte, sans liste (correction C1, d'après `CutsceneValidator.cs:572-575` et `VisualEffectValidator.cs:232-241` ; réserve R2 de PV2). |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/model-attach-points`**, créée depuis `main` (`0a7d6145e`). Ne jamais committer sur `main`. Si `main` a bougé au lancement, s'arrêter et demander la base à l'auteur.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`, l'éditeur étant touché par presque toutes les tâches) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive (détail dans `AGENTS.md` et les règles par chemin).
- Propre au chantier : aucune ligne de `CasaEngine/Framework/**/Serialization/` ne change ; le runtime ne change que par l'extraction de T1.1 (même comportement, mêmes messages).

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, pas de nouvel avertissement.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout passe, nouveaux tests compris.
- Formats inchangés : `git diff 0a7d6145e -- CasaEngine/Framework/Cutscenes/Serialization CasaEngine/Framework/Effects/Serialization CasaEngine/Framework/Assets` vide hors T1.1 ; test aller-retour bit pour bit de T2.1 et T2.2 ; fichiers du sample existants inchangés (`git diff 0a7d6145e --stat -- Projects` ne montre que les fichiers ajoutés par T4.1 et la liaison du monde de démonstration).
- `python -I Tools/check_docs.py --strict` : propre.
- Smoke manuel (T4.3) : sample `SkinnedAnimationSample`, bouton « Joints » dans l'aperçu `.vfx` et dans l'aperçu de la cutscene, liste « Bone » ouverte, repli texte sans liaison.

---

## Phase 0 — Figer la voie existante et la décision

### ✅ T0.1 — Test : un nœud vide enfant d'un os de peau est cité par `PlaySound` et `PlayEffect`

- Objectif : figer D1 par le chemin complet, du glTF lu par `GltfRiggedModelReader` jusqu'à la position et la rotation lues par les actions.
- Fichiers : `CasaEngine.Tests/Cutscenes/AttachPointJointTests.cs` (nouveau ; nom à ajuster aux voisins).
- Étapes :
  1. Probe glTF en mémoire, sur le modèle de `GltfRiggedModelReaderTests.CreateUnnamedNodesGltfProbe` (l.1768-1800) : deux os de peau `root` → `arm` (une peau, un triangle pondéré), un nœud vide `tip_socket` enfant de `arm` avec translation et rotation non nulles, un clip qui tourne `arm`.
  2. Vérifier que `tip_socket` est un joint (`TryGetJointIndex`), que son `SkinPaletteIndex` vaut `-1`, et que la palette de skinning a le même nombre d'os sans lui.
  3. Sur une entité du monde de test (schéma de `PlaySoundAtEntityCutsceneActionTests`) : `PlaySound` `bone: "tip_socket"` part de `arm × décalage` ; avec `follow`, la voix suit le clip.
  4. `PlayEffect` `bone: "tip_socket"`, élément avec `inherit_bone_rotation` : position et rotation de l'élément = celles du nœud (tolérance 1e-5).
  5. Nom absent (`"tip_sockte"`) : l'action échoue avec le message actuel, qui nomme l'action, l'entité et l'os.
- Validation : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter AttachPointJointTests` vert ; aucun fichier hors test touché.
- Commit : `test(cutscenes): pin empty glTF child nodes as named attach joints`
- Note de validation (2026-12-21) : `AttachPointJointTests` vert (5 tests). Le lecteur range les os de peau dans la palette avec un os factice en tête : `FlatListToBoneNodes` vaut `DummyBone0`, `root`, `arm`, sans `tip_socket` (`SkinPaletteIndex = -1`). Aucun fichier hors test touché.

### ✅ T0.2 — ADR-0381

- Objectif : enregistrer D1 à D9 (`Proposed`).
- Fichiers : `docs/decisions/0381-editor-shows-and-lists-model-joints.md` (titre à ajuster), `docs/decisions/README.md`.
- Étapes :
  1. Skill `adr`, modèle `docs/decisions/template.md` : contexte (voie glTF existante, champs texte libres), décision (D1 à D9), conséquences (aucun format, repli texte, pose logique), alternatives écartées (points déclarés hors du glTF, clé `socket`, saisie libre à côté de la liste), équivalents modernes (voir « Équivalent moderne » ci-dessous).
  2. Ligne d'index.
- Validation : `bash Tools/check-docs.sh --strict` propre.
- Commit : `docs(decisions): record joints shown and listed by the editor`
- Note de validation (2026-12-21) : `bash Tools/check-docs.sh --strict` : 0 violation.

---

## Phase 1 — Services d'édition (sans GPU)

### ✅ T1.1 — Joints proposés pour une entité, `child_path` compris

- Objectif : une fonction unique qui donne les joints proposés pour une entité (D5, D7), réutilisée par les deux inspecteurs et par l'overlay.
- Fichiers : `CasaEngine.EditorServices/Cutscenes/PreviewJointLookup.cs` (nouveau, à côté de `PreviewClipLookup`) ; `CasaEngine/Framework/Effects/VisualEffectRuntime.cs` et un nouveau helper interne `CasaEngine/Framework/Effects/EffectChildPath.cs`, près de son seul usage runtime (O1) ; tests `CasaEngine.Tests/EditorServices/PreviewJointLookupTests.cs`.
- Étapes :
  1. Extraire la descente `child_path` de `VisualEffectRuntime.TryResolveTarget` (l.712-745) en `internal static bool EffectChildPath.TryResolve(Entity, string, out Entity, out string)` ; le runtime l'appelle avec les mêmes messages (O1). C'est le seul changement runtime hors test du chantier.
  2. `PreviewJointLookup.Collect(Entity? entity, string? childPath, List<PreviewJoint> joints)` : `PreviewJoint` = nom, index, `IsSkinBone` ; maillage par `PreviewClipLookup.FindSkinnedMesh` ; squelette `CurrentModelPose.Skeleton` seulement (D7) ; ordre du squelette ; rien quand l'entité, le chemin enfant, le maillage ou la pose manque. La liste est fournie par l'appelant (pas d'allocation par appel au-delà de son remplissage).
  3. `PreviewJoint.Label` : `name` ou `name (point)` (D5).
- Validation : tests unitaires (entité nulle, sans maillage, maillage sans pose → vide, chemin enfant ambigu ou absent, ordre, classement os/point) ; tests existants des ancres `child_path` (`VisualEffectRuntime`, ADR-0361) inchangés et verts ; les deux builds.
- Commit : `feat(editor): list the joints of a preview entity`
- Note de validation (2026-12-21) : `PreviewJointLookupTests` vert (entité nulle, sans maillage, sans pose, chemin enfant absent, ambigu ou invalide, ordre du squelette, os et points, maillage racine) ; suite complète `CasaEngine.Tests` verte, tests `VisualEffectRuntime` des ancres `child_path` compris (deux tests sensibles au temps, `OpenAlCallbackDeviceLossTests` et `CharacterControllerSolidTests`, ont échoué une fois sous la charge de la suite complète et passent seuls ; ils ne touchent pas ce chantier) ; `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` : 0 erreur. `EffectChildPath.TryResolve` ne contrôle pas le monde : `VisualEffectRuntime` garde son contrôle `IsChildInWorld` après l'appel.

### ✅ T1.2 — Sémantique « joint » des propriétés `bone` des actions

- Objectif : que les propriétés `bone` des cutscenes disent qu'elles désignent un joint, et de quelle entité.
- Fichiers : `CasaEngine.EditorServices/Cutscenes/CutsceneActionProperty.cs`, `CutsceneActionPropertyEditor.cs`, nouveau `CasaEngine.EditorServices/Cutscenes/CutsceneJointChoices.cs` ; tests `CasaEngine.Tests/EditorServices/Cutscenes/CutsceneJointChoicesTests.cs`.
- Étapes :
  1. Ajouter `CutsceneActionPropertySemantic.Joint` en fin d'énumération, `CutsceneActionProperty.EntityKey` (la clé de la propriété qui nomme l'entité) et `CutsceneActionProperty.TargetsKey` (la clé de la liste `targets` du même point, ou null), posés par un `JointOf(string entityKey, string? targetsKey = null)` interne.
  2. Poser `JointOf("entity")` sur `PlaySound.bone` et `PlayEffect.bone`, `JointOf("follow")` sur `PlayCameraTrack.bone`, `JointOf("eye.target", "eye.targets")` et `JointOf("focus.target", "focus.targets")` sur les `bone` des points de `CameraShot`.
  3. Vérifier que `CutsceneReferenceOptions.IsAssetReference(Joint)` reste faux et que `CutsceneRetarget` (`CutsceneRetarget.cs:20`) ne traite pas `Joint` comme une entité.
  4. `CutsceneJointChoices.Collect(World?, CutscenePreviewBinding, CutsceneActionData, CutsceneActionProperty, List<PreviewJoint>)` :
     - liste `TargetsKey` non vide → vide (D9) ;
     - un `$rôle` lié → l'`Entity` de `binding.Roles` (clé `CutsceneRoles.GetRoleName(text)`) directement, comme le runtime résout un rôle, sans passer par un nom ; elle n'est retenue que si elle est au premier niveau de `world.Entities`, comparée par référence, comme `IsEntityInWorld` du runtime (`CutsceneActionCoroutineFactory.cs:2624, 2628-2640`), sinon vide (réserve R1 de PV2) ;
     - un nom d'entité → l'entité du monde (même recherche que `CutsceneClipDurations.FindEntity`) ;
     - puis `PreviewJointLookup.Collect`.
- Validation : tests (les cinq propriétés portent la sémantique et les bonnes clés, `$rôle` lié, `$rôle` lié à une entité dont le nom est porté par une autre entité du monde → l'entité liée, `$rôle` lié à une entité enfant → vide (R1), nom d'entité direct, rôle non lié et entité absente → vide, `eye.targets` non vide → vide) ; les deux builds.
- Commit : `feat(cutscene-editor): mark bone properties as joints of their entity`
- Note de validation (2026-12-21) : `CutsceneJointChoicesTests` vert (cinq propriétés `Joint` avec leurs clés, seules propriétés `Joint`, `IsAssetReference` faux, `CutsceneRetarget.FindEntityProperty` garde `entity`, rôle lié préféré à une entité du même nom, rôle lié à une entité enfant → vide (R1), nom d'entité, `follow`, rôle non lié, entité absente, sans monde → vide, point de `CameraShot` sous `targets` → vide) ; `CutsceneActionPropertyMetadataTests` et `PlayCameraTrackFollowEditorTests` mis à jour (les `bone` passent de `Plain` à `Joint`) ; les deux builds : 0 erreur.

---

## Phase 2 — Listes dans les inspecteurs

### ✅ T2.1 — Liste « Bone » dans le détail des actions de cutscene

- Objectif : D3 et D6 pour les cinq propriétés de T1.2.
- Fichiers : `CasaEngine.Editor/Controls/CutsceneDetailsPanel.cs`, `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs` (accès au monde et à la liaison de l'aperçu) ; tests dans `CasaEngine.Tests/Editor/CutsceneReferenceRowsTests.cs` ou un voisin.
- Étapes :
  1. Dans `CreateChoiceProperty` (l.507-533), cas `Joint` : `CutsceneJointChoices.Collect` avec le monde et `Preview.Binding` ; liste vide → `null` (texte libre, comme aujourd'hui).
  2. Une branche `Joint` propre, pas le chemin `names` : elle garde les couples (libellé, nom) des joints, construit chaque choix en `CutsceneChoice(joint.Label, joint.Name)`, et relit la valeur courante en cherchant le nom parmi ces couples pour rendre le même libellé (`tip_socket (point)`), au lieu du `new CutsceneChoice(text, text)` du chemin `names` (l.576-579). `(none)` et `(missing)` comme le chemin existant : une valeur absente des joints reste telle quelle, marquée `(missing)`.
  3. Reconstruire la ligne `bone` quand ses choix peuvent changer : quand la propriété `EntityKey` (ou `TargetsKey`) de la même action change, et quand le monde d'aperçu ou sa liaison change (`RuntimeDisplayChanged` et rechargement de l'aperçu), même avec une action sélectionnée. Aujourd'hui ni `OnDocumentChanged` (simple `RefreshValues`, l.200-216) ni `OnRuntimeDisplayChanged` (seulement sans sélection, l.218-224) ne le font : ajouter une reconstruction ciblée de la catégorie de l'action dans ces deux cas, sans changer le reste.
  4. Test aller-retour : ouvrir un `.cutscene` du sample, choisir dans la liste la valeur déjà écrite, sauver : octets identiques.
- Validation : tests (liste présente avec un rôle lié à une entité à squelette, libellé `(point)` relu sur la valeur courante, `(missing)` gardé, texte libre sans liaison et avec `targets`, changement de `entity` → nouveaux choix, changement de monde d'aperçu avec l'action sélectionnée → nouveaux choix, octets identiques) ; les deux builds.
- Commit : `feat(cutscene-editor): pick bones from the joints of the bound model`
- Note de validation (2026-12-21) : `CutsceneJointRowsTests` vert (9 tests : rôle lié → liste avec `tip_socket (point)`, choix d'un point → nom seul, `(none)` vide la clé, `(missing)` gardé, texte sans monde d'aperçu ni liaison, point de `CameraShot` en liste sous `target` et en texte sous `targets`, `follow` de `PlayCameraTrack`, changement d'`entity` et changement de monde d'aperçu avec l'action sélectionnée → nouveaux choix, valeur déjà écrite choisie → document propre, octets identiques après sauvegarde) ; les deux builds : 0 erreur. Écart à l'étape 4 : aucun `.cutscene` des samples ne cite de `bone` (`rg '"bone"' Projects -g '*.cutscene'` vide) ; le test aller-retour ouvre un `.cutscene` écrit par le test. Le monde et la liaison de l'aperçu passent par `CutsceneAssetInspectorPanel.PreviewWorld` et `PreviewBinding`, avec un point d'injection `SetPreviewWorldForTests` pour les tests ; l'événement `PreviewWorldChanged` déclenche la reconstruction ciblée.

### ✅ T2.2 — Liste « Bone » dans l'inspecteur `.vfx`

- Objectif : D3 et D6 pour l'ancre d'élément et `velocity_frame`.
- Fichiers : `CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/VisualEffectPreviewViewport.cs` ; tests dans `CasaEngine.Tests/Editor/Inspector/VisualEffectAssetInspectorPanelTests.cs`.
- Étapes :
  1. `VisualEffectPreviewViewport.CollectStandInJoints(string? target, string? childPath, List<PreviewJoint>)` : une cible `$rôle` désigne la doublure (comme `VisualEffectPreviewPlayback`, l.180-188), puis `PreviewJointLookup.Collect` avec le `child_path` ; une cible nommée ou pas de doublure → vide.
  2. Une propriété de choix voisine de `PreviewClipProperty` (l.1947-2000), sans toucher à celle-ci (O3), pour `bone` de l'ancre (l.1510-1518) et de `velocity_frame` (l.1415-1418). Elle garde les couples (libellé, nom) comme T2.1 étape 2, et écrit par le même `AnchorProperty`/`FrameProperty` (historique, `ResetBonePoseSampleIfUnbound`).
  3. Repli : liste vide → la ligne texte actuelle, sans changement. Quand `anchor.Targets.Count > 0`, la liste est vide, donc repli texte, même si `target` est aussi rempli (D9, réserve R2 de PV2).
  4. Reconstruire l'inspecteur quand les choix peuvent changer : ajouter `rebuild: true` à `child_path` de l'ancre (l.1502-1507) et à `target` et `child_path` de `velocity_frame` (l.1408-1414), qui ne l'ont pas aujourd'hui ; `target` de l'ancre (l.1492-1498) et le changement de doublure (`ApplyPreviewEntity`, l.1067-1077) reconstruisent déjà. Un test par cas.
  5. Test aller-retour octets identiques sur un `.vfx` du sample.
- Validation : tests (liste avec doublure, `child_path` vers un enfant, cible nommée → texte, `targets` rempli à côté de `target` → texte (R2), `(missing)` gardé, libellé `(point)` relu, nouveaux choix après changement de `child_path` d'ancre, de `target` ou de `child_path` de `velocity_frame` et de doublure, octets identiques) ; les deux builds.
- Commit : `feat(vfx-editor): pick anchor bones from the joints of the stand-in`
- Note de validation (2026-12-21) : 7 nouveaux tests verts dans `VisualEffectAssetInspectorPanelTests` (liste avec doublure et libellé `(point)` relu, `(missing)` gardé, cible nommée, `targets` rempli à côté de `target` (R2) et absence de doublure → texte, `child_path` d'ancre → joints de l'enfant, `target` et `child_path` de `velocity_frame` → nouveaux choix, autre doublure → ses joints, `HandSparkPreview.vfx` du sample : choix de l'os déjà écrit → mêmes octets) ; tous les tests existants de l'inspecteur verts ; les deux builds : 0 erreur. `PreviewClipProperty` n'est pas touchée (O3) : la nouvelle `PreviewJointProperty` est à côté. La doublure passe par un point d'injection `SetStandInForTests` dans les tests.

---

## Phase 3 — Joints dans l'aperçu

### ✅ T3.1 — Overlay « Joints » de la vue standard

- Objectif : D2 et D8.
- Fichiers : `CasaEngine.Editor/Runtime/Overlays/EditorJointOverlayCollector.cs` et `EditorJointWireOverlayRenderer.cs` (nouveaux), `CasaEngine.Editor/Controls/WorldViewportPanel.cs`, `CasaEngine.Editor/Runtime/EditorPreferences.cs`, `CasaEngine.Editor/Runtime/EditorPreferencesSerializer.cs` ; tests `CasaEngine.Tests/Editor/JointOverlayTests.cs`.
- Étapes :
  1. Collecteur : pour chaque `SkinnedMeshComponent` d'une entité dessinée du monde montré, la pose logique et `WorldMatrixWithScale` ; produit des segments parent → enfant pour les os de peau et un repère (trois petits axes) pour les points ; listes gardées et vidées, boucles `for`, aucun LINQ ni closure (chemin chaud).
  2. Renderer sur le modèle d'`EditorHiddenEntityWireOverlayRenderer` : tableau de sommets fixe avec plafond, `DepthStencilState.None` pour voir les joints à travers la peau, `GraphicsStateGuard`, deux couleurs (os, point) et une troisième pour la mise en évidence de T3.2.
  3. Bouton « Joints » dans la barre de la vue, à côté de « Hid. », préférence `Viewport.ShowJoints` (défaut faux) ; clé `show_joints` dans `EditorPreferencesSerializer`, lue et écrite sur le modèle de `show_hidden_entities` (l.18, 53, 123) ; masqué pendant le Play si les overlays le sont (`ShowEditorOverlays`).
- Validation : tests du collecteur (comptes, classement, entité cachée ignorée), **aucune allocation par frame mesurée par `AllocationWindow`** sur collecte et remplissage des sommets (O5), test de la préférence (défaut, aller-retour, fichier sans la clé) ; les deux builds ; vue à l'œil en T4.3.
- Commit : `feat(editor): draw model joints in the viewport`
- Note de validation (2026-12-21) : `JointOverlayTests` vert (9 tests : un segment par os de peau qui a un parent, trois axes par point, pose logique lue comme les actions, entité cachée et ses enfants, maillage sans pose et monde absent ignorés, composant non premier et entité enfant montrés, **aucune allocation mesurée par `AllocationWindow`** sur collecte et remplissage après croissance des listes, couleurs os et point, plafond du tableau, préférence fausse par défaut, aller-retour, fichier sans la clé) ; les deux builds : 0 erreur. Le lecteur glTF ajoute le nœud racine `__GltfRoot__` (`SkinPaletteIndex = -1`) : il est dessiné comme un point et sert de parent aux os racines, qui reçoivent donc un segment depuis l'origine du modèle. La troisième couleur, de mise en évidence, arrive avec T3.2. Vue à l'œil en T4.3.

### ✅ T3.2 — Joints cités mis en évidence

- Objectif : voir sur le modèle le point qu'une action ou un élément cite.
- Fichiers : `CasaEngine.Editor/Controls/WorldViewportPanel.cs`, `EditorJointOverlayCollector.cs`, `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs` (ou le document qui tient la vue de l'aperçu), `CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs` ; tests.
- Étapes :
  1. `WorldViewportPanel.SetHighlightedJoints(...)` : une liste gardée de couples (maillage, index de joint), vidée à chaque changement.
  2. Cutscene : à la sélection d'une action, les joints de ses propriétés `Joint` résolus par T1.2.
  3. `.vfx` : à la sélection d'un élément, les joints de son ancre et de son `velocity_frame` sur la doublure.
  4. La mise en évidence se dessine même bouton « Joints » éteint (O4).
  5. Refaire la résolution des joints mis en évidence quand l'aperçu `.vfx` rouvre sa doublure (`ApplyPreviewEntity` → `SetStandIn` + `OpenPreview`, l.1067-1077, et chaque remise à zéro de la doublure par `ResetStandIn`), quand l'aperçu de la cutscene change de monde ou de liaison, et quand la propriété citée change : un couple (maillage, index) d'une doublure ou d'un monde remplacé n'est jamais dessiné.
- Validation : tests (sélection → joints mis en évidence, désélection → vide, joint absent → rien, doublure reconstruite → joints résolus sur la nouvelle doublure et aucune référence à l'ancienne, monde d'aperçu changé → idem) ; les deux builds ; vue à l'œil en T4.3.
- Commit : `feat(editor): highlight the joints the selection cites`
- Note de validation (2026-12-21) : 9 nouveaux tests verts : `JointOverlayTests` (croix de la couleur de mise en évidence dessinée bouton éteint, segment depuis le parent pour un os de peau, maillage hors du monde, caché ou index absent → rien, place des lignes mises en évidence gardée dans un tableau plein, aucune allocation mesurée par `AllocationWindow` avec mise en évidence) ; `CutsceneJointRowsTests` (action sélectionnée → ses joints, `focus` sous `targets` → rien, nom absent → rien, désélection → vide, `bone` changé et monde d'aperçu changé → résolus de nouveau, sans le maillage de l'ancien monde) ; `VisualEffectAssetInspectorPanelTests` (élément sélectionné, ou une de ses lignes → joints de l'ancre et de `velocity_frame` sur la doublure, autre sélection → vide, `bone` changé, doublure remplacée → nouvelle doublure sans référence à l'ancienne, doublure sans ces joints ou absente → vide, ancre sous `targets` ou sur une entité nommée → seule `velocity_frame`). Suite complète `CasaEngine.Tests` : 13 565 tests verts ; les deux builds : 0 erreur. La vue ne dessine un joint mis en évidence que si son maillage est rencontré dans le monde qu'elle montre ; l'inspecteur `.vfx` résout de nouveau à chaque nouvelle doublure (comparaison par référence à chaque `Update`, après le pas de l'aperçu, qui peut la refaire). Vue à l'œil en T4.3.
- Correction après lancement de l'éditeur (2026-12-21) : l'aperçu de cutscene crée sa vue avec `ShowEditorOverlays = false`, qui n'a pas de passe d'overlay vectoriel : ni les joints ni la mise en évidence n'y étaient dessinés (D2). Une vue sans overlays d'éditeur dessine maintenant ses joints par un `IPostUIOverlay` après son interface, comme le voile de fondu, sans changer son pipeline (passer à `OverlayViewPipeline` aurait changé l'image de l'aperçu : SSAO et FXAA coupés, interface tonemappée). L'aperçu `.vfx` a déjà la passe vectorielle. Seule la vue monde principale a la barre et le bouton « Joints » ; les aperçus suivent la même préférence (ADR-0091). Le bouton passe à 64 px : « Joints » était tronqué. Validation : les deux builds, tests ciblés verts, captures de l'éditeur (T4.3).

---

## Phase 4 — Sample, docs, recette

### ✅ T4.1 — Sample de recette

- Objectif : un cas complet, jouable dans l'éditeur, qui montre un point et sa liste.
- Fichiers : `Tools/generate-attach-points-sample.py` (nouveau) ; dans `Projects/SkinnedAnimationSample` : `Models/AttachPoints/` (glTF, `.model`), `Entities/AttachPointRig.entity`, `Effects/AttachPointSpark.vfx`, `Cutscenes/AttachPoints.cutscene`, liaison dans `DemoWorld.world` (O6), `Audio/` si O7 = (a), `AssetInfos.json`, `README.md`.
- Étapes :
  1. Le script écrit un glTF texte : deux os de peau qui se balancent par un clip intégré, un nœud vide `tip_socket` enfant de l'os du bout avec un décalage et une rotation visibles ; un `.model` sans squelette séparé (clips intégrés, `SkinnedMesh.cs:89-94`).
  2. `.vfx` : élément ancré sur `$target`, `bone: "tip_socket"`, `inherit_bone_rotation` ; cutscene à rôle `$target` : `PlayClip`, `PlayEffect` et `PlaySound` (O7) sur `tip_socket`, `CameraShot` dont le `focus` suit `tip_socket`.
  3. Import et identifiants stables comme `generate-particle-events-sample.py` (README l.91-95) ; section du README : ouvrir, activer « Joints », sélectionner une action, ouvrir la liste « Bone ».
- Validation : la cutscene et l'effet jouent dans l'éditeur ; `git diff 0a7d6145e --stat -- Projects` ne montre que des ajouts et la liaison du monde.
- Commit : `feat(samples): add an attach point rig with a joint-picked effect and cutscene`
- Note de validation (2026-12-21) : `AttachPointSampleDataTests` vert (rig : `tip_socket` point sous `arm`, déplacé par `Swing` ; entrées du catalogue et références croisées ; effet valide, deux éléments sur `tip_socket` avec la rotation du nœud ; cutscene valide, ses trois lignes `bone` listent `tip_socket (point)` sur le rig lié). Éditeur lancé par l'automatisation : la cutscene ouvre `DemoWorld.world` (« Automatic (DemoWorld.world) »), joue sans échec (`Preview state: Playing, failure=''`), le bras tourne, le marqueur et les étincelles de l'effet sont sur `tip_socket`. Le bip n'est pas entendu en automatisation (« no clip provider is wired ») ; le suivi du son est couvert par T0.1. L'aperçu du `.vfx` seul avec la doublure demande un choix dans l'interface : recette T4.3. `git diff 0a7d6145e --stat -- Projects` : ajouts, la liaison du monde et le README. Écarts : le script n'a qu'une phase, sans import par le Content Browser, car `ModelLoader` lit un `.gltf` et le `.model` le cite directement (clips intégrés, sans `.skeleton`) ; `DemoWorldSampleDataTests` vérifie les deux liaisons et `CutsceneSaveTests` compte 23 fichiers `.cutscene` ; le premier lancement a montré des faces à l'envers (rig noir), ordre des sommets corrigé et vérifié par calcul dans le script. Suite complète `CasaEngine.Tests` verte hors un test d'allocation hors chantier (`CharacterControllerMovementObstacleTests`, vert seul) ; les deux builds : 0 erreur.

### ✅ T4.2 — Documentation

- Objectif : dire comment déclarer un point (nœud vide du glTF) et comment l'éditeur le montre et le propose.
- Fichiers : `docs/editor/cutscene-editor.md`, `docs/engine/visual-effects.md`, `docs/editor/world-viewport-hidden-entities-and-up-axis.md` (ou un voisin de la vue), en-têtes `Verified against` mis à jour ; `docs/engine/demos-check-notes.md` si le sample y est listé.
- Étapes :
  1. Paragraphe « Attach points » : nœud vide nommé enfant d'un os, TRS = décalage, cité par `bone` ; contrainte du squelette séparé (`RiggedModel.cs:818-829`) ; noms uniques.
  2. Bouton « Joints », couleurs, mise en évidence ; liste « Bone », `(point)`, `(missing)`, repli texte.
- Validation : `bash Tools/check-docs.sh --strict` propre.
- Commit : `docs(editor): document attach point nodes and the joint picker`
- Fait : nouvelle page `docs/editor/world-viewport-joints-and-attach-points.md` (points d'attache, bouton « Joints », liste « Bone », repli texte), indexée dans `docs/editor/README.md` ; renvois et en-têtes `Verified against` mis à jour dans `cutscene-editor.md`, `visual-effects.md`, `editor-preferences.md` (clé `viewport.show_joints`). `demos-check-notes.md` ne liste pas ce sample : inchangé.

### ✅ T4.3 — Recette de l'auteur avec captures

- Objectif : validation visuelle par l'auteur.
- Sources : éditeur lancé avec `--remote`, captures par la commande de capture de la vue (`docs/editor/editor-remote-control.md`).
- Étapes :
  1. Captures : (1) aperçu `.vfx` de `AttachPointSpark.vfx` avec la doublure `AttachPointRig`, « Joints » activé, os et `tip_socket` distincts ; (2) même vue, élément sélectionné, `tip_socket` mis en évidence et l'étincelle dessus ; (3) liste « Bone » ouverte dans l'inspecteur `.vfx` ; (4) aperçu de `AttachPoints.cutscene` dans le monde de démonstration, action `PlaySound` sélectionnée, liste ouverte ; (5) même action sans liaison (autre monde ou liaison retirée dans une copie) : champ texte.
  2. Captures rangées dans le rapport de fin, pas dans le dépôt (O8).
- Validation : 🧪 jusqu'à l'accord de l'auteur.
- Commit : `docs(tasks): record joint picker recipe`
- Fait (en attente de l'auteur) : captures 4, 5, la vue du monde avec « Joints » et deux images de l'aperçu de cutscene en lecture (0,6 s et 1,0 s, `tip_socket` et l'étincelle suivent le bras) dans `D:/development/r7-runs/joint-picker-20261221/`, avec un `README.md` qui dit ce que montre chaque capture ; prises par les options de capture de la ligne de commande (`--cutscene-select-action`, `--cutscene-preview-seek`, `--screenshot-out`), qui suffisaient sans `--remote`. La liste de la capture 4 est fermée : l'automatisation n'ouvre pas une liste déroulante. Les captures 1 à 3 (aperçu `.vfx`) ne sont pas automatisables, l'entité d'aperçu se choisit dans l'inspecteur et n'est pas enregistrée : étapes pour l'auteur dans ce `README.md`.
- Recette de l'auteur du 2026-12-21, faite sur les captures du vérificateur (`D:/development/r7-runs/joint-picker-20261221/verify/`), citée mot pour mot : « Recette OK, fusionne — Avant la fusion : les deux tests manquants, l'intégration de main afb2c59a5 et les tests relancés. Ensuite, fusion dans main du moteur, en local, sans pousser. »
- Décision de l'auteur du 2026-12-21 sur `__GltfRoot__`, listé comme point parce que la scène glTF de l'exemple avait deux nœuds de premier niveau, citée mot pour mot : « Corriger l'exemple (Recommandé) — Le glTF de l'exemple n'a plus qu'une racine, donc __GltfRoot__ disparaît de la liste. Aucun code ne change. » Fait en `46e5ca6a6` (`body` sous `root`) ; listes refaites dans `D:/development/r7-runs/joint-picker-20261221/single-root/` : `(none)`, `root`, `arm`, `tip_socket (point)`, `body (point)`.
- Les deux tests manquants relevés par la vérification, faits en `86163cf9a`, chacun prouvé par sa mutation : maillage qui connaît son squelette sans pose → liste vide (repli sur `SkeletonDefinition` tué) ; mise en évidence résolue de nouveau quand l'aperçu `.vfx` recrée la doublure lors d'un rejeu (test GPU ; retrait du contrôle par référence dans `Update`, seul ou avec celui de `FlushPendingRefresh`, tué).

---

## Équivalent moderne

- Unity : un point est un `Transform` enfant d'un os, créé dans l'outil de modélisation ou dans l'éditeur ; les champs qui le visent prennent une référence d'objet. Connu ; c'est la forme de D1.
- Godot : `BoneAttachment3D` suit un os choisi dans une liste des os du `Skeleton3D` ; l'import glTF place sous un tel nœud un nœud non-joint enfant d'un os. Comportement de l'importeur connu de mémoire, sans doc citée ici : à vérifier avant de l'écrire dans l'ADR.
- Unreal : les sockets s'ajoutent et se déplacent dans l'éditeur de squelette, et les champs de socket des notifies et composants sont des listes des sockets et os du maillage. Import de sockets depuis le fichier source (préfixe `SOCKET_` en FBX) : convention non vérifiée ici, **inconnu**.
- Écart assumé : ce chantier ne crée ni ne déplace un point dans l'éditeur ; le point vient du fichier source (outil de modélisation ou convertisseur). C'est le choix de l'auteur (format inchangé).

## Points ouverts

Tous tranchés en (a) par le coordinateur le 2026-12-21, par délégation de l'auteur, sur recommandation de la vérification du plan. Un point nouveau découvert pendant l'exécution passe la tâche en ⚠️ Blocked.

| Réf | Sujet | Tranché | Tâche concernée |
|---|---|---|---|
| O1 | Descente `child_path` | (a) l'extraire du runtime en helper interne `CasaEngine/Framework/Effects/EffectChildPath.cs`, près de son seul usage runtime, mêmes messages, couvert par les tests ADR-0361 ; seule exception runtime hors test du chantier. Écarté : (b) la recopier dans `CasaEngine.EditorServices`. | T1.1 |
| O2 | Libellé d'un point | (a) `name (point)` dans la liste, valeur = nom (D5). Écarté : (b) groupes « Bones » et « Points ». | T1.1, T2.1, T2.2 |
| O3 | Propriété de choix `.vfx` | (a) une classe voisine de `PreviewClipProperty`, sans toucher à celle-ci. Écarté : (b) généraliser `PreviewClipProperty`. | T2.2 |
| O4 | Mise en évidence | (a) dessinée même bouton « Joints » éteint. Écarté : (b) seulement bouton allumé. | T3.2 |
| O5 | Mesure de non-allocation de l'overlay | (a) `CasaEngine.Tests/AllocationWindow.cs`, déjà utilisé par des tests d'éditeur, imposé en T3.1. Écarté : (b) relecture seule. | T3.1 |
| O6 | Liaison de la cutscene du sample | (a) une entité `AttachPointRig` et un `CutsceneBindingComponent` de plus dans `DemoWorld.world`. Écarté : (b) un monde de démonstration dédié. | T4.1 |
| O7 | Son du sample | (a) le script génère un court bip synthétique en WAV et son `.sound` (fait pour ce dépôt, MIT). Écarté : (b) pas de `PlaySound` dans le sample. | T4.1 |
| O8 | Captures | (a) hors dépôt, jointes au rapport. Écarté : (b) dans `docs/`. | T4.3 |
| O9 | Pose de l'overlay quand l'aperçu interpole le rendu (ADR-0350) | (a) pose logique (D8), écart d'au plus un pas noté en recette. Écarté : (b) exposer la pose dessinée de `SkinnedMeshComponent`. | T3.1 |
| O10 | Labels de nom en 3D | (a) pas de label dans ce chantier ; la liste et la mise en évidence suffisent. Écarté : (b) labels par une couche MGUI (chantier à part). | T3.1 |

## Hors périmètre

- Créer, renommer, déplacer ou supprimer un point dans l'éditeur, ou écrire dans un glTF.
- Toute clé nouvelle ou renommée (`socket`, `attach_point`) et tout changement de format ou de résolution au runtime.
- Les points d'un modèle à squelette séparé : l'éditeur les montre s'ils sont dans le `.skeleton`, il ne les y ajoute pas.
- Le validateur statique des cutscenes et effets : une entité n'est connue qu'au `Play()`, la vérification d'un joint reste celle du démarrage de l'action.
- Les labels texte en 3D (O10 b).
