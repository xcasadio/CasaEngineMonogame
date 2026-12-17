# Plan agent IA — Lectures au temps de rendu

L'auteur a approuvé et lancé ce plan le 2026-12-17, confirmé la base `0a5d659dc` (O1) et accepté les recommandations O1 à O6 telles qu'écrites. Les décisions D1 à D4 fixent le périmètre. Décision proposée : [ADR-0342](../decisions/0342-read-joints-and-camera-tracks-at-render-time.md).

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser ensemble les questions qui changent le travail ; ne rien inventer, ne rien supposer.
> **Après approbation et lancement explicite** : exécution autonome, tâche par tâche ; arrêt sur ⚠️ Blocked.

## Objectif

Donner aux appelants de dessin deux lectures qui correspondent au même rendu : le transform d'une articulation effectivement dessinée et la caméra effectivement utilisée par la vue. Une piste caméra autonome ou posée par un directeur est rééchantillonnée sur sa courbe au temps de rendu, avec son champ de vision, ses plans et, s'il y a lieu, le suivi du joint dessiné. Ni le skinning ni le déroulement des pistes ne sont reproduits par l'appelant. Les lectures, poses et événements de logique gardent leur résultat au pas.

En amont, permettre au propriétaire d'une horloge qui valide après la logique de figer ensemble la racine et le squelette à chaque pas, même sans dessin entre deux pas. Le mode de capture différée reste celui des appelants existants.

**Équivalent moderne.** Unity distingue l'évaluation de l'[Animator](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/AnimatorUpdateMode.html) à la cadence d'affichage (`Normal`, boucle `Update`) ou au pas fixe, permet d'évaluer un graphe Timeline/Playables [à un temps choisi](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Playables.PlayableDirector.Evaluate.html) et [interpole les poses physiques pour l'image](https://docs.unity3d.com/6000.0/Documentation/Manual/rigidbody-interpolation.html). Unreal sépare l'état du tick et les données de son [thread de rendu](https://dev.epicgames.com/documentation/en-us/unreal-engine/threaded-rendering-in-unreal-engine). Godot [interpole les transforms locaux avant de les transmettre aux enfants](https://docs.godotengine.org/en/stable/tutorials/physics/interpolation/advanced_physics_interpolation.html). Ici on garde la portée ADR-0323, sans nouveau thread ni seconde avance de la logique : on lit la hiérarchie interpolée et on évalue la courbe au temps présenté, sans mélanger ses sorties au pas.

## État vérifié du dépôt (2026-12-17)

- `git status --short --branch` : `chantier/render-time-reads`, arbre propre avant ce plan. `git rev-parse HEAD main` : deux fois `0a5d659dc`. `git rev-list --left-right --count f3f5a777e...main` : `0 20` ; la base d'exécution n'est pas approuvée (O1).
- `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:200,402–419` : `CurrentModelPose` expose la pose logique ; le composant prépare une pose de rendu pour l'horloge de la racine de son entité. `CasaEngine/Framework/Animations/SkinnedMeshRenderPose.cs:229–261` : `RefreshDrawn` interpole les transforms locaux, recompose le modèle privé et produit la palette du skinning ; calcul partagé par version de portée et alpha.
- `CasaEngine/Core/Math/LocalTransform.cs:195–215` : la racine est capturée immédiatement au commit. `CasaEngine/Framework/Animations/SkinnedMeshRenderPose.cs:138–155,174–218` : `CaptureStep` diffère la capture de pose jusqu'à `Flush`, au dessin ou au commit suivant. Sans dessin entre les deux pas, si la nouvelle pose est déjà écrite au commit suivant, `Flush` associe cette pose à l'ancienne racine. `CasaEngine/Framework/Animations/SkinnedMeshAnimationRuntime.cs:375–386` : `SetRenderAnimationTime` ne suffit pas après changement de clip, car `TrySampleRenderPose` exige le même `AnimationState`.
- `CasaEngine/Framework/Scene/Entities/Components/CameraTrackComponent.cs:284–366,454–520` : le temps autonome est privé ; `PoseDriven` calcule sa position par compte de pas ; `SetPose` écrit transform, champ de vision et éventuellement plans sur la caméra. Le suivi ajoute la position de la source ; une perte mémorise le dernier décalage et signale une fois. `CasaEngine/Framework/Scene/Cameras/CameraTrackAsset.cs:442–495` : `TrySample(double, …)` est la lecture sans allocation de la courbe, qui conserve les modes `step`, `linear` et `hermite`.
- `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs:781–827,837–915` : `PoseDrivenCameraTracks` pose après les actions, et le premier pas réinitialise l'interpolation du transform. `CameraShot` est un autre producteur, évalué ensuite ; il arrête la piste active, et une reprise par une piste dessaisit le plan. `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:1616–1671` : le suivi de piste partage la résolution du son, au moyen de `CurrentModelPose` et du transform du maillage.
- `CasaEngine/Framework/Scene/Interpolation/RenderInterpolationClock.cs:55–72,105–153` : alpha borné, portée versionnée, traitement des commits simultanés ou plus rapprochés. `CasaEngine/Framework/Application/CasaEngineGame.cs:777–815` ouvre les portées autour du dessin. `CasaEngine/Framework/Rendering/RenderFrameFactory.cs:15–72` lit vue, projection et œil séparément ; `CasaEngine/Framework/Scene/Entities/Components/PerspectiveCameraComponent.cs:111–145` calcule la projection à partir du champ de vision et des plans courants, avec décalage et échelle d'image. `CasaEngine/Framework/Rendering/ViewManager.cs:303–312` lit directement les matrices pour un rayon de vue ; ce chemin ne doit pas recevoir un mélange de poses.
- [ADR-0323](../decisions/0323-logic-steps-are-drawn-interpolated.md) fixe le retard d'un pas au plus et l'isolation de la logique. Il s'appelait ADR-0318 avant renumérotation (voir [l'index des ADR](../decisions/README.md)) ; l'ADR-0318 actuel porte sur l'inspecteur. [ADR-0321](../decisions/0321-camera-tracks-can-use-hermite-keys.md) définit Hermite, SQUAD et les bornes d'optique. [ADR-0320](../decisions/0320-a-camera-track-may-follow-an-entity-or-a-bone.md), [ADR-0325](../decisions/0325-a-game-driven-director-poses-camera-tracks-at-its-steps.md) et [ADR-0328](../decisions/0328-cutscenes-drive-virtual-camera-shots.md) fixent respectivement le suivi, l'ordre de pose au pas et la propriété de la caméra.

