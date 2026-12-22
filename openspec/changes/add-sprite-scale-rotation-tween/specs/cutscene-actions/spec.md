## MODIFIED Requirements

### Requirement: Jeu d'actions reconnues

Le moteur SHALL reconnaître exactement 36 types d'action, identifiés par la chaîne du champ JSON `type` : Wait, MoveTo, NavigateTo, Sequence, Parallel, PlaySound, PlayMusic, StopMusic, FadeMusic, FadeScreen, WaitFrames, FadeScreenFrames, OpenScreen, PlayVideo, ChangeWorld, ShowSprite, HideSprite, PlayVideoSprite, StartVideoSprite, PlayCameraTrack, StartCameraTrack, MoveSprite, TintSprite, ScaleSprite, ScaleSpriteFrames, RotateSprite, RotateSpriteFrames, Repeat, At, ExitOnInput, Event, PlayClip, FaceEntity, MoveRelative, MoveBy, RestoreTransform.

Source : `CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs`

#### Scenario: Type connu

- **WHEN** un nœud d'action porte `"type": "Wait"`
- **THEN** le chargeur produit une action de type Wait

#### Scenario: Nouveau type d'animation de sprite

- **WHEN** un nœud d'action porte `"type": "ScaleSpriteFrames"`
- **THEN** le chargeur produit une action de type ScaleSpriteFrames, et non une action inconnue

### Requirement: Actions de sprite

Le moteur SHALL fournir ShowSprite (`entity`, `sprite`, `x`, `y`, `color`, `blend_mode`), HideSprite (`entity`), MoveSprite (`entity`, `x`, `y`, `speed` en unités monde par seconde, strictement positif) et TintSprite (`entity`, `color`, `duration` en secondes, supérieure ou égale à 0) ; elles SHALL exiger que le composant racine de l'entité soit un StaticSpriteComponent. ShowSprite et HideSprite sont instantanées et arrêtent le déplacement, la teinte, l'animation d'échelle et l'animation de rotation en cours ; MoveSprite et TintSprite démarrent un mouvement qui avance avec le temps de jeu écoulé, rendent la main dans la même mise à jour et remplacent un mouvement ou une teinte en cours. Dans ShowSprite, un champ omis conserve la valeur courante du composant, et `x` et `y` SHALL être donnés ensemble.

