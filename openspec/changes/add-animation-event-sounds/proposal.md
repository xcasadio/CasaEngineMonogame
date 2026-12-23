# Proposal

## Why

Demande de l'auteur du 2026-12-23. Un projet qui anime un personnage à squelette veut entendre ses pas, ses coups ou sa voix au bon instant du clip, sans écrire de code de jeu : c'est ce que font l'AnimNotify « Play Sound » d'Unreal, les Animation Events d'Unity (avec un script qui joue le son) et la piste audio de l'`Animation` de Godot. Aujourd'hui, un événement de clip ne porte qu'un nom, et le jeu doit s'abonner pour jouer un son lui-même. Les clips lus directement depuis un glTF n'ont même aucun événement.

Faits vérifiés à `main` = `59e3f0065` :

- Un événement de clip à squelette n'a qu'un instant et un nom : `AnimationEventKeyframe(float TimeSeconds, string EventName)` (`CasaEngine/Framework/Animations/AnimationEventKeyframe.cs:3`), rangé par `AnimationEventTrack` (`AnimationEventTrack.cs:10-39`). L'événement est seulement signalé : `AnimationController.AnimationEventTriggered` (`AnimationController.cs:139`, appelé en `:991`), relayé par `SkinnedMeshAnimationRuntime` (`SkinnedMeshAnimationRuntime.cs:44`, `:688-690`) puis par `SkinnedMeshComponent.AnimationEventTriggered` (`SkinnedMeshComponent.cs:333`, `:1181-1183`). Rien ne joue de son.
- Seuls les clips au format moteur (`.skeletonAnim`, `AnimationClipAsset`) portent des événements : `events` (`AnimationClipAsset.cs:20`, `:85-91`, `:115-125`), convertis en piste par `AnimationAssetDataConverter.CreateAnimationClip` (`AnimationAssetDataConverter.cs:118-129`). Un clip lu depuis un glTF est construit par `RiggedModel.BuildAnimationClip` sans piste d'événements (`RiggedModel.cs:969-1000`).
- Le service audio sait déjà tout ce qu'il faut pour jouer le son : un `.sound` porte des variantes de fichier et des plages aléatoires de hauteur et de volume (`SoundAsset.cs:132-166`), tirées à chaque lecture par `AudioService.VariationRandom` (`AudioService.cs:202-209`, `:705`) ; `PlaySoundAt` joue à une position (`AudioService.cs:681-684`), `SetVoicePosition` déplace la voix (`:1148`), `Stop` et `StopWithFade` l'arrêtent (`:1039`, `:1469`). L'action de cinématique `PlaySound` place déjà un son sur un os et le fait suivre (ADR-0317, `CutsceneActionCoroutineFactory.cs:98-123`, `:1589-1616`).
- Le groupe d'exclusion d'un `.sound` vaut pour tout le service, quel que soit le propriétaire de la voix (ADR-0083, `AudioService.cs:659-661`, `:726-771`) : il ne permet pas « une voix par groupe et par entité ».

## What Changes

- Un événement de clip à squelette peut porter un **son** (clé `sound` optionnelle de l'événement) : un `.sound` (ses variantes et sa hauteur aléatoire viennent du `.sound`), un multiplicateur de volume, un os optionnel (sinon l'origine de l'entité), un suivi optionnel de l'os, un groupe optionnel. Le `SkinnedMeshComponent` le joue lui-même quand l'événement est franchi ; l'événement reste signalé au jeu comme aujourd'hui.
- **Groupe par entité** : un nouveau son d'un groupe coupe le son précédent du même groupe sur la même entité, sans toucher aux autres entités. Le groupe d'exclusion global du `.sound` (ADR-0083) continue de s'appliquer en plus.
- Le son part **après** la mise à jour de la pose, à la position de l'os dans la pose de cette mise à jour ; les sons d'une mise à jour qui franchit plusieurs tours de boucle sont limités (un son par événement et par groupe et par mise à jour). Les règles de franchissement actuelles (boucle, `Seek`, cross-fade) restent celles du signal.
- Les `.sound` cités par les événements sont acquis avec le clip (ou le modèle) qui les cite et rendus avec lui, et leurs fichiers audio sont préchargés quand le composant a un service audio.
- Les **clips d'un glTF** reçoivent des événements depuis l'asset de modèle (`.model`) qui référence le glTF : nouvelle clé optionnelle `animation_events`, rangée par nom de clip, à la manière des métadonnées d'import de clip d'Unity. Le glTF n'est pas modifié.
- Format partagé : l'événement 2D (`.anim2d`) lit et réécrit la même clé `sound` sans la jouer dans ce changement (voir design, Q9).
- Éditeur : le document d'un `.skeletonAnim` liste les événements du clip et leur son, en lecture seule ; l'écoute dans l'aperçu et l'édition sont laissées à un changement séparé (voir design, Q10).
- Aucun changement **BREAKING** : les fichiers existants se lisent, se jouent et se réécrivent comme avant ; l'API publique ne gagne que des membres.

## Capabilities

### New Capabilities

- `skeletal-animation-events` : événements des clips d'animation à squelette (instant, nom, signal au jeu, son joué par le moteur, groupe par entité, sources des événements des clips glTF).

### Modified Capabilities

- `animation2d` : nouvelle exigence « Son d'un événement conservé » : la clé optionnelle `sound` d'un événement `.anim2d` est conservée à l'aller-retour, sans effet sur la lecture 2D.

## Impact

- Runtime (`CasaEngine`) : `Framework/Animations` (`AnimationEventKeyframe`, `AnimationEventTrack`, `AnimationClip`, `AnimationClipCompressor`, `RetargetProcessor`), `Framework/Assets/Animations` (`AnimationClipAsset`, `AnimationEventAssetJsonSerializer`, `AnimationAssetDataConverter`, `SkinnedMeshAsset`), `Framework/Assets/Loaders/AnimationClipLoader.cs`, `Framework/Rendering/Models/SkinnedMesh.cs`, `Framework/Scene/Entities/Components/SkinnedMeshComponent.cs`, `Framework/Audio/AudioService.cs` (préchargement, Q6).
- Éditeur (`CasaEngine.Editor`) : `Controls/AnimationClipPreviewPanel.cs`. Services d'édition : `EditorAssetImportService` n'a pas à changer (l'import écrit des `.skeletonAnim` dont les événements restent vides).
- Tests : `CasaEngine.Tests/Animation/`, `CasaEngine.Tests/Audio/`.
- Sample : `Projects/SkinnedAnimationSample` (pas sonores sur `Soldier_Walk`).
- Documentation : `docs/engine/skinned-mesh-animation.md`, `docs/engine/audio-system.md`, ADR-0408 et ADR-0409.
- Aucune dépendance nouvelle.
