# Revue du système S33 — Démos et projets d'exemple

- Date : 2026-12-23
- Commit lu : `e062cb685`
- Objet : audit de revue du système S33, Démos et projets d'exemple, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.61). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S33 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Commit lu : `93c158860` (HEAD de la branche `xcasadio/docs-retrodocumentation-workflow-review`). Les documents sont lus à `HEAD` par `git show HEAD:<chemin>` ; l'arbre de travail contient des modifications de l'auteur dans `docs/` qui n'ont pas été lues.

**Lu en entier :**
- Hôte et infrastructure commune de `CasaEngine.Demos/` : `Program.cs` (11 lignes), `DemosGame.cs` (1203), `Demo.cs` (89), `DemoCycleAutomation.cs` (319), `DemoFrameStats.cs` (102), `DemoInput.cs` (125), `DemoBindingText.cs` (172), `DemoSheetText.cs` (93), `DemoControl.cs` (28), `DemoCameraFraming.cs` (29), `DemoSceneLightRig.cs` (87), `PlayerComponent.cs` (94), `GlobalUsings.NamespaceCleanup.cs` (12).
- `CasaEngine.Demos/Demos/DemoUI/` : `MainMenuScreen.cs` (245), `DemoHelpOverlay.cs` (84), `DemoHintOverlay.cs` (51), `DemoScreenXaml.cs` (19).
- `CasaEngine.Launcher/Program.cs` (26).
- `Projects/SandBoxGame/SandBoxGame.cs` (212), `Program.cs` (3).
- `docs/engine/demos-main-menu.md` (158 lignes à HEAD), `docs/engine/demos-check-notes.md` (220 à HEAD).
- Fiche S33 de `docs/audits/retrodoc-audit-systems.md` (lignes 1085-1125) ; `docs/audits/analysis-example-project.md` (42, audit ancien, lecture seule).

