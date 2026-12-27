# Plan agent IA — Rendu interpolé, clips continus et pistes caméra courbes

Plan d'exécution du chantier « animations, déplacements et caméras lissés » demandé par l'auteur le 2026-12-13 pour un jeu dont la logique pose les transforms, les poses et les caméras par pas fixes (15 ou 30 pas par seconde) alors que l'écran affiche 60 images par seconde ou plus. Le plan du jeu qui l'utilise a été approuvé par l'auteur le 2026-12-13 (« Approuvé, Hermite ») et lancé le même jour ; ses décisions sont recopiées ci-dessous : **ce plan les applique, il ne les rediscute pas**.

**Plan approuvé par l'auteur le 2026-12-13 : « Approuvé, tout (a) » (P1 à P6 = (a)). Exécution en mode AUTO.**

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Le moteur sait dessiner lissé ce que la logique d'un jeu pose par pas, sans que la logique voie jamais une valeur interpolée :

- une **horloge d'interpolation** générique : le jeu valide un pas quand son état a changé, le moteur garde l'état d'avant et l'état d'après de chaque entité suivie, et le rendu dessine leur interpolation au facteur `alpha` de l'horloge ;
- la **pose de rendu** des modèles à squelette suit la même horloge, sans toucher l'état du contrôleur d'animation (temps, événements, signaux, mouvement de racine) ;
- un **clip glTF** peut déclarer sa durée dans les `extras` de son animation, pour boucler N clés sans clé de fin répétée ;
- les **pistes caméra** s'échantillonnent au temps continu (temps de lecture de la vidéo, ou temps propre) et gagnent des clés à tangentes (Hermite) ;
- la **cadence d'affichage** (pas fixe ou variable, cadence du pas fixe, VSync) se règle en cours de partie.

Chaque partie a sa démo et ses tests. Le comportement d'aujourd'hui est gardé pour une entité sans horloge, un clip sans `extras` et une piste caméra `step` ou `linear`.

## État vérifié du dépôt (2026-12-13)

Base : `main` local `655601887` (contient ADR-0316), départ autorisé avant la fusion d'ADR-0317 (D11). Branche `chantier/render-interpolation`, worktree `D:\development\repo\CasaEngineMonogame-render-interp`. ADR-0317 (`chantier/cutscene-sound-bone`) n'est pas encore dans `main` : elle touche `PlaySound`, son sérialiseur, son validateur et l'éditeur, pas `CutsceneDirector.cs` ; ce plan se rebase dessus quand elle est fusionnée (conflits attendus : les index `docs/decisions/README.md` et `docs/tasks/README.md`, et `CutsceneActionCoroutineFactory.cs` si les deux touchent des lignes voisines).

Transforms :
- La transform vit dans `SceneComponent` (`CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs`) sur un `LocalTransform` (`CasaEngine/Core/Math/LocalTransform.cs`). `WorldMatrixWithScale`, `WorldMatrixNoParentScale` et `WorldMatrixNoScale` (`SceneComponent.cs:33-91`) sont recalculées à chaque lecture depuis `LocalTransform.LocalMatrixWithScale`/`LocalMatrixNoScale` et la chaîne des parents (composant parent et `Owner.Parent.RootComponent`). `Position`, `Orientation` et `Scale` (`:113-219`) composent `LocalPosition`, `LocalOrientation`, `LocalScale` (`:95-111`) avec les parents.
- Les setters de `LocalTransform` lèvent `PositionChanged`, `OrientationChanged`, `ScaleChanged` (`LocalTransform.cs:35-77`, `:119-121`) ; `PhysicsBaseComponent.cs:406-433` y pousse la transform vers le corps physique.
- Aucune transform précédente, aucun `alpha`, aucun `ResetInterpolation` n'existe dans le moteur (recherche `PreviousPosition|RenderAlpha|interpolat|_previous` dans `CasaEngine/`).
- Les `WorldMatrix*` lisent `LocalTransform.LocalMatrixWithScale`/`LocalMatrixNoScale` directement (`SceneComponent.cs:37`, `:57`, `:77`), sans passer par `LocalPosition`/`LocalOrientation`/`LocalScale`. `ScreenTexelGrid.AppendWorld`/`AppendWorldNoScale` (`ScreenTexelGrid.cs:88-118`) lisent aussi `LocalTransform.LocalMatrix*` du composant, de ses parents, de la racine de l'entité parente et de la caméra ; `SpriteRendererComponent.cs:963` les appelle pour les sprites d'ADR-0301 (`:967` est le repli). **Tout lecteur passe donc par `LocalTransform`**, et c'est là que l'interpolation se place (T2.2).
- Écritures qui contournent les setters de `SceneComponent` : `LocalTransform.Position`/`Orientation` écrits directement, `LocalTransform.CopyFrom` (`World.cs:753`), `CopyLocalTransformFrom` (`SceneComponent.cs:555-559`, `EntityReference.cs:66`, `:79`). Les setters monde `Position`/`Orientation`/`Scale` d'un enfant calculent sa valeur locale depuis le getter du parent (`SceneComponent.cs:131-146`, `:167-182`, `:203-218`).
- `RenderProjectionComponent.UpdateProjection` (`RenderProjectionComponent.cs:66-112`), appelé en `Update`, écrit une position locale dérivée de `root.WorldMatrixNoScale` par `SpacePolicy.DeriveRenderPosition` (et `SnapRenderPosition`) : la position dessinée d'une entité qui en porte un ne suit pas la racine quand la dérivation n'est pas l'identité.
- Code de jeu et d'éditeur qui tourne pendant le dessin (`CasaEngineGame.cs:698-770`) : `GameplayProxy.Draw()` (appelé par `Entity.Draw`, `Entity.cs:1280`), les composants de jeu des phases 1 et 3 (`CasaEngineGame.cs:724-730`, `:764-769`), `AfterRenderPipeline` (`:749`, `:753-759`), l'interface de la fenêtre ; dans l'éditeur, `HostedEditorGameAdapter.DrawHost` (`CasaEngine.Editor/Runtime/HostedEditorGameAdapter.cs:46-49`) passe par le même `Draw`.
- Lecteurs au dessin, tous par `LocalTransform` (directement ou par les getters de `SceneComponent`) : `StaticModelSubMeshComponent.cs:87-88`, `SkinnedMeshComponent.cs:419`, `StaticSpriteComponent.cs:371-374`, `SpriteRendererComponent.cs:967`, `:1417-1427`, `TileMapComponent.cs:421-424`, `:1298-1299`, `:1362-1363`, `TileMapSurfaceComponent.cs:320-328`, `LensFlareRendererComponent.cs:239`, `:434`, `ScreenEffectComponent.cs:247`, `LightComponent.cs:66`, `:190`, `:206-207`, `ForwardLightBinder.cs:293`, `:310`, `LightingContext.cs:93`, `:110`, `RenderPipeline.cs:504`, `ReflectionProbeSelector.cs:44`, `:66`, `:146`, `DebugOverlay.cs:89`, `ParticleSystemComponent.cs:252`.
- Caméra : `PerspectiveCameraComponent.cs:111-120` recalcule la vue quand `WorldMatrixNoScale` diffère de sa copie `_viewWorldMatrix` ; `Camera2dComponent.cs:91-106` de même ; `RenderFrameFactory.cs:15-21` construit le `RenderFrame` depuis `ViewMatrix` et `Position` de la caméra **avant** `World.Draw`.
- Ordre d'une image : `CasaEngineGame.cs:656` → `GameManager.UpdateWorld` (`GameManager.cs:212-217`) → `World.Update` (`World.cs:887-931`) ; dessin `CasaEngineGame.cs:698-770`, `World.Draw` (`World.cs:1315-1344`), files vidées par `DefaultViewPipeline.FlushRenderers` (`DefaultViewPipeline.cs:86`). Aucune écriture de transform de scène pendant le dessin (recherche dans `Framework/Application` et `Framework/Rendering`).
- Lecteurs logiques des mêmes getters, qui doivent garder l'état exact : particules à la mise à jour (`ParticleSystemComponent.cs:223`), pieds et IK (`SkinnedMeshComponent.cs:708`, `:780-790`), physique (`PhysicsBaseComponent.cs:425`), pilotage (`SteeringAgentComponent.cs:417`, `:762`, `SteeringPhysicsBridgeComponent.cs:133`, `SteeringWallComponent.cs:74`), audio (`AudioScenePose.cs:28-47`).

Animation des modèles à squelette :
- Chaîne : `SkinnedMeshComponent.Update` (`:391-402`) → `SkinnedMeshAnimationRuntime.Update` (`:179-183`) → `AnimationController.Update` (`:362-396`) → `RefreshEvaluatedPose` (`SkinnedMeshAnimationRuntime.cs:376-391` : `ModelPose`, post-traitement pieds/IK, morphs, `UpdateSkinningPalette` `:609-639`). Le moteur de rendu lit `SkinningPalette` ou `DualQuaternionSkinningPalette` au dessin (`SkinnedMeshRendererComponent.cs:621-625`, `:931-935`, `:1026-1030`).
- `SeekAnimation` (`SkinnedMeshComponent.cs:608-612` → `AnimationController.Seek` `:314-331`) pose `TimeSeconds` sans événement ; `DriveAnimation` (`:619-623`, interne → `DriveCurrentState` `AnimationController.cs:289-312`) lève les événements de `(précédent, nouveau]`, les signaux, le mouvement de racine et l'historique. Aucune évaluation sans effet de bord au niveau du runtime ; `AnimationClipSampler.Sample` (`AnimationClipSampler.cs:7-42`) n'écrit que dans la pose qu'on lui donne.
- `AnimationTimeSeconds` (`SkinnedMeshAnimationRuntime.cs:101-122`) : `TimeSeconds % LoopPeriodSeconds` en boucle, le temps brut sinon. `LoopPeriodSeconds` (`AnimationClip.cs:85`, `:104`) vaut la période donnée ou `DurationSeconds` ; l'échantillonneur interpole de la dernière clé vers la première sur l'écart (`AnimationClipSampler.cs:92-96`).
- ADR-0316 : `SkinnedMeshComponent.BlendLayering` (`:177`, `:330`, `:432`), `SkinnedMeshRendererComponent.AddMesh` (`:147`, `:168`), `DrawNearestLayerDepth` (`:655-662`).

