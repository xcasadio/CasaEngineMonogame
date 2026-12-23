# Rétrodocumentation du moteur et de l'éditeur : rapport final

- Date : 2026-12-23
- Commit lu : `8faca9235`
- Objet : rapport final du chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 7.4) : couverture atteinte par système et par catégorie, niveaux de vérification, captures manuelles à prendre, questions ouvertes à l'auteur, renvois aux deux rapports globaux et aux audits de revue.
- Méthode : rapport assemblé par script par le coordinateur. Les chiffres des parties 2 et 5 se recalculent depuis le suivi [../documentation-coverage.md](../documentation-coverage.md) ; ceux des parties 3 et 4 depuis les en-têtes des documents et `git diff --name-status a9ee85c17 HEAD` ; ceux de la partie 6 depuis les audits de revue, les deux rapports globaux et la passe transverse. La source est dite à chaque fois.
- Portée : le chantier documente ce que le code contient et ne corrige rien. Ni le code du moteur, de l'éditeur, des démos et des tests, ni les sous-modules, ni les specs de `openspec/specs/` n'ont été modifiés ; hors `docs/`, `openspec/` et les règles des agents, seul `Tools/check-docs.sh` a changé. Rien n'est poussé ni fusionné.

## 1. Résultat en bref

- 99 commits sur la branche `xcasadio/docs-retrodocumentation-workflow-review` depuis `a9ee85c17`, la référence de l'audit initial [retrodoc-audit.md](retrodoc-audit.md).
- Tâches du plan : 91 faites sur 93 ; en ⚠️ : 7.1 ; en 🧪 : 7.3 (voir la partie 7).
- 198 documents dans les quatre catégories (108 dans `docs/engine`, 48 dans `docs/editor`, 29 dans `docs/architecture`, 13 dans `docs/tutorials`), tous avec leur en-tête complet et la ligne `Verification` ; 97 images dans `docs/images/`.
- 34 systèmes suivis : 32 documentés, 2 revus sans guide (S27, S34). Aucune colonne du suivi ne vaut `missing`, `incomplete` ni `outdated`.
- Revue de code : 34 audits de revue, 623 défauts consignés (65 bloquants, 105 majeurs, 337 mineurs, 116 questions).
- Imitations du matériel PSX : 42 établies et 31 hypothèses, dans [retrodoc-psx-imitations.md](retrodoc-psx-imitations.md).
- Doublons : 248 entrées dans [retrodoc-duplicates.md](retrodoc-duplicates.md) (features : 27 constatés, 29 candidats ; code : 157 constatés, 33 candidats ; 2 non classés).

## 2. Couverture par système et par catégorie

Source : tableau « Systems » de [../documentation-coverage.md](../documentation-coverage.md), recopié colonne par colonne. Les valeurs sont celles du suivi, en anglais.

| Système | Implémentation | Guide du moteur | Guide de l'éditeur | Architecture | Tutoriel | Vérification atteinte | PSX |
|---|---|---|---|---|---|---|---|
| S01 — Application et boucle de jeu | in use | verified | n/a | verified | n/a | code, build, tests, manual check missing | none |
| S02 — Monde, scène, entités et composants | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | suspected |
| S03 — Caméras et vues | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | established |
| S04 — Entrées | in use | verified | n/a | verified | n/a | code, build, tests, manual check missing | suspected |
| S05 — Physique et collision | partial | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | established |
| S06 — Déplacement du personnage | in use | verified | n/a | verified | verified | code, build, tests, demo, manual check missing | established |
| S07 — Scripts et coroutines | in use | verified | verified | verified | n/a | code, build, tests, demo, editor, manual check missing | suspected |
| S08 — Sauvegardes de partie | in use | verified | n/a | n/a | verified | code, build, tests, demo, manual check missing | none |
| S09 — Assets : catalogue, chargement, sérialisation | in use | verified | verified | verified | n/a | code, build, tests, editor, manual check missing | suspected |
| S10 — Pipeline de rendu 3D | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | suspected |
| S11 — Environnement, ciel et lens flare | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | none |
| S12 — Matériaux et shaders | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | none |
| S13 — Modèles 3D statiques et skinnés | in use | verified | verified | verified | n/a | code, build, tests, demo, editor, manual check missing | established |
| S14 — Animation squelettique | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | established |
| S15 — Sprites | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | established |
| S16 — Animation 2D | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | established |
| S17 — Cartes de tuiles | in use | verified | verified | verified | verified | code, build, tests, demo, manual check missing | suspected |
| S18 — Couches de fond 2D et effets d'écran | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | established |
| S19 — Particules | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | none |
| S20 — Audio | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | established |
| S21 — Vidéo MDEC | in use | verified | n/a | verified | n/a | code, build, tests, manual check missing | established |
| S22 — Cutscenes | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | suspected |
| S23 — Dialogue et polices bitmap | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | none |
| S24 — Écrans d'UI | partial | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | none |
| S25 — IA : navigation et steering | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | suspected |
| S26 — IA : décision et apprentissage | unverified | verified | n/a | n/a | n/a | code, build, tests | none |
| S27 — Utilitaires du socle | partial | n/a | n/a | n/a | n/a | — | none |
| S28 — Shell de l'éditeur | in use | n/a | verified | verified | n/a | code, build, tests, editor, manual check missing | none |
| S29 — Édition du monde | in use | n/a | verified | verified | verified | code, build, tests, editor, manual check missing | none |
| S30 — Play dans l'éditeur | in use | n/a | verified | verified | n/a | code, build, tests, editor, manual check missing | none |
| S31 — Content Browser | in use | n/a | verified | n/a | n/a | code, build, tests, editor, manual check missing | none |
| S32 — Pilotage à distance et automation | in use | n/a | verified | verified | n/a | code, build, tests, editor, manual check missing | suspected |
| S33 — Démos et projets d'exemple | in use | verified | n/a | n/a | n/a | code, build, tests, demo, manual check missing | established |
| S34 — Outillage du dépôt | in use | n/a | n/a | n/a | n/a | — | none |

Totaux sur les 34 systèmes :

