# Plan agent IA — Les branches d'un Parallel sur l'horloge avancée par le jeu

Suite de [sequence-manual-clock-tasks.md](sequence-manual-clock-tasks.md) (ADR-0304).

Un jeu qui avance un directeur de cutscene par `Step()` (ADR-0304) écrit souvent une action comme un `Parallel` : une branche principale (clips, gestes, événements) et des pistes placées par des `At` (un son, un déplacement, un événement d'impact). Il attend que chaque piste tombe au pas exact qu'elle annonce : un `At` de N/15 s à 15 pas par seconde au pas N de la lecture.

Ce n'est pas le cas aujourd'hui. Mesure faite par un jeu sur la base de ce plan : chaque action dont la racine est un `Parallel` joue tout son contenu **un pas plus tard** qu'une action dont la racine est un `Sequence`. Le jeu contourne avec un pas d'amorce après `Play`. Ce plan corrige le moteur pour que ce contournement disparaisse.

**Plan approuvé par l'auteur le 2026-12-11 (« (a) lance le plan E »), P1 à P4 = (a), les recommandations, avec exécution autonome.**

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Sur un directeur à horloge avancée par le jeu, et seulement sur lui :

1. **Les branches d'un `Parallel` commencent au pas où le `Parallel` commence.** Un `Event` en tête d'une branche est levé à ce pas ; un `At` de N pas, au pas N du `Parallel`.
2. **Le `Parallel` finit au pas où sa dernière branche finit** (choix P1), et l'action qui le suit dans un `Sequence` commence à ce pas.
3. **Tests, ADR, documentation, démo** mise à jour.

Un directeur que le monde avance (`CreateCutsceneDirector()`) ne change pas.

## État vérifié du dépôt (2026-12-11)

Base : `06d51b4be`, le `main` du moteur épinglé par le projet qui l'utilise (ADR-0304 fusionnée). Branche de ce plan : `chantier/sequence-parallel-steps`. La branche `main` locale de ce clone pointe encore sur `4ba55c6d5` : la base est donnée par son commit.

- **Le `Parallel`.** `ExecuteAction` lance chaque branche par `owner.Coroutines.StartCoroutine(...)`, puis attend chaque `CoroutineHandle` par `yield return` (`CutsceneActionCoroutineFactory.cs:743-768`).
- **Le lancement d'une coroutine.** `CoroutineManager.StartCoroutine` met la coroutine dans `_pendingStartSlots` (`CoroutineManager.cs:38-50`). `Update` ajoute d'abord ces coroutines à la fin de la liste active (`AddPendingCoroutines`, `:133-135`, `:189-208`), puis ne fait tourner que celles qui étaient actives à ce moment (`activeCount` fixé avant la boucle, `:137-138`). Une coroutine lancée pendant un `Update` tourne donc au suivant.
- **Le pas d'un directeur manuel.** `CutsceneDirector.Step()` appelle une seule fois `_manualCoroutines.Update(...)` (`CutsceneDirector.cs:86-111`).
- **Conséquence au début.** Au premier pas, la racine `Parallel` ne fait que lancer ses branches, et celles-ci commencent au pas suivant.
- **Conséquence probable à la fin.** Le parent, toujours avant ses branches dans la liste active, contrôle leurs handles avant qu'elles tournent dans le même `Update`, donc il ne voit leur fin qu'un pas plus tard. Avec le retard du début, `Sequence[Parallel[WaitFrames N], Event d]` lèverait `d` au pas N + 2 au lieu de N, et la démo `arrived` au pas 14 au lieu de 12 (face de 3 pas puis déplacement de 9). Cette conséquence est déduite de la lecture du code, pas encore mesurée : T1.1 la mesure.
- **Le `Repeat` sans fin.** Il mène son enfant lui-même et compte comme « un pas passe » tout ce que l'enfant rend à la file, sauf un énumérateur imbriqué ; un tour où rien de tel n'est rendu échoue avec « Repeat: a lap of an endless repeat ended without a frame passing… » (`CutsceneActionCoroutineFactory.cs:692-737`). Un `Parallel` rend ses `CoroutineHandle` : aujourd'hui, `Repeat{Count=0}[Parallel[Event x]]` joue donc sur un directeur manuel, un tour tous les deux pas, alors que `Repeat{Count=0}[Sequence[Event x]]` échoue. L'horloge du jeu ne refuse pas `Repeat` (`CutsceneDirector.cs:463-479`). Le test existant `AnEndlessRepeatOfATinyWait_KeepsPlaying` (`ManualClockCutsceneDirectorTests.cs:186-204`) ne couvre qu'une attente minuscule.
- **Un autre lancement par `StartCoroutine` sous l'horloge manuelle.** Un `PlayClip` avec `wait: "none"` pose le pas 0 lui-même, puis lance une coroutine qui « tourne au pas suivant et pose le pas 1 sans attendre » (`:458-463`, `waitFirst: false`). Ce comportement repose sur le délai d'un pas : P2 dit comment le garder.
- **Les tests.** `ManualClockCutsceneDirectorTests.AParallelAndItsEvents_RunUnderStep_WithoutAnyWorldUpdate` contrôle seulement l'ordre des événements, pas leurs pas. La démo `CutsceneManualClockDemo` a un `Parallel` (déplacement et clip en boucle) dans son `Sequence`. Elle lève `arrived` au pas 14, `hit` au pas 25 et `done` au pas 37 (plan de l'horloge manuelle, T2.1).
- **ADR.** La série locale finit à 0304 sur cette base. L'ADR-0305 existe sur la branche `chantier/sequence-clip-start`, pas encore fusionnée : l'ADR de ce plan prend le numéro 0306.

