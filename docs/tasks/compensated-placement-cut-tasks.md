# Plan agent IA — Coupe d'un placement compensé par l'animation

Choix de l'auteur du 2026-12-21 : **« (b) Règle générique moteur — Le moteur détecte seul tout placement compensé par l'animation »**. Ce plan applique ce choix, il ne le rediscute pas. Décision à écrire : **ADR-0352** (réservée). Plan à approuver ; aucune modification de code avant l'approbation et l'accord de lancement de l'auteur.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Un directeur de cutscene qui dessine ses entités sur une horloge de rendu (ADR-0304, ADR-0321 à ADR-0323) peut, au même pas, poser la racine d'une entité par un geste de durée nulle (`MoveBy`, `RestoreTransform`, `FaceEntity`, `MoveRelative` de durée nulle) et lancer un `PlayClip` dont le squelette compense ce déplacement. Par exemple, la racine avance d'environ 1,2 m et la pose recule d'autant : le corps visible bouge à peine.

Aujourd'hui le moteur coupe la racine seule. Pendant tout l'intervalle qui suit, il dessine la nouvelle racine avec le squelette qui va encore de l'ancienne pose à la nouvelle : au début de l'intervalle, l'écart vaut tout le déplacement de la racine.

Ce chantier livre une règle du moteur, sans option et sans format nouveau :
- au pas d'un geste de durée nulle, chaque modèle à squelette de l'entité placée juge seul si sa nouvelle pose compense le saut de la racine ;
- s'il le compense, la racine **et** le squelette sont coupés : le corps est dessiné à la clé du nouveau pas pendant tout l'intervalle, dans les deux modes de capture, avec ses valeurs de matériau et sa visibilité ;
- sinon rien ne change : la racine seule est coupée, comme aujourd'hui.

Sans horloge, le moteur ne change pas, bit pour bit. Une démo de recette montre le cas avant et après. Ce que le chantier ne livre pas est dans « Hors périmètre ».

## Modern equivalent

