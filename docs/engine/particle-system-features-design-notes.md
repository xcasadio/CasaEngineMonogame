# CasaEngine — Particle system: design notes

> **Status:** Design only
> **Verified against:** `2c6f8cae`
> **Verification:** code
> **Summary:** Specification passages for the particle system that the code does not contain: stackable modules, GPU simulation, overrides, advanced editor features, modern-engine feature catalogue, performance budgets and the roadmap beyond the fixed-module CPU V1.
> **Code:** none yet; the built V1 is described in [particle-system-features.md](particle-system-features.md) and the V2 direction in [particle-system-v1-v2-migration.md](particle-system-v1-v2-migration.md)

Ces passages sont repris de la specification fonctionnelle d'origine. Ils decrivent ce que le code ne contient pas. Quand un passage recoupe une fonctionnalite deja construite (flipbook, presets, undo/redo, hot reload), la description du document principal fait foi.

---

## V1 specification items that the code does not contain

- Stop action : `None`, `DisableComponent`, `DestroyEntity`, `NotifyOnly` (aucune `StopAction` dans le code).
- Prewarm simple pour les effets continus, comme feu ou fumee.
- Seed aleatoire optionnelle exposee a l'authoring : le seed n'est qu'un parametre du constructeur de `ParticleRuntimeInstance` (defaut 1).
- Custom data V1 optionnelle : `float Custom0`, `float Custom1`.
- Rotation over lifetime (seule l'`AngularVelocity` constante existe).
- Culling : option `AlwaysVisible` branchee sur le culling camera, et pause de la simulation quand l'effet est culle (le flag `AlwaysVisible` est stocke et expose mais aucun code de culling ne le lit).
- `ParticleMaterial` (texture, blend mode, shader/effect optionnel) : le module de rendu de l'emetteur porte directement ces champs, sans objet materiau.
- Reutilisation de `ParticleRuntimeInstance` par un pool pour les effets frequents.
- Rendu 2D sprite distinct du billboard 3D : `ParticleRenderMode.Sprite` existe dans l'enum et est serialise, mais le renderer dessine toujours des billboards face camera.

---

## Modules empilables

### ParticleModifier / Module

Bloc de comportement appliqué aux particules.

Exemples :

- `GravityModifier` ;
- `DragModifier` ;
- `ColorOverLifetimeModifier` ;
- `SizeOverLifetimeModifier` ;
- `VelocityOverLifetimeModifier` ;
- `RotationOverLifetimeModifier` ;
- `CollisionModifier`.

Pour la V1, les modifiers peuvent être codés sous forme de propriétés simples. Pour les versions avancées, ils deviennent des modules empilables comme dans les moteurs modernes.

---

## CPU d'abord, GPU ensuite

### 3.3 CPU d’abord, GPU ensuite

Pour CasaEngine / MonoGame, la V1 doit être **CPU based**.

Raisons :

- plus simple à debugger ;
- plus simple à sérialiser ;
- plus simple à prévisualiser dans l’éditeur ;
- suffisant pour une V1 2D/3D billboard ;
- compatible avec tous les backends MonoGame.

Ensuite, l’évolution moderne peut ajouter :

- rendu instancié GPU ;
- simulation GPU optionnelle ;
- compute shaders seulement si le backend choisi le supporte réellement ;
- fallback CPU obligatoire.

---

---

## Fenetre d'edition dediee

### 5.2 Fenêtre d’édition Particle Editor

Une fenêtre dédiée doit contenir :

```text
+---------------------------------------------------------------+
| Toolbar: Play Pause Stop Restart Loop SimSpeed Camera         |
+-------------------------+-------------------------------------+
| Emitters list           | Preview viewport                    |
| - Smoke                 |                                     |
| - Sparks                |        effet en temps réel           |
| - Flash                 |                                     |
+-------------------------+-------------------------------------+
| Properties / Modules                                          |
| Emission / Shape / Initial / Simulation / Renderer             |
+---------------------------------------------------------------+
| Timeline / Bursts / Events / Debug stats                       |
+---------------------------------------------------------------+
```

---

## Fonctionnalites d'edition non construites

Preview : fond transparent, noir, gris ou checkerboard ; afficher/masquer la grille ; camera 2D et/ou orbit camera 3D ; affichage du nombre de draw calls estime (le panneau de preview affiche deja particules vivantes, mortes, emises, tuees, max atteint et un temps CPU).

Edition des proprietes : start delay, parametres de forme (rayon, taille, angle, emission depuis la surface), rotation, angular velocity, gravity, drag, simulation space, render mode, sort mode, depth test/write, render queue, layer et `AlwaysVisible` sont serialises mais n'ont pas de champ dans l'inspecteur de `ParticleAssetInspectorPanel`. Duplication d'emetteurs, copier/coller de courbe, de gradient ou de module, recherche de proprietes, reset aux valeurs par defaut.

Fonctionnalités avancées :

- tangentes ;
- interpolation smooth ;
- bezier ;
- édition multi-courbes ;
- zoom/pan dans le graphe ;
- snapping ;
- preview de valeur sous le curseur.

### 5.8 Intégration PropertyGrid

Le système doit être compatible avec la future `PropertyGrid` CasaEngine/MGUI.

Contraintes :

- édition temps réel ;
- pas d’allocation excessive à chaque frame ;
- binding propre des propriétés ;
- undo/redo ;
- reset valeur par défaut ;
- indication des overrides ;
- validation des ranges.

---

## Versioning et overrides

Prévoir des migrations :

```csharp
public interface IAssetMigration
{
    int FromVersion { get; }
    int ToVersion { get; }
    void Migrate(JsonObject assetJson);
}
```

### 6.4 Overrides

Dès la V1 ou V1.5, prévoir la notion d’override :

```json
"overrides": {
  "SimulationSpeed": 0.8,
  "Emitters[Smoke].MaxParticles": 100
}
```

Cela permettra :

- d’utiliser le même effet avec des variations ;
- de modifier un effet par instance ;
- de préparer un système de prefab.

---

## 7.2 V1.5 — Qualité de production (éléments non construits)

Objectif : rendre le système confortable et fiable. Fonctionnalités restantes :

- duplication d’émetteurs ;
- drag & drop de textures ;
- édition avancée des courbes ;
- édition avancée des gradients ;
- billboards orientés velocity ;
- alignement caméra / monde / velocity ;
- préchauffage stable ;
- deterministic mode avec seed ;
- profiling détaillé.

## 7.3 V2 — Système modulaire

Objectif : passer d’un système à propriétés fixes vers un système extensible.

Fonctionnalités :

- modules empilables ;
- catégories de modules : Spawn, Initialize, Update, Render ;
- ordre de modules visible dans l’éditeur ;
- activation/désactivation par module ;
- presets de modules ;
- paramètres exposés ;
- système de blackboard/parameters ;
- bindings vers gameplay : intensité, couleur, taille, direction ;
- modules custom C# ;
- API d’extension editor/runtime.

Exemple de stack :

```text
Emitter: Sparks
  Spawn
    - Rate Over Time
    - Burst At Time
  Initialize Particle
    - Set Lifetime
    - Set Position From Cone
    - Set Velocity Random
    - Set Color Random Gradient
  Update Particle
    - Gravity
    - Drag
    - Color Over Lifetime
    - Size Over Lifetime
    - Kill When Below Plane
  Render
    - Sprite Billboard Renderer
```

## 7.4 V2.5 — Effets composés et événements

Objectif : créer des effets complexes sans code gameplay spécifique.

Fonctionnalités :

- sub emitters ;
- event on spawn ;
- event on death ;
- event on collision ;
- spawn child particles ;
- trails simples ;
- ribbons ;
- particules attachées à bones/sockets ;
- émission depuis mesh ;
- émission depuis texture/mask ;
- collisions simples avec sol/plan ;
- collisions avec primitives ;
- callbacks gameplay optionnels.

Exemples :

- une particule d’étincelle meurt → spawn mini flash ;
- une goutte touche le sol → spawn splash ;
- un projectile laisse une ribbon trail ;
- un mesh brûle → émission depuis ses vertices.

## 7.5 V3 — Rendu avancé

Objectif : obtenir un rendu proche des moteurs modernes.

Fonctionnalités :

- soft particles avec depth buffer ;
- distortion / refraction ;
- normal mapped particles ;
- lit particles ;
- shadow receiving optionnel ;
- particles affected by lights ;
- emissive particles ;
- bloom-friendly HDR color ;
- depth fading ;
- camera fading ;
- GPU instancing ;
- sorting par matériau/render queue ;
- atlas packing ;
- ribbon renderer robuste ;
- mesh particles ;
- decal particles ;
- volumetric-like particles via slicing ou impostors ;
- interaction avec la pipeline forward/deferred.

## 7.6 V4 — Simulation avancée / GPU

Objectif : supporter des volumes de particules élevés.

Fonctionnalités :

- simulation GPU optionnelle ;
- compute shader backend si disponible ;
- fallback CPU ;
- millions de particules pour effets non gameplay ;
- simulation en texture/buffer ;
- collisions depth buffer ;
- vector fields ;
- turbulence/noise fields ;
- attractors/repulsors ;
- curl noise ;
- signed distance fields optionnels ;
- LOD automatique ;
- fixed timestep optionnel ;
- simulation cache pour cinématiques.


---

## 8. Fonctionnalités avancées à prévoir

### 8.1 Modules modernes

#### Spawn modules

- Rate over time.
- Rate over distance.
- Burst.
- Spawn from event.
- Spawn from mesh.
- Spawn from texture mask.
- Spawn from spline/path.
- Spawn from gameplay trigger.

#### Initialize modules

- Lifetime.
- Position.
- Velocity.
- Acceleration.
- Color.
- Alpha.
- Size.
- Rotation.
- Mass.
- Custom data.
- Random frame.
- Random material variant.

#### Update modules

- Gravity.
- Drag.
- Force.
- Vortex.
- Attractor.
- Repulsor.
- Turbulence.
- Curl noise.
- Collision.
- Kill by age.
- Kill by distance.
- Kill by bounds.
- Color over lifetime.
- Size over lifetime.
- Velocity over lifetime.
- Rotation over lifetime.
- Texture frame over lifetime.
- Custom curve over lifetime.

#### Render modules

- Sprite billboard.
- Stretched billboard.
- Velocity aligned billboard.
- Mesh renderer.
- Ribbon renderer.
- Trail renderer.
- Decal renderer.
- Light renderer.
- UI renderer.

### 8.2 Champs de force

Types de forces :

- directionnelle ;
- point attractor ;
- point repulsor ;
- vortex ;
- turbulence ;
- wind zone ;
- noise field ;
- vector field importé ;
- gravity well.

Ces forces peuvent être :

- globales à la scène ;
- locales à un effet ;
- attachées à une entité ;
- limitées par volume.

### 8.3 Collisions

Niveaux possibles :

#### V1

- pas de collision ou collision plan simple.

#### V2

- collision avec plan ;
- collision avec AABB/sphere ;
- kill on collision ;
- bounce ;
- dampening ;
- spawn event on collision.

#### V3

- collision avec physics world ;
- collision depth buffer ;
- collision heightmap/tilemap ;
- collision signed distance field.

### 8.4 Trails et ribbons

Fonctionnalités :

- trail par particule ;
- ribbon entre particules ;
- width over lifetime ;
- color over lifetime ;
- texture tiling ;
- UV scrolling ;
- smoothing ;
- max segments ;
- lifetime des segments ;
- alignement caméra ;
- mode projectile/tracer.


### 8.5 Flipbooks : éléments non construits

- loop animation ;
- random row ;
- blending entre frames optionnel.

### 8.6 Particules éclairées

Fonctionnalités avancées :

- particules unlit ;
- particules lit ;
- normal map ;
- roughness/metallic optionnels ;
- contribution aux light buffers ;
- particules emissive ;
- lien avec bloom ;
- light spawn temporaire, par exemple flash d’explosion.

### 8.7 Interaction avec le gameplay

Le système doit exposer une API claire :

```csharp
particleSystem.Play();
particleSystem.Stop();
particleSystem.Restart();
particleSystem.SetFloat("Intensity", 2.0f);
particleSystem.SetColor("MainColor", Color.OrangeRed);
particleSystem.Emit(25);
particleSystem.EmitAt(position, count: 10);
```

Fonctionnalités :

- paramètres exposés ;
- overrides runtime ;
- trigger burst depuis code ;
- callbacks optionnels ;
- pas de dépendance gameplay dans le coeur du système.

---

---

### 9.2 Systèmes runtime

Créer des systèmes dédiés :

```text
ParticleSystemManager
  - crée/détruit les instances runtime
  - update simulation
  - gère pooling
  - expose API globale

ParticleRenderSystem
  - collecte les render packets
  - trie par caméra/render queue/material
  - remplit les buffers
  - exécute les draw calls

ParticleEditorService
  - preview isolée
  - gizmos
  - thumbnails
  - hot reload
```

### 9.3 Pipeline de rendu

Intégration souhaitée :

```text
Opaque geometry
Skybox
Transparent geometry
Particles alpha blended
Particles additive
Distortion particles
Post-processing / bloom
UI particles optionnelles
```

À prévoir selon le moteur :

- render queues ;
- blend states partagés ;
- depth buffer accessible ;
- camera-specific particle collection ;
- tri par distance pour transparence ;
- mode UI particles rendu dans MGUI ou overlay.

### 9.4 Multi-caméras et éditeur

Le système doit marcher avec :

- caméra jeu ;
- caméra éditeur ;
- plusieurs viewports ;
- preview asset isolée ;
- split screen ;
- rendu dans texture pour l’éditeur.

Une instance runtime ne doit pas être liée à une seule caméra. Le rendu doit produire des données consommables par chaque caméra.

---

## 10. Performance

### 10.1 Règles de base

- Aucune allocation par frame en simulation.
- Tableaux préalloués.
- Freelist pour particules mortes.
- Max particles strict.
- Batch par texture/material/blend mode.
- Culling avant rendu.
- Update seulement les instances actives.
- Éviter LINQ dans les boucles runtime.
- Éviter les delegates/events par particule.
- Utiliser des structs simples pour les particules.
- Mesurer simulation time et render time.

### 10.2 Budgets recommandés

Définir des budgets par qualité :

```text
Low quality:
  max global particles: 5 000
  max per effect: 500

Medium quality:
  max global particles: 20 000
  max per effect: 2 000

High quality:
  max global particles: 100 000+
  max per effect: 10 000+
```

Ces valeurs dépendent fortement du rendu, du tri, du backend et du hardware.

### 10.3 Profiling éditeur

Afficher dans le Particle Editor :

- particules vivantes ;
- particules émises par seconde ;
- particules mortes par seconde ;
- max particles atteint ;
- simulation CPU time ;
- render CPU time ;
- draw calls ;
- nombre de matériaux/textures ;
- mémoire estimée ;
- overdraw approximatif si possible.

### 10.4 LOD

Fonctionnalités avancées :

- réduire rate over time avec la distance ;
- réduire max particles ;
- désactiver certains émetteurs ;
- changer texture/material ;
- désactiver collisions ;
- désactiver lighting ;
- remplacer par sprite impostor ;
- cull complet au-delà d’une distance.

---

## 11. UX éditeur moderne

### 11.1 Organisation des propriétés

L’éditeur doit éviter un énorme panneau plat.

Organisation recommandée :

```text
Particle Effect
  General
  Parameters
  Emitters
    Emitter: Smoke
      General
      Emission
      Shape
      Initial
      Simulation
      Renderer
      Debug
```

### 11.2 Recherche et filtres

Fonctionnalités utiles :

- recherche de propriété ;
- masquer propriétés avancées ;
- afficher seulement les valeurs modifiées ;
- afficher seulement les modules actifs ;
- favoris ;
- reset section.


### Presets non construits

Presets d'effets : Explosion, Magic hit, Rain, Snow, Dust footstep, Projectile trail, UI sparkle (l'editeur propose Default, Fire Loop, Smoke Puff, Spark Burst).

