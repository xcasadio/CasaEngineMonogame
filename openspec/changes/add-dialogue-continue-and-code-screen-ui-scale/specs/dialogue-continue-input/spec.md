# Spec Delta

## Purpose

Décrire comment le joueur avance la boîte de dialogue du moteur par l'action d'UI « continuer » du mapping d'UI, sans que le jeu lise les périphériques, et comment le jeu apprend qu'une ligne est finie ou que la boîte s'est fermée.

## ADDED Requirements

### Requirement: Action « continuer » consommée par la boîte

Quand le projet nomme un mapping d'UI, que la boîte de dialogue est l'écran du dessus de sa vue, qu'elle n'affiche pas de choix et que sa navigation n'est pas suspendue, un appui sur l'action d'UI `Submit` SHALL être consommé par la boîte : il n'atteint ni le bureau de l'UI ni un autre écran. Un appui tenu ou répété SHALL ne compter qu'une fois.

#### Scenario: Appui pendant la frappe

- **WHEN** une ligne est en cours de frappe et que le joueur appuie sur `Submit`
- **THEN** tous les caractères de la ligne sont visibles à la même image, l'événement de fin de frappe est levé une fois, et la boîte reste ouverte

#### Scenario: Appui sur une ligne entière, jeu abonné

- **WHEN** la ligne est entière, qu'un abonné écoute la demande de suite et que le joueur appuie sur `Submit`
- **THEN** la demande de suite est levée une fois, la boîte ne se ferme pas d'elle-même et le jeu décide (ligne suivante ou fermeture)

#### Scenario: Appui sur une ligne entière, aucun abonné

- **WHEN** la ligne est entière, que personne n'écoute la demande de suite et que le joueur appuie sur `Submit`
- **THEN** la boîte se ferme avec son animation de fermeture, comme par sa méthode de fermeture

#### Scenario: Choix affichés

- **WHEN** la boîte affiche une liste de choix et que le joueur appuie sur `Submit`
- **THEN** l'appui va au bouton de choix qui a le focus, comme avant ce changement

#### Scenario: Pendant une animation

- **WHEN** le joueur appuie sur `Submit` pendant l'ouverture ou la fermeture animée de la boîte
- **THEN** l'appui est ignoré, la navigation étant suspendue

#### Scenario: Boîte qui n'est pas l'écran du dessus

- **WHEN** un autre écran est au-dessus de la boîte et que le joueur appuie sur `Submit`
- **THEN** la boîte ne réagit pas

### Requirement: Option de désactivation

La boîte SHALL exposer un réglage qui désactive la consommation de `Submit` ; désactivée, la boîte SHALL laisser passer l'action comme avant ce changement.

#### Scenario: Consommation désactivée

- **WHEN** le réglage est désactivé et que le joueur appuie sur `Submit` sur une ligne en cours de frappe
- **THEN** la frappe continue et l'action suit son chemin d'avant ce changement

### Requirement: Signal de fermeture

La boîte SHALL lever un événement de fermeture une fois par fermeture, quand sa fermeture est terminée (après l'animation de fermeture s'il y en a une), quelle qu'en soit la cause : action « continuer », méthode de fermeture ou bouton de fermeture.

#### Scenario: Fermeture animée

- **WHEN** la boîte se ferme avec une animation de 0,2 seconde
- **THEN** l'événement de fermeture est levé à la fin des 0,2 seconde de temps écoulé, pas avant, et une seule fois

#### Scenario: Fermeture sans animation

- **WHEN** la boîte se ferme sans animation
- **THEN** l'événement de fermeture est levé pendant l'appel de fermeture

### Requirement: Aucune lecture des périphériques par le jeu

Avec un mapping d'UI qui lie `Submit`, un jeu SHALL pouvoir faire avancer, terminer et fermer la boîte sans lire le clavier, la souris ou la manette, et sans rendre la boîte non modale.

#### Scenario: Démo du moteur

- **WHEN** la démo de la bulle ancrée tourne avec un mapping d'UI
- **THEN** elle termine la frappe, passe à la ligne suivante et ferme la bulle sans appel aux états des périphériques

### Requirement: Boîte non modale en option

La boîte SHALL pouvoir être construite non modale ; elle reste modale par défaut. Non modale, elle SHALL ne pas bloquer l'entrée des vues ni des écrans qui sont sous elle, et SHALL ne pas consommer `Submit` ; le jeu la pilote par sa méthode de fin de frappe et sa méthode de fermeture.

#### Scenario: Défaut inchangé

- **WHEN** une boîte est construite sans réglage de modalité
- **THEN** elle est modale, comme avant ce changement

#### Scenario: Boîte non modale

- **WHEN** une boîte non modale est ouverte et que le joueur appuie sur la touche liée à une action du mapping de jeu
- **THEN** le jeu lit cette action à la même image, et la boîte ne change pas d'elle-même
