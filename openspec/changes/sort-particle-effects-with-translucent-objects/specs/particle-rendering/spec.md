## ADDED Requirements

### Requirement: Ordre à l'intérieur d'un système

Le moteur SHALL ordonner les particules d'un système par la file de leur émetteur, puis par sa couche, puis par la distance quand l'émetteur la demande. Ces trois réglages MUST rester sans effet sur l'ordre entre ce système et les autres objets de la vue.

Source : ADR-0572

#### Scenario: Deux émetteurs d'un système

- **WHEN** un système a une fumée en file 3000 et des étincelles en file 3100
- **THEN** les étincelles sont dessinées après la fumée, où que soit la caméra

#### Scenario: File plus grande dans un système éloigné

- **WHEN** un système en file 3100 est derrière un système en file 3000
- **THEN** le système en file 3000 est dessiné par-dessus

### Requirement: Priorité d'un système de particules

`ParticleSystemComponent` SHALL avoir un entier `draw_order`, 0 par défaut, comparé avant la distance à celui des autres objets translucides. La clé MUST être absente du fichier quand elle vaut 0.

Source : ADR-0572

#### Scenario: Priorité contre distance

- **WHEN** un système de `draw_order` 1 est derrière un maillage translucide
- **THEN** ses particules sont mélangées par-dessus le maillage

#### Scenario: Fichier sans la clé

- **WHEN** un monde écrit avant ce changement est chargé
- **THEN** `draw_order` vaut 0 et le monde enregistré n'a pas la clé

#### Scenario: Valeur invalide

- **WHEN** `draw_order` n'est pas un entier dans le fichier
- **THEN** le chargement échoue avec un message qui nomme le composant et la valeur

### Requirement: Priorité d'un effet visuel

Un effet visuel SHALL avoir un entier `draw_order`, 0 par défaut, donné à ses particules, à ses traînées et à ses faisceaux. Il MUST rester sans effet sur ses maillages. La clé MUST être absente du fichier quand elle vaut 0.

Source : ADR-0572

#### Scenario: Aura autour d'un personnage translucide

- **WHEN** un effet de `draw_order` 1 joue des particules autour d'un modèle animé translucide
- **THEN** toutes ses particules sont mélangées par-dessus le modèle, à chaque image de l'animation

#### Scenario: Étincelle et éclat d'un même effet

- **WHEN** un effet de `draw_order` 0 a un maillage translucide plus proche que ses particules
- **THEN** le maillage est mélangé par-dessus les particules

#### Scenario: Effet d'une version antérieure

- **WHEN** un `.vfx` écrit avant ce changement est chargé
- **THEN** son `draw_order` vaut 0

### Requirement: Paquets soumis par un jeu

Le moteur SHALL traiter les paquets d'un même appel public à `ParticleRendererComponent.Submit` comme un seul objet, de `draw_order` 0, placé au centre de leurs positions.

Source : ADR-0572

#### Scenario: Liste soumise par un jeu

- **WHEN** un jeu soumet une liste de paquets derrière un sprite translucide
- **THEN** le sprite est mélangé par-dessus tous ces paquets
