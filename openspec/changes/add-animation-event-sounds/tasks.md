# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée `chantier/animation-sound-events`, créée depuis `main` (`59e3f0065`). Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.

Préalable rempli le 2026-12-23 : les questions Q1 à Q12 de `design.md` ont une réponse de l'auteur (toutes les recommandations acceptées), et ce changement est approuvé et lancé.

## 1. Caractérisation et données

- [x] ✅ 1.1 Écrire des tests de caractérisation du franchissement actuel, sans changer le code : événement à l'instant 0 d'un clip qui boucle, événement à la durée exacte, lecture arrière d'un état qui boucle qui franchit un tour, cross-fade (événement du clip cible non signalé, signalé au tour suivant), graphe (rien), `Seek` (rien). Un comportement qui contredit `design.md` (Context) ou la spec arrête la tâche en ⚠️ avec la question.

  Validation : nouveaux tests dans `CasaEngine.Tests/Animation/AnimationControllerTests.cs` verts ; build `CasaEngine.MonoGame.sln`.

  Résultat : 8 tests de caractérisation verts (47 tests du fichier verts), build `CasaEngine.MonoGame.sln` sans erreur. Constats, conformes au Context de `design.md` : un événement à l'instant 0 n'est jamais signalé ; en lecture arrière, un état qui boucle et franchit un tour signale les intervalles « avant » (`(0,2 ; 1]` puis `(0 ; 0,9]`), pas les événements franchis en arrière ; un état sans franchissement de tour ne signale rien en arrière.

