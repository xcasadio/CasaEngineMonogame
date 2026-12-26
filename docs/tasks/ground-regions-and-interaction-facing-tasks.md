# Plan agent IA — Régions polygonales du sol et cible d'interaction sans walk mesh

Plan d'exécution d'un chantier demandé par un projet de jeu consommateur du moteur : un monde dont le sol est un champ de triangles (`TriangleMeshCollisionField`, ADR 0165 à 0168) doit pouvoir poser des régions polygonales au sol, savoir quand un personnage y entre, y reste ou en sort, et chercher la cible d'interaction devant un personnage. Aujourd'hui, les segments déclencheurs (ADR 0252) et la recherche de cible (ADR 0251) n'existent que pour les mondes à walk mesh.

L'auteur a approuvé d'office le chantier « interaction avec le décor » le 2026-12-02 (mode autonome) : les décisions D1 → D7 ci-dessous sont celles de l'agent, prises d'après l'état vérifié ; **ce plan les applique, il ne les rediscute pas**, sauf objection de l'auteur.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Livrer, sans rien de propre à un jeu :

1. un système de **régions polygonales du sol** possédé par le monde (`World.GroundRegions`), alimenté par API à l'exécution, qui fonctionne quel que soit le champ de collision (walk mesh, champ de triangles ou aucun) : requête « première région active qui contient ce point », et événements Entrée, Présence (à chaque pas) et Sortie pour les personnages qui le demandent ;
2. une variante de **`SolidRegistry.TryFindInteractionTarget`** qui reçoit l'orientation et l'axe haut de l'appelant, utilisable sur un monde sans walk mesh ;
3. le tracé de débogage, la démo, la documentation et les ADR qui vont avec.

## État vérifié du dépôt (2026-12-02)