- Implémentation : 30 `in use`, 3 `partial`, 1 `unverified`.
- Guide du moteur : 27 `verified`, 7 `n/a`.
- Guide de l'éditeur : 18 `verified`, 16 `n/a`.
- Architecture : 28 `verified`, 6 `n/a`.
- Tutoriel : 13 `verified`, 21 `n/a`.
- PSX : 11 `established`, 9 `suspected`, 14 `none`.

`partial` (S05, S24, S27) : une partie de l'API du système lève `NotImplementedException`. `unverified` (S26) : ni test ni démo trouvé pour le système, ou rien lancé. Les limites connues de chaque système sont dans la dernière colonne du suivi.

Documents transverses (tableau « Cross-cutting documents » du suivi) : la vue d'ensemble de l'architecture ([../architecture/overview.md](../architecture/overview.md)), la présentation du moteur ([../engine/overview.md](../engine/overview.md)) et les concepts de base ([../engine/core-concepts.md](../engine/core-concepts.md)), tous `verified`. Les 13 tutoriels prévus sont écrits et `verified` (tableau « Planned tutorials »).

## 3. Documents

Source : fichiers `.md` hors `README.md` des quatre dossiers, et `git diff --name-status a9ee85c17 HEAD`.

| Dossier | Documents | Ajoutés par le chantier | Modifiés par le chantier |
|---|---|---|---|
| `docs/engine` | 108 | 28 | 80 |
| `docs/editor` | 48 | 14 | 34 |
| `docs/architecture` | 29 | 29 | 0 |
| `docs/tutorials` | 13 | 13 | 0 |
| Total | 198 | 84 | 114 |

Ligne `Status` des en-têtes : 143 `Implemented`, 31 `Partial`, 24 `Design only`.
Un document `Design only` décrit une conception que le code ne contient pas, ou des notes de conception voisines d'un guide (`<nom>-design-notes.md`).

## 4. Niveaux de vérification

Source : ligne `Verification` de l'en-tête de chaque document (ADR-0321). Une valeur n'y figure que si la vérification a réellement été faite.

| Valeur | Documents (sur 198) | Systèmes qui l'atteignent (sur 34) |
|---|---|---|
| `code` | 198 | 32 |
| `build` | 150 | 32 |
| `tests` | 143 | 32 |
| `demo` | 63 | 22 |
| `editor` | 38 | 17 |
| `manual check missing` | 136 | 31 |

- `code` : les affirmations du document ont été contrôlées contre le code pendant la tâche de son système. La vérification indépendante de chaque système (agent `doc-verifier` en opus, distinct du rédacteur), ses passes et son verdict sont notés sous la tâche du système dans `tasks.md`.
- `build`, `tests` : le build ou les tests cités ont été lancés pendant la tâche du système.
- `demo`, `editor` : une démo ou l'éditeur ont été lancés, sur une copie temporaire d'un projet d'exemple hors du dépôt.
- `manual check missing` : un contrôle demande la main de l'auteur (un geste à la souris, une capture, un ressenti) ; le document dit lequel.

Vérification transversale finale (tâche 7.3) : voir la partie 7.

## 5. Captures manuelles à prendre

Source : colonne « Manual screenshots to take » du suivi, recopiée en anglais. 23 systèmes en listent ; les 11 autres n'en demandent pas.

- S02 — Monde, scène, entités et composants : The Add Component dialog of the entity asset Inspector (not reachable by the remote control); the entity document in a docked layout after a manual double-click in the Content Browser
- S05 — Physique et collision : Inspector of a CollisionComponent in the editor, categories Physics and Collision Fixtures (read from PhysicsComponentEditor only, editor not opened)
- S06 — Déplacement du personnage : walk, jump and ladder with the keyboard (keys cannot be sent by the automation); no editor screenshot
- S07 — Scripts et coroutines : File menu open on Build Scripts; World Inspector Script row with a class chosen; Alert element and note for an unresolved script class name; Logs panel after File > Build Scripts
- S09 — Assets : catalogue, chargement, sérialisation : The Content Browser import dialog (Import files into the Content Browser) and the Import File... item of the empty-area context menu; both are OS or menu elements not reached by the automation.
- S11 — Environnement, ciel et lens flare : World inspector, Environment category (backgroundMode, cubemaps, ambient, Rebuild Environment button) on a copied sample; reflection probes in ColorPipelineDemo (probe cases A, blend, B) in a running demo
- S12 — Matériaux et shaders : Emission section and end of the Lit PBR Inspector (below the visible area); the Materials category of the Static Model component unfolded with its slots; the Select Asset window of a texture property; the Edit menu undo and redo entries; the T key of the MaterialDemo (tint) before and after
- S13 — Modèles 3D statiques et skinnés : Static model document with a material set; material picker open; Save/Reload/undo of a material change; close question (Save changes to 'box' before closing?); read-only glb/gltf preview; Static Model component inspector (Model and Materials categories) in the world editor; SkinnedMeshDemo not launched
- S14 — Animation squelettique : Clip tab after a click on Pause, after ticking Apply Root Motion and after moving Speed or Blend Weight; Edit menu showing `Undo Set Speed`; visual effects of the layers, graph transitions, inertialization and foot lock
- S15 — Sprites : Sprite document with sockets and collision shapes (rectangle and circle outlines over the preview, Socket and Collision groups in the Inspector); Edit menu after "Add Socket" showing `Undo Add Socket`; world viewport of the editor in 2D view with the three discs of `SpriteDrawOrderSample` readable; Inspector of a `Static Sprite` component with `DrawOrder` and `BlendMode` visible
- S16 — Animation 2D : AnimatedSpriteComponent playing an animation in the Tile map demo, framed without the HUD window covering the character; Animation2D Inspector with a keyframe selected; right-click menu of a lane (Add at cursor / Add at playhead); preview during Play
- S17 — Cartes de tuiles : Tile map document of Maps/map_1_1.tileMap on a copy of Projects/RPGDemo (Hierarchy with four layers, Inspector on a selected layer, Collisions ticked); Tile map demo with the character walked to a collision outline, and during a fade (keys 1 and 2); tile map layers with different depth.role values and an entity passing in front of and behind a foreground layer; TileMapSurfaceScreenDemo and TileMap3dDemo were not launched
- S18 — Couches de fond 2D et effets d'écran : Frozen frame actually frozen while the scene changes behind it (needs a timed capture mid-sequence); screen feedback effect applied on a step tour; screen veil fade and wipe (no demo captured); scrolling layers with a PSX semi-transparency mode (PsxBackdropLayers content, no demo uses it)
- S19 — Particules : Inspector scrolled to a Size Curve group and a Color Lifetime group; a Bursts group with one burst; World Viewport with a selected entity carrying a particle effect (shape wire and bounding box); the Fire Loop preview after Blend is set to Alpha
- S20 — Audio : Mixer document with the live banner (AudioMixerAsset set in the project file) and meters moving while a sound plays; Audio panel with meters moving; sound Inspector scrolled to the Playback and Spatial groups
- S22 — Cutscenes : real mouse drag of an action in the tree; typing in an Inspector field and in the Roles row; preview with Sound on; 3D preview view; Cutscene Binding component editor with roles
- S23 — Dialogue et polices bitmap : The dialogue box open on a line and on a choice list in UIOverlayDemo; the bitmap font preview of a .fnt in the asset preview panel
- S24 — Écrans d'UI : pause menu, modal dialog and projected mouse of the demos; Export PNG file dialog; close and quit save questions
- S28 — Shell de l'éditeur : an open menu (File, Edit, Windows); the project launcher; the Quit question; the Editor Preferences panel
- S29 — Édition du monde : Add Component dialog; Hierarchy context menu; Rename Entity dialog; gizmo in rotate and scale modes; Edit menu with the Undo and Redo descriptions
- S30 — Play dans l'éditeur : the viewport while paused (Pause toggle checked)
- S31 — Content Browser : Content Browser panel enlarged (the bottom tab group shows one row of cards only); Grid view with multiple selection (Ctrl + click) and the drop highlight during a drag; the Delete and Delete Items question boxes in Grid view; the preview tab of a fallback file (image, sound with Play and Stop); the Properties dialog (the automated capture showed the path of the temporary copy and was not kept)
- S32 — Pilotage à distance et automation : Window title bar ending with [Remote Control]; Tools menu open with the Remote Control check box ticked

