# cutscene-actions Specification

## Purpose

Décrire les actions d'une cutscène (`.cutscene`) : leur nom de type, leurs champs JSON, leurs unités, leur composition en arbre et leur validation. Ce document décrit le comportement existant de `CasaEngine.Framework.Cutscenes`.

## Requirements

### Requirement: Jeu d'actions reconnues

Le moteur SHALL reconnaître exactement 32 types d'action, identifiés par la chaîne du champ JSON `type` : Wait, MoveTo, NavigateTo, Sequence, Parallel, PlaySound, PlayMusic, StopMusic, FadeMusic, FadeScreen, WaitFrames, FadeScreenFrames, OpenScreen, PlayVideo, ChangeWorld, ShowSprite, HideSprite, PlayVideoSprite, StartVideoSprite, PlayCameraTrack, StartCameraTrack, MoveSprite, TintSprite, Repeat, At, ExitOnInput, Event, PlayClip, FaceEntity, MoveRelative, MoveBy, RestoreTransform.

Source : `CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs`

#### Scenario: Type connu

- **WHEN** un nœud d'action porte `"type": "Wait"`
- **THEN** le chargeur produit une action de type Wait

### Requirement: Aucune action n'anime l'échelle ni la rotation d'un sprite

Le moteur SHALL, dans son jeu d'actions actuel, ne proposer aucune action qui anime l'échelle ou la rotation d'un sprite : les actions de sprite sont ShowSprite, HideSprite, MoveSprite (position) et TintSprite (couleur), et les actions MoveBy, MoveRelative, FaceEntity et RestoreTransform agissent sur des entités par nom ou par `$role`, pas sur l'échelle d'un sprite.

Source : `CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs`

#### Scenario: Recherche d'une action d'échelle

- **WHEN** on cherche dans la liste des types d'action une action d'échelle ou de rotation de sprite
- **THEN** aucune n'existe dans la liste

### Requirement: Format du fichier cutscene

Le moteur SHALL écrire un asset cutscene avec les champs `id`, `name`, `type` (valeur `CutsceneAsset`), `version`, `schema_version`, `roles` (seulement si la liste n'est pas vide) et `root_action` (seulement si l'action racine existe), et SHALL refuser au chargement une `version` supérieure à la version courante (1) ou inférieure ou égale à 0.

Source : `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs`, `CasaEngine/Framework/Cutscenes/CutsceneAsset.cs`

#### Scenario: Version trop récente

- **WHEN** un fichier porte `"version": 2` alors que la version courante est 1
- **THEN** le chargement lève une `InvalidOperationException` indiquant que la version est plus récente que celle supportée

#### Scenario: Version absente

- **WHEN** le champ `version` est absent
- **THEN** la version courante est utilisée

### Requirement: Composition Sequence et Parallel

