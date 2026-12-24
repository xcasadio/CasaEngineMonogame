## ADDED Requirements

### Requirement: Mélange soustractif des particules

Le moteur SHALL fournir le mélange `Subtractive` pour un émetteur de particules. Chaque canal de couleur de la cible SHALL devenir `cible − couleur × alpha`, où `couleur` est la couleur finale de la particule, intensité HDR comprise ; l'alpha de la cible MUST rester inchangé.

Source : ADR-0438 ; `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs`

#### Scenario: Panneau soustractif opaque

- **WHEN** une particule de couleur (0,25 ; 0,5 ; 0) et d'alpha 1 est dessinée en `Subtractive` sur un fond (0,75 ; 0,75 ; 0,75)
- **THEN** le pixel vaut (0,5 ; 0,25 ; 0,75), à la précision de la cible

#### Scenario: Alpha nul

- **WHEN** une particule d'alpha 0 est dessinée en `Subtractive`
- **THEN** la cible ne change pas

### Requirement: Même soustraction pour un maillage

Un émetteur en mode de rendu `Mesh` SHALL accepter `Subtractive` et retirer la même valeur qu'un panneau de même couleur et de même alpha. `Multiply` SHALL rester refusé dans ce mode.

Source : ADR-0438 ; `CasaEngine/Framework/Particles/Authoring/ParticleEmitterDefinition.cs`

#### Scenario: Panneau et maillage de même couleur

- **WHEN** un panneau et un maillage blanc de même couleur de particule sont dessinés en `Subtractive` sur le même fond
- **THEN** les deux pixels sont égaux, à un niveau de la cible près

### Requirement: Format du mélange soustractif

Un fichier `.particle` dont un émetteur est `Subtractive` SHALL être écrit en version 8 ; un fichier qui n'utilise aucune nouveauté de la version 8 SHALL garder sa version d'avant. Le chargeur MUST refuser `Subtractive` dans un fichier de version inférieure, avec le chemin de la clé dans le message.

Source : ADR-0438 ; `CasaEngine/Framework/Particles/Serialization/ParticleEffectAssetJsonSerializer.cs`

#### Scenario: Fichier existant

- **WHEN** un fichier `.particle` sans aucune nouveauté de la version 8 est lu puis écrit
- **THEN** sa version et ses octets sont ceux d'avant ce changement

#### Scenario: Version trop ancienne

- **WHEN** un fichier de version 7 porte un émetteur `Subtractive`
- **THEN** le chargement échoue et le message nomme la clé et la version 8

### Requirement: Fond de l'aperçu des particules

L'aperçu d'un `.particle` SHALL offrir un choix de fond sombre, moyen ou clair. Ce choix MUST ne pas modifier l'asset ni créer d'entrée d'annulation. La miniature SHALL prendre le fond clair quand un émetteur actif est `Subtractive` ou `Multiply`.

Source : ADR-0438 ; `CasaEngine.Editor/Controls/ParticlePreviewViewport.cs`

#### Scenario: Changer le fond

- **WHEN** l'utilisateur choisit le fond clair
- **THEN** l'aperçu se redessine sur ce fond, et l'asset n'est pas marqué modifié