## Hors périmètre

- Les directeurs que le monde avance (D1), même si leurs `Parallel` ont le même délai d'une mise à jour.
- Tout autre usage du gestionnaire de coroutines du monde.
- Le refus ou la limite d'autres actions sur l'horloge du jeu (ADR-0304 reste tel quel).

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Directeurs à horloge manuelle seulement. Un directeur que le monde avance garde exactement son comportement (aucun test existant ne change). |
| D2 | Le but se mesure en pas : un `At` de N/cadence s dans une branche lève son contenu au pas N du `Parallel`, et un `Event` en tête d'une branche au pas 0 du `Parallel`, comme dans un `Sequence`. |
| D3 | Pas d'allocation par pas (`Step_DoesNotAllocate` reste vrai, et un test le contrôle avec un `Parallel`). |
| D4 | Un tour de `Repeat` sans fin qui ne prend aucun pas échoue, que ce tour soit un `Parallel` ou un `Sequence` : même état `Failed`, même message, et `Step()` rend toujours la main. Le `Parallel` devenant transparent en pas (P1 a), `Repeat{Count=0}[Parallel[Event x]]` se comporte comme `Repeat{Count=0}[Sequence[Event x]]`. C'est un changement de comportement assumé de ce cas, qui joue aujourd'hui un tour tous les deux pas. Le mécanisme choisi en P2 doit le garantir : avec P2 (a), la reprise dans le même `Update` a une borne, et une boucle qu'elle ne peut pas arrêter sans allouer à chaque pas met T1.2 en ⚠️ Blocked. |

## Choix à faire approuver (la recommandation vient en premier)

