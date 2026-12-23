# Rétrodocumentation : inventaire des systèmes

- Date : 2026-12-22
- Commit exploré : `a9ee85c17`
- Objet : annexe de l'audit principal `retrodoc-audit.md`. Elle inventorie les systèmes de CasaEngine (runtime, éditeur, outillage), regroupés en 34 systèmes canoniques.
- Statut du regroupement : le regroupement en 34 systèmes (S01 à S34) est une proposition du coordinateur. Il est à approuver par l'auteur. Les systèmes et les fiches des rapports d'exploration ont été répartis selon cette proposition.

## Méthode et limites

Cet inventaire est consolidé à partir de huit explorations en lecture seule faites par des agents (rapports E1 à E7 et E10 ; E8 et E9 portent sur les documents et alimentent l'autre annexe). Rien n'a été exécuté : ni build, ni test, ni démo, ni script. Chaque fiche cite ses rapports sources (E1 à E10).

Une fiche décrit ce que l'exploration a lu, pas tout le code. Beaucoup de fichiers n'ont été vus que par leur nom, leur déclaration ou quelques lignes. Les réserves des rapports sont conservées telles quelles : « non vérifié », « à confirmer », « nom seul », « non lu ». Les candidats doublons et les soupçons d'imitation PSX ne sont pas des constats.

Les chemins sont relatifs à la racine du dépôt. Les rapports E4 donnaient des chemins relatifs à `CasaEngine/Framework/` et E5 des chemins relatifs à `CasaEngine.Editor/` : le préfixe a été rétabli.

Corrections vérifiées appliquées à cet inventaire :

- `CasaEngine.Editor.MonoGame.sln` contient 17 projets (E10 en annonçait 18).
- `Projects/` contient 23 sous-dossiers.
- `UI/` du runtime (`CasaEngine/Framework/UI/`) contient 48 fichiers `.cs`, dont 20 directs (E4 en avait compté 47, dont 19 directs).
- Le périmètre de E1 compte 346 fichiers `.cs` : Core 41, Engine 81, Framework 224, sans les 5 fichiers à la racine de `CasaEngine/` (la première version de E1 annonçait environ 224).

Les types « composants d'entité » sont ceux que les rapports ont relevés par recherche de dérivation. Les composants de dessin de `CasaEngine/Framework/Application/Components/` sont rangés dans le système qu'ils servent ; leur classe de base n'est pas vérifiée (E1).

## Tableau récapitulatif des 34 systèmes

| Id | Système | Projets ou dossiers principaux | Rapports |
|---|---|---|---|
| S01 | Application et boucle de jeu | `CasaEngine/Framework/Application/`, `Framework/Configuration/`, `Engine/Environment/`, `Engine/Plugins/`, `Core/Logging/` | E1, E7 |
| S02 | Monde, scène, entités et composants | `CasaEngine/Framework/Scene/`, `Framework/Gameplay/` | E1, E5, E7 |
| S03 | Caméras et vues | `Framework/Scene/Cameras/`, `Framework/Rendering/` (racine) | E1, E2, E7 |
| S04 | Entrées | `CasaEngine/Engine/Input/`, `Framework/Input/` | E1, E7 |
| S05 | Physique et collision | `Engine/Physics/`, `Framework/Physics/`, `Framework/Application/Components/Physics/` | E1, E7 |
| S06 | Déplacement du personnage | `Framework/Scene/CharacterMotion/` | E1, E7 |
| S07 | Scripts et coroutines | `Framework/Scripting/`, `CasaEngine.EditorServices/Scripting/`, `Scaffolding/`, `CasaEngine.Compiler/`, `CasaEngine.DotNetCompiler/` | E1, E5, E6, E7 |
| S08 | Sauvegardes de partie | `Framework/SaveGames/` | E1, E7 |
| S09 | Assets : catalogue, chargement, sérialisation | `Framework/Assets/`, `Core/Serialization/`, `CasaEngine.EditorServices/` (import, catalogue) | E1, E3, E5, E6, E7 |
| S10 | Pipeline de rendu 3D | `Framework/Rendering/`, `Rendering/Draw/`, `Rendering/PostProcess/`, `Rendering/Shadows/` | E1, E2, E7 |
| S11 | Environnement, ciel et lens flare | `Framework/Rendering/Environment/` | E1, E2, E7 |
| S12 | Matériaux et shaders | `Framework/Materials/`, `Rendering/Shaders/`, `CasaEngine.Shaders/`, `CasaEngine/Content/Shaders/` | E2, E5, E7 |
| S13 | Modèles 3D statiques et skinnés | `Framework/Rendering/Models/`, `Assets/Loaders/`, `CasaEngine.EditorServices/Import/` | E1, E2, E3, E5, E6, E7 |
| S14 | Animation squelettique | `Framework/Animations/`, `Framework/Assets/Animations/` | E3, E5, E7 |
| S15 | Sprites | `Framework/Assets/Sprites/`, `Rendering/Depth/`, `Rendering/Draw2D/` | E1, E2, E3, E5, E7 |
| S16 | Animation 2D | `Framework/Assets/Animations/` (`Animation2d*`) | E1, E3, E5, E7 |
| S17 | Cartes de tuiles | `Framework/Assets/TileMap/`, `CasaEngine.EditorServices/Tiled/` | E1, E2, E3, E5, E6, E7 |
| S18 | Couches de fond 2D et effets d'écran | `Rendering/ScrollingLayers/`, `CellularLayers/`, `EffectQuads/`, `ScreenEffects/`, `ScreenFeedback/`, `FrozenFrames/` | E1, E2, E7 |
| S19 | Particules | `CasaEngine/Framework/Particles/` | E1, E2, E5, E7 |
| S20 | Audio | `CasaEngine/Framework/Audio/` | E1, E3, E5, E7 |
| S21 | Vidéo MDEC | `CasaEngine/Framework/Video/` | E1, E2, E7 |
| S22 | Cutscenes | `CasaEngine/Framework/Cutscenes/` | E1, E4, E5, E6, E7 |
| S23 | Dialogue et polices bitmap | `Framework/Dialogue/`, `Assets/Fonts/`, `CasaEngine.Compiler/Dialogue/` | E3, E4, E6, E7 |
| S24 | Écrans d'UI | `CasaEngine/Framework/UI/`, `CasaEngine.AposShapes/` | E4, E5, E6, E7 |
| S25 | IA : navigation et steering | `Framework/AI/Navigation/`, `AI/Graphs/`, `AI/Pathfinding/` | E4, E7 |
| S26 | IA : décision et apprentissage | `Framework/AI/Messaging/`, `AI/StateMachines/`, `AI/Algorithms/` | E4 |
| S27 | Utilitaires du socle | `Core/Collections/`, `Core/Packing/`, `Core/Math/`, `Core/Design/`, `Core/Inspection/`, `Core/Randomization/`, `Core/Text/`, `Core/Time/`, `Engine/Geometry/`, `Engine/Primitives/`, `Framework/Common/`, `Framework/Debug/` | E1, E7 |
| S28 | Shell de l'éditeur | `CasaEngine.Editor/` (`GameEditor.cs`, menus, journal, préférences, dispositions, lanceur, historique) | E5, E7 |
| S29 | Édition du monde | `CasaEngine.Editor/Controls/`, `Runtime/`, `GizmoTool/` | E5, E6, E7 |
| S30 | Play dans l'éditeur | `CasaEngine.Editor/PlayMode/` | E5, E7 |
| S31 | Content Browser | `CasaEngine.Editor/ContentBrowser/`, `Controls/ContentBrowserPanel.cs` | E5, E7 |
| S32 | Pilotage à distance et automation | `CasaEngine.Editor/Remote/`, `Tools/CasaEngine.Editor.*`, `Tools/automation-smokes.sh` | E5, E6, E7 |
| S33 | Démos et projets d'exemple | `CasaEngine.Demos/`, `Projects/`, `CasaEngine.Launcher/` | E6, E7 |
| S34 | Outillage du dépôt | `Tools/check-docs.sh`, `Tools/migrate-sprite-collisions-to-keyframes.py` | E6 |

---

## S01 — Application et boucle de jeu

- **Périmètre** : `CasaEngine/Framework/Application/` (40 fichiers `.cs`, avec `Components/` et `Components/Physics/`), `CasaEngine/Framework/Configuration/` (4 fichiers), `CasaEngine/Engine/Environment/`, `CasaEngine/Engine/Plugins/`, `CasaEngine/Core/Logging/`. Autres types nommés : `EngineEnvironment` (statique, ligne 3), `ProjectSettings`, `VirtualResolutionSettings`, `VirtualResolutionMode`, `Constants`, `FileNameExtensions`, `GameSettings` (statique), `GraphicsSettings`, `DisplaySettings`, `DisplaySettingsPersistence`, `ILogger`, `FileLogger`, `DebugLogger`, `LogVerbosity` (noms seuls).
- **Types d'entrée** :
  - `CasaEngine/Framework/Application/CasaEngineGame.cs` — `CasaEngineGame` — sous-classe de `Game` MonoGame ; porte les composants de rendu, physique et audio ; expose `PreviewUpdate` et `EndUpdate` (lignes 29-41, 62-87).
  - `CasaEngine/Framework/Application/GameManager.cs` — `GameManager` — nom seul (ligne 19), corps non lu.
  - `CasaEngine/Framework/Application/GameplayExecutionPolicy.cs` — `GameplayExecutionPolicy`, `GameplayExecutionPolicies` — nom seul (lignes 3, 41).
  - `CasaEngine/Framework/Application/LoadTimeDiscard.cs` — `LoadTimeDiscard` — retire le temps de chargement du jeu (commentaire lignes 11-13).
  - `CasaEngine/Framework/Application/ComponentOrder.cs` — `ComponentUpdateOrder`, `ComponentDrawOrder` — enums, nom seul.
  - `CasaEngine/Framework/Application/EngineRuntimeContext.cs` — `EngineRuntimeContext` — nom seul.
  - `CasaEngine/Engine/Plugins/AssemblyManager.cs` — `AssemblyManager` — `Load(fileName)`, découverte de `IPlugin` ; chargeur injectable, l'éditeur utilise un chargeur « shadow-copy » déchargeable (lignes 9-13).
  - `CasaEngine/Engine/Plugins/ScriptAssemblyHost.cs` — `ScriptAssemblyHost` (sealed, ligne 15) — charge la DLL dans un `AssemblyLoadContext` collectible pour la recharger.
  - `CasaEngine/Engine/Plugins/IPlugin.cs` — `IPlugin` — interface, nom seul (ligne 3).
  - `CasaEngine/Core/Logging/Logs.cs` — `Logs` (statique, ligne 3) — API de journalisation, utilisée par exemple dans `AssemblyManager.cs:26` ; corps non lu.
- **Composants d'entité exposés** : aucun dans `Application/Components/` ; leur classe de base n'est pas vérifiée (E1). Ces composants de dessin sont rangés dans S15, S18, S13, S19, S11 et S20.
- **Outil d'éditeur associé** : rien relevé par l'exploration pour ce système (le journal de l'éditeur est dans S28).
- **Démos, samples et tests** : aucune démo propre relevée. Tests : `CasaEngine.Tests/Application/` (23 fichiers : cycle de jeu, chargement de monde, reprise, vues, composants), `CasaEngine.Tests/Configuration/` (7), `CasaEngine.Tests/Log/` (2) (d'après les noms de fichiers, E7).
- **Fonctionnalité partielle** : rien relevé par l'exploration.
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** :
  - `CasaEngine/Framework/Application/LoadTimeDiscard.cs:11-13` — « the time is dropped over two frames » : une durée exprimée en frames.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Engine/Plugins/AssemblyManager.cs` et `CasaEngine/Engine/Plugins/ScriptAssemblyHost.cs` : deux chemins de chargement de la DLL de script.
- **Limites de lecture** : `CasaEngineGame.cs` lu lignes 1-140 seulement. `AssemblyManager.cs` et `ScriptAssemblyHost.cs` lus lignes 1-40. `Core/Logging/`, `Framework/Configuration/` et `Engine/Environment/` : noms seuls. Corps de `EngineEnvironment` non lu. Classe de base de `GameManager` non vérifiée. Ordre des composants, politique d'exécution et temps de chargement : nommés, non lus.
- **Sources** : E1 (§1, §13, §17, §18), E7 (tests).

## S02 — Monde, scène, entités et composants

- **Périmètre** : `CasaEngine/Framework/Scene/` (95 fichiers : `World/`, `Spatial/Octree/`, `Solids/`, `Regions/`, `WalkMeshes/`, `Transform/`, `Entities/`, `Entities/Components/`, avec aussi `Cameras/` et `CharacterMotion/` dont la répartition n'est pas donnée), `CasaEngine/Framework/Gameplay/` (21 fichiers : modes de gameplay, objectifs, contrôleurs, bus d'événements). Autres types nommés : `IWorldSystem`, `WorldRuntimeSystems`, `SegmentTriggerSystem` (ligne 53), `SolidRegistry` (ligne 24), `EntityReference`, `ITransformableObject`, `GameplayMode` (abstrait), `GameplayObjective`, `CollectItemsObjective`, `SurviveTimerObjective`, `Controller : ObjectBase`, `PlayerController`, `AIController`, `Player`, `LocalPlayer`, `GameplayModeAsset`, `IGameplayEvent`, `ItemCollectedEvent` (readonly struct), `IGameplayEventListener`.
- **Types d'entrée** :
  - `CasaEngine/Framework/Scene/World/World.cs` — `World` (sealed, `ObjectBase`) — conteneur de scène : liste des entités, `IPhysicsWorld`, politique d'exécution (lu lignes 1-80).
  - `CasaEngine/Framework/Scene/World/OctreeWorldSpatialIndex.cs` — `OctreeWorldSpatialIndex` — enveloppe un `Octree<Entity>` : `Add`, `Remove`, `Clear`.
  - `CasaEngine/Framework/Scene/Spatial/Octree/Octree.cs` — `Octree<T>` — nom seul (ligne 11).
  - `CasaEngine/Framework/Scene/Regions/GroundRegionSystem.cs` — `GroundRegionSystem` — nom seul (ligne 13).
  - `CasaEngine/Framework/Scene/Entities/Entity.cs` — `Entity` — entité, conteneur de composants (ligne 42).
  - `CasaEngine/Framework/Scene/Entities/Components/EntityComponent.cs` — `EntityComponent` (abstrait, `ObjectBase`) — base des composants ; activation par `OnEnable`, `OnDisable`, `IsActiveInWorld` (lu lignes 1-120).
  - `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs` — `SceneComponent` (abstrait) — composant avec transform et boîte englobante, nom seul (ligne 17).
  - `CasaEngine/Framework/Scene/Entities/EntityPolicies.cs` — `Mobility`, `TickPolicy`, `SpatialPolicy`, `RenderDynamicPolicy` — enums de politique (lignes 3-22).
  - `CasaEngine/Framework/Gameplay/GameplayModeRunner.cs` — `GameplayModeRunner` — pilote un `GameplayMode` (Start, Update, Pause) et fait évoluer `GameplayState` et `GameplayPhase` (lu lignes 5-55).
  - `CasaEngine/Framework/Gameplay/GameplayEventBus.cs` — `GameplayEventBus` — bus d'événements de gameplay, nom seul (ligne 3).
- **Composants d'entité exposés** :
  - Propres à ce système : `TransformComponent` (`TransformComponent.cs:18`), `UnresolvedComponent` (`UnresolvedComponent.cs:12`), `PlayerStartComponent`, `ChildActorComponent` (tous `SceneComponent`) ; `ArrowComponent` (base non vérifiée).
  - Répartition des autres dérivés relevés par E1 : caméras dans S03, physique et collision dans S05, personnage dans S06, modèles dans S13, sprites dans S15 et S16, tuiles dans S17, particules dans S19, audio dans S20, vidéo dans S21, cutscenes dans S22.
- **Outil d'éditeur associé** (E5, fiche « Entity asset ») :
  - Panneau : `Controls/EntityAssetEditorPanel.cs` (`EntityAssetEditorPanel`) et `Controls/EntityAssetHierarchyPanel.cs` (`EntityAssetHierarchyPanel`), sous `CasaEngine.Editor/`.
  - Ouverture : `TryOpenEntityAsset` (`CasaEngine.Editor/GameEditor.cs` ligne 6400, route ligne 5405).
  - Commandes distantes : `entity_asset.create`, `entity_asset.get`, `entity_asset.save`, `entity_asset.set_property`, `entity_asset.add_component`, `entity_asset.remove_component`.
  - Sauvegarde : `SaveDirtyEntityAssetEditors` (appelé par `SaveCurrentProject`). Partiel : non vérifié. Undo/redo et raccourcis : non relevés.
- **Démos, samples et tests** : démos `HelloWorldDemo`, `MovingAnEntityDemo`, `SceneManagementDemo`, `EditorWorldDemo` ; presque tous les projets de `Projects/` portent des mondes `.world` (voir S33). Tests : `CasaEngine.Tests/Scene/` (43 fichiers : entités, sprites, modèles, `DemoWorldTests.cs`), `CasaEngine.Tests/Gameplay/` (3) (E7).
- **Fonctionnalité partielle** :
  - `CasaEngine/Framework/Scene/World/World.cs:617` — `//TODO : check if we have to do it only once just here`.
  - `CasaEngine/Framework/Scene/Spatial/Octree/OctreeNode.cs:292` — `//TODO : check if IsVisible is true`.
  - `CasaEngine/Framework/Scene/Entities/Components/EntityComponent.cs:56` — `[Obsolete("Override OnEnable and OnDisable instead ...")]` sur `OnEnabledValueChange`.
  - `CasaEngine/Framework/Scene/Entities/Entity.cs:284` — `[Obsolete("Use PolicySourceMode and TickPolicy instead of UpdatesEnabled.")]`.
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** : aucun relevé. E1 note que `OctreeWorldSpatialIndex` est une enveloppe de `Octree`, pas un doublon.
- **Limites de lecture** : `World.cs` lu lignes 1-80, `EntityComponent.cs` lignes 1-120, `GameplayModeRunner.cs` lignes 1-60 ; le reste est en noms seuls. Les panneaux de l'éditeur n'ont pas été lus au-delà des libellés et des routes.
- **Sources** : E1 (§2, §3, §7, §8), E5 (fiche 20), E7.

## S03 — Caméras et vues

- **Périmètre** : `CasaEngine/Framework/Scene/Cameras/`, composants de caméra de `Scene/Entities/Components/`, et la partie « vues » de `CasaEngine/Framework/Rendering/` (racine, 63 fichiers `.cs` en tout). Autres types nommés : `CameraTrackComponent`, `TexturePresenter`, `ViewBackgroundRendererComponent`, `IViewPresenter`, `RenderTargetSurface`, `RenderTargetHost`, `BackBufferHost`, `BackBufferSurface`, `SplitScreenLayout`, `VirtualResolutionLayout` (noms ou signatures seulement).
- **Types d'entrée** :
  - `CasaEngine/Framework/Scene/Cameras/CameraTrackAsset.cs` — `CameraTrackAsset` — asset de trajectoire de caméra (ligne 72), corps non lu.
  - `CasaEngine/Framework/Scene/Cameras/ViewportCameraNavigation.cs` — `ViewportCameraNavigation` — navigation de viewport d'éditeur (ligne 153), nom seul.
  - `CasaEngine/Framework/Rendering/RenderView.cs` — `RenderView` — « combination of world, camera and output surface » ; `UpdateMode`, `ResolutionScale`.
  - `CasaEngine/Framework/Rendering/ViewManager.cs` — `ViewManager` — liste des vues, `ApplyBackBufferLayout`, événements `ViewAdded` et `ViewResized`.
  - `CasaEngine/Framework/Rendering/RenderTargetPool.cs` — `RenderTargetPool` — pool de `RenderTarget2D` par (largeur, hauteur, format, profondeur).
  - `CasaEngine/Framework/Rendering/VirtualResolutionPresenter.cs` — `VirtualResolutionPresenter : IViewPresenter` — affiche une vue de taille virtuelle (ADR-0087).
  - `CasaEngine/Framework/Rendering/BackBufferPresenter.cs` — `BackBufferPresenter : IViewPresenter` — présente une texture dans une zone du back buffer.
  - `CasaEngine/Framework/Rendering/DebugOverlay.cs` — `DebugOverlay` — FPS et timings Update/Draw sur un historique de 10 s.
  - `CasaEngine/Framework/Rendering/PixelPerfectDiagnostics.cs` — `PixelPerfectDiagnostics` — évalue le contrat « pixel perfect » d'une vue (`PixelPerfectDegradation`).
  - `CasaEngine/Framework/Rendering/DefaultViewPipeline.cs` — `DefaultViewPipeline : IViewRenderPipeline` — pipeline de vue standard, compose l'UI via `IUICompositionService`.
- **Composants d'entité exposés** : `CameraComponent` (abstrait, `SceneComponent`, ligne 14) ; `CameraTrackComponent`, `Follow2dCameraComponent`, `OrbitCameraComponent` (`EntityComponent`) ; `Camera2dComponent` et `PerspectiveCameraComponent` (base non vérifiée). `ViewBackgroundRendererComponent : DrawableGameComponent` est un composant MonoGame, pas un composant d'entité du moteur (à confirmer).
- **Outil d'éditeur associé** : rien relevé par l'exploration comme propre à ce système (le pilotage de caméra du viewport est dans S29).
- **Démos, samples et tests** : démos `SplitScreenDemo`, `RenderToTextureDemo`, `WorldResumeDemo`, `ViewManagerSandbox`, `HelloWorldDemo` (caméra orbitale). Projets : `PerspectiveCameraSample` (`PerspectiveCameraComponent`, décalage d'image), `BufferedResolutionSample` (résolutions virtuelles par monde), `VideoCameraTrackSample` (caméra pilotée par une piste). Tests : pas de dossier dédié ; `CasaEngine.Tests/Application/` couvre aussi les vues (E7).
- **Fonctionnalité partielle** :
  - `CasaEngine/Framework/Rendering/BackBufferPresenter.cs:43-46` — branche `if (PresentMode == PresentMode.Fit && dest != _destinationRect) { // Handled below; ... }` au corps vide (remplissage de letterbox annoncé en commentaire).
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Framework/Rendering/BackBufferPresenter.cs`, `CasaEngine/Framework/Rendering/TexturePresenter.cs` et `CasaEngine/Framework/Rendering/VirtualResolutionPresenter.cs` : trois implémentations de `IViewPresenter`.
- **Limites de lecture** : `CameraTrackComponent.cs` non lu. Dans `Rendering/` racine, `ColorSpace`, `GraphicsStateGuard`, `GraphicsStateSnapshot`, `RenderTargetSurface`, `RenderTargetHost`, `BackBufferHost`, `BackBufferSurface`, `DefaultUICompositionService`, `SplitScreenLayout`, `VirtualResolutionLayout` non ouverts ou lus par signature. E2 note qu'il n'y a pas de type « caméra » dans son périmètre en dehors de `Camera2dComponent` (référence).
- **Sources** : E1 (§3, §4), E2 (§2), E7.

## S04 — Entrées

- **Périmètre** : `CasaEngine/Engine/Input/` (avec `Providers/` et `Sequences/`), `CasaEngine/Framework/Input/` (18 fichiers `.cs`).
- **Types d'entrée** :
  - `CasaEngine/Framework/Input/InputRouter.cs` — `InputRouter` — route l'entrée vers une `RenderView` et un `PlayerIndex`, arbitre la capture UI (lu lignes 21-41).
  - `CasaEngine/Framework/Input/InputMappingManager.cs` — `InputMappingManager` — liste de mappings nommés, `Update(keyboard, mouse, gamepad)` (lu lignes 5-51).
  - `CasaEngine/Framework/Input/InputMapping.cs` — `InputMapping` — nom seul (ligne 8).
  - `CasaEngine/Framework/Input/ButtonsMapping.cs` — `ButtonsMapping` — nom seul (ligne 6).
  - `CasaEngine/Framework/Input/PlayerInput.cs` — `PlayerInput` — nom seul (ligne 19).
  - `CasaEngine/Engine/Input/KeyboardManager.cs`, `MouseManager.cs`, `GamePadManager.cs` — `KeyboardManager`, `MouseManager`, `GamePadManager` — managers de périphériques, nom seul.
  - `CasaEngine/Engine/Input/Providers/KeyboardStateProvider.cs`, `MouseStateProvider.cs`, `GamePadStateProvider.cs` — implémentations des interfaces `I*StateProvider`, nom seul.
  - `CasaEngine/Engine/Input/Sequences/ButtonMapper.cs` — `ButtonMapper` (struct) — champs `Name`, `Buttons`, `Key`, `AltKey` (lu lignes 5-10).
  - `CasaEngine/Framework/Input/MonoGameWindowInputSource.cs` — `MonoGameWindowInputSource` — source d'entrée fenêtre, nom seul.
  - `CasaEngine/Framework/Input/Win32WindowInputSource.cs` — `Win32WindowInputSource` — source d'entrée fenêtre, nom seul.
- **Composants d'entité exposés** : `InputComponent` (`CasaEngine/Framework/Input/InputComponent.cs:10`), base non vérifiée.
- **Outil d'éditeur associé** : rien relevé par l'exploration.
- **Démos, samples et tests** : démo `PlayerInputDemo` (`PlayerController`, `PlayerInput`, `LocalPlayer`). Projets : `PixelUiSample` (mapping de boutons, `.buttonsMapping`), `VideoSample`, `VideoAudioSample`, `VideoSpriteSample` (`.buttonsMapping`). Tests : `CasaEngine.Tests/Input/` (10 fichiers) (E7).
- **Fonctionnalité partielle** : rien relevé par l'exploration.
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Engine/Input/Sequences/ButtonMapper.cs`, `CasaEngine/Framework/Input/ButtonsMapping.cs` et `CasaEngine/Framework/Input/InputMapping.cs` : trois types de mapping de boutons.
  - `CasaEngine/Framework/Input/MonoGameWindowInputSource.cs` et `CasaEngine/Framework/Input/Win32WindowInputSource.cs` : deux sources d'entrée fenêtre, contenu non lu.
- **Limites de lecture** : `InputRouter.cs` et `InputMappingManager.cs` lus lignes 1-60. `Engine/Input/` : `ButtonMapper.cs` seul lu. Les deux sources d'entrée fenêtre et les trois mappings : contenu non lu.
- **Sources** : E1 (§9), E7.

## S05 — Physique et collision

- **Périmètre** : trois couches lues partiellement : moteur (`CasaEngine/Engine/Physics/` : champs de collision sur maillage et sur grille de hauteur, profils de collision, `PhysicsBody`), backend (`CasaEngine/Framework/Physics/` et `Framework/Physics/Bepu/`, bepuphysics2), composants (`CasaEngine/Framework/Application/Components/Physics/`). `Framework/Physics/` compte 15 fichiers `.cs`. Autres types nommés : `CollisionProfileTable` (ligne 165), `CollisionResponse` (enum, ligne 8), `PhysicsQueryShape` (sealed, ligne 7), structs `Collision`, `HitResult`, `ContactPoint`.
- **Types d'entrée** :
  - `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs` — `BepuPhysicsEngine` (sealed, ligne 20) — moteur bepu ; sweeps lus (lignes 405-413).
  - `CasaEngine/Framework/Physics/Bepu/BepuBodyBackend.cs` — `BepuBodyBackend` — nom seul (ligne 26).
  - `CasaEngine/Framework/Physics/Bepu/BepuShapeCache.cs` — `BepuShapeCache` — nom seul.
  - `CasaEngine/Framework/Application/Components/Physics/IPhysicsWorld.cs` — `IPhysicsWorld` — interface du monde physique (ligne 10), nom seul.
  - `CasaEngine/Framework/Application/Components/Physics/PhysicsWorld.cs` — `PhysicsWorld` (sealed, ligne 11) — nom seul.
  - `CasaEngine/Framework/Application/Components/Physics/PhysicsDebugDrawComponent.cs` — `PhysicsDebugDrawComponent` — implémente `IPhysicsDebugDrawer`, dessine via `Line3dRendererComponent` (lu lignes 7-46).
  - `CasaEngine/Engine/Physics/PhysicsBody.cs` — `PhysicsBody` (sealed, ligne 5), `IPhysicsBodyBackend` (ligne 70) — nom seul.
  - `CasaEngine/Engine/Physics/TriangleMeshCollisionField.cs` — `TriangleMeshCollisionField` (partial, ligne 21) — nom seul.
  - `CasaEngine/Engine/Physics/CollisionTriangleMesh.cs` — `CollisionTriangleMesh` (ligne 28) — nom seul.
  - `CasaEngine/Engine/Physics/HeightGridCollisionField.cs` — `HeightGridCollisionField` (ligne 21) — nom seul.
- **Composants d'entité exposés** : `PhysicsBaseComponent` (abstrait, `SceneComponent`, `PhysicsBaseComponent.cs:10`), `CollisionComponent` (`CollisionComponent.cs:13`, dérive de `PhysicsBaseComponent`), `CollisionMeshComponent` (`CollisionMeshComponent.cs:31`) et `SolidCylinderComponent` (dérivés de `EntityComponent`), tous dans `CasaEngine/Framework/Scene/Entities/Components/`.
- **Outil d'éditeur associé** : rien relevé par l'exploration comme propre à ce système (l'éditeur de composant `PhysicsComponentEditor.cs` est cité dans S29 ; les importeurs de maillage de collision sont dans « Éléments non rattachés »).
- **Démos, samples et tests** : démos `Collision3dBasicDemo`, `Collision2dBasicDemo`, `TopDownElevationDemo`, `TriangleCollisionFieldDemo`. Projets : `WalkMeshSample` et `CasaEngine.WalkMeshSample` (maillage de marche sur deux niveaux, `.collisionMesh`). Tests : `CasaEngine.Tests/Physics/` (54 fichiers : collisions, corps, cycle de vie), `CasaEngine.Tests/EditorServices/Physics/` (3) (E7).
- **Fonctionnalité partielle** :
  - `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs:417` — `throw new NotImplementedException();` dans `NearBodyWorldRayCast`.
  - `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs:422` — `throw new NotImplementedException();` dans `WorldRayCast`.
  - `CasaEngine/Framework/Application/Components/Physics/PhysicsDebugDrawComponent.cs:20` — `throw new NotImplementedException();` dans `Draw3dText`.
  - `CasaEngine/Framework/Application/Components/Physics/PhysicsDebugDrawComponent.cs:50` — `throw new NotImplementedException();` dans `ReportErrorWarning`.
  - `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs:204` — `//TODO bug : use localMatrix + Actor matrix to calculated the right position...`.
  - E1 écrit que ces `NotImplementedException` correspondent à des méthodes d'interface non implémentées.
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration. Relevé ensuite par la relecture indépendante et vérifié par le coordinateur : `CasaEngine/Engine/Physics/SimulationSpacePolicy.cs:169` — « The original engine keeps its positions in 16.16 and truncates only at render time, in its own Y-down space » (doc de `SnapRenderPosition`) : l'arrondi de la position de rendu reproduit celui d'un moteur d'origine en virgule fixe ; le reste du fichier n'a pas été lu. Faux positifs du motif `decomp` relevés par E10 : `CasaEngine/Framework/Physics/Bepu/BepuConversions.cs` (« needs Matrix.Decompose ») et `PhysicsBaseComponent.cs` (`WorldTransform.Decompose`).
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Engine/Physics/PhysicsBody.cs` et `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs` : deux types de corps physique ; contenu de `PhysicsBody` non lu.
- **Limites de lecture** : `Engine/Physics/` : noms seuls. `BepuPhysicsEngine.cs` lu lignes 405-430 seulement. Sens exact de `PhysicsBody` face à `PhysicsBaseComponent`, et de `TriangleMeshCollisionField` face au backend Bepu : non vérifié. Appelants éventuels des méthodes qui lèvent `NotImplementedException` : non recherchés.
- **Sources** : E1 (§3, §10), E6 (cité pour le périmètre des importeurs), E7.

## S06 — Déplacement du personnage

- **Périmètre** : `CasaEngine/Framework/Scene/CharacterMotion/` (interfaces et système de mouvement commandé, sauts, échelles ; corps non lu, seuls les noms sont confirmés) et les composants `CharacterController*` de `Scene/Entities/Components/`.
- **Types d'entrée** :
  - `CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs` — `CharacterMotionSystem` — nom seul (ligne 11).
  - `CasaEngine/Framework/Scene/CharacterMotion/ICharacterMotionService.cs` — `ICharacterMotionService` — nom seul.
  - `CasaEngine/Framework/Scene/CharacterMotion/JumpMove.cs` — `JumpMove` — nom seul.
  - `CasaEngine/Framework/Scene/CharacterMotion/LadderMove.cs` — `LadderMove` — nom seul.
  - `CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionCommand.cs` — `CharacterMotionCommand` (struct) — nom seul.
  - `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs` — `CharacterControllerComponent` (ligne 13) — composant ; contenu non lu hors ligne 1011.
  - `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerAnimationBridgeComponent.cs` — `CharacterControllerAnimationBridgeComponent` — nom seul.
  - `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerMoveToDriverComponent.cs` — `CharacterControllerMoveToDriverComponent` — nom seul.
  - `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerRagdollBridgeComponent.cs` — `CharacterControllerRagdollBridgeComponent` — nom seul.
  - `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerRootMotionBridgeComponent.cs` — `CharacterControllerRootMotionBridgeComponent` — nom seul.
- **Composants d'entité exposés** : `CharacterControllerComponent` et ses quatre composants de pont ou de pilote ci-dessus (tous dérivés de `EntityComponent`). Les composants `CharacterControllerNavigationDriverComponent` et `CharacterControllerSteeringBridgeComponent` sont dans S25.
- **Outil d'éditeur associé** : rien relevé par l'exploration.
- **Démos, samples et tests** : démos `TriangleCollisionFieldDemo` (`CharacterControllerComponent`, `CharacterControllerSettings`), `PlayerInputDemo`, `CutsceneMoveToDemo`, `CutsceneNavigateToDemo`. Projets : `WalkMeshSample` (personnages pilotés). Tests : `CasaEngine.Tests/CharacterMotion/` (6 fichiers) (E7).
- **Fonctionnalité partielle** : rien relevé par l'exploration.
- **Mentions PSX ou décompilation établies** :
  - `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs:1011` — « (decompiled EntityManager.SetEntityDimensions, ... » : référence à un code décompilé d'un moteur tiers ; source de la décompilation non identifiée (E1). Les lignes 1012-1013 du même commentaire décrivent la boîte d'origine « in 16.16 fixed point » (vérifié par le coordinateur).
  - `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerSettings.cs:121` — « a script-driven body stepping by one fixed-point unit » : le réglage existe pour un corps qui avance d'une unité de virgule fixe (relevé par la relecture, vérifié par le coordinateur). E10 compte 2 lignes du motif `decomp` dans ce fichier.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs` et `CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs` : semblent tous deux piloter le déplacement d'un personnage ; non lu au-delà des déclarations.
- **Limites de lecture** : corps de `CharacterControllerComponent` et de `CharacterMotionSystem` non lus (se recouvrent-ils réellement ? non vérifié). Ce qu'est l'« EntityManager » décompilé de la ligne 1011 : non identifié.
- **Sources** : E1 (§3, §5, transversal), E7, E10.

## S07 — Scripts et coroutines

- **Périmètre** : `CasaEngine/Framework/Scripting/` (15 fichiers `.cs`, avec `Coroutines/`) ; `CasaEngine.EditorServices/Scripting/` et `CasaEngine.EditorServices/Scaffolding/` ; `CasaEngine.Compiler/` (interfaces et résultats de script dynamique) ; `CasaEngine.DotNetCompiler/`. Le chargement de la DLL de gameplay (`AssemblyManager`, `ScriptAssemblyHost`) est décrit dans S01. Autres types nommés : `WaitForSeconds`, `WaitForSecondsRealtime`, `WaitUntil`, `WaitWhile`, `CoroutineHandle` (struct), `ICoroutineManager`, `IDynamicScriptParameter`, `ExecutionResult`, `EvaluationResult`, `DynamicScriptCompilationError`, `CodeTemplate`, `ClassCodeTemplate`, `MethodBodyCodeTemplate`, `DotNetDynamicScriptParameter`.
- **Types d'entrée** :
  - `CasaEngine/Framework/Scripting/Coroutines/CoroutineManager.cs` — `CoroutineManager` — exécute des `IEnumerator` dans des slots réutilisables ; `StartCoroutine`, `StopCoroutine`, file de démarrage (lu lignes 1-90).
  - `CasaEngine/Framework/Scripting/Coroutines/WaitForFrames.cs` — `WaitForFrames` — décompte de frames, un décrément par appel à `IsCompleted` (lu lignes 3-20).
  - `CasaEngine/Framework/Scripting/GameplayProxy.cs` — `GameplayProxy` (abstrait, ligne 7) — nom seul ; base non vérifiée.
  - `CasaEngine/Framework/Scripting/ScriptArcBallCamera.cs` — `ScriptArcBallCamera` (ligne 31) — nom seul.
  - `CasaEngine.EditorServices/Scripting/EditorScriptBuildService.cs` — `EditorScriptBuildService` — `Build` lance `dotnet build "<csproj>" -c Debug -o <dossier horodaté>` hors processus, délai de 180 s, relève les erreurs MSBuild (lignes 38-41, 94-96).
  - `CasaEngine.EditorServices/Scripting/EditorScriptReloadCoordinator.cs` — `EditorScriptReloadCoordinator` — appelle `EditorScriptBuildService.Build` (ligne 132) et copie DLL et PDB vers un chemin canonique (lignes 158-163).
  - `CasaEngine.EditorServices/Scaffolding/EditorGameplayProjectScaffolder.cs` — `EditorGameplayProjectScaffolder` — écrit un `.csproj`, `.gitignore`, `GamePlugin.cs`, `Scripts/SampleProxy.cs`, un `.sln` et `CasaEngine.EnginePath.props` (lignes 26-76, 110).
  - `CasaEngine.Compiler/IDynamicScriptController.cs` — `IDynamicScriptController<T, C>` — interface de contrôleur de script (`Evaluate`, `Execute`, `CreateInstance`).
  - `CasaEngine.DotNetCompiler/DotNetDynamicScriptController.cs` — `DotNetDynamicScriptController` (abstrait) — compile en mémoire avec Roslyn (`compilation.Emit`), charge avec `Assembly.Load(bytes)`, exécute par réflexion.
  - `CasaEngine.DotNetCompiler/CSharp/CSharpDynamicScriptController.cs` — `CSharpDynamicScriptController` — sous-classe concrète qui prend un `CodeTemplate`.
- **Composants d'entité exposés** : aucun relevé dans `Scripting/`.
- **Outil d'éditeur associé** (E5, fiche « Éditeur de script (Build Scripts) ») : entrée de menu `File > Build Scripts` (`CasaEngine.Editor/GameEditor.cs` ligne 633) qui appelle `RebuildScriptsNow`. Le hot reload des shaders est dans `CasaEngine.Editor/Runtime/EditorShaderSourceHotReloadService.cs` (non lu). Undo/redo, raccourcis : non relevés.
- **Démos, samples et tests** : démo `CoroutineDemo`. Projets : `CasaEngine.PerspectiveCameraSample` (`PictureOffsetKeys`, `GameplayProxy`), `CasaEngine.RPGDemo`, `CasaEngine.WalkMeshSample` (`WalkMeshSampleScript`), `SandBoxGame`. Tests : `CasaEngine.Tests/Scripting/` (17 fichiers, dont `Coroutines/` 4) (E7).
- **Fonctionnalité partielle** : rien relevé par l'exploration. E6 note que `YarnDialogueCompiler.CompileString` attrape toute exception (voir S23).
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** :
  - `CasaEngine/Framework/Scripting/Coroutines/WaitForFrames.cs:3-20` — `WaitForFrames(int frameCount)` ; décrément de `_remainingFrames` à chaque appel de `IsCompleted`. E1 : « l'usage de temps le plus explicite trouvé ». Le commentaire de `CoroutineManager.cs:33-34` indique que les instructions sont vérifiées une fois par update.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine.EditorServices/Scripting/EditorScriptBuildService.cs` (compile hors processus avec `dotnet build`) et `CasaEngine.DotNetCompiler/DotNetDynamicScriptController.cs` (compile en mémoire avec Roslyn) : les deux compilent du C#, l'un produit une DLL de gameplay, l'autre un assembly de script dynamique. Appelants de `CSharpDynamicScriptController` non trouvés dans le périmètre.
- **Limites de lecture** : `CoroutineManager.cs` lu lignes 1-90. `CodeTemplate.cs`, `ClassCodeTemplate.cs`, `MethodBodyCodeTemplate.cs`, `CSharp/*`, `DotNetCallArguments.cs`, `ParameterDefinition*.cs` non lus. Appelants de production du compilateur en mémoire : non trouvés. `GameplayProxy` dérive-t-il d'une base ? non vérifié.
- **Sources** : E1 (§6), E5 (fiche 28), E6 (§1, §2, §3), E7.

## S08 — Sauvegardes de partie

- **Périmètre** : `CasaEngine/Framework/SaveGames/` (14 fichiers `.cs`). `SaveGameService` gère des slots nommés dans un dossier utilisateur, un fichier `.sav` par slot ; taille maximale d'un slot 1 Mio (`SaveGameService.cs:64`) ; format JSON ou binaire, enveloppé avec un CRC32 ; les erreurs de fichier sont renvoyées en résultat et journalisées.
- **Types d'entrée** :
  - `CasaEngine/Framework/SaveGames/SaveGameService.cs` — `SaveGameService` (sealed, ligne 36) — API de sauvegarde et de chargement par slot (lu lignes 1-70).
  - `CasaEngine/Framework/SaveGames/SaveGameArchive.cs` — `SaveGameArchive` (abstrait, ligne 61) — nom seul.
  - `CasaEngine/Framework/SaveGames/JsonSaveGameArchive.cs` — `JsonSaveGameArchive` (ligne 39) — nom seul.
  - `CasaEngine/Framework/SaveGames/BinarySaveGameArchive.cs` — `BinarySaveGameArchive` (ligne 34) — nom seul.
  - `CasaEngine/Framework/SaveGames/SaveGameEnvelope.cs` — `SaveGameEnvelope` (ligne 79) — nom seul.
  - `CasaEngine/Framework/SaveGames/SaveGameFileStorage.cs` — `SaveGameFileStorage` (ligne 46) — nom seul.
  - `CasaEngine/Framework/SaveGames/ISaveGameData.cs` — `ISaveGameData` (ligne 25) — nom seul ; la doc de `SaveGameService` mentionne `ISaveGameData.Serialize`.
  - `CasaEngine/Framework/SaveGames/Crc32.cs` — `Crc32` (statique) — nom seul.
- **Composants d'entité exposés** : aucun.
- **Outil d'éditeur associé** : rien relevé par l'exploration.
- **Démos, samples et tests** : démo `SaveGameDemo` (`CubeSave`, sauvegarde sur disque). Tests : `CasaEngine.Tests/SaveGames/` (7 fichiers) (E7).
- **Fonctionnalité partielle** : rien relevé par l'exploration.
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Framework/SaveGames/JsonSaveGameArchive.cs` et `CasaEngine/Core/Serialization/JsonHelper.cs` : deux aides JSON, contenu d'archive non lu.
  - `CasaEngine/Core/Serialization/ISerializable.cs` et `CasaEngine/Framework/SaveGames/ISaveGameData.cs` : deux interfaces de sérialisation.
- **Limites de lecture** : `SaveGameService.cs` lu lignes 1-70 ; les autres types sont en noms seuls. Contenu de `JsonSaveGameArchive` et de `JsonHelper` : doublon ou complémentaires ? non vérifié.
- **Sources** : E1 (§11), E7.

## S09 — Assets : catalogue, chargement, sérialisation

- **Périmètre** : `CasaEngine/Framework/Assets/` (96 fichiers `.cs` : `Animations/` 25, `Fonts/` 2, `Loaders/` 25, `Sprites/` 6, `Textures/` 1, `TileMap/` 26, 11 directs), `CasaEngine/Core/Serialization/` (4 fichiers), et dans `CasaEngine.EditorServices/` (144 fichiers `.cs`, 25 ouverts) l'import (`EditorAssetImportService`) et le catalogue (`EditorAssetCatalogService`). Extensions vues : `.png .jpg .jpeg .gif .bmp .tga` (`Texture2DLoader.cs:8`), `.dds` (`TextureCubeLoader.cs:26`) ; les autres extensions passent par `Constants.FileNameExtensions.*` dont les valeurs sont définies hors périmètre : non vérifié. Les loaders enregistrés (`AssetLoaderRegistry.cs`, lignes 30-67) couvrent notamment `AnimationClipLoader`, `AudioMixerAssetLoader`, `CameraTrackAssetLoader`, `CollisionTriangleMeshLoader`, `CutsceneAssetLoader`, `DialogueAssetLoader`, `EnvironmentAssetLoader`, `MaterialAssetLoader`, `ParticleEffectAssetLoader`, `RetargetProfileLoader`, `SkeletonDefinitionLoader`, `SoundAssetLoader`. Autres types nommés : `AssetInfo`, `AssetLoader<T>`, `IAssetLoader`, `SerializedPropertyAttribute`, `ISerializable`, `MipmapChain`, `LegacyMaterialImportProfile`, `StaticModelImportResult`, `EditorAssetJsonSerializer`, `EditorAssetWriterService`.
- **Types d'entrée** :
  - `CasaEngine/Framework/Assets/AssetCatalog.cs` — `AssetCatalog` — charge `asset_infos` d'un fichier JSON (`Utf8JsonReader`, commentaires ignorés), indexe par Guid, nom et nom de fichier.
  - `CasaEngine/Framework/Assets/AssetContentManager.cs` — `AssetContentManager` — une instance partagée par Guid, baux, `Acquire<T>`, `LoadCopy<T>`, `CollectUnreferenced`, `LoadFromFile<T>`.
  - `CasaEngine/Framework/Assets/AssetLoaderRegistry.cs` — `AssetLoaderRegistry.RegisterLoaders` — associe chaque type d'asset à son loader.
  - `CasaEngine/Framework/Assets/AssetHandle.cs` — `AssetHandle<T>` — poignée disposable qui rend le comptage.
  - `CasaEngine/Framework/Assets/ElementFactory.cs` — `ElementFactory.LoadComponent<T>` (ligne 315, contrainte `where T : EntityComponent`) — instancie les composants depuis du JSON ; corps non lu.
  - `CasaEngine/Core/Serialization/JsonHelper.cs` — `JsonHelper` (statique) — extensions de lecture `JToken` (`GetString`, `GetGuid`, `GetSingle`, `GetRectangle`) (lu lignes 9-30).
  - `CasaEngine/Core/Serialization/SerializedProperties.cs` — `SerializedProperties` (statique, ligne 27), `SerializedPropertyMember` (ligne 10) — propriétés `[SerializedProperty]` par réflexion, cache `ConditionalWeakTable` ; ADR-0118 cité dans la doc.
  - `CasaEngine/Framework/Assets/Loaders/Texture2DLoader.cs` — `Texture2DLoader` — images 2D.
  - `CasaEngine.EditorServices/EditorAssetImportService.cs` — `EditorAssetImportService` — importe un fichier source, appelle le convertisseur Assimp, copie les textures, écrit `.anim2d`, `.sprite`, `.material`, tilesets et tilemaps (détail non vérifié).
  - `CasaEngine.EditorServices/EditorAssetCatalogService.cs` — `EditorAssetCatalogService` — écrit et lit `AssetInfos.json` à la racine du projet (ligne 80).
- **Composants d'entité exposés** : aucun vu dans le périmètre.
- **Outil d'éditeur associé** (E5, fiche « Texture ») :
  - Panneau : « Texture » ; classes `Controls/TextureAssetDocumentPanel.cs`, `Controls/TexturePreviewWorld.cs`, `Runtime/EditorTexturePreviewComponent.cs`.
  - Extension : `.texture`, ouverture par `TryOpenTextureAsset` (`CasaEngine.Editor/GameEditor.cs` ligne 5792, route ligne 5413).
  - Undo/redo : oui (options `--document-undo-smoke`, `--set-texture-sampler`). Sauvegarde : `SaveDirtyTextureDocuments`. Raccourcis : aucun vu. Partiel : aucun vu.
- **Démos, samples et tests** : démos `EnvironmentShowcaseDemo` (`TextureCube`), `StaticShadowValidationDemo` (`Texture2DLoader`). Projets : tous les projets de données portent un `AssetInfos.json` (E7), dont `EmptyProject` et `SampleProject`. Tests : `CasaEngine.Tests/Assets/` (9 fichiers : chargement d'assets, mipmaps, effets, sprites), `CasaEngine.Tests/Serialization/` (1) (E7).
- **Fonctionnalité partielle** :
  - `CasaEngine/Framework/Assets/AssetContentManager.cs:69-73` — `InvalidOperationException` pour `Entity`, par conception.
  - `CasaEngine/Framework/Assets/Loaders/TextureCubeLoader.cs:44` — `NotSupportedException` « DDS cubemap ... must be square » ; lignes 49, 125, 207, 221 : mipmaps, six faces, FourCC non supportés.
  - `CasaEngine/Framework/Assets/Loaders/CursorLoader.cs:33` — chargeur `.cur` de classe `internal`, enregistrement commenté dans `AssetLoaderRegistry.cs:40` : présent mais non enregistré.
  - `CasaEngine/Core/Serialization/SerializedProperties.cs` — `InvalidOperationException` pour propriété non supportée (doc lignes 19-20).
  - E6 : aucun `NotImplementedException`, `TODO`, `FIXME` ni `XXX` trouvé dans `CasaEngine.EditorServices/`.
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration pour ce système.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Framework/Assets/AssetCatalog.cs` (`System.Text.Json`) et les sérialiseurs Newtonsoft des assets : deux bibliothèques JSON.
  - `CasaEngine/Framework/Assets/Loaders/Texture2DLoader.cs` et `AssetLoader<Texture>` (`AssetLoaderRegistry.cs:48`) : deux chemins pour une texture.
  - `CasaEngine.EditorServices/EditorAssetImportService.cs` lignes 948-956 (`File.WriteAllBytes`) et 960, 1003 (`File.Copy`) : deux chemins d'écriture de textures selon `avoidExistingDestinationFileCollisions` ; E6 : plutôt deux branches qu'un doublon de types.
  - `CasaEngine.Editor/Controls/AssetPreviewPanel.cs` (aperçu générique) et `CasaEngine.Editor/Controls/TextureAssetDocumentPanel.cs` (E5).
- **Limites de lecture** : la plupart des corps de `Assets/Loaders/*` lus seulement pour l'extension. Extension et format exacts du catalogue lu par `AssetCatalog.Load` : non vérifié. `EditorAssetImportService` : détail des types écrits non vérifié. 119 fichiers de `CasaEngine.EditorServices/` non ouverts. Les extensions de `Constants.FileNameExtensions` : non lues. Format exact des `.anim2d`, `.sprite`, `.material`, `.particle`, `.uiscreen`, `.entity` : non vérifié.
- **Sources** : E1 (§12), E3 (§1, §2, §3), E5 (fiche 15), E6 (§1), E7.

## S10 — Pipeline de rendu 3D

- **Périmètre** : `CasaEngine/Framework/Rendering/` compte 190 fichiers `.cs` : racine 63, `Environment/` 35, `Models/` 20, `Draw/` 12, `ScreenFeedback/` 8, `CellularLayers/` 7, `FrozenFrames/` 6, `Depth/` 5, `ScrollingLayers/` 5, `Shadows/` 5, `Shaders/` 13, `PostProcess/` 4, `ScreenEffects/` 3, `Draw2D/` 2, `EffectQuads/` 2 (les sous-dossiers `Rendering/Shaders/` et `CasaEngine.Shaders/` contiennent aussi des fichiers non `.cs`). Ce système couvre `Rendering/Draw/`, `Rendering/PostProcess/`, `Rendering/Shadows/`, les types de pipeline et d'éclairage de la racine, et `ColorPipelineSettings`, `TonemapOperator`, `ColorPipelineMode`, `AntiAliasingMode` de `Rendering/Environment/`. Autres types nommés : `FxaaRenderer` (interne), `SceneDepthPrepass`, `TonemapOperator` (enum), `ColorPipelinePlanner` (interne, signature seulement), `HdrTargetEviction`, `ShadowSettings`, `ShadowLight`, `ShadowMode`, `ShadowProjection`, `ForwardShadowResources`, `WorldLightCollector`, `DirectionalLight`, `PointLight`, `SpotLight`, `IRenderLightSource`, `ForwardLightBinder`, `RenderItem` (struct), `SortKeyGenerator`, `SkyPass`.
- **Types d'entrée** :
  - `CasaEngine/Framework/Rendering/RenderPipeline.cs` — `RenderPipeline` (sealed, `IDisposable`) — boucle multi-vues ; gère les cibles HDR, bloom, FXAA, SSAO, pré-passe de profondeur, IBL.
  - `CasaEngine/Framework/Rendering/ForwardRenderPipeline.cs` — `ForwardRenderPipeline : IRenderPipeline3D` — ordre fixe Shadow, SceneDepth, Sky, Opaque, Transparent (commentaire de classe) ; `AddPass`, `InsertPass`, `RemovePass`.
  - `CasaEngine/Framework/Rendering/Draw/RenderPass.cs` — `RenderPass` (abstrait), `RenderPassType` — base des passes ; `DrawItem` partagé.
  - `CasaEngine/Framework/Rendering/Draw/OpaqueAndTransparentPasses.cs` — `OpaquePass`, `TransparentPass` — tri supposé fait en amont (`SortKeyGenerator`).
  - `CasaEngine/Framework/Rendering/Draw/ShadowPass.cs` — `ShadowPass` — « Renders static shadow casters into a single directional shadow atlas. V1 only supports the first visible shadow-casting directional light. »
  - `CasaEngine/Framework/Rendering/Draw/SceneDepthPass.cs` — `SceneDepthPass` — écrit la profondeur de vue dans la cible de pré-passe (ADR-0116 selon le commentaire).
  - `CasaEngine/Framework/Rendering/Draw/InstanceBatcher.cs` — `InstanceBatcher` — regroupe mesh et matériau, `DrawInstancedPrimitives`.
  - `CasaEngine/Framework/Rendering/PostProcess/BloomRenderer.cs` — `BloomRenderer` (interne) — bright pass, downsamples, flou séparable, ajout sur la cible HDR (ADR-0108).
  - `CasaEngine/Framework/Rendering/PostProcess/SsaoRenderer.cs` — `SsaoRenderer` (interne) — occlusion ambiante, flou, multiplication de la scène (ADR-0116).
  - `CasaEngine/Framework/Rendering/LightingContext.cs` — `LightingContext` — `MaxDirectionalLights = 8`, `MaxPointLights = 8` ; doc : « Fully implemented in Phase 5. » (statut déclaré, non vérifié).
- **Composants d'entité exposés** : `LightComponent` (`SceneComponent`, `CasaEngine/Framework/Scene/Entities/Components/LightComponent.cs:18`). Aucun composant dans `Rendering/Draw/`, `PostProcess/`, `Shadows/` (E2). `WorldLightCollector` précise qu'il ne s'appuie pas sur des composants d'authoring concrets.
- **Outil d'éditeur associé** : rien relevé par l'exploration.
- **Démos, samples et tests** : démos `StaticShadowValidationDemo` (ombres directionnelles), `ColorPipelineDemo` (pipeline couleur), `PbrMaterialDemo` (sphère émissive avec bloom). Tests : `CasaEngine.Tests/Rendering/` (153 fichiers au total ; 124 hors des sous-dossiers de S18 : ombres, SSAO, skinning, couleur, sprites, effets) ; ils couvrent aussi S11, S12 et S15 (E7). Une partie des tests demande un GPU (`CasaEngine.Tests/UI/Backend/GpuDeviceHost.cs`, par exemple `Rendering/SsaoGpuTests.cs`, `SkinnedPbrShaderGpuTests.cs`).
- **Fonctionnalité partielle** :
  - `CasaEngine/Framework/Rendering/ForwardRenderPipeline.cs:90-94` — `public void Initialize(GraphicsDevice device) { // Nothing to initialise for the basic forward pipeline. ... }` : corps vide, commentaire seul.
  - `CasaEngine/Framework/Rendering/LightingContext.cs:9` — « Fully implemented in Phase 5. » : affirmation de la doc, non vérifiée.
  - Aucun `NotImplementedException`, `[Obsolete]`, `TODO`, `FIXME`, `HACK` ni `XXX` dans le périmètre de E2 (recherche par regex ; elle peut manquer des corps vides de forme différente).
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** : aucun relevé pour ce système. Voir S11 (ciel) et S15 (clés de tri).
- **Limites de lecture** : E2 n'a pas ouvert les 190 fichiers ; environ 35 lus en entier ou en partie. Non ouverts ou lus par signature : `RenderStateCache`, `ViewTransparentQueue`, `SortKeyGenerator`, `RenderItemOrder`, `InstanceData` (dans `Draw/`) ; `ColorPipelinePlanner`, `HdrTargetEviction` (racine). Rôle exact de `ColorPipelinePlanner` non vérifié au-delà de la signature.
- **Sources** : E1 (§3), E2 (§0, §1, §3, §4, §5), E7.

## S11 — Environnement, ciel et lens flare

- **Périmètre** : `CasaEngine/Framework/Rendering/Environment/` (35 fichiers, 6 ouverts), `SkySettings.cs`, `ProceduralSkyCubeFactory.cs`, `SkyBackgroundViewPipeline.cs` (racine de `Rendering/`), `LensFlareLayout.cs` et `LensFlareOcclusion.cs`. Génère et met en cache les textures d'éclairage image (cube de diffus, atlas spéculaire, table BRDF), les ciels (cubemap, procédural, atmosphère physique) et les sondes de réflexion locales. Autres types nommés : `EnvironmentAsset : ObjectBase`, `WorldEnvironmentSettings`, `SkySettings`, `OpenGlSeamlessCubeMaps`.
- **Types d'entrée** :
  - `CasaEngine/Framework/Rendering/Environment/IblCache.cs` — `IblCache` — cache des cubes IBL et de la table BRDF, clé = instance du cube source (ADR-0110).
  - `CasaEngine/Framework/Rendering/Environment/IblCubeGenerator.cs` — `IblCubeGenerator` — convolution GPU via `IblConvolution.fx`, atlas à 5 bandes de rugosité (commentaire de classe).
  - `CasaEngine/Framework/Rendering/Environment/SkyCubemapRenderer.cs` — `SkyCubemapRenderer` — « Draws a fullscreen cubemap-backed sky using a dedicated effect ».
  - `CasaEngine/Framework/Rendering/Environment/PhysicalAtmosphereEnvironmentGenerator.cs` — `PhysicalAtmosphereEnvironmentGenerator` (interne) — cube d'atmosphère physique, `DefaultCubemapSize = 128`.
  - `CasaEngine/Framework/Rendering/Environment/ProceduralSkyEnvironmentGenerator.cs` — `ProceduralSkyEnvironmentGenerator` (interne) — signature seulement.
  - `CasaEngine/Framework/Rendering/Environment/ReflectionProbe.cs` — `ReflectionProbe` — sonde de réflexion locale (« V1 keeps the model intentionally small »).
  - `CasaEngine/Framework/Rendering/Environment/EnvironmentResolver.cs` — `EnvironmentResolver` — signature seulement.
  - `CasaEngine/Framework/Rendering/SkyBackgroundViewPipeline.cs` — `SkyBackgroundViewPipeline : IViewRenderPipeline, IScenePhaseViewPipeline` — pipeline de vue dédié au fond de ciel.
  - `CasaEngine/Framework/Rendering/LensFlareLayout.cs` — `LensFlareLayout` (statique), `LensFlareSprite` (readonly struct) — sprites d'un flare (ADR-0261).
  - `CasaEngine/Framework/Rendering/LensFlareOcclusion.cs` — `LensFlareOcclusion`, `LensFlareOcclusionState`, `GpuVisibilityQuery : IVisibilityQuery` (internes) — requête d'occlusion MonoGame, « not available in the Reach profile ».
- **Composants d'entité exposés** : `LensFlareComponent` (`SceneComponent`) ; `LensFlareRendererComponent` (`CasaEngine/Framework/Application/Components/LensFlareRendererComponent.cs`, nom seul, base non vérifiée). `EnvironmentAsset : ObjectBase` est un asset, pas un composant.
- **Outil d'éditeur associé** : rien relevé par l'exploration.
- **Démos, samples et tests** : démos `EnvironmentShowcaseDemo` (cubemap qui éclaire la scène), `LensFlareDemo` (soleil masqué par la géométrie), `MaterialDemo` (`SkyBackgroundViewPipeline`), `ColorPipelineDemo` (`ReflectionProbe`). Tests : voir S10 (`CasaEngine.Tests/Rendering/`).
- **Fonctionnalité partielle** : rien relevé par l'exploration.
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Framework/Rendering/Draw/SkyPass.cs` (`SkyPass`) et `CasaEngine/Framework/Rendering/SkyBackgroundViewPipeline.cs` : rendent tous deux un fond de ciel.
  - `CasaEngine/Content/Shaders/LegacySkyCube.fx` et `CasaEngine/Content/Shaders/SkyCubemap.fx` : deux shaders de ciel ; « legacy » n'est que dans le nom du fichier, contenu non lu.
  - `CasaEngine/Framework/Rendering/Environment/ProceduralSkyEnvironmentGenerator.cs` et `CasaEngine/Framework/Rendering/ProceduralSkyCubeFactory.cs` : deux générations procédurales.
- **Limites de lecture** : dans `Environment/`, seuls `IblCache`, `IblCubeGenerator`, `SkyCubemapRenderer`, `PhysicalAtmosphereEnvironmentGenerator`, `ReflectionProbe` et `EnvironmentResolver` (signature) ont été ouverts ; le reste n'est pas lu.
- **Sources** : E1 (§3, §19), E2 (§6, §15), E7.

## S12 — Matériaux et shaders

- **Périmètre** : `CasaEngine/Framework/Materials/` (32 fichiers : `Runtime/`, `Compilation/`, `Definitions/`), `CasaEngine/Framework/Rendering/Shaders/` (13 fichiers), `CasaEngine.Shaders/` (22 fichiers, pipeline de compilation via mgfxc), `CasaEngine/Content/Shaders/` (24 fichiers : 19 `.fx`, 5 `.fxh`). Un matériau regroupe des états de rendu (blend, depth, rasterizer, sampler), une référence au shader et des propriétés. Fichiers d'effets : `Bloom.fx`, `DebugPrimitiveColor.fx`, `DebugSolidColor.fx`, `Fxaa.fx`, `IblConvolution.fx`, `LegacySkyCube.fx`, `LitForward.fx`, `LitPbr.fx`, `PsxQuad.fx` (voir S15), `SceneDepth.fx`, `ScreenTexelSprite.fx`, `ShadowDepth.fx`, `SkyCubemap.fx`, `SpriteBatch.fx`, `Ssao.fx`, `TexturedPrimitive.fx`, `Tonemap.fx`, `UnlitTexture.fx`, `skinEffect.fx` ; `ColorPipeline.fxh`, `Lighting.fxh`, `Macros.fxh`, `Pbr.fxh`, `Structures.fxh`. Autres types nommés : `LitDiffuseMaterial`, `LitPbrMaterial`, `UnlitTextureMaterial`, `MaterialCache`, `MaterialRenderStateResolver`, `MaterialDefinitionRegistry`, `ProjectEffectCache`, `ProcessLauncher` (rôle exact non vérifié), `TargetPlatform` (enum).
- **Types d'entrée** :
  - `CasaEngine/Framework/Rendering/Shaders/ShaderManager.cs` — `ShaderManager : IDisposable` — cache des `ShaderWrapper` par GUID d'asset.
  - `CasaEngine/Framework/Rendering/Shaders/ShaderFeature.cs` — `ShaderFeature : uint` — enum de flags, features optionnelles d'un draw.
  - `CasaEngine/Framework/Rendering/Shaders/ShaderVariantKey.cs` — `ShaderVariantKey` — clé de variante.
  - `CasaEngine/Framework/Rendering/Shaders/ShaderVariantLibrary.cs` — `ShaderVariantLibrary` — variantes compilées ; noms de technique (`Opaque`, `Skinned_Textured`, `_Instanced`...).
  - `CasaEngine/Framework/Rendering/Shaders/RenderShaderSelector.cs` — `RenderShaderSelector` — résout le `ResolvedShader` d'un `RenderItem` (avec `RenderFeatureResolver` et `BuiltInShaderCatalog`).
  - `CasaEngine.Shaders/ShaderCompiler.cs` — `ShaderCompiler` (statique) — compilation des effets.
  - `CasaEngine/Framework/Materials/Runtime/MaterialBase.cs` — `MaterialBase : ISerializable` (abstrait), `RenderQueue` — états de rendu, `Bind`, `SelectTechnique`.
  - `CasaEngine/Framework/Materials/Runtime/MaterialAsset.cs` — `MaterialAsset : ObjectBase` — asset matériau.
  - `CasaEngine/Framework/Materials/Compilation/MaterialCompiler.cs` — `MaterialCompiler` — compile un `MaterialAsset` en `CompiledMaterial` ou matériau runtime.
  - `CasaEngine/Framework/Materials/Runtime/MaterialCache.cs` — `MaterialCache` — cache de matériaux.
- **Composants d'entité exposés** : aucun (`MaterialAsset : ObjectBase`, `MaterialBase : ISerializable`).
- **Outil d'éditeur associé** (E5, fiche « Material ») :
  - Libellé : « Material Inspector » (`MaterialAssetInspectorPanel.cs` ligne 311) ; « No material loaded. » ; « Open a .material asset from the Content Browser. »
  - Classes : `Controls/MaterialAssetInspectorPanel.cs`, `Controls/MaterialInspectorView.cs`, `Controls/MaterialHierarchyPanel.cs`, `Controls/MaterialPreviewViewport.cs`, `Inspector/MaterialInspectorProperties.cs`.
  - Extension : `.material` (littéral, `GameEditor.cs` ligne 860), ouverture par `TryOpenMaterialAsset` (ligne 5666, route ligne 5410). Sauvegarde : `SaveDirtyMaterialInspectors`. Undo/redo : non vérifié dans le détail. Raccourcis : aucun vu.
  - Commandes distantes : `material.create`, `material.get`, `material.save`, `material.set_property`.
- **Démos, samples et tests** : démos `MaterialDemo`, `PbrMaterialDemo`, `StaticModelVertexColorsDemo`. Projet : `SourceEffectSample` (effet en source texte `.fx` et `.fxh` compilé en cache `.cfx`). Tests : `CasaEngine.Tests/Rendering/` (couleur, shaders) et `CasaEngine.Tests/Assets/` (par exemple `EffectSourceLoaderGpuTests.cs`) (E7).
- **Fonctionnalité partielle** :
  - `CasaEngine/Framework/Materials/Runtime/MaterialBase.cs:58-66` — `public virtual void SelectTechnique(...) { }` : implémentation par défaut vide ; redéfinitions dans les sous-classes non lues.
  - `CasaEngine/Framework/Materials/Runtime/MaterialInstanceData.cs:21-22` et `MaterialSlotOverride.cs:19-20` — constructeurs vides (non problématique en soi, E2).
  - `CasaEngine/Framework/Materials/Compilation/MaterialCompiler.cs:264` — `throw new NotSupportedException(` (cas non précisé, non vérifié).
  - `CasaEngine.Shaders/mgfxc/SharpDX.xml` : marqueurs dans un fichier de documentation de dépendance tierce, hors code.
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration. Faux positif : `CasaEngine.Shaders/TargetPlatform.cs:70` « Sony PlayStation4 » et `:75` « Sony PlayStation5 » sont des plateformes cibles de compilation, pas des mentions PSX.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Framework/Materials/Runtime/MaterialPropertyBlock.cs` et `CasaEngine/Framework/Materials/Runtime/MaterialInstancePropertyBlockMapper.cs` : propriétés par instance.
  - `CasaEngine/Framework/Materials/Runtime/MaterialRuntimeResolver.cs` et `CasaEngine/Framework/Materials/Runtime/MaterialCache.cs` : résolution runtime. Rôles non comparés en détail.
- **Limites de lecture** : `Materials/` : en-têtes de 6 fichiers, sérialiseurs non lus. `Rendering/Shaders/` : en-têtes de 5 fichiers ; `ShaderWrapper`, `ShaderBindCache`, `EffectiveShaderResolver`, `SkinningModeShaderResolver`, `ShaderParameterNames` non ouverts. `CasaEngine.Shaders/` : listes et signatures ; `ProcessLauncher`, `ShaderDependencyIndex`, `EffectProcessorDebugMode` non lus ; `mgfxc/` (binaires et xml) non examiné. `Content/Shaders/` : aucun contenu d'effet lu sauf `PsxQuad.fx` (lignes 9-11, 35). Redéfinitions de `MaterialBase.SelectTechnique` non lues.
- **Sources** : E2 (§8, §9), E5 (fiche 12), E7.

## S13 — Modèles 3D statiques et skinnés

- **Périmètre** : `CasaEngine/Framework/Rendering/Models/` (20 fichiers : modèles statiques, modèles « rigged », skinning GPU), import de glTF et GLB dans `CasaEngine/Framework/Assets/Loaders/` et `Assets/Animations/` (lecteurs glTF), conversion Assimp vers glTF dans `CasaEngine.EditorServices/Import/`. Extensions : `.gltf`, `.glb` (`ModelLoader.cs:12-13`, `GltfRiggedModelReader.cs:66-67`) ; `.glb` écrit (`AssimpToGltfConverter.cs:372`). Autres types nommés : `StaticModelMaterialOverrideResolver`, `RiggedModelMesh`, `RiggedModelNode`, `RiggedAnimation`, `RiggedAnimationNodes`, `SkinningMode`, `SkinningModeSelectionResolver`, `GltfRiggedMaterialReader`, `StaticModelImportResult`, `StaticModelImportedMaterial`, `StaticModelEmbeddedImage`. `RiggedModelToStaticModelConverter` est dans « Éléments non rattachés ».
- **Types d'entrée** :
  - `CasaEngine/Framework/Rendering/Models/StaticModel.cs` — `StaticModel : ObjectBase, IDisposable` — « A static (non-animated) 3-D model asset ».
  - `CasaEngine/Framework/Rendering/Models/StaticModelMesh.cs` — `StaticModelMesh` — maillage d'un modèle statique.
  - `CasaEngine/Framework/Rendering/Models/StaticModelMaterialResolver.cs` — `StaticModelMaterialResolver` — résout le matériau par emplacement.
  - `CasaEngine/Framework/Rendering/Models/RiggedModel.cs` — `RiggedModel : IAssetable` — modèle squelettique, chargement glTF (environ 1600 lignes).
  - `CasaEngine/Framework/Rendering/Models/RiggedModelMaterial.cs` — `RiggedModelMaterial` — matériau importé (textures, modes alpha, filtres).
  - `CasaEngine/Framework/Rendering/Models/SkinnedMesh.cs` — `SkinnedMesh : ObjectBase, IDisposable` — instance skinnée, `Initialize(AssetContentManager)`.
  - `CasaEngine/Framework/Rendering/Models/RiggedModelPoseProvider.cs` — `RiggedModelPoseProvider : ISkinnedMeshPoseProvider` — palette de skinning (matrices et dual quaternions).
  - `CasaEngine/Framework/Assets/Loaders/ModelLoader.cs` — `ModelLoader` — `.gltf` et `.glb` vers `GltfRiggedModelReader` (lu en entier, 31 lignes).
  - `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs` — `GltfRiggedModelReader` — lecteur glTF ; corps non lu au-delà de la signature et des lignes PSX.
  - `CasaEngine.EditorServices/Import/AssimpToGltfConverter.cs` — `AssimpToGltfConverter` — convertit FBX, OBJ, COLLADA et `.X` en `.glb` (AssimpNetter puis SharpGLTF) ; intègre une texture blanche de repli si absente (lignes 121, 378).
- **Composants d'entité exposés** : dérivés de `PrimitiveComponent` (abstrait, `PrimitiveComponent.cs:9`) : `SkinnedMeshComponent`, `StaticModelComponent`, `StaticModelSubMeshComponent`. Composants de dessin de `Application/Components/` (base non vérifiée) : `StaticMeshRendererComponent` (ligne 14), `SkinnedMeshRendererComponent` (ligne 16). `StaticModel`, `SkinnedMesh`, `StaticModelNode` sont des assets ou des données, pas des composants (E2).
- **Outil d'éditeur associé** (E5, fiche « Static model ») :
  - Libellé : « Static model » (`StaticModelAssetDocumentPanel.cs` ligne 430) ; « No static model asset loaded. »
  - Classes : `Controls/StaticModelAssetDocumentPanel.cs`, `Controls/ModelPreviewViewport.cs`, `Controls/GltfModelPreview.cs`.
  - Extension : `.staticModel`, ouverture par `TryOpenStaticModelAsset` (`GameEditor.cs` ligne 5906, route ligne 5414). Undo/redo : oui (option `--set-static-model-material`). Sauvegarde : `SaveDirtyStaticModelDocuments`. Raccourcis : aucun vu. Partiel : aucun vu.
- **Démos, samples et tests** : démos `HelloWorldDemo`, `LoadingAModelDemo` (`SkinnedMesh/kid_idle.model`), `StaticModelDemo`, `StaticModelVertexColorsDemo`, `SkinnedTintBlendDemo`, `MeshBlendModesDemo`, `RigidCharacterDemo`. Projets : `SkinnedAnimationSample` (`.glb`, `.model`), `WalkMeshSample` (`.staticModel`). Tests : `CasaEngine.Tests/Graphics/` (9 fichiers : import de modèles statiques, lecture) et `CasaEngine.Tests/Animation/GltfRiggedModelReaderTests.cs` (E7).
- **Fonctionnalité partielle** :
  - `CasaEngine/Framework/Rendering/Models/RiggedModel.cs:11-17` — bloc `/* TODO` : « lots to do still and think about. », « Fix the animations there is a small discrepancy ... », « b) add in the normal mapping to the shader. ». Pas de `NotImplementedException` dans ce dossier.
  - `CasaEngine.EditorServices/Import/AssimpToGltfConverter.cs:84` — `NotSupportedException` pour un format non géré (délibéré, E6).
- **Mentions PSX ou décompilation établies** :
  - `CasaEngine/Framework/Rendering/Models/RiggedModel.cs:1131` — « True when the glTF base-color sampler requests NEAREST filtering (pixel-art / PSX textures) ».
  - `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs:556` — « NORMAL accessor (common in PSX-style glTF exports) ».
  - `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs:591` — « Fills the PSX-style material flags used by the renderer to disable back-face culling ».
  - `CasaEngine.Tests/Animation/GltfRiggedModelReaderTests.cs:86` — « PSX-style exports often omit NORMAL entirely (matches the Aya-section18.glb case). »
  - `CasaEngine.Tests/Graphics/StaticModelImportReadTests.cs:65` — même formulation (« PSX-style exports »).
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** :
  - `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs:701` — `TotalFrames = (int)(animation.Duration * DefaultAnimatedFramesPerS...` : une durée convertie en nombre de frames (E10, liste brute ; non commenté par E3).
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Framework/Rendering/Models/StaticModelMaterialResolver.cs` et `CasaEngine/Framework/Rendering/Models/StaticModelMaterialOverrideResolver.cs`.
  - `CasaEngine/Framework/Rendering/Models/RiggedModelMaterial.cs` et `CasaEngine/Framework/Materials/Runtime/*` : gestion des textures.
  - `CasaEngine.Editor/Controls/GltfModelPreview.cs` et `CasaEngine.Editor/Controls/ModelPreviewViewport.cs` (E5).
- **Limites de lecture** : `RiggedModel.cs` non lu au-delà des 12 premières lignes et des références. `Models/` : en-têtes et signatures de 7 fichiers. `GltfRiggedModelReader` et `GltfRiggedMaterialReader` : corps non lus.
- **Sources** : E1 (§3, §19), E2 (§7), E3 (§3), E5 (fiche 16), E6 (§1), E7, E10.

## S14 — Animation squelettique

- **Périmètre** : `CasaEngine/Framework/Animations/` (55 fichiers, sans sous-dossier) ; partie 3D de `CasaEngine/Framework/Assets/Animations/` (`AnimationClipAsset`, `SkeletonAsset`, `SkinnedMeshAsset`, `RetargetProfileAsset`). Trois ensembles : animation squelettique (clips, squelettes, poses, contrôleur avec fondu croisé, inertialisation, couches et graphe), IK à deux os avec regard et contraintes d'os, retargeting et verrouillage des pieds. Extensions : `SkeletonAnimation`, `Skeleton` et `RetargetProfile` via `Constants.FileNameExtensions` (valeurs non vérifiées). Autres types nommés : `AnimationClipCompressionSettings`, `SkeletonPoseLocal`, `SkeletonPoseModel`, `BlendSpace1DNode`, `BlendSpace2DNode`, `LinearBlendAnimationNode`, `WeightedBlendAnimationNode`, `MorphClip`, `MorphTarget`, `TwoBoneIkConstraint`, `IkSolverLookAt`, `LookAtConstraint`, `BoneRotationConstraint`, `SimpleBoneConstraintSolver`, `RetargetProcessor`, `FootLockSettings`, `AnimationEventTrack`.
- **Types d'entrée** :
  - `CasaEngine/Framework/Animations/AnimationController.cs` — `AnimationController` (sealed) — états, fondus croisés (`AnimationCrossFadeSettings`), inertialisation (`JointInertializationState`), couches (`AnimationLayer`), graphe (`IAnimationGraphNode`), événements (lignes 1-70 lues).
  - `CasaEngine/Framework/Animations/AnimationClip.cs` — `AnimationClip : IDisposable` — clip runtime (pistes de joints, vecteurs, quaternions, événements).
  - `CasaEngine/Framework/Animations/AnimationClipSampler.cs` — `AnimationClipSampler` — échantillonnage par temps en secondes (`clipDurationSeconds`).
  - `CasaEngine/Framework/Animations/AnimationClipCompressor.cs` — `AnimationClipCompressor` — réduction de clés par tolérance.
  - `CasaEngine/Framework/Animations/SkeletonDefinition.cs` — `SkeletonDefinition` — squelette runtime.
  - `CasaEngine/Framework/Animations/SkinnedMeshAnimationRuntime.cs` — `SkinnedMeshAnimationRuntime : ISkinnedMeshPoseProvider, IDisposable`.
  - `CasaEngine/Framework/Assets/Animations/AnimationAssetDataConverter.cs` — `AnimationAssetDataConverter` — convertit l'asset en runtime ; temps lus dans `TimeSeconds` (ligne 178).
  - `CasaEngine/Framework/Animations/IkSolverTwoBone.cs` — `IkSolverTwoBone` — `Solve(localPose, modelPose, constraint)` ; lève `ArgumentException` si les poses ne ciblent pas le même squelette (ligne 20).
  - `CasaEngine/Framework/Animations/RetargetProfile.cs` — `RetargetProfile : IDisposable`, `RetargetJointMapping`, enums `RetargetReferencePoseMode`, `RetargetAxis`.
  - `CasaEngine/Framework/Animations/FootLockController.cs` — `FootLockController` — verrouillage des pieds au sol pendant l'appui.
- **Composants d'entité exposés** : aucun vu dans le périmètre (`AnimationController` n'est pas un `EntityComponent` ; non vérifié au-delà de la déclaration). Le pont `CharacterControllerAnimationBridgeComponent` est dans S06.
- **Outil d'éditeur associé** (E5, fiche « Animation clip (SkeletonAnimation) ») :
  - Classe : `Controls/AnimationClipPreviewPanel.cs` ; libellés « Pause » et « Play » (lignes 151, 931), catégorie « Playback » (ligne 289).
  - Ouverture : route `Constants.FileNameExtensions.SkeletonAnimation` vers `TryOpenAnimationClipAsset` (`GameEditor.cs` ligne 6518, route ligne 5404).
  - Undo/redo : oui, selon le commentaire de la ligne 126 (« entry of the editor history (ADR-0315, D7) »). Sauvegarde : aucun `SaveDirtyAnimationClip...` dans `SaveCurrentProject` ; non vérifié. Option de ligne de commande : `--animation-clip-blend`.
- **Démos, samples et tests** : démos `SkinnedMeshDemo`, `RigidCharacterDemo`, `AnimationBlendDemo`, `AnimationIkDemo`, `SkeletalAnimationBlendingDemo`. Projet : `SkinnedAnimationSample` (`.skeleton`, `.skeletonAnim`, cutscene à rôles). Tests : `CasaEngine.Tests/Animation/` (38 fichiers : clips, skinning, blend, glTF, animation 2D, corner tracks) (E7).
- **Fonctionnalité partielle** : aucun `NotImplementedException` ni `TODO` vu (E3). `AnimationEventTrack.cs:23,28,33` valide ses entrées par `ArgumentException` (erreur de programmation).
- **Mentions PSX ou décompilation établies** :
  - `CasaEngine/Framework/Animations/FootLockController.cs:9` — « locomotion clips (e.g. PSX-era mocap) played on a moving entity ».
  - `CasaEngine/Framework/Animations/FootLockController.cs:178` — « the foot's animated bob (PSX feet rise a few units during a stance) ».
  - `CasaEngine/Framework/Animations/FootLockController.cs:298` — « PSX feet bob slightly on contact ».
  - `CasaEngine/Framework/Animations/FootLockSettings.cs:54` — « useful for PSX clips whose feet bob slightly on contact ».
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** :
  - `CasaEngine/Framework/Animations/AnimationClip.cs:99` — « keyframe is a distinct frame (e.g. 18 frames at 30 Hz keyed 0..17/30) » : exemple de doc ; E3 conclut que le temps reste en secondes.
  - `CasaEngine/Framework/Animations/AnimationController.cs:861` (ligne donnée par E3 ; E10 donne `:860`) — « records the frame duration (P-2 to P-1) used for that estimate » : durée de frame en secondes (`_lastFrameDeltaSeconds`, float).
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Framework/Animations/AnimationClip.cs` et `CasaEngine/Framework/Assets/Animations/AnimationClipAsset.cs` : runtime et asset, probablement volontaire.
  - `CasaEngine/Framework/Animations/SkeletonDefinition.cs` et `CasaEngine/Framework/Assets/Animations/SkeletonAsset.cs` : même remarque.
  - `CasaEngine/Framework/Animations/RetargetProfile.cs` et `CasaEngine/Framework/Assets/Animations/RetargetProfileAsset.cs` : même remarque.
  - `CasaEngine/Framework/Animations/LinearBlendAnimationNode.cs` et `CasaEngine/Framework/Animations/WeightedBlendAnimationNode.cs` : deux mélanges linéaires.
  - `CasaEngine/Framework/Animations/IkSolverLookAt.cs` et `CasaEngine/Framework/Animations/LookAtConstraint.cs` : même fonction (regard).
  - `CasaEngine/Framework/Animations/BoneRotationConstraint.cs` et `CasaEngine/Framework/Animations/SimpleBoneConstraintSolver.cs`.
- **Limites de lecture** : `AnimationController.cs` lu lignes 1-70, `IkSolverTwoBone.cs` lignes 1-40 ; le reste est par nom. `IkSolverLookAt`, `LookAtConstraint`, `RetargetProcessor`, `FootLockController` (au-delà des lignes PSX) : non lus. Ce que la fiche affirme sur l'inertialisation, les couches et le graphe repose sur les noms et champs de `AnimationController` (lignes 1-70) : le comportement n'a pas été lu.
- **Sources** : E3 (§6, §7, §8), E5 (fiche 21), E7, E10.

## S15 — Sprites (système pilote)

- **Périmètre** : `CasaEngine/Framework/Assets/Sprites/` (6 fichiers), composants de rendu de sprites (`SpriteRendererComponent`, `StaticSpriteComponent`), `CasaEngine/Framework/Rendering/Depth/` (5 fichiers : tri 2D, modes de blend), `CasaEngine/Framework/Rendering/Draw2D/` (2 fichiers : lignes), shader `CasaEngine/Content/Shaders/PsxQuad.fx`. Le mode de semi-transparence PSX d'un sprite est une donnée du sprite (`psx_semi_transparency`). Autres types nommés : `DepthSortMode2D`, `RenderPassDepthOffset` (statique), `Line2d` (struct).
- **Types d'entrée** :
  - `CasaEngine/Framework/Assets/Sprites/SpriteData.cs` — `SpriteData : ObjectBase` — données d'un sprite ; `PsxSemiTransparency` (ligne 27), clé JSON `psx_semi_transparency` (ligne 32).
  - `CasaEngine/Framework/Assets/Sprites/Sprite.cs` — `Sprite : IDisposable` — instance de sprite ; corps non lu.
  - `CasaEngine/Framework/Assets/Sprites/Collision2d.cs` — `Collision2d` — collision 2D de sprite ; corps non lu.
  - `CasaEngine/Framework/Assets/Sprites/SpritePsxSemiTransparency.cs` — `SpritePsxSemiTransparency` — mode de semi-transparence d'un sprite, modes 0 à 3 (ADR-0051).
  - `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs` — `SpriteRendererComponent` (ligne 16) — file de sprites, quads PSX (lignes 839-1046).
  - `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs` — `StaticSpriteComponent` — sprite statique d'entité (`SceneComponent`).
  - `CasaEngine/Framework/Rendering/Depth/SpriteBlendMode.cs` — `SpriteBlendMode` (enum) — modes de blend, dont « PSX Average » et additif et soustractif PSX (commentaires).
  - `CasaEngine/Framework/Rendering/Depth/RenderSortKey2D.cs` — `RenderSortKey2D` (struct) — clé de tri 2D.
  - `CasaEngine/Framework/Rendering/Depth/RenderPass2D.cs` — `RenderPass2D` (enum) — passes 2D, dont overlay plein écran.
  - `CasaEngine/Framework/Rendering/Draw2D/Line2DRenderer.cs` — `Line2dRenderer` — dessine des lignes via `SpriteBatch`.
- **Composants d'entité exposés** : `StaticSpriteComponent` (`SceneComponent`). `SpriteRendererComponent` est un composant de dessin de `Application/Components/` (base non vérifiée). `TileCollisionManager.cs` et `Tile.cs` (lignes 10, 21) consomment `SpriteRendererComponent` (voir S17).
- **Outil d'éditeur associé** (E5, fiche « Sprite ») :
  - Libellés : « Add Socket » (`SpriteAssetInspectorPanel.cs` lignes 405, 542), « Add Rectangle » (ligne 440), « Add Circle » (ligne 441), « Add Rectangle Collision » (ligne 565).
  - Classes : `Controls/SpriteAssetInspectorPanel.cs`, `Controls/SpritePreviewViewport.cs`, `Runtime/EditorSpritePreviewComponent.cs`, `Runtime/Overlays/EditorSpriteOverlayRenderer.cs`.
  - Extension : `.sprite`, ouverture par `TryOpenSpriteAsset` (`GameEditor.cs` ligne 6226, route ligne 5407). Undo/redo : oui (motif `ExecuteHistory` ou `SetAsset` non détaillé). Sauvegarde : `SaveDirtySpriteInspectors`. Raccourcis : aucun vu. Partiel : aucun vu.
- **Démos, samples et tests** : démo `TopDownElevationDemo` (`StaticSpriteComponent`, `RenderProjectionComponent`). Projets : `OrientedSpriteSample` (transformée complète d'un `StaticSpriteComponent`), `SpriteDrawOrderSample` (ordre de dessin `draw_order`), `SpriteCutsceneSample`, `SampleProject` (nombreux `.sprite`). Tests : `CasaEngine.Tests/Assets/SpriteDataPsxSemiTransparencyTests.cs`, `CasaEngine.Tests/Rendering/SpriteRendererComponentPsxQuadTests.cs`, `SpriteRendererComponentPsxSemiTransparencyTests.cs`, `SpriteRendererComponentDrawOrderTests.cs` (E7, E10).
- **Fonctionnalité partielle** : rien relevé par l'exploration pour ce système.
- **Mentions PSX ou décompilation établies** :
  - `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:41` — « ADR-0068: an entry of a free PSX quad (DrawPsxQuad) ».
  - `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:86` — « The PSX GPU's mode 3 draws the front colour at a quarter ».
  - `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:90` — « the PS1 reads the texel ».
  - `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:146` — « the PSX GPU's subtractive mode ».
  - `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:839` — « free PSX quad (ADR-0068): the four vertices of a PS1 textured quad ».
  - `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:63` — `SpritePsxSemiTransparency`.
  - `CasaEngine/Framework/Rendering/Depth/SpriteBlendMode.cs:18` — « 0.5 * src + 0.5 * dest (the PSX "Average" blend mode) ».
  - `CasaEngine/Framework/Rendering/Depth/SpriteBlendMode.cs:25` — « PSX GPU additive blend ».
  - `CasaEngine/Content/Shaders/PsxQuad.fx:9` — « Free PSX quad (ADR-0068). It draws the quads of SpriteRendererComponent.DrawPsxQuad ».
  - `CasaEngine/Framework/Assets/Sprites/SpriteData.cs:24` — « The PSX semi-transparency mode of the sprite (ADR-0051) ».
  - `CasaEngine/Framework/Assets/Sprites/SpritePsxSemiTransparency.cs:4` — « The PSX semi-transparency mode of a sprite (E19.g G2a, ADR-0051) ... the PSX GPU's semi-transparency ».
  - `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` (ligne non relevée) — `if (spriteData.PsxSemiTransparency != SpritePsxSemiTransparency.None)` (E10).
  - `CasaEngine.Tests/Assets/SpriteDataPsxSemiTransparencyTests.cs:10` — champ `psx_semi_transparency` des `.sprite` (ADR-0051).
  - `CasaEngine.Tests/Rendering/SpriteRendererComponentPsxQuadTests.cs` et `SpriteRendererComponentPsxSemiTransparencyTests.cs` — mentions PSX dans les noms de fichiers (E7), lignes non relevées.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** :
  - `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:91-92` — « floor(u + 1/2)) plus 1/4096 of a texel » et `private const float PsxQuadTexelShift = 0.5f + 1f / 4096f;` : constante de décalage de texel (E10, liste brute de motifs de virgule fixe).
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Framework/Rendering/Depth/RenderSortKey2D.cs` et `CasaEngine/Framework/Rendering/Draw/SortKeyGenerator.cs` : deux clés de tri, une 2D et une 3D. E2 ajoute `CasaEngine/Framework/Particles/Rendering/ParticleRenderPacketSorter.cs` comme troisième tri (voir S19).
- **Limites de lecture** : `Sprite.cs` et `Collision2d.cs` : corps non lus. `SpriteRendererComponent.cs` : lignes PSX seulement ; classe de base non vérifiée. E2 n'a trouvé aucun type « sprite » dans son périmètre en dehors de `SpriteBlendMode`.
- **Sources** : E1 (§19, transversal), E2 (§10, §13), E3 (§4), E5 (fiche 17), E7, E10.

## S16 — Animation 2D

- **Périmètre** : partie 2D de `CasaEngine/Framework/Assets/Animations/` (types `Animation2d*`) et `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`. Données d'animation 2D : pistes, parties, collisions par image-clé, échantillonnage par composition. Extension : `.anim2d` (`Constants.FileNameExtensions.Animation2d`, `CasaEngine/Framework/Configuration/Constants.cs:17`, vérifié par le coordinateur ; E3 ne l'avait pas vue, E6 et E7 la citent).
- **Types d'entrée** :
  - `CasaEngine/Framework/Assets/Animations/Animation2dData.cs` — `Animation2dData : ObjectBase` — listes `Parts`, `Tracks`, `Events`, `CollisionKeyframes` (lu lignes 1-40).
  - `CasaEngine/Framework/Assets/Animations/Animation2dTrackData.cs` — `Animation2dTrackData`, `Animation2dTrackProperty` (enum), `Animation2dInterpolationMode` (enum).
  - `CasaEngine/Framework/Assets/Animations/Animation2dPartData.cs` — `Animation2dPartData`.
  - `CasaEngine/Framework/Assets/Animations/Animation2dCollisionKeyframeData.cs` — `Animation2dCollisionKeyframeData` — « step sampled » (doc de `Animation2dData.cs:25-28`).
  - `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs` — `Animation2dCompositionSampler` — échantillonnage (lignes 180, 198 pour les collisions).
  - `CasaEngine/Framework/Assets/Animations/Animation2dCompositionData.cs` — `Animation2dCompositionData`.
  - `CasaEngine/Framework/Assets/Animations/Animation2dCompositionRuntimeState.cs` — `Animation2dCompositionRuntimeState` — état d'exécution de composition.
  - `CasaEngine/Framework/Assets/Animations/Animation2dBoundsCalculator.cs` — `Animation2dBoundsCalculator`.
  - `CasaEngine/Framework/Assets/Animations/AnimationType.cs` — `AnimationType` — défaut `Once` (`Animation2dData.cs:17`).
  - `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs` — `AnimatedSpriteComponent` (ligne 20) — composant d'animation de sprite (`SceneComponent`).
- **Composants d'entité exposés** : `AnimatedSpriteComponent` (`SceneComponent`).
- **Outil d'éditeur associé** (E5, fiche « Animation2D Timeline et inspecteur 2D ») :
  - Libellé : « Animation2D Timeline » (`panel_animation2d_timeline`, `GameEditor.cs` ligne 2787).
  - Classes : `Controls/Animation2dTimelinePanel.cs`, `Controls/Animation2dTimelineControl.cs`, `Controls/Animation2dAssetInspectorPanel.cs`, `Controls/Animation2dInspectorView.cs`.
  - Ouverture : document `.anim2d` (E5 écrivait `.animation2d` ; `Constants.cs:17` donne `.anim2d`) par `TryOpenAnimation2dAsset` (`GameEditor.cs` ligne 6344, route `Constants.FileNameExtensions.Animation2d` ligne 5406) ; le panneau de timeline est ouvert par cette route (détail non vérifié).
  - Libellés : « Add new track », « Delete track », « Add at cursor », « Add at playhead », « custom event », « Add track », « Track 1 » ; boutons « Play », « Pause », « Stop ».
  - Undo/redo : oui, `ExecuteHistoryMutation` (`Animation2dAssetInspectorPanel.cs` lignes 671, 2003, 2038, 2043). Sauvegarde : `SaveDirtyAnimation2dInspectors`. Raccourcis : aucun vu. Partiel : aucun vu.
- **Démos, samples et tests** : démo `TileMapDemo` (`AnimatedSpriteComponent`, `Animation2d`). Projets : `SpriteCutsceneSample` (`.anim2d`), `SampleProject` (nombreux `.anim2d`), `RPGDemo` (document `animation2d-composed-sample.md`). Tests : `CasaEngine.Tests/Animation/` (dont `Animation2dCornerTrackTests.cs`) (E7).
- **Fonctionnalité partielle** :
  - `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs:220` — `throw new NotSupportedException($"Animation2d interpolation '{track.Interpolation}' is not supported.")`.
  - `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs:281` — « Animation2d track property '{track.Property}' is not supported. »
- **Mentions PSX ou décompilation établies** :
  - `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:571` — « free PSX quad (E19.g G2b-2, ADR-0069) ».
  - `CasaEngine.Tests/Animation/Animation2dCornerTrackTests.cs:22` — `DrawPsxQuad`.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration. E3 note que le temps est en secondes (`sampleTime`, type `float`, non vérifié plus avant).
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Framework/Assets/Animations/Animation2dData.cs` et `CasaEngine/Framework/Assets/Animations/AnimationData.cs` : deux données « animation » ; corps de `AnimationData` non lu.
  - `CasaEngine.Editor/Controls/Animation2dInspectorView.cs` et `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs` (E5).
- **Limites de lecture** : `Animation2dData.cs` lu lignes 1-40 ; autres fichiers en signatures. Extension réelle : `.anim2d` (`CasaEngine/Framework/Configuration/Constants.cs:17`, vérifié par le coordinateur). E5 écrivait `.animation2d` pour la route `Constants.FileNameExtensions.Animation2d` en déclarant que ses littéraux d'extension n'étaient pas vérifiés ; E6 et E7 citaient `.anim2d`.
- **Sources** : E1 (§3), E3 (§5), E5 (fiche 9), E7, E10.

## S17 — Cartes de tuiles

- **Périmètre** : `CasaEngine/Framework/Assets/TileMap/` (26 fichiers : cartes, couches, tuiles, auto-tuiles, tuiles animées), `TileMapComponent`, `CasaEngine/Framework/Rendering/TileMapSurfaceComponent.cs`, `CasaEngine.EditorServices/Tiled/TiledMapImporter.cs` (lit `.tmx` en XML et `.tmj` en JSON). Autres types nommés : `TileMapLayerData`, `TileData`, `Tile`, `AnimatedTile`, `TileMapStaticChunkBatch`.
- **Types d'entrée** :
  - `CasaEngine/Framework/Assets/TileMap/TileMapData.cs` — `TileMapData : ObjectBase` — données de carte.
  - `CasaEngine/Framework/Assets/TileMap/TileSetData.cs` — `TileSetData : ObjectBase`.
  - `CasaEngine/Framework/Assets/TileMap/TileMapLayer.cs` — `TileMapLayer`.
  - `CasaEngine/Framework/Assets/TileMap/TileMapChunk.cs` — `TileMapChunk`, `TileMapStaticChunkBatch`.
  - `CasaEngine/Framework/Assets/TileMap/AutoTile.cs` — `AutoTile : Tile` — auto-tuile.
  - `CasaEngine/Framework/Assets/TileMap/AnimatedTileData.cs` — `AnimatedTileData : TileData` ; `AnimatedTileFrameData.cs` — `AnimatedTileFrameData`.
  - `CasaEngine/Framework/Assets/TileMap/TileCollisionManager.cs` — `TileCollisionManager : ICollideableComponent` (ligne 8) — implémente une interface, pas `EntityComponent`.
  - `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs` — `TileMapComponent` (ligne 24) — composant de carte (`SceneComponent`).
  - `CasaEngine/Framework/Rendering/TileMapSurfaceComponent.cs` — `TileMapSurfaceComponent : IDisposable` — rend une `TileMapComponent` dans une `RenderTarget2D` (« arcade screen, minimap ») ; porte « Component » dans son nom sans dériver d'un composant d'entité visible.
  - `CasaEngine.EditorServices/Tiled/TiledMapImporter.cs` — `TiledMapImporter` — refuse les cartes infinies, l'orientation non orthogonale, la compression et les encodages autres que CSV et XML (`NotSupportedException`).
- **Composants d'entité exposés** : `TileMapComponent` (`SceneComponent`).
- **Outil d'éditeur associé** (E5, fiche « TileMap ») :
  - Libellés : « Collisions » (`TileMapEditorPanel.cs` ligne 183), « No TileMap layer selected. » (`TileMapInspectorPanel.cs` ligne 142).
  - Classes : `Controls/TileMapEditorPanel.cs`, `Controls/TileMapHierarchyPanel.cs`, `Controls/TileMapInspectorPanel.cs`.
  - Ouverture : `TryOpenTileMapAsset` (`GameEditor.cs` ligne 6455, route ligne 5412). Undo/redo : non vérifié. Sauvegarde : `SaveCurrentProject` (lignes 2991-3010) n'appelle aucun `SaveDirtyTileMap...` ; la sauvegarde de cet éditeur est non vérifiée. Raccourcis : aucun vu.
- **Démos, samples et tests** : démos `TileMapDemo`, `TileMap3dDemo`, `TileMapSurfaceScreenDemo`. Projet : `RPGDemo` (`TileSets/*.json` : baton, octopus, player, rock). Tests : `CasaEngine.Tests/TileMap/` (16 fichiers) (E7).
- **Fonctionnalité partielle** :
  - `CasaEngine/Framework/Assets/TileMap/AutoTile.cs:155` — `throw new NotSupportedException(...)` : `GetCurrentSourceRectangle` non supporté (volontaire).
  - `CasaEngine.EditorServices/Tiled/TiledMapImporter.cs` lignes 35, 58, 63, 89, 244, 282, 856, 888, 910 — `NotSupportedException` délibérées pour des formats non gérés.
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** :
  - `CasaEngine/Framework/Assets/TileMap/AnimatedTile.cs:11` — `private readonly int[] _frameDurations;` : durées de tuile animée en entiers (E10, liste brute ; E3 n'a vu aucun usage de frames comme unité de temps dans ce système).
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Framework/Assets/TileMap/TileMapData.cs` avec `TileSetData.cs`, et `TileMapLayerData` avec `TileData` : types de données et types runtime homonymes ; non lu.
- **Limites de lecture** : types de `TileMap/` lus par déclaration seulement. `TileMapComponent` : rôle exact non lu. `TiledMapImporter` : détail des types écrits non vérifié.
- **Sources** : E1 (§3), E2 (§10), E3 (§4), E5 (fiche 18), E6 (§1), E7, E10.

## S18 — Couches de fond 2D et effets d'écran

- **Périmètre** : `CasaEngine/Framework/Rendering/ScrollingLayers/` (5 fichiers), `CellularLayers/` (7), `EffectQuads/` (2), `ScreenEffects/` (3), `ScreenFeedback/` (8), `FrozenFrames/` (6), et leurs composants de dessin de `CasaEngine/Framework/Application/Components/`. Couches défilantes : parallaxe caméra, défilement automatique, cadence d'animation V. Couches cellulaires : cellules de fond avec dérive, période, parallaxe et formule `WaveX`. Quads d'effet : quads PS1 poussés par le jeu à chaque frame. Effets d'écran : fondu, bandeau, passe plein écran, image figée. La logique de ces services est sans type GPU (E2). Autres types nommés : `ScrollingTintDefinition`, `ScrollingLayerConfiguration`, `ScrollingLayerState`, `CellularCellDefinition`, `CellularCellState`, `CellularCellType`, `ScreenEffectLayer`, `ScreenWipeEdge`, `ScreenFeedbackOptions`, `ScreenFeedbackScope`, `FrameRetention`, `FrameCapturePlanner`.
- **Types d'entrée** :
  - `CasaEngine/Framework/Rendering/ScrollingLayers/ScrollingLayerService.cs` — `ScrollingLayerService` (sealed) — « per-tick camera parallax, auto-scroll and V-animation cadence ».
  - `CasaEngine/Framework/Rendering/ScrollingLayers/ScrollingLayerDefinition.cs` — `ScrollingLayerDefinition` (struct) — définition d'une couche, `PsxSemiTransparency`.
  - `CasaEngine/Framework/Rendering/CellularLayers/CellularLayerService.cs` — `CellularLayerService` (sealed) — mode cellulaire des couches de fond.
  - `CasaEngine/Framework/Rendering/CellularLayers/CellularLayerDefinition.cs` — `CellularLayerDefinition` (struct) — `PsxSemiTransparency` (lignes 43-48).
  - `CasaEngine/Framework/Rendering/EffectQuads/EffectQuadService.cs` — `EffectQuadService` (sealed) — « Engine-side holder of the effect quads of the game » ; `SetSheets`, `SetFrame`, `Clear`.
  - `CasaEngine/Framework/Rendering/EffectQuads/EffectQuad.cs` — `EffectQuad` — un quad PS1 (fenêtre de texture, quatre coins, mode semi-transparent PSX).
  - `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs` — `ScreenEffectService` (sealed) — fondu et bandeau sans type MonoGame ; `StartFade`, `StartFadeFrames`, `SetOverlay`.
  - `CasaEngine/Framework/Rendering/ScreenFeedback/ScreenFeedbackService.cs` — `ScreenFeedbackService` (sealed) — passe plein écran lisant l'image de la vue et sa sortie précédente (ADR-0288).
  - `CasaEngine/Framework/Rendering/ScreenFeedback/ScreenFeedbackPass.cs` — `ScreenFeedbackPass : IDisposable` (interne) — exécute l'effet.
  - `CasaEngine/Framework/Rendering/FrozenFrames/FrozenFrameService.cs` — `FrozenFrameService` (sealed) — garde l'image de la passe précédente et la montre figée (E19.TR-4a).
- **Composants d'entité exposés** : aucun dans `Rendering/`. Composants de dessin de `Application/Components/` (base non vérifiée) : `ScrollingLayerComponent` (ligne 24), `CellularLayerComponent` (ligne 24), `EffectQuadComponent` (ligne 21), `ScreenEffectComponent`, `FrozenFrameComponent`, `ScreenFeedbackComponent`.
- **Outil d'éditeur associé** : rien relevé par l'exploration.
- **Démos, samples et tests** : démos `Layers2dDemo` (parallaxe, nuages), `FrozenFrameDemo`, `ScreenFeedbackDemo`. Projet : `PixelUiSample` (fondu). Tests : `CasaEngine.Tests/Rendering/` sous-dossiers `CellularLayers/` (8 fichiers), `EffectQuads/` (2), `FrozenFrames/` (3), `ScreenEffects/` (6), `ScreenFeedback/` (4), `ScrollingLayers/` (6) (E7).
- **Fonctionnalité partielle** : rien relevé par l'exploration.
- **Mentions PSX ou décompilation établies** :
  - `CasaEngine/Framework/Rendering/ScrollingLayers/ScrollingLayerService.cs:15` — « This service knows nothing about the PSX fidelity rules (opcode-driven scroll activation, scripted shake, tint walker...) ».
  - `CasaEngine/Framework/Rendering/ScrollingLayers/ScrollingLayerDefinition.cs` — « PSX semi-transparency mode of the layer (ADR-0051...) » (E10, ligne non relevée).
  - `CasaEngine/Framework/Rendering/ScrollingLayers/ScrollingTintDefinition.cs` — champ `PsxSemiTranspar...` (E10, ligne non relevée).
  - `CasaEngine/Framework/Application/Components/ScrollingLayerComponent.cs:306-320` — `switch (tint.PsxSemiTransparency)` avec `Mode0` à `Mode3`.
  - `CasaEngine/Framework/Rendering/CellularLayers/CellularLayerService.cs:6` — « the cellular mode of Alundra's backdrop layers » (nom d'un jeu en clair).
  - `CasaEngine/Framework/Rendering/CellularLayers/CellularLayerService.cs:16` — « knows nothing about the PSX fidelity rules beyond what is transcribed here ».
  - `CasaEngine/Framework/Rendering/CellularLayers/CellularLayerService.cs:481` — « the PSX signed-division rounding correction ».
  - `CasaEngine/Framework/Rendering/CellularLayers/CellularLayerService.cs:257` — commentaire `// Cadence, once per layer per tick, before the cell loop - GraphicManager.cs:988-997.`, au-dessus du code de cadence des lignes 258-262 : référence à un fichier source hors dépôt ; origine non vérifiée (E2).
  - `CasaEngine/Framework/Rendering/CellularLayers/CellularLayerDefinition.cs:43-48` — `PsxSemiTransparency`.
  - `CasaEngine/Framework/Application/Components/CellularLayerComponent.cs:243` — `definition.PsxSemiTransparency`.
  - `CasaEngine/Framework/Rendering/EffectQuads/EffectQuad.cs:8` — « One free PS1 textured quad of a pushed effect frame ».
  - `CasaEngine/Framework/Application/Components/EffectQuadComponent.cs:12` — « through SpriteRendererComponent.DrawPsxQuad ».
  - `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs:14-15` — « it knows nothing about the PSX fidelity rules (16.16 fixed point, channel swap, truncating division, persistence lock, tick-vs-frame cadence...) ».
  - `CasaEngine.Tests/Rendering/CellularLayers/CellularLayerPsxSemiTransparencyTests.cs:17` et `CasaEngine.Tests/Rendering/ScrollingLayers/ScrollingLayerPsxSemiTransparencyTests.cs` — modes de semi-transparence PSX.
  - `CasaEngine.Demos/CasaEngine.Demos.csproj:38` — `<None Update="Content\PsxBackdropLayers\*.png">` : le dossier `CasaEngine.Demos/Content/PsxBackdropLayers/` contient 5 PNG (`none.png`, `mode0.png`, `mode1.png`, `cellsheet.png`, `background.png`) ; aucun fichier de code ne le référence (E7).
  - Le shader `CasaEngine/Content/Shaders/PsxQuad.fx:9` est compté dans S15.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** :
  - `CasaEngine/Framework/Rendering/CellularLayers/CellularLayerService.cs:258-262` — `layer.AnimFrameTimer++; ... layer.AnimFrameCounter++` : cadence par couche et par tick ; voir aussi `CellularLayerState.cs:11` (`animFrameTimer`, `animFrameCounter`), `CellularLayerService.cs:72` et `CellularLayerDefinition.cs:24` (« Number of V-animation phases: phase = (AnimFrameCounter... »).
  - `CasaEngine/Framework/Rendering/ScrollingLayers/ScrollingLayerState.cs:6` — « the original engine's own per-layer accumulators (AnimFrameTimer/... » ; `ScrollingLayerService.cs:31` (`AnimFrameCounter`) ; `CasaEngine/Framework/Application/Components/ScrollingLayerComponent.cs:227` (`state.AnimFrameCounter`, source de l'incrément non vérifiée).
  - `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs:250` — « `frames` calls of `Update`, whatever the elapsed time they are given » : durée exprimée en nombre d'appels `Update` ; surcharge `StartFadeFrames` (lignes 258, 272) ; champ `_fadeFrameCount` (ligne 32).
  - `CasaEngine/Framework/Application/Components/EffectQuadComponent.cs:17-18` — « a fixed time step that ran several updates per drawn frame would queue it several times ».
  - `CasaEngine/Framework/Rendering/EffectQuads/EffectQuadService.cs:9-11` — « a frame in which the DLL pushes nothing draws the previous one again » : une frame poussée à chaque rendu.
  - `CasaEngine/Framework/Rendering/FrozenFrames/FrozenFrameService.cs:11` — « the one of the `Draw` of the previous tour ».
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Framework/Rendering/ScreenFeedback/ScreenFeedbackService.cs` et `CasaEngine/Framework/Rendering/FrozenFrames/FrozenFrameService.cs` : deux services qui conservent l'image précédente de la vue.
  - `CasaEngine/Framework/Rendering/ScrollingLayers/ScrollingLayerService.cs` et `CasaEngine/Framework/Rendering/CellularLayers/CellularLayerService.cs` : le code dit lui-même « a parallel pair, not an extension » (`CellularLayerService.cs:12-14`) ; pas un doublon déclaré.
  - `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs` et `CasaEngine/Framework/Rendering/ScreenFeedback/ScreenFeedbackService.cs` : noms voisins, rôles différents (fondu en couleur contre passe d'effet).
- **Limites de lecture** : `ScreenFeedbackAction`, `ScreenFeedbackPlanner`, `FrameRetention`, `FrameCapturePlanner`, `FrozenFrameCaptureState` : lus par nom. Les composants de dessin n'ont été lus qu'aux lignes PSX. Source de `GraphicManager.cs:988-997` : hors dépôt, non ouverte.
- **Sources** : E1 (§19, transversal), E2 (§11, §12, §13, §14), E7, E10.

## S19 — Particules

- **Périmètre** : `CasaEngine/Framework/Particles/` (19 fichiers : `Authoring/`, `Runtime/`, `Rendering/`, `Serialization/`) : définitions d'effets (émetteurs, modules, courbes, dégradés), émission et mise à jour runtime, extraction des paquets de rendu triés. Autres types nommés : `ParticleBurst`, `ParticleEmissionModule`, `ParticleShapeModule`, `ParticleInitialModule`, `ParticleSimulationModule`, `ParticleRendererModule`, `ParticleFlipbookModule`, `ParticleShapeSampler`.
- **Types d'entrée** :
  - `CasaEngine/Framework/Particles/Authoring/ParticleEffectAsset.cs` — `ParticleEffectAsset : ObjectBase` — asset d'effet (`CurrentVersion = 2`).
  - `CasaEngine/Framework/Particles/Authoring/ParticleEmitterDefinition.cs` — `ParticleEmitterDefinition` et ses modules — modules d'émetteur ; `FramesPerSecond` (ligne 315).
  - `CasaEngine/Framework/Particles/Authoring/FloatCurve.cs` — `FloatCurve`.
  - `CasaEngine/Framework/Particles/Authoring/ColorGradient.cs` — `ColorGradient`.
  - `CasaEngine/Framework/Particles/Runtime/ParticleEmitterRuntime.cs` — `ParticleEmitterRuntime` (sealed) — tableau de `Particle`, émission, flipbook.
  - `CasaEngine/Framework/Particles/Runtime/ParticleRuntimeInstance.cs` — `ParticleRuntimeInstance` (sealed) — instance d'effet, matrice monde, bornes.
  - `CasaEngine/Framework/Particles/Rendering/ParticleRenderPacketExtractor.cs` — `ParticleRenderPacketExtractor` (statique) — extrait les `ParticleRenderPacket`.
  - `CasaEngine/Framework/Particles/Rendering/ParticleRenderPacketSorter.cs` — `ParticleRenderPacketSorter` (statique) — tri des paquets.
  - `CasaEngine/Framework/Particles/Serialization/ParticleEffectAssetJsonSerializer.cs` — `ParticleEffectAssetJsonSerializer` (statique).
  - `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs` — `ParticleRendererComponent` (sealed, ligne 13) — nom seul ; base non vérifiée.
- **Composants d'entité exposés** : `ParticleSystemComponent` (`SceneComponent`, nom seul) ; `ParticleRendererComponent` (composant de dessin, ci-dessus). Aucun composant dans `Particles/` ; `ParticleEffectAsset : ObjectBase` est un asset.
- **Outil d'éditeur associé** (E5, fiche « Particles ») :
  - Libellé : « Particle Inspector » (`ParticleAssetInspectorPanel.cs` ligne 460) ; « No particle asset loaded. » ; « Open a .particle asset from the Content Browser. »
  - Classes : `Controls/ParticleAssetInspectorPanel.cs`, `Controls/ParticlePreviewViewport.cs`, `Runtime/Overlays/EditorParticle*.cs`.
  - Extension : `.particle`, ouverture par `TryOpenParticleAsset` (`GameEditor.cs` ligne 6170, route ligne 5408). Création : menu dossier du Content Browser et option `--create-particle-asset`.
  - Libellés : « Add Emitter », « Add Burst », « Add Key », « Add Color », « Add Alpha », « Add Particle System Component » (`EntitiesPanel.cs` ligne 621).
  - Undo/redo : oui, historique et smoke test (`--particle-undo-redo-smoke`, `EditorAutomationOptions.cs` ligne 263). Sauvegarde : `SaveDirtyParticleInspectors`. Raccourcis : aucun vu.
- **Démos, samples et tests** : démo `ParticleSystemDemo` (feu additif, étincelles, fumée). Projet : `SpriteCutsceneSample` (`.particle`). Tests : `CasaEngine.Tests/Particles/` (18 fichiers) (E7).
- **Fonctionnalité partielle** : rien relevé par l'exploration.
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** :
  - `CasaEngine/Framework/Particles/Runtime/ParticleEmitterRuntime.cs:537` — `int frameAdvance = (int)MathF.Floor(safeAgeSeconds * flipbook.FramesPerSecond);` : E2 conclut que le flipbook avance en secondes fois images par seconde, donc que la durée est en secondes ; « frames » désigne les images d'un flipbook. `ParticleRendererComponent.cs:280-282` (`FlipbookFrameIndex`) : indice d'image d'atlas, pas une unité de temps (E1).
- **Doublons candidats (à confirmer)** : aucun propre à ce système. E2 rapproche `ParticleRenderPacketSorter` de `SortKeyGenerator` (compté dans S15).
- **Limites de lecture** : modules et sérialiseur non lus en détail ; `ParticleShapeSampler.cs` non ouvert. Le lien entre `ParticleRenderPacketExtractor` et le dessin réel (qui l'appelle) : non vérifié.
- **Sources** : E1 (§3, §19), E2 (§16), E5 (fiche 11), E7.

## S20 — Audio

- **Périmètre** : `CasaEngine/Framework/Audio/` (91 fichiers `.cs` : 23 directs ; `Backends/` 4, `Decoding/` 4, `Effects/` 8, `Mixing/` 12, `Output/` 2 plus `Output/OpenAl/` 7, `Psx/` 7, `Software/` 7, `Spatial/` 9, `Streaming/` 8). E3 distingue huit ensembles : (1) service et voix, sans type MonoGame (`AudioService.cs:14`), pool de voix, bus, fondus, listeners ; (2) backends (MonoGame avec `DynamicSoundEffectInstance`, plafond de 256 sources OpenAL, `DefaultVoiceCapacity = 64`, streaming de 8000 à 48000 Hz ; logiciel ; nul) ; (3) sortie native OpenAL sur un thread dédié, device propre, callback `AL_SOFT_callback_buffer` ou 4 tampons ; (4) mixeur logiciel avec file de commandes vers le thread audio, et SPU PlayStation logiciel (« 512 KB of SPU RAM, 24 ADPCM voices », ADPCM, reverb, interpolation, enveloppe ADSR) ; (5) effets DSP (biquad, compresseur, ducking, limiteur, réverbération) ; (6) décodage WAV, OGG, ADPCM et streaming, lecteur de musique ; (7) graphe de bus, instantané et asset `.audioMixer` ; (8) spatialisation (atténuation par distance, Doppler, pose du listener, binding de paramètres). Le choix du backend suit la variable `CASAENGINE_AUDIO_BACKEND`, puis le réglage projet, puis `DefaultKind = Software` (`AudioBackendSelection.cs`, ADR-0055). Extensions : `.wav` (`SoundAsset.cs:51`, `AudioClipLoader.cs:12,18`, `SoundEffectLoader.cs:26`), `.ogg` (`AudioClipLoader.cs:13,18,25`), `.audioMixer` (`ProjectAudioMixer.cs:8`, `AudioMixerAssetLoader.cs:11`). Autres types nommés : `AudioVoiceParameters`, `AudioVoiceHandle`, `AudioVoiceState`, `MusicPlayer`, `StreamingWorker`, `PcmAudioClip`, `SoundAsset`, `AudioMixer`, `AudioBus`, `AudioMixerSnapshot`, `AudioMixerAssetApplier`, `ProjectAudioMixer`, `NullAudioBackend`, `PsxSpuPort`, `PsxSpuReverb`, `IPsxSpuHost`.
- **Types d'entrée** :
  - `CasaEngine/Framework/Audio/AudioService.cs` — `AudioService : IDisposable` — pool de voix, bus, fondus, listeners (lu lignes 1-70).
  - `CasaEngine/Framework/Audio/IAudioBackend.cs` — `IAudioBackend : IDisposable` — contrat plateforme : `Play`, `SetParameters`, `CreateStreamingVoice`, `SubmitBuffer` ; « The contract is 2D only ».
  - `CasaEngine/Framework/Audio/AudioBackendSelection.cs` — `AudioBackendSelection.Resolve` — choix du backend (lu en entier).
  - `CasaEngine/Framework/Audio/Backends/MonoGameAudioBackend.cs` — `MonoGameAudioBackend : IAudioBackend` — slots préalloués, `SoundEffectInstance`.
  - `CasaEngine/Framework/Audio/Backends/SoftwareAudioBackend.cs` — `SoftwareAudioBackend` (ligne 43) — backend logiciel (implémente aussi `IStereoVoiceBackend`, `IPsxSpuHost`, `IAudioBusBackend`, `IAudioMeteringBackend`, `IAudioVoiceModulationBackend`, `IAudioStreamPositionBackend`), mixeur `SoftwareMixer` (ligne 108), hôte de SPU (lignes 485-521).
  - `CasaEngine/Framework/Audio/Output/OpenAl/OpenAlAudioOutput.cs` — `OpenAlAudioOutput : IAudioOutput` (interne) — thread dédié, device propre, `DefaultBufferCount = 4` (lu lignes 14-26).
  - `CasaEngine/Framework/Audio/Software/SoftwareMixer.cs` — `SoftwareMixer` (interne) — mixeur logiciel.
  - `CasaEngine/Framework/Audio/Psx/PsxSpu.cs` — `PsxSpu` (public) — cœur SPU : « Software PlayStation SPU core (tasks T4.1 and T4.2): 512 KB of SPU RAM, 24 ADPCM voices » (lignes 4-12).
  - `CasaEngine/Framework/Audio/Effects/AudioEffect.cs` — `AudioEffect` (abstrait) — `Process(ref EffectDspState, Span<float>, frameCount, sampleRate)` (ligne 49).
  - `CasaEngine/Framework/Audio/Mixing/AudioMixerAsset.cs` — `AudioMixerAsset : ObjectBase` — asset `.audioMixer`.
- **Composants d'entité exposés** : `AudioListenerComponent` et `SoundEmitterComponent` (`SceneComponent`, noms seuls). `AudioSystemComponent` (`CasaEngine/Framework/Application/Components/AudioSystemComponent.cs`, ligne 20) est le seul point d'entrée audio du périmètre de E1 ; base non vérifiée.
- **Outil d'éditeur associé** (E5, fiches « Audio (profiler) », « Audio Mixer », « Sound ») :
  - « Audio » (profiler) : `panel_audio_profiler`, classe `Controls/AudioProfilerPanel.cs` (modèle `AudioProfilerModel.cs`) ; ouverture par `Windows > Audio` (`OpenAudioProfilerPanel`, `GameEditor.cs` ligne 2674) ; lecture seule, non vérifié au-delà ; libellé « n/a » (`AudioProfilerModel.cs` ligne 202).
  - « Audio Mixer » : classes `Controls/AudioMixerPanel.cs`, `Controls/AudioMixerBusDetailView.cs`, `Controls/AudioMixerGestureTracker.cs`, `Inspector/SoundBusValueEditor.cs` ; libellés « Live: changes are applied to the mixer », « Effects, sends and ducking: software backend only », « Stop play mode to edit the mixer », « Add bus », « New effect », « Add effect », « New send to » ; extension `.audioMixer`, ouverture par `TryOpenAudioMixerAsset` (`GameEditor.cs` ligne 6077, route ligne 5410), menu de dossier « Create Audio Mixer » ; sauvegarde `SaveDirtyAudioMixers` ; undo/redo non vérifié (éditions bloquées en mode Play) ; raccourcis : aucun vu.
  - « Sound » : « Sound Inspector » (`SoundAssetInspectorPanel.cs` ligne 533), « Add variation file » (ligne 435) ; classes `Controls/SoundAssetInspectorPanel.cs`, `AudioEnvelopeControl.cs`, `AudioMeterControl.cs`, `AudioLevelHistory.cs`, `WaveformEnvelopeSource.cs`, `Runtime/EditorAudioPreviewPlayer.cs` ; extension `.sound`, ouverture par `TryOpenSoundAsset` (`GameEditor.cs` ligne 5724, route ligne 5409), menu de dossier « Create Sound » ; sauvegarde `SaveDirtySoundInspectors` ; undo/redo non vérifié (`--document-undo-smoke` cite le son, `EditorAutomationOptions.cs` ligne 267) ; commandes distantes `sound.create`, `sound.get`, `sound.save`, `sound.set_property`.
- **Démos, samples et tests** : démo `AudioDemo` (+ `AudioDemo.Hud.cs`, `AudioDemo.Stress.cs`) : effets, boucles, musique en fondu, bus Master, Sfx et Music, effets, boucle spatiale ; `CutsceneGesturesDemo` (`PlaySoundCutsceneActionData`). Projets : `CutsceneAudioLifetimeSample` (durée de vie des sons, ADR-0161), `VideoAudioSample`, `PixelUiSample` (`.sound`), `SampleProject` (`Audio/`). Tests : `CasaEngine.Tests/Audio/` (108 fichiers, dont `Output/` 5, `Psx/` 5, `Software/` 23, `Spatial/` 11) (E7).
- **Fonctionnalité partielle** :
  - `CasaEngine/Framework/Assets/Loaders/SoundEffectLoader.cs:23` — `[Obsolete("Use AudioClipLoader, which produces a backend neutral PcmAudioClip (ADR-0055).")]` ; non enregistré dans `AssetLoaderRegistry.cs`.
  - `CasaEngine/Framework/Audio/Psx/PsxSpu.cs:306, 373, 427, 475` — commentaires `AMBIGUOUS (psx-spx)` : lacune documentée de la spécification, valeur choisie par convention (« the initial timer and noise level are not specified (both zero) ») ; pas un `TODO`.
  - `NotSupportedException` volontaires : `CasaEngine/Framework/Audio/Decoding/WavDecoder.cs:100, 110, 274, 300` ; `Audio/Streaming/WavStreamReader.cs:222, 228, 234, 241` ; `Audio/Decoding/OggDecoder.cs:47` (plus de deux canaux) ; `Audio/Streaming/BoundedReadStream.cs:126, 128` et `WindowedReadStream.cs:157, 159` (`SetLength` et `Write`, flux en lecture seule).
  - Aucun `NotImplementedException` ni `TODO` dans le périmètre de E3. Corps de `NullAudioBackend` non lu.
- **Mentions PSX ou décompilation établies** :
  - `CasaEngine/Framework/Audio/AudioService.cs:1562` — « Creates the PlayStation SPU on a backend that hosts one (IPsxSpuHost, the software backend) ».
  - `CasaEngine/Framework/Audio/AudioService.cs:1580` — « Audio: SPU unavailable, the audio backend does not host the PlayStation SPU. »
  - `CasaEngine/Framework/Audio/Backends/SoftwareAudioBackend.cs:485` — « Creates the one live SPU (IPsxSpuHost) ».
  - `CasaEngine/Framework/Audio/Software/SoftwareMixer.cs` — « the pulled PlayStation SPU source » (E10, ligne non relevée).
  - `CasaEngine/Framework/Audio/Software/PsxSpuSource.cs` — identifiant `PsxSpuSource` et dossier d'usage `Psx` (E10 : 43 lignes du motif `psx`) ; lignes non relevées.
  - `CasaEngine/Framework/Audio/Psx/PsxSpu.cs:4` — « Software PlayStation SPU core ».
  - `CasaEngine/Framework/Audio/Psx/PsxSpu.cs:6-7` — « Written from the psx-spx description of the SPU (https://psx-spx.consoledev.net/soundprocessingunitspu/ and ... https://psx-spx.consoledev.net/cdromformat/) » : spécification matérielle communautaire citée en source.
  - `CasaEngine/Framework/Audio/Psx/PsxSpu.cs:12` — « formula only (psx-spx sections "Volume and ADSR Generator" ...) ».
  - `CasaEngine/Framework/Audio/Psx/PsxSpu.cs:306` (aussi 373, 427, 475) — `AMBIGUOUS (psx-spx)`.
  - `CasaEngine/Framework/Audio/Psx/` — `PsxSpuPort.cs`, `PsxSpuReverb.cs`, `PsxSpuInterpolation.cs`, `PsxSpuHardwareTables.cs`, `PsxSpuDefaultReverbFir.cs`, `IPsxSpuHost.cs` : identifiants `Psx` (E10 compte des lignes par fichier ; lignes non relevées).
  - `CasaEngine.Editor/Controls/AudioProfilerModel.cs` — `using CasaEngine.Framework.Audio.Psx;` (E10, ligne non relevée).
  - `CasaEngine.Tests/Audio/Psx/PsxSpuTests.cs:7` — « Synthetic tests of the PlayStation SPU core. Expected values are recomputed here from the psx-spx formulas ».
  - `CasaEngine.Tests/Audio/Psx/PsxSpuTests.cs:8` — « synthetic hardware tables defined in this file (no table of the real hardware is used or shipped) ».
  - `CasaEngine.Tests/Audio/Psx/PsxSpuTests.cs:12` — « Synthetic ADPCM filter coefficients (1/64 units), deliberately not the hardware ones. »
  - `CasaEngine.Tests/Audio/Psx/PsxSpuDefaultTablesTests.cs:8` — lien vers `https://psx-spx.consoledev.net/cdromformat/`.
  - `CasaEngine.Tests/Audio/Psx/PsxSpuEnvelopeTests.cs:7` — « psx-spx formulas (https://psx-spx.consoledev.net/soundprocessingunitspu/) ».
  - `CasaEngine.Tests/Audio/Psx/PsxSpuReverbTests.cs:7` — « expectations come from a model written here from the psx-spx "Reverb ».
  - `CasaEngine.Demos/Demos/AudioDemo.cs:12` — `using CasaEngine.Framework.Audio.Psx;` ; ligne 172 : `private PsxSpuPort _spuPort;`.
  - `CasaEngine.Demos/Demos/AudioDemo.Stress.cs:187` — « filters from psx-spx, formula reverb FIR, no Gaussian table ».
  - `CasaEngine.Demos/Demos/AudioDemo.Hud.cs:12` — `using CasaEngine.Framework.Audio.Psx;`.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** :
  - `CasaEngine/Framework/Audio/Psx/PsxSpu.cs:388` et `:433` — `var advance = _counter[v] >> 12;` et `((_noiseLevel >> 15) ^ (_noiseLevel >> 12) ^ ...` : décalages de 12 bits relevés par E10 (liste brute de motifs de virgule fixe) ; E3 note que `frameCount` et `LoopStartFrame` désignent des frames audio (échantillons), pas une unité de temps d'animation.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Framework/Audio/Backends/MonoGameAudioBackend.cs` et `CasaEngine/Framework/Audio/Backends/SoftwareAudioBackend.cs` : deux backends du même contrat `IAudioBackend`, voulus par `AudioBackendSelection`.
  - `CasaEngine/Framework/Audio/Backends/MonoGameAudioClip.cs` et `CasaEngine/Framework/Audio/PcmAudioClip.cs` : deux `IAudioClip` ; `PcmAudioClip` est « backend neutral ».
  - `CasaEngine/Framework/Audio/Output/OpenAl/OpenAlStream.cs` et `OpenAlRefillLoop.cs` : deux chemins de remplissage (callback contre tampons en file), mode dual de `OpenAlAudioOutput` (ADR-0133).
  - `CasaEngine/Framework/Audio/Psx/PsxSpu.cs` et `CasaEngine/Framework/Audio/Software/PsxSpuSource.cs` : cœur et source de mixage du même SPU.
  - `CasaEngine/Framework/Audio/Psx/PsxSpuReverb.cs` et `CasaEngine/Framework/Audio/Effects/ReverbEffect.cs` : une réverbération matérielle émulée et une réverbération DSP.
  - `CasaEngine/Framework/Audio/Decoding/WavDecoder.cs` et `CasaEngine/Framework/Audio/Streaming/WavStreamReader.cs` : deux lecteurs du même format WAV.
  - `CasaEngine/Framework/Assets/Loaders/AudioClipLoader.cs` et `CasaEngine/Framework/Assets/Loaders/SoundEffectLoader.cs` : deux chargeurs WAV ; doublon obsolète ; usage de `SoundEffectLoader` ailleurs dans le dépôt non vérifié.
  - `CasaEngine/Framework/Audio/Mixing/AudioMixer.cs` et `CasaEngine/Framework/Audio/Software/SoftwareMixer.cs` : graphe logique et mixeur sur le thread audio.
  - `CasaEngine.Editor/Controls/AudioProfilerPanel.cs` et `CasaEngine.Editor/Controls/AudioMixerPanel.cs` : deux panneaux audio, à confirmer comme distincts (E5).
- **Limites de lecture** : la plupart des corps de `Assets/Loaders/*`, `Audio/Psx/*`, `Audio/Software/*`, `Audio/Mixing/*` (sauf `ProjectAudioMixer`), `Audio/Spatial/*` et `Audio/Streaming/*` (sauf `MusicPlayer`) n'ont pas été lus. `AudioService.cs` lu lignes 1-70, `IAudioBackend.cs` lignes 1-80, `ProjectAudioMixer.cs` lignes 1-40. Corps de `NullAudioBackend` et `OpenAlNative` non lus. Rien dans le périmètre de E3 ne mentionne de décompilation ni de rétro-ingénierie.
- **Sources** : E1 (§19), E3 (§9 à §16), E5 (fiches 7, 13, 14), E7, E10.

## S21 — Vidéo MDEC

- **Périmètre** : `CasaEngine/Framework/Video/` (6 fichiers) et `CasaEngine/Framework/Video/Mdec/` (3 fichiers). Lit un conteneur `.mdecvideo` (format propre, décodage MDEC en RGBA) et l'affiche dans une texture à partir du temps écoulé (ADR-0128). Le nom MDEC apparaît aussi dans `CasaEngine/Framework/Configuration/Constants.cs`, `Assets/AssetLoaderRegistry.cs`, `UI/Backend/MonoGame/Assets/CasaUIAssetProvider.cs` (E10).
- **Types d'entrée** :
  - `CasaEngine/Framework/Video/MdecVideoAsset.cs` — `MdecVideoAsset` (sealed) — en-tête et table des offsets seulement (ADR-0128).
  - `CasaEngine/Framework/Video/MdecVideoAssetLoader.cs` — `MdecVideoAssetLoader : IAssetLoader` (sealed).
  - `CasaEngine/Framework/Video/MdecVideoPlayer.cs` — `MdecVideoPlayer : IUIVideo` (sealed) — lit les frames via `FileStream`, décode, copie dans une `Texture2D`.
  - `CasaEngine/Framework/Video/Mdec/MdecBitstreamDecoder.cs` — `MdecBitstreamDecoder` (statique) — premier étage (BS, versions 1 à 3).
  - `CasaEngine/Framework/Video/Mdec/MdecFrameDecoder.cs` — `MdecFrameDecoder` (statique) — second étage (mots MDEC vers RGBA).
  - `CasaEngine/Framework/Video/Mdec/MdecBitReader.cs` — `MdecBitReader` — lecteur de bits, signature vue seulement.
  - `CasaEngine/Framework/Scene/Entities/Components/VideoSpriteComponent.cs` — `VideoSpriteComponent` — « Draws a catalogued MDEC video (ADR-0128) as a sprite » (`SceneComponent`).
- **Composants d'entité exposés** : `VideoSpriteComponent` (`SceneComponent`). `MdecVideoPlayer` est un `IUIVideo` (interface MGUI), pas un composant.
- **Outil d'éditeur associé** : rien relevé par l'exploration.
- **Démos, samples et tests** : aucune démo de `CasaEngine.Demos`. Projets : `VideoSample`, `VideoAudioSample` (vidéo avec piste sonore, ADR-0162), `VideoSpriteSample`, `VideoSpriteExitSample`, `VideoCameraTrackSample`. Tests : `CasaEngine.Tests/Video/` (26 fichiers : vidéo MDEC, sprites vidéo, caméra, son), dont des tests GPU (E7).
- **Fonctionnalité partielle** : rien relevé par l'exploration.
- **Mentions PSX ou décompilation établies** :
  - `CasaEngine/Framework/Video/Mdec/MdecBitstreamDecoder.cs:15-16` — « Written from the public psx-spx description of the BS formats (https://psx-spx.consoledev.net/cdromfileformats/, ...) ».
  - `CasaEngine/Framework/Video/Mdec/MdecFrameDecoder.cs:11` — « Written from the public psx-spx description of the MDEC and from the engine's own specification. »
  - E2 : aucune mention de décompilation ni de rétro-ingénierie ; ce sont des spécifications publiques.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** :
  - `CasaEngine/Framework/Video/MdecVideoPlayer.cs:22-23` — « the time handed to Advance is summed in integer ticks. Frame k is shown while the elapsed time is in [k, k + 1) periods » ; lignes 104-105 et 260-262 : calcul de la frame à partir du temps. Unité : ticks, pas frames (E2).
- **Doublons candidats (à confirmer)** : aucun relevé pour ce système (les rapprochements entre projets vidéo sont dans S33).
- **Limites de lecture** : en-têtes de 3 fichiers seulement ; `MdecBitReader.cs` par signature. L'élément UI qui utilise `MdecVideoPlayer` est hors périmètre de E2 : non vérifié. Les tests Video n'ont pas été ouverts.
- **Sources** : E2 (§17), E7, E10.

## S22 — Cutscenes

- **Périmètre** : `CasaEngine/Framework/Cutscenes/` (53 fichiers : 52 directs, 1 dans `Serialization/`) ; `CasaEngine.EditorServices/Cutscenes/CutscenePreviewSettings.cs` ; `CutsceneBindingComponent` (E1). `CutsceneDirector` joue un `CutsceneAsset` (liste d'actions typées `CutsceneActionData`), exécute chaque action par des coroutines générées par `CutsceneActionCoroutineFactory`, publie des notifications d'événements et d'actions. 47 sous-classes `*CutsceneActionData` (liste vérifiée par `rg`) et 34 constantes de noms d'action dans `CutsceneActionTypes`. Autres types nommés : `WaitCutsceneActionData`, `WaitFramesCutsceneActionData`, `MoveToCutsceneActionData`, `PlayClipCutsceneActionData`, `RepeatCutsceneActionData`, `ParallelCutsceneActionData`, `SequenceCutsceneActionData`, `ExitOnInputCutsceneActionData`, `UnknownCutsceneActionData`, `CutsceneRoleBindings`, `CutsceneDebugSnapshot`, `CutsceneValidationResult`.
- **Types d'entrée** :
  - `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs` — `CutsceneDirector` — pilote la lecture ; deux modes d'horloge : celui du monde, ou une « horloge de jeu » (`StepsPerSecond`, `Step`, ADR-0304) avec son propre `CoroutineManager` ; `PlayElapsedFrames` (lu lignes 1-80).
  - `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs` — `CutsceneActionCoroutineFactory` (interne) — une coroutine par type d'action ; cas `WaitFrames` (ligne 157), `FadeScreenFrames` (lignes 170-194) lus par grep.
  - `CasaEngine/Framework/Cutscenes/CutsceneAsset.cs` — `CutsceneAsset : ObjectBase` — asset d'une cutscene ; non lu.
  - `CasaEngine/Framework/Cutscenes/CutsceneActionData.cs` — `CutsceneActionData` (abstrait) — base des données d'action.
  - `CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs` — `CutsceneActionTypes` — 34 constantes (`Wait`, `MoveTo`, `NavigateTo`, `Sequence`, `Parallel`, `PlaySound`, `PlayMusic`, `FadeScreen`, `WaitFrames`, `FadeScreenFrames`, `PlayClip`, `FaceEntity`, `RestoreTransform`...).
  - `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs` — `CutsceneValidator` (statique) — valide chaque action, produit un `CutsceneValidationResult` (`Severity`, `Path`, `Message`).
  - `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs` — `CutsceneAssetJsonSerializer` — sérialisation JSON ; non lue.
  - `CasaEngine/Framework/Cutscenes/CutsceneInputWatch.cs` — `CutsceneInputWatch` — surveillance d'entrées pendant la lecture, avec un mapping séparé de celui du jeu.
  - `CasaEngine/Framework/Cutscenes/CutsceneRoles.cs` — `CutsceneRoles` — rôles ; `_roleBindings` dans le director, non lu en détail.
  - `CasaEngine.EditorServices/Cutscenes/CutscenePreviewSettings.cs` — `CutscenePreviewSettings` — écrit `cutscene-preview.editor.json` (ligne 14, écriture ligne 144).
- **Composants d'entité exposés** : `CutsceneBindingComponent` (`EntityComponent`, `CutsceneBindingComponent.cs:20`). Aucun `EntityComponent` dans `Cutscenes/` (E4).
- **Outil d'éditeur associé** (E5, fiche « Cutscene ») :
  - Libellés : « Cutscene Timeline » (`panel_cutscene_timeline`, `GameEditor.cs` ligne 2794) ; « Cutscene Inspector » (`CutsceneAssetInspectorPanel.cs` ligne 2518) ; « No cutscene asset loaded. » ; « Open a .cutscene asset from the Content Browser. »
  - Classes : `Controls/CutsceneTimelinePanel.cs`, `Controls/CutsceneOutlinerPanel.cs` (+ `.Drag.cs`, `.Automation.cs`), `Controls/CutsceneDetailsPanel.cs`, `Controls/CutsceneAssetInspectorPanel.cs`, `Controls/Cutscenes/CutsceneTimelineControl.cs`, `Controls/Cutscenes/CutsceneActionMenu.cs`, `Runtime/CutscenePreviewSession.cs`.
  - Extension : `.cutscene`, ouverture par `TryOpenCutsceneAsset` (`GameEditor.cs` ligne 6282, route ligne 5411).
  - Menu d'action : « Ungroup », « Move up », « Move down », « Cut », « Copy », « Paste », « Duplicate », « Delete », « Add », « Add here », « Wrap in » (`CutsceneActionMenu.cs` lignes 41-172). Barre : « Sound: on » ou « Sound: off », « View: 2D » ou « View: 3D », « World camera: off », transport « Play », « Stop » ; états « Paused », « Playing », « Stopped » ; coin de timeline « Rows » (`CutsceneTimelinePanel.cs` ligne 182).
  - Raccourcis : Espace, Début (`Keys.Home`), Fin (`Keys.End`), Gauche, Droite (`CutsceneTimelinePanel.cs` lignes 655-667) ; Alt+Gauche et Alt+Droite (`CutsceneTimelineControl.cs` lignes 53-54) ; Échap (annule le glisser) et Suppr (`CutsceneOutlinerPanel.Drag.cs` lignes 155-160).
  - Undo/redo : `CutsceneEditOperation.cs`, `CutsceneTimelineAutomationOperations.cs` ; historique non vérifié dans le détail. Sauvegarde : `SaveDirtyCutsceneInspectors`.
- **Démos, samples et tests** : démos `CutsceneMoveToDemo`, `CutsceneNavigateToDemo`, `CutsceneRolesDemo`, `CutsceneGesturesDemo`, `CutsceneManualClockDemo` (horloge avancée à 15 pas par seconde). Projets : `CutsceneAudioLifetimeSample`, `SpriteCutsceneSample`, `TimedScreenSample`, `SkinnedAnimationSample` (cutscene à rôles) ; les projets vidéo portent des `.cutscene`. Tests : `CasaEngine.Tests/Cutscenes/` (45 fichiers), `CasaEngine.Tests/EditorServices/Cutscenes/` (36) (E7).
- **Fonctionnalité partielle** :
  - `CasaEngine.Editor/Controls/Cutscenes/CutsceneActionMenu.cs:117, 139, 172` — `menu.AddButton("Add", _ => { })`, « Add here », « Wrap in » : gestionnaire vide ; probablement des entrées de sous-menu, non vérifié (E5).
  - `CasaEngine/Framework/Cutscenes/UnknownCutsceneActionData.cs:3` — type de repli ; comportement non lu.
  - Aucun `NotImplementedException`, `TODO` ni `[Obsolete]` dans `Cutscenes/` (E4).
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration (aucune mention PSX, PlayStation ni décompilation dans le dossier, E4).
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** :
  - `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs:178` — `public long PlayElapsedFrames { get; private set; }` ; lignes 613-617 : `PlayElapsedFrames++`, puis `PlayElapsedSeconds = PlayElapsedFrames / StepsPerSecond`.
  - `CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs:16-17` — `WaitFrames`, `FadeScreenFrames`.
  - `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:157` — `yield return new WaitForFrames(waitFramesAction.Frames.Value);`.
  - `CasaEngine/Framework/Cutscenes/WaitFramesCutsceneActionData.cs:7` et `FadeScreenFramesCutsceneActionData.cs:13` — actions exprimées en frames.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Framework/Cutscenes/WaitCutsceneActionData.cs` (secondes) et `CasaEngine/Framework/Cutscenes/WaitFramesCutsceneActionData.cs` (frames).
  - `CasaEngine/Framework/Cutscenes/FadeScreenCutsceneActionData.cs` et `CasaEngine/Framework/Cutscenes/FadeScreenFramesCutsceneActionData.cs`.
  - `CasaEngine.Editor/Controls/CutsceneDetailsPanel.cs` et `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs` (E5).
  - `CasaEngine.Editor/Controls/Cutscenes/CutsceneTimelineControl.cs` et `CasaEngine.Editor/Controls/CutsceneTimelinePanel.cs` (E5).
- **Limites de lecture** : `CutsceneDirector.cs` lu lignes 1-80 ; `CutsceneActionCoroutineFactory.cs` lu par grep ; les 47 classes `*ActionData` et `Serialization/` non ouvertes. Fonctionnement de `Step` (ADR-0304) : vu dans l'en-tête seulement. Implémentation de chaque action dans la fabrique : non vérifié (seules `WaitFrames` et `FadeScreenFrames` vues). Les types de `Controls/Cutscenes/` et `Controls/Timeline/` ne sont lus que par recherche ciblée.
- **Sources** : E1 (§3), E4 (§11), E5 (fiche 10), E6 (§1), E7.

## S23 — Dialogue et polices bitmap

- **Périmètre** : `CasaEngine/Framework/Dialogue/` (15 fichiers : `Assets` 1, `Presentation` 2, `Runtime` 6, `Serialization` 1, `UI` 1, `Yarn` 4), `CasaEngine/Framework/Assets/Fonts/` (2 fichiers) et `Assets/Loaders/BitmapFontLoader.cs`, `CasaEngine.Compiler/Dialogue/YarnDialogueCompiler.cs`. `DialogueService` tient l'état de la boîte de dialogue (fermée, ouverte, en attente de choix) ; `YarnDialogueRunner` exécute un script Yarn (bibliothèque `global::Yarn`). Extensions : `.fnt` (`BitmapFontLoader.cs:50`, `BitmapFontDescriptor.cs:4,20,66-67`), `.png` (`BitmapFontDescriptor.cs:66`), `.yarn` (lu par `YarnDialogueCompiler.cs:24`). Autres types nommés : `YarnCommandLine`, `DialogueScreen : XamlUIScreenBase` (`Dialogue/UI/DialogueScreen.cs`, non lu), `YarnDialogueCompilationResult`.
- **Types d'entrée** :
  - `CasaEngine/Framework/Dialogue/Runtime/DialogueService.cs` — `DialogueService : IDialoguePresenter` — `TryOpen`, `ShowLine`, `ShowChoices` (lève `ArgumentException` si la liste est vide), événements `StateChanged`, `PresentationChanged`, `ChoiceSelected` (lu lignes 1-70).
  - `CasaEngine/Framework/Dialogue/Yarn/YarnDialogueRunner.cs` — `YarnDialogueRunner` — handlers de commandes `<<command>>` (`AddCommandHandler`), `UnhandledCommand`, `VariableStorage` persistant entre dialogues, `LocaleCode` par défaut `"en"` (lu lignes 1-60).
  - `CasaEngine/Framework/Dialogue/Presentation/IDialoguePresenter.cs` — `IDialoguePresenter` — interface de présentation (déclaration lue).
  - `CasaEngine/Framework/Dialogue/Assets/DialogueAsset.cs` — `DialogueAsset : ObjectBase` — asset de dialogue ; non lu en détail.
  - `CasaEngine/Framework/Dialogue/Serialization/DialogueAssetJsonSerializer.cs` — `DialogueAssetJsonSerializer` — non lu.
  - `CasaEngine/Framework/Dialogue/Yarn/YarnLineTextParser.cs` — `YarnLineTextParser` — non lu.
  - `CasaEngine/Framework/Dialogue/Runtime/DialogueMarkupAttribute.cs` — `DialogueMarkupAttribute` — non lu.
  - `CasaEngine.Compiler/Dialogue/YarnDialogueCompiler.cs` — `YarnDialogueCompiler` — `CompileFile` et `CompileString` appellent `CompilationJob` et `Compiler.Compile` de YarnSpinner.Compiler ; retournent un programme encodé et une table de texte de lignes.
  - `CasaEngine/Framework/Assets/Fonts/BitmapFont.cs` — `BitmapFont : IDisposable` — police bitmap.
  - `CasaEngine/Framework/Assets/Fonts/BitmapFontDescriptor.cs` — `BitmapFontDescriptor` — descripteur `.fnt`.
- **Composants d'entité exposés** : aucun (`DialogueService` n'est pas un composant).
- **Outil d'éditeur associé** : rien relevé par l'exploration.
- **Démos, samples et tests** : démo `UIOverlayDemo` (`DialogueScreen`, `DialogueService`, `YarnDialogueRunner`). Projets : `PixelUiSample` (police bitmap, `.fnt`), `TimedScreenSample` (`Fonts/`). Tests : `CasaEngine.Tests/Dialogue/` (9 fichiers : écran, mise en page), dont `YarnDialogueCompilerTests.cs` et `YarnDialogueRunnerTests.cs` (E6, E7).
- **Fonctionnalité partielle** : aucun `NotImplementedException`, `TODO` ni `[Obsolete]` dans `Dialogue/` (E4). E6 : `YarnDialogueCompiler.CompileString` attrape toute exception et la convertit en diagnostic (lignes 59-69), ce qui masque les erreurs internes du compilateur.
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration. E4 n'a pas cherché les usages de frames dans `Dialogue/`.
- **Doublons candidats (à confirmer)** : aucun relevé (E4 : `DialogueService` et `YarnDialogueRunner` ont des rôles distincts).
- **Limites de lecture** : `Dialogue/Assets/`, `Presentation/`, `Serialization/` et `Yarn/YarnLineTextParser.cs` non lus. Format de sortie de `YarnDialogueCompiler` (`EncodeProgram`) non lu en détail. Appelant de production du compilateur : non vérifié. Les polices bitmap n'ont été vues que par noms et extensions.
- **Sources** : E3 (§4), E4 (§12), E6 (§2), E7.

## S24 — Écrans d'UI

- **Périmètre** : `CasaEngine/Framework/UI/` : 48 fichiers `.cs`, dont 20 directs, `UI/MGUI/` 3, `UI/Backend/` 25 (`Backend/MonoGame/` 15 directs, `Assets/` 3, `Clipping/` 4, `Primitives/` 3). Le 20e fichier direct n'est pas nommé dans les fiches de E4. S'y ajoutent `CasaEngine.EditorServices/ScreenEditor/Session/UIScreenDocumentFileWriter.cs` (réécrit le XAML source avec `File.WriteAllBytes`, lignes 40, 46 ; format `.uiscreen` confirmé par l'option `--open-asset Screens/main-menu.uiscreen` de `Tools/automation-smokes.sh`) et `CasaEngine.AposShapes/` (backend de formes 2D Apos.Shapes). Autres types nommés : `UIScreenActionData`, `UIScreenCommandData`, `UIScreenFocusMarkerData`, `UIScreenActionContext`, `UINavigationInput`, `ViewRenderHost` (interne), `UIScaler`, `UILayer`, `UIFontRegistry`, `ViewMouseViewport`, `MguiViewRuntimeFactory`, `IUIViewRuntime`, `IUIScreen`, `CasaDrawStateController`, `CasaRenderTargetPool`, `CasaTextureCache`, `CasaUIAssetProvider`, `CasaClipManager`, `CasaLegacyShapeRenderer2D`, `CasaAposShapeRenderer2D : IShapeRenderer2D` (`CasaEngine.AposShapes/Framework/UI/Backend/MonoGame/Primitives/CasaAposShapeRenderer2D.cs`, corps non lu).
- **Types d'entrée** :
  - `CasaEngine/Framework/UI/ScreenStack.cs` — `ScreenStack` — pile ordonnée d'`IUIScreen` sur un `UIRoot` ; règle modale `BlocksViewsBelow` ; `IsNavigationSuspended` (ADR-0081) (lu lignes 1-50).
  - `CasaEngine/Framework/UI/GameScreenManager.cs` — `GameScreenManager` — `RegisterFactory(stateName, factory)`, `PushScreen`, `TransitionTo` (lu lignes 1-60 ; `TransitionTo` non lu).
  - `CasaEngine/Framework/UI/UIScreenBase.cs` — `UIScreenBase : IUIScreen` (abstrait) — base des écrans ; non lu.
  - `CasaEngine/Framework/UI/XamlUIScreenBase.cs` — `XamlUIScreenBase : UIScreenBase` (abstrait) — base d'écrans XAML ; non lu.
  - `CasaEngine/Framework/UI/DataDrivenScreen.cs` — `DataDrivenScreen : XamlUIScreenBase` — écran piloté par données ; `IsCommandSuspended`.
  - `CasaEngine/Framework/UI/MGUI/UIScreenLoader.cs` — `UIScreenLoader.Load(desktop, asset, path)` — charge un `MGWindow` depuis un fichier XAML en mode `XamlLoaderMode.Strict`, sans l'enregistrer (lu lignes 1-60).
  - `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs` — `UIScreenAsset : ObjectBase` — enveloppe d'asset d'écran ; non lu.
  - `CasaEngine/Framework/UI/UIRoot.cs` — `UIRoot : IUIViewRuntime` — racine d'UI ; non lu.
  - `CasaEngine/Framework/UI/Backend/MonoGame/CasaDesktopRuntime.cs` — `CasaDesktopRuntime : IMonoGameDesktopBackend` — backend d'exécution ; `TexturedPrimitiveEffect` (`Content/Shaders/TexturedPrimitive.fx`) (lu lignes 1-50).
  - `CasaEngine/Framework/UI/Backend/MonoGame/CasaDrawTransaction.cs` — `CasaDrawTransaction : IMonoGameDrawContext` — transaction de dessin (déclaration et deux `TODO` lus).
- **Composants d'entité exposés** : aucun dans `UI/` (E4). `UI/WorldUIComponent.cs:15` — `WorldUIComponent : IDisposable` n'est pas un `EntityComponent`.
- **Outil d'éditeur associé** (E5, fiches « UI Screen » et « Toolbox ») :
  - « UI Screen » : classes `Controls/UIScreenHierarchyPanel.cs`, `Controls/UIScreenInspectorPanel.cs`, `Controls/UIScreenPreviewPanel.cs`, `Controls/UIScreenToolboxPanel.cs`. Libellés : « Filter… » (`UIScreenHierarchyPanel.cs` ligne 126) ; menu « Select », « Duplicate », « Delete » (lignes 357-368) ; « Export PNG » (`UIScreenPreviewPanel.cs` ligne 249) ; « No screen loaded » ; « Preview rebuild failed. », « Preview build failed. », « Preview reload failed. » ; dialogue « Export screen as PNG » (`GameEditor.cs` ligne 12008). Extensions : `.uiscreen` et `.screen` (hérité, routés), ouverture par `TryOpenUIScreenAsset` (`GameEditor.cs` ligne 5577, routes lignes 5400-5403). Sauvegarde : `SaveDirtyScreenDocuments`. Undo/redo : non vérifié. Raccourcis : aucun vu.
  - « Toolbox » : `Controls/UIScreenToolboxPanel.cs` (`panel_toolbox`, titre à `GameEditor.cs` ligne 2751) ; panneau par défaut et contextuel lors d'un document d'écran d'UI ; insertion d'un contrôle depuis `UIControlRegistryEntry` ; aucun libellé littéral trouvé dans le fichier ; partiel non vérifié.
  - Commandes distantes : `screen.get`, `screen.set_property`.
- **Démos, samples et tests** : démos `UIOverlayDemo` (HUD, menu pause modal, dialogue modal), `WorldSpaceUIDemo` (UI sur un quad 3D, souris projetée). Projets : `PixelUiSample` (UI en pixels de design, ADR-0078 à 0082), `SampleProject` (`.uiscreen`), `BufferedResolutionSample` (`.uiscreen`), les projets vidéo (`.xaml`). Tests : `CasaEngine.Tests/UI/` (41 fichiers, dont `Backend/` 8, démos `DemoMainMenuTests.cs`, `DemoHelpOverlayTests.cs`), `CasaEngine.Tests/ScreenEditor/` (13), `CasaEngine.Tests/Controls/` (1) (E7).
- **Fonctionnalité partielle** :
  - `CasaEngine/Framework/UI/Backend/MonoGame/CasaDrawTransaction.cs:18` — `//TODO: Maybe a 'SetEffect'/'SetEffectTemporary'? Could put the Effect in DrawSettings, default value = null`.
  - `CasaEngine/Framework/UI/Backend/MonoGame/CasaDrawTransaction.cs:464` — `//TODO: StrokeAndFillEllipse StrokeEllipse FillEllipse` (ellipses non implémentées, d'après ce commentaire).
  - `CasaEngine/Framework/UI/Backend/MonoGame/CasaDrawTransaction.cs:531, 548, 586, 640` — `throw new NotImplementedException(ErrorMessage);` : gardes ou stubs, non vérifié.
  - `CasaEngine/Framework/UI/Backend/MonoGame/Clipping/CasaClipManager.cs:57` — `NotSupportedException` « ... is not available until the corresponding backend is installed. »
  - Gardes `_ => throw new NotImplementedException(...)` sur valeur inconnue (branches de repli, pas des méthodes vides) : `CasaDrawStateController.cs:92, 116`, `CasaMonoGameRenderInterop.cs:83, 134`, `Primitives/CasaLegacyShapeRenderer2D.cs:95, 155, 184, 325, 330, 492, 514, 541`.
  - `CasaEngine/Framework/UI/Backend/MonoGame/Assets/CasaBackendAdapterRegistry.cs:126, 145` — `NotSupportedException` sur adaptateur inconnu.
  - Aucun `[Obsolete]` dans le périmètre (E4).
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration. E4 n'a pas cherché les usages de frames dans `UI/`.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Framework/UI/ScreenStack.cs` et `CasaEngine/Framework/UI/GameScreenManager.cs` : deux mécanismes d'empilement d'écrans ; articulation non vérifiée.
  - `CasaEngine/Framework/UI/Backend/MonoGame/Primitives/CasaShapeGeometry.cs` et `CasaLegacyShapeRenderer2D.cs` : géométrie de formes dans deux types.
  - `CasaEngine.Editor/Controls/UIScreenHierarchyPanel.cs` et `CasaEngine.Editor/Controls/EntityAssetHierarchyPanel.cs` (E5).
- **Limites de lecture** : `UIRoot.cs`, `ViewRenderHost.cs`, `UINavigationInput.cs`, `UIScaler.cs`, `UIScreenBase.cs`, `XamlUIScreenBase.cs`, `DataDrivenScreen.cs`, `MGUI/UIScreenCommandData.cs` non ouverts ou lus en déclaration. `Clipping/`, `Primitives/`, `CasaUIAssetProvider.cs` non lus ; `CasaDrawTransaction.cs` en partie. `CasaEngine.AposShapes/` : déclaration de type seulement. Le système de vues et l'hôte de rendu : non vérifié. Les corps de `UIScreenActionData` : non lus.
- **Sources** : E4 (§0, §13, §14, §15, §16), E5 (fiches 4, 19), E6 (§1, §9), E7.

## S25 — IA : navigation et steering

- **Périmètre** : `CasaEngine/Framework/AI/Navigation/` (63 fichiers : racine 51, `SteeringsBehaviors/` 12), `CasaEngine/Framework/AI/Graphs/` (11), `CasaEngine/Framework/AI/Pathfinding/` (12). Steering : chaque agent porte une liste de comportements runtime et calcule une commande de direction à partir de voisins, d'obstacles et de murs. Navigation : un agent reçoit une destination, `NavigationAgentComponent` demande un chemin à `GridPathfinder2D` sur une `NavigationGrid2D`. Graphes : `Graph<T,TK>` et algorithmes de recherche interchangeables (A*, Dijkstra, profondeur, largeur) héritant de `GraphSearchAlgorithm`. Autres types nommés : `SteeringAgentSettings`, `SteeringNeighborhoodFrame2D`, `SteeringPerformanceDiagnostics` (statique), `SteeringObstacleComponent`, `SteeringWallComponent`, `NavigationQuery`, `NavigationPath`, `NavigationLayerMask`, `NavigationDebugDraw2D`, `NavigationDebugDraw3D`, `NavigationDebugDrawBudget`, `GraphBuilder`, `Heuristics<T,TK>`, `DijkstraSearch<T,TK>`, `DepthFirstSearch`, `WidthFirstSearch`, `PathPlanner<T>`, `PathSmoothAlgorithms`, `SpacePartitionNode`.
- **Types d'entrée** :
  - `CasaEngine/Framework/AI/Navigation/SteeringAgentComponent.cs` — `SteeringAgentComponent` (ligne 63) — exécute les comportements et produit `CurrentCommand`.
  - `CasaEngine/Framework/AI/Navigation/SteeringBehaviorRuntime.cs` — `SteeringBehaviorRuntime` (abstrait) — base des comportements runtime ; sous-classes `SeekSteeringBehaviorRuntime`, `ArriveSteeringBehaviorRuntime`, `PursuitSteeringBehaviorRuntime`, `ObstacleAvoidanceSteeringBehaviorRuntime`, etc.
  - `CasaEngine/Framework/AI/Navigation/UniformGridSteeringNeighborhoodService.cs` — `UniformGridSteeringNeighborhoodService` — voisinage sur grille uniforme avec cache par agent (`AgentCacheBucket`).
  - `CasaEngine/Framework/AI/Navigation/GridPathfinder2D.cs` — `GridPathfinder2D` — `TryFindPath` : recherche sur grille avec `PriorityQueue<int, float>`, coût diagonal `1.41421356f`, heuristique `EstimateCost` (début de la méthode lu).
  - `CasaEngine/Framework/AI/Navigation/NavigationGrid2D.cs` — `NavigationGrid2D` — grille (`IsInside`, `IsCellWalkable`, `TryGetCellFromWorld`) ; contenu détaillé non lu.
  - `CasaEngine/Framework/AI/Navigation/NavigationAgentComponent.cs` — `NavigationAgentComponent : EntityComponent, IWorldSystemDrivenComponent` (ligne 7) — `MoveTo`, `Cancel`, `StoppingDistance`, `CurrentPath`, `ReachedDestination` ; s'enregistre dans `World.CharacterMotion` à l'activation (lu).
  - `CasaEngine/Framework/AI/Pathfinding/GraphSearchAlgorithm.cs` — `GraphSearchAlgorithm<T,TK>` (abstrait) — base des algorithmes.
  - `CasaEngine/Framework/AI/Pathfinding/AStarSearch.cs` — `AStarSearch<T,TK>` — recherche A* sur graphe (déclaration lue).
  - `CasaEngine/Framework/AI/Graphs/Graph.cs` — `Graph<T, TK>` — structure de graphe ; non lu.
  - `CasaEngine/Framework/AI/Pathfinding/PathManager.cs` — `PathManager<T>` — gestion de chemins ; non lu.
- **Composants d'entité exposés** (dérivent de `EntityComponent`, `CasaEngine/Framework/Scene/Entities/Components/EntityComponent.cs:18`) : `SteeringAgentComponent` (`SteeringAgentComponent.cs:63`), `SteeringObstacleComponent` (`:6`, implémente `ISteeringObstacleProvider`), `SteeringWallComponent` (`:6`, implémente `ISteeringWallProvider`), `SteeringPhysicsBridgeComponent` (`:8`), `CharacterControllerSteeringBridgeComponent` (`:8`), `NavigationAgentComponent` (`:7`), `CharacterControllerNavigationDriverComponent` (`:8`), `MovingObject` (abstrait, `:8`) ; tous dans `CasaEngine/Framework/AI/Navigation/`.
- **Outil d'éditeur associé** : rien relevé par l'exploration.
- **Démos, samples et tests** : démo `CutsceneNavigateToDemo` (`NavigationGrid2D`, `NavigationAgentComponent`, `CharacterControllerNavigationDriverComponent`). Projet : aucun relevé. Tests : `CasaEngine.Tests/AI/` (6 fichiers, `AI/Navigation/` : navigation, grille et agent) ; présence de tests pour le steering et les graphes : non vérifié (E4) (E7).
- **Fonctionnalité partielle** : aucun relevé dans ce système (E4).
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration (aucune mention vue dans `AI/`, recherche insensible à la casse).
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration. E4 n'a pas cherché les usages de frames dans `AI/`.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Framework/AI/Navigation/SeekSteeringBehaviorRuntime.cs` (`SeekSteeringBehaviorRuntime : SteeringBehaviorRuntime`) et `CasaEngine/Framework/AI/Navigation/SteeringsBehaviors/Seek.cs` (`Seek : SteeringBehavior`) ; même paire pour Arrive, Evade, Flee, Interpose, Pursuit, WallAvoidance, Wander. Deux familles coexistent ; le calcul n'a pas été comparé.
  - `CasaEngine/Framework/AI/Navigation/SteeringsBehaviors/SteeringBehaviors.cs` (`Steeringbehaviors`) et `SteeringBehavior.cs` (`SteeringBehavior`) : noms très proches, rôles non comparés.
  - `CasaEngine/Framework/AI/Navigation/GridPathfinder2D.cs` et `CasaEngine/Framework/AI/Pathfinding/AStarSearch.cs` : deux recherches de chemin distinctes ; qui les appelle : non vérifié.
- **Limites de lecture** : `AI/Graphs/` et `AI/Pathfinding/` : déclarations seulement. `AI/Navigation/` : lecture partielle (`SteeringAgentComponent.cs`, `NavigationAgentComponent.cs`, `GridPathfinder2D.cs`) ; les `*SteeringBehaviorRuntime` non ouverts ; contenu de `SteeringAgentSettings`, `NavigationLayerMask`, `NavigationGrid2D`, `NavigationPath` non vérifié ; `Steeringbehaviors` et `SumAlgorithms` non vérifiés.
- **Sources** : E4 (§0, §1, §2, §3, §18, §19), E7.

## S26 — IA : décision et apprentissage

- **Périmètre** : `CasaEngine/Framework/AI/Messaging/` (10 fichiers), `AI/StateMachines/` (4), `AI/Algorithms/` (65 : `BehaviourTree` 3, `EvolutionaryComputing` 38 dont `Crossover` 7, `Mutation` 9, `Replacement` 5, `Scaling` 5, `Selection` 5 et 7 à la racine, `FuzzyLogic` 12, `Goals` 3, `NeuralNets` 4 dont `FeedForward` 3 et `HopField` 1, `Probability` 1, `ReinforcementLearning/QLearning` 4), `AI/AIException.cs` (1 fichier direct). Ces algorithmes sont indépendants du reste du moteur, sans lien d'entité vu (E4). Autres types nommés : `IWorldMessageBus`, `ScheduledMessageQueue`, `MessageManagerHandler : IMessageManager`, `Message`, `MessageType`, `IMessageable`, `IState<T>`, `IFiniteStateMachine<T>`, `DefaultIdleState<T>`, `Goal<T>`, `GoalProcessingState`, `FuzzyVariable`, `FuzzyRule`, `FuzzySet` et ses sous-classes, `FzSet`, `Population<T>`, `Chromosome<T>`, `NeuralNetworkLayer`, `Hopfield` (interne), `QLearner`, `QPolicy`.
- **Types d'entrée** :
  - `CasaEngine/Framework/AI/Messaging/WorldMessageBus.cs` — `WorldMessageBus` — bus de messages temporisés vers des destinataires par `Guid` ; `RegisterEndpoint`, `RegisterEntity` (récursif), `Reset`, `CurrentSimulationTime`, `PendingMessagesCount` (lu lignes 1-70).
  - `CasaEngine/Framework/AI/StateMachines/FiniteStateMachine.cs` — `FiniteStateMachine<T>` — `Update(float)` (état global puis courant), `Transition(IState<T>)` (appelle `Exit`, journalise `FSM: transition`) ; lu.
  - `CasaEngine/Framework/AI/Algorithms/BehaviourTree/BehaviourTree.cs` — `BehaviourTree<T> where T : Entity` — `Update()` évalue la racine, parcourt les enfants, quitte et entre dans les nœuds ; lu.
  - `CasaEngine/Framework/AI/Algorithms/BehaviourTree/BehaviourTreeNode.cs` — `BehaviourTreeNode<T> : Entity` (abstrait) — `EnterCondition`, `Enter`, `Exit`, `Children` (déclaration lue).
  - `CasaEngine/Framework/AI/Algorithms/Goals/GoalComposite.cs` — `GoalComposite<T>` — `AddFrontSubgoal`, `AddRearSubgoal`, `Terminate`, `HandleMessage`, `ProcessSubgoals` (lu lignes 1-40).
  - `CasaEngine/Framework/AI/Algorithms/FuzzyLogic/FuzzyModule.cs` — `FuzzyModule` — `Fuzzify(string, double)` et `DeFuzzify(string, DefuzzifyMethod)` (`MaxAv` ou `Centroid`) ; lève `KeyNotFoundException` ; `NumSamples = 15` ; lu.
  - `CasaEngine/Framework/AI/Algorithms/EvolutionaryComputing/EvolutionaryAlgorithm.cs` — `EvolutionaryAlgorithm<T>` — sélection, croisement, mutation, remplacement, mise à l'échelle sur une `Population<T>` ; le constructeur valide chaque méthode et lève `AiException` ; lu.
  - `CasaEngine/Framework/AI/Algorithms/NeuralNets/FeedForward/NeuralNetwork.cs` — `NeuralNetwork` — non lu.
  - `CasaEngine/Framework/AI/Algorithms/Probability/Bayesian.cs` — `Bayesian` (public), `Pattern` (interne) — lu seulement à la ligne 89.
  - `CasaEngine/Framework/AI/Algorithms/ReinforcementLearning/QLearning/QLearning.cs` — `QLearning` — `gamma = 0.8f`, `alpha = 0.9f`, `epsilon = 0.8f`, historique `_pastReward = new float[50]` (lu lignes 1-40).
- **Composants d'entité exposés** : aucun (`BehaviourTreeNode<T>` dérive de `Entity`, pas de `EntityComponent`).
- **Outil d'éditeur associé** : rien relevé par l'exploration.
- **Démos, samples et tests** : aucune démo ni projet relevé. Tests : présence de tests unitaires pour ces systèmes : non vérifié (E4 : hors périmètre, non cherché) ; `CasaEngine.Tests/AI/` ne contient que de la navigation (E7).
- **Fonctionnalité partielle** :
  - `CasaEngine/Framework/AI/Algorithms/Probability/Bayesian.cs:89` — `//TODO : quand p > 0 remettre a zero`.
  - `CasaEngine/Framework/AI/Algorithms/EvolutionaryComputing/EvolutionaryAlgorithm.cs:9` — `//public event NewStepEventHandler<T> NewStep;` : événement commenté (désactivé) ; voir aussi `NewStepEventHandler.cs`.
  - `CasaEngine/Framework/AI/Algorithms/BehaviourTree/BehaviourTree.cs:23` — commentaire de doute `//rester dans l'etat ??`.
  - Aucun `NotImplementedException` ni `[Obsolete]` (E4).
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration. E4 n'a pas cherché les usages de frames dans `AI/`.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Framework/AI/Messaging/WorldMessageBus.cs` (`IWorldMessageBus`) et `CasaEngine/Framework/AI/Messaging/MessageManagerHandler.cs` (`IMessageManager`) : deux points de dispatch de messages ; articulation non vérifiée.
  - `CasaEngine/Framework/AI/Algorithms/FuzzyLogic/FzSet.cs` (`FzSet`) et `CasaEngine/Framework/AI/Algorithms/FuzzyLogic/FuzzySet.cs` (`FuzzySet`) : deux types d'ensemble flou ; sémantique non comparée.
  - `FuzzySet_LeftShoulder.cs` (`FuzzySetLeftShoulder`) et `FuzzySet_RightShoulder.cs` (`FuzzySetRightShoulder`) : même forme que les `FzSet`, nommage différent.
- **Limites de lecture** : `EvolutionaryComputing/` (mutations, croisements, sélections, remplacements, scalings) : déclarations seulement. `NeuralNets/`, `Probability/` (sauf une ligne), `ReinforcementLearning/` : peu ou pas lus. `FuzzyLogic/` sauf `FuzzyModule.cs` : non lu. `AI/Messaging/` : début de `WorldMessageBus.cs` seulement. `SusSelection` : nommage (fichier `SUSSelection.cs`), pas de doublon fonctionnel repéré.
- **Sources** : E4 (§0, §4 à §10, §16, §19), E7.

## S27 — Utilitaires du socle

- **Périmètre** : `CasaEngine/Core/Collections/`, `Core/Packing/`, `Core/Math/` (avec `Extensions/` et `Geometry/`), `CasaEngine/Engine/Geometry/`, `CasaEngine/Engine/Primitives/` (avec `2D/` et `3D/`), `Core/Time/`, `Core/Inspection/`, `Core/Text/`, `Core/Randomization/`, `Core/Design/`, `CasaEngine/Framework/Common/` (1 fichier), `CasaEngine/Framework/Debug/` (1 fichier). Le périmètre global de E1 compte 346 fichiers `.cs` (Core 41, Engine 81, Framework 224). Autres types nommés : `IPriorityQueue`, `DensePool.Handle`, `ArevaloRectanglePacker`, `CygonRectanglePacker`, `OutOfSpaceException`, `DualQuaternion`, `LocalTransform`, `RectangleF`, `Shape2d`, `Box`, `Sphere`, `Capsule`, `Cone`, `Cylinder`, `BoxPrimitive`, `SpherePrimitive`, `Geometry2D`, `Geometry3D`, `RayHelper`, `LineHelper`, `BoundingBoxHelper`, `EventArgs<T>` (et variantes à 2 et 3 paramètres), `InspectorRangeAttribute`, `InspectorStepAttribute`, `InspectorAdvancedAttribute`, `OctreeVisualizer` (statique, ligne 7 ; E1 le range aussi dans la fiche caméras).
- **Types d'entrée** :
  - `CasaEngine/Core/Collections/PriorityQueue.cs` — `PriorityQueue<T>` (ligne 13, `[Obsolete]` ligne 12) — tas ; lu lignes 1-30.
  - `CasaEngine/Core/Collections/UniquePriorityQueue.cs` — `UniquePriorityQueue` (ligne 15, `[Obsolete]` ligne 14) — nom seul.
  - `CasaEngine/Core/Collections/IndexedPriorityQueue.cs` — `IndexedPriorityQueue` (ligne 12) — variante à priorités modifiables, cible indiquée dans la doc d'obsolescence.
  - `CasaEngine/Core/Collections/DensePool.cs` — `DensePool` (ligne 3) — pool à handles.
  - `CasaEngine/Core/Packing/RectanglePacker.cs` — `RectanglePacker` (abstrait, ligne 33) — nom seul.
  - `CasaEngine/Core/Packing/SimpleRectanglePacker.cs` — `SimpleRectanglePacker` (ligne 28) — empaqueteur simplifié pour rectangles de taille voisine ; issu d'un code tiers dont l'en-tête de licence est lu (lignes 1-17).
  - `CasaEngine/Engine/Geometry/Shape3d.cs` — `Shape3d` (abstrait, ligne 5) — nom seul.
  - `CasaEngine/Engine/Primitives/3D/GeometricPrimitive.cs` — `GeometricPrimitive` (abstrait, ligne 6) — nom seul.
  - `CasaEngine/Framework/Common/ObjectBase.cs` — `ObjectBase` (ligne 6) — base commune de `EntityComponent`, `Controller`, `Player`, `GameplayModeAsset` (`InitializePrivate` vu via `EntityComponent.cs:38`).
  - `CasaEngine/Core/Time/FrameTime.cs` — `FrameTime` (readonly struct, ligne 5) — `DeltaTime`, référencé par `GameplayModeRunner.Update` ; nom seul.
- **Composants d'entité exposés** : aucun.
- **Outil d'éditeur associé** : rien relevé par l'exploration.
- **Démos, samples et tests** : démos `StaticModelDemo`, `HelloWorldDemo`, `SceneManagementDemo` instancient des primitives (`BoxPrimitive`, `SpherePrimitive`). Tests : `CasaEngine.Tests/Packing/` (5 fichiers), `Core/` (3 : `Collections/` 2, `Inspection/` 1), `Geometry/` (2), `Common/` (1), `Time/` (1) (E7).
- **Fonctionnalité partielle** :
  - `CasaEngine/Core/Collections/PriorityQueue.cs:372` — `throw new NotImplementedException();` (méthode non relevée, contexte non lu).
  - `CasaEngine/Core/Collections/IPriorityQueue.cs:7` — `[Obsolete("Use System.Collections.Generic.PriorityQueue...")]` ; `PriorityQueue.cs:12` et `UniquePriorityQueue.cs:14` — `[Obsolete(...)]`.
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration. Faux positifs du motif `decomp` relevés par E10 : `CasaEngine/Core/Math/Geometry/LineHelper.cs` (« From Eric Jordan's convex decomposition library »), `CasaEngine/Core/Math/Extensions/MatrixExtensions.cs` (`DecomposeYawPitchRoll`).
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine/Core/Collections/PriorityQueue.cs`, `UniquePriorityQueue.cs` et `IndexedPriorityQueue.cs` : trois files de priorité au rôle voisin.
  - `CasaEngine/Core/Packing/ArevaloRectanglePacker.cs`, `CygonRectanglePacker.cs` et `SimpleRectanglePacker.cs` : trois empaqueteurs de la même famille.
  - `CasaEngine/Engine/Geometry/Box.cs` et `CasaEngine/Engine/Primitives/3D/BoxPrimitive.cs` (idem `Sphere`, `Capsule`, `Cylinder`, `Cone`) : même nom de forme, rôle non vérifié (collision ou dessin).
  - `CasaEngine/Core/Math/Extensions/Geometry3D.cs` et `CasaEngine/Core/Math/Geometry/RayHelper.cs` : fonctions géométriques voisines, non comparées.
- **Limites de lecture** : non lus (noms seuls) : `Core/Logging/` (voir S01), `Core/Math/`, `Core/Time/`, `Core/Inspection/`, `Core/Text/`, `Core/Randomization/`, `Framework/Common/` (sauf `ObjectBase.cs`), `Framework/Debug/`, `Engine/Geometry/`, `Engine/Primitives/`. Origine et licence exactes de `Core/Packing` (en-tête Nuclex lu, reprise non vérifiée) et du dossier `Licences/` à la racine du dépôt (non ouvert) : non vérifiées. `EventArgs<T>` masque `System.EventArgs` ; `CasaEngineGame.cs:22` importe `using EventArgs = System.EventArgs;`.
- **Sources** : E1 (§14, §15, §16, §20), E7, E10.

## S28 — Shell de l'éditeur

- **Périmètre** : `CasaEngine.Editor/GameEditor.cs` (environ 12 000 lignes, non lues en entier), `Program.cs`, `EditorAutomationOptions.cs`, `Workspaces/`, `Docking/`, `Log/`, `History/`, `ProjectLauncher/`, `Runtime/EditorPreferences*.cs`, `Controls/Timeline/`. Menus : `BuildMenuBar` (lignes 622-675), `BuildEditMenu` (677-691), `BuildToolsMenu` (693-712). Le périmètre de `CasaEngine.Editor/` compte 258 fichiers `.cs` (E5).
- **Types d'entrée** :
  - `CasaEngine.Editor/GameEditor.cs` — `GameEditor` — fenêtre principale ; menus File (New Project, Open Project, Save, Build Scripts, Exit), Edit (Undo, Redo, Duplicate, Cut, Copy, Paste), Windows (Audio, Editor Preferences, Save Layout, Load Layout, Reset Layout), Tools (Remote Control, case à cocher), Help (About CasaEngine).
  - `CasaEngine.Editor/Program.cs` — `Program.Main(string[] args)` — appelle `EditorAutomationOptions.Parse(args)` ; en cas d'exception écrit `editor-automation-error.txt` ou le fichier de `--diagnostics-out`.
  - `CasaEngine.Editor/EditorAutomationOptions.cs` — `EditorAutomationOptions` — options de ligne de commande (`switch` lignes 159-412).
  - `CasaEngine.Editor/History/EditorHistoryService.cs` — `EditorHistoryService` — historique Undo/Redo partagé (`Undo`, `Redo`, `BeginTransaction`, `CommitTransaction`, `RefuseWhileSuspended`) ; lu par recherche ciblée.
  - `CasaEngine.Editor/Controls/LogsPanel.cs` — `LogsPanel` — panneau « Logs » (`panel_output`) ; journal dans `Log/LoggerEditor.cs` et `Log/EditorDiagnosticsBuffer.cs` (non lus).
  - `CasaEngine.Editor/Controls/EditorPreferencesPanel.cs` — `EditorPreferencesPanel` — panneau « Editor Preferences » (`panel_editor_preferences`).
  - `CasaEngine.Editor/Runtime/EditorPreferencesStore.cs` — `EditorPreferencesStore` — `DefaultFilePath` (lignes 31-35) ; `Runtime/EditorPreferencesSerializer.cs` et `Runtime/EditorPreferences.cs` associés.
  - `CasaEngine.Editor/Workspaces/EditorPanelRegistry.cs` — `EditorPanelRegistry` — registre de panneaux ; `Workspaces/EditorPanelDescriptor.cs`, `Workspaces/EditorPanelIds.cs`.
  - `CasaEngine.Editor/Docking/EditorShellLayoutBuilder.cs` — `EditorShellLayoutBuilder.CreateDefaultLayout` — disposition par défaut ; non lu.
  - `CasaEngine.Editor/ProjectLauncher/ProjectLauncherWindow.cs` — `ProjectLauncherWindow` — titre « Open a project » (ligne 68), bouton « New Project » (ligne 107).
- **Composants d'entité exposés** : aucun.
- **Outil d'éditeur associé** (E5, menus section A et fiches 6, 8, 26, 27, 28) :
  - Édition : `Duplicate`, `Cut`, `Copy`, `Paste` ; `Undo` et `Redo` portent la description de l'opération (`BuildHistoryMenuLabel`).
  - « Logs » : libellés « Copy all », « Clear », « Copy line », filtre « All ». Option `--logs-filter`. Commande distante `logs.read`.
  - « Editor Preferences » : libellés « Fly speed wheel factor », « Fly speed follows the pivot distance », « Pan speed », « Zoom steps per notch », « Reset to defaults ». Fichier `editor.preferences.json` dans le dossier `CasaEngine` de `%APPDATA%`.
  - Dispositions : fichier `layout.editor.json` dans `.casaeditor/` du projet (`GameEditor.cs` lignes 129-130, 3144-3152) ; état des viewports dans `.casaeditor/` (`EditorViewportStateFileName`, ligne 3188).
  - Lanceur de projet : ouvert par File > New Project, File > Open Project et au démarrage (`GameEditor.cs` ligne 545, `ShowProjectLauncher` ligne 2896) ; erreurs « Failed to open project: ... » et « Failed to create project: ... » (lignes 2957, 2974).
  - « Build Scripts » : appelle `RebuildScriptsNow` ; `Runtime/EditorShaderSourceHotReloadService.cs` (non lu).
  - Options de ligne de commande : `--project`, `--entity`, `--open-asset`, `--activate-panel`, `--logs-filter`, `--content-folder`, `--content-scroll`, `--dock-resize`, `--dock-input-drag`, `--create-particle-asset`, `--create-particle-preset`, `--drop-particle-asset`, `--set-particle-property`, `--set-material-property`, `--set-texture-sampler`, `--set-static-model-material`, `--particle-undo-redo-smoke`, `--document-undo-smoke`, `--set-screen-property`, `--save-project`, `--entity-index`, `--component`, `--diagnostics-out`, `--play-smoke`, `--cutscene-preview-play`, `--cutscene-select-action`, `--cutscene-add-action`, `--cutscene-reactivate`, `--cutscene-preview-seek`, `--cutscene-preview-step`, `--cutscene-preview-stop`, `--cutscene-edit-after-transport`, `--cutscene-edit-ops`, `--cutscene-preview-resume`, `--cutscene-preview-sound`, `--animation-clip-blend`, `--cutscene-preview-input`, `--screenshot-out`, `--capture-delay`, `--automation-timeout`, `--keep-open`, `--remote`.
- **Démos, samples et tests** : démo `EditorWorldDemo` (monde créé dans l'éditeur). Tests : `CasaEngine.Tests/Editor/` (122 fichiers, dont `Inspector/` 22 rattachés à S29 et `Remote/` 22 rattachés à S32 ; les 78 restants ne sont pas répartis par les rapports) ; `CasaEngine.Tests/EditorServices/` (71 fichiers, dont `Cutscenes/` 36 rattachés à S22 et `Physics/` 3 rattachés à S05 ; le reste n'est pas réparti) ; script `Tools/automation-smokes.sh` (voir S32) (E5, E6, E7).
- **Fonctionnalité partielle** :
  - `CasaEngine.Editor/GameEditor.cs:673` — `item.Submenu.AddButton("About CasaEngine", _ => { });` : gestionnaire vide, l'entrée « About CasaEngine » ne fait rien.
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** :
  - Couper, copier, coller : menu Edit (`GameEditor.cs` lignes 688-690), menu d'action de cutscene (`Controls/Cutscenes/CutsceneActionMenu.cs` lignes 62-72) et menu contextuel du Content Browser (`ContentBrowser/Controls/ContentContextMenu.cs` lignes 39-40, 81-82). Les cibles diffèrent (monde, cutscene, fichiers) ; à confirmer.
  - Dupliquer : `Controls/EntitiesPanel.cs` ligne 320, `Controls/UIScreenHierarchyPanel.cs` ligne 359, `ContentBrowser/Controls/ContentContextMenu.cs` ligne 80, `Controls/Timeline/...`.
  - Timelines : `Controls/Animation2dTimelinePanel.cs` et `Controls/Animation2dTimelineControl.cs` ; `Controls/CutsceneTimelinePanel.cs` et `Controls/Cutscenes/CutsceneTimelineControl.cs` ; `Controls/Timeline/TimelineControl.cs` (générique).
- **Limites de lecture** : `GameEditor.cs` lu aux sections des menus, raccourcis, sauvegarde, dispositions et routes d'assets seulement. Non lus : `Docking/EditorShellLayoutBuilder.cs`, `Log/LoggerEditor.cs`, `Log/EditorDiagnosticsBuffer.cs`, `Controls/Timeline/` (recherche ciblée), contenu de la disposition par défaut, libellés du lanceur autres que « Open a project » et « New Project », comportement de `Program.cs` au-delà de la capture d'erreur. Les titres des panneaux de document (`GetXxxDocumentTitle`, lignes 3859-3989) non lus. Le serveur MCP `casa-editor` n'a pas pu se connecter (`CONNECTION_CLOSED`) pendant l'exploration.
- **Sources** : E5 (§A, §B fiches 6, 8, 26, 27, 28, §C, §D, §E, §F, §G), E6 (§10), E7.

## S29 — Édition du monde

- **Périmètre** : `CasaEngine.Editor/Controls/WorldViewportPanel.cs`, `EntitiesPanel.cs`, `EntityDetailsPanel.cs`, `Controls/ComponentEditors/`, `Inspector/`, `Runtime/EditorViewport*.cs`, `Runtime/EditorCameraPilotSession.cs`, et la bibliothèque `GizmoTool/` (projet `GizmoTools`, adaptée d'un composant XNA : en-tête « originally by Tom Looman, licensed under Ms-PL »).
- **Types d'entrée** :
  - `CasaEngine.Editor/Controls/WorldViewportPanel.cs` — `WorldViewportPanel` — panneau « World Viewport » (`panel_world_viewport`, document) ; barre d'outils lignes 2158-2264.
  - `CasaEngine.Editor/Controls/EntitiesPanel.cs` — `EntitiesPanel` — panneau « Hierarchy » (`panel_hierarchy`) ; menu contextuel lignes 315-326.
  - `CasaEngine.Editor/Controls/EntityDetailsPanel.cs` — `EntityDetailsPanel` — panneau « Inspector » (`panel_inspector`) ; dialogue « Add Component » (ligne 1409).
  - `CasaEngine.Editor/Controls/ComponentEditors/ComponentEditorRegistry.cs` — `ComponentEditorRegistry` — registre d'éditeurs de composants ; éditeurs : `TransformComponentEditor`, `CameraComponentEditor`, `LightComponentEditor`, `PhysicsComponentEditor`, `StaticModelComponentEditor`, `StaticModelSubMeshComponentEditor`, `CutsceneBindingComponentEditor`, `GenericComponentEditor`.
  - `CasaEngine.Editor/Inspector/EditorInspectorValueWriter.cs` — `EditorInspectorValueWriter` — écriture des valeurs modifiées ; non lu.
  - `CasaEngine.Editor/Runtime/EditorViewportGizmoInput.cs` — `ReadModeKey` — lecture des touches de mode du gizmo.
  - `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs` — contrôleur du gizmo (lignes 365-383 pour les touches).
  - `CasaEngine.Editor/Runtime/EditorViewportCameraController.cs` — caméra de vol ; `Runtime/EditorViewport2dCameraController.cs`, `Runtime/EditorCameraPilotSession.cs`.
  - `GizmoTool/Gizmo.cs` — `Gizmo : IDisposable` — manipulateur de déplacement, rotation, échelle ; 1 477 lignes non lues, `MouseButtons` à la ligne 1477 ; `GizmoTool/GizmoRay.cs` (`GizmoRay`), `GizmoTool/Geometry.cs` (`GizmoModel`, `Geometry`, internes).
  - `GizmoTool/ITransformable.cs` — `ITransformable` — interface de l'objet transformé ; énumérations `GizmoMode`, `GizmoAxis`, `PivotType`, `TransformSpace` ; `TransformationEventArgs`.
- **Composants d'entité exposés** : aucun.
- **Outil d'éditeur associé** (E5 fiches 1, 2, 3, 24) :
  - « World Viewport » : ouverture par la disposition par défaut (`ResetDockLayoutToDefault`, `GameEditor.cs` ligne 3292) ou `TryOpenWorldAsset` (ligne 5453) ; route monde `Constants.FileNameExtensions.World` (ligne 5414). Raccourcis : W Translate, E Rotate, R NonUniformScale, 4 UniformScale (ignorés si Ctrl est enfoncé), O bascule Local/World, I bascule l'accrochage, P `NextPivotType()`, Échap `Gizmo.Clear()`. Barre d'outils : « Move », « Rotate », « Scale », « Play », « Pause », « World », « Local », « Grid », « Pilot » ; info-bulles « Hidden entities », « Grid », « Camera preview ». Undo/Redo par l'historique partagé (`GameEditor.cs` lignes 2396-2406). Sauvegarde par `SaveCurrentProject` (ligne 2991). E5 écrit que Ctrl+Z, Ctrl+Y, Ctrl+D, Ctrl+C, Ctrl+X, Ctrl+V, Ctrl+S, F5, Shift+F5 sont détaillés en « section C » ; la section C ne liste que des options de ligne de commande.
  - « Hierarchy » : menu contextuel « Add Entity », « Rename », « Duplicate », « Delete », « Refresh » ; double-clic `OnEntitiesPanelEntityDoubleClicked` (`GameEditor.cs` ligne 4819, corps non lu). Variantes par asset : `EntityAssetHierarchyPanel`, `MaterialHierarchyPanel`, `TileMapHierarchyPanel`, `UIScreenHierarchyPanel`.
  - « Inspector » : aucun raccourci vu ; Undo/Redo non vérifié.
  - Caméra et pilotage : « Pilot » (`SetCameraPilotRequested`), « Camera preview », « Hidden entities », « Grid » ; les touches de lettres sont libres sauf si Ctrl est enfoncé (`EditorViewportCameraController.cs` lignes 271-274) ; mappage exact des touches non lu.
  - Commandes distantes liées : `world.entities`, `entity.*`, `component.*`, `property.set`, `selection.get`, `selection.set` (voir S32).
- **Démos, samples et tests** : démo `EditorWorldDemo`. Tests : `CasaEngine.Tests/Editor/Inspector/` (22 fichiers) ; autres tests de `Editor/` non répartis (voir S28). Appelants de `GizmoTool` : non vérifiés (E6 n'a pas cherché dans `CasaEngine.Editor`).
- **Fonctionnalité partielle** : aucun relevé dans les fichiers lus. `GizmoTool` : ni `NotImplementedException` ni `TODO` vus (E6).
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration. Faux positif du motif `decomp` signalé par E10 pour `CasaEngine.Editor/Controls/EntityDetailsPanel.cs` : la note de E10 est contradictoire et la ligne trouvée n'a pas été notée ; non vérifié.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** :
  - `EntitiesPanel.cs`, `EntityAssetHierarchyPanel.cs`, `MaterialHierarchyPanel.cs`, `TileMapHierarchyPanel.cs`, `UIScreenHierarchyPanel.cs` : cinq panneaux de hiérarchie (E5 §E).
- **Limites de lecture** : `Controls/ComponentEditors/` : noms et registre seulement. `Inspector/` : noms seulement. `GizmoTool/Gizmo.cs` : en-têtes et déclarations ; interactions avec la sélection et l'accrochage non vérifiées. `Runtime/` : lecture ciblée.
- **Sources** : E5 (fiches 1, 2, 3, 24 ; §E, §F, §G), E6 (§7), E7, E10.

## S30 — Play dans l'éditeur

- **Périmètre** : `CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs` et le service associé dans `CasaEngine.EditorServices/PlayMode/` (dossier non lu).
- **Types d'entrée** :
  - `CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs` — `EditorPlaySessionController` — démarre et arrête la session ; messages « Play mode started on world '...' » (ligne 59) et « Play mode stopped, edit world restored. » (ligne 102).
  - `CasaEngine.Editor/GameEditor.cs` — `StartPlayMode`, `StopPlayMode` — F5 et Maj+F5 (lignes 7938-7945) ; `SaveCurrentProject` (ligne 2994) refuse l'enregistrement pendant la session : « Play mode is active: stop the play session before saving the project. »
  - `CasaEngine.Editor/History/EditorHistoryService.cs` — `RefuseWhileSuspended` — bloque Undo et Redo pendant la session.
- **Composants d'entité exposés** : aucun.
- **Outil d'éditeur associé** : boutons « Play » et « Pause » de la barre du viewport (`WorldViewportPanel.cs` lignes 2191-2202). Commandes distantes `play.start`, `play.stop`, `play.status`. Option `--play-smoke`.
- **Démos, samples et tests** : `Tools/automation-smokes.sh` (huitième scénario avec `--play-smoke`) ; tests de session de jeu dans `CasaEngine.Tests/Editor/` (« session de jeu » cité par E7 ; fichiers non nommés).
- **Fonctionnalité partielle** : aucun relevé.
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** : aucun relevé.
- **Limites de lecture** : `CasaEngine.EditorServices/PlayMode/` non lu (E6). Le mécanisme de mise en veille et de restauration du monde d'édition n'a pas été lu.
- **Sources** : E5 (fiche 23), E6 (§1, §10), E7.

## S31 — Content Browser

- **Périmètre** : `CasaEngine.Editor/Controls/ContentBrowserPanel.cs`, `CasaEngine.Editor/ContentBrowser/` (`Controls/ContentContextMenu.cs`, `Views/GridView.cs`, `Views/DetailView.cs`, `Services/FileOperationService.cs`, `Services/ContentBrowserTrashService.cs`, `Services/ThumbnailCache.cs`, `Services/ParticleSceneThumbnailRenderer.cs`, `Services/SpriteSceneThumbnailRenderer.cs`, `Services/ReversibleFileOperation.cs`), `Controls/AssetPreviewPanel.cs` (aperçu générique de repli).
- **Types d'entrée** :
  - `CasaEngine.Editor/Controls/ContentBrowserPanel.cs` — `ContentBrowserPanel` — panneau « Content Browser » (`panel_content_browser`) ; raccourcis lignes 1300-1354.
  - `CasaEngine.Editor/ContentBrowser/Controls/ContentContextMenu.cs` — `ContentContextMenu` — menu contextuel fichier.
  - `CasaEngine.Editor/ContentBrowser/Views/GridView.cs` — `GridView` — vue grille (raccourcis ligne 575).
  - `CasaEngine.Editor/ContentBrowser/Views/DetailView.cs` — `DetailView` — vue détails.
  - `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs` — `FileOperationService` — opérations de fichiers directes.
  - `CasaEngine.Editor/ContentBrowser/Services/ContentBrowserTrashService.cs` — `ContentBrowserTrashService` — corbeille.
  - `CasaEngine.Editor/ContentBrowser/Services/ThumbnailCache.cs` — `ThumbnailCache` — vignettes ; `ParticleSceneThumbnailRenderer`, `SpriteSceneThumbnailRenderer`.
  - `CasaEngine.Editor/Controls/AssetPreviewPanel.cs` — `AssetPreviewPanel` — aperçu de repli de `TryOpenEditorAsset` (`GameEditor.cs` ligne 5432) via `TryOpenAssetPreview` (lignes 6009 et 5450).
- **Composants d'entité exposés** : aucun.
- **Outil d'éditeur associé** (E5 fiches 5, 22) :
  - « Content Browser » : ouverture par `GetOrCreateContentBrowserContent` (`GameEditor.cs` ligne 1592) ; `FileOpened` puis `OnContentBrowserFileOpened`. Libellés de barre : « Back », « Forward », « Parent folder », « Refresh », « Search... », « Grid », « Details ». Menu fichier : « Open », « New Folder », « Rename », « Copy », « Cut », « Copy Path », « Paste », « Delete », « Duplicate », « Show in Explorer », « Properties », « Refresh ». Menu dossier (`GameEditor.cs` lignes 1598-1604) : « Create Particle Effect », « Create Sound », « Create Audio Mixer », « Create Particle Preset - Fire Loop », « Create Particle Preset - Smoke Puff », « Create Particle Preset - Spark Burst ». Dialogues : « Import files into the Content Browser », « Delete '{name}'? », « Delete {n} items? ». Raccourcis : Entrée, F2, Suppr, Retour arrière, Ctrl (sélection multiple). Undo/Redo par `ExecuteHistoryOperation` (« Create Folder », « Delete », « Duplicate », « Import », « Rename », « Copy Items », « Move Items », « Delete Items »). Options : `--content-folder`, `--content-scroll`. Commandes distantes `asset.list`, `asset.open`.
  - Aperçu générique : « Play », « Stop » (lignes 637-638), « Playing », « The sound could not be played. » (ligne 359), catégorie « File », « Details » (lignes 233-244).
- **Démos, samples et tests** : tests `CasaEngine.Tests/ContentBrowser/` (10 fichiers, dont `ContentBrowserViewTestHarness.cs` sans GPU) (E7).
- **Fonctionnalité partielle** :
  - `CasaEngine.Editor/Controls/AssetPreviewPanel.cs:619` — `NotSupportedException` « the surface format {format} is not supported by the preview » ; E5 précise : exception de format, pas un outil absent.
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine.Editor/ContentBrowser/Controls/ContentContextMenu.cs` et le menu contextuel de `CasaEngine.Editor/Controls/ContentBrowserPanel.cs`.
- **Limites de lecture** : `ContentBrowser/` : contexte de menu lu, services non lus. Les aperçus de `TextureAssetDocumentPanel`, `GltfModelPreview` et `ModelPreviewViewport` sont cités par E5 comme voisins de l'aperçu générique (à confirmer), non lus.
- **Sources** : E5 (fiches 5, 22 ; §E, §F), E7.

## S32 — Pilotage à distance et automation

- **Périmètre** : côté éditeur `CasaEngine.Editor/Remote/` et `CasaEngine.Editor/GameEditor.Remote.cs` (noms de commandes seulement) ; côté outils `Tools/CasaEngine.Editor.Remote.Protocol/`, `Tools/CasaEngine.Editor.Cli/` (exécutable `casa-editor`), `Tools/CasaEngine.Editor.Mcp/` (exécutable `casa-editor-mcp`) ; déclarations `.mcp.json` et `.vscode/mcp.json` ; script `Tools/automation-smokes.sh`. Le tube nommé suit le format `casaengine-editor-<32 hex>`.
- **Types d'entrée** :
  - `CasaEngine.Editor/Remote/EditorRemoteControl.cs` — `EditorRemoteControl` — active le contrôle ; `WriteDiscovery` (ligne 288).
  - `CasaEngine.Editor/Remote/EditorRemoteServer.cs` — `EditorRemoteServer` — serveur de tube nommé.
  - `CasaEngine.Editor/Remote/EditorRemoteDispatcher.cs` — `EditorRemoteDispatcher` — non lu.
  - `CasaEngine.Editor/Remote/EditorRemoteCommandRegistry.cs` — `EditorRemoteCommandRegistry` — registre des commandes ; non lu.
  - `Tools/CasaEngine.Editor.Remote.Protocol/RemoteDiscovery.cs` — `RemoteDiscoveryRecord`, `RemoteDiscovery` — écrit `<pid>.json` dans `editor-remote` sous `%LOCALAPPDATA%`/`CasaEngine` (fichier temporaire puis `File.Move`) ; valide le nom du tube et la date de démarrage du processus (lu lignes 1-120).
  - `Tools/CasaEngine.Editor.Remote.Protocol/RemoteEditorClient.cs` — `RemoteEditorClient` — `ConnectAsync`, `CallAsync` ; non lu en détail.
  - `Tools/CasaEngine.Editor.Remote.Protocol/RemoteMessageCodec.cs` — `RemoteMessageCodec` — codage JSON ligne par ligne ; avec `RemoteLineReader.cs` et `RemoteMessages.cs`, non lus.
  - `Tools/CasaEngine.Editor.Cli/CliApp.cs` — `CliApp.RunAsync` — commandes `editors`, `commands`, `call`, `run` ; codes de sortie 0, 1, 2, 3 (lignes 9-12).
  - `Tools/CasaEngine.Editor.Cli/CliArguments.cs` — `CliArguments.Parse` — `--pid <id>` et `--timeout <s>` (plafond 3600 s) ; `CliScript.cs` (`CliScript.TryParse`, tableau JSON de `{"command", "params"}`) non lu.
  - `Tools/CasaEngine.Editor.Mcp/EditorConnection.cs` — `EditorConnection` — trouve l'éditeur, se connecte à chaque appel (`ConnectTimeout` 10 s, `CallTimeout` 6 min), renvoie `Busy` ou `NoEditor` ; `EditorToolCatalog.cs` (`EditorToolCatalog`, outil `editor_connection`, ligne 15, `DataNotice` ligne 23) et `EditorToolCatalogState.cs`.
- **Composants d'entité exposés** : aucun.
- **Outil d'éditeur associé** (E5 fiche 25) : libellé « Remote Control » (`GameEditor.cs` ligne 695), titre de fenêtre « [Remote Control] » (ligne 1251) ; ouverture par Tools > Remote Control ou option `--remote` (`EditorAutomationOptions.cs` ligne 412). Commandes (chaînes littérales de `Remote/*Commands.cs`) : `world.create`, `world.open`, `world.entities`, `project.save`, `entity.create`, `entity.delete`, `entity.duplicate`, `entity.get`, `entity.rename`, `entity.reparent`, `component.add`, `component.remove`, `component.types`, `component.material_override`, `property.set`, `selection.get`, `selection.set`, `history.undo`, `history.redo`, `asset.list`, `asset.open`, `material.*`, `particle.*`, `sound.*`, `screen.get`, `screen.set_property`, `entity_asset.*`, `panel.list`, `panel.activate`, `panel.close`, `play.start`, `play.stop`, `play.status`, `capture.viewport`, `capture.window`, `logs.read`, `editor.status`.
- **Démos, samples et tests** : `Tools/automation-smokes.sh` lance l'éditeur construit (`CasaEngine.Editor/bin/Debug/net9.0-windows/CasaEngine.Editor.exe`) huit fois sur une copie de `Projects/SampleProject`, avec `--entity`, `--open-asset`, `--set-material-property`, `--create-particle-asset`, `--drop-particle-asset`, `--set-screen-property`, `--save-project`, `--play-smoke` ; écrit `sN-automation.txt`, `sN-hashes.txt`, `sN-exit.txt` (appelant : manuel, non vérifié). Tests : `CasaEngine.Tests/Editor/Remote/` (22 fichiers) ; `CasaEngine.Tests` référence les trois projets `Tools/` (E10).
- **Déclarations MCP** : `.mcp.json` à la racine, serveur `casa-editor`, commande `Tools/CasaEngine.Editor.Mcp/bin/Debug/net9.0/casa-editor-mcp.exe`, sans argument ; `.vscode/mcp.json` avec le même chemin sous `${workspaceFolder}`. Options : `casa-editor-mcp [--pid <id>]`, tout autre argument renvoie le code 2 (`Program.cs` lignes 21-22). `ServerInfo` nommé `casa-editor`, version `1.0.0`, liste d'outils rafraîchie toutes les 5 s. Le serveur MCP `casa-editor` a échoué à se connecter (`CONNECTION_CLOSED`) pendant les explorations E5 et E6 ; la cause n'a pas été recherchée.
- **Fonctionnalité partielle** : aucun relevé (E5, E6).
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** :
  - `Tools/CasaEngine.Editor.Cli/CliApp.cs` (`CliApp.TrySelectEditor`) et `Tools/CasaEngine.Editor.Mcp/EditorConnection.cs` : deux consommateurs de `RemoteEditorClient` ; E6 écrit que ce n'est pas un doublon, à confirmer seulement si la logique de sélection d'éditeur est dupliquée (non comparée).
- **Limites de lecture** : `Remote/` : noms de commandes seulement. `Remote.Protocol` : `RemoteDiscovery.cs` lu en partie, le reste non lu. `Cli` : `CliApp.cs`, `CliArguments.cs` lus lignes 1-90, `CliScript.cs` non lu. `Mcp` : `Program.cs` et `EditorConnection.cs` lignes 1-60 ; `EditorToolCatalog.cs` (corps) et `EditorToolCatalogState.cs` non lus ; la façon dont les commandes deviennent des outils MCP : non vérifiée.
- **Sources** : E5 (fiche 25 ; §C ; §G), E6 (§4, §5, §6, §10), E7.

## S33 — Démos et projets d'exemple

- **Périmètre** : `CasaEngine.Demos/` (79 fichiers de démo selon E7 ; 46 démos enregistrées), `Projects/` (23 sous-dossiers), `CasaEngine.Launcher/`, `CasaEngine.Tests/` (887 fichiers `.cs`, hors `bin/` et `obj/`). Les tests sont rattachés aux autres systèmes quand les noms de fichiers l'indiquent ; ce système porte la structure globale.
- **Types d'entrée** :
  - `CasaEngine.Demos/Program.cs` — `Program.Main()` — crée `DemosGame` puis `game.Run()` ; aucune option de ligne de commande lue.
  - `CasaEngine.Demos/DemosGame.cs` — `DemosGame` — `LoadContentPrivate()` (lignes 167-230) enregistre 46 démos par `AddDemo(new X(), Theme)` (ligne 264) ; contenu `Content/DemosGame.json` (lignes 123-124) ; `ReadMenuInput()` (ligne 511).
  - `CasaEngine.Demos/Demos/DemoUI/MainMenuScreen.cs` — `MainMenuScreen` — arbre de thèmes, fiche de la démo, boutons Launch et Quit.
  - `CasaEngine.Demos/DemoCycleAutomation.cs` — `DemoCycleAutomation` — variable `CASAENGINE_DEMO_CYCLE` (ligne 36), `TryCreate` (ligne 73).
  - `CasaEngine.Demos/DemoFrameStats.cs` — `DemoFrameStats` — `IsRequested` ; non ouvert.
  - `CasaEngine.Demos/Demos/DemoUI/DemoHelpOverlay.cs` — `DemoHelpOverlay` — aide F1 ou Start (chemin cité par `DemosGame.cs` ; fichier non ouvert).
  - `CasaEngine.Launcher/Program.cs` — `Program.Main(string[] args)` — `[STAThread]` (ligne 11) ; journaux `DebugLogger`, `FileLogger("log.txt")`, `LogVerbosity.Trace` ; `args[0]` pris sans vérification (ligne 18) ; fixe `EngineEnvironment.ProjectPath` ; contexte `GameSettings.CreateRuntimeContext()` avec `MguiViewRuntimeFactory` ; lance `CasaEngineGame`.
  - `Projects/SandBoxGame/SandBoxGame.cs` — `SandBoxGame : CasaEngineGame` — `LoadContent()` crée un monde en code (lu jusqu'à la ligne 80).
  - `Projects/CasaEngine.RPGDemo/GameModes/RPGActionGameMode.cs` — `RPGActionGameMode` (ligne 5) ; `Scripts/ScriptTitleScreenWorld.cs` — `ScriptTitleScreenWorld` (ligne 10).
  - `CasaEngine.Tests/UI/Backend/GpuDeviceHost.cs` — `GpuDeviceHost` — harnais GPU, un thread dédié par test GPU, `GraphicsDevice` réel sans fenêtre (lignes 11-15) ; message ligne 115 ; `Skip` ligne 202.
- **Composants d'entité exposés** : aucun propre à ce système. Les types moteur instanciés par les démos sont listés par E7 (section A.2) ; leur liste n'est pas exhaustive.
- **Outil d'éditeur associé** : rien relevé par l'exploration.
- **Démos, samples et tests** :
  - 46 démos par thème (E7 A.2) : Getting started 4 (`HelloWorldDemo`, `MovingAnEntityDemo`, `LoadingAModelDemo`, `EditorWorldDemo`) ; Rendering 8 (`StaticModelDemo`, `MaterialDemo`, `ParticleSystemDemo`, `LensFlareDemo`, `EnvironmentShowcaseDemo`, `MeshBlendModesDemo`, `StaticModelVertexColorsDemo`, `SkinnedTintBlendDemo`) ; Animation 5 (`SkinnedMeshDemo`, `RigidCharacterDemo`, `AnimationBlendDemo`, `AnimationIkDemo`, `SkeletalAnimationBlendingDemo`) ; Physics 4 (`Collision3dBasicDemo`, `Collision2dBasicDemo`, `TopDownElevationDemo`, `TriangleCollisionFieldDemo`) ; Gameplay 3 (`PlayerInputDemo`, `CoroutineDemo`, `SaveGameDemo`) ; Scene and views 4 (`SceneManagementDemo`, `SplitScreenDemo`, `RenderToTextureDemo`, `WorldResumeDemo`) ; Cutscenes 5 (`CutsceneMoveToDemo`, `CutsceneNavigateToDemo`, `CutsceneRolesDemo`, `CutsceneGesturesDemo`, `CutsceneManualClockDemo`) ; 2D and tile maps 4 (`TileMapDemo`, `TileMap3dDemo`, `TileMapSurfaceScreenDemo`, `Layers2dDemo`) ; UI 2 (`UIOverlayDemo`, `WorldSpaceUIDemo`) ; Audio 1 (`AudioDemo`) ; Engine validation 6 (`StaticShadowValidationDemo`, `ViewManagerSandbox`, `FrozenFrameDemo`, `ColorPipelineDemo`, `PbrMaterialDemo`, `ScreenFeedbackDemo`). E7 : 46 classes héritent de `Demo` et 46 appels `AddDemo` existent ; aucun fichier de démo sans `AddDemo`.
  - Variables d'environnement lues, pas d'argument de ligne de commande : `CASAENGINE_START_DEMO` (`ResolveStartupDemoIndex()`, ligne 270), `CASAENGINE_THEN_DEMO` et `CASAENGINE_THEN_DEMO_FRAME` (`TryRequestThenDemo()`), `CASAENGINE_DEMO_CYCLE`, `CASAENGINE_CAPTURE_SCREENSHOT_PATH`, `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS`, `CASAENGINE_DEMO_FRAME_STATS`, `CASAENGINE_DEMO_COLOR_PIPELINE`, `CASAENGINE_DEMO_TONEMAPPER`, `CASAENGINE_DEMO_EXPOSURE`, `CASAENGINE_DEMO_AA`, `CASAENGINE_DEMO_SSAO*`, `CASAENGINE_DEMO_BLOOM*`, `CASAENGINE_DEMO_BRIGHTNESS`, `CASAENGINE_DEMO_CONTRAST`, `CASAENGINE_DEMO_COLOR_OFFSET` (`ApplyColorPipelineHarness()`, ligne 910), `CASAENGINE_SHOW_DEBUG_OVERLAY`, `CASAENGINE_DEMO_SHOW_HELP`. Retour au menu : Échap ou Select ; aide : F1 ou Start.
  - `Projects/` : 23 sous-dossiers, dont trois paires projet de code et données (`CasaEngine.PerspectiveCameraSample` et `PerspectiveCameraSample`, `CasaEngine.RPGDemo` et `RPGDemo`, `CasaEngine.WalkMeshSample` et `WalkMeshSample`). Projets de jeu avec csproj : `CasaEngine.PerspectiveCameraSample`, `CasaEngine.RPGDemo`, `CasaEngine.WalkMeshSample`, `SandBoxGame`. Données seules : `BufferedResolutionSample`, `CutsceneAudioLifetimeSample`, `EmptyProject`, `OrientedSpriteSample`, `PerspectiveCameraSample`, `PixelUiSample`, `RPGDemo`, `SampleProject`, `SkinnedAnimationSample`, `SourceEffectSample`, `SpriteCutsceneSample`, `SpriteDrawOrderSample`, `TimedScreenSample`, `VideoAudioSample`, `VideoCameraTrackSample`, `VideoSample`, `VideoSpriteExitSample`, `VideoSpriteSample`, `WalkMeshSample`. Chaque démonstration est décrite dans E7 section B. Aucun fichier `*.editor.json` n'existe dans `Projects/`.
  - Tests : 887 fichiers `.cs`. Dossiers de premier niveau et nombre de fichiers : `AI/` 6, `Animation/` 38, `Application/` 23, `Assets/` 9, `Audio/` 108, `CharacterMotion/` 6, `Common/` 1, `Configuration/` 7, `ContentBrowser/` 10, `Controls/` 1, `Core/` 3, `Cutscenes/` 45, `Dialogue/` 9, `Editor/` 122, `EditorServices/` 71, `Gameplay/` 3, `Geometry/` 2, `Graphics/` 9, `Input/` 10, `Log/` 2, `Packing/` 5, `Particles/` 18, `Physics/` 54, `RPGDemo/` 3, `Rendering/` 153, `SaveGames/` 7, `Scene/` 43, `ScreenEditor/` 13, `Scripting/` 17, `Serialization/` 1, `TileMap/` 16, `Time/` 1, `UI/` 41, `Video/` 26, racine 4 (`AllocationWindow.cs`, `GlobalUsings.NamespaceCleanup.cs`, `MguiDataBindingCollection.cs`, `ProjectEnvironmentCollection.cs`). Le système couvert est déduit des noms de fichiers, les 887 fichiers n'ont pas été ouverts. Tests de données de démos : trois fichiers `*DemoDataTests.cs`, `DemoWorldTests.cs`, `DemoMainMenuTests.cs`, `DemoHelpOverlayTests.cs`.
  - Tests GPU : 58 fichiers nommés `*Gpu*.cs` ; skip explicite vu en deux endroits seulement (`GpuDeviceHost.cs:202`, `Video/WorldVideoHarness.cs:164`) ; le comportement des autres sans GPU : non vérifié. Harnais sans GPU : `UI/HeadlessUiTestHarness.cs`, `ContentBrowser/ContentBrowserViewTestHarness.cs`, `EditorServices/EditorWorldSleepServiceTests.cs`. Les démos `MeshBlendModesDemo`, `SkinnedTintBlendDemo`, `RigidCharacterDemo` exigent une fenêtre et ne sont pas lancées par leurs tests de données.
- **Fonctionnalité partielle** :
  - `CasaEngine.Launcher/Program.cs:18` — `args[0]` utilisé sans vérification : un lancement sans argument lève une exception d'index (vérifié par E6). La ligne 17 est un commentaire contenant un chemin de développement.
- **Mentions PSX ou décompilation établies** : rien rattaché à ce système ; les mentions des démos et des tests sont citées dans les systèmes concernés (audio en S20, couches de fond en S18, semi-transparence en S15 et S16). E7 : aucune mention de décompilation ni de reverse engineering dans son périmètre.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** :
  - `CasaEngine.Demos/Demos/CutsceneGesturesDemo.cs` et `CutsceneManualClockDemo.cs` : même attaque écrite en cutscene.
  - `CasaEngine.Demos/Demos/CutsceneRolesDemo.cs` et `CutsceneGesturesDemo.cs` : rôle `$attacker` lié à chaque acteur.
  - `CasaEngine.Demos/Demos/TriangleCollisionFieldDemo.cs` et `Projects/WalkMeshSample/` (code dans `Projects/CasaEngine.WalkMeshSample/`) : un personnage marche sur un maillage de collision à plusieurs niveaux.
  - `TileMapDemo.cs`, `TileMapSurfaceScreenDemo.cs`, `TileMap3dDemo.cs` : même carte de tuiles dans des espaces différents.
  - `MeshBlendModesDemo.cs` et `SkinnedTintBlendDemo.cs` : blend additif et soustractif.
  - `Projects/VideoSpriteSample/` et `Projects/VideoSpriteExitSample/` : même clip `Videos/clip.mdecvideo`, même boucle de cutscene ; le README de `VideoSpriteExitSample` cite `VideoSpriteSample`.
  - `Projects/VideoSample/` et `Projects/VideoAudioSample/` : le README de `VideoAudioSample` dit « It is `VideoSample` with a track ».
  - `Projects/VideoSample/`, `VideoSpriteSample/`, `VideoSpriteExitSample/`, `VideoCameraTrackSample/` : même fichier `clip.mdecvideo` d'après les README (à confirmer en comparant les fichiers).
  - `Projects/PerspectiveCameraSample/` et `Projects/OrientedSpriteSample/` : même `PictureOffsetKeys` et même DLL copiée.
  - `Collision2dBasicDemo.cs` et `Collision3dBasicDemo.cs` : mêmes classes de collision dans deux espaces ; E7 précise que ce n'est pas un doublon au sens strict.
  - `CasaEngine.Launcher` et `CasaEngine.Editor` : E6 note que le lanceur fait le même lancement que l'éditeur (non lu en détail) ; à confirmer si besoin.
- **Limites de lecture** : contenu des 887 fichiers de tests non ouvert ; corps de la plupart des démos non lu ; assets de `Projects/` comptés, non lus (plus de 1 600 fichiers hors `bin/` et `obj/`) ; `.cs` de `CasaEngine.RPGDemo` lus par noms ; `SandBoxGame.cs` lu jusqu'à la ligne 80 ; mondes `.world` non ouverts ; README de projets repris tels quels, leurs affirmations non vérifiées par exécution (par exemple « Status of the check » de `VideoAudioSample/README.md`) ; types moteur des démos relevés par motif `new X`. `CasaEngine.Launcher` : `launchSettings.json` et `app.manifest` non lus, aucun appelant trouvé ; E7 le classe hors périmètre alors que E6 le lit. Rien n'a été construit, testé ni lancé.
- **Sources** : E6 (§8), E7 (§A, §B, §C, §E), E10 (§A2).

## S34 — Outillage du dépôt

- **Périmètre** : `Tools/check-docs.sh`, `Tools/migrate-sprite-collisions-to-keyframes.py`. `Tools/automation-smokes.sh` est rattaché à S32. `Tools/` contient 3 scripts et 3 sous-dossiers de projet (Cli, Mcp, Remote.Protocol).
- **Types d'entrée** :
  - `Tools/check-docs.sh` — script bash — vérifie la disposition de `docs/` : README manquant, fichier non indexé, lien cassé, `Status:` et `Verified against:` manquants dans l'en-tête de `docs/engine` et `docs/editor` ; usage `bash Tools/check-docs.sh [--strict] [--no-header] [--root <dir>] [--only <fichier>...]` ; lit `docs/**/*.md` (via `fd -e md`) ; sortie `KIND<TAB>file<TAB>detail`, code 1 avec `--strict` en cas de violation ; corps après la ligne 60 non lu.
  - `Tools/migrate-sprite-collisions-to-keyframes.py` — script Python 3 — reconstruit `collision_keyframes` dans les `.anim2d` à partir des tableaux `collisions` des `.sprite` du projet RPGDemo (d'après la docstring) ; usage `python Tools/migrate-sprite-collisions-to-keyframes.py <project_root> [--dry-run] [--swap-profiles]` ; `--swap-profiles` échange `DamageableVolume` et `AttackVolume` pour `sword_*` et `player_*` ; lit et écrit `*.sprite` et `*.anim2d` ; la docstring annonce « stdlib only » ; corps non lu.
- **Composants d'entité exposés** : aucun.
- **Outil d'éditeur associé** : rien relevé par l'exploration.
- **Démos, samples et tests** : rien relevé par l'exploration.
- **Fonctionnalité partielle** : aucun vu (40 premières lignes du script Python, 60 premières du script bash).
- **Mentions PSX ou décompilation établies** : rien relevé par l'exploration.
- **Soupçons d'imitation PSX (non établis, à confirmer par l'auteur)** : rien relevé par l'exploration.
- **Doublons candidats (à confirmer)** : aucun relevé.
- **Limites de lecture** : comportement de `check-docs.sh` au-delà de l'en-tête et de `migrate-sprite-collisions-to-keyframes.py` au-delà de la docstring non vérifié. L'extension `.anim2d` vient de la docstring et `Constants.cs:17` la confirme ; E5 écrit `.animation2d` pour la route de l'éditeur, E5 précisant que ses littéraux d'extension ne sont pas vérifiés.
- **Sources** : E6 (§10).

## Dépendances entre projets

Source : E10 (partie A), chemins relatifs à la racine du dépôt, `bin/` et `obj/` exclus. Aucun build ni test lancé.

### Solutions

`CasaEngine.MonoGame.sln` compte 12 projets : `CasaEngine`, `CasaEngine.RPGDemo`, `CasaEngine.Launcher`, `SandBoxGame`, `CasaEngine.Demos`, `MGUI.Shared`, `MGUI.Core`, `MGUI.MonoGame.Integration`, `MGUI.Rendering.Abstractions`, `MGUI.FontStashSharp`, `CasaEngine.PerspectiveCameraSample`, `CasaEngine.WalkMeshSample`.

`CasaEngine.Editor.MonoGame.sln` compte 17 projets : `GizmoTools`, `CasaEngine.Shaders`, `CasaEngine.Compiler`, `CasaEngine.DotNetCompiler`, `MGUI.Core`, `MGUI.Shared`, `CasaEngine.Editor`, `MGUI.FontStashSharp`, `CasaEngine.EditorServices`, `CasaEngine`, `MGUI.MonoGame.Integration`, `MGUI.Rendering.Abstractions`, `NvgSharp.MonoGame`, `NvgSharp.Text.MonoGame`, `CasaEngine.Editor.Remote.Protocol`, `CasaEngine.Editor.Cli`, `CasaEngine.Editor.Mcp`. E10 écrit 18 projets dans son intitulé alors que sa propre liste en compte 17 ; la valeur 17 est la valeur vérifiée. Les dossiers de solution ne sont pas listés.

Fichiers MSBuild racine : `Directory.Build.props` définit `DotNetVersion` = 9.0, `BaseTargetFramework` = `net$(DotNetVersion)` et `WindowsTargetFramework` = `net$(DotNetVersion)-windows`. `Directory.Packages.props` active `ManagePackageVersionsCentrally` et `CentralPackageVersionOverrideEnabled` et déclare 27 `PackageVersion`.

### Projets hors MGUI et NvgSharp (18 csproj)

BTF = `$(BaseTargetFramework)`, WTF = `$(WindowsTargetFramework)`. « non déclaré » : absent du fichier.

| Projet | TFM | OutputType | ProjectReference | PackageReference |
|---|---|---|---|---|
| `CasaEngine/CasaEngine.csproj` | WTF | Library | `MGUI.FontStashSharp`, `MGUI.Core`, `MGUI.Shared` (lignes 32-34) | BepuPhysics, FontStashSharp.MonoGame, MonoGame.Framework.DesktopGL, MonoGame.Content.Builder.Task, Newtonsoft.Json, NVorbis, SharpGLTF.Core, SharpGLTF.Toolkit, StbImageSharp, YarnSpinner |
| `CasaEngine.AposShapes` | WTF | non déclaré | `CasaEngine` | Apos.Shapes |
| `CasaEngine.Compiler` | BTF | non déclaré | aucun | YarnSpinner.Compiler |
| `CasaEngine.Demos` | WTF | WinExe | `CasaEngine` | FontStashSharp.MonoGame, MonoGame.Framework.DesktopGL, MonoGame.Content.Builder.Task |
| `CasaEngine.DotNetCompiler` | BTF | non déclaré | `CasaEngine.Compiler` | Microsoft.CodeAnalysis.CSharp |
| `CasaEngine.Editor` | WTF | WinExe | `CasaEngine`, `CasaEngine.EditorServices`, `CasaEngine.Shaders`, `GizmoTool`, `MGUI.Core`, `MGUI.FontStashSharp`, `MGUI.Shared`, `NvgSharp.MonoGame`, `NvgSharp.Text.MonoGame`, `Tools/CasaEngine.Editor.Remote.Protocol` (lignes 21-30) | MonoGame.Framework.DesktopGL, MonoGame.Content.Builder.Task |
| `CasaEngine.EditorServices` | WTF | Library | `CasaEngine`, `MGUI.Core`, `MGUI.Shared` | AssimpNetter |
| `CasaEngine.Launcher` | WTF | WinExe | `CasaEngine` | FontStashSharp.MonoGame, MonoGame.Framework.DesktopGL, MonoGame.Content.Builder.Task |
| `CasaEngine.Shaders` | BTF | non déclaré | aucun | MonoGame.Framework.DesktopGL |
| `CasaEngine.Tests` | WTF | non déclaré | `CasaEngine.Compiler`, `CasaEngine`, `CasaEngine.Editor`, `CasaEngine.EditorServices`, `CasaEngine.Shaders`, `Tools/Remote.Protocol`, `Tools/Editor.Cli`, `Tools/Editor.Mcp`, `Projects/CasaEngine.RPGDemo` | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, Microsoft.CodeAnalysis.CSharp, coverlet.collector |
| `GizmoTool/GizmoTools.csproj` | WTF | Library | aucun | FontStashSharp.MonoGame, MonoGame.Framework.DesktopGL |
| `Projects/CasaEngine.PerspectiveCameraSample` | WTF | Library | `CasaEngine` | MonoGame.Framework.DesktopGL |
| `Projects/CasaEngine.RPGDemo` | WTF | Library | `CasaEngine` | FontStashSharp.MonoGame, MonoGame.Content.Builder.Task, MonoGame.Framework.DesktopGL |
| `Projects/CasaEngine.WalkMeshSample` | WTF | Library | `CasaEngine` | MonoGame.Framework.DesktopGL |
| `Projects/SandBoxGame` | WTF | WinExe | `CasaEngine` | FontStashSharp.MonoGame, MonoGame.Framework.DesktopGL, MonoGame.Content.Builder.Task |
| `Tools/CasaEngine.Editor.Cli` | BTF | Exe | `CasaEngine.Editor.Remote.Protocol` | aucun |
| `Tools/CasaEngine.Editor.Mcp` | BTF | Exe | `CasaEngine.Editor.Remote.Protocol` | ModelContextProtocol |
| `Tools/CasaEngine.Editor.Remote.Protocol` | BTF | Library | aucun | aucun |

Les csproj d'Editor, Compiler, Shaders et Tests n'ont pas d'`OutputType` explicite. `CasaEngine.Editor` contient une cible `RestoreDotnetTools` (ligne 37) ; `CasaEngine.Launcher.csproj` en a une aussi (E6, `dotnet tool restore`). Les `PackageVersion` de `Directory.Packages.props` non référencés par ces csproj sont : Microsoft.VisualStudio.VsixColorCompiler, MonoGame.Extended, MonoGame.Extended.Content.Pipeline, Portable.Xaml, Prism.Core, SpriteFontPlus. Les csproj de MGUI et NvgSharp n'ont pas été examinés pour ce point.

### Références vers MGUI et NvgSharp

- `CasaEngine/CasaEngine.csproj` (lignes 32-34) vers `MGUI/MGUI.FontStashSharp`, `MGUI/MGUI.Core`, `MGUI/MGUI.Shared`.
- `CasaEngine.EditorServices/CasaEngine.EditorServices.csproj` (lignes 14-15) vers `MGUI/MGUI.Core`, `MGUI/MGUI.Shared`.
- `CasaEngine.Editor/CasaEngine.Editor.csproj` (lignes 25-29) vers `MGUI/MGUI.Core`, `MGUI/MGUI.FontStashSharp`, `MGUI/MGUI.Shared`, `NvgSharp/src/XNA/NvgSharp.MonoGame.csproj`, `NvgSharp/src/NvgSharp.Text/NvgSharp.Text.MonoGame.csproj`.
- Aucun autre csproj hors MGUI et NvgSharp ne référence MGUI ou NvgSharp.

### Frontière runtime et éditeur

- `CasaEngine/CasaEngine.csproj` ne référence que `MGUI.FontStashSharp`, `MGUI.Core` et `MGUI.Shared` ; il ne référence ni `CasaEngine.Editor` ni `CasaEngine.EditorServices`.
- `rg -l "using CasaEngine\.Editor" CasaEngine --glob "*.cs"` : 0 fichier.
- `rg -l "using CasaEngine\.EditorServices" CasaEngine --glob "*.cs"` : 0 fichier.
- `rg -n -i "EditorServices|CasaEngine\.Editor" CasaEngine --glob "*.csproj"` : 0 ligne.

### Comptes de mentions PSX (E10, partie B)

Motifs `psx`, `playstation`, `\bspu\b`, `mdec`, `decomp`, `reverse.engineer`. Total : 127 fichiers `.cs` (55 dans `CasaEngine`, 65 dans `CasaEngine.Tests`, 3 dans `CasaEngine.Demos`, 2 dans `CasaEngine.Editor`, 1 dans `CasaEngine.EditorServices`, 1 dans `CasaEngine.Shaders`) ; aucune ligne dans `Projects/`, `Tools/`, `GizmoTool/`, `CasaEngine.Launcher/`, `CasaEngine.Compiler/`, `CasaEngine.DotNetCompiler/`, `CasaEngine.AposShapes/`. Shader : `CasaEngine/Content/Shaders/PsxQuad.fx` (une ligne, ADR-0068) ; aucun `.fxh` ni `.hlsl`. Documents : 20 fichiers de `docs/engine/` (19 documents et le `README.md`), 1 de `docs/editor/` (`audio-profiler-panel.md`), 35 de `docs/decisions/` (comptes par fichier dans E10 B3).

Faux positifs signalés par E10 : `mdec` dans `adpcmdecoder` (`WavDecoder.cs`, `AdpcmDecoder.cs`, `IAudioBusBackend` et autres) ; `decomp` dans `fadecompletion` (`AudioFadeCompletion.cs`) et `GetDecomposed` (`GltfRiggedModelReader.cs`) ; `decomp` dans `LineHelper.cs` (convex decomposition) et `MatrixExtensions.cs` (`DecomposeYawPitchRoll`) ; `PlayStation` dans `CasaEngine.Shaders/TargetPlatform.cs` (« Sony PlayStation4 »), signalé en S12. Soupçons bruts de E10, sans conclusion : le motif de frames capte 50 fichiers et 242 lignes (il capte aussi `KeyframeCount`, `SampleFrameCount`, `FrameCount`) ; le motif de virgule fixe capte 11 fichiers, et `[Ff]ixed[Pp]oint` ne donne aucune ligne. Ce motif ne voit pas l'écriture en deux mots : des commentaires nomment la virgule fixe dans `CharacterControllerComponent.cs:1012-1013`, `SimulationSpacePolicy.cs:169`, `ScreenEffectService.cs:14` et `CharacterControllerSettings.cs:121` (recherches du coordinateur et de la relecture sur `16\.16` et `fixed-point`, non exhaustives).

## Éléments non rattachés

Éléments vus par les rapports que la liste des 34 systèmes ne place nulle part. Le plan propose un système pour chacun (proposition P21 de `openspec/changes/retrodocument-engine-and-editor/design.md`) ; la revue du système le confirme ou le corrige.

- Composants d'entité cités par E2 sans système attribué : `DepthSortable2DComponent`, `RenderProjectionComponent`, `Line3dRendererComponent`, `Renderer2DComponent`.
- `ObjCollisionMeshImporter` (E3) : importeur de maillage de collision ; système non attribué.
- `RiggedModelToStaticModelConverter` (E3) : convertisseur ; système non attribué.
- Rôle général de `CasaEngine.EditorServices/` (144 fichiers `.cs`, 25 ouverts) : dossiers non lus `Materials/`, `Particles/`, `Textures/`, `StaticModels/`, `History/`, `PlayMode/`, `ScreenEditor/` (sauf `UIScreenDocumentFileWriter.cs`), `Audio/` (en-tête de `EditorAudioMixerAssetJsonWriter.cs` seul), `Scaffolding/` (en partie), `EditorWorldWriter.cs`, `EditorEntityWriter.cs`, `EditorProjectSession.cs`, `Physics/CollisionTriangleMeshWriter.cs`, la plupart de `Cutscenes/`.
- Classifieur `AssetPreview` de `CasaEngine.EditorServices/AssetPreview/` (lu par recherche seulement).
- `CasaEngine.Editor/Runtime/DebugTools/AxisComponent.cs:71` — `//TODO : compute with screen height/width and aspect ratio`. L'audit principal le range en S29 (section 6.2), d'après son dossier.
- `CasaEngine.Editor/Controls/ContextualPanels/` et `ContextualPanelDefinition` : contenu non lu.
- `CasaEngine.Editor/Styling/`, `Diagnostics/` (`EditorPerformanceProbe.cs`), `Runtime/Overlays/`, `Runtime/Rendering/` : noms seulement.
- `CasaEngine.Editor/Content/` : fichiers `.mgcb` et icônes, hors périmètre utile (E5).
- `CasaEngine.Tests/` racine : `AllocationWindow.cs`, `GlobalUsings.NamespaceCleanup.cs`, `MguiDataBindingCollection.cs`, `ProjectEnvironmentCollection.cs` (comptés en S33).
- Fichiers racine du socle : `GlobalUsings.cs` et cinq fichiers `InternalsVisibleTo.*.cs` (E1).
- `Licences/`, à la racine du dépôt (textes de licence ; E1 le plaçait à tort sous `CasaEngine/`) : non ouvert.
- `CasaEngine.Compiler/` : `CallArguments.cs`, `ParameterArgument.cs`, `Results/*`, `Dialogue/YarnDialogueCompilationResult.cs` ; `CasaEngine.DotNetCompiler/` : `DotNetDynamicScriptController.cs` (lignes 1-120 lues), `CodeTemplate.cs`, `ClassCodeTemplate.cs`, `MethodBodyCodeTemplate.cs`, `CSharp/*`, `DotNetCallArguments.cs`, `ParameterDefinition*.cs` ; appelants de production de `CSharpDynamicScriptController` et `DotNetDynamicScriptController` : non trouvés dans le périmètre de E6.

## Chemins introuvables

Un seul, corrigé dans ce document : `CasaEngine/Licences/` n'existe pas, le dossier est `Licences/` à la racine du dépôt. Les autres chemins cités par E1, E2, E3, E4, E5, E6 et E7 ont été vérifiés par `fd`, `rg` ou un test d'existence ; tous existent à la date de l'audit. Deux faux manquants viennent de l'extraction : `CasaEngine.Demos/CasaEngine.Demos.cs` est en réalité `CasaEngine.Demos/CasaEngine.Demos.csproj`, et `editor.preferences.json` se trouve sous `%APPDATA%`, hors dépôt par conception. Les chemins relatifs aux dossiers de `Projects/` cités sans vérification individuelle sont ceux de E7 ; les chemins des fichiers `.mgcb` et des assets n'ont pas été vérifiés un par un.

