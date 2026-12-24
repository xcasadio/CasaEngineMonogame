## ADDED Requirements

### Requirement: Panneau étiré par la vitesse

Le moteur SHALL fournir le mode de rendu `StretchedBillboard`. Le panneau SHALL faire face à la caméra autour de la direction de la vitesse réelle de la particule, orbites et radiales comprises, dès sa naissance, avec une longueur de `taille Y × length_scale + vitesse × speed_scale`, `speed_scale` étant en secondes. Les autres modes MUST rester identiques.

Source : ADR-0409 ; `CasaEngine/Framework/Particles/Rendering/ParticleRenderPacketExtractor.cs`

#### Scenario: Étirement

- **WHEN** une particule de taille (0,1 ; 0,2) se déplace à 10 m/s, avec `length_scale` 1 et `speed_scale` 0,05
- **THEN** son panneau mesure 0,1 m de large et 0,7 m de long, dans la direction du déplacement

#### Scenario: Particule arrêtée

- **WHEN** la particule s'arrête après s'être déplacée
- **THEN** le panneau garde sa dernière direction, avec une longueur de `taille Y × length_scale`

#### Scenario: Trait sans vitesse

- **WHEN** une particule naît sans vitesse sur une sphère, avec `length_scale` 5
- **THEN** son panneau est dirigé selon la direction d'émission, avec une longueur de cinq fois sa taille Y

#### Scenario: Convergence dès la naissance

- **WHEN** une particule naît sans vitesse sur une sphère et qu'une radiale de −2 m/s agit
- **THEN** dès le premier pas dessiné, l'avant du panneau est tourné vers le centre et sa longueur compte les 2 m/s

#### Scenario: Anneau dès la naissance

- **WHEN** une particule naît sans vitesse et qu'une orbite agit
- **THEN** dès le premier pas dessiné, le panneau est tangent au cercle

#### Scenario: Intensité HDR

- **WHEN** la particule a une intensité de 2,0
- **THEN** le panneau étiré donne la même lumière qu'un panneau de même couleur et de même intensité

#### Scenario: Vue dans l'axe

- **WHEN** la particule se déplace exactement vers la caméra
- **THEN** le panneau est dessiné sans valeur non finie

### Requirement: Dégradé d'un panneau étiré

`stretch_front_color` et `stretch_back_color` SHALL multiplier la couleur de la particule à l'avant et à l'arrière du panneau, avec une interpolation linéaire entre les deux.

Source : ADR-0409

#### Scenario: Deux couleurs

- **WHEN** l'avant est blanc et l'arrière bleu
- **THEN** le milieu du panneau a la couleur à mi-chemin des deux

### Requirement: Format du panneau étiré

Un fichier `.particle` qui utilise `StretchedBillboard` ou un module `trail` SHALL être écrit en version 8. Ces clés dans une version inférieure MUST être refusées avec leur chemin.

Source : ADR-0409 ; `CasaEngine/Framework/Particles/Serialization/ParticleEffectAssetJsonSerializer.cs`

#### Scenario: Fichier existant

- **WHEN** un `.particle` sans aucune nouveauté de la version 8 est lu puis écrit
- **THEN** sa version et ses octets ne changent pas

### Requirement: Édition du panneau étiré

L'inspecteur SHALL montrer `length_scale`, `speed_scale` et les deux couleurs quand le mode est `StretchedBillboard` ; chaque modification MUST être annulable et visible dans l'aperçu.

Source : ADR-0409 ; `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`

#### Scenario: Choisir le mode

- **WHEN** l'utilisateur choisit `StretchedBillboard`
- **THEN** les réglages apparaissent et l'aperçu montre le panneau étiré
