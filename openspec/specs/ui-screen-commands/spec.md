# ui-screen-commands Specification

## Purpose

Décrire les commandes déclarées dans un fichier `.uiscreen` (liste `ui_commands`) : les types d'action, leurs paramètres, leur validation au chargement et leur exécution par un écran piloté par les données. Ce document décrit le comportement existant de `DataDrivenScreen` et de `UIScreenAsset`.

## Requirements

### Requirement: Commandes nommées déclarées dans l'enveloppe

Le moteur SHALL lire dans l'enveloppe `.uiscreen` un tableau `ui_commands` dont chaque entrée est un objet portant un `name` et un tableau `actions` ; une commande SHALL avoir un nom non vide et unique dans l'écran, sans quoi le chargement de l'écran échoue.

Source : `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs`, `CasaEngine/Framework/UI/DataDrivenScreen.cs:347`, `docs/engine/data-driven-screens.md`

#### Scenario: Commande sans nom

- **WHEN** une entrée de `ui_commands` n'a pas de `name`
- **THEN** le chargement de l'écran lève une `InvalidOperationException` indiquant que la commande n'a pas de nom

#### Scenario: Commande déclarée deux fois

- **WHEN** deux entrées de `ui_commands` portent le même `name`
- **THEN** le chargement de l'écran échoue avec l'erreur que la commande est déclarée deux fois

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

### Requirement: Action fade_screen

Le moteur SHALL lire pour `fade_screen` les champs `layer`, `blend_mode`, `from`, `to` et `duration_seconds`, tous obligatoires faute de valeur par défaut, `duration_seconds` devant être fini et supérieur ou égal à zéro ; `layer` et `blend_mode` s'écrivent par le nom exact de l'énumération et une valeur inconnue est rapportée comme erreur de format.

Source : `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs:303`, `CasaEngine/Framework/UI/DataDrivenScreen.cs:508`

#### Scenario: Fondu sans durée

- **WHEN** une action `fade_screen` n'a pas de `duration_seconds`
- **THEN** le chargement échoue avec l'erreur que l'action n'a pas de `duration_seconds`

#### Scenario: Durée négative

- **WHEN** `duration_seconds` vaut `-1`
- **THEN** le chargement échoue avec l'erreur que la durée doit être zéro ou plus

### Requirement: Action wait_fade

Le moteur SHALL suspendre le reste de la liste d'actions tant qu'un fondu d'écran est en cours, puis la reprendre aux images suivantes ; l'action ne fait rien lorsqu'aucun fondu ne tourne.

Source : `CasaEngine/Framework/UI/DataDrivenScreen.cs:982`

#### Scenario: Fondu en cours

- **WHEN** une commande lance un `fade_screen` puis un `wait_fade` puis un `play_sound`
- **THEN** le son n'est joué qu'une fois le fondu terminé

### Requirement: Restriction avant un wait_fade

Le moteur SHALL refuser au chargement un `wait_fade` précédé d'une action autre que `play_sound`, `fade_screen` ou `play_animation`, car un écran ouvert, fermé, un monde changé ou un arrêt du jeu ne laisse personne pour reprendre la liste.

Source : `CasaEngine/Framework/UI/DataDrivenScreen.cs:739`

#### Scenario: wait_fade après open_screen

- **WHEN** une commande contient `open_screen` puis `wait_fade`
- **THEN** le chargement échoue avec l'erreur que seuls `play_sound`, `fade_screen` et `play_animation` peuvent précéder un wait

#### Scenario: wait_fade après play_animation

- **WHEN** une commande contient `play_animation`, `fade_screen` puis `wait_fade`
- **THEN** l'écran se charge

### Requirement: Exécution ordonnée sans condition

Le moteur SHALL exécuter les actions d'une commande dans l'ordre déclaré, sans condition, et SHALL, lorsqu'une action lève une exception, arrêter la liste sans la reprendre aux images suivantes.

