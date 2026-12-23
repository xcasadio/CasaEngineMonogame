# Spec Delta

## Purpose

Décrire les opérations de fichiers annulables du navigateur de contenu de l'éditeur : ici, la restauration des éléments mis à la corbeille du projet.

## ADDED Requirements

### Requirement: Restauration sans écrasement

L'éditeur SHALL contrôler toutes les destinations avant de restaurer des éléments de la corbeille. Si l'une existe, il SHALL ne rien restaurer, afficher un message qui la nomme, et garder les éléments dans la corbeille.

#### Scenario: Fichier recréé entre-temps

- **WHEN** l'utilisateur supprime un fichier, en crée un autre au même endroit, puis annule la suppression
- **THEN** l'éditeur refuse avec un message, et le nouveau fichier et l'ancien sont intacts

#### Scenario: Une destination occupée parmi plusieurs

- **WHEN** l'annulation vise deux éléments dont un seul a sa destination occupée
- **THEN** aucun des deux n'est restauré

### Requirement: Rétablir après une restauration refusée

L'éditeur SHALL ne toucher à aucun fichier quand l'utilisateur rétablit une suppression dont l'annulation a été refusée, et SHALL permettre une nouvelle annulation.

#### Scenario: Ctrl+Y après un refus

- **WHEN** l'annulation d'une suppression est refusée et l'utilisateur appuie sur Ctrl+Y
- **THEN** le nouveau fichier reste en place et l'ancien reste dans la corbeille

#### Scenario: Destination libérée

- **WHEN** l'utilisateur renomme le nouveau fichier puis annule de nouveau la suppression
- **THEN** l'ancien fichier est restauré