### Lecteurs de la caméra recensés pour T2.1

| Chemin vérifié | Lecture et conséquence |
|---|---|
| `RenderPipeline.cs:504,571`, `RenderFrameFactory.cs:15–72`, `Environment/ReflectionProbeResolver.cs:17` (relatifs à `CasaEngine/Framework/Rendering/`) | L'œil est lu directement pour les lumières et les sondes ; la fabrique lit ensuite vue, projection et œil pour les passes, le culling et les shaders. Ces lectures doivent déjà être cohérentes avant la construction du `RenderFrame`. |
| `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:468`, `Projects/SandBoxGame/SandBoxGame.cs:145–203`, `CasaEngine.Demos/Demos/ColorPipelineDemo.cs:987` | Matrices lues hors de la fabrique, pendant le dessin de sprites, du projet d'exemple et de la démo. Les getters communs évitent de migrer ces chemins et les projections réalisées par les appelants dans `Draw`. |
| `CasaEngine/Framework/Rendering/ScreenTexelGrid.cs:125–142` | Recompose la vue en double depuis les transforms locaux et accepte cette valeur si elle concorde avec la vue de la frame ; sinon reprend la vue de la frame. Pour la caméra opt-in, ne pas sélectionner une reconstitution du transform interpolé ordinaire à la place de l'échantillon de piste. |
| `DebugTools/TransformGizmoComponent.cs:92–119`, `EditorViewportGizmoController.cs:335,468–475,609–612`, `Overlays/EditorCameraFrustum.cs:62–75,126–129`, `Overlays/EditorCameraOverlayCollector.cs:154`, `Overlays/EditorCameraBillboardOverlayRenderer.cs:72` (relatifs à `CasaEngine.Editor/Runtime/`) | Gizmo, frustum et icônes lisent matrices, œil et/ou optique. Le collecteur d'icônes lit la translation de `WorldMatrixNoScale` ; elle doit correspondre à l'œil dessiné sous opt-in. Le chemin de sélection du gizmo utilise une vue, une projection et le même transform monde hors portée. |
| `CasaEngine/Framework/Rendering/ViewManager.cs:304–312` et `CasaEngine.Demos/Demos/WorldSpaceUIDemo.cs:168–193` | Rayons par les mêmes matrices et le viewport. Hors portée (entrée logique), ils lisent la logique ; dans la portée, ils correspondent à la vue dessinée. Le test doit vérifier les deux appels. |
| `CasaEngine/Framework/Application/Components/ScreenEffectComponent.cs:241–247` | Le lecteur direct du transform de cet overlay prend exclusivement une `Camera2dComponent` ; l'opt-in d'une piste perspective ne le touche pas. |

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Une lecture de joint dessiné dans la portée d'interpolation ; `CurrentModelPose` reste la pose de logique. |
| D2 | Une lecture de piste au temps de rendu pour les pistes autonomes et celles posées par un directeur ; elle couvre transform, champ de vision, plans, coupe et suivi d'os. La pose de logique reste séparée. Vérifier les raccords avec `CameraShot` avant de choisir son branchement. |
| D3 | Écriture du plan et d'un ADR `Proposed` autorisée le 2026-12-17 ; aucun code, lancement, push ou merge à ce stade. |
| D4 | Ajout autorisé le 2026-12-17 : pour une horloge pilotée après la logique, pouvoir figer la pose du squelette avec la racine au même commit, sans dessin ni portée ouverte par l'appelant. La capture différée existante reste disponible et inchangée. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/render-time-reads`**, créée depuis `main`. Ne jamais committer sur `main`. Ne pas changer de base avant O1.
- **Une seule tâche à la fois.** Passer de `⏳` à `🚧` au départ, puis à `✅`, `🧪` ou `⚠️` selon la validation ; noter le résultat dans ce fichier et l'inclure dans le commit de la tâche. Ne jamais laisser de tâche en `🚧` en fin de session.
- **Un commit par tâche**, atomique et compilable, message anglais `type(area): summary`. Indexer fichier par fichier sans inclure les changements préexistants. Ne jamais pousser ni fusionner.
- **Ne rien inventer.** Si un point bloquant n'est pas résolu, passer la tâche en ⚠️, préciser la question dans « Points ouverts » et s'arrêter. Les options proposées ne sont pas des décisions acquises.
- **Build obligatoire** selon le périmètre ; tests de `CasaEngine.Tests/CasaEngine.Tests.csproj` pour le code testé. Si un build ou une validation manuelle manque, conserver `🧪` avec le motif exact.
- **Langue** : plan en français ; code, messages de commit, documentation technique et ADR en anglais.
- **Rôles** : les étiquettes et modèles de répartition viennent de la table du coordinateur. `Executor` et `Advanced Executor` sont deux niveaux du rôle moteur `executor` ; `Verifier` correspond à `verifier` dans `AGENTS.md` §8.
- Ne pas allouer dans le chemin chaud ni modifier le `LocalTransform` ou les propriétés de caméra pour simuler un dessin. Pas de dépendance supplémentaire, de format d'asset nouveau ou de dépendance du runtime vers l'éditeur.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` sans erreur ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` sans régression.
- Pour chaque nouveau comportement, conserver une contre-épreuve qui compile sur l'ancien chemin (ou avec le nouveau point d'entrée seul redirigé vers l'ancien chemin) et échoue sur le résultat ; une erreur de compilation faute d'API ne compte pas. Cas numériques à α = 0, ¼, ½, ¾ et 1 ; tolérance de `1e-5` sur les poses et matrices des petites scènes de test, égalité exacte des traces de logique et des valeurs maintenues au pas lorsque la fixture le permet.
- **0 octet managé par frame en régime établi** sur le chemin ajouté. Préchauffer JIT, buffers et caches, puis mesurer sur le même thread via `GC.GetAllocatedBytesForCurrentThread` (outil `CasaEngine.Tests/AllocationWindow.cs`). Exercer au moins 1 000 portées distinctes à alpha variable : première lecture du joint, lecture répétée, piste autonome, piste pilotée avec suivi, et construction de la caméra de vue. Mesurer aussi des changements de pas et des coupes sur des sources préchargées ; exclure montage d'assets, journal et assertions de la fenêtre. Un résultat sur le cache seul ne suffit pas.
- Mesurer aussi séparément la capture synchrone : 0 octet managé sur le chemin de commit après préchauffage, y compris en rattrapage sans dessin ; ne pas compter le coût de changement de clip propre à la logique dans cette fenêtre.
- Démo de référence : `CutsceneDrivenCameraDemo` enrichie d'une lecture visible du joint et d'une piste autonome de comparaison ; à 15 pas/s et 60 images/s, vérifier l'alignement du repère, le changement de focale/plans et un raccord net, puis désactiver l'option pour retrouver le rendu existant. `CutsceneCameraShotDemo` est le témoin des prises de contrôle. Déroulé documenté dans `docs/engine/demos-check-notes.md`.

