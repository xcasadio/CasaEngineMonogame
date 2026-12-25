# Spec Delta

## Purpose

Fixer qui livre les messages différés et selon quelle horloge.

## ADDED Requirements

### Requirement: Messages différés livrés par le monde

Le monde SHALL livrer, à chaque mise à jour, les messages dont le délai est écoulé selon son temps mis à l'échelle. Source : `World.UpdateBody`, `WorldMessageBus.DispatchDueMessages`.

#### Scenario: Délai écoulé

- **WHEN** un message est envoyé avec un délai d'une seconde et que le monde avance d'une seconde
- **THEN** le destinataire le reçoit une seule fois

#### Scenario: Temps arrêté

- **WHEN** le temps du monde n'avance pas
- **THEN** le message attend

#### Scenario: Monde vidé

- **WHEN** un message différé est envoyé après que le monde a été vidé
- **THEN** son délai est compté depuis cet envoi
