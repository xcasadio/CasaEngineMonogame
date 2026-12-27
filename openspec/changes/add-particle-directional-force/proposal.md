# Proposal

## Why

Rien ne pousse aujourd'hui des particules dans une direction choisie, avec une intensité qui change pendant leur vie : vent, souffle, fumée qui monte puis ralentit, jet dévié du côté où l'émetteur regarde.

`simulation.gravity` est la seule accélération de direction fixe. Elle n'a ni courbe ni plage par particule, et son repère dépend de la simulation : axes du monde en `World`, axes de l'émetteur en `Local`. On ne choisit donc ni « suit l'émetteur » en `World`, ni « reste dans le monde » en `Local`.

Équivalents modernes :

- Unity, [Force over Lifetime](https://docs.unity3d.com/Manual/PartSysForceOverLifeModule.html) : une force par axe, avec courbe, et `Space` `Local` ou `World` ;
- Unreal Niagara, [Particle Update](https://dev.epicgames.com/documentation/en-us/unreal-engine/particle-update-group-reference-for-niagara-effects-in-unreal-engine) : `Acceleration Force`, et `Linear Force` dans un repère choisi ;
- Godot, `gravity` de [ParticleProcessMaterial](https://docs.godotengine.org/en/stable/classes/class_particleprocessmaterial.html), et les [attracteurs](https://docs.godotengine.org/en/stable/tutorials/3d/particles/attractors.html) dont `directionality` vaut 1 : ils poussent le long de leur axe −Z local.

**Règle moderne.** Le moteur se comporte comme Unity, Unreal ou Godot, sans exception propre à une plateforme d'origine ; un jeu n'a pas à contourner une feature du moteur dans son code.

## What Changes

- **Un type de plus dans `simulation.forces`** ([ADR-0439](../../../docs/decisions/0439-particle-forces.md)) : `directional`, une accélération en m/s² le long de `axis`.
- **Un repère**, `space` : `local` (axes de l'émetteur, par défaut) ou `world`.
- **Le reste est repris tel quel** : `strength` (plage tirée une fois par particule, comme les autres forces) et `over_lifetime`.
- **Résultat indépendant de la cadence** sans sol : la vitesse et la position données par cette force sont exactes à chaque pas (limites dans `design.md`, décision 4).
- **Format `.particle` version 10**, écrite seulement si un émetteur a une force `directional`.
- **Éditeur** : le type, le repère, la direction, l'intensité et la courbe dans le groupe **Forces** ; une flèche dans l'aperçu.
- **Démonstration** : un état de plus dans `ParticleModulesDemo` et un `.particle` d'exemple.

### Faits vérifiés (sur `56f758009`)

- La gravité s'ajoute sans changement de repère (`ParticleRuntimeModuleInterfaces.cs:256`), et une particule `Local` est placée par la matrice de l'émetteur au dessin (`ParticleEmitterRuntime.cs:521`). En `Local`, elle suit donc l'émetteur ; `docs/engine/particles.md` le dit déjà.
- Les forces sont placées à chaque pas, en `World` seulement (`ParticleRuntimeModuleInterfaces.cs:49-55`), avec la matrice **courante** de l'émetteur.
- Les accélérations sont en Euler semi-implicite : la vitesse, puis la position (`ParticleRuntimeModuleInterfaces.cs:263-275`). Avec 10 m/s² pendant 1 s, la vitesse est exacte, mais la distance vaut 5,33 m à 15 pas/s, 5,17 m à 30 et 5,08 m à 60, au lieu de 5 m.
- Chaque force a déjà une intensité tirée par particule, sans tirage quand `min = max` (`ParticleForceField.Draw`).
- La version courante est 8 (`ParticleEffectAsset.cs:12`). `feat/effect-captures` et `feat/visual-effect-beam` ne la changent pas et n'ajoutent aucune clé au `.particle`.

### Hors périmètre

- Changer l'intégration ou le repère de `gravity`, d'`attraction` ou de `vortex` : les effets existants bougeraient.
- Nouvelle direction tirée à chaque image (`Randomize` d'Unity), bruit, turbulence, atténuation selon la distance.

## Capabilities

### New Capabilities

Aucune.

### Modified Capabilities

- `particle-simulation` : ajout de la force directionnelle. La capacité est créée par `add-particle-forces`, qui n'est pas encore archivé ; ce changement ne fait qu'ajouter des exigences.

## Impact

- **Runtime** : `ParticleForce.cs`, `ParticleForceField.cs`, `FloatCurve.cs`, `ParticleRuntimeModuleInterfaces.cs`, `ParticleEffectAsset.cs`, `ParticleEffectAssetJsonSerializer.cs` ; écriture dans `ParticleEffectAssetJsonWriter.cs` (`CasaEngine.EditorServices`).
- **Éditeur** : `ParticleAssetInspectorPanel.cs`, `EditorParticleWireOverlayRenderer.cs`. `ParticleAssetInspectorPanel.cs` est aussi modifié par `feat/visual-effect-beam`, qui en sort les éditeurs de courbe : conflit de fusion possible, mais sur d'autres lignes.
- **Tests** : `CasaEngine.Tests/Particles/`, `CasaEngine.Tests/Editor/`.
- Un `.vfx` ne change pas : un élément `particles` profite des forces de son asset.

## Documentation Impact

- **Engine** : `docs/engine/particle-system-features.md` (forces, version 10, limites), `docs/engine/particles.md`.
- **Editor** : `docs/editor/particles-editor.md` (groupe **Forces**, flèche).
- **Architecture** : `docs/architecture/particles.md` (ordre d'intégration).
- **Tutorials** : aucun changement.
- **ADR** : ADR-0548, `Proposed`, écrite avec le code.
- **Screenshots** : une capture du nouvel état de la démo.
- **Examples** : `ParticleModulesDemo`, `Projects/SampleProject/Particles`.
- **Documentation validation** : `docs/documentation-coverage.md` (S19) et les contrôles de `Tools/check_docs.py --strict`.
