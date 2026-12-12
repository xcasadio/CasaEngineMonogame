# Plan agent IA — Un clip de cutscene qui commence à un instant donné

Suite de [sequence-manual-clock-tasks.md](sequence-manual-clock-tasks.md) (ADR-0304) et de [sequence-entity-gestures-tasks.md](archive/sequence-entity-gestures-tasks.md) (ADR-0303).

Un jeu qui joue la boucle de repos de ses personnages par une cutscene veut la commencer **à un instant du clip** que le jeu choisit au lancement. Par exemple, chaque personnage reprend sa boucle décalée d'un nombre d'images que tient l'état du jeu, pour que deux personnages identiques ne bougent pas ensemble.

Aujourd'hui, `PlayClip` part toujours du temps 0 du clip (`TryStartPlayClip`, `CutsceneActionCoroutineFactory.cs:1232-1283`). Aucun champ ne fixe un instant de départ. Le jeu devrait sinon poser le clip lui-même à chaque pas, ce que la cutscene doit justement faire à sa place.

Ce plan ajoute à `PlayClip` un **instant de départ**, en secondes du clip, fixe ou ajouté par un paramètre de lecture. C'est la propriété « Clip In » d'un clip de Timeline d'Unity, l'argument `InTimeToStartMontageAt` de `UAnimInstance::Montage_Play` d'Unreal et `seek` après `play` sur l'`AnimationPlayer` de Godot (les liens exacts sont relevés dans l'ADR, T0.1).

Les choix propres à ce plan sont les points P1 à P4. **Plan approuvé par l'auteur le 2026-12-11, P1 à P4 = (a), avec exécution autonome.**

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Le plan livre, en ajouts seulement :

1. **Un instant de départ pour `PlayClip`.**
   - Le champ `start_seconds` donne un instant fixe, en secondes du clip, et le champ `start_seconds_add` nomme un paramètre de lecture ajouté à cet instant (même règle que `MoveRelative.stop_distance_add`, ADR-0303 P3).
   - Le clip est posé à cet instant quand l'action commence, puis avance comme aujourd'hui, sous le directeur du monde comme sous un directeur à horloge manuelle (ADR-0304).
2. **La validation, la sérialisation, l'inspecteur et la timeline de l'éditeur** pour ces deux champs.
3. **ADR, documentation, tests.**

Un `PlayClip` sans ces champs garde exactement son comportement, et un fichier `.cutscene` existant se lit et se réécrit à l'identique.

## État vérifié du dépôt (2026-12-11)

Base : `main` du moteur à `06d51b4be` (ADR-0304 fusionnée). Branche de ce plan : `chantier/sequence-clip-start`.

- **Le lancement d'un clip.** `TryStartPlayClip` règle la vitesse, puis appelle `CrossFadeToAnimation` si `fade_seconds` > 0, sinon `PlayAnimation(clip, loop)` (`CutsceneActionCoroutineFactory.cs:1265-1275`). Le clip part de son temps 0.
- **Sous le directeur du monde**, l'action attend ensuite `HasAnimationEnded` ou un changement d'`AnimationPlayGeneration` (`:469-490`). `SeekAnimation(seconds)` existe sur `SkinnedMeshComponent` et ne lève aucun événement de clip (ADR-0304 P6, `AnimationController.cs:283-300`).
- **Sous un directeur à horloge manuelle**, `ClipDrive.Pose(k)` pose `(k + 0,5) / cadence × vitesse`, finit au pas `StepsFor(durée / vitesse)`, et `DriveAnimation` distribue les images clés entre la pose précédente et la nouvelle (`:868-925`, ADR-0304 P3, P6).
- **Les paramètres de lecture.** `CutscenePlayParameters.GetParameterReference` donne le nom de paramètre que lit une action ; aujourd'hui seulement `MoveRelative.stop_distance_add` (`CutscenePlayParameters.cs:22-31`). `CutsceneDirector.ReportMissingParameters` rend la lecture `Invalid` quand un nom n'est pas fourni (`CutsceneDirector.cs:419-455`).
- **Les fichiers d'un champ de `PlayClip`.** `fade_seconds` passe par `PlayClipCutsceneActionData.cs`, `CutsceneAssetJsonSerializer.cs:404, 734`, `CutsceneValidator.cs:289-302`, `CutsceneActionPropertyEditor.cs:238`, `CutsceneReadOnlyDocumentBuilder.cs` ; la barre de la timeline vient de `CutsceneTimelineProjection.PlacePlayClip` (`CutsceneTimelineProjection.cs:341-370`).

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Ajouts seulement : sans `start_seconds` ni `start_seconds_add`, `PlayClip` ne change pas, ni son format écrit (les deux champs ne sont écrits que s'ils diffèrent de leur défaut). |
| D2 | L'instant de départ est en secondes **du clip** (à la vitesse 1), comme le « Clip In » d'Unity : `start = start_seconds + paramètre`. La vitesse s'applique ensuite au temps écoulé. |
| D3 | Sous un directeur manuel, le pas k montre `start + (k + 0,5) / cadence × vitesse` (ADR-0304 P3 décalée de `start`), et un clip non bouclé finit au pas `StepsFor((durée − start) / vitesse)` (au moins 1). |

## Choix à faire approuver (la recommandation vient en premier)

| Réf | Question | Réponses |
|---|---|---|
| P1 | Quelle forme pour l'instant de départ ? | **(a) Deux champs : `start_seconds` (nombre ≥ 0, défaut 0) et `start_seconds_add` (nom d'un paramètre de lecture, ajouté), sur le modèle de `stop_distance` et `stop_distance_add`.** Un instant fixe s'édite dans l'inspecteur ; un instant que le jeu choisit passe par le paramètre. (b) Le paramètre seul. (c) Une phase normalisée de 0 à 1 de la durée du clip. |
| P2 | Que fait un départ au-delà de la durée ? | **(a) Un clip bouclé part de `start` modulo sa durée ; un clip non bouclé part de sa durée : il montre sa dernière pose et finit au premier pas (directeur manuel) ou à la première mise à jour (directeur du monde).** Un paramètre négatif rend la lecture `Invalid`, avec un message qui nomme l'action. (b) La lecture est refusée au `Play` dès que `start` dépasse la durée. |
| P3 | Et avec un fondu (`fade_seconds` > 0) ? | **(a) Refusé par le validateur : un `PlayClip` ne peut pas avoir à la fois un fondu et un instant de départ (aucun besoin connu ; le fondu de `CrossFadeToAnimation` n'a pas d'instant de départ).** (b) Le clip d'arrivée du fondu part de `start`. |
| P4 | Les images clés d'événement placées avant `start` sont-elles levées ? | **(a) Non : le clip commence à `start`, comme un « Clip In » ; seules celles qu'il franchit ensuite sont levées (sous le directeur manuel, la distribution de la première pose part de `start`).** (b) Oui, toutes celles de 0 à `start` au premier pas. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/sequence-clip-start`**, créée depuis `main` (`06d51b4be`). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`). **Tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : la pose d'un pas est un chemin chaud (pas d'allocation, de LINQ ni de closure par pas) ; le runtime ne dépend pas de l'éditeur ; aucun nom de jeu ni de projet dans le code, les docs ou les commits.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout vert, hors échecs instables connus (passent seuls).
- **Directeur manuel** (tests, 15 pas par seconde, clip STEP de N clés à 1/15 s) : avec un départ de s/15 s (fixe, par paramètre, ou les deux), le pas k montre la clé `s + k` (modulo N pour une boucle) ; un clip non bouclé finit après `N − s` pas ; une image clé placée avant le départ n'est pas levée, une placée après l'est une fois, au pas qui la franchit.
- **Directeur du monde** (tests) : le clip est posé au départ quand l'action commence, puis avance avec le monde ; `wait: "end"` finit quand le reste du clip est joué.
- **Non-régression** : un `PlayClip` sans les nouveaux champs se comporte et s'écrit comme avant (tests existants inchangés, aller-retour JSON identique).
- **Éditeur** : l'inspecteur montre et modifie les deux champs ; la barre de timeline d'un clip non bouclé mesure (durée − `start_seconds`) / vitesse ; le validateur signale un `start_seconds` négatif ou non fini, un nom de paramètre invalide, et un départ combiné à un fondu (P3).

