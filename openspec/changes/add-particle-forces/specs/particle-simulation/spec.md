## ADDED Requirements

### Requirement: Liste de forces d'un émetteur

Un émetteur SHALL accepter une liste ordonnée de forces de type `attraction`, `vortex`, `orbit` ou `radial`. Un émetteur sans force MUST garder exactement les positions, les vitesses et les tirages qu'il avait avant ce changement.

Source : ADR-0407 ; `CasaEngine/Framework/Particles/Runtime/ParticleRuntimeModuleInterfaces.cs`

#### Scenario: Aucune force

- **WHEN** un `.particle` existant est joué avec la même graine et les mêmes pas
- **THEN** chaque particule est identique, au bit près, à celle d'avant ce changement

### Requirement: Attraction et tourbillon

`attraction` SHALL accélérer la particule vers son centre, ou vers son axe quand `from` vaut `axis`, de son intensité en m/s² ; une intensité négative SHALL la repousser. `vortex` SHALL l'accélérer perpendiculairement à l'axe et au rayon, dans le sens direct autour de l'axe pour une intensité positive. Les deux SHALL subir le frein, l'amortissement et la courbe de vitesse comme la gravité.

Source : ADR-0407

#### Scenario: Attraction

- **WHEN** une particule immobile est à (2, 0, 0) et qu'une attraction de 4 m/s² vise l'origine pendant un pas de 0,25 s
- **THEN** sa vitesse vaut (−1, 0, 0) à la fin du pas

#### Scenario: Particule sur le centre

- **WHEN** la particule est exactement sur le centre
- **THEN** l'attraction ne change pas sa vitesse et aucune valeur non finie n'apparaît

### Requirement: Orbite

`orbit` SHALL faire tourner la position de la particule autour de l'axe, de son intensité en degrés par seconde, en gardant sa distance à l'axe et sa hauteur le long de l'axe. L'angle parcouru entre deux âges MUST ne pas dépendre de la cadence.

Source : ADR-0407

#### Scenario: Un quart de tour

- **WHEN** une particule immobile est à (1, 0, 0) et qu'une orbite de 90 degrés/s autour de Y dure 1 s
- **THEN** elle est à (0, 0, −1), à la tolérance de calcul, avec 15, 30 ou 60 pas

### Requirement: Vitesse radiale

`radial` SHALL éloigner la particule de son centre ou de son axe, de son intensité en m/s ; une intensité négative SHALL l'en rapprocher sans jamais le dépasser.

Source : ADR-0407

#### Scenario: Arrêt au centre

- **WHEN** une particule est à 1 m du centre et qu'une radiale de −2 m/s agit pendant 1 s
- **THEN** elle atteint le centre et y reste

#### Scenario: Spirale

- **WHEN** une orbite et une radiale positive agissent ensemble
- **THEN** la distance au centre croît selon la radiale et l'angle selon l'orbite

#### Scenario: Spirale montante à rayon variable

- **WHEN** une particule a une vitesse de départ le long de l'axe, une orbite et une radiale depuis l'axe dont la courbe change de signe
- **THEN** elle monte à sa vitesse de départ, tourne selon l'orbite, et son rayon grandit puis diminue

#### Scenario: Convergence depuis une coquille

- **WHEN** des particules naissent sans vitesse sur une sphère de 3 m et qu'une radiale de −2 m/s agit
- **THEN** elles atteignent toutes le centre après 1,5 s et y restent jusqu'à la fin de leur vie

### Requirement: Intensité et courbe

L'intensité SHALL être tirée une fois par particule entre `min` et `max`, puis multipliée par la courbe `over_lifetime` à l'âge relatif de la particule. Aucun tirage MUST n'avoir lieu quand `min` égale `max`.

Source : ADR-0407

#### Scenario: Courbe montante

- **WHEN** une orbite de 100 degrés/s a une courbe linéaire de 0 à 1 et que la particule vit 2 s
- **THEN** l'angle total tend vers 100 degrés, quelle que soit la cadence

#### Scenario: Vie hors de la grille des pas

- **WHEN** une orbite de 90 degrés/s agit sur une particule de 0,3 s de vie, avec 15 pas par seconde
- **THEN** chaque pas tourne de 6 degrés, bien que la vie soit arrondie à un nombre entier de pas

### Requirement: Repère des forces

Centre et axe SHALL être exprimés dans les axes de l'émetteur, et suivre sa matrice courante en simulation `World`. L'échelle de l'émetteur MUST ne pas incliner l'axe.

Source : ADR-0407

#### Scenario: Émetteur en mouvement

- **WHEN** un émetteur `World` se déplace pendant qu'une orbite agit
- **THEN** les particules tournent autour du centre déplacé avec l'émetteur

### Requirement: Validation et format des forces

Un fichier `.particle` dont un émetteur a une force SHALL être écrit en version 8 ; `simulation.forces` dans une version inférieure MUST être refusé avec son chemin. La validation SHALL refuser un type inconnu, une valeur non finie, un axe nul et `min` supérieur à `max`.

Source : ADR-0407

#### Scenario: Axe nul

- **WHEN** une orbite a l'axe (0, 0, 0)
- **THEN** la validation nomme l'émetteur et la force, et dit que l'axe ne peut pas être nul

### Requirement: Forces avec une collision au sol

Un émetteur SHALL accepter des forces et une collision au sol. Aucune particule MUST ne passer sous le sol. Une particule posée SHALL ne garder que la part horizontale d'une orbite ou d'une radiale. Sans force et avec une gravité verticale, les rebonds MUST rester identiques au bit près.

Source : ADR-0407 ; ADR-0371 ; `CasaEngine/Framework/Particles/Runtime/ParticleRuntimeModuleInterfaces.cs`

#### Scenario: Attraction pendant un rebond

- **WHEN** des particules rebondissent sous la gravité et une attraction latérale, à 15, 30 et 60 pas par seconde
- **THEN** aucune ne traverse le sol, et chacune garde l'accélération latérale pendant un petit rebond

#### Scenario: Débris posé dans un tourbillon

- **WHEN** une particule posée sur le sol subit une orbite autour d'un axe vertical
- **THEN** elle tourne sur le sol sans le quitter

#### Scenario: Attraction plus forte que la gravité

- **WHEN** une attraction vers le haut dépasse la gravité
- **THEN** la particule quitte le sol ou n'y tombe pas

### Requirement: Édition des forces

L'inspecteur SHALL permettre d'ajouter, de retirer, de réordonner et de modifier chaque force, courbe comprise ; chaque geste MUST être annulable et l'aperçu SHALL le montrer. La force sélectionnée SHALL montrer son centre et son axe dans l'aperçu.

Source : ADR-0407 ; `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`

#### Scenario: Ajouter puis annuler

- **WHEN** l'utilisateur ajoute une orbite puis annule
- **THEN** la liste redevient vide et l'asset enregistré garde sa version d'avant
