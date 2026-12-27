# Spec Delta

## Purpose

Décrit comment couper, cacher ou remplacer une partie du rendu 3D d'un jeu pour trouver ce qui abîme une image.

## ADDED Requirements

### Requirement: Rien ne reste après l'outil

Les outils de rendu SHALL agir sur l'image seulement. Ils MUST NOT modifier le monde, son environnement, un matériau ni un fichier. Tout remis à sa valeur de départ, l'image SHALL être identique au pixel près. À la fin d'une session, chaque outil SHALL reprendre sa valeur d'avant.

#### Scenario: Aller et retour

- **WHEN** chaque outil est changé puis remis, le jeu en pause
- **THEN** l'image est identique à celle de départ

#### Scenario: Monde enregistré

- **WHEN** l'auteur enregistre le monde avec des effets coupés
- **THEN** le fichier garde les réglages du monde

### Requirement: Sans coût quand rien n'est changé

Outils à leur valeur de départ, le rendu MUST NOT allouer ni dessiner davantage. Dans un jeu publié sans les outils, leur état MUST NOT exister.

#### Scenario: Outils au repos

- **WHEN** la même scène est dessinée avec et sans les outils
- **THEN** le nombre de dessins est égal et aucun octet de plus n'est alloué

### Requirement: Couper un effet

L'utilisateur SHALL pouvoir couper les ombres, le bloom, l'occlusion ambiante, le brouillard, le lissage et la conversion des couleurs, et corriger l'exposition. Un effet que le monde n'utilise pas SHALL être indisponible, avec sa raison.

#### Scenario: Ombres coupées

- **WHEN** les ombres sont coupées
- **THEN** la passe d'ombre n'est plus dessinée et aucun objet n'est assombri par une ombre

#### Scenario: Effet absent du monde

- **WHEN** le monde n'a pas de bloom
- **THEN** l'interrupteur du bloom est indisponible et dit pourquoi

### Requirement: Cacher une famille

L'utilisateur SHALL pouvoir cacher le ciel, les opaques, les transparents, les particules et l'interface du jeu. Un objet caché SHALL garder son ombre. Le menu des outils MUST rester visible.

#### Scenario: Particules cachées puis montrées

- **WHEN** les particules sont cachées dix images, puis montrées
- **THEN** elles réapparaissent à leur état du moment, sans accumulation

### Requirement: Fil de fer

La vue en fil de fer SHALL montrer les triangles des maillages statiques et skinnés, et laisser l'interface pleine.

#### Scenario: Personnage animé

- **WHEN** le fil de fer est choisi
- **THEN** les triangles du personnage suivent son animation

### Requirement: Vues de contrôle

L'utilisateur SHALL pouvoir choisir une vue : sans éclairage, éclairage seul, sans texture, normales, profondeur ou surdessin. Les trous d'une texture découpée SHALL rester des trous. Une surface transparente SHALL garder sa forme : sans éclairage, elle laisse voir ce qui est derrière ; les vues de normales et de profondeur ne peignent pas ce qui est vide. Un maillage que la vue ne sait pas remplacer SHALL être dessiné normalement et compté.

#### Scenario: Normales

- **WHEN** la vue des normales est choisie
- **THEN** une face tournée vers le haut a la même couleur, statique ou skinnée

#### Scenario: Surface transparente sans éclairage

- **WHEN** la vue sans éclairage montre une vitre à demi transparente et un feuillage mélangé
- **THEN** ce qui est derrière se voit à travers la vitre et entre les feuilles

#### Scenario: Surdessin

- **WHEN** trois surfaces se recouvrent
- **THEN** la zone commune est plus claire que là où une seule est peinte

#### Scenario: Effet non pris en charge

- **WHEN** un maillage utilise un shader propre au projet
- **THEN** il garde son dessin, et l'outil dit combien n'ont pas été remplacés

### Requirement: Figer les objets visibles

Avec la caméra libre, l'utilisateur SHALL pouvoir figer la liste des objets retenus par la caméra et voir les limites de son champ. Sans caméra libre, l'outil SHALL être indisponible. Éteindre la caméra libre SHALL lever le gel.

#### Scenario: Objet hors champ

- **WHEN** la liste est figée puis la caméra libre tourne vers un objet qui était hors champ
- **THEN** cet objet n'est pas dessiné
