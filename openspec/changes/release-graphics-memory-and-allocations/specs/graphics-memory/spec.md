## Purpose

Limites de la mémoire graphique et des allocations pendant une session.

## ADDED Requirements

### Requirement: Redimensionner ne fait pas grossir la mémoire
Le moteur SHALL libérer les surfaces de rendu des anciennes tailles pendant la session, et MUST NOT libérer une surface en service (source : `RenderTargetPool.cs`).

#### Scenario: Cent tailles
- **WHEN** une vue passe par cent tailles puis reste immobile
- **THEN** les surfaces des anciennes tailles sont libérées après le délai, et l'image reste juste

#### Scenario: Surface temporaire utilisée à chaque image
- **WHEN** une passe demande la même surface à chaque image
- **THEN** cette surface est réutilisée, sans nouvelle création

### Requirement: Un ciel qui change garde une mémoire bornée
Le nombre de ciels créés à partir de réglages (ciel procédural, atmosphère) SHALL avoir une limite, et un ciel affiché MUST NOT être libéré (source : `GeneratedAssetHandleCache`). Les cubes des panoramas du projet, sondes de réflexion comprises, ne comptent pas dans la limite.

#### Scenario: Cycle jour et nuit
- **WHEN** le ciel prend deux cents réglages différents
- **THEN** le nombre de ciels en mémoire ne dépasse pas la limite

#### Scenario: Retour sur une sonde de réflexion
- **WHEN** la caméra passe par un ciel et cinq sondes à panorama puis revient sur une sonde
- **THEN** la sonde rend le même cube, sans relire son fichier

### Requirement: Une erreur audio rend sa place
Une lecture qui échoue MUST rendre sa place, quelle que soit l'erreur (source : `MonoGameAudioBackend.cs`).

#### Scenario: Erreurs répétées
- **WHEN** autant de lectures que de places échouent, puis qu'un son valide est joué
- **THEN** le son valide est joué

### Requirement: Le dessin n'alloue pas
Le dessin des matériaux éclairés, des ombres animées et de la passe citée de `RenderPipeline.cs` MUST NOT allouer de mémoire gérée à chaque image.

#### Scenario: Scène stable
- **WHEN** une scène avec un personnage animé et son ombre est dessinée cent fois après la mise en route
- **THEN** ces trois chemins n'allouent rien
