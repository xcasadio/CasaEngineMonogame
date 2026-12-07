# Plan agent IA — Son des vidéos MDEC, l'image calée sur le son

Plan d'exécution d'une évolution du lecteur vidéo : jouer la section audio du conteneur `.mdecvideo`, que le moteur réserve
et valide sans la jouer (ADR-0128), et caler l'image sur l'horloge du son. Les décisions D1 → D5 ci-dessous ont été
arbitrées avec l'auteur le 2026-11-30 : **ce plan les applique, il ne les rediscute pas**.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Une vidéo dont le conteneur a une section audio joue son son. Sur le backend audio logiciel, celui par défaut, l'image suit le
nombre d'échantillons réellement joués. Sinon, l'image garde sa cadence d'aujourd'hui.

Le jeu qui affiche la vidéo peut régler le bus du son, son volume et un fondu. Les conteneurs sans section audio se
comportent exactement comme aujourd'hui.

Le chantier livre :
- une capacité audio qui donne la position jouée d'une voix en flux ;
- la lecture d'un WAV logé dans un autre fichier ;
- le son et l'horloge dans `MdecVideoPlayer` ;
- le branchement des deux hôtes, `MGVideo` par `CasaUIAssetProvider` (avec un accesseur additif dans MGUI, P9) et `VideoSpriteComponent` ;
- un sample avec du son, des tests, un ADR et la documentation.

## État vérifié du dépôt (2026-11-30)

- **Base.** La branche `chantier/video-sound` part de `main` = `0a10c327` (D1).
  - Elle est dans le worktree `D:\development\repo\CasaEngineMonogame-spu-reverb`.
  - MGUI y est à `2f9773d0`, égal à `develop`.
- **Le conteneur.**
  - En-tête de 32 octets ; `AudioOffset` u32 en 24, `AudioLength` u32 en 28.
  - La section audio est validée comme des bornes seulement : `MdecVideoAsset.cs:9,152-164,204-207`.
  - Elle est exposée par `AudioOffset`, `AudioLength` et `HasAudio`, que seul le code de test lit : `MdecVideoAsset.cs:42-43,59-65`.
  - La doc dit « It is not played » (`docs/engine/video.md:287`) et, dans les limites, « No sound… needs a playback position that the audio voices do not expose » (`video.md:344`).
  - ADR-0128 (`:11,19,33`), ADR-0130 (`:42`) et ADR-0132 (`:35`) reportent le son.
- **Le lecteur.** `MdecVideoPlayer : IUIVideo`, constructeur `(GraphicsDevice, MdecVideoAsset, Action<MdecVideoPlayer>)`, sans audio (`MdecVideoPlayer.cs:47-79`).
  - **Son horloge** est la somme des `TimeSpan` reçus par `Advance`. Image = ⌊ticks × num / (den × TicksPerSecond)⌋ ; fin à `_endTicks` ; une image en retard est sautée (`:19-24,37-39,105-126`).
  - **Ses commandes.** `Restart` revient à l'image 0 ; il n'y a ni pause, ni arrêt, ni boucle (`:85-97,128-183`).
  - **Sans allocation** après construction, ce que garde `MdecVideoPlayerTests.cs:227-245`.
- **`IUIVideo` (MGUI)** n'a que `Advance`, `Restart`, `CurrentImage`, `CurrentSourceRect` et `IsEnded` (`MGUI/MGUI.Shared/Assets/IUIVideo.cs:5-31`).
  - MGUI ADR-0039 : « The host owns decoding, pixels, sound and the clock » ; un hôte qui joue un son l'arrête à `Ended` ou `Skipped` (`MGUI/docs/decisions/0039-…md:18,40,44`).
  - `MGVideo.Skip()` ne prévient pas le lecteur (`MGVideo.cs:131-157`).
  - `MGVideo` avance avec le temps de jeu non mis à l'échelle (`CasaDesktopRuntime.cs:98-105`).
- **Les hôtes.**
  - **`CasaUIAssetProvider.TryCreateVideo`** crée un lecteur par élément `MGVideo` et n'a pas de référence audio (`CasaUIAssetProvider.cs:244-314`).
  - **`DataDrivenScreen`** appelle `MGVideo.Skip()` dans `SkipVideos` et libère ses vidéos dans `Dispose` (`DataDrivenScreen.cs:224-311`).
  - **`VideoSpriteComponent`** crée son lecteur (`:94-164`) et avance avec le temps de jeu mis à l'échelle (`:209-214`). Son `Stop()` ne prévient pas le lecteur (`:199-203`).
- **L'audio.**
  - **`IAudioBackend`** n'expose aucune position de voix (`IAudioBackend.cs:56-83`).
  - **Le mixeur logiciel** publie, par voix en flux, un compte de tampons consommés : `SoftwareMixer.GetConsumedBufferCount`, valeur 64 bits `Volatile` (génération << 32 | compte). Un tampon y compte quand sa dernière trame entre dans la fenêtre d'interpolation, deux trames avant l'audible (`SoftwareMixer.cs:39-46,85-86,901-916`).
  - **Le mixeur logiciel, flux.** Une voix en sous-alimentation rend du silence et reste en lecture (`:46`). Une voix en pause ne tire plus de trames (`:1114-1119`).
  - **`MusicPlayer.Play(SoundAsset, …)`** est la seule entrée de haut niveau pour un flux. Il ouvre un fichier entier par l'identifiant d'asset (`MusicPlayer.cs:80-153` ; `IAudioClipProvider.cs:16`). `GetPosition` donne la position remise à la voix, en avance d'environ 2 s sur l'audible (`MusicPlayer.cs:250-261`, ADR-0073).
  - **`WavStreamReader(Stream, bool)`** lit l'en-tête depuis la position 0 du flux et cherche en absolu. Il n'accepte que le PCM 16 bits, mono ou stéréo, de fréquence positive (`WavStreamReader.cs:29-46,51-88,130-215`).
  - Aucune classe de flux qui fenêtre une plage d'un autre flux n'existe (recherche dans le worktree).
