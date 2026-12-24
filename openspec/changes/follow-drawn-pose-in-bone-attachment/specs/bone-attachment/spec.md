# Spec Delta

## Purpose

Faire suivre à des composants et à des entités un os d'un modèle à squelette animé sans recopie de la position par le code de jeu ; au dessin, ce qui est attaché suit l'os tel qu'il est dessiné, et la logique lit l'os du pas logique.

## ADDED Requirements

### Requirement: Os dessiné dans la portée de rendu

Quand la portée de rendu de l'horloge d'interpolation de la racine de l'entité du modèle est ouverte, le composant d'attache SHALL prendre la transformation de son os dans la pose dessinée du modèle, celle qui sert à sa palette de skinning, à la place de la pose logique. Ses matrices du monde, sa position et son orientation SHALL en découler, avec les canaux suivis et la règle « monde » appliqués comme hors de la portée.

#### Scenario: Objet tenu entre deux pas

- **WHEN** un modèle attaché à une horloge a posé l'os à l'origine au pas précédent et à (4, 0, 0) au dernier pas, et que le dessin a lieu à `Alpha` = 0,25
- **THEN** dans la portée, la position du monde de l'attache est celle de l'articulation dessinée placée par la matrice du monde dessinée du modèle, soit (1, 0, 0) pour un modèle à l'origine, et non (4, 0, 0)

#### Scenario: Composant sous l'attache

- **WHEN** un sprite est enfant d'une attache, dans la portée de rendu
- **THEN** sa matrice du monde est calculée sur l'os dessiné

#### Scenario: Entité enfant attachée

- **WHEN** une entité enfant nomme l'attache, dans la portée de rendu
- **THEN** sa racine est placée par l'os dessiné

#### Scenario: Règle du monde

- **WHEN** l'attache a la rotation et l'échelle du monde, dans la portée de rendu
- **THEN** sa position vient de l'os dessiné et sa rotation reste sa rotation locale

### Requirement: Os logique hors de la portée de rendu

Hors de la portée de rendu, ou quand le modèle n'a pas d'horloge, le composant d'attache SHALL rendre exactement les mêmes matrices qu'avant ce changement, calculées sur la pose logique courante du modèle.

#### Scenario: Lecture de logique

- **WHEN** du code lit la position de l'attache dans une mise à jour, entre deux dessins
- **THEN** il lit l'os de la pose logique, celle du dernier pas

#### Scenario: Monde sans horloge

- **WHEN** le modèle n'est attaché à aucune horloge
- **THEN** les matrices de l'attache sont identiques, dans et hors du dessin, à celles d'avant ce changement

### Requirement: Repli sur la pose logique dans la portée

Quand, dans la portée de rendu, l'articulation dessinée n'est pas lisible (pas encore de pose de rendu sur l'horloge, runtime d'animation qui n'est pas celui du modèle courant), le composant d'attache SHALL prendre l'os de la pose logique, sans erreur ni avertissement, et son statut SHALL rester celui du suivi de l'os.

#### Scenario: Capture synchrone avant la première pose de rendu

- **WHEN** l'horloge capture les poses de façon synchrone et que le modèle n'a pas encore de pose de rendu, dans la portée
- **THEN** l'attache suit l'os de la pose logique et son statut est « suit l'os »

### Requirement: Lecture de l'os dessiné sans allocation

La lecture des matrices du monde d'un composant d'attache dans la portée de rendu SHALL ne rien allouer en régime établi.

#### Scenario: Lecture par image dans la portée

- **WHEN** la matrice du monde de l'attache est lue à chaque image dans la portée de rendu, après la première image
- **THEN** aucune allocation n'est mesurée

### Requirement: Pose présente à l'entrée dans le monde

Un composant de modèle à squelette qui entre dans un monde SHALL avoir créé son runtime d'animation, et donc sa pose, avant l'entrée de ses composants enfants ; un composant d'attache qui entre avec lui SHALL trouver cette pose et SHALL ne pas écrire l'avertissement « pas de pose ».

#### Scenario: Modèle chargé à l'entrée

- **WHEN** un modèle à squelette dont le modèle est chargé par son identifiant d'asset entre dans un monde avec une attache enfant
- **THEN** à la fin de l'entrée, le statut de l'attache est « suit l'os » et aucun avertissement « pas de pose » n'a été écrit
