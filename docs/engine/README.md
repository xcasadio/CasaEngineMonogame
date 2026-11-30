# Engine documentation (`docs/engine/`)

One line per document, grouped by theme. Each document starts with a header block (`Status`, `Verified against`, `Summary`, `Code`) and describes what the code contains; design that is not implemented lives in a sibling `<name>-design-notes.md` (ADR-0165). Decisions are in [../decisions/README.md](../decisions/README.md).

## Animation

<!-- docs-restructure: T4.1 -->

- [animation-blend-demo.md](animation-blend-demo.md) — Implemented. The `Animation blend demo` of `CasaEngine.Demos`: seven pages that show the animation runtime (blend tree, blend spaces, cross-fades, layers, additive, root motion) on the `kid_idle`, `kid_walk` and `kid_run` clips.
- [animation-ik-demo.md](animation-ik-demo.md) — Implemented. `AnimationIkDemo`, the showcase of the two-bone IK solver on the `kid_idle` skinned character, with a debug view of the chain, target and pole.
- [skinned-mesh-animation.md](skinned-mesh-animation.md) — Implemented. How `SkinnedMeshComponent` draws rigid-part characters (vertex colour, meshes without texture) and how its animation is played: step interpolation and playback control.
- [animation-clip-loop-period.md](animation-clip-loop-period.md) — Implemented. `AnimationClip.LoopPeriodSeconds`, the length of one looped cycle when it differs from the clip duration, and what honours it.
- [animation-foot-lock.md](animation-foot-lock.md) — Implemented. `FootLockController` pins a stance foot's ankle to the world through two-bone IK, and `SkinnedMeshComponent.AttachFootLock` drives it. Covers usage, settings, controller API and limits.
- [animation-motion-matching.md](animation-motion-matching.md) — Design only. Scope, prerequisites and phase-1 architecture proposed for a motion matching research layer. No motion matching code exists; the document lists the existing animation foundations it would reuse.
- [animation-deformer-support-policy.md](animation-deformer-support-policy.md) — Partial. Which deformation paths the runtime supports (bone skinning, morph targets) and the limits of morph application. Morph data import is not in the code; see the design notes.
- [animation-deformer-support-policy-design-notes.md](animation-deformer-support-policy-design-notes.md) — Design only. Import-side policy and future extension points of the deformer support policy, moved from the main document because the code does not contain them.
- [animation2d-composed-format-v1.md](animation2d-composed-format-v1.md) — Implemented. The `.anim2d` JSON format of composed (multi-part) 2D sprite animations, its load rules, the runtime sampler, the logical tick clock of `AnimatedSpriteComponent`, and the limits of the format.

## Rendering, materials, shaders, lighting

<!-- docs-restructure: T4.2 -->

