# cutscene-actions Specification

## Purpose

Décrire les actions d'une cutscène (`.cutscene`) : leur nom de type, leurs champs JSON, leurs unités, leur composition en arbre et leur validation. Ce document décrit le comportement existant de `CasaEngine.Framework.Cutscenes`.

## Requirements

### Requirement: Jeu d'actions reconnues

Le moteur SHALL reconnaître exactement 37 types d'action, identifiés par la chaîne du champ JSON `type`. WaitFrames et FadeScreenFrames, comptés en images, sont retirés (ADR-0392).

Source : `CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs`

#### Scenario: Liste complète

- **WHEN** on énumère les types d'action reconnus
- **THEN** la liste est exactement : Wait, MoveTo, NavigateTo, Sequence, Parallel, PlaySound, PlayMusic, StopMusic, FadeMusic, FadeScreen, OpenScreen, PlayVideo, ChangeWorld, ShowSprite, HideSprite, PlayVideoSprite, StartVideoSprite, PlayCameraTrack, StartCameraTrack, MoveSprite, TintSprite, Repeat, At, ExitOnInput, Event, PlayClip, FaceEntity, MoveRelative, MoveBy, RestoreTransform, SetVisible, FadeEntity, CameraShot, PlayEffect, WaitSignal, StopSound, TintGroup

#### Scenario: Type connu

- **WHEN** un nœud d'action porte `"type": "Wait"`
- **THEN** le chargeur produit une action de type Wait

#### Scenario: Arrêt d'un son

- **WHEN** un nœud d'action porte `"type": "StopSound"`
- **THEN** le chargeur produit une action de type StopSound, et non une action inconnue

#### Scenario: Teinte de groupe

- **WHEN** un nœud d'action porte `"type": "TintGroup"`
- **THEN** le chargeur produit une action de type TintGroup, et non une action inconnue

### Requirement: Aucune action n'anime l'échelle ni la rotation d'un sprite

Le moteur SHALL, dans son jeu d'actions actuel, ne proposer aucune action qui anime l'échelle ou la rotation d'un sprite : les actions de sprite sont ShowSprite, HideSprite, MoveSprite (position) et TintSprite (couleur), et les actions MoveBy, MoveRelative, FaceEntity et RestoreTransform agissent sur des entités par nom ou par `$role`, pas sur l'échelle d'un sprite.

Source : `CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs`

#### Scenario: Recherche d'une action d'échelle

- **WHEN** on cherche dans la liste des types d'action une action d'échelle ou de rotation de sprite
- **THEN** aucune n'existe dans la liste

### Requirement: Format du fichier cutscene

Le moteur SHALL écrire un asset cutscene avec les champs `id`, `name`, `type` (valeur `CutsceneAsset`), `version`, `schema_version`, `roles` (seulement si la liste n'est pas vide) et `root_action` (seulement si l'action racine existe), et SHALL refuser au chargement une `version` supérieure à la version courante (2) ou inférieure ou égale à 0. La version lue est `version`, sinon `schema_version`, sinon 1 ; `schema_version` est écrit égal à `version`.

Source : `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs`, `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetUpgrader.cs`, `CasaEngine/Framework/Cutscenes/CutsceneAsset.cs`

#### Scenario: Version trop récente

- **WHEN** un fichier porte `"version": 3` alors que la version courante est 2
- **THEN** le chargement lève une `InvalidOperationException` indiquant que la version est plus récente que celle supportée

#### Scenario: Version absente

- **WHEN** les champs `version` et `schema_version` sont absents
- **THEN** le fichier est lu comme un fichier de version 1 et mis à niveau en version 2 au chargement

### Requirement: Mise à niveau d'un fichier de version 1

Le moteur SHALL transformer le JSON d'un fichier de version 1 en JSON de version 2 avant de le lire, sans modifier la source : dans `root_action` et dans chaque tableau `actions`, à toute profondeur, WaitFrames de N images SHALL devenir un Wait de N / R secondes, et FadeScreenFrames SHALL devenir le FadeScreen explicite avec les mêmes clés et `duration_seconds` = N / R. R SHALL valoir `CutsceneAsset.Version1FramesPerSecond` (60), ou la clé racine `frames_per_second` d'un fichier de version 1 (nombre fini supérieur à 0). Une action en images que le validateur de la version 1 refusait SHALL rester non convertie, lue comme type inconnu, et la validation SHALL en donner la cause. L'asset SHALL garder `UpgradedFrom`, non sauvé ; une sauvegarde écrit la version 2.

