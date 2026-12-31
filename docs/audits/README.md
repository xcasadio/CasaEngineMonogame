# Audits et analyses (`docs/audits/`)


Les audits sont en lecture seule. Ceux marqués « historique » décrivent un état du dépôt qui n'existe plus (backend BulletSharp et `ThirdParties/`, projets `CasaEngine.WithEditor.csproj`, `Editor/Editor.csproj`, `CasaEngine.EditorUI`) : les consulter pour le raisonnement, pas pour l'état courant.

## Cycle de vie des composants

- [analysis-component-lifecycle.md](analysis-component-lifecycle.md) — audit du cycle de vie des composants d'entité (entrée dans un monde, activation, visibilité, sortie, destruction) à `origin/main` `abcb2942b`, le 2026-11-23 : le cycle tel qu'il est, la matrice chemin par chemin de ce que reçoit chaque sorte de composant, 53 défauts classés par gravité (12 graves, 20 moyens, 21 faibles) avec un cas chacun, et ce que garantissent Unity, Unreal et Godot (sources citées). Né de la tâche T3 (lens flare) de [render-fidelity-tasks.md](../tasks/render-fidelity-tasks.md), qui l'attend.

## Outils de débogage

- [debug-tools-study.md](debug-tools-study.md) — étude du 2026-12-25 à `56f758009` pour choisir les outils de débogage à ajouter : 44 outils candidats comparés à Unreal, Unity et Godot, huit lots et un lot 5 bis, choix approuvés par l'auteur le même jour, trois défauts à corriger, limites de MonoGame et existant du moteur.

## Manques du moteur et de MGUI

- [mgui-gaps-from-xaml-screens.md](mgui-gaps-from-xaml-screens.md) — ce que MGUI et le moteur ne savaient pas faire, relevé en convertissant les écrans en XAML. Ouvert le 2026-09-20. Règle de l'auteur : pas de contournement silencieux, un manque se consigne. **Les trois manques sont corrigés dans MGUI le 2026-09-20** (G1 l'étiquette de valeur d'un curseur, G3 la taille de départ surchargeable, G2 le placement par rapport au bureau), et les contournements ont disparu du moteur. **Quatre au total** : G4 corrige aussi la garde de plage du DTO `Slider`, qui lisait `MaxHeight` au lieu de `Maximum` — faute latente, masquée par le constructeur, mesurée avant d'être affirmée. 

## Tests

- [testhost-user-object-exhaustion.md](testhost-user-object-exhaustion.md) — analyse de cause de l'épuisement des objets USER par le `testhost` (incident du 2026-12-23) : fenêtre SDL créée à la découverte des tests et jamais pompée, mesures avant correctif, expérience de preuve, points non établis. Changement OpenSpec `fix-testhost-user-object-leak`.

## Agents IA et décisions

- [analysis-ai-agent-files.md](analysis-ai-agent-files.md) — audit des fichiers de guidage des agents IA (`AGENTS.md`, `CLAUDE.md`, `.github`, plans, docs) : 128 constats confirmés par réfutation croisée (2026-09-06).
- [analysis-decisions-inventory.md](analysis-decisions-inventory.md) — inventaire des décisions d'architecture existantes ayant servi au rétro-remplissage des ADR de [`docs/decisions/`](../decisions/README.md) (2026-09-06).

## Architecture

