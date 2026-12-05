# Plan agent IA — Passe plein écran avec historique

Plan d'exécution d'un besoin d'un jeu reconstruit sur le moteur : un effet de transition plein écran qui redessine l'image précédente de l'écran sur elle-même, tournée et agrandie, mélangée. Dans un moteur moderne, ce type d'effet est un **post-traitement plein écran écrit en shader, avec un tampon d'historique** (Unreal : matériau de post-process ; Unity : Renderer Feature ; Godot : shader qui lit l'écran). C'est la forme retenue par l'auteur le 2026-12-05.
Les décisions D1 → D3 ci-dessous ont été arbitrées avec l'auteur le 2026-12-05 : **ce plan les applique, il ne les rediscute pas**. Les points P1 → P6 sont des propositions de l'agent, **à valider avant toute exécution**.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Le moteur sait appliquer, à la fin du rendu d'une vue, **un effet plein écran fourni par le jeu** (un `Effect` compilé, asset du projet), qui lit l'image de la vue et **sa propre sortie précédente** (historique en ping-pong), et dont le résultat est l'image affichée. Le jeu choisit l'effet, pose ses paramètres et dit à quels tours l'effet avance. Le moteur fait tout le rendu et ne sait rien de l'effet.

Ce que le moteur ne livre pas : un effet de jeu particulier. La démo de preuve a son propre petit shader.

## Besoin (fourni par le projet parent, sans code)

- À chaque pas, l'image précédente est redessinée sur elle-même, transformée par une similitude (rotation et échelle uniforme autour du centre, translation), et mélangée à elle-même : moyenne (`0,5 × précédent + 0,5 × transformé`) la plupart du temps, ou `précédent + 0,25 × transformé` une fois sur cinq ; un multiplicateur de couleur descend vers 0 en fin d'effet.
- Le premier pas part de l'image affichée à cet instant.
- Un pas toutes les 2 VSync de la machine d'origine : le jeu cadence lui-même.

## État vérifié du dépôt (2026-12-05)

