## ADDED Requirements

### Requirement: Force directionnelle

Une force `directional` SHALL accélérer chaque particule le long de `axis`, de son intensité en m/s² multipliée par `over_lifetime` ; une intensité négative SHALL pousser dans l'autre sens. Elle SHALL subir le frein, l'amortissement et la courbe de vitesse comme la gravité. Un émetteur sans force `directional` MUST garder ses particules au bit près.

Source : ADR-0548 ; `CasaEngine/Framework/Particles/Runtime/ParticleForceField.cs`

#### Scenario: Poussée simple

- **WHEN** une particule immobile subit une force `directional` de 10 m/s² le long de X, sans courbe, pendant 1 s
- **THEN** sa vitesse vaut (10, 0, 0)

#### Scenario: Intensité par particule

- **WHEN** `strength` va de 4 à 6
- **THEN** chaque particule garde pendant toute sa vie une intensité tirée une fois à sa naissance

### Requirement: Repère de la force directionnelle

`space` SHALL valoir `local`, les axes courants de l'émetteur, ou `world`, ceux du monde. En `local`, une rotation de l'émetteur SHALL changer la direction pour les particules déjà nées.

Source : ADR-0548 ; `CasaEngine/Framework/Particles/Runtime/ParticleRuntimeModuleInterfaces.cs`

#### Scenario: L'émetteur tourne, simulation World, space local

- **WHEN** l'émetteur tourne d'un quart de tour pendant la vie d'une particule
- **THEN** la vitesse acquise avant reste inchangée et la poussée suit ensuite la nouvelle orientation

#### Scenario: L'émetteur tourne, simulation Local, space world

- **WHEN** l'émetteur est tourné d'un quart de tour et qu'une particule naît sans vitesse
- **THEN** elle part dans la direction écrite, lue dans le monde

### Requirement: Échelle et miroir des parents

En simulation `World`, l'échelle de l'émetteur MUST ne changer ni la direction ni l'intensité, sauf l'inclinaison due à une matrice cisaillée. En simulation `Local` avec `space` `world`, l'accélération vue dans le monde MUST être celle écrite, quels que soient la rotation, l'échelle et le miroir des parents.

Source : ADR-0548 ; `CasaEngine/Framework/Particles/Runtime/ParticleForceField.cs`

#### Scenario: Parent agrandi et reflété, simulation Local, space world

- **WHEN** un parent a l'échelle (−2, 1, 3)
- **THEN** l'accélération vue dans le monde garde la direction et l'intensité écrites

#### Scenario: Parent reflété, simulation World, space local

- **WHEN** un parent a l'échelle (−1, 1, 1) et que la force pousse le long de X
- **THEN** les particules sont poussées le long de −X du monde, à la même intensité

#### Scenario: Forces dans des repères différents

- **WHEN** un émetteur tourné a une force en `local` et une autre en `world`
- **THEN** chacune pousse dans son repère et leurs déplacements s'ajoutent

#### Scenario: Échelle nulle

- **WHEN** un axe d'un émetteur `Local` a une échelle nulle et que `space` vaut `world`
- **THEN** la force n'agit pas et aucune valeur non finie n'apparaît

### Requirement: Indépendance de la cadence de la force directionnelle

Sans sol, sans frein, sans amortissement, avec une courbe de vitesse constante et un émetteur qui ne tourne pas, la vitesse et la position données par une force `directional` MUST ne pas dépendre du nombre de pas, à la tolérance de calcul.

Source : ADR-0548 ; `CasaEngine/Framework/Particles/Authoring/FloatCurve.cs`

#### Scenario: Intensité constante

- **WHEN** une force de 10 m/s² agit pendant 1 s sur une particule immobile, à 15, 30 ou 60 pas par seconde
- **THEN** la particule a parcouru 5 m dans les trois cas

#### Scenario: Gravité et force directionnelle ensemble

- **WHEN** un émetteur a une gravité et une force `directional`
- **THEN** la gravité garde son intégration et la force ajoute son déplacement exact ; à valeurs égales, les deux ne donnent pas la même position à basse cadence

#### Scenario: Courbe montante

- **WHEN** une force de 6 m/s² a une courbe linéaire de 0 à 1 sur une vie de 2 s
- **THEN** après 1 s la vitesse vaut 1,5 m/s et la distance 0,5 m, à toute cadence

### Requirement: Force directionnelle avec un sol

Un émetteur SHALL accepter une force `directional` et une collision au sol. La force SHALL faire partie de l'accélération du rebond, comme la gravité, et aucune particule MUST ne passer sous le sol.

Source : ADR-0548 ; ADR-0371

#### Scenario: Vent sur des débris

- **WHEN** des particules rebondissent sous la gravité et une force horizontale, à 15, 30 et 60 pas par seconde
- **THEN** aucune ne traverse le sol et toutes dérivent dans la direction de la force

### Requirement: Format de la force directionnelle

Un `.particle` dont un émetteur a une force `directional` SHALL être écrit en version 10. Tout autre fichier MUST garder sa version et ses octets. `directional` dans une version inférieure, `space` sur un autre type, et `center` ou `from` sur une force `directional` SHALL être refusés avec leur chemin.

Source : ADR-0548 ; `CasaEngine/Framework/Particles/Serialization/ParticleEffectAssetJsonSerializer.cs` et `CasaEngine.EditorServices/Particles/ParticleEffectAssetJsonWriter.cs`

#### Scenario: Direction nulle

- **WHEN** une force `directional` a l'axe (0, 0, 0)
- **THEN** la lecture et la validation la refusent, avec le chemin de la force

#### Scenario: Ancien fichier

- **WHEN** un `.particle` sans force `directional` est lu puis réécrit
- **THEN** ses octets sont ceux qu'écrivait la version précédente du moteur

### Requirement: Édition de la force directionnelle

L'inspecteur SHALL permettre de choisir le type, le repère, la direction, l'intensité et la courbe ; chaque geste MUST être annulable et survivre à un enregistrement puis une relecture. La force sélectionnée SHALL montrer sa direction dans l'aperçu.

Source : ADR-0548 ; `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`

#### Scenario: Changer le repère puis annuler

- **WHEN** l'utilisateur passe **Space** de Local à World puis annule
- **THEN** la force revient à Local et le fichier enregistré n'a pas de clé `space`
