## ADDED Requirements

### Requirement: Lissage d'un ruban de particule

Le module `trail` d'un émetteur SHALL accepter `smoothing`, avec la même loi que l'élément `trail` d'un effet. Le budget de points de l'émetteur MUST compter les subdivisions.

Source : ADR-0418

#### Scenario: Particule en orbite

- **WHEN** une particule en orbite laisse un ruban lissé
- **THEN** le ruban suit une courbe sans angle visible et passe par chaque point échantillonné

#### Scenario: Budget

- **WHEN** un émetteur de 500 rubans de 32 points demande huit subdivisions
- **THEN** la validation refuse le réglage et donne le total de 128 000 et la limite de 65 536