---

## Phase 0 — Base, témoins et capture synchrone

### ✅ T0.1 — Figer le point de comparaison

- Rôle et modèle : **Executor** — `gpt-6.1-terra` ; tâche courte de prévol.
- Objectif : consigner la base approuvée et les témoins existants, sans modifier le moteur.
- Sources : [ADR-0323](../decisions/0323-logic-steps-are-drawn-interpolated.md), `CasaEngine.Tests/Animation/SkinnedMeshRenderPoseTests.cs`, `CasaEngine.Tests/Cutscenes/ManualClockCameraTrackTests.cs`, `CasaEngine.Tests/Cutscenes/PlayCameraTrackFollowRenderInterpolationTests.cs`.
- Étapes :
  1. Après accord sur O1 et ordre de lancement, relever le SHA, l'état Git et les sélecteurs ciblés du dépôt approuvé ; vérifier la disponibilité des fixtures et de la démo.
  2. Noter le résultat de référence, avec les éventuels échecs préexistants, avant les tâches de rendu.
- Validation : build du runtime et tests ciblés ; consigner tout échec initial comme tel, sans le corriger hors périmètre.
- Commit : `docs(rendering): record render-time read baseline`
- Référence du 2026-12-17 : branche `chantier/render-time-reads`, arbre propre au départ, tête `0ae2d739ad6c0f7118d1599a6fda993d3a698562`, descendante de `0a5d659dc` ; les trois commits au-dessus de la base portent le plan. Les trois fixtures citées et les sources des démos `CutsceneDrivenCameraDemo` et `CutsceneCameraShotDemo` sont présentes ; aucune interface n'a été lancée.
- Validation : `dotnet build CasaEngine.MonoGame.sln --nologo -v:q` réussit, 0 erreur et 1 avertissement au dernier passage (336 avertissements au premier build réussi). `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --nologo -v:q --filter "FullyQualifiedName~CasaEngine.Tests.Animation.SkinnedMeshRenderPoseTests|FullyQualifiedName~CasaEngine.Tests.Cutscenes.ManualClockCameraTrackTests|FullyQualifiedName~CasaEngine.Tests.Cutscenes.PlayCameraTrackFollowRenderInterpolationTests"` réussit : 50 tests, 0 échec, 0 ignoré.
- État initial de l'environnement : ces deux commandes avaient d'abord échoué avant exécution des tests, les sous-modules MGUI et NvgSharp n'étant pas initialisés. Après initialisation aux commits épinglés, dont `6958902586b9391ffd527a740744bd5bca23ac10` pour MGUI récupéré depuis un clone local, les deux commandes ci-dessus réussissent ; aucun moteur n'a été modifié.

