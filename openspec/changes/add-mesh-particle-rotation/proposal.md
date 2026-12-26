# Proposal

## Why

Une particule en maillage reçoit à sa naissance l'orientation de l'émetteur et un lacet tiré au hasard (`ParticleInitialModule.MeshYawDegrees`, `ParticleRuntimeModuleInterfaces.cs:112-118`), puis ne tourne plus. Un éclat de roche, une douille ou un débris glisse donc dans l'air sans culbuter, et rebondit sans rien perdre de visible. La documentation le note : « no […] angular motion of meshes » (`docs/engine/particle-system-features.md`, Limits).

Le rebond au sol, lui, existe déjà : restitution, vitesse gardée le long du sol, repos (`ParticleEmitterDefinition.cs:218-236`, ADR-0371, ADR-0374). Le lacet initial aussi. Il manque la rotation dans le temps et son amortissement.

Il manque aussi l'orientation par rapport au mouvement ou au regard : un projectile en maillage ne pointe pas où il va, et un halo ou une étoile modelés ne font pas face à la caméra. Il faut aujourd'hui un élément `mesh` par objet.

Équivalents modernes, lus dans les documentations officielles :

- Unity, [Rotation over Lifetime](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysRotOverLifeModule.html) : `Separate Axes`, une vitesse angulaire par axe X, Y et Z, avec courbe ;
- Unreal Niagara, [Particle Update](https://dev.epicgames.com/documentation/en-us/unreal-engine/particle-update-group-reference-for-niagara-effects-in-unreal-engine) : `Mesh Rotation Force` ;
- Unreal Niagara, [ENiagaraMeshFacingMode](https://dev.epicgames.com/documentation/unreal-engine/API/Plugins/Niagara/ENiagaraMeshFacingMode) : `Default`, `Velocity`, `Camera Position`, `Camera Plane`.

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## What Changes

Pour un émetteur en mode de rendu `Mesh` :

- **À la naissance** (`initial`) : une rotation de départ et une vitesse angulaire, chacune entre un minimum et un maximum par axe, en degrés et en degrés par seconde.
- **Pendant la vie** (`simulation`) : une courbe qui multiplie la vitesse angulaire, et un amortissement angulaire en 1/s.
- **Au rebond** (`collision`) : `angular_retention`, la part de vitesse angulaire gardée à chaque contact, de 0 à 1. Une particule au repos ne tourne plus.
- **Orientation de base** (`renderer.mesh_alignment`) : `emitter` (celle d'aujourd'hui, par défaut), `velocity` (l'avant du modèle pointe dans le sens du déplacement) ou `camera_plane` (le modèle prend l'orientation de la caméra). La rotation propre s'y ajoute.
- **Format `.particle` version 8**, commune au chantier, écrite seulement si une de ses nouveautés est utilisée.
- **Éditeur** : lignes dans Initialization, Simulation, Collision, Rendering et Curves, montrées seulement en mode `Mesh`.
- **Démonstration** : des débris qui culbutent et rebondissent, des projectiles orientés selon leur vitesse et des halos face à la caméra, ajoutés à `ParticleModulesDemo`.

### Faits vérifiés

- `Rotation` et `AngularVelocity` d'une particule tournent un panneau dans le plan de l'écran, pas un maillage (`Particle.cs:15-16`, ADR-0371).
- L'orientation d'un maillage en simulation `World` est figée à la naissance (`Particle.WorldMeshOrientation`).
- La boîte englobante d'un émetteur `Mesh` se calcule avec l'orientation de naissance, et sert à éliminer ce qui est hors champ (`ParticleEmitterRuntime.UpdateBounds`).
- Les particules sont dessinées au pas de l'horloge, sans interpolation entre deux pas (ADR-0378).

### Hors périmètre

- Une rotation qui dépend du point d'impact, de la friction ou de la forme : c'est un corps physique, pas une particule.
- L'élément `mesh` d'un `.vfx` face à la caméra : un autre chantier le traite. Les deux doivent suivre **la même loi** et partager la même fonction (voir « Coordination »).
- La rotation des panneaux, inchangée.

## Coordination

Le chantier des éléments d'effet donne à un `mesh` de `.vfx` un mode face à la caméra. Une seule loi pour les deux (décision du coordinateur du 2026-12-24) : le modèle prend l'orientation de la caméra, son avant (`Vector3.Forward`, −Z) dans le sens du regard et son haut sur celui de la caméra. Le premier des deux chantiers fusionné apporte la fonction ; l'autre l'utilise.

## Capabilities

### New Capabilities

- `particle-simulation` : ce changement y ajoute la rotation propre des particules en maillage (la capacité est créée par `add-particle-forces`).

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `Particle.cs`, `ParticleEmitterDefinition.cs`, `ParticleRuntimeModuleInterfaces.cs`, `ParticleMeshResources.cs`, `ParticleRenderPacketExtractor.cs`, `ParticleRenderSnapshot.cs`, `ParticleEffectAssetJsonSerializer.cs`, `ParticleEffectAsset.cs`.
- **Éditeur** : `ParticleAssetInspectorPanel.cs`.
- **Tests** : `CasaEngine.Tests/Particles/`.

## Documentation Impact

- **Engine** : `docs/engine/particles.md`, `docs/engine/particle-system-features.md` (rotation, orientation de base, version 8, limites).
- **Editor** : `docs/editor/particles-editor.md` (nouvelles lignes).
- **Architecture** : aucun changement.
- **Tutorials** : aucun changement.
- **ADR** : [ADR-0408](../../../docs/decisions/0408-mesh-particles-rotate-on-three-axes.md), `Proposed`.
- **Screenshots** : une capture de la démo.
- **Examples** : `ParticleModulesDemo`, `Projects/SampleProject/Particles`.
- **Documentation validation** : `docs/documentation-coverage.md` (S19) et les contrôles de `Tools/check_docs.py`.
