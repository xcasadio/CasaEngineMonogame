# held-flipbook-image Specification

## Purpose

Montrer et tenir une image nommée d'un flipbook de texture d'un modèle à squelette, puis reprendre sa suite : depuis le jeu, une cutscene et l'éditeur.

## ADDED Requirements

### Requirement: Images nommées d'un flipbook

Le moteur SHALL lire dans un flipbook une liste facultative `images`, dont chaque entrée a un `name` non vide, unique dans ce flipbook et comparé exactement, et un `rect` de la taille de `source`. Une donnée invalide SHALL faire échouer le chargement avec une erreur qui nomme le composant, la texture et la clé. Un flipbook sans `images` SHALL être lu, joué et enregistré comme avant.

Source : ADR-0610

#### Scenario: Images lues et enregistrées

- **WHEN** un flipbook déclare les images `closed` et `surprised`, puis le monde est enregistré et relu
- **THEN** les deux images ont le même nom, le même rectangle et le même ordre

#### Scenario: Nom en double

- **WHEN** deux images d'un même flipbook s'appellent `closed`
- **THEN** le chargement échoue et l'erreur nomme le composant, la texture et `images`

#### Scenario: Fichier existant

- **WHEN** un monde dont les flipbooks n'ont pas d'`images` est ouvert puis enregistré
- **THEN** son fichier est identique

### Requirement: Flipbook sans suite

Le moteur SHALL accepter un flipbook sans `frames` quand il déclare au moins une image, et SHALL refuser un flipbook qui n'a ni l'un ni l'autre. Sans image tenue, un flipbook sans suite SHALL laisser voir la texture du modèle. Il SHALL ne tirer aucun nombre du générateur du composant.

Source : ADR-0610

#### Scenario: Bouche sans suite

- **WHEN** le flipbook de la bouche n'a que des images et qu'aucune n'est tenue
- **THEN** la bouche est celle de la texture du modèle

#### Scenario: Clignement inchangé

- **WHEN** un flipbook sans suite est ajouté à un composant dont la graine est fixée
- **THEN** les attentes des autres flipbooks restent les mêmes

### Requirement: Tenir une image

Le moteur SHALL montrer l'image nommée dès l'appel de `ShowTextureFlipbookImage` et la tenir jusqu'à une autre image, `PlayTextureFlipbook` ou `RestartTextureFlipbook`. Tant qu'elle est tenue, la suite SHALL ne pas avancer et ne rien tirer. L'image SHALL valoir pour ce flipbook de ce composant seulement, dans la couleur, la profondeur et l'ombre.

Source : ADR-0610

#### Scenario: Yeux et bouche

- **WHEN** un modèle a un flipbook pour les yeux et un pour la bouche, et que le jeu tient une image de la bouche
- **THEN** la bouche montre cette image et les yeux continuent de cligner

#### Scenario: Deux personnages

- **WHEN** deux entités partagent un modèle et qu'une seule tient une image
- **THEN** l'autre continue sa suite

#### Scenario: Image vide

- **WHEN** l'image tenue désigne des texels transparents d'un matériau découpé
- **THEN** la région n'est dessinée ni dans la couleur, ni dans l'ombre

#### Scenario: Pause

- **WHEN** l'échelle de temps du monde est 0
- **THEN** l'image tenue reste montrée

### Requirement: Reprendre la suite

Le moteur SHALL, sur `PlayTextureFlipbook`, retirer l'image tenue et reprendre la suite à l'image, au temps et à l'attente qu'elle avait. `RestartTextureFlipbook` SHALL retirer l'image et ramener la première image de la suite avec une nouvelle attente, sans changer si la suite joue. `StopTextureFlipbook` SHALL laisser l'image tenue.

Source : ADR-0610

#### Scenario: Reprise désynchronisée

- **WHEN** deux personnages aux attentes différentes tiennent une image, puis reprennent au même instant par `PlayTextureFlipbook`
- **THEN** chacun finit sa propre attente

#### Scenario: Recommencer une suite qui jouait