## 6. Revue de code, imitations PSX et doublons

### 6.1 Audits de revue

Source : titres `Dn` et lignes « Gravité » des 34 audits `retrodoc-review-<slug>.md`, parties 1 et 8 (défauts ajoutés pendant la vérification des documents, D26 de `design.md`).

| Système | Défauts | Bloquants | Majeurs | Mineurs | Questions | Audit |
|---|---|---|---|---|---|---|
| S01 — Application et boucle de jeu | 27 | 1 | 5 | 14 | 7 | [retrodoc-review-application-and-game-loop.md](retrodoc-review-application-and-game-loop.md) |
| S02 — Monde, scène, entités et composants | 24 | 3 | 4 | 13 | 4 | [retrodoc-review-world-and-entities.md](retrodoc-review-world-and-entities.md) |
| S03 — Caméras et vues | 20 | 2 | 3 | 9 | 6 | [retrodoc-review-cameras-and-views.md](retrodoc-review-cameras-and-views.md) |
| S04 — Entrées | 16 | 1 | 4 | 9 | 2 | [retrodoc-review-input.md](retrodoc-review-input.md) |
| S05 — Physique et collision | 19 | 1 | 2 | 11 | 5 | [retrodoc-review-physics-and-collision.md](retrodoc-review-physics-and-collision.md) |
| S06 — Déplacement du personnage | 10 | 0 | 0 | 7 | 3 | [retrodoc-review-character-motion.md](retrodoc-review-character-motion.md) |
| S07 — Scripts et coroutines | 14 | 1 | 1 | 11 | 1 | [retrodoc-review-scripting-and-coroutines.md](retrodoc-review-scripting-and-coroutines.md) |
| S08 — Sauvegardes de partie | 4 | 0 | 0 | 3 | 1 | [retrodoc-review-save-games-guide.md](retrodoc-review-save-games-guide.md) |
| S09 — Assets : catalogue, chargement, sérialisation | 27 | 2 | 4 | 17 | 4 | [retrodoc-review-assets.md](retrodoc-review-assets.md) |
| S10 — Pipeline de rendu 3D | 16 | 1 | 6 | 7 | 2 | [retrodoc-review-render-pipeline.md](retrodoc-review-render-pipeline.md) |
| S11 — Environnement, ciel et lens flare | 17 | 1 | 3 | 10 | 3 | [retrodoc-review-environment-and-sky.md](retrodoc-review-environment-and-sky.md) |
| S12 — Matériaux et shaders | 25 | 0 | 5 | 12 | 8 | [retrodoc-review-materials-and-shaders.md](retrodoc-review-materials-and-shaders.md) |
| S13 — Modèles 3D statiques et skinnés | 17 | 1 | 6 | 6 | 4 | [retrodoc-review-models.md](retrodoc-review-models.md) |
| S14 — Animation squelettique | 27 | 4 | 3 | 16 | 4 | [retrodoc-review-skeletal-animation.md](retrodoc-review-skeletal-animation.md) |
| S15 — Sprites | 35 | 5 | 8 | 14 | 8 | [retrodoc-review-sprites.md](retrodoc-review-sprites.md) |
| S16 — Animation 2D | 24 | 1 | 6 | 14 | 3 | [retrodoc-review-animation2d.md](retrodoc-review-animation2d.md) |
| S17 — Cartes de tuiles | 23 | 3 | 1 | 12 | 7 | [retrodoc-review-tilemaps.md](retrodoc-review-tilemaps.md) |
| S18 — Couches de fond 2D et effets d'écran | 11 | 0 | 2 | 5 | 4 | [retrodoc-review-backdrop-layers-and-screen-effects.md](retrodoc-review-backdrop-layers-and-screen-effects.md) |
| S19 — Particules | 18 | 2 | 5 | 9 | 2 | [retrodoc-review-particles.md](retrodoc-review-particles.md) |
| S20 — Audio | 17 | 0 | 0 | 13 | 4 | [retrodoc-review-audio.md](retrodoc-review-audio.md) |
| S21 — Vidéo MDEC | 4 | 0 | 0 | 3 | 1 | [retrodoc-review-video-guide.md](retrodoc-review-video-guide.md) |
| S22 — Cutscenes | 15 | 0 | 2 | 8 | 5 | [retrodoc-review-cutscenes.md](retrodoc-review-cutscenes.md) |
| S23 — Dialogue et polices bitmap | 16 | 0 | 4 | 10 | 2 | [retrodoc-review-dialogue-and-fonts.md](retrodoc-review-dialogue-and-fonts.md) |
| S24 — Écrans d'UI | 31 | 4 | 8 | 16 | 3 | [retrodoc-review-ui-screens.md](retrodoc-review-ui-screens.md) |
| S25 — IA : navigation et steering | 30 | 9 | 3 | 15 | 3 | [retrodoc-review-ai-navigation.md](retrodoc-review-ai-navigation.md) |
| S26 — IA : décision et apprentissage | 21 | 8 | 2 | 8 | 3 | [retrodoc-review-ai-decision.md](retrodoc-review-ai-decision.md) |
| S27 — Utilitaires du socle | 0 | 0 | 0 | 0 | 0 | [retrodoc-review-core-utilities.md](retrodoc-review-core-utilities.md) |
| S28 — Shell de l'éditeur | 26 | 5 | 6 | 14 | 1 | [retrodoc-review-editor-shell.md](retrodoc-review-editor-shell.md) |
| S29 — Édition du monde | 27 | 6 | 3 | 14 | 4 | [retrodoc-review-world-editing.md](retrodoc-review-world-editing.md) |
| S30 — Play dans l'éditeur | 12 | 0 | 2 | 6 | 4 | [retrodoc-review-play-in-editor-guide.md](retrodoc-review-play-in-editor-guide.md) |
| S31 — Content Browser | 24 | 2 | 6 | 10 | 6 | [retrodoc-review-content-browser.md](retrodoc-review-content-browser.md) |
| S32 — Pilotage à distance et automation | 14 | 2 | 0 | 10 | 2 | [retrodoc-review-remote-control-and-automation.md](retrodoc-review-remote-control-and-automation.md) |
| S33 — Démos et projets d'exemple | 12 | 0 | 1 | 11 | 0 | [retrodoc-review-demos-and-samples.md](retrodoc-review-demos-and-samples.md) |
| S34 — Outillage du dépôt | 0 | 0 | 0 | 0 | 0 | [retrodoc-review-repo-tooling.md](retrodoc-review-repo-tooling.md) |
| Total | 623 | 65 | 105 | 337 | 116 | |

