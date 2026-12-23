# Spec Delta

## Purpose

Décrire quels objets projettent une ombre dans une vue, y compris ceux que la caméra ne voit pas, et ce qui les tient hors des autres passes de rendu.

## ADDED Requirements

### Requirement: Ombre des objets hors du champ de la caméra

Le moteur SHALL dessiner dans la carte d'ombre d'une vue tout maillage statique ou skinné qui projette une ombre et que l'index du monde trouve dans le volume de cette carte, même hors du champ de la caméra.

Source : `CasaEngine/Framework/Scene/World/World.cs`, `CasaEngine/Framework/Rendering/Draw/ShadowPass.cs`

#### Scenario: Arbre derrière la caméra

- **WHEN** les ombres sont actives et un arbre derrière la caméra est entre la lumière et le sol visible
- **THEN** son ombre apparaît sur le sol

#### Scenario: Personnage skinné hors champ

- **WHEN** un personnage skinné hors champ est dans le volume de la carte d'ombre
- **THEN** son ombre apparaît, dans sa pose courante

### Requirement: Casters hors champ absents des autres passes

Le moteur SHALL tenir un objet soumis pour sa seule ombre hors des passes de couleur, de la profondeur de scène et de la file transparente. Les sprites, les particules, la vidéo et l'interface SHALL ne pas entrer dans la liste des casters.

#### Scenario: Entité mixte hors champ

- **WHEN** une entité hors champ porte un maillage, un sprite et des particules
- **THEN** seul le maillage est soumis, et seulement à la carte d'ombre

### Requirement: Coût borné de la recherche des casters

Le moteur SHALL ne faire aucune recherche de casters pour une vue sans ombres actives ou sans lumière directionnelle à ombres. Avec les ombres actives, cette recherche SHALL ne rien allouer par image en régime établi.

#### Scenario: Ombres désactivées

- **WHEN** les ombres de la vue sont désactivées
- **THEN** le monde n'est interrogé qu'avec le volume de la caméra

#### Scenario: Régime établi

- **WHEN** la même scène à ombres est dessinée plusieurs fois
- **THEN** la recherche et la soumission des casters n'allouent rien après la première image
