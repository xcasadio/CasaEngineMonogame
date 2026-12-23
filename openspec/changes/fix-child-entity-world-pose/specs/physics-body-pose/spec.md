# Spec Delta

## Purpose

Décrire comment la pose d'un corps dynamique simulé revient dans la scène, y compris quand le composant physique appartient à une entité enfant.

## ADDED Requirements

### Requirement: Corps dynamique piloté en coordonnées monde

Le moteur SHALL, à chaque mise à jour, donner au composant parent d'un corps dynamique la pose locale qui place le composant physique à la pose monde du corps, quels que soient les parents de l'entité. L'échelle locale et la pose de l'entité parente SHALL rester inchangées.

Source : `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs`

#### Scenario: Entité enfant sous un parent déplacé et tourné

- **WHEN** un corps dynamique d'une entité enfant tombe sous un parent déplacé et tourné
- **THEN** l'entité enfant est dessinée à la pose du corps, et le parent ne bouge pas

#### Scenario: Parent déplacé pendant la simulation

- **WHEN** un script déplace l'entité parente d'un corps dynamique
- **THEN** l'enfant reste à la pose monde que donne la simulation

#### Scenario: Entité de premier niveau

- **WHEN** l'entité n'a pas de parent et le composant physique n'a pas de décalage local
- **THEN** la racine de l'entité prend exactement la pose du corps