- Branche `chantier/field-regions-interaction` depuis le `main` local d'avant l'intégration à `origin/main` (worktree hors dépôt). Le pointeur du projet consommateur est le même commit.
- Aucune notion de région, de zone ou de point dans un polygone dans `CasaEngine/*.cs` (recherche de `Region`, `Area`, `Zone`, `OnTriggerEnter`, `IsTrigger` : seules des régions de boucle audio et une zone de layout, sans rapport).
- `SegmentTriggerSystem` (`CasaEngine/Framework/Scene/WalkMeshes/SegmentTriggerSystem.cs`) : registre propre au monde, non sérialisé, événement C# `EventRaised` de structures `SegmentEvent`, événements collectés puis levés (`:235-259`), évalué dans `CharacterMotionSystem.RunStep` juste après `UpdateControllers` (`CharacterMotionSystem.cs:260-261`), réservé aux contrôleurs qui ont `RaisesSegmentEvents` et un walk mesh (`TryGetWalkMeshAxes`, `CharacterControllerComponent.WalkMesh.cs:189`). Vidé par `World.Clear` (`World.cs:221`).
- `SolidRegistry.TryFindInteractionTarget(Entity, float range, float coneHalfAngle, float maxVerticalGap, out Entity)` (`CasaEngine/Framework/Scene/Solids/SolidRegistry.cs:146-219`) rend `false` si le champ n'est pas un `WalkMeshCollisionField` (`:165-169`) ; il prend l'orientation dans `CharacterControllerComponent.CurrentHeading` et `WalkMeshCollisionField.GetHeadingDirection`. Score : cosinus de l'angle, égalité départagée par l'ordre du registre, portée stricte, écart vertical borne comprise, sans allocation. 18 tests dans `CasaEngine.Tests/Physics/SolidInteractionTests.cs`.
- En mode champ de triangles, le contrôleur n'écrit ni `CurrentHeading` ni l'orientation de la racine (`CharacterControllerComponent.WalkMesh.cs:343, 504, 559` seulement) ; c'est l'appelant qui oriente sa racine.
- `CharacterMotionSystem.FixedTimeStep` vaut 0 par défaut (`CharacterMotionSystem.cs:39-49`) : `RunStep` tourne une fois par image variable sauf si le monde choisit un pas fixe.
- `PhysicsDebugViewRendererComponent` dessine `SegmentTriggers` quel que soit le champ, mais `world.Solids` seulement sur un walk mesh (`:87-93`) ; `SolidRegistry.DrawDebug` prend un axe entier (`:227`) et le test `SolidCylinderComponentTests.cs:179-188` verrouille l'absence de tracé sans walk mesh.
- Cycle de vie des touches de segments par contrôleur : le constructeur de copie part de listes neuves (`CharacterControllerComponent.cs:63-89`) ; `RestoreStateSnapshot` ne les vide pas (`:609-644`) ; `SegmentTriggerSystem.Evaluate` les vide sans événement quand le réglage est faux (`SegmentTriggerSystem.cs:241-244`) ; la désinscription d'un contrôleur du système de mouvement ne notifie rien (`CharacterMotionSystem.cs:514-520`).
- Un nouveau réglage de contrôleur est lu et écrit dans `CharacterControllerSettings` (`:174-177`, `:237`) et recopié à la main par `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:627-638`.
- Démo d'accueil : `CasaEngine.Demos/Demos/TriangleCollisionFieldDemo.cs`, sans solide, ni déclencheur, ni interaction ; elle n'écrit pas l'orientation de la racine du pion (`:129-161`, `:186-213`) ; les actions des démos viennent de `CasaEngine.Demos/Content/demos-input.buttonsMapping` (`DemoInput.cs:24-30`).
- Prochain numéro d'ADR : 0285.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Les régions sont posées **par API à l'exécution** (`Add`, `Remove`, `SetActive`, `Clear`, `TryGet`), comme les segments ; aucun format d'asset ni de section de monde n'est ajouté. |
| D2 | Une région = identifiant entier unique, sommets en coordonnées du monde (3 au moins), un axe haut (vecteur unitaire) et un état actif. Le test projette le point et les sommets sur le plan perpendiculaire à cet axe. Polygone simple, convexe ou non ; **le bord compte comme dedans**. L'ordre des régions est l'ordre d'ajout. |
| D3 | Requête `TryFindFirstContaining(Vector3 position, out GroundRegion region)` : la première région active, dans l'ordre d'ajout, qui contient le point. C'est par elle qu'un jeu traite un bouton d'action : le moteur ne lit aucune entrée. |
| D4 | Événements `GroundRegionEvent` (structure : `Kind`, `Region`, `Controller`, `Entity`), de genres `Exited`, `Entered`, `Inside`, levés par un événement C# `EventRaised` après collecte. Pour chaque contrôleur, dans l'ordre : sorties, puis entrées, puis présence (y compris au pas de l'entrée), région par région dans l'ordre d'ajout. Évaluation dans `CharacterMotionSystem.RunStep`, après `SegmentTriggers.Evaluate`, sur la position de la racine, pour les contrôleurs qui ont le nouveau réglage `RaisesRegionEvents` (JSON `raises_region_events`, `false` par défaut), quel que soit le champ. Une région rendue inactive ou retirée produit une sortie pour qui y était. Remise à zéro **sans événement** des appartenances d'un contrôleur dans quatre cas : clone (le clone part vide), `RestoreStateSnapshot` (vidées, puis entrée au pas suivant si la position restaurée est dans une région), passage de `RaisesRegionEvents` à faux (vidées au pas suivant, comme les segments), contrôleur désinscrit du système de mouvement, y compris par `CharacterMotionSystem.Clear` (vidées). Les sorties d'un même pas suivent l'ordre d'ajout des régions ; une région retirée garde la place qu'elle avait. Consigné dans l'ADR 0286. |
| D5 | Nouvelle surcharge `TryFindInteractionTarget(Entity entity, Vector3 facing, Vector3 up, float range, float coneHalfAngle, float maxVerticalGap, out Entity target)` (`up` non nul et fini, normalisé par la méthode, sinon `ArgumentOutOfRangeException`) : mêmes règles que l'existante (candidats `IsInteractive`, portée stricte augmentée du rayon du personnage, écart vertical borne comprise, cosinus, ordre du registre) ; l'orientation et l'axe haut viennent de l'appelant ; aucun champ de collision n'est exigé, pas de contrôleur requis (rayon : solide du personnage, sinon contrôleur, sinon 0). La surcharge existante garde exactement son comportement et partage le même cœur. |
| D6 | Les segments déclencheurs ne sont pas étendus au champ de triangles, et le champ de triangles ne consulte pas les solides pour bloquer : hors périmètre. |
| D7 | `World.GroundRegions` est vidé par `World.Clear`, comme `SegmentTriggers`. Aucune allocation par pas : listes préallouées, appartenances par contrôleur réutilisées, pas de LINQ ni de fermeture. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/field-regions-interaction`**, créée depuis `main`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** ; sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build obligatoire** (`dotnet build CasaEngine.MonoGame.sln`, et `CasaEngine.Editor.MonoGame.sln` pour T1.2) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- **Ne jamais indexer** les modifications préexistantes : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, commits, docs de `docs/` et ADR en anglais. Aucun nom de jeu dans le code, les docs, les ADR ou les commits.
- Rappel moteur : pas d'allocation, de LINQ ni de fermeture dans les chemins chauds ; sérialisation additive.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, dont les nouveaux et les 18 de `SolidInteractionTests` inchangés.
- `python -I Tools/check_docs.py --strict` : 0 violation.
- Démo `TriangleCollisionFieldDemo` : les régions sont dessinées en débogage ; entrer dans une région, y rester et en sortir s'affiche ; la touche d'action affiche le nom du solide interactif devant le pion, ou « aucune cible » ; deux directions de regard différentes donnent deux résultats différents. Le tracé des solides hors walk mesh n'est pas promis (hors périmètre).

---

## Phase 1 — Régions polygonales du sol

### ✅ T1.1 — Données, test d'appartenance et requête

- Objectif : `GroundRegion` et `GroundRegionSystem` (D1, D2, D3, D7), `World.GroundRegions`, ADR 0285.
- Fichiers : `CasaEngine/Framework/Scene/Regions/GroundRegion.cs`, `GroundRegionSystem.cs` (nouveaux) ; `CasaEngine/Framework/Scene/World/World.cs` ; `CasaEngine.Tests/Physics/GroundRegionTests.cs` (nouveau) ; `docs/decisions/0285-*.md`, `docs/decisions/README.md` ; `docs/tasks/README.md` (inscription de ce plan).
- Étapes :
  1. `GroundRegion` : `Id`, `Vertices` (lecture seule), `Up`, `Active` ; arguments validés (au moins 3 sommets, axe non nul et normalisé, coordonnées finies).
  2. `GroundRegionSystem` : `Add`, `Remove`, `SetActive`, `Clear`, `TryGet`, `Count`, `Contains(GroundRegion, Vector3)` (bord compris), `TryFindFirstContaining` ; identifiant en double refusé.
  3. `World.GroundRegions`, vidé dans `World.Clear`.
  4. Tests : carré, triangle, polygone concave, points sur un sommet et sur une arête, hors plan (hauteur ignorée), axe haut Y et Z, ordre d'ajout, région inactive ignorée, arguments invalides, requête sans allocation.
  5. ADR 0285 (régions par API, polygone simple projeté, bord compris, ordre d'ajout).
- Validation : build ; tests ; `bash Tools/check-docs.sh --strict` 0 violation.
- Commit : `feat(scene): add ground regions with a first-containing query`
- Validation faite (2026-12-02) : `dotnet build CasaEngine.MonoGame.sln` 0 erreur ; `dotnet test CasaEngine.Tests` 9407 réussis, 1 échec (`WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, test instable connu, réussi relancé seul) ; `GroundRegionTests` 21 tests ; `bash Tools/check-docs.sh --strict` 0 violation. Écart : `CasaEngine.Tests` ne compilait pas sur `main` (appel ambigu `Render(null!, 100)` dans `WalkMeshPreviewTests.cs`) ; correction d'une ligne dans un commit séparé (non rejoué : l'amont n'a plus cet appel), nécessaire pour lancer les tests. L'axe haut est normalisé par `Add` (tout vecteur fini non nul est accepté, comme pour D5) ; le bord compte comme dedans à 1e-5 près dans le plan de la région.

