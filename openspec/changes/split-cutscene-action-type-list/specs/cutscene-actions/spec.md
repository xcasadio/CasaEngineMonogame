## MODIFIED Requirements

### Requirement: Jeu d'actions reconnues

Le moteur SHALL reconnaître les types d'action du scénario « Liste complète » et ceux qu'une autre exigence de cette spécification ajoute, identifiés par la chaîne du champ JSON `type`, et aucun autre : un type inconnu SHALL être chargé comme une action inconnue, que la validation refuse.

Source : `CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs`, `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: Type connu

- **WHEN** un nœud d'action porte `"type": "Wait"`
- **THEN** le chargeur produit une action de type Wait

#### Scenario: Liste complète

- **WHEN** un nœud d'action porte l'un des types Wait, MoveTo, NavigateTo, Sequence, Parallel, PlaySound, PlayMusic, StopMusic, FadeMusic, FadeScreen, OpenScreen, PlayVideo, ChangeWorld, ShowSprite, HideSprite, PlayVideoSprite, StartVideoSprite, PlayCameraTrack, StartCameraTrack, MoveSprite, TintSprite, Repeat, At, ExitOnInput, Event, PlayClip, FaceEntity, MoveRelative, MoveBy, RestoreTransform, WaitSignal, StopSound, TintGroup
- **THEN** le chargeur produit une action de ce type, et non une action inconnue

#### Scenario: Arrêt d'un son

- **WHEN** un nœud d'action porte `"type": "StopSound"`
- **THEN** le chargeur produit une action de type StopSound, et non une action inconnue

#### Scenario: Teinte de groupe

- **WHEN** un nœud d'action porte `"type": "TintGroup"`
- **THEN** le chargeur produit une action de type TintGroup, et non une action inconnue

#### Scenario: Type inconnu

- **WHEN** un nœud d'action porte `"type": "Fly"`, qu'aucune exigence ne reconnaît
- **THEN** le chargeur produit une action inconnue, et la validation produit l'erreur `Unknown cutscene action type: Fly.`
