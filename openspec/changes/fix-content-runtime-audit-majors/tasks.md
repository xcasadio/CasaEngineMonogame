Plan écrit sur `93f59cb71` (code identique à `56f758009`). Approuvé par l'auteur le 2026-12-25. À exécuter sur une branche dédiée créée depuis `main`, après `fix-audit-leftovers`.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Règles de chaque tâche : écrire le test et le voir rouge, corriger, le voir vert ; builder `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` ; mettre à jour les documents cités, leur en-tête, la ligne du système dans `docs/documentation-coverage.md` et ce fichier dans le même commit. Tests ciblés seulement (`dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter ...`). Un nom de test suivi de « nouveau » est à créer.

Les voies A à G sont parallélisables : aucun fichier commun, sauf `tasks.md`, `docs/documentation-coverage.md` et l'index des ADR, sur des lignes distinctes. Dans une voie, suivre l'ordre. Seule attente entre elles : 4.4 après 5.1. La voie H vient après C et D.

## 1. Voie A : couches de fond

- [x] ✅ 1.1 S18-D1, image de fond absente. Test : `ScrollingLayerComponentLoggingTests` et `CellularLayerComponentSubmissionTests`, un chargeur qui lève : pas d'exception, un avertissement, couche ou cellule sautée. Docs : `docs/engine/{backdrop-layers-and-screen-effects,scrolling-layers,cellular-layers}.md`, `docs/architecture/backdrop-layers-and-screen-effects.md`. Commit : `fix(rendering): skip a backdrop layer whose texture is missing`
- [x] ✅ 1.2 S18-D2, configuration absente. Test : `ScrollingLayerServiceTests`, plusieurs `Advance` sans `SetConfiguration` : pas d'exception, un avertissement ; puis configuration donnée : les couches avancent ; même cas après une remise à zéro de session. Docs : les mêmes, sauf `cellular-layers.md`. Commit : `fix(rendering): hold the scrolling layers until they are configured`

## 2. Voie B : animation 2D

- [x] ✅ 2.1 S16-D5, profil de collision inconnu. Test : `AnimatedSpriteCollisionTimelineTests`, profil absent : corps `Trigger`, un seul avertissement sur plusieurs boucles. Docs : `docs/engine/animation2d.md`, `docs/architecture/animation2d.md`. Commit : `fix(animation2d): fall back to the trigger profile when a clip names an unknown one`
- [x] ✅ 2.2 S16-D4, animation illisible. Test : `Animation2dInspectorPanelTests`, JSON abîmé : `false` et un avertissement avec le fichier et la cause. Docs : `docs/editor/animation2d_editor_casaengine.md`, `docs/architecture/animation2d.md`. Commit : `fix(editor): say why a 2d animation does not open`
- [x] ✅ 2.3 S16-D3, partie sans image. Test : à côté de `AnimatedSpriteComposedSortTests`, identifiant vide : aucun message ; sprite inconnu dessiné plusieurs fois : une seule erreur. Docs : les deux de 2.1. Commit : `fix(animation2d): report a missing part sprite only once`
- [x] ✅ 2.4 S16-D6, clés en désordre. Test : `Animation2dAuthoringDataTests`, chaque type de piste en désordre : bonne durée, bonne valeur, un avertissement ; fichier trié : aucun. Docs : les deux de 2.1, `docs/engine/animation2d-composed-format-v1.md`. Commit : `fix(animation2d): sort the track keyframes at load`
- [x] ✅ 2.5 S16-D2, fin exacte. Test : `Animation2dCompositionSamplerLoopWrapTests`, durée 0,5 s et pas de 0,25 s : fini au deuxième pas ; `Loop` inchangé. Docs : les deux de 2.1. Commit : `fix(animation2d): finish a clip when its time reaches its duration`

## 3. Voie C : modèles et animation squelettique

