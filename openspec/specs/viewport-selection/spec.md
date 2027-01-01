# viewport-selection Specification

## Purpose

Décrit quels objets sont choisis dans le viewport d'un monde et quels événements peuvent changer cette sélection.

## Requirements

### Requirement: La sélection survit aux autres entités

L'entrée d'une entité, ou la sortie d'une entité qui n'est pas choisie, SHALL laisser intacts la sélection du viewport, le composant tenu par le gizmo et le déplacement en cours.

#### Scenario: Plusieurs objets choisis

- **WHEN** deux objets sont choisis et une troisième entité entre dans le monde
- **THEN** les deux objets restent choisis

#### Scenario: Sous-composant tenu

- **WHEN** le gizmo tient un sous-composant et une autre entité entre
- **THEN** le gizmo tient toujours ce sous-composant

#### Scenario: Déplacement en cours

- **WHEN** l'utilisateur déplace un objet et une autre entité entre
- **THEN** le déplacement continue, et une seule entrée d'historique le garde

### Requirement: Une entité qui sort quitte la sélection

Une entité choisie qui sort du monde SHALL quitter la sélection. Les autres objets choisis MUST rester, sauf si elle était l'objet principal, celui que montre l'Inspector : la sélection est alors vidée.

#### Scenario: Un objet secondaire sort

- **WHEN** `a` puis `b` sont choisis et `b` sort du monde
- **THEN** `a` reste choisi

#### Scenario: L'objet principal sort

- **WHEN** `a` puis `b` sont choisis et `a` sort du monde
- **THEN** plus rien n'est choisi

### Requirement: Une commande ne réduit pas la sélection

Une commande annulable qui ne change pas l'objet principal SHALL garder toute la sélection du viewport.

#### Scenario: Déplacer deux objets

- **WHEN** l'utilisateur déplace deux objets choisis ensemble puis relâche
- **THEN** les deux restent choisis

### Requirement: Le clic vise le monde du moment

Un clic SHALL tester les entités présentes dans le monde au moment du clic, avec leur racine et leur visibilité du moment.

#### Scenario: Entité cachée par le code

- **WHEN** les entités cachées ne sont pas montrées et une entité vient d'être cachée par du code
- **THEN** un clic ne la choisit pas

#### Scenario: Racine remplacée

- **WHEN** la racine d'une entité vient d'être remplacée par du code
- **THEN** un clic choisit la nouvelle racine
