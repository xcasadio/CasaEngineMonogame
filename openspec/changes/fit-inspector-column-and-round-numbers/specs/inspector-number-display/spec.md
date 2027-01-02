## ADDED Requirements

### Requirement: Nombres arrondis au repos
Un champ numérique ou un axe de vecteur de l'Inspector SHALL afficher au repos un nombre à virgule arrondi, et SHALL ne jamais afficher `0` pour une valeur non nulle.

#### Scenario: bruit de calcul
- **WHEN** la valeur vaut 0.41500002
- **THEN** le champ au repos montre 0.415

### Requirement: Valeur jamais modifiée par l'affichage
L'arrondi MUST NOT modifier la valeur : sans saisie, ni un clic, ni une tabulation, ni un enregistrement ne l'écrivent.

#### Scenario: focus sans saisie
- **WHEN** le champ prend le focus puis le perd sans saisie
- **THEN** la valeur est identique au bit près et l'historique ne change pas

#### Scenario: édition
- **WHEN** le champ a le focus
- **THEN** il montre la valeur en entier
