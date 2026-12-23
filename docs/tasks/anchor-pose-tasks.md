# Plan agent IA — Pose d'ancrage au pas d'une cutscene

Plan approuvé et lancé le 2026-12-16, avec O1, O2 et O3. Décision : [ADR-0359](../decisions/0359-opt-in-clip-anchor-pose.md), qui reste proposée jusqu'à la recette de l'auteur.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Avant le code** : faire approuver ce plan, puis attendre l'accord pour l'exécuter.
> **Après lancement** : exécution tâche par tâche ; arrêt sur ⚠️ Blocked.

## Objectif

Un jeu qui avance ses cutscenes avec sa propre horloge peut demander une pose squelettique d'ancrage à l'instant exact de chaque pas de `PlayClip`. `CameraShot` lit cette pose pour ses ancres d'os, au premier pas et aux suivants si `follow` est actif. Les personnages restent dessinés comme avant, y compris entre deux pas si l'horloge de rendu est activée.

## État vérifié du dépôt (2026-12-16)

- Base `main` : `2f62c0b18`. L'arbre du chantier est propre avant l'ajout du plan (`git status --porcelain=v1`).
- `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:545-577,1069-1112,1992-2025` : un `PlayClip` sur une horloge du jeu pose d'abord le pas 0, puis les suivants. `ClipDrive.Pose` avance l'état à `start + (step + 0.5) / rate × speed`, force la durée au pas de fin non bouclé et donne séparément l'instant du pas entier au rendu s'il y a une horloge de rendu. Le départ est déjà ramené dans le clip par `TryResolveClipStart`.
- `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs:184-215` et `CasaEngine/Framework/Cutscenes/CameraShotRuntime.cs:94-124,164-186` : un directeur manuel pose les plans après les actions du pas. Une ancre est lue une fois, ou relue à chaque pas si elle est suivie. Le résolveur partagé (`CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:1620-1657`) lit `CurrentModelPose` et transforme l'origine de l'os par la matrice monde mise à l'échelle du maillage.
- `CasaEngine/Framework/Animations/AnimationClipSampler.cs:7-48` normalise les temps selon `LoopPeriodSeconds` ou `DurationSeconds`. `CasaEngine/Framework/Animations/SkinnedMeshAnimationRuntime.cs:359-399` échantillonne une pose de rendu simple sans avancer la lecture. `CasaEngine/Framework/Animations/AnimationController.cs:289-330` montre pourquoi deux `Seek` ne conviennent pas : ils changent l'état, le suivi du root motion et l'historique de pose.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | La pose d'ancrage est opt-in et indépendante de `CurrentModelPose` et du dessin ; ni le comportement par défaut ni la cadence de rendu ne changent. |
| D2 | Pour un clip piloté par le jeu, prendre `start + step / rate × speed` et respecter les mêmes règles que `ClipDrive` pour le départ, la boucle, le clamp, la prise en charge par un autre clip et la fin. « Pas entier » désigne l'instant du pas du directeur, pas un arrondi à la clé la plus proche dans l'asset. |
| D3 | `CameraShot` lit cette pose pour l'œil et la cible quand ils sont ancrés à un os, en lecture unique comme en `follow`. Aucun changement pour les autres consommateurs d'os ou les lois de transition. |

## Équivalent moderne

