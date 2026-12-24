## ADDED Requirements

### Requirement: Lissage d'un ruban d'effet

Un élément `trail` SHALL accepter `smoothing`, dans ses deux modes. Le ruban SHALL alors suivre une courbe qui passe par chaque échantillon, découpée en segments d'au plus `max_segment_length` mètres, dans la limite de `max_subdivisions` morceaux par segment. Sans `smoothing`, le ruban MUST rester identique.

Source : ADR-0418

#### Scenario: Arc rapide

- **WHEN** une lame décrit un arc de cercle de 1 m de rayon, avec un échantillon tous les 30 degrés et un lissage de huit morceaux
- **THEN** le ruban passe par chaque échantillon et reste à moins de 1 cm du cercle entre les échantillons intérieurs, et à moins de 2,5 cm sur les segments de bout

#### Scenario: Ruban existant

- **WHEN** un `.vfx` sans `smoothing` est joué
- **THEN** ses quads et leur ordre sont ceux d'avant ce changement

### Requirement: Format et édition du lissage

`smoothing` SHALL demander la nouvelle version de `.vfx` ou la version 8 de `.particle`, et être refusé avec son chemin dans une version plus ancienne. La validation SHALL refuser une longueur nulle ou négative et des subdivisions hors de 2 à 16. Les deux inspecteurs SHALL éditer ce réglage, avec annulation, sauvegarde et aperçu.

Source : ADR-0418 ; `CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs`

#### Scenario: Activer puis annuler

- **WHEN** l'utilisateur active le lissage puis annule
- **THEN** le ruban redevient anguleux et l'asset garde sa version d'avant
