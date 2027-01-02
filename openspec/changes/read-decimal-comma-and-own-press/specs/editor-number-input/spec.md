## ADDED Requirements

### Requirement: Virgule décimale
Un champ décimal de l'éditeur SHALL lire un texte à une seule virgule et sans point comme un nombre décimal, et les fichiers enregistrés MUST garder le point.

#### Scenario: Virgule tapée
- **WHEN** l'utilisateur tape « 1,5 » dans un champ décimal
- **THEN** la valeur écrite est 1.5

### Requirement: Champs entiers
Un champ entier MUST refuser tout texte à virgule : « 1,5 » ne SHALL jamais être lu 15, ni « 1,500 » 1500.

#### Scenario: Virgule dans un entier
- **WHEN** l'utilisateur tape « 1,5 » dans un champ entier
- **THEN** la valeur ne change pas

#### Scenario: Milliers dans un entier
- **WHEN** l'utilisateur tape « 1,500 » caractère par caractère dans « Zoom steps per notch » puis quitte le champ
- **THEN** la valeur d'avant la saisie reste, sans avoir changé pendant la frappe

### Requirement: Valeur des curseurs
La valeur écrite à côté d'un curseur de l'Inspector SHALL utiliser le point, quelle que soit la culture du PC.

#### Scenario: PC en culture française
- **WHEN** l'Inspector montre un curseur de valeur 0,5
- **THEN** le texte écrit est « 0.50 »

### Requirement: Saisie identique sur une sélection
Un texte tapé ou collé sur une sélection SHALL la remplacer et placer le curseur après, même s'il est identique au texte sélectionné.

#### Scenario: Même chiffre
- **WHEN** tout le texte « 5 » est sélectionné et l'utilisateur tape « 5 » puis « 0 »
- **THEN** le champ contient « 50 »

### Requirement: Échap dans un champ entier
Échap dans un champ entier dont le texte tapé n'est pas encore pris SHALL remettre la valeur d'avant.

#### Scenario: Saisie abandonnée
- **WHEN** l'utilisateur tape « 4 » dans « Zoom steps per notch » qui vaut 1, puis Échap
- **THEN** le champ montre « 1 » et la valeur reste 1
