## MODIFIED Requirements

### Requirement: Types d'action reconnus

Le moteur SHALL reconnaître huit types d'action, désignés par le champ `type` : `open_screen`, `close_screen`, `change_world`, `play_sound`, `quit`, `fade_screen`, `wait_fade` et `play_animation`.

Source : `CasaEngine/Framework/UI/MGUI/UIScreenCommandData.cs`

#### Scenario: Type reconnu

- **WHEN** une action porte `"type": "quit"`
- **THEN** elle est lue comme l'action Quit

#### Scenario: Lecture d'une animation

- **WHEN** une action porte `"type": "play_animation"`
- **THEN** elle est lue comme l'action PlayAnimation

### Requirement: Action avec cible

Le moteur SHALL exiger un champ `target` non vide pour `open_screen` (nom ou id d'un écran existant), `change_world` (fichier d'un monde du catalogue), `play_sound` (asset son) et `play_animation` (nom d'une animation déclarée dans `ui_animations`), et SHALL refuser un `target` pour `close_screen`, `quit`, `wait_fade` et `fade_screen` ; la vérification se fait au chargement de l'écran.

Source : `CasaEngine/Framework/UI/DataDrivenScreen.cs:642`

#### Scenario: Écran cible inexistant

- **WHEN** une action `open_screen` désigne un écran absent du catalogue
- **THEN** le chargement échoue avec l'erreur que la commande ouvre un écran qui n'existe pas

#### Scenario: Cible donnée à quit

- **WHEN** une action `quit` porte un `target`
- **THEN** le chargement échoue avec l'erreur que `quit` ne prend aucune cible

#### Scenario: Animation cible inexistante

- **WHEN** une action `play_animation` désigne `intro` et `ui_animations` ne déclare aucune animation de ce nom
- **THEN** le chargement échoue avec l'erreur que la commande joue une animation non déclarée

### Requirement: Restriction avant un wait_fade

Le moteur SHALL refuser au chargement un `wait_fade` précédé d'une action autre que `play_sound`, `fade_screen` ou `play_animation`, car un écran ouvert, fermé, un monde changé ou un arrêt du jeu ne laisse personne pour reprendre la liste.

Source : `CasaEngine/Framework/UI/DataDrivenScreen.cs:739`

#### Scenario: wait_fade après open_screen

- **WHEN** une commande contient `open_screen` puis `wait_fade`
- **THEN** le chargement échoue avec l'erreur que seuls `play_sound`, `fade_screen` et `play_animation` peuvent précéder un wait

#### Scenario: wait_fade après play_animation

- **WHEN** une commande contient `play_animation`, `fade_screen` puis `wait_fade`
- **THEN** l'écran se charge

### Requirement: Restriction de la commande d'ouverture

Le moteur SHALL refuser au chargement une `on_open_command` qui contient une action autre que `play_sound`, `fade_screen`, `wait_fade` ou `play_animation`, l'écran n'étant pas encore sur la pile quand elle démarre.

Source : `CasaEngine/Framework/UI/DataDrivenScreen.cs:586`

#### Scenario: Ouverture avec change_world

- **WHEN** `on_open_command` désigne une commande contenant `change_world`
- **THEN** le chargement échoue avec l'erreur que seules `play_sound`, `fade_screen`, `wait_fade` et `play_animation` peuvent s'exécuter à l'ouverture

#### Scenario: Ouverture avec une animation

- **WHEN** `on_open_command` désigne une commande contenant `fade_screen` puis `play_animation`
- **THEN** l'écran se charge, et l'animation démarre avec le fondu, avant la première image

## ADDED Requirements

### Requirement: Action play_animation

Le moteur SHALL, pour une action `play_animation`, démarrer l'animation déclarée que nomme `target`, puis passer tout de suite à l'action suivante de la liste, sans attendre la fin de l'animation.

#### Scenario: La liste n'attend pas

- **WHEN** une commande déclare `play_animation` (animation de 2 s) puis `play_sound`
- **THEN** le son est joué dans la même image que le démarrage de l'animation

### Requirement: Commandes liées à une entrée

Le moteur SHALL lire un tableau optionnel `input_commands` dont chaque entrée relie un `input` (nom d'une entrée du mapping UI du projet) à une `command` déclarée. Le chargement SHALL échouer si le projet n'a pas de UIInputMapping, si l'entrée n'existe pas dans ce mapping, si elle porte le nom d'une action de navigation de l'interface, ou si la commande n'est pas déclarée.

#### Scenario: Projet sans mapping UI

- **WHEN** un écran déclare `input_commands` dans un projet qui n'a pas de UIInputMapping
- **THEN** le chargement échoue avec l'erreur que `input_commands` demande un projet avec un UIInputMapping

#### Scenario: Entrée inconnue

- **WHEN** une entrée de `input_commands` nomme l'entrée `start` et le mapping UI ne la déclare pas
- **THEN** le chargement échoue avec l'erreur que l'entrée n'existe pas dans le mapping UI

#### Scenario: Entrée de navigation

- **WHEN** une entrée de `input_commands` nomme l'entrée `Submit`
- **THEN** le chargement échoue avec l'erreur que les actions de navigation de l'interface ne peuvent pas lancer une commande d'entrée

### Requirement: Lancement d'une commande d'entrée

Le moteur SHALL lancer la commande d'une entrée de `input_commands` à l'appui de l'entrée, jamais pendant qu'elle reste enfoncée ni en répétition, selon les mêmes règles qu'un clic sur un bouton : rien n'est lancé si une autre commande tourne ou si l'écran n'est pas en haut de sa pile.

#### Scenario: Appui

- **WHEN** l'entrée `start` est reliée à la commande `exit` et le joueur appuie sur le bouton que le mapping UI lui associe
- **THEN** la commande `exit` est lancée une fois

#### Scenario: Écran sous un autre

- **WHEN** un autre écran est ouvert au-dessus et le joueur appuie sur l'entrée
- **THEN** la commande n'est pas lancée

#### Scenario: Deux entrées sur la même entrée

- **WHEN** deux entrées de `input_commands` nomment l'entrée `start`, la première avec la commande `exit`, la seconde avec `ping`, et le joueur appuie sur le bouton
- **THEN** seule la commande `exit`, déclarée la première, est lancée

#### Scenario: Bouton enfoncé à l'ouverture

- **WHEN** le bouton de l'entrée est déjà enfoncé au chargement de l'écran
- **THEN** rien n'est lancé tant qu'il n'a pas été relâché puis appuyé de nouveau
