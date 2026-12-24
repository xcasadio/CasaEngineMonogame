# Design

## Context

Voir `proposal.md` (Why) pour le besoin. État du moteur au commit `77bbb39fd` de `main`, vu dans le code :

- **Frise et horloge.** Les actions sont des coroutines (`CutsceneActionCoroutineFactory.ExecuteAction`, `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:36`). Les gestes suivent l'horloge de lecture `CutsceneDirector.PlayElapsedSeconds` (`CutsceneDirector.cs:180`), avancée après la mise à jour des coroutines (`AdvancePlayClock`, `CutsceneDirector.cs:706-723`) ; sur l'horloge avancée par le jeu, la progression se compte en pas (`GestureProgress`, `CutsceneActionCoroutineFactory.cs:1034-1037` ; ADR-0304). `At` dans un `Parallel` donne des instants absolus (`AtCutsceneActionData.cs`, `CutsceneActionCoroutineFactory.cs:739-758`).
- **Gestes de transform.** `MoveBy`, `MoveRelative`, `FaceEntity`, `RestoreTransform` (`CutsceneActionCoroutineFactory.cs:576-725`) : un segment, linéaire, valeur finale exacte, entité laissée où elle est à l'arrêt. Refusés si l'entité a un `CharacterControllerComponent` ou un corps dynamique (`GetTransformDriverReason`, `CutsceneActionCoroutineFactory.cs:1634-1657`, appelé en `:1719`, `:1792`, `:1868`, `:1908` ; ADR-0303 P8).
- **MoveTo.** Requête du système de mouvement (`CutsceneActionCoroutineFactory.cs:51-69`, `:1401-1430` ; `CharacterMotionSystem.MoveTo`, `CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs:85-102`) : une intention de mouvement (`CharacterMotionCommand`, `CharacterMotionCommand.cs:32-40`), la vitesse et l'accélération des réglages (`CharacterControllerComponent.cs:827-829`). Pas d'instant d'arrivée.
- **Ordre de mise à jour.** Les coroutines des cinématiques tournent avant le système de mouvement des personnages, dans la même mise à jour du monde (`WorldRuntimeSystems.Update`, `CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs:78-113`).
- **Contrôleur.** `Teleport(Vector3)` pose la racine, appelle `Stop()` (intention et `Velocity` à zéro, `CharacterControllerComponent.cs:469-481`), annule un déplacement externe et reprend le triangle sous l'entité (`CharacterControllerComponent.cs:668-671`, `CharacterControllerComponent.WalkMesh.cs:88-101`, `:162-170`). En mode `HeadingDeflect`, l'orientation n'est écrite que si l'intention n'est pas nulle (`CharacterControllerComponent.WalkMesh.cs:433-462`).
- **Déplacement externe.** `BeginExternalMove` (`CharacterControllerComponent.WalkMesh.cs:126-144` ; `CharacterExternalMove`, `CasaEngine/Framework/Scene/CharacterMotion/CharacterExternalMove.cs` ; ADR-0271) donne la position à un déplacement du moteur (`JumpMove`, `LadderMove`) et publie `Velocity` = déplacement / pas (`CharacterControllerComponent.WalkMesh.cs:498-519`). Hiérarchie fermée, et **réservé au mode `HeadingDeflect`** avec un maillage de triangles (`:129-134`).
- **Événements.** `Event` émet `CutsceneDirector.EventRaised` par `RaiseEvent` (`CutsceneActionCoroutineFactory.cs:506-514`, `CutsceneDirector.cs:725-745`) ; la notification porte l'`EventCutsceneActionData` qui l'a émise (`CutsceneEventNotification.cs:6-22`). `WaitSignal` attend un signal du jeu (ADR-0344, `CutsceneDirector.Signal`, `CutsceneDirector.cs:194`).
- **Son sur une entité.** `PlaySound` peut jouer à la position d'une entité ou d'un os, et la suivre (`PlaySoundCutsceneActionData.cs:53-72` ; ADR-0303 P6, ADR-0317). Une seule ressource son par action : pas de tirage entre variantes.
- **Pistes à clés existantes.** `Vector3AnimationTrack` (`CasaEngine/Framework/Animations/Vector3AnimationTrack.cs`) et `AnimationEventTrack` (`AnimationEventTrack.cs`) servent aux clips d'animation, pas aux cinématiques. `CameraTrackAsset` compte en images (`CameraTrackKey.Frame`, `CasaEngine/Framework/Scene/Cameras/CameraTrackAsset.cs:47-60`). `FollowPathSteeringBehaviorRuntime` suit des points sans instants (`CasaEngine/Framework/AI/Navigation/FollowPathSteeringBehaviorRuntime.cs`).
- **Spec.** `openspec/specs/cutscene-actions/spec.md` annonce 32 types ; `CutsceneActionTypes.cs` en déclare 33 (avec `WaitSignal`). Le changement en cours `add-sprite-scale-rotation-tween` modifie la même exigence (34 types, sans `WaitSignal`).

