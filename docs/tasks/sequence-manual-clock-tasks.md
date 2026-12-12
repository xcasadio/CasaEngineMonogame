# Plan agent IA — Cutscenes sur une horloge avancée par le jeu

Suite de [sequence-entity-gestures-tasks.md](archive/sequence-entity-gestures-tasks.md) (ADR-0303) et de [sequence-roles-events-tasks.md](sequence-roles-events-tasks.md) (ADR-0302).

Un jeu qui simule son temps par pas fixes veut jouer des séquences d'action réutilisables **en pas exacts**. C'est le cas d'un combat dont la logique compte des images, tire ses nombres aléatoires à chaque image et doit pouvoir rejouer une partie à l'identique.
- La séquence doit lever ses événements, finir ses clips et ses gestes sur des pas connus d'avance.
- Le résultat ne doit pas dépendre de la cadence de la machine.

Aujourd'hui, un `CutsceneDirector` avance avec la mise à jour du monde, en secondes variables. Un `PlayClip` attend la fin du clip selon le temps du composant. Une mesure faite pour ce plan montre aussi que l'attente en `float` décroche de N pas à partir de 59 pas de 1/15 s (État vérifié).

Ce plan ajoute un **directeur à horloge manuelle**. Le jeu l'avance d'un pas à la fois, et tout ce que la lecture fait tombe sur des pas exacts. C'est le modèle du `PlayableDirector` d'Unity en mode `DirectorUpdateMode.Manual`, avancé par `Evaluate` (https://docs.unity3d.com/ScriptReference/Playables.DirectorUpdateMode.Manual.html), et d'une simulation à pas fixe comme le `FixedUpdate` d'Unity ou le `_physics_process` de Godot.

Les choix propres à ce plan sont les points P1 à P6. **Plan approuvé par l'auteur le 2026-12-11, P1 à P6 = (a), lancement le même jour.**

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Le plan livre, en ajouts seulement :

1. **Un directeur à horloge manuelle.**
   - `WorldRuntimeSystems` crée un directeur en plus, dont l'horloge a un nombre de pas par seconde fixé à sa création.
   - Le monde ne l'avance jamais : le jeu appelle `Step()`.
   - `Clear` et `ReleaseCutsceneDirector` le traitent comme les autres directeurs en plus (ADR-0302).
2. **Des attentes et des gestes en pas exacts sous ce directeur.**
   - `Wait`, `At`, `WaitFrames` et la durée de `FaceEntity`, `MoveRelative`, `MoveBy` et `RestoreTransform` finissent au pas que la règle P2 donne, sans dérive de flottant.
   - `PlayElapsedSeconds` vaut pas / cadence, calculé, jamais accumulé.
3. **Des clips en pas exacts.**
   - Sous ce directeur, `PlayClip` pose le clip au temps du pas (règle P3) au lieu de le laisser avancer avec le monde.
   - `wait: "end"` finit au pas que donne la règle P2 appliquée à durée / vitesse.
4. **Une règle claire pour les actions qui vivent sur le temps du monde.** Ce sont, par exemple, les déplacements de sprite, les fondus et les vidéos, à recenser en T1.4 (P4).
5. **ADR, démo, documentation, tests.**

Les directeurs existants ne changent pas : le directeur du monde et les directeurs en plus créés sans horloge gardent exactement leur comportement.

## État vérifié du dépôt (2026-12-11)

Base : `main` du moteur à `7a023b7ba` (plans précédents fusionnés). Branche de ce plan : `chantier/sequence-manual-clock`.

- **Le directeur tourne sur le gestionnaire de coroutines du monde.**
  - `Play` démarre `RunAsset` sur `_world.RuntimeSystems.CoroutineManager` (`CasaEngine/Framework/Cutscenes/CutsceneDirector.cs:204`).
  - Les branches d'un `Parallel` y démarrent aussi (`CutsceneActionCoroutineFactory.cs:719`), ainsi que la veille de `ExitOnInput` (`CutsceneDirector.cs:390`).
  - `Stop` arrête les coroutines dont le directeur est le propriétaire (`CutsceneDirector.cs:405`).
- **L'horloge de lecture.** `WorldRuntimeSystems.Update` met à jour le gestionnaire du monde (`WorldRuntimeSystems.cs:81`), puis avance l'horloge du directeur du monde et celle de chaque directeur en plus (`:82-90`). `AdvancePlayClock` ajoute le delta à `PlayElapsedSeconds` (`double`) et incrémente `PlayElapsedFrames` (`CutsceneDirector.cs:465-475`).
- **Les attentes.**
  - `Wait` et `At` attendent par `WaitForSeconds` (`CutsceneActionCoroutineFactory.cs:46`, `:629`). `WaitForSeconds` retire `context.DeltaTime` d'un reste en `float` et finit sous `0.000001f` (`CasaEngine/Framework/Scripting/Coroutines/WaitForSeconds.cs`).
  - **Mesure** (PowerShell, `single`) : reste = `(float)(N/15)`, pas = `(float)(1/15)`, pour N de 1 à 400. 195 valeurs ne finissent pas après N pas mais après N + 1, la première à N = 59.
  - `WaitFrames` compte les mises à jour (`WaitForFrames`, `:147`).
- **Les gestes.** `FaceEntity`, `MoveRelative`, `MoveBy` et `RestoreTransform` calculent `(PlayElapsedSeconds - début) / seconds` en `double`, et finissent quand le rapport atteint 1 (`CutsceneActionCoroutineFactory.cs:481-583`). Ils posent ensuite la valeur exacte (ADR-0303 D4).
- **Les clips.**
  - `PlayClip` lance le clip par `TryStartPlayClip`, puis attend `HasAnimationEnded` ou un changement d'`AnimationPlayGeneration` (`CutsceneActionCoroutineFactory.cs:436-468`).
  - Le clip avance dans `SkinnedMeshComponent.Update(elapsedTime)` (`SkinnedMeshComponent.cs:378-387`), donc avec la mise à jour de l'entité. `AnimationState.TimeSeconds` (`float`) accumule `elapsed × Speed` et s'arrête à `Clip.DurationSeconds` (`CasaEngine/Framework/Animations/AnimationState.cs:61-76`).
  - `SeekAnimation(seconds)` existe (`SkinnedMeshComponent.cs:579`). `PauseAnimation` et le changement de vitesse augmentent `AnimationPlayGeneration` (ADR-0303, correction A1).
- **Le départ des branches.** Une coroutine démarrée pendant une mise à jour est ajoutée au début de la mise à jour suivante (`CoroutineManager.AddPendingCoroutines`) : les branches d'un `Parallel` partent une mise à jour après lui (doc moteur, « At »).
- **Le propriétaire.** `CoroutineManager.Update` ne suspend que les coroutines d'une entité ou d'un composant inactifs. Un directeur comme propriétaire n'est jamais suspendu (`CoroutineManager.cs`, `IsOwnerInactive`).

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Ajouts seulement : le directeur du monde, les directeurs en plus sans horloge, le format `.cutscene` et le validateur ne changent pas. Les actions gardent leur sens sous un directeur manuel, avec trois différences, nommées dans l'ADR : les actions sur le temps du monde y sont refusées (P4) ; une durée finit sur un pas entier, selon P2, et pas selon le reste de 1e-6 s de `WaitForSeconds` ; un clip posé par le directeur s'arrête sur sa dernière pose quand la lecture finit, même en boucle (P5). |
| D2 | L'horloge manuelle compte des pas entiers, à une cadence fixée à la création du directeur (pas par seconde, entier positif). Le temps d'un pas vaut pas / cadence, calculé en `double` depuis le compte de pas. |
| D3 | Le monde n'avance jamais un directeur à horloge manuelle : seul `Step()` le fait. Les coroutines de ce directeur tournent sur un gestionnaire qui lui est propre, mis à jour par `Step()`. |
| D4 | Les gestes gardent leur valeur finale exacte (ADR-0303 D4). La règle de fin de P2 ne change que le pas où ils finissent. |

## Choix à faire approuver (la recommandation vient en premier)

| Réf | Question | Réponses |
|---|---|---|
| P1 | Quelle API ? | **(a) `WorldRuntimeSystems.CreateCutsceneDirector(int stepsPerSecond)`, une surcharge de la méthode d'ADR-0302, et `CutsceneDirector.Step()`, avec `IsManualClock` et `StepsPerSecond` en lecture.** `Step()` sur un directeur du monde lève `InvalidOperationException`. La libération et `Clear` restent ceux d'ADR-0302. (b) Un type à part, `ManualCutsceneDirector`, qui dupliquerait l'API du directeur. |
| P2 | À quel pas finit une attente ou un geste de `s` secondes ? | **(a) Au premier pas où le temps écoulé depuis son début atteint `s`, avec une tolérance d'un millième de pas : `max(1, ceil(s × cadence − 0,001))` pas : une durée positive dure au moins un pas, comme une attente positive dure au moins une mise à jour du monde. C'est la règle du directeur du monde, sans la dérive du `float`.** Une durée de N/15 s à 15 pas par seconde finit après N pas, pour tout N ; 0,1 s finit après 2 pas, comme dans le monde. (b) Au pas le plus proche de `s`. |
| P3 | Quel temps du clip montre un pas ? | **(a) Le milieu du pas : `(k + 0,5) / cadence × vitesse`, borné à la durée, au k-ième pas depuis le départ du clip (k = 0 au pas où `PlayClip` le lance).** Avec des clés STEP à j / cadence, le pas k montre la clé k, jamais sa voisine par arrondi. C'est ce que fait déjà un jeu qui pose ses clips par `SeekAnimation`. (b) Le début du pas, `k / cadence × vitesse` : la clé dépend alors de l'arrondi. |
| P4 | Que fait, sous ce directeur, une action qui vit sur le temps du monde ? | **(a) La lecture est refusée au `Play`, avant de commencer : état `Invalid`, un message par action qui nomme l'action et la raison (« follows the world's time »).** Le recensement de T1.4 dit lesquelles, preuve à l'appui. (b) Elles sont permises et suivent le temps du monde, au risque de rompre le pas exact. |
| P5 | Qui avance un clip lancé par `PlayClip` sous ce directeur ? | **(a) Le directeur, à chaque `Step()`. Le clip est mis en pause et posé par `SeekAnimation` au temps de P3, sans que ce soit compté comme un appel d'un autre appelant (la génération lue après les propres appels de l'action).** Après la fin de la lecture, ou au `Stop`, le clip reste posé sur sa dernière image (ADR-0303 P2), en pause. (b) Le jeu, qui avancerait lui-même chaque composant. |
| P6 | Que deviennent, sous ce directeur, les événements d'un clip (images clés d'événement, `AnimationFinished`, `AnimationLooped`) ? `AnimationController.Seek` ne fait qu'échantillonner la pose : il ne lève aucun de ces événements (`AnimationController.cs:283-300`, `AnimationState.cs:23-28`). | **(a) Le directeur les lève au pas qui les franchit.** À chaque pose, une méthode interne du contrôleur, ajoutée en T1.3, distribue les images clés comprises entre le temps posé au pas précédent (exclu) et le temps posé à ce pas (inclus), par la même voie que la lecture normale (`DispatchAnimationEvents`, `AnimationController.cs:917`). Elle lève aussi `AnimationLooped` à un retour au début et `AnimationFinished` au pas de fin. (b) Limite écrite : aucun événement de clip sous un directeur manuel. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/sequence-manual-clock`**, créée depuis `main` (`7a023b7ba`). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`). **Tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur :
  - `Step()` et les attentes en pas sont des chemins chauds : pas d'allocation, de LINQ ni de closure par pas ;
  - le runtime ne dépend pas de l'éditeur ;
  - aucun nom de jeu ni de projet dans le code, les docs ou les commits.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout vert, hors échecs instables connus (passent seuls).
