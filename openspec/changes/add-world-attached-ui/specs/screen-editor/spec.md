# screen-editor Specification Delta

## ADDED Requirements

### Requirement: Aperçu des éléments attachés au monde

L'éditeur SHALL montrer dans l'aperçu chaque élément de `world_attachments` à son point d'essai `preview_point`, avec le même pivot, le même décalage et les mêmes bornes que dans le jeu. La sélection dans l'aperçu SHALL utiliser la place montrée de l'élément et de ses enfants.

#### Scenario: Élément caché dans le document

- **WHEN** l'aperçu montre un écran dont un élément attaché est `Hidden`
- **THEN** l'élément est visible, son pivot sur le point d'essai décalé

#### Scenario: Autre résolution d'aperçu

- **WHEN** l'auteur change la résolution de l'aperçu
- **THEN** l'élément est replacé dans les nouvelles bornes

#### Scenario: Zoom de l'aperçu

- **WHEN** l'auteur change le zoom et clique sur l'élément attaché
- **THEN** l'élément reste sur le même point de l'écran prévisualisé, et le clic le choisit

#### Scenario: Glissement

- **WHEN** l'auteur fait glisser un élément attaché dans l'aperçu
- **THEN** ni l'élément ni le document ne changent

#### Scenario: Point d'essai mal formé

- **WHEN** `preview_point` est hors de 0 à 1 ou du mauvais type
- **THEN** l'éditeur le signale et montre l'élément au centre

### Requirement: Réglage des attaches au monde

L'éditeur SHALL permettre d'ajouter, de régler et de retirer l'attache de l'élément choisi dans l'inspecteur, avec annulation. L'enregistrement SHALL écrire le `.uiscreen` seulement quand ses attaches ont changé, SHALL n'y changer que `world_attachments`, et SHALL échouer sans rien écrire quand l'enveloppe a une erreur de format.

#### Scenario: Réglage annulé

- **WHEN** l'auteur change le décalage d'une attache puis annule
- **THEN** l'aperçu et l'inspecteur reprennent l'ancien décalage

#### Scenario: Seul le XAML a changé

- **WHEN** l'auteur change une propriété du document et enregistre
- **THEN** le `.uiscreen` n'est pas réécrit

#### Scenario: Enveloppe en erreur

- **WHEN** l'enveloppe a un champ mal formé et que l'auteur enregistre une attache changée
- **THEN** l'enregistrement échoue avec un message qui nomme le champ, et les deux fichiers sont intacts

#### Scenario: Enveloppe changée par un autre programme

- **WHEN** un autre programme a changé un autre champ du `.uiscreen`, et que l'auteur accepte d'enregistrer une attache changée
- **THEN** le `.uiscreen` porte la nouvelle attache et garde le champ changé par l'autre programme

#### Scenario: Attache ajoutée par un autre programme

- **WHEN** un autre programme a ajouté une attache, que l'éditeur n'en a changé aucune, et que l'auteur accepte d'enregistrer
- **THEN** le document prend cette attache, et les enregistrements et les annulations suivants la gardent

#### Scenario: Deux entrées du même élément

- **WHEN** un renommage annulé ou rétabli reprend un nom qu'une entrée d'un autre programme porte, ou qu'un `.uiscreen` nomme deux fois un élément
- **THEN** l'enregistrement n'écrit qu'une entrée par élément

#### Scenario: Enregistrement par l'éditeur

- **WHEN** l'éditeur vient d'écrire le `.uiscreen`
- **THEN** l'écran n'est pas rechargé et son historique est conservé

#### Scenario: Second fichier refusé

- **WHEN** le `.uiscreen` est écrit et que l'écriture du XAML échoue
- **THEN** l'écran reste modifié et le message nomme le XAML

#### Scenario: Nœud attaché renommé

- **WHEN** l'auteur renomme un nœud attaché, puis annule
- **THEN** `element` suit le nouveau nom, puis reprend l'ancien

#### Scenario: Nom déjà porté par une attache

- **WHEN** l'auteur renomme un autre nœud avec le nom d'un nœud attaché
- **THEN** le renommage est refusé avec la raison ; une entrée sans nœud revient au nœud renommé avec son nom, et un nœud collé, dupliqué ou ajouté ne reçoit pas ce nom

#### Scenario: Nœud attaché coupé puis collé

- **WHEN** l'auteur coupe un nœud attaché puis le colle
- **THEN** le nœud collé est attaché avec les mêmes réglages, sous le nom qu'il reçoit, et annuler retire l'attache

#### Scenario: Nœud attaché supprimé

- **WHEN** l'auteur supprime un nœud attaché, puis annule
- **THEN** l'attache est retirée, puis rétablie