- [x] ✅ 3.1 S13-D2, modèles indépendants (taille M, la seule). Test : `SkinnedMeshAnimationEventsTests` et `SkinnedMeshComponentAssetHandleTests`, deux modèles sur la même géométrie, dans les deux ordres : chacun a ses animations et ses événements ; libérer l'un ne change pas l'autre ; `OverrideRuntimeAnimationAssets` garde son effet sur un modèle sans animations propres. Lancer aussi les tests qui l'appellent et les trois démos concernées. Docs : `docs/engine/models.md`, `docs/engine/skeletal-animation.md`, `docs/architecture/models.md`, ADR qui amende ADR-0445 et index `docs/decisions/README.md`. Commit : `fix(animation): give each model its own skeleton and clips`
- [x] ✅ 3.2 S13-D7, maillage statique faux. Test : `StaticModelMeshValidationTests` (nouveau), indice et plage hors limites : une erreur qui nomme le maillage, le reste du modèle est soumis, plusieurs dessins sans exception. Vérifier aussi le chemin de `BackgroundMeshPass`. Docs : `docs/engine/models.md`, `docs/architecture/models.md`. Commit : `fix(models): check the index ranges of a static mesh at load` Relecture : `ParticleMeshResources` refuse aussi ce maillage.
- [x] ✅ 3.3 S13-D3, limite d'articulations. Test : `GltfRiggedModelReaderTests`, 128 articulations : message avec le fichier, le nombre et la limite ; 127 : se charge. Docs : les deux de 3.2. Commit : `fix(models): name the joint limit when a skinned model exceeds it`
- [x] ✅ 3.4 S14-D6, valeurs absentes. Test : `AnimationAssetLoaderTests` et `RetargetProfileAssetLoaderTests`, clé d'échelle sans `value` : clé ignorée, un avertissement ; nom d'axe inconnu : défaut et avertissement ; fichier complet : aucun. Docs : `docs/engine/skeletal-animation.md`, `docs/architecture/skeletal-animation.md`, `docs/editor/skeletal-animation-editor.md`. Commit : `fix(animation): warn about missing values in animation assets`
- [x] ✅ 3.5 S14-D5, modèle illisible pendant la recherche de l'aperçu. Test : `AnimationClipPreviewPanelTests`, un modèle abîmé puis un bon : un avertissement, le bon est choisi. Docs : `docs/editor/skeletal-animation-editor.md`. Commit : `fix(editor): name the unreadable models the clip preview skips`

## 4. Voie D : matériaux et shaders

- [x] ✅ 4.1 S12-D4, texture, parent ou fichier de matériau fautif. Test : `MaterialCompilerTests`, texture puis parent absents : un avertissement chacun, un seul après trois compilations ; `MaterialDependencyIndexTests`, fichier abîmé ; `TryLoadMaterialAsset`, rendue interne : fichier et cause. Docs : `docs/engine/materials-and-shaders.md`, `docs/architecture/materials-and-shaders.md`, `docs/editor/materials-and-shaders-editor.md`. Commit : `fix(materials): report the missing references of a material`
- [x] ✅ 4.2 S12-D2, shader absent. Test : `ShaderVariantLibraryTests`, plusieurs demandes : une recherche, une erreur ; après `Invalidate` : une nouvelle recherche. Docs : les deux premiers de 4.1. Commit : `fix(rendering): remember a shader that failed to load` Relecture : l'échec est aussi oublié quand l'effet est remplacé ou catalogué (`ShaderRepairGpuTests`, `ShaderVariantLibraryTests`).
- [x] ✅ 4.3 S12-D3, textures gardées par l'aperçu. Test `[GpuFact]`, en série : trois réglages puis fermeture, compteur de la texture revenu à zéro. Docs : `docs/engine/material-hot-reload-flow.md`, `docs/editor/materials-and-shaders-editor.md`. Commit : `fix(editor): give back the textures of the material preview`
- [ ] 🧪 4.4 S12-D5 et S13-D6, rechargement à chaud (après 5.1). Test : profil `DesktopGL` même quand `Content.mgcb` dit `Windows` ; `[GpuFact]`, en série : `ReloadBuiltInShader` deux fois pour un shader de maillage, le skinné et le ciel : l'effet du `ContentManager` n'est pas libéré, le premier clone l'est. Docs : `docs/engine/material-hot-reload-flow.md`, `docs/architecture/materials-and-shaders.md`. Contrôle par l'auteur : modifier un shader du moteur, éditeur ouvert (🧪). Commit : `fix(rendering): reload the built-in shaders for OpenGL`
- [x] ✅ 4.5 S12-D1, objets créés par dessin. Test : `ShaderVariantLibraryTests` avec `AllocationWindow`, demandes répétées : zéro octet. Docs : `docs/architecture/materials-and-shaders.md`. Commit : `perf(rendering): stop allocating in the shader variant lookup` Relecture : la technique mémorisée est rechoisie quand un rechargement remplace l'effet.

## 5. Voie E : sprites

