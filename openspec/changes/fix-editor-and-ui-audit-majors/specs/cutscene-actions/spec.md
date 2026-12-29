# Spec Delta

## Purpose

Étendre la lecture tolérante des valeurs à toutes les actions de cutscene.

## MODIFIED Requirements

### Requirement: Valeurs JSON communes

Le moteur SHALL lire une couleur comme `[r, g, b]` (opaque) ou `[r, g, b, a]` avec des entiers de 0 à 255, un vecteur comme `{ "x", "y", "z" }` de trois nombres finis, et un nom d'énumération par sa chaîne exacte ; toute valeur mal formée, de n'importe quelle action, SHALL être conservée comme erreur de format par clé et rapportée par la validation plutôt que levée ou remplacée en silence.

Source : `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: Couleur à deux composantes

- **WHEN** `color` vaut `[255, 0]`
- **THEN** l'erreur de format de `color` indique `[r, g, b]` ou `[r, g, b, a]`

#### Scenario: Mélange inconnu

- **WHEN** `blend_mode` de FadeScreen porte un nom inconnu
- **THEN** la validation produit une erreur qui nomme `blend_mode`

#### Scenario: Durée en texte

- **WHEN** `seconds` de Wait vaut `"deux"`
- **THEN** la cutscene se charge et la validation produit une erreur qui nomme `seconds`