---

## Phase 0 — Décision

### ✅ T0.1 — ADR de l'instant de départ d'un clip

- Objectif : ADR-0305 (statut `Proposed`) qui fixe D1 à D3 et les choix P1 à P4 approuvés, avec les références à Unity, Unreal et Godot.
- Fichiers : `docs/decisions/0305-cutscene-clips-may-start-at-a-given-time.md`, `docs/decisions/README.md`.
- Validation : `bash Tools/check-docs.sh --strict` sans violation (sans la boucle `SIZE` si elle dépasse le temps permis, comme au plan précédent).
- Commit : `docs(decisions): record cutscene clips that start at a given time`
- Validation (2026-12-11) : `bash Tools/check-docs.sh --strict` sans la boucle `SIZE` (trop longue) : 0 violation. Les liens Unity, Unreal et Godot sont dans l'ADR.

## Phase 1 — Runtime et éditeur

### ✅ T1.1 — Le champ, sa lecture et sa validation

- Objectif : D1, P1, P3.
  - `PlayClipCutsceneActionData.StartSeconds` (float, défaut 0) et `StartSecondsAddParameter` (string, null par défaut).
  - Sérialisation `start_seconds` et `start_seconds_add`, écrits seulement hors défaut ; lecture avec les erreurs de format existantes.
  - Validateur : `start_seconds` fini et ≥ 0 ; nom de paramètre valide ; refus d'un départ avec un fondu (P3).
  - `CutscenePlayParameters.GetParameterReference` rend aussi le paramètre de `PlayClip`, donc `ReportMissingParameters` le contrôle au `Play`.
