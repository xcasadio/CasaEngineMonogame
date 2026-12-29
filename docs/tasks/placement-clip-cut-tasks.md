# Plan agent IA — Coupe complète d'un placement de durée nulle qui change d'animation au même pas

Choix de l'auteur du 2026-12-21 : **« Chantier moteur (Recommandé) — Règle générique : un placement instantané et un changement d'animation au même pas coupent tout, comme sur la console. C'est un amendement d'ADR-0379, avec plan, vérification et recette. »** Dans le moteur, « comme sur la console » s'écrit « comme un rendu sans interpolation ». Ce plan applique ce choix, il ne le rediscute pas. Décision à écrire : **ADR-0382** (réservée), qui amende ADR-0379 (O4). **Approuvé** le 2026-12-21 par le coordinateur, par délégation de l'auteur (« Approuvé les plan de manière autonome »), après le verdict APPROVE de la vérification indépendante du plan (CLIP-CUT-PV), avec ses réserves R1 à R4, appliquées ci-dessous. Points ouverts O1 à O6 : option (a) partout. Lancement le même jour.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

Decisions: see [ADR-0382](../decisions/0382-a-placement-that-changes-its-animation-is-cut-whole.md).

## Objectif

ADR-0379 coupe le squelette avec la racine seulement quand la nouvelle pose **compense** le saut de la racine (`e_coupe ≤ 0,5 × e_racine`). Constat d'un hôte : au même pas, un `MoveBy` de durée nulle (environ 516 unités) et un `PlayClip` d'un autre clip qui ne compense qu'à peu près la moitié du saut (`e_coupe / e_racine` ≈ 0,54 à 0,57). Le placement est jugé non compensé : la racine est coupée et le squelette va de l'ancien clip au nouveau. Pendant tout l'intervalle, le moteur dessine « nouvelle racine + ancien squelette », avec un écart de 428 unités sur une VSync. Un rendu à pas fixe sans interpolation montre les deux changements sur la même image.

Ce chantier livre une règle du moteur, sans option et sans format nouveau : au pas d'un geste de durée nulle qui déplace le corps, si l'animation d'un modèle à squelette de l'entité a changé depuis le pas précédent, ce modèle est **coupé en entier** comme dans ADR-0379 D4 : squelette, sept valeurs de matériau et visibilité de l'entité. La mesure de compensation n'est alors pas consultée. Si l'animation n'a pas changé, ADR-0379 s'applique telle quelle. Sans horloge, rien ne change, bit pour bit. Une démo de recette montre le cas avant et après. Ce que le chantier ne livre pas est dans « Hors périmètre ».

## Modern equivalent