- **Exactitude** (tests, 15 pas par seconde) :
  - pour N de 1 à 400, un `Wait` et un `At` de `(float)(N/15)` finissent après N pas exactement ;
  - un `PlayClip` d'un clip de N/15 s, à vitesse 1, finit après N pas, et le pas k montre la clé k d'un clip STEP ;
  - un `FaceEntity` de N/15 s finit après N pas sur sa valeur exacte.
- **Indépendance du monde** : entre deux `Step()`, un nombre quelconque de `World.Update`, avec des deltas quelconques, ne change ni les événements levés, ni leur pas, ni la pose des clips. Test : la même cutscene jouée deux fois, avec deux suites de mises à jour du monde différentes, donne la même liste (événement, pas).
- **Non-régression** : les tests existants du directeur du monde et des directeurs en plus passent sans changement.
- **Démo** : `CutsceneManualClockDemo`, deux acteurs, une séquence de gestes et de clips jouée par un directeur à 15 pas par seconde que la démo avance. La trace donne le pas de chaque événement, identique d'une exécution à l'autre et quelle que soit la cadence d'affichage (démo lancée deux fois, traces comparées).

---

## Phase 0 — Décision

### ✅ T0.1 — ADR du directeur à horloge manuelle

- Objectif : ADR-0304 (statut `Proposed`) qui fixe D1 à D4 et les choix P1 à P6 approuvés, avec la liste des différences de D1, avec la référence au mode manuel du `PlayableDirector` d'Unity.
- Fichiers : `docs/decisions/0304-cutscene-directors-may-run-on-a-clock-the-game-advances.md`, `docs/decisions/README.md`.
- Validation : `bash Tools/check-docs.sh --strict` sans violation.
- Note : ADR-0304 écrite (`Proposed`), D1 à D4 et P1 à P6, avec les trois différences de D1 ; `check-docs --strict` sans violation.
- Commit : `docs(decisions): record cutscene directors on a game-driven clock`

