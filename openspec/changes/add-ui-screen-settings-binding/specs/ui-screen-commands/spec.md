## MODIFIED Requirements

### Requirement: Types d'action reconnus

Le moteur SHALL reconnaître treize types d'action, désignés par le champ `type` : `open_screen`, `close_screen`, `change_world`, `play_sound`, `quit`, `fade_screen`, `wait_fade`, `animate`, `wait_animations`, `play_animation`, `save_settings`, `reload_settings` et `reset_setting`.

Source : `CasaEngine/Framework/UI/MGUI/UIScreenCommandData.cs`

#### Scenario: Type reconnu

- **WHEN** une action porte `"type": "quit"`
- **THEN** elle est lue comme l'action Quit

#### Scenario: Lecture d'une animation

- **WHEN** une action porte `"type": "play_animation"`
- **THEN** elle est lue comme l'action PlayAnimation

#### Scenario: Enregistrement des réglages

- **WHEN** une action porte `"type": "save_settings"`
- **THEN** elle est lue comme l'action SaveSettings