- **Godot.** La [référence de `Node`](https://docs.godotengine.org/en/latest/classes/class_node.html) dit que `reset_physics_interpolation()` suspend l'interpolation du nœud jusqu'à la fin du pas physique, et que `NOTIFICATION_RESET_PHYSICS_INTERPOLATION` est reçue « by the node and all children recursively ». Le [guide de l'interpolation](https://docs.godotengine.org/en/stable/tutorials/physics/interpolation/using_physics_interpolation.html) demande de l'appeler après le déplacement. **Connu** : la remise vaut pour tout le sous-arbre du nœud placé, pas seulement pour sa transformation. **Inconnu** : je n'ai trouvé aucune documentation qui dise si la pose d'un `Skeleton3D`, ou le changement d'animation d'un `AnimationPlayer`, est interpolée par ce mécanisme, ni ce que la remise fait à cette pose.
- **Unity.** La [référence de `Rigidbody.MovePosition`](https://docs.unity3d.com/2019.3/Documentation/ScriptReference/Rigidbody.MovePosition.html) renvoie à `Rigidbody.position` pour déplacer un corps interpolé « with no intermediate positions being rendered ». **Inconnu, non relu ici** : si l'`Animator` évalue sa pose à chaque image ou au pas physique (`updateMode`), et donc si une téléportation suivie d'un `Animator.Play` peut montrer « nouvelle racine + ancien squelette ». Je n'affirme rien sur ce point.
- **Unreal.** `SetActorLocation` prend un [`ETeleportType`](https://dev.epicgames.com/documentation/unreal-engine/API/Runtime/Engine/ETeleportType) : c'est l'appelant qui dit qu'il téléporte. **Inconnu** : je n'ai pas relu ce que fait la pose d'un montage lancé au même tick.

**Conclusion pour CasaEngine.** Le seul équivalent documenté est celui de Godot : une remise vaut pour tout le nœud placé et ses enfants. Le placement compte comme une coupe de tout ce qui est dessiné sous lui. La règle de ce chantier s'en rapproche : un placement qui change aussi d'animation coupe tout le corps, sans juger s'il compense. Elle reste plus étroite que Godot : un placement sans changement d'animation garde la mesure d'ADR-0379. **Écart assumé** : la règle détecte seule le changement d'animation. Aucun moteur documenté ne le fait, mais le moteur sait déjà, sans signal de l'appelant, qu'un geste de durée nulle est un placement (ADR-0350, ADR-0379).

## État vérifié du dépôt (2026-12-21)

- Base `main` local `93dbc2fe0`, branche `chantier/placement-clip-cut`, worktree `D:/development/repo/CasaEngineMonogame-placement-clip-cut`. Arbre propre à la création. ADR-0379 (`f2bf229e4`) est dans `main` local et n'est sur aucune branche distante (`git branch -r --contains f2bf229e4` vide) : elle n'a pas été poussée.
- **Déclencheur actuel.** `ResetIfPlacement` (`CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:1150-1160`) appelle `root.NotePlacement()` puis `root.ResetTransformInterpolation()` quand le geste dure 0 s, que le directeur a une horloge et que la racine est sur cette horloge. Il est appelé pour `FaceEntity` (`:633`), `MoveRelative` (`:670`, s'il bouge), `MoveBy` (`:724`, s'il bouge ou tourne) et `RestoreTransform` (`:776`). `FaceEntity` et `RestoreTransform` l'appellent même si la valeur écrite ne change pas.
- **Note et jugement.** `SceneComponent.NotePlacement` (`SceneComponent.cs:630-674`) parcourt les modèles de l'entité et appelle `SkinnedMeshComponent.NotePlacement` (`SkinnedMeshComponent.cs:871-878`), puis `SkinnedMeshRenderPose.NotePlacement` (`SkinnedMeshRenderPose.cs:214-225`). Le jugement `JudgePlacement` (`:350-384`) a lieu à deux endroits :
  - en capture synchrone, au `CaptureStep` (`:237-251`) ;
  - en capture différée, au `Flush` (`:339-344`), avec la note passée dans `_pendingNote` au `CaptureStep` (`:265-273`).

  Le critère est `IsCompensated` (`:390-391`, constantes `PlacementMinimumJump` `:33` et `PlacementCutRatio` `:36`). La coupe complète est à `:381-383` : précédent = courant, `_previousValues = _currentValues`, `RequestVisibilityCut(commit)`.
- **Où le moteur sait qu'une animation change.**
  - `AnimationController.Play` crée un nouvel `AnimationState` (`AnimationController.cs:165`) et vide `_targetState` ; `CrossFade` en crée un nouveau dans `_targetState` (`:221`), ou appelle `Play` sans état courant ou sans durée (`:215-219`) ; `PlayGraph` remplace `_graphRoot` et vide les états (`:181-190`) ; `Stop` vide tout (`:232-237`). Lectures publiques : `CurrentState` (`:83`), `TargetState` (`:85`), `GraphRoot` (`:87`), `IsCrossFading` (`:97`). À la fin d'un fondu, la cible devient l'état courant (`:525-526`) : c'est le même objet, pas un nouvel état.
  - `SkinnedMeshComponent.AnimationPlayGeneration` (`:393-403`) augmente sur `PlayAnimation`, `CrossFadeToAnimation`, `PlayAnimationGraph`, `StopAnimation`, mais aussi sur `PauseAnimation` (`:828-833`) et sur tout changement de `AnimationPlaybackSpeed` (`:350-363`). Or `PlayClip` sur une horloge pilotée par le jeu appelle `PauseAnimation` juste après la lecture (`CutsceneActionCoroutineFactory.cs:556`) et écrit `AnimationPlaybackSpeed` (`:2036`). Ce compteur ne dit donc pas « l'animation a changé ».
  - `TryStartPlayClip` (`:1996-2055`) appelle `CrossFadeToAnimation` si `FadeSeconds > 0` (`:2039`), sinon `PlayAnimation`, puis `SeekAnimation(startSeconds)` (`:2051`). Un `PlayClip` du **même** clip crée donc aussi un nouvel état.
  - Le `PlayClip` d'une horloge pilotée pose son pas 0 dans l'action même (`:559-563`) : `ClipDrive.Pose` donne `SetRenderAnimationTime`, qui garde l'état courant (`SkinnedMeshRenderPose.cs:201-205`). L'ordre du geste et du clip dans le pas est libre ; les tests d'ADR-0379 couvrent les deux ordres (`clipFirst`).
  - Rien, dans la pose de rendu, ne garde aujourd'hui l'état de l'animation d'un pas à l'autre.
- **Numéro et ordre des commits.** `RenderInterpolationClock.Commit` incrémente `CommitCount` puis capture ses cibles (`RenderInterpolationClock.cs:132-164`). Un `CaptureStep` a lieu une fois par commit dans les deux modes ; en différé, le `Flush` d'un pas non dessiné peut avoir lieu pendant le `CaptureStep` du commit suivant (`SkinnedMeshRenderPose.cs:254-256`), et il lit alors la pose du moment (comportement existant, écrit sous T1.2 du plan d'ADR-0379).
- **Fondu et temps de rendu.** `TrySampleRenderPose` (`SkinnedMeshAnimationRuntime.cs:375-399`) renonce au temps de rendu pendant un fondu, avec un graphe, une couche active, ou si l'état a été remplacé : c'est alors la pose de logique du pas qui est capturée.
- **Tests d'ADR-0379 qui combinent un placement non compensé et un `PlayClip` au pas du placement** (`CasaEngine.Tests/Cutscenes/ManualClockPlacementCutTests.cs`, séquence `CreateSequence` `:628-702`). Leurs attendus « racine seule coupée » vont changer :
  - `AnUncompensatedMove_DrawsTheNewRootWithTheSkeletonBlendedFromThePoseBefore` (`:56`, `Idle` puis `Walk`) ;
  - `AnUncompensatedPlacement_IsDrawnWithItsRootCutAndItsSkeletonBlended` (`:79`) pour `MoveBy` (`Walk`) et pour `FaceEntity`, `TurnBy`, `RestoreTransform` et `MoveRelative`, qui relancent `Idle` (`:697`) ; seul `SameClip` n'a pas de `PlayClip` au pas du placement ;
  - `VisibilityAndValuesChangedAtAnUncompensatedPlacement_AreDrawnByStep` (`:158`, `MoveBy` puis `Walk`) ;
  - dans `TwoEntitiesPlacedOnTheSameStep_AreEachJudgedByTheirOwnPose` (`:252`), l'entité `$second` (`Walk`, `:275`).

  Les tests de `SkinnedMeshRenderPoseTests` qui appellent `NotePlacement` directement restent à inventorier en T0.1.
- **Démo.** La variante `CASAENGINE_PLACEMENT_CUT_SAMPLE=1` (`CasaEngine.Demos/Demos/CutsceneManualClockDemo.PlacementCut.cs`) a quatre acteurs. Les acteurs compensés, en différé et en synchrone, jouent `IdleShiftedBack`. L'acteur non compensé et l'acteur tourné rejouent `Idle` au pas du placement (`:160-161`, `:204`). Sous la nouvelle règle, ces deux derniers seront coupés aussi. La démo n'a ni acteur sans changement d'animation, ni acteur à compensation partielle (le cas de l'hôte).

## Décisions verrouillées

D1 est le choix de l'auteur. D2 à D8 sont des propositions du rédacteur ; l'approbation du plan les verrouille. Les points O1 à O6 en précisent les valeurs.

| Réf | Décision |
|---|---|
| D1 | Choix de l'auteur (2026-12-21) : règle générique du moteur. Un placement instantané et un changement d'animation au même pas coupent tout, comme un rendu sans interpolation. C'est un amendement d'ADR-0379, avec plan, vérification et recette. |
| D2 | *Proposée.* **Changement d'animation, mesuré par pas (O2, O5).** La clé d'animation d'un modèle est le couple de références (`TargetState ?? CurrentState`, `GraphRoot`) de son `AnimationController`. La pose de rendu lit cette clé à **chaque `CaptureStep`**, dans les deux modes, et garde celle du `CaptureStep` précédent, plus celle de sa construction. Une clé différente de la précédente signifie : l'animation a changé dans ce pas, c'est-à-dire entre les deux commits. Comptent donc : un `Play` (même clip relancé compris), un `CrossFade` (nouvelle cible), un `PlayGraph` (nouvelle racine de graphe) et un `Stop`. Ne comptent pas : la fin d'un fondu (la cible devient l'état courant, c'est le même objet), `Pause`, `Resume`, un changement de vitesse, un `Seek` seul, une couche (`SetLayerAnimation`), un `PlayGraph` qui redonne la même racine. La clé est lue au `CaptureStep`, **jamais au `Flush`**. Un rattrapage en différé (deux commits sans image) voit donc le changement au pas où il a eu lieu, même si le `Flush` du pas d'avant lit déjà la nouvelle pose. Un modèle dont la pose de rendu vient d'être créée n'a pas de clé précédente : sa première pose part d'une remise (ADR-0379 D2). **Limite du mode différé (R1).** Le mode différé existe pour un commit fait avant la mise à jour du modèle. Une animation écrite entre le commit et le premier dessin (un hôte qui commit avant de lancer sa lecture, un gestionnaire d'`AnimationFinished` levé dans `Update`) change la pose que lit le `Flush` du pas N, mais la clé ne la voit qu'au `CaptureStep` N+1 : elle est vue un pas plus tard. Au pas N, le jugement d'ADR-0379 s'applique ; au pas N+1, si c'est aussi un placement, la coupe est complète alors que le changement est déjà dessiné. Écrit dans ADR-0382 et figé par un test (T1.1). |
| D3 | *Proposée.* **Règle.** Le jugement d'ADR-0379 ne change pas de place : au `CaptureStep` en synchrone, au `Flush` du pas en attente en différé. La note du pas porte aussi l'indication « animation changée » (D2) ; en différé, elle passe dans l'état en attente avec la note, son `fromAlpha` et son numéro de commit. Un placement noté est **coupé en entier** si `e_racine > PlacementMinimumJump` **et** (animation changée **ou** `e_coupe ≤ PlacementCutRatio × e_racine`). Sinon rien ne change. La coupe est celle d'ADR-0379 D4 : précédent = courant pour les joints, P = L pour les sept valeurs de matériau, coupe de la visibilité de l'entité au numéro du commit du pas. Elle ne dépend pas de l'ordre des cibles (ADR-0379). Le seuil minimal garde un placement qui ne déplace pas le corps (O3) : un `FaceEntity` ou un `RestoreTransform` qui n'écrit pas de valeur nouvelle, suivi d'un `PlayClip`, garde le mélange d'un pas du squelette **si la racine était au repos au pas d'avant (R2)**. `e_racine` part de la racine dessinée à l'instant du commit (précédente et courante mélangées à `fromAlpha`) : sur une racine qui bougeait au pas d'avant, le même geste a un `e_racine` non nul et il est coupé. Les constantes ne changent pas ; aucune option. |
| D4 | *Proposée.* **Lacet seul (O1).** La règle vaut pour tout geste qui passe par `ResetIfPlacement`, rotation seule comprise (`FaceEntity`, `MoveBy` de lacet seul, `RestoreTransform` de rotation). Un rendu sans interpolation montre le nouveau cap et la nouvelle pose sur la même image. Avec la coupe de la racine seule, le corps tourné est dessiné avec le squelette de l'ancien clip qui glisse vers le nouveau. ADR-0379 avait écarté le critère structurel en partie parce qu'il « couperait chaque lacet suivi d'un clip » : cette conséquence est acceptée par D1, et ADR-0382 l'écrit. |
| D5 | *Proposée.* **Fondu, graphe, couche.** Un `PlayClip` avec `FadeSeconds > 0` change l'animation (nouvelle cible), donc il coupe. Pendant un fondu, avec un graphe ou une couche active, le temps de rendu est ignoré (ADR-0350) : la pose figée sur l'intervalle est la pose de logique du pas. Au début d'un fondu, c'est surtout la pose de l'ancien clip. La coupe retire la glissade du squelette ; elle ne fait pas qu'un fondu parte d'ailleurs que de l'ancienne pose. Limite écrite dans ADR-0382. |
| D6 | *Proposée.* **Sans changement d'animation : ADR-0379 bit pour bit.** Le même clip continué (aucun appel de lecture au pas), un `Seek` seul, une vitesse ou une pause : jugement géométrique d'ADR-0379, sans autre changement. **Changement d'animation sans placement** : rien ne change (aucune note). **Sans horloge** : rien ne change, ni note ni clé lue hors `CaptureStep`. Ne changent pas non plus les traces, les événements, les états des clips, les poses de logique, les remises publiques (`ResetInterpolation`, `Teleport`), la pose d'ancrage (ADR-0360) et les formats. |
| D7 | *Proposée.* **Coût.** La clé tient en deux références gardées dans la pose (clé du dernier `CaptureStep`), plus un booléen dans la note et dans la note en attente. Ni pas, ni commit, ni image n'allouent. La lecture de la clé est deux accès de propriété par `CaptureStep`. Quand l'animation a changé, `e_coupe` n'est pas calculé (seul `e_racine` l'est, pour le seuil minimal). Parcours en boucles `for`, sans LINQ ni closure. |
| D8 | *Proposée.* **Par modèle, visibilité par entité, et tests d'ADR-0379 (O6).** Chaque modèle a son contrôleur et sa clé : il décide seul (ADR-0379 D8). La visibilité de l'entité est coupée dès qu'un modèle coupe. Les tests d'ADR-0379 listés dans « État vérifié » prennent les attendus de la coupe complète, avec D1 comme source dans leur commentaire. La couverture du cas « non compensé, racine seule » passe à des variantes **sans changement d'animation** au pas, une par geste. Aucun attendu d'un cas sans changement d'animation ne bouge. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/placement-clip-cut`**, créée depuis `main` `93dbc2fe0`. Ne jamais committer sur `main`. Si `main` a bougé au lancement, demander la base à l'auteur.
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
- **Noms.** Ni le plan, ni l'ADR, ni le code, ni les commits, ni la démo ne nomment un jeu, une décompilation ou un projet hôte, ni ses attaques, personnages ou scripts. Contrôle avant chaque commit sur le diff et le message, par un motif large.
- **Verrou de l'hôte.** Avant tout build, test ou lancement de démo : prendre le verrou machine partagé que l'auteur désigne au lancement, par création exclusive (`CreateNew`) avec son jeton, ne jamais l'écraser, l'attendre s'il existe, le rendre à la fin, et fermer ce qui a été lancé.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : sans erreur ni nouvel avertissement dans les fichiers touchés.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : suite complète verte, nouveaux tests compris ; les tests de T0.1 marqués « inchangés » le restent jusqu'à la fin.
- `python -I Tools/check_docs.py --strict` : aucune violation.
- Démo de T0.2 lancée avant et après la règle : planche figée aux mêmes `Alpha` des deux côtés (T2.1), dans `D:/development/r7-runs/placement-clip-cut-20261221/` (hors dépôt).

---

## Phase 0 — Référence et démo d'avant

### ✅ T0.1 — Tests de caractérisation

- Objectif : figer, avant toute modification, d'une part ce que D6 garde, d'autre part le dessin actuel des cas que D3 va changer, pour montrer l'écart ensuite.
- Fichiers : `CasaEngine.Tests/Cutscenes/ManualClockPlacementClipCutTests.cs` (nouveau), outils de test repris de `ManualClockPlacementCutTests` (par une petite extraction locale si nécessaire, sans changer leurs attendus).
- Étapes :
  1. **Inchangés (D6)**, en synchrone et en différé, par geste (`MoveBy`, `FaceEntity`, `TurnBy`, `RestoreTransform`, `MoveRelative`) :
     - placement non compensé **sans** `PlayClip` au pas (clip continué) ;
     - placement suivi d'un `Seek` seul, d'un changement de vitesse et d'une pause sans nouvelle lecture ;
     - `PlayClip` d'un autre clip **sans** placement au pas ;
     - `FaceEntity` vers la direction déjà prise, racine au repos au pas d'avant, puis `PlayClip` (geste qui ne déplace pas le corps, O3, R2) ;
     - fin d'un fondu au pas d'un placement non compensé.

     Relever racine, joints, valeurs et visibilité dessinés à α = 0, ¼, ½, ¾, 1 sur l'intervalle du placement et le suivant.
  2. **À changer (D3)**, même relevé :
     - `MoveBy` puis `PlayClip` d'un clip qui compense à moitié (rapport ≈ 0,55), dans les deux ordres ;
     - `FaceEntity` puis `PlayClip` d'un autre clip ;
     - `MoveBy` puis `PlayClip` du même clip relancé ;
     - `MoveBy` puis `PlayClip` avec `FadeSeconds > 0` ;
     - rattrapage en différé (deux commits sans image, le placement au second).

     Ces attendus figent l'état d'avant ; T1.1 les remplace par ceux de la coupe, dans son commit.
  3. Inventorier, dans `SkinnedMeshRenderPoseTests`, les tests de placement dont la séquence change d'animation entre deux `CaptureStep`, et les écrire sous la tâche.
- Validation : `dotnet test --filter ManualClockPlacementClipCutTests` vert à `93dbc2fe0` ; suite complète verte ; builds des deux solutions.
- Commit : `test(cutscenes): characterize zero-duration placements with a change of animation`
- **Fait (2026-12-21).** `ManualClockPlacementClipCutTests` : 65 cas, verts sur le code de `93dbc2fe0` ; suite complète verte (13 836) ; builds des deux solutions et de `CasaEngine.Tests` sans erreur. Outils repris de `ManualClockPlacementCutTests` : `Draw` passe en `internal`, un clip `HalfBack` (joint racine à −1,35 sur toutes ses clés) y est ajouté, aucun attendu ne bouge. Le pas du placement est celui d'un `Event` « mark » levé juste avant le geste ; un `Event` « change » après le geste et le clip cache l'entité et passe l'opacité à 0,5 : dessinés par pas avec la racine seule coupée, dès α = 0 avec la coupe complète.
  - **Écart constaté au code.** Un `PlayClip` avec `FadeSeconds > 0` est refusé sur une horloge pilotée par le jeu (`CutsceneDirector.GetWorldTimeReason`, `CutsceneDirector.cs:641`), seule horloge sur laquelle un geste est un placement (`RenderInterpolationClock` refusé ailleurs, `:121-124`). Le cas « `PlayClip` avec fondu » est donc un fondu lancé par l'hôte (`CrossFadeToAnimation`, depuis un `Event` au pas du placement), et la fin d'un fondu est testée sur un composant mis à jour par l'hôte (`Update`), hors directeur. D5 vaut pour ces écrivains ; ADR-0382 l'écrira.
  - **Rattrapage différé.** Le pas non dessiné est lu au commit suivant, à la pose et aux valeurs du moment : le test ne relève que la racine et le squelette (de 1,4 à 1).
  - **Inventaire de l'étape 3.** Dans `SkinnedMeshRenderPoseTests`, quatre tests changent l'état du contrôleur (`PlayAnimation`) entre deux `CaptureStep` sur une note prise, par l'outil `Place` : `ACompensatedPlacement_IsDrawnAtThePoseOfItsStepOverTheWholeInterval`, `ACompensatedPlacement_WhoseStateIsReplacedBeforeTheCapture_FreezesTheLogicPose`, `TwoPlacementsInAStep_AreJudgedFromTheRootBeforeTheFirstToTheLast` (tous trois compensés, donc déjà coupés) et `APlacementThatDoesNotMoveTheRoot_IsNotCompensated` (racine au repos, saut sous le minimum). **Aucun attendu ne change.** Les autres n'ont que des `Seek`, ou une note non prise.

### ✅ T0.2 — Démo de recette, dans l'état d'avant

- Objectif : montrer à l'auteur le cas de l'hôte, en version générique, et les cas que la règle garde, d'abord avec le comportement actuel.
- Fichiers : `CasaEngine.Demos/Demos/CutsceneManualClockDemo.PlacementCut.cs` (variante existante, étendue), [notes de démo](../engine/demos-check-notes.md).
- Étapes :
  1. Ajouter deux acteurs à la variante `CASAENGINE_PLACEMENT_CUT_SAMPLE=1`, sur l'horloge différée :
     - **compensation partielle** : un clip construit dans le code à partir d'`Idle`, dont la translation du joint racine est décalée de −0,45 × D sur toutes ses clés, joué au pas du `MoveBy` de +D (rapport ≈ 0,55, au-dessus de 0,5 comme chez l'hôte) ;
     - **sans changement d'animation** : le même `MoveBy`, sans `PlayClip` au pas.

     Les quatre acteurs existants ne changent pas. La ligne d'écran donne, par acteur, l'écart dessiné du corps (existant) et le rapport `e_coupe / e_racine` calculé par la démo.
  2. Captures « avant » figées à α = 0, ¼ et ½ du pas du placement (`CASAENGINE_PLACEMENT_CUT_FREEZE_ALPHA`, `CASAENGINE_PLACEMENT_CUT_PAUSE_AT_PLACEMENT=1`) dans `D:/development/r7-runs/placement-clip-cut-20261221/before/`, avec un `README.md` d'une phrase par image.
- Validation : démo lancée sous le verrou ; captures « avant » faites ; l'acteur à compensation partielle montre l'écart (« nouvelle racine + ancien squelette »). Builds des deux solutions ; `check-docs` sans violation.
- Commit : `feat(demos): show a zero-duration placement with a change of clip`
- **Fait (2026-12-21).** Deux acteurs ajoutés sur l'horloge différée, en rangée arrière entre ceux de la rangée avant (qui ne bougent pas) : « partial » (`IdleShiftedPartlyBack`, racine décalée de −0,45 × D) et « no change » (aucun `PlayClip` au pas). La ligne d'écran donne l'écart dessiné et le rapport `e_coupe / e_racine` calculé par la démo sur la pose de logique du pas. Démo lancée sous le verrou ; captures « avant » à α = 0, 0,25 et 0,5 dans `D:/development/r7-runs/placement-clip-cut-20261221/before/` avec un `README.md`. Relevé : « partial » a un rapport de 0,56 et est dessiné à 1,200 m à α = 0, 1,067 m à 0,25, 0,933 m à 0,5 (nouvelle racine sur l'ancien squelette, le défaut de l'hôte) ; « no change » à 1,200 m sur tout l'intervalle ; les quatre autres comme avant (0,015 / 1,200 / 0,525 / 0,015 m). Le rôle de « no change » s'appelle `unchanged` : un nom de rôle avec une espace fait échouer la lecture. Builds des deux solutions sans erreur ; `check-docs --strict` sans violation.

---

## Phase 1 — Règle

### ✅ T1.1 — Clé d'animation et coupe dans la pose de rendu

- Objectif : D2, D3, D5 et D7 dans `SkinnedMeshRenderPose`, branchés par le chemin existant de la note (aucun changement de `ResetIfPlacement`).
- Fichiers : `CasaEngine/Framework/Animations/SkinnedMeshRenderPose.cs`, `CasaEngine.Tests/Animation/SkinnedMeshRenderPoseTests.cs`, `CasaEngine.Tests/Cutscenes/ManualClockPlacementCutTests.cs` (attendus listés en D8), `CasaEngine.Tests/Cutscenes/ManualClockPlacementClipCutTests.cs` (attendus de T0.1 étape 2).
- Étapes :
  1. Champs de la clé (deux références) lus au constructeur et à chaque `CaptureStep`, avant tout `Flush` ; booléen `AnimationChanged` dans `PlacementNote`, posé au `CaptureStep` pour la note du pas (synchrone) ou la note en attente (différé).
  2. `JudgePlacement` : `e_racine` toujours ; si l'animation a changé et `e_racine > PlacementMinimumJump`, coupe complète sans calculer `e_coupe` ; sinon critère d'ADR-0379 inchangé. Mettre à jour les commentaires XML de la classe et d'`IsCompensated`, ou ajouter une méthode interne `ShouldCut` testée seule.
  3. Tests, synchrone et différé :
     - les cas de T0.1 étape 2 coupés : corps à la pose capturée du pas dès α = 0 (la clé k quand le temps de rendu s'applique, la pose de logique pendant un fondu) ;
     - rattrapage en différé : la coupe vaut pour le second commit ;
     - fin de fondu, `Seek` seul, vitesse, pause : non coupés ;
     - `PlayGraph` et `Stop` au pas d'un placement : coupés ;
     - deux modèles de l'entité, un seul change d'animation : seul celui-là coupe, la visibilité est coupée ;
     - aucune allocation sur 100 pas avec notes et changements d'animation (`GC.GetAllocatedBytesForCurrentThread`) ; `Play` alloue un `AnimationState` (`AnimationController.cs:165`) : les lectures sont faites hors de la fenêtre mesurée, ou par des états réutilisés, pour mesurer la règle et non `Play` (R3) ;
     - limite du mode différé (R1) : une lecture faite après le commit et avant le premier dessin est vue au pas suivant (jugement d'ADR-0379 au pas N, coupe complète au pas N+1 s'il est aussi un placement).
  4. Mettre à jour les attendus des tests d'ADR-0379 listés en D8, avec un commentaire qui cite ADR-0382. Ajouter leurs variantes sans changement d'animation (D8) ; les tests de T0.1 étape 1 restent inchangés.
- Validation : builds des deux solutions ; `dotnet test` complet ; contrôle par mutation (indication `AnimationChanged` forcée à faux : les tests de coupe par changement échouent, ceux d'ADR-0379 sans changement restent verts).
- Commit : `feat(animation): cut the whole body of a placement that changes its animation`
- **Fait (2026-12-21).** `SkinnedMeshRenderPose` : clé (`_capturedAnimationState`, `_capturedAnimationGraph`) lue au constructeur et en tête de chaque `CaptureStep`, avant le `Flush` ; `PlacementNote.AnimationChanged` posé sur la note du pas (synchrone) ou la note en attente (différé) ; `JudgePlacement` ne calcule `e_coupe` que sans changement ; règle dans `ShouldCut(rootJump, cutJump, animationChanged)`, testée seule (`TheRuleWithAChangeOfAnimation_CutsAsSoonAsTheRootAloneMovesTheBody`) ; `IsCompensated` inchangé. Aucun changement de `ResetIfPlacement`.
  - Tests : les cas de T0.1 étape 2 passent à la coupe complète (corps à 1,65 dès α = 0 pour le clip qui compense à 0,55 ; rattrapage différé coupé au second commit, à la clé 0 de `Walk`) ; nouveaux : `PlayGraph` et `Stop` au pas d'un placement (coupés), deux modèles dont un seul change d'animation (seul lui coupe ses valeurs, la visibilité de l'entité est coupée, l'autre garde la glissade de son squelette), lecture après le commit et avant le dessin en différé (R1 : racine seule au pas N, coupe complète au pas N+1), aucune allocation sur 100 pas avec notes et changements d'animation par deux graphes construits hors de la fenêtre (R3). Les cas de T0.1 étape 1 ne bougent pas.
  - Tests d'ADR-0379 (D8, O6) : noms et séquences gardés, attendus de la coupe complète avec un commentaire qui cite ADR-0382 : `AnUncompensatedMove_…`, `AnUncompensatedPlacement_…` (tous les gestes sauf `SameClip`), `VisibilityAndValuesChangedAtAnUncompensatedPlacement_…`, l'entité `$second` de `TwoEntitiesPlacedOnTheSameStep_…`, et **un test que la liste de D8 omettait** : `TwoMeshesOfAnEntity_AreCutEachByItsPose_AndTheVisibilityWithTheOneCut` (son maillage « kept » lance `Walk` au pas du placement, il est donc coupé). Variantes sans changement d'animation ajoutées : `AnUncompensatedPlacementWithoutAChangeOfAnimation_…` (un cas par geste, `Walk` continué), `VisibilityAndValuesChangedAtAnUncompensatedPlacementWithoutAChangeOfAnimation_…`, `TwoEntitiesPlacedOnTheSameStepWithoutAChangeOfAnimationForOne_…` ; la variante à deux modèles est `TwoMeshesOfAnEntity_OnlyTheOneWhoseAnimationChangedIsCut_…`.
  - Validation : builds des deux solutions et de `CasaEngine.Tests` sans erreur ; suite complète verte (13 862). Mutation (`animationChanged` forcé à faux) : 38 échecs, tous des tests de coupe par changement ; aucun test sans changement ni d'ADR-0379 sans changement n'échoue. Les cas `FaceEntity`, `TurnBy`, `RestoreTransform` et `MoveRelative` d'`AnUncompensatedPlacement_…` passent sous la mutation : ils relancent `Idle`, de pose constante, et la coupe complète y dessine la même chose que la racine seule. Mutation retirée, fichier identique à la version commitée.

### ✅ T1.2 — Vérification indépendante

- Objectif : une revue qui ne part pas de la conclusion du rédacteur.
- Sources : diff de T0.1 à T1.1, ce plan, ADR-0350, ADR-0378, ADR-0379.
- Étapes : relire le code contre D2 à D8 ; relancer la suite ; chercher un chemin qui allouerait, qui changerait un placement sans changement d'animation, ou qui lirait la clé ailleurs qu'au `CaptureStep` ; contrôle des noms (motif large).
- Validation : rapport CONFIRMED ou liste de corrections, chacune corrigée par un commit de la tâche concernée.
- Commit : aucun si CONFIRMED ; sinon `fix(...)` par correction, plan mis à jour dans le même commit.
- **Relecture de l'exécutant, pas indépendante (2026-12-21).** L'exécutant travaille seul sur ce lancement : la relecture ci-dessous est la sienne, la revue indépendante reste à faire (raison du 🧪). Relu contre D2 à D8 : la clé n'est lue qu'au constructeur et en tête de `CaptureStep` (`HasAnimationChanged`, seul appelant de `_capturedAnimationState` et `_capturedAnimationGraph`), jamais au `Flush` ni au `Reset` ; une pose de rendu neuve (changement de runtime ou d'horloge, `SkinnedMeshComponent.SyncRenderPose`) relit la clé à sa construction. Sans changement d'animation, `ShouldCut` vaut `IsCompensated` et `e_coupe` est calculé comme avant : ADR-0379 bit pour bit (tests de T0.1 étape 1 et variantes d'ADR-0379 inchangés). Aucun chemin nouveau n'alloue (test de 100 pas). Noms : 0 occurrence du motif large sur chaque commit. Aucune correction. Statut mis à jour dans le commit de T2.1, T1.2 n'ayant pas de commit propre.
- **Vérification indépendante (2026-12-21) : CONFIRMED avec réserves.** Builds des deux solutions et de `CasaEngine.Tests` sans erreur, suite complète verte (13 862), check-docs strict à 0 ; mutations tuées (règle débranchée : 38 échecs, tous à changement d'animation ; lecture au `Flush` : 2 ; seuil `e_racine` : 5) ; allocation nulle ; contrôle des noms à 0 sur les sept commits. Le fondu refusé sur une horloge pilotée est correct et suffisant (la règle lit l'état du contrôleur, le fondu de l'hôte est testé) ; le test omis par D8 est traité ; les 0,667 m de l'acteur partiel sont attendus (`e_coupe` : le clip ne recule que de 0,45 du saut de 1,2 m, mesuré depuis le dernier dessin avant le placement). Réserves non bloquantes : le test de rattrapage différé ne tue pas seul la mutation de lecture au `Flush` (cas symétrique non testé) ; la recette de l'auteur (T2.1). Captures refaites au millimètre près dans `D:/development/r7-runs/placement-clip-cut-20261221/verify/` ; touches S, R et Espace reçues (`SendInput` avec code de balayage).

---

## Phase 2 — Recette et documentation

### ✅ T2.1 — Captures d'après et recette

- Objectif : planche avant / après pour l'auteur.
- Fichiers : notes de démo ([demos-check-notes.md](../engine/demos-check-notes.md)) ; planches hors dépôt.
- Étapes :
  1. Captures « après » aux mêmes `Alpha` et pas que T0.2, sur la tête de branche, dans `D:/development/r7-runs/placement-clip-cut-20261221/after/`.
  2. Planche côte à côte des six acteurs, avec l'écart dessiné du corps sous chaque image. Attendus :
     - l'acteur à compensation partielle reste près de sa place dès α = 0 ;
     - l'acteur non compensé (`Idle` relancé) et l'acteur tourné sont coupés ;
     - l'acteur sans changement d'animation est dessiné comme avant ; il remplace, dans la recette et dans les notes de démo, la recette « racine seule » d'ADR-0379, que les acteurs non compensé et tourné ne reproduisent plus (R4) ;
     - les deux acteurs compensés ne changent pas.
- Validation : démo lancée sous le verrou ; touches S, R et Espace essayées ; planche faite. **Reste 🧪 jusqu'à la recette de l'auteur.**
- Commit : `docs(demos): record the placement and clip change cut recipe`
- **Fait, en attente de la recette de l'auteur (2026-12-21).** Captures « après » à α = 0, 0,25 et 0,5 sur `1a7eb76cf` dans `D:/development/r7-runs/placement-clip-cut-20261221/after/`, planche `sheet-step-10-before-after.png` et `README.md` à la racine du dossier (tableau des écarts par acteur). Relevé : « partial » à 0,667 m dès α = 0 (avant : 1,200 → 0,933 m) ; non compensé 1,207 m et tourné 0,529 m constants (coupés, `Idle` relancé) ; « no change » 1,200 m comme avant ; compensés 0,015 m comme avant. Les quatre attendus tiennent. Notes de démo mises à jour, avec R4 : l'acteur « no change » remplace la recette « racine seule » d'ADR-0379.
  - **Touches S, R et Espace : essai non fait.** Envoyées à la démo tenue (`SendKeys`, puis `SetForegroundWindow` et `keybd_event`, fenêtre au premier plan), elles ne sont pas reçues : les captures restent au pas 10 tenu (`keys/` et son `README.md`). Le code de ces touches n'a pas changé dans ce chantier ; leur essai reste à la recette de l'auteur.
- Recette de l'auteur du 2026-12-22, faite sur les captures du vérificateur (`D:/development/r7-runs/placement-clip-cut-20261221/verify/`, touches comprises), citée mot pour mot : « Recette OK, fusionne — Je consigne la recette et fusionne en avance rapide sur le main local du moteur (sans push). »

### ✅ T2.2 — ADR-0382 et documentation

- Objectif : écrire la décision et le comportement.
- Fichiers :
  - `docs/decisions/0382-a-placement-that-changes-its-animation-is-cut-whole.md` (titre à confirmer, skill `adr`) et `docs/decisions/README.md` ;
  - ADR-0379 : ligne « Amended by ADR-0382 » dans le statut et l'index, et note sur l'option écartée (critère structurel) désormais retenue pour les placements qui changent d'animation ;
  - ADR-0350 : note d'amendement, si l'index des amendements le demande ;
  - [render-interpolation.md](../engine/render-interpolation.md) : section « Placement compensated by the skeleton » et en-tête `Verified against` ;
  - [README.md](README.md).
- Étapes : ADR `Proposed` avec :
  - le contexte : rapport de 0,54 à 0,57, chiffres génériques, sans nom de l'hôte ;
  - la décision (D2 à D8) et les conséquences ;
  - les limites : fondu figé à la pose de logique (D5), `Seek` seul et couche non vus, même racine de graphe non vue, « même pas » = entre deux commits de l'horloge, perte du mélange d'un pas du squelette au pas d'un placement qui change d'animation, lacet compris ;
  - les options écartées : seuil `r` relevé, signal par les appels du composant (O5), lacet exclu (O1).
- Validation : `bash Tools/check-docs.sh --strict` sans violation ; contrôle des noms.
- Commit : `docs(decisions): record the cut of a placement that changes its animation`
- **Fait (2026-12-21).** `docs/decisions/0382-a-placement-that-changes-its-animation-is-cut-whole.md` (`Proposed`) et sa ligne d'index ; ADR-0379 : statut « Proposed, amended by ADR-0382 » dans le fichier et l'index, avec une ligne d'amendement qui dit que le critère structurel écarté est repris pour les placements qui changent d'animation (le corps d'ADR-0379 n'est pas réécrit) ; ADR-0350 sans note (l'amendement porte sur ADR-0379, CLIP-CUT-PV §4) ; `render-interpolation.md` : section « Placement compensated by the skeleton (ADR-0379, ADR-0382) » complétée, `Verified against` `1a7eb76cf` ; ligne du plan dans `docs/tasks/README.md`. L'ADR écrit les limites demandées, dont R1 et le refus d'un `PlayClip` avec fondu sur une horloge pilotée par le jeu (écart constaté en T0.1). `check-docs --strict` complet : 0 violation. Noms : motif large, 0 occurrence.

---

## Points ouverts

Tranchés à l'approbation du 2026-12-21 : option (a) pour O1 à O6.

| Réf | Sujet | Recommandation | Tâche concernée |
|---|---|---|---|
| O1 | **Rotation seule.** (a) La règle vaut pour tout geste qui passe par `ResetIfPlacement`, lacet seul compris. (b) Seulement si la position de la racine change. | **(a)**, D4. Le défaut est le même (nouveau cap, ancien squelette), et un rendu sans interpolation montre les deux sur la même image. (b) garderait le mélange d'un pas après un `FaceEntity` suivi d'un clip, au prix de ce défaut. | T1.1 |
| O2 | **Ce qui compte comme changement d'animation.** (a) Tout nouvel état : `Play` (même clip relancé compris), `CrossFade`, `PlayGraph`, `Stop`. (b) Seulement un autre clip (`AnimationClip` différent), fondu compris. (c) Seulement une lecture sans fondu. | **(a)**, D2 et D5. Un même clip relancé repart de son début (ou de `start_seconds`), c'est la même discontinuité ; le moteur ne sait pas si elle est continue. Sous (a), les tests d'ADR-0379 dont l'acteur relance `Idle` changent (D8). (b) les garderait mais manquerait une relance qui saute. (c) laisserait un fondu glisser, alors qu'il change aussi d'animation au pas. | T0.1, T1.1 |
| O3 | **Seuil minimal.** (a) Coupe seulement si `e_racine > PlacementMinimumJump` (le geste déplace le corps). (b) Coupe à tout geste noté qui change d'animation. | **(a)**, D3. `FaceEntity` et `RestoreTransform` passent par `ResetIfPlacement` même sans valeur nouvelle (`CutsceneActionCoroutineFactory.cs:633`, `:776`). (b) couperait le mélange du squelette d'un clip lancé après un geste qui ne place rien. | T1.1 |
| O4 | **ADR.** (a) Nouvelle ADR-0382 (réservée) qui amende ADR-0379. (b) Amendement en place d'ADR-0379, qui est `Proposed` et non poussée. | **(a).** Les amendements de ce dépôt passent par une ADR nouvelle (ADR-0378 et ADR-0379 amendent ADR-0350). ADR-0379 a été recettée et fusionnée en local, et la nouvelle règle reprend une option qu'elle avait explicitement écartée : une ADR séparée garde la trace du revirement et de sa raison (le cas mesuré). Aucune autre ADR n'est créée. | T2.2 |
| O5 | **Détection.** (a) Clé de l'état du contrôleur lue par la pose à chaque `CaptureStep` (D2). (b) Signal posé par les méthodes de lecture de `SkinnedMeshComponent` (`PlayAnimation`, `CrossFadeToAnimation`, `PlayAnimationGraph`, `StopAnimation`). (c) `AnimationPlayGeneration`. | **(a).** Elle voit tout écrivain du contrôleur, ne touche aucune API et coûte deux références. Elle est datée par le commit, ce qui la rend juste en rattrapage différé. (b) manquerait un appel direct au contrôleur. (c) compte aussi `PauseAnimation` et la vitesse, que `PlayClip` appelle à chaque lecture (`:556`, `:2036`) : il ne distingue rien. | T1.1 |
| O6 | **Tests d'ADR-0379 qui changent.** (a) Leurs attendus passent à la coupe complète, et leur couverture « racine seule » passe à des variantes sans changement d'animation (D8). (b) Retirer le `PlayClip` de leurs séquences pour garder leurs attendus, et écrire de nouveaux tests pour la coupe. | **(a).** Les tests gardent leur nom et leur séquence, et le changement de comportement se lit dans le diff, avec ADR-0382 comme source. (b) cacherait le changement dans les données de test. | T1.1 |

## Hors périmètre

- Le critère géométrique d'ADR-0379 et ses constantes (`PlacementCutRatio` = 0,5, `PlacementMinimumJump` = 1e-4), qui ne changent pas.
- Un placement sans changement d'animation, les remises publiques (`ResetInterpolation`, `Teleport`) et leur comportement en capture synchrone (O6 d'ADR-0379).
- Un changement d'animation un pas avant ou après le placement (O7 d'ADR-0379).
- Les gestes de durée positive, interpolés comme aujourd'hui.
- Le root motion, travail de l'hôte ou du convertisseur.
- Les entités enfants, qui ne sont pas coupées par le geste de leur parent (ADR-0379).
- Les directeurs sans horloge, l'aperçu de l'éditeur et les formats `.cutscene`, `.vfx` et `.particle`.
