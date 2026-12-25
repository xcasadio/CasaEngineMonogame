# Plan agent IA — Stabilité des tests de zéro allocation

Plan d'exécution né du diagnostic du 2026-12-21, fait sur la branche `chantier/alloc-test-stability` (base `main` `0a7d6145e`). Le diagnostic est consigné ci-dessous (« État vérifié »). Le plan a été approuvé le 2026-12-21 par le coordinateur, sur délégation explicite de l'auteur ; les points ouverts sont tranchés (« Décisions verrouillées »).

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

- 159 fenêtres de zéro allocation lisent `GC.GetAllocatedBytesForCurrentThread()` : **117** s'ouvrent par `AllocationWindow.Start()` (`CasaEngine.Tests/AllocationWindow.cs`, un GC gen0 bloquant puis la lecture du compteur, commit `075886f54`) ; **42** lectures directes du compteur (`var before = GC.GetAllocatedBytesForCurrentThread();` et formes voisines) ont été relevées dans 35 fichiers ; **41** ouvrent une fenêtre et un cas est à part (ci-dessous). Les 35 fichiers :
  `Animation/AnimatedSpriteLogicalEndClockTests.cs`, `Animation/AnimationControllerTests.cs`, `Animation/SkinnedMeshRenderPoseTests.cs`, `Application/FrameRateLimiterTests.cs`, `Audio/Output/OpenAlCallbackFeederTests.cs`, `Audio/Output/OpenAlLatencyWindowTests.cs`, `CharacterMotion/CharacterMotionWalkMeshTests.cs`, `CharacterMotion/ExternalMoveTests.cs`, `CharacterMotion/GroundRegionEventTests.cs`, `CharacterMotion/SegmentTriggerTests.cs`, `Cutscenes/CameraShotCutsceneActionTests.cs`, `Cutscenes/ManualClockCameraFollowTests.cs`, `Editor/CutsceneOutlinerDragTests.cs`, `Editor/EditorCameraPilotTests.cs`, `Editor/EditorOverlayIconPickerTests.cs`, `EditorServices/Cutscenes/CutsceneDropTargetResolverTests.cs`, `EditorServices/Cutscenes/CutscenePlayTimingsTests.cs`, `Physics/CharacterControllerSolidTests.cs`, `Physics/CharacterControllerWalkMeshTests.cs`, `Physics/GroundRegionTests.cs`, `Physics/SolidCylinderComponentTests.cs`, `Physics/SolidInteractionTests.cs`, `Physics/TriangleMeshCollisionFieldMoverTests.cs`, `Physics/TriangleMeshCollisionFieldSamplingTests.cs`, `Rendering/ReflectionProbeFailedAssetTests.cs`, `Rendering/SceneDepthPrepassGpuTests.cs`, `SaveGames/SaveGameFormatTestSupport.cs`, `Scene/EntityExtentBoundsTests.cs`, `Scene/Follow2dCameraComponentTests.cs`, `Scene/OrbitCameraComponentTests.cs`, `Scene/RenderInterpolationTransformTests.cs`, `Scene/StaticSpriteWorldTransformTests.cs`, `UI/Backend/DesktopFrameGpuAllocationTests.cs`, `UI/Backend/TextSpanGpuTests.cs`, `Video/CameraTrackComponentTests.cs` (tous sous `CasaEngine.Tests/`).
- Cas à part, `UI/Backend/DesktopFrameGpuAllocationTests.cs:413-415` (`MeasureFrames`) : les lectures `a` et `b` sont faites **à chaque itération**, dans une fenêtre déjà ouverte par le `StartWindow()` local (`:405`), qui fait le même GC gen0 bloquant qu'`AllocationWindow.Start()`. Ce n'est pas une ouverture de fenêtre : la remplacer par `AllocationWindow.Start()` imposerait un GC à chaque itération et changerait le test. Elle reste telle quelle (T2.1).
- Deux aides locales équivalentes à `AllocationWindow.Start()` (GC gen0 bloquant puis lecture) : `StartWindow()` de `UI/Backend/DesktopFrameGpuAllocationTests.cs:163` et de `UI/Backend/DrawTransactionRearmGpuTests.cs:766`. Leurs fenêtres sont déjà exactes ; elles restent hors périmètre (pas de remplacement, voir « Hors périmètre »).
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