- **WHEN** une suite qui jouait est couverte par une image, puis `RestartTextureFlipbook` est appelé
- **THEN** la suite joue depuis sa première image

### Requirement: Image introuvable

Le moteur SHALL refuser un nom d'image inconnu par une erreur qui donne le composant, l'entité, la texture, le nom demandé et les noms connus, et SHALL laisser l'image montrée inchangée.

Source : ADR-0610

#### Scenario: Nom inconnu

- **WHEN** le jeu demande l'image `angry`, que le flipbook ne déclare pas
- **THEN** l'appel échoue, l'erreur liste les images déclarées et la suite continue

### Requirement: Action SetTextureFlipbook

Le moteur SHALL reconnaître, en plus des types de l'exigence « Jeu d'actions reconnues », l'action instantanée `SetTextureFlipbook`, avec `entity` (nom ou `$role`), `texture`, et soit `image`, soit `play` à vrai. La validation SHALL refuser un champ obligatoire vide, et `image` et `play` absents ou donnés ensemble.

Source : ADR-0610

#### Scenario: Montrer une image par un rôle

- **WHEN** l'action `{ "entity": "$hero", "texture": "Eyes", "image": "surprised" }` s'exécute
- **THEN** l'entité liée à `hero` tient l'image `surprised`, et l'action suivante s'exécute dans la même mise à jour

#### Scenario: Ni image ni reprise

- **WHEN** l'action n'a ni `image` ni `play`
- **THEN** la validation produit une erreur

#### Scenario: Flipbook ou image absents du modèle

- **WHEN** le modèle n'a pas de flipbook pour `texture`, ou pas d'image de ce nom
- **THEN** la pièce échoue et la cause nomme l'entité, la texture et l'image

### Requirement: Image après la cutscene

L'image tenue par une cutscene SHALL rester quand la pièce finit, échoue, est arrêtée ou quittée par `ExitOnInput`. Dans l'aperçu de l'éditeur, aller à un instant SHALL montrer l'image que la pièce donne à cet instant.

Source : ADR-0610

#### Scenario: Cutscene sautée

- **WHEN** une pièce a montré `surprised` et que le joueur la saute avant la reprise
- **THEN** l'image reste, jusqu'à ce que le jeu reprenne la suite

#### Scenario: Retour en arrière dans l'aperçu

- **WHEN** l'aperçu revient à un instant qui précède l'action
- **THEN** le flipbook n'a pas d'image tenue

### Requirement: Image dessinée avec son pas

Quand le modèle ou le directeur de la cutscene est dessiné sur une horloge de rendu, le moteur SHALL dessiner un changement d'image tenue avec le pas où il a lieu, comme la pose et les valeurs de matériau de ce pas. La suite SHALL garder sa cadence actuelle.

Source : ADR-0610

#### Scenario: Visage et geste du même pas

- **WHEN** une cutscene pilotée par le jeu change l'image et lance un geste au même pas
- **THEN** la nouvelle image et la première pose du geste apparaissent sur la même image dessinée

### Requirement: Édition des flipbooks

L'inspecteur d'un modèle à squelette SHALL montrer et modifier la graine et, pour chaque flipbook, sa texture, sa région, sa suite, son mode, son attente, son démarrage et ses images, avec une vignette par image. Tout champ montré SHALL être enregistré. Chaque changement SHALL être une entrée d'historique, et une valeur refusée SHALL ne pas être appliquée.

Source : ADR-0610

#### Scenario: Ajouter une image

- **WHEN** l'auteur ajoute l'image `sleepy`, enregistre et rouvre le monde
- **THEN** l'image est là, avec son rectangle et sa vignette

#### Scenario: Annuler

- **WHEN** l'auteur change un rectangle puis annule
- **THEN** la liste des flipbooks est celle d'avant

#### Scenario: Image absente dans une cutscene

- **WHEN** une action cite une image que le modèle de l'aperçu n'a pas
- **THEN** la valeur est gardée et marquée `(missing)`