| Réf | Question | Réponses |
|---|---|---|
| P1 | Que corrige le plan ? | **(a) Le début et la fin : les branches commencent au pas du `Parallel`, et le `Parallel` finit au pas où finit sa dernière branche.** Le `Parallel` devient transparent en pas, comme un `Sequence`. (b) Le début seulement : la fin garde son pas de retard. Cela suffit au jeu qui a trouvé l'écart, parce que sa racine `Parallel` finit la lecture et qu'aucune action ne la suit. |
| P2 | Par quel mécanisme ? | **(a) Le gestionnaire de coroutines d'un directeur manuel fait tourner, dans le même `Update`, les coroutines lancées pendant cet `Update`, dans leur ordre de lancement.** Il contrôle aussi de nouveau, dans cet `Update`, un parent qui attend une coroutine finie pendant l'`Update`. C'est le comportement de `StartCoroutine` dans Unity, qui exécute la coroutine jusqu'à son premier `yield` (à relever dans l'ADR, T0.1, avec l'URL de la documentation). Le `PlayClip` sans attente passe à `waitFirst: true` sous l'horloge manuelle, pour poser encore le pas 1 au pas suivant. (b) Seul le `Parallel` change : sous l'horloge manuelle, il fait tourner lui-même ses branches dans son pas, avec un énumérateur composé, sans passer par `StartCoroutine`. Le périmètre est plus étroit, mais le `Parallel` doit alors traiter lui-même toutes les instructions d'attente des branches. |
| P3 | Que devient un `Play` appelé par un gestionnaire d'événement pendant un pas du même directeur ? | **(a) Inchangé : la nouvelle lecture commence au pas suivant.** C'est le comportement actuel, et un `Play` de remplacement arrête d'abord la lecture en cours. Avec P2 (a), la coroutine racine d'une lecture est exclue de la règle « dans le même `Update` », et un test le contrôle. (b) La nouvelle lecture commence dans le même pas. |
| P4 | Les nombres de la démo et de sa documentation changent. Que faire ? | **(a) Les mesurer de nouveau et les écrire (`docs/engine/demos-check-notes.md`, le doc des cutscenes).** Le nouveau pas d'`arrived` est celui que donnent la face (0,2 s) puis le déplacement (0,6 s) sans pas perdu. (b) Changer l'asset de la démo pour garder 14, 25 et 37. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/sequence-parallel-steps`**, créée depuis `06d51b4be` (le `main` épinglé). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`). **Tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : un pas est un chemin chaud (pas d'allocation, de LINQ ni de closure par pas) ; le runtime ne dépend pas de l'éditeur ; aucun nom de jeu ni de projet dans le code, les docs ou les commits.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout vert, hors échecs instables connus (passent seuls).
- **Directeur manuel** (tests, 15 pas par seconde), en pas exacts (`ElapsedFrames` de l'événement) :
  - `Parallel[Event a, Sequence[WaitFrames N, Event b]]` lève `a` au pas 0 et `b` au pas N ;
  - `Parallel[At N/15 s [Event c]]` lève `c` au pas N, pour N de 1 à 400, comme un `At` hors `Parallel` (`AWaitAndAnAt_OfNSteps_EndAfterExactlyNSteps_ForNFrom1To400`) ;
  - `Sequence[Parallel[WaitFrames N], Event d]` lève `d` au pas N (P1 a) ;
  - un `Parallel` imbriqué dans un `Parallel`, mêmes règles ;
  - le même asset dont la racine est un `Sequence` au lieu d'un `Parallel` à une branche lève ses événements aux mêmes pas ;
  - un `PlayClip` `wait: "none"` pose toujours le pas k au pas k ;
  - `Step()` avec un `Parallel` actif n'alloue pas.
  - `Repeat{Count=0}[Parallel[Event x]]` : un nombre fixe d'appels à `Step()` rendent tous la main ; la lecture finit `Failed` avec le message du `Repeat`, comme `Repeat{Count=0}[Sequence[Event x]]` (D4) ;
  - `Repeat{Count=0}[Parallel[Wait 1/15 s]]` joue toujours, un tour par pas ;
  - un `Play` appelé par un gestionnaire d'`Event` ou d'`Ended` pendant un pas : la nouvelle lecture commence au pas suivant (P3 a).
- **Directeur du monde** : tous les tests existants inchangés.
- **Démo** `CutsceneManualClockDemo` lancée deux fois : mêmes pas d'un lancement à l'autre, nouveaux pas écrits (P4).

---

## Phase 0 — Décision

### ✅ T0.1 — ADR des branches d'un Parallel sur l'horloge du jeu

- Objectif : ADR-0306 (statut `Proposed`) qui fixe D1 à D3 et les choix P1 à P4 approuvés, avec la référence à `StartCoroutine` d'Unity (URL relevée) et au mode `Manual` du `PlayableDirector` d'Unity, qui évalue toutes les pistes d'une timeline au même instant.
- Fichiers : `docs/decisions/0306-parallel-branches-start-on-the-step-of-a-game-driven-clock.md`, `docs/decisions/README.md`.
- Validation : `bash Tools/check-docs.sh --strict` sans violation (sans la boucle `SIZE` si elle dépasse le temps permis, comme aux plans précédents).
- Commit : `docs(decisions): record parallel branches that start on the step of a game-driven clock`

## Phase 1 — Runtime

### ✅ T1.1 — Mesure de l'écart

- Objectif : des tests qui échouent aujourd'hui et fixent le but (ceux de la validation globale), écrits avant la correction ; mesure du pas de fin d'un `Parallel` (la conséquence probable de l'état vérifié).
- Fichiers : `CasaEngine.Tests/Cutscenes/ManualClockParallelTests.cs` (nouveau).
- Validation : les nouveaux tests échouent sur la base, avec l'écart attendu (un pas au début, et un de plus à la fin d'un `Parallel` suivi d'une action, soit N + 2 pour N) ; le test de D4 montre le comportement actuel (un tour tous les deux pas) ; leurs valeurs sont écrites dans la note de la tâche. Ils restent marqués `Skip` avec la raison jusqu'à T1.2, pour que chaque commit reste vert.
- Commit : `test(cutscenes): measure the steps of parallel branches on a game-driven clock`
- Mesure sur la base `58abec74c` (2026-12-11, tests sans `Skip`) : `Parallel[Event a, Sequence[WaitFrames N, Event b]]` donne `a@1`, `b@N+1` (N = 1, 7, 40) ; `Parallel[At N/15 s [Event c]]` donne `c@N+1` dès N = 1 ; `Sequence[Parallel[WaitFrames N, WaitFrames 1], Event d]` donne `d@N+2` (N = 1, 5, 30) ; le `Parallel` imbriqué donne `e@2`, `g@6`, `f@8` au lieu de 0, 3, 6 (un pas par niveau) ; la même piste seule donne `start@0 ramp@4 impact@13 end@13`, dans un `Parallel` d'une branche tout un pas plus tard ; `Repeat{0}[Parallel[Event x]]` reste `Playing` après 10 pas (pas d'échec) ; `Repeat{0}[Parallel[Event lap, Wait 1/15 s]]` donne `lap@1`, `lap@4` en 6 pas (un tour tous les trois pas) ; un `Play` d'un `Parallel[Event next]` depuis un gestionnaire au pas 0 lève `next@2` (la racine au pas 1, la branche au pas 2). `Step()` avec un `Parallel` actif n'alloue pas : ce test passe déjà et reste actif. Les autres (8 tests, 12 cas) restent `Skip` jusqu'à T1.2.

### ✅ T1.2 — La correction

- Objectif : P1 et P2 selon les réponses approuvées ; D4 garanti par le mécanisme (borne de la reprise dans le même `Update` avec P2 a) ; P3 vérifié par un test.
- Arrêt : si la borne de D4 ne tient pas sans allocation par pas (D3), la tâche passe en ⚠️ Blocked avec la question dans « Points ouverts ».
- Fichiers : `CoroutineManager.cs` et `CutsceneDirector.cs` (P2 a), ou `CutsceneActionCoroutineFactory.cs` seul (P2 b) ; `CutsceneActionCoroutineFactory.cs` pour le `PlayClip` sans attente (P2 a) ; tests.
- Validation : builds ; les tests de T1.1 passent sans `Skip` ; tous les tests des cutscenes et des coroutines passent ; test d'allocation avec un `Parallel`.
- Commit : `fix(cutscenes): start the branches of a parallel on its step under a game-driven clock`
- Note (2026-12-11) : P2 (a). `CoroutineManager.RunsStartedCoroutinesInSameUpdate` (interne, posé par le directeur à horloge du jeu) : l'`Update` fait tourner les coroutines actives au début, puis celles lancées pendant lui, dans l'ordre de lancement, puis reprend une coroutine dont la poignée attendue a fini, jusqu'à ce que rien ne bouge ; une instruction reste vérifiée une fois par `Update`. Deux entiers par instance (`LastUpdateSerial`, `DeferredInUpdateSerial`), aucune allocation. P3 : la racine d'un `Play` part par `StartCoroutineOnNextUpdate`. D4 : sur l'horloge du jeu, un tour de `Repeat` sans fin passe un pas seulement si `ManualStepIndex` a avancé pendant lui ; c'est la borne de la boucle. `PlayClip` `wait: "none"` attend un pas avant sa première pose. Le directeur du monde ne change pas. Validation : builds des deux solutions, 0 erreur ; tests des cutscenes et des coroutines 2032/2032 (les 12 cas de T1.1 sans `Skip`, plus un test du `PlayClip` sans attente, en `Sequence` et en `Parallel`) ; suite complète 11712/11713, seul échec `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, instable connu, qui passe seul (27/27 dans sa classe).

## Phase 2 — Documentation et démo

### ✅ T2.1 — Documentation et démo

- Objectif : le doc des cutscenes (section de l'horloge avancée par le jeu) dit la règle des branches ; les pas de la démo sont mesurés de nouveau et écrits (P4).
- Fichiers : `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`, `docs/engine/demos-check-notes.md`, `CasaEngine.Demos/Demos/CutsceneManualClockDemo.cs` si P4 (b).
- Validation : `bash Tools/check-docs.sh --strict` ; démo lancée deux fois, mêmes pas, journal sans erreur.
- Commit : `docs(cutscenes): document parallel branches on a game-driven clock`
- Note (2026-12-11) : P4 (a), la démo ne change pas. Lancée deux fois 30 s (`CASAENGINE_START_DEMO`, depuis `CasaEngine.Demos/`, verrou pris et rendu) : sept et huit lectures, toutes avec `arrived` au pas 12, `hit` au pas 23, `done` au pas 35 (avant : 14, 25, 37 ; la huitième lecture du second lancement coupée par la fin des 30 s avant `done`), aucune erreur au journal ; l'image n'est pas vue (recette). Doc : règle des branches dans la section « Game-driven clock (ADR-0304, ADR-0306) », en-tête du doc, `demos-check-notes.md`. `check-docs --strict` sans sa boucle `SIZE` : 0 violation.

### ✅ T2.2 — Vérification et recette

- Objectif : un vérificateur indépendant contre la validation globale ; recette de l'auteur sur la démo.
- Validation : verdict CONFIRMED ; la recette reste 🧪 jusqu'à l'auteur.
- Commit : `docs(plan): record the verification of parallel branches on a game-driven clock`
- Note (2026-12-12) : vérificateur indépendant sur `bac5ba427` : **CONFIRMED** sur les sept points de la validation globale (builds 0 erreur ; cutscenes et coroutines 2032/2032 ; suite complète 11713/11713 dans son passage), avec des sondes hors dépôt (imbrications, `Repeat` imbriqués, `Play` depuis `Ended`, exceptions). Avis reportés : A1 (P3) un `Repeat{Count=K}` dont les tours ne prennent aucun pas coûte O(K²) dans un pas (16 000 tours : 755 ms ; il finit, ce n'est pas un blocage) ; A2 (P4) après une exception relancée en mode debug, le reste du pas est perdu, comme dans l'ancien chemin ; A3 (P4) la boucle n'a pas de borne propre, elle repose sur D4, comme l'ADR le dit. Recette de l'auteur sur la démo (pas 12, 23 et 35), sur le `main` fusionné après le plan D : « recette OK » (2026-12-12).

---

## Points ouverts

À trancher pendant l'exécution, ou à remonter en ⚠️ Blocked si la réponse manque.

| Réf | Point |
|---|---|
| O1 | **Base et ordre avec la branche de l'instant de départ d'un clip** (`chantier/sequence-clip-start`, non fusionnée). Ce plan part de `06d51b4be`. Les deux branches touchent `CutsceneActionCoroutineFactory.cs` à des endroits différents (`ClipDrive` et `TryStartPlayClip` pour l'une, le `Parallel` et peut-être le `PlayClip` sans attente pour l'autre). Elles se fusionnent dans l'ordre que choisit l'auteur. Partir plutôt de `chantier/sequence-clip-start` est possible si l'auteur le préfère. |
