## ADDED Requirements

### Requirement: Zéro négatif conservé

Un document de données typées SHALL garder le signe d'un zéro négatif, à la lecture, à la création, à la modification et à la sauvegarde. La valeur relue MUST avoir les mêmes bits que la valeur écrite, en `float` et en `double`.

Source : `CasaEngine/Framework/Assets/Data/TypedDataSchemaRegistry.cs`, `CasaEngine.EditorServices/TypedDataAssetSerializer.cs`

#### Scenario: Aller-retour par le disque

- **WHEN** un document est créé avec la valeur `-0.0f`, sauvé puis relu
- **THEN** les bits de la valeur relue sont `0x80000000`

#### Scenario: Littéral écrit à la main

- **WHEN** un fichier contient `-0`, `-0.0` ou `-0e0` dans un champ réel
- **THEN** la valeur lue est un zéro négatif

#### Scenario: Changement de signe seul

- **WHEN** une valeur passe de `0.0` à `-0.0` par une modification du document
- **THEN** la modification est écrite

#### Scenario: Grand réel

- **WHEN** un document est créé avec la valeur `-2.738427007729792E+19`, sauvé puis relu
- **THEN** la valeur relue a les mêmes bits