| Moteur | Mécanisme documenté et comparaison |
|---|---|
| Unity Timeline / Cinemachine | [PlayableDirector.Evaluate](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Playables.PlayableDirector.Evaluate.html) évalue le graphe au temps demandé et [le mode manuel](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Playables.DirectorUpdateMode.Manual.html) laisse l'appelant choisir son incrément. [GetBoneTransform](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Animator.GetBoneTransform.html) donne le transform d'un os humanoïde ; [Cinemachine](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/api/Unity.Cinemachine.CinemachineBrain.UpdateMethods.html) peut être mis à jour au pas fixe, en `LateUpdate`, manuellement, ou selon la cadence de la cible. Pour une ancre de simulation, évaluer puis lire la cible au pas, sans attendre la mise à jour visuelle. |
| Unreal Sequencer | [Sequencer Time Refactor](https://dev.epicgames.com/documentation/en-us/unreal-engine/sequencer-time-refactor-technical-notes?application_version=4.27) distingue les ticks entiers de la séquence de l'évaluation sous-image pour l'interpolation. [Get Socket Transform](https://dev.epicgames.com/documentation/en-us/unreal-engine/BlueprintAPI/Transformation/GetSocketTransform) lit la position et l'orientation d'un socket ou d'un os après évaluation ; [Set Playback Position](https://dev.epicgames.com/documentation/en-us/unreal-engine/BlueprintAPI/Sequencer/Player/SetPlaybackPosition) peut déclencher des événements, ce qui en fait une commande de lecture et non une requête passive de pose. |
| Godot AnimationPlayer | [AnimationMixer](https://docs.godotengine.org/en/stable/classes/class_animationmixer.html#enum-animationmixer-animationcallbackmodeprocess), dont hérite `AnimationPlayer`, permet le traitement au pas physique ou l'avance manuelle. [Skeleton3D.get_bone_global_pose](https://docs.godotengine.org/en/stable/classes/class_skeleton3d.html#class-skeleton3d-method-get-bone-global-pose) lit l'os dans le repère du squelette ; [l'interpolation physique](https://docs.godotengine.org/en/stable/tutorials/physics/interpolation/physics_interpolation_introduction.html) distingue ces pas des images rendues. Le principe repris est de lire au pas, pas depuis la pose affichée. |

Ces références documentent le découplage et l'ordre d'évaluation, pas une option à deux poses identique. CasaEngine garderait sa cadence et son interpolation établies et évaluerait seulement une pose d'os de plus quand le producteur du clip le demande.

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/anchor-pose`**, créée depuis `main`. Ne jamais committer sur `main`, pousser ou fusionner.
- **Une seule tâche à la fois.** Passer de `⏳` à `🚧` avant de travailler, puis à `✅`, `🧪` ou `⚠️` selon la validation ; écrire une note de validation et mettre le plan dans le même commit. Ne jamais laisser une tâche en `🚧` en fin de session.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Indexer fichier par fichier, jamais les modifications préexistantes.
- **Ne rien inventer.** Si un point nécessaire reste sans réponse, passer en `⚠️`, le noter dans « Points ouverts » et s'arrêter.
- **Build et tests** avant `✅` dès que du code est touché. Noter la cause d'un build impossible ou d'une recette manuelle manquante et laisser la tâche en `🧪`.
- **Langue** : plan en français ; code, documentation moteur, ADR et commits en anglais. Le runtime ne dépend pas de l'éditeur. Pas d'allocation récurrente dans les pas de logique ou le rendu.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : validé et committé.
- ⚠️ Blocked : décision manquante ou erreur non résolue.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : aucune régression des tests existants.
- Avec un clip linéaire synthétique placé à X = 0, 0,8 et 1,6 aux pas 0, 1 et 2 : à mi-affichage du pas 1, lire **0,8** pour une ancre opt-in, **0,4** dans la pose réellement consommée par le dessin, et **1,2** pour `CurrentModelPose` et pour l'ancre témoin sans opt-in. Écart absolu maximal de 0,001 dans ce montage. Sans horloge de rendu, l'ancre opt-in reste à **0,8** ; aucun nouveau mode de dessin n'est activé.
- Dans `CutsceneCameraShotDemo`, observer un cadrage initial à clé entière et un suivi qui s'actualise au pas tandis que le personnage continue à se déplacer entre les pas. Comparer à un passage sans opt-in.

---

## Phase 1 — Échantillon et lecture par la caméra

### ✅ T1.1 — Produire et lire la pose d'ancrage sans avancer la lecture

- Objectif : permettre à un directeur manuel de produire une pose squelettique indépendante que `CameraShot` peut lire avant le rendu.
- Fichiers : `CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs`, `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs`, `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`, `CasaEngine/Framework/Animations/SkinnedMeshAnimationRuntime.cs`, `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs`, `CasaEngine/Framework/Cutscenes/CameraShotRuntime.cs` et les tests `CasaEngine.Tests/Cutscenes/ManualClockPlayClipTests.cs`, `CasaEngine.Tests/Cutscenes/ManualClockRenderInterpolationTests.cs`, `CasaEngine.Tests/Cutscenes/CameraShotCutsceneActionTests.cs`.
- Étapes :
  1. Selon O1, ajouter l'opt-in à la création du directeur producteur. Au pas 0 et aux suivants, publier sur le maillage après `DriveAnimation` et uniquement si l'état et la génération appartiennent toujours à ce `ClipDrive`, y compris si un signal a appelé un autre joueur de clip. Calculer le temps entier en double avant conversion : même départ résolu, même `LoopPeriodSeconds`, garde `MathF.BitDecrement(duration)` avant le pas de fin non bouclé et durée exacte au pas de fin. Ne pas modifier le calcul de l'instant de dessin.
  2. Réutiliser l'échantillonnage non mutateur, avec une pose modèle séparée, un stockage réutilisable propre au maillage et aucune allocation ou évaluation supplémentaire par pas sans opt-in. Ne pas relancer `DriveAnimation`, appeler `SeekAnimation`, réémettre des signaux, modifier le root motion, les morphs ou les historiques. Appliquer le traitement du joint racine déjà employé par l'échantillonnage simple.
  3. Selon O2/O3, conserver la dernière pose d'ancrage tant que le même état reste figé après la fin ou l'arrêt ; la rendre indisponible dès que cette pose n'est plus celle du clip piloté. Couvrir remplacement, changement de modèle, relance, reprise, seek ou avance externe, et sortie du monde. Une nouvelle lecture ne réutilise jamais l'échantillon d'un ancien propriétaire.
  4. Sélectionner la pose au point de lecture de `CameraShot`, pas dans le chemin commun du son. En l'absence de pose dédiée valide, garder `CurrentModelPose` et les mêmes contrôles de squelette, matrice monde, offsets et avertissement de source perdue. Sans `follow` figer le premier point comme avant ; sinon relire après les actions du pas. Entre directeurs, le jeu avance le producteur avant le lecteur si celui-ci doit lire le même pas.
- Validation : valeurs distinctes de la validation globale sur une ancre d'œil lue une fois et une cible suivie ; trace de lecture identique avec/sans opt-in (signaux de boucle, de clé et de fin, temps d'état et root motion). Tester départ décalé à vitesse non unitaire, retour dernière→première clé si la période diffère de la durée, pas précédant une fin non alignée et pas de fin, arrêt en boucle, prise en charge par un autre clip (y compris depuis un événement) et absence de pose utilisable. Inclure un maillage enfant pour prouver le passage modèle→monde, ainsi qu'un producteur et un lecteur sur deux directeurs pour prouver que le réglage vient du producteur.
- Commit : `feat(cutscenes): sample opted-in clip anchor poses at logic steps`
- Validation du 2026-12-16 : les deux solutions sont construites (0 erreur) ; `CasaEngine.Tests` 12 902/12 902. Les 81 tests ciblés passent. Le montage mesure 0,8 pour l'ancre opt-in, 0,4 au dessin et 1,2 pour la pose courante et le témoin ; sans horloge de rendu, l'ancre reste à 0,8. Une exécution précédente de la suite a échoué sur un test d'allocation physique sans lien avec les fichiers modifiés (240 octets) ; il a réussi isolément puis dans la suite complète.

## Phase 2 — Démo et contrat d'utilisation

### 🧪 T2.1 — Montrer la séparation des poses et documenter le réglage

- Objectif : rendre observable la différence entre la position ancrée et celle du modèle dessiné.
- Fichiers : `CasaEngine.Demos/Demos/CutsceneCameraShotDemo.cs`, `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`.
- Étapes :
  1. Compléter la démo existante par un os qui se déplace entre deux clés, avec une ancre au pas bien visible et un passage témoin sans opt-in.
  2. Documenter l'activation par le producteur, l'ordre entre directeurs, les règles de fin et de repli, ainsi que l'indépendance vis-à-vis de l'horloge de rendu.
- Validation : lancer la démo et exécuter la validation globale, y compris le passage témoin. Noter séparément les vérifications manuelles encore dues.
- Commit : `docs(cutscenes): demonstrate step-sampled camera anchors`
- Validation du 2026-12-16 : les deux solutions sont construites (0 erreur). La démo a été lancée et capturée avec et sans option ; en suivi, le focus affiché diffère de la main courante avec l'option et lui est égal sans elle. Les contrôles numériques de T1 restent valides. Deux passages complets de `CasaEngine.Tests` après modification de la démo donnent chacun 12 901/12 902 : échec à 240 octets d'un test d'allocation physique différent à chaque passage. Le premier réussit isolément et toute la suite passait en T1 ; ces tests physiques sont hors périmètre. Le contrôle documentaire strict n'est pas exploitable : le script en CRLF échoue dans bash et, normalisé en mémoire, ne trouve pas `fd` ni `rg`.
- Restent à vérifier : une suite complète sans échec, et la recette de l'auteur sur le cadrage initial, le suivi au pas, le mouvement interpolé et le passage témoin. ADR-0359 reste `Proposed` jusqu'à cette recette.

---

## Points ouverts

À valider avec le plan avant le code ; si une réponse manque pour commencer la tâche concernée, la marquer ⚠️ Blocked.

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Valider le réglage proposé côté producteur à la création du directeur, par une surcharge additive `CreateCutsceneDirector(int stepsPerSecond, bool sampleClipAnchorPoses)`. Les surcharges existantes et les assets ne changent pas ; pas de réglage par ancre. | T1.1 |
| O2 | Repli approuvé sur `CurrentModelPose` en l'absence de pose dédiée compatible : hors horloge manuelle, fondu en cours, graphe, couches actives ou post-traitement d'os (contraintes, foot lock). Le mode root motion `Apply` s'y ajoute : la position de l'entité n'est pas échantillonnée au temps de l'ancre. Il ne s'agit pas de réévaluer le graphe ou les contraintes à un second instant. | T1.1 |
| O3 | Valider la conservation du dernier échantillon quand le clip reste figé, y compris après `Stop` ou libération du directeur, sans retenir le directeur ni réactiver le clip. L'échantillon cesse d'être valable si le maillage ou l'état est remplacé ou si la pose est modifiée par un autre appelant. | T1.1 |

## Hors périmètre

- Modifier `PlayCameraTrack`, les sons, les effets ou un autre consommateur de `CurrentModelPose`.
- Modifier le dessin, les transitions de `CameraShot`, la cadence de la simulation, les assets, leur éditeur ou faire une seconde évaluation complète des couches, contraintes et graphes.
