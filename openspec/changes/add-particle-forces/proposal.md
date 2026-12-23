# Proposal

## Why

Une particule ne suit aujourd'hui que sa vitesse de départ, une gravité constante, un frein (`Drag`), un amortissement par axe et une courbe qui multiplie sa vitesse (`ParticleRuntimeModuleInterfaces.cs:186-232`). La documentation le dit : « No force fields » (`docs/engine/particle-system-features.md`, Limits).

Des effets courants restent donc impossibles sans code de jeu : étincelles aspirées depuis une coquille jusqu'à un point, anneau qui tourne autour d'un personnage et dont le rayon change, débris en spirale montante, jet radial, tourbillon.

Équivalents modernes, lus dans les documentations officielles :

- Unity, [Velocity over Lifetime](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysVelOverLifeModule.html) : `Orbital` X/Y/Z autour du centre, `Offset` du centre d'orbite, `Radial`, courbes dans le temps ;
- Unreal Niagara, [Particle Update](https://dev.epicgames.com/documentation/en-us/unreal-engine/particle-update-group-reference-for-niagara-effects-in-unreal-engine) : `Point Attraction Force`, `Vortex Force` autour d'un axe ;
- Godot, [ParticleProcessMaterial](https://docs.godotengine.org/en/stable/classes/class_particleprocessmaterial.html) : `orbit_velocity`, `radial_velocity` (négative vers le pivot), `radial_accel`, `tangential_accel`.

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## What Changes

- **Une liste ordonnée de forces par émetteur**, `simulation.forces`, avec quatre types :

  | Type | Effet | Unité |
  |---|---|---|
  | `attraction` | accélère vers un point ou un axe ; négatif, repousse | m/s² |
  | `vortex` | accélère le long du cercle autour d'un axe | m/s² |
  | `orbit` | fait tourner la position autour d'un axe, rayon et hauteur gardés | degrés/s |
  | `radial` | éloigne d'un point ou d'un axe ; négatif, rapproche sans dépasser le centre | m/s |

- **Pour chaque force** : centre, axe, intensité entre un minimum et un maximum tirée une fois par particule, courbe sur la vie de la particule.
- **Format `.particle` version 8**, commune au chantier, écrite seulement si une de ses nouveautés est utilisée.
- **Éditeur** : un groupe **Forces** (ajout, retrait, ordre, champs, courbe), visible dans la vue d'ensemble de l'émetteur, et un repère du centre et de l'axe dans l'aperçu.
- **Démonstration** : quatre émetteurs ajoutés à `ParticleModulesDemo`, un par type.

### Faits vérifiés

- La gravité est intégrée avant le déplacement, l'amortissement après (`ParticleRuntimeModuleInterfaces.cs:189-232`).
- Avec un sol, le vol et l'instant de rebond se calculent sous accélération **constante** (`ParticleRuntimeModuleInterfaces.cs:423-439`).
- Les nouveaux tirages aléatoires sont ajoutés après les anciens pour garder les séquences existantes (`ParticleRuntimeModuleInterfaces.cs:81-124`).
- `FloatCurve` a des clés linéaires et aucune intégrale (`CasaEngine/Framework/Particles/Authoring/FloatCurve.cs`).

### Hors périmètre

- Un centre posé sur une autre entité. Aucun besoin connu ne le demande : l'émetteur d'un `.vfx` est déjà ancré là où les particules convergent (design, décision 7).
- Bruit, turbulence, champs de vecteurs, atténuation selon la distance.
- Une force et un sol dans le même émetteur : refusé, avec la raison (design, décision 6).

## Capabilities

### New Capabilities

- `particle-simulation` : mouvement d'une particule dans le temps ; ce changement y écrit les forces.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `ParticleEmitterDefinition.cs`, un nouveau fichier pour les forces, `FloatCurve.cs` (intégrale), `ParticleRuntimeModuleInterfaces.cs`, `ParticleEmitterRuntime.cs`, `ParticleEffectAssetJsonSerializer.cs`, `ParticleEffectAsset.cs`.
- **Éditeur** : `ParticleAssetInspectorPanel.cs`, la vue d'ensemble de l'émetteur, `ParticlePreviewViewport.cs`.
- **Tests** : `CasaEngine.Tests/Particles/`.
- Le `.vfx` ne change pas : un élément `particles` profite des forces de son asset.

## Documentation Impact

- **Engine** : `docs/engine/particles.md`, `docs/engine/particle-system-features.md` (forces, version 8, limites).
- **Editor** : `docs/editor/particles-editor.md` (groupe Forces, repère).
- **Architecture** : `docs/architecture/particles.md` (ordre d'intégration).
- **Tutorials** : aucun changement.
- **ADR** : [ADR-0407](../../../docs/decisions/0407-particle-forces.md), `Proposed`.
- **Screenshots** : une capture par type de force.
- **Examples** : `ParticleModulesDemo`, `Projects/SampleProject/Particles`.
- **Documentation validation** : `docs/documentation-coverage.md` (S19) et les contrôles de `Tools/check-docs.sh`.