### ✅ T0.2 — Figer le squelette au commit de la racine

- Rôle et modèle : **Advanced Executor** — `gpt-6.2-sol`.
- Objectif : fournir la capture opt-in retenue en O6, indépendante des futures lectures, et livrable seule. T1.1 est placée ensuite pour valider la lecture contre une palette correcte en rattrapage ; T2.2 en dépend pour le suivi du joint. T2.1 (piste autonome sans suivi) n'a pas cette dépendance technique et garde sa place dans la phase caméra.
- Fichiers : `CasaEngine/Framework/Scene/Interpolation/RenderInterpolationClock.cs`, `CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs`, `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs`, `CasaEngine/Framework/Animations/SkinnedMeshRenderPose.cs`, `CasaEngine.Tests/Animation/SkinnedMeshRenderPoseTests.cs`, `CasaEngine.Tests/Cutscenes/ManualClockRenderInterpolationTests.cs`, `docs/engine/render-interpolation.md`.
- Étapes :
  1. En mode synchrone, au commit effectué après les écritures de logique du pas, conserver dans les buffers de rendu les transforms locaux des joints de ce pas. Le commit suivant ne doit pas relire la pose de logique pour le snapshot déjà capturé. Réutiliser la préparation de `SetRenderAnimationTime` lorsqu'un échantillon valide est demandé, pendant que l'état est encore celui du pas. Ne pas construire la palette de skinning dans `Commit` ni avancer l'animation.
  2. À l'attache d'une racine avec un maillage déjà prêt, initialiser les deux snapshots de pose **au même instant** que ceux de la racine, sur les deux chemins d'attache de `SceneComponent`. Aucun reset initial en attente dans le constructeur synchrone. En mode synchrone, `ResetInterpolation` suppose le placement **et** la pose finalisés : `ResetRenderPose` synchronise si nécessaire, et `Reset()` fige immédiatement les deux côtés avec la racine, invalide le cache et ne laisse aucun reset en attente. Un temps de rendu donné avant le reset est utilisé s'il est valable pour cet état, sans le reporter à un pas ultérieur.
  3. Si le runtime du maillage n'existe pas encore à l'attache ou est remplacé, l'inscrire dès qu'une pose valide est disponible côté logique, avant le prochain commit de cette pose. Ce premier état est un placement : réinitialiser ensemble la racine et les poses concernées à ce point, sans reconstruire d'historique pour les joints absents. `SyncRenderPose` au dessin ne crée ni ne réinitialise d'historique synchrone : un maillage pas encore inscrit n'est pas soumis avec une racine historique et une pose de logique. Ne pas modifier le chemin différé d'initialisation, de reset ou de destruction.
  4. Garder les règles de la racine pour les commits simultanés et la reprise `fromAlpha`. Documenter l'ordre des écritures, l'opt-in et le mode par défaut.
- Validation :
  - Cas chiffré à un joint et deux clips : après une lecture préparatoire **pour le témoin différé**, valider `(racine = 0, joint = 6)`, changer de clip, valider `(racine = 6, joint = 0)`, sans lecture de palette ni portée entre ces deux commits. Composer ensuite palette et racine dessinées à α = 0, ¼, ½, ¾ et 1 : `6 / 6 / 6 / 6 / 6` contre `0 / 1,5 / 3 / 4,5 / 6` sur l'ancien chemin ; logique exactement à 6. Refaire avec `SetRenderAnimationTime` au premier des deux commits, sans en faire un prérequis du mode synchrone.
  - Cas d'initialisation **sans aucune lecture préparatoire** : attacher à `(racine = −6, joint = 12)`, puis valider les deux états ci-dessus et ouvrir la première portée seulement après les deux commits. Le suivi de la racine et de la pose reste compensé à tous les alphas ; refaire avec un second commit rapproché pour que `fromAlpha` conserve une contribution de l'état d'attache. Dans un cas séparé, vérifier le premier intervalle avant le second commit pour détecter un reset initial différé. Répéter avec un placement/reset explicite sans dessin préparatoire, puis un runtime qui devient prêt après un premier commit (et un remplacement de runtime) : la première pose disponible repart de la racine du même instant.
  - Témoin différé inchangé : `AStepCommittedBeforeTheMeshIsUpdated_TakesThePoseOfItsFrame`, avec le commit avant la mise à jour du maillage. Comparer temps et événements d'animation, exercer les commits simultanés et mesurer les allocations du commit.
- Commit : `feat(animation): capture skinned poses with their root step`
- Validation du 2026-12-17 : `dotnet build CasaEngine.MonoGame.sln --nologo -v:q -clp:Summary` et `dotnet build CasaEngine.Editor.MonoGame.sln --nologo -v:q -clp:Summary` réussissent (0 erreur, respectivement 242 et 4 avertissements). `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --nologo -v:q --filter "FullyQualifiedName~SkinnedMeshRenderPoseTests|FullyQualifiedName~ManualClockRenderInterpolationTests|FullyQualifiedName~ManualClockCameraTrackTests|FullyQualifiedName~PlayCameraTrackFollowRenderInterpolationTests|FullyQualifiedName~RenderInterpolation" -clp:Summary` : 177 réussis, aucun échec ni ignoré. Aucune interface lancée.
- Preuves : dans les deux variantes du changement de clip, la position composée reste à 6 aux cinq alphas en synchrone et vaut 0 / 1,5 / 3 / 4,5 / 6 en différé. En redirigeant temporairement `CaptureStep` vers la capture différée, les deux variantes synchrones échouent sur la position composée et les deux témoins différés passent. Le chemin synchrone est rétabli. Attache, reset, arrivée tardive et remplacement du runtime, commits simultanés et reprise à intervalle raccourci vérifiés ; traces de temps et d'événements identiques. Mesure : 0 octet managé sur 1 200 commits sans dessin après préchauffage, avec ou sans échantillonnage explicite.

