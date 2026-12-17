# Plan agent IA — Lectures au temps de rendu

L'auteur a autorisé l'écriture de ce plan et l'ajout de la capture synchrone le 2026-12-17, pas leur exécution. Les décisions D1 à D4 fixent le périmètre ; les recommandations O1 à O6 sont soumises ensemble à l'approbation. Décision proposée : [ADR-0342](../decisions/0342-read-joints-and-camera-tracks-at-render-time.md).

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
- `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:200,402–419` : `CurrentModelPose` expose la pose logique ; le composant prépare une pose de rendu pour l'horloge de la racine de son entité. `CasaEngine/Framework/Animations/SkinnedMeshRenderPose.cs:228–257` : `RefreshDrawn` interpole les transforms locaux, recompose le modèle privé et produit la palette du skinning ; calcul partagé par version de portée et alpha.
- `CasaEngine/Core/Math/LocalTransform.cs:195–215` : la racine est capturée immédiatement au commit. `CasaEngine/Framework/Animations/SkinnedMeshRenderPose.cs:138–155,178–225` : `CaptureStep` diffère la capture de pose jusqu'à `Flush`, au dessin ou au commit suivant. Sans dessin entre les deux pas, si la nouvelle pose est déjà écrite au commit suivant, `Flush` associe cette pose à l'ancienne racine. `CasaEngine/Framework/Animations/SkinnedMeshAnimationRuntime.cs:375–386` : `SetRenderAnimationTime` ne suffit pas après changement de clip, car `TrySampleRenderPose` exige le même `AnimationState`.
- `CasaEngine/Framework/Scene/Entities/Components/CameraTrackComponent.cs:284–366,454–520` : le temps autonome est privé ; `PoseDriven` calcule sa position par compte de pas ; `SetPose` écrit transform, champ de vision et éventuellement plans sur la caméra. Le suivi ajoute la position de la source ; une perte mémorise le dernier décalage et signale une fois. `CasaEngine/Framework/Scene/Cameras/CameraTrackAsset.cs:442–495` : `TrySample(double, …)` est la lecture sans allocation de la courbe, qui conserve les modes `step`, `linear` et `hermite`.
- `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs:781–827,837–915` : `PoseDrivenCameraTracks` pose après les actions, et le premier pas réinitialise l'interpolation du transform. `CameraShot` est un autre producteur, évalué ensuite ; il arrête la piste active, et une reprise par une piste dessaisit le plan. `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:1616–1671` : le suivi de piste partage la résolution du son, au moyen de `CurrentModelPose` et du transform du maillage.
- `CasaEngine/Framework/Scene/Interpolation/RenderInterpolationClock.cs:55–72,105–153` : alpha borné, portée versionnée, traitement des commits simultanés ou plus rapprochés. `CasaEngine/Framework/Application/CasaEngineGame.cs:777–815` ouvre les portées autour du dessin. `CasaEngine/Framework/Rendering/RenderFrameFactory.cs:15–72` lit vue, projection et œil séparément ; `CasaEngine/Framework/Scene/Entities/Components/PerspectiveCameraComponent.cs:111–145` calcule la projection à partir du champ de vision et des plans courants, avec décalage et échelle d'image. `CasaEngine/Framework/Rendering/ViewManager.cs:303–312` lit directement les matrices pour un rayon de vue ; ce chemin ne doit pas recevoir un mélange de poses.
- [ADR-0323](../decisions/0323-logic-steps-are-drawn-interpolated.md) fixe le retard d'un pas au plus et l'isolation de la logique. Il s'appelait ADR-0318 avant renumérotation (voir [l'index des ADR](../decisions/README.md)) ; l'ADR-0318 actuel porte sur l'inspecteur. [ADR-0321](../decisions/0321-camera-tracks-can-use-hermite-keys.md) définit Hermite, SQUAD et les bornes d'optique. [ADR-0320](../decisions/0320-a-camera-track-may-follow-an-entity-or-a-bone.md), [ADR-0325](../decisions/0325-a-game-driven-director-poses-camera-tracks-at-its-steps.md) et [ADR-0328](../decisions/0328-cutscenes-drive-virtual-camera-shots.md) fixent respectivement le suivi, l'ordre de pose au pas et la propriété de la caméra.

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

### ⏳ T0.1 — Figer le point de comparaison

