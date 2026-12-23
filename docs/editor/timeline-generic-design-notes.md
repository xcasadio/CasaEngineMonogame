# Base générique réutilisable pour les timelines CasaEngine : notes de conception

> **Status:** Design only
> **Verified against:** `0d0ff91b6`
> **Verification:** code
> **Summary:** Parts of the generic timeline design that the code does not contain: richer track and edit types, per-domain adapters, playback controllers, extra snap modes, a public menu provider and the extraction to MGUI.
> **Code:** none yet; the built base is in `CasaEngine.Editor/Controls/Timeline/`

> **Reading note:** the body below is kept as written and several passages are contradicted by the code today. Line 53 says that a drag never changes the track of an item: `TimelineControl` declares `ItemTrackChangeCommitted` (`CasaEngine.Editor/Controls/Timeline/TimelineControl.cs:124`) and `CutsceneTimelinePanel` sets `CanChangeTrack` (`CasaEngine.Editor/Controls/CutsceneTimelinePanel.cs:1215`). Line 71 says that `CutsceneTimelineEditPolicy` refuses every resize: its `CanResizeItem` accepts the right edge of an item whose action declares a duration (`CasaEngine.Editor/Controls/Cutscenes/CutsceneTimelineEditPolicy.cs:92-95`). Line 114 says that no item enables the resize and that the Cutscene Timeline panel is read-only: `CutsceneTimelinePanel` sets `CanMove`, `CanChangeTrack` and `CanResizeEnd` on its items (`CasaEngine.Editor/Controls/CutsceneTimelinePanel.cs:1211, 1215, 1217`). Line 86 says that `CutsceneTimelineEditPolicy` always aligns on the frames: it also snaps an edge to neighbouring candidates within `SnapThresholdPixels` (`CasaEngine.Editor/Controls/Cutscenes/CutsceneTimelineEditPolicy.cs:24, 39-44`), as ADR-0280 describes. The sentence about `Markers` and `Items` of `TimelineSnapMode` still holds (no use in `CasaEngine.Editor` outside the enum).

L'état réel du contrôle est décrit dans [timeline-generic.md](timeline-generic.md). Ce fichier garde, sans changer le fond, ce que le code ne contient pas (vérifié par lecture de `CasaEngine.Editor/Controls/Timeline/`, `Animation2dTimelineControl.cs`, `CutsceneTimelinePanel.cs`).

## Propriétés de piste non construites

`TimelineTrack` n'a aujourd'hui que `Id`, `Label` et `IsEditable`. Le design prévoyait en plus :

```csharp
public string TrackType { get; set; } = string.Empty;   // Actor, SpritePart, AnimationEvent, Audio, Camera, Marker, Property
public bool IsVisible { get; set; } = true;
public bool IsLocked { get; set; }
public object? Source { get; set; }                      // objet métier associé
```

