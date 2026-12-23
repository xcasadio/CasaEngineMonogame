## Purpose

Permettre à chaque joueur de choisir les boutons de sa manette et de les retrouver, sans changer les assets du projet ni les touches des menus.

## ADDED Requirements

### Requirement: Touches de jeu par joueur

Quand le projet nomme une mise en correspondance de jeu, le moteur SHALL en donner une copie à chaque joueur, lue sur la manette de ce joueur. Sans elle, la lecture des actions SHALL rester celle d'avant ce changement.

#### Scenario: Même action, deux joueurs

- **WHEN** la manette 2 presse le bouton de l'action `Attack`
- **THEN** `Attack` est pressée pour le joueur 2 et pas pour le joueur 1

#### Scenario: Projet sans mise en correspondance de jeu

- **WHEN** le projet ne nomme pas de mise en correspondance de jeu et que du code ajoute l'action `Jump`
- **THEN** les joueurs lisent `Jump` comme avant

### Requirement: Déclaration des touches réglables

Un réglage de type `input_bindings` SHALL nommer un joueur, de 1 à 4, et les actions réglables. Chaque action SHALL avoir un seul bouton de manette parmi ses deux premières entrées, différent de celui des autres. Une déclaration invalide SHALL arrêter le démarrage avec un message qui nomme le réglage et l'action.

#### Scenario: Deux actions sur le même bouton

- **WHEN** deux actions réglables ont le même bouton par défaut
- **THEN** le démarrage échoue avec un message qui nomme les deux actions

### Requirement: Échange de deux boutons

Le moteur SHALL échanger les boutons de deux actions réglables d'un joueur, avec effet immédiat. Les autres actions, les autres joueurs et l'asset ne SHALL pas changer.

#### Scenario: Échange

- **WHEN** `Attack` est sur A, `Guard` sur B, et que le joueur 1 les échange
- **THEN** pour le joueur 1, A lance `Guard` et B lance `Attack`, et rien ne change pour le joueur 2

#### Scenario: Bouton encore tenu

- **WHEN** l'échange a lieu pendant que le bouton A est tenu
- **THEN** `Guard` n'est pressée qu'après un nouvel appui sur A

### Requirement: Retour aux défauts

Remettre ce réglage à son défaut SHALL rendre au joueur les boutons de l'asset.

#### Scenario: Un seul joueur

- **WHEN** les joueurs 1 et 2 ont changé leurs boutons et que le réglage du joueur 1 est remis au défaut
- **THEN** le joueur 1 a les boutons de l'asset et le joueur 2 garde les siens

### Requirement: Touches enregistrées

Les boutons choisis SHALL être enregistrés et rechargés avec les autres réglages du joueur. Un choix qui n'est pas une permutation des boutons par défaut SHALL être refusé, comme toute valeur non permise.

#### Scenario: Relance du jeu

- **WHEN** le joueur échange deux boutons, enregistre, puis relance le jeu
- **THEN** l'échange est actif dès le premier monde

#### Scenario: Doublon écrit à la main

- **WHEN** le fichier donne le même bouton à deux actions
- **THEN** le résultat du chargement est « invalide » et aucun réglage du fichier n'est appliqué

#### Scenario: Défauts changés par une nouvelle version

- **WHEN** le fichier a été écrit avec d'autres boutons par défaut et que le choix n'est plus une permutation
- **THEN** ce réglage prend ses nouveaux défauts, les autres réglages du fichier sont appliqués, et le journal le dit

### Requirement: Écran de réglage en données

Un écran SHALL pouvoir lier des lignes aux boutons d'un réglage `input_bindings`, et chaque ligne SHALL montrer l'image de l'action que porte son bouton. Valider SHALL prendre une ligne ; valider sur une autre SHALL échanger leurs actions.

#### Scenario: Images après un échange

- **WHEN** la ligne A montre `Attack`, la ligne B montre `Guard`, et le joueur les échange
- **THEN** la ligne A montre `Guard` et la ligne B montre `Attack`

#### Scenario: Ligne prise

- **WHEN** le joueur valide sur une ligne
- **THEN** son marqueur « prise » est visible, le focus passe à la ligne suivante, et la navigation saute la ligne prise

#### Scenario: Abandon

- **WHEN** une ligne est prise et le joueur annule
- **THEN** la ligne est relâchée et reprend le focus, aucune action n'a changé, et l'écran reste ouvert

#### Scenario: Remise au défaut pendant une prise

- **WHEN** une ligne est prise et le joueur valide une commande `reset_setting` de l'écran qui vise le réglage des lignes
- **THEN** la ligne est relâchée sans échange, son marqueur « prise » est caché, les lignes montrent les boutons de l'asset, et le focus ne bouge pas

#### Scenario: Remise au défaut d'un autre réglage

- **WHEN** une ligne est prise et le joueur valide une commande `reset_setting` qui vise un autre réglage
- **THEN** la ligne reste prise

#### Scenario: Remise au défaut pendant un échange animé

- **WHEN** le joueur valide une commande `reset_setting` pendant que les animations d'un échange jouent
- **THEN** la commande est ignorée, comme toute entrée, et l'échange se termine

#### Scenario: Remise au défaut à l'image où l'échange commence

- **WHEN** une commande `reset_setting` sur le réglage des lignes est validée à l'image même où l'échange commence
- **THEN** les boutons de l'asset sont rendus tout de suite, les animations vont à leur terme, et les lignes montrent alors les boutons de l'asset

#### Scenario: Échange animé

- **WHEN** les lignes déclarent des animations de départ et d'arrivée
- **THEN** les images changent entre les deux animations, et aucune entrée n'est lue avant la fin

### Requirement: Menus toujours utilisables

Un changement de touches de jeu ne SHALL jamais changer les touches de l'interface.

#### Scenario: Même fichier pour le jeu et l'interface

- **WHEN** le même `.buttonsMapping` sert au jeu et à l'interface, et que le joueur échange deux boutons
- **THEN** les actions de l'interface restent sur leurs boutons d'origine