### Comparaison avec les moteurs de référence

| Moteur | Ce qui couvre le besoin | Source |
|---|---|---|
| Unity Timeline | Une piste d'animation enregistre des clés de position et de rotation à l'instant de la tête de lecture (« Infinite clip »). Les pas : des Signal Emitters posés sur la piste, reliés par un Signal Asset à un Signal Receiver qui joue le son. | https://docs.unity3d.com/Packages/com.unity.timeline@1.8/manual/wf-record-anim.html, https://docs.unity3d.com/Packages/com.unity.timeline@1.8/manual/wf-signals.html (« Use markers and signals for footsteps ») |
| Unity Cinemachine | Spline Cart : un objet fixé à une spline, sa position en nœud, distance ou valeur normalisée, à clés ou à vitesse fixe. Pas d'instant par point. | https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineSplineCart.html |
| Unreal Sequencer | Event Track : un Trigger event par clé, une fois ; un Repeater à chaque image d'une section ; lié à un Event Endpoint du Director Blueprint, avec paramètres. La page officielle de la piste de transform n'a pas pu être lue (rendu côté client) : rien n'est affirmé ici sur elle. | https://dev.epicgames.com/documentation/en-us/unreal-engine/cinematic-event-track-in-unreal-engine |
| Godot | `Animation` : pistes `TYPE_POSITION_3D`, `TYPE_ROTATION_3D`, `TYPE_METHOD` (« Calls functions with specified arguments at each key »), interpolation `NEAREST`, `LINEAR`, `CUBIC`… `PathFollow3D` : un point d'un `Path3D` selon une distance (`progress`), `rotation_mode`, `loop`, `cubic_interp`. | https://docs.godotengine.org/en/stable/classes/class_animation.html, https://docs.godotengine.org/en/stable/classes/class_pathfollow3d.html |

Lecture : le besoin « points à des instants » correspond aux clés de position (Unity, Godot), et « événements sur les points » aux marqueurs d'événement (Signal Emitters, Event Track, piste de méthode). `PathFollow3D` et Spline Cart paramètrent par la distance, pas par l'instant : ils ne couvrent pas seuls le besoin.

## Goals / Non-Goals

**Goals :**

- Une action de données, `FollowPath`, qui tient les instants des points à la cadence près, quelle que soit la cadence des mises à jour.
- Des événements sur les points par le canal d'événements existant, sans nouvelle API publique côté jeu.
- Un chemin accepté sur une entité à contrôleur de personnage, quel que soit son mode de déplacement.
- Aucune allocation par mise à jour pendant le suivi.

**Non-Goals :**

- Interpolation courbe (Catmull-Rom, Bézier), paramétrage par distance ou par vitesse, boucle du chemin.
- Composant de chemin réutilisable dans la scène (équivalent de `Path3D`) et asset de chemin séparé.
- Collisions pendant le chemin : le chemin est autoritaire (comme une piste de transform).
- Tirage aléatoire de sons ; actions arbitraires sur les points (voir Q3).
- Publication par le contrôleur d'une vitesse de locomotion pendant le chemin (voir Q5).
- Toute modification de `MoveTo`, `MoveBy` ou de la règle P8 de l'ADR-0303 pour les autres gestes.

## Decisions

