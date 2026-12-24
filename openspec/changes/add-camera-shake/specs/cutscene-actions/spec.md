## MODIFIED Requirements

### Requirement: Jeu d'actions reconnues

Le moteur SHALL reconnaître exactement 39 types d'action, identifiés par la chaîne du champ JSON `type`. WaitFrames et FadeScreenFrames, comptés en images, sont retirés (ADR-0392).

Source : `CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs`

#### Scenario: Liste complète

- **WHEN** on énumère les types d'action reconnus
- **THEN** la liste est exactement : Wait, MoveTo, NavigateTo, Sequence, Parallel, PlaySound, PlayMusic, StopMusic, FadeMusic, FadeScreen, OpenScreen, PlayVideo, ChangeWorld, ShowSprite, HideSprite, PlayVideoSprite, StartVideoSprite, PlayCameraTrack, StartCameraTrack, MoveSprite, TintSprite, Repeat, At, ExitOnInput, Event, PlayClip, FaceEntity, MoveRelative, MoveBy, RestoreTransform, SetVisible, FadeEntity, CameraShot, PlayEffect, WaitSignal, StopSound, TintGroup, AnimateTransform, CameraShake

#### Scenario: Type connu

- **WHEN** un nœud d'action porte `"type": "Wait"`
- **THEN** le chargeur produit une action de type Wait

#### Scenario: Arrêt d'un son

- **WHEN** un nœud d'action porte `"type": "StopSound"`
- **THEN** le chargeur produit une action de type StopSound, et non une action inconnue

#### Scenario: Teinte de groupe

- **WHEN** un nœud d'action porte `"type": "TintGroup"`
- **THEN** le chargeur produit une action de type TintGroup, et non une action inconnue

#### Scenario: Animation de transformation

- **WHEN** un nœud d'action porte `"type": "AnimateTransform"`
- **THEN** le chargeur produit une action de type AnimateTransform, et non une action inconnue

#### Scenario: Secousse de caméra

- **WHEN** un nœud d'action porte `"type": "CameraShake"`
- **THEN** le chargeur produit une action de type CameraShake, et non une action inconnue