- **Godot.** La [documentation de l'interpolation physique](https://docs.godotengine.org/en/stable/tutorials/physics/interpolation/using_physics_interpolation.html) demande d'appeler `reset_physics_interpolation()` après un placement : les transformations d'avant et d'après deviennent égales, sans glissade, et un mauvais ordre des appels donne des traînées. C'est l'équivalent de la coupe de la racine qu'ADR-0323 fait déjà. **Inconnu** : je n'ai pas trouvé de règle documentée de Godot pour la pose d'un `Skeleton3D` à ce moment-là, ni de détection automatique d'un placement.
- **Unity.** La [référence de `Rigidbody.MovePosition`](https://docs.unity3d.com/2019.3/Documentation/ScriptReference/Rigidbody.MovePosition.html) renvoie à `Rigidbody.position` pour déplacer un corps « with no intermediate positions being rendered », c'est-à-dire pour une téléportation sous interpolation. Le root motion de l'`Animator` (`applyRootMotion`, `OnAnimatorMove`) porte le déplacement dans le clip et l'applique au transform : le corps et sa racine ne se séparent pas. **Inconnu** : je n'ai pas relu ici la documentation du root motion, et je n'ai trouvé aucune détection automatique d'une téléportation compensée par l'animation.
- **Unreal.** `SetActorLocation` prend un [`ETeleportType`](https://dev.epicgames.com/documentation/unreal-engine/API/Runtime/Engine/ETeleportType) (`None`, `TeleportPhysics`, `ResetPhysics`) : c'est l'appelant qui dit qu'il téléporte. Le root motion d'un montage est extrait du clip et appliqué à la capsule. **Inconnu** : comme pour Unity, ce point du root motion n'a pas été relu ici, et je n'ai trouvé aucune détection automatique.

**Conclusion pour CasaEngine.** Les trois moteurs laissent l'appelant dire qu'il téléporte, et la voie moderne d'un déplacement porté par l'animation est le root motion, où le cas ne se pose pas. Aucun ne documente de règle qui juge seule qu'une téléportation est compensée par le squelette. L'auteur a choisi une règle générique du moteur (D1). La règle proposée (D2 à D5) mesure ce que voit le joueur, le saut du corps dessiné, et ne coupe le squelette que si cela réduit nettement ce saut. **Écart assumé** : c'est une règle propre à CasaEngine, sans équivalent documenté. Elle s'ajoute à la coupe de la racine, qui reste l'équivalent de `reset_physics_interpolation()`.

## État vérifié du dépôt (2026-12-21)

- Base `main` `0a7d6145e`, branche `chantier/compensated-placement-cut`, worktree `D:/development/repo/CasaEngineMonogame-placement-cut`. Arbre propre à la création.
- **Remise de la racine seule.** `ResetIfPlacement` (`CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:1150-1157`) appelle `root.ResetTransformInterpolation()` quand le geste dure 0 s, que le directeur a une horloge et que la racine est sur cette horloge. Le commentaire dit : « Only the transform: a clip posed on the same step keeps its own render pose ». Elle est appelée pour `FaceEntity` (`:633`), `MoveRelative` (`:670`, s'il bouge), `MoveBy` (`:724`, s'il bouge ou tourne) et `RestoreTransform` (`:776`), après l'écriture de la valeur exacte.
- **Ordre dans un pas.** Les actions d'un pas s'exécutent dans l'ordre de la séquence. Un `PlayClip` qui suit le geste dans le même pas pose sa clé après la remise : `ClipDrive.Pose` donne `SetRenderAnimationTime(clé k)` (`:1135-1140`), et l'état garde le milieu du pas (`:1116`). Le commit de l'horloge vient après tous les pas de l'image (ADR-0323, contrat de l'hôte).
- **`ResetTransformInterpolation`** (`SceneComponent.cs:624-631`) remet `LocalTransformRenderState` (avant = après = logique, `LocalTransform.cs:218-225`), puis la visibilité dessinée (`EntityVisibilityRenderState.Reset`). Le squelette n'est pas touché.
- **`ResetInterpolation()`** (public, `SceneComponent.cs:576-580`) remet aussi chaque `SkinnedMeshComponent` de l'entité par `ResetRenderPose` → `SkinnedMeshRenderPose.Reset()` (`SkinnedMeshComponent.cs:867-875`). Elle est utilisée par `Teleport` (`CharacterControllerComponent.WalkMesh.cs:105`), `VisualEffectRuntime` (`:1031`) et l'arrivée d'un nouveau runtime synchrone (`SkinnedMeshComponent.cs:549`).
- **`SkinnedMeshRenderPose.Reset()`** (`SkinnedMeshRenderPose.cs:206-230`).
  - En capture synchrone, elle capture tout de suite la pose (au temps de rendu donné s'il existe), copie courant → précédent et valeurs, puis consomme le temps de rendu. Le `CaptureStep` du commit suivant avance « précédent » sur cette pose et capture « courant » sans temps de rendu, donc à la pose de logique du milieu du pas (`:177-186`, `:285-293`).
  - Le test `SynchronousReset_CapturesThePlacementAndConsumesItsRenderTime` (`CasaEngine.Tests/Animation/SkinnedMeshRenderPoseTests.cs:676-698`) fixe ce comportement.
  - Appelée au milieu d'un pas, avant le `PlayClip` du même pas, elle capturerait en synchrone **l'ancienne** pose : elle ne convient donc pas à une règle déclenchée par le geste.
  - En capture différée, elle marque une remise en attente. `Flush` la fait à la première image, au temps de rendu du pas (`:245-261`) : la pose est figée à la clé.
- **Valeurs et visibilité (ADR-0351).** `SkinnedMeshRenderPose` garde P et L de sept valeurs de matériau ; `Reset` les rend égales (`_previousValues = _currentValues`). `TryGetDrawnMaterialValues` applique d'abord la capture en attente (`Flush`, `:111-122`). La visibilité dessinée de la racine est capturée au commit par `EntityVisibilityRenderState`, avec la transformation de la racine.
- **Démos.** `CutsceneManualClockDemo` (directeurs à pas, horloge de rendu, `Soldier.glb`) et la variante `CASAENGINE_VFX_RENDER_CLOCK_SAMPLE` d'`EffectAssetDemo` (horloge avancée par la démo, rendu figé à un `Alpha` donné) existent. `AnimationClip`, `JointAnimationTrack` et `RiggedModel.OverrideRuntimeAnimationAssets` sont publics : une démo peut construire un clip compensé dans son code.
- **Tests existants à garder verts** : `ManualClockRenderInterpolationTests` (`AGestureOfNoDuration_IsDrawnAtItsNewPlace`, `AGesture_IsDrawnBetweenItsSteps`…), `SkinnedMeshRenderPoseTests` (dont `CreateCompensatedActor` : une racine à −6 compensée par un joint à +6), `SkinnedMaterialRenderClockTests`, `RenderInterpolationClockTests`.

## Décisions verrouillées

D1 est le choix de l'auteur. D2 à D8 sont des propositions du rédacteur, que l'approbation du plan verrouille. Les points O1 à O3 en précisent les valeurs.

| Réf | Décision |
|---|---|
| D1 | Choix de l'auteur (2026-12-21) : règle générique du moteur, qui détecte seul tout placement compensé par l'animation. |
| D2 | *Proposée.* **Déclencheur.** Seul un geste de durée nulle qui passe aujourd'hui par `ResetIfPlacement` déclenche la règle, avec les mêmes conditions : directeur avec horloge, racine sur cette horloge. Au moment du geste, après l'écriture de la valeur exacte et **avant** la remise de la racine, chaque `SkinnedMeshComponent` de l'entité qui a une pose de rendu sur cette horloge note le placement : la racine dessinée avant (l'état courant de `LocalTransformRenderState`, celui du dernier commit), la racine posée (la logique à cet instant) et la matrice du modèle dans le repère de la racine. Le parcours est celui de `RefreshSkinnedRenderPoses`. Si plusieurs gestes tombent au même pas, la racine d'avant reste celle du premier et la racine posée devient celle du dernier. La remise de la racine elle-même ne change pas. Les remises publiques (`ResetInterpolation`, `Teleport`) ne changent pas. |
| D3 | *Proposée.* **Détection, à la capture de la pose du pas** : au commit en capture synchrone, au `Flush` en capture différée, une fois la pose du pas lue (à sa clé). Pour chaque joint j, en repère du parent de la racine : `a_j` est le joint dessiné à la fin de l'intervalle précédent (pose précédente, racine d'avant) ; `b_j` est le joint dessiné au début de l'intervalle avec la coupe de la racine seule (pose précédente, racine posée) ; `c_j` est le joint avec la coupe complète (pose du pas, racine posée). `e_racine` est la mesure de `b − a` (le saut que dessine la règle actuelle) et `e_coupe` celle de `c − a` (le saut du corps si on coupe tout). **Le placement est compensé** si `e_racine` dépasse un seuil minimal **et** si `e_coupe ≤ r × e_racine`. Mesure, seuil minimal et rapport `r` : O1 à O3. Le calcul se fait une fois par placement noté, jamais par image. |
| D4 | *Proposée.* **Coupe complète.** Si le placement est compensé : précédent = courant pour les joints, P = L pour les sept valeurs de matériau, et P = L pour la visibilité dessinée de la racine. Le corps est dessiné à la clé k du pas sur tout l'intervalle, **dans les deux modes de capture** : rien n'est consommé avant la capture, donc la capture synchrone ne rattrape pas un demi-pas. Au commit suivant, il va de la clé k à la clé k+1 comme d'habitude. En capture différée, une lecture de la visibilité dessinée de la racine applique d'abord la capture en attente de ses poses notées, comme `TryGetDrawnMaterialValues` le fait pour les valeurs. Ainsi la visibilité suit la décision dès la première image. |
| D5 | *Proposée.* **Non compensé : rien ne change.** La racine seule reste coupée au geste, et la visibilité reste remise au geste, comme aujourd'hui. Le squelette, les valeurs et la visibilité gardent leurs états. Le dessin est identique, bit pour bit, à celui de `0a7d6145e`. Un geste qui ne déplace aucun joint (`e_racine` sous le seuil minimal) n'est pas compensé. |
| D6 | *Proposée.* **Sans horloge, bit pour bit.** `ResetIfPlacement` ne fait rien sans horloge : aucune note, aucun calcul. Ne changent pas non plus : les directeurs sans horloge, l'aperçu de l'éditeur (sans horloge), les traces, événements, états des clips et poses de logique. La pose d'ancrage (ADR-0333) et les lectures hors du scope de rendu ne changent pas. Seuls changent le dessin et ce que lit le joint dessiné (`TryGetDrawnJoint`, ADR-0342), et seulement pour un placement compensé. |
| D7 | *Proposée.* **Coût.** La note tient dans des champs de la pose de rendu : un booléen et des matrices. Le tampon des positions de joints (`Vector3[nombre de joints]`) est alloué avec la pose de rendu. Le calcul réutilise `_drawnLocal` et `_drawnModel`, puis invalide le dessin mis en cache. Ni pas, ni commit, ni image n'allouent ; le parcours des composants se fait en boucles `for`. |
| D8 | *Proposée.* **Décision par modèle.** Chaque `SkinnedMeshComponent` décide seul. Des modèles qui partagent le clip et le squelette décident de même ; un cas mixte est une limite écrite dans l'ADR-0352. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/compensated-placement-cut`**, créée depuis `main` `0a7d6145e`. Ne jamais committer sur `main`. Si `main` a bougé au lancement, demander la base à l'auteur.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.
- **Noms.** Ni le plan, ni l'ADR, ni le code, ni les commits, ni la démo ne nomment un jeu, une décompilation ou un projet hôte, ni ses attaques, personnages ou scripts. Contrôle avant chaque commit sur le diff, par un motif large.
- **Verrou de l'hôte.** Si l'auteur fournit un verrou de build partagé, l'attendre avant tout build, test ou lancement de démo, et fermer ce qui a été lancé.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : sans erreur ni nouvel avertissement dans les fichiers touchés.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : suite complète verte, nouveaux tests compris ; les tests de caractérisation de T0.1 inchangés jusqu'à la fin.
- `bash Tools/check-docs.sh --strict` : aucune violation.
- Démo de T0.2 lancée avant et après la règle : planche figée au même `Alpha` des deux côtés (T2.1).

---

## Phase 0 — Référence et démo d'avant

### ⏳ T0.1 — Tests de caractérisation de ce qui ne doit pas changer

- Objectif : figer, avant toute modification, le dessin des cas que D5 et D6 gardent, pour prouver ensuite qu'ils ne bougent pas.
- Fichiers : `CasaEngine.Tests/Cutscenes/ManualClockPlacementCutTests.cs` (nouveau), outils de test repris de `ManualClockRenderInterpolationTests` et de `SkinnedMeshRenderPoseTests` (sans les modifier, ou par une petite extraction locale si nécessaire).
- Étapes :
  1. Construire un acteur à un ou deux joints et deux clips sur un directeur à 15 pas/s avec horloge, en capture synchrone et en capture différée (`[Theory]`).
  2. **Non compensé, translation** : `MoveBy` de durée nulle, puis `PlayClip` d'un clip qui ne compense pas, au même pas. Relever racine et joint dessinés à α = 0, ¼, ½, ¾, 1 sur l'intervalle de la coupe et sur le suivant, et les figer comme attendus.
  3. **Lacet seul non compensé** : `FaceEntity` et `RestoreTransform` de rotation de durée nulle, même relevé.
  4. **`MoveRelative` de durée nulle** et **même clip continué** (pas de changement de clip), même relevé.
  5. **Sans horloge** : même séquence sur un directeur sans horloge ; dessin = logique, trace (événements, pas de fin, état des clips) identique.
- Validation : `dotnet test --filter ManualClockPlacementCutTests` vert à `0a7d6145e` ; suite complète verte.
- Commit : `test(cutscenes): characterize zero-duration placements on a render clock`

### ⏳ T0.2 — Démo de recette, dans l'état d'avant

- Objectif : faire voir à l'auteur un placement compensé, un placement non compensé et un lacet seul, d'abord avec le comportement actuel.
- Fichiers : variante d'une démo existante selon O4 (recommandé : `CasaEngine.Demos/Demos/CutsceneManualClockDemo.cs`, variante choisie par une variable d'environnement), [notes de démo](../engine/demos-check-notes.md).
- Étapes :
  1. Trois acteurs côte à côte, sur un directeur à 15 pas/s et une horloge que la démo avance elle-même (`AdvancesWithWorld = false`), en capture différée, plus un quatrième en capture synchrone sur le cas compensé.
  2. **Compensé** : un clip construit dans le code de la démo à partir d'un clip du modèle, dont le joint racine est décalé de −D à la clé 0, joué au pas d'un `MoveBy` de +D et de durée nulle. **Non compensé** : le même `MoveBy` avec un clip sans décalage. **Lacet seul** : `FaceEntity` de durée nulle avec le clip d'origine.
  3. Commandes, sur le modèle de la variante `CASAENGINE_VFX_RENDER_CLOCK_SAMPLE` d'`EffectAssetDemo` : **S** fige la logique et le rendu à un `Alpha` donné (variable d'environnement), **R** avance d'un pas puis fige de nouveau, **Espace** rejoue. Une ligne à l'écran donne `Alpha`, le pas dessiné et, par acteur, l'écart dessiné du corps à l'image d'avant le placement.
  4. Capture « avant » figée à α = 0, ¼ et ½ du pas du placement, dans ce commit, puisque la règle n'existe pas encore. Planches hors dépôt.
- Validation : démo lancée ; captures « avant » faites ; le cas compensé montre l'écart de la règle actuelle. Build des deux solutions.
- Commit : `feat(demos): show zero-duration placements compensated by a clip`

---

## Phase 1 — Règle

### ⏳ T1.1 — Note de placement et décision dans la pose de rendu

- Objectif : D3, D4 (joints et valeurs), D5 et D7 dans `SkinnedMeshRenderPose`, sans branchement aux cutscenes.
- Fichiers : `CasaEngine/Framework/Animations/SkinnedMeshRenderPose.cs`, `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs` (méthode interne qui transmet la note), `CasaEngine/Core/Math/LocalTransform.cs` (lecture interne de l'état courant capturé de la racine, si aucune lecture existante ne suffit), `CasaEngine.Tests/Animation/SkinnedMeshRenderPoseTests.cs`.
- Étapes :
  1. `NotePlacement(rootBefore, rootPlaced, meshToRoot)` (interne) : garde la note selon D2, sans rien capturer.
  2. Au `CaptureStep` synchrone, après `CaptureCurrent`, et au `Flush` différé, après `CaptureCurrent` : calcul de `e_racine` et `e_coupe` (D3, valeurs d'O1 à O3), puis, si le placement est compensé, précédent = courant et `_previousValues = _currentValues`. Effacer la note dans tous les cas. Invalider `_drawnVersion`.
  3. Tampon de joints alloué au constructeur (D7) ; aucun LINQ ni closure.
  4. Tests : cas compensé de `CreateCompensatedActor` en synchrone et en différé, avec la racine et le joint dessinés à α = 0, ½ et 1 égaux à la clé k, puis de k à k+1 à l'intervalle suivant ; non compensé, avec les mêmes attendus qu'avant la note ; lacet compensé (joint qui contre-tourne) et lacet non compensé (`CreateRotatingJointActor`) ; `fromAlpha < 1` ; deux notes au même pas ; note sans changement de racine (`e_racine` nul) ; commit sans image en différé ; aucune allocation sur 100 pas avec notes (`GC.GetAllocatedBytesForCurrentThread`).
- Validation : build des deux solutions ; `dotnet test` complet ; `SynchronousReset_CapturesThePlacementAndConsumesItsRenderTime` inchangé et vert.
- Commit : `feat(animation): cut the skeleton of a placement it compensates`

### ⏳ T1.2 — Branchement aux gestes de durée nulle

- Objectif : D2 dans `ResetIfPlacement`.
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`, `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs` (parcours interne des modèles de l'entité, sur le modèle de `RefreshSkinnedRenderPoses`), `CasaEngine.Tests/Cutscenes/ManualClockPlacementCutTests.cs`.
- Étapes :
  1. Dans `ResetIfPlacement`, avant `ResetTransformInterpolation()`, noter le placement sur les modèles de l'entité qui ont une pose de rendu sur la même horloge. Mettre à jour le commentaire.
  2. Tests de directeur, synchrone et différé : `MoveBy` de durée nulle **puis** `PlayClip` compensé au même pas, et `PlayClip` **puis** `MoveBy` ; `RestoreTransform` de position ; `MoveRelative` de durée nulle ; `FaceEntity` compensé ; geste qui vise une autre entité par un rôle (`$nom`) ; un modèle enfant qui n'est pas la racine ; deux entités placées au même pas. Attendus : jamais « nouvelle racine + ancien squelette » ; corps figé à la clé k sur tout l'intervalle ; traces identiques avec et sans la règle.
  3. Les tests de T0.1 passent sans changement.
- Validation : build des deux solutions ; `dotnet test` complet.
- Commit : `feat(cutscenes): cut a zero-duration placement compensated by its clip`

### ⏳ T1.3 — Visibilité et matériaux avec la coupe

- Objectif : D4 pour la visibilité et la règle d'ADR-0351 « avec le corps » sous la coupe.
- Fichiers : `CasaEngine/Framework/Scene/Interpolation/EntityVisibilityRenderState.cs`, `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs` (`TryGetDrawnVisibility` applique d'abord les captures en attente des poses notées), `SkinnedMeshRenderPose.cs`, `CasaEngine.Tests/Effects/SkinnedMaterialRenderClockTests.cs` ou le fichier de T0.1.
- Étapes :
  1. Sur une coupe décidée, P = L pour la visibilité de la racine, au même instant que la pose.
  2. En capture différée, appliquer d'abord la capture en attente d'une pose notée quand la visibilité dessinée est lue. Un compteur ou un drapeau sur la racine évite tout parcours sans placement.
  3. Tests, synchrone et différé : `Opacity`, teinte et `IsVisible` changés au pas d'un placement compensé, avant puis après le geste dans le pas : dessinés au nouvel état dès α = 0. Les mêmes changements au pas d'un placement non compensé : dessin identique à `0a7d6145e` (relevé de T0.1 étendu). Lecture de la visibilité avant toute lecture de la pose dans l'image.
- Validation : build des deux solutions ; `dotnet test` complet.
- Commit : `feat(rendering): draw the visibility and materials of a cut body with it`

### ⏳ T1.4 — Vérification indépendante

- Objectif : une revue qui ne part pas de la conclusion du rédacteur.
- Sources : diff de T0.1 à T1.3, ce plan, ADR-0323, ADR-0342, ADR-0351.
- Étapes : relire le code contre D2 à D8 ; relancer la suite ; chercher un chemin qui allouerait ou qui changerait un placement non compensé ; contrôle des noms (motif large).
- Validation : rapport CONFIRMED ou liste de corrections, chacune corrigée par un commit de la tâche concernée.
- Commit : aucun si CONFIRMED ; sinon `fix(...)` par correction, plan mis à jour dans le même commit.

---

## Phase 2 — Recette et documentation

### ⏳ T2.1 — Captures d'après et recette

- Objectif : planche avant / après pour l'auteur.
- Fichiers : notes de démo ([demos-check-notes.md](../engine/demos-check-notes.md)) ; planches hors dépôt.
- Étapes :
  1. Captures « après » figées aux mêmes `Alpha` et pas que T0.2, sur la tête de branche. Les captures « avant » viennent du commit de T0.2.
  2. Planche côte à côte des trois acteurs, synchrone et différé, avec l'écart dessiné du corps écrit sous chaque image.
- Validation : démo lancée ; touches R, S et Espace essayées ; planche faite. **Reste 🧪 jusqu'à la recette de l'auteur.**
- Commit : `docs(demos): record the compensated placement cut recipe`

### ⏳ T2.2 — ADR-0352 et documentation

- Objectif : écrire la décision et le comportement.
- Fichiers : `docs/decisions/0352-a-placement-compensated-by-its-skeleton-is-cut-with-it.md` (titre à confirmer, skill `adr`), `docs/decisions/README.md`, [render-interpolation.md](../engine/render-interpolation.md) (section « Skinned poses », placement et en-tête `Verified against`), une note « amended by ADR-0352 » dans ADR-0323 (la règle « a gesture of no duration is drawn as a placement ») et dans ADR-0351 (la visibilité et les valeurs sous la coupe), [docs/tasks/README.md](README.md).
- Étapes : ADR `Proposed` avec contexte, règle (D2 à D8 et les valeurs d'O1 à O3), conséquences, limites (O5 à O7), options écartées (critère structurel, coupe de toutes les remises, `ResetInterpolation()` synchrone modifiée).
- Validation : `bash Tools/check-docs.sh --strict` sans violation ; contrôle des noms.
- Commit : `docs(decisions): record the cut of a placement compensated by its skeleton`

---

## Points ouverts

À trancher par l'auteur à l'approbation du plan. Chaque ligne donne la recommandation du rédacteur.

| Réf | Sujet | Recommandation | Tâche concernée |
|---|---|---|---|
| O1 | **Critère de détection.** (a) Géométrique, D3 : on compare le saut du corps dessiné à celui de la racine. (b) Structurel : un changement de clip au pas du placement suffit, sans mesure. (c) Les deux : un changement de clip, et la mesure. | **(a).** C'est ce que demande D1 (« compensé »). (b) couperait aussi un placement non compensé qui change de clip, et chaque lacet suivi d'un nouveau clip : D5 ne tiendrait plus. (c) manquerait une compensation portée par le même clip relancé. | T1.1 |
| O2 | **Mesure du saut.** Moyenne des distances des joints, distance la plus grande, ou distance du seul joint racine du squelette. | **Moyenne des distances des joints.** Un membre qui part d'un coup (une arme, une jambe) ne fait pas basculer la décision ; le joint racine seul ne voit pas un lacet compensé. | T1.1 |
| O3 | **Seuils.** Rapport `r` et seuil minimal de `e_racine`, constantes du moteur sans option. | **`r` = 0,5** : le squelette annule au moins la moitié du saut. **Seuil minimal = 1e-4 unité de monde** : en dessous, aucun joint ne bouge de façon visible. Les cas mesurés par l'hôte serviront à vérifier ces valeurs avant la recette. | T1.1 |
| O4 | **Démo.** Variante de `CutsceneManualClockDemo` par variable d'environnement, ou nouvelle démo. | **Variante de `CutsceneManualClockDemo`** : elle a déjà les directeurs à pas, l'horloge et le modèle ; le clip compensé est construit dans son code par les API publiques. | T0.2 |
| O5 | **Visibilité remise au geste pour un placement non compensé.** Aujourd'hui la remise de la racine seule remet aussi la visibilité dessinée, au milieu du pas, donc un pas plus tôt que « avec le corps » quand elle change avant le geste dans le même pas. | **Hors de ce chantier** : D5 garde ce comportement bit pour bit. À rouvrir à part si un cas réel le montre. | — |
| O6 | **`ResetInterpolation()` en capture synchrone** consomme le temps de rendu (le squelette part de la clé puis rattrape un demi-pas). | **Inchangée** : la règle ne passe pas par elle, et son test fixe un contrat public. Le comportement reste écrit dans `render-interpolation.md`. | — |
| O7 | **Compensation au pas suivant.** Un clip qui compense un placement un pas plus tard n'est pas vu par la règle. | **Limite écrite dans l'ADR-0352**, sans traitement. | T2.2 |

## Hors périmètre

- Les remises publiques (`ResetInterpolation`, `Teleport`) et leur comportement en capture synchrone (O6).
- Les gestes de durée positive, interpolés comme aujourd'hui.
- Le root motion : extraire du clip le déplacement de la racine est un travail de l'hôte ou du convertisseur, pas de ce chantier.
- Les directeurs sans horloge, l'aperçu de l'éditeur et les formats `.cutscene`, `.vfx` et `.particle`, qui ne changent pas.
- La pose d'ancrage (ADR-0333), les effets (ADR-0351, hors visibilité et valeurs du corps coupé) et les pistes caméra, qui ne lisent la coupe que par le joint dessiné.