- **D1. Une action, points en ligne.** `FollowPath` porte ses points dans le fichier `.cutscene`, comme `MoveBy` porte son décalage. Alternative écartée : un asset de chemin ou un composant de scène, qui demanderait un nouveau format et une référence de plus, sans besoin exprimé.
- **D2. Instants absolus depuis le début de l'action, interpolation linéaire.** Même convention que `At` dans un `Parallel` : chaque point est calculé depuis le début, sans cumul d'erreur. La position à un instant est une fonction pure des points et de l'instant (testable sans monde). Le point final est posé exactement, comme les autres gestes.
- **D3. Événements réutilisant `EventCutsceneActionData`.** L'`event` d'un point est chargé en `EventCutsceneActionData` (nom, texte libre, erreurs de format) et émis par `CutsceneDirector.RaiseEvent`. La notification existante porte donc l'action d'événement du point ; seule sa documentation XML change (« l'action Event qui l'a émise, ou l'événement d'un point de FollowPath »). Le jeu répond comme à un `Event` ; pour un son de pas, il choisit et joue le son. Alternative écartée : un nouveau type de notification, qui obligerait chaque jeu à s'abonner à un second événement.
- **D4. Pose par le contrôleur via `Teleport`.** Sur une entité à `CharacterControllerComponent`, chaque mise à jour appelle `Teleport(position)` : la racine est posée, le triangle sous l'entité est repris, l'intention est remise à zéro. Cela fonctionne dans les trois modes (`Footprint`, `TriangleMover`, `HeadingDeflect`), sans changer l'API du contrôleur. Alternatives écartées : `BeginExternalMove` avec un nouveau déplacement temporisé (réservé à `HeadingDeflect`, `CharacterControllerComponent.WalkMesh.cs:129-134`) ; `Move(displacement)` avec collisions (un mur décalerait les instants) ; une intention vers le point suivant (pas d'instant garanti). La mise à jour du contrôleur qui suit (même image, `WorldRuntimeSystems.cs:112`) peut encore toucher la hauteur (gravité, accroche au sol) : la tâche 2.2 la mesure dans chaque mode, et s'arrête en ⚠️ si l'écart n'est pas nul (Q2).
- **D4 bis. Repli de Q2 appliqué (mesure de la tâche 2.2, 2026-12-23).** Dans un monde complet (`World.Update`, coroutines puis système de mouvement), avec une gravité de 20 et des pas de 0,25 s, la pose par `Teleport` seule ne tient pas : en `Footprint` et `TriangleMover`, la mise à jour du contrôleur qui suit fait descendre l'entité de 1,25 par mise à jour (gravité) ; en `HeadingDeflect`, `Teleport` pose la racine sur le plan du triangle (écart jusqu'à 1,5 pour un point à 1,5 au-dessus du sol). Le repli (b), approuvé d'avance par l'auteur, est donc appliqué : le contrôleur passe en `Disabled` pendant le chemin et retrouve à la fin le mode qu'il avait (sauf si un autre appelant l'a changé entre-temps) ; `Teleport` reste appelé à chaque mise à jour pour que le contrôleur garde son triangle, puis la position complète du chemin est réécrite (Q7). Écart mesuré après le repli : 0 dans les trois modes, au sol et au-dessus. Le mode est rendu par le `finally` de la coroutine ; pour une lecture arrêtée, cela arrive à la mise à jour suivante des coroutines de son directeur (libération paresseuse de `CoroutineManager`), avant le système de mouvement de la même mise à jour du monde.
- **D5. Corps dynamique refusé.** La règle P8 de l'ADR-0303 reste vraie pour un corps dynamique, qui recopie sa pose à chaque mise à jour. Le refus réutilise la partie « corps dynamique » de `GetTransformDriverReason`, sans changer ce que voient les autres gestes.
- **D6. Orientation par la règle de `FaceEntity`.** `orient` `Path` applique à chaque mise à jour le lacet qui amène l'axe avant projeté sur la direction horizontale du segment en cours, plus le décalage, sans lissage (Q4). Le changement de cap est donc instantané à chaque point.
- **D7. Bloquante, comme `MoveBy`.** Elle se termine à `seconds` ; un `Parallel` ou un `At` permet de jouer autre chose pendant le chemin. Pas de champ `wait`.
- **D8. Les deux horloges.** Sur l'horloge du monde, l'instant est `PlayElapsedSeconds - début` ; sur l'horloge avancée par le jeu, pas écoulés / pas par seconde, comme `GestureProgress`. `FollowPath` n'est pas ajouté à `GetWorldTimeReason` (`CutsceneDirector.cs:564-582`).
- **D9. Chemin chaud.** Les points sont copiés une fois au démarrage dans un tableau ; la coroutine garde l'indice du segment courant et l'indice du prochain événement ; aucune LINQ, closure ni liste temporaire par mise à jour.
- **D10. ADR.** Un ADR « A cutscene can move an entity along a timed path » consigne D1 à D8. Son numéro est le prochain libre au moment de l'implémentation (0345 sur `main` à `77bbb39fd`, à revérifier contre les branches en cours).

