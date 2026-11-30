# Editor documentation (`docs/editor/`)

One line per document, grouped by theme. Each document starts with a header block (`Status`, `Verified against`, `Summary`, `Code`) and describes what the code contains; design that is not implemented lives in a sibling `<name>-design-notes.md` (ADR-0165). Decisions are in [../decisions/README.md](../decisions/README.md).

## Shell, history, input, viewport, preferences, remote control, panels, Play

<!-- docs-restructure: T4.9 -->

- [editor-workspace-layouts.md](editor-workspace-layouts.md) — shell MGUI, panneaux dockables et layout par défaut.
- [editor-history.md](editor-history.md) — undo/redo global (un historique par contexte d'édition).
- [editor-message-boxes.md](editor-message-boxes.md) — boîtes de message MGUI de l'éditeur : file, libellés, questions d'enregistrement asynchrones (fermer un écran, quitter, ouvrir un monde), sélecteurs natifs gardés.
- [editor-input-routing-architecture.md](editor-input-routing-architecture.md) — architecture du routage des inputs (vues, viewports, MGUI).
- [editor-2d-viewport.md](editor-2d-viewport.md) — mode 2D du viewport monde (bascule, navigation, grille, gizmo XY, persistance).
- [viewport-camera-controls.md](viewport-camera-controls.md) — contrôles de la caméra perspective du viewport et des démos, style Unreal (souris, vol au clic droit, F, W/E/R, sélection au clic relâché, ADR-0089).
- [editor-preferences.md](editor-preferences.md) — panneau « Editor Preferences » et fichier `%APPDATA%/CasaEngine/editor.preferences.json` : sensibilités des caméras 3D et 2D, vitesse de vol mémorisée, inversion de Y, bornes et lecture tolérante (ADR-0091).
- [editor-remote-control.md](editor-remote-control.md) — pilotage de l'éditeur ouvert par la CLI `casa-editor` et le serveur MCP `casa-editor-mcp` : activation, commandes, règles d'annulation, sécurité (ADR-0092).
- [audio-profiler-panel.md](audio-profiler-panel.md) — panneau « Audio » (Windows > Audio) : statistiques du backend audio et vu-mètres par bus, en lecture seule (ADR-0060).
- [audio-mixer-panel.md](audio-mixer-panel.md) — panneau de mixage d'un asset `.audioMixer` : faders, muet, solo, vu-mètres, niveau de la sortie dans le temps, effets, départs et ducking, annuler et enregistrer (ADR-0067).
- [asset-documents.md](asset-documents.md) — documents des assets sans éditeur dédié : aperçu en lecture seule (images, cubemaps, audio, polices bitmap, glTF, données), documents `.texture` et `.staticModel`, options d'automatisation (ADR-0120).
- [play-in-editor.md](play-in-editor.md) — mode Play (tester le niveau dans le viewport, scripts rechargeables à la volée).
- [gameplay-csproj-scaffolding.md](gameplay-csproj-scaffolding.md) — conception du scaffolding du projet C# gameplay à `CreateProject` (csproj/sln générés, Phase 1 DLL éditeur → Phase 2 NuGet).

## Timeline, 2D animation, graphs, cutscenes

<!-- docs-restructure: T4.10 -->

- [cutscene-editor.md](cutscene-editor.md) — document d'un asset `.cutscene` : arbre des actions dans Hierarchy, champs typés dans Inspector, ajout, duplication et suppression, annuler et rétablir, enregistrement refusé plutôt que perte de données, aperçu fidèle : fondus dessinés, entrée simulée, son à la demande (ADR-0134, ADR-0136, ADR-0142).
- [timeline_control_architecture.md](timeline_control_architecture.md) — architecture du contrôle Timeline V1.
- [timeline-generic.md](timeline-generic.md) — base générique réutilisable pour les timelines.
- [animation2d_editor_casaengine.md](animation2d_editor_casaengine.md) — éditeur d'animations 2D (direction produit et contraintes).
- [graph_node_architecture_recommendation.md](graph_node_architecture_recommendation.md) — intégration des graphes à nœuds (MGUI `MGGraphView`).

## UI Screen Editor

<!-- docs-restructure: T4.11 -->

- [ui-screen-editor/README.md](ui-screen-editor/README.md) — index of the UI Screen Editor documents.
