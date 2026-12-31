# timeline-transport Specification

## Purpose

Décrit la barre de lecture commune des timelines de l'éditeur, ses touches, et la façon dont une timeline se montre avec son document.

## Requirements

### Requirement: Une seule barre de lecture

Les timelines de la cutscene, de l'animation 2D, de l'effet visuel, des particules et du clip de squelette SHALL montrer la même barre au-dessus de la règle, dans le même ordre : début, image précédente, lecture ou pause, image suivante, fin, boucle, temps, unité, durée, vitesse, état. Le viewport et l'Inspector de ces documents MUST NOT montrer un deuxième bouton pour ces actions.

#### Scenario: Ouvrir des particules

- **WHEN** l'utilisateur ouvre un effet de particules
- **THEN** la barre est dans sa timeline, et le viewport ne garde que le cadrage

#### Scenario: Aucun document

- **WHEN** la timeline n'a pas de document, ou son aperçu ne peut pas être lu
- **THEN** les boutons sont grisés et la barre dit pourquoi

### Requirement: Lire et se déplacer

Lecture SHALL reprendre au temps actuel, et repartir de 0 si la fin est atteinte. Début et Fin SHALL mettre en pause à 0 et à la fin ; Fin SHALL être grisé quand l'aperçu n'a pas de fin. Image précédente et image suivante SHALL mettre en pause et se déplacer d'une image : 1/60 s pour la cutscene et le clip, un pas de simulation pour l'effet et les particules, la clé voisine pour l'animation 2D. Glisser dans la règle SHALL montrer le temps choisi.

#### Scenario: Reprendre

- **WHEN** l'utilisateur met en pause à 0,5 s puis lance la lecture
- **THEN** la lecture reprend à 0,5 s

#### Scenario: Relire après la fin

- **WHEN** l'aperçu est à sa fin et l'utilisateur lance la lecture
- **THEN** il repart de 0

#### Scenario: Reculer dans des particules

- **WHEN** l'utilisateur demande l'image précédente au pas 12
- **THEN** l'aperçu rejoue jusqu'au pas 11 et reste en pause

### Requirement: Temps modifiable

Le champ de temps SHALL montrer le temps actuel, en secondes ou en images selon l'unité choisie. Entrée SHALL aller au temps tapé, ramené entre 0 et la fin. Une valeur illisible MUST NOT déplacer l'aperçu. Pendant la frappe, le champ MUST NOT être changé par la lecture.

#### Scenario: Taper un temps

- **WHEN** l'utilisateur tape 1.5 et appuie sur Entrée
- **THEN** l'aperçu est en pause à 1,5 s et la règle le montre

#### Scenario: Valeur illisible

- **WHEN** l'utilisateur tape « abc » et appuie sur Entrée
- **THEN** le champ reprend le temps actuel

### Requirement: Boucle et vitesse d'aperçu

Boucle et vitesse SHALL agir sur l'aperçu seulement : elles MUST NOT modifier l'asset, l'historique ni l'état « modifié ». À l'ouverture, la vitesse SHALL être x1. La boucle SHALL partir du réglage de l'asset pour l'animation 2D et les particules, être active pour l'effet et le clip, et inactive pour la cutscene. Les vitesses SHALL être x0.25, x0.5, x1 et x2.

#### Scenario: Boucler une animation qui ne boucle pas

- **WHEN** l'utilisateur active la boucle d'une animation 2D de type Once
- **THEN** l'aperçu boucle, le type reste Once et le document n'est pas modifié

#### Scenario: Ralentir

- **WHEN** l'utilisateur choisit x0.5
- **THEN** une seconde d'aperçu dure deux secondes, quelle que soit la cadence de l'éditeur

### Requirement: Déplacement long

Quand aller à un temps demande de rejouer l'aperçu, la barre SHALL montrer l'avancement et permettre d'annuler, par un bouton et par Échap. Annuler SHALL mettre en pause au temps atteint. Une nouvelle demande SHALL remplacer la précédente.

#### Scenario: Annuler

- **WHEN** l'utilisateur annule un déplacement en cours
- **THEN** l'aperçu reste en pause au dernier temps atteint

### Requirement: Mêmes touches partout

Quand la timeline a le focus, Espace SHALL lire ou mettre en pause, Gauche et Droite se déplacer d'une image, Début et Fin aller aux bornes. Quand le viewport du document a le focus, Espace SHALL faire de même. Un clic sur un bouton de la barre MUST NOT changer l'effet d'Espace. Un champ de texte, un menu ou un dialogue SHALL garder ses touches. En mode Play, les touches de la vue du jeu SHALL rester au jeu.

#### Scenario: Clic puis Espace

- **WHEN** l'utilisateur clique image suivante puis appuie sur Espace
- **THEN** la lecture démarre et aucune image de plus n'est demandée

#### Scenario: Champ de l'Inspector

- **WHEN** l'utilisateur tape un espace dans un champ de l'Inspector
- **THEN** l'aperçu ne change pas

### Requirement: Montrer la timeline

Ouvrir un document qui a une timeline SHALL la mettre devant dans son groupe d'onglets. Si l'utilisateur choisit ensuite un autre onglet, l'éditeur SHALL respecter ce choix jusqu'à la prochaine ouverture. Le menu Windows SHALL proposer « Timeline » quand le document actif en a une. Une timeline fermée MUST NOT arrêter l'aperçu. Une timeline détachée SHALL suivre le document actif de son type et ne jamais exister en double.

#### Scenario: Rouvrir

- **WHEN** la timeline est fermée et l'utilisateur choisit Windows > Timeline
- **THEN** elle revient devant, liée au document actif

#### Scenario: Timeline fermée

- **WHEN** la timeline est fermée, le viewport a le focus et l'utilisateur appuie sur Espace
- **THEN** l'aperçu se lit ou se met en pause

### Requirement: Plusieurs documents

La barre SHALL agir seulement sur le document actif. Chaque document SHALL garder son temps, sa boucle et sa vitesse tant qu'il est ouvert.

#### Scenario: Passer de l'un à l'autre

- **WHEN** deux cutscenes sont ouvertes, l'une à x0.5, et l'utilisateur passe à l'autre puis revient
- **THEN** la première est toujours à x0.5, à son propre temps

### Requirement: Espace étroit

La barre SHALL passer à la ligne quand la largeur manque. Aucun bouton MUST NOT être coupé ni devenir inaccessible.

#### Scenario: Panneau de 400 pixels

- **WHEN** la timeline fait 400 pixels de large
- **THEN** la barre prend plusieurs lignes et tous ses boutons restent cliquables

### Requirement: Timeline du clip de squelette

Le clip de squelette SHALL avoir une timeline en lecture seule qui montre sa durée et ses événements. Elle MUST NOT permettre de les modifier.

#### Scenario: Voir un événement

- **WHEN** le clip a un événement à 0,3 s
- **THEN** un losange à 0,3 s porte son nom, et le glisser ne change rien

### Requirement: Automatisation inchangée

Les options de démarrage qui pilotent l'aperçu d'une cutscene SHALL garder leur nom et leur effet, boutons déplacés ou non.

#### Scenario: Lecture par option

- **WHEN** l'éditeur est lancé avec `--cutscene-preview-play` et sa timeline est fermée
- **THEN** l'aperçu se lit