Source : `CasaEngine/Framework/UI/DataDrivenScreen.cs:960`, `CasaEngine/Framework/UI/MGUI/UIScreenCommandData.cs`

#### Scenario: Ordre

- **WHEN** une commande déclare `play_sound` puis `close_screen`
- **THEN** le son est joué avant la fermeture de l'écran

### Requirement: Type d'action inconnu

Le moteur SHALL conserver tel quel le JSON d'une action de type inconnu pour que l'enregistrement de l'enveloppe ne le perde pas, et SHALL refuser l'écran au chargement avec l'erreur que la commande contient une action de type inconnu.

Source : `CasaEngine/Framework/UI/MGUI/UIScreenCommandData.cs`, `CasaEngine/Framework/UI/DataDrivenScreen.cs:490`

#### Scenario: Type inconnu

- **WHEN** une action porte `"type": "teleport"`
- **THEN** le chargement de l'écran échoue en citant le JSON de l'action

### Requirement: Erreurs de format de l'enveloppe

Le moteur SHALL, lorsque `ui_commands` n'est pas un tableau, qu'une commande ou une action n'est pas un objet, ou que `actions` n'est pas un tableau, enregistrer une erreur de format par emplacement, et l'écran SHALL échouer au chargement en citant ces erreurs.

Source : `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs:148`, `CasaEngine/Framework/UI/DataDrivenScreen.cs:165`

#### Scenario: ui_commands n'est pas un tableau

- **WHEN** `ui_commands` est un objet JSON
- **THEN** l'écran échoue au chargement avec l'erreur que `ui_commands` doit être un tableau

### Requirement: Boutons et vidéos liés à une commande

Le moteur SHALL accepter qu'un bouton ne nomme aucune commande, SHALL refuser un bouton dont `CommandName` ne désigne aucune commande déclarée, et SHALL refuser de même une vidéo dont la commande de fin ou de saut ne désigne aucune commande déclarée.

Source : `CasaEngine/Framework/UI/DataDrivenScreen.cs:604`, `CasaEngine/Framework/UI/DataDrivenScreen.cs:625`

#### Scenario: Bouton vers commande absente

- **WHEN** un bouton nomme la commande `start` et `ui_commands` ne la déclare pas
- **THEN** le chargement de l'écran échoue avec l'erreur que le bouton nomme une commande non déclarée

### Requirement: Commandes d'annulation, de déplacement et d'ouverture

Le moteur SHALL lire les champs d'enveloppe `cancel_command` (lancée sur une annulation que rien n'a consommée, nécessite un projet avec un UIInputMapping), `move_command` (lancée quand le clavier ou la manette déplace le focus) et `on_open_command` (lancée au chargement, avant la première image) ; chacun désigne une entrée de `ui_commands` et une valeur vide ne lance rien.

Source : `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs:52`, `CasaEngine/Framework/UI/DataDrivenScreen.cs:380`

#### Scenario: Nom de commande inconnu

- **WHEN** `cancel_command` nomme une commande que `ui_commands` ne déclare pas
- **THEN** le chargement échoue avec l'erreur que le champ nomme une commande non déclarée

### Requirement: Restriction de la commande d'ouverture

Le moteur SHALL refuser au chargement une `on_open_command` qui contient une action autre que `play_sound`, `fade_screen`, `wait_fade` ou `play_animation`, l'écran n'étant pas encore sur la pile quand elle démarre.

Source : `CasaEngine/Framework/UI/DataDrivenScreen.cs:586`

#### Scenario: Ouverture avec change_world

- **WHEN** `on_open_command` désigne une commande contenant `change_world`
- **THEN** le chargement échoue avec l'erreur que seules `play_sound`, `fade_screen`, `wait_fade` et `play_animation` peuvent s'exécuter à l'ouverture

#### Scenario: Ouverture avec une animation

- **WHEN** `on_open_command` désigne une commande contenant `fade_screen` puis `play_animation`
- **THEN** l'écran se charge, et l'animation démarre avec le fondu, avant la première image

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
