# Plan agent IA — Point d'un plan de caméra ancré sur l'autre point du même plan, et orbite autour d'un centre qui bouge

Demande de l'auteur du 2026-12-22 : « Un plan moteur de caméra permet à la caméra de tourner autour d'un point de visée qui bouge, comme l'orbite de Cinemachine dans Unity. » **Plan approuvé le 2026-12-22 par le coordinateur, sur délégation de l'auteur, après la vérification indépendante (APPROVE avec réserves R1 à R7, appliquées dans cette révision).** Les points ouverts sont pris à leur recommandation, et O11 en (a). Le lancement est ordonné par l'auteur dès le plan corrigé et O3 reçu ; O3 est reçu (2026-12-22, ci-dessous) : l'exécution est lancée par le coordinateur dans une tâche à part. Décision à écrire : **ADR-0360** (réservée).

Réponse de l'auteur à O3 (2026-12-22), mot pour mot : « Toujours l'image en cours (Recommandé) — Le moteur pose toujours le point de visée avant la caméra, comme un moteur moderne. »

Réponse de l'auteur à O11 (2026-12-22), mot pour mot : « Case « s'arrêter » (Recommandé) — Une case « s'arrêter à la fin de l'orbite » sur l'orbite elle-même, décochée par défaut. Une seule action, sans calcul à la main. »

Lancement de l'exécution ordonné par l'auteur le 2026-12-22, mot pour mot : « Oui, lance — L'exécution démarre dès que le plan est corrigé. La recette se fera sur captures. » Exécution en cours depuis le 2026-12-22 sur `chantier/camera-shot-relative-point`, tête `4b77ff809` au lancement.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Un `CameraShot` (ADR-0328) pose l'œil et le focus d'une caméra. Chaque point a une ancre (position fixe, entité, os, centre de plusieurs entités) plus un décalage. Aucune ancre ne lit l'autre point du même plan. Le cas à couvrir :

- le focus glisse vers un os d'une entité pendant 18 à 37 pas (transition `linear` vers une ancre d'os) ;
- pendant ce glissement, l'œil décrit une orbite autour du **focus courant** : un angle qui avance d'un pas constant, un rayon horizontal qui varie linéairement, une hauteur qui varie linéairement ;
- la hauteur de l'orbite est une hauteur du monde : elle ne suit pas la hauteur du focus ; seuls les deux axes horizontaux suivent le centre ;
- à la fin de l'orbite, l'œil s'arrête là où il est (il ne suit plus le focus).

Ce chantier livre :