### ✅ T1.2 — Événements Entrée, Présence, Sortie

- Objectif : D4.
- Fichiers : `CasaEngine/Framework/Scene/Regions/GroundRegionEvent.cs` (nouveau), `GroundRegionSystem.cs` ; `CharacterControllerSettings.cs`, `CharacterControllerComponent*.cs` (appartenances par contrôleur, remises à zéro selon D4) ; `CharacterMotionSystem.cs` ; `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` ; tests ; `docs/decisions/0286-*.md` (événements, ordre, sorties, remises à zéro, clé `raises_region_events`), `docs/decisions/README.md`.
- Étapes :
  1. `GroundRegionEvent`, `GroundRegionEventKind` ; `EventRaised` ; collecte puis levée.
  2. Réglage `RaisesRegionEvents` (`raises_region_events`), lu, écrit, cloné, recopié par l'éditeur.
  3. Évaluation après `SegmentTriggers.Evaluate` ; sortie sur retrait ou désactivation.
  4. Tests : ordre des genres, présence à chaque pas, sortie au retrait et à la désactivation, contrôleur sans réglage ignoré, monde à champ de triangles, monde sans champ, gestionnaire qui modifie les régions (effet au pas suivant), aller-retour JSON du réglage, aucune allocation en régime établi ; un test par remise à zéro : clone dans une région (le clone lève `Entered` puis `Inside` à son premier pas, l'original seulement `Inside`), restauration dans la même région (aucune sortie, une entrée), réglage passé à faux dans une région (aucun événement, puis `Entered` quand il repasse à vrai), contrôleur désinscrit puis réinscrit (aucune sortie, une entrée).
- Validation : build des deux solutions ; tests ; contrôle des docs.
- Commit : `feat(scene): raise enter, inside and exit events for ground regions`
- Validation faite (2026-12-02) : `dotnet build` des deux solutions, 0 erreur ; `dotnet test CasaEngine.Tests` 9425 réussis, 0 échec ; 16 tests dans `GroundRegionEventTests` (champ de triangles, walk mesh et monde sans champ, les quatre remises à zéro, retrait, désactivation, gestionnaire, aucune allocation) et 1 test d'aller-retour de l'éditeur ; `bash Tools/check-docs.sh --strict` 0 violation. Choix où le plan se tait : un contrôleur dont l'entité n'a pas de racine est laissé tel quel ; la position de la racine est évaluée même si le contrôleur n'a fait aucun pas (désactivé, par exemple) ; la région retirée puis ajoutée de nouveau est une région neuve, placée en dernier (sortie puis entrée). Consigné dans l'ADR 0286.

### ✅ T1.3 — Tracé de débogage

- Objectif : dessiner les régions (couleur distincte, active ou non) à côté de `SegmentTriggers.DrawDebug`, quel que soit le champ.
- Fichiers : `GroundRegionSystem.cs`, `PhysicsDebugViewRendererComponent.cs` ; test de couleur sur le modèle des solides.
- Validation : build ; tests.
- Commit : `feat(debug): draw ground regions in the physics debug view`
- Validation faite (2026-12-02) : `dotnet build` des deux solutions, 0 erreur ; `dotnet test CasaEngine.Tests` 9446 réussis et 1 échec, le test instable connu `WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, réussi relancé seul ; 3 tests de tracé dans `GroundRegionTests` (une ligne par arête, polygone fermé, jaune actif et gris inactif, tracé par `DrawWalkMesh` sans champ et avec un champ de triangles, aucune allocation). Pas de page modifiée : le contrôle des docs est fait en T2.1 et T3.1.

---

## Phase 2 — Cible d'interaction avec une orientation donnée

### ✅ T2.1 — Surcharge de `TryFindInteractionTarget`

- Objectif : D5, ADR 0287.
- Fichiers : `CasaEngine/Framework/Scene/Solids/SolidRegistry.cs` ; `CasaEngine.Tests/Physics/SolidInteractionTests.cs` ; `docs/decisions/0287-*.md`, `docs/decisions/README.md`.
- Étapes :
  1. Extraire un cœur commun (orientation et axe haut en vecteurs) ; la surcharge walk mesh le nourrit avec ses axes et `GetHeadingDirection`, sans changement de résultat.
  2. Nouvelle surcharge : orientation projetée sur le plan horizontal et normalisée (nulle : `false`) ; aucun champ ni contrôleur exigé.
  3. Tests : les 18 existants inchangés ; monde à champ de triangles, monde sans champ, axe haut Y et Z, orientation non horizontale, orientation nulle, arguments invalides, aucune allocation.
- Validation : build ; tests ; contrôle des docs.
- Commit : `feat(physics): find an interaction target from a given facing`
- Validation faite (2026-12-02) : `dotnet build CasaEngine.MonoGame.sln` 0 erreur ; `dotnet test CasaEngine.Tests` 9446 réussis et 1 échec, le test instable connu `WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, réussi relancé seul ; `SolidInteractionTests` : les tests existants sont inchangés (33 cas réussis, fichier modifié par ajout seulement) et 19 cas nouveaux réussis (monde sans champ, champ de triangles, axes haut Y et Z, borne de l'écart vertical, orientation non horizontale, orientation nulle ou parallèle à l'axe haut, cône et égalité, rayon, arguments invalides, équivalence avec la surcharge walk mesh, aucune allocation) ; `bash Tools/check-docs.sh --strict` 0 violation. Choix où le plan se tait : une orientation non finie lève `ArgumentOutOfRangeException` (comme `up`) ; une orientation est « nulle » quand sa projection normalisée a un carré de longueur sous 1e-12. Consigné dans l'ADR 0287.

---

## Phase 3 — Démo et documentation

### ✅ T3.1 — Démo et pages

- Objectif : montrer les deux fonctions dans `TriangleCollisionFieldDemo` et les documenter.
- Fichiers : `CasaEngine.Demos/Demos/TriangleCollisionFieldDemo.cs`, `CasaEngine.Demos/Content/demos-input.buttonsMapping` (action d'interaction) ; `docs/engine/ground-regions.md` (nouveau, en-tête Status / Verified against / Summary / Code) ; `docs/engine/triangle-collision-field.md`, `docs/engine/walk-mesh.md` (la recherche de cible n'exige plus de walk mesh avec la nouvelle surcharge) ; index des docs.
- Étapes :
  1. Démo : deux régions au sol, deux solides interactifs à des endroits différents ; le pion oriente sa racine d'après sa dernière intention de mouvement non nulle ; texte d'état (région courante, derniers événements, dernière cible) ; touche d'action qui interroge la cible avec cette orientation. Chaque événement de région et chaque résultat d'interrogation est aussi écrit au journal, sous la forme `[GroundRegion] Entered|Inside|Exited <id>` (les `Inside` une seule fois par entrée, pour ne pas inonder le journal) et `[Interaction] <nom du solide>|none`.
  2. Parcours automatique : le mode existant `CASAENGINE_TRIANGLE_FIELD_DEMO_AUTOWALK` est étendu pour traverser une région de part en part, puis interroger la cible avec deux orientations fixées, l'une vers chacun des deux solides.
  3. Pages et index ; `bash Tools/check-docs.sh --strict`.
- Validation : build ; tests ; contrôle des docs ; démo lancée avec `CASAENGINE_TRIANGLE_FIELD_DEMO_AUTOWALK` : le journal contient, dans l'ordre, `[GroundRegion] Entered <id>`, `[GroundRegion] Inside <id>`, `[GroundRegion] Exited <id>`, puis deux lignes `[Interaction]` aux noms des deux solides différents. Une capture d'écran montre les régions dessinées. ✅ seulement si ces lignes sont observées ; sinon 🧪, avec à faire par l'auteur : entrer, rester, sortir d'une région et lire le texte d'état ; regarder vers chacun des solides et appuyer sur l'action.
- Commit : `docs(scene): document ground regions and the facing-based interaction search`
- Validation faite (2026-12-02) : `dotnet build` des deux solutions, 0 erreur ; `dotnet test CasaEngine.Tests` 9447 réussis, 0 échec ; `bash Tools/check-docs.sh --strict` 0 violation. Démo lancée en avant-plan (`CASAENGINE_START_DEMO="Triangle collision field demo"`, `CASAENGINE_TRIANGLE_FIELD_DEMO_AUTOWALK=1`, `CasaEngine.Demos.exe` du dossier `bin/Debug/net9.0-windows`, arrêtée par `timeout 30`) : le journal `log.txt` contient, dans l'ordre, `[GroundRegion] Entered 1`, `[GroundRegion] Inside 1`, `[GroundRegion] Exited 1`, `[Interaction] Signpost`, `[Interaction] Chest`, puis la montée de la rampe et `[GroundRegion] Entered 2`, `Inside 2`, `Exited 2`. Capture d'écran de la fenêtre (hors dépôt) : le rectangle jaune de la première région et les deux blocs interactifs sont visibles, le texte d'état affiche « Last events: Exited 2 Inside 2 Entered 2 » et « Last target: Chest ». Restent à faire par l'auteur : jouer au clavier ou à la manette (entrer, rester, sortir d'une région, lire le texte d'état ; regarder vers chacun des solides et appuyer sur `TriangleField.Interact`, E / Y), que l'agent n'a pas pressés. Choix de l'agent : action `TriangleField.Interact` sur E et Y de la manette ; régions de 1,5 sur 3 sur le sol (x de -2 à -0,5) et sur la plateforme (x de 4 à 5,5) ; solides `Signpost` en (-0,3 ; 0,5 ; 2) et `Chest` en (-0,3 ; 0,5 ; -2) ; le parcours automatique fait une pause de 0,6 s après la sortie de la première région, interroge vers +Z puis vers -Z, puis monte la rampe comme avant.

---

## Intégration à `origin/main` (2026-12-07)

- Les commits de ce plan ont été rejoués sur `origin/main` (champ de triangles unique, ADR-0282 et ADR-0283), puis fusionnés dans `main` par un commit de fusion qui garde l'historique local.
- Renumérotation : ADR 0254, 0255 et 0256 de ce plan deviennent ADR-0285, ADR-0286 et ADR-0287 ; les messages des commits rejoués gardent les anciens numéros. Les références plus haut aux ADR 0165 à 0168 et 0249 à 0253 renvoient à la numérotation d'avant la fusion (aujourd'hui ADR-0267 à ADR-0271, ADR-0282 et ADR-0283).
- `WalkMeshCollisionField` n'existe plus : la surcharge historique de `TryFindInteractionTarget` lit le `TriangleMeshCollisionField` du monde (`HeadingAxisA`, `HeadingAxisB`, `GetHeadingDirection`) ; le cas « walk mesh » des tests d'événements de région est retiré, le cas « champ de triangles » le couvre ; le test du tracé de débogage appelle `DrawCollisionField` et compte les lignes du champ en plus.

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Le consommateur cadence sa logique à une fréquence propre ; les événements suivent `RunStep` (une fois par image sauf pas fixe). La requête de D3 lui permet de rester sur sa propre cadence. À revoir si un autre besoin apparaît. | T1.2 |

## Hors périmètre

- Segments déclencheurs et blocage par les solides sur le champ de triangles (D6).
- Tracé de débogage des solides hors walk mesh.
- Édition des régions dans l'éditeur, format d'asset ou section de monde (D1).
- Lecture d'une entrée « action » par le moteur.
- Push et fusion sur `main`.