- [CasaEngine_architecture_audit_report.md](CasaEngine_architecture_audit_report.md) — audit d'architecture globale (hébergement d'un runtime UI type MGUI/XAML). Historique.
- [CasaEngine_folder_hierarchy_audit_report.md](CasaEngine_folder_hierarchy_audit_report.md) — audit de la hiérarchie de dossiers `Core`/`Engine`/`Framework`.
- [CasaEngine_folder_hierarchy_namespace_compatibility.md](CasaEngine_folder_hierarchy_namespace_compatibility.md) — compatibilité namespaces vs dossiers.
- [CasaEngine_layering_project_split_evaluation.md](CasaEngine_layering_project_split_evaluation.md) — évaluation d'un découpage en projets.
- [structure-analyze-tasks.md](structure-analyze-tasks.md) — analyse détaillée structure & architecture (constats ⚠️ encore exploitables). Historique pour l'état des projets et du backend physique.
- [editor-runtime-separation-audit-report.md](editor-runtime-separation-audit-report.md) — audit de la séparation éditeur/runtime. Historique (projets `EditorUI`/`WithEditor` disparus).
- [runtime-editor-separation-reliquats-audit.md](runtime-editor-separation-reliquats-audit.md) — reliquats de séparation runtime/éditeur (dernière passe).
- [runtime-save-load-separation-audit.md](runtime-save-load-separation-audit.md) — le runtime charge, seul l'éditeur sauvegarde : audit du 2026-12-25 à `6f651b9ff`. Écritures du runtime classées, tableau chargement/sauvegarde par format et par composant, réglages perdus à la sauvegarde, dix lots proposés et sept questions à l'auteur.
- [analysis-possession-gameplay-framework.md](analysis-possession-gameplay-framework.md) — état de la possession (Pawn/Controller/PlayerController) et comparaison Unreal/Unity/Godot.
- [analysis-bepuphysics2-migration.md](analysis-bepuphysics2-migration.md) — migration du backend physique BulletSharp → bepuphysics2 2.5.0-beta.29 : surface consommée, correspondance concept par concept, risques sémantiques, plan en 6 tranches. Historique pour l'état d'avant migration (décisions reprises dans ADR-0008 et ADR-0009).

## Éditeur

- [analysis-play-in-editor.md](analysis-play-in-editor.md) — analyse du mode Play dans l'éditeur (jouer une copie du monde, hôte d'assemblies collectible), source du plan play-in-editor et de l'ADR-0018.
- [viewport-selection-audit.md](viewport-selection-audit.md) — audit du 2026-12-31 à `fd9319005` de la liste de sélection du viewport : coût mesuré jusqu'à 10 000 entités, douze défauts prouvés du clic et de la sélection, comparaison avec six moteurs, conseil de supprimer la liste et de parcourir le monde au clic, deux panneaux de hiérarchie bien plus coûteux, six questions.
- [gizmo-audit.md](gizmo-audit.md) — audit du 2026-12-31 à `efed95ba1` du gizmo de l'éditeur : 24 défauts (8 majeurs) mesurés ou lus, calcul des autres moteurs, choix validés à garder, conseil : supprimer `GizmoTool` et recréer le gizmo dans `CasaEngine.Editor`.
- [inspector-control-analysis.md](inspector-control-analysis.md) — analyse du contrôle Inspector façon Unreal *Details* / Unity *Inspector* (2026-12-11) : 52 fonctionnalités sourcées et priorisées, état de `MGPropertyGrid` et des inspecteurs de l'éditeur, architecture proposée dans MGUI. Plan : [inspector-control-tasks.md](../tasks/inspector-control-tasks.md).

## Audio

- [analysis-audio-system.md](analysis-audio-system.md) — analyse du système audio et décisions D1 → D13 (bus, streaming, asset `.sound`, éditeur), reprises dans ADR-0001 et ADR-0002.
- [psx-audio-audit.md](psx-audio-audit.md) — audit du 2026-12-26 à `79c51372d` du dossier `Audio/Psx` (puce sonore PlayStation simulée) : pourquoi il existe, qui s'en sert (deux convertisseurs hors ligne, aucun jeu en direct), équivalents modernes, bibliothèques, retrait conseillé en six étapes et cinq questions à l'auteur.
- [psx-audio-removal-inventory.md](psx-audio-removal-inventory.md) — inventaire du 2026-12-26 pour le retrait de cette puce : projets, branches et copies de travail qui la citent, ses deux versions en service, sessions à prévenir.
- [ogg-music-measures.md](ogg-music-measures.md) — mesures du 2026-12-26 pour les musiques en Ogg lues en flux : taille des musiques des projets, mémoire, décodeurs et encodeurs essayés.

