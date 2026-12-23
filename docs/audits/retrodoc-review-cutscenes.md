# Revue du système S22 — Cutscenes

- Date : 2026-12-23
- Commit lu : `4696b8f74`
- Objet : audit de revue du système S22, Cutscenes, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.41). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S22 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

**Lu en entier** (runtime, 5 869 lignes, plus les fichiers d'appui) :
- `CasaEngine/Framework/Cutscenes/` : les 52 fichiers directs et `Serialization/CutsceneAssetJsonSerializer.cs` (1 099 lignes), dont `CutsceneDirector.cs` (796), `CutsceneActionCoroutineFactory.cs` (2 078), `CutsceneValidator.cs` (605), les 33 classes `*CutsceneActionData` (32 types et `UnknownCutsceneActionData`), `CutsceneActionTypes.cs`, `CutsceneRoles.cs`, `CutscenePlayParameters.cs`, `CutsceneInputWatch.cs`, `CutsceneDebugSnapshot.cs`, `CutsceneAsset.cs`, `ICutsceneEffectHost.cs`, notifications et énumérations.
- `CasaEngine/Framework/Scene/Entities/Components/CutsceneBindingComponent.cs` (142), `CasaEngine/Framework/Assets/Loaders/CutsceneAssetLoader.cs` (26).
- `CasaEngine.EditorServices/Cutscenes/CutscenePreviewSettings.cs` (146), `CutsceneSaveGuard.cs` (98), `CutsceneEditSession.cs` (73), `SetCutsceneActionPropertyCommand.cs` (81).
- `CasaEngine.Editor/CutsceneEditOperation.cs` (89).
- Appuis hors système, lus pour trancher : `CasaEngine/Framework/Scripting/Coroutines/WaitForFrames.cs`, `CoroutineUpdateContext.cs`, `CoroutineManager.cs:300-459`, `CasaEngine/Core/Serialization/JsonHelper.cs:12-98` (extraits), `AssetContentManager.cs:96-155, 215-243`, `StaticSpriteComponent.cs:641-649` et lignes 208-340 par recherche, `GameManager.cs:21-26, 534-549`, ADR-0088 (en-tête, décision, conséquences), ADR-0304 (en-tête, contexte, décision), ADR-0313 (en-tête, décision par recherche).

**Lu en partie** (éditeur) :
- `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs` (2 584) : lignes 1180-1400, 1522-1562, 2302-2342, plus tous les `catch` par `rg`.
- `CasaEngine.Editor/Controls/CutsceneTimelinePanel.cs` (1 279) : lignes 22-126 (en-têtes), 230-360.
- `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs` (902) : lignes 560-901.
- `CasaEngine.Editor/Controls/Cutscenes/CutsceneActionMenu.cs` (190) : lignes 100-190.
- `CasaEngine.Editor/Controls/CutsceneDetailsPanel.cs` (1 093) : en-tête (lignes 1-60).
- `CasaEngine.Editor/Controls/Cutscenes/CutsceneTimelineControl.cs` (71) : en-têtes.
- `CasaEngine.EditorServices/Cutscenes/CutsceneLoadFidelity.cs` (218) : lignes 1-80.
- `CasaEngine.EditorServices/Cutscenes/CutsceneActionProperty.cs`, `CutsceneActionPropertyEditor.cs` : par `rg` (listes de chaînes).
- `CasaEngine.Editor/GameEditor.cs` : lignes 4495-4540.
- Recherche ciblée (`rg` de `$"`, `ToString(`, `new List<`, LINQ) dans `CutsceneTimelineItemRenderer.cs`, `CutsceneTimelineLabelRoom.cs`, `CutsceneScreenFadeOverlay.cs`, `CutscenePreviewTransport.cs`, `CutscenePreviewEffectHost.cs` : aucun résultat.
- Document `cutscene_commandes_sequentielles_async_coroutine.md` dans `docs/engine/` : lignes 320-345 seulement, comme contexte.

**Non lu** : le reste de `CasaEngine.EditorServices/Cutscenes/` (39 autres fichiers, environ 6 900 lignes), `CutsceneOutlinerPanel*.cs`, `CutsceneBindingComponentEditor.cs`, `CutsceneChoiceValueEditor.cs`, `Controls/Timeline/` (5 030 lignes, contrôle générique), les tests.

## 1. Défauts de code

### D1 — Un `blend_mode` inconnu de `FadeScreen` devient `Additive` sans erreur de format
- Gravité : majeur (spec `cutscene-actions`, exigence « Valeurs JSON communes » ; `AGENTS.md` §9.7)
- Fichier : `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs:556, 1083-1089`
- Symbole : `CutsceneAssetJsonSerializer.ParseBlendMode`
- Preuve : `BlendMode = ParseBlendMode(node["blend_mode"]),` (ligne 556) ; `return !string.IsNullOrEmpty(text) && Enum.TryParse<SpriteBlendMode>(text, out var blendMode) ? blendMode : SpriteBlendMode.Additive;` (lignes 1086-1088). La spec : « un nom d'énumération par sa chaîne exacte ; toute valeur mal formée SHALL être conservée comme erreur de format par clé ». `FadeScreenCutsceneActionData` n'a pas de `FormatErrors` (`FadeScreenCutsceneActionData.cs:11-29`), et le validateur ne contrôle que `duration_seconds` (`CutsceneValidator.cs:147-153`).
- Faits : une faute de frappe dans `blend_mode` d'un `FadeScreen` charge et joue avec `Additive`, sans message. Les autres actions passent par `ReadEnum` (ligne 888), qui consigne l'erreur.
- Hypothèses : `Enum.TryParse` accepte aussi une chaîne numérique (`"7"`) et rend alors une valeur hors énumération. Non vérifié par un test. Dans l'éditeur, `CutsceneLoadFidelity` relève peut-être la valeur réécrite comme une perte (non lu en entier).

### D2 — Les champs des premières actions sont lus sans erreur de format : une valeur mal formée fait échouer le chargement de tout l'asset
- Gravité : majeur (spec `cutscene-actions`, exigence « Valeurs JSON communes » pour le vecteur `destination` ; `AGENTS.md` §9.7)
- Fichier : `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs:521-557, 590-592, 605-607`
- Symbole : `CutsceneAssetJsonSerializer.LoadAction`, `LoadPlaySound`, `LoadPlayMusic`
- Preuve :
  - `Seconds = node["seconds"]?.GetSingle() ?? 0f` (Wait, ligne 523) ; `Destination = node["destination"] is { } destinationNode ? destinationNode.GetVector3() : Vector3.Zero` (MoveTo, NavigateTo, lignes 528 et 535) ; `GetSingle()` pour `stopping_distance`, `timeout_seconds`, `fade_out_seconds`, `target_volume`, `duration_seconds`, `volume`, `fade_in_seconds` ; `GetByte()` pour `r`, `g`, `b` (lignes 552-554) ; `idNode.GetGuid()` (lignes 590, 605) ; `node["crossfade"]?.GetBoolean()` (ligne 607).
  - `JsonHelper.cs:29-32` : `return element.Value<float>();` ; lignes 44-47 : `element.Value<byte>()` ; lignes 92-98 : `X = element["x"].GetSingle(), ...` sans contrôle de présence.
  - Le même fichier offre `ReadVector3`, dont le commentaire dit « A malformed value is reported as a format error, not thrown » (lignes 934-955), utilisé seulement par `MoveBy` (ligne 734).
  - `CutsceneAssetLoader.cs:21-24` : `catch (Exception exception) { Logs.WriteException(...); return null; }`.
- Faits : pour Wait, MoveTo, NavigateTo, PlaySound (`sound_asset_id`, `volume`, `bus_name`), PlayMusic, StopMusic, FadeMusic et FadeScreen, aucune valeur mal formée n'est conservée par clé. Un `destination` sans `z` ou un `r` de 300 passe par `Value<T>` sans garde : l'exception sort de `CutsceneAsset.Load`, le chargeur la journalise avec le nom du fichier et rend null, et `AssetContentManager.LoadNew` lève alors « IAssetLoader can't load » (ligne 233). Le validateur ne voit jamais l'asset.
- Hypothèses : le type exact de l'exception (format, débordement, référence nulle) dépend de Newtonsoft et n'a pas été vérifié. Un nombre non fini accepté par `Value<float>` (littéral `NaN` de Newtonsoft) passerait le validateur, car `NaN < 0f` est faux (`CutsceneValidator.cs:36`). Non vérifié.

### D3 — Version : message faux pour une version nulle ou négative, `schema_version` écrit mais jamais lu
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs:19-20, 44-48, 87-88`
- Symbole : `CutsceneAssetJsonSerializer.Load`, `Save`, `CanMigrate`
- Preuve : `if (!CanMigrate(version)) { throw new InvalidOperationException($"Cutscene asset version {version} is newer than supported version {CutsceneAsset.CurrentVersion}."); }` ; `CanMigrate` : `version > 0 && version <= CutsceneAsset.CurrentVersion` ; `node["schema_version"] = CutsceneAsset.CurrentVersion;` ; `rg "schema_version"` dans le runtime ne trouve que la ligne 20.
- Faits : `"version": 0` ou `-1` est refusé, comme la spec le demande, mais le message dit « newer ». Une `version` non entière passe par `GetInt32()` (`Value<int>`) et ne lève pas l'`InvalidOperationException` décrite. `schema_version` n'a aucun lecteur. `CanMigrate` ne migre rien.
- Hypothèses : aucune.

### D4 — Valeurs ignorées sans message au chargement, conformément à la spec
- Gravité : question (la spec et le code concordent, `AGENTS.md` §9.7 demande de signaler un champ invalide)
- Fichier : `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs:52-54, 862-864, 1067-1081`
- Symbole : `LoadActions`, `ReadTarget`, `Load`
- Preuve : `if (actionsNode[index] is JObject actionNode) { actions.Add(LoadAction(actionNode)); }` ; `node["target"] is { Type: JTokenType.String } value ? value.GetString() : null` ; `asset.RootAction = node["root_action"] is JObject rootActionNode ? LoadAction(rootActionNode) : null;`.
- Faits : un élément non objet de `actions` disparaît sans trace dans le runtime. Un `target` non textuel devient « requis » dans le validateur, sans dire qu'une valeur était présente. Un `root_action` non objet devient « RootAction is required. ». Dans l'éditeur, `CutsceneLoadFidelity` compare le nombre d'éléments d'`actions` et le type de `root_action` (`CutsceneLoadFidelity.cs:7-11, 34-37`) et `CutsceneSaveGuard` refuse alors la sauvegarde.
- Hypothèses : à trancher par l'auteur. La spec (« Composition Sequence et Parallel ») rend la tolérance voulue au runtime.

### D5 — Allocations par tour de `Repeat` et à chaque `Parallel` dans la mise à jour des coroutines
- Gravité : mineur (`AGENTS.md` §9.3)
- Fichier : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:707, 767, 770-773, 985-1001, 1014, 1038, 1188`
- Symbole : `ExecuteAction` (cas `Repeat`, `Parallel`), `WithSoundAsset`
- Preuve : `var stack = new Stack<IEnumerator>();` dans la boucle de chaque enfant de chaque tour ; `var handles = new List<CoroutineHandle>(parallelAction.Actions.Count);` ; `$"Cutscene.Parallel[{index}]"` ; `WithSoundAsset(world, action.SoundAssetId, asset => { ... })` avec une lambda qui capture `action`, `audioService`, `world`.
- Faits : un `Repeat` sans fin alloue une pile par enfant à chaque tour, et un `Parallel` dans ce `Repeat` alloue une liste et une chaîne par branche à chaque tour. Ces allocations ont lieu dans `CoroutineManager.Update`, donc dans l'`Update` du monde. Elles ont lieu au démarrage d'une action, pas à chaque frame d'attente.
- Hypothèses : un `Repeat` court (une action par frame) alloue alors à chaque frame.

### D6 — L'échec d'un `NavigateTo` n'est pas journalisé, contrairement aux autres actions
- Gravité : mineur (`AGENTS.md` §9.10)
- Fichier : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:72-76, 84-88, 969-974`
- Symbole : `ExecuteAction` (cas `NavigateTo`), `FailPlay`
- Preuve : `owner.MarkRuntimeFailure(failureReason, playToken); yield break;` (lignes 74 et 86), alors que toutes les autres actions appellent `FailPlay`, qui fait `Logs.WriteError($"Cutscene action failed: {reason}");`.
- Faits : un `NavigateTo` sans agent, sans chemin ou en dépassement de délai passe la lecture en `Failed` avec la raison dans le snapshot de debug, mais n'écrit rien dans le journal.
- Hypothèses : aucune.

### D7 — `FadeMusic` dit avancer avec le delta réel, il avance avec le delta mis à l'échelle
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:1929-1932, 1957`
- Symbole : `FadeMusicBusInstruction.IsCompleted`
- Preuve : commentaire « Ramps the Music bus volume with the real frame delta » ; code `_elapsed += context.DeltaTime;` ; `FrameTime.cs:44-48` : `unscaledDeltaTime * timeScale, unscaledDeltaTime` (le premier est `DeltaTime`).
- Faits : avec une échelle de temps de 0, le fondu de musique ne progresse pas et l'action bloque. Le commentaire annonce le contraire.
- Hypothèses : le comportement voulu (mis à l'échelle ou réel) n'est écrit dans aucune source lue. À trancher par l'auteur.

### D8 — Un son introuvable ou un monde sans jeu ne fait pas échouer la lecture
- Gravité : question
- Fichier : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:985-1001, 1009-1012, 1183-1186`
- Symbole : `WithSoundAsset`, `PlaySound`, `PlayMusic`
- Preuve : `if (soundAssetId == Guid.Empty || world.Game == null) { return; }` ; `catch (Exception exception) { Logs.WriteException(new Exception($"Cutscene cannot load sound asset '{soundAssetId}'.", exception)); }` ; `if (audioService == null) { return; }`.
- Faits : un `sound_asset_id` absent du catalogue est journalisé et la lecture continue. Sans jeu, ou sans service audio, rien n'est journalisé. `OpenScreen`, `PlayVideo`, `ChangeWorld` et `ExitOnInput` font au contraire échouer la lecture sans jeu (lignes 207-215, 228-232, 253-261, 1836-1839).
- Hypothèses : la différence est peut-être voulue (le son ne bloque rien, `ICutsceneEffectHost.cs:13-17` : « Null plays nothing »). À confirmer par l'auteur.

### D9 — `ExitOnInput` n'attrape que `InvalidOperationException` en lisant le mapping et la cutscène suivante
- Gravité : question
- Fichier : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:1841-1849, 1871-1880`
- Symbole : `ResolveExitOnInput`
- Preuve : `catch (InvalidOperationException exception) { return (null, $"ExitOnInput: mapping '{action.Mapping}' cannot be used. {exception.Message}"); }`.
- Faits : `AssetContentManager.LoadNew` convertit un chargeur qui rend null en `InvalidOperationException` (`AssetContentManager.cs:233`), et le chargeur de cutscène attrape tout (`CutsceneAssetLoader.cs:21-24`). Une autre exception qui sortirait de `LoadCopy<ButtonsMapping>` traverserait la coroutine.
- Hypothèses : le chargeur de `ButtonsMapping` n'a pas été lu. Si une exception en sort, c'est la limite connue d'ADR-0088 (« the director's state stays `Playing` and `Ended` is not raised »). L'audit S07 (`retrodoc-review-scripting-and-coroutines.md`) ne la consigne pas comme défaut : rien n'y est cité.

### D10 — `Save` d'une action inconnue n'écrit que son `type`
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs:90-503`
- Symbole : `CutsceneAssetJsonSerializer.SaveAction`
- Preuve : `var node = new JObject { ["type"] = action.Type };` puis un `switch` sans branche `default` ni cas `UnknownCutsceneActionData` ; `UnknownCutsceneActionData.cs:3-13` ne garde que `UnknownType`.
- Faits : réécrire un asset qui contient un type inconnu perd tous les champs de ce nœud (un `type` absent est réécrit `"type": ""`). L'éditeur l'empêche : `CutsceneSaveGuard.TryFindTreeProblem` refuse la sauvegarde (`CutsceneSaveGuard.cs:59-63`, ADR-0134). Les autres appelants de `Save` (`CutscenePreviewSession.CopyAsset`, `CutsceneActionCatalog`, `CutsceneLoadFidelity`) ne réécrivent pas le fichier.
- Hypothèses : aucune.

### D11 — `CutsceneBindingComponent`, donnée de l'éditeur, est un composant du runtime
- Gravité : question (`AGENTS.md` §9.9 et §9.7 ; décidé par ADR-0313)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/CutsceneBindingComponent.cs:9-20, 101-141`
- Symbole : `CutsceneBindingComponent`
- Preuve : « The editor previews the cutscene with them; the game never reads them to play anything » ; ADR-0313 (Decision) : « It is editor data: the game never reads it to play anything ». La sauvegarde est dans `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` (trouvé par `rg -l CutsceneBindingComponent`).
- Faits : le runtime charge et garde, dans tout monde qui en porte, un composant que seul l'éditeur utilise. Aucun type de l'éditeur ne fuit : le composant n'utilise que des types du runtime.
- Hypothèses : à trancher par l'auteur. ADR-0313 en fait un choix, qui reste contraire à la lettre de §9.9 (« aucune feature éditeur ne fuit dans le runtime »).

### D12 — La ligne de temps de l'aperçu formate une chaîne à chaque dixième de seconde
- Gravité : mineur (`AGENTS.md` §9.3)
- Fichier : `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs:1294-1305, 1314-1338`
- Symbole : `CutsceneAssetInspectorPanel.Update`, `RefreshTimeText`
- Preuve : `_timeText.Text = string.Create(CultureInfo.InvariantCulture, $"{GetStatusWord(status)}   {elapsed:0.00} s  ·  {frames} frames");`, après un garde « only when what they show changes: the status, the tenth of a second ».
- Faits : pendant une lecture, la ligne est réécrite environ dix fois par seconde, depuis l'`Update` appelé à chaque frame. Le reste du chemin par frame lu est sans allocation : `RefreshPreviewStatus` compare une clé (lignes 2310-2329), `RefreshInputButtons` compare une version (lignes 1529-1533), `CutsceneTimelinePanel.Update` ne formate rien (lignes 240-264).
- Hypothèses : aucune.

### D13 — `CutscenePreviewSettings.Load` écarte sans message les entrées invalides
- Gravité : mineur (`AGENTS.md` §9.7)
- Fichier : `CasaEngine.EditorServices/Cutscenes/CutscenePreviewSettings.cs:81-107`
- Symbole : `CutscenePreviewSettings.Load`
- Preuve : `if (Guid.TryParse(property.Name, out Guid cutsceneId) && property.Value.Type == JTokenType.String && Guid.TryParse(...))` sans `else`.
- Faits : une clé qui n'est pas un GUID, ou une vue autre que `"2D"` ou `"3D"`, est ignorée sans trace. Un fichier illisible donne un avertissement (ligne 111). `Save` (lignes 119-145) n'attrape rien. Ses appelants n'ont pas été lus.
- Hypothèses : aucune.

### D14 — L'écriture JSON des assets vit dans le runtime
- Gravité : question (`AGENTS.md` §9.9)
- Fichier : `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs:11-37`
- Symbole : `CutsceneAssetJsonSerializer.Save`
- Preuve : `public static void Save(CutsceneAsset asset, JObject node)` ; ses appelants (`rg "CutsceneAssetJsonSerializer.Save"` hors tests) sont tous dans `CasaEngine.EditorServices` et `CasaEngine.Editor`.
- Faits : §9.9 met la sauvegarde des assets dans l'éditeur et l'outillage. Le code d'écriture est dans le runtime, mais seul l'éditeur l'appelle.
- Hypothèses : c'est peut-être un motif général du dépôt. Non vérifié pour les autres assets.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. `rg -il "psx|playstation|decompil|alundra"` sur `CasaEngine/Framework/Cutscenes`, `CasaEngine.EditorServices/Cutscenes`, les fichiers `Cutscene*` de `CasaEngine.Editor`, la spec `cutscene-actions` et les documents du système ne trouve que la ligne 337 du document `cutscene_commandes_sequentielles_async_coroutine.md` dans `docs/engine/`. Celle-ci parle de `SpriteData.PsxSemiTransparency`, qui relève des sprites, et non des cinématiques. Les en-têtes d'ADR-0088 et d'ADR-0304 ne nomment ni la PSX ni la décompilation.

Comment avance chaque action (constat, règle du dépôt : tout avance avec le temps écoulé) :
- Temps écoulé : `Wait` et `At` (`WaitForSeconds`, delta mis à l'échelle, `CutsceneActionCoroutineFactory.cs:957-958`) ; `FadeMusic` (`context.DeltaTime`, ligne 1957) ; `FadeScreen` (ligne 2007) ; le délai de `NavigateTo` (ligne 2065) ; `MoveSprite` et `TintSprite` dans l'update de l'entité (`StaticSpriteComponent.cs:284-331`) ; `PlayClip` dans l'update du maillage ; `FaceEntity`, `MoveRelative`, `MoveBy` et `RestoreTransform` sur `PlayElapsedSeconds` (lignes 964-967), qui cumule le delta (`CutsceneDirector.cs:621`).
- En updates : `WaitFrames` et `FadeScreenFrames` (`WaitForFrames`, lignes 154-198).
- En pas d'horloge manuelle : sous un directeur d'ADR-0304, `Wait`, `At` et les gestes se comptent en pas (`WaitFor`, `GestureProgress`, `StepsFor`), et `PlayClip` est posé pas à pas (`ClipDrive`, lignes 887-951).
- Par frame comme ordonnancement, sans durée : l'attente de fin de `PlayVideoSprite`, de `PlayCameraTrack` et de `PlayClip` (`yield return null`), le suivi de `PlaySound` avec `follow` (ligne 1064), la surveillance d'`ExitOnInput` (`CutsceneInputWatch.cs:59-74`).
- Instantanées : `PlaySound`, `PlayMusic`, `StopMusic`, `OpenScreen`, `ChangeWorld`, `ShowSprite`, `HideSprite`, `StartVideoSprite`, `StartCameraTrack`, `Event`, `Sequence` et `Parallel` (qui durent comme leurs enfants), `Repeat` (comme ses tours).

### 2.2 Hypothèses, à confirmer par l'auteur

### H1 — `WaitFrames` et `FadeScreenFrames`, comptés en updates
- Fichiers : `CasaEngine/Framework/Cutscenes/WaitFramesCutsceneActionData.cs:3-19`, `FadeScreenFramesCutsceneActionData.cs:7-13`, `CutsceneActionCoroutineFactory.cs:154-198`, `CutsceneActionTypes.cs:16-17`
- Symboles : `WaitFramesCutsceneActionData`, `FadeScreenFramesCutsceneActionData`, `WaitForFrames`, `ScreenEffectService.StartFadeFrames`
- Preuve : « Waits a number of game updates (frames) instead of seconds: the elapsed time and the time scale are ignored » ; `yield return new WaitForFrames(waitFramesAction.Frames.Value);` ; ADR-0088 (Decision) : « A frame is one game update … Frame-counted actions ignore elapsed time and `TimeScale` ».
- Déjà consigné : S07, `retrodoc-review-scripting-and-coroutines.md`, entrée H1 (`WaitForFrames` et les attentes de cinématique comptées en updates). Cette entrée ne fait que la rattacher à S22, sans la réécrire.
- Pourquoi c'est une hypothèse : aucune source lue ne nomme la PSX ni la décompilation. C'est un écart décidé (ADR-0088) à la règle « tout avance avec le temps écoulé ».
- Systèmes qui en dépendent : S22, S07 (coroutines), les effets d'écran.
- Piste : demander à l'auteur si ces actions servent un portage PSX.

### H2 — L'horloge manuelle du directeur et le compteur `PlayElapsedFrames`
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs:41-115, 175-178, 606-623` ; `CutsceneActionCoroutineFactory.cs:454-477, 702, 744-749, 849-958, 964-967`
- Symboles : `CutsceneDirector.Step`, `StepsPerSecond`, `StepsFor`, `PlayElapsedFrames`, `AdvancePlayClock`, `ClipDrive`, `PoseClipOnSteps`
- Preuve : `PlayElapsedFrames++;` puis `PlayElapsedSeconds = (double)PlayElapsedFrames / StepsPerSecond;` sous horloge manuelle (lignes 613-617) ; `StepsFor` : `Math.Ceiling(seconds * StepsPerSecond - 0.001)` ; ADR-0304 (Context) : « One example is a game whose logic counts frames, draws its random numbers every frame and must replay a session identically ».
- Ce que la feature reproduit : un temps de cinématique fait de pas entiers à cadence fixe, comme un jeu dont la logique compte les frames. Sous le directeur du monde, `PlayElapsedFrames` ne fait que compter les updates. Il est exposé dans les notifications et dans l'aperçu (« frames »).
- Pourquoi c'est une hypothèse : ADR-0304 cite Unity (`PlayableDirector` en mode manuel), pas la PSX ni la décompilation. La démo `CutsceneManualClockDemo` tourne à 15 pas par seconde (fiche), cadence non rattachée à une source.
- Systèmes qui en dépendent : S22, S07 (le `CoroutineManager` propre au directeur), S12 (animation squelettique, `SkinnedMeshComponent.DriveAnimation`).
- Piste : demander à l'auteur si « a game whose logic counts frames » est un jeu PSX porté.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Le parcours des enfants d'un conteneur est écrit plusieurs fois
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs:440-447, 494-501` ; `CasaEngine.EditorServices/Cutscenes/CutsceneLoadFidelity.cs:63-71`
- Symboles : `CutsceneDirector.ReportMissingParameters`, `CutsceneDirector.ReportWorldTimeActions`, `CutsceneLoadFidelity.GetChildren`
- Preuve : trois fois le même `switch` : `SequenceCutsceneActionData sequence => sequence.Actions, ParallelCutsceneActionData parallel => parallel.Actions, RepeatCutsceneActionData repeat => repeat.Actions, AtCutsceneActionData at => at.Actions, _ => null`.
- Ce qu'ils font en commun : rendre la liste des enfants d'une action conteneur.
- Qui appelle : `PlayCore` appelle les deux méthodes du directeur (lignes 269-273). `CutsceneSaveGuard.TryFindTreeProblem` (ligne 83) et `CutsceneLoadFidelity` appellent `GetChildren`.
- Systèmes qui en dépendent : S22 (runtime et éditeur).
- Piste : un seul `GetChildren` dans le runtime, visible de l'éditeur, servirait aux trois. Un cinquième conteneur oublié dans une copie échapperait à la validation de jeu.

### X2 — Le test « catalogué comme tel type » existe deux fois
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:24-25, 1790-1799` ; `CasaEngine/Framework/Application/GameManager.cs:21-26, 548-549`
- Symboles : `CutsceneActionCoroutineFactory.ShowSprite` (avec `SpriteAssetType`), `GameManager.IsCataloguedAs`
- Preuve : `string.Equals(spriteInfo.AssetType, SpriteAssetType, StringComparison.OrdinalIgnoreCase)` ; `assetInfo != null && string.Equals(assetInfo.AssetType, assetType, StringComparison.OrdinalIgnoreCase)`.
- Ce qu'ils font en commun : comparer le type d'une entrée du catalogue à une constante, sans tenir compte de la casse.
- Qui appelle : `ShowSprite` (factory) ; `FindCutsceneAsset`, `FindButtonsMappingAsset` et les autres `Find*` de `GameManager`, appelés notamment par `ResolveExitOnInput` (lignes 1844, 1875).
- Systèmes qui en dépendent : S22, S10 (assets).
- Piste : un `IsCataloguedAs` partagé, avec la constante `"sprite"` à côté des autres.

### X3 — Les quatre gestes (`FaceEntity`, `MoveRelative`, `MoveBy`, `RestoreTransform`) répètent la même boucle
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:506-655`
- Symboles : `ExecuteAction`, cas `FaceEntity`, `MoveRelative`, `MoveBy`, `RestoreTransform`
- Preuve : quatre fois `double xStart = owner.PlayElapsedSeconds; long xStartStep = owner.PlayElapsedFrames; int xSteps = owner.IsManualClock ? owner.StepsFor(action.Seconds) : 0; while (action.Seconds > 0f) { yield return null; float progress = GestureProgress(...); if (progress >= 1f) break; ... }` puis l'affectation de la valeur exacte.
- Ce qu'ils font en commun : une interpolation sur l'horloge de lecture, puis la valeur finale exacte (ADR-0303 D4).
- Qui appelle : `ExecuteAction` seulement.
- Systèmes qui en dépendent : S22.
- Piste : une coroutine commune paramétrée par une fonction d'application. Elle serait à écrire sans closure par frame (§9.3).

### X4 — `MoveToCutsceneActionData` et `NavigateToCutsceneActionData`, et leur lecture, sont identiques
- Fichiers : `CasaEngine/Framework/Cutscenes/MoveToCutsceneActionData.cs:5-16`, `NavigateToCutsceneActionData.cs:5-16` ; `Serialization/CutsceneAssetJsonSerializer.cs:103-115, 525-538` ; `CutsceneValidator.cs:43-77`
- Symboles : `MoveToCutsceneActionData`, `NavigateToCutsceneActionData`
- Preuve : les mêmes quatre propriétés (`EntityName`, `Destination`, `StoppingDistance = 0.1f`, `TimeoutSeconds`). Les blocs de lecture, d'écriture et de validation sont copiés à l'identique, au nom près.
- Ce qu'ils font en commun : les données d'un déplacement vers un point. Seul le moteur diffère : système de mouvement des personnages pour l'un, agent de navigation pour l'autre (`CutsceneActionCoroutineFactory.cs:51-95`).
- Qui appelle : `ExecuteAction`, `TryStartMoveTo`, `TryStartNavigateTo`.
- Systèmes qui en dépendent : S22, S06 (mouvement des personnages), S25 (navigation).
- Piste : garder deux types (deux noms d'action), avec une lecture et une validation communes.

### 3.2 Candidats

### C1 — `WaitCutsceneActionData` et `WaitFramesCutsceneActionData` (doublon candidat de la fiche)
- Fichiers : `CasaEngine/Framework/Cutscenes/WaitCutsceneActionData.cs:3-8`, `WaitFramesCutsceneActionData.cs:3-19`
- Symboles : `WaitCutsceneActionData`, `WaitFramesCutsceneActionData`
- Preuve : `public float Seconds { get; set; }` contre `public int? Frames { get; set; }` avec `FormatErrors` ; exécution par `WaitFor` (`WaitForSeconds` ou pas) contre `new WaitForFrames(...)` (factory lignes 43-49, 154-160).
- Ce qu'ils font en commun : une attente bloquante.
- Qui appelle : `ExecuteAction`.
- Systèmes qui en dépendent : S22, S07.
- Piste : écarté comme doublon de code, l'unité diffère par décision (ADR-0088). C'est un doublon de feature voulu, rattaché à H1.

### C2 — `FadeScreenCutsceneActionData` et `FadeScreenFramesCutsceneActionData` (doublon candidat de la fiche)
- Fichiers : `CasaEngine/Framework/Cutscenes/FadeScreenCutsceneActionData.cs:5-29`, `FadeScreenFramesCutsceneActionData.cs:7-49`
- Symboles : `FadeScreenCutsceneActionData`, `FadeScreenFramesCutsceneActionData`
- Preuve : le second « sets the layer and starts the ramp from an explicit colour, so its result does not depend on what a previous fade left behind » (lignes 10-11) ; il porte l'alpha, la couche et le balayage, que le premier n'a pas.
- Ce qu'ils font en commun : un fondu bloquant de l'overlay d'écran.
- Qui appelle : `ExecuteAction` (lignes 145-198) ; `ScreenEffectService.StartFade` et `StartFadeFrames`.
- Systèmes qui en dépendent : S22, les effets d'écran.
- Piste : laissé ouvert. Les deux ne sont pas équivalents : `FadeScreen` est un sous-ensemble en secondes, sans couche ni alpha, et lit `blend_mode` autrement (D1).

## 4. Réponses aux points de la fiche S22

1. Périmètre, « 47 sous-classes `*CutsceneActionData` et 34 constantes » : écarté. `rg -l ": CutsceneActionData\b"` trouve 34 fichiers, soit la base abstraite, 32 types et `UnknownCutsceneActionData`. `CutsceneActionTypes.cs:5-37` déclare 32 constantes, ce que dit la spec.
2. Type d'entrée `CutsceneDirector` (deux horloges, `PlayElapsedFrames`) : confirmé et lu en entier. Voir H2.
3. Type d'entrée `CutsceneActionCoroutineFactory` (lue par grep) : lue en entier. Le temps de chaque action est dans la partie 2.1.
4. Contrôle de `asset_type` avant le chargement d'un sprite (`CutsceneActionCoroutineFactory.cs:1796`, pas d'acquisition d'asset à cet endroit) : si l'entrée du catalogue n'est pas `"sprite"`, `ShowSprite` rend « sprite '…' is not a sprite asset (it is catalogued as '…') » (ligne 1798) avant toute modification. `ExecuteAction` appelle alors `FailPlay` : erreur `Cutscene action failed: …` au journal, état `Failed`, et `Ended(Failed)` levé quand la lecture est déroulée (`CutsceneDirector.cs:346-357`). Un nom absent du catalogue suit le même chemin (ligne 1793). Une exception au chargement est rendue comme échec avec son message (lignes 1801-1809), et l'ancien sprite reste. Ces contrôles ont lieu à l'exécution de l'action, pas à la validation. Aucun défaut S07 ne s'applique ici. La seule acquisition d'asset de la fabrique est `WithSoundAsset` (D8).
5. Type d'entrée `CutsceneAsset` (non lu) : lu. Il porte `Version`, `RootAction`, `Roles` et `RolesFormatError`. `Load` délègue au sérialiseur, `Validate` au validateur.
6. `CutsceneValidator` : lu en entier. Les exigences de la spec sont tenues (point 15), sauf ce qui dépend du chargeur (D1, D2).
7. `CutsceneAssetJsonSerializer` (non lu) : lu. Ce qui est sérialisé : `id`, `name`, `type`, `version`, `schema_version`, `roles` si non vide, `root_action` si présent, et pour chaque action `type` plus ses champs (lignes 90-503). Validation au chargement : la version est refusée hors de 1..1 (lève). Les champs ajoutés depuis ADR-0088 sont conservés comme erreurs de format par clé. Les premiers champs lèvent ou retombent sur un défaut (D1, D2). Un type d'action inconnu donne un `UnknownCutsceneActionData` qui garde le nom (une chaîne vide si `type` manque). Le validateur le refuse (`Unknown cutscene action type: X.`), la lecture passe donc en `Invalid`, et le `default` de la fabrique (ligne 789) n'est pas atteint. La réécriture le réduit à son `type` (D10), et l'éditeur refuse de sauvegarder.
8. `CutsceneInputWatch` : confirmé. Il a son propre `InputMappingManager` (ligne 16), un premier update qui ne fait qu'enregistrer, et ne déclenche que sur un appui de la frame.
9. `CutsceneRoles` et `_roleBindings` : lus. Les liaisons sont copiées en ordinal à chaque `Play`, effacées avant `Ended`, et les poses de rôle sont enregistrées une fois par lecture valide.
10. `CutscenePreviewSettings` (écrit `cutscene-preview.editor.json`) : confirmé (lignes 14, 144). Il sert à l'éditeur seul et n'est jamais lu par le runtime. Voir D13.
11. `CutsceneBindingComponent` : lu. Voir D11.
12. Outil d'éditeur, ce qui s'écrit dans l'asset : uniquement l'arbre d'actions et les rôles de `CutsceneAsset`, par `EditorAssetWriterService.SaveAsset` (`CutsceneAssetInspectorPanel.cs:1256`), après `CutsceneSaveGuard` qui refuse un type inconnu, une erreur de format, une perte de chargement ou un fichier qui se relirait mal (`CutsceneSaveGuard.cs:7-37`). Les liaisons vont dans le monde de démo, les réglages d'aperçu dans `.casaeditor/`. Annulation : chaque champ est un `SetCutsceneActionPropertyCommand`, qui garde l'ancienne valeur typée, l'erreur de format et la perte de chargement et les restaure (`SetCutsceneActionPropertyCommand.cs:53-75`). Les listes sont lues et écrites en copie (`CutsceneActionProperty.cs:80`). L'historique est vidé quand un autre document est chargé (`CutsceneAssetInspectorPanel.cs:1192-1197`). Les autres commandes (`Insert`, `Remove`, `Move`, `Wrap`, `Ungroup`, `SetCutsceneRoles`) n'ont pas été lues. Erreurs avalées : aucune dans ce qui a été lu. Les `catch` de `CutsceneAssetInspectorPanel.cs` (lignes 1258, 1803, 1818, 1847, 2152, 2443) et de `CutscenePreviewSession.cs:691` journalisent tous l'exception. Formatages et allocations par frame : voir D12, le reste du chemin lu est propre. Raccourcis et libellés de la fiche : non revérifiés.
13. Menu d'action, `menu.AddButton("Add", _ => { })`, « Add here », « Wrap in » à gestionnaire vide : écarté comme fonctionnalité partielle. Ce sont des entrées porteuses de sous-menu : `addButton.Submenu = CreateCatalogueMenu(...)` (`CutsceneActionMenu.cs:117-118, 139-140`), `wrapButton.Submenu = wrapMenu` (ligne 178), et les boutons de catégorie font de même (lignes 158-160).
14. `UnknownCutsceneActionData.cs:3` (comportement non lu) : lu, voir le point 7 et D10.
15. Exigences de la spec `cutscene-actions`, une par une (code tenu sauf mention) :
    - « Jeu d'actions reconnues » : tenue (32 constantes, 32 branches de `LoadAction`, lignes 519-583).
    - « Aucune action n'anime l'échelle ni la rotation d'un sprite » : tenue (`ShowSprite`, `HideSprite`, `MoveSprite`, `TintSprite` seulement ; les gestes visent la racine de l'entité).
    - « Format du fichier cutscene » : tenue pour les champs écrits, le refus des versions et la version absente (lignes 16-55, 87-88). Le message est faux pour une version nulle ou négative (D3).
    - « Composition Sequence et Parallel » : tenue (lignes 1067-1081). Voir D4.
    - « Action Repeat » : tenue (`ReadInteger`, `ValidateRequired`, `count is < 0`, boucle `endless || lap < repeatCount`).
    - « Boucle sans fin d'actions instantanées » : tenue (factory lignes 699-755, avec la correction pour l'horloge manuelle).
    - « Action At » : tenue (lignes 669-688). Les branches d'un `Parallel` démarrent toutes dans la même boucle (lignes 767-775).
    - « Attentes en secondes et en images » : tenue (`frames` décimal donne « frames must be an integer », lignes 871-885).
    - « Actions de sprite » : tenue (factory lignes 266-289, 392-414, 1781-1830 ; avance par `elapsedTime` dans `StaticSpriteComponent.cs:322-331`).
    - « Valeurs JSON communes » : **non tenue**, défaut majeur D1 (énumération `blend_mode` de `FadeScreen`) et D2 (vecteur `destination` de `MoveTo` et `NavigateTo`, et les autres champs des premières actions).
    - « Actions d'écran et de monde » : tenue (validateur lignes 159-178).
    - « Actions audio » : tenue (validateur lignes 79-145 ; `FadeMusic` bloquant, factory lignes 133-143).
    - « Déplacements d'entité » : tenue pour les défauts, les bornes et le caractère linéaire. La lecture de `destination` est couverte par D2.
    - « Action PlayClip » : tenue (validateur lignes 298-325, `ReadPlayClipWait` lignes 765-785).
    - « Rôles » : tenue (`ValidateRoles`, `ValidateRoleReference`, `RestoreTransform` lignes 376-399).
    - « Actions d'événement, d'entrée, de vidéo et de caméra » : tenue.
    - « Type d'action inconnu » : tenue (ligne 582 ; validateur ligne 402).
    - « Validation de l'asset » : tenue (validateur lignes 13-17, chemins `root_action.actions[i]`).
16. Séparation runtime et éditeur (§9.9) : aucun type de l'éditeur dans `CasaEngine/Framework/Cutscenes` (`rg "Editor"` : aucun résultat). Le runtime expose à l'éditeur `ICutsceneEffectHost`, les notifications d'action et le snapshot de debug, qui ne dépendent d'aucun type de l'éditeur. Points ouverts : D11 et D14.
17. Mentions PSX établies : rien, confirmé (partie 2.1).
18. Soupçon `PlayElapsedFrames` (`CutsceneDirector.cs:178, 613-617`) : confirmé comme hypothèse, H2.
19. Soupçon `WaitFrames`, `FadeScreenFrames` (`CutsceneActionTypes.cs:16-17`, factory ligne 157, `WaitFramesCutsceneActionData.cs:7`, `FadeScreenFramesCutsceneActionData.cs:13`) : confirmé comme hypothèse, H1, déjà consigné par S07 H1.
20. Doublon candidat `WaitCutsceneActionData` et `WaitFramesCutsceneActionData` : C1, écarté comme doublon de code.
21. Doublon candidat `FadeScreenCutsceneActionData` et `FadeScreenFramesCutsceneActionData` : C2, laissé ouvert.
22. Doublon candidat `CutsceneDetailsPanel` et `CutsceneAssetInspectorPanel` : écarté. Le premier est la vue Inspector de la sélection, qui « never edits the asset itself: every write goes through `CutsceneAssetInspectorPanel.SetProperty` » (`CutsceneDetailsPanel.cs:23-29`). Le second est le document qui possède la session et l'historique (`CutsceneAssetInspectorPanel.cs:31-36`).
23. Doublon candidat `CutsceneTimelineControl` et `CutsceneTimelinePanel` : écarté. Le premier hérite du contrôle générique et ne traite que les touches (`CutsceneTimelineControl.cs:29-35`). Le second construit la projection et héberge le contrôle (`CutsceneTimelinePanel.cs:22-34, 103-104`).
24. Undo/redo « non vérifié dans le détail » : en partie vérifié, voir le point 12.
25. Limites de lecture de la fiche (`Step`, implémentation de chaque action) : levées pour le runtime. `Controls/Timeline/` n'est toujours pas lu.

## 5. Rattachements (P21)

- `CasaEngine.EditorServices/Cutscenes/` compte 43 fichiers (7 403 lignes : commandes d'édition, projection de la ligne de temps, aperçu, garde de sauvegarde, fidélité de chargement), alors que la fiche n'en cite qu'un (`CutscenePreviewSettings.cs`). Preuve : `ls CasaEngine.EditorServices/Cutscenes/*.cs | wc -l` donne 43, et `CutsceneSaveGuard.cs:1-12` et `CutsceneEditSession.cs:6-10` servent l'éditeur de cinématiques. Le dossier entier relève de S22 (outil d'éditeur).
- `CasaEngine/Framework/Assets/Loaders/CutsceneAssetLoader.cs` (26 lignes) charge les `.cutscene` (lignes 9-10) et irait avec S22, ou reste dans S10 (assets) selon le découpage des chargeurs. À trancher par le coordinateur.
- `CasaEngine.Editor/Controls/Timeline/` (contrôle générique, 5 030 lignes) n'est utilisé ici que par la ligne de temps des cinématiques (`CutsceneTimelineControl : TimelineControl`). Ses autres appelants n'ont pas été cherchés, donc rien à conclure.

## 6. Limites de lecture

- Éditeur lu en partie (voir « Périmètre lu ») : 39 fichiers de `CasaEngine.EditorServices/Cutscenes/`, les panneaux d'outliner, `Controls/Timeline/` et la majeure partie de `CutsceneAssetInspectorPanel.cs` et `CutsceneTimelinePanel.cs` ne sont pas lus. Les commandes d'insertion, suppression, déplacement, enveloppe et dégroupage ne sont pas vérifiées pour l'annulation.
- Le comportement exact de Newtonsoft (`Value<T>` sur une valeur mal formée, `Enum.TryParse` sur une chaîne numérique) n'a pas été vérifié par exécution (D1, D2).
- Le chargeur de `ButtonsMapping` n'a pas été lu (D9).
- `CameraTrackComponent`, `VideoSpriteComponent`, `CharacterMotion` et `ScreenEffectService.Update` ne sont lus que par recherche ou pas du tout : leur avance dans le temps est rapportée d'après les commentaires des actions et d'ADR-0088.
- Les tests (`CasaEngine.Tests/Cutscenes/`, `CasaEngine.Tests/EditorServices/Cutscenes/`) n'ont pas été ouverts.
- Aucun build, test ni lancement (contrat de lecture seule).

## 7. Décompte

- D : 14 (bloquants 0, majeurs 2, mineurs 7, questions 5)
- P : 0
- H : 2
- X : 4
- C : 2
- Défaut ajouté le 2026-12-23, partie 8 (D15) : 1 (1 mineur)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.42), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `eddd3b224`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D15 — `project.save` répond `saved: true` quand la sauvegarde d'une cutscene est refusée
- Gravité : mineur (la réponse de la commande est fausse ; le refus est journalisé et l'onglet garde ` *`, sans perte de données)
- Fichier : `CasaEngine.Editor/GameEditor.Remote.cs:242-253` ; `CasaEngine.Editor/Remote/EditorRemoteEditCommands.cs:99-117`
- Symbole : `SaveProject` (hôte distant), commande `project.save`
- Preuve : la description dit « Saves the project and the current world. Fails if anything could not be written. » (ligne 100). `SaveProject` fait `_editor.SaveCurrentProject(); if (_editor._editorDirtyState.IsDirty(EditorRemoteEditCommands.WorldContext)) { … return false; } … return true;`. `SaveCurrentProject` ignore le retour de `TrySaveCutsceneDocument` (`GameEditor.cs:3006, 3016, 6755-6761`), qui rend `false` sur un refus de `CutsceneSaveGuard` (`GameEditor.cs:6932-6935`).
- Faits : quand `CutsceneSaveGuard` refuse la sauvegarde, le monde reste propre et la commande répond `saved: true`. Le rédacteur l'a rejoué avec une action de type inconnu `Pause` : le journal porte « Cannot save … », le fichier n'est pas écrit, la réponse est `"saved": true`.
- Hypothèses : les autres `TrySave*Document` appelés par `SaveCurrentProject` (matériau, son, particule…) ont la même conséquence ; non rejoué.
