# Revue du système S03 — caméras et vues

- Date : 2026-12-23
- Commit lu : `1fe3538d0`
- Objet : audit de revue du système S03, caméras et vues, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.5). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S03 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

**Lu en entier :**
- `CasaEngine/Framework/Scene/Cameras/` : `CameraTrackAsset.cs` (346 lignes), `ViewportCameraNavigation.cs` (703).
- `CasaEngine/Framework/Scene/Entities/Components/` : `CameraComponent.cs` (180), `Camera2dComponent.cs` (140), `PerspectiveCameraComponent.cs` (187), `OrbitCameraComponent.cs` (193), `Follow2dCameraComponent.cs` (161), `CameraTrackComponent.cs` (373).
- `CasaEngine/Framework/Rendering/` (racine, partie « vues ») : `RenderView.cs` (273), `ViewManager.cs` (507), `RenderTargetPool.cs` (166), `RenderTargetSurface.cs` (200), `RenderTargetHost.cs` (78), `BackBufferHost.cs` (58), `BackBufferSurface.cs` (40), `IViewPresenter.cs` (25), `BackBufferPresenter.cs` (102), `TexturePresenter.cs` (28), `VirtualResolutionPresenter.cs` (151), `VirtualResolutionLayout.cs` (174), `SplitScreenLayout.cs` (106), `PresentMode.cs` (29), `DebugOverlay.cs` (267), `PixelPerfectDiagnostics.cs` (133), `DefaultViewPipeline.cs` (175), `DefaultUICompositionService.cs` (22), `IUICompositionService.cs` (10), `IViewRenderPipeline.cs` (36), `IScenePhaseViewPipeline.cs` (29), `IViewHost.cs` (42), `IViewScreenBoundsHost.cs` (5), `IRenderSurface.cs` (29), `IViewFlushableRenderer.cs` (15), `IPostUIOverlay.cs` (24), `PostUIOverlayOrder.cs` (14), `ViewDefinition.cs` (57), `ViewId.cs` (30), `ViewLayoutInsets.cs` (12), `ViewUpdateMode.cs` (23), `ViewBackgroundRendererComponent.cs` (179), `GraphicsStateGuard.cs` (38), `GraphicsStateSnapshot.cs` (63), `ColorSpace.cs` (36).
- Hors du dossier, lus parce qu'ils sont des caméras : `CasaEngine/Framework/Scripting/ScriptArcBallCamera.cs` (259), `CasaEngine/Framework/Application/ActiveCameraSearch.cs` (95).
- ADR, en-tête et contexte : ADR-0048 (lignes 1-25), ADR-0087 (1-20), ADR-0169 (1-30), ADR-0260 (25-36), ADR-0266 (1-21). ADR-0147 : lignes 24-34 par recherche.

**Lu en partie :**
- `CasaEngine/Framework/Rendering/RenderPipeline.cs` (1495) : lignes 380-459, 650-760, 1410-1452 seulement (le reste est S10).
- `CasaEngine/Framework/Application/CasaEngineGame.cs` : lignes 310-379 et 488-500.
- `CasaEngine/Framework/Scene/Entities/Entity.cs:945-970` (`GetComponent<T>`).
- `CasaEngine/Core/Serialization/JsonHelper.cs:29-62, 135-145` ; `CasaEngine/Core/Math/Geometry/RayHelper.cs:18-40`.
- `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` : lignes 405-445 par recherche de clés.
- `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:1910-1926`, `CasaEngine/Framework/AI/Navigation/SteeringAgentComponent.cs:236-250`.
- Constat D32 de `docs/audits/retrodoc-review-sprites.md` (vers la ligne 635) et sa copie de travail `addendum-D24-D35.md:127-143`.

