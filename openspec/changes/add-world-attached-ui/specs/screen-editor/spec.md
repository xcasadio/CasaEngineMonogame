# screen-editor Specification Delta

## ADDED Requirements

### Requirement: Aperçu des éléments attachés au monde

L'éditeur SHALL montrer dans l'aperçu chaque élément de `world_attachments` à son point d'essai `preview_point`, avec le même pivot, le même décalage et les mêmes bornes que dans le jeu.

#### Scenario: Élément caché dans le document

- **WHEN** l'aperçu montre un écran dont un élément attaché est `Hidden`
- **THEN** l'élément est visible, son pivot sur le point d'essai décalé

#### Scenario: Autre résolution d'aperçu

- **WHEN** l'auteur change la résolution de l'aperçu
- **THEN** l'élément est replacé dans les nouvelles bornes

### Requirement: Réglage des attaches au monde

L'éditeur SHALL permettre d'ajouter, de régler et de retirer l'attache de l'élément choisi dans l'inspecteur, avec annulation. L'enregistrement SHALL écrire le `.uiscreen` seulement quand ses attaches ont changé, et SHALL échouer sans rien écrire quand l'enveloppe a une erreur de format.

#### Scenario: Réglage annulé

- **WHEN** l'auteur change le décalage d'une attache puis annule
- **THEN** l'aperçu et l'inspecteur reprennent l'ancien décalage

#### Scenario: Seul le XAML a changé

- **WHEN** l'auteur change une propriété du document et enregistre
- **THEN** le `.uiscreen` n'est pas réécrit

#### Scenario: Enveloppe en erreur

- **WHEN** l'enveloppe a un champ mal formé et que l'auteur enregistre une attache changée
- **THEN** l'enregistrement échoue avec un message qui nomme le champ, et le fichier est intact