## Phase 1 — Runtime

### ✅ T1.1 — Le directeur à horloge manuelle

- Objectif : P1, D2, D3.
  - Le directeur reçoit un gestionnaire de coroutines : celui du monde pour les directeurs existants, le sien pour un directeur à horloge manuelle. Chaque `StartCoroutine`, `StopAllCoroutines`, `IsRunning` et `GetActiveCoroutines` du directeur et de la fabrique d'actions passe par lui : `CutsceneDirector.cs:100, 204, 390, 398, 405, 592` et `CutsceneActionCoroutineFactory.cs:719`.
  - `Step()` : relève le jeton de lecture, met à jour ce gestionnaire avec un contexte d'un pas (delta = 1 / cadence, échelle 1, index = compte de pas), puis avance l'horloge (`PlayElapsedFrames` + 1, `PlayElapsedSeconds` = frames / cadence). `World.Update` saute ces directeurs.
  - `Clear` et la libération les arrêtent comme les autres (ADR-0302).
  - Les exceptions de coroutine suivent la règle `ThrowCoroutineExceptionsInDebug` du gestionnaire du monde.
- Fichiers : `CutsceneDirector.cs`, `CutsceneActionCoroutineFactory.cs`, `WorldRuntimeSystems.cs` ; tests dans `CasaEngine.Tests/Cutscenes/`.
- Validation : builds, tests.
  - Un directeur manuel ne bouge pas sous `World.Update`, et `Step()` le fait avancer.
  - `Step()` sur le directeur du monde lève une exception, et une cadence nulle ou négative aussi.
  - `Clear` et `ReleaseCutsceneDirector` l'arrêtent et lèvent `Ended`.
  - Un `Parallel` et un `Event` tournent sous `Step()`.
  - `Step()` n'alloue pas (test d'allocation, comme les tests `*_DoesNotAllocate` existants).