## Risks / Trade-offs

- [La mise à jour du contrôleur après la pose change la hauteur ou la position en mode `Footprint` ou `TriangleMover`] → mesure par test dans chaque mode (tâche 2.2), arrêt en ⚠️ et question à l'auteur si l'écart n'est pas nul.
- [`Teleport` remet `Velocity` à zéro : un arbre de mélange piloté par la vitesse lit 0 pendant le chemin] → documenté ; le clip de marche se joue par `PlayClip` en parallèle (Q5).
- [Événements émis à l'instant de la mise à jour, pas à l'instant exact du point] → même précision que `Event` dans un `At` ; `ElapsedSeconds` de la notification donne l'horloge réelle ; documenté.
- [L'exigence « Jeu d'actions reconnues » reste à « exactement 32 types » après archivage, alors que le code en a 33 aujourd'hui (`WaitSignal`) et en aura 34] → ce changement ne la modifie pas (Q11) ; l'écart est préexistant et signalé à l'auteur.
- [Changement de cap brusque à chaque point avec `orient` `Path`] → choix assumé en v1 (Q4) ; un lissage serait un champ additif.

## Migration Plan

Changement additif : aucun fichier existant ne change de sens, aucune migration. Retour arrière : retirer le type ; un fichier qui l'utilise serait alors lu comme action inconnue et refusé par la validation (exigence « Type d'action inconnu »).

## Open Questions

Chaque question porte ma recommandation.

**Décision de l'auteur du 2026-12-23.** Le changement est approuvé et lancé ; chaque question reçoit la réponse recommandée :

- Q1 : le nom est `FollowPath`.
- Q2 : (a), l'entité à contrôleur est posée par `Teleport` à chaque mise à jour, contrôleur laissé dans son mode. Repli (b), désactiver le contrôleur pendant le chemin, seulement si la mesure de la tâche 2.2 l'exige.
- Q3 : (a), un nom et un texte par point.
- Q4 : (a), cap instantané par segment.
- Q5 : aucune vitesse publiée par le contrôleur pendant le chemin.
- Q6 : (a), coordonnées du monde.
- Q7 : le chemin impose la position complète, hauteur comprise.
- Q8 : (a), points en lecture seule dans l'éditeur (nombre, durée), édités dans le fichier.
- Q9 : le sample est `Projects/WalkMeshSample`.
- Q10 : oui, même règle d'échec que les gestes (`ResolveEntity`).
- Q11 : un petit changement OpenSpec séparé découpe l'exigence « Jeu d'actions reconnues » et y ajoute `WaitSignal` ; il est écrit et exécuté dans un commit à part.