- Rôle et modèle : **Executor** — `gpt-6.1-terra` ; tâche courte de prévol.
- Objectif : consigner la base approuvée et les témoins existants, sans modifier le moteur.
- Sources : [ADR-0323](../decisions/0323-logic-steps-are-drawn-interpolated.md), `CasaEngine.Tests/Animation/SkinnedMeshRenderPoseTests.cs`, `CasaEngine.Tests/Cutscenes/ManualClockCameraTrackTests.cs`, `CasaEngine.Tests/Cutscenes/PlayCameraTrackFollowRenderInterpolationTests.cs`.
- Étapes :
  1. Après accord sur O1 et ordre de lancement, relever le SHA, l'état Git et les sélecteurs ciblés du dépôt approuvé ; vérifier la disponibilité des fixtures et de la démo.
  2. Noter le résultat de référence, avec les éventuels échecs préexistants, avant les tâches de rendu.
- Validation : build du runtime et tests ciblés ; consigner tout échec initial comme tel, sans le corriger hors périmètre.
- Commit : `docs(rendering): record render-time read baseline`

### ⏳ T0.2 — Figer le squelette au commit de la racine

- Rôle et modèle : **Advanced Executor** — `gpt-6.2-sol`.
- Objectif : fournir la capture opt-in retenue en O6, indépendante des futures lectures, et livrable seule. T1.1 est placée ensuite pour valider la lecture contre une palette correcte en rattrapage ; T2.2 en dépend pour le suivi du joint. T2.1 (piste autonome sans suivi) n'a pas cette dépendance technique et garde sa place dans la phase caméra.
- Fichiers : `CasaEngine/Framework/Scene/Interpolation/RenderInterpolationClock.cs`, `CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs`, `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs`, `CasaEngine/Framework/Animations/SkinnedMeshRenderPose.cs`, `CasaEngine.Tests/Animation/SkinnedMeshRenderPoseTests.cs`, `CasaEngine.Tests/Cutscenes/ManualClockRenderInterpolationTests.cs`, `docs/engine/render-interpolation.md`.
- Étapes :
  1. En mode synchrone, au commit effectué après les écritures de logique du pas, conserver dans les buffers de rendu les transforms locaux des joints de ce pas. Le commit suivant ne doit pas relire la pose de logique pour le snapshot déjà capturé. Réutiliser la préparation de `SetRenderAnimationTime` lorsqu'un échantillon valide est demandé, pendant que l'état est encore celui du pas. Ne pas construire la palette de skinning dans `Commit` ni avancer l'animation.
  2. Garder les règles de la racine pour deux commits au même instant, la reprise `fromAlpha` et les placements explicites. Garder le contrat différé pour un commit fait avant la mise à jour des autres composants ; ne pas détourner `ResetInterpolation` ni exiger une lecture ou une portée de rendu entre les pas. Documenter l'ordre du commit, le mode par défaut et la portée de l'opt-in.
- Validation : fixture à un joint et deux clips. Après une première lecture d'initialisation, valider `(racine = 0, joint = 6)`, changer de clip, valider `(racine = 6, joint = 0)`, **sans lecture de palette ni portée entre ces deux commits**. Ensuite, composer la palette dessinée avec la racine dessinée à α = 0, ¼, ½, ¾ et 1 : `6 / 6 / 6 / 6 / 6`, contre `0 / 1,5 / 3 / 4,5 / 6` sur le chemin différé dans ce scénario. La logique reste exactement à 6 dans les deux cas. Refaire le scénario avec `SetRenderAnimationTime` au premier des deux commits : ce réglage ne doit pas être nécessaire à la capture synchrone ni masquer la contre-épreuve. En mode différé par défaut, garder le témoin `AStepCommittedBeforeTheMeshIsUpdated_TakesThePoseOfItsFrame`, avec le commit avant la mise à jour du maillage ; ne pas modifier son résultat. Comparer les temps/événements d'animation, tester les commits simultanés et plus rapprochés, et mesurer les allocations du commit.
- Commit : `feat(animation): capture skinned poses with their root step`

## Phase 1 — Lecture du joint dessiné

### ⏳ T1.1 — Lire le joint issu de la palette

