# Plan agent IA — Appuis perdus après un changement de monde lancé par `ExitOnInput`

Demande d'un projet consommateur, le 2026-11-25. Après le saut d'un film par `ExitOnInput`, l'écran ouvert dans le monde suivant perd des appuis de navigation. Le même écran, atteint par la fin normale du film, n'en perd aucun.

La cause n'est pas encore prouvée. Ce plan commence donc par un diagnostic (phase 0). La correction (phase 1) sera écrite d'après ce diagnostic, puis soumise à l'auteur. L'approbation de ce plan ne vaut pas approbation de la phase 1.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

- Trouver, par la mesure, où se perdent les appuis : lecture des appareils, `UINavigationInput`, desktop MGUI ou cadence des images.
- Puis corriger, avec un test de non-régression, dans un plan de phase 1 soumis à part.

## État vérifié du dépôt (2026-11-25)

- `main` = commit `fbf4a233`, pointeur utilisé par le projet consommateur : pas de divergence (A-15 du projet consommateur).
- Aucune modification préexistante dans l'arbre de travail de ce dépôt.
- Le chargement d'un monde vide les vues (`ViewManager.Clear()`) puis les recrée (`GameManager.cs` l.137-148). Chaque vue a son `UIRoot`, créé à l'ajout de la vue et libéré à son retrait (`CasaEngineGame.cs` l.472-473).
- `CutsceneInputWatch` possède son propre `InputMappingManager`, alimenté par une copie du mapping (`CutsceneActionCoroutineFactory.cs` l.794, `CutsceneInputWatch.cs`). Rien n'y est partagé avec la navigation de l'UI, à la lecture.
- `UINavigationInput` ignore une entrée tenue à sa première lecture jusqu'à son relâchement (`UINavigationInput.cs` l.129-136).

## Faits mesurés dans le projet consommateur

Launcher en Debug, au commit `fbf4a233`.

**Enchaînement.** Le monde A joue une cutscene, qui :

1. ouvre un écran avec un élément `<Video>` (`OpenScreen`) ;
2. arme `ExitOnInput` (Entrée ou bouton A de la manette) ;
3. attend en boucle.

L'entrée lance une cutscene `FadeScreenFrames` (5 images), puis `WaitFrames` (1 image), puis `ChangeWorld` vers le monde B. Le monde B ouvre un écran à deux boutons, avec `default_focus` et `focus_wrap: vertical`.

**Chemin témoin.** Le monde B est aussi atteint par la commande de fin du film (`change_world`).

**Mesures.** Les touches sont simulées par `keybd_event` : flèche tenue 80 ms, Entrée tenue 150 ms, une capture 500 ms après chaque flèche.

| Chemin | Essais | Appuis perdus |
| --- | --- | --- |
| Témoin, fin du film | 5 lancements, 51 appuis | 0 |
| Saut par `ExitOnInput` | 11 lancements, 79 appuis | 4 à 5, isolés, à des rangs variables |

**Appuis plus brefs qu'une image.** Un appui et un relâchement envoyés ensemble par `SendKeys` agissent sur le chemin témoin. Après le saut, le premier appui est perdu dans 3 lancements sur 4.

**Entrée relâchée avant le changement de monde.** Avec Entrée tenue 30 ms, un seul lancement : l'appui suivant marche.

**Hors de cause.** Un appui perdu reproduit avec un écran du monde B sans `on_open_command`, donc sans attente de fondu (`wait_fade`).

**Charge du processus.** 5 % de CPU 3 s après l'ouverture de l'écran sauté, contre 17 % sur le chemin témoin. Une mesure de chaque côté, non expliquée.

**Inconnu.** Où l'appui se perd, et pourquoi seulement après le saut.

## Décisions verrouillées

Aucune pour l'instant. Les décisions de la correction viendront avec la phase 1.

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/input-loss-after-cutscene-world-change`**, créée depuis `main`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln`) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive (détail dans `AGENTS.md` et les règles par chemin).
- Le diagnostic ne laisse aucun code dans un commit : l'instrumentation est locale et retirée avant le commit de la tâche.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, le test de non-régression de la phase 1 compris.
- Smoke : dans le projet consommateur, le saut par `ExitOnInput` puis 50 appuis tenus 80 ms ne perdent aucun appui, comme sur le chemin témoin.

---

## Phase 0 — Diagnostic

### ✅ T0.1 — Reproduire dans un projet du moteur

- Objectif : reproduire sans le projet consommateur, pour un diagnostic et un futur test sans ses données.
- Fichiers : aucun fichier suivi ; le projet de reproduction reste local, et ce plan reçoit son résultat.
- Étapes :
  1. Construire un petit projet local avec deux mondes et un clip synthétique. Le monde A ouvre un écran `<Video>` et arme `ExitOnInput` ; l'entrée lance `FadeScreenFrames`, puis `ChangeWorld` vers le monde B. Le monde B ouvre un écran à deux boutons, avec `default_focus` et `focus_wrap`. Le chemin témoin passe par la commande de fin du film.
  2. Lancer chaque chemin avec la même séquence d'appuis simulés que dans les mesures ci-dessus, et compter les appuis perdus.
