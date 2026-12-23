# Spec Delta

## Purpose

Permet d'éditer dans la vue du monde des éléments internes à un composant, comme les points d'une courbe, avec le gizmo, l'annulation et les commandes distantes de l'éditeur.

## ADDED Requirements

### Requirement: Fournisseur de poignées par type de composant

L'éditeur SHALL obtenir les poignées, les lignes et les actions d'un composant auprès du fournisseur enregistré pour son type, ou à défaut pour son type de base le plus proche. L'enregistrement SHALL refuser un second fournisseur pour le même type et SHALL pouvoir être retiré.

#### Scenario: Type dérivé

- **WHEN** un fournisseur est enregistré pour un type et qu'un composant d'un type dérivé est sélectionné
- **THEN** ce fournisseur donne ses poignées

#### Scenario: Double enregistrement

- **WHEN** un second fournisseur est enregistré pour le même type
- **THEN** l'enregistrement échoue avec une erreur qui nomme le type

#### Scenario: Retrait pendant un geste

- **WHEN** le fournisseur est retiré pendant qu'une de ses poignées est tirée
- **THEN** le geste est abandonné, l'état de départ est remis et les poignées disparaissent

#### Scenario: Fournisseur en erreur

- **WHEN** un fournisseur lève une exception pendant un geste
- **THEN** le geste est abandonné, une seule ligne est écrite dans le journal et l'éditeur continue

### Requirement: Affichage réservé à la sélection

La vue principale du monde SHALL afficher les poignées et les lignes des composants sélectionnés seulement : tous ceux de l'entité quand aucun composant n'est sélectionné, sinon le composant sélectionné. Elle MUST ne rien afficher ni laisser choisir pendant Play, dans un aperçu d'asset et pendant le pilotage d'une caméra.

#### Scenario: Entité non sélectionnée

- **WHEN** une entité avec des poignées n'est pas sélectionnée
- **THEN** la vue n'affiche aucune de ses poignées et aucune n'est cliquable

#### Scenario: Démarrage de Play

- **WHEN** Play démarre avec une poignée sélectionnée
- **THEN** aucune poignée ni ligne n'est affichée ou cliquable jusqu'à l'arrêt

#### Scenario: Sélection stable

- **WHEN** la même sélection est dessinée pendant plusieurs images sans changement
- **THEN** les listes de poignées et de lignes ne sont pas refaites et rien n'est alloué

### Requirement: Choix d'une poignée à la souris

La vue SHALL sélectionner la poignée la plus proche du pointeur à moins de 10 pixels, au même moment que la sélection d'une entité. Un axe du gizmo SHALL passer avant une poignée, et une poignée avant une icône ou une entité.

#### Scenario: Poignée devant une entité

- **WHEN** l'utilisateur clique sur une poignée dessinée devant une autre entité
- **THEN** la poignée est sélectionnée et l'autre entité ne l'est pas

#### Scenario: Poignée derrière la caméra

- **WHEN** une poignée est derrière la caméra ou hors de la vue
- **THEN** aucun clic ne la sélectionne

#### Scenario: Clic avec Ctrl

- **WHEN** l'utilisateur clique avec Ctrl sur une poignée
- **THEN** le clic garde son effet actuel sur les entités et ignore la poignée

### Requirement: Sous-sélection qui garde l'entité

Sélectionner une poignée SHALL garder l'entité sélectionnée et SHALL sélectionner le composant de la poignée. La sous-sélection SHALL survivre à un rafraîchissement de la même entité, et SHALL tomber quand l'entité, le composant ou la poignée n'est plus valable.

#### Scenario: Choix d'une poignée

- **WHEN** l'utilisateur clique sur une poignée
- **THEN** la hiérarchie montre toujours la même entité et l'inspecteur montre le composant

#### Scenario: Entité ajoutée au monde

- **WHEN** une entité est ajoutée au monde pendant qu'une poignée est tirée
- **THEN** le geste continue et la poignée reste sélectionnée

#### Scenario: Autre entité

- **WHEN** l'utilisateur sélectionne une autre entité
- **THEN** la poignée n'est plus sélectionnée

### Requirement: Geste de déplacement

Tirer une poignée avec le gizmo SHALL ouvrir une édition au premier mouvement, transmettre au plus un changement par image et fermer l'édition une seule fois. Le déplacement SHALL être compté depuis la position de départ. Le résultat MUST ne dépendre que des positions du pointeur, pas du temps écoulé entre les images.

#### Scenario: Geste complet

- **WHEN** l'utilisateur tire une poignée sur plusieurs images puis relâche
- **THEN** le composant reçoit un début, au plus un changement par image et une fin validée

#### Scenario: Appui sans mouvement

- **WHEN** l'utilisateur presse et relâche un axe sans bouger
- **THEN** aucune édition n'est ouverte et aucune entrée n'est créée

#### Scenario: Mode rotation

- **WHEN** une poignée est sélectionnée alors que le gizmo est en rotation
- **THEN** le gizmo passe en déplacement, puis revient en rotation quand la poignée n'est plus sélectionnée

### Requirement: Une entrée d'annulation par geste

Un geste validé qui change le contenu SHALL créer exactement une entrée dans l'historique du monde. Annuler SHALL remettre le contenu de départ au bit près et rétablir SHALL remettre le contenu final au bit près. Chaque pas SHALL être vu par les consommateurs comme une seule modification validée. L'entrée SHALL être enregistrée avant le premier tick du monde qui suit la fin de l'édition.

#### Scenario: Annuler un long geste