- Rôle et modèle : **Advanced Executor** — `gpt-6.2-sol`.
- Objectif : fournir la lecture retenue en O2 sans exposer de buffer modifiable. Sur la base de T0.2, vérifier aussi la lecture après des pas sans dessin.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs`, `CasaEngine/Framework/Animations/SkinnedMeshRenderPose.cs`, `CasaEngine.Tests/Animation/SkinnedMeshRenderPoseTests.cs`.
- Étapes :
  1. Réutiliser `RefreshDrawn` avant ou après la soumission du maillage, avec le même cache de portée. Lire le transform en espace modèle calculé pour la palette, **pas** la matrice de skinning qui inclut la pose inverse de liaison, ni une interpolation des positions modèle des deux extrémités.
  2. Suivre la convention O2 hors portée et en l'absence de pose. Ne modifier ni l'animation, ni sa capture, ni `CurrentModelPose` (même en pleine portée).
- Validation : parent en rotation + enfant décalé (distingue la composition locale du mélange des deux positions) ; comparaison au joint utilisé pour la palette à chaque alpha, avant et après lecture de la palette ; `SetRenderAnimationTime` divergent de la logique, reset et lecture hors portée. Vérifier l'absence de changement de pose, temps et événements de logique et mesurer les allocations.
- Commit : `feat(animation): expose the drawn model joint transform`

## Phase 2 — Lecture de piste et production de la vue

### ⏳ T2.1 — Échantillonner une piste autonome pour la vue

- Rôle et modèle : **Advanced Executor** — `gpt-6.2-sol`.
- Objectif : faire consommer à la vue et à la projection d'éléments dessinés la même pose et la même optique, sans changer l'API de lecture logique existante.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/CameraTrackComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/PerspectiveCameraComponent.cs`, `CasaEngine/Framework/Rendering/RenderFrameFactory.cs`, `CasaEngine.Tests/Video/CameraTrackComponentTests.cs`, `CasaEngine.Tests/Rendering/RenderInterpolationDrawPathTests.cs`.
- Étapes :
  1. Sur l'opt-in retenu en O3, capturer les positions de piste aux commits de l'horloge existante, pour le même propriétaire et la même génération. Pour une paire compatible : `p = pAvant + (pAprès − pAvant) × alpha`, en double, sans extrapolation. Respecter les commits au même instant, le point de reprise `fromAlpha` et les frames sans pas ; sur un raccourcissement d'intervalle, repartir de la position de piste présentée, pas de la pose matricielle. La piste autonome fournit sa position issue de `_time` ; `Draw` ne l'avance jamais.
  2. Appeler `CameraTrackAsset.TrySample(p, …)` et former une vue, un œil et une projection cohérents. Conserver l'espace de la piste, la composition parentale, l'aspect de la vue, `PictureOffset` et `PictureScale`. Une piste sans plage ne remplace pas les plans de la caméra. Séparer cette lecture des caches de matrices de logique ; recenser les lecteurs de matrices avant de modifier un appelant (en particulier les rayons qui servent à une entrée logique).
  3. Conserver le chemin antérieur pour une caméra non opt-in, une portée fermée ou une piste vidéo. Une piste qui n'a pas encore fourni de clé ne doit pas fabriquer de pose ; une coupe ou une fin ne doit pas rééchantillonner un ancien propriétaire.
- Validation : Hermite/SQUAD non linéaires sur position, rotation, FOV et plans ; le milieu diffère du mélange des deux poses de logique. Tester `step` de part et d'autre d'une clé, `linear`, piste sans plage, deux rectangles de vue, décalage/échelle, et ordre des lectures logique/dessin. Comparer les matrices du `RenderFrame` et celles exposées aux appelants de dessin ; vérifier temps, optique et pose logiques inchangés entre les dessins et les pas.
- Commit : `feat(rendering): sample standalone camera tracks for drawing`

### ⏳ T2.2 — Brancher les pistes pilotées, le suivi et les coupes