Horloges :
- `CharacterMotionSystem` (`CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs`) : accumulateur (`:17`), `FixedTimeStep` (`:49`), `BeforeStep`/`AfterStep` (`:76`, `:83`), `Update` (`:171-205`), `RunStep` (`:239-261`, `AfterStep` en dernier `:260`). `CharacterControllerComponent.Teleport` (`CharacterControllerComponent.cs:662`, `CharacterControllerComponent.WalkMesh.cs:88-102`) écrit `rootComponent.Position`.
- Directeur à horloge manuelle (ADR-0304) : `CutsceneDirector(World, int stepsPerSecond)` (`CutsceneDirector.cs:45-55`), `Step()` (`:89-115`), `StepsFor` (`:70-74`). `ClipDrive.Pose` (`CutsceneActionCoroutineFactory.cs:924-940`) : temps `start + (step + 0,5) / cadence × vitesse` (`:932`), borné pour un clip joué une fois (`:933-936`), écrit par `Mesh.DriveAnimation` (`:938`). Les gestes écrivent `Position`, `Orientation`, `LocalPosition`, `LocalOrientation` à chaque pas (`:518`, `:550`, `:586`, `:624`, `:629`).
- `CutsceneManualClockDemo` (`CasaEngine.Demos/Demos/CutsceneManualClockDemo.cs`, 15 pas par seconde, `:30`) : depuis ADR-0306, `arrived` au pas 12, `hit` au 23, `done` au 35 (`docs/engine/demos-check-notes.md:76`, `:82`).

Pistes caméra et vidéo :
- `.cameratrack` (`CameraTrackAsset.cs:62-71`, `Parse` `:121-180`, clés `:230-293`) : `frame_rate`, `interpolation` `step`/`linear`, clés `frame` entier, `position`, `rotation`, `field_of_view`, `near_plane`/`far_plane` facultatifs ; pas de champ de version ; pas d'éditeur des clés (ADR-0266).
- `TrySample(int frame, …)` (`:185-228`) est la seule surcharge. `CameraTrackComponent` (`CameraTrackComponent.cs`) pose la caméra à `FrameChanged` de la vidéo (`:134`, `:215-221`) ou, sans vidéo, à `(long)(_time × num / den)` (`:177`).
- `MdecVideoPlayer._elapsedTicks` (`MdecVideoPlayer.cs:59`, `Advance` `:232-264`, `PaceOnAudio` `:394-419`) ; `VideoSpriteComponent.Update` (`:368-413`).
- Tests : `CasaEngine.Tests/Scene/CameraTrackAssetTests.cs`, `CasaEngine.Tests/Video/CameraTrackComponentTests.cs`, sample `Projects/VideoCameraTrackSample/`.

glTF et affichage :
- `GltfRiggedModelReader.BuildOriginalAnimations` (`:684-701`) : durée = `animation.Duration` ; les `extras` d'une animation ne sont pas lus (seuls ceux des matériaux, `GltfRiggedMaterialReader.cs:14`, `:205-229`). `RiggedModel.BuildAnimationClip` (`:967-1000`). Tests `CasaEngine.Tests/Animation/GltfRiggedModelReaderTests.cs` (fixtures générées `:1477`, `:1817`).
- `CasaEngineGame.cs:203` VSync, `:548` `IsFixedTimeStep` (au démarrage seulement), `ApplyDisplaySettings` (`:231-278`, VSync, taille, plein écran, `ApplyChanges` `:268`). Aucun `TargetElapsedTime` dans le moteur. `ProjectSettings.IsFixedTimeStep` (`ProjectSettings.cs:20`), `VSyncEnabled` (`:102`, `#if !FINAL`), chargés et écrits par `ProjectSettingsHelper.cs:25`, `:55`, `:143`, `:206` ; persistance par utilisateur `DisplaySettingsPersistence.cs`.

