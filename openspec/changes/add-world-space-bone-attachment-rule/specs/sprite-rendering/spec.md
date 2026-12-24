# Spec Delta

## ADDED Requirements

### Requirement: Sprite face à la caméra

`StaticSpriteComponent` SHALL offrir un mode de face à la caméra, désactivé par défaut. Actif, le sprite SHALL être dessiné dans chaque vue avec la rotation du monde de la caméra de cette vue à la place de sa propre rotation du monde ; sa position et son échelle du monde SHALL être gardées, miroirs des échelles compris (signes de l'échelle du composant et de ses parents, axe par axe, rotations écartées).

Source du dessin actuel : `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:385-398`.

#### Scenario: Caméra qui tourne

- **WHEN** un sprite face à la caméra est dessiné par une caméra qui tourne autour de lui
- **THEN** son quad reste parallèle au plan de l'image et montre sa face avant, comme un sprite enfant de la caméra

#### Scenario: Parent tourné

- **WHEN** un sprite face à la caméra est sous un parent qui tourne
- **THEN** sa position suit le parent et son orientation à l'écran ne change pas

#### Scenario: Échelle négative

- **WHEN** un sprite face à la caméra, ou un de ses parents, porte une échelle X ou Y négative
- **THEN** chaque vue le montre en miroir sur cet axe ; deux miroirs montrent un demi-tour dans le plan de l'image

#### Scenario: Mode désactivé

- **WHEN** le mode n'est pas actif
- **THEN** le sprite est dessiné par sa matrice du monde, comme avant ce changement

### Requirement: Le mode face à la caméra ne touche que le dessin

Le mode face à la caméra SHALL ne changer ni la transformation du composant (`LocalOrientation`, matrices du monde), ni ses collisions, ni sa clé de tri en profondeur.

#### Scenario: Collision d'un sprite face à la caméra

- **WHEN** un sprite face à la caméra a une collision et que la caméra tourne
- **THEN** le corps de collision garde la transformation du composant

### Requirement: Boîte englobante d'un sprite face à la caméra

La boîte englobante d'un sprite face à la caméra SHALL contenir son quad dans toute orientation, pour qu'aucune vue ne l'écarte à tort.

#### Scenario: Vue de côté

- **WHEN** la caméra regarde un sprite face à la caméra dans une direction où son quad sans le mode serait vu par la tranche
- **THEN** le sprite n'est pas écarté par la boîte et il est dessiné

### Requirement: Clé JSON du mode face à la caméra

La clé du mode SHALL être optionnelle, absente par défaut, et son absence SHALL garder le dessin d'avant ce changement ; une valeur mal formée SHALL être refusée avec une erreur qui nomme la clé et la valeur, comme les autres clés du composant.

#### Scenario: Clé absente

- **WHEN** un monde écrit avant ce changement est chargé
- **THEN** ses sprites sont dessinés comme avant

#### Scenario: Valeur inconnue

- **WHEN** la clé porte une valeur qui n'est pas un mode connu
- **THEN** le chargement échoue avec une erreur qui nomme la clé et la valeur

### Requirement: Dessin sans allocation en mode face à la caméra

Le remplacement de la rotation au dessin SHALL ne rien allouer.

#### Scenario: Dessin par image

- **WHEN** des sprites face à la caméra sont dessinés à chaque image
- **THEN** aucune allocation n'est mesurée au dessin
