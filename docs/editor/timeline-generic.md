# Base générique réutilisable pour les timelines CasaEngine

> **Status:** Partial
> **Verified against:** `37f17913f`
> **Summary:** The generic timeline control (tracks, items with a duration and a kind, edit policy, adapter, renderer, playback hook) used by the Animation2D editor and the Cutscene Timeline panel; the unbuilt parts are in the design notes.
> **Code:** `CasaEngine.Editor/Controls/Timeline/` (`TimelineControl`, `TimelineModel`), `Animation2dTimelineControl`, `CutsceneTimelinePanel`

Ce qui était prévu et que le code ne contient pas (propriétés de piste, adapters par domaine, contrôleurs de playback de cutscene, modes de snap `Markers` et `Items`, extraction vers MGUI) est dans [timeline-generic-design-notes.md](timeline-generic-design-notes.md). Décisions : voir [ADR-0014](../decisions/0014-generic-timeline-base-for-the-editor.md) et [ADR-0135](../decisions/0135-the-cutscene-editor-previews-in-an-isolated-world-and-projects-the-tree-on-a-timeline.md) (qui remplace la décision 2 de l'ADR-0014).

## Principe

Le même contrôle, `TimelineControl` (namespace `CasaEngine.Editor.Controls.Timeline`, dossier `CasaEngine.Editor/Controls/Timeline/`), sert à plusieurs éditeurs. Il manipule deux concepts :

```text
Track = ligne horizontale de la timeline
Item  = élément placé sur une track à un moment donné
```

Le modèle est non générique en C# (pas de `TimelineControl<T>`) : chaque item peut référencer l'objet métier d'origine par `object? Source` (les pistes n'ont pas de `Source`), ce qui évite de propager des paramètres de type dans le contrôle.

Deux consommateurs existent :

| Consommateur | Fichier | Mode |
|---|---|---|
| Éditeur Animation2D | `Animation2dTimelineControl.cs`, `Animation2dTimelinePanel.cs`, `Animation2dAssetInspectorPanel.cs` | Items instantanés, édition par événements |
| Panneau Cutscene Timeline | `CutsceneTimelinePanel.cs`, `Cutscenes/CutsceneTimelineItemRenderer.cs`, `Cutscenes/CutsceneTimelineEditPolicy.cs` | Projection de l'arbre d'actions, sans `Adapter` (voir [cutscene-editor.md](cutscene-editor.md), ADR-0137) |

Il n'existe pas de timeline audio ni de timeline gameplay. Le modèle cutscene réel est un arbre d'actions (`CutsceneAsset.RootAction`), pas une liste plate : la timeline cutscene en est une projection, jamais la source de vérité.

## Modèle

Fichier `TimelineModel.cs` (types `public sealed`).

```csharp
public sealed class TimelineModel
{
    public float DurationSeconds { get; set; }                       // 0 par défaut
    public TimelineTimeUnit TimeUnit { get; set; } = TimelineTimeUnit.Seconds;   // Seconds | Frames
    public float FrameRate { get; set; } = 60f;
    public List<TimelineTrack> Tracks { get; }
    public List<TimelineItem> Items { get; }
}
```

`TimeUnit` et `FrameRate` ne servent qu'à l'affichage de la règle (`TimelineTickCalculator.FormatTimeLabel`, appelé par `TimelineRuler`) ; le temps est toujours stocké en secondes. Aucun consommateur actuel ne met `TimeUnit` à `Frames` (le panneau cutscene met `Seconds` et `FrameRate` à `CutsceneTimelineProjection.FramesPerSecond`).

`TimelineTrack` : `Id` (Guid), `Label`, `IsEditable` (vrai par défaut). Rien d'autre.

`TimelineItem` :

| Propriété | Rôle |
|---|---|
| `Id`, `TrackId` | Identifiant de l'item et piste propriétaire |
| `StartTime`, `Duration` | Début et durée, en secondes (`Duration` = 0 par défaut) |
| `Kind` | `TimelineItemKind` : `Instant` (défaut), `Duration`, `Range`, `Marker` |
| `ItemType`, `DisplayName`, `ValueText`, `ToolTipText` | Textes (type métier, affichage, texte secondaire, infobulle) |
| `IsEditable` (vrai), `CanMove` (vrai) | Édition et déplacement permis |
| `CanChangeTrack` (faux) | Avec `trackChange`, un item qui ne bouge pas dans le temps (`CanMove` faux) change de piste par un glisser vertical, son temps verrouillé (ADR-0314, O4) |
| `CanResizeStart`, `CanResizeEnd` (faux) | Redimensionnement permis à gauche / à droite |
| `Source` | Objet métier associé (la timeline cutscene y met un `CutsceneTimelineItemInfo`) |

Le drag de redimensionnement est câblé dans le contrôle. La timeline cutscene active `CanResizeEnd` sur les actions dont la durée se redimensionne (`CutsceneTimelinePanel`, ADR-0280) ; aucun consommateur n'active `CanResizeStart`. Les événements Animation2D sont des `Instant` de durée nulle.

Types annexes publics : `TimelineTimeUnit`, `TimelineViewTransform` (`PixelsPerSecond`, `ScrollX`, conversions temps/pixels, ancrage du zoom), `TimelineHitTestResult` avec `TimelineHitTestArea` (`None`, `TrackHeader`, `TrackBody`, `ItemBody`, `ResizeStart`, `ResizeEnd`, `Ruler`, `Playhead`). `TimelineViewState` (zoom, défilement, sélection) est `internal`. Les hit-tests (`TimelineHitTest.HitTestTrack`, `HitTestTrackPrecise`) ne renvoient que `None`, `TrackBody`, `ItemBody`, `ResizeStart` et `ResizeEnd`.

## Abstractions branchées sur le contrôle

Propriétés de `TimelineControl` : `Adapter`, `EditPolicy`, `ItemRenderer` (par défaut `DefaultTimelineItemRenderer`), `PlaybackController`, `SnapSettings` (lecture seule, `TimelineSnapSettings`), et `ContextMenuProvider` (`internal`).

### `ITimelineAdapter` (`Editing/`)

```csharp
TimelineModel BuildModel();
void MoveItem(Guid itemId, Guid targetTrackId, float newStartTime);
void ResizeItem(Guid itemId, float newStartTime, float newDuration);
void DeleteItem(Guid itemId);
void DuplicateItem(Guid itemId, Guid targetTrackId, float newStartTime);
void InsertItem(Guid trackId, float time);
void RenameTrack(Guid trackId, string newName);
void OnSelectionChanged(Guid? itemId, Guid? trackId);
void OnCurrentTimeChanged(float time);
```

Quand `Adapter` est non nul, le contrôle l'appelle pour : déplacement (`MoveItem`, avec la piste d'origine de l'item), redimensionnement, suppression, duplication, insertion, renommage de piste (`RenameTrack`), changement du temps par clic ou glisser dans la règle (`OnCurrentTimeChanged`). Quand `Adapter` est nul, il lève à la place des événements publics (voir plus bas). `BuildModel` et `OnSelectionChanged` ne sont appelés par aucun code du contrôle. La copie et le collage passent toujours par les événements `CopyRequested` et `PasteRequested`.

### `ITimelineEditPolicy` (`Editing/`)

`SnapTime(time, TimelineSnapContext)`, `CanMoveItem`, `CanResizeItem`, `CanInsertItem`, `ValidateMove` (renvoie un `TimelineValidationResult` : `Valid`, `Error(message)`, propriétés `IsValid` et `Message`).

- Pendant un glisser, le contrôle appelle `SnapTime` seulement si `EditPolicy` est non nul et `SnapSettings.IsEnabled` est vrai.
- Au relâchement, il appelle `CanMoveItem` (ou `CanResizeItem` pour un redimensionnement) puis `ValidateMove` ; l'édition est ignorée si l'un refuse.
- `CanInsertItem` est implémenté par les deux policies mais n'est appelé par aucun code du contrôle.
- `TimelineSnapContext` : `Model`, `Track`, `Item`, `SnapSettings`. `TimelineSnapSettings` : `IsEnabled` (vrai), `Mode` (`TimelineSnapMode`, défaut `Step`), `Step` (0,1), `FrameRate` (60). `TimelineSnapMode` : `None`, `Step`, `Frame`, `Markers`, `Items`.
- `TimelineSnapContext.Edge` (`TimelineSnapEdge`, `Start` par défaut) : le bord qui bouge (ADR-0280). Pendant un glisser, le contrôle passe `End` à `SnapTime` quand le bord droit d'un item est étiré, `Start` pour un déplacement et pour l'étirement du bord gauche.
- `Animation2dTimelineEditPolicy` gère `Frame` et `Step` ; l'éditeur Animation2D désactive le snap (`SnapSettings.IsEnabled = false`). `CutsceneTimelineEditPolicy` aligne toujours sur les images de la preview et ne laisse déplacer que les items dont `CutsceneTimelineItemInfo.CanDrag` est vrai.

### `ITimelineItemRenderer` (`Rendering/`)

`DrawItem(ElementDrawArgs, TimelineRenderContext, TimelineTrack, TimelineItem, RectangleF bounds, TimelineItemVisualState)` et `HitTest(...)`. `TimelineViewport.DrawItems` parcourt `Model.Items` et appelle le renderer ; les bornes d'un item `Duration` ou `Range` vont du début à la fin, celles des autres items ont une largeur nulle.

- `TimelineItemVisualState` (`[Flags]`) : `None`, `Selected`, `Hovered`, `Dragging`, `Invalid`, `Disabled`. Le viewport ne positionne que `Selected`, `Hovered` et `Dragging`.
- `TimelineRenderContext` : `Model`, `Transform`, `CurrentTime`, `TextEngine`, `Font`, `FontScale`.
- `DefaultTimelineItemRenderer` : losange pour `Instant`, bloc pour `Duration`, plage pour `Range`, trait vertical pour `Marker`. Son `HitTest` teste le rectangle.
- `CutsceneTimelineItemRenderer` (`Controls/Cutscenes/`) remplace le renderer par défaut dans le panneau cutscene.

### `ITimelinePlaybackController` (`Playback/`)

`IsPlaying`, `CurrentTime`, `Play()`, `Pause()`, `Stop()`, `Seek(float)`, `Update(float)`. `TimelineControl.UpdatePlayback(deltaTime)` appelle `Update` puis `SetCurrentTimeSeconds(CurrentTime, notify: true)` quand le contrôleur est en lecture ; aucun code du dépôt n'appelle `UpdatePlayback`. Seul l'éditeur Animation2D branche un contrôleur (`Animation2dTimelinePlaybackController`, `Update` ne fait rien : la preview avance dans `Animation2dAssetInspectorPanel`).

### `ITimelineContextMenuProvider` (`Menu/`)

Interface `internal` : `CreateContextMenu(timeline, track, item, cursorTime)` et `CreateTrackHeaderContextMenu(timeline, track)`. Sans provider, le contrôle construit un menu par défaut (ajout au curseur ou à la tête de lecture, copie, duplication, suppression, collage ; renommage de piste). `Animation2dTimelineControl` et `CutsceneTimelinePanel` sont leur propre provider.

## Événements publics (sans `Adapter`)

`PixelsPerSecondChanged(float)`, `SelectedItemChanged(TimelineItem?)`, `SelectedTrackChanged(TimelineTrack?)`, `TimeScrubbed(float)`, `ItemTimeEditCommitted(TimelineItem, float)`, `ItemResizeCommitted(TimelineItem, float, float)`, `InsertRequested(TimelineTrack, float)`, `DuplicateRequested(TimelineItem, float)`, `DeleteRequested(TimelineItem)`, `CopyRequested(TimelineItem)`, `PasteRequested(TimelineTrack, float)`, `TrackRenameRequested(TimelineTrack, string)`, `TrackLabelEditCommitted(TimelineTrack, string)`.

Il n'y a pas d'événement `ItemEditCommitted` ni de type `TimelineItemEdit` (voir les notes de conception).

## Comportement du contrôle

- Zones : coin, règle (`TimelineRuler`), en-têtes de pistes (`TimelineTrackHeaderPanel`), zone des pistes (`TimelineViewport`), barre de défilement horizontale (`TimelineHorizontalScrollBar`).
- Zoom : `PixelsPerSecond` vaut 96 au départ, borné par `MinimumPixelsPerSecond` (48) et `MaximumPixelsPerSecond` (288) sauf si le consommateur les change ; la molette zoome (facteur 1,12 par cran) autour de la position de la souris, au-dessus de la zone du temps et de la règle.
- Raccourcis clavier du contrôle (focus sur lui) : Ctrl+D duplique l'item sélectionné à la tête de lecture, Ctrl+C copie, Ctrl+V colle sur la piste sélectionnée, Insert insère sur la piste sélectionnée, Delete ou Retour arrière supprime l'item sélectionné, Échap désélectionne l'item. Les opérations ne s'appliquent qu'aux éléments `IsEditable` (pistes et items).
- Un glisser d'item (déplacement) est ignoré si l'item n'est pas éditable ou si la policy refuse (`CanMoveItem` teste aussi la piste pour la policy Animation2D) ; le temps est borné entre 0 et la fin de la timeline.
- Rename inline d'une piste : `TimelineTrackHeaderPanel` lève `TrackLabelEdited`, que le contrôle route vers `Adapter.RenameTrack` ou vers `TrackLabelEditCommitted`.

### Options de construction

`TimelineControl(window, verticalScroll, preciseHitTest, trackRowHeight, rulerDragScrub, keepGrabOffset, trackChange, multiSelect)` ; le constructeur `TimelineControl(window)` met `verticalScroll`, `preciseHitTest`, `rulerDragScrub`, `keepGrabOffset`, `trackChange` et `multiSelect` à faux et `trackRowHeight` à 34. La timeline Animation2D utilise ce constructeur. Un `trackRowHeight` qui n'est pas strictement positif lève `ArgumentOutOfRangeException`.

- **Défilement vertical** (`verticalScroll`, propriété `VerticalScrollEnabled`) : la règle et le coin restent fixes ; les en-têtes de pistes et la zone des pistes défilent ensemble dans un `MGScrollViewer` vertical, qui n'affiche sa barre que si les pistes dépassent. Le contrôle occupe alors la hauteur que son parent lui donne, au lieu d'exiger celle de son contenu : le parent doit la borner (un `MGDockPanel` dont le contrôle est le dernier enfant, pas un `MGStackPanel` vertical). La molette au-dessus de la zone du temps zoome ; ailleurs elle est traitée par le `MGScrollViewer`. API : `EnsureTrackVisible(trackId)`, `ScrollY`, `TrackAreaViewportHeight`, `TrackAreaContentHeight`, `IsVerticalScrollBarVisible`.
- **Clic précis** (`preciseHitTest`, `PreciseHitTestEnabled`) : sous le curseur, un élément instantané ou un marqueur à portée gagne sur une barre ; parmi les barres et les plages, la plus courte gagne (à durée égale, un `Duration` l'emporte sur un `Range`, puis le dernier item). Sans l'option, le premier item `Duration` ou `Range` touché de la piste est retenu ; à défaut, l'item instantané le plus proche dans le rayon de clic.
- **Bord droit d'une barre** (avec `preciseHitTest`, ADR-0280) : `HitTestTrackPrecise` renvoie d'abord l'étirement par la fin (`ResizeEnd`) de la barre qui a `CanResizeEnd` et dont la fin est à moins d'une largeur de poignée (5 px) du point, avant le corps d'une barre voisine et avant un marqueur ; la fin la plus proche gagne. La timeline Animation2D n'est pas touchée.
- **Hauteur de rangée** (`trackRowHeight`, propriété `TrackRowHeight`) : 34 px par défaut ; le panneau cutscene demande 23 px (`CompactTrackRowHeight`). `TimelineVerticalScroll.GetOffsetToReveal` prend la même hauteur. `FitTimeToWidth(seconds, marginFraction)` règle le zoom pour faire tenir une durée dans la zone du temps (renvoie faux avant le premier layout ou pour une durée non positive), `ClearSelectedTrack()` retire la piste sélectionnée.
- **Glisser dans la règle** (`rulerDragScrub`, `RulerDragScrubEnabled`) : tenir le bouton gauche dans la règle et bouger la souris déplace la tête de lecture en continu ; chaque déplacement qui change l'instant lève `TimeScrubbed` (ou appelle `Adapter.OnCurrentTimeChanged`), et le relâchement qui suit le glisser ne lève pas de seconde notification. Sans l'option, seul le clic déplace la tête de lecture.
- **Garder l'endroit saisi** (`keepGrabOffset`, `KeepGrabOffsetEnabled`) : par défaut, le début de l'item va sous le curseur dès le premier mouvement. Avec l'option, le contrôle retient, au début du glisser, l'écart entre l'instant du point d'appui et le début de l'item, borné entre 0 et la durée de l'item, et donne au magnétisme l'instant du curseur moins cet écart (pas moins de 0). Un item instantané a une durée nulle : son comportement ne change pas ; les étirements non plus. Le panneau cutscene active l'option, l'éditeur Animation2D non.
- **Changer de piste** (`trackChange`, `TrackChangeEnabled`, ADR-0314) : pendant le déplacement d'un item, la piste sous le curseur est surlignée ; au relâchement sur une autre piste, le contrôle lève `ItemTrackChangeCommitted(item, piste, instant)`, même à instant inchangé (ou appelle `Adapter.MoveItem` avec la nouvelle piste). Hors des pistes, ou sur la piste de départ, c'est un déplacement dans le temps ordinaire. La politique d'édition est vérifiée sur la piste visée. Un item à `CanMove` faux et `CanChangeTrack` vrai se glisse seulement d.une piste à l.autre : son temps ne suit pas le curseur, et seul un relâchement sur une autre piste lève l.événement, à son propre instant ; Ctrl ne le duplique pas, et un item d.un groupe sélectionné ne se glisse pas ainsi.
- **Sélection multiple** (`multiSelect`, `MultiSelectEnabled`, ADR-0314) : Ctrl+clic ajoute un item à la sélection ou l'en retire au relâchement ; le dernier cliqué reste `SelectedItemId` et lève `SelectedItemChanged`, et `SelectedItemsChanged` donne tous les items. Un appui sur un item d'un groupe garde le groupe ; un clic simple revient à un item. Glisser un item du groupe lève `ItemsMoveCommitted(items, écart)` avec tous les items sélectionnés (pas de changement de piste) ; pendant le glisser, chaque item sélectionné est dessiné décalé du même écart ; Suppr lève `ItemsDeleteRequested(items)`. Avec un adapter, chaque item éditable est déplacé ou supprimé. La sélection est gardée à travers `SetModel` pour les items encore présents ; `SetSelectedItemIds(principal, autres)` la rétablit sans événement. API : `IsItemSelected`, `GetSelectedItems`, `ToggleItemSelection`.

Le panneau Cutscene Timeline construit son contrôle avec `verticalScroll`, `preciseHitTest`, `rulerDragScrub`, `keepGrabOffset`, `trackChange` et `multiSelect` à vrai et la hauteur de rangée compacte.

## Intégration Animation2D

`Animation2dTimelineControl` hérite de `TimelineControl` et implémente `ITimelineAdapter` et `ITimelineContextMenuProvider`. Il reçoit ses données par `SetTimelineData(pistes, items, durée)` (records `Animation2dTimelineTrackData` et `Animation2dTimelineItemData`) et tient les tables `Guid` vers index pour relayer les intentions par des événements à index (`ItemTimeEdited`, `ItemDeleted`, `ItemDuplicated`, `TrackInsertRequested`, `TrackLabelEdited`, `ScrubRequested`, `ItemSelected`, `TrackSelected`, `ItemCopied`, `ItemPasted`, et les demandes d'ajout de propriété ou de piste). `ResizeItem` n'y fait rien (événements ponctuels). Sa sélection et son presse-papier restent câblés par événements.

## Tests

`CasaEngine.Tests/Editor/` : `TimelineEditingTests` (policy Animation2D, snap, hit-test, format du temps), `TimelineViewTransformTests`, `TimelineVerticalScrollTests`, `TimelinePreciseHitTestTests`, `TimelineRulerDragTests`, `TimelineGrabOffsetTests`, `TimelinePlayheadFollowTests`, `TimelineTimeTextWidthTests`, `CutsceneTimelinePanelTests`.

## Non vérifié

> **Unverified:** le rendu pixel par pixel (forme exacte du losange, du bloc, de la plage), le défilement horizontal à la molette et le comportement réel de la souris et du clavier n'ont pas été exécutés ; seuls le code et les noms de tests ont été lus.
