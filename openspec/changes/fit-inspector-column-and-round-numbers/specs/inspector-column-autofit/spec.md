## ADDED Requirements

### Requirement: Colonne ajustée par double-clic
Un double-clic sur le trait SHALL donner à la colonne des noms la largeur du plus long nom visible des lignes à un seul niveau, dans les bornes de la colonne.

#### Scenario: nom coupé
- **WHEN** un nom est coupé et que l'utilisateur double-clique sur le trait
- **THEN** la colonne s'élargit jusqu'à montrer le plus long nom, ou jusqu'à la borne haute

#### Scenario: largeur gardée
- **WHEN** la colonne a été ajustée par double-clic
- **THEN** la largeur est mémorisée comme après un glissement

#### Scenario: glissement
- **WHEN** l'utilisateur tire le trait
- **THEN** le comportement est inchangé
