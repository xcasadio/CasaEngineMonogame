## ADDED Requirements

### Requirement: Paramètres conservés à l'enregistrement

L'éditeur SHALL réécrire sans perte `parameters`, les champs choisis selon un paramètre et les valeurs données par `open_screen`, et ne pas les écrire quand l'écran n'en a pas.

#### Scenario: Aller-retour

- **WHEN** un écran avec un paramètre, un `on_open_command` par valeur et une action qui donne une valeur est ouvert puis enregistré
- **THEN** le `.uiscreen` écrit contient les mêmes déclarations et les mêmes valeurs

### Requirement: Choix des valeurs dans l'aperçu

L'éditeur SHALL proposer, dans l'aperçu d'un écran qui déclare des paramètres, le choix d'une valeur pour chacun, avec la valeur par défaut au départ. Ce choix montre les éléments de la valeur, ne modifie pas le document et n'exécute aucune commande.

#### Scenario: Autre valeur

- **WHEN** l'auteur choisit `two` pour `player` dans l'aperçu
- **THEN** l'aperçu montre les éléments de `two`, cache ceux de `one`, et le document n'est pas marqué comme modifié

#### Scenario: Écran sans paramètre

- **WHEN** l'écran ne déclare aucun paramètre
- **THEN** l'aperçu ne montre aucun choix de valeur

### Requirement: Valeurs proposées pour l'action OpenScreen

L'éditeur de cinématiques SHALL proposer, pour une action OpenScreen, les paramètres et les valeurs que déclare l'écran visé, et rendre ce choix annulable.

#### Scenario: Choix d'une valeur

- **WHEN** l'auteur choisit `first` pour `arrival` puis annule
- **THEN** l'action retrouve ses paramètres d'avant