- `CharacterControllerSettings.Validate()` (`CasaEngine/Framework/Scene/Entities/Components/CharacterControllerSettings.cs:332`) appelle `Enum.IsDefined(FieldMoveMode)`. `Validate()` est appelé à chaque pas : `CharacterControllerComponent.Update` (`CharacterControllerComponent.cs:255`), `Move` (`:504`), le pas sur walk mesh (`CharacterControllerComponent.WalkMesh.cs:309`). Deux autres appels sont hors du pas : le setter `Settings` (`CharacterControllerComponent.cs:97`) et `ValidateDependencies` (`:385`) ; la correction de `Validate()` les couvre aussi, sans effet sur leur sens. Ajouté par `fc04a21b8` (2026-11-26).
- Mesuré seul, sans charge, de façon déterministe : après `GC.Collect(n, Forced, blocking)` pour n = 0, 1, 2, le premier `Update` alloue **240 octets**, les suivants 0 ; `Enum.IsDefined(CharacterFieldMoveMode.Footprint)` seul : 240 octets au premier appel après le GC, 0 au second ; `Validate()` seul : 240 ; `typeof(CharacterFieldMoveMode).IsEnum` : 0. Après un GC complet, la fenêtre de `WalkMeshStep_DoesNotAllocate` compte 480 octets. Ce qui, dans le runtime, est recréé après le GC n'a pas été lu dans les sources du runtime : seul le comportement est établi.
- Sous charge (72 196 fenêtres de 1 000 pas pendant une suite complète) : toute fenêtre à lecture directe traversée par un GC éphémère compte 240 ou 480 octets (42 sur 42) ; les fenêtres sans GC comptent 0 (2 exceptions à 240 sur 74 144).
- Avec les 42 lectures directes remplacées par `AllocationWindow.Start()` (changement temporaire, qui touchait aussi la lecture par itération de `DesktopFrameGpuAllocationTests.MeasureFrames`, voir l'inventaire), les deux tests du contrôleur échouent **à chaque exécution** (240 octets), seuls ou en suite : c'est pourquoi l'essai d'`AllocationWindow` noté dans `origin-main-integration-4-tasks.md` (O5) « n'y change rien ». `CharacterControllerMovementObstacleTests.Move_ProbeIntroducesNoAllocation` en est aussi victime : sa référence vaut 240 au lieu de 0, et le test échoue quand une fenêtre voit un GC de plus que l'autre (attendu 480, obtenu 240, vu une fois sur 4 suites).
- Correction essayée temporairement : la condition remplacée par une comparaison explicite aux trois valeurs de `CharacterFieldMoveMode` ; ensuite le premier `Update` après un GC gen0, 1 ou 2 alloue 0, et les 308 tests de `Physics.CharacterController*`, `SegmentTriggerTests`, `ExternalMoveTests`, `GroundRegionEventTests` et `CharacterMotionWalkMeshTests` passent 3 fois sur 3 avec des fenêtres `AllocationWindow`.

### Cause 2 — défaut de mesure des fenêtres à lecture directe (défaut des tests)

- Chemin du dessin d'une pose (`SkinnedMeshRenderPose`, fenêtres d'environ 50 ms, toutes traversées par une pause du runtime, mesurée par `GC.GetTotalPauseDuration()`) : en lecture directe après une allocation, **3 fenêtres sur 4 383** comptent un saut de 7 064 à 7 528 octets **en un seul appel** ; en `AllocationWindow.Start()`, **0 sur 4 381**. Deux de ces sauts n'ont changé aucun compteur de GC (`CollectionCount(0..2)`, index du dernier GC d'arrière-plan) mais ont une pause : c'est la signature d'une phase suspendue d'un GC d'arrière-plan commencé avant la fenêtre. Le saut, proche d'un quantum d'allocation, et son absence quand le contexte d'allocation est vide concordent avec le mécanisme documenté dans `AllocationWindow.cs` (le compteur gagne la fin inutilisée du contexte quand un GC d'arrière-plan l'annule). La lecture de `gc.cpp` citée par ce commentaire n'a pas été refaite.
- Chemin `SolidRegistry.TryFindInteractionTarget` (`Query_DoesNotAllocate`, 312 octets une fois) : **0 fenêtre non nulle sur 230 000**, sous charge, rig chauffé ou neuf, dans les deux modes, et 0 octet après un GC gen0 ou complet forcé. Le chemin n'alloue pas ; l'échec isolé est attribué à la cause 2 **par élimination**, sans reproduction.
- Avec les 42 lectures directes remplacées par `AllocationWindow.Start()` (même changement temporaire) : 4 suites complètes sans autre échec d'allocation que ceux de la cause 1.
- Une fenêtre dont le code alloue lui-même (`SegmentTriggerTests`, `GroundRegionEventTests` : environ 112 octets par `World.Update`, 112 240 octets pour 1 000 pas) reste exposée à la cause 2 même avec `AllocationWindow.Start()`, puisque son contexte redevient non vide dès la première allocation ; la cause 1 y ajoute aussi 240 octets par GC et par personnage.

### Essai combiné (temporaire, retiré)

