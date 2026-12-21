# Plan agent IA — Coupe d'un placement compensé par l'animation

Choix de l'auteur du 2026-12-21 : **« (b) Règle générique moteur — Le moteur détecte seul tout placement compensé par l'animation »**. Ce plan applique ce choix, il ne le rediscute pas. Décision à écrire : **ADR-0352** (réservée). Plan à approuver ; aucune modification de code avant l'approbation et l'accord de lancement de l'auteur.

**Révision 1 (2026-12-21), après la vérification indépendante.** Les huit corrections sont appliquées : la note passe dans l'état en attente en capture différée (C1) ; la coupe de la visibilité ne dépend pas de l'ordre des cibles (C2) ; règle de la visibilité avec plusieurs maillages (C3) ; tests ajoutés (C4) ; racine d'avant prise au `fromAlpha` du commit (C5) ; « figé à la clé » seulement si le temps de rendu s'applique (C6) ; démo à seconde horloge synchrone et décalage sur toutes les clés (C7) ; repère et rôle du seuil minimal (C8). Les recommandations du vérificateur sur O1 à O7 sont reprises, et les choix des corrections 3 et 5 sont verrouillés en D2, D4 et D8. Le coordinateur approuve le plan sur délégation de l'auteur après la revue de clôture ; l'accord de lancement reste à donner.