Presets de modules : fade out alpha ; grow then shrink ; gravity sparks ; smoke upward drift ; fire gradient ; additive magic glow.

### 11.5 Timeline

Même en V1, une timeline simple est utile :

- duration ;
- start delay ;
- bursts ;
- curseur de temps ;
- loop region ;
- markers d’événements.

Version avancée :

- scrub temporel ;
- simulation cache ;
- visualisation des bursts ;
- events ;
- synchronisation audio/cutscene.

---

## 12. API minimale recommandée

### 12.1 Runtime API

```csharp
public interface IParticleSystem
{
    bool IsPlaying { get; }
    bool IsPaused { get; }
    bool IsAlive { get; }

    void Play();
    void Pause();
    void Stop(bool clearParticles = true);
    void Restart();
    void Emit(int count);

    void SetFloat(string parameterName, float value);
    void SetVector3(string parameterName, Vector3 value);
    void SetColor(string parameterName, Color value);
}
```

### 12.2 Editor API

```csharp
public interface IParticlePreviewService
{
    ParticlePreviewSession CreateSession(ParticleEffectAsset asset);
    void DestroySession(ParticlePreviewSession session);
    void RenderPreview(ParticlePreviewSession session, RenderTarget2D target, float deltaTime);
}
```

### 12.3 Asset API