- Validation : le taux de perte du saut diffère de celui du témoin, ou bien la tâche note que la reproduction échoue et ce qui différait.
- **Résultat (2026-11-26)** : l'auteur a lancé `InputLossRepro.json` dans le lanceur autonome (pas dans le Play de l'éditeur). Entrée et le bouton A ont chacun déclenché le saut jusqu'à `NAVIGATION REPRO`; 10/10 pressions distinctes de `Bas` ont changé le focus après chaque saut. Aucune perte dans le projet synthétique : la reproduction isolée n'est pas obtenue. Les pertes antérieures avaient été observées dans le projet consommateur, avec ses écrans et sa séquence d'introduction ; cette différence de contexte reste à mesurer en T0.2. Les injections clavier initiales n'ont pas déclenché le saut ; l'essai physique de l'auteur l'a déclenché.
- Commit : `docs(ai-agent): record the input loss reproduction`

### ⚠️ T0.2 — Mesurer où l'appui se perd

- Objectif : situer la perte, sans rien corriger.
- Fichiers : instrumentation locale, retirée avant le commit ; ce plan reçoit les mesures.
- Étapes :
  1. Journaliser par image, sur les deux chemins : durée de l'image, état tenu des touches lu par `UINavigationInput`, masques `_heldInputs` et `_ignoredInputs`, appel à `TryHandleInputAction` et son résultat, élément focalisé du desktop.
  2. Sur les mêmes chemins, journaliser les vues vivantes et leurs `UIRoot`, les écrans de chaque pile, et l'état du film interrompu (décodeur, lecture, libération).
  3. Comparer un appui perdu avec un appui reçu.
- Validation : le plan nomme l'étape où l'appui disparaît, avec l'extrait de journal qui le montre ; ou il passe en ⚠️ avec ce qui manque.
- **Mesures (2026-11-26)** : lanceur autonome instrumenté, essais physiques de l'auteur sur le projet consommateur. L'auteur signale « recette OK » pour les deux chemins. Après le changement de monde, le journal contient 47 actions `NavigateDown` après un saut et 58 après la fin naturelle ; chacune est traitée et change le focus. Ce sont des actions reçues, pas un décompte indépendant des appuis physiques : elles ne permettent pas d'exclure un appui non échantillonné.
- **Exemple, sur chaque chemin** : état lu `raw=40`, `ignoredBefore=0`, `ignoredAfter=0`, `previous=0`, `suspended=False`, focus `TitleContinue` ; puis `NavigateDown`, `handled=True`, focus `TitleNewGame`. L'ancien `UIRoot` est libéré avec deux écrans dans sa pile et un nouveau est créé. L'état du décodeur vidéo n'a pas été instrumenté.
- **Blocage** : aucun appui perdu n'a été identifié dans ces essais ; il n'y a pas d'extrait comparable pour localiser une perte. La durée `ElapsedGameTime` enregistrée ne constitue pas à elle seule une mesure de la durée réelle entre images. L'instrumentation locale a été retirée. Les mesures précédentes par injection restent à confirmer par un dispositif dont les appuis et leur durée sont attestés indépendamment.
- Commit : `docs(ai-agent): record where navigation presses are lost`

### ⏳ T0.3 — Proposer la correction

- Objectif : écrire la phase 1 (tâches, fichiers, test de non-régression, ADR si une décision d'architecture ou d'API est prise), puis la soumettre à l'auteur.
- Fichiers : ce plan.
- Étapes :
  1. Rédiger la phase 1 d'après T0.2.
  2. Écrire ses décisions dans « Décisions verrouillées », marquées « proposées ».
  3. S'arrêter pour approbation.
- Validation : l'auteur approuve la phase 1.
- Commit : `docs(ai-agent): plan the input loss fix`

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
| --- | --- | --- |
| O1 | Le moteur doit-il garantir qu'un appui et son relâchement dans la même image comptent pour un appui ? Sur le chemin témoin, cela marche aujourd'hui ; ce n'est écrit nulle part. | T0.3 |
| O2 | La baisse de charge du processus après le saut est-elle liée, par exemple une cadence d'images différente ? À confirmer par T0.2. | T0.2 |
| O3 | Comment reproduire un appui perdu avec une émission et un comptage indépendamment vérifiables ? Les essais physiques sur le projet consommateur n'ont fourni aucun appui perdu identifié. | T0.2 |

## Hors périmètre

- Changer le comportement d'`ExitOnInput`, de `ChangeWorld` ou de l'élément `<Video>` au-delà de ce que la phase 1 démontrera nécessaire.
- La navigation des écrans hors de ce scénario.