- Note : `CutsceneDirector(World, int)`, `IsManualClock`, `StepsPerSecond`, `Step()` (réentrance refusée) ; le gestionnaire de coroutines du directeur (`Coroutines`) sert à `Play`, `Stop`, la veille d'entrée, le debug et les branches de `Parallel` ; `World.Update` saute les directeurs manuels ; `PlayElapsedSeconds` = pas / cadence. Tests `ManualClockCutsceneDirectorTests` (monde sans effet, `Step` refusé et cadence refusée, `Clear` et libération, `Parallel` et `Event`, aucune allocation par pas). Builds des deux solutions : 0 erreur ; tests des cutscenes : 698 réussis. Commité avec T1.2, qui change les mêmes lignes de la fabrique.
- Commit : `feat(cutscenes): add cutscene directors on a game-driven clock`

### ✅ T1.2 — Attentes et gestes en pas exacts

- Objectif : P2 sous un directeur manuel.
  - `Wait` et `At` finissent après `ceil(s × cadence − 0,001)` pas.
  - `WaitFrames` compte les pas.
  - `FaceEntity`, `MoveRelative`, `MoveBy` et `RestoreTransform` interpolent sur le rapport (pas écoulés) / (pas de P2), et finissent au même pas, sur leur valeur exacte (D4).
  - Une durée positive dure au moins un pas (P2), donc un `Repeat` sans fin d'une attente positive ne prend jamais le garde « un tour sans pas » ; le rapport d'un geste ne divise jamais par zéro.
  - Sous le directeur du monde, rien ne change.
