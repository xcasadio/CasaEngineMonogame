# Système de séquences scriptées avec commandes séquentielles async/coroutine

## Objectif

Ce document décrit une architecture simple et robuste pour gérer des séquences scriptées dans un moteur de jeu comme CasaEngine.

Le but n’est pas de créer tout de suite un éditeur complet de type Unity Timeline ou Unreal Sequencer.  
La première version doit permettre d’écrire des cinématiques et événements de gameplay sous forme de scripts séquentiels non bloquants.

Exemples de séquences ciblées :

- déplacer un personnage vers un PNJ ;
- jouer une animation ;
- ouvrir un dialogue ;
- bloquer les inputs joueur ;
- déplacer la caméra ;
- jouer un son ;
- attendre quelques secondes ;
- déclencher un flag de quête ;
- restaurer l’état du gameplay à la fin.

L’approche recommandée pour une V1 est :

```text
CutsceneAsset CasaEngine
    ↓
CutsceneDirector dans World
    ↓
World.CoroutineManager
    ↓
Coroutine CasaEngine frame par frame
    ↓
Fin, Stop ou debug
```

---

## Décisions CasaEngine V1 validées

Ces décisions priment sur les exemples conceptuels plus bas dans le document.

Pour CasaEngine V1 :

- utiliser `World.CoroutineManager` ;
- ne pas créer de nouveau `CutsceneRunner` ;
- ajouter `CutsceneDirector` directement dans `World` ;
- garder `CutsceneDirector` comme façade sans `Update` séparé ;
- limiter la V1 à `Wait`, `Sequence`, `Parallel`, `Stop`, debug, validation, sérialisation asset CasaEngine et affichage éditeur lecture seule ;
- exclure les commandes gameplay de la V1 ;
- ne pas inventer `InputManager`, `DialogueSystem`, `CameraManager`, `QuestSystem`, `AudioSystem`, `CharacterController` ou `Animator` ;
- charger `CutsceneAsset` via le système d’assets CasaEngine ;
- utiliser des actions typées au lieu de `Dictionary<string, string>` ;
- ne pas implémenter `CompleteImmediately` en V1.

Les exemples de déplacement, animation, dialogue, caméra, input, quêtes et audio sont donc des pistes futures. Ils ne doivent pas être transformés en tâches V1 tant que les systèmes CasaEngine correspondants n’ont pas été identifiés.

---

## État implémenté au 2026-05-23

La frontière V1/V2 a déjà bougé dans le code : CasaEngine ne se limite plus à `Wait`, `Sequence` et `Parallel`. Un premier mouvement gameplay `MoveTo` est maintenant implémenté au-dessus du `CharacterController`.

Runtime :

- `CasaEngine.Framework.Cutscenes.CutsceneAsset` hérite de `ObjectBase` et expose `Version` et `RootAction` ;
- les actions typées actuellement supportées sont `WaitCutsceneActionData`, `MoveToCutsceneActionData`, `SequenceCutsceneActionData` et `ParallelCutsceneActionData` ;
- `MoveToCutsceneActionData` porte `entity`, `destination`, `stopping_distance` et `timeout_seconds` ;
- `UnknownCutsceneActionData` conserve les types non reconnus afin que la validation puisse les signaler proprement ;
- `CutsceneValidator` valide `RootAction`, `Wait.seconds >= 0`, `MoveTo.entity`, `MoveTo.stopping_distance`, `MoveTo.timeout_seconds`, les actions inconnues, et signale les `Sequence`/`Parallel` vides en warning ;
- `CutsceneAssetJsonSerializer` charge/sauve l’arbre d’actions typées avec discriminateur `type`, y compris les paramètres de `MoveTo` ;
- `Constants.FileNameExtensions.Cutscene` ajoute l’extension `.cutscene` ;
- `CutsceneAssetLoader` charge les assets `.cutscene` via `AssetContentManager` ;
- `AssetLoaderRegistry` enregistre le loader pour `CutsceneAsset` ;
- `World` possède `CutsceneDirector` et l’arrête dans `World.Clear()` ;
- `CutsceneDirector.Play(CutsceneAsset)` démarre une coroutine via `World.CoroutineManager` ;
- `CutsceneActionCoroutineFactory` exécute `MoveTo` en résolvant l’entité cible par nom, en ajoutant au besoin un `CharacterControllerMoveToDriverComponent`, puis en attendant la fin du déplacement ou le timeout ;
- `CharacterControllerMoveToDriverComponent` prend `CharacterControlMode.Cutscene`, convertit une destination monde XZ en `SetMoveIntent(Vector2)`, et restaure le mode précédent à l’arrivée, à l’annulation ou au timeout ;
- en parallèle du runtime cutscene, le repo contient déjà une base navigation réutilisable pour la V2 : `NavigationGrid2D`, `GridPathfinder2D`, `NavigationPath`, `NavigationQuery`, `NavigationAgentComponent`, `CharacterControllerNavigationDriverComponent` et `CharacterControllerSteeringBridgeComponent` ;
- `CutsceneDirector.Stop()` arrête les coroutines possédées par le director, annule les `CharacterControllerMoveToDriverComponent` encore actifs et retire ces composants runtime de leurs entités ;
- `CutsceneDebugSnapshot` expose l’état runtime, l’asset courant, le handle actif, les messages de validation et les coroutines actives liées à la cutscene.

Éditeur :

- `CutsceneReadOnlyDocumentBuilder` construit un modèle lecture seule à partir d’un `CutsceneAsset` et d’un snapshot runtime optionnel ;
- `CutsceneAssetInspectorPanel` affiche l’asset `.cutscene`, son arbre d’actions, ses paramètres `Wait` et `MoveTo`, ses erreurs/warnings de validation et l’état runtime disponible ;
- `GameEditor` ouvre les fichiers `.cutscene` comme documents d’éditeur lecture seule ;
- aucune édition, sauvegarde, timeline, preview avancée ou commande gameplay n’a été ajoutée.

Validation exécutée :

```text
dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj -c Debug --no-restore --filter FullyQualifiedName~Cutscenes
Résultat : 15 tests verts

dotnet build CasaEngine.Editor.MonoGame.sln -c Debug --no-restore
Résultat : build OK ; warnings existants hors scope sur le repo
```

Conséquence importante : une cutscene peut déjà être chargée, validée, jouée, arrêtée et inspectée, et elle peut maintenant déplacer visiblement un acteur si l’entité ciblée possède un `CharacterControllerComponent`. En revanche, le runtime cutscene n’utilise pas encore la navigation calculée (`NavigationAgentComponent` / `GridPathfinder2D`) et ne couvre ni caméra, ni dialogue, ni input, ni flags gameplay.