```csharp
public interface IParticleEffectSerializer
{
    ParticleEffectAsset Load(string path);
    void Save(ParticleEffectAsset asset, string path);
    bool CanMigrate(int version);
    ParticleEffectAsset Migrate(ParticleEffectAsset asset);
}
```

### Phase 8 — V2 modulaire

- ⬜ Introduire interface `IParticleModule`.
- ⬜ Séparer modules Spawn/Initialize/Update/Render.
- ⬜ Ajouter ordre de modules éditable.
- ⬜ Ajouter activation/désactivation de modules.
- ⬜ Ajouter paramètres exposés.
- ⬜ Ajouter bindings runtime.
- ⬜ Ajouter modules custom C#.

### Phase 9 — Rendu avancé

- ⬜ Ajouter stretched billboard.
- ⬜ Ajouter velocity alignment.
- ⬜ Ajouter soft particles.
- ⬜ Ajouter distortion.
- ⬜ Ajouter trails.
- ⬜ Ajouter ribbons.
- ⬜ Ajouter mesh particles.
- ⬜ Ajouter particles lit/emissive.

### Phase 10 — Simulation avancée

- ⬜ Ajouter collisions simples.
- ⬜ Ajouter sub emitters.
- ⬜ Ajouter events on death/collision.
- ⬜ Ajouter forces locales.
- ⬜ Ajouter turbulence/noise.
- ⬜ Ajouter LOD.
- ⬜ Ajouter GPU instancing.
- ⬜ Étudier simulation GPU selon backend MonoGame.


