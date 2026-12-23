## ADDED Requirements

### Requirement: Type d'action FollowPath

Le moteur SHALL reconnaître le type d'action `FollowPath`, identifié par la chaîne du champ JSON `type`, en plus des types de l'exigence « Jeu d'actions reconnues ».

Source : `CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs`

#### Scenario: Action de chemin temporisé

- **WHEN** un nœud d'action porte `"type": "FollowPath"`
- **THEN** le chargeur produit une action de type FollowPath, et non une action inconnue

### Requirement: Format de l'action FollowPath

Le moteur SHALL lire FollowPath avec `entity` (nom ou `$role`), `points` (tableau d'objets portant `time` en secondes depuis le début de l'action, `position` vecteur en coordonnées du monde, et optionnellement `event` objet `{ "name", "payload" }`), `seconds` (durée, défaut : l'instant du dernier point), `orient` (`None` par défaut, ou `Path`) et `yaw_offset_degrees` (défaut 0). Un champ optionnel absent n'est pas écrit à la sauvegarde.

#### Scenario: Aller-retour d'un fichier

- **WHEN** un FollowPath à trois points, dont un porte `"event": { "name": "step", "payload": "left" }`, est chargé puis sauvegardé
- **THEN** le fichier relu donne les mêmes points, les mêmes instants, le même événement, et n'écrit ni `seconds`, ni `orient`, ni `yaw_offset_degrees` s'ils n'étaient pas donnés

#### Scenario: Durée par défaut

- **WHEN** un FollowPath dont le dernier point a `"time": 2.5` ne porte pas `seconds`
- **THEN** l'action dure 2,5 secondes de l'horloge de lecture

### Requirement: Position de FollowPath dans le temps

Le moteur SHALL poser, à l'instant `t` de l'horloge de lecture depuis le début de l'action, la position interpolée linéairement entre les deux points qui encadrent `t` ; avant l'instant du premier point, le premier point ; après l'instant du dernier, le dernier point. À la fin de l'action, la position SHALL être exactement celle du dernier point. Le résultat à un instant donné SHALL ne pas dépendre de la cadence des mises à jour.

#### Scenario: Milieu d'un segment

- **WHEN** un FollowPath a les points (0,0,0) à 0 s et (2,0,0) à 1 s, et que l'horloge de lecture de l'action vaut 0,5 s
- **THEN** l'entité est en (1,0,0)

#### Scenario: Cadence indépendante

- **WHEN** le même FollowPath est joué une fois avec des mises à jour de 1/30 s et une fois avec des mises à jour de 1/144 s
- **THEN** à un même instant de l'horloge de lecture atteint par les deux, la position est la même, et la position finale est exactement le dernier point dans les deux cas

#### Scenario: Durée plus longue que le chemin

- **WHEN** un FollowPath porte `"seconds": 3` et que son dernier point a `"time": 2`
- **THEN** l'entité reste au dernier point de 2 s à 3 s, et l'action se termine à 3 s

### Requirement: Événements sur les points de FollowPath

Le moteur SHALL émettre l'événement d'un point par `CutsceneDirector.EventRaised`, avec le nom et le texte du point, à la mise à jour où l'horloge de lecture de l'action atteint ou dépasse l'instant du point. Chaque événement SHALL être émis une seule fois, dans l'ordre des points, y compris quand une mise à jour franchit plusieurs points, et la position de l'entité SHALL déjà être celle de cette mise à jour.

#### Scenario: Plusieurs points dans une mise à jour

- **WHEN** un FollowPath porte des événements aux points de 0,1 s, 0,2 s et 0,3 s, et qu'une seule mise à jour fait passer l'horloge de 0,05 s à 0,35 s
- **THEN** les trois événements sont émis pendant cette mise à jour, dans l'ordre des points, une fois chacun

#### Scenario: Point à l'instant zéro

- **WHEN** le premier point, à `"time": 0`, porte un événement
- **THEN** l'événement est émis à la première mise à jour de l'action

#### Scenario: Gestionnaire qui arrête la lecture

- **WHEN** un gestionnaire de `EventRaised` arrête la lecture pendant l'événement d'un point
- **THEN** aucun événement suivant de ce FollowPath n'est émis et l'entité n'est plus déplacée

### Requirement: FollowPath sur une entité à contrôleur de personnage

Le moteur SHALL accepter FollowPath sur une entité qui a un `CharacterControllerComponent` et poser alors sa position par le contrôleur, de sorte que le contrôleur reconnaisse sa nouvelle place ; sur une entité sans contrôleur, il SHALL écrire la position du composant racine. Il SHALL refuser au démarrage une entité à corps physique dynamique, avec une erreur qui nomme l'entité et la raison.

#### Scenario: Entité à contrôleur

- **WHEN** un FollowPath vise une entité qui a un `CharacterControllerComponent`
- **THEN** l'action démarre, et la position de l'entité après la mise à jour complète du monde est celle du chemin à cet instant

#### Scenario: Corps dynamique

- **WHEN** un FollowPath vise une entité qui a un corps physique dynamique
- **THEN** la lecture échoue au démarrage de l'action, avec une erreur qui nomme l'entité et le corps dynamique

### Requirement: Contrôleur suspendu pendant FollowPath

Le moteur SHALL passer le `CharacterControllerComponent` de l'entité en mode `Disabled` pendant un FollowPath, puis lui rendre le mode qu'il avait au départ quand l'action se termine, échoue ou que sa lecture est arrêtée, sauf si un autre appelant a changé ce mode entre-temps. Dans le mode `HeadingDeflect`, la position complète du chemin SHALL être écrite après la pose par le contrôleur.

Source : mesure de la tâche 2.2 (`CasaEngine.Tests/Cutscenes/FollowPathCharacterControllerTests.cs`)

#### Scenario: Mode rendu à la fin

- **WHEN** un FollowPath se termine sur une entité dont le contrôleur était en mode `Script`
- **THEN** le contrôleur est en mode `Disabled` pendant le chemin et de nouveau en `Script` après la fin

#### Scenario: Point au-dessus du sol

- **WHEN** un point du chemin est au-dessus du sol, dans l'un des modes `Footprint`, `TriangleMover` ou `HeadingDeflect`
- **THEN** après la mise à jour complète du monde, l'entité est à la hauteur du chemin, sans gravité ni pose sur le sol

#### Scenario: Chemins qui se chevauchent

- **WHEN** une lecture en remplace une autre pendant le FollowPath de celle-ci sur la même entité, ou deux FollowPath d'un `Parallel` visent la même entité
- **THEN** le contrôleur reste en mode `Disabled` jusqu'à la fin du dernier chemin, et seul ce dernier lui rend son mode

### Requirement: Orientation de FollowPath

Le moteur SHALL, avec `orient` `Path`, tourner l'entité autour de l'axe vertical du monde pour que son axe avant, plus `yaw_offset_degrees`, suive la direction horizontale du segment en cours, selon la règle de `FaceEntity` ; un segment sans longueur horizontale SHALL laisser l'orientation telle quelle. Avec `orient` `None`, l'action SHALL ne pas toucher l'orientation.

#### Scenario: Segment vers +X

- **WHEN** un FollowPath porte `"orient": "Path"` et que l'entité parcourt un segment de (0,0,0) à (1,0,0)
- **THEN** l'axe avant de l'entité, projeté sur le plan horizontal, pointe vers +X

#### Scenario: Points superposés

- **WHEN** deux points successifs ont la même position horizontale
- **THEN** l'orientation reste celle de la mise à jour précédente pendant ce segment

### Requirement: Validation de FollowPath

La validation SHALL refuser un FollowPath sans `entity`, sans point, avec un `time` négatif ou non fini, des instants qui ne croissent pas strictement, une `position` mal formée, une `seconds` inférieure à l'instant du dernier point, un `orient` inconnu, ou un `event` sans `name`.

#### Scenario: Instants non croissants

- **WHEN** un FollowPath a deux points de `"time": 1`
- **THEN** la validation produit une erreur qui nomme le chemin du point et indique que les instants doivent croître strictement

#### Scenario: Durée trop courte

- **WHEN** un FollowPath porte `"seconds": 1` et que son dernier point a `"time": 2`
- **THEN** la validation produit l'erreur que `seconds` doit être au moins l'instant du dernier point

### Requirement: Arrêt d'un FollowPath en cours

Le moteur SHALL laisser l'entité où elle est quand la lecture est arrêtée, remplacée ou échoue avant la fin d'un FollowPath, sans la poser au dernier point et sans émettre les événements des points restants.

#### Scenario: Arrêt à mi-chemin

- **WHEN** la lecture est arrêtée alors qu'un FollowPath est à mi-chemin
- **THEN** l'entité garde sa position de la dernière mise à jour et aucun événement restant n'est émis

### Requirement: FollowPath sur l'horloge avancée par le jeu

Le moteur SHALL jouer FollowPath sur un directeur dont le jeu avance l'horloge (ADR-0304), en suivant cette horloge comme `MoveBy`, sans erreur de validation propre à l'horloge.

#### Scenario: Horloge manuelle

- **WHEN** un FollowPath d'une seconde est joué par un directeur à horloge avancée par le jeu, à 60 pas par seconde
- **THEN** l'entité est exactement au dernier point 60 pas après le démarrage de l'action, et aucune erreur « cannot play on a game-driven clock » n'est produite
