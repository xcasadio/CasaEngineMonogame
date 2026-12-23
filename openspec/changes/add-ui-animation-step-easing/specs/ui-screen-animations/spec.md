## ADDED Requirements

### Requirement: Clé qui fait sauter la valeur

Une clé d'une piste SHALL accepter l'easing `Step`. La valeur animée garde alors celle de la clé précédente et prend celle de cette clé à son instant exact, sans aucune valeur intermédiaire. Le résultat à un instant donné MUST ne pas dépendre de la cadence d'affichage.

#### Scenario: Saut au milieu

- **WHEN** une piste d'opacité d'une seconde a les clés 0 → 1, 0,5 → 0 avec `Step`, et 1 → 0
- **THEN** l'opacité vaut 1 à 0,49 s et 0 à 0,5 s

#### Scenario: Cadences différentes

- **WHEN** la même piste est jouée à 30, 60 et 144 images par seconde
- **THEN** chaque image montre 1 avant 0,5 s et 0 à partir de 0,5 s, et aucune ne montre une autre valeur

#### Scenario: Saut à la fin

- **WHEN** la dernière clé porte `Step`
- **THEN** la valeur précédente est gardée pendant toute l'animation, et la dernière valeur est prise quand elle se termine

#### Scenario: Autres clés de la même piste

- **WHEN** une piste mêle une clé `Step` et une clé sans easing
- **THEN** la première saute et la seconde est interpolée linéairement, comme avant

### Requirement: Easing de clé inconnu refusé

Le moteur SHALL refuser au chargement de l'écran une piste dont une clé nomme un easing inconnu. L'erreur MUST nommer l'enveloppe, l'animation et l'easing.

#### Scenario: Faute de frappe

- **WHEN** une clé porte `"easing": "Stepp"`
- **THEN** le chargement de l'écran échoue avec une erreur qui nomme l'animation et `Stepp`

#### Scenario: Clé sans easing

- **WHEN** une clé ne porte pas de champ `easing`
- **THEN** l'écran se charge et le segment est interpolé linéairement
