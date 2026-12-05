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

### ⏳ T2.1 — Démo à prédiction exacte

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

### ⏳ T2.2 — Documentation

- Objectif : `docs/engine/screen-feedback-pass.md` (en-tête `Status`, `Verified against`, `Summary`, `Code` ; usage côté jeu avec un exemple d'effet, entrées standard, cadence, limites), cité dans `docs/engine/README.md` ; ADR-0284 passe en `Accepted` si l'auteur le valide.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(engine): document the screen feedback pass`

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | P1 à P6 à valider par l'auteur. | toutes |
| O2 | L'image de départ et l'historique comprennent l'interface et le voile (P2). Pour une transition plein écran, c'est le comportement voulu ; à confirmer. | T1.1 |
| O3 | La compilation de l'effet du jeu (`.fx` → `.mgfxc`) se fait côté jeu ; le moteur ne fait que charger l'asset. Le chemin de compilation d'un jeu (outil `CasaEngine.Shaders` ou autre) n'est pas dans ce plan. | hors plan |

## Hors périmètre

- Tout effet de jeu particulier (géométrie, rythme, couleurs).
- Une pile de plusieurs effets chaînés, et plusieurs vues à la fois.
- L'éditeur (aperçu de la passe).
- Les post-traitements existants (bloom, FXAA, SSAO), inchangés.
