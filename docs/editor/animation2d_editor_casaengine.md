# Éditeur d’animations 2D pour CasaEngine

> **Status:** Partial
> **Verified against:** `400d3b82`
> **Summary:** The Animation2D editor for `.anim2d` assets: composed animations (parts, property tracks, events), a preview viewport, a timeline with editing, an inspector and undo; the conceptual model and later versions are in the design notes.
> **Code:** `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs`, `Animation2dTimelineControl`, `CasaEngine/Framework/Assets/Animations/Animation2dData.cs`

Le modèle conceptuel (bibliothèque de sprites, clips, interpolations, runtime `AnimationPlayer2D`, format JSON versionné), le panneau de validation et les versions suivantes sont dans [animation2d_editor_casaengine-design-notes.md](animation2d_editor_casaengine-design-notes.md). Décisions : [ADR-0015](../decisions/0015-animation2d-editor-v1.md).

## Objectif

Éditer les assets `.anim2d` utilisés par le moteur et l’éditeur. Une animation 2D est composée : plusieurs parties (sprites) ayant chacune leur position, rotation, visibilité, ordre d’affichage et flips, animés par des pistes ; plus des événements.

Contraintes qui s’appliquent au code :

- l’extension `.anim2d` et le contrat chargé par `Animation2dData` sont conservés ;
- le modèle est basé sur le temps (`time_seconds`), pas sur des images ;
- le runtime ne dépend pas de l’éditeur : les types de données sont dans `CasaEngine/Framework/Assets/Animations/`, l’éditeur dans `CasaEngine.Editor/Controls/`.

## Format `.anim2d`

Classe `Animation2dData` (`CasaEngine/Framework/Assets/Animations/Animation2dData.cs`), chargée par `Load(JObject)` ; le loader est enregistré dans `AssetLoaderRegistry` pour `typeof(Animation2dData)`.

| Clé | Contenu |
|---|---|
| `animation_type` | `Once` (défaut si absent), `PingPong` ou `Loop` (enum `AnimationType`) |
| `event_track_name` | Nom de la piste des événements sans partie cible |
| `parts` | Liste de parties (`Animation2dPartData`) |
| `tracks` | Liste de pistes (`Animation2dTrackData`) |
| `events` | Liste d’événements (`AnimationEventAsset`) |
| `collision_keyframes` | Jeux de fixtures de collision par temps (`Animation2dCollisionKeyframeData`) |

- Partie : `id`, `name`, `default_sprite_id`, `default_position`, `default_rotation`, `default_draw_order`, `default_visible` (vrai par défaut), `default_flip_x`, `default_flip_y`.
- Piste : `lane_id`, `name`, `target_part_id`, `property` (`Sprite`, `Position`, `Visible`, `DrawOrder`, `FlipX`, `FlipY`, `Rotation`, `Corners`), `interpolation` (seule valeur : `Step`), et une liste de keyframes selon la propriété : `sprite_keyframes`, `position_keyframes`, `visible_keyframes`, `draw_order_keyframes`, `flip_keyframes` (partagée par `FlipX` et `FlipY`), `rotation_keyframes`, `corner_keyframes`. Chaque keyframe a `time_seconds` et `value` (sauf `corner_keyframes` : `enabled`, `top_left`, `top_right`, `bottom_left`, `bottom_right`, `source_offset`). Les valeurs sont tenues jusqu’à la clé suivante (`Step`).
- Événement : `time_seconds`, `event_name`, `sprite_asset_id` (écrit seulement s’il n’est pas vide), `target_part_id` (écrit seulement s’il n’est pas vide).
- Noms réservés : `Animation2dEventNames.ChangeSprite` (`changeSprite`) et `Restart` (`restart`). À la lecture, un événement `restart` n’est pas gardé ; s’il y en avait un et que `animation_type` est absent, le type devient `Loop`. L’écriture n’émet jamais d’événement `restart`.
- Les événements sont triés par `target_part_id` puis par temps puis par nom (`SortEventsByLaneAndTime`) ; les `collision_keyframes` par temps.
- `GetDurationSeconds()` est le plus grand temps parmi les keyframes de toutes les pistes (corners compris), les événements et les `collision_keyframes`.
- Piste de coins (`Corners`, ADR-0069) : une partie peut être dessinée comme un quad libre à quatre coins. L’éditeur ne la crée pas et ne l’affiche pas dans la timeline ; il la conserve : le snapshot d’annulation écrit `corner_keyframes` quand la liste n’est pas vide.

