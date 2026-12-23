# Revue du système S19 — Particules

- Date : 2026-12-23
- Commit lu : `d0599ae28`
- Objet : audit de revue du système S19, Particules, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.35). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S19 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Commit lu : `b254d97dd`.

**Lu en entier :**
- `CasaEngine/Framework/Particles/` (19 fichiers) : `ParticleEnums.cs` (60 lignes) ; `Authoring/` : `ColorGradient.cs` (370), `FloatCurve.cs` (216), `FloatRange.cs` (67), `ParticleBurst.cs` (47), `ParticleEffectAsset.cs` (56), `ParticleEmitterDefinition.cs` (363), `ParticleRandom.cs` (64), `Vector2Range.cs` (65) ; `Runtime/` : `Particle.cs` (21), `ParticleEmitterRuntime.cs` (567), `ParticleRuntimeInstance.cs` (280), `ParticleRuntimeMetrics.cs` (13), `ParticleRuntimeModuleInterfaces.cs` (107), `ParticleShapeSampler.cs` (132) ; `Rendering/` : `ParticleRenderPacket.cs` (26), `ParticleRenderPacketExtractor.cs` (70), `ParticleRenderPacketSorter.cs` (46) ; `Serialization/ParticleEffectAssetJsonSerializer.cs` (481).
- `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs` (384).
- `CasaEngine/Framework/Scene/Entities/Components/ParticleSystemComponent.cs` (420).
- `CasaEngine/Framework/Assets/Loaders/ParticleEffectAssetLoader.cs` (26).
- `CasaEngine.Editor/Remote/EditorRemoteParticleCommands.cs` (283).
- `CasaEngine.Editor/Runtime/Overlays/EditorParticleOverlayCollector.cs` (157), `EditorParticleWireOverlayRenderer.cs` (283).
- `CasaEngine.EditorServices/Particles/EditorParticleSystemComponentService.cs` (95, lignes 1-95).
- La fiche S19 (`docs/audits/retrodoc-audit-systems.md:645-674`).