- Fichiers : `CutsceneActionCoroutineFactory.cs`, une instruction d'attente en pas si besoin (`CasaEngine/Framework/Scripting/Coroutines/`) ; tests.
- Validation : builds, tests de la Validation globale (N de 1 à 400 pour `Wait`, `At` et un geste) ; un `Wait`, un `At` et un `FaceEntity` d'une durée positive sous 0,001 / cadence finissent après 1 pas sans exception, et un `Repeat` sans fin d'un tel `Wait` ne finit pas en échec ; les tests des gestes sous le directeur du monde inchangés.
- Note : `CutsceneDirector.StepsFor` (P2, au moins 1 pas) ; `Wait` et `At` attendent par `WaitForFrames` sous un directeur manuel ; les quatre gestes interpolent sur les pas écoulés. Sous un directeur manuel, un geste finit au même pas qu'un `Wait` de même durée (le retard d'une mise à jour du directeur du monde, ADR-0303 D5, n'existe pas ici). Tests : `Wait` et `At` de N/15 s pour N de 1 à 400, `FaceEntity` sur la même plage (pas de 7) et sur sa valeur exacte, durées de 1e-5 s en 1 pas, `Repeat` sans fin d'un tel `Wait` toujours en lecture. Même commit que T1.1.
- Commit : `feat(cutscenes): end waits and gestures on exact steps of a game-driven clock` (commun avec T1.1)

### ✅ T1.3 — Clips en pas exacts

- Objectif : P3, P5 et P6 sous un directeur manuel.
  - `PlayClip` lance le clip comme aujourd'hui, le met en pause et le pose à `(k + 0,5) / cadence × vitesse` à chaque pas. La génération est relue après ses propres appels, donc ni la pause ni la pose ne comptent comme un autre appelant.
  - `wait: "end"` finit après `ceil(durée / vitesse × cadence − 0,001)` pas, et `loop` reboucle au même rythme.
  - `wait: "none"` : le directeur continue de poser le clip à chaque pas jusqu'à la fin de la lecture.
  - `fade_seconds` : le fondu suit les pas (ou P4 le refuse, selon ce que montre la lecture de `CrossFadeToAnimation` ; à noter en O1).
  - Un autre appelant qui prend le composant arrête la pose, comme aujourd'hui.
  - P6 : les événements du clip franchis par un pas sont levés à ce pas, dans l'ordre de la lecture normale.
