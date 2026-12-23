# Spec Delta

## Purpose

Faire suivre à des composants et à des entités un os d'un modèle à squelette animé, dans la pose courante, sans recopie de la position par le code de jeu.

## ADDED Requirements

### Requirement: Composant d'attache à un os

Le moteur SHALL fournir un composant de scène, placé sous un composant de modèle à squelette, qui nomme un os ; sa matrice du monde SHALL être la transformation de cet os dans la pose courante du modèle, placée par la matrice du monde du modèle, puis sa propre transformation locale.

#### Scenario: Os animé

- **WHEN** le clip joué déplace l'os nommé
- **THEN** la position du monde du composant d'attache suit l'os à chaque image, comme la voix d'une cinématique placée sur cet os

#### Scenario: Décalage local

- **WHEN** le composant d'attache a une translation locale non nulle
- **THEN** elle s'applique dans le repère de l'os

### Requirement: Ce qui est sous l'attache la suit

Un composant de scène enfant d'un composant d'attache SHALL suivre l'os par sa matrice du monde, comme sous tout autre parent.

#### Scenario: Sprite sous l'attache

- **WHEN** un composant de sprite est enfant d'un composant d'attache
- **THEN** il est dessiné à la position de l'os

### Requirement: Canaux suivis

Le composant d'attache SHALL toujours suivre la position de l'os, et SHALL suivre sa rotation et son échelle selon deux réglages, vrais par défaut ; un canal non suivi garde celui du modèle.

#### Scenario: Position seule

- **WHEN** rotation et échelle ne sont pas suivies et que l'os tourne
- **THEN** la position du composant suit l'os et son orientation reste celle du modèle

### Requirement: Entité enfant attachée

Une entité enfant SHALL pouvoir nommer un composant d'attache de son entité parente ; sa racine SHALL alors être placée par ce composant au lieu de la racine de l'entité parente. Sans nom, le placement reste celui d'avant ce changement.

Source : `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:33-91`

#### Scenario: Entité suiveuse

- **WHEN** une entité enfant nomme l'attache de la main de son parent
- **THEN** elle suit la main quand le clip la déplace

#### Scenario: Nom inconnu

- **WHEN** l'entité parente n'a pas de composant d'attache de ce nom
- **THEN** l'initialisation de l'entité échoue avec une erreur qui nomme l'entité et l'attache

### Requirement: Os inconnu

Le moteur SHALL signaler une erreur qui nomme l'entité, le composant et l'os quand l'os nommé n'existe pas dans le squelette du modèle.

#### Scenario: Faute de frappe

- **WHEN** le composant d'attache nomme un os absent du squelette
- **THEN** une erreur nomme l'entité, le composant et l'os

### Requirement: Modèle sans pose

Tant que le modèle n'a pas de pose animée, le composant d'attache SHALL suivre la matrice du monde du modèle sans transformation d'os, et SHALL le signaler par un seul avertissement.

#### Scenario: Modèle non animé

- **WHEN** le modèle n'a aucun clip et donc aucune pose
- **THEN** le composant d'attache est placé par le modèle seul et un avertissement unique est écrit

### Requirement: Lecture sans allocation

Le calcul de la matrice du monde d'un composant d'attache SHALL ne rien allouer.

#### Scenario: Lecture par image

- **WHEN** la matrice du monde est lue à chaque image
- **THEN** aucune allocation n'est mesurée