Aucun de ces défauts n'est corrigé. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné. Les défauts de gravité « question » ne se tranchent pas par le code : ce sont des questions à l'auteur, dans les audits.

### 6.2 Rapports globaux

- [retrodoc-psx-imitations.md](retrodoc-psx-imitations.md) : 42 imitations établies, dans 11 systèmes, et 31 hypothèses à confirmer par l'auteur.
- [retrodoc-duplicates.md](retrodoc-duplicates.md) : doublons de features (27 constatés, 29 candidats), doublons de code (157 constatés, 33 candidats), 2 entrées non classées.
- [retrodoc-review-cross-system.md](retrodoc-review-cross-system.md) : 25 recoupements entre audits, 19 doublons entre systèmes constatés et 3 candidats ; couverture du code par les revues : sur 1749 fichiers de code suivis, 1259 lus en entier, 204 lus en partie, 286 non couverts.

## 7. Vérifications finales

Source : les notes des tâches 7.1 à 7.3 de `openspec/changes/retrodocument-engine-and-editor/tasks.md`.

### 7.1 Build et tests (tâche en ⚠️)

Mesuré par l'agent `build-ci` (sonnet) à `d4d20212a`, SDK .NET 11.0.100, sans fichier verrouillé. La référence est celle de [retrodoc-audit.md](retrodoc-audit.md), à `a9ee85c17`.

| Commande | Résultat final | Référence |
|---|---|---|
| `dotnet build CasaEngine.MonoGame.sln --no-incremental` | 0 erreur, 304 avertissements (303 distincts) | 0 erreur |
| `dotnet build CasaEngine.Editor.MonoGame.sln --no-incremental` | 0 erreur, 449 avertissements | 0 erreur |
| `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` | 12 080 réussis sur 12 080 | 12 079 réussis, 1 échec |