- Fichiers : `PlayClipCutsceneActionData.cs`, `CutsceneAssetJsonSerializer.cs`, `CutsceneValidator.cs`, `CutscenePlayParameters.cs` ; tests.
- Validation : builds ; tests d'aller-retour JSON (avec et sans les champs), du validateur et d'un paramètre manquant.
- Commit : `feat(cutscenes): read and validate the start time of a clip`
- Validation (2026-12-11) : les deux solutions buildent sans erreur ; `PlayClipStartTests` (12 tests : aller-retour JSON avec et sans les champs, validateur, refus avec un fondu, paramètre manquant rendant la lecture `Invalid`) et les 1642 tests des cutscenes passent.

### ✅ T1.2 — Le départ sous les deux directeurs

- Objectif : D2, D3, P2, P4.
  - Directeur du monde : après `PlayAnimation`, `SeekAnimation(start)` (borné selon P2), puis l'attente actuelle.
  - Directeur manuel : `ClipDrive` décale la pose de `start` et calcule le pas de fin sur le reste du clip ; la distribution des images clés de la première pose part de `start` (P4).
  - Un paramètre négatif ou non fini fait échouer l'action avec un message qui la nomme.
- Fichiers : `CutsceneActionCoroutineFactory.cs`, au besoin `AnimationController.cs` (point de départ de la distribution) ; tests.
- Validation : builds ; tests de la Validation globale (directeur manuel et directeur du monde) ; pas d'allocation par pas (test existant étendu).
- Commit : `feat(cutscenes): start a clip at a given time`
- Validation (2026-12-11) : les deux solutions buildent sans erreur ; `PlayClipStartPlaybackTests` (9 tests) et les 1651 tests des cutscenes passent. Directeur manuel : un départ de 2/15 s montre (2 + k + 0,5)/15 au pas k, lève `hit` (3/15 s) au pas 1 et finit au pas 8 ; un départ de 1/15 + 3/15 s par paramètre saute `hit` et finit au pas 6 ; une boucle de 4 pas partie à 6/15 s boucle aux pas 2 et 6 ; un départ au-delà de la durée finit au pas 0 sur la dernière pose ; un départ négatif fait échouer l'action en la nommant ; 1000 pas d'une boucle avec départ n'allouent rien. Directeur du monde : le clip est posé au départ, saute `early` et lève `late`, finit sur le reste ; une boucle part du départ modulo son cycle ; sans départ, rien ne change.
- O1 tranché par la lecture : `AnimationState.Seek` pose le temps sans lever d'événement, et `DriveCurrentState` distribue ensuite à partir de ce temps. Un seek au départ dans `TryStartPlayClip`, avant la lecture du compteur, suffit sous les deux directeurs ; `SeekAnimation` ne change pas `AnimationPlayGeneration`.

### ✅ T1.3 — L'éditeur