- **WHEN** un geste de cent images est validé puis annulé une fois
- **THEN** le contenu est identique au bit près à celui d'avant le geste

#### Scenario: Retour au point de départ

- **WHEN** l'utilisateur ramène la poignée exactement à son départ puis relâche
- **THEN** aucune entrée n'est créée

#### Scenario: Une seule reconstruction

- **WHEN** un geste est validé
- **THEN** les consommateurs reçoivent une seule fin d'édition

#### Scenario: Entités régénérées après le geste

- **WHEN** un consommateur remplace ses entités générées au tick qui suit un geste validé, sans passer par l'historique
- **THEN** le geste peut encore être annulé puis rétabli, au bit près

### Requirement: Abandon du geste

Seul le relâchement du bouton SHALL valider un geste. Échap, la perte de l'entrée par la vue, une annulation, une autre commande d'historique, une sauvegarde, le démarrage de Play, un changement de monde ou le retrait de l'entité SHALL abandonner le geste, remettre l'état de départ et ne créer aucune entrée.

#### Scenario: Échap pendant le geste

- **WHEN** l'utilisateur presse Échap en tirant une poignée, puis bouge encore la souris avant de relâcher
- **THEN** la poignée revient à son départ, n'en bouge plus et reste sélectionnée

#### Scenario: Échap par étapes

- **WHEN** l'utilisateur presse Échap sans geste en cours, avec une poignée sélectionnée
- **THEN** la poignée est désélectionnée et l'entité reste sélectionnée

#### Scenario: Ctrl+Z pendant le geste

- **WHEN** l'utilisateur presse Ctrl+Z en tirant une poignée
- **THEN** le geste est abandonné et l'entrée précédente de l'historique n'est pas annulée

#### Scenario: Play pendant le geste

- **WHEN** Play démarre pendant un geste
- **THEN** le geste est abandonné avant le rechargement des scripts, et le monde joué est copié ensuite

### Requirement: Actions sur les poignées

L'éditeur SHALL proposer les actions du fournisseur avec leur disponibilité et la raison d'un refus. Une action SHALL créer une seule entrée d'annulation. La touche Suppr SHALL agir sur la poignée sélectionnée et MUST ne jamais supprimer l'entité dans ce cas.

#### Scenario: Suppr tenue

- **WHEN** l'utilisateur garde Suppr enfoncée avec une poignée sélectionnée
- **THEN** une seule poignée est supprimée et l'entité reste dans le monde

#### Scenario: Action refusée

- **WHEN** l'action demandée n'est pas permise
- **THEN** rien ne change, aucune entrée n'est créée et la raison est donnée

### Requirement: Sauvegarde d'un asset partagé

Une modification faite dans la vue sur un asset partagé SHALL marquer le monde comme modifié et SHALL être écrite par la sauvegarde du projet, avant le monde. Une écriture en échec SHALL garder l'asset à sauver et le monde marqué modifié. Ouvrir un autre monde sans sauver SHALL remettre le contenu d'origine de l'asset. L'éditeur SHALL pouvoir lister, par identifiant et par nom, les assets partagés modifiés et non sauvés.

#### Scenario: Sauvegarde

- **WHEN** l'utilisateur tire un point puis sauve
- **THEN** le fichier de l'asset contient la nouvelle position et le monde n'est plus marqué modifié

#### Scenario: Annuler après une sauvegarde

- **WHEN** l'utilisateur sauve, annule le geste, puis sauve encore
- **THEN** le monde est marqué modifié après l'annulation et le fichier retrouve l'ancien contenu

#### Scenario: Liste des assets modifiés

- **WHEN** deux assets partagés ont été modifiés et que l'un est revenu à son contenu d'origine
- **THEN** la liste contient seulement l'autre, avec son nom

#### Scenario: Écriture impossible

- **WHEN** le fichier de l'asset est en lecture seule
- **THEN** la sauvegarde signale l'échec, le monde reste modifié et une sauvegarde suivante réessaie

#### Scenario: Abandon des modifications

- **WHEN** l'utilisateur ouvre un autre monde et choisit de ne pas sauver
- **THEN** le fichier est inchangé et l'asset en mémoire a retrouvé son contenu d'origine

### Requirement: Commandes distantes de poignées

L'éditeur SHALL servir `viewport.handles`, `viewport.handle_select`, `viewport.handle_drag_begin`, `viewport.handle_drag_move`, `viewport.handle_drag_end` et `viewport.handle_action`. Un geste distant SHALL suivre le même chemin d'édition qu'un geste à la souris. Les commandes qui modifient SHALL être refusées pendant Play.

#### Scenario: Geste sans souris

- **WHEN** un agent envoie un début, trois déplacements et une fin validée
- **THEN** la poignée est à la dernière position et l'historique du monde a une entrée de plus

#### Scenario: Capture au milieu

- **WHEN** un agent demande une capture de la vue entre deux déplacements
- **THEN** la capture réussit, montre l'état provisoire et le geste reste ouvert

#### Scenario: Geste laissé ouvert

- **WHEN** aucune commande de geste n'arrive pendant 30 secondes
- **THEN** le geste est abandonné et l'état de départ est remis

#### Scenario: Déplacement sans début

- **WHEN** un agent envoie un déplacement sans geste ouvert
- **THEN** la commande est refusée avec un message qui nomme `viewport.handle_drag_begin`

#### Scenario: Pendant Play

- **WHEN** un agent demande un début de geste pendant Play
- **THEN** la commande est refusée avec la raison `play_mode_active`