- **Les fréquences.** Le backend logiciel, par défaut (ADR-0055), accepte toute fréquence positive et rééchantillonne (`SoftwareAudioBackend.cs:370-386`). Le backend MonoGame accepte de 8 000 à 48 000 Hz (`MonoGameAudioBackend.cs:27-30,257-262`).
- **Les bus par défaut** sont Master, Music (« Background music and ambiences (streamed) »), Sfx, Voice, Ui et Editor (`AudioBusNames.cs:81-111`). Une voix porte un propriétaire, et un nettoyage de monde arrête les voix du monde (`AudioService.cs:1400-1413`, `World.cs:174`).
- **Les tests et samples existants.**
  - Côté audio : `FakeAudioBackend`, `WavBuilder` et `FakeAudioClipProvider` (`CasaEngine.Tests/Audio/`).
  - Côté vidéo : `MdecTestContainerWriter.Write(…, byte[]? audio)` sait déjà poser une section audio (`CasaEngine.Tests/Video/`).
  - Les samples `Projects/VideoSample`, `VideoSpriteSample` et `VideoSpriteExitSample` partagent `Videos/clip.mdecvideo`, sans son. Ce clip est produit par `CasaEngine.Tests/Video/VideoSampleClip.cs` et vérifié octet par octet par trois tests de données.
