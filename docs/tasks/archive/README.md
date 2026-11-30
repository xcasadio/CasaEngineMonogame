# Plans terminés (`docs/tasks/archive/`)

Plans terminés ou abandonnés. Chacun est réduit à un résumé : sujet, dates, branche, ADR produites, résultat, restes et points ouverts, et la commande `git show <sha>:<chemin>` qui rend le plan complet (ADR-0165).

Plans actifs : [../README.md](../README.md).

| Plan | Sujet |
|---|---|
| [ai-guidelines-tasks.md](ai-guidelines-tasks.md) | faire d'`AGENTS.md` la source unique des règles des agents IA, créer les mécanismes Claude Code (règles, agents, skills, hooks) et introduire les ADR avec … |
| [architecture-editor-refacto-tasks.md](architecture-editor-refacto-tasks.md) | séparer le runtime `CasaEngine` de l'authoring éditeur (`CasaEngine.EditorServices`, `CasaEngine.Editor`), sans réécriture horizontale. |
| [asset-handles-tasks.md](asset-handles-tasks.md) | handles de ressources comptés avec libération différée, polices bitmap `.fnt` comme ressources et registre de polices du jeu, à la suite d'un défaut trouvé en jeu par le … |
| [audio-stereo-voices-mute-tasks.md](audio-stereo-voices-mute-tasks.md) | jouer un clip mono sur une voix stéréo logicielle aux gains gauche/droite exacts, et couper le son d'un projet par un réglage du projet (partie moteur d'un plan parent … |
| [audit-verify-editor-ingame-separation.md](audit-verify-editor-ingame-separation.md) | audit, sans refactor, de la séparation entre le code éditeur et le code runtime (usages de `#if EDITOR`, dépendances, pipeline d'assets, services), pour produire une … |
| [casaengine-folder-hierarchy-audit-tasks.md](casaengine-folder-hierarchy-audit-tasks.md) | audit, sans refactor, de la hiérarchie de dossiers de `CasaEngine/Core`, `Engine` et `Framework` (noms, redondances, placement des classes, couches, hiérarchie cible). |
| [casaengine-folder-hierarchy-refactor-tasks.md](casaengine-folder-hierarchy-refactor-tasks.md) | backlog de refactor (HIER-001 à HIER-011) dérivé de l'audit de hiérarchie : violations de couches, noms de dossiers et de namespaces, dossiers trop plats ou trop fins. |
| [casaengine-material-architecture-refactor-tasks.md](casaengine-material-architecture-refactor-tasks.md) | plan exploratoire de refactor d'architecture des materials (contrat de capacités, registre de définitions extensible, descripteur runtime stable), déclaré archivé car … |
| [CasaEngine_architecture_audit_tasks.md](CasaEngine_architecture_audit_tasks.md) | audit (sans refactor) de l'aptitude de CasaEngine à héberger un framework UI de type MGUI / XAML (Screen, View, Surface, pipeline de composition, input, éditeur, … |
| [CasaEngine_architecture_refactor_tasks.md](CasaEngine_architecture_refactor_tasks.md) | huit tâches de refactor (CASA-ARCH-001 à 008) issues de l'audit d'architecture UI, pour rendre le moteur prêt à héberger MGUI. |
| [content-browser.md](content-browser.md) | navigateur de contenu façon Unity ou Unreal, implémenté dans le moteur avec les contrôles MGUI existants. |
| [coroutines-v1-implementation-plan.md](coroutines-v1-implementation-plan.md) | implémentation des coroutines V1 de CasaEngine (`FrameTime`, `CoroutineManager`, instructions d'attente, intégration au `World`, helpers et API de debug). |
| [cutscene-editor-fidelity-tasks.md](cutscene-editor-fidelity-tasks.md) | rapprocher l'aperçu d'une cutscene du jeu sur trois points : fondus d'écran dessinés, entrée du joueur simulée, son audible à la demande. |
| [cutscene-editor-outliner-details-tasks.md](cutscene-editor-outliner-details-tasks.md) | remplacer la colonne de champs texte du document `.cutscene` par un arbre des actions (panneau Hierarchy) et des détails à champs typés (panneau Inspector), avec ajout, … |
| [cutscene-editor-placement-tasks.md](cutscene-editor-placement-tasks.md) | poser une action à un instant précis et la déplacer dans le temps à la souris sur la timeline, grâce à une action `At` ajoutée au format `.cutscene`. |
| [cutscene-editor-preview-tasks.md](cutscene-editor-preview-tasks.md) | ouvrir un `.cutscene` montre un aperçu d'une copie isolée d'un monde du projet, avec une barre de transport (lecture, arrêt, redémarrage, choix du monde), et y joue le … |
| [cutscene-editor-recette.md](cutscene-editor-recette.md) | liste de gestes à essayer dans l'éditeur lancé (clics, glisser, clavier, son réels), tranche par tranche, pour les tranches A à G de l'éditeur de cutscenes. |
| [cutscene-editor-structure-tasks.md](cutscene-editor-structure-tasks.md) | construire et réorganiser une cutscene à la souris dans l'éditeur (déplacer par glisser-déposer, regrouper, dégrouper, couper, copier, coller, menu contextuel commun … |
| [cutscene-editor-timeline-tasks.md](cutscene-editor-timeline-tasks.md) | une timeline en lecture seule qui montre une cutscene dans le temps (calculée depuis l'arbre), avec tête de lecture suivant l'aperçu et sélection partagée avec l'arbre. |
| [cutscene-editor-transport-tasks.md](cutscene-editor-transport-tasks.md) | rendre la tête de lecture utilisable : pause, pas d'une image, clic et glisser dans la timeline pour aller à un instant (par relecture), `Stop` qui remet l'aperçu au … |
| [cutscene-property-editing-tasks.md](cutscene-property-editing-tasks.md) | première tranche de l'éditeur de cutscenes : le document `.cutscene` devient éditable pour les propriétés des actions existantes (annuler, rétablir, état modifié, … |
| [data-driven-screen-flow-tasks.md](data-driven-screen-flow-tasks.md) | un projet sans DLL ouvre un écran XAML, lie un bouton à une action et change de monde par ses seules données (commandes dans l'enveloppe `.uiscreen`, `FirstScreenName` … |
| [demos-onboarding-tasks.md](demos-onboarding-tasks.md) | faire de `CasaEngine.Demos` le point d'entrée d'un nouvel utilisateur (fiches, panneau d'aide, parcours « Getting started », monde de l'éditeur, interactivité, démos … |
| [drag-n-drop-tasks.md](drag-n-drop-tasks.md) | remplacer le `if/else` de `GameEditorWorldControl.OnDrop()` par une architecture Strategy / Registry de handlers de drop d'assets, réutilisable par tout contrôle cible. |
| [editor-contextual-panels-tasks.md](editor-contextual-panels-tasks.md) | remplacer le layout spécial par type d'éditeur par un shell docking unique et des panels contextuels `Hierarchy`, `Inspector`, `Toolbox` alimentés par un contexte global. |
| [editor-contextual-tool-panels-tasks.md](editor-contextual-tool-panels-tasks.md) | n'afficher le panneau « Animation2D Timeline » dans le dock que lorsque l'asset ouvert est une animation 2D, par un registre générique de panneaux par type de document. |
| [editor-infinite-view-distance-tasks.md](editor-infinite-view-distance-tasks.md) | donner une distance d'affichage infinie aux caméras de l'éditeur (vue du monde et aperçus d'assets), sans changer les caméras du jeu. |
| [editor-material-tasks.md](editor-material-tasks.md) | inspecteur material WPF (ViewModels, UserControls, sauvegarde, rechargement, changement et création de materials) ; le plan se déclare lui-même archivé, trace historique … |
| [editor-mouse-preferences-tasks.md](editor-mouse-preferences-tasks.md) | panneau dockable « Editor Preferences » réglant la souris et la caméra des viewports 3D et 2D, avec un fichier JSON par utilisateur. |
| [editor-remote-control-2-tasks.md](editor-remote-control-2-tasks.md) | étendre le pilotage de l'éditeur aux assets (matériaux, particules, écrans UI, sons), aux panneaux et au reparentage, et passer les options de contenu de … |
| [editor-remote-control-tasks.md](editor-remote-control-tasks.md) | un agent IA ou un script pilote l'éditeur ouvert (lire, créer, modifier, sauvegarder, capturer, Play) par une CLI `casa-editor` et un serveur MCP sur une couche de … |
| [editor-workspace-layout-tasks.md](editor-workspace-layout-tasks.md) | workspaces d'édition (World, UIScreen) avec un layout par défaut et une persistance de layout par mode dans le shell de `CasaEngine.Editor`. |
| [entity-asset-remote-tasks.md](entity-asset-remote-tasks.md) | étendre les commandes du pilotage à distance (CLI `casa-editor`, serveur MCP) à l'édition d'un asset `.entity` par le panneau existant de l'éditeur (ouvrir, lire, … |
| [field-move-to-contact-tasks.md](field-move-to-contact-tasks.md) | sur le champ de cellules, un pas horizontal bloqué avance jusqu'au contact au lieu d'être rejeté en entier (part moteur de la tranche E19.a2 du portage Alundra). |
| [forward-lighting-shadows-plan.md](forward-lighting-shadows-plan.md) | ajouter `CastShadows` aux lumières et `CastShadows` / `ReceiveShadows` aux composants rendus, sortir le binding des lumières de `LightingContext` vers … |
| [iris-fix-integration-tasks.md](iris-fix-integration-tasks.md) | conserver le chantier PBR suspendu sur `feature/skinned-pbr` et fusionner dans `main` les corrections des iris, de la transparence associée et du raccord IBL des sphères. |
| [known-defects-gltf-alpha-probe-tasks.md](known-defects-gltf-alpha-probe-tasks.md) | un matériau glTF de mode alpha `OPAQUE` est importé opaque ; une sonde de réflexion référencée par identifiant d'asset n'alloue plus rien par image et un asset qui … |
| [light-component-editor-visualization-tasks.md](light-component-editor-visualization-tasks.md) | afficher dans le viewport éditeur une icône billboard par `LightComponent` (selon le type) et, pour une lumière sélectionnée, des helpers filaires (sphère, cône, trois … |
| [light-component-implementation-plan.md](light-component-implementation-plan.md) | introduire un `LightComponent` (Directional, Point, Spot) éditable et sérialisable, consommé par le rendu via un collecteur et un `LightingContext`, et supprimer les … |
| [material-inspector-stability-plan.md](material-inspector-stability-plan.md) | stabiliser l'inspecteur de matériaux de l'éditeur (plus de reconstruction des rows à chaque édition, plus de rechargement après un save initié par l'inspecteur). |
| [material-preview-physics-isolation-plan.md](material-preview-physics-isolation-plan.md) | isoler la physique (et son debug draw) de chaque world de l'éditeur pour que le world principal et le preview de matériau ne partagent plus le même `DynamicsWorld`. |
| [material-shader-deep-audit-tasks.md](material-shader-deep-audit-tasks.md) | audit puis remise à niveau de l'architecture materials, shaders et effects (sources de vérité, contrat de capacités, extensibilité, draw path compilé, suppression du … |
| [material-system-modernization-tasks.md](material-system-modernization-tasks.md) | faire évoluer CasaEngine vers des matériaux modernes (variants de shader dans le chemin normal, features runtime uniques, `RenderStats` réelles, séparation … |
| [material-tasks.md](material-tasks.md) | plan en onze phases (0 à 10) pour connecter `Material` au pipeline de rendu des meshes statiques : `MaterialBase`, shaders enveloppés, submeshes, materials comme assets, … |
| [mgui-desktop-frame-nonalloc-tasks.md](mgui-desktop-frame-nonalloc-tasks.md) | une image complète du bureau MGUI (`MGDesktop.Update` puis `MGDesktop.Draw`), au repos et pendant un glissement de slider, sans allocation, dans le runtime de test de … |
| [mgui-draw-nonalloc-finish-tasks.md](mgui-draw-nonalloc-finish-tasks.md) | dessiner sans allocation et avec le même rendu les restes du dessin de MGUI : contour d'un polygone, géométrie de clip des formes, triangle de `MGRatingControl`, … |
| [mgui-nonalloc-suite-tasks.md](mgui-nonalloc-suite-tasks.md) | retirer les allocations par image qui restent dans une interface MGUI dessinée par le moteur : API de dessin (poignées de changements temporaires et de clips, clip à … |
| [mgui-package-alignment-tasks.md](mgui-package-alignment-tasks.md) | après la mise à jour du sous-module MGUI (commit `72394285`), restaurer, compiler, tester et lancer l'éditeur : versions de packages alignées sur MGUI, FontStashSharp … |
| [mgui-polygon-triangulation-tasks.md](mgui-polygon-triangulation-tasks.md) | remplir un polygone (`FillPolygon`) et un rectangle en mode primitives (`FillRectangle`) sans allocation dans les deux backends, en remplaçant … |
| [mgui-text-nonalloc-tasks.md](mgui-text-nonalloc-tasks.md) | un `MGTextBlock` dont le texte change n'alloue plus rien (setter, mesure, layout, dessin, balises, révélation progressive, listes de bornes) ; décision D7 du plan du … |
| [modern-animation-system-implementation-plan.md](modern-animation-system-implementation-plan.md) | Systeme d'animation moderne complet - Plan d'implementation |
| [multi-view-editor-tasks.md](multi-view-editor-tasks.md) | Multi-View Editor — Migration vers une architecture "un runtime, N viewports" |
| [navigation-engine-tasks.md](navigation-engine-tasks.md) | Plan agent IA - Navigation Engine V1 |
| [new-editor-tasks.md](new-editor-tasks.md) | Plan d'implémentation — Nouvel éditeur CasaEngine.Editor (MGUI) |
| [offline-world-writer-tasks.md](offline-world-writer-tasks.md) | Une surcharge publique `EditorWorldWriter.SaveWorld(World, IReadOnlyList<Entity>)` qui écrit un `.world` depuis des entités construites en code, sans les … |
| [oriented-sprites-tasks.md](oriented-sprites-tasks.md) | Sprites orientés par leur transformation : `StaticSpriteComponent` est dessiné avec la transformation de monde complète de son composant, parents compris ; un … |
| [origin-main-integration-2-tasks.md](origin-main-integration-2-tasks.md) | Seconde intégration d'`origin/main` dans la ligne locale du moteur (197 commits arrivés d'ailleurs le 2026-11-19) : ADR locales 0128 et 0129 renumérotées en … |
| [particle-system-implementation-tasks.md](particle-system-implementation-tasks.md) | Particle System — Plan d'implementation IA |
| [pbr-rendering-implementation-plan.md](pbr-rendering-implementation-plan.md) | Plan agent IA — Rendu PBR (metallic-roughness) dans CasaEngine |
| [psx-spu-capture-conformance-tasks.md](psx-spu-capture-conformance-tasks.md) | Conformité de `PsxSpu` aux captures SPU publiées |
| [remote-path-segments-tasks.md](remote-path-segments-tasks.md) | Le pilotage de l'éditeur refuse tout chemin dont un segment finit par un point ou une espace : le contrôle des liens (ADR-0093, A3) lisait pour un tel nom un … |
| [render-fidelity-origin-main-tasks.md](render-fidelity-origin-main-tasks.md) | Fusion d'`origin/main` (`aac8911cf` : caméras simples, portée de profondeur des caméras) dans la branche du rendu `chantier/render-fidelity`, ses trois ADR … |
| [rgce-editor-project-engine-tasks.md](rgce-editor-project-engine-tasks.md) | Fondations moteur et éditeur du projet éditeur de RacingGameCasaEngine : propriétés sérialisées des composants de jeu, composants de type inconnu conservés, … |
| [runtime-save-jobject-cleanup-plan.md](runtime-save-jobject-cleanup-plan.md) | Runtime Save(JObject) cleanup plan |
| [screen-effect-above-ui-tasks.md](screen-effect-above-ui-tasks.md) | Effet d'écran au-dessus de l'interface MGUI, puis canal alpha et voile sans test de profondeur |
| [SCREEN_EDITOR_IMPLEMENTATION_TASKS.md](SCREEN_EDITOR_IMPLEMENTATION_TASKS.md) | éditeur de screens MGUI intégré à CasaEngine (document model, sérialisation XAML, preview, hiérarchie, inspector, toolbox, undo/redo, surface de design). |
| [shader-files-tasks.md](shader-files-tasks.md) | Shader Files Analysis & Tasks |
| [skeletal-animation-blending-port-tasks.md](skeletal-animation-blending-port-tasks.md) | Portage de l'exemple three.js « Skeletal Animation Blending » dans CasaEngine |
| [sound-exclusion-groups-tasks.md](sound-exclusion-groups-tasks.md) | Groupes d'exclusion de lecture dans `.sound` |
| [sprite-viewer-and-thumbnails-plan.md](sprite-viewer-and-thumbnails-plan.md) | Plan agent IA - Visualisateur Sprite et thumbnails Sprite |
| [staticmodel-component-material-overrides-tasks.md](staticmodel-component-material-overrides-tasks.md) | [ARCHIVE] StaticModelComponent Material Overrides — Plan d'implémentation |
| [tilemap-depth-integration-plan.md](tilemap-depth-integration-plan.md) | Plan agent IA - Profondeur TileMap et integration des entities |
| [tilemap-depth-settings-tasks.md](tilemap-depth-settings-tasks.md) | Faire agir `TileMapDepthSettings` au rendu (étapes 4 et 5 de `docs/engine/tilemaps-gestion-profondeur.md`) |
| [timeline-generic-agent-plan.md](timeline-generic-agent-plan.md) | Plan agent IA — Timeline generique CasaEngine |
| [unreal-viewport-camera-tasks.md](unreal-viewport-camera-tasks.md) | Caméra de viewport style Unreal (perspective) dans l'éditeur et les démos : navigation partagée dans le runtime (ADR-0089), sélection au clic relâché, modes du … |
| [viewmanager-v2-tasks.md](viewmanager-v2-tasks.md) | ViewManager v2 — Tâches d'évolution (éditeur + split screen) |
| [world-message-bus-migration-tasks.md](world-message-bus-migration-tasks.md) | World Message Bus Migration Tasks |
| [xaml-runtime-bridge-tasks.md](xaml-runtime-bridge-tasks.md) | Pont XAML runtime : charger les écrans MGUI depuis un `.xaml`, puis y migrer les dix écrans construits en C# |
| [yarn-extension-points-tasks.md](yarn-extension-points-tasks.md) | Points d'extension génériques du runner Yarn (stockage de variables injectable, registre de commandes, fonctions, markup) pour le portage Alundra (ADR-0042, … |