---

## 16. Points d’attention spécifiques à MonoGame

### 16.1 SpriteBatch

`SpriteBatch` est pratique pour commencer, surtout en 2D, mais il ne doit pas devenir la seule architecture de rendu des particules.

Limites à anticiper :

- moins de contrôle sur les données par particule ;
- tri et batching limités par les modes SpriteBatch ;
- shaders plus spécifiques plus difficiles à organiser ;
- transition vers ribbons/mesh particles moins naturelle.

Approche recommandée :

- V1 : SpriteBatch accepté pour 2D/simple ;
- V1/V2 : créer un renderer particule dédié avec vertex buffers dynamiques ;
- V2+ : envisager instancing pour les billboards ;
- V4 : étudier GPU simulation seulement si le backend CasaEngine le permet.

### 16.2 DynamicVertexBuffer

Pour les particules 3D billboard, générer des quads dynamiques est une bonne étape intermédiaire :

- un vertex buffer dynamique ;
- un index buffer partagé ;
- 4 vertices par particule ;
- 6 indices par particule ;
- tri côté CPU si nécessaire ;
- batch par material/blend mode.

### 16.3 Shaders MGFX

Prévoir plusieurs effets/shaders :

- particle unlit alpha ;
- particle additive ;
- particle flipbook ;
- particle soft ;
- particle distortion ;
- particle lit.

