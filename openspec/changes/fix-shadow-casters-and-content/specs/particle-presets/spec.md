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

### Requirement: Boutons de dégradé de naissance

L'éditeur SHALL ne proposer sur la ligne « Start Gradient » que des boutons dont le dégradé a un alpha non nul à t = 0. La ligne « Color Lifetime » garde tous les dégradés, Fire, Smoke et Magic compris.

Source : `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`

#### Scenario: Boutons des deux lignes

- **WHEN** l'utilisateur ouvre les deux lignes de dégradé d'un émetteur
- **THEN** Fire, Smoke et Magic sont sur « Color Lifetime » et pas sur « Start Gradient »

### Requirement: Dégradé de naissance refusé par commande

L'éditeur SHALL refuser les valeurs Fire, Smoke et Magic pour le dégradé de naissance (`startgradient` et ses synonymes) dans `particle.set_property` et `--set-particle-property`, avec une erreur qui renvoie à `colorlifetime`, sans modifier l'effet.

Source : `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`, `CasaEngine.Editor/Remote/EditorRemoteParticleCommands.cs`

#### Scenario: Valeur transparente à la naissance

- **WHEN** une commande pose `startgradient` à `fire`
- **THEN** elle est refusée avec une erreur, et l'effet et son historique ne changent pas

#### Scenario: Même valeur sur la vie de la particule

- **WHEN** une commande pose `colorlifetime` à `fire`
- **THEN** elle est acceptée
