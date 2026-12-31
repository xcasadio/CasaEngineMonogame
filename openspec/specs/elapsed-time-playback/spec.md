# elapsed-time-playback Specification

## Purpose

Comportements du moteur dont le résultat dépend du temps écoulé et non du nombre de mises à jour.

## Requirements

### Requirement: La physique suit le temps écoulé
Les corps SHALL avancer à la même vitesse de 15 à 144 images par seconde, et le contact d'un pas intermédiaire MUST être signalé (source : `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs`).

#### Scenario: Chute à 30 et à 60 images par seconde
- **WHEN** le même corps tombe pendant une seconde aux deux cadences
- **THEN** il a parcouru la même distance

#### Scenario: Contact bref
- **WHEN** un corps traverse un capteur pendant le premier de deux pas d'une image
- **THEN** l'entrée dans le capteur est signalée

#### Scenario: Image très longue
- **WHEN** une image dure deux secondes
- **THEN** la physique avance de quatre pas et ne rattrape pas le reste

### Requirement: Un saut a une durée
Un saut sur walk mesh SHALL durer le temps demandé, quelle que soit la cadence, et MUST finir exactement sur sa cible (source : `CasaEngine/Framework/Scene/CharacterMotion/JumpMove.cs`).

#### Scenario: Pas variable
- **WHEN** un saut de 0,5 s joue à 30 puis à 144 mises à jour par seconde
- **THEN** il finit sur la cible après 0,5 s dans les deux cas

#### Scenario: Même saut qu'avant à pas fixe
- **WHEN** un saut de 15 pas est donné comme 15 fois la durée du pas
- **THEN** les positions de chaque pas sont celles d'avant

### Requirement: Le steering suit le temps écoulé
La vitesse d'un agent et la direction d'une errance SHALL évoluer de la même façon de 15 à 144 mises à jour par seconde, et MUST être inchangées à 60 (source : `CasaEngine/Framework/AI/Navigation/SteeringAgentComponent.cs`).

#### Scenario: Départ arrêté
- **WHEN** un agent part sous une force constante pendant une demi-seconde, à 30, 60 et 144 mises à jour par seconde
- **THEN** sa vitesse finale est la même

#### Scenario: Arrivée sous 60
- **WHEN** un agent va vers un point avec `Arrive` à 15 ou 30 mises à jour par seconde, avec l'un ou l'autre pont
- **THEN** il parcourt la même distance qu'à 60, à 0,3 unité ou 5 % près, et s'arrête

#### Scenario: Personnage piloté
- **WHEN** un agent pilote un contrôleur de personnage à toute cadence
- **THEN** son personnage va à la même vitesse

#### Scenario: Recul donné par le jeu
- **WHEN** le jeu donne une vitesse au corps d'un agent entre deux mises à jour, à 30, 60, 144, 240 ou à cadence irrégulière
- **THEN** le corps parcourt la même distance qu'à 60

#### Scenario: Freinage à l'arrêt
- **WHEN** la commande est nulle et `IdleBrakingFactor` est inférieur à 1
- **THEN** la vitesse restante après une demi-seconde est la même à 30, 60 et 144

### Requirement: Un axe de souris se presse selon la vitesse de la main
Un axe de souris SHALL être « pressé » selon la vitesse du mouvement et non selon la cadence (source : `CasaEngine/Framework/Input/InputMapping.cs`).

#### Scenario: Même geste à 60 et à 240
- **WHEN** la souris va à la même vitesse aux deux cadences
- **THEN** l'axe est pressé aux deux, ou à aucune

#### Scenario: Déplacement lu
- **WHEN** le jeu additionne la valeur de l'axe pendant le geste
- **THEN** il obtient la distance parcourue, sans changement
