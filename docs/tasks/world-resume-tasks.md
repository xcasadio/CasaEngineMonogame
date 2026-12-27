# Plan agent IA — Garder un monde endormi pendant qu'un autre joue, puis le reprendre

Plan d'exécution écrit le 2026-12-07 pour un jeu qui doit quitter un monde (une carte), en jouer un autre (une scène courte, par exemple un combat), puis revenir au premier dans l'état exact où il l'avait laissé. Les décisions D1 → D5 ci-dessous sont celles de l'agent, prises en mode autonome à la demande de l'auteur ; l'auteur peut les revoir avant la fusion.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Donner au runtime une façon publique, générique et sûre de :

1. endormir le monde courant (ADR-0259 : plus aucune entité active, rien n'est mis à jour, dessiné ni inscrit, tout l'état est gardé) ;
2. installer et jouer un autre monde, chargé par l'appelant (ADR-0253 : l'appelant garde la propriété du monde remplacé) ;
3. reprendre le premier monde comme monde courant, à la mise à jour suivante, réveillé, avec sa résolution virtuelle remise et les vues que le bootstrapper construit pour lui (D7), sans `LoadContent` ni `BeginPlay` ;

sans perdre les assets du monde endormi au changement de monde (ADR-0036).

Le chantier ne livre ni pile de mondes, ni sérialisation de l'état d'un monde, ni monde additif (deux mondes mis à jour ensemble).

## État vérifié du dépôt (2026-12-07, `main` = `52262d1f`)