Aucune modification préexistante dans l'arbre de travail.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Logique à pas fixe, rendu interpolé entre l'état d'avant et l'état d'après, avec **un pas de retard** à l'affichage (accepté par l'auteur). La logique, la physique, l'audio et les traces ne lisent jamais une valeur interpolée. |
| D2 | **Le propriétaire valide le pas** (`Commit`) quand son état a vraiment changé ; `alpha` = temps écoulé depuis le dernier pas validé / durée du dernier intervalle mesuré entre deux pas validés, borné à [0, 1]. Un cycle qui ne tourne pas (un pas sur deux) ne valide rien. |
| D3 | Une téléportation ou une entrée dans le monde remet l'interpolation de l'entité à zéro (`ResetInterpolation`). |
| D4 | La pose de rendu d'un modèle à squelette n'est pas l'état du contrôleur : temps de l'état, événements, signaux, mouvement de racine, historique et `AnimationTimeSeconds` restent ce que la logique a posé. Un pilote peut donner un **temps de rendu** distinct du temps de l'état. |
| D5 | Sous un directeur à horloge manuelle, le temps de l'état reste `start + (k + 0,5) / cadence × vitesse` (ADR-0304, inchangé) ; le temps de rendu est `start + k / cadence × vitesse`, ramené dans la période en boucle, borné à la durée sinon. |
| D6 | La durée d'un clip glTF peut être donnée dans les `extras` de l'animation ; sans elle, rien ne change. |
| D7 | Une piste caméra liée à une vidéo s'échantillonne au temps de lecture de la vidéo ; sans vidéo, à son temps propre, sans troncature à une image. Une piste posée par la logique d'un jeu sur une horloge d'interpolation est interpolée comme toute entité (même temps de rendu que les modèles). |
| D8 | Les pistes caméra gagnent des **clés à tangentes (Hermite)**, éditables, en plus de `step` et `linear` (choix de l'auteur, 2026-12-13). |
| D9 | La cadence d'affichage (pas fixe ou variable, cadence du pas fixe, VSync, plafond) devient un réglage changeable en cours de partie ; une future option de menu du jeu l'exposera. Les valeurs par défaut restent celles d'aujourd'hui. |
| D11 | Départ de ce plan sur `main` local `655601887`, avant la fusion d'ADR-0317 : accord de l'auteur du 2026-12-13, « oui, lance M0 maintenant sur le main local » (transmis par la session de coordination). T4.2, qui touche `CutsceneActionCoroutineFactory.cs` comme 0317, attend la fusion de 0317 et le rebase de cette branche. |
| D12 | Un système à pas fixe donne le moment de son pas : `CharacterMotionSystem` expose, pendant `BeforeStep`/`AfterStep`, le retard du pas courant sur la fin de la mise à jour (reste de l'accumulateur), et l'horloge accepte un `Commit` daté de ce retard, pour que `alpha` reste exact quand la cadence de l'écran n'est pas un multiple de celle du pas (exigence M4 du plan du jeu approuvé). |
| D10 | Numéro réservé par la coordination : **ADR-0350** (rendu interpolé et durée des clips). Les ADR des pistes Hermite et de la cadence prennent les numéros libres suivants au moment de leur tâche, vérifiés dans `docs/decisions/README.md` et auprès de l'auteur. La coordination a réservé **ADR-0348** pour les clés Hermite (T5.2) le 2026-12-13 ; 0319 et 0320 vont à un autre chantier. Renumérotation du 2026-12-13 (intégration d'`origin/main` dans `main` local `80c28a241`, qui a publié son propre ADR-0315) : ce plan cite partout les nouveaux numéros, BlendLayering 0315 → 0316, son sur un os 0316 → 0317, rendu interpolé 0317 → 0318, clés Hermite 0320 → 0321 ; les commits d'avant le rebase gardent les anciens. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/render-interpolation`**, créée depuis `main` `655601887`. Ne jamais committer sur `main`. Rebase sur `main` quand ADR-0317 y est fusionnée : fait le 2026-12-13 sur `main` local `0ca12b91d` (après `80c28a241`, qui contient ADR-0317), sauvegarde `backup/render-interpolation-pre-rebase`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build obligatoire** (`dotnet build CasaEngine.MonoGame.sln`, et `CasaEngine.Editor.MonoGame.sln` pour les tâches qui touchent l'éditeur ou les formats) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé.
- `🧪 Needs testing` si une vue de l'auteur ou une vérification manuelle manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **`git add` fichier par fichier.**
- **Langue** : ce plan en français ; code, commits, docs de `docs/` et ADR en anglais. **Aucun nom de jeu ni de projet de jeu** dans le code, les docs, les ADR ou les commits de ce dépôt.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (le getter de transform en fait partie) ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.
- Vérification indépendante (`verifier`) à la fin des phases 2, 3, 4 et 5, avant de les déclarer faites.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous verts, y compris les tests existants des animations, des cutscenes à horloge manuelle et des pistes caméra, inchangés.
- `CutsceneManualClockDemo` : `arrived` 12, `hit` 23, `done` 35, comme avant.
- Démo `RenderInterpolationDemo` (phase 2) : une entité et un modèle à squelette avancés à 15 pas par seconde, dessinés lissés, interrupteur pour comparer avec et sans interpolation ; recette de l'auteur.
- `Projects/VideoCameraTrackSample` : la caméra suit la vidéo sans palier ; recette de l'auteur.
- `python -I Tools/check_docs.py --strict` : sans erreur.

---

## Phase 0 — Décision

### ✅ T0.1 — ADR-0350 : rendu interpolé et durée des clips

- Objectif : écrire la décision D1 à D7, D10 et D12 (horloge d'interpolation validée par le propriétaire, portée de rendu, transform et pose de rendu, temps de rendu des directeurs, durée glTF dans les `extras`), statut `Proposed`.
- Fichiers : `docs/decisions/0350-logic-steps-are-drawn-interpolated.md`, `docs/decisions/README.md`.
- Étapes :
  1. Contexte : faits de « État vérifié » (getters recalculés, lecteurs logiques et de dessin, `DriveAnimation`, `ClipDrive`).
  2. Décision : D1 à D7, la portée de rendu de T2.2 et le nom de la clé `extras` (`duration_seconds`).
  3. Conséquences : un pas de retard ; les lecteurs logiques gardés sur l'état exact ; **le code qui tourne dans la portée voit la transform de rendu** : `GameplayProxy.Draw`, les composants de jeu dessinés, `AfterRenderPipeline`, l'interface de la fenêtre, l'éditeur hébergé, et toute écriture de transform y est interdite (garde en `DEBUG`) ; `RenderProjectionComponent` à dérivation non identité exclu (T2.3) ; la culture sur les boîtes logiques (P3) ; les particules émises à la position logique (P4) ; D12.
- Validation : `bash Tools/check-docs.sh --strict`.
- Note (2026-12-13) : ADR écrite, statut `Proposed`, index mis à jour ; `check-docs` lancé.
- Commit : `docs(decisions): record interpolated drawing of logic steps (ADR-0350)`

---

## Phase 1 — Durée d'un clip glTF

### ✅ T1.1 — Lire `extras.duration_seconds` d'une animation glTF

- Objectif : une animation glTF dont les `extras` donnent `duration_seconds` prend cette durée, si elle n'est pas plus courte que sa dernière clé (sinon erreur d'asset avec le nom du modèle et de l'animation) ; sans cette clé, la durée reste `animation.Duration`. En boucle, la période est cette durée : N clés bouclent N − 1 → 0 ; jouée une fois, l'animation tient la dernière clé jusqu'à la fin.
- Fichiers : `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs`, `CasaEngine/Framework/Rendering/Models/RiggedModel.cs` si la durée passe par lui, `CasaEngine.Tests/Animation/GltfRiggedModelReaderTests.cs`, `docs/engine/` (doc du lecteur glTF, section des animations).
- Étapes :
  1. Lire les `extras` de l'animation au même endroit que la durée (`BuildOriginalAnimations`, `:684-701`), par le même accès que `GltfRiggedMaterialReader` (`:205-229`).
  2. Porter la durée jusqu'à `AnimationClip.DurationSeconds` ; vérifier que `DurationInSecondsLooping` (`:698`) et `RiggedModel.cs:336-365` restent cohérents.
  3. Tests sur une fixture générée : sans `extras` (inchangé), avec `extras` plus longue (durée, boucle N − 1 → 0 à mi-chemin de l'écart, arrêt sur la dernière clé), plus courte (refusée).
- Validation : build, tests.
- Note (2026-12-13) : `GltfRiggedModelReader.DurationSecondsKey`, lecture dans `BuildOriginalAnimations` (le modèle est refusé si la valeur n'est pas un nombre fini ou si elle est plus courte que la dernière clé) ; `RiggedModel` n'a pas changé, il reçoit la durée par `DurationInSeconds`. Quatre tests dans `GltfRiggedModelReaderTests` (sans `extras`, boucle et arrêt, durée courte, valeur invalide) ; 62 tests des lecteurs et de l'horloge verts ; doc `skinned-mesh-animation.md`.
- Commit : `feat(animation): read a glTF animation duration from its extras`

---

## Phase 2 — Horloge d'interpolation et transform de rendu

### ✅ T2.1 — `RenderInterpolationClock`

- Objectif : la classe générique de D2. `Commit()` valide un pas ; `Commit(double lateSeconds)` le date de `lateSeconds` avant l'instant courant de l'horloge (D12) ; `Advance(elapsedSeconds)` avance le temps écoulé depuis ce pas ; `Alpha` = écoulé / dernier intervalle mesuré, borné à [0, 1] ; `NominalStepSeconds` sert d'intervalle avant le deuxième pas ; `IsEnabled` (faux : `Alpha` = 1, rendu = état courant). Le monde tient la liste de ses horloges et les avance à chaque mise à jour avec son temps (échelle de temps comprise) ; une horloge peut aussi être avancée par son propriétaire (`AdvancesWithWorld = false`).
- Fichiers : `CasaEngine/Framework/Scene/Interpolation/RenderInterpolationClock.cs` (nouveau), `CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs` (création et avance), `CasaEngine.Tests/Scene/RenderInterpolationClockTests.cs`.
- Étapes :
  1. La classe, sans allocation par image.
  2. `World.RuntimeSystems.CreateRenderInterpolationClock(double nominalStepSeconds)`.
  3. Tests : `Alpha` dans [0, 1] ; pas réguliers à 4 images (0, ¼, ½, ¾) ; **un pas validé sur deux** : l'intervalle mesuré double et `Alpha` reste continu sur le cycle ; temps arrêté (échelle 0) : `Alpha` figé ; deux `Commit` dans la même image : l'intervalle est celui du premier ; pas à 30 Hz sous des images variables autour de 144 Hz, `Commit` daté : la valeur interpolée d'une grandeur linéaire en temps reste linéaire en temps, à 1e-4 près de l'intervalle.
- Validation : build, tests.
- Note (2026-12-13) : `RenderInterpolationClock` (`CasaEngine/Framework/Scene/Interpolation/`), `IRenderScope` et `IRenderInterpolated` (`CasaEngine/Core/Math/IRenderScope.cs`, pour que `LocalTransform` ne dépende pas de `Framework`), `TransformWriteGuard` (compteur `[ThreadStatic]` en `DEBUG`, utilisé par T2.2), création, libération, avance et portées dans `WorldRuntimeSystems` (les horloges avancent en tête de `Update`, avant tout `Commit`). Un `Commit` dans une portée ouverte lève une exception. Huit tests dans `RenderInterpolationClockTests`, dont le pas daté à 30 Hz sous des images autour de 144 Hz ; verts.
- Commit : `feat(scene): add a render interpolation clock validated by its owner`

### ✅ T2.2 — Transform de rendu et portée de rendu

- Objectif : un `SceneComponent` racine attaché à une horloge (`AttachRenderInterpolation(clock)`) garde, à chaque `Commit` de l'horloge, sa transform locale d'avant et d'après. Pendant la **portée de rendu** (P1, recommandé (a)), **son `LocalTransform`** rend l'interpolation (lerp de la position et de l'échelle, slerp de l'orientation) par `Position`, `Orientation`, `Scale`, `LocalMatrixWithScale` et `LocalMatrixNoScale` ; tout lecteur en dépend (getters de `SceneComponent`, `WorldMatrix*`, `ScreenTexelGrid`) ; hors de la portée, l'état exact. Les enfants et les entités enfants suivent par la chaîne des parents, sans être attachés eux-mêmes. `ResetInterpolation()` pose avant = après = état courant ; l'attachement l'appelle.
- Fichiers : `CasaEngine/Core/Math/LocalTransform.cs`, `SceneComponent.cs`, `CasaEngine/Framework/Scene/Interpolation/` (état par composant), `CasaEngine/Framework/Application/CasaEngineGame.cs` (ouverture de la portée autour de tout `Draw`, avant la construction du `RenderFrame`), `CasaEngine.Tests/Scene/RenderInterpolationTransformTests.cs`.
- Étapes :
  1. État par composant attaché : deux `LocalTransform` instantanés (position, orientation, échelle), sans allocation au pas.
  2. Le `Commit` de l'horloge parcourt sa liste de composants attachés (liste gardée, `for`).
  3. Portée : un compteur sur l'horloge, ouvert par `CasaEngineGame.Draw` pour les horloges du monde courant et fermé dans un `finally` ; les getters de `LocalTransform` testent une référence à l'état d'interpolation qu'il porte, pas le monde.
  4. **Garde d'écriture, en `DEBUG`** : toute écriture d'un `LocalTransform`, quel qu'il soit (setters, `CopyFrom`, setters monde d'un enfant non attaché), pendant qu'une portée est ouverte lève une exception. Le compteur des portées ouvertes est un champ statique `[ThreadStatic]` compilé en `DEBUG` seulement, propre au thread qui dessine (les tests xUnit tournent en parallèle sur plusieurs threads) ; rien en `FINAL`.
  5. Tests : hors portée, les getters rendent l'état exact quel que soit `Alpha` ; dans la portée, à `Alpha` 0 l'état d'avant, à 1 l'état courant, entre les deux l'interpolation ; un enfant et une entité enfant suivent ; reset sans interpolation ; aucun événement `PositionChanged` levé par la portée ; la physique (`PhysicsBaseComponent`) ne reçoit rien de la portée ; en `DEBUG`, dans la portée, écrire `Position` d'un enfant d'une racine attachée et écrire `LocalTransform.Position` d'une racine attachée lèvent une exception ; une portée ouverte sur le thread du test n'empêche pas l'écriture d'un `LocalTransform` sur un autre thread.
- Validation : build, tests ; mesure d'allocation par image nulle (`GC.GetAllocatedBytesForCurrentThread` autour d'une boucle de dessin factice, comme les tests d'allocation existants).
- Note (2026-12-13) : état de rendu porté par `LocalTransform` (`LocalTransformRenderState`, alloué à l'attache, valeur dessinée calculée une fois par portée et par `Alpha`), `SceneComponent.AttachRenderInterpolation`, `DetachRenderInterpolation`, `ResetInterpolation`, `RenderInterpolationClock` ; un `LocalTransform` remplacé garde l'attache. Garde d'écriture dans les trois setters (et donc `CopyFrom`). `CasaEngineGame.Draw` ouvre la portée des mondes des vues avant la phase 1 et la ferme dans son `finally`. Dix tests dans `RenderInterpolationTransformTests` (dont enfants, entité enfant, deux pas au même instant, aucun événement, garde en `DEBUG` et autre thread, aucune allocation) ; `CasaEngine.MonoGame.sln` construit sans erreur ; suite complète verte (11 973 tests).
- Commit : `feat(scene): draw attached scene components at their interpolated transform`

### ✅ T2.3 — Chemins de dessin, caméra et culture

- Objectif : prouver que chaque lecteur de dessin d'« État vérifié » passe par les getters et voit la transform de rendu, et que la caméra suit : `PerspectiveCameraComponent` et `Camera2dComponent` recalculent leur vue dans la portée et de nouveau hors de la portée (copie `_viewWorldMatrix`), sans garder une vue interpolée pour la logique.
- Fichiers : tests `CasaEngine.Tests/Rendering/RenderInterpolationDrawPathTests.cs` (sans GPU quand le composant le permet, sinon test GPU sur le modèle de `SkinnedMeshNearestLayerGpuTests.cs`) ; corrections dans les composants seulement si un lecteur garde une copie (cache) de la transform.
- Étapes :
  1. Pour chaque lecteur listé : test ou preuve par lecture du code, écrite dans la note de la tâche.
  2. Caméra : vue dans la portée = inverse de la transform de rendu ; `ViewMatrix` lue hors de la portée = inverse de l'état exact.
  3. `ScreenTexelGrid` : test d'un sprite à grille de texels (ADR-0301) sous une racine attachée, dans la portée : l'origine de la grille est celle que donne la matrice monde interpolée.
  4. `RenderProjectionComponent` : `AttachRenderInterpolation` refuse (erreur de développeur nommant l'entité) une entité qui en porte un quand la politique d'espace du monde dérive ou aimante la position (`DeriveRenderPosition` non identité ou `SnapToPixel`) ; test du refus et test du cas identité, qui suit la racine.
  5. Recherche `\.LocalTransform\b` et des transforms dérivées en `Update` dans `CasaEngine/Framework` : chaque résultat a sa disposition dans la note de la tâche.
  6. Culture (`World.Draw`, index spatial mis à jour en `Update`) : elle reste sur les boîtes logiques (P3) ; mesurer qu'un objet ne disparaît pas au bord d'écran dans la démo.
- Validation : build, tests.
- Note (2026-12-13) :
  - Lecteurs de dessin d'« État vérifié », preuve par lecture : `StaticModelSubMeshComponent:87`, `SkinnedMeshComponent:419`, `StaticSpriteComponent:371`, `SpriteRendererComponent:1427`, `TileMapComponent:421`, `:1298-1299`, `:1362-1363`, `LensFlareRendererComponent:239`, `:434`, `ScreenEffectComponent:247`, `LightComponent:190`, `:206` et `ParticleSystemComponent:252` lisent `WorldMatrix*`, `Position` ou `Forward` au moment du dessin, sans copie gardée d'une image à l'autre. `TileMapSurfaceComponent:320` lit `tileMap.Position` dans `DrawToTexture`, appelé par `RenderPipeline:372`, donc dans la portée. `ForwardLightBinder:293`, `:310` et `LightingContext:93`, `:110` lisent les lumières que `LightComponent` construit au dessin (`RenderPipeline:504`). `RenderPipeline:504`, `DebugOverlay:89` et `ReflectionProbeSelector` (sélection depuis `view.Camera.Position`) lisent la caméra au dessin ; `ReflectionProbe.Position` est une donnée du monde, pas une transform de scène. Aucun lecteur n'a demandé de correction.
  - Tests (`RenderInterpolationDrawPathTests`) : caméra perspective et caméra 2D (vue dans la portée = celle de la transform dessinée, vue relue hors de la portée = celle de l'état exact) ; `ScreenTexelGrid` sous une racine attachée (origine = celle de la matrice monde dessinée, 8 pixels de moins que l'état exact à mi-pas) ; refus de `RenderProjectionComponent` quand la politique dérive (`TopDownElevation`) ou aimante (`SnapToPixel` sous `Identity3d`), avec le nom de l'entité dans le message ; refus hors d'un monde, faute de politique ; sous `Identity3d` et `Identity3dZUp` (aimantation comprise, identité sous cette politique), la projection suit la racine dessinée. La politique est sondée sur trois positions (`RenderProjectionComponent.MovesAwayFromItsRoot`).
  - Recherche `\.LocalTransform\b` dans `CasaEngine/Framework` : `World.cs:753` (`CopyFrom` à l'apparition d'un pion, en `Update`, hors portée ; un pion déjà attaché appellera `ResetInterpolation`, T4.1) ; `GltfRiggedModelReader.cs:332`, `:795` (nœud glTF, autre type) ; `ScreenTexelGrid.cs:90`, `:107` (getters dessinés, testés) ; `PhysicsBaseComponent.cs:205-206`, `:364` (écritures en `Update`, état exact) ; `StaticModelComponent.cs:263-265` (au chargement). Transforms dérivées en `Update` : `RenderProjectionComponent` (traité ci-dessus) ; `ParticleSystemComponent:223` pose la matrice exacte avant d'émettre (P4), `:252` la matrice dessinée au dessin.
  - Culture : inchangée, sur les boîtes logiques (P3) ; la mesure au bord de l'écran se fait dans la démo (T2.4).
  - 28 tests `RenderInterpolation*` verts ; suite complète : 11 981 sur 11 982, l'échec étant `AudioServiceStereoVoiceTests.PlayClipStereo_IsRefusedWhenTheBackendCannotStream`, vert seul trois fois de suite et vert dans la suite de T2.2 (instable sous la charge parallèle, hors de ce plan).
- Commit : `test(rendering): prove draw paths and cameras read the interpolated transform`

### ✅ T2.4 — `RenderInterpolationDemo`

- Objectif : une démo, thème Scène : un cube et une caméra posés par une logique à 15 pas par seconde (accumulateur de la démo), une horloge validée à chaque pas ; touche pour activer l'interpolation, touche pour téléporter (reset), touche pour un pas validé sur deux ; texte à l'écran : `Alpha`, pas, mode.
- Fichiers : `CasaEngine.Demos/Demos/RenderInterpolationDemo.cs`, `CasaEngine.Demos/DemosGame.cs`, `docs/engine/demos-check-notes.md`.
- Validation : build ; lancement ; 🧪 jusqu'à la vue de l'auteur.
- Note (2026-12-13) : démo écrite (thème « Scene and views ») ; elle reprend les actions `Cutscene.Restart` (Space, interpolation), `Cutscene.Stop` (S, téléportation) et `Cutscene.Reset` (R, un pas validé sur deux) au lieu d'en ajouter au mappage. La démo avance l'horloge elle-même (`AdvancesWithWorld = false`), parce qu'elle tourne avant le monde dans une image, et date chaque pas par le reste de son accumulateur. Build de `CasaEngine.Demos` sans erreur ; lancement de 25 s sans erreur dans le journal. **En attente de la vue de l'auteur** (dont la culture au bord de l'écran, T2.3 étape 6).
- Note (2026-12-13, recette) : l'auteur voit un à-coup à l'appui de R, et seulement à l'appui. Cause : au changement de cadence, l'horloge ne connaît le nouvel intervalle qu'au pas suivant ; en passant à un pas sur deux, le dessin reste une étape sur le dernier pas (pas en retard) ; au retour à chaque pas, le pas arrive à mi-chemin et le dessin sautait en avant d'un pas. Correction choisie par l'auteur (« Partir de l'état dessiné ») : un pas validé avant que le dessin ait atteint le précédent repart de l'état dessiné à son instant (`IRenderInterpolated.CaptureStep(keepPrevious, fromAlpha)`) ; à cadence régulière, `fromAlpha` vaut 1 (tolérance d'arrondi 1e-9) et rien ne change. La pause d'un pas au passage à un sur deux reste, faute d'extrapolation, et le retour rattrape le retard en un pas, à double vitesse : l'auteur voit encore « un petit à-coup » et l'accepte (choix « Accepter » du 2026-12-13 : transitoire d'un pas attendu à un changement de cadence, la logique d'un jeu garde sa cadence hors ralentissement). ADR-0350, la note de la démo et le texte de la démo le disent ; 6 tests ajoutés (34 `RenderInterpolation*` verts).
- Recette (2026-12-13) : « Démo OK, continue » (auteur), culture au bord de l'écran comprise.
- Commit : `feat(demos): add a render interpolation demo`

### ✅ T2.5 — Vérification de la phase 2

- Objectif : un `verifier` indépendant sur T2.1 à T2.4 (logique jamais interpolée, enfants, caméra, allocations).
- Commit : seulement si la vérification demande une correction, dans la tâche concernée.
- Note (2026-12-13) : vérification en workflow : quatre relecteurs (isolation de la logique, chemins de dessin, horloge, coût et livrables), un vérificateur contradictoire par relecteur, un critique de complétude. Constats confirmés et suite donnée :
  - P2 corrigé : une entité qui quitte son monde restait attachée à l'horloge (fuite, capture à chaque pas). `SceneComponent.Detach` détache l'horloge ; toutes les sorties du monde passent par `Detach` (ADR-0248).
  - P2 corrigé : un pas validé par un mode de jeu était daté d'une image trop tôt (l'horloge avançait après `GameplayModeRunner.Update`). Le monde avance ses horloges en tête de `World.Update` (`WorldRuntimeSystems.AdvanceRenderInterpolationClocks`) ; `WorldRuntimeSystems.Update` ne les avance plus.
  - P2 corrigé : une horloge libérée pendant le dessin gardait sa portée ouverte (garde `DEBUG` et état dessiné restés actifs pour la logique). La libération ferme la portée.
  - P2 corrigé : une `RenderProjectionComponent` sur une entité enfant n'était pas refusée. La recherche couvre les entités enfants.
  - P3 corrigé : pas de test de l'ouverture et de la fermeture des portées par le monde ; ajoutés (`RenderInterpolationWorldTests`), avec le gel d'`Alpha` sous un `TimeScale` nul. La déduplication par vue de `CasaEngineGame` reste sans test (GPU) : lue, correcte.
  - P4 corrigé : remplacer le `LocalTransform` d'un composant attaché refaisait le contrôle de projection après le détachement ; le rattachement reprend l'attache telle quelle.
  - P3 reporté (écrit dans l'ADR) : le refus de projection n'est contrôlé qu'à l'attache ; une projection ajoutée ensuite, ou une politique changée, est à la charge du développeur.
  - Démo corrigée : caméra remise à zéro après sa pose de départ et à la téléportation ; démo enregistrée en dernier (indices de `CASAENGINE_START_DEMO` inchangés) ; note de recette à jour.
  - P4 corrigé : pas de page `docs/engine` pour l'API d'interpolation ; `docs/engine/render-interpolation.md` écrite (statut `Partial` jusqu'aux phases suivantes) et indexée.
  - P3 écarté : « la physique ne reçoit rien de la portée » est couvert par `DrawingRaisesNoTransformEvent` : `PhysicsBaseComponent` ne lit la transform que sur `PositionChanged`/`OrientationChanged` (`PhysicsBaseComponent.cs:114-115`, `:406-433`).
  - 41 tests `RenderInterpolation*` verts.
  - Contre-vérification de `ddcdb31d0` (`verifier`) : corrections 1 à 5 confirmées ; un test (`ReplacingTheTransformOfAnAttachedComponent_KeepsItAttached`) passait aussi sans la correction du rattachement. Ajouté : `ReplacingTheTransform_DoesNotRunTheRefusalAgain`, qui échoue sans elle (racine attachée, puis projection ajoutée sous une politique qui la refuse, puis transform remplacée). Avis P3 : un ré-apparentement, ou l'annulation d'une suppression, sort l'entité du monde et la détache de l'horloge (ADR-0248) ; écrit dans l'ADR et la doc, le propriétaire rattache. Avis P4 reporté : un composant attaché avant l'entrée de son entité, puis `ClearEntities` avant l'entrée, reste dans l'horloge jusqu'à sa libération. Avis P4 écarté : la libération ferme aussi une portée ouverte à la main par le propriétaire, cas qu'aucun code n'emploie.

---

## Phase 3 — Pose de rendu des modèles à squelette

### ✅ T3.1 — Pose instantanée au pas et palette de rendu

- Objectif : un `SkinnedMeshComponent` dont l'entité est attachée à une horloge garde, à chaque `Commit`, une **pose de rendu instantanée** (poses locales par os, après post-traitement), et calcule dans la portée de rendu une **palette de rendu** (mélange par os des deux dernières poses : lerp de la translation et de l'échelle, slerp de la rotation, `ModelPose`, palette et palette double quaternion) que `SkinnedMeshRendererComponent` lit à la place de `SkinningPalette`. L'état du contrôleur n'est jamais touché (D4).
- Fichiers : `SkinnedMeshComponent.cs`, `SkinnedMeshAnimationRuntime.cs`, `SkinnedMeshRendererComponent.cs` (choix de la palette, à côté du code d'ADR-0316), `CasaEngine.Tests/Animation/SkinnedMeshRenderPoseTests.cs`.
- Étapes :
  1. Tampons alloués une fois, à l'attachement.
  2. Morphs : poids interpolés de la même façon, ou gardés au pas courant si le coût le demande (noté dans la tâche).
  3. Tests : à chaque pas, `AnimationTimeSeconds`, les événements, les signaux, le mouvement de racine sont identiques avec et sans horloge (même suite de `Update`, `SeekAnimation`, `DriveAnimation`) ; palette de rendu à `Alpha` 1 = palette logique ; entre deux pas, entre les deux poses ; aucun allocation par image.
- Validation : build, tests.
- Commit : `feat(animation): draw skinned meshes from an interpolated render pose`
- Note (2026-12-13) : `SkinnedMeshRenderPose` (interne, `CasaEngine/Framework/Animations/`) est un `ISkinnedMeshPoseProvider` attaché à l'horloge de la racine de l'entité ; `SkinnedMeshComponent` le suit à chaque `Update` et `Draw` (racine attachée, détachée, runtime remplacé) et le donne au renderer, couche la plus proche d'ADR-0316 comprise. Les boîtes (`GetBoundingBox`) gardent la palette logique (P3). Hors portée, le fournisseur rend les palettes logiques.
  - **Capture différée** : un `Commit` marque le pas ; sa pose est lue au premier dessin qui suit, ou au `Commit` suivant si aucun dessin n'est venu entre les deux. Un pas validé avant la mise à jour du modèle dans la même image (mode de jeu, système) prend donc la pose de son image, comme les transforms. Le plan disait « à chaque `Commit` » : lire la pose au `Commit` même aurait pris celle de l'image d'avant dans ce cas. Quand des dessins sont sautés, le pas prend la pose du moment du `Commit` suivant.
  - Étape 2, morphs : poids **non** interpolés, les sommets morphés du dernier pas sont dessinés (les réappliquer par image coûte un passage CPU sur tous les sommets).
  - Seule l'horloge de la racine de l'entité du modèle compte : un modèle dans une entité enfant d'une racine attachée suit la transform, pas la pose.
  - 6 tests (`SkinnedMeshRenderPoseTests`) : entre deux pas, palette à `Alpha` 1 égale à la palette logique (et double quaternion), capture différée, palettes logiques hors portée, état du runtime identique avec et sans pose de rendu (`Update`, `SeekAnimation`, `DriveAnimation`, temps, mouvement de racine, boucles, palette), aucune allocation, suivi de l'attache par le composant.

### ✅ T3.2 — Temps de rendu d'un clip

- Objectif : `SkinnedMeshComponent.SetRenderAnimationTime(float seconds)` (public) : au prochain `Commit`, la pose instantanée est échantillonnée par `AnimationClipSampler` sur le clip de l'état courant à ce temps (boucle selon l'état), et non prise dans la pose logique ; sans appel, la pose logique sert. Aucun effet sur l'état (D4). Pendant un fondu enchaîné, la pose logique sert (P2).
- Fichiers : `SkinnedMeshComponent.cs`, `SkinnedMeshAnimationRuntime.cs`, tests du même fichier que T3.1.
- Étapes :
  1. Le temps donné vaut pour un seul `Commit`.
  2. Tests : temps de rendu sur une clé = pose exacte de la clé ; boucle : temps ramené dans la période ; état inchangé ; graphe d'animation ou fondu : pose logique.
- Validation : build, tests.
- Commit : `feat(animation): let a driver give a render time to a skinned mesh clip`
- Note (2026-12-13) : `SkinnedMeshComponent.SetRenderAnimationTime` passe le temps à la pose de rendu, qui l'applique au prochain pas capturé (capture différée de T3.1), puis l'oublie ; sans horloge sur la racine, rien. `SkinnedMeshAnimationRuntime.TrySampleRenderPose` (interne) échantillonne le clip de l'état courant avec la boucle de l'état (`LoopPeriodSeconds`, ou borné à la durée) dans un tampon alloué une fois. Pose logique (P2) pendant un fondu enchaîné, avec un graphe d'animation, et aussi avec une couche activée de poids non nul : échantillonner le seul clip de base perdrait la couche. Le post-traitement (contraintes, verrouillage des pieds) n'est pas appliqué à une pose échantillonnée. 5 tests ajoutés (11 `SkinnedMeshRenderPoseTests`) : clé et milieu, boucle ramenée dans la période, clip joué une fois borné, état et palette logiques inchangés, un seul pas, fondu enchaîné ignoré, composant sans horloge.

### ✅ T3.3 — Vérification de la phase 3

- Objectif : `verifier` indépendant sur T3.1 et T3.2 (neutralité de l'état, ADR-0316 intacte : `NearestLayer` dessiné avec la palette de rendu).
- Commit : seulement si une correction est demandée.
- Note (2026-12-13) : workflow `wf_eb4d3df0-00b`, trois relecteurs (neutralité de l'état, capture et cycle de vie, chemin de dessin), un contre-vérificateur par relecteur, un critique de complétude. Dispositions :
  - FIX (P2, confirmé) : sous `RootMotionMode.Apply`, la pose échantillonnée au temps de rendu gardait le mouvement de racine que la pose logique retire, et le modèle avançait deux fois. `TrySampleRenderPose` remet l'os racine à sa pose de liaison, comme la pose logique.
  - FIX (P2, confirmé deux fois) : un temps donné avant le `Commit` de son pas allait au pas précédent quand aucun dessin n'était venu entre les deux. Le temps est maintenant pris par le pas qui le suit (`CaptureStep`, après la capture du pas en attente).
  - FIX (P3, confirmé) : `ResetInterpolation` ne remettait pas la pose du squelette à zéro. Sur la racine d'une entité, elle remet aussi à zéro la pose de rendu des `SkinnedMeshComponent` de l'entité. La remise à zéro est différée comme un pas : une téléportation faite avant la mise à jour du modèle prend la pose de son image.
  - FIX (P4, confirmé) : un temps donné avant le remplacement de l'état courant (`PlayAnimation` sans fondu) échantillonnait le nouveau clip. Le temps est lié à l'état pour lequel il a été donné ; il est ignoré si l'état a changé.
  - FIX (P4) : le tampon d'échantillonnage du temps de rendu est alloué à la création de la pose de rendu, plus au premier dessin.
  - FIX (P4) : documentation : les sommets morphés dessinés sont ceux du runtime au moment du dessin (pas ceux du dernier pas) ; un temps de rendu ne vaut que pour les os, les morphs restent au temps logique ; résumé XML de `DriveAnimation` remis à sa place.
  - FIX (P2, critique) : tests ajoutés pour le repli sur la pose logique avec un graphe et avec une couche activée, et pour les événements d'animation dans le test de neutralité (avec des temps de rendu).
  - DEFER (P2, critique) : aucun test automatique ne montre que `SkinnedMeshComponent.Draw` donne la pose de rendu au renderer, couche `NearestLayer` d'ADR-0316 comprise : `Draw` demande un `GraphicsDevice`. Le code (`poseProvider` unique passé au renderer, qui le lit pour toutes ses passes) a été relu par le relecteur du chemin de dessin sans constat ; la preuve visible reste la recette T6.1.
  - REJECT (P4, réfuté) : la pose d'un modèle hors de la vue, capturée au `Commit` suivant, ne fige pas l'animation à l'entrée dans la vue.
  - Verifier des corrections (`862ba72cb`) : claims 1, 2, 3, 5 et 6 CONFIRMED, mutations à l'appui ; claim 4 REFUTED pour un squelette enfant de scène de la racine (`AddChildComponent`, chemin des `children` JSON), qui n'était pas remis à zéro. FIX : la remise à zéro parcourt la liste des composants et, récursivement, les enfants de scène ; test ajouté (composant ajouté et enfant de scène), échec prouvé par mutation sans le parcours. A1 (P4) : BOM ajouté par erreur à `SkinnedMeshComponent.cs`, retiré.
  - 18 tests `SkinnedMeshRenderPoseTests`. Suite complète : 12 124 sur 12 124 au premier passage ; aux passages suivants, un ou deux tests d'allocation du contrôleur de personnage (`CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate`, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`) échouent de façon intermittente (240 octets), verts seuls. Mesuré sur `main` (`0ca12b91d`) dans un worktree temporaire : quatre passages de la suite complète, chacun avec un échec du même genre (`WalkMeshStep_DoesNotAllocate` trois fois, `CharacterControllerMovementObstacleTests.Move_ProbeIntroducesNoAllocation` une fois). Instabilité antérieure au plan, hors de son périmètre.

---

## Phase 4 — Horloges des systèmes à pas

### ✅ T4.1 — Téléportation et pas des personnages

- Objectif : `CharacterControllerComponent.Teleport` remet à zéro l'interpolation de son entité (D3). `CharacterMotionSystem` expose `CurrentStepLateSeconds`, valide pendant `BeforeStep`/`AfterStep` : le reste de l'accumulateur après ce pas, c'est-à-dire le retard du pas sur la fin de la mise à jour (D12, exigence M4 du plan du jeu). C'est le jeu qui valide le pas de son horloge, dans `AfterStep`, quand un cycle a tourné, par `Commit(CurrentStepLateSeconds)` (D2). La doc du système montre ce branchement.
- Fichiers : `CharacterMotionSystem.cs`, `CharacterControllerComponent.WalkMesh.cs` (ou `CharacterControllerComponent.cs`), `docs/engine/` (doc du mouvement des personnages), `CasaEngine.Tests/Scene/CharacterMotionRenderInterpolationTests.cs`.
- Étapes :
  1. Reset à la téléportation ; `CurrentStepLateSeconds` (0 hors d'un pas, 0 sans pas fixe).
  2. Tests : même nombre de pas, mêmes positions qu'avant pour une même suite de mises à jour ; une horloge validée dans `AfterStep` un pas sur deux (cycle à deux pas) : la position dessinée avance à chaque image, sans palier ; pas à 30 Hz sous des images variables autour de 144 Hz : position dessinée linéaire en temps (tolérance de T2.1) ; **gel** : `TimeScale` à 0 ou `FixedTimeStep` immense, `Alpha` et la position dessinée figés ; téléportation : pas d'interpolation sur le saut.
- Validation : build, tests.
- Commit : `feat(character): reset render interpolation on teleport`
- Note (2026-12-13) : `Teleport(position, triangleId)` (que `Teleport(position)` appelle) remet l'interpolation de la racine à zéro après la pose sur le triangle, squelettes de l'entité compris (T3.3). `CurrentStepLateSeconds` vaut, pendant un pas, ce que l'accumulateur garde après lui ; quand `MaxStepsPerFrame` est atteint, le reste est abandonné et seuls les pas encore à faire comptent (le dernier pas finit la mise à jour). Hors d'un pas et à pas variable : 0. Doc : `docs/engine/walk-mesh.md` (branchement), `docs/engine/render-interpolation.md`. Limite : en mode cap, si le triangle d'une téléportation n'est connu qu'à la première mise à jour (pas de champ encore), la remise sur le plan du triangle se fait à ce pas et est dessinée interpolée. 8 tests (`CharacterMotionRenderInterpolationTests`) ; mutations : sans `CurrentStepLateSeconds` dans le `Commit`, les tests de linéarité à 30 Hz et du cycle à deux pas échouent ; sans la remise à zéro, celui de la téléportation échoue. Suite complète : 12 131 sur 12 132, l'échec étant un test d'allocation instable de T3.3 (`CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`). Les tests d'allocation lancés ensemble (filtre `DoesNotAllocate|NoAllocation`) échouent aussi par intermittence sur `main` (`0ca12b91d`, worktree temporaire : un passage sur trois, avec `SolidInteractionTests.Query_DoesNotAllocate`, qui ne touche pas ce plan) ; chaque classe passe seule sur cette branche. Hors du périmètre.

### ✅ T4.2 — Directeur à horloge manuelle

- Prérequis : ADR-0317 fusionnée dans `main` du moteur et cette branche rebasée dessus avant de commencer (D11).
- Objectif : `CutsceneDirector.RenderInterpolationClock` (facultatif) : les entités qu'il pose (rôles et entités des actions) sont attachées à l'horloge à la première écriture ; `ClipDrive.Pose` donne le temps de rendu de D5 par `SetRenderAnimationTime`, et garde l'état exactement comme aujourd'hui. Le directeur ne valide pas le pas : le jeu le fait, une fois par image de sa logique, après tous les `Step()`.
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs`, `CutsceneActionCoroutineFactory.cs`, `CasaEngine.Tests/Cutscenes/ManualClockRenderInterpolationTests.cs`, `CutsceneManualClockDemo.cs` (interrupteur d'interpolation).
- Étapes :
  1. Temps de rendu : `start + k / cadence × vitesse`, ramené dans `LoopPeriodSeconds` en boucle, borné à la durée sinon.
  2. Tests de neutralité, à chaque pas : `floor(AnimationTimeSeconds × cadence + 0,001)`, les événements et les signaux identiques à ceux d'aujourd'hui, au raccord de boucle, avec une phase de départ non nulle et avec une vitesse différente de 1 ; double `Step()` dans une image ; gestes (`FaceEntity`, `MoveRelative`, `MoveBy`, `RestoreTransform`) dessinés interpolés.
  3. Démo : `arrived` 12, `hit` 23, `done` 35 avec et sans interpolation.
- Validation : build, tests, démo.
- Commit : `feat(cutscene): draw manual clock cutscenes interpolated`
- Note (2026-12-13) : prérequis rempli (ADR-0317 dans `main` `0ca12b91d`, branche rebasée) ; I2 (`chantier/cutscene-entity-presence`) n'est pas dans `main` et passe après ce plan sur `CutsceneActionCoroutineFactory.cs` (coordination prévenue au début de la tâche).
  - `CutsceneDirector.RenderInterpolationClock` (public, refusée par un directeur que le monde avance : `InvalidOperationException`). `AttachForRendering` attache la racine avant la première écriture des quatre gestes et avant la première pose d'un clip, sauf si elle est déjà sur une horloge (elle y reste) ou si une projection de rendu ne peut pas la suivre : avertissement dans le journal, entité dessinée par pas, la cutscene continue (`SceneComponent.TryAttachRenderInterpolation`, interne, même refus que `AttachRenderInterpolation` sans exception). Les entités restent attachées après la cutscene : si le jeu ne valide plus l'horloge, `Alpha` atteint 1 et le dessin est l'état logique.
  - `ClipDrive.Pose` donne, après `DriveAnimation`, le temps de rendu `start + k / cadence × vitesse` (borné à la durée hors boucle ; en boucle, l'échantillonneur le ramène dans `LoopPeriodSeconds`) ; l'état garde `(k + 0,5) / cadence × vitesse`.
  - Choix d'exécution, dans le périmètre de D3 : un geste de durée nulle est un placement ; l'entité est dessinée à sa nouvelle place sans interpoler le saut (`ResetInterpolation` après l'écriture). À soumettre à l'auteur à la recette s'il préfère un glissement d'un pas.
  - 21 tests (`ManualClockRenderInterpolationTests`) : trace identique avec et sans horloge (pas de l'état `floor(t × cadence + 0,001)`, événements, fin, boucles, fins d'action) pour six clips (clip simple, départ non nul et vitesse 1,5 ou 0,5, boucle avec départ et vitesse 0,75, raccord de boucle compris) ; pose dessinée au pas k = clé k pour les mêmes ; deux `Step()` par image ; quatre gestes dessinés au milieu de leurs pas ; geste de durée nulle ; sans horloge rien n'est attaché ; entité déjà sur une autre horloge ; refus pour un directeur du monde. Mutations : sans le temps de rendu, les tests de clé et du double pas échouent ; sans l'attache de `MoveBy`, ses tests de geste échouent ; sans la remise à zéro d'un placement, son test échoue.
  - Démo : horloge commune aux trois directeurs, validée une fois par image après les pas et datée par le reste de l'accumulateur ; `Ik.Toggle` (I) coupe et remet l'interpolation ; un redémarrage remet les acteurs à zéro. Lancée 30 s avec l'interpolation (`CASAENGINE_START_DEMO`, sept lectures) : `arrived` 12, `hit` 23, `done` 35 à chaque lecture, aucune erreur, aucun processus laissé. Sans interpolation : prouvé par les tests de trace, la touche n'ayant pas pu être pressée ; le lissage, avec et sans, reste à voir à l'œil (recette T6.1).

### ✅ T4.3 — Vérification de la phase 4

- Objectif : `verifier` indépendant sur T4.1 et T4.2 (neutralité des traces et des événements, cycle à deux pas).
- Commit : seulement si une correction est demandée.
- Note (2026-12-13) : revue en trois axes (pas des personnages et téléportation ; neutralité et temps de rendu des clips ; attache et gestes), chaque constat contre-vérifié, puis un critique de complétude. Dispositions :
  - FIX (P1) : les entités attachées par le directeur restaient sur son horloge, et leur dessin se figeait si le jeu cessait de valider. Le directeur détache les racines qu'il a attachées au premier `Step()` après la fin d'une lecture qu'aucune autre ne suit (le dernier pas reste dessiné interpolé), tout de suite quand l'horloge change (les actions suivantes attachent à la nouvelle) et quand le monde libère le directeur. Tests : `ThePlayEnd_DetachesTheEntitiesTheDirectorAttached`, `ChangingTheClock_DetachesTheEntitiesFromTheOldOne`.
  - FIX (P2) : le premier clip d'une entité nouvellement attachée partait une demi-étape en avance (pose prise à la création, avant le temps de rendu). La pose de rendu prend sa première pose comme une remise à zéro, à la fin de l'image, au temps de rendu du pas s'il est donné. Test : `TheFirstStep_IsDrawnAtTheFirstKey` (échoue sans la correction).
  - FIX (P3) : un placement (geste de durée nulle) remettait à zéro tout l'entité, dont le squelette, dessiné alors à la pose logique k + 0,5. Il ne remet plus à zéro que la transformation ; une remise à zéro de squelette dans un pas qui a reçu un temps de rendu prend ce temps.
  - FIX (P3) : l'avertissement de refus d'une projection de rendu est écrit une fois par lecture, plus à chaque action.
  - FIX (P2, tests) : temps de rendu pour une période de boucle différente de la durée (« Period »), un départ après la durée, un maillage qui n'est pas la racine de son entité.
  - FIX (P3, démo) : l'horloge est avancée par la démo avant les pas (plus datée d'une image trop tôt) et pas pendant la pause ; un pas fait en pause est dessiné où il tombe. Doc : on ne valide que dans une image où des pas ont tourné.
  - DEFER (P3) : `RestoreStateSnapshot` du contrôleur place la racine comme `Teleport` sans remise à zéro (sortie de ragdoll synchronisée, rechargement). D3 ne nomme que la téléportation et l'entrée dans le monde ; une correction réseau peut vouloir un glissement. À trancher par l'auteur ; d'ici là l'appelant peut appeler `ResetInterpolation`.
  - DEFER (P3) : libérer une horloge laisse attachées les racines encore dessus (le directeur détache les siennes, pas celles du jeu). Comportement de la phase 2, hors T4.
  - DEFER (P4) : le retard en float de `CurrentStepLateSeconds` donne, à cadence régulière, `fromAlpha` = 1 − 2,5e-7 au lieu de 1 sur environ un pas sur deux : écart invisible (1e-7 d'un pas), sans cumul ni allocation ; seul le chemin de copie exacte est manqué.
  - Le test du refus par projection n'est pas ajouté : il faut un monde avec une politique de projection qui déplace l'entité ; le refus lui-même est couvert par les tests de `AttachRenderInterpolation` de la phase 2.
  - Verifier neuf sur ces corrections : REFUTED sur un point. Libérer le directeur après la fin de sa lecture (avant son pas suivant) laissait ses racines attachées : `Stop()` ne repasse pas par la fin. FIX : `ReleaseCutsceneDirector` détache aussi les racines du directeur ; test `ReleasingTheDirector_DetachesTheEntitiesAtOnce` (pendant et après la lecture). Avis P3 : l'avertissement de refus n'était écrit qu'une fois par suite de lectures enchaînées ; FIX : remis à zéro à chaque lecture valide.
  - DEFER (P3, avis du verifier) : deux directeurs sur la même horloge qui posent la même entité. Quand le premier finit, son pas suivant détache l'entité au milieu de la lecture du second, dessinée alors par pas jusqu'à sa prochaine action. Question de propriété de l'attache (compteur partagé ou attache à chaque pas) à trancher par l'auteur ; la démo n'est pas concernée (les directeurs d'attente ne finissent pas).
  - Démo relancée 30 s après les corrections : `arrived` 12, `hit` 23 (huit lectures), `done` 35 (sept), aucune erreur.

---

## Phase 5 — Pistes caméra continues et Hermite

### ✅ T5.1 — Échantillonnage au temps continu

- Objectif : `CameraTrackAsset.TrySample(double frame, out CameraTrackPose pose)` ; `CameraTrackComponent` lié à une vidéo s'échantillonne au temps de lecture de la vidéo (`VideoSpriteComponent.PositionSeconds`, nouveau, depuis `_elapsedTicks`) à chaque `Update`, et plus seulement au changement d'image ; sans vidéo, à `_time` sans troncature. Une piste `step` garde exactement le comportement d'aujourd'hui.
- Fichiers : `CameraTrackAsset.cs`, `CameraTrackComponent.cs`, `VideoSpriteComponent.cs`, `MdecVideoPlayer.cs`, `CasaEngine.Tests/Scene/CameraTrackAssetTests.cs`, `CasaEngine.Tests/Video/CameraTrackComponentTests.cs`.
- Étapes :
  1. Reprendre l'idée de l'essai `essai/camera-track-smooth` (`eb62f86c8`, jamais fusionné), réécrite et testée.
  2. Tests : entre deux clés, exacte sur une clé, fin de piste et fin de vidéo comme aujourd'hui, `step` inchangé, sans allocation.
- Validation : build, tests, `Projects/VideoCameraTrackSample` lancé.
- Commit : `feat(camera-track): sample camera tracks at continuous time`
- Note (2026-12-13) : idée de l'essai reprise et réécrite, sans en copier le code ; l'essai reste non fusionné.
  - `CameraTrackAsset.TrySample(double frame, out CameraTrackPose pose)` : recherche commune avec `TrySample(int)` ; une image entière rend exactement ce que rend `TrySample(int)` ; `step` garde la clé de la partie entière ; faux avant la première clé et pour NaN ; après la dernière clé et à +∞, la dernière pose.
  - Lié à une vidéo, la piste est échantillonnée en images de la **vidéo** (une clé par image, comme aujourd'hui) : `MdecVideoPlayer.PositionFrames` est calculé en entiers exacts depuis `_elapsedTicks`, sa partie entière est l'image que `Advance` a choisie au même temps. `MdecVideoPlayer.PositionSeconds` et `VideoSpriteComponent.PositionSeconds` (publics) donnent le temps de lecture.
  - Choix d'exécution : la piste ne lit pas ce temps dans son propre `Update` (l'ordre des entités l'aurait mise une image en retard ou en avance selon les images) mais à l'événement interne `VideoSpriteComponent.Advanced`, levé à chaque `Update` qui avance la vidéo, après `FrameChanged` : la caméra est posée dans la même mise à jour que l'image, comme aujourd'hui. Une piste `step` n'y répond pas : son comportement est exactement celui d'avant. À la fin de la vidéo, la clé de la dernière image.
  - Sans vidéo, une piste `linear` suit `_time` sans troncature ; la fin reste celle d'aujourd'hui (dernière clé montrée une image entière).
  - Tests : 6 de l'échantillonneur (fraction exacte avec champ de vision et plans, image entière égale à `TrySample(int)` pour `step` et `linear`, `step` sur fractions, continuité à une clé, avant la première clé, NaN, après la fin et +∞, sans allocation) ; 1 sans vidéo (temps exact, fin inchangée) ; 2 GPU (piste `linear` entre deux images dans la même mise à jour que la vidéo, fin sur la dernière clé ; piste `step` sur la clé de l'image entre deux images). Mutation : sans le temps de la vidéo, le test GPU `linear` échoue. 276 tests caméra et vidéo verts, dont les GPU existants inchangés (le test d'allocation d'une piste `linear` sur un film passe).
  - Suite complète : 12 172 sur 12 173 ; l'échec, `OpenAlCallbackDeviceLossTests` (audio, minuté, sans lien avec les pistes caméra), passe trois fois sur trois seul.
  - Sample : `Projects/VideoCameraTrackSample` lancé 15 s, aucune erreur. Sa piste est `step` : rien n'y change ; la piste Hermite de T5.2 y montrera le lissage.

### ✅ T5.2 — Clés Hermite

- Objectif : `"interpolation": "hermite"` dans `.cameratrack` : chaque clé porte, en plus de sa pose, des tangentes d'entrée et de sortie facultatives (absentes : tangentes de Catmull-Rom calculées au chargement) pour la position, le champ de vision et les plans ; la rotation suit P5. Format additif : une piste `step` ou `linear` se lit comme avant. ADR (numéro libre suivant, D10).
- Fichiers : `CameraTrackAsset.cs`, ADR `docs/decisions/<n>-camera-tracks-can-use-hermite-keys.md`, `docs/decisions/README.md`, doc des pistes caméra dans `docs/engine/`, tests du parseur et de l'échantillonneur, une piste Hermite dans `Projects/VideoCameraTrackSample`.
- Étapes :
  1. Lecture et validation (tangentes finies, même nombre de composantes, erreurs nommant la piste, la clé, le champ).
  2. Échantillonnage Hermite cubique entre deux clés ; continuité aux clés.
  3. Tests : valeur et tangente aux clés, piste à tangentes de Catmull-Rom égale à la référence calculée, rotation normée, aucun saut de signe.
- Validation : build (deux solutions), tests, sample.
- Commit : `feat(camera-track): add Hermite keys to camera tracks`
- Note (2026-12-13) : ADR-0348 (`Proposed`, numéro réservé par la coordination), indexé.
  - Format : champs de tangente plats sur la clé, en unités par image de la piste : `position_in_tangent`/`position_out_tangent`, `field_of_view_*_tangent`, `near_plane_*_tangent` et `far_plane_*_tangent` (avec plans seulement), `rotation_in_tangent`/`rotation_out_tangent` (quaternions de contrôle SQUAD, P5 (a)). Chacun facultatif ; absent : Catmull-Rom espacé par les images des clés (pente au seul voisin aux bouts, 0 pour une clé unique) ou point de contrôle SQUAD classique. Refusés sur `step`/`linear` et sans plans, erreurs nommant la piste, la clé et le champ.
  - Choix d'exécution, écrits dans l'ADR : champ de vision borné aux limites de la caméra ; plans bornés entre ceux des deux clés, repli linéaire si le lointain passerait devant le proche ; positions non bornées. Rotations des clés mises à la lecture sur l'hémisphère de la clé précédente (une clé lue rend ce quaternion, même rotation) : aucun saut de signe. SQUAD espace ses contrôles par indice de clé, pas par image (limite écrite dans l'ADR).
  - `TrySample(int)` et `TrySample(double)` passent par un même `Blend` ; le chemin `linear` calcule comme avant.
  - Tests : 11 nouveaux (16 cas) de l'échantillonneur et du lecteur (lecture, liste des trois genres, tangente refusée hors Hermite, tangente de plans sans plans, cinq tangentes invalides, passage par les clés avec dérivées données à gauche et à droite, référence Catmull-Rom calculée à part sur trois segments et pente égale des deux côtés d'une clé, rotation unitaire sans saut ni changement de signe avec une clé écrite sur l'autre hémisphère, bornes du champ de vision et des plans, clé unique, sans allocation) ; image entière égale entre les deux surcharges étendue à Hermite. Mutations : sans les tangentes, les tests de dérivées et de Catmull-Rom échouent ; sans l'alignement des hémisphères, le test de signe échoue.
  - Sample : `Tracks/orbit-smooth.cameratrack` (cinq clés sur l'arc, Hermite sans tangente, nouvel asset du catalogue), générée par `VideoCameraTrackSampleTrack.BuildSmooth()` ; la caméra du monde l'utilise, `orbit` reste en référence. Tests de données : octets égaux au générateur, et à quatre échantillons par image la caméra regarde la cible à moins d'un degré et reste à 0,25 de l'arc (la courbe passe environ 0,11 à l'intérieur entre deux clés). Lancé 15 s avec le lanceur : piste chargée, aucune erreur. Le lissage reste à voir à l'œil à la recette.
  - Suite complète : 12 192 sur 12 192.

### ✅ T5.3 — Vérification de la phase 5

- Objectif : `verifier` indépendant sur T5.1 et T5.2.
- Commit : seulement si une correction est demandée.
- Note (2026-12-13) : revue par workflow (trois dimensions : horloge vidéo, calcul Hermite, format et sample ; chaque constat contre-vérifié par un agent neuf ; puis un critique de complétude). Dispositions :
  - P3, corrigé : une piste `linear` ou Hermite dont les clés dépassent la dernière image reculait d'une image de mouvement à la fin de la vidéo. Pendant la lecture, l'échantillon est borné à la dernière image (`VideoSpriteComponent.FrameCount`, interne) ; test GPU, la mutation le fait échouer.
  - P3, corrigé : le SQUAD par `Quaternion.Slerp`, qui change d'hémisphère quand le produit scalaire est négatif, faisait sauter la rotation d'un demi-tour au milieu d'un segment avec des contrôles éloignés. Les trois mélanges suivent l'arc tel quel ; test de continuité, la mutation (les trois `Slerp` d'origine) le fait échouer.
  - P4, corrigé : des tangentes finies mais énormes donnaient NaN (infini moins infini) en position et en champ de vision. Repli linéaire d'une valeur non finie ; test, chacune des deux mutations le fait échouer.
  - P2, corrigé (tests manquants) : repli linéaire des plans quand le lointain passerait devant le proche ; quaternions de contrôle donnés (normalisés, ramenés sur l'hémisphère de leur clé, utilisés, entrée et sortie pas inversées), comparés à un SQUAD de référence en double ; valeurs du champ de vision et du plan proche contre une référence Hermite, tangentes données et Catmull-Rom.
  - P3, corrigé : doc du composant et commentaires (« `linear` ou `hermite` »), test d'une piste Hermite sans horloge ; tests de données du sample : la piste Hermite reste dans la plage de profondeur et la vidéo hors du frustum à quatre échantillons par image, la caméra part de la première clé d'`orbit-smooth`.
  - P4, corrigé : le chemin par image d'une piste qui suit un film (événement `Advanced`, `PositionFrames`, `TrySample(double)`, `SetPose`) est mesuré sans allocation (test GPU).
  - P4, corrigé dans la doc : la continuité de pente promise vaut pour la position et la rotation ; le champ de vision et les plans peuvent plier là où leurs bornes les coupent (ADR-0348 et doc).
  - P4, reporté (contre-vérification non concluante) : un entier plus grand que `long` dans un champ de tangente lèverait une `InvalidCastException` au lieu d'une erreur nommée. Sans effet sur une piste écrite à la main ou générée ; à reprendre avec la lecture des nombres des autres champs.
  - Verifier neuf sur `5ccc51d72` : REFUTED, P2. Avec des contrôles donnés très éloignés de leurs clés (contrôle de sortie à -178° d'une clé identité, contrôle d'entrée à 348° d'une clé à 170°), la rotation faisait encore deux demi-tours au milieu du segment. Mesuré en Python : le saut reste sans la branche linéaire de `SlerpNoFlip` (le verifier pensait le contraire) ; il vient du SQUAD lui-même, quand la courbe des clés et celle des contrôles passent par des rotations opposées. Corrigé : un contrôle donné doit être à moins de 90° de rotation de sa clé, comme tout contrôle calculé (erreur de chargement nommée sinon). Fuzz Python de 4 000 segments, clés jusqu'à 90° en 4D, contrôles jusqu'à la borne : rotation continue. Verifier de clôture sur `416c40991` : CONFIRMED (6 000 pistes acceptées, clés jusqu'à 179,9°, contrôles à 89,99°, pistes mixtes : aucun saut ; aucun contrôle calculé refusé). Son avis A1 (P3) : entre les deux courbes, l'écart peut atteindre environ 137° en 4D (pas 90°, ni 75° comme écrit d'abord), loin des 178° où la slerp extérieure changerait de branche ; ADR-0348 corrigé. Avis A2 (P4, reporté) : le test de continuité ne détecte que la mutation des trois slerp ensemble, pas d'une seule. Tests : refus (le scénario du verifier, 91° refusé, 89° lu) ; continuité sur 200 pistes tirées (clés jusqu'à 179°, contrôles à 89°), que la mutation des trois `Quaternion.Slerp` fait échouer ; l'ancien test à 170° est remplacé. ADR-0348 et doc corrigés.
  - Avis du verifier reportés : A1 (P4) sans lecteur (avant l'initialisation de la vidéo ou après sa libération), `Play()` d'une piste `linear` ou Hermite ne pose plus la caméra sur la clé 0, comme une piste `step` ; la piste finit à la mise à jour suivante. A2 (P4) le test de finitude des plans est redondant, sans effet.

---

## Phase 6 — Cadence d'affichage

### ✅ T6.1 — Réglages modifiables en cours de partie

- Objectif : `DisplaySettings` et `ApplyDisplaySettings` portent aussi le pas fixe ou variable, la cadence du pas fixe (`TargetElapsedTime`) et un plafond facultatif en pas variable (P6) ; appliqués sans redémarrage, persistés comme la VSync. Les valeurs par défaut restent celles d'aujourd'hui. ADR (numéro libre suivant, D10).
- Fichiers : `CasaEngineGame.cs`, `DisplaySettings.cs`, `DisplaySettingsPersistence.cs`, `ProjectSettings.cs` et `ProjectSettingsHelper.cs` si un champ de projet est ajouté (additif), ADR, `docs/engine/`, tests, démo (touche pour changer de mode dans `RenderInterpolationDemo`).
- Étapes :
  1. Lire ce que `DemosGame.cs:659-677` fait déjà du pas fixe pour ne pas le casser.
  2. Tests des réglages (lecture, écriture, valeurs par défaut).
  3. Démo : passer de pas fixe 60 Hz à 120 Hz, puis à pas variable avec et sans VSync, en cours de route, l'interpolation restant lisse.
- Validation : build, tests, démo ; 🧪 jusqu'à la vue de l'auteur.
- Commit : `feat(application): change the display rate settings at run time`
- Note (2026-12-14) : ADR-0349 (`Proposed`), indexé ; numéro réservé par la coordination le 2026-12-14.
  - Lu dans MonoGame 3.8.5.1 (`Game.Tick`, `TargetElapsedTime`, décompilé) : le pas fixe attend son pas par `Thread.Sleep(1)` tant qu'il reste 2 ms ou plus, puis boucle ; `TargetElapsedTime` doit être positif et au plus `MaxElapsedTime` (500 ms), sinon il lève. Le plafond (P6 (a)) suit la même règle.
  - `DemosGame.cs` (étape 1) : en mode mesure (`_frameStats`), il force `IsFixedTimeStep = false` à chaque mise à jour et note la VSync et le pas ; rien d'autre ne touche au pas. Inchangé.
  - API : `DisplayRateSettings` (pas fixe ou variable, `FixedStepsPerSecond`, `MaxFramesPerSecond`, validés) ; `DisplaySettings.Rate` facultatif (`null` avec l'ancien constructeur à quatre valeurs : appliquer ne touche pas la cadence, les appelants existants gardent leur comportement), `WithRate`, `WithVSync`. `ApplyDisplaySettings` applique la cadence sans redémarrage ni remise à zéro du périphérique, refuse un pas fixe plus long que `MaxElapsedTime` avant tout changement, et rend vrai si quelque chose a changé. Plafond : `FrameRateLimiter` (interne), appelé dans `EndDraw` après la présentation et sa mesure ; sans allocation.
  - Persistance : `ProjectSettings.FixedStepsPerSecond` et `MaxFramesPerSecond`, écrits seulement hors défaut, absents = défaut (jamais la valeur du projet précédent) ; le fichier des réglages d'affichage écrit les trois champs quand il y a une cadence, un champ absent vient du repli. Valeurs par défaut : celles d'aujourd'hui (pas du projet, 60, pas de plafond).
  - Tests : `DisplayRateSettingsTests` (valeurs, arrondi au tick, refus, fichier aller-retour, ancien fichier inchangé, champs partiels, fichier invalide, fichier de projet) et `FrameRateLimiterTests` (horloge factice : sans plafond, cadence tenue avec sommeil puis attente courte, réveil tardif rattrapé, retard de moins ou de plus d'une image, nouveau plafond, refus, sans allocation).
  - Revue par workflow (trois dimensions, contre-vérification, critique de complétude) avant le commit. Corrigé :
    - P2 : une cadence de projet ou de fichier sous 2 par seconde passait la validation puis faisait lever `Initialize` ou `LoadDisplaySettings` (MonoGame refuse un pas plus long que `MaxElapsedTime`). Un plafond sous 2 images par seconde ralentissait le temps du jeu (MonoGame borne l'écart d'une image à `MaxElapsedTime`). Le pas fixe et l'image du plafond doivent tenir dans `MaxElapsedTime` : refus dans `ApplyDisplaySettings` avant tout changement, remplacement signalé pour le projet (cadence par défaut) et pour le fichier (cadence courante).
    - P3 : `GetDisplaySettings().Rate` était reconstruite depuis `TargetElapsedTime` (60 relu 59,99988 : chaque nouvelle application signalait un changement, et le fichier de projet aurait gardé 59,99988) et perdait le plafond en pas fixe. La cadence appliquée est gardée telle quelle.
    - P2 (critique) : rien ne testait ce que fait `ApplyDisplaySettings` de la cadence. La logique passe dans `DisplayRateController` (interne), sur une interface de la boucle du jeu, testée sur une boucle factice qui valide comme MonoGame (`DisplayRateControllerTests` : application, relecture, aucun changement signalé à la seconde application, refus sans aucun changement, borne de 500 ms admise, remplacement). Les tests ne peuvent pas créer de `CasaEngineGame` (un seul `Game` par processus, pris par l'hôte GPU).
    - P3 : le test du réveil tardif n'en provoquait aucun ; il en provoque et vérifie que l'image suivante rattrape et que les échéances ne dérivent pas.
    - P4 : allocation par image dans le texte de la démo (cadence mesurée écrite en entier).
    - Mutations : échéance recalculée depuis le réveil, changement toujours signalé, plafond non vérifié : chacune fait échouer au moins un test.
    - Reporté (P4) : `display-rate.md` cite comme vérifié un commit d'avant le code, comme les autres pages d'un chantier en cours ; à reprendre à la recette.
  - Démo : M dans `RenderInterpolationDemo` (pas fixe 60, 120, variable avec VSync, sans, sans plafonné à 75) ; `CASAENGINE_DEMO_DISPLAY_RATE_CYCLE` change de mode seul et note la cadence mesurée. Mesuré sur un écran à 100 Hz, 3 s par mode : 60,0 / 99,9 (pas fixe 120 avec VSync : dessin à la cadence de l'écran) / 100,4 / 2 198,7 / 75,0 images par seconde, 15 pas de logique par seconde dans chaque mode, aucune erreur. Le lissage dans chaque mode reste à voir par l'auteur.
  - Suite complète : 12 235 sur 12 237, les deux échecs étant des tests instables connus (`CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, `OpenAlCallbackDeviceLossTests`), qui passent seuls. Les deux solutions compilent ; contrôle de la doc : 0 violation.
  - Vue de l'auteur (2026-12-14) : « Fluide partout », dans les six modes de M.

---

## Phase 7 — Recette et fin

### ✅ T7.1 — Recette de l'auteur

- Objectif : l'auteur regarde `RenderInterpolationDemo`, `CutsceneManualClockDemo` et `Projects/VideoCameraTrackSample`, avec et sans interpolation, dans les modes de cadence.
- Validation : accord de l'auteur ; ADR-0350 et les deux autres restent `Proposed` jusqu'à sa décision.
- Commit : `docs(plan): record the acceptance of render interpolation`
- Note (2026-12-14) : l'auteur a vu `RenderInterpolationDemo` dans les six modes de cadence (« Fluide partout »), puis `CutsceneManualClockDemo` et `Projects/VideoCameraTrackSample`, lancés sans erreur, et a accepté la recette (« Recette acceptée »). ADR-0350, ADR-0348 et ADR-0349 passent `Accepted`. `display-rate.md` est vérifiée contre `17034bc61` (le report P4 de T6.1 est levé).

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| P1 | **Réglé : (a).** **Où interpoler.** (a) **Recommandé** : dans `LocalTransform` des racines attachées, pendant une portée de rendu ouverte autour de tout le dessin ; tout lecteur passe par `LocalTransform`, donc les chemins de dessin suivent sans être touchés, sauf `RenderProjectionComponent` à dérivation non identité, refusé (T2.3). Le code de jeu qui tourne dans le dessin (`GameplayProxy.Draw`, composants dessinés, `AfterRenderPipeline`, interface) voit la transform de rendu, et une garde en `DEBUG` interdit d'y écrire une transform. (b) À chaque lecteur de dessin, par une nouvelle propriété `RenderWorldMatrix` : plus explicite, mais une vingtaine de fichiers à toucher et un chemin oublié reste saccadé. | T2.2 |
| P2 | **Réglé : (a).** Pendant un fondu enchaîné ou avec un graphe d'animation, le temps de rendu donné est ignoré et la pose logique sert : (a) **recommandé**, (b) échantillonner aussi les deux clips du fondu au temps de rendu. | T3.2 |
| P3 | **Réglé : (a).** La culture reste sur les boîtes logiques (un pas d'écart au plus) : (a) **recommandé**, (b) élargir les boîtes des entités attachées. | T2.3 |
| P4 | **Réglé : (a).** Les particules émettent à la position logique, à la mise à jour : (a) **recommandé**, (b) les émettre à la position interpolée. | T0.1 |
| P5 | **Réglé : (a).** **Rotation des clés Hermite.** (a) **Recommandé** : quaternion par clé, interpolation sphérique cubique (SQUAD) avec tangentes calculées, ou données en quaternions facultatifs ; garde le roulis et le format de clé actuel. (b) Point visé et vecteur haut par clé, Hermite par composante : plus lisible, sans roulis. | T5.2 |
| P6 | **Réglé : (a).** Plafond de cadence en pas variable : MonoGame n'en a pas. (a) **Recommandé** : attente dans la boucle du jeu jusqu'à l'échéance (`Thread.Sleep` puis attente active courte) ; (b) pas de plafond, seulement la VSync. | T6.1 |

## Hors périmètre

- Le menu d'options d'un jeu qui exposera la cadence.
- Un éditeur des clés de piste caméra (ADR-0266) ; une piste Hermite s'édite en texte.
- L'interpolation des sprites animés 2D et des tilemaps animées (aucune demande).
- Les fondus et effets plein écran, qui ne sont pas des transformations.
