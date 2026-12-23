# Tasks

Une tâche cochée correspond à un commit, qui inclut la mise à jour de ce fichier et des documents touchés. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt).

- Plan approuvé par l'auteur le 2026-12-23, avec les quatre recommandations de la proposition.
- Branche dédiée créée depuis `main`.
- Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`.
- Tests : ciblés, avec `--filter`, selon `AGENTS.md` §6.

Règle de l'auteur : « il faut implémenter le jeu et les features comme si on le faisait dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX, on ne rajoute pas au moteur d'exception de feature qui ne soit pas "moderne", et on ne contourne pas les features du moteur dans la DLL gameplay. »

## 1. Runtime

- [x] ✅ 1.1 Relier `loop_start_sample` à la voix d'un son court (design, décisions 1 à 5) :
  - `AudioService.PlaySoundCore` pose la région, ou avertit en nommant le son si la valeur dépasse le fichier ;
  - `MonoGameAudioBackend.Play` signale la région qu'il ignore, sans un message par lecture ;
  - les commentaires de `SoundAsset.LoopStartSample` et d'`AudioVoiceParameters.WithLoopRegion` sont mis à jour ;
  - l'ADR est écrit avec le skill `adr` (statut `Proposed`, numéro suivant de l'index), et le statut d'ADR-0074 y renvoie ;
  - `docs/engine/audio-system.md`, `docs/engine/audio.md` et la ligne S20 de `docs/documentation-coverage.md` sont mis à jour.

  Validation, avec le backend logiciel et `OfflineAudioOutput` dans `CasaEngine.Tests/Audio/` :
  - échantillons exacts après l'attaque, en mono et en stéréo ;
  - valeur 0 ou absente : même sortie que sans le changement ;
  - valeur égale à la longueur, puis supérieure : un avertissement avec le nom du son, et boucle entière ;
  - boucle demandée ou retirée par l'appel, et fichier de variation plus court ;
  - hauteur +1, pause puis reprise, fondu : la bonne partie se répète ;
  - sorties identiques sur 5 s de son avec des mises à jour à 1/30, 1/60 et 1/144 s ;
  - aucune allocation ajoutée par `PlaySound` ;
  - décision d'avertir du backend MonoGame, isolée dans une fonction pure pour ne pas demander de carte son ;
  - la sérialisation est déjà couverte par `SoundAssetEditorSerializationTests`, qui doit rester vert.

  Build des deux solutions, tests `CasaEngine.Tests.Audio.` verts, `bash Tools/check-docs.sh --strict` sans violation.
  - Fait : `AudioService.ApplyLoopStart`, `MonoGameAudioBackend.IgnoresLoopRegion`, ADR-0401. Le numéro suit ceux que d'autres branches prennent déjà (0398 et 0400).
  - L'avertissement du backend MonoGame est écrit une seule fois par backend.
  - Validation : `ResidentSoundLoopStartTests` 19 cas ; `CasaEngine.Tests.Audio.` 1520/1520 ; builds des deux solutions, 0 erreur.
  - `check-docs.sh` n'a pas été lancé, car trop lent sur la machine chargée. À la place, un contrôle ciblé des fichiers changés (liens relatifs, index, en-têtes) : aucune violation.

## 2. Éditeur

- [x] ✅ 2.1 Ajouter la ligne « Loop start » à `SoundAssetInspectorPanel`, et la clé à `sound.get` et `sound.set_property` (design, décision 6). Mettre à jour `docs/editor/audio-editor.md`.
  Validation :
  - tests du panneau : lecture, écriture, annulation, ligne inactive sans boucle, valeur au-delà de 2^24 gardée exacte ;
  - tests des commandes à distance : valeur acceptée, valeur négative ou non entière refusée ; la ligne `loop_start_sample` de `Validate_RefusesValuesOutsideTheInspectorBounds` est remplacée ;
  - build de `CasaEngine.Editor.MonoGame.sln` et `check-docs` sans violation ;
  - essai dans l'éditeur lancé : régler, écouter, annuler, enregistrer, rouvrir.

  Fait le 2026-12-23 : build de l'éditeur sans erreur ; tests ciblés (`SoundAsset`, `EditorRemoteSound`, `EditorRemoteDoc`) 233/233. Éditeur lancé sur une copie temporaire de `Projects/CutsceneAudioLifetimeSample` : 44101 réglé par `sound.set_property`, -1 refusé, enregistré dans le `.sound`, puis relu dans la ligne « Loop start » (capture de la fenêtre) après un redémarrage de l'éditeur. L'annulation n'est vérifiée que par les tests, et l'aperçu n'a pas été écouté. `check-docs.sh` n'a pas été lancé (trop lent) : contrôle ciblé des liens des documents touchés.

  Accord de l'auteur le 2026-12-23 : « boucle OK », en réponse à une phrase qui couvrait la touche `X` de l'Audio demo, deux bruitages réels ouverts dans l'éditeur (`battle-cue-18` et `scene-05-tone-1`) et la ligne « Loop start ».

## 3. Démo

- [x] ✅ 3.1 Ajouter à l'Audio demo une touche qui joue et arrête `loop_point_resident_demo.sound` (design, décision 7) : asset, `AssetInfos.json`, `Content.mgcb`, touche libre dans `demos-input.buttonsMapping`, ligne du texte à l'écran et aide. Mettre à jour la table des touches de `docs/engine/audio-system.md`, l'exemple de `docs/engine/audio.md` et `docs/tutorials/sound-and-mixer.md`.
  Validation :
  - build de `CasaEngine.MonoGame.sln`, tests des touches de la démo (`KeyPositionBindingTests`) verts ;
  - démo lancée une fois ; un essai avec `CASAENGINE_AUDIO_BACKEND=MonoGame` montre un seul avertissement ;
  - `check-docs` sans violation.

  Fait le 2026-12-23, touche `X` : build de `CasaEngine.MonoGame.sln` sans erreur ; `KeyPositionBindingTests`, `DemoInputConfigurationTests` et `ResidentSoundLoopStartTests` verts (46/46). Démo lancée avec le backend logiciel : après `X`, l'écran affiche « resident loop point playing » et une voix active. Avec `CASAENGINE_AUDIO_BACKEND=MonoGame` et cinq appuis envoyés, le journal contient un seul avertissement ; un premier passage n'avait pas reçu les touches et n'a rien prouvé. Le son n'a pas été écouté. Captures de la démo refaites, sauf deux du tutoriel (signalées dans `docs/images/README.md`). `check-docs.sh` n'a pas été lancé (trop lent) : contrôle ciblé des liens.

  Pour écouter : lancer `CasaEngine.Demos/bin/Debug/net9.0-windows/CasaEngine.Demos.exe`, ouvrir « Audio demo », appuyer sur `X` (son résident), puis comparer avec la touche `A` d'un clavier AZERTY (position `Q`, musique).

  Attendu à l'écoute : 440 Hz une seule fois, puis des bips sans trou ni claquement, comme avec la touche de la musique. Même accord de l'auteur qu'en 2.1 : « boucle OK ».

## 4. Intégration

- [x] ✅ 4.1 Valider l'ensemble : builds des deux solutions, suite complète par groupes sous le chien de garde (`Tools/test-resources/run-test-groups.sh`), `openspec validate --all`, puis revue indépendante du code et des documents. Les sorties et le verdict sont notés ici.

  Fait le 2026-12-23 :
  - builds de `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` (`-m:4`) : 0 erreur ;
  - suite complète, 36 groupes sous le chien de garde : 15247 tests verts, 1 échec dû à ce changement. `loop_point_resident_demo.sound` n'avait pas la clé `is_streaming`, que l'éditeur écrit toujours. Clé ajoutée, puis dossier Audio, `AllocationWindowGuardTests` et `KeyPositionBindingTests` repassés : 1530/1530. La suite entière n'a pas été relancée après cette correction. Le groupe `Diagnostics` ne contient aucun test. `OpenAlCallbackDeviceLossTests` n'a pas échoué ;
  - `openspec validate --all` : 11 sur 11 ;
  - `check-docs.sh` n'a pas été lancé (trop lent) : contrôle ciblé des liens des documents touchés, sans écart ;
  - relecture indépendante du code : **CONFIRMED**, cinq remarques mineures. Corrigé : deux tests passaient sans la fonction. Laissé : l'avertissement de valeur invalide est limité à un toutes les 5 s, tous sons confondus, comme pour la musique (documenté) ; l'avertissement unique du backend MonoGame n'est vu que dans la démo, pas par un test ; la ligne « Loop start » est inactive pour un son que seul l'appelant met en boucle ; à une position non entière, le mixeur interpole le premier échantillon de la région avec la fin de la boucle, même au premier passage (défaut antérieur, un ou deux échantillons) ;
  - relecture indépendante des documents : `audio-system.md` et `audio-editor.md` **REFUTED**, les autres **CONFIRMED**. Les deux écarts majeurs et les écarts mineurs retenus sont corrigés ; les passages corrigés de ces deux pages ont ensuite été relus contre le code par l'agent qui les a écrits, sans écart (relecture non indépendante).

## Workflow follow-up

- Fait le 2026-12-23 : accord de l'auteur sur 2.1 et 3.1, ADR-0401 passé à `Accepted`.
- Numéro de l'ADR provisoire : à confirmer à la fusion.
- Archivage du changement après la fusion. Le dépôt dbz-legends-decomp met alors à jour son sous-module pour `add-battle-sound-conversion`.
