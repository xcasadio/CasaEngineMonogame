# held-flipbook-image Specification

## Purpose

Montrer et tenir une image nommée d'un flipbook de texture d'un modèle à squelette, puis reprendre sa suite, depuis le jeu et une cutscene ; régler ces flipbooks dans un asset partagé.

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

Le moteur SHALL accepter un flipbook sans `frames` quand il déclare au moins une image, et SHALL refuser un flipbook qui n'a ni l'un ni l'autre. Sans image tenue, un flipbook sans suite SHALL laisser voir la texture du modèle. Il SHALL ne pas jouer, ne rendre aucune image de suite (-1) et ne tirer aucun nombre du générateur du composant.

Source : ADR-0610

#### Scenario: Bouche sans suite

- **WHEN** le flipbook de la bouche n'a que des images et qu'aucune n'est tenue
- **THEN** la bouche est celle de la texture du modèle

#### Scenario: Clignement inchangé

- **WHEN** un flipbook sans suite est ajouté, avant ou après les autres, à un composant dont la graine est fixée
- **THEN** les attentes des autres flipbooks restent les mêmes

#### Scenario: Reprendre sans suite

- **WHEN** `PlayTextureFlipbook` est appelé sur un flipbook sans suite qui tient une image
- **THEN** l'image est retirée, la texture du modèle est montrée et `IsTextureFlipbookPlaying` reste faux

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

#### Scenario: Suite arrêtée avant d'être couverte

- **WHEN** une suite arrêtée est couverte par une image, puis `PlayTextureFlipbook` est appelé
- **THEN** la suite démarre de l'image où elle était arrêtée

### Requirement: Remplacer la liste des flipbooks

`SetTextureFlipbooks` SHALL remplacer toute la liste d'un composant et montrer la nouvelle sans attendre une mise à jour du monde. Un nom de texture que le modèle n'a pas SHALL être refusé avant tout changement, par une erreur qui nomme le composant et la texture. Les états de lecture repartent et aucune image n'est tenue.

Source : ADR-0610

#### Scenario: Monde sans mise à jour

- **WHEN** la liste est remplacée dans un monde qui n'est pas mis à jour
- **THEN** l'image dessinée ensuite montre la nouvelle liste

#### Scenario: Texture inconnue

- **WHEN** la nouvelle liste vise une texture que le modèle n'a pas
- **THEN** l'appel échoue et l'ancienne liste reste en place

### Requirement: Modèle rechargé

Quand le modèle d'un composant est rechargé ou changé, le moteur SHALL garder l'image tenue et le temps de chaque suite, et SHALL refaire le lien avec les maillages du nouveau modèle.

Source : ADR-0610

#### Scenario: Réimport pendant une image tenue

- **WHEN** un modèle qui tient `surprised` est réimporté avec les mêmes noms de matériau
- **THEN** il montre toujours `surprised`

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

#### Scenario: Flipbook ou image non déclarés

- **WHEN** le composant ne déclare pas de flipbook pour `texture`, ou pas d'image de ce nom
- **THEN** la pièce échoue et la cause nomme l'entité, la texture et l'image

#### Scenario: Modèle sans la texture visée

- **WHEN** l'asset cité déclare `Mouth` et l'image `open`, que le modèle n'a pas de matériau `Mouth`, et que l'action demande `open`
- **THEN** l'action réussit, rien ne change à l'écran et la pièce continue

### Requirement: Image après la cutscene

L'image tenue par une cutscene SHALL rester quand la pièce finit, échoue, est arrêtée ou quittée par `ExitOnInput`. Dans l'aperçu de l'éditeur, aller à un instant SHALL montrer l'image que la pièce donne à cet instant.

Source : ADR-0610

#### Scenario: Cutscene sautée

- **WHEN** une pièce a montré `surprised` et que le joueur la saute avant la reprise
- **THEN** l'image reste, jusqu'à ce que le jeu reprenne la suite

#### Scenario: Deux cutscenes

- **WHEN** deux pièces tiennent chacune une image du même flipbook, puis que la première finit
- **THEN** l'image de la dernière action exécutée reste montrée

#### Scenario: Retour en arrière dans l'aperçu

- **WHEN** l'aperçu revient à un instant qui précède l'action
- **THEN** le flipbook n'a pas d'image tenue

### Requirement: Image dessinée avec son pas

Quand le modèle ou le directeur de la cutscene est dessiné sur une horloge de rendu, le moteur SHALL dessiner un changement d'image tenue avec le pas où il a lieu, comme la pose et les valeurs de matériau de ce pas. La suite SHALL garder sa cadence actuelle.

Source : ADR-0610

#### Scenario: Visage et geste du même pas

- **WHEN** une cutscene pilotée par le jeu change l'image et lance un geste au même pas
- **THEN** la nouvelle image et la première pose du geste apparaissent sur la même image dessinée

#### Scenario: Fondu et image

- **WHEN** une cutscene fond un modèle et change son image au même pas
- **THEN** l'opacité et l'image de ce pas sont dessinées ensemble, dans la couleur et dans l'ombre

#### Scenario: Dernier pas

- **WHEN** l'image change au dernier pas et qu'aucun autre ne suit
- **THEN** la nouvelle image finit par être dessinée

