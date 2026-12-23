# Revue du système S14 — Animation squelettique

- Date : 2026-12-23
- Commit lu : `c39194b5e`
- Objet : audit de revue du système S14, Animation squelettique, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.27). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S14 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Commit lu : `19ac21338` (HEAD). Lecture seule, ni build ni test.

**Lu en entier :**
- `CasaEngine/Framework/Animations/` (55 fichiers, 6 008 lignes), dont : `AnimationController.cs` (1010), `SkinnedMeshAnimationRuntime.cs` (745), `FootLockController.cs` (333), `AnimationClipCompressor.cs` (318), `BlendSpace2DNode.cs` (262), `RetargetProfile.cs` (243), `IkSolverTwoBone.cs` (228), `RetargetProcessor.cs` (200), `AnimationClipSampler.cs` (188), `IkSolverLookAt.cs` (185), `MorphVertexApplicator.cs` (181), `MorphChannelSampler.cs` (148), `AnimationState.cs` (141), `AnimationClip.cs` (132), `BlendSpace1DNode.cs` (124), `MorphClip.cs` (124), `MorphTarget.cs` (121), `AnimationPoseBlender.cs` (119), `SkeletonDefinition.cs` (113), `SkeletonPoseLocal.cs` (112), `WeightedBlendAnimationNode.cs` (110), `LinearBlendAnimationNode.cs` (103), `FootLockSettings.cs` (97), `InertializationMath.cs` (87), `SkeletonPoseModel.cs` (85), `SkeletonDebugVisualizer.cs` (79), `QuaternionAnimationTrack.cs` (70), `Vector3AnimationTrack.cs` (66), `FootLockFoot.cs` (63), `AnimationLayer.cs` (60), `BoneMask.cs` (60), `AnimationClipNode.cs` (57), `AnimationEventTrack.cs` (53), `SimpleBoneConstraintSolver.cs` (45), `AnimationCrossFadeSettings.cs` (39), `JointAnimationTrack.cs` (37), `BoneTransform.cs` (34), `AnimationClipCompressionSettings.cs` (31), `FootLockFootState.cs` (26), `AnimationTransitionMode.cs` (24), `AnimationTransitionEasing.cs` (22), `LookAtConstraint.cs` (22), et les petits types (`AnimationEventKeyframe`, `AnimationKeyframe`, `AnimationInterpolationMode`, `AnimationLayerBlendMode`, `BoneRotationConstraint`, `FootLockContactsProvider`, `IAnimationGraphNode`, `IAnimationGraphRuntimeNode`, `IRootMotionDeltaSource`, `RootMotionDelta`, `RootMotionMode`, `SkeletonJointDefinition`, `TwoBoneIkConstraint`).
- `CasaEngine/Framework/Assets/Animations/` partie 3D : `AnimationClipAsset.cs` (281), `AnimationAssetDataConverter.cs` (199), `RetargetProfileAsset.cs` (137), `SkeletonAsset.cs` (97), `SkinnedMeshAsset.cs` (73), et `RetargetProfileAssetDataConverter.cs` (50).
- `CasaEngine/Framework/Assets/Loaders/AnimationClipLoader.cs`, `SkeletonDefinitionLoader.cs`, `RetargetProfileLoader.cs`.
- `CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs` (985).

