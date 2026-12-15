# Plan agent IA — Plans de caméra virtuels dans les cutscenes

Plan d'exécution d'une caméra virtuelle pilotée par les cutscenes : un plan de caméra (« shot ») pose l'œil et la cible d'une caméra à partir de points liés à des rôles, à des os ou à des positions fixes, et passe d'un plan au suivant par une loi de transition.
La décision de forme a été arbitrée avec l'auteur le 2026-12-14 : **une caméra « comme dans les moteurs modernes »**, c'est-à-dire des plans de caméra virtuels, comme les caméras virtuelles de Cinemachine (Unity) : un point suivi pour l'œil, un point visé pour la cible, un amortissement. Les pistes `.cameratrack` ne changent pas. **Ce plan applique cette décision, il ne la rediscute pas.** Les choix P1 à P11 ci-dessous sont proposés par l'agent : l'auteur les confirme ou les change à l'approbation.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Statut : plan approuvé par l'auteur le 2026-12-14, choix P1 à P11 compris ; lancé le 2026-12-14 ; T0.1 à T2.3 faites, vérification indépendante CONFIRMED ; recette de l'auteur OK le 2026-12-15. Tâches terminées ; fusion dans `main` : décision de l'auteur.** ADR réservée : **ADR-0328**.
>
> **Premier cas d'usage décodé le 2026-12-14** (règle « Arrêt avant T1.2 ») : il n'emploie que des points liés à un os avec décalage, lus une fois ou suivis pendant un nombre de pas puis figés, des transitions coupe, linéaire et cosinus, des attentes et un retour amorti, avec une échelle par axe et un ajout en y réglés par la lecture (P11). Aucune orbite (O1) ni rotation du décalage. P2, P3 et P11 sont confirmés tels quels. Un point « suivi puis figé » s'écrit avec deux plans : un plan suivi, puis un plan lu une fois sur la même ancre, qui commence au dernier pas suivi.

## Objectif

Un jeu peut, depuis une cutscene, cadrer une scène comme un réalisateur :

- une action `CameraShot` pose l'œil (la position de la caméra) et la cible (le point visé) d'une caméra ;
- chacun des deux points est lié à une position fixe, à une entité, au centre de plusieurs entités ou à un os d'une entité à squelette, avec un décalage ;
- chacun passe de sa valeur courante à sa nouvelle valeur par une loi de transition : coupe, linéaire, en cosinus (lent au départ et à l'arrivée) sur une durée, ou amortie (une fraction de l'écart restant par pas, définie par une demi-vie) ;
- un point lié à une entité ou à un os peut être suivi à chaque pas ou lu une seule fois au début du plan ;
- le plan reste vivant après sa transition : la caméra suit ses points jusqu'au plan suivant, jusqu'à une piste caméra ou jusqu'à la fin de la cutscene ;
- un retour à une pose de repos est un plan à points fixes et à transition amortie : aucune action à part.

Le plan livre le format, le runtime (horloge du monde et horloge avancée par le jeu), la validation, l'édition dans l'Inspector, une démo et la documentation. Ce qu'il ne livre pas est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-14)

Lu sur `main` à `2336c4484` et sur la branche `chantier/cutscene-driven-camera` à `112b5d3b4`, fusionnée dans `main` le 2026-12-14 : `main` est à `112b5d3b4`, base de cette branche (rebasée le 2026-12-14).

