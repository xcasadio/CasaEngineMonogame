# Plan agent IA — Stabilité des tests de zéro allocation

Plan d'exécution né du diagnostic du 2026-12-21, fait sur la branche `chantier/alloc-test-stability` (base `main` `0a7d6145e`). Le diagnostic est consigné ci-dessous (« État vérifié ») ; aucune décision n'a encore été arbitrée avec l'auteur : les choix ouverts sont dans « Points ouverts ».

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Des tests `…_DoesNotAllocate` / `…_AllocatesNothing` de `CasaEngine.Tests` échouent par intermittence dans la suite complète et passent seuls. Le chantier :

- corrige la **vraie allocation intermittente du moteur** trouvée par le diagnostic (le premier pas d'un contrôleur de personnage après un GC alloue 240 octets) ;
- corrige le **défaut de mesure** des tests qui ouvrent leur fenêtre par une lecture directe de `GC.GetAllocatedBytesForCurrentThread()` ;
- traite les tests qui comparent deux fenêtres qui allouent ;
- prouve le résultat par une série de suites complètes sans échec d'allocation.

Il ne touche pas aux tests instables qui ne mesurent pas d'allocation (voir « Hors périmètre »).

## État vérifié du dépôt (2026-12-21)

Toutes les mesures : `main` `0a7d6145e`, `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (Debug, .NET 9.0.23, xUnit 2.9.3, classes en parallèle, 13 504 tests, environ 2 min 30 par suite). Le code de diagnostic était temporaire, dans la worktree, et n'a pas été commité.

### Inventaire des fenêtres de mesure

- 159 fenêtres de zéro allocation lisent `GC.GetAllocatedBytesForCurrentThread()` : **117** s'ouvrent par `AllocationWindow.Start()` (`CasaEngine.Tests/AllocationWindow.cs`, un GC gen0 bloquant puis la lecture du compteur, commit `075886f54`) ; **42** s'ouvrent par une lecture directe (`var before = GC.GetAllocatedBytesForCurrentThread();`), dans 35 fichiers :
  `Animation/AnimatedSpriteLogicalEndClockTests.cs`, `Animation/AnimationControllerTests.cs`, `Animation/SkinnedMeshRenderPoseTests.cs`, `Application/FrameRateLimiterTests.cs`, `Audio/Output/OpenAlCallbackFeederTests.cs`, `Audio/Output/OpenAlLatencyWindowTests.cs`, `CharacterMotion/CharacterMotionWalkMeshTests.cs`, `CharacterMotion/ExternalMoveTests.cs`, `CharacterMotion/GroundRegionEventTests.cs`, `CharacterMotion/SegmentTriggerTests.cs`, `Cutscenes/CameraShotCutsceneActionTests.cs`, `Cutscenes/ManualClockCameraFollowTests.cs`, `Editor/CutsceneOutlinerDragTests.cs`, `Editor/EditorCameraPilotTests.cs`, `Editor/EditorOverlayIconPickerTests.cs`, `EditorServices/Cutscenes/CutsceneDropTargetResolverTests.cs`, `EditorServices/Cutscenes/CutscenePlayTimingsTests.cs`, `Physics/CharacterControllerSolidTests.cs`, `Physics/CharacterControllerWalkMeshTests.cs`, `Physics/GroundRegionTests.cs`, `Physics/SolidCylinderComponentTests.cs`, `Physics/SolidInteractionTests.cs`, `Physics/TriangleMeshCollisionFieldMoverTests.cs`, `Physics/TriangleMeshCollisionFieldSamplingTests.cs`, `Rendering/ReflectionProbeFailedAssetTests.cs`, `Rendering/SceneDepthPrepassGpuTests.cs`, `SaveGames/SaveGameFormatTestSupport.cs`, `Scene/EntityExtentBoundsTests.cs`, `Scene/Follow2dCameraComponentTests.cs`, `Scene/OrbitCameraComponentTests.cs`, `Scene/RenderInterpolationTransformTests.cs`, `Scene/StaticSpriteWorldTransformTests.cs`, `UI/Backend/DesktopFrameGpuAllocationTests.cs`, `UI/Backend/TextSpanGpuTests.cs`, `Video/CameraTrackComponentTests.cs` (tous sous `CasaEngine.Tests/`).
- Aucun `EventListener`, aucun réglage du GC ni de la compilation par paliers dans le projet de test ; xUnit n'y est pas configuré (pas de `xunit.runner.json`) : les classes tournent en parallèle par défaut.
- Méthode des fenêtres : chauffe de quelques appels (10 à 200 selon le test), puis 100 à 1 000 appels mesurés, assertion `== 0`, sauf trois tests qui comparent deux fenêtres qui allouent (`SegmentTriggerTests.EvaluatingTheSegments_AllocatesNothing`, `GroundRegionEventTests` (méthode `Measure`, marge de 512 octets), `CharacterControllerMovementObstacleTests.Move_ProbeIntroducesNoAllocation`, qui accepte une référence non nulle).

### Fréquence mesurée (7 suites complètes, code inchangé)

5 suites sur 7 ont au moins un échec d'allocation ; **tous** sur des fenêtres à lecture directe, aucun sur les 117 fenêtres `AllocationWindow` :

| Test | Échecs / 7 | Octets |
|---|---|---|
| `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` | 3 | 240, 240, 5 760 |
| `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` | 2 | 240, 240 |
| `SolidInteractionTests.Query_DoesNotAllocate` | 1 | 312 |
| `SkinnedMeshRenderPoseTests.DrawingTheRenderPose_AllocatesNothing` | 1 | 3 912 |
| `SegmentTriggerTests.EvaluatingTheSegments_AllocatesNothing` | 1 | 115 776 contre 112 240 de référence |

### Cause 1 — vraie allocation du moteur après chaque GC (bug)

- `CharacterControllerSettings.Validate()` (`CasaEngine/Framework/Scene/Entities/Components/CharacterControllerSettings.cs:332`) appelle `Enum.IsDefined(FieldMoveMode)`. `Validate()` est appelé à chaque pas : `CharacterControllerComponent.Update` (`CharacterControllerComponent.cs:255`), `Move` (`:504`), le pas sur walk mesh (`CharacterControllerComponent.WalkMesh.cs:309`). Ajouté par `fc04a21b8` (2026-11-26).
- Mesuré seul, sans charge, de façon déterministe : après `GC.Collect(n, Forced, blocking)` pour n = 0, 1, 2, le premier `Update` alloue **240 octets**, les suivants 0 ; `Enum.IsDefined(CharacterFieldMoveMode.Footprint)` seul : 240 octets au premier appel après le GC, 0 au second ; `Validate()` seul : 240 ; `typeof(CharacterFieldMoveMode).IsEnum` : 0. Après un GC complet, la fenêtre de `WalkMeshStep_DoesNotAllocate` compte 480 octets. Ce qui, dans le runtime, est recréé après le GC n'a pas été lu dans les sources du runtime : seul le comportement est établi.
- Sous charge (72 196 fenêtres de 1 000 pas pendant une suite complète) : toute fenêtre à lecture directe traversée par un GC éphémère compte 240 ou 480 octets (42 sur 42) ; les fenêtres sans GC comptent 0 (2 exceptions à 240 sur 74 144).
- Avec les 42 fenêtres ouvertes par `AllocationWindow.Start()` (changement temporaire), les deux tests du contrôleur échouent **à chaque exécution** (240 octets), seuls ou en suite : c'est pourquoi l'essai d'`AllocationWindow` noté dans `origin-main-integration-4-tasks.md` (O5) « n'y change rien ». `CharacterControllerMovementObstacleTests.Move_ProbeIntroducesNoAllocation` en est aussi victime : sa référence vaut 240 au lieu de 0, et le test échoue quand une fenêtre voit un GC de plus que l'autre (attendu 480, obtenu 240, vu une fois sur 4 suites).
- Correction essayée temporairement : la condition remplacée par une comparaison explicite aux trois valeurs de `CharacterFieldMoveMode` ; ensuite le premier `Update` après un GC gen0, 1 ou 2 alloue 0, et les 308 tests de `Physics.CharacterController*`, `SegmentTriggerTests`, `ExternalMoveTests`, `GroundRegionEventTests` et `CharacterMotionWalkMeshTests` passent 3 fois sur 3 avec des fenêtres `AllocationWindow`.

### Cause 2 — défaut de mesure des fenêtres à lecture directe (défaut des tests)

- Chemin du dessin d'une pose (`SkinnedMeshRenderPose`, fenêtres d'environ 50 ms, toutes traversées par une pause du runtime, mesurée par `GC.GetTotalPauseDuration()`) : en lecture directe après une allocation, **3 fenêtres sur 4 383** comptent un saut de 7 064 à 7 528 octets **en un seul appel** ; en `AllocationWindow.Start()`, **0 sur 4 381**. Deux de ces sauts n'ont changé aucun compteur de GC (`CollectionCount(0..2)`, index du dernier GC d'arrière-plan) mais ont une pause : c'est la signature d'une phase suspendue d'un GC d'arrière-plan commencé avant la fenêtre. Le saut, proche d'un quantum d'allocation, et son absence quand le contexte d'allocation est vide concordent avec le mécanisme documenté dans `AllocationWindow.cs` (le compteur gagne la fin inutilisée du contexte quand un GC d'arrière-plan l'annule). La lecture de `gc.cpp` citée par ce commentaire n'a pas été refaite.
- Chemin `SolidRegistry.TryFindInteractionTarget` (`Query_DoesNotAllocate`, 312 octets une fois) : **0 fenêtre non nulle sur 230 000**, sous charge, rig chauffé ou neuf, dans les deux modes, et 0 octet après un GC gen0 ou complet forcé. Le chemin n'alloue pas ; l'échec isolé est attribué à la cause 2 **par élimination**, sans reproduction.
- Avec les 42 fenêtres ouvertes par `AllocationWindow.Start()` : 4 suites complètes sans autre échec d'allocation que ceux de la cause 1.
- Une fenêtre dont le code alloue lui-même (`SegmentTriggerTests`, `GroundRegionEventTests` : environ 112 octets par `World.Update`, 112 240 octets pour 1 000 pas) reste exposée à la cause 2 même avec `AllocationWindow.Start()`, puisque son contexte redevient non vide dès la première allocation ; la cause 1 y ajoute aussi 240 octets par GC et par personnage.

### Essai combiné (temporaire, retiré)

- Correction de la cause 1 et 42 fenêtres ouvertes par `AllocationWindow.Start()`, ensemble : **3 suites complètes sur 3 vertes** (13 510 tests, dont 6 tests de diagnostic inertes sans leur variable d'environnement), 0 échec. C'est un aperçu du résultat de T1.1 et T2.1, pas la preuve de T3.1.

### Hypothèses écartées par la mesure

- Compilation JIT ou par paliers, OSR : les deux causes sont reproduites et expliquées sans elles ; un saut lié au JIT apparaîtrait aussi seul et sans pause.
- Statiques paresseux, journalisation, `ArrayPool`, caches faibles du moteur : aucun `WeakReference`, `ThreadLocal` ni `ArrayPool` sur les chemins en cause (`rg`) ; un GC complet forcé avant la fenêtre ne fait rien allouer d'autre que la cause 1.
- Le test de diagnostic qui fait tourner un autre thread à fortes allocations (GC d'arrière-plan fréquents) et mesure 1 ms de calcul sans allocation n'a compté aucun saut en 1 557 fenêtres directes : la cause 2 est rare et dépend du moment de la phase suspendue ; elle n'est établie que par la mesure du chemin de la pose ci-dessus.

### Autres échecs vus pendant les mesures (sans rapport avec l'allocation)

- `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_game_commands_beyond_the_ring_capacity_do_not_wait_and_the_backend_stays_available` : borne de durée de 5 ms dépassée (5,42 à 9,29 ms), 4 suites sur 20.
- `FailedEntryRollbackTests.AScriptTypeThatDoesNotResolve_InTheMiddleOfAQueueOfThree_RollsTheFailingEntityBack_AndKeepsTheThirdQueued` : collections différentes, 1 suite sur 20 (suite rallongée par les diagnostics).

## Équivalent moderne

- **BenchmarkDotNet** (`[MemoryDiagnoser]`) mesure les octets alloués par opération avec `GC.GetAllocatedBytesForCurrentThread`, après des phases de chauffe et sur de nombreuses itérations, dans un processus dédié au benchmark ([diagnosers](https://benchmarkdotnet.org/articles/configs/diagnosers.html)) : une mesure isolée de la charge des autres tests, et rapportée par opération.
- **`dotnet-counters`** (`System.Runtime`, compteurs `alloc-rate`, `gc-heap-size`, nombres de GC par génération) observe l'allocation du processus entier, par intervalle ([dotnet-counters](https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-counters), [available counters](https://learn.microsoft.com/dotnet/core/diagnostics/available-counters)) : l'outil de suivi d'une partie qui tourne, pas l'assertion d'un test unitaire.
- **Unity Test Framework** : `Assert.That(() => …, Is.Not.AllocatingGCMemory())` exécute un délégué et vérifie qu'il n'alloue pas ; la documentation demande d'exécuter le code une fois avant pour écarter les allocations uniques ([AllocatingGCMemoryConstraint](https://docs.unity3d.com/Packages/com.unity.test-framework@2.0/api/UnityEngine.TestTools.Constraints.AllocatingGCMemoryConstraint.html)).
- Ce plan garde la forme du dépôt : un test unitaire xUnit, dans la suite parallèle, qui affirme **0 octet exact** sur le thread du test après chauffe. Écart assumé avec BenchmarkDotNet (pas de processus dédié, pas de moyenne par opération) : le dépôt veut une assertion exacte et rapide dans `dotnet test`, et `075886f54` refuse d'affaiblir les assertions (pas de minimum sur plusieurs lots, pas de nouvel essai). La fenêtre est rendue exacte en vidant le contexte d'allocation avant la mesure (`AllocationWindow.Start()`), et le moteur est corrigé là où il alloue vraiment. Un GC forcé au début de la fenêtre a aussi un effet utile, constaté ici : il rend **déterministe** une allocation qui ne suit qu'un GC (cause 1), au lieu de la laisser au hasard de la charge.

## Décisions verrouillées

Aucune pour l'instant : à arbitrer par l'auteur (« Points ouverts »). Recommandations de l'agent : O1 (a), O2 (b), O3 (a), O4 (a), O5 (a).

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/alloc-test-stability`**, créée depuis `main` (`0a7d6145e`). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build** `dotnet build CasaEngine.MonoGame.sln` avant ✅ dès que du code est touché ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, commits, docs de `docs/` et ADR en anglais.
- Aucune assertion affaiblie : pas de seuil ajouté, pas de minimum sur plusieurs lots, pas de nouvel essai, pas de chauffe allongée pour masquer un échec (règle de `075886f54`).
- Avant chaque série de builds ou de tests lancée depuis l'hôte, respecter son verrou de rejeu s'il en a un (consigne de coordination, hors dépôt).

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~Physics.CharacterController|FullyQualifiedName~CharacterMotion"` : vert, 5 fois de suite.
- **Critère de réussite** : **10 suites complètes consécutives** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` sans **aucun** échec d'un test d'allocation (nombre de l'O5). Les échecs sans rapport (« Hors périmètre ») sont listés à part et ne comptent pas.

---

## Phase 1 — Moteur

### ⏳ T1.1 — Validation du mode de déplacement sans réflexion

- Objectif : le pas d'un contrôleur de personnage n'alloue rien, même juste après un GC.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerSettings.cs` ; `CasaEngine.Tests/Physics/CharacterControllerWalkMeshTests.cs` (ou le fichier de tests de `CharacterControllerSettings` existant).
- Étapes :
  1. Dans `Validate()`, remplacer `!Enum.IsDefined(FieldMoveMode)` par une comparaison explicite aux membres de `CharacterFieldMoveMode` (`Footprint`, `TriangleMover`, `HeadingDeflect`) ; même exception, même message. `ReadFieldMoveMode` (chargement, hors chemin chaud) garde `Enum.IsDefined`.
  2. Ajouter un test de régression : après chauffe, `AllocationWindow.Start()` puis un seul `Update` d'un contrôleur sur walk mesh : 0 octet (avant la correction : 240, de façon déterministe) ; et un test qui vérifie qu'une valeur hors des trois membres lève toujours l'exception de `Validate()`.
  3. Mutation : remettre temporairement `Enum.IsDefined`, reconstruire, constater l'échec du nouveau test (240 octets), puis rétablir.
- Validation : build ; filtre `Physics.CharacterController|CharacterMotion` vert 5 fois de suite ; mutation constatée.
- Commit : `fix(physics): validate the field move mode without reflection in the step`

### ⏳ T1.2 — Inventaire des appels de réflexion sur `enum` dans les chemins par frame

- Objectif : savoir si d'autres chemins chauds appellent `Enum.IsDefined`, `Enum.GetValues`, `Enum.GetName` ou `HasFlag` à chaque frame (même classe de bug que T1.1).
- Sources : `rg -n "Enum\.(IsDefined|GetValues|GetNames|GetName)|\.HasFlag\(" CasaEngine --glob "*.cs"` (environ 70 occurrences le 2026-12-21, en majorité au chargement ou dans `ToString`) ; pour chaque appel candidat, l'appelant par frame (codegraph ou Serena).
- Étapes :
  1. Classer chaque occurrence : chargement, construction, validation d'API, chemin par frame.
  2. Pour chaque appel par frame, mesurer avec `AllocationWindow.Start()` le premier appel après un GC.
  3. Écrire le tableau dans ce plan (note de validation). Corriger seulement selon la réponse à l'O2.
- Validation : tableau complet dans ce plan ; aucun code touché sans réponse à l'O2.
- Commit : `docs(tasks): list enum reflection calls on per-frame paths`

## Phase 2 — Tests

### ⏳ T2.1 — Ouvrir les 42 fenêtres directes par `AllocationWindow.Start()`

- Objectif : plus aucune fenêtre de zéro allocation n'est faussée par l'état du contexte d'allocation au moment de l'ouvrir.
- Fichiers : les 35 fichiers listés dans « Inventaire des fenêtres de mesure ».
- Étapes :
  1. Remplacer chaque lecture directe qui ouvre une fenêtre par `AllocationWindow.Start()` ; vérifier à la main que rien ne s'exécute entre l'appel et le code mesuré (le commentaire d'`AllocationWindow` l'exige) ; laisser les lectures de fin de fenêtre telles quelles.
  2. `SaveGameFormatTestSupport.AllocatedBytes` : même changement dans l'aide.
  3. Compléter le commentaire d'`AllocationWindow` : le GC forcé rend aussi déterministe une allocation qui ne suit qu'un GC (cause 1), et il ne protège pas une fenêtre dont le code alloue lui-même.
  4. Mutation : un `new object()` juste après `Start()` dans `AllocationWindow` fait échouer toutes les fenêtres converties (24 octets chacune), puis rétablir.
- Validation : build ; tests des 35 fichiers verts 5 fois de suite ; mutation constatée.
- Commit : `test(allocation): open every zero-allocation window with an empty allocation context`

### ⏳ T2.2 — Tests qui comparent deux fenêtres qui allouent

- Objectif : `SegmentTriggerTests.EvaluatingTheSegments_AllocatesNothing`, `GroundRegionEventTests` (méthode `Measure`) et `CharacterControllerMovementObstacleTests.Move_ProbeIntroducesNoAllocation` affirment une mesure exacte.
- Fichiers : `CasaEngine.Tests/CharacterMotion/SegmentTriggerTests.cs`, `CasaEngine.Tests/CharacterMotion/GroundRegionEventTests.cs`, `CasaEngine.Tests/Physics/CharacterControllerMovementObstacleTests.cs`.
- Étapes :
  1. Après T1.1, mesurer de nouveau ce qu'alloue chaque fenêtre de référence (avant T1.1 : environ 112 octets par `World.Update` dans `SegmentTriggerTests`, 240 dans `Move_ProbeIntroducesNoAllocation`).
  2. Si la référence vaut 0 : remplacer la comparaison par `Assert.Equal(0L, …)` sur chaque fenêtre, comme les autres tests.
  3. Sinon : trouver ce qui alloue dans `World.Update` (allocation par frame = bug du moteur), l'écrire dans ce plan, passer la tâche en ⚠️ Blocked et poser la question à l'auteur (O1).
- Validation : build ; les trois classes vertes 5 fois de suite.
- Commit : `test(allocation): assert exact zero in the windows that compared two allocating runs`

### ⏳ T2.3 — Garde contre le retour des fenêtres directes (selon l'O3)

- Objectif : un test qui parcourt `CasaEngine.Tests` et échoue si une fenêtre de zéro allocation s'ouvre par une lecture directe du compteur.
- Fichiers : nouveau test dans `CasaEngine.Tests/` (emplacement selon les tests de source existants du dépôt, à repérer avant).
- Étapes : repérer le patron des tests qui lisent les sources ; écrire la règle (une affectation `= GC.GetAllocatedBytesForCurrentThread();` dont la variable sert de début de fenêtre) ; mutation : une fenêtre directe ajoutée fait échouer la garde.
- Validation : build ; le test passe sur l'arbre et échoue sur la mutation.
- Commit : `test(allocation): forbid zero-allocation windows opened by a direct counter read`

## Phase 3 — Preuve

### ⏳ T3.1 — Série de suites complètes

- Objectif : prouver le critère de réussite.
- Étapes :
  1. Lancer N suites complètes consécutives (N de l'O5), avec un fichier TRX par suite.
  2. Écrire dans ce plan, par suite : durée, nombre de tests, échecs ; séparer les échecs sans rapport avec l'allocation.
  3. Si un test d'allocation échoue : relever ses octets, ne rien affaiblir, mesurer la cause comme dans « État vérifié », et passer la tâche en ⚠️ Blocked avec la mesure.
- Validation : N suites sans échec d'allocation.
- Commit : `docs(tasks): record the allocation test stability run`

---

## Points ouverts

À trancher par l'auteur avant le lancement, ou à remonter en ⚠️ Blocked si la réponse manque.

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Si `World.Update` alloue encore à chaque pas après T1.1 (fenêtres de référence de T2.2) : (a) le chercher et le corriger dans ce chantier, c'est une allocation par frame ; (b) l'écrire comme bug à part, et garder en attendant la comparaison des deux fenêtres. | T2.2 |
| O2 | Appels de réflexion sur `enum` trouvés par T1.2 sur un chemin par frame : (a) les corriger dans ce chantier, une tâche et un commit chacun ; (b) les lister seulement, correction dans un chantier à part. | T1.2 |
| O3 | Garde automatique contre les fenêtres directes (T2.3) : (a) oui ; (b) non, la règle reste écrite dans le commentaire d'`AllocationWindow`. | T2.3 |
| O4 | Faut-il une ADR pour le protocole de mesure de zéro allocation des tests (numéro réservé ADR-0353) ? Recommandation (a) : non, c'est une convention de test sans effet sur l'architecture, les formats ou l'API publique, déjà écrite dans `AllocationWindow.cs` ; (b) oui, ADR-0353. | T2.1 |
| O5 | Nombre de suites complètes consécutives du critère de réussite : (a) 10, soit environ 25 min (référence : 5 suites sur 7 avec un échec avant correction) ; (b) autre nombre. | T3.1 |
| O6 | Les points ouverts d'autres plans qui citent ces échecs (`origin-main-integration-4-tasks.md` O5, notes de validation de `particle-shape-velocity-tasks.md`) : y ajouter un renvoi vers ce plan à la fin, ou les laisser tels quels ? | T3.1 |
| O7 | Tests instables sans rapport avec l'allocation, vus pendant les mesures (`OpenAlCallbackDeviceLossTests…`, borne de 5 ms dépassée 4 suites sur 20 ; `FailedEntryRollbackTests…`, 1 sur 20) : chantier à part ? | — |

## Hors périmètre

- Les tests de durée et les tests fonctionnels instables (O7).
- Une mesure en processus dédié de type BenchmarkDotNet.
- La réécriture d'`AllocationWindow` ou une nouvelle abstraction de mesure.
- Les tests d'allocation de `MGUI.Tests` (sous-module, autres règles) : ils ont leur propre `AllocationWindow`.
