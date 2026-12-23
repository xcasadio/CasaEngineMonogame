# Doublons de features et de code : rapport global

- Date : 2026-12-23
- Commit lu : `94ce84447` (aucun fichier de code n'a changé depuis `8ae432136`)
- Objet : rapport global des doublons, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 6.3, décisions D14 et D15 de `design.md`) : les doublons de features, puis les doublons de code, au sens de classes ou de traitements qui font deux fois la même chose.
- Méthode : chaque entrée `Sxx-Xn` ou `Sxx-Cn` est recopiée, sans en changer le fond, de la partie 3 de l'audit de revue de son système (`retrodoc-review-<slug>.md`) ; chaque entrée `Tn` ou `TCn` est recopiée de la passe transverse [retrodoc-review-cross-system.md](retrodoc-review-cross-system.md). Ces textes ont été écrits par des agents `general-purpose` en opus, en lecture seule. Le classement en « feature » ou « code » vient d'un autre agent opus, qui a rangé les entrées d'après leur texte ; sa raison est recopiée sur la ligne « Classement » de chaque entrée. Le coordinateur a assemblé ce rapport par script et écrit les parties 1, 5, 6 et 7. Aucun build ni test n'a été lancé pour ce rapport.
- Lecture : une entrée garde l'identifiant de son audit, préfixé par son système : `S15-X1` est l'entrée X1 de l'audit des sprites. Dans le texte d'une entrée, un renvoi sans préfixe (`D11`, `P1`, `X2`) vise l'audit de ce système, sauf mention d'un autre audit. `X` : doublon constaté à la lecture des deux emplacements. `C` : candidat, ressemblance non établie. `T` et `TC` : mêmes sens, pour les doublons entre systèmes.
- Doublon de feature ou doublon de code : un doublon de feature est fait de deux features, classes, services ou processus qui répondent au même besoin. Un doublon de code est le même code écrit plusieurs fois (fonction recopiée, constante ou état défini deux fois, bloc de logique dupliqué). Le classement range, il ne change aucun fait ; les cas limites sont en partie 6.
- Portée : rien n'est corrigé par ce chantier. La ligne « Piste » d'une entrée propose lequel garder ou quoi partager ; la décision reste à l'auteur.

## 1. Synthèse

| Système | Features constatés | Features candidats | Code constatés | Code candidats | Non classés | Audit |
|---|---|---|---|---|---|---|
| S01 — Application et boucle de jeu | 0 | 0 | 5 | 1 | 0 | [retrodoc-review-application-and-game-loop.md](retrodoc-review-application-and-game-loop.md) |
| S02 — Monde, scène, entités et composants | 0 | 2 | 7 | 1 | 0 | [retrodoc-review-world-and-entities.md](retrodoc-review-world-and-entities.md) |
| S03 — Caméras et vues | 1 | 1 | 6 | 2 | 0 | [retrodoc-review-cameras-and-views.md](retrodoc-review-cameras-and-views.md) |
| S04 — Entrées | 2 | 1 | 3 | 2 | 0 | [retrodoc-review-input.md](retrodoc-review-input.md) |
| S05 — Physique et collision | 0 | 2 | 5 | 0 | 0 | [retrodoc-review-physics-and-collision.md](retrodoc-review-physics-and-collision.md) |
| S06 — Déplacement du personnage | 1 | 0 | 0 | 1 | 0 | [retrodoc-review-character-motion.md](retrodoc-review-character-motion.md) |
| S07 — Scripts et coroutines | 1 | 1 | 2 | 1 | 0 | [retrodoc-review-scripting-and-coroutines.md](retrodoc-review-scripting-and-coroutines.md) |
| S08 — Sauvegardes de partie | 0 | 0 | 3 | 0 | 0 | [retrodoc-review-save-games-guide.md](retrodoc-review-save-games-guide.md) |
| S09 — Assets : catalogue, chargement, sérialisation | 2 | 1 | 3 | 0 | 0 | [retrodoc-review-assets.md](retrodoc-review-assets.md) |
| S10 — Pipeline de rendu 3D | 1 | 0 | 6 | 1 | 0 | [retrodoc-review-render-pipeline.md](retrodoc-review-render-pipeline.md) |
| S11 — Environnement, ciel et lens flare | 3 | 0 | 4 | 1 | 0 | [retrodoc-review-environment-and-sky.md](retrodoc-review-environment-and-sky.md) |
| S12 — Matériaux et shaders | 3 | 1 | 4 | 1 | 0 | [retrodoc-review-materials-and-shaders.md](retrodoc-review-materials-and-shaders.md) |
| S13 — Modèles 3D statiques et skinnés | 1 | 2 | 5 | 0 | 0 | [retrodoc-review-models.md](retrodoc-review-models.md) |
| S14 — Animation squelettique | 1 | 2 | 5 | 0 | 0 | [retrodoc-review-skeletal-animation.md](retrodoc-review-skeletal-animation.md) |
| S15 — Sprites | 1 | 1 | 6 | 0 | 0 | [retrodoc-review-sprites.md](retrodoc-review-sprites.md) |
| S16 — Animation 2D | 0 | 0 | 5 | 1 | 0 | [retrodoc-review-animation2d.md](retrodoc-review-animation2d.md) |
| S17 — Cartes de tuiles | 0 | 1 | 6 | 1 | 0 | [retrodoc-review-tilemaps.md](retrodoc-review-tilemaps.md) |
| S18 — Couches de fond 2D et effets d'écran | 0 | 0 | 6 | 2 | 0 | [retrodoc-review-backdrop-layers-and-screen-effects.md](retrodoc-review-backdrop-layers-and-screen-effects.md) |
| S19 — Particules | 0 | 1 | 5 | 0 | 0 | [retrodoc-review-particles.md](retrodoc-review-particles.md) |
| S20 — Audio | 0 | 1 | 6 | 0 | 0 | [retrodoc-review-audio.md](retrodoc-review-audio.md) |
| S21 — Vidéo MDEC | 0 | 0 | 1 | 1 | 0 | [retrodoc-review-video-guide.md](retrodoc-review-video-guide.md) |
| S22 — Cutscenes | 0 | 2 | 4 | 0 | 0 | [retrodoc-review-cutscenes.md](retrodoc-review-cutscenes.md) |
| S23 — Dialogue et polices bitmap | 0 | 1 | 1 | 0 | 0 | [retrodoc-review-dialogue-and-fonts.md](retrodoc-review-dialogue-and-fonts.md) |
| S24 — Écrans d'UI | 1 | 2 | 5 | 1 | 0 | [retrodoc-review-ui-screens.md](retrodoc-review-ui-screens.md) |
| S25 — IA : navigation et steering | 4 | 0 | 2 | 4 | 0 | [retrodoc-review-ai-navigation.md](retrodoc-review-ai-navigation.md) |
| S26 — IA : décision et apprentissage | 1 | 0 | 1 | 1 | 0 | [retrodoc-review-ai-decision.md](retrodoc-review-ai-decision.md) |
| S27 — Utilitaires du socle | 1 | 1 | 6 | 2 | 0 | [retrodoc-review-core-utilities.md](retrodoc-review-core-utilities.md) |
| S28 — Shell de l'éditeur | 1 | 2 | 4 | 0 | 1 | [retrodoc-review-editor-shell.md](retrodoc-review-editor-shell.md) |
| S29 — Édition du monde | 0 | 0 | 8 | 2 | 0 | [retrodoc-review-world-editing.md](retrodoc-review-world-editing.md) |
| S30 — Play dans l'éditeur | 0 | 1 | 1 | 0 | 0 | [retrodoc-review-play-in-editor-guide.md](retrodoc-review-play-in-editor-guide.md) |
| S31 — Content Browser | 1 | 0 | 3 | 1 | 0 | [retrodoc-review-content-browser.md](retrodoc-review-content-browser.md) |
| S32 — Pilotage à distance et automation | 0 | 0 | 4 | 2 | 0 | [retrodoc-review-remote-control-and-automation.md](retrodoc-review-remote-control-and-automation.md) |
| S33 — Démos et projets d'exemple | 0 | 2 | 3 | 1 | 1 | [retrodoc-review-demos-and-samples.md](retrodoc-review-demos-and-samples.md) |
| S34 — Outillage du dépôt | 0 | 1 | 4 | 0 | 0 | [retrodoc-review-repo-tooling.md](retrodoc-review-repo-tooling.md) |
| Entre systèmes (passe transverse) | 1 | 0 | 18 | 3 | 0 | [retrodoc-review-cross-system.md](retrodoc-review-cross-system.md) |
| Total | 27 | 29 | 157 | 33 | 2 | |

Les 34 audits portent 165 doublons constatés et 61 candidats ; la passe transverse ajoute 19 doublons constatés entre systèmes et 3 candidats, et relève 25 recoupements entre audits (partie 5).

## 2. Doublons de features

### 2.1 Constatés

#### S03 — Caméras et vues

Audit : [retrodoc-review-cameras-and-views.md](retrodoc-review-cameras-and-views.md), partie 3.1.

##### S03-X3 — Deux présentateurs qui copient la cible d'une vue dans le back buffer
- Fichiers et symboles : `BackBufferPresenter` et `VirtualResolutionPresenter` (deux `IViewPresenter`).
- Preuve : `BackBufferPresenter.cs:39-49` et `VirtualResolutionPresenter.cs:127-129` : `SpriteBatch.Begin(... BlendState.Opaque ...)`, `Draw(texture, rect, Color.White)`, `End()`.
- Ce qu'ils font en commun : dessiner la cible de la vue dans un rectangle du back buffer.
- Qui appelle : test seul pour le premier ; `RenderPipeline.cs:686, 736, 751` et le runtime de résolution virtuelle pour le second.
- Systèmes qui en dépendent : S03, S01.
- Piste : ADR-0087 a remplacé le premier par le second sans le supprimer. `TexturePresenter` n'est pas un doublon (il ne dessine rien).
- Classement : feature (deux présentateurs IViewPresenter pour le même besoin)

#### S04 — Entrées

Audit : [retrodoc-review-input.md](retrodoc-review-input.md), partie 3.1.

##### S04-X2 — Deux sources d'entrée de fenêtre
- Fichiers et symboles : A = `MonoGameWindowInputSource` ; B = `Win32WindowInputSource`.
- Preuve : les deux implémentent `IWindowInputSource, IRawInputSource, IKeyboardStateProvider, IMouseStateProvider` (`MonoGameWindowInputSource.cs:12`, `Win32WindowInputSource.cs:8`) et rendent un `WindowInputSnapshot(keyboardState, mouseState)` (`MonoGameWindowInputSource.cs:47`, `Win32WindowInputSource.cs:82`).
- Ce qu'ils font en commun : lire le clavier et la souris de la fenêtre pour un frame. A passe par MonoGame et ses événements, avec le texte et les fichiers déposés ; B passe par `user32` et un hook de molette.
- Qui appelle A : `CasaEngineGame.cs:507`, `GameEditor.cs:426`, `ViewRenderHost.cs:31`, `WorldSpaceUIDemo.cs`. Qui appelle B : personne (`rg` sur tout le dépôt).
- Systèmes qui en dépendent : le jeu, l'éditeur, l'UI hébergée.
- Piste : B semble être un reste (D9). Il est encore cité comme exemple dans `editor-input-routing-architecture.md:115`.
- Classement : feature (deux sources d'entrée de fenêtre parallèles)

##### S04-X3 — Deux systèmes de mapping de boutons
- Fichiers et symboles :
  - A = `InputConfigurations`, `ButtonConfiguration`, `ButtonMapper`, `CommandButton` ;
  - B = `ButtonsMapping`, `InputMapping`, `InputMappingManager`, `KeyButton`.
- Preuve : `ButtonMapper` porte `Name`, `Buttons`, `Key`, `AltKey` (`ButtonMapper.cs:7-9`) ; `InputMapping` porte `Name` (par `ObjectBase`), `KeyButton` et `AlternativeKeyButton` (`InputMapping.cs:16-17`).
- Ce qu'ils font en commun : associer un nom d'action à une touche, à une touche ou un bouton de secours.
- Qui appelle A : personne hors de ces fichiers (D7). Qui appelle B : `DemoInput.Load`, `ScriptSign`, `CutsceneInputWatch`, `UINavigationInput`, `CasaEngineGame.LoadUIInputMapping` (ligne 591), et la sauvegarde de l'éditeur (`EditorAssetJsonSerializer.cs:142-192`).
- Systèmes qui en dépendent : B, le jeu, l'UI (ADR-0080) et les cutscenes.
- Piste : A est un reste sans effet ; à supprimer sur décision de l'auteur.
- Classement : feature (deux systèmes de mapping de boutons)

#### S06 — Déplacement du personnage

Audit : [retrodoc-review-character-motion.md](retrodoc-review-character-motion.md), partie 3.1.

##### S06-X1 — Deux implémentations du « déplacement vers un point »
- Fichiers et symboles : A = `CharacterMotionSystem.CharacterMoveToRequest` ; B = `CharacterControllerMoveToDriverComponent`.
- Preuve : `CharacterMotionSystem.cs:557-675` contre `CharacterControllerMoveToDriverComponent.cs:58-185`. Les deux :
  - mémorisent et rendent `_previousControlMode` / `_hasPreviousControlMode` ;
  - cumulent `_elapsedSeconds` contre `TimeoutSeconds` ;
  - comparent la distance au carré à `Math.Max(StoppingDistance, CompletionEpsilon)`, avec la même constante `CompletionEpsilon = 0.0001f` ;
  - normalisent l'intention au-delà de 1 ;
  - émettent `CharacterMotionAuthority.Cutscene` ;
  - appellent `Stop()` puis `SetControlMode` à la fin.
- Divergence : A prend les axes du contrôleur (`GetMotionAxes`, ligne 618), B les fige à X/Z (D2). A sait suivre une entité, utiliser `ArrivalRadius` et sauter sur le maillage ; B ne le sait pas.
- Qui appelle A : `CharacterMotionSystem.MoveTo` (lignes 85-131), par l'interface `ICharacterMotionService` (les cutscenes passent `CharacterControlMode.Cutscene`, `CutsceneActionCoroutineFactory.cs:1278`). Qui appelle B : `CharacterMotionSystem.UpdateLegacyMoveToDrivers` (lignes 337-346) seulement. Aucun autre utilisateur hors tests (`rg`).
- Systèmes qui en dépendent : S06, S22 (cutscenes).
- Piste : B est nommé « legacy » par le système (`_legacyMoveToDrivers`, ligne 22) et caché à l'éditeur (`[Browsable(false)]`, ligne 8). C'est un reste candidat au retrait, à confirmer par l'auteur.
- Classement : feature (deux implémentations du déplacement vers un point)

#### S07 — Scripts et coroutines

Audit : [retrodoc-review-scripting-and-coroutines.md](retrodoc-review-scripting-and-coroutines.md), partie 3.1.

##### S07-X3 — La DLL de RPGDemo est copiée deux fois vers le même fichier canonique
- Fichiers et symboles : A = `EditorScriptReloadCoordinator.RefreshCanonicalGameplayDll` ; B = la cible `PostBuild` de `Projects/CasaEngine.RPGDemo/CasaEngine.RPGDemo.csproj`.
- Preuve :
  - A : `File.Copy(builtAssemblyPath, canonicalPath, overwrite: true);` puis la copie du PDB (`EditorScriptReloadCoordinator.cs:158-164`), avec `canonicalPath = ProjectPath + GameplayDllName` = `Projects/RPGDemo/CasaEngine.RPGDemo.dll` (`RPGDemo.json:9`) ;
  - B : `copy /y $(OutDir)CasaEngine.RPGDemo.dll $(ProjectDir)..\RPGDemo\CasaEngine.RPGDemo.dll` plus le PDB (`CasaEngine.RPGDemo.csproj:18-20`).
- Ce qu'ils font en commun : poser la DLL et le PDB fraîchement construits à côté du fichier de projet.
- Qui appelle A : `TryRebuildAndReload` et `TryBuildCanonicalDll`. Qui appelle B : MSBuild, à chaque build de RPGDemo, y compris celui que lance `EditorScriptBuildService` (`$(OutDir)` est alors le dossier horodaté).
- Systèmes qui en dépendent : l'éditeur (Play, Build Scripts) et le runtime autonome de RPGDemo.
- Piste : la cible `PostBuild` précède sans doute le mécanisme de l'éditeur. Elle reste utile pour un build hors éditeur.
- Classement : feature (deux processus copient la même DLL)

#### S09 — Assets : catalogue, chargement, sérialisation

Audit : [retrodoc-review-assets.md](retrodoc-review-assets.md), partie 3.1.

##### S09-X2 — Deux lecteurs d'une entrée du catalogue, dont l'un n'a pas d'appelant direct
- Fichiers et symboles : A = `AssetCatalog.ReadAssetInfo` (System.Text.Json) ; B = `AssetInfo.Load(JObject)` (Newtonsoft).
- Preuve : `AssetCatalog.cs:119-167` et `AssetInfo.cs:67-88`. Les deux lisent `id`, `name`, `file_name` et `asset_type`, et déduisent un nom ou un type manquant.
- Ce qu'ils font en commun : lire une entrée `asset_infos`. La règle « nom absent → nom du fichier sans extension ; type absent → extension » est écrite trois fois de plus : `AssetCatalog.NormalizeAssetInfo` (242-252), `EditorAssetImportService.EnsureAssetInfo` (1124-1128) et `EditorJsonSaveHelper.SaveAssetInfo` (22-24).
- Qui appelle A : `AssetCatalog.Load`, depuis `ProjectSettingsHelper.cs:69`. Qui appelle B : Serena ne trouve que des appels par l'interface `ISerializable` (`ElementFactory.Load<T>`, `AssetLoader<T>.LoadAsset`), et aucun `AssetLoader<AssetInfo>` n'est enregistré (`AssetLoaderRegistry.cs`).
- Systèmes qui en dépendent : S09.
- Piste : B semble être un reste d'avant le commit `78f875bfe` (« Stream-parse the asset catalog »), à confirmer.
- Classement : feature (deux lecteurs parallèles ; règle de nom recopiée aussi)

##### S09-X3 — Deux loaders de son, dont l'un est obsolète et sans appelant
- Fichiers et symboles : A = `SoundEffectLoader` (`[Obsolete]`) ; B = `AudioClipLoader`.
- Preuve : `SoundEffectLoader.cs:23` (« Use AudioClipLoader, which produces a backend neutral PcmAudioClip (ADR-0055). »). Les deux ont le même `IsSoundFile` en boucle `foreach` (`SoundEffectLoader.cs:110-123`, `AudioClipLoader.cs:42-55`).
- Ce qu'ils font en commun : charger un `.wav` comme `IAudioClip`.
- Qui appelle A : seulement `CasaEngine.Tests/Audio/SoundEffectLoaderTests.cs` (`rg`). Qui appelle B : le registre (`AssetLoaderRegistry.cs:35`).
- Systèmes qui en dépendent : S20 (audio).
- Piste : supprimer A et son test, sur décision de l'auteur.
- Classement : feature (deux loaders de son, l'un obsolète)

#### S10 — Pipeline de rendu 3D

Audit : [retrodoc-review-render-pipeline.md](retrodoc-review-render-pipeline.md), partie 3.1.

##### S10-X5 — Deux tris des transparents, avec deux mesures de distance
- Fichiers et symboles : A = `SortKeyGenerator.Generate` (bits de distance, `SortKeyGenerator.cs:53-63`) lu par `TransparentPass.Execute` ; B = `ViewTransparentQueue.Draw` et `CompareOrder` (`ViewTransparentQueue.cs:66, 127-151`).
- Preuve : A trie par `0xFFF - distBits` sur la distance euclidienne de l'origine (`StaticMeshRendererComponent.cs:360`) ; B trie par la profondeur de vue du centre de dessin (`GetViewDepth`, ligne 124-125), puis par ordre de soumission.
- Ce qu'ils font en commun : l'ordre de l'arrière vers l'avant des éléments transparents.
- Qui appelle : A quand le renderer est vidé sans file (`ForwardRenderPipeline.cs:113-121`, `deferTransparency` faux) ; B depuis `DefaultViewPipeline.cs:160`, pour les maillages statiques et skinnés ensemble.
- Systèmes qui en dépendent : S10, S13.
- Piste : les deux ordres peuvent différer pour la même scène (D12).
- Classement : feature (deux tris des transparents, deux mesures)

#### S11 — Environnement, ciel et lens flare

Audit : [retrodoc-review-environment-and-sky.md](retrodoc-review-environment-and-sky.md), partie 3.1.

##### S11-X1 — Deux ciels procéduraux en dégradé, avec deux types de réglages et deux formules
- Fichiers et symboles : A = `SkySettings` + `ProceduralSkyCubeFactory.CreateReflectionCube` / `EvaluateColorVector` (`ProceduralSkyCubeFactory.cs:11-87`) ; B = `ProceduralSkySettings` + `ProceduralSkyEnvironmentGenerator.BuildCubemap` / `EvaluateColor` (`ProceduralSkyEnvironmentGenerator.cs:40-99`).
- Preuve :
  - A : `Vector3.Lerp(horizon, sky, MathHelper.SmoothStep(0.0f, 1.0f, t))` avec `t = Pow(y, 0.55f)`, plus une lueur d'horizon et un soleil ; cube `SurfaceFormat.Color`, directions aux coins des texels (`u = x / (float)(cubeSize - 1)`, ligne 27) ;
  - B : `Vector3.Lerp(settings.HorizonColor.ToVector3(), settings.ZenithColor.ToVector3(), skyFactor)` avec `skyFactor = Pow(y, SkyExponent)` ; cube `Vector4`, directions aux centres des texels (`(2.0f * (x + 0.5f) / size) - 1.0f`, ligne 53).
- Ce qu'ils font en commun : un cube de ciel zénith, horizon et sol, calculé sur le processeur. Les deux ont leur propre table de faces (`GetDirection`, lignes 89-106, contre `PanoramaEnvironmentGenerator.GetDirectionForFace`), identiques au signe près.
- Qui appelle : A par `MaterialDemo.cs:115` et par `SkyBackgroundViewPipeline.EvaluateGradientColor` (ligne 167) ; B par `EnvironmentResolver.Resolve` (ligne 43) pour `EnvironmentType.Procedural`, donc par les mondes sérialisés.
- Systèmes qui en dépendent : S11, S10 (cubes d'environnement et IBL), démos.
- Piste : A ne sert qu'à `MaterialDemo` et à `SkyBackgroundViewPipeline` (X2) ; B est le chemin des mondes. Couleurs par défaut différentes (`SkySettings.cs:13-19` contre `ProceduralSkySettings.cs:8-12`).
- Classement : feature (deux ciels procéduraux, deux réglages, deux formules)

##### S11-X2 — Deux façons de dessiner un fond de ciel avant la scène
- Fichiers et symboles : A = `SkyBackgroundViewPipeline` (dégradé en écran par `SpriteBatch` et soleil en sprite, `SkyBackgroundViewPipeline.cs:88-152`) ; B = `SkyPass` + `SkyCubemapRenderer` (quadrilatère plein écran qui lit le cube du monde, `SkyPass.cs:17-30`, `SkyCubemapRenderer.cs:44-92`).
- Preuve : A dessine avant `_inner.RenderView(...)` (ligne 38) ; B est une passe du `ForwardRenderPipeline` dessinée avant l'opaque (`retrodoc-review-render-pipeline.md` §4 point 9).
- Ce qu'ils font en commun : remplir le fond de la vue par un ciel avant la géométrie.
- Qui appelle : A par `MaterialDemo.cs:388` seulement (hors tests) ; B par `StaticMeshRendererComponent.cs:133, 230` via `ForwardRenderPipeline.SetSkyRenderer`, pour tout monde dont le fond est `EnvironmentBackgroundMode.Environment` avec un cube.
- Systèmes qui en dépendent : S11, S03 (pipelines de vue), S10.
- Piste : A ignore l'environnement du monde (`WorldEnvironmentSettings`) et n'est pas sérialisable ; avec un monde qui a aussi un fond `Environment`, B redessinerait par-dessus A. Confirme le doublon candidat de la fiche.
- Classement : feature (deux chemins de rendu du fond de ciel)

##### S11-X5 — Environnement du monde et asset d'environnement : mêmes champs, deux lectures
- Fichiers et symboles : `WorldEnvironmentSettings` (champs lignes 15-74, `Load` lignes 103-188) et `EnvironmentAsset` (`EnvironmentAsset.cs:8-42`) + `EnvironmentAssetJsonSerializer.Load` (lignes 28-48).
- Preuve : mêmes clés `procedural_sky`, `physical_atmosphere`, `panorama_asset_id`, `panorama_cubemap_size`, `background_cubemap_asset_id`, `specular_cubemap_asset_id`, `ambient_color`, `ambient_intensity`, `specular_intensity` ; mêmes accesseurs `EnvironmentLightingSanitizer.NormalizeAmbientColor` / `NormalizeIntensity` ; même couleur par défaut `new Vector3(0.05f, 0.05f, 0.05f)`. Les deux lectures diffèrent : `TryGetValue(..., OrdinalIgnoreCase, ...)` d'un côté, `node["..."]` sensible à la casse de l'autre ; type par défaut `None` contre `Cubemap`.
- Ce qu'ils font en commun : décrire un environnement (ciel, cubes, ambiance).
- Qui appelle : `World.Load` (ligne 1480) et `EnvironmentAssetLoader.LoadAsset` (ligne 18) ; `EnvironmentResolver.Resolve` fusionne les deux (lignes 28-89).
- Systèmes qui en dépendent : S11, S01 (monde), éditeur (inspecteur du monde).
- Piste : la fusion de `ResolveAmbientColor` (lignes 172-188, teinte = couleur du monde / 0,05) dépend de cette double source ; à documenter tel quel.
- Classement : feature (deux modèles de données d'environnement parallèles)

#### S12 — Matériaux et shaders

Audit : [retrodoc-review-materials-and-shaders.md](retrodoc-review-materials-and-shaders.md), partie 3.1.

##### S12-X2 — Deux formats et deux sérialisations de matériau
- Fichiers : `MaterialBase.cs`, `LitDiffuseMaterial.cs`, `UnlitTextureMaterial.cs` (`.Load`, champ `type`) et `EditorAssetJsonSerializer.cs:1103-1170` ; `MaterialAsset.cs` et `MaterialAssetJsonSerializer.cs` (champ `definition_id`)
- Symboles : `MaterialBase.Load`, `SaveMaterialBase` ; `MaterialAssetJsonSerializer.Load` ; tables d'états de `MaterialBase` recopiées par `MaterialAsset.Allowed*`
- Preuve : voir D7 ; les deux jeux de noms d'états (blend, depth, raster, sampler) sont deux dictionnaires indépendants.
- Dépendants : S12, S8 (assets), éditeur.
- Piste : retirer l'ancien chemin après confirmation qu'aucun fichier ne l'utilise ; une table d'états unique.
- Classement : feature (deux formats et deux sérialisations de matériau)

##### S12-X3 — Deux suivis de dépendances et deux surveillances de shaders
- Fichiers : `CasaEngine.Shaders/ShaderDependencyIndex.cs` ; `ProjectEffectCache.cs` ; `CasaEngine.Editor/Runtime/EditorShaderSourceHotReloadService.cs` ; `EditorProjectEffectService.cs`
- Symboles : `ShaderDependencyIndex` (regex sur `#include`), `ProjectEffectCache` (lignes « Dependency: » de mgfxc)
- Preuve : deux méthodes de calcul des inclusions, deux `FileSystemWatcher`, deux politiques de thread (D12). ADR-0297 garde les shaders intégrés hors de son périmètre (ligne 38).
- Dépendants : rechargement à chaud de l'éditeur.
- Piste : un seul suivi des dépendances, celui de mgfxc étant le plus exact.
- Classement : feature (deux suivis de dépendances, deux surveillances de shaders)

##### S12-X7 — Deux registres pour les mêmes wrappers de shaders intégrés
- Fichiers : `StaticMeshRendererComponent.cs:156-159`, `:167-170` ; `EffectiveShaderResolver.cs` ; `BuiltInShaderCatalog.cs:9-12`
- Symboles : `ShaderManager.RegisterShader`, `RenderShaderSelector.RegisterShader`
- Preuve : les quatre wrappers sont enregistrés deux fois ; les noms de contenu sont des constantes dupliquées entre `EffectiveShaderResolver` et `BuiltInShaderCatalog`.
- Dépendants : S10, S13.
- Piste : un seul registre.

Déjà consignés, non réécrits : X2 et C1 de `retrodoc-review-sprites.md` (shaders de sprites) ; X4 de `retrodoc-review-render-pipeline.md` (quatre `Set…Effect`) ; X1 de `retrodoc-review-application-and-game-loop.md` (parcours de rechargement) ; X des loaders de `retrodoc-review-assets.md`, dont `MaterialAssetLoader`.
- Classement : feature (deux registres pour les mêmes wrappers)

#### S13 — Modèles 3D statiques et skinnés

Audit : [retrodoc-review-models.md](retrodoc-review-models.md), partie 3.1.

##### S13-X3 — Le dessin d'un modèle skinné écrit deux fois, avec deux tris des transparents
- Fichiers et symboles : A = `RiggedModel.Draw` et `DrawImmediateMesh` (`RiggedModel.cs:463-626`) ; B = `SkinnedMeshRendererComponent.Flush`, `DrawRiggedModel`, `DrawRiggedMesh` (277-379, 685-957).
- Preuve : les deux sauvent `BlendState`, `DepthStencilState`, `RasterizerState`, `SamplerStates[0]` et `[1]` (A 513-517, B 312-316), résolvent `SkinnedMaterialCoverage.Resolve`, mettent de côté les maillages `IsBlend` avec leur profondeur, trient, puis choisissent `CullNone` / `PointClamp` par maillage.
- Divergence : A trie par `clip.Z / clip.W` décroissant (`CompareImmediateTransparentMeshes`, 620-624) ; B trie par profondeur de vue croissante (`CompareTransparentMeshes`, 1054-1058, et `ViewTransparentQueue.GetViewDepth`, 701).
- Qui appelle A : seulement des tests (D11). Qui appelle B : `SkinnedMeshComponent.Draw` par `AddMesh`, puis le pipeline de vue.
- Systèmes qui en dépendent : S13, S10.
- Piste : A sert de référence de test ; sa suppression ou son alignement est à trancher par l'auteur.
- Classement : feature (deux chemins de dessin du modèle skinné)

#### S14 — Animation squelettique

Audit : [retrodoc-review-skeletal-animation.md](retrodoc-review-skeletal-animation.md), partie 3.1.

##### S14-X5 — `LinearBlendAnimationNode` à N entrées refait un espace de mélange 1D
- Fichiers et symboles : A = `LinearBlendAnimationNode.Evaluate` (cas `Inputs.Count > 2`) ; B = `BlendSpace1DNode.Evaluate`.
- Preuve : `LinearBlendAnimationNode.cs:83-94` (paramètre borné, voisins `lowerIndex`/`upperIndex`, `Blend(..., clampedParameter - lowerIndex, ...)`) ; `BlendSpace1DNode.cs:92-112` (même recherche de voisins et même mélange, sur des positions quelconques).
- Ce qu'ils font en commun : A est B avec des positions 0, 1, …, N-1.
- Qui appelle A : `AnimationClipPreviewPanel` (deux entrées, ligne 777), `AnimationBlendDemo` (`_linearBlendTree`, ligne 333). Qui appelle B : `AnimationBlendDemo` (lignes 285, 339, 358, 364).
- Systèmes qui en dépendent : S14, les démos, l'éditeur.
- Piste : garder A pour deux entrées, B pour N.
- Classement : feature (deux nœuds pour le même mélange 1D)

#### S15 — Sprites

Audit : [retrodoc-review-sprites.md](retrodoc-review-sprites.md), partie 3.1.

##### S15-X4 — Deux renderers de sprites avec les mêmes drapeaux de debug
- Fichiers et symboles : A = `SpriteRendererComponent` (file 3D triée), B = `Renderer2DComponent` (file `SpriteBatch`).
- Preuve : `SpriteRendererComponent.cs:118-122` et `Renderer2DComponent.cs:50-54` déclarent tous deux `IsDrawSpriteOriginEnabled`, `IsDrawSpriteBorderEnabled`, `IsDrawSpriteSheetEnabled`, `IsDrawCollisionsEnabled` et `SpriteSheetTransparency = 124`. Les deux ont une file `DrawSprite(Sprite, …)` avec un pool de structs.
- Ce qu'ils font en commun : mettre en file un sprite et ses overlays de debug.
- Qui appelle A : `StaticSpriteComponent`, `AnimatedSpriteComponent`, `TileMapComponent`, les couches de fond, `ScreenEffectComponent`, l'éditeur. Qui appelle B : aucun appelant externe de `DrawSprite` (Serena, `rg`) ; ses textes et ses lignes servent aux démos et à `NavigationDebugDraw2D`.
- Systèmes qui en dépendent : S15, le debug de navigation (IA), les démos.
- Piste : la partie sprite de B semble être un reste (D9).
- Classement : feature (deux renderers de sprites parallèles)

#### S24 — Écrans d'UI

Audit : [retrodoc-review-ui-screens.md](retrodoc-review-ui-screens.md), partie 3.1.

##### S24-X3 — `UIScreenEditorSession` et `UIScreenPreviewPanel` portent tous deux l'ouverture d'un écran
- Fichiers : `CasaEngine.EditorServices/ScreenEditor/Session/UIScreenEditorSession.cs` et `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs`.
- Preuve : la session n'a aucun appelant en production, seulement des tests (recherche `rg`). Le panneau refait la lecture, la résolution et le chargement (l.720-774).
- Systèmes qui en dépendent : éditeur d'écrans, `CasaEngine.Tests/ScreenEditor/`.
- Piste : le panneau pourrait s'appuyer sur la session, côté `EditorServices` selon la règle `editor-mgui`.
- Classement : feature (deux composants portent l'ouverture d'un écran)

#### S25 — IA : navigation et steering

Audit : [retrodoc-review-ai-navigation.md](retrodoc-review-ai-navigation.md), partie 3.1.

##### S25-X1 — Deux familles de comportements de steering
- Fichiers et symboles : A = `SteeringBehaviorRuntime` et ses quatorze sous-classes, agrégées par `SteeringAgentComponent` ; B = `SteeringsBehaviors/SteeringBehavior` et ses huit sous-classes (`Seek`, `Flee`, `Arrive`, `Pursuit`, `Evade`, `Interpose`, `WallAvoidance`, `Wander`), agrégées par `Steeringbehaviors` et `SumAlgorithms`, sur `MovingObject`.
- Preuve :
  - Seek : `Vector3.Normalize(toTarget) * kinematics.MaxSpeed; return desiredVelocity - kinematics.Velocity;` (`SeekSteeringBehaviorRuntime.cs:26-27`) contre `Vector3.Normalize(targetPosition - …) * owner.MaxSpeed; force = desiredVelocity - …Velocity` (`Seek.cs:25-26`) ;
  - Pursuit : même test `relativeHeading < -0.95f && Vector3.Dot(toEvader, …) > 0.0f` (`PursuitSteeringBehaviorRuntime.cs:27`, `Pursuit.cs:68`) ;
  - Flee : même constante `AlwaysFlee = -1.0f` (`FleeSteeringBehaviorRuntime.cs:7`, `Flee.cs:7`) ;
  - registre par nom et somme pondérée dans les deux agrégateurs (`SteeringAgentComponent.cs:167-232, 587-612` ; `SteeringBehaviors.cs:26-107`, `SumAlgorithms.cs:11-26`).
- Ce qu'ils font en commun : les mêmes comportements de Reynolds, la même somme pondérée.
- Divergence : A porte en plus OffsetPursuit, Alignment, Cohesion, Separation, FollowPath, ObstacleAvoidance, l'accumulation priorisée et l'index spatial ; B lit les murs par rayon physique (non implémenté) et filtre les axes.
- Qui appelle A : aucun code de production ne construit un des quatorze comportements (`rg -w` sur chaque nom de classe, tests compris : aucun résultat hors de son fichier). Seul un test enregistre un comportement, une classe de test `ConstantSteeringBehavior` (`CharacterControllerNavigationBridgeTests.cs:21, 239, 332`). Qui appelle B : personne (`rg`, CodeGraph).
- Systèmes qui en dépendent : S25 seul.
- Piste : B est mort et défectueux (D1, D2, D25) ; candidat au retrait, à confirmer par l'auteur.
- Classement : feature (deux familles de comportements de steering)

##### S25-X2 — Deux grilles de voisinage reconstruites à chaque update, sur les mêmes agents
- Fichiers et symboles : A = `UniformGridSteeringSpatialIndex` (cellules `Dictionary<long, List<SteeringNeighborSnapshot>>`, `QueryNeighbors`) ; B = `UniformGridSteeringNeighborhoodService` avec `SteeringNeighborhoodFrame2D` et `SteeringNeighborhoodCellGrid2D` (tableaux par champ, `GetNeighborhoodAggregate`).
- Preuve :
  - même `DefaultCellSize = 96.0f` (`UniformGridSteeringSpatialIndex.cs:10`, `UniformGridSteeringNeighborhoodService.cs:12`) ;
  - même extraction d'un participant, copiée : fournisseur précis, sinon `ResolveEntityMotion`, puis `TryGetCollisionRadius` (`UniformGridSteeringSpatialIndex.cs:183-208` contre `UniformGridSteeringNeighborhoodService.cs:128-164`) ;
  - même `CombineCellKey` en trois endroits (`UniformGridSteeringSpatialIndex.cs:409-412`, `SteeringNeighborhoodCellGrid2D.cs:109-112` avec `^` au lieu de `|`, équivalents ici) ;
  - le test de rayon `radius + CollisionRadius` est le même (`UniformGridSteeringSpatialIndex.cs:133`, `UniformGridSteeringNeighborhoodService.cs:263`) ;
  - B calcule en un passage la séparation, le cap moyen et le centre, que Separation, Alignment et Cohesion recalculent chacun sur les voisins de A.
- Ce qu'ils font en commun : le voisinage 2D des agents actifs, par cellules.
- Qui appelle A : `SteeringAgentComponent.EnsureNeighborCache` (ligne 306), appelé par `FindNeighborEntities`/`FindNeighborSnapshots`, donc par Alignment, Cohesion et Separation ; `World.cs:899`. Qui appelle B : `World.cs:900` (reconstruction) et les tests ; aucune requête de production (D13).
- Systèmes qui en dépendent : S25, `WorldSpatialServices` (S01 ou monde).
- Piste : garder une seule grille, à trancher par l'auteur.
- Classement : feature (deux grilles de voisinage parallèles)

##### S25-X3 — Deux piles de recherche de chemin, avec deux files de priorité
- Fichiers et symboles : A = `GridPathfinder2D` sur `NavigationGrid2D`, file `System.Collections.Generic.PriorityQueue<int, float>` ; B = `Graph<T,TK>` construit par `GraphBuilder.NavGraphFromMatrixFile` (une grille lue d'un fichier), recherché par `AStarSearch`/`DijkstraSearch` sur `CasaEngine.Core.Collections.IndexedPriorityQueue<double>`, planifié par `PathPlanner`/`PathManager`.
- Preuve : `var open = new PriorityQueue<int, float>();` (`GridPathfinder2D.cs:55`) ; `Queue = new IndexedPriorityQueue<double>(FCosts);` (`AStarSearch.cs:105`) ; grille à 8 voisins dans les deux (`GridPathfinder2D.cs:183-196`, `GraphBuilder.cs:80-110`).
- Ce qu'ils font en commun : A* sur une grille de coûts à 8 voisins.
- Qui appelle A : `NavigationGrid2D.TryFindPath` (ligne 153) ← `NavigationAgentComponent.RequestPath` (ligne 90) ← `CutsceneActionCoroutineFactory.TryStartNavigateTo` (ligne 1243), `CutsceneNavigateToDemo`, et les tests `GridPathfinder2DTests`. Qui appelle B : personne hors de `AI/Graphs` et `AI/Pathfinding` (`rg -F` sur chaque type ; CodeGraph : `PathPlanner` n'a pour appelant que `PathManager`).
- Systèmes qui en dépendent : S25, S22 (cutscenes) par A.
- Piste : B est mort et défectueux (D3 à D10, D29). `IndexedPriorityQueue` (hors périmètre) a un test (`CollectionBehaviorTests.cs`) mais aucun appelant de production en dehors de B.
- Classement : feature (deux piles de recherche de chemin)

##### S25-X5 — Un troisième pilote « aller vers un point » sur le contrôleur de personnage
- Fichiers et symboles : `CharacterControllerNavigationDriverComponent`, à côté de `CharacterMotionSystem.CharacterMoveToRequest` et de `CharacterControllerMoveToDriverComponent` (X1 de `retrodoc-review-character-motion.md`, qui ne cite pas ce troisième).
- Preuve : `private const float CompletionEpsilon = 0.0001f;` (ligne 10) ; `Math.Max(StoppingDistance, CompletionEpsilon)` (143) ; mémorisation et restitution de `_previousControlMode` (216-217, 234-237) ; `_controller.Stop()` à la fin (233) ; normalisation de l'intention au-delà de 1 (167-170). Mêmes éléments que ceux listés par X1 de l'audit de mouvement.
- Divergence : ce pilote suit une liste de points et accepte un point dépassé ; il émet `CharacterMotionAuthority.Navigation` ; il garde le plan X/Z figé (D18) et le défaut de mode (D17).
- Qui appelle : `CharacterMotionSystem.UpdateNavigationDrivers` (`CharacterMotionSystem.cs:348-357`) ; `NavigationAgentComponent.RequestPath` (`SetPath`, ligne 104) ; `NavigationAgentComponent.Cancel` ; tests `CharacterControllerNavigationBridgeTests`.
- Systèmes qui en dépendent : S25, S06, S22.
- Piste : un seul pilote de suivi de points, à trancher par l'auteur.
- Classement : feature (troisième pilote aller vers un point)

#### S26 — IA : décision et apprentissage

Audit : [retrodoc-review-ai-decision.md](retrodoc-review-ai-decision.md), partie 3.1.

##### S26-X1 — Deux répartiteurs de messages temporisés : `WorldMessageBus` et `MessageManagerHandler`
- Fichiers et symboles : A = `WorldMessageBus` (`IWorldMessageBus`), B = `MessageManagerHandler` (`IMessageManager`).
- Preuve : A, `SendMessage(Guid senderId, Guid receiverId, double delayTime, int type, object extraInfo)` (`WorldMessageBus.cs:77`) ; B, la même signature (`MessageManagerHandler.cs:57`). Les deux livrent immédiatement sans délai et mettent en file sinon.
- Ce qu'ils font en commun : livrer un `Message` à un destinataire désigné par `Guid`, tout de suite ou après un délai.
- Divergences : A est propre à chaque monde et sur temps de simulation ; il adresse un `IMessageable`. B est un singleton global sur `DateTime.Now.Ticks` ; il adresse un délégué par couple (type, destinataire), et il ne marche pas (D3).
- Qui appelle A : `World.cs:299` (création), `PathPlanner.cs:281` (envoi), les tests `EntityLeavesWorldDetachTests` et `FailedEntryRollbackTests`. Qui appelle B : personne (`rg` et Serena).
- Systèmes qui en dépendent : S26 ; le monde (S03 ou équivalent) pour A ; S25 (`PathPlanner`) pour A.
- Piste : ADR-0245 prévoit de retirer B ou de le marquer obsolète.
- Classement : feature (deux répartiteurs de messages temporisés)

#### S27 — Utilitaires du socle

Audit : [retrodoc-review-core-utilities.md](retrodoc-review-core-utilities.md), partie 3.1.

##### S27-X2 — Trois empaqueteurs de rectangles sur un même contrat, sans appelant de production
- Fichiers et symboles : `ArevaloRectanglePacker.TryPack` (`ArevaloRectanglePacker.cs:117`), `CygonRectanglePacker.TryPack` (`CygonRectanglePacker.cs:85`), `SimpleRectanglePacker.TryPack` (`SimpleRectanglePacker.cs:43`). Les trois redéfinissent `public abstract bool TryPack(` (`RectanglePacker.cs:64`).
- Preuve : `public class ArevaloRectanglePacker : RectanglePacker` (65), `public class CygonRectanglePacker : RectanglePacker` (44), `public class SimpleRectanglePacker : RectanglePacker` (28). Les quatre fichiers portent l'en-tête « Nuclex Framework » (ligne 2). Simple est « Simplified packer for rectangles which don't vary greatly in size » (`SimpleRectanglePacker.cs:21`) ; Cygon place chaque rectangle « as low as possible » grâce à une silhouette (`CygonRectanglePacker.cs:30-38`).
- Ce qu'ils font en commun : placer des rectangles dans une zone fixe. Ce sont trois algorithmes d'une même bibliothèque, avec des compromis différents.
- Qui appelle chacun (`rg "ArevaloRectanglePacker|CygonRectanglePacker|SimpleRectanglePacker|Core\.Packing"`) : seulement `CasaEngine.Tests/Packing/*RectanglePackerTests.cs` (lignes 11 à 36 de chacun) et `RectanglePackerTestBase.cs`. Rien dans `CasaEngine/`, l'éditeur, `CasaEngine.EditorServices/` ni `Projects/`. `rg -i "shelf|skyline|maxrects|guillotine|binpack|AtlasPack|PackRect"` ne trouve pas d'autre empaqueteur dans le dépôt.
- Systèmes qui en dépendent : aucun en dehors des tests.
- Piste : soit en garder un seul pour un futur atlas, soit supprimer le dossier. C'est un choix de l'auteur (le dossier `Licences/` n'a pas été ouvert, voir « Limites de lecture »).
- Classement : feature (trois algorithmes d'empaquetage pour le même besoin)

#### S28 — Shell de l'éditeur

Audit : [retrodoc-review-editor-shell.md](retrodoc-review-editor-shell.md), partie 3.1.

##### S28-X4 — Deux journaux en mémoire : `LoggerEditor` et `EditorDiagnosticsBuffer`
- Fichiers et symboles : `Log/LoggerEditor.cs` (`LogEntry`, `LoggerEditor`), `Log/EditorDiagnosticsBuffer.cs` (`DiagnosticEntry`, `EditorDiagnosticsBuffer`).
- Preuve :
  - `LogEntry` : `Timestamp`, `Verbosity`, `Message` (`LoggerEditor.cs:12-16`) ;
  - `DiagnosticEntry(DateTime Timestamp, LogVerbosity Verbosity, string Message)` (`EditorDiagnosticsBuffer.cs:6`) ;
  - bornes de 10 000 et de 256 entrées ; le second a un verrou, le premier n'en a pas.
- Ce qu'ils ont en commun : garder les derniers messages horodatés par niveau. Le premier est alimenté par `Logs` et affiché par le panneau Logs. Le second est alimenté à part par `EditorDiagnosticsBuffer.Append`, lu par l'automation et `logs.read`. Un message envoyé à l'un n'apparaît pas dans l'autre : `LogDocumentsAbandonedByAutomatedExit` écrit dans les deux (`GameEditor.cs:3438-3440`).
- Appelants : `Logs.AddLogger(_loggerEditor)` (`GameEditor.cs:486`), `LogsPanel`, `AppendEditorLogDiagnostics` (11355-11372) ; une cinquantaine d'appels à `EditorDiagnosticsBuffer.Append` (`rg`).
- Systèmes qui en dépendent : S28, S32.
- Piste : un seul journal, avec une catégorie « diagnostic », éviterait les messages présents d'un seul côté et la borne de D5.
- Classement : feature (deux journaux en mémoire parallèles)

#### S31 — Content Browser

Audit : [retrodoc-review-content-browser.md](retrodoc-review-content-browser.md), partie 3.1.

##### S31-X1 — Deux jeux d'opérations de fichiers dans `FileOperationService`
- Fichiers et symboles : A = `FileOperationService.Delete`, `Rename`, `Move`, `Copy` (285-393) ; B = `TryDeleteOperation`, `TryRenameOperation`, `TryMoveOperation`, `TryCopyOperation` (64-219).
- Preuve : A supprime pour de bon (`Directory.Delete(item.FullPath, true);`, 295) et ne touche pas au catalogue ; B passe par la corbeille et met à jour le catalogue.
- Ce qu'ils font en commun : supprimer, renommer, déplacer, copier un fichier ou un dossier du projet.
- Qui appelle A : seulement `CasaEngine.Tests/ContentBrowser/FileOperationServiceTests.cs:37, 42, 49` (`rg` dans `CasaEngine.Editor` : aucun appel). Qui appelle B : `ContentBrowserPanel` (1064, 1081, 1893, 1956-1958, 2292).
- Systèmes qui en dépendent : S31, S09 (catalogue).
- Piste : A est une API publique qui contourne la corbeille et le catalogue ; les tests couvrent A, pas B en cycles répétés (D1).
- Classement : feature (deux jeux d'opérations de fichiers parallèles)

#### Entre systèmes

Audit : [retrodoc-review-cross-system.md](retrodoc-review-cross-system.md).

##### T15 — Découverte des types de composants refaite par l'éditeur à côté d'`ElementFactory`
- Fichiers et symboles : A = `CasaEngine/Framework/Assets/ElementFactory.cs` `BuildDerivedTypes`, `GetLoadableTypes`, `GetDerivedTypesFrom<T>` ; B = `CasaEngine.Editor/Runtime/EditorWorldOperations.cs` `CreateComponentTypeLookup`, `GetLoadableTypes`
- Systèmes et audits : A relève de S09 (`retrodoc-review-assets.md`), B de S29 (`retrodoc-review-world-editing.md`)
- Preuve : A `ElementFactory.cs:422-440`, `catch (ReflectionTypeLoadException exception) { return exception.Types.Where(type => type != null)!; }` ; B `EditorWorldOperations.cs:537-566`, `AppDomain.CurrentDomain.GetAssemblies().SelectMany(GetLoadableTypes)…`, même `catch` ; ce sont les deux seuls `catch (ReflectionTypeLoadException` du dépôt hors tests (`rg`)
- Ce qu'ils font en commun : lister les classes concrètes, non génériques, dérivées d'un type, en tolérant les assemblys à dépendances manquantes
- Différences : A parcourt `GetCandidateAssemblies()` et garde un cache que `InvalidateCaches` vide (`ElementFactory.cs:406-407`) ; B parcourt tout l'`AppDomain` et fige le résultat dans un `Lazy` (`EditorWorldOperations.cs:37`). `EntityDetailsPanel.BuildAddableComponentTypes` passe par A (`EntityDetailsPanel.cs:1526`). C'est la cause de la divergence que S29-X1 décrit : S29 compare A' (le panneau) et B, sans remonter à `ElementFactory`.
- Qui appelle A : `EntityDetailsPanel.cs:1526` (`GetDerivedTypesFrom<EntityComponent>`), et les résolutions de type d'`ElementFactory`. Qui appelle B : `EditorWorldOperations.ComponentTypes` (`:44`) (`rg`)
- Systèmes qui en dépendent : S09, S29, S32 (commandes `component.add`), S07 (rechargement des scripts)
- Piste : B sur `ElementFactory.GetDerivedTypesFrom<EntityComponent>()`, qui suit déjà l'invalidation ; prolonge S29-X1.
- Classement : feature (deux mécanismes de découverte des types de composants, un cache invalidable et un Lazy figé, qui rendent le même service)


### 2.2 Candidats

#### S02 — Monde, scène, entités et composants

Audit : [retrodoc-review-world-and-entities.md](retrodoc-review-world-and-entities.md), partie 3.2.

##### S02-C1 — `World.Solids` et `World.MovementObstacleProbe`
- Fichiers et symboles : `World.cs:118` (`MovementObstacleProbe`), `World.cs:138` (`Solids`), `SolidRegistry.Touches`.
- Preuve : ADR-0269:20 : « A controller in walk mesh mode asks the obstacle probe of the game first ..., then the registry ».
- Ce qu'ils font en commun : bloquer un personnage par d'autres corps.
- Qui appelle : le contrôleur de personnage (S06, non lu).
- Piste : l'ADR assume les deux couches (règle du jeu d'abord, registre ensuite). Probablement pas un doublon ; laissé à S06.
- Classement : feature (deux couches qui bloquent le personnage)

##### S02-C2 — `GameplayModeRunner` / `GameplayMode` et `World.GameplayProxy`
- Fichiers et symboles : `World.cs:185, 426-431, 864-880` (mode de jeu), `World.cs:140, 606-614, 958-961` (script du monde).
- Preuve : les deux sont créés au chargement du monde à partir d'un nom de classe du jeu (`GameplayModeAsset.CreateMode`, `GameplayModeAsset.cs:18` ; `CreateGameplayProxy`, `World.cs:630`) et mis à jour à chaque `Update` du monde (892 et 960).
- Ce qu'ils font en commun : porter la logique de partie d'un monde.
- Piste : rôles distincts possibles (objectifs contre script). À confirmer par l'auteur.
- Classement : feature (deux porteurs de la logique de partie)

#### S03 — Caméras et vues

Audit : [retrodoc-review-cameras-and-views.md](retrodoc-review-cameras-and-views.md), partie 3.2.

##### S03-C2 — Deux pools de render targets
- Fichiers et symboles : `RenderTargetPool` (`RenderTargetPool.cs:18-21`) et `CasaRenderTargetPool` (`CasaEngine/Framework/UI/Backend/MonoGame/CasaRenderTargetPool.cs:15, 20`).
- Preuve : `Dictionary<(int, int, SurfaceFormat, DepthFormat), Queue<RenderTarget2D>>` contre `Dictionary<CasaRenderTargetPoolKey, Stack<RenderTarget2D>>` (lignes vues par `rg`).
- Ce qu'ils font en commun : réutiliser des `RenderTarget2D` par taille.
- Qui appelle : `RenderTargetSurface`, `RenderPipeline` pour le premier ; `CasaMaskClipExecutor.cs:39, 85` pour le second.
- Systèmes qui en dépendent : S03, S10, S24.
- Piste : `CasaRenderTargetPool` n'est pas lu au-delà de ses déclarations.
- Classement : feature (deux pools de render targets, deux services)

#### S04 — Entrées

Audit : [retrodoc-review-input.md](retrodoc-review-input.md), partie 3.2.

##### S04-C2 — Managers de clavier et de souris du moteur contre les trackers de MGUI
- Fichiers et symboles : A = `KeyboardManager`, `MouseManager` ; B = `MGUI.Shared.Input.Mouse.MouseTracker` (et le `KeyboardTracker` cité par `UINavigationInput.cs:150`).
- Preuve : `MouseTracker` (`MGUI/MGUI.Shared/Input/Mouse/MouseTracker.cs:75`) expose aussi des lectures d'appui (`IsPressedInside`, ligne 191). Le contenu n'est pas relu : MGUI est un sous-module, lu seulement comme preuve d'usage.
- Ce qu'ils font en commun : suivre l'état courant et précédent des devices.
- Qui appelle A : `InputComponent`, `PlayerInput`, `CutsceneInputWatch`. Qui appelle B : l'UI MGUI et `UINavigationInput`.
- Systèmes qui en dépendent : S04, l'UI.
- Piste : la séparation runtime/UI peut justifier les deux ; à confirmer.
- Classement : feature (deux suivis d'état des devices, moteur et MGUI)

#### S05 — Physique et collision

Audit : [retrodoc-review-physics-and-collision.md](retrodoc-review-physics-and-collision.md), partie 3.2.

##### S05-C1 — Deux marches de triangle en triangle sur le même maillage
- Fichiers et symboles : A = `TriangleMeshCollisionField.Locate` / `Move` / `Slide` (`TriangleMeshCollisionField.Mover.cs:10-230`), B = `TriangleMeshLocator.TryWalk` (`TriangleMeshLocator.cs:81-152`).
- Preuve : les deux avancent d'un triangle à son voisin par l'arête de sortie.
  - A lit l'activation, les groupes et les masques (`CanEnter`, ligne 81) et glisse le long des murs.
  - B lit les verrous d'entrée et s'arrête au mur.
  - ADR-0282 vient de la fusion de deux lignes (« origin line » et « local line ») et garde les deux.
- Ce qu'ils font en commun : suivre un point sur un maillage de marche.
- Qui appelle A : `CharacterControllerComponent`, en mode glisse (S06, non relu). Qui appelle B : le même, en mode cap (doc de `TriangleMeshLocator.cs:37-42`).
- Systèmes qui en dépendent : S05, S06.
- Piste : les règles d'arrêt diffèrent par décision (ADR-0282). Doublon de besoin, à trancher par l'auteur.
- Classement : feature (deux marches sur maillage pour le même besoin)

##### S05-C2 — `PhysicsWorld` relaie `BepuPhysicsEngine` membre à membre
- Fichiers et symboles : `PhysicsWorld` (`PhysicsWorld.cs:27-164`), `BepuPhysicsEngine`.
- Preuve : chaque membre de `PhysicsWorld` appelle le membre de même nom de `_physicsEngine`. Seuls `AddStaticObject` (54-64, qui écrit `Mass = 0f`) et `Update` (27-32, qui enchaîne trois appels) ajoutent du code.
- Ce qu'ils font en commun : la surface de l'API physique.
- Qui appelle : `PhysicsWorld` passe par `IPhysicsWorld`, utilisé dans tout le moteur. `BepuPhysicsEngine` n'est appelé que par `PhysicsWorld` et les tests.
- Systèmes qui en dépendent : tous les utilisateurs de la physique.
- Piste : c'est la frontière de backend voulue par AGENTS.md §9.2 et `physics.md`. Écarté comme défaut, signalé pour la doc d'architecture.
- Classement : feature (deux classes à même surface ; façade voulue)

#### S07 — Scripts et coroutines

Audit : [retrodoc-review-scripting-and-coroutines.md](retrodoc-review-scripting-and-coroutines.md), partie 3.2.

##### S07-C1 — `EditorScriptBuildService` et `DotNetDynamicScriptController` (doublon candidat de la fiche)
- Fichiers et symboles : A = `EditorScriptBuildService.Build` (`dotnet build` hors processus) ; B = `DotNetDynamicScriptController.Evaluate` (Roslyn en mémoire) ; pour comparaison, C = `CasaEngine.Tests/Scripting/ScriptAssemblyCompiler` (Roslyn sur disque, tests seulement).
- Preuve : `EditorScriptBuildService.cs:38-41` (`dotnet build "<csproj>" -c Debug -o …`) ; `DotNetDynamicScriptController.cs:41-74` (`compilation.Emit(ms)`, `Assembly.Load(bytes)`) ; `ScriptAssemblyCompiler.cs:59-67` (`CSharpCompilation.Create`, `compilation.Emit(assemblyPath)`).
- Ce qu'ils font en commun : compiler du C# en assembly.
- Différence :
  - A construit un projet complet (références, paquets, cibles MSBuild) vers une DLL chargée par un contexte collectible ;
  - B compile un extrait dans un gabarit et le charge sans déchargement possible.
  - Ce ne sont ni le même besoin ni le même code.
- Qui appelle A : `EditorScriptReloadCoordinator.BuildForCanonicalDll` (ligne 132). Qui appelle B : personne (D6). C : les tests de chargement.
- Systèmes qui en dépendent : l'éditeur pour A ; aucun pour B.
- Piste : pas un doublon fonctionnel. La vraie question est le sort du code mort B (D6), à trancher par l'auteur.
- Classement : feature (deux compilateurs C# ; pas un doublon fonctionnel)

#### S09 — Assets : catalogue, chargement, sérialisation

Audit : [retrodoc-review-assets.md](retrodoc-review-assets.md), partie 3.2.

##### S09-C1 — Deux bibliothèques JSON pour le catalogue
- Fichiers et symboles : A = `AssetCatalog.ParseAssetInfos` (System.Text.Json, `Utf8JsonReader`) ; B = `EditorAssetCatalogService.Save` (Newtonsoft, `JObject`, `JsonTextWriter`).
- Preuve : `AssetCatalog.cs:1-2, 68-73` et `EditorAssetCatalogService.cs:2-3, 81-95`.
- Ce qu'ils font en commun : le même fichier `AssetInfos.json`, lu par A et écrit par B. Tous les autres assets sont lus avec Newtonsoft (`JsonHelper`, `AssetLoader<T>`).
- Qui appelle A : `ProjectSettingsHelper.cs:69`. Qui appelle B : `GameEditor.cs:3023` et `FileOperationService.cs:431`, entre autres (`rg`, 19 sites).
- Systèmes qui en dépendent : S09, S28, S31.
- Piste : complémentaires plutôt que doublons. Le commit `78f875bfe` a remplacé la lecture par un parseur en flux pour la vitesse. À trancher par l'auteur.
- Classement : feature (deux bibliothèques JSON ; lecture et écriture complémentaires)

#### S12 — Matériaux et shaders

Audit : [retrodoc-review-materials-and-shaders.md](retrodoc-review-materials-and-shaders.md), partie 3.2.

##### S12-C1 — `LegacySkyCube.fx` et `SkyCubemap.fx`
- Fichiers : `CasaEngine/Content/Shaders/LegacySkyCube.fx`, `SkyCubemap.fx`
- Preuve : deux ciels cubiques ; le premier n'est chargé par aucun code C# hors tests (`rg`), son commentaire parle d'un « race world » (lignes 30-31).
- Dépendants : S11 (environnement) si un contenu l'utilise encore.
- Piste : demander à l'auteur si un contenu en dépend, sinon le retirer du `Content.mgcb`.
- Classement : feature (deux shaders de ciel cube, l'un hérité)

#### S13 — Modèles 3D statiques et skinnés

Audit : [retrodoc-review-models.md](retrodoc-review-models.md), partie 3.2.

##### S13-C1 — Deux cycles de vie de texture : `RiggedMaterialImage` et les textures d'asset
- Fichiers et symboles : A = `RiggedMaterialImage` et `TrackedTexture` (`RiggedModelMaterial.cs:65-226`), qui décodent l'image (StbImageSharp), suivent la perte du device et rebranchent les emplacements de texture ; B = `Assets.Textures.Texture`, prise par handle dans `StaticModelMesh.LoadTexture` (`StaticModelMesh.cs:209-219`), et `Materials/Runtime/*` (S12).
- Preuve : `TrackedTexture.Restore` réaffecte `GraphicsDevice.Textures[slot]` « MonoGame caches texture references even when their native handles have changed » (204-218) ; `RiggedModel.OnDeviceReset` remappe les textures des maillages (176-222).
- Ce qu'ils font en commun : charger une image en `Texture2D` et la garder valide.
- Qui appelle A : `GltfRiggedMaterialReader.TryReadTexture` (351-372), `RiggedModel.OnDeviceReset`. Qui appelle B : les modèles statiques et les matériaux.
- Systèmes qui en dépendent : S13, S12, S09.
- Piste : je n'ai pas lu `Assets.Textures.Texture` ni `Materials/Runtime/` : à comparer pendant la revue S12.
- Classement : feature (deux cycles de vie de texture parallèles)

##### S13-C2 — Échantillonnage d'animation hérité dans `RiggedModel.RiggedAnimation`
- Fichiers et symboles : A = `RiggedAnimation.Interpolate` et `SetAnimationFpsCreateFrames` (`RiggedModel.cs:1310-1562`) ; B = les pistes `Vector3AnimationTrack` / `QuaternionAnimationTrack` de `AnimationClip` (S14), construites depuis les mêmes clés par `BuildAnimationClip` (967-1036).
- Preuve : A interpole position, rotation et échelle à un temps donné (1348-1552) ; `BuildAnimationClip` recopie les mêmes listes `PositionTime`, `Position`, etc. dans des pistes du système moderne.
- Ce qu'ils font en commun : la pose locale d'un nœud à un instant.
- Qui appelle A : le chemin hérité, joint seulement par les tests (D11). Qui appelle B : `AnimationController` (S14).
- Systèmes qui en dépendent : S13, S14.
- Piste : à confirmer par la revue S14.
- Classement : feature (échantillonnage hérité à côté des pistes AnimationClip)

#### S14 — Animation squelettique

Audit : [retrodoc-review-skeletal-animation.md](retrodoc-review-skeletal-animation.md), partie 3.2.

##### S14-C1 — Mélange de deux poses : `Blend` (slerp) et `BlendWeighted` (nlerp)
- Fichiers et symboles : A = `AnimationPoseBlender.Blend`, utilisé par `LinearBlendAnimationNode`, `BlendSpace1DNode` et le fondu croisé ; B = `AnimationPoseBlender.BlendWeighted`, utilisé par `WeightedBlendAnimationNode` et `BlendSpace2DNode`.
- Preuve : `AnimationPoseBlender.cs:7-26` (`Quaternion.Slerp`) et `:28-119` (somme pondérée de quaternions normalisée).
- Ce qu'ils font en commun : avec deux poses et des poids (1 - w, w), les deux mélangent les mêmes poses, avec des rotations un peu différentes.
- Qui appelle : voir les symboles.
- Systèmes qui en dépendent : S14.
- Piste : c'est un doublon de besoin, pas de code. À trancher par l'auteur.
- Classement : feature (deux mélanges de poses ; doublon de besoin)

##### S14-C2 — Deux modèles d'avancement du temps d'un clip : `AnimationState` et `AnimationClipNode`
- Fichiers et symboles : A = `AnimationState.Update`, `AdvanceForced`, `DriveTo` ; B = `AnimationClipNode.Advance`.
- Preuve : `AnimationState.cs:54-125` (temps non ramené, pause, fin atteinte) et `AnimationClipNode.cs:23-45` (temps ramené dans la période, borné sans boucle, sans pause ni signal).
- Ce qu'ils font en commun : faire avancer le temps d'un clip par `elapsedSeconds * Speed`.
- Qui appelle A : `AnimationController`, `AnimationLayer`. Qui appelle B : les graphes (`AnimationController.Update`, chemin graphe).
- Systèmes qui en dépendent : S14 ; D1 et D3 viennent de la séparation entre les deux chemins.
- Piste : à trancher par l'auteur.
- Classement : feature (deux modèles d'avancement du temps d'un clip)

#### S15 — Sprites

Audit : [retrodoc-review-sprites.md](retrodoc-review-sprites.md), partie 3.2.

##### S15-C1 — Deux shaders qui choisissent eux-mêmes leur texel
- Fichiers et symboles : A = `PsxQuad.fx` (règle PS1 au facteur entier), B = `ScreenTexelSprite.fx` (grille à l'écran, perspective).
- Preuve : `PsxQuad.fx:78-79` (`floor(t)` puis lecture au centre du texel), `ScreenTexelSprite.fx:77-84`. ADR-0301:14 cite `PsxQuad.fx` comme précédent.
- Ce qu'ils font en commun : ils ne laissent pas l'échantillonneur décider du texel, avec la même marge de 1/4096.
- Qui appelle A : `SpriteRendererComponent.DrawPsxQuadEntry`. Qui appelle B : `SpriteRendererComponent.DrawScreenTexelEntry`.
- Systèmes qui en dépendent : S15, S16.
- Piste : les règles diffèrent (orthographique contre perspective). C'est un doublon de besoin, pas de code : à trancher par l'auteur.
- Classement : feature (deux shaders au même besoin ; règles différentes)

#### S17 — Cartes de tuiles

Audit : [retrodoc-review-tilemaps.md](retrodoc-review-tilemaps.md), partie 3.2.

##### S17-C2 — Deux structures de tileset
- Fichiers et symboles : A = `TileSetData` (`TileSetData.cs`) ; B = `AutoTileSetData` et `AutoTileTileSetData` (`AutoTileSetData.cs`, `AutoTileTileSetData.cs`).
- Preuve : B porte une liste de `TileData` et une recherche par id (`AutoTileTileSetData.cs:6-18`), comme A (`TileSetData.cs:13-28`).
- Qui appelle A : `TileMapComponent`, l'éditeur, l'importeur. Qui appelle B : personne (`rg`).
- Systèmes qui en dépendent : S17.
- Piste : B semble un reste d'un ancien format d'auto-tuiles (D11).
- Classement : feature (deux structures de tileset, l'une héritée)

#### S19 — Particules

Audit : [retrodoc-review-particles.md](retrodoc-review-particles.md), partie 3.2.

##### S19-C1 — `ParticleRenderPacketSorter` et `SortKeyGenerator`
- Fichiers : `CasaEngine/Framework/Particles/Rendering/ParticleRenderPacketSorter.cs`, `CasaEngine/Framework/Rendering/Draw/SortKeyGenerator.cs`
- Symboles : `ParticleRenderPacketSorter.Compare` ; `SortKeyGenerator.Generate`
- Preuve : le premier compare `RenderQueue` (entier, défaut 3000), `Layer`, puis la distance de loin à près (`ParticleRenderPacketSorter.cs:28-42`) ; le second fabrique une clé `ulong` à partir d'une `RenderQueue` énumérée et d'une distance (`SortKeyGenerator.cs:44`, `79` : `QueueBits(queue) << 60`), appelé par `RenderItemOrder.cs:53`.
- Faits : les deux ordonnent des éléments transparents par file puis distance ; leurs files ne sont pas du même type (entier libre contre énumération). Qui appelle le premier : `ParticleRendererComponent.Flush` (ligne 98) ; le second : `RenderItemOrder` (`rg`).
- Systèmes qui en dépendent : S19, S15 (déjà ouvert dans `retrodoc-review-sprites.md`, point 19), S16 (pipeline).
- Piste : laissé ouvert ; `SortKeyGenerator` n'a pas été relu en entier dans cette session.
- Classement : feature (deux mécanismes de tri de rendu)

#### S20 — Audio

Audit : [retrodoc-review-audio.md](retrodoc-review-audio.md), partie 3.2.

##### S20-C1 — Rééchantillonnage d'une voix mono stéréo écrit deux fois
- Fichiers : `CasaEngine/Framework/Audio/Streaming/StereoVoiceMixer.cs:188-320`, `Software/SoftwareMixer.cs:2263-2273`
- Symboles : `StereoVoiceMixer.WriteFrames` (linéaire ou moyenne par blocs), rendu des voix de `SoftwareMixer` (cubique)
- Preuve : `StereoVoiceMixer.cs:11-13` : « unchanged in that range, linearly interpolated below it, averaged in blocks above it » ; ADR-0056 P10 : sous le backend logiciel, `PlayClipStereo` passe par le mixeur « with the mixer's cubic resampling ».
- Ce qu'ils font en commun : jouer un clip mono avec deux gains et l'amener à la fréquence de sortie.
- Qui appelle chacun : `StereoVoiceMixer` pour un backend sans `IStereoVoiceBackend` (MonoGame) ; `SoftwareMixer` sinon.
- Systèmes qui en dépendent : S20.
- Piste : voulu par ADR-0056 (deux chemins) ; à confirmer que le chemin MonoGame doit rester.
- Classement : feature (deux chemins de mixage de voix voulus)

#### S22 — Cutscenes

Audit : [retrodoc-review-cutscenes.md](retrodoc-review-cutscenes.md), partie 3.2.

##### S22-C1 — `WaitCutsceneActionData` et `WaitFramesCutsceneActionData` (doublon candidat de la fiche)
- Fichiers : `CasaEngine/Framework/Cutscenes/WaitCutsceneActionData.cs:3-8`, `WaitFramesCutsceneActionData.cs:3-19`
- Symboles : `WaitCutsceneActionData`, `WaitFramesCutsceneActionData`
- Preuve : `public float Seconds { get; set; }` contre `public int? Frames { get; set; }` avec `FormatErrors` ; exécution par `WaitFor` (`WaitForSeconds` ou pas) contre `new WaitForFrames(...)` (factory lignes 43-49, 154-160).
- Ce qu'ils font en commun : une attente bloquante.
- Qui appelle : `ExecuteAction`.
- Systèmes qui en dépendent : S22, S07.
- Piste : écarté comme doublon de code, l'unité diffère par décision (ADR-0088). C'est un doublon de feature voulu, rattaché à H1.
- Classement : feature (variante en temps et en frames, voulue)

##### S22-C2 — `FadeScreenCutsceneActionData` et `FadeScreenFramesCutsceneActionData` (doublon candidat de la fiche)
- Fichiers : `CasaEngine/Framework/Cutscenes/FadeScreenCutsceneActionData.cs:5-29`, `FadeScreenFramesCutsceneActionData.cs:7-49`
- Symboles : `FadeScreenCutsceneActionData`, `FadeScreenFramesCutsceneActionData`
- Preuve : le second « sets the layer and starts the ramp from an explicit colour, so its result does not depend on what a previous fade left behind » (lignes 10-11) ; il porte l'alpha, la couche et le balayage, que le premier n'a pas.
- Ce qu'ils font en commun : un fondu bloquant de l'overlay d'écran.
- Qui appelle : `ExecuteAction` (lignes 145-198) ; `ScreenEffectService.StartFade` et `StartFadeFrames`.
- Systèmes qui en dépendent : S22, les effets d'écran.
- Piste : laissé ouvert. Les deux ne sont pas équivalents : `FadeScreen` est un sous-ensemble en secondes, sans couche ni alpha, et lit `blend_mode` autrement (D1).
- Classement : feature (variante en temps et en frames du fondu)

#### S23 — Dialogue et polices bitmap

Audit : [retrodoc-review-dialogue-and-fonts.md](retrodoc-review-dialogue-and-fonts.md), partie 3.2.

##### S23-C1 — `TryOpen` et `ShowLine` ouvrent tous deux la boîte
- Fichiers et symboles : A = `DialogueService.TryOpen(DialogueLine)`, B = `DialogueService.ShowLine`.
- Preuve : `DialogueService.cs:25-36` et `38-46` : boîte fermée, les deux font `ChangeState(DialogueRuntimeState.Open, line)`. A refuse si ouverte, B remplace la ligne.
- Ce qu'ils font en commun : ouvrir avec une ligne.
- Qui appelle A : tests seulement (`rg "TryOpen\("` hors tests : aucun appel de `DialogueService.TryOpen`). Qui appelle B : `YarnDialogueRunner.OnLine`.
- Systèmes qui en dépendent : S23.
- Piste : à trancher par l'auteur ; la sémantique diffère quand la boîte est ouverte.
- Classement : feature (deux méthodes publiques pour ouvrir la boîte)

#### S24 — Écrans d'UI

Audit : [retrodoc-review-ui-screens.md](retrodoc-review-ui-screens.md), partie 3.2.

##### S24-C2 — `fade_screen` de l'UI et `FadeScreenFrames` de la cutscene
- Fichiers : `DataDrivenScreen.cs` (`CheckFade`, l.508-521, durée en secondes) et le fondu de cutscene (`FadeScreenFrames`, durée en frames).
- Preuve : deux fondus plein écran, avec des unités différentes.
- Systèmes qui en dépendent : S24 et le système des cutscenes.
- Piste : vérifier s'ils dessinent par le même chemin. L'unité en frames relève du système des cutscenes.
- Classement : feature (deux fondus d'écran, UI et cutscene)

##### S24-C3 — `CasaLegacyShapeRenderer2D` et `CasaAposShapeRenderer2D`
- Fichiers :
  - `CasaEngine/Framework/UI/Backend/MonoGame/Primitives/CasaLegacyShapeRenderer2D.cs` ;
  - `CasaEngine.AposShapes/Framework/UI/Backend/MonoGame/Primitives/CasaAposShapeRenderer2D.cs`.
- Preuve : les deux implémentent `IShapeRenderer2D`. `CasaMonoGameBackendOptions.CreateAposShapeRendererFactory` crée le second par réflexion et n'a aucun appelant (recherche `rg`).
- Systèmes qui en dépendent : S24.
- Piste : demander à l'auteur si le backend Apos est encore visé. Le corps du second n'a pas été lu.
- Classement : feature (deux backends de rendu de formes)

#### S27 — Utilitaires du socle

Audit : [retrodoc-review-core-utilities.md](retrodoc-review-core-utilities.md), partie 3.2.

##### S27-C2 — `Primitive2D` / `LinePrimitive` et `Line2dRenderer`
- Fichiers et symboles : A = `CasaEngine/Engine/Primitives/2D/Primitive2D.cs:6` (abstraite, `Draw(Effect)` ligne 122, `Draw(Matrix world, Matrix view, Matrix projection, Color color)` ligne 150) et `LinePrimitive.cs:5` ; B = `CasaEngine/Framework/Rendering/Draw2D/Line2DRenderer.cs:6` (`Line2dRenderer`).
- Preuve : le constructeur de `LinePrimitive` est vide (`public LinePrimitive(GraphicsDevice graphicsDevice_) { }`, `LinePrimitive.cs:7-9`) : il n'ajoute aucun sommet. Serena `find_referencing_symbols` sur `Primitive2D` ne rend que `LinePrimitive` ; `rg "\bPrimitive2D\b|\bLinePrimitive\b|PrimitiveEffectParameterNames"` hors du dossier ne trouve rien.
- Qui appelle chacun : A, personne ; B, `Renderer2DComponent.cs:71` (`private readonly Line2dRenderer _line2dRenderer = new();`).
- Systèmes qui en dépendent : aucun pour A ; S15 pour B.
- Faits manquants : le corps de `Line2dRenderer` n'est pas lu. Le doublon de rôle (dessiner des lignes 2D) se déduit des noms et reste à confirmer.
- Piste : A est un reste inachevé, candidat à la suppression.
- Classement : feature (deux rendus de lignes 2D, l'un inachevé)

#### S28 — Shell de l'éditeur

Audit : [retrodoc-review-editor-shell.md](retrodoc-review-editor-shell.md), partie 3.2.

##### S28-C1 — Couper, copier, coller : quatre presse-papiers séparés
- Fichiers et symboles :
  - menu Edit (`GameEditor.cs:688-690`, `_nodeClipboard`, ligne 282) ;
  - menu d'action de cutscene (`CutsceneActionMenu.cs:60-74`) ;
  - presse-papiers de cutscene (`CutsceneClipboard`, `GameEditor.cs:250`) ;
  - menu contextuel du Content Browser (`ContentContextMenu.cs:39-40, 81-82`, `_clipboardPaths` dans `ContentBrowserPanel.cs:199`) ;
  - timeline Animation2D (`Animation2dTimelineControl.cs:259-265`).
- Preuve : le menu Edit et le menu d'action de cutscene appellent les mêmes méthodes du document (`CutSelectedAction`, `CopySelectedAction`, `PasteAction` ; `GameEditor.cs:2494, 2474, 2519` et `CutsceneActionMenu.cs:62-72`).
- Constat :
  - pour la cutscene, ce n'est pas un doublon de code, le traitement est partagé ;
  - les autres cibles diffèrent (nœuds d'écran en XAML, fichiers, clés d'animation), et chacune a son presse-papiers ;
  - rien n'est commun au niveau de la fonction, et Ctrl+C dans le monde écrase le presse-papiers d'écran (D12).
- Systèmes qui en dépendent : S28, S22, S31, S16, éditeur d'écrans.
- Piste : doublon de besoin plus que de code. Un service de presse-papiers typé est à décider par l'auteur.
- Classement : feature (quatre presse-papiers ; doublon de besoin)

##### S28-C2 — Dupliquer : cinq traitements pour cinq cibles
- Fichiers et symboles :
  - `EntitiesPanel.DuplicateEntity` (`EntitiesPanel.cs:320`) ;
  - les deux duplications de nœud d'écran (X2) ;
  - `ContentContextMenu` « Duplicate » (`ContentContextMenu.cs:80`) ;
  - `TimelineControl.TryDuplicateSelectedItem` (`TimelineControl.cs:1074-1093`).
- Preuve : les cibles diffèrent (entité, nœud d'écran, fichier, élément de timeline). Seule la duplication d'écran est écrite deux fois (X2).
- Systèmes qui en dépendent : S29, S31, S28 et ses timelines.
- Piste : pas de doublon de code hors X2. À noter : Edit > Duplicate n'atteint pas la duplication d'entité (D12).
- Classement : feature (cinq duplications ; besoin commun, pas de code)

#### S30 — Play dans l'éditeur

Audit : [retrodoc-review-play-in-editor-guide.md](retrodoc-review-play-in-editor-guide.md), partie 3.2.

##### S30-C1 — `GameManager.RestoreWorld` suivi de `EditorWorldSleepService.Wake`, et `GameManager.ResumeWorld`
- Fichiers et symboles : A = `EditorPlaySessionController.StopSession` (`Wake` puis `RestoreWorld`) ; B = `GameManager.ResumeWorld` / `ApplyWorldResume`.
- Preuve :
  - A, `EditorPlaySessionController.cs:88, 95` : `EditorWorldSleepService.Wake(_editWorld);` puis `game.GameManager.RestoreWorld(_editWorld);` ; `RestoreWorld` : « Reinstalls an already-loaded world as the current world without running LoadContent/BeginPlay again » (`GameManager.cs:753-755`) ;
  - B, `GameManager.cs:731-749` : `SetCurrentWorld(world);`, `useWorldVirtualResolution(world);`, `world.Wake();`, `world.OnScreenResized(...)`, synchronisation des joueurs, `OnWorldChange();`, `WorldResumed`.
- Ce qu'ils font en commun : réinstaller comme monde courant un monde déjà chargé et endormi, sans `LoadContent` ni `BeginPlay`, et le réveiller.
- Divergence : A est immédiat, B différé au `UpdateWorld` suivant ; A ne remet ni la résolution virtuelle ni la taille (D11) et ne lance pas `CollectUnreferenced` ; A réveille avant de rendre le monde courant, B après.
- Qui appelle A : `EditorPlayModeService.TryStopPlay` (`EditorPlayModeService.cs:63`). Qui appelle B : les jeux et la démo `WorldResumeDemo` (ADR-0293, notes T2.1).
- Systèmes qui en dépendent : S30, S01 (application et boucle de jeu).
- Piste : ADR-0293 garde exprès `RestoreWorld` pour l'éditeur (« Editor Play and Stop are unchanged ») ; à confirmer par l'auteur avant tout rapprochement.
- Classement : feature (deux processus de reprise d'un monde)

#### S33 — Démos et projets d'exemple

Audit : [retrodoc-review-demos-and-samples.md](retrodoc-review-demos-and-samples.md), partie 3.2.

##### S33-C1 — `VideoSample` et `VideoAudioSample` ont tous deux une piste son
- Fichiers : `Projects/VideoSample/README.md:3, 11` ; `Projects/VideoAudioSample/README.md:3, 11`
- Symboles : mondes `VideoWorld.world` et `VideoAudioWorld.world`, cutscenes `play.cutscene`
- Preuve : `VideoAudioSample/README.md:3` : « It is `VideoSample` with a track » ; `VideoSample/README.md:11` : le clip a « a sound track … played on the `Music` bus (ADR-0264) ».
- Ce qu'ils font en commun : un écran `PlayVideo`, puis `ChangeWorld` sur le même monde pour boucler (`VideoSample/README.md:9`, `VideoAudioSample/README.md:9`).
- Qui appelle : le lanceur (`dotnet run --project CasaEngine.Launcher -- …`, README:27 et README:33).
- Systèmes qui en dépendent : S21, S20.
- Piste : comparer les deux clips (22 050 Hz dans les deux README) ; si `VideoSample` couvre désormais l'audio, `VideoAudioSample` ne montre peut-être plus rien de propre. Non tranché : contenus non comparés.
- Classement : feature (deux samples qui montrent peut-être la même chose)

##### S33-C3 — `TriangleCollisionFieldDemo` et `WalkMeshSample` (candidat de la fiche)
- Fichiers : `CasaEngine.Demos/Demos/TriangleCollisionFieldDemo.cs:80-84` ; `Projects/WalkMeshSample/README.md:3`, `Projects/CasaEngine.WalkMeshSample/WalkMeshSampleScript.cs` (non lu)
- Preuve : la démo : « A pawn walks on a collision field made of triangles: a floor, a ramp and an upper platform » ; le sample : « A walk mesh of two levels, a character you drive with the keyboard ».
- Systèmes qui en dépendent : S05, S06 ; voir C1 de `retrodoc-review-physics-and-collision.md` (deux marches de triangle en triangle).
- Piste : ouvert ; le script du sample n'a pas été lu.
- Classement : feature (démo et sample sur le même sujet)

#### S34 — Outillage du dépôt

Audit : [retrodoc-review-repo-tooling.md](retrodoc-review-repo-tooling.md), partie 3.2.

##### S34-C1 — Tests qui lisent des documents de `docs/`, contrôle voisin de `check-docs.sh`
- Fichiers : `CasaEngine.Tests/UI/CasaMguiBackendOwnershipTests.cs`, `Tools/check-docs.sh`.
- Symboles : `BackendParityDocument_Lists_MainRendererResponsibilities`, `ExtensibilityArchitectureDocument_Lists_TargetLayers_And_ValidationMatrix`.
- Preuve : `CasaMguiBackendOwnershipTests.cs:149` `File.ReadAllText(Path.Combine(RepoRoot, "docs", "engine", "casaengine-mgui-backend.md"))`, `:166` `Assert.Contains(row, documentation, ...)`.
- Faits : ces tests vérifient le contenu de deux documents (lignes et fragments attendus) ; `check-docs.sh` vérifie la disposition (index, liens, en-têtes, chemins cités). Aucun recouvrement de contrôle constaté ; seul point commun, une rupture de ces deux fichiers est vue par les deux outils sous des angles différents.
- Appelants : `dotnet test` ; `check-docs.sh` à la main.
- Piste : écarté comme doublon de contrôle ; laissé en candidat pour que l'auteur tranche.

Écartés après recherche :
- `openspec validate` : il porte sur `openspec/` (AGENTS.md §11 : « Contrôle : `openspec validate --all` » pour `openspec/`), `check-docs.sh` sur `docs/` seulement (`Tools/check-docs.sh:56` `[ -d docs ] && roots+=(docs)`). Pas de recouvrement de périmètre.
- `CasaEngine.Tests/UI/MainMenuScreenTests.cs` : il cite `docs/engine/full.md` (`:125`, `:135`) comme donnée de test ; `check-docs.sh:148` l'exclut explicitement du contrôle MISSING-DOC. Pas un contrôle de documents.
- `rg -l "docs/" CasaEngine.Tests --glob "*.cs" | head` : les autres résultats (tests de caméra, d'animation, de sérialisation) citent `docs/` en commentaire ou en donnée ; aucun ne contrôle des liens ou un index (lecture limitée aux noms de fichiers et aux lignes `rg` ".md\"|README.md").
- `Tools/automation-smokes.sh` et les projets Cli, Mcp, Remote.Protocol (S32) : aucun ne lit `docs/` ni `.sprite`/`.anim2d` d'après leur fonction décrite dans la fiche ; non lus, pas de doublon constaté.
- Classement : feature (deux contrôles de documents, tests et script)


## 3. Doublons de code

### 3.1 Constatés

#### S01 — Application et boucle de jeu

Audit : [retrodoc-review-application-and-game-loop.md](retrodoc-review-application-and-game-loop.md), partie 3.1.

##### S01-X1 — Parcours de rechargement écrit deux fois, et une troisième fois en plus étroit
- Fichiers et symboles :
  - A = `RefreshLoadedSprites` (deux surcharges) et `RefreshSpriteComponentTree` ;
  - B = `RefreshLoadedParticleSystems` (deux surcharges) et `RefreshParticleSystemComponentTree` ;
  - C = `RefreshLoadedStaticModelMaterials`.
- Preuve :
  - `CasaEngineGame.cs:1255-1278` et `1280-1308` : même `HashSet` de mondes visités, monde courant puis mondes des vues ;
  - `1310-1343` et `1374-1402` : même boucle `EnumerateEntities`, arbre de la racine puis `ComponentList` ;
  - `1345-1372` et `1404-1422` : même descente récursive.
  - C (`1157-1195`) ne fait ni l'un ni l'autre (D7).
- Ce qu'ils font en commun : trouver tous les composants d'un type dans tous les mondes affichés et les recharger.
- Qui appelle A : `ReloadSpriteAsset` (ligne 998). B : `ReloadParticleAsset` (ligne 972). C : `ReloadMaterialAsset` (ligne 1136). Tous trois sont appelés par l'éditeur (D6).
- Systèmes qui en dépendent : S15, S19, S12, et l'éditeur (S28).
- Piste : un seul parcours, paramétré par le type de composant et l'action. Cela corrigerait aussi D7.
- Classement : code (même parcours de rechargement recopié par type de composant)

##### S01-X2 — Deux façons de trouver « la caméra » d'un monde
- Fichiers et symboles : A = `DefaultRuntimeViewBootstrapper.BootstrapViews` (recherche de caméra), B = `ActiveCameraSearch.FindFirstActiveCamera`.
- Preuve :
  - A, `DefaultRuntimeViewBootstrapper.cs:51-52` : entités racines seulement, `GetComponent<CameraComponent>()`, sans test d'activité ;
  - B, `ActiveCameraSearch.cs:15-94` : parcours en profondeur des entités et de leurs enfants, de tous les `SceneComponent` de la liste, avec `IsActiveInWorld`, et sans allocation.
- Ce qu'ils font en commun : choisir la caméra qu'une vue regarde.
- Divergence : A peut rendre une caméra inactive, et ignore les caméras des entités enfants (D22).
- Qui appelle A : `GameManager.UpdateWorld` (ligne 199) et `BootstrapViewsOfTheGame` (ligne 708, reprise). Qui appelle B : `GameManager.RebindViewsOfInactiveCameras` (ligne 280).
- Systèmes qui en dépendent : S01, S03 (caméras et vues).
- Piste : le bootstrapper pourrait utiliser B avant de créer une caméra par défaut.
- Classement : code (même recherche de caméra écrite deux fois)

##### S01-X3 — `FileLogger` et `DebugLogger` sont le même journal avec deux sorties
- Fichiers et symboles : A = `FileLogger`, B = `DebugLogger`.
- Preuve : `FileLogger.cs:7-11` et `DebugLogger.cs:7-11` déclarent les mêmes cinq préfixes (`"[Trace] "` … `"[Error] "`), et les cinq méthodes `Write*` sont identiques (`FileLogger.cs:52-75`, `DebugLogger.cs:22-45`). Seuls la sortie et le format de l'heure diffèrent (`{DateTime.Now:T}` contre `yyyy-MM-dd HH:mm:ss.fff`).
- Ce qu'ils font en commun : préfixer par le niveau, terminer la ligne, horodater.
- Qui appelle A et B : `CasaEngine.Launcher/Program.cs:13-14` (`Logs.AddLogger`). Les autres hôtes n'ont pas été cherchés.
- Systèmes qui en dépendent : tous, par `Logs`.
- Piste : une base commune qui formate, avec une seule méthode de sortie.
- Classement : code (formatage de ligne recopié ; deux sorties voulues)

##### S01-X4 — La copie des quatre réglages d'affichage écrite trois fois
- Fichiers et symboles : `CasaEngineGame.ApplyDisplaySettings` (deux copies) et `CasaEngineGame.LoadDisplaySettings`.
- Preuve : les mêmes quatre affectations, `DebugWidth`, `DebugHeight`, `DebugIsFullScreen`, `VSyncEnabled`, aux lignes 235-238 (contexte), 242-245 (global) et 291-294 (contexte).
- Ce qu'ils font en commun : écrire un `DisplaySettings` dans un `ProjectSettings`.
- Qui appelle : `ApplyDisplaySettings` est appelé par `FrozenFrameDemo` et `ScreenFeedbackDemo` ; `LoadDisplaySettings` n'a aucun appelant (D11).
- Systèmes qui en dépendent : S01, les démos (S33).
- Piste : une méthode `CopyTo(ProjectSettings)`. La double écriture contexte-global se rattache à D8.
- Classement : code (même copie de quatre réglages écrite trois fois)

##### S01-X5 — `GetGameComponent<T>` et `GetDrawableGameComponent<T>`
- Fichiers et symboles : `GameExtension.GetGameComponent<T>` (contrainte `GameComponent`), `GameExtension.GetDrawableGameComponent<T>` (contrainte `DrawableGameComponent`).
- Preuve : `GameExtension.cs:22-33` et `35-46`, même boucle sur `game.Components` avec `is T`.
- Ce qu'ils font en commun : rendre le premier composant d'un type. `DrawableGameComponent` dérive de `GameComponent`, donc le premier suffit.
- Qui appelle A : `PhysicsDebugViewRendererComponent.LoadContent` (ligne 26), `RemoveGameComponent`, `SetEnableGameComponent`, `DemosGame.cs:159`. Qui appelle B : `SetVisibleDrawableGameComponent` seulement, lui-même sans appelant (D11).
- Systèmes qui en dépendent : S01.
- Piste : garder A seul.
- Classement : code (deux méthodes utilitaires au même effet)

#### S02 — Monde, scène, entités et composants

Audit : [retrodoc-review-world-and-entities.md](retrodoc-review-world-and-entities.md), partie 3.1.

##### S02-X1 — `LoadCopy<Entity>(id).Clone()` écrit trois fois : deux copies par instanciation
- Fichiers et symboles : A = `World.SpawnEntity<T>(string)` et `SpawnEntity<T>(Guid)` ; B = `EntityReference.Load(AssetContentManager)` ; C = `EntityReference.CreateFromAssetInfo`.
- Preuve : `World.cs:380, 387` ; `EntityReference.cs:58, 75`.
- Ce qu'ils font en commun : ils prennent une copie de l'asset, puis la clonent aussitôt et jettent la première copie.
- Qui appelle A : `World.InitializePlayerControllers` (678) ; autres appelants non cherchés. Qui appelle B : `World.LoadFromEntityReference` (775). Qui appelle C : non cherché.
- Systèmes qui en dépendent : S02, S09 (gestionnaire d'assets).
- Piste : une seule copie, si `LoadCopy` rend déjà une instance propre à l'appelant (à vérifier dans S09).
- Classement : code (même séquence LoadCopy puis Clone recopiée)

##### S02-X2 — Séquences d'entrée et de sortie d'une entité écrites plusieurs fois dans `World`
- Fichiers et symboles :
  - entrée : A = `InternalAddEntities` (`World.cs:1186-1198`), B = `AddEntityReferenceImmediate` (1547-1557), C = `OnEntityChildAdded` (1676-1683) ;
  - sortie : D = la boucle `toRemove` de `Update` (936-945), E = `ClearEntitiesCore` (529-534), F = `RemoveEntityImmediate` (1589-1600), G = `OnEntityChildRemoved` (1698-1706), H = `RollBackFailedEntry` (1243-1264).
- Preuve : les mêmes appels (`AttachDetachedComponents`, `Initialize`, `InitializeWithWorld`, `MessageBus.RegisterEntity`, `SubscribeEntityTree`, `NotifyEntityAddedRecursive`, `CompleteEntry`) dans un ordre qui varie. A inscrit au bus avant d'ajouter à la liste, B ajoute à la liste avant `InitializeWithWorld`.
- Ce qu'ils font en commun : faire entrer ou sortir une entité selon ADR-0251 et ADR-0255. Divergences :
  - E ne lève pas `EntityRemoved` : les systèmes reçoivent `EntitiesClear` à la place ;
  - C n'indexe pas l'enfant, ce qui est voulu (ADR-0152:34) ;
  - D14 ne touche que D, E et F.
- Qui appelle : A est appelé par `LoadContent`, `InitializePlayerControllers` et `Update` ; B et F par l'éditeur (internes) ; C et G par les événements d'`Entity` ; H par A, B et C.
- Systèmes qui en dépendent : S02, S29 (éditeur du monde), S01.
- Piste : deux méthodes privées « entrer » et « sortir », paramétrées par ce qui diffère.
- Classement : code (séquences d'entrée et de sortie recopiées dans World)

##### S02-X3 — Mécanique d'événements commune à `SegmentTriggerSystem` et `GroundRegionSystem`
- Fichiers et symboles : A = `SegmentTriggerSystem.Evaluate` / `EvaluateController` ; B = `GroundRegionSystem.Evaluate` / `EvaluateController`.
- Preuve :
  - `SegmentTriggerSystem.cs:235-259, 275-365`, contre `GroundRegionSystem.cs:188-215, 217-279` ;
  - même file `_pendingEvents` remplie puis levée et vidée ;
  - même échange de listes `previous` / `...Next` sur le contrôleur ;
  - même fusion ordonnée pour les sorties et les entrées ;
  - même `DrawDebug` par segments de ligne ;
  - `IsFinite(Vector3)` est écrit à l'identique dans `GroundRegionSystem.cs:312` et `SolidRegistry.cs:301` ;
  - `FindSegment` et `FindPoint` (`SegmentTriggerSystem.cs:396-446`) sont la même recherche dichotomique.
- Ce qu'ils font en commun : calculer l'appartenance d'un personnage à un ensemble ordonné et en déduire entrée, présence et sortie.
- Qui appelle : les deux `Evaluate` sont internes et appelés « par le système de mouvement » (commentaires `SegmentTriggerSystem.cs:220`, `GroundRegionSystem.cs:178`). `CharacterMotionSystem` (S06) n'a pas été lu.
- Systèmes qui en dépendent : S06.
- Piste : ADR-0285 fait de `SegmentTriggers` le modèle de `GroundRegions`. Un noyau commun d'appartenance par ordre est possible.
- Classement : code (noyau d'appartenance commun à deux features distinctes)

##### S02-X4 — `EntityPolicySet.DynamicTransformAnimated` et `DynamicGeometryAnimated` sont identiques
- Fichiers et symboles : `EntityPolicies.cs:59-63` et `65-69`.
- Preuve : les deux valent `(Movable, EveryFrame, DynamicIndex, GeometryAnimated)`.
- Ce qu'ils font en commun : le même jeu de politiques sous deux noms.
- Qui appelle A (`DynamicGeometryAnimated`) : `EntityPolicyResolver.AccumulateDefaults` (127-128, `SkinnedMeshComponent`). Qui appelle B : `CharacterControllerComponent.cs:177`.
- Systèmes qui en dépendent : S06, S13.
- Piste : soit une erreur de valeur pour B, qui devrait peut-être porter un rendu `Static`, soit un alias. À trancher par l'auteur.
- Classement : code (même jeu de politiques défini deux fois)

##### S02-X5 — `Entity._componentsForUpdate` répète `_components`
- Fichiers et symboles : `Entity.cs:48-49`, `873-874`, `925-926`, `1209-1218`.
- Preuve : les deux listes ne sont écrites qu'ensemble, par `Add` et `Remove` (`rg "_componentsForUpdate"`).
- Ce qu'ils font en commun : la même liste, dans le même ordre.
- Qui l'utilise : `Entity.Update` seulement.
- Systèmes qui en dépendent : S02.
- Piste : une seule liste.
- Classement : code (même liste tenue deux fois)

##### S02-X6 — Union des boîtes des descendants écrite deux fois
- Fichiers et symboles : A = `TransformComponent.GetBoundingBox` / `AccumulateDrawableDescendantBounds` (`TransformComponent.cs:46-76`) ; B = `SceneComponent.ExpandByDrawableDescendants` (`SceneComponent.cs:282-299`).
- Preuve : même parcours récursif qui saute `PhysicsBaseComponent` et étend la boîte par `IComponentDrawable.GetBoundingBox()`. ADR-0152:31 : « A root that already counts its descendants (`TransformComponent`, ...) has them counted a second time ».
- Qui appelle A : `SceneComponent.BoundingBox` par virtualité, donc `Entity.GetBoundingBox` (1010). Qui appelle B : `Entity.GetBoundingBox` (1011, 1019).
- Systèmes qui en dépendent : S02, S13.
- Piste : A peut appeler B.
- Classement : code (même union de boîtes écrite deux fois)

##### S02-X7 — Deux calculs de la pose monde qui ne donnent pas le même résultat
- Fichiers et symboles : A = `WorldMatrixWithScale`, `WorldMatrixNoParentScale`, `WorldMatrixNoScale` (`SceneComponent.cs:33-91`) ; B = `Position`, `Orientation`, `Scale` (113-219).
- Preuve : A compose par produit de matrices, B additionne les positions et les quaternions (D1, D2). Les deux répètent la double application de D3.
- Qui appelle A : le rendu (sprites, modèles, `GetBoundingBox`). Qui appelle B : le gizmo (`ITransformableObject`), `SolidRegistry`, `GroundRegionSystem`, les cinématiques (D1).
- Systèmes qui en dépendent : tous ceux qui placent des composants.
- Piste : dériver B de A.
- Classement : code (même pose monde calculée deux fois, divergente)

#### S03 — Caméras et vues

Audit : [retrodoc-review-cameras-and-views.md](retrodoc-review-cameras-and-views.md), partie 3.1.

##### S03-X1 — Recherche d'une entité par nom écrite quatre fois, avec des divergences
- Fichiers et symboles : `Follow2dCameraComponent.ResolveTarget` (`Follow2dCameraComponent.cs:127-137`), `CameraTrackComponent.ResolveClock` (`CameraTrackComponent.cs:296-303`), `CutsceneActionCoroutineFactory.FindEntityByName` (`CutsceneActionCoroutineFactory.cs:1915-1926`), `SteeringAgentComponent` (`SteeringAgentComponent.cs:241-247`).
- Preuve : les quatre parcourent `world.Entities` par index et comparent `entity.Name`.
- Ce qu'ils font en commun : trouver une entité racine du monde par son nom.
- Divergences : les deux caméras sautent `ToBeRemoved`, la cutscene non ; la steering compare en `OrdinalIgnoreCase`, les trois autres en `Ordinal`. Aucune ne cherche dans les entités enfants.
- Qui appelle : `Follow2dCameraComponent.InitializeWithWorld` et `Update` ; `CameraTrackComponent.Play` ; les actions de cutscene ; la steering.
- Systèmes qui en dépendent : S03, S22, S25.
- Piste : `rg` ne trouve pas de recherche par nom dans `World.cs`.
- Classement : code (recherche par nom recopiée quatre fois)

##### S03-X2 — Ajustement d'une image dans un rectangle, avec bandes, calculé trois fois
- Fichiers et symboles : `BackBufferPresenter.FitRect` (`BackBufferPresenter.cs:71-82`), `VirtualResolutionLayout.ComputePresentation` en `BufferedFit` (`VirtualResolutionLayout.cs:140-153`), `ViewBackgroundRendererComponent.Flush` (`ViewBackgroundRendererComponent.cs:97-111, 128-134`).
- Preuve : `Math.Min(scaleX, scaleY)` puis centrage (premier) ; `Math.Min(... / virtualWidth, ... / virtualHeight)` puis `FloorHalf` (deuxième) ; rapport d'aspect comparé puis demi-largeur réduite et quad noir (troisième).
- Ce qu'ils font en commun : garder le rapport d'aspect, centrer, laisser des bandes.
- Divergences : troncature `(int)` et `/ 2` (premier) contre `Math.Floor` et `>> 1` (deuxième) ; le troisième en coordonnées normalisées et dessine lui-même ses bandes noires.
- Qui appelle : test seul (premier) ; `VirtualResolutionPresenter.Resize` (deuxième) ; le pipeline, pour une vidéo `view_background` (troisième).
- Systèmes qui en dépendent : S03, S21.
- Piste : le premier est mort (D8).
- Classement : code (même calcul d'ajustement écrit trois fois)

##### S03-X4 — Sauvegarde et restauration de l'état du GPU écrites à la main, à côté de `GraphicsStateGuard`
- Fichiers et symboles : `VirtualResolutionPresenter.Present` (`VirtualResolutionPresenter.cs:112-116, 131-135`), `ViewBackgroundRendererComponent.Flush` (`ViewBackgroundRendererComponent.cs:113-145`), `RenderPipeline.PresentWithWindowFeedback` (`RenderPipeline.cs:740-744`), contre `GraphicsStateGuard` et `GraphicsStateSnapshot`.
- Preuve : `var previousBlend = graphicsDevice.BlendState; ... graphicsDevice.BlendState = previousBlend;` dans les trois ; `GraphicsStateSnapshot.Capture` lit les mêmes états (lignes 24-36).
- Ce qu'ils font en commun : remettre blend, depth, rasterizer et sampler 0 (et le viewport pour deux d'entre eux).
- Qui appelle : le pipeline pour les trois ; `GraphicsStateGuard` est utilisé par `RenderPipeline.cs:454` et neuf overlays.
- Systèmes qui en dépendent : S03, S10, S21.
- Piste : la version à la main n'alloue rien ; `GraphicsStateGuard` lit les render targets (D14). C'est peut-être un choix.
- Classement : code (sauvegarde d'état GPU recopiée à côté du guard)

##### S03-X5 — Convention lacet et tangage écrite deux fois
- Fichiers et symboles : `OrbitCameraComponent.ComputeOrientation` (`OrbitCameraComponent.cs:163-171`, par quaternions) et `ViewportCameraNavigation.ComputeForward` (`ViewportCameraNavigation.cs:319-339`, par trigonométrie) ; l'inverse est dans `OrbitCameraComponent.SetCamera` (lignes 136-148).
- Preuve : doc `OrbitCameraComponent.cs:88-89` « (sin Yaw cos Pitch, sin Pitch, -cos Yaw cos Pitch) for Y up » ; `ViewportCameraNavigation.cs:322` : `new Vector3(MathF.Sin(yaw) * cosPitch, MathF.Sin(pitch), -MathF.Cos(yaw) * cosPitch)`.
- Ce qu'ils font en commun : la direction de vue pour un lacet, un tangage et un axe haut ; le quart de tour pour Z haut est écrit deux fois (lignes 27 et 168-170, contre 332-336).
- Qui appelle : `ApplyToCamera` et `Direction` pour le premier ; l'éditeur, `ScriptArcBallCamera` et `ViewportCameraState.Eye` pour le second.
- Systèmes qui en dépendent : S03, S29, S07.
- Piste : des tests verrouillent l'accord (`ViewportCameraNavigationUpAxisTests.cs:276, 290`, `OrbitCameraPlacementTests.cs`), lus par leur nom seulement.
- Classement : code (même convention lacet-tangage écrite deux fois)

##### S03-X6 — Sélection des vues du back buffer recopiée
- Fichiers et symboles : `ViewManager.ApplyBackBufferLayout` (`ViewManager.cs:85-90`) et `CasaEngineGame.OnScreenResized` (`CasaEngineGame.cs:338-347`).
- Preuve : `var bbViews = new List<RenderView>(); foreach (var v in ...) if (v.Surface is BackBufferSurface) bbViews.Add(v);` dans les deux.
- Ce qu'ils font en commun : filtrer les vues dessinées dans le back buffer.
- Qui appelle : le second appelle le premier (ligne 368), qui refait le filtre.
- Systèmes qui en dépendent : S01, S03.
- Piste : appelé au redimensionnement, pas par frame.
- Classement : code (même filtre de vues recopié)

##### S03-X7 — Vue « inverse du transform » et son cache recopiés dans les deux caméras
- Fichiers et symboles : `Camera2dComponent.IsViewOutOfDate` et `ComputeViewMatrix` (`Camera2dComponent.cs:89-107`), `PerspectiveCameraComponent.IsViewOutOfDate` et `ComputeViewMatrix` (`PerspectiveCameraComponent.cs:111-120`).
- Preuve : `return WorldMatrixNoScale != _viewWorldMatrix;` puis `_viewWorldMatrix = WorldMatrixNoScale; ... Matrix.Invert(...)` dans les deux, avec le même champ privé `_viewWorldMatrix`.
- Ce qu'ils font en commun : la vue est l'inverse du transform du composant, recalculée quand il change.
- Qui appelle : `CameraComponent.ViewMatrix` (lignes 29-41).
- Systèmes qui en dépendent : S03.
- Piste : la 2D ajoute l'accrochage à la grille (lignes 99-104) ; le reste pourrait vivre dans la base.
- Classement : code (même cache de vue recopié dans deux caméras)

#### S04 — Entrées

Audit : [retrodoc-review-input.md](retrodoc-review-input.md), partie 3.1.

##### S04-X1 — Lecture d'un axe analogique écrite deux fois
- Fichiers et symboles : A = `Axis.Update` (branche `AnalogInput`) ; B = `InputMapping.Update` (branche `AnalogInput`).
- Preuve : `Axis.cs:120-132` et `InputMapping.cs:38-50` ont le même `switch` sur `AnalogAxis` (souris X/Y/molette, quatre axes de sticks, `-LeftTrigger + RightTrigger`), puis la même inversion (`Axis.cs:135-138`, `InputMapping.cs:52-55`).
- Ce qu'ils font en commun : traduire un `AnalogAxis` en valeur brute.
- Qui appelle A : `AxisManager.Update`, lui-même appelé par `InputComponent.Update` sur une liste toujours vide (D6). Qui appelle B : `InputMappingManager.Update` (jeu, `CutsceneInputWatch`).
- Systèmes qui en dépendent : S04 seul.
- Piste : une fonction de lecture d'axe partagée, ou la suppression d'`Axis`.
- Classement : code (même lecture d'axe écrite deux fois)

##### S04-X4 — Une propriété par bouton à côté de la méthode générique
- Fichiers et symboles : A = `GamePad.APressed`, `AJustPressed`, … (24 propriétés) et `MouseManager.LeftButtonPressed`, … ; B = `GamePad.ButtonPressed(Buttons)`, `ButtonJustPressed(Buttons)`, `MouseManager.ButtonPressed(MouseButtons)`, `ButtonJustPressed(MouseButtons)`.
- Preuve : `GamePad.cs:23-89` contre `GamePad.cs:101-103` ; `MouseManager.cs:19-33` contre `MouseManager.cs:46-69`.
- Ce qu'ils font en commun : lire l'état tenu ou l'appui du frame d'un même bouton.
- Qui appelle A : `PlayerInput` (`LeftButtonPressed`, etc., `PlayerInput.cs:159-165`). Qui appelle B : `KeyButton.IsPressed`, `DemoInput.IsButtonDown`, `PlayerInput.IsButtonJustPressed`.
- Systèmes qui en dépendent : S04, les démos.
- Piste : API publique ; aucun changement sans demande (AGENTS.md §9.8).
- Classement : code (propriétés par bouton recopient la méthode générique)

##### S04-X5 — Recherche d'un mapping par nom écrite quatre fois
- Fichiers et symboles : `InputMappingManager.TryGet`, `IsPressed`, `IsJustPressed`, `GetValue`.
- Preuve : `InputMappingManager.cs:32-39, 65-71, 78-84, 91-97`, la même boucle `if (inputMapping.Name == buttonName)`.
- Ce qu'ils font en commun : trouver le mapping d'un nom.
- Qui appelle : `Contains` et `DemoInput` appellent `TryGet` ; `GetButtonState` appelle les trois autres (D4).
- Systèmes qui en dépendent : S04.
- Piste : `GetButtonState` sur un seul `TryGet`.
- Classement : code (même recherche par nom écrite quatre fois)

#### S05 — Physique et collision

Audit : [retrodoc-review-physics-and-collision.md](retrodoc-review-physics-and-collision.md), partie 3.1.

##### S05-X1 — Choix des axes et lecture d'une composante écrits trois fois, avec une divergence de signe
- Fichiers et symboles :
  - A = `CollisionTriangleMesh.AxisIndexOf` et `Component` (`CollisionTriangleMesh.cs:330-365`) ;
  - B = `HeightGridCollisionField.AxisIndexOf` et `Component` (`HeightGridCollisionField.cs:168-193`) ;
  - C = `CollisionTriangleMeshNeighbours.Compute` (`CollisionTriangleMeshNeighbours.cs:30-33`).
- Preuve :
  - A et B ont le même corps, au texte de l'exception près.
  - C refait la table des axes horizontaux (`upAxis == 0 ? 1 : 0`, `upAxis == 2 ? 1 : 2`), alors que A la fait à `CollisionTriangleMesh.cs:98-103`. C appelle pourtant `CollisionTriangleMesh.AxisIndexOf` et `Component`.
- Ce qu'ils font en commun : valider un axe ±X/Y/Z et en déduire les deux axes horizontaux. B oublie le signe (D1).
- Qui appelle A : `CollisionTriangleMesh`, `CollisionTriangleMeshFormat.CodeFromUp`, `TriangleMeshCollisionField`, `TriangleMeshLocator`. Qui appelle B : `HeightGridCollisionField` seul (tests).
- Systèmes qui en dépendent : S05, S06 (champs lus par le contrôleur).
- Piste : B réutilise les aides internes de A, ce qui corrige D1 au passage.
- Classement : code (mêmes aides d'axes recopiées, divergence de signe)

##### S05-X2 — Dessin des 12 arêtes d'une boîte alignée écrit deux fois
- Fichiers et symboles : A = `BepuPhysicsDebugRenderer.DrawAabb` (`BepuPhysicsDebugRenderer.cs:367-392`), B = `PhysicsDebugDrawerExtensions.DrawAabb` (`PhysicsDebugDrawerExtensions.cs:12-37`).
- Preuve : mêmes huit coins et mêmes douze `DrawLine`.
- Ce qu'ils font en commun : tracer une AABB sur un `IPhysicsDebugDrawer`.
- Qui appelle A : `DrawBodies`, `DrawStatics`. Qui appelle B : les sondes d'obstacles des jeux (`IMovementObstacleProbe.cs:34`).
- Systèmes qui en dépendent : debug draw S05, S06.
- Piste : A appelle B.
- Classement : code (même tracé d'AABB écrit deux fois)

##### S05-X3 — Seuil de contact `ContactTolerance = 0.02f` défini deux fois
- Fichiers et symboles : `BepuPhysicsEngine.ContactTolerance` (`BepuPhysicsEngine.cs:22`, utilisé à 779), `BepuPhysicsDebugRenderer.ContactTolerance` (`BepuPhysicsDebugRenderer.cs:24`, utilisé à 464).
- Preuve : `private const float ContactTolerance = 0.02f;` dans les deux fichiers.
- Ce qu'ils font en commun : écarter les contacts spéculatifs trop lointains, pour les événements et pour le dessin.
- Qui appelle : `UpdateContacts` et `DrawContacts`.
- Systèmes qui en dépendent : S05.
- Piste : une seule constante interne. Sinon, le dessin et les événements peuvent diverger.
- Classement : code (constante définie deux fois)

##### S05-X4 — Deux gestionnaires de balayage qui construisent le même `HitResult`
- Fichiers et symboles : `ClosestSweepHitHandler` et `AllHitsSweepHitHandler` (`BepuPhysicsEngine.cs:474-582`).
- Preuve :
  - Mêmes champs, même `Reset`, mêmes `AllowTest`.
  - Le bloc `new HitResult { Succeeded = true, ..., Collider = backend?.UserObject as PhysicsBaseComponent, Tag = backend?.ResolveFixtureTag(-1) }` revient quatre fois (504-512, 520-528, 558-566, 572-580).
  - Divergence : D14.
- Ce qu'ils font en commun : traduire un contact de balayage Bepu en `HitResult`.
- Qui appelle : `ShapeSweep` (373-375) et `ShapeSweepPenetrating` (405-406).
- Systèmes qui en dépendent : S05, S06 (balayages du contrôleur).
- Piste : une fabrique de `HitResult` commune.
- Classement : code (même construction de HitResult dans deux gestionnaires)

##### S05-X5 — Paires d'API identiques pour insérer ou retirer un corps
- Fichiers et symboles : `BepuPhysicsEngine.AddCollisionObject` / `AddRigidBody(PhysicsBody)` et `RemoveCollisionObject` / `RemoveRigidBody` (`BepuPhysicsEngine.cs:145-163`), relayés par `IPhysicsWorld` (35-41).
- Preuve : les quatre corps appellent `GetBackend(physicsBody).InsertIntoSimulation()` ou `.RemoveFromSimulation()`.
- Ce qu'ils font en commun : tout. `PhysicsBaseComponent.DestroyPhysicsObject` choisit pourtant entre les deux selon `IsRigidBody` (333-340).
- Qui appelle : `PhysicsBaseComponent`, `StaticSpriteComponent` et `TileMapComponent` (non relus), et les tests.
- Systèmes qui en dépendent : S05, S15, S17.
- Piste : un reste du modèle Bullet (ghost contre rigid). Le garder pour la stabilité de l'API publique (§9.8), ou le marquer `[Obsolete]`.
- Classement : code (paires de méthodes d'API au corps identique)

#### S07 — Scripts et coroutines

Audit : [retrodoc-review-scripting-and-coroutines.md](retrodoc-review-scripting-and-coroutines.md), partie 3.1.

##### S07-X1 — Deux paires d'instructions écrites deux fois
- Fichiers et symboles :
  - A = `WaitForSeconds`, B = `WaitForSecondsRealtime` ;
  - C = `WaitUntil`, D = `WaitWhile`.
- Preuve :
  - `WaitForSeconds.cs:5-22` et `WaitForSecondsRealtime.cs:5-21` ont le même corps (même `CompletionEpsilon = 0.000001f`, même décompte) au delta près (`DeltaTime` ou `UnscaledDeltaTime`) ;
  - `WaitUntil.cs:12-15` rend `Predicate()`, `WaitWhile.cs:12-15` rend `!Predicate()`.
- Ce qu'ils font en commun : le décompte d'un reste, ou l'évaluation d'un prédicat.
- Qui appelle :
  - A : `CutsceneActionCoroutineFactory.cs:958`, `CoroutineDemo.cs:159` ;
  - B, D : aucun appelant de production (`rg "new WaitForSecondsRealtime|new WaitWhile"` hors tests) ;
  - C : `CoroutineDemo.cs:166` ;
  - A et B sont aussi lus par `CoroutineManager.GetRemainingTime` (lignes 547-555), qui traite chacun dans une branche.
- Systèmes qui en dépendent : S07, S22.
- Piste : écart de faible coût, conforme au modèle d'Unity. À garder tel quel ou à factoriser selon l'avis de l'auteur.
- Classement : code (deux paires d'instructions au corps quasi identique)

##### S07-X2 — Traitement d'une exception de coroutine écrit deux fois dans `CoroutineManager`
- Fichiers et symboles : A = le `catch` en ligne de `CoroutineManager.Update` ; B = `CoroutineManager.TryUpdateCoroutine`.
- Preuve : `CoroutineManager.cs:188-199` et `272-278` font tous deux `instance.Fault = exception; instance.IsStopped = true; Logs.WriteException(new Exception(CreateExceptionMessage(instance), exception));`, puis testent `ThrowCoroutineExceptionsInDebug`.
- Ce qu'ils font en commun : marquer la coroutine fautive, l'arrêter et journaliser l'exception.
- Qui appelle A : `Update`, pour le manager du monde (`WorldRuntimeSystems.cs:95`). Qui appelle B : `UpdateWithSameUpdateStarts` (ligne 246), pour le manager de l'horloge manuelle (`CutsceneDirector.cs:54, 107`).
- Systèmes qui en dépendent : S07, S22.
- Piste : `Update` pourrait appeler `TryUpdateCoroutine`.
- Classement : code (même catch écrit deux fois)

#### S08 — Sauvegardes de partie

Audit : [retrodoc-review-save-games-guide.md](retrodoc-review-save-games-guide.md), partie 3.1.

##### S08-X1 — Contrôle des surrogates UTF-16 écrit deux fois
- Fichiers et symboles :
  - A = `SaveGameEnvelope.IsWellFormedUtf16` (`SaveGameEnvelope.cs:298-314`) ;
  - B = la boucle de `SaveGameArchive.ThrowIfInvalidString` (`SaveGameArchive.cs:451-464`).
- Preuve : la même condition `if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1])) { i++; } else if (char.IsSurrogate(c))` aux lignes 303-307 de A et 454-458 de B. B rend en plus l'index fautif dans son message (ligne 462).
- Ce qu'ils font en commun : refuser une chaîne avec un surrogate isolé, que l'UTF-8 strict ne peut pas encoder.
- Qui appelle A : `SaveGameEnvelope.ValidateAndSortMetadata` (lignes 326, 336) et `JsonSaveGameArchive.TryOpenFile` (ligne 218). Qui appelle B : `SaveGameArchive.Value(string, ref string)` (lignes 176, 181).
- Systèmes qui en dépendent : S08 seulement.
- Piste : B pourrait appeler une variante de A qui rend l'index.
- Classement : code (même contrôle de surrogates écrit deux fois)

##### S08-X2 — Lecture d'une chaîne préfixée par sa longueur écrite deux fois dans le format binaire
- Fichiers et symboles :
  - A = `BinarySaveGameArchive.TryReadMetadataString` (`BinarySaveGameArchive.cs:339-375`) ;
  - B = `BinarySaveGameArchive.ReadStringCore` (`BinarySaveGameArchive.cs:257-283`).
- Preuve : les deux lisent un int32 de longueur, refusent `length < 0` (lignes 350 et 260), refusent `length > end - position` (lignes 356 et 265), décodent par `SaveGameEnvelope.StrictUtf8.GetString` et attrapent `DecoderFallbackException` (lignes 362-370 et 272-279). A rend une erreur en sortie, B lève une `SaveGameDataException`.
- Ce qu'ils font en commun : décoder une chaîne UTF-8 bornée.
- Qui appelle A : `BinarySaveGameArchive.TryOpenFile` (lignes 184-185), pour les métadonnées. Qui appelle B : `SaveGameArchive.Value(string, ref string)` (`SaveGameArchive.cs:175`), pour la charge utile.
- Systèmes qui en dépendent : S08 seulement.
- Piste : un seul décodeur borné, l'appelant choisissant entre résultat et exception.
- Classement : code (même décodage de chaîne écrit deux fois)

##### S08-X3 — Liste des noms de périphériques réservés de Windows écrite deux fois
- Fichiers et symboles :
  - A = `SaveGameNames.WindowsReservedNames` et `IsWindowsReservedName` (`CasaEngine/Framework/SaveGames/SaveGameNames.cs:21-26, 68-82`) ;
  - B = `EditorRemoteValidation.ReservedDeviceNames` et `IsValidWorldName` (`CasaEngine.Editor/Remote/EditorRemoteValidation.cs:19-24, 30-46`).
- Preuve : les mêmes 22 noms, `"CON", "PRN", "AUX", "NUL", "COM1"…"COM9", "LPT1"…"LPT9"`, comparés en `StringComparison.OrdinalIgnoreCase` (A ligne 75, B ligne 39). Les deux s'accompagnent d'une expression régulière de nom de dossier proche : A `\A[A-Za-z0-9](?:[A-Za-z0-9 _-]{0,62}[A-Za-z0-9_-])?\z` (`SaveGameNames.cs:19`), B `^[A-Za-z0-9_][A-Za-z0-9 _-]{0,63}$` plus `name.EndsWith(' ')` (`EditorRemoteValidation.cs:26, 32`).
- Différences : A retire une extension avant la comparaison (`con.txt` refusé, lignes 70-71), B compare le nom entier ; A interdit `_` en premier caractère, B l'accepte.
- Ce qu'ils font en commun : refuser un nom de fichier que Windows réserve.
- Qui appelle A : `SaveGameNames.IsValidSlotName` et `IsValidProjectFolderName` (lignes 36, 47), donc tout le stockage des sauvegardes. Qui appelle B : la validation des noms de world du pilotage à distance de l'éditeur (ADR-0092, d'après la doc de la classe, ligne 11).
- Systèmes qui en dépendent : S08 (runtime) et le pilotage à distance de l'éditeur. La séparation runtime/éditeur (§9.9) n'empêche pas l'éditeur de réutiliser A, mais A est `internal`.
- Piste : à décider par l'auteur ; une aide commune dans `CasaEngine` serait une nouvelle API.
- Classement : code (même liste de noms réservés recopiée)

#### S09 — Assets : catalogue, chargement, sérialisation

Audit : [retrodoc-review-assets.md](retrodoc-review-assets.md), partie 3.1.

##### S09-X1 — Chaîne de mipmaps construite par deux copies du même code
- Fichiers et symboles : A = `Texture2DLoader.CreateMipmappedTexture` ; B = `Texture.CreateMipmappedTexture`.
- Preuve : `Texture2DLoader.cs:36-70` et `Texture.cs:120-143`. Les deux font le même enchaînement :
  - test `Format != SurfaceFormat.Color` ;
  - `var level0Pixels = new Color[... Width * ... Height]; ...GetData(level0Pixels);` ;
  - `new Texture2D(device, w, h, true, SurfaceFormat.Color)` ;
  - `MipmapChain.UploadChain(mipmapped, level0Pixels)` avec `Dispose` sur échec.
- Ce qu'ils font en commun : copier le niveau 0 dans une texture qui a toute la chaîne. A libère en plus la source.
- Qui appelle A : `Texture2DLoader.LoadAsset` quand `GenerateMipmaps` vaut vrai, ce que seuls `StaticShadowValidationDemo.cs:320` et les tests règlent (`rg`). Le loader du registre a la valeur par défaut, `false`. Qui appelle B : `Texture.LoadMipmapped` et `Texture.OnDeviceReset` (ADR-0124).
- Systèmes qui en dépendent : S09, S12 (matériaux), la démo d'ombres.
- Piste : une méthode de `MipmapChain` qui prend une `Texture2D` source.
- Classement : code (même chaîne de mipmaps en deux copies)

##### S09-X4 — Sept loaders JSON refont `AssetLoader<T>`
- Fichiers et symboles : A = `AssetLoader<T>.LoadAsset` ; B = `AudioMixerAssetLoader`, `CutsceneAssetLoader`, `DialogueAssetLoader`, `EnvironmentAssetLoader`, `MaterialAssetLoader`, `ParticleEffectAssetLoader` et `SoundAssetLoader`.
- Preuve : `AssetLoader.cs:9-24` (`JObject.Parse(File.ReadAllText(fileName)); var asset = new T(); asset.Load(jsonDocument);`, avec `catch` qui journalise et rend `null`). Les sept B ont le même corps (par exemple `MaterialAssetLoader.cs:12-26`). Les sept types dérivent de `ObjectBase : ISerializable` (`rg` sur leurs déclarations, `ObjectBase.cs:6`), donc remplissent la contrainte de A.
- Ce qu'ils font en commun : tout. Seuls le préfixe du message d'erreur et `IsFileSupported` diffèrent (A rend toujours `false`, `AssetLoader.cs:26-29`).
- Qui appelle A et B : `AssetLoaderRegistry.RegisterLoaders` (lignes 42-62).
- Systèmes qui en dépendent : S11, S12, S19, S20, S22, S23.
- Piste : un `AssetLoader<T>` qui reçoit l'extension.
- Classement : code (sept loaders recopient AssetLoader<T>)

##### S09-X5 — Vue d'image construite deux fois dans l'éditeur, et décodage de l'image hors du gestionnaire d'assets
- Fichiers et symboles : A = `TextureAssetDocumentPanel.CreateContent` et `RefreshImage` ; B = `AssetPreviewPanel.CreateTextureViewport` et `TryLoadImage`.
- Preuve :
  - `TextureAssetDocumentPanel.cs:126-135` contre `AssetPreviewPanel.cs:460-470` : même `new TexturePreviewWorld(...)` et même `WorldViewportPanel` avec `EnablePreviewSelection = true, EnablePreviewGizmo = false, ShowEditorOverlays = false, UseFront2dCamera = true`, puis `SetWorldOverride` ;
  - `TextureAssetDocumentPanel.cs:424-431` contre `AssetPreviewPanel.cs:481-490` : même `new FileStream(..., FileMode.Open, FileAccess.Read, FileShare.ReadWrite)`, même `Texture2D.FromStream`, même filtre d'exceptions et même message « The image cannot be shown: … could not be decoded ».
- Ce qu'ils font en commun : décoder un fichier image et le montrer en quad dans la vue de face 2D. Les deux décodent l'image eux-mêmes, en dehors de `AssetContentManager` et de `Texture2DLoader`, qui a son propre chemin (`Texture2DLoader.cs:19-21`).
- Qui appelle A : `GameEditor.TryOpenTextureAsset` (`GameEditor.cs:5792-5815`). Qui appelle B : le document d'aperçu générique (appelant non relu).
- Systèmes qui en dépendent : S09 (document de texture), S31 (Content Browser, aperçu).
- Piste : un helper partagé de vue d'image. Le commentaire faux sur F est le même dans les deux (D17).
- Classement : code (même vue d'image recopiée dans deux panneaux)

#### S10 — Pipeline de rendu 3D

Audit : [retrodoc-review-render-pipeline.md](retrodoc-review-render-pipeline.md), partie 3.1.

##### S10-X1 — Sauvegarde et restauration de l'état du GPU écrites à la main dans cinq classes
- Fichiers et symboles : `BloomRenderer.Render` (`BloomRenderer.cs:96-100, 173-178`), `SsaoRenderer.Render` (`SsaoRenderer.cs:69-74, 104-111`), `FxaaRenderer.Draw` (`FxaaRenderer.cs:34-37, 53-56`), `SceneDepthPrepass.BeginDraw` et `EndDraw` (`SceneDepthPrepass.cs:119-126, 145-158`), `ViewTransparentQueue.Draw` (`ViewTransparentQueue.cs:59-63, 100-104`), contre `GraphicsStateGuard`.
- Preuve : chacun lit `BlendState`, `DepthStencilState`, `RasterizerState`, `SamplerStates[0]` (et parfois `[1]`, le viewport, la cible), puis les remet. `SceneDepthPrepass.cs:48-49` donne la raison : « GraphicsStateGuard allocates one array per capture ».
- Ce qu'ils font en commun : le même instantané d'état, avec des listes d'états différentes (le scissor seulement dans `SceneDepthPrepass`, le sampler 1 seulement dans `SsaoRenderer`, `SceneDepthPrepass` et `ViewTransparentQueue`).
- Qui appelle : `RenderPipeline.ApplyBloom`, `ApplySsao`, `RenderHdrView` ; `SceneDepthPass` et les renderers de maillages ; `DefaultViewPipeline.cs:160`. `GraphicsStateGuard` : `RenderPipeline.cs:454`, `ShadowPass.cs:69`.
- Systèmes qui en dépendent : S10, S13.
- Piste : même constat que `retrodoc-review-cameras-and-views.md` X4 pour `PresentWithWindowFeedback` ; un instantané sans allocation remplacerait les deux formes.
- Classement : code (sauvegarde d'état GPU recopiée dans cinq classes)

##### S10-X2 — Le dessin d'un `RenderItem` écrit trois fois
- Fichiers et symboles : `RenderPass.DrawItem` (`RenderPass.cs:75-108`), `ShadowPass.DrawShadowCaster` (`ShadowPass.cs:101-140`), `SceneDepthPass.DrawItemDepth` (`SceneDepthPass.cs:88-128`).
- Preuve : les trois posent `SetVertexBuffer` et `Indices`, puis `if (item.SubMesh is { } sub) { for (passes) DrawIndexedPrimitives(..., sub.VertexOffset, sub.IndexStart, sub.PrimitiveCount) } else { IndexCount / 3 ... }`. Les deux derniers résolvent aussi le rasterizer et le sampler par la même chaîne `item.CompiledMaterial?.RasterizerState ?? item.Material.RasterizerState ?? RasterizerState.CullCounterClockwise` (`ShadowPass.cs:103-115`, `SceneDepthPass.cs:90-99`), déjà écrite dans `RenderStateCache.cs:65-66`.
- Ce qu'ils font en commun : la soumission d'un élément, entier ou sous-maillage, pour chaque passe du shader.
- Qui appelle : `OpaquePass`, `TransparentPass` ; `ShadowPass.Execute` ; `SceneDepthPass.Execute`.
- Systèmes qui en dépendent : S10.
- Piste : D14 se corrigerait à un seul endroit si la soumission était commune.
- Classement : code (même soumission de RenderItem écrite trois fois)

##### S10-X3 — Prise d'une cible dans le pool, avec tampon et compteur, écrite cinq fois
- Fichiers et symboles : `RenderPipeline.AcquireHdrTarget` (lignes 1083-1113), `AcquireSceneDepthTarget` (836-877), `AcquireSsaoTarget` (902-942), `AcquireFxaaTarget` (812-827), `BloomRenderer.AcquireTarget` (`BloomRenderer.cs:201-221`).
- Preuve : chacun fait `int countBefore = pool.TotalCount; ... pool.Acquire(...); _hdrLastUsedRender[(w, h, format, depth)] = _renderIndex; if (pool.TotalCount != countBefore) { ...Count++; Logs.WriteDebug(...) }`. Trois d'entre eux ajoutent une boucle de repli de format.
- Ce qu'ils font en commun : prendre une cible, la marquer pour `HdrTargetEviction`, compter sa création.
- Qui appelle : `Render`, `RenderHdrView`, `BeginSceneDepth`, `ApplySsao`, `BloomRenderer.Render`.
- Systèmes qui en dépendent : S10.
- Piste : la classification inverse, par format, dans `ReleaseUnusedHdrTargets` (lignes 1039-1075) dépend de ces cinq copies et le commentaire des lignes 1044-1047 admet qu'un atlas d'ombres de même clé serait mal compté.
- Classement : code (même prise de cible recopiée cinq fois)

##### S10-X4 — Quatre méthodes `Set…Effect` identiques
- Fichiers et symboles : `RenderPipeline.SetTonemapEffect`, `SetBloomEffect`, `SetFxaaEffect`, `SetSsaoEffect` (lignes 208-274).
- Preuve : même corps `ArgumentNullException.ThrowIfNull(effect); if (_x == null) { _x = new ShaderWrapper(effect); } else { _x.ReplaceEffect(effect); }`.
- Ce qu'ils font en commun : poser ou remplacer un effet intégré.
- Qui appelle : le jeu au chargement et `TryReloadBuiltInShader` (lignes 306-342).
- Systèmes qui en dépendent : S10, S12 (rechargement à chaud).
- Piste : doublon de forme, bas risque.
- Classement : code (quatre méthodes Set…Effect identiques)

##### S10-X6 — Insertion par score des lumières ponctuelles et spots écrite deux fois
- Fichiers et symboles : `LightingContext.InsertPointLight` (lignes 147-174) et `InsertSpotLight` (lignes 176-203) ; `AddPointLight` et `AddSpotLight` (lignes 86-117).
- Preuve : même corps, seul le tableau change (`PointLights`/`_pointLightScores` contre `SpotLights`/`_spotLightScores`).
- Ce qu'ils font en commun : garder les huit meilleures lumières locales, triées par score.
- Qui appelle : `LightComponent.AppendPointLight` et `AppendSpotLight` (`LightComponent.cs:189, 205`).
- Systèmes qui en dépendent : S10, les shaders éclairés (S12).
- Piste : doublon de forme, bas risque.
- Classement : code (même insertion par score écrite deux fois)

##### S10-X7 — Construction de la direction de la lumière recopiée dans `ShadowPass`
- Fichiers et symboles : `ShadowPass.BuildDirectionalShadowViewProjection` (lignes 308-322) et `BuildPerspectiveShadowViewProjection` (lignes 353-364).
- Preuve : le même bloc `if (direction.LengthSquared() <= 0.0001f) { direction = Vector3.Normalize(new Vector3(-0.5f, -1.0f, -0.5f)); } else { direction.Normalize(); }` et le même choix du vecteur haut `MathF.Abs(Vector3.Dot(direction, Vector3.Up)) > 0.99f ? Vector3.Forward : Vector3.Up`.
- Ce qu'ils font en commun : la base de la caméra de la lumière.
- Qui appelle : `ShadowPass.CreateDirectionalShadowLight` (lignes 243-264).
- Systèmes qui en dépendent : S10 et le shader de réception des ombres.
- Piste : doublon local, bas risque.
- Classement : code (même base de caméra lumière recopiée)

#### S11 — Environnement, ciel et lens flare

Audit : [retrodoc-review-environment-and-sky.md](retrodoc-review-environment-and-sky.md), partie 3.1.

##### S11-X3 — La boucle « six faces, un texel par direction » écrite quatre fois, avec quatre tables `Faces`
- Fichiers et symboles : `PanoramaEnvironmentGenerator.CreateCubemap` (lignes 168-193), `ProceduralSkyEnvironmentGenerator.BuildCubemap` (lignes 40-64), `PhysicalAtmosphereEnvironmentGenerator.BuildCubemap` (lignes 40-64) ; tableaux `Faces` identiques dans ces trois fichiers et dans `IblCubeGenerator.cs:53-61`.
- Preuve : les trois corps sont `new XnaTextureCube(..., SurfaceFormat.Vector4)`, puis `for face { new Vector4[size * size]; for y { faceV = 1 - 2(y + 0.5)/size; for x { faceU = ...; direction = GetDirectionForFace(...); pixels[i++] = <couleur>(direction) } } cubemap.SetData(face, pixels); }`. Seule la fonction de couleur change. Les deux générateurs procédural et atmosphère ont aussi le même `NormalizeCubemapSize`, la même `IsCubemapDisposed` et le même `GetOrCreateCubemap` (lignes 24-38 et 66-76 des deux fichiers).
- Ce qu'ils font en commun : construire un cube `Vector4` à partir d'une fonction direction vers couleur.
- Qui appelle : `EnvironmentResolver.Resolve` (lignes 40, 43, 46) et `ReflectionProbeResolver.ResolveCubemap` (ligne 112, panorama).
- Systèmes qui en dépendent : S11.
- Piste : doublon de forme ; un seul gabarit porterait aussi la correction de D5 (fermeture et tableau).
- Classement : code (même boucle de cube et tables recopiées)

##### S11-X4 — Deux caches d'asset par gestionnaire, de même structure
- Fichiers et symboles : `AcquiredAssetHandleCache<T>` (`AcquiredAssetHandleCache.cs:18-49`) et `GeneratedAssetHandleCache<T>` (`GeneratedAssetHandleCache.cs:22-76`).
- Preuve : les deux déclarent `ConditionalWeakTable<AssetContentManager, Dictionary<Guid, AssetHandle<T>>> HandlesByManager` et `ConditionalWeakTable<AssetContentManager, HashSet<Guid>> FailedIdsByManager`, avec `HasFailed` et `RememberFailure` identiques mot pour mot.
- Ce qu'ils font en commun : tenir une prise par identifiant et par gestionnaire pour toute la partie, et retenir les échecs.
- Qui appelle : A par `EnvironmentAssetLookup.TryLoadAsset` (assets du catalogue) ; B par les trois générateurs de cube (assets générés).
- Systèmes qui en dépendent : S11, gestion des assets.
- Piste : la seule différence est la reconstruction d'un cube périmé (`isStale`), absente de A : un cube du catalogue libéré par ailleurs serait rendu tel quel par `TryGetCached` (non vérifié, voir §6).
- Classement : code (deux caches génériques de même structure)

##### S11-X6 — Sérialisation de `Color` et de `Vector3` recopiée dans quatre fichiers ; normalisation non négative recopiée avec une règle différente
- Fichiers et symboles : `SaveColor` dans `WorldEnvironmentSettings.cs:303-312`, `ProceduralSkySettingsJsonSerializer.cs:64-73`, `PhysicalAtmosphereSettingsJsonSerializer.cs:119-128` ; `SaveVector3` dans `WorldEnvironmentSettings.cs:314-322`, `EnvironmentAssetJsonSerializer.cs:50-58`, `PhysicalAtmosphereSettingsJsonSerializer.cs:130-138` ; `EnvironmentLightingSanitizer.NormalizeNonNegative` (`EnvironmentLightingSanitizer.cs:20-28`) contre `NormalizeNonNegative` de `ColorPipelineSettings` et `ShadowSettings`.
- Preuve : corps identiques `new JObject { ["r"] = value.R, ["g"] = ..., ["b"] = ..., ["a"] = ... }` ; pour la normalisation, `if (float.IsNaN(value)) { return 0.0f; } return Math.Max(value, 0.0f);` ici, contre `if (float.IsNaN(value) || float.IsInfinity(value)) { return 0.0f; }` dans `ColorPipelineSettings` (citation de `retrodoc-review-render-pipeline.md` D6).
- Ce qu'ils font en commun : écrire un vecteur ou une couleur ; borner une valeur à zéro.
- Qui appelle : les `Save` des réglages ; les accesseurs `AmbientColor`, `AmbientIntensity`, `SpecularIntensity`.
- Systèmes qui en dépendent : S11, S10.
- Piste : la normalisation de l'environnement laisse passer `+Infinity`, celle du pipeline de couleur non. Étend `retrodoc-review-render-pipeline.md` C1.
- Classement : code (sérialisation et normalisation recopiées)

##### S11-X7 — Sauvegarde et restauration de l'état du GPU écrites à la main, trois appelants de plus
- Fichiers et symboles : `SkyCubemapRenderer.Draw` (lignes 53-56, 85-91), `IblCubeGenerator.StateScope` (lignes 333-371), `LensFlareRendererComponent.DrawQuerySquare` (lignes 292-325) et `DrawRegistered` (lignes 356-382).
- Preuve : chacun lit `BlendState`, `DepthStencilState`, `RasterizerState` (et `SamplerStates[0]`, sauf `DrawQuerySquare`), puis les remet ; `StateScope` ajoute les cibles et le viewport.
- Ce qu'ils font en commun : le même instantané que `retrodoc-review-render-pipeline.md` X1.
- Qui appelle : `SkyPass.Execute` ; `IblCache.Generate` ; `QuerySceneDepth` et `Flush`/`FlushPostTonemap`.
- Systèmes qui en dépendent : S10, S11.
- Piste : cité pour compléter X1 de S10, pas un doublon nouveau ; `SkyBackgroundViewPipeline` est le seul du système à ne pas le faire (D1).
- Classement : code (sauvegarde d'état GPU recopiée, complète S10-X1)

#### S12 — Matériaux et shaders

Audit : [retrodoc-review-materials-and-shaders.md](retrodoc-review-materials-and-shaders.md), partie 3.1.

##### S12-X1 — Ouverture d'un `.material` écrite deux fois
- Fichiers : `CasaEngine.Editor/GameEditor.cs:7544-7584` ; `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs:822-861`, `:495-545`
- Symboles : `GameEditor.TryLoadMaterialAsset`, `MaterialAssetInspectorPanel.TryLoadMaterialAsset`, `ResolveMaterialAsset`
- Preuve : mêmes étapes (chemin, lecture, `MaterialAssetJsonSerializer`, `catch` muet) dans les deux classes ; `ResolveMaterialAsset` relit le fichier de la même façon.
- Dépendants : éditeur de matériaux, commandes distantes `material.*`.
- Piste : une seule méthode de chargement d'éditeur qui journalise (voir D4).
- Classement : code (même ouverture de .material écrite deux fois)

##### S12-X4 — Noms de techniques LitForward et LitPbr codés à quatre endroits
- Fichiers : `ShaderVariantLibrary.cs:219-243` ; `LitPbrMaterial.cs` ; `LitDiffuseMaterial.cs` ; `StaticMeshRendererComponent.cs:241-258`
- Symboles : `ResolveLitPbrTechnique`, `ResolveLitForwardTechnique`, `LitPbrMaterial.GetTechniqueName`, `LitDiffuseMaterial.GetTechniqueName`, `ValidateLitPbrTechniques`
- Preuve : mêmes suffixes et noms composés dans chaque fichier ; la liste de validation est écrite en dur.
- Dépendants : S10 (pipeline), S13 (modèles).
- Piste : une table unique des techniques par effet, consommée aussi par la validation (lien avec D1 et D2).
- Classement : code (mêmes noms de techniques codés quatre fois)

##### S12-X5 — `CompiledMaterial` recopie les états de rendu de `MaterialBase`
- Fichiers : `CompiledMaterial.cs` ; `MaterialBase.cs` ; `MaterialCompiler.cs:62-78`
- Symboles : `MaterialCompiler.CompileBoth`
- Preuve : blend, depth, raster, sampler, transparence, queue, ombres existent sur les deux objets, produits ensemble par `CompileBoth`.
- Dépendants : S10 : D13 de `retrodoc-review-render-pipeline.md` (`item.Material.Queue` contre `item.Queue`).
- Piste : une seule source des états de rendu.
- Classement : code (états de rendu recopiés dans CompiledMaterial)

##### S12-X6 — Transparence déduite à trois endroits
- Fichiers : `MaterialRenderStateResolver.cs` ; `MaterialBase.cs` et `MaterialShaderCapabilities.cs` ; `MaterialInstancePropertyBlockMapper.cs:232`
- Symboles : `MaterialRenderStateResolver.Resolve` (`>= Transparent`), `MaterialBase.IsEffectivelyTransparent` (`DiffuseColor.A`, `BaseColor.A`, `Alpha`), `CanApplyUnlitAlphaOverride` (`Queue == RenderQueue.Transparent`)
- Preuve : la troisième comparaison est une égalité, les deux autres un seuil : `Overlay` diverge.
- Dépendants : S10.
- Piste : une seule règle, rattachée au D13 du pipeline.
- Classement : code (même règle de transparence à trois endroits)

#### S13 — Modèles 3D statiques et skinnés

Audit : [retrodoc-review-models.md](retrodoc-review-models.md), partie 3.1.

##### S13-X1 — Le test « est-ce un glTF » écrit quatre fois
- Fichiers et symboles : A = `ModelLoader.IsFileSupported` (`ModelLoader.cs:9-14`) ; B = `GltfRiggedModelReader.IsFileSupported` (`GltfRiggedModelReader.cs:64-69`) ; C = `AssimpToGltfConverter.RequiresConversion` (`AssimpToGltfConverter.cs:42-47`) ; D = `AssimpToGltfConverter.EnsureGltf` (365-370).
- Preuve : les quatre comparent `Path.GetExtension` à `.gltf` et `.glb` avec `OrdinalIgnoreCase`.
- Ce qu'ils font en commun : reconnaître un fichier que le lecteur SharpGLTF lit directement.
- Qui appelle : A, le gestionnaire d'assets (`AssetContentManager.cs:52`) ; B, `EditorAssetImportService.cs:404, 429` ; C, `EditorAssetImportService.cs:404` ; D, aucun appelant (D11).
- Systèmes qui en dépendent : S13, S09 (import).
- Piste : une seule fonction statique, à côté du lecteur.
- Classement : code (même test glTF écrit quatre fois)

##### S13-X2 — Les drapeaux d'un sous-maillage glTF stockés deux fois
- Fichiers et symboles : A = `RiggedModelMesh.IsDoubleSided`, `AlphaCutoff`, `UseNearestFiltering` (`RiggedModel.cs:1119-1134`) ; B = `RiggedModelMaterial.DoubleSided`, `AlphaMode`/`AlphaCutoff`, `BaseColorTexture.MinFilter`/`MagFilter` (`RiggedModelMaterial.cs:252-264`, 61-62).
- Preuve : `mesh.IsDoubleSided = mesh.ImportedMaterial.DoubleSided;` et `mesh.AlphaCutoff = … mesh.ImportedMaterial.AlphaCutoff` (`GltfRiggedModelReader.cs:601-604`) ; `IsNearestFilter` relit l'échantillonneur SharpGLTF (606-623) alors que `GltfRiggedMaterialReader` a déjà lu `MinFilter` et `MagFilter` (343-344).
- Ce qu'ils font en commun : la même information du matériau source.
- Qui lit A : `SkinnedMeshRendererComponent` (534, 546-547, 801-802, 896, 1011-1012), `RiggedModel.Draw`, `SkinnedMaterialCoverage.Resolve` (145, 151). Qui lit B : `SkinnedMaterialCoverage.Resolve` (152-157, 171, 191), `RiggedModelToStaticModelConverter`.
- Systèmes qui en dépendent : S13.
- Piste : `SkinnedMaterialCoverage.Resolve` lit déjà les deux (`imported?.AlphaCutoff ?? mesh.AlphaCutoff`, 191) ; une source suffirait.
- Classement : code (mêmes drapeaux stockés deux fois)

##### S13-X4 — La règle « même emplacement de matériau » écrite trois fois, avec une divergence
- Fichiers et symboles : A = `StaticModelMaterialSlots.FindMatchingOverride` (`StaticModelMaterialSlot.cs:108-137`) ; B = `StaticModelMaterialSlots.FindOrphanOverrides` (155-157) ; C = `StaticModelComponent.IsMatchingSlot` (`StaticModelComponent.cs:592-601`).
- Preuve : les trois comparent `SlotName` sans casse, puis `SlotIndex`.
- Divergence : A cherche d'abord un nom sur toute la liste, puis un index ; C accepte le premier qui correspond par l'un ou l'autre. `SetMaterialOverride` (C, 173-180) peut donc modifier une entrée trouvée par index alors que le rendu (A, via `StaticModelMaterialOverrideResolver.cs:121`) en lit une autre trouvée par nom. `RemoveDuplicateOverrides` (575-590) retire ensuite les autres entrées qui correspondent par C, ce qui limite le cas.
- Qui appelle A : `StaticModelMaterialOverrideResolver.ResolveSlot`, `StaticModelComponent` (100, 523, 564). B : `StaticModelComponent.GetOrphanMaterialOverrides`. C : `SetMaterialOverride`, `ClearMaterialOverride`, `RemoveDuplicateOverrides`.
- Systèmes qui en dépendent : S13, S12 (matériaux par emplacement), l'éditeur.
- Piste : C pourrait appeler A.
- Classement : code (même règle d'emplacement écrite trois fois)

##### S13-X5 — La libération des tampons d'un modèle statique écrite dans deux classes de l'éditeur
- Fichiers et symboles : A = `StaticModelAssetDocumentPanel.ReleaseModel` (`StaticModelAssetDocumentPanel.cs:562-571`) ; B = `MaterialPreviewViewport.Dispose` (`MaterialPreviewViewport.cs:93-97`).
- Preuve : les deux font `mesh.VertexBuffer?.Dispose(); mesh.IndexBuffer?.Dispose();` sur chaque maillage.
- Ce qu'ils font en commun : ce que `StaticModel.Dispose` ne fait pas (D5).
- Qui appelle A : `LoadAsset`, `Dispose` du panneau. B : la fermeture de l'aperçu de matériau.
- Systèmes qui en dépendent : l'éditeur (documents de modèle et de matériau).
- Piste : se réglerait avec D5.
- Classement : code (même libération recopiée dans deux classes)

##### S13-X6 — Le dessin d'un sous-maillage skinné écrit trois fois dans `SkinnedMeshRendererComponent`
- Fichiers et symboles : A = `DrawSceneDepthMesh` (579-648) ; B = `DrawRiggedMesh` (754-957) ; C = `DrawRiggedMeshShadowCaster` (984-1052).
- Preuve : les trois font `mesh.Initialize(context.Device, vertexDeclaration)`, `poseProvider.GetVertexBufferOverride(...) ?? mesh.VertexBuffer`, `world * poseProvider.GetMeshNodeTransform(mesh)`, le choix `BonesDualQuaternion` / `Bones`, puis la boucle des passes avec `DrawIndexedPrimitives(TriangleList, 0, 0, NumberOfVertices, 0, NumberOfIndices / 3)`.
- Ce qu'ils font en commun : la soumission d'un sous-maillage skinné avec sa palette.
- Qui appelle : A, `DrawSceneDepth` ; B, `DrawRiggedModel`, `DrawNearestLayerDepth`, `DrawTransparent` ; C, `DrawRiggedModelShadowCasters`.
- Systèmes qui en dépendent : S13, S10.
- Piste : même constat que `retrodoc-review-render-pipeline.md` X2 pour les passes statiques.

Doublon déjà consigné : les états de fusion additif et soustractif de `SkinnedMaterialCoverage` (18-39) et de `SpriteRendererComponent`, `retrodoc-review-sprites.md` X1.
- Classement : code (même soumission de sous-maillage écrite trois fois)

#### S14 — Animation squelettique

Audit : [retrodoc-review-skeletal-animation.md](retrodoc-review-skeletal-animation.md), partie 3.1.

##### S14-X1 — Fonctions de rotation recopiées dans les deux solveurs d'IK et ailleurs
- Fichiers et symboles :
  - A = `IkSolverTwoBone` : `ApplyModelSpaceRotation`, `CreateRotationBetweenVectors`, `ProjectOntoPlane`, `SafeNormalize`, `FindOrthogonal`, `IsIdentity` ;
  - B = `IkSolverLookAt` : les mêmes noms ;
  - C = « normaliser ou identité » : `AnimationController.NormalizeOrIdentity`, `SimpleBoneConstraintSolver.NormalizeRotation`, `IkSolverLookAt.NormalizeRotation`, `RetargetProcessor.NormalizeRotation`, `AnimationClipCompressor.NormalizeQuaternion`, `BoneTransform.GetNormalizedRotation`.
- Preuve :
  - `ApplyModelSpaceRotation` : `IkSolverTwoBone.cs:146-163` et `IkSolverLookAt.cs:77-93`, corps identiques ;
  - `IsIdentity` : `IkSolverTwoBone.cs:222-228` et `IkSolverLookAt.cs:179-185`, identiques ;
  - `SafeNormalize` et `FindOrthogonal` divergent par leurs valeurs de repli : `Vector3.UnitX` et l'axe `UnitX` d'abord dans `IkSolverTwoBone.cs:197-220` ; `Vector3.UnitZ` et l'axe `UnitY` d'abord dans `IkSolverLookAt.cs:147-170`.
- Ce qu'ils font en commun : appliquer un delta de rotation en espace modèle à une articulation locale, et les mêmes utilitaires de quaternion.
- Qui appelle A et B : `SkinnedMeshComponent.OnAnimationRuntimePosePostProcessing` (`SkinnedMeshComponent.cs:997, 1008`).
- Systèmes qui en dépendent : S14, S13 (composant).
- Piste : une classe d'outils de rotation interne au dossier.
- Classement : code (utilitaires de rotation recopiés)

##### S14-X2 — Ramener le temps dans le cycle et interpoler entre deux clés, écrit sept fois, avec deux divergences
- Fichiers et symboles :
  - A = `AnimationClipSampler.NormalizeClipTime`, `GetBlendFactor` ;
  - B = `MorphChannelSampler.NormalizeClipTime`, `GetBlendFactor` ;
  - C = `AnimationClipCompressor.GetBlendFactor` ;
  - D = `AnimationController.WrapTime` ;
  - E = `AnimationClipNode.Advance` ;
  - F = `SkinnedMeshAnimationRuntime.AnimationTimeSeconds` ;
  - G = `AnimationClipPreviewPanel.GetClipTimeSeconds`.
- Preuve : `AnimationClipSampler.cs:44-63, 179-188` ; `MorphChannelSampler.cs:70-89, 131-140` ; `AnimationClipCompressor.cs:309-318` ; `AnimationController.cs:996-1010` ; `AnimationClipNode.cs:31-37` ; `SkinnedMeshAnimationRuntime.cs:113-120` ; `AnimationClipPreviewPanel.cs:896-904`. Tous font `time % period`, puis `+ period` si le reste est négatif. A, B et C ont le même `GetBlendFactor`.
- Divergence : B et G bouclent sur une durée ; A, D, E et F sur `LoopPeriodSeconds` (D10, D19).
- Qui appelle A : `AnimationController`, `AnimationClipNode`. Qui appelle B : `SkinnedMeshAnimationRuntime.SampleMorphClip`. Qui appelle C : l'import de l'éditeur (`EditorAssetImportService.cs:566`). G : le panneau lui-même.
- Systèmes qui en dépendent : S14, l'éditeur.
- Piste : une fonction statique unique de temps de cycle, paramétrée par la période.
- Classement : code (même calcul de temps de cycle sept fois)

##### S14-X3 — Boucle « contrôleur, pose modèle, post-traitement, frame courante » recopiée dans `RiggedModel`
- Fichiers et symboles : A = `SkinnedMeshAnimationRuntime.Update` et `RefreshEvaluatedPose` ; B = `RiggedModel.Update`, branche `AnimationController != null` (S13).
- Preuve : `SkinnedMeshAnimationRuntime.cs:179-183, 376-391, 641-659`, et `RiggedModel.cs:286-315`. Les deux font `AnimationController.Update(elapsedTime)`, `ModelPose.UpdateFromLocalPose(LocalPose)`, `PosePostProcessing(LocalPose, ModelPose)`, puis le même calcul `CurrentFrame = secondsPerFrame > 0f ? (int)(CurrentAnimationFrameTime / secondsPerFrame) : 0`.
- Ce qu'ils font en commun : piloter un `AnimationController` et produire la pose de skinning.
- Qui appelle A : `SkinnedMeshComponent.Update` (`SkinnedMeshComponent.cs:398`). B : `RiggedModel.Update` (appelants non relus, S13).
- Systèmes qui en dépendent : S13, S14.
- Piste : `RiggedModel` garde aussi un ancien chemin par frames précalculées (`UpdateModelAnimations`, lignes 331-405) : à traiter avec S13.
- Classement : code (même boucle d'animation recopiée dans RiggedModel)

##### S14-X4 — Application du root motion écrite trois fois, de trois façons
- Fichiers et symboles :
  - A = `AnimationClipPreviewPanel.Update` ;
  - B = `AnimationBlendDemo.ConsumeRootMotionForShowcase` ;
  - C = `CharacterControllerRootMotionBridgeComponent.ApplyRootMotionDelta` (S06).
- Preuve :
  - A : `LocalPosition += Translation * LocalScale` sans rotation, puis `LocalOrientation * Rotation` (`AnimationClipPreviewPanel.cs:502-503`) ;
  - B : `Vector3.Transform(Translation * CharacterScale, orientation)`, puis `orientation * Rotation` (`AnimationBlendDemo.cs:576-578`) ;
  - C : `_controller.Move(rootMotionDelta.Translation)` sans rotation, puis `rootMotionDelta.Rotation * Orientation`, dans l'ordre inverse (`CharacterControllerRootMotionBridgeComponent.cs:88, 93`).
- Ce qu'ils font en commun : consommer `ConsumeRootMotionDelta` et déplacer l'entité.
- Qui appelle : A, la boucle de l'éditeur ; B, la démo ; C, son propre `Update` (ligne 68).
- Systèmes qui en dépendent : l'éditeur, les démos, S06.
- Piste : D4 pour A. Pour C, la revue S06 (`docs/audits/retrodoc-review-character-motion.md`, D1) traite `Move`, pas l'absence de rotation du delta : à signaler à l'auteur.
- Classement : code (même application du root motion écrite trois fois)

##### S14-X6 — Validation de chaîne hanche, genou, cheville écrite deux fois
- Fichiers et symboles : A = `FootLockFoot.Validate` ; B = `IkSolverTwoBone.ValidateConstraint`.
- Preuve : `FootLockFoot.cs:56-61` et `IkSolverTwoBone.cs:112-117`, même test `midParentIndex != Root || endParentIndex != Mid`.
- Qui appelle A : le constructeur de `FootLockController` (ligne 74). Qui appelle B : `IkSolverTwoBone.Solve`, à chaque résolution (ligne 28).
- Systèmes qui en dépendent : S14.
- Piste : faible ; B tourne à chaque frame et par contrainte.
- Classement : code (même validation de chaîne écrite deux fois)

#### S15 — Sprites

Audit : [retrodoc-review-sprites.md](retrodoc-review-sprites.md), partie 3.1.

##### S15-X1 — États de fusion additif et soustractif définis deux fois
- Fichiers et symboles :
  - A = `SpriteRendererComponent.AdditiveBlendState` et `SubtractiveBlendState` ;
  - B = `SkinnedMaterialCoverage.AdditiveBlendState` et `SubtractiveBlendState`.
- Preuve : `SpriteRendererComponent.cs:136-156`, `SkinnedMaterialCoverage.cs:18-39`. Les valeurs sont identiques (Add ou ReverseSubtract, One/One, alpha Add/Zero/One), avec le même commentaire sur ReverseSubtract.
- Ce qu'ils font en commun : les mêmes deux états de fusion « PSX ».
- Qui appelle A : `SpriteRendererComponent.GetBlendState` (lignes 442-443). Qui appelle B : `SkinnedMaterialCoverage` (lignes 77-78), atteint par `SkinnedMeshRendererComponent` et `RiggedModel` via `Resolve`.
- Systèmes qui en dépendent : S15, les maillages skinnés (S13 ou S18).
- Piste : une seule source pour les états de fusion de `SpriteBlendMode` / `RiggedMaterialBlendMode`.
- Classement : code (mêmes états de fusion définis deux fois)

##### S15-X2 — Logique de pixel triplée dans les shaders de sprite
- Fichiers et symboles : A = `SpriteBatch.fx` PS, B = `PsxQuad.fx` PS, C = `ScreenTexelSprite.fx` PS.
- Preuve : `SpriteBatch.fx:53-65`, `PsxQuad.fx:80-91`, `ScreenTexelSprite.fx:85-96`. Les trois font `if (sampled.a <= AlphaWindow.x || sampled.a > AlphaWindow.y) discard;`, puis `* Color`, puis un rejet à `0.01f`, puis `DecodeColor4`.
- Ce qu'ils font en commun : la fenêtre d'alpha de P1, le seuil de rejet et le décodage de couleur. Seul le choix du texel diffère.
- Qui appelle A, B, C : `SpriteRendererComponent.Draw` (respectivement `_effect`, `GetPsxQuadEffect`, `GetScreenTexelEffect`).
- Systèmes qui en dépendent : S15, et S16 par P3.
- Piste : une fonction commune dans un `.fxh`.
- Classement : code (même logique de pixel dans trois shaders)

##### S15-X3 — Placement d'une collision de sprite écrit quatre fois, avec une divergence
- Fichiers et symboles :
  - A = `SpriteCollisionHelper.UpdateBodyTransformation` ;
  - B = `SpriteRendererComponent.DrawCollision` ;
  - C = `Renderer2DComponent.DrawCollision` ;
  - D = `EditorSpriteOverlayRenderer.DrawRectangle` et `DrawCircle`.
- Preuve :
  - A : `SpriteCollisionHelper.cs:34-36`, `(LocalPosition - origin + half) * scale` ;
  - B : `SpriteRendererComponent.cs:1064-1070` ;
  - C : `Renderer2DComponent.cs:443`, `position + LocalPosition * scale` (repère y vers le bas) ;
  - D : `EditorSpriteOverlayRenderer.cs:122-123, 157-159`.
- Ce qu'ils font en commun : le passage du repère local du sprite au monde pour un volume `Collision2d`. Le cercle de D diverge de A (D1).
- Qui appelle A : `StaticSpriteComponent.Update` et `AddCollisions` (lignes 336, 611). B : les surcharges `DrawSprite` et `DrawCollisions`. C : `Renderer2DComponent.DrawSprite[1]` uniquement, sans appelant externe. D : `SpritePreviewViewport.DrawSpriteOverlay`.
- Systèmes qui en dépendent : S15, la physique (S05), l'éditeur.
- Piste : un calcul de pose unique dans `SpriteCollisionHelper`, réutilisé par les trois dessins.
- Classement : code (même placement de collision écrit quatre fois)

##### S15-X5 — Calcul de la coordonnée de tri 2D recopié dans `TileMapComponent`
- Fichiers et symboles :
  - A = `DepthSortable2DComponent.ComputeSortCoordinate` / `SortPrecision` ;
  - B = `TileMapComponent.ComputeDynamicSortedTileSortCoordinate` / `DynamicSortedTileSortPrecision` (S17).
- Preuve : `DepthSortable2DComponent.cs:13, 101-113, 131-132`, et `TileMapComponent.cs:712, 742-748`. Le commentaire de B dit « matching DepthSortable2DComponent's … formulas exactly ».
- Ce qu'ils font en commun : `Round(±Y × 100)` selon `DepthSortMode2D`.
- Divergence : pour `DepthSortMode2D.None`, A rend 0 (ligne 105) et B rend `-Y × 100`, alors que le commentaire de B (ligne 738) affirme suivre A.
- Qui appelle A : `StaticSpriteComponent.Submit` (ligne 374), `AnimatedSpriteComponent.BuildComposedAnimationBaseSortKey` (ligne 607). Qui appelle B : `TileMapComponent.BuildDynamicSortedTileKey`.
- Systèmes qui en dépendent : S15, S16, S17.
- Piste : exposer le calcul de A en statique.
- Classement : code (même coordonnée de tri recopiée)

##### S15-X6 — Scène d'aperçu et mise en cache de l'asset dupliquées dans l'éditeur
- Fichiers et symboles :
  - A = `SpritePreviewViewport.EnsurePreviewSceneCreated` et `SpriteAssetInspectorPanel.CacheLoadedSpriteAsset` ;
  - B = `SpriteSceneThumbnailRenderer.EnsurePreviewSceneCreated` et `CacheSpriteAsset`.
- Preuve : `SpritePreviewViewport.cs:191-209` contre `SpriteSceneThumbnailRenderer.cs:215-233` (même entité et même `EditorSpritePreviewComponent` en composant racine), et `SpriteAssetInspectorPanel.cs:603-626` contre `SpriteSceneThumbnailRenderer.cs:280-294` (même `AssetCatalog` puis `Replace`).
- Ce qu'ils font en commun : bâtir le monde d'aperçu d'un sprite et pousser l'instance dans le gestionnaire d'assets.
- Qui appelle A : `SpriteAssetInspectorPanel` (`CreateDocumentContent`, `LoadAsset`, `RefreshPreviewState`). Qui appelle B : `SpriteSceneThumbnailRenderer.StartNextRequest`.
- Systèmes qui en dépendent : l'éditeur (navigateur de contenu, document sprite).
- Piste : un helper partagé. Lié à D17.
- Classement : code (même scène d'aperçu recopiée dans l'éditeur)

##### S15-X7 — Répartition PSX en deux entrées écrite trois fois dans `SpriteRendererComponent`
- Fichiers et symboles : A = `DrawSprite(Sprite, …, SpritePsxSemiTransparency)`, B = `DrawPsxQuadCore`, C = `DrawSprite(Texture2D, …, SpritePsxSemiTransparency)` (interne).
- Preuve : `SpriteRendererComponent.cs:808-836`, `879-903`, `1200-1218`. Les trois font `var stpColor = psxSemiTransparency == SpritePsxSemiTransparency.Mode3 ? Mode3FrontColor : color;`, puis une entrée opaque `(0.75 ; 1]` et une entrée STP `(0.25 ; 0.75]` avec `GetPsxBlendMode`.
- Ce qu'ils font en commun : la règle de P1.
- Qui appelle A : `AnimatedSpriteComponent` (S16). Qui appelle B : `AnimatedSpriteComponent`, `EffectQuadComponent`. Qui appelle C : `ScrollingLayerComponent`, `CellularLayerComponent` (S18, d'après la doc et les commentaires ; appels non relus).
- Systèmes qui en dépendent : S16, S18.
- Piste : une seule fonction de répartition, paramétrée par la façon de mettre une entrée en file.
- Classement : code (même répartition PSX écrite trois fois)

#### S16 — Animation 2D

Audit : [retrodoc-review-animation2d.md](retrodoc-review-animation2d.md), partie 3.1.

##### S16-X1 — L'aperçu de l'éditeur refait l'avance Once/Loop du sampler, avec une autre règle de fin
- Fichiers : `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:1120-1143` ; `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs:59-133`
- Symboles : `Animation2dAssetInspectorPanel.AdvancePreviewTime` ; `Animation2dCompositionSampler.Update` / `UpdateLooping`
- Preuve : `if (nextTimeSeconds >= _previewDurationSeconds) { if (_isPreviewLooping) { nextTimeSeconds %= _previewDurationSeconds; } else { ... SetPreviewPlaying(false); } }` (1129-1139), puis `SeekCurrentAnimation` (3199) ; le sampler borne avec `>` (77).
- Commun : avance du temps, bouclage modulo la durée, arrêt en fin de clip `Once`.
- Appelants : `AdvancePreviewTime` par `Animation2dAssetInspectorPanel.Update` (472) ; le sampler par `AnimatedSpriteComponent.Update` (237).
- Systèmes qui en dépendent : l'aperçu de l'éditeur (passé par `Seek`, il ne déclenche aucun événement).
- Piste : la différence `>=` / `>` est celle de D2.
- Classement : code (avance Once/Loop recopiée dans l'aperçu)

##### S16-X2 — Deux sérialisations JSON d'`Animation2dData`, qui divergent
- Fichiers : `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:3368-3455` ; `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:194-400`
- Symboles : `Animation2dAssetInspectorPanel.SerializeAnimationData`, `SerializeAnimationTrack`, `AddCornersKeyframes` ; `EditorAssetJsonSerializer.SaveAnimation2dData`, `SaveAnimation2dTrackData`, `AddCornersKeyframes`
- Preuve : le snapshot écrit `lane_id` (3441) mais pas `collision_keyframes` ; la sauvegarde écrit `collision_keyframes` (239-248) mais pas `lane_id` (289-295).
- Commun : mêmes clés pour l'en-tête, les parties, les pistes, les sept tableaux de keyframes et les événements.
- Appelants : le snapshot par `CaptureHistorySnapshot` (3299) ; la sauvegarde par `EditorAssetWriterService.SaveAsset` (`Animation2dAssetInspectorPanel.cs:438`).
- Systèmes qui en dépendent : l'historique de l'éditeur, la sauvegarde.
- Piste : cause de D1 et de D12.
- Classement : code (même sérialisation écrite deux fois, divergente)

##### S16-X3 — `Animation2dInspectorView` et `Animation2dTimelinePanel` ont le même corps
- Fichiers : `CasaEngine.Editor/Controls/Animation2dInspectorView.cs`, `CasaEngine.Editor/Controls/Animation2dTimelinePanel.cs`
- Symboles : `SetInspectorPanel`, `CreateContent`, `RefreshContent` des deux classes
- Preuve : les deux fichiers ont 64 lignes ; seuls diffèrent le texte vide (« No Animation2D selected. » / « No Animation2D timeline available. ») et l'appel final (`CreateInspectorContent()` / `CreateTimelineContent()`).
- Commun : un hôte qui affiche le contenu du panneau Animation2D actif.
- Appelants : `GameEditor.cs:2023-2025` et `2031-2033`.
- Systèmes qui en dépendent : la mise en page des panneaux de l'éditeur.
- Piste : aucune différence de comportement constatée.
- Classement : code (deux classes au corps identique)

##### S16-X4 — Le tri des keyframes de collision est fait deux fois
- Fichiers : `CasaEngine/Framework/Assets/Animations/Animation2dData.cs:349-352` ; `Animation2dCompositionAdapter.cs:22-32`
- Symboles : `Animation2dData.SortCollisionKeyframesByTime` ; `Animation2dCompositionAdapter.CopyCollisionKeyframes`
- Preuve : `CollisionKeyframes.Sort(static (left, right) => left.TimeSeconds.CompareTo(right.TimeSeconds));` (351) ; `copy.Sort(static (left, right) => left.TimeSeconds.CompareTo(right.TimeSeconds));` (30).
- Commun : même comparaison par temps.
- Appelants : `Animation2dData.Load` (284) ; `Animation2dCompositionAdapter.Create` (19).
- Systèmes qui en dépendent : la timeline de collision du composant.
- Piste : le second tri couvre les données construites par code ; `docs/engine/animation2d-composed-format-v1.md:191-192` le documente.
- Classement : code (même tri fait deux fois)

##### S16-X5 — Six copies de la même évaluation par palier et six de la même lecture de dernier temps
- Fichiers : `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs:285-397` ; `Animation2dData.cs:319-347` ; `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:1012-1034`
- Symboles : `TryEvaluateGuid`, `TryEvaluateVector2`, `TryEvaluateBool`, `TryEvaluateFloat`, `TryEvaluateCorners`, `TryEvaluateInt` ; `GetLast*KeyframeTime` ; `Sort*Keyframes`
- Preuve : même boucle `if (keyframe.TimeSeconds > sampleTime) { break; } value = keyframe.Value; hasValue = true;` dans chaque `TryEvaluate*` ; même expression `keyframes[^1].TimeSeconds` dans chaque `GetLast*`.
- Commun : un traitement par type de keyframe, les types n'ayant pas d'interface commune de temps.
- Appelants : `ApplyTrack` ; `GetDurationSeconds` ; l'éditeur.
- Systèmes qui en dépendent : tout le système.
- Piste : D6 touche les six `GetLast*` et les six `TryEvaluate*` à la fois.
- Classement : code (six copies de l'évaluation par palier)

#### S17 — Cartes de tuiles

Audit : [retrodoc-review-tilemaps.md](retrodoc-review-tilemaps.md), partie 3.1.

##### S17-X1 — Avance des frames d'une tuile animée écrite deux fois
- Fichiers et symboles : A = `AnimatedTile.Update` (`AnimatedTile.cs:40-57`) ; B = `TileMapEditorPanel.AnimatedCellState.Update` / `ResolveCurrentSourceRectangle` (`TileMapEditorPanel.cs:44-90`).
- Preuve : A : `_elapsedFrameMilliseconds += elapsedTime * 1000f; while (_elapsedFrameMilliseconds >= _frameDurations[_currentFrameIndex])` ; B : `_elapsedMilliseconds += elapsedSeconds * 1000f; while (_elapsedMilliseconds >= GetCurrentDuration())`. Les deux retombent sur `Location` quand le `tile_id` de frame est inconnu (`AnimatedTile.cs:32-34`, `TileMapEditorPanel.cs:87-89`).
- Ce qu'ils font en commun : durées en millisecondes bornées à 1, avance en boucle, résolution du rectangle par `TryGetTileSourceRectangle`.
- Qui appelle A : `TileMapComponent.Update` (328). Qui appelle B : `TileMapEditorPanel.Update` (271).
- Systèmes qui en dépendent : S17 (runtime et éditeur).
- Piste : l'éditeur pourrait instancier des `AnimatedTile` sans renderer, comme le fait déjà `CreateOverlayTile` (1270-1274).
- Classement : code (même avance de frames écrite deux fois)

##### S17-X2 — Conversion des drapeaux de cellule en `SpriteEffects` écrite quatre fois
- Fichiers et symboles : `StaticTile.GetSpriteEffects` (`StaticTile.cs:74-88`), `AnimatedTile.GetSpriteEffects` (`AnimatedTile.cs:116-130`), `TileMapComponent.GetTileSpriteEffects` (`TileMapComponent.cs:691-705`), `TileMapEditorPanel.GetSpriteEffects` (`TileMapEditorPanel.cs:1006-1020`).
- Preuve : les quatre corps sont identiques (`FlipHorizontal` vers `FlipHorizontally`, `FlipVertical` vers `FlipVertically`). Le commentaire de `TileMapComponent.cs:688-690` le dit : « Same flags-to-effects mapping StaticTile/AnimatedTile use ».
- Ce qu'ils font en commun : voir la preuve. `AddStaticTileQuad` fait la même chose en permutant les UV (1779-1787).
- Qui appelle : les `Draw` de `StaticTile` et `AnimatedTile`, `DrawDynamicSortedLayerTiles` (682), `DrawTileLayers` de l'éditeur (654).
- Systèmes qui en dépendent : S17.
- Piste : une méthode statique sur `TileCellFlags`. Lié à D6 (le diagonal manque aux cinq endroits).
- Classement : code (même conversion de drapeaux écrite quatre fois)

##### S17-X3 — Création d'un corps de tuile écrite deux fois
- Fichiers et symboles : A = `CreateCollisionObject(int, Rectangle, TileCollisionType)` (`TileMapComponent.cs:1288-1329`) ; B = `CreateCollisionObject(int, int, int, Collision2d, TileCollisionType)` (`TileMapComponent.cs:1346-1388`).
- Preuve : lignes 1310-1328 et 1369-1387 identiques, commentaire « A trigger tile is a static sensor » compris.
- Ce qu'ils font en commun : choisir capteur ou statique selon `TileCollisionType`, appeler `AddStaticObject`, enregistrer le corps et son `TileCollisionManager`.
- Qui appelle A : `RebuildCollisionChunkForType` (1600, rectangles fusionnés). Qui appelle B : `RebuildCollisionChunkForType` (1583, volume propre de la tuile).
- Systèmes qui en dépendent : S17, S05 (physique).
- Piste : un seul helper qui reçoit la position et la taille.
- Classement : code (même création de corps écrite deux fois)

##### S17-X4 — Lecture TMX et lecture JSON écrites en parallèle dans l'importeur
- Fichiers et symboles : `ImportTmx` / `ImportJson` (`TiledMapImporter.cs:46-113` / `140-229`), `ReadTilesetReference` / `ReadTilesetJsonObject` (256-324 / 414-469), `ReadTileAnimations` / `ReadTileAnimationsJson` (562-595 / 597-656), `ReadTileCollisionShapes` / `ReadTileCollisionShapesJson` (734-781 / 783-843), `ReadObjectLayer` / `ReadObjectLayerJson` (658-675 / 677-704), `ReadLayerTiles` / `ReadLayerTilesJson` (845-897 / 899-940).
- Preuve : le calcul de `columns` et `tileCount` est le même aux lignes 290-303 et 435-448 ; les messages d'avertissement sont identiques (581 et 642, 754 et 816, 767 et 829).
- Ce qu'ils font en commun : toute la validation et la construction du modèle d'import ; seule la lecture des attributs diffère.
- Qui appelle : `Import` (`.tmx`) pour les uns, `ImportTmj` et `ImportJson` (ADR-0085) pour les autres.
- Systèmes qui en dépendent : S17, S09 (import d'assets).
- Piste : séparer la lecture du format de la construction du modèle. Une divergence future entre les deux est le risque.
- Classement : code (validation et construction recopiées par format)

##### S17-X5 — Chargement des tilesets et de leurs textures écrit deux fois
- Fichiers et symboles : A = `TileMapComponent.LoadTileSets` (`TileMapComponent.cs:1122-1157`) ; B = `TileMapEditorPanel.LoadTileSets` (`TileMapEditorPanel.cs:460-484`).
- Preuve : les deux font `Acquire<TileSetData>` puis `Acquire<Texture>(tileSetData.SpriteSheetAssetId)` et `texture.Load(...)`.
- Divergence : A refuse des tailles de tuile différentes (1137-1140) ; B ne le fait pas mais refuse une texture sans ressource (476-479), ce que A ne fait pas.
- Qui appelle A : `InitializeWithWorld` (256). Qui appelle B : `TileMapEditorPanel.LoadAsset` (247).
- Systèmes qui en dépendent : S17 (runtime et éditeur).
- Piste : un helper commun qui porte les deux contrôles.
- Classement : code (même chargement de tilesets écrit deux fois)

##### S17-X6 — Index de cellule calculé par deux types
- Fichiers et symboles : A = `TileMapData.IsInside` / `GetTileIndex` (`TileMapData.cs:69-82`) ; B = `TileMapLayerData.IsInside` / `GetTileIndex(x, y, mapWidth, mapHeight)` (`TileMapLayerData.cs:172-185`).
- Preuve : même formule `x + y * width`, même message d'exception.
- Qui appelle A : `TileMapComponent` (908, 932, 1181, 1462, 1467, 1489, 1520) et `TileMapData` lui-même. Qui appelle B : personne hors de `TileMapLayerData` (`rg`).
- Systèmes qui en dépendent : S17.
- Piste : B est mort (D11).

Le doublon « coordonnée de tri 2D recopiée dans `TileMapComponent` » est déjà consigné par X5 de `retrodoc-review-sprites.md`, avec sa divergence sur `DepthSortMode2D.None`. Relu ici (`TileMapComponent.cs:735-748`), il n'est pas réécrit.
- Classement : code (même index de cellule calculé par deux types)

#### S18 — Couches de fond 2D et effets d'écran

Audit : [retrodoc-review-backdrop-layers-and-screen-effects.md](retrodoc-review-backdrop-layers-and-screen-effects.md), partie 3.1.

##### S18-X1 — Résolution du rectangle de ciseau recopiée quatre fois
- Fichiers : `ScrollingLayerComponent.cs:336-359` ; `CellularLayerComponent.cs:278-301` ; `EffectQuadComponent.cs:287-309` ; `ScreenEffectComponent.cs:274-289`
- Symboles : `ResolveScissorRectangle` (quatre méthodes privées)
- Preuve : les trois premières sont identiques au commentaire près (« Same guard as ... ») ; la quatrième prend la taille en paramètre et se complète de `ResolveOverlayScissor` (271-272).
- Ce qu'ils font en commun : lire le ciseau du device sous `try/catch`, sinon un rectangle de la taille de l'écran.
- Qui appelle : chaque `Update` du composant.
- Systèmes qui en dépendent : S18.
- Piste : D4 et D5 se corrigeraient à un seul endroit ; la correction faite pour le voile ne s'est pas propagée aux trois copies.
- Classement : code (même méthode privée recopiée quatre fois)

##### S18-X2 — Résolution de textures par prises comptées écrite trois fois, avec divergences
- Fichiers : `ScrollingLayerComponent.cs:84-165` ; `CellularLayerComponent.cs:112-175` ; `EffectQuadComponent.cs:172-240`
- Symboles : `ResolveTextures`, `LoadTexture`, `ReleaseLayerTextureHandles` / `ReleaseTextureHandles`
- Preuve : même `LoadTexture` (`Acquire<CasaEngineTexture>(id); _...Handles.Add(handle); handle.Asset.Load(...)`), même libération en boucle. Divergences : seul `EffectQuadComponent` attrape les exceptions du chargeur (192-199), enregistre la version résolue (212) et ne recharge pas une ressource déjà chargée (`if (handle.Asset.Resource == null)`, 224-227).
- Ce qu'ils font en commun : résoudre des ids de texture à chaque changement de version, garder les prises, les rendre à la résolution suivante.
- Qui appelle : `Update` de chaque composant ; les tests ; `ResolveTextures` est public.
- Systèmes qui en dépendent : S18 ; S05 (prises comptées, ADR-0037).
- Piste : D1 et D6 sont les divergences qu'ADR-0071 a corrigées dans la seule copie la plus récente.
- Classement : code (même résolution de textures écrite trois fois)

##### S18-X3 — Pixel blanc 1 x 1 créé deux fois
- Fichiers : `ScrollingLayerComponent.cs:361-386` ; `ScreenEffectComponent.cs:356-384`
- Symboles : `GetOrCreateWhiteTexture`, `GetOrCreatePixelTexture`
- Preuve : les deux font `new Texture2D(graphicsDevice, 1, 1, false, SurfaceFormat.Color); ... SetData(new[] { Color.White });` sous le même `try/catch`.
- Ce qu'ils font en commun : un quad de couleur plein écran à partir d'un pixel blanc.
- Qui appelle : `ScrollingLayerComponent.Submit` (teinte) ; `ScreenEffectComponent.SubmitOverlay`.
- Systèmes qui en dépendent : S18.
- Piste : voir C2.
- Classement : code (même pixel blanc créé deux fois)

##### S18-X4 — Deux services de couches au même contrat et à la même cadence V
- Fichiers : `ScrollingLayerService.cs:107-195, 213-224` ; `CellularLayerService.cs:161-251, 258-268`
- Symboles : `SetLayerActive`, `IsLayerActive`, `SetFrame`, `Clear`, `Advance`, `ResetLayerRuntimeState`, `LayersVersion`, `FramesPushed`, `HasPendingFrame`, `CameraTarget`
- Preuve : même boucle `layer.AnimFrameTimer++; if (layer.AnimFrameTimer > definition.AnimTimer) { layer.AnimFrameCounter++; if (... >= ...) ...= 0; layer.AnimFrameTimer = 0; }` ; mêmes champs de contrat de poussée. `CellularLayerService.cs:12-14` : « a parallel pair, not an extension ».
- Ce qu'ils font en commun : poussée par frame, consommation par tick, gel par identifiant, version des couches.
- Qui appelle : `ScrollingLayerComponent.Update`, `CellularLayerComponent.Update` ; la DLL de jeu ; `Layers2dDemo`.
- Systèmes qui en dépendent : S18.
- Piste : la séparation est voulue (plan E9d, D3) et les règles de période diffèrent exprès (`CellularCellDefinition.cs:48-52`, « do not unify the two ») ; seul le contrat de poussée est commun.
- Classement : code (contrat de poussée recopié ; séparation voulue des services)

##### S18-X5 — Copie opaque d'une cible entière par `SpriteBatch` écrite cinq fois
- Fichiers : `FrameRetention.cs:119-124` ; `ScreenFeedbackPass.cs:192-197` ; `FrozenFrameComponent.cs:90-93` ; `RenderPipeline.cs:629-633, 756-759`
- Symboles : `FrameRetention.CopyRetainedToCaptured`, `ScreenFeedbackPass.CopyOutputTo`, `FrozenFrameComponent.Draw`, `RenderPipeline.Render`, `RenderPipeline.PresentWithWindowFeedback`
- Preuve : chacun fait `spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.PointClamp (ou null), DepthStencilState.None, RasterizerState.CullNone); spriteBatch.Draw(source, new Rectangle(0, 0, w, h), Color.White); spriteBatch.End();`.
- Ce qu'ils font en commun : poser une image entière, sans mélange, sans profondeur, dans la cible courante.
- Qui appelle : `RenderPipeline.Render` (trois) ; `DefaultUICompositionService.Compose` (trame figée).
- Systèmes qui en dépendent : S18, S10.
- Piste : seule la copie de `FrozenFrameComponent` ne remet pas l'état (D7).
- Classement : code (même copie opaque écrite cinq fois)

##### S18-X6 — Choix entre mode PSX et `Blend` écrit deux fois dans chaque `Submit` de couche
- Fichiers : `ScrollingLayerComponent.cs:261-291` ; `CellularLayerComponent.cs:243-273`
- Symboles : `ScrollingLayerComponent.Submit`, `CellularLayerComponent.Submit`
- Preuve : `if (definition.PsxSemiTransparency != SpritePsxSemiTransparency.None) { renderer.DrawSprite(..., definition.PsxSemiTransparency); continue; } renderer.DrawSprite(..., definition.Blend);`, les onze premiers arguments identiques.
- Ce qu'ils font en commun : le même aiguillage, nécessaire parce que la surcharge à mode du renderer met en file, pour `None`, « one opaque entry on the neutral window, like the overload without a mode » (`SpriteRendererComponent.cs:1192-1208`) et ignore donc `Blend`.
- Qui appelle : `Update` des deux composants.
- Systèmes qui en dépendent : S18, S07.
- Piste : rejoint `retrodoc-review-sprites.md` X7 (répartition PSX écrite trois fois dans le renderer) ; une surcharge qui prendrait le mode et le `Blend` ensemble supprimerait les deux copies.
- Classement : code (même aiguillage recopié dans deux Submit)

#### S19 — Particules

Audit : [retrodoc-review-particles.md](retrodoc-review-particles.md), partie 3.1.

##### S19-X1 — Trois chemins de lecture d'un `.particle`, avec trois traitements d'erreur
- Fichiers : `CasaEngine/Framework/Assets/Loaders/ParticleEffectAssetLoader.cs`, `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`, `CasaEngine.Editor/ContentBrowser/Services/ParticleSceneThumbnailRenderer.cs`
- Symboles : A = `ParticleEffectAssetLoader.LoadAsset` ; B = `ParticleAssetInspectorPanel.TryLoadAsset` ; C = `ParticleSceneThumbnailRenderer.TryLoadParticleAsset`
- Preuve : A : `var jsonDocument = JObject.Parse(File.ReadAllText(fileName)); var asset = new ParticleEffectAsset(); asset.Load(jsonDocument);` avec `catch` qui journalise (`ParticleEffectAssetLoader.cs:16-23`) ; B : `JObject.Parse(File.ReadAllText(fullPath))`, `particleAsset.Load(document)`, `catch { return false; }` (`ParticleAssetInspectorPanel.cs:405-432`) ; C : `JObject.Parse(File.ReadAllText(path))`, `asset.Load(node)`, `Validate`, `catch { return null; }` (`ParticleSceneThumbnailRenderer.cs:315-327`).
- Faits : même lecture ; B exige `emitters` et résout l'id par le catalogue, C valide, A ni l'un ni l'autre ; seul A journalise. Qui appelle A : `AssetContentManager.LoadNew` (via le registre ; `AssetContentManager.cs:233`). B : `GameEditor.TryOpenParticleAsset` (`GameEditor.cs:6172`) et `ReloadFromDisk` (`ParticleAssetInspectorPanel.cs:249`). C : la file de vignettes (appelant interne non relu). La ressemblance de A avec `AssetLoader<T>` est déjà consignée (`retrodoc-review-assets.md`, X4).
- Systèmes qui en dépendent : S19, S09 (assets), S31 (Content Browser).
- Piste : un seul point de lecture qui rend l'asset ou des erreurs avec contexte (D2, D4, D5).
- Classement : code (même lecture de .particle écrite trois fois)

##### S19-X2 — `NormalizeOrFallback` recopiée à l'identique
- Fichiers : `CasaEngine/Framework/Particles/Runtime/ParticleShapeSampler.cs`, `CasaEngine/Framework/Particles/Runtime/ParticleRuntimeModuleInterfaces.cs`
- Symboles : `ParticleShapeSampler.NormalizeOrFallback` ; `FixedParticleEmitterRuntimeModules.NormalizeOrFallback`
- Preuve : `ParticleShapeSampler.cs:123-132` et `ParticleRuntimeModuleInterfaces.cs:98-107` : même corps (`float lengthSquared = value.LengthSquared(); if (lengthSquared <= ...) { return fallback; } return value / MathF.Sqrt(lengthSquared);`), seuil `Epsilon = 0.000001f` contre littéral `0.000001f`.
- Faits : appelée par les échantillonneurs de forme (lignes 48, 61, 112) et par `Initialize` (ligne 38).
- Systèmes qui en dépendent : S19.
- Piste : une seule aide privée partagée.
- Classement : code (même aide recopiée à l'identique)

##### S19-X3 — Trois fois la même interpolation linéaire par clés
- Fichiers : `CasaEngine/Framework/Particles/Authoring/FloatCurve.cs`, `CasaEngine/Framework/Particles/Authoring/ColorGradient.cs`
- Symboles : `FloatCurve.Evaluate` ; `ColorGradient.EvaluateColor` ; `ColorGradient.EvaluateAlpha`
- Preuve : `FloatCurve.cs:65-107`, `ColorGradient.cs:233-274` et `276-312` : même structure (première clé, dernière clé, boucle `for` avec `previousKey`, `segmentLength <= 0.0f`, `segmentT`), seul le type interpolé change ; `Clamp01` est aussi recopiée (`FloatCurve.cs:203-216`, `ColorGradient.cs:357-370`, et deux variantes sans test NaN dans `FloatCurveKey`, `ColorGradientKey`, `AlphaGradientKey`).
- Faits : appelées par `FixedParticleEmitterRuntimeModules.Update` à chaque particule et chaque frame (`ParticleRuntimeModuleInterfaces.cs:79-85`).
- Systèmes qui en dépendent : S19.
- Piste : une recherche de segment commune ; à peser contre le coût d'un appel générique dans le chemin chaud.
- Classement : code (même interpolation par clés trois fois)

##### S19-X4 — Validation de `SimulationSpeed` et `EmissionScale` et mesure du temps recopiées sur trois niveaux
- Fichiers : `ParticleSystemComponent.cs`, `ParticleRuntimeInstance.cs`, `ParticleEmitterRuntime.cs`, `ParticleRendererComponent.cs`
- Symboles : les setters `SimulationSpeed` et `EmissionScale` ; `GetElapsedMilliseconds`
- Preuve : même test `float.IsNaN(value) || float.IsInfinity(value) || value < 0.0f` et même message « Simulation speed must be finite and non-negative. » (`ParticleSystemComponent.cs:55-58`, `ParticleRuntimeInstance.cs:54-57`, `ParticleEmitterRuntime.cs:51-54`), idem pour `EmissionScale` ; `(Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency` (`ParticleRuntimeInstance.cs:279-280`, `ParticleSystemComponent.cs:419-420`, `ParticleRendererComponent.cs:363-364`).
- Faits : le composant pousse la valeur à l'instance, qui la pousse à chaque émetteur, chacun revalidant.
- Systèmes qui en dépendent : S19.
- Piste : valider une fois à l'entrée publique.
- Classement : code (même validation recopiée sur trois niveaux)

##### S19-X5 — Deux multiplications de couleurs octet par octet
- Fichiers : `ParticleRuntimeModuleInterfaces.cs`, `ParticleRenderPacketExtractor.cs`
- Symboles : `FixedParticleEmitterRuntimeModules.MultiplyColors` ; `ParticleRenderPacketExtractor.ApplyTint`
- Preuve : `(byte)(first.R * second.R / 255)` (`ParticleRuntimeModuleInterfaces.cs:91-95`) et `(byte)(particleColor.R * colorTint.R / 255)` (`ParticleRenderPacketExtractor.cs:65-69`) ; `ApplyTint` remplace l'alpha par `particleAlpha * tint.A`.
- Faits : la première sert à la couleur sur la durée de vie, la seconde à la teinte du composant.
- Systèmes qui en dépendent : S19.
- Piste : une aide commune pour R, G, B.
- Classement : code (même multiplication de couleurs écrite deux fois)

#### S20 — Audio

Audit : [retrodoc-review-audio.md](retrodoc-review-audio.md), partie 3.1.

##### S20-X1 — Interpolation cubique Catmull-Rom écrite trois fois
- Fichiers : `CasaEngine/Framework/Audio/Software/SoftwareMixer.cs:2507-2515`, `Software/PsxSpuSource.cs:441-448`, `Psx/PsxSpuInterpolation.cs:23-40`
- Symboles : A = `SoftwareMixer.Hermite` ; B = `PsxSpuSource.Hermite` ; C = `PsxCubicInterpolator.Interpolate`
- Preuve : A et B ont le même corps (`var c1 = 0.5f * (y2 - y0); var c2 = y0 - 2.5f * y1 + 2f * y2 - 0.5f * y3; …`) ; B le dit : « Catmull-Rom, the same cubic as the voices (see SoftwareMixer) » ; C : « 4 point cubic Hermite (Catmull-Rom, like the engine mixer) », écrite en forme développée sur des entiers.
- Ce qu'ils font en commun : la même cubique à quatre points.
- Qui appelle A : le rendu des voix (`SoftwareMixer.cs:2263, 2272-2273`). Qui appelle B : le rééchantillonnage du SPU (`PsxSpuSource.cs:300-301`). Qui appelle C : `PsxSpu` sans table gaussienne (`PsxSpu.cs:100`).
- Systèmes qui en dépendent : S20.
- Piste : une seule cubique flottante pour A et B ; C reste à part (entiers, arrondi du SPU).
- Classement : code (même cubique écrite trois fois)

##### S20-X2 — Détecteur de niveau à attaque et relâche copié dans trois effets
- Fichiers : `CasaEngine/Framework/Audio/Effects/CompressorEffect.cs:148-172`, `LimiterEffect.cs:109-137`, `DuckingEffect.cs:139-168`
- Symboles : `CompressorEffect.Process`, `LimiterEffect.Process`, `DuckingEffect.Process`
- Preuve : les trois calculent `state.AttackCoefficient = Math.Exp(-1.0 / (parameters.AttackSeconds * sampleRate));` et le `ReleaseCoefficient` de même, puis `envelope = reduction > envelope ? … : …` (Eq. 16 de Giannoulis et al., citée en `CompressorEffect.cs:4, 169`, `LimiterEffect.cs:4`, `DuckingEffect.cs:12`).
- Ce qu'ils font en commun : le même suiveur d'enveloppe à deux constantes de temps.
- Qui appelle chacun : le rendu des effets de bus du mixeur logiciel (`SoftwareMixer`, par `AudioEffect.Process`).
- Systèmes qui en dépendent : S20.
- Piste : un suiveur partagé, si l'auteur veut qu'une correction vaille pour les trois.
- Classement : code (même suiveur d'enveloppe dans trois effets)

##### S20-X3 — Détection de cycle du graphe de bus écrite trois fois
- Fichiers : `CasaEngine/Framework/Audio/Mixing/AudioMixer.cs:131-181`, `Mixing/AudioMixerAssetValidator.cs:89-144`, `Software/SoftwareMixer.cs:639-685`
- Symboles : A = `AudioMixer.Reaches` (sur `AudioBus`) ; B = `AudioMixerAssetValidator.Graph.Reaches` (sur des noms) ; C = `SoftwareMixer.ProducerReaches` (sur des index)
- Preuve : A suit parent, envois et duckings (`AudioMixer.cs:149, 158, 173`) ; B les mêmes arêtes (`AudioMixerAssetValidator.cs:514-529`) ; C sert aux mêmes refus (`SoftwareMixer.cs:520, 585`).
- Ce qu'ils font en commun : refuser un envoi ou un ducking qui fermerait une boucle.
- Qui appelle A : `AudioBus` (`AudioBus.cs:123, 216`). Qui appelle B : le validateur (`AudioMixerAssetValidator.cs:401, 463, 534`). Qui appelle C : `SoftwareMixer.cs:520, 585`.
- Systèmes qui en dépendent : S20, l'éditeur du mixeur.
- Piste : C est côté thread audio (index, sans allocation) et peut rester ; A et B portent la même règle sur deux représentations. Voir aussi D9.
- Classement : code (même détection de cycle écrite trois fois)

##### S20-X4 — Deux vues en lecture seule sur une plage d'un flux
- Fichiers : `CasaEngine/Framework/Audio/Streaming/BoundedReadStream.cs` (152), `Streaming/WindowedReadStream.cs` (175)
- Symboles : A = `BoundedReadStream` ; B = `WindowedReadStream`
- Preuve : A, lignes 3-6 : « A read-only, seekable view on a byte range of another stream … so a reader that expects a file to start at byte 0 (WavStreamReader) can read a file stored inside a container » ; B, lignes 3-7 : « A read-only, seekable view on the range [offset, offset + length) of another stream … this is how a WavStreamReader reads a wav stored inside a larger file ».
- Ce qu'ils font en commun : position propre, recalage du flux interne avant chaque lecture, `SetLength` et `Write` refusés. Écart : A refuse un `Seek` hors plage, B l'accepte et rend 0 en lecture.
- Qui appelle A : `MdecVideoAsset.cs:245`, `MdecVideoPlayer.cs:313` (S21). Qui appelle B : aucun appelant de production (`rg "new (BoundedReadStream|WindowedReadStream)\("` hors tests) ; tests `WindowedReadStreamTests.cs`, `MusicPlayerReaderPlayTests.cs`, `VideoSampleDataTests.cs`, et l'exemple de `audio-system.md` (dans `docs/engine/`, ligne 492).
- Systèmes qui en dépendent : S20, S21.
- Piste : garder un seul type, sur décision de l'auteur.
- Classement : code (deux classes utilitaires de flux quasi identiques)

##### S20-X5 — Deux lecteurs d'en-tête RIFF/WAVE
- Fichiers : `CasaEngine/Framework/Audio/Decoding/WavDecoder.cs:49-187, 336-352`, `Streaming/WavStreamReader.cs:130-216, 277-293`
- Symboles : A = `WavDecoder.Decode` ; B = `WavStreamReader.ReadHeader`
- Preuve : même parcours de blocs `fmt `/`data` avec octet de bourrage (« RIFF chunks are word aligned », A:160, B:265) et même `Matches` octet par octet (A:336-352, B:277-293).
- Ce qu'ils font en commun : lire le format et trouver les données. Écarts voulus et écrits (A:25-26) : A accepte 8 à 32 bits, flottant, ADPCM, extensible, et refuse une taille de données fausse ; B n'accepte que le PCM 16 bits et fait confiance à la longueur du fichier.
- Qui appelle A : `AudioClipLoader.LoadAsset` (sortie `cat -n` ligne 27). Qui appelle B : `MusicPlayer.OpenReader` (`MusicPlayer.cs:553`), `MdecVideoPlayer.cs:313`.
- Systèmes qui en dépendent : S20, S21.
- Piste : partager le parcours des blocs ; les règles d'acceptation restent propres à chacun.
- Classement : code (parcours d'en-tête recopié ; règles propres voulues)

##### S20-X6 — Constantes de l'effet biquad recopiées dans la donnée d'asset
- Fichiers : `CasaEngine/Framework/Audio/Mixing/AudioMixerEffectData.cs:15-19`
- Symboles : `AudioMixerEffectData.BiquadQ`, et la constante privée de `BiquadFilterEffect`
- Preuve : « Butterworth Q (1 / sqrt(2)); copied here because the engine's constant is private. »
- Ce qu'ils font en commun : la valeur par défaut du Q.
- Qui appelle chacun : l'asset `.audioMixer` et son éditeur pour la copie ; `BiquadFilterEffect` pour l'original.
- Systèmes qui en dépendent : S20, l'éditeur du mixeur.
- Piste : rendre la constante d'origine visible.
- Classement : code (constante recopiée dans la donnée d'asset)

#### S21 — Vidéo MDEC

Audit : [retrodoc-review-video-guide.md](retrodoc-review-video-guide.md), partie 3.1.

##### S21-X1 — Deux résolutions d'une vidéo du catalogue jusqu'au lecteur : `VideoSpriteComponent.CreatePlayer` et `CasaUIAssetProvider.TryCreateVideo`
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/VideoSpriteComponent.cs:49, 213-268` ; `CasaEngine/Framework/UI/Backend/MonoGame/Assets/CasaUIAssetProvider.cs:21, 258-323`
- Symboles : `VideoSpriteComponent.CreatePlayer`, `VideoSpriteComponent.MdecVideoAssetType`, `CasaUIAssetProvider.TryCreateVideo`, `CasaUIAssetProvider.MdecVideoAssetType`
- Preuve :
  - Les deux déclarent `private static readonly string MdecVideoAssetType = Constants.FileNameExtensions.MdecVideo.TrimStart('.');` (`VideoSpriteComponent.cs:49`, `CasaUIAssetProvider.cs:21`).
  - Les deux enchaînent `Guid.TryParse(name, out var assetId) ? AssetCatalog.Get(assetId) : AssetCatalog.Get(name)` (`VideoSpriteComponent.cs:220`, `CasaUIAssetProvider.cs:275`), le même contrôle `string.Equals(assetInfo.AssetType, MdecVideoAssetType, StringComparison.OrdinalIgnoreCase)` avec le même message « is a '...' asset, not a video » (226-228 ; 282-285), `Acquire<MdecVideoAsset>(assetInfo.Id)` (234 ; 290) et `new MdecVideoPlayer(graphicsDevice, handle.Asset, ...)` (248 ; 311).
- Faits :
  - Les politiques d'échec diffèrent : le composant lève une `InvalidDataException` ; le fournisseur journalise un avertissement par nom et renvoie `false`.
  - Le fournisseur garde une prise par nom pour tous ses lecteurs (`_videoAssetsByName`, ligne 48) ; le composant en garde une par instance.
  - Le composant refuse un lecteur dont la première image n'a pas pu être décodée (256-262) ; le fournisseur le rend tel quel.
  - Appelants : `CreatePlayer` est appelé par `VideoSpriteComponent.InitializeWithWorld` (157). `TryCreateVideo` est le membre de l'interface `IUIAssetProvider` de MGUI ; son appelant dans MGUI n'a pas été lu.
- Systèmes qui en dépendent : S21 ; l'UI des écrans pilotés par les données (`DataDrivenScreen`) ; les cut-scenes (S22) par `VideoSpriteComponent`.
- Piste : une fonction partagée de résolution et de contrôle du type, avec deux politiques d'échec ; à trancher par l'auteur.
- Classement : code (même résolution de vidéo écrite deux fois)

#### S22 — Cutscenes

Audit : [retrodoc-review-cutscenes.md](retrodoc-review-cutscenes.md), partie 3.1.

##### S22-X1 — Le parcours des enfants d'un conteneur est écrit plusieurs fois
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs:440-447, 494-501` ; `CasaEngine.EditorServices/Cutscenes/CutsceneLoadFidelity.cs:63-71`
- Symboles : `CutsceneDirector.ReportMissingParameters`, `CutsceneDirector.ReportWorldTimeActions`, `CutsceneLoadFidelity.GetChildren`
- Preuve : trois fois le même `switch` : `SequenceCutsceneActionData sequence => sequence.Actions, ParallelCutsceneActionData parallel => parallel.Actions, RepeatCutsceneActionData repeat => repeat.Actions, AtCutsceneActionData at => at.Actions, _ => null`.
- Ce qu'ils font en commun : rendre la liste des enfants d'une action conteneur.
- Qui appelle : `PlayCore` appelle les deux méthodes du directeur (lignes 269-273). `CutsceneSaveGuard.TryFindTreeProblem` (ligne 83) et `CutsceneLoadFidelity` appellent `GetChildren`.
- Systèmes qui en dépendent : S22 (runtime et éditeur).
- Piste : un seul `GetChildren` dans le runtime, visible de l'éditeur, servirait aux trois. Un cinquième conteneur oublié dans une copie échapperait à la validation de jeu.
- Classement : code (même parcours d'enfants écrit plusieurs fois)

##### S22-X2 — Le test « catalogué comme tel type » existe deux fois
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:24-25, 1790-1799` ; `CasaEngine/Framework/Application/GameManager.cs:21-26, 548-549`
- Symboles : `CutsceneActionCoroutineFactory.ShowSprite` (avec `SpriteAssetType`), `GameManager.IsCataloguedAs`
- Preuve : `string.Equals(spriteInfo.AssetType, SpriteAssetType, StringComparison.OrdinalIgnoreCase)` ; `assetInfo != null && string.Equals(assetInfo.AssetType, assetType, StringComparison.OrdinalIgnoreCase)`.
- Ce qu'ils font en commun : comparer le type d'une entrée du catalogue à une constante, sans tenir compte de la casse.
- Qui appelle : `ShowSprite` (factory) ; `FindCutsceneAsset`, `FindButtonsMappingAsset` et les autres `Find*` de `GameManager`, appelés notamment par `ResolveExitOnInput` (lignes 1844, 1875).
- Systèmes qui en dépendent : S22, S10 (assets).
- Piste : un `IsCataloguedAs` partagé, avec la constante `"sprite"` à côté des autres.
- Classement : code (même test de type catalogué écrit deux fois)

##### S22-X3 — Les quatre gestes (`FaceEntity`, `MoveRelative`, `MoveBy`, `RestoreTransform`) répètent la même boucle
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:506-655`
- Symboles : `ExecuteAction`, cas `FaceEntity`, `MoveRelative`, `MoveBy`, `RestoreTransform`
- Preuve : quatre fois `double xStart = owner.PlayElapsedSeconds; long xStartStep = owner.PlayElapsedFrames; int xSteps = owner.IsManualClock ? owner.StepsFor(action.Seconds) : 0; while (action.Seconds > 0f) { yield return null; float progress = GestureProgress(...); if (progress >= 1f) break; ... }` puis l'affectation de la valeur exacte.
- Ce qu'ils font en commun : une interpolation sur l'horloge de lecture, puis la valeur finale exacte (ADR-0303 D4).
- Qui appelle : `ExecuteAction` seulement.
- Systèmes qui en dépendent : S22.
- Piste : une coroutine commune paramétrée par une fonction d'application. Elle serait à écrire sans closure par frame (§9.3).
- Classement : code (même boucle d'interpolation dans quatre gestes)

##### S22-X4 — `MoveToCutsceneActionData` et `NavigateToCutsceneActionData`, et leur lecture, sont identiques
- Fichiers : `CasaEngine/Framework/Cutscenes/MoveToCutsceneActionData.cs:5-16`, `NavigateToCutsceneActionData.cs:5-16` ; `Serialization/CutsceneAssetJsonSerializer.cs:103-115, 525-538` ; `CutsceneValidator.cs:43-77`
- Symboles : `MoveToCutsceneActionData`, `NavigateToCutsceneActionData`
- Preuve : les mêmes quatre propriétés (`EntityName`, `Destination`, `StoppingDistance = 0.1f`, `TimeoutSeconds`). Les blocs de lecture, d'écriture et de validation sont copiés à l'identique, au nom près.
- Ce qu'ils font en commun : les données d'un déplacement vers un point. Seul le moteur diffère : système de mouvement des personnages pour l'un, agent de navigation pour l'autre (`CutsceneActionCoroutineFactory.cs:51-95`).
- Qui appelle : `ExecuteAction`, `TryStartMoveTo`, `TryStartNavigateTo`.
- Systèmes qui en dépendent : S22, S06 (mouvement des personnages), S25 (navigation).
- Piste : garder deux types (deux noms d'action), avec une lecture et une validation communes.
- Classement : code (données et lecture identiques ; deux actions voulues)

#### S23 — Dialogue et polices bitmap

Audit : [retrodoc-review-dialogue-and-fonts.md](retrodoc-review-dialogue-and-fonts.md), partie 3.1.

##### S23-X1 — Deux classes d'arguments d'événement identiques
- Fichiers et symboles : A = `DialogueStateChangedEventArgs` (`Runtime/`), B = `DialoguePresentationChangedEventArgs` (`Presentation/`).
- Preuve : `DialogueStateChangedEventArgs.cs:5-16` et `DialoguePresentationChangedEventArgs.cs:7-18` : même constructeur `(previousState, currentState, currentLine)`, même `ThrowIfNull(currentLine)`, mêmes trois propriétés.
- Ce qu'ils font en commun : tout.
- Qui appelle A : `DialogueService.ShowChoices`, `SelectChoice`, `ChangeState` ; abonnés : tests seulement. Qui appelle B : `DialogueService.RaisePresentationChanged` ; abonné : `DialogueScreen.Show` (ligne 304).
- Systèmes qui en dépendent : S23, S24 (écran).
- Piste : un seul type d'arguments, ou un `StateChanged` réservé aux vraies transitions (voir D8).
- Classement : code (deux classes d'arguments identiques)

#### S24 — Écrans d'UI

Audit : [retrodoc-review-ui-screens.md](retrodoc-review-ui-screens.md), partie 3.1.

##### S24-X1 — Quatre résolutions du chemin XAML source, qui divergent
- Fichiers et symboles :
  - `CasaEngine/Framework/UI/MGUI/UIScreenLoader.cs:112-156` (`ResolveSourceXamlPath`) ;
  - `CasaEngine.EditorServices/ScreenEditor/Session/UIScreenEditorSession.cs:197-220` (`ResolveSourceXamlPath`) ;
  - `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs:975-1009` (`ResolveSourceXamlPath`) ;
  - la résolution du fichier de données de conception dans `UIScreenDesignTimeDataLoader.cs` (l.40-192).
- Preuve :
  - `UIScreenLoader` essaie un chemin absolu, puis relatif à l'asset, puis au projet (`ResolveProjectPath`), en testant l'existence ;
  - la copie de la session ne teste pas l'existence ;
  - la copie du panneau utilise `EngineEnvironment.ProjectPath` sans le résoudre.
- Systèmes qui en dépendent :
  - S24, runtime (`XamlUIScreenBase`, `DataDrivenScreen`) ;
  - éditeur d'écrans (aperçu, session).
- Piste : une seule résolution partagée, à placer côté runtime et appelée par l'éditeur.
- Classement : code (même résolution de chemin écrite quatre fois)

##### S24-X2 — Trois lectures de l'enveloppe `.uiscreen` dans l'éditeur
- Fichiers et symboles :
  - `UIScreenEditorSession` (ouverture) ;
  - `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs:961-973` (`ReadAssetFromFile`) ;
  - `CasaEngine.Editor/GameEditor.cs:7507-7542` (`TryLoadUIScreenAsset`).
- Preuve : chacune lit le JSON et construit un `UIScreenAsset`. Seule `TryLoadUIScreenAsset` refuse en silence l'absence de `source_xaml_file`.
- Systèmes qui en dépendent : éditeur d'écrans.
- Piste : passer partout par le chargeur d'assets existant.
- Classement : code (même lecture d'enveloppe écrite trois fois)

##### S24-X4 — Deux validations des propriétés du document
- Fichiers et symboles :
  - `CasaEngine.EditorServices/ScreenEditor/Xaml/UIScreenValidator.cs` (`ValidateValue`) ;
  - `CasaEngine.Editor/Controls/UIScreenInspectorPanel.cs:629-661` (`Validate`, appelée l.368).
- Preuve :
  - `UIScreenValidator` n'a aucun appelant dans l'éditeur (recherche `rg`), seulement dans les tests ;
  - l'inspecteur valide avec sa propre copie.
- Systèmes qui en dépendent : éditeur d'écrans. La spec cite `UIScreenValidator` comme source (`screen-editor/spec.md:83`).
- Piste : faire appeler `UIScreenValidator` par l'inspecteur.
- Classement : code (même validation écrite dans l'inspecteur)

##### S24-X5 — `ReadEnum` et `ReadColor` dupliqués entre l'enveloppe d'écran et la cutscene
- Fichiers et symboles :
  - `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs:315-330` (`ReadEnum`) et l.333-359 (`ReadColor`) ;
  - `CutsceneAssetJsonSerializer.cs:610-635` et 885-930.
- Preuve : `UIScreenAsset.ReadColor` teste `JValue { Value: >= 0L and <= 255L }`, alors que la copie de la cutscene passe par `TryGetInteger`.
- Systèmes qui en dépendent : S24 (écrans) et le système des cutscenes.
- Piste : un lecteur commun dans `CasaEngine/Core/Serialization`.
- Classement : code (mêmes lecteurs recopiés entre écran et cutscene)

##### S24-X6 — `GetCircleVertices` et `GetEllipseVertices` font le même calcul
- Fichier : `CasaEngine/Framework/UI/Backend/MonoGame/Primitives/CasaShapeGeometry.cs` (36 lignes).
- Preuve : les deux échantillonnent un contour paramétrique. Le cercle est l'ellipse à rayons égaux.
- Systèmes qui en dépendent : `CasaLegacyShapeRenderer2D` (S24).
- Piste : faire du cercle un appel de l'ellipse, avec un tampon réutilisé (voir D7).
- Classement : code (même calcul de sommets écrit deux fois)

#### S25 — IA : navigation et steering

Audit : [retrodoc-review-ai-navigation.md](retrodoc-review-ai-navigation.md), partie 3.1.

##### S25-X4 — Les quatre algorithmes de graphe se recopient
- Fichiers et symboles : `AStarSearch`, `DijkstraSearch`, `DepthFirstSearch`, `WidthFirstSearch`.
- Preuve :
  - dans chacun, `Search()` est la boucle de `CycleOnce()` recopiée (`AStarSearch.cs:112-167` contre `169-227`, `DijkstraSearch.cs:106-154` contre `156-208`, `DepthFirstSearch.cs:106-140` contre `142-179`) ;
  - `DijkstraSearch` est `AStarSearch` avec l'heuristique nulle, que `Heuristics.DjisktraDistance` fournit déjà (`Heuristics.cs:25-28`, `return 0;`) ;
  - `DepthFirstSearch` et `WidthFirstSearch` ne diffèrent que par `Stack`/`Queue`, les commentaires et la ligne `Visited` (sortie de `diff` après renommage, D8).
- Qui appelle : personne (X3).
- Systèmes qui en dépendent : aucun.
- Piste : à traiter avec X3.
- Classement : code (quatre algorithmes de graphe se recopient)

##### S25-X6 — La rampe d'arrivée et le seek recopiés dans plusieurs comportements runtime
- Fichiers et symboles : `ArriveSteeringBehaviorRuntime.cs:35-39`, `InterposeSteeringBehaviorRuntime.cs:42-45`, `OffsetPursuitSteeringBehaviorRuntime.cs:49-52`, `FollowPathSteeringBehaviorRuntime.cs:59-65` (rampe) ; `SeekSteeringBehaviorRuntime.cs:26-27`, `PursuitSteeringBehaviorRuntime.cs:38-48` (méthode `Seek` privée), `CohesionSteeringBehaviorRuntime.cs:58-59`, `FleeSteeringBehaviorRuntime.cs:36-37`, `EvadeSteeringBehaviorRuntime.cs:41-42` (seek ou flee).
- Preuve : `float rampedSpeed = kinematics.MaxSpeed * (distance / …); float clippedSpeed = Math.Min(rampedSpeed, kinematics.MaxSpeed); Vector3 desiredVelocity = toTarget * (clippedSpeed / distance); return desiredVelocity - kinematics.Velocity;` dans les quatre ; FollowPath fige en plus `slowingDistance = 120.0f` (ligne 61) au lieu d'une propriété.
- Qui appelle : personne en production (X1).
- Systèmes qui en dépendent : S25.
- Piste : une aide partagée de rampe et de seek.
- Classement : code (même rampe et seek recopiés)

#### S26 — IA : décision et apprentissage

Audit : [retrodoc-review-ai-decision.md](retrodoc-review-ai-decision.md), partie 3.1.

##### S26-X2 — Deux files de messages différés ordonnées par (échéance, ordre d'envoi)
- Fichiers et symboles : A = `WorldMessageBus._scheduledMessages`, avec `ScheduledMessageComparer` ; B = `ScheduledMessageQueue`, avec `ScheduledMessagePriority`.
- Preuve : A, `int timeComparison = x.Message.DispatchTime.CompareTo(y.Message.DispatchTime); ... return x.Sequence.CompareTo(y.Sequence);` (`WorldMessageBus.cs:145-151`) ; B, le même ordre (`ScheduledMessageQueue.cs:61-67`).
- Ce qu'ils font en commun : ranger les messages par échéance, puis par ordre d'envoi à échéance égale.
- Divergences : A est une `List` triée par recherche dichotomique, sans dédoublonnage. B est un `PriorityQueue`, avec un dédoublonnage par `MessageComparer`.
- Qui appelle A : `WorldMessageBus.Enqueue` et `DispatchDueMessages`. Qui appelle B : seulement `MessageManagerHandler` (sans appelant, X1) et le test `CollectionBehaviorTests.cs:94-126`.
- Systèmes qui en dépendent : S26 seul.
- Piste : une seule file, si B survit à X1.
- Classement : code (même file ordonnée écrite deux fois)

#### S27 — Utilitaires du socle

Audit : [retrodoc-review-core-utilities.md](retrodoc-review-core-utilities.md), partie 3.1.

##### S27-X1 — `PriorityQueue<T>` et `UniquePriorityQueue<T>` du dépôt, et `System.Collections.Generic.PriorityQueue<TElement, TPriority>`
- Fichiers et symboles : A = `CasaEngine/Core/Collections/PriorityQueue.cs:13` (`PriorityQueue<T> : IPriorityQueue<T>`) et `UniquePriorityQueue.cs:15` (sa sous-classe) ; B = la file de .NET.
- Preuve : le code lui-même désigne la file de .NET comme remplaçante, avec `[Obsolete("Use System.Collections.Generic.PriorityQueue<TElement, TPriority> for regular priority queues. Use IndexedPriorityQueue<T> only when priorities must be mutable.")]` (`PriorityQueue.cs:12`), `IPriorityQueue.cs:7` et `UniquePriorityQueue.cs:14`. `PriorityQueue.Clone` fait `throw new NotImplementedException();` (`PriorityQueue.cs:370-372`).
- Ce qu'ils font en commun : un tas binaire ordonné par un comparateur. A est « based in the great PriorityQueue implementation from BenDi at CodeProject » (`PriorityQueue.cs:7-8`).
- Qui appelle chacun (`rg` sur les `.cs` hors `bin/` et `obj/`) :
  - A : aucun appelant de production. Seul `CasaEngine.Tests/Core/Collections/CollectionBehaviorTests.cs:64, 81` crée une `UniquePriorityQueue<Message>`. `rg "IPriorityQueue<"` ne trouve que la déclaration de `PriorityQueue.cs:13`.
  - B : `GridPathfinder2D.cs:55` (`var open = new PriorityQueue<int, float>();`).
- Déjà cité : `retrodoc-review-ai-decision.md:309-313` (C1, `UniquePriorityQueue<Message>` avec `MessageComparer`).
- Systèmes qui en dépendent : aucun pour A en dehors des tests ; S25 pour B.
- Piste : A est mort et déjà marqué obsolète. Le supprimer demande seulement de réécrire le test.
- Classement : code (file de priorité recopiée de .NET)

##### S27-X3 — Lancer de rayon depuis l'écran : `RayHelper` et `GizmoRay`, deux copies ligne à ligne
- Fichiers et symboles : A = `CasaEngine/Core/Math/Geometry/RayHelper.CalculateRayFromScreenCoordinate` (`RayHelper.cs:18-39`) ; B = `GizmoTool/GizmoRay.FromScreen` (`GizmoRay.cs:19-40`).
- Preuve : les corps sont identiques, de `float clipX = (pos.X - viewport.X) / viewport.Width * 2f - 1f;` (A:20, B:21) à `UnprojectToViewSpace(clipX, clipY, 0.5f, in inverseProjection)` (A:25, B:26) et `UnprojectToViewSpace` (A:35-39, B:36-40). B le dit lui-même : « as CasaEngine's `RayHelper.CalculateRayFromScreenCoordinate` computes it (GizmoTool does not reference CasaEngine) » (`GizmoRay.cs:7-8`). Le `.csproj` de `GizmoTool` ne déclare que deux `PackageReference` et aucune `ProjectReference` (`rg`).
- Qui appelle chacun (`rg`) : A, `ViewManager.cs:307` (`ViewToWorldRay`) et `InfiniteFarPlaneTests.cs:94-131` ; B, `Gizmo.cs:1275` et `GizmoRayTests.cs:49, 65`.
- Déjà cité : le défaut du décalage de viewport dans A, `retrodoc-review-cameras-and-views.md:171-173`. Il est recopié dans B (`GizmoRay.cs:21-22`).
- Systèmes qui en dépendent : S03 (A) ; S29 (B).
- Piste : la copie est voulue (frontière de projet). Toute correction de A doit être reportée dans B ; les deux tests en gardent l'équivalence.
- Classement : code (copie ligne à ligne, voulue)

##### S27-X4 — Deux extractions d'angles d'Euler : `QuaternionExtension.GetYawPitchRoll` et `MatrixExtensions.DecomposeYawPitchRoll`
- Fichiers et symboles : A = `QuaternionExtension.cs:7-50` ; B = `MatrixExtensions.cs:11-44`.
- Preuve :
  - A transforme `Vector3.Forward` et `Vector3.Up` par le quaternion, appelle `Geometry3D.AngleTo(new Vector3(), forward)` (ligne 13), traite trois cas particuliers (lignes 31-47) et rend `new Vector3(rotationaxes.Y, rotationaxes.X, rotationaxes.Z)` (49).
  - B lit les termes de la matrice : `pitch = MathF.Asin(-matrix.M32); yaw = MathF.Atan2(matrix.M31, matrix.M33); roll = MathF.Atan2(matrix.M12, matrix.M22);` (40-42), « Factor as Ry Rx Rz » (14).
- Ce qu'ils font en commun : rendre lacet, tangage et roulis d'une rotation, par deux méthodes différentes.
- Qui appelle chacun : A, `TransformComponentEditor.cs:54` (`SceneComponent.LocalTransform.Orientation.GetYawPitchRoll()`). B, aucun appelant : `rg "DecomposeYawPitchRoll"` et Serena `find_referencing_symbols` rendent un résultat vide.
- Déjà cité : `retrodoc-review-world-editing.md:320-326` (C1, deux conversions d'Euler dans l'Inspector) ; le commentaire `TransformComponentEditor.cs:55` (« GetYawPitchRoll does not read the identity back as zero (O13) »).
- Systèmes qui en dépendent : S29 par A ; aucun par B.
- Piste : B est la formule fermée réciproque de `Quaternion.CreateFromYawPitchRoll` (ordre Ry Rx Rz). Il pourrait remplacer A pour corriger O13. Cela reste à vérifier par un test d'aller-retour.
- Classement : code (même extraction d'angles écrite deux fois)

##### S27-X5 — Rotation entre deux vecteurs : `GetQuaternionBetweenVectors` / `GetRotationMatrixBetweenVectors` et `TryGetRotationBetween`
- Fichiers et symboles : `Geometry3D.GetRotationMatrixBetweenVectors` (51, 64), `Geometry3D.GetQuaternionBetweenVectors` (75, 87) et `Geometry3D.TryGetRotationBetween` (92-133), dans le même fichier.
- Preuve :
  - Les deux premières calculent l'axe `Vector3.Cross(vec1, vec2)` sans le normaliser, puis `CreateFromAxisAngle(axis, GetAngleBetweenVectors(axis, vec1, vec2))` (lignes 53-54, 66, 77-78, 89). L'angle vient de `MathF.Acos(Vector3.Dot(vec1, vec2))`, sans normalisation ni bornage (42).
  - La troisième normalise les deux vecteurs, borne le produit scalaire (`MathHelper.Clamp(..., -1f, 1f)`, 108) et traite les vecteurs colinéaires et opposés (110-126).
- Ce qu'ils font en commun : la rotation qui amène un vecteur sur un autre.
- Qui appelle chacun : aucun appelant hors de `Geometry3D.cs` pour les trois (`rg "GetQuaternionBetweenVectors|GetRotationMatrixBetweenVectors|TryGetRotationBetween"`, où ne sortent que les lignes 51-92 du fichier).
- Systèmes qui en dépendent : aucun relevé.
- Piste : seule la troisième est robuste ; les deux premières (héritées, d'après le commentaire « road sign generation », ligne 25) pourraient disparaître.
- Classement : code (même rotation entre vecteurs écrite deux fois)

##### S27-X6 — `MathUtils.NearEqual` et `MathUtils.WithinEpsilon`
- Fichiers et symboles : `MathUtils.cs:15-16` et `MathUtils.cs:23-27`.
- Preuve : `=> MathF.Abs(a - b) <= epsilon;` contre `float num = a - b; return ((-epsilon <= num) && (num <= epsilon));`. C'est le même prédicat ; seul `NearEqual` a une valeur par défaut, `Epsilon`.
- Qui appelle chacun (`rg "WithinEpsilon|NearEqual\("`) : `NearEqual` dans `RectangleF.cs:193-196`, `LineHelper.cs:101` et `QuaternionExtension.cs:14, 19` ; `WithinEpsilon` n'a aucun appelant.
- Systèmes qui en dépendent : S27 seulement.
- Piste : `WithinEpsilon` est redondant.
- Classement : code (deux méthodes utilitaires redondantes)

##### S27-X7 — `LineHelper` : trois intersections de segments 2D, et une classe sans appelant
- Fichiers et symboles : `LineHelper.LineIntersect2` (`LineHelper.cs:39`, d'Eric Jordan, ligne 34), `LineHelper.LineIntersect(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2)` (90, de Mark Bayazit, ligne 89), et `LineHelper.LineIntersect(ref ..., bool firstIsSegment, bool secondIsSegment, out Vector2 point)` (126). Les surcharges des lignes 195, 210 et 225 délèguent à cette dernière.
- Preuve :
  - `LineIntersect2` : sortie rapide par boîtes englobantes, puis `ua`, `ub`, `denom` (lignes 58-83).
  - Bayazit : `a1 * b2 - a2 * b1` avec `MathUtils.NearEqual(det, 0)` (lignes 93-101).
  - La troisième : `float denom = (a * b) - (c * d);` avec un test de parallélisme par `MathUtils.Epsilon` (lignes 139-142).
- Ce qu'ils font en commun : le point d'intersection de deux droites ou segments.
- Qui appelle chacun : `rg -w "LineHelper"` sur les `.cs` ne trouve que la déclaration (`LineHelper.cs:5`). Hors du fichier, aucune des méthodes n'a d'appelant ; dans le fichier, seule `LineSegmentVerticesIntersect` (238) appelle la troisième variante.
- Systèmes qui en dépendent : aucun relevé.
- Piste : code de décomposition convexe importé et inutilisé. Il peut être retiré ou ramené à une seule variante.
- Classement : code (trois intersections de segments recopiées)

#### S28 — Shell de l'éditeur

Audit : [retrodoc-review-editor-shell.md](retrodoc-review-editor-shell.md), partie 3.1.

##### S28-X1 — L'aiguillage par type de document est écrit au moins six fois, avec des divergences
- Fichiers et symboles : `GameEditor.cs`, `OnDockHostActivePanelChanged` (2801-2870), `SyncActiveEditorDocumentFromDockState` (4612-4707), `GetPanelContentFactory` (3078-3121), `TryGetSavableDocument` (7005-7055), `CollectSavableDocuments` (7060-7123), `CollectOpenDocumentPanelIds` (3503-3519), `ReleaseDocumentPanel` (3564-3786). Mêmes listes par type dans `Update` (7995-8186), `Draw` (11925-11971) et `HookViewportInputCoordination` (2904-2941).
- Preuve :
  - chaque méthode enchaîne `TryGet<Kind>...(panelId, out var ...)` pour les quatorze types ;
  - les listes ne sont pas les mêmes : Sprite manque à `SyncActiveEditorDocumentFromDockState` (D4) ; sept types manquent à `GetPanelContentFactory` (D7) ; `Animation2d` manque à l'`_editorHistory.Remove` de `ReleaseDocumentPanel` (D3).
- Ce qu'ils ont en commun : retrouver le panneau d'un identifiant et lui appliquer l'action de son type.
- Appelants : le dock host (`ActivePanelChanged`, `PanelRemoved`, `PanelClosing`), Load Layout et Reset Layout, les questions de sauvegarde, le changement de projet.
- Systèmes qui en dépendent : S28, et tous les éditeurs d'assets (S06 à S24) qui ouvrent un document.
- Piste : une table unique par type de document (fabrique, activation, libération, sauvegarde) supprimerait les divergences. À trancher par l'auteur.
- Classement : code (même aiguillage par type écrit six fois)

##### S28-X2 — La duplication d'un nœud d'écran est écrite deux fois dans `GameEditor`
- Fichiers et symboles : `GameEditor.ExecuteDuplicate` (2441-2468) et le gestionnaire `_screenHierarchyPanel.NodeDuplicateRequested` (1963-1978).
- Preuve : les deux font `DuplicateNodeCommand.CanDuplicate(...)`, `TryGetActiveScreenCommandStack(out var commandStack)`, `new DuplicateNodeCommand(...)`, `commandStack.Execute(...)`, `RefreshScreenPanelsAfterCommand()`, puis `_screenSelection.Select(...CreatedNode.Id)`.
- Ce qu'ils ont en commun : tout le traitement. Seule la source du nœud diffère : la sélection pour le premier, l'argument de l'événement pour le second.
- Appelants : menu Edit > Duplicate et Ctrl+D (`GameEditor.cs:686, 7961-7964`) ; menu contextuel « Duplicate » de `UIScreenHierarchyPanel` (`UIScreenHierarchyPanel.cs:359-362`).
- Systèmes qui en dépendent : S28 et l'éditeur d'écrans.
- Piste : une méthode partagée qui prend le document et l'identifiant du nœud.
- Classement : code (même duplication de nœud écrite deux fois)

##### S28-X3 — Treize sauvegardes par type presque identiques, avec leurs tests d'état et leurs titres
- Fichiers et symboles : `GameEditor.TrySave<Kind>Document` (6784-7001), `SaveDirty<Kind>` (6699-6769), `Is<Kind>DocumentModified` (7378-7419), `Get<Kind>DocumentTitle` (7421-7499), `Create<Kind>SavableDocument` (7128-7190), `TryGet<Kind>InspectorPanelId` (6624-6697).
- Preuve : la même forme partout : `if (!Is<Kind>DocumentModified(...)) return true;`, puis `TrySaveLoadedAsset(out string errorMessage...)`, `WarnSaveFailed`, `MarkSaved`, `UpdateDockPanelTitle`, `Logs.WriteInfo`. Le commentaire des lignes 6771-6774 décrit ce contrat commun.
- Ce qu'ils ont en commun : le contrat. Les écarts sont voulus et commentés : `force: true` pour matériau, sprite, particule et Animation2D ; le mixeur et la cutscene marquent eux-mêmes leur contexte.
- Appelants : `SaveCurrentProject`, `EditorSavableDocument` (questions de fermeture, de sortie et de changement de projet).
- Systèmes qui en dépendent : S28 et les éditeurs d'assets.
- Piste : une interface « document sauvable » portée par les panneaux réduirait ce code.
- Classement : code (treize sauvegardes par type presque identiques)

##### S28-X5 — La question « enregistrer avant de perdre les modifications ? » est écrite trois fois
- Fichiers et symboles : `ModifiedScreensExitCoordinator` (sortie), `ModifiedDocumentsGate` (changement de projet), `GameEditor.AskSaveBeforeOpeningWorld` avec `_worldOpenQuestionPending` (5535-5557). S'y ajoute `ModifiedScreenCloseCoordinator`, par panneau.
- Preuve :
  - les trois tiennent un drapeau « question en attente » (`_questionPending`, `ModifiedScreensExitCoordinator.cs:23` et `ModifiedDocumentsGate.cs:14` ; `_worldOpenQuestionPending`, `GameEditor.cs:154`) ;
  - les trois appellent `ModifiedScreenCloseDecision.ApplyAnswer`, puis l'action si `ShouldProceed`.
- Ce qu'ils ont en commun : demander, attendre la réponse asynchrone, enregistrer, puis continuer. Seule la sortie a la reprise « `_exitConfirmed` ».
- Appelants : `OnExiting` (3413-3425), `QueueProjectOpen` et `QueueProjectCreate` (2944-2977), `OpenWorldAsset` (5493-5497).
- Systèmes qui en dépendent : S28 (ADR-0041, ADR-0143 cités par le code).
- Piste : `ModifiedDocumentsGate` couvre déjà le cas du monde ; la question d'ouverture de monde pourrait le réutiliser.
- Classement : code (même question d'enregistrement écrite trois fois)

#### S29 — Édition du monde

Audit : [retrodoc-review-world-editing.md](retrodoc-review-world-editing.md), partie 3.1.

##### S29-X1 — Deux listes des composants ajoutables, qui divergent après un rechargement de scripts
- Fichiers et symboles : A = `EntityDetailsPanel.BuildAddableComponentTypes` et `IsAddableComponentType` ; B = `EditorWorldOperations.CreateComponentTypeLookup` et `IsAddableComponentType`.
- Preuve : A `ElementFactory.GetDerivedTypesFrom<EntityComponent>()…ToDictionary(…)` reconstruite à chaque ouverture, « a script reload replaces the gameplay assembly's component types » (`EntityDetailsPanel.cs:1399-1400, 1524-1543`) ; B `private static readonly Lazy<…> ComponentTypeLookup = new(CreateComponentTypeLookup);` sur `AppDomain.CurrentDomain.GetAssemblies()` (`EditorWorldOperations.cs:37, 537-573`). Les deux `IsAddableComponentType` sont identiques au caractère près (`EntityDetailsPanel.cs:1538-1543`, `EditorWorldOperations.cs:568-573`).
- Ce qu'ils font en commun : la liste des types de composants proposés, par nom affiché.
- Qui appelle A : `EntityDetailsPanel.ShowAddComponentDialog` (1400). Qui appelle B : `EditorWorldOperations.TryCreateComponent` (339), `EditorRemoteReadCommands.cs:79` (`component.types`), `EditorRemoteEditCommands.cs:219`, `EditorRemoteEntityAssetCommands.cs:127`.
- Systèmes qui en dépendent : S29, S32.
- Piste : une seule liste ; B, figée au premier appel, garde les types d'un assemblage de scripts déchargé et ignore ceux du nouveau (à relever en S32).
- Classement : code (même liste des composants calculée deux fois)

##### S29-X2 — Déposer un `.particle` sur une entité : trois copies
- Fichiers et symboles : A = `EntitiesPanel.DropParticleAssetOnEntity` ; B = `WorldViewportPanel.DropParticleAssetOnEntity` ; C = `EditorWorldOperations.DropParticleAsset`.
- Preuve : `EntitiesPanel.cs:590-632`, `WorldViewportPanel.cs:1810-1847`, `EditorWorldOperations.cs:263-307` : les trois font « composant existant → `ApplyParticleAsset` avec l'ancien id en annulation, sinon `CreateParticleComponent` + `CreateAttachment` + `AttachComponent` / `DetachComponent` », avec les mêmes descriptions « Update Particle System Component » et « Add Particle System Component ».
- Ce qu'ils font en commun : la même commande d'historique ; seuls les rappels de sélection diffèrent.
- Qui appelle A : `EntitiesPanel.BuildEntityHeader` (554). Qui appelle B : `WorldViewportPanel.DropAssets` (1615). Qui appelle C : `EditorRemoteParticleCommands.cs:193`.
- Systèmes qui en dépendent : S29, S32, les particules.
- Piste : A et B appellent C, comme le dit la doc de C (« as dropping it on the entity does »).
- Classement : code (même commande de dépôt recopiée trois fois)

##### S29-X3 — Supprimer des entités : le viewport a sa propre commande
- Fichiers et symboles : A = `WorldViewportPanel.DeleteEntities` ; B = `EditorWorldOperations.DeleteEntity`.
- Preuve : A `new EntityWorldPlacement(entity, entity.Parent)`, `Leave`, `Enter`, `ApplySelection(nextSelection)` (`WorldViewportPanel.cs:1874-1912`) ; B la même chose pour une entité (`EditorWorldOperations.cs:89-109`).
- Ce qu'ils font en commun : sortie du monde par `EntityWorldPlacement`, annulation par réentrée, sélection du parent.
- Qui appelle A : `WorldViewportPanel.OnGizmoDeleteEntitiesRequested` (2650). Qui appelle B : `EntitiesPanel.DeleteEntity` (833), `EditorRemoteEditCommands.cs:150`.
- Systèmes qui en dépendent : S29, S32.
- Piste : une opération de suppression de plusieurs entités dans `EditorWorldOperations`.
- Classement : code (commande de suppression recopiée dans le viewport)

##### S29-X4 — Renommer une entité : deux commandes
- Fichiers et symboles : A = `EntityDetailsPanel.OnEntityNameChanged` ; B = `EditorWorldOperations.RenameEntity`.
- Preuve : A `ExecuteHistoryCommand("Rename Entity", () => { entity.Name = newName; … }, () => { entity.Name = previousName; … })` (`EntityDetailsPanel.cs:424-435`) ; B la même commande (`EditorWorldOperations.cs:310-333`).
- Ce qu'ils font en commun : la même entrée « Rename Entity ».
- Qui appelle A : `_entityNameTextBox.TextChanged` (342). Qui appelle B : `EntitiesPanel.RenameEntity` (841), `EditorRemoteEditCommands.cs:166`.
- Systèmes qui en dépendent : S29, S32.
- Piste : A appelle B, à la validation du champ (voir D10).
- Classement : code (même commande de renommage écrite deux fois)

##### S29-X5 — Matériau de surcharge d'un slot : deux écritures
- Fichiers et symboles : A = setter de la ligne « Override » de `StaticModelComponentEditor.AddMaterialsCategory` ; B = `EditorWorldOperations.SetMaterialOverride` / `ApplyMaterialOverride`.
- Preuve : A `if (nextValue == Guid.Empty) { StaticModelComponent.ClearMaterialOverride(slot); } else { StaticModelComponent.SetMaterialOverride(slot, nextValue); }` (`StaticModelComponentEditor.cs:85-95`) ; B le même corps (`EditorWorldOperations.cs:247-257`).
- Ce qu'ils font en commun : poser ou effacer la surcharge, une entrée d'historique.
- Qui appelle A : l'Inspector. Qui appelle B : `EditorRemoteMaterialCommands.cs:140`.
- Systèmes qui en dépendent : S29, S32, les modèles.
- Piste : A passe par B.
- Classement : code (même écriture de surcharge en deux endroits)

##### S29-X6 — Résolution d'un fichier déposé en asset du catalogue : deux copies
- Fichiers et symboles : A = `EntitiesPanel.TryGetProjectRelativePath`, `NormalizeAssetPath`, `TryResolveFirstParticleAsset` ; B = `WorldViewportPanel.TryGetProjectRelativePath`, `NormalizeAssetPath`, `TryResolveDroppableAsset`.
- Preuve : `EntitiesPanel.cs:634-709` et `WorldViewportPanel.cs:1673-1749` : même calcul du chemin relatif au projet, même double recherche `GetByFileName` avec les deux séparateurs, même parcours de secours de `AssetCatalog.AssetInfos`. B ajoute le retrait de `Content\` (1690-1695).
- Ce qu'ils font en commun : chemin du Content Browser → `AssetInfo`.
- Qui appelle A : `OnEntityHeaderDrag`, `DropParticleAssetOnEntity` (585, 592). Qui appelle B : `DropAssets`, `TryResolveSingleParticleAsset` (1623, 1807).
- Systèmes qui en dépendent : S29, S31.
- Piste : un service de résolution partagé ; la différence `Content\` fait qu'un même fichier peut être accepté par le viewport et refusé par la Hierarchy.
- Classement : code (même résolution de chemin recopiée)

##### S29-X7 — Arbre d'entités : Hierarchy du monde et Hierarchy d'un asset d'entité
- Fichiers et symboles : A = `EntitiesPanel` (`BuildTreeItem`, `BuildEntityHeader`, `ExpandAncestors`, `_expandedEntityIds`) ; B = `EntityAssetHierarchyPanel` (mêmes noms).
- Preuve : `EntitiesPanel.cs:36, 284-298, 512-542, 544-581, 726-739` ; `EntityAssetHierarchyPanel.cs:17, 113-123, 198-215, 217-…, 346-352`. Même `IsExpanded = _expandedEntityIds.Contains(entity.Id)`, même icône `EditorIcons.ListTree ?? EditorIcons.Box ?? EditorIcons.Layers`, même récursion sur `entity.Children`.
- Ce qu'ils font en commun : un `MGTreeView` d'entités et la mémoire des nœuds dépliés.
- Qui appelle A : `GameEditor` (panneau « Hierarchy », 1729-1730). Qui appelle B : l'éditeur d'asset d'entité (non lu).
- Systèmes qui en dépendent : S29, monde et entités.
- Piste : un constructeur d'arbre d'entités commun ; B n'a ni filtre, ni atténuation des entités cachées, ni dépôt.
- Classement : code (même constructeur d'arbre dans deux panneaux)

##### S29-X8 — « Comparer, puis une commande qui pose la nouvelle valeur et rend l'ancienne » écrit six fois
- Fichiers et symboles : `ComponentEditorBase.ApplyValueChange` (`ComponentEditorBase.cs:169-192`), `EditorInspectorValueWriter.Write` (`EditorInspectorValueWriter.cs:46-77`), `EntityDetailsPanel.ApplyWorldEnvironmentChange` (1320-1355), `ApplyEntityPolicyChange` (1357-1390), `CreateWorldAssetProperty` (1020-1062), `EditorWorldOperations.SetProperty` (450-475).
- Preuve : chacun lit la valeur courante, sort si elle est égale, puis `new EditorDelegateCommand(description, () => set(new), () => set(old))`. Le test `RefuseWhileSuspended` est recopié devant chaque setter (`ComponentEditorBase.cs:102`, `PhysicsComponentEditor.cs:87, 185`, `CutsceneBindingComponentEditor.cs:131, 163, 204`, `EntityDetailsPanel.cs:830, 909, 932, 1033, 1087`).
- Ce qu'ils font en commun : une valeur, une entrée d'historique, rien si la valeur ne change pas.
- Qui appelle : l'Inspector (composants, monde, entité) et `property.set` (S32).
- Systèmes qui en dépendent : S29, S32.
- Piste : `EditorInspectorValueWriter` couvre déjà ce besoin pour les propriétés réfléchies.
- Classement : code (même motif de commande écrit six fois)

#### S30 — Play dans l'éditeur

Audit : [retrodoc-review-play-in-editor-guide.md](retrodoc-review-play-in-editor-guide.md), partie 3.1.

##### S30-X1 — Recherche de « la caméra du monde » : le Play en a une troisième copie
- Fichiers et symboles : A = `WorldViewportPanel.BindPlayWorldCamera` ; B = `DefaultRuntimeViewBootstrapper.BootstrapViews` (recherche de caméra).
- Preuve :
  - A, `WorldViewportPanel.cs:675-685` : `for (int i = 0; i < entities.Count; i++) { gameCamera = entities[i].GetComponent<CameraComponent>(); if (gameCamera != null) break; }` puis `gameCamera ??= world.CreateDefaultCamera();` ;
  - B, `DefaultRuntimeViewBootstrapper.cs:51-57` : `world.Entities.Select(static entity => entity.GetComponent<CameraComponent>()).FirstOrDefault(...)` puis `camera = world.CreateDefaultCamera();`.
- Ce qu'ils font en commun : première caméra des entités racines, sans test d'activité, sinon caméra par défaut. ADR-0018 veut cette égalité (« same rule as `DefaultRuntimeViewBootstrapper` »).
- Qui appelle A : `GameEditor.OnPlayWorldLoaded` (`GameEditor.cs:1398`). Qui appelle B : `GameManager.UpdateWorld` (ligne 199) et `BootstrapViewsOfTheGame` (ligne 708), hors politique à vues externes.
- Systèmes qui en dépendent : S30, S03 (caméras et vues). Prolonge X2 de `retrodoc-review-application-and-game-loop.md` (B y est comparé à `ActiveCameraSearch.FindFirstActiveCamera`).
- Piste : une seule recherche partagée, qui suivrait la correction de D22 de la revue application.
- Classement : code (même recherche de caméra, troisième copie)

#### S31 — Content Browser

Audit : [retrodoc-review-content-browser.md](retrodoc-review-content-browser.md), partie 3.1.

##### S31-X2 — Fonctions de chemin recopiées entre le panneau et le service
- Fichiers et symboles : A = `ContentBrowserPanel.IsSamePathOrDescendant` (2172-2183), `PredictDestinationPath` (1989-2005), `IsChildPath` (1833-1843) ; B = `FileOperationService.IsSamePathOrDescendant` (1001-1012), `GetUniqueDestinationPath` (683-699) ; et dans B, deux `GetRenameTargetPath` (656-669, 671-681).
- Preuve : les deux `IsSamePathOrDescendant` ont le même corps ; `PredictDestinationPath` et `GetUniqueDestinationPath` font la même boucle `while (Directory.Exists(candidate) || File.Exists(candidate))` avec le suffixe ` (n)`.
- Ce qu'ils font en commun : tester l'inclusion d'un chemin, choisir un nom libre, calculer la cible d'un renommage.
- Qui appelle A : `IsSamePathOrDescendant` par `GetFolderPathAfterDelete` et `TranslateFolderPath` ; `PredictDestinationPath` n'a aucun appelant (`rg`). Qui appelle B : tout le service ; la surcharge `GetRenameTargetPath(ContentItem, ...)` n'est appelée que par `Rename` (X1).
- Systèmes qui en dépendent : S31.
- Piste : `PredictDestinationPath` est du code mort.
- Classement : code (fonctions de chemin recopiées)

##### S31-X3 — Deux rendus de vignettes au même squelette
- Fichiers et symboles : A = `ParticleSceneThumbnailRenderer` ; B = `SpriteSceneThumbnailRenderer`.
- Preuve : même `PendingThumbnailRequest`, mêmes `Enqueue`, `Update`, `TryDequeueCompleted`, `Dispose` (A 40-161 contre B 25-142), même `EnsureRenderViewCreated` (A 265-309 contre B 235-278 : entité caméra, `RenderTargetSurface`, `ViewManager.CreateView` en `OnDemand`) et même capture `SaveAsPng` dans `TryCompleteActiveRequest` (A 194-234 contre B 172-213).
- Ce qu'ils font en commun : file de demandes, rendu hors écran d'un monde d'aperçu, capture PNG.
- Qui appelle A et B : `ContentBrowserPanel` (286-287) par `ThumbnailCache` (117, 153).
- Systèmes qui en dépendent : S31, S19 (particules), S15 (sprites).
- Piste : une base commune ; B ajoute le recadrage (`CropTransparentPadding`). La scène et la mise en cache de B ont aussi un double côté sprite : X6 de `retrodoc-review-sprites.md`.
- Classement : code (même squelette de rendu de vignettes)

##### S31-X4 — Deux listes de dossiers exclus
- Fichiers et symboles : A = `FileSystemScanner.IgnoredFolders` (14-17 : `bin`, `obj`, `.git`, `.vs`, `.idea`) ; B = `ContentBrowserConfig.ExcludedDirectories` (19 : `bin`, `obj`, `.git`, `.casaeditor`, `.vs`), appliqué par `ContentBrowserPanel.ShouldIncludeItem` (2239-2257).
- Preuve : les deux listes se recouvrent sur quatre noms et diffèrent sur `.idea` et `.casaeditor`.
- Ce qu'ils font en commun : écarter des dossiers du Content Browser. A les écarte du scan, B seulement de l'affichage, et pas de la recherche (D7).
- Qui appelle A : `ScanDirectory`, `Refresh`. Qui appelle B : `BuildTreeItem`, `RefreshAssetList`.
- Systèmes qui en dépendent : S31.
- Piste : une seule liste, lue par le scan.
- Classement : code (deux listes d'exclusion définies séparément)

#### S32 — Pilotage à distance et automation

Audit : [retrodoc-review-remote-control-and-automation.md](retrodoc-review-remote-control-and-automation.md), partie 3.1.

##### S32-X1 — Six copies du refus en mode Play et cinq de « résoudre puis ouvrir l'asset »
- Fichiers : `EditorRemoteEditCommands.cs:334-340`, `EditorRemoteMaterialCommands.cs:253-270`, `EditorRemoteParticleCommands.cs:265-282`, `EditorRemoteSoundCommands.cs:333-350`, `EditorRemoteScreenCommands.cs:69-72, 298-307`, `EditorRemoteEntityAssetCommands.cs:41-44, 216-225`
- Symboles : `RequireEditable` (quatre méthodes privées identiques), tests en ligne de `screen.set_property` et `entity_asset.*` ; `OpenMaterial`, `OpenParticle`, `OpenScreen`, `OpenSound`, début de `OpenEntityAsset`
- Preuve : même corps `if (host.IsPlaySessionActive) throw new EditorRemoteRefusedException(RemoteErrorReasons.PlayModeActive, "The editor is in play mode: call play.stop first.");` ; même suite `EditorRemoteAssets.Resolve(host.ProjectDirectory, call.GetString("asset", 260), <type>)` puis `if (host.OpenAsset(asset.FullPath, asset.Type) == null) throw ... "could not be opened: see logs.read."`.
- Systèmes qui en dépendent : S32 ; appelés par chaque commande d'écriture de leur famille.
- Piste : une aide commune dans `EditorRemoteReadCommands` (où vivent déjà `RequireWorld` et `RequireEntity`).
- Classement : code (même garde et même ouverture recopiées)

##### S32-X2 — `component.add` et `entity_asset.add_component`, `property.set` et `entity_asset.set_property`
- Fichiers : `EditorRemoteEditCommands.cs:214-247, 274-291, 350-352` ; `EditorRemoteEntityAssetCommands.cs:94-110, 121-164, 254-256`
- Symboles : gestionnaires des quatre commandes, deux `RequireComponent` privés identiques
- Preuve : même calcul du placement (`parent_component_id` → `Child`, `SceneComponent` sans racine → `Root`, sinon `List`) avec les mêmes messages ; même suite `FindEditableProperty` → `ConvertPropertyValue` → `EditorWorldOperations.SetProperty` avec le même libellé `$"Edit {GetTypeName(component)} {property.DisplayName}"`.
- Systèmes qui en dépendent : S32, édition du monde (S30 selon `retrodoc-review-world-editing.md`).
- Piste : extraire le placement et l'édition de propriété, paramétrés par le contexte d'historique et la sélection.
- Classement : code (mêmes gestionnaires recopiés entre deux familles)

##### S32-X3 — Deux contrôles de chemin dans le projet et deux rédactions du refus de lien
- Fichiers : `CasaEngine.Editor/Remote/EditorRemoteValidation.cs:65-105, 246-290` ; `EditorRemoteAssetCreation.cs:95-114`
- Symboles : `TryResolveInsideProject`, `TryResolveAutomationPath`, `LinkRefusal`, `HasOnlyPlainSegments`
- Preuve : le test de confinement (`GetRelativePath`, `".."`, `IsPathRooted`) est écrit deux fois (79-83 et 257-270) ; le texte du refus de lien existe en `LinkRefusal` (102-104) et en ligne (281-283) ; `HasOnlyPlainSegments` refait le test « finit par un point ou un blanc » que `IsFreeOfLinksBelowRoot` fait déjà (133-143), et ajoute le segment vide.
- Systèmes qui en dépendent : S32 (commandes et options de l'automation), ouverture `--open-asset` au démarrage.
- Piste : un seul cœur de confinement, deux façades (chemin relatif, chemin absolu).
- Classement : code (même confinement de chemin écrit deux fois)

##### S32-X4 — Trois façons de créer un asset et de revenir en arrière
- Fichiers : `GameEditor.Remote.cs:515-543, 588-614, 661-667` ; `EditorRemoteEntityAssets.cs:64-115` ; `EditorRemoteMaterialCommands.cs:39-58`
- Symboles : `CreateParticleAsset`, `CreateSoundAsset`, `EditorRemoteEntityAssets.Create`, gestionnaire de `material.create`
- Preuve : voir D4 : réservation puis écriture puis catalogue dans les trois premiers, avec deux retours arrière différents (`Remove` sur exceptions d'E/S, `TryRemoveEntry` sur toute exception) ; aucun pour le matériau.
- Systèmes qui en dépendent : S32, catalogue d'assets.
- Piste : généraliser `EditorRemoteEntityAssets.Create` (écrivain et sauvegarde passés en délégués) aux quatre types.
- Classement : code (même création avec retour arrière, trois copies)

#### S33 — Démos et projets d'exemple

Audit : [retrodoc-review-demos-and-samples.md](retrodoc-review-demos-and-samples.md), partie 3.1.

##### S33-X1 — `CreateOrientationFromForward` écrit cinq fois
- Fichiers : `CasaEngine.Demos/DemoSceneLightRig.cs:64-87` ; `Demos/MaterialDemo.cs:618-641` ; `Demos/SkinnedMeshDemo.cs:439-461` ; `Demos/SkeletalAnimationBlendingDemo.cs:592-614` ; `Demos/StaticShadowValidationDemo.cs:731-753`
- Symboles : cinq `private static Quaternion CreateOrientationFromForward(Vector3 forward)`
- Preuve : `DemoSceneLightRig.cs` et `MaterialDemo.cs` lus : même corps (seuil `0.0001f`, `Vector3.Forward`, `0.9999f`, `CreateFromAxisAngle(Vector3.Up, MathHelper.Pi)`, `Acos`) ; les trois autres ont une empreinte `md5sum` identique entre elles sur les 24 lignes depuis leur déclaration.
- Ce qu'ils font en commun : tourner une lumière directionnelle vers une direction donnée.
- Qui appelle : `DemoSceneLightRig.AddDirectionalLight` (54), `MaterialDemo` (603), `SkinnedMeshDemo` (160, 174), `SkeletalAnimationBlendingDemo` (582), `StaticShadowValidationDemo` (719).
- Systèmes qui en dépendent : S33 (éclairage des démos), S11 (lumières).
- Piste : `DemoSceneLightRig.AddDirectionalLight` est déjà `internal` ; l'ancien audit `analysis-example-project.md:25` comptait deux copies, il y en a cinq.
- Classement : code (même méthode privée écrite cinq fois)

##### S33-X2 — L'attaque de cutscene écrite deux fois, avec deux écarts
- Fichiers : `CasaEngine.Demos/Demos/CutsceneGesturesDemo.cs:203-258` ; `CutsceneManualClockDemo.cs:249-292`
- Symboles : `CutsceneGesturesDemo.CreateAsset`, `CutsceneManualClockDemo.CreateAsset`
- Preuve : même séquence (`FaceEntity`, `Parallel` de `MoveRelative` et `PlayClip`, `Event "arrived"`, `PlayClip` attendu, `Event "hit"`, `PlaySound`, `MoveBy (0, 0, 0.8)`, `RestoreTransform`, `Event "done"`), mêmes rôles ; écarts : `Seconds = 0.3f` (Gestures, 216) contre `0.2f` (ManualClock, 260) pour `FaceEntity`, et `PlaySound` sur la tête avec `Bone = HitBone, Follow = true` (Gestures, 243) contre `PlaySound … EntityName = target` sans os (ManualClock, 280).
- Ce qu'ils font en commun : construire en code le même asset d'attaque.
- Qui appelle : chaque démo pour elle-même.
- Systèmes qui en dépendent : S22, S33.
- Piste : `demos-check-notes.md:67` dit « The attack of the gestures demo » ; les écarts ci-dessus le contredisent (section 4).
- Classement : code (même asset construit en code deux fois)

##### S33-X3 — Le même clip MDEC dans quatre samples
- Fichiers : `Projects/VideoSample/Videos/clip.mdecvideo`, `VideoSpriteSample/Videos/clip.mdecvideo`, `VideoSpriteExitSample/Videos/clip.mdecvideo`, `VideoCameraTrackSample/Videos/clip.mdecvideo`
- Symboles : aucun (données)
- Preuve : `sha1sum` identique pour les quatre (`021a0e465bb07628dfa97d6872789d27a5ac05c3`) ; `VideoAudioSample/Videos/beeps.mdecvideo` diffère (`4655a601…`). Les README le disent (`VideoSpriteExitSample/README.md:13`, `VideoSpriteSample/README.md:13`, `VideoCameraTrackSample/README.md:14`).
- Ce qu'ils font en commun : un même fichier généré par `CasaEngine.Tests/Video/VideoSampleClip.cs` (README), copié dans chaque projet.
- Qui appelle : les tests de données de chaque sample (README).
- Systèmes qui en dépendent : S21.
- Piste : copie voulue (un projet de données est autonome) ; à garder comme fait.
- Classement : code (même fichier de données copié quatre fois)

#### S34 — Outillage du dépôt

Audit : [retrodoc-review-repo-tooling.md](retrodoc-review-repo-tooling.md), partie 3.1.

##### S34-X1 — Placement d'un volume de collision recalculé en Python, copie de `SpriteCollisionHelper.UpdateBodyTransformation`
- Fichiers : `Tools/migrate-sprite-collisions-to-keyframes.py`, `CasaEngine/Framework/Scene/Entities/Components/SpriteCollisionHelper.cs`.
- Symboles : `build_fixtures_for_sprite` (Python) ; `SpriteCollisionHelper.UpdateBodyTransformation` et `GetShapeHalfExtents` (C#).
- Preuve : `Tools/migrate-sprite-collisions-to-keyframes.py:179-180` : `local_x = location_x - hotspot_x + w / 2.0` et `local_y = -(location_y - hotspot_y + h / 2.0)` ; cercle `:189-190` avec `radius`. `SpriteCollisionHelper.cs:35-36` : `position.X + (collision2d.LocalPosition.X - origin.X + halfWidth) * scale.X` et `position.Y - (collision2d.LocalPosition.Y - origin.Y + halfHeight) * scale.Y` ; `:54-56` : demi-étendue d'un cercle = `circle.Radius`.
- En commun : même formule (coin haut-gauche moins origine plus demi-taille, Y inversé), même traitement du cercle par son rayon. La docstring le revendique : `:7-8` « reproducing exactly the placement that SpriteCollisionHelper.UpdateBodyTransformation used to compute ».
- Appelants : le script n'a pas d'appelant dans le dépôt (outil ponctuel, cité par `CasaEngine.Tests/Physics/RpgDemoCollisionKeyframesTests.cs:21`) ; `UpdateBodyTransformation` est appelé par `StaticSpriteComponent.cs:336` et `:611` (sortie `rg`).
- Systèmes dépendants : sprites 2D, animation 2D, physique (S34 et les systèmes des sprites et de l'animation 2D).
- Faits : la cohérence est vérifiée par `RpgDemoCollisionKeyframesTests.SwordKeyframe_PlacesTheVolumeLikeTheSpriteHelperDid` (`RpgDemoCollisionKeyframesTests.cs:124-151`), sur les assets déjà migrés, pas sur le script.
- Piste : doublon assumé d'une migration ponctuelle ; à garder tel quel ou à retirer si la migration est close (question à l'auteur).
- Classement : code (même calcul recopié en Python)

##### S34-X2 — Écriture de `collision_keyframes` en texte Python, à côté du sérialiseur de l'éditeur
- Fichiers : `Tools/migrate-sprite-collisions-to-keyframes.py`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`.
- Symboles : `build_fixtures_for_sprite`, `build_collision_keyframes_block`, `insert_collision_keyframes` (Python) ; `EditorAssetJsonSerializer.SaveAnimation2dCollisionKeyframeData` et `EditorEntityJsonSerializer.SaveColliderFixture` (C#).
- Preuve : Python construit le JSON à la main, `:205-226` (`"shape"`, `"local_position"`, `"local_rotation"`, `"collision_profile"`, `"tag"`) et `:277-282` (`"time_seconds"`, `"fixtures"`), puis l'insère par recherche de texte (`:292-375`). C# : `EditorAssetJsonSerializer.cs:247` `node.Add("collision_keyframes", collisionKeyframesArrayNode);`, `:257` `EditorEntityJsonSerializer.SaveColliderFixture(fixture, fixtureNode);`, `:263-264` `["time_seconds"]`, `["fixtures"]`.
- En commun : les deux produisent le tableau `collision_keyframes` d'un `.anim2d`. Le script imite aussi le formatage des nombres du writer du moteur (`:64-66` « Render a number the way the engine's JSON writer does »).
- Appelants : le script, aucun ; `SaveAnimation2dCollisionKeyframeData` est appelé dans `EditorAssetJsonSerializer.cs:244`. Le chargement des deux sorties passe par `Animation2dData.Load` (`Animation2dData.cs:274-284`, sortie `rg`).
- Systèmes dépendants : animation 2D (format `.anim2d`), éditeur (sauvegarde des assets).
- Faits : je n'ai pas lu `SaveColliderFixture` ; l'identité clé par clé des deux sorties n'est pas vérifiée.
- Piste : toute évolution du format de fixture doit toucher les deux ; à signaler si le script reste en service.
- Classement : code (même écriture de format recopiée en Python)

##### S34-X3 — Lecture de `.sprite` (`hotspot`, `collisions`) refaite en Python
- Fichiers : `Tools/migrate-sprite-collisions-to-keyframes.py`, `CasaEngine/Framework/Assets/Sprites/SpriteData.cs`.
- Symboles : `load_sprites` (Python) ; chargement de `SpriteData` (C#, méthode non lue en entier).
- Preuve : `Tools/migrate-sprite-collisions-to-keyframes.py:140-141` : `hotspot=data.get("hotspot") or {"x": 0, "y": 0}`, `collisions=data.get("collisions") or []`. `SpriteData.cs:59` : `Origin = element["hotspot"].GetPoint();`, `:62` : `if (element.TryGetValue("collisions", out var collisionsElement))`.
- En commun : lecture des mêmes champs. Différence relevée : le script remplace un `hotspot` absent par (0, 0) ; `SpriteData.cs:59` l'indexe directement (comportement sur absence non vérifié).
- Appelants : le script, aucun ; `SpriteData` est le chargeur du moteur.
- Systèmes dépendants : sprites 2D.
- Piste : même remarque que X1 et X2, doublon lié au caractère ponctuel du script.
- Classement : code (même lecture de .sprite recopiée en Python)

##### S34-X4 — Deux blocs de `check-docs.sh` répètent le même parcours d'en-tête
- Fichier : `Tools/check-docs.sh`.
- Symboles : bloc « header block » et bloc « verification line ».
- Preuve : `Tools/check-docs.sh:158-162` et `:172-176` sont identiques (`while IFS= read -r f`, filtre `docs/engine/*|docs/editor/*|docs/architecture/*|docs/tutorials/*`, exclusion de `README.md`, `in_scope`, `top="$(head -n 12 "$f")"`) ; seuls le motif (`:164` `*"Status:"*"Verified against:"*` contre `:178` `*"**Verification:**"*`) et le type de violation diffèrent.
- En commun : même liste de dossiers de documents, codée deux fois ; la même liste apparaît une troisième fois dans le motif `rg` de `:147` (`docs/(engine|editor|architecture|tutorials)/`).
- Appelants : le script entier, lancé à la main ou par les agents (`AGENTS.md`, `openspec/config.yaml` le citent, sortie `rg -l "check-docs"`).
- Systèmes dépendants : documentation du dépôt.
- Piste : un ajout de dossier de documents demande trois modifications dans le même script.
- Classement : code (même parcours d'en-tête dans deux blocs)

#### Entre systèmes

Audit : [retrodoc-review-cross-system.md](retrodoc-review-cross-system.md).

##### T1 — États de fusion additif et soustractif : deux copies de plus
- Fichiers et symboles : A = `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs` `AdditiveBlendState`, `SubtractiveBlendState`, `GetBlendState` ; B = `CasaEngine.Editor/Runtime/Overlays/CutsceneScreenFadeOverlay.cs` `AdditiveBlendState`, `SubtractiveBlendState`, `OpaqueBlendState`, `GetBlendState` ; C = `CasaEngine/Framework/UI/Backend/MonoGame/CasaMonoGameRenderInterop.cs` `BlendMap[BlendType.Subtractive]`
- Systèmes et audits : A relève de S15 (`retrodoc-review-sprites.md`), B de S22 (`retrodoc-review-cutscenes.md`, qui cite le fichier dans ses recherches, ligne 29), C de S24 (`retrodoc-review-ui-screens.md`)
- Preuve : A `SpriteRendererComponent.cs:135-157`, `ColorBlendFunction = BlendFunction.ReverseSubtract` (150) et `GetBlendState` (437-443) ; B `CutsceneScreenFadeOverlay.cs:38-59`, « Copy of SpriteRendererComponent.AdditiveBlendState » (37) et « Copy of SpriteRendererComponent.SubtractiveBlendState » (48), `GetBlendState` (82-91) ; C `CasaMonoGameRenderInterop.cs:37-48`, `ColorBlendFunction = BlendFunction.ReverseSubtract`, `AlphaSourceBlend = Blend.Zero`, `AlphaDestinationBlend = Blend.One`
- Ce qu'ils font en commun : le soustractif « dst - src » sur la couleur, alpha de la cible gardé (`Add`, `Zero`, `One`) ; A et B ont aussi le même additif et la même table `SpriteBlendMode` vers `BlendState`
- Différences : B est une copie déclarée, qu'un test compare champ par champ (remarque de `CutsceneScreenFadeOverlay.cs:18-19`, test non lu) ; C n'a pas d'additif de cette forme et n'est pas rattaché à `SpriteBlendMode` mais à `BlendType`. Avec S13 (`SkinnedMaterialCoverage.cs:18-41`, R5), il y a quatre définitions du soustractif.
- Qui appelle A : `SpriteRendererComponent` lui-même. Qui appelle B : `CutsceneScreenFadeOverlay.Draw` (ligne 121), créé par `CutsceneAssetInspectorPanel.cs:1382`. Qui appelle C : `CasaDrawStateController.cs:47` (`rg`)
- Systèmes qui en dépendent : S15, S18 (voile et couches), S22 (aperçu de cutscene), S24 (UI), S13
- Piste : une source unique des états « PSX » visible de l'éditeur et du backend UI, à confirmer avec R5 ; la décision reste à l'auteur.
- Classement : code (mêmes états de fusion recopiés en constantes, dont une copie annoncée dans le code)

##### T2 — Écriture JSON de `Vector3` et `Color` recopiée dans sept systèmes, avec deux formats de couleur
- Fichiers et symboles : A = `CasaEngine/Framework/Rendering/Environment/WorldEnvironmentSettings.cs` `SaveColor`, `SaveVector3` ; B = `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs` `SaveColor`, `SaveVector3` ; C = `CasaEngine/Framework/Particles/Serialization/ParticleEffectAssetJsonSerializer.cs` `SaveColor`, `SaveVector3` ; D = `CasaEngine/Framework/Materials/Serialization/MaterialValueJsonSerializer.cs` `SaveColor`, `SaveVector3` ; E = `CasaEngine/Framework/Assets/Animations/AnimationAuthoringJsonSerialization.cs` `SaveVector3` (public) ; F = `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerStateSnapshot.cs` `SaveVector3`
- Systèmes et audits : A relève de S11 (`retrodoc-review-environment-and-sky.md`), B de S22 (`retrodoc-review-cutscenes.md`), C de S19 (`retrodoc-review-particles.md`), D de S12 (`retrodoc-review-materials-and-shaders.md`), E de S14 (`retrodoc-review-skeletal-animation.md`), F de S06 (`retrodoc-review-character-motion.md`)
- Preuve : A `WorldEnvironmentSettings.cs:303-322` ; B `CutsceneAssetJsonSerializer.cs:994-997` (`return new JArray(color.R, color.G, color.B, color.A);`) et `1091-1099` ; C `ParticleEffectAssetJsonSerializer.cs:466-481` ; D `MaterialValueJsonSerializer.cs:77-99` ; E `AnimationAuthoringJsonSerialization.cs:10-18` ; F `CharacterControllerStateSnapshot.cs:109-117` ; tous `["x"] = value.X, ["y"] = value.Y, ["z"] = value.Z` pour le vecteur et `["r"]…["a"]` pour la couleur, sauf B
- Ce qu'ils font en commun : écrire un vecteur en objet `{x, y, z}` et une couleur en objet `{r, g, b, a}`, la forme que lit `JsonHelper.GetVector3` / `GetColor` (`CasaEngine/Core/Serialization/JsonHelper.cs:92-133`, S09)
- Différences : B écrit la couleur en tableau `[r, g, b, a]`, comme `EditorAssetJsonSerializer.SaveFadeColor` (`EditorAssetJsonSerializer.cs:697`) ; `JsonHelper` (S09) n'a que des lecteurs, aucun écrivain ; E est public et appelé hors de son fichier (`AnimationClipAsset.cs:202`), les autres sont privés. S11-X6 a vu les copies de S11 seulement.
- Qui appelle A à F : les méthodes `Save` de chaque fichier (`rg`, par exemple `CharacterControllerStateSnapshot.cs:35, 39, 50, 52`, `AnimationAuthoringJsonSerialization.cs:35, 37`)
- Systèmes qui en dépendent : S06, S10 (`ColorPipelineSettings.cs`, `ShadowSettings.cs` portent aussi `["x"] = …`, d'après `rg -l`), S11, S12, S14, S19, S22
- Piste : des écrivains symétriques des lecteurs de `JsonHelper`, si l'auteur veut une seule forme ; le format tableau des couleurs de cutscene est un format d'asset, à ne pas changer sans note de migration (AGENTS.md §9.7).
- Classement : code (mêmes écrivains JSON privés recopiés fichier par fichier)

##### T3 — Lecture d'une valeur JSON avec valeur par défaut : trois règles
- Fichiers et symboles : A = `CasaEngine/Engine/Physics/PhysicsDefinition.cs` `GetSingleOrDefault`, `GetBooleanOrDefault`, `GetVector3OrDefault` ; B = `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerSettings.cs` `ReadSingle`, `ReadUInt32`, `ReadBoolean` ; C = `CasaEngine/Framework/Scene/Entities/Components/DepthSortable2DComponent.cs` `ReadInt32`, `ReadSingle`, `ReadVector2`
- Systèmes et audits : A relève de S05 (`retrodoc-review-physics-and-collision.md`), B de S06 (`retrodoc-review-character-motion.md`), C de S15 (`retrodoc-review-sprites.md`)
- Preuve : A `PhysicsDefinition.cs:79-92`, `return element[key] is { } token ? token.GetSingle() : defaultValue;` ; B `CharacterControllerSettings.cs:355-368`, `return element[propertyName]?.Value<float>() ?? defaultValue;` ; C `DepthSortable2DComponent.cs:158-186`, entier ou flottant JSON, sinon `float.TryParse(token.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, …)`, sinon valeur par défaut
- Ce qu'ils font en commun : lire une clé optionnelle d'un `JObject`, ou rendre la valeur par défaut si elle manque
- Différences : sur une valeur du mauvais type, A et B lèvent (conversion de `JsonHelper` ou de `Value<T>`), C accepte une chaîne numérique et retombe sinon sur la valeur par défaut, sans rien signaler. Aucun ne journalise. `TileMapDepthSettings.ReadInt32` / `ReadBoolean` (`TileMapDepthSettings.cs:262-292`, S17) applique une quatrième règle (texte des propriétés Tiled, avertissement `WarnInvalidValue`).
- Qui appelle A : `PhysicsDefinition.cs:61-68` (`rg`). Qui appelle B : `CharacterControllerSettings.cs:211-222` et suivantes (`rg`). Qui appelle C : `DepthSortable2DComponent.cs:89-94` (`rg`)
- Systèmes qui en dépendent : S05, S06, S15, S17
- Piste : une aide commune dans `CasaEngine/Core/Serialization` changerait la tolérance de l'un des trois ; choisir d'abord la règle, à trancher par l'auteur.
- Classement : code (mêmes aides de lecture avec valeur par défaut, écrites trois fois avec des tolérances différentes)

##### T4 — Choix de l'axe haut : une quatrième copie, avec un autre repli, dans le contrôleur de personnage
- Fichiers et symboles : A = `CasaEngine/Engine/Physics/CollisionTriangleMesh.cs` `AxisIndexOf`, `Component` ; B = `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs` `AxisIndexOf`, `AxisVector`, `ResolveHorizontalAxes` ; C = `CasaEngine.EditorServices/AssetPreview/CollisionMeshPreviewRasterizer.cs` `Component` et le calcul d'axes de `Render`
- Systèmes et audits : A relève de S05 (`retrodoc-review-physics-and-collision.md`, X1), B de S06 (`retrodoc-review-character-motion.md`), C n'est rattaché à aucun système (`retrodoc-audit-systems.md:1209`, « Classifieur `AssetPreview` … lu par recherche seulement »)
- Preuve : A `CollisionTriangleMesh.cs:330-365`, lève `ArgumentException` hors de ±X/Y/Z ; B `CharacterControllerComponent.cs:792-813`, « Unknown/non-axis-aligned up: default to Y » (lignes 804-805), et `ResolveHorizontalAxes` (775-790), axes dans l'ordre X, Y, Z ; C `CollisionMeshPreviewRasterizer.cs:54-56` (`CodeFromUp(mesh.Up) / 2`, puis `(upAxis + 1) % 3` et `(upAxis + 2) % 3`) et `183-188`
- Ce qu'ils font en commun : trouver l'indice de l'axe haut et en déduire les deux axes horizontaux
- Différences : B ne lève pas et prend Y pour un axe inconnu ; B range les horizontaux en X puis Z pour Y haut, C en Z puis X ; C passe par le code du format de fichier et non par `AxisIndexOf`
- Qui appelle A : `CollisionTriangleMesh`, `HeightGridCollisionField` (S05-X1). Qui appelle B : `ResolveHorizontalAxes`, depuis `ResolveUp()` (`CharacterControllerComponent.cs:767-769`). Qui appelle C : `AssetPreviewReader.cs:658` (`rg`)
- Systèmes qui en dépendent : S05, S06, l'aperçu d'assets de l'éditeur
- Piste : S05-X1 propose déjà les aides internes de A ; B pourrait les rejoindre si l'auteur accepte une exception à la place du repli sur Y.
- Classement : code (même calcul d'indice d'axe recopié, avec un autre repli)

##### T5 — Mesure du temps écoulé en millisecondes recopiée dans cinq systèmes
- Fichiers et symboles : A = `CasaEngine/Framework/Application/CasaEngineGame.cs` `GetElapsedMilliseconds` ; B = `CasaEngine/Framework/Rendering/DefaultViewPipeline.cs` `GetElapsedMilliseconds` ; C = `CasaEngine/Framework/Rendering/RenderPipeline.cs` `GetElapsedMilliseconds` ; D = `CasaEngine/Framework/AI/Navigation/SteeringPerformanceDiagnostics.cs` `GetElapsedMilliseconds` (public) ; E = trois copies de S19 (`ParticleSystemComponent.cs:419`, `ParticleRuntimeInstance.cs:279`, `ParticleRendererComponent.cs:363`)
- Systèmes et audits : A relève de S01 (`retrodoc-review-application-and-game-loop.md`), B de S03 (`retrodoc-review-cameras-and-views.md` ; `retrodoc-review-render-pipeline.md:65` le dit « S03, déjà revu »), C de S10 (`retrodoc-review-render-pipeline.md`), D de S25 (`retrodoc-review-ai-navigation.md`), E de S19 (`retrodoc-review-particles.md`, X4, qui ne voit que les copies internes)
- Preuve : A `CasaEngineGame.cs:1469-1471`, B `DefaultViewPipeline.cs:170-172`, C `RenderPipeline.cs:1449-1451`, D `SteeringPerformanceDiagnostics.cs:321-323`, E aux lignes citées ; tous `(Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency`
- Ce qu'ils font en commun : convertir un écart de `Stopwatch.GetTimestamp()` en millisecondes
- Différences : aucune dans la formule. `Line3dRendererComponent.cs:122` l'écrit en ligne. `IblCubeGenerator.cs:241, 283` et `IblCache.cs:235` (S11) utilisent l'API de .NET `Stopwatch.GetElapsedTime(start).TotalMilliseconds`, qui fait la même chose.
- Qui appelle A à E : les compteurs de diagnostic de chaque fichier (`rg "GetElapsedMilliseconds("`, non détaillé)
- Systèmes qui en dépendent : S01, S03, S10, S11, S19, S25
- Piste : `Stopwatch.GetElapsedTime` de .NET, déjà utilisé par S11, rendrait les sept copies inutiles ; c'est un doublon de bas risque.
- Classement : code (même formule de millisecondes recopiée)

##### T6 — Orientation vers une direction : une copie dans l'éditeur, à côté de l'aide du socle
- Fichiers et symboles : A = `CasaEngine.Editor/Runtime/PreviewWorldLightRig.cs` `CreateOrientationFromForward` ; B = `CasaEngine.Demos/DemoSceneLightRig.cs` `CreateOrientationFromForward` (et quatre autres copies de démo, S33-X1) ; C = `CasaEngine/Core/Math/Extensions/Geometry3D.cs` `TryGetRotationBetween`
- Systèmes et audits : A n'est rattaché à aucun système par `retrodoc-audit-systems.md` (fichier de `CasaEngine.Editor/Runtime/`, appelé par des aperçus de S02, S12, S13, S14, S19 et S31) ; B relève de S33 (`retrodoc-review-demos-and-samples.md`, X1) ; C de S27 (`retrodoc-review-core-utilities.md`, X5)
- Preuve : A `PreviewWorldLightRig.cs:123-140` ; B `DemoSceneLightRig.cs:64-87` ; C `Geometry3D.cs:92-133` ; tous `Vector3.Cross(…)` puis `Quaternion.CreateFromAxisAngle(axis, MathF.Acos(dot))`, identité près de `dot = 1`, demi-tour près de `dot = -1`
- Ce qu'ils font en commun : la rotation qui amène `Vector3.Forward` sur une direction donnée
- Différences : A ne teste pas un vecteur nul avant `Normalize`, B le fait (`LengthSquared() <= 0.0001f`) ; A et B prennent `Vector3.Up` comme axe du demi-tour, C le calcule par `Cross(from, Vector3.Up)`, avec un repli sur `Right` ; les seuils diffèrent (`0.9999f` contre `MathUtils.Epsilon`)
- Qui appelle A : `PreviewWorldLightRig.cs:53, 112` ; `AddDefaultLights` est appelé par `AnimationClipPreviewPanel.cs:558`, `EntityAssetEditorPanel.cs:307`, `ModelPreviewViewport.cs:225`, `MaterialPreviewViewport.cs:121`, `ParticlePreviewViewport.cs:359`, `ParticleSceneThumbnailRenderer.cs:245`. Qui appelle B : `DemoSceneLightRig.AddDirectionalLight`. Qui appelle C : aucun appelant dans `CasaEngine/`, `CasaEngine.Editor/`, `CasaEngine.Demos/` (`rg "TryGetRotationBetween"`)
- Systèmes qui en dépendent : tous les aperçus 3D de l'éditeur, les démos, S27
- Piste : C est la version la plus robuste (S27-X5) et n'a pas d'appelant ; A et les cinq copies de S33 pourraient l'appeler, sur décision de l'auteur.
- Classement : code (même construction de quaternion recopiée à côté d'une aide du socle sans appelant)

##### T7 — Scène d'aperçu des particules écrite deux fois : panneau et vignette
- Fichiers et symboles : A = `CasaEngine.Editor/Controls/ParticlePreviewViewport.cs` `EnsurePreviewSceneCreated`, `HasLoopingEmitter` ; B = `CasaEngine.Editor/ContentBrowser/Services/ParticleSceneThumbnailRenderer.cs` `EnsurePreviewSceneCreated`, `HasLoopingEmitter`
- Systèmes et audits : A relève de S19 (`retrodoc-review-particles.md`), B de S31 (`retrodoc-review-content-browser.md`)
- Preuve : A `ParticlePreviewViewport.cs:350-377` et `575-586` ; B `ParticleSceneThumbnailRenderer.cs:236-263` et `383-394` ; même `_previewWorldDriver.Rebuild(world => { PreviewWorldLightRig.AddDefaultLights(world); … new ParticleSystemComponent { PlayOnStart = false, … SimulateInEditor = true, … ColorTint = Color.White } … })`, même boucle `if (particleAsset.Emitters[emitterIndex].Looping) return true;`
- Ce qu'ils font en commun : bâtir le monde d'aperçu d'un `.particle` (lumières, une entité, un `ParticleSystemComponent` racine) et dire si un émetteur boucle
- Différences : le nom de l'entité ; A prend `Looping` et `SimulationSpeed` de ses réglages, B force `Looping = true` et `SimulationSpeed = 1.0f` ; A appelle `ResetPreviewTransform()` après la construction
- Qui appelle A : `ParticlePreviewViewport.cs:204` pour `HasLoopingEmitter` (`rg`). Qui appelle B : `ParticleSceneThumbnailRenderer.cs:175` et `EnsureRenderViewCreated` (`rg`)
- Systèmes qui en dépendent : S19 (document de particule), S31 (vignettes)
- Piste : c'est le pendant pour les particules de S15-X6 (sprites) ; un constructeur de scène d'aperçu partagé par type servirait aux deux couples (R9).
- Classement : code (même construction de scène d'aperçu et même boucle dans deux classes)

##### T8 — Analyse d'une couleur « r, g, b[, a] » tapée dans l'éditeur, écrite trois fois
- Fichiers et symboles : A = `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs` `TryParseColor` ; B = `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs` `TryParseColor` ; C = `CasaEngine.EditorServices/Cutscenes/CutsceneActionProperty.cs` `TryParseColor`
- Systèmes et audits : A relève de S12 (`retrodoc-review-materials-and-shaders.md`), B de S19 (`retrodoc-review-particles.md`), C de S22 (`retrodoc-review-cutscenes.md`)
- Preuve : A `MaterialAssetInspectorPanel.cs:863-884` (`value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)`, `tokens.Length is not 3 and not 4`, `byte.TryParse(…, NumberStyles.Integer, CultureInfo.InvariantCulture, …)`) ; B `ParticleAssetInspectorPanel.cs:1425-1450` (même découpage, même contrôle, `stackalloc byte[4]`) ; C `CutsceneActionProperty.cs:353-376` (`trimmed.Split(',')`, `parts.Length is 3 or 4`, `TryParseChannel`)
- Ce qu'ils font en commun : lire 3 ou 4 octets séparés par des virgules, alpha 255 par défaut
- Différences : A ne rend pas de message, B et C en rendent un, avec deux formulations ; A et B retirent les entrées vides (`RemoveEmptyEntries`), C non (« 1,,2,3 » est refusé par C, accepté par A et B comme trois canaux) ; l'écriture inverse est dans `GameEditor.FormatColor` (`GameEditor.cs:11778-11779`, `"{R},{G},{B},{A}"`) et `CutsceneReadOnlyDocumentBuilder.FormatColor` (`:234-238`, avec des espaces)
- Qui appelle A : `MaterialAssetInspectorPanel.cs:792`. Qui appelle B : `ParticleAssetInspectorPanel.cs:1391, 1530`. Qui appelle C : `CutsceneActionProperty.cs:310` (`rg`)
- Systèmes qui en dépendent : S12, S19, S22, et S32 par les commandes `material.set` et `particle.set` (S32-C2 relève les contrôles de valeurs, pas ce doublon)
- Piste : un analyseur partagé dans `CasaEngine.EditorServices`, avec une seule règle sur les entrées vides, à trancher par l'auteur.
- Classement : code (même analyse de texte de couleur écrite trois fois)

##### T9 — Échappement du balisage MGUI : quinze copies et quatre règles
- Fichiers et symboles : A = `EscapeMarkup` avec `Replace("[", "\\[").Replace("]", "\\]")` dans `AnimationClipPreviewPanel`, `AudioMixerPanel`, `EditorPreferencesPanel`, `MaterialAssetInspectorPanel`, `ParticlePreviewViewport`, `ParticleAssetInspectorPanel`, `UIScreenToolboxPanel`, `UIScreenHierarchyPanel`, `UIScreenPreviewPanel` ; B = `EscapeMarkup` avec `Replace("[", "[[").Replace("]", "]]")` dans `CutsceneAssetInspectorPanel`, `MaterialHierarchyPanel`, `TileMapHierarchyPanel`, `TileMapEditorPanel` ; C = `EntityDetailsPanel.EscapeMarkup`, `Replace("[", "[[")` seulement ; D = `Animation2dAssetInspectorPanel.EscapeMarkup`, `Replace("[", "[[]").Replace("]", "[]]")`
- Systèmes et audits : A relève de S14 (`retrodoc-review-skeletal-animation.md`), S20 (`retrodoc-review-audio.md`), S28 (`retrodoc-review-editor-shell.md`), S12, S19 (`retrodoc-review-particles.md`) et S24 (`retrodoc-review-ui-screens.md`) ; B de S22 (`retrodoc-review-cutscenes.md`), S12 (`retrodoc-review-materials-and-shaders.md`) et S17 (`retrodoc-review-tilemaps.md`) ; C de S29 (`retrodoc-review-world-editing.md`) ; D de S16 (`retrodoc-review-animation2d.md`)
- Preuve : `AnimationClipPreviewPanel.cs:984-985`, `MaterialAssetInspectorPanel.cs:993-994`, `UIScreenPreviewPanel.cs:1011-1014` (A) ; `CutsceneAssetInspectorPanel.cs:2575-2580`, `TileMapEditorPanel.cs:1022-1027` (B) ; `EntityDetailsPanel.cs:1568-1571` (C) ; `Animation2dAssetInspectorPanel.cs:4159-4164` (D)
- Ce qu'ils font en commun : protéger un texte affiché dans un `MGTextBlock` contre l'interprétation des crochets
- Différences : quatre syntaxes d'échappement pour le même analyseur de MGUI. Au moins trois sont fausses pour lui, et je ne sais pas lesquelles : je n'ai pas lu la grammaire de MGUI (sous-module hors périmètre ; ses tests `MGUI.Tests/Text/FormattedText*` n'ont pas été ouverts au-delà d'une recherche). `MaterialAssetInspectorPanel` (A) et `MaterialHierarchyPanel` (B) sont dans le même système et n'échappent pas de la même façon. S29 cite la règle C (`retrodoc-review-world-editing.md:212`) sans la comparer.
- Qui appelle : de 2 à 13 appels par fichier (`rg -c "EscapeMarkup("`), pour des noms d'asset, d'entité, de piste ou des messages
- Systèmes qui en dépendent : S12, S14, S16, S17, S19, S20, S22, S24, S28, S29
- Piste : vérifier dans MGUI la syntaxe d'échappement réelle, puis une seule aide partagée ; c'est sans doute le doublon le plus utile à traiter, car il cache peut-être des affichages faux. La décision reste à l'auteur.
- Classement : code (même méthode privée d'échappement recopiée quinze fois avec quatre variantes)

##### T10 — Chemin relatif au projet calculé deux fois à l'identique
- Fichiers et symboles : A = `CasaEngine.EditorServices/EditorAssetImportService.cs` `GetRelativeProjectPath` ; B = `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs` `GetRelativeProjectPath`
- Systèmes et audits : A relève de S09 (`retrodoc-review-assets.md`), B de S31 (`retrodoc-review-content-browser.md`)
- Preuve : A `EditorAssetImportService.cs:1147-1155`, B `FileOperationService.cs:1014-1022` ; même texte : `throw new InvalidOperationException("Project path is not configured.");` puis `return Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);`
- Ce qu'ils font en commun : tout
- Différences : aucune relevée. D'autres endroits font `Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath)` en ligne, sans le contrôle (`SoundAssetInspectorPanel.cs:139`, `MaterialAssetInspectorPanel.cs:840`)
- Qui appelle A : `EditorAssetImportService.cs:103, 196, 206, 523, 539, 563, 577, 603, 762, 963, 1006`. Qui appelle B : `FileOperationService.cs:1193` (`rg`)
- Systèmes qui en dépendent : S09 (import), S31 (catalogue après opération de fichier)
- Piste : une aide unique côté `EditorServices`, avec T11 ; bas risque.
- Classement : code (méthode identique dans deux services)

##### T11 — Double recherche dans le catalogue par nom de fichier, recopiée dans une quinzaine de fichiers
- Fichiers et symboles : A = `CasaEngine.Editor/GameEditor.cs` (18 occurrences, dont `TryResolveProjectAsset…` lignes 11240-11252 et `NormalizeAssetPath` 11265-11269) ; B = `CasaEngine.Editor/Controls/AudioMixerPanel.cs` `TryLoadAsset` ; C = `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs` `TryLoadMaterialAsset` ; D = `CasaEngine.Editor/Remote/EditorRemoteAssets.cs` ; contre `CasaEngine/Framework/Assets/AssetCatalog.cs` `GetByFileName`
- Systèmes et audits : A relève de S28 (`retrodoc-review-editor-shell.md`), B de S20 (`retrodoc-review-audio.md`), C de S12 (`retrodoc-review-materials-and-shaders.md`), D de S32 (`retrodoc-review-remote-control-and-automation.md`), le catalogue de S09 (`retrodoc-review-assets.md`)
- Preuve : `AssetCatalog.cs:11` (`new Dictionary<string, AssetInfo>()`, comparateur par défaut, donc exact et sensible à la casse) et `:44-48` ; A `GameEditor.cs:11240-11241` `AssetCatalog.GetByFileName(relativePath) ?? AssetCatalog.GetByFileName(relativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))` ; B `AudioMixerPanel.cs:193-194` ; C `MaterialAssetInspectorPanel.cs:842-843`, même texte ; D `EditorRemoteAssets.cs:61` `GetByFileName(relative) ?? AssetCatalog.GetByFileName(relative.Replace('/', '\\'))`
- Ce qu'ils font en commun : retrouver l'entrée d'un fichier en essayant les deux séparateurs, parce que la clé du catalogue est exacte
- Différences : D remplace `/` par `\`, les autres font l'inverse (séparateur natif vers `/`) ; sous Windows, D et les autres ne se rattrapent donc pas sur les mêmes cas. A, `EntitiesPanel` et `WorldViewportPanel` ajoutent une troisième passe sur tout le catalogue (`OrdinalIgnoreCase`). `rg -c` compte la double recherche dans `GameEditor.cs` (18), `ParticleAssetInspectorPanel.cs` (4), `SpriteAssetInspectorPanel.cs` (4), `WorldViewportPanel.cs` (4), `FileOperationService.cs`, `Animation2dAssetInspectorPanel.cs`, `AssetPreviewPanel.cs`, `AudioMixerPanel.cs`, `CutsceneAssetInspectorPanel.cs`, `EntitiesPanel.cs`, `EntityAssetEditorPanel.cs`, `MaterialAssetInspectorPanel.cs`, `SoundAssetInspectorPanel.cs`, `GameEditor.Remote.cs` (2 chacun), `EditorAssetImportService.cs`, `EditorRemoteAssets.cs` (1)
- Qui appelle : chaque ouverture de document, dépôt, vignette et commande distante (`rg "GetByFileName("`)
- Systèmes qui en dépendent : S02, S12, S15, S16, S19, S20, S22, S28, S29, S31, S32, S09
- Piste : une recherche normalisée dans `AssetCatalog` rendrait les replis inutiles. S29-X6 et S31-C1 n'en voient qu'une partie. C'est un changement de comportement du runtime (S09), à décider par l'auteur.
- Classement : code (même bloc de double recherche recopié dans une quinzaine de fichiers)

##### T12 — Parcours récursif des entités et des composants, recopié entre le moteur, l'éditeur et le pilotage
- Fichiers et symboles : A = `CasaEngine/Framework/Application/CasaEngineGame.cs` `EnumerateEntities` ; B = `CasaEngine.Editor/GameEditor.cs` `EnumerateEntities`, `EnumerateComponents`, `EnumerateSceneComponents` ; C = `CasaEngine.Editor/Controls/EntitiesPanel.cs` `EnumerateEntities` ; D = `CasaEngine.Editor/Remote/EditorRemoteWorldModel.cs` `EnumerateEntities`, `EnumerateComponents`
- Systèmes et audits : A relève de S01 (`retrodoc-review-application-and-game-loop.md`), B de S28 (`retrodoc-review-editor-shell.md`), C de S29 (`retrodoc-review-world-editing.md`), D de S32 (`retrodoc-review-remote-control-and-automation.md`)
- Preuve : A `CasaEngineGame.cs:1474-1484` et B `GameEditor.cs:11803-11813`, même texte (`yield return entity; foreach (var child in EnumerateEntities(entity.Children))`) ; C `EntitiesPanel.cs:770-779`, même corps ; D `EditorRemoteWorldModel.cs:19-31`, racines `root.Parent == null` et `HashSet<Entity> visited` ; composants : B `GameEditor.cs:11816-11848` contre D `EditorRemoteWorldModel.cs:48-71`
- Ce qu'ils font en commun : énumérer une entité et tous ses descendants ; énumérer l'arbre de scène de la racine puis la liste des composants
- Différences : D se protège des cycles et part des seules racines ; pour une `SceneComponent` de la liste, B rend la composante puis ses enfants par `SelectMany` (LINQ), D passe par `EnumerateSceneTree`. Je n'ai pas vérifié si les deux ordres coïncident. Le monde (S02) n'expose pas ce parcours : S03-X1 note déjà qu'il n'a pas de recherche par nom.
- Qui appelle A : `CasaEngineGame.cs:1170, 1318, 1380` (parcours de rechargement de S01-X1). Qui appelle B : `GameEditor.cs:11330, 11350-11351` (automation). Qui appelle C : `EntitiesPanel.cs:754, 926`. Qui appelle D : `EditorRemoteWorldModel.cs:36, 76, 105`, `EditorRemoteReadCommands.cs:37, 55`, `EditorRemoteEntityAssetCommands.cs:68` (`rg`)
- Systèmes qui en dépendent : S01, S02, S28, S29, S32
- Piste : un parcours exposé par `World` ou `Entity`, sans allocation pour les chemins chauds de S01 (AGENTS.md §9.3) ; à trancher par l'auteur.
- Classement : code (même parcours récursif recopié entre moteur, éditeur et pilotage)

##### T13 — Lecture d'une dimension de résolution virtuelle, copiée du projet vers le monde
- Fichiers et symboles : A = `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs` `ReadPositiveDimension` ; B = `CasaEngine/Framework/Scene/World/WorldVirtualResolutionReader.cs` `ReadPositiveDimension`
- Systèmes et audits : A relève de S01 (`retrodoc-review-application-and-game-loop.md`), B de S02 (`retrodoc-review-world-and-entities.md`)
- Preuve : A `ProjectSettingsHelper.cs:115-126`, B `WorldVirtualResolutionReader.cs:67-78` ; même test `token is JValue { Type: JTokenType.Integer, Value: int or long } ? token.Value<long>() : null` puis `value is not (> 0 and <= int.MaxValue)` ; B le dit : « Same rule as the project setting » (ligne 69)
- Ce qu'ils font en commun : tout, sauf le message
- Différences : le message d'erreur (B nomme le monde)
- Qui appelle A : `ProjectSettingsHelper.cs:84-85`. Qui appelle B : `WorldVirtualResolutionReader.cs:48-49`, appelé par `World.cs:1484` (`rg`)
- Systèmes qui en dépendent : S01, S02, S03 (résolution virtuelle)
- Piste : une aide commune qui prend le contexte du message ; copie déclarée, bas risque.
- Classement : code (copie déclarée de la même règle de lecture)

##### T14 — Résolution de conception de l'UI calculée deux fois, avec un garde de plus côté éditeur
- Fichiers et symboles : A = `CasaEngine/Framework/Application/GameManager.cs` `DesignResolutionOf` ; B = `CasaEngine.EditorServices/ScreenEditor/Preview/UIScreenPreviewLayout.cs` `DesignResolutionOf`
- Systèmes et audits : A relève de S01 (`retrodoc-review-application-and-game-loop.md`), B de S24 (`retrodoc-review-ui-screens.md`, éditeur d'écrans)
- Preuve : A `GameManager.cs:481-482` `virtualResolution is { ScaleUI: true } ? new Point(virtualResolution.Width, virtualResolution.Height) : null` ; B `UIScreenPreviewLayout.cs:67-70` `virtualResolution is { ScaleUI: true, Width: > 0, Height: > 0 } ? …`
- Ce qu'ils font en commun : la taille de conception de l'UI quand `ScaleUI` est actif
- Différences : B refuse une largeur ou une hauteur nulle, A la rend telle quelle ; l'aperçu de l'éditeur et le jeu peuvent donc diverger pour une résolution `0 x 0` avec `ScaleUI`. Je n'ai pas vérifié si le chargement des réglages laisse passer un zéro : T13 refuse un zéro à la lecture du JSON, mais pas forcément pour une valeur posée par code.
- Qui appelle A : `GameManager.cs:459`. Qui appelle B : `UIScreenPreviewLayout.cs:47` (`rg`)
- Systèmes qui en dépendent : S01, S24
- Piste : l'éditeur peut appeler A (`internal`, il faudrait l'exposer) pour que l'aperçu suive le jeu ; la décision reste à l'auteur.
- Classement : code (même expression recopiée avec un garde de plus)

##### T16 — Voile d'écran dessiné deux fois : le jeu et l'aperçu de cutscene
- Fichiers et symboles : A = `CasaEngine/Framework/Application/Components/ScreenEffectComponent.cs` `SubmitOverlay`, `GetOrCreatePixelTexture` ; B = `CasaEngine.Editor/Runtime/Overlays/CutsceneScreenFadeOverlay.cs` `Draw`
- Systèmes et audits : A relève de S18 (`retrodoc-review-backdrop-layers-and-screen-effects.md`), B de S22 (`retrodoc-review-cutscenes.md`)
- Preuve : A `ScreenEffectComponent.cs:313-354`, `Service.GetCoveredArea(…)`, `new Color(Service.R, Service.G, Service.B, Service.A)`, `renderer.DrawSprite(…, Service.Blend, ignoresDepth: true)` ; B `CutsceneScreenFadeOverlay.cs:93-130`, `_effect.GetCoveredArea(viewport.Width, viewport.Height, …)`, pixel blanc créé ligne 112, `GetBlendState(_effect.Blend)`, `new Color(_effect.R, _effect.G, _effect.B, _effect.A)`
- Ce qu'ils font en commun : dessiner le voile d'un `ScreenEffectService` (zone couverte, couleur, mode de fusion) avec un pixel blanc étiré
- Différences : voulue et écrite (`CutsceneScreenFadeOverlay.cs:15-20`, « the preview camera is not a 2D camera, so the formula of the game does not apply ») : A passe par la file triée du `SpriteRendererComponent` en coordonnées monde 2D, B par un `SpriteBatch` en coordonnées écran sous `GraphicsStateGuard` ; B ne gère ni `OverlayPicture` ni le ciseau
- Qui appelle A : `ScreenEffectComponent.cs:126, 198`. Qui appelle B : la vue de l'aperçu, en overlay post-UI (`CutsceneAssetInspectorPanel.cs:1382`) (`rg`)
- Systèmes qui en dépendent : S18, S22, S30 (Play)
- Piste : séparer le calcul du voile (zone, couleur, fusion) de sa mise en file permettrait de n'avoir qu'une règle ; une image de voile (`OverlayPicture`) ne se verrait pas dans l'aperçu, à signaler à l'auteur.
- Classement : code (même calcul de voile dessiné deux fois, la différence de chemin étant voulue et écrite)

##### T17 — Listes d'extensions d'image divergentes entre le chargeur et l'éditeur
- Fichiers et symboles : A = `CasaEngine/Framework/Assets/Loaders/Texture2DLoader.cs` `_extensionSupported` ; B = `CasaEngine.Editor/ContentBrowser/Models/ContentItem.cs` `ExtensionMap` ; C = `CasaEngine.EditorServices/AssetPreview/AssetPreviewClassifier.cs` `Classify`
- Systèmes et audits : A relève de S09 (`retrodoc-review-assets.md`), B de S31 (`retrodoc-review-content-browser.md`), C n'est rattaché à aucun système (`retrodoc-audit-systems.md:1209`)
- Preuve : A `Texture2DLoader.cs:8` `{ ".png", ".gif", ".jpg", ".jpeg", ".bmp", ".tga" }` ; B `ContentItem.cs:205-212` `.png .jpg .jpeg .bmp .tga .dds` en `ContentItemType.Texture` ; C `AssetPreviewClassifier.cs:69-77` `.png .jpg .jpeg .bmp .gif .tga` en image, `.dds` en cube
- Ce qu'ils font en commun : dire quels fichiers sont des images
- Différences : `.gif` est une texture pour A et C, pas pour B ; `.dds` est une texture pour B, un cube pour C (et pour `TextureCubeLoader`, d'après `retrodoc-audit-systems.md:288`), et n'est pas lu par A. `ThumbnailCache.IsGdiDecodableImage` (`ThumbnailCache.cs:251-258`) restreint à `.png .jpg .jpeg .bmp`, avec sa raison écrite (« GDI+ cannot decode .tga or .dds »).
- Qui appelle A : `Texture2DLoader.IsFileSupported` (`:32`). Qui appelle B : `ContentItem` (`:267`). Qui appelle C : `AssetPreviewReader.cs:34` (`rg`)
- Systèmes qui en dépendent : S09, S31, l'aperçu d'assets
- Piste : une liste exposée par le chargeur, lue par l'éditeur ; il faut d'abord confirmer que `Texture2D.FromStream` décode `.gif` et `.tga` (non vérifié ici).
- Classement : code (listes d'extensions recopiées et divergentes)

##### T18 — Description d'une entité et d'un composant pour les traces, recopiée dans trois panneaux
- Fichiers et symboles : A = `CasaEngine.Editor/GameEditor.cs` `DescribeEntity`, `DescribeComponent` ; B = `CasaEngine.Editor/Controls/EntityAssetEditorPanel.cs` `DescribeEntity`, `DescribeComponent` ; C = `CasaEngine.Editor/Controls/EntityDetailsPanel.cs` `DescribeEntity`, `DescribeComponent`
- Systèmes et audits : A relève de S28 (`retrodoc-review-editor-shell.md`), B de S02 (`retrodoc-review-world-and-entities.md`, qui couvre l'asset d'entité), C de S29 (`retrodoc-review-world-editing.md`)
- Preuve : A `GameEditor.cs:11879-11894` et B `EntityAssetEditorPanel.cs:456-471`, même texte (`entity == null ? "<null>" : $"'{entity.Name}'"`, `$"'{component.GetType().Name}' owner={DescribeEntity(component.Owner)}"`) ; C `EntityDetailsPanel.cs:1573-1595`, `$"'{GetComponentLabel(component)}' owner=…"`
- Ce qu'ils font en commun : formater une entité et un composant pour un message de trace
- Différences : C nomme le composant par `GetComponentLabel` ; `EditorRemoteWorldModel.DescribeEntity` (`:102`) est un homonyme qui construit un résumé de protocole, sans rapport
- Qui appelle : les traces de chaque fichier (`rg`, non détaillé)
- Systèmes qui en dépendent : S02, S28, S29
- Piste : doublon de diagnostic, bas risque ; à garder tel quel ou à partager selon l'auteur.
- Classement : code (mêmes aides de trace recopiées)

##### T19 — Copie des propriétés personnalisées Tiled écrite deux fois
- Fichiers et symboles : A = `CasaEngine.EditorServices/Tiled/TiledMapImporter.cs` `CopyCustomProperties` ; B = `CasaEngine.EditorServices/EditorAssetImportService.cs` `CopyCustomProperties`
- Systèmes et audits : A relève de S17 (`retrodoc-review-tilemaps.md`), B de S09 (`retrodoc-review-assets.md`)
- Preuve : A `TiledMapImporter.cs:726-732`, B `EditorAssetImportService.cs:368-374` ; même boucle `destination[customProperty.Key] = customProperty.Value;`
- Ce qu'ils font en commun : tout
- Différences : aucune relevée
- Qui appelle A : `TiledMapImporter.cs:79, 175`. Qui appelle B : `EditorAssetImportService.cs:297, 319, 331, 342, 357` (`rg`)
- Systèmes qui en dépendent : S17, S09 (import d'une carte Tiled)
- Piste : quatre lignes, bas risque ; à garder tel quel si l'auteur le préfère.
- Classement : code (même boucle de quatre lignes recopiée)


### 3.2 Candidats

#### S01 — Application et boucle de jeu

Audit : [retrodoc-review-application-and-game-loop.md](retrodoc-review-application-and-game-loop.md), partie 3.2.

##### S01-C1 — La boucle refait à la main l'ordre d'update et de dessin de MonoGame
- Fichiers et symboles : `CasaEngineGame.Update` (branche `UseExternalViewManagement`), `CasaEngineGame.Draw`, comparés à `Game.Update` et `Game.Draw` de MonoGame.
- Preuve :
  - `CasaEngineGame.cs:662-678` : filtre `IUpdateable { Enabled: true }`, tri par `UpdateOrder`, puis `Update` ; sinon `base.Update(gameTime)` ;
  - `CasaEngineGame.cs:720-763` : filtre `IDrawable { Visible: true }`, tri par `DrawOrder`, puis dessin en deux moitiés autour du pipeline. `base.Draw` n'est jamais appelé.
- Ce qu'ils font en commun : filtrer et trier les composants comme le fait MonoGame.
- Qui appelle : la boucle de MonoGame, et l'éditeur, qui appelle `Update` lui-même (`CasaEngineGame.cs:874-878`).
- Systèmes qui en dépendent : tous les composants de jeu.
- Piste : je n'ai pas lu les sources de MonoGame pour voir s'il garde des listes triées réutilisables. À confirmer, avec D4.
- Classement : code (ordre de MonoGame refait à la main dans la boucle)

#### S02 — Monde, scène, entités et composants

Audit : [retrodoc-review-world-and-entities.md](retrodoc-review-world-and-entities.md), partie 3.2.

##### S02-C3 — `EntityAssetHierarchyPanel` et la hiérarchie de l'éditeur du monde
- Fichiers et symboles : `EntityAssetHierarchyPanel` (lu) ; le panneau de hiérarchie du monde (`EntitiesPanel.cs`, S29, lu seulement aux lignes 800-829).
- Preuve : `EntityAssetHierarchyPanel` construit un `MGTreeView` d'entités et suit `ChildAdded`, `ChildRemoved` et `NameChanged` (198-215, 292-307). Le panneau du monde n'a pas été relu.
- Piste : à comparer dans la revue de S29.
- Classement : code (constructeur d'arbre recopié ; voir S29-X7)

#### S03 — Caméras et vues

Audit : [retrodoc-review-cameras-and-views.md](retrodoc-review-cameras-and-views.md), partie 3.2.

##### S03-C1 — `ActiveCameraSearch` et `Entity.GetComponent<T>`
- Fichiers et symboles : `ActiveCameraSearch.FindInEntity` et `FindInSceneTree` (`ActiveCameraSearch.cs:30-94`), `Entity.GetComponent<T>` (`Entity.cs:945-969`).
- Preuve : les deux descendent l'arbre des `SceneComponent` par `Children[index]`.
- Ce qu'ils font en commun : trouver une caméra dans une entité.
- Différence : `ActiveCameraSearch` filtre sur `IsActiveInWorld` et descend dans les entités enfants.
- Qui appelle : le gestionnaire de jeu pour le premier (ADR-0260) ; tous les comportements de caméra pour le second.
- Systèmes qui en dépendent : S01, S02, S03.
- Piste : besoins différents ; à trancher par l'auteur.
- Classement : code (recherche de composant recopiée ; besoins peut-être distincts)

##### S03-C3 — Mise en page des vues partagées faite à la main par des démos
- Fichiers et symboles : `ViewManager.ApplyBackBufferLayout` contre `SplitScreenDemo.cs:179-183` et `ViewManagerSandbox.cs:178`, qui appellent `OnScreenResized` sur chaque caméra avec des rectangles calculés eux-mêmes.
- Preuve : `_cameras[i].OnScreenResized(rects[i].Width, rects[i].Height);` (`ViewManagerSandbox.cs:178`).
- Ce qu'ils font en commun : poser les rectangles des vues et la taille de leurs caméras.
- Qui appelle : les démos ; `CasaEngineGame.OnScreenResized` pour le premier.
- Systèmes qui en dépendent : S33.
- Piste : démos non lues au-delà de ces lignes.
- Classement : code (démos refont le calcul de mise en page)

#### S04 — Entrées

Audit : [retrodoc-review-input.md](retrodoc-review-input.md), partie 3.2.

##### S04-C1 — Lecture des boutons de la souris refaite par `GizmoTool`
- Fichiers et symboles : A = `Gizmo.GetButtonState(MouseButtons, MouseState)` et `WasButtonHeld` (`GizmoTool/Gizmo.cs:779-800`), avec son propre enum `MouseButtons` (`MouseButtons.Left`, `Middle`, `Right`) ; B = `MouseManager.ButtonPressed` et l'enum `CasaEngine.Engine.Input.MouseButtons`.
- Preuve : `if (button == MouseButtons.Left) { return state.LeftButton; }` (`Gizmo.cs:787-790`) contre `MouseManager.cs:59-68`.
- Ce qu'ils font en commun : traduire un bouton en `ButtonState` et suivre l'état précédent.
- Qui appelle A : `Gizmo` (lignes 415, 629). Qui appelle B : voir X4.
- Systèmes qui en dépendent : GizmoTool (éditeur), S04.
- Piste : GizmoTool est un projet à part ; le doublon est peut-être voulu pour son indépendance. À trancher par l'auteur.
- Classement : code (lecture de boutons recopiée dans GizmoTool)

##### S04-C3 — « Appuyé ce frame » d'un mapping recalculé par les démos
- Fichiers et symboles : A = `DemoInput.WasPressed` (`DemoInput.cs:79-88`) ; B = `InputMappingManager.IsJustPressed` (privé, `InputMappingManager.cs:76-87`) et `CutsceneInputWatch.Run` (`CutsceneInputWatch.cs:65`).
- Preuve : les trois écrivent `Pressed && !PressedPreviousFrame`.
- Ce qu'ils font en commun : l'appui du frame d'un `InputMapping`.
- Qui appelle A : les démos. Qui appelle B : `GetButtonState`.
- Systèmes qui en dépendent : les démos, les cutscenes.
- Piste : une propriété `InputMapping.JustPressed` éviterait les trois copies. Doublon de quelques caractères : à trancher par l'auteur.
- Classement : code (même calcul d'appui recopié en trois endroits)

#### S06 — Déplacement du personnage

Audit : [retrodoc-review-character-motion.md](retrodoc-review-character-motion.md), partie 3.2.

##### S06-C1 — Évaluation par contrôleur des régions et des segments, de même forme
- Fichiers et symboles : A = `GroundRegionSystem.Evaluate` / `EvaluateController` ; B = `SegmentTriggerSystem.Evaluate` / `EvaluateController`.
- Preuve :
  - `GroundRegionSystem.cs:22, 188-279` : `_pendingEvents` de capacité 16, double liste `GroundRegionMemberships` / `GroundRegionMembershipsNext`, fusion par ordre, puis `EventRaised?.Invoke` après le calcul ;
  - `SegmentTriggerSystem.cs:61, 70, 235-258, 275-276` : `_pendingEvents` de capacité 16, `SegmentTouches` / `SegmentTouchesNext`, même diffusion différée.
- Ce qu'ils font en commun : un état d'appartenance par contrôleur en double tampon, et des événements calculés puis diffusés.
- Qui appelle A et B : `CharacterMotionSystem.RunStep` (lignes 255-256), dans cet ordre.
- Systèmes qui en dépendent : S02, S06.
- Piste : le corps de B n'a pas été relu ligne à ligne. Les règles diffèrent (types d'événements). C'est un doublon de forme, pas forcément de code.
- Classement : code (même forme d'évaluation dans deux systèmes)

#### S07 — Scripts et coroutines

Audit : [retrodoc-review-scripting-and-coroutines.md](retrodoc-review-scripting-and-coroutines.md), partie 3.2.

##### S07-C2 — Copie d'une DLL et de ses fichiers voisins écrite deux fois
- Fichiers et symboles : A = `EditorScriptAssemblyService.CopySiblingIfExists` ; B = la copie du PDB dans `EditorScriptReloadCoordinator.RefreshCanonicalGameplayDll`.
- Preuve : `EditorScriptAssemblyService.cs:42-45, 79-86` (DLL, `.pdb`, `.deps.json`) ; `EditorScriptReloadCoordinator.cs:158-164` (DLL, `.pdb`, par `Path.ChangeExtension`).
- Ce qu'ils font en commun : copier une DLL avec ses fichiers de même nom.
- Différence : A copie aussi le `.deps.json`, B non. Le document de conception relève que B ne copie pas les dépendances (`gameplay-csproj-scaffolding-design-notes.md`, « Dépendances NuGet propres au gameplay »).
- Qui appelle A : `LoadShadowCopy`. Qui appelle B : `TryRebuildAndReload`, `TryBuildCanonicalDll`.
- Systèmes qui en dépendent : l'éditeur.
- Piste : un seul helper de copie de DLL, si l'auteur traite les dépendances du gameplay.
- Classement : code (même copie de DLL et voisins recopiée)

#### S10 — Pipeline de rendu 3D

Audit : [retrodoc-review-render-pipeline.md](retrodoc-review-render-pipeline.md), partie 3.2.

##### S10-C1 — Lecture et normalisation des réglages de rendu, sur le même gabarit
- Fichiers et symboles : A = `ShadowSettings` (`Load`, `NormalizeNonNegative`, `NormalizeRange`, lignes 206-299, 424-461) ; B = `ColorPipelineSettings` (`Load`, `NormalizeNonNegative`, lignes 202-289, 402-410).
- Preuve : `NormalizeNonNegative` est identique dans les deux fichiers ; les deux `Load` répètent `if (element.TryGetValue("…", StringComparison.OrdinalIgnoreCase, out var node)) { X = node.Value<float>(); }`.
- Ce qu'ils font en commun : lire un objet de réglages optionnels d'un monde et borner chaque valeur.
- Qui appelle : `WorldEnvironmentSettings` (S11, non relu ; cité par la doc de `ColorPipelineSettings.cs:9`).
- Systèmes qui en dépendent : S10, S11.
- Piste : à trancher par l'auteur ; c'est aussi le lieu où D6 se corrigerait.
- Classement : code (même gabarit de lecture et normalisation)

#### S11 — Environnement, ciel et lens flare

Audit : [retrodoc-review-environment-and-sky.md](retrodoc-review-environment-and-sky.md), partie 3.2.

##### S11-C1 — Deux projections du soleil sur l'écran
- Fichiers et symboles : A = `SkyBackgroundViewPipeline.DrawSun` (`viewport.Project(sunWorldPosition, frame.Projection, frame.View, Matrix.Identity)`, lignes 123-139) ; B = `LensFlareLayout.TryComputeSourcePoint` (`Vector4.Transform(new Vector4(sourcePosition, 1f), viewProjection)`, lignes 40-59).
- Preuve : les deux placent un point à l'infini (`frame.CameraPosition + visibleSunDirection * 2048.0f` pour A ; `source += frame.CameraPosition` quand `CameraRelative` pour B, `LensFlareRendererComponent.cs:241-244`) et refusent un point derrière la caméra.
- Ce qu'ils font en commun : la position écran d'un soleil.
- Qui appelle : A par `DrawBackground` ; B par `QuerySceneDepth` et `CollectSprites`.
- Systèmes qui en dépendent : S11.
- Piste : arrondis différents (B suit RacingGame) ; à trancher par l'auteur, bas risque.
- Classement : code (même projection du soleil écrite deux fois)

#### S12 — Matériaux et shaders

Audit : [retrodoc-review-materials-and-shaders.md](retrodoc-review-materials-and-shaders.md), partie 3.2.

##### S12-C2 — Macros de modèle de shader redéfinies
- Fichiers : `DebugSolidColor.fx`, `DebugPrimitiveColor.fx`, `Macros.fxh`
- Preuve : les deux shaders de debug redéfinissent leurs propres macros de modèle au lieu d'inclure `Macros.fxh` (voir D14).
- Dépendants : outils de debug.
- Piste : inclure `Macros.fxh`.

Candidats de la fiche écartés : `MaterialPropertyBlock` contre `MaterialInstancePropertyBlockMapper` (le mapper produit le bloc : deux couches) ; `MaterialRuntimeResolver` contre `MaterialCache` (le résolveur est une façade sur le cache).
- Classement : code (macros redéfinies au lieu d'inclure Macros.fxh)

#### S16 — Animation 2D

Audit : [retrodoc-review-animation2d.md](retrodoc-review-animation2d.md), partie 3.2.

##### S16-C1 — Découpage des fixtures par profil : `AnimatedSpriteComponent` et `PhysicsBaseComponent`
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:844-882` ; `PhysicsBaseComponent.cs:284-299` (d'après `retrodoc-review-physics-and-collision.md`, lignes 33-36 et 80)
- Symboles : `AnimatedSpriteComponent.BuildFixtureGroups` ; `PhysicsBaseComponent.BuildFixtureGroups`
- Preuve : même nom, même message d'erreur de forme absente (« Collider fixture {i} of … has no shape », 860-861 ici ; ligne 294 là-bas, cité par l'audit physique), même `GetProfileId(fixture.ProfileName)`.
- Commun : regrouper les fixtures par id de profil résolu.
- Appelants : `CreateCollisionBodies` (823) ; `PhysicsBaseComponent.CreatePhysicsObject` (selon l'audit physique).
- Systèmes qui en dépendent : S05.
- Piste : `PhysicsBaseComponent` n'a pas été relu ici ; à comparer par la revue S05 ou par l'auteur.
- Classement : code (même découpage de fixtures dans deux composants)

#### S17 — Cartes de tuiles

Audit : [retrodoc-review-tilemaps.md](retrodoc-review-tilemaps.md), partie 3.2.

##### S17-C1 — Deux calculs de plage de tuiles visibles
- Fichiers et symboles : A = `TileMapComponent.TryGetVisibleTileRange` (`TileMapComponent.cs:1823-1877`) ; B = `TileMapEditorPanel.GetVisibleTileRange` (`TileMapEditorPanel.cs:803-824`).
- Preuve : les deux bornent une plage de tuiles avec une marge de 1 de chaque côté (`- 1` / `+ 1`, lignes 1858-1861 et 820-823) puis la ramènent dans la carte par `Math.Clamp`.
- Ce qu'ils font en commun : le découpage de la carte à la vue.
- Différence : A part du frustum coupé par une tranche de Z, en Y vers le haut ; B part d'une vue 2D écran, en Y vers le bas.
- Qui appelle A : `DrawTileMap` (450). Qui appelle B : `DrawTileLayers` et `DrawCollisionOverlay` de l'éditeur.
- Systèmes qui en dépendent : S17.
- Piste : la partie « rectangle monde vers plage de tuiles » pourrait être commune ; à trancher par l'auteur.
- Classement : code (même calcul de plage visible écrit deux fois)

#### S18 — Couches de fond 2D et effets d'écran

Audit : [retrodoc-review-backdrop-layers-and-screen-effects.md](retrodoc-review-backdrop-layers-and-screen-effects.md), partie 3.2.

##### S18-C1 — `FrozenFrameService` et `ScreenFeedbackService` gardent tous deux l'image précédente
- Fichiers : `FrozenFrames/FrozenFrameService.cs`, `FrameRetention.cs` ; `ScreenFeedback/ScreenFeedbackService.cs`, `ScreenFeedbackPass.cs`
- Symboles : `FrameRetention.RetainedTarget`, `FrameRetention.CopyRetainedToCaptured` ; `ScreenFeedbackPass.Output`, `ScreenFeedbackPass.Run`
- Preuve : la trame figée garde « the image of the previous frame » pour l'afficher (`FrameRetention.cs:10-13`) ; le retour d'écran garde « its own previous output (two targets in ping-pong) » pour la relire (ADR-0288:23). Les deux passent par `FrameCapturePlanner.Plan` (`feedback` et `retain`, lignes 17-31) et le retour d'écran écrit dans la cible retenue quand elle existe (`RenderPipeline.cs:603-605`).
- Ce qu'ils font en commun : une cible d'image précédente par vue cible, à la taille de la vue, invalidée au changement de taille.
- Qui appelle : `RenderPipeline.Render` ; `FrozenFrameComponent`, `ScreenFeedbackComponent`.
- Systèmes qui en dépendent : S18, S10.
- Piste : rôles différents (afficher une image figée contre relire sa propre sortie) ; le doublon est dans la plomberie (X5, cibles propres au lieu du pool pour l'une, pool pour l'autre), pas dans la feature.
- Classement : code (rôles distincts ; doublon dans la plomberie seulement)

##### S18-C2 — Teinte des couches défilantes et voile d'écran
- Fichiers : `ScrollingLayerComponent.cs:189-212, 303-334` ; `ScreenEffectComponent.cs:312-354`
- Symboles : `ScrollingLayerComponent.Submit` (teinte), `ResolveTintDraw` ; `ScreenEffectComponent.SubmitOverlay`
- Preuve : les deux posent un pixel blanc étiré à la taille de la vue, en `cameraTarget - halfView` avec retournement de Y ; `ScreenEffectComponent.cs:302-306` : « The placement formula mirrors the DLL's BackdropRenderer.Draw tint block exactly ».
- Ce qu'ils font en commun : un quad de couleur plein écran, mélangé par un mode.
- Qui appelle : `ScrollingLayerComponent.Update` ; `ScreenEffectComponent.Update` et `Draw`.
- Systèmes qui en dépendent : S18.
- Piste : la teinte est triée avec les couches (clé fournie, profondeur testée), le voile ignore la profondeur (ADR-0034) : à garder séparés ou non, à trancher par l'auteur.
- Classement : code (même quad de couleur, deux rôles distincts)

#### S21 — Vidéo MDEC

Audit : [retrodoc-review-video-guide.md](retrodoc-review-video-guide.md), partie 3.2.

##### S21-C1 — Deux horloges « image par période » : `MdecVideoPlayer` et `CameraTrackComponent` sans horloge vidéo
- Fichiers : `CasaEngine/Framework/Video/MdecVideoPlayer.cs:22-24, 247-263` ; `CasaEngine/Framework/Scene/Entities/Components/CameraTrackComponent.cs:22-26`
- Symboles : `MdecVideoPlayer.Advance`, `CameraTrackComponent` (corps non lu)
- Preuve :
  - `MdecVideoPlayer.cs:22-23` : « the time handed to Advance is summed in integer ticks. Frame k is shown while the elapsed time is in [k, k + 1) periods ».
  - `CameraTrackComponent.cs:24-25` : « Without a clock the track counts its own time, scaled like the time of a VideoSpriteComponent, at the frame rate of the track, and ends once the last key has been shown for a whole frame ».
- Faits : les deux comptent un temps mis à l'échelle et en déduisent un index d'image à une cadence donnée ; seul le commentaire de `CameraTrackComponent` a été lu.
- Systèmes qui en dépendent : S21 ; le système qui porte `CameraTrackComponent` (caméras, S03, ou vidéo selon le rattachement retenu).
- Piste : comparer le calcul de `CameraTrackComponent` à `MdecVideoPlayer.Advance` (arrondi, fin) avant de conclure.
- Classement : code (même calcul d'horloge peut-être recopié, non lu)

#### S24 — Écrans d'UI

Audit : [retrodoc-review-ui-screens.md](retrodoc-review-ui-screens.md), partie 3.2.

##### S24-C1 — `CasaDrawTransaction` et le `DrawTransaction` de MGUI
- Fichiers :
  - `CasaEngine/Framework/UI/Backend/MonoGame/CasaDrawTransaction.cs` (920 lignes) ;
  - `MGUI/MGUI.MonoGame.Integration/Rendering/DrawTransaction.cs`.
- Preuve : même message d'erreur au l.1124 de la copie de MGUI. Les deux implémentent la transaction de dessin MonoGame.
- Systèmes qui en dépendent : S24, MGUI.
- Piste : comparer les deux corps pour savoir si CasaEngine garde une copie divergente.
- Classement : code (copie possible d'une classe MGUI)

#### S25 — IA : navigation et steering

Audit : [retrodoc-review-ai-navigation.md](retrodoc-review-ai-navigation.md), partie 3.2.

##### S25-C1 — `SteeringPhysicsBridgeComponent.WrapAngle` et `MathHelper.WrapAngle`
- Fichiers et symboles : `SteeringPhysicsBridgeComponent.cs:170-183` (`WrapAngle`, boucles `while` de ±2π).
- Preuve : la méthode privée ramène un angle dans [-π, π].
- Ce qu'ils font en commun : MonoGame (API XNA) expose `MathHelper.WrapAngle` pour le même besoin. Ce fait vient de l'API publique de MonoGame, non relue dans ce dépôt ; `rg "MathHelper.WrapAngle"` dans `CasaEngine/` ne trouve aucun usage.
- Qui appelle : `ApplyOrientation` (ligne 147).
- Systèmes qui en dépendent : S25.
- Piste : vérifier l'API de la version de MonoGame utilisée.
- Classement : code (aide recopiée de MathHelper)

##### S25-C2 — `SteeringForceVector.Truncate` et `Geometry3D.Truncate`
- Fichiers et symboles : `SteeringForceVector.cs:20-32` (double) ; `CasaEngine/Core/Math/Extensions/Geometry3D.cs:172` (`Vector3`, float, non relu au-delà de la signature).
- Preuve : même nom, même rôle (bornage de la longueur).
- Qui appelle : `SteeringAgentComponent.CalculateCommand` (549, 557, 561) pour le premier ; `SteeringPhysicsBridgeComponent.cs:60, 108` et `Steeringbehaviors.Calculate` pour le second.
- Systèmes qui en dépendent : S25.
- Piste : la version double sert la précision des kinématiques précises (`ISteeringPreciseKinematicsProvider`) ; à confirmer.
- Classement : code (même troncature écrite deux fois)

##### S25-C3 — Trois jeux de limites de mouvement pour un même agent
- Fichiers et symboles : `SteeringAgentSettings` (`Mass`, `MaxSpeed`, `MaxForce`, `MaxTurnRate`) ; `MovingObject` (`mass`, `maxSpeed`, `maxForce`, `maxTurnRate`, `MovingObject.cs:15-18`) ; `NavigationAgentSettings.MaxSpeed` (non lu, D22) ; `PhysicsBaseComponent._maxSpeed`, `_maxForce`, `_maxTurnRate` (D17 de `retrodoc-review-physics-and-collision.md`).
- Preuve : les champs cités.
- Qui appelle : seul `SteeringAgentSettings` est lu (`SteeringAgentComponent.cs:530-538`, ponts).
- Systèmes qui en dépendent : S25, S05.
- Piste : les trois autres sont des restes.
- Classement : code (mêmes limites de mouvement définies plusieurs fois)

##### S25-C4 — Trois représentations d'un chemin
- Fichiers et symboles : `NavigationPath` (liste de points et `CurrentPointIndex`) ; la copie `_waypoints` et `CurrentWaypointIndex` du pilote (`CharacterControllerNavigationDriverComponent.cs:11, 30`) ; `List<NavigationEdge>` de l'ancienne pile (`PathPlanner.PathOfEdges`) ; `FollowPathSteeringBehaviorRuntime._waypoints`.
- Preuve : `NavigationPath.CurrentPointIndex` et `IsFinished` (`NavigationPath.cs:9-27`) ne sont lus par aucun code du moteur (`rg` hors tests : `NavigationPrimitivesTests` seulement) ; le pilote recopie `path.Points` (ligne 79-82) et tient son propre indice.
- Qui appelle : voir X3, X5.
- Systèmes qui en dépendent : S25.
- Piste : à trancher par l'auteur.
- Classement : code (même état de chemin tenu plusieurs fois)

#### S26 — IA : décision et apprentissage

Audit : [retrodoc-review-ai-decision.md](retrodoc-review-ai-decision.md), partie 3.2.

##### S26-C1 — `UniquePriorityQueue<Message>` avec `MessageComparer` et `ScheduledMessageQueue`
- Fichiers et symboles : `CasaEngine/Core/Collections/UniquePriorityQueue.cs:14-15` (S27) et `ScheduledMessageQueue`.
- Preuve : `UniquePriorityQueue` est marqué `[Obsolete("Use System.Collections.Generic.PriorityQueue<TElement, TPriority> plus an explicit deduplication policy ...")]`. Le test `CollectionBehaviorTests.cs:57-91` le monte encore avec `new MessageComparer(...)`, et `ScheduledMessageQueue` répond à ce texte.
- Ce qu'ils font en commun : file de priorité de messages avec dédoublonnage dans une précision de temps.
- Qui appelle chacun : `UniquePriorityQueue` hors tests, non cherché en dehors de `rg "UniquePriorityQueue"` (aucun appelant hors de sa déclaration et des tests) ; `ScheduledMessageQueue`, voir X2.
- Piste : à trancher avec S27.
- Classement : code (deux files utilitaires au même ordre)

#### S27 — Utilitaires du socle

Audit : [retrodoc-review-core-utilities.md](retrodoc-review-core-utilities.md), partie 3.2.

##### S27-C1 — Familles `EventArgs<...>` homonymes : `CasaEngine.Core.Design` et `MGUI.Shared.Helpers`
- Fichiers et symboles : A = `CasaEngine/Core/Design/EventArgs.cs:3, 13, 25` (`EventArgs<T>`, `<T, TU>`, `<T, TU, TV>`, propriétés `Value`, `Value2`, `Value3`) ; B = `MGUI/MGUI.Shared/Helpers/EventArgs.cs:9, 23` (`EventArgs<TObject, TProperty>` et `EventArgs<TProperty>`, propriétés `PreviousValue` et `NewValue`).
- Preuve : les deux familles dérivent de `EventArgs` et portent le même nom générique. Un même fichier de l'éditeur emploie les deux : `ContentBrowserPanel.cs:712` qualifie `MGUI.Shared.Helpers.EventArgs<string>`, tandis que `ContentBrowserPanel.cs:1531` emploie `EventArgs<AssetInfo, string>` de A, via `using CasaEngine.Core.Design;` (ligne 7).
- Ce qu'ils font en commun : transporter des valeurs dans un événement. Le sens diffère : A porte des valeurs libres, B un « avant / après ».
- Qui appelle chacun : A, seulement `EditorAssetCatalogService.cs:13, 68, 75` (la forme à deux paramètres) et `ContentBrowserPanel.cs:1531`. `rg -l "using CasaEngine\.Core\.Design|Core\.Design\.EventArgs"` ne trouve que ces deux fichiers ; les formes à un et trois paramètres n'ont aucun appelant relevé. B, de nombreux gestionnaires de l'éditeur (par exemple `GameEditor.cs:8247`, `EntitiesPanel.cs:254`).
- Systèmes qui en dépendent : S09 ou S31 (renommage d'asset) pour A ; l'UI de l'éditeur pour B.
- Piste : l'homonymie oblige à qualifier les noms. A pourrait se réduire à un type nommé pour son seul usage (`AssetRenamed`).
- Classement : code (types utilitaires homonymes, sens différent)

##### S27-C3 — `Geometry3D.PerspectiveTransform` et `RayHelper.UnprojectToViewSpace`
- Fichiers et symboles : `Geometry3D.cs:211-224` et `RayHelper.cs:35-39`.
- Preuve : A calcule `w = position.X * matrix.M14 + ... + matrix.M44`, puis `x * winv`, et ainsi de suite ; B fait `Vector4.Transform(new Vector4(clipX, clipY, clipZ, 1f), inverseProjection)` puis `/ point.W`. Les deux font la même transformation homogène suivie de la division perspective.
- Qui appelle chacun : A, aucun appelant (`rg "PerspectiveTransform"` ne sort que la déclaration) ; B, privé, appelé par `CalculateRayFromScreenCoordinate` (`RayHelper.cs:24-25`).
- Systèmes qui en dépendent : S03 pour B.
- Piste : A est mort. C'est le seul recouvrement entre `Geometry3D` et `RayHelper` (voir point 4.4).
- Classement : code (même dé-projection écrite deux fois)

#### S29 — Édition du monde

Audit : [retrodoc-review-world-editing.md](retrodoc-review-world-editing.md), partie 3.2.

##### S29-C1 — Deux conversions d'angles d'Euler pour l'Inspector
- Fichiers et symboles : A = `TransformComponentEditor.AddTransformSection` (`GetYawPitchRoll`, radians, `TransformComponentEditor.cs:53-56`) ; B = `PhysicsComponentEditor.ToEulerDegrees` / `FromEulerDegrees` (degrés, ordre pitch, yaw, roll, `PhysicsComponentEditor.cs:202-217`).
- Preuve : A `SceneComponent.LocalTransform.Orientation.GetYawPitchRoll()` puis `Quaternion.CreateFromYawPitchRoll(value.X, value.Y, value.Z)` ; B `new Vector3(MathHelper.ToDegrees(pitch), MathHelper.ToDegrees(yaw), MathHelper.ToDegrees(roll))`.
- Ce qu'ils font en commun : afficher et éditer un quaternion en trois angles, avec des unités et un ordre différents.
- Qui appelle : la section Transform de tout `SceneComponent` ; la rotation locale d'une fixture.
- Systèmes qui en dépendent : S29, physique.
- Piste : vérifier que l'aller-retour de B est exact (formules non vérifiées) et choisir une seule convention.
- Classement : code (deux conversions d'angles, conventions différentes)

##### S29-C2 — Noms uniques : trois règles
- Fichiers et symboles : A = `EntitiesPanel.GenerateUniqueEntityName` (`EntitiesPanel.cs:919-945`) ; B = `EditorComponentNames` (`CasaEngine.EditorServices/EditorComponentNames.cs:8, 43`) ; C = nom du duplicata distant `source.Name + " Copy"` (`Remote/EditorRemoteEditCommands.cs:202`).
- Preuve : A et B construisent `$"{baseName} ({index})"` ; la doc de B cite A ; C ne rend pas le nom unique.
- Ce qu'ils font en commun : un nom qui ne collisionne pas.
- Qui appelle : la Hierarchy (A), l'Inspector et le dépôt (B), `entity.duplicate` (C).
- Systèmes qui en dépendent : S29, S32.
- Piste : C non lu en entier ; à confirmer en S32.
- Classement : code (trois règles de nom unique)

#### S31 — Content Browser

Audit : [retrodoc-review-content-browser.md](retrodoc-review-content-browser.md), partie 3.2.

##### S31-C1 — Chemin d'un fichier vers son entrée de catalogue, recopié encore trois fois
- Fichiers et symboles : `AssetPreviewPanel.FindCatalogEntry` (677-687) ; `FileOperationService.RegisterAssetFile` (1193-1195) ; `SpriteAssetInspectorPanel` (611-613).
- Preuve : les trois font `AssetCatalog.GetByFileName(relativePath) ?? AssetCatalog.GetByFileName(relativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))`.
- Ce qu'ils font en commun : chemin du projet → `AssetInfo`, avec les deux séparateurs. Même famille que X6 de `retrodoc-review-world-editing.md` (`EntitiesPanel` et `WorldViewportPanel`).
- Qui appelle : `PlayPreview` (332) ; `RegisterAssetsUnderPath` (1173, 1181) ; `CacheLoadedSpriteAsset` du document de sprite.
- Systèmes qui en dépendent : S31, S09, S15, S29.
- Piste : un service partagé, à confirmer avec les copies de X6 de `retrodoc-review-world-editing.md`.
- Classement : code (même conversion chemin vers AssetInfo recopiée)

#### S32 — Pilotage à distance et automation

Audit : [retrodoc-review-remote-control-and-automation.md](retrodoc-review-remote-control-and-automation.md), partie 3.2.

##### S32-C1 — Le dossier des captures est écrit deux fois, dans deux processus
- Fichiers : `CasaEngine.Editor/Remote/EditorRemoteControl.cs:194-196` ; `Tools/CasaEngine.Editor.Mcp/EditorToolCatalog.cs:132`
- Symboles : `EditorRemoteControl.DefaultCaptureDirectory`, `EditorToolCatalog.TryReadCapture`
- Preuve : `Path.Combine(Path.GetTempPath(), "CasaEngine", "editor-remote")` des deux côtés ; `CaptureDirectory { get; init; }` peut être changé côté éditeur.
- Systèmes qui en dépendent : captures distantes, serveur MCP.
- Piste : une constante dans `Remote.Protocol`, partagée par les deux.
- Classement : code (même constante écrite dans deux processus)

##### S32-C2 — Contrôles de valeurs répétés entre familles d'assets
- Fichiers : `EditorRemoteMaterialCommands.cs:165-179` ; `EditorRemoteParticleCommands.cs:227-240, 252-263` ; `EditorRemoteSoundCommands.cs:306-320` ; `EditorRemoteValidation.cs:379-392`
- Symboles : texture du catalogue (matériau, particule) ; `CheckEnumName` (particule), `CheckEnum` (son), boucle d'enum de `ConvertPropertyValue`
- Preuve : même test `AssetCatalog.Get(id)` + `InferAssetType(...) == "texture"` ; trois boucles de noms d'enum, deux sans casse (`OrdinalIgnoreCase`), une avec (`Ordinal`).
- Systèmes qui en dépendent : S32.
- Piste : à confirmer : la différence de casse entre `property.set` (exacte) et les assets (sans casse) est peut-être voulue.
- Classement : code (mêmes contrôles de valeurs recopiés)

#### S33 — Démos et projets d'exemple

Audit : [retrodoc-review-demos-and-samples.md](retrodoc-review-demos-and-samples.md), partie 3.2.

##### S33-C2 — `CreateGround` dans les trois démos de cutscene à rôles
- Fichiers : `CutsceneRolesDemo.cs:193`, `CutsceneGesturesDemo.cs:293`, `CutsceneManualClockDemo.cs:409`
- Symboles : `private static Entity CreateGround(GraphicsDevice graphicsDevice)` ×3
- Preuve : même signature (`rg`) ; les empreintes des 18 lignes suivantes diffèrent, corps non lus.
- Qui appelle : chaque démo.
- Piste : comparer les corps.
- Classement : code (même méthode privée dans trois démos)

#### Entre systèmes

Audit : [retrodoc-review-cross-system.md](retrodoc-review-cross-system.md).

##### TC1 — Arbre de la Hierarchy du monde et arbre de la Hierarchy d'écran
- Fichiers et symboles : A = `CasaEngine.Editor/Controls/EntitiesPanel.cs` `_itemToEntity`, `_entityToItem`, `BuildTreeItem`, `BuildEntityHeader` ; B = `CasaEngine.Editor/Controls/UIScreenHierarchyPanel.cs` `_itemToNode`, `_nodeToItem`, `BuildTreeItem`, `BuildNodeHeader`
- Systèmes et audits : A relève de S29 (`retrodoc-review-world-editing.md`), B de S24 (`retrodoc-review-ui-screens.md`)
- Preuve : A `EntitiesPanel.cs:34-41, 71` ; B `UIScreenHierarchyPanel.cs:27, 41-42, 92, 307, 329`
- Ce qu'ils font en commun : un `MGTreeView` avec deux dictionnaires élément ↔ objet et un constructeur d'élément et d'en-tête
- Différences : les objets (entités contre `DocumentNodeId`) ; non comparé au-delà des déclarations
- Qui appelle A : le shell de l'éditeur. Qui appelle B : l'éditeur d'écrans (non vérifié)
- Systèmes qui en dépendent : S29, S24, et S02 par `EntityAssetHierarchyPanel` (R16)
- Ce qui manque pour conclure : lire les deux `BuildTreeItem`, la mémoire des nœuds dépliés et le dépôt. `MaterialHierarchyPanel` (89 lignes) et `TileMapHierarchyPanel` (151 lignes) ne déclarent pas de `MGTreeView` et sont écartés. Ce sont les « cinq panneaux de hiérarchie » de `retrodoc-audit.md` §8.
- Piste : un constructeur d'arbre générique n'est utile que si les corps se recouvrent ; à trancher après lecture.
- Classement : code (même forme de panneau d'arbre pour deux types d'objets, non lue au-delà des déclarations)

##### TC2 — Deux listes des types de propriétés pris en charge
- Fichiers et symboles : A = `CasaEngine/Core/Serialization/SerializedProperties.cs` `IsSupportedType` ; B = `CasaEngine.Editor/Runtime/EditorPropertyRules.cs` `IsSupportedType`
- Systèmes et audits : A relève de S09 (`retrodoc-review-assets.md`), B n'est rattaché à aucun système ; il sert l'Inspector de S29 (`EditorInspectorOptions.cs:54`) et le pilotage de S32 (`EditorRemoteWorldModel.cs:127` par `GetEditableProperties`) ; S03 le cite (`retrodoc-review-cameras-and-views.md`)
- Preuve : A `SerializedProperties.cs:43-47` (bool, int, float, double, string, Guid, enum, Vector2, Vector3, Vector4, Quaternion, Color) ; B `EditorPropertyRules.cs:37-49` (string, bool, int, float, double, Vector3, Color, Guid, enum, avec `Nullable.GetUnderlyingType`)
- Ce qu'ils font en commun : une liste blanche de types de propriété
- Différences : B n'a pas `Vector2`, `Vector4`, `Quaternion` ; B accepte les types nullables, A non
- Qui appelle A : `SerializedProperties` et `SerializedPropertyAttribute` (doc, ligne 8). Qui appelle B : `EditorInspectorOptions.cs:54` (`rg`)
- Systèmes qui en dépendent : S09, S29, S32
- Ce qui manque pour conclure : savoir si une propriété `[SerializedProperty]` de type `Vector2` doit être éditable dans l'Inspector. Les deux listes servent deux usages, sérialisation et édition, et l'écart peut être voulu.
- Piste : question à l'auteur avant toute fusion.
- Classement : code (deux listes blanches de types recopiées et divergentes, l'écart pouvant être voulu)

##### TC3 — Construction d'une piste d'animation par clés, en deux exemplaires
- Fichiers et symboles : A = `CasaEngine/Framework/Rendering/Models/RiggedModel.cs` `CreateVector3Track`, `CreateQuaternionTrack` ; B = `CasaEngine/Framework/Assets/Animations/AnimationAssetDataConverter.cs` `CreateVector3Track`, `CreateQuaternionTrack`
- Systèmes et audits : A relève de S13 (`retrodoc-review-models.md`), B de S14 (`retrodoc-review-skeletal-animation.md`)
- Preuve : A `RiggedModel.cs:1002-1036` (`List<double> times`, `List<Vector3> values`, `Math.Min` des deux comptes) ; B `AnimationAssetDataConverter.cs:167-199` (`IReadOnlyList<Vector3AnimationKeyframeAsset>`)
- Ce qu'ils font en commun : un tableau d'`AnimationKeyframe<T>` puis `new Vector3AnimationTrack(…)` / `QuaternionAnimationTrack(…)`, `null` si vide
- Différences : les entrées (deux listes parallèles contre une liste d'assets) ; A tronque au plus court
- Qui appelle A : `RiggedModel.BuildAnimationClip` (967-1036, d'après S13-C2). Qui appelle B : le convertisseur d'asset (non relu)
- Systèmes qui en dépendent : S13, S14
- Ce qui manque pour conclure : c'est un doublon de forme, pas de code ; il ne vaut d'être traité qu'avec R15 (chemin hérité de `RiggedModel`).
- Piste : à laisser avec R15.
- Classement : code (même construction de piste écrite deux fois sur des entrées différentes)


## 4. Entrées non classées

### 4.1 Constatés

Aucune entrée.


### 4.2 Candidats

#### S28 — Shell de l'éditeur

Audit : [retrodoc-review-editor-shell.md](retrodoc-review-editor-shell.md), partie 3.2.

##### S28-C3 — `Animation2dTimelinePanel` et `CutsceneTimelinePanel`, deux panneaux autour de la timeline commune
- Fichiers et symboles : `Controls/Animation2dTimelinePanel.cs`, `Controls/CutsceneTimelinePanel.cs` (non lus), sur `Animation2dTimelineControl : TimelineControl` (`Animation2dTimelineControl.cs:15`) et `CutsceneTimelineControl : TimelineControl` (`CutsceneTimelineControl.cs:35`).
- Preuve : les deux contrôles dérivent de `TimelineControl`. La « troisième timeline » de la fiche est leur base commune, pas une copie.
- Systèmes qui en dépendent : S16, S22.
- Piste : le doublon de contrôle est écarté. Celui des deux panneaux reste ouvert, faute de les avoir lus.
- Classement : indécis (panneaux non lus ; nature du doublon inconnue)

#### S33 — Démos et projets d'exemple

Audit : [retrodoc-review-demos-and-samples.md](retrodoc-review-demos-and-samples.md), partie 3.2.

##### S33-C4 — Le lanceur et l'éditeur (candidat de la fiche)
- Fichiers : `CasaEngine.Launcher/Program.cs:13-25` ; code de lancement de l'éditeur (non lu)
- Preuve : le lanceur fixe `EngineEnvironment.ProjectPath`, crée `GameSettings.CreateRuntimeContext()` avec `MguiViewRuntimeFactory` et lance `CasaEngineGame` (20-25).
- Piste : ouvert ; non comparé.
- Classement : indécis (candidat non comparé ; doublon non décrit)


## 5. Recoupements entre audits

La passe transverse a rapproché des entrées d'audits différents qui décrivent le même doublon, ou deux moitiés du même. Le détail de chaque recoupement est dans [retrodoc-review-cross-system.md](retrodoc-review-cross-system.md).

- R1 — Sauvegarde et restauration de l'état du GPU écrites à la main. Entrées : S03-X4, S10-X1, S11-X7 (et S18-X5 pour la copie de `RenderPipeline.PresentWithWindowFeedback`).
- R2 — Trois recherches de « la caméra du monde ». Entrées : S01-X2, S30-X1, S03-C1.
- R3 — Trois pilotes « aller vers un point » sur le contrôleur de personnage. Entrées : S06-X1, S25-X5, S22-X4.
- R4 — Appartenance par contrôleur aux régions et aux segments. Entrées : S02-X3, S06-C1.
- R5 — États de fusion additif et soustractif « PSX ». Entrées : S15-X1, et la note de S13 (« Doublon déjà consigné »).
- R6 — Coordonnée de tri 2D recopiée dans `TileMapComponent`. Entrées : S15-X5, et la note de S17 (relue par S17, « pas réécrite »).
- R7 — Répartition PSX en deux entrées. Entrées : S15-X7, S18-X6.
- R8 — Placement d'un volume de collision de sprite. Entrées : S15-X3, S34-X1, S34-X3.
- R9 — Scène d'aperçu d'un asset écrite deux fois, côté panneau et côté vignette. Entrées : S15-X6, S31-X3, S19-X1 (partie C).
- R10 — Soumission d'un élément ou d'un sous-maillage dans chaque passe. Entrées : S10-X2, S13-X6, S13-X3.
- R11 — Ordre des transparents calculé par plusieurs règles. Entrées : S10-X5, S19-C1, S13-X3.
- R12 — Files de priorité. Entrées : S25-X3, S26-X2, S26-C1, S27-X1.
- R13 — Bornage des réglages lus d'un monde. Entrées : S10-C1, S11-X6.
- R14 — Conversions entre quaternion et angles d'Euler. Entrées : S27-X4, S29-C1, S03-X5.
- R15 — Héritage de l'échantillonnage d'animation dans `RiggedModel`. Entrées : S13-C2, S14-X3.
- R16 — Arbre d'entités du monde et d'un asset d'entité. Entrées : S02-C3, S29-X7.
- R17 — L'éditeur relit lui-même les fichiers d'asset. Entrées : S12-X1, S24-X2, S19-X1 (partie B), S09-X4.
- R18 — Chemin du projet vers l'entrée du catalogue. Entrées : S29-X6, S31-C1.
- R19 — Contrôle « catalogué comme tel type ». Entrées : S21-X1, S22-X2.
- R20 — Fondu d'écran de l'UI et de la cutscene. Entrées : S22-C2, S24-C2.
- R21 — Trois journaux `ILogger`. Entrées : S01-X3, S28-X4.
- R22 — Duplication d'entité et nom du duplicata. Entrées : S28-C2, S29-C2.
- R23 — Panneaux autour des timelines. Entrées : S16-X3, S28-C3.
- R24 — Décodage d'image en dehors de `Texture2DLoader`. Entrées : S09-X5, S13-C1.
- R25 — Marche sur un maillage de triangles. Entrées : S05-C1, S33-C3.

La passe transverse dit aussi, sans changer le classement des entrées de ce rapport :

- deux candidats qu'elle a établis à la lecture : S03-C2 (deux pools de cibles de rendu) et S16-C1 (découpage des fixtures par profil de collision) ;
- des candidats que ses recoupements tranchent ou précisent : S02-C3 (établi par S29-X7, R16), S26-C1 (R12), S29-C1 (R14), S24-C2 (R20), S19-C1 (R11) ;
- un doublon interne à S12, absent de la partie 3 de son audit : `CompiledEffectCacheFile` recopie des constantes et deux méthodes de `ProjectEffectCache`, copie voulue parce que le runtime ne référence pas `CasaEngine.Shaders`. Il est décrit en partie 2.3 de la passe transverse et n'est pas compté dans la synthèse.

## 6. Cas limites du classement

L'agent qui a classé les entrées signale les cas suivants. Le classement de ces entrées est à regarder par l'auteur ; aucun fait n'en dépend.

- S09-X2 : deux lecteurs parallèles (feature), mais aussi une règle de nom recopiée trois fois (code) ; classé sur les lecteurs.
- S22-X4 : deux actions voulues (Move, Navigate), mais des données et une lecture identiques ; classé en code.
- S18-X4 et S18-C1 : deux services de features distinctes ; le doublon est dans le contrat et la plomberie, d'où code.
- S20-X4, S26-X2, S26-C1, S27-X1 : classes utilitaires en double (flux, files de priorité), rangées en code ; S03-C2 (deux pools de cibles de rendu, deux services) est rangé en feature. La frontière entre utilitaire et service est à confirmer.
- S27-X2 : trois algorithmes d'empaquetage distincts, pas recopiés ; classé en feature.
- S02-C3 : candidat « deux panneaux de hiérarchie » ; classé en code comme S29-X7, qui a constaté le constructeur d'arbre recopié.
- S01-C1 : la boucle refait l'ordre de MonoGame ; classé en code (logique recopiée), pourrait se lire comme une feature refaite.
- S05-C2 : façade voulue sur le backend physique ; classée en feature (deux classes de même surface), alors que l'audit l'écarte comme défaut.
- S28-C3 et S33-C4 : non classés, les fichiers comparés n'ont pas été lus par l'audit.
- S24-X3 et S24-X4 : la session et le panneau portent tous deux l'ouverture (feature), mais la double validation est rangée en code ; à voir s'il faut les ranger ensemble.
- Entre systèmes : 21 des 22 entrées de la passe transverse sont rangées en code ; seule T15 (deux mécanismes de découverte des types de composants) est rangée en feature. TC1 est classé d'après les déclarations des deux panneaux, leurs corps n'ont pas été lus.

Le classement a été fait sur le texte des entrées : une seule a été relue dans son audit (S33-C4) et aucun code n'a été relu pour classer.

## 7. Limites

- Ce rapport ne relit pas le code : il vaut ce que valent les parties 3 des 34 audits et la passe transverse. Un candidat (`C`, `TC`) n'est pas établi : son entrée dit ce qui manque pour conclure.
- Chaque revue a cherché les doublons depuis son système. Les doublons entre systèmes viennent de la seule passe transverse, qui dit dans [retrodoc-review-cross-system.md](retrodoc-review-cross-system.md) ce qu'elle a cherché et ce qu'elle n'a pas lu ; le code qu'aucune revue n'a lu y est listé, et il peut contenir d'autres doublons.
- Périmètre (D16) : les sous-modules `MGUI/` et `NvgSharp/` et les tests ne sont pas audités ; un doublon entre le moteur et un sous-module n'est relevé que s'il a été vu depuis le moteur.
- Un doublon peut être voulu. Les audits le disent quand le code ou un ADR l'assume (par exemple `CellularLayerService` et `ScrollingLayerService`, que le code décrit comme « a parallel pair, not an extension ») ; l'entrée reste dans ce rapport pour que l'auteur en juge.