Source : `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetUpgrader.cs`, `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs`, `CasaEngine/Framework/Cutscenes/CutsceneAsset.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: Attente en images d'un fichier de version 1

- **WHEN** un fichier sans `version` contient `{ "type": "WaitFrames", "frames": 90 }`
- **THEN** l'asset chargé contient un Wait de 1,5 seconde et `UpgradedFrom` vaut 1

#### Scenario: Cadence déclarée

- **WHEN** un fichier de version 1 porte `"frames_per_second": 30` et un FadeScreenFrames de `"frames": 15`
- **THEN** l'asset chargé contient un FadeScreen explicite de `duration_seconds` 0,5 avec les mêmes `from`, `to`, `layer` et `blend_mode`

#### Scenario: Action non convertible

- **WHEN** un fichier de version 1 contient un WaitFrames sans `frames`
- **THEN** l'action est lue comme type inconnu et la validation produit une erreur qui en donne la cause

#### Scenario: Cadence dans un fichier de version 2

- **WHEN** un fichier de version 2 porte `frames_per_second`
- **THEN** la validation produit une erreur sur `frames_per_second`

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

### Requirement: Attente en secondes

Le moteur SHALL fournir Wait (champ `seconds`, secondes du temps de jeu à l'échelle de temps, doit être supérieur ou égal à zéro) ; un `seconds` de 0 SHALL laisser l'action suivante s'exécuter dans la même mise à jour. Aucune action ne compte de durée en images ; dans un fichier de version 2, WaitFrames et FadeScreenFrames SHALL être lus comme types inconnus, avec une erreur qui nomme leur remplaçant en secondes.

Source : `CasaEngine/Framework/Cutscenes/WaitCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: Attente nulle

- **WHEN** Wait porte `"seconds": 0`
- **THEN** l'action suivante s'exécute dans la même mise à jour

#### Scenario: Action en images dans un fichier de version 2

- **WHEN** un fichier de version 2 contient `{ "type": "WaitFrames", "frames": 1 }`
- **THEN** la validation produit l'erreur que WaitFrames est retiré et qu'il faut un Wait de `seconds` = frames / cadence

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

Le moteur SHALL fournir FadeScreen (`r`, `g`, `b`, `duration_seconds`, `blend_mode`, bloquante, durée 0 = application immédiate ; forme explicite : `from`, `to`, `layer`, `sort_order` (entier signé de 32 bits, optionnel, ADR-0391), et pour un balayage `wipe_edge`, `wipe_from`, `wipe_to` de 0 à 1), OpenScreen (`target`), PlayVideo (`target`) et ChangeWorld (`target`) ; la validation SHALL refuser un `target` vide pour OpenScreen, PlayVideo et ChangeWorld, et SHALL exiger `from` et `to` pour la forme explicite de FadeScreen.

Source : `CasaEngine/Framework/Cutscenes/FadeScreenCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/OpenScreenCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/PlayVideoCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/ChangeWorldCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: Fondu sans couleur de départ

- **WHEN** FadeScreen porte `to` et `layer` sans `from`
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

### Requirement: Égalité entre un Wait suivi d'actions et un At

Le moteur SHALL démarrer et terminer chaque action d'un At de `s` secondes à la même mise à jour que si ces actions suivaient un Wait de `s` secondes à la même place, sur le directeur du monde comme sur une horloge pilotée par le jeu. La fin de la cutscene SHALL aussi tomber à la même mise à jour.

Source : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`

#### Scenario: Wait en tête d'une branche

- **WHEN** une branche d'un Parallel contient Wait 0,5 s, A, B, et une autre cutscene la même branche avec At 0,5 s [A, B]
- **THEN** A et B démarrent et se terminent aux mêmes numéros de mise à jour dans les deux

#### Scenario: Wait au milieu d'une séquence

