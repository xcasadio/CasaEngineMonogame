## ADDED Requirements

### Requirement: Virgule décimale
Un champ décimal de l'éditeur SHALL lire un texte à une seule virgule et sans point comme un nombre décimal, et les fichiers enregistrés MUST garder le point.

#### Scenario: Virgule tapée
- **WHEN** l'utilisateur tape « 1,5 » dans un champ décimal
- **THEN** la valeur écrite est 1.5

### Requirement: Champs entiers
Un champ entier MUST refuser « 1,5 » et ne SHALL jamais le lire 15.

#### Scenario: Virgule dans un entier
- **WHEN** l'utilisateur tape « 1,5 » dans un champ entier
- **THEN** la valeur ne change pas

### Requirement: Valeur des curseurs
La valeur écrite à côté d'un curseur de l'Inspector SHALL utiliser le point, quelle que soit la culture du PC.

#### Scenario: PC en culture française
- **WHEN** l'Inspector montre un curseur de valeur 0,5
- **THEN** le texte écrit est « 0.50 »