**Lu en partie :**
- `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs` (1836) : lignes 200-459 (chargement, sauvegarde, rechargement, entrée distante) et 990-1506 (`ApplyChange`, historique, propriétés d'automation) ; le reste (construction des champs) par `rg` seulement.
- `CasaEngine.Editor/Controls/ParticlePreviewViewport.cs` (589) : lignes 210-529.
- `CasaEngine.Editor/ContentBrowser/Services/ParticleSceneThumbnailRenderer.cs` (394) : lignes 195-235 et 300-335.
- `CasaEngine.Editor/GameEditor.cs` : 6170-6225 (`TryOpenParticleAsset`), 6731-6737 (`SaveDirtyParticleInspectors`) ; `rg` sur `SimulationSpace` (5196, 5234, 5277, 5328). `CasaEngine.Editor/GameEditor.Remote.cs:510-575`.
- `CasaEngine/Framework/Assets/AssetContentManager.cs:60-119, 212-250` (`Acquire`, `LoadNew`).
- `CasaEngine/Core/Serialization/JsonHelper.cs:185-190` (`GetEnum`).
- `CasaEngine.Demos/Demos/ParticleSystemDemo.cs:110-135` et `rg` sur `SimulationSpace`.
- `Projects/*/Particles/*.particle` (4 fichiers) : `rg` sur `simulation_space`.
- `docs/engine/particle-system-features.md` (`rg` sur `Local`, `Enabled`, `Looping`, lignes 33-44, 105, 137, 145-149, 164, 179) et `docs/engine/particle-system-v1-v2-migration.md` (lignes 1-80), lus comme contexte.
- `git show 8411270cf` (passage à `CurrentVersion = 2`, diff du sérialiseur).
- `CasaEngine.Tests/Particles/` : liste des 18 fichiers et `rg` sur `SimulationSpace|WorldMatrix|version`.
- Les audits `docs/audits/retrodoc-review-*.md` : `rg -i particle` ; `retrodoc-review-assets.md:300-325` (X4) et liste des titres D.

## 1. Défauts de code

### D1 — Un émetteur en espace `Local`, valeur par défaut, est dessiné autour de l'origine du monde et non de l'entité
- Gravité : bloquant (résultat faux : position affichée et tri par distance)
- Fichier : `CasaEngine/Framework/Particles/Runtime/ParticleRuntimeModuleInterfaces.cs:35-39`, `CasaEngine/Framework/Particles/Rendering/ParticleRenderPacketExtractor.cs:35, 39, 57`, `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs:186-187`
- Symbole : `FixedParticleEmitterRuntimeModules.Initialize`, `ParticleRenderPacketExtractor.ExtractEmitter`, `ParticleRendererComponent.DrawPackets`
- Preuve :
  - seule la branche `World` transforme la position : `if (_definition.Simulation.SimulationSpace == ParticleSimulationSpace.World) { localPosition = Vector3.Transform(localPosition, worldMatrix); ...}` (`ParticleRuntimeModuleInterfaces.cs:35-39`) ;
  - l'extracteur copie la position telle quelle : `Position = particle.Position` (`ParticleRenderPacketExtractor.cs:39`) et calcule la distance avec elle : `Vector3 cameraDelta = particle.Position - cameraPosition;` (ligne 35) ;
  - le rendu pose un monde identité : `//  Row-vector convention: world * view * projection, with an identity world.` puis `SetValue(frame.View * frame.Projection)` (`ParticleRendererComponent.cs:186-187`) ;
  - les bornes, elles, traitent ces positions comme locales : `WorldBounds = Definition.Simulation.SimulationSpace == ParticleSimulationSpace.Local ? bounds.Transform(worldMatrix) : bounds;` (`ParticleEmitterRuntime.cs:363-365`) ;
  - la valeur par défaut est `Local` : `public ParticleSimulationSpace SimulationSpace { get; set; } = ParticleSimulationSpace.Local;` (`ParticleEmitterDefinition.cs:201`), et la lecture garde ce défaut quand `simulation_space` manque (`ParticleEffectAssetJsonSerializer.cs:239`).
- Faits : un émetteur `Local` porté par une entité placée hors de l'origine dessine ses particules autour de (0,0,0) du monde, alors que ses bornes et le gizmo de l'éditeur sont autour de l'entité ; son tri `Distance` compare une position locale à la caméra du monde. Les quatre presets de l'éditeur posent `World` (`GameEditor.cs:5196, 5234, 5277, 5328`), la démo aussi (`ParticleSystemDemo.cs:161, 263, 301`), et les quatre `.particle` des projets portent `"simulation_space": "World"` (`rg`). Le document `particle-system-features.md` (ligne 105) décrit ce comportement sans le signaler comme défaut. Aucun test ne vérifie la position extraite d'un émetteur `Local` déplacé (`rg SimulationSpace` dans `CasaEngine.Tests/Particles/` : seuls des tests de bornes et de sérialisation).
- Hypothèses : l'intention est que `Local` suive l'entité (le calcul des bornes le suggère) ; à confirmer par l'auteur.

### D2 — Le chargement d'un `.particle` ne valide rien et ne signale aucun champ manquant
- Gravité : majeur (`AGENTS.md` §9.7 : « Valider les données au chargement et signaler les champs manquants ou invalides avec du contexte »)
- Fichier : `CasaEngine/Framework/Particles/Serialization/ParticleEffectAssetJsonSerializer.cs:32-62, 90-106`, `CasaEngine/Framework/Particles/Authoring/ParticleEffectAsset.cs:23-27, 29-56`, `CasaEngine/Framework/Assets/Loaders/ParticleEffectAssetLoader.cs:12-25`
- Symbole : `ParticleEffectAssetJsonSerializer.Load`, `ParticleEffectAsset.Load`, `ParticleEffectAsset.Validate`
- Preuve :
  - `Load` lit chaque champ avec un repli muet, par exemple `MaxParticles = node["max_particles"]?.GetInt32() ?? 1000` (ligne 99), et ignore un émetteur qui n'est pas un objet : `if (emittersNode[emitterIndex] is not JObject emitterNode) { continue; }` (55-58) ; sans `emitters`, l'asset reste vide (`return;`, 48-51) ;
  - `ParticleEffectAsset.Load` n'appelle pas `Validate` (lignes 23-27) ; `rg "\.Validate\(\)"` hors tests ne trouve, pour les particules, que `ParticleSceneThumbnailRenderer.cs:321` ;
  - une donnée hors bornes n'échoue qu'au runtime, sans nom d'asset : `throw new ArgumentOutOfRangeException(nameof(definition), "Emitter max particles must be greater than zero.");` (`ParticleEmitterRuntime.cs:97-100`), appelé depuis `ParticleSystemComponent.RebuildRuntime` (`ParticleSystemComponent.cs:280`) ;
  - un nombre non fini lève dans le constructeur de `FloatRange` (« Particle ranges require finite values. », `FloatRange.cs:61-66`) sans la clé ; une énumération inconnue lève dans `Enum.Parse<T>` (`JsonHelper.cs:187-190`).
- Faits : un asset sans émetteur, avec `max_particles: 0`, une durée nulle ou une courbe sans clé se charge sans message ; le premier cas ne dessine rien, le second lève à l'entrée dans le monde, une courbe vide rend 0 (`FloatCurve.cs:67-70`, donc taille nulle pour `size_over_lifetime`). L'absence du nom de clé dans les erreurs de `JsonHelper` est déjà consignée (`retrodoc-review-assets.md`, D1) : elle n'est pas réécrite ici.
- Hypothèses : aucune.

### D3 — `ParticleRendererComponent` avale l'échec de chargement d'une texture et ne réessaie jamais
- Gravité : majeur (`AGENTS.md` §9.10 : « ne jamais avaler une exception en silence »)
- Fichier : `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs:305-311, 316-330`
- Symbole : `ParticleRendererComponent.TryAcquireTexture`, `ResolveTexture`
- Preuve : `catch { handle?.Dispose(); return null; }` (lignes 325-329), puis `_textureHandles[textureAssetId] = handle;` (308) met `null` en cache et `return handle?.Asset.Resource ?? _fallbackTexture!;` (311).
- Faits : une texture absente ou illisible donne la texture de repli magenta et blanc sans aucun journal ; l'échec est mémorisé pour la vie du composant, donc une texture ajoutée ou corrigée ensuite n'est jamais rechargée par ce chemin. L'appel vient de `DrawPackets` (ligne 202), donc de la première frame qui dessine cet identifiant.
- Hypothèses : aucune.

### D4 — L'ouverture d'un `.particle` dans l'éditeur échoue sans rien journaliser, alors que la commande distante renvoie aux journaux
- Gravité : majeur (`AGENTS.md` §9.10)
- Fichier : `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs:393-433`, `CasaEngine.Editor/GameEditor.cs:6170-6175`, `CasaEngine.Editor/Remote/EditorRemoteParticleCommands.cs:265-273`
- Symbole : `ParticleAssetInspectorPanel.TryLoadAsset`, `GameEditor.TryOpenParticleAsset`, `EditorRemoteParticleCommands.OpenParticle`
- Preuve :
  - `catch { return false; }` (`ParticleAssetInspectorPanel.cs:429-432`), et un document sans tableau `emitters` rend `false` sans message (406-409) ;
  - `if (!ParticleAssetInspectorPanel.TryLoadAsset(fullPath, out var particleAsset)) { return false; }` (`GameEditor.cs:6172-6175`) ;
  - la commande distante répond `$"'{asset.Info.FileName}' could not be opened: see logs.read."` (`EditorRemoteParticleCommands.cs:270`).
- Faits : un JSON mal formé, une version future (`InvalidOperationException`, `ParticleEffectAssetJsonSerializer.cs:38-41`) ou une valeur non finie n'apparaît dans aucun journal ; l'agent distant est renvoyé vers `logs.read`, qui n'en contient rien de ce chemin. `ReloadFromDisk` (235-256) passe par la même fonction ; le bouton affiche seulement « Unable to reload particle asset. » (447).
- Hypothèses : aucune.

### D5 — La vignette d'un `.particle` jette l'exception et les erreurs de validation
- Gravité : majeur (`AGENTS.md` §9.10)
- Fichier : `CasaEngine.Editor/ContentBrowser/Services/ParticleSceneThumbnailRenderer.cs:311-328, 212-229`
- Symbole : `ParticleSceneThumbnailRenderer.TryLoadParticleAsset`, capture de la vignette
- Preuve : `IReadOnlyList<string> errors = asset.Validate(); return errors.Count == 0 ? asset : null;` puis `catch { return null; }` (321-327) ; à la capture, `catch { _completedResults.Enqueue(new AssetThumbnailRenderResult(..., null, null, false)); }` (224-227).
- Faits : c'est le seul appelant de `Validate` hors tests (D2), et la liste d'erreurs est jetée ; une exception de lecture ou d'écriture PNG est perdue. L'utilisateur voit une vignette absente sans cause.
- Hypothèses : aucune.

### D6 — `particle.set_property` répond succès quand la modification a levé
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs:996-1043, 1314-1325`
- Symbole : `ParticleAssetInspectorPanel.ApplyChange`, `TryApplyBoolean` (et `TryApplyFloat`, `TryApplyInt`, `TryApplyEnum`, `TryApplyGuid`, `TryApplyColor`, `TryApplyFloatCurvePreset`, `TryApplyGradientPreset`)
- Preuve : `ApplyChange` attrape tout et ne renvoie rien : `catch (Exception exception) { Logs.WriteException(exception); SetStatus($"Failed to update {label}: ..."); }` (1038-1042) ; les appelants rendent ensuite `true` : `ApplyChange(() => setter(value), label); statusMessage = string.Empty; return true;` (1322-1324, même forme 1338-1340, 1351-1353, etc.) ; la commande renvoie `call.Succeed(new { asset_id = ..., property })` dès que `TrySetParticleProperty` rend `true` (`EditorRemoteParticleCommands.cs:156-161`).
- Faits : l'exception est journalisée (pas avalée en silence), mais le résultat distant est faux. Les bornes de `Validate` (`EditorRemoteParticleCommands.cs:205-244`) rendent ce cas rare.
- Hypothèses : aucune.

### D7 — Le `Looping` de chaque émetteur est écrasé par celui du composant
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/ParticleSystemComponent.cs:46, 287-290`
- Symbole : `ParticleSystemComponent.RebuildRuntime`
- Preuve : `public bool Looping { get; set; } = true;` (46) et `_runtimeInstance.Emitters[emitterIndex].Looping = Looping;` (289) pour tous les émetteurs.
- Faits : `ParticleEmitterDefinition.Looping` est sérialisé (`ParticleEffectAssetJsonSerializer.cs:79, 97`), éditable dans l'inspecteur et à distance (clé `looping`, `ParticleAssetInspectorPanel.cs:1234-1235`, `EditorRemoteParticleCommands.cs:41`), mais n'a aucun effet en jeu : un émetteur de rafale non bouclé boucle avec un composant par défaut, et deux émetteurs d'un même effet ne peuvent pas différer. La démo le contourne (« Looping is copied from the asset's first emitter because the component writes its own Looping value into every emitter », `ParticleSystemDemo.cs:118-125`). Le document `particle-system-features.md` (ligne 137) le décrit.
- Hypothèses : aucune.

