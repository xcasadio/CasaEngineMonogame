# Spec Delta

## Purpose

Fixer la lecture des options de lancement et l'emplacement des projets récents.

## ADDED Requirements

### Requirement: Option de lancement illisible

L'éditeur SHALL avertir pour toute option inconnue et toute valeur absente ou illisible, et SHALL sortir avec le code 1 seulement si une automatisation est demandée. Source : `EditorAutomationOptions.Parse`.

#### Scenario: Faute de frappe en automatisation

- **WHEN** l'éditeur est lancé avec une automatisation et une option inconnue
- **THEN** le journal nomme l'option et le code de sortie est 1

#### Scenario: Faute de frappe en usage normal

- **WHEN** l'éditeur est lancé sans automatisation avec une option inconnue
- **THEN** le journal nomme l'option et l'éditeur s'ouvre

### Requirement: Projets récents de l'utilisateur

L'éditeur SHALL garder les projets récents dans le dossier des préférences de l'utilisateur, quel que soit le dossier de lancement, et SHALL reprendre l'ancien fichier du dossier courant s'il est seul présent. Source : `ProjectLauncherWindow`.

#### Scenario: Lancement depuis un autre dossier

- **WHEN** l'éditeur est lancé depuis un autre dossier
- **THEN** la liste des projets récents est la même
