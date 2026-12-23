# world-attached-ui Specification Delta

## ADDED Requirements

### Requirement: Sources d'une attache

Le moteur SHALL permettre au code d'un jeu d'attacher un élément déclaré dans `world_attachments` à un point fixe du monde, à une entité ou à un os d'une entité, avec un décalage dans les axes du monde pour l'entité et l'os.

#### Scenario: Point fixe

- **WHEN** un élément est attaché à un point fixe et que la caméra se déplace
- **THEN** l'élément reste sur la projection de ce point

#### Scenario: Entité qui bouge

- **WHEN** un élément est attaché à une entité qui se déplace
- **THEN** l'élément suit la position dessinée de la racine de l'entité, décalage compris

#### Scenario: Os

- **WHEN** un élément est attaché à un os d'une entité animée
- **THEN** l'élément suit la position dessinée de cet os

#### Scenario: Os absent

- **WHEN** le jeu attache un élément à un os que le squelette n'a pas
- **THEN** l'appel échoue avec une erreur qui nomme l'os et l'entité

#### Scenario: Élément non déclaré

- **WHEN** le jeu attache un élément absent de `world_attachments`
- **THEN** l'appel échoue avec une erreur qui nomme l'élément et l'écran

### Requirement: Placement à l'état présenté

Le moteur SHALL placer les éléments attachés pendant le dessin de chaque vue, après la mise en page et avant le dessin de l'interface, avec la caméra et les poses que la vue présente dans cette image.

#### Scenario: Image entre deux pas de logique

- **WHEN** une image est dessinée entre deux pas de logique et que la caméra est interpolée
- **THEN** l'élément est placé avec la caméra interpolée, et reste sur son point

#### Scenario: Écran gelé

- **WHEN** un écran modal gèle l'écran qui porte l'élément et que la caméra bouge
- **THEN** l'élément suit toujours son point

### Requirement: Placement propre à chaque vue

Le moteur SHALL placer un élément avec la caméra et les bornes de la vue dont l'interface porte son écran.

#### Scenario: Écran partagé

- **WHEN** deux vues ont chacune un écran attaché à la même entité
- **THEN** chaque élément est sur la projection de l'entité dans sa propre vue

#### Scenario: Interface sans caméra

- **WHEN** un écran avec une attache est dessiné par une interface qui n'a pas de caméra
- **THEN** l'élément reste caché et un seul avertissement est écrit pour cet écran

### Requirement: Taille, pivot et décalage

Le moteur SHALL garder à l'élément sa taille de mise en page quelle que soit la distance, SHALL poser son pivot sur le point projeté, décalé en pixels de conception, et SHALL arrondir la position au pixel de l'écran.

#### Scenario: Échelle de l'interface

- **WHEN** l'écran est dessiné à l'échelle 3 avec un décalage de (0, −4)
- **THEN** le pivot de l'élément est 12 pixels d'écran au-dessus du point projeté

#### Scenario: Changement de résolution

- **WHEN** la fenêtre du jeu change de taille
- **THEN** l'élément est sur la projection de son point dès l'image suivante

### Requirement: Bornes et visibilité

Le moteur SHALL cacher un élément dont le point est derrière la caméra ou hors de ses plans proche et lointain, et SHALL appliquer au point projeté et décalé le mode de bornes de l'élément : `none`, `clamp` ou `hide`, dans la fenêtre de l'écran moins ses marges.

#### Scenario: Derrière la caméra

- **WHEN** le point passe derrière la caméra
- **THEN** l'élément n'est pas dessiné, quel que soit le mode de bornes

#### Scenario: Point retenu

- **WHEN** le mode est `clamp` et que le point sort par la gauche
- **THEN** le pivot reste sur la marge gauche

#### Scenario: Point caché

- **WHEN** le mode est `hide` et que le point sort des bornes, puis y revient
- **THEN** l'élément disparaît, puis réapparaît

### Requirement: Cible perdue et fin de l'attache

Le moteur SHALL, quand l'entité quitte le monde ou que son os ne peut plus être lu, cacher l'élément (`hide`, par défaut) ou garder le dernier point lu (`keep`), et SHALL relâcher sa référence à l'entité. Détacher un élément SHALL le cacher. Fermer l'écran SHALL terminer ses attaches.

#### Scenario: Entité détruite, point gardé

- **WHEN** l'entité est détruite pendant l'affichage et que `when_target_lost` vaut `keep`
- **THEN** l'élément reste sur le dernier point, qui suit toujours la caméra

#### Scenario: Entité détruite par défaut

- **WHEN** l'entité est détruite et que `when_target_lost` est absent
- **THEN** l'élément est caché

#### Scenario: Écran fermé

- **WHEN** l'écran est retiré de la pile
- **THEN** plus aucune attache de cet écran n'est placée

### Requirement: Ordre de dessin

Un élément attaché SHALL être dessiné dans l'interface de sa vue, au rang de son écran et de son élément dans le document, sans changer l'ordre des couches d'écran de la vue.

#### Scenario: Couche au-dessus de l'interface

- **WHEN** une couche d'écran a un ordre plus grand que celui de l'interface
- **THEN** elle est dessinée par-dessus l'élément attaché

### Requirement: Champ world_attachments

Le moteur SHALL lire dans le `.uiscreen` un tableau optionnel `world_attachments` et SHALL refuser au chargement de l'écran, en nommant l'enveloppe : un `element` vide, inconnu, déclaré deux fois ou qui désigne la fenêtre ; un élément qui n'est pas `Hidden` dans le document ; un pivot ou un point d'essai hors de 0 à 1 ; une marge négative ; un mode inconnu.

#### Scenario: Écran sans attache

- **WHEN** un `.uiscreen` n'a pas ce champ
- **THEN** l'écran se charge, se dessine et se réécrit comme avant

#### Scenario: Élément visible dans le document

- **WHEN** l'élément déclaré n'est pas `Hidden` dans le XAML
- **THEN** le chargement échoue avec une erreur qui nomme l'élément

### Requirement: Coût par image

Le placement des éléments attachés SHALL n'allouer aucune mémoire et SHALL ne provoquer aucune mise en page.

#### Scenario: Trente-deux attaches

- **WHEN** 32 éléments attachés sont placés pendant une image, caméra mobile
- **THEN** aucune mémoire n'est allouée et aucune fenêtre n'est remise en page
