# Proposal

## Why

Un émetteur de particules se dessine en `Alpha`, `Additive` ou `Multiply` (`CasaEngine/Framework/Particles/ParticleEnums.cs:6-10`). Il ne peut pas **retirer** de la lumière à ce qui est derrière lui : fumée noire qui assombrit canal par canal, halo d'ombre, matière sombre aspirée par un point.

Les modèles savent déjà le faire : un matériau de modèle à squelette et un élément `mesh` de `.vfx` se dessinent en soustractif (`RiggedMaterialBlendMode.Subtractive`, `SkinnedMaterialCoverage.cs:30-39`, ADR-0292). Seules les particules ne l'ont pas.

Équivalent moderne : le « Rendering Mode : Subtractive » des shaders de particules standard d'Unity, qui soustrait la couleur finale de la particule du fond ([Standard Particle Shaders](https://docs.unity3d.com/Manual/shader-StandardParticleShaders.html)).

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## What Changes

- **Une quatrième valeur de mélange, `Subtractive`**, ajoutée en dernier à `ParticleBlendMode`. Le résultat est `fond − couleur × alpha`, canal par canal : le miroir exact d'`Additive`.
- **La même valeur pour un panneau et pour un maillage** : le mode de rendu `Mesh` l'accepte et passe par le soustractif des modèles.
- **Format `.particle` version 8**, écrite seulement si un émetteur est `Subtractive`. Tous les fichiers existants gardent leur version et leurs octets. Une seule version de format pour tout le chantier : ce que les autres changements ajoutent au `.particle` prend aussi la version 8.
- **Éditeur** : la valeur apparaît dans la ligne **Blend** de l'inspecteur, avec annulation et sauvegarde ; la télécommande l'accepte.
- **Fond de l'aperçu** : l'aperçu des particules gagne un choix de fond (sombre, moyen, clair). Le fond actuel est presque noir (`EditorThemePalette.cs:20`, 20/22/28), un émetteur soustractif n'y montre presque rien. C'est un réglage de la vue, jamais écrit dans l'asset. La miniature prend un fond clair quand un émetteur est `Subtractive` ou `Multiply`.
- **Démonstration** : une nouvelle démo de particules, complétée par les changements suivants du même chantier.

### Faits vérifiés

- Écrire une valeur d'énumération par son nom rend l'ajout en fin de liste sans effet sur les fichiers existants (`ParticleEffectAssetJsonSerializer.cs`).
- Le mode `Mesh` refuse aujourd'hui tout mélange autre qu'`Alpha` ou `Additive` (`ParticleEmitterDefinition.cs`, `GetMeshConfigurationError`).
- Un mélange inconnu de `GetBlendState` retombe sur `AlphaBlend` (`ParticleRendererComponent.cs:606-612`) : la nouvelle valeur doit y être traitée explicitement.
- `BlendFunction.ReverseSubtract` calcule `destination − source` et sert déjà aux modèles (`SkinnedMaterialCoverage.cs:29-39`).

### Hypothèses à lever dans les tâches

- Le rendu sur la cible HDR et sur la cible 8 bits est à mesurer par un test GPU (tâche 1.2).

### Hors périmètre

- Le soustractif d'un élément `trail` de `.vfx` : traité par `add-particle-ribbons-and-stretch`, pour que ce changement ne touche pas au format `.vfx`.
- Tout changement du tone mapping ou du bloom.

## Capabilities

### New Capabilities

- `particle-rendering` : manière dont une particule est dessinée ; ce changement y écrit le mélange soustractif.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `ParticleEnums.cs`, `ParticleEmitterDefinition.cs`, `ParticleRendererComponent.cs`, `ParticleMeshResources.cs`, `ParticleEffectAssetJsonSerializer.cs`, `ParticleEffectAsset.cs`.
- **Éditeur** : `ParticlePreviewViewport.cs`, `ParticleSceneThumbnailRenderer.cs`, `ParticleAssetInspectorPanel.cs` (aucune ligne nouvelle attendue, la ligne lit l'énumération).
- **Tests** : `CasaEngine.Tests/Particles/`.
- Aucune dépendance nouvelle.

## Documentation Impact

- **Engine** : `docs/engine/particles.md`, `docs/engine/particle-system-features.md` (mélange, version 8, limite sous zéro).
- **Editor** : `docs/editor/particles-editor.md` (choix du fond de l'aperçu).
- **Architecture** : aucun changement, le chemin de rendu reste le même.
- **Tutorials** : aucun changement.
- **ADR** : [ADR-0406](../../../docs/decisions/0406-particles-blend-subtractively.md), `Proposed`.
- **Screenshots** : une capture de la démo et une de l'aperçu sur fond clair.
- **Examples** : `CasaEngine.Demos`, `Projects/SampleProject/Particles`.
- **Documentation validation** : `docs/documentation-coverage.md` (S19) et les contrôles de `Tools/check-docs.sh`.
