# Spec Delta

## Purpose

Décrit quels objets du monde une vue dessine, et comment leur place est tenue à jour.

## ADDED Requirements

### Requirement: Un objet déplacé est vu à sa nouvelle place

Le monde SHALL tenir à jour la boîte de toute entité dont les bornes changent, quelle que soit sa politique `SpatialPolicy`, en jeu comme dans l'éditeur. La nouvelle boîte SHALL servir dès l'image qui suit la mise à jour du monde. Des bornes tenues par leur propriétaire (ADR-0378) MUST NOT être remplacées.

#### Scenario: Modèle statique déplacé par un script

- **WHEN** un script déplace une entité `StaticIndex`, que le monde se met à jour et que la caméra ne voit que la nouvelle place
- **THEN** l'entité est dessinée

#### Scenario: Modèle statique déplacé dans l'éditeur

- **WHEN** l'auteur déplace un modèle statique avec le gizmo, puis cadre sa nouvelle place
- **THEN** le modèle est dessiné, sans recharger le monde

#### Scenario: Ancienne place

- **WHEN** la caméra ne voit que l'ancienne place
- **THEN** l'entité n'est plus rendue par la recherche

#### Scenario: Boîte lue par un script

- **WHEN** un script déplace un objet physique puis lit sa boîte avant la fin de la mise à jour
- **THEN** l'index est quand même mis à jour

### Requirement: Les politiques enregistrées restent valides

Les clés `spatial_policy`, `mobility`, `tick_policy`, `render_dynamic_policy` et `policy_source` SHALL être lues et écrites avec les mêmes noms et les mêmes valeurs. `SpatialPolicy` SHALL rester une indication, comptée, qui ne décide plus de la réindexation. Sa documentation SHALL le dire. L'Inspector de l'éditeur MUST NOT proposer ce réglage ; une modification d'une entité dans l'éditeur MUST NOT changer sa valeur enregistrée.

#### Scenario: Monde existant

- **WHEN** un monde qui contient `StaticIndex` et `DynamicIndex` est chargé puis enregistré
- **THEN** ses cinq clés de politique gardent leurs valeurs

#### Scenario: Inspector d'une entité

- **WHEN** l'auteur sélectionne une entité dans l'éditeur
- **THEN** aucune ligne ne propose `SpatialPolicy` et « Effective runtime policy » ne la montre pas

### Requirement: Un objet sans place utilisable reste dessiné

Une entité dont une borne vaut NaN ou l'infini SHALL être dessinée dans toutes les vues et MUST NOT arrêter le programme. Le monde SHALL écrire un seul avertissement par entité, avec son nom. Une boîte vide, celle d'une entité qui n'a rien à montrer, n'est pas un défaut. Quand ses bornes redeviennent finies, l'entité SHALL retrouver le tri normal.

#### Scenario: Position infinie

- **WHEN** une entité entre dans le monde avec une position infinie, ou la reçoit plus tard
- **THEN** le jeu continue, l'entité est soumise au dessin et un seul avertissement la nomme, même après cent mises à jour

#### Scenario: Retour à la normale

- **WHEN** l'entité reçoit de nouveau une position finie hors du champ
- **THEN** elle n'est plus dessinée

#### Scenario: Recherche par zone

- **WHEN** `World.QueryEntities` cherche dans une zone
- **THEN** une entité sans place utilisable n'est pas rendue

### Requirement: Aucune position finie ne perd un objet

Une recherche SHALL rendre toute entité indexée dont la boîte touche le volume demandé, aux arrondis des nombres près, quels que soient la distance, le nombre d'objets au même point et le plan lointain de la caméra.

#### Scenario: Chute sans fin

- **WHEN** un objet tombe à plus de 400 millions d'unités pendant que 200 autres ne bougent pas
- **THEN** les 201 objets restent dans l'index

#### Scenario: Objets de taille nulle

- **WHEN** 1 000 boîtes de taille nulle sont ajoutées au même point
- **THEN** elles sont toutes trouvées et le programme continue

#### Scenario: Plan lointain infini

- **WHEN** la caméra a un plan lointain infini
- **THEN** les objets devant elle sont trouvés et ceux derrière elle ne le sont pas

### Requirement: Ordre stable

Deux entités indexées SHALL garder leur ordre dans le résultat des recherches, quels que soient leurs déplacements et le départ d'autres entités.

#### Scenario: Déplacement

- **WHEN** des sprites de même profondeur se déplacent
- **THEN** l'ordre dans lequel ils sont soumis ne change pas

### Requirement: Pas d'allocation

Déplacer une entité et faire une recherche MUST NOT allouer, une fois les tampons à leur taille.

#### Scenario: Images successives

- **WHEN** 1 000 entités bougent et sont cherchées à chaque image
- **THEN** aucun octet n'est alloué après la première image

### Requirement: Les entités enfants comptent

La boîte qui décide du dessin d'une entité racine SHALL contenir celles de ses entités enfants, à toute profondeur. Un enfant sans contenu ni étendue MUST NOT l'agrandir jusqu'à l'origine. L'ajout, le retrait ou le déplacement d'un enfant SHALL la mettre à jour. `Entity.GetBoundingBox` SHALL garder sa valeur actuelle, car la sélection et le cadrage traitent chaque enfant séparément.

#### Scenario: Enfant éloigné

- **WHEN** la caméra ne voit qu'un enfant placé à 300 unités de son parent
- **THEN** l'enfant est dessiné

#### Scenario: Enfant déplacé seul

- **WHEN** l'enfant bouge et que son parent ne bouge pas
- **THEN** l'enfant est dessiné à sa nouvelle place dès l'image suivante

#### Scenario: Sélection

- **WHEN** l'auteur clique sur l'enfant dans l'éditeur
- **THEN** la sélection donne le même résultat qu'avant
