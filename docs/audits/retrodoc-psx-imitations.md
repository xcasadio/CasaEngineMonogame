# Imitations du matériel PSX : rapport global

- Date : 2026-12-23
- Commit lu : `8d51f757b` (aucun fichier de code n'a changé depuis `8ae432136`)
- Objet : rapport global des features qui imitent le matériel de la PlayStation ou reproduisent le moteur d'un jeu PSX décompilé, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 6.2, décisions D13 et D15 de `design.md`).
- Méthode : chaque entrée des parties 2 et 3 est recopiée, sans en changer le fond, de la partie 2 de l'audit de revue de son système (`retrodoc-review-<slug>.md`), écrite par un agent `general-purpose` en opus, en lecture seule. Le coordinateur a assemblé ce rapport par script et écrit les parties 1, 4 et 5. Aucun build ni test n'a été lancé pour ce rapport.
- Lecture : une entrée garde l'identifiant de son audit, préfixé par son système : `S15-P1` est l'entrée P1 de l'audit des sprites. Dans le texte d'une entrée, un renvoi sans préfixe (`D11`, `P1`, `X2`, « ligne 177 ») vise l'audit de ce système, sauf mention d'un autre audit.
- Établie ou hypothèse (D13) : une imitation est établie quand le code, un commentaire, un document ou un ADR nomme la PSX, le jeu d'origine ou la décompilation. Un comportement qui y ressemble sans le dire (cadence en frames, virgule fixe, couleurs 15 bits) est une hypothèse, à confirmer par l'auteur.
- Portée : rien n'est corrigé par ce chantier. La ligne « Piste » d'une entrée propose un équivalent moderne ou une suite ; la décision reste à l'auteur.

## 1. Synthèse

| Système | Établies | Hypothèses | Audit |
|---|---|---|---|
| S01 — Application et boucle de jeu | 0 | 0 | [retrodoc-review-application-and-game-loop.md](retrodoc-review-application-and-game-loop.md) |
| S02 — Monde, scène, entités et composants | 0 | 1 | [retrodoc-review-world-and-entities.md](retrodoc-review-world-and-entities.md) |
| S03 — Caméras et vues | 1 | 3 | [retrodoc-review-cameras-and-views.md](retrodoc-review-cameras-and-views.md) |
| S04 — Entrées | 0 | 2 | [retrodoc-review-input.md](retrodoc-review-input.md) |
| S05 — Physique et collision | 1 | 2 | [retrodoc-review-physics-and-collision.md](retrodoc-review-physics-and-collision.md) |
| S06 — Déplacement du personnage | 5 | 3 | [retrodoc-review-character-motion.md](retrodoc-review-character-motion.md) |
| S07 — Scripts et coroutines | 0 | 1 | [retrodoc-review-scripting-and-coroutines.md](retrodoc-review-scripting-and-coroutines.md) |
| S08 — Sauvegardes de partie | 0 | 0 | [retrodoc-review-save-games-guide.md](retrodoc-review-save-games-guide.md) |
| S09 — Assets : catalogue, chargement, sérialisation | 0 | 1 | [retrodoc-review-assets.md](retrodoc-review-assets.md) |
| S10 — Pipeline de rendu 3D | 0 | 1 | [retrodoc-review-render-pipeline.md](retrodoc-review-render-pipeline.md) |
| S11 — Environnement, ciel et lens flare | 0 | 0 | [retrodoc-review-environment-and-sky.md](retrodoc-review-environment-and-sky.md) |
| S12 — Matériaux et shaders | 0 | 0 | [retrodoc-review-materials-and-shaders.md](retrodoc-review-materials-and-shaders.md) |
| S13 — Modèles 3D statiques et skinnés | 2 | 0 | [retrodoc-review-models.md](retrodoc-review-models.md) |
| S14 — Animation squelettique | 2 | 1 | [retrodoc-review-skeletal-animation.md](retrodoc-review-skeletal-animation.md) |
| S15 — Sprites | 5 | 2 | [retrodoc-review-sprites.md](retrodoc-review-sprites.md) |
| S16 — Animation 2D | 3 | 1 | [retrodoc-review-animation2d.md](retrodoc-review-animation2d.md) |
| S17 — Cartes de tuiles | 0 | 1 | [retrodoc-review-tilemaps.md](retrodoc-review-tilemaps.md) |
| S18 — Couches de fond 2D et effets d'écran | 6 | 3 | [retrodoc-review-backdrop-layers-and-screen-effects.md](retrodoc-review-backdrop-layers-and-screen-effects.md) |
| S19 — Particules | 0 | 0 | [retrodoc-review-particles.md](retrodoc-review-particles.md) |
| S20 — Audio | 8 | 0 | [retrodoc-review-audio.md](retrodoc-review-audio.md) |
| S21 — Vidéo MDEC | 5 | 0 | [retrodoc-review-video-guide.md](retrodoc-review-video-guide.md) |
| S22 — Cutscenes | 0 | 2 | [retrodoc-review-cutscenes.md](retrodoc-review-cutscenes.md) |
| S23 — Dialogue et polices bitmap | 0 | 0 | [retrodoc-review-dialogue-and-fonts.md](retrodoc-review-dialogue-and-fonts.md) |
| S24 — Écrans d'UI | 0 | 0 | [retrodoc-review-ui-screens.md](retrodoc-review-ui-screens.md) |
| S25 — IA : navigation et steering | 0 | 3 | [retrodoc-review-ai-navigation.md](retrodoc-review-ai-navigation.md) |
| S26 — IA : décision et apprentissage | 0 | 0 | [retrodoc-review-ai-decision.md](retrodoc-review-ai-decision.md) |
| S27 — Utilitaires du socle | 0 | 0 | [retrodoc-review-core-utilities.md](retrodoc-review-core-utilities.md) |
| S28 — Shell de l'éditeur | 0 | 0 | [retrodoc-review-editor-shell.md](retrodoc-review-editor-shell.md) |
| S29 — Édition du monde | 0 | 0 | [retrodoc-review-world-editing.md](retrodoc-review-world-editing.md) |
| S30 — Play dans l'éditeur | 0 | 0 | [retrodoc-review-play-in-editor-guide.md](retrodoc-review-play-in-editor-guide.md) |
| S31 — Content Browser | 0 | 0 | [retrodoc-review-content-browser.md](retrodoc-review-content-browser.md) |
| S32 — Pilotage à distance et automation | 0 | 2 | [retrodoc-review-remote-control-and-automation.md](retrodoc-review-remote-control-and-automation.md) |
| S33 — Démos et projets d'exemple | 4 | 2 | [retrodoc-review-demos-and-samples.md](retrodoc-review-demos-and-samples.md) |
| S34 — Outillage du dépôt | 0 | 0 | [retrodoc-review-repo-tooling.md](retrodoc-review-repo-tooling.md) |
| Total | 42 | 31 | 34 audits |

42 imitations établies dans 11 systèmes, 31 hypothèses dans 17 systèmes. 14 systèmes n'ont ni l'une ni l'autre : S01, S08, S11, S12, S19, S23, S24, S26, S27, S28, S29, S30, S31, S34.

## 2. Imitations établies

### S03 — Caméras et vues

Audit : [retrodoc-review-cameras-and-views.md](retrodoc-review-cameras-and-views.md), partie 2.1.

#### S03-P1 — Résolution virtuelle au facteur entier avec bandes noires
- Fichiers : `CasaEngine/Framework/Rendering/VirtualResolutionLayout.cs:46-105`, `VirtualResolutionPresenter.cs:7-12, 124-128`
- Symboles : `VirtualResolutionLayout.Compute`, `Apply`, `ComputePresentation` (`BufferedIntegerFit`), `VirtualResolutionPresenter`
- Preuve :
  - `VirtualResolutionLayout.cs:47` : « Integer-fit layout of a virtual resolution inside a window (ADR-0048) » ;
  - ADR-0048:12 : « A game that wants a fixed logical picture (the Alundra port: 320 x 240) had no engine support » ; ADR-0048:5-6 : « the image keeps the 320 x 240 of the original, enlarged without distortion, ... at a whole factor only ».
- Ce que la feature reproduit : l'image de taille fixe du jeu d'origine, agrandie d'un facteur entier, échantillonnée au point (`PointClamp`), centrée dans des bandes noires.
- Systèmes qui en dépendent : S01 (`VirtualResolutionRuntime`, `ProjectSettings.VirtualResolution`), S24 (UI à l'échelle, `ComputeFill`, ADR-0278), S15 et S18 (images en pixels de conception).
- Piste : le code est générique (ADR-0087:13 cite Godot) ; seule la motivation nomme le portage. Les modes `BufferedFit` et `NativeFit` (ADR-0087, ADR-0300) ne sont pas des imitations.

### S05 — Physique et collision

Audit : [retrodoc-review-physics-and-collision.md](retrodoc-review-physics-and-collision.md), partie 2.1.

#### S05-P1 — Arrondi de la position de rendu du moteur d'origine en virgule fixe 16.16
- Fichiers : `CasaEngine/Engine/Physics/SimulationSpacePolicy.cs:168-181`
- Symboles : `TopDownElevationSimulationSpacePolicy.SnapRenderPosition`
- Preuve : lignes 169-172 : « The original engine keeps its positions in 16.16 and truncates only at render time, in its own Y-down space: X >> 16 (floor) and (Y - Z) >> 16 (floor). […] matching the original means flooring X but taking the ceiling of Y ».
- Ce que la feature reproduit : la troncature à la grille de pixels de positions en virgule fixe, faite au rendu seulement, avec l'arrondi supérieur sur Y à cause du repère inversé.
- Systèmes qui en dépendent : `RenderProjectionComponent` (`SnapToPixel`, cité par `docs/engine/collision-2d-3d-architecture.md:175` ; non relu) ; les mondes `TopDownElevation`.
- Piste : le commentaire nomme « the original engine » sans nommer la PSX. Le lien avec la PSX vient du relevé du coordinateur (`retrodoc-audit.md:210`) ; l'auteur peut confirmer le jeu d'origine.

### S06 — Déplacement du personnage

Audit : [retrodoc-review-character-motion.md](retrodoc-review-character-motion.md), partie 2.1.

#### S06-P1 — Bord lointain de l'empreinte exclusif d'une unité, d'après la boîte de collision 16.16 du jeu d'origine
- Fichiers : `CharacterControllerComponent.cs:1009-1051`
- Symbole : `CharacterFootprint.GetCorners`
- Preuve :
  - lignes 1011-1013 : « (decompiled `EntityManager.SetEntityDimensions`, where `Width = (size << 16) - 1` in 16.16 fixed point) » ;
  - ligne 1015 : « at Alundra's real map coordinates ».
- Ce que la feature reproduit : la boîte `[Pos + Mod, Pos + Mod + size - 1/65536)` du moteur d'origine, traduite en float par `MathF.BitDecrement` sur le coin lointain (lignes 1034-1035).
- Systèmes qui en dépendent : S06, par le chemin footprint (`IsHorizontalMoveBlocked`, `TryProbeFieldMaxGroundHeight`), et S05 par les `ICollisionField`.
- Piste : la règle s'applique à tout contrôleur en mode footprint, pas seulement au portage.

#### S06-P2 — Recherche du contact par dichotomie, et entité testée avant la case du terrain
- Fichiers : `CharacterControllerComponent.cs:1352-1466`
- Symboles : `AdvanceBlockedAxisToContact`, `IsCandidateBlocked`
- Preuve :
  - ligne 1442 : « as the original game tests an entity before the terrain cell » ;
  - ADR-0045:21 : « The original Alundra (`ComputeXYPosition`, `0x80037730` of the binary) halves the whole force » ;
  - ADR-0047:19 : « The original Alundra tests an entity obstacle before the terrain cell ».
- Ce que la feature reproduit : l'ordre « entité puis case », et l'avance jusqu'au contact d'un pas bloqué (simplification de la dichotomie d'origine, ADR-0045:17).
- Systèmes qui en dépendent : S06, et les jeux qui installent `World.MovementObstacleProbe`.
- Piste : voir D4 pour la contre-vérification finale.

#### S06-P3 — Mouvement vertical piloté de l'extérieur, au tick (ForceZ, opcode « Fly »)
- Fichiers : `CharacterControllerComponent.cs:104-116, 517-568, 1561-1572`
- Symboles : `IsVerticalOwnedExternally`, `SetVerticalVelocity`, `SetExternalVerticalDisplacement`
- Preuve :
  - lignes 112-114 : « an Alundra NPC driven by its own tick-quantized `ForceZ` » ;
  - ligne 524 : « Alundra opcode 0x1B "Fly" » ;
  - ligne 560 : « port target for Alundra's tick-quantized `ForceZ` ».
- Ce que la feature reproduit : un déplacement vertical déclaré par tick de logique et gardé entre les frames (« LATCHED », ligne 550), sans la gravité du moteur.
- Systèmes qui en dépendent : S06 ; scripts de PNJ du portage (hors dépôt).
- Piste : la valeur verrouillée est consommée par chaque `Update` de rendu jusqu'au prochain appel (ligne 551). C'est un modèle au tick, et non au temps écoulé.

#### S06-P4 — Pas fixe du système de mouvement calqué sur l'horloge de logique du portage
- Fichiers : `CharacterMotionSystem.cs:39-69, 171-205`
- Symboles : `FixedTimeStep`, `MaxStepsPerFrame`, `Update`
- Preuve :
  - ligne 57 : « the same spiral-of-death guard as `AlundraLogicClock.TicksThisFrame` in the parent repository » ;
  - ligne 188 : « the same accumulate/carry shape as AlundraLogicClock.TicksThisFrame ».
- Ce que la feature reproduit : l'accumulation et le report des ticks de logique, avec un plafond par frame.
- Systèmes qui en dépendent : S06 (contrôleurs, ponts, pilotes), S02 (segments et régions évalués à chaque pas, lignes 255-256), S25 (navigation).
- Piste : le temps écoulé est respecté (accumulateur). L'imitation porte sur la forme de l'horloge, pas sur un avancement par frame. Voir D5.

#### S06-P5 — Polarité du masque de marchabilité
- Fichiers : `CharacterControllerSettings.cs:108-113`
- Symbole : `WalkabilityMask`
- Preuve : « Default 0 blocks nothing, matching the Alundra field's polarity where a class bit set in the mask is what makes a cell non-walkable ».
- Ce que la feature reproduit : la convention des bits de classe du champ d'Alundra.
- Systèmes qui en dépendent : S05 (`ICollisionField.TrySampleGround`), S06.
- Piste : aucune.

### S13 — Modèles 3D statiques et skinnés

Audit : [retrodoc-review-models.md](retrodoc-review-models.md), partie 2.1.

#### S13-P1 — Filtrage au plus proche demandé par l'échantillonneur glTF
- Fichiers : `RiggedModel.cs:1130-1134`, `GltfRiggedModelReader.cs:606-623`, `SkinnedMeshRendererComponent.cs:547, 802, 1012`, `RiggedModel.cs:555, 565`
- Symboles : `RiggedModelMesh.UseNearestFiltering`, `GltfRiggedModelReader.IsNearestFilter`
- Preuve : `RiggedModel.cs:1131` : « True when the glTF base-color sampler requests NEAREST filtering (pixel-art / PSX textures) ».
- Ce que la feature reproduit : l'absence de filtrage bilinéaire des textures de la PS1, par `SamplerState.PointClamp` au lieu de l'anisotrope.
- Faits : la règle est `magNearest || minNearest` (622), donc un `MIN` seul au plus proche suffit ; le mode d'adressage du fichier est ignoré (toujours `Clamp`, voir D10).
- Systèmes qui en dépendent : S13 (rendu couleur, profondeur et ombres skinnés) ; le dessin immédiat (tests).
- Piste : c'est aussi une feature glTF générique ; seul le commentaire la rattache à la PSX.

#### S13-P2 — « Drapeaux de matériau PSX » : deux faces, coupure alpha et filtre
- Fichiers : `GltfRiggedModelReader.cs:590-608`, `SkinnedMeshRendererComponent.cs:801-802, 896-899, 1011`
- Symboles : `GltfRiggedModelReader.ApplyMaterialFlags`, `RiggedModelMesh.IsDoubleSided`, `RiggedModelMesh.AlphaCutoff`
- Preuve : `GltfRiggedModelReader.cs:591` : « Fills the PSX-style material flags used by the renderer to disable back-face culling, alpha-test cutout meshes, and pick a point-sampled texture filter. »
- Ce que la feature reproduit : des polygones dessinés sans élimination de faces arrière (`RasterizerState.CullNone`) et des découpes par seuil d'alpha, comme les exports de jeux PS1.
- Faits : les trois valeurs sont recopiées de `ImportedMaterial` (601-604), qui les porte déjà (X2).
- Systèmes qui en dépendent : S13.
- Piste : comme P1, ce sont les champs standard `doubleSided` et `alphaMode = MASK` de glTF.

### S14 — Animation squelettique

Audit : [retrodoc-review-skeletal-animation.md](retrodoc-review-skeletal-animation.md), partie 2.1.

#### S14-P1 — Verrouillage des pieds sans verrouillage vertical par défaut, pour les clips PSX
- Fichiers : `CasaEngine/Framework/Animations/FootLockController.cs:5-10, 177-184, 296-300` ; `FootLockSettings.cs:52-57`
- Symboles : `FootLockController`, `FootLockSettings.LockVertical` (faux par défaut)
- Preuve :
  - `FootLockController.cs:9` : « locomotion clips (e.g. PSX-era mocap) played on a moving entity » ;
  - `FootLockController.cs:178` : « the foot's animated bob (PSX feet rise a few units during a stance) » ;
  - `FootLockController.cs:298` : « PSX feet bob slightly on contact: keep following the animated vertical motion. » ;
  - `FootLockSettings.cs:54` : « useful for PSX clips whose feet bob slightly on contact ».
- Ce que la feature fait : elle ancre la cheville en X et Z seulement, et laisse le Y suivre l'animation. Le glissement n'est mesuré que sur les axes ancrés.
- Temps : le poids avance avec `dt` (`FootLockController.cs:195-212`), et `SkinnedMeshComponent` lui passe le temps écoulé de son `Update` (`SkinnedMeshComponent.cs:397, 774-781`). Rien n'avance par frame.
- Systèmes qui en dépendent : `SkinnedMeshComponent.AttachFootLock` (S13), `SkeletalAnimationBlendingDemo` (`SkeletalAnimationBlendingDemo.cs:233`).
- Piste : le reste du foot lock est générique. Seul le défaut de `LockVertical` est justifié par la PSX.

#### S14-P2 — Période de boucle distincte de la durée (`LoopPeriodSeconds`)
- Fichiers : `CasaEngine/Framework/Animations/AnimationClip.cs:95-104` ; `AnimationClipSampler.cs:18-21, 92-96` ; `AnimationClipNode.cs:31-37` ; `AnimationController.cs:543-554, 956` ; `SkinnedMeshAnimationRuntime.cs:113-120` ; `AnimationClipAsset.cs:15-16, 72-75, 101`
- Symboles : `AnimationClip.LoopPeriodSeconds`, `WithLoopPeriod`, clé `loop_period_seconds`
- Preuve :
  - `docs/engine/animation-clip-loop-period.md:15` : « A uniformly sampled clip whose last keyframe is a **distinct** frame - e.g. 18 PSX frames keyed at 0..17/30 s » ;
  - message du commit `e18b2282a` : « (18 PSX frames keyed 0..17/30 s) » ;
  - le commentaire du code ne dit que « e.g. 18 frames at 30 Hz » (`AnimationClip.cs:99`).
- Ce que la feature fait : une boucle sur une période plus longue que la dernière clé, avec une interpolation de la dernière clé vers la première pendant l'intervalle ajouté.
- Temps : tout est en secondes (`TimeSeconds`, `LoopPeriodSeconds`). Rien n'avance par frame.
- Systèmes qui en dépendent : S14 en entier, le format `.skeletonAnim`, l'aperçu de l'éditeur (D19), et S13 (`RiggedModel.OverrideRuntimeAnimationAssets`, cité par le document).
- Piste : les morphs ne suivent pas cette période (D10).

### S15 — Sprites

Audit : [retrodoc-review-sprites.md](retrodoc-review-sprites.md), partie 2.1.

#### S15-P1 — Semi-transparence PSX par texel en deux entrées sur des fenêtres d'alpha disjointes
- Fichiers : `SpritePsxSemiTransparency.cs`, `SpriteData.cs:23-60`, `SpriteRendererComponent.cs:79-84, 802-836, 1041-1049`, `SpriteBatch.fx:18-22, 53-57`
- Symboles : `SpritePsxSemiTransparency`, `SpriteData.PsxSemiTransparency`, `SpriteRendererComponent.DrawSprite(..., SpritePsxSemiTransparency)`, `GetPsxBlendMode`, `AlphaWindow`
- Preuve :
  - `SpritePsxSemiTransparency.cs:4-8` : « the PSX "STP" texels of the sheet … the four values of the PSX GPU's semi-transparency rate (ABR) » ;
  - ADR-0051:11 : « The sprite sheets of the Alundra port carry the PSX semi-transparency … the primitive's ABR bits in the original binary ».
- Ce que la feature reproduit : les quatre taux ABR, appliqués aux texels STP stockés à l'alpha 128.
- Systèmes qui en dépendent : S16 (`AnimatedSpriteComponent`), S18 (couches défilantes et cellulaires), les quads libres d'effets (`EffectQuadComponent.cs:167`).
- Piste : ce chemin n'est pas branché sur `StaticSpriteComponent` (D11).

#### S15-P2 — Mode 3 avec la couleur (64, 64, 64), sans teinte par entité
- Fichiers : `SpriteRendererComponent.cs:86-88, 820, 898, 1210`
- Symbole : `Mode3FrontColor`
- Preuve : `SpriteRendererComponent.cs:86-87` : « The PSX GPU's mode 3 draws the front colour at a quarter: the binary has no tint per entity ».
- Ce que la feature reproduit : `back + front/4`, par un mélange additif d'un quart de la couleur. La couleur du composant est ignorée.
- Systèmes qui en dépendent : ceux de P1.
- Piste : la règle « le binaire n'a pas de teinte » vaut pour le jeu d'origine. Elle s'applique pourtant à tout sprite en Mode3 du moteur.

#### S15-P3 — Quad PSX libre (POLY_FT4) avec la règle de texel de la PS1
- Fichiers : `SpriteRendererComponent.cs:41-45, 90-95, 838-946, 1012-1039`, `PsxQuad.fx` (en entier)
- Symboles : `DrawPsxQuad`, `QueuePsxQuad`, `PsxQuadTexelShift`, `PosePsxQuadFrame`, `PsxQuad.fx`
- Preuve :
  - `SpriteRendererComponent.cs:90-92` : « half a texel (the PS1 reads the texel floor(u + 1/2)) plus 1/4096 of a texel » ;
  - `PsxQuad.fx:9` : « Free PSX quad (ADR-0068) » ;
  - ADR-0068:12 : « The original binary draws every entity and effect image as one `POLY_FT4` ».
- Ce que la feature reproduit :
  - quatre sommets libres, découpés selon la diagonale TR-BL, sans élimination de faces ;
  - couverture par la règle du coin haut-gauche ;
  - texel `floor(u + 1/2)` choisi dans le shader, au facteur entier k.
- Systèmes qui en dépendent : S16 (`AnimatedSpriteComponent.cs:588, 594`), les quads d'effets (`EffectQuadComponent.cs:167`).
- Piste : la fiche classait la constante `PsxQuadTexelShift` en soupçon. Elle est établie (commentaire et ADR-0068).

#### S15-P4 — Modes de fusion « PSX » de `SpriteBlendMode`
- Fichiers : `SpriteBlendMode.cs:13-39`, `SpriteRendererComponent.cs:133-156, 437-446`
- Symboles : `SpriteBlendMode.AlphaBlend`, `Additive`, `Subtractive`, `AdditiveBlendState`, `SubtractiveBlendState`
- Preuve :
  - `SpriteBlendMode.cs:18` : « (the PSX "Average" blend mode) » ;
  - `SpriteBlendMode.cs:25` : « PSX GPU additive blend » ;
  - `SpriteBlendMode.cs:34` : « PSX GPU subtractive blend » ;
  - `SpriteRendererComponent.cs:146` : « what the PSX GPU's subtractive mode does » ;
  - ADR-0034:58 : « the Alundra port's reproduction of the PlayStation ».
- Ce que la feature reproduit :
  - moyenne 0,5 / 0,5 à l'alpha 0,5 ;
  - addition et soustraction saturées ;
  - alpha de destination préservé.
- Systèmes qui en dépendent : `StaticSpriteComponent.blend_mode`, le fondu d'écran (`ScreenEffectComponent`), les couches de fond (S18), les actions de cutscène (S22, `CutsceneActionPropertyEditor.cs:156-192`).
- Piste : ce sont aussi des modes génériques. Seul le nommage « PSX » les rattache à la PSX.

#### S15-P5 — Semi-transparence PSX des couches de fond
- Fichiers : `SpriteRendererComponent.cs:1192-1218`
- Symbole : surcharge interne `DrawSprite(Texture2D, …, SpritePsxSemiTransparency)`
- Preuve : ADR-0053:6-7 : « the author's rule "the binary decides": the backdrops render the per-texel semi-transparency like the original ».
- Ce que la feature reproduit : les deux entrées de P1 sur les quads de couverture et sur les cellules. Le `Blend` de la couche est ignoré.
- Systèmes qui en dépendent : S18 (`ScrollingLayerComponent`, `CellularLayerComponent`, non audités ici).
- Piste : aucune.

### S16 — Animation 2D

Audit : [retrodoc-review-animation2d.md](retrodoc-review-animation2d.md), partie 2.1.

#### S16-P1 — Piste `Corners` : une partie dessinée comme un quadrilatère libre PSX
- Fichiers : `CasaEngine/Framework/Assets/Animations/Animation2dTrackData.cs`, `Animation2dPartRuntimeState.cs`, `Animation2dCompositionSampler.cs`, `Animation2dBoundsCalculator.cs`, `AnimatedSpriteComponent.cs`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`
- Symboles : `Animation2dTrackProperty.Corners`, `Animation2dCornersKeyframeData`, `Animation2dPartRuntimeState.HasCorners`, `AnimatedSpriteComponent.DrawCornerQuad`
- Preuve :
  - `Animation2dTrackData.cs:201-203` : « offsets in pixels (y up) from the value of the Position track of the part, in the order of the PS1 data » ; « a mirrored axis names its window one texel back ».
  - `AnimatedSpriteComponent.cs:571` : « Draws a part whose corner track is active as a free PSX quad (E19.g G2b-2, ADR-0069) » ; appel `_spriteRenderer.DrawPsxQuad(...)` (588, 594).
  - ADR-0069, Contexte : « The original binary draws every entity image as one `POLY_FT4` of four signed vertices ».
- Systèmes qui en dépendent : S15 (`SpriteRendererComponent.DrawPsxQuad`, voir `retrodoc-review-sprites.md`), le calcul de bornes, l'éditeur (snapshot d'historique, `Animation2dAssetInspectorPanel.cs:3454`), `Animation2dCornerTrackTests`.
- Piste : la piste n'est pas éditable dans la timeline (ADR-0069, dernière puce) ; elle n'existe que par import.

#### S16-P2 — Horloge logique en ticks entiers pour les fins d'animation
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`
- Symboles : `SetLogicalTickRate`, `AdvanceLogicalTicks`, `ResetLogicalClock`, `SeekLogicalClock`, `LogicalTick`, `LogicalDurationTicks`
- Preuve :
  - `AnimatedSpriteComponent.cs:73` : « Logical clock of the animation ends (see SetLogicalTickRate) » ; boucle par tick `for (var applied = 0; applied < ticks; applied++)` (341) ; durée `Math.Max(1, (int)Math.Round((double)durationSeconds * _logicalTickRate, ...))` (411-413).
  - ADR-0046, Contexte : « A game that simulates on a fixed integer tick (the Alundra port, 50 Hz) sees the end of an animation one tick late or early » ; source : `docs/plan-e19-opcodes.md`.
- Faits : c'est la seule partie du système qui avance par appel et non par temps écoulé. ADR-0046 D2 limite ce compte aux fins (`AnimationFinished`, `AnimationLooped`) : les images, les collisions et les événements dessinés restent en temps réel (`Update(elapsedTime)`, 237). Le sampler, lui, n'avance qu'en secondes (`CurrentTime += MathF.Max(0f, elapsedTime);`, `Animation2dCompositionSampler.cs:76`).
- Systèmes qui en dépendent : la couche de jeu du portage (appelants de `AdvanceLogicalTicks` non cherchés hors tests), `AnimatedSpriteLogicalEndClockTests`.
- Piste : décision acceptée par l'auteur (ADR-0046) ; écart assumé à la règle « tout avance avec le temps écoulé ».

#### S16-P3 — Mode de semi-transparence PSX des sprites dessinés par les parties
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`
- Symboles : `DrawComposedAnimation`, `DrawCornerQuad`
- Preuve : « ADR-0051: a sprite that carries a PSX semi-transparency mode is queued as two disjoint passes » (558) ; `sprite.SpriteData.PsxSemiTransparency` (561, 589).
- Systèmes qui en dépendent : S15, qui porte la feature (`retrodoc-review-sprites.md`) ; S16 n'en est qu'un appelant.
- Piste : relevée dans S15, citée ici pour l'appel.

### S18 — Couches de fond 2D et effets d'écran

Audit : [retrodoc-review-backdrop-layers-and-screen-effects.md](retrodoc-review-backdrop-layers-and-screen-effects.md), partie 2.1.

#### S18-P1 — Couches cellulaires : routines de cellule, `rand()` de la bibliothèque C et écran fixe de 320 x 240
- Fichiers : `CasaEngine/Framework/Rendering/CellularLayers/CellularLayerService.cs` ; `CellularCellType.cs` ; `CellularCellDefinition.cs` ; `CasaEngine/Framework/Application/Components/CellularLayerComponent.cs`
- Symboles : `CellularLayerService.Advance`, `AdvanceNormalCell`, `AdvanceFallRespawnCell`, `ComputeWaveDraw`, `ScreenWidth`, `ScreenHeight`, `CellMax`, `CellularLayerComponent.RandomSource`
- Preuve :
  - `CellularLayerService.cs:6` : « the cellular mode of Alundra's backdrop layers » ; `:22-23` : « draws from the C library rand() of the original (0x80081E6C, ADR-0050) » ; `:29-32` : « The original engine's fixed framebuffer size ... never configurable », `ScreenWidth = 320` ;
  - `:320` et `:337-339` : adresses `0x8005CC64`, `0x8005C0AC..0x8005C158` ; `:480-482` : « the PSX signed-division rounding correction » ;
  - ADR-0050:5-6 : « the original binary `ALUN_CD.EXE`, France, decides ».
- Faits : tout avance par ticks entiers poussés par le jeu (`SetFrame(cameraX, cameraY, ticks, cameraTarget)`, ligne 210 ; boucle `for (var tick = 0; tick < ticks; tick++)`, ligne 233) : jamais avec le temps écoulé. La cadence V (`AnimFrameTimer++`, 258-268), la dérive et la période des cellules, le compteur de vague (`_waveTick`, 237) sont comptés en ticks.
- Systèmes qui en dépendent : S18 ; S07 (`SpriteRendererComponent.DrawSprite` à mode PSX) ; la DLL de jeu hors dépôt, qui pousse les ticks.
- Piste : la règle du dépôt (tout avance avec le temps écoulé) est contournée ici par construction, au nom de la fidélité au binaire : la conversion temps vers ticks reste au jeu, ce que le document du système doit dire.

#### S18-P2 — Couches défilantes : parallaxe entière, défilement automatique et cadence V au tick
- Fichiers : `CasaEngine/Framework/Rendering/ScrollingLayers/ScrollingLayerService.cs` ; `ScrollingLayerState.cs` ; `ScrollingLayerConfiguration.cs`
- Symboles : `ScrollingLayerService.SetFrame`, `Advance`, `AdvanceLayerOneTick`, `ComputeParallaxOffset`, `ScrollingLayerConfiguration`
- Preuve :
  - `ScrollingLayerService.cs:15-22` : « This service knows nothing about the PSX fidelity rules ... The single tick-based clock and its per-layer accumulators (Advance) mirror the original engine's own RenderLayerToBuffer (GraphicManager.cs:868-925) exactly, one tick at a time » ;
  - `ScrollingLayerService.cs:59-60` : « the original's own clamped, non-negative g_cameraScrollingX - see AlundraCameraMath.ToOriginalScrollSpace » ;
  - `ScrollingLayerConfiguration.cs:5-6` : « (Alundra: 640x480) ... (Alundra: 320x240, the original's own framebuffer) ».
- Faits : avance au tick, comme P1 (`for (var tick = 0; tick < ticks; tick++)`, 174-183) ; seul le recalcul des décalages tourne à chaque `Advance`, même à zéro tick (185-191). La parallaxe est une division entière tronquée (319-322).
- Systèmes qui en dépendent : S18 ; S07 ; la DLL de jeu ; `Layers2dDemo`.
- Piste : même remarque que P1 sur la règle du temps écoulé.

#### S18-P3 — Semi-transparence PSX des couches et de la teinte
- Fichiers : `ScrollingLayerDefinition.cs` ; `ScrollingTintDefinition.cs` ; `CellularLayerDefinition.cs` ; `ScrollingLayerComponent.cs` ; `CellularLayerComponent.cs`
- Symboles : `ScrollingLayerDefinition.PsxSemiTransparency`, `ScrollingTintDefinition.PsxSemiTransparency`, `CellularLayerDefinition.PsxSemiTransparency`, `ScrollingLayerComponent.ResolveTintDraw`, `Quarter`
- Preuve :
  - `ScrollingLayerDefinition.cs:64-70` : « PSX semi-transparency mode of the layer (ADR-0051, extended to the background layers) » ; `CellularLayerDefinition.cs:42-48`, même texte ;
  - `ScrollingTintDefinition.cs:11-12, 32` (ADR-0066) ; `ScrollingLayerComponent.cs:298-334` : `case SpritePsxSemiTransparency.Mode0: ... (byte)128 ... Mode3: Quarter(...)` ;
  - ADR-0053:12 : « The sheets of the backdrop layers of the Alundra port are the content of the PSX video memory ».
- Faits : sans mode, une entrée avec `Blend` ; avec mode, l'entrée passe par la surcharge `DrawSprite(..., SpritePsxSemiTransparency)` (Scrolling 261-276, Cellular 243-258). Pas de notion de temps.
- Systèmes qui en dépendent : S07 (deux entrées par mode, `retrodoc-review-sprites.md` X7 et D29).
- Piste : rien de plus que les entrées des sprites.

#### S18-P4 — Quads d'effet PS1 poussés par le jeu, une trame persistante soumise à chaque `Update`
- Fichiers : `CasaEngine/Framework/Rendering/EffectQuads/EffectQuad.cs` ; `EffectQuadService.cs` ; `CasaEngine/Framework/Application/Components/EffectQuadComponent.cs`
- Symboles : `EffectQuad`, `EffectQuadService.SetFrame`, `EffectQuadComponent.Submit`
- Preuve : `EffectQuad.cs:8` : « One free PS1 textured quad of a pushed effect frame » ; `EffectQuadComponent.cs:117` (`DrawPsxQuad`) ; ADR-0071:12 : « The effects of the Alundra port (auras, rays, falling pieces) are free PS1 quads ».
- Faits : `SetFrame` remplace la trame, qui « stays until the next SetFrame or Clear » (`EffectQuadService.cs:39-41`) ; le composant la soumet à chaque `Update` (157-160). Le rythme est celui des poussées du jeu et des `Update`, pas du temps écoulé ; ADR-0071:51-52 l'assume (voir D3).
- Systèmes qui en dépendent : S07 (`DrawPsxQuad`, ADR-0068) ; la DLL de jeu ; `EffectQuadDemo`.
- Piste : aucune autre que D3.

#### S18-P5 — Trame figée : l'image du tour précédent, comme dans le jeu d'origine
- Fichiers : `CasaEngine/Framework/Rendering/FrozenFrames/FrozenFrameService.cs` ; `FrameRetention.cs` ; `FrameCapturePlanner.cs` ; `CasaEngine/Framework/Application/Components/FrozenFrameComponent.cs`
- Symboles : `FrozenFrameService.RequestCapture`, `ShowBase`, `FrameRetention.CopyRetainedToCaptured`
- Preuve :
  - `FrozenFrameService.cs:11-13` : « the image kept is the one of the Draw of the previous tour, user interface and veils included » ;
  - ADR-0086:16-17 : « The image the original game shows is the one drawn by the tour before the arming Update » ; source ADR-0086:5 : `docs/plan-e19-opcodes.md` du dépôt parent, le même plan qu'ADR-0050 rattache au binaire `ALUN_CD.EXE`.
- Faits : établie par « the original game » d'ADR-0086, qui ne nomme ni la PSX ni Alundra ; le rattachement au portage passe par la source E19. La règle est comptée en tours (`Update` puis `Draw`), par nature : ce n'est pas une cadence.
- Systèmes qui en dépendent : S10 (`RenderPipeline.Render`, lignes 410-421, 456-482, 636-648) ; S03 (vue active) ; S18 (retour d'écran, qui partage la cible retenue).
- Piste : le document du système peut dire que l'image est celle du tour d'avant, quelle que soit la cadence d'affichage.

#### S18-P6 — Voile d'écran additif ou soustractif, et voile au-dessus de l'UI
- Fichiers : `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs` ; `ScreenEffectLayer.cs` ; `ScreenEffectComponent.cs`
- Symboles : `ScreenEffectService.Blend`, `ScreenEffectLayer.AboveUI`
- Preuve :
  - `ScreenEffectLayer.cs:13-15` : « so a fade darkens the UI along with the scene (the Alundra warp fade darkening its life gauge, for instance) » ;
  - ADR-0033:10-11 : « The chantier originates in the Alundra port ... in the original PSX game, a warp fade captures the last frame » ; ADR-0034:15-16 : « the additive and subtractive modes, which the Alundra port depends on because the PlayStation blends its own fades that way ».
- Faits : la rampe en secondes avance avec le temps écoulé (`_fadeElapsed += elapsedSeconds`, `ScreenEffectService.cs:344`) ; la rampe en frames est traitée en H1. Le service se déclare sans les règles PSX (« 16.16 fixed point, channel swap, truncating division, persistence lock, tick-vs-frame cadence », 14-17), laissées à la DLL.
- Systèmes qui en dépendent : S18 ; données d'écrans et cinématiques (ADR-0081, ADR-0088) ; S07 (`SpriteBlendMode`).
- Piste : aucune.

### S20 — Audio

Audit : [retrodoc-review-audio.md](retrodoc-review-audio.md), partie 2.1.

#### S20-P1 — Cœur de SPU PlayStation logiciel, au niveau des registres
- Fichiers : `CasaEngine/Framework/Audio/Psx/PsxSpu.cs` (en entier), `PsxSpuHardwareTables.cs`, `IPsxSpuHost.cs`
- Symboles : `PsxSpu`, `PsxSpu.KeyOn` (283), `KeyOff` (321), `WriteRam` (109), `Render` (336)
- Preuve :
  - `PsxSpu.cs:4-7` : « Software PlayStation SPU core … Written from the psx-spx description of the SPU (https://psx-spx.consoledev.net/soundprocessingunitspu/ … cdromformat/) » ;
  - ADR-0058, décision : « A pure SPU core (`PsxSpu` …): register-level, 44,100 Hz, 16-bit, written from psx-spx formulas only ».
- Ce que la feature reproduit : 512 KB de RAM SPU, 24 voix, key on et key off par masque, ENDX, sortie stéréo 16 bits à 44 100 Hz. `PsxSpu.cs:303` : « psx-spx: key on "automatically initializes ADSR Volume to zero" ».
- Systèmes qui en dépendent : S20 (`PsxSpuSource`, `PsxSpuPort`, `AudioService.TryCreatePsxSpu`), l'éditeur (`AudioProfilerModel.cs:595`, `backend is IPsxSpuHost`), `AudioDemo` (`AudioDemo.cs:172`, `PsxSpuPort _spuPort`).
- Piste : les seuls usages relevés hors du dossier sont la démo et le profiler ; `psx-spu.md` dans `docs/engine/` le dit sans séquenceur (ADR-0061).

#### S20-P2 — Décodage ADPCM du SPU par bloc de 16 octets
- Fichiers : `PsxSpu.cs:523-579`, `PsxSpuHardwareTables.cs:76-86`
- Symboles : `PsxSpu.DecodeBlock`, `PsxSpuHardwareTables.CreateDefault`
- Preuve :
  - `PsxSpu.cs:6-7` : « for the sample decoding the SPU shares with CD-XA, https://psx-spx.consoledev.net/cdromformat/ » ;
  - `PsxSpu.cs:565` : « AMBIGUOUS: no capture plays the other nibbles, the rule is extended to them (ADR-0084). » ;
  - ADR-0084, décision : « The predictor adds each term shifted right by 5, then shifts the sum right by 1. Shifts 13 to 15 give -128 for a negative nibble ».
- Ce que la feature reproduit : décalage et filtre de l'en-tête de bloc, historique gardé entre blocs, drapeaux loop start, loop end, repeat ; boucle silencieuse sans arrêt possible (`PsxSpu.cs:591`, « there is no way to stop the output (psx-spx) »).
- Systèmes qui en dépendent : ceux de P1.
- Piste : la règle des captures nugget (ADR-0084) est étendue aux nibbles non capturés par décision de l'auteur.

#### S20-P3 — Compteur de hauteur et modulation par la voix précédente (PMON)
- Fichiers : `PsxSpu.cs:370-424`
- Symboles : boucle de `PsxSpu.Render`, pas de hauteur (`_counter`)
- Preuve :
  - `PsxSpu.cs:410` : « Pitch counter step of psx-spx "Pitch Counter": PMON modulates the step with the output of the previous voice » ;
  - `PsxSpu.cs:388` : `var advance = _counter[v] >> 12;` ;
  - `PsxSpu.cs:373` : « AMBIGUOUS (psx-spx): the factor of PMON uses the value of the previous voice computed in this same frame. »
- Ce que la feature reproduit : 1000h = 44 100 Hz ; le décalage de 12 bits extrait le nombre d'échantillons à avancer du compteur en virgule fixe 4.12 du matériel. La fiche le classait en soupçon : il est établi.
- Systèmes qui en dépendent : ceux de P1.
- Piste : aucune.

#### S20-P4 — Générateur de bruit
- Fichiers : `PsxSpu.cs:83, 426-448`
- Symbole : `PsxSpu.StepNoise`
- Preuve :
  - `PsxSpu.cs:426` : « Noise generator of psx-spx "SPU Noise Generator", once per output frame, before the voices. » ;
  - `PsxSpu.cs:433` : `var parity = ((_noiseLevel >> 15) ^ (_noiseLevel >> 12) ^ (_noiseLevel >> 11) ^ (_noiseLevel >> 10) ^ 1) & 1;` ;
  - `PsxSpu.cs:427` : « AMBIGUOUS (psx-spx): the initial timer and noise level are not specified (both zero) ».
- Ce que la feature reproduit : le registre à décalage du matériel et son horloge (NON, horloge validée par `PsxSpuPort`). Le second soupçon de la fiche (ligne 433) est établi.
- Systèmes qui en dépendent : ceux de P1.
- Piste : aucune.

#### S20-P5 — Enveloppe ADSR, volumes fixes et balayages
- Fichiers : `PsxSpu.cs:450-500, 602-683`
- Symboles : `PsxSpu.StepAdsr`, `StepSweep`, `StepEnvelope`
- Preuve :
  - `PsxSpu.cs:450` : « One envelope step of a voice (psx-spx "ADSR Register" and "Envelope Operation"), once per output frame » ;
  - `PsxSpu.cs:623` : « The psx-spx "Envelope Operation depending on Shift/Step/Mode/Direction", shared by the volume sweep and the ADSR » ;
  - ADR-0084 : « An exponential decrease of the ADSR rounds toward minus infinity. »
- Ce que la feature reproduit : attaque, déclin, maintien, relâche, linéaire et exponentiel, ENVX ; balayage des volumes de voix (phase inversée pour une valeur négative). Choix marqués `AMBIGUOUS` aux lignes 306, 475, 655, 672.
- Systèmes qui en dépendent : ceux de P1.
- Piste : aucune.

#### S20-P6 — Unité de réverbération du SPU, à 22 050 Hz
- Fichiers : `CasaEngine/Framework/Audio/Psx/PsxSpuReverb.cs` (en entier), `PsxSpuDefaultReverbFir.cs:3-15`, `PsxSpu.cs:232-260`
- Symboles : `PsxSpuReverb.Process`, `Tick`, `Same`, `Comb`, `Apf`, `Fir`
- Preuve :
  - `PsxSpuReverb.cs:4-6` : « Reverb unit of the software SPU (task T4.3), written from psx-spx (… "SPU Reverb Registers", "SPU Reverb Formula" …) » ;
  - `PsxSpuReverb.cs:148` : « AMBIGUOUS (psx-spx): vIIR = -8000h negates the stored value on the hardware; not reproduced. » ;
  - `PsxSpuReverb.cs:111-113` : gain de deux en sortie (ADR-0263).
- Ce que la feature reproduit : zone de travail ESA à 7FFFEh, étages same, diff, comb, all-pass, adresse de tampon `MAX(ESA, (BufferAddress + 2) AND 7FFFEh)` (ligne 167-168), saturation 16 bits des intermédiaires, décimation par le FIR de 39 coefficients. Sans FIR, l'unité est contournée.
- Systèmes qui en dépendent : ceux de P1.
- Piste : l'écart vIIR = -8000h est une différence connue avec le matériel, à reporter dans les limites de `psx-spu.md` (dans `docs/engine/`) si elle n'y est pas.

#### S20-P7 — Interpolation gaussienne du SPU, ou cubique par défaut
- Fichiers : `CasaEngine/Framework/Audio/Psx/PsxSpuInterpolation.cs:19-68`, `PsxSpu.cs:92-100`
- Symboles : `PsxGaussianInterpolator`, `PsxCubicInterpolator`, `IPsxSpuInterpolator`
- Preuve :
  - `PsxSpuInterpolation.cs:19-21` : « psx-spx does not define a cubic interpolation, so the segment choice is an engine decision » ;
  - ADR-0084 : « The Gaussian interpolation adds its four terms shifted right by 14, then shifts the sum right by 1. » ;
  - `PsxSpu.cs:100` : `tables.HasGaussianTable ? new PsxGaussianInterpolator(tables) : PsxCubicInterpolator.Instance`.
- Ce que la feature reproduit : la gaussienne à 4 points du matériel, quand l'appelant fournit la table ; sinon une cubique du moteur.
- Systèmes qui en dépendent : ceux de P1.
- Piste : voir X1 pour la cubique.

#### S20-P8 — Hébergement : anneau de registres et envois de RAM bornés par bloc
- Fichiers : `CasaEngine/Framework/Audio/Software/PsxSpuSource.cs` (en entier), `Psx/PsxSpuPort.cs` (en entier), `Backends/SoftwareAudioBackend.cs:485-521`
- Symboles : `PsxSpuSource`, `PsxSpuPort`, `IPsxSpuHost`
- Preuve :
  - `PsxSpuSource.cs:48-50` : « One PsxSpu hosted by the software mixer (plan T4.4). The game thread (single producer) feeds a register ring and an upload staging buffer; the audio thread … applies them in order at the start of every block » ;
  - `PsxSpuPort.cs:122-124` : envoi limité à 256 KB par bloc, « a 512 KB bank takes two ».
- Ce que la feature reproduit : l'écriture de registres par un pilote son PlayStation, depuis le thread du jeu. Le port valide voix, index et horloge de bruit (exceptions d'arguments).
- Systèmes qui en dépendent : `AudioService.TryCreatePsxSpu`, `AudioDemo`.
- Piste : le pas des écritures est le bloc audio ; voir la base de temps en tête de partie.

### S21 — Vidéo MDEC

Audit : [retrodoc-review-video-guide.md](retrodoc-review-video-guide.md), partie 2.1.

#### S21-P1 — Trame BS (versions 1 à 3) et lecteur de bits par demi-mots
- Fichiers : `CasaEngine/Framework/Video/Mdec/MdecBitstreamDecoder.cs`, `CasaEngine/Framework/Video/Mdec/MdecBitReader.cs`
- Symboles : `MdecBitstreamDecoder.Decode` (en-tête), `MdecBitstreamDecoder.HeaderSize`, `FrameIdentifier`, `MaxQuantScale`, `MdecBitReader`
- Preuve :
  - `MdecBitstreamDecoder.cs:15-16` : « Written from the public psx-spx description of the BS formats (https://psx-spx.consoledev.net/cdromfileformats/, "BS Compression" sections) and of the MDEC data input ».
  - Lignes 29-31 : `FrameIdentifier = 0x3800`, `MaxQuantScale = 0x3F` ; lignes 75-92 : identifiant, échelle de quantification, version 1 à 3.
  - `MdecBitReader.cs:6-9` : « the stream is a sequence of little-endian 16-bit halfwords and the bits of each halfword are consumed from bit 15 down to bit 0 ».
- Systèmes qui en dépendent : S21 seul (lecteur, composant), et par lui l'élément vidéo de l'UI (`CasaUIAssetProvider.TryCreateVideo`), les cut-scenes (`PlayVideoSprite`, `StartVideoSprite`, S22) et `CameraTrackComponent`.
- Piste : à garder ; le format de trame est celui de la console par décision (ADR-0128).

#### S21-P2 — Codes DC et AC du flux BS, mots MDEC `(run << 10) | level` et fin de bloc `FE00`
- Fichiers : `CasaEngine/Framework/Video/Mdec/MdecBitstreamDecoder.cs`
- Symboles : `MdecBitstreamDecoder.Decode`, `ReadBlockAc`, `ReadDcDifference`, `EndOfBlockWord`, tables `Row010` à `Row000000000001`
- Preuve :
  - Lignes 8-10 : « one DC word `(quantScale << 10) | (dc & 0x3FF)`, the run-length words `(run << 10) | (level & 0x3FF)` exactly as coded (an escape word is passed on unchanged), and one end-of-block word ».
  - Lignes 114-128 : trois prédicteurs DC en version 3 (Cr, Cb, Y partagé), `(predictor + difference * 4) & 0x3FF`.
  - Ligne 134 : fin de trame `raw == EndOfFrameDc` (0x1FF) en versions 1 et 2 ; lignes 361-368 : code `1111111111` en version 3.
  - Ligne 221 : « 000001 + 16 bits: escape, the word as is ».
- Systèmes qui en dépendent : comme P1.
- Piste : `docs/engine/video.md` (lignes 82, 107, 114, 150) marque plusieurs règles « engine choice » (forme du mot DC, lecture de la magnitude, repli sur 10 bits, échappement de niveau 0) : ce sont les points où l'imitation n'est pas garantie fidèle.

#### S21-P3 — Déquantification, zig-zag et saturation sur 11 bits
- Fichiers : `CasaEngine/Framework/Video/Mdec/MdecFrameDecoder.cs`
- Symboles : `MdecFrameDecoder.ReadBlock`, `QuantRaster`, `ZagZig`, `QuantByScan`, `Clamp11`, `SignExtend10`
- Preuve :
  - Ligne 11 : « Written from the public psx-spx description of the MDEC and from the engine's own specification ».
  - Ligne 159 : `target[0] = Clamp11(scale == 0 ? dc * 2 : dc * QuantByScan[0]);` ; ligne 201 : `Clamp11((level * QuantByScan[k] * scale + 4) >> 3)`.
  - Lignes 22-32 : matrice par défaut, entrée 0 = 2.
- Faits : `docs/engine/video.md:168` dit que psx-spx écrit `/ 8` et que le moteur arrondit par décalage (choix du moteur) ; `video.md:174` dit que les entrées 1 à 63 de la matrice viennent de MPEG-1, psx-spx n'en donnant que quelques-unes.
- Systèmes qui en dépendent : comme P1.
- Piste : à garder ; une matrice propre au jeu d'origine demanderait un changement de conteneur (`video.md:268`).

#### S21-P4 — IDCT entière à deux passes sur la table d'échelle de psx-spx
- Fichiers : `CasaEngine/Framework/Video/Mdec/MdecFrameDecoder.cs`
- Symboles : `MdecFrameDecoder.Idct`, `ScaleTable`, `IdctTable`, `BuildIdctTable`
- Preuve :
  - Lignes 47-58 : `ScaleTable` « Scale table S of section 1.9, as unsigned 16-bit patterns » ; ligne 133 : `table[i] = ((short)ScaleTable[i]) >> 3;`.
  - Lignes 233 et 247 : `(sum + 0x0FFF) >> 13`.
- Faits : `video.md:210` cite `[M: IDCT]` (psx-spx) pour la table 16 bits à 14 bits de fraction, et `video.md:234` dit que la constante `0x0FFF` est celle de psx-spx, marquée « or so ». Pas de saturation entre les passes, comme le dit `video.md:236`.
- Systèmes qui en dépendent : comme P1.
- Piste : à garder ; l'écart d'arrondi au matériel est assumé (ADR-0128 ligne 31).

#### S21-P5 — Conversion YCbCr vers RGB, ordre des blocs Cr, Cb, Y1 à Y4, macroblocs par colonnes et recadrage
- Fichiers : `CasaEngine/Framework/Video/Mdec/MdecFrameDecoder.cs`, `CasaEngine/Framework/Video/Mdec/MdecBitstreamDecoder.cs`
- Symboles : `MdecFrameDecoder.WriteMacroblock`, `MdecFrameDecoder.Decode`, `MacroblockColumns`, `MacroblockRows`, `MdecBitstreamDecoder.BlocksPerMacroblock`
- Preuve :
  - `MdecFrameDecoder.cs:270-276` : `91881 * crValue`, `-22525 * cbValue - 46812 * crValue`, `116130 * cbValue`, puis `(byte)(Clamp128(r) + 128)`.
  - `MdecFrameDecoder.cs:110-112` : « Column by column, each column top to bottom (section 1.11) », `originX = (macroblock / rows) * MacroblockSize`.
  - `MdecBitstreamDecoder.cs:26` : « Number of blocks of a macroblock: Cr, Cb, Y1, Y2, Y3, Y4 ».
- Faits : `video.md:243` donne les formules réelles de psx-spx (1,402, 0,3437, 0,7143, 1,772, saturation -128..127, plus 128) ; `video.md:261` cite `[M: macroblock layout]` (données « usually arranged vertically ») et fixe l'ordre par colonnes en décision du moteur ; `video.md:262` cite la section « STR Resolution » de psx-spx pour le recadrage aux multiples de 16.
- Systèmes qui en dépendent : comme P1.
- Piste : à garder ; sortie toujours en 24 bits, pas de mode 15 bits (ADR-0128 ligne 33).

### S33 — Démos et projets d'exemple

Audit : [retrodoc-review-demos-and-samples.md](retrodoc-review-demos-and-samples.md), partie 2.1.

#### S33-P1 — `AudioDemo` pilote le SPU PlayStation logiciel
- Fichiers : `CasaEngine.Demos/Demos/AudioDemo.Stress.cs:185-219` ; `AudioDemo.cs:12, 172` ; `AudioDemo.Hud.cs:12`
- Symboles : `AudioDemo.StartSpu`, `PsxSpuPort`, `PsxSpuHardwareTables.CreateDefault`, `AudioService.TryCreatePsxSpu`
- Preuve : « One synthetic ADPCM block (shift 0, filter 0) … The SPU uses the engine's default tables (ADPCM filters from psx-spx, formula reverb FIR, no Gaussian table) » (185-187) ; registres écrits par `TrySetPitch`, `TrySetAdsr(voice, 0x1FC0000F)`, `TrySetVolume` (211-218).
- Ce que la démo montre : quatre voix du SPU sur un bloc ADPCM en boucle, pendant le test de charge de la démo audio.
- Systèmes qui en dépendent : S20 ; entrées existantes P1 (cœur de SPU), P2 (ADPCM), P5 (ADSR) et P8 (hébergement) de `retrodoc-review-audio.md`, qui citent déjà `AudioDemo` (lignes 167 et 243).
- Piste : rien de neuf à créer ; la démo est le seul consommateur hors moteur avec le profiler (P1 de l'audit audio).

#### S33-P2 — Les samples vidéo jouent des clips MDEC
- Fichiers : `Projects/VideoSample/`, `VideoAudioSample/`, `VideoSpriteSample/`, `VideoSpriteExitSample/`, `VideoCameraTrackSample/` (README et `AssetInfos.json`)
- Symboles : type d'asset `mdecvideo`, actions `PlayVideo`, `PlayVideoSprite`, `StartVideoSprite`, `PlayCameraTrack`
- Preuve : `Projects/VideoSample/README.md:3` « plays a synthetic MDEC clip from data alone (ADR-0128) » ; `VideoSpriteSample/README.md:3`, `VideoCameraTrackSample/README.md:3`, `VideoAudioSample/README.md:3` disent de même ; `VideoSample/README.md:40` : « catalogued with the `mdecvideo` asset type ».
- Ce que les samples montrent : la vidéo MDEC (décodeur du flux BS de la PlayStation) en écran, en sprite du monde, au-delà de la cutscene qui l'a lancée, et comme horloge d'une piste de caméra. Les clips sont synthétiques (« no game data is involved », `VideoSample/README.md:11`).
- Systèmes qui en dépendent : S21 (P1 à P5 de `retrodoc-review-video-guide.md`), S03 (H3 de `retrodoc-review-cameras-and-views.md` pour `VideoCameraTrackSample`), C1 de `retrodoc-review-video-guide.md`.
- Piste : rattacher aux entrées P1-P5 de l'audit vidéo ; aucune nouvelle entrée.

#### S33-P3 — Images de couches PSX gardées dans le contenu des démos
- Fichiers : `CasaEngine.Demos/Content/PsxBackdropLayers/*.png` ; `CasaEngine.Demos/CasaEngine.Demos.csproj:38-40`
- Symboles : aucun code (voir D11)
- Preuve : le nom du dossier ; `mode0.png`, `mode1.png` (modes de semi-transparence) ; les démos qui les lisaient, `BackdropLayersPsxSemiTransparencyDemo.cs`, `BackgroundTintPsxMode0Demo.cs`, `PsxFreeQuadDemo.cs`, ont été retirées par `07e354d0b`.
- Ce que le contenu montrait : la semi-transparence PSX des couches et des sprites, et le quad libre PS1.
- Systèmes qui en dépendent : S18 (P3 de `retrodoc-review-backdrop-layers-and-screen-effects.md`), S15 (P1, P3, P5 de `retrodoc-review-sprites.md`).
- Piste : demander à l'auteur si le retrait de ces démos était voulu pour toute la famille PSX ; si oui, le contenu et la règle de copie restent seuls.

#### S33-P4 — Démos et samples qui montrent une imitation établie ailleurs, sans nommer la PSX
- Fichiers et rattachements :
  - `CasaEngine.Demos/Demos/Layers2dDemo.cs` (couches défilantes et cellulaires, « the snow is a second kind of layer made of small independent cells », 72-75) → P1 et P2 de `retrodoc-review-backdrop-layers-and-screen-effects.md` (qui cite déjà la démo, ligne 177) ; son avance au tick est H3 du même audit (ligne 237).
  - `FrozenFrameDemo.cs` (trame figée, 73-76) → P5 du même audit (ADR-0033 : « in the original PSX game, a warp fade captures the last frame », cité ligne 214).
  - `TileMapDemo.cs` (voile soustractif au-dessus de l'UI, 41-42, 48-50) → P6 du même audit (ADR-0034 : « because the PlayStation blends its own fades that way »).
  - `Projects/WalkMeshSample/README.md:8` (`character_motion_fixed_step` 1/30, « the characters step at a fixed 30 Hz ») → P4 de `retrodoc-review-character-motion.md` (pas fixe calqué sur l'horloge de logique du portage).
  - `Projects/BufferedResolutionSample/` et `PixelUiSample/` (résolution virtuelle déclarée par le monde ou le projet, `BufferedResolutionSample/README.md:3`, `PixelUiSample/README.md:23`) → P1 de `retrodoc-review-cameras-and-views.md` (le mode entier exact utilisé par chaque monde n'a pas été lu).
- Preuve : les citations ci-dessus ; `rg -i "psx|playstation|decompil"` sur ces fichiers ne trouve rien : les démos ne nomment pas la PSX, ce sont les ADR et les audits des systèmes qui l'établissent.
- Systèmes qui en dépendent : S18, S06, S03.
- Piste : aucune nouvelle entrée ; à reprendre dans le rapport global PSX comme « montré par ».


## 3. Hypothèses, à confirmer par l'auteur

### S02 — Monde, scène, entités et composants

Audit : [retrodoc-review-world-and-entities.md](retrodoc-review-world-and-entities.md), partie 2.2.

#### S02-H1 — Règle de contact « moyenne des rayons » des cylindres solides
- Fichiers : `CasaEngine/Framework/Scene/Solids/SolidRegistry.cs:8-16, 41, 98`
- Symboles : `SolidRadiusRule.Average`, `SolidRegistry.RadiusRule`, `SolidRegistry.Touches`
- Preuve :
  - `var reach = RadiusRule == SolidRadiusRule.Sum ? moverRadius + solid.Radius : (moverRadius + solid.Radius) * 0.5f;` (98), `Average` par défaut (41) ;
  - ADR-0269:31 : « `RadiusRule`, the inclusive bounds of the vertical window and of the cone, and the rule `rA` are choices of this record, to be measured by the game against its own reference ».
- Ce que la feature reproduit : deux corps se touchent à la moyenne de leurs rayons, et non à leur somme. Ce n'est pas la règle géométrique usuelle.
- Pourquoi c'est un soupçon : la règle par défaut n'est pas géométrique, et l'ADR renvoie à « la référence » du jeu. Mais ni le code ni ADR-0269 ni `walk-mesh-tasks.md` ne nomment la PSX, un jeu d'origine ou la décompilation.
- Systèmes qui en dépendent : S06 (contrôleur en mode walk mesh), S05 (`SolidCylinderComponent`).
- Piste : demander à l'auteur si la moyenne des rayons reproduit le jeu porté.

Aucune feature du périmètre n'avance par frame :
- `SurviveTimerObjective` (`SurviveTimerObjective.cs:18`) et `GameplayModeRunner` (`GameplayModeRunner.cs:37`) cumulent `frameTime.DeltaTime` ;
- `UpdateSequence` (`World.cs:187, 889`) est un compteur qui ne pilote aucun mouvement ;
- `TickPolicy.EveryFrame` décide si une entité est mise à jour, pas de combien elle avance.

Les événements de segments et de régions sont émis par pas du système de mouvement (`SegmentTriggerSystem.cs:220`, `GroundRegionSystem.cs:178`). Leur cadence relève de S06, non lu.

### S03 — Caméras et vues

Audit : [retrodoc-review-cameras-and-views.md](retrodoc-review-cameras-and-views.md), partie 2.2.

#### S03-H1 — `PictureScale` pour des pixels non carrés sur un écran de 224 lignes
- Fichiers : `PerspectiveCameraComponent.cs:59-81, 136-151`
- Symbole : `PerspectiveCameraComponent.PictureScale`
- Preuve : ADR-0169:10 : « Some source data describe a camera whose vertical focal length is a fraction of the horizontal one (pixels that are not square). On a 224 line screen, with a fraction of about 0.933 ... ».
- Ce que la feature reproduirait : la projection d'un affichage à pixels non carrés (224 lignes) des données source.
- Systèmes qui en dépendent : S10 (frustum de culling), S15 (sprites enfants de la caméra, ADR-0169 Consequences).
- Piste : ni la PSX ni le jeu ne sont nommés ; « source data » et « 224 lignes » font penser à l'affichage PSX. À confirmer par l'auteur.

#### S03-H2 — `PictureOffset`, projection décentrée
- Fichiers : `PerspectiveCameraComponent.cs:42-57, 139-151`
- Symbole : `PerspectiveCameraComponent.PictureOffset`
- Preuve : ADR-0147:24 : « shifts the picture without moving the point of view (off-centre projection) ».
- Ce que la feature reproduirait : un décalage du centre de projection, comme un décalage d'écran de la géométrie d'origine.
- Systèmes qui en dépendent : `PerspectiveCameraSample` (fiche S03), S10.
- Piste : aucune source ne nomme la PSX ; c'est une hypothèse faible.

#### S03-H3 — Piste de caméra au rythme des images d'une vidéo MDEC
- Fichiers : `CameraTrackAsset.cs:56, 62-71`, `CameraTrackComponent.cs:10-29, 151-190`
- Symboles : `CameraTrackAsset`, `CameraTrackKey.Frame`, `CameraTrackComponent`
- Preuve :
  - `CameraTrackAsset.cs:56` : « Zero-based frame index, the base of `MdecVideoPlayer.CurrentFrameIndex` » ;
  - ADR-0266, Context : « The poses come with the video data; they are not written by hand » ;
  - la PSX est nommée dans S21, pas ici (`MdecFrameDecoder.cs:11` : « the public psx-spx description of the MDEC »).
- Ce que la feature reproduirait : une caméra 3D posée image par image sur une vidéo, comme les cinématiques du jeu d'origine.
- Systèmes qui en dépendent : S21 (horloge vidéo), S22 (actions de cutscene `PlayCameraTrack`, `StartCameraTrack`).
- Piste : la piste avance avec l'horloge de la vidéo ou avec le temps écoulé (`_time += elapsedTime`, ligne 176), jamais par appel d'`Update` : elle respecte la règle du temps écoulé. Seul le lien avec MDEC est à confirmer.

Aucune feature du périmètre n'avance par frame ou par appel d'`Update` au lieu du temps écoulé. Ce qui a été vérifié : `CameraTrackComponent.Update` (temps), `ViewportCameraNavigation.Fly` et `ComputeFieldOfViewDelta` (`ElapsedSeconds`), `DebugOverlay.RecordDraw` (`deltaSeconds`), `Follow2dCameraComponent` (saut immédiat, sans lissage).

### S04 — Entrées

Audit : [retrodoc-review-input.md](retrodoc-review-input.md), partie 2.2.

#### S04-H1 — Lissage temporel de `Axis` sur les deux frames précédents
- Fichiers : `CasaEngine/Engine/Input/Axis.cs:13-14, 163-170`
- Symboles : `Axis.TemporalSmoothing`, `Axis._previousValues`
- Preuve : `Value = (_previousValues[0] + _previousValues[1] + Value) / (_previousValues.Length + 1);` (ligne 167).
- Ce que la feature fait : une moyenne sur trois frames, quelle que soit leur durée.
- Pourquoi c'est une hypothèse : aucune source ne nomme la PSX. Elle est relevée parce qu'elle avance par frame et non avec le temps écoulé (règle du dépôt). La gravité et la sensibilité numériques du même type avancent, elles, avec `elapsedTime` (lignes 99-115).
- Systèmes qui en dépendent : aucun, la classe est inatteignable (D6).
- Piste : à supprimer avec `Axis` ou à passer en constante de temps ; à confirmer par l'auteur.

#### S04-H2 — Axes souris de `Axis` et de `InputMapping` en pixels par frame
- Fichiers : `CasaEngine/Engine/Input/Axis.cs:122-124, 141-144`, `CasaEngine/Framework/Input/InputMapping.cs:40-42, 57-58`
- Symboles : `Axis.Update` (branche analogique), `InputMapping.Update` (branche analogique)
- Preuve : `Value = ValueRaw * Sensitivity;` avec `ValueRaw = mouseManager.DeltaX` (`Axis.cs:122, 143`) ; `Pressed = valueRaw >= DeadZone;` avec `valueRaw = mouseManager.DeltaX` (`InputMapping.cs:40, 58`).
- Ce que la feature fait : un seuil d'appui et une valeur d'axe tirés du déplacement entre deux frames, sans division par le temps.
- Pourquoi c'est une hypothèse : aucune source ne nomme la PSX. Un delta souris par frame est courant dans les moteurs, mais le seuil `DeadZone` d'un mapping souris dépend alors de la cadence.
- Systèmes qui en dépendent : les mappings analogiques souris des `.buttonsMapping`.
- Piste : à confirmer par l'auteur. Ce n'est probablement pas une imitation PSX.

### S05 — Physique et collision

Audit : [retrodoc-review-physics-and-collision.md](retrodoc-review-physics-and-collision.md), partie 2.2.

#### S05-H1 — La projection `TopDownElevation` (X, -(Y - Z), 0) est celle du jeu d'origine
- Fichiers : `CasaEngine/Engine/Physics/SimulationSpacePolicy.cs:149-166`
- Symboles : `TopDownElevationSimulationSpacePolicy.DeriveRenderPosition`, `Up`
- Preuve : ligne 165 : `return new Vector3(logicalPosition.X, -(logicalPosition.Y - logicalPosition.Z), 0f);`. ADR-0003:27 décrit la politique sans nommer de jeu.
- Ce que la feature reproduit : une vue de dessus où l'élévation remonte à l'écran, de sorte que deux entités à des hauteurs différentes se recouvrent.
- Pourquoi c'est un soupçon : `SnapRenderPosition`, dans la même classe, dit reproduire « the original engine » (P1), en parlant de « that same Y-down row ». Mais le doc de la classe et ADR-0003 ne nomment ni la PSX ni un jeu.
- Systèmes qui en dépendent : S06 (déplacement sur un champ en Z haut), les démos `TopDownElevationDemo`.
- Piste : demander à l'auteur si cette projection vient du portage.

#### S05-H2 — La physique n'avance au plus que d'un pas fixe par appel, et non avec le temps écoulé
- Fichiers : `CasaEngine/Engine/Physics/PhysicsEngineSettings.cs:9-13`, `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs:746-762`
- Symboles : `PhysicsEngineSettings.MaxSubSteps`, `BepuPhysicsEngine.Update`
- Preuve :
  - `MaxSubSteps = 1` (ligne 10).
  - `BepuPhysicsEngine.cs:754-755` : `_accumulator -= numSubSteps * FixedTimeStep; int clampedSteps = Math.Min(numSubSteps, MaxSubSteps);`.
  - ADR-0146 (Contexte) : « a call that carries two steps or more performs one and loses the rest ».
- Ce que la feature fait : sous 60 images par seconde, la simulation fait un pas de 1/60 s par frame et jette le reste. La vitesse de la physique dépend alors du nombre de frames. La règle du dépôt (`openspec/config.yaml`, citée par `retrodoc-audit.md:223`) veut que tout avance avec le temps écoulé.
- Pourquoi c'est un soupçon : ni le code ni ADR-0146 ne nomment la PSX. Le commentaire de `PhysicsEngineSettings` parle de compenser un ralentissement, ce qui n'est pas fait avec la valeur 1.
- Systèmes qui en dépendent : tous les mondes simulés ; l'aperçu de cutscène (ADR-0146, limite c).
- Piste : demander à l'auteur si la valeur 1 imite un jeu d'origine qui ralentit avec ses frames, ou si c'est un réglage par défaut à revoir.

Aucune autre feature du périmètre n'avance par frame. `AdvanceKinematic` (`PhysicsBaseComponent.cs:364`) et le pas des corps reçoivent le temps écoulé. Les champs de triangles n'ont pas d'état temporel.

### S06 — Déplacement du personnage

Audit : [retrodoc-review-character-motion.md](retrodoc-review-character-motion.md), partie 2.2.

#### S06-H1 — `JumpMove` avance d'un pas par appel, et non avec le temps écoulé
- Fichiers : `CasaEngine/Framework/Scene/CharacterMotion/JumpMove.cs:56-70`
- Symbole : `JumpMove.Step`
- Preuve : `StepsDone++;` puis `var t = StepsDone / (float)StepCount;`. Le paramètre `elapsedTime` n'est pas utilisé.
- Ce que la feature reproduit : un saut d'un nombre fixe de pas (doc, lignes 8-12 : « in exactly StepCount steps of the controller »).
- Pourquoi c'est un soupçon : aucune source lue ne nomme la PSX ni le portage pour ce type. En mode variable (`FixedTimeStep` 0, la valeur par défaut, `CharacterMotionSystem.cs:179-183`), un pas est une frame, ce qui va contre la règle du dépôt : tout avance avec le temps écoulé.
- Systèmes qui en dépendent : S06.
- Piste : demander si `JumpMove` vient d'un saut au tick du jeu d'origine.

#### S06-H2 — Mode « heading » : sondes à ±45°, déviation de 11,25°, 16 passes, sans décélération
- Fichiers : `CharacterControllerSettings.cs:138-147`, `CharacterControllerComponent.WalkMesh.cs:448-574, 642-650`
- Symboles : `ProbeAngle`, `DeflectStep`, `MaxPasses`, `TryWalkStep`, `MoveTowardsScalar`
- Preuve : `ProbeAngle = MathF.PI / 4f`, `DeflectStep = MathF.PI / 16f`, `MaxPasses = 16`.
- Ce que la feature reproduit : un algorithme de marche sur triangles par cap dévié par pas fixes d'angle.
- Pourquoi c'est un soupçon : ADR-0268 et ADR-0283 ne nomment ni la PSX ni le portage (recherche par mots-clés). Le style (constantes angulaires en puissances de deux, passes bornées, refus au premier contact) ressemble à un portage, mais ce n'est pas établi.
- Systèmes qui en dépendent : S06, S02 (segments), `WalkMeshSample`.
- Piste : demander l'origine de l'algorithme et de D7.

#### S06-H3 — `MinMoveDistance` réglable à 0 pour un corps qui avance d'une unité de virgule fixe
- Fichiers : `CharacterControllerSettings.cs:118-124`
- Symbole : `MinMoveDistance`
- Preuve : « a script-driven body stepping by one fixed-point unit ».
- Ce que la feature reproduit : l'application d'un pas de déplacement d'une seule unité de virgule fixe.
- Pourquoi c'est un soupçon : le commentaire ne nomme ni la PSX ni le jeu. Le lien avec P1 (16.16) et P3 (scripts de PNJ) le rend probable.
- Systèmes qui en dépendent : S06.
- Piste : à confirmer par l'auteur.

### S07 — Scripts et coroutines

Audit : [retrodoc-review-scripting-and-coroutines.md](retrodoc-review-scripting-and-coroutines.md), partie 2.2.

#### S07-H1 — `WaitForFrames` et les attentes de cinématique comptées en updates
- Fichiers : `CasaEngine/Framework/Scripting/Coroutines/WaitForFrames.cs:16-20` ; `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:154-158, 192-195, 957-958` ; `CutsceneDirector.cs:44-54, 69-73, 104-108`
- Symboles : `WaitForFrames`, `WaitFramesCutsceneActionData`, l'action `FadeScreenFrames`, `CutsceneActionCoroutineFactory.WaitFor`, `CutsceneDirector.Step`, `StepsFor`
- Preuve :
  - `_remainingFrames--; return _remainingFrames <= 0;` : un décrément par appel, quel que soit le temps écoulé ;
  - ADR-0088:18 : « A frame is one game update … Frame-counted actions ignore elapsed time and `TimeScale` » ; ADR-0088:33 : « on a machine that runs more updates per second, frame-counted actions run faster in seconds. That is the intent » ;
  - ADR-0304 (Context) : « One example is a game whose logic counts frames, draws its random numbers every frame and must replay a session identically » ;
  - `WaitFor` : `owner.IsManualClock ? new WaitForFrames(owner.StepsFor(seconds)) : new WaitForSeconds(seconds)`.
- Ce que la feature reproduit : une attente en nombre d'updates (ou de pas d'une horloge manuelle) et non en temps écoulé, comme un jeu dont la logique compte les frames.
- Pourquoi c'est une hypothèse : aucune source lue ne nomme la PSX ou la décompilation. C'est pourtant un écart assumé à la règle du dépôt « tout avance avec le temps écoulé » : ADR-0088 le décide, et ADR-0304 le justifie par un jeu à logique en frames.
- Systèmes qui en dépendent : S22 (cinématiques : `WaitFrames`, `FadeScreenFrames`, horloge manuelle d'ADR-0304), les effets d'écran (`ScreenEffectService.StartFadeFrames`, ADR-0088:22).
- Piste : demander à l'auteur si le « game whose logic counts frames » d'ADR-0304 est le portage d'un jeu PSX.

Écartés comme imitations :
- `yield return null` reprend à `FrameIndex + 1` (`CoroutineManager.cs:367-370`). C'est un ordonnancement (« l'update suivant », comme dans Unity), pas une durée. `FrameIndex` vient de `GameManager` ou de `World.UpdateSequence + 1L` (`World.cs:884`).
- `WaitForSeconds` et `WaitForSecondsRealtime` avancent avec le temps écoulé (`context.DeltaTime`, `context.UnscaledDeltaTime`).
- `ScriptArcBallCamera` avance avec `elapsedTime` (`ScriptArcBallCamera.cs:120`).

### S09 — Assets : catalogue, chargement, sérialisation

Audit : [retrodoc-review-assets.md](retrodoc-review-assets.md), partie 2.2.

#### S09-H1 — Plancher d'ambiante à 128/255 des matériaux importés « legacy »
- Fichiers : `CasaEngine/Framework/Assets/Loaders/LegacyImportedMaterialPresentation.cs:15-17, 25-29`, `LegacyMaterialImportProfile.cs:4-10, 45-75`
- Symboles : `LegacyImportedMaterialPresentationResolver.BrightAmbientFloor`, `AlphaCutoutCutoff`, `LegacyMaterialImportHint.BrightAmbient`
- Preuve : `private const float BrightAmbientFloor = 128f / 255f;`, `private const float AlphaCutoutCutoff = 0.35f;`, puis `ambientColor = Vector3.Max(ambientColor, brightAmbientFloor);`.
- Ce que la feature ferait : relever l'ambiante d'un matériau marqué « bright ambient » à 128/255, et couper l'alpha à 0,35 pour un matériau « alpha cutout ».
- Pourquoi c'est seulement une hypothèse : aucune source ne nomme la PSX ni la décompilation. La doc dit même « the contract itself stays generic and does not encode any game-specific naming rules » (`LegacyMaterialImportProfile.cs:36-38`), et les commits d'origine (`20c466fed`, `df6b1df85`, `e1ce96ae8`, du 2026-04-07) disent « generic ». La valeur 128 rappelle la convention « couleur neutre à 128 » relevée en H1 de `retrodoc-review-sprites.md`.
- Règle du temps écoulé : sans objet (calcul fait à l'import).
- Systèmes qui en dépendent : S12 (matériaux), S13 (modèles statiques importés), `RiggedModelToStaticModelConverter.cs:266-280`.
- Piste : demander à l'auteur d'où viennent « legacy », 128/255 et 0,35.

### S10 — Pipeline de rendu 3D

Audit : [retrodoc-review-render-pipeline.md](retrodoc-review-render-pipeline.md), partie 2.2.

#### S10-H1 — Éviction des cibles HDR comptée en appels de `Render`, non en temps
- Fichiers : `CasaEngine/Framework/Rendering/HdrTargetEviction.cs:12-22` ; `RenderPipeline.cs:362, 1029-1037`
- Symboles : `HdrTargetEviction.MaxIdleRenders`, `HdrTargetEviction.IsStale`, `RenderPipeline._renderIndex`
- Preuve : `public const int MaxIdleRenders = 4;` et `return currentRender - lastUsedRender > maxIdleRenders;`, avec `_renderIndex++` à chaque `Render`.
- Faits : une cible inutilisée est détruite après quatre appels de `Render`, quelle que soit la durée écoulée. Le commentaire donne la raison : « so that a view throttled to a lower rate keeps its target between its renders » (lignes 13-15).
- Systèmes qui en dépendent : S10 (cibles HDR, bloom, FXAA, pré-passe, SSAO).
- Piste : rien ne relie cette règle à la PSX ; je la relève seulement parce qu'elle avance par appel et non par temps (règle du dépôt). Une vue limitée à moins d'un quart de la cadence d'affichage (`ViewUpdateMode.Throttled`) perd sa cible entre deux rendus : à trancher par l'auteur.

### S14 — Animation squelettique

Audit : [retrodoc-review-skeletal-animation.md](retrodoc-review-skeletal-animation.md), partie 2.2.

#### S14-H1 — Interpolation par paliers (`AnimationInterpolationMode.Step`) des pistes squelettiques
- Fichiers : `CasaEngine/Framework/Animations/AnimationInterpolationMode.cs:9-13` ; `AnimationClipSampler.cs:159-162, 170-173` ; `AnimationClipCompressor.cs:89-137` ; `AnimationClipAsset.cs:57-61, 146-173`
- Symboles : `AnimationInterpolationMode.Step`, clés `translation_interpolation`, `rotation_interpolation`, `scale_interpolation`
- Preuve : ADR-0158 dit « A character animation can be authored as poses that jump from one to the next. glTF describes this with the `STEP` interpolation mode ». Le plan source s'appelle `docs/tasks/skinned-vertex-colour-step-animation-tasks.md` et va de pair avec ADR-0157 (« skinned meshes multiply their vertex colour and draw without a texture », S13).
- Ce que la feature fait : elle tient une pose jusqu'à la clé suivante.
- Pourquoi c'est un soupçon :
  - des personnages en couleurs de sommet, sans texture, animés par poses tenues, ressemblent à des données de personnages PSX ;
  - mais ni l'ADR-0158 ni le plan (recherche `psx|alundra|playstation|ps1|binary`, sans résultat) ne nomment la PSX ; la source citée est glTF.
- Temps : le palier se choisit sur le temps en secondes (`timeSeconds >= end.TimeSeconds`). Rien n'avance par frame.
- Systèmes qui en dépendent : S13 (lecture glTF, d'après ADR-0158), l'import de l'éditeur (compression).
- Piste : demander à l'auteur si ce besoin vient d'un portage PSX.

Aucune feature du périmètre n'avance par frame ou par appel d'`Update`. J'ai vérifié : `AnimationState.Update` et `AdvanceForced` (`elapsedSeconds * Speed`), `AnimationClipNode.Advance`, le fondu croisé et l'inertialisation (`_crossFadeElapsedSeconds`, `_lastFrameDeltaSeconds` en secondes), le foot lock (`dt`), l'aperçu de l'éditeur (`PreviewWorldDriver.Tick(gameTime)`), et `CurrentFrame` (dérivé du temps, D11). La règle « tout avance avec le temps écoulé » est respectée.

### S15 — Sprites

Audit : [retrodoc-review-sprites.md](retrodoc-review-sprites.md), partie 2.2.

#### S15-H1 — `color_scale` de 0 à 2, avec la convention « couleur sur 128 »
- Fichiers : `SpriteRendererComponent.cs:1333-1358`, `StaticSpriteComponent.cs:87-105`, `docs/engine/static-sprite-component.md:85`
- Symboles : `MaxColorScale`, `ToShaderColor`, `StaticSpriteComponent.ColorScale`
- Preuve :
  - `SpriteRendererComponent.cs:1336` : « as a hardware blend of texture × colour / 128 » ;
  - ADR-0171:10 : « Hardware that multiplies a texture by a colour over 128 (128 being neutral) ».
- Ce que la feature reproduit : une modulation de texture qui peut éclaircir jusqu'à environ deux fois.
- Pourquoi c'est un soupçon : ni le code ni l'ADR ne nomment la PSX. C'est la modulation de texture de la PS1, mais le texte ne dit que « hardware ».
- Systèmes qui en dépendent : `StaticSpriteComponent`.
- Piste : demander à l'auteur si ce « hardware » est la PS1.

#### S15-H2 — Choix du texel à l'écran avec une marge de 1/4096
- Fichiers : `ScreenTexelSprite.fx:77`, `SpriteRendererComponent.cs:953-1010`
- Symboles : `ScreenTexelSprite.fx` (PS), `TryComputeScreenGrid`, `DrawScreenTexelEntry`
- Preuve :
  - `ScreenTexelSprite.fx:77` : `floor((centre - GridOrigin) / GridTexelSize + 1.0f / 4096.0f)` ;
  - ADR-0301:9 : « 4.5 at 1920 x 1080 for 240 design lines ».
- Ce que la feature reproduit : des pixels de texel identiques entre des couches à des profondeurs différentes.
- Pourquoi c'est un soupçon :
  - la marge de 1/4096 reprend celle de `PsxQuadTexelShift` (P3) ;
  - 240 lignes est la hauteur PS1 ;
  - mais ADR-0301 parle seulement d'« un projet consommateur » et ne nomme pas la PSX.
- Systèmes qui en dépendent : `StaticSpriteComponent.screen_texel_snap`.
- Piste : demander à l'auteur si le projet consommateur est le portage d'Alundra.

Aucune feature du périmètre n'avance par frame : le mouvement et la teinte de `StaticSpriteComponent` avancent avec le temps reçu (`StaticSpriteComponent.cs:284-332`), ce qui respecte la règle « moteur moderne ».

### S16 — Animation 2D

Audit : [retrodoc-review-animation2d.md](retrodoc-review-animation2d.md), partie 2.2.

#### S16-H1 — Interpolation par palier seulement
- Fichiers : `CasaEngine/Framework/Assets/Animations/Animation2dTrackData.cs`, `Animation2dCompositionSampler.cs`
- Symboles : `Animation2dInterpolationMode`, `Animation2dCompositionSampler.ApplyTrack`
- Preuve : `public enum Animation2dInterpolationMode { Step }` (`Animation2dTrackData.cs:19-22`) ; `if (track.Interpolation != Animation2dInterpolationMode.Step) { throw ... }` (`Animation2dCompositionSampler.cs:218-221`).
- Faits : aucune source lue ne relie ce choix à la PSX ; ADR-0046 (Contexte) dit seulement que les temps exportés tombent sur la grille de 50 Hz.
- Systèmes qui en dépendent : tout le système.
- Piste : demander à l'auteur si le palier seul vient des données du jeu d'origine ou d'un choix de format.

### S17 — Cartes de tuiles

Audit : [retrodoc-review-tilemaps.md](retrodoc-review-tilemaps.md), partie 2.2.

#### S17-H1 — Phase d'animation partagée entre les tuiles d'une même référence dans le recouvrement trié
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:45-60, 96-122, 989-1018`
- Symboles : `SortedOverlayTile.Tile`, `_overlayTileCache`, `CachedOverlayTile`, `AddSortedOverlayTile`
- Preuve : `TileMapComponent.cs:52-55` : « every live entry with the same TileReference holds the very same instance ... what keeps sibling entries of one reference in phase with each other, as they are in the original renderer ».
- Ce que la feature reproduit : toutes les tuiles animées d'une même référence avancent ensemble, et gardent leur phase quand le recouvrement est reconstruit.
- Pourquoi c'est un soupçon : « the original renderer » renvoie au moteur d'origine d'un jeu porté, sans nommer la PSX ni le jeu. Le partage de phase est un comportement de rendu du jeu d'origine, pas du matériel. La feature avance avec le temps écoulé, donc la règle « tout avance avec le temps écoulé » est respectée.
- Systèmes qui en dépendent : S17 seul (appelants de `AddSortedOverlayTile` : les tests, et selon la doc de la méthode, un proxy de monde du jeu).
- Piste : demander à l'auteur si « original renderer » désigne Alundra, et si c'est une fidélité au jeu à classer avec les imitations.

### S18 — Couches de fond 2D et effets d'écran

Audit : [retrodoc-review-backdrop-layers-and-screen-effects.md](retrodoc-review-backdrop-layers-and-screen-effects.md), partie 2.2.

#### S18-H1 — Rampe de voile comptée en appels de `Update`
- Fichiers : `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs:246-324, 334-341` ; `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:174, 185`
- Symboles : `ScreenEffectService.StartFadeFrames` (deux surcharges), `ScreenEffectService.Update`, `_fadeFrameCount`, `_fadeFrameStep`
- Preuve : « over `frames` calls of Update, whatever the elapsed time they are given » (250) ; `_fadeFrameStep++; progress = _fadeFrameStep >= _fadeFrameCount ? 1f : _fadeFrameStep / (float)_fadeFrameCount;` (337-340) ; ADR-0088 : « A frame is one game update ... Frame-counted actions ignore elapsed time and TimeScale ».
- Faits : ADR-0088 et ADR-0172 ne nomment ni la PSX ni un jeu (recherche `rg -i`). `docs/engine/screen-effects.md:27-29` dit que la « cadence par tick logique » PSX reste dans la DLL. La rampe avance d'un pas par appel d'`Update`, contre la règle du dépôt (tout avance avec le temps écoulé), par décision écrite (ADR-0088) ; ADR-0081:39 avait refusé ce mode pour les écrans.
- Systèmes qui en dépendent : cinématiques (`FadeScreenFrames`), aperçu de cinématique de l'éditeur (ADR-0142).
- Piste : dire si cette rampe vient du portage PSX (rythme à 60 Hz du jeu d'origine) ou d'un besoin propre aux cinématiques.

#### S18-H2 — Retour d'écran à pas demandé par le jeu
- Fichiers : `CasaEngine/Framework/Rendering/ScreenFeedback/ScreenFeedbackService.cs:12-16, 73-79` ; `ScreenFeedbackPlanner.cs:22-30`
- Symboles : `ScreenFeedbackService.Step`, `ScreenFeedbackService.Decide`
- Preuve : « Step asks to apply the effect once at the next render of the target view (two calls in one tour count as one) » ; `docs/engine/screen-feedback-pass.md:69` : « one step every two frames of a 60 Hz original » ; `docs/tasks/screen-feedback-pass-tasks.md:35` : « pas une grille de quads ni des modes de mélange PSX câblés » et `:61` : « aucun nom de jeu, de décompilation ou de projet parent ».
- Faits : le plan interdit de nommer l'origine ; aucune source lue ne nomme la PSX ou le jeu. Le moteur avance d'un pas par appel de `Step` suivi d'un rendu ; le rythme en temps est celui que le jeu choisit.
- Systèmes qui en dépendent : S10 (`RenderPipeline.Render`, `PresentWithWindowFeedback`) ; S03 (`VirtualResolutionPresenter`).
- Piste : confirmer que la transition de ADR-0288 (image tournée, mise à l'échelle, mélangée à elle-même) vient du portage.

#### S18-H3 — `Layers2dDemo` pousse un tick par `Update`
- Fichiers : `CasaEngine.Demos/Demos/Layers2dDemo.cs:240-257`
- Symboles : `Layers2dDemo.Update`
- Preuve : « the number of logic ticks since the last push (one per update here) » ; `SetFrame(_scrollX, 0, 1, _cameraTarget)` ; `_scrollX += 3` ou `+= 1` par `Update`.
- Faits : la démo, seule utilisatrice des deux services de couches dans le dépôt, fait avancer couches, nuages, neige et défilement de caméra d'un pas par `Update`, quelle que soit la durée de l'image : contre la règle du dépôt. La démo ne nomme pas la PSX ; elle dit « these layers were made for pixel-exact 2D games » (27-28).
- Systèmes qui en dépendent : démos.
- Piste : à trancher par l'auteur : convertir le temps écoulé en ticks dans la démo, ou assumer le pas par image.

### S22 — Cutscenes

Audit : [retrodoc-review-cutscenes.md](retrodoc-review-cutscenes.md), partie 2.2.

#### S22-H1 — `WaitFrames` et `FadeScreenFrames`, comptés en updates
- Fichiers : `CasaEngine/Framework/Cutscenes/WaitFramesCutsceneActionData.cs:3-19`, `FadeScreenFramesCutsceneActionData.cs:7-13`, `CutsceneActionCoroutineFactory.cs:154-198`, `CutsceneActionTypes.cs:16-17`
- Symboles : `WaitFramesCutsceneActionData`, `FadeScreenFramesCutsceneActionData`, `WaitForFrames`, `ScreenEffectService.StartFadeFrames`
- Preuve : « Waits a number of game updates (frames) instead of seconds: the elapsed time and the time scale are ignored » ; `yield return new WaitForFrames(waitFramesAction.Frames.Value);` ; ADR-0088 (Decision) : « A frame is one game update … Frame-counted actions ignore elapsed time and `TimeScale` ».
- Déjà consigné : S07, `retrodoc-review-scripting-and-coroutines.md`, entrée H1 (`WaitForFrames` et les attentes de cinématique comptées en updates). Cette entrée ne fait que la rattacher à S22, sans la réécrire.
- Pourquoi c'est une hypothèse : aucune source lue ne nomme la PSX ni la décompilation. C'est un écart décidé (ADR-0088) à la règle « tout avance avec le temps écoulé ».
- Systèmes qui en dépendent : S22, S07 (coroutines), les effets d'écran.
- Piste : demander à l'auteur si ces actions servent un portage PSX.

#### S22-H2 — L'horloge manuelle du directeur et le compteur `PlayElapsedFrames`
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs:41-115, 175-178, 606-623` ; `CutsceneActionCoroutineFactory.cs:454-477, 702, 744-749, 849-958, 964-967`
- Symboles : `CutsceneDirector.Step`, `StepsPerSecond`, `StepsFor`, `PlayElapsedFrames`, `AdvancePlayClock`, `ClipDrive`, `PoseClipOnSteps`
- Preuve : `PlayElapsedFrames++;` puis `PlayElapsedSeconds = (double)PlayElapsedFrames / StepsPerSecond;` sous horloge manuelle (lignes 613-617) ; `StepsFor` : `Math.Ceiling(seconds * StepsPerSecond - 0.001)` ; ADR-0304 (Context) : « One example is a game whose logic counts frames, draws its random numbers every frame and must replay a session identically ».
- Ce que la feature reproduit : un temps de cinématique fait de pas entiers à cadence fixe, comme un jeu dont la logique compte les frames. Sous le directeur du monde, `PlayElapsedFrames` ne fait que compter les updates. Il est exposé dans les notifications et dans l'aperçu (« frames »).
- Pourquoi c'est une hypothèse : ADR-0304 cite Unity (`PlayableDirector` en mode manuel), pas la PSX ni la décompilation. La démo `CutsceneManualClockDemo` tourne à 15 pas par seconde (fiche), cadence non rattachée à une source.
- Systèmes qui en dépendent : S22, S07 (le `CoroutineManager` propre au directeur), S12 (animation squelettique, `SkinnedMeshComponent.DriveAnimation`).
- Piste : demander à l'auteur si « a game whose logic counts frames » est un jeu PSX porté.

### S25 — IA : navigation et steering

Audit : [retrodoc-review-ai-navigation.md](retrodoc-review-ai-navigation.md), partie 2.2.

#### S25-H1 — La vitesse désirée du steering change d'un incrément par update, et non avec le temps écoulé
- Fichiers : `SteeringAgentComponent.cs:541-577` ; `SteeringPhysicsBridgeComponent.cs:58-61` ; `CharacterControllerSteeringBridgeComponent.cs:97`
- Symboles : `SteeringAgentComponent.CalculateCommand`, `SteeringPhysicsBridgeComponent.Update`, `CharacterControllerSteeringBridgeComponent.TryBuildCommand`
- Preuve :
  - `desiredVelocity = new SteeringForceVector(Kinematics.Velocity.X + totalForce.X / Settings.Mass, …)` : `elapsedTime` n'intervient pas ;
  - le pont physique en mode `DesiredVelocity` prend cette vitesse telle quelle ; en mode `Force` (défaut, `SteeringAgentSettings.cs:13`) il intègre `force / mass * elapsedTime` (ligne 107) ;
  - le pont contrôleur lit toujours `command.DesiredVelocity`, quel que soit `OutputMode`.
- Ce que la feature reproduit : l'intégration « vitesse += force / masse » d'une boucle à pas constant.
- Pourquoi c'est un soupçon : aucune source ne nomme la PSX ni la décompilation. Le commit « restore buckland runtime behavior » indique un portage d'une bibliothèque d'IA. Avec le système en mode variable (`FixedTimeStep` 0, `CharacterMotionSystem.cs:179-183`), l'accélération dépend du nombre de frames, ce qui va contre la règle du dépôt : tout avance avec le temps écoulé. Le commentaire du système (`CharacterMotionSystem.cs:216-218`) affirme que les agents de steering « only ever accumulate `elapsedTime` linearly », ce que ce calcul contredit.
- Systèmes qui en dépendent : S25, S06 (contrôleur), S05 (corps physique).
- Piste : demander si l'intégration par update est voulue (reproduction d'une référence) ou s'il faut y faire entrer le pas.

#### S25-H2 — Wander borne le pas à 16 ms au minimum
- Fichiers : `WanderSteeringBehaviorRuntime.cs:29`
- Symbole : `WanderSteeringBehaviorRuntime.Calculate`
- Preuve : `float jitter = Math.Max(0.0f, JitterPerSecond) * Math.Max(elapsedTime, 0.016f);`
- Ce que la feature reproduit : un tremblement au moins égal à celui d'une frame à 60 Hz.
- Pourquoi c'est un soupçon : aucune source ne nomme la PSX. Au-dessus de 60 images par seconde, ou en pas fixe plus court, le tremblement par seconde augmente avec la fréquence, contre la règle du temps écoulé.
- Systèmes qui en dépendent : S25.
- Piste : demander l'origine de la valeur 0,016.

#### S25-H3 — L'ancienne famille de steering et `PathManager` avancent d'un pas par appel
- Fichiers : `SteeringsBehaviors/Wander.cs:76-94` ; `SteeringBehavior.cs:66` ; `PathManager.cs:84-115`
- Symboles : `SteeringBehavior.Calculate()` (sans paramètre de temps), `Wander.Calculate`, `PathManager<T>.UpdateWithCycles`
- Preuve : `public abstract Vector3 Calculate();` ; `wanderTarget += new Vector3(jitter * …)` à chaque appel ; `while (elapsedCycles < AllocatedCycles …)` par `Update`.
- Ce que la feature reproduit : des comportements et une recherche découpée en cycles à chaque tick.
- Pourquoi c'est un soupçon : aucune source ne nomme la PSX. Le budget en cycles par update est une technique de recherche découpée dans le temps ; le budget en temps est cassé (D6). Contre la règle du temps écoulé pour le tremblement de Wander. Aucun appelant.
- Systèmes qui en dépendent : aucun (code mort).
- Piste : à confirmer par l'auteur, ou à traiter avec le retrait de l'ancienne famille (X1).

### S32 — Pilotage à distance et automation

Audit : [retrodoc-review-remote-control-and-automation.md](retrodoc-review-remote-control-and-automation.md), partie 2.2.

#### S32-H1 — L'automation `--save-project` attend 60 frames au lieu d'une durée
- Fichiers : `CasaEngine.Editor/GameEditor.cs`
- Symboles : `GameEditor.TryApplyAutomationSaveProject`, `_automationSaveProjectFramesRemaining`
- Preuve : `GameEditor.cs:10715` : `_automationSaveProjectFramesRemaining = 60;` ; 10719-10722 : `if (_automationSaveProjectFramesRemaining > 0) { _automationSaveProjectFramesRemaining--; return; }`.
- Systèmes qui en dépendent : S32 (automation), S28 (shell, sauvegarde).
- Faits : l'attente avant le relevé de l'état des écrans dépend du nombre d'appels de `Update`, contraire à la règle du dépôt (tout avance avec le temps écoulé). Aucune source ne nomme la PSX ni la décompilation : ce n'est probablement pas une imitation PSX, mais une attente d'outillage comptée en frames.
- Piste : remplacer par une durée sur `totalGameTime`, déjà utilisé par les autres étapes.

#### S32-H2 — Les opérations `--cutscene-edit-ops` sont appliquées une par frame
- Fichiers : `CasaEngine.Editor/EditorAutomationOptions.cs`
- Symboles : `EditorAutomationOptions.CutsceneEditOperations`
- Preuve : `EditorAutomationOptions.cs:71-74` : « applied one per frame after the select and add edits ».
- Systèmes qui en dépendent : S32 (automation), cutscenes.
- Faits : même règle que H1. Le code d'application (`GameEditor.cs:9707-9733`) n'a pas été lu ; seule la documentation XML le dit. Aucune mention PSX.
- Piste : confirmer par la lecture de `ApplyNextAutomationCutsceneOperation`.

### S33 — Démos et projets d'exemple

Audit : [retrodoc-review-demos-and-samples.md](retrodoc-review-demos-and-samples.md), partie 2.2.

#### S33-H1 — Les harnais d'automatisation de l'hôte comptent en updates
- Fichiers : `CasaEngine.Demos/DemoCycleAutomation.cs:37, 41, 105-124` ; `DemosGame.cs:72-77, 720-738` ; `DemoFrameStats.cs:19-21`
- Symboles : `DemoCycleAutomation.Update`, `DemosGame.TryRequestThenDemo`, `DemoFrameStats`
- Preuve : `if (++_framesInWorld < _framesPerWorld)` (`DemoCycleAutomation.cs:121`), `MaxUpdatesToLoadAWorld = 300` (41) ; `++_thenDemoFrames < _thenDemoFrame` (`DemosGame.cs:722`) ; `FirstFrame = 100`, `LastFrame = 700` (`DemoFrameStats.cs:19-20`).
- Ce que la feature fait : la durée de chaque monde du cycle, le moment du changement de démo et la fenêtre de mesure sont des nombres d'updates, non des durées. Règle du dépôt : tout avance avec le temps écoulé.
- Pourquoi c'est une hypothèse : aucune source ne nomme la PSX ; pour un harnais de mesure, compter les images est probablement voulu (la mesure de coût porte sur des images). Rien ne le rattache à la décompilation.
- Systèmes qui en dépendent : S32 (automation), S33.
- Piste : demander à l'auteur si ces harnais sont exemptés de la règle ; sinon, rien à reprendre au rapport PSX. Le cas de `PlayerComponent` (D5) relève d'un défaut d'entrée, non d'une imitation.

#### S33-H2 — Démos et samples rattachés à une hypothèse déjà ouverte ailleurs
- Fichiers et rattachements :
  - `CasaEngine.Demos/Demos/CutsceneManualClockDemo.cs:19-20, 30, 174-176` (« at 15 steps per second », pas accumulés sur le temps de jeu) → H2 de `retrodoc-review-cutscenes.md` (qui note déjà que la cadence de 15 pas par seconde n'est rattachée à aucune source).
  - `TopDownElevationDemo.cs:42-44` (espace (x, profondeur, élévation)) → H1 de `retrodoc-review-physics-and-collision.md` (« la projection `TopDownElevation` … est celle du jeu d'origine »).
  - `Projects/PerspectiveCameraSample/README.md:24-26` (`PictureOffset`, `PictureScale.Y`) et `OrientedSpriteSample` (même script, README:11) → H1 et H2 de `retrodoc-review-cameras-and-views.md`.
- Preuve : les citations ci-dessus.
- Pourquoi c'est une hypothèse : ces entrées sont des hypothèses dans leur propre audit ; les démos et samples n'apportent aucune source nouvelle.
- Systèmes qui en dépendent : S22, S05, S03.
- Piste : la réponse de l'auteur sur ces entrées vaut pour les démos.

## 4. Lecture d'ensemble et mentions hors entrées

### 4.1 Regroupement par famille

Ce regroupement est proposé par le coordinateur d'après les titres et les fichiers des entrées. Il ne change aucune entrée et ne remplace pas leur lecture.

Imitations établies (42) :

- Rendu 2D, 14 entrées : sprites (S15-P1 à S15-P5 : semi-transparence par texel, mode 3, quad libre `POLY_FT4`, modes de fusion), animation 2D (S16-P1 à S16-P3 : piste `Corners`, horloge en ticks, semi-transparence des parties), couches de fond et effets d'écran (S18-P1 à S18-P6 : couches cellulaires et défilantes, quads d'effet, trame figée, voile d'écran).
- Audio, 8 entrées : le cœur de SPU logiciel (S20-P1 à S20-P8).
- Vidéo, 5 entrées : le décodeur MDEC et son conteneur (S21-P1 à S21-P5).
- Mouvement et physique, 6 entrées : l'arrondi de la position de rendu en 16.16 (S05-P1) et le déplacement du personnage (S06-P1 à S06-P5).
- Caméras, 1 entrée : la résolution virtuelle au facteur entier (S03-P1).
- Modèles et animation 3D, 4 entrées : filtrage au plus proche et drapeaux de matériau (S13-P1, S13-P2), verrouillage des pieds et période de boucle (S14-P1, S14-P2).
- Démos et samples, 4 entrées : S33-P1 à S33-P4 n'ajoutent aucune imitation ; elles disent quelles démos et quels samples montrent une imitation établie ailleurs.

Hypothèses (31) :

- Avance comptée en frames, en updates ou en appels, et non avec le temps écoulé, 15 entrées : S04-H1, S04-H2, S05-H2, S06-H1, S07-H1, S10-H1, S18-H1, S18-H3, S22-H1, S22-H2, S25-H1, S25-H3, S32-H1, S32-H2, S33-H1. `openspec/config.yaml` porte la décision de l'auteur du 2026-12-22 : tout composant et toute action avancent avec le temps écoulé, jamais avec un nombre de frames. Ces features s'en écartent ; que leur origine soit la PSX reste à confirmer.
- Géométrie, affichage ou collision qui ressemblent à ceux du jeu d'origine, 9 entrées : S02-H1, S03-H1, S03-H2, S03-H3, S05-H1, S06-H2, S06-H3, S15-H1, S15-H2.
- Interpolation par paliers, 2 entrées : S14-H1, S16-H1.
- Autres, 5 entrées : S09-H1, S17-H1, S18-H2, S25-H2, S33-H2.

### 4.2 Mentions de la PSX ou du jeu d'origine hors de ces entrées

Contrôle fait par le coordinateur : `rg -l -i "psx|playstation|\bps1\b|decompil|alundra|psx-spx|mdec|\bspu\b"` sur les fichiers `.cs`, `.fx`, `.fxh`, `.md` et `.json` de `CasaEngine`, `CasaEngine.Editor`, `CasaEngine.EditorServices`, `CasaEngine.Compiler`, `CasaEngine.DotNetCompiler`, `CasaEngine.Shaders`, `GizmoTool`, `Tools`, `CasaEngine.Demos`, `Projects`, `CasaEngine.AposShapes` et `CasaEngine.Launcher`, hors `bin` et `obj`. 78 fichiers répondent. Le nom de 60 d'entre eux est cité par au moins une entrée des parties 2 et 3. Les 18 autres :

- Utilisateurs d'une imitation établie, qu'ils nomment par son type sans y ajouter de comportement :
  - le SPU (S20-P1 à S20-P8) : `CasaEngine/Framework/Audio/AudioService.cs` (`PsxSpuPort`, lignes 84 et 1562-1564), `IAudioBusBackend.cs` (lignes 47-48), `Software/MixerMessages.cs` (lignes 20-24), `Software/SoftwareMixer.cs` (lignes 100-101, 491, 744) ;
  - la vidéo MDEC (S21-P1 à S21-P5) : `CasaEngine/Framework/Video/MdecVideoAsset.cs`, `MdecVideoAssetLoader.cs`, `MdecVideoPlayer.cs`, `CasaEngine/Framework/Assets/AssetLoaderRegistry.cs` (ligne 64), `CasaEngine/Framework/Configuration/Constants.cs` (lignes 40-41), `CasaEngine/Framework/Scene/Entities/Components/VideoSpriteComponent.cs`, `CasaEngine/Framework/UI/Backend/MonoGame/Assets/CasaUIAssetProvider.cs`, `CasaEngine/Framework/UI/DataDrivenScreen.cs` (lignes 237 et 316) ;
  - les couches cellulaires (S18-P1) : `CasaEngine/Framework/Rendering/CellularLayers/CellularLayerState.cs` (ligne 7, « Alundra's `GraphicManager.cs:988-997` »).
- Faux positifs du motif : `CasaEngine.Shaders/TargetPlatform.cs` (`PlayStation4` et `PlayStation5` sont des plateformes cibles) ; `CasaEngine/Framework/Audio/Decoding/AdpcmDecoder.cs` et `WavDecoder.cs` (le nom `AdpcmDecoder` contient « mdec » ; ces fichiers décodent l'ADPCM des fichiers WAV).
- Mentions du jeu d'origine qu'aucune entrée ne porte, à lire par l'auteur :
  - `CasaEngine.Launcher/Program.cs:17` : une ligne en commentaire nomme le fichier de projet `alundra-casaengine-project-converter\alundra-project\AlundraGame.json`, sur un disque local. Ce n'est pas une imitation du matériel ; c'est une trace du projet consommateur dans le lanceur.
  - `CasaEngine/Framework/Assets/TileMap/TileMapData.cs:14-21` : le commentaire explique la copie de la carte par monde par un défaut vu dans « the Alundra port ». Le mécanisme est générique ; le commentaire en donne la motivation.

## 5. Limites

- Ce rapport ne relit pas le code : il vaut ce que valent les parties 2 des 34 audits. Chaque audit dit dans sa partie 2 ou 6 ce qui a été cherché et ce qui n'a pas été lu ; la passe transverse [retrodoc-review-cross-system.md](retrodoc-review-cross-system.md) liste le code qu'aucune revue n'a lu, où d'autres imitations peuvent rester.
- Périmètre (D16) : les sous-modules `MGUI/` et `NvgSharp/` et les tests ne sont pas audités.
- Le contrôle de la partie 4.2 compare des noms de fichiers : un fichier cité par une entrée peut porter une autre mention que celle que l'entrée décrit.
- Les documents de `docs/` et les ADR qui nomment la PSX ne sont pas listés ici. Les guides portent une note « PSX imitation » là où un comportement documenté est une imitation établie ; ces notes renvoient à ce rapport.
- Les 31 hypothèses sont autant de questions à l'auteur : chacune dit pourquoi elle n'est qu'un soupçon et ce qui la confirmerait.
