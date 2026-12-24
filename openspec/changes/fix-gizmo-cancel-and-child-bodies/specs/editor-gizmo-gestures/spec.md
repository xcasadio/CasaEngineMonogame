# Spec Delta

## Purpose

Décrire ce qu'il advient d'un geste du gizmo interrompu et des descendants d'un objet déplacé dans l'éditeur.

## ADDED Requirements

### Requirement: Geste interrompu sans trace

L'éditeur SHALL remettre chaque composant à sa pose initiale, sans entrée d'historique, quand un geste du gizmo est interrompu avant son relâchement, et ne plus rien déplacer jusqu'au relâchement du bouton.

#### Scenario: Échap

- **WHEN** Échap est pressé pendant un glisser
- **THEN** la pose initiale revient, la sélection reste, et l'historique ne change pas

#### Scenario: Lancement de Play

- **WHEN** Play est lancé pendant un glisser
- **THEN** le monde copié et enregistré porte la pose initiale

#### Scenario: Commande à distance

- **WHEN** une commande à distance qui modifie arrive pendant un glisser
- **THEN** la pose initiale revient avant que la commande lise le monde

### Requirement: Descendants d'un objet déplacé

En aperçu d'édition, les corps physiques et les boîtes des descendants SHALL suivre tout changement de transform d'un parent, sans attendre une autre écriture sur eux.

#### Scenario: Parent déplacé

- **WHEN** un parent est déplacé par le gizmo, l'Inspector, une annulation ou une commande à distance
- **THEN** le corps et la boîte de chaque descendant sont à leur nouvelle place
