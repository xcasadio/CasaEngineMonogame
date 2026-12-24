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

### Requirement: Échelle monde égale à la taille dessinée

`Scale` SHALL rendre, axe par axe, l'échelle locale multipliée par l'étirement de cet axe du composant par ses parents, soit la longueur avec laquelle il est dessiné. Son signe sur chaque axe SHALL être celui du produit des échelles des parents sur l'axe de même nom, multiplié par celui de l'échelle locale : il SHALL rester constant quand un composant tourne, et la parité des miroirs SHALL être juste. Une écriture SHALL relire la valeur demandée ; un axe que les parents écrasent SHALL rester inchangé, et aucune valeur SHALL être NaN ou infinie sous un parent d'échelle nulle. La lecture et l'écriture SHALL ne rien allouer.

Source : `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs`

#### Scenario: Parent à l'échelle uniforme

- **WHEN** un enfant d'échelle 2 est sous un parent d'échelle 3
- **THEN** son échelle monde est 6

#### Scenario: Enfant tourné sous un parent étiré

- **WHEN** un enfant d'échelle 1 est sous un parent d'échelle (2, 1, 1), tourné de 0, 45 ou 90° autour de Z
- **THEN** son échelle monde est (2, 1, 1), (1,58, 1,58, 1) ou (1, 2, 1)

#### Scenario: Écriture sous un parent étiré

- **WHEN** on écrit (4, 4, 4) sur cet enfant tourné de 90°
- **THEN** il est dessiné à la taille (4, 4, 4) et relu à (4, 4, 4)

#### Scenario: Parent en miroir

- **WHEN** un enfant d'échelle 1 est sous un parent d'échelle (-1, 1, 1)
- **THEN** son échelle monde est (-1, 1, 1)

#### Scenario: Enfant qui tourne sous un miroir

- **WHEN** un enfant fait un tour complet sous un parent d'échelle (-2, 1, 1)
- **THEN** son échelle monde reste négative sur x et positive sur y et z à tous les angles

#### Scenario: Parent d'échelle nulle sur un axe

- **WHEN** un enfant d'échelle 4 est sous un parent d'échelle (0, 1, 1) et qu'on écrit (2, 2, 2)
- **THEN** son échelle locale devient (4, 2, 2)