- **Q1. Nom de l'action.** `FollowPath`, `MoveAlongPath` ou `TimedPath` ? **Recommandation : `FollowPath`**, proche de `PathFollow3D` et du vocabulaire des autres actions (verbe + objet).
- **Q2. Pose sur un contrôleur de personnage.** (a) `Teleport` à chaque mise à jour, contrôleur laissé dans son mode ; (b) contrôleur passé en `Disabled` pendant le chemin, mode rétabli à la fin ; (c) nouveau déplacement externe temporisé (seulement `HeadingDeflect`). **Recommandation : (a)**, valable dans tous les modes, sans API nouvelle ; si la mesure de la tâche 2.2 montre un écart après la mise à jour du contrôleur, revenir vers l'auteur avec (b).
- **Q3. Forme des événements sur les points.** (a) un événement nom + texte par point (D3) ; (b) une liste d'actions instantanées par point (`PlaySound`, `Event`…), comme une piste de méthode de Godot. **Recommandation : (a)** ; (b) est additive plus tard, et un son à variantes reste de toute façon du ressort du jeu.
- **Q4. Orientation.** (a) cap instantané par segment ; (b) rotation lissée sur une durée (`turn_seconds`). **Recommandation : (a)** en v1, (b) additif si un besoin le demande.
- **Q5. Vitesse publiée par le contrôleur pendant le chemin.** Faut-il que `Velocity` (et donc la locomotion) reflète la vitesse du chemin ? Cela demanderait une API nouvelle sur `CharacterControllerComponent`. **Recommandation : non en v1** ; le clip de marche se joue par `PlayClip`.
- **Q6. Coordonnées des points.** (a) monde ; (b) relatives à la position de départ de l'entité ; (c) au choix par un champ. **Recommandation : (a)**, comme `MoveTo.destination` ; (c) additif plus tard.
- **Q7. Hauteur.** Le chemin impose-t-il la position complète (hauteur comprise), ou seulement la position horizontale, la hauteur restant au contrôleur ? **Recommandation : la position complète**, comme une piste de transform ; à revoir selon la mesure de Q2.
- **Q8. Édition des points dans l'éditeur.** L'inspecteur sait éditer des champs simples et des listes de textes (`CutsceneActionPropertyEditor.cs:286-302`, `TextList` en `:359`), pas une liste d'objets. (a) points visibles en lecture seule (nombre, durée), édités dans le fichier ; (b) éditeur de liste de points dans ce changement. **Recommandation : (a)** dans ce changement, (b) dans un changement d'éditeur dédié.
- **Q9. Sample.** `Projects/WalkMeshSample` (contrôleur de personnage, pas encore de cinématique) ou `Projects/SkinnedAnimationSample` (cinématiques, pas de contrôleur) ? **Recommandation : `WalkMeshSample`**, pour montrer le cas à contrôleur, avec un pas sonore par événement capté par le sample.
- **Q10. Entité sans racine ou rôle non lié.** Même règle d'échec que les gestes (erreur qui nomme l'entité, échec de la lecture) ? **Recommandation : oui**, par `ResolveEntity` comme `MoveBy`.
- **Q11. Exigence « Jeu d'actions reconnues ».** Elle annonce 32 types alors que `CutsceneActionTypes.cs` en déclare 33 (`WaitSignal`, ADR-0344, n'y est pas). La modifier pour y ajouter `FollowPath` dépasse 500 caractères, ce que `openspec validate --strict` refuse, et les règles d'OpenSpec interdisent de raccourcir ou de découper une exigence existante sans demande. Ce changement ajoute donc une exigence « Type d'action FollowPath » à part. **Recommandation :** un petit changement de spec dédié, sur demande de l'auteur, qui découpe « Jeu d'actions reconnues » (une exigence pour la règle, la liste dans un scénario) et y ajoute `WaitSignal` ; à coordonner avec `add-sprite-scale-rotation-tween`, qui modifie la même exigence.
- **Q12 (ouverte, 2026-12-23, tâche 4.1). Axe avant dans un monde Z vers le haut.** `orient` `Path` suit la règle de `FaceEntity` (D6) : l'axe avant est l'axe local `Vector3.Forward` (-Z), projeté sur le plan horizontal du monde (`ResolveUp`, la verticale de la politique d'espace). Dans `WalkMeshSample` (`identity_3d_z_up`), le contrôleur oriente les boîtes autour de +Z, donc leur axe avant reste vertical et l'action échoue à son départ. Mesuré en lançant le sample avec `orient: Path` : `FollowPath: the forward axis of entity 'player' is parallel to the vertical axis of the world, so no turn about it can orient the entity along the path.` `FaceEntity` a la même limite. Le sample est livré sans `orient`. Choix possibles : (a) garder la règle, et le sample sans orientation (l'orientation reste couverte par les tests, dans un monde Y vers le haut) ; (b) un champ additif `forward_axis` sur `FollowPath` et `FaceEntity` (format, ADR) ; (c) un axe avant fourni par la politique d'espace (+Y pour un monde Z vers le haut), ce qui change aussi `FaceEntity`. **Recommandation : (a) pour ce changement, puis (b) dans un changement dédié s'il faut orienter une entité dans un monde Z vers le haut** : c'est le réglage par entité d'Unity (`transform.forward` fixe, avec un modèle importé tourné), sans changer le comportement des gestes existants.
