# Spec Delta

## Purpose

Décrire la création d'un projet depuis le lanceur de l'éditeur : les fichiers qu'elle écrit et les dossiers qu'elle refuse.

## ADDED Requirements

### Requirement: Refus d'un dossier déjà occupé par un projet

L'éditeur SHALL refuser, avec un message, de créer un projet dans un dossier qui en contient déjà un, sans modifier aucun fichier de ce dossier ni fermer le projet ouvert.

Source : `CasaEngine.EditorServices/EditorProjectAuthoringService.cs` (`CreateProject`)

#### Scenario: Dossier qui contient un projet

- **WHEN** l'utilisateur crée un projet dans un dossier qui contient `AssetInfos.json`, `DefaultWorld.world` ou le fichier de projet du même nom
- **THEN** l'éditeur refuse avec un message et aucun fichier du dossier ne change

#### Scenario: Projet d'un autre nom

- **WHEN** le dossier ne contient ni `AssetInfos.json`, ni `DefaultWorld.world`, ni fichier de projet du même nom
- **THEN** la création est acceptée

#### Scenario: Dossier vide

- **WHEN** l'utilisateur crée un projet dans un dossier vide
- **THEN** le projet est créé et s'ouvre