- Fichiers : `CutsceneActionCoroutineFactory.cs`, `CutsceneDirector.cs` (la liste des clips posés, sans allocation par pas) ; tests.
- Validation : builds, tests de la Validation globale (fin après N pas, clé k au pas k, une image clé d'événement levée au pas attendu et une seule fois, `AnimationFinished` au pas de fin, aucune avance sous `World.Update`, un autre appelant arrête la pose).
- Note : `SkinnedMeshComponent.DriveAnimation` (interne) → `AnimationController.DriveCurrentState` : pose au temps choisi, images clés franchies, `AnimationLooped` et `AnimationFinished`, sans changer la génération. `PlayClip` sous un directeur manuel met le clip en pause, pose le pas 0 tout de suite puis chaque pas (`ClipDrive`) ; avant le pas de fin, la pose reste juste sous la durée, pour que le clip finisse à ce pas-là. `wait: "none"` : la pose continue par une coroutine du directeur et s'arrête quand la lecture n'est plus en cours. O1 : un fondu en cours n'est pas posé (`DriveCurrentState` ne fait rien pendant un fondu), donc `fade_seconds` > 0 est refusé en T1.4. Tests `ManualClockPlayClipTests` (milieu de chaque pas et fin après N pas, `hit` au pas 3 et fin au pas 10 une seule fois, mises à jour du monde sans effet, autre appelant, boucle sans attente qui s'arrête sur sa dernière pose) ; 1084 tests de cutscene et d'animation réussis ; builds des deux solutions : 0 erreur.
- Commit : `feat(cutscenes): pose skeletal clips on the steps of a game-driven clock`

### ✅ T1.4 — Actions sur le temps du monde

- Objectif : P4.
  - Recenser, preuve dans le code à l'appui, les actions dont l'effet avance avec le temps du monde et pas avec le directeur. Candidates : `MoveTo`, `NavigateTo`, `MoveSprite`, `TintSprite`, `FadeScreen`, `FadeScreenFrames`, `FadeMusic`, `PlayVideo`, `PlayVideoSprite`, `StartVideoSprite`, `PlayCameraTrack`, `StartCameraTrack`, `ExitOnInput`.
  - Sous un directeur manuel, refuser leur lecture au `Play` (état `Invalid`, un message par action).
  - Rien ne change sous le directeur du monde.
- Fichiers : `CutsceneDirector.cs` (contrôle au `Play`) ; tests.
- Validation : builds, tests (une cutscene avec une de ces actions est `Invalid` sous un directeur manuel et valide sous celui du monde ; une cutscene de gestes, clips, sons et événements est valide sous les deux).
- Note : `CutsceneDirector.GetWorldTimeReason`, contrôlé au `Play` d'un directeur manuel (erreur par action, chemin et raison). Refusées, preuve dans le code : `MoveTo` (mouvement de personnage, mis à jour par le monde), `NavigateTo` (agent de navigation), `FadeScreen` (la rampe avance dans `ScreenEffectService.Update`, d'après le commentaire de `FadeScreenInstruction`), `FadeScreenFrames` (rampe en images du monde par `StartFadeFrames`), `PlayVideo`, `PlayVideoSprite`, `StartVideoSprite` (temps de la vidéo), `PlayCameraTrack`, `StartCameraTrack` (piste avancée par son composant), `MoveSprite`, `TintSprite` (`StartMove`, `StartTint` : effet sur le temps du composant), `ExitOnInput` (entrée lue aux images du monde), `PlayClip` avec `fade_seconds` > 0 (O1). Permises : `PlaySound`, `PlayMusic`, `StopMusic` (lancées à un pas, O2) et `FadeMusic`, dont `FadeMusicBusInstruction` avance avec le delta du contexte, donc avec les pas du directeur (sa fin suit une somme en `float`, limite écrite en T2.1). Tests : chaque action refusée sous un directeur manuel et pas sous celui du monde ; gestes et événements permis. 717 tests de cutscene réussis ; builds : 0 erreur.
- Commit : `feat(cutscenes): refuse world-time actions on a game-driven clock`

## Phase 2 — Démo, documentation, vérification

### ✅ T2.1 — Démo et documentation

