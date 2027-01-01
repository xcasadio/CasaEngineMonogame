## Purpose

Ce que l'éditeur garantit pour les gestes courants.

## ADDED Requirements

### Requirement: Une saisie est une annulation
Changer le nom d'une entité SHALL créer une seule entrée d'historique (source : `EntityDetailsPanel.cs`).

#### Scenario: Nom de dix lettres
- **WHEN** l'auteur tape un nom de dix lettres, valide, puis annule une fois
- **THEN** l'ancien nom revient

### Requirement: L'annulation suit le panneau utilisé
Annuler et rétablir SHALL agir sur l'historique du panneau où l'auteur vient d'appuyer, même si son onglet n'a jamais été activé (source : `GameEditor.cs`).

#### Scenario: Suppression juste après l'ouverture
- **WHEN** l'auteur ouvre un projet, supprime un fichier dans le Content Browser affiché, puis fait Ctrl+Z
- **THEN** le fichier revient

#### Scenario: Retour au monde
- **WHEN** l'auteur appuie ensuite dans la vue ou la Hierarchy
- **THEN** Ctrl+Z agit sur l'historique du monde

### Requirement: Chaque commande de menu agit
Une commande visible du menu principal SHALL avoir un effet propre (source : `GameEditor.cs`).

#### Scenario: About
- **WHEN** l'auteur choisit « About »
- **THEN** une fenêtre montre la version de l'éditeur

### Requirement: La vue du monde est retrouvée
L'éditeur SHALL rouvrir un monde avec le mode et la position de vue enregistrés, même sans disposition de fenêtres enregistrée.

#### Scenario: Mode 2D
- **WHEN** l'auteur ferme un projet en mode 2D, sans disposition enregistrée, puis le rouvre
- **THEN** la vue est en 2D, à la même position

### Requirement: Une carte immobile n'est pas redessinée
Le document d'une carte de tuiles SHALL être redessiné seulement quand son image change (source : `TileMapEditorPanel.cs`).

#### Scenario: Une tuile animée
- **WHEN** une carte contient une tuile animée à quatre images par seconde
- **THEN** le document est redessiné quatre fois par seconde environ, pas à chaque image de l'éditeur

### Requirement: Le journal reste où l'auteur le lit
Le filtre du journal SHALL montrer le niveau choisi et les plus graves, et une nouvelle ligne MUST NOT déplacer une liste que l'auteur a remontée (source : `LogsPanel.cs`).

#### Scenario: Filtre Warning
- **WHEN** l'auteur filtre sur Warning
- **THEN** les erreurs restent visibles
