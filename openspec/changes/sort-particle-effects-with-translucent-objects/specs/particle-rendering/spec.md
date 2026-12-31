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

### Requirement: Paquets soumis par un jeu

Le moteur SHALL traiter les paquets d'un même appel public à `ParticleRendererComponent.Submit` comme un seul objet, de `draw_order` 0, placé au centre de leurs positions.

Source : ADR-0572

#### Scenario: Liste soumise par un jeu

- **WHEN** un jeu soumet une liste de paquets derrière un sprite translucide
- **THEN** le sprite est mélangé par-dessus tous ces paquets
