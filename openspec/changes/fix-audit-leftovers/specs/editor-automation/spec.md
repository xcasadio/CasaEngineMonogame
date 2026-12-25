# Spec Delta

## Purpose

Fixer le code de sortie de l'éditeur lancé en automatisation et l'état des fichiers après ses parcours.

## ADDED Requirements

### Requirement: Échec dans le code de sortie

L'éditeur lancé en automatisation SHALL sortir avec le code 1 dès qu'une étape demandée n'a pas été faite, et 0 sinon. Source : `EditorAutomationOutcome`, `GameEditor`.

#### Scenario: Enregistrement refusé

- **WHEN** l'enregistrement du projet demandé échoue
- **THEN** le code de sortie est 1

#### Scenario: Panneau inconnu

- **WHEN** une étape vise un panneau qui n'existe pas
- **THEN** le code de sortie est 1

#### Scenario: Parcours normal

- **WHEN** toutes les étapes demandées sont faites
- **THEN** le code de sortie est 0

### Requirement: Échec gardé malgré un long journal

Un échec d'automatisation SHALL être gardé quel que soit le nombre de lignes de journal écrites ensuite. Source : `EditorDiagnosticsBuffer`.

#### Scenario: Plus de 256 lignes après l'échec

- **WHEN** une étape échoue puis 300 lignes sont écrites
- **THEN** le code de sortie est 1

### Requirement: Fichier d'un son rendu

Le parcours d'annulation des documents SHALL rendre le fichier d'un son à l'octet près. Source : `GameEditor.DocumentUndoSmoke.cs`.

#### Scenario: Parcours sur un son

- **WHEN** `--document-undo-smoke` est lancé sur un projet qui contient un son
- **THEN** le fichier du son est identique avant et après