- Une caméra se pose par `PerspectiveCameraComponent.SetPositionAndTarget(position, target)`, haut `Vector3.Up`, sans roulis ; la méthode lève une exception si la cible est à la position ou à la verticale (`CasaEngine/Framework/Scene/Entities/Components/PerspectiveCameraComponent.cs:162-179`).
- Une piste `.cameratrack` est une liste de clés absolues (position, rotation en quaternion, champ de vision, plans facultatifs), lues en marches, en linéaire ou en Hermite ; aucune clé ne porte de cible visée ni d'ancre (`CasaEngine/Framework/Scene/Cameras/CameraTrackAsset.cs`, ADR-0266, ADR-0321).
- `PlayCameraTrack` peut suivre une entité ou un os : la position de la clé devient un décalage en axes du monde ajouté à la position de la source (ADR-0320) ; l'os se lit par `TryGetJointSource` (`CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:1224`), privé à la fabrique.
- Une lecture reçoit des paramètres numériques nommés (`Play(asset, roles, parameters)`, `CutsceneDirector.cs:303`, lus par `TryGetPlayParameter`, `CutsceneDirector.cs:458`), déjà lus par deux actions (`start_seconds_add`, `stop_distance_add`).
- Les rôles d'une cutscene se lient à des entités par `CutsceneDirector.Play(asset, roles)` et se nomment `$rôle` dans le champ `entity` (ADR-0302) ; les poses des rôles sont enregistrées au début de la lecture (`CutsceneDirector.cs:455`, `:474`).
- Un directeur peut avancer sur une horloge du jeu (`CreateCutsceneDirector(rate)`, `Step()`, ADR-0304) ; le rendu dessine les pas de logique interpolés (ADR-0323) et une pose écrite dans une portée de rendu ouverte est interdite.
- Branche `chantier/cutscene-driven-camera` (ADR-0325 à ADR-0327, `Proposed`) : un directeur à horloge du jeu pose les pistes caméra dans une phase de `Step()` après les coroutines (`PoseDrivenCameraTracks`) ; chaque `Play` d'une `CameraTrackComponent` incrémente `PlayGeneration` ; clé `track` des actions caméra. **Ce plan part de son résultat : sa base est `main` à `112b5d3b4`, qui la contient.**
- Aucune action ne vise un point, n'amortit vers une cible mobile ou ne ramène une caméra au repos : la liste des actions (`CutsceneActionTypes.cs:5-39`) n'en a pas.
- `AnimationTransitionEasing` (`CasaEngine/Framework/Animations/AnimationTransitionEasing.cs`) sert aux fondus d'animation, pas aux cutscenes.
- Tests des cutscenes dans `CasaEngine.Tests/Cutscenes/` (dont `ManualClockRenderInterpolationTests.cs`, `PlayCameraTrackFollowCutsceneActionTests.cs`) ; démos `CutsceneCameraFollowDemo.cs`, `CutsceneManualClockDemo.cs`.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Caméra « comme dans les moteurs modernes » (réponse de l'auteur, 2026-12-14) : plans de caméra virtuels à œil suivi, cible visée et amortissement, comme Cinemachine. Les pistes `.cameratrack` restent telles quelles. |
| D2 | Le plan part du résultat de `chantier/cutscene-driven-camera` : sa branche part de `main` à `112b5d3b4`, qui la contient. |
| D3 | ADR-0328 pour cette décision (numéro réservé le 2026-12-14). |

## Choix proposés (à confirmer par l'auteur)

| Réf | Choix proposé (a) | Autre choix (b) |
|---|---|---|
| P1 | Une seule action `CameraShot` ; `eye` et `focus` facultatifs, chacun avec sa transition : un point absent garde sa valeur vivante. Deux suites de plans en `Parallel` font bouger l'œil et la cible à des rythmes différents. | Deux actions, `CameraEye` et `CameraFocus`. |
| P2 | Un point (« ancre ») est : `position` absolue ; ou `target` (nom ou `$rôle`) avec `bone` facultatif ; ou `targets` (liste), dont il prend le centre des positions des racines ; plus `offset` en axes du monde. `follow: true` (défaut) relit l'ancre à chaque pas, `false` la lit une fois au début du plan. Le décalage peut dépendre de l'entité visée par des paramètres de lecture nommés (P11). | Décalage dans les axes locaux de l'entité (sa rotation et son échelle), sans paramètres. |
| P11 | Décalage réglé par la lecture : l'ancre peut nommer des paramètres de lecture qui, dans cet ordre, multiplient le décalage axe par axe (`offset_scale`: trois noms), le tournent autour du haut du monde (`offset_turn_degrees`: un nom) et s'y ajoutent (`offset_add`: trois noms). Un paramètre absent à la lecture est une erreur nommée, comme pour `start_seconds_add`. Le jeu calcule ces valeurs pour les entités qu'il lie aux rôles. | (b) de P2. |
| P3 | Transitions : `cut`, `linear` et `ease` (demi-cosinus, `0.5 − 0.5·cos(π·t)`) sur `seconds` ; `damp` sur `half_life_seconds`, avec la valeur finale posée exactement quand l'écart passe sous `tolerance` (défaut 0,001 unité). Sur une horloge du jeu, la demi-vie égale à un pas donne exactement « la moitié de l'écart par pas ». | Amortissement en fraction par pas, dépendant de la cadence. |
| P4 | Le plan reste vivant après sa transition, avec ses ancres suivies, tant que la cutscene joue ; à la fin de la lecture, la caméra garde sa dernière pose et sa dernière cible (P5). `wait: true` (défaut) fait finir l'action à la fin de la transition, `wait: false` tout de suite. | Le plan meurt à la fin de l'action. |
| P5 | Point de départ : l'œil part de la position de la caméra ; la cible part de la dernière cible posée sur cette caméra, gardée par la `PerspectiveCameraComponent` (propriété additive, lue seule, posée par `SetPositionAndTarget` et par les plans, effacée par la pose d'une piste (`CameraTrackComponent`) ; une écriture directe de l'orientation par le jeu ne l'efface pas, et la documentation le dit). Ainsi un plan d'une nouvelle lecture continue la cible de la lecture précédente. Sans cible gardée, la cible part d'un point devant la caméra, à la distance de la nouvelle cible. | Refuser une transition sans cible gardée (coupe obligatoire). |
| P6 | Orientation : regard de l'œil vers la cible, haut de `ResolveUp(world)`, sans roulis ; champ de vision inchangé. Une cible à l'œil ou à la verticale garde l'orientation précédente et écrit un seul avertissement par plan. | Exception, comme `SetPositionAndTarget`. |
| P7 | Pose dans la même phase que les pistes caméra : sur une horloge du jeu, dans `Step()` après les coroutines (ADR-0325 P1) ; sous le directeur du monde, après la mise à jour du monde (ADR-0320 D8). Le rendu interpolé repart à la coupe. | Pose dans la coroutine de l'action. |
| P8 | Un plan arrête une piste qui joue sur la même caméra ; un `Play` de piste sur cette caméra (nouvelle `PlayGeneration`) met fin au plan vivant. | Refuser un plan sur une caméra qui joue une piste. |
| P9 | La caméra doit être sans parent et porter une `PerspectiveCameraComponent` (même règle que les pistes, ADR-0266). | Accepter un parent et poser en local. |
| P10 | La lecture d'un os passe par une aide commune tirée de `TryGetJointSource` (même message d'échec nommé) ; une source perdue en cours de suivi garde la dernière valeur et écrit un seul avertissement (règle de l'ADR-0320). | Arrêter le plan à la perte. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/cutscene-camera-shots`**, depuis `main` à `112b5d3b4`. Si `main` diffère de ce commit au lancement, s'arrêter et demander la base à l'auteur. Ne jamais committer sur `main`.
- **Arrêt avant T1.2.** Le format de l'ancre (P2, P11) et les lois (P3) sont confirmés ou changés après le décodage du premier cas d'usage, fait côté jeu, hors de ce dépôt. Si ce décodage montre un besoin hors de P2, P3 et P11 (orbite, O1), la tâche passe en ⚠️ et la question va à l'auteur avant tout format.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt ou vient d'une réponse de l'auteur. Sinon : ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build** `dotnet build CasaEngine.MonoGame.sln` (et `CasaEngine.Editor.MonoGame.sln` pour l'éditeur) avant tout ✅ ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- **Ne jamais indexer** les modifications préexistantes : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, commits, docs de `docs/` et ADR en anglais.
- Chemins chauds : la pose des plans vivants (`Step()` et mise à jour du monde) n'alloue pas, n'utilise ni LINQ ni closure ; liste des plans vivants conservée avec `Clear()`.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, dont les nouveaux tests des plans de caméra.
- Démo `CutsceneCameraShotDemo` : deux personnages à squelette ; un plan coupe sur le premier, un plan en cosinus passe au second, un plan suit un os qui bouge, un plan amorti revient au repos ; sur l'horloge du jeu, l'écart au repos est divisé par deux à chaque pas.

