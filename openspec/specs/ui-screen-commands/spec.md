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

Le moteur SHALL reconnaître sept types d'action, désignés par le champ `type` : `open_screen`, `close_screen`, `change_world`, `play_sound`, `quit`, `fade_screen` et `wait_fade`.

Source : `CasaEngine/Framework/UI/MGUI/UIScreenCommandData.cs`

#### Scenario: Type reconnu

- **WHEN** une action porte `"type": "quit"`
- **THEN** elle est lue comme l'action Quit

### Requirement: Action avec cible

Le moteur SHALL exiger un champ `target` non vide pour `open_screen` (nom ou id d'un écran existant), `change_world` (fichier d'un monde du catalogue) et `play_sound` (asset son), et SHALL refuser un `target` pour `close_screen`, `quit`, `wait_fade` et `fade_screen` ; la vérification se fait au chargement de l'écran.

Source : `CasaEngine/Framework/UI/DataDrivenScreen.cs:445`

#### Scenario: Écran cible inexistant

- **WHEN** une action `open_screen` désigne un écran absent du catalogue
- **THEN** le chargement échoue avec l'erreur que la commande ouvre un écran qui n'existe pas

#### Scenario: Cible donnée à quit

- **WHEN** une action `quit` porte un `target`
- **THEN** le chargement échoue avec l'erreur que `quit` ne prend aucune cible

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

Le moteur SHALL refuser au chargement un `wait_fade` précédé d'une action autre que `play_sound` ou `fade_screen`, car un écran ouvert, fermé, un monde changé ou un arrêt du jeu ne laisse personne pour reprendre la liste.

Source : `CasaEngine/Framework/UI/DataDrivenScreen.cs:533`

#### Scenario: wait_fade après open_screen

- **WHEN** une commande contient `open_screen` puis `wait_fade`
- **THEN** le chargement échoue avec l'erreur que seuls `play_sound` et `fade_screen` peuvent précéder un wait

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

Le moteur SHALL refuser au chargement une `on_open_command` qui contient une action autre que `play_sound`, `fade_screen` ou `wait_fade`, l'écran n'étant pas encore sur la pile quand elle démarre.

Source : `CasaEngine/Framework/UI/DataDrivenScreen.cs:390`

#### Scenario: Ouverture avec change_world

- **WHEN** `on_open_command` désigne une commande contenant `change_world`
- **THEN** le chargement échoue avec l'erreur que seules `play_sound`, `fade_screen` et `wait_fade` peuvent s'exécuter à l'ouverture
