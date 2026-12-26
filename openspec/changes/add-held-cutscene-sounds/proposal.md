# Proposal

## Why

Un effet sonore tenu, comme une charge d'énergie, un moteur ou une alarme, joue une fois son attaque, puis boucle sur sa partie stable jusqu'à ce que la scène l'arrête. Unity, Unreal et Godot le font avec des points de boucle dans le son et une référence gardée sur le son qui joue, qu'on arrête avec un fondu.

CasaEngine a les deux moitiés du mécanisme, mais ne les relie pas : la région de boucle n'atteint pas les effets sonores, et une cutscene ne garde aucune référence sur le son qu'elle lance.

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

### Faits vérifiés (`f2f2e6209`)

**Boucle**

- `SoundAsset.LoopStartSample` est lu, borné à 0 et documenté « a resident sound ignores it » (`CasaEngine/Framework/Audio/SoundAsset.cs`). `SoundAsset.CreateVoiceParameters` ne transmet que `IsLooped`.
- Le lecteur de musique l'applique, sur ses deux chemins de remplissage. Une valeur au-delà des données donne un avertissement et une boucle sur tout le fichier (`CasaEngine/Framework/Audio/Streaming/MusicPlayer.cs`, `ResolveLoopStart`).
- Le mixeur logiciel joue déjà une région : le début est joué une fois, puis la voix reste dans `[LoopStart, LoopEnd[` (`CasaEngine/Framework/Audio/Software/SoftwareMixer.cs`, `ApplyLoopRegion`). `AudioVoiceParameters.WithLoopRegion` la demande, et `CasaEngine.Tests/Audio/AudioServiceLoopRegionTests.cs` la couvre. Aucun code du moteur ne l'appelle hors des tests.
- Le backend MonoGame, repli quand la sortie logicielle ne s'ouvre pas, ignore la région et boucle le son entier (`CasaEngine/Framework/Audio/Backends/MonoGameAudioBackend.cs`).
- La sauvegarde écrit `loop_start_sample` seulement s'il est non nul (`CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`). L'inspecteur n'a pas de ligne pour lui, et la commande distante `sound.set_property` le refuse.
- Un seul `.sound` du dépôt porte la clé, `loop_point_demo.sound`, et il est lu en flux.

**Arrêt**

- `PlaySound` oublie la voix qu'il lance, sauf le temps du suivi d'une entité (`CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`). L'ADR-0161 note « Not done: an action `StopSound`, a named voice id ».
- Une cutscene arrêtée, échouée ou remplacée laisse donc jouer ses sons : l'interruption n'en coupe aucun. `World.Clear` arrête ceux du monde (`AudioService.StopVoicesOwnedBy`) ; un groupe d'exclusion, le vol de voix et la fin du mode Play les coupent aussi. Le suivi d'une entité disparue s'arrête, mais la voix continue à sa dernière position (ADR-0317).
- `AudioService.StopWithFade` arrête déjà une voix avec un fondu en secondes, et une voix périmée est ignorée. `AudioService.Stop` coupe net : le mixeur libère la voix sans rampe.
- `PlayEffect` a le précédent voulu : l'effet appartient à la lecture et s'arrête avec elle (`CutsceneDirector.StopPlayEffects`).

**Pause**

- `GameManager.TimeScale` à 0 fige le monde, pas l'audio. `AudioService.PauseAllExceptBus` et `ResumeAllExceptBus` mettent les voix en pause ; seul le mode Play de l'éditeur les appelle (`EditorPlaySessionController.SetPaused`).
- `PauseAllExceptBus` saute une voix qui n'est pas en lecture, et `Resume` reprend sans regarder la pause du service. Deux raisons de pause ne se cumulent donc pas aujourd'hui.
- Un monde endormi garde ses voix (ADR-0293, point O2).
- Un directeur piloté par le jeu ignore l'échelle de temps et ne sait pas si son horloge est tenue ou seulement lente.

**Flux**

- `AudioService.PlaySound` refuse un son en flux, avec un message. Seul `PlayMusic` le joue, avec son début de boucle.

## What Changes

- **Boucle d'un effet sonore** : un son bouclé, gardé en mémoire, joue son début une fois, puis boucle de `loop_start_sample` à la fin de ses données. La clé existe déjà.
- **Son tenu** : `PlaySound` reçoit une clé facultative `name`. Un son nommé appartient à sa lecture : il s'arrête avec elle, avec son entité et avec son monde, et se met en pause avec le temps du monde.
- **Action `StopSound`** : arrête les sons tenus d'un nom, avec un fondu facultatif en secondes.
- **Éditeur** : ligne « Loop start » du son, commandes distantes, édition de `name` et de `StopSound`, timeline, aperçu.
- **Exemple, documentation et ADR-0419** (`Proposed`).

**Changement de comportement** : un `.sound` bouclé, gardé en mémoire, qui porte déjà un `loop_start_sample` non nul bouclait sur tout le fichier ; il bouclera sur sa région. Aucun fichier du dépôt n'est dans ce cas. Rien d'autre ne change sans `name`.

### Hors périmètre

- Une fin de boucle distincte de la fin des données, et une queue jouée après la boucle.
- Un son en flux lancé par `PlaySound`.
- La pause automatique de tous les sons du jeu quand l'échelle de temps vaut 0.
- La lecture des points de boucle écrits dans le fichier wav.
- La région de boucle sur le backend de repli.
- L'arrêt par nom d'un son lancé par un `SoundEmitterComponent`, un écran ou un effet.

## Capabilities

### New Capabilities

- `sound-playback` : région de boucle d'un effet sonore et son réglage dans l'éditeur.

### Modified Capabilities

- `cutscene-actions` : `PlaySound.name`, vie d'un son tenu, action `StopSound`.

## Impact

- **Runtime** : `CasaEngine/Framework/Audio/AudioService.cs`, `SoundAsset.cs` (documentation), `CutsceneDirector.cs`, `WorldRuntimeSystems.cs`, `World.cs`.
- **Cutscenes** : `PlaySoundCutsceneActionData.cs`, nouvelle classe `StopSoundCutsceneActionData`, `CutsceneActionTypes.cs`, sérialiseur, validateur, fabrique de coroutines.
- **Éditeur** : `SoundAssetInspectorPanel.cs`, `EditorRemoteSoundCommands.cs`, catalogue, propriétés, durée, résumé, timeline et document des cutscenes.
- **Tests** : `CasaEngine.Tests/Audio/`, `Cutscenes/`, `Editor/`, `EditorServices/Cutscenes/`.
- Aucune nouvelle dépendance.

## Documentation Impact

- **Engine** : `docs/engine/audio.md`, `audio-system.md`, `cutscenes.md`, `cutscene_commandes_sequentielles_async_coroutine.md`.
- **Editor** : `docs/editor/audio-editor.md`, qui dit aujourd'hui que le début de boucle n'a pas de ligne, et `cutscene-editor.md`.
- **Architecture** : `docs/architecture/audio.md`, `cutscenes.md`.
- **Tutorials** : aucun ; les guides portent l'exemple.
- **ADR** : ADR-0419, `Proposed`, qui amende les ADR 0074, 0161, 0293 et 0317 ; leur ligne de statut le dit, et l'index.
- **Screenshots** : aucune nouvelle ; une capture existante de l'inspecteur du son se refait si la ligne ajoutée la rend fausse.
- **Examples** : `Projects/CutsceneAudioLifetimeSample`.
- **Documentation validation** : `python -I Tools/check_docs.py --strict` ; lignes « S20 — Audio » et « S22 — Cutscenes » de `docs/documentation-coverage.md`.