**Approbation (2026-12-21).** La revue de clôture donne APPROVE sous une seule précision, écrite en D3, D7 et T1.1 étape 2 : le numéro de commit d'une demande de coupe faite par un `Flush` différé est celui du pas en attente, gardé au `CaptureStep`, et la pose atteint l'horloge et la visibilité de sa racine par des références écrites. Le coordinateur approuve le plan le 2026-12-21 sur délégation explicite de l'auteur (« Approuvé les plan de manière autonome ») et lance l'exécution. Les choix O1 à O7 sont les recommandations du vérificateur (source : délégation de l'auteur, recommandations du vérificateur du 2026-12-21).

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
- **Capture différée et rattrapage.** `CaptureStep` différé commence par `Flush()` (`SkinnedMeshRenderPose.cs:190`), qui prend le pas précédent s'il n'a pas encore été dessiné, puis range le temps de rendu du pas dans `_pendingRenderTime` (`:192-198`). Deux commits sans image entre eux (rattrapage après une image lente) passent donc par ce `Flush`.
- **Ordre des cibles.** `RenderInterpolationClock.Commit` incrémente `CommitCount`, puis capture ses cibles dans l'ordre de `_targets` (`RenderInterpolationClock.cs:160-164`), qui est l'ordre de rattachement (`Attach` ajoute en fin de liste). `EntityVisibilityRenderState.CaptureStep` capture la transformation de la racine, puis fait P ← L et L ← logique (`EntityVisibilityRenderState.cs:32-43`). En général la racine est rattachée avant la pose, mais rien ne le garantit.
- **`fromAlpha` < 1.** `AdvancePrevious` mélange le squelette précédent au `fromAlpha` du commit (`SkinnedMeshRenderPose.cs:264-283`), et `LocalTransformRenderState.CaptureStep` en fait autant pour la racine (`LocalTransform.cs:205-210`).
- **Valeurs et visibilité (ADR-0351).** `SkinnedMeshRenderPose` garde P et L de sept valeurs de matériau ; `Reset` les rend égales (`_previousValues = _currentValues`). `TryGetDrawnMaterialValues` applique d'abord la capture en attente (`Flush`, `:111-122`). La visibilité dessinée de la racine est capturée au commit par `EntityVisibilityRenderState`, avec la transformation de la racine.
- **Démos.** `CutsceneManualClockDemo` (directeurs à pas, horloge de rendu, `Soldier.glb`) et la variante `CASAENGINE_VFX_RENDER_CLOCK_SAMPLE` d'`EffectAssetDemo` (horloge avancée par la démo, rendu figé à un `Alpha` donné) existent. `AnimationClip`, `JointAnimationTrack` et `RiggedModel.OverrideRuntimeAnimationAssets` sont publics : une démo peut construire un clip compensé dans son code.
- **Tests existants à garder verts** : `ManualClockRenderInterpolationTests` (`AGestureOfNoDuration_IsDrawnAtItsNewPlace`, `AGesture_IsDrawnBetweenItsSteps`…), `SkinnedMeshRenderPoseTests` (dont `CreateCompensatedActor` : une racine à −6 compensée par un joint à +6), `SkinnedMaterialRenderClockTests`, `RenderInterpolationClockTests`.

## Décisions verrouillées

D1 est le choix de l'auteur. D2 à D8 sont des propositions du rédacteur, revues par le vérificateur ; l'approbation du plan les verrouille. Les points O1 à O3 en précisent les valeurs.

| Réf | Décision |
|---|---|
| D1 | Choix de l'auteur (2026-12-21) : règle générique du moteur, qui détecte seul tout placement compensé par l'animation. |
| D2 | *Proposée.* **Déclencheur et note.** Seul un geste de durée nulle qui passe aujourd'hui par `ResetIfPlacement` déclenche la règle, avec les mêmes conditions : directeur avec horloge, racine sur cette horloge. Au moment du geste, après l'écriture de la valeur exacte et **avant** la remise de la racine, chaque `SkinnedMeshComponent` de l'entité qui a une pose de rendu sur cette horloge note le placement. La note garde : l'état précédent **et** l'état courant de `LocalTransformRenderState` avant la remise (ceux du dernier commit), la racine posée (la logique à cet instant) et la matrice du modèle dans le repère de la racine. Le parcours est celui de `RefreshSkinnedRenderPoses` : les composants de l'entité, pas ses entités enfants (limite écrite dans l'ADR-0352 ; leur visibilité suit déjà l'état dessiné du parent, ADR-0351). Si plusieurs gestes tombent au même pas, les états d'avant restent ceux du premier, et la racine posée devient celle du dernier. Un modèle sans pose de rendu sur l'horloge, ou dont la pose différée n'existe pas encore, ne note rien : sa première pose part déjà d'une remise. La remise de la racine elle-même ne change pas. Les remises publiques (`ResetInterpolation`, `Teleport`) ne changent pas. **Racine d'avant au `fromAlpha` (C5).** À l'évaluation, la racine dessinée avant est le mélange de l'état précédent et de l'état courant notés, au `fromAlpha` du commit du pas, comme `LocalTransformRenderState.CaptureStep` le fait (`LocalTransform.cs:205-210`) : `a` est ainsi ce qui était dessiné à l'instant du commit, comme le squelette précédent mélangé par `AdvancePrevious`. Avec `fromAlpha` = 1, c'est l'état courant noté. |
| D3 | *Proposée.* **Détection, à la capture de la pose du pas.** En capture synchrone, au `CaptureStep` du commit du pas. En capture différée, la note est **transférée dans l'état en attente au `CaptureStep`**, après le `Flush` du pas précédent par lequel il commence, comme `_renderTime` l'est dans `_pendingRenderTime` (C1) ; le `Flush` d'un pas n'évalue que la note de ce pas. Ainsi un `Flush` de rattrapage (deux commits sans image) ne consomme pas la note du pas suivant. L'évaluation a lieu une fois la pose du pas lue. Pour chaque joint j, en repère du parent de la racine, échelle comprise : `a_j` est le joint dessiné à l'instant du commit (pose précédente, racine d'avant au `fromAlpha`, D2) ; `b_j` est le joint dessiné au début de l'intervalle avec la coupe de la racine seule (pose précédente, racine posée) ; `c_j` est le joint avec la coupe complète (pose du pas, racine posée). `e_racine` est la mesure de `b − a` (le saut que dessine la règle actuelle) et `e_coupe` celle de `c − a` (le saut du corps si on coupe tout). **Le placement est compensé** si `e_racine` dépasse le seuil minimal **et** si `e_coupe ≤ r × e_racine`. Mesure, seuil minimal et rapport `r` : O1 à O3. Le calcul se fait une fois par placement noté, jamais par image. La note est effacée après l'évaluation, quel qu'en soit le résultat. **Numéro du commit du pas (revue de clôture).** `IRenderInterpolated.CaptureStep` ne reçoit pas le numéro du commit, et `RenderInterpolationClock.Commit` incrémente `CommitCount` avant de capturer ses cibles (`RenderInterpolationClock.cs:160`) : en rattrapage, le `Flush` du pas N−1 s'exécute pendant le `CaptureStep` du commit N, quand `CommitCount` vaut déjà N. Le `CaptureStep` garde donc `CommitCount` avec la note : en synchrone il sert tout de suite ; en différé il est rangé dans l'état en attente avec `_pendingFromAlpha`, et le `Flush` demande la coupe avec ce numéro gardé, jamais avec le `CommitCount` lu au moment du `Flush`. **Références de la pose.** La pose atteint l'horloge par sa `Scope`, qui est l'horloge de la racine (`SkinnedMeshComponent` la construit avec `Owner.RootComponent.RenderInterpolationClock`) ; elle atteint la visibilité de sa racine par son composant (`_materialSource`), puis `Owner.RootComponent`, par une méthode interne de `SceneComponent` qui transmet la demande à son `EntityVisibilityRenderState`, seulement si la racine est encore sur la même horloge. Une pose construite sans son composant, ou dont la `Scope` n'est pas une `RenderInterpolationClock`, ne demande aucune coupe de visibilité. |
| D4 | *Proposée.* **Coupe complète.** Si le placement est compensé : précédent = courant pour les joints, P = L pour les sept valeurs de matériau du modèle, et P = L pour la visibilité dessinée de la racine. Le corps est dessiné **à la pose capturée pour le pas** sur tout l'intervalle, dans les deux modes de capture : rien n'est consommé avant la capture, donc la capture synchrone ne rattrape pas un demi-pas. Au commit suivant, il va de cette pose à celle du pas suivant comme d'habitude. **Pose figée (C6)** : c'est la clé k quand le temps de rendu s'applique ; lors d'un fondu enchaîné, avec un graphe d'animation ou une couche active, ou si l'état est remplacé avant la capture, `SetRenderAnimationTime` est ignoré (ADR-0323) et c'est la pose de logique du pas qui est figée. **Visibilité indépendante de l'ordre des cibles (C2).** `RenderInterpolationClock.Commit` capture ses cibles dans l'ordre de leur rattachement, après avoir incrémenté `CommitCount` (`RenderInterpolationClock.cs:160-164`) ; cet ordre n'est pas garanti (détachement puis rattachement de la racine). La pose qui coupe demande donc la coupe à `EntityVisibilityRenderState` avec le numéro du commit du pas. L'état de visibilité garde le numéro de sa dernière capture : si elle a déjà eu lieu à ce commit, il fait P = L tout de suite ; si elle n'a pas encore eu lieu (la pose a été capturée avant lui, en synchrone), il garde la demande et fait P = L à la fin de sa propre capture de ce commit ; une demande d'un commit plus ancien que sa dernière capture (un pas jamais dessiné, rattrapage en différé) est ignorée. En capture différée, une lecture de la visibilité dessinée de la racine applique d'abord la capture en attente des poses notées de l'entité, comme `TryGetDrawnMaterialValues` le fait pour les valeurs : la visibilité suit la décision dès la première image. Ni la demande ni le numéro n'allouent. |
| D5 | *Proposée.* **Non compensé : rien ne change.** La racine seule reste coupée au geste, et la visibilité reste remise au geste, comme aujourd'hui. Le squelette, les valeurs et la visibilité gardent leurs états. Le dessin est identique, bit pour bit, à celui de `0a7d6145e`. Un geste qui ne déplace aucun joint (`e_racine` sous le seuil minimal) n'est pas compensé. Une entité sans modèle à squelette ne note rien : racine seule, bit pour bit. |
| D6 | *Proposée.* **Sans horloge, bit pour bit.** `ResetIfPlacement` ne fait rien sans horloge : aucune note, aucun calcul. Ne changent pas non plus : les directeurs sans horloge, l'aperçu de l'éditeur (sans horloge), les traces, événements, états des clips et poses de logique. La pose d'ancrage (ADR-0333) et les lectures hors du scope de rendu ne changent pas. Seuls changent le dessin et ce que lit le joint dessiné (`TryGetDrawnJoint`, ADR-0342), et seulement pour un placement compensé. |
| D7 | *Proposée.* **Coût.** La note tient dans des champs de la pose de rendu : des booléens, des matrices et le `fromAlpha`, en double pour l'état en attente du mode différé. Le tampon des positions de joints (`Vector3[nombre de joints]`) est alloué avec la pose de rendu. Le calcul réutilise `_drawnLocal` et `_drawnModel`, puis invalide le dessin mis en cache. La demande de coupe de visibilité tient dans deux entiers. Le numéro du commit du pas est un entier de la note, en double pour l'état en attente du mode différé (D3). Ni pas, ni commit, ni image n'allouent ; les parcours se font en boucles `for`. |
| D8 | *Proposée.* **Décision par modèle, visibilité par entité (C3).** Chaque `SkinnedMeshComponent` décide seul, pour ses joints et ses sept valeurs. Des modèles qui partagent le clip et le squelette décident de même. La visibilité est celle de l'entité : **elle est coupée dès qu'un modèle de l'entité coupe**. Raison : le modèle coupé montre l'état du pas dès α = 0, et la règle d'ADR-0351 « avec le corps » veut que sa visibilité le suive ; un modèle non coupé de la même entité montre déjà la racine posée, et sa visibilité avance d'un pas au plus, l'écart qu'a déjà la remise de la racine seule (O5). Un cas mixte est une limite écrite dans l'ADR-0352. |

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

### ✅ T0.1 — Tests de caractérisation de ce qui ne doit pas changer

- Objectif : figer, avant toute modification, le dessin des cas que D5 et D6 gardent, pour prouver ensuite qu'ils ne bougent pas.
- Fichiers : `CasaEngine.Tests/Cutscenes/ManualClockPlacementCutTests.cs` (nouveau), outils de test repris de `ManualClockRenderInterpolationTests` et de `SkinnedMeshRenderPoseTests` (sans les modifier, ou par une petite extraction locale si nécessaire).
- Étapes :
  1. Construire un acteur à un ou deux joints et deux clips sur un directeur à 15 pas/s avec horloge, en capture synchrone et en capture différée (`[Theory]`).
  2. **Non compensé, translation** : `MoveBy` de durée nulle, puis `PlayClip` d'un clip qui ne compense pas, au même pas. Relever racine et joint dessinés à α = 0, ¼, ½, ¾, 1 sur l'intervalle de la coupe et sur le suivant, et les figer comme attendus.
  3. **Lacet seul non compensé** : `FaceEntity` et `RestoreTransform` de rotation de durée nulle, même relevé.
  4. **`MoveRelative` de durée nulle** et **même clip continué** (pas de changement de clip), même relevé.
  5. **Sans horloge** : même séquence sur un directeur sans horloge ; dessin = logique, trace (événements, pas de fin, état des clips) identique.
  6. **Entité sans squelette** : `MoveBy` de durée nulle sur une entité sans `SkinnedMeshComponent`, avec horloge ; racine et visibilité dessinées relevées (D5).
  7. **Visibilité et valeurs au pas d'un placement non compensé** : `IsVisible`, `Opacity` et teinte changés avant puis après le geste dans le pas ; relevé du dessin, repris par T1.3.
- Validation : `dotnet test --filter ManualClockPlacementCutTests` vert à `0a7d6145e` ; suite complète verte.
- Commit : `test(cutscenes): characterize zero-duration placements on a render clock`
- **Fait (2026-12-21).** 26 tests sur le code de `0a7d6145e` (moteur non modifié), verts ; suite complète verte (13 530 tests) ; builds des deux solutions sans erreur. L'acteur a deux joints (racine et pointe à 1 sur z) ; `MoveBy`, `FaceEntity`, `MoveBy` de lacet seul (`TurnBy`), `RestoreTransform` de rotation, `MoveRelative` et clip continué, en capture différée et synchrone. Constaté : au pas du placement, la racine est dessinée à sa place logique sur tout l'intervalle et le squelette va de la pose d'avant à celle du pas ; la visibilité changée avant le geste est dessinée tout de suite, après le geste à la fin de l'intervalle (O5) ; les valeurs de matériau vont par pas. Une entité sans squelette garde sa visibilité et sa nouvelle place. Sans horloge, la trace est la même que dans les deux modes.

### ✅ T0.2 — Démo de recette, dans l'état d'avant

- Objectif : faire voir à l'auteur un placement compensé, un placement non compensé et un lacet seul, d'abord avec le comportement actuel.
- Fichiers : variante d'une démo existante selon O4 (recommandé : `CasaEngine.Demos/Demos/CutsceneManualClockDemo.cs`, variante choisie par une variable d'environnement), [notes de démo](../engine/demos-check-notes.md).
- Étapes :
  1. Trois acteurs côte à côte, sur un directeur à 15 pas/s et une horloge que la démo avance elle-même (`AdvancesWithWorld = false`), en capture différée. Un quatrième acteur, sur le cas compensé, a **sa propre horloge synchrone** (`World.RuntimeSystems.CreateRenderInterpolationClock(step, captureSkinnedPosesSynchronously: true)`, `WorldRuntimeSystems.cs:107`) et **son propre directeur** à 15 pas/s : la démo n'a aujourd'hui qu'une horloge différée (`CutsceneManualClockDemo.cs:125`). À chaque image, la démo avance les deux horloges du même temps, fait les pas des directeurs, puis valide les deux horloges, chacune après les pas de son directeur.
  2. **Compensé** : un clip construit dans le code de la démo à partir d'un clip du modèle, dont la translation du joint racine est décalée de −D **sur toutes ses clés**, joué au pas d'un `MoveBy` de +D et de durée nulle : le corps reste où il était, comme dans le cas visé. Un décalage sur la seule clé 0 ferait glisser le corps de D pendant le premier pas et ne représenterait pas ce cas. **Non compensé** : le même `MoveBy` avec le clip sans décalage. **Lacet seul** : `FaceEntity` de durée nulle avec le clip d'origine.
  3. Commandes, sur le modèle de la variante `CASAENGINE_VFX_RENDER_CLOCK_SAMPLE` d'`EffectAssetDemo` : **S** fige la logique et le rendu à un `Alpha` donné (variable d'environnement), **R** avance d'un pas puis fige de nouveau, **Espace** rejoue. Une ligne à l'écran donne `Alpha`, le pas dessiné et, par acteur, l'écart dessiné du corps à l'image d'avant le placement.
  4. Capture « avant » figée à α = 0, ¼ et ½ du pas du placement, dans ce commit, puisque la règle n'existe pas encore. Planches hors dépôt.
