# Revue du système S16 — Animation 2D

- Date : 2026-12-23
- Commit lu : `a093ccfcd`
- Objet : audit de revue du système S16, Animation 2D, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.29). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S16 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Commit lu : `cc50101d0` (HEAD).

**Lu en entier :**
- `CasaEngine/Framework/Assets/Animations/` (partie 2D) : `Animation2d.cs` (19 lignes), `Animation2dBoundsCalculator.cs` (71), `Animation2dCollisionKeyframeData.cs` (40), `Animation2dCompositionAdapter.cs` (145), `Animation2dCompositionData.cs` (34), `Animation2dCompositionRuntimeState.cs` (103), `Animation2dCompositionSampler.cs` (398), `Animation2dData.cs` (377), `Animation2dEventNames.cs` (7), `Animation2dPartData.cs` (43), `Animation2dPartRuntimeState.cs` (55), `Animation2dSpriteReferenceCollector.cs` (45), `Animation2dTrackData.cs` (212), `AnimationType.cs` (7), `AnimationData.cs` (15).
- `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs` (1025).
- `CasaEngine.Editor/Controls/` : `Animation2dTimelineControl.cs` (406), `Animation2dTimelinePanel.cs` (64), `Animation2dInspectorView.cs` (64), `Animation2dTimelineEditPolicy.cs` (56), `Animation2dTimelinePlaybackController.cs` (49).
- `openspec/specs/animation2d/spec.md` (214), fiche S16 de `docs/audits/retrodoc-audit-systems.md` (lignes 530-563).

**Lu en partie :**
- `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs` (4164 lignes) : 396-611, 636-671, 1085-1174, 1183-1185, 1217-1233, 1268-1335, 1420-1439, 3188-3200, 3256-3455 ; recherches `rg` sur tout le fichier (`collision`, `ExecuteHistoryMutation`, `LaneId`, `AnimationType.`, `Sort`, `catch`, `Logs.`).
- `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:194-400` (`SaveAnimation2dData` et ses aides) ; `EditorEntityJsonSerializer.cs:448-463` (`SaveAnimatedSpriteComponent`).
- `CasaEngine.Editor/GameEditor.cs:2023-2033, 2785-2790, 5406, 6344-6384` ; `CasaEngine.Editor/History/EditorHistoryService.cs:114-132` ; `CasaEngine.EditorServices/History/EditorHistoryStack.cs:68`.
- `CasaEngine/Framework/Assets/AssetContentManager.cs:67-101, 215-243` ; `CasaEngine/Core/Serialization/JsonHelper.cs:17-27, 124-133, 187-190` ; `SceneComponent.cs:518-524` ; `CasaEngine.Editor/Controls/Cutscenes/CutsceneTimelineEditPolicy.cs:16-39`.
- Tests (preuve d'usage) : `Animation2dCompositionSamplerLoopWrapTests.cs:140-170`, `Animation2dAuthoringDataTests.cs:735-760`, `Animation2dCornerTrackTests.cs:20-24`.
- `docs/decisions/0046-a-logical-tick-clock-for-2d-animation-ends.md` (en-tête, contexte, décision), `docs/decisions/0069-anim2d-corner-track-draws-a-part-as-a-free-psx-quad.md` (en-tête à décision), `docs/engine/animation2d-composed-format-v1.md:54, 104-110, 185-215`.
- Audits cités : `retrodoc-review-sprites.md` (en-tête, D26, D27, « Vu en passant »), `retrodoc-review-physics-and-collision.md` (liste des D, D9, lignes 33-37 et 80), `retrodoc-review-assets.md` (liste des D).

## 1. Défauts de code

### D1 — Toute modification faite dans l'éditeur Animation2D efface les keyframes de collision de l'animation
- Gravité : bloquant (perte de données à la sauvegarde suivante)
- Fichier : `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:3284-3290, 3315-3320, 3368-3419` ; `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:239-248`
- Symbole : `Animation2dAssetInspectorPanel.ExecuteHistoryMutation`, `ApplyHistorySnapshot`, `SerializeAnimationData`
- Preuve :
  - `SerializeAnimationData` écrit `id`, `name`, `animation_type`, `event_track_name`, `parts`, `tracks`, `events`, puis `return node;` (3418). Aucune clé `collision_keyframes`. `rg -i "collision"` sur tout le fichier du panneau ne renvoie rien.
  - `ExecuteHistoryMutation` : `ApplyHistorySnapshot(before);` (3284), puis `EditorHistoryService.Current.Execute(..., () => ApplyHistorySnapshot(after), ...)` (3285-3290) ; la pile exécute la commande (`EditorHistoryStack.cs:68` : `command.Execute();`).
  - `ApplyHistorySnapshot` : `animationData.Load((JObject)snapshot.Document.DeepClone()); ... _animationData = animationData;` (3316-3320).
  - La sauvegarde n'écrit `collision_keyframes` que `if (animation2dData.CollisionKeyframes.Count > 0)` (`EditorAssetJsonSerializer.cs:239`).
- Faits :
  - Après la première mutation passée par l'historique (ajout de piste, de keyframe, renommage, type d'animation… : lignes 671, 831, 859-990, 1931-2048), `_animationData` est rechargé depuis un document sans keyframes de collision. Sa liste `CollisionKeyframes` est vide.
  - La sauvegarde suivante écrit le fichier sans `collision_keyframes`. Les volumes de collision animés de l'asset sont perdus.
  - Le snapshot garde la piste de coins (3454), comme ADR-0069 le demande ; il n'a pas suivi l'ajout des keyframes de collision.
- Hypothèses : les `.anim2d` de RPGDemo qui portent des `collision_keyframes` (hitbox migrées) perdent leurs volumes dès qu'un auteur les modifie puis les sauvegarde dans l'éditeur. Non vérifié par un lancement.

### D2 — Un clip `Once` dont le temps tombe exactement sur sa durée n'est pas déclaré terminé
- Gravité : majeur (contraire à la spec `animation2d`, exigence « Lecture Once et Loop »)
- Fichier : `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs:76-81, 53-55`
- Symbole : `Animation2dCompositionSampler.Update`, `Seek`
- Preuve :
  - `Update` : `if (CurrentTime > _composition.DurationSeconds) { CurrentTime = ...; IsFinished = true; }` (77-81).
  - `Seek` : `&& actualTimeSeconds >= _composition.DurationSeconds;` (55).
  - Spec : « pour un clip non `Loop`, il SHALL borner le temps à la durée et se déclarer terminé à ce moment » ; scénario « WHEN le temps d'un clip `Once` atteint sa durée THEN le clip est terminé ».