- [x] ✅ 1.2 Ajouter `AnimationEventSound` et la propriété `Sound` (en `init`, null par défaut) à `AnimationEventKeyframe` et à `AnimationEventAsset` ; lire et écrire la clé `sound` dans `AnimationEventAssetJsonSerializer` (clés par défaut non écrites, erreurs de format par clé) ; recopier `Sound` dans `AnimationAssetDataConverter` (deux sens), `AnimationClipCompressor`, `AnimationClip.WithLoopPeriod` et `RetargetProcessor` (os résolu par nom dans le squelette cible) ; validation au chargement (D4, exigence « Validation du son d'un événement »).

  Validation : tests d'aller-retour d'un `.skeletonAnim` avec et sans `sound` (fichier sans `sound` réécrit à l'identique), refus de chaque cas invalide avec un message qui nomme clip, événement et clé, compression et reciblage qui gardent le son ; tests existants de `CasaEngine.Tests/Animation/` verts ; build `CasaEngine.MonoGame.sln`.

  Résultat : `AnimationEventSoundDataTests` (19 cas) et les 431 tests de `CasaEngine.Tests/Animation/` verts ; build `CasaEngine.MonoGame.sln` sans erreur. Les erreurs de format (`sound` non objet, id illisible, types faux) sont levées à la lecture du fichier ; id vide, volume négatif ou non fini et os inconnu à la création du clip. Le reciblage passe par la correspondance du profil (voir D3).

- [x] ✅ 1.3 Acquérir les `.sound` d'un `.skeletonAnim` dans `AnimationClipLoader` et les rendre avec le clip (comme `HoldSkeleton`) ; ajouter `AudioService.PreloadSound(SoundAsset)` (fichier principal et variantes, par le fournisseur de clips) si Q6 est acceptée ; rédiger l'ADR-0362 et l'inscrire dans `docs/decisions/README.md`.

  Validation : test de détention (le `.sound` est rendu quand le dernier détenteur du clip le rend) ; test de `PreloadSound` (fichiers chargés avant la première lecture, aucune exception sans fournisseur) ; `bash Tools/check-docs.sh --strict` ; build `CasaEngine.MonoGame.sln`.

  Résultat : `AnimationEventSoundLoaderTests` (détention, `.sound` introuvable, clip refusé qui rend son `.sound`) et `AudioServicePreloadSoundTests` verts ; ADR-0362 au statut Accepted (réponses de l'auteur du 2026-12-23) ; `check-docs --strict` sans violation ; build `CasaEngine.MonoGame.sln` sans erreur.

## 2. Lecture du son

- [ ] 🧪 2.1 Ajouter le joueur interne du `SkinnedMeshComponent` (D6 à D8, D11) : file à capacité fixe, sons joués après le rafraîchissement de la pose à la fin de `Update`, `DriveAnimation` et `AdvanceAnimation`, position de l'os ou de la racine (calcul partagé avec la cinématique), suivi, groupe par composant, un son par événement et par groupe et par mise à jour, cas sans son, propriétaire de voix = le monde. Dans l'éditeur 2D, remplacer les reconstructions d'`AnimationEventAsset` champ par champ par des copies qui gardent `Sound`.

  Validation : tests dans `CasaEngine.Tests/Animation/` sur le modèle de `BoneAttachmentTestRig` et de `PlaySoundAtEntityCutsceneActionTests` (service audio de test) :
  - son joué une fois sans abonné, signal toujours reçu par un abonné ;
  - position de l'os de la mise à jour qui franchit l'événement, pas de la précédente ; racine sans `bone` ; `.sound` non spatial ;
  - suivi pendant la voix, arrêt du suivi au retrait de l'entité, voix continuée ;
  - groupe : voix précédente du même composant arrêtée, voix d'un autre composant intacte, casse ignorée ;
  - pas de 3,5 s sur une boucle de 1 s : quatre signaux, un son ;
  - monde sans audio, politique `IsEditorPreview`, composant désactivé : aucun son, aucune exception ;
  - `DriveAnimation` (cinématique sur horloge du jeu) joue le son au bon pas ;
  - aucune allocation dans la boucle de lecture (mesure par `GC.GetAllocatedBytesForCurrentThread`, comme les tests existants du moteur qui le font) ;
  - aller-retour d'un `.anim2d` à `sound` par le sérialiseur de l'éditeur.

  Build des deux solutions, suite complète verte. Mettre à jour `docs/engine/skinned-mesh-animation.md` et `docs/engine/audio-system.md` (son d'événement, groupe par composant, limites : cross-fade, instant 0).

  État : code, tests (`AnimationEventSoundPlaybackTests`, 18 cas) et documentation écrits ; les deux solutions buildent sans erreur. Les tests n'ont pas été lancés : consigne du coordinateur du 2026-12-23 (aucun `dotnet test` tant que `main` du moteur n'a pas reçu le correctif de fuite d'objets USER de l'hôte de test GPU). À lancer après la fusion de `main`, selon les règles de test d'`AGENTS.md` (commit `4deb2aaaf`). Le calcul de la position d'un os est partagé avec la cinématique (`AudioScenePose.GetJointWorldPosition`).

## 3. Événements des clips d'un glTF

- [ ] 🧪 3.1 Lire et écrire la clé `animation_events` de `SkinnedMeshAsset` (non écrite si vide) ; dans `SkinnedMesh.Initialize`, ajouter ces événements aux clips du modèle par nom (D9), acquérir leurs `.sound` et les rendre dans `Dispose` ; erreur qui nomme modèle et clip pour un nom inconnu. Rédiger l'ADR-0363 et l'inscrire dans l'index.

  Validation : tests : `.model` qui ne référence qu'un glTF (rig CPU des tests) dont le clip reçoit un événement et son son ; fusion avec les événements propres d'un `.skeletonAnim` au même instant ; clip inconnu ; `.model` existant réécrit à l'identique ; `bash Tools/check-docs.sh --strict` ; build `CasaEngine.MonoGame.sln`. Documenter la clé dans `docs/engine/skinned-mesh-animation.md` et le partage préexistant du `RiggedModel` entre deux `.model`.

  État : code, tests (`SkinnedMeshAnimationEventsTests`), ADR-0363 (Accepted) et documentation écrits ; les deux solutions buildent sans erreur ; `check-docs --strict` sans violation. Tests non lancés (même consigne que 2.1). Deux `.model` sur la même géométrie : un clip garde les événements du dernier modèle initialisé, sans cumul (`AnimationClip.ModelEventsSource`). Un son invalide dans `animation_events` écrit une erreur et laisse ce clip sans les événements ajoutés, au lieu de refuser le modèle.

## 4. Éditeur

- [ ] 🧪 4.1 Dans le document d'un `.skeletonAnim` (`AnimationClipPreviewPanel`), lister en lecture seule les événements du clip (instant, nom, son, os, suivi, groupe) dans l'inspecteur (D12, Q10).

  Validation : test d'éditeur de la liste (sur le modèle des tests existants du panneau, à repérer avant d'écrire le test) ; build `CasaEngine.Editor.MonoGame.sln` ; ouverture de `Projects/SkinnedAnimationSample/Models/Soldier_Walk.skeletonAnim` dans l'éditeur, capture jointe au rapport. Mettre à jour `docs/editor/` si le document du panneau y est décrit.

  État : catégorie Events en lecture seule (présente seulement si le clip a des événements, pour garder la catégorie Playback seule sinon), test `The_Events_Of_The_Clip_Are_Listed_Read_Only_With_Their_Sound` écrit, `docs/editor/asset-documents.md` mis à jour ; `CasaEngine.Editor.MonoGame.sln` builde sans erreur. Restent, après la fusion de `main` : lancer le test et la capture de l'éditeur (consigne « code et build seulement »).

## 5. Sample

- [ ] 🧪 5.1 Ajouter à `Projects/SkinnedAnimationSample` (Q12) des pas sonores sur `Soldier_Walk` (un `.sound` à deux variantes et une plage de hauteur, `.wav` écrits pour le dépôt), sur l'os de chaque pied, groupe `feet`, et un `.model` qui ne référence que `Soldier.glb` avec un `animation_events`. Mettre à jour le `README.md` du sample.

  Validation : test de données du sample (les assets se chargent sans erreur) ; sample lancé une fois, pas entendus, capture jointe au rapport ; build `CasaEngine.MonoGame.sln`.

  État : `Soldier_Walk` porte `FootstepLeft` (0,3 s, `mixamorig:LeftFoot`) et `FootstepRight` (0,833 s, `mixamorig:RightFoot`), groupe `feet` ; instants mesurés sur le clip (images où chaque pied atteint sa hauteur la plus basse, échantillonnage des clés à 30 Hz par un script local non versionné). `Audio/Footstep.sound` (spatial, deux fichiers synthétisés pour le dépôt, ±0,12 octave, volume 0,75 à 1), `Models/Soldier_GltfClips.model` (glTF seul, `animation_events` sur `Walk`), `AssetInfos.json` et `README.md` mis à jour ; test `SkinnedAnimationSampleSoundDataTests` écrit ; build sans erreur. Le sample est écouté par l'aperçu de la cinématique `Approach` (politique `EditorLivePreview`), puisque l'aperçu du `.skeletonAnim` est muet. Restent, après la fusion de `main` : le test, le lancement et la capture.

## 6. Intégration

- [ ] ⏳ 6.1 Builds des deux solutions, suite de tests complète, `openspec validate --all`, `bash Tools/check-docs.sh --strict`, puis revue indépendante par l'agent `verifier` (AGENTS.md §8) ; verdict rapporté tel quel.

## Workflow follow-up

- Archiver le changement après l'approbation de l'auteur et la vérification des ADR et de la documentation (`adr-and-docs-check`).
- Changements séparés proposés : seuil de poids des événements en mélange (Q4), lecture du son des événements 2D (Q9), écoute et édition des événements 3D dans l'éditeur (Q10).