- Validation : démo lancée ; captures « avant » faites ; le cas compensé montre l'écart de la règle actuelle. Build des deux solutions.
- Commit : `feat(demos): show zero-duration placements compensated by a clip`
- **Fait (2026-12-21).** Variante `CASAENGINE_PLACEMENT_CUT_SAMPLE=1` dans un fichier partiel (`CutsceneManualClockDemo.PlacementCut.cs`) : quatre acteurs, placement au pas 10, `MoveBy` de 1,2 m vers la caméra ; clip compensé construit dans le code à partir de `Idle` (translation du joint racine décalée de −1,2 m sur toutes ses clés, dans un `RiggedModel` chargé pour la variante seule). Touches S, R, Espace ; `CASAENGINE_PLACEMENT_CUT_FREEZE_ALPHA` et `CASAENGINE_PLACEMENT_CUT_PAUSE_AT_PLACEMENT=1` pour les captures. Captures « avant » à α = 0, ¼ et ½ dans `D:/development/r7-runs/placement-cut-20261221/` (hors dépôt) : les deux acteurs compensés sont dessinés à 1,200 m, 0,902 m et 0,603 m de leur place, l'acteur non compensé à 1,2 m, l'acteur tourné à 0,525 m. Les touches n'ont pas été essayées à la main (lancements automatiques) : elles le sont en T2.1. Builds des deux solutions sans erreur, `check-docs` sans violation.

