# Spec Delta

## Purpose

Décrire l'état des documents ouverts dans l'éditeur : quand un document passe pour modifié, ce que fait un enregistrement qui échoue, et quel document reçoit les commandes quand on change d'onglet.

## ADDED Requirements

### Requirement: État modifié au-delà de la capacité de l'historique

L'éditeur SHALL tenir pour modifié un document dont l'état diffère du dernier enregistrement, même quand les commandes les plus anciennes ont été évincées de l'historique.

Source : `CasaEngine.EditorServices/History/EditorHistoryStack.cs` (capacité de 100 commandes)

#### Scenario: Plus de commandes que la capacité

- **WHEN** l'utilisateur exécute 101 commandes sans enregistrer, puis annule tout ce qui peut l'être
- **THEN** le document reste modifié

### Requirement: Échec de fichier à l'enregistrement du monde

L'éditeur SHALL signaler une erreur de fichier (verrou, lecture seule, disque) pendant l'enregistrement du monde sans se fermer, et SHALL garder le monde modifié.

#### Scenario: Monde en lecture seule

- **WHEN** le fichier du monde est en lecture seule et l'utilisateur enregistre
- **THEN** l'éditeur affiche l'erreur, reste ouvert, et le monde reste modifié

### Requirement: Document actif d'un onglet de sprite

L'éditeur SHALL faire du sprite affiché le document actif quand son onglet est activé : annuler, rétablir et enregistrer agissent alors sur lui.

#### Scenario: Retour sur l'onglet d'un sprite

- **WHEN** l'utilisateur active l'onglet d'un sprite modifié après avoir travaillé dans le monde, puis appuie sur Ctrl+Z
- **THEN** la dernière modification du sprite est annulée et le monde ne change pas

### Requirement: Réouverture d'un sprite modifié

L'éditeur SHALL garder les modifications non enregistrées d'un sprite déjà ouvert quand l'utilisateur l'ouvre de nouveau.

#### Scenario: Double-clic sur un sprite déjà ouvert

- **WHEN** l'utilisateur modifie un sprite puis le rouvre depuis le navigateur de contenu
- **THEN** l'onglet existant s'active avec les modifications
