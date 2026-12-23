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

### Requirement: Restriction avant un wait_fade

Le moteur SHALL refuser au chargement un `wait_fade` précédé d'une action autre que `play_sound`, `fade_screen`, `animate`, `play_animation` ou `reset_setting`, ou qu'une autre attente, car un écran ouvert, fermé, un monde changé ou un arrêt du jeu ne laisse personne pour reprendre la liste.

Source : `CasaEngine/Framework/UI/DataDrivenScreen.cs:739`

#### Scenario: wait_fade après open_screen

- **WHEN** une commande contient `open_screen` puis `wait_fade`
- **THEN** le chargement échoue avec l'erreur que seuls `play_sound`, `fade_screen`, `animate`, `play_animation` et `reset_setting` peuvent précéder un wait

#### Scenario: wait_fade après play_animation

- **WHEN** une commande contient `play_animation`, `fade_screen` puis `wait_fade`
- **THEN** l'écran se charge

#### Scenario: wait_fade après reset_setting

- **WHEN** une commande contient `reset_setting` puis `wait_fade`
- **THEN** l'écran se charge

## ADDED Requirements

### Requirement: Cible des actions de réglages

Le moteur SHALL exiger pour `reset_setting` un `target` qui nomme un réglage déclaré, et SHALL refuser un `target` pour `save_settings` et `reload_settings`, au chargement de l'écran.

#### Scenario: Réglage cible inexistant

- **WHEN** une action `reset_setting` désigne un réglage que le projet ne déclare pas
- **THEN** le chargement échoue avec l'erreur que la commande remet au défaut un réglage non déclaré

#### Scenario: Cible donnée à save_settings

- **WHEN** une action `save_settings` porte un `target`
- **THEN** le chargement échoue avec l'erreur que `save_settings` ne prend aucune cible