- Correction de la cause 1 et 42 lectures directes remplacées par `AllocationWindow.Start()` (même changement temporaire), ensemble : **3 suites complètes sur 3 vertes** (13 510 tests, dont 6 tests de diagnostic inertes sans leur variable d'environnement), 0 échec. C'est un aperçu du résultat de T1.1 et T2.1, pas la preuve de T3.1.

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

Tranchées le 2026-12-21 par le coordinateur, sur délégation explicite de l'auteur (« Approuvé les plan de manière autonome »), selon les recommandations de la vérification du plan (APPROVE) :

- **O1 (a)** : si `World.Update` alloue encore à chaque pas après T1.1, l'allocation est cherchée et corrigée dans ce chantier.
- **O2 (b)** : les appels de réflexion sur `enum` trouvés par T1.2 sur un chemin par frame sont listés seulement ; exception : un appel qui ferait échouer un test d'allocation au critère final (T3.1) se corrige ici.
- **O3 (a)** : garde automatique contre les fenêtres directes (T2.3).
- **O4 (a)** : pas d'ADR ; le numéro réservé ADR-0380 n'est pas utilisé.
- **O5 (a)** : 10 suites complètes consécutives.
- **O6 (a)** : renvoi d'une ligne vers ce plan dans les autres plans qui citent ces échecs, dans le commit de T3.1.
- **O7 (a)** : les tests instables sans rapport avec l'allocation vont à un chantier à part ; ils restent listés à part dans T3.1.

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

### ✅ T1.1 — Validation du mode de déplacement sans réflexion

- Objectif : le pas d'un contrôleur de personnage n'alloue rien, même juste après un GC.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerSettings.cs` ; `CasaEngine.Tests/Physics/CharacterControllerSettingsTests.cs` (validation) ; `CasaEngine.Tests/Physics/CharacterControllerWalkMeshTests.cs` (allocation).
- Étapes :
  1. Dans `Validate()`, remplacer `!Enum.IsDefined(FieldMoveMode)` par une comparaison explicite aux membres de `CharacterFieldMoveMode` (`Footprint`, `TriangleMover`, `HeadingDeflect`) ; même exception, même message. `ReadFieldMoveMode` (chargement, hors chemin chaud) garde `Enum.IsDefined`.
  2. Allocation (`CharacterControllerWalkMeshTests.cs`) : après chauffe, `AllocationWindow.Start()` puis un seul `Update` d'un contrôleur sur walk mesh : 0 octet (avant la correction : 240, de façon déterministe).
  3. Sens de la validation (`CharacterControllerSettingsTests.cs`) : le test existant `FieldMoveMode_DefaultsToFootprint_LoadsByName_Clones_AndRejectsUnknownValues` (`:89`) rejette déjà `(CharacterFieldMoveMode)7` ; y ajouter le rejet de `(CharacterFieldMoveMode)(-1)`. Ajouter un test qui fait passer `Validate()` sur **chaque** valeur de `Enum.GetValues<CharacterFieldMoveMode>()` (test hors chemin chaud) : un membre ajouté plus tard à l'enum sans être ajouté à la comparaison explicite fait alors échouer un test au lieu d'être rejeté en silence.
  4. Mutations, chacune avec reconstruction puis rétablissement : remettre `Enum.IsDefined` fait échouer le test d'allocation (240 octets) ; retirer un membre de la comparaison explicite fait échouer le test sur chaque valeur.
- Validation : build ; filtre `Physics.CharacterController|CharacterMotion` vert 5 fois de suite ; les deux mutations constatées.
- Commit : `fix(physics): validate the field move mode without reflection in the step`
- Note de validation (2026-12-21) : `Validate()` compare `FieldMoveMode` aux trois membres. Nouveaux tests `CharacterControllerWalkMeshTests.WalkMeshStep_JustAfterAGc_DoesNotAllocate` (un `Update` juste après `AllocationWindow.Start()`) et `CharacterControllerSettingsTests.Validate_AcceptsEveryFieldMoveMode` ; rejet de `(CharacterFieldMoveMode)(-1)` ajouté. Mutations : `Enum.IsDefined` remis en tête de la condition, le test d'allocation échoue (`Expected: 0, Actual: 240`) ; `HeadingDeflect` retiré de la comparaison, `Validate_AcceptsEveryFieldMoveMode` et les tests du mode `HeadingDeflect` échouent (« field move mode 2 is unknown ») ; rétabli. `dotnet build` des deux solutions : 0 erreur. Filtre `Physics.CharacterController|CharacterMotion` : 330/330, 5 fois de suite (les séries 2 à 5, une dizaine de secondes chacune, ont tourné pendant que le verrou de rejeu de l'hôte était posé par un autre chantier). Suite complète : 13 506/13 506, 2 min 13 s. `bash Tools/check-docs.sh --strict` : 0 violation.

### ✅ T1.2 — Inventaire des appels de réflexion sur `enum` dans les chemins par frame

- Objectif : savoir si d'autres chemins chauds appellent `Enum.IsDefined`, `Enum.GetValues`, `Enum.GetName` ou `HasFlag` à chaque frame (même classe de bug que T1.1).
- Sources : `rg -n "Enum\.(IsDefined|GetValues|GetNames|GetName)|\.HasFlag\(" CasaEngine --glob "*.cs"` (environ 70 occurrences le 2026-12-21, en majorité au chargement ou dans `ToString`) ; pour chaque appel candidat, l'appelant par frame (codegraph ou Serena).
- Étapes :
  1. Classer chaque occurrence : chargement, construction, validation d'API, chemin par frame.
  2. Pour chaque appel par frame, mesurer avec `AllocationWindow.Start()` le premier appel après un GC.
  3. Écrire le tableau dans ce plan (note de validation). Corriger seulement selon la réponse à l'O2.
- Validation : tableau complet dans ce plan ; aucun code touché sans réponse à l'O2.
- Commit : `docs(tasks): list enum reflection calls on per-frame paths`
- Note de validation (2026-12-21, après T1.1) : la commande `rg` donne 47 occurrences dans `CasaEngine/` (hors le commentaire ajouté par T1.1), classées par la méthode qui les contient et ses appelants (`rg`). **Aucune n'est sur un chemin par frame.**

  | Classe | Occurrences | Appel |
  |---|---|---|
  | `ToString` | 9 | `Enum.GetName(Type)` des formes de `CasaEngine/Engine/Geometry/` (`Box`, `Capsule`, `Cone`, `Cylinder`, `ShapeCircle`, `ShapeLine`, `ShapePolygone`, `ShapeRectangle`, `Sphere`) |
  | Chargement d'un asset ou d'un réglage | 24 | `ShapeLoader.LoadShape2d`/`LoadShape3d` (2), `UINavigationInput.TryGetUIAction` (lecture des liaisons), `UIScreenAsset.ReadEnum` (2), `SoundAsset.ReadEnum` et `TryReadParameterBinding` (2), `CutsceneAssetJsonSerializer.ReadEnum` (2), `AudioMixerAssetJsonSerializer.ReadFilterType`, `ProjectSettingsHelper.ReadVirtualResolution` et `ReadAudioBackend` (2), `ParticleEffectAssetJsonSerializer.LoadSubEmitters`, `TileMapDepthSettings.ReadEnum`, `SpriteData.ReadPsxSemiTransparency`, `DepthSortable2DComponent.ReadEnum`, `StaticSpriteComponent.ReadBlendMode` (2), `CharacterControllerSettings.ReadFieldMoveMode`, `SkinnedMeshComponent.Load`, `WorldVirtualResolutionReader.Read` (depuis `World.Load`), `VisualEffectProperties.TryParse` et `TryParseEnumValue` (3, depuis `VisualEffectAssetJsonSerializer`) |
  | Message d'erreur ou texte statique | 3 | `VisualEffectProperties.NamesText` (initialiseur statique), `GetEnumValueNamesText` (2, messages du validateur et du sérialiseur) |
  | Construction | 6 | constructeurs de `Vector3AnimationTrack`, `QuaternionAnimationTrack` (import, compression, reciblage), `EffectTrack` (2, depuis le sérialiseur), `BepuPhysicsEngine` (`HasFlag`), `ProceduralSkyCubeFactory.CreateReflectionCube` (`GetValues`) |
  | Résolution au démarrage | 1 | `AudioBackendSelection.Resolve` (depuis `AudioSystemComponent`) |
  | Démarrage d'une lecture ou d'une action (un appel par événement, pas par frame) | 4 | `VisualEffectValidator.ValidateElement` et `VisualEffectProperties.IsEnumValueDefined` (2), appelés par `VisualEffectAsset.Validate` depuis `VisualEffectRuntime.Start` (aussi par le sérialiseur) ; `ScreenEffectService.StartFadeFrames` (surcharge du volet, `Enum.IsDefined(edge)`), appelée au début d'une action `FadeFrames` de cutscene (`CutsceneActionCoroutineFactory`) |

  Mesure (test temporaire, retiré, non commité) : `StartFadeFrames` avec un volet, après 20 appels de chauffe, alloue **240 octets** au premier appel après `GC.Collect(n, Forced, blocking)` pour n = 0, 1, 2, et 0 au second : même classe que T1.1, sur un appel par événement. Aucune fenêtre d'allocation des tests ne traverse ces appels : les fenêtres de `ScreenEffectServiceTests` et des tests d'effets et de particules (`VisualEffectRuntimeTests`, `VisualEffectRenderClockTests`, `SkinnedMaterialRenderClockTests`, `ParticleRenderClockTests`, `ParticleMeshTests`) s'ouvrent par `AllocationWindow.Start()` après le démarrage, et un appel dans une telle fenêtre la ferait échouer à chaque exécution. Selon l'O2 (b), rien n'est corrigé ici ; à reprendre dans un chantier à part : `ScreenEffectService.StartFadeFrames` (240 octets au premier démarrage d'un volet après un GC), et la validation de `VisualEffectRuntime.Start` si le démarrage d'un effet doit un jour ne rien allouer.

## Phase 2 — Tests

### ✅ T2.1 — Ouvrir les 41 fenêtres directes par `AllocationWindow.Start()`

- Objectif : plus aucune fenêtre de zéro allocation n'est faussée par l'état du contexte d'allocation au moment de l'ouvrir.
- Fichiers : les 35 fichiers listés dans « Inventaire des fenêtres de mesure », sauf `UI/Backend/DesktopFrameGpuAllocationTests.cs`, qui n'a pas d'ouverture directe (34 fichiers, 41 ouvertures) ; `CasaEngine.Tests/AllocationWindow.cs` (commentaire).
- Étapes :
  1. Remplacer chacune des 41 lectures directes qui ouvrent une fenêtre par `AllocationWindow.Start()` ; ne pas toucher aux lectures par itération de `DesktopFrameGpuAllocationTests.MeasureFrames` (`:413-415`), dont la fenêtre est déjà ouverte par `StartWindow()`, ni aux deux `StartWindow()` locaux ; vérifier à la main que rien ne s'exécute entre l'appel et le code mesuré (le commentaire d'`AllocationWindow` l'exige) ; laisser les lectures de fin de fenêtre telles quelles.
  2. `SaveGameFormatTestSupport.AllocatedBytes` : même changement dans l'aide.
  3. Compléter le commentaire d'`AllocationWindow` : le GC forcé rend aussi déterministe une allocation qui ne suit qu'un GC (cause 1), et il ne protège pas une fenêtre dont le code alloue lui-même.
  4. Mutation : un `new object()` juste après `Start()` dans `AllocationWindow` fait échouer toutes les fenêtres converties (24 octets chacune), puis rétablir.
- Validation : build ; tests des 34 fichiers verts 5 fois de suite ; mutation constatée ; plus aucune lecture directe qui ouvre une fenêtre (contrôle de T2.3, ou `rg` sur la règle de T2.3 si l'O3 est (b)).
- Commit : `test(allocation): open every zero-allocation window with an empty allocation context`
- Note de validation (2026-12-21) : les 41 ouvertures directes des 34 fichiers sont remplacées par `AllocationWindow.Start()`, sur la ligne même ; vérifié à la main, rien n'alloue entre l'appel et le code mesuré (seules des déclarations `var found = 0;`, `var drawn = 0;` ou un `if (shared)` suivent). Six fenêtres sont rouvertes à chaque itération (`CameraTrackComponentTests` 2, `ManualClockCameraFollowTests` 2, `SceneDepthPrepassGpuTests` 2) : elles font maintenant un GC gen0 par itération (au plus 2 × 1 200 par mesure) ; les 34 fichiers passent en 5 à 6 s. Les lectures de fin de fenêtre, les lectures par itération de `DesktopFrameGpuAllocationTests.MeasureFrames` et les deux `StartWindow()` sont inchangées. Commentaire d'`AllocationWindow` complété. Plus aucune lecture `(var|long) (before|allocatedBefore|beforeCommit|beforeDraw|start|baseline)\w* = GC.GetAllocatedBytesForCurrentThread();` (`rg`, 0 ligne) ; 160 `AllocationWindow.Start()` (117 + 41 + le test de T1.1 + l'exemple du commentaire). Mutation (`GC.KeepAlive(new object())` après la lecture dans `Start()`, puis rétablie) : 37 tests des 34 fichiers échouent, chacun de 24 octets par ouverture (28 800 = 1 200 × 24 pour une fenêtre par itération). **Écart avec l'étape 4** : les fenêtres de six fichiers ne font pas échouer leur test sous la mutation, parce que leur assertion n'est pas `== 0` : `ExternalMoveTests` et `CharacterMotionWalkMeshTests` (`allocated < 1024`), `BinarySaveGameFormatTests` (par `SaveGameFormatTestSupport.AllocatedBytes`, budget), `SceneDepthPrepassGpuTests` (deux mesures comparées), `SegmentTriggerTests` et `GroundRegionEventTests` (comparaisons de T2.2). L'inventaire de l'« État vérifié » ne citait comme exceptions que les trois comparaisons ; les bornes `< 1024` de `ExternalMoveTests` et `CharacterMotionWalkMeshTests` ne sont pas changées ici (hors des tâches du plan, voir « Suites »). `dotnet build` des deux solutions : 0 erreur. Tests des 34 fichiers (1 110 tests, filtre par classe et `CasaEngine.Tests.SaveGames.`) : verts 5 fois de suite. Suite complète : 13 506/13 506, 2 min 19 s. `check-docs --strict` : 0 violation.

### ✅ T2.2 — Tests qui comparent deux fenêtres qui allouent

- Objectif : `SegmentTriggerTests.EvaluatingTheSegments_AllocatesNothing`, `GroundRegionEventTests` (méthode `Measure`) et `CharacterControllerMovementObstacleTests.Move_ProbeIntroducesNoAllocation` affirment une mesure exacte.
- Fichiers : `CasaEngine.Tests/CharacterMotion/SegmentTriggerTests.cs`, `CasaEngine.Tests/CharacterMotion/GroundRegionEventTests.cs`, `CasaEngine.Tests/Physics/CharacterControllerMovementObstacleTests.cs`.
- Étapes :
  1. Après T1.1, mesurer de nouveau ce qu'alloue chaque fenêtre de référence (avant T1.1 : environ 112 octets par `World.Update` dans `SegmentTriggerTests`, 240 dans `Move_ProbeIntroducesNoAllocation`).
  2. Si la référence vaut 0 : remplacer la comparaison par `Assert.Equal(0L, …)` sur chaque fenêtre, comme les autres tests.
  3. Sinon : trouver ce qui alloue dans `World.Update` (allocation par frame = bug du moteur), l'écrire dans ce plan, passer la tâche en ⚠️ Blocked et poser la question à l'auteur (O1).
- Validation : build ; les trois classes vertes 5 fois de suite.
- Commit : `test(allocation): assert exact zero in the windows that compared two allocating runs`
- Note de validation (2026-12-21) : étape 1, après T1.1 et T2.1, les assertions passées à `== 0` sur chaque fenêtre : `CharacterControllerMovementObstacleTests.Move_ProbeIntroducesNoAllocation` vaut 0 sur ses trois fenêtres ; `SegmentTriggerTests` vaut 112 000 octets pour 1 000 pas et `GroundRegionEventTests` 22 400 pour 200 pas, soit **112 octets par `World.Update`** avec deux personnages, segments ou régions coupés. Étape 3 menée selon l'O1 (a) (corriger ici) au lieu du blocage : un test temporaire (retiré, non commité) mesure `World.Update` seul, 32 octets par appel pour un monde vide, avec ou sans champ, avec une entité simple, et 72 avec un contrôleur de personnage ; un `EventListener` sur `GCAllocationTick` (20 000 pas) ne voit que deux types : `List<Entity>` et un énumérateur boxé de `EntityComponent`. Causes, lues dans le code : `World.Update` crée `var toRemove = new List<Entity>()` à chaque appel (32 octets) ; `Entity.Components` est un `IEnumerable<EntityComponent>`, et le `foreach` de `World.IsBoundingBoxDirty` ou d'`Entity.ClearBoundingBoxDirty`, appelés à chaque pas pour une entité à maintenance spatiale dynamique, boxe l'énumérateur de la liste (40 octets par entité et par pas) ; 32 + 2 × 40 = 112. Correction (moteur, fichiers hors de la liste de la tâche, au titre de l'O1 (a)) : `CasaEngine/Framework/Scene/World/World.cs` garde la liste dans un champ `_entitiesToRemove`, vidée avant la boucle des entités et après les retraits (même patron que `_destroyedChildEntities` ; seul `GameManager` appelle `World.Update` dans le moteur, `rg`), et parcourt `actor.ComponentList` par index ; `CasaEngine/Framework/Scene/Entities/Entity.cs` parcourt `_components` par index dans `ClearBoundingBoxDirty`, comme `HasDrawnContent` juste au-dessus. Après correction, le test temporaire mesure 0 octet par `World.Update` dans les quatre cas. Étape 2 : les trois tests affirment `0` sur chaque fenêtre (`SegmentTriggerTests` et `GroundRegionEventTests` : les deux mesures ; `Move_ProbeIntroducesNoAllocation` : référence, obstacle et sonde qui ne bloque jamais). Mutations (chacune rétablie), sur les tests `CharacterMotion`, `Physics`, `Scene` et `World` (1 523 tests) : la liste recréée à chaque appel fait échouer `SegmentTriggerTests` et `GroundRegionEventTests` ; le `foreach` remis dans `IsBoundingBoxDirty` fait échouer `GroundRegionEventTests` ; le `foreach` remis dans `ClearBoundingBoxDirty` fait échouer les deux. `dotnet build` des deux solutions : 0 erreur. Les trois classes (66 tests) : vertes 5 fois de suite. Suite complète : 13 506/13 506, 2 min 16 s. `check-docs --strict` : 0 violation. Commit fait sous `fix(scene)` plutôt que le `test(allocation)` prévu, parce qu'il corrige aussi le moteur.

### ✅ T2.3 — Garde contre le retour des fenêtres directes (selon l'O3)

- Objectif : un test qui parcourt `CasaEngine.Tests` et échoue si une fenêtre de zéro allocation s'ouvre par une lecture directe du compteur.
- Fichiers : nouveau test dans `CasaEngine.Tests/` ; patron des tests qui lisent les sources du dépôt : `CasaEngine.Tests/Rendering/ColorPipelineBindingTests.cs` (`FindRepositoryRoot()`, `File.ReadAllText`).
- Règle, sur chaque fichier `*.cs` de `CasaEngine.Tests/` (sauf `bin/`, `obj/`) :
  1. Une ligne de la forme `(var|long) <nom> = GC.GetAllocatedBytesForCurrentThread();` est un **début de fenêtre** quand `<nom>` est soustrait plus loin dans la même méthode (`… - <nom>`) ou comparé à une lecture ultérieure (`Assert.Equal(<nom>, GC.GetAllocatedBytesForCurrentThread())`).
  2. Ne sont **pas** des débuts de fenêtre, donc jamais signalées : une lecture de fin de fenêtre, dont la variable n'apparaît qu'à gauche d'une soustraction (`after`) ; une lecture placée dans une boucle à l'intérieur d'une fenêtre déjà ouverte par `AllocationWindow.Start()` ou par un `StartWindow()` local (le seul cas actuel, `MeasureFrames`, est en plus nommé au point 3).
  3. Exceptions nommées, en liste blanche dans le test avec leur raison, et rien d'autre : `UI/Backend/DesktopFrameGpuAllocationTests.cs` `MeasureFrames` (lectures `a`/`b` par itération dans la fenêtre de `StartWindow()`) ; les corps des deux `StartWindow()` locaux (`DesktopFrameGpuAllocationTests.cs`, `DrawTransactionRearmGpuTests.cs`) et d'`AllocationWindow.Start()`, qui lisent le compteur juste après le GC.
  4. Si la règle 1 ne se laisse pas écrire sans analyse de la méthode, forme plus simple équivalente : signaler toute ligne `(var|long) (before|allocatedBefore|beforeCommit|beforeDraw|start|baseline)\w* = GC.GetAllocatedBytesForCurrentThread();` (les noms de début de fenêtre relevés le 2026-12-21), avec la même liste blanche. La forme retenue est écrite dans la note de validation.
- Étapes : écrire la règle ; la lancer sur l'arbre après T2.1 ; puis les mutations.
- Validation : build ; **aucun faux positif sur l'arbre** (le test passe après T2.1 sans exception autre que la liste blanche, et les 41 fenêtres converties, les lectures `after` et `MeasureFrames` ne sont pas signalées) ; mutations : une fenêtre directe ajoutée (`var before = GC.GetAllocatedBytesForCurrentThread();` suivi d'un `… - before`) fait échouer la garde avec le fichier et la ligne ; une lecture `after` ajoutée en fin de fenêtre ne la fait pas échouer.
- Commit : `test(allocation): forbid zero-allocation windows opened by a direct counter read`
- Note de validation (2026-12-21) : **forme retenue, la règle 1 complète**, écrite sur l'arbre syntaxique de Roslyn (`Microsoft.CodeAnalysis.CSharp`, déjà référencé par `CasaEngine.Tests`, aucune dépendance ajoutée) dans `CasaEngine.Tests/AllocationWindowGuardTests.cs`. Un local initialisé par `GC.GetAllocatedBytesForCurrentThread()` est un début de fenêtre quand son bloc, après la déclaration, le soustrait (`… - nom`) ou le compare par `Assert.Equal(nom, GC.GetAllocatedBytesForCurrentThread())`. N'est pas un début une lecture placée dans une boucle d'un membre qui a appelé `AllocationWindow.Start()` ou `StartWindow()` avant cette boucle (règle 2). La liste blanche, par fichier et membre, avec sa raison : `UI/Backend/DesktopFrameGpuAllocationTests.cs` `MeasureFrames` et `StartWindow`, `UI/Backend/DrawTransactionRearmGpuTests.cs` `StartWindow`, `AllocationWindow.cs` `Start`. Seuls les fichiers qui contiennent le nom du compteur sont analysés (`bin/` et `obj/` exclus) ; la garde passe en moins d'une seconde. Un second test vérifie la règle sur une source en ligne : fenêtre directe soustraite, fenêtre comparée par `Assert.Equal` et lecture dans une boucle sans fenêtre ouverte signalées ; lecture `after`, lecture par itération après `StartWindow()` et lecture inutilisée non signalées. Sur l'arbre après T2.2 : 0 signalement (les 41 fenêtres converties, les lectures `after` et `MeasureFrames` ne sont pas signalées). Mutations (chacune rétablie) : `WalkMeshStep_DoesNotAllocate` rouvert par `var before = GC.GetAllocatedBytesForCurrentThread();` fait échouer la garde avec `Physics/CharacterControllerWalkMeshTests.cs:560: var before = GC.GetAllocatedBytesForCurrentThread();` ; une lecture `var after = GC.GetAllocatedBytesForCurrentThread();` ajoutée en fin de fenêtre (`after - before`) ne la fait pas échouer ; `MeasureFrames` retiré de la liste blanche, la garde passe encore (la règle 2 suffit). `dotnet build` des deux solutions : 0 erreur. Suite complète : 13 508/13 508, 2 min 16 s. `check-docs --strict` : 0 violation.

## Phase 3 — Preuve

### ✅ T3.1 — Série de suites complètes

- Objectif : prouver le critère de réussite.
- Étapes :
  1. Lancer N suites complètes consécutives (N de l'O5), avec un fichier TRX par suite.
  2. Écrire dans ce plan, par suite : durée, nombre de tests, échecs ; séparer les échecs sans rapport avec l'allocation.
  3. Selon l'O6 (a) : ajouter le renvoi d'une ligne vers ce plan dans `origin-main-integration-4-tasks.md` (O5) et dans les notes de `particle-shape-velocity-tasks.md`.
  4. Si un test d'allocation échoue : relever ses octets, ne rien affaiblir, mesurer la cause comme dans « État vérifié », et passer la tâche en ⚠️ Blocked avec la mesure.
- Validation : N suites sans échec d'allocation.
- Commit : `docs(tasks): record the allocation test stability run`
- Note de validation (2026-12-21), sur `00a482094` (T1.1 à T2.3) : un build de `CasaEngine.Tests` (0 erreur), puis 10 suites complètes consécutives `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --logger trx`, une TRX par suite (hors dépôt). Avant chaque suite, la série attend que le verrou de rejeu de l'hôte soit levé, puis qu'aucun `testhost.exe` ne tourne sur la machine (10 min au plus). La charge est relevée avant et après chaque suite : processus `testhost.exe` et moyenne de `LoadPercentage` du processeur. Les 17 ou 18 processus MSBuild comptés à chaque relevé sont des nœuds inactifs gardés par `nodeReuse` ; un seul `dotnet test` ou `dotnet build` actif a été vu en ligne de commande, celui de la série.

  | Suite | Début | Attente | Charge avant | Charge après | Durée (`dotnet test`) | Tests | Échecs d'allocation | Autres échecs |
  |---|---|---|---|---|---|---|---|---|
  | 1 | 09:14 | 0 s | 0 testhost, 8 % | 0, 13 % | 2 min 18 s | 13 508 | 0 | 1 : `VideoSpriteComponentGpuTests.InitializeWithWorld_WhenTheFirstPictureCannotBeDecoded_ThrowsDisposesThePlayer_AndReleasesTheHold` (`LiveTextureCount` : attendu 538, obtenu 72) |
  | 2 | 09:16 | 0 s | 0, 10 % | 0, 5 % | 2 min 20 s | 13 508 | 0 | 0 |
  | 3 | 09:19 | 0 s | 0, 12 % | 0, 17 % | 2 min 18 s | 13 508 | 0 | 0 |
  | 4 | 09:22 | 0 s | 0, 9 % | 0, 12 % | 2 min 25 s | 13 508 | 0 | 1 : `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_game_commands_beyond_the_ring_capacity_do_not_wait_and_the_backend_stays_available` (« A game command waited 9,26 ms after the device loss. ») |
  | 5 | 09:24 | 0 s | 0, 19 % | 0, 8 % | 2 min 45 s | 13 508 | 0 | 0 |
  | 6 | 09:38 (verrou de rejeu d'un autre chantier avant) | 0 s | 0, 5 % | 1 testhost, 18 % | 2 min 30 s | 13 508 | 0 | 0 |
  | 7 | 09:41 | 30 s | 0, 16 % | 0, 77 % | 2 min 56 s | 13 508 | 0 | 0 |
  | 8 | 10:13 (verrou de rejeu d'un autre chantier avant) | 180 s | 0, 22 % | 0, 31 % | 2 min 23 s | 13 508 | 0 | 0 |
  | 9 | 10:16 | 0 s | 0, 7 % | 1 testhost, 35 % | 2 min 24 s | 13 508 | 0 | 0 |
  | 10 | 10:20 | 90 s | 1 testhost, 13 % | 0, 8 % | 2 min 42 s | 13 508 | 0 | 0 |

  **Critère de réussite atteint : 10 suites complètes consécutives sans aucun échec d'un test d'allocation.** Avant correction, 5 suites sur 7 avaient au moins un tel échec (« État vérifié »). Les deux autres échecs sont hors périmètre (O7 (a)) : la borne de durée d'`OpenAlCallbackDeviceLossTests` est déjà listée dans « Autres échecs vus pendant les mesures » ; `VideoSpriteComponentGpuTests…ReleasesTheHold`, qui compare un nombre de textures GPU vivantes, est un nouveau cas de test instable à ranger avec eux. Dans 3 suites, un autre `testhost.exe` tournait au début ou à la fin (colonnes de charge) : la série n'a donc pas toujours tourné seule sur la machine. Renvois d'une ligne ajoutés selon l'O6 (a) : `origin-main-integration-4-tasks.md` (O5) et `particle-shape-velocity-tasks.md` (note de T1.5). `check-docs --strict` : 0 violation.

---

## Points ouverts

Tous tranchés le 2026-12-21 (coordinateur, sur délégation explicite de l'auteur ; voir « Décisions verrouillées ») : O1 (a), O2 (b) avec son exception, O3 (a), O4 (a), O5 (a), O6 (a), O7 (a). Le tableau garde les options telles qu'elles ont été posées.

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Si `World.Update` alloue encore à chaque pas après T1.1 (fenêtres de référence de T2.2) : (a) le chercher et le corriger dans ce chantier, c'est une allocation par frame ; (b) l'écrire comme bug à part, et garder en attendant la comparaison des deux fenêtres. Recommandation : (a), une allocation par frame du moteur, de la même famille que T1.1. | T2.2 |
| O2 | Appels de réflexion sur `enum` trouvés par T1.2 sur un chemin par frame : (a) les corriger dans ce chantier, une tâche et un commit chacun ; (b) les lister seulement, correction dans un chantier à part. Recommandation : (b), pour garder ce chantier court et prouvable ; exception : un appel sur un chemin dont le test d'allocation échoue au critère de T3.1 se corrige ici. | T1.2 |
| O3 | Garde automatique contre les fenêtres directes (T2.3) : (a) oui ; (b) non, la règle reste écrite dans le commentaire d'`AllocationWindow`. Recommandation : (a), avec la règle sans faux positif de T2.3. | T2.3 |
| O4 | Faut-il une ADR pour le protocole de mesure de zéro allocation des tests (numéro réservé ADR-0380) ? (a) Non, c'est une convention de test sans effet sur l'architecture, les formats ou l'API publique, déjà écrite dans `AllocationWindow.cs` ; (b) oui, ADR-0380. Recommandation : (a). | T2.1 |
| O5 | Nombre de suites complètes consécutives du critère de réussite : (a) 10, soit environ 25 min (référence : 5 suites sur 7 avec un échec avant correction) ; (b) autre nombre. Recommandation : (a). | T3.1 |
| O6 | Les points ouverts d'autres plans qui citent ces échecs (`origin-main-integration-4-tasks.md` O5, notes de validation de `particle-shape-velocity-tasks.md`) : (a) ajouter dans chacun un renvoi d'une ligne vers ce plan, dans le commit de T3.1, sans rien changer d'autre ; (b) les laisser tels quels. Recommandation : (a). | T3.1 |
| O7 | Tests instables sans rapport avec l'allocation, vus pendant les mesures (`OpenAlCallbackDeviceLossTests…`, borne de 5 ms dépassée 4 suites sur 20 ; `FailedEntryRollbackTests…`, 1 sur 20) : (a) un chantier à part pour les tests de durée et les tests fonctionnels instables, hors de ce plan, ces échecs restant listés à part dans T3.1 ; (b) les traiter dans ce plan. Recommandation : (a). | T3.1 |

**O7, suite pour `OpenAlCallbackDeviceLossTests` (2026-12-25, tâche 1.1 d'`openspec/changes/add-debug-measurements`)** : la borne de 5 ms est supprimée. Dans une sortie de test, la lecture d'`IsAvailable` par une commande qui trouve l'anneau plein joue un passage du vidage, sur une horloge du test ; le test exige au plus un nouvel essai par commande. Un second essai garde un second fil et vérifie seulement qu'aucune commande n'est perdue. `FailedEntryRollbackTests` n'est pas traité.

## Suites

Travail constaté pendant le chantier et laissé hors de ses tâches, à reprendre dans un chantier à part :

- **Bornes `< 1024` de deux tests de mouvement** (note de T2.1, réserve de la vérification du 2026-12-21) : `CharacterMotion/ExternalMoveTests.cs` (`Assert.True(allocated < 1024, …)` sur 1 000 pas d'échelle) et `CharacterMotion/CharacterMotionWalkMeshTests.cs` (`Assert.True(allocated < 1024, …)` sur 992 pas avec deux crochets de pas). Leurs fenêtres s'ouvrent par `AllocationWindow.Start()` depuis T2.1, et `World.Update` n'alloue plus depuis T2.2. Suite à donner : mesurer ce qu'elles comptent, puis les passer à `Assert.Equal(0L, allocated)` si elles valent 0. Sinon, chercher l'allocation comme dans T2.2. Elles restent hors de la garde de T2.3, qui ne regarde que l'ouverture des fenêtres.
- `ScreenEffectService.StartFadeFrames`, surcharge du volet : 240 octets au premier appel après un GC (note de T1.2, O2 (b)).
- Tests instables sans rapport avec l'allocation (O7 (a)) : voir « Autres échecs vus pendant les mesures » et la note de T3.1.

## Hors périmètre

- Les tests de durée et les tests fonctionnels instables (O7).
- Une mesure en processus dédié de type BenchmarkDotNet.
- La réécriture d'`AllocationWindow` ou une nouvelle abstraction de mesure ; le remplacement des deux `StartWindow()` locaux (`DesktopFrameGpuAllocationTests.cs:163`, `DrawTransactionRearmGpuTests.cs:766`), déjà exacts.
- Les tests d'allocation de `MGUI.Tests` (sous-module, autres règles) : ils ont leur propre `AllocationWindow`.