Écriture : `EditorAssetWriterService.SaveAsset(..., EditorAssetSaveSource.Animation2dEditorPanel)` appelle `EditorAssetJsonSerializer.SaveAnimation2dData` (`CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`), qui écrit `parts`, `tracks`, `events` seulement s’ils ne sont pas vides, et `collision_keyframes` quand la liste n’est pas vide.

Le type `AnimationType.PingPong` existe dans l’enum ; l’échantillonneur (`Animation2dCompositionSampler`) ne distingue que `Loop` des autres valeurs, et le sélecteur de type de l’éditeur propose seulement `Once` et `Loop`.

## Organisation de l’éditeur

L’ouverture d’un `.anim2d` (`GameEditor.TryOpenAnimation2dAsset`) crée un document `Animation2dAssetInspectorPanel` par asset (identifiant de panneau préfixé par `EditorPanelIds.Animation2dAssetDocumentPrefix`). Il alimente trois surfaces :

| Surface | Contenu | Code |
|---|---|---|
| Viewport (document) | Preview de l’animation dans un monde isolé, caméra 2D de face, sans sélection, gizmo ni overlay d’éditeur | `CreateContent`, `WorldViewportPanel` |
| Inspector | Type d’animation (Once / Loop), puis soit l’édition de la partie de la piste sélectionnée, soit l’édition de la keyframe ou de l’événement sélectionné | `CreateInspectorContent`, `Animation2dInspectorView` |
| Timeline (panneau `EditorPanelIds.Animation2dTimeline`) | Boutons Play, Pause, Stop, temps courant/durée, zoom, puis le contrôle de timeline | `CreateTimelineContent`, `Animation2dTimelinePanel`, `Animation2dTimelineControl` |

### Preview

- `RebuildPreviewState` construit une composition (`Animation2dCompositionAdapter.Create`), résout les sprites référencés (`Animation2dSpriteReferenceCollector`), calcule les bornes (`Animation2dBoundsCalculator`) pour centrer l’animation, et recrée un monde de preview avec une entité portant un `AnimatedSpriteComponent`. Le nombre de références de sprite non résolues est affiché dans la ligne d’état.
- Play relance depuis le début une animation non bouclée arrêtée en fin ; Pause arrête ; Stop arrête et revient à 0. Pendant la lecture, le temps avance dans `Update` du panneau ; une animation non bouclée s’arrête à sa durée, une animation `Loop` boucle.
- Au runtime, le sampler (`Animation2dCompositionSampler.DispatchEventRange`) remet à un gestionnaire chaque événement dont le temps est dans l’intervalle avancé ; `AnimatedSpriteComponent` les relaie par son événement `AnimationEventTriggered` quand la politique d’exécution du monde laisse passer les notifications gameplay (`RaiseGameplayNotifications`, vrai par défaut). Le composant n’applique aucun changement de sprite sur un événement : le sprite affiché vient de la piste `Sprite`.
- Le déplacement de la tête de lecture dans la règle de la timeline (clic) positionne la preview (`SeekPreviewTime`).

### Timeline

Une piste (lane) par partie (`Animation2dPartData.Id`), puis une piste par partie cible des pistes ou événements qui n’est pas déclarée en `parts`, puis, s’il existe des événements sans partie cible, une piste des événements globaux nommée par `GetEventTrackName()`.

