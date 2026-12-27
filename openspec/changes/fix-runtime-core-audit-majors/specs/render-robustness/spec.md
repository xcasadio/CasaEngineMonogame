# Spec Delta

## Purpose

Fixer ce que fait le rendu devant un objet, une ressource ou une taille inattendus.

## ADDED Requirements

### Requirement: Objet à position invalide

Le rendu SHALL sauter un objet transparent dont la position est invalide et dessiner les autres, avec un avertissement. Source : `CasaEngine/Framework/Rendering/Draw/ViewTransparentQueue.cs`.

#### Scenario: Position non finie

- **WHEN** un objet transparent a une position non finie
- **THEN** le reste de l'image est complet et un avertissement nomme le maillage

### Requirement: Texture d'ombre refusée

Une texture d'ombre impossible à créer SHALL donner un avertissement avec sa taille, sans nouvel essai à la même taille. Source : `CasaEngine/Framework/Rendering/Draw/ShadowPass.cs`.

#### Scenario: Taille excessive

- **WHEN** la taille demandée est refusée
- **THEN** l'image est dessinée sans ombres et un seul avertissement donne la taille

### Requirement: Cible par taille de vue

Le rendu SHALL garder une cible par taille de vue au lieu de la recréer à chaque image. Source : `CasaEngine/Framework/Rendering/RenderPipeline.cs`.

#### Scenario: Écran partagé inégal

- **WHEN** deux vues avec ombres diffèrent d'un pixel
- **THEN** aucune cible n'est créée après la première image

### Requirement: Ciel sans effet sur les états

Le ciel dégradé SHALL rendre les états graphiques qu'il a trouvés. Source : `CasaEngine/Framework/Rendering/SkyBackgroundViewPipeline.cs`.

#### Scenario: Dessin après le ciel

- **WHEN** le ciel a été dessiné
- **THEN** les états graphiques sont ceux d'avant

### Requirement: Panorama absent signalé

Un panorama absent du disque SHALL donner un avertissement avec son chemin. Source : `CasaEngine/Framework/Rendering/Environment/PanoramaEnvironmentGenerator.cs`.

#### Scenario: Image supprimée

- **WHEN** le fichier du panorama n'existe plus
- **THEN** le ciel de repli est dessiné et un seul avertissement donne le chemin
