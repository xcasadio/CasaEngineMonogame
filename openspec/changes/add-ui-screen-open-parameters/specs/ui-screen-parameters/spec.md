## Purpose

Permettre à un même écran décrit en données de servir plusieurs usages : il déclare des paramètres, l'appelant leur donne une valeur à l'ouverture, et l'écran choisit son contenu d'après elle.

## ADDED Requirements

### Requirement: Paramètres déclarés par l'écran

Le moteur SHALL lire dans l'enveloppe `.uiscreen` un champ facultatif `parameters` : pour chaque paramètre un `name` unique, au moins deux `options` de `value` uniques, et un `default` pris parmi elles. Une déclaration qui ne suit pas ces règles MUST faire échouer le chargement en nommant l'écran et le paramètre.

#### Scenario: Déclaration valide

- **WHEN** un écran déclare le paramètre `player`, les valeurs `one` et `two`, et `default` = `one`
- **THEN** l'écran se charge et offre ce paramètre

#### Scenario: Défaut absent des valeurs

- **WHEN** `default` vaut `three` et les valeurs sont `one` et `two`
- **THEN** le chargement échoue avec une erreur qui nomme l'écran, `player` et `three`

### Requirement: Écran sans paramètre inchangé

Le moteur SHALL garder le comportement et le fichier écrit d'un écran qui ne déclare aucun paramètre et d'une action d'ouverture qui n'en donne aucun.

#### Scenario: Fichier existant

- **WHEN** un `.uiscreen` sans `parameters` est lu puis réécrit
- **THEN** le fichier écrit ne contient aucun des nouveaux champs

### Requirement: Valeurs données par open_screen

L'action `open_screen` SHALL accepter un objet facultatif `parameters` qui donne une valeur à des paramètres de l'écran visé. Un paramètre non donné prend sa valeur par défaut.

#### Scenario: Valeur donnée

- **WHEN** une commande ouvre `Buttons` avec `player` = `two`
- **THEN** l'écran s'ouvre avec la valeur `two`

#### Scenario: Valeur omise

- **WHEN** une commande ouvre `Buttons` sans `parameters`
- **THEN** l'écran s'ouvre avec la valeur par défaut `one`

#### Scenario: Premier écran du projet

- **WHEN** le projet nomme `Buttons` comme premier écran
- **THEN** l'écran s'ouvre avec ses valeurs par défaut

### Requirement: Valeurs fausses refusées au chargement de l'appelant

Le moteur SHALL refuser au chargement un écran dont une action donne un paramètre que l'écran visé ne déclare pas, une valeur hors de sa liste, ou `parameters` sur une action autre que `open_screen`. L'erreur MUST nommer la commande, l'écran visé, le paramètre et la valeur.

#### Scenario: Valeur inconnue

- **WHEN** une action ouvre `Buttons` avec `player` = `three`
- **THEN** le chargement de l'écran appelant échoue avant que le joueur puisse lancer la commande

#### Scenario: Action qui n'ouvre pas d'écran

- **WHEN** une action `change_world` porte `parameters`
- **THEN** le chargement de l'écran échoue avec une erreur qui nomme cette action

### Requirement: Éléments montrés selon la valeur

Une option SHALL pouvoir nommer des éléments XAML dans `markers`. Ils sont visibles quand l'option est la valeur de l'écran, cachés sinon, et gardent leur place une fois cachés.

#### Scenario: Titre du joueur

- **WHEN** l'écran s'ouvre avec `player` = `two`, `titlePlayer1` marque `one` et `titlePlayer2` marque `two`
- **THEN** seul `titlePlayer2` est visible, dès la première image

#### Scenario: Marqueur déjà piloté

- **WHEN** un élément de `markers` est aussi un marqueur de `focus_markers`
- **THEN** le chargement échoue avec une erreur qui nomme l'élément

### Requirement: Champs choisis selon la valeur

`default_focus`, `on_open_command`, `input_binding_rows.setting`, le `setting` d'un sélecteur et le `target` de `reset_setting` SHALL accepter, à la place d'un texte, un objet `{ "parameter", "values" }` qui donne un texte par valeur du paramètre. Tout autre champ MUST refuser cet objet.

#### Scenario: Réglage du joueur

- **WHEN** `input_binding_rows.setting` donne `input.player1` pour `one` et `input.player2` pour `two`, et l'écran s'ouvre avec `two`
- **THEN** les lignes lisent et changent `input.player2`, et `input.player1` ne change pas

#### Scenario: Arrivée du menu

- **WHEN** `on_open_command` donne `Entrance` pour `first` et `Return` pour `back`, et l'écran s'ouvre avec `back`
- **THEN** seule la commande `Return` part, avant la première image

#### Scenario: Champ hors de la liste

- **WHEN** `cancel_command` contient un objet `{ "parameter", "values" }`
- **THEN** le chargement échoue avec une erreur de format qui nomme `cancel_command`

### Requirement: Toutes les valeurs contrôlées

Au chargement, le moteur SHALL contrôler chaque champ choisi pour chaque valeur du paramètre, même celles que cette ouverture n'utilise pas. Une valeur sans texte, un texte pour une valeur non déclarée ou un texte invalide pour ce champ MUST faire échouer le chargement.

#### Scenario: Valeur oubliée

- **WHEN** `values` ne donne rien pour `two` et l'écran s'ouvre avec `one`
- **THEN** le chargement échoue avec une erreur qui nomme le champ et `two`

#### Scenario: Focus caché

- **WHEN** l'élément de `default_focus` pour `two` est dans un marqueur visible seulement pour `one`
- **THEN** le chargement échoue avec une erreur qui nomme l'élément et `two`

### Requirement: Valeurs fixes pendant la vie de l'écran

Le moteur SHALL fixer les valeurs avant la commande d'ouverture et la première image, et ne plus les changer jusqu'à la fermeture. Le résultat MUST ne pas dépendre de la cadence d'affichage. Deux écrans ouverts depuis le même asset gardent chacun leurs valeurs.

#### Scenario: Cadences différentes

- **WHEN** le même écran s'ouvre avec la même valeur à 30, 60 et 144 images par seconde
- **THEN** la première image montre les mêmes éléments dans les trois cas

#### Scenario: Deux écrans du même asset

- **WHEN** `Buttons` est ouvert avec `one`, puis une seconde fois par-dessus avec `two`
- **THEN** le premier garde `one` et le second garde `two`

### Requirement: Mémoire propre à chaque jeu de valeurs

Un écran avec `remember_state` SHALL retrouver le focus et les états laissés par la dernière ouverture faite avec les mêmes valeurs de paramètres.

#### Scenario: Deux joueurs

- **WHEN** l'écran ouvert avec `one` est fermé sur `rowB`, puis ouvert avec `two` pour la première fois
- **THEN** le focus va à `default_focus`, et une nouvelle ouverture avec `one` le rend à `rowB`
