# Spec Delta

## Purpose

Fixer le code de sortie de l'éditeur lancé en automatisation et l'état des fichiers après ses parcours.

## ADDED Requirements

### Requirement: Échec dans le code de sortie

L'éditeur lancé en automatisation SHALL sortir avec le code 1 dès qu'une étape demandée n'a pas été faite, avec le code 2 quand le délai expire sans étape manquante connue, et 0 sinon. Au délai, une fois le monde chargé, le journal SHALL nommer chaque étape demandée et non faite. Source : `EditorAutomationOutcome`, `GameEditor`.

#### Scenario: Enregistrement refusé

- **WHEN** l'enregistrement du projet demandé échoue
- **THEN** le code de sortie est 1

#### Scenario: Panneau inconnu

- **WHEN** une étape vise un panneau qui n'existe pas
- **THEN** le code de sortie est 1

#### Scenario: Délai avec une étape non faite

- **WHEN** le délai expire alors qu'une étape demandée attend encore (entité introuvable, matériau absent)
- **THEN** le journal nomme l'étape et le code de sortie est 1

#### Scenario: Délai sans étape manquante connue

- **WHEN** le délai expire et aucune étape demandée n'est connue comme non faite
- **THEN** le code de sortie est 2

#### Scenario: Option incompatible avec le play smoke

- **WHEN** `--play-smoke` est donné avec une étape qu'il ne peut pas faire
- **THEN** le journal nomme l'option et le code de sortie est 1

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