- `main` = `origin/main` = `489c5b94` (`git log --oneline -1 origin/main`), le commit épinglé par le projet parent. Branche `feature/screen-feedback-pass` créée depuis `main`.
- Arbre de travail : deux dossiers non suivis préexistants, `Projects/PixelUiSample/.casaeditor/` et `Projects/SpriteCutsceneSample/.casaeditor/`. Ne pas les indexer.
- **Post-traitements existants**, tous intégrés au moteur, aucun fourni par le jeu : `CasaEngine/Framework/Rendering/PostProcess/BloomRenderer.cs`, `FxaaRenderer.cs`, `SsaoRenderer.cs`, `SceneDepthPrepass.cs`. FXAA dessine en une passe `SpriteBatch` avec son effet, la source en texture (`FxaaRenderer.cs:32-46`). Leurs effets viennent de `BuiltInShaderCatalog` (`RenderPipeline.cs:198-219, 304-312`).
- **Effet comme asset** : `EffectLoader` charge un `.mgfxc` en `Effect` (`CasaEngine/Framework/Assets/Loaders/EffectLoader.cs:7-15`), enregistré pour `typeof(Effect)` (`CasaEngine/Framework/Assets/AssetLoaderRegistry.cs:34`). Un asset se prend par `AssetContentManager.Acquire<T>(Guid)` (`AssetContentManager.cs:67`). La compilation `.fx` → `.mgfxc` hors ligne existe dans `CasaEngine.Shaders/ShaderCompiler.cs` (outil d'édition). Aucun chemin actuel ne fait dessiner au moteur un effet fourni par le jeu sur tout l'écran.
- **Fin du rendu d'une vue** (`CasaEngine/Framework/Rendering/RenderPipeline.cs`) : `FrameCapturePlanner.Plan` décide si la vue passe par la cible de scène (`:402-412`, règle dans `FrozenFrames/FrameCapturePlanner.cs:8-39`) ; la vue est dessinée par `RenderHdrView` en HDR (`:558`) ou `pipeline.RenderView` (`:562`), interface et surcouches comprises (`DefaultUICompositionService.cs:13-22` ; en HDR, tonemap, rendus post-tonemap et interface écrivent dans la cible de scène, `:1087-1102`, `ColorPipelinePlanner.cs:63-67`) ; si la cible de scène est utilisée, elle est copiée une fois vers le back buffer par un `SpriteBatch` opaque (`:567-586`). Sans cible de scène, la vue est dessinée directement dans le back buffer : un effet de fin de rendu exige donc de forcer la cible de scène, comme la retenue d'ADR-0086 le fait, sous ses conditions d'éligibilité (`FrameCapturePlanner.cs:17-22` : vue cible, `ClearColorBuffer`, cible initiale = back buffer, surface = back buffer, rectangle non vide). Forcer la cible de scène hors de ces conditions effacerait une vue qui n'efface pas sa couleur (`RenderPipeline.cs:504-509`) et prendrait un chemin jamais exercé pour une surface render target (`:445-453`).
- **Image figée** (ADR-0086) : `FrozenFrameService` garde l'image du tour précédent, interface et voiles compris. Quand la retenue est active, la vue est dessinée dans la cible retenue (`RenderPipeline.cs:448-450` en Legacy, `:1182-1184` en HDR), copiée vers le back buffer (`:584`) puis marquée valide (`:593-595`). La retenue peut être active en même temps que la passe : P2 fixe la règle.
- Les cibles du pool sont en `PreserveContents` (`RenderTargetPool.cs:76-84`).
- Dernier ADR : 0283 ; le prochain numéro est 0284.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Architecture moderne : un post-traitement plein écran écrit en shader, avec un tampon d'historique en ping-pong, pas une grille de quads ni des modes de mélange PSX câblés dans les états du GPU. Le mélange se calcule dans le shader. (Auteur, 2026-12-05.) |
| D2 | L'effet de jeu est un asset du projet ; le moteur ne connaît que la passe générique. (Auteur, 2026-12-05, « effet plein écran avec historique » générique.) |
| D3 | Rendu net : pas de reproduction des coutures de la grille d'origine. (Auteur, 2026-12-05.) |

## Points à valider par l'auteur (avant exécution)

| Réf | Proposition de l'agent |
|---|---|
| P1 | **API** : `ScreenFeedbackService` (sans type GPU sauf l'`Effect` reçu), tenu par un composant de jeu comme `FrozenFrameComponent` : `Start(Effect effect, ScreenFeedbackOptions options)`, `Step()`, `Stop()`, `IsActive`. Le jeu pose lui-même les paramètres propres à son effet sur l'`Effect` (API MonoGame standard, sans allocation). |
| P2 | **Point d'insertion et éligibilité** : à la fin du rendu de la vue cible (la vue cible au sens d'ADR-0086), **après l'interface, les surcouches et le voile**, sur l'image finale de la vue, après `RenderHdrView` ou `RenderView` et avant la copie vers le back buffer. La nouvelle entrée du planificateur force la cible de scène **seulement sous les conditions de la retenue** : vue cible, `ClearColorBuffer`, cible initiale = back buffer, surface = back buffer, rectangle non vide. Si la passe est active et la vue cible non éligible : décision « rien », pas de cible forcée, un seul avertissement par `Start`, l'image vivante est affichée. **Règle unique de sortie** : après la passe (tour « appliquer ») ou à un tour « afficher », la dernière sortie est recopiée dans la cible où la vue a été dessinée (cible de scène, ou cible retenue si la retenue est active). La copie vers le back buffer et la retenue restent inchangées : l'image retenue, donc une capture d'ADR-0086, est toujours l'image affichée. |
| P3 | **Entrées standard** posées par le moteur sur l'effet, si l'effet les déclare : `SceneTexture` (l'image finale de la vue à ce tour), `HistoryTexture` (la sortie du pas précédent), `HistoryValid` (faux au premier pas), `ViewSize` et `TexelSize`. L'effet écrit une couleur opaque ; le moteur dessine un triangle ou un quad plein écran, mélange `Opaque`, sans profondeur, sans ciseaux hérités, et restaure les états GPU. L'échantillonneur est celui que l'effet déclare (rendu net : linéaire permis, D3). |
| P4 | **Historique** : deux cibles à la taille de la vue, couleur `Color` (l'image finale, après tonemapping), prises dans `RenderTargetPool` et rendues à `Stop` ou au changement de taille. Au premier pas, l'historique est vide et `HistoryValid` est faux : l'effet part de `SceneTexture`. Un changement de taille pendant l'effet repart d'un historique vide. |
| P5 | **Cadence** : la passe ne s'exécute qu'aux tours où le jeu a appelé `Step()` (drapeau consommé par le pipeline). Aux autres tours, le moteur affiche la dernière sortie telle quelle, sans réappliquer l'effet : l'écran ne recule pas et l'effet n'avance pas deux fois. `Stop()` rend l'image vivante de la vue au tour suivant. |
| P6 | **Coût nul inactive** : sans passe active, le chemin de rendu est celui d'avant. Référence : l'empreinte du back buffer de la scène de démo (sans appel à la passe), prise au commit de base `489c5b94` dans un worktree jetable, puis comparée à la même scène sur la branche (T2.1). |

## Règles d'exécution pour l'agent

- **Branche dédiée `feature/screen-feedback-pass`**, créée depuis `main`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build obligatoire** (`dotnet build CasaEngine.MonoGame.sln`, et `CasaEngine.Editor.MonoGame.sln` quand du contenu ou un shader change) avant ✅ ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, commits, docs de `docs/` et ADR en anglais.
- **Nommage** : aucun nom de jeu, de décompilation ou de projet parent dans un fichier, un commit, un ADR ou ce plan.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; rien de propre à un jeu dans le moteur.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, pas de nouvel avertissement.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous verts, nouveaux tests compris.
- Démo « Screen feedback demo » (T2.1) : le back buffer lu en processus est comparé à une prédiction exacte, sur plusieurs pas et des tours sans pas, en pipeline `Legacy` et en pipeline HDR.
- Sans passe active, back buffer identique octet pour octet à celui d'avant le chantier.

---

## Phase 1 — Le moteur

### ✅ T1.1 — ADR

- Objectif : ADR-0284 (`Proposed`) qui fixe D1 à D3 et P1 à P6 tels que validés.
- Fichiers : `docs/decisions/0284-<titre>.md`, `docs/decisions/README.md`.
- Validation : relecture ; l'index liste l'ADR ; `bash Tools/check-docs.sh --strict`.
- Commit : `docs(adr): add a full-screen pass with history driven by the game`
- Note de validation (2026-12-05) : ADR-0284 écrite (`Proposed`), indexée ; décisions D1 à D3 et P1 à P6 approuvées par l'auteur le 2026-12-05 ; O2 tranché : l'image comprend l'interface et le voile (P2). `bash Tools/check-docs.sh --strict` : 0 violation.

### ✅ T1.2 — Service et décisions pures

- Objectif : `ScreenFeedbackService` et `ScreenFeedbackOptions` (P1), le drapeau de pas (P5), l'entrée du planificateur qui force la cible de scène (P2), et une fonction pure qui décide, par tour, « appliquer l'effet », « afficher la dernière sortie » ou « rien » (inactif, vue non cible, taille changée → historique vide).
- Fichiers : `CasaEngine/Framework/Rendering/ScreenFeedback/*.cs` (nouveaux), `CasaEngine/Framework/Rendering/FrozenFrames/FrameCaptureInputs.cs` et `FrameCapturePlanner.cs` (nouvelle entrée), le composant hôte, tests dans `CasaEngine.Tests/`.
- Validation : build ; tests :
  - `Start` avec un effet nul refusé ; `Step` sans `Start` sans effet ; `Stop` remet tout à zéro ;
  - un `Step` donne un seul tour « appliquer », puis « afficher la dernière sortie » ; deux `Step` dans le même tour comptent pour un ;
  - premier pas : historique invalide ; pas suivant : valide ; changement de taille : invalide de nouveau ;
  - le planificateur force la cible de scène seulement pour la vue cible éligible, passe active ; pour chaque condition d'éligibilité fausse à son tour (vue non cible, `ClearColorBuffer` faux, cible initiale non nulle, surface non back buffer, rectangle vide) : pas de cible forcée et décision « rien », un seul avertissement par `Start` ;
  - retenue active et passe active : la décision demande la recopie de la sortie dans la cible retenue (P2) ;
  - les 16 combinaisons de `WithoutRetention_TheOldRuleHolds` (`FrameCapturePlannerTests.cs:25-55`) et les autres tests du planificateur restent verts sans passe active.
- Commit : `feat(rendering): add the screen feedback service and its per-frame decision`
- Note de validation (2026-12-05) : `dotnet build CasaEngine.MonoGame.sln` : 0 erreur, aucun avertissement dans les fichiers touchés. `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 10884 réussis, 0 échec (un premier passage a donné 2 échecs dans `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` et `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, tests d'allocation de la physique sans rapport avec ce travail, intermittents : un relancé seul passe ou échoue d'un passage à l'autre ; le passage complet suivant est vert). Nouveaux tests : `ScreenFeedbackServiceTests` (20) et 9 cas (5 méthodes) dans `FrameCapturePlannerTests` (les 16 combinaisons de `WithoutRetention_TheOldRuleHolds` et les autres tests du planificateur restent verts, `FrameCaptureInputs` et `FrameCapturePlan` gagnent un champ à valeur par défaut). Écarts et précisions : (1) `ScreenFeedbackOptions` n'a aucun réglage (le plan n'en nomme aucun) ; (2) l'avertissement « vue non éligible » ne se donne que pour la vue cible, jamais pour une autre vue, qui n'est pas concernée par la passe ; (3) le côté lu par le pipeline est `ScreenFeedbackPass` (interne, vue cible), tenu par `ScreenFeedbackComponent` ; le branchement dans `RenderPipeline` est fait en T1.3.

### ✅ T1.3 — La passe dans le pipeline

- Objectif : dans `RenderPipeline.Render`, après `RenderHdrView` ou `pipeline.RenderView` et avant la copie vers le back buffer : au tour « appliquer », dessiner l'effet du jeu, de la cible où la vue a été dessinée (`SceneTexture`) et de l'historique, vers l'autre cible d'historique, puis échanger ; au tour « afficher », ne rien redessiner ; dans les deux cas, recopier la dernière sortie dans la cible où la vue a été dessinée (règle unique de P2). La copie vers le back buffer et la retenue restent celles d'avant. Entrées standard (P3), cibles (P4), états restaurés.
- Fichiers : `CasaEngine/Framework/Rendering/RenderPipeline.cs`, `CasaEngine/Framework/Rendering/ScreenFeedback/*.cs`.
- Validation : build ; tests de la liaison des paramètres standard (un effet qui ne déclare pas un paramètre ne fait pas d'erreur), de la prise et du rendu des cibles au pool (`Stop`, changement de taille) ; relecture de la restauration des états GPU (cible, mélange, profondeur, rasterizer, échantillonneurs, ciseaux, viewport).
- Commit : `feat(rendering): run the game's full-screen effect with a history`
- Note de validation (2026-12-05) : `dotnet build CasaEngine.MonoGame.sln` : 0 erreur, aucun avertissement dans les fichiers touchés ; `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur (aucun contenu ni shader du moteur modifié). `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 10897 réussis, 0 échec, 0 ignoré (10884 avant la tâche, 13 nouveaux tests GPU, exécutés sur un vrai périphérique). `ScreenFeedbackPassGpuTests` (7, shaders jetables compilés pour OpenGL) : liaison des entrées standard quand l'effet les déclare (`SceneTexture`, `HistoryTexture`, `HistoryValid` en float et en bool, `ViewSize`, `TexelSize`) ; un effet qui n'en déclare aucune n'est pas une erreur et est dessiné ; l'effet lit l'historique (premier pas : image de la vue ; pas suivant : moyenne ; tour sans pas : dernière sortie recopiée dans la cible de la vue, l'effet ne se rejoue pas ; le pas suivant repart de la dernière sortie) ; cibles prises au pool (2 créées, ping-pong sans création, rendues à `ReleaseTargets`, reprises sans création) ; changement de taille (cibles rendues, historique invalide) ; états du GPU remis (blend, profondeur, rasterizer, échantillonneurs 0 et 1). `ScreenFeedbackPipelineGpuTests` (6 cas) : `RenderPipeline.Render` sur une vue du back buffer, en Legacy et en HDR, avec et sans retenue : la passe n'agit qu'aux tours à pas, le back buffer lu est la dernière sortie aux tours sans pas, la cible retenue contient l'image affichée (règle unique de P2), `Stop` rend l'image vivante et les cibles ; une vue qui ne vide pas sa couleur n'est pas prise (pas de cible, pas consommé) ; sans passe, l'image est la vive. Restauration des états relue : `ScreenFeedbackPass.Run` remet blend, profondeur, rasterizer et échantillonneurs 0 et 1 ; la cible et le viewport sont ceux de la cible de la vue, que le pipeline rebinde ensuite comme avant ; pas de ciseaux (le rasterizer `CullNone` les désactive, le rectangle n'est pas touché). Précisions : (1) le dessin passe par `SpriteBatch.Begin(..., effect)` comme FXAA : l'effet du jeu est un effet à pixel shader seul, la texture de la vue en échantillonneur 0 ; (2) `HistoryValid` accepte un `bool`, un `int` ou un `float` ; (3) quand l'historique est invalide, `HistoryTexture` reçoit l'image de la vue (jamais un contenu non écrit) ; (4) les cibles d'historique sont rendues au pool sans le balayage `HdrTargetEviction` (leur clé `Color`, sans profondeur, est celle de FXAA) ; (5) la comparaison exacte en octets, les mutants et l'empreinte sans passe relèvent de T2.1.

## Phase 2 — Preuve et documentation

### ✅ T2.1 — Démo à prédiction exacte

- Objectif : une démo avec son petit shader de preuve (une similitude fixe en échantillonnage au point, et un mélange `0,5 × historique + 0,5 × transformé`). Sa scène contient un élément d'interface de couleur connue et non uniforme (dessiné par la composition de l'interface). Elle lance la passe, fait plusieurs pas avec **au moins un tour sans pas entre deux pas**, demande une capture d'image figée pendant la passe (retenue active), puis `Stop`. Elle tourne en pipeline `Legacy` puis en pipeline HDR.
- Fichiers : `CasaEngine.Demos/Demos/ScreenFeedbackDemo.cs`, son shader dans le contenu des démos, `CasaEngine.Demos/DemosGame.cs`.
- **Source de la prédiction** : le back buffer relu en processus au tour qui précède chaque pas (dans chaque pipeline), jamais les couleurs posées, que le tonemap HDR transforme. Chaque pas est prédit à partir de la relecture du tour d'avant, par la même règle que le shader de preuve (texel arrondi vers le bas, lu au centre).
- **Arrondi** : un mélange 0,5/0,5 dont la somme des deux octets est impaire tombe sur un demi ; ces pixels « à égalité » sont comparés à ±1, comptés à part ; tous les autres pixels sont comparés exactement.
- Validation : la démo passe, en `Legacy` et en HDR :
  - premier pas : sortie = effet appliqué à l'image de la vue relue (historique invalide) ;
  - tour sans pas : back buffer égal à la sortie du pas précédent ; pas suivant : l'effet avance d'un seul pas ;
  - capture pendant la passe : l'image capturée est égale au back buffer du tour précédent (l'image affichée) ;
  - après `Stop` : l'image vivante de la vue revient au tour suivant ;
  - **sans passe** : l'empreinte du back buffer de la même scène est identique à l'empreinte de référence prise au commit `489c5b94` dans un worktree jetable (P6), en `Legacy` et en HDR ; l'empreinte de référence est écrite dans la note ;
  - la note donne, pour chaque pipeline, le nombre de pixels écartés pour la géométrie (coordonnée source à moins de 1/64 de texel d'un entier), le nombre de pixels à égalité, et 0 écart sur tous les autres.
  Mutants tués, décrits dans la note : « effet réappliqué au tour sans pas », « historique non échangé », « `HistoryValid` toujours vrai », « passe dessinée avant l'interface » (tué par les pixels de l'élément d'interface), « sortie non recopiée dans la cible retenue » (tué par la capture).
- Commit : `test(demos): prove the screen feedback pass by an exact prediction`
- Note de validation (2026-12-05) : `dotnet build CasaEngine.MonoGame.sln` : 0 erreur, aucun avertissement dans les fichiers touchés ; `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur. `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 10898 réussis, 0 échec, 0 ignoré. `bash Tools/check-docs.sh --strict` : 0 violation (6 min 30 s sur cette machine). **Démo** `Screen feedback demo` (`CasaEngine.Demos/Demos/ScreenFeedbackDemo.cs`, scène `FrozenFrameScene` palette A, élément d'interface `ScreenFeedbackMarkerScreen` de quatre bandes de couleurs différentes, shader de preuve `CasaEngine.Demos/Content/Shaders/ScreenFeedbackProof.fx` construit par le `Content.mgcb` des démos comme les shaders du moteur) : fenêtre 640x480, résolution virtuelle 320x240, vue = tout le back buffer ; script de 27 tours (9 à 26 lus : `GetBackBufferData` en processus) : tour 9 sans passe et sans retenue (empreinte A), 10 retenue, 11 sans passe (empreinte B), 12 `Start`+`Step` (pas 1, historique vide), 13 tenu, 14 et 15 pas, 16 et 17 tenus, 18 pas, 19 tenu, 20 capture demandée et affichée (passe active), 21 `Stop` (l'image figée est affichée), 22 `Release` (image vivante), 23 `Start`+`Step`, 24 `Stop`, 25 retenue coupée, 26 relecture. Commandes (depuis `CasaEngine.Demos`, dossier de travail obligatoire) : `CASAENGINE_START_DEMO="Screen feedback demo" CASAENGINE_DEMO_COLOR_PIPELINE=<Legacy|LinearHdr> CASAENGINE_DEMO_PIXELS_PATH=<rapport.txt> CASAENGINE_SCREEN_FEEDBACK_REFERENCE_HASH=<empreinte de référence> ./bin/Debug/net9.0-windows/CasaEngine.Demos.exe` ; code de sortie 0 = tout passe, un PNG par lecture à côté du rapport. **Résultat : `result=PASS` en `Legacy` et en `LinearHdr`** (G0 vue = back buffer, L1 à L4 image vivante retrouvée, P6, S0, E1 à E4 prédictions, H1 à H5 tours tenus, C1 et C2 capture, R1 redémarrage). **Prédiction** : le shader de preuve calcule `s = c + [0,93 -0,11 ; 0,11 0,93] (p - c) + (6, -4)` (p centre du pixel, c centre de la vue), texel = `floor(s)` lu en son centre (échantillonnage au point, `Clamp`), source = `SceneTexture` au premier pas et `HistoryTexture` ensuite, sortie = historique valide ? `0,5 × HistoryTexture(p) + 0,5 × source` : source. Chaque pas est prédit en double précision à partir du back buffer relu au tour qui le précède (pas 1 : tour 11, pas 2 : tour 13, pas 3 : tour 14, pas 4 : tour 17), jamais des couleurs posées. Comptes par pas, identiques pour les 4 pas dans chaque pipeline pour la géométrie : 307200 pixels, **18434 écartés pour la géométrie** (source à moins de 1/64 de texel d'un entier), 288766 comparés. **Pixels à égalité** (somme d'octets impaire, comparés à ±1) : `Legacy` 0, 0, 37230, 72679 (pas 1 à 4) ; `LinearHdr` 0, 25411, 52456, 66017 ; sur les pixels à égalité, aucun n'est écarté de la valeur arrondie vers le bas (0 sur tous les pas : le GPU arrondit vers le bas). **0 écart sur tous les autres pixels**, dans les deux pipelines. Pixels dont la source est l'élément d'interface : 1518 au pas 1, 702 au pas 2 (l'élément déplacé garde ses couleurs exactes à ces deux pas). **Empreintes SHA-256 du back buffer de la scène sans passe (P6)** : `Legacy` `73C9A5DB3D4E6451DBC4DA281D01AADFE3A116F067FFA67CCD6565B51C2642D0`, `LinearHdr` `F089B538FAFC7A1E4824B9B02A13E21B907124D740F66840C4424A45CE4345B7`, relevées sur la même scène (même script, mêmes tours 9, 11 et 26) **au commit `489c5b94`** dans un worktree jetable hors du dépôt (`%TEMP%\sfb-base-worktree`, sous-modules initialisés, seule la démo sans aucun appel à la passe y a été ajoutée, aucun commit ; supprimé ensuite par `git worktree remove --force`) ; la branche donne les mêmes empreintes aux tours 9 (retenue coupée), 11 (retenue active) et 26, et le tour 22 (après `Release`) et le tour 24 (tour de `Stop`) redonnent l'empreinte B : sans passe, le back buffer est octet pour octet celui d'avant le chantier. **Mutants** (appliqués temporairement dans le moteur, démo relancée dans les deux pipelines, puis `git checkout` des fichiers : `git status` ne montre plus aucune modification du moteur) : (1) « effet réappliqué au tour sans pas » : `ScreenFeedbackPlanner` rend `Apply` au lieu de `ShowLast` quand une sortie existe, tué par H1 à H5 (32872 pixels de différence au tour 13 dans les deux pipelines) ; (2) « historique non échangé » : `_output ??= next` dans `ScreenFeedbackPass.ApplyEffect`, tué par E2, E3, E4 (30899 écarts) et S0 ; (3) « `HistoryValid` toujours vrai » : `BindInputs(..., true, ...)`, tué par E1 (29172 écarts au pas 1) ; (4) « passe dessinée avant l'interface » : `DefaultUICompositionService.Compose` saute l'interface aux tours de la passe et `RenderPipeline` la redessine par-dessus la sortie, tué par E1 à E4 (3511 écarts, le premier en (40,30), le coin de l'élément d'interface) ; (5) « sortie non recopiée dans la cible retenue » : la passe tourne sur une copie de la cible retenue et la copie vers le back buffer lit cette copie, la cible retenue garde l'image vivante, tué par C1 (111666 pixels de différence entre le tour 21 et le tour 19) et C2. Les mutants (1) à (3) et (5) sont tués dans `Legacy` et en HDR, (4) aussi. Précisions et écarts : (1) le pipeline est choisi par `CASAENGINE_DEMO_COLOR_PIPELINE` (variable existante des démos), la démo tourne donc deux fois, une par pipeline, et écrit le pipeline lu dans son rapport ; (2) l'effet de preuve calcule la sortie à partir de l'historique seul après le premier pas (`0,5 × historique + 0,5 × historique transformé`), la scène n'y entre qu'au pas 1, ce qui permet de prédire chaque pas depuis la seule relecture du tour qui le précède, sans dépendre des couleurs posées ; (3) les pixels à égalité n'apparaissent qu'à partir du pas 3 en `Legacy` (toutes les couleurs de la scène ont des octets pairs), dès le pas 2 en HDR ; (4) le test « Stop rend l'image vivante au tour suivant » est fait au tour de `Stop` lui-même (tour 24, après le rendu qui suit l'`Update` du `Stop`) et au tour 22 après `Release` ; (5) `CASAENGINE_SCREEN_FEEDBACK_REFERENCE_HASH` est une variable propre à cette démo qui compare l'empreinte de la branche à celle de la référence ; (6) la démo n'est pas encore citée dans `docs/engine/demos-main-menu.md` ni dans la documentation de la passe : c'est T2.2.

### ✅ T2.2 — Documentation

- Objectif : `docs/engine/screen-feedback-pass.md` (en-tête `Status`, `Verified against`, `Summary`, `Code` ; usage côté jeu avec un exemple d'effet, entrées standard, cadence, limites), cité dans `docs/engine/README.md` ; ADR-0284 passe en `Accepted` si l'auteur le valide.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(engine): document the screen feedback pass`
- Note de validation (2026-12-05) : `docs/engine/screen-feedback-pass.md` écrit (interface, entrées standard, cadence, éligibilité, image figée, exemple, preuve, limites), cité dans `docs/engine/README.md` ; la démo est ajoutée à la ligne « Engine validation » de `docs/engine/demos-main-menu.md`. ADR-0284 passe en `Accepted` le 2026-12-05, validée par l'auteur avec la fusion dans `main`. `bash Tools/check-docs.sh --strict` : 0 violation.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | ✅ P1 à P6 validés par l'auteur le 2026-12-05. | toutes |
| O2 | ✅ L'image de départ et l'historique comprennent l'interface et le voile (P2), comme le plan approuvé le 2026-12-05. | T1.1 |
| O3 | La compilation de l'effet du jeu (`.fx` → `.mgfxc`) se fait côté jeu ; le moteur ne fait que charger l'asset. Le chemin de compilation d'un jeu (outil `CasaEngine.Shaders` ou autre) n'est pas dans ce plan. | hors plan |
| O4 | Vérification indépendante du 2026-12-05 : **CONFIRMED** (build 0 erreur, 10 898 tests verts, démo PASS en Legacy et en HDR avec les empreintes de référence). Cinq remarques P4, reportées, sans effet sur le contrat : (1) vue cible inéligible et redimensionnée dans le même tour, puis éligible à l'ancienne taille : le pas suivant peut recevoir `HistoryValid` vrai sur l'image de la vue ; (2) l'éligibilité suit `retention.TargetView`, la décision suit la cible de la passe : les deux valent la vue active dans `CasaEngineGame`, un autre hôte sans image figée ne lancerait jamais la passe ; (3) un effet qui déclare `ViewSize`, `TexelSize` ou `HistoryValid` d'un type inattendu lève à chaque pas au lieu d'échouer à `Start` ; (4) les empreintes de base n'ont pas été refaites par le vérificateur ; (5) référence à l'`Effect` gardée après `Stop`, cibles d'historique hors du balayage d'éviction HDR, échantillonneurs au-delà de 3 non restaurés. | suite |

## Hors périmètre

- Tout effet de jeu particulier (géométrie, rythme, couleurs).
- Une pile de plusieurs effets chaînés, et plusieurs vues à la fois.
- L'éditeur (aperçu de la passe).
- Les post-traitements existants (bloom, FXAA, SSAO), inchangés.
