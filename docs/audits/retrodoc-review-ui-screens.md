# Revue du système S24 — Écrans d'UI

- Date : 2026-12-23
- Commit lu : `dc1562793`
- Objet : audit de revue du système S24, Écrans d'UI, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.45). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S24 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Lu à `HEAD` (`dc7a886f7`), en lecture seule. Aucun build ni test lancé, et aucun exécutable démarré.

**Lu en entier** (runtime, `CasaEngine/Framework/UI/`) :
- Fichiers directs (20) : `ScreenStack.cs` (174), `GameScreenManager.cs` (160), `IUIScreen.cs` (46), `UILayer.cs` (23), `UIScreenBase.cs` (59), `XamlUIScreenBase.cs` (242), `UIRoot.cs` (255), `DataDrivenScreen.cs` (1045), `UIScreenActionContext.cs` (66), `UINavigationInput.cs` (410), `ViewRenderHost.cs` (97), `UIScaler.cs` (103), `UIFontRegistry.cs` (185), `ViewMouseViewport.cs` (37), `MguiViewRuntimeFactory.cs` (12), `IUIViewRuntime.cs` (48), `IUIViewRuntimeFactory.cs` (11), `UIViewInputState.cs` (9), `IUIVideoCreationScope.cs` (19), `WorldUIComponent.cs` (134).
- `MGUI/` : `UIScreenAsset.cs` (391), `UIScreenCommandData.cs` (176), `UIScreenLoader.cs` (157).
- Fichiers directs de `Backend/MonoGame/` :
  - `CasaDesktopRuntime.cs` (202), `CasaDrawTransaction.cs` (920), `CasaDrawStateController.cs` (158), `CasaMonoGameRenderInterop.cs` (159) ;
  - `CasaGameRenderHost.cs` (56), `CasaMonoGameBackendBootstrap.cs` (36), `CasaMonoGameBackendOptions.cs` (56), `CasaRenderSurfaceAdapter.cs` (45) ;
  - `CasaRenderTargetPool.cs` (84), `CasaRenderTargetService.cs` (75), `CasaRuntimeBackendServices.cs` (40), `CasaTextureCache.cs` (138) ;
  - `CasaSurfaceTarget.cs` (30), `UiDeviceScissor.cs` (23), `CasaBackBufferSurface.cs` (22).
- `Backend/MonoGame/Assets/` : `CasaUIAssetProvider.cs` (680), `CasaBackendAdapterRegistry.cs` (155), `CasaMonoGameImageResource.cs` (31).
- `Backend/MonoGame/Clipping/` : `CasaClipManager.cs` (91), `CasaMaskClipExecutor.cs` (87), `CasaScissorClipExecutor.cs` (16), `CasaStencilClipExecutor.cs` (78).
- `Backend/MonoGame/Primitives/` : `CasaLegacyShapeRenderer2D.cs` (560), `CasaShapeGeometry.cs` (36), `IShapeRenderer2D.cs` (32).
- Éditeur, partie qui porte les exigences :
  - `CasaEngine.EditorServices/ScreenEditor/Session/` : `UIScreenEditorSession.cs` (220), `UIScreenDocumentFileWriter.cs` (79) ;
  - `CasaEngine.EditorServices/ScreenEditor/Commands/` : `UICommandStack.cs` (94), `AddNodeCommand.cs` (79), `SetPropertyCommand.cs` (33) ;
  - `CasaEngine.EditorServices/ScreenEditor/Xaml/UIScreenValidator.cs` (116).
- Specs : `openspec/specs/screen-editor/spec.md` et `openspec/specs/ui-screen-commands/spec.md`.

**Lu en partie** :
- `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs` (1281 lignes) : l.30-370 et 700-1099 lues. Les l.370-700 et 1100-1281 ne l'ont pas été, dont le dessin de la surcouche.
- `CasaEngine.Editor/GameEditor.cs` : seulement les zones citées :
  - l.2366-2394 et 5396-5451 ;
  - l.5577-5660 et 6699 ;
  - l.6784-6801, 7011, 7066 et 7128-7131 ;
  - l.7507-7542 et 7949-7980 ;
  - l.12000-12175.
- `CasaEngine.EditorServices/ScreenEditor/Commands/DuplicateNodeCommand.cs` : l.35-70.
- `CasaEngine.EditorServices/ScreenEditor/Xaml/UIScreenXamlParser.cs` : l.1-80.
- `CasaEngine.EditorServices/ScreenEditor/Preview/UIScreenDesignTimeDataLoader.cs` : l.40-192.
- `UIScreenPreviewBuilder.cs` : par `rg` seulement.
- `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` : `SaveUIScreenAsset`, l.559-700.
- `CasaEngine.EditorServices/History/EditorHistoryStack.cs` : l.90-108.
- `CasaEngine.Editor/Controls/UIScreenInspectorPanel.cs` (662 lignes) : l.360-395 et 629-661.
- `CasaEngine.Editor/Remote/EditorRemoteScreenCommands.cs` : l.180-312.
- Appelants hors périmètre :
  - `CasaEngine/Engine/CasaEngineGame.cs` : l.633, 766-773 et 912-929 ;
  - `RenderPipeline.cs` : l.454 et 1204-1214 ;
  - `DefaultUICompositionService.cs` et `GameManager.cs` : l.445-462 ;
  - `CutsceneAssetJsonSerializer.cs` : l.610-635 et 885-930 ;
  - `CasaEngine/Core/Serialization/JsonHelper.cs` : l.12-15 ;
  - `CasaEngine/Framework/Assets/AssetLoader.cs` : l.15-23.
- Preuves d'usage MGUI : `MGElement.cs` l.114 et 672-701, `MGWindow.cs` l.1355 et 1646, `MGDesktop.cs` l.1046, `DrawTransaction.cs` l.1124.
- ADR-0081 (en-tête et décision) et ADR-0277 (l.12 et 21).

Non lu : voir §6.

## 1. Défauts de code

### D1 — Rétablir un ajout ou une duplication recrée un autre nœud et détache la suite de l'historique
- Gravité : bloquant (résultat faux, perte de modifications). L'exigence « Commandes d'édition annulables » de `screen-editor` n'est tenue qu'en partie.
- Fichiers :
  - `CasaEngine.EditorServices/ScreenEditor/Commands/AddNodeCommand.cs:39-45` (`AddNodeCommand.Execute`) ;
  - `CasaEngine.EditorServices/ScreenEditor/Commands/DuplicateNodeCommand.cs:43-48` (`DuplicateNodeCommand.Execute`) ;
  - `CasaEngine.EditorServices/History/EditorHistoryStack.cs:93-106` (`Redo`).
- Preuve :
  - `EditorHistoryStack.Redo` : « `entry.Command.Execute();` » (l.101) ;
  - `AddNodeCommand.Execute` : « `_addedNode = UIScreenNodeFactory.Create(_document, _entry, _requestedParent);` » (l.45) ;
  - `DuplicateNodeCommand.Execute` : « `_clone = source.DeepClone();` » (l.48) ;
  - `UIScreenNode` reçoit « `Id = DocumentNodeId.NewId()` » à la construction (l.18).
- Faits :
  - Rétablir rejoue `Execute`, qui fabrique un nouveau nœud avec un nouvel `Id`.
  - Les commandes plus récentes de la pile de rétablissement gardent la référence au premier nœud, désormais détaché. C'est le cas de `SetPropertyCommand`, qui garde `_node` : un `SetPropertyCommand` empilé après l'ajout s'applique, une fois rétabli, à un nœud hors document.
  - `PasteNodeCommand` garde `_nodeToInsert` et ne présente pas ce défaut.
