## ADDED Requirements

### Requirement: Rotation propre d'une particule en maillage

Un émetteur en mode `Mesh` SHALL donner à chaque particule une rotation de départ et une vitesse angulaire, tirées entre un minimum et un maximum pour chacun des axes X, Y et Z de son orientation de base. La particule SHALL tourner autour de l'axe de cette vitesse. Un émetteur qui n'utilise pas ces réglages MUST garder l'orientation et les tirages d'avant ce changement.

Source : ADR-0408 ; `CasaEngine/Framework/Particles/Runtime/ParticleRuntimeModuleInterfaces.cs`

#### Scenario: Rotation constante

- **WHEN** une particule tourne à 90 degrés/s autour de X pendant 1 s
- **THEN** son orientation a tourné de 90 degrés autour de X, à la tolérance de calcul, avec 15, 30 ou 60 pas

#### Scenario: Maillage existant

- **WHEN** un `.particle` existant en mode `Mesh` est joué avec la même graine
- **THEN** l'orientation de chaque particule est identique à celle d'avant ce changement

### Requirement: Rotation dans le temps

La vitesse angulaire SHALL être multipliée par la courbe `mesh_angular_velocity_over_lifetime` à l'âge relatif de la particule, et décroître de `exp(−k·t)` pour un amortissement `k` en 1/s.

Source : ADR-0408

#### Scenario: Courbe descendante

- **WHEN** la vitesse est de 180 degrés/s, la courbe linéaire de 1 à 0 et la vie de 2 s
- **THEN** l'angle total tend vers 180 degrés, quelle que soit la cadence

### Requirement: Amortissement au rebond

À chaque contact avec le sol, la vitesse angulaire SHALL être multipliée par `collision.angular_retention`, entre 0 et 1, égale à 1 par défaut. Une particule qui entre au repos SHALL cesser de tourner.

Source : ADR-0408 ; ADR-0371 ; ADR-0374

#### Scenario: Deux rebonds

- **WHEN** une particule tourne à 400 degrés/s, avec `angular_retention` à 0,5, et rebondit deux fois
- **THEN** elle tourne à 100 degrés/s après le second contact

#### Scenario: Repos

- **WHEN** la particule entre au repos sur le sol
- **THEN** son orientation ne change plus

### Requirement: Orientation de base d'une particule en maillage

`renderer.mesh_alignment` SHALL choisir l'orientation à laquelle la rotation propre s'ajoute. `emitter`, la valeur par défaut, SHALL garder l'orientation d'avant ce changement.

Source : ADR-0408 ; `CasaEngine/Framework/Particles/Rendering/ParticleRenderPacketExtractor.cs`

#### Scenario: Valeur par défaut

- **WHEN** un émetteur `Mesh` ne porte pas `mesh_alignment`
- **THEN** ses modèles gardent l'orientation de l'émetteur à leur naissance

### Requirement: Alignement sur la vitesse

Avec `velocity`, l'avant du modèle (`Vector3.Forward`) SHALL pointer dans le sens de la vitesse réelle de la particule, orbites et radiales comprises, dès sa naissance, le haut restant au plus près de l'axe Y du monde.

Source : ADR-0408

#### Scenario: Projectile qui tourne

- **WHEN** une particule `velocity` suit une orbite
- **THEN** l'avant de son modèle est tangent au cercle, dès le premier pas dessiné

#### Scenario: Particule arrêtée

- **WHEN** une particule `velocity` s'arrête, ou se déplace exactement selon l'axe Y du monde
- **THEN** son orientation reste définie, sans valeur non finie

### Requirement: Alignement sur la caméra

Avec `camera_plane`, le modèle SHALL prendre l'orientation de la caméra de chaque vue.

Source : ADR-0408

#### Scenario: Deux vues

- **WHEN** deux caméras dessinent le même émetteur `camera_plane`
- **THEN** le modèle fait face à chacune dans sa propre vue

### Requirement: Limites d'un maillage qui tourne

La boîte englobante d'un émetteur dont les modèles tournent ou s'alignent sur la vitesse ou la caméra SHALL contenir chaque modèle dans toutes ses orientations.

Source : ADR-0408 ; `CasaEngine/Framework/Particles/Runtime/ParticleEmitterRuntime.cs`

#### Scenario: Modèle long au bord du champ

- **WHEN** un modèle de 4 m de long culbute, son centre juste hors du champ de la caméra
- **THEN** il reste dessiné tant qu'une de ses orientations peut entrer dans le champ

### Requirement: Validation et format de la rotation

Un fichier `.particle` qui utilise un réglage de rotation de maillage ou un `mesh_alignment` autre que `emitter` SHALL être écrit en version 8 ; ces clés dans une version inférieure MUST être refusées avec leur chemin. La validation SHALL refuser ces réglages hors du mode `Mesh`, une valeur non finie, un amortissement négatif et une `angular_retention` hors de [0, 1].

Source : ADR-0408

#### Scenario: Mode panneau

- **WHEN** un émetteur `Billboard` porte `mesh_angular_velocity`
- **THEN** la validation nomme l'émetteur et dit que ce réglage demande le mode `Mesh`

### Requirement: Édition de la rotation

L'inspecteur SHALL montrer ces réglages en mode `Mesh` et chaque modification MUST être annulable. Quitter le mode `Mesh` SHALL les effacer dans la même entrée d'annulation.

Source : ADR-0408 ; `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`

#### Scenario: Changer de mode puis annuler

- **WHEN** l'utilisateur passe de `Mesh` à `Billboard` puis annule une fois
- **THEN** le mode `Mesh` et les réglages de rotation sont revenus
