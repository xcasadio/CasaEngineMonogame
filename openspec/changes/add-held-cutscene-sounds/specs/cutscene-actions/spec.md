## MODIFIED Requirements

### Requirement: Jeu d'actions reconnues

Le moteur SHALL reconnaître exactement 39 types d'action, identifiés par la chaîne du champ JSON `type`. WaitFrames et FadeScreenFrames, comptés en images, sont retirés (ADR-0392).

Source : `CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs`

#### Scenario: Liste complète

- **WHEN** on énumère les types d'action reconnus
- **THEN** la liste est exactement : Wait, MoveTo, NavigateTo, Sequence, Parallel, PlaySound, PlayMusic, StopMusic, FadeMusic, FadeScreen, OpenScreen, PlayVideo, ChangeWorld, ShowSprite, HideSprite, PlayVideoSprite, StartVideoSprite, PlayCameraTrack, StartCameraTrack, MoveSprite, TintSprite, Repeat, At, ExitOnInput, Event, PlayClip, FaceEntity, MoveRelative, MoveBy, RestoreTransform, SetVisible, FadeEntity, CameraShot, PlayEffect, WaitSignal, TintGroup, AnimateTransform, CameraShake, StopSound

#### Scenario: Type connu

- **WHEN** un nœud d'action porte `"type": "Wait"`
- **THEN** le chargeur produit une action de type Wait

#### Scenario: Teinte de groupe

- **WHEN** un nœud d'action porte `"type": "TintGroup"`
- **THEN** le chargeur produit une action de type TintGroup, et non une action inconnue

#### Scenario: Animation de transformation

- **WHEN** un nœud d'action porte `"type": "AnimateTransform"`
- **THEN** le chargeur produit une action de type AnimateTransform, et non une action inconnue

#### Scenario: Secousse de caméra

- **WHEN** un nœud d'action porte `"type": "CameraShake"`
- **THEN** le chargeur produit une action de type CameraShake, et non une action inconnue

#### Scenario: Arrêt d'un son

- **WHEN** un nœud d'action porte `"type": "StopSound"`
- **THEN** le chargeur produit une action de type StopSound, et non une action inconnue

## ADDED Requirements

### Requirement: Nom d'un son de cutscene

PlaySound SHALL accepter une clé facultative `name`, écrite seulement si elle est donnée. Elle fait du son un son tenu, qui appartient à sa lecture. Le nom SHALL valoir dans cette lecture seulement, comparé à la casse près. Un son sans `name` SHALL garder son comportement.

Source : `CasaEngine/Framework/Cutscenes/PlaySoundCutsceneActionData.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: Son nommé qui survivrait à sa lecture

- **WHEN** PlaySound porte `name` et `"lifetime": "Game"`
- **THEN** la validation produit une erreur

#### Scenario: Fichier sans nom

- **WHEN** un fichier dont aucun PlaySound n'a de `name` est chargé puis enregistré
- **THEN** ses octets sont inchangés

#### Scenario: Deux lectures

- **WHEN** deux directeurs jouent le même fichier et que l'un atteint son StopSound
- **THEN** seul le son de ce directeur s'arrête

### Requirement: Action StopSound

StopSound (`name` obligatoire, `fade_out_seconds` positif ou nul, défaut 0) SHALL arrêter tous les sons tenus de ce nom dans la même lecture, avec un fondu de cette durée. Elle SHALL ne pas bloquer, et ne rien faire s'il ne reste aucun son de ce nom.

Source : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: Arrêt avec fondu

- **WHEN** un son tenu `charge` boucle et que la séquence atteint un StopSound `charge` de 0,3 seconde
- **THEN** la séquence continue aussitôt, et la voix est rendue après 0,3 seconde de fondu

#### Scenario: Nom inconnu

- **WHEN** StopSound porte un nom qu'aucun PlaySound du fichier ne porte
- **THEN** la validation produit une erreur qui cite ce nom

#### Scenario: Son déjà fini

- **WHEN** StopSound est atteint alors que la voix de ce nom a déjà fini
- **THEN** la séquence continue, sans erreur

### Requirement: Fin d'un son tenu

Un son tenu SHALL s'arrêter quand sa lecture finit, est arrêtée, échoue ou est remplacée, quand l'entité à laquelle il est joué sort du monde, et quand le monde est vidé.

Source : `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs`

#### Scenario: Lecture interrompue

- **WHEN** la lecture est arrêtée pendant que le son tenu boucle, ou pendant le fondu d'un StopSound
- **THEN** la voix s'arrête aussitôt

#### Scenario: Fondu en cours à la fin normale

- **WHEN** la lecture finit normalement pendant le fondu d'un StopSound
- **THEN** le fondu va à son terme

#### Scenario: Entité disparue

- **WHEN** l'entité à laquelle le son est joué sort du monde
- **THEN** la voix s'arrête à la mise à jour ou au pas suivant du directeur

### Requirement: Pause d'un son tenu

Un son tenu SHALL se mettre en pause quand son monde s'endort et, si sa lecture suit l'horloge du monde, quand l'échelle de temps vaut 0. Il SHALL reprendre où il était, seulement quand aucune raison de pause ne le retient, celle du service audio comprise.

Source : `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs`, `CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs`, `CasaEngine/Framework/Audio/AudioService.cs`

#### Scenario: Échelle de temps nulle

- **WHEN** l'échelle de temps passe à 0, puis revient à 1
- **THEN** le son tenu se tait, puis reprend à la position où il était

#### Scenario: Deux raisons de pause

- **WHEN** le service audio met les voix en pause pendant que l'échelle de temps vaut 0, puis que l'échelle revient à 1
- **THEN** le son tenu reste en pause jusqu'à la reprise demandée au service audio

#### Scenario: Horloge pilotée par le jeu

- **WHEN** une lecture suit une horloge que le jeu avance et que l'échelle de temps passe à 0
- **THEN** le son tenu continue, jusqu'à ce que le jeu demande la pause au service audio
