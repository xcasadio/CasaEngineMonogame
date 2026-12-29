# Plan agent IA — Cutscenes à rôles, lectures simultanées et événements

Plan d'exécution d'un premier pas vers des séquences d'action réutilisables, sur le modèle des capacités des moteurs modernes : un même asset est joué par des acteurs différents, plusieurs fois en même temps dans un monde, et prévient le jeu à des instants nommés. Voir Unreal (Gameplay Ability, Anim Montage, Anim Notify), Unity (Timeline à liaisons de pistes, Signals) et Godot (AnimationPlayer et pistes de méthode).

Les décisions de principe ont été arbitrées par l'auteur le 2026-12-11 :
- le moteur fournit des actions génériques ;
- le jeu répond à des événements nommés, sans enregistrer ses propres types d'action ;
- l'arbre d'actions reste le modèle sauvegardé ;
- les liaisons d'aperçu se rangent dans un monde de démonstration, plus tard.

Les choix propres à ce plan sont les points P1 à P6. **Le plan est approuvé par l'auteur le 2026-12-11, avec P1 à P6 tels que recommandés (option (a) pour chacun), exécution en mode AUTO.**

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Le plan livre, sans rien retirer à l'existant :

1. **Rôles.** Un `.cutscene` déclare des rôles (`"roles": ["attacker", "target"]`). Ses actions visent une entité par rôle (`"entity": "$target"`), et le jeu lie chaque rôle à une entité au lancement.
2. **Lectures simultanées.** Le jeu crée, sur un monde, des lecteurs de cutscene en plus du lecteur du monde. Chacun joue sa propre lecture, avec ses propres garanties de fin et d'arrêt. Le même asset peut ainsi jouer deux fois en même temps, avec des liaisons différentes.
3. **Événement.** Une action `Event` (nom, charge facultative) prévient le jeu, à son instant, par un événement du lecteur.
4. **Éditeur.** Il lit, montre et modifie les rôles et l'action `Event` :
   - catalogue, inspecteur, durée nulle sur la timeline ;
   - choix d'un rôle là où l'on choisit une entité.

   Son aperçu dit clairement qu'un rôle n'est pas lié.
5. **ADR, documentation, démo et tests.**

## État vérifié du dépôt (2026-12-11, `main` = `4fc3be373`)

Commandes : `rg`, `sed -n`, `git log` sur la branche `chantier/sequence-roles-events`, créée depuis `4fc3be373`.

- **Une seule lecture par monde.**
  - `WorldRuntimeSystems` crée un seul `CutsceneDirector` (`CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs:12`).
  - `Update` avance son horloge après la mise à jour des coroutines (`:23-25`), et `Clear` l'arrête (`:32`).
  - `World.CutsceneDirector` y renvoie (`World.cs:189`), et le démarrage d'un monde y joue sa cutscene (`World.cs:841`).
