# Architecture du contrôle Timeline

> **Status:** Partial
> **Verified against:** `400d3b82`
> **Summary:** How `TimelineControl` is built: its sub-controls and grid layout, view state and time/screen transform, ruler ticks, item drawing, hit testing, selection, scroll and zoom; ideas not built are in the design notes.
> **Code:** `CasaEngine.Editor/Controls/Timeline/` (`TimelineControl`, `TimelineRuler`, `TimelineViewport`, `TimelineTrackHeaderPanel`, `TimelineViewTransform`)

Les idées non construites (boutons d'en-tête, mute/lock/visibility, guides de drag, `ViewChanged`, zoom vertical, sélection multiple) sont dans [timeline_control_architecture-design-notes.md](timeline_control_architecture-design-notes.md). Le modèle (pistes, items, `Kind`), les abstractions branchées (adapter, policy, renderer, playback) et les options de construction sont dans [timeline-generic.md](timeline-generic.md).

## Objectif

`TimelineControl` affiche, fait naviguer et fait scrubber une timeline basée sur le temps en secondes. Il ne contient aucune logique d'inspection : l'élément sélectionné est exposé par des événements et la surface d'inspection, extérieure au contrôle, s'y connecte (dans l'éditeur Animation2D, `Animation2dAssetInspectorPanel` via `Animation2dTimelineControl`).

## Découpage

`TimelineControl` est un `MGGrid` qui compose des sous-contrôles spécialisés et partage entre eux le modèle, l'état de vue et le transform :

```text
TimelineControl
 ├─ CornerHeader               (TimelineCornerHeader)
 ├─ TimelineRuler
 ├─ TrackHeaderPanel           (TimelineTrackHeaderPanel)
 ├─ TimelineViewport
 └─ HorizontalScrollBar        (TimelineHorizontalScrollBar, un MGSlider)
```

| Classe | Rôle |
|---|---|
| `TimelineControl` | Contrôle racine : porte `Model`, `ViewState`, `ViewTransform`, la sélection, les événements publics, les consommateurs (`Adapter`, `EditPolicy`, `ItemRenderer`, `PlaybackController`, `SnapSettings`) ; synchronise règle, viewport et barre de défilement ; routage clavier (voir `timeline-generic.md`). |
| `TimelineCornerHeader` | Case en haut à gauche : un texte (`Tracks` par défaut ; propriété `CornerHeaderText`). |
| `TimelineRuler` | Dessine les graduations majeures et mineures, les labels, la tête de lecture ; clic (et, avec l'option, glisser) pour déplacer la tête de lecture ; zoom à la molette. |
| `TimelineTrackHeaderPanel` | Une rangée par piste : libellé, sélection, renommage en ligne (événement `TrackLabelEdited`). Sans piste, une rangée affiche le texte `TrackHeaderText`. |
| `TimelineViewport` | Dessine le fond, les rangées, la grille temporelle, la tête de lecture et les items ; hit-test ; sélection au clic ; glisser des items ; infobulle de l'item survolé ; zoom à la molette. |
| `TimelineViewState` (`internal`) | Zoom (`PixelsPerSecond`), défilement (`ScrollX`), `SelectedItemId`, `SelectedTrackId`. Aucune donnée métier. |
| `TimelineViewTransform` | Conversions temps/pixels, partagées par la règle, le viewport, le dessin et le hit-test. |
| `TimelineTickCalculator` | Choix du pas des graduations et format des labels. |
| `TimelineHitTest` | Hit-tests purs sur la liste d'items d'une piste. |

Le viewport dessine lui-même ses items : il n'y a pas de contrôle enfant par item.

## Layout

`TimelineControl` a une colonne et deux rangées : la grille interne puis la barre de défilement horizontale.

```text
TimelineControl (MGGrid : 1 colonne, 2 rangées)
 ├─ rangée 0 : grille interne
 │    colonne 0 : largeur en pixels = max(120, largeur voulue par les libellés des pistes)
 │    colonne 1 : zone du temps (poids 1)
 │    (0,0) CornerHeader   (0,1) TimelineRuler
 │    (1,0) TrackHeaderPanel   (1,1) TimelineViewport
 └─ rangée 1 : HorizontalScrollBar (hauteur 0, puis 16 px quand le défilement existe)
```

- La barre de défilement est un `MGSlider` placé dans la rangée 1 du contrôle, sur toute sa largeur (pas seulement sous la zone du temps) ; elle n'est visible que si le contenu dépasse la zone du temps (`maxScrollX > 0`). Son déplacement met à jour `ViewState.ScrollX`.
- Le layout et les marges (`TimeAreaPaddingLeft` 8, `TimeAreaPaddingRight` 12, `ViewportVerticalPadding` 6, rangée de piste 34 px par défaut) sont dans `TimelineControlMetrics`.
- Avec l'option de défilement vertical, les en-têtes et le viewport sont placés dans un `MGScrollViewer` vertical sous la règle (voir `timeline-generic.md`).
- La colonne des pistes ne défile pas horizontalement : seul le viewport (et la règle) suivent `ScrollX`.

## État de vue et transform

`TimelineViewState` : `PixelsPerSecond` (96 au départ), `ScrollX`, `SelectedItemId`, `SelectedTrackId`. Le modèle (`TimelineModel`) ne contient ni zoom, ni défilement, ni sélection. La sélection est stockée par identifiant, pas par référence au contrôle visuel.

`TimelineViewTransform` (public) : `PixelsPerSecond`, `ScrollX`, `TimeToContentX`, `ContentXToTime`, `TimeToViewportX` (= temps × pixels/s − `ScrollX`), `ViewportXToTime`, `GetContentWidth`, `GetScrollXForAnchor`, `GetMaxScrollX`, `ClampScrollX`. Le contrôle recopie son `ViewState` dans `ViewTransform` (`SyncTransformFromViewState`) ; la règle et le viewport utilisent la même instance `ViewTransform`, ce qui garantit l'alignement des labels, de la grille, des items et du hit-test.

## Fin de timeline et défilement horizontal

`GetTimelineEndSeconds()` est le plus grand parmi : le temps courant, `Model.DurationSeconds`, le `StartTime` de chaque item, et le temps visible à droite de la zone du temps ; 1 s s'il est nul. La largeur du contenu est ce temps fois `PixelsPerSecond` ; le défilement maximal est la largeur du contenu moins la largeur visible, et `ScrollX` est borné entre 0 et ce maximum (`ClampScrollX`).

## Zoom

Le zoom change `PixelsPerSecond`, borné par `MinimumPixelsPerSecond` (48) et `MaximumPixelsPerSecond` (288), propriétés modifiables par le consommateur (l'éditeur Animation2D les règle à 0,5 et 5 fois 96). La molette (au-dessus de la zone du temps du viewport et au-dessus de la règle) multiplie par 1,12 par cran de 120 ; le zoom est centré sur la position de la souris : le temps sous la souris est conservé (`GetScrollXForAnchor`) puis `ScrollX` est borné. `PixelsPerSecondChanged` signale le changement.

## Règle temporelle

- Pas majeur : le premier candidat de `0,1 / 0,25 / 0,5 / 1 / 2 / 5 / 10 / 15 / 30 / 60` secondes dont l'espacement en pixels atteint 64 (`MajorTickTargetPixels`) ; 60 s si aucun ne convient. Pas mineur : un cinquième du pas majeur, au moins 0,02 s.
- Les graduations sont tracées jusqu'à la fin de timeline ; les labels n'ont que les graduations majeures et ne portent pas d'unité (le temps en secondes avec au plus deux décimales, ou, si `Model.TimeUnit` vaut `Frames`, le numéro d'image arrondi à partir de `Model.FrameRate`).
- La grille verticale du viewport suit les mêmes pas (majeures plus marquées).

## Dessin des items

`TimelineViewport.DrawItems` parcourt `Model.Items`, ignore les items sans piste ou hors de la zone visible, calcule les bornes (largeur nulle pour un item instantané, du début à la fin pour `Duration` et `Range`) et délègue le dessin à `ItemRenderer` (voir `timeline-generic.md`). Le renderer par défaut dessine un losange de demi-taille 7 px (`ItemHalfSize`) pour un item instantané. L'état visuel passé au renderer indique sélectionné, survolé, glissé. Pendant un glisser, la position dessinée est celle du glisser en cours, pas celle du modèle. Les rangées de pistes sont des fonds alternés, la piste sélectionnée est teintée ; la tête de lecture est un trait vertical.

## Hit-test et sélection

- Hit-test : `TimelineHitTest.HitTestTrack` (ou `HitTestTrackPrecise` avec l'option) sur la piste sous le curseur. Un item instantané est touché dans un rayon de 14 px (`ItemHitRadius`) autour de son temps (distance au centre de la rangée), pas dans un carré fixe ; un item `Duration` ou `Range` est touché sur sa barre élargie de 5 px de chaque côté (`ResizeHandleWidth`) et dans la rangée (2 px de marge verticale). Le premier item `Duration` ou `Range` touché l'emporte ; à défaut, l'item instantané le plus proche (voir `timeline-generic.md` pour le mode précis).
- Au relâchement du bouton gauche dans la zone du temps (hors glisser), le viewport sélectionne la piste sous le curseur et l'item touché ; sans item touché, il déplace aussi la tête de lecture à l'instant du clic (`TimeScrubbed` ou `Adapter.OnCurrentTimeChanged`, sans notification de sélection d'item).
- API de sélection : `SetSelectedItemId(id, notify)`, `SetSelectedTrackId(id, notify)`, événements `SelectedItemChanged(TimelineItem?)` et `SelectedTrackChanged(TimelineTrack?)`. Sélectionner un item sélectionne aussi sa piste. Il n'y a qu'un item et qu'une piste sélectionnés. Pas de propriété publique `SelectedEvent` : l'identifiant est dans `ViewState`.
- Un survol met à jour l'item survolé et son infobulle (`TimelineItem.ToolTipText`).

## Intégration avec une surface d'inspection

Le contrôle expose `SelectedItemChanged` et `SelectedTrackChanged` ; le parent connecte sa propre logique d'inspection. Dans l'éditeur Animation2D, `Animation2dTimelineControl` traduit ces événements en index (`ItemSelected`, `TrackSelected`) pour `Animation2dAssetInspectorPanel`, qui édite les propriétés.

## Performance

Le dessin est concentré dans `TimelineRuler` et `TimelineViewport` : pas de contrôle enfant par item, items hors zone ignorés, conversions temps/pixels centralisées dans `TimelineViewTransform`, graduations limitées à la zone visible.

> **Unverified:** l'absence d'allocation par frame dans le dessin et la gestion des survols n'a pas été auditée. Constat lu : `TimelineViewport.DrawItems` crée un `TimelineRenderContext` à chaque dessin et résout la police à chaque dessin.

## Tests

`CasaEngine.Tests/Editor/` : `TimelineViewTransformTests`, `TimelineEditingTests` (hit-test, format du temps), `TimelinePreciseHitTestTests`, `TimelineVerticalScrollTests`, `TimelineRulerDragTests`, `TimelineGrabOffsetTests`, `TimelinePlayheadFollowTests`, `TimelineTimeTextWidthTests`.