## Phase 1 — Lecture du joint dessiné

### ✅ T1.1 — Lire le joint issu de la palette

- Rôle et modèle : **Advanced Executor** — `gpt-6.2-sol`.
- Objectif : fournir la lecture retenue en O2 sans exposer de buffer modifiable. Sur la base de T0.2, vérifier aussi la lecture après des pas sans dessin.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs`, `CasaEngine/Framework/Animations/SkinnedMeshRenderPose.cs`, `CasaEngine.Tests/Animation/SkinnedMeshRenderPoseTests.cs`.
- Étapes :
  1. Réutiliser `RefreshDrawn` avant ou après la soumission du maillage, avec le même cache de portée. Lire le transform en espace modèle calculé pour la palette, **pas** la matrice de skinning qui inclut la pose inverse de liaison, ni une interpolation des positions modèle des deux extrémités.
  2. Suivre la convention O2 hors portée et en l'absence de pose. Ne modifier ni l'animation, ni sa capture, ni `CurrentModelPose` (même en pleine portée).
- Validation : parent en rotation + enfant décalé (distingue la composition locale du mélange des deux positions) ; comparaison au joint utilisé pour la palette à chaque alpha, avant et après lecture de la palette ; `SetRenderAnimationTime` divergent de la logique, reset et lecture hors portée. Vérifier l'absence de changement de pose, temps et événements de logique et mesurer les allocations.
- Commit : `feat(animation): expose the drawn model joint transform`
- Validation du 2026-12-17 : `dotnet build CasaEngine.MonoGame.sln --nologo -v:q -clp:Summary` et `dotnet build CasaEngine.Editor.MonoGame.sln --nologo -v:q -clp:Summary` réussissent (0 erreur, respectivement 242 et 4 avertissements). `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --nologo -v:minimal --filter "FullyQualifiedName~SkinnedMeshRenderPoseTests|FullyQualifiedName~ManualClockRenderInterpolationTests|FullyQualifiedName~ManualClockCameraTrackTests|FullyQualifiedName~PlayCameraTrackFollowRenderInterpolationTests|FullyQualifiedName~RenderInterpolation" -clp:Summary` : 181 réussis, aucun échec ni ignoré. Aucune interface lancée.
- Preuves : joint enfant et palette concordants à `1e-5` aux cinq alphas après application de l'inverse de liaison ; lecture avant/après la palette, reset, temps de rendu distinct, lecture logique hors portée, indices invalides et commits sans dessin vérifiés. La pose, le temps et le compteur d'événements logiques restent identiques. La contre-épreuve avec le même point d'entrée renvoyant la pose de logique compile et fait échouer les cinq cas sélectionnés (hiérarchie, échantillonnage et trois rattrapages) ; le chemin correct est rétabli. Mesure après préchauffage : 0 octet managé pour la première lecture et la lecture répétée dans chacune des 1 200 portées, avec alphas, poses, commits et resets variables.

## Phase 2 — Lecture de piste et production de la vue

### 🧪 T2.1 — Échantillonner une piste autonome pour la vue

- Rôle et modèle : **Advanced Executor** — `gpt-6.2-sol`.
- Objectif : faire consommer à la vue et à la projection d'éléments dessinés la même pose et la même optique, sans changer l'API de lecture logique existante.
- Fichiers : `CameraTrackComponent.cs`, `CameraComponent.cs`, `PerspectiveCameraComponent.cs` et `SceneComponent.cs` dans `CasaEngine/Framework/Scene/Entities/Components/`, `CasaEngine/Framework/Rendering/ScreenTexelGrid.cs`, `CasaEngine.Tests/Video/CameraTrackComponentTests.cs`, `CasaEngine.Tests/Rendering/RenderInterpolationDrawPathTests.cs`. `RenderFrameFactory` et les lecteurs recensés restent sur les getters existants.
- Étapes :
  1. Sur l'opt-in retenu en O3, capturer les positions de piste aux commits de l'horloge existante, pour le même propriétaire et la même génération. Pour une paire compatible : `p = pAvant + (pAprès − pAvant) × alpha`, en double, sans extrapolation. Respecter les commits au même instant, le point de reprise `fromAlpha` et les frames sans pas ; sur un raccourcissement d'intervalle, repartir de la position de piste présentée, pas de la pose matricielle. La piste autonome fournit sa position issue de `_time` ; `Draw` ne l'avance jamais.
  2. Appeler `CameraTrackAsset.TrySample(p, …)` et servir le même échantillon par les getters existants : `ViewMatrix`, `ProjectionMatrix`, `Position`, `FieldOfView`, `NearPlane` et `FarPlane`. Le transform monde de la caméra en dessin doit donner le même œil et la même orientation que l'inverse de la vue (y compris les lecteurs directs recensés). L'échantillon est partagé par portée ; aucun état de logique n'est écrit et aucun cache de matrice de logique n'en dépend. Respecter l'espace de la piste, les parents, l'aspect de la vue, `PictureOffset` et `PictureScale`. Sans plage, conserver les plans de la caméra ; la projection ne réutilise pas un cache d'un autre viewport.
  3. Conserver le chemin antérieur pour une caméra non opt-in, une portée fermée ou une piste vidéo. Une piste qui n'a pas encore fourni de clé ne doit pas fabriquer de pose ; une coupe ou une fin ne doit pas rééchantillonner un ancien propriétaire.
- Validation : Hermite/SQUAD non linéaires sur position, rotation, FOV et plans ; le milieu diffère du mélange des deux poses de logique. Tester `step` de part et d'autre d'une clé, `linear`, piste sans plage, deux rectangles de vue, décalage/échelle et ordre des lectures. Pour une même vue, vérifier `RenderFrame.View * Projection` contre le produit direct utilisé par `SpriteRendererComponent`, ainsi que l'œil et la cohérence du rayon au dessin ; le rayon `ViewToWorldRay` relu hors portée doit être celui de la logique. Vérifier temps, optique et pose logiques inchangés. Lancer `CutsceneDrivenCameraDemo` et `CutsceneCameraShotDemo` sans opt-in et consigner le résultat avant de rendre la tâche.
- Commit : `feat(rendering): sample standalone camera tracks for drawing`
- Validation du 2026-12-17 : `dotnet build CasaEngine.MonoGame.sln --nologo -v:q -clp:Summary` et `dotnet build CasaEngine.Editor.MonoGame.sln --nologo -v:q -clp:Summary` réussissent (0 erreur, respectivement 250 et 463 avertissements). Avec `SDL_VIDEODRIVER=dummy`, `dotnet test CasaEngine.Tests\CasaEngine.Tests.csproj --nologo -v:minimal --filter 'FullyQualifiedName~CameraTrackComponentTests|FullyQualifiedName~CameraTrackAssetTests|FullyQualifiedName~ManualClockCameraTrackTests|FullyQualifiedName~PlayCameraTrackFollowRenderInterpolationTests|FullyQualifiedName~RenderInterpolation|FullyQualifiedName~CameraShotCutsceneActionTests|FullyQualifiedName~ScreenTexelGridTests|FullyQualifiedName~CameraDepthRangeTests|FullyQualifiedName~SkinnedMeshRenderPoseTests' -clp:ErrorsOnly` : 348 réussis, aucun échec ni ignoré.
- Preuves : courbe et optique vérifiées aux cinq alphas, caméra sous un parent tourné et interpolé, deux aspects puis retour au premier dans la même portée, projection directe et rayon concordants, pose/temps/optique logiques inchangés. Témoin compilé sans substitution : cinq cas échouent sur la pose ou l'optique. Témoin compilé avec la reconstruction ordinaire de la vue : grille décalée de 1 pixel. Chemins corrects rétablis. Après préchauffage : 0 octet managé sur 1 200 portées distinctes de première lecture et de relecture, avec commits, coupes et construction de frame.
- **Démos à lancer**, avec T2.2 sur accord de l'auteur ; aucune démo, fenêtre visible ou Launcher lancé. Depuis `CasaEngine.Demos`, préparer `$env:CASAENGINE_START_DEMO = 'Cutscene driven camera demo'` puis `dotnet run --no-build --project .\CasaEngine.Demos.csproj` ; répéter avec `'Cutscene camera shot demo'`. Garder `SampleCameraTrackAtRenderTime` désactivé : vérifier les coupes aux pas 0/31/77, le saut au pas 45 et le suivi de la tête dans la première ; vérifier coupe, ease, suivi de la main puis retour amorti dans la seconde. La touche I permet la comparaison du rendu interpolé et des pas entiers sans activer l'opt-in de cette tâche.

### 🧪 T2.2 — Brancher les pistes pilotées, le suivi et les coupes

- Rôle et modèle : **Advanced Executor** — `gpt-6.2-sol`.
- Objectif : utiliser la lecture de T2.1 au temps présenté sans déplacer `PoseDrivenCameraTracks` ni en faire un ordonnanceur de rendu. Dépend de T0.2, T1.1 et T2.1 pour éprouver le suivi après rattrapage.
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs`, `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`, `CasaEngine/Framework/Scene/Entities/Components/CameraTrackComponent.cs`, `CasaEngine.Tests/Video/CameraTrackComponentFollowTests.cs`, `CasaEngine.Tests/Cutscenes/ManualClockCameraTrackTests.cs`, `CasaEngine.Tests/Cutscenes/ManualClockCameraFollowTests.cs`, `CasaEngine.Tests/Cutscenes/CameraShotCutsceneActionTests.cs`.
- Étapes :
  1. Réutiliser le calcul `step × num / (den × StepsPerSecond)` et capturer après la pose logique et les autres actions du pas. Le directeur ne valide pas l'horloge à la place de son propriétaire. Préserver la clé/fin décidée par `PoseDriven`, le play token et `PlayGeneration` ; un début de morceau invalide les deux côtés de la paire, même si l'asset est le même.
  2. Partager le suivi dessiné entre piste pilotée et piste autonome (`CameraTrackComponent.Play(follow)`), y compris lorsque `Update` autonome reprend `_lastPose`. Séparer cette lecture de celle qui sert à la logique et au son. Pour un joint, composer le transform modèle de T1.1 avec le transform monde dessiné du maillage ; pour une entité, lire sa racine dessinée. Appliquer le décalage ADR-0320 et les règles O4, sans toucher à la résolution logique ni à son journal. Ne pas conserver une source, une génération ou un asset ancien au travers d'une reprise.
  3. Vérifier la priorité existante de `CameraShot` et les transitions piste → plan et plan → piste. Mesurer le raccord entre le repère du joint dessiné et la caméra au premier rendu après une coupe. Appliquer O5 ; ne pas relancer un plan ou réévaluer son amortissement dans `Draw`.
