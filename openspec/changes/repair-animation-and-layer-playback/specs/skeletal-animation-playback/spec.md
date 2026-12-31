## Purpose

Ce qu'un clip squelettique produit pendant sa lecture, en dehors de la pose : déplacement de la racine, événements et sons.

## ADDED Requirements

### Requirement: Le root motion continue à travers la boucle
Un clip en boucle SHALL donner à chaque tour le même déplacement, sans retour en arrière, quelle que soit la cadence des mises à jour (source : `CasaEngine/Framework/Animations/AnimationController.cs`).

#### Scenario: Trois tours de marche
- **WHEN** un clip qui avance la racine de 2 unités par tour joue trois tours
- **THEN** la somme des déplacements vaut 6 unités, à 30 comme à 120 mises à jour par seconde

#### Scenario: Plusieurs tours en une mise à jour
- **WHEN** une seule mise à jour couvre deux tours et demi
- **THEN** le déplacement compte les deux tours entiers et la moitié

### Requirement: Un clip de couche lance ses événements et ses sons
Un clip joué sur une couche active SHALL lancer ses événements et ses sons aux mêmes instants que sur l'état courant (décision de l'auteur du 2026-12-31).

#### Scenario: Coup en couche du haut du corps
- **WHEN** un clip avec un événement à 0,4 s joue sur une couche par-dessus une marche
- **THEN** l'événement et son son partent une fois, à 0,4 s

#### Scenario: Couche muette
- **WHEN** la couche est désactivée, en pause, ou de poids nul
- **THEN** aucun événement ni son ne part
