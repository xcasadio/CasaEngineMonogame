# Spec Delta

## Purpose

Décrire comment la pose d'un corps dynamique simulé revient dans la scène, y compris quand le composant physique appartient à une entité enfant.

## ADDED Requirements

### Requirement: Corps dynamique piloté en coordonnées monde

Le moteur SHALL, à chaque mise à jour, donner au composant parent d'un corps dynamique la pose locale qui place le composant physique à la pose monde du corps, quels que soient les parents de l'entité et le décalage local du composant physique. La pose monde du corps est la position où le composant est dessiné et sa rotation. L'échelle locale et la pose de l'entité parente SHALL rester inchangées.

Source : `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs`

#### Scenario: Entité enfant sous un parent déplacé et tourné

- **WHEN** un corps dynamique d'une entité enfant tombe sous un parent déplacé, tourné et mis à l'échelle
- **THEN** l'entité enfant est dessinée à la pose du corps, et le parent ne bouge pas

#### Scenario: Parent déplacé pendant la simulation

- **WHEN** un script déplace l'entité parente d'un corps dynamique
- **THEN** l'enfant reste à la pose monde que donne la simulation

#### Scenario: Corps décalé d'une entité de premier niveau

- **WHEN** le composant physique dynamique est décalé de 5 en y de la racine d'une entité sans parent
- **THEN** la racine reste à 5 sous le corps, et ne saute pas à la première mise à jour

#### Scenario: Entité de premier niveau

- **WHEN** l'entité n'a pas de parent et le composant physique n'a pas de décalage local
- **THEN** la racine de l'entité prend exactement la pose du corps

### Requirement: Corps placés sur l'objet dessiné

Le moteur SHALL placer les corps d'un `CollisionComponent`, les solides et le contrôleur de personnage à la position monde du composant, échelle des parents comprise. Les corps d'un `AnimatedSpriteComponent` qui n'est pas la racine SHALL être placés à la position où le sprite est dessiné, sans aucune rotation, puisque son image ne tourne pas avec le composant, et sans le déplacement d'une projection de rendu ; sous une projection dont la politique change d'espace, et pour un composant hors de l'arbre de la racine, ils SHALL être sur la racine. Les corps d'un `StaticSpriteComponent`, avec ou sans parent spatial, SHALL être placés là où le sprite est dessiné, avec sa rotation. La taille de chaque corps SHALL rester celle réglée sur lui.

Source : `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs`

#### Scenario: CollisionComponent sous un parent mis à l'échelle

- **WHEN** un `CollisionComponent` est à 10 en x sous un parent à l'origine, d'échelle 3
- **THEN** son corps est en (30, 0, 0), là où l'objet est dessiné, à la taille réglée sur lui

#### Scenario: Sprite animé décalé

- **WHEN** un `AnimatedSpriteComponent` non racine est décalé, et lui, la racine ou un parent tournés
- **THEN** ses corps sont à sa `Position`, sans rotation ; leur taille et le décalage de leurs volumes suivent le `LocalScale` de la racine, pas l'échelle du sprite

#### Scenario: Sprite animé sous une projection de rendu

- **WHEN** un `AnimatedSpriteComponent` décalé est sous un `RenderProjectionComponent`
- **THEN** si la politique rend où elle simule, ses corps sont à la place dessinée sans l'arrondi au pixel ; sinon ils sont sur la racine

#### Scenario: Sprite statique sous un parent tourné

- **WHEN** un `StaticSpriteComponent` à volumes de collision est sous un parent tourné, ou tourné et mis à l'échelle
- **THEN** le centre de chaque corps est là où le volume est dessiné, et le corps a la rotation du sprite, sans échelle

#### Scenario: Sprite statique tourné sans parent

- **WHEN** un `StaticSpriteComponent` à volumes de collision, sans parent, est tourné, ou tourné et mis à l'échelle, puis déplacé
- **THEN** le centre de chaque corps est là où le volume est dessiné, et le corps a la rotation du sprite, sans échelle

#### Scenario: Personnage sous un parent mis à l'échelle

- **WHEN** une entité enfant sous un parent mis à l'échelle porte un contrôleur de personnage et un `CollisionComponent`
- **THEN** le contrôleur et le corps sont au même endroit

#### Scenario: Corps au repos

- **WHEN** un corps dynamique au repos sous un parent mis à l'échelle est mis à jour de nombreuses fois
- **THEN** la pose de l'entité ne dérive pas