### Requirement: Flipbooks partagés par un asset

Un composant SHALL pouvoir citer un asset `.textureFlipbooks` qui porte sa liste de flipbooks, au même format. Une référence et une liste ensemble SHALL être refusées au chargement. Une liste écrite dans un monde SHALL rester lue et enregistrée comme avant. La graine SHALL rester au composant.

Source : ADR-0611

#### Scenario: Correction en un seul endroit

- **WHEN** deux mondes citent le même asset et que l'auteur y déplace l'image `closed`
- **THEN** les deux mondes montrent la nouvelle case, et leurs fichiers n'ont pas changé

#### Scenario: Asset introuvable

- **WHEN** un composant cite un asset absent du projet
- **THEN** l'erreur nomme l'entité et l'identifiant

### Requirement: Texture absente d'un modèle qui cite un asset

Un flipbook d'asset dont le modèle n'a pas la texture SHALL ne rien montrer sur ce modèle, sans avertissement, et les autres flipbooks SHALL agir normalement. Quand le modèle n'a aucune des textures de l'asset, le moteur SHALL écrire un avertissement qui nomme l'asset et l'entité.

Source : ADR-0611

#### Scenario: Modèle sans bouche

- **WHEN** l'asset a un flipbook pour `Eyes` et un pour `Mouth`, et que le modèle n'a pas de matériau `Mouth`
- **THEN** le monde s'ouvre, les yeux clignent et aucun avertissement n'est écrit

#### Scenario: Aucune texture commune

- **WHEN** le modèle n'a ni matériau `Eyes`, ni matériau `Mouth`
- **THEN** le monde s'ouvre et un avertissement nomme l'asset et l'entité

### Requirement: Édition d'un asset de flipbooks

Le document de l'asset SHALL montrer et modifier, pour chaque flipbook, sa texture, sa région, sa suite, son mode, son attente, son démarrage et ses images. Tout champ de l'asset montré SHALL être enregistré. Chaque changement SHALL être une entrée d'historique. Une valeur refusée SHALL ne pas être appliquée, et sa cause SHALL être affichée.

Source : ADR-0611

#### Scenario: Ajouter une image

- **WHEN** l'auteur ajoute l'image `sleepy`, enregistre et rouvre l'asset
- **THEN** l'image est là, avec son rectangle

#### Scenario: Attente saisie dans les deux ordres

- **WHEN** l'attente vaut 0 et 0, et que l'auteur écrit un minimum de 2
- **THEN** le maximum passe à 2

#### Scenario: Dernière image

- **WHEN** l'auteur retire la seule image d'un flipbook
- **THEN** le retrait est refusé avec sa cause

#### Scenario: Annuler

- **WHEN** l'auteur change un rectangle puis annule
- **THEN** la liste des flipbooks est celle d'avant

### Requirement: Aperçu d'un asset de flipbooks

Le document SHALL montrer une vignette par image, découpée dans la texture d'un modèle d'aperçu, et signaler un rectangle hors de cette texture. Le choix de ce modèle SHALL être un état de l'onglet, non enregistré. Un nom de texture absent du modèle d'aperçu SHALL être gardé et marqué `(missing)`.

Source : ADR-0611

#### Scenario: Ouvert depuis un modèle

- **WHEN** l'auteur ouvre l'asset depuis l'inspecteur d'un personnage
- **THEN** les vignettes viennent de la texture de ce personnage

### Requirement: Flipbooks dans l'inspecteur du modèle

L'inspecteur d'un modèle à squelette SHALL montrer et enregistrer l'asset cité et la graine, et SHALL pouvoir changer en asset une liste écrite dans le monde. Choisir un asset SHALL retirer la liste du composant dans la même entrée d'historique. Le monde enregistré SHALL ne jamais porter la référence et la liste ensemble.

Source : ADR-0611

#### Scenario: Asset choisi à la place d'une liste

- **WHEN** l'auteur choisit un asset sur un modèle qui a sa liste, enregistre et rouvre le monde
- **THEN** le monde s'ouvre et le modèle joue les flipbooks de l'asset

#### Scenario: Choix annulé

- **WHEN** l'auteur annule ce choix
- **THEN** la référence est retirée et la liste du composant est de retour

#### Scenario: Image absente dans une cutscene

- **WHEN** une action cite une image que le modèle de l'aperçu n'a pas
- **THEN** la valeur est gardée et marquée `(missing)`

### Requirement: Asset enregistré pris en compte partout

Quand l'auteur enregistre un asset de flipbooks, l'éditeur SHALL remplacer l'instance que garde le gestionnaire d'assets, puis mettre à jour les modèles des mondes ouverts qui le citent, hors Play. Tout chargement suivant SHALL recevoir la nouvelle liste. Une modification non enregistrée SHALL n'atteindre aucun monde.

Source : ADR-0611

#### Scenario: Monde ouvert

- **WHEN** l'auteur enregistre un asset cité par un modèle du monde ouvert
- **THEN** le modèle montre la nouvelle liste sans recharger le monde

#### Scenario: Monde ouvert ensuite

- **WHEN** un premier monde tient encore l'asset, que l'auteur l'enregistre, puis ouvre un second monde qui le cite
- **THEN** le second monde montre la nouvelle liste
