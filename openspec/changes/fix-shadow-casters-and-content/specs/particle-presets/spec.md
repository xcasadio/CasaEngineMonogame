# Spec Delta

## Purpose

Décrire ce que garantissent les effets de particules que l'éditeur crée à partir d'un préréglage : des particules visibles, avec une couleur qui évolue pendant leur vie.

## ADDED Requirements

### Requirement: Préréglages visibles

L'éditeur SHALL créer, pour chaque préréglage d'émetteur, des particules dont l'alpha est supérieur à 0 au milieu de leur vie. Le dégradé de vie du préréglage SHALL être porté par `ColorOverLifetime`, `StartColor` n'étant lu qu'à la naissance de la particule.

Source : `CasaEngine/Framework/Particles/` (`StartColor.Evaluate(0)`), `CasaEngine.Editor/GameEditor.cs`

#### Scenario: Nouvel effet de feu

- **WHEN** l'utilisateur crée un effet avec le préréglage Fire Loop
- **THEN** les particules apparaissent, changent de couleur et s'éteignent

#### Scenario: Émetteur par défaut

- **WHEN** l'utilisateur ajoute un émetteur sans choisir de préréglage
- **THEN** ses particules sont visibles