1. une ancre nouvelle de l'œil, `relative_to: "focus"` : le centre est la valeur courante du focus de la même caméra, lue au même pas, après la pose du focus ;
2. une option d'ancre, `anchor_height: false` : l'ancre ne donne pas de hauteur (sa composante le long de l'axe haut du monde est retirée), le décalage donne une hauteur du monde ;
3. un décalage en orbite, `orbit` : angle autour de l'axe haut, rayon horizontal, hauteur, chacun avec une vitesse constante, pendant une durée ; l'orbite se calcule à chaque pas autour du centre courant ; la case `orbit.hold_at_end` (décochée par défaut, réponse de l'auteur à O11) arrête le point là où il est à la fin de l'orbite, dans la même action ;
4. le format, la validation, l'inspecteur, le résumé, une démo, les tests, la documentation et l'ADR-0360.

Ce qu'il ne livre pas est dans « Hors périmètre ».

## Équivalent moderne

**Règle moderne** (règle de l'auteur du 2026-12-22, transmise par le coordinateur). Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

- **Unity, Cinemachine.** [Orbital Follow](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineOrbitalFollow.html) (Cinemachine 3) place la caméra sur une surface autour de sa cible suivie (*Tracking Target*), réglée par trois axes : *Horizontal Axis* (rotation autour de l'axe Y), *Vertical Axis* et *Radial Axis* (distance) ; deux styles, *Sphere* et *Three Ring* ([API](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/api/Unity.Cinemachine.CinemachineOrbitalFollow.html)). Les valeurs des axes sont pilotées par une entrée ou par une animation. La cible est relue à chaque mise à jour : l'orbite tourne autour d'une cible qui bouge. Son prédécesseur, [Orbital Transposer](https://docs.unity3d.com/Packages/com.unity.cinemachine@2.9/manual/CinemachineBodyOrbitalTransposer.html) (Cinemachine 2, déprécié en 3), garde un *Follow Offset* autour de la cible dans l'espace choisi par *Binding Mode* (dont *World Space*), avec un cap (*Heading*, *Bias* en degrés). **Inconnue** : je n'ai pas trouvé, dans Cinemachine, de verrou documenté d'un seul axe de la cible suivie (hauteur du monde, x et z suivis).
- **Unreal.** [`USpringArmComponent`](https://docs.unrealengine.com/4.27/en-US/API/Runtime/Engine/GameFramework/USpringArmComponent/) : la caméra au bout d'un bras de longueur `TargetArmLength`, attaché à la cible, avec `TargetOffset` en espace monde et des drapeaux `bInheritPitch`, `bInheritYaw`, `bInheritRoll`. [`ACameraRig_Crane`](https://dev.epicgames.com/documentation/unreal-engine/API/Runtime/CinematicCamera/ACameraRig_Crane?lang=en-US) : `CraneYaw`, `CranePitch` et `CraneArmLength`, que Sequencer anime par clés ([Camera Rig Crane](https://docs.unrealengine.com/4.26/AnimatingObjects/Sequencer/HowTo/CameraRigCrane), [jibs et dollies](https://dev.epicgames.com/documentation/unreal-engine/camera-jibs-and-dollies-in-unreal-engine?lang=en-US)). Le rig attaché à un acteur qui bouge donne une orbite autour d'un centre qui bouge. [Camera Rig Rail](https://docs.unrealengine.com/4.27/AnimatingObjects/Sequencer/Cameras/CameraRigRail) suit un rail, sans rapport avec ce cas.
- **Godot.** Le cœur n'a pas de caméra virtuelle : on obtient l'orbite par un nœud pivot (`Node3D`) placé sur la cible et tourné par une animation ou un script, la caméra étant son enfant au bout d'un bras ; [`RemoteTransform3D`](https://docs.godotengine.org/en/4.2/classes/class_remotetransform3d.html) pousse la position ou la rotation d'un nœud vers un autre, avec `update_position`, `update_rotation` et `use_global_coordinates`. L'extension [Phantom Camera](https://phantom-camera.dev/follow-modes/overview) a des modes de suivi et un verrou d'axes du suivi, `follow_axis_lock` (X, Y, Z et leurs combinaisons en 3D). **Réserve** : la page de Phantom Camera ne nomme pas son accesseur de la même façon partout (`set_follow_lock_axis` contre `set_follow_axis_lock`) ; seul le principe est repris ici.

**Conclusion pour CasaEngine.** Le geste commun est : une position relative à une cible relue à chaque mise à jour, exprimée en coordonnées d'orbite (angle autour de l'axe haut, rayon, hauteur), dont les valeurs sont animées. CasaEngine le fait dans le plan de caméra existant, sans nœud pivot : l'œil prend pour cible le focus courant (comme le *Tracking Target* de Cinemachine, mais ici c'est l'autre point du plan), avec un verrou de hauteur (comme `follow_axis_lock` de Phantom Camera) et un décalage d'orbite à vitesses constantes (comme les axes d'Orbital Follow ou les clés de `CraneYaw` et `CraneArmLength`). **Écart assumé** : les axes de l'orbite avancent à vitesse constante pendant une durée, et non selon une courbe libre ; la loi d'arrivée reste la transition du point (`cut`, `linear`, `ease`, `damp`). Une courbe par axe viendrait plus tard si un cas la demande.

## État vérifié du dépôt (2026-12-22)

- Base `main` local `a065f1ec1`. Branche `chantier/camera-shot-relative-point`, worktree `D:/development/repo/CasaEngineMonogame-camera-orbit`. Arbre propre à la création.
- **Pas d'orbite dans les plans.** ADR-0328, *Consequences* : « Known limits: no orbit (open point O1) ». Le plan d'origine, [cutscene-camera-shots-tasks.md](cutscene-camera-shots-tasks.md) (O1), l'avait laissée « à ajouter seulement si un cas d'usage les demande ». `rg -i orbit CasaEngine/Framework/Cutscenes` ne trouve rien.
- **L'orbite qui existe ailleurs ne sert pas ici.** `OrbitCameraComponent` (ADR-0148, `CasaEngine/Framework/Scene/Entities/Components/OrbitCameraComponent.cs:9-20`) pose la caméra de son entité depuis une cible fixe, une distance, un lacet et un tangage en radians, et « possède la pose » : il écrase toute pose écrite par ailleurs à sa prochaine écriture. Il sert à la vue de l'éditeur et des démos, piloté par la souris ; un plan de caméra est un autre écrivain de la même caméra.
- **Ancres d'un point.** `CameraShotPointData` (`CasaEngine/Framework/Cutscenes/CameraShotCutsceneActionData.cs:32-73`) : `Position`, `Target` (+ `Bone`), `Targets` (moyenne des racines), `Offset` en axes du monde, `Follow`, `OffsetScaleParameters`, `OffsetTurnParameter`, `OffsetAddParameters`, `Transition`. Le validateur veut exactement une source parmi `position`, `target`, `targets` (`CutsceneValidator.cs:563-568`).
- **Le décalage est résolu une fois**, au départ de l'action (`TryResolveShotOffset`, `CutsceneActionCoroutineFactory.cs:1480`, puis `TryResolveAnchorOffset`, `:1497` : échelle par axe, rotation autour de l'axe haut en degrés, ajout). Il est ensuite constant (`CameraShotPointState._offset`, `CameraShotRuntime.cs:19`). Rien n'anime un décalage pendant un plan.
- **Lecture d'une ancre** (`CameraShotPointState.Advance`, `CameraShotRuntime.cs:88-163`) : une fois par passe (`_lastTick`), l'ancre est relue si `follow` (sinon gardée), la cible du point est `anchor + _offset` (`:126`), puis la transition avance : temps écoulé `(tick - StartTick) / StepsPerSecond` sur une horloge pilotée par le jeu (`:141`). Une source perdue garde sa dernière valeur avec un seul avertissement (`:109-124`). Les os passent par `CameraAnchorPose` quand l'échantillon au pas existe (ADR-0333, `:184-194`).
- **Ordre de pose.** `CameraShotRuntime.Pose` avance l'**œil puis le focus** (`CameraShotRuntime.cs:311-312`), puis oriente la caméra de l'œil vers le focus et garde la cible (`SetKeptTarget`, `:329`). `Install` remplace l'œil puis le focus (`:269-273`) ; un point remplacé est d'abord avancé au pas de départ du nouveau, qui part de sa valeur (`Replace`, `:275-291`). Les deux points sont indépendants : l'ordre ne change rien aujourd'hui.
- **Phase de pose.** `CutsceneDirector.Step` : coroutines, `PoseDrivenCameraTracks`, `PoseCameraShots`, `AdvanceEffects` (`CutsceneDirector.cs:223-227`). Un directeur avancé par le monde pose à la fin de la mise à jour du monde (`WorldRuntimeSystems.PoseCameraShots`, `WorldRuntimeSystems.cs:218`). `PoseCameraShots` n'alloue rien (`CutsceneDirector.cs:898-930`) ; test `ThePose_DoesNotAllocate` (`CasaEngine.Tests/Cutscenes/CameraShotCutsceneActionTests.cs:602`).
- **Un plan par caméra, deux points remplaçables séparément** (P1 d'ADR-0328) : une séquence peut mener le focus et une autre l'œil, en parallèle. Le focus courant d'une caméra est donc `CameraShotRuntime.Focus.Current`, quelle que soit l'action qui l'a posé, sinon la cible gardée par la caméra (`PerspectiveCameraComponent.KeptTarget`, P5).
- **Attente de l'action** : `wait: true` attend le plus long des `seconds` des lois `linear` et `ease`, puis la fin des lois `damp` (`CutsceneActionCoroutineFactory.cs:417-443`).
- **Format.** `SaveCameraShotPoint` n'écrit une clé que si elle diffère de son défaut (`CutsceneAssetJsonSerializer.cs:870-950`) ; `ReadCameraShotPoint` range les erreurs sous `eye.<clé>` ou `focus.<clé>` (`:974-1000`). Un objet imbriqué existe déjà (`blend`).
- **Éditeur.** Les lignes d'un point sont construites une fois pour l'œil et une fois pour le focus (`AddCameraShotPointRows`, `CasaEngine.EditorServices/Cutscenes/CutsceneActionPropertyEditor.cs:340-355`) ; un point laissé à ses valeurs par défaut est retiré (`IsDefaultCameraShotPoint`, `:404-417`). Résumé : `CutsceneActionSummary.cs:55,83-100`. Document en lecture seule : `CutsceneReadOnlyDocumentBuilder.cs:236-240`. La timeline : `CameraShot` n'a pas de durée déclarée (`CutsceneActionDuration.cs`, cas `default`) ; sa barre vient de la durée mesurée de la lecture, rien à changer.
- **Aperçu.** `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs` ne contient aucun code propre à la caméra : l'aperçu joue la cutscene par le directeur du runtime, donc un plan nouveau y passe sans code d'aperçu.
- **Démo.** `CasaEngine.Demos/Demos/CutsceneCameraShotDemo.cs` : quatre plans sur une horloge à 5 pas par seconde, rendu interpolé, trace à l'écran. Sample : `Projects/SkinnedAnimationSample/Cutscenes/AttachPoints.cutscene` contient un `CameraShot`.
- **Recouvrement avec `chantier/cutscene-preview-companions` (ADR-0356, `2ca7c586d` à la rédaction, `8ffb39861` à la vérification).** Ce chantier touche `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs`, `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs`, `CasaEngine.EditorServices/Cutscenes/CutscenePreviewBindings.cs`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`, `Projects/SkinnedAnimationSample/{AssetInfos.json,DemoWorld.world,README.md}`, une cutscene nouvelle `Cutscenes/ApproachCamera.cutscene` (un `CameraShot`), `CasaEngine.Tests/Scene/DemoWorldSampleDataTests.cs`, `docs/tasks/README.md`, et aussi `docs/decisions/README.md` et `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` (section du binding, pas la section « CameraShot ») (R5). Ce plan ne touche aucun de ces fichiers de code. Recouvrements possibles, tous de texte et triviaux : la ligne d'index de `docs/tasks/README.md`, la ligne d'index de `docs/decisions/README.md` (T0.1) et le document des cutscenes (T0.1, T2.3) ; et, si O9 retient un sample, `AssetInfos.json` et `README.md` du sample (voir O9).
- **Fait relevé par la vérification (R1).** Un `CameraShotPointState` qui n'a pas encore été posé (`Started == false`) a `Current == Vector3.Zero` (valeur par défaut, `CameraShotRuntime.cs:79`), pas une valeur absente. Dans `Install`, le focus vivant n'est pas encore avancé au pas de départ du nouveau plan.

## Options

| Option | Ce que c'est | Pour | Contre |
|---|---|---|---|
| **A. Ancre relative et verrou de hauteur, sans loi d'orbite** | `relative_to: "focus"` et `anchor_height: false`. Le jeu écrit l'orbite comme aujourd'hui autour d'un point fixe : un plan par pas, transition `linear` d'un pas, avec le décalage de ce pas (calculé à la conversion, il ne dépend pas du focus). | Le moins de code. Le décalage peut reprendre exactement une table de sinus du jeu. | Une action par pas d'orbite (20 à 70 par orbite) : illisible et difficile à modifier dans l'éditeur. Imite la cadence de la source au lieu de décrire le mouvement. |
| **B. A, plus un décalage d'orbite à vitesses constantes** (recommandée) | A, plus `orbit` : angle de départ, rayon, hauteur, leurs vitesses par seconde et une durée. Le moteur calcule le décalage à chaque pas autour du centre courant. | Une action par orbite, lisible et modifiable dans l'inspecteur. C'est le geste d'Orbital Follow ou du Crane. Sert aussi à une orbite autour d'un point fixe ou d'une entité. | Le sinus et le cosinus du moteur sont exacts : un jeu qui veut reproduire une table entière de la source s'en écarte un peu (question côté jeu, hors moteur). |
| C. Nœud pivot | Une entité pivot posée sur le focus, tournée par la cutscene, la caméra son enfant. | Familier (Godot, bras de Unreal). | La caméra d'un plan n'a pas de parent (P9 d'ADR-0328) ; il faudrait un écrivain du pivot qui relise le focus à chaque pas, soit cette même ancre relative, plus une entité. |
| D. Le jeu recalcule le centre | Le jeu tient une entité au point du focus à chaque pas, et l'œil la suit. | Aucun moteur. | Le jeu refait hors des cutscenes une loi de la caméra ; écarté par l'auteur dans sa demande d'un module moteur. |

**Recommandation : B**, en deux temps. La phase 1 (A) suffit seule pour débloquer le cas : si l'auteur choisit A (O1), la tâche T1.3 et les lignes `orbit` sont retirées du plan, le reste ne change pas.

## Décisions (approuvées le 2026-12-22, révision après R1 à R7)

| Réf | Décision proposée |
|---|---|
| P1 | **Ancre relative.** Un point peut avoir pour source `relative_to: "focus"`, exclusive de `position`, `target` et `targets` ; `bone` est refusé avec elle. Dans cette version, seul l'**œil** peut être relatif (O2). Le centre est la **valeur courante** du focus de la caméra à cette passe (`CameraShotRuntime.Focus.Current` après sa pose, transition comprise), sinon, s'il n'y a pas de point de focus vivant, la cible gardée de la caméra (`KeptTarget`). Sans l'un ni l'autre au départ, l'action échoue avec un message qui nomme la caméra (« the eye is relative to the focus, but camera 'X' has no focus »). |
| P2 | **Ordre de pose : toujours la même passe (réponse de l'auteur à O3).** `CameraShotRuntime.Pose` avance le **focus d'abord**, puis l'œil, qui reçoit le centre de cette passe : `Focus.Current` si `Focus.Started`, sinon `camera.KeptTarget`. **`Install` (R1)** : (1) le focus vivant, s'il existe, est avancé à `tick` (`Advance` ne fait rien s'il est rappelé au même pas, `_lastTick`) ; le centre de `tick` est sa valeur à ce pas, sinon `KeptTarget` ; (2) le focus est remplacé (le nouveau part de cette valeur par `StartFrom`, P5 d'ADR-0328, et n'est pas lu avant sa première pose : son `Current` vaut encore `Vector3.Zero`) ; (3) l'ancien œil est avancé à `tick` avec ce centre, puis remplacé. Le centre est donc le même pour l'ancien et le nouveau point, que le focus soit remplacé au même pas ou non. L'ordre ne change rien aux plans sans ancre relative : leurs points restent indépendants. Il n'y a pas de mode « image précédente » ni de clé de choix. |
| P3 | **`follow`** garde son sens : `true` (défaut) relit le centre à chaque passe ; `false` le lit une fois, à la première pose du plan. **La fin figée d'une orbite ne s'écrit pas par un second plan `follow: false`** (R2) : ce plan n'a pas de source « là où je suis », sa cible serait le centre plus `offset` et `orbit`, et l'auteur du fichier devrait recopier à la main les valeurs finales de l'orbite. Elle s'écrit par `orbit.hold_at_end` (P8), dans la même action. |
| P4 | **Verrou de hauteur.** `anchor_height: false` (défaut `true`) retire de l'ancre lue sa composante le long de l'axe haut du monde (`ResolveUp`) : `ancre − up · (ancre · up)`. Le décalage et l'orbite donnent alors une hauteur du monde. Valable pour toute ancre qui lit une entité, un os, des entités ou l'autre point ; sans effet et refusé par le validateur avec `position` (O4). |
| P5 | **Décalage d'orbite.** Objet `orbit` d'un point : `degrees`, `radius`, `height`, `degrees_per_second`, `radius_per_second`, `height_per_second`, `seconds` (nombres finis, `seconds ≥ 0`, tout absent vaut 0) et `hold_at_end` (booléen, `false` par défaut, P8). **Durée effective d (R4)** : sur une horloge pilotée par le jeu, la durée arrondie au pas entier par la règle des transitions, d = `StepsFor(seconds) / StepsPerSecond` (`CameraShotRuntime.cs:158`) ; sur un directeur avancé par le monde, d = `seconds`. À l'instant t du plan (t = `(tick − StartTick) / StepsPerSecond` sur une horloge pilotée, le temps cumulé sinon), avec u = min(t, d) : angle θ = `degrees` + `degrees_per_second` · u, rayon r = `radius` + `radius_per_second` · u, hauteur h = `height` + `height_per_second` · u. Décalage d'orbite = r · R(up, θ) · ref + h · up. Cible du point = ancre (P4 appliqué) + décalage résolu (P11 d'ADR-0328, inchangé) + décalage d'orbite ; la transition du point avance vers cette cible comme aujourd'hui vers une ancre suivie. Les valeurs finales sont donc `degrees + degrees_per_second · d`, et de même pour le rayon et la hauteur : l'ADR-0360 l'écrit, un test le vérifie. |
| P6 | **Repère de l'angle.** L'angle est pris en axes du monde : 0° met le point du côté +Z du centre (`Vector3.Backward`) ; Orbital Follow propose aussi un repère lié à la cible (recentrage derrière la cible, le parent ou un centre fixe), qui n'est pas repris (R7). Le sens positif suit la règle de la main droite autour de l'axe haut, comme `offset_turn_degrees`. Avec l'axe haut Y : décalage = (r sin θ, h, r cos θ). Pour un autre axe haut, ref = projection normalisée de +Z sur le plan perpendiculaire à l'axe haut, sinon +X si elle est nulle (O5). |
| P7 | **Paramètres de lecture.** `offset_scale`, `offset_turn_degrees` et `offset_add` ne s'appliquent qu'à `offset`, pas à `orbit` (O6). |
| P8 | **Fin de l'orbite.** Après la durée effective d (P5), le décalage d'orbite garde sa dernière valeur. **`hold_at_end: false`** (défaut) : le point continue de suivre son ancre si `follow`. **`hold_at_end: true`** (réponse de l'auteur à O11) : l'ancre est lue une dernière fois à la passe où u atteint d, puis n'est plus relue, comme une ancre `follow: false` après sa première lecture ; la cible du point reste celle de cette passe, et un point en `cut` ou dont la transition est finie s'arrête là où il est, sans marche. Sans `seconds` (d = 0), `hold_at_end` fige le point à sa première pose. `wait: true` attend aussi la fin d'une orbite, sur la même durée d (le plus long des `seconds` des lois `linear` et `ease` et des d des orbites, puis les lois `damp`) (O7). |
| P9 | **Format additif.** Clés `relative_to`, `anchor_height` et `orbit` d'un point, écrites seulement hors de leur défaut ; `schema_version` inchangé ; les fichiers existants se chargent et s'enregistrent à l'identique. Un moteur plus ancien refuse un œil qui n'a que `relative_to` (« needs exactly one of position, target and targets ») au lieu de le jouer faux ; il ignorerait en silence `anchor_height` et `orbit` à côté d'une autre source : écrit dans l'ADR. Erreurs de format nommées par leur chemin (`eye.orbit.degrees`). |
| P10 | **Coût.** Rien n'est alloué par passe : le centre est passé par valeur (`Vector3?`) à `Advance`, l'orbite est un calcul sur des champs du point. `ThePose_DoesNotAllocate` couvre un œil relatif en orbite. |
| P11 | **Éditeur.** Lignes `eye.relative_to` (énumération : aucune, `focus`), `eye.anchor_height` (booléen), `eye.orbit.degrees` … `eye.orbit.seconds` (nombres) et `eye.orbit.hold_at_end` (case, décochée par défaut) ; sous `focus.`, les mêmes **sauf `relative_to`**, qui n'est pas montrée (R6 : elle serait toujours refusée ; un fichier qui l'a quand même reste refusé et nommé par le validateur) ; un point à ses défauts est toujours retiré (`IsDefaultCameraShotPoint` compte les nouveaux champs, `hold_at_end` compris). Résumé : `eye around focus` et `orbit <degrés>° <vitesse>°/s <durée> s`. Document en lecture seule et fidélité de chargement par les chemins imbriqués existants. Timeline et aperçu inchangés (voir l'état vérifié). |
| P13 | **Limite écrite dans l'ADR-0360.** Le centre est le focus du plan vivant de la même caméra **dans le même directeur**. Si une cutscene jouée par un autre directeur (une cutscene compagnon, ADR-0356) pose le focus de cette caméra, l'œil ne le voit que par `KeptTarget`, avec la valeur de la passe précédente. |
| P12 | **Pas de nom de projet.** Ni ce plan, ni l'ADR, ni le code, ni les commits ne nomment un jeu ou un projet utilisateur (règle du demandeur). |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/camera-shot-relative-point`**, créée depuis `main` `a065f1ec1`. Ne jamais committer sur `main`. Si `main` a bougé au lancement, demander la base à l'auteur.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée. Sinon : ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build obligatoire** avant ✅ dès que du code est touché : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle manque, `🧪 Needs testing` avec ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans `PoseCameraShots` et `Advance` ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.
- **Contrôle des noms avant chaque commit** : `git show <sha> | grep -niE '<motif de contrôle fourni avec la tâche>'` ne trouve rien (P12).

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, pas d'avertissement nouveau dans les fichiers touchés.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, dont les nouveaux de `CameraShot*Tests` et les tests de zéro allocation.
- `bash Tools/check-docs.sh --strict` : 0 erreur.
- Démo `CutsceneCameraShotDemo` : le plan 5 montre l'œil qui tourne autour d'un focus qui glisse vers la main du personnage qui court, à hauteur du monde constante ou qui monte, puis s'arrête ; les plans 1 à 4 sont inchangés (captures avant et après).
- Recette de l'auteur sur captures (T3.2).

---

## Phase 0 — Décision

### ✅ T0.1 — ADR-0360 et section de format

- Objectif : enregistrer P1 à P12 (et les réponses aux points ouverts) dans `docs/decisions/0360-a-camera-shot-point-may-orbit-the-other-point.md`, `Proposed`, avec les alternatives écartées (options A, C, D) ; l'inscrire dans `docs/decisions/README.md` ; ajouter à la section « CameraShot » de `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` les trois clés, un exemple JSON et les limites, marquées « design, not implemented yet » jusqu'à T1.3.
- Fichiers : `docs/decisions/0360-…md` (nouveau), `docs/decisions/README.md`, `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`, ce plan.
- Validation : `bash Tools/check-docs.sh --strict` complet, à relancer ici au plus tard (la vérification du plan n'a pu le lancer : verrou pris par une autre tâche ; à la rédaction, `--only` sur ce plan et l'index : 0 violation) ; contrôle des noms (P12).
- Commit : `docs(decisions): record camera shot point relative to the other point`
- Note de validation (2026-12-22) : ADR-0360 écrite en `Proposed` et inscrite dans l'index ; section « CameraShot » complétée, marquée « design, not implemented yet ». `bash Tools/check-docs.sh --strict` sous Git Bash : arrêté au bout de 30 minutes sans résultat (trop lent sur cette machine). Les cinq contrôles du script (NO-README, NOT-INDEXED, BROKEN-LINK, MISSING-DOC, NO-HEADER) ont été repris tels quels dans un script PowerShell hors dépôt, sur tout l'arbre : 779 fichiers, 2 497 liens, **0 violation**. Le premier passage a trouvé 7 liens cassés vers `MGUI/`, parce que le sous-module n'était pas initialisé dans ce worktree ; ils ont disparu après l'initialisation de `MGUI` au commit épinglé `eef1f78` et de `NvgSharp` à `9c0da03`. Contrôle des noms : voir le commit.

---

## Phase 1 — Runtime et format

### ✅ T1.1 — Données, lecture, écriture et validation

- Objectif : `CameraShotPointData` gagne `RelativeTo` (énumération `CameraShotRelativePoint { None, Focus }`), `AnchorHeight` (`true` par défaut) et `Orbit` (`CameraShotOrbitData` : sept nombres et `HoldAtEnd`) ; le sérialiseur lit et écrit `relative_to`, `anchor_height`, `orbit.*` (dont `orbit.hold_at_end`) hors défaut ; le validateur applique P1, P4, P5 (sources exclusives, `bone` refusé avec `relative_to`, `relative_to` refusé sur le focus, `anchor_height: false` refusé avec `position`, nombres finis, `seconds ≥ 0`, valeur inconnue de `relative_to` nommée).
- Fichiers : `CasaEngine/Framework/Cutscenes/CameraShotCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`, `CasaEngine.Tests/Cutscenes/CameraShotSerializationTests.cs`, un test du validateur à côté des existants.
- Étapes :
  1. Ajouter les membres avec leur doc XML (unités : degrés, mètres du monde, secondes).
  2. Lire et écrire les clés, erreurs sous `eye.orbit.<clé>`.
  3. Règles du validateur, une erreur nommée par cas.
- Validation : build des deux solutions ; tests : aller-retour d'un fichier sans les clés identique à l'octet ; aller-retour avec chaque clé, `orbit.hold_at_end` compris (non écrit quand il vaut `false`) ; chaque refus nommé.
- Commit : `feat(cutscenes): read and validate relative camera shot points and orbits`
- Note de validation (2026-12-22) : `CameraShotRelativePoint`, `AnchorHeight`, `CameraShotOrbitData` (sept nombres et `HoldAtEnd`, `IsDefault`) ; le sérialiseur lit et écrit `relative_to`, `anchor_height` et `orbit.*` hors défaut, erreurs sous `eye.orbit.<clé>` ; le validateur ajoute `relative_to` aux sources exclusives, refuse `focus.relative_to`, `anchor_height: false` avec `position` et `orbit.seconds` négatif ; `bone` avec `relative_to` est refusé par la règle existante (`eye.bone needs target`). Build des deux solutions : 0 erreur, aucun avertissement dans les fichiers touchés. `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (le projet de test n'est dans aucune des deux solutions : `--no-build` ne lance rien, il faut le builder par `dotnet test`) : 13 884 réussis, 0 échec. Tests nouveaux : aller-retour à l'octet d'un plan sans les clés, aller-retour de chaque clé (ordre écrit vérifié), `hold_at_end: false` non écrit, douze refus nommés, œil relatif seul valide. T1.1 a été buildée et testée seule, les changements de T1.2 mis de côté.

### ✅ T1.2 — Ancre relative, ordre de pose et verrou de hauteur

- Objectif : P1 à P4 et P10 au runtime.
- Fichiers : `CasaEngine/Framework/Cutscenes/CameraShotRuntime.cs`, `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs` (`TryBuildShotPoint`, `TryStartCameraShot` : un œil relatif sans focus ni cible gardée échoue), `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs` si `StartCameraShot` doit transmettre la caméra pour ce contrôle, `CasaEngine.Tests/Cutscenes/CameraShotCutsceneActionTests.cs`.
- Étapes :
  1. `CameraShotPointState` : drapeau relatif, verrou de hauteur et axe haut ; `Advance` reçoit le centre (`Vector3?`), utilisé comme ancre quand le point est relatif.
  2. `CameraShotRuntime.Pose` : focus d'abord, puis l'œil avec `Focus.Current` si `Focus.Started`, sinon `camera.KeptTarget`. `Install` : la séquence de P2 (R1) — avancer le focus vivant à `tick`, prendre le centre, remplacer le focus, avancer l'ancien œil avec ce centre, remplacer l'œil.
  3. Verrou de hauteur dans la lecture de l'ancre. Valeur gardée d'une source perdue (`_lastAnchor = LiveValue − _offset`, `CameraShotRuntime.cs:117-121`) : retirer aussi le décalage d'orbite du moment et appliquer `anchor_height` (R3), pour que le point garde sa valeur sans marche.
- Validation : build ; tests sur une horloge pilotée : (a) focus en `linear` sur 20 pas vers un os qui bouge, œil relatif avec décalage : à chaque pas, œil = focus du même pas + décalage, à 1e-5 près ; (b) remplacement du focus et de l'œil au même pas : aucune marche, l'ancien œil n'est jamais avancé autour de l'origine du monde ; (b') remplacement de **l'œil seul** pendant que le focus glisse : le nouvel œil part de la valeur de l'ancien au même pas, sans retard d'un pas (R1) ; (c) `follow: false` : l'œil garde le centre de sa première pose ; (c') source du focus perdue pendant que l'œil relatif suit : un seul avertissement, l'œil ne saute pas (R3) ; (d) `anchor_height: false` : la hauteur de l'œil ne suit pas celle du focus ; (e) œil relatif sans focus ni cible gardée : lecture `Failed`, message nommé ; (f) les tests existants de `CameraShot*` passent sans changement ; (g) `ThePose_DoesNotAllocate` étendu à un œil relatif.
- Commit : `feat(cutscenes): anchor a camera shot eye on the live focus`
- Note de validation (2026-12-22) : `CameraShotPointState.Advance` reçoit le centre (`Vector3?`, défaut `null`) ; un point relatif lit ce centre comme ancre, sinon la source est perdue (avertissement unique, valeur gardée). `Pose` avance le focus puis l'œil avec `Focus.Current` si `Focus.Started`, sinon `KeptTarget`. `Install` n'avance le focus vivant à `tick` que si l'ancien œil, remplacé, est relatif : c'est le seul cas où il lit le centre, et les plans sans ancre relative gardent leur ordre de lecture des ancres pendant les coroutines (P2 : « l'ordre ne change rien aux plans sans ancre relative »). Verrou de hauteur appliqué à l'ancre lue, avant qu'elle soit gardée ; la valeur gardée d'une source jamais lue (`LiveValue − _offset`) est prise comme ancre déjà verrouillée, sans second retrait de la hauteur, pour que le point garde sa valeur sans marche (R3 ; la part d'orbite est retirée en T1.3). `TryStartCameraShot` refuse un œil relatif sans focus dans l'action, sans focus vivant du même jeu (`CutsceneDirector.HasLiveCameraShotFocus`) et sans cible gardée : « CameraShot: the eye is relative to the focus, but camera 'X' has no focus. » Build des deux solutions : 0 erreur, aucun avertissement dans les fichiers touchés. Suite : 13 892 réussis, 0 échec. Tests nouveaux (a) à (e) et (g) : `ARelativeEye_IsTheFocusOfTheSamePassPlusItsOffset_WhileTheFocusSlidesToAMovingBone` (24 pas, 1e-5), `AFocusAndARelativeEyeReplacedOnTheSameStep_GoOnWithoutAStep`, `ARelativeEyeReplacedAloneWhileTheFocusSlides_StartsFromTheOldEyeOfTheSameStep`, `AReadOnceRelativeEye_KeepsTheCentreOfItsFirstPose`, `ALostFocusSource_KeepsTheRelativeEyeStill_WithOneWarning`, `AnAnchorWithoutHeight_GivesTheEyeAHeightOfTheWorld`, `ARelativeEyeWithoutAFocusOrAKeptTarget_FailsTheShot_NamingTheCamera`, `ThePose_DoesNotAllocate(relativeEye)` ; (f) les tests `CameraShot*` existants passent sans changement.

### ✅ T1.3 — Décalage d'orbite

- Objectif : P5 à P8, `hold_at_end` compris.
- Fichiers : `CasaEngine/Framework/Cutscenes/CameraShotRuntime.cs`, `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs` (attente `wait`, `TimedSeconds`), `CasaEngine.Tests/Cutscenes/CameraShotCutsceneActionTests.cs`.
- Étapes :
  1. Calcul du décalage d'orbite au temps du plan, borné à la durée effective d (R4), sur le temps des pas pour une horloge pilotée.
  2. `hold_at_end` : dernière lecture de l'ancre à la passe où u atteint d, puis plus de relecture (P8).
  3. Valeur gardée d'une source perdue : décalage d'orbite du moment retiré (R3).
  4. `wait: true` compte la durée d de l'orbite.
- Validation : build ; tests : (a) orbite autour d'un point fixe, valeurs aux pas 0, k et fin contre la formule de P5 et P6 (angles 0°, 90°, 450°) ; (b) orbite d'un œil relatif autour d'un focus qui glisse, `anchor_height: false` : x et z suivent le centre, y = hauteur de l'orbite ; (c) après d, le décalage ne bouge plus ; (c') **arrondi (R4)** : `seconds` qui n'est pas un multiple du pas (par exemple 0,9 s à 5 pas par seconde) : la fin tombe sur le pas de `StepsFor`, angle final = `degrees + degrees_per_second · d` ; (c'') **`hold_at_end` (O11)** : un œil relatif en orbite autour d'un focus qui glisse encore après d s'arrête au pas de fin, sans marche ni dérive aux pas suivants ; avec `hold_at_end: false`, il continue de suivre le focus ; (d) l'action `wait` finit au pas de fin de l'orbite ; (e) un axe haut Z (`SpacePolicy`) : repère de P6 ; (f) zéro allocation.
- Commit : `feat(cutscenes): orbit a camera shot point around its anchor`
- Note de validation (2026-12-22) : le décalage d'orbite est calculé à chaque passe au temps u = min(t, d) du plan, d arrondi au pas entier par `StepsFor` sur une horloge pilotée (en double, pour que la passe de fin tombe exactement sur d) ; `CameraShotPointState.OrbitOffset` (statique, interne) donne le repère de P6 : 0° du côté de la projection de +Z, +X si elle est nulle, sens de la main droite (`up × ref`). `hold_at_end` : l'ancre lue à la passe où u atteint d est la dernière. Valeur gardée d'une source jamais lue : `LiveValue − offset − orbite du moment` (R3). `TimedSeconds` prend le plus long de la loi `linear`/`ease` et de l'orbite. Rien n'est alloué : calcul sur des champs du point. Build des deux solutions : 0 erreur, aucun avertissement dans les fichiers touchés. Suite : 13 899 réussis, 0 échec. Tests nouveaux : (a) orbite autour d'un point fixe, chaque pas contre la formule, 0°, 90° et 450° ; (b) œil relatif en orbite autour d'un focus qui glisse, `anchor_height: false`, y = hauteur de l'orbite ; (c) le décalage ne bouge plus après d ; (c') 0,11 s à 30 pas par seconde finit au pas 4, à 40° et non 33° ; (c'') `hold_at_end` vrai et faux autour d'un focus qui suit un os en mouvement ; (d) `wait` finit au dernier pas de l'orbite ; (e) repère avec l'axe haut Z, testé sur `OrbitOffset` (la mise en place d'un monde à axe haut Z dans la scène de test des plans demanderait de remplacer son monde physique : non fait, `ResolveUp` est déjà couvert par les tests des gestes) ; (f) `ThePose_DoesNotAllocate` avec un œil relatif en orbite.

---

## Phase 2 — Éditeur, démo, documentation

### ✅ T2.1 — Inspecteur, résumé, document en lecture seule

- Objectif : P11.
- Fichiers : `CasaEngine.EditorServices/Cutscenes/CutsceneActionPropertyEditor.cs`, `CasaEngine.EditorServices/Cutscenes/CutsceneActionSummary.cs`, `CasaEngine.EditorServices/Cutscenes/CutsceneReadOnlyDocumentBuilder.cs` si les chemins imbriqués ne suffisent pas, `CasaEngine.Tests/EditorServices/Cutscenes/CameraShotEditorTests.cs`, `CutsceneActionPropertyMetadataTests.cs`.
- Validation : build de l'éditeur ; tests : chaque ligne lit et écrit son champ, dont la case `eye.orbit.hold_at_end` ; aucune ligne `focus.relative_to` (R6) ; un point remis à ses défauts est retiré, `hold_at_end` compris ; le résumé ; une annulation remet le fichier à l'octet. Contrôle à la main dans l'éditeur (inspecteur d'une action `CameraShot`, aperçu joué) ; capture jointe à la note.
- Commit : `feat(editor): edit relative camera shot points and orbits`
- Note de validation (2026-12-22) : lignes `eye.relative_to` (énumération `None`, `Focus`), `eye.anchor_height`, `eye.orbit.*` (sept nombres, `orbit.seconds` borné à 0) et la case `eye.orbit.hold_at_end` ; sous `focus.`, les mêmes sans `relative_to` (R6). `IsDefaultCameraShotPoint` compte les nouveaux champs. Résumé : `eye around focus  orbit 30° 90°/s 2 s`. Le document en lecture seule les montre par les lignes existantes, sans code nouveau. Deux tests existants ajustés : l'aplatissement des clés enregistrées connaît l'objet `orbit`, et un booléen de plan prend la valeur autre que son défaut lu (`hold_at_end` vaut `false` par défaut, les autres `true`). Build des deux solutions : 0 erreur, aucun avertissement dans les fichiers touchés. Suite : 13 940 réussis, 0 échec. Tests nouveaux : ordre et type des lignes, aucune ligne `focus.relative_to`, chaque ligne écrit sa clé, point remis à ses défauts retiré (`hold_at_end` en dernier), annulation complète qui rend le texte enregistré identique, résumé, document en lecture seule. Contrôle à la main dans l'éditeur, sur une copie du sample hors dépôt (`D:/development/r7-runs/camera-orbit-20261222/orbit-project`, O9) : inspecteur du `CameraShot` relatif (`editor-inspector-top.png`, `editor-inspector-orbit.png` filtré sur « orbit ») et aperçu joué par la caméra du monde de 0,05 s à 3,5 s (`editor-preview-*.png`). Écart vu, hors de ce chantier : sur la ligne « Other » de la timeline, les étiquettes de deux `CameraShot` au même instant se chevauchent.

### ✅ T2.2 — Démo

- Objectif : un plan 5 dans `CutsceneCameraShotDemo` : le focus glisse en `linear` (2 s) d'un point fixe vers la main du personnage qui court, pendant que l'œil, relatif au focus, `anchor_height: false`, tourne de 180° en 2 s à rayon décroissant et hauteur qui monte, avec `orbit.hold_at_end: true` : l'œil s'arrête là où il est à la fin de l'orbite, dans la même action ; puis le retour au repos existant. Texte d'aide et `Highlights` mis à jour.
- Fichiers : `CasaEngine.Demos/Demos/CutsceneCameraShotDemo.cs`.
- Validation : build ; démo lancée ; captures aux pas 0, 3, 6 et 10 du plan 5 et une capture des plans 1 à 4 avant et après (identiques). Le contrôle visuel de l'auteur est en T3.2 : la tâche est ✅ si les captures sont prises et la trace conforme.
- Commit : `feat(samples): orbit the camera around a moving focus in the shot demo`
- Note de validation (2026-12-22) : plan 5 ajouté après le repos du plan 4 : focus `linear` 2 s vers la main droite du second personnage, œil `relative_to: "focus"`, `anchor_height: false`, orbite de 0° à 180° (90°/s), rayon 7 → 3 (−2/s), hauteur 2 → 3,5 (+0,75/s), `seconds: 2`, `hold_at_end: true` ; événement « orbit ended: the eye holds », une seconde, puis le retour amorti au repos (repris du plan 4). Texte d'aide, description et `Highlights` mis à jour. Build des deux solutions : 0 erreur. Démo lancée sur la branche et sur la base `a065f1ec1` (copie `git archive`, hors dépôt), interpolation coupée (touche I), images regroupées par identité : une image par pas. Plans 1 à 4 : les 48 pas capturés (14 à 61) sont identiques au pixel près entre la base et la branche, trace comprise. Plan 5 : la trace donne, au pas k du plan (pas global 63 + k), la formule de P5 et P6 au centre sans hauteur : k = 3, (5,23 ; 2,45 ; 3,37) ; k = 6, (5,39 ; 2,90 ; −1,62) ; k = 10, (1,78 ; 3,50 ; −3,13), fin de l'orbite ; aux pas suivants l'œil reste en (1,78 ; 3,50 ; −3,13) pendant que le focus suit encore la main (`hold_at_end`). Première pose au pas qui suit l'événement du plan, comme l'`ease` du plan 2 de la base (événement au pas 8, fin au pas 19) : comportement existant, non changé ici. Captures et GIF hors dépôt dans `D:/development/r7-runs/camera-orbit-20261222/` (`demo-shot5-*.png`, `demo-shots1-4-{before,after}-step*.png`, `shot5-orbit.gif`).

### ⏳ T2.3 — Documentation

- Objectif : la section « CameraShot » décrit ce que le code fait (plus de « design ») ; tableau des clés, exemple, limites (P9, P7, O2) ; `docs/engine/` met à jour son en-tête `Verified against`.
- Fichiers : `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`, ce plan.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(cutscenes): document relative camera shot points and orbits`

---

## Phase 3 — Vérification et recette

### ⏳ T3.1 — Vérification indépendante

- Objectif : relecture du diff par un vérificateur qui n'a pas écrit le code (règles d'`AGENTS.md`, chemins chauds, format additif, tests), verdict écrit sous la tâche.
- Validation : verdict `CONFIRMED`, ou corrections faites dans des commits dédiés puis nouveau verdict.
- Commit : `docs(tasks): record camera orbit verification`

### ⏳ T3.2 — Recette de l'auteur sur captures

- Objectif : l'auteur valide sur les captures de T2.1 et T2.2 (inspecteur, plan 5 de la démo, non-régression des plans 1 à 4).
- Validation : réponse de l'auteur écrite sous la tâche ; l'ADR-0360 reste `Proposed` jusqu'à sa décision.
- Commit : `docs(tasks): record camera orbit recipe`

---

## Points ouverts

Chaque point a une recommandation ; l'approbation du 2026-12-22 les retient toutes, O11 en (a). O3 et O11 sont tranchés par l'auteur.

| Réf | Sujet | Recommandation | Tâche concernée |
|---|---|---|---|
| O1 | Option A (ancre relative et verrou de hauteur seuls, une action par pas d'orbite) ou B (A plus la loi d'orbite) ? | **B.** Une action par orbite, modifiable dans l'éditeur, comme Orbital Follow ; A reste le sous-ensemble livré par T1.1 et T1.2 si l'auteur préfère. | T1.3, T2.1, T2.2 |
| O2 | Le focus peut-il être relatif à l'œil (`relative_to: "eye"`) ? | **Non dans cette version.** Aucun cas ne le demande, et un seul sens exclut tout cycle entre les deux points. Additif plus tard (le validateur nomme aujourd'hui le refus). | T1.1, T1.2 |
| O3 | **Tranché par l'auteur le 2026-12-22.** Le centre est-il la valeur courante du focus à la même passe (transition comprise) ou celle de la passe précédente ? | Réponse de l'auteur, mot pour mot : « Toujours l'image en cours (Recommandé) — Le moteur pose toujours le point de visée avant la caméra, comme un moteur moderne. » Le focus vivant est toujours avancé et posé avant l'œil relatif, dans `Pose` et dans `Install` (P2, R1) ; pas de mode « image précédente ». La source du besoin n'a pas un ordre constant (tantôt la même image, tantôt la précédente) ; cet écart n'est pas imité, et il est consigné par le demandeur, hors de ce dépôt. L'ADR-0360 écrit la règle. | T0.1, T1.2 |
| O4 | `anchor_height: false` pour toutes les ancres qui lisent une entité ou l'autre point, ou pour la seule ancre relative ? | **Toutes**, comme le verrou d'axes de Phantom Camera : même code, et une orbite autour d'un os à hauteur du monde est un cas voisin. Refusé avec `position`. | T1.1, T1.2 |
| O5 | Repère de l'angle de l'orbite (0° du côté +Z, sens de la main droite autour de l'axe haut) ? | **Oui**, P6 : même sens que `offset_turn_degrees` et que `turn_degrees` de `MoveBy` (ADR-0327) ; degrés, comme les autres angles des cutscenes, et non les radians d'`OrbitCameraComponent`. | T1.3 |
| O6 | Les paramètres de lecture (`offset_turn_degrees`…) tournent-ils aussi l'orbite ? | **Non**, P7. Le cas n'en a pas besoin ; un paramètre d'angle de l'orbite viendrait en clé à part. | T1.3 |
| O7 | `wait: true` attend-il la fin de l'orbite ? | **Oui**, P8 : l'action finit quand son mouvement finit, comme une transition. | T1.3 |
| O8 | Vitesses constantes seulement, ou une courbe par axe ? | **Vitesses constantes** : c'est le cas à couvrir ; l'arrivée garde les lois de transition. Une courbe par axe serait un chantier à part. | T1.3 |
| O9 | Un fichier de sample `.cutscene` pour l'aperçu de l'éditeur ? | **Pas dans ce chantier** : la démo suffit (T2.2) et l'aperçu joue déjà le runtime. Un sample toucherait `Projects/SkinnedAnimationSample/AssetInfos.json` et `README.md`, que `chantier/cutscene-preview-companions` (ADR-0356) modifie ; s'il est voulu, l'ajouter après la fusion de ce chantier. | T2.2 |
| O10 | Ordre de fusion avec `chantier/cutscene-preview-companions`. | Indifférent pour le code (aucun fichier commun) ; conflits de texte possibles dans `docs/tasks/README.md`, `docs/decisions/README.md` et `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` (R5), à résoudre en gardant les deux apports. | T0.1, T2.3 |
| O11 | **Tranché par l'auteur le 2026-12-22, (a).** Quand l'orbite est finie, la caméra s'arrête sur place : (a) une case « s'arrêter à la fin de l'orbite » sur l'orbite elle-même, ou (b) un second plan où l'on recopie les valeurs finales de l'orbite ? | Réponse de l'auteur, mot pour mot : « Case « s'arrêter » (Recommandé) — Une case « s'arrêter à la fin de l'orbite » sur l'orbite elle-même, décochée par défaut. Une seule action, sans calcul à la main. » Clé `orbit.hold_at_end`, `false` par défaut (P5, P8, P11), avec son test (T1.3) et sa ligne d'inspecteur (T2.1). La fin se fait sur la durée arrondie (R4). | T1.1, T1.3, T2.1, T2.2 |

## Hors périmètre

- Le focus relatif à l'œil (O2), un cycle entre les deux points.
- Les styles d'orbite sphérique ou à trois anneaux de Cinemachine, un tangage de l'orbite, une courbe par axe (O8), des paramètres de lecture pour l'orbite (O6).
- Le roulis et le champ de vision animés (O3 d'ADR-0328), un mélangeur de caméras virtuelles par priorité, la collision de la caméra.
- `OrbitCameraComponent`, `.cameratrack`, `PlayCameraTrack` et `StartCameraTrack` : inchangés.
- La reproduction, par un jeu, d'une table de sinus entière de sa source : c'est une conversion du jeu, pas une loi du moteur.
- L'aperçu des cutscenes (aucun code d'aperçu touché) et le sample (O9).
