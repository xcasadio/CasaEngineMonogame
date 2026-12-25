# Spec Delta

## Purpose

Décrire ce qu'un enregistrement de l'éditeur garde, annonce ou refuse quand le fichier qu'il remplace contient des données que l'éditeur ne connaît pas.

## ADDED Requirements

### Requirement: Une clé inconnue est gardée à sa place

L'éditeur SHALL garder, dans tout fichier d'asset, de catalogue ou de projet qu'il enregistre, chaque clé qu'il ne connaît pas, à la racine, dans un objet ou dans un élément de liste, avec sa valeur et à sa place. Le jeu MUST NOT garder ces données.

#### Scenario: Clé inconnue dans un composant

- **WHEN** un composant d'un monde porte la clé inconnue `note` après `name`, et que l'auteur déplace l'entité puis enregistre
- **THEN** le fichier contient la nouvelle position et la clé `note`, avec sa valeur, toujours après `name`

#### Scenario: Fichier sans donnée inconnue

- **WHEN** un fichier que l'éditeur a lui-même écrit est modifié puis enregistré
- **THEN** ses octets sont ceux que l'éditeur écrivait avant ce changement

#### Scenario: Valeur effacée par l'auteur

- **WHEN** l'auteur remet à sa valeur par défaut une propriété que l'éditeur n'écrit pas par défaut, puis enregistre
- **THEN** la clé disparaît du fichier

### Requirement: Une valeur que le chargeur a réécrite garde son texte

L'éditeur SHALL laisser dans le fichier une valeur connue que le chargeur a refusée ou remplacée, tant que l'auteur ne modifie pas cette valeur. Les valeurs d'un fichier d'une version plus ancienne SHALL suivre la conversion de son format.

#### Scenario: Valeur refusée et non modifiée

- **WHEN** un élément d'effet porte une valeur d'énumération inconnue, remplacée au chargement, et que l'auteur modifie une autre propriété puis enregistre
- **THEN** la valeur d'origine est toujours dans le fichier

#### Scenario: Valeur refusée puis modifiée

- **WHEN** l'auteur choisit une autre valeur pour cette propriété puis enregistre
- **THEN** le fichier contient la valeur choisie

### Requirement: Un nom retiré ne revient pas

L'éditeur SHALL retirer du fichier une clé retirée exprès du format, ou l'ancien nom d'une clé convertie, là où ce format la lisait.

#### Scenario: Ancien nom de la position

- **WHEN** un composant porte l'ancienne clé `coordinates`, et que l'auteur le déplace puis enregistre
- **THEN** le fichier contient `local_transform` avec la nouvelle position, sans `coordinates`

### Requirement: Une donnée gardée ne change pas ce que lit le moteur

L'éditeur SHALL relire le document avant de l'écrire quand il y a gardé une donnée, et MUST NOT écrire en silence un document que le moteur lirait autrement que ce que montre l'éditeur.

#### Scenario: Donnée gardée lue par le moteur

- **WHEN** une donnée gardée change ce que le chargeur relit
- **THEN** elle est annoncée comme une perte avant l'écriture

### Requirement: Les données suivent leur élément

L'éditeur SHALL rendre les données inconnues d'un élément de liste à ce même élément après un déplacement, une modification, une annulation ou un rétablissement. La copie d'une entité ou d'un composant SHALL porter les mêmes données que l'original. Un élément effacé SHALL emporter les siennes, et le journal SHALL les nommer.

#### Scenario: Élément déplacé

- **WHEN** l'auteur change l'ordre des émetteurs d'un effet dont un seul porte une clé inconnue, puis enregistre
- **THEN** la clé est dans le même émetteur, à sa nouvelle place

#### Scenario: Entité dupliquée

- **WHEN** l'auteur duplique une entité dont un composant porte une clé inconnue, puis enregistre
- **THEN** les deux entités portent la clé

#### Scenario: Effacement annulé après un enregistrement

- **WHEN** l'auteur efface une entité qui porte une clé inconnue, enregistre, annule l'effacement, puis enregistre
- **THEN** l'entité est dans le fichier avec sa clé inconnue

### Requirement: Un script annonce les clés qu'il n'écrit pas

L'éditeur SHALL garder les clés de l'état d'un script, ou d'un composant de jeu, que son code n'écrit pas, et SHALL les nommer dans un avertissement du journal.

#### Scenario: Script qui lit une clé sans l'écrire

- **WHEN** un script lit `speed` sans l'écrire, et que l'auteur enregistre le monde ouvert dans l'éditeur
- **THEN** `speed` garde sa valeur dans le fichier et un avertissement nomme le script et la clé

### Requirement: Une perte inévitable est dite avant l'écriture

Quand une donnée du fichier ne peut pas être gardée, l'éditeur SHALL demander avant d'écrire, en nommant le fichier, l'élément et la clé. Sans personne devant l'écran, il SHALL refuser l'enregistrement avec une erreur et MUST NOT modifier le fichier.

#### Scenario: Refus de l'auteur

- **WHEN** l'auteur change le type d'un élément qui porte une clé inconnue, enregistre, et répond Non
- **THEN** le fichier ne change pas et le document reste modifié

#### Scenario: Enregistrement à distance

- **WHEN** `project.save` rencontre la même perte
- **THEN** le fichier ne change pas et la réponse est une erreur qui nomme le document

### Requirement: Une action de cutscene de type inconnu reste intacte

L'éditeur SHALL enregistrer une cutscene qui contient une action de type inconnu en gardant cette action telle qu'elle est dans le fichier. Il SHALL refuser de copier une telle action.

#### Scenario: Autre action modifiée

- **WHEN** l'auteur modifie une action connue d'une cutscene qui contient aussi une action de type inconnu, puis enregistre
- **THEN** l'action inconnue garde toutes ses clés

### Requirement: Un nouveau format ne peut pas perdre une clé sans le montrer

Le dépôt SHALL porter un test qui ajoute une clé inconnue à chaque objet d'un exemple de chaque format, composant, action de cutscene et élément d'effet, et qui échoue si l'enregistrement en perd une.

#### Scenario: Nouveau format sans exemple

- **WHEN** un format est ajouté à la table des formats sans exemple pour le test
- **THEN** le test échoue en nommant ce format