- [materials-workflow.md](materials-workflow.md) — workflow cible des materials (authoring → runtime).
- [materials-sources-of-truth.md](materials-sources-of-truth.md) — sources de vérité materials/shaders.
- [material-hot-reload-flow.md](material-hot-reload-flow.md) — flux de hot reload des materials.
- [shader-naming-convention.md](shader-naming-convention.md) — convention de nommage des shaders.
- [effect-file-inventory.md](effect-file-inventory.md) — inventaire des fichiers `.fx` / `.fxh` et leurs consommateurs.
- [light-component.md](light-component.md) — `LightComponent`.
- [environment-system-v1.md](environment-system-v1.md) — système d'environnement V1.
- [lit-ambient-and-ambient-source.md](lit-ambient-and-ambient-source.md) — terme ambiant des matériaux éclairés (couleur de surface appliquée une fois) et source d'ambiant `AmbientSource` (`Auto` / `Flat`) d'un monde.
- [lit-detail-texture.md](lit-detail-texture.md) — texture de détail de `LitDiffuseMaterial` (`DetailTexture`, `DetailTiling`, formule `base * 2 * détail`, limites).
- [shadow-settings.md](shadow-settings.md) — réglages d'ombre directionnelle du monde (`ShadowSettings` : mode `OccludeDirectLight` / `MultiplyLitColor` et teinte, rayon de filtre, fondu, profondeur de carte, biais de profondeur, limites).
- [texture-mipmaps.md](texture-mipmaps.md) — chaîne de mipmaps du chargeur de textures (`Texture2DLoader.GenerateMipmaps`, `MipmapChain`, rafraîchissement d'une texture peinte à l'exécution).
- [color-pipeline.md](color-pipeline.md) — pipeline couleur `Legacy` / `LinearHdr` (clé `color_pipeline`, ordre de l'image, décodage shader ou CPU, tonemapping, limites connues ; ADR-0104 à ADR-0108, bloom compris ; FXAA et SSAO, ADR-0113, ADR-0114 et ADR-0116).
- [pbr-rendering.md](pbr-rendering.md) — rendu PBR metallic-roughness (matériau `lit-pbr`, IBL et sondes de réflexion, bloom, transparent, skinné, import glTF, coût, limites ; ADR-0103 à ADR-0116, clear coat, FXAA et SSAO compris).
- [render-stats-demo-workflow.md](render-stats-demo-workflow.md) — workflow de la démo de render stats.

## 2D rendering, cameras, sprites, screen effects, layers

<!-- docs-restructure: T4.3 -->

- [rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md) — espaces de rendu 2D/3D (caméra ortho, tilemap 3D, render-to-texture, pixel-perfect).
- [screen-effects.md](screen-effects.md) — fondu/teinte plein écran V1 : `ScreenEffectService` (rampe sans MonoGame), `ScreenEffectComponent` (cran `RenderPass2D.ScreenEffects`, formule de placement caméra-annulée), `SpriteBlendMode.Additive`/`.Subtractive`, action de cutscene `FadeScreen`, action d'écran `fade_screen`, pas exact par image.
- [scrolling-layers.md](scrolling-layers.md) — mécanisme des couches défilantes V1 : `ScrollingLayerService` (parallaxe/auto-défilement/cadence par tick entier, sans type GPU), `ScrollingLayerComponent` (résolution des textures, ciseaux en paramètre, soumission des quads couvrants), politique Z = 0.
- [cellular-layers.md](cellular-layers.md) — mécanisme des couches à cellules V1 (le second mode de fond d'Alundra) : `CellularLayerService` (dérive/période/parallaxe par cellule, `WaveX` sans état, cadence V-animation et `WaveTick`, sans type GPU), `CellularLayerComponent` (résolution des planches par `PalDex`, soumission cellule par cellule), mécanisme parallèle à `scrolling-layers.md` et non une extension.
- [perspective-camera-component.md](perspective-camera-component.md), section « Migrating a file that names an old camera » — les anciennes caméras sont retirées (ADR-0149) ; comment réécrire un fichier qui en nomme une.
- [oriented-sprites.md](oriented-sprites.md) — un sprite statique est dessiné avec la transformation de monde de son composant (ADR-0151) : sprite tourné, image attachée à une caméra par la hiérarchie, formule d'échelle au pixel, visibilité (ADR-0152), limites.
- [camera-behaviour-components.md](camera-behaviour-components.md) — composants de comportement de caméra (ADR-0148) : `OrbitCameraComponent` (cible, distance, lacet, tangage ; pose une caméra simple, piloté par la navigation de vue et `ScriptArcBallCamera`) et `Follow2dCameraComponent` (suivi 2D avec zone morte et limites).
- [static-sprite-component.md](static-sprite-component.md) — `StaticSpriteComponent` : champs JSON `color`, `blend_mode` et `is_visible` (ADR-0129), résolution du sprite nommé à `InitializeWithWorld`, ordre de dessin d'un sprite mélangé avec ou sans `DepthSortable2DComponent`, lien vers le film du monde (ADR-0130), convention 2D mesurée, déplacement et teinte dans le temps.
- [sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md) — semi-transparence PSX par texel d'un sprite : champ `SpriteData.PsxSemiTransparency` (`psx_semi_transparency`), deux dessins disjoints par fenêtres d'alpha brut (`AlphaWindow`), états de mélange des modes 0 à 3, capacité de la file au-delà de 10 000 entrées, démos qui lisent leur back-buffer.
- [effect-quads.md](effect-quads.md) — quads d'effets du jeu (ADR-0071) : `EffectQuad` (planche, fenêtre brute, quatre coins du monde, mode PSX, clé de tri), `EffectQuadService` (sans GPU, planches en `Guid`, image poussée qui persiste jusqu'au prochain `SetFrame` ou `Clear`), `EffectQuadComponent` (résolution des planches par handles comptés, couture `ResolveTextures` qui enregistre la version, soumission par `DrawPsxQuad`, ne trie pas), démo `Effect quads` comparée à une prévision exacte.
- [frozen-frame.md](frozen-frame.md) — image figée (ADR-0086) : `FrozenFrameService` (sans GPU : option `RetainLastFrame` éteinte par défaut, `RequestCapture`/`ShowBase`/`Release`, `LastCapture`), `FrozenFrameComponent` (superposition d'ordre -100 sous le voile), contrat « image du tour précédent, interface et voiles compris », devoir de libérer, limites, démo `Frozen frame demo`.

## Tilemaps, particles, video

<!-- docs-restructure: T4.4 -->

- [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md) — gestion moderne de la profondeur des TileMaps.
- [particle-system-features.md](particle-system-features.md) — spécification fonctionnelle du système de particules.
- [particle-system-v1-v2-migration.md](particle-system-v1-v2-migration.md) — migration particules V1 → V2.
- [video.md](video.md) — lecture de vidéos MDEC ([ADR-0128](../decisions/0128-the-engine-plays-mdec-videos-through-a-video-element.md)) : spécification du flux MDEC que le décodeur suit, conteneur `.mdecvideo`, lecteur, balise `<Video>`, saut, action `PlayVideo`, limites et mesure de décodage, composant vidéo du monde `VideoSpriteComponent` et action `PlayVideoSprite` ([ADR-0130](../decisions/0130-a-world-video-component-and-an-any-key-input.md)), action `StartVideoSprite`, dont le film va à sa fin après la cutscene ([ADR-0132](../decisions/0132-a-world-video-can-run-to-its-end-after-its-cutscene.md)) (en anglais). Le côté écrans de données est dans [data-driven-screens.md](data-driven-screens.md#video-element-and-playvideo).

## Physics and collision

<!-- docs-restructure: T4.5 -->

- [collision-2d-3d-architecture.md](collision-2d-3d-architecture.md) — architecture cible de la collision 2D / 2.5D / 3D : une seule simulation 3D, espace de simulation comme politique du monde, couches Shape/Fixture/Body/World, canaux et profils, volumes et champs, backend bepuphysics2 (décisions D1 → D6, ADR-0003 → ADR-0009).

## Gameplay and scripting

<!-- docs-restructure: T4.6 -->

- [gameplay-mode.md](gameplay-mode.md) — concept `GameplayMode` (règles de gameplay par `World`).
- [world-execution-policy.md](world-execution-policy.md) — règle d'exécution propre à un `World` (`ExecutionPolicyOverride`, règle `EditorLivePreview`, `RaiseGameplayNotifications`, `UpdatePhysicsEngine` par monde) (ADR-0146).
- [character-controller-features.md](character-controller-features.md) — spécification du Character Controller.
- [navigation-engine-features.md](navigation-engine-features.md) — navigation des personnages.
- [coroutines_specifications.md](coroutines_specifications.md) — spécification du système de coroutines.
- [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md) — séquences scriptées avec commandes séquentielles async/coroutine.
- [yarn_spinner_integration.md](yarn_spinner_integration.md) — intégration de Yarn Spinner (dialogues).
- [dialogue-choices-and-bitmap-fonts.md](dialogue-choices-and-bitmap-fonts.md) — choix de dialogue et police bitmap dans le pipeline de dialogue existant (`DialogueService`, `IDialoguePresenter`, `DialogueScreen`) ; remplacement du balisage de la boîte par un asset du projet (`DialogueScreenAsset`) et son contrat d'éléments.
- [world-message-bus-migration-notes.md](world-message-bus-migration-notes.md) — bus de messages scopé au `World` (pattern recommandé).
- [player-input.md](player-input.md) — façade `PlayerInput` par joueur (gates input enable / routage par vue / capture UI).
- [gameplay-possession.md](gameplay-possession.md) — possession `Controller`/`Entity` (`Possess`/`UnPossess`, pilotage de `CharacterControlMode`) et multi-joueur local.

## Audio

<!-- docs-restructure: T4.7 -->

- [audio-system.md](audio-system.md) — système audio V1 : bus de mixage (et, sous le backend logiciel, graphe de bus avec effets, départs, ducking, limiteur, fondus à l'échantillon et snapshots, ADR-0059), asset `.sound` (variations aléatoires et priorité de vol de voix, ADR-0063), écouteur, sons 2D et 3D, Doppler et paramètres de jeu (ADR-0064), asset de mixeur `.audioMixer` du projet (ADR-0067), SFX one-shot/loop, streaming des musiques (fade, crossfade), `SoundEmitterComponent`, actions de cutscene, règles play-in-editor et limites connues.
- [psx-spu.md](psx-spu.md) — SPU PlayStation logiciel (ADR-0058, ADR-0062) : registres, ADPCM, ADSR, bruit, PMON, réverbération, tables par défaut (`CreateDefault`) ou fournies par l'appelant, hébergement par le backend logiciel (`AudioService.TryCreatePsxSpu`, `PsxSpuPort`), bornes et ordre des écritures, points de précision ouverts.

## Resources, save games, persistence, demos, runtime UI

<!-- docs-restructure: T4.8 -->

- [asset-handles-and-bitmap-fonts.md](asset-handles-and-bitmap-fonts.md) — seule API des ressources : handles comptés sur une instance unique par ressource (`AssetContentManager.Acquire<T>`), copies pour les modèles (`LoadCopy<T>`), objets fabriqués (`Register`, `Replace`), libération différée au début de chaque changement de monde (`CollectUnreferenced`), détachement de tout l'arbre d'une entité jetée ; polices bitmap `.fnt` comme ressources et registre de polices du jeu (`CasaEngineGame.UIFonts`) résolu par nom de famille dans le XAML (ADR-0036, ADR-0037).
- [save-games.md](save-games.md) — service de sauvegarde de partie au runtime (ADR-0044) : `SaveGameService` (`GameSettings.SaveGames`), objet `ISaveGameData` sérialisé par une archive symétrique, formats JSON et binaire, résultats, contrat de validation par le jeu.
- [component-persistence.md](component-persistence.md) — chargement et sauvegarde des composants, propriétés `[SerializedProperty]` des composants de jeu (ADR-0118).
- [demos-main-menu.md](demos-main-menu.md) — écran principal de `CasaEngine.Demos` dans un monde « menu » (liste des démos par thème et fiche, thème Dark de MGUI), un monde neuf par démo, retour au menu par Échap ou Select, fiche et panneau d'aide de chaque démo, parcours par thèmes, entrées clavier et manette par la configuration `demos-input.buttonsMapping`, ajout d'une démo, automatisation (`CASAENGINE_START_DEMO`, `CASAENGINE_DEMO_CYCLE`), limites (ADR-0072, ADR-0090).
- [demos-check-notes.md](demos-check-notes.md) — ce qu'il faut vérifier à l'œil dans les démos Cutscene MoveTo, Cutscene NavigateTo, Environment showcase et Skinned mesh (remplace les `.md` posés à côté des démos).
- [casaengine-mgui-backend.md](casaengine-mgui-backend.md) — backend MGUI CasaEngine ; texte sans allocation par `SetText(ReadOnlySpan<char>)` ; image du bureau sans allocation et ses limites.
- [data-driven-screens.md](data-driven-screens.md) — écrans pilotés par les données, sans DLL : `FirstScreenName`, champs `is_modal`, `default_focus`, `fonts`, `ui_commands`, `focus_wrap`, `cancel_command`, `move_command`, `on_open_command` et `focus_markers` du `.uiscreen`, actions, fondus et attente (`fade_screen`, `wait_fade`), image soustractive (`BlendType`), navigation (`UIInputMapping`, répétition), écrans en pixels (`ScaleUI`, police bitmap), vidéo (`<Video>`, `PlayVideo`), appareil d'entrée `AnyKey` (touche quelconque, ADR-0130), erreurs au chargement, limites (ADR-0078, ADR-0079, ADR-0080, ADR-0081, ADR-0082, ADR-0128).
- [casaengine-mgui-backend-extensibility.md](casaengine-mgui-backend-extensibility.md) — backend MonoGame extensible (Apos.Shapes, NvgSharp).