- Faits :
  - Un pas qui amène le temps exactement à la durée laisse `IsFinished` à `false`. La fin n'arrive qu'à la mise à jour suivante, avec un pas positif.
  - `Seek` et l'aperçu de l'éditeur (`Animation2dAssetInspectorPanel.cs:1129` : `>=`) utilisent un test large : trois règles de fin pour un même clip (voir X1).
  - ADR-0046 (Contexte) cite ce test strict comme l'état existant ; sa décision D3 ne corrige que la boucle.
- Hypothèses : la spec peut viser le dépassement plutôt que l'égalité ; à trancher par l'auteur. Le test `CompositionSampler_OnceClampsAtEnd` (`Animation2dAuthoringDataTests.cs:739-758`) ne couvre que le dépassement (`Update(1f)` pour une durée de 0,3 s).

### D3 — `Draw` journalise une erreur à chaque frame pour toute partie visible sans sprite résolu
- Gravité : majeur (AGENTS.md §9.10 : ne pas logguer à chaque frame dans les chemins runtime ; §9.3 : interpolation de chaîne dans `Draw`)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:538-542`
- Symbole : `AnimatedSpriteComponent.DrawComposedAnimation`
- Preuve : `if (!_spriteById.TryGetValue(part.SpriteId, out var sprite)) { Logs.WriteError($"AnimatedSpriteComponent : the sprite of the composed part '{part.PartId}' doesn't exist '{part.SpriteId}'"); continue; }`.
- Faits :
  - Le message est formaté et écrit pour chaque partie fautive, à chaque `Draw`.
  - Une partie sans sprite (`SpriteId == Guid.Empty`, cas permis par la spec, scénario « Partie minimale ») n'est jamais dans `_spriteById` : `Animation2dSpriteReferenceCollector.AddUnique` ignore `Guid.Empty` (`Animation2dSpriteReferenceCollector.cs:247-250`). Elle produit donc ce message à chaque frame tant qu'elle est visible.
  - Un sprite dont `Acquire` a échoué (`ResolveSprite`, 668-672) donne le même flot.
  - `UpdateCurrentSprite` (696) et le calcul de bornes ignorent ces parties sans rien journaliser.
- Hypothèses : aucune.

### D4 — L'ouverture et le rechargement d'un `.anim2d` dans l'éditeur avalent l'exception sans la journaliser
- Gravité : majeur (AGENTS.md §9.10 : « ne jamais avaler une exception en silence » ; signaler les erreurs d'assets avec du contexte)
- Fichier : `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:586-610` ; `CasaEngine.Editor/GameEditor.cs:6346-6349`
- Symbole : `Animation2dAssetInspectorPanel.TryLoadAsset`, `GameEditor.TryOpenAnimation2dAsset`, `Animation2dAssetInspectorPanel.ReloadFromDisk`
- Preuve :
  - `catch { return false; }` (607-610), sans paramètre de message.
  - `if (!Animation2dAssetInspectorPanel.TryLoadAsset(fullPath, out var animationData)) { return false; }` (6346-6349).
  - `ReloadFromDisk` : `SetStatus($"Unable to reload {_loadedRelativePath}.");` (405-409), sans la cause.
- Faits :
  - Un JSON invalide, un GUID mal formé ou un nom d'énumération inconnu (`Enum.Parse`, `JsonHelper.cs:189`) rend l'ouverture muette : aucune trace de l'exception.
  - Les routes voisines rendent et journalisent la cause : `TextureAssetDocumentPanel.TryLoadAsset(..., out string loadError)` puis `Logs.WriteWarning(loadError)` (`GameEditor.cs:5794-5796`), de même lignes 5908-5910 et 6079-6081.
- Hypothèses : aucune.

### D5 — Une erreur de donnée des keyframes de collision lève depuis `Update`
- Gravité : majeur (AGENTS.md §9.10 : ne pas lever d'exception dans les chemins runtime par frame, valider avant d'exécuter ; règle C# : une erreur de donnée se signale sans lever)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:241, 740-741, 814, 823, 858-866`
- Symbole : `AnimatedSpriteComponent.BuildFixtureGroups`, `CreateCollisionBodies`, `UpdateCollisionTimeline`
- Preuve :
  - `throw new InvalidOperationException($"Collider fixture {i} of a collision keyframe of '{...Name}' has no shape.");` (860-861).
  - `: collisionProfiles.GetProfileId(fixture.ProfileName);` (866), qui lève sur un nom inconnu (D27 de `retrodoc-review-sprites.md`).
  - Chemin : `Update` → `UpdateCollisionTimeline()` (241) → `GetOrCreateCollisionBodies` (741) → `CreateCollisionBodies` (814) → `BuildFixtureGroups` (823).
- Faits :
  - Les corps d'une keyframe sont construits au premier passage du temps sur elle. Une fixture fautive lève donc au milieu de la lecture, dans `Update`, et non au chargement.
  - Après l'exception, `bodiesByKeyframe[keyframeIndex]` reste `null` (815 non atteint) et `_activeCollisionKeyframeIndex` a déjà la nouvelle valeur (739). Les updates suivants voient un état « inchangé » (730) et ne relancent pas la création. La keyframe reste sans volume, sans autre message.
  - Le cas du profil inconnu est D27 de `retrodoc-review-sprites.md` (non réécrit ici). Cette lecture ajoute un appelant hors S15 : `AnimatedSpriteComponent.BuildFixtureGroups` (866). `retrodoc-review-physics-and-collision.md` (lignes 33-37 et 80) relève le même motif dans `PhysicsBaseComponent`.
- Hypothèses : l'exception remonte jusqu'à la boucle de jeu ; ses appelants n'ont pas été lus.

### D6 — Des keyframes de piste hors ordre donnent une durée fausse et un échantillonnage faux, sans aucun signalement
- Gravité : majeur (AGENTS.md §9.7 : valider les données au chargement et signaler les champs invalides ; spec `animation2d`, exigence « Durée du clip » : « le plus grand `time_seconds` »)
- Fichier : `CasaEngine/Framework/Assets/Animations/Animation2dData.cs:84-90, 319-347` ; `Animation2dCompositionSampler.cs:292-295` (et les cinq autres `TryEvaluate*`)
- Symbole : `Animation2dData.GetDurationSeconds`, `GetLast*KeyframeTime`, `Animation2dCompositionSampler.TryEvaluate*`
- Preuve :
  - `return keyframes.Count == 0 ? 0f : keyframes[^1].TimeSeconds;` (321, 326, 331, 336, 341, 346) : la dernière keyframe de la liste, pas la plus grande.
  - `if (keyframe.TimeSeconds > sampleTime) { break; }` (292-295) : l'échantillonnage s'arrête à la première keyframe future.
  - `Animation2dTrackData.Load` lit les keyframes dans l'ordre du fichier sans trier ni contrôler (64-70, 98-186).
