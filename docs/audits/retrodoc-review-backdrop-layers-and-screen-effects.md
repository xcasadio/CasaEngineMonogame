# Revue du système S18 — Couches de fond 2D et effets d'écran

- Date : 2026-12-23
- Commit lu : `9f08ec813`
- Objet : audit de revue du système S18, Couches de fond 2D et effets d'écran, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.33). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S18 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

**Lu en entier** (lecture à `HEAD`, numéros de la sortie de Read ou de `cat -n`) :
- `CasaEngine/Framework/Rendering/ScrollingLayers/` : `ScrollingLayerService.cs` (358), `ScrollingLayerDefinition.cs` (71), `ScrollingLayerState.cs` (54), `ScrollingTintDefinition.cs` (33), `ScrollingLayerConfiguration.cs` (42).
- `CasaEngine/Framework/Rendering/CellularLayers/` : `CellularLayerService.cs` (585), `CellularLayerDefinition.cs` (80), `CellularCellDefinition.cs` (60), `CellularCellState.cs` (31), `CellularCellType.cs` (27), `CellularLayerConfiguration.cs` (26), `CellularLayerState.cs` (35).
- `CasaEngine/Framework/Rendering/EffectQuads/` : `EffectQuad.cs` (29), `EffectQuadService.cs` (76).
- `CasaEngine/Framework/Rendering/ScreenEffects/` : `ScreenEffectService.cs` (370), `ScreenEffectLayer.cs` (16), `ScreenWipeEdge.cs` (14).
- `CasaEngine/Framework/Rendering/ScreenFeedback/` : `ScreenFeedbackAction.cs` (14), `ScreenFeedbackDecision.cs` (12), `ScreenFeedbackInputs.cs` (18), `ScreenFeedbackOptions.cs` (22), `ScreenFeedbackPass.cs` (266), `ScreenFeedbackPlanner.cs` (34), `ScreenFeedbackScope.cs` (20), `ScreenFeedbackService.cs` (136).
- `CasaEngine/Framework/Rendering/FrozenFrames/` : `FrameCaptureInputs.cs` (26), `FrameCapturePlan.cs` (16), `FrameCapturePlanner.cs` (59), `FrameRetention.cs` (150), `FrozenFrameCaptureState.cs` (14), `FrozenFrameService.cs` (100).
- `CasaEngine/Framework/Application/Components/` : `ScrollingLayerComponent.cs` (405), `CellularLayerComponent.cs` (318), `EffectQuadComponent.cs` (221), `ScreenEffectComponent.cs` (408), `FrozenFrameComponent.cs` (130), `ScreenFeedbackComponent.cs` (63).
- `CasaEngine/Framework/Rendering/DefaultUICompositionService.cs` (23), comme preuve d'usage des overlays post-UI.
- `CasaEngine.Demos/Demos/Layers2dDemo.cs`, lignes 1-280 (preuve d'usage).
- ADR lus en partie (en-tête, contexte, décision, conséquences selon le cas) : 0071 (en entier, 55 lignes), 0050 (l. 1-17), 0086 (l. 1-25), 0088 (l. 1-30), 0172 (l. 1-25), 0288 (l. 1-24), 0082 (l. 88-116) ; recherche `rg -i "psx|playstation|ps1|alundra|decompil"` sur 0033, 0034, 0050-0053, 0066, 0068, 0071, 0081, 0086, 0088, 0172, 0284, 0288, 0289, 0294.

**Lu en partie** :
- `CasaEngine/Framework/Rendering/RenderPipeline.cs` (hors périmètre, S10) : lignes 400-489 et 590-759, appels de `FrameCapturePlanner`, `FrameRetention`, `ScreenFeedbackPass`.
- `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs` (S07) : lignes 225-264 (`Flush`), plus les lignes trouvées par `rg "ScissorRectangle|RasterizerState ="`.
- `CasaEngine/Framework/Assets/AssetContentManager.cs` : lignes 60-89 (`Acquire<T>`).
- Documents du système (contexte, pas preuve) : `docs/engine/screen-effects.md` (lignes trouvées par `rg`), `docs/engine/screen-feedback-pass.md` et `docs/engine/frozen-frame.md` (recherche `rg` des noms PSX), `docs/tasks/screen-feedback-pass-tasks.md` (lignes 35 et 61).

**Pas lu** : `FrozenFrameDemo`, `ScreenFeedbackDemo`, `EffectQuadDemo`, `PixelUiSample` ; les 40 fichiers de tests de `CasaEngine.Tests/Rendering/` (comptés par `ls`, lus seulement par `rg` sur `CopyOutputToRetainedTarget` et `HistoryValid`) ; `docs/engine/cellular-layers.md`, `effect-quads.md`, `scrolling-layers.md` au-delà de `rg`.

## 1. Défauts de code

### D1 — Une texture absente du catalogue fait lever `Update` des couches défilantes et cellulaires à chaque frame
- Gravité : majeur (AGENTS.md §9.10, « ne pas lever d'exception ni logguer à chaque frame dans les chemins runtime » et « signaler les erreurs d'assets avec du contexte »)
- Fichier : `CasaEngine/Framework/Application/Components/ScrollingLayerComponent.cs:49-53, 144-155` ; `CasaEngine/Framework/Application/Components/CellularLayerComponent.cs:80-84, 154-165`
- Symbole : `ScrollingLayerComponent.Update`, `ScrollingLayerComponent.LoadTexture`, `CellularLayerComponent.Update`, `CellularLayerComponent.LoadTexture`
- Preuve :
  - `if (_resolvedLayersVersion != Service.LayersVersion) { ResolveTextures(LoadTexture); _resolvedLayersVersion = Service.LayersVersion; }` (Scrolling 49-53, Cellular 80-84) ;
  - `var handle = _game.AssetContentManager.Acquire<CasaEngineTexture>(id);` sans `try` (Scrolling 151, Cellular 161) ;
  - `AssetContentManager.cs:64-66` : `<exception cref="InvalidOperationException">No loader for ..., an id missing from the catalog, ...`.
- Faits :
  - Un id absent du catalogue lève dans `LoadTexture`, donc dans `ResolveTextures`, avant que `_resolvedLayersVersion` soit mis à jour. L'`Update` suivant refait la résolution et lève encore : une exception par frame, sans le contexte de couche que `ResolveLayerFrames` donne pour une texture nulle (Scrolling 125-134).
  - `EffectQuadComponent.ResolveTextures` traite ce cas : `catch (System.Exception exception) { reason = exception.Message; }` (lignes 192-199), conformément à ADR-0071:35 (« a missing catalog entry included »).
- Hypothèses : l'exception sort de `Game.Update` et arrête la partie ou est rattrapée plus haut ; je n'ai pas lu la boucle de `CasaEngineGame.Update` sur ce point (S01).

### D2 — Des couches défilantes sans `SetConfiguration` divisent par zéro à chaque `Update`
- Gravité : majeur (AGENTS.md §9.10, « échouer tôt sur un usage développeur invalide », « ne pas lever d'exception à chaque frame »)
- Fichier : `CasaEngine/Framework/Rendering/ScrollingLayers/ScrollingLayerService.cs:42, 78-81, 170-195, 249-258, 325-329`
- Symbole : `ScrollingLayerService.Advance`, `ScrollingLayerService.WrapOffset`, `ScrollingLayerService.SetConfiguration`
- Preuve :
  - `private ScrollingLayerConfiguration _configuration;` (42), sans valeur par défaut ; `SetConfiguration` recopie sans contrôle (78-81) ;
  - `layer.LayerOffsetX = WrapOffset(parallaxX + layer.AutoScrollOffsetX, _configuration.CanvasWidth);` (256) et `var wrapped = value % canvasSize;` (327).
- Faits :
  - Avec au moins une couche active et une configuration jamais posée (ou de largeur ou hauteur 0), `Advance` lève `DivideByZeroException` dans `RecomputeLayerOffset`.
  - L'exception sort avant `PendingTicks = 0; HasPendingFrame = false;` (193-194) : `ScrollingLayerComponent.Update` rappelle `Advance` à chaque frame tant que le jeu pousse (`if (Service.HasPendingFrame) { Service.Advance(); }`, composant 55-58).
  - `CoveringOriginCount` se protège de `tileSize <= 0` (349-354), `WrapOffset` non. Le seul appelant de `SetConfiguration` dans le dépôt est `Layers2dDemo.cs:106` (`rg "SetConfiguration\("` hors tests).
- Hypothèses : aucune.

### D3 — Les soumissions faites depuis `Update` se répètent quand plusieurs `Update` précèdent un `Draw`
- Gravité : question (accepté par ADR-0071 pour les quads d'effet, non tranché pour les trois autres composants)
- Fichier : `ScrollingLayerComponent.cs:60-64` ; `CellularLayerComponent.cs:91-95` ; `EffectQuadComponent.cs:157-160` ; `ScreenEffectComponent.cs:106-127` ; `SpriteRendererComponent.cs:230-260`
- Symbole : les quatre `Update`, `SpriteRendererComponent.Flush`
- Preuve :
  - chaque `Update` met en file des quads (`Submit(...)` ou `SubmitOverlay(...)`), et la file n'est vidée que par `Flush` : `Draw(frame.View, ...); ... Clear();` (`SpriteRendererComponent.cs:252-259`) ;
  - `EffectQuadComponent.cs:17-18` : « a fixed time step that ran several updates per drawn frame would queue it several times; the game of this repository does not use one » ; ADR-0071:51-52 dit la même chose ;
  - `ProjectSettings.IsFixedTimeStep` est un réglage de projet (`ProjectSettings.cs:20`, appliqué par `CasaEngineGame.cs:552`) ; ADR-0082:94-98 mesure, sous pas fixe, « 30, 26, then 1 » `Update` avant les premières images.
- Faits :
  - Les couches défilantes et cellulaires, les quads d'effet et le voile `BelowUI` sont soumis une fois par `Update`, pas une fois par image dessinée. Les copies ont la même clé et la même profondeur.
  - Pour un quad opaque, les copies se recouvrent sans effet visible ; pour un mode additif, soustractif ou un alpha inférieur à 255, chaque copie se mélange à la précédente.
- Hypothèses : je n'ai pas lancé de projet en pas fixe ; l'effet visuel des copies n'est pas mesuré. Que le moteur doive supporter un projet en `IsFixedTimeStep: true` avec ces composants est à trancher par l'auteur.

### D4 — Les couches et les quads d'effet prennent le ciseau du device au moment de `Update`, et leur documentation dit le contraire
- Gravité : question
- Fichier : `ScrollingLayerComponent.cs:62, 167-171, 336-359` ; `CellularLayerComponent.cs:93, 177-180, 278-301` ; `EffectQuadComponent.cs:159, 242-245, 287-309` ; à comparer avec `ScreenEffectComponent.cs:124-125, 265-272`
- Symbole : `ResolveScissorRectangle` (trois copies), `Submit`
- Preuve :
  - `return graphicsDevice.ScissorRectangle;` (Scrolling 353, Cellular 295, EffectQuad 303), appelé depuis `Update` ;
  - doc de `Submit` : « through the scissor-explicit keyed DrawSprite overload - never the device's current scissor rectangle » (Scrolling 169-170, Cellular 178-179, EffectQuad 243-244) ;
  - `ScreenEffectComponent.cs:266-269` : « The device scissor read at update time belongs to the back buffer, and would cut the overlay in a window smaller than the target », corrigé pour le seul voile par le commit `43e61d795` (« fix(ui): draw screens and screen fades at design scale inside the buffer »).
- Faits :
  - `Submit` lui-même ne lit pas le device, mais la valeur qu'il reçoit est le ciseau courant du device, pris hors de toute passe de rendu.
  - Le voile d'écran choisit le rectangle de la cible pour une vue dessinée dans sa propre cible (`ResolveOverlayScissor`) ; les trois autres composants ne le font pas.
  - `SpriteRendererComponent` pose le ciseau de chaque entrée (ligne 386) sous `RasterizerState.CullCounterClockwise` ou `CullNone` (lignes 284, 337).
- Hypothèses : si ces états de rasterizer n'activent pas le test de ciseau (valeur par défaut de MonoGame, non vérifiée dans le dépôt), le rectangle est sans effet et le défaut se limite au commentaire faux ; sinon une couche ou un quad d'une vue en résolution virtuelle tamponnée (ADR-0087) est coupé à la taille de la fenêtre, comme l'était le voile.

### D5 — Exceptions du getter `GraphicsDevice` avalées en silence, à chaque `Update`
- Gravité : mineur (AGENTS.md §9.10, « ne jamais avaler une exception en silence »)
- Fichier : `ScrollingLayerComponent.cs:339-349, 369-376` ; `CellularLayerComponent.cs:281-291` ; `EffectQuadComponent.cs:290-299` ; `ScreenEffectComponent.cs:277-286, 364-374`
- Symbole : `ResolveScissorRectangle`, `GetOrCreateWhiteTexture`, `GetOrCreatePixelTexture`
- Preuve : `catch (System.Exception) { graphicsDevice = null; }` (et `return null;`), sans journal.
- Faits : la raison donnée est un jeu sans device dans les tests (« a headless/partially constructed Game can throw from the GraphicsDevice getter itself », Scrolling 341-343). Le `catch` prend toute exception, pas seulement ce cas, et s'exécute à chaque `Update` des quatre composants.
- Hypothèses : aucune.

### D6 — `ResolveTextures` public des couches est réécrit par l'`Update` suivant
- Gravité : mineur
- Fichier : `ScrollingLayerComponent.cs:49-53, 84-102` ; `CellularLayerComponent.cs:80-84, 112-152`
- Symbole : `ScrollingLayerComponent.ResolveTextures`, `CellularLayerComponent.ResolveTextures`
- Preuve :
  - seul `Update` enregistre la version : `_resolvedLayersVersion = Service.LayersVersion;` (Scrolling 52, Cellular 83) ; `ResolveTextures` ne la touche pas ;
  - ADR-0071:17-18 : « the seam must not be overwritten by the next Update (the case that CellularLayerComponent.ResolveTextures leaves open) » ; `EffectQuadComponent.ResolveTextures` enregistre sa version (ligne 212).
- Faits : un appelant extérieur (test, démo) qui fournit ses textures par `ResolveTextures` les voit remplacées au prochain `Update` par une résolution par le catalogue, qui remet aussi à zéro l'état des couches (`Service.ResetLayerRuntimeState()`, Scrolling 101, Cellular 151).
- Hypothèses : aucune.

### D7 — `FrozenFrameComponent.Draw` laisse l'état du GPU modifié
- Gravité : mineur (AGENTS.md §9.4, « toujours restaurer l'état du GraphicsDevice après un changement temporaire »)
- Fichier : `CasaEngine/Framework/Application/Components/FrozenFrameComponent.cs:90-93`
- Symbole : `FrozenFrameComponent.Draw`
- Preuve : `spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone); ... spriteBatch.End();`, sans lecture ni remise des états.
- Faits :
  - `Draw` est appelé par `DefaultUICompositionService.Compose` (lignes 17-21), au milieu des autres overlays post-UI de la vue. L'overlay suivant, le voile `AboveUI`, passe par `SpriteRendererComponent.Flush`, qui pose ses états puis remet ceux qu'il a trouvés (`SpriteRendererComponent.cs:244-257`), donc ceux laissés ici.
  - Le `GraphicsStateGuard` de la vue (`RenderPipeline.cs:454, 704`) remet l'état en fin de vue : la fuite reste dans la vue.
  - `ScreenFeedbackPass.Run` (lignes 95-117) et `ScreenEffectComponent` via `Flush` remettent leurs états ; ce composant est le seul du système qui ne le fait pas.
- Hypothèses : aucun effet visible n'est connu ; un futur overlay post-UI qui dessine sans poser tous ses états hériterait de `BlendState.Opaque`.

### D8 — `ScreenFeedbackDecision.CopyOutputToRetainedTarget` est calculé et jamais lu
- Gravité : mineur (AGENTS.md §9.2, « pas d'abstraction pour un système simple »)
- Fichier : `CasaEngine/Framework/Rendering/ScreenFeedback/ScreenFeedbackDecision.cs:6, 11` ; `ScreenFeedbackPlanner.cs:24, 29`
- Symbole : `ScreenFeedbackDecision.CopyOutputToRetainedTarget`
- Preuve : `rg "CopyOutputToRetainedTarget" --glob "*.cs"` : en dehors de sa déclaration et du planificateur, trois lignes de `ScreenFeedbackServiceTests.cs` (260, 264, 273). Le pipeline choisit la cible par `plan.RetainThisFrame ? retention.RetainedTarget : _sceneRt` (`RenderPipeline.cs:603-605`).
- Faits : le champ duplique `FrameCapturePlan.RetainThisFrame`, que la production lit à sa place ; les tests vérifient une valeur que rien n'utilise.
- Hypothèses : aucune.

### D9 — Les prises de texture des images tronquées restent tenues jusqu'à la résolution suivante
- Gravité : mineur
- Fichier : `ScrollingLayerComponent.cs:111-142, 151-152`
- Symbole : `ScrollingLayerComponent.ResolveLayerFrames`, `LoadTexture`
- Preuve : `LoadTexture` ajoute chaque prise à `_layerTextureHandles` (152) ; à l'échec de l'image `f >= 1`, `return new[] { frames[0] };` (135) jette les images 1 à `f-1` déjà chargées.
- Faits : les textures des images 1 à `f`, que la couche ne dessinera pas, restent prises jusqu'au prochain changement de `LayersVersion` ou au `Dispose`.
- Hypothèses : aucune.

### D10 — Un `SetLayers` vide fait tourner le compteur de vague
- Gravité : question
- Fichier : `CasaEngine/Framework/Rendering/CellularLayers/CellularLayerService.cs:78-81, 128-151, 235-238`
- Symbole : `CellularLayerService.SetLayers`, `CellularLayerService.Advance`
- Preuve : `_hasBackdrop = true;` (149) quel que soit `layers.Length` ; `if (_hasBackdrop) { _waveTick = unchecked((byte)(_waveTick + 1)); }` (235-238) ; commentaire 78-79 : « +1 per tick before the layers, only while the map has a backdrop ».
- Faits : `SetLayers` avec un tableau vide rend la carte « à fond » et fait avancer `_waveTick`.
- Hypothèses : je ne sais pas si « the map has a backdrop » de l'original (ADR-0052) est vrai pour une carte sans couche cellulaire ; à trancher par l'auteur.

### D11 — La ligne source d'une cellule s'enroule sur 256, pas sa hauteur
- Gravité : question
- Fichier : `CellularLayerService.cs:470-475` ; `CellularLayerComponent.cs:234-237`
- Symbole : `CellularLayerService.ComputeSourceV`, `CellularLayerComponent.Submit`
- Preuve : `return (v0 + phase) & 0xFF;` puis `var height = cellDefinition.V1 - cellDefinition.V0 + 1; var sourceRectangle = new Rectangle(cellDefinition.U0, v, width, height);`.
- Faits : avec `v + height > 256`, le rectangle source dépasse le bas de la planche de 256 lignes (`CellularLayerDefinition.cs:71`, « One baked 256x256 tile-sheet »).
- Hypothèses : ce que lit l'échantillonneur au-delà de la planche (répétition ou dernière ligne) n'est pas vérifié ; je ne sais pas si l'original enroule chaque ligne ou seulement l'origine.

Défauts déjà consignés ailleurs, cités sans être réécrits :
- `ScreenFeedbackPass.Run` (lignes 95-117) et `RenderPipeline.PresentWithWindowFeedback` sauvegardent l'état du GPU à la main : un appelant de plus de `retrodoc-review-render-pipeline.md` X1 et de `retrodoc-review-cameras-and-views.md` X4.
- `ScreenFeedbackPass` et `PresentWithWindowFeedback` prennent leurs cibles dans `RenderTargetPool.Shared` (`RenderPipeline.cs:606, 746`), jamais vidé : `retrodoc-review-cameras-and-views.md` D6.
- `FrameCapturePlanner` force la cible de scène unique pour la vue retenue ou à retour d'écran (`FrameCapturePlanner.cs:57`) : recréation de cette cible entre vues de tailles différentes, `retrodoc-review-render-pipeline.md` D2.
- Les quads de couverture d'une couche défilante à mode PSX ont tous la même clé de tri (`ScrollingLayerComponent.cs:235, 261-276`), chacun en deux entrées : `retrodoc-review-sprites.md` D29.

## 2. Imitations du matériel PSX

### 2.1 Établies

### P1 — Couches cellulaires : routines de cellule, `rand()` de la bibliothèque C et écran fixe de 320 x 240
- Fichiers : `CasaEngine/Framework/Rendering/CellularLayers/CellularLayerService.cs` ; `CellularCellType.cs` ; `CellularCellDefinition.cs` ; `CasaEngine/Framework/Application/Components/CellularLayerComponent.cs`
- Symboles : `CellularLayerService.Advance`, `AdvanceNormalCell`, `AdvanceFallRespawnCell`, `ComputeWaveDraw`, `ScreenWidth`, `ScreenHeight`, `CellMax`, `CellularLayerComponent.RandomSource`
- Preuve :
  - `CellularLayerService.cs:6` : « the cellular mode of Alundra's backdrop layers » ; `:22-23` : « draws from the C library rand() of the original (0x80081E6C, ADR-0050) » ; `:29-32` : « The original engine's fixed framebuffer size ... never configurable », `ScreenWidth = 320` ;
  - `:320` et `:337-339` : adresses `0x8005CC64`, `0x8005C0AC..0x8005C158` ; `:480-482` : « the PSX signed-division rounding correction » ;
  - ADR-0050:5-6 : « the original binary `ALUN_CD.EXE`, France, decides ».
- Faits : tout avance par ticks entiers poussés par le jeu (`SetFrame(cameraX, cameraY, ticks, cameraTarget)`, ligne 210 ; boucle `for (var tick = 0; tick < ticks; tick++)`, ligne 233) : jamais avec le temps écoulé. La cadence V (`AnimFrameTimer++`, 258-268), la dérive et la période des cellules, le compteur de vague (`_waveTick`, 237) sont comptés en ticks.
- Systèmes qui en dépendent : S18 ; S07 (`SpriteRendererComponent.DrawSprite` à mode PSX) ; la DLL de jeu hors dépôt, qui pousse les ticks.
- Piste : la règle du dépôt (tout avance avec le temps écoulé) est contournée ici par construction, au nom de la fidélité au binaire : la conversion temps vers ticks reste au jeu, ce que le document du système doit dire.

### P2 — Couches défilantes : parallaxe entière, défilement automatique et cadence V au tick
- Fichiers : `CasaEngine/Framework/Rendering/ScrollingLayers/ScrollingLayerService.cs` ; `ScrollingLayerState.cs` ; `ScrollingLayerConfiguration.cs`
- Symboles : `ScrollingLayerService.SetFrame`, `Advance`, `AdvanceLayerOneTick`, `ComputeParallaxOffset`, `ScrollingLayerConfiguration`
- Preuve :
  - `ScrollingLayerService.cs:15-22` : « This service knows nothing about the PSX fidelity rules ... The single tick-based clock and its per-layer accumulators (Advance) mirror the original engine's own RenderLayerToBuffer (GraphicManager.cs:868-925) exactly, one tick at a time » ;
  - `ScrollingLayerService.cs:59-60` : « the original's own clamped, non-negative g_cameraScrollingX - see AlundraCameraMath.ToOriginalScrollSpace » ;
  - `ScrollingLayerConfiguration.cs:5-6` : « (Alundra: 640x480) ... (Alundra: 320x240, the original's own framebuffer) ».
- Faits : avance au tick, comme P1 (`for (var tick = 0; tick < ticks; tick++)`, 174-183) ; seul le recalcul des décalages tourne à chaque `Advance`, même à zéro tick (185-191). La parallaxe est une division entière tronquée (319-322).
- Systèmes qui en dépendent : S18 ; S07 ; la DLL de jeu ; `Layers2dDemo`.
- Piste : même remarque que P1 sur la règle du temps écoulé.

### P3 — Semi-transparence PSX des couches et de la teinte
- Fichiers : `ScrollingLayerDefinition.cs` ; `ScrollingTintDefinition.cs` ; `CellularLayerDefinition.cs` ; `ScrollingLayerComponent.cs` ; `CellularLayerComponent.cs`
- Symboles : `ScrollingLayerDefinition.PsxSemiTransparency`, `ScrollingTintDefinition.PsxSemiTransparency`, `CellularLayerDefinition.PsxSemiTransparency`, `ScrollingLayerComponent.ResolveTintDraw`, `Quarter`
- Preuve :
  - `ScrollingLayerDefinition.cs:64-70` : « PSX semi-transparency mode of the layer (ADR-0051, extended to the background layers) » ; `CellularLayerDefinition.cs:42-48`, même texte ;
  - `ScrollingTintDefinition.cs:11-12, 32` (ADR-0066) ; `ScrollingLayerComponent.cs:298-334` : `case SpritePsxSemiTransparency.Mode0: ... (byte)128 ... Mode3: Quarter(...)` ;
  - ADR-0053:12 : « The sheets of the backdrop layers of the Alundra port are the content of the PSX video memory ».
- Faits : sans mode, une entrée avec `Blend` ; avec mode, l'entrée passe par la surcharge `DrawSprite(..., SpritePsxSemiTransparency)` (Scrolling 261-276, Cellular 243-258). Pas de notion de temps.
- Systèmes qui en dépendent : S07 (deux entrées par mode, `retrodoc-review-sprites.md` X7 et D29).
- Piste : rien de plus que les entrées des sprites.

### P4 — Quads d'effet PS1 poussés par le jeu, une trame persistante soumise à chaque `Update`
- Fichiers : `CasaEngine/Framework/Rendering/EffectQuads/EffectQuad.cs` ; `EffectQuadService.cs` ; `CasaEngine/Framework/Application/Components/EffectQuadComponent.cs`
- Symboles : `EffectQuad`, `EffectQuadService.SetFrame`, `EffectQuadComponent.Submit`
- Preuve : `EffectQuad.cs:8` : « One free PS1 textured quad of a pushed effect frame » ; `EffectQuadComponent.cs:117` (`DrawPsxQuad`) ; ADR-0071:12 : « The effects of the Alundra port (auras, rays, falling pieces) are free PS1 quads ».
- Faits : `SetFrame` remplace la trame, qui « stays until the next SetFrame or Clear » (`EffectQuadService.cs:39-41`) ; le composant la soumet à chaque `Update` (157-160). Le rythme est celui des poussées du jeu et des `Update`, pas du temps écoulé ; ADR-0071:51-52 l'assume (voir D3).
- Systèmes qui en dépendent : S07 (`DrawPsxQuad`, ADR-0068) ; la DLL de jeu ; `EffectQuadDemo`.
- Piste : aucune autre que D3.

### P5 — Trame figée : l'image du tour précédent, comme dans le jeu d'origine
- Fichiers : `CasaEngine/Framework/Rendering/FrozenFrames/FrozenFrameService.cs` ; `FrameRetention.cs` ; `FrameCapturePlanner.cs` ; `CasaEngine/Framework/Application/Components/FrozenFrameComponent.cs`
- Symboles : `FrozenFrameService.RequestCapture`, `ShowBase`, `FrameRetention.CopyRetainedToCaptured`
- Preuve :
  - `FrozenFrameService.cs:11-13` : « the image kept is the one of the Draw of the previous tour, user interface and veils included » ;
  - ADR-0086:16-17 : « The image the original game shows is the one drawn by the tour before the arming Update » ; source ADR-0086:5 : `docs/plan-e19-opcodes.md` du dépôt parent, le même plan qu'ADR-0050 rattache au binaire `ALUN_CD.EXE`.
- Faits : établie par « the original game » d'ADR-0086, qui ne nomme ni la PSX ni Alundra ; le rattachement au portage passe par la source E19. La règle est comptée en tours (`Update` puis `Draw`), par nature : ce n'est pas une cadence.
- Systèmes qui en dépendent : S10 (`RenderPipeline.Render`, lignes 410-421, 456-482, 636-648) ; S03 (vue active) ; S18 (retour d'écran, qui partage la cible retenue).
- Piste : le document du système peut dire que l'image est celle du tour d'avant, quelle que soit la cadence d'affichage.

### P6 — Voile d'écran additif ou soustractif, et voile au-dessus de l'UI
- Fichiers : `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs` ; `ScreenEffectLayer.cs` ; `ScreenEffectComponent.cs`
- Symboles : `ScreenEffectService.Blend`, `ScreenEffectLayer.AboveUI`
- Preuve :
  - `ScreenEffectLayer.cs:13-15` : « so a fade darkens the UI along with the scene (the Alundra warp fade darkening its life gauge, for instance) » ;
  - ADR-0033:10-11 : « The chantier originates in the Alundra port ... in the original PSX game, a warp fade captures the last frame » ; ADR-0034:15-16 : « the additive and subtractive modes, which the Alundra port depends on because the PlayStation blends its own fades that way ».
- Faits : la rampe en secondes avance avec le temps écoulé (`_fadeElapsed += elapsedSeconds`, `ScreenEffectService.cs:344`) ; la rampe en frames est traitée en H1. Le service se déclare sans les règles PSX (« 16.16 fixed point, channel swap, truncating division, persistence lock, tick-vs-frame cadence », 14-17), laissées à la DLL.
- Systèmes qui en dépendent : S18 ; données d'écrans et cinématiques (ADR-0081, ADR-0088) ; S07 (`SpriteBlendMode`).
- Piste : aucune.

### 2.2 Hypothèses, à confirmer par l'auteur

### H1 — Rampe de voile comptée en appels de `Update`
- Fichiers : `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs:246-324, 334-341` ; `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:174, 185`
- Symboles : `ScreenEffectService.StartFadeFrames` (deux surcharges), `ScreenEffectService.Update`, `_fadeFrameCount`, `_fadeFrameStep`
- Preuve : « over `frames` calls of Update, whatever the elapsed time they are given » (250) ; `_fadeFrameStep++; progress = _fadeFrameStep >= _fadeFrameCount ? 1f : _fadeFrameStep / (float)_fadeFrameCount;` (337-340) ; ADR-0088 : « A frame is one game update ... Frame-counted actions ignore elapsed time and TimeScale ».
- Faits : ADR-0088 et ADR-0172 ne nomment ni la PSX ni un jeu (recherche `rg -i`). `docs/engine/screen-effects.md:27-29` dit que la « cadence par tick logique » PSX reste dans la DLL. La rampe avance d'un pas par appel d'`Update`, contre la règle du dépôt (tout avance avec le temps écoulé), par décision écrite (ADR-0088) ; ADR-0081:39 avait refusé ce mode pour les écrans.
- Systèmes qui en dépendent : cinématiques (`FadeScreenFrames`), aperçu de cinématique de l'éditeur (ADR-0142).
- Piste : dire si cette rampe vient du portage PSX (rythme à 60 Hz du jeu d'origine) ou d'un besoin propre aux cinématiques.

### H2 — Retour d'écran à pas demandé par le jeu
- Fichiers : `CasaEngine/Framework/Rendering/ScreenFeedback/ScreenFeedbackService.cs:12-16, 73-79` ; `ScreenFeedbackPlanner.cs:22-30`
- Symboles : `ScreenFeedbackService.Step`, `ScreenFeedbackService.Decide`
- Preuve : « Step asks to apply the effect once at the next render of the target view (two calls in one tour count as one) » ; `docs/engine/screen-feedback-pass.md:69` : « one step every two frames of a 60 Hz original » ; `docs/tasks/screen-feedback-pass-tasks.md:35` : « pas une grille de quads ni des modes de mélange PSX câblés » et `:61` : « aucun nom de jeu, de décompilation ou de projet parent ».
- Faits : le plan interdit de nommer l'origine ; aucune source lue ne nomme la PSX ou le jeu. Le moteur avance d'un pas par appel de `Step` suivi d'un rendu ; le rythme en temps est celui que le jeu choisit.
- Systèmes qui en dépendent : S10 (`RenderPipeline.Render`, `PresentWithWindowFeedback`) ; S03 (`VirtualResolutionPresenter`).
- Piste : confirmer que la transition de ADR-0288 (image tournée, mise à l'échelle, mélangée à elle-même) vient du portage.

### H3 — `Layers2dDemo` pousse un tick par `Update`
- Fichiers : `CasaEngine.Demos/Demos/Layers2dDemo.cs:240-257`
- Symboles : `Layers2dDemo.Update`
- Preuve : « the number of logic ticks since the last push (one per update here) » ; `SetFrame(_scrollX, 0, 1, _cameraTarget)` ; `_scrollX += 3` ou `+= 1` par `Update`.
- Faits : la démo, seule utilisatrice des deux services de couches dans le dépôt, fait avancer couches, nuages, neige et défilement de caméra d'un pas par `Update`, quelle que soit la durée de l'image : contre la règle du dépôt. La démo ne nomme pas la PSX ; elle dit « these layers were made for pixel-exact 2D games » (27-28).
- Systèmes qui en dépendent : démos.
- Piste : à trancher par l'auteur : convertir le temps écoulé en ticks dans la démo, ou assumer le pas par image.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Résolution du rectangle de ciseau recopiée quatre fois
- Fichiers : `ScrollingLayerComponent.cs:336-359` ; `CellularLayerComponent.cs:278-301` ; `EffectQuadComponent.cs:287-309` ; `ScreenEffectComponent.cs:274-289`
- Symboles : `ResolveScissorRectangle` (quatre méthodes privées)
- Preuve : les trois premières sont identiques au commentaire près (« Same guard as ... ») ; la quatrième prend la taille en paramètre et se complète de `ResolveOverlayScissor` (271-272).
- Ce qu'ils font en commun : lire le ciseau du device sous `try/catch`, sinon un rectangle de la taille de l'écran.
- Qui appelle : chaque `Update` du composant.
- Systèmes qui en dépendent : S18.
- Piste : D4 et D5 se corrigeraient à un seul endroit ; la correction faite pour le voile ne s'est pas propagée aux trois copies.

### X2 — Résolution de textures par prises comptées écrite trois fois, avec divergences
- Fichiers : `ScrollingLayerComponent.cs:84-165` ; `CellularLayerComponent.cs:112-175` ; `EffectQuadComponent.cs:172-240`
- Symboles : `ResolveTextures`, `LoadTexture`, `ReleaseLayerTextureHandles` / `ReleaseTextureHandles`
- Preuve : même `LoadTexture` (`Acquire<CasaEngineTexture>(id); _...Handles.Add(handle); handle.Asset.Load(...)`), même libération en boucle. Divergences : seul `EffectQuadComponent` attrape les exceptions du chargeur (192-199), enregistre la version résolue (212) et ne recharge pas une ressource déjà chargée (`if (handle.Asset.Resource == null)`, 224-227).
- Ce qu'ils font en commun : résoudre des ids de texture à chaque changement de version, garder les prises, les rendre à la résolution suivante.
- Qui appelle : `Update` de chaque composant ; les tests ; `ResolveTextures` est public.
- Systèmes qui en dépendent : S18 ; S05 (prises comptées, ADR-0037).
- Piste : D1 et D6 sont les divergences qu'ADR-0071 a corrigées dans la seule copie la plus récente.

### X3 — Pixel blanc 1 x 1 créé deux fois
- Fichiers : `ScrollingLayerComponent.cs:361-386` ; `ScreenEffectComponent.cs:356-384`
- Symboles : `GetOrCreateWhiteTexture`, `GetOrCreatePixelTexture`
- Preuve : les deux font `new Texture2D(graphicsDevice, 1, 1, false, SurfaceFormat.Color); ... SetData(new[] { Color.White });` sous le même `try/catch`.
- Ce qu'ils font en commun : un quad de couleur plein écran à partir d'un pixel blanc.
- Qui appelle : `ScrollingLayerComponent.Submit` (teinte) ; `ScreenEffectComponent.SubmitOverlay`.
- Systèmes qui en dépendent : S18.
- Piste : voir C2.

### X4 — Deux services de couches au même contrat et à la même cadence V
- Fichiers : `ScrollingLayerService.cs:107-195, 213-224` ; `CellularLayerService.cs:161-251, 258-268`
- Symboles : `SetLayerActive`, `IsLayerActive`, `SetFrame`, `Clear`, `Advance`, `ResetLayerRuntimeState`, `LayersVersion`, `FramesPushed`, `HasPendingFrame`, `CameraTarget`
- Preuve : même boucle `layer.AnimFrameTimer++; if (layer.AnimFrameTimer > definition.AnimTimer) { layer.AnimFrameCounter++; if (... >= ...) ...= 0; layer.AnimFrameTimer = 0; }` ; mêmes champs de contrat de poussée. `CellularLayerService.cs:12-14` : « a parallel pair, not an extension ».
- Ce qu'ils font en commun : poussée par frame, consommation par tick, gel par identifiant, version des couches.
- Qui appelle : `ScrollingLayerComponent.Update`, `CellularLayerComponent.Update` ; la DLL de jeu ; `Layers2dDemo`.
- Systèmes qui en dépendent : S18.
- Piste : la séparation est voulue (plan E9d, D3) et les règles de période diffèrent exprès (`CellularCellDefinition.cs:48-52`, « do not unify the two ») ; seul le contrat de poussée est commun.

### X5 — Copie opaque d'une cible entière par `SpriteBatch` écrite cinq fois
- Fichiers : `FrameRetention.cs:119-124` ; `ScreenFeedbackPass.cs:192-197` ; `FrozenFrameComponent.cs:90-93` ; `RenderPipeline.cs:629-633, 756-759`
- Symboles : `FrameRetention.CopyRetainedToCaptured`, `ScreenFeedbackPass.CopyOutputTo`, `FrozenFrameComponent.Draw`, `RenderPipeline.Render`, `RenderPipeline.PresentWithWindowFeedback`
- Preuve : chacun fait `spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.PointClamp (ou null), DepthStencilState.None, RasterizerState.CullNone); spriteBatch.Draw(source, new Rectangle(0, 0, w, h), Color.White); spriteBatch.End();`.
- Ce qu'ils font en commun : poser une image entière, sans mélange, sans profondeur, dans la cible courante.
- Qui appelle : `RenderPipeline.Render` (trois) ; `DefaultUICompositionService.Compose` (trame figée).
- Systèmes qui en dépendent : S18, S10.
- Piste : seule la copie de `FrozenFrameComponent` ne remet pas l'état (D7).

### X6 — Choix entre mode PSX et `Blend` écrit deux fois dans chaque `Submit` de couche
- Fichiers : `ScrollingLayerComponent.cs:261-291` ; `CellularLayerComponent.cs:243-273`
- Symboles : `ScrollingLayerComponent.Submit`, `CellularLayerComponent.Submit`
- Preuve : `if (definition.PsxSemiTransparency != SpritePsxSemiTransparency.None) { renderer.DrawSprite(..., definition.PsxSemiTransparency); continue; } renderer.DrawSprite(..., definition.Blend);`, les onze premiers arguments identiques.
- Ce qu'ils font en commun : le même aiguillage, nécessaire parce que la surcharge à mode du renderer met en file, pour `None`, « one opaque entry on the neutral window, like the overload without a mode » (`SpriteRendererComponent.cs:1192-1208`) et ignore donc `Blend`.
- Qui appelle : `Update` des deux composants.
- Systèmes qui en dépendent : S18, S07.
- Piste : rejoint `retrodoc-review-sprites.md` X7 (répartition PSX écrite trois fois dans le renderer) ; une surcharge qui prendrait le mode et le `Blend` ensemble supprimerait les deux copies.

### 3.2 Candidats

### C1 — `FrozenFrameService` et `ScreenFeedbackService` gardent tous deux l'image précédente
- Fichiers : `FrozenFrames/FrozenFrameService.cs`, `FrameRetention.cs` ; `ScreenFeedback/ScreenFeedbackService.cs`, `ScreenFeedbackPass.cs`
- Symboles : `FrameRetention.RetainedTarget`, `FrameRetention.CopyRetainedToCaptured` ; `ScreenFeedbackPass.Output`, `ScreenFeedbackPass.Run`
- Preuve : la trame figée garde « the image of the previous frame » pour l'afficher (`FrameRetention.cs:10-13`) ; le retour d'écran garde « its own previous output (two targets in ping-pong) » pour la relire (ADR-0288:23). Les deux passent par `FrameCapturePlanner.Plan` (`feedback` et `retain`, lignes 17-31) et le retour d'écran écrit dans la cible retenue quand elle existe (`RenderPipeline.cs:603-605`).
- Ce qu'ils font en commun : une cible d'image précédente par vue cible, à la taille de la vue, invalidée au changement de taille.
- Qui appelle : `RenderPipeline.Render` ; `FrozenFrameComponent`, `ScreenFeedbackComponent`.
- Systèmes qui en dépendent : S18, S10.
- Piste : rôles différents (afficher une image figée contre relire sa propre sortie) ; le doublon est dans la plomberie (X5, cibles propres au lieu du pool pour l'une, pool pour l'autre), pas dans la feature.

### C2 — Teinte des couches défilantes et voile d'écran
- Fichiers : `ScrollingLayerComponent.cs:189-212, 303-334` ; `ScreenEffectComponent.cs:312-354`
- Symboles : `ScrollingLayerComponent.Submit` (teinte), `ResolveTintDraw` ; `ScreenEffectComponent.SubmitOverlay`
- Preuve : les deux posent un pixel blanc étiré à la taille de la vue, en `cameraTarget - halfView` avec retournement de Y ; `ScreenEffectComponent.cs:302-306` : « The placement formula mirrors the DLL's BackdropRenderer.Draw tint block exactly ».
- Ce qu'ils font en commun : un quad de couleur plein écran, mélangé par un mode.
- Qui appelle : `ScrollingLayerComponent.Update` ; `ScreenEffectComponent.Update` et `Draw`.
- Systèmes qui en dépendent : S18.
- Piste : la teinte est triée avec les couches (clé fournie, profondeur testée), le voile ignore la profondeur (ADR-0034) : à garder séparés ou non, à trancher par l'auteur.

## 4. Réponses aux points de la fiche S18

1. Composants de dessin, « base non vérifiée » : les six composants dérivent de `Microsoft.Xna.Framework.GameComponent` (`ScrollingLayerComponent.cs:24`, `CellularLayerComponent.cs:24`, `EffectQuadComponent.cs:126`, `ScreenEffectComponent.cs:34`, `FrozenFrameComponent.cs:19`, `ScreenFeedbackComponent.cs:16`), pas de `SceneComponent` : ce ne sont pas des composants d'entité.
2. `base.Draw` (point de la consigne) : sans objet. `ScrollingLayerComponent`, `CellularLayerComponent`, `EffectQuadComponent` et `ScreenFeedbackComponent` n'ont pas de `Draw` (ils soumettent depuis `Update` ou n'affichent rien). `ScreenEffectComponent.Draw` (175) et `FrozenFrameComponent.Draw` (76) implémentent `IPostUIOverlay.Draw(GraphicsDevice, RenderView, in RenderFrame)`, sans méthode de base ; aucun composant enfant n'est en jeu. Le défaut des sprites, de l'animation 2D et des cartes ne se reproduit pas ici.
3. Mention PSX `ScrollingLayerService.cs:15` : confirmée, P2.
4. Mention `ScrollingLayerDefinition.cs` (ligne non relevée) : lignes 64-70, P3.
5. Mention `ScrollingTintDefinition.cs` (ligne non relevée) : lignes 11-12, 21-26 et 32, P3.
6. Mention `ScrollingLayerComponent.cs:306-320` : confirmée (`ResolveTintDraw`, 303-329), P3.
7. Mentions `CellularLayerService.cs:6, 16, 481` : confirmées, P1.
8. Marqueur `CellularLayerService.cs:257` (`GraphicManager.cs:988-997`) : confirmé ; c'est un fichier de l'original hors dépôt, comme `ScrollScreen.cs` et `GraphicManager.cs:868-925` cités par les services défilants. Non ouvert. Les plans cités par le code (`plan-e9d-mode-cellulaire.md`, `plan-e9b-backdrops-moteur.md`, `plan-e9c-defauts-321.md`, sous `docs/`) n'existent pas dans le dépôt (`fd "plan-e9"` : aucun résultat) : ils sont du dépôt parent.
9. Mention `CellularLayerDefinition.cs:43-48` et `CellularLayerComponent.cs:243` : confirmées, P3.
10. Mention `EffectQuad.cs:8` et `EffectQuadComponent.cs:12` : confirmées (`EffectQuadComponent.cs:117` à `HEAD`), P4.
11. Mention `ScreenEffectService.cs:14-15` : confirmée, P6 ; le service se déclare sans règle PSX.
12. Tests PSX de semi-transparence : non lus (hors audit), cités par la fiche.
13. `CasaEngine.Demos/Content/PsxBackdropLayers/` : confirmé, cinq PNG, seule référence de code `CasaEngine.Demos.csproj:38` (`rg "PsxBackdropLayers"`) ; aussi noté par `docs/engine/sprite-psx-semi-transparency.md:99`. Contenu orphelin, rattaché à S33 par `retrodoc-audit.md:180`.
14. Soupçon `CellularLayerService.cs:258-262` (cadence par tick) : établi, P1 (ADR-0050, Alundra nommé).
15. Soupçon `ScrollingLayerState.cs:6` et `ScrollingLayerComponent.cs:227` : établi, P2 ; l'incrément de `AnimFrameCounter` est dans `ScrollingLayerService.AdvanceLayerOneTick` (213-224), le composant ne fait que le lire.
16. Soupçon `ScreenEffectService.cs:250` (`StartFadeFrames`) : reste une hypothèse, H1 (ADR-0088 ne nomme pas la PSX).
17. Soupçon `EffectQuadComponent.cs:17-18` : la feature est établie (P4) ; la répétition sous pas fixe est D3.
18. Soupçon `EffectQuadService.cs:9-11` : établi avec P4 (ADR-0071 nomme le portage).
19. Soupçon `FrozenFrameService.cs:11` : établi par ADR-0086:16-17 (« the original game »), P5.
20. Doublon candidat `ScreenFeedbackService` / `FrozenFrameService` : gardé en candidat, C1 (rôles différents, plomberie commune).
21. Doublon candidat `ScrollingLayerService` / `CellularLayerService` : confirmé pour le contrat et la cadence, X4, avec la séparation voulue par le code.
22. Doublon candidat `ScreenEffectService` / `ScreenFeedbackService` : écarté. Le premier calcule une couleur et une bande (`GetCoveredArea`), sans GPU ; le second porte un `Effect` du jeu et un historique de deux cibles. Rien d'autre en commun que le nom.
23. Limites de la fiche : `ScreenFeedbackAction`, `ScreenFeedbackPlanner`, `FrameRetention`, `FrameCapturePlanner`, `FrozenFrameCaptureState` sont lus en entier ici ; les composants de dessin aussi.
24. Points de la consigne, PSX par feature : couches cellulaires établies (P1), au tick ; couches défilantes établies (P2), au tick ; quads d'effet établis (P4), à la poussée et à l'`Update` ; trame figée établie par « the original game » (P5), au tour ; retour d'écran en hypothèse (H2), au pas demandé par le jeu. Le voile d'écran est établi pour ses modes (P6), au temps écoulé pour la rampe en secondes et à l'`Update` pour la rampe en frames (H1).
25. Points de la consigne, défauts déjà consignés par S10 et S03 sur `FrozenFrames/`, `ScreenFeedback/` et les vues : cités sans réécriture à la fin de la partie 1 (S10 X1, D2 ; S03 D6, X4).

## 5. Rattachements (P21)

- `FrameCapturePlanner.Plan` porte aussi la règle de la cible de scène de S10 : `var oldRule = inputs.ShadowsEnabled && inputs.ClearColorBuffer && inputs.InitialTargetIsBackBuffer && inputs.SurfaceIsBackBuffer;` (`FrameCapturePlanner.cs:10-14`), appelé pour chaque vue par `RenderPipeline.Render` (lignes 410-422). Le planificateur décide du chemin de rendu de toute vue, avec ou sans trame figée : il irait mieux dans S10, ou S10 doit le citer comme sa règle.
- `RenderPipeline.PresentWithWindowFeedback` (S10, lignes 721-759) est le cœur de la portée `Window` du retour d'écran (ADR-0294) : code S18 logé dans S10.
- `ScreenEffectComponent.ResolveScreenSpaceFrame` (219-229) construit une `RenderFrame` de caméra orthographique : à citer par S03.

## 6. Limites de lecture

- Les fichiers d'origine (`GraphicManager.cs`, `ScrollScreen.cs`) et les plans E9b, E9c, E9d, E19 du dépôt parent sont hors dépôt : la fidélité des transcriptions n'est pas vérifiée.
- `RenderPipeline.cs` n'est lu qu'aux lignes 400-489 et 590-759 ; `SpriteRendererComponent.cs` qu'aux lignes 225-264 et aux lignes trouvées par `rg`. L'état du test de ciseau des `RasterizerState` de MonoGame (D4) n'est pas vérifiable dans le dépôt.
- Les démos `FrozenFrameDemo`, `ScreenFeedbackDemo`, `EffectQuadDemo` et le projet `PixelUiSample` ne sont pas lus ; aucun exécutable n'est lancé (D3 et D4 ne sont pas reproduits).
- Les absences d'appelant (`CopyOutputToRetainedTarget`, `SetConfiguration`, `PsxBackdropLayers`) sont cherchées par `rg` sur `*.cs` et sur le dépôt, pas par Serena ni CodeGraph.

## 7. Décompte

- D : 11 (bloquants 0, majeurs 2, mineurs 5, questions 4).
- P : 6.
- H : 3.
- X : 6.
- C : 2.

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : vérification des documents du système (tâche 4.34), par un agent `doc-verifier` en opus, en lecture seule, à `4696b8f74`. Cette partie existe sur décision de l'auteur (`design.md`, D26).
- Aucun défaut de code n'a été ajouté.
- Correction de l'audit, relevée par le rédacteur, confirmée par le vérificateur et contrôlée par le coordinateur : `EffectQuadDemo`, cité en P4 (« Systèmes qui en dépendent »), dans « Périmètre lu » (« Pas lu ») et dans la partie 6 (« Limites de lecture »), n'existe pas dans le dépôt (`rg "EffectQuad" CasaEngine.Demos` ne trouve rien). Aucune démo ne montre les quads d'effet ; leurs seuls consommateurs dans le dépôt sont les tests `EffectQuadServiceTests` et `EffectQuadComponentSubmissionTests`.