- **Numéros.** Le prochain ADR libre sur `main` et sur toutes les branches locales est ADR-0161. (Numéro d'avant la renumérotation du 2026-12-04 : ADR-0161 est devenue ADR-0264.)

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | La branche part de `main` (`0a10c327`), qui contient la correction de la réverbe (réponse de l'auteur à A-15 du projet). |
| D2 | Le bus du son est choisi par l'appelant ; sans choix, Music. |
| D3 | Le volume du son pendant la vidéo est piloté par le jeu qui l'affiche. Le moteur offre un volume et un fondu sur le son d'une vidéo, génériques ; le pilotage reste hors du moteur. |
| D4 | Quand le son ne peut pas servir d'horloge, l'image garde la cadence des images. Le son joue quand même s'il le peut, sans synchronisation. Cela couvre : pas de section audio, pas de périphérique, voix refusée, WAV invalide, ou backend sans position (MonoGame). Seul le backend logiciel donne la synchronisation exacte. |
| D5 | Le moteur joue la section audio du conteneur (demande de l'auteur du 2026-11-30). |

## Points à valider

| Réf | Proposition |
|---|---|
| P1 | **Une capacité audio facultative, sur le modèle d'ADR-0056.** Une interface `IAudioStreamPositionBackend` donne le nombre de trames source tirées d'une voix en flux depuis son démarrage. Le backend logiciel l'implémente : le mixeur publie un compte 64 bits `Volatile` par voix, comme les tampons consommés. Il est en avance de deux trames sur l'audible, par la fenêtre d'interpolation, et ne retire pas la latence du périphérique (22 à 32 ms mesurées, `audio-system.md`) : bien moins d'une image à 15 i/s. `AudioService` l'expose et rend « pas de position » quand le backend ne l'a pas. MonoGame ne l'implémente pas (D4). `FakeAudioBackend` l'implémente pour les tests. |
| P2 | **Un WAV logé dans un fichier.** Une classe de flux en lecture seule fenêtre `[offset, offset + longueur)` d'un flux : la position 0 est le début de la plage, `Length` sa longueur, et la recherche reste dans la fenêtre. `WavStreamReader` la lit sans changement. Le WAV est validé à la création du son, pas au chargement de l'asset : un conteneur actuel dont la section n'est pas un WAV se charge toujours. Un WAV invalide est journalisé une fois, et l'image garde sa cadence (D4). |
| P3 | **Le flux du son passe par `MusicPlayer`.** <ul><li>**Une surcharge additive** `MusicPlayer.Play(WavStreamReader reader, string busName, object owner, bool start)` réutilise le travailleur de flux, la file et les commandes de piste (`Stop`, `Pause`, `Resume`, `FadeVolume`).</li><li>**Démarrage différé.** Avec `start: false`, la voix est créée et sa file remplie, mais elle n'est pas démarrée : le chemin existant appelle `StartVoice` tout de suite (`MusicPlayer.cs:106-145`). Une nouvelle `MusicPlayer.Start(track)` la démarre ensuite.</li><li>**Position.** Une nouvelle `MusicPlayer.GetPlayedFrames(track)` lit P1.</li><li>Sans boucle.</li></ul> |
| P4 | **Le lecteur.** `MdecVideoPlayer` reçoit en option un `AudioService` et un nom de bus, par un nouveau constructeur ; l'ancien reste. Avec une section audio, il crée la piste à la construction sans la démarrer (`start: false`, P3), et la démarre au premier `Advance` de temps positif. Un `VideoSpriteComponent` crée son lecteur à l'initialisation du monde (`VideoSpriteComponent.cs:94-104,144`), mais ne l'avance qu'après `Play()` : le son part donc avec le film, pas au chargement. Ensuite : <ul><li>**Horloge.** Tant que la piste donne une position, l'image vaut ⌊trames jouées × num / (fréquence × den)⌋, et le `TimeSpan` d'`Advance` ne sert qu'en repli (D4).</li><li>**Son plus court que l'image.** L'horloge continue en temps d'`Advance` depuis la dernière position.</li><li>**Fin de l'image.** Le lecteur passe `IsEnded` et arrête le son. La fin d'un son plus long est coupée ; le fondu reste au jeu (D3).</li><li>**Commandes.** `Restart` relance le son du début, `Dispose` l'arrête. De nouveaux membres publics sur `MdecVideoPlayer` seulement, `IUIVideo` restant inchangé : `HasSound`, `IsSoundClock`, `SoundVolume` (get/set), `FadeSoundVolume(target, seconds)`, `StopSound()`, `PauseSound()`, `ResumeSound()`.</li><li>**Sans allocation** dans `Advance`.</li></ul> |
| P5 | **Les hôtes** (MGUI ADR-0039 : le son est à l'hôte). <ul><li>**Le câblage de l'audio vers le fournisseur.** `CasaUIAssetProvider` n'a pas de paramètre audio (`CasaUIAssetProvider.cs:71-79`) ; il est construit depuis `CasaMonoGameBackendOptions` (`CasaRuntimeBackendServices.cs:33`), que `UIRoot` remplit avec le seul `AssetContentManager` (`UIRoot.cs:83-84`). Les options gagnent un `Func<AudioService> AudioServiceResolver`, que `UIRoot` remplit avec le service du jeu (`game.AudioSystemComponent?.Service`). Le fournisseur le résout à chaque création de lecteur, hors chemin chaud, parce que le service peut ne pas encore exister à la création d'`UIRoot`. Sans service, le lecteur est muet, sans erreur.</li><li>**Le fournisseur** passe ce service et le bus Music (D2 : le XAML de `MGVideo` n'a pas de bus, le bus d'un `MGVideo` reste Music).</li><li>**Le lecteur d'un élément `Video`** s'atteint par l'accesseur de P9 : `mgVideo.Video as MdecVideoPlayer`. Un jeu y règle le volume et le fondu (D3).</li><li>**`DataDrivenScreen.SkipVideos`**, après `MGVideo.Skip()`, arrête le son du lecteur de chaque vidéo sautée par ce même accesseur, comme ADR-0039 le demande à l'hôte. `Dispose` l'arrête par celui du lecteur.</li><li>**`VideoSpriteComponent`** gagne une propriété `SoundBus`, champ sérialisé additif `sound_bus`, Music par défaut. `Stop()` arrête le son. Un temps mis à l'échelle nul met le son en pause ; il reprend au premier temps positif.</li><li>**Le propriétaire de la voix** est l'hôte, pour que le nettoyage d'un monde arrête le son.</li></ul> |
| P6 | **Sample.** Le clip partagé des samples vidéo garde ses images et reçoit une section audio : une tonalité synthétique courte, avec un repère par seconde. Le générateur `VideoSampleClip` et les trois tests de données sont mis à jour. L'écoute est confiée à l'auteur (🧪), l'agent ne lançant pas de fenêtre. |
| P7 | **Documentation.** <ul><li>ADR-0264, « a video plays the sound of its container and follows its clock », qui complète ADR-0128, ADR-0130 et ADR-0132.</li><li>`docs/engine/video.md` (§2, lecteur, limites) et `docs/engine/audio-system.md` (capacité de position, `MusicPlayer.Play` par lecteur).</li></ul> |
| P9 | **Un seul ajout dans MGUI, additif : `public IUIVideo Video => _Video;` sur `MGVideo`.** <ul><li>**Pourquoi.** Le lecteur y est dans un champ privé sans accesseur (`MGVideo.cs:16`), et `DataDrivenScreen` ne tient que des `MGVideo` (`DataDrivenScreen.cs:68`). Sans cet accès, ni l'arrêt du son au saut ni le volume d'un `MGVideo` ne sont possibles.</li><li>**Les règles de MGUI.** Sous-module MGUI, branche `chantier/video-accessor` depuis `develop` (`2f9773d0`), un test dans `MGUI.Tests`, et MGUI ADR-0040, numéro libre sur toutes les branches. Le pointeur MGUI du moteur est mis à jour dans le commit de T2.1b.</li><li>C'est la seule exception à « pas de changement de MGUI ».</li></ul> |
| P8 | **Aperçu de cutscene de l'éditeur, hors périmètre** (ADR-0142). Le lecteur y jouerait son son par l'`AudioService` que l'hôte lui passe. Le comportement muet ou prêté de l'aperçu n'est pas revu ici et va dans les points ouverts. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/video-sound`**, créée depuis `main` (D1) dans le worktree `D:\development\repo\CasaEngineMonogame-spu-reverb`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build** (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`) et **tests** (`dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`) avant tout ✅.
- **Ne jamais indexer** les modifications préexistantes : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, messages de commit, `docs/` et ADR en anglais.
- **Rappel moteur.** `Advance`, `Update` et `Draw` sont des chemins chauds : pas d'allocation, de LINQ ni de closure. La sérialisation est additive. Le runtime ne dépend pas de l'éditeur. Les membres du backend logiciel s'appellent du thread du jeu, et le mixeur publie vers lui sans verrou.
- **Nommage.** Aucun fichier, ADR ou message ne nomme un jeu ni le projet qui utilise le moteur.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- **Build.** Les deux solutions : 0 erreur.
- **Tests.** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` et les tests de MGUI : toutes les suites passent, avec les nouveaux tests. Les tests d'allocation existants du lecteur et du composant restent verts avec le son.
- **Écoute, par l'auteur.**
  - `Projects/VideoSample` et `VideoSpriteSample` jouent la tonalité, chaque repère tombant sur l'image qui lui correspond.
  - Le jeu qui a demandé ce chantier joue le son de son film.

---

## Phase 1 — Position jouée d'une voix en flux et WAV logé

### ✅ T1.1 — Capacité `IAudioStreamPositionBackend`

- Objectif : connaître le nombre de trames source tirées d'une voix en flux (P1).
- Fichiers : `CasaEngine/Framework/Audio/IAudioStreamPositionBackend.cs` (nouveau), `Software/SoftwareMixer.cs`, `Backends/SoftwareAudioBackend.cs`, `AudioService.cs`, `CasaEngine.Tests/Audio/FakeAudioBackend.cs`, nouveaux tests.
- Étapes :
  1. Le mixeur compte, par voix en flux, les trames tirées dans sa fenêtre d'interpolation, remet le compte à zéro à l'acquisition de la voix, et le publie par génération, comme les tampons consommés.
  2. Le backend logiciel implémente l'interface ; `AudioService.TryGetPlayedFrames(voice, out long)` la détecte comme les autres capacités.
  3. Tests :
     - le compte avance du nombre de trames rendues, à la fréquence source, avec une sortie hors ligne ;
     - zéro avant le démarrage ;
     - pas d'avance en pause ;
     - pas d'avance en sous-alimentation ;
     - remise à zéro sur une voix recyclée ;
     - aucune position sur un backend sans la capacité ;
     - pas d'allocation dans le rendu.
- Validation : build des deux solutions ; suite de tests verte.
- Commit : `feat(audio): report the frames a streaming voice has played`

> Note (2026-11-30) : fait.
> - `IAudioStreamPositionBackend.TryGetPlayedFrames(voice, out long)` (nouveau), implémenté par `SoftwareAudioBackend` et `FakeAudioBackend` ; `AudioService.TryGetPlayedFrames(voice, out long)` le détecte par un test de type et rend `false` (et 0) pour un backend sans la capacité (MonoGame, Null), une poignée périmée ou une voix non streamée.
> - Mixeur : `MixerVoice.PulledFrames` compte les trames tirées de la file dans `RenderStreaming` (celles qui entrent dans la fenêtre d'interpolation) ; une seule publication `Volatile` par bloc, `(génération << 32) | compte` comme les tampons consommés ; remise à zéro et publication à `CreateStreaming`. Le compte tient sur 32 bits : il boucle après 2^32 trames (environ 24,8 h à 48 kHz), documenté sur `GetPulledFrameCount`.
> - Valeur observable : à la fréquence de sortie, `N` trames rendues donnent `N + 2` trames tirées (la fenêtre de 4 trames en tire 3 au premier rendu). Le compte n'avance ni avant le démarrage, ni en pause, ni en sous-alimentation.
> - `FakeAudioBackend` gagne `ReportsPlayedFrames` (false : « pas de position ») et `AdvancePlayedFrames(voice, frames)` pour piloter la position dans les tests.
> - Tests ajoutés : `SoftwareMixerPlayedFramesTests` (10) et `AudioServicePlayedFramesTests` (9), dont deux tests sans allocation (rendu avec compte, `TryGetPlayedFrames`).
> - Build : `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln`, 0 erreur, aucun avertissement dans les fichiers touchés. Tests : `CasaEngine.Tests`, 8827 réussis, 0 échec.

### ✅ T1.2 — Flux fenêtré et `MusicPlayer.Play` par lecteur

- Objectif : jouer un WAV logé dans un autre fichier et lire sa position jouée (P2, P3).
- Fichiers : `CasaEngine/Framework/IO/` ou `Audio/Streaming/` (classe de flux fenêtré, emplacement fixé à la lecture des espaces de noms existants), `Streaming/MusicPlayer.cs`, tests.
- Étapes :
  1. Le flux fenêtré en lecture seule (P2), avec ses tests : lecture, recherche, bornes, longueur.
  2. `WavStreamReader` lit un WAV logé derrière des octets quelconques (test avec `WavBuilder`).
  3. `MusicPlayer.Play(WavStreamReader, busName, owner, start)`, `MusicPlayer.Start(track)` et `MusicPlayer.GetPlayedFrames(track)`. La piste n'est jamais en boucle ; le propriétaire et le bus sont ceux donnés.
  4. Tests : une piste créée avec `start: false` a 0 trame jouée et une voix non démarrée sur `FakeAudioBackend` ; elle démarre à `Start` ; le bus et le propriétaire sont ceux donnés.
- Validation : build ; suite de tests verte ; les tests de `MusicPlayer` existants inchangés.
- Commit : `feat(audio): stream a WAV embedded in a file and report its played frames`

> Note (2026-11-30) : fait.
> - `WindowedReadStream` (nouveau, `Framework/Audio/Streaming/`, public) : flux en lecture seule sur `[offset, offset + longueur)` d'un flux lisible et cherchable ; position 0 = début de la plage, `Length` = longueur, recherche bornée au début (un `Seek` avant 0 lève `IOException`, après la fin est permis et la lecture rend 0), la position du flux interne est remise avant chaque lecture, `Read(Span<byte>)` sans allocation, propriétaire du flux interne par défaut. Le constructeur refuse une plage hors du flux interne. `WavStreamReader` le lit sans changement.
> - `MusicPlayer` : `Play(WavStreamReader reader, string busName, object owner, bool start)`, `Start(track)`, `TryGetPlayedFrames(track, out long)` et `GetPlayedFrames(track)` (0 quand il n'y a pas de position). `TryGetPlayedFrames` est ajouté en plus du `GetPlayedFrames` du plan, parce qu'un `long` seul ne distingue pas « pas de position » de « rien joué » (D4, nécessaire à T2.1). Le lecteur passé est la propriété du `MusicPlayer` : il est libéré à la fin de la piste, et aussi quand aucune piste n'a pu démarrer. Piste jamais en boucle, paramètres de voix par défaut. `Start` est sans effet sur une piste déjà démarrée (il ne reprend pas une pause) ou périmée.
> - Refactor local : la mise en place d'une piste de `Play(SoundAsset, ...)` passe par un `AttachTrack` privé partagé, comportement et ordre inchangés ; les tests de `MusicPlayer` existants n'ont pas été modifiés.
> - À savoir pour T2.1 : une piste non bouclée qui a joué jusqu'au bout est libérée par `Update` (voix arrêtée, poignée périmée) : `TryGetPlayedFrames` rend alors `false`, le lecteur vidéo doit donc retenir la dernière position pour le cas « son plus court que l'image ».
> - Tests ajoutés : `WindowedReadStreamTests` (19, dont un test sans allocation et la lecture d'un WAV logé derrière des octets quelconques par `WavStreamReader`) et `MusicPlayerReaderPlayTests` (20, dont un test avec le backend logiciel hors ligne : 0 trame avant `Start`, environ 1102 après 0,1 s de sortie).
> - Build : `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln`, 0 erreur, aucun avertissement dans les fichiers touchés. Tests : `CasaEngine.Tests`, 8866 réussis, 0 échec (un premier passage complet a vu échouer deux tests d'`OpenAlCallbackDeviceLossTests` ; ils sont passés au second passage, cause non investiguée).

## Phase 2 — Le son dans le lecteur vidéo et ses hôtes

### ✅ T2.1 — `MdecVideoPlayer` joue son son et suit son horloge

- Objectif : P4.
- Fichiers : `CasaEngine/Framework/Video/MdecVideoPlayer.cs`, tests dans `CasaEngine.Tests/Video/`.
- Étapes :
  1. Nouveau constructeur avec `AudioService` et bus ; création de la piste depuis la section audio du conteneur (flux fenêtré sur un flux propre au son).
  2. L'horloge : la position jouée quand elle existe, sinon `Advance` (D4). La fin de l'image arrête le son. Un son plus court rend la main au temps d'`Advance`.
  3. `Restart`, `Dispose` et les membres de son de P4.
  4. Tests, avec `FakeAudioBackend` et la capacité P1 :
     - l'image suit les trames jouées, pas le temps reçu ;
     - le repli sans capacité, sans section, avec un WAV invalide, sans service audio ;
     - la fin coupe le son ;
     - `Restart` et `Dispose` ;
     - le volume et le fondu ;
     - un conteneur sans audio identique à aujourd'hui ;
     - aucune allocation dans `Advance` avec le son.
- Validation : build ; suite de tests verte.
- Commit : `feat(video): play the sound of an MDEC container and follow its clock`

> Note (2026-11-30) : fait.
> - `MdecVideoPlayer` : nouveau constructeur `(GraphicsDevice, MdecVideoAsset, AudioService, string soundBus = null, object soundOwner = null, Action<MdecVideoPlayer> disposed = null)` ; l'ancien reste. `soundOwner` est ajouté au plan (P5 veut que l'hôte soit le propriétaire de la voix) ; bus nul ou vide = Music (D2).
> - Le son : avec une section audio et un service, le constructeur ouvre un second flux sur le fichier, le fenêtre (`WindowedReadStream`), le lit par `WavStreamReader` et crée la piste par `MusicPlayer.Play(reader, bus, owner, start: false)`. Le premier `Advance` de temps positif la démarre.
> - L'horloge : tant que `MusicPlayer.TryGetPlayedFrames` rend une position, l'image vaut ⌊trames jouées × num / (fréquence du WAV × den)⌋ en `Int128`, sans arrondi ; le temps d'`Advance` ne sert plus. Quand la piste est périmée (son plus court, son arrêté) ou que le backend n'a pas de position, l'image suit le temps d'`Advance`, à partir de la dernière position lue. Les trames jouées avancent de 2 trames avant l'audible (T1.1) : non compensé, 0,1 ms à 22 050 Hz.
> - La fin de l'image (ou une image illisible) arrête le son. `Restart` recrée la piste du début (démarrée au `Advance` suivant), `Dispose` l'arrête et libère les deux flux.
> - Membres publics ajoutés : `HasSound`, `IsSoundClock`, `SoundVolume` (get/set, borné), `FadeSoundVolume(target, seconds)`, `StopSound()`, `PauseSound()`, `ResumeSound()`. `IUIVideo` est inchangé. Le volume réglé est gardé pour le son d'un `Restart`.
> - Choix de comportement : mettre le son en pause fige l'image tant que le son est l'horloge (le compte n'avance pas) ; un son en pause avant son démarrage n'est démarré qu'après `ResumeSound`.
> - Repli (D4) : conteneur sans audio, pas de service, voix refusée (muet, sans journal propre), WAV invalide ou non PCM 16 bits (muet, un avertissement par lecteur, pas de nouvel essai au `Restart`). Aucune exception ne sort du constructeur pour le son.
> - Risque connu, non traité : si le périphérique audio ne consomme plus rien alors que la voix existe, le compte reste figé et l'image avec lui, aucun garde-fou de durée n'est prévu par le plan.
> - Tests ajoutés (25, `CasaEngine.Tests/Video/MdecVideoPlayerSoundGpuTests.cs`) : image calée sur les trames jouées et pas sur le temps reçu, taux rationnel sans arrondi, démarrage au premier `Advance`, fin qui coupe le son, son plus court, backend sans position, sans section, sans service, WAV invalide et non PCM 16 bits, voix refusée, bus et propriétaire, `Restart`, `Dispose`, volume, fondu, pause et reprise, `StopSound`, image illisible, un test avec le backend logiciel hors ligne, deux tests sans allocation (avec son, et sans son).
> - Build : `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln`, 0 erreur, aucun avertissement dans les fichiers touchés. Tests : `CasaEngine.Tests`, 8891 réussis, 0 échec.

### ✅ T2.1b — MGUI : accesseur `MGVideo.Video`

- Objectif : P9.
- Fichiers : dans le sous-module MGUI, `MGUI.Core/UI/MGVideo.cs`, `MGUI.Tests/Architecture/VideoElementTests.cs`, `Docs/decisions/0040-…md` et son index. Dans le moteur, le pointeur `MGUI`.
- Étapes :
  1. Dans MGUI, sur `chantier/video-accessor` depuis `develop` : l'accesseur, un test (l'élément rend le lecteur que le fournisseur a créé, puis `null` après changement de source ou libération), et l'ADR MGUI 0040.
  2. Commit dans MGUI, puis commit du pointeur dans le moteur. Le merge de la branche MGUI dans `develop` reste à l'auteur (O4).
- Validation : build de MGUI et de ses tests ; build des deux solutions du moteur ; suites de tests vertes.
- Commit : `feat(video): expose the video an element plays` (MGUI) puis `chore(mgui): take the video element accessor` (moteur)

> Note (2026-11-30) : fait.
> - MGUI, branche `chantier/video-accessor` depuis `develop` (`2f9773d0`), un commit `2fca26fe` : `MGVideo.Video` (`public IUIVideo Video => _Video;`, lecture seule, `null` sans source résolue, après un changement de source vers rien ou un nom inconnu, et après `Dispose`). Le lecteur reste la propriété de l'élément : il l'avance et le libère, et un changement de source le remplace, donc l'hôte relit la propriété à chaque fois.
> - ADR MGUI 0040 « A video element exposes the video it plays » (numéro libre sur toutes les branches locales et distantes) et sa ligne d'index.
> - Tests ajoutés dans `VideoElementTests` (2) : l'élément rend le lecteur créé par le fournisseur, puis `null` après un changement de source, un nom inconnu et la libération, avec une nouvelle instance à chaque résolution ; `null` quand l'hôte ne crée rien.
> - Build : `MGUI.Tests` 0 erreur ; `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` 0 erreur, aucun avertissement dans les fichiers touchés. Tests : `MGUI.Tests`, 5303 réussis, 0 échec ; `CasaEngine.Tests`, 8891 réussis, 0 échec.
> - Le pointeur MGUI du moteur est mis à jour dans le commit suivant. Le merge de `chantier/video-accessor` dans `develop` reste à l'auteur (O4).

### ✅ T2.2 — Les hôtes : `CasaUIAssetProvider`, `DataDrivenScreen`, `VideoSpriteComponent`

- Objectif : P5.
- Fichiers : `CasaEngine/Framework/UI/Backend/MonoGame/CasaMonoGameBackendOptions.cs`, `CasaEngine/Framework/UI/Backend/MonoGame/CasaRuntimeBackendServices.cs`, `CasaEngine/Framework/UI/UIRoot.cs`, `CasaEngine/Framework/UI/Backend/MonoGame/Assets/CasaUIAssetProvider.cs`, `CasaEngine/Framework/UI/DataDrivenScreen.cs`, `CasaEngine/Framework/Scene/Entities/Components/VideoSpriteComponent.cs` (et son sérialiseur d'éditeur s'il liste les champs), tests.
- Étapes :
  1. `AudioServiceResolver` dans les options, rempli par `UIRoot`, transmis au fournisseur ; le fournisseur passe le service résolu et le bus Music, ou rien quand le jeu n'a pas d'audio.
  2. `SkipVideos` arrête le son des vidéos sautées par `MGVideo.Video` (P9).
  3. `VideoSpriteComponent` gagne `SoundBus` (champ `sound_bus`, Music par défaut, lu et écrit de façon additive). Son `Stop()` arrête le son ; un temps nul met le son en pause ; la libération l'arrête.
  4. Tests :
     - un `MdecVideoPlayer` créé par `TryCreateVideo` reçoit le service configuré et le bus Music, et reste muet sans erreur sans audio ;
     - un `MGVideo` sauté dans un `DataDrivenScreen` a sa voix arrêtée avant la libération de l'écran ;
     - un `VideoSpriteComponent` initialisé mais pas lancé n'a démarré aucune voix, puis la démarre à `Play()` et l'arrête à `Stop()` ;
     - le champ `sound_bus` se lit, s'écrit et prend sa valeur par défaut ;
     - les tests d'allocation du composant restent verts.
- Validation : build des deux solutions ; suite de tests verte.
- Commit : `feat(video): let the video hosts play and stop the sound`

> Note (2026-11-30) : fait.
> - **Fournisseur.** `CasaMonoGameBackendOptions.AudioServiceResolver` (`Func<AudioService>`, additif) est transmis par `CasaRuntimeBackendServices` au constructeur de `CasaUIAssetProvider` (nouveau paramètre facultatif `audioServiceResolver`). `UIRoot` le remplit avec `game.AudioSystemComponent?.Service`. Le fournisseur le résout à chaque `TryCreateVideo` (pas à la construction) et passe au lecteur le service, le bus Music et lui-même comme propriétaire de la voix ; sans résolveur, ou avec un résolveur qui rend null, le lecteur est muet sans erreur.
> - **`DataDrivenScreen`.** `SkipVideos` arrête le son du lecteur (`MGVideo.Video as MdecVideoPlayer`) de chaque vidéo que `Skip()` a sautée ; `Dispose` l'arrête avant de libérer l'élément. L'accesseur est relu à chaque fois (l'élément garde la propriété du lecteur).
> - **`VideoSpriteComponent`.** Propriété `SoundBus` (Music par défaut ; null ou vide redonne Music), champ `sound_bus` lu et écrit de façon additive : l'éditeur ne l'écrit que s'il diffère de Music ; une valeur qui n'est pas une chaîne non vide fait échouer le chargement avec le composant, le champ et la valeur dans le message. Le lecteur est créé avec le service du jeu (`Game.AudioSystemComponent?.Service`), ce bus et le monde comme propriétaire (comme `SoundEmitterComponent`) : `World.Clear` arrête le son. `Stop()` arrête le son ; un temps nul (`!(elapsedTime > 0)`) met le son en pause une seule fois, le premier temps positif le reprend ; `Play()` remet cet état à zéro, et la libération arrête le son. Le constructeur de copie reprend `SoundBus`.
> - **Propriétaire de la voix.** Pour le composant c'est le monde ; pour le fournisseur c'est le fournisseur (aucun monde n'existe côté UI) : ce choix n'est pas dans le texte du plan, il découle de P5.
> - **Sérialiseur d'éditeur.** `EditorEntityJsonSerializer.SaveVideoSpriteComponent` écrit `sound_bus` hors défaut.
> - **O3** (un `MGVideo` replié n'avance plus, son son continue) : comportement inchangé, non traité.
> - **Tests ajoutés (29).** `VideoHostSoundGpuTests` (17, collection GPU) : le fournisseur donne service, bus Music et propriétaire ; résolution à chaque création ; sans résolveur ou sans section ; câblage par `CasaMonoGameBackendBootstrap` et les options ; vidéo sautée dont la voix est arrêtée avant la libération de l'écran, vidéo non sautable qui garde son son, `Dispose` de l'écran ; composant initialisé mais pas lancé sans voix démarrée, démarrage à `Play`/`Update`, arrêt à `Stop`, pause sur temps nul et reprise, temps nul avant le premier temps positif, `Play` après une pause, bus et propriétaire (monde), bus Music par défaut, `Detach`/`Dispose`, film sans service audio, aucune allocation dans `Update` avec son et temps nuls. `VideoSpriteComponentTests` (12) : `sound_bus` par défaut non écrit, aller-retour, fichier sans le champ, valeur nulle ou vide, copie, valeurs mal formées. Un essai en retirant l'arrêt de `SkipVideos` fait échouer le test de saut. Les tests d'allocation existants du composant restent verts. `WorldVideoHarness.UseAudio` et le paramètre `audio` de `WorldVideoTestFiles.Write` ont été ajoutés pour les tests.
> - Build : `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln`, 0 erreur, aucun avertissement dans les fichiers touchés. Tests : `CasaEngine.Tests`, 8920 réussis, 0 échec.

## Phase 3 — Sample et documentation

### 🧪 T3.1 — Le clip des samples vidéo reçoit une piste son

- Objectif : P6.
- Fichiers : `CasaEngine.Tests/Video/VideoSampleClip.cs`, `Projects/*/Videos/clip.mdecvideo` (régénérés), les trois tests de données, les `README` des samples.
- Étapes :
  1. Le générateur ajoute une tonalité synthétique de la durée du clip, avec un repère par seconde.
  2. Régénérer le clip et mettre à jour les tests de données, puis noter dans les README ce qu'on doit entendre.
- Validation : suite de tests verte ; **écoute par l'auteur** des samples, la tâche restant 🧪 jusque-là.
- Commit : `feat(samples): give the video samples' clip a sound track`

> Note (2026-11-30) : code fait, écoute à faire par l'auteur (🧪).
> - **Générateur.** `VideoSampleClip.Build()` pose une section audio : un WAV mono 16 bits à 22 050 Hz, de 88 200 échantillons (4 s, une image = 1 470 échantillons, donc les repères tombent sur des images entières), en entiers seulement, donc identique sur toute machine. Un triangle grave continu (période de 100 échantillons, 220,5 Hz, crête 3 000) et, au début de chaque seconde (images 0, 15, 30, 45), un éclat de 0,1 s plus fort (crête 12 000, décroissante), dont la hauteur monte à chaque seconde (périodes de 36, 30, 24 et 18 échantillons, de 612 à 1 225 Hz). Le WAV est construit par `WavBuilder` ; `BuildSound`, `SoundSample` et les constantes du son sont publics dans le générateur pour les tests.
> - **Données.** Les trois `Projects/*/Videos/clip.mdecvideo` sont régénérés (42 556 puis 219 000 octets, +176 444 : l'en-tête WAV de 44 octets et 176 400 octets de données) et restent identiques entre eux. Les trois tests d'égalité octet par octet passent sans changement de code.
> - **Tests.** `VideoSampleDataTests` : `HasAudio` devient vrai (assertion inversée) ; deux tests ajoutés : le WAV du fichier est mono, 16 bits, 22 050 Hz, et dure exactement autant que les images ; chaque seconde commence par un repère fort, sur la première image de cette seconde, et entre deux repères seule la tonalité douce joue.
> - **README.** Les trois README (`VideoSample`, `VideoSpriteSample`, `VideoSpriteExitSample`) décrivent le son et ce qu'on doit entendre (une section « What to listen to »). Ils renvoient à ADR-0264, que T3.2 écrit.
> - Build : `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln`, 0 erreur, aucun avertissement dans les fichiers touchés. Tests : `CasaEngine.Tests`, 8922 réussis, 0 échec.
> - **Reste : l'écoute (O1).** Le critère d'une image près n'est pas vérifiable sans fenêtre : à l'auteur de lancer `Projects/VideoSample`, `VideoSpriteSample` et `VideoSpriteExitSample` et de dire si chaque repère tombe sur la bonne image. Aucune fenêtre n'a été lancée.

### ✅ T3.2 — ADR-0264 et documentation

- Objectif : P7.
- Fichiers : `docs/decisions/0264-a-video-plays-the-sound-of-its-container-and-follows-its-clock.md`, `docs/decisions/README.md`, les lignes de statut d'ADR-0128, ADR-0130 et ADR-0132 (renvoi seulement), `docs/engine/video.md`, `docs/engine/audio-system.md`.
- Étapes : écrire l'ADR avec le skill `adr`, ajouter les renvois, mettre à jour les deux docs ; relire les liens.
- Validation : build inchangé ; liens relus.
- Commit : `docs(video): record that a video plays its container's sound`

> Note (2026-11-30) : fait.
> - **ADR-0264** « A video plays the sound of its container and follows its clock » (`Accepted`, 2026-11-30), écrit avec le skill `adr` : contexte vérifié, D1 à D5, la capacité `IAudioStreamPositionBackend`, `WindowedReadStream`, les ajouts de `MusicPlayer`, le nouveau constructeur et les membres de `MdecVideoPlayer`, les hôtes (`AudioServiceResolver`, accesseur MGUI `MGVideo.Video` et son ADR 0040, `SkipVideos`, `VideoSpriteComponent.SoundBus`), le sample ; conséquences dont le risque de l'appareil figé (pas de garde-fou), O2, O3 et O4. Ligne ajoutée à l'index `docs/decisions/README.md`.
> - **Renvois** : les lignes de statut d'ADR-0128, ADR-0130 et ADR-0132 (fichiers et index) portent « the sound it defers is played under ADR-0264 », comme ADR-0058 le fait pour ses amendements ; rien d'autre n'y est modifié.
> - **`docs/engine/video.md`** : §2 (la section audio est validée en bornes au chargement, le WAV à la création du son), nouveau §3.1 « Sound » (constructeur, horloge exacte en entiers 128 bits, repli, cas muets, fin, `Restart`, `Dispose`, membres, pause), §4 et §5 (le fournisseur, `MGVideo.Video`, `SkipVideos`), §7 (la puce « No sound » est remplacée par les limites du son : backend logiciel seulement, formats, appareil figé, avance de la position), §9.1 (`sound_bus`) et §9.3 (le son du composant). **`docs/engine/audio-system.md`** : §5 (position jouée, `MusicPlayer.Play` par lecteur, `WindowedReadStream`) et §9 (limite). Ces ajouts sont en anglais dans un fichier en français, selon la règle de langue. `docs/engine/data-driven-screens.md` (la ligne « no sound » et le son d'un `Video`) et `docs/README.md` (ligne d'index) sont aussi mis à jour : ils disaient que le clip n'avait pas de son.
> - Liens relus par un script (fichiers cibles et ancres des fichiers touchés) : aucun lien cassé ajouté. Aucun code touché : build et tests inchangés par rapport à T3.1 (0 erreur ; `CasaEngine.Tests` 8922 réussis), non relancés.
> - **Reste (à l'auteur).** L'écoute de T3.1 (O1), O2 (aperçu de cutscene de l'éditeur), O3 (`MGVideo` replié), O4 (merge de `chantier/video-sound`, de la branche MGUI `chantier/video-accessor` dans `develop`, et pointeur du sous-module du projet qui utilise le moteur).

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | La tolérance de synchronisation : le plan vise une image près (P1), l'écoute de l'auteur tranche. | T3.1 |
| O2 | L'aperçu de cutscene de l'éditeur et le son d'une vidéo (P8). | après T3.2 |
| O3 | Un `MGVideo` replié n'avance plus, et son son continue jusqu'à la libération : un comportement à confirmer par l'auteur s'il gêne. | T2.2 |
| O4 | Le merge dans `main`, celui de la branche MGUI dans `develop` et la mise à jour du pointeur du sous-module dans le projet qui l'utilise restent des décisions de l'auteur. | après T3.2 |

## Hors périmètre

- Le pilotage du volume du son pendant une vidéo par un jeu (D3) : il appartient au jeu.
- La synchronisation exacte sur le backend MonoGame (D4).
- Les flux STR entrelacés, la boucle d'une vidéo, et le décodage sur un autre thread (ADR-0128).
- Tout changement de MGUI autre que l'accesseur de P9.