---

## Phase 0 — Décision

### ✅ T0.1 — ADR-0328 et index

- Objectif : écrire l'ADR-0328 (`Proposed`) avec D1 à D3 et les choix confirmés, et inscrire ce plan au tableau de `docs/tasks/README.md`.
- Fichiers : `docs/decisions/0328-cutscenes-drive-virtual-camera-shots.md`, `docs/decisions/README.md`, `docs/tasks/README.md`, ce plan.
- Validation : relecture ; les liens des index s'ouvrent.
- Commit : `docs(decisions): propose ADR-0328, virtual camera shots in cutscenes`
- Validation faite (2026-12-14) : ADR-0328 `Proposed` écrite d'après D1 à D3 et P1 à P11, ajoutée à `docs/decisions/README.md` ; liens relus ; aucun code touché (pas de build ni de test).

## Phase 1 — Format et runtime

### ✅ T1.1 — Lois de transition et orientation (logique pure)

- Objectif : un type sans état qui donne, pour une loi (`cut`, `linear`, `ease`, `damp`), la valeur d'un point à un temps donné depuis une valeur de départ, et une fonction d'orientation « regarder vers » avec haut donné et repli de P6.
- Fichiers : `CasaEngine/Framework/Cutscenes/CameraShotBlend.cs` (nouveau), `CasaEngine.Tests/Cutscenes/CameraShotBlendTests.cs` (nouveau).
- Étapes :
  1. `ease` : `0.5 − 0.5·cos(π·t)`, valeur finale exacte à `t = 1`.
  2. `damp` : écart multiplié par `0.5^(dt / half_life)` ; valeur finale exacte sous `tolerance`.
  3. Orientation : base orthonormée œil → cible, haut donné ; cas dégénérés signalés au lieu d'une exception.