- [x] ✅ 5.1 S15-D30, shader des sprites. Test `[GpuFact]`, en série : après deux rechargements, l'effet du `ContentManager` n'est pas libéré. Docs : `docs/architecture/sprites.md`. Commit : `fix(rendering): keep the shared sprite effect alive on reload`
- [x] ✅ 5.2 S15-D7, sprite illisible. Test : `SpriteAssetInspectorPanelTests`, JSON abîmé et clé absente : fichier et cause. Docs : `docs/editor/sprites-editor.md`, `docs/architecture/sprites.md`. Commit : `fix(editor): say why a sprite does not open`
- [x] ✅ 5.3 S15-D5, champs de tri faux. Test : `DepthSortable2DComponentTests`, nom inconnu, nombre faux et entier trop grand : défaut et avertissement avec la clé et la valeur ; clé absente : aucun message. Docs : `docs/engine/sprites.md`, `docs/architecture/sprites.md`. Commit : `fix(sprites): warn about an unreadable sort field`
- [x] ✅ 5.4 S15-D6, champ manquant nommé. Test : `SpriteDataLoadTests` (nouveau), chaque champ requis absent : son nom est dans le message. Docs : les deux de 5.3. Commit : `fix(sprites): name the missing field of a sprite`
- [x] ✅ 5.5 S15-D2, planches gardées par l'aperçu. Test : `EditorSpritePreviewComponentTests` (nouveau), remplacer puis détacher : compteur de la planche revenu à zéro. Docs : `docs/editor/sprites-editor.md`, `docs/architecture/sprites.md`. Commit : `fix(editor): give back the sheets of the sprite preview`
- [x] ✅ 5.6 S15-D4, suppression de `DrawDirectly`. Refaire d'abord la recherche dans les projets de jeu, en lecture seule. Test : retirer celui de `SpriteRendererComponentPsxSemiTransparencyTests` ; les autres chemins restent verts ; pas de test rouge possible pour une suppression. Docs : `docs/architecture/sprites.md`, ADR et index `docs/decisions/README.md`. Commit : `refactor(rendering): remove the unused DrawDirectly`
- [x] ✅ 5.7 S15-D3, états GPU remis. Test `[GpuFact]`, en série, à côté de `Renderer2DScreenLayerTests` : mêmes états avant et après `FlushQueues`. Docs : `docs/architecture/sprites.md`. Commit : `fix(rendering): restore the device states after the 2d queues`

## 6. Voie F : particules

- [x] ✅ 6.1 S19-D2, effet invalide. Test : `ParticleEffectAssetJsonSerializerTests`, problèmes écrits une fois avec le fichier ; `ParticleSystemComponentAssetHandleTests`, `max_particles` à zéro : le monde se charge, une erreur, prise rendue ; un effet donné par code lève toujours. Docs : `docs/engine/particles.md`, `docs/architecture/particles.md`, `docs/editor/particles-editor.md`. Commit : `fix(particles): keep the world loading when an effect is invalid`
- [x] ✅ 6.2 S19-D4 et S19-D5, effet ou vignette illisible. Test : `ParticleAssetInspectorPanelTests`, JSON abîmé, `emitters` absent, version trop récente : fichier et cause ; vignette d'un effet invalide : un avertissement. Docs : `docs/editor/particles-editor.md`, `docs/architecture/particles.md`. Commit : `fix(editor): say why a particle effect does not open`
- [x] ✅ 6.3 S19-D3, texture absente. Test : `ParticleTextureRecoveryTests`, plusieurs demandes : un avertissement avec l'identifiant ; après oubli des échecs : un nouvel essai. Docs : `docs/engine/particles.md`, `docs/architecture/particles.md`. Commit : `fix(particles): report a missing particle texture once`

## 7. Voie G : import Tiled

- [x] ✅ 7.1 S17-D4, plus de dix couches. Test : `EditorAssetImportServiceTests`, douze couches : décalages croissants et tous sous 1 ; quatre couches : 0, 0,1, 0,2, 0,3 comme avant. Docs : `docs/engine/tilemaps.md`, `docs/architecture/tilemaps.md`, `docs/editor/tilemaps-editor.md`. Commit : `fix(tilemap): keep the imported layer offsets below one pass step`

## 8. Voie H : après C et D

- [x] ✅ 8.1 S14-D23, clip illisible. Test : `TryLoadAnimationClipAsset`, rendue interne, JSON abîmé et clé absente : fichier et cause. Docs : `docs/engine/skeletal-animation.md`, `docs/editor/skeletal-animation-editor.md`. Commit : `fix(editor): say why an animation clip does not open`
- [x] ✅ 8.2 S13-D4, objets créés par maillage statique. Test : `StaticMeshDrawOrderTests` avec `AllocationWindow`, soumissions répétées : zéro octet après la première, ordre inchangé ; même boîte englobante. Docs : `docs/engine/models.md`, `docs/architecture/models.md`. Commit : `perf(rendering): reuse the static mesh queue entries`

## 9. Validation finale unique

- [ ] ⏳ 9.1 Une fois toutes les voies réunies : build des deux solutions ; suite complète par groupes sous le chien de garde (`Tools/test-resources/run-test-groups.sh`, un groupe par dossier de `CasaEngine.Tests`, graphiques en série, aucun autre `testhost` en cours) ; `Layers2dDemo`, `MaterialDemo`, `AnimationBlendDemo` et `ParticleSystemDemo` lancées une fois ; `openspec validate --all` ; `python -I Tools/check_docs.py --strict` ; relecture indépendante. Commit : `docs(openspec): record the validation of the content and runtime majors`

## Points ouverts

- Écartés S15-D8, S16-D18 et S19-D9 : confirmés par l'auteur le 2026-12-25 (raisons dans `proposal.md`).
- Numéros des ADR de 3.1 et 5.6 : à prendre au moment du commit. D'autres changements ouverts et une branche non fusionnée en réservent aussi.
