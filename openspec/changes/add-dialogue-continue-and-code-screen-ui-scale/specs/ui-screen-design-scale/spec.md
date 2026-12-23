# Spec Delta

## Purpose

Décrire l'échelle de conception que tout écran de l'UI reçoit quand le projet écrit ses écrans à une résolution de conception (`ScaleUI`), recalculée quand la vue change de taille, qu'il soit piloté par données ou écrit en code.

## ADDED Requirements

### Requirement: Facteur de conception donné à tout écran

Quand le projet déclare une résolution virtuelle avec `ScaleUI`, la vue SHALL calculer un facteur entier k sur les bornes de son bureau d'UI, par la même règle que les écrans pilotés par données (ADR-0079), et SHALL le rendre lisible par tout écran de sa pile. Sans `ScaleUI`, k SHALL valoir 1.

#### Scenario: Vue en couches

- **WHEN** un projet de résolution virtuelle 320 × 224 avec `ScaleUI` montre une vue `LayeredIntegerFit` dans une fenêtre de 960 × 672
- **THEN** le facteur de conception de la vue vaut 3

#### Scenario: Projet sans ScaleUI

- **WHEN** le projet ne déclare pas `ScaleUI`
- **THEN** le facteur de conception vaut 1 et aucun écran ne change d'échelle

### Requirement: Facteur recalculé au changement de taille

Le facteur SHALL être recalculé quand les bornes du bureau changent, et chaque écran de la pile, y compris un écran gelé sous un écran modal, SHALL en être informé dans la mise à jour, jamais pendant un dessin.

#### Scenario: Fenêtre agrandie

- **WHEN** la fenêtre passe de 960 × 672 à 1280 × 896 avec la même résolution virtuelle 320 × 224
- **THEN** le facteur passe de 3 à 4 et chaque écran qui suit l'échelle est dessiné à 4 dès l'image suivante

### Requirement: Écran écrit en code mis à l'échelle

Un écran écrit en code qui suit l'échelle de conception SHALL être dessiné à k pixels de bureau par pixel de conception, sa position écrite en pixels de conception étant multipliée par k, comme un écran piloté par données. Un écran écrit en code qui ne la suit pas SHALL garder son comportement d'avant ce changement.

#### Scenario: Écran à la conception

- **WHEN** un écran écrit en code qui suit l'échelle place sa fenêtre en (10, 20) pixels de conception avec k = 3
- **THEN** sa fenêtre est dessinée à l'échelle 3 en (30, 60) pixels du bureau

#### Scenario: Écran existant qui ne suit pas l'échelle

- **WHEN** un écran écrit en code avant ce changement est ouvert dans un projet `ScaleUI`
- **THEN** il est dessiné comme avant ce changement

### Requirement: Écrans pilotés par données inchangés

Un écran piloté par données SHALL garder exactement son échelle, sa position et son remplissage de la vue d'avant ce changement.

#### Scenario: Écran de données

- **WHEN** un écran piloté par données d'un projet `ScaleUI` est ouvert dans une vue de facteur 3
- **THEN** son échelle, sa position et sa taille sont celles d'avant ce changement

### Requirement: Boîte de dialogue à l'échelle de conception

La boîte de dialogue du moteur SHALL suivre l'échelle de conception : sa largeur bornée, ses marges, son placement sans ancrage, son pivot ancré, sa queue et son animation SHALL être exprimés en pixels de conception et dessinés à k ; le point ancré projeté sur le bureau SHALL rester sous la pointe de la queue quel que soit k.

#### Scenario: Boîte ancrée à l'échelle 3

- **WHEN** la boîte suit un point du monde dans une vue de facteur 3
- **THEN** son texte et son cadre sont dessinés à l'échelle 3, et la pointe de sa queue tombe sous la projection du point

#### Scenario: Boîte à l'échelle 1

- **WHEN** le facteur vaut 1
- **THEN** la boîte est placée et dessinée comme avant ce changement

#### Scenario: Échelle du balisage de remplacement

- **WHEN** le balisage de remplacement de la boîte déclare une échelle de fenêtre 2 et que le facteur vaut 3
- **THEN** la boîte est dessinée à l'échelle 6, son placement tenant compte des deux