## Rendu et materials

- [material-shader-class-audit.md](material-shader-class-audit.md) — classification des types material/shader (actif, transition, dead code).
- [analysis-graphic-pipeline.md](analysis-graphic-pipeline.md) — analyse du pipeline graphique.
- [octree-visibility-audit.md](octree-visibility-audit.md) — audit du 2026-12-31 à `9e2c23d70` de l'octree et du choix des objets visibles : neuf défauts, dont trois bloquants reproduits, mesures jusqu'à 50 000 objets, conseil de remplacer l'octree par un tableau plat, frustum culling à garder, occlusion culling à écarter, quatre lots et sept questions.

## Animation et 2D

- [animation-example-analysis-report.md](animation-example-analysis-report.md) — analyse DigitalRune / GameAnimationProgramming.
- [animation2d-editor-surface-notes.md](animation2d-editor-surface-notes.md) — surface éditeur Animation2D vérifiée.
- [analysis_tilemaps_casaengine.md](analysis_tilemaps_casaengine.md) — analyse de la gestion des TileMaps (source du plan de modernisation).
- [analysis-tilemap-render-spaces.md](analysis-tilemap-render-spaces.md) — espaces de rendu des TileMaps (2D pixel-perfect vs monde 3D) : caméra ortho, pixel-perfect, RT→quad, viewport 2D éditeur.

## Démos et assets

- [analysis-example-project.md](analysis-example-project.md) — qualité des démos (`CasaEngine.Demos`, `Projects`).
- [analysis-LoadDirectly.md](analysis-LoadDirectly.md) — chargement d'assets dans les démos (`LoadDirectly`).
- [assets-and-packaging-audit.md](assets-and-packaging-audit.md) — audit du 2026-12-31 à `533b96177` des assets pour l'éditeur, le jeu et une future version publiée : état par type, blocages de l'empaquetage, comparaison avec Unreal, Unity et Godot, mesures, avis format par format, trois options et neuf étapes. Aucun code ; choix de l'auteur attendus.

## Validations et checklists

- [editor-input-routing-validation.md](editor-input-routing-validation.md) — validation du routage input éditeur.
- [ui-screen-editor-perf-assessment.md](ui-screen-editor-perf-assessment.md) — perf de la preview du screen editor.
- [editor-final-smoke-checklist.md](editor-final-smoke-checklist.md) — checklist finale de smoke tests éditeur.
- [editor-history-smoke.md](editor-history-smoke.md) — checklist smoke undo/redo.

## Restructuration des documents (2026-11-30)

- [docs-restructure-baseline.md](docs-restructure-baseline.md) — mesure de départ du contrôle `Tools/check-docs.sh`.
- [docs-restructure-plan-triage.md](docs-restructure-plan-triage.md) — classement des plans de `docs/tasks/` et copie mot pour mot de leurs restes à faire.

## Rétrodocumentation (2026-12-22)