- Chaque keyframe des pistes `Sprite`, `Position`, `Visible`, `DrawOrder`, `FlipX`, `FlipY`, `Rotation` devient un item instantané (losange) ; les événements persistés (`events`) aussi. La piste `Corners` et les `collision_keyframes` ne sont pas affichés.
- Édition : déplacer un item dans le temps, dupliquer, supprimer, copier et coller, insérer (Insert ou menu contextuel : sous-menu « Add at cursor » / « Add at playhead » avec `attachment`, `localPositionOffset`, `visible`, `flipX`, `flipY`, `rotation`, `drawOrder`, `custom event`), renommer une piste (en ligne), ajouter une piste (« Add new track ») et supprimer une piste. Un événement personnalisé créé par l’éditeur s’appelle `NewEvent` ; un doublon exact au même temps est refusé (« An identical event already exists at this time. »).
- Le snap est désactivé (`SnapSettings.IsEnabled = false`) ; le zoom va de 0,5 à 5 fois 96 pixels par seconde ; le défilement horizontal et le zoom à la molette viennent du contrôle générique (voir [timeline-generic.md](timeline-generic.md)). Il n’y a pas de redimensionnement : tous les items sont instantanés.

### Inspector

- Sans sélection de keyframe : la partie de la piste sélectionnée est éditable (nom, sprite par GUID, position X/Y, rotation, draw order, visible, flip X/Y). Sans piste : « Timeline is empty. Use Insert or right click in the timeline to add an item. » et un bouton « Add track ».
- Avec une keyframe sélectionnée : le temps, puis la valeur selon la propriété (sélecteur de sprite, Pos X / Pos Y, case à cocher pour `Visible` / `FlipX` / `FlipY`, entier pour `DrawOrder`, flottant pour `Rotation`). Pour un événement persisté : son type (`event_name`) et, pour un événement `changeSprite`, un sélecteur de sprite.

### Historique et sauvegarde

- Chaque modification passe par `ExecuteHistoryMutation` : un instantané JSON avant et après est comparé et, s’il diffère, une commande annulable est enregistrée dans `EditorHistoryService` (contexte `EditorHistoryContextKind.Animation2d`).
- L’état modifié est suivi (`IsDirty`, `DirtyStateChanged`) ; `TrySaveLoadedAsset` écrit le fichier (voir plus haut), `ReloadFromDisk` recharge un asset non modifié.

> **Limite lue dans le code :** l’instantané d’historique (`SerializeAnimationData`) n’écrit pas `collision_keyframes`, alors que `ApplyHistorySnapshot` reconstruit l’asset à partir de cet instantané et que `ExecuteHistoryMutation` l’applique après chaque modification dans un contexte d’historique. Pour un asset qui porte des `collision_keyframes`, ils ne sont donc pas dans l’asset gardé en mémoire après une modification annulable (et pas dans le fichier à l’enregistrement suivant). Je l’ai constaté en lisant le code, pas en l’exécutant.

## Tests

`CasaEngine.Tests/Animation/` : `Animation2dAuthoringDataTests` (chargement, événement `restart` hérité, type `Loop`, sérialisation), `Animation2dCompositionSamplerLoopWrapTests`, `Animation2dCornerTrackTests`, `Animation2dCollisionTimelineTests` ; `CasaEngine.Tests/EditorServices/Animation2dCornerTrackSerializationTests` ; `CasaEngine.Tests/Editor/TimelineEditingTests` (policy Animation2D).

## Non vérifié

> **Unverified:** le comportement réel dans l’éditeur lancé (glisser, menus, rendu de la preview, centrage), le contenu exact de chaque ligne d’état n’ont pas été exécutés ni lus en détail ; seuls les types, les clés de format, le panneau d’inspection (`Animation2dAssetInspectorPanel`, 4800 lignes, lu par parties) et la sérialisation l’ont été.
