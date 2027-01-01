# Spec Delta

## Purpose

Ce que l'éditeur garantit quand il compile et charge les scripts d'un projet ou d'un plugin.

## ADDED Requirements

### Requirement: Compiler ne fige pas l'éditeur
Pendant une compilation de scripts ou de plugins lancée par Build Scripts ou Play, l'éditeur SHALL rester utilisable et montrer qu'il compile (source : `CasaEngine.Editor/GameEditor.cs`, `RebuildScriptsNow`).

#### Scenario: Modifier le monde pendant la compilation
- **WHEN** l'auteur déplace une entité pendant que les scripts compilent après un clic sur Play
- **THEN** le déplacement est pris en compte, et Play démarre avec l'entité à sa nouvelle place

### Requirement: Play suit la compilation
Play SHALL démarrer de lui-même après une compilation réussie. Il MUST NOT démarrer après un échec, ni si l'auteur a retiré sa demande.

#### Scenario: Erreur de code
- **WHEN** la compilation échoue
- **THEN** Play ne démarre pas, les erreurs sont dans le journal et l'ancien code reste chargé

#### Scenario: Demande retirée
- **WHEN** l'auteur clique de nouveau sur Play pendant la compilation
- **THEN** la compilation se termine, les scripts sont chargés et Play ne démarre pas

#### Scenario: Source modifiée entre-temps
- **WHEN** un fichier source change pendant la compilation demandée par Play
- **THEN** l'éditeur compile de nouveau, une seule fois, avant de démarrer

### Requirement: Un résultat abandonné ne touche à rien
Si le projet est changé ou fermé pendant une compilation, son résultat MUST NOT être chargé ni installé.

#### Scenario: Autre projet ouvert
- **WHEN** l'auteur ouvre un autre projet pendant la compilation
- **THEN** le nouveau projet garde ses propres scripts

### Requirement: La fin d'une compilation est bornée
Après la sortie du compilateur, l'attente de ses derniers messages SHALL avoir une limite.

#### Scenario: Sortie gardée ouverte
- **WHEN** un processus lancé par la compilation garde sa sortie ouverte après la fin de `dotnet`
- **THEN** le résultat est rendu après au plus 5 secondes, avec un avertissement