- Objectif :
  - `CutsceneManualClockDemo` (thème Cutscenes, enregistrée en dernier dans `DemosGame`) : deux acteurs, la séquence de gestes de `CutsceneGesturesDemo` jouée par un directeur à 15 pas par seconde. La démo l'avance d'un pas tous les 1/15 s de temps de jeu, accumulé ; une touche avance pas à pas en pause. Trace des événements avec leur pas.
  - Doc moteur : section « Game-driven clock (ADR-0304) » dans `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`, avec l'API, P2, P3, P5, P6, les différences de D1, la liste de P4, et les limites.
  - Listes de démos et `README.md` concernés.
- Validation : démo lancée deux fois, traces des pas identiques, journal sans erreur ; `bash Tools/check-docs.sh --strict`.
- Note : `CutsceneManualClockDemo` (thème Cutscenes, inscrite en dernier) : l'attaque de la démo des gestes sur une paire d'acteurs, directeur à 15 pas par seconde avancé par l'accumulateur de la démo ; Espace relance, S met l'horloge en pause, R avance d'un pas en pause (touches des autres démos de cutscene, pas de nouvelle entrée de mappage). Lancée deux fois 30 s (`CASAENGINE_START_DEMO`, depuis `CasaEngine.Demos/`, verrou pris et rendu) : sept lectures chacune, `arrived` au pas 14, `hit` au pas 25, `done` au pas 37 à chaque lecture, aucune erreur au journal ; l'image n'est pas vue (reste à la recette). Doc : section « Game-driven clock (ADR-0304) », en-tête mis à jour, `demos-check-notes.md`, `demos-main-menu.md`. `check-docs --strict` sans sa boucle `SIZE` (copie temporaire, supprimée) : 0 violation.
- Commit : `docs(cutscenes): document the game-driven clock, with a demo`

### 🧪 T2.2 — Vérification indépendante et recette

- Objectif : une vérification neuve (rôle `verifier`) de la Validation globale, puis la recette de l'auteur (démo).
- Note : vérificateur neuf (rôle `verifier`), **CONFIRMED** le 2026-12-11 sur `7a023b7ba..dbce18d02` : builds des deux solutions 0 erreur ; suite complète 11697 réussis, 0 échec ; 23 sondes hors dépôt réussies (cadences 7, 24, 30 et 60 pour N de 1 à 400 ; gestes sur N de 1 à 400 et valeurs finales exactes au bit ; clips à vitesse 0,5, 2 et 3, durée non entière, image clé à la durée, boucle avec événements ; mises à jour du monde sans effet ; refus imbriqué dans `Repeat` → `At` → `Parallel` ; `Play`, `Clear` et libération appelés depuis un gestionnaire pendant `Step` ; 1000 pas sans allocation). Remarques corrigées : A1 (commentaire XML de `Coroutines` mal placé) et A2 (ADR-0304 P5 nommait `SeekAnimation`) ; A3 (un clip `wait: "none"` n'est pas posé au pas où la lecture finit, conforme à D1) et A4 (`Step()` sur un directeur libéré ne lève rien) restent des limites mineures. **Reste : la recette de l'auteur** (démo `Cutscene manual clock demo` : pause, pas à pas, image).
- Commit : `docs(plan): record the verification of the game-driven clock`

---

## Points ouverts

À trancher pendant l'exécution, ou à remonter en ⚠️ Blocked si la réponse manque.

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Le fondu de `PlayClip` (`fade_seconds` > 0) passe par `CrossFadeToAnimation`, dont la lecture dira s'il peut suivre les pas par `SeekAnimation`. Sinon, P4 s'applique : refus au `Play` sous un directeur manuel. | T1.3 |
| O2 | `PlaySound` lance un son qui joue ensuite sur le temps de l'audio, et c'est voulu : le son part au pas exact, sa durée est celle du son. À confirmer en T1.4 comme permis. | T1.4 |

## Hors périmètre

- L'éditeur : l'aperçu continue d'utiliser le directeur du monde. Un aperçu pas à pas est un plan d'éditeur à part.
- La durée d'un asset calculée sans le jouer (M7).
- Un temps manuel pour d'autres systèmes que les cutscenes (physique, particules, sprites).
- Le défaut d'orientation d'un parent (O6 du plan précédent).
