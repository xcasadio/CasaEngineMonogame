## MODIFIED Requirements

### Requirement: Jeu d'actions reconnues

Le moteur SHALL reconnaître exactement 39 types d'action, identifiés par la chaîne du champ JSON `type`. WaitFrames et FadeScreenFrames, comptés en images, sont retirés (ADR-0392).

Source : `CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs`

#### Scenario: Liste complète

- **WHEN** on énumère les types d'action reconnus
- **THEN** la liste est exactement : Wait, MoveTo, NavigateTo, Sequence, Parallel, PlaySound, PlayMusic, StopMusic, FadeMusic, FadeScreen, OpenScreen, PlayVideo, ChangeWorld, ShowSprite, HideSprite, PlayVideoSprite, StartVideoSprite, PlayCameraTrack, StartCameraTrack, MoveSprite, TintSprite, ScaleSprite, RotateSprite, Repeat, At, ExitOnInput, Event, PlayClip, FaceEntity, MoveRelative, MoveBy, RestoreTransform, SetVisible, FadeEntity, CameraShot, PlayEffect, WaitSignal, StopSound, TintGroup

#### Scenario: Type connu

- **WHEN** un nœud d'action porte `"type": "Wait"`
- **THEN** le chargeur produit une action de type Wait

#### Scenario: Arrêt d'un son

- **WHEN** un nœud d'action porte `"type": "StopSound"`
- **THEN** le chargeur produit une action de type StopSound, et non une action inconnue

#### Scenario: Teinte de groupe

- **WHEN** un nœud d'action porte `"type": "TintGroup"`
- **THEN** le chargeur produit une action de type TintGroup, et non une action inconnue

#### Scenario: Nouveau type d'animation de sprite

- **WHEN** un nœud d'action porte `"type": "ScaleSprite"`
- **THEN** le chargeur produit une action de type ScaleSprite, et non une action inconnue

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

**Reason** : ScaleSprite et RotateSprite animent désormais l'échelle et la rotation d'un sprite.

**Migration** : aucune ; aucun fichier existant ne dépendait de cette absence.

## ADDED Requirements

### Requirement: Animation d'échelle d'un sprite

Le moteur SHALL fournir ScaleSprite (`entity`, `scale_x`, `scale_y`, `duration` en secondes) : l'échelle X et l'échelle Y du sprite SHALL aller linéairement et indépendamment de leurs valeurs courantes vers les cibles, l'échelle Z restant inchangée. L'action rend la main dans la même mise à jour.

#### Scenario: Zoom anisotrope

- **WHEN** un sprite d'échelle (2, 0) reçoit ScaleSprite `scale_x` 1, `scale_y` 1, `duration` 0.4, et que le monde avance de 0.1 seconde
- **THEN** son échelle vaut (1.75, 0.25), puis exactement (1, 1) une fois 0.4 seconde écoulée

#### Scenario: La séquence continue

- **WHEN** ScaleSprite est suivie d'un ShowSprite dans une Sequence
- **THEN** le ShowSprite s'exécute dans la même mise à jour que le démarrage de ScaleSprite

### Requirement: Animation de rotation d'un sprite

Le moteur SHALL fournir RotateSprite (`entity`, `angle` en degrés, `duration` en secondes) : la rotation du sprite autour de l'axe perpendiculaire à l'écran SHALL aller linéairement de l'angle courant vers l'angle cible, sans ramener la cible dans un tour, de sorte qu'une cible à 720 degrés depuis 0 fait deux tours. L'action rend la main dans la même mise à jour.

#### Scenario: Deux tours

- **WHEN** un sprite à 0 degré reçoit RotateSprite `angle` 720, `duration` 2, et que le monde avance de 0.25 seconde
- **THEN** son angle vaut 90 degrés, et il vaut 720 degrés après 2 secondes, soit deux tours complets

#### Scenario: Rotation négative

- **WHEN** un sprite à 0 degré reçoit RotateSprite `angle` -90, `duration` 2, et que le monde avance de 1 seconde
- **THEN** son angle vaut -45 degrés

### Requirement: Animations pilotées par le temps

ScaleSprite et RotateSprite SHALL avancer avec le temps de jeu écoulé, échelle de temps comprise, comme TintSprite : le résultat à un instant donné ne dépend pas du nombre de mises à jour ni de la cadence d'affichage.

#### Scenario: Cadence différente, même résultat