Ajout de l’ADR-0088 : un monde lance une cutscene au chargement (clé `.world` `startup_cutscene_asset_id`), quatre actions `WaitFrames`, `FadeScreenFrames`, `OpenScreen` et `ChangeWorld` (une image y est une mise à jour du jeu), et l’événement `CutsceneDirector.Ended`, levé au plus une fois par lecture démarrée (exceptions : voir la section) avec l’état final `Completed`, `Stopped` ou `Failed`. Le détail est dans la section « Timed screens from a cutscene » de [data-driven-screens.md](data-driven-screens.md#timed-screens-from-a-cutscene).

Ajout de l’ADR-0129 : six actions de sprite, de boucle et de sortie sur une touche, décrites dans la section suivante (en anglais).

---

## Sprite, repeat and exit-on-input actions (ADR-0129)

Six actions let a `.cutscene` play a 2D sprite sequence from data alone: `ShowSprite`, `HideSprite`, `MoveSprite`, `TintSprite`, `Repeat` and `ExitOnInput`. The decision is [ADR-0129](../decisions/0129-cutscene-actions-drive-named-sprite-entities-over-time.md), the working example is `Projects/SpriteCutsceneSample` (its README lists the controls and the files), and the sprite component they drive is described in [static-sprite-component.md](static-sprite-component.md). Fields are snake_case, like the other actions.

### Fields

Types read by the loader: `x`, `y`, `speed` and `duration` are JSON numbers, integer or decimal, read as `float`, and must be finite (`NaN`, an infinity or a literal out of the `float` range such as `1e39` is a format error naming the key). `count` is a JSON integer; a decimal such as `2.5`, a string or a boolean is refused. `entity`, `sprite`, `mapping`, `next_cutscene` and every element of `inputs` are strings that are not blank: an empty or whitespace-only string is refused.

`color` in an action (`ShowSprite`, `TintSprite`) follows the cutscene convention of `FadeScreenFrames`: an array `[r, g, b]` (alpha 255) or `[r, g, b, a]`, each an integer from 0 to 255. An object such as `{"r": ...}`, an array of 2 or 5 entries, a decimal or a value out of 0..255 is refused. The saver always writes four entries, so a `[r, g, b]` that is read and saved comes back as `[r, g, b, 255]`. This differs from the `color` of a sprite component in a `.world`, which is an object (see the component doc).

| Action | Field | Required | Meaning |
|---|---|---|---|
| `ShowSprite` | `entity` | yes | Name of a world entity whose root component is a `StaticSpriteComponent`. |
| | `sprite` | no | Name of a catalogued `.sprite` asset to load into the component. |
| | `x`, `y` | no, together | World position of the sprite. `x` without `y`, or the opposite, is a validation error. Z is kept. |
| | `color` | no | Tint, array form above. |
| | `blend_mode` | no | Exact name of `SpriteBlendMode`: `Opaque`, `AlphaBlend`, `Additive` or `Subtractive`. Any other value is a format error. |
| `HideSprite` | `entity` | yes | |
| `MoveSprite` | `entity`, `x`, `y`, `speed` | yes | Target position, and speed in world units (pixels) per second. `speed` must be greater than 0. |
| `TintSprite` | `entity`, `color`, `duration` | yes | Target colour, and duration in seconds. `duration` must be at least 0. |
| `Repeat` | `count`, `actions` | `count` yes | Integer of at least 0; 0 repeats without end. `actions` is a list, like the one of `Sequence`. |
| `ExitOnInput` | `mapping`, `inputs`, `next_cutscene` | yes | Name or id of a catalogued `.buttonsMapping`; a list of entry names of that mapping, at least one; name or id of a catalogued cutscene. |

An absent `ShowSprite` field keeps the value the sprite has. `ShowSprite` makes the entity visible (`Entity.IsVisible`) and stops the motion and the tint in progress; `HideSprite` makes it invisible and stops both too.

Example, the sprite actions of one lap:

```json
{ "type": "Repeat", "count": 0, "actions": [
  { "type": "ShowSprite", "entity": "orb-left", "sprite": "orb", "x": -200, "y": 35, "color": [128, 128, 128], "blend_mode": "Additive" },
  { "type": "MoveSprite", "entity": "orb-left", "x": -60, "y": 35, "speed": 120 },
  { "type": "TintSprite", "entity": "orb-left", "color": [255, 255, 255], "duration": 1 },
  { "type": "Wait", "seconds": 1.2 },
  { "type": "HideSprite", "entity": "orb-left" }
] }
```

### Time rule

- Motion and tint are counted in seconds and pixels per second, not in frames. A consumer that counts frames converts them.
- The four sprite actions are instantaneous: they start the motion or the tint (or change the sprite) and the sequence continues in the same frame. Waiting is up to a following action such as `Wait`.
- The state lives on the `StaticSpriteComponent` and advances in its `Update`, with the time the entity update receives (the scaled game time, like `Wait`). In `World.Update` the runtime systems, coroutines included, run before the entity loop. An action started in frame U therefore already advances in the entity update of the same frame U. A motion or tint advances only while the entity is updated.
- A move follows the straight line to the target at constant speed and sets the target exactly on arrival; only X and Y change. A tint is linear per channel, rounded to the nearest integer, and sets the target exactly at the end; a duration 0 sets it at once. A new `MoveSprite` or `TintSprite` replaces the one in progress.

### Repeat

- Each lap plays the children in sequence. `count` N plays N laps; 0 plays without end until the cutscene stops. A finite `count` with an empty list ends at once. An empty list is a validation warning, as for `Sequence`.
- **Zero-frame guard.** A lap of an endless `Repeat` that ends without any frame passing (only instant children, or an empty list) fails the play (`Failed`, the message names `Repeat`) instead of freezing the game. Add a `Wait` or another action that takes time.
- A finite `Repeat` has no such guard: a huge `count` with only instant children plays every lap inside one update.
- A child that fails, or a play that is replaced, ends the `Repeat`. Stopping the cutscene during a lap runs nothing more.

### At

- `{ "type": "At", "seconds": 1.5, "actions": [ ... ] }` waits `seconds` from the moment it starts, then plays its children in sequence. It is the same as `Sequence[Wait(seconds), ...]`, with the delay kept as one explicit number.
- **Placement in a `Parallel`.** All the branches of a `Parallel` start together, so the `At` actions of a `Parallel` are clips placed at their own times: `seconds` is the time of the clip in that block. The branches of a `Parallel` start one update after the `Parallel` itself, as before.
- `seconds` is a JSON number, integer or decimal, and must be finite; a missing key reads as 0. A negative value, or a value that is not a number, is a validation error naming `At.seconds`. An empty `actions` list is a validation warning, as for `Sequence`. A 0 or absent delay does not wait and loses no frame compared with a `Sequence`.
- The saver writes `seconds`, then `actions`. The schema version does not change: an engine without `At` loads it as an unknown type and refuses the cutscene with an error, instead of playing it wrongly.
- Observation: `ActionStarted` is raised for the `At` when it starts, then for each child as it starts, and `ActionEnded` for the `At` after its last child ended. Stopping the cutscene during the wait, or during a child, runs nothing more. A child that fails ends the `At`.
- The editor edits `seconds` in the Inspector and the timeline shows the children of an `At` at `start + seconds` ([ADR-0141](../decisions/0141-the-cutscene-format-gains-an-at-action-and-the-timeline-places-actions-in-time.md)).

### ExitOnInput

- The action is instantaneous. It arms a watch (a coroutine owned by the director) for the rest of the play; a new `ExitOnInput` replaces the watch in progress.
- The watch keeps its own `InputMappingManager`, limited to the listed entries, so it does not collide with the mappings of the game. It updates it once per frame with the keyboard, mouse and game pad managers of the game's `InputComponent`, and reacts to the press of the frame (`Pressed` and not `PressedPreviousFrame`), not to a held input.
- **Arming rule.** The first update of the watch only records the state of the inputs and cannot trigger it. A key held when the watch is armed triggers only after a release and a new press, so the key that left a cutscene does not skip the next one.
- On a press, the watch asks the director to play `next_cutscene`. `Play` first stops the play in progress (`Ended` with `Stopped`), the watch included, then starts the next cutscene.
- **Lifetime.** The director keeps the handle of the watch and stops it before it raises `Ended`, on every end of a play: `Completed`, `Failed`, `Stopped`, and replacement by a new `Play`. No watch survives its play: a press after a `Completed` cutscene plays nothing.
- **Frame order, measured** (`ExitOnInputCutsceneActionTests`). In `CasaEngineGame.Update` the UI update (`UINavigationInput` included) runs first, then `GameManager.UpdateWorld` (`World.Update`: coroutines, then entities), then the game components through `base.Update`, `InputComponent` among them. The watch therefore reads the device state of the previous frame. With the `InputComponent` reading the press in frame P, the cutscene stops in P+1 and the first step of the next cutscene runs in P+2. An action that arms in frame U has its watch's first step, which only records, in U+1.

### Failures

- **Validation.** A cutscene with a validation error does not play: the director goes to the `Invalid` state and no `Ended` is raised for it. The validator refuses a missing required field, a field of a wrong type (see Fields), `speed` not above 0, a negative `duration` or `count`, a `color` that is not 3 or 4 integers of 0..255, `x` without `y` (or the opposite), an unknown `blend_mode`, and an empty `inputs` list. Each message names the action and the field.
- **At run time** the play ends `Failed` (`Ended` raised once, the reason logged with the action and, when there is one, the field and the value, like `OpenScreen`; the no-running-game case names only the action) when the entity is not found in the world, its root component is not a `StaticSpriteComponent`, the `sprite` is not in the asset catalogue, a mapping, an input of the mapping or a cutscene cannot be found, or the world has no running game for `ExitOnInput`.
- **Catalogue entries and loading (`ShowSprite`).** A `sprite` whose catalogue entry is not a sprite asset fails the play, and the message gives the type it is catalogued as. A sprite that cannot be loaded also fails the play, and the entity keeps its current sprite: the component builds the new sprite before it gives the old one back. `ShowSprite` checks the entity, the component and the catalogue entry before it changes anything.

### Limits

- **Motion and tint outlive the cutscene (O2).** Their state is on the component: when the cutscene stops, a move or tint in progress continues until it ends. Nothing freezes them.
- **The same press can reach the UI navigation (O4).** The watch reads the devices on its own and does not consume the press, so a screen that binds the same key, a skippable video for example, sees it too.
- **The game pad is read without window focus (O5).** The engine reads the game pad even when the window has no focus, so a press in another application can trigger an `ExitOnInput` (seen at the Launcher with the sample).
- **A finite `Repeat` with a huge `count` and only instant children** plays every lap in one update.
- **The blend applies to the whole sprite (O1),** not per texel: the per-texel semi-transparency of `SpriteData.PsxSemiTransparency` ([sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md)) is not tied to the `blend_mode` of an action.
- Editing these actions in the editor is not done: the read-only inspector shows them.

## PlayVideoSprite (ADR-0130)

`PlayVideoSprite` plays a film that is drawn as a sprite of the world, so other sprites can be shown over it (for example a `ShowSprite` that fades in above the film, in a `Parallel`). The decision is [ADR-0130](../decisions/0130-a-world-video-component-and-an-any-key-input.md), the component, its JSON, its creation failures and the depth rule are in [video.md](video.md#9-the-world-video-component), and the working example is `Projects/VideoSpriteSample`.

| Action | Field | Required | Meaning |
|---|---|---|---|
| `PlayVideoSprite` | `entity` | yes | Name of a world entity whose root component is a `VideoSpriteComponent`. A string that is not blank. |

```json
{ "type": "PlayVideoSprite", "entity": "clip" }
```

- **Wait.** The entity is made visible (`Entity.IsVisible`), the film starts from picture 0, and the action ends when the film has ended. The entity is then hidden. The wait is paced by the scaled game time, like the sprite actions.
- **Cleanup.** If the play stops before the film ends (stop, replacement by `ExitOnInput`, failure), the film is stopped and the entity hidden, except when the component was already disposed or the entity removed from the world (the world is cleared). The cleanup of an interrupted play runs at the next update of the coroutine manager, one game frame later.
- **Failures.** The play ends `Failed` (message naming the entity) when the entity is not in the world, when its root component is not a `VideoSpriteComponent`, or when the component has no player (it was never initialised in a world: an entity listed in the world before its `InitializeWithWorld` failed, as the editor's immediate entity reference `World.AddEntityReferenceImmediate` can leave it). An entity whose video could not be created is not in the world (see video.md, creation failures), so it fails as an unknown entity. The validator refuses a missing or blank `entity`.
- **Measured frames** (`CasaEngine.Tests`, a film of 3 pictures at 10 pictures per second, so a step of 0.1 s; one game frame is the coroutines, then the `Update` of the entities). The film starts on picture 0 in the coroutine update of game frame 1, then the component `Update` of the same game frame advances it: it is on picture 1 at the end of game frame 1. The wait ends, and the entity is hidden, in game frame 4, the turn after the last picture of the film: the entity is visible during 3 game frames.
- **Limits.** The only way out of the film is leaving the cut-scene, with `ExitOnInput`. Editing the action in the editor is not done: the read-only inspector shows it.

## StartVideoSprite (ADR-0132)

`StartVideoSprite` starts the film of a world video entity and returns at once. The film then belongs to its component, like a sprite movement or tint (ADR-0129): it runs to its end whatever happens to the cut-scene, and the component hides the entity in the update where it ends. Use it when leaving the cut-scene (for example with `ExitOnInput`) must let the film run on under the exit fade. The decision is [ADR-0132](../decisions/0132-a-world-video-can-run-to-its-end-after-its-cutscene.md), the component side is in [video.md](video.md#95-the-startvideosprite-cut-scene-action), and the working example is `Projects/VideoSpriteExitSample`.

| Action | Field | Required | Meaning |
|---|---|---|---|
| `StartVideoSprite` | `entity` | yes | Name of a world entity whose root component is a `VideoSpriteComponent`. A string that is not blank. |

```json
{ "type": "StartVideoSprite", "entity": "clip" }
```

- **No wait.** The entity is made visible, the film starts from picture 0 with `Play(hideWhenEnded: true)`, and the action ends in the same update: it yields no frame, so the next action of a `Sequence` runs at once. In an endless `Repeat`, a lap that holds only this action lets no frame pass and fails the play: add a `Wait` (for example as long as the film, or longer).
- **No cleanup.** Nothing of the cut-scene stays with the film: a stop, a replacement by another play (`ExitOnInput` among them), a failure or the normal end of the play leaves it running. Only clearing the world stops it.
- **End.** The component hides the entity in the update where the film ends (a picture that cannot be decoded ends it too). The last picture is drawn exactly its duration, one game frame less than with `PlayVideoSprite`.
- **Restart.** Another `StartVideoSprite` on the same entity, for example at the next lap of a `Repeat`, starts the film again from picture 0, even before its end, and shows the entity.
- **With `PlayVideoSprite`.** A `StartVideoSprite` on a film a `PlayVideoSprite` waits for takes it over: the older action ends without stopping or hiding it. A `PlayVideoSprite` on a film started by `StartVideoSprite` owns it, and its cleanup applies.
- **Failures.** Same as `PlayVideoSprite`, with messages that begin with `StartVideoSprite:`. The validator refuses a missing or blank `entity`.
- **Measured frames** (`CasaEngine.Tests`, same film and steps as `PlayVideoSprite` above). Started in game frame 1, the film of 3 pictures ends, and the entity is hidden, in game frame 3: the entity is visible during 2 game frames.
- **Limits.** No action stops or hides a film started this way from another cut-scene. Editing the action in the editor is not done: the read-only inspector shows it.

## PlayCameraTrack and StartCameraTrack (ADR-0266)

`PlayCameraTrack` and `StartCameraTrack` play the camera track of a world entity: a `CameraTrackComponent` that poses the camera from a `.cameratrack` asset, on the clock of a video of the world. The decision is [ADR-0266](../decisions/0266-a-camera-track-plays-a-keyed-pose-on-the-video-clock.md); the component, the asset and their JSON are in [camera-behaviour-components.md](camera-behaviour-components.md#cameratrackcomponent). Together with a video drawn as the background of the 3D view ([video.md](video.md#96-the-film-as-the-background-of-the-3d-view)), they make a film played behind a 3D scene with the camera following its pictures.

| Action | Field | Required | Meaning |
|---|---|---|---|
| `PlayCameraTrack` | `entity` | yes | Name of a world entity that has a `CameraTrackComponent`. A string that is not blank. |
| `StartCameraTrack` | `entity` | yes | Same. |

```json
{
  "type": "Parallel",
  "actions": [
    { "type": "StartVideoSprite", "entity": "film" },
    { "type": "PlayCameraTrack", "entity": "camera" }
  ]
}
```

- **`PlayCameraTrack` waits.** It calls `Play()` and waits until the track is no longer playing: the end of the video that clocks it, or its own time past the last key without a clock. If the play stops first (stop, replacement by `ExitOnInput`, failure), it stops the track, unless a later `Play()` of the same component took the track over or the world was cleared.
- **`StartCameraTrack` does not wait.** It calls `Play()` and ends in the same update, like `StartVideoSprite`: nothing of the cut-scene stays with the track, which runs to its end whatever happens to the cut-scene. In an endless `Repeat`, add a `Wait` to the lap.
- **Order in a `Parallel`.** The coroutines of both children start in the same update, before the entities are updated. The camera is posed at `Play()` for the picture the clock shows and again in the update that changes the picture, so the first picture drawn has the pose of its key, whatever the order of the children.
- **Restart.** Another play of the same entity restarts the track and poses the camera for the picture the clock then shows.
- **Failures.** The play ends `Failed`, with a message that begins with the action name and names the entity, when the entity is not in the world, has no `CameraTrackComponent`, or its component is not initialised in a world. A clock or a camera that cannot be found is logged once by the component; the track then does not play and the action ends at once. The validator refuses a missing or blank `entity`.
- **No schema change.** `schema_version` stays 1; an engine without these actions reads them as unknown types and the validator refuses the cut-scene.
- **In the editor.** Category `Camera` of the add list; the summary shows the type and the entity; the `entity` field is edited in the Inspector. On the timeline, `PlayCameraTrack` is a bar on the row of its entity, measured by a play (1 s estimated until then), and `StartCameraTrack` a marker on the same row ([cutscene-editor.md](../editor/cutscene-editor.md)). The keys of a track are not edited in the editor.
- **Limits.** The preview of the editor replays by steps of 1/60 s without sound and draws with its own 2D camera: the pose of the track is not seen there.

---

## Bindings d’entités actuels et limites V2

L’état actuel n’est plus "aucun binding". `MoveTo` résout déjà une entité cible par son `Entity.Name` exact dans `World.Entities`.

Ce qui existe déjà :

```text
binding par nom exact pour MoveTo
erreur runtime si l’entité est introuvable
erreur runtime si l’entité n’a pas de CharacterControllerComponent
validation syntaxique des champs de MoveTo dans l’asset
```

Ce qui reste insuffisant pour une V2 robuste :

```text
pas d’identifiant stable d’entité ou de binding d’asset
pas de gestion des doublons de noms
recherche linéaire simple dans World.Entities
pas de binding vers camera/dialogue/input/navigation map
pas de validation éditeur liée à une scène ou à un World réel
```

Pour une version future plus robuste, il faudra éviter de sérialiser des références directes vers des instances runtime. Les données devront utiliser des identifiants logiques, par exemple :

```text
Player
VillageChief
MainCamera
Door_A
```

À l’exécution, un resolver futur pourra traduire ces identifiants vers les objets réels du monde chargé. Cette partie reste hors scope V1 tant qu’aucun système cible CasaEngine n’est choisi pour le déplacement, l’animation, le dialogue, la caméra ou l’input.

---

## Éditeur lecture seule implémenté

L’éditeur affiche maintenant les cutscenes en lecture seule.

Ce qui est affiché :

```text
nom de l’asset
chemin source
état éditable = False
état runtime du CutsceneDirector
nombre de coroutines actives
arbre d’actions
paramètres runtime actuellement supportés
warnings/erreurs de validation
coroutines actives liées à la cutscene si un World est disponible
```

Exemple d’arbre affichable avec `MoveTo` :

```text
Cutscene: HeroMove

- MoveTo  root_action
    entity: Hero
    destination: 1, 0, 0
    stopping_distance: 0.05
    timeout_seconds: 3
```

Validation V1 affichée :

```text
RootAction obligatoire
Wait.seconds >= 0
MoveTo.entity requis
MoveTo.stopping_distance >= 0
MoveTo.timeout_seconds >= 0
Sequence vide = warning
Parallel vide = warning
action inconnue = erreur
```

Ce qui reste explicitement absent :

```text
ajout d’action
suppression d’action
réordonnancement
édition des paramètres
drag and drop
timeline
preview avancée
sauvegarde depuis l’UI
validation de bindings entity/dialogue/animation/camera/quest
```

---

## Analyse des prérequis V2 avec CharacterController et Navigation

La V2 n’est plus bloquée sur l’existence d’un premier déplacement gameplay. Le dépôt possède déjà un socle fonctionnel, mais la cutscene n’en consomme encore qu’une partie.

### Déjà implémenté et réutilisable

Validation ciblée de cette tranche :

```text
dotnet test .\CasaEngine.Tests\CasaEngine.Tests.csproj -c Debug --no-restore --filter 'Cutscene|CharacterController|Navigation'
Résultat constaté : 79 tests verts, 0 échec
```

```text
action cutscene MoveTo sérialisée, validée et affichée en lecture seule
driver CharacterControllerMoveToDriverComponent dédié à l’autorité Cutscene
restauration du mode de contrôle précédent sur arrivée, timeout ou annulation du driver
destruction du CharacterControllerMoveToDriverComponent quand la cutscene est stoppée ou annulée
driver navigation CharacterControllerNavigationDriverComponent pour MoveTo, SetPath et FollowTarget
NavigationGrid2D, GridPathfinder2D, NavigationPath et NavigationQuery
NavigationAgentComponent pour calculer un chemin et l’envoyer au driver navigation
CharacterControllerSteeringBridgeComponent pour brancher SteeringAgentComponent sur SetMoveIntent(Vector2)
tests dédiés pour MoveTo cutscene, driver de contrôle, grille de navigation et bridge navigation/controller
```

### Ce que la cutscene V2 n’utilise pas encore

```text
le runtime cutscene ne parle pas encore a NavigationAgentComponent
MoveTo est un déplacement direct vers une destination monde, pas un déplacement calculé avec pathfinding
aucun FollowTarget cutscene n’existe encore
aucune politique de repath n’existe pour obstacle dynamique ou cible qui bouge
le snapshot debug cutscene ne décrit pas l’état du driver gameplay actif
```

### Pré-requis minimaux avant une V2 robuste

1. implémenter `NavigateToCutsceneActionData` comme première action V2 navigation, en gardant `MoveTo` pour le déplacement direct sans pathfinding ;
2. appliquer la même politique de `Stop`/annulation aux futurs drivers gameplay V2 ; `CharacterControllerMoveToDriverComponent` est maintenant annulé puis retiré quand la cutscene est stoppée ;
3. définir comment une cutscene récupère la bonne carte de navigation ; actuellement `NavigationAgentComponent.NavigationMap` est injecté manuellement ;
4. stabiliser les bindings d’entités avec une stratégie plus robuste que `Entity.Name` exact ;
5. étendre la validation V2 : entité absente, controller absent, carte de navigation absente, destination inaccessible, timeout et raison d’échec clairement surfacés ;
6. décider la politique de blocage et de repath pendant une cutscene ;
7. étendre `CutsceneDebugSnapshot` et l’éditeur lecture seule pour exposer destination, waypoint courant, état du driver et raison d’arrêt ;
8. ajouter un sample de validation V2 basé soit sur `MoveTo` direct, soit sur une vraie navigation avec `NavigationGrid2D` branchée au monde.

### Contrat V2 retenu pour la première tranche navigation

La première action navigation doit être `NavigateTo`, pas `FollowEntity`. Ce choix limite volontairement le scope : une destination fixe permet de réutiliser `NavigationAgentComponent.MoveTo(destination)` sans introduire tout de suite cible mobile, repath périodique ou politique d'obstacle dynamique.

Format de données prévu :

```json
{
    "type": "NavigateTo",
    "entity": "Hero",
    "destination": {
        "x": 8.0,
        "y": 0.0,
        "z": 3.0
    },
    "stopping_distance": 0.1,
    "timeout_seconds": 8.0
}
```

Règles d'exécution prévues :

```text
entity : nom exact de l'entité à piloter, même mécanisme que MoveTo pour cette tranche
destination : position monde utilisée par NavigationAgentComponent.MoveTo
stopping_distance : distance d'arrivée transmise à l'agent/driver navigation
timeout_seconds : limite cutscene ; 0 signifie pas de timeout explicite
```

Préconditions runtime :

```text
l'entité ciblée existe
l'entité possède NavigationAgentComponent
NavigationAgentComponent.NavigationMap est renseigné par la scène ou la démo
l'agent possède ou résout un CharacterControllerNavigationDriverComponent
le CharacterControllerNavigationDriverComponent possède un CharacterControllerComponent sur la même entité
```

Raisons d'échec à surfacer :

```text
entité introuvable
NavigationAgentComponent absent
NavigationMap absente
path introuvable
timeout cutscene
annulation via CutsceneDirector.Stop()
```

`FollowEntity` reste une action future séparée. Elle devra définir explicitement quand recalculer le chemin, quoi faire si la cible disparaît, et comment distinguer arrêt volontaire, cible atteinte et cible devenue inaccessible.

### Ce qui peut rester hors de la première V2

```text
obstacles dynamiques complexes
path smoothing avance
off-mesh links
navmesh 3D
camera, dialogue, audio et quetes
```

---

## Sample de cutscene : faisabilité

Il est possible de créer un sample visible immédiatement, mais il faut être clair sur ce qu’il démontre.

Avec l’état actuel, un sample peut démontrer :

```text
chargement d’un asset .cutscene via AssetContentManager
validation de l’asset
Play via World.CutsceneDirector
attente non bloquante via World.CoroutineManager
MoveTo via CharacterControllerMoveToDriverComponent
prise et restitution de CharacterControlMode.Cutscene
Sequence et Parallel
Stop
GetDebugSnapshot
affichage de l’état runtime et des coroutines actives
```

Ce sample peut déjà démontrer un déplacement visible simple si une entité de la scène possède un `CharacterControllerComponent`. En revanche, il ne démontre pas encore une navigation calculée complète, ni une caméra scriptée, ni un dialogue, ni un verrouillage d’input.

### Sample minimal possible sans nouvelle feature runtime

Un exemple simpliste peut être ajouté dans `CasaEngine.Demos` sans changer le runtime cutscene :

1. ajouter un fichier `Content/Cutscenes/HeroMove.cutscene` ;
2. ajouter l’entrée correspondante dans `Content/AssetInfos.json`, avec `asset_type = "cutscene"` ou une extension `.cutscene` suffisante pour l’inférence ;
3. ajouter une classe `CutsceneDemo : Demo` ;
4. dans `Initialize`, charger l’asset avec `game.AssetContentManager.Load<CutsceneAsset>(assetInfo.Id)` ;
5. créer ou charger une entité `Hero` avec `CharacterControllerComponent` ;
6. appeler `game.GameManager.CurrentWorld.CutsceneDirector.Play(asset)` ;
7. afficher dans une petite UI ou un overlay l’état de `GetDebugSnapshot()` : `Playing`, `Completed`, `Stopped`, messages de validation, coroutines actives ;
8. afficher la position du héros ou son mode de contrôle pour vérifier la prise/rendu d’autorité ;
9. ajouter au besoin une touche de restart et une touche de `Stop()` ;
10. enregistrer la démo dans `DemosGame`.

Exemple d’asset pour ce sample :

```json
{
    "id": "00000000-0000-0000-0000-000000000000",
    "name": "HeroMove",
    "type": "CutsceneAsset",
    "version": 1,
    "schema_version": 1,
    "root_action": {
        "type": "MoveTo",
        "entity": "Hero",
        "destination": {
            "x": 2.0,
            "y": 0.0,
            "z": 0.0
        },
        "stopping_distance": 0.05,
        "timeout_seconds": 3.0
    }
}
```

### Ce qu’il faut pour un sample cinématique simpliste

Si le sample attendu doit montrer une vraie navigation calculée ou une séquence cinématique plus riche, l’état actuel ne suffit pas encore. Il faudra d’abord choisir et implémenter au moins les briques V2 suivantes :

```text
action cutscene navigation explicite ou extension de MoveTo
binding logique stable vers l’entité cible
accès à NavigationGrid2D/NavigationAgentComponent depuis le World ou l’entité
politique Stop/Cancel/Repath pour les drivers de navigation
validation d’accessibilité ou d’échec de chemin
snapshot debug et lecture seule éditeur pour l’état navigation
tests runtime du chemin calculé et des cas bloqués
```

La voie la plus petite pour une V2 navigation exploitable n’est donc plus d’ajouter un faux déplacement direct, mais de brancher proprement la cutscene sur la navigation déjà existante sans casser l’autorité du `CharacterController`.

---

## CutsceneDirector

Dans CasaEngine V1, il doit être une façade attachée au `World`.

API V1 attendue :

```csharp
public sealed class CutsceneDirector
{
    public bool IsPlaying { get; }

    public void Play(CutsceneAsset asset);
    public void Stop();
    public CutsceneDebugSnapshot GetDebugSnapshot();
}
```

Responsabilités V1 :

- démarrer une coroutine du `World.CoroutineManager` à partir du `CutsceneAsset` ;
- conserver le `CoroutineHandle` actif ;
- arrêter la cutscene courante avec `Stop` ;
- exposer un snapshot de debug ;
- déléguer l’avancement à `World.CoroutineManager`.

Responsabilités exclues de la V1 :

- déplacer des entités ;
- forcer des animations ;
- ouvrir des dialogues ;
- gérer les inputs joueur ;
- piloter une caméra ;
- appliquer des flags de quête.

---

## CutsceneContext

Cette section est une piste pour les versions futures.

En V1, il ne faut pas créer de `CutsceneContext` contenant des services fictifs. La V1 ne contient que `Wait`, `Sequence` et `Parallel`, donc elle n’a pas besoin d’accès à l’input, au dialogue, à la caméra, à l’audio, aux quêtes, au déplacement ou à l’animation.

Toute dépendance future doit être classée avant implémentation :

```text
Existe déjà
À identifier dans le repo
À créer plus tard
Hors scope V1
```

Les noms suivants ne doivent pas être introduits par le plan V1 s’ils ne sont pas d’abord reliés à des types CasaEngine réels :

```text
InputManager
DialogueSystem
CameraManager
QuestSystem
AudioSystem
CharacterController
Animator
```

---

## Autorité pendant une cutscene

Cette section concerne une version future avec commandes gameplay. Elle est hors scope V1.

Pendant le gameplay normal :

```text
PlayerController possède l’autorité sur le personnage.
```

Pendant une cutscene :

```text
CutsceneDirector possède temporairement l’autorité.
```

Mais il ne doit pas tout gérer directement.

Il devra utiliser les systèmes existants, une fois ceux-ci identifiés dans CasaEngine :

```text
Déplacement → CharacterController ou Navigation
Animation → Animator
Dialogue → DialogueSystem
Caméra → CameraManager
Input → InputManager
Audio → AudioSystem
Quêtes → QuestSystem
```

Le `CutsceneDirector` orchestre.  
Il ne remplace pas les systèmes de gameplay.

---

## Déplacement d’un personnage

Cette section est hors scope V1. Elle ne doit pas devenir une tâche tant que le système cible de déplacement n’est pas décidé.

Questions à trancher avant toute implémentation future :

```text
déplacement direct du Transform ?
via Pawn ?
via Controller ?
via Navigation ?
avec collision ?
sans collision ?
```

---

### Approche 1 : déplacement direct par la commande

La commande modifie directement la position de l’acteur.

```csharp
public sealed class MoveActorToCommand : ICutsceneCommand
{
    private readonly Entity _actor;
    private readonly Vector2 _target;
    private readonly float _speed;

    public bool IsFinished { get; private set; }

    public MoveActorToCommand(Entity actor, Vector2 target, float speed = 80f)
    {
        _actor = actor;
        _target = target;
        _speed = speed;
    }

    public void Start(CutsceneContext context)
    {
        IsFinished = false;
        _actor.Get<Animator>().Play("Walk");
    }

    public void Update(CutsceneContext context, float deltaTime)
    {
        var transform = _actor.Get<TransformComponent>();

        Vector2 direction = _target - transform.Position;

        if (direction.LengthSquared() < 1f)
        {
            transform.Position = _target;
            _actor.Get<Animator>().Play("Idle");
            IsFinished = true;
            return;
        }

        direction.Normalize();
        transform.Position += direction * _speed * deltaTime;
    }

    public void Cancel(CutsceneContext context)
    {
        _actor.Get<Animator>().Play("Idle");
        IsFinished = true;
    }
}
```

Avantages :

- très simple ;
- suffisant pour une version gameplay future simple ;
- facile à déboguer ;
- comportement déterministe.

Inconvénients :

- ne respecte pas forcément la navigation ;
- peut contourner la physique ;
- peut traverser des obstacles si aucune collision n’est vérifiée.

---

### Approche 2 : commande gameplay `MoveTo`

La commande demande au `CharacterController` ou au système de navigation de déplacer l’acteur.

```csharp
public sealed class MoveActorToCommand : ICutsceneCommand
{
    private readonly Entity _actor;
    private readonly Vector2 _target;
    private readonly float _speed;

    public bool IsFinished { get; private set; }

    public void Start(CutsceneContext context)
    {
        IsFinished = false;

        var controller = _actor.Get<CharacterController>();
        controller.MoveTo(_target, _speed);
    }

    public void Update(CutsceneContext context, float deltaTime)
    {
        var controller = _actor.Get<CharacterController>();

        if (controller.HasReachedDestination)
        {
            IsFinished = true;
        }
    }

    public void Cancel(CutsceneContext context)
    {
        var controller = _actor.Get<CharacterController>();
        controller.Stop();

        IsFinished = true;
    }
}
```

Avantages :

- respecte mieux la logique gameplay ;
- peut utiliser pathfinding, collisions, tilemap, sol ;
- plus cohérent avec le reste du moteur.

Inconvénients :

- nécessite un `CharacterController` suffisamment robuste ;
- le résultat peut dépendre du monde ;
- un obstacle dynamique peut bloquer la cutscene.

Pour une version future, la décision devra être reprise après inspection des systèmes CasaEngine réels :

```text
option simple : déplacement direct possible
option intégrée : passer par le système gameplay réel quand il est identifié
```

---

## Animation pendant une cutscene

Cette section est hors scope V1. Elle ne doit pas être implémentée tant que le système d’animation CasaEngine cible n’est pas identifié.

Pendant le gameplay normal :

```text
Input → CharacterController → AnimationStateMachine
```

Pendant une cutscene :

```text
CutsceneCommand → Animator
```

Une commande d’animation peut être très simple :

```csharp
public sealed class PlayAnimationCommand : ICutsceneCommand
{
    private readonly Entity _actor;
    private readonly string _animationName;
    private readonly bool _waitUntilFinished;

    public bool IsFinished { get; private set; }

    public PlayAnimationCommand(Entity actor, string animationName, bool waitUntilFinished = false)
    {
        _actor = actor;
        _animationName = animationName;
        _waitUntilFinished = waitUntilFinished;
    }

    public void Start(CutsceneContext context)
    {
        IsFinished = false;

        var animator = _actor.Get<Animator>();
        animator.Play(_animationName);

        if (!_waitUntilFinished)
        {
            IsFinished = true;
        }
    }

    public void Update(CutsceneContext context, float deltaTime)
    {
        if (!_waitUntilFinished)
            return;

        var animator = _actor.Get<Animator>();

        if (animator.IsCurrentAnimationFinished)
        {
            IsFinished = true;
        }
    }

    public void Cancel(CutsceneContext context)
    {
        IsFinished = true;
    }
}
```

Cas d’usage :

```csharp
sequence.Add(new PlayAnimationCommand(player, "IdleRight"));
sequence.Add(new PlayAnimationCommand(npc, "Talk", waitUntilFinished: false));
sequence.Add(new PlayAnimationCommand(door, "Open", waitUntilFinished: true));
```

Il faut prévoir :

- animation immédiate ;
- animation bloquante ;
- animation non bloquante ;
- boucle ou non ;
- restauration éventuelle de l’animation précédente ;
- blocage de l’animation gameplay pendant la cutscene.

---

## Dialogue

Cette section est hors scope V1. Elle ne doit pas être implémentée tant que le système de dialogue CasaEngine cible n’est pas identifié.

Un dialogue est une commande qui ouvre le système de dialogue et attend sa fermeture.

```csharp
public sealed class ShowDialogueCommand : ICutsceneCommand
{
    private readonly string _dialogueId;

    public bool IsFinished { get; private set; }

    public ShowDialogueCommand(string dialogueId)
    {
        _dialogueId = dialogueId;
    }

    public void Start(CutsceneContext context)
    {
        IsFinished = false;

        context.DialogueSystem.Open(_dialogueId, onClosed: () =>
        {
            IsFinished = true;
        });
    }

    public void Update(CutsceneContext context, float deltaTime)
    {
        // Le DialogueSystem gère ses propres inputs.
    }

    public void Cancel(CutsceneContext context)
    {
        context.DialogueSystem.Close();
        IsFinished = true;
    }
}
```

Deux comportements peuvent exister.

---

### Dialogue bloquant

La cutscene attend que le dialogue soit fermé.

```text
MoveTo PNJ
    ↓
OpenDialogue
    ↓
Pause logique de la séquence
    ↓
Joueur valide le texte
    ↓
Dialogue fermé
    ↓
Suite de la cutscene
```

C’est le comportement recommandé pour :

- RPG ;
- Zelda-like ;
- dialogues de PNJ ;
- événements de map ;
- scènes sans voix audio.

---

### Dialogue non bloquant

La cutscene continue pendant que le texte est affiché.

```text
Afficher sous-titre
Déplacer caméra
Jouer animation
Continuer la scène
```

Ce comportement est utile pour :

- sous-titres ;
- voix off ;
- cinématique non interactive.

Pour une version future minimale, il serait acceptable de ne gérer que le dialogue bloquant.

---

## Inputs joueur

Cette section est hors scope V1. Elle ne doit pas être implémentée tant que le système d’input CasaEngine cible n’est pas identifié.

Pendant une cutscene, il ne faut généralement pas désactiver tous les inputs.

Il faut plutôt changer de contexte d’input.

```text
GameplayInputContext
    Move
    Jump
    Attack
    Interact

CutsceneInputContext
    ConfirmDialogue
    SkipCutscene
    Pause
```

Au début de la cutscene :

```csharp
public sealed class DisablePlayerControlCommand : ICutsceneCommand
{
    public bool IsFinished { get; private set; }

    public void Start(CutsceneContext context)
    {
        context.InputManager.PushContext("Cutscene");
        context.World.PlayerController.Enabled = false;

        IsFinished = true;
    }

    public void Update(CutsceneContext context, float deltaTime)
    {
    }

    public void Cancel(CutsceneContext context)
    {
    }
}
```

À la fin :

```csharp
public sealed class EnablePlayerControlCommand : ICutsceneCommand
{
    public bool IsFinished { get; private set; }

    public void Start(CutsceneContext context)
    {
        context.World.PlayerController.Enabled = true;
        context.InputManager.PopContext("Cutscene");

        IsFinished = true;
    }

    public void Update(CutsceneContext context, float deltaTime)
    {
    }

    public void Cancel(CutsceneContext context)
    {
    }
}
```

Pendant la cutscene, le joueur peut encore :

```text
valider le dialogue
passer une ligne de texte
skip la cutscene
ouvrir pause éventuellement
```

Mais il ne peut plus :

```text
se déplacer
attaquer
sauter
interagir librement
changer l’état gameplay du personnage
```

---

## Caméra

Cette section est hors scope V1. Elle ne doit pas être implémentée tant que le système de caméra CasaEngine cible n’est pas identifié.

Une cutscene ne devrait pas modifier directement la caméra gameplay de manière définitive.

Dans un système générique, il serait préférable d’utiliser un gestionnaire de caméra. Le nom `CameraManager` ci-dessous est un exemple conceptuel, pas une décision CasaEngine V1.

```text
GameplayCamera
    ↓ blend
CinematicCamera
    ↓ cutscene
GameplayCamera
```

Exemple d’API :

```csharp
CameraManager.PushCamera(cinematicCamera, blendTime: 0.5f);
CameraManager.PopCamera(blendTime: 0.5f);
```

Commandes possibles :

```text
CameraFocusCommand
CameraMoveToCommand
CameraShakeCommand
CameraZoomCommand
RestoreCameraCommand
```

Exemple simple :

```csharp
public sealed class CameraFocusCommand : ICutsceneCommand
{
    private readonly Entity _target;
    private readonly float _duration;
    private float _elapsed;

    public bool IsFinished { get; private set; }

    public void Start(CutsceneContext context)
    {
        _elapsed = 0f;
        IsFinished = false;

        context.CameraManager.FocusOn(_target, _duration);
    }

    public void Update(CutsceneContext context, float deltaTime)
    {
        _elapsed += deltaTime;

        if (_elapsed >= _duration)
        {
            IsFinished = true;
        }
    }

    public void Cancel(CutsceneContext context)
    {
        IsFinished = true;
    }
}
```

---

## Wait

Une commande `WaitSecondsCommand` permet d’attendre sans bloquer le moteur.

```csharp
public sealed class WaitSecondsCommand : ICutsceneCommand
{
    private readonly float _duration;
    private float _elapsed;

    public bool IsFinished { get; private set; }

    public WaitSecondsCommand(float duration)
    {
        _duration = duration;
    }

    public void Start(CutsceneContext context)
    {
        _elapsed = 0f;
        IsFinished = false;
    }

    public void Update(CutsceneContext context, float deltaTime)
    {
        _elapsed += deltaTime;

        if (_elapsed >= _duration)
        {
            IsFinished = true;
        }
    }

    public void Cancel(CutsceneContext context)
    {
        IsFinished = true;
    }
}
```

Il faut éviter :

```csharp
await Task.Delay(1000);
```

pour les séquences de gameplay, car `Task.Delay` n’est pas contrôlé par le temps du moteur.

Il vaut mieux utiliser :

```csharp
await cutscene.WaitSeconds(1.0f);
```

ou :

```csharp
sequence.Add(new WaitSecondsCommand(1.0f));
```

afin que l’attente respecte :

- pause ;
- time scale ;
- debug frame step ;
- accélération ou ralentissement du jeu ;
- interruption de cutscene.

---

## Async / await

Cette approche n’est pas retenue pour CasaEngine V1.

Elle reste documentée comme piste future, mais le plan V1 doit utiliser les coroutines existantes du `World.CoroutineManager`.

La version à base de commandes est simple, mais elle devient vite verbeuse.

On peut ajouter une API `async/await` par-dessus.

Objectif :

```csharp
public async Task VillageChiefIntro(CutsceneApi cutscene)
{
    var player = cutscene.FindEntity("Player");
    var chief = cutscene.FindEntity("VillageChief");

    await cutscene.Begin();

    await cutscene.DisablePlayerControl();

    await cutscene.MoveTo(player, chief.Position + new Vector2(-32, 0));
    await cutscene.PlayAnimation(player, "IdleRight");

    await cutscene.PlayAnimation(chief, "Talk");
    await cutscene.ShowDialogue("village_chief_intro");

    await cutscene.SetQuestFlag("TalkedToVillageChief", true);

    await cutscene.RestoreCamera();
    await cutscene.EnablePlayerControl();

    await cutscene.End();
}
```

Le code semble linéaire, mais chaque `await` attend une commande qui est mise à jour frame par frame.

---

## CutsceneApi

La `CutsceneApi` expose des méthodes simples.

```csharp
public sealed class CutsceneApi
{
    private readonly CutsceneRunner _runner;

    public Task DisablePlayerControl()
    {
        return _runner.RunCommand(new DisablePlayerControlCommand());
    }

    public Task EnablePlayerControl()
    {
        return _runner.RunCommand(new EnablePlayerControlCommand());
    }

    public Task MoveTo(Entity actor, Vector2 target, float speed = 80f)
    {
        return _runner.RunCommand(new MoveActorToCommand(actor, target, speed));
    }

    public Task PlayAnimation(Entity actor, string animationName, bool waitUntilFinished = false)
    {
        return _runner.RunCommand(new PlayAnimationCommand(actor, animationName, waitUntilFinished));
    }

    public Task ShowDialogue(string dialogueId)
    {
        return _runner.RunCommand(new ShowDialogueCommand(dialogueId));
    }

    public Task WaitSeconds(float seconds)
    {
        return _runner.RunCommand(new WaitSecondsCommand(seconds));
    }
}
```

---

## CutsceneRunner avec Task

Cette section décrit une alternative générique. Elle ne doit pas être implémentée en V1 CasaEngine.

CasaEngine possède déjà un `CoroutineManager` attaché au `World`. Créer un `CutsceneRunner` avec sa propre liste de commandes et sa propre logique d’update dupliquerait le scheduler existant.

Le `CutsceneRunner` transforme une commande en `Task`.

```csharp
public sealed class CutsceneRunner
{
    private readonly List<RunningCommand> _commands = new();
    private readonly CutsceneContext _context;

    public Task RunCommand(ICutsceneCommand command)
    {
        var completion = new TaskCompletionSource();

        _commands.Add(new RunningCommand(command, completion));

        command.Start(_context);

        return completion.Task;
    }

    public void Update(float deltaTime)
    {
        for (int i = _commands.Count - 1; i >= 0; i--)
        {
            var running = _commands[i];

            running.Command.Update(_context, deltaTime);

            if (running.Command.IsFinished)
            {
                running.Completion.SetResult();
                _commands.RemoveAt(i);
            }
        }
    }

    public void CancelAll()
    {
        foreach (var running in _commands)
        {
            running.Command.Cancel(_context);
            running.Completion.TrySetCanceled();
        }

        _commands.Clear();
    }

    private sealed class RunningCommand
    {
        public ICutsceneCommand Command { get; }
        public TaskCompletionSource Completion { get; }

        public RunningCommand(ICutsceneCommand command, TaskCompletionSource completion)
        {
            Command = command;
            Completion = completion;
        }
    }
}
```

Donc :

```csharp
await cutscene.MoveTo(player, target);
```

signifie :

```text
crée une commande MoveTo
la met à jour chaque frame
quand elle est terminée, continue le script
```

---

## Exécution parallèle

Certaines actions doivent se produire en même temps.

Exemple :

```text
le joueur marche
la caméra se déplace
la musique commence
```

Avec `async/await` :

```csharp
await Task.WhenAll(
    cutscene.MoveTo(player, target),
    cutscene.CameraFocus(npc, duration: 1.0f),
    cutscene.FadeMusic("village_theme", duration: 2.0f)
);
```

Puis :

```csharp
await cutscene.ShowDialogue("intro");
```

Ce qui donne :

```text
MoveTo + CameraFocus + FadeMusic en parallèle
puis Dialogue
```

Il faut cependant faire attention à l’autorité.

Deux commandes ne doivent pas contrôler la même chose en même temps.

Exemples à éviter :

```text
MoveTo(player)
MoveTo(player) en parallèle

PlayAnimation(player, "Walk")
PlayAnimation(player, "Attack") en parallèle

CameraFocus(npc)
CameraMoveTo(position) en parallèle
```

Pour éviter les conflits, chaque commande peut déclarer les ressources qu’elle verrouille :

```text
Actor:Player.Transform
Actor:Player.Animation
Camera:Main
Input:Gameplay
Dialogue:System
```

Ce n’est pas obligatoire en V1, mais c’est utile à prévoir.

---

## Coroutine

Une coroutine est une autre manière d’écrire une séquence sans utiliser `async/await`.

Style Unity-like :

```csharp
IEnumerator IntroCutscene()
{
    yield return DisablePlayerControl();

    yield return MoveTo(player, npc.Position);
    yield return PlayAnimation(player, "IdleRight");
    yield return ShowDialogue("npc_intro_001");

    yield return EnablePlayerControl();
}
```

Le `yield return` signifie :

```text
lance cette action
arrête temporairement cette fonction
reprends ici quand l’action est terminée
```

Le moteur appelle la coroutine à chaque frame.

Avantages :

- très naturel dans un moteur de jeu ;
- facile à intégrer dans une boucle `Update`;
- très contrôlable par le moteur ;
- facile à mettre en pause ou à annuler.

Inconvénients :

- moins idiomatique C# moderne ;
- moins confortable pour les exceptions ;
- nécessite un runner de coroutine maison.

---

## Async/await vs coroutine

Les deux approches sont valides.

### Coroutine

```csharp
IEnumerator Cutscene()
{
    yield return MoveTo(player, npc.Position);
    yield return WaitSeconds(1.0f);
    yield return ShowDialogue("intro");
}
```

Avantages :

- proche du modèle Unity ;
- très adapté aux jeux ;
- facile à contrôler avec le temps moteur.

Inconvénients :

- moins typé ;
- plus manuel ;
- composition parallèle moins naturelle.

### Async/await

```csharp
async Task Cutscene()
{
    await cutscene.MoveTo(player, npc.Position);
    await cutscene.WaitSeconds(1.0f);
    await cutscene.ShowDialogue("intro");
}
```

Avantages :

- très lisible ;
- idiomatique C# ;
- bonne gestion des exceptions ;
- composition facile avec `Task.WhenAll`.

Inconvénients :

- attention à ne pas utiliser `Task.Delay` ;
- attention au thread principal ;
- il faut intégrer correctement les `Task` dans la boucle du moteur.

Pour CasaEngine, le choix recommandé est :

```text
Base V1 : World.CoroutineManager existant
API V1 : CutsceneDirector.Play(CutsceneAsset)
Actions V1 : Wait, Sequence, Parallel
Stop V1 : arrêt simple via CoroutineHandle
Option future : async/await seulement si un besoin réel apparaît
```

---

## Skip et annulation

Un vrai système de cutscene devra gérer le skip.

En V1, la décision est plus stricte : implémenter seulement `Stop` simple. `CompleteImmediately` est hors scope, car `Wait`, `Sequence` et `Parallel` n’ont pas d’état gameplay final à appliquer.

Quand le joueur appuie sur une touche de skip :

```text
annuler les commandes actives
appliquer ou non l’état final
fermer les dialogues
restaurer les inputs
restaurer la caméra
signaler la fin
```

Il faut distinguer deux comportements.

---

### Cancel

`Cancel` arrête la commande sans forcément appliquer l’état final.

Exemple :

```text
le personnage s’arrête là où il est
la caméra arrête son mouvement
le dialogue se ferme
```

---

### CompleteImmediately

Cette section est hors scope V1.

`CompleteImmediately` applique directement l’état final.

Exemple :

```text
le personnage est téléporté à la position cible
la porte est ouverte
le flag de quête est activé
la caméra est restaurée
```

Pour une version future avec commandes gameplay, on pourra enrichir l’interface :

```csharp
public interface ICutsceneCommand
{
    void Start(CutsceneContext context);
    void Update(CutsceneContext context, float deltaTime);
    bool IsFinished { get; }
    void Cancel(CutsceneContext context);
    void CompleteImmediately(CutsceneContext context);
}
```

Exemple pour `MoveActorToCommand` :

```csharp
public void CompleteImmediately(CutsceneContext context)
{
    var transform = _actor.Get<TransformComponent>();
    transform.Position = _target;

    _actor.Get<Animator>().Play("Idle");

    IsFinished = true;
}
```

Pour les cinématiques importantes, il vaut souvent mieux appliquer l’état final :

```text
quête mise à jour
personnages à leur bonne position
porte ouverte
caméra restaurée
inputs restaurés
dialogue fermé
```

---

## Restauration de l’état

Cette section est hors scope V1. Elle deviendra nécessaire avec les commandes gameplay qui modifient inputs, caméra, animations, dialogue, audio ou flags.

Le `CutsceneDirector` doit restaurer proprement le jeu à la fin.

États à restaurer :

```text
inputs
contrôle joueur
caméra active
animations forcées
dialogues ouverts
vitesse du jeu
UI bloquée
musique temporaire
état de pause
```

Une bonne approche est d’avoir un objet `CutsceneStateSnapshot`.

```csharp
public sealed class CutsceneStateSnapshot
{
    public bool WasPlayerControllerEnabled { get; set; }
    public string? PreviousInputContext { get; set; }
    public Camera? PreviousCamera { get; set; }
}
```

Au début :

```csharp
_snapshot = CaptureCurrentState();
```

À la fin :

```csharp
RestoreState(_snapshot);
```

Il faut appeler la restauration dans tous les cas :

```text
fin normale
skip
cancel
exception
changement de scène
```

---

## Sérialisation

Même si la V1 utilise des scripts C#, il est utile de prévoir une représentation sérialisable des actions.

Cela permet :

- d’afficher les actions dans l’éditeur ;
- de sauvegarder une séquence ;
- de rejouer une séquence depuis des données ;
- de faciliter le debug ;
- de préparer une future édition visuelle sans la développer maintenant.

---

## Modèle sérialisable implémenté

Une cutscene V1 doit être représentée par un asset CasaEngine.

Le fichier doit passer par `AssetInfo`, `AssetContentManager`, `IAssetLoader` et `AssetLoaderRegistry`. Il ne faut pas charger un JSON libre directement depuis le gameplay.

Format attendu :

```text
asset_type = "cutscene"
extension = .cutscene
loader = CutsceneAssetLoader
```

Le modèle doit être typé.

```csharp
public sealed class CutsceneAsset : ObjectBase
{
        public const int CurrentVersion = 1;

        public int Version { get; set; }
        public CutsceneActionData? RootAction { get; set; }
}

public abstract class CutsceneActionData
{
        public abstract string Type { get; }
}

public sealed class WaitCutsceneActionData : CutsceneActionData
{
        public float Seconds { get; set; }
}

public sealed class SequenceCutsceneActionData : CutsceneActionData
{
        public List<CutsceneActionData> Actions { get; } = new();
}

public sealed class ParallelCutsceneActionData : CutsceneActionData
{
        public List<CutsceneActionData> Actions { get; } = new();
}
```

Exemple de contenu `.cutscene` V1 :

```json
{
    "id": "00000000-0000-0000-0000-000000000000",
    "name": "IntroWait",
    "type": "CutsceneAsset",
    "version": 1,
    "schema_version": 1,
    "root_action": {
        "type": "Sequence",
        "actions": [
            {
                "type": "Wait",
                "seconds": 0.5
            },
            {
                "type": "Parallel",
                "actions": [
                    {
                        "type": "Wait",
                        "seconds": 1.0
                    },
                    {
                        "type": "Wait",
                        "seconds": 0.25
                    }
                ]
            }
        ]
    }
}
```

L’entrée `AssetInfo` correspondante peut définir `asset_type = "cutscene"`. Si `asset_type` est absent, `AssetInfo.InferAssetType` peut l’inférer depuis l’extension `.cutscene`.

À éviter en V1 :

```csharp
Dictionary<string, string> Parameters
```

Le modèle typé a été validé avec `ObjectBase` et le serializer dédié. Il ne faut pas introduire un second format parallèle pour la V1.

---

## Bindings d’entités (futur)

La V1 implémentée n’a aucun binding d’entité. Les identifiants logiques et resolvers décrits dans les exemples de gameplay sont des pistes futures, pas des tâches V1.

Avant toute implémentation future, il faudra choisir les types CasaEngine réels à cibler pour les entités, la caméra, l’animation, le dialogue et l’input. Aucune commande ne doit introduire un service fictif pour contourner cette étape.

---

## Sérialisation depuis script C# (piste future)

Cette section décrit une idée future. Elle n’est pas implémentée dans la V1 et ne correspond pas au modèle actuel `CutsceneAsset.RootAction`.

Si la cutscene est écrite en C#, il peut être utile de produire aussi une description affichable.

Exemple :

```csharp
public sealed class CutsceneScriptBuilder
{
    private readonly List<CutsceneActionData> _actions = new();

    public CutsceneScriptBuilder DisablePlayerControl()
    {
        _actions.Add(new CutsceneActionData
        {
            Type = "DisablePlayerControl"
        });

        return this;
    }

    public CutsceneScriptBuilder MoveActorTo(string actor, string target, float speed)
    {
        _actions.Add(new CutsceneActionData
        {
            Type = "MoveActorTo",
            Parameters =
            {
                ["actor"] = actor,
                ["target"] = target,
                ["speed"] = speed.ToString()
            }
        });

        return this;
    }

    public CutsceneAsset Build(string name)
    {
        return new CutsceneAsset
        {
            Name = name,
            Actions = _actions
        };
    }
}
```

Ce builder permet :

- de construire la séquence ;
- de la sérialiser ;
- de l’afficher dans l’éditeur ;
- de garder une structure simple.

---

## Exemple complet de cutscene

Séquence :

```text
le joueur perd le contrôle
la caméra focus le chef du village
le joueur marche vers lui
le joueur se tourne vers lui
le chef parle
un dialogue s’ouvre
un flag de quête est activé
la caméra est restaurée
le joueur reprend le contrôle
```

Version async :

```csharp
public async Task VillageChiefIntro(CutsceneApi cutscene)
{
    var player = cutscene.FindEntity("Player");
    var chief = cutscene.FindEntity("VillageChief");

    await cutscene.Begin();

    await cutscene.DisablePlayerControl();

    await Task.WhenAll(
        cutscene.MoveTo(player, chief.Position + new Vector2(-32, 0)),
        cutscene.CameraFocus(chief, duration: 0.5f)
    );

    await cutscene.PlayAnimation(player, "IdleRight");
    await cutscene.PlayAnimation(chief, "Talk");

    await cutscene.ShowDialogue("village_chief_intro");

    await cutscene.SetQuestFlag("TalkedToVillageChief", true);

    await cutscene.RestoreCamera();
    await cutscene.EnablePlayerControl();

    await cutscene.End();
}
```

Version séquentielle :

```csharp
var sequence = new CutsceneSequence();

sequence.Add(new DisablePlayerControlCommand());
sequence.Add(new ParallelCommand(
    new MoveActorToCommand(player, chief.Position + new Vector2(-32, 0)),
    new CameraFocusCommand(chief, duration: 0.5f)
));
sequence.Add(new PlayAnimationCommand(player, "IdleRight"));
sequence.Add(new PlayAnimationCommand(chief, "Talk"));
sequence.Add(new ShowDialogueCommand("village_chief_intro"));
sequence.Add(new SetQuestFlagCommand("TalkedToVillageChief", true));
sequence.Add(new RestoreCameraCommand());
sequence.Add(new EnablePlayerControlCommand());

director.Play(sequence);
```

Version sérialisée :

```json
{
  "name": "VillageChiefIntro",
  "actions": [
    {
      "type": "DisablePlayerControl"
    },
    {
      "type": "Parallel",
      "actions": [
        {
          "type": "MoveActorTo",
          "parameters": {
            "actor": "Player",
            "target": "VillageChief.LeftSide",
            "speed": "80"
          }
        },
        {
          "type": "CameraFocus",
          "parameters": {
            "target": "VillageChief",
            "duration": "0.5"
          }
        }
      ]
    },
    {
      "type": "PlayAnimation",
      "parameters": {
        "actor": "Player",
        "animation": "IdleRight"
      }
    },
    {
      "type": "PlayAnimation",
      "parameters": {
        "actor": "VillageChief",
        "animation": "Talk"
      }
    },
    {
      "type": "ShowDialogue",
      "parameters": {
        "dialogueId": "village_chief_intro"
      }
    },
    {
      "type": "SetQuestFlag",
      "parameters": {
        "flag": "TalkedToVillageChief",
        "value": "true"
      }
    },
    {
      "type": "RestoreCamera"
    },
    {
      "type": "EnablePlayerControl"
    }
  ]
}
```

---

## Commandes recommandées pour une V1

### Contrôle

```text
BeginCutscene
EndCutscene
DisablePlayerControl
EnablePlayerControl
WaitSeconds
WaitUntil
Parallel
Sequence
```

### Personnages

```text
MoveActorTo
MoveActorBy
FaceActor
FaceDirection
PlayAnimation
StopAnimation
SetActorVisible
SetActorEnabled
```

### Dialogue

```text
ShowDialogue
ShowDialogueAndWait
CloseDialogue
ShowSubtitle
HideSubtitle
```

### Caméra

```text
PushCamera
RestoreCamera
CameraFocus
CameraMoveTo
CameraZoom
CameraShake
```

### Audio

```text
PlaySound
PlayMusic
StopMusic
FadeMusic
```

### Écran

```text
FadeIn
FadeOut
FlashScreen
```

### Gameplay

```text
SetQuestFlag
SetGameFlag
SpawnEntity
DestroyEntity
EnableEntity
DisableEntity
OpenDoor
CloseDoor
LoadScene
```

---

## Ordre d’implémentation recommandé

### Étape 1 : base runtime

```text
ICutsceneCommand
CutsceneContext
CutsceneSequence
CutsceneDirector
Cancel simple
```

### Étape 2 : commandes essentielles

```text
WaitSecondsCommand
DisablePlayerControlCommand
EnablePlayerControlCommand
MoveActorToCommand
PlayAnimationCommand
ShowDialogueCommand
```

### Étape 3 : caméra et audio

```text
CameraFocusCommand
RestoreCameraCommand
PlaySoundCommand
FadeIn/FadeOut
```

### Étape 4 : async/await

```text
CutsceneRunner
CutsceneApi
RunCommand(command) -> Task
Task.WhenAll pour actions parallèles
```

### Étape 5 : skip et restauration

```text
CancelAll
CompleteImmediately
CutsceneStateSnapshot
restauration input/camera/dialogue
```

### Étape 6 : sérialisation

```text
CutsceneAsset
CutsceneActionData
CutsceneCommandFactory
CutsceneBindingResolver
JSON ou format asset CasaEngine
```

### Étape 7 : éditeur lecture seule

```text
affichage de la liste d’actions
affichage des paramètres
affichage des groupes parallèles
validation des bindings
validation des dialogues/animations
affichage des erreurs
```

---

## Résumé

Le système recommandé repose sur cette idée :

```text
Une cutscene est écrite comme une suite d’instructions,
mais chaque instruction est une commande non bloquante
mise à jour par le moteur à chaque frame.
```

Architecture minimale :

```text
CutsceneSystem
    ├── CutsceneDirector
    ├── CutsceneAsset
    ├── CutsceneActionData
    ├── WaitCutsceneActionData
    ├── SequenceCutsceneActionData
    ├── ParallelCutsceneActionData
    ├── CutsceneAssetLoader
    ├── CutsceneValidationResult
    └── CutsceneDebugSnapshot
```

Pour CasaEngine, la stratégie recommandée est :

```text
1. S’appuyer sur World.CoroutineManager.
2. Ne pas créer CutsceneRunner.
3. Ajouter CutsceneDirector dans World comme façade.
4. Implémenter uniquement Wait, Sequence, Parallel et Stop.
5. Charger CutsceneAsset via le système d’assets CasaEngine.
6. Ajouter validation, debug et éditeur lecture seule.
7. Reporter toutes les commandes gameplay à une version future.
```

Cette approche permet d’obtenir rapidement un socle de cutscene testable sans inventer de services gameplay ni dupliquer le scheduler de coroutines existant.

Decisions: see [ADR-0020](../decisions/0020-cutscenes-v1-on-the-world-coroutine-manager.md).
