# Plan agent IA — Aperçus d'assets dans la vue standard

Plan de mise en conformité des aperçus d'assets de l'éditeur avec la philosophie des documents Entity et World : l'asset s'affiche dans une vue standard à caméra éditeur pilotable, ses informations et paramètres dans le panneau Inspector.
Les décisions D1 → D10 ci-dessous ont été arbitrées avec l'auteur le 2026-12-11 (réponses aux points P1 → P6 et aux questions Q1 → Q9) : **ce plan les applique, il ne les rediscute pas**. Plan approuvé le 2026-12-11, exécution en mode AUTO demandée par l'auteur.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

- Chaque asset visualisable s'ouvre dans la vue standard de l'éditeur (`WorldViewportPanel` sur un monde d'aperçu) : caméra éditeur pilotable (orbite, zoom, déplacement, F pour cadrer, `docs/editor/viewport-camera-controls.md`), grille, même rendu que les autres vues.
- Ses informations (métadonnées, métriques) et ses paramètres éditables passent dans l'Inspector contextuel ; la vue ne garde que l'image et, au besoin, une barre d'outils de commandes (lecture, pause, reset).
- Une ADR pose la règle pour les futurs assets visualisables.
- Le chantier ne livre pas de nouvelle fonction d'édition : il déplace ce qui existe.

## État vérifié du dépôt (2026-12-11, `main` à `62897f838`)

### Briques standard (Entity, World, Material)

- Routage des ouvertures : `GameEditor.GetAssetDocumentRoutes` (`CasaEngine.Editor/GameEditor.cs:5040-5054`) ; une extension sans route tombe dans `TryOpenAssetPreview` (`GameEditor.cs:5086-5088`).
- Vue standard : `WorldViewportPanel` (`CasaEngine.Editor/Controls/WorldViewportPanel.cs:277`), caméra `ViewportCameraNavigation` partagée (ADR-0089). Instanciée pour le monde (`GameEditor.cs:1598`), l'entité (`EntityAssetEditorPanel.cs:82`, avec `EnablePreviewSelection = true`), le matériau (`GameEditor.cs:4116`), la cutscene (`CutsceneAssetInspectorPanel.cs:1127`) et l'animation 2D (`Animation2dAssetInspectorPanel.cs:261`).
- Modèle le plus simple à réutiliser, le matériau : `GetOrCreateMaterialViewportPanel` (`GameEditor.cs:4112-4122`) crée un `WorldViewportPanel`, lui donne le monde d'aperçu construit par `MaterialPreviewViewport` (`SetWorldOverride(inspectorPanel.GetOrCreatePreviewWorld())`) et l'éclairage neutre (`SetEnvironmentOverride(PreviewEnvironmentFactory.CreateNeutralPreview(Color.DimGray))`).
- Document actif : `EditorDocumentKind` (`CasaEngine.Editor/EditorDocumentKind.cs`, 12 valeurs : None, World, UIScreen, Material, Entity, Animation2d, Sprite, AnimationClip, Particle, Cutscene, TileMap, AudioMixer) et les méthodes `Activate<X>Document` (`GameEditor.cs:4125-4280`).
- Inspector et Hierarchy contextuels : `ContextualDockPanelHost` ; les définitions `ContextualPanelDefinition` sont enregistrées dans `GetOrCreateHierarchyContent` (`GameEditor.cs:1619-1700`) et `GetOrCreateInspectorContent` (`GameEditor.cs:1792-1885`). Inspector enregistré pour : World, UIScreen, Material, Entity, Sprite, Particle, TileMap, Animation2d, Cutscene. Aucun pour Sound, Texture, StaticModel, AnimationClip, AudioMixer ni l'aperçu en lecture seule.

### Inventaire des documents

Caméra « standard » = `WorldViewportPanel` et ses contrôles. Sources : les fichiers cités, `rg "MouseHandler\.\w+ \+="` sur les vues d'aperçu.

| Extension(s) | Classe du document | Vue | Caméra pilotable | Infos et paramètres | Verdict |
|---|---|---|---|---|---|
| `.world` | `WorldViewportPanel` | standard | oui | Inspector + Hierarchy | conforme (référence) |
| `.entity` | `EntityAssetEditorPanel` | standard sur monde d'aperçu | oui | Inspector + Hierarchy | conforme (référence) |
| `.material` | `MaterialAssetInspectorPanel` | standard sur le monde de `MaterialPreviewViewport` | oui | Inspector + Hierarchy | conforme |
| `.cutscene` | `CutsceneAssetInspectorPanel` | standard | oui | Inspector (détails) + Hierarchy (outliner) + Timeline | conforme |
| `.anim2d` | `Animation2dAssetInspectorPanel` | standard, mode front 2D | oui (navigation 2D) | Inspector + Timeline | conforme |
| `.particle` | `ParticleAssetInspectorPanel` + `ParticlePreviewViewport` | propre (cible de rendu dans une image) | **non** : molette (zoom) et bouton « Reset Camera » seulement (`ParticlePreviewViewport.cs:168`, `:233`, `:680-692`) | Inspector + Hierarchy + Toolbox ; métriques et barre de lecture **dans la vue** | **non conforme** (caméra) |
| `.skeletonAnim` | `AnimationClipPreviewPanel` | propre | **non** : caméra fixe (`ConfigureCamera`, `AnimationClipPreviewPanel.cs:865`), aucun gestionnaire souris | **dans la vue** : titre, source, statut, métriques (`:158-242`), mode, boucle, root motion ; pas d'Inspector | **non conforme** |
| `.staticModel` | `StaticModelAssetDocumentPanel` + `ModelPreviewViewport` | propre | **non** : trois-quarts fixe (`asset-documents.md`, « Limits ») | **dans la vue** : liste des meshes et sélecteurs de matériau, Save, Reload ; pas d'Inspector | **non conforme** |
| `.gltf`, `.glb` | `AssetPreviewPanel` + `ModelPreviewViewport` (`AssetPreviewPanel.cs:635`) | propre | **non** | **dans la vue** : fichier, taille, versions GLB/glTF, nombres de meshes, matériaux, images, nœuds ; pas d'Inspector | **non conforme** (cas signalé par l'auteur) |
| `.sprite` | `SpriteAssetInspectorPanel` + `SpritePreviewViewport` | propre, 2D | partielle : molette (zoom) seulement (`SpritePreviewViewport.cs:169`) | Inspector + Hierarchy + Toolbox | **non conforme** (caméra), voir Q1 |
| `.texture` | `TextureAssetDocumentPanel` | image 2D | non | **dans la vue** : sampler, Save, Reload ; pas d'Inspector | **non conforme**, voir Q4 |
| `png`, `jpg`, `jpeg`, `bmp`, `gif`, `tga`, `dds`, `fnt`, binaire carré | `AssetPreviewPanel` | image 2D | non | **dans la vue** | **non conforme**, voir Q4 et Q9 |
| `.tileMap` | `TileMapEditorPanel` | propre, 2D | oui, propre : glisser (pan) et molette (zoom) (`TileMapEditorPanel.cs:201-204`) | Inspector + Hierarchy + Toolbox | conforme sur l'Inspector, caméra propre : voir Q2 |
| `.screen` | `UIScreenPreviewPanel` | designer 2D | sans objet (placement d'éléments) | Inspector + Hierarchy + Toolbox | conforme sur l'Inspector, voir Q3 |
| `.sound` | `SoundAssetInspectorPanel` docké comme document | forme d'onde | sans objet | **dans le document** ; pas d'Inspector | voir Q5 |
| `wav`, `ogg` | `AssetPreviewPanel` | aucune | sans objet | **dans la vue** | voir Q5 |
| `.audioMixer` | `AudioMixerPanel` | console de mixage | sans objet | dans le document | voir Q5 |
| texte, binaire | `AssetPreviewPanel` | texte | sans objet | dans la vue | voir Q6 |
| `.model`, `.skeleton`, `.retargetProfile`, `.environment`, `.gameMode`, `.gameplayMode`, `.tileset`, `.buttonsMapping`, `.dialogue`, `.shader` | aucun : ne s'ouvrent pas (`asset-documents.md`, « Limits ») | — | — | — | voir Q7 |

### Autres faits

- `MaterialAssetInspectorPanel.CreatePreviewContent` (`MaterialAssetInspectorPanel.cs:86`) n'a aucun appelant (`rg CreatePreviewContent`) : le matériau n'affiche plus la vue propre de `MaterialPreviewViewport`, il n'utilise que son monde d'aperçu.
- Tests qui touchent ces panneaux : `CasaEngine.Tests/Editor/SoundAssetInspectorPanelTests.cs`, `AssetSelectorTests.cs` ; `GltfModelPreviewTests.cs` et `GltfModelPreviewRuntimeParityGpuTests.cs` testent `GltfModelPreview`, pas la vue.
- Arbre de travail de l'auteur : `MGUI` modifié, `.vscode/settings.json` et `Projects/SampleProject/.casaeditor/viewport.editor.json` non suivis. À ne jamais indexer.
- Prochain numéro d'ADR libre : 0300 (`ls docs/decisions`).

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Les points P1 à P6 sont acceptés tels qu'écrits. |
| D2 | Q1 + Q2 : le sprite passe dans la vue standard en mode front 2D (T2.1) ; la tile map garde sa vue propre (T2.4 annulée), exception inscrite dans l'ADR. |
| D3 | Q4 + Q9 : images, `.texture` et cube maps `dds` s'affichent sur un quad dans la vue standard en mode front 2D (pan, zoom, F) ; en-têtes et sampler dans l'Inspector ; un `dds` montre ses six faces à plat. |
| D4 | Q5 : les paramètres du `.sound` passent dans l'Inspector ; le document garde la forme d'onde et Play/Stop (T3.1). `wav`, `ogg` et `.audioMixer` restent tels quels, exception inscrite dans l'ADR. |
| D5 | Q3 : l'écran d'UI (`.screen`) est exclu de la règle (designer 2D de mise en page). |
| D6 | Q6 : les aperçus texte et binaire restent hors de la règle. |
| D7 | Q7 : les formats moteur sans document sont hors périmètre ; la règle s'appliquera quand ils en recevront un. |
| D8 | Q8 : les métadonnées d'un `.glb`/`.gltf` s'affichent dans l'Inspector en champs non éditables. |
| D9 | La suppression du code mort de `MaterialPreviewViewport` reste dans T4.1. |
| D10 | O3 : option (a), `WorldViewportPanel` expose l'état de sa caméra front 2D et un point d'accroche de calque MGUI ; le sprite y réutilise `EditorSpriteOverlayRenderer` (réponse de l'auteur du 2026-12-11). |
| D11 | Recette du 2026-12-11 : les `wav` et `ogg` reçoivent la même forme d'onde que le `.sound` (T3.2) ; leur en-tête passe dans l'Inspector. Remplace la partie `wav`/`ogg` de D4 ; `.audioMixer` reste tel quel. |
| D12 | Recette du 2026-12-11 : un seul son d'écoute à la fois dans tout l'éditeur. Lancer une écoute arrête celle qui joue, quel que soit l'onglet ; fermer l'onglet arrête la sienne ; perdre le focus n'arrête rien (T3.3). |

## Points à valider (proposés par l'agent)

| Réf | Proposition |
|---|---|
| P1 | La vue standard d'un aperçu est un `WorldViewportPanel` sur un monde d'aperçu, comme le matériau (`GameEditor.cs:4112-4122`) ; aucune nouvelle classe de vue. Les classes `*PreviewViewport` gardent seulement la construction du monde d'aperçu (`GetOrCreatePreviewWorld`) ; leur cible de rendu et leur `MGImage` disparaissent quand plus rien ne les affiche. |
| P2 | Les informations d'un aperçu en lecture seule (métadonnées d'un `.glb`, métriques d'un clip ou d'un effet de particules) s'affichent dans l'Inspector en champs non éditables. |
| P3 | Chaque document migré reçoit une valeur d'`EditorDocumentKind` (ajout en fin d'énumération : `StaticModel`, `ModelPreview`, puis selon les réponses `Texture`, `ImagePreview`, `Sound`) et sa définition Inspector dans `GetOrCreateInspectorContent`. `AnimationClip` existe déjà. |
| P4 | Les commandes de lecture (Play, Pause, Restart, mode, boucle) restent dans une barre d'outils au-dessus de la vue : ce sont des commandes, pas des informations. |
| P5 | Le cadrage initial reprend celui de l'entité : la vue cadre l'asset à l'ouverture (`BindViewport(focusEntity: true)`, `EntityAssetEditorPanel.cs:86`), la grille et la vitesse de vol suivent sa taille. |
| P6 | Les options d'automation existantes (`--set-static-model-material`, `--set-texture-sampler`, instantanés d'automation des aperçus) gardent leur effet et leurs messages de diagnostic. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/asset-preview-standardization`**, créée depuis `main` au début de l'exécution. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ : `dotnet build CasaEngine.Editor.MonoGame.sln` (dans un dossier de sortie temporaire avec `-o` si un éditeur ou le serveur MCP `casa-editor` verrouille les binaires) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur (`MGUI`, `.vscode/settings.json`, `viewport.editor.json` de SampleProject) : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (`Draw` des vues, rafraîchissement de l'Inspector par frame) ; restaurer tout état GPU modifié ; aucun changement de format d'asset.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : pas de nouvel échec par rapport à la base mesurée au début du chantier.
- `bash Tools/check-docs.sh --strict` : 0 erreur.
- Smoke par document migré : ouvrir l'asset (double-clic ou `--open-asset`), vérifier Alt + glisser gauche (orbite), molette, glisser milieu (pan), F (cadrage) ; vérifier que l'Inspector montre ses informations et que la vue n'en montre plus ; capture de la vue par le contrôle à distance (`docs/editor/editor-remote-control.md`).

---

## Phase 0 — Règle

### ✅ T0.1 — ADR : un asset visualisable s'ouvre dans la vue standard, ses informations dans l'Inspector

- Objectif : ADR-0300 (`Proposed`) qui pose la règle pour tout asset visualisable présent et futur : vue `WorldViewportPanel` sur un monde d'aperçu, caméra éditeur standard, informations et paramètres dans l'Inspector contextuel, commandes de lecture dans une barre d'outils ; exceptions décidées par l'auteur (réponses à Q1 à Q9).
- Fichiers : `docs/decisions/0300-<titre>.md`, `docs/decisions/README.md` (skill `adr`).
- Étapes :
  1. Écrire l'ADR à partir des décisions D (réponses de l'auteur), citer ADR-0089, ADR-0120 et ADR-0290 dont elle modifie la conséquence « caméra fixe ».
  2. L'inscrire dans l'index.
- Validation : `bash Tools/check-docs.sh --strict` sans erreur.
- Commit : `docs(decisions): asset previews open in the standard viewport with an inspector`
- Note de validation (2026-12-11) : ADR-0300 `Proposed` écrite et indexée ; `check-docs.sh --strict` relancé, résultat relevé à la validation globale.

---

## Phase 1 — Aperçus 3D

### ✅ T1.1 — Aperçu `.gltf` / `.glb` dans la vue standard, métadonnées dans l'Inspector

- Objectif : le cas signalé par l'auteur. Le modèle s'affiche dans un `WorldViewportPanel` pilotable ; File, Extension, Size, GLB version, glTF version, Meshes, Materials, Images, Nodes passent dans l'Inspector en lecture seule.
- Fichiers : `CasaEngine.Editor/Controls/AssetPreviewPanel.cs`, `ModelPreviewViewport.cs`, `GameEditor.cs`, `EditorDocumentKind.cs`, `docs/editor/asset-documents.md`.
- Étapes :
  1. Exposer le monde d'aperçu de `ModelPreviewViewport` (`GetOrCreatePreviewWorld`, sur le modèle de `MaterialPreviewViewport`).
  2. Pour le genre Model, construire la vue du document par `WorldViewportPanel` + `SetWorldOverride` + environnement neutre, cadrage à l'ouverture (P5).
  3. Ajouter `EditorDocumentKind.ModelPreview`, `ActivateModelPreviewDocument`, et la définition Inspector qui affiche les métadonnées.
  4. Mettre à jour `asset-documents.md` (section « glTF model preview » et « Limits »).
- Validation : build, tests (`GltfModelPreviewTests`, `GltfModelPreviewRuntimeParityGpuTests` inchangés), smoke sur `battle-model-actor-0-party-member-0.glb`.
- Commit : `feat(editor): show glTF previews in the standard viewport with an inspector`
- Note de validation (2026-12-11) : build de `CasaEngine.Editor` sans erreur ; 74 tests filtrés (`GltfModelPreview`, `AssetPreview`, `ContextualToolPanel`, `EditorHistoryContext`) réussis ; capture d'automation sur `battle-model-actor-0-party-member-0.glb` (projet FF7, `viewport.editor.json` restauré) : modèle dans la vue standard avec grille, métadonnées dans l'Inspector, Hierarchy « No hierarchy » ; orbite essayée par l'auteur pendant l'essai. Le modèle reste mis à l'échelle à 2 unités par `ModelPreviewViewport` (taille du jeu de lumières) ; les gizmos des lumières d'aperçu s'affichent comme dans les documents Entity et Material.

### ✅ T1.2 — Document `.staticModel` dans la vue standard, meshes et matériaux dans l'Inspector

- Objectif : la liste des meshes et sous-meshes avec leur sélecteur de matériau passe dans l'Inspector ; la vue devient un `WorldViewportPanel` pilotable ; Save et Reload suivent les autres documents.
- Fichiers : `CasaEngine.Editor/Controls/StaticModelAssetDocumentPanel.cs`, `ModelPreviewViewport.cs`, `GameEditor.cs`, `EditorDocumentKind.cs`, `docs/editor/asset-documents.md`.
- Étapes :
  1. Réutiliser le monde d'aperçu de T1.1.
  2. Ajouter `EditorDocumentKind.StaticModel`, l'activation et la définition Inspector (lignes de meshes, sélecteurs, statut).
  3. Vérifier `--set-static-model-material` (P6).
- Validation : build, tests, automation `--open-asset <x>.staticModel --set-static-model-material 0=<id>` (rapport identique), smoke.
- Commit : `feat(editor): move the static model document to the standard viewport and inspector`
- Note de validation (2026-12-11) : build de `CasaEngine.Editor` sans erreur ; 182 tests filtrés (`StaticModel`, `AssetPreview`, `ContextualTool`, `EditorHistoryContext`) réussis. Capture d'automation sur `OrientedSpriteSample/Models/box.staticModel` : cube dans la vue standard (grille, lumières d'aperçu), nom, fichier, Save/Reload, ligne Mesh 0 et sélecteur de matériau dans l'Inspector, rien dans la vue. `--set-static-model-material 0=<id box-material>` : diagnostics `Automation static model edit: mesh 0 material_asset_id=...` inchangés, cube orange à la capture, fichier restauré octet pour octet. Nouvelle valeur `EditorDocumentKind.StaticModel` (en fin d'énumération, sans correspondance d'historique : pas d'undo pour ce document, comme avant). Le contenu de l'Inspector est dans un `MGScrollViewer` (la ligne de matériau déborde horizontalement comme dans l'ancienne liste). Le code mort `ModelPreviewViewport.CreateContent` reste pour T4.1.

### ✅ T1.3 — Document `.skeletonAnim` dans la vue standard, informations dans l'Inspector

- Objectif : le personnage animé s'affiche dans un `WorldViewportPanel` pilotable ; source, statut, métriques (durée, temps, root motion, dernier événement), options (boucle, root motion, mode, clip de mélange) passent dans l'Inspector ; Play/Pause/Reset restent dans une barre d'outils (P4).
- Fichiers : `CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs`, `GameEditor.cs`, `docs/` du clip si un document le décrit (à vérifier au début de la tâche).
- Étapes :
  1. Exposer le monde d'aperçu, brancher la vue standard.
  2. Ajouter la définition Inspector pour `EditorDocumentKind.AnimationClip`.
  3. Les métriques changent pendant la lecture : rafraîchir l'Inspector sans allocation par frame (chaînes reconstruites seulement quand la valeur affichée change).
- Validation : build, tests, smoke (lecture, orbite pendant la lecture).
- Commit : `feat(editor): move the animation clip preview to the standard viewport and inspector`
- Note de validation (2026-12-11) : build de `CasaEngine.Editor` sans erreur ; aucun document d'aide ne décrit cet aperçu (`rg` dans `docs/editor` et `docs/engine`), aucune doc modifiée. **Reste à tester (🧪)** : aucun `.skeletonAnim` n'existe dans `Projects/` ni sous `D:\development` (`find`, `fd -e skeletonAnim`), donc le personnage animé n'a pas pu être vu dans la vue standard (lecture, orbite pendant la lecture, cadrage F, bascule Clip/Blend). Vérifié sur un clip minimal fabriqué dans une copie du projet `OrientedSpriteSample` (hors dépôt, sans maillage compatible) : barre Pause/Mode/Reset au-dessus de la vue standard (grille, caméra éditeur), titre, source, options Loop/Apply Root Motion, curseurs Speed/Blend Weight, statut et métriques dans l'Inspector, rien dans la vue. Métriques : la chaîne n'est reconstruite que si la durée, le temps (centièmes), le mouvement racine (millièmes) ou le dernier événement affichés changent. Les métodes de rendu propre (`EnsureRenderViewCreated`, `OnViewportBoundsChanged`, `RefreshPreviewAfterDraw`) restent pour T4.1.
- Note de validation (2026-12-11, T5.1) : vu sur le vrai `Soldier_Walk.skeletonAnim` de `SkinnedAnimationSample`, le personnage était **invisible** et le temps restait à 0. Deux causes, présentes avant ce chantier : (1) le mode Clip jouait le clip sur `RiggedModel.AnimationController`, que le composant n'utilise plus (il anime par son propre `SkinnedMeshAnimationRuntime`) : le clip passe désormais en graphe par `SkinnedMeshComponent.PlayAnimationGraph`, comme le mode Blend, et le temps affiché est celui du nœud du clip ; (2) l'aperçu réduisait le personnage à l'échelle 0,1 et cadrait sur les bornes du composant, calculées sur les sommets non skinnés (ici 18 × 4 × 18 unités, couchées) : échelle 1 comme dans un monde, cadrage à l'ouverture et sur F sur les articulations posées avec une marge (nouveau `WorldViewportPanel.FocusBoundsOverride`). Option d'automation `--animation-clip-blend` (et son test) pour vérifier le mode Blend. Build de `CasaEngine.Editor` sans erreur ; 530 tests filtrés (`EditorAutomationOptions`, `Animation`, `AssetPreview`, `WorldViewport`) réussis. Captures : `Soldier_Walk` texturé qui marche (temps 0,77 s), `Soldier_Run` en `Mode: Blend` avec `Soldier_Idle`. Non vérifié à la main (aucune entrée simulable) : l'orbite pendant la lecture (code commun de la vue standard, recetté par l'auteur sur les autres documents) et l'appui sur F. Doc : section `.skeletonAnim` de `asset-documents.md`. Reste hors chantier : les bornes trop grandes de `SkinnedMeshComponent.GetBoundingBox` (F dans la vue du monde, index spatial).

### ✅ T1.4 — Vue standard pour l'effet de particules

- Objectif : le document `.particle` affiche son monde d'aperçu dans un `WorldViewportPanel` pilotable au lieu de la vue propre de `ParticlePreviewViewport` (molette seule) ; les métriques passent dans l'Inspector existant ; la barre de lecture reste (P4) ; « Reset Camera » devient le cadrage F standard.
- Fichiers : `CasaEngine.Editor/Controls/ParticlePreviewViewport.cs`, `ParticleAssetInspectorPanel.cs`, `GameEditor.cs`, doc du particle editor (à identifier au début de la tâche).
- Étapes :
  1. Exposer le monde d'aperçu ; construire la vue du document comme le matériau.
  2. Déplacer les métriques dans l'Inspector ; retirer le zoom et le reset propres.
  3. Garder l'instantané d'automation (P6).
- Validation : build, tests, smoke (effet en boucle, orbite).
- Commit : `feat(editor): show particle effects in the standard viewport`
- Note de validation (2026-12-11) : build de `CasaEngine.Editor` sans erreur ; aucun test existant ne couvre ces panneaux. Capture d'automation sur `SpriteCutsceneSample/Particles/Sparks.particle` : effet en boucle dans la vue standard (grille, caméra éditeur, contours des émetteurs), barre Play/Pause/Stop/Restart au-dessus de la vue, statut, métriques, Loop et Sim Speed dans l'Inspector au-dessus des émetteurs, rien d'autre dans la vue ; l'instantané d'automation (`Preview Asset/Path/Playback/Loop/...`) est inchangé dans les diagnostics. Écarts assumés : Loop et Sim Speed (options, pas commandes) passent aussi dans l'Inspector avec le statut et les métriques ; le bouton « Reset Camera » et le zoom à la molette sont retirés (remplacés par la caméra standard et F). Les métriques ne reconstruisent leur chaîne que lorsqu'une valeur affichée change. `CreateViewportContent` et le reste de la vue propre restent pour T4.1. Doc : `docs/engine/particle-system-features.md`.

---

## Phase 2 — Aperçus 2D (D2, D3)

### ✅ T2.1 — Sprite dans la vue standard en mode front 2D

- Objectif : (D2) le document `.sprite` utilise un `WorldViewportPanel` en mode front 2D comme l'animation 2D (pan et zoom standard), au lieu de `SpritePreviewViewport` (molette seule).
- Fichiers : `CasaEngine.Editor/Controls/SpritePreviewViewport.cs`, `SpriteAssetInspectorPanel.cs`, `GameEditor.cs`.
- Étapes : sur le modèle d'`Animation2dAssetInspectorPanel.cs:261`.
- Validation : build, tests, smoke ; vérifier l'édition des volumes de collision et de l'origine si elle passe par la vue.
- Commit : `feat(editor): show sprites in the standard front 2D viewport`
- Note de blocage (2026-12-11) : aucun code écrit. La vue du sprite (`SpritePreviewViewport`) n'édite rien à la souris (seul `OnViewportScrolled`, zoom à la molette ; les volumes de collision, l'origine et le hotspot s'éditent dans l'Inspector). En revanche elle **affiche** en surimpression les volumes de collision et le hotspot (cases « Collisions » et « Hotspot », `EditorSpriteOverlayRenderer.Draw` appelé depuis `OnViewportEndingDraw`), dessinés en MGUI avec un `pixelsPerUnit` et un centrage propres à cette vue. La vue standard (`WorldViewportPanel`, mode front 2D) ne publie ni l'état de sa caméra (échelle, cible) ni un point d'accroche de surimpression MGUI sur sa vue (seul `SetPostUiOverlay` existe, sans mapping monde vers écran) ; `SpriteRendererComponent.IsDrawCollisionsEnabled` est un drapeau global du jeu, inutilisable pour une seule vue. Migrer sans cette surimpression supprimerait un affichage existant, ce que le chantier s'interdit (« il déplace ce qui existe »). Voir O3.
- Levée du blocage (2026-12-11, D10, option (a)). Ajouts à `WorldViewportPanel`, additifs et `internal` : `TryGetFront2dView(out centre, out pixelsParUnité)` (centre = cible du contrôleur de caméra, échelle déduite de la distance et du champ de vision, donc valable après zoom molette ou déplacement) et `SetUiOverlay(Action<IUIDrawContext, Rectangle, float>)` (calque MGUI dessiné sur l'image de la vue ; l'abonnement à `OnEndingDraw` de l'hôte n'existe que tant qu'un calque est posé, les autres vues ne paient rien). `EditorSpriteOverlayRenderer.Draw` prend désormais le centre du monde en paramètre au lieu de le déduire du sprite (seul appelant : la vue du sprite). `SpritePreviewViewport` est réécrite sur ce modèle : barre « Collisions » / « Hotspot » au-dessus d'un `WorldViewportPanel` front 2D (sélection au clic pour F, sans gizmo, sans surimpressions d'éditeur) sur le monde d'aperçu `EditorSpritePreviewComponent` ; la vue propre (cible de rendu, image, suivi de taille, zoom molette, boutons 100 % / Fit, ligne de statut) disparaît, le zoom et le cadrage sont ceux de la vue standard (F). Le sprite n'est recadré que lorsque l'objet `SpriteData` change (ouverture, rechargement), pas à chaque édition d'un champ. `SpriteAssetInspectorPanel` reçoit la source d'entrée de la fenêtre et relaie `UpdateInput` / `ReleaseInputIfOutside` / `DrawViewport` ; câblage dans `GameEditor.cs`. Les infos et champs du sprite restent dans son Inspector, inchangés.
- Note de validation (2026-12-11) : build sans erreur ; 979 tests filtrés (`Sprite|Viewport|Overlay|AssetPreview`) réussis. Capture d'automation sur `TileSets/octopus_0.sprite` (32x28, une collision rectangle 24x24 en (2,1), hotspot (13,14)), copiée de `Projects/RPGDemo` dans une copie de `OrientedSpriteSample` hors dépôt (scratchpad) : le sprite remplit la vue standard front 2D (zoom 1513 %), le rectangle vert de collision et la croix jaune du hotspot tombent aux bons pixels, cases « Collisions » et « Hotspot » cochées au-dessus de la vue, champs (rectangle de texture, origine, collisions) dans l'Inspector. Diagnostics `Sprite document state:` : mêmes lignes qu'avant sauf « Texture » et « Fit zoom », retirées avec la cible de rendu. Une capture directe sur `Projects/RPGDemo/RPGDemo.json` n'a pas abouti : l'éditeur ne s'y termine pas (aucune capture ni diagnostic après 240 s), y compris pour un `.texture` du même projet ; non analysé (voir le rapport). Non vérifié à la souris : pan et molette sur la vue du sprite (même panneau standard que `.texture`, `UpdateInput` câblé).

### ✅ T2.2 — Document `.texture` : sampler dans l'Inspector, image dans une vue pilotable

- Objectif : (D3) le sampler, Save et Reload passent dans l'Inspector ; l'image s'affiche sur un quad dans un `WorldViewportPanel` front 2D.
- Fichiers : `CasaEngine.Editor/Controls/TextureAssetDocumentPanel.cs`, `GameEditor.cs`, `EditorDocumentKind.cs`, `docs/editor/asset-documents.md`.
- Validation : build, tests, automation `--set-texture-sampler` (P6), smoke.
- Commit : `feat(editor): move the texture document sampler to the inspector`
- Note de validation (2026-12-11) : build de `CasaEngine.Editor` sans erreur ; aucun test existant ne couvre ce panneau. Capture d'automation sur `OrientedSpriteSample/Images/far.texture` avec `--set-texture-sampler address_u=Wrap` : image en quad dans la vue standard front 2D (fond gris du mode 2D, cadrée à l'ouverture), nom, fichier, Save/Reload, image et champs du sampler dans l'Inspector, rien dans la vue ; diagnostics `Automation texture edit: address_u=Wrap (read back from the saved file)` inchangés, fichier restauré octet pour octet. Aucun composant existant ne dessine une `Texture2D` brute dans un monde (`EditorSpritePreviewComponent` exige une `Texture` catalogué par `Sprite.Create`, ce qui exclut les images brutes de T2.3) : ajout de `EditorTexturePreviewComponent` (côté éditeur, comme `EditorSpritePreviewComponent`), qui appelle l'API runtime existante `SpriteRendererComponent.DrawSprite(Texture2D, ...)`, et de `TexturePreviewWorld` qui porte le monde ; aucune fonction runtime nouvelle. `ShowEditorOverlays = false` comme l'animation 2D (le surplus d'axes au coin de l'image gênait). Doc : `asset-documents.md`.

### ✅ T2.3 — Aperçus d'images, cube maps et polices bitmap

- Objectif : (D3) en-têtes dans l'Inspector, image (ou six faces à plat, ou pages) sur des quads dans un `WorldViewportPanel` front 2D.
- Fichiers : `CasaEngine.Editor/Controls/AssetPreviewPanel.cs`, `GameEditor.cs`, `EditorDocumentKind.cs`, `docs/editor/asset-documents.md`.
- Validation : build, tests, smoke sur un `png`, un `dds`, un `fnt`.
- Commit : `feat(editor): show image previews in a navigable view with an inspector`
- Note de validation (2026-12-11) : build sans erreur ; 182 tests filtrés (`AssetPreview|StaticModel|ContextualTool`) réussis. Captures d'automation (projet copié dans le scratchpad, `PixelUiSample`) : `pixel-block.png` (image en quad dans la vue front 2D, métadonnées dans l'Inspector), `pixel-block.fnt` (page en quad dans la vue, face/lignes/liste des pages et texte d'exemple dessiné avec la police dans l'Inspector), `sky.dds` (cube map synthétique 32x32 RGBA, six faces colorées côte à côte, trois par rangée, ordre des faces dans l'Inspector). `UsesStandardViewport` couvre Model, Image, CubeMap, BitmapFont et Binary carré (niveaux de gris, même chemin que l'image) ; Text, Binary non carré, Audio et CollisionMesh gardent leurs détails dans l'onglet (la vue du maillage de collision est une image rastérisée comme les autres mais, étant hors liste du brief et non un changement d'une ligne, elle reste inchangée). Réutilise `TexturePreviewWorld` de T2.2. Le binaire carré n'a pas été lancé en capture (même code que l'image). Doc : `asset-documents.md`.

### ✅ T2.4 — Tile map (annulée par D2)

- Annulée le 2026-12-11 (D2) : la tile map garde sa vue propre. Aucun commit.
- Objectif initial : remplacer la navigation propre de `TileMapEditorPanel` par la vue standard 2D, sans perdre la peinture de tuiles.
- Fichiers : `CasaEngine.Editor/Controls/TileMapEditorPanel.cs`, `GameEditor.cs`.
- Validation : build, tests, smoke (peinture, pan, zoom).
- Commit : `refactor(editor): use the standard 2D viewport in the tile map editor`

---

## Phase 3 — Audio (D4)

### ✅ T3.1 — Document `.sound` : paramètres dans l'Inspector

- Objectif : (D4) les paramètres du son passent dans l'Inspector contextuel ; le document garde la forme d'onde et Play/Stop.
- Fichiers : `CasaEngine.Editor/Controls/SoundAssetInspectorPanel.cs`, `GameEditor.cs`, `EditorDocumentKind.cs`, `CasaEngine.Tests/Editor/SoundAssetInspectorPanelTests.cs`.
- Validation : build, tests (`SoundAssetInspectorPanelTests`), smoke.
- Commit : `refactor(editor): move sound parameters to the inspector`
- Note de validation (2026-12-11) : build sans erreur ; `SoundAssetInspectorPanelTests` + `AssetSelectorTests` : 64 réussis. Capture d'automation sur `CutsceneAudioLifetimeSample/Audio/drone.sound` : onglet avec Play/Stop, bande de forme d'onde et ligne « 1.00 s, 22050 Hz, mono » ; Inspector avec nom, fichier, statut, Save/Reload et les paramètres (Audio file, variations, volume, pitch, priorité, groupe, loop, streaming, bus…). `EditorDocumentKind.Sound` ajouté. Tests mis à jour là où ils supposaient l'ancienne disposition : `Open` et quelques tests construisent désormais le contenu de l'onglet et celui de l'Inspector sous un même parent (`SoundAssetInspectorPanelTests.CreateTabAndInspector`, aussi utilisé par `AssetSelectorTests`), et `TheRows_KeepTheirOrder_AndTheHelpLinesAreThere` n'attend plus la ligne « Waveform » parmi les lignes de l'Inspector ; aucune autre assertion changée. Ligne « Waveform » déplacée de l'Inspector vers l'onglet, `CreateWaveformRow` supprimée. Doc : `docs/engine/audio-system.md`.

### ✅ T3.3 — Un seul son d'écoute dans l'éditeur

- Objectif : (D12) un lecteur d'écoute unique, porté par `HostedEditorGameAdapter`, joue toutes les écoutes de l'éditeur sur le bus Editor ; lancer une écoute arrête la précédente et prévient l'onglet qui la jouait.
- Fichiers : `CasaEngine.Editor/Runtime/EditorAudioPreviewPlayer.cs` (nouveau), `HostedEditorGameAdapter.cs`, `SoundAssetInspectorPanel.cs`, `AssetPreviewPanel.cs`, tests `CasaEngine.Tests/Editor/EditorAudioPreviewPlayerTests.cs`.
- Hors tâche : le comportement au lancement et à l'arrêt du Play ne change pas (le bus Editor y est épargné exprès, `EditorPlaySessionController`).
- Validation : build, tests (`EditorAudioPreviewPlayer`, `SoundAssetInspectorPanel`).
- Commit : `feat(editor): play a single audio preview at a time`
- Note de validation (2026-12-11) : build de l'éditeur sans erreur ; tests `SoundAssetInspectorPanel|AssetSelector|AssetPreview` : 135 réussis, dont le nouveau `APreview_StopsThePreviewOfAnotherTab_AndOnlyItsOwnerStopsIt`. L'onglet remplacé affiche « Stopped: another preview started. ». Doc : `docs/engine/audio-system.md`.

### ✅ T3.2 — Forme d'onde des `wav` et `ogg`

- Objectif : (D11) l'aperçu d'un `wav` ou d'un `ogg` montre Play/Stop et la forme d'onde du `.sound` ; format, fréquence, canaux et durée dans l'Inspector.
- Fichiers : `CasaEngine.Editor/Controls/AssetPreviewPanel.cs`, `CasaEngine.Editor/Controls/WaveformEnvelopeSource.cs` (sorti de `SoundAssetInspectorPanel`), `docs/editor/asset-documents.md`, ADR-0300 (exception audio).
- Validation : build, tests, capture d'automation sur un `wav`.
- Commit : `feat(editor): draw the waveform of wav and ogg previews`
- Note de validation (2026-12-11) : build de l'éditeur sans erreur ; tests `SoundAssetInspectorPanel|AssetSelector|AssetPreview` réussis. Capture d'automation sur `CutsceneAudioLifetimeSample/Audio/theme.wav` : Play/Stop, forme d'onde et « 1.81 s, 22050 Hz, mono » dans l'onglet ; nom, taille, format, fréquence, canaux, bits et durée dans l'Inspector. Pas de test unitaire : `AssetPreviewPanel` exige un `GraphicsDevice`, absent du banc MGUI sans GPU. `WaveformEnvelopeSource` sorti de `SoundAssetInspectorPanel` vers son propre fichier, `DescribeWaveform` rendu interne pour être partagé.
- Recette de l'auteur (2026-12-11) : écoutes des `wav` et `.sound`, un seul son à la fois et son de l'aperçu des cutscenes (bouton « Sound: on », vitesse x1) jugés corrects (« c'est ok pour les sons », puis « recette OK »).

---

## Phase 4 — Clôture

### ✅ T4.1 — Nettoyage et documentation

- Objectif : retirer ce qui n'a plus d'appelant après les migrations (vues propres des `*PreviewViewport` ; pour le matériau, la chaîne morte `MaterialAssetInspectorPanel.CreatePreviewContent` → `MaterialPreviewViewport.CreateContent` et la cible de rendu, l'image et le suivi de taille qu'elle seule utilise, en gardant le monde d'aperçu, `SetMaterialAsset`, `RefreshMaterialAsset` et l'instantané d'automation ; relire `RefreshAfterDraw` et `Dispose` avant de supprimer ; placement confirmé par l'auteur le 2026-12-11), mettre à jour `docs/editor/asset-documents.md` et `viewport-camera-controls.md` (liste des vues qui utilisent les contrôles), passer l'ADR en `Accepted` si l'auteur le décide.
- Fichiers : fichiers de vue concernés, `docs/editor/*.md`, `docs/decisions/0300-*.md`.
- Validation : build, tests, `bash Tools/check-docs.sh --strict`.
- Commit : `chore(editor): remove the private preview views replaced by the standard viewport`
- Recette de l'auteur (2026-12-11) : éditeur de la branche lancé sur le projet FF7 et les samples ; aperçus, caméra, Inspector, état modifié, Save et question à la fermeture jugés corrects (« Pour le reste c'est OK »). T1.3 reste 🧪 : aucun `.skeletonAnim` réel disponible.
- Note de validation (2026-12-11) : build de `CasaEngine.Editor.MonoGame.sln` sans erreur ; suite complète `CasaEngine.Tests` : 11181 réussis avant l'ajout de `AssetDocumentHistoryContextTests` (3 cas : `Texture`, `StaticModel`, et `Sound` qui reste vide), 4 réussis ensuite dans le filtre historique. Supprimé : vues propres (cible de rendu, image, suivi de taille, hôte MGUI, caméra privée, zoom) de `MaterialPreviewViewport` (chaîne `MaterialAssetInspectorPanel.CreatePreviewContent` → `CreateContent` comprise), `ModelPreviewViewport` (constructeur réduit à `HostedEditorGameAdapter`), `AnimationClipPreviewPanel` et `ParticlePreviewViewport` (constructeur sans `GraphicsDevice`) ; tous les `RefreshAfterDraw` / `RefreshPreviewAfterDraw` et la phase `InspectorPreviews.RefreshAfterDraw` de `GameEditor.cs`. `SpritePreviewViewport` n'avait plus de vue propre depuis T2.1. Gardés : monde d'aperçu, `SetMaterialAsset`, `RefreshMaterialAsset`, instantanés d'automation. Écart : l'instantané d'automation du matériau perd les lignes `Texture`, `View mode`, `Environment override active`, `Preview background mode`, `Physics debug world/bodies` (elles dépendaient de la vue supprimée ; `View world`, `Shape`, `Status` restent). Laissé : la mécanique Cube/Plane de `PreviewPrimitiveKind` (inatteignable hors sphère) et un champ `_window` inutilisé dans `MaterialPreviewViewport`, hors périmètre. Historique : `EditorHistoryContextKind.Texture` et `StaticModel` existaient, `FromDocument` les associe désormais à `EditorDocumentKind.Texture` / `StaticModel` ; il n'existe pas de valeur pour `Sound`, rien n'a été créé (son état modifié reste celui de son panneau). **Reste à tester (🧪)** : la vérification interactive de l'astérisque du titre, de Fichier > Enregistrer et de la question à la fermeture pour `.staticModel`, `.texture`, `.sound` (le code de ces chemins n'a pas changé, ils passent par `_editorDirtyState` et les `Create…SavableDocument`). Captures d'automation après nettoyage : `box.material` (sphère orange), `box.staticModel` (cube), `Sparks.particle` (effet, barre Play/Pause/Stop/Restart), `first.cutscene` (non touchée) ; le sprite a été vu en T2.1. Docs : `asset-documents.md` (section `.sprite`, Limites), `viewport-camera-controls.md` (liste des vues), `editor-workspace-layouts.md` (tableau des panels contextuels). ADR-0300 reste `Proposed`.
- ADR-0300 passée en `Accepted` le 2026-12-11 à la demande de l'auteur, après sa recette.

---

## Questions à l'auteur (répondues le 2026-12-11, voir D2 à D8)

| Réf | Question | Tâche concernée |
|---|---|---|
| Q1 | Sprite (2D) : passer à la vue standard en mode front 2D, comme l'animation 2D ? Aujourd'hui on ne peut que zoomer à la molette. | T2.1 |
| Q2 | Tile map : sa vue 2D a déjà pan et zoom, et sert à peindre des tuiles ; la garder telle quelle, ou la migrer vers la vue standard 2D ? | T2.4 |
| Q3 | Écran d'UI (`.screen`) : c'est un designer 2D de mise en page, déjà avec Inspector et Hierarchy ; l'exclure de la règle ? | T0.1 |
| Q4 | Images et `.texture` : vue 2D pilotable (pan, zoom) avec en-têtes ou sampler dans l'Inspector ? Par un quad dans la vue standard front 2D, ou une vue image 2D plus simple ? Ou exclure les images de la règle ? | T2.2, T2.3 |
| Q5 | Audio (`.sound`, `wav`, `ogg`, `.audioMixer`) : rien à montrer en 3D. Garder ces documents tels quels, ou seulement déplacer les paramètres du `.sound` dans l'Inspector ? | T3.1 |
| Q6 | Texte et binaire : les laisser en aperçu en lecture seule hors de la règle ? (proposition : oui) | T0.1 |
| Q7 | Formats moteur qui ne s'ouvrent pas (`.model`, `.skeleton`, `.environment`…) : hors périmètre de ce chantier, la règle s'appliquant quand ils recevront un document ? (proposition : oui) | T0.1 |
| Q8 | Un `.glb` reste en lecture seule : l'Inspector en champs non éditables vous convient-il (P2) ? | T1.1 |
| Q9 | Cube map `dds` : six faces à plat en 2D, ou une sphère / skybox dans la vue 3D ? | T2.3 |

## Phase 5 — Fin du chantier (demande de l'auteur du 2026-12-11)

### ✅ T5.1 — Sample avec un vrai `.skeletonAnim`

- Objectif : donner à T1.3 un personnage animé réel : projet `Projects/SkinnedAnimationSample` avec `Soldier.glb` (copie de `CasaEngine.Demos/Content/SkinnedMesh/Soldier.glb`, clips `Idle`, `Run`, `TPose`, `Walk`) importé par `EditorAssetImportService.ImportFile`.
- Fichiers : `Projects/SkinnedAnimationSample/` (projet, `AssetInfos.json`, `DefaultWorld.world` avec une entité `Soldier`, `Models/`, `README.md`).
- Validation : capture d'automation du monde et d'un `.skeletonAnim`.
- Commit : `feat(samples): add a skinned animation sample for the clip document`
- Note de validation (2026-12-11) : import par un test jetable non commité (`ImportFile` puis `EditorAssetCatalogService.Save`) : `Soldier.skeleton`, `Soldier.model`, quatre `Soldier_<clip>.skeletonAnim`, catalogue à jour. Le monde contient une entité `Soldier` (`SkinnedMeshComponent`) : l'automation bloque sur un monde vide. Capture du monde : soldat en pose de liaison, sélectionné, composant Skinned Mesh dans l'Inspector. Le lanceur n'a pas été essayé : le sample n'a ni caméra ni écran, il sert à l'éditeur.

### ✅ T5.2 — Restes différés

- Objectif : retirer le champ `_window` inutilisé de `MaterialPreviewViewport` ; statuer sur A1 (vérificateur) et O1.
- Fichiers : `MaterialPreviewViewport.cs`, `MaterialAssetInspectorPanel.cs`, ce plan.
- Validation : build, tests.
- Commit : `refactor(editor): drop the unused window of the material preview`
- Note de validation (2026-12-11) : champ `_window`, paramètre du constructeur et `using MGUI` inutilisés retirés de `MaterialPreviewViewport` ; build de `CasaEngine.Editor` sans erreur.
- A1 (vérificateur, P4 : si la nouvelle écoute ne démarre pas, l'ancienne est quand même arrêtée) : **rejeté**. Play est une demande explicite de l'auteur ; arrêter avant de lancer est nécessaire au flux (une seule piste de musique) ; l'onglet arrêté affiche « Stopped: another preview started. », ce qui reste vrai du point de vue de l'utilisateur qui vient de cliquer.
- Vérification finale (2026-12-11) : build de `CasaEngine.Editor.MonoGame.sln` sans erreur (410 avertissements) ; suite complète `CasaEngine.Tests` : 11186 réussis ; `check-docs.sh --strict` : 0 violation. Vérificateur indépendant sur `main..cb349b1d0` : CONFIRMED (lecture en mode Clip et Blend, échelle 1 et cadrage, `--animation-clip-blend`, sample, matériau, doc ; F vérifié dans le code seulement). Avis traités : P3 introduit, Apply Root Motion déplaçait encore le personnage au dixième (facteur 0,1 de l'ancienne échelle) : multiplié désormais par l'échelle du composant. Différés : P3 la ligne de métriques se reconstruit presque à chaque image pendant la lecture (chaîne de l'éditeur, reconstruite quand le centième affiché change, conception de T1.3) ; P4 préexistant, le dernier événement ne bouge pas en lecture par graphe (`AnimationController.Update` ne lève pas les signaux du graphe) ; P4 spéculatif, `_playingGraphRoot` périmé si le composant reconstruit son runtime hors `LoadAsset`.
- O1 : **clos, hors chantier**. Le « Panel unavailable » d'un onglet de document restauré par une disposition vaut pour tous les documents dynamiques (ADR-0120, `editor-workspace-layouts.md`), il n'a pas été introduit ici ; le corriger (rouvrir les documents d'une disposition restaurée) est une fonction à part.
- Laissés tels quels, notés en T4.1 : lignes perdues de l'instantané d'automation du matériau, mécanique Cube/Plane inatteignable de `PreviewPrimitiveKind`, pas de contexte d'historique pour `.sound` (son état modifié reste celui de son panneau).

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | **Clos le 2026-12-11 (T5.2), hors chantier.** Une disposition de dock sauvegardée avec un onglet d'aperçu le restaure en « Panel unavailable » (`asset-documents.md`) ; la migration ne doit pas changer ce comportement sans demande. | T1.1 à T3.1 |
| O2 | **Résolu le 2026-12-11 (T4.1).** `EditorDocumentKind` n'est pas persisté : `rg DocumentKind` ne le trouve que dans des dictionnaires en mémoire (`ContextualDockPanelHost`, `ContextualToolPanelRegistry`), `EditorDocumentContext` et `EditorHistoryContext`, aucun fichier de disposition ni de préférences ; les valeurs ajoutées en fin d'énumération sont sans risque. | T1.1 |
| O3 | **Résolu le 2026-12-11 (D10, option (a)).** Sprite (T2.1) : la vue standard ne peut pas reprendre la surimpression des volumes de collision et du hotspot sans nouveauté dans `WorldViewportPanel`. Choisir : (a) exposer l'état de la caméra front 2D (échelle en pixels par unité, cible) et un point d'accroche de surimpression MGUI sur la vue standard, puis reprendre `EditorSpriteOverlayRenderer` (recommandé : petit, et réutilisable par l'animation 2D) ; (b) abandonner l'affichage des collisions et du hotspot dans la vue du sprite ; (c) garder la vue propre du sprite. | T2.1 |

## Hors périmètre

- Nouvelles fonctions d'édition (gizmo sur un mesh de `.staticModel`, édition de clip).
- Vignettes du content browser.
- Formats moteur sans document (Q7).
- Tout changement de format d'asset.