- [retrodoc-audit.md](retrodoc-audit.md) — audit initial du chantier de rétrodocumentation à `a9ee85c17` : référence de build et de tests, matrice de couverture des 34 systèmes, ce que l'automatisation peut capturer, écarts consignés, points de départ des audits PSX et doublons. Plan : `openspec/changes/retrodocument-engine-and-editor/`.
- [retrodoc-audit-systems.md](retrodoc-audit-systems.md) — annexe : fiche de chaque système (types d'entrée, outil d'éditeur, démos et tests, marqueurs, mentions PSX, doublons candidats, limites de lecture) et dépendances entre projets.
- [retrodoc-audit-existing-docs.md](retrodoc-audit-existing-docs.md) — annexe : tri des 114 documents de `docs/engine/` et `docs/editor/` par système, citations de chacun, rôle proposé et travail prévu, passages « Unverified ».
- [retrodoc-review-sprites.md](retrodoc-review-sprites.md) — revue du système S15, sprites, à `3a5867fcd` : 23 défauts de code (1 bloquant, 7 majeurs), 5 imitations PSX établies et 2 hypothèses à confirmer par l'auteur, 7 doublons constatés et 1 candidat, réponses aux points de la fiche S15 ; complétée le 2026-12-23 par 12 défauts trouvés pendant la vérification des documents (D24 à D35, dont 4 bloquants et 1 majeur).
- [retrodoc-review-application-and-game-loop.md](retrodoc-review-application-and-game-loop.md) — revue du système S01, application et boucle de jeu, à `012f2f02b` : 22 défauts de code (1 bloquants, 5 majeurs), 0 imitations PSX établies et 0 hypothèses à confirmer par l'auteur, 5 doublons constatés et 1 candidats. Complétée par 5 défauts trouvés pendant la vérification des documents (D23 à D27).
- [retrodoc-review-cameras-and-views.md](retrodoc-review-cameras-and-views.md) — revue du système S03, caméras et vues, à `1fe3538d0` : 16 défauts de code (2 bloquants, 3 majeurs), 1 imitations PSX établies et 3 hypothèses à confirmer par l'auteur, 7 doublons constatés et 3 candidats. Complétée par 4 défauts trouvés pendant la vérification des documents (D17 à D20).
- [retrodoc-review-world-and-entities.md](retrodoc-review-world-and-entities.md) — revue du système S02, monde, scène, entités et composants, à `eddae6c67` : 20 défauts de code (3 bloquants, 4 majeurs), 0 imitations PSX établies et 1 hypothèses à confirmer par l'auteur, 7 doublons constatés et 3 candidats. Complétée par 2 défauts trouvés pendant la vérification des documents (D21 à D22). Complétée par 2 défauts trouvés pendant la vérification des documents (D23 à D24).
- [retrodoc-review-input.md](retrodoc-review-input.md) — revue du système S04, entrées, à `59d98ffc9` : 15 défauts de code (1 bloquants, 4 majeurs), 0 imitations PSX établies et 2 hypothèses à confirmer par l'auteur, 5 doublons constatés et 3 candidats. Complétée par 1 défaut trouvé pendant la vérification des documents (D16 à D16).
- [retrodoc-review-character-motion.md](retrodoc-review-character-motion.md) — revue du système S06, déplacement du personnage, à `11e365b9c` : 8 défauts de code (0 bloquants, 0 majeurs), 5 imitations PSX établies et 3 hypothèses à confirmer par l'auteur, 1 doublons constatés et 1 candidats. Complétée par 1 défaut trouvé pendant la vérification des documents (D9 à D9). Complétée par 1 défaut trouvé pendant la vérification des documents (D10 à D10).
- [retrodoc-review-physics-and-collision.md](retrodoc-review-physics-and-collision.md) — revue du système S05, physique et collision, à `1e22b3597` : 17 défauts de code (1 bloquants, 2 majeurs), 1 imitations PSX établies et 2 hypothèses à confirmer par l'auteur, 5 doublons constatés et 2 candidats. Complétée par 2 défauts trouvés pendant la vérification des documents (D18 à D19).
- [retrodoc-review-save-games-guide.md](retrodoc-review-save-games-guide.md) — revue du système S08, sauvegardes de partie, à `3a6ca7667` : 4 défauts de code (0 bloquants, 0 majeurs), 0 imitations PSX établies et 0 hypothèses à confirmer par l'auteur, 3 doublons constatés et 0 candidats.
- [retrodoc-review-scripting-and-coroutines.md](retrodoc-review-scripting-and-coroutines.md) — revue du système S07, scripts et coroutines, à `81ab6c5be` : 11 défauts de code (0 bloquants, 0 majeurs), 0 imitations PSX établies et 1 hypothèses à confirmer par l'auteur, 3 doublons constatés et 2 candidats. Complétée par 2 défauts trouvés pendant la vérification des documents (D12 à D13). Complétée par 1 défaut trouvé pendant la vérification des documents (D14 à D14).
- [retrodoc-review-render-pipeline.md](retrodoc-review-render-pipeline.md) — revue du système S10, pipeline de rendu 3D, à `27943db1c` : 14 défauts de code (0 bloquants, 6 majeurs), 0 imitations PSX établies et 1 hypothèses à confirmer par l'auteur, 7 doublons constatés et 1 candidats. Complétée par 2 défauts trouvés pendant la vérification des documents (D15 à D16) et par une correction de citation de D10.
- [retrodoc-review-assets.md](retrodoc-review-assets.md) — revue du système S09, assets : catalogue, chargement, sérialisation, à `766750000` : 19 défauts de code (1 bloquants, 2 majeurs), 0 imitations PSX établies et 1 hypothèses à confirmer par l'auteur, 5 doublons constatés et 1 candidats. Complétée par 8 défauts trouvés pendant la vérification des documents (D20 à D27).
- [retrodoc-review-environment-and-sky.md](retrodoc-review-environment-and-sky.md) — revue du système S11, Environnement, ciel et lens flare, à `e8e399abb` : 13 défauts de code (0 bloquants, 2 majeurs), 0 imitations PSX établies et 0 hypothèses à confirmer par l'auteur, 7 doublons constatés et 1 candidats. Complétée par 4 défauts trouvés pendant la vérification des documents (D14 à D17).
- [retrodoc-review-materials-and-shaders.md](retrodoc-review-materials-and-shaders.md) — revue du système S12, Matériaux et shaders, à `1c2f9255d` : 17 défauts de code (0 bloquants, 5 majeurs), 0 imitations PSX établies et 0 hypothèses à confirmer par l'auteur, 7 doublons constatés et 2 candidats. Complétée par 8 défauts trouvés pendant la vérification des documents (D18 à D25).
- [retrodoc-review-models.md](retrodoc-review-models.md) — revue du système S13, Modèles 3D statiques et skinnés, à `d84eb2106` : 15 défauts de code (1 bloquants, 5 majeurs), 2 imitations PSX établies et 0 hypothèses à confirmer par l'auteur, 6 doublons constatés et 2 candidats. Complétée par 2 défauts trouvés pendant la vérification des documents (D16 à D17).
- [retrodoc-review-skeletal-animation.md](retrodoc-review-skeletal-animation.md) — revue du système S14, Animation squelettique, à `c39194b5e` : 22 défauts de code (4 bloquants, 2 majeurs), 2 imitations PSX établies et 1 hypothèses à confirmer par l'auteur, 6 doublons constatés et 2 candidats. Complétée par 5 défauts trouvés pendant la vérification des documents (D23 à D27).
- [retrodoc-review-animation2d.md](retrodoc-review-animation2d.md) — revue du système S16, Animation 2D, à `a093ccfcd` : 21 défauts de code (1 bloquants, 6 majeurs), 3 imitations PSX établies et 1 hypothèses à confirmer par l'auteur, 5 doublons constatés et 1 candidats. Complétée par 3 défauts trouvés pendant la vérification des documents (D22 à D24).
- [retrodoc-review-tilemaps.md](retrodoc-review-tilemaps.md) — revue du système S17, Cartes de tuiles, à `235b6ef75` : 18 défauts de code (3 bloquants, 1 majeurs), 0 imitations PSX établies et 1 hypothèses à confirmer par l'auteur, 6 doublons constatés et 2 candidats. Complétée par 5 défauts trouvés pendant la vérification des documents (D19 à D23).
- [retrodoc-review-particles.md](retrodoc-review-particles.md) — revue du système S19, Particules, à `d0599ae28` : 14 défauts de code (1 bloquants, 5 majeurs), 0 imitations PSX établies et 0 hypothèses à confirmer par l'auteur, 5 doublons constatés et 1 candidats. Complétée par 4 défauts trouvés pendant la vérification des documents (D15 à D18).
- [retrodoc-review-backdrop-layers-and-screen-effects.md](retrodoc-review-backdrop-layers-and-screen-effects.md) — revue du système S18, Couches de fond 2D et effets d'écran, à `9f08ec813` : 11 défauts de code (0 bloquants, 2 majeurs), 6 imitations PSX établies et 3 hypothèses à confirmer par l'auteur, 6 doublons constatés et 2 candidats. Complétée par une correction de l'audit, sans nouveau défaut (partie 8).
- [retrodoc-review-audio.md](retrodoc-review-audio.md) — revue du système S20, Audio, à `f422e1ab8` : 12 défauts de code (0 bloquants, 0 majeurs), 8 imitations PSX établies et 0 hypothèses à confirmer par l'auteur, 6 doublons constatés et 1 candidats. Complétée par 5 défauts trouvés pendant la vérification des documents (D13 à D17).
- [retrodoc-review-video-guide.md](retrodoc-review-video-guide.md) — revue du système S21, Vidéo MDEC, à `6017cfc14` : 4 défauts de code (0 bloquants, 0 majeurs), 5 imitations PSX établies et 0 hypothèses à confirmer par l'auteur, 1 doublons constatés et 1 candidats. Complétée par une précision de l'audit, sans nouveau défaut (partie 8).
- [retrodoc-review-cutscenes.md](retrodoc-review-cutscenes.md) — revue du système S22, Cutscenes, à `4696b8f74` : 14 défauts de code (0 bloquants, 2 majeurs), 0 imitations PSX établies et 2 hypothèses à confirmer par l'auteur, 4 doublons constatés et 2 candidats. Complétée par 1 défaut trouvé pendant la vérification des documents (D15).
- [retrodoc-review-dialogue-and-fonts.md](retrodoc-review-dialogue-and-fonts.md) — revue du système S23, Dialogue et polices bitmap, à `315a73eea` : 14 défauts de code (0 bloquants, 4 majeurs), 0 imitations PSX établies et 0 hypothèses à confirmer par l'auteur, 1 doublons constatés et 1 candidats. Complétée par 2 défauts trouvés pendant la vérification des documents (D15 à D16), par une correction de citation de D10 et par une correction de D4.
- [retrodoc-review-ui-screens.md](retrodoc-review-ui-screens.md) — revue du système S24, Écrans d'UI, à `dc1562793` : 24 défauts de code (2 bloquants, 7 majeurs), 0 imitations PSX établies et 0 hypothèses à confirmer par l'auteur, 6 doublons constatés et 3 candidats. Complétée par 7 défauts trouvés pendant la vérification des documents (D25 à D31) et une correction de l'audit.
- [retrodoc-review-ai-navigation.md](retrodoc-review-ai-navigation.md) — revue du système S25, IA : navigation et steering, à `2a93da157` : 29 défauts de code (9 bloquants, 3 majeurs), 0 imitations PSX établies et 3 hypothèses à confirmer par l'auteur, 6 doublons constatés et 4 candidats. Complétée par 1 défaut trouvé pendant la vérification des documents (D30).
- [retrodoc-review-ai-decision.md](retrodoc-review-ai-decision.md) — revue du système S26, IA : décision et apprentissage, à `580f03fd6` : 20 défauts de code (8 bloquants, 2 majeurs), 0 imitations PSX établies et 0 hypothèses à confirmer par l'auteur, 2 doublons constatés et 1 candidats. Complétée par 1 défaut trouvé pendant la vérification des documents (D21), une correction et deux précisions de l'audit.
- [retrodoc-review-world-editing.md](retrodoc-review-world-editing.md) — revue du système S29, Édition du monde, à `297800529` : 20 défauts de code (5 bloquants, 3 majeurs), 0 imitations PSX établies et 0 hypothèses à confirmer par l'auteur, 8 doublons constatés et 2 candidats. Complétée par 6 défauts trouvés pendant la vérification des documents (D21 à D26) et une correction de l'audit.
- [retrodoc-review-editor-shell.md](retrodoc-review-editor-shell.md) — revue du système S28, Shell de l'éditeur, à `df5e27c15` : 22 défauts de code (5 bloquants, 4 majeurs), 0 imitations PSX établies et 0 hypothèses à confirmer par l'auteur, 5 doublons constatés et 3 candidats. Complétée par 4 défauts trouvés pendant la vérification des documents (D23 à D26), une précision et une correction de citation de l'audit.
- [retrodoc-review-play-in-editor-guide.md](retrodoc-review-play-in-editor-guide.md) — revue du système S30, Play dans l'éditeur, à `79caf8049` : 11 défauts de code (0 bloquants, 2 majeurs), 0 imitations PSX établies et 0 hypothèses à confirmer par l'auteur, 1 doublons constatés et 1 candidats. Complétée par 1 défaut trouvé pendant la vérification des documents (D12 à D12).
- [retrodoc-review-content-browser.md](retrodoc-review-content-browser.md) — revue du système S31, Content Browser, à `76fcbb6ca` : 20 défauts de code (2 bloquants, 4 majeurs), 0 imitations PSX établies et 0 hypothèses à confirmer par l'auteur, 4 doublons constatés et 1 candidats. Complétée par 4 défauts trouvés pendant la vérification des documents (D21 à D24) et une correction de l'audit.
- [retrodoc-review-remote-control-and-automation.md](retrodoc-review-remote-control-and-automation.md) — revue du système S32, Pilotage à distance et automation, à `355ad13c8` : 14 défauts de code (2 bloquants, 0 majeurs), 0 imitations PSX établies et 2 hypothèses à confirmer par l'auteur, 4 doublons constatés et 2 candidats ; une précision de l'audit ajoutée pendant la vérification des documents.
- [retrodoc-review-demos-and-samples.md](retrodoc-review-demos-and-samples.md) — revue du système S33, Démos et projets d'exemple, à `e062cb685` : 12 défauts de code (0 bloquants, 1 majeurs), 4 imitations PSX établies et 2 hypothèses à confirmer par l'auteur, 3 doublons constatés et 4 candidats.
- [retrodoc-review-repo-tooling.md](retrodoc-review-repo-tooling.md) — revue limitée du système S34, Outillage du dépôt, à `04df783fe` : 0 imitations PSX établies et 0 hypothèses à confirmer par l'auteur, 4 doublons constatés et 1 candidats.
- [retrodoc-review-core-utilities.md](retrodoc-review-core-utilities.md) — revue limitée du système S27, Utilitaires du socle, à `b196e18da` : 0 imitations PSX établies et 0 hypothèses à confirmer par l'auteur, 7 doublons constatés et 3 candidats.
- [retrodoc-review-cross-system.md](retrodoc-review-cross-system.md) — passe transverse à `d4d20212a` : 25 recoupements entre audits, 19 doublons entre systèmes constatés et 3 candidats, absents des 34 audits ; table de couverture des 1 749 fichiers de code suivis (1 259 lus, 204 lus en partie, 286 non couverts) et réponses des audits aux rattachements de P21.
- [retrodoc-psx-imitations.md](retrodoc-psx-imitations.md) — rapport global des imitations du matériel PSX à `8d51f757b` : les 42 imitations établies (11 systèmes) et les 31 hypothèses à confirmer par l'auteur (17 systèmes) des 34 audits de revue, recopiées par système, avec un regroupement par famille et les mentions de la PSX hors entrées.
- [retrodoc-duplicates.md](retrodoc-duplicates.md) — rapport global des doublons à `94ce84447` : les 226 entrées des 34 audits de revue et les 22 de la passe transverse, rangées en doublons de features (27 constatés, 29 candidats) puis de code (157 constatés, 33 candidats), 2 non classées ; 25 recoupements entre audits.
- [retrodoc-final-report.md](retrodoc-final-report.md) — rapport final de la rétrodocumentation à `8faca9235` : couverture atteinte par système et par catégorie, niveaux de vérification, captures manuelles à prendre, vérifications finales (7.1 en ⚠️, 7.3 en 🧪), écarts au plan et questions ouvertes à l'auteur ; renvoie aux 34 audits de revue et aux deux rapports globaux.
- [retrodoc-defects-status.md](retrodoc-defects-status.md) — état au 2026-12-31, à `c8050e70e`, des défauts relevés par les revues : 617 points distincts, 200 clos, 357 toujours présents, 52 corrigés en partie ; aucun point bloquant ou majeur n'est resté entier ; lots proposés et 17 questions à l'auteur.

