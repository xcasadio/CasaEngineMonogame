## Purpose

Ce qu'un monde et une entité enregistrent, ce qu'ils relisent, et ce qu'ils remettent à zéro quand ils sont vidés ou relancés.

## ADDED Requirements

### Requirement: L'état désactivé est enregistré
Une entité désactivée SHALL l'être encore après l'enregistrement et la relecture, qu'elle soit écrite dans le monde ou placée depuis un asset ; un fichier sans cette information MUST donner une entité activée (source : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` ; décision de l'auteur du 2026-12-31).

#### Scenario: Aller et retour
- **WHEN** un monde avec une entité désactivée est enregistré puis relu
- **THEN** l'entité est désactivée, et les autres entités ont un fichier inchangé

#### Scenario: Entité placée depuis un asset
- **WHEN** une instance d'un asset est désactivée et que le monde est enregistré
- **THEN** l'enregistrement réussit et l'instance seule est désactivée à la relecture

### Requirement: L'éditeur active et désactive une entité
Entity Details SHALL montrer une case « Enabled » qui active ou désactive l'entité choisie, avec annulation (décision de l'auteur du 2026-12-31).

#### Scenario: Décocher puis annuler
- **WHEN** l'auteur décoche « Enabled » puis fait Ctrl+Z
- **THEN** l'entité est désactivée, puis de nouveau activée

### Requirement: Un réglage saisi n'est pas remplacé
Enregistrer un monde MUST garder la masse saisie d'un corps statique et la taille de vue d'une caméra.

#### Scenario: Corps rendu statique
- **WHEN** un corps de masse 5 devient statique, que le monde est enregistré, relu, et que le corps redevient dynamique
- **THEN** sa masse est 5

#### Scenario: Caméra 320x180
- **WHEN** un monde dont la caméra est en 320x180 est ouvert et enregistré dans une fenêtre 1600x900
- **THEN** le fichier garde 320x180

### Requirement: Un monde relu ne garde rien du précédent
Un monde vidé ou relu MUST ne garder ni mode de jeu, ni joueur de départ, ni contrôleur du contenu précédent ; le pas fixe de déplacement, lui, SHALL garder sa valeur quand le fichier ne l'écrit pas (ADR-0268) (source : `CasaEngine/Framework/Scene/World/World.cs`).

#### Scenario: Second fichier sans mode de jeu
- **WHEN** un monde est relu depuis un fichier sans mode de jeu
- **THEN** il n'a ni mode de jeu ni joueur de départ

#### Scenario: Pas de déplacement
- **WHEN** un monde est relu depuis un fichier sans pas fixe
- **THEN** il garde le pas qu'il avait

#### Scenario: Contrôleurs
- **WHEN** un monde est vidé
- **THEN** il n'a plus de contrôleur de joueur

### Requirement: Un mode de jeu relancé repart de zéro
Relancer un mode SHALL remettre ses objectifs à leur état initial, et l'annuler SHALL retirer ses abonnements.

#### Scenario: Objectif déjà rempli
- **WHEN** un objectif est rempli et que le mode est relancé
- **THEN** la partie n'est pas gagnée tant qu'il n'est pas rempli de nouveau

### Requirement: Les politiques suivent les composants enfants
Ajouter ou retirer un composant sous un autre pendant le jeu SHALL recalculer les politiques par défaut de l'entité.

#### Scenario: Modèle animé ajouté
- **WHEN** un modèle animé est ajouté sous une racine fixe après la première mise à jour
- **THEN** l'entité est mise à jour comme une entité animée