- Objectif : l'inspecteur (`Number` pour `start_seconds`, `Text` pour `start_seconds_add`, à la façon de `stop_distance_add`), le document en lecture seule, et la barre de timeline d'un clip non bouclé, de longueur (durée − `start_seconds`) / vitesse, bornée à 0.
- Fichiers : `CutsceneActionPropertyEditor.cs`, `CutsceneReadOnlyDocumentBuilder.cs`, `CutsceneTimelineProjection.cs` ; tests de `CasaEngine.Tests/EditorServices/Cutscenes/`.
- Validation : builds ; tests de l'inspecteur, du document et de la projection.
- Commit : `feat(editor): edit the start time of a cutscene clip`
- Validation (2026-12-11) : les deux solutions buildent sans erreur ; les 2012 tests `Cutscene` passent, dont : l'inspecteur liste `start_seconds` (minimum 0) et `start_seconds_add`, le document en lecture seule les montre, une valeur mal formée est une perte au chargement, et la barre d'un clip non bouclé mesure (durée − `start_seconds`) / vitesse, bornée à 0, celle d'une boucle reste la durée. L'inspecteur est construit depuis la liste des propriétés : il n'a pas été regardé dans l'éditeur lancé.

## Phase 2 — Documentation et vérification

### ✅ T2.1 — Documentation et démo

- Objectif : la doc moteur des cutscenes (section `PlayClip` et section « Game-driven clock ») et de l'éditeur ; `CutsceneManualClockDemo` lance la boucle de repos de chaque acteur avec un départ décalé, par paramètre.
- Validation : démo lancée une fois, journal sans erreur ; `bash Tools/check-docs.sh --strict`.
- Commit : `docs(cutscenes): document the start time of a clip`
- Validation (2026-12-11) : doc moteur (tableau des actions, gestes d'entité, horloge avancée par le jeu, paramètres de lecture) et doc de l'éditeur (inspecteur, barre de timeline) ; `CutsceneManualClockDemo` joue la boucle de repos de chaque acteur par un directeur à horloge manuelle et un asset de repos, avec une phase par paramètre (0 s et 0,4 s). Démo lancée deux fois (une capture, puis 30 s) : les deux acteurs ne bougent pas ensemble, `arrived`, `hit` et `done` restent aux pas 14, 25 et 37, aucune erreur au journal. Build `CasaEngine.MonoGame.sln` sans erreur ; `check-docs.sh --strict` sans la boucle `SIZE` : 0 violation.

### ✅ T2.2 — Vérification indépendante

- Objectif : une vérification neuve (rôle `verifier`) de la Validation globale.
- Commit : `docs(plan): record the verification of the clip start time`
- Validation (2026-12-11) : `verifier` (opus, effort élevé) : **CONFIRMED** sur `e62392e63..6a69670d6`. Les deux solutions buildent sans erreur ; suite complète 11726 tests, trois passes : 1 à 2 échecs hors cutscenes, instables (physique, audio), qui passent seuls ; filtre `Cutscene` et `PlayClip` 2035/2035 ; une sonde de 27 contrôles (vitesse 2 avec départ, boucle partie pile à une période, départ fixe plus paramètre négatif, boucle `wait: none` sous horloge manuelle, aller-retour JSON sans les champs identique) passe, sauf un écart propre à la sonde (id d'asset régénéré). Deux remarques P4 : une image clé pile au départ n'est pas levée (conforme à P4, maintenant écrit dans la doc moteur) ; la doc confondait `Invalid` et `Failed` pour un paramètre manquant (corrigé). Recette de l'auteur (démo `CutsceneManualClockDemo`, boucles de repos décalées), sur le `main` fusionné avec le plan E : « recette OK » (2026-12-12).

---

## Points ouverts

À trancher pendant l'exécution, ou à remonter en ⚠️ Blocked si la réponse manque.

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | (tranché en T1.2) La distribution des images clés de la première pose sous le directeur manuel part aujourd'hui du temps de l'état du contrôleur (0 après `PlayAnimation`) : T1.2 dira, par la lecture de `DriveCurrentState`, s'il suffit de poser l'état à `start` avant la première pose (sans lever d'événement) ou s'il faut un argument de plus. | T1.2 |

## Hors périmètre

- Un instant de fin (« Clip Out ») ou une plage de lecture : aucun besoin connu.
- Le fondu avec instant de départ (P3).
- La durée d'un asset calculée sans le jouer (M7).