## Sous-dossiers

- [editor-remote-control-2-baseline/README.md](editor-remote-control-2-baseline/README.md) — sorties de référence des smokes d'automation du pilotage de l'éditeur.
- [docs-restructure-decision-coverage-01.md](docs-restructure-decision-coverage-01.md) — décisions et restes relevés avant réduction des plans terminés, lot 01.
- [docs-restructure-decision-coverage-02.md](docs-restructure-decision-coverage-02.md) — décisions et restes relevés avant réduction des plans terminés, lot 02.
- [docs-restructure-decision-coverage-03.md](docs-restructure-decision-coverage-03.md) — décisions et restes relevés avant réduction des plans terminés, lot 03.
- [docs-restructure-decision-coverage-04.md](docs-restructure-decision-coverage-04.md) — décisions et restes relevés avant réduction des plans terminés, lot 04.
- [docs-restructure-decision-coverage-05.md](docs-restructure-decision-coverage-05.md) — décisions et restes relevés avant réduction des plans terminés, lot 05.
- [docs-restructure-decision-coverage-06.md](docs-restructure-decision-coverage-06.md) — décisions et restes relevés avant réduction des plans terminés, lot 06.
- [docs-restructure-decision-coverage-07.md](docs-restructure-decision-coverage-07.md) — décisions et restes relevés avant réduction des plans terminés, lot 07.
- [docs-restructure-decision-coverage-08.md](docs-restructure-decision-coverage-08.md) — décisions et restes relevés avant réduction des plans terminés, lot 08.
- [docs-restructure-decision-coverage-09.md](docs-restructure-decision-coverage-09.md) — décisions et restes relevés avant réduction des plans terminés, lot 09.
- [docs-restructure-decision-coverage-10.md](docs-restructure-decision-coverage-10.md) — décisions et restes relevés avant réduction des plans terminés, lot 10.
- [docs-restructure-verification-t4-1.md](docs-restructure-verification-t4-1.md) — documentation checked against the code, animation (T4.1).
- [docs-restructure-verification-t4-2.md](docs-restructure-verification-t4-2.md) — documentation checked against the code, rendering (T4.2).
- [docs-restructure-verification-t4-3.md](docs-restructure-verification-t4-3.md) — documentation checked against the code, rendering-2d (T4.3).
- [docs-restructure-verification-t4-4.md](docs-restructure-verification-t4-4.md) — documentation checked against the code, tilemaps-particles-video (T4.4).
- [docs-restructure-verification-t4-5.md](docs-restructure-verification-t4-5.md) — documentation checked against the code, physics (T4.5).
- [docs-restructure-verification-t4-6.md](docs-restructure-verification-t4-6.md) — documentation checked against the code, gameplay (T4.6).
- [docs-restructure-verification-t4-7.md](docs-restructure-verification-t4-7.md) — documentation checked against the code, audio (T4.7).
- [docs-restructure-verification-t4-8.md](docs-restructure-verification-t4-8.md) — documentation checked against the code, resources-ui (T4.8).
- [docs-restructure-verification-t4-9.md](docs-restructure-verification-t4-9.md) — documentation checked against the code, editor (T4.9).
- [docs-restructure-verification-t4-10.md](docs-restructure-verification-t4-10.md) — documentation checked against the code, editor-timeline (T4.10).
- [docs-restructure-verification-t4-11.md](docs-restructure-verification-t4-11.md) — documentation checked against the code, ui-screen-editor (T4.11).
- [docs-restructure-verification-t4-12.md](docs-restructure-verification-t4-12.md) — documentation checked against the code, documents changed or added by the merge of `origin/main` (T6.1).
- [docs-restructure-unverified.md](docs-restructure-unverified.md) — passages des documents du moteur et de l'éditeur que le code ne tranche pas (point ouvert O3).
