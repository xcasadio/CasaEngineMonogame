# Plans de tâches (`docs/tasks/`)

Plans avec du travail restant, un fichier par chantier, selon le modèle [plan-template.md](../plan-template.md). Légende des statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

- Plans terminés, réduits à un résumé : [archive/README.md](archive/README.md).
- Audits et analyses : [../audits/README.md](../audits/README.md).
- Détail des restes à faire de chaque plan au 2026-11-30, mot pour mot : [docs-restructure-plan-triage.md](../audits/docs-restructure-plan-triage.md).

Colonne « État » : `actif` = au moins une tâche non ✅ ; `à trancher` = toutes les tâches ✅ mais un reste est nommé (fusion, push, recette, ADR à valider), l'auteur décide ; `terminé` = en attente de réduction en résumé.

| Plan | Sujet | État |
|---|---|---|
| [SCREEN_EDITOR_REFACTOR_TASKS.md](SCREEN_EDITOR_REFACTOR_TASKS.md) | UI Screen Editor post-V1 | actif |
| [animation-logical-end-clock-tasks.md](animation-logical-end-clock-tasks.md) | Horloge logique exacte, optionnelle, des fins d'animation 2D (`AnimationFinished`, nouvel `AnimationLooped`) pilotée par la couche de jeu, rendu en temps réel … | à trancher |
| [animation2d-editor-agent-plan.md](animation2d-editor-agent-plan.md) | Éditeur Animation2D | actif |
| [animation2d-modernization-tasks.md](animation2d-modernization-tasks.md) | Modernisation animations 2D | actif |
| [asset-handles-migration-tasks.md](asset-handles-migration-tasks.md) | Migrer tous les appelants vers les handles comptés (`LoadCopy`, `Register`, `Replace`), détacher les entités détruites, puis supprimer `Load`, `AddAsset`, … | actif |
| [audio-modern-tasks.md](audio-modern-tasks.md) | Programme « audio moderne » : le moteur mixe lui-même en C# sur un thread audio, sorties natives minces par plateforme (OpenAL Soft d'abord), puis temps réel, … | actif |
| [audio-system-tasks.md](audio-system-tasks.md) | Moteur de son V1 : bus de mixage, asset `.sound`, SFX one-shot/loop, streaming WAV des musiques, éditeur | actif |
| [bepu-physics-migration-tasks.md](bepu-physics-migration-tasks.md) | Migration physique BulletSharp → bepuphysics2 2.5.0-beta.29 | actif |
| [bound-screens-tasks.md](bound-screens-tasks.md) | Programme « écrans liés » : les écrans d'un jeu deviennent des assets du projet liés à des view-models observables ; images nommées par asset (sprites et … | actif |
| [camera-depth-range-tasks.md](camera-depth-range-tasks.md) | Profondeurs de caméra gardées à l'entrée dans un monde : les plans proche et lointain écrits dans les données ne sont plus remplacés par 1 et 1000 ; tests, … | actif |
| [casaengine-mgui-backend-extensibility-tasks.md](casaengine-mgui-backend-extensibility-tasks.md) | Backend extensible Apos.Shapes / NvgSharp | actif |
| [casaengine-mgui-renderer-tasks.md](casaengine-mgui-renderer-tasks.md) | Renderer MGUI CasaEngine | actif |
| [character-controller-tasks.md](character-controller-tasks.md) | Character Controller | actif |
| [cutscene-editor-live-preview-tasks.md](cutscene-editor-live-preview-tasks.md) | Éditeur de cutscenes visuel, tranche H : un aperçu vivant (animations de sprites, particules et physique dans le monde d'aperçu, scripts non mis à jour), par … | actif |
| [cutscene-implementation-plan.md](cutscene-implementation-plan.md) | Cutscenes | actif |
| [data-driven-navigation-tasks.md](data-driven-navigation-tasks.md) | Navigation pilotée par les données (E3) : un projet sans DLL nomme un `.buttonsMapping` (champ `UIInputMapping`), `UINavigationInput` remplace le chemin brut … | actif |
| [demo-browser-split-tasks.md](demo-browser-split-tasks.md) | Navigateur de démos en deux parties : arbre par thèmes et description à gauche (thème Dark de MGUI, repliable avec F1), scène à droite dans une zone de layout … | actif |
| [demos-camera-help-keyboard-tasks.md](demos-camera-help-keyboard-tasks.md) | Démos : angle vertical de la caméra 3D, panneau d’aide F1 tronqué, clavier lu par position (AZERTY) | actif |
| [demos-main-menu-tasks.md](demos-main-menu-tasks.md) | Écran principal de `CasaEngine.Demos` dans un monde « menu » (liste et fiche, thème Dark), chaque démo dans un monde neuf construit en code, retour au menu par … | actif |
| [docs-restructure-tasks.md](docs-restructure-tasks.md) | Restructuration de `docs/` (qui absorbe `ai-agent/`) : index par dossier, plans terminés réduits à un résumé, documents vérifiés contre le code. Fait le 2026-11-30 sur `chantier/docs-restructure`, fusionné dans `main` en local avec `origin/main`, non poussé ; restent les points ouverts à trancher par l'auteur (75 ADR `Proposed`, ADR-0173 à ADR-0247, plans à classer, passages non vérifiables) | à trancher |
| [draw-order-emissive-shadow-tasks.md](draw-order-emissive-shadow-tasks.md) | Ordre de dessin déterministe de `StaticMeshRendererComponent` (SubmissionIndex, identifiants de maillage et de matériau par première apparition) et … | à trancher |
| [e19g2a-psx-semi-tasks.md](e19g2a-psx-semi-tasks.md) | Semi-transparence PSX par texel des sprites : champ de `SpriteData`, fenêtre d'alpha brut du shader, deux dessins disjoints (opaque et STP) à l'état de mélange … | à trancher |
| [e19g2b-free-quads-tasks.md](e19g2b-free-quads-tasks.md) | Quad libre PS1 du moteur : `DrawPsxQuad` (quatre coins libres, diagonale TR-BL, sans élimination des faces), effet `PsxQuad` à la résolution de l'écran, démo … | à trancher |
| [e19g2b2-corner-track-tasks.md](e19g2b2-corner-track-tasks.md) | Piste de coins de `.anim2d` : `Animation2dTrackProperty.Corners`, clés `corner_keyframes`, échantillonneur, dessin d'une partie aux coins actifs par … | à trancher |
| [e19g2c-backdrop-stp-tasks.md](e19g2c-backdrop-stp-tasks.md) | Semi-transparence PSX par texel des couches de fond (défilement et cellulaires) : champ des définitions, deux dessins disjoints par fenêtres d'alpha brut, … | à trancher |
| [e19g2d-overlay-blend-tasks.md](e19g2d-overlay-blend-tasks.md) | Surcouche des fonds au mode du binaire : la teinte plein écran des couches de défilement porte un mode de semi-transparence PSX (une entrée à l'état de mélange … | à trancher |
| [e19g2e-effect-quads-tasks.md](e19g2e-effect-quads-tasks.md) | Quads d'effets du moteur : `EffectQuad`, `EffectQuadService` (sans GPU), `EffectQuadComponent` (planches par handles comptés, soumission par `DrawPsxQuad`, … | à trancher |
| [e19h1b3-min-move-distance-tasks.md](e19h1b3-min-move-distance-tasks.md) | Déplacement minimal du contrôleur de personnage : `CharacterControllerSettings.MinMoveDistance` (défaut 0,001, clé `min_move_distance`) remplace la constante ; … | à trancher |
| [e19k2-layer-mask-tasks.md](e19k2-layer-mask-tasks.md) | Masque des couches de fond (défilement et cellulaire) : activer ou désactiver une couche par son identifiant, figée et non dessinée (ADR-0049) pour le portage … | à trancher |
| [e19la-music-loop-start-tasks.md](e19la-music-loop-start-tasks.md) | Point de boucle de la musique en flux (E19.L-a, ADR-0074, numérotée ADR-0072 jusqu'au 2026-10-10) : `SoundAsset.LoopStartSample` (clé `loop_start_sample`), … | actif |
| [e19m2-cellular-binary-tasks.md](e19m2-cellular-binary-tasks.md) | Couches de cellules comme le binaire : période tous les \/P\/+2 ticks, position dessinée avant le bouclage, réapparition au `rand()` de la bibliothèque C … | à trancher |
| [e19m3-cellular-order-tasks.md](e19m3-cellular-order-tasks.md) | Couches cellulaires comme le binaire : compteur des vagues global, parallaxe tronquée du type 0, cellule 0 dessinée dessus (ADR-0052) pour le portage Alundra | à trancher |
| [e19s-virtual-resolution-tasks.md](e19s-virtual-resolution-tasks.md) | Résolution virtuelle à facteur entier et bandes noires : réglage de projet, mise en page pure, vue et caméra 2D suivies en temps réel, effacement des bandes, … | à trancher |
| [e19s2-ui-clip-view-space-tasks.md](e19s2-ui-clip-view-space-tasks.md) | Découpe de l'interface MGUI dans l'espace de la vue : rectangles de découpe décalés par l'origine de la vue à l'écriture et ramenés à la relecture, ciseau du … | à trancher |
| [editor-default-names-tasks.md](editor-default-names-tasks.md) | L'éditeur nomme ce qu'il crée : éléments d'écran ajoutés, enveloppés, dupliqués ou collés (préfixe de type et numéro, noms uniques dans l'écran), composants … | actif |
| [editor-mgui-dark-theme-plan.md](editor-mgui-dark-theme-plan.md) | Thème dark de l'éditeur | actif |
| [editor-undo-redo-tasks.md](editor-undo-redo-tasks.md) | Undo/redo global de l'éditeur | actif |
| [editor-unsaved-documents-tasks.md](editor-unsaved-documents-tasks.md) | Éditeur : la question « sauvegarder ? » posée pour tous les documents modifiés (fermeture d'un document, sortie de l'éditeur, changement de projet), pas … | actif |
| [field-movement-obstacles-tasks.md](field-movement-obstacles-tasks.md) | Obstacles dynamiques dans l'étage champ du contrôleur de personnage : sonde optionnelle installée sur `World`, contact exact par la bisection d'ADR-0045, … | à trancher |
| [gameplay-mode-implementation-plan.md](gameplay-mode-implementation-plan.md) | GameplayMode | actif |
| [gltf-import-migration-tasks.md](gltf-import-migration-tasks.md) | Migration import glTF (SharpGLTF/AssimpNetter) | actif |
| [ground-regions-and-interaction-facing-tasks.md](ground-regions-and-interaction-facing-tasks.md) | Régions polygonales du sol (`World.GroundRegions`, événements d'entrée, de présence et de sortie, tracé de débogage) et cible d'interaction avec une orientation donnée, sans walk mesh | actif |
| [lighting-ambient-shadow-tasks.md](lighting-ambient-shadow-tasks.md) | Lumière ambiante et ombres (chantier RacingGame S2) : ambiant multiplié une seule fois par la couleur de surface (D7), source d'ambiant plate avec cube de … | à trancher |
| [low-latency-audio-output-tasks.md](low-latency-audio-output-tasks.md) | Sortie audio à faible latence : `alsoft.ini` livré à côté des exécutables (tampon du périphérique de 60 à 22 ms), mix lu par le tampon à rappel d'OpenAL Soft … | actif |
| [mgui-message-boxes-tasks.md](mgui-message-boxes-tasks.md) | Les 13 boîtes de message natives de l'éditeur deviennent des boîtes MGUI : contrôle `MGMessageBox` dans MGUI (surcouche modale du bureau), cause « fenêtre … | actif |
| [mgui-native-dark-theme-plan.md](mgui-native-dark-theme-plan.md) | Thème dark natif MGUI | actif |
| [mgui-slider-nonalloc-tasks.md](mgui-slider-nonalloc-tasks.md) | `MGSlider` sans allocation quand on le fait glisser (D20 du plan audio) : événement additif `ValueChangedNonAlloc` et abonnés migrés, texte de la valeur … | actif |
| [origin-main-integration-3-tasks.md](origin-main-integration-3-tasks.md) | Troisième intégration d'`origin/main` : réunir le `main` local (caméras), l'aperçu vivant de l'éditeur de cutscenes et `origin/main`, renuméroter les ADR … | à trancher |
| [origin-main-integration-tasks.md](origin-main-integration-tasks.md) | Intégration d'`origin/main` dans le `main` local, branche `chantier/integrate-origin-main` : 16 ADR locales renumérotées 0128 à 0143 (Video de MGUI : 0039), … | actif |
| [pbr-clearcoat-ssao-fxaa-tasks.md](pbr-clearcoat-ssao-fxaa-tasks.md) | Suite du plan PBR : FXAA après le tonemapping, clear coat sur `lit-pbr`, SSAO à partir d'une pré-passe de profondeur (ADR-0113 à 0116) | actif |
| [pbr-ggx-back-facing-tasks.md](pbr-ggx-back-facing-tasks.md) | Plan agent IA — GGX sur une normale qui tourne le dos au demi-vecteur | actif |
| [pbr-rendering-tasks.md](pbr-rendering-tasks.md) | Rendu PBR metallic-roughness : pipeline couleur par monde (linéaire, HDR, tonemapping), bloom, BRDF GGX, matériau `lit-pbr` opaque et transparent, IBL, sondes … | actif |
| [pixel-ui-screens-tasks.md](pixel-ui-screens-tasks.md) | Écrans UI en pixels (E2) : un projet sans DLL déclare une résolution de conception (clé `ScaleUI` de `VirtualResolution`) et ses écrans de données suivent … | actif |
| [play-in-editor-tasks.md](play-in-editor-tasks.md) | Play-in-Editor (Play/Pause/Stop dans le viewport + scripts compilés/rechargés à la volée) | actif |
| [racinggame-car-profile-parity-plan.md](racinggame-car-profile-parity-plan.md) | Profils de voiture RacingGame | à trancher |
| [render-fidelity-tasks.md](render-fidelity-tasks.md) | Cinq évolutions optionnelles du rendu, sans effet par défaut, pour la fidélité de RacingGame : clé d'ambiant de `lit-pbr`, motif par pixel du filtre d'ombre, … | actif |
| [rpgdemo-collision-keyframes-migration.md](rpgdemo-collision-keyframes-migration.md) | Migration RPGDemo des volumes de sprite (`.sprite` `collisions`) vers `collision_keyframes` d'animation | actif |
| [save-game-service-tasks.md](save-game-service-tasks.md) | Service de sauvegarde de partie générique au runtime (emplacements nommés, objet de sauvegarde, archive symétrique, JSON et binaire, lecture défensive) pour le … | à trancher |
| [screen-effect-perspective-camera-tasks.md](screen-effect-perspective-camera-tasks.md) | Le voile d'écran `AboveUI` couvre toute la vue sous une caméra perspective ; T1 ✅, reste O1 (voile `BelowUI`) | à trancher |
| [screen-fade-actions-tasks.md](screen-fade-actions-tasks.md) | Image soustractive et actions de fondu (E4) : `BlendType` sur une `Image` XAML (ADR-0024 de MGUI), actions `fade_screen` et `wait_fade` du `.uiscreen`, liste … | actif |
| [screen-open-and-focus-markers-tasks.md](screen-open-and-focus-markers-tasks.md) | Commande à l'ouverture et marqueurs de focus : champs `on_open_command` et `focus_markers` du `.uiscreen` (ADR-0082), sample `Projects/PixelUiSample` | à trancher |
| [script-types-full-name-tasks.md](script-types-full-name-tasks.md) | Objets script (proxy d'entité, proxy de monde, contrôleur du joueur, mode de jeu, view model d'aperçu) créés par nom complet, depuis la seule assembly de … | actif |
| [shader-source-hot-reload-tasks.md](shader-source-hot-reload-tasks.md) | Hot reload des shaders source | actif |
| [shadow-filter-taps-tasks.md](shadow-filter-taps-tasks.md) | Réglage `FilterTaps` de `ShadowSettings` : 12 (défaut, images inchangées), 32 ou 64 lectures pour le filtre du bord des ombres directionnelles (disque de Vogel … | à trancher |
| [shadow-normal-offset-tasks.md](shadow-normal-offset-tasks.md) | Le décalage `NormalBias` de la lecture de l'ombre directionnelle suit la normale géométrique et plus la normale perturbée par la normal map (`LitPbr.fx`, … | à trancher |
| [simple-cameras-and-behaviours-tasks.md](simple-cameras-and-behaviours-tasks.md) | Caméras simples, comportements en composants : une caméra 3D et une caméra 2D décrites par leurs données (pose par la transformation du composant, projection … | à trancher |
| [skinned-vertex-colour-step-animation-tasks.md](skinned-vertex-colour-step-animation-tasks.md) | Modèles à os : couleur de sommet `COLOR_0`, maillages sans texture, mode d'interpolation de glTF (paliers), contrôle de la lecture depuis le composant (boucle, … | actif |
| [sky-environment-implementation-plan.md](sky-environment-implementation-plan.md) | Sky / Environment | actif |
| [screen-overlay-picture-tasks.md](screen-overlay-picture-tasks.md) | Le voile d'écran dessine une image fournie par le code de jeu (dégradé, masque), étirée sur la partie couverte et teintée par sa couleur ; T1 et T2 ✅, point ouvert O1 | à trancher |
| [sprite-color-scale-and-screen-wipe-tasks.md](sprite-color-scale-and-screen-wipe-tasks.md) | Facteur de couleur 0..2 d'un sprite statique (`color_scale`) et volet du voile d'écran ancré à un bord (`wipe_edge`, `wipe_from`, `wipe_to`) ; T1 à T3 ✅, points ouverts O1 et O2 | à trancher |
| [sprite-cutscene-actions-tasks.md](sprite-cutscene-actions-tasks.md) | Actions de cutscene pour des sprites, comptées en temps : `ShowSprite`, `HideSprite`, `MoveSprite`, `TintSprite` sur des entités nommées (couleur, mélange … | à trancher |
| [sprite-draw-order-tasks.md](sprite-draw-order-tasks.md) | Ordre de dessin des sprites à Z égal : champ `draw_order` sur les composants sprite et vidéo, départage par la soumission dans la file du renderer (ADR-0131) ; … | à trancher |
| [static-model-import-tasks.md](static-model-import-tasks.md) | Import de modèles 3D statiques | actif |
| [static-model-tangents-tasks.md](static-model-tangents-tasks.md) | Le format `.staticModel` garde les tangentes de ses maillages (tableau `tangents` optionnel par maillage), pour qu'un modèle cuit soit dessiné avec sa normal … | à trancher |
| [text-line-box-tasks.md](text-line-box-tasks.md) | Boîte de ligne des deux moteurs de texte de MGUI (`SpriteFontTextEngine`, `FontStashSharpTextEngine`) : la hauteur de ligne contient l'encre du répertoire … | actif |
| [texture-asset-mipmaps-tasks.md](texture-asset-mipmaps-tasks.md) | Un asset `.texture` peut demander sa chaîne de mipmaps (champ `generate_mipmaps`) ; tranche S1m du chantier RacingGame | à trancher |
| [tilemap-modernization-tasks.md](tilemap-modernization-tasks.md) | Modernisation TileMap + import Tiled | actif |
| [tilemap-render-spaces-tasks.md](tilemap-render-spaces-tasks.md) | Espaces de rendu TileMap (Camera2d ortho, pixel-perfect, tilemap 3D, RT→quad, viewport 2D éditeur) | actif |
| [timed-screen-cutscenes-tasks.md](timed-screen-cutscenes-tasks.md) | Cutscenes pour des écrans minutés : champ `startup_cutscene_asset_id` du `.world`, actions `WaitFrames`, `FadeScreenFrames`, `OpenScreen` et `ChangeWorld`, … | à trancher |
| [translucent-sprites-tasks.md](translucent-sprites-tasks.md) | Un sprite statique `translucent` est dessiné après les autres, du plus loin au plus proche, sans écrire la profondeur ; T1 ✅ | à trancher |
| [triangle-collision-field-tasks.md](triangle-collision-field-tasks.md) | Champ de collision et de navigation triangulaire derrière `ICollisionField` (maillage, asset binaire, requête de mouvement à état, mode du contrôleur, debug, démo) ; T6.1 et T6.2 en 🧪 | actif |
| [ui-integration.md](ui-integration.md) | UI Root, screen stack, overlay/world, game states | actif |
| [unlit-models-and-projection-tasks.md](unlit-models-and-projection-tasks.md) | Modèles animés sans éclairage et échelle d'image `PictureScale` de la caméra perspective pour pixels non carrés ; toutes les tâches ✅ | à trancher |
| [video-audio-and-voice-lifetime-tasks.md](video-audio-and-voice-lifetime-tasks.md) | Audio embarqué des vidéos (horloge audio) et durée de vie des voix de cutscene ; T1.6 et T2.3 en 🧪, T3.0 ⏳ | actif |
| [video-playback-tasks.md](video-playback-tasks.md) | Lecture de vidéos MDEC : conteneur `.mdecvideo`, décodeur écrit d’après psx-spx (versions 1, 2 et 3, IDCT entière, sortie RGBA), lecteur sur une texture fixe, … | à trancher |
| [video-sprite-runs-to-end-tasks.md](video-sprite-runs-to-end-tasks.md) | Film du monde qui va à sa fin : action `StartVideoSprite`, qui lance le film sans l’attendre ; le composant cache l’entité à la fin du film, et aucun arrêt de … | à trancher |
| [walk-mesh-tasks.md](walk-mesh-tasks.md) | Walk mesh : asset `.walkmesh`, champ triangulé et suivi de triangle, mode walk mesh du contrôleur (pente, déviation de cap), pas fixe des données, `MoveTo` sur tout axe vertical, solides et registre (précise ADR-0047 D1), interaction, segments déclencheurs, saut et échelle, aperçu, sample, ADR-0249 à 0168 en `Proposed` | Plan écrit, approuvé et lancé en mode autonome le 2026-11-30, branche `chantier/walk-mesh` depuis `main` `26254030` ; T1.1 à T6.3 ⏳. |
| [world-game-mode-inspector-tasks.md](world-game-mode-inspector-tasks.md) | Lignes « Game Mode », « Default Pawn » et « Gameplay Mode » de l'inspecteur du monde, perdues avec l'éditeur WPF (`dc2f4d25`) ; le pion du mode est modifiable … | actif |
| [world-render-buffer-tasks.md](world-render-buffer-tasks.md) | Résolution de conception par monde et rendu dans un buffer : bloc `virtual_resolution` du `.world`, modes `BufferedIntegerFit` (facteur entier, au plus proche) … | à trancher |
| [world-video-and-any-key-tasks.md](world-video-and-any-key-tasks.md) | Film dans le monde et touche quelconque : `VideoSpriteComponent` (un film dessiné comme un sprite, sous les sprites de Z plus petit), action `PlayVideoSprite`, … | à trancher |
| [yarn-spinner-integration-agent-plan.md](yarn-spinner-integration-agent-plan.md) | Intégration Yarn Spinner | actif |

### Points d'attention

- Les notes de blocage de `cutscene-implementation-plan.md` (erreurs de compilation `CasaEngine.Tests`) datent d'une session précédente : à revérifier avant de reprendre.
