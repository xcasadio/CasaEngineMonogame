# Spec Delta

## Purpose

Décrire la pose monde d'un composant de scène : comment elle se compose à travers les composants parents et les entités parentes, et ce que rendent les propriétés et les matrices monde.

## ADDED Requirements

### Requirement: Chaque parent appliqué une seule fois

Le moteur SHALL composer la pose monde d'un composant à travers un seul parent direct : son composant parent s'il en a un, sinon la racine de l'entité parente. Toutes les matrices monde, `Position`, `Orientation` et `Scale` SHALL suivre cette règle, sans mode de compatibilité.

Source : `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs`

#### Scenario: Modèle statique dans une entité enfant

- **WHEN** une entité enfant à la position locale 0 porte un cube, sous une entité en (10, 0, 0)
- **THEN** le cube est dessiné en (10, 0, 0), et le gizmo est au même endroit

#### Scenario: Composant sans parent

- **WHEN** un composant est la racine d'une entité de premier niveau
- **THEN** sa pose monde est exactement sa pose locale

### Requirement: Orientation monde composée

`Orientation` SHALL rendre la rotation de la matrice monde sans échelle du composant, et l'écrire SHALL donner au composant cette rotation monde. `Forward` et `Up` en découlent.

#### Scenario: Enfant tourné sous un parent non tourné

- **WHEN** un enfant est tourné de 90° sous un parent non tourné
- **THEN** son orientation monde est de 90°

#### Scenario: Annulation d'un déplacement

- **WHEN** l'utilisateur déplace au gizmo une entité enfant tournée, puis annule
- **THEN** la rotation locale de l'entité est celle d'avant le déplacement

### Requirement: Position monde composée

`Position` SHALL tenir compte de la rotation et de l'échelle du parent, et l'écrire puis la relire SHALL rendre la même valeur, à la précision des flottants, sauf sous un parent d'échelle nulle, où l'écriture est sans effet. Elle SHALL rendre la même valeur avec et sans interpolation de rendu quand la pose présentée est la pose logique.

#### Scenario: Lumière sous un parent tourné

- **WHEN** une lumière est à 10 en x sous un parent en (100, 0, 0) tourné de 90° autour de z
- **THEN** elle éclaire depuis (100, 10, 0)

#### Scenario: Enfant sous un parent mis à l'échelle

- **WHEN** un enfant est à 10 en x sous un parent à l'origine, d'échelle 3
- **THEN** sa position monde est (30, 0, 0), là où il est dessiné

#### Scenario: Écriture sous un parent tourné

- **WHEN** un script écrit la position monde d'un composant dont le parent est déplacé et tourné
- **THEN** la position relue est celle qui a été écrite

### Requirement: Pose sonore sans l'échelle du parent

Le moteur SHALL placer l'écoute et les sources sonores d'un composant par sa matrice monde sans échelle.

Source : `CasaEngine/Framework/Scene/Entities/Components/AudioScenePose.cs`

#### Scenario: Source sous un parent mis à l'échelle

- **WHEN** une source sonore est à 10 en x sous un parent à l'origine, d'échelle 3
- **THEN** elle est entendue depuis (10, 0, 0)

### Requirement: Échelle monde par produit

`Scale` SHALL rendre le produit de l'échelle locale et de celles des parents. Ce produit n'est pas exact sous un parent tourné à échelle non uniforme ; la matrice monde l'est.

#### Scenario: Parent à l'échelle uniforme

- **WHEN** un enfant d'échelle 2 est sous un parent d'échelle 3
- **THEN** son échelle monde est 6