### D8 — Quatre champs d'authoring sont stockés et édités sans effet au runtime, dont `Enabled`, que le gizmo respecte
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Particles/Authoring/ParticleEmitterDefinition.cs:12, 264, 272, 282`, `CasaEngine.Editor/Runtime/Overlays/EditorParticleWireOverlayRenderer.cs:104-107`
- Symbole : `ParticleEmitterDefinition.Enabled`, `ParticleRendererModule.RenderMode`, `ParticleRendererModule.AlwaysVisible`, `ParticleSortMode.Layer`
- Preuve :
  - `rg "\.Enabled\b"` dans `CasaEngine/Framework/Particles`, `ParticleSystemComponent.cs` et `ParticleRendererComponent.cs` ne trouve que la sauvegarde (`ParticleEffectAssetJsonSerializer.cs:77`) ; le constructeur de `ParticleRuntimeInstance` crée un runtime pour chaque émetteur (`ParticleRuntimeInstance.cs:120-125`) ;
  - le gizmo, lui, saute l'émetteur : `if (!emitter.Enabled) { continue; }` (`EditorParticleWireOverlayRenderer.cs:104-107`) ;
  - `RenderMode` n'est lu par aucun code du rendu (`rg RenderMode` dans `ParticleRendererComponent.cs` : rien) ; il n'est que copié (`ParticleRenderPacketExtractor.cs:50`) ;
  - `ParticleSystemComponent.AlwaysVisible` (98-128) n'a pas de lecteur (`rg "\.AlwaysVisible\b"` dans `CasaEngine`, `CasaEngine.Editor`, `CasaEngine.EditorServices`) ;
  - `ParticleRenderPacketSorter.Compare` ne teste que `Distance` (ligne 40).
- Faits : un émetteur désactivé dans l'inspecteur ou par `particle.set_property enabled=false` continue d'émettre et d'être dessiné, mais son gizmo disparaît. Le document `particle-system-features.md` (lignes 44, 179) mentionne `Enabled` et `AlwaysVisible`.
- Hypothèses : aucune.

### D9 — L'aperçu de l'éditeur reformate son texte de métriques à presque chaque frame
- Gravité : majeur (`AGENTS.md` §9.3 : interpolation de chaîne dans `Update`)
- Fichier : `CasaEngine.Editor/Controls/ParticlePreviewViewport.cs:218-235, 478-511`
- Symbole : `ParticlePreviewViewport.Update`, `RefreshMetricsText`
- Preuve : `Update` appelle `RefreshMetricsText()` (234) ; la chaîne est reconstruite dès qu'un compteur change : `string metricsText = $"Alive: {_lastAliveCount}  Dead: {_lastDeadCount}  Emit/Kill: {_lastEmittedCount}/{_lastKilledCount} ..."` (507-509), puis `SetText` (510).
- Faits : le garde-fou (486-496) évite le travail quand rien ne change, mais `AliveCount`, `LastEmittedCount` et `LastKilledCount` changent presque à chaque frame pendant la lecture d'un effet continu ; il y a alors une chaîne formatée et une remise en page locale par frame.
- Hypothèses : le coût réel n'est pas mesuré.

### D10 — Le tri des paquets est un tri par insertion de toute la liste à chaque flush, et sa comparaison n'est pas transitive
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Particles/Rendering/ParticleRenderPacketSorter.cs:7-46`, `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs:98`
- Symbole : `ParticleRenderPacketSorter.Sort`, `Compare`
- Preuve : boucle `for` / `while (sortedIndex >= 0 && Compare(packets[sortedIndex], packet) > 0)` (11-23) sur tous les paquets de toutes les instances, appelée sans condition par `Flush` (`ParticleRendererComponent.cs:98`) ; `if (left.SortMode == ParticleSortMode.Distance || right.SortMode == ParticleSortMode.Distance) { return right.DistanceToCameraSquared.CompareTo(...); } return 0;` (40-45).
- Faits : le coût est quadratique dans le pire cas (paquets `Distance` arrivant dans l'ordre inverse) ; sans allocation. Quand des émetteurs `Distance` et `None` partagent la même file et la même couche, `A(None)=C(None)` mais `A<B(Distance)<C` peut tenir : l'ordre obtenu dépend de l'ordre d'arrivée.
- Hypothèses : aucune.

### D11 — `ParticleBurst` se dit en temps normalisé, le runtime le lit en secondes
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Particles/Authoring/ParticleBurst.cs:3-5`
- Symbole : `ParticleBurst`
- Preuve : `/// One-shot emission burst in normalized emitter playback time.` (4), alors que `if (burst.Time < 0.0f || burst.Time > duration)` et `float triggerTime = cycleStartTime + burst.Time;` (`ParticleEmitterRuntime.cs:438, 443`) comparent `Time` à la durée en secondes.
- Faits : un auteur qui suit le commentaire écrit 0,5 pour « mi-durée » et obtient 0,5 s.
- Hypothèses : aucune.

### D12 — La « migration » v1 vers v2 ne fait que réécrire le numéro, et un fichier sans version est lu comme courant
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Particles/Serialization/ParticleEffectAssetJsonSerializer.cs:37-45, 64-72`
- Symbole : `ParticleEffectAssetJsonSerializer.Load`, `MigrateToCurrent`
- Preuve : `int version = node["version"]?.GetInt32() ?? ParticleEffectAsset.CurrentVersion;` (37) ; `MigrateToCurrent` : `node["version"] = ParticleEffectAsset.CurrentVersion; node["schema_version"] = ParticleEffectAsset.CurrentVersion;` (70-71) ; `asset.Version = ParticleEffectAsset.CurrentVersion;` (45).
- Faits : réponse au point de la consigne. Un fichier v1 est **lu en silence** : il passe `CanMigrate` (`version > 0 && version <= CurrentVersion`, 64-65), son nœud JSON est modifié sur place (le `JObject` de l'appelant), aucune transformation n'est faite et rien n'est journalisé. La v2 a été introduite par `8411270cf` (« add flipbook texture sheet animation »), dont le diff du sérialiseur ajoute seulement la clé `flipbook` et son repli `LoadFlipbook(node["flipbook"] as JObject, renderer.Flipbook)` : un v1 reçoit donc le flipbook par défaut (1 × 1, une image), ce qui équivaut à l'absence de flipbook. Le résultat est correct pour ce seul changement additif ; le mécanisme ne préviendrait d'aucun changement non additif futur. Une version future est refusée par `InvalidOperationException` (38-41), avec le numéro mais sans le fichier. Une version absente est prise pour la version courante, pas pour 1. Le test ne couvre que le refus d'une version future (`ParticleEffectAssetJsonSerializerTests.cs:132-135`).
- Hypothèses : aucune.

### D13 — Le dégradé de couleur initiale n'est lu qu'en t = 0
- Gravité : question
- Fichier : `CasaEngine/Framework/Particles/Runtime/ParticleRuntimeModuleInterfaces.cs:33`
- Symbole : `FixedParticleEmitterRuntimeModules.Initialize`
- Preuve : `Color startColor = _definition.Initial.StartColor.Evaluate(0.0f);` ; l'inspecteur et la commande distante proposent pourtant des préréglages de dégradé pour la couleur initiale (`startgradient`, `startcolorpreset`, `ParticleAssetInspectorPanel.cs:1287-1290`).
- Faits : toutes les clés de `StartColor` au-delà de t = 0 sont sans effet ; chaque particule naît avec la même couleur.
- Hypothèses : l'intention (couleur aléatoire dans le dégradé, comme dans d'autres moteurs, ou couleur unique) ne se tranche pas par le code.

### D14 — `foreach` sur les passes d'effet dans le flush des particules
- Gravité : question
- Fichier : `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs:209-220`
- Symbole : `ParticleRendererComponent.DrawPackets`
- Preuve : `foreach (EffectPass pass in _effect.CurrentTechnique.Passes)` par segment d'état ; le calque de l'éditeur fait la même chose en `for` indexé (`EditorParticleWireOverlayRenderer.cs:86-90`).
- Faits : §9.3 interdit un `foreach` sur un type qui alloue ; que l'énumérateur d'`EffectPassCollection` de MonoGame soit une structure n'a pas été vérifié dans cette session.
- Hypothèses : si l'énumérateur est une structure, il n'y a pas d'allocation.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. Cherché : `rg -i "PSX|PlayStation|PS1"` sur `CasaEngine/Framework/Particles`, `ParticleSystemComponent.cs`, `ParticleRendererComponent.cs`, les panneaux, l'aperçu, la vignette, les calques et les commandes distantes de l'éditeur : aucun résultat.

### 2.2 Hypothèses, à confirmer par l'auteur

Aucune relevée à la lecture. Tout avance avec le temps écoulé (règle du dépôt), voir la réponse 5 de la partie 4 ; le flipbook est en images par seconde fois âge en secondes (`ParticleEmitterRuntime.cs:537`).

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Trois chemins de lecture d'un `.particle`, avec trois traitements d'erreur
- Fichiers : `CasaEngine/Framework/Assets/Loaders/ParticleEffectAssetLoader.cs`, `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`, `CasaEngine.Editor/ContentBrowser/Services/ParticleSceneThumbnailRenderer.cs`
- Symboles : A = `ParticleEffectAssetLoader.LoadAsset` ; B = `ParticleAssetInspectorPanel.TryLoadAsset` ; C = `ParticleSceneThumbnailRenderer.TryLoadParticleAsset`
- Preuve : A : `var jsonDocument = JObject.Parse(File.ReadAllText(fileName)); var asset = new ParticleEffectAsset(); asset.Load(jsonDocument);` avec `catch` qui journalise (`ParticleEffectAssetLoader.cs:16-23`) ; B : `JObject.Parse(File.ReadAllText(fullPath))`, `particleAsset.Load(document)`, `catch { return false; }` (`ParticleAssetInspectorPanel.cs:405-432`) ; C : `JObject.Parse(File.ReadAllText(path))`, `asset.Load(node)`, `Validate`, `catch { return null; }` (`ParticleSceneThumbnailRenderer.cs:315-327`).
- Faits : même lecture ; B exige `emitters` et résout l'id par le catalogue, C valide, A ni l'un ni l'autre ; seul A journalise. Qui appelle A : `AssetContentManager.LoadNew` (via le registre ; `AssetContentManager.cs:233`). B : `GameEditor.TryOpenParticleAsset` (`GameEditor.cs:6172`) et `ReloadFromDisk` (`ParticleAssetInspectorPanel.cs:249`). C : la file de vignettes (appelant interne non relu). La ressemblance de A avec `AssetLoader<T>` est déjà consignée (`retrodoc-review-assets.md`, X4).
- Systèmes qui en dépendent : S19, S09 (assets), S31 (Content Browser).
- Piste : un seul point de lecture qui rend l'asset ou des erreurs avec contexte (D2, D4, D5).

### X2 — `NormalizeOrFallback` recopiée à l'identique
- Fichiers : `CasaEngine/Framework/Particles/Runtime/ParticleShapeSampler.cs`, `CasaEngine/Framework/Particles/Runtime/ParticleRuntimeModuleInterfaces.cs`
- Symboles : `ParticleShapeSampler.NormalizeOrFallback` ; `FixedParticleEmitterRuntimeModules.NormalizeOrFallback`
- Preuve : `ParticleShapeSampler.cs:123-132` et `ParticleRuntimeModuleInterfaces.cs:98-107` : même corps (`float lengthSquared = value.LengthSquared(); if (lengthSquared <= ...) { return fallback; } return value / MathF.Sqrt(lengthSquared);`), seuil `Epsilon = 0.000001f` contre littéral `0.000001f`.
- Faits : appelée par les échantillonneurs de forme (lignes 48, 61, 112) et par `Initialize` (ligne 38).
- Systèmes qui en dépendent : S19.
- Piste : une seule aide privée partagée.

### X3 — Trois fois la même interpolation linéaire par clés
- Fichiers : `CasaEngine/Framework/Particles/Authoring/FloatCurve.cs`, `CasaEngine/Framework/Particles/Authoring/ColorGradient.cs`
- Symboles : `FloatCurve.Evaluate` ; `ColorGradient.EvaluateColor` ; `ColorGradient.EvaluateAlpha`
- Preuve : `FloatCurve.cs:65-107`, `ColorGradient.cs:233-274` et `276-312` : même structure (première clé, dernière clé, boucle `for` avec `previousKey`, `segmentLength <= 0.0f`, `segmentT`), seul le type interpolé change ; `Clamp01` est aussi recopiée (`FloatCurve.cs:203-216`, `ColorGradient.cs:357-370`, et deux variantes sans test NaN dans `FloatCurveKey`, `ColorGradientKey`, `AlphaGradientKey`).
- Faits : appelées par `FixedParticleEmitterRuntimeModules.Update` à chaque particule et chaque frame (`ParticleRuntimeModuleInterfaces.cs:79-85`).
- Systèmes qui en dépendent : S19.
- Piste : une recherche de segment commune ; à peser contre le coût d'un appel générique dans le chemin chaud.

### X4 — Validation de `SimulationSpeed` et `EmissionScale` et mesure du temps recopiées sur trois niveaux
- Fichiers : `ParticleSystemComponent.cs`, `ParticleRuntimeInstance.cs`, `ParticleEmitterRuntime.cs`, `ParticleRendererComponent.cs`
- Symboles : les setters `SimulationSpeed` et `EmissionScale` ; `GetElapsedMilliseconds`
- Preuve : même test `float.IsNaN(value) || float.IsInfinity(value) || value < 0.0f` et même message « Simulation speed must be finite and non-negative. » (`ParticleSystemComponent.cs:55-58`, `ParticleRuntimeInstance.cs:54-57`, `ParticleEmitterRuntime.cs:51-54`), idem pour `EmissionScale` ; `(Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency` (`ParticleRuntimeInstance.cs:279-280`, `ParticleSystemComponent.cs:419-420`, `ParticleRendererComponent.cs:363-364`).
- Faits : le composant pousse la valeur à l'instance, qui la pousse à chaque émetteur, chacun revalidant.
- Systèmes qui en dépendent : S19.
- Piste : valider une fois à l'entrée publique.

### X5 — Deux multiplications de couleurs octet par octet
- Fichiers : `ParticleRuntimeModuleInterfaces.cs`, `ParticleRenderPacketExtractor.cs`
- Symboles : `FixedParticleEmitterRuntimeModules.MultiplyColors` ; `ParticleRenderPacketExtractor.ApplyTint`
- Preuve : `(byte)(first.R * second.R / 255)` (`ParticleRuntimeModuleInterfaces.cs:91-95`) et `(byte)(particleColor.R * colorTint.R / 255)` (`ParticleRenderPacketExtractor.cs:65-69`) ; `ApplyTint` remplace l'alpha par `particleAlpha * tint.A`.
- Faits : la première sert à la couleur sur la durée de vie, la seconde à la teinte du composant.
- Systèmes qui en dépendent : S19.
- Piste : une aide commune pour R, G, B.

### 3.2 Candidats

### C1 — `ParticleRenderPacketSorter` et `SortKeyGenerator`
- Fichiers : `CasaEngine/Framework/Particles/Rendering/ParticleRenderPacketSorter.cs`, `CasaEngine/Framework/Rendering/Draw/SortKeyGenerator.cs`
- Symboles : `ParticleRenderPacketSorter.Compare` ; `SortKeyGenerator.Generate`
- Preuve : le premier compare `RenderQueue` (entier, défaut 3000), `Layer`, puis la distance de loin à près (`ParticleRenderPacketSorter.cs:28-42`) ; le second fabrique une clé `ulong` à partir d'une `RenderQueue` énumérée et d'une distance (`SortKeyGenerator.cs:44`, `79` : `QueueBits(queue) << 60`), appelé par `RenderItemOrder.cs:53`.
- Faits : les deux ordonnent des éléments transparents par file puis distance ; leurs files ne sont pas du même type (entier libre contre énumération). Qui appelle le premier : `ParticleRendererComponent.Flush` (ligne 98) ; le second : `RenderItemOrder` (`rg`).
- Systèmes qui en dépendent : S19, S15 (déjà ouvert dans `retrodoc-review-sprites.md`, point 19), S16 (pipeline).
- Piste : laissé ouvert ; `SortKeyGenerator` n'a pas été relu en entier dans cette session.

## 4. Réponses aux points de la fiche S19

1. Marqueurs (TODO, FIXME, HACK) : aucun dans le périmètre (`rg` sans résultat). Écarté.
2. « Fonctionnalité partielle : rien relevé » : contredit. `Enabled`, `RenderMode`, `AlwaysVisible` et `ParticleSortMode.Layer` sont stockés sans effet (D8) ; le `Looping` d'émetteur est écrasé (D7) ; l'espace `Local` ne suit pas l'entité (D1).
3. `ParticleRendererComponent` (« nom seul ; base non vérifiée ») : `public sealed class ParticleRendererComponent : DrawableGameComponent, IViewFlushableRenderer` (`ParticleRendererComponent.cs:13`). `ParticleSystemComponent : SceneComponent` confirmé (`ParticleSystemComponent.cs:26`).
4. Soupçon PSX `ParticleEmitterRuntime.cs:537` (`FramesPerSecond`) : écarté. Le code multiplie l'âge en secondes (`particle.Age += elapsedSeconds`, `ParticleRuntimeModuleInterfaces.cs:63`) par des images par seconde ; « frames » désigne les images d'atlas. `FlipbookFrameIndex` (`ParticleRendererComponent.cs:282`) est un indice d'atlas. Conclusion E1 et E2 confirmée.
5. Temps écoulé ou frame (point de la consigne) : temps écoulé partout. Émission continue : `_emissionAccumulator += activeDeltaSeconds * scaledRate` (`ParticleEmitterRuntime.cs:390`) ; rafales : temps de déclenchement en secondes comparé au temps actif (`ParticleEmitterRuntime.cs:443-444, 472-480`) ; durée de vie : `particle.Age += elapsedSeconds; if (particle.Age >= particle.Lifetime) return false;` (`ParticleRuntimeModuleInterfaces.cs:63-67`) ; lecture : `PlaybackTime += elapsedSeconds * _simulationSpeed` (`ParticleEmitterRuntime.cs:259-260`). La vignette chauffe la simulation par pas de `WarmupSeconds / WarmupStepCount` secondes (`ParticleSceneThumbnailRenderer.cs:330-335`). Aucun compteur par frame.
6. Chemin chaud (point de la consigne) : la simulation (`ParticleEmitterRuntime.Update`, `SimulateParticles`, `FixedParticleEmitterRuntimeModules.Update`) n'alloue pas : pool fixe, listes vivantes et libres en tableaux, `Particle` structure, boucles `for`, pas de LINQ ni de lambda ; `ParticleRuntimeMetrics` est un `readonly record struct` (`ParticleRuntimeMetrics.cs:3`). L'extraction remplit une liste conservée (`_renderPackets`, `ParticleSystemComponent.cs:37`, `destination.Clear()` dans l'extracteur) qui ne croît qu'au besoin ; le rendu agrandit ses tableaux de sommets et d'indices seulement quand ils manquent (`EnsureCapacity`, `ParticleRendererComponent.cs:119-132`). Restent : D14 (`foreach` sur les passes, à vérifier), D10 (tri quadratique, sans allocation), D9 (formatage de chaîne par frame dans l'aperçu de l'éditeur). Aucune chaîne formatée dans `Update` ou `Draw` du runtime (les messages de `Validate` ne sont construits qu'à l'appel de `Validate`).
7. Migration v1 → v2 (point de la consigne) : un v1 est lu en silence, le numéro seul est réécrit, et la seule différence (le flipbook) prend son défaut. Détail et preuve en D12. Les deux documents « v1 v2 migration » parlent d'une génération du système (V1 actuelle, V2 proposée), pas du numéro de format.
8. Éditeur et commandes `particle.*` (point de la consigne) :
   - écrit dans l'asset : `particle.set_property` modifie l'asset en mémoire du panneau, sans sauvegarder (`ParticleAssetInspectorPanel.cs:350-383`), sur une liste blanche de clés bornées (`EditorRemoteParticleCommands.cs:37-90, 205-244`) ; `particle.save` écrit le fichier par `EditorAssetWriterService.SaveAsset` (`ParticleAssetInspectorPanel.cs:282`) ; `particle.create` écrit le fichier et le catalogue (`GameEditor.Remote.cs:524-530`) ; `particle.drop` modifie le monde (`EditorWorldOperations.DropParticleAsset`, non relu) ;
   - annulation : chaque modification du panneau est une commande d'historique qui garde deux instantanés JSON (`ParticleAssetInspectorPanel.cs:1005-1032`) ; l'annulation recharge l'asset depuis l'instantané (`ApplySerializedParticleAssetState`, 1058-1087), donc remplace l'instance ; sans contexte d'historique, la modification est appliquée sans entrée (1036) ;
   - erreurs avalées : D4 (ouverture), D5 (vignette), D3 (texture du rendu) ; D6 (succès annoncé après échec) ; `particle.create` ne rattrape que `IOException` et `UnauthorizedAccessException` (`GameEditor.Remote.cs:532`).
9. `base.Draw` (point de la consigne) : `ParticleSystemComponent.Draw` appelle `base.Draw(elapsedTime)` (`ParticleSystemComponent.cs:231`) ; `ParticleRendererComponent` ne redéfinit pas `Draw` (lu en entier) : il dessine par `Flush` (`IViewFlushableRenderer`), et son `Update` appelle `base.Update(gameTime)` (ligne 71) ; `EditorParticleWireOverlayRenderer.Draw` n'est pas un composant (`IDisposable` seulement, ligne 13).
10. Limite de la fiche « lien entre `ParticleRenderPacketExtractor` et le dessin réel » : levée. `ParticleSystemComponent.Draw` extrait (`ParticleSystemComponent.cs:254`) puis `Submit` au `ParticleRendererComponent` (256) ; celui-ci est passé au pipeline comme `IViewFlushableRenderer` (`CasaEngineGame.cs:472-478`), qui appelle `Flush` (`DefaultViewPipeline.cs`, signatures lignes 31-90, corps non relu).
11. Doublon candidat `ParticleRenderPacketSorter` / `SortKeyGenerator` : laissé ouvert (C1).
12. `ParticleShapeSampler.cs` non ouvert par la fiche : lu en entier ; formes cohérentes avec le gizmo, sauf que le gizmo de cône borne l'angle à 80° (`EditorParticleWireOverlayRenderer.cs:162`) quand l'échantillonneur accepte 180° (`ParticleShapeSampler.cs:106`) ; affichage seulement.

## 5. Rattachements (P21)

Rien à signaler. `ParticleRendererComponent` (dans `Application/Components/`) et `ParticleSystemComponent` (dans `Scene/Entities/Components/`) sont hors de `Particles/` mais déjà rangés dans S19 par la fiche ; `ParticleEffectAssetLoader` est compté dans S09 (`retrodoc-review-assets.md`, ligne 14).

## 6. Limites de lecture

- `ParticleAssetInspectorPanel.cs` : la construction des champs (lignes 1-199, 460-989, 1507-1836) n'est vue que par `rg` ; les liaisons d'un champ à sa propriété n'ont pas toutes été relues.
- `ParticlePreviewViewport.cs` : lignes 1-209 et 530-589 non lues ; `ParticleSceneThumbnailRenderer.cs` : lu en partie.
- `EditorWorldOperations.DropParticleAsset`, `DefaultViewPipeline` (corps), `EditorAssetWriterService.SaveAsset`, `SceneComponent.Draw` non relus.
- L'énumérateur de `EffectPassCollection` (MonoGame) n'a pas été vérifié (D14).
- Les tests de `CasaEngine.Tests/Particles/` n'ont été lus que par `rg`.
- Aucun build, test, démo ni éditeur lancé : D1 est déduit du code, sans vérification visuelle.

## 7. Décompte

- Défauts (D) : 14 (1 bloquant, 5 majeurs, 6 mineurs, 2 questions)
- Imitations PSX établies (P) : 0
- Hypothèses PSX (H) : 0
- Doublons constatés (X) : 5
- Doublons candidats (C) : 1
- Défauts ajoutés le 2026-12-23, partie 8 (D15 à D18) : 4 (1 bloquant, 3 mineurs)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.36), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `9f08ec813`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D15 — Un `.particle` illisible ou absent du catalogue fait échouer `InitializeWithWorld`
- Gravité : mineur (même forme que D7 de `retrodoc-review-animation2d.md` : l'exception sort de l'entrée dans le monde, avec le fichier dans le journal)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/ParticleSystemComponent.cs:354-364`, `CasaEngine/Framework/Assets/AssetContentManager.cs:228, 233`, `CasaEngine/Framework/Assets/Loaders/ParticleEffectAssetLoader.cs:21-25`
- Symbole : `ParticleSystemComponent.LoadParticleEffectAsset`, `ParticleSystemComponent.InitializeWithWorld`, `AssetContentManager.LoadNew`
- Preuve : `_particleEffectAssetHandle = Owner.World.Game.AssetContentManager.Acquire<ParticleEffectAsset>(ParticleEffectAssetId);` (`ParticleSystemComponent.cs:362`), sans `try` ; le chargeur rend `null` après `Logs.WriteException(...)` (`ParticleEffectAssetLoader.cs:21-24`) ; `LoadNew` lève alors `InvalidOperationException($"IAssetLoader can't load {fullFileName}")` (`AssetContentManager.cs:233`) et, pour un id absent du catalogue, `Asset not found with id` (ligne 228).
- Faits : un JSON mal formé, une version refusée (`ParticleEffectAssetJsonSerializer.cs:38-41`), une énumération inconnue ou un nombre non fini dans un `.particle` référencé par `particle_effect_asset_id` fait lever `InitializeWithWorld` de l'entité. La cause réelle n'est que dans le journal, avec le nom du fichier. Le message lu par l'appelant est « IAssetLoader can't load <path> ». Le chemin `SetParticleEffectAsset` n'est pas concerné.
- Hypothèses : la façon dont le chargement du monde traite cette exception n'a pas été relue.

### D16 — Ni l'Inspector de particules ni `particle.set_property` n'exposent l'espace de simulation ; Add Emitter crée un émetteur `Local` qu'on ne peut pas corriger dans l'outil
- Gravité : mineur (manque d'outil, mais il aggrave D1 : la valeur par défaut défectueuse ne se corrige qu'à la main)
- Fichier : `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs:503-547, 646-650`, `CasaEngine.Editor/Remote/EditorRemoteParticleCommands.cs:37-90, 205-210`
- Symbole : `ParticleAssetInspectorPanel.BuildEmitterGroup`, `ParticleAssetInspectorPanel.AddEmitter`, `EditorRemoteParticleCommands.Keys`, `EditorRemoteParticleCommands.Validate`
- Preuve :
  - `BuildEmitterGroup` n'a aucune ligne pour `Simulation.SimulationSpace`. Dans `CasaEngine.Editor`, `rg SimulationSpace` ne trouve que les préréglages (`GameEditor.cs:5196, 5234, 5277, 5328`).
  - `AddEmitter` fait `new ParticleEmitterDefinition { Name = $"Emitter {nextIndex}" }` (648), dont l'espace par défaut est `Local` (`ParticleEmitterDefinition.cs:201`).
  - La liste blanche `Keys` n'a pas de clé d'espace, et `Validate` répond `'{normalizedKey}' is not a particle property a command may set (see particle.get).` (209). Le rejeu S19b l'a vu sur `simulationspace=World`.
- Faits : un émetteur ajouté dans l'éditeur tombe sous D1 dès que son entité n'est pas à l'origine. L'aperçu ne le montre pas, car son entité est à l'origine (`ParticlePreviewViewport.cs:464-472`). La seule correction possible est de modifier la clé `simulation_space` du fichier à la main.
- Hypothèses : aucune.

### D17 — Les dégradés Fire, Smoke et Magic ont un alpha nul en t = 0 : pris comme couleur initiale, ils rendent chaque particule transparente toute sa vie
- Gravité : bloquant (résultat faux : les étincelles de la démo et le préréglage Fire Loop de l'éditeur ne dessinent rien de visible)
- Fichier : `CasaEngine/Framework/Particles/Authoring/ColorGradient.cs:184, 195, 206`, `CasaEngine/Framework/Particles/Runtime/ParticleRuntimeModuleInterfaces.cs:33, 52, 83-84`, `CasaEngine/Framework/Particles/Rendering/ParticleRenderPacketExtractor.cs:62-69`, `CasaEngine/Content/Shaders/TexturedPrimitive.fx:68`, `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs:345-351`
- Symbole : `ColorGradient.Fire`, `ColorGradient.Smoke`, `ColorGradient.MagicBlue`, `FixedParticleEmitterRuntimeModules.Initialize` et `Update`, `ParticleRenderPacketExtractor.ApplyTint`
- Preuve :
  - Les trois dégradés commencent par `AddAlphaKey(0.0f, 0.0f)` (184, 195, 206).
  - `Initialize` ne lit que `StartColor.Evaluate(0.0f)` (33, voir D13) et pose `particle.Alpha = startColor.A / 255.0f` (52).
  - `Update` garde l'alpha de `StartColor` comme facteur : `particle.Color = MultiplyColors(particle.StartColor, …)` puis `particle.Alpha = (particle.Color.A / 255.0f) * …` (83-84).
  - L'octet alpha du sommet est donc 0 (`ApplyTint`, 64-69), et le shader renvoie `SAMPLE_TEXTURE(...) * input.Color` (`TexturedPrimitive.fx:68`).
  - Cas touchés :
    - étincelles de la démo : `Fire()` + `Additive` (`ParticleSystemDemo.cs:260, 271`) ;
    - préréglage éditeur Fire Loop : `Fire()` + `Additive` (`GameEditor.cs:5230, 5244`) ;
    - fumée de la démo et préréglage Smoke Puff : `Smoke()` + `Alpha` (`ParticleSystemDemo.cs:300, 309` ; `GameEditor.cs:5273, 5287`) ;
    - préréglage par défaut : `MagicBlue()` + `Alpha` par défaut (`GameEditor.cs:5192`).
- Faits :
  - En `Additive`, une particule d'alpha nul n'ajoute rien. C'est le cas des étincelles de la démo (aucune visible sur 13 captures de 1,2 à 4 s, traces S19b) et du préréglage Fire Loop (capture du tutoriel : `Alive: 17`, aucun quad).
  - En `Alpha`, la couleur s'ajoute sans rien occulter. La fumée de la démo apparaît blanche sur le ciel bleu.
  - Le feu de la démo est visible : son dégradé initial a un alpha de 0,9 en t = 0 (`ParticleSystemDemo.cs:187`).
  - Les boutons de préréglage **Fire**, **Smoke** et **Magic** de **Start Gradient**, et la clé distante `startcolorpreset`, produisent le même effet.
- Hypothèses :
  - Les formules de mélange viennent de MonoGame, bibliothèque externe non vérifiée dans le dépôt : `BlendState.Additive` = SourceAlpha/One, `BlendState.AlphaBlend` = One/InverseSourceAlpha. Les observations concordent avec elles.
  - Que la correction relève de D13 (lire le dégradé sur la durée de vie) ou des dégradés eux-mêmes ne se tranche pas par le code.

### D18 — Une version 0 ou négative est refusée avec le message « newer than supported »
- Gravité : mineur (le message trompe sur la cause, et il n'apparaît que dans le journal, voir D15)
- Fichier : `CasaEngine/Framework/Particles/Serialization/ParticleEffectAssetJsonSerializer.cs:38-41, 64-65`
- Symbole : `ParticleEffectAssetJsonSerializer.Load`, `CanMigrate`
- Preuve : `CanMigrate` renvoie `version > 0 && version <= ParticleEffectAsset.CurrentVersion` (64-65). Tout refus lève `$"Particle effect asset version {version} is newer than supported version {ParticleEffectAsset.CurrentVersion}."` (40).
- Faits : un `.particle` dont la clé `version` vaut `0` ou `-1` est refusé avec « version 0 is newer than supported version 2. ». Le même message sert pour une version trop ancienne ou invalide et pour une version future.
- Hypothèses : aucune.

## 9. État après la fusion d'origin/main (2026-12-23)

- Origine : relevé pendant la résolution des conflits de la fusion d'`origin/main` (`b8d0bc6d8`) dans la branche du chantier, commit `369c26ec8`. Les entrées des parties 1 à 8 décrivent le code lu à leur date et ne sont pas réécrites.
- Seuls les défauts ci-dessous ont été relus sur le code fusionné ; les autres entrées de cet audit n'ont pas été rejouées et peuvent être périmées elles aussi.
- D1 (émetteur `Local` dessiné autour de l'origine du monde) : corrigé sur `main`. `ParticleRenderPacketExtractor.ExtractEmitter` reçoit `runtimeInstance.WorldMatrix` et traite à part l'espace local (`CasaEngine/Framework/Particles/Rendering/ParticleRenderPacketExtractor.cs:18, 47, 64`).
- D12 (fichier sans clé `version` lu comme la version courante) : le fait n'est plus vrai. Une clé absente vaut `ParticleEffectAsset.LegacyWriteVersion` (`ParticleEffectAssetJsonSerializer.cs:85`). Le reste de D12 n'a pas été relu.
- D8 : corrigé en partie. Le mode de rendu `Mesh` est dessiné (`CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs:239, 251, 335-337`) ; `Enabled`, `AlwaysVisible` et le tri `Layer` restent sans effet d'après la relecture de l'agent rédacteur.
- D12, précision : la version 1 reste lue sans message.
- D16 : corrigé en partie. L'Inspector a une ligne Simulation Space (`CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs:715-717`) ; `particle.set_property` n'a pas de clé pour elle.
- Relus et toujours vrais d'après l'agent rédacteur (sonnet, lecture du code seule, 2026-12-23) : D2 à D7, D9 à D11, D13, D15, D17, D18. Non tranché : D14.
- Les quatre documents du système (`docs/engine/particles.md`, `docs/editor/particles-editor.md`, `docs/architecture/particles.md`, `docs/tutorials/particles.md`) ont été mis à jour sur ces points le 2026-12-23, par lecture du code, sans vérification indépendante : le suivi les porte `incomplete`.