- **`CutsceneDirector` porte l'état d'une seule lecture.**
  - L'état comprend le jeton, l'état courant, l'horloge, la veille de saisie, les agents de navigation et l'état de débogage (`CutsceneDirector.cs:12-25`).
  - `Play` remplace la lecture en cours (`:86-118`).
  - Ses coroutines sont possédées par le lecteur lui-même (`StartCoroutine(…, this, …)`, `:117`, et `StopAllCoroutines(this)`, `:209`), comme les demandes de mouvement (`CharacterMotion.CancelOwner(this)`, `:210`).
  - Le constructeur est public (`:27`). Un second lecteur créé par le jeu n'aurait cependant pas d'horloge avancée (`AdvancePlayClock` n'est appelé que pour celui du monde) et ne serait pas arrêté par `Clear`.
- **Résolution des entités.** Toutes les actions qui visent une entité passent par `FindEntityByName(world, name)`, une recherche exacte sur `Entity.Name` (`CutsceneActionCoroutineFactory.cs:931-943`). La fabrique est `internal static`, et son `switch` est fermé (`:34` et suivantes). Les blocs `finally` de `PlayVideoSprite` et `PlayCameraTrack` contrôlent aussi par ce nom que l'entité est encore dans le monde (`:290-292`, `:341-343`) : avec deux entités de même nom, ce contrôle prend la première.
- **Format.**
  - `CutsceneAssetJsonSerializer.Save` écrit `id`, `name`, `type`, `version`, `schema_version` et `root_action` (`Serialization/CutsceneAssetJsonSerializer.cs:11-25`) ; `Load` ignore toute autre clé du haut du fichier (`:28-43`).
  - Un type d'action inconnu devient `UnknownCutsceneActionData` (`:420`), que le validateur refuse (`CutsceneValidator.cs:265-266`).
  - Le champ `entity` est une chaîne libre (`:62`, `:198`, `:472` et suivantes).
- **Actions.** 26 types (`CutsceneActionTypes.cs`). Les notifications `ActionStarted` et `ActionEnded` servent à l'observation seulement (ADR-0137), et `Ended` est levé au plus une fois par lecture (`CutsceneDirector.cs:32-48`).
- **Éditeur.**
  - Catalogue des types créables : `CasaEngine.EditorServices/Cutscenes/CutsceneActionCatalog.cs:28-55`.
  - Propriétés typées : `CutsceneActionProperty.cs`.
  - Durées projetées : `CutsceneActionDuration.cs`.
  - Fidélité du chargement : `CutsceneLoadFidelity.cs`, qui ne compare que `root_action`.
  - Liste des noms d'entité proposée par le détail : `CutsceneDetailsPanel.cs:337`, via `CutsceneAssetInspectorPanel.GetPreviewEntityNames` (`:141`).
  - L'aperçu joue une copie de l'asset sur le lecteur de son monde isolé (`CasaEngine.Editor/Runtime/CutscenePreviewSession.cs:522`).
- **Tests existants à suivre** : `CasaEngine.Tests/Cutscenes/CutsceneDirectorTests.cs`, `CutsceneAssetJsonSerializerTests.cs`, `CutsceneActionNotificationTests.cs`, `EditorServices/Cutscenes/CutsceneActionCatalogTests.cs`, `CutsceneActionPropertyEditorTests.cs`, `CutsceneActionDurationTests.cs`, `Editor/CutsceneDetailsPanelTests.cs`.
- **Démos de cutscene** : `CasaEngine.Demos/Demos/CutsceneMoveToDemo.cs`, `CutsceneNavigateToDemo.cs`.
- **Dernière ADR** : 0301. La prochaine est 0302 ; le numéro est à revérifier au moment de l'écrire.
- **Arbre de travail** : propre au départ.
- **Branches voisines.** `chantier/cutscene-timeline-comfort` (ADR-0280) touche la timeline. Elle est déjà dans `main` : aucun recouvrement attendu.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Le moteur offre des actions génériques. Le jeu répond à des événements nommés ; il n'enregistre pas de type d'action. |
| D2 | L'arbre d'actions reste le modèle sauvegardé ; la timeline reste sa projection (ADR-0137, ADR-0141). |
| D3 | Ajouts seulement. Un fichier existant se charge, se joue et s'enregistre comme avant, et l'API d'aujourd'hui (`World.CutsceneDirector`, `Play(asset)`, `Stop`, les événements) reste inchangée. |
| D4 | Les liaisons d'aperçu (rôle vers entité) ne sont pas dans ce plan. Elles viendront dans un monde de démonstration, par un plan d'éditeur ultérieur. |

## Choix à faire approuver (la recommandation vient en premier)

| Réf | Question | Options |
|---|---|---|
| P1 | Comment jouer plusieurs lectures dans un monde ? | **(a) Le monde crée des lecteurs en plus.** `WorldRuntimeSystems.CreateCutsceneDirector()` rend un `CutsceneDirector` neuf, que le monde inscrit : horloge avancée à chaque mise à jour, arrêt par `Clear`. `ReleaseCutsceneDirector(director)` l'arrête et le désinscrit. Chaque lecteur garde les garanties d'une lecture d'aujourd'hui, sans réécriture du lecteur. (b) Un seul lecteur qui tient plusieurs lectures, et `Play` rend un handle : il faut réécrire tout l'état de lecture du lecteur. |
| P2 | À quoi lie-t-on un rôle ? | **(a) À une `Entity`** (`IReadOnlyDictionary<string, Entity>`). Deux entités de même nom restent distinctes, et une entité retirée du monde pendant la lecture fait échouer l'action comme une entité introuvable. (b) À un nom d'entité. |
| P3 | Faut-il `WaitSignal` (une action que le jeu libère) ? | **(a) Non, pas dans ce plan.** Le premier usage connu n'en a pas besoin : `Event` suffit. On l'ajoutera au premier besoin. (b) Oui, avec `Signal(name)` sur le lecteur. |
| P4 | Faut-il la durée d'un asset au runtime ? | **(a) Non, pas dans ce plan.** Le jeu sait qu'une lecture est finie par `Ended`. La durée projetée reste un service de l'éditeur (`CutsceneActionDuration`). (b) Oui, dès maintenant. |
| P5 | Que fait un rôle non lié ? | **(a) `Play` ne démarre rien et met l'état à `Invalid`, avec un message de validation qui nomme le rôle**, comme pour un asset invalide. L'aperçu de l'éditeur affiche ce message. (b) Repli sur l'entité qui porte le nom du rôle. |
| P6 | Comment une action vise-t-elle un rôle ? | **(a) Par `$nom` dans le champ `entity` existant.** Aucun nouveau champ par action ; un nom sans `$` reste un nom d'entité. Un nom d'entité qui commencerait par `$` devient ambigu : le validateur le signale. (b) Par un champ `role` à côté d'`entity` sur chaque action. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/sequence-roles-events`**, créée depuis `main` (`4fc3be373`). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin :
  1. lancer la validation indiquée ;
  2. remplacer l'icône par `✅`, `🧪` ou `⚠️` ;
  3. ajouter une courte note de validation sous la tâche ;
  4. **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer.** Sinon : ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build** `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`. Une tâche reste 🧪 si le build est impossible.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session. **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, commits, docs de `docs/` et ADR en anglais. Les exemples restent génériques (une attaque, un attaquant, une cible).
- **Chemins chauds** : la résolution d'un rôle se fait au démarrage de l'action, pas à chaque image. Ni LINQ ni allocation par image.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- Les deux solutions buildent sans nouvel avertissement.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` passe. Les tests de cutscene existants passent sans modification (D3).
- La démo T3.1 montre un même asset joué deux fois en même temps sur deux entités, et les événements reçus par le jeu.
- L'éditeur ouvre un `.cutscene` à rôles et à `Event` sans perte de fidélité, et l'enregistre à l'identique.
- `python -I Tools/check_docs.py --strict` passe.

---

## Phase 0 — Décision

### ✅ T0.1 — ADR des rôles, des lectures simultanées et de l'événement

- Objectif : enregistrer P1 à P6 tels que l'auteur les a tranchés, avec le format (`roles`, `$nom`, `Event`) et l'API, au statut `Proposed`.
- Fichiers : `docs/decisions/0302-<titre>.md` (numéro revérifié), `docs/decisions/README.md`.
- Étapes :
  1. Écrire l'ADR avec le skill `adr` : contexte (état vérifié ci-dessus, ADR-0020, ADR-0088, ADR-0137, ADR-0141), décision, conséquences (ce qui reste hors du plan : `WaitSignal`, durée au runtime, liaisons d'aperçu, gestes d'entité).
  2. Ajouter la ligne à l'index.
- Validation : `bash Tools/check-docs.sh --strict`.
- Note : ADR-0302 écrite (`Proposed`), ligne ajoutée à l'index ; `bash Tools/check-docs.sh --strict` : 0 violation.
- Commit : `docs(decisions): record cutscene roles, concurrent plays and events`

## Phase 1 — Runtime

### ✅ T1.1 — Rôles déclarés dans l'asset

- Objectif : `CutsceneAsset.Roles` (liste ordonnée de noms), lu et écrit sous `"roles"` seulement quand la liste n'est pas vide, pour qu'un fichier sans rôle s'écrive comme avant. Le validateur refuse :
  - un nom de rôle vide, en double, ou qui n'est pas un identifiant (lettres, chiffres, `-`, `_`) ;
  - un `$nom` d'action qui n'est pas un rôle déclaré.
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneAsset.cs`, `Serialization/CutsceneAssetJsonSerializer.cs`, `CutsceneValidator.cs` ; tests dans `CasaEngine.Tests/Cutscenes/`.
- Étapes :
  1. Ajouter la propriété, la lecture et l'écriture, avec un message d'erreur de format qui donne le contexte.
  2. Ajouter au validateur le contrôle des rôles et des références `$`, pour chaque action qui a un champ `entity`.
  3. Tests :
     - aller-retour avec et sans rôles ;
     - un fichier existant sans `roles` est écrit à l'octet près comme avant ;
     - chaque erreur du validateur.
- Validation : build et tests.
- Note : `CutsceneAsset.Roles` (+ `RolesFormatError`, rempli par le chargeur si `roles` est mal formé et rapporté par le validateur), `CutsceneRoles` (préfixe `$`, nom valide, lecture du champ `entity` des dix actions qui en ont un), lecture/écriture de `roles` (écrit seulement si non vide), contrôles du validateur. Un nom de rôle valide = lettres ASCII, chiffres, `-`, `_` (voir la note de suivi). `CutsceneRolesTests` : 19 tests. Les deux solutions buildent (0 erreur). Tests de cutscene : 1518 réussis, 0 échec. Suite complète : 11231 réussis ; 1 à 2 tests d'allocation (`SegmentTriggerTests`, `CharacterControllerSolidTests`, `CharacterControllerWalkMeshTests`, un différent à chaque passage) échouent par intermittence sous la charge de la suite complète et passent isolément ; la suite complète sur `HEAD` a réussi une fois (11213 / 11213) : à traiter comme instables, sans lien avec les cutscenes.
- Note (suivi, commit `fix(cutscenes): accept only ASCII role names`) : décision de la session principale du 2026-12-11, un nom de rôle valide est fait de lettres ASCII, de chiffres, `-` et `_` (`char.IsAsciiLetterOrDigit`), et non plus de lettres Unicode. Trois noms refusés sont ajoutés aux tests (`créateur`, lettre pleine chasse, lettre cyrillique) ; l'ADR-0302 (D1) et le message du validateur le disent. La note ci-dessus (« lettres Unicode ») est remplacée par celle-ci.
- Commit : `feat(cutscenes): declare roles in a cutscene asset`

### ✅ T1.2 — Liaison des rôles au lancement

- Objectif : `CutsceneDirector.Play(CutsceneAsset asset, IReadOnlyDictionary<string, Entity> roles)`.
  - `Play(asset)` reste l'appel sans liaison.
  - Un rôle déclaré mais non lié donne le cas P5.
  - Une action qui vise `$nom` résout, à son démarrage, la **référence** `Entity` liée, jamais un nom.
  - « Encore dans le monde » se contrôle par identité de référence (l'entité est dans `world.Entities`), jamais par le nom. Une entité liée absente fait échouer l'action comme une entité introuvable.
  - Les liaisons d'une lecture ne survivent pas à sa fin ni à son remplacement.
- Fichiers : `CutsceneDirector.cs`, `CutsceneActionCoroutineFactory.cs` ; tests.
- Étapes :
  1. Le lecteur garde une copie des liaisons de la lecture en cours.
  2. Le démarrage d'une action résout l'entité : d'abord un `$nom` par les liaisons, sinon le nom exact par `FindEntityByName`. L'action garde ensuite la référence résolue.
  3. Les deux contrôles de présence des blocs `finally` de `PlayVideoSprite` et `PlayCameraTrack` (`CutsceneActionCoroutineFactory.cs:290-292`, `:341-343`) comparent aujourd'hui `FindEntityByName(world, entity.Name)` à l'entité. Ils passent à un contrôle de référence (`world.Entities` contient l'entité), qui ne dépend ni du nom ni des liaisons de la lecture : ces blocs s'exécutent après l'arrêt, quand les liaisons sont déjà rendues.
  4. Tests :
     - deux lancements du même asset avec des liaisons différentes ;
     - **deux entités de même nom**, chacune liée à un rôle (ou sur deux lecteurs) : chaque action vise sa propre entité ; l'arrêt d'un `PlayVideoSprite` et d'un `PlayCameraTrack` qui tourne sur la seconde arrête bien son film ou sa piste ;
     - rôle non lié ;
     - entité liée retirée pendant la lecture ;
     - un `Play(asset)` sans rôle reste identique (les tests existants passent).
- Validation : build et tests.
- Note : `Play(asset, roles)` copie les liaisons dans le lecteur ; `Play(asset)` reste l'appel sans liaison (un asset qui déclare des rôles y est invalide). Un rôle déclaré sans entité (absent, ou lié à `null`) met l'état à `Invalid` et ajoute une erreur `roles[i]` qui nomme le rôle. Les liaisons sont vidées à la fin de la lecture (`RaiseEnded`), donc aussi à l'arrêt et au remplacement, avant tout abonné d'`Ended`. `ResolveEntity` (fabrique) résout `$nom` par la liaison puis contrôle la présence par référence ; `IsEntityInWorld` remplace le contrôle par nom des deux `finally`. Tests : `CutsceneRoleBindingTests` (14), `Video/CutsceneRoleBindingGpuTests` (3, vérifiés en remettant l'ancien contrôle par nom : les trois échouent). Les deux solutions buildent (0 erreur). Suite complète : 11249 réussis, 0 échec, 0 ignoré (au passage précédent, 3 tests d'allocation instables avaient échoué : voir T1.1). Limite : la cutscene suivante d'un `ExitOnInput` est jouée sans liaison (`Play(asset)`).
- Commit : `feat(cutscenes): bind the roles of a cutscene when it is played`

### ✅ T1.3 — Action `Event`

- Objectif : type `Event`, champs `name` (obligatoire) et `payload` (chaîne facultative), de durée nulle.
  - À son exécution, le lecteur lève `EventRaised` avec une `CutsceneEventNotification` : nom, charge, action, horloge de la lecture en secondes et en mises à jour.
  - Une lecture échouée, remplacée ou arrêtée ne lève rien.
  - Une exception d'un abonné est journalisée comme pour `ActionStarted`.
  - Un abonné peut arrêter ou relancer le lecteur : le reste de l'action ne s'exécute alors plus.
- Fichiers : `CutsceneActionTypes.cs`, `EventCutsceneActionData.cs` (nouveau), `CutsceneEventNotification.cs` (nouveau), le sérialiseur, le validateur, la fabrique, `CutsceneDirector.cs` ; tests.
- Étapes :
  1. Données, sérialisation et validation (nom obligatoire, non vide).
  2. Exécution et événement, sans allocation par image.
  3. Tests :
     - ordre des événements dans une `Sequence` et sous un `At` ;
     - horloge rapportée ;
     - lecture arrêtée par l'abonné ;
     - exception de l'abonné.
- Validation : build et tests.
- Note : runtime : type `Event` (`EventCutsceneActionData`, `CutsceneEventNotification`, `CutsceneEventHandler`), lecture/écriture/validation (`name` obligatoire ; `payload` : toute chaîne, vide comprise), événement `EventRaised` (journalisation d'une exception d'abonné comme pour `ActionStarted`), case de la fabrique. **Changement délibéré, accepté par la session principale** : `IsPlayAborted` vaut aussi pour l'état `Stopped`. Sans cela, un abonné qui arrête le lecteur n'empêche pas la suite de la séquence de s'exécuter dans la même mise à jour (le gestionnaire de coroutines ne contrôle pas `IsStopped` entre deux `MoveNext`) ; deux tests le prouvent. O2 tient : un abonné d'`EventRaised` qui relance le lecteur, la nouvelle lecture l'emporte, l'ancienne se termine en `Stopped` et n'exécute plus rien. Éditeur (O4, option (a)) : entrée de catalogue `Flow`, propriétés typées `name` et `payload`, résumé `Event <nom>`, `FormatErrors` ; T2.1 garde la durée nulle, le document en lecture seule et la fidélité. Tests : `EventCutsceneActionTests` (27), plus deux tests existants de l'éditeur adaptés d'une ligne chacun (la table de `Describe_GivesAShortLineForEveryType` et la liste de `GetFormatErrors_…`) ; les autres tests qui parcourent toutes les constantes de `CutsceneActionTypes` passent sans changement, un test de plus vérifie le catalogue, les propriétés et le résumé. Les deux solutions buildent (0 erreur). Suite complète : 11280 réussis ; 1 échec, `CutsceneDropTargetResolverTests.TheCalculationAllocatesNothing`, test d'allocation instable qui passe isolément (famille déjà vue : `SegmentTriggerTests.EvaluatingTheSegments_AllocatesNothing`, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate`), préexistant et sans lien avec les cutscenes.
- Commit : `feat(cutscenes): add an Event action raised to the game`

### ✅ T1.4 — Lecteurs en plus sur un monde

- Objectif (P1 (a)) : `WorldRuntimeSystems.CreateCutsceneDirector()` et `ReleaseCutsceneDirector(CutsceneDirector)`.
  - `Update` avance l'horloge de chaque lecteur inscrit, après les coroutines.
  - `Clear` arrête chaque lecteur inscrit, puis celui du monde, ce qui lève `Stopped` pour chaque lecture en cours. Les lecteurs restent inscrits.
  - `Release` arrête le lecteur. Relâcher un lecteur inconnu ou celui du monde est une erreur d'usage.
  - **Appels pendant le parcours.** Un abonné d'`Ended` ou d'`EventRaised` s'exécute pendant `Update` (dans la mise à jour des coroutines) ou pendant `Clear`. Il peut alors créer ou relâcher un lecteur. Règles :
    - chaque lecteur garde lui-même son jeton d'avant la mise à jour (`internal`, posé au début d'`Update`) : aucun tableau parallèle de jetons ne peut se décaler ;
    - `Update` et `Clear` parcourent la liste par index, jusqu'au nombre de lecteurs relevé à leur début : un lecteur créé pendant le parcours n'est ni avancé ni arrêté par ce parcours-là. Son horloge part de 0 au `Update` suivant, comme une lecture lancée par un abonné aujourd'hui ;
    - `Release` arrête le lecteur tout de suite, mais ne le retire de la liste qu'à la fin du parcours en cours : il est marqué relâché, et le parcours le saute. Hors parcours, le retrait est immédiat ;
    - aucun tableau temporaire, aucune allocation par image.
- Fichiers : `WorldRuntimeSystems.cs`, `CutsceneDirector.cs` (jeton d'avant la mise à jour, marque relâché) ; tests dans `CasaEngine.Tests/Cutscenes/`.
- Étapes :
  1. Liste conservée de lecteurs, et parcours selon les règles ci-dessus.
  2. Tests. Chacun vérifie l'horloge et le nombre d'`Ended` de chaque autre lecteur, et qu'aucune exception n'est levée :
     - deux lectures simultanées du même asset (avec T1.2), aux horloges et aux fins indépendantes ;
     - `Clear` pendant deux lectures ;
     - `Release` pendant une lecture ;
     - un abonné de `Ended` d'un lecteur qui lance une lecture sur un autre ;
     - un abonné de `Ended` qui relâche **son propre** lecteur pendant `Update` ;
     - un abonné qui crée un lecteur et y lance une lecture pendant `Update` ;
     - un abonné qui relâche un autre lecteur pendant `Clear`.
- Validation : build et tests.
- Note : `WorldRuntimeSystems.CreateCutsceneDirector` / `ReleaseCutsceneDirector` ; `Update` et `Clear` parcourent la liste par index, jusqu'au nombre relevé à leur début ; chaque lecteur garde son `PreUpdateToken` (posé au début d'`Update`) ; `Release` marque le lecteur relâché (`IsReleased`), l'arrête tout de suite et ne le retire qu'à la fin de la passe (profondeur de parcours, retrait immédiat hors passe) ; le parcours saute un lecteur relâché ; aucun tableau temporaire. Relâcher le lecteur du monde, un lecteur inconnu ou déjà relâché lève `ArgumentException` ; jouer sur un lecteur relâché lève `InvalidOperationException` (sinon un abonné d'`Ended` pendant le `Release` pourrait relancer une lecture que personne n'arrêterait). `WorldCutsceneDirectorsTests` : 12 tests, dont les sept cas du plan (deux lectures simultanées, `Clear` pendant deux lectures, `Release` pendant une lecture, `Ended` qui joue sur un autre lecteur, `Ended` qui relâche son propre lecteur, création et lecture pendant `Update`, relâche d'un autre lecteur pendant `Clear`), chacun avec l'horloge et le nombre d'`Ended` des autres lecteurs, plus le relâchement d'un lecteur situé avant celui qui se termine, la création pendant `Clear`, les erreurs d'usage et l'absence d'allocation de `Update`. En remplaçant le retrait différé par un retrait immédiat, trois de ces tests échouent. Les deux solutions buildent (0 erreur). Suite complète : 11296 réussis, 0 échec (tests d'allocation instables déjà vus, sans lien : `SegmentTriggerTests.EvaluatingTheSegments_AllocatesNothing`, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate`, `CutsceneDropTargetResolverTests.TheCalculationAllocatesNothing`, `CharacterControllerMovementObstacleTests.Move_ProbeIntroducesNoAllocation`, `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_game_commands_beyond_the_ring_capacity_do_not_wait_and_the_backend_stays_available`, qui échouent par intermittence sous la charge de la suite complète et passent isolément). Limite connue, hors périmètre : `CutsceneDirector.GetDebugSnapshot().ActiveCoroutines` filtre par le nom du propriétaire (`CutsceneDirector`), identique pour tous les lecteurs : avec des lecteurs en plus, il liste les coroutines de tous.
- Commit : `feat(cutscenes): let a world run extra cutscene directors`

## Phase 2 — Éditeur

### 🧪 T2.1 — `Event` dans le catalogue, l'inspecteur et la timeline

- Objectif : `Event` créable (catégorie `Flow`), avec ses propriétés typées, un résumé (`Event impact`), une durée nulle sur la timeline (marque à son instant) et une fidélité de chargement complète. Le catalogue, les propriétés typées et le résumé ont été faits en T1.3 (O4) : il reste ici la durée nulle, le document en lecture seule, la fidélité de chargement et leurs tests.
- Fichiers (dans `CasaEngine.EditorServices/Cutscenes/`) :
  - `CutsceneActionCatalog.cs` ;
  - `CutsceneActionProperty.cs` ;
  - `CutsceneActionPropertyEditor.cs` (table des propriétés par type, `:80-84` ; aiguillage des erreurs de format, `:214-219`) ;
  - `CutsceneReadOnlyDocumentBuilder.cs` (sans cas propre, un type ne montre que `runtime_type`, `:134-152`) ;
  - `CutsceneActionSummary.cs` ;
  - `CutsceneActionDuration.cs` ;
  - `CutsceneLoadFidelity.cs` si nécessaire.

  Tests : `CutsceneActionCatalogTests`, `CutsceneActionPropertyEditorTests`, `CutsceneReadOnlyDocumentBuilderTests`, `CutsceneActionDurationTests`.
- Validation : build de l'éditeur et tests. Les tests prouvent :
  - qu'un `Event` expose `name` et `payload` en propriétés typées et éditables ;
  - que le document en lecture seule montre les deux ;
  - que sa durée projetée est nulle.

  Contrôle à l'œil dans l'éditeur : ajouter, modifier et enregistrer un `Event`.
- Note : durée nulle : `CutsceneTimelineProjection` place un `Event` en marque (durée 0, la séquence n'avance pas) sur la ligne `Flow`, au lieu de la ligne `Other` réservée aux types inconnus ; `CutsceneActionDuration` ne change pas (un `Event` n'a pas de durée déclarée, donc n'est pas redimensionnable, ce que le test prouve). Document en lecture seule : `CutsceneReadOnlyDocumentBuilder` montre `name` et `payload` (vide quand absent) au lieu de `runtime_type`. Fidélité : aucun changement de code, `CutsceneLoadFidelity` compare déjà chaque propriété typée ; un test prouve qu'un `Event` chargé avec `payload` rempli, vide ou absent n'a aucune perte et se réécrit à l'identique. Tests ajoutés : `CutsceneReadOnlyDocumentBuilderTests.Build_ShowsTheNameAndThePayloadOfTheEventAction`, `CutsceneActionDurationTests` (`Event` sans durée déclarée, marque nulle sur `Flow`), `CutsceneActionPropertyEditorTests.AnEvent_IsLoadedWithoutLoss_…` ; les propriétés typées et le catalogue sont prouvés par `EventCutsceneActionTests` (T1.3). Les deux solutions buildent (0 erreur). Suite complète : 11300 réussis, 0 échec. **🧪 Contrôle à l'œil, que je ne peux pas faire** (l'éditeur n'est pas lancé ici) : dans l'éditeur, ouvrir une cutscene, ajouter une action `Event` (catégorie Flow), renseigner `name` et `payload`, vérifier la marque sur la ligne Flow de la timeline, enregistrer, rouvrir et retrouver les deux valeurs ; une `Event` sans nom doit afficher l'erreur « Event.name is required. ».
- Commit : `feat(editor): edit the cutscene Event action`

### 🧪 T2.2 — Rôles dans l'éditeur

- Objectif :
  - la liste des rôles de l'asset se lit et se modifie (ajout, renommage qui met à jour les références `$`, suppression refusée tant qu'une action l'emploie), avec annulation ;
  - le choix d'une entité propose aussi `$rôle` pour chaque rôle ;
  - la fidélité du chargement couvre `roles`.
- Fichiers :
  - les panneaux de détail et d'inspection de l'asset (`CutsceneDetailsPanel.cs`, dont la liste des entités, `:335-337` ; `CutsceneAssetInspectorPanel.cs`) ;
  - `CutsceneActionPropertyEditor.cs`, dont la sémantique `CutsceneActionPropertySemantic.Entity` décide du choix d'une entité ;
  - une commande d'édition dans `CasaEngine.EditorServices/Cutscenes/` ;
  - `CutsceneLoadFidelity.cs`.

  Tests de `CasaEngine.Tests/Editor/` (`CutsceneDetailsPanelTests`) et `EditorServices/Cutscenes/` (`CutsceneActionPropertyEditorTests` pour le choix `$rôle`, la commande des rôles et la fidélité). Le lieu exact de la liste des rôles sera choisi à la lecture du panneau : s'il n'est pas évident, la tâche passe en ⚠️ avec la question.
- Validation : build et tests. Contrôle à l'œil : ajouter un rôle, viser `$rôle` depuis une action, renommer le rôle, annuler, enregistrer, rouvrir.
- Note : **O3 : lieu choisi** = la vue cutscene du panneau de détails (section « Roles », sous le rappel de sélection), pour la raison donnée à O3. Noyau (`CasaEngine.EditorServices/Cutscenes/`) : `CutsceneRoleEditing` (refus et fabrique des commandes ajout / renommage / suppression, choix d'entité `$rôle`, recherche des actions qui visent un rôle) et `SetCutsceneRolesCommand` (une entrée d'historique : remplace la liste, réécrit les références `$` d'un renommage, efface l'erreur de format et la perte de chargement de `roles`, que l'annulation rétablit). Règles : le nom est rogné puis doit être un nom de rôle valide et différent de ceux déjà déclarés ; la suppression est refusée tant qu'une action vise le rôle (le message donne le nombre et le chemin de la première) ; un nom déclaré deux fois (fichier à la main) peut perdre une déclaration et le renommage de l'une ne réécrit pas les références de l'autre. Panneaux : `CutsceneAssetInspectorPanel.AddRole` / `RenameRole` / `RemoveRole` / `GetEntityChoices` ; `CutsceneDetailsPanel` : une ligne par rôle (nom éditable, validé par Entrée ou perte du focus = renommage ; bouton x = suppression) et une ligne « Add » (Entrée ou bouton) ; un refus s'affiche sous la ligne et n'écrit rien ; un changement de la liste reconstruit les champs de l'action sélectionnée. Le choix d'entité (`ChoiceRow`) propose les `$rôle` avant les entités de l'aperçu ; il reste, comme avant, un champ texte tant qu'aucun monde d'aperçu n'est choisi (on y tape `$rôle`), pour ne pas ôter la saisie libre d'un nom d'entité. Fidélité : `CutsceneLoadFidelity` compare `roles` (liste vide = aucune perte ; non-liste, élément non chaîne, null = perte, chemin et clé `roles`, sans action) même sans `root_action`. `FindLoadLoss` accepte une action nulle. Tests : `CutsceneRoleEditingTests` (21 : choix, ajout, renommage des références dans Sequence, Parallel, Repeat et At, suppression refusée et message, doublon, annulation, fidélité, sauvegarde dans l'ordre, garde de sauvegarde) et 8 de plus dans `CutsceneDetailsPanelTests` (lignes, ajout, refus sous la ligne, renommage avec références, suppression refusée puis permise, choix d'entité, refus pendant une session de lecture, reconstruction des champs). Les deux solutions buildent (0 erreur). Suite complète : 11328 réussis, 1 échec, `SolidInteractionTests.Facing_DoesNotAllocate`, test d'allocation instable sans lien, qui passe isolément (52/52 de sa classe) ; famille déjà vue : `SegmentTriggerTests.EvaluatingTheSegments_AllocatesNothing`, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate`, `CutsceneDropTargetResolverTests.TheCalculationAllocatesNothing`, `CharacterControllerMovementObstacleTests.Move_ProbeIntroducesNoAllocation`, `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_game_commands_beyond_the_ring_capacity_do_not_wait_and_the_backend_stays_available`. **🧪 Contrôle à l'œil, que je ne peux pas faire** : dans l'éditeur, ouvrir une cutscene sans action sélectionnée, section Roles : ajouter `attacker` et `target` ; sélectionner une action `MoveTo`, choisir (avec un monde d'aperçu) ou taper `$attacker` dans entity ; revenir à la vue cutscene, renommer `attacker` en `striker` (la référence de l'action devient `$striker`), tenter de supprimer `striker` (refusé, message sous la ligne), annuler (Ctrl+Z) le renommage, enregistrer, rouvrir.
- Commit : `feat(editor): edit the roles of a cutscene`

### 🧪 T2.3 — Aperçu d'un asset à rôles

- Objectif (P5 (a)) : l'aperçu d'un asset dont un rôle n'est pas lié montre le message de validation qui nomme le rôle, sans erreur non gérée. Un asset sans rôle s'aperçoit comme avant.
- Fichiers : `CutscenePreviewSession.cs`, son panneau si le message n'y apparaît pas déjà ; test.
- Validation : build, tests, contrôle à l'œil.
- Note : l'aperçu joue une copie de l'asset par `Play(asset)` sans liaison (la copie garde `roles` : elle passe par la sérialisation, qui l'écrit et le relit). Un asset qui déclare des rôles est donc `Invalid`, sans exception ni erreur non gérée, et le directeur nomme chaque rôle non lié dans ses messages de validation. `CutscenePreviewSession.Launch` met désormais ces messages dans `Error` (la ligne d'état de l'aperçu, déjà affichée par `CutsceneAssetInspectorPanel`, l'ajoute à « Preview: Invalid. ») au lieu d'un « Invalid » sans cause ; `Error` est vidé à chaque lancement (`TryLoadWorld`). Le texte vient de `CutscenePreviewRoleReport.Describe` (`CasaEngine.EditorServices/Cutscenes/`) : les messages d'erreur dont le chemin est `roles[i]`, suivis de « The preview does not bind roles to entities. » ; un asset invalide pour une autre raison n'a pas de texte de plus (comme avant) ; un asset sans rôle s'aperçoit comme avant. Tests : `CutscenePreviewRoleReportTests` (4 : rôles non liés nommés, état `Invalid` sans exception ; asset sans rôle qui joue comme avant ; invalide pour une autre raison, rapport vide ; rôle déclaré mais inutilisé, refusé quand même). Limite : `CutscenePreviewSession` demande un runtime d'éditeur hébergé (`HostedEditorGameAdapter`) et un monde, aucun test du projet n'en monte : le test porte sur le directeur et le texte, la ligne ajoutée à `Launch` est vérifiée par le build et à l'œil. Les deux solutions buildent (0 erreur). Suite complète : 11332 réussis, 1 échec, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, test d'allocation instable sans lien (passe isolément ; famille déjà vue : `SegmentTriggerTests.EvaluatingTheSegments_AllocatesNothing`, `SolidInteractionTests.Facing_DoesNotAllocate`, `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate`, `CutsceneDropTargetResolverTests.TheCalculationAllocatesNothing`, `CharacterControllerMovementObstacleTests.Move_ProbeIntroducesNoAllocation`, `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_game_commands_beyond_the_ring_capacity_do_not_wait_and_the_backend_stays_available`). **🧪 Contrôle à l'œil, que je ne peux pas faire** : dans l'éditeur, ouvrir une cutscene qui déclare un rôle, choisir un monde d'aperçu, lancer l'aperçu : la ligne d'état doit dire « Preview: Invalid. Role 'x' of cutscene 'y' is not bound to an entity. The preview does not bind roles to entities. » sans erreur dans les logs ; une cutscene sans rôle doit se jouer comme avant.
- Commit : `feat(editor): report unbound roles in the cutscene preview`

## Phase 3 — Démo, documentation, vérification

### ✅ T3.1 — Démo et documentation

- Objectif : une démo où deux entités jouent en même temps le même asset à rôles, sur deux lecteurs en plus. Un `Event` y change une chose visible (par exemple la teinte d'une entité, posée par le code de la démo).
  - Les documents du moteur et de l'éditeur sur les cutscenes décrivent les rôles, `Event` et les lecteurs en plus, avec leurs limites.
- Fichiers : `CasaEngine.Demos/Demos/` (sur le modèle de `CutsceneMoveToDemo.cs`), `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`, `docs/editor/cutscene-editor.md`, les `README.md` concernés.
- Validation : la démo se lance, et `bash Tools/check-docs.sh --strict` passe.
- Note : démo `CutsceneRolesDemo` (`CasaEngine.Demos/Demos/`, thème Cutscenes de `DemosGame`) : un asset construit en code déclare le rôle `attacker` ; son `MoveTo` vise `$attacker`, suivi d'un `Event` `arrived` (payload `gold`), d'un `Wait` et d'un `Event` `done`. Deux cubes (rouge, vitesse 3,5 ; bleu, vitesse 2) jouent ce même asset en même temps, chacun sur son propre lecteur (`world.RuntimeSystems.CreateCutsceneDirector()`) avec son cube lié au rôle ; l'abonné d'`EventRaised` de chaque lecteur change la teinte (`LitDiffuseMaterial.DiffuseColor`) de son cube ; `Clean` relâche les deux lecteurs. Les touches `Cutscene.Restart`, `Cutscene.Stop` et `Cutscene.Reset` des autres démos de cutscene agissent sur les deux. Choix : asset en code plutôt qu'un `.cutscene` catalogué, pour ne pas ajouter d'entrée à `AssetInfos.json` ni de GUID. **Lancée une fois** (`CASAENGINE_START_DEMO="Cutscene roles demo"`, fenêtre arrêtée par `timeout` après 40 s, aucun processus laissé) : le journal montre `Red: event 'arrived' ... at 2,25 s`, `Red: done 3,46 s`, `Blue: arrived 3,81 s`, `Blue: done 5,01 s`, soit deux horloges indépendantes sur un même asset, et zéro erreur ; je n'ai pas vu l'image (le changement de teinte suit le motif de `CoroutineDemo` et `Collision2dBasicDemo`, mais le flash doré reste à voir à l'œil). Docs mises à jour (en-têtes Status, Verified against `50a642fb`, Summary, Code) : `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` (sections Roles, Event, Extra directors ; `roles` du format ; ligne `Event` ; validation ; liaison d'entité ; limite O5 de `ExitOnInput` ; limite de `GetDebugSnapshot().ActiveCoroutines`, qui filtre par le nom du propriétaire, identique pour tous les lecteurs ; le compte d'actions passe de 24 à 27, valeur du code), `docs/editor/cutscene-editor.md` (sections Roles et Event, champ d'entité, ligne Flow, aperçu, limites, code), les `README.md` d'engine et d'editor, `demos-check-notes.md` et `demos-main-menu.md`. `Tools/check-docs.sh --strict` : le script entier dépasse 590 s sur cette machine (sa boucle `SIZE`, purement informative, lance un `wc` par fichier et passe 4 min en temps système ; même avec `--only` il expire à 300 s) ; lancé sans cette boucle (copie du script privée de ses lignes `SIZE`, le reste identique, sur tout `docs/`), il sort avec le code 0 et `# violations: 0`. Les deux solutions buildent (0 erreur).
- Commit : `docs(cutscenes): document roles, events and extra directors, with a demo`

### 🧪 T3.2 — Vérification indépendante et recette

- Objectif : une vérification neuve (rôle `verifier`) des critères de la validation globale. Puis la recette de l'auteur : démo, et éditeur avec un asset à rôles et à `Event`.
- Validation : verdict CONFIRMED, et accord de l'auteur. Les écarts sont écrits sous la tâche.
- Note (2026-12-11) : vérification neuve **CONFIRMED** sur `7d51c2676` (diff `4fc3be37..HEAD`) : deux builds sans erreur ; suite complète 11 332 passés, 1 échec instable connu (`CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, passe seul) ; sondes hors dépôt sur les rôles, `Event`, les lecteurs en plus et la fidélité ; aucun nom de produit dans le diff. Avis non bloquants, différés :
  - A1 (P3) : un nom d'entité qui commence par `$`, dans un fichier sans rôle, est désormais refusé (choix P6, documenté dans le document du moteur) ; les Conséquences de l'ADR-0302 disent « as before » sans cette réserve : à reformuler à l'acceptation de l'ADR.
  - A2 (P3) : `Play(asset, roles)` avec un dictionnaire insensible à la casse passe le contrôle des rôles non liés, puis échoue au runtime, parce que la copie est ordinale : à corriger (contrôle sur la copie ordinale).
  - A3 (P3) : un lecteur créé pendant `Clear` n'a pas d'`Ended` (conforme à la règle de l'ADR, comme le lecteur du monde).
  - A4 (P4) : un `Stop()` depuis `ActionStarted` ou `ActionEnded` arrête aussi les actions de durée nulle qui suivent (correction conforme à l'ADR-0137).
  - A5 (P4) : la note de T1.3 sous-compte les lignes changées dans deux tests existants (ajouts seulement).
  - Corrigés le 2026-12-11 à la demande de l'auteur : A2 (le contrôle des rôles non liés lit la copie ordinale des liaisons ; test `ACaseInsensitiveDictionary_…`, qui échoue sans la correction) et A1 (Conséquences de l'ADR-0302 reformulées). Deux builds sans erreur ; suite complète 11 334 passés, 0 échec.
  - Reste : la recette de l'auteur (démo, et contrôles à l'œil de T2.1 à T2.3 dans l'éditeur).
- Commit : `docs(plan): record the verification of cutscene roles and events`

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Choix P1 à P6 : approuvés le 2026-12-11, option (a) pour chacun. | — |
| O2 | Un abonné d'`EventRaised` qui relance **le même** lecteur : le comportement suit celui d'un abonné d'`Ended` (la nouvelle lecture l'emporte). À confirmer par un test en T1.3 ; s'il ne tient pas, ⚠️ et question. | T1.3 |
| O3 | **Résolu en T2.2.** Lieu de la liste des rôles dans l'éditeur : la vue « cutscene » du panneau de détails (`CutsceneDetailsPanel`, ce qu'il montre quand aucune action n'est sélectionnée), section « Roles ». C'est la partie du panneau qui porte déjà ce qui appartient à l'asset entier (fichier, validation, état du mode lecture) ; aucun panneau, onglet ni mise en page nouveau, et les écritures passent par `CutsceneAssetInspectorPanel` comme les autres. | T2.2 |
| O4 | **Répondu (a), par la session principale le 2026-12-11 : changement d'ordre seulement, dans le périmètre approuvé.** Ajouter `CutsceneActionTypes.Event` fait échouer 4 tests existants de `CasaEngine.Tests/EditorServices/Cutscenes/`, qui parcourent par réflexion toutes les constantes de `CutsceneActionTypes` : `CutsceneActionCatalogTests.Kinds_ContainEveryActionTypeOnceWithACategory`, `CutsceneActionCatalogTests.Create_GivesAnActionThatSavesAndLoadsBackWithoutFormatError(Event)`, `CutsceneActionCatalogTests.Describe_GivesAShortLineForEveryType` (table attendue, par type) et `CutsceneActionPropertyEditorTests.EveryActionType_HasEditablePropertiesOrANamedExemption`. Les faire passer demande le travail éditeur de T2.1 (catalogue, propriétés typées, résumé) et une modification de la table de `Describe_Gives…`. T1.3 ne peut donc pas être commité vert comme écrit (T1.3 « runtime seulement » contre la règle « suite complète verte avant chaque commit » et D3 « tests existants sans modification »). Question : (a) T1.3 embarque le noyau éditeur de T2.1 (entrée de catalogue `Flow`, propriétés `name` et `payload`, résumé, ligne de la table de `Describe_Gives…`), T2.1 gardant la durée nulle, le document en lecture seule et la fidélité ; (b) T1.3 et T2.1 fusionnent en un seul commit ; (c) autre ordre. Recommandation : (a). | T1.3, T2.1 |
| O5 | La cutscene suivante d'un `ExitOnInput` est jouée par `Play(asset)`, donc sans liaison : une cutscene suivante qui déclare des rôles est `Invalid`. Aucun changement de code ; à documenter en T3.1. | T3.1 |

## Hors périmètre

- Gestes d'entité (jouer un clip à squelette, s'orienter vers une entité, se déplacer par rapport à une autre, revenir à la pose de départ, son attaché à une entité) : plan suivant.
- `WaitSignal` (P3) et durée au runtime (P4).
- Liaisons d'aperçu dans un monde de démonstration, aperçu 3D, lignes de timeline par rôle : plans d'éditeur ultérieurs (D4).
- Toute action d'effet visuel.