**Lu en partie :**
- Les 46 démos enregistrées : pour chacune, le bloc de fiche (`Title`, `Description`, `Highlights`, `Controls`, `DocumentationPath`) lu par `awk`/`rg` ; corps lus en plus : `TileMapDemo.cs` lignes 60-199, `SkinnedTintBlendDemo.cs` 20-179, `CutsceneGesturesDemo.cs` 203-258, `CutsceneManualClockDemo.cs` 249-292 (et `rg` sur 19-30, 70-90, 114-119, 153-176, 331-333), `AudioDemo.Stress.cs` 180-219, `MaterialDemo.cs` 618-641, `TileMap3dDemo.cs` et `TileMapSurfaceScreenDemo.cs` par `rg` (chargement de carte).
- `CasaEngine.Demos/CasaEngine.Demos.csproj` lignes 1-45 et `rg` ; `Content/demos-input.buttonsMapping` par `jq` et `rg` (actions App, Cutscene, Environment, TileMap, ColorPipeline, SkinnedMesh, PbrMaterial, RigidCharacter, SkinnedTintBlend) ; liste de `Content/PsxBackdropLayers/`.
- `Projects/` : les 23 dossiers comptés (`.cs`, fichiers `.json` de premier niveau, présence d'un README) ; les 19 README lus par `head` et `rg` (objet, commande de lancement, mentions MDEC/PSX) ; les csproj de `SandBoxGame`, `CasaEngine.PerspectiveCameraSample`, `CasaEngine.WalkMeshSample`, `CasaEngine.RPGDemo`, `CasaEngine.Launcher` par `rg` (type de sortie, post-build) ; empreintes `sha1sum` des cinq fichiers `.mdecvideo`.
- Solutions `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` par `rg "^Project\("`.
- Les 28 documents cibles de `DocumentationPath` : existence (`Test-Path`), titre, en-tête, et `rg` sur le nom de leur démo.
- Autres audits `retrodoc-review-*.md` par `rg` (entrées P, H, C, D qui citent une démo ou un sample) ; ADR-0090 (`rg`) ; ADR-0292, 0295, 0296, 0151, 0147, 0087 (`rg` PSX : rien).
- `git log` des fichiers supprimés de `CasaEngine.Demos/Demos/` ; `git show --stat 07e354d0b`.

**Pas lu :** les corps des 46 démos au-delà de ce qui est cité ci-dessus (leur code relève des systèmes S02 à S24, déjà revus) ; `BlendingControlsScreen.cs` (149, un seul appelant : `SkeletalAnimationBlendingDemo.cs:163`) ; `UIOverlay/`, `TileMapDemo/ScreenEffectSmokeHudScreen.cs` ; les 47 `.cs` de `Projects/CasaEngine.RPGDemo/`, `PictureOffsetKeys.cs` (133), `WalkMeshSampleScript.cs` (406), les deux `Plugin.cs` (10 chacun) ; les assets et mondes de `Projects/` ; les 887 fichiers de `CasaEngine.Tests/` (preuve d'usage seulement : noms de `DemoMainMenuTests.cs`, `DemoInputConfigurationTests.cs`, `DemoHelpOverlayTests.cs`, `MainMenuScreenTests.cs` relevés par `rg`) ; `launchSettings.json` et `app.manifest` du lanceur ; le code de lancement de l'éditeur.

## 1. Défauts de code

### D1 — Le lanceur lit `args[0]` sans vérification
- Gravité : mineur (AGENTS.md §9.10 : échouer tôt, mais avec du contexte)
- Fichier : `CasaEngine.Launcher/Program.cs:17-20`
- Symbole : `Program.Main(string[] args)`
- Preuve : ligne 18 `var projectFileName = args[0];`, puis ligne 20 `EngineEnvironment.ProjectPath = Path.GetFullPath(Path.GetDirectoryName(projectFileName));`.
- Faits :
  - Sans argument, `args[0]` lève une `IndexOutOfRangeException` sans message d'usage ; le fichier n'est pas non plus vérifié avant la construction de `CasaEngineGame` (ligne 24).
  - La ligne 17 est un commentaire qui garde un chemin de développement local (`D:\development\repo\alundra-casaengine-project-converter\...`).
  - La fiche le signale (« vérifié par E6 ») ; aucun `retrodoc-review-*.md` ne le consigne (`rg "args\[0\]" docs/audits/retrodoc-review-*.md` : rien).
  - Correction de la fiche : `[STAThread]` est à la ligne 10, pas 11 (`rg -n`).
- Hypothèses : aucune.

### D2 — L'hôte des démos dépend du dossier courant, alors que ses écrans dépendent du dossier de l'exécutable
- Gravité : mineur
- Fichier : `CasaEngine.Demos/DemosGame.cs:123-124, 131` ; `CasaEngine.Demos/Demos/DemoUI/DemoScreenXaml.cs:11-18`
- Symbole : `DemosGame()` (constructeur), `DemosGame.Initialize`, `DemoScreenXaml.Source`
- Preuve :
  - `: base(Path.Combine(Environment.CurrentDirectory, "Content", "DemosGame.json"))` (124) ;
  - `Logs.AddLogger(new FileLogger("log.txt"));` (131), et `FileLogger` ouvre `new StreamWriter(fileName, false)` (`CasaEngine/Core/Logging/FileLogger.cs:15`), donc dans le dossier courant ;
  - `DemoScreenXaml` : « Anchored on AppContext.BaseDirectory, not the current directory » (11), `Path.Combine(AppContext.BaseDirectory, "Content", "Screens", fileName)` (18).
- Faits :
  - Le fichier de projet est trouvé si le dossier courant est le dossier du projet ou celui de sortie (le csproj copie `Content\DemosGame.json`, `CasaEngine.Demos.csproj:26-28`), pas depuis un autre dossier.
  - Les deux documents le contournent par la consigne « from `CasaEngine.Demos/` » (`demos-check-notes.md:12`, `demos-main-menu.md:161`).
  - `demos-check-notes.md` se contredit sur l'emplacement du journal : « `log.txt` next to the executable » (lignes 42 et 62) puis « `log.txt` in `CasaEngine.Demos/`, the working folder of the launch » (ligne 75). Le code donne raison à la ligne 75.
  - `SaveGameDemo` place ses sauvegardes sur `AppContext.BaseDirectory` (`SaveGameDemo.cs:42`) : trois ancrages différents dans le même exécutable.
- Hypothèses : lancé depuis un autre dossier, le constructeur de base échoue sur un fichier absent ; non vérifié par exécution (aucun lancement).

### D3 — `SandBoxGame.Draw` alloue un `SamplerState` à chaque image et laisse l'état du GPU modifié
- Gravité : majeur (AGENTS.md §9.3 : allocation dans `Draw` ; §9.4 : état du `GraphicsDevice` non restauré)
- Fichier : `Projects/SandBoxGame/SandBoxGame.cs:145-167`
- Symbole : `SandBoxGame.Draw`
- Preuve : après `base.Draw(gameTime);` (147), `GraphicsDevice.DepthStencilState = …; RasterizerState = …; BlendState = BlendState.AlphaBlend;` (149-151), `var samplerState = new SamplerState();` (154) puis `GraphicsDevice.SamplerStates[0] = samplerState;` (159), `SetVertexBuffer` et `Indices` (161-162).
- Faits :
  - Un `SamplerState` neuf par image, jamais libéré ; les cinq états posés ne sont jamais rendus.
  - Le défaut est déjà décrit hors des revues de rétrodocumentation (`docs/audits/analysis-example-project.md:33`), mais dans aucun `retrodoc-review-*.md` (`rg SandBox` : seulement D24 et D25 de `retrodoc-review-application-and-game-loop.md`, qui portent sur `LoadContent`).
- Hypothèses : aucune.

### D4 — `SandBoxGame` ne dessine rien de ce qu'il prépare : deux tiers du fichier sont du code mort
- Gravité : mineur
- Fichier : `Projects/SandBoxGame/SandBoxGame.cs:25-30, 77-108, 114-134, 164-176`
- Symbole : `SandBoxGame.LoadContent`, `SandBoxGame.DrawBoxWithEffect`
- Preuve : la création des effets est en commentaire (77-108) ; `DrawBoxWithEffect` sort sur `if (effect == null) { return; }` (173-176), avec le commentaire « while it stays disabled they are null, and their boxes are not drawn » (171-172).
- Faits :
  - `_effectColor`, `_effectTexture`, `_effectTexture2` ne sont jamais assignés : les trois appels de la ligne 164-166 ne dessinent rien. L'ancien plantage décrit par `analysis-example-project.md:33` (« NullReferenceException garantie ») est aujourd'hui évité par cette garde.
  - `Texture2D.FromFile(GraphicsDevice, @"Content\checkboard.png")` (65) dépend du dossier courant et n'est jamais libérée.
  - Le projet est dans `CasaEngine.MonoGame.sln` (ligne 12) ; aucun README.
  - `effect.Parameters.FirstOrDefault(x => x.Name == "TotalElapsedTime")` (183) est une recherche LINQ par image, aujourd'hui jamais atteinte.
- Hypothèses : aucune.

### D5 — `PlayerComponent` change d'animation à chaque image tant que la touche est tenue
- Gravité : mineur
- Fichier : `CasaEngine.Demos/PlayerComponent.cs:34-37, 73-93`
- Symbole : `PlayerComponent.Update`, `PlayerComponent.Clone`
- Preuve : `if (DemoInput.IsDown(game, "TileMap.NextAnimation")) { index = MathHelper.Min(index + 1, …); … }` (83-87), de même pour `PreviousAnimation` (89-93) ; `DemoInput.IsDown` est « True while the key or the button … is held » (`DemoInput.cs:51-60`), alors que `WasPressed` existe (78-88).
- Faits :
  - Tenir `Numpad +` (`TileMap.NextAnimation` → `Add`, mapping ligne 595-602) avance d'une animation par update : le résultat dépend de la cadence. La fiche de `TileMapDemo` annonce « previous or next animation of the character » (`TileMapDemo.cs:47`).
  - `Debug.WriteLine(DateTime.Now.TimeOfDay + " " + …)` (75) concatène une chaîne à chaque changement d'animation (compilé seulement en Debug, `Debug` est conditionnel).
  - `Clone()` lève `NotImplementedException` (34-37).
  - Seul appelant : `TileMapDemo.cs:111` (`rg "PlayerComponent\b"`).
- Hypothèses : aucune.

### D6 — `TileMapDemo.LoadSprites` charge une copie de chaque sprite du catalogue et la jette
- Gravité : mineur
- Fichier : `CasaEngine.Demos/Demos/TileMapDemo.cs:93, 116-125`
- Symbole : `TileMapDemo.LoadSprites`
- Preuve : `foreach (var assetInfo in spriteAssetInfos) { var spriteData = assetContentManager.LoadCopy<SpriteData>(assetInfo.Id); }` (121-124).
- Faits : la variable n'est jamais lue ; le paramètre `graphicsDevice` non plus. Déjà noté par `analysis-example-project.md:26`, dans aucun `retrodoc-review-*.md`.
- Hypothèses : `LoadCopy` remplit peut-être un cache dont `LoadAnimations` profite ensuite ; non vérifié.

### D7 — Des `DocumentationPath` mènent à une page d'un autre sujet
- Gravité : mineur (ADR-0090:21 : la fiche porte « the path of its documentation page »)
- Fichier : `CasaEngine.Demos/Demos/LoadingAModelDemo.cs:39`, `SkeletalAnimationBlendingDemo.cs:100`, `EditorWorldDemo.cs:42`, `SkinnedMeshDemo.cs:114`, `TileMapDemo.cs:60`
- Symbole : `DocumentationPath` de ces cinq démos
- Preuve :
  - `LoadingAModelDemo` → `docs/engine/asset-handles-and-bitmap-fonts.md` (« Counted asset handles, deferred release, and bitmap fonts for the UI ») : `rg -i "LoadingAModel|kid_idle"` n'y trouve rien ; la page des modèles est `docs/engine/models.md`.
  - `SkeletalAnimationBlendingDemo` → `docs/engine/animation-blend-demo.md`, qui le dit lui-même : « also names this page as its documentation (`DocumentationPath`), but the page describes `AnimationBlendDemo` only » (ligne 47).
  - `EditorWorldDemo` → `docs/editor/play-in-editor.md` (Play / Pause / Stop dans l'éditeur) : aucune mention de la démo ni de `EditorWorld` (`rg` : seulement `EditorWorldPlaySnapshot`, lignes 6 et 111). La démo charge un monde fait dans l'éditeur, sujet décrit par `demos-main-menu.md:62-80`.
  - `SkinnedMeshDemo` → `docs/engine/light-component.md` : la page couvre les drapeaux d'ombre (lignes 26-27) et cite la démo dans une commande (ligne 89), pas le skinning LBS/DQS ni les transitions que la fiche annonce (`SkinnedMeshDemo.cs:94-98`) ; ces sujets sont dans `docs/engine/skinned-mesh-animation.md` et `docs/engine/demos-check-notes.md:106-129`.
  - `TileMapDemo` → `docs/engine/screen-effects.md` : la page ne cite la démo que pour la touche 3 (ligne 97) ; la carte de tuiles et le personnage sont dans `docs/engine/tilemaps.md`. Le choix est délibéré (commentaire `DemosGame.cs:201-202`).
- Faits :
  - Les 28 chemins de `DocumentationPath` existent tous (`Test-Path`).
  - `ParticleSystemDemo` → `docs/engine/particle-system-features.md` est le bon sujet : la page décrit la démo (lignes 171-173). Le point de la consigne sur cette démo est écarté.
  - Partiels sans être faux : `PlayerInputDemo` → `docs/engine/gameplay-possession.md` (bon sujet, démo non citée) ; `RenderToTextureDemo` → `docs/engine/rendering-2d-3d-spaces.md` (la page couvre `TileMapSurfaceComponent`, pas la seconde caméra de la démo ; voir D18 de `retrodoc-review-cameras-and-views.md`) ; `HelloWorldDemo` et `MovingAnEntityDemo` → `docs/engine/demos-main-menu.md` (page générale).
- Hypothèses : aucune.

### D8 — Cinq démos n'ont pas de page de documentation
- Gravité : mineur
- Fichier : `CasaEngine.Demos/Demos/StaticModelDemo.cs:28`, `SceneManagementDemo.cs:25`, `ColorPipelineDemo.cs:346`, `ScreenFeedbackDemo.cs:105`, `ViewManagerSandbox.cs:55`
- Symbole : `Demo.DocumentationPath` (défaut vide, `Demo.cs:28-29`)
- Preuve : `rg -n "DocumentationPath"` sur ces cinq fichiers : rien.
- Faits : la feuille n'affiche alors aucune ligne « Documentation » (`MainMenuScreen.cs:181`). Des pages existent pour au moins deux sujets : `ViewManagerSandbox` est le sujet de `docs/engine/render-stats-demo-workflow.md` (ligne 6), `ScreenFeedbackDemo` celui de `screen-feedback-pass.md` (cité par `openspec/changes/retrodocument-engine-and-editor/tasks.md:182`, existence non vérifiée).
- Hypothèses : ADR-0090 ne rend pas le chemin obligatoire (seule l'absence de `Controls` pour une démo à touches est dite défaut, ligne 44) ; c'est peut-être voulu pour les scènes de validation.

### D9 — La fiche de `SkinnedTintBlendDemo` décrit trois états sur six
- Gravité : mineur
- Fichier : `CasaEngine.Demos/Demos/SkinnedTintBlendDemo.cs:66-74, 90-93`
- Symbole : `SkinnedTintBlendDemo.Description`
- Preuve : « a tint towards red, then an additive blend with a tint that fades, then hidden » (91-92), alors que `StateLabels` en compte six, dont « 5/6 alpha, opacity 0.5, tint red 1, a blue copy behind » (72).
- Faits : l'état alpha et la copie bleue n'apparaissent que dans `Highlights` (109) ; la `Description` est la seule partie affichée sur le menu sans en-tête (`MainMenuScreen.cs:178`). Les autres écarts fiche/code connus sont consignés ailleurs : étincelles de `ParticleSystemDemo` (D17 de `retrodoc-review-particles.md`), `RenderToTextureDemo` (D18 de `retrodoc-review-cameras-and-views.md`), `MaterialDemo` (D24 et D25 de `retrodoc-review-materials-and-shaders.md`), événement de `AnimationBlendDemo` (D26 de `retrodoc-review-skeletal-animation.md`), lampe de `SaveGameDemo` (D4 de `retrodoc-review-save-games-guide.md`).
- Hypothèses : aucune.

### D10 — Le commentaire de `DemoFrameStats` décale d'une image la fenêtre mesurée
- Gravité : mineur
- Fichier : `CasaEngine.Demos/DemoFrameStats.cs:11-13, 46, 55, 65`
- Symbole : `DemoFrameStats`
- Preuve : le résumé dit « over the updates FirstFrame (included) to LastFrame (excluded) » (12) ; le code compte `_updates > FirstFrame && _updates <= LastFrame` (46), soit 101 à 700, comme la ligne de journal (« updates {FirstFrame + 1}..{LastFrame} », 97) et `DemosGame.cs:79` (« images 101 to 700 »).
- Faits : le nombre d'images est juste (600) ; seul le commentaire du type est faux.
- Hypothèses : aucune.

### D11 — Contenu PSX orphelin depuis le retrait des démos PSX
- Gravité : mineur
- Fichier : `CasaEngine.Demos/CasaEngine.Demos.csproj:38-40` ; `CasaEngine.Demos/Content/PsxBackdropLayers/` (`background.png`, `cellsheet.png`, `mode0.png`, `mode1.png`, `none.png`)
- Symbole : règle `None Update="Content\PsxBackdropLayers\*.png"`
- Preuve : `git show --stat 07e354d0b` (2026-10-08, « remove useless demo ») supprime huit fichiers de `CasaEngine.Demos/Demos/PsxSemiTransparency/` (dont `BackdropLayersPsxSemiTransparencyDemo.cs`, `PsxFreeQuadDemo.cs`, `PsxSemiTransparencyDemo.cs`, `BackgroundTintPsxMode0Demo.cs`, `SpriteQueueCapacityDemo.cs`) et 11 lignes de `DemosGame.cs` ; les PNG et la règle de copie restent.
- Faits :
  - Le contenu orphelin est déjà constaté par `retrodoc-review-backdrop-layers-and-screen-effects.md` (point 13, ligne 337) ; ce rapport ajoute le commit qui l'a rendu orphelin.
  - Des documents citent encore une démo retirée : ADR-0071 (ligne 41, « the demo `EffectQuadDemo` ») ; la correction est consignée par `retrodoc-review-backdrop-layers-and-screen-effects.md:376`. `git log` ne montre pas `EffectQuadDemo.cs` parmi les fichiers supprimés de `CasaEngine.Demos/Demos/` : je n'ai pas trouvé s'il a existé.
- Hypothèses : les démos retirées ne laissent plus aucune démo qui montre la semi-transparence PSX des sprites ou des couches (à confirmer par `rg` dans les tests, non fait).

### D12 — Un asset de carte absent donne une `NullReferenceException` sans contexte
- Gravité : mineur (AGENTS.md §9.7 et §9.10 : signaler les erreurs d'assets avec du contexte)
- Fichier : `CasaEngine.Demos/Demos/TileMapDemo.cs:75-76`, `TileMap3dDemo.cs:40-41`, `TileMapSurfaceScreenDemo.cs:70-71`
- Symbole : `Initialize` de ces trois démos
- Preuve : `var assetInfo = AssetCatalog.GetByFileName(@"Maps\map_1_1.tileMap");` puis `LoadCopy<TileMapData>(assetInfo.Id)` sans test de `null`.
- Faits : l'infrastructure commune fait l'inverse : `DemoInput.Load` lève une `InvalidOperationException` qui nomme le fichier et `Content/AssetInfos.json` (`DemoInput.cs:35-36`). Le même motif n'a été cherché que dans ces trois démos.
- Hypothèses : `GetByFileName` renvoie `null` pour un nom absent, comme le suppose l'opérateur `??` de `DemoInput.cs:35-36` ; non lu.

## 2. Imitations du matériel PSX

### 2.1 Établies

### P1 — `AudioDemo` pilote le SPU PlayStation logiciel
- Fichiers : `CasaEngine.Demos/Demos/AudioDemo.Stress.cs:185-219` ; `AudioDemo.cs:12, 172` ; `AudioDemo.Hud.cs:12`
- Symboles : `AudioDemo.StartSpu`, `PsxSpuPort`, `PsxSpuHardwareTables.CreateDefault`, `AudioService.TryCreatePsxSpu`
- Preuve : « One synthetic ADPCM block (shift 0, filter 0) … The SPU uses the engine's default tables (ADPCM filters from psx-spx, formula reverb FIR, no Gaussian table) » (185-187) ; registres écrits par `TrySetPitch`, `TrySetAdsr(voice, 0x1FC0000F)`, `TrySetVolume` (211-218).
- Ce que la démo montre : quatre voix du SPU sur un bloc ADPCM en boucle, pendant le test de charge de la démo audio.
- Systèmes qui en dépendent : S20 ; entrées existantes P1 (cœur de SPU), P2 (ADPCM), P5 (ADSR) et P8 (hébergement) de `retrodoc-review-audio.md`, qui citent déjà `AudioDemo` (lignes 167 et 243).
- Piste : rien de neuf à créer ; la démo est le seul consommateur hors moteur avec le profiler (P1 de l'audit audio).

### P2 — Les samples vidéo jouent des clips MDEC
- Fichiers : `Projects/VideoSample/`, `VideoAudioSample/`, `VideoSpriteSample/`, `VideoSpriteExitSample/`, `VideoCameraTrackSample/` (README et `AssetInfos.json`)
- Symboles : type d'asset `mdecvideo`, actions `PlayVideo`, `PlayVideoSprite`, `StartVideoSprite`, `PlayCameraTrack`
- Preuve : `Projects/VideoSample/README.md:3` « plays a synthetic MDEC clip from data alone (ADR-0128) » ; `VideoSpriteSample/README.md:3`, `VideoCameraTrackSample/README.md:3`, `VideoAudioSample/README.md:3` disent de même ; `VideoSample/README.md:40` : « catalogued with the `mdecvideo` asset type ».
- Ce que les samples montrent : la vidéo MDEC (décodeur du flux BS de la PlayStation) en écran, en sprite du monde, au-delà de la cutscene qui l'a lancée, et comme horloge d'une piste de caméra. Les clips sont synthétiques (« no game data is involved », `VideoSample/README.md:11`).
- Systèmes qui en dépendent : S21 (P1 à P5 de `retrodoc-review-video-guide.md`), S03 (H3 de `retrodoc-review-cameras-and-views.md` pour `VideoCameraTrackSample`), C1 de `retrodoc-review-video-guide.md`.
- Piste : rattacher aux entrées P1-P5 de l'audit vidéo ; aucune nouvelle entrée.

### P3 — Images de couches PSX gardées dans le contenu des démos
- Fichiers : `CasaEngine.Demos/Content/PsxBackdropLayers/*.png` ; `CasaEngine.Demos/CasaEngine.Demos.csproj:38-40`
- Symboles : aucun code (voir D11)
- Preuve : le nom du dossier ; `mode0.png`, `mode1.png` (modes de semi-transparence) ; les démos qui les lisaient, `BackdropLayersPsxSemiTransparencyDemo.cs`, `BackgroundTintPsxMode0Demo.cs`, `PsxFreeQuadDemo.cs`, ont été retirées par `07e354d0b`.
- Ce que le contenu montrait : la semi-transparence PSX des couches et des sprites, et le quad libre PS1.
- Systèmes qui en dépendent : S18 (P3 de `retrodoc-review-backdrop-layers-and-screen-effects.md`), S15 (P1, P3, P5 de `retrodoc-review-sprites.md`).
- Piste : demander à l'auteur si le retrait de ces démos était voulu pour toute la famille PSX ; si oui, le contenu et la règle de copie restent seuls.

### P4 — Démos et samples qui montrent une imitation établie ailleurs, sans nommer la PSX
- Fichiers et rattachements :
  - `CasaEngine.Demos/Demos/Layers2dDemo.cs` (couches défilantes et cellulaires, « the snow is a second kind of layer made of small independent cells », 72-75) → P1 et P2 de `retrodoc-review-backdrop-layers-and-screen-effects.md` (qui cite déjà la démo, ligne 177) ; son avance au tick est H3 du même audit (ligne 237).
  - `FrozenFrameDemo.cs` (trame figée, 73-76) → P5 du même audit (ADR-0033 : « in the original PSX game, a warp fade captures the last frame », cité ligne 214).
  - `TileMapDemo.cs` (voile soustractif au-dessus de l'UI, 41-42, 48-50) → P6 du même audit (ADR-0034 : « because the PlayStation blends its own fades that way »).
  - `Projects/WalkMeshSample/README.md:8` (`character_motion_fixed_step` 1/30, « the characters step at a fixed 30 Hz ») → P4 de `retrodoc-review-character-motion.md` (pas fixe calqué sur l'horloge de logique du portage).
  - `Projects/BufferedResolutionSample/` et `PixelUiSample/` (résolution virtuelle déclarée par le monde ou le projet, `BufferedResolutionSample/README.md:3`, `PixelUiSample/README.md:23`) → P1 de `retrodoc-review-cameras-and-views.md` (le mode entier exact utilisé par chaque monde n'a pas été lu).
- Preuve : les citations ci-dessus ; `rg -i "psx|playstation|decompil"` sur ces fichiers ne trouve rien : les démos ne nomment pas la PSX, ce sont les ADR et les audits des systèmes qui l'établissent.
- Systèmes qui en dépendent : S18, S06, S03.
- Piste : aucune nouvelle entrée ; à reprendre dans le rapport global PSX comme « montré par ».

### 2.2 Hypothèses, à confirmer par l'auteur

### H1 — Les harnais d'automatisation de l'hôte comptent en updates
- Fichiers : `CasaEngine.Demos/DemoCycleAutomation.cs:37, 41, 105-124` ; `DemosGame.cs:72-77, 720-738` ; `DemoFrameStats.cs:19-21`
- Symboles : `DemoCycleAutomation.Update`, `DemosGame.TryRequestThenDemo`, `DemoFrameStats`
- Preuve : `if (++_framesInWorld < _framesPerWorld)` (`DemoCycleAutomation.cs:121`), `MaxUpdatesToLoadAWorld = 300` (41) ; `++_thenDemoFrames < _thenDemoFrame` (`DemosGame.cs:722`) ; `FirstFrame = 100`, `LastFrame = 700` (`DemoFrameStats.cs:19-20`).
- Ce que la feature fait : la durée de chaque monde du cycle, le moment du changement de démo et la fenêtre de mesure sont des nombres d'updates, non des durées. Règle du dépôt : tout avance avec le temps écoulé.
- Pourquoi c'est une hypothèse : aucune source ne nomme la PSX ; pour un harnais de mesure, compter les images est probablement voulu (la mesure de coût porte sur des images). Rien ne le rattache à la décompilation.
- Systèmes qui en dépendent : S32 (automation), S33.
- Piste : demander à l'auteur si ces harnais sont exemptés de la règle ; sinon, rien à reprendre au rapport PSX. Le cas de `PlayerComponent` (D5) relève d'un défaut d'entrée, non d'une imitation.

### H2 — Démos et samples rattachés à une hypothèse déjà ouverte ailleurs
- Fichiers et rattachements :
  - `CasaEngine.Demos/Demos/CutsceneManualClockDemo.cs:19-20, 30, 174-176` (« at 15 steps per second », pas accumulés sur le temps de jeu) → H2 de `retrodoc-review-cutscenes.md` (qui note déjà que la cadence de 15 pas par seconde n'est rattachée à aucune source).
  - `TopDownElevationDemo.cs:42-44` (espace (x, profondeur, élévation)) → H1 de `retrodoc-review-physics-and-collision.md` (« la projection `TopDownElevation` … est celle du jeu d'origine »).
  - `Projects/PerspectiveCameraSample/README.md:24-26` (`PictureOffset`, `PictureScale.Y`) et `OrientedSpriteSample` (même script, README:11) → H1 et H2 de `retrodoc-review-cameras-and-views.md`.
- Preuve : les citations ci-dessus.
- Pourquoi c'est une hypothèse : ces entrées sont des hypothèses dans leur propre audit ; les démos et samples n'apportent aucune source nouvelle.
- Systèmes qui en dépendent : S22, S05, S03.
- Piste : la réponse de l'auteur sur ces entrées vaut pour les démos.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — `CreateOrientationFromForward` écrit cinq fois
- Fichiers : `CasaEngine.Demos/DemoSceneLightRig.cs:64-87` ; `Demos/MaterialDemo.cs:618-641` ; `Demos/SkinnedMeshDemo.cs:439-461` ; `Demos/SkeletalAnimationBlendingDemo.cs:592-614` ; `Demos/StaticShadowValidationDemo.cs:731-753`
- Symboles : cinq `private static Quaternion CreateOrientationFromForward(Vector3 forward)`
- Preuve : `DemoSceneLightRig.cs` et `MaterialDemo.cs` lus : même corps (seuil `0.0001f`, `Vector3.Forward`, `0.9999f`, `CreateFromAxisAngle(Vector3.Up, MathHelper.Pi)`, `Acos`) ; les trois autres ont une empreinte `md5sum` identique entre elles sur les 24 lignes depuis leur déclaration.
- Ce qu'ils font en commun : tourner une lumière directionnelle vers une direction donnée.
- Qui appelle : `DemoSceneLightRig.AddDirectionalLight` (54), `MaterialDemo` (603), `SkinnedMeshDemo` (160, 174), `SkeletalAnimationBlendingDemo` (582), `StaticShadowValidationDemo` (719).
- Systèmes qui en dépendent : S33 (éclairage des démos), S11 (lumières).
- Piste : `DemoSceneLightRig.AddDirectionalLight` est déjà `internal` ; l'ancien audit `analysis-example-project.md:25` comptait deux copies, il y en a cinq.

### X2 — L'attaque de cutscene écrite deux fois, avec deux écarts
- Fichiers : `CasaEngine.Demos/Demos/CutsceneGesturesDemo.cs:203-258` ; `CutsceneManualClockDemo.cs:249-292`
- Symboles : `CutsceneGesturesDemo.CreateAsset`, `CutsceneManualClockDemo.CreateAsset`
- Preuve : même séquence (`FaceEntity`, `Parallel` de `MoveRelative` et `PlayClip`, `Event "arrived"`, `PlayClip` attendu, `Event "hit"`, `PlaySound`, `MoveBy (0, 0, 0.8)`, `RestoreTransform`, `Event "done"`), mêmes rôles ; écarts : `Seconds = 0.3f` (Gestures, 216) contre `0.2f` (ManualClock, 260) pour `FaceEntity`, et `PlaySound` sur la tête avec `Bone = HitBone, Follow = true` (Gestures, 243) contre `PlaySound … EntityName = target` sans os (ManualClock, 280).
- Ce qu'ils font en commun : construire en code le même asset d'attaque.
- Qui appelle : chaque démo pour elle-même.
- Systèmes qui en dépendent : S22, S33.
- Piste : `demos-check-notes.md:67` dit « The attack of the gestures demo » ; les écarts ci-dessus le contredisent (section 4).

### X3 — Le même clip MDEC dans quatre samples
- Fichiers : `Projects/VideoSample/Videos/clip.mdecvideo`, `VideoSpriteSample/Videos/clip.mdecvideo`, `VideoSpriteExitSample/Videos/clip.mdecvideo`, `VideoCameraTrackSample/Videos/clip.mdecvideo`
- Symboles : aucun (données)
- Preuve : `sha1sum` identique pour les quatre (`021a0e465bb07628dfa97d6872789d27a5ac05c3`) ; `VideoAudioSample/Videos/beeps.mdecvideo` diffère (`4655a601…`). Les README le disent (`VideoSpriteExitSample/README.md:13`, `VideoSpriteSample/README.md:13`, `VideoCameraTrackSample/README.md:14`).
- Ce qu'ils font en commun : un même fichier généré par `CasaEngine.Tests/Video/VideoSampleClip.cs` (README), copié dans chaque projet.
- Qui appelle : les tests de données de chaque sample (README).
- Systèmes qui en dépendent : S21.
- Piste : copie voulue (un projet de données est autonome) ; à garder comme fait.

### 3.2 Candidats

### C1 — `VideoSample` et `VideoAudioSample` ont tous deux une piste son
- Fichiers : `Projects/VideoSample/README.md:3, 11` ; `Projects/VideoAudioSample/README.md:3, 11`
- Symboles : mondes `VideoWorld.world` et `VideoAudioWorld.world`, cutscenes `play.cutscene`
- Preuve : `VideoAudioSample/README.md:3` : « It is `VideoSample` with a track » ; `VideoSample/README.md:11` : le clip a « a sound track … played on the `Music` bus (ADR-0264) ».
- Ce qu'ils font en commun : un écran `PlayVideo`, puis `ChangeWorld` sur le même monde pour boucler (`VideoSample/README.md:9`, `VideoAudioSample/README.md:9`).
- Qui appelle : le lanceur (`dotnet run --project CasaEngine.Launcher -- …`, README:27 et README:33).
- Systèmes qui en dépendent : S21, S20.
- Piste : comparer les deux clips (22 050 Hz dans les deux README) ; si `VideoSample` couvre désormais l'audio, `VideoAudioSample` ne montre peut-être plus rien de propre. Non tranché : contenus non comparés.

### C2 — `CreateGround` dans les trois démos de cutscene à rôles
- Fichiers : `CutsceneRolesDemo.cs:193`, `CutsceneGesturesDemo.cs:293`, `CutsceneManualClockDemo.cs:409`
- Symboles : `private static Entity CreateGround(GraphicsDevice graphicsDevice)` ×3
- Preuve : même signature (`rg`) ; les empreintes des 18 lignes suivantes diffèrent, corps non lus.
- Qui appelle : chaque démo.
- Piste : comparer les corps.

### C3 — `TriangleCollisionFieldDemo` et `WalkMeshSample` (candidat de la fiche)
- Fichiers : `CasaEngine.Demos/Demos/TriangleCollisionFieldDemo.cs:80-84` ; `Projects/WalkMeshSample/README.md:3`, `Projects/CasaEngine.WalkMeshSample/WalkMeshSampleScript.cs` (non lu)
- Preuve : la démo : « A pawn walks on a collision field made of triangles: a floor, a ramp and an upper platform » ; le sample : « A walk mesh of two levels, a character you drive with the keyboard ».
- Systèmes qui en dépendent : S05, S06 ; voir C1 de `retrodoc-review-physics-and-collision.md` (deux marches de triangle en triangle).
- Piste : ouvert ; le script du sample n'a pas été lu.

### C4 — Le lanceur et l'éditeur (candidat de la fiche)
- Fichiers : `CasaEngine.Launcher/Program.cs:13-25` ; code de lancement de l'éditeur (non lu)
- Preuve : le lanceur fixe `EngineEnvironment.ProjectPath`, crée `GameSettings.CreateRuntimeContext()` avec `MguiViewRuntimeFactory` et lance `CasaEngineGame` (20-25).
- Piste : ouvert ; non comparé.

## 4. Réponses aux points de la fiche S33

1. Types d'entrée de l'hôte : confirmés. `Program.Main` ne lit aucun argument (`Program.cs:7-11`) ; `LoadContentPrivate` (157-258) enregistre 46 démos par 46 appels `AddDemo` (`rg -c` : 46), `AddDemo` ligne 264, `ResolveStartupDemoIndex` 270, `ReadMenuInput` 511, `ApplyColorPipelineHarness` 910 ; `DemoCycleAutomation` : variable ligne 36, `TryCreate` ligne 73 ; `DemoFrameStats.IsRequested` lu (ligne 32) ; `DemoHelpOverlay` lu. 46 classes héritent de `Demo` (`rg "class \w+ : Demo\b"`), 79 fichiers `.cs` dans `CasaEngine.Demos/` : aucune démo sans `AddDemo`, confirmé.
2. Table des démos enregistrées (ordre d'enregistrement ; « Doc » = `DocumentationPath`, tous existent ; verdict : `sujet` = la page parle de la démo ou de son sujet, `partiel`, `autre` = autre sujet, voir D7 ; `—` = pas de chemin, voir D8) :

| # | Titre affiché | Classe (fichier `CasaEngine.Demos/Demos/`) | Thème | Système montré | Doc | Verdict |
|---|---|---|---|---|---|---|
| 0 | Hello world | `HelloWorldDemo.cs` | Getting started | S02 | `docs/engine/demos-main-menu.md` | partiel |
| 1 | Moving an entity | `MovingAnEntityDemo.cs` | Getting started | S02, S04 | `docs/engine/demos-main-menu.md` | partiel |
| 2 | Loading a model | `LoadingAModelDemo.cs` | Getting started | S09, S13 | `docs/engine/asset-handles-and-bitmap-fonts.md` | autre |
| 3 | World made in the editor | `EditorWorldDemo.cs` | Getting started | S02, S09 | `docs/editor/play-in-editor.md` | autre |
| 4 | Static model demo | `StaticModelDemo.cs` | Rendering | S13 | — | — |
| 5 | Material system demo | `MaterialDemo.cs` | Rendering | S12 | `docs/engine/materials-workflow.md` | sujet |
| 6 | Particle system demo | `ParticleSystemDemo.cs` | Rendering | S19 | `docs/engine/particle-system-features.md` | sujet (étincelles invisibles : D17 particules) |
| 7 | Lens flare demo | `LensFlareDemo.cs` | Rendering | S11 | `docs/engine/lens-flare-component.md` | sujet |
| 8 | Environment showcase | `EnvironmentShowcaseDemo.cs` | Rendering | S11 | `docs/engine/environment-system-v1.md` | sujet |
| 9 | Skinned mesh demo | `SkinnedMeshDemo.cs` | Animation | S13, S14 | `docs/engine/light-component.md` | autre (ombres seulement) |
| 10 | Rigid-part character | `RigidCharacterDemo.cs` | Animation | S13, S14 | `docs/engine/skinned-mesh-animation.md` | sujet |
| 11 | Animation blend demo | `AnimationBlendDemo.cs` | Animation | S14 | `docs/engine/animation-blend-demo.md` | sujet |
| 12 | Animation IK demo | `AnimationIkDemo.cs` | Animation | S14 | `docs/engine/animation-ik-demo.md` | sujet |
| 13 | Skeletal animation blending | `SkeletalAnimationBlendingDemo.cs` | Animation | S14 | `docs/engine/animation-blend-demo.md` | autre (la page le dit, ligne 47) |
| 14 | Collision 3d basic demo | `Collision3dBasicDemo.cs` | Physics | S05 | `docs/engine/collision-2d-3d-architecture.md` | sujet |
| 15 | Collision 2d basic demo | `Collision2dBasicDemo.cs` | Physics | S05 | `docs/engine/collision-2d-3d-architecture.md` | sujet |
| 16 | Top down elevation demo | `TopDownElevationDemo.cs` | Physics | S05 | `docs/engine/collision-2d-3d-architecture.md` | sujet |
| 17 | Triangle collision field demo | `TriangleCollisionFieldDemo.cs` | Physics | S05, S06 | `docs/engine/triangle-collision-field.md` | sujet |
| 18 | Player input and possession demo | `PlayerInputDemo.cs` | Gameplay | S04, S02 | `docs/engine/gameplay-possession.md` | partiel (démo non citée) |
| 19 | Coroutine demo | `CoroutineDemo.cs` | Gameplay | S07 | `docs/engine/coroutines_specifications.md` | sujet |
| 20 | Save game demo | `SaveGameDemo.cs` | Gameplay | S08 | `docs/engine/save-games.md` | sujet |
| 21 | Scene management demo | `SceneManagementDemo.cs` | Scene and views | S02 | — | — |
| 22 | Split-screen demo (2 views) | `SplitScreenDemo.cs` | Scene and views | S03 | `docs/engine/render-stats-demo-workflow.md` | sujet |
| 23 | Render-to-texture demo | `RenderToTextureDemo.cs` | Scene and views | S03, S10 | `docs/engine/rendering-2d-3d-spaces.md` | partiel |
| 24 | Cutscene MoveTo demo | `CutsceneMoveToDemo.cs` | Cutscenes | S22 | `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` | sujet |
| 25 | Cutscene NavigateTo demo | `CutsceneNavigateToDemo.cs` | Cutscenes | S22, S25 | `docs/engine/navigation-engine-features.md` | sujet |
| 26 | Cutscene roles demo | `CutsceneRolesDemo.cs` | Cutscenes | S22 | `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` | sujet |
| 27 | Tile map demo | `TileMapDemo.cs` | 2D and tile maps | S17, S16, S18 | `docs/engine/screen-effects.md` | partiel (voulu, `DemosGame.cs:201-202`) |
| 28 | Tile map 3d demo | `TileMap3dDemo.cs` | 2D and tile maps | S17 | `docs/engine/rendering-2d-3d-spaces.md` | sujet |
| 29 | Tile map surface screen demo | `TileMapSurfaceScreenDemo.cs` | 2D and tile maps | S17, S03 | `docs/engine/rendering-2d-3d-spaces.md` | sujet |
| 30 | 2D layers demo | `Layers2dDemo.cs` | 2D and tile maps | S18 | `docs/engine/scrolling-layers.md` | sujet |
| 31 | MGUI UI Overlay Demo (HUD + Modal Screens) | `UIOverlayDemo.cs` | UI | S24, S23 | `docs/engine/casaengine-mgui-backend.md` | partiel |
| 32 | World-space UI demo | `WorldSpaceUIDemo.cs` | UI | S24 | `docs/engine/casaengine-mgui-backend.md` | partiel |
| 33 | Audio demo | `AudioDemo.cs` (+ `.Hud.cs`, `.Stress.cs`) | Audio | S20 | `docs/engine/audio-system.md` | sujet |
| 34 | Static shadow validation demo | `StaticShadowValidationDemo.cs` | Engine validation | S10, S11 | `docs/engine/light-component.md` | sujet |
| 35 | ViewManager v2 Sandbox | `ViewManagerSandbox.cs` | Engine validation | S03 | — | — |
| 36 | Frozen frame demo | `FrozenFrameDemo.cs` | Engine validation | S18 | `docs/engine/frozen-frame.md` | sujet |
| 37 | Colour pipeline demo | `ColorPipelineDemo.cs` | Engine validation | S10 | — | — |
| 38 | PBR material demo | `PbrMaterialDemo.cs` | Engine validation | S12 | `docs/engine/pbr-rendering.md` | sujet |
| 39 | Screen feedback demo | `ScreenFeedbackDemo.cs` | Engine validation | S18, S10 | — | — |
| 40 | Mesh blend modes | `MeshBlendModesDemo.cs` | Rendering | S13 | `docs/engine/demos-check-notes.md` | sujet |
| 41 | Static model vertex colours | `StaticModelVertexColorsDemo.cs` | Rendering | S13 | `docs/engine/demos-check-notes.md` | sujet |
| 42 | World resume demo | `WorldResumeDemo.cs` | Scene and views | S02, S01 | `docs/engine/entity-component-lifecycle.md` | sujet |
| 43 | Skinned tint and blend | `SkinnedTintBlendDemo.cs` | Rendering | S13 | `docs/engine/demos-check-notes.md` | sujet |
| 44 | Cutscene gestures demo | `CutsceneGesturesDemo.cs` | Cutscenes | S22, S14, S20 | `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` | sujet |
| 45 | Cutscene manual clock demo | `CutsceneManualClockDemo.cs` | Cutscenes | S22 | `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` | sujet |

   La colonne « Système montré » est déduite de la `Description` et des types cités, pas de la lecture des corps. Les quatre défauts annoncés par la consigne : `LoadingAModelDemo`, `SkinnedMeshDemo`, `TileMapDemo` confirmés (D7, `TileMapDemo` partiel et voulu) ; `ParticleSystemDemo` écarté pour le chemin (la page est la bonne) mais confirmé pour les étincelles (D17 de `retrodoc-review-particles.md`, cité en D9) ; deux cas ajoutés (`SkeletalAnimationBlendingDemo`, `EditorWorldDemo`) ; cinq démos sans chemin (D8). La dépendance au dossier courant (`DemosGame.cs:124`) est confirmée (D2).
3. Table des projets de `Projects/` (`.cs` hors `bin/` et `obj/` ; « Docs » = nombre de fichiers `.md` de `docs/` qui citent le nom, par `rg -l`, audits compris ; « Tests » = fichiers de `CasaEngine.Tests` qui citent le nom) :

| Projet | Ce qu'il montre (README ou code) | Lancement | Solution | Code C# | README | Docs / Tests |
|---|---|---|---|---|---|---|
| `BufferedResolutionSample` | résolution virtuelle par monde (ADR-0087) | lanceur (README:14) | non | 0 | oui | 17 / 1 |
| `CasaEngine.PerspectiveCameraSample` | DLL de jeu `PictureOffsetKeys`, copiée vers `PerspectiveCameraSample` et `OrientedSpriteSample` (csproj:13) | bibliothèque | `CasaEngine.MonoGame.sln:42` | 2 fichiers (143 lignes) | non | 4 / 2 |
| `CasaEngine.RPGDemo` | DLL de jeu du RPG (copiée vers `RPGDemo`, csproj:19) | bibliothèque | `CasaEngine.MonoGame.sln:8` | 47 fichiers | non | 47 / 3 |
| `CasaEngine.WalkMeshSample` | DLL de jeu `WalkMeshSampleScript` (copiée vers `WalkMeshSample`, csproj:13) | bibliothèque | `CasaEngine.MonoGame.sln:44` | 2 fichiers (416 lignes) | non | 7 / 2 |
| `CutsceneAudioLifetimeSample` | option `lifetime` de `PlaySound` et `PlayMusic` (ADR-0161) | lanceur (README:23) | non | 0 | oui | 8 / 2 |
| `EmptyProject` | projet vide (`empty.json`, `DefaultWorld.world`) | non dit | non | 0 | non | 5 / 1 |
| `OrientedSpriteSample` | sprite sous la transformée complète de son composant (ADR-0151) | lanceur (README:20), DLL de `CasaEngine.PerspectiveCameraSample` | non | 0 | oui | 10 / 2 |
| `PerspectiveCameraSample` | caméra perspective, `PictureOffset`, `PictureScale` (ADR-0147, 0169) | lanceur (README:19) | non | 0 | oui | 17 / 4 |
| `PixelUiSample` | écrans en pixels de conception, police bitmap (ADR-0079) | lanceur (README:8) | non | 0 | oui | 45 / 2 |
| `RPGDemo` | données du RPG (cartes, entités, écrans), DLL non versionnée (`git ls-files` : aucun `.dll`) | non dit | non | 0 | non | 108 / 17 |
| `SampleProject` | menu et changement de monde par les données (ADR-0078) | lanceur (README:8) | non | 0 | oui | 68 / 11 |
| `SandBoxGame` | bac à sable : une boîte en code, trois boîtes jamais dessinées (D3, D4) | exécutable propre (`OutputType` WinExe) | `CasaEngine.MonoGame.sln:12` | 3 fichiers (227 lignes) | non | 19 / 0 |
| `SkinnedAnimationSample` | document `.skeletonAnim` et cutscene à rôles dans l'éditeur (ADR-0307, 0313) | éditeur (README:21) | non | 0 | oui | 16 / 1 |
| `SourceEffectSample` | effet en source texte dans le catalogue (ADR-0297) | éditeur (README:9) | non | 0 | oui | 3 / 4 |
| `SpriteCutsceneSample` | sprites pilotés par cutscene (ADR-0129) | lanceur (README:32) | non | 0 | oui | 50 / 16 |
| `SpriteDrawOrderSample` | ordre de sprites de même profondeur (ADR-0131) | lanceur (README:18) | non | 0 | oui | 17 / 3 |
| `TimedScreenSample` | écrans minutés chaînés (ADR-0088) | lanceur (README:20) | non | 0 | oui | 11 / 3 |
| `VideoAudioSample` | clip MDEC avec piste son (ADR-0162) | lanceur (README:33) | non | 0 | oui | 5 / 2 |
| `VideoCameraTrackSample` | clip MDEC en fond, piste de caméra (ADR-0265, 0266) | lanceur (README:25) | non | 0 | oui | 9 / 3 |
| `VideoSample` | clip MDEC en écran (ADR-0128) | lanceur (README:27) | non | 0 | oui | 16 / 8 |
| `VideoSpriteExitSample` | vidéo du monde jouée jusqu'au bout après sa cutscene (ADR-0132) | lanceur (README:30) | non | 0 | oui | 9 / 3 |
| `VideoSpriteSample` | clip MDEC en sprite du monde, entrée `AnyKey` (ADR-0130) | lanceur (README:30) | non | 0 | oui | 14 / 4 |
| `WalkMeshSample` | walk mesh à deux niveaux (ADR-0267 à 0271, 0282) | lanceur (README:39), DLL de `CasaEngine.WalkMeshSample` | non | 0 | oui | 27 / 2 |

   `CasaEngine.Launcher` est dans `CasaEngine.MonoGame.sln:10` ; `CasaEngine.Demos` aussi (ligne 14). `CasaEngine.Editor.MonoGame.sln` ne contient ni démo, ni sample, ni lanceur (`rg` : rien). Les projets de données ne sont dans aucune solution : ils n'ont pas de code. La forme des projets de code est la même pour les trois DLL de jeu (bibliothèque, référence `CasaEngine.csproj`, post-build `copy /y` de la DLL et du PDB vers le projet de données) ; `SandBoxGame` et le lanceur sont des exécutables avec une cible `RestoreDotnetTools` (`dotnet tool restore`). Les affirmations des README ne sont pas vérifiées par exécution. `RPGDemo` contient un document `animation2d-composed-sample.md` hors de `docs/` (constaté par `ls`, non lu).
4. Démos ou samples qui ne compilent plus, non enregistrés ou dupliqués : aucune démo non enregistrée (point 1) ; aucune compilation lancée (contrat), donc rien à dire de la compilation ; les démos PSX ont été retirées par `07e354d0b`, leur contenu reste (D11, P3) ; doublons en partie 3 (X1, X2, X3, C1 à C4).
5. Mentions PSX : la fiche dit « rien rattaché à ce système ». Correction : `AudioDemo.Stress.cs:187` nomme psx-spx et pilote `PsxSpuPort` (P1) ; les cinq samples vidéo nomment le MDEC (P2) ; `Content/PsxBackdropLayers/` (P3) ; `CasaEngine.Launcher/Program.cs:17` nomme le projet converti d'Alundra (« alundra-casaengine-project-converter\alundra-project\AlundraGame.json »), jeu dont ADR-0071 cite le portage (« The effects of the Alundra port », via `retrodoc-review-backdrop-layers-and-screen-effects.md:194`) : c'est une mention du jeu d'origine, pas une imitation du matériel, donc sans entrée P. Les démos qui montrent une imitation établie sans la nommer sont rattachées en P4 et H2. Aucune mention de décompilation dans les démos ni les samples (`rg -i "decompil|reverse.engineer"` : rien).
6. Soupçons d'imitation : la fiche n'en relève aucun ; H1 (harnais en updates) est ajouté, sans source PSX.
7. Chemins chauds, état du GPU, exceptions de l'hôte (consigne, point 5) :
   - Par update : `UpdateDemos` → `TryRequestThenDemo`, `ReadMenuInput` (deux `GetState`, six `DemoInput.IsBoundDown`, chacun passant par `Describe` et un `TryGet` du gestionnaire), `ApplyWorldRequests`, `_currentDemo.Update`. Aucune allocation, LINQ, closure ni chaîne formatée relevée à la lecture ; `Environment.GetEnvironmentVariable` n'est appelé qu'aux changements (`UpdateDemoHintVisibility`, sur F1 ou à l'ouverture d'une démo). Les chaînes des fiches sont formatées une fois (`DemosGame.cs:117, 232-242` ; `DemoSheetText` : « never per frame », ligne 9). `KeyboardState` et `GamePadState` : allocation interne de MonoGame non vérifiée.
   - Par image : `Draw` et `AfterRenderPipeline`. `AfterRenderPipeline` change le `Viewport` et le rend (`DemosGame.cs:633-636`) ; l'état posé par `Demo.PostDraw` est à la charge de chaque démo (non audité ici). Les captures et journaux d'automation allouent (`byte[]` du back buffer, `StringBuilder`), une fois par exécution.
   - Exceptions : `CaptureScreenshot` attrape toute exception mais la journalise (`Logs.WriteException(ex)`, 897) et rend le code de sortie 1 (777) : pas avalée. `DemoInput.Get` et `Load` lèvent avec le nom de l'action ou du fichier (`DemoInput.cs:36, 44, 123`) ; `MainMenuScreen.BuildTree` lève pour un thème absent (165-166). Abonnements d'événements : une fois, dans `Initialize` (142-150).
   - Aucun défaut §9.3, §9.4 ou §9.10 dans l'hôte ; le seul relevé de ce type est dans `SandBoxGame` (D3).
8. Doublons candidats de la fiche :
   - `CutsceneGesturesDemo` et `CutsceneManualClockDemo` : confirmé (X2), avec deux écarts.
   - `CutsceneRolesDemo` et `CutsceneGesturesDemo` (`$attacker`) : écarté. Les deux montrent le mécanisme des rôles, mais avec deux assets différents (cubes et `MoveTo`, `CutsceneRolesDemo.cs:41-44, 130` ; attaque animée, `CutsceneGesturesDemo.cs:66-70, 203`). Corps de `CutsceneRolesDemo.CreateAsset` non lu.
   - `TriangleCollisionFieldDemo` et `WalkMeshSample` : laissé ouvert (C3).
   - `TileMapDemo`, `TileMapSurfaceScreenDemo`, `TileMap3dDemo` : même carte confirmée (`Maps\map_1_1.tileMap`, lignes 75, 70, 40) ; écarté comme doublon : chacune montre un espace de rendu différent, que `docs/engine/rendering-2d-3d-spaces.md` décrit mode par mode (lignes 72, 130, 201).
   - `MeshBlendModesDemo` et `SkinnedTintBlendDemo` : écarté. Le second reprend le modèle du premier exprès (`demos-check-notes.md:184`) pour montrer les réglages par composant (ADR-0295, 0296), le premier le mode déclaré par l'asset (ADR-0292).
   - `VideoSpriteSample` et `VideoSpriteExitSample` : même clip confirmé (X3) ; écarté comme doublon de feature (ADR-0130 contre ADR-0132).
   - `VideoSample` et `VideoAudioSample` : laissé ouvert (C1) ; le README de `VideoAudioSample` est en retard sur celui de `VideoSample`.
   - Les quatre `clip.mdecvideo` : confirmé, même empreinte (X3).
   - `PerspectiveCameraSample` et `OrientedSpriteSample` : même DLL confirmée (post-build de `CasaEngine.PerspectiveCameraSample.csproj:13`, quatre copies) ; c'est un partage, pas un doublon de code. Voir aussi X3 de `retrodoc-review-scripting-and-coroutines.md` (copie double de la DLL de RPGDemo).
   - `Collision2dBasicDemo` et `Collision3dBasicDemo` : écarté, comme E7 (2D et 3D sont les deux cas que montre `collision-2d-3d-architecture.md:113`).
   - `CasaEngine.Launcher` et `CasaEngine.Editor` : laissé ouvert (C4).
9. Fonctionnalité partielle de la fiche (`Launcher/Program.cs:18`) : confirmée (D1).
10. Contradictions entre `docs/engine/demos-main-menu.md` (à HEAD) et le code :
    - Ligne 53 : le thème Physics liste trois démos ; le code en enregistre quatre (`TriangleCollisionFieldDemo`, `DemosGame.cs:187`).
    - Ligne 51 : le thème Rendering omet « Static model vertex colours » (`DemosGame.cs:223`).
    - Ligne 16 : la fiche affichée est « title, theme, description » ; le menu montre aussi les contrôles, les points à regarder et la page de documentation (`MainMenuScreen.cs:179-181`).
    - Lignes 163-166 : `CASAENGINE_SKINNED_TINT_STATE=<0 to 4>` et cinq états ; le code en a six et borne à 0..5 (`SkinnedTintBlendDemo.cs:66-74, 169`), comme `demos-check-notes.md:188, 215`. `CASAENGINE_SKINNED_TINT_LAYERING` (`SkinnedTintBlendDemo.cs:47, 173`) n'y est pas.
    - Lignes 144-146 : la capture masque « the in-demo reminder » ; le code masque le rappel et le panneau d'aide, sauf avec `CASAENGINE_DEMO_SHOW_HELP` (`DemosGame.cs:484-498`), variable absente de la page, comme `CASAENGINE_SHOW_DEBUG_OVERLAY` (1191-1203), `CASAENGINE_CAPTURE_ON_IBL_GENERATION` (67-69) et les variables du pipeline de couleur (910-1152), que seul `demos-check-notes.md` cite en partie (266-271).
    - Lignes 45-46 (« The registration order … is the order of the tree ») : vrai à l'intérieur d'un thème seulement ; l'arbre est rangé par `ThemeOrder` (`MainMenuScreen.cs:125-159`), et six démos enregistrées en dernier (`DemosGame.cs:222-230`) apparaissent dans des thèmes antérieurs.
    - Le reste vérifié concorde : un monde neuf par démo et `Clean` après `World.Clear` (lignes 35-41 ; `DemosGame.cs:361-380`), cycle (300 updates, 60 images par défaut, valeur > 1 : lignes 167-176 ; `DemoCycleAutomation.cs:37, 41, 81`), mesure de coût (updates 101 à 700, VSync et pas fixe coupés : lignes 150-156 ; `DemosGame.cs:134-137, 677`), Échap et Select, F1, Entrée (`demos-input.buttonsMapping` : `App.Back` Escape / Back, `App.Help` F1, `App.Launch` Enter).
11. Contradictions entre `docs/engine/demos-check-notes.md` (à HEAD) et le code :
    - Ligne 67 : « The attack of the gestures demo » ; la démo à horloge manuelle tourne en 0,2 s au lieu de 0,3 s et joue le son sans os ni suivi (X2). La ligne 53 (« turns towards its target (0.3 s) ») vaut pour la démo des gestes seulement.
    - Lignes 42 et 62 contre ligne 75 : emplacement de `log.txt` (D2).
    - Touches vérifiées dans le mapping et concordantes : Cutscene (Space, S, R : lignes 19, 71), Environment (B, E, L : ligne 92), `SkinnedMesh.Pbr` P (121), `RigidCharacter.Replay` Space (139), `SkinnedTintBlend` Space, B, L (188-191), PBR I, F, O et T, `+` et `-` (234-235 ; `B` du bloom par `ColorPipeline.Bloom`). Les boutons de manette cités par la page ne sont pas vérifiés.
12. Tests (887 fichiers, 58 GPU, `GpuDeviceHost`) : non relus (contrat de la consigne : preuve d'usage seulement) ; les quatre fichiers de tests des démos existent (`CasaEngine.Tests/UI/DemoMainMenuTests.cs`, `DemoInputConfigurationTests.cs`, `DemoHelpOverlayTests.cs`, `MainMenuScreenTests.cs`).

## 5. Rattachements (P21)

- `CasaEngine.Launcher/` : il est lu en entier par `retrodoc-review-application-and-game-loop.md` (ligne 28) et cité dans ses entrées (lignes 131, 321) ; il irait mieux dans S01 (application et boucle de jeu), que la fiche S33 lui dispute (« E7 le classe hors périmètre alors que E6 le lit »). Décision à l'auteur.
- `CasaEngine.Demos/PlayerComponent.cs` : composant d'entité propre à `TileMapDemo` (seul appelant, `TileMapDemo.cs:111`), rangé à la racine de l'hôte avec l'infrastructure commune ; il irait avec la démo (dossier `Demos/TileMapDemo/`, qui existe déjà).
- `CasaEngine.Tests/` : la fiche S33 en porte la structure globale ; `GpuDeviceHost` et les harnais sans GPU relèvent plutôt de l'outillage de test (S34). Non lu, proposé seulement.
- `CasaEngine.Demos/Content/PsxBackdropLayers/` : déjà rattaché à S33 par `retrodoc-audit.md:180` (selon `retrodoc-review-backdrop-layers-and-screen-effects.md:337`) ; son seul sujet est S18 et S15.

## 6. Limites de lecture

- Les corps des démos ne sont lus que pour leur fiche et les passages cités ; un écart fiche/code dans le reste n'a pas pu être vu. La colonne « Système montré » est déduite des descriptions.
- `Projects/` : aucun monde, écran ni asset ouvert ; aucun `.cs` de `CasaEngine.RPGDemo`, ni `PictureOffsetKeys.cs`, ni `WalkMeshSampleScript.cs`. Les README sont pris pour ce qu'ils disent.
- Documents lus à `HEAD` ; l'arbre de travail contient des modifications de l'auteur dans `docs/` (dont `casaengine-mgui-backend.md`) qui n'ont pas été lues. L'existence des 28 documents cibles a été vérifiée dans l'arbre de travail (`Test-Path`), leur contenu à `HEAD`.
- Rien n'a été construit, testé ni lancé : D2 (échec hors du dossier attendu) et D12 (NRE) sont déduits du code.
- Recherche d'appelants : `rg` seulement (CodeGraph et Serena non utilisés) ; une absence d'appelant n'est pas une preuve absolue.
- `EffectQuadDemo` : je n'ai pas établi s'il a existé (`git log --diff-filter=D` sur `CasaEngine.Demos/Demos/*` ne le montre pas ; recherche limitée à ce chemin).
- Les boutons de manette des actions n'ont pas été vérifiés (ma requête `jq` ne lisait que le champ `key` de l'alternative).

## 7. Décompte

- D : 12 (bloquant 0, majeur 1 : D3 ; mineur 11 : D1, D2, D4 à D12 ; question 0)
- P : 4 (P1 à P4)
- H : 2 (H1, H2)
- X : 3 (X1 à X3)
- C : 4 (C1 à C4)
