# Spec Delta

## Purpose

Décrit les dessins de débogage placés dans le monde par le moteur et par les scripts d'un jeu.

## ADDED Requirements

### Requirement: Dessins du moteur

L'utilisateur SHALL pouvoir allumer séparément les volumes physiques, les contacts, les boîtes englobantes, les chemins de navigation, les squelettes, les occulteurs de caméra et le découpage de l'espace. Chaque outil SHALL lire et écrire le même réglage que le code du jeu, quand ce réglage existe.

#### Scenario: Chemin d'un agent

- **WHEN** la navigation est allumée et qu'un agent suit un chemin
- **THEN** ce chemin est tracé jusqu'à sa destination

### Requirement: Dessin par script

Un script SHALL pouvoir dessiner une ligne, une boîte, une sphère, un repère ou un texte dans le monde, avec une couleur, une catégorie et une durée en secondes. Sans durée, le dessin SHALL durer une image du jeu. La durée SHALL suivre le temps du jeu : en pause, le dessin reste.

#### Scenario: Durée et cadence

- **WHEN** un dessin de deux secondes est demandé à 30 puis à 120 images par seconde
- **THEN** il disparaît au même instant du jeu

#### Scenario: Pause

- **WHEN** le jeu est en pause
- **THEN** les dessins restent visibles sous la caméra libre

### Requirement: Deux vues

Un dessin SHALL apparaître dans toutes les vues du jeu.

#### Scenario: Écran partagé

- **WHEN** deux joueurs partagent l'écran
- **THEN** chaque dessin est visible dans les deux vues

### Requirement: Visible à travers les murs

Un dessin SHALL pouvoir être caché par les objets placés devant, ou rester visible à travers eux, au choix du script.

#### Scenario: Cible derrière un mur

- **WHEN** une sphère visible à travers les murs est placée derrière un mur
- **THEN** elle se voit

### Requirement: Catégories

Chaque catégorie utilisée par un jeu SHALL avoir son interrupteur, qui part avec la session.

#### Scenario: Catégorie cachée

- **WHEN** la catégorie d'un dessin est éteinte
- **THEN** il n'est pas dessiné et les autres restent

### Requirement: Surplus annoncé

Une ligne de débogage MUST NOT disparaître sans que l'utilisateur le sache. Au-delà de la limite haute, le nombre de lignes perdues SHALL être affiché.

#### Scenario: Six mille lignes

- **WHEN** une scène demande 6 000 lignes
- **THEN** toutes sont dessinées et le nombre de lignes perdues est 0

### Requirement: Sans effet dans un jeu publié

Outils éteints ou retirés, un appel de dessin MUST NOT avoir d'effet visible ni allouer de mémoire. Le même script SHALL fonctionner dans les deux cas, sans recompilation.

#### Scenario: Jeu publié

- **WHEN** un jeu qui dessine par script est publié sans les outils
- **THEN** il tourne sans erreur et ne montre aucun dessin de débogage