| Propriété | Rôle prévu |
|---|---|
| `TrackType` | Type logique de la piste |
| `IsVisible` | La piste est affichée |
| `IsLocked` | La piste est verrouillée (les policies d'exemple refusent un déplacement vers une piste verrouillée) |
| `Source` | Objet métier associé à la piste |

Le modèle prévu nommait aussi la durée `Duration` ; le code utilise `TimelineModel.DurationSeconds`.

## Intentions d'édition typées

Le design prévoyait des événements publics qui remontent une édition typée :

```csharp
public event Action<TimelineItem, TimelineItemEdit>? ItemEditCommitted;
public event Action<TimelineItem, TimelineTrack, float>? DuplicateRequested;

public sealed class TimelineItemEdit
{
    public Guid ItemId { get; set; }
    public Guid TrackId { get; set; }
    public float StartTime { get; set; }
    public float Duration { get; set; }
    public TimelineEditKind EditKind { get; set; }
}

public enum TimelineEditKind { Move, ResizeStart, ResizeEnd, MoveToTrack, MoveAndResize }
```

Le code a `ItemTimeEditCommitted(TimelineItem, float)` et `ItemResizeCommitted(TimelineItem, float, float)`, et `DuplicateRequested(TimelineItem, float)` ; il n'y a ni `TimelineItemEdit` ni `TimelineEditKind`, et un glisser ne change jamais la piste d'un item (`ITimelineAdapter.MoveItem` reçoit la piste d'origine).

## Adapters par domaine

Le design prévoyait un adapter par domaine, qui transforme les intentions du contrôle en modifications de l'asset et reconstruit le modèle :

```text
AnimationTimelineAdapter  : ITimelineAdapter   (modèle bâti depuis l'asset d'animation)
CutsceneTimelineAdapter   : ITimelineAdapter   (acteur -> TimelineTrack, commande -> TimelineItem)
```

- Aucun des deux n'existe. L'intégration Animation2D est faite par `Animation2dTimelineControl`, qui hérite de `TimelineControl` et implémente lui-même `ITimelineAdapter` et `ITimelineContextMenuProvider`.
- Il n'y a pas de `CutsceneTimelineAdapter` : le modèle cutscene est un arbre d'actions, et la timeline cutscene est une projection (ADR-0135, ADR-0137, ADR-0141 ; voir [cutscene-editor.md](cutscene-editor.md)).
- Le mapping prévu pour une cutscene à plat (`Cutscene Actor -> TimelineTrack`, `Cutscene Command -> TimelineItem`, `Kind = Duration` si `command.Duration > 0`) n'a pas d'équivalent dans le code.
- Le design prévoyait que le contrôle remplace son modèle par `_adapter.BuildModel()` après chaque édition. Le code ne le fait pas : `ITimelineAdapter.BuildModel()` n'est appelé par aucun code du contrôle, et `Animation2dTimelineControl` renvoie simplement son modèle courant.

## Policy d'édition de cutscene avec validation de chevauchement

Le design prévoyait une policy `CutsceneTimelineEditPolicy` qui refuse le chevauchement de deux items `Duration` sur une même piste d'acteur (`ValidateMove` renvoyait `TimelineValidationResult.Error("Two commands cannot overlap on the same actor track.")`), avec un `CanResizeItem` qui accepte tout item `Duration` de durée valide. Le code a une `CutsceneTimelineEditPolicy` qui ne fait autre chose que l'alignement sur les images de la preview, le plancher `LowestInstantSeconds`, et refuse tout resize et toute insertion ; sa `ValidateMove` renvoie toujours `Valid`.

## Contrôleurs de playback par domaine

Le design prévoyait un contrôleur de lecture par domaine :

```csharp
public sealed class AnimationTimelinePlaybackController : ITimelinePlaybackController { /* Play/Pause/Stop/Seek/Update avance CurrentTime */ }
public sealed class CutsceneTimelinePlaybackController : ITimelinePlaybackController { /* pilote un CutsceneRunner */ }
```

Le code a seulement `Animation2dTimelinePlaybackController` (le temps est lu par callback, `Update` ne fait rien). Il n'y a ni `CutsceneTimelinePlaybackController` ni `CutsceneRunner`. Pour la cutscene, le transport est `CutscenePreviewTransport` (voir [cutscene-editor.md](cutscene-editor.md)).

## Modes de snap non construits

`TimelineSnapMode` déclare `Markers` et `Items`, prévus pour accrocher le temps aux marqueurs et aux autres items. Aucune policy ne les traite : `Animation2dTimelineEditPolicy` gère `Frame` et `Step`, `CutsceneTimelineEditPolicy` aligne toujours sur les images.

## Exemples de policy d'animation et de snap par image

Le design donnait, pour une policy d'animation, un `CanResizeItem` limité aux items `Kind == Duration` avec `CanResizeEnd`, et un `CanMoveItem` qui refuse une piste verrouillée (`IsLocked`, absent du modèle). Le code a `Animation2dTimelineEditPolicy` : `CanMoveItem` = `item.CanMove && targetTrack.IsEditable`, `CanResizeItem` = `item.IsEditable && newDuration >= 0`.

## Menu provider public

Le design prévoyait `ITimelineContextMenuProvider` avec une seule méthode `CreateContextMenu(TimelineControl, TimelineTrack?, TimelineItem?, float)` et des providers `AnimationTimelineContextMenuProvider`, `CutsceneTimelineContextMenuProvider`, `AudioTimelineContextMenuProvider`. Le code a une interface `internal` avec une seconde méthode (`CreateTrackHeaderContextMenu`), implémentée par `Animation2dTimelineControl` et `CutsceneTimelinePanel` ; il n'y a pas de classes provider séparées.

## Rendus spécialisés

Prévus : `AnimationTimelineItemRenderer` (losanges avec icônes) et `AudioTimelineItemRenderer` (forme d'onde). Seul `CutsceneTimelineItemRenderer` existe en plus de `DefaultTimelineItemRenderer`. Il n'y a aucune timeline audio ni de type d'asset audio adapté.

## Timelines gameplay et audio

Le design citait comme usages futurs : timeline audio (clips, fades, markers), timeline gameplay (triggers, actions, conditions, scripts), éditeur de particules ou de caméra. Aucun n'existe dans le dépôt.

## Extraction vers MGUI

À moyen terme, le contrôle pourrait être extrait vers `MGUI.Controls.Timeline`, seulement s'il ne dépend plus de types CasaEngine : il ne devrait alors dépendre que de concepts d'UI génériques (contrôle, panneau, barre de défilement, contexte de dessin, événements souris et clavier, thème générique) et jamais de `CutsceneAsset`, de l'asset d'animation, de `World`, de `Entity`, de la palette de thème de l'éditeur ni de l'inspecteur. Le contrôle actuel utilise `EditorThemePalette` (`CasaEngine.Editor.Styling`).

## Hit-test : zones non produites

`TimelineHitTestArea` déclare `TrackHeader`, `Ruler` et `Playhead` en plus de `None`, `TrackBody`, `ItemBody`, `ResizeStart`, `ResizeEnd`. `TimelineHitTest.HitTestTrack` et `HitTestTrackPrecise` ne renvoient que ces cinq dernières ; les trois autres zones sont déclarées mais non produites.

## Ordre de migration et V1 cutscene prévus

Le design découpait la migration en neuf étapes : renommer sans changer le comportement, ajouter `Duration` et `Kind`, rendre les items, hit-test générique, resize, `ITimelineEditPolicy`, `ITimelineAdapter`, adapter animation, adapter cutscene. Les étapes 1 à 7 sont dans le code (le resize est câblé mais aucun item ne l'active, voir `timeline-generic.md`) ; les étapes 8 et 9 ne le sont pas sous la forme prévue (voir « Adapters par domaine »). Le minimum prévu pour une V1 cutscene (durée, `Kind`, `DrawDurationItem`, hit-test des blocs, `MoveItem`, `ResizeItem`, adapter et policy cutscene) a été remplacé par le panneau Cutscene Timeline en lecture seule.

## Usage final prévu

```csharp
AnimationTimelineAdapter adapter = new(animationAsset);
TimelineControl timeline = new();
timeline.SetModel(adapter.BuildModel());
timeline.EditPolicy = new AnimationTimelineEditPolicy();
timeline.ContextMenuProvider = new AnimationTimelineContextMenuProvider(adapter);
timeline.PlaybackController = new AnimationTimelinePlaybackController(animationAsset);
```

et l'équivalent pour la cutscene avec `CutsceneTimelineAdapter`, `CutsceneTimelineEditPolicy`, `CutsceneTimelineContextMenuProvider` et `CutsceneTimelinePlaybackController(cutsceneRunner)`. Aucun de ces types d'adapter, de provider ou de contrôleur nommés n'existe ; `ContextMenuProvider` est `internal`.