Ne pas tout faire dans un shader unique trop complexe en V1.

---

## 17. Recommandation de design final

Pour CasaEngine, la meilleure trajectoire est :

1. **V1 CPU simple mais propre**, avec asset, component, emitters, curves, gradients, preview editor et JSON.
2. **V1.5 production-ready**, avec undo/redo, presets, thumbnails, hot reload, flipbooks et profiling.
3. **V2 modulaire**, avec modules empilables et paramètres exposés.
4. **V3 rendu avancé**, avec trails, ribbons, soft particles, distortion, lit particles.
5. **V4 GPU/large scale**, uniquement après avoir une base CPU fiable et un renderer dédié.

La priorité doit être l’ergonomie éditeur : un système de particules sans preview, courbes, gradients, presets et hot reload sera techniquement utilisable, mais peu productif.

---

## 18. Références d’inspiration

Ces références servent à aligner la spec sur des concepts utilisés dans des moteurs actuels :

- Unity Particle System modules : https://docs.unity3d.com/6000.4/Documentation/Manual/ParticleSystemModules.html
- Unity Visual Effect Graph contexts : https://docs.unity3d.com/Packages/com.unity.visualeffectgraph%4017.0/manual/Contexts.html
- Unreal Engine Niagara overview : https://dev.epicgames.com/documentation/unreal-engine/overview-of-niagara-effects-for-unreal-engine
- Unreal Engine Niagara key concepts : https://dev.epicgames.com/documentation/unreal-engine/key-concepts-in-niagara-effects-for-unreal-engine
- Godot GPUParticles3D : https://docs.godotengine.org/en/stable/classes/class_gpuparticles3d.html
- Godot ParticleProcessMaterial : https://docs.godotengine.org/en/stable/classes/class_particleprocessmaterial.html
- MonoGame SpriteBatch API : https://docs.monogame.net/api/Microsoft.Xna.Framework.Graphics.SpriteBatch.html
- MonoGame DynamicVertexBuffer API : https://docs.monogame.net/api/Microsoft.Xna.Framework.Graphics.DynamicVertexBuffer.html
