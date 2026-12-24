## ADDED Requirements

### Requirement: Corps d'un composant de collision sous un parent en miroir
Sous un parent en miroir, le corps d'un composant de collision SHALL placer et tourner ses fixtures comme la matrice dessinée du composant.

#### Scenario: Composant tourné sous un parent à échelle X négative
- **WHEN** un composant tourné, à fixture décalée, est sous un parent à échelle X négative
- **THEN** le centre et les axes de la fixture du corps sont ceux que la matrice dessinée donne

### Requirement: Corps dynamique sous un parent en miroir
Un corps dynamique tourné par la simulation SHALL écrire à son parent une pose qui garde l'image sur le corps.

#### Scenario: Corps tourné pendant la simulation
- **WHEN** la simulation tourne un corps dynamique sous un parent en miroir
- **THEN** la matrice dessinée du composant place la fixture là où est le corps