---

## Phase 1 — Règle

### ✅ T1.1 — Note de placement et décision dans la pose de rendu

- Objectif : D3, D4 (joints et valeurs), D5 et D7 dans `SkinnedMeshRenderPose`, sans branchement aux cutscenes.
- Fichiers : `CasaEngine/Framework/Animations/SkinnedMeshRenderPose.cs`, `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs` (méthode interne qui transmet la note), `CasaEngine/Core/Math/LocalTransform.cs` (lecture interne de l'état courant capturé de la racine, si aucune lecture existante ne suffit), `CasaEngine.Tests/Animation/SkinnedMeshRenderPoseTests.cs`.
- Étapes :
  1. `NotePlacement(rootPrevious, rootCurrent, rootPlaced, meshToRoot)` (interne) : garde la note selon D2 (états d'avant du premier geste du pas, racine posée du dernier), sans rien capturer.
  2. **Capture synchrone** : au `CaptureStep`, après `AdvancePrevious` et `CaptureCurrent`, évaluer la note au `fromAlpha` du commit (D2, D3). **Capture différée** : au `CaptureStep`, après le `Flush` du pas précédent, transférer la note dans l'état en attente avec le `fromAlpha` **et le `CommitCount` lu à ce `CaptureStep`** (comme `_pendingRenderTime`), puis l'effacer ; en synchrone, le `CommitCount` lu au `CaptureStep` sert tout de suite ; le `Flush` n'évalue que la note en attente, après `AdvancePrevious` et `CaptureCurrent` (C1). Calcul de `e_racine` et `e_coupe` (valeurs d'O1 à O3) ; si le placement est compensé, précédent = courant, `_previousValues = _currentValues`, et demande de coupe de visibilité avec le numéro gardé du commit du pas, jamais celui lu pendant le `Flush` (D3, D4 ; réalisée par T1.3 ; ici un point d'appel interne sans effet, par le composant et la racine de la pose, D3). Effacer la note évaluée dans tous les cas. Invalider `_drawnVersion`.
  3. Tampon de joints alloué au constructeur (D7) ; aucun LINQ ni closure.
  4. Tests, en synchrone et en différé :
     - **compensé** (`CreateCompensatedActor`) : racine et joint dessinés à α = 0, ½ et 1 égaux à la pose capturée du pas (la clé k avec temps de rendu), puis de cette pose à celle du pas suivant à l'intervalle suivant ;
     - **pose de logique figée** : même cas avec un état remplacé avant la capture (temps de rendu ignoré, C6) : la pose de logique du pas est figée ;
     - **non compensé** : mêmes attendus qu'avant la note ;
     - **lacet** compensé (joint qui contre-tourne) et non compensé (`CreateRotatingJointActor`) ;
     - **bornes du critère** : `e_coupe` juste au-dessous et juste au-dessus de `r × e_racine` ; `e_racine` égal au seuil minimal, juste au-dessous et juste au-dessus ;
     - **`fromAlpha` < 1** : `a` prend la racine d'avant mélangée au même `fromAlpha` que le squelette précédent (C5) ;
     - deux notes au même pas ; note sans changement de racine (`e_racine` nul) ;
     - **rattrapage en différé** : deux commits sans image entre eux, le geste au second ; la note n'est pas consommée par le `Flush` du premier et la coupe vaut pour le second (C1) ;
     - **pose absente** : modèle dont la pose n'est pas sur l'horloge, ou pose différée pas encore créée au moment du geste : aucune note, première pose partie d'une remise comme aujourd'hui ;
     - aucune allocation sur 100 pas avec notes, dans les deux modes (`GC.GetAllocatedBytesForCurrentThread`).
- Validation : build des deux solutions ; `dotnet test` complet ; `SynchronousReset_CapturesThePlacementAndConsumesItsRenderTime` inchangé et vert.
- Commit : `feat(animation): cut the skeleton of a placement it compensates`
- **Fait (2026-12-21).** `SkinnedMeshRenderPose.NotePlacement` garde la note (états d'avant du premier geste, racine posée du dernier), la juge au `CaptureStep` en synchrone, ou la transfère avec le `fromAlpha` et le `CommitCount` du `CaptureStep` en différé, jugée au `Flush` suivant après la remise et la capture ; `a`, `b` et `c` sont posés dans un tampon de joints alloué au constructeur ; `IsCompensated` porte les constantes `PlacementMinimumJump = 1e-4` et `PlacementCutRatio = 0,5`. Les points d'appel de la coupe de visibilité et du rattrapage différé sont internes et vides (branchés en T1.3). `LocalTransform` gagne une lecture interne de ses deux états capturés et de son état de logique (`RenderTransformSample`) ; `SkinnedMeshComponent.NotePlacement` ne transmet la note que si sa pose est celle de l'horloge et de son animation. 31 tests ajoutés, dont les bornes du critère (`MathF.BitIncrement`/`BitDecrement`), un lacet par joint qui contre-tourne, `fromAlpha` < 1, le rattrapage différé et l'allocation sur 100 pas. Contrôle par mutation (critère forcé à faux) : 17 tests de coupe échouent, les attendus non compensés restent verts ; le test de rattrapage a été rendu discriminant (temps de rendu au premier commit). `SynchronousReset_CapturesThePlacementAndConsumesItsRenderTime` inchangé et vert. Builds des deux solutions sans erreur ; suite complète : 13 560 tests sur 13 561 verts, le seul échec (`OpenAlCallbackDeviceLossTests`, son, sans rapport avec la tâche) passe relancé seul ; `check-docs` sans violation.

### ✅ T1.2 — Branchement aux gestes de durée nulle

- Objectif : D2 dans `ResetIfPlacement`.
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`, `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs` (parcours interne des modèles de l'entité, sur le modèle de `RefreshSkinnedRenderPoses`), `CasaEngine.Tests/Cutscenes/ManualClockPlacementCutTests.cs`.
- Étapes :
  1. Dans `ResetIfPlacement`, avant `ResetTransformInterpolation()`, noter le placement sur les modèles de l'entité qui ont une pose de rendu sur la même horloge. Mettre à jour le commentaire.
  2. Tests de directeur, synchrone et différé : `MoveBy` de durée nulle **puis** `PlayClip` compensé au même pas, et `PlayClip` **puis** `MoveBy` ; `RestoreTransform` de position ; `MoveRelative` de durée nulle ; `FaceEntity` compensé ; geste qui vise une autre entité par un rôle (`$nom`) ; un modèle enfant qui n'est pas la racine ; deux entités placées au même pas ; **entité sans squelette**, dessinée exactement comme à `0a7d6145e` (relevé de T0.1) ; **`ResetInterpolation()` (ou `Teleport`) puis un geste de durée nulle au même pas**, dans les deux modes : comportement constaté et écrit sous la tâche, sans « nouvelle racine + ancien squelette » ni allocation. Attendus généraux : jamais « nouvelle racine + ancien squelette » ; corps figé à la pose capturée du pas sur tout l'intervalle ; traces identiques avec et sans la règle.
  3. Les tests de T0.1 passent sans changement.
- Validation : build des deux solutions ; `dotnet test` complet.
- Commit : `feat(cutscenes): cut a zero-duration placement compensated by its clip`
- **Fait (2026-12-21).** `ResetIfPlacement` appelle `SceneComponent.NotePlacement()` (interne) avant `ResetTransformInterpolation()` ; le parcours est celui de `RefreshSkinnedRenderPoses`, avec la matrice du modèle dans le repère de la racine (identité pour la racine), et ne fait rien pour une racine sans volume. 20 tests de directeur ajoutés, dans les deux modes : `MoveBy` puis clip compensé et clip puis `MoveBy`, `FaceEntity`, lacet seul, `RestoreTransform` de position, `MoveRelative`, un modèle enfant de la racine, deux entités placées au même pas par leurs rôles (l'une compensée, l'autre non), trace identique avec et sans horloge, remise puis placement. **Remise (`ResetInterpolation()`) puis geste de durée nulle au même pas, constaté** : en synchrone, la remise capture l'ancienne pose, puis le placement est jugé et coupé ; en différé, la remise prend elle-même la clé du pas (précédent = courant), rien n'est à couper ; dans les deux modes le corps est dessiné à la clé sous la nouvelle racine sur tout l'intervalle, jamais « nouvelle racine + ancien squelette ». Les 26 tests de T0.1 passent sans changement de leurs attendus. Contrôle par mutation (appel retiré) : 17 tests échouent, seul le cas « remise puis placement » en différé reste vert, comme attendu. Un test qui ne dessinait pas avant le placement a été corrigé pour dessiner à chaque pas : sans dessin, le `Flush` de rattrapage du mode différé lit la pose du moment (comportement existant, hors de la règle). Builds des deux solutions sans erreur, suite complète verte (13 581 tests), `check-docs` sans violation.

### ✅ T1.3 — Visibilité et matériaux avec la coupe

- Objectif : D4 pour la visibilité et la règle d'ADR-0351 « avec le corps » sous la coupe.
- Fichiers : `CasaEngine/Framework/Scene/Interpolation/EntityVisibilityRenderState.cs`, `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs` (`TryGetDrawnVisibility` applique d'abord les captures en attente des poses notées), `SkinnedMeshRenderPose.cs`, `CasaEngine.Tests/Effects/SkinnedMaterialRenderClockTests.cs` ou le fichier de T0.1.
- Étapes :
  1. `EntityVisibilityRenderState` garde le numéro du commit de sa dernière capture (`CommitCount` de l'horloge) et une demande de coupe numérotée (D4, C2) : P = L tout de suite si sa capture de ce commit a eu lieu ; à la fin de sa capture de ce commit sinon ; demande d'un commit plus ancien ignorée. Brancher le point d'appel posé en T1.1.
  2. **Plusieurs modèles (D8, C3)** : la visibilité est coupée dès qu'un modèle de l'entité coupe ; chaque modèle garde ses propres valeurs.
  3. En capture différée, appliquer d'abord la capture en attente des poses notées de l'entité quand la visibilité dessinée est lue. Un compteur ou un drapeau sur la racine évite tout parcours sans placement.
  4. Tests, synchrone et différé :
     - `Opacity`, teinte et `IsVisible` changés au pas d'un placement compensé, avant puis après le geste dans le pas : dessinés au nouvel état dès α = 0 ;
     - **ordre des cibles** : visibilité changée après le geste, avec la racine détachée puis rattachée après la pose (la pose capturée avant la visibilité dans le commit) : même résultat que dans l'ordre habituel ;
     - **demande périmée** : rattrapage en différé (deux commits sans image) : la coupe ne touche pas la visibilité du commit suivant ;
     - **deux modèles** sur la même entité, l'un compensé, l'autre non : visibilité coupée, valeurs coupées sur le premier seul ;
     - les mêmes changements au pas d'un placement non compensé : dessin identique à `0a7d6145e` (relevé de T0.1) ;
     - lecture de la visibilité avant toute lecture de la pose dans l'image ;
     - aucune allocation.
- Validation : build des deux solutions ; `dotnet test` complet.
- Commit : `feat(rendering): draw the visibility and materials of a cut body with it`
- **Fait (2026-12-21).** `EntityVisibilityRenderState` garde le numéro de sa dernière capture et une demande de coupe numérotée (`CutAt`) : P = L tout de suite pour le commit déjà capturé, à la fin de sa capture pour un commit à venir, demande plus ancienne ignorée. La pose demande la coupe par `SceneComponent.CutDrawnVisibility` (interne, seulement si la racine est encore sur la même horloge) et, en différé, marque la racine (`MarkPlacementCapturePending`) : `TryGetDrawnVisibility` applique d'abord la capture en attente des poses de l'entité qui jugent un placement, sans parcours quand le drapeau est baissé. 14 tests ajoutés, dans les deux modes : visibilité, opacité et teinte changées avant ou après le geste au pas d'un placement compensé, dessinées au nouvel état dès α = 0 ; ordre des cibles (visibilité détachée puis rattachée, donc capturée après la pose) ; demande périmée d'un pas jamais dessiné ; deux modèles sur la même entité, l'un coupé, l'autre non (visibilité coupée, opacité coupée sur le premier seul) ; aucune allocation sur 100 pas. Le cas non compensé reste couvert par les tests de T0.1, inchangés et verts. Contrôle par mutation : coupe de visibilité débranchée, 8 échecs ; rattrapage différé débranché, 4 échecs (mode différé) ; demande périmée acceptée, 1 échec. Builds des deux solutions sans erreur ; suite complète : 13 594 tests sur 13 595 verts, le seul échec (`WalkMeshStep_DoesNotAllocate`, test d'allocation instable connu, hors du code touché) passe relancé seul trois fois ; `check-docs` sans violation.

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
- Étapes : ADR `Proposed` avec contexte, règle (D2 à D8 et les valeurs d'O1 à O3), conséquences, limites (O5 à O7 ; pose de logique figée quand le temps de rendu ne s'applique pas, C6 ; entités enfants non coupées par le geste de leur parent ; cas mixte de plusieurs modèles), options écartées (critère structurel, coupe de toutes les remises, `ResetInterpolation()` synchrone modifiée).
- Validation : `bash Tools/check-docs.sh --strict` sans violation ; contrôle des noms.
- Commit : `docs(decisions): record the cut of a placement compensated by its skeleton`

---

## Points ouverts

Recommandations du rédacteur, confirmées par la vérification indépendante du 2026-12-21. **Choisies le 2026-12-21** : le coordinateur les approuve sur délégation explicite de l'auteur, après la revue de clôture ; chaque point est tranché par sa recommandation. Les choix des corrections 3 et 5 (visibilité avec plusieurs modèles, racine d'avant au `fromAlpha`) sont verrouillés en D8 et D2.

| Réf | Sujet | Recommandation | Tâche concernée |
|---|---|---|---|
| O1 | **Critère de détection.** (a) Géométrique, D3 : on compare le saut du corps dessiné à celui de la racine. (b) Structurel : un changement de clip au pas du placement suffit, sans mesure. (c) Les deux : un changement de clip, et la mesure. | **(a).** C'est ce que demande D1 (« compensé »). (b) couperait aussi un placement non compensé qui change de clip, et chaque lacet suivi d'un nouveau clip : D5 ne tiendrait plus. (c) manquerait une compensation portée par le même clip relancé. | T1.1 |
| O2 | **Mesure du saut.** Moyenne des distances des joints, distance la plus grande, ou distance du seul joint racine du squelette. | **Moyenne des distances des joints.** Un membre qui part d'un coup (une arme, une jambe) ne fait pas basculer la décision ; le joint racine seul ne voit pas un lacet compensé. | T1.1 |
| O3 | **Seuils.** Rapport `r` et seuil minimal de `e_racine`, constantes du moteur sans option. | **`r` = 0,5**, constante du moteur : le squelette annule au moins la moitié du saut. Une erreur de détection ne coûte qu'un pas de mélange du squelette (à α = 1 les deux variantes dessinent la même chose), alors qu'un cas compensé manqué coûte tout le déplacement. **Seuil minimal = 1e-4**, constante du moteur, en unités du repère du parent de la racine, échelle comprise, comme toute la mesure (D3) : il écarte le bruit numérique et une division par zéro, il ne mesure pas ce qui est visible. Les cas mesurés par l'hôte serviront à vérifier ces valeurs avant la recette. | T1.1 |
| O4 | **Démo.** Variante de `CutsceneManualClockDemo` par variable d'environnement, ou nouvelle démo. | **Variante de `CutsceneManualClockDemo`** : elle a déjà les directeurs à pas, l'horloge et le modèle ; le clip compensé est construit dans son code par les API publiques, décalé sur toutes ses clés ; une seconde horloge, synchrone, avec son directeur, porte l'acteur en capture synchrone (T0.2). | T0.2 |
| O5 | **Visibilité remise au geste pour un placement non compensé.** Aujourd'hui la remise de la racine seule remet aussi la visibilité dessinée, au milieu du pas, donc un pas plus tôt que « avec le corps » quand elle change avant le geste dans le même pas. | **Hors de ce chantier** : D5 garde ce comportement bit pour bit. À rouvrir à part si un cas réel le montre. | — |
| O6 | **`ResetInterpolation()` en capture synchrone** consomme le temps de rendu (le squelette part de la clé puis rattrape un demi-pas). | **Inchangée** : la règle ne passe pas par elle, et son test fixe un contrat public. Le comportement reste écrit dans `render-interpolation.md`. | — |
| O7 | **Compensation au pas suivant.** Un clip qui compense un placement un pas plus tard n'est pas vu par la règle. | **Limite écrite dans l'ADR-0352**, sans traitement : détecter sur deux pas demanderait de retarder le dessin. | T2.2 |

## Hors périmètre

- Les remises publiques (`ResetInterpolation`, `Teleport`) et leur comportement en capture synchrone (O6).
- Les gestes de durée positive, interpolés comme aujourd'hui.
- Le root motion : extraire du clip le déplacement de la racine est un travail de l'hôte ou du convertisseur, pas de ce chantier.
- Les directeurs sans horloge, l'aperçu de l'éditeur et les formats `.cutscene`, `.vfx` et `.particle`, qui ne changent pas.
- La pose d'ancrage (ADR-0333), les effets (ADR-0351, hors visibilité et valeurs du corps coupé) et les pistes caméra, qui ne lisent la coupe que par le joint dessiné.