**Non lus (frontière avec S10, S11, S15, S17) :** dans `Rendering/` racine, `RenderPipeline.cs` (hors des lignes citées), `ForwardRenderPipeline.cs`, `RenderFrame.cs`, `RenderFrameFactory.cs`, `RenderContext.cs`, `RenderStats.cs`, `ColorPipelinePlanner.cs`, `HdrTargetEviction.cs`, `LightingContext.cs`, `WorldLightCollector.cs`, `PointLight.cs`, `SpotLight.cs`, `DirectionalLight.cs`, `IRenderLightSource.cs`, `IRenderPipeline3D.cs`, `IPostTonemapRenderer.cs`, `ISceneDepthQueryRenderer.cs`, `Skinning*.cs`, `OpenGlSeamlessCubeMaps.cs` (S10) ; `LensFlare*.cs`, `Sky*.cs`, `ProceduralSkyCubeFactory.cs`, `SkyBackgroundViewPipeline.cs` (S11) ; `ScreenTexelGrid.cs` (S15) ; `TileMapSurfaceComponent.cs` (S17). La frontière retenue : S03 couvre ce qui décrit une vue (vue, gestionnaire, surfaces, hôtes, présentateurs, mise en page, résolution virtuelle, overlay de debug, pipeline de vue par défaut et composition de l'UI) ; S10 couvre ce qui dessine la scène dans une vue. `RenderPipeline.ApplyResolutionScale` (S10 par son fichier) est relevé ici parce qu'il implémente une propriété de `RenderView` (D2).

## 1. Défauts de code

### D1 — La mise en page automatique plante avec plus de quatre vues sur le back buffer
- Gravité : bloquant (plantage)
- Fichier : `CasaEngine/Framework/Rendering/ViewManager.cs:85-102`, `CasaEngine/Framework/Rendering/SplitScreenLayout.cs:44, 56-58, 98-104`
- Symbole : `ViewManager.ApplyBackBufferLayout`, `SplitScreenLayout.Compute`
- Preuve :
  - `SplitScreenLayout.cs:44` : `viewCount = Math.Clamp(viewCount, 1, 4);`, puis `new Rectangle[count]` (ligne 58) ; `ComputeGrid4` rend toujours quatre rectangles (98-104) ;
  - `ViewManager.cs:97-101` : `var rects = SplitScreenLayout.Compute(..., bbViews.Count, ...); for (int i = 0; i < bbViews.Count; i++) { ((BackBufferSurface)bbViews[i].Surface).ViewportRect = rects[i];`.
- Faits :
  - Avec cinq vues sur le back buffer ou plus et un `AutoLayoutMode` défini, `rects` a quatre éléments et la boucle lit `rects[4]` : `IndexOutOfRangeException`.
  - `CasaEngineGame.OnScreenResized` appelle `ApplyBackBufferLayout` à chaque redimensionnement quand `AutoLayoutMode` n'est pas nul et qu'il y a plus d'une vue (`CasaEngineGame.cs:363-369`).
  - Avec `Grid4` et moins de quatre vues, les quadrants en trop restent vides, sans erreur.
- Hypothèses : aucune démo ne crée cinq vues sur le back buffer (non vérifié démo par démo).

### D2 — `ResolutionScale` différent de 1 réduit ou agrandit la cible de la vue à chaque frame
- Gravité : bloquant (résultat faux, puis plantage quand la taille dépasse la limite du GPU)
- Fichier : `CasaEngine/Framework/Rendering/RenderPipeline.cs:396, 1417-1442`, `CasaEngine/Framework/Rendering/RenderTargetSurface.cs:38-40`, `CasaEngine/Framework/Rendering/RenderTargetHost.cs:19-22`
- Symbole : `RenderPipeline.ApplyResolutionScale`, `RenderView.ResolutionScale`
- Preuve :
  - `RenderPipeline.cs:1434-1441` : sans hôte, `var viewport = renderTargetSurface.ViewportRect; baseWidth = ...viewport.Width;`, puis `renderTargetSurface.EnsureSize(Math.Round(baseWidth * view.ResolutionScale), ...)` ;
  - `RenderTargetSurface.cs:38-39` : `ViewportRect => new Rectangle(0, 0, _renderTarget.Width, _renderTarget.Height)` ;
  - `ViewDefinition.cs:46-49` promet une cible « created at `baseSize * scale` ».
- Faits :
  - La taille de base est la taille actuelle de la cible, déjà multipliée par l'échelle. L'appel a lieu pour chaque vue rendue, à chaque frame (ligne 396).
  - À 0,5 la cible est divisée par deux à chaque frame jusqu'à 1x1 ; à 2 elle double à chaque frame.
  - Avec un `RenderTargetHost`, `Host.Width` est aussi la taille de la cible (`RenderTargetHost.cs:19`) : même effet.
  - `rg "ResolutionScale\s*="` ne trouve aucune affectation hors de `ViewManager.CreateView` (`ViewManager.cs:140`), qui recopie `ViewDefinition.ResolutionScale` (1 par défaut). Le défaut est latent : aucune vue du dépôt ne change l'échelle.
- Hypothèses : les hôtes de l'éditeur (`MguiViewportViewHost`, `PreviewHost`) rendent la taille de leur panneau et ne sont pas touchés ; non lu.

### D3 — `BackBufferPresenter` ne tient pas son contrat et ne restaure pas l'état du GPU
- Gravité : majeur (AGENTS.md §9.4)
- Fichier : `CasaEngine/Framework/Rendering/BackBufferPresenter.cs:17-18, 39-49, 84-95`, `CasaEngine/Framework/Rendering/PresentMode.cs:12-22`
- Symbole : `BackBufferPresenter.Present`, `FillRect`, `LetterboxColor`
- Preuve :
  - lignes 43-46 : `if (PresentMode == PresentMode.Fit && dest != _destinationRect) { // Handled below; ... }` au corps vide ; `LetterboxColor` n'est lu nulle part (`rg LetterboxColor` : la seule déclaration) ;
  - `PresentMode.cs:14` : « Black bars (letterbox/pillarbox) fill the unused area » ; ligne 20 : « The image may be cropped on the edges » ;
  - lignes 39-40 : `_spriteBatch.Begin(..., BlendState.Opaque, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone)`, sans lecture ni remise des états.
- Faits :
  - En `Fit`, aucune bande n'est dessinée : ce qui était dans le back buffer reste visible autour de l'image.
  - En `Fill`, le rectangle est plus grand que le conteneur et rien ne le coupe (ni scissor ni rectangle source) : l'image déborde du conteneur au lieu d'être rognée.
  - `VirtualResolutionPresenter.Present` fait le même travail en sauvant et en remettant viewport, blend, depth, rasterizer et sampler 0 (`VirtualResolutionPresenter.cs:112-135`).
  - Seul appelant : le test `ScreenFeedbackWindowGpuTests.cs:406` (`rg "new BackBufferPresenter"`). ADR-0048 et ADR-0087:13 notent déjà que ce présentateur « is never built ».
- Hypothèses : aucune.

### D4 — `DebugOverlay.Draw` alloue à chaque frame
- Gravité : majeur (AGENTS.md §9.3 : `Draw`, interpolation de chaîne, `List<T>` temporaire)
- Fichier : `CasaEngine/Framework/Rendering/DebugOverlay.cs:93-118, 121-128`
- Symbole : `DebugOverlay.Draw`
- Preuve : `var lines = new List<string>(13) { $"View: {viewName}", $"FPS: {_fps:F1}  Mode: {view.UpdateMode}", ... }` (douze chaînes interpolées), puis `lines.Add($"RT pool: ...")`.
- Faits :
  - Chaque frame, pour chaque vue qui a `ShowDebugOverlay`, une liste et douze à quatorze chaînes sont créées, et `view.UpdateMode` est formaté (enum).
  - L'overlay est appelé par `RenderPipeline.cs:658-668`. Il est activé par des démos (`SplitScreenDemo.cs:195, 201`, `DemosGame.cs:620`).
  - À l'inverse, `PixelPerfectDiagnostics` renvoie des chaînes précalculées « (no allocation) » (`PixelPerfectDiagnostics.cs:84-108`).
- Hypothèses : c'est un outil de debug, mais il fausse la mesure qu'il affiche (allocations et temps de `Draw`).

### D5 — Le chargement des caméras lève sans contexte sur une clé absente et corrige en silence des valeurs invalides
- Gravité : majeur (AGENTS.md §9.7 « signaler les champs manquants ou invalides avec du contexte », §9.10)
- Fichier : `Camera2dComponent.cs:42, 129-130`, `PerspectiveCameraComponent.cs:37, 98-101, 185`, `OrbitCameraComponent.cs:157-160`, `CameraComponent.cs:176-177`, `CasaEngine/Core/Serialization/JsonHelper.cs:29-32, 135-145`
- Symbole : `Load` de `CameraComponent`, `Camera2dComponent`, `PerspectiveCameraComponent`, `OrbitCameraComponent`
- Preuve :
  - `JsonHelper.cs:31` : `return element.Value<float>();`, appelé sur `element["zoom"]`, `element["fieldOfView"]`, `element["distance"]`, `element["yaw"]`, `element["view_distance"]` sans test de présence ;
  - `Camera2dComponent.cs:129` : `Zoom = element["zoom"].GetSingle();`, et le setter `_zoom = MathF.Max(value, MinimumZoom);` (ligne 42) ;
  - `PerspectiveCameraComponent.cs:185` : `_fieldOfView = element["fieldOfView"].GetSingle();` (sans passer par le setter qui borne, ligne 37) ; lignes 98-101 : `if (_fieldOfView <= 0f) { FieldOfView = DefaultFieldOfView; }`.
- Faits :
  - Une clé absente donne une exception de Newtonsoft sans le nom du composant, de l'entité ni de la clé.
  - Un `zoom` de 0 ou négatif devient 0,0001 sans journal ; un champ de vision de 0 ou moins devient 45 degrés sans journal.
  - Un champ de vision lu au-delà de `MathHelper.Pi - 0.1f` n'est pas borné : le setter n'est pas appelé et `InitializeWithWorld` ne teste que `<= 0`.
  - À l'inverse, `CameraTrackAsset` refuse toute valeur invalide avec le nom de l'asset, l'index de la clé et le champ (`CameraTrackAsset.cs:342-345`), et `CameraComponent.InitializeWithWorld` journalise une plage de profondeur invalide (lignes 114-119).
  - Même schéma que D6 de l'audit des sprites (clé absente sans contexte), sur d'autres fichiers.
- Hypothèses :
  - le type exact de l'exception (`ArgumentException` de `Extensions.Value<T>` sur un jeton nul) vient de la connaissance de Newtonsoft, non relue ;
  - un champ de vision supérieur ou égal à π fait lever `Matrix.CreatePerspectiveFieldOfView` de MonoGame (source non lue).

### D6 — Le pool de render targets n'est jamais vidé ni libéré en production
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Rendering/RenderTargetPool.cs:16, 93-126, 156-165`, `CasaEngine/Framework/Application/CasaEngineGame.cs:494-496`
- Symbole : `RenderTargetPool.Release`, `Trim`, `DisposeAll`, `RenderTargetPool.Shared`
- Preuve :
  - doc ligne 16 : « Lifetime: call DisposeAll when the game exits or the device is reset » ;
  - `rg "RenderTargetPool\??\.(Dispose|Trim|DisposeAll)|TrimFree\("` hors tests : seul `HdrTargetEviction.cs:66` (`pool.TrimFree`, cibles HDR) ;
  - `CasaEngineGame.cs:494-496` : `RenderTargetPool = new RenderTargetPool(GraphicsDevice); ... RenderTargetPool.Shared = RenderTargetPool;`.
- Faits :
  - Une cible rendue au pool (`RenderTargetSurface.ReplaceTarget`, lignes 156-173) reste dans la file de sa taille. Chaque taille intermédiaire d'un redimensionnement (docking, `NativeFit` qui suit la fenêtre, `VirtualResolutionPresenter.cs:72-75`) laisse une cible libre que rien ne libère, sauf pour les clés HDR.
  - Chaque `CasaEngineGame` remplace la propriété statique `Shared` par son propre pool.
- Hypothèses : dans l'éditeur, plusieurs jeux partagent le device (commentaire `CasaEngineGame.cs:323-324`) ; le dernier créé gagne `Shared`, et le `RenderPipeline` d'un autre jeu rend ses cibles dans ce pool-là. Non vérifié.

### D7 — `DebugOverlay` n'est jamais libéré
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Rendering/DebugOverlay.cs:26, 48-49, 155-158`, `CasaEngine/Framework/Application/CasaEngineGame.cs:572`
- Symbole : `DebugOverlay.Dispose`
- Preuve : `public sealed class DebugOverlay` (sans `IDisposable`) déclare `public void Dispose()` ; `rg "DebugOverlay\??\.Dispose"` ne trouve aucun appel.
- Faits : la texture 1x1 créée ligne 48 n'est jamais libérée.
- Hypothèses : aucune.

### D8 — Types publics de vue sans appelant hors des tests
- Gravité : mineur
- Fichier : `RenderTargetHost.cs:10`, `BackBufferHost.cs:7`, `TexturePresenter.cs:12`, `BackBufferPresenter.cs:9`
- Symbole : `RenderTargetHost`, `BackBufferHost`, `TexturePresenter`, `BackBufferPresenter`
- Preuve : `rg "new RenderTargetHost|new BackBufferHost"` : aucun résultat dans le dépôt ; `rg "new TexturePresenter|new BackBufferPresenter"` : seulement `ScreenFeedbackWindowGpuTests.cs:402, 406`.
- Faits :
  - Les hôtes réels sont `WorldViewportPanel.MguiViewportViewHost` et `EditorCameraPreviewView.PreviewHost` (éditeur).
  - `BackBufferHost.Dispose` n'appelle que `Closed` ; `RenderTargetHost.Width` est la taille de la cible, ce qui l'expose à D2.
- Hypothèses : API morte, à confirmer par l'auteur (elle est publique).

### D9 — `ViewManager.SetActive` accepte une vue non enregistrée
- Gravité : mineur (AGENTS.md §9.10 « échouer tôt »)
- Fichier : `CasaEngine/Framework/Rendering/ViewManager.cs:192-207`
- Symbole : `ViewManager.SetActive`
- Preuve : doc « The view must already have been added » ; le corps ne teste que `ArgumentNullException.ThrowIfNull(view)`.
- Faits : une vue absente de `_views` devient `ActiveView`. `SynchronizeHostStates` ne la remplace que si elle n'est plus présentée (lignes 449-457).
- Hypothèses : aucune.

### D10 — LINQ et délégué alloués sur le chemin de l'input
- Gravité : mineur (AGENTS.md §9.3, mais seulement quand la vue active cesse d'être présentée)
- Fichier : `CasaEngine/Framework/Rendering/ViewManager.cs:437-458`
- Symbole : `ViewManager.SynchronizeHostStates`
- Preuve : ligne 452 : `ActiveView = _views.FirstOrDefault(IsPresented);`.
- Faits : `SynchronizeHostStates` est appelé par `InputRouter.cs:146` et par `ScreenToView` (ligne 270). L'allocation (délégué du groupe de méthodes, itérateur de LINQ) n'a lieu qu'au changement de vue active.
- Hypothèses : aucune.

### D11 — `ViewportCameraState.ApplyTo` pose la caméra cinq fois par changement
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/Cameras/ViewportCameraNavigation.cs:91-99`, `OrbitCameraComponent.cs:33-85, 175-192`
- Symbole : `ViewportCameraState.ApplyTo`, `OrbitCameraComponent.ApplyToCamera`
- Preuve : `orbit.UpAxis = UpAxis; orbit.Target = Pivot; orbit.Distance = Distance; orbit.Yaw = Yaw; orbit.Pitch = Pitch;`, chaque setter appelant `ApplyToCamera()`, qui fait `Owner?.GetComponent<CameraComponent>()`.
- Faits : pendant un geste de `ScriptArcBallCamera` (`ScriptArcBallCamera.cs:141-144`), chaque frame qui bouge fait cinq recherches de composant et cinq écritures de transform, dont quatre intermédiaires.
- Hypothèses : sans effet visible ; c'est un coût et des écritures de transform inutiles.

### D12 — Les diagnostics « pixel perfect » ignorent la présentation et ne se réarment pas
- Gravité : question
- Fichier : `CasaEngine/Framework/Rendering/PixelPerfectDiagnostics.cs:53-82, 114-132`, `RenderView.cs:244`
- Symbole : `PixelPerfectDiagnostics.Evaluate`, `WarnOnce`
- Preuve : `Evaluate(float zoom, float resolutionScale)` ne lit que ces deux valeurs ; `if (view.PixelPerfectWarningLogged) return;` et le drapeau n'est jamais remis à faux (`rg PixelPerfectWarningLogged`).
- Faits :
  - Une vue `BufferedFit` est présentée à un facteur non entier avec `LinearClamp` (`VirtualResolutionPresenter.cs:124-126`) : l'overlay affiche « PixelPerfect: OK » si le zoom est entier.
  - Après un changement de caméra de la vue (ADR-0260), aucun nouvel avertissement n'est possible.
- Hypothèses : le contrat ne porte peut-être que sur le rendu dans la cible, pas sur la présentation ; à trancher par l'auteur.

### D13 — La position du viewport de la caméra, lue dans le fichier, décale le rayon de picking
- Gravité : question
- Fichier : `CameraComponent.cs:107-108, 157-160, 177`, `CasaEngine/Core/Math/Geometry/RayHelper.cs:20-21`, `ViewManager.cs:304-312`
- Symbole : `ViewManager.ViewToWorldRay`, `RayHelper.CalculateRayFromScreenCoordinate`
- Preuve : `RayHelper.cs:20` : `float clipX = (pos.X - viewport.X) / viewport.Width * 2f - 1f;` ; `CameraComponent` ne réécrit que `Width` et `Height` ; `x` et `y` viennent de `GetViewPort` (`JsonHelper.cs:138-139`).
- Faits : `ViewToWorldRay` reçoit un point local à la vue (0,0 en haut à gauche, doc lignes 300-303) et lui retire en plus `X` et `Y` du viewport de la caméra.
- Hypothèses : tous les mondes du dépôt semblent écrire `"x": 0, "y": 0` (recherche par `rg` sur `Projects/`, incomplète car le JSON est sur plusieurs lignes). Sans valeur non nulle, l'effet est nul.

### D14 — `GraphicsStateGuard` lit les render targets à chaque capture
- Gravité : question
- Fichier : `CasaEngine/Framework/Rendering/GraphicsStateSnapshot.cs:24-36`, `RenderPipeline.cs:454`
- Symbole : `GraphicsStateSnapshot.Capture`
- Preuve : `RenderTargets = gd.GetRenderTargets(),`.
- Faits : la capture a lieu pour chaque vue, à chaque frame (`RenderPipeline.cs:454`), et dans neuf overlays (`rg "new GraphicsStateGuard"`), dont `WorldUIComponent.cs:107`.
- Hypothèses : `GraphicsDevice.GetRenderTargets()` de MonoGame rend un nouveau tableau à chaque appel ; si oui, c'est une allocation par frame contraire à §9.3 et §9.4 (« pas d'allocation pendant le rendu »). La source de MonoGame n'a pas été lue.

### D15 — `view_distance` est exigé par `Load` mais jamais utilisé (complément de D32)
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/CameraComponent.cs:25, 176-178`
- Symbole : `CameraComponent.Load`
- Preuve : `_viewDistance = element["view_distance"].GetSingle(); _viewport = element["viewport"].GetViewPort(); _viewDistance = _viewport.MaxDepth - _viewport.MinDepth;`.
- Faits :
  - Le mécanisme (taille d'écran, distance recalculée, sérialiseur qui réécrit) est consigné par D32 de l'audit des sprites, confirmé ici aux mêmes lignes : je ne le réécris pas.
  - Ce que D32 ne dit pas : la valeur lue ligne 176 est perdue ligne 178, et pourtant la clé est obligatoire. Un fichier sans `view_distance` lève (D5) pour une valeur ignorée.
  - Le commentaire ligne 25 (« distance between the camera and the near far clip plane ») ne correspond pas au calcul (écart entre les deux plans).
- Hypothèses : aucune.

### D16 — Le clone de `Follow2dCameraComponent` suit la cible de l'original
- Gravité : question
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/Follow2dCameraComponent.cs:44-50, 122`
- Symbole : constructeur de copie de `Follow2dCameraComponent`
- Preuve : `Target = other.Target;` ; `ResolveTarget` ne cherche par nom que si `Target == null` (ligne 122).
- Faits : une copie faite après la résolution garde la référence à l'entité suivie par l'original, même dans un autre monde. `CameraTrackComponent`, à l'inverse, ne copie que `Track` et `Clock` (lignes 84-89).
- Hypothèses : les clones viennent en pratique d'un gabarit non résolu, où `Target` est nul. Non vérifié.

## 2. Imitations du matériel PSX

### 2.1 Établies

### P1 — Résolution virtuelle au facteur entier avec bandes noires
- Fichiers : `CasaEngine/Framework/Rendering/VirtualResolutionLayout.cs:46-105`, `VirtualResolutionPresenter.cs:7-12, 124-128`
- Symboles : `VirtualResolutionLayout.Compute`, `Apply`, `ComputePresentation` (`BufferedIntegerFit`), `VirtualResolutionPresenter`
- Preuve :
  - `VirtualResolutionLayout.cs:47` : « Integer-fit layout of a virtual resolution inside a window (ADR-0048) » ;
  - ADR-0048:12 : « A game that wants a fixed logical picture (the Alundra port: 320 x 240) had no engine support » ; ADR-0048:5-6 : « the image keeps the 320 x 240 of the original, enlarged without distortion, ... at a whole factor only ».
- Ce que la feature reproduit : l'image de taille fixe du jeu d'origine, agrandie d'un facteur entier, échantillonnée au point (`PointClamp`), centrée dans des bandes noires.
- Systèmes qui en dépendent : S01 (`VirtualResolutionRuntime`, `ProjectSettings.VirtualResolution`), S24 (UI à l'échelle, `ComputeFill`, ADR-0278), S15 et S18 (images en pixels de conception).
- Piste : le code est générique (ADR-0087:13 cite Godot) ; seule la motivation nomme le portage. Les modes `BufferedFit` et `NativeFit` (ADR-0087, ADR-0300) ne sont pas des imitations.

### 2.2 Hypothèses, à confirmer par l'auteur

### H1 — `PictureScale` pour des pixels non carrés sur un écran de 224 lignes
- Fichiers : `PerspectiveCameraComponent.cs:59-81, 136-151`
- Symbole : `PerspectiveCameraComponent.PictureScale`
- Preuve : ADR-0169:10 : « Some source data describe a camera whose vertical focal length is a fraction of the horizontal one (pixels that are not square). On a 224 line screen, with a fraction of about 0.933 ... ».
- Ce que la feature reproduirait : la projection d'un affichage à pixels non carrés (224 lignes) des données source.
- Systèmes qui en dépendent : S10 (frustum de culling), S15 (sprites enfants de la caméra, ADR-0169 Consequences).
- Piste : ni la PSX ni le jeu ne sont nommés ; « source data » et « 224 lignes » font penser à l'affichage PSX. À confirmer par l'auteur.

### H2 — `PictureOffset`, projection décentrée
- Fichiers : `PerspectiveCameraComponent.cs:42-57, 139-151`
- Symbole : `PerspectiveCameraComponent.PictureOffset`
- Preuve : ADR-0147:24 : « shifts the picture without moving the point of view (off-centre projection) ».
- Ce que la feature reproduirait : un décalage du centre de projection, comme un décalage d'écran de la géométrie d'origine.
- Systèmes qui en dépendent : `PerspectiveCameraSample` (fiche S03), S10.
- Piste : aucune source ne nomme la PSX ; c'est une hypothèse faible.

### H3 — Piste de caméra au rythme des images d'une vidéo MDEC
- Fichiers : `CameraTrackAsset.cs:56, 62-71`, `CameraTrackComponent.cs:10-29, 151-190`
- Symboles : `CameraTrackAsset`, `CameraTrackKey.Frame`, `CameraTrackComponent`
- Preuve :
  - `CameraTrackAsset.cs:56` : « Zero-based frame index, the base of `MdecVideoPlayer.CurrentFrameIndex` » ;
  - ADR-0266, Context : « The poses come with the video data; they are not written by hand » ;
  - la PSX est nommée dans S21, pas ici (`MdecFrameDecoder.cs:11` : « the public psx-spx description of the MDEC »).
- Ce que la feature reproduirait : une caméra 3D posée image par image sur une vidéo, comme les cinématiques du jeu d'origine.
- Systèmes qui en dépendent : S21 (horloge vidéo), S22 (actions de cutscene `PlayCameraTrack`, `StartCameraTrack`).
- Piste : la piste avance avec l'horloge de la vidéo ou avec le temps écoulé (`_time += elapsedTime`, ligne 176), jamais par appel d'`Update` : elle respecte la règle du temps écoulé. Seul le lien avec MDEC est à confirmer.

Aucune feature du périmètre n'avance par frame ou par appel d'`Update` au lieu du temps écoulé. Ce qui a été vérifié : `CameraTrackComponent.Update` (temps), `ViewportCameraNavigation.Fly` et `ComputeFieldOfViewDelta` (`ElapsedSeconds`), `DebugOverlay.RecordDraw` (`deltaSeconds`), `Follow2dCameraComponent` (saut immédiat, sans lissage).

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Recherche d'une entité par nom écrite quatre fois, avec des divergences
- Fichiers et symboles : `Follow2dCameraComponent.ResolveTarget` (`Follow2dCameraComponent.cs:127-137`), `CameraTrackComponent.ResolveClock` (`CameraTrackComponent.cs:296-303`), `CutsceneActionCoroutineFactory.FindEntityByName` (`CutsceneActionCoroutineFactory.cs:1915-1926`), `SteeringAgentComponent` (`SteeringAgentComponent.cs:241-247`).
- Preuve : les quatre parcourent `world.Entities` par index et comparent `entity.Name`.
- Ce qu'ils font en commun : trouver une entité racine du monde par son nom.
- Divergences : les deux caméras sautent `ToBeRemoved`, la cutscene non ; la steering compare en `OrdinalIgnoreCase`, les trois autres en `Ordinal`. Aucune ne cherche dans les entités enfants.
- Qui appelle : `Follow2dCameraComponent.InitializeWithWorld` et `Update` ; `CameraTrackComponent.Play` ; les actions de cutscene ; la steering.
- Systèmes qui en dépendent : S03, S22, S25.
- Piste : `rg` ne trouve pas de recherche par nom dans `World.cs`.

### X2 — Ajustement d'une image dans un rectangle, avec bandes, calculé trois fois
- Fichiers et symboles : `BackBufferPresenter.FitRect` (`BackBufferPresenter.cs:71-82`), `VirtualResolutionLayout.ComputePresentation` en `BufferedFit` (`VirtualResolutionLayout.cs:140-153`), `ViewBackgroundRendererComponent.Flush` (`ViewBackgroundRendererComponent.cs:97-111, 128-134`).
- Preuve : `Math.Min(scaleX, scaleY)` puis centrage (premier) ; `Math.Min(... / virtualWidth, ... / virtualHeight)` puis `FloorHalf` (deuxième) ; rapport d'aspect comparé puis demi-largeur réduite et quad noir (troisième).
- Ce qu'ils font en commun : garder le rapport d'aspect, centrer, laisser des bandes.
- Divergences : troncature `(int)` et `/ 2` (premier) contre `Math.Floor` et `>> 1` (deuxième) ; le troisième en coordonnées normalisées et dessine lui-même ses bandes noires.
- Qui appelle : test seul (premier) ; `VirtualResolutionPresenter.Resize` (deuxième) ; le pipeline, pour une vidéo `view_background` (troisième).
- Systèmes qui en dépendent : S03, S21.
- Piste : le premier est mort (D8).

### X3 — Deux présentateurs qui copient la cible d'une vue dans le back buffer
- Fichiers et symboles : `BackBufferPresenter` et `VirtualResolutionPresenter` (deux `IViewPresenter`).
- Preuve : `BackBufferPresenter.cs:39-49` et `VirtualResolutionPresenter.cs:127-129` : `SpriteBatch.Begin(... BlendState.Opaque ...)`, `Draw(texture, rect, Color.White)`, `End()`.
- Ce qu'ils font en commun : dessiner la cible de la vue dans un rectangle du back buffer.
- Qui appelle : test seul pour le premier ; `RenderPipeline.cs:686, 736, 751` et le runtime de résolution virtuelle pour le second.
- Systèmes qui en dépendent : S03, S01.
- Piste : ADR-0087 a remplacé le premier par le second sans le supprimer. `TexturePresenter` n'est pas un doublon (il ne dessine rien).

### X4 — Sauvegarde et restauration de l'état du GPU écrites à la main, à côté de `GraphicsStateGuard`
- Fichiers et symboles : `VirtualResolutionPresenter.Present` (`VirtualResolutionPresenter.cs:112-116, 131-135`), `ViewBackgroundRendererComponent.Flush` (`ViewBackgroundRendererComponent.cs:113-145`), `RenderPipeline.PresentWithWindowFeedback` (`RenderPipeline.cs:740-744`), contre `GraphicsStateGuard` et `GraphicsStateSnapshot`.
- Preuve : `var previousBlend = graphicsDevice.BlendState; ... graphicsDevice.BlendState = previousBlend;` dans les trois ; `GraphicsStateSnapshot.Capture` lit les mêmes états (lignes 24-36).
- Ce qu'ils font en commun : remettre blend, depth, rasterizer et sampler 0 (et le viewport pour deux d'entre eux).
- Qui appelle : le pipeline pour les trois ; `GraphicsStateGuard` est utilisé par `RenderPipeline.cs:454` et neuf overlays.
- Systèmes qui en dépendent : S03, S10, S21.
- Piste : la version à la main n'alloue rien ; `GraphicsStateGuard` lit les render targets (D14). C'est peut-être un choix.

### X5 — Convention lacet et tangage écrite deux fois
- Fichiers et symboles : `OrbitCameraComponent.ComputeOrientation` (`OrbitCameraComponent.cs:163-171`, par quaternions) et `ViewportCameraNavigation.ComputeForward` (`ViewportCameraNavigation.cs:319-339`, par trigonométrie) ; l'inverse est dans `OrbitCameraComponent.SetCamera` (lignes 136-148).
- Preuve : doc `OrbitCameraComponent.cs:88-89` « (sin Yaw cos Pitch, sin Pitch, -cos Yaw cos Pitch) for Y up » ; `ViewportCameraNavigation.cs:322` : `new Vector3(MathF.Sin(yaw) * cosPitch, MathF.Sin(pitch), -MathF.Cos(yaw) * cosPitch)`.
- Ce qu'ils font en commun : la direction de vue pour un lacet, un tangage et un axe haut ; le quart de tour pour Z haut est écrit deux fois (lignes 27 et 168-170, contre 332-336).
- Qui appelle : `ApplyToCamera` et `Direction` pour le premier ; l'éditeur, `ScriptArcBallCamera` et `ViewportCameraState.Eye` pour le second.
- Systèmes qui en dépendent : S03, S29, S07.
- Piste : des tests verrouillent l'accord (`ViewportCameraNavigationUpAxisTests.cs:276, 290`, `OrbitCameraPlacementTests.cs`), lus par leur nom seulement.

### X6 — Sélection des vues du back buffer recopiée
- Fichiers et symboles : `ViewManager.ApplyBackBufferLayout` (`ViewManager.cs:85-90`) et `CasaEngineGame.OnScreenResized` (`CasaEngineGame.cs:338-347`).
- Preuve : `var bbViews = new List<RenderView>(); foreach (var v in ...) if (v.Surface is BackBufferSurface) bbViews.Add(v);` dans les deux.
- Ce qu'ils font en commun : filtrer les vues dessinées dans le back buffer.
- Qui appelle : le second appelle le premier (ligne 368), qui refait le filtre.
- Systèmes qui en dépendent : S01, S03.
- Piste : appelé au redimensionnement, pas par frame.

### X7 — Vue « inverse du transform » et son cache recopiés dans les deux caméras
- Fichiers et symboles : `Camera2dComponent.IsViewOutOfDate` et `ComputeViewMatrix` (`Camera2dComponent.cs:89-107`), `PerspectiveCameraComponent.IsViewOutOfDate` et `ComputeViewMatrix` (`PerspectiveCameraComponent.cs:111-120`).
- Preuve : `return WorldMatrixNoScale != _viewWorldMatrix;` puis `_viewWorldMatrix = WorldMatrixNoScale; ... Matrix.Invert(...)` dans les deux, avec le même champ privé `_viewWorldMatrix`.
- Ce qu'ils font en commun : la vue est l'inverse du transform du composant, recalculée quand il change.
- Qui appelle : `CameraComponent.ViewMatrix` (lignes 29-41).
- Systèmes qui en dépendent : S03.
- Piste : la 2D ajoute l'accrochage à la grille (lignes 99-104) ; le reste pourrait vivre dans la base.

### 3.2 Candidats

### C1 — `ActiveCameraSearch` et `Entity.GetComponent<T>`
- Fichiers et symboles : `ActiveCameraSearch.FindInEntity` et `FindInSceneTree` (`ActiveCameraSearch.cs:30-94`), `Entity.GetComponent<T>` (`Entity.cs:945-969`).
- Preuve : les deux descendent l'arbre des `SceneComponent` par `Children[index]`.
- Ce qu'ils font en commun : trouver une caméra dans une entité.
- Différence : `ActiveCameraSearch` filtre sur `IsActiveInWorld` et descend dans les entités enfants.
- Qui appelle : le gestionnaire de jeu pour le premier (ADR-0260) ; tous les comportements de caméra pour le second.
- Systèmes qui en dépendent : S01, S02, S03.
- Piste : besoins différents ; à trancher par l'auteur.

### C2 — Deux pools de render targets
- Fichiers et symboles : `RenderTargetPool` (`RenderTargetPool.cs:18-21`) et `CasaRenderTargetPool` (`CasaEngine/Framework/UI/Backend/MonoGame/CasaRenderTargetPool.cs:15, 20`).
- Preuve : `Dictionary<(int, int, SurfaceFormat, DepthFormat), Queue<RenderTarget2D>>` contre `Dictionary<CasaRenderTargetPoolKey, Stack<RenderTarget2D>>` (lignes vues par `rg`).
- Ce qu'ils font en commun : réutiliser des `RenderTarget2D` par taille.
- Qui appelle : `RenderTargetSurface`, `RenderPipeline` pour le premier ; `CasaMaskClipExecutor.cs:39, 85` pour le second.
- Systèmes qui en dépendent : S03, S10, S24.
- Piste : `CasaRenderTargetPool` n'est pas lu au-delà de ses déclarations.

### C3 — Mise en page des vues partagées faite à la main par des démos
- Fichiers et symboles : `ViewManager.ApplyBackBufferLayout` contre `SplitScreenDemo.cs:179-183` et `ViewManagerSandbox.cs:178`, qui appellent `OnScreenResized` sur chaque caméra avec des rectangles calculés eux-mêmes.
- Preuve : `_cameras[i].OnScreenResized(rects[i].Width, rects[i].Height);` (`ViewManagerSandbox.cs:178`).
- Ce qu'ils font en commun : poser les rectangles des vues et la taille de leurs caméras.
- Qui appelle : les démos ; `CasaEngineGame.OnScreenResized` pour le premier.
- Systèmes qui en dépendent : S33.
- Piste : démos non lues au-delà de ces lignes.

## 4. Réponses aux points de la fiche S03

1. Fonctionnalité partielle `BackBufferPresenter.cs:43-46` (branche vide) : confirmé. Voir D3 : les bandes ne sont pas dessinées, `LetterboxColor` n'est pas lu, et le mode `Fill` déborde.
2. Doublon candidat « trois implémentations de `IViewPresenter` » : confirmé en partie. `BackBufferPresenter` et `VirtualResolutionPresenter` font le même travail (X3). `TexturePresenter` est écarté : il ne dessine rien, il expose la texture (`TexturePresenter.cs:24-27`).
3. « Mentions PSX ou décompilation établies : rien » : contredit. ADR-0048 nomme le portage d'Alundra et l'image du jeu d'origine (P1). Aucune mention dans le code du périmètre (`rg -i "psx|playstation|alundra|decompil|original"` sans résultat).
4. « Soupçons d'imitation PSX : rien » : trois hypothèses ajoutées, H1 à H3.
5. `CameraTrackAsset` (« corps non lu ») : lu en entier. Lecture validée, erreurs avec contexte, échantillonnage sans allocation. Aucun défaut propre.
6. `ViewportCameraNavigation` (« nom seul ») : lu en entier. Voir X5 et D11. Aucun défaut de calcul trouvé (vecteur droit vérifié à la main pour Y et Z haut).
7. `ViewBackgroundRendererComponent`, « composant MonoGame, pas un composant d'entité (à confirmer) » : confirmé, `DrawableGameComponent, IViewFlushableRenderer` (ligne 19). Il restaure ses états (lignes 113-145). Rattachement : voir section 5.
8. `Camera2dComponent` et `PerspectiveCameraComponent` (« base non vérifiée ») : les deux dérivent de `CameraComponent` (`Camera2dComponent.cs:20`, `PerspectiveCameraComponent.cs:16`). `CameraTrackComponent`, `Follow2dCameraComponent` et `OrbitCameraComponent` dérivent d'`EntityComponent` (lignes 32, 19, 22). `rg ":\s*(CameraComponent|...)"` ne trouve pas d'autre dérivé.
9. `CameraTrackComponent.cs` (« non lu ») : lu en entier. Aucun défaut ; l'ordre des plans proche et lointain est géré (lignes 251-261).
10. Types non ouverts ou lus par signature (`ColorSpace`, `GraphicsStateGuard`, `GraphicsStateSnapshot`, `RenderTargetSurface`, `RenderTargetHost`, `BackBufferHost`, `BackBufferSurface`, `DefaultUICompositionService`, `SplitScreenLayout`, `VirtualResolutionLayout`) : tous lus. Voir D1, D2, D8, D14, X4. `ColorSpace` relève de S10 ou S12 (section 5).
11. Outil d'éditeur : rien de propre à S03, confirmé. `ViewportCameraNavigation` est partagé avec la navigation de l'éditeur (S29), d'après sa doc (ligne 149-150).
12. Marqueurs (TODO, FIXME, HACK, `Obsolete`, `NotImplemented`) : aucun dans le périmètre (`rg` sur `Scene/Cameras`, `*Camera*.cs` et `Rendering/*.cs`).
13. Constat D32 de l'audit des sprites : confirmé aux lignes citées (`CameraComponent.cs:107-108, 159-160, 176-178`). Je ne le réécris pas. Complément en D15 : la valeur lue est perdue, mais la clé est exigée.
14. Démos et tests : les tests existent sans dossier dédié, répartis par nom dans `CasaEngine.Tests` (par exemple `Camera2dComponentTests.cs`, `CameraTrackAssetTests.cs`, `ViewportCameraNavigationTests.cs`, `PixelPerfectDiagnosticsTests.cs`, `VirtualResolutionLayoutTests.cs`, `ViewCameraRebindingTests.cs`) ; noms seuls, lus comme preuve d'usage seulement.

## 5. Rattachements (P21)

- `ActiveCameraSearch` (`CasaEngine/Framework/Application/`, S01) : irait en S03. Il choisit la caméra d'une vue (ADR-0260, doc lignes 6-11) et ne sert qu'à cela.
- `ScriptArcBallCamera` (`CasaEngine/Framework/Scripting/`, S07) : comportement de caméra (doc lignes 13-20) bâti sur `ViewportCameraNavigation` et `OrbitCameraComponent`. Irait en S03.
- `ViewBackgroundRendererComponent` : renderer de la vidéo `view_background`. Son seul fournisseur est `VideoSpriteComponent.TrySubmitBackground` (`VideoSpriteComponent.cs:191`), son lecteur `StaticMeshRendererComponent.cs:319` (`SkipSky`). Il irait en S21 ou en S10.
- `ColorSpace` : conversion du pipeline de couleur linéaire (ADR-0106, doc lignes 6-9), sans lien avec les vues. Irait en S10 ou S12.
- `GraphicsStateGuard` et `GraphicsStateSnapshot` : utilitaires d'état du GPU, utilisés par le pipeline et par neuf overlays (S10, S24, S29). Ils iraient en S10 ou en S27.
- `CameraTrackAssetLoader` (`Assets/Loaders/`) et les actions `PlayCameraTrackCutsceneActionData`, `StartCameraTrackCutsceneActionData` (`Cutscenes/`) : noms seuls ; ils restent en S09 et S22, mais dépendent de S03.
- `VirtualResolutionRuntime` et `DefaultRuntimeViewBootstrapper` (`Application/`) posent la taille des caméras des vues (`VirtualResolutionRuntime.cs:37, 52, 84`, `DefaultRuntimeViewBootstrapper.cs:117`, lignes vues par `rg`) : à examiner pour S03 ; non lus.

## 6. Limites de lecture

- `RenderPipeline.cs` n'est lu qu'aux lignes 380-459, 650-760 et 1410-1452. Vu en passant, pour S10 : lignes 384-386, `views.Where(v => ...).Concat(views.Where(...))` à chaque frame (LINQ et lambdas dans un chemin chaud).
- Démos (`SplitScreenDemo`, `RenderToTextureDemo`, `WorldResumeDemo`, `ViewManagerSandbox`, `HelloWorldDemo`) et projets (`PerspectiveCameraSample`, `BufferedResolutionSample`, `VideoCameraTrackSample`) : non lus, sauf les lignes citées par `rg`.
- Tests : noms de fichiers seulement, aucun test relu.
- Sources de MonoGame et de Newtonsoft non lues : D5 (type d'exception, champ de vision ≥ π) et D14 (allocation de `GetRenderTargets`) restent des hypothèses.
- `GameManager` (rebranchement de caméra ADR-0260), `VirtualResolutionRuntime`, `DefaultRuntimeViewBootstrapper`, `InputRouter` : non lus.
- Hôtes de l'éditeur (`MguiViewportViewHost`, `PreviewHost`) : non lus ; leur largeur n'est pas vérifiée pour D2.
- Appelants cherchés par `rg` seulement (D2, D6, D7, D8, D12) ; ni Serena ni CodeGraph n'ont servi. L'absence d'un appelant dans `rg` n'est pas une preuve absolue.
- La recherche de `viewport.x` non nul dans les mondes (D13) est incomplète : le JSON est sur plusieurs lignes.
- Aucun build, aucun test, aucun lancement.

## 7. Décompte

- Défauts (D) : 16 (2 bloquants, 3 majeurs, 7 mineurs, 4 questions)
- Imitations PSX établies (P) : 1
- Hypothèses PSX (H) : 3
- Doublons constatés (X) : 7
- Doublons candidats (C) : 3
- Défauts ajoutés le 2026-12-23, partie 8 (D17 à D20) : 4 (2 mineurs, 2 questions)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.6), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `766750000`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D17 — La vue par défaut ignore les caméras des entités enfants et ne regarde pas si la caméra est active
- Gravité : mineur (résultat différent de la recherche d'ADR-0260 sur le même monde)
- Fichier : `CasaEngine/Framework/Application/DefaultRuntimeViewBootstrapper.cs:51-57`
- Symbole : `DefaultRuntimeViewBootstrapper.BootstrapViews`
- Preuve : `world.Entities.Select(static entity => entity.GetComponent<CameraComponent>()).FirstOrDefault(... != null)`. `Entity.GetComponent` (`Entity.cs:945-971`) ne descend pas dans les entités enfants, et `World.cs:1541` (`ThrowIfChildEntity`) garde les enfants hors de la liste du monde. `ActiveCameraSearch.cs:34, 58-60` descend dans les enfants et filtre sur `IsActiveInWorld`.
- Faits : une caméra posée seulement sur une entité enfant n'est pas trouvée. `World.CreateDefaultCamera` crée alors une caméra et journalise un avertissement. Une caméra inactive d'une entité racine peut être prise. La recherche passe aussi par LINQ et des lambdas, au chargement seulement.
- Hypothèses : aucune.

### D18 — La description de `RenderToTextureDemo` parle d'un quad que la démo ne dessine pas
- Gravité : mineur (texte de démo faux, aucun effet sur le moteur)
- Fichier : `CasaEngine.Demos/Demos/RenderToTextureDemo.cs:42-49, 160-169`
- Symbole : `RenderToTextureDemo.Description`, `Highlights`, `PostDraw`
- Preuve : « that texture is shown on a quad inside the main scene » et « The quad shows the scene… », alors que `PostDraw` fait `sb.Draw(_rtSurface.Texture, dest, Color.White)` au `SpriteBatch`. Le rectangle `border` (ligne 161) est calculé et jamais dessiné.
- Faits : la démo montre une miniature de 128 x 128 en bas à droite, après le pipeline. Son commentaire de classe (lignes 14-22) et la capture le confirment.
- Hypothèses : aucune.

### D19 — Une vue `OnDemand` sur le back buffer n'est pas redessinée et rien ne garde ses pixels
- Gravité : question (le contenu du back buffer entre deux images dépend de MonoGame et du pilote)
- Fichier : `CasaEngine/Framework/Rendering/RenderPipeline.cs:389-394, 692-696`, `CasaEngine.Demos/Demos/ViewManagerSandbox.cs:26, 75-79, 180-201`
- Symbole : `RenderPipeline.Render`, `ViewManagerSandbox`
- Preuve : `if (!ShouldRenderThisFrame(view, deltaSeconds)) continue;`. Aucun code ne recopie ni ne garde le rectangle d'une vue `BackBufferSurface` sautée. Les `Highlights` disent « An on-demand view keeps its last image until you press Space. » et « The render-target count stays stable… », alors que la démo n'a que des `BackBufferSurface` (`_rtSurfaces.Add(null)`).
- Faits : le rédacteur a vu le quadrant `OnDemand` (`dirty=False`) blanc à 3 s et à 8 s.
- Hypothèses : le back buffer n'est pas conservé après `Present` (MonoGame et DXGI, source non lue), donc `OnDemand` et `Throttled` n'ont de sens que sur une cible de rendu.

### D20 — `[InspectorAdvanced]` sur `PictureOffset` et `PictureScale` est sans effet
- Gravité : question (intention à confirmer)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/PerspectiveCameraComponent.cs:47-48, 66-67`
- Symbole : `PerspectiveCameraComponent.PictureOffset`, `PictureScale`
- Preuve : `EditorInspectorOptions.cs:34` ne garde que les propriétés qui passent `IsEditable`. `EditorPropertyRules.cs:37-48` n'accepte pas `Vector2`. `InspectionAttributesTests.cs:20` verrouille pourtant la présence de l'attribut.
- Faits : les deux propriétés n'apparaissent ni dans le groupe « Advanced » ni ailleurs dans l'inspecteur.
- Hypothèses : l'attribut annonce un éditeur `Vector2` qui n'existe pas encore.