- Rôle et modèle : **Advanced Executor** — `gpt-6.2-sol`.
- Objectif : utiliser la lecture de T2.1 au temps présenté sans déplacer `PoseDrivenCameraTracks` ni en faire un ordonnanceur de rendu. Dépend de T0.2, T1.1 et T2.1 pour éprouver le suivi après rattrapage.
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs`, `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`, `CasaEngine/Framework/Scene/Entities/Components/CameraTrackComponent.cs`, `CasaEngine.Tests/Cutscenes/ManualClockCameraTrackTests.cs`, `CasaEngine.Tests/Cutscenes/ManualClockCameraFollowTests.cs`, `CasaEngine.Tests/Cutscenes/CameraShotCutsceneActionTests.cs`.
- Étapes :
  1. Réutiliser le calcul `step × num / (den × StepsPerSecond)` et capturer après la pose logique et les autres actions du pas. Le directeur ne valide pas l'horloge à la place de son propriétaire. Préserver la clé/fin décidée par `PoseDriven`, le play token et `PlayGeneration` ; un début de morceau invalide les deux côtés de la paire, même si l'asset est le même.
  2. Séparer la lecture de suivi pour le dessin de celle qui sert à la logique et au son. Pour un joint, composer le transform modèle de T1.1 avec le transform monde dessiné du maillage ; pour une entité, lire sa racine dessinée. Appliquer le décalage de piste selon ADR-0320, sans toucher à la résolution de logique ni à son journal. Appliquer les règles O4 sur une perte de source, une fin ou une horloge incompatible ; aucun cache de génération, source ou asset ancien au travers d'une reprise.
  3. Vérifier la priorité existante de `CameraShot` et les transitions piste → plan et plan → piste. Mesurer le raccord entre le repère du joint dessiné et la caméra au premier rendu après une coupe. Appliquer O5 ; ne pas relancer un plan ou réévaluer son amortissement dans `Draw`.
- Validation : scène synthétique à trois morceaux dont un suit un joint sous un parent en rotation, ouvertures de portée avant/après lecture de la palette ; offset mesuré relatif au joint, pas au joint de logique. Plusieurs pas sans dessin, commits au même instant et rattrapage de cadence ; coupes franches à α = 0 et sur les valeurs intermédiaires, y compris à FOV/plans différents ; arrêt, fin naturelle, perte du suivi, retrait ou changement du squelette, changement d'horloge et remplacement par une piste ou un `CameraShot`. Comparer poses, pas de fin, événements et compteurs de logique avec/sans opt-in ou nombre différent de dessins ; mesurer 0 octet sur le chemin piloté.
- Commit : `feat(cutscenes): draw driven tracks from the presented time`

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
| O1 | Quelle base retenir ? Recommandation : approuver explicitement le `main` local observé `0a5d659dc` (20 commits après `f3f5a777e`) si son adoption est voulue ; sinon indiquer le SHA à utiliser. Ne pas déplacer la branche ni lancer sans accord. | T0.1 |
| O2 | Quel contrat de lecture du joint ? Recommandation : `TryGetDrawnJoint(int, out Matrix)` (nom et signature proposés), transform modèle par valeur ; dans la portée, le joint réellement dessiné ; sinon la pose courante si valide, `false` sans pose ou pour un index absent. Aucun objet pose mutable ni nouveau registre de noms. | T1.1 |
| O3 | Comment activer et exposer la lecture de caméra ? Recommandation : option explicite sur la piste, non sérialisée et liée à l'horloge interpolée de la caméra ; lecture en valeur commune à la fabrique de la `RenderFrame` et aux projections de dessin. Hors portée ou horloge désactivée, pas de substitution de piste ; ne pas changer les getters de logique ni le chemin vidéo. | T2.1 |
| O4 | Que dessiner aux limites d'une génération ou si le suivi ne peut pas partager le temps de rendu ? Recommandation : à la coupe prendre la pose entrante et son optique seules, suivre la source effectivement dessinée lorsqu'elle est sur la même horloge (ou fixe), puis figer le dernier décalage logique valide sur perte/incompatibilité sans diagnostic dans `Draw`. À la fin naturelle, garder la dernière pose de la génération sans laisser le suivi vivre au-delà de l'arrêt ; à un arrêt explicite, détachement ou remplacement, retirer le producteur de rendu. Tester le dernier intervalle distinctement du premier rendu de la génération suivante. | T2.2 |
| O5 | Au-delà du raccord de propriété, faut-il dessiner `CameraShot` à partir de ses propres points suivis ? Recommandation : ne pas inclure un nouvel évaluateur de `CameraShot` dans ce lot. Prouver d'abord le raccord et mesurer le décalage visible du joint lorsque le plan détient la caméra (avec et sans lecture d'ancrage ADR-0333). Si ce décalage impose un changement de comportement des plans, s'arrêter et soumettre cette extension à l'auteur. | T2.2, T3.2 |
| O6 | Comment choisir la capture synchrone ? Recommandation : un mode opt-in fixé à la création de l'horloge, réservé au propriétaire qui valide après la pose définitive, sans modifier la signature des points d'entrée existants ni imposer que l'avance du temps soit manuelle. Un seul `Commit` fige les deux états ; pas de second appel par maillage ni de bascule avec un snapshot en attente. | T0.2 |

## Hors périmètre

- Réécriture du skinning, de l'animation de logique, de la planification des cutscenes, du suivi audio ou des transitions propres à `CameraShot`.
- Nouveau format d'asset, nouvelle horloge vidéo, interpolation des poids de morphing, migration des caméras existantes ou changement de l'aperçu d'éditeur.
- Intégration dans une application, recette de l'auteur, changement de pointeur, publication ou fusion.
