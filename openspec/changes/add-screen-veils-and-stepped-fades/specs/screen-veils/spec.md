## ADDED Requirements

### Requirement: Fondu au pas de l'horloge du jeu

Le moteur SHALL accepter FadeScreen, sous toutes ses formes, sur un directeur dont le jeu avance l'horloge. Pour une durée de F pas, le pas k de l'action SHALL poser l'avancée k / F, le pas F la cible exacte, et l'action suivante SHALL partir au pas F + 1. Une durée nulle SHALL poser la cible et laisser partir l'action suivante au même pas. Rien ne SHALL bouger entre deux pas.

#### Scenario: Valeurs exactes

- **WHEN** un FadeScreen du noir au blanc de 0,2 seconde joue à 10 pas par seconde
- **THEN** le premier pas montre la moitié du chemin, le deuxième le blanc exact, et l'action suivante part au troisième

#### Scenario: Pas retenu

- **WHEN** le jeu dessine plusieurs images sans avancer le directeur
- **THEN** le voile garde la même valeur

#### Scenario: Image de dégradé

- **WHEN** un FadeScreen avec une image de dégradé joue sur l'horloge du jeu
- **THEN** l'avancée du dégradé suit les pas, et l'image est rendue à la fin de l'action

#### Scenario: Sans service d'écran

- **WHEN** aucun service d'écran n'existe
- **THEN** l'action dure le même nombre de pas

### Requirement: Fondu arrêté

Le moteur SHALL poser aussitôt la cible d'un fondu inachevé quand sa lecture se termine, échoue, est arrêtée ou remplacée, et quand le monde est vidé. Cette pose SHALL précéder la première pose d'une lecture de remplacement.

#### Scenario: Lecture remplacée

- **WHEN** une cutscene remplace celle qui joue un fondu, et commence elle aussi par un fondu
- **THEN** la cible de l'ancien est posée d'abord, puis la première valeur du nouveau reste à l'écran

### Requirement: Voiles indépendants

Le moteur SHALL permettre plusieurs voiles simultanés, chacun avec sa couleur, son opacité, son mélange, sa couche, son ordre et son dégradé, en plus du voile principal. Deux voiles de même ordre SHALL se dessiner dans l'ordre de leur création. L'opacité SHALL pondérer l'effet du voile dans les trois mélanges. Un voile SHALL couvrir exactement le rectangle de sa vue, sous toute caméra.

#### Scenario: Éclair sur un voile tenu

- **WHEN** un voile coloré est tenu et qu'un second, additif, s'allume puis s'éteint
- **THEN** l'éclair s'ajoute au voile tenu, qui reste inchangé après lui

#### Scenario: Sous l'interface

- **WHEN** un voile est `below_ui` sous une caméra perspective
- **THEN** il couvre la scène et l'interface se dessine par-dessus

### Requirement: Élément screen_veil

Le format `.vfx` SHALL accepter un élément `screen_veil` avec `blend`, `layer`, `sort_order`, un dégradé optionnel et les pistes `color` (obligatoire), `opacity`, `coverage` et `visible`. Le voile SHALL exister du début à la fin de l'élément et disparaître à un arrêt. Un fichier sans cet élément SHALL être réécrit à l'identique.

#### Scenario: Trois éclairs

- **WHEN** la piste `opacity` alterne 1 et 0 trois fois, en paliers
- **THEN** l'écran s'éclaire trois fois, aux instants des clés

#### Scenario: Avancée sans dégradé

- **WHEN** un `screen_veil` porte une piste `coverage` sans `mask`
- **THEN** la validation produit une erreur qui nomme l'élément

#### Scenario: Temps de rendu

- **WHEN** l'effet joue sur un directeur muni d'une horloge de rendu
- **THEN** le voile du pas k est dessiné avec les poses du pas k

### Requirement: Voiles dans l'éditeur

L'éditeur SHALL permettre d'ajouter, de régler, d'annuler, d'enregistrer et de prévisualiser un `screen_veil`. L'aperçu SHALL couvrir seulement l'image de l'aperçu.

#### Scenario: Aperçu

- **WHEN** l'aperçu joue un effet avec un voile opaque
- **THEN** l'image de l'aperçu est couverte, et les panneaux de l'éditeur ne changent pas
