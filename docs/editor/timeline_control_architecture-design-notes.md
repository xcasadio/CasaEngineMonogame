# Architecture du contrôle Timeline : notes de conception

> **Status:** Design only
> **Verified against:** `0d0ff91b6`
> **Verification:** code
> **Summary:** Ideas for the timeline control that the code does not contain: header action buttons, per-track mute, lock and visibility, a vertical hover guide and drag guides, a `ViewChanged` event, vertical zoom, multiple selection, typed tracks and dirty flags.
> **Code:** none; the built control is in `CasaEngine.Editor/Controls/Timeline/`

> **Reading note:** the body below is kept as written and two passages are contradicted by the code today. Line 35 says that multiple selection is not built: `TimelineViewState.ExtraSelectedItemIds` exists (`CasaEngine.Editor/Controls/Timeline/TimelineViewState.cs:15`) and the Cutscene timeline is built with `multiSelect: true` (`CasaEngine.Editor/Controls/Cutscenes/CutsceneTimelineControl.cs:42`). Line 40 says that no consumer enables resizing: `CutsceneTimelinePanel` sets `CanResizeEnd = canResize` (`CasaEngine.Editor/Controls/CutsceneTimelinePanel.cs:1217`).

L'état réel du contrôle est décrit dans [timeline_control_architecture.md](timeline_control_architecture.md). Chaque point ci-dessous a été cherché dans `CasaEngine.Editor/Controls/Timeline/` et n'y existe pas (lecture des fichiers du dossier).

## Coin supérieur gauche

Le `CornerHeader` n'affiche aujourd'hui que du texte (`Tracks` par défaut, `CornerHeaderText` pour le changer). Il pourrait accueillir plus tard des boutons globaux : ajouter une track, masquer toutes les tracks, verrouiller toutes les tracks, ouvrir un menu de configuration.

## En-têtes de pistes

Le `TrackHeaderPanel` affiche le nom de chaque piste, la sélection et le renommage en ligne. Il pourrait afficher en plus : l'icône du type de piste, un bouton mute, un bouton lock, un bouton visibility. `TimelineTrack` n'a que `Id`, `Label` et `IsEditable` (voir [timeline-generic-design-notes.md](timeline-generic-design-notes.md)).

## Overlays du viewport

Le viewport dessine le fond, les rangées, la grille, la tête de lecture et les items (avec les états sélectionné, survolé, glissé). Il pourrait dessiner aussi, comme un canvas spécialisé plutôt qu'avec un overlay global posé au-dessus du contrôle (un overlay global complique le clipping, le calcul des coordonnées locales, le scroll horizontal, la synchronisation avec la règle, le hit testing et les interactions futures) :

- une ligne verticale sous la souris ;
- des guides de drag.

## Événement de vue

`TimelineControl` pourrait exposer un événement `ViewChanged` « si nécessaire » (changement de zoom ou de défilement). Il n'existe que `PixelsPerSecondChanged`.

## Évolutions envisagées

- Zoom vertical.
- Sélection multiple (la sélection est un seul item et une seule piste).
- Pistes typées : audio, hitbox, particle, gameplay.
- Undo/redo géré par le contrôle (l'annulation d'Animation2D est gérée par le panneau qui possède le document, pas par le contrôle).
- Dirty flags dans le layout si celui-ci devient plus complexe.
- Preview de l'animation pilotée par le contrôle (la preview d'Animation2D est pilotée par son panneau, le contrôle ne lit que le temps courant).
- Pour les items avec durée : redimensionnement activé par un consommateur (`CanResizeStart` / `CanResizeEnd`, aucun consommateur actuel).
