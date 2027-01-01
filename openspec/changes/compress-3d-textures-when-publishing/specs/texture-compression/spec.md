# Spec Delta

## Purpose

Réduire la mémoire vidéo des textures 3D d'un jeu publié, seulement quand l'auteur le demande.

## ADDED Requirements

### Requirement: Compression demandée par l'asset

Une `.texture` SHALL accepter la clé facultative `compression`, avec la valeur `bc`. Sans elle, le moteur, l'éditeur et la publication MUST se comporter comme avant, et l'éditeur MUST ne pas l'ajouter au fichier.

#### Scenario: Ancien fichier

- **WHEN** l'éditeur ouvre puis enregistre une `.texture` sans cette clé
- **THEN** le fichier ne la contient pas

#### Scenario: Valeur inconnue

- **WHEN** la clé a une autre valeur
- **THEN** un avertissement nomme l'asset et l'image est utilisée sans compression

### Requirement: Publication compressée

La publication SHALL écrire une version compressée avec mipmaps de chaque `.texture` qui le demande, sans modifier le projet. Deux publications du même projet MUST donner les mêmes octets.

#### Scenario: Image opaque et image transparente

- **WHEN** deux textures demandent la compression, l'une opaque, l'autre avec de la transparence
- **THEN** la première est publiée en BC1 et la seconde en BC3, et le jeu les charge par les mêmes identifiants qu'avant

#### Scenario: Dimensions non acceptées

- **WHEN** la largeur ou la hauteur n'est pas un multiple de 4
- **THEN** la texture est publiée sans compression et le rapport la nomme

#### Scenario: Image aussi utilisée par un sprite

- **WHEN** un sprite utilise la même image
- **THEN** le sprite publié garde l'image sans perte

### Requirement: Lecture d'une texture compressée

Le jeu SHALL charger une image DDS simple en BC1 ou BC3 avec ses mipmaps. Un fichier invalide MUST donner une erreur qui le nomme.

#### Scenario: Fichier coupé

- **WHEN** le DDS finit avant son dernier niveau
- **THEN** le chargement échoue avec le nom du fichier

### Requirement: Aperçu de la compression

L'éditeur SHALL permettre de régler les mipmaps et la compression, d'annuler ce choix, et de voir l'image compressée avant de publier.

#### Scenario: Comparaison

- **WHEN** l'auteur demande l'aperçu compressé d'une texture
- **THEN** l'image compressée s'affiche avec les deux tailles, sans qu'aucun fichier change