Source : `CasaEngine/Framework/Cutscenes/ShowSpriteCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/HideSpriteCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/MoveSpriteCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/TintSpriteCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: ShowSprite avec x seul

- **WHEN** ShowSprite porte `x` sans `y`
- **THEN** la validation produit l'erreur que `x` et `y` doivent être donnés ensemble

#### Scenario: Vitesse nulle

- **WHEN** MoveSprite porte `"speed": 0`
- **THEN** la validation produit l'erreur que `MoveSprite.speed` doit être supérieur à zéro

#### Scenario: ShowSprite arrête une rotation en cours

- **WHEN** un RotateSprite tourne un sprite et qu'un ShowSprite vise la même entité avant la fin
- **THEN** la rotation s'arrête sur l'angle courant, et aucune mise à jour suivante ne le change plus

## REMOVED Requirements

### Requirement: Aucune action n'anime l'échelle ni la rotation d'un sprite

**Reason** : ScaleSprite, ScaleSpriteFrames, RotateSprite et RotateSpriteFrames animent désormais l'échelle et la rotation d'un sprite.

**Migration** : aucune ; aucun fichier existant ne dépendait de cette absence.

## ADDED Requirements

### Requirement: Animation d'échelle d'un sprite

Le moteur SHALL fournir ScaleSprite (`entity`, `scale_x`, `scale_y`, `duration` en secondes) et ScaleSpriteFrames (`entity`, `scale_x`, `scale_y`, `frames` en nombre de mises à jour) : l'échelle X et l'échelle Y du sprite SHALL aller linéairement et indépendamment de leurs valeurs courantes vers les cibles, l'échelle Z restant inchangée. L'action rend la main dans la même mise à jour.

#### Scenario: Zoom anisotrope en frames

- **WHEN** un sprite d'échelle (2, 0) reçoit ScaleSpriteFrames `scale_x` 1, `scale_y` 1, `frames` 4
- **THEN** son échelle vaut (1.75, 0.25) après une mise à jour, (1.5, 0.5) après deux, et exactement (1, 1) après quatre

#### Scenario: Durée en secondes

- **WHEN** un sprite d'échelle (1, 1) reçoit ScaleSprite `scale_x` 3, `scale_y` 1, `duration` 1, et que le monde avance de 0.5 seconde
- **THEN** son échelle vaut (2, 1)

#### Scenario: La séquence continue

- **WHEN** ScaleSprite est suivie d'un ShowSprite dans une Sequence
- **THEN** le ShowSprite s'exécute dans la même mise à jour que le démarrage de ScaleSprite

### Requirement: Animation de rotation d'un sprite

Le moteur SHALL fournir RotateSprite (`entity`, `angle` en degrés, `duration` en secondes) et RotateSpriteFrames (`entity`, `angle` en degrés, `frames`) : la rotation du sprite autour de l'axe perpendiculaire à l'écran SHALL aller linéairement de l'angle courant vers l'angle cible, sans ramener la cible dans un tour, de sorte qu'une cible à 720 degrés depuis 0 fait deux tours. L'action rend la main dans la même mise à jour.

#### Scenario: Deux tours

- **WHEN** un sprite à 0 degré reçoit RotateSpriteFrames `angle` 720, `frames` 8
- **THEN** son angle vaut 90 degrés après une mise à jour et 720 degrés après huit, et il a fait deux tours complets

#### Scenario: Rotation en secondes

- **WHEN** un sprite à 0 degré reçoit RotateSprite `angle` -90, `duration` 2, et que le monde avance de 1 seconde
- **THEN** son angle vaut -45 degrés

### Requirement: Pivot des animations d'échelle et de rotation

L'échelle et la rotation animées SHALL s'appliquer autour de l'origine définie par l'asset sprite (`Origin` du `.sprite`), le même point que le dessin et les collisions du sprite ; aucune action ne porte de pivot.

#### Scenario: Rotation autour de l'origine de l'asset

- **WHEN** un sprite dont l'asset a son origine au centre de l'image tourne de 90 degrés
- **THEN** le centre de l'image reste à la position de l'entité, et les collisions tournent autour du même point

### Requirement: Fin exacte, durée nulle et remplacement

Une animation d'échelle ou de rotation SHALL poser exactement la cible à sa fin ; une `duration` de 0 ou des `frames` à 0 SHALL appliquer la cible dans la mise à jour de l'action ; une nouvelle animation du même genre (échelle ou rotation) sur la même entité SHALL remplacer celle en cours en partant de la valeur courante ; une animation d'échelle et une animation de rotation SHALL pouvoir tourner ensemble, et ensemble avec MoveSprite et TintSprite.

#### Scenario: Durée nulle

- **WHEN** RotateSprite porte `angle` 45 et `duration` 0
- **THEN** le sprite est à 45 degrés dans la mise à jour de l'action

#### Scenario: Remplacement en cours de route

- **WHEN** un ScaleSpriteFrames de (1, 1) vers (3, 3) sur 4 frames est remplacé après 2 frames par un ScaleSpriteFrames vers (1, 1) sur 2 frames
- **THEN** l'échelle part de (2, 2) et vaut exactement (1, 1) deux mises à jour plus tard

#### Scenario: Échelle, rotation et déplacement ensemble

- **WHEN** un ScaleSprite, un RotateSprite et un MoveSprite visent la même entité dans un Parallel
- **THEN** les trois animations avancent dans les mêmes mises à jour sans s'interrompre

### Requirement: Durée en frames indépendante du temps

ScaleSpriteFrames et RotateSpriteFrames SHALL avancer d'un pas par mise à jour du monde, quels que soient le temps écoulé et l'échelle de temps, comme WaitFrames ; ScaleSprite et RotateSprite SHALL avancer avec le temps de jeu écoulé, échelle de temps comprise, comme TintSprite.

#### Scenario: Échelle de temps doublée

- **WHEN** l'échelle de temps du monde vaut 2 et qu'un RotateSpriteFrames de 0 à 80 degrés sur 8 frames démarre
- **THEN** l'angle vaut 10 degrés après une mise à jour, comme avec une échelle de temps de 1

### Requirement: Validation des animations d'échelle et de rotation

La validation SHALL refuser ScaleSprite, ScaleSpriteFrames, RotateSprite et RotateSpriteFrames lorsqu'un champ requis manque ou est hors domaine : `entity` présent ; `scale_x` et `scale_y` nombres finis supérieurs ou égaux à 0 ; `angle` nombre fini ; `duration` nombre fini supérieur ou égal à 0 ; `frames` entier supérieur ou égal à 0. Le message nomme l'action et le champ.

#### Scenario: Échelle négative

- **WHEN** ScaleSprite porte `"scale_x": -1`
- **THEN** la validation produit une erreur qui nomme `ScaleSprite.scale_x`

#### Scenario: Frames non entières

- **WHEN** RotateSpriteFrames porte `"frames": 2.5`
- **THEN** la validation produit une erreur qui nomme `RotateSpriteFrames.frames`

### Requirement: Entité sans composant sprite

À l'exécution, ScaleSprite, ScaleSpriteFrames, RotateSprite et RotateSpriteFrames SHALL faire échouer la lecture lorsque le composant racine de l'entité visée n'est pas un StaticSpriteComponent, comme MoveSprite.

#### Scenario: Entité sans sprite

- **WHEN** RotateSprite vise une entité dont le composant racine n'est pas un StaticSpriteComponent
- **THEN** la lecture échoue avec un message qui nomme RotateSprite et l'entité

### Requirement: Refus sur l'horloge avancée par le jeu

ScaleSprite, ScaleSpriteFrames, RotateSprite et RotateSpriteFrames SHALL être refusées à la validation d'une lecture sur l'horloge avancée par le jeu, avec la raison qu'elles suivent le temps du monde, comme MoveSprite et TintSprite.

#### Scenario: Lecture pas à pas refusée

- **WHEN** une cinématique qui contient ScaleSpriteFrames est lancée sur un directeur avancé par `Step()`
- **THEN** la lecture est invalide, et le message nomme ScaleSpriteFrames et le temps du monde

### Requirement: Sérialisation additive des nouvelles actions

Le format `.cutscene` SHALL lire et écrire les quatre nouvelles actions avec les clés `entity`, `scale_x`, `scale_y`, `angle`, `duration` et `frames` ; un fichier qui ne les utilise pas SHALL se lire et s'écrire à l'identique.

#### Scenario: Aller-retour

- **WHEN** une cinématique contenant les quatre actions est enregistrée puis relue
- **THEN** chaque action relue porte les mêmes valeurs que l'originale
