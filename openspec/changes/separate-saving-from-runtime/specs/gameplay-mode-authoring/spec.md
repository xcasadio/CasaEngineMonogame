# Spec Delta

## Purpose

Permettre de créer et de régler un mode de jeu dans l'éditeur, sans écrire son fichier à la main.

## ADDED Requirements

### Requirement: Un mode de jeu s'enregistre depuis l'éditeur

L'éditeur SHALL enregistrer un mode de jeu dans un fichier que le runtime charge sans perte. Le format existant ne change pas. Source : `CasaEngine/Framework/Gameplay/GameplayModeAsset.cs`.

#### Scenario: Aller-retour

- **WHEN** un mode de jeu est enregistré puis chargé par le runtime
- **THEN** son identifiant, son nom et sa classe sont les mêmes

### Requirement: Un mode de jeu se crée dans l'éditeur

L'éditeur SHALL permettre de créer un mode de jeu dans un dossier du projet, puis de le choisir dans un monde.

#### Scenario: Création

- **WHEN** l'auteur crée un mode de jeu dans un dossier
- **THEN** son fichier et son entrée de catalogue existent, et l'inspecteur du monde le propose

#### Scenario: Échec de la création

- **WHEN** le fichier ne peut pas être écrit
- **THEN** une erreur est affichée et le catalogue ne contient pas d'entrée sans fichier