Le moteur SHALL représenter Sequence et Parallel par un champ `actions` (tableau d'actions) ; les éléments du tableau qui ne sont pas des objets JSON sont ignorés au chargement, et un `actions` absent donne une liste vide.

Source : `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs`, `CasaEngine/Framework/Cutscenes/SequenceCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/ParallelCutsceneActionData.cs`

#### Scenario: Tableau d'actions

- **WHEN** un nœud Sequence contient trois objets dans `actions`
- **THEN** l'action chargée contient trois actions enfants dans le même ordre

#### Scenario: Élément non objet

- **WHEN** `actions` contient une valeur qui n'est pas un objet
- **THEN** cette valeur est ignorée sans erreur de chargement

### Requirement: Action Repeat

Le moteur SHALL rejouer en séquence les actions enfants d'un Repeat pendant `count` tours (entier, champ `count` obligatoire), la valeur 0 signifiant une répétition sans fin ; la validation SHALL refuser un `count` absent ou négatif.

Source : `CasaEngine/Framework/Cutscenes/RepeatCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: Répétition sans fin

- **WHEN** un Repeat porte `"count": 0`
- **THEN** il est valide et boucle sans fin

#### Scenario: Compte négatif

- **WHEN** un Repeat porte `"count": -1`
- **THEN** la validation produit l'erreur que `Repeat.count` doit être supérieur ou égal à zéro

### Requirement: Boucle sans fin d'actions instantanées

Le moteur SHALL faire échouer la lecture lorsqu'un tour d'un Repeat sans fin se termine sans qu'aucune image ne s'écoule, afin qu'une boucle d'actions instantanées ne gèle pas le jeu.

Source : `CasaEngine/Framework/Cutscenes/RepeatCutsceneActionData.cs`

#### Scenario: Boucle instantanée

- **WHEN** un Repeat de `count` 0 ne contient que des actions instantanées
- **THEN** la lecture de la cutscène échoue

### Requirement: Action At

Le moteur SHALL attendre `seconds` secondes (nombre, défaut 0) à partir du démarrage de l'action At, puis jouer ses actions enfants en séquence ; la validation SHALL refuser un `seconds` négatif. Dans un Parallel, tous les At démarrent ensemble et `seconds` est le temps de chacun dans ce bloc.

Source : `CasaEngine/Framework/Cutscenes/AtCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: At dans un Parallel

- **WHEN** un Parallel contient At 1 s et At 3 s
- **THEN** les deux délais courent à partir du même instant de départ du Parallel

### Requirement: Attentes en secondes et en images

Le moteur SHALL fournir Wait (champ `seconds`, secondes, doit être supérieur ou égal à zéro) et WaitFrames (champ `frames`, entier, nombre de mises à jour du jeu, obligatoire et supérieur ou égal à zéro) ; WaitFrames SHALL ignorer le temps écoulé et l'échelle de temps, et un compte de 0 le termine aussitôt.

Source : `CasaEngine/Framework/Cutscenes/WaitCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/WaitFramesCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: Attente à zéro image

- **WHEN** WaitFrames porte `"frames": 0`
- **THEN** l'action suivante s'exécute dans la même mise à jour

#### Scenario: Nombre d'images décimal

- **WHEN** WaitFrames porte `"frames": 1.5`
- **THEN** le chargeur signale une erreur de format `frames must be an integer`, reprise par la validation

### Requirement: Actions de sprite

Le moteur SHALL fournir ShowSprite (`entity`, `sprite`, `x`, `y`, `color`, `blend_mode`), HideSprite (`entity`), MoveSprite (`entity`, `x`, `y`, `speed` en unités monde par seconde, strictement positif) et TintSprite (`entity`, `color`, `duration` en secondes, supérieure ou égale à 0) ; elles SHALL exiger que le composant racine de l'entité soit un StaticSpriteComponent. ShowSprite et HideSprite sont instantanées et arrêtent le déplacement ou la teinte en cours ; MoveSprite et TintSprite démarrent un mouvement qui avance avec le temps de jeu écoulé, rendent la main dans la même mise à jour et remplacent un mouvement ou une teinte en cours. Dans ShowSprite, un champ omis conserve la valeur courante du composant, et `x` et `y` SHALL être donnés ensemble.

Source : `CasaEngine/Framework/Cutscenes/ShowSpriteCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/HideSpriteCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/MoveSpriteCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/TintSpriteCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: ShowSprite avec x seul

- **WHEN** ShowSprite porte `x` sans `y`
- **THEN** la validation produit l'erreur que `x` et `y` doivent être donnés ensemble

#### Scenario: Vitesse nulle

- **WHEN** MoveSprite porte `"speed": 0`
- **THEN** la validation produit l'erreur que `MoveSprite.speed` doit être supérieur à zéro

### Requirement: Valeurs JSON communes

Le moteur SHALL lire une couleur comme `[r, g, b]` (opaque) ou `[r, g, b, a]` avec des entiers de 0 à 255, un vecteur comme `{ "x", "y", "z" }` de trois nombres finis, et un nom d'énumération par sa chaîne exacte ; toute valeur mal formée SHALL être conservée comme erreur de format par clé et rapportée par la validation plutôt que levée.

Source : `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: Couleur à deux composantes

- **WHEN** `color` vaut `[255, 0]`
- **THEN** l'erreur de format de `color` indique `[r, g, b]` ou `[r, g, b, a]`

### Requirement: Actions d'écran et de monde

Le moteur SHALL fournir FadeScreen (`r`, `g`, `b`, `duration_seconds`, `blend_mode`, bloquante, durée 0 = application immédiate), FadeScreenFrames (`from`, `to`, `frames`, `layer`, `blend_mode`, et pour un balayage `wipe_edge`, `wipe_from`, `wipe_to` de 0 à 1, durée en mises à jour du jeu, bloquante), OpenScreen (`target`), PlayVideo (`target`) et ChangeWorld (`target`) ; la validation SHALL refuser un `target` vide pour OpenScreen, PlayVideo et ChangeWorld, et SHALL exiger `from`, `to`, `frames`, `layer` et `blend_mode` pour FadeScreenFrames.

Source : `CasaEngine/Framework/Cutscenes/FadeScreenCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/FadeScreenFramesCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/OpenScreenCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/PlayVideoCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/ChangeWorldCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: Fondu sans couleur de départ

- **WHEN** FadeScreenFrames n'a pas de champ `from`
- **THEN** la validation signale que `from` est requis

#### Scenario: ChangeWorld sans cible

- **WHEN** ChangeWorld n'a pas de `target`
- **THEN** la validation produit l'erreur `ChangeWorld.target is required and must not be empty`

### Requirement: Actions audio

Le moteur SHALL fournir PlaySound (`sound_asset_id`, `volume` de 0 à 1 défaut 1, `bus_name`, et optionnellement `entity`, `bone`, `follow`, `lifetime`), PlayMusic (`sound_asset_id`, `fade_in_seconds` défaut 0, `crossfade` défaut true, `lifetime`), StopMusic (`fade_out_seconds`) et FadeMusic (`target_volume` de 0 à 1, `duration_seconds`) ; `lifetime` SHALL valoir `World` (défaut, le son s'arrête avec le monde) ou `Game` (il survit aux changements de monde). PlaySound, PlayMusic et StopMusic ne bloquent pas ; FadeMusic bloque jusqu'à la fin de la rampe.

Source : `CasaEngine/Framework/Cutscenes/PlaySoundCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/PlayMusicCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/StopMusicCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/FadeMusicCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/CutsceneAudioLifetime.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: Bone sans entité

- **WHEN** PlaySound porte `bone` ou `follow` sans `entity`
- **THEN** la validation produit une erreur indiquant que `bone` ou `follow` a besoin d'une entité

#### Scenario: Volume hors plage

- **WHEN** PlaySound porte `"volume": 1.5`
- **THEN** la validation produit l'erreur que le volume doit être entre zéro et un

### Requirement: Déplacements d'entité

Le moteur SHALL fournir MoveTo et NavigateTo (`entity`, `destination` vecteur, `stopping_distance` défaut 0.1, `timeout_seconds` défaut 0, tous deux supérieurs ou égaux à zéro), MoveBy (`entity`, `offset` vecteur dans le repère de l'entité au démarrage, `seconds`), MoveRelative (`entity`, `toward`, `stop_distance`, `stop_distance_add`, `seconds`, `keep_height` défaut true) et FaceEntity (`entity`, `toward`, `seconds`, `yaw_offset_degrees`, rotation autour de l'axe vertical du monde seulement) ; MoveBy, MoveRelative et FaceEntity SHALL être linéaires sur `seconds` de l'horloge de lecture et atteindre une valeur finale exacte, `seconds` 0 appliquant l'effet aussitôt.

Source : `CasaEngine/Framework/Cutscenes/MoveToCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/NavigateToCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/MoveByCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/MoveRelativeCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/FaceEntityCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs`

#### Scenario: Distance d'arrêt négative

- **WHEN** MoveRelative porte `"stop_distance": -1`
- **THEN** la validation produit l'erreur que `stop_distance` doit être supérieur ou égal à zéro

### Requirement: Action PlayClip

Le moteur SHALL jouer un clip nommé (`clip`) sur le maillage animé de l'entité (`entity`) avec `loop` (défaut false), `wait` (`"end"` par défaut ou `"none"`), `hold` (défaut false), `speed` (strictement positif, défaut 1), `fade_seconds` (défaut 0), `start_seconds` (défaut 0) et `start_seconds_add` ; la validation SHALL refuser `loop` à true avec `wait` valant `"end"`, une `speed` non strictement positive et un `fade_seconds` négatif.

Source : `CasaEngine/Framework/Cutscenes/PlayClipCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: Boucle avec attente de fin

- **WHEN** PlayClip porte `"loop": true` et `"wait": "end"`
- **THEN** la validation produit l'erreur indiquant qu'il faut utiliser `wait` `"none"` ou `loop` false

#### Scenario: Valeur de wait inconnue

- **WHEN** PlayClip porte `"wait": "forever"`
- **THEN** le chargeur signale que `wait` doit valoir `"end"` ou `"none"`

### Requirement: Rôles

Le moteur SHALL accepter une liste `roles` de noms (chaînes composées de lettres ASCII, chiffres, `-` et `_`, sans doublon, non vides) et une entité référencée par `$role` dans une action ; la validation SHALL refuser une référence `$role` non déclarée, et RestoreTransform SHALL exiger un `$role` (la pose rétablie étant celle enregistrée au démarrage de la lecture pour les rôles liés) avec au moins `position` ou `rotation` à true (défauts true).

Source : `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`, `CasaEngine/Framework/Cutscenes/RestoreTransformCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/CutsceneRoles.cs`

#### Scenario: Rôle non déclaré

- **WHEN** une action référence `$hero` alors que `roles` ne contient pas `hero`
- **THEN** la validation produit l'erreur que la référence n'est pas un rôle déclaré de la cutscène

#### Scenario: RestoreTransform sans effet

- **WHEN** RestoreTransform porte `"position": false` et `"rotation": false`
- **THEN** la validation produit l'erreur que l'action ne restaurerait rien

### Requirement: Actions d'événement, d'entrée, de vidéo et de caméra

Le moteur SHALL fournir Event (`name` obligatoire, `payload` texte optionnel, instantanée, émet un événement au jeu), ExitOnInput (`mapping`, `inputs` d'au moins un nom, `next_cutscene`, armée jusqu'à la fin de la cutscène, déclenchée par l'appui de l'image et non par un bouton maintenu), PlayVideoSprite et StartVideoSprite (`entity`, composant VideoSpriteComponent), PlayCameraTrack et StartCameraTrack (`entity`, composant CameraTrackComponent) ; les variantes Play attendent la fin de la vidéo ou de la piste, les variantes Start rendent la main aussitôt.

Source : `CasaEngine/Framework/Cutscenes/EventCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/ExitOnInputCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/PlayVideoSpriteCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/StartVideoSpriteCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/PlayCameraTrackCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/StartCameraTrackCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: ExitOnInput sans entrée

- **WHEN** ExitOnInput a une liste `inputs` vide
- **THEN** la validation produit l'erreur que `inputs` doit nommer au moins une entrée

### Requirement: Type d'action inconnu

Le moteur SHALL, lorsqu'un nœud porte un `type` absent ou non reconnu, le charger comme action inconnue qui conserve le nom du type (une chaîne vide si `type` est absent), et la validation SHALL le refuser avec l'erreur `Unknown cutscene action type: <type>.`.

Source : `CasaEngine/Framework/Cutscenes/UnknownCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: Type inconnu

- **WHEN** un nœud porte `"type": "Teleport"`
- **THEN** le chargement réussit et la validation produit `Unknown cutscene action type: Teleport.`

### Requirement: Validation de l'asset

Le moteur SHALL valider un asset en refusant l'absence d'action racine (`RootAction is required.`), en parcourant récursivement les actions avec un chemin de la forme `root_action…`, et en rapportant les erreurs de format de chargement par clé ; les erreurs ont une sévérité et sont accumulées dans un résultat de validation.

Source : `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidationResult.cs`

#### Scenario: Asset sans action racine

- **WHEN** un asset n'a pas de `root_action`
- **THEN** la validation produit l'erreur `RootAction is required.` pour le chemin `root_action`