- Faits :
  - Pour des keyframes de piste hors ordre, la durée est le temps de la dernière listée et la valeur échantillonnée n'est pas « la dernière keyframe dont le temps est inférieur ou égal ».
  - La spec (« Ordre des keyframes non imposé ») dit que le moteur suppose l'ordre croissant. Le code y est fidèle ; mais rien ne détecte un fichier qui ne le respecte pas, et l'exigence « Durée du clip » parle du plus grand temps.
  - L'éditeur trie les keyframes qu'il modifie (`Animation2dAssetInspectorPanel.cs:1012-1034`) ; un fichier écrit par un autre outil n'est pas contrôlé.
- Hypothèses : aucune.

### D7 — Une animation introuvable fait échouer `InitializeWithWorld`, alors qu'un sprite introuvable est rattrapé
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:193-198, 663-672`
- Symbole : `AnimatedSpriteComponent.InitializeWithWorld`, `ResolveSprite`
- Preuve :
  - `var animationDataHandle = Owner.World.Game.AssetContentManager.Acquire<Animation2dData>(assetId);` (195), sans `try`.
  - `ResolveSprite` : `catch (InvalidOperationException exception) { Logs.WriteError(...); return null; }` (668-672).
  - `AssetContentManager.LoadNew` lève `InvalidOperationException` pour un id absent du catalogue ou un fichier que le chargeur ne lit pas (`AssetContentManager.cs:226-233`).
- Faits :
  - L'exception part après `DestroyCollisionBodies`, `ReleaseSpriteHandles` et `ReleaseAnimationDataHandles` (180-191). Le composant reste avec les animations enregistrées avant l'id fautif et sans animation courante.
  - Le message ne nomme ni l'entité ni le composant.
- Hypothèses : l'exception fait échouer l'entrée de l'entité dans le monde ; les appelants de `InitializeWithWorld` n'ont pas été lus.

### D8 — `Update` déréférence `World.ExecutionPolicy` sans la tolérance au null des autres lecteurs du même fichier
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:228, 223, 932`
- Symbole : `AnimatedSpriteComponent.Update`
- Preuve :
  - `if (!Owner.World.ExecutionPolicy.UpdateAnimatedSprites)` (228).
  - `owner.World?.ExecutionPolicy?.UpdateAnimatedSprites == true` (223) ; `Owner?.World?.ExecutionPolicy?.RaiseGameplayNotifications != false` (932).
- Faits : même motif que D9 de `retrodoc-review-physics-and-collision.md` (`World.cs:75` : « It is null when the world has neither an override nor a game »).
- Hypothèses : le cas n'arrive que pour un monde sans jeu ni politique imposée (même réserve que D9 de l'audit physique).

### D9 — `SetCurrentAnimation` compare les animations par nom
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:122-134`
- Symbole : `AnimatedSpriteComponent.SetCurrentAnimation(Animation2d, bool)`
- Preuve : `if (CurrentAnimation != null && CurrentAnimation.Animation2dData.Name == anim.Animation2dData.Name) { ... return; }`.
- Faits :
  - Deux animations distinctes de même `Name` ne peuvent pas se remplacer : l'appel garde l'ancienne, sans signal.
  - `anim` null lève une `NullReferenceException` au lieu d'une `ArgumentNullException`.
  - `Animation2d` ne porte aucun état propre : `Initialize` et `Reset` sont vides (`Animation2d.cs:13-19`).
- Hypothèses : aucune.

### D10 — La valeur `PingPong` d'`AnimationType` est acceptée et proposée, mais jouée comme `Once`
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Assets/Animations/AnimationType.cs:6` ; `Animation2dCompositionSampler.cs:53, 62, 155` ; `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:642-651`
- Symbole : `AnimationType.PingPong`, `Animation2dCompositionSampler.Update`
- Preuve :
  - `Once, PingPong, Loop` (`AnimationType.cs:5-7`).
  - Le sampler ne teste que `== AnimationType.Loop` (62, 155) ; tout le reste suit le chemin `Once`.
  - L'éditeur expose `new InspectorProperty<AnimationType>(...)` (644).
  - `rg PingPong` sur les `.cs` : seule la déclaration.
