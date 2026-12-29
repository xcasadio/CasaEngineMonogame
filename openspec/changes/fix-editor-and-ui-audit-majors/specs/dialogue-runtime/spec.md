# Spec Delta

## Purpose

Rendre visibles les erreurs du lecteur de dialogues Yarn.

## ADDED Requirements

### Requirement: Choix Yarn non pris en charge

Le lecteur Yarn SHALL journaliser une erreur puis arrêter le dialogue quand celui-ci propose des choix, qu'il ne sait pas afficher. Source : `YarnDialogueRunner.OnOptions`.

#### Scenario: Dialogue avec un choix

- **WHEN** un dialogue atteint une ligne `->`
- **THEN** une erreur est écrite dans le journal, le dialogue se termine et aucune exception n'est levée

### Requirement: Avertissements du lecteur Yarn

Le lecteur Yarn SHALL avertir dans le journal du moteur pour un balisage de ligne illisible et pour une commande sans gestionnaire. Source : `YarnLineTextParser`, `YarnDialogueRunner.OnCommand`.

#### Scenario: Balisage mal fermé

- **WHEN** une ligne contient un balisage mal fermé
- **THEN** la ligne s'affiche et un avertissement donne son texte