**Lu en partie :**
- `CasaEngine.Editor/GameEditor.cs` : lignes 2575-2600, 2991-3032 (`SaveCurrentProject`), 3750-3775, 6518-6565 (`TryOpenAnimationClipAsset`), 7268-7292, 7491-7494 ; recherche par `rg` des autres mentions (route ligne 5404).
- `CasaEngine.Editor/Inspector/DocumentInspectorHistory.cs` : lignes 1-140.
- `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs` : lignes 960-1022 et recherche par `rg` (foot lock, relais d'événements, solveurs).
- `CasaEngine/Framework/Rendering/Models/RiggedModel.cs` : lignes 270-409 (boucle d'animation, pour les doublons ; S13).
- `CasaEngine.Demos/Demos/AnimationBlendDemo.cs` : lignes 355-370, 555-580, et `rg` des appels d'animation.
- `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerRootMotionBridgeComponent.cs` : lignes 60-110 (S06, pour un doublon).
- `CasaEngine.EditorServices/EditorAssetImportService.cs` : lignes 540-600.
- `CasaEngine/Framework/Configuration/Constants.cs` : lignes 20-45.
- ADR-0158 (en-tête et contexte), `docs/engine/animation-clip-loop-period.md` (lignes 1-30) ; recherche par mots-clés (PSX, Alundra, PlayStation) dans `docs/decisions/` et `docs/engine/`.
- `git show` des commits `e18b2282a` (période de boucle) et `b8bca0bd1` (foot lock), messages seulement.

## 1. Défauts de code

### D1 — Les couches d'animation ne sont pas avancées pendant la lecture d'un graphe, `Advance` et `DriveCurrentState`
- Gravité : bloquant (résultat faux)
- Fichier : `CasaEngine/Framework/Animations/AnimationController.cs:364-377, 403-433, 289-312`, comparé à `:388-391`
- Symbole : `AnimationController.Update`, `Advance`, `DriveCurrentState`
- Preuve :
  - seul le chemin « état » de `Update` avance les couches : `for (...) { _layers[layerIndex].Update(elapsedSeconds); }` (lignes 388-391) ;
  - le chemin graphe de `Update` fait `runtimeNode.Advance(elapsedSeconds); ... _graphRoot.Evaluate(OutputPose); ApplyLayers();` (lignes 368-373), sans avancer les couches ;
  - `Advance` (lignes 410-432) et `DriveCurrentState` (lignes 298-300) appellent `ApplyLayers()` sans avancer les couches, alors que la doc d'`Advance` dit « Mirrors <see cref="Update"/> but bypasses the paused gate » (lignes 399-401).
- Faits :
  - `ApplyLayers` échantillonne chaque couche à `layer.State.TimeSeconds` (ligne 708). Avec un graphe, ce temps reste celui de `SetLayerAnimation` (0) : la couche montre une pose figée.
  - `AnimationBlendDemo` joue un graphe puis pose une couche : mode `AdditiveRootMotion`, `PlayAnimationGraph(_blendSpace1D)` puis `SetAnimationLayer(AdditiveLayerIndex, _additiveBreathingClip!, ...)` (`AnimationBlendDemo.cs:364-365`) ; mode `LayeredUpperBody`, `PlayAnimationGraph(_blendSpace1D)` (ligne 358) avec une couche du haut du corps posée ailleurs (lignes 496, 521).
  - Sans état courant, `Update` remet la pose de liaison et sort (lignes 379-386) : une couche posée sans état n'est ni avancée ni appliquée.
- Hypothèses : la respiration additive de la démo reste immobile. Non vérifié en lançant la démo.

### D2 — En pause, un fondu croisé continue d'avancer et se termine
- Gravité : bloquant (résultat faux)
- Fichier : `CasaEngine/Framework/Animations/AnimationController.cs:481, 257-266, 93-95`
- Symbole : `AnimationController.EvaluateStateTransition`, `Pause`, `IsPlaying`
- Preuve :
  - `Pause` met en pause les deux états : `_currentState?.Pause(); _targetState?.Pause();` (lignes 260-261) ;
  - mais `_crossFadeElapsedSeconds += elapsedSeconds;` (ligne 481) s'exécute sans test de pause, puis le poids de fondu en dépend (lignes 483-485) et la cible est promue quand il atteint 1 (lignes 518-531).
- Faits :
  - Pendant une pause, la pose passe donc de la source figée à la cible figée en `durationSeconds`, puis l'état courant change.
  - `IsPlaying` rend vrai dès qu'un fondu est en cours, même en pause : `_currentState?.IsPlaying == true || _targetState != null` (ligne 95).
  - Le mode inertialisation lit aussi `_crossFadeElapsedSeconds` (ligne 829) : la décroissance du décalage continue en pause.
- Hypothèses : aucune.

### D3 — La lecture d'un graphe ne déclenche aucun événement : la ligne « Last Event » de l'éditeur reste vide
- Gravité : bloquant (l'éditeur affiche un résultat faux)
- Fichier : `CasaEngine/Framework/Animations/AnimationController.cs:364-377, 410-423` ; `CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs:761-794, 566, 944-948, 882-884`
- Symbole : `AnimationController.Update` (chemin graphe), `AnimationClipPreviewPanel.ApplyPreviewPlaybackConfiguration`, `OnAnimationEventTriggered`
- Preuve :
  - `DispatchAnimationEvents` n'est appelé que dans les chemins d'état (lignes 301, 458, 506) ;
  - le panneau joue toujours le clip comme un graphe : « the clip is played as a graph on the component » (ligne 762), `_skinnedMeshComponent.PlayAnimationGraph(graphRoot);` (ligne 792) ;
  - il attend pourtant les événements : `_skinnedMeshComponent.AnimationEventTriggered += OnAnimationEventTriggered;` (ligne 566), et affiche `Last Event: {EscapeMarkup(lastEvent)}` (ligne 884).
- Faits :
  - La doc de `AnimationFinished` dit « Layers and graphs never signal » (ligne 147) pour la fin et la boucle ; rien ne dit que les événements de clip sont aussi perdus en graphe.
  - Dans l'aperçu d'un clip qui porte des événements, `_lastEventName` n'est donc jamais écrit et la ligne affiche `<none>`.
- Hypothèses : aucune.

### D4 — L'aperçu de clip applique le root motion sans tourner le déplacement par l'orientation du personnage
- Gravité : bloquant (l'éditeur affiche un résultat faux)
- Fichier : `CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs:500-504, 831`, comparé à `CasaEngine.Demos/Demos/AnimationBlendDemo.cs:575-577`
- Symbole : `AnimationClipPreviewPanel.Update`
- Preuve :
  - panneau : `_skinnedMeshComponent.LocalPosition += rootMotionDelta.Translation * _skinnedMeshComponent.LocalScale;` (ligne 502) ;
  - le personnage est tourné d'un demi-tour : `LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.Pi);` (ligne 831) ;
  - démo : `var translatedDelta = Vector3.Transform(rootMotionDelta.Translation * CharacterScale, orientation);` (ligne 576).
- Faits :
  - Le delta est mesuré sur la transformation locale de l'articulation racine (`AnimationController.cs:637-664`), donc dans le repère du modèle.
  - Le panneau l'ajoute dans le repère du parent sans rotation. La démo, elle, le tourne. Avec le demi-tour de la ligne 831, le déplacement appliqué est l'opposé du sens de marche du modèle sur X et Z.
- Hypothèses : le personnage de l'aperçu recule quand il devrait avancer (« Apply Root Motion » coché). Non vérifié dans l'éditeur.

### D5 — L'aperçu de clip avale toutes les exceptions en cherchant un maillage, et relit chaque `.model` du disque à chaque ouverture
- Gravité : majeur (AGENTS.md §9.10 : « ne jamais avaler une exception en silence »)
- Fichier : `CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs:959-982, 622-662`
- Symbole : `AnimationClipPreviewPanel.TryLoadSkinnedMeshAsset`, `ResolvePreviewMeshAsset`
- Preuve :
  - `catch { return false; }` (lignes 978-981), sans journal ;
  - `foreach (var assetInfo in AssetCatalog.AssetInfos)` puis `JObject.Parse(File.ReadAllText(fullPath))` pour chaque `.model` (lignes 627-635, 969).
- Faits :
  - Un `.model` illisible ou mal formé est ignoré sans trace : l'aperçu dit alors « No compatible skinned mesh asset was found » (ligne 463) sans dire pourquoi.
  - Chaque `LoadAsset` relit et parse tous les `.model` du catalogue.
- Hypothèses : sur un gros projet, l'ouverture d'un clip est lente. Non mesuré.

### D6 — Des champs absents ou invalides des assets d'animation prennent une valeur par défaut sans avertissement
- Gravité : majeur (AGENTS.md §9.7 : « signaler les champs manquants ou invalides avec du contexte »)
- Fichier : `CasaEngine/Framework/Assets/Animations/AnimationClipAsset.cs:224-229, 264-269, 100` ; `RetargetProfileAsset.cs:124-137` ; `SkeletonAsset.cs:91-95`
- Symbole : `AnimationClipAssetJsonSerializer.LoadVector3Keyframes`, `LoadQuaternionKeyframes`, `RetargetProfileAssetJsonSerializer.ParseEnum`, `SkeletonAssetJsonSerializer.LoadJoint`
- Preuve :
  - `var value = keyframeNode["value"] is { } valueToken ? valueToken.GetVector3() : Vector3.Zero;` et `keyframeNode["time_seconds"]?.Value<float>() ?? 0f` (lignes 224-228) ;
  - `if (Enum.TryParse<TEnum>(...)) { return parsedValue; } return fallbackValue;` (lignes 131-136) ;
  - `ParentIndex = node["parent_index"]?.Value<int>() ?? -1` (ligne 92).
- Faits :
  - Une clé d'échelle sans `value` devient `Vector3.Zero` : l'articulation s'écrase, sans message.
  - Une clé sans `time_seconds` prend 0 : si elle n'est pas la première, le constructeur de piste lève « Keyframes must be sorted » (`Vector3AnimationTrack.cs:39-42`), sans nommer la piste ; le chargeur ajoute le nom du fichier (`AnimationClipLoader.cs:42`).
  - Un axe de retargeting mal écrit (`"PositveZ"`) prend la valeur par défaut sans avertissement.
  - À l'inverse, une interpolation inconnue est signalée avec le clip, l'articulation et le canal (`AnimationClipAsset.cs:171`).
- Hypothèses : aucune.

### D7 — `WeightedBlendAnimationNode` ne retombe pas sur la pose de liaison, contrairement à sa doc
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Animations/WeightedBlendAnimationNode.cs:6`, `AnimationPoseBlender.cs:58-61`
- Symbole : `WeightedBlendAnimationNode.Evaluate`, `AnimationPoseBlender.BlendWeighted`
- Preuve : doc « When every weight is zero the node falls back to the bind pose » (ligne 6) ; code `if (totalWeight <= float.Epsilon) { destination.CopyFrom(poses[0]); return; }`.
- Faits :
  - Avec des poids tous nuls, la sortie est la pose évaluée de la première entrée, pas la pose de liaison.
  - Les poids valent 0 par défaut (`WeightedBlendAnimationNode.cs:53`).
- Hypothèses : aucune.

### D8 — `BlendSpace2DNode` cherche un triangle parmi tous les triplets à chaque évaluation
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Animations/BlendSpace2DNode.cs:145-182`
- Symbole : `BlendSpace2DNode.TryFindContainingTriangle`
- Preuve : trois boucles imbriquées sur `_samples`, et retour au premier triplet qui contient le point (`if (weights.X >= -epsilon && ...) { ... return true; }`, lignes 165-171).
- Faits :
  - Le coût est en n³ par appel d'`Evaluate`, donc par frame.
  - Ce n'est pas une triangulation : quand deux triangles se recouvrent, le choix dépend de l'ordre des échantillons, et peut inclure un échantillon lointain.
- Hypothèses : quand le paramètre passe d'un triangle recouvrant à un autre, les poids sautent et la pose aussi. Non vérifié.

### D9 — `BlendSpace1DNode` : vérification d'ordre morte après un tri instable
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Animations/BlendSpace1DNode.cs:37-44`
- Symbole : constructeur de `BlendSpace1DNode`
- Preuve : `Array.Sort(_samples, ...)` puis `if (_samples[sampleIndex].Position < _samples[sampleIndex - 1].Position) throw ... "must be sorted"`.
- Faits :
  - Après le tri, la condition ne peut pas être vraie : l'exception ne part jamais.
  - `Array.Sort` n'est pas stable. Pour deux échantillons de même position, l'ordre final n'est pas celui donné, et c'est `currentSample` qui gagne (lignes 102-105).
- Hypothèses : aucune.

### D10 — Les morphs suivent mal la boucle, l'inertialisation et les graphes
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Animations/SkinnedMeshAnimationRuntime.cs:509-514, 464-468, 481` ; `MorphChannelSampler.cs:16-19` ; `MorphClip.cs:69-75`
- Symbole : `SkinnedMeshAnimationRuntime.SampleMorphClip`, `UpdateMorphWeights`, `MorphChannelSampler.Sample`, constructeur de `MorphChannel`
- Preuve :
  - `_morphChannelSampler.Sample(morphChannel, animationState.TimeSeconds, morphClip.DurationSeconds, animationState.Loop, ...)` (lignes 509-514) ;
  - `if (AnimationController.HasAnimationGraph || AnimationController.CurrentState == null) { FinalizeMorphWeights(); return; }` (lignes 464-468) ;
  - `BlendCrossFadeMorphWeights(AnimationController.CrossFadeBlendWeight);` (ligne 481).
- Faits :
  - Le squelette boucle sur `LoopPeriodSeconds` (`AnimationClipSampler.cs:20`), les morphs sur la durée du clip de morph : quand la période est plus longue, les deux se décalent à chaque tour.
  - Un graphe ne joue aucun morph : poids par défaut.
  - En inertialisation, les morphs font un fondu linéaire alors que le squelette ne fond pas.
  - `MorphChannel` ne vérifie pas l'ordre des temps de ses clés, alors que `MorphChannelSampler` le suppose (lignes 57-64).
- Hypothèses : aucune.

### D11 — `CurrentFrame` croît sans fin pour un clip en boucle
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Animations/SkinnedMeshAnimationRuntime.cs:388, 655-658`, comparé à `:111-120`
- Symbole : `SkinnedMeshAnimationRuntime.UpdateCurrentFrame`
- Preuve : `CurrentAnimationFrameTime = AnimationController.CurrentTimeSeconds;` puis `CurrentFrame = (int)(CurrentAnimationFrameTime / secondsPerFrame)`. `AnimationTimeSeconds`, lui, ramène le temps dans le cycle (« A looping state accumulates time without wrapping », lignes 111-112).
- Faits :
  - `CurrentAnimationFrameTime` et `CurrentFrame` dépassent la longueur du clip dès le premier tour.
  - Le même calcul est recopié dans `RiggedModel.Update` (`RiggedModel.cs:300-312`, S13).
  - Ces valeurs sont dérivées du temps : rien n'avance par frame.
  - `rg` ne trouve aucun lecteur de `SkinnedMeshAnimationRuntime.CurrentFrame` hors de la classe.
- Hypothèses : aucune.

### D12 — Les contraintes peuvent être résolues sur une pose déjà contrainte
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Animations/SkinnedMeshAnimationRuntime.cs:285-295, 376-384` ; `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:985-986` ; `AnimationController.cs:866-871`
- Symbole : `SkinnedMeshAnimationRuntime.RefreshEvaluatedPose`, `PauseAnimation`, `ResumeAnimation`
- Preuve :
  - `PosePostProcessing(LocalPose, ModelPose);` écrit dans `LocalPose`, qui est `AnimationController.OutputPose` (ligne 61) ;
  - `PauseAnimation` et `ResumeAnimation` appellent `RefreshEvaluatedPose()` sans rééchantillonner (lignes 285-295) ;
  - commentaire du composant : « modelPose is the pure animated pose here (constraints have not run yet) » (ligne 985).
- Faits :
  - Après `Pause`, `Resume` ou le début d'un `CrossFade` (qui n'échantillonne pas `OutputPose`), les solveurs repartent de la pose déjà modifiée. `SimpleBoneConstraintSolver` fait un `Slerp` partiel (`SimpleBoneConstraintSolver.cs:33`) : avec un poids inférieur à 1, son effet se cumule. Le foot lock observe alors une pose qui n'est pas la pose animée.
  - `CaptureOutputPoseHistory` enregistre la pose avant contraintes (fin de `Update`). L'inertialisation part donc d'une pose qui n'est pas celle qui a été dessinée.
  - `AnimationClipPreviewPanel.ApplyPreviewPlaybackConfiguration` appelle `ResumeAnimation` ou `PauseAnimation` à chaque changement de réglage (lignes 796-803).
- Hypothèses : un petit saut visible des articulations contraintes à ces moments-là. Non vérifié.

### D13 — Le debug draw du squelette trace l'axe Z vers -Z
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Animations/SkeletonDebugVisualizer.cs:62`
- Symbole : `SkeletonDebugVisualizer.Draw`
- Preuve : `var axisZ = SafeNormalize(Vector3.TransformNormal(Vector3.Forward, jointWorldMatrix), Vector3.Forward);`. Dans MonoGame, `Vector3.Forward` vaut (0, 0, -1).
- Faits :
  - Le trait de couleur `AxisZColor` montre -Z local.
  - Le reste du système prend +Z pour l'avant : `LookAtConstraint.CreateDefault` utilise `Vector3.UnitZ` (`LookAtConstraint.cs:19`), et le foot lock écrit « skeleton faces +Z » (`FootLockController.cs:321`).
- Hypothèses : aucune.

### D14 — Deux correspondances vers la même articulation cible ne sont refusées qu'au retargeting
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Animations/RetargetProfile.cs:81-101` ; `RetargetProcessor.cs:35` ; `AnimationClip.cs:53-56`
- Symbole : constructeur de `RetargetProfile`, `RetargetProcessor.RetargetClip`
- Preuve : le profil refuse une source mappée deux fois (« Source joint ... is mapped more than once », ligne 96), mais pas une cible. `RetargetClip` crée une piste par correspondance, puis le constructeur du clip lève « Joint track for joint index {N} is duplicated ».
- Faits :
  - Un profil chargé sans erreur peut échouer plus tard, à chaque retargeting, avec un message qui ne nomme ni le profil ni les articulations.
- Hypothèses : aucune.

### D15 — `FootLockController.Release` suivi d'un contact déplace l'ancrage d'un coup, sans fondu de sortie
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Animations/FootLockController.cs:233-245, 142, 165-173`
- Symbole : `FootLockController.Release`, `Update`
- Preuve :
  - `Release` met `state.PreviousContact = false;` et `state.Unlocking = true;` (lignes 238-243) ;
  - au `Update` suivant, si le contact est vrai, `risingEdge` est vrai (ligne 142) et `state.Unlocking = false; ... state.LockedWorldPosition = animatedWorldPosition;` (lignes 170-172).
- Faits :
  - Le poids garde sa valeur (jusqu'à 1), mais la cible de l'IK saute de l'ancien ancrage à la position animée en un pas : le fondu de sortie annoncé par la doc (« starts blending out any active lock, without a weight discontinuity », lignes 226-227) n'a pas lieu.
  - La doc dit aussi que ce ré-ancrage est voulu (lignes 229-231).
- Hypothèses : un saut du pied égal à la distance de glissement au moment du `Release`. À confirmer par l'auteur.

### D16 — `ValidateClip` lève une `NullReferenceException` pour un clip nul
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Animations/AnimationController.cs:589-595`
- Symbole : `AnimationController.ValidateClip` (appelé par `Play`, `CrossFade`, `SetLayerAnimation`)
- Preuve : `if (!ReferenceEquals(clip.Skeleton, Skeleton))`, sans test de `null`. `ValidateGraph` fait `ArgumentNullException.ThrowIfNull(graphRoot);` (ligne 599).
- Faits : `Play(null)` lève une `NullReferenceException`, sans nom de paramètre.
- Hypothèses : aucune.

### D17 — Échantillonnage coûteux : recherche linéaire des clés, et squelette entier rééchantillonné pour la seule racine
- Gravité : mineur (performance d'un chemin chaud, AGENTS.md §9.3 et §2)
- Fichier : `CasaEngine/Framework/Animations/AnimationClipSampler.cs:98-106, 144-152` ; `AnimationController.cs:724-727`
- Symbole : `AnimationClipSampler.SampleVector3Track`, `SampleQuaternionTrack`, `AnimationController.PreserveRootTranslationVelocity`
- Preuve :
  - `for (var keyframeIndex = 1; keyframeIndex < track.KeyframeCount; keyframeIndex++)`, à chaque échantillon, pour chaque articulation et chaque canal ;
  - `_sampler.Sample(_currentState.Clip, previousCurrentTime, _transitionPose, ...)` puis seule la racine est lue (`GetRootTransform(_transitionPose)`).
- Faits :
  - Le coût est proportionnel au nombre de clés : un clip de mocap dense coûte plus à la fin qu'au début.
  - Pendant un fondu avec conservation de vitesse, le clip source est échantillonné deux fois en entier par frame.
  - Aucune allocation n'a été vue dans ces chemins.
- Hypothèses : aucune mesure faite.

### D18 — Le tampon de sommets des morphs est recalculé et envoyé à chaque frame, même sans changement de poids
- Gravité : mineur (performance, AGENTS.md §9.3)
- Fichier : `CasaEngine/Framework/Animations/SkinnedMeshAnimationRuntime.cs:532-539, 158-173, 638`
- Symbole : `FinalizeMorphWeights`, `GetVertexBufferOverride`, `UpdateSkinningPalette`
- Preuve : `morphRuntimeMesh.Dirty = morphRuntimeMesh.HasActiveMorphs;` à chaque rafraîchissement, puis `MorphVertexApplicator.Apply(...)` et `VertexBuffer!.SetData(...)`. Et `DualQuaternion.TryWriteSkinningPalette(...)` est appelé même quand `paletteChanged` est faux.
- Faits : dès qu'un poids de morph est non nul, tous les sommets du maillage sont recopiés, déformés et renvoyés au GPU à chaque frame, même en pause.
- Hypothèses : aucune.

### D19 — L'aperçu de clip affiche le temps ramené sur la durée et non sur la période de boucle
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs:889-907`, comparé à `CasaEngine/Framework/Animations/AnimationClipNode.cs:31-37`
- Symbole : `AnimationClipPreviewPanel.GetClipTimeSeconds`
- Preuve : panneau `time %= duration;` avec `duration = _selectedClip?.DurationSeconds` ; nœud `nextTimeSeconds %= Clip.LoopPeriodSeconds;`.
- Faits : pour un clip dont la période dépasse la durée (P2), le temps affiché entre la dernière clé et la fin du cycle repart près de 0 avant le vrai retour au début.
- Hypothèses : aucune.

### D20 — Un événement placé au temps 0 n'est jamais déclenché
- Gravité : question
- Fichier : `CasaEngine/Framework/Animations/AnimationController.cs:989, 959, 974-981, 170`
- Symbole : `AnimationController.DispatchAnimationEventsInRange`
- Preuve : `if (keyframe.TimeSeconds > startTimeSeconds && keyframe.TimeSeconds <= endTimeSeconds)` ; les intervalles commencent au temps précédent ou à `0f` (ligne 981), et `Play` démarre à 0 (ligne 170).
- Faits :
  - Un événement à 0 n'entre dans aucun intervalle, ni au premier pas ni après un tour de boucle.
  - `AnimationEventTrack` accepte pourtant le temps 0 (« must be positive or zero », `AnimationEventTrack.cs:28`).
  - La spec `animation2d` fixe la même règle « `début < time_seconds <= fin` » pour la 2D.
  - `rg` ne trouve aucun test d'un événement à 0.
- Hypothèses : l'auteur doit dire si un événement à 0 doit partir au démarrage et à chaque tour.

### D21 — Retargeting : la conversion de repère s'applique aux translations de toutes les articulations, mais aux rotations de la seule racine
- Gravité : question
- Fichier : `CasaEngine/Framework/Animations/RetargetProcessor.cs:73, 96, 104-107`
- Symbole : `RetargetProcessor.RetargetTranslationTrack`, `RetargetRotationTrack`
- Preuve : `ConvertVectorBetweenBases(sourceDelta * translationScale, retargetProfile)` pour chaque articulation ; `var convertRootRotation = jointMapping.SourceJointIndex == retargetProfile.SourceSkeleton.RootIndex;`.
- Faits : le delta de translation d'une articulation enfant est exprimé dans le repère de son parent, que la conversion de rotation ne touche pas.
- Hypothèses : avec des axes source et cible différents, les translations des articulations enfants sont tournées à tort. À trancher par l'auteur, avec un cas réel.

### D22 — Les cibles de morph sont appliquées comme des positions absolues
- Gravité : question
- Fichier : `CasaEngine/Framework/Animations/MorphVertexApplicator.cs:76, 89`
- Symbole : `MorphVertexApplicator.ApplyPositionMorph`, `ApplyNormalMorph`
- Preuve : `destinationVertices[vertexIndex].Position += (morphTarget.Positions[vertexIndex] - sourceVertices[vertexIndex].Position) * weight;`.
- Faits : le code attend dans `MorphTarget.Positions` des valeurs absolues. glTF stocke des déplacements.
- Hypothèses : le lecteur glTF (S13) convertit les déplacements en valeurs absolues. Je ne l'ai pas lu (frontière S13) : à vérifier avec la revue S13.

## 2. Imitations du matériel PSX

### 2.1 Établies

Les deux entrées ci-dessous ont une origine PSX établie par une source. Elles n'imitent pas le matériel : elles adaptent le moteur à des données PSX. Le coordinateur dira si elles restent dans cette partie.

### P1 — Verrouillage des pieds sans verrouillage vertical par défaut, pour les clips PSX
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

### P2 — Période de boucle distincte de la durée (`LoopPeriodSeconds`)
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

### 2.2 Hypothèses, à confirmer par l'auteur

### H1 — Interpolation par paliers (`AnimationInterpolationMode.Step`) des pistes squelettiques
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

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Fonctions de rotation recopiées dans les deux solveurs d'IK et ailleurs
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

### X2 — Ramener le temps dans le cycle et interpoler entre deux clés, écrit sept fois, avec deux divergences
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

### X3 — Boucle « contrôleur, pose modèle, post-traitement, frame courante » recopiée dans `RiggedModel`
- Fichiers et symboles : A = `SkinnedMeshAnimationRuntime.Update` et `RefreshEvaluatedPose` ; B = `RiggedModel.Update`, branche `AnimationController != null` (S13).
- Preuve : `SkinnedMeshAnimationRuntime.cs:179-183, 376-391, 641-659`, et `RiggedModel.cs:286-315`. Les deux font `AnimationController.Update(elapsedTime)`, `ModelPose.UpdateFromLocalPose(LocalPose)`, `PosePostProcessing(LocalPose, ModelPose)`, puis le même calcul `CurrentFrame = secondsPerFrame > 0f ? (int)(CurrentAnimationFrameTime / secondsPerFrame) : 0`.
- Ce qu'ils font en commun : piloter un `AnimationController` et produire la pose de skinning.
- Qui appelle A : `SkinnedMeshComponent.Update` (`SkinnedMeshComponent.cs:398`). B : `RiggedModel.Update` (appelants non relus, S13).
- Systèmes qui en dépendent : S13, S14.
- Piste : `RiggedModel` garde aussi un ancien chemin par frames précalculées (`UpdateModelAnimations`, lignes 331-405) : à traiter avec S13.

### X4 — Application du root motion écrite trois fois, de trois façons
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

### X5 — `LinearBlendAnimationNode` à N entrées refait un espace de mélange 1D
- Fichiers et symboles : A = `LinearBlendAnimationNode.Evaluate` (cas `Inputs.Count > 2`) ; B = `BlendSpace1DNode.Evaluate`.
- Preuve : `LinearBlendAnimationNode.cs:83-94` (paramètre borné, voisins `lowerIndex`/`upperIndex`, `Blend(..., clampedParameter - lowerIndex, ...)`) ; `BlendSpace1DNode.cs:92-112` (même recherche de voisins et même mélange, sur des positions quelconques).
- Ce qu'ils font en commun : A est B avec des positions 0, 1, …, N-1.
- Qui appelle A : `AnimationClipPreviewPanel` (deux entrées, ligne 777), `AnimationBlendDemo` (`_linearBlendTree`, ligne 333). Qui appelle B : `AnimationBlendDemo` (lignes 285, 339, 358, 364).
- Systèmes qui en dépendent : S14, les démos, l'éditeur.
- Piste : garder A pour deux entrées, B pour N.

### X6 — Validation de chaîne hanche, genou, cheville écrite deux fois
- Fichiers et symboles : A = `FootLockFoot.Validate` ; B = `IkSolverTwoBone.ValidateConstraint`.
- Preuve : `FootLockFoot.cs:56-61` et `IkSolverTwoBone.cs:112-117`, même test `midParentIndex != Root || endParentIndex != Mid`.
- Qui appelle A : le constructeur de `FootLockController` (ligne 74). Qui appelle B : `IkSolverTwoBone.Solve`, à chaque résolution (ligne 28).
- Systèmes qui en dépendent : S14.
- Piste : faible ; B tourne à chaque frame et par contrainte.

### 3.2 Candidats

### C1 — Mélange de deux poses : `Blend` (slerp) et `BlendWeighted` (nlerp)
- Fichiers et symboles : A = `AnimationPoseBlender.Blend`, utilisé par `LinearBlendAnimationNode`, `BlendSpace1DNode` et le fondu croisé ; B = `AnimationPoseBlender.BlendWeighted`, utilisé par `WeightedBlendAnimationNode` et `BlendSpace2DNode`.
- Preuve : `AnimationPoseBlender.cs:7-26` (`Quaternion.Slerp`) et `:28-119` (somme pondérée de quaternions normalisée).
- Ce qu'ils font en commun : avec deux poses et des poids (1 - w, w), les deux mélangent les mêmes poses, avec des rotations un peu différentes.
- Qui appelle : voir les symboles.
- Systèmes qui en dépendent : S14.
- Piste : c'est un doublon de besoin, pas de code. À trancher par l'auteur.

### C2 — Deux modèles d'avancement du temps d'un clip : `AnimationState` et `AnimationClipNode`
- Fichiers et symboles : A = `AnimationState.Update`, `AdvanceForced`, `DriveTo` ; B = `AnimationClipNode.Advance`.
- Preuve : `AnimationState.cs:54-125` (temps non ramené, pause, fin atteinte) et `AnimationClipNode.cs:23-45` (temps ramené dans la période, borné sans boucle, sans pause ni signal).
- Ce qu'ils font en commun : faire avancer le temps d'un clip par `elapsedSeconds * Speed`.
- Qui appelle A : `AnimationController`, `AnimationLayer`. Qui appelle B : les graphes (`AnimationController.Update`, chemin graphe).
- Systèmes qui en dépendent : S14 ; D1 et D3 viennent de la séparation entre les deux chemins.
- Piste : à trancher par l'auteur.

## 4. Réponses aux points de la fiche S14

1. Marqueurs : aucun `TODO`, `FIXME`, `HACK`, `XXX` ni `NotImplementedException` dans `CasaEngine/Framework/Animations/` et dans le panneau (`rg`). Confirmé.
2. « Fonctionnalité partielle : aucune » : contredit en partie. Les morphs ne sont pas joués en graphe (D10), les couches ne suivent pas les graphes (D1), et les événements de clip ne partent pas en graphe (D3).
3. `AnimationEventTrack.cs:23,28,33`, validation par `ArgumentException` : confirmé. Ce sont des erreurs de programmation, mais un asset mal ordonné y arrive aussi (D6), avec le nom du fichier ajouté par `AnimationClipLoader.cs:42`.
4. Mention PSX `FootLockController.cs:9` : confirmée, P1.
5. Mention PSX `FootLockController.cs:178` : confirmée, P1.
6. Mention PSX `FootLockController.cs:298` : confirmée, P1.
7. Mention PSX `FootLockSettings.cs:54` : confirmée, P1.
8. Soupçon `AnimationClip.cs:99` (« 18 frames at 30 Hz ») : origine PSX établie par `docs/engine/animation-clip-loop-period.md:15` et par le commit `e18b2282a`, P2. Le temps reste en secondes : ce n'est pas un avancement par frame.
9. Soupçon `AnimationController.cs:860-861` (« records the frame duration (P-2 to P-1) ») : écarté. Le commentaire couvre les lignes 859-861 (E3 et E10 citent chacun une ligne du même commentaire). La « frame duration » est `_lastFrameDeltaSeconds`, un `float` en secondes (lignes 19, 870), qui sert à estimer une vitesse (lignes 778-780). Rien n'avance par frame.
10. Doublon candidat `AnimationClip` / `AnimationClipAsset` : écarté. L'un est le clip runtime, l'autre la donnée sérialisée. `AnimationAssetDataConverter` passe de l'un à l'autre dans les deux sens (`CreateAnimationClipAsset`, `CreateAnimationClip`). C'est volontaire.
11. Doublon candidat `SkeletonDefinition` / `SkeletonAsset` : écarté, même raison (`CreateSkeletonAsset`, `CreateSkeletonDefinition`).
12. Doublon candidat `RetargetProfile` / `RetargetProfileAsset` : écarté, même raison (`RetargetProfileAssetDataConverter`).
13. Doublon candidat `LinearBlendAnimationNode` / `WeightedBlendAnimationNode` : laissé ouvert, C1. Le vrai doublon de `LinearBlendAnimationNode` est `BlendSpace1DNode` (X5).
14. Doublon candidat `IkSolverLookAt` / `LookAtConstraint` : écarté. `LookAtConstraint` est un `record struct` de données (22 lignes), `IkSolverLookAt` le solveur. Le doublon réel est entre `IkSolverLookAt` et `IkSolverTwoBone` (X1).
15. Doublon candidat `BoneRotationConstraint` / `SimpleBoneConstraintSolver` : écarté, données et solveur.
16. Extensions « valeurs non vérifiées » : vérifiées, `Skeleton = ".skeleton"`, `SkeletonAnimation = ".skeletonAnim"`, `RetargetProfile = ".retargetProfile"` (`Constants.cs:29-31`).
17. « `AnimationController` n'est pas un `EntityComponent` » : confirmé, `public sealed class AnimationController` sans base (ligne 5). Le composant qui l'expose est `SkinnedMeshComponent`, via `SkinnedMeshAnimationRuntime`.
18. Inertialisation, couches et graphe (« comportement non lu ») : lus. Inertialisation selon Bollo, coefficients quintiques avec accélération initiale nulle (`InertializationMath.cs:44-62`). Couches : remplacement ou additif par rapport à la pose de liaison (`_referencePose` n'est jamais réécrite, lignes 12, 43, 917). Défauts : D1, D2, D3.
19. Undo/redo de l'outil d'éditeur : confirmé. `SetPlaybackSetting` écrit chaque réglage dans l'historique (`AnimationClipPreviewPanel.cs:321-325`, `DocumentInspectorHistory`).
20. Sauvegarde du document de clip (point à trancher) : tranché. Il n'y a rien à sauvegarder. Le panneau ne modifie pas l'asset : il n'a que des réglages de lecture (Loop, Apply Root Motion, Speed, Blend Weight), et sa doc dit « The settings are not data of the asset: nothing is saved » (ligne 127). `SaveCurrentProject` n'a donc pas de `SaveDirtyAnimationClip...` (`GameEditor.cs:3005-3017`), et c'est cohérent. Reste un détail : l'historique marque le contexte `AnimationClip` comme modifié (`DocumentInspectorHistory.cs:31-33`), mais le titre de l'onglet ne l'affiche pas (`GetAnimationClipDocumentTitle` sans `DecorateDirtyTitle`, ligne 7493). `rg` ne trouve aucun `IsDirty` lu pour ce contexte, qui est retiré à la fermeture (ligne 3767). C'est sans effet visible.
21. Option `--animation-clip-blend` : confirmée (`EditorAutomationOptions.cs:370`, `GameEditor.cs:9499-9509`). Non lue au-delà.
22. Libellés « Pause » / « Play » (lignes 151, 931) et catégorie « Playback » (ligne 289) : confirmés.
23. Route d'ouverture (`GameEditor.cs` ligne 5404 et 6518) : confirmée. `TryOpenAnimationClipAsset` crée un panneau par asset (clé `AnimationClipAssetDocumentPrefix` + id), puis appelle `LoadAsset`.
24. « Tout avance avec le temps écoulé » : vérifié, voir la fin de la partie 2.

## 5. Rattachements (P21)

- `MorphTarget`, `MorphClip`, `MorphChannelSampler` et `MorphVertexApplicator` déforment des sommets. `MorphVertexApplicator` travaille sur `VertexPositionTextureNormalTangentWeights` (`MorphVertexApplicator.cs:1, 9`). `SkinnedMeshAnimationRuntime` crée et remplit pour eux des `DynamicVertexBuffer` (`SkinnedMeshAnimationRuntime.cs:586-599`). C'est une ressource GPU dans le dossier d'animation : la partie tampon irait mieux avec le rendu des maillages skinnés (S13). Le choix revient à l'auteur.
- `SkinnedMeshAnimationRuntime` implémente `ISkinnedMeshPoseProvider` (namespace de rendu) et fournit `GetVertexBufferOverride` : il est à cheval entre S13 et S14.
- `SkinnedMeshAsset` est écrit comme `.model` par l'import (`EditorAssetImportService.cs:576-597`). `rg` ne trouve aucun chargeur sous `CasaEngine/Framework/Assets/Loaders/` qui le lise : le runtime charge un `SkinnedMesh`, que je n'ai pas lu. Il irait mieux en S13, avec le modèle.
- `AnimationEventAsset` porte `SpriteAssetId` et `TargetPartId`, des champs de la 2D (`AnimationClipAsset.cs:53`). `AnimationEventAssetJsonSerializer` est partagé avec `Animation2dData` (S16).
- `SkeletonDebugVisualizer` dépend de `Line3dRendererComponent` (debug draw) : il reste en S14.

## 6. Limites de lecture

- Non lus : `AnimationAuthoringJsonSerialization` (`SaveBoneTransform`, `LoadMatrix`…), `AnimationEventAssetJsonSerializer`, le reste de `SkinnedMeshComponent.cs` (hors lignes 960-1022 et recherches), `SkinnedMesh`, `GltfRiggedModelReader` (S13), `SkeletalAnimationBlendingDemo`, `AnimationIkDemo`, `SkinnedMeshDemo`, `RigidCharacterDemo`, le projet `SkinnedAnimationSample`, et les cutscenes (`CutsceneActionCoroutineFactory.cs:948`, S22).
- Tests : seule une recherche par `rg` (événement au temps 0, `ClearDirty`). Les 38 fichiers de `CasaEngine.Tests/Animation/` n'ont pas été relus.
- `GameEditor.cs` : seulement les plages citées.
- Le comportement de MonoGame (`Quaternion.Slerp` sur le chemin court, `Matrix.Decompose`) n'est pas vérifié dans ses sources.
- Les appelants ont été cherchés avec `rg` seulement, sans Serena ni CodeGraph. L'absence d'appelant dans `rg` n'est pas une preuve absolue.
- Les effets visuels supposés (D1, D4, D8, D12, D15) n'ont pas été vérifiés en lançant une démo ou l'éditeur, conformément à la consigne.
- La revue S13 est en cours : D22 et X3 en dépendent.

## 7. Décompte

- Défauts (D) : 22 (4 bloquants, 2 majeurs, 13 mineurs, 3 questions)
- Imitations PSX établies (P) : 2
- Hypothèses PSX (H) : 1
- Doublons constatés (X) : 6
- Doublons candidats (C) : 2
- Défauts ajoutés le 2026-12-23, partie 8 (D23 à D27) : 5 (1 majeur, 3 mineurs, 1 question)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.28), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `cc50101d0`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D23 — L'ouverture d'un `.skeletonAnim` depuis le Content Browser échoue sans message
- Gravité : majeur (AGENTS.md §9.10 : « ne jamais avaler une exception en silence » ; §9.7 : signaler les assets invalides avec du contexte)
- Fichier : `CasaEngine.Editor/GameEditor.cs:7585-7624, 4824-4827, 6518-6523`
- Symbole : `GameEditor.TryLoadAnimationClipAsset`, `OnContentBrowserFileOpened`, `TryOpenAnimationClipAsset`
- Preuve :
  - `if (document["skeleton_asset_id"] == null || document["joint_tracks"] == null) { return false; }` (lignes 7597-7600) ;
  - `catch { return false; }` (lignes 7620-7623), sans journal ;
  - `OnContentBrowserFileOpened` fait `TryOpenEditorAsset(item.FullPath);` et ignore le résultat (ligne 4826).
- Faits :
  - Un `.skeletonAnim` illisible, mal formé ou sans l'une des deux clés ne s'ouvre pas au double-clic, et rien ne dit pourquoi.
  - Seul `--open-asset` écrit un avertissement : « Unable to open startup asset '…' (resolved='…') » (`GameEditor.cs:10331`), ou `[Automation] Unable to open asset=…` en automation (ligne 9495). Ni l'un ni l'autre ne donne la cause.
- Hypothèses : aucune.

### D24 — Le delta de root motion ne tient pas compte du retour au début d'une boucle
- Gravité : question (l'effet n'a pas été observé : `Soldier_Walk` donne un delta nul)
- Fichier : `CasaEngine/Framework/Animations/AnimationController.cs:652-664` ; `AnimationClipNode.cs:31-37` ; `CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs:498-504`
- Symbole : `AnimationController.UpdateRootMotionDelta`, `AnimationClipNode.Advance`, `AnimationClipPreviewPanel.Update`
- Preuve :
  - `CurrentRootMotionDelta = new RootMotionDelta(currentRootTransform.Translation - previousRootTransform.Translation, rotationDelta);` : c'est la différence de deux poses échantillonnées ;
  - le nœud ramène le temps dans la période : `nextTimeSeconds %= Clip.LoopPeriodSeconds;` ;
  - l'aperçu ajoute le delta à la position : `LocalPosition += rootMotionDelta.Translation * …`.
- Faits :
  - Aucun code ne traite le passage de la fin au début du cycle. Au pas qui boucle, le delta vaut la position racine du début moins celle de la fin.
  - Le chemin « état » utilise la même fonction (lignes 309, 420, 466, 516).
- Hypothèses : avec « Apply Root Motion » coché et un clip qui avance, le personnage revient d'un coup en arrière à chaque tour. Non vérifié, faute de clip qui avance dans le sample.

### D25 — `SkinnedMeshComponent` relaie `AnimationEventTriggered` sans tenir compte de la politique d'exécution
- Gravité : mineur (incohérent avec `AnimatedSpriteComponent` et avec la doc de `RaiseGameplayNotifications`)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:956-959`
- Symbole : `SkinnedMeshComponent.OnAnimationRuntimeAnimationEventTriggered`
- Preuve :
  - `AnimationEventTriggered?.Invoke(eventKeyframe);` est appelé sans test ;
  - `AnimationFinished` et `AnimationLooped` sont filtrés par `if (RaisesGameplayNotifications)` (lignes 963 et 971) ;
  - `AnimatedSpriteComponent.OnAnimationEventTriggered` filtre aussi ses événements (`AnimatedSpriteComponent.cs:934-940`) ;
  - `GameplayExecutionPolicy.cs:15-22` dit que, dans `EditorLivePreview`, `AnimationEventTriggered` n'appelle pas de code de jeu.
- Faits : dans un monde dont la politique a `RaiseGameplayNotifications = false` (`EditorLivePreview`, `GameplayExecutionPolicy.cs:94`), un gestionnaire d'événement de clip squelettique est quand même appelé.
- Hypothèses : `RunBeginPlay = false` dans ce mode, donc peu de gestionnaires de jeu y sont abonnés. L'effet réel n'a pas été mesuré.

### D26 — Les événements d'un clip joué en couche ne sont jamais déclenchés ; l'événement de `AnimationBlendDemo` ne part jamais
- Gravité : mineur (la démo prévoit un message qui ne peut pas s'afficher)
- Fichier : `CasaEngine/Framework/Animations/AnimationController.cs:698-711`
- Symbole : `AnimationController.ApplyLayers`, `DispatchAnimationEvents`
- Preuve :
  - `DispatchAnimationEvents` n'est appelé qu'avec l'état courant (lignes 301, 458 et 506) ;
  - `ApplyLayers` fait `_sampler.Sample(layer.State.Clip, …)` sans déclencher d'événement ;
  - `AnimationBlendDemo.CreateUpperBodyActionClip` porte `new AnimationEventKeyframe(0.35f, "UpperBody/Peak")` (`AnimationBlendDemo.cs:785-791`), et ce clip n'est passé qu'à `SetAnimationLayer` (`:496-502`).
- Faits :
  - Quel que soit le mode (état ou graphe), un événement porté par un clip de couche n'est jamais déclenché.
  - La doc d'`AnimationFinished` dit « Layers and graphs never signal » (ligne 147) pour les signaux, mais rien ne le dit pour les événements.
  - Le message « Animation event: UpperBody/Peak » de la démo (`:652-655`) ne peut pas s'afficher.
- Hypothèses : l'auteur doit dire si les couches doivent déclencher les événements de leur clip.

### D27 — L'index de début de recalcul de la pose n'est jamais remis à zéro au runtime : la mise à jour partielle de la pose modèle ne sert jamais
- Gravité : mineur (optimisation sans effet, AGENTS.md §9.3)
- Fichier : `CasaEngine/Framework/Animations/SkeletonPoseLocal.cs:78-82, 95-104`
- Symbole : `SkeletonPoseLocal.MarkDirtyFrom`, `ClearDirty`, `SkeletonPoseModel.UpdateFromLocalPose`
- Preuve :
  - `if (!IsDirty || startIndex < DirtyStartIndex) { DirtyStartIndex = startIndex; } IsDirty = true;` ;
  - `rg "\.ClearDirty\(\)"` ne trouve que `AnimationClipSamplerTests.cs:41` et `SkeletonPoseTests.cs:27, 62` ;
  - `UpdateFromLocalPose` part de `localPose.DirtyStartIndex` (`SkeletonPoseModel.cs:62-66`).
- Faits :
  - Après le premier `MarkDirtyFrom(0)` (constructeur, échantillonneur), `DirtyStartIndex` reste 0.
  - Chaque mise à jour, y compris celle qui suit un solveur qui ne touche qu'une jambe, recalcule donc toutes les articulations.
  - Le résultat reste correct.
- Hypothèses : aucune mesure faite.