- Validation : tests unitaires (bornes, valeur finale exacte, demi-vie d'un pas = moitié par pas, cas dégénérés).
- Commit : `feat(cutscenes): add camera shot blend laws and look-at orientation`
- Validation faite (2026-12-14) : `CameraShotBlend` (enum `CameraShotCurve`, `EaseWeight`, `Timed`, `Damp`, `TryLookAt`) ; `Damp` garde l'état courant (la cible bouge) ; build 0 erreur, tests 12510 réussis, 0 échec (dont 12 nouveaux dans `CameraShotBlendTests`).

### ✅ T1.2 — Données, sérialisation et validation de `CameraShot`

- Objectif : l'action `CameraShot` (`entity`, `eye`, `focus`, `wait`), ses ancres (`position`, `target`, `targets`, `bone`, `offset`, `follow`) et ses transitions (`blend`: `curve`, `seconds`, `half_life_seconds`, `tolerance`), lues et écrites de façon additive, validées.
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs`, `CasaEngine/Framework/Cutscenes/CameraShotCutsceneActionData.cs` (nouveau), `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`, `CasaEngine.Tests/Cutscenes/CameraShotSerializationTests.cs` (nouveau).
- Étapes :
  1. Valeurs par défaut non écrites (`follow: true`, `wait: true`, `tolerance`) ; clés de P11 écrites seulement si présentes.
  2. Validation : `entity` requis ; noms de paramètres de P11 non vides ; au moins un de `eye` et `focus` ; une ancre a exactement une source (`position`, `target` ou `targets`) ; `bone` seulement avec `target` ; `seconds` ≥ 0 ; `half_life_seconds` > 0 pour `damp` ; nombres finis.
- Validation : aller-retour JSON, cas d'erreur nommés.
- Commit : `feat(cutscenes): add the CameraShot action data, serializer and validator`
- Fichiers éditeur ajoutés (réponse de l'auteur à O4, option (a), 2026-12-14) : `CasaEngine.EditorServices/Cutscenes/CutsceneActionCatalog.cs` (catégorie Camera, création), `CutsceneActionSummary.cs` (ligne de résumé), `CutsceneActionPropertyEditor.cs` (erreurs de format, propriété plate `entity` ; `wait`, œil et focus restent à T2.1), `CutsceneReadOnlyDocumentBuilder.cs`. Durée : aucune déclarée, repère par défaut de la timeline. Tests de garde mis à jour : `CutsceneActionCatalogTests`, `CutsceneActionPropertyEditorTests`, `CutsceneActionPropertyMetadataTests`, `CameraTrackCutsceneActionTests`.
- Validation faite (2026-12-14) : build des deux solutions 0 erreur ; `dotnet test` complet 12532 réussis, 0 échec (dont 19 `CameraShotSerializationTests` : aller-retour, fichier existant relu et réécrit à l'identique, 16 erreurs nommées). Un premier passage a montré 2 échecs d'allocation (`GroundRegionTests.TryFindFirstContaining_DoesNotAllocate`, `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate`) sous charge ; le passage complet suivant est vert.

### ✅ T1.3 — Plans vivants et pose

- Objectif : jouer un `CameraShot` sous le directeur du monde et sous une horloge du jeu, avec les plans vivants tenus par le directeur et posés dans la phase de P7.
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`, `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs`, `CasaEngine/Framework/Cutscenes/CameraShotRuntime.cs` (nouveau), `CasaEngine/Framework/Scene/Entities/Components/PerspectiveCameraComponent.cs` (cible gardée, P5), `CasaEngine/Framework/Scene/Entities/Components/CameraTrackComponent.cs` (la pose d'une piste efface la cible gardée), `CasaEngine.Tests/Cutscenes/CameraShotCutsceneActionTests.cs` (nouveau).
- Étapes :
  1. Résolution des ancres (P2), des paramètres de P11 et de l'os par l'aide commune (P10).
  2. Un plan vivant par caméra : un nouveau plan remplace l'ancien en partant de ses valeurs vivantes (P5) ; P8 avec `PlayGeneration`.
  3. Pose après les coroutines du pas (horloge du jeu) ou après la mise à jour du monde ; rendu interpolé remis à zéro à la coupe.
  4. Fin de lecture : la caméra garde sa dernière pose (P4).
- Validation : tests sur horloge du jeu en pas exacts (coupe, linéaire, cosinus, amorti par moitiés, suivi d'un os qui bouge, lecture unique, remplacement en cours de transition, piste qui reprend la main et efface la cible gardée, source perdue, décalage réglé par les paramètres de P11 et paramètre absent, **un plan d'une nouvelle lecture part de la cible gardée de la lecture précédente**) ; aucune allocation dans la pose (test existant du même type s'il y en a un, sinon revue).
- Commit : `feat(cutscenes): play live camera shots on world and game clocks`
- Validation faite (2026-12-14) : `CameraShotRuntime` (état des points, un plan vivant par caméra, remplacement depuis la valeur vivante), pose dans `Step()` après les pistes et en fin de `World.Update` pour le directeur du monde, cible gardée (`PerspectiveCameraComponent.KeptTarget`, effacée par la pose d'une piste), paramètres de P11 et erreur nommée à `Play`, correctif `TryLookAt` pour un haut non fini ; build des deux solutions 0 erreur ; `dotnet test` 12552 réussis, 0 échec (dont 17 `CameraShotCutsceneActionTests` en pas exacts et 3 cas de `TryLookAt`). Choix : le dernier plan d'une lecture terminée est posé une dernière fois à la fin de la lecture (sinon une lecture enchaînée par `Ended` le perdrait) ; une action attend la durée de ses lois chronométrées comme un `Wait`, et l'amorti jusqu'à sa tolérance ; un plan qui en remplace un avance l'ancien au pas courant avant de partir de sa valeur (aucun pas répété).

## Phase 2 — Édition, démo, documentation

### ✅ T2.1 — Édition dans l'Inspector

- Objectif : `CameraShot` au catalogue des actions, lignes de l'Inspector pour l'œil, la cible et les transitions, rôles reconnus par la commande de rôles, résumé dans la timeline.
- Fichiers : fichiers d'édition des actions de `CasaEngine.EditorServices/Cutscenes/` (catalogue, `CutsceneActionPropertyEditor.cs`, commande de rôles), tests d'édition s'il en existe pour ces fichiers.
- Validation : build de l'éditeur ; tests ; ouverture d'une cutscene avec un `CameraShot` dans l'éditeur.
- Commit : `feat(editor): edit CameraShot actions in the cutscene inspector`
- Validation faite (2026-12-14) : lignes d'Inspector `eye.*`, `focus.*` (position, target, targets, bone, offset, follow, offset_scale, offset_turn_degrees, offset_add, blend.curve, blend.seconds, blend.half_life_seconds, blend.tolerance) et `wait`, nommées par le chemin de leur clé JSON ; une ligne crée son point à l'écriture et un point ramené aux valeurs par défaut est retiré (c'est ainsi qu'on supprime l'œil ou la cible). Les erreurs de format d'un point sont lues par le validateur dans `FormatErrors` de l'action (clé `eye.follow`), donc effacées par l'écriture de la ligne et rétablies par l'annulation. Un fichier qui écrit une valeur par défaut (`"follow": true`) n'est plus une perte au chargement (`OmitsDefault`, clé à chemin pointé dans `CutsceneLoadFidelity`). Le renommage et le retrait d'un rôle couvrent `target` et `targets` de l'œil et de la cible visée ; résumé de la timeline et document en lecture seule étendus. Build des deux solutions 0 erreur ; `dotnet test` 12620 réussis, 0 échec (dont 10 `CameraShotEditorTests`). 🧪 reste l'ouverture d'une cutscene avec un `CameraShot` dans l'éditeur (non faite : pas d'interface graphique ici).

### ✅ T2.2 — Démo

- Objectif : `CutsceneCameraShotDemo` (scénario de la validation globale).
- Fichiers : `CasaEngine.Demos/Demos/CutsceneCameraShotDemo.cs` (nouveau) et son inscription.
- Validation : lancement ; 🧪 jusqu'à la vue de l'auteur.
- Commit : `feat(demos): add the camera shot cutscene demo`
- Validation faite (2026-12-14) : `CutsceneCameraShotDemo` (« Cutscene camera shot demo », enregistrée en dernier sous le thème Cutscenes de `DemosGame.cs`) : deux personnages `Soldier.glb` (Idle et Run en boucle), un directeur à pas du jeu (15 pas/s, horloge d'interpolation attachée à la caméra par la démo), quatre plans : coupe sur le premier, cosinus 2 s vers le second, focus sur la main droite du second (œil linéaire lu une fois), retour amorti à une pose fixe de demi-vie un pas (écart au repos affiché à l'écran). Section ajoutée à `docs/engine/demos-check-notes.md`. `dotnet build CasaEngine.Demos` reconstruit : 0 erreur, aucun avertissement dans les nouveaux fichiers. Un lancement (`CASAENGINE_START_DEMO`, capture à 9 s, le jeu sort après la capture) : les quatre plans s'enchaînent (événements aux pas 0, 23, 68, 128), caméra presque au repos au pas 135 (écart 0,090), captures d'écran lue ; journal vide (stdout). 🧪 reste à voir par l'auteur : fluidité avec et sans interpolation, coupe, cosinus, suivi de la main, division par deux de l'écart à chaque pas (touche I pour voir les pas). Lancer : depuis `CasaEngine.Demos/`, `CASAENGINE_START_DEMO="Cutscene camera shot demo" dotnet bin/Debug/net9.0-windows/CasaEngine.Demos.exe` ou choisir la démo dans le menu (thème Cutscenes). Tests non relancés : aucun code de moteur ni de test n'est changé.

### ✅ T2.3 — Documentation

- Objectif : section des plans de caméra dans la documentation des cutscenes (format, exemples, limites) et ADR-0328 mise à jour.
- Fichiers : `docs/engine/` (document des cutscenes), `docs/decisions/0328-…`.
- Validation : relecture.
- Commit : `docs(cutscenes): document virtual camera shots`
- Validation faite (2026-12-14) : section « CameraShot » ajoutée au document des cutscenes (`docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` : ligne du tableau des actions, format, lois, point de départ, orientation, pose, échecs, éditeur, limites dont « une écriture directe de l'orientation par le jeu n'efface pas la cible gardée »), note `KeptTarget` dans `perspective-camera-component.md`, ADR-0328 complétée par les précisions d'implémentation (reste `Proposed`). Relecture faite ; `bash Tools/check-docs.sh --strict` : 0 violation ; recherche des noms interdits dans le diff : aucune occurrence. Aucun code touché (pas de build ni de test).

### ✅ T2.4 — Vérification indépendante et recette

- Objectif : un vérificateur indépendant rejoue la validation globale (CONFIRMED attendu), puis recette de l'auteur sur la démo.
- Validation : verdict écrit sous la tâche ; 🧪 jusqu'à la recette.
- Commit : `docs(plan): record the camera shot verification`
- Note (2026-12-14) : vérificateur indépendant **CONFIRMED** à `e4e12c089`. Builds `CasaEngine.MonoGame.sln` (aussi `--no-incremental`) et `CasaEngine.Editor.MonoGame.sln` : 0 erreur ; `dotnet test` : 12 620 réussis, 0 échec (62 tests `CameraShot`) ; P1 à P11 relus dans le code et prouvés par les tests ; démo lancée par le vérificateur (`CASAENGINE_START_DEMO`), sortie 0, capture au pas 142 : quatre plans aux pas 0, 23, 68 et 128, caméra au repos à 0,000 près ; `check-docs.sh --strict` : 0 violation ; aucun nom interdit. Points mineurs, reportés (P3/P4) :
  - A1 : l'avertissement d'orientation dégénérée est unique par caméra et par lecture, pas par plan comme le dit P6 ;
  - A2 : un plan amorti garde sa valeur de départ à son premier pas (dt = 0), puis divise l'écart par deux à chaque pas ;
  - revues : un `eye` ou `focus` qui n'est pas un objet donne deux erreurs et s'enregistre `{}` ; quelques tests manquent (nombres non finis, noms de P11 vides, annulation pas à pas dans l'éditeur) ; pour `wait: true`, un plan amorti finit son attente quand il est remplacé ou que la piste reprend la main.
- Recette de l'auteur (2026-12-15) : « recette OK », démo `CutsceneCameraShotDemo` et édition d'un `CameraShot` dans l'éditeur.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Mouvements en orbite (angle, rayon et hauteur qui varient à chaque pas autour d'un point) : à ajouter seulement si un cas d'usage les demande. Le premier cas d'usage est décodé avant T1.2 (règle « Arrêt avant T1.2 »). | T1.2 |
| O2 | Le centre de plusieurs entités est la moyenne des positions de leurs racines (P2) ; un autre centre (boîte englobante) se décidera avec un cas d'usage. | T1.3 |
| O4 | **Résolu (2026-12-14), option (a)** : T1.2 enregistre le minimum côté `CasaEngine.EditorServices` (catalogue, résumé, propriété `entity`, créer/enregistrer/relire) pour garder la suite verte ; les lignes d'Inspector `wait`, œil, focus et blend restent à T2.1. | T1.2 |
| O3 | Champ de vision et roulis animés par un plan : non prévus ; à ajouter seulement sur demande. | hors périmètre |

## Hors périmètre

- Changer le format `.cameratrack` ou les actions `PlayCameraTrack` et `StartCameraTrack`.
- Un mélangeur de caméras à priorités (plusieurs caméras virtuelles actives à la fois).
- Les collisions de la caméra avec le décor.
- Les orbites (O1), le champ de vision et le roulis animés (O3).