- `GameManager.UpdateWorld` (`CasaEngine/Framework/Application/GameManager.cs:124-196`) : un changement de monde par nom appelle `CollectUnreferenced` (`:131`) puis `_currentWorld.Clear()` (`:140-143`) ; un monde nouveau prend sa résolution virtuelle (`_game.UseWorldVirtualResolution`, `:166`), vide les vues (`ViewManager.Clear()`, `:171`, si `!ExecutionPolicy.UseExternalViewManagement`), charge (`LoadContent`, `:174`), refait les vues (`RuntimeViewBootstrapper.BootstrapViews`, `:178`), `SyncPlayerViewAssignments` (`:181`), `BeginPlay` (`:182`), `OnWorldChange`, `WorldLoaded`, premier écran (`:184-188`). Seul `CurrentWorld.Update` tourne (`:196`).
- `SetWorldToLoad(World)` (`:546-550`) installe un monde sans effacer l'ancien (ADR-0253).
- `RestoreWorld(World)` (`:559-567`) réinstalle un monde chargé sans `LoadContent`/`BeginPlay`, mais ne refait ni la résolution virtuelle ni les vues ; il sert à l'éditeur (`EditorPlaySessionController.cs:95`).
- `World.Sleep()`, `World.Wake()` et `World.IsAsleep` (`CasaEngine/Framework/Scene/World/World.cs:205-240`, ADR-0259) sont `internal` (visibles de `CasaEngine.EditorServices` seulement).
- `CasaEngineGame.UseWorldVirtualResolution` est `internal` (`CasaEngineGame.cs:104`).
- Aucun concept de pile de mondes ni de monde persistant n'existe dans `CasaEngine` (recherche du 2026-12-07).
- Que les assets d'un monde gardé hors du monde courant survivent à `CollectUnreferenced` n'est pas prouvé.
- Arbre de travail : worktree `D:/development/repo/CasaEngineMonogame-world-resume`, branche `chantier/world-resume`, propre.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Changement additif : rien de public n'est renommé ni retiré ; `RestoreWorld` garde son comportement pour l'éditeur. |
| D2 | `World.Sleep()`, `World.Wake()` et `World.IsAsleep` deviennent publics, avec leur sémantique d'ADR-0259 inchangée. |
| D3 | Une méthode publique nouvelle de `GameManager`, `ResumeWorld(World world)`, **différée** comme `SetWorldToLoad` : l'appel ne fait que noter le monde à reprendre (champ nouveau, compté par `HasPendingWorldLoad`, étendu à ce champ) et annuler tout chargement en attente (`_worldToLoad = null`, `_isNewWorld = false` ; un monde passé à `SetWorldToLoad(World)` et pas encore chargé ne l'est pas, son appelant le garde) ; le monde courant ne change pas pendant l'appel, qui peut donc venir de l'update du monde courant ou d'une action d'écran. **Priorité : la dernière demande gagne**, dans les deux sens : `ResumeWorld` annule un chargement en attente, et `SetWorldToLoad(string)`, `SetWorldToLoad(World)` ou `RestoreWorld` appelés après lui annulent la reprise en attente (le monde noté est oublié, il reste à son appelant). À la `UpdateWorld` suivante, la reprise compte comme un changement de monde : `HasPendingWorldLoad` est vrai, donc `CollectUnreferenced` tourne d'abord (ADR-0036) ; puis, à la place du bloc du monde nouveau : le monde repris devient courant, sa résolution virtuelle est remise (`UseWorldVirtualResolution`), il est réveillé s'il dort (**avant** les vues, comme l'éditeur fait `Wake` puis `RestoreWorld`, `EditorPlaySessionController.cs:88,95`, pour qu'un bootstrapper qui cherche une caméra active la trouve) ; `OnScreenResized` du monde repris avec la taille du moment (la fenêtre a pu changer pendant le sommeil, `CasaEngineGame.cs:328` ne prévient que le monde courant), **avant** les vues, parce que `CameraComponent.OnScreenResized` remet le viewport de la caméra à la taille de la fenêtre (`CameraComponent.cs:157-162`) et que le cadrage de la résolution virtuelle doit passer en dernier, comme dans `CasaEngineGame` (`:341-353`) ; hors gestion externe des vues : `ViewManager.Clear()` (les vues du monde remplacé partent) puis `BootstrapViews` ; `SyncPlayerViewAssignments` ; `OnWorldChange` ; enfin un événement nouveau `WorldResumed`. Ni `LoadContent`, ni `BeginPlay`, ni `WorldLoaded`, ni le premier écran. Le monde remplacé n'est pas effacé (ADR-0253). |
| D4 | Les assets d'un monde endormi gardé par l'appelant ne sont pas libérés au changement de monde : prouvé par un test, et corrigé dans `CollectUnreferenced` ou par une prise explicite si le test montre le contraire. |
| D5 | ADR-0293 enregistre D2, D3, D4, D6 et D7. |
| D6 | **Propriété.** La seule séquence prise en charge : `A.Sleep()`, `SetWorldToLoad(B)` avec un monde B chargé par l'appelant (pas par nom), …, `ResumeWorld(A)`, puis l'appelant efface B (`B.Clear()`) après `WorldResumed`. L'appelant garde A pendant B ; s'il l'abandonne, ou si le jeu se ferme pendant B (le moteur n'efface que le monde courant), c'est lui qui appelle `A.Clear()`. `SetWorldToLoad(string)` alors que le **monde courant** dort lève `InvalidOperationException` à l'appel (sinon `UpdateWorld` l'efface, `:138-143`, et il ne peut plus être repris) ; aucun appelant existant ne le fait (l'éditeur endort le monde d'édition puis installe le monde de jeu par `SetWorldToLoad(World)`, `EditorPlaySessionController.cs:57`). Reprendre depuis un monde B chargé par nom laisse B à l'appelant, comme tout monde remplacé par `ResumeWorld` : il le lit dans `CurrentWorld` avant la reprise et l'efface après ; c'est écrit dans la doc XML et l'ADR. |
| D7 | **Vue reprise.** La vue reprise est celle que le bootstrapper du jeu (`RuntimeViewBootstrapper`) construit pour le monde réveillé, comme à son chargement ; le moteur ne garde pas la caméra qu'utilisait la vue avant le sommeil. Avec le bootstrapper par défaut, c'est la caméra de la première entité qui en a une (`DefaultRuntimeViewBootstrapper.cs:30-36`) ; un monde sans entité caméra reçoit une caméra par défaut neuve, hors de `world.Entities`, comme à son chargement (sa position n'est pas gardée). Un jeu qui veut une autre caméra le fait par son bootstrapper ou par une reliaison (ADR-0260). L'objectif promet donc « les vues du bootstrapper », pas « la vue d'avant ». |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/world-resume`**, créée depuis `main` (`52262d1f`), dans le worktree ci-dessus. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt. Sinon : ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build obligatoire** (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`, l'éditeur appelant `RestoreWorld`) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- **Ne jamais indexer** de modification préexistante : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, commits, docs de `docs/` et ADR en anglais. Aucun document ni commit ne nomme un jeu ou un projet qui utilise le moteur.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; le runtime ne dépend pas de l'éditeur.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement nouveau.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, dont les nouveaux.
- Smoke : la démo de T2.1 passe d'un monde A à un monde B puis revient à A ; A et B ont des résolutions virtuelles et des caméras différentes ; A reprend avec ses entités, leurs positions et un compteur interne inchangés, la caméra annoncée par D7 et sa résolution, relevées dans le journal avant B, pendant B et après le retour ; le journal ne montre aucune erreur.
- `python -I Tools/check_docs.py --strict` passe.

---

## Phase 0 — Décision

### ✅ T0.1 — ADR-0293

- Objectif : l'ADR `docs/decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md` (titre exact à choisir, en anglais), statut `Proposed`, qui enregistre D2, D3 (mode différé), D4, D6 (propriété de A et B dans les trois cas : reprise, abandon de A, fermeture pendant B) et D7 (vue du bootstrapper) avec leur contexte (ADR-0036, ADR-0253, ADR-0259) ; ligne dans `docs/decisions/README.md`.
- Fichiers : `docs/decisions/0293-*.md`, `docs/decisions/README.md`.
- Étapes : 1. écrire l'ADR d'après le modèle ; 2. l'indexer ; 3. `bash Tools/check-docs.sh --strict`.
- Validation : le contrôle des docs passe.
- Commit : `docs(adr): a world can sleep while another plays, then resume`
- Note de validation (2026-12-07) : ADR-0293 écrite (statut `Proposed`) et indexée dans `docs/decisions/README.md` ; `bash Tools/check-docs.sh --strict` : 0 violation.

## Phase 1 — Runtime

### ✅ T1.1 — Sommeil public et reprise d'un monde

- Objectif : D2, D3, D6 et D7 dans le runtime, et D4 prouvé.
- Fichiers : `CasaEngine/Framework/Scene/World/World.cs`, `CasaEngine/Framework/Application/GameManager.cs` ; `CasaEngine/Framework/Application/DefaultRuntimeViewBootstrapper.cs` (O4) ; `CasaEngineGame.cs` seulement si la reprise a besoin d'un accès à la résolution virtuelle ; `CasaEngine.Tests/` (tests nouveaux) ; `AssetContentManager` seulement si le test de D4 échoue.
- Étapes :
  1. rendre publics `Sleep`, `Wake`, `IsAsleep`, doc XML d'usage (endormir avant de remplacer, reprendre par `ResumeWorld`, propriété de D6) ;
  2. `ResumeWorld` différé (D3) et la garde de `SetWorldToLoad(string)` sur un monde courant endormi (D6) ;
  3. **point d'injection** : `SyncPlayerViewAssignments`, que le constructeur branche sur `ViewManager.ViewAdded` et `ViewRemoved` (`GameManager.cs:102-103`), ne fait rien quand `_game` ou son `InputComponent` est null (lecture `_game?.InputComponent?.InputRouter`, même sortie que l'actuel `inputRouter == null`, `:584-587`), pour que les vues retirées et ajoutées pendant une reprise ne lisent pas l'entrée d'un jeu absent ;  les étapes de la reprise traitées dans `UpdateWorld` vivent dans une méthode `internal` qui reçoit en paramètres ce que les tests ne peuvent pas construire (la policy d'exécution, le bootstrapper, l'application de la résolution virtuelle, la taille d'écran, la synchronisation des vues des joueurs), comme `OpenFirstScreen` reçoit la policy et la fabrique parce que `_game` est null dans les tests (`GameManager.cs:285`) ; `UpdateWorld` l'appelle avec les services de `_game`. Le jeu passé au bootstrapper par défaut dans les tests est le jeu jamais lancé du banc existant (`ViewCameraRebindingTests.cs`, `Rig` : `World.Game`, taille d'écran 800 × 600 posée), avec une résolution virtuelle non tamponnée, qui ne demande pas de `GraphicsDevice` (`DefaultRuntimeViewBootstrapper.cs:62-87`, comme `VirtualResolutionRuntimeTests.cs:39`). Pour D7 et le cadrage virtuel (O4) : `DefaultRuntimeViewBootstrapper` gagne une surcharge `internal` qui prend la taille de la fenêtre et la résolution virtuelle active en paramètres ; `BootstrapViews` lui délègue sans changement de comportement ; la reprise et les tests l'appellent avec les valeurs injectées. Pas de duplication : les étapes communes avec le chemin d'un monde nouveau sont factorisées localement, sans changer l'ordre de ce chemin ;
  4. lever `WorldResumed` à la fin ;
  5. tests (`new GameManager(null)` et le point d'injection) :
     - `Sleep` puis `Wake` publics gardent l'état (entités, drapeaux) ;
     - `ResumeWorld` ne change pas le monde courant pendant l'appel, annule un chargement en attente par nom et par monde (le monde non chargé n'est ni chargé ni effacé) ;
     - appel depuis un callback de l'update du monde courant (un composant ou un script de test qui appelle `ResumeWorld`) : pas d'exception, la reprise a lieu à la mise à jour suivante ;
     - à la reprise : `CollectUnreferenced` appelé (D3) ; résolution de A appliquée ; monde réveillé avant le bootstrap (le bootstrapper de test relève `IsAsleep` = faux) ; vues de B retirées puis bootstrap appelé avec A ; `OnScreenResized` de A appelé avec la taille passée, avant le bootstrap ; après la reprise d'un monde à résolution virtuelle, le viewport de la caméra de la vue est le cadrage virtuel et non la taille de la fenêtre ; vues des joueurs resynchronisées ; ni `LoadContent`, ni `BeginPlay`, ni `WorldLoaded` ; `WorldResumed` levé une fois ;
     - sous gestion externe des vues : les vues ne sont ni vidées ni refaites ;
     - D7 : un monde A dont la première entité caméra n'est pas celle d'une seconde entité regarde, après la reprise, par la caméra que le bootstrapper par défaut choisit ; un monde sans caméra : `world.Entities` ne grandit pas d'une reprise à l'autre ;
     - priorité (D3) : `ResumeWorld` puis `SetWorldToLoad(string)` ou `SetWorldToLoad(World)` dans la même image : le chargement gagne, pas de reprise ; `ResumeWorld` puis `RestoreWorld` : aucune reprise périmée à la `UpdateWorld` suivante ; `HasPendingWorldLoad` vrai après `ResumeWorld` seul ;
     - D6 : `SetWorldToLoad(string)` sur un monde courant endormi lève `InvalidOperationException` ; le monde remplacé par `ResumeWorld` n'est pas effacé ;
     - D4 : un monde endormi gardé par l'appelant garde ses assets après un changement de monde (`CollectUnreferenced`) ; sinon, correction minimale et le test la prouve.
- Validation : builds des deux solutions, tests ; l'éditeur (Play puis Stop) fonctionne comme avant (`RestoreWorld` inchangé).
- Commit : `feat(world): let a world sleep while another plays, then resume it`
- Note de validation (2026-12-07) : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement dans les fichiers touchés ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 10 956 réussis, 0 échec (dont 25 nouveaux, `GameManagerResumeWorldTests`) ; contre-épreuve par mutation (redimensionnement déplacé après le bootstrap) : 2 tests rouges. `RestoreWorld` : une ligne ajoutée (oubli de la reprise en attente), le reste inchangé ; les tests de l'éditeur (`EditorPlaySessionControllerTests`, `GameManagerRestoreWorldTests`) passent ; le Play et le Stop n'ont pas été lancés dans l'éditeur (pas d'interface). D4 prouvé sans correction de `CollectUnreferenced`. O2 écrit dans l'ADR. O1 reste à confirmer par la démo (T2.1). Écarts : le public `BootstrapViews` lit la taille de la fenêtre, la résolution et le périphérique du jeu avant le test « une vue existe déjà » (délégation à la surcharge `internal`) ; un manager sans jeu qui atteint une reprise en attente lève une `InvalidOperationException` explicite (sert aussi au test de la collecte) ; `GameManager.PendingWorldToResume` (`internal`) ajouté pour les tests.

## Phase 2 — Démo et documentation

### ✅ T2.1 — Démo et doc

- Objectif : une démo minimale dans un sample existant ou nouveau (deux mondes avec des résolutions virtuelles et des caméras différentes ; une touche quitte A pour B, chargé par la démo, en endormant A, une autre revient à A par `ResumeWorld` puis efface B après `WorldResumed` (D6) ; A garde ses entités, leurs positions et un compteur d'images figé pendant B ; une ligne de journal donne, avant B, pendant B et après le retour, la résolution virtuelle active et la caméra de la vue) ; la doc du moteur sur le changement de monde mise à jour (`docs/engine/`, en-tête `Status` et `Verified against`).
- Fichiers : le sample choisi, `docs/engine/<document du cycle de vie du monde>`, son `README.md`.
- Étapes : 1. écrire la démo ; 2. la lancer et relever le journal ; 3. mettre la doc à jour ; 4. `bash Tools/check-docs.sh --strict`.
- Validation : smoke de la validation globale ; contrôle des docs.
- Commit : `feat(samples): show a world that sleeps and resumes`
- Note de validation (2026-12-07) : démo « World resume demo » (`CasaEngine.Demos/Demos/WorldResumeDemo.cs`, thème « Scene and views », espace pour quitter A, R pour revenir) lancée seule par `CASAENGINE_START_DEMO="World resume demo"` et `CASAENGINE_DEMO_WORLD_RESUME=30` depuis `CasaEngine.Demos` : code de sortie 0, `result=PASS failedChecks=0`, aucun avertissement ni erreur dans `log.txt`. Journal (résolution virtuelle ; caméra de la vue ; compteur de A) : avant B 320x240, caméra A en (0, 6, 12), viewport 960x720, compteur 30 ; pendant B 640x360, caméra B en (0, 14, 0.5), viewport 640x360, A endormi, compteur 30 et positions de A inchangées ; au retour (`WorldResumed`, avant la première mise à jour de A) 320x240, caméra A, viewport 960x720, compteur 30, positions identiques à celles d'avant B ; 30 images plus tard compteur 60. `CASAENGINE_DEMO_CYCLE=8` (toutes les démos, deux tours, démo comprise) : `result=PASS`, 0 erreur. `dotnet build` des deux solutions : 0 erreur, aucun avertissement nouveau dans les fichiers touchés ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 10 956 réussis, 0 échec (un premier passage a eu 3 échecs de `EditorRemoteServerTests`, réseau local, qui passent seuls et au second passage) ; `bash Tools/check-docs.sh --strict` : 0 violation (16 min ; lancé avant la dernière mise à jour de ce plan). Doc : `docs/engine/entity-component-lifecycle.md` (section 11, en-tête), `docs/engine/demos-main-menu.md` (variable `CASAENGINE_DEMO_WORLD_RESUME`), `docs/engine/README.md`, notes T2.1 dans l'ADR-0293. **O1 confirmé** (voir « Points ouverts »). Non exercé : le Play/Stop de l'éditeur (pas d'interface) et le cas « abandon » (Échap pendant B : `Clean` efface A endormi), écrit mais non lancé faute de commande automatique pour l'atteindre. Écarts : une seule touche par sens comme demandé, mais la démo ne remplace pas la caméra orbitale par défaut de A par un script de souris (caméra fixe) ; `DemosGame` gagne `OnWorldResumed` (rouvre le rappel et le panneau d'aide) et un journal du nombre d'écrans.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | ✅ **Confirmé par la démo (2026-12-07).** Les écrans UI ouverts par le jeu sur la vue d'un monde endormi disparaissent avec `ViewManager.Clear()` à l'installation de B, et le jeu les rouvre sur `WorldResumed`. Mesuré : la pile d'écrans de la vue active compte 2 écrans avant B (rappel et panneau d'aide de l'application), 2 pendant B (ouverts sur la vue de B à son chargement), **0 juste après le retour**, 2 une fois que l'application les a rouverts dans son gestionnaire de `WorldResumed` (`DemosGame.OnWorldResumed`). Aucun changement du moteur nécessaire ; écrit dans la doc (`entity-component-lifecycle.md`, section 11) et l'ADR-0293. | T1.1, T2.1 |
| O3 | Révision du 2026-12-07 après une relecture REVISE (mode d'appel, caméra de la vue reprise, preuves de la résolution et des vues, propriété) : D3 précisé, D6 et D7 ajoutés, tests et smoke renforcés. Seconde révision après la relecture de clôture REVISE (ordre du redimensionnement et du bootstrap, entrée d'un jeu absent dans les tests, priorité des demandes) : D3, T1.1 et le hors-périmètre corrigés ; une seule relecture de clôture suit. | T0.1, T1.1, T2.1 |
| O4 | ✅ **Approuvé par l'auteur le 2026-12-07** (avec le plan) : la reprise et les tests de D7 et du cadrage virtuel passent par une surcharge `internal` de `DefaultRuntimeViewBootstrapper` qui prend la taille de la fenêtre et la résolution virtuelle active en paramètres, parce que le jeu jamais lancé du banc ne les fournit pas (`DefaultRuntimeViewBootstrapper.cs:38-39`, `CasaEngineGame.cs:98-105`, `:136-149`) ; `BootstrapViews` lui délègue sans changement ; fichier ajouté à T1.1. | T1.1 |
| O2 | L'audio : une voix sans propriétaire continue pendant le sommeil (voulu) ; une voix dont le monde endormi est propriétaire n'est pas arrêtée par `Sleep` (pas de `Clear`) : le comportement est relevé et écrit dans l'ADR, sans changement. | T1.1 |

## Hors périmètre

- Pile de mondes, mondes additifs, sérialisation de l'état d'un monde.
- Tout changement de `RestoreWorld` ou du Play de l'éditeur, sauf une ligne : `RestoreWorld` oublie la reprise en attente (D3) ; le comportement de l'éditeur ne change pas.
- Transitions visuelles entre mondes.