- Hypothèses : la sélection, qui porte sur un `DocumentNodeId`, pointe alors aussi vers un identifiant qui n'est plus dans le document (non vérifié dans le service de sélection).

### D2 — Le rechargement sur changement externe jette les modifications non enregistrées
- Gravité : bloquant (perte de données).
- Fichier : `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs:796-838`, symbole `ReloadFromDisk`.
- Preuve : l.829-830 « `var asset = ReadAssetFromFile(_loadedAssetFilePath); LoadAsset(asset, _loadedAssetFilePath);` ». Le seul filtre est `ShouldReload` (l.810), qui compare les octets du disque à ceux du dernier chargement.
- Faits :
  - Aucune vérification de l'état modifié du document avant `LoadAsset`, et aucune invite.
  - Si un autre programme écrit le XAML pendant que l'écran a des modifications non enregistrées, celles-ci sont remplacées par le contenu du disque.
  - L'historique de `UICommandStack` n'est pas vidé dans le code lu. Ses commandes visent les nœuds de l'ancien document.
- Hypothèses : annuler après un rechargement modifierait des nœuds d'un document qui n'est plus affiché (non vérifié, l.370-700 non lues).

### D3 — L'export PNG ne restaure pas la cible de rendu sur exception, avale l'erreur et n'écrase pas proprement le fichier
- Gravité : majeur (AGENTS.md §9.4, restauration de l'état GPU ; §9.10, exception avalée).
- Fichier : `CasaEngine.Editor/GameEditor.cs:12000-12044`, symbole `ExportPreviewAsPng`.
- Preuve :
  - l.12026-12034 : « `GraphicsDevice.SetRenderTarget(rt);` … `_desktop?.Draw();` … `GraphicsDevice.SetRenderTargets(prevTargets);` », sans `finally` ;
  - l.12036 : « `using var fs = File.OpenWrite(dialog.FileName);` » ;
  - l.12041 : « `System.Diagnostics.Debug.WriteLine($"[ExportPNG] {ex.Message}");` ».
- Faits :
  - Une exception levée dans `_desktop?.Draw()` laisse `rt` lié au device, puis `rt` est disposé par le `using`.
  - L'erreur n'atteint ni le journal de l'éditeur ni l'utilisateur.
  - `File.OpenWrite` ne tronque pas un fichier existant : un ancien fichier plus long garde ses octets de fin.
- Hypothèses :
  - La cible fait `w×h` aux dimensions de `PreviewSurfaceBounds`, mais `_desktop?.Draw()` dessine tout le bureau de l'éditeur aux coordonnées de la fenêtre. Le PNG montrerait donc le coin haut-gauche de l'éditeur plutôt que l'aperçu.
  - Non vérifié en exécution. Si c'est confirmé, le défaut est bloquant (résultat faux).

### D4 — L'aperçu démarre à `preview_resolution`, contrairement à la spec
- Gravité : majeur (contraire à la spec `screen-editor`, exigence « Aperçu runtime »).
- Fichier : `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs:733-740`, symbole `LoadAsset`.
- Preuve :
  - Code : « `if (isNewAsset && asset.PreviewResolution.X > 0 && asset.PreviewResolution.Y > 0) { _previewWidth = asset.PreviewResolution.X;` » ;
  - Spec, `openspec/specs/screen-editor/spec.md:92` : « l'aperçu n'utilise pas le champ `preview_resolution` du descripteur » ;
  - ADR-0277, l.21 : « The preview starts at the asset's `preview_resolution`. ».
- Faits : le code suit l'ADR-0277 et le cite en commentaire (l.733-734). La spec dit le contraire.
- Hypothèses : la spec a été écrite d'après un document antérieur à l'ADR-0277. Il faut que l'auteur tranche quelle source fait foi.

### D5 — Un `UIRoot` disposé reste abonné au jeu et ne libère pas ses ressources GPU
- Gravité : majeur (AGENTS.md §9.2, propriété explicite des objets ; fuite à chaque changement de monde).
- Fichiers et symboles :
  - `CasaEngine/Framework/UI/UIRoot.cs:237-254` (`Dispose`) ;
  - `CasaEngine/Framework/UI/ViewRenderHost.cs:37-38` (constructeur) ;
  - `CasaEngine/Framework/UI/Backend/MonoGame/CasaDesktopRuntime.cs:98-119` ;
  - `CasaTextureCache.cs`.
- Preuve :
  - `ViewRenderHost` : « `_game.PreviewUpdate += (s, e) => PreviewUpdate?.Invoke(s, e);` », jamais désabonné, et la classe n'a pas de `Dispose` ;
  - `CasaDesktopRuntime` abonne des lambdas à `Host.PreviewUpdate` et `Host.EndUpdate`, et n'est pas `IDisposable` ;
  - `UIRoot.Dispose` appelle `ScreenStack.Clear()`, détache les polices et dispose l'AssetProvider. Il ne dispose ni `Runtime`, ni le `SpriteBatch`, ni le `PrimitiveBatch(1024)`, ni le `ContentManager(host,"Content")` créé par `CasaRuntimeBackendServices` ;
  - `CasaTextureCache` ne dispose ses textures que sur `spriteBatch.Disposing`, qui n'arrive donc jamais ;
  - `CasaEngineGame.cs:912-929` crée et dispose un `UIRoot` à chaque ajout ou retrait de vue, y compris au changement de monde (ADR-0087).
- Faits :
  - Chaque `UIRoot` disposé reste atteignable depuis `Game.PreviewUpdate` et `Game.EndUpdate`. Ses gestionnaires continuent d'être appelés à chaque frame.
  - Ses ressources GPU ne sont jamais libérées.
  - Par contraste, `CasaGameRenderHost` se désabonne bien dans son `Dispose`.
- Hypothèses : le `MGDesktop` d'un `UIRoot` mort continue de recevoir `PreviewUpdate` et `EndUpdate`. L'effet visible exact n'a pas été mesuré.

### D6 — `ViewRenderHost.GetMouseState` alloue une closure LINQ à chaque frame
- Gravité : majeur (AGENTS.md §9.3, chemins chauds).
- Fichier : `CasaEngine/Framework/UI/ViewRenderHost.cs:65`, symbole `GetMouseState`.
- Preuve : « `_game.GameManager.ViewManager.Views.FirstOrDefault(v => ReferenceEquals(v.Surface, _surface))` ».
- Faits : la lambda capture `this` (champ `_surface`). Un délégué est donc alloué à chaque appel, et le `FirstOrDefault` LINQ s'exécute à chaque lecture de la souris par MGUI.
- Hypothèses : aucune.

### D7 — Allocations pendant le dessin de l'UI
- Gravité : majeur (AGENTS.md §9.3 et §9.4 « Pas d'allocation pendant le rendu »).
- Fichiers et symboles :
  - `CasaEngine/Framework/UI/Backend/MonoGame/CasaDrawTransaction.cs:643` (`FillQuadrilateralLinearClampCore`) ;
  - `CasaEngine/Framework/UI/Backend/MonoGame/Primitives/CasaLegacyShapeRenderer2D.cs:135-139` (`StrokeCircle`, contexte Primitives) ;
  - `CasaLegacyShapeRenderer2D.cs:212` (`StrokeEllipse`) ;
  - `Clipping/CasaMaskClipExecutor.cs` (push) ;
  - `CasaDrawTransaction.cs:40` (`StrokeAndFillPolygon` de l'interface).
- Preuve :
  - l.643 : `CurrentSettings with { SamplerType = ... }`, appelé par `MGGradientFillBrush.cs:55,187` (MGUI, preuve d'usage) à chaque remplissage de dégradé ;
  - `StrokeCircle` : `Select(...)`, `ToList()`, `SelectConsecutivePairs().ToList()` ;
  - `StrokeEllipse` : `GetEllipseVertices` retourne un nouveau tableau ;
  - le clip masque fait une expression `with` et crée une closure à chaque push ;
  - l.40 : `Vertices.ToList()`.
- Faits : ces allocations se produisent à chaque dessin d'un contrôle qui utilise ces chemins.
- Hypothèses : `CurrentSettings` est un type référence (un `record` de classe), ce qui expliquerait l'allocation par `with`. Si c'est un `record struct`, la l.643 n'alloue pas : le type n'a pas été rouvert pour le confirmer.

### D8 — `CasaUIAssetProvider.TryLoadTexture` avale l'exception sans trace
- Gravité : majeur (AGENTS.md §9.10 « ne jamais avaler une exception en silence »).
- Fichier : `CasaEngine/Framework/UI/Backend/MonoGame/Assets/CasaUIAssetProvider.cs:138-150`, symbole `TryLoadTexture`.
- Preuve : « `catch { texture = null!; return false; }` ».
- Faits : une texture d'UI introuvable ou corrompue renvoie `false` sans rien journaliser, ni le chemin ni la cause.
- Hypothèses : aucune.

### D9 — L'éditeur d'écrans échoue en silence à l'ouverture et à la copie
- Gravité : majeur (AGENTS.md §9.10).
- Fichiers et symboles :
  - `CasaEngine.Editor/GameEditor.cs:7507-7542` (`TryLoadUIScreenAsset`) ;
  - `CasaEngine.Editor/GameEditor.cs:5432-5451` (`TryOpenEditorAsset`) ;
  - `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs:889-899` (`CopyToClipboard`).
- Preuve :
  - `TryLoadUIScreenAsset` : `catch { return false; }`, et retour `false` sans message quand `source_xaml_file` manque ;
  - `TryOpenEditorAsset` ne journalise pas l'échec ;
  - `CopyToClipboard` a un `catch` vide.
- Faits :
  - Un `.uiscreen` illisible, ou un `.screen` refusé (comportement voulu par la spec, l.11), ne laisse aucune trace : l'ouverture ne fait rien.
  - Un échec de copie dans le presse-papiers est muet.
- Hypothèses : aucune.

### D10 — Fermer un écran pendant l'`Update` de la pile fait sauter l'écran suivant, et un commentaire l'ignore
- Gravité : mineur.
- Fichiers et symboles :
  - `CasaEngine/Framework/UI/ScreenStack.cs:153-173` (`Update`) et `ScreenStack.cs:113-123` (`Remove`) ;
  - `CasaEngine/Framework/UI/DataDrivenScreen.cs:415-423` (`StartOnOpenCommand`).
- Preuve :
  - `ScreenStack.Update` : « `for (int i = startIndex; i < _screens.Count; i++) _screens[i].Update(gameTime);` » ;
  - `Remove` retire l'écran de `_screens` ;
  - `UIScreenActionContext` est câblé avec `CloseScreen = view.RemoveScreen` (`GameManager.cs:445-462`).
- Faits :
  - Une commande `close_screen` exécutée dans l'`Update` d'un écran retire cet écran pendant la boucle. Les index se décalent, et l'écran qui le suivait n'est pas mis à jour pendant cette frame.
  - Le commentaire de `StartOnOpenCommand` affirme qu'un écran ouvert par `open_screen` reçoit sa première update dans la même frame. C'est faux quand la même liste ferme ensuite l'ouvreur.
- Hypothèses : l'effet est limité à une frame de retard.

### D11 — La documentation de l'ordre et des couches contredit le code
- Gravité : mineur.
- Fichiers :
  - `CasaEngine/Framework/UI/ScreenStack.cs:8,10` ;
  - `CasaEngine/Framework/UI/UILayer.cs:4-5` ;
  - `CasaEngine/Framework/UI/IUIScreen.cs` (`Layer`) ;
  - `CasaEngine/Framework/UI/UIRoot.cs:225` (`PushScreen`).
- Preuve :
  - `ScreenStack.cs:8` : « topmost (drawn last, updated first) », alors qu'`Update` (l.153-173) va du bas vers le haut ;
  - `ScreenStack.cs:10` attribue la règle modale à `IsModal`, alors que le code utilise `BlocksViewsBelow` ;
  - `UILayer.cs:4-5` : « Screens on higher layers are drawn on top of and updated before lower ones » ;
  - `UIRoot.PushScreen`, l.225 : « at its declared layer ».
- Faits : aucun code ne lit `Layer` (recherche `rg`). L'ordre est celui de l'empilement.
- Hypothèses : aucune.

### D12 — `GameScreenManager.TransitionTo` dépile le sommet quel que soit l'écran de l'état
- Gravité : mineur (code sans appelant).
- Fichier : `CasaEngine/Framework/UI/GameScreenManager.cs:92-121`.
- Preuve : `uiView.PopScreen()` est appelé sans comparer le sommet à l'écran de l'état courant.
- Faits :
  - `TransitionTo`, `RegisterFactory` et `ClearState` n'ont aucun appelant (recherche `rg`).
  - Seuls `PushScreenToActiveView` et `RemoveScreenFromActiveView` sont appelés, dans `DemosGame.cs:386,396` et dans les scripts RPGDemo.
  - `ResolveViews` alloue une liste.
- Hypothèses : aucune.

### D13 — `ScreenStack.Push` accepte un écran déjà empilé ou déjà disposé
- Gravité : mineur (AGENTS.md §9.10 « Échouer tôt sur un usage développeur invalide »).
- Fichier : `CasaEngine/Framework/UI/ScreenStack.cs:65-79`.
- Preuve : aucun test d'appartenance ni d'état disposé avant l'ajout à `_screens`.
- Faits : le même écran peut figurer deux fois dans la pile. Il serait alors mis à jour et dessiné deux fois par frame.
- Hypothèses : aucune.

### D14 — `TryResolveImage` n'a pas de cache et ses listes de détention grossissent à chaque appel
- Gravité : mineur.
- Fichier : `CasaEngine/Framework/UI/Backend/MonoGame/Assets/CasaUIAssetProvider.cs:157-216` (`TryResolveImage`) et l.33-35 (commentaire).
- Preuve :
  - chaque appel ajoute à `_heldSprites` et à `_heldSpriteData` ;
  - le commentaire l.33-35 parle du « same cache-per-sprite-id path as TryResolveImage », alors que la méthode n'a pas de cache.
- Faits :
  - Résoudre plusieurs fois la même image accumule des détentions, libérées seulement au `Dispose` du provider.
  - Le commentaire contredit le code.
- Hypothèses : MGUI résout les images au chargement et non par frame. Le nombre d'appels réels n'a pas été mesuré.

### D15 — Les champs de base de `UIScreenAsset` sont lus sans contrôle de type
- Gravité : mineur.
- Fichiers : `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs:84-107` (`Load`) et `CasaEngine/Core/Serialization/JsonHelper.cs:12-15`.
- Preuve :
  - `GetString` vaut « `return element.Value<string>();` » ;
  - `source_xaml_file`, `theme_name` et `resource_files` passent par `GetString` ou `Value<string>`.
  - Par contraste, les champs pilotés par les données passent par `CommandFormatErrors`, qui signale les erreurs de format.
- Faits :
  - Une valeur d'un type inattendu, un objet par exemple, lève une exception au lieu d'une erreur nommant le champ.
  - `AssetLoader.cs:18-20` la journalise avec le nom de fichier (« `Can't load asset {fileName}` »), sans le nom du champ.
- Hypothèses : aucune.

### D16 — `UIFontRegistry` garde une police disposée tant qu'elle a des détenteurs
- Gravité : mineur.
- Fichier : `CasaEngine/Framework/UI/UIFontRegistry.cs`, symbole `OnFontDisposed`.
- Preuve : `OnFontDisposed` laisse en place l'entrée dont `Holders > 0`.
- Faits : un détenteur suivant peut recevoir une police disposée.
- Hypothèses : en pratique, la police n'est disposée qu'à la fermeture. Non vérifié.

### D17 — Marqueurs `TODO` périmés dans `CasaDrawTransaction`
- Gravité : mineur.
- Fichier : `CasaEngine/Framework/UI/Backend/MonoGame/CasaDrawTransaction.cs:18,464`.
- Preuve :
  - l.18 « `//TODO: Maybe a 'SetEffect'/'SetEffectTemporary'?` », alors que l.20 dit que `SetEffect` est implémenté et qu'il l'est aux l.830-835 ;
  - l.464 « `//TODO: StrokeAndFillEllipse StrokeEllipse FillEllipse` », alors que les ellipses sont implémentées aux l.467-476.
- Faits : les deux commentaires sont faux.
- Hypothèses : aucune.

### D18 — `UIRoot.InputState` recalcule trois parcours `Any` à chaque accès
- Gravité : mineur.
- Fichier : `CasaEngine/Framework/UI/UIRoot.cs:52-55` (`IsPointerOverUI`, `IsPointerCaptured`).
- Preuve :
  - `Desktop.Windows.Any(...)` porte sur une `List<MGWindow>` (`MGDesktop.cs:1046`, MGUI) ;
  - la propriété est lue par `InputRouter.cs:368-463`.
- Faits : le parcours LINQ est refait à chaque lecture, plusieurs fois par frame.
- Hypothèses : l'allocation dépend du chemin interne de `Enumerable.Any` en .NET 9 (énumérateur encapsulé ou parcours par span) ; la règle du §9.3 interdit LINQ ici dans tous les cas. Les lambdas n'ont pas été rouvertes pour vérifier si elles capturent.

### D19 — `UIRoot.UIScale` n'a aucun lecteur
- Gravité : mineur.
- Fichier : `CasaEngine/Framework/UI/UIRoot.cs`, symbole `UIScale`.
- Preuve : aucun lecteur trouvé par `rg`.
- Faits : la propriété est publique et sans effet.
- Hypothèses : aucune.

### D20 — `UIRoot.Dispose` cache les écrans sans les disposer
- Gravité : mineur.
- Fichiers : `CasaEngine/Framework/UI/UIRoot.cs:237-254` et `ScreenStack.Clear`.
- Preuve : `ScreenStack.Clear()` ne fait que `Hide` sur chaque écran.
- Faits :
  - Un `XamlUIScreenBase` non piloté par les données garde ses data bindings et son `_assetHandle` (libérés seulement par `XamlUIScreenBase.Dispose`), sauf si l'appelant le dispose.
  - `DataDrivenScreen.Hide` (l.276-322) fait une partie du nettoyage.
- Hypothèses : la propriété des écrans revient à l'appelant qui les a créés. Aucun document ne le dit.

### D21 — Paramètre d'effet résolu par nom à chaque dessin texturé
- Gravité : mineur.
- Fichier : `CasaEngine/Framework/UI/Backend/MonoGame/CasaDrawTransaction.cs:620-621` (`DrawTexturedTriangleList`).
- Preuve : `effect.Parameters[string]`.
- Faits : une recherche par chaîne dans la collection de paramètres à chaque appel, sans `EffectParameter` mis en cache.
- Hypothèses : aucune.

### D22 — Le message d'erreur du chargeur nomme une clé qui n'existe pas
- Gravité : mineur.
- Fichier : `CasaEngine/Framework/UI/MGUI/UIScreenLoader.cs:116` (`ResolveSourceXamlPath`).
- Preuve : le message nomme 'SourceXamlFile', alors que la clé JSON est `source_xaml_file` (`UIScreenAsset.Load`).
- Faits : l'auteur d'un `.uiscreen` reçoit un nom de champ qu'il ne trouvera pas dans son fichier.
- Hypothèses : aucune.

### D23 — Ni le backend ni le compositeur ne restaurent l'état du device entre l'UI et les overlays post-UI
- Gravité : question.
- Fichiers :
  - `CasaEngine/Framework/UI/Backend/MonoGame/CasaDrawTransaction.cs:910-920` (`Dispose`) et doc de `Rearm` (l.119) ;
  - `DefaultUICompositionService.cs` ;
  - `RenderPipeline.cs:454`.
- Preuve :
  - doc de `Rearm` : « What the previous use left on the GraphicsDevice … stays » ;
  - `Dispose` termine le batch sans restaurer l'état ;
  - `RenderPipeline.cs:454` : « `using var guard = new GraphicsStateGuard(_graphicsDevice);` » couvre la composition (l.1204-1214) ;
  - `CasaEngineGame.cs:766-773` garde aussi l'UI de fenêtre.
- Faits :
  - L'état est restauré par les appelants, à la sortie de la composition. Les clips scissor sont bien restaurés en push/pop (`CasaDrawTransaction.cs:742-791`).
  - Dans `DefaultUICompositionService`, les overlays post-UI s'exécutent après l'UI, dans le même garde, et héritent de l'état laissé par l'UI.
- Question pour l'auteur : la restauration de l'état est-elle voulue au niveau de l'appelant (garde unique), ou chaque passe doit-elle laisser un état propre (§9.4) ?

### D24 — L'éditeur d'écrans n'écrit jamais l'enveloppe, et un champ rejeté à la lecture disparaîtrait à l'écriture
- Gravité : question.
- Fichiers :
  - `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs:331-358` (`TrySaveDocument`) ;
  - `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:559-700` (`SaveUIScreenAsset`) ;
  - `UIScreenAsset.LoadCommandFields`.
- Preuve :
  - `TrySaveDocument` n'écrit que le XAML, par `UIScreenDocumentFileWriter` ;
  - `SaveUIScreenAsset` écrit ce que contient l'objet `UIScreenAsset` ;
  - un champ en erreur de format est consigné dans `CommandFormatErrors` et n'est pas gardé tel quel. Seules les actions de type inconnu sont conservées par `UnknownData = DeepClone` (`UIScreenAsset.cs:290`).
- Faits :
  - L'exigence « Champs d'écran piloté par les données conservés » est tenue par le sérialiseur.
  - Aucun chemin de l'éditeur d'écrans ne l'appelle dans le code lu.
- Question pour l'auteur : quel chemin écrit le `.uiscreen`, et la perte d'un champ mal formé à la réécriture est-elle acceptée ?

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture.
- Recherche faite : `rg "PSX|PlayStation|Alundra|decompil"` sur `CasaEngine/Framework/UI/`, sans résultat.
- Lecture faite de tous les fichiers du runtime.

### 2.2 Hypothèses, à confirmer par l'auteur

Aucune relevée à la lecture.
- Recherche faite : `rg "frame"` sur `CasaEngine/Framework/UI/`, et lecture des chemins de temps.
- La répétition de `UINavigationInput` et les fondus de `DataDrivenScreen` (`fade_screen` en secondes, `ReadSeconds`) avancent au `TimeSpan` ou au temps écoulé.
- `ApplyDefaultFocus` interroge à chaque frame, mais c'est une attente d'état, pas une avance par frame.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Quatre résolutions du chemin XAML source, qui divergent
- Fichiers et symboles :
  - `CasaEngine/Framework/UI/MGUI/UIScreenLoader.cs:112-156` (`ResolveSourceXamlPath`) ;
  - `CasaEngine.EditorServices/ScreenEditor/Session/UIScreenEditorSession.cs:197-220` (`ResolveSourceXamlPath`) ;
  - `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs:975-1009` (`ResolveSourceXamlPath`) ;
  - la résolution du fichier de données de conception dans `UIScreenDesignTimeDataLoader.cs` (l.40-192).
- Preuve :
  - `UIScreenLoader` essaie un chemin absolu, puis relatif à l'asset, puis au projet (`ResolveProjectPath`), en testant l'existence ;
  - la copie de la session ne teste pas l'existence ;
  - la copie du panneau utilise `EngineEnvironment.ProjectPath` sans le résoudre.
- Systèmes qui en dépendent :
  - S24, runtime (`XamlUIScreenBase`, `DataDrivenScreen`) ;
  - éditeur d'écrans (aperçu, session).
- Piste : une seule résolution partagée, à placer côté runtime et appelée par l'éditeur.

### X2 — Trois lectures de l'enveloppe `.uiscreen` dans l'éditeur
- Fichiers et symboles :
  - `UIScreenEditorSession` (ouverture) ;
  - `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs:961-973` (`ReadAssetFromFile`) ;
  - `CasaEngine.Editor/GameEditor.cs:7507-7542` (`TryLoadUIScreenAsset`).
- Preuve : chacune lit le JSON et construit un `UIScreenAsset`. Seule `TryLoadUIScreenAsset` refuse en silence l'absence de `source_xaml_file`.
- Systèmes qui en dépendent : éditeur d'écrans.
- Piste : passer partout par le chargeur d'assets existant.

### X3 — `UIScreenEditorSession` et `UIScreenPreviewPanel` portent tous deux l'ouverture d'un écran
- Fichiers : `CasaEngine.EditorServices/ScreenEditor/Session/UIScreenEditorSession.cs` et `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs`.
- Preuve : la session n'a aucun appelant en production, seulement des tests (recherche `rg`). Le panneau refait la lecture, la résolution et le chargement (l.720-774).
- Systèmes qui en dépendent : éditeur d'écrans, `CasaEngine.Tests/ScreenEditor/`.
- Piste : le panneau pourrait s'appuyer sur la session, côté `EditorServices` selon la règle `editor-mgui`.

### X4 — Deux validations des propriétés du document
- Fichiers et symboles :
  - `CasaEngine.EditorServices/ScreenEditor/Xaml/UIScreenValidator.cs` (`ValidateValue`) ;
  - `CasaEngine.Editor/Controls/UIScreenInspectorPanel.cs:629-661` (`Validate`, appelée l.368).
- Preuve :
  - `UIScreenValidator` n'a aucun appelant dans l'éditeur (recherche `rg`), seulement dans les tests ;
  - l'inspecteur valide avec sa propre copie.
- Systèmes qui en dépendent : éditeur d'écrans. La spec cite `UIScreenValidator` comme source (`screen-editor/spec.md:83`).
- Piste : faire appeler `UIScreenValidator` par l'inspecteur.

### X5 — `ReadEnum` et `ReadColor` dupliqués entre l'enveloppe d'écran et la cutscene
- Fichiers et symboles :
  - `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs:315-330` (`ReadEnum`) et l.333-359 (`ReadColor`) ;
  - `CutsceneAssetJsonSerializer.cs:610-635` et 885-930.
- Preuve : `UIScreenAsset.ReadColor` teste `JValue { Value: >= 0L and <= 255L }`, alors que la copie de la cutscene passe par `TryGetInteger`.
- Systèmes qui en dépendent : S24 (écrans) et le système des cutscenes.
- Piste : un lecteur commun dans `CasaEngine/Core/Serialization`.

### X6 — `GetCircleVertices` et `GetEllipseVertices` font le même calcul
- Fichier : `CasaEngine/Framework/UI/Backend/MonoGame/Primitives/CasaShapeGeometry.cs` (36 lignes).
- Preuve : les deux échantillonnent un contour paramétrique. Le cercle est l'ellipse à rayons égaux.
- Systèmes qui en dépendent : `CasaLegacyShapeRenderer2D` (S24).
- Piste : faire du cercle un appel de l'ellipse, avec un tampon réutilisé (voir D7).

### 3.2 Candidats

### C1 — `CasaDrawTransaction` et le `DrawTransaction` de MGUI
- Fichiers :
  - `CasaEngine/Framework/UI/Backend/MonoGame/CasaDrawTransaction.cs` (920 lignes) ;
  - `MGUI/MGUI.MonoGame.Integration/Rendering/DrawTransaction.cs`.
- Preuve : même message d'erreur au l.1124 de la copie de MGUI. Les deux implémentent la transaction de dessin MonoGame.
- Systèmes qui en dépendent : S24, MGUI.
- Piste : comparer les deux corps pour savoir si CasaEngine garde une copie divergente.

### C2 — `fade_screen` de l'UI et `FadeScreenFrames` de la cutscene
- Fichiers : `DataDrivenScreen.cs` (`CheckFade`, l.508-521, durée en secondes) et le fondu de cutscene (`FadeScreenFrames`, durée en frames).
- Preuve : deux fondus plein écran, avec des unités différentes.
- Systèmes qui en dépendent : S24 et le système des cutscenes.
- Piste : vérifier s'ils dessinent par le même chemin. L'unité en frames relève du système des cutscenes.

### C3 — `CasaLegacyShapeRenderer2D` et `CasaAposShapeRenderer2D`
- Fichiers :
  - `CasaEngine/Framework/UI/Backend/MonoGame/Primitives/CasaLegacyShapeRenderer2D.cs` ;
  - `CasaEngine.AposShapes/Framework/UI/Backend/MonoGame/Primitives/CasaAposShapeRenderer2D.cs`.
- Preuve : les deux implémentent `IShapeRenderer2D`. `CasaMonoGameBackendOptions.CreateAposShapeRendererFactory` crée le second par réflexion et n'a aucun appelant (recherche `rg`).
- Systèmes qui en dépendent : S24.
- Piste : demander à l'auteur si le backend Apos est encore visé. Le corps du second n'a pas été lu.

## 4. Réponses aux points de la fiche S24

1. **Le « 20e fichier direct » non nommé.** Les 20 fichiers directs sont listés au §1 du périmètre. Trois n'étaient pas nommés par la fiche : `IUIViewRuntimeFactory.cs`, `UIViewInputState.cs` et `IUIVideoCreationScope.cs`. Tous trois ont été lus.
2. **`CasaDrawTransaction.cs:18`, TODO `SetEffect`** : confirmé périmé, voir D17.
3. **`CasaDrawTransaction.cs:464`, TODO ellipses** : écarté. Les ellipses sont implémentées (l.467-476), et le TODO est périmé (D17).
4. **`CasaDrawTransaction.cs:531, 548, 586, 640`, `NotImplementedException`** : ce sont des gardes sur `CullMode`, pas des stubs. Elles sont inaccessibles avec les rasterizers de la table, qui sont tous en `CullMode.None`.
5. **`CasaClipManager.cs:57`, `NotSupportedException`** : branche par défaut pour un backend de clipping non installé. C'est une garde et non une fonction manquante.
6. **Gardes `_ => throw`** dans `CasaDrawStateController`, `CasaMonoGameRenderInterop` et `CasaLegacyShapeRenderer2D` : confirmées comme branches de repli sur valeur inconnue.
7. **`CasaBackendAdapterRegistry.cs:126, 145`** : confirmé, rejet d'un adaptateur inconnu.
8. **Aucun `[Obsolete]`** : confirmé (recherche `rg`).
9. **Mentions PSX établies** : aucune, confirmé (voir §2.1).
10. **Soupçons d'imitation PSX et usages de frames** : cherchés. Aucun (voir §2.2).
11. **Doublon `ScreenStack` / `GameScreenManager`** : écarté. `GameScreenManager` est une façade par vue qui délègue à la `ScreenStack` de l'`UIRoot` actif. Sa partie machine à états (`RegisterFactory`, `TransitionTo`, `ClearState`) est morte et fausse (D12).
12. **Doublon `CasaShapeGeometry` / `CasaLegacyShapeRenderer2D`** : écarté. Le renderer délègue sa géométrie à `CasaShapeGeometry`. Le seul doublon interne est X6.
13. **Doublon `UIScreenHierarchyPanel` / `EntityAssetHierarchyPanel`** : laissé ouvert, aucun des deux n'a été lu.
14. **Undo/redo « non vérifié »** : vérifié. `UICommandStack` repose sur `EditorHistoryStack`, et les raccourcis sont à `GameEditor.cs:7949-7980` (Ctrl+Z ; Ctrl+Y et Ctrl+Shift+Z ; Ctrl+S). Le rétablissement est fautif, voir D1.
15. **Raccourcis « aucun vu »** : corrigé, voir le point 14.
16. **Commandes distantes `screen.get` et `screen.set_property`** : `screen.set_property` passe par le `SetPropertyCommand` de la pile (`EditorRemoteScreenCommands.cs:180-312`). La modification est donc annulable, mais exposée à D1.
17. **Système de vues et hôte de rendu « non vérifié »** : lus `ViewRenderHost`, `CasaGameRenderHost` et la création des `UIRoot` dans `CasaEngineGame.cs:912-929`. Voir D5 et D6.
18. **Frontière runtime/éditeur (§9.9)** : tenue. `rg "using CasaEngine.Editor|EditorServices"` sur `CasaEngine/Framework/UI/` ne donne rien. `DesignTimeDataFile` et `PreviewResolution` sont lus par le runtime, qui ne s'en sert pas.
19. **États GPU statiques** de `CasaDrawStateController` et `CasaMonoGameRenderInterop` : dictionnaires partagés, et `CustomDepthStencilMap` n'a pas de borne. Même cas que D14 de `retrodoc-review-sprites.md`, non réécrit ici.
20. **Partie vidéo de `CasaUIAssetProvider`** : déjà consignée dans l'audit video-guide (X1), non réécrite ici.
21. **Spec `ui-screen-commands`** : les 12 exigences sont tenues.
    - **Commandes nommées** : nom absent ou doublon, `DataDrivenScreen.cs:352-360`.
    - **Types reconnus** : `UIScreenCommandData.cs`, 7 types et `Unknown`.
    - **Cible** : exigée ou refusée, l.489-505.
    - **`fade_screen`** : `CheckFade`, l.508-521.
    - **`wait_fade`** et sa restriction : `CheckWaits`, l.537-556.
    - **Exécution ordonnée** : `RunCommand`, `RunUntilWait` et `Execute`, l.965-1041.
    - **Type inconnu** : l.483-485, le message cite `UnknownData`.
    - **Erreurs de format** : `CommandFormatErrors`, l.163-166.
    - **Boutons et vidéos** : `CheckButtons` et `CheckVideos`, l.607-645.
    - **Commandes d'annulation, de déplacement et d'ouverture** : `ResolveNavigationCommands` et `FindCommand`, l.372-384 et 426-442.
    - **Restriction de la commande d'ouverture** : `CheckOnOpenCommand`, l.390-405.
    - **Portée** : une même commande peut porter le même nom dans deux écrans, ce qui est cohérent avec la portée de ressources par fenêtre (`MGWindow.cs:1355,1646`, `EnsureResourceScope(UIResourceScope.Window)`) et avec le test `DataDrivenScreenTests.TwoScreens_MayUseTheSameCommandName`.
22. **Spec `screen-editor`** :
    - **Tenues** :
      - Couple `.uiscreen` + XAML : lecture par `UIScreenAsset`, `.screen` refusé par `TryLoadUIScreenAsset`, mais en silence (D9).
      - Document source de vérité : le picking sélectionne un `DocumentNodeId` (`UIScreenPreviewPanel.cs:1038-1091`).
      - Enregistrement sans perte : `UIScreenDocumentFileWriter` rejoue les octets d'origine si l'instantané sémantique est inchangé, et garde le BOM.
      - XAML vide refusé : `UIScreenXamlParser`.
      - Validation : faite par l'inspecteur (X4).
      - Données de conception : `UIScreenDesignTimeDataLoader`, erreur rapportée sans lever.
      - Panneaux et ajout par clic : `GameEditor.cs:2366-2394`.
      - Magnétisme 32 et redimensionnement : `GameEditor.cs:12052-12175`. Le déplacement produit une commande, le redimensionnement un `CompositeCommand`.
      - Enregistrement par Ctrl+S et `TrySaveScreenDocument` : `GameEditor.cs:6784-6801`.
      - Rechargement sur changement externe : tenu, mais il perd les modifications (D2).
      - Création hors éditeur : aucune commande de création trouvée par `rg`.
      - Champs pilotés conservés : `SaveUIScreenAsset` écrit toujours `theme_name`, `preview_resolution` et `resource_files`, et réécrit les actions inconnues (voir D24).
    - **Partiellement tenue** : « Commandes d'édition annulables », à cause du rétablissement (D1).
    - **Non tenue** : « Aperçu runtime », qui n'est pas censé utiliser `preview_resolution` (D4, contradiction avec ADR-0277).
    - **Non vérifiées** : « Limites connues de la sérialisation », parce que `UIScreenXamlSerializer` n'a pas été lu. Le regroupement de la saisie de texte en une transaction ne l'est qu'en partie : seul `FinalizeActiveTextTransaction` a été vu (`UIScreenInspectorPanel.cs:390`). Les invites Oui/Non/Annuler non plus : `CreateScreenSavableDocument` a été vu, le corps de l'invite non.

## 5. Rattachements (P21)

- `UINavigationInput.cs` lit l'input des périphériques et la répétition de touches : il dépend du système d'input (S04) et pourrait y être rattaché. Preuve : délégué `_isHeldOnDevices` mis en cache. Le fichier reste cohérent dans S24 tant qu'il ne sert qu'aux écrans.
- La partie vidéo de `CasaUIAssetProvider` (`TryCreateVideo`) relève du système vidéo (S21). Le point est déjà noté dans l'audit video-guide (X1).
- `UIScaler.cs` et les métriques de vue pourraient relever du système des vues (S03). Le rattachement n'a pas été tranché.
- `WorldUIComponent.cs`, l'UI dans le monde dessinée sur une texture avec `GraphicsStateGuard`, peut rester dans S24.

## 6. Limites de lecture

- Éditeur, fichiers non lus :
  - `UIScreenXamlSerializer.cs` (530) et `UIScreenXamlSourceWriter.cs` (310) : l'exigence « Limites connues de la sérialisation » n'est donc pas vérifiée ;
  - les autres commandes de `ScreenEditor/Commands/`, à part `AddNodeCommand`, `DuplicateNodeCommand` (en partie), `SetPropertyCommand` et la remarque sur `PasteNodeCommand` ;
  - les dossiers `Toolbox`, `Templates`, `Naming`, `Layout` et `Inspector` de `ScreenEditor/` ;
  - `UIScreenHierarchyPanel.cs` (518), `UIScreenToolboxPanel.cs` (133) et l'essentiel de `UIScreenInspectorPanel.cs` (662) ;
  - `UIScreenPreviewPanel.cs`, l.370-700 et 1100-1281 ;
  - le corps des invites de fermeture.
- `CasaEngine.AposShapes/` (183 lignes) n'a pas été lu, ni l'élément `MGVideo`.
- `docs/engine/data-driven-screens.md` (509 lignes) n'a été consulté que par `rg`.
- Seules les ADR-0081 et 0277 ont été lues ; les ADR-0078 à 0080, 0082 et 0087 ne l'ont pas été.
- Rien n'a été vérifié en exécution : l'effet de D3 sur la zone capturée et le coût réel des allocations de D6, D7 et D18 sont déduits du code.
- L'absence d'appelant (D12, D19, X3, X4, C3) a été cherchée par `rg` seulement, sans Serena.

## 7. Décompte

- D : 24 au total.
  - Bloquants : 2 (D1, D2).
  - Majeurs : 7 (D3 à D9).
  - Mineurs : 13 (D10 à D22).
  - Questions : 2 (D23, D24).
- P : 0.
- H : 0.
- X : 6.
- C : 3.
- Défauts ajoutés le 2026-12-23, partie 8 (D25 à D31) : 7 (2 bloquants, 1 majeur, 3 mineurs, 1 question)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.46), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `6ca39ee7d`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.
- Correction de l'audit, X4 : `UIScreenValidator` n'a aucun appelant du tout, ni dans l'éditeur ni dans les tests. `rg "UIScreenValidator" --glob "*.cs"` ne rend que son propre fichier (`CasaEngine.EditorServices/ScreenEditor/Xaml/UIScreenValidator.cs:18, 22, 26`), relu à `6ca39ee7d`. La phrase de X4 « seulement dans les tests » est donc fausse ; le reste de X4 tient.

### D25 — Le commentaire de `ScreenStack.Update` dit « lowest blocking screen » alors que le code prend le plus haut
- Gravité : mineur (commentaire contraire au code, sans effet d'exécution)
- Fichier : `CasaEngine/Framework/UI/ScreenStack.cs:160-161`
- Symbole : `ScreenStack.Update`, `ScreenStack.TopBlockingScreen`
- Preuve :
  - l.160 : « `// Find the lowest blocking screen (blocks everything below it).` » ;
  - l.161 : « `int startIndex = TopBlockingScreen != null ? _screens.IndexOf(TopBlockingScreen) : 0;` » ;
  - `TopBlockingScreen` parcourt la pile du haut vers le bas et rend le premier écran bloquant trouvé (l.45-51).
- Faits : l'index de départ est celui de l'écran bloquant le plus haut. Les écrans bloquants situés plus bas sont gelés. Le commentaire dit l'inverse.
- Hypothèses : aucune.

### D26 — La documentation de `IsModal` et des démos dit qu'un écran modal bloque l'input des écrans en dessous ; le code n'arrête que leur `Update`
- Gravité : mineur (documentation contraire au code, qui trompe un auteur d'écran écrit en code)
- Fichier : `CasaEngine/Framework/UI/IUIScreen.cs:15-20`
- Symbole : `IUIScreen.IsModal`, `ScreenStack.Update`, démos `UIOverlayDemo` et `PauseMenuScreen`
- Preuve :
  - `IUIScreen.cs:16` : « When true this screen blocks input and updates from reaching any screen below it » ;
  - `PauseMenuScreen.cs:8` : « Blocks input to layers below it while visible » ;
  - `UIOverlayDemo.cs:60` : « While a modal screen is open, the HUD buttons below it do not react. » ;
  - `ScreenStack.cs:171-172` ne fait que sauter l'`Update` des écrans du dessous ;
  - `BlocksViewsBelow` n'est lu ailleurs que par `InputRouter.cs:394`, côté gameplay ;
  - les boutons de `HudScreen` sont des gestionnaires MGUI (`HudScreen.cs:45-46`).
- Faits :
  - Seul `DataDrivenScreen` écarte un clic quand il n'est pas au sommet (`DataDrivenScreen.cs:953-958`).
  - Un écran écrit en code, gelé sous un écran modal, reçoit encore ses clics par MGUI.
- Hypothèses :
  - Dans `UIOverlayDemo`, cliquer « Open Pause Menu » pendant la pause empilerait `_pauseScreen` une deuxième fois. `OnOpenPauseMenu` ne teste pas la présence de l'écran (`UIOverlayDemo.cs:176-180`), ce qui rejoint D13.
  - Rien de cela n'a été exécuté.

### D27 — Une propriété vidée ou rendue à `null` est écrite en attribut vide, l'aperçu tombe et l'écran n'est plus enregistrable
- Gravité : bloquant (perte des modifications non enregistrées : le panneau perd son document et refuse d'enregistrer).
- Fichier : `CasaEngine.EditorServices/ScreenEditor/Xaml/UIScreenXamlSerializer.cs:75`
- Symbole : `UIScreenXamlSerializer.ReconcileAttributes`, `SerializeNode`, `SetPropertyCommand.Undo`, `UIScreenNode.SetProperty`, `UIScreenPreviewPanel.LoadDocumentDirectly`, `GameEditor.RefreshScreenPanelsAfterCommand`
- Preuve :
  - `SetOrCreateAttribute(element, property.Name, property.EffectiveSerializedValue ?? string.Empty)` (l.75), même expression à la l.478 ;
  - `SetProperty` garde l'entrée quand la valeur est `null` (`UIScreenNode.cs:109-112`) ;
  - `_previousValue = … : null` puis `Undo() => _node.SetProperty(_propertyName, _previousValue)` (`SetPropertyCommand.cs:24-32`) ;
  - un champ vide de l'Inspector devient `null` (`UIScreenInspectorPanel.cs:371`) ;
  - une valeur `null` de `screen.set_property` est acceptée (`EditorRemoteScreenCommands.cs:118-121`) ;
  - en cas d'échec, `_currentDocument = null;` (`UIScreenPreviewPanel.cs:713`), et `TrySaveDocument` répond « No UIScreen document is currently loaded. » (`:333-336`).
- Faits :
  - Trois chemins mènent à une propriété qui reste dans le modèle avec la valeur `null` : vider une valeur existante dans l'Inspector, `screen.set_property` avec `null` ou un texte vide, annuler la première affectation d'une propriété non définie.
  - Cette propriété est sérialisée `Width=""`, aussi bien pour l'aperçu que pour l'enregistrement.
  - Le rebuild échoue, le panneau n'a plus de document, et `RefreshScreenPanelsAfterCommand` sort tôt quand `CurrentDocument` vaut `null` (`GameEditor.cs:2555-2558`).
  - Observé dans l'éditeur : après la troisième annulation d'une édition de `Width`, l'aperçu échoue, la Hierarchy affiche « No screen loaded », et `screen.get` répond « has no document loaded ».
- Hypothèses :
  - une propriété texte (`Text=""`) se charge sans erreur : seuls les types numériques font tomber l'aperçu ;
  - rouvrir l'écran ne le recharge pas tant qu'il est modifié (`GameEditor.cs:5619-5624`) ;
  - non rejoué par l'Inspector.

### D28 — Les données d'exemple de design-time écrasent dans l'aperçu le `Content` d'un `Button`, et le mode design-time n'est jamais quitté
- Gravité : mineur (affichage faux dans l'aperçu ; le fichier n'est pas modifié).
- Fichier : `CasaEngine.EditorServices/ScreenEditor/Preview/UIScreenPreviewBuilder.cs:232-239`
- Symbole : `UIScreenPreviewBuilder.InjectMockData`, `UIDesignModeContext`
- Preuve :
  - le commentaire « Inject button label only when no content is set yet (i.e. no child elements) » est suivi de `if (!xmlElement.HasElements) … SetAttributeValue("Content", …)`, qui ne regarde pas l'attribut `Content` ;
  - `EnterDesignTime()` est appelé aux l.470 et 706 de `UIScreenPreviewPanel.cs` ;
  - `ExitDesignTime` n'a aucun appelant (`rg`) ;
  - le champ est statique : `private static bool _isDesignTime` (`UIDesignModeContext.cs:23`).
- Faits :
  - L'injection travaille sur une copie analysée du XAML (`CreateTaggedMarkup`, l.132-134) : le disque n'est pas touché.
  - Après le premier rebuild de la session, tous les aperçus, ceux des autres écrans compris, affichent `(btnPlay)` à la place de `Play` (observé, capture `ui-screens-saved.png`).
- Hypothèses : aucune.

### D29 — Un ajout sans sélection sur une racine feuille ne fait rien, mais laisse une entrée d'historique dont l'annulation efface la racine
- Gravité : bloquant (perte de l'écran dans le panneau, qui devient non enregistrable ; cas rare : racine feuille et rien de sélectionné).
- Fichier : `CasaEngine.EditorServices/ScreenEditor/Commands/AddNodeCommand.cs:71-75`
- Symbole : `AddNodeCommand.Undo`, `UIScreenNodeFactory.InsertNode`, `GameEditor.OnToolboxControlRequested`
- Preuve :
  - `// else: silently do nothing` (`UIScreenNodeFactory.cs:80-81`) : le nœud n'a pas de parent et la racine n'a pas changé ;
  - `Undo` tombe alors dans `_document.ClearRoot();` (`AddNodeCommand.cs:74`) ;
  - la toolbox exécute la commande sans condition (`GameEditor.cs:2377-2383`).
- Faits :
  - L'historique reçoit « Add <type> ».
  - L'annulation vide le document, et le rebuild lève « must have a root » (`UIScreenXamlSerializer.cs:15-18`), ce qui laisse le panneau sans document (D27).
  - La sélection pointe vers un nœud absent du document (`GameEditor.cs:2390-2392`), d'où « Node not found. » dans l'Inspector.
- Hypothèses : non rejoué ; le rétablissement suivant ferait du nouveau nœud la racine (`UIScreenNodeFactory.cs:65-69`).

### D30 — L'ajout par la toolbox sur une feuille sélectionnée va en fin de parent, pas après le nœud sélectionné comme le dit la spec
- Gravité : question (lecture de « après » dans la spec).
- Fichier : `CasaEngine.EditorServices/ScreenEditor/Factory/UIScreenNodeFactory.cs:88-92`
- Symbole : `UIScreenNodeFactory.InsertNode`
- Preuve :
  - `parentNode.Parent.AddChild(newNode);`, sous le commentaire « Insert as sibling (after parentNode) » ;
  - `openspec/specs/screen-editor/spec.md:125,132` : « insère après le nœud sélectionné ou dedans ».
- Faits : le nouveau nœud va en dernière position du parent, pas juste après la feuille sélectionnée. L'audit (§4, point 22) donne l'exigence pour tenue.
- Hypothèses : aucune.

### D31 — Une propriété vidée par l'Inspector ou `screen.set_property` est corrigée dans l'aperçu sans reconstruction : l'aperçu reste juste et l'enregistrement écrit l'attribut vide sur le disque
- Gravité : majeur (un XAML que la reconstruction suivante ne charge plus est écrit sur le disque, sans aucun signal).
- Fichier : `CasaEngine.Editor/Controls/MGElementPropertyApplier.cs:57-63`
- Symbole : `MGElementPropertyApplier.TryApply`, `UIScreenPreviewPanel.TryApplyPropertyUpdate`, `UIScreenPreviewPanel.RefreshPreviewOnly`, le gestionnaire `PropertyModified` de `GameEditor`, `GameEditor.RemoteHost.TrySetScreenProperty`
- Preuve :
  - `case "Width": element.PreferredWidth = TryParseNullableInt(value); return true;` : une valeur `null` ou vide donne `null` (`MGElementPropertyApplier.cs:57-59`, `:124-129`) ;
  - le gestionnaire `PropertyModified` n'appelle `RefreshPreviewOnly` que si cette correction directe échoue (`GameEditor.cs:1999-2004`) ;
  - le chemin distant fait de même (`GameEditor.Remote.cs:576-582`) ;
  - `OnEditorHistoryChanged` ne reconstruit rien pour le contexte `UIScreen` (`GameEditor.cs:2593-2607`) ;
  - en cas d'échec, `RefreshPreviewOnly` affiche l'erreur sans remettre `_currentDocument` à `null` (`UIScreenPreviewPanel.cs:473-477`) ;
  - l'enregistrement sérialise `property.EffectiveSerializedValue ?? string.Empty` (`UIScreenXamlSerializer.cs:75`, via `UIScreenPreviewPanel.cs:341`).
- Faits :
  - Vider `Width` ou `Height` dans l'Inspector, ou les passer à `null` ou à un texte vide par `screen.set_property` : le modèle garde la propriété à `null` (D27), mais l'aperçu montre la taille automatique et le panneau garde son document.
  - Un enregistrement écrit `Width=""` dans le XAML.
  - La reconstruction suivante (commande structurelle, annulation, rétablissement) échoue comme en D27.
  - Pour une propriété hors de la liste du chemin rapide, l'aperçu affiche `Preview refresh failed` si MGUI refuse la valeur, mais le document reste chargé et enregistrable.
- Hypothèses :
  - le XAML enregistré avec `Width=""` ne se charge plus au runtime ni à la réouverture (même analyseur MGUI ; seule la reconstruction dans l'éditeur a été observée) ;
  - MGUI refuse-t-il `Margin=""` ou `Opacity=""` ? Non établi ;
  - non rejoué.