- **WHEN** une action dont la durée n'est pas connue d'avance précède Wait 0,5 s puis A
- **THEN** A démarre à la même mise à jour avec At 0,5 s [A]

#### Scenario: Wait dans une boucle

- **WHEN** un Repeat de trois tours contient A, Wait 0,5 s, B, Wait 0,2 s
- **THEN** remplacer le premier Wait par At 0,5 s [B] garde les mêmes numéros de mise à jour à chaque tour

#### Scenario: Plusieurs Wait de suite

- **WHEN** Wait a, Wait b, A devient At a [At b [A]]
- **THEN** A démarre à la même mise à jour, y compris quand les durées ne tombent pas sur une mise à jour entière

### Requirement: Action SetVisible

Le moteur SHALL fournir l'action instantanée SetVisible avec `visible` et une cible, `entity` ou `group`, l'une et pas l'autre. Sur une entité, elle SHALL écrire `Entity.IsVisible`. Sur un groupe, elle SHALL cacher le groupe pour cette lecture ou retirer ce masquage. Le changement SHALL se dessiner au pas, sur l'horloge de rendu du directeur quand il en a une.

#### Scenario: Entité déplacée par le jeu

- **WHEN** le jeu déplace une entité à chaque image et que l'action la montre ou la cache
- **THEN** sa place dessinée est la même qu'en l'absence de l'action, pendant la lecture, à sa fin et après

#### Scenario: Cible vidée dans l'éditeur

- **WHEN** l'auteur remplace `entity` par `group`, ou l'inverse, et que la première cible reste un texte vide
- **THEN** l'action est valide, et le fichier enregistré ne contient que la cible remplie

#### Scenario: Sol sans horloge

- **WHEN** un directeur à 15 pas par seconde cache au même pas un corps qui bouge et un sol qu'il n'a jamais posé, dessinés à 60 images par seconde
- **THEN** les deux disparaissent sur la même image, avec une teinte de groupe changée à ce pas

#### Scenario: Deux cibles

- **WHEN** l'action a `entity` et `group`
- **THEN** la validation produit une erreur

#### Scenario: Aucune cible

- **WHEN** l'action n'a ni `entity` ni `group`
- **THEN** la validation produit une erreur

#### Scenario: Groupe absent

- **WHEN** aucune entité du monde n'est dans le groupe caché
- **THEN** un avertissement nomme le groupe et la lecture continue

### Requirement: Même règle pour les sprites et les fondus

ShowSprite, HideSprite et FadeEntity SHALL attacher à l'horloge de rendu du directeur ce qu'elles changent, avant leur premier changement, et rien d'autre. La visibilité d'un sprite et l'opacité d'un maillage à squelette SHALL se dessiner au pas. Un sprite placé par ShowSprite ne SHALL pas glisser vers sa place.

#### Scenario: Sprite montré et entité cachée au même pas

- **WHEN** un directeur à 15 pas par seconde montre un sprite et cache une entité au même pas, dessinés à 60 images par seconde
- **THEN** le sprite apparaît sur l'image où l'entité disparaît

#### Scenario: Fondu instantané

- **WHEN** FadeEntity sans durée change l'opacité d'un corps sans horloge
- **THEN** la nouvelle opacité est dessinée avec son pas, pas avant

#### Scenario: Corps animé et déplacé par le jeu pendant un fondu

- **WHEN** le jeu déplace, anime ou teinte à chaque image un corps que FadeEntity fond
- **THEN** sa place, sa pose et sa teinte sont dessinées sans retard, et son opacité au pas

### Requirement: Fin d'un masquage de groupe

Le masquage tenu par une lecture SHALL prendre fin avec elle. Après une fin normale sur une horloge de rendu, le dernier pas SHALL être dessiné avant le retour du groupe. Un arrêt, un échec, une lecture de remplacement ou un monde vidé SHALL le retirer aussitôt.

#### Scenario: Cutscene arrêtée

- **WHEN** la lecture est arrêtée pendant que le groupe est caché
- **THEN** le groupe est dessiné à l'image suivante, sans ses membres que le jeu cache

#### Scenario: Deux masquages de suite

- **WHEN** une lecture cache deux fois le même groupe puis le montre une fois
- **THEN** le groupe est dessiné