- L'écart : `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` échouait à la référence (240 octets alloués) et réussit à la mesure finale. Relancé seul trois fois et avec sa classe deux fois par le coordinateur (`--no-build --filter`) : réussi à chaque fois. Le test lit `GC.GetAllocatedBytesForCurrentThread()` brut (`CasaEngine.Tests/Physics/CharacterControllerSolidTests.cs:527`).
- L'écart ne vient ni d'un commit de `main` (aucun n'est fusionné) ni du chantier (aucun code touché). La règle du plan passe donc la tâche en ⚠️ : la question est dans la partie 9, sous 7.1.

### 7.2 Contrôles de structure

- `Tools/check-docs.sh` : `--strict` exige maintenant la ligne `Verification` (contrôle `NO-VERIFICATION`). `bash Tools/check-docs.sh --strict` complet : 0 violation, code de sortie 0.
- `openspec validate --all` : 8 réussis, 0 échec.
- Contrôle par script des cinq lignes d'en-tête des 198 documents : aucun manque, valeurs toutes permises, tous les commits de `Verified against` existent.

### 7.3 Vérification transversale des documents

- Passe 1, agent `doc-verifier` en opus, lecture seule, sur l'ensemble : **REFUTED**. Deux écarts majeurs : la page d'architecture de l'audio et le guide de l'éditeur audio ne se liaient dans aucun sens ; `docs/architecture/assets.md` disait qu'aucun asset n'a d'écrivain dans le runtime. Vingt-six écarts mineurs : liens manquants entre pages d'architecture et guides de l'éditeur, une spec non nommée, treize notes de conception encore en français, des captures manuelles non dites dans les documents. Sans écart : le suivi contre les fichiers présents, les en-têtes, les mentions PSX.
- Corrections : 15 documents corrigés par le coordinateur, chaque fait ajouté relu dans le code ; 13 notes de conception traduites en anglais par trois agents `doc-writer` en sonnet, contrôlées par script contre la version d'avant (mêmes nombres de lignes, de titres et de blocs de code, code typé identique hors un commentaire, mêmes cibles de liens, mêmes nombres et tableaux).
- Captures manuelles : la passe 1 n'avait ouvert ce point que pour 19 systèmes. Le coordinateur l'a contrôlé pour les 15 autres : un manque, dans `docs/editor/audio-editor.md` (S20), corrigé.
- Passe 2, bornée aux corrections, à ces 15 systèmes et au sens des traductions : **non rendue**. L'agent `doc-verifier` en opus s'est arrêté sur la limite hebdomadaire d'Opus avant d'écrire son rapport. Aucun vérificateur indépendant n'a donc relu ni les corrections ni le sens des traductions : les contrôles ci-dessus sont ceux du coordinateur, qui a aussi fait les corrections. La tâche 7.3 reste en 🧪 pour cette raison ; la question est dans la partie 9, sous 7.3.
- Commit des corrections : `8faca9235`.

## 8. Écarts au plan, reports et suites

Chaque écart est aussi noté sous sa tâche dans `tasks.md`.

### 8.1 Écarts au plan

- 6.1 : la passe transverse a été faite en trois lots par trois agents `general-purpose` en opus (recoupements, doublons de code, couverture), au lieu d'un seul agent. Le coordinateur a assemblé l'audit et relu cinq preuves.
- 6.4 : le renvoi des mentions « PSX imitation » vers le rapport global a été fait par un script du coordinateur, pas par l'agent en sonnet que le plan nommait. Le résultat est contrôlé par `rg` (aucune mention ne pointe plus vers un audit de système).
- 7.2 : l'option `--no-header` de `check-docs.sh` saute aussi le contrôle `NO-VERIFICATION`. C'est un choix du coordinateur : sans cela, `--strict --no-header` aurait encore signalé les en-têtes.
- 7.3 : les treize documents de notes de conception encore en français ont été traduits par trois agents `doc-writer` en sonnet, tâche que le plan ne détaillait pas. La règle D10 la demande, puisque le chantier avait modifié ces documents.
- 7.3 : un défaut de code relevé pendant la revue finale, absent des audits, a été ajouté à la partie 8 de [retrodoc-review-world-editing.md](retrodoc-review-world-editing.md) (D27), selon D26.

### 8.2 Limites de ce qui a été vérifié

- La revue de code n'a pas tout lu. Sur 1 749 fichiers du périmètre, 1 259 ont été lus en entier, 204 en partie, 286 par aucun audit, dont 189 côté éditeur ; environ 5 090 lignes de `GameEditor.cs` ne sont citées par aucun audit. Détail : [retrodoc-review-cross-system.md](retrodoc-review-cross-system.md), parties 3 à 5.
- 136 documents sur 198 portent `manual check missing` : une part de leur contenu vient de la lecture du code, sans observation dans l'éditeur ou dans une démo. La partie 5 liste les captures à prendre à la main.
- Les 31 hypothèses d'imitation PSX et les 62 doublons candidats ne sont pas établis : ils attendent une réponse de l'auteur ou une mesure.
- Aucun défaut n'a été corrigé, et aucun n'a été reproduit à l'exécution sauf mention contraire dans son audit : la plupart des preuves sont des lectures de code.

### 8.3 Signalements laissés sans suite

Ces points sortent du périmètre du chantier ou demandent une décision de l'auteur.

- `docs/editor/ui-screen-editor/README.md` est en français et ne lie pas `docs/editor/ui-screens-editor.md`. Le chantier ne l'a pas modifié : la règle D10 ne le fait donc pas traduire.
- `docs/README.md` et les `README.md` d'index sont en français pour partie. Question : les index sont-ils exemptés de la règle de langue des documents de `docs/` ?
- Un guide de l'éditeur doit-il toujours lier la page d'architecture de son système ? Les liens manquants relevés par la revue finale ont été ajoutés, mais la règle n'est écrite nulle part.
- [retrodoc-audit-systems.md](retrodoc-audit-systems.md), ligne 1179, dit que le projet de l'éditeur n'a pas d'`OutputType` explicite ; `CasaEngine.Editor/CasaEngine.Editor.csproj:3` porte `<OutputType>WinExe</OutputType>`. L'audit est en lecture seule : il n'a pas été modifié.
- Le skill `documentation-write` (ligne 41) et ses quatre modèles disent encore que la note « PSX imitation » lie l'audit du système. Depuis 6.4, les documents lient le rapport global. Question posée sous 6.4.
- Une capture de la boîte **Properties** du Content Browser (S31) montrait un chemin du poste de l'auteur : elle a été retirée du dépôt et figure dans les captures à reprendre.
- Trois fichiers `*.locked-by-running-mcp` restent sous `Tools/CasaEngine.Editor.Mcp/bin` : ce sont des binaires renommés pour permettre un build pendant que le serveur MCP de l'éditeur tournait. Ils sont hors de git et peuvent être supprimés quand ce serveur est arrêté.

### 8.4 Suites

- `main` a avancé de 143 commits depuis `a9ee85c17`, la base commune avec cette branche (389 fichiers changés, dont 133 sous `CasaEngine/`). 24 fichiers sont modifiés des deux côtés, tous sous `docs/` : `docs/decisions/README.md`, `docs/engine/README.md`, `docs/editor/README.md` et 21 documents du moteur et de l'éditeur. La fusion demandera de résoudre ces conflits et de relire les documents dont le code a changé sur `main` : leur ligne `Verified against` cite un commit de cette branche.
- Numéro d'ADR en double : `main` porte maintenant `docs/decisions/0321-fog-settings-are-a-world-environment-block.md`, et ses ADR vont jusqu'à 0345. L'ADR-0321 de cette branche (`0321-documentation-categories-verification-line-and-coverage-tracker.md`) devra recevoir un autre numéro à la fusion ; 11 fichiers la citent en plus de ce rapport (`rg -l "ADR-0321|0321-documentation"`), dont `AGENTS.md` et `Tools/check-docs.sh`.
- Revue de l'auteur sur ce rapport et sur les deux rapports globaux ; ses décisions sur les défauts, les imitations PSX et les doublons ouvrent, s'il le veut, d'autres changements.
- Passage de l'ADR de la tâche 1.1 (ADR-0321 sur cette branche) de `Proposed` à `Accepted` après cette revue.
- Fusion dans `main` sur demande explicite de l'auteur, puis `openspec archive retrodocument-engine-and-editor`.

## 9. Questions ouvertes à l'auteur

Source : lignes « Question pour l'auteur » écrites sous les tâches de `openspec/changes/retrodocument-engine-and-editor/tasks.md`, recopiées par script (52 blocs). Un renvoi `Dn`, `Pn`, `Hn`, `Xn` ou `Cn` vise l'audit de revue du système de la tâche. S'y ajoutent les 116 défauts de gravité « question » des audits (partie 6.1), les 31 hypothèses PSX et les candidats du rapport des doublons.

- Tâche 2.6 : les précisions de `build`, `editor` et de la gravité sont des choix du coordinateur ; un tutoriel doit-il porter sa ligne d'imitation PSX quand le guide la porte déjà (appliqué ici, règle écrite) ; garde-t-on les trois captures prises par un script `PrintWindow` hors dépôt, faute d'option de capture dans le Launcher ; où consigner durablement un défaut de code trouvé hors audit (ici : sous cette tâche et dans le suivi) ; `project.save` sur la seule copie temporaire pour rejouer une étape « sauvegarder ».
- Tâche 4.2 (S01 — Application et boucle de jeu) : un `Mode` numérique doit-il être refusé comme pour `AudioBackend` (D23) ; D25 se range-t-il en S01 ou en S02 (absence de garde dans `World.LoadContent`) ; `DebugLogger` écrit par `System.Diagnostics.Debug.Write`, dont le comportement en Release n'est pas prouvé par le dépôt et n'est pas écrit dans le guide. Suivi : guide du moteur et architecture `verified`, éditeur et tutoriel `n/a`. Contrôle : `check-docs` limité aux sept fichiers touchés, 0 violation, aucun chemin cité manquant.
- Tâche 4.4 (S02 — Monde, scène, entités et composants) : la clé `flow_graph` des `.entity` et des `.world` est-elle un reste abandonné (D21) ? Faut-il une action de retrait de composant et un Reload dans le panneau d'asset d'entité (D22) ? `MovingAnEntityDemo` déplace une racine `StaticModelComponent` qui reste en `StaticIndex` : le cube disparaît-il hors du champ de départ ?
- Tâche 4.6 (S03 — Caméras et vues) : D17, la vue par défaut doit-elle suivre la recherche d'ADR-0260 (entités enfants, caméras actives seulement) ? D19, une vue `OnDemand` ou `Throttled` doit-elle être réservée aux cibles de rendu, ou le back buffer doit-il garder son image ? D20, `PictureOffset` et `PictureScale` doivent-ils apparaître dans l'inspecteur (éditeur `Vector2` à écrire) ou faut-il retirer `[InspectorAdvanced]` ?
- Tâche 4.7 (S04 — Entrées) : D11 (une UI modale coupe toute l'entrée du jeu) et D14 (un mapping « AnyKey » n'est pressé qu'un frame).
- Tâche 4.8 (S04 — Entrées) : dans un jeu à vue tamponnée, le gameplay lit la souris en pixels de fenêtre et l'UI en pixels virtuels ; est-ce voulu, ou est-ce un défaut contraire à ADR-0087 à ajouter à l'audit ?
- Tâche 4.10 (S05 — Physique et collision) : la réponse `Overlap` doit-elle s'appliquer par paire, comme ADR-0005 le laisse entendre, ou la règle « capteur seulement si le profil ne bloque rien » est-elle voulue ?
- Tâche 4.12 (S06 — Déplacement du personnage) : (1) la ligne fixée par le skill dit « reproduces a PlayStation hardware behaviour », alors que P1 à P5 reproduisent la logique du jeu d'origine et non le matériel ; les documents de S06 écrivent « reproduces a behaviour of the original game (Alundra) » ; faut-il une seconde forme dans le skill, et reprendre les lignes de S03 et S05 qui gardent « hardware behaviour » pour un comportement du moteur d'origine ? (2) D10 : un personnage en mode heading sans triangle sous le pied doit-il le signaler, ou élever ensemble la racine et `ground_offset` est-il une exigence voulue ? (3) « Prerequisites » de `character-motion.md` demande d'accorder l'espace de simulation à l'axe haut du maillage, alors que le mode heading prend ses axes dans le champ : exigence du rendu ou phrase à retirer ?
- Tâche 4.14 (S07 — Scripts et coroutines) : l'éditeur livré est-il en Debug ou en Release (portée de D13) ; sort de `CasaEngine.DotNetCompiler` (D6) ; D8 ; tableau des autres moteurs des notes de conception du scaffolding.
- Tâche 4.16 (S08 — Sauvegardes de partie) : faut-il inscrire la voie « touches envoyées par script » comme voie de capture documentée dans `docs/images/README.md` ?
- Tâche 4.18 (S09 — Assets : catalogue, chargement, sérialisation) : en vue « Details » du Content Browser, un clic gauche dans le vide vide-t-il la sélection (comportement de l'`MGListView` de MGUI, non lu) ? Le guide ne décrit que la vue Grille.
- Tâche 4.20 (S10 — Pipeline de rendu 3D) : remesurer ou retirer les chiffres des deux passages « Unverified » de `color-pipeline.md` (+0,12 ms, +5 %, temps FXAA, SSAO et clear coat sur un Intel UHD) ; D15 dépend de la requête de l'octree sur les bornes des entités, non lue en profondeur.
- Tâche 4.21 (S11 — Environnement, ciel et lens flare) : D3 (un monde relu en place peut garder son ancien environnement en cache), D12 (deux conventions opposées pour la direction du soleil), D13 (`OpenGlSeamlessCubeMaps` n'appelle que `opengl32.dll`).
- Tâche 4.22 (S11 — Environnement, ciel et lens flare) : gravité de D14 (bloquant ou majeur) ; D3, D12 et D13 de la revue restent des questions ; `EnvironmentLightingResolver` est-il mort exprès (D16) ; faut-il un écrivain d'éditeur pour `.environment` (D15).
- Tâche 4.23 (S12 — Matériaux et shaders) : D6, un effet de projet recompilé n'atteint jamais les matériaux (`ShaderManager` ne refait pas l'acquisition), alors qu'ADR-0297 parle d'une « next acquisition ».
- Tâche 4.24 (S12 — Matériaux et shaders) : D19, le rechargement à chaud des shaders intégrés compile en DirectX_11 (/platform:Windows de Content.mgcb) pour un runtime DesktopGL : a-t-il déjà fonctionné, et /platform:Windows est-il encore voulu ? D20, le repli vers Opaque qui perd l'alpha test et la transparence sans avertissement est-il voulu ? D21, le défaut du libellé [b] est dans MGUI : le consigner ici, dans MGUI, ou les deux ? D24, dans MaterialDemo, le disque vert en alpha test et le cube de verre translucide se voient-ils à la main ?
- Tâche 4.26 (S13 — Modèles 3D statiques et skinnés) : default_animation_clip_asset_id doit-il lancer la lecture ou seulement ordonner les clips ? RootMotionMode doit-il être sauvegardé avec le monde (D17), comme le mode de skinning (D16) ?
- Tâche 4.27 (S14 — Animation squelettique) : P1 (foot lock) et P2 (période de boucle des clips) adaptent le moteur à des données PSX sans imiter le matériel ; restent-ils dans la partie des imitations PSX ?
- Tâche 4.28 (S14 — Animation squelettique) : le delta de root motion au tour de boucle est-il voulu (D24) ? le relais de `AnimationEventTriggered` doit-il suivre `RaiseGameplayNotifications` (D25) ? les clips joués en couche doivent-ils déclencher leurs événements, sinon l'événement « UpperBody/Peak » de `AnimationBlendDemo` est-il à retirer (D26) ?
- Tâche 4.30 (S16 — Animation 2D) : sans `DepthSortable2DComponent`, les parties sont dessinées opaques même quand leur sprite porte un mode de semi-transparence PSX ; le commentaire du code le présente comme voulu : règle à documenter, ou défaut à consigner ?
- Tâche 4.32 (S17 — Cartes de tuiles) : D20, une auto-tuile doit-elle suivre les drapeaux de retournement de sa cellule ? D21, dans quel sens MonoGame lit-il les index 16 bits (128 ou 129 cellules par côté) ?
- Tâche 4.36 (S19 — Particules) : la lecture de StartColor en t = 0 seulement est-elle voulue (D13, D17) : faut-il corriger les dégradés ou les préréglages ? À quoi correspondent les traits blancs et les arcs jaunes de la capture du préréglage Fire Loop ?
- Tâche 4.38 (S20 — Audio) : les voix stéréo (PlayClipStereo) faites pour le port d'Alundra (ADR-0039, ADR-0056) sont-elles une imitation PSX à ajouter à l'audit, ou une simple motivation ? Les « extracted game tracks » d'ADR-0073 sont-elles les pistes d'Alundra ? Une valeur mal typée dans bus_name ou volume est-elle convertie par Newtonsoft ou fait-elle perdre le son (faut-il un test) ? ADR-0084 ligne 33 : dans quel sens va l'écart de 8 trames de flag_end_mute ? D17 : Reload d'un son doit-il refuser quand il reste des modifications, comme le mixer et la particule ? D14 : corriger la description de sound.set_property, ou ouvrir history.undo aux sons ?
- Tâche 4.40 (S21 — Vidéo MDEC) : D4, l'éditeur passe-t-il par InitializeWithWorld, qui force IsVisible à false ? Faut-il ajouter au dépôt le programme de mesure des performances cité par video.md, dont les chiffres ne sont pas vérifiables ?
- Tâche 4.42 (S22 — Cutscenes) : panel.list et history.undo doivent-ils couvrir les onglets de cutscene, ou la liste fermée d'ADR-0093 reste-t-elle la règle ?
- Tâche 4.44 (S23 — Dialogue et polices bitmap) : D14, qui possède l'état ouvert de la boîte, le runner Yarn ou le service de dialogue ? Le pluriel français de Yarn Spinner 3.2.1 n'a été vérifié par aucun test du dépôt : faut-il un test, ou le passage reste-t-il « Unverified » ?
- Tâche 4.45 (S24 — Écrans d'UI) : D4, quelle source fait foi entre la spec `screen-editor` et ADR-0277 ? D23, qui doit restaurer l'état du device après l'UI ? D24, quel chemin écrit le `.uiscreen`, puisque l'éditeur n'écrit que le XAML ?
- Tâche 4.46 (S24 — Écrans d'UI) : D30, l'ajout par la toolbox sur une feuille va en fin de parent alors que la spec `screen-editor` dit « après le nœud sélectionné » : lequel fait foi ? D26, les boutons du HUD restent cliquables sous le menu pause de `UIOverlayDemo` : voulu ? D4, D23, D24 de l'audit et ADR-0082 contre ADR-0312 restent ouverts. `docs/editor/ui-screen-editor/README.md` (français, mentionne des « fondations » de drag and drop) n'a pas été touché : à mettre à jour ?
- Tâche 4.47 (S25 — IA : navigation et steering) : D16, les obstacles sont-ils voulus statiques ? D18, quel est le sens voulu du pont de steering vers le contrôleur dans un monde Y vers le haut ? D23, d'où viennent les rapports 0,93, 0,945 et 0,022 de l'accumulation priorisée ?
- Tâche 4.48 (S25 — IA : navigation et steering) : la grille issue d'une tile map doit-elle suivre la position et le plan de la carte (D30) ? CharacterMotionAuthority.Player et Script ne sont émis par aucun code : réservés au jeu ou à un usage futur ?
- Tâche 4.49 (S26 — IA : décision et apprentissage) : D1, qui doit appeler `DispatchDueMessages` ? Les buts, la machine à états et la logique floue viennent-ils aussi de Buckland ?
- Tâche 4.50 (S26 — IA : décision et apprentissage) : qui doit appeler DispatchDueMessages, GameplayModeRunner ou la boucle d'un jeu (D1, ADR-0245 au statut Proposed) ? Les buts, la machine à états et la logique floue viennent-ils aussi de Buckland (aucun fichier hors de docs/ et openspec/ ne le nomme) ?
- Tâche 4.51 (S28 — Shell de l'éditeur) : les raccourcis globaux lus au clavier brut doivent-ils agir fenêtre inactive ou quand MGUI a déjà traité la touche (non vérifié : ce que rend `Keyboard.GetState` fenêtre inactive) ?
- Tâche 4.52 (S28 — Shell de l'éditeur) : la remise à zéro de la vue d'une tile map à sa réouverture est-elle voulue ?
- Tâche 4.53 (S29 — Édition du monde) : un `.entity` déposé dans le viewport doit-il rester une référence ? La licence Ms-PL du gizmo demande-t-elle le texte et une mention dans le dépôt ?
- Tâche 4.54 (S29 — Édition du monde) : D21, en vue 2D le mode rotation doit-il offrir la rotation autour de Z ? D23, une entité désactivée doit-elle rester cliquable et recevoir la boîte des entités cachées ? D24, le contour de sélection est-il prévu ou la passe est-elle à retirer ? D9, l'absence de copier, couper, coller d'entités est-elle voulue ? `File > Save` réécrit aussi `AssetInfos.json` et le fichier projet : attendu ? Sur la capture `world-editing-camera-preview.png`, le frustum de la caméra est dessiné sans son icône : caméra hors champ ou défaut ?
- Tâche 4.55 (S30 — Play dans l'éditeur) : que doit figer la pause (D6) ? Les documents Sound, Sprite, StaticModel et Texture doivent-ils rester modifiables sans historique pendant le Play (D7) ? Un changement de projet depuis un lanceur déjà ouvert doit-il être refusé pendant le Play (D10) ? Le retour au monde d'édition doit-il remettre sa résolution virtuelle et la taille de fenêtre (D11) ?
- Tâche 4.56 (S30 — Play dans l'éditeur) : D6, D7, D10, D11 de l'audit.
- Tâche 4.58 (S31 — Content Browser) : D22, que doit signifier la marque ` *` du Content Browser ; D24, le clic droit doit-il sélectionner la ligne en vue Details (correctif MGUI ou panneau) ; faut-il un document d'architecture du Content Browser (non prévu par la tâche) ; les captures des menus ont été prises par un script de clics Win32 hors dépôt, voie non listée dans `docs/images/README.md` : la garder ? ; une touche envoyée par ce script n'a pas ouvert le renommage (défaut ou limite du script : à vérifier à la main).
- Tâche 4.59 (S32 — Pilotage à distance et automation) : D8, l'écriture d'une réponse sur le tube nommé se fait sans délai : faut-il une borne ? D9, une capture ne restaure que la cible de rendu et l'automation capture pendant `Update` : acceptable au regard d'AGENTS.md §9.4 ?
- Tâche 4.60 (S32 — Pilotage à distance et automation) : le sens voulu de `destructive` pour les sauvegardes (D5) ; les identifiants de composants à `Guid.Empty` dans `Projects/SpriteDrawOrderSample/DrawOrderWorld.world` sont-ils voulus (une entité à deux composants de cet id rendrait `component_id` ambigu) ; la casse des noms d'enum diffère entre `property.set` et les commandes d'assets (C2), intention inconnue ; une première capture montrait le menu Edit ouvert sans qu'aucune commande l'ait ouvert, cause non cherchée.
- Tâche 4.61 (S33 — Démos et projets d'exemple) : H1, les harnais d'automatisation de l'hôte comptent en updates : choix lié au pas fixe ou imitation ? D11, le dossier `Content/PsxBackdropLayers/` et sa règle de copie sont-ils à retirer ? `EffectQuadDemo` a-t-elle existé (non établi) ?
- Tâche 4.62 (S33 — Démos et projets d'exemple) : `materials-workflow.md` et `render-stats-demo-workflow.md` citent `dotnet run --project CasaEngine.Demos.csproj`, qui suppose le dossier `CasaEngine.Demos` comme dossier courant (non rejoué) ; faut-il un README et une commande de lancement pour `RPGDemo` ; la mise en garde « ne pas lancer `Projects/SampleProject` en place » n'est écrite dans aucun document du dépôt (aucune source dans le code).
- Tâche 4.63 : une page transverse d'architecture doit-elle suivre le modèle complet (douze rubriques « Not applicable ») ou recevoir une exception écrite dans le skill ; faut-il retirer `InternalsVisibleTo.SimpleEditor.cs` (D26) ; `AGENTS.md` §1 dit que `NvgSharp/` a ses propres fichiers de règles, il n'en contient pas ; `CasaEngine.DotNetCompiler` est dans la solution éditeur sans qu'aucun projet le référence, et `CasaEngine.Tests` et `CasaEngine.AposShapes` ne sont dans aucune des deux solutions.
- Tâche 4.64 : aucun `global.json` ne fixe le SDK ; la page dit « .NET SDK 9 » d'après `Directory.Build.props`, alors que la machine build avec le SDK 11.0.100.
- Tâche 5.1 (S27 — Utilitaires du socle) : l'origine et la licence du code de `Core/Packing` (dossier `Licences/` non ouvert).
- Tâche 6.1 : quel système pour `Renderer2DComponent` et `Rendering/Draw2D/` ; `CasaEngine.DotNetCompiler/` et la partie scripts de `CasaEngine.Compiler/` sont-ils un ancien système ou du code à supprimer ; faut-il une revue complémentaire des blocs non lus (`EditorServices/Cutscenes/`, `ScreenEditor/`, `Controls/Timeline/`, `Runtime/Overlays/`, le reste de `GameEditor.cs`) ; quelle syntaxe d'échappement MGUI garder pour T9.
- Tâche 6.2 : les 31 hypothèses sont à confirmer ou à écarter une par une.
- Tâche 6.3 : le classement des cas limites de la partie 6 est à regarder.
- Tâche 6.4 : le skill `documentation-write` (ligne 41 et ses quatre modèles) dit encore qu'une note « PSX imitation » lie l'audit du système ; faut-il que les notes écrites après ce chantier visent le rapport global, qui est une photographie, ou l'audit du système.
- Tâche 7.1 : cet écart, un test intermittent qui échouait à la référence et réussit à la mesure finale, suffit-il à clore la tâche, et faut-il consigner l'intermittence du test comme un défaut dans l'audit du déplacement du personnage (`docs/audits/retrodoc-review-character-motion.md`, partie 8) ?
- Tâche 7.3 : `docs/editor/ui-screen-editor/README.md` (E28) et `docs/README.md` sont en français pour partie et n'ont pas été modifiés par le chantier, les index sont-ils exemptés de la règle de langue ? ; un guide de l'éditeur doit-il toujours lier la page d'architecture de son système (Q2) ? ; reprendre la seconde passe en opus après le retour de la limite, ou l'accepter en l'état ?