- **WHEN** une RotateSprite de 0 à 90 degrés sur 1 seconde avance une fois par mises à jour de 1/30 de seconde et une fois par mises à jour de 1/144 de seconde
- **THEN** l'angle vaut 45 degrés à 0.5 seconde écoulée dans les deux cas, à l'arrondi flottant près

#### Scenario: Échelle de temps doublée

- **WHEN** l'échelle de temps du monde vaut 2 et qu'une ScaleSprite de (1, 1) vers (3, 3) sur 1 seconde démarre
- **THEN** l'échelle vaut exactement (3, 3) après 0.5 seconde réelle

### Requirement: Pivot des animations d'échelle et de rotation

L'échelle et la rotation animées SHALL s'appliquer autour de l'origine définie par l'asset sprite (`Origin` du `.sprite`), le même point que le dessin et les collisions du sprite ; aucune action ne porte de pivot.

#### Scenario: Rotation autour de l'origine de l'asset

- **WHEN** un sprite dont l'asset a son origine au centre de l'image tourne de 90 degrés
- **THEN** le centre de l'image reste à la position de l'entité, et les collisions tournent autour du même point

### Requirement: Fin exacte, durée nulle et remplacement

Une animation d'échelle ou de rotation SHALL poser exactement la cible à sa fin ; une `duration` de 0 SHALL appliquer la cible dans la mise à jour de l'action ; une nouvelle animation du même genre sur la même entité SHALL remplacer celle en cours en partant de la valeur courante ; échelle, rotation, MoveSprite et TintSprite SHALL pouvoir tourner ensemble sur la même entité.

#### Scenario: Durée nulle

- **WHEN** RotateSprite porte `angle` 45 et `duration` 0
- **THEN** le sprite est à 45 degrés dans la mise à jour de l'action

#### Scenario: Remplacement en cours de route

- **WHEN** une ScaleSprite de (1, 1) vers (3, 3) sur 1 seconde est remplacée après 0.5 seconde par une ScaleSprite vers (1, 1) sur 0.5 seconde
- **THEN** l'échelle part de (2, 2) et vaut exactement (1, 1) 0.5 seconde plus tard

#### Scenario: Échelle, rotation et déplacement ensemble

- **WHEN** un ScaleSprite, un RotateSprite et un MoveSprite visent la même entité dans un Parallel
- **THEN** les trois animations avancent dans les mêmes mises à jour sans s'interrompre

### Requirement: Validation des animations d'échelle et de rotation

La validation SHALL refuser ScaleSprite et RotateSprite lorsqu'un champ requis manque ou est hors domaine : `entity` présent ; `scale_x` et `scale_y` nombres finis supérieurs ou égaux à 0 ; `angle` nombre fini ; `duration` nombre fini supérieur ou égal à 0. Le message nomme l'action et le champ.

#### Scenario: Échelle négative

- **WHEN** ScaleSprite porte `"scale_x": -1`
- **THEN** la validation produit une erreur qui nomme `ScaleSprite.scale_x`

#### Scenario: Durée absente

- **WHEN** RotateSprite ne porte pas `duration`
- **THEN** la validation produit une erreur qui nomme `RotateSprite.duration`

### Requirement: Entité sans composant sprite

À l'exécution, ScaleSprite et RotateSprite SHALL faire échouer la lecture lorsque le composant racine de l'entité visée n'est pas un StaticSpriteComponent, comme MoveSprite.

#### Scenario: Entité sans sprite

- **WHEN** RotateSprite vise une entité dont le composant racine n'est pas un StaticSpriteComponent
- **THEN** la lecture échoue avec un message qui nomme RotateSprite et l'entité

### Requirement: Refus sur l'horloge avancée par le jeu

ScaleSprite et RotateSprite SHALL être refusées à la validation d'une lecture sur l'horloge avancée par le jeu, avec la raison qu'elles suivent le temps du monde, comme MoveSprite et TintSprite.

#### Scenario: Lecture pas à pas refusée

- **WHEN** une cinématique qui contient ScaleSprite est lancée sur un directeur avancé par `Step()`
- **THEN** la lecture est invalide, et le message nomme ScaleSprite et le temps du monde

### Requirement: Sérialisation additive des nouvelles actions

Le format `.cutscene` SHALL lire et écrire ScaleSprite et RotateSprite avec les clés `entity`, `scale_x`, `scale_y`, `angle` et `duration` ; un fichier qui ne les utilise pas SHALL se lire et s'écrire à l'identique.

#### Scenario: Aller-retour

- **WHEN** une cinématique contenant ScaleSprite et RotateSprite est enregistrée puis relue
- **THEN** chaque action relue porte les mêmes valeurs que l'originale