- Faits : un clip `PingPong` se charge (`Enum.TryParse`, `Animation2dData.cs:242`), se sauvegarde (`EditorAssetJsonSerializer.cs:198`) et se termine comme un `Once`, sans message.
- Hypothèses : le champ d'énumération de l'Inspector liste toutes les valeurs, `PingPong` compris (contrôle de l'Inspector non lu).

### D11 — `AnimatedSpriteComponent.Load` plante sur `animations` absent et accumule les ids s'il est appelé deux fois
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:1011-1022`
- Symbole : `AnimatedSpriteComponent.Load`
- Preuve : `foreach (var animationNode in element["animations"]) { _animationAssetIds.Add(animationNode.GetGuid()); }` (1018-1021), sans `Clear` ni test de null ; `Color = element["color"].GetColor();` (1015).
- Faits :
  - Une clé `animations` ou `color` absente lève une `NullReferenceException` sans nom de clé : c'est la cause commune D1 de `retrodoc-review-assets.md`.
  - Un second `Load` sur la même instance ajoute les ids à ceux déjà présents.
- Hypothèses : aucun appelant ne recharge une instance déjà chargée ; non vérifié.

### D12 — `lane_id` est lu mais jamais écrit par la sauvegarde d'asset, alors que le snapshot d'historique l'écrit
- Gravité : mineur
- Fichier : `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:287-296` ; `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:3441` ; `CasaEngine/Framework/Assets/Animations/Animation2dTrackData.cs:57`
- Symbole : `EditorAssetJsonSerializer.SaveAnimation2dTrackData`
- Preuve :
  - la sauvegarde écrit `name`, `target_part_id`, `property`, `interpolation` (289-295), sans `lane_id` ;
  - le snapshot : `["lane_id"] = string.IsNullOrWhiteSpace(track.LaneId) ? track.TargetPartId : track.LaneId,` (3441) ;
  - `docs/engine/animation2d-composed-format-v1.md:110` : « **Unverified:** whether dropping `lane_id` on write is intentional; the code does not say. »
- Faits :
  - Un `lane_id` distinct de `target_part_id`, présent dans un fichier, disparaît à la première sauvegarde par l'éditeur.
  - L'éditeur crée ses pistes avec `LaneId = targetPartId` (2025, 2134, 2354) : la perte ne touche que des fichiers écrits ailleurs.
- Hypothèses : aucune.

### D13 — Une propriété ou une interpolation donnée par un nombre se charge, puis lève à l'enregistrement de l'animation
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Assets/Animations/Animation2dTrackData.cs:60-61` ; `Animation2dCompositionSampler.cs:38, 46, 218-221, 280-281` ; `AnimatedSpriteComponent.cs:513`
- Symbole : `Animation2dTrackData.Load`, `Animation2dCompositionSampler.ApplyTrack`
- Preuve :
  - `Property = node["property"]?.GetEnum<Animation2dTrackProperty>()`, et `GetEnum` vaut `Enum.Parse<T>(element.GetString(), true)` (`JsonHelper.cs:189`) ;
  - `throw new NotSupportedException($"Animation2d interpolation '{track.Interpolation}' is not supported.");` (220) ; `throw new NotSupportedException($"Animation2d track property '{track.Property}' is not supported.");` (281).
- Faits :
  - L'énumération d'interpolation n'a que `Step` (`Animation2dTrackData.cs:19-22`) : les deux `throw` ne sont atteignables que par une valeur numérique hors énumération (« 3 »), que `Enum.Parse` accepte. C'est D15 de `retrodoc-review-assets.md` (non réécrit).
  - Conséquence propre à S16 : le constructeur du sampler appelle `Reset` puis `ApplyTracks(0f)` (38, 46). L'exception part donc de `RegisterCompositionSampler` (513), pendant `InitializeWithWorld` ou `AddAnimation`, et non au chargement de l'asset.
- Hypothèses : aucune.

### D14 — Un événement placé à 0 s n'est jamais déclenché
- Gravité : question (le code suit la spec ; l'intention de l'auteur n'est pas écrite)
- Fichier : `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs:43, 75, 83, 126, 146`
- Symbole : `Animation2dCompositionSampler.DispatchEventRange`
- Preuve : `if (animationEvent.TimeSeconds > startExclusive && animationEvent.TimeSeconds <= endInclusive)` (146) ; le temps part de 0 (`Reset`, 43) et repart de 0 à chaque tour de boucle (`previousTime = 0f;`, 126).
- Faits :
  - Spec, « Événements du clip » : déclenchement quand `début < time_seconds <= fin`. Un événement à 0 s n'entre dans aucun intervalle, ni en `Once` ni en `Loop`.
  - L'éditeur permet d'insérer un élément à 0 s (`Math.Clamp(cursorTimeSeconds, 0f, ...)`, `Animation2dTimelineControl.cs:300`).
- Hypothèses : un auteur qui place un événement à 0 s s'attend à le voir déclenché au départ ; à confirmer.

### D15 — `Seek(Duration)` sur un clip `Loop` échantillonne la clé de fin au lieu de 0
- Gravité : question (la spec semble dire le contraire, un test fixe ce comportement)
- Fichier : `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs:52, 168-176`
- Symbole : `Animation2dCompositionSampler.Seek`, `WrapLoopTime`
- Preuve :
  - `if (restartTimeSeconds <= 0f || timeSeconds <= restartTimeSeconds) { return timeSeconds; }` (170-173).
  - Test `R3_SeekToTheDuration_ThenUpdate_WrapsInsteadOfStayingAboveTheDuration` : `sampler.Seek(0.32f); Assert.Equal(0.32f, sampler.CurrentTime); Assert.False(sampler.RuntimeState.Parts[0].Visible);` (`Animation2dCompositionSamplerLoopWrapTests.cs:151-153`).
  - Spec, « Lecture Once et Loop » : « un temps tombant exactement sur la durée repassant aussitôt à 0 ».
- Faits :
  - Après `Seek(Duration)`, un clip `Loop` montre l'état de sa clé de fin jusqu'au prochain `Update`. `docs/engine/animation2d-composed-format-v1.md:197-199` le documente.
  - L'aperçu de l'éditeur passe par ce `Seek` quand l'auteur déplace la tête de lecture à la fin (`ApplyPreviewTime`, `Animation2dAssetInspectorPanel.cs:3196-3200`).
- Hypothèses : la phrase de la spec ne viserait que `Update` ; à trancher par l'auteur.

### D16 — `AnimatedSpriteComponent.Draw` n'appelle pas `base.Draw`
- Gravité : question (même cas que D26 de `retrodoc-review-sprites.md`)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:438-447` ; `SceneComponent.cs:518-524`
- Symbole : `AnimatedSpriteComponent.Draw`
- Preuve : le corps ne contient que `if (CurrentAnimation != null) { if (...) { DrawComposedAnimation(); } }` (440-446) ; `SceneComponent.Draw` : `for (int i = 0; i < Children.Count; i++) { Children[i].Draw(elapsedTime); }` (520-523).
- Faits : confirme le « Vu en passant » de `retrodoc-review-sprites.md`. Un composant enfant d'un `AnimatedSpriteComponent` n'est pas dessiné (mécanisme établi par D26 de cet audit). `Update` appelle bien `base.Update` (264).
- Hypothèses : aucune.

### D17 — Les événements d'un même pas sont déclenchés dans l'ordre de la liste (partie, puis temps), pas dans l'ordre du temps
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs:142-150` ; `Animation2dData.cs:354-372`
- Symbole : `Animation2dCompositionSampler.DispatchEventRange`, `Animation2dData.SortEventsByLaneAndTime`
- Preuve : tri par `string.Compare(left.TargetPartId, right.TargetPartId, ...)`, puis temps, puis nom (358-370) ; la distribution parcourt `events` de 0 à `Count` (143).
- Faits : un pas long qui couvre deux événements de parties différentes peut déclencher le plus tardif en premier. `docs/engine/animation2d-composed-format-v1.md:207-209` le documente (« not necessarily global time order »).
- Hypothèses : aucune.

### D18 — Le panneau Animation2D formate deux chaînes à chaque `Update` de l'éditeur
- Gravité : majeur (AGENTS.md §9.3 : interpolation de chaîne interdite dans `Update`)
- Fichier : `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:484, 1430, 1433`
- Symbole : `Animation2dAssetInspectorPanel.Update`, `RefreshTimelineText`
- Preuve : `RefreshTimelineText();` (484) à chaque `Update` dès que la timeline est attachée ; `_timelineText.Text = $"{FormatTimelineSeconds(_previewTimeSeconds)}/{FormatTimelineSeconds(_previewDurationSeconds)}";` (1430) ; `_timelineZoomText.Text = $"Zoom:{FormatZoomPercentage(_timelineZoomFactor)}";` (1433).
- Faits : les deux textes sont reconstruits à chaque frame, que le temps ou le zoom aient changé ou non.
- Hypothèses : `FormatTimelineSeconds` alloue aussi (corps non lu).

### D19 — Code mort : `AnimationData`, `Animation2d.Initialize` et `Animation2d.Reset`
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Assets/Animations/AnimationData.cs:7-15` ; `Animation2d.cs:13-19` ; `AnimatedSpriteComponent.cs:126, 137, 463, 991-992`
- Symbole : `AnimationData`, `Animation2d.Initialize`, `Animation2d.Reset`, `AnimatedSpriteComponent.GetBoundingBox`
- Preuve :
  - `rg "\bAnimationData\b"` sur les `.cs` (hors `Animation2dData`) : seule la déclaration `public class AnimationData : ObjectBase` (7).
  - `public void Initialize() { }` et `public void Reset() { }` (`Animation2d.cs:13-19`), appelés aux lignes 126, 137 et 463 du composant.
  - `GetBoundingBox` déclare `min` et `max` (991-992) sans les utiliser.
- Faits : aucun lecteur ni appelant de `AnimationData` trouvé par `rg` ; les deux méthodes de `Animation2d` n'ont pas de corps.
- Hypothèses : aucune.

### D20 — Commentaires de code en français dans l'outil d'éditeur
- Gravité : mineur (AGENTS.md §5 : le code et ses commentaires sont en anglais)
- Fichier : `CasaEngine.Editor/Controls/Animation2dTimelinePlaybackController.cs:46-47` ; `Animation2dTimelineControl.cs:55-62, 213` ; `Animation2dAssetInspectorPanel.cs:468-469, 1098-1099, 1190, 1437-1438`
- Symbole : `Animation2dTimelinePlaybackController.Update`, constructeur de `Animation2dTimelineControl`, `Animation2dAssetInspectorPanel.Update`
- Preuve : « La preview Animation2D avance dans Animation2dAssetInspectorPanel.Update, pas dans ce controleur » ; « Les intentions d'edition et le temps courant passent par l'adapter » ; « Une animation non bouclee arretee en fin de piste ne repart pas ».
- Faits : le reste du système est commenté en anglais.
- Hypothèses : aucune.

### D21 — `CreatePhysicsForEachFrame` est public et modifiable, mais ni sauvegardé ni chargé
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:91-95, 1011-1022` ; `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:448-463`
- Symbole : `AnimatedSpriteComponent.CreatePhysicsForEachFrame`, `SaveAnimatedSpriteComponent`
- Preuve : `public bool CreatePhysicsForEachFrame { get; set; } = true;` (95), sans `[Browsable(false)]` ; `SaveAnimatedSpriteComponent` écrit `color`, `sprite_effect`, `animations` seulement ; `Load` ne lit que ces trois clés.
- Faits : la valeur n'est réglée que par code (`PlayerDyingState.cs:18`, `Animation2dAssetInspectorPanel.cs:1368`, tests).
- Hypothèses : l'Inspector d'entité montre cette propriété et un réglage fait par l'auteur est perdu à la sauvegarde ; l'affichage n'a pas été vérifié.

## 2. Imitations du matériel PSX

### 2.1 Établies

### P1 — Piste `Corners` : une partie dessinée comme un quadrilatère libre PSX
- Fichiers : `CasaEngine/Framework/Assets/Animations/Animation2dTrackData.cs`, `Animation2dPartRuntimeState.cs`, `Animation2dCompositionSampler.cs`, `Animation2dBoundsCalculator.cs`, `AnimatedSpriteComponent.cs`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`
- Symboles : `Animation2dTrackProperty.Corners`, `Animation2dCornersKeyframeData`, `Animation2dPartRuntimeState.HasCorners`, `AnimatedSpriteComponent.DrawCornerQuad`
- Preuve :
  - `Animation2dTrackData.cs:201-203` : « offsets in pixels (y up) from the value of the Position track of the part, in the order of the PS1 data » ; « a mirrored axis names its window one texel back ».
  - `AnimatedSpriteComponent.cs:571` : « Draws a part whose corner track is active as a free PSX quad (E19.g G2b-2, ADR-0069) » ; appel `_spriteRenderer.DrawPsxQuad(...)` (588, 594).
  - ADR-0069, Contexte : « The original binary draws every entity image as one `POLY_FT4` of four signed vertices ».
- Systèmes qui en dépendent : S15 (`SpriteRendererComponent.DrawPsxQuad`, voir `retrodoc-review-sprites.md`), le calcul de bornes, l'éditeur (snapshot d'historique, `Animation2dAssetInspectorPanel.cs:3454`), `Animation2dCornerTrackTests`.
- Piste : la piste n'est pas éditable dans la timeline (ADR-0069, dernière puce) ; elle n'existe que par import.

### P2 — Horloge logique en ticks entiers pour les fins d'animation
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`
- Symboles : `SetLogicalTickRate`, `AdvanceLogicalTicks`, `ResetLogicalClock`, `SeekLogicalClock`, `LogicalTick`, `LogicalDurationTicks`
- Preuve :
  - `AnimatedSpriteComponent.cs:73` : « Logical clock of the animation ends (see SetLogicalTickRate) » ; boucle par tick `for (var applied = 0; applied < ticks; applied++)` (341) ; durée `Math.Max(1, (int)Math.Round((double)durationSeconds * _logicalTickRate, ...))` (411-413).
  - ADR-0046, Contexte : « A game that simulates on a fixed integer tick (the Alundra port, 50 Hz) sees the end of an animation one tick late or early » ; source : `docs/plan-e19-opcodes.md`.
- Faits : c'est la seule partie du système qui avance par appel et non par temps écoulé. ADR-0046 D2 limite ce compte aux fins (`AnimationFinished`, `AnimationLooped`) : les images, les collisions et les événements dessinés restent en temps réel (`Update(elapsedTime)`, 237). Le sampler, lui, n'avance qu'en secondes (`CurrentTime += MathF.Max(0f, elapsedTime);`, `Animation2dCompositionSampler.cs:76`).
- Systèmes qui en dépendent : la couche de jeu du portage (appelants de `AdvanceLogicalTicks` non cherchés hors tests), `AnimatedSpriteLogicalEndClockTests`.
- Piste : décision acceptée par l'auteur (ADR-0046) ; écart assumé à la règle « tout avance avec le temps écoulé ».

### P3 — Mode de semi-transparence PSX des sprites dessinés par les parties
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`
- Symboles : `DrawComposedAnimation`, `DrawCornerQuad`
- Preuve : « ADR-0051: a sprite that carries a PSX semi-transparency mode is queued as two disjoint passes » (558) ; `sprite.SpriteData.PsxSemiTransparency` (561, 589).
- Systèmes qui en dépendent : S15, qui porte la feature (`retrodoc-review-sprites.md`) ; S16 n'en est qu'un appelant.
- Piste : relevée dans S15, citée ici pour l'appel.

### 2.2 Hypothèses, à confirmer par l'auteur

### H1 — Interpolation par palier seulement
- Fichiers : `CasaEngine/Framework/Assets/Animations/Animation2dTrackData.cs`, `Animation2dCompositionSampler.cs`
- Symboles : `Animation2dInterpolationMode`, `Animation2dCompositionSampler.ApplyTrack`
- Preuve : `public enum Animation2dInterpolationMode { Step }` (`Animation2dTrackData.cs:19-22`) ; `if (track.Interpolation != Animation2dInterpolationMode.Step) { throw ... }` (`Animation2dCompositionSampler.cs:218-221`).
- Faits : aucune source lue ne relie ce choix à la PSX ; ADR-0046 (Contexte) dit seulement que les temps exportés tombent sur la grille de 50 Hz.
- Systèmes qui en dépendent : tout le système.
- Piste : demander à l'auteur si le palier seul vient des données du jeu d'origine ou d'un choix de format.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — L'aperçu de l'éditeur refait l'avance Once/Loop du sampler, avec une autre règle de fin
- Fichiers : `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:1120-1143` ; `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs:59-133`
- Symboles : `Animation2dAssetInspectorPanel.AdvancePreviewTime` ; `Animation2dCompositionSampler.Update` / `UpdateLooping`
- Preuve : `if (nextTimeSeconds >= _previewDurationSeconds) { if (_isPreviewLooping) { nextTimeSeconds %= _previewDurationSeconds; } else { ... SetPreviewPlaying(false); } }` (1129-1139), puis `SeekCurrentAnimation` (3199) ; le sampler borne avec `>` (77).
- Commun : avance du temps, bouclage modulo la durée, arrêt en fin de clip `Once`.
- Appelants : `AdvancePreviewTime` par `Animation2dAssetInspectorPanel.Update` (472) ; le sampler par `AnimatedSpriteComponent.Update` (237).
- Systèmes qui en dépendent : l'aperçu de l'éditeur (passé par `Seek`, il ne déclenche aucun événement).
- Piste : la différence `>=` / `>` est celle de D2.

### X2 — Deux sérialisations JSON d'`Animation2dData`, qui divergent
- Fichiers : `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:3368-3455` ; `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:194-400`
- Symboles : `Animation2dAssetInspectorPanel.SerializeAnimationData`, `SerializeAnimationTrack`, `AddCornersKeyframes` ; `EditorAssetJsonSerializer.SaveAnimation2dData`, `SaveAnimation2dTrackData`, `AddCornersKeyframes`
- Preuve : le snapshot écrit `lane_id` (3441) mais pas `collision_keyframes` ; la sauvegarde écrit `collision_keyframes` (239-248) mais pas `lane_id` (289-295).
- Commun : mêmes clés pour l'en-tête, les parties, les pistes, les sept tableaux de keyframes et les événements.
- Appelants : le snapshot par `CaptureHistorySnapshot` (3299) ; la sauvegarde par `EditorAssetWriterService.SaveAsset` (`Animation2dAssetInspectorPanel.cs:438`).
- Systèmes qui en dépendent : l'historique de l'éditeur, la sauvegarde.
- Piste : cause de D1 et de D12.

### X3 — `Animation2dInspectorView` et `Animation2dTimelinePanel` ont le même corps
- Fichiers : `CasaEngine.Editor/Controls/Animation2dInspectorView.cs`, `CasaEngine.Editor/Controls/Animation2dTimelinePanel.cs`
- Symboles : `SetInspectorPanel`, `CreateContent`, `RefreshContent` des deux classes
- Preuve : les deux fichiers ont 64 lignes ; seuls diffèrent le texte vide (« No Animation2D selected. » / « No Animation2D timeline available. ») et l'appel final (`CreateInspectorContent()` / `CreateTimelineContent()`).
- Commun : un hôte qui affiche le contenu du panneau Animation2D actif.
- Appelants : `GameEditor.cs:2023-2025` et `2031-2033`.
- Systèmes qui en dépendent : la mise en page des panneaux de l'éditeur.
- Piste : aucune différence de comportement constatée.

### X4 — Le tri des keyframes de collision est fait deux fois
- Fichiers : `CasaEngine/Framework/Assets/Animations/Animation2dData.cs:349-352` ; `Animation2dCompositionAdapter.cs:22-32`
- Symboles : `Animation2dData.SortCollisionKeyframesByTime` ; `Animation2dCompositionAdapter.CopyCollisionKeyframes`
- Preuve : `CollisionKeyframes.Sort(static (left, right) => left.TimeSeconds.CompareTo(right.TimeSeconds));` (351) ; `copy.Sort(static (left, right) => left.TimeSeconds.CompareTo(right.TimeSeconds));` (30).
- Commun : même comparaison par temps.
- Appelants : `Animation2dData.Load` (284) ; `Animation2dCompositionAdapter.Create` (19).
- Systèmes qui en dépendent : la timeline de collision du composant.
- Piste : le second tri couvre les données construites par code ; `docs/engine/animation2d-composed-format-v1.md:191-192` le documente.

### X5 — Six copies de la même évaluation par palier et six de la même lecture de dernier temps
- Fichiers : `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs:285-397` ; `Animation2dData.cs:319-347` ; `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:1012-1034`
- Symboles : `TryEvaluateGuid`, `TryEvaluateVector2`, `TryEvaluateBool`, `TryEvaluateFloat`, `TryEvaluateCorners`, `TryEvaluateInt` ; `GetLast*KeyframeTime` ; `Sort*Keyframes`
- Preuve : même boucle `if (keyframe.TimeSeconds > sampleTime) { break; } value = keyframe.Value; hasValue = true;` dans chaque `TryEvaluate*` ; même expression `keyframes[^1].TimeSeconds` dans chaque `GetLast*`.
- Commun : un traitement par type de keyframe, les types n'ayant pas d'interface commune de temps.
- Appelants : `ApplyTrack` ; `GetDurationSeconds` ; l'éditeur.
- Systèmes qui en dépendent : tout le système.
- Piste : D6 touche les six `GetLast*` et les six `TryEvaluate*` à la fois.

### 3.2 Candidats

### C1 — Découpage des fixtures par profil : `AnimatedSpriteComponent` et `PhysicsBaseComponent`
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:844-882` ; `PhysicsBaseComponent.cs:284-299` (d'après `retrodoc-review-physics-and-collision.md`, lignes 33-36 et 80)
- Symboles : `AnimatedSpriteComponent.BuildFixtureGroups` ; `PhysicsBaseComponent.BuildFixtureGroups`
- Preuve : même nom, même message d'erreur de forme absente (« Collider fixture {i} of … has no shape », 860-861 ici ; ligne 294 là-bas, cité par l'audit physique), même `GetProfileId(fixture.ProfileName)`.
- Commun : regrouper les fixtures par id de profil résolu.
- Appelants : `CreateCollisionBodies` (823) ; `PhysicsBaseComponent.CreatePhysicsObject` (selon l'audit physique).
- Systèmes qui en dépendent : S05.
- Piste : `PhysicsBaseComponent` n'a pas été relu ici ; à comparer par la revue S05 ou par l'auteur.

## 4. Réponses aux points de la fiche S16

1. Périmètre : confirmé. Cinq fichiers 2D du dossier ne sont pas nommés par la fiche et ont été lus : `Animation2d.cs`, `Animation2dCompositionAdapter.cs`, `Animation2dEventNames.cs`, `Animation2dPartRuntimeState.cs`, `Animation2dSpriteReferenceCollector.cs`.
2. Extension `.anim2d` : confirmée (`Constants.cs:17` : `public const string Animation2d = ".anim2d";` ; `TryLoadAsset` la teste, `Animation2dAssetInspectorPanel.cs:581`).
3. `Animation2dData` « lu lignes 1-40 » : lu en entier (377 lignes) ; les quatre listes sont confirmées (21-29).
4. « Step sampled » des collisions (`Animation2dData.cs:25-28`) : confirmé (`EvaluateCollisionKeyframeIndex`, `Animation2dCompositionSampler.cs:198-214`).
5. Lignes 180 et 198 du sampler : confirmées.
6. `AnimationType` défaut `Once` : confirmé (`Animation2dData.cs:17, 244`). Valeur `PingPong` non gérée : D10.
7. `AnimatedSpriteComponent` ligne 20, `SceneComponent` : confirmé.
8. Libellé « Animation2D Timeline » : confirmé (`GameEditor.cs:2787`) ; l'id `panel_animation2d_timeline` est dans `EditorPanelIds.cs:11`, pas en littéral dans `GameEditor.cs`.
9. Ouverture par `TryOpenAnimation2dAsset` (6344) et route (5406) : confirmé. « Le panneau de timeline est ouvert par cette route » : laissé ouvert ; j'ai vu que le panneau de timeline reçoit le panneau actif (`GameEditor.cs:2031-2033`), pas le chemin qui l'ouvre.
10. Libellés : confirmés « Add new track » (`Animation2dTimelineControl.cs:392`), « Delete track » (402), « Add at cursor » (310), « Add at playhead » (311), « custom event » (369), « Track 1 » (53), « Add track » (`Animation2dAssetInspectorPanel.cs:671`), « Play », « Pause », « Stop » (1183-1185).
11. Undo/redo par `ExecuteHistoryMutation` (671, 2003, 2038, 2043) : confirmé, avec le défaut D1. `SaveDirtyAnimation2dInspectors` : présent (`GameEditor.cs:3015, 6747`), corps non lu. Raccourcis : aucun vu.
12. Fonctionnalité partielle, `Animation2dCompositionSampler.cs:220` et `281` : confirmé ; ces deux `throw` ne sont atteignables que par une valeur numérique (D13).
13. Mention PSX `AnimatedSpriteComponent.cs:571` : confirmée (P1). Mention `Animation2dCornerTrackTests.cs:22` (`DrawPsxQuad`) : confirmée. Mentions ajoutées : `Animation2dTrackData.cs:201` (« PS1 data »), `AnimatedSpriteComponent.cs:558` (ADR-0051, P3), ADR-0046 (portage Alundra, P2).
14. Soupçon « temps en secondes » : confirmé. Le sampler n'avance qu'en secondes écoulées (`Animation2dCompositionSampler.cs:76, 101-128`), l'aperçu de l'éditeur aussi (`gameTime.ElapsedGameTime.TotalSeconds`, 472). Seule l'horloge logique compte en ticks (P2, établie). Le mode d'aimantation « Frame » de la timeline (`Animation2dTimelineEditPolicy.cs:21-22`) est désactivé (`SnapSettings.IsEnabled = false`, `Animation2dAssetInspectorPanel.cs:1219`) et ne touche que l'édition.
15. Doublon candidat `Animation2dData` / `AnimationData` : écarté comme doublon. `AnimationData` n'a aucun utilisateur (`rg`) : c'est du code mort (D19).
16. Doublon candidat `Animation2dInspectorView` / `Animation2dAssetInspectorPanel` : écarté. La vue n'est qu'un hôte qui appelle `CreateInspectorContent()` du panneau. Le vrai doublon est entre la vue et `Animation2dTimelinePanel` (X3).
17. « Vu en passant » de `retrodoc-review-sprites.md` (`Draw` sans `base.Draw`) : confirmé, consigné en question (D16), comme D26.
18. D27 de `retrodoc-review-sprites.md` (profil inconnu) : confirmé pour S16 par un appelant de plus, `AnimatedSpriteComponent.cs:866`, cité dans D5 sans réécriture.
19. Démos et tests : `TileMapDemo`, `SpriteCutsceneSample`, `SampleProject`, `RPGDemo` non relus. Tests 2D présents dans `CasaEngine.Tests/Animation/` (sept fichiers) et `CasaEngine.Tests/Physics/` (`AnimatedSpriteCollisionTimelineTests.cs`, `RpgDemoCollisionKeyframesTests.cs`) ; aucun test du snapshot d'historique sur les keyframes de collision trouvé (`rg "collision_keyframes|CollisionKeyframes"` dans les tests : ces trois fichiers seulement, aucun de l'éditeur).

## 5. Rattachements (P21)

- `CollisionProfiles.GetProfileId` et le découpage par profil (D5, C1) appartiennent à S05 ; l'appel est dans S16.
- `SpriteRendererComponent.DrawPsxQuad` et le mode `PsxSemiTransparency` (P1, P3) appartiennent à S15.
- `AnimationEventAsset` et `AnimationEventAssetJsonSerializer` sont partagés avec S14 (`retrodoc-review-skeletal-animation.md:448`) ; rien à ajouter.
- `AnimationData.cs` (code mort) vit dans `Assets/Animations/` sans appartenir ni à S14 ni à S16 ; pas de rattachement à proposer.
- Autrement : rien à signaler.

## 6. Limites de lecture

- `Animation2dAssetInspectorPanel.cs` (4164 lignes) : lu en partie seulement (plages listées plus haut). Les éditeurs de keyframe, l'insertion et la suppression de pistes (2000-3150), la validation (3150-3170) et la fin du fichier ne sont pas lus en détail.
- Non lus : `SpriteRendererComponent.DrawPsxQuad` et `DrawSprite` (S15), donc la cohérence du repère (y vers le haut, retournements) entre dessin et bornes n'est pas vérifiée ; `PhysicsBaseComponent` (C1) ; le contrôle d'énumération de l'Inspector (D10, D21) ; les appelants de `InitializeWithWorld` et de `AdvanceLogicalTicks` hors tests ; `SaveDirtyAnimation2dInspectors` ; `FormatTimelineSeconds` ; les démos et les fichiers `.anim2d` des projets.
- D1 est établi par le code (absence de `collision` dans le panneau, chemin de l'historique), pas par un lancement.
- Outils : Read et `rg` seulement ; ni Serena ni CodeGraph. L'absence d'un appelant (`AnimationData`, `PingPong`) est établie par `rg` sur les `.cs` et n'est pas une preuve absolue.
- Aucun build, aucun test, aucun lancement. Aucun fichier du dépôt modifié.

## 7. Décompte

- D : 21 (bloquants 1, majeurs 6, mineurs 11, questions 3)
  - bloquant : D1
  - majeurs : D2, D3, D4, D5, D6, D18
  - mineurs : D7, D8, D9, D10, D11, D12, D13, D17, D19, D20, D21
  - questions : D14, D15, D16
- P : 3
- H : 1
- X : 5
- C : 1
- Défauts ajoutés le 2026-12-23, partie 8 (D22 à D24) : 3 (3 mineurs)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.30), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `3488c77ec`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.
- Correction de citation, relevée pendant la vérification des documents et contrôlée par le coordinateur : dans D3, le test de `Guid.Empty` de `Animation2dSpriteReferenceCollector.AddUnique` est aux lignes 31 à 34 du fichier (qui compte 46 lignes), et non aux lignes 247 à 250. Le fait décrit par D3 ne change pas.

### D22 — `Update` quitte avant `base.Update` quand la politique coupe les sprites animés : ni les enfants ni le cache de matrice ne sont mis à jour
- Gravité : mineur (comportement silencieux sur les composants enfants, même famille que D16)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:228-231, 264` ; `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:501-515`
- Symbole : `AnimatedSpriteComponent.Update`
- Preuve : `if (!Owner.World.ExecutionPolicy.UpdateAnimatedSprites) { return; }` (228-231), avant `base.Update(elapsedTime);` (264). `SceneComponent.Update` rafraîchit `_lastWorldMatrix` et `IsBoundingBoxDirty` (505-510), puis appelle `Children[i].Update(elapsedTime)` (512-515).
- Faits : quand la politique du monde met `UpdateAnimatedSprites` à false, les composants enfants d'un `AnimatedSpriteComponent` ne sont pas mis à jour, et le cache de matrice monde du composant n'est pas rafraîchi. La pause (`IsPlaybackPaused`, 233) n'a pas cet effet : elle laisse `base.Update` tourner.
- Hypothèses : l'effet n'apparaît que pour une entité dont la politique de mise à jour appelle `Update` malgré la politique du monde (une entité en mise à jour conditionnelle n'est pas mise à jour, `ShouldUpdateWhenConditional`, 223). Ce cas n'est pas vérifié par un lancement.

### D23 — Le texte d'état du panneau Animation2D n'est jamais placé dans l'interface : tous ses messages sont invisibles
- Gravité : mineur (les refus d'édition sont muets pour l'auteur ; aucune perte de données, et un sprite non résolu est aussi journalisé)
- Fichier : `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:309-311, 330, 1069-1075`
- Symbole : `Animation2dAssetInspectorPanel.CreateInspectorContent`, `SetStatus`
- Preuve :
  - `_headerText = new MGTextBlock(...)`, `_sourceText = new MGTextBlock(...)` et `_statusText = new MGTextBlock(_window, string.Empty);` (309-311). Seul `_inspector` est ajouté : `_inspectorRoot.TryAddChild(_inspector, Dock.Top);` (330).
  - `rg _statusText` dans `CasaEngine.Editor` renvoie, pour ce fichier, les seules lignes 59, 311, 1071 et 1073 : aucun `TryAddChild`, aucun accesseur. Aucun test n'y lit l'état (`Animation2dInspectorPanelTests.cs` : 0 occurrence de `Status`).
  - `_headerText` et `_sourceText` n'ont aucune autre occurrence que leur déclaration et leur création.
  - Tous les autres panneaux d'asset ajoutent leur `_statusText`, par exemple `MaterialAssetInspectorPanel.cs:125` et `ParticleAssetInspectorPanel.cs:135`.
- Faits :
  - Les messages suivants ne s'affichent jamais :
    - « Saved <path> » (446) ;
    - « Unsaved changes kept for <path> » (400) ;
    - « An identical event already exists at this time. » (2320) ;
    - « Select a track lane to choose the target part for the new keyframe. » (2015) ;
    - « Invalid event time. » (740) ;
    - le compte des références de sprite non résolues (1338) ;
    - la description de chaque mutation (3292).
  - Un insert refusé, ou un événement identique, ne laisse donc aucune trace visible.
- Hypothèses : aucune.

### D24 — Code mort dans le panneau Animation2D : sauvegarde, rechargement, ajout d'événement et validation sans appelant
- Gravité : mineur (même nature que D19)
- Fichier : `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:813, 821, 845, 3134`
- Symbole : `Animation2dAssetInspectorPanel.SaveLoadedAsset`, `ReloadLoadedAsset`, `AddAnimationEvent`, `BuildValidationMessages`
- Preuve : `rg "\b(SaveLoadedAsset|ReloadLoadedAsset|AddAnimationEvent|BuildValidationMessages)\b"` sur le fichier ne renvoie que les quatre déclarations (813, 821, 845, 3134). Les quatre méthodes sont `private`.
- Faits :
  - Aucune commande du panneau n'enregistre ni ne recharge le fichier par ces méthodes ; la sauvegarde passe par `GameEditor.TrySaveAnimation2dDocument`.
  - `AddAnimationEvent`, qui ajoute un `NewEvent` à 0 s sans passer par l'historique, n'est jamais atteint.
  - Les contrôles de `BuildValidationMessages` (animation sans partie ou sans piste, événements non triés, cibles absentes) ne sont jamais exécutés ni affichés.
- Hypothèses : aucune.

## 9. État après la fusion d'origin/main (2026-12-23)

- Origine : relevé pendant la résolution des conflits de la fusion d'`origin/main` (`b8d0bc6d8`) dans la branche du chantier, commit `369c26ec8`. Les entrées des parties 1 à 8 décrivent le code lu à leur date et ne sont pas réécrites.
- Seuls les défauts ci-dessous ont été relus sur le code fusionné ; les autres entrées de cet audit n'ont pas été rejouées et peuvent être périmées elles aussi.
- D1 (toute modification dans l'éditeur efface les keyframes de collision) : corrigé sur `main`. L'écrivain de l'éditeur écrit `collision_keyframes` (`CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:308`), et le guide de l'éditeur fusionné dit que l'historique passe par le sérialiseur natif de l'asset.
- D5, correction : après l'exception levée par des données de collision, les corps restent nuls (`AnimatedSpriteComponent.cs:811-816`), donc un retour sur la keyframe (boucle, seek, reset) les reconstruit et relève l'exception (`:730-741`). La phrase de D5 qui dit qu'aucun message ne suit est à nuancer ainsi.
- D12, précision : l'instantané d'annulation du panneau garde `lane_id` ; l'écriture disque ne l'écrit toujours pas (`CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:350-356`).
- Relus et toujours vrais d'après l'agent rédacteur (sonnet, lecture du code seule, 2026-12-23) : D2, D3, D5 à D17, D19, D21, D22.
- `docs/engine/animation2d.md` et `docs/tutorials/animation2d.md` ont été mis à jour sur ces points le 2026-12-23, par lecture du code, sans vérification indépendante : le suivi les porte `incomplete`.
