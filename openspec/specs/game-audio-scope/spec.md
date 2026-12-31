# game-audio-scope Specification

## Purpose

Fixer ce que le moteur joue pendant un jeu, pour que l'imitation d'une puce sonore de console reste un travail de conversion, fait avant le jeu.

## Requirements

### Requirement: Le moteur joue des sons déjà rendus

Le moteur SHALL jouer des fichiers de son et des flux d'échantillons, et SHALL NOT offrir de fonction qui simule la puce sonore d'une console.

#### Scenario: Un jeu porté depuis une console

- **WHEN** un jeu porté utilise une musique qui était une partition sur la console
- **THEN** le moteur joue le fichier de son produit par le convertisseur, sans simuler la puce

#### Scenario: Panneau Audio de l'éditeur

- **WHEN** l'utilisateur ouvre le panneau Audio
- **THEN** aucune ligne n'annonce une puce de console

### Requirement: Le retrait ne change pas le son moderne

Le moteur SHALL garder le même résultat pour les voix, les boucles, les bus, les effets, la réverbération et le limiteur.

#### Scenario: Musique et bruitages sur leurs bus

- **WHEN** un jeu joue une musique en boucle et des bruitages envoyés vers un bus de réverbération
- **THEN** les boucles, les volumes et la réverbération sont les mêmes qu'avant le retrait
