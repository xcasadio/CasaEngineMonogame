# ground-surface Specification

## Purpose

Définir comment le moteur identifie la surface d'un sol par son tag texte et comment le gameplay lit la surface sous une entité, avec ou sans contrôleur de personnage.

## Requirements

### Requirement: Identité de surface du sol

Le moteur SHALL identifier la surface d'un sol par le `SurfaceTag` texte du triangle d'un `.collisionMesh` ou de la cellule d'une grille de hauteurs, `null` quand le sol n'en porte pas.

Source : `CasaEngine/Engine/Physics/CollisionMeshTriangle.cs:62-66`, `HeightGridCollisionField.cs:162-164`

#### Scenario: Tag d'un OBJ

- **WHEN** un OBJ dont des faces suivent `usemtl wood` est importé en `.collisionMesh`
- **THEN** ces triangles portent le tag `wood`

### Requirement: Drapeaux sans sens de surface

Le moteur ne SHALL donner aucun sens aux `Flags` d'un triangle pour en déduire une surface ; un projet qui part d'autres données SHALL écrire le tag à la conversion ou à l'import.

#### Scenario: Drapeaux sans tag

- **WHEN** un triangle a des `Flags` non nuls et aucun `SurfaceTag`
- **THEN** le sol de ce triangle n'a aucun tag de surface

### Requirement: Surface sous une entité à contrôleur

Pour une entité qui a un `CharacterControllerComponent`, le tag du sol sous elle SHALL être `LastContact.GroundSurfaceTag` quand `LastContact.IsGrounded` est vrai, et aucun tag sinon. La lecture ne SHALL allouer aucune mémoire managée.

Source : `CharacterControllerComponent.cs:161`, `CharacterControllerContactReport.cs:146-153`, `CharacterControllerComponent.WalkMesh.cs:380`, `:493`

#### Scenario: Contrôleur sur un triangle tagué

- **WHEN** une entité marche en mode marche sur un triangle de tag `wood`
- **THEN** le tag du sol sous elle est `wood`

#### Scenario: Contrôleur en l'air

- **WHEN** le contrôleur de l'entité n'est pas au sol
- **THEN** il n'y a aucun tag, même si le champ du monde a un triangle tagué sous elle

#### Scenario: Balayage physique

- **WHEN** le contrôleur de l'entité est au sol sur un collider physique (chemin de balayage)
- **THEN** il n'y a aucun tag

### Requirement: Surface sous une entité sans contrôleur

Pour une entité sans `CharacterControllerComponent`, le tag du sol sous elle SHALL être celui de l'échantillon `TrySampleGround` du `CollisionField` du monde, pris à la racine relevée d'une marge fixe le long de l'axe haut, avec une distance de chute fixe ; sans champ ou sans sol trouvé, aucun tag. La lecture ne SHALL allouer aucune mémoire managée.

Source : `CasaEngine/Engine/Physics/ICollisionField.cs:95`, `CasaEngine/Framework/Scene/World/World.cs:120`

#### Scenario: Entité posée

- **WHEN** une entité sans contrôleur est posée au-dessus d'un triangle de tag `grass` du champ du monde, à moins de la distance de chute
- **THEN** le tag du sol sous elle est `grass`

#### Scenario: Monde sans champ

- **WHEN** le monde n'a pas de `CollisionField`
- **THEN** il n'y a aucun tag