- Validation : scène pilotée à trois morceaux dont un suit un joint sous un parent en rotation, et test autonome via `Play(follow)` avec le même type de cible (inclure un `Update` sans nouvelle clé sur une piste `step`). Dans les deux cas, avant/après lecture de la palette, l'offset de la caméra se mesure depuis le joint dessiné, pas depuis le joint logique. Tester plusieurs pas sans dessin, commits au même instant, rattrapage et coupes franches à α = 0 et aux valeurs intermédiaires avec FOV/plans différents ; couvrir arrêt, fin, perte de source, retrait ou changement de squelette, changement d'horloge et prise de contrôle par piste ou `CameraShot`. Comparer poses, pas de fin, événements et compteurs de logique avec/sans opt-in ou nombre différent de dessins ; mesurer 0 octet sur les deux suivis dessinés. Lancer `CutsceneDrivenCameraDemo` et `CutsceneCameraShotDemo` sans opt-in et consigner le résultat avant de rendre la tâche.
- Commit : `feat(cutscenes): draw driven tracks from the presented time`
- Validation du 2026-12-17 : `dotnet build CasaEngine.MonoGame.sln --nologo -v:q "-clp:ErrorsOnly;Summary"` et `dotnet build CasaEngine.Editor.MonoGame.sln --nologo -v:q "-clp:ErrorsOnly;Summary"` réussissent (0 erreur, respectivement 242 et 4 avertissements). Avec `SDL_VIDEODRIVER=dummy`, `dotnet test CasaEngine.Tests\CasaEngine.Tests.csproj --nologo -v:minimal --filter "FullyQualifiedName~CameraTrack|FullyQualifiedName~ManualClockCameraFollowTests|FullyQualifiedName~CameraShotCutsceneActionTests|FullyQualifiedName~RenderInterpolation|FullyQualifiedName~ScreenTexelGridTests|FullyQualifiedName~CameraDepthRangeTests|FullyQualifiedName~SkinnedMeshRenderPoseTests" -clp:ErrorsOnly` : 498 réussis, 27 ignorés, 0 échec. La suite sans filtre (`dotnet test CasaEngine.Tests\CasaEngine.Tests.csproj --no-build --nologo -v:minimal -clp:ErrorsOnly`, même mode) : 12 482 réussis, 505 ignorés, 0 échec.
- Preuves : raccord à `1e-5` entre caméra et joint de la palette aux cinq alphas, avant/après lecture de la palette, sur trois morceaux et en reprise sans dessin ; trace de logique identique avec et sans opt-in (poses, temps de clip, événement d'animation, générations et fins). Hermite vérifié sur un intervalle raccourci et des commits simultanés. Fin naturelle et offset figé, arrêt, reprise du même asset, perte de source, squelette remplacé et horloge incompatible vérifiés. La contre-épreuve compilée sur l'ancien raccord échoue sur les six cas sélectionnés, dont `CameraShot` avec une transition douce avant la fin de présentation de la piste ; chemin correct rétabli. Après préchauffage : 0 octet managé sur 1 200 portées distinctes pour chacun des deux suivis, avec première lecture, construction de frame, relectures, pas et coupes.
- Raccord `CameraShot` : à α = 0, écart mesuré entre l'œil (moins son offset) et le joint dessiné dans la fixture à 30 pas/s : `0,2` unité sans ancrage ADR-0333, `0,133333` avec ; retour à la piste à moins de `1e-5` de l'offset de référence. Le plan virtuel reste évalué à son pas, sans nouvel amortissement au dessin.
- **Démos à lancer**, avec T2.1 sur accord de l'auteur ; aucune démo, fenêtre visible ou Launcher lancé. Depuis `CasaEngine.Demos`, régler `$env:CASAENGINE_START_DEMO = 'Cutscene driven camera demo'`, puis `dotnet run --no-build --project .\CasaEngine.Demos.csproj` ; répéter avec `'Cutscene camera shot demo'`. Garder l'opt-in de lecture désactivé : vérifier les coupes aux pas 0/31/77, le saut au pas 45 et le suivi de la tête, puis la coupe, l'ease, le suivi de la main et le retour amorti. Comparer avec et sans interpolation via I, et avec et sans ancrage de clip dans la démo des plans.

## Phase 3 — Démo, documentation et vérification

### ⏳ T3.1 — Rendre les lectures observables

- Rôle et modèle : **Advanced Executor** — `gpt-6.2-sol`.
- Objectif : reproduire les deux lectures avec la démo générique et documenter le contrat effectivement livré.
- Fichiers : `CasaEngine.Demos/Demos/CutsceneDrivenCameraDemo.cs`, `docs/engine/render-interpolation.md`, `docs/engine/camera-behaviour-components.md`, `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`, `docs/engine/demos-check-notes.md`.
- Étapes :
  1. Dans la démo, projeter un repère sur l'articulation visible avec la même caméra que la vue ; montrer une piste autonome à optique animée, une piste pilotée suivie et une coupe ; comparer avec/sans opt-in.
  2. Documenter les lectures de logique et de dessin, l'ordre des commits, les espaces de coordonnées, l'activation et les limites retenues.
- Validation : lancer la démo enrichie et le témoin `CutsceneCameraShotDemo` depuis le thème Cutscenes ; consigner le raccord visible, le cas sans opt-in et la procédure de recette.
- Commit : `docs(rendering): demonstrate render-time camera and joint reads`

### ⏳ T3.2 — Vérifier l'isolation et le coût

- Rôle et modèle : **Verifier** — Claude Opus (`claude-opus-5.5`).
- Objectif : vérification indépendante des preuves, sans corriger le code examiné.
- Sources : commits T0.2 à T3.1, contre-épreuves, mesures d'allocations et démos existantes.
- Étapes :
  1. Rejouer la validation globale ; vérifier que la contre-épreuve échoue pour la bonne raison et que le chemin normal ne se contente pas de réutiliser un cache déjà chaud.
  2. Revoir durée de vie, accès avant/après le dessin, matrices par vue, propriété aux coupes et intégrité des traces logiques ; noter le verdict et ce qui reste à voir par l'auteur.
- Validation : verdict motivé avec résultats chiffrés ; toute régression ou preuve absente est signalée. L'ADR reste `Proposed` jusqu'à décision de l'auteur.
- Commit : `docs(rendering): record independent render-read verification`

---

## Points ouverts

Questions groupées à trancher à l'approbation ; une réponse manquante qui change l'implémentation bloque la tâche concernée.

| Réf | Question et recommandation | Tâche concernée |
|---|---|---|
| O1 | Quelle base retenir ? Recommandation : approuver explicitement le `main` local observé `0a5d659dc` (20 commits après `f3f5a777e`) si son adoption est voulue ; sinon indiquer le SHA à utiliser. Ne pas déplacer la branche ni lancer sans accord. **Décidé : recommandation acceptée, 2026-12-17.** | T0.1 |
| O2 | Quel contrat de lecture du joint ? Recommandation : `TryGetDrawnJoint(int, out Matrix)` (nom et signature proposés), transform modèle par valeur ; dans la portée, le joint réellement dessiné ; sinon la pose courante si valide, `false` sans pose ou pour un index absent. Aucun objet pose mutable ni nouveau registre de noms. **Décidé : recommandation acceptée, 2026-12-17.** | T1.1 |
| O3 | Valider le choix des getters existants dans la portée (T2.1), avec opt-in explicite non sérialisé lié à l'horloge de la caméra. Un canal de lecture parallèle laisserait les sprites, l'éclairage et les projections directes sur une autre caméra que la vue. Comme dans ADR-0323, les getters lisent l'état présenté dans la portée ; hors portée, horloge désactivée ou piste vidéo, pas de substitution. **Décidé : recommandation acceptée, 2026-12-17.** | T2.1 |
| O4 | Que dessiner aux limites d'une génération ou si le suivi ne peut pas partager le temps de rendu ? Recommandation : à la coupe prendre la pose entrante et son optique seules, suivre la source effectivement dessinée lorsqu'elle est sur la même horloge (ou fixe), puis figer le dernier décalage logique valide sur perte/incompatibilité sans diagnostic dans `Draw`. À la fin naturelle, garder la dernière pose de la génération sans laisser le suivi vivre au-delà de l'arrêt ; à un arrêt explicite, détachement ou remplacement, retirer le producteur de rendu. Tester le dernier intervalle distinctement du premier rendu de la génération suivante. **Décidé : recommandation acceptée, 2026-12-17.** | T2.2 |
| O5 | Au-delà du raccord de propriété, faut-il dessiner `CameraShot` à partir de ses propres points suivis ? Recommandation : ne pas inclure un nouvel évaluateur de `CameraShot` dans ce lot. Prouver d'abord le raccord et mesurer le décalage visible du joint lorsque le plan détient la caméra (avec et sans lecture d'ancrage ADR-0333). Si ce décalage impose un changement de comportement des plans, s'arrêter et soumettre cette extension à l'auteur. **Décidé : recommandation acceptée, 2026-12-17.** | T2.2, T3.2 |
| O6 | Comment choisir la capture synchrone ? Recommandation : un mode opt-in fixé à la création de l'horloge, réservé au propriétaire qui valide après la pose définitive, sans modifier la signature des points d'entrée existants ni imposer que l'avance du temps soit manuelle. Un seul `Commit` fige les deux états ; pas de second appel par maillage ni de bascule avec un snapshot en attente. **Décidé : recommandation acceptée, 2026-12-17.** | T0.2 |

## Hors périmètre

- Réécriture du skinning, de l'animation de logique, de la planification des cutscenes, du suivi audio ou des transitions propres à `CameraShot`.
- Nouveau format d'asset, nouvelle horloge vidéo, interpolation des poids de morphing, migration des caméras existantes ou changement de l'aperçu d'éditeur.
- Intégration dans une application, recette de l'auteur, changement de pointeur, publication ou fusion.
