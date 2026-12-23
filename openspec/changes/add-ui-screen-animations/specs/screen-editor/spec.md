## MODIFIED Requirements

### Requirement: Champs d'écran piloté par les données conservés

L'éditeur SHALL écrire dans le `.uiscreen` les champs d'un écran piloté par les données (`ui_commands`, avec les actions de type inconnu réécrites telles quelles, `ui_animations` et `input_commands`) lorsqu'ils sont présents, et SHALL toujours écrire `theme_name`, `preview_resolution` et `resource_files`.

Source : `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:627`, `docs/editor/ui-screen-editor/screen-authoring-conventions.md`

#### Scenario: Écran avec commandes

- **WHEN** un écran portant `ui_commands` est enregistré
- **THEN** le `.uiscreen` écrit contient encore le tableau `ui_commands`

#### Scenario: Écran avec animations et commandes d'entrée

- **WHEN** un écran portant `ui_animations` et `input_commands` est ouvert puis enregistré dans l'éditeur
- **THEN** le `.uiscreen` écrit contient les deux tableaux, avec les mêmes animations, les mêmes noms, les mêmes commandes de fin et les mêmes liaisons d'entrée

#### Scenario: Écran sans animations

- **WHEN** un écran qui ne porte ni `ui_animations` ni `input_commands` est enregistré
- **THEN** le `.uiscreen` écrit ne contient aucun des deux champs

## ADDED Requirements

### Requirement: Lecture des animations dans l'aperçu

L'éditeur SHALL proposer, dans l'aperçu d'un écran qui déclare `ui_animations`, le choix d'une animation, sa lecture et sa remise à zéro. La lecture fait avancer l'animation avec le temps écoulé, sans lancer sa commande de fin. La remise à zéro arrête l'animation et rend aux éléments leurs valeurs du document.

#### Scenario: Lecture

- **WHEN** l'auteur choisit l'animation `intro` dans l'aperçu et la lance
- **THEN** l'aperçu joue `intro` à sa durée réelle, et aucune commande de l'écran n'est exécutée

#### Scenario: Remise à zéro

- **WHEN** l'auteur remet à zéro une animation pendant ou après sa lecture
- **THEN** les éléments animés reprennent les valeurs que déclare le document

#### Scenario: Animation invalide

- **WHEN** une animation du document vise un élément absent du XAML
- **THEN** l'aperçu signale l'erreur en nommant l'animation, et ne propose pas de la lire
