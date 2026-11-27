# Plan agent IA — Audio embarqué des vidéos et durée de vie des voix de cutscene

Plan d'exécution de deux manques du moteur relevés par lecture du code : la section audio d'un `.mdecvideo` n'est pas jouée, et les actions audio d'une cutscene lient toujours leurs voix au monde courant. Il esquisse ensuite, sans les détailler, un champ de collision triangulaire et des candidats à étudier.
Les décisions D1 → D4 ci-dessous ont été arbitrées avec l'auteur le 2026-11-26 : **ce plan les applique, il ne les rediscute pas**. Les choix de conception encore ouverts sont dans « Points ouverts » et doivent être tranchés avant l'approbation.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

1. Jouer l'audio embarqué d'un `.mdecvideo` (par exemple une vidéo accompagnée d'une piste stéréo issue d'un flux ADPCM), dans les deux hôtes de vidéo existants, avec l'audio comme horloge de référence de l'image affichée. Une vidéo sans audio garde exactement son comportement actuel.
2. Donner aux actions `PlaySound` et `PlayMusic` d'une cutscene une option de durée de vie, pilotée par les données : liée au monde (comportement actuel, valeur par défaut) ou indépendante du monde (la voix survit à `World.Clear` et donc à `ChangeWorld`). Les assets existants se chargent et se comportent comme avant.
3. Poser, sans le détailler, le chantier suivant : un champ de collision triangulaire derrière `ICollisionField`, précédé d'une étude de format.
4. Lister des candidats à étudier, sans engagement.

Ce qui n'est pas livré est dans « Hors périmètre ».

## État vérifié du dépôt (2026-11-26)

Lecture seule, sans build ni exécution. Chemins relatifs à la racine du dépôt moteur.

- Git : `git rev-parse main HEAD` donne `main` = `fbf4a233ac47861ba75be5ce7f8d975842b6c6aa` et `HEAD` = `5333c4359f07daa3683a58385550f8ab88f371cc`. `HEAD` est sur la branche `chantier/input-loss-after-cutscene-world-change`, 3 commits devant `main`, qui ne touchent que `ai-agent/README.md` et `ai-agent/tasks/input-loss-after-cutscene-world-change-tasks.md` (`git log --stat main..HEAD`). Arbre de travail propre (`git status --short` vide).
- Vidéo : `CasaEngine/Framework/Video/MdecVideoAsset.cs:7-8` et `:59-60` : la section audio est validée comme plage d'octets seulement, « Not played by this version ». Le format (`:10-14`) ne déclare ni taux, ni canaux, ni codage pour cette section.
- ADR-0128 (`docs/decisions/0128-…md:19`) : « The audio section, a WAV file, is reserved and validated as bounds only » ; `:11` : les voix n'exposent pas de position de lecture, donc se caler sur le son demande une capacité audio nouvelle ; `:33` : le son et la synchro sur l'horloge audio sont différés.
- Horloge vidéo : `MdecVideoPlayer.Advance(TimeSpan)` additionne le temps reçu et choisit l'image due (`CasaEngine/Framework/Video/MdecVideoPlayer.cs:105-125`). Deux hôtes créent un lecteur : l'élément vidéo d'écran via `CasaEngine/Framework/UI/Backend/MonoGame/Assets/CasaUIAssetProvider.cs:302`, et `CasaEngine/Framework/Scene/Entities/Components/VideoSpriteComponent.cs:144` (avancé en `:214`).
- Flux audio : `MusicPlayer.Play(SoundAsset, float, object owner)` ouvre un `WavStreamReader` à partir d'un `SoundAsset` marqué streaming (`CasaEngine/Framework/Audio/Streaming/MusicPlayer.cs:80-153`, `:416-428`). `WavStreamReader` exige un flux seekable dont l'octet 0 est le début du RIFF : il se positionne en absolu (`WavStreamReader.cs:39`, `:45`, `:111`, `:132`) et ne lit que du PCM 16 bits (`:16`, `:232-235`). Aucune classe de flux « fenêtre » ou « sous-flux » n'existe dans `CasaEngine` (`rg "class \w*(Sub|Window|Slice|Range)\w*Stream"` sans résultat).
- Position de lecture : `MusicPlayer.GetPosition` rend la position **lue par le décodeur**, en avance de la file (`MusicPlayer.cs:250-261`, file d'environ 24 tampons de 16 Kio, `:27-33`). Seul un compte de tampons en attente est exposé (`IAudioBackend.cs:80`, `AudioService.cs:963-965`) ; le mixeur logiciel tient un compte de tampons consommés par voix (`Audio/Software/SoftwareMixer.cs:85-86`, `:902`). Aucune position jouée à l'échantillon n'est exposée (`rg -i "playedsample|samplesplayed|playbackposition"` sans résultat).
- Taux : `AudioService.PlayStream(sampleRate, channelCount, …)` (`AudioService.cs:779-800`) ; le backend MonoGame refuse un flux hors de 8000-48000 Hz (`Audio/Backends/MonoGameAudioBackend.cs:27-30`, `:255-257`) ; mono ou stéréo seulement (`:250-252`, et `SoftwareAudioBackend.cs:371-373`).
- ADPCM : `Audio/Decoding/AdpcmDecoder.cs:5-7` ne décode que l'ADPCM Microsoft et IMA des fichiers WAV, pour des clips résidents. L'ADPCM de type SPU n'est décodé que dans le cœur `Audio/Psx/PsxSpu.cs` (registres, RAM de 512 Kio `:29`, rendu à 44100 Hz `:23`), alimenté par `PsxSpuPort` (envois en RAM, `TryKeyOn`… `PsxSpuPort.cs:58-133`) ; aucun chemin ne lit un flux ADPCM brut en continu vers une voix.
- Durée de vie : `World.Clear` appelle `StopVoicesOwnedBy(this)` (`CasaEngine/Framework/Scene/World/World.cs:161-174`), qui arrête toute voix de ce propriétaire (`AudioService.cs:1399-1413`). `PlaySound(asset, owner = null)` accepte un propriétaire nul (`AudioService.cs:658-665`). Les actions de cutscene passent toujours le monde : `audioService.PlaySound(asset, overrides, world)` (`Cutscenes/CutsceneActionCoroutineFactory.cs:576`) et `audioService.Music.Play(asset, action.FadeInSeconds, world)` (`:596`).
- Données : `PlaySoundCutsceneActionData` (`SoundAssetId`, `Volume`, `BusName`) et `PlayMusicCutsceneActionData` (`SoundAssetId`, `FadeInSeconds`, `Crossfade`) ; sérialisation `Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs:97-106` (écriture) et `:342-352` (lecture, champs absents remplacés par une valeur par défaut). Côté éditeur : `CasaEngine.EditorServices/Cutscenes/CutsceneActionPropertyEditor.cs`, `CutsceneActionCatalog.cs`, `CutsceneActionSummary.cs`, `CutsceneTimelineProjection.cs`. Tests existants : `CasaEngine.Tests/Audio/CutsceneAudioActionsTests.cs` (allers-retours, défaut de `crossfade`).
- Arrêt d'un son : il existe `StopMusic` (tous les flux) et `FadeMusic`, aucune action `StopSound`. Le groupe d'exclusion d'un `SoundAsset` arrête les voix de son groupe quel que soit leur propriétaire (`Audio/SoundAsset.cs:111`, ADR-0083).
- Collision : `ICollisionField` (`CasaEngine/Engine/Physics/ICollisionField.cs:64-94`), une seule implémentation connue `HeightGridCollisionField` (grille de hauteurs).
- Candidats : aucun « wipe » d'écran hors commentaires sans rapport (`rg -i wipe`) ; le seul « palette » des `.fx` est la palette d'os de `CasaEngine/Content/Shaders/skinEffect.fx:307` ; aucune ombre « blob » (`rg -i "blobshadow|blob shadow|DropShadow"`).
- Samples vidéo : `Projects/VideoSample`, `Projects/VideoSpriteSample`, `Projects/VideoSpriteExitSample` ; leur clip est synthétique, sans son, produit par `CasaEngine.Tests/Video/VideoSampleClip.cs` et vérifié par des tests de données.
- Dernier ADR : `docs/decisions/0159-…md` ; numéro libre suivant 0160, à revérifier au moment d'écrire.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | L'audio embarqué d'une vidéo et la durée de vie des voix de cutscene sont traités dans le moteur, de façon générique, et passent en premier. |
| D2 | Ordre : (1) audio embarqué d'une vidéo, audio comme horloge de référence ; (2) option de durée de vie des voix et musiques de cutscene, pilotée par les données, rétrocompatible ; (3) plus tard, champ de collision triangulaire derrière `ICollisionField`, précédé d'une étude de format ; (4) candidats à étudier. |
| D3 | Le champ de collision triangulaire et les candidats ne sont qu'esquissés ici ; chacun fera l'objet d'un plan ou d'une tâche détaillée distincte, soumise à l'auteur. |
| D5 | La section audio d'un `.mdecvideo` contient un WAV PCM 16 bits (ADR-0128:19) ; le décodage de l'ADPCM source est fait par l'outil qui écrit le conteneur (réponse O1, 2026-11-26). |
| D6 | Pas d'attente de la clôture du chantier chantier/input-loss-after-cutscene-world-change avant la phase 2 (réponse O10, 2026-11-26). |
| D7 | Les autres points ouverts (O2 à O9) sont délégués à l'agent par l'auteur (« soit autonome », 2026-11-26) : il retient l'option la plus rétrocompatible et la plus petite, la consigne dans l'ADR de T0.2 ou T2.1 et la signale à l'auteur. |
| D4 | Processus du dépôt : plan approuvé avant tout code, branche dédiée depuis `main`, un commit par tâche, ADR pour toute décision d'architecture, de format ou d'API, build, tests et sample avant ✅. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/video-audio-and-voice-lifetime`**, créée depuis `main`. Ne jamais committer sur `main`.
- **Contrôle de base** : avant de créer la branche, comparer `git rev-parse main` au commit épinglé par le dépôt qui consomme le moteur (`fbf4a233ac47861ba75be5ce7f8d975842b6c6aa` au 2026-11-26). S'ils diffèrent, **s'arrêter et demander la base à l'auteur**. La branche courante `chantier/input-loss-after-cutscene-world-change` n'est pas une base : ne rien y ajouter.
- **Deux flux parallèles (décision de l'auteur du 2026-11-26 : « en parallélisant »)** : flux A = T0.2 puis phase 1 (branche `chantier/video-audio-and-voice-lifetime-video`), flux B = phase 2 (branche `chantier/video-audio-and-voice-lifetime-cutscene`), chacun dans son worktree, créés depuis la branche d'intégration `chantier/video-audio-and-voice-lifetime`. **Une seule tâche à la fois par flux.** Les agents ne modifient pas ce fichier : le coordinateur met à jour les icônes à l'intégration. Numéros d'ADR : flux A = 0160, flux B = 0161. Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` ou `dotnet build CasaEngine.Editor.MonoGame.sln` selon le périmètre) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque (en particulier l'écoute de la synchro image/son).
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (avance de la vidéo, alimentation des flux) ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive (détail dans `AGENTS.md` et les règles par chemin).
- **Données de test** : uniquement des données synthétiques générées par le code de test (comme `VideoSampleClip.cs`) ; aucun média tiers dans le dépôt.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, pas de nouvel avertissement.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, dont les nouveaux tests de ce plan ; le nombre de tests avant/après est noté.
- Smoke manuel : le sample vidéo avec son (T1.6) joue l'image et un son synthétique synchronisés du début à la fin ; les trois samples vidéo existants, sans son, se comportent comme avant ; le sample de durée de vie (T2.3) garde une musique ou un son au-delà d'un `ChangeWorld`, et le comportement par défaut arrête bien les voix liées au monde.

---

## Phase 0 — Base et décisions écrites

### ✅ T0.1 — Vérifier la base et ouvrir la branche

- Objectif : partir d'une base vérifiée et indexer ce plan.
- Fichiers : `ai-agent/tasks/video-audio-and-voice-lifetime-tasks.md`, `ai-agent/README.md`.
- Étapes :
  1. `git status --short` : noter toute modification préexistante, ne pas l'indexer.
  2. `git rev-parse main` ; comparer au commit épinglé (voir « Règles d'exécution »). Différent : ⚠️ Blocked, question à l'auteur, arrêt.
  3. `git switch -c chantier/video-audio-and-voice-lifetime main`.
  4. Ajouter la ligne du plan au tableau de `ai-agent/README.md`.
- Validation : `git rev-parse HEAD` = `main` avant le commit ; `git diff --stat` ne montre que les deux fichiers.
- Commit : `docs(ai-agent): add video audio and voice lifetime plan`

### ✅ T0.2 — ADR : contenu de la section audio d'une vidéo et horloge de lecture

- Objectif : écrire la décision de format et d'horloge, une fois O1 à O4 tranchés par l'auteur.
- Fichiers : `docs/decisions/0160-<titre>.md` (numéro à revérifier), `docs/decisions/README.md`.
- Étapes :
  1. Consigner le contenu de la section audio (O1) : si l'auteur confirme ADR-0128, un fichier WAV PCM 16 bits complet, mono ou stéréo, à taux libre dans la plage acceptée par les backends ; sinon la variante choisie et son impact de version de format.
  2. Consigner l'horloge (O2, O3) : source de la position jouée, granularité, repli quand le backend ne la fournit pas, comportement quand l'audio s'arrête avant la dernière image ou la dépasse.
  3. Consigner le propriétaire de la voix et son arrêt (O4) : fin de la vidéo, `Dispose` du lecteur, `World.Clear`.
  4. Lier ADR-0128 (amendée) et ADR-0056 si une capacité optionnelle est ajoutée.
- Validation : relecture du modèle `docs/decisions/template.md` ; index à jour.
- Commit : `docs(decisions): record the audio section and audio clock of a video`

---

## Phase 1 — Audio embarqué d'une vidéo

Le découpage ci-dessous suppose l'option recommandée d'O1 (WAV dans la section, conforme à ADR-0128:19). Si l'auteur choisit un flux ADPCM brut, la phase est réécrite avant toute exécution (un décodeur en flux et une nouvelle version de format remplacent T1.1-T1.2).

### ✅ T1.1 — Lire un WAV situé à l'intérieur d'un autre fichier

- Objectif : permettre à `WavStreamReader` de lire un WAV placé à un offset non nul, sans copie en mémoire.
- Fichiers : nouveau flux en lecture seule borné à une plage (par exemple `CasaEngine/Framework/Audio/Streaming/<BoundedReadStream>.cs`, nom à fixer) ; `CasaEngine.Tests/Audio/<…>Tests.cs`.
- Étapes :
  1. Vérifier qu'aucun type équivalent n'existe dans .NET ou le dépôt avant d'en écrire un (le relevé de l'état n'en a pas trouvé dans `CasaEngine`).
  2. Flux seekable dont la position 0 est le début de la plage, longueur = longueur de la plage, lecture refusée hors plage.
  3. Tests : en-tête lu correctement à un offset non nul, `SeekToSample`, `Rewind`, fin de données exacte, refus d'une plage hors fichier.
- Validation : `dotnet build CasaEngine.MonoGame.sln` ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- Commit : `feat(audio): read a wav stored inside a byte range of a file`

### ✅ T1.2 — Valider la section audio au chargement d'une vidéo

- Objectif : une vidéo dont la section audio est illisible échoue au chargement avec un message qui nomme le fichier et le champ, comme le reste du format.
- Fichiers : `CasaEngine/Framework/Video/MdecVideoAsset.cs`, `CasaEngine.Tests/Video/MdecVideoAssetTests.cs`, `CasaEngine.Tests/Video/MdecTestContainerWriter.cs`, `docs/engine/video.md`.
- Étapes :
  1. Lire l'en-tête WAV de la section avec T1.1 ; exposer taux, canaux et durée (propriétés additives).
  2. Refus documentés : pas 16 bits, plus de 2 canaux, taux hors de la plage commune aux backends (8000-48000 Hz pour MonoGame, `MonoGameAudioBackend.cs:27-30`) ; aucun taux n'est supposé ni corrigé.
  3. Mettre à jour la doc de `AudioLength` (`MdecVideoAsset.cs:59`) et `docs/engine/video.md`.
  4. Tests : section valide ; chaque refus ; fichier sans audio inchangé.
- Validation : build ; tests.
- Commit : `feat(video): validate the wav audio section of an mdec video`

### ✅ T1.3 — Position jouée d'une voix en flux

- Objectif : la capacité audio que demande ADR-0128:11 : savoir combien d'échantillons d'une voix en flux ont réellement été joués.
- Fichiers : selon O2 et T0.2 ; candidats lus : `Audio/IAudioBackend.cs`, `Audio/Backends/SoftwareAudioBackend.cs`, `Audio/Software/SoftwareMixer.cs`, `Audio/Backends/MonoGameAudioBackend.cs`, `Audio/AudioService.cs`, `Audio/Streaming/MusicPlayer.cs` ; tests dans `CasaEngine.Tests/Audio/`.
- Étapes :
  1. Implémenter la source de position choisie en T0.2 (capacité optionnelle à la manière d'ADR-0056, ou dérivée des tampons consommés), sans allocation, lue sur le thread de jeu.
  2. Comportement documenté pour chaque backend (logiciel, MonoGame, nul) et pour une voix en pause, arrêtée ou en famine.
  3. Tests : position monotone, bornée par ce qui a été soumis, nulle avant le démarrage, figée en pause.
- Validation : build ; tests.
- Commit : `feat(audio): expose the played position of a streaming voice`

### ✅ T1.4 — Jouer l'audio d'une vidéo et caler l'image sur lui

- Objectif : le lecteur vidéo démarre la piste avec la première image, et, tant que l'audio joue, l'image affichée suit la position jouée et non le temps additionné.
- Fichiers : `CasaEngine/Framework/Video/MdecVideoPlayer.cs`, et selon O4 `Video/` ou `Audio/Streaming/` pour l'alimentation ; les deux hôtes `UI/Backend/MonoGame/Assets/CasaUIAssetProvider.cs` et `Scene/Entities/Components/VideoSpriteComponent.cs` ; `CasaEngine.Tests/Video/MdecVideoPlayerTests.cs`.
- Étapes :
  1. Ouvrir la piste via T1.1 et `AudioService.PlayStream`, l'alimenter comme `MusicPlayer` (file pleine avant `StartVoice`), sur le bus décidé (O5).
  2. Horloge : image = f(position jouée) selon T0.2 ; repli sur l'horloge actuelle sans audio, sans backend de flux, ou après la fin de la piste.
  3. `Restart`, `Dispose`, fin de vidéo et échec de lecture arrêtent la voix ; aucune voix ne survit au lecteur.
  4. Vidéo sans audio : chemin strictement identique (tests existants inchangés).
  5. Pas d'allocation dans `Advance` ni dans l'alimentation par image.
- Validation : build ; tests (lecteur avec backend de test : la piste démarre, l'image suit la position simulée, l'arrêt libère la voix ; vidéo sans audio inchangée).
- Commit : `feat(video): play the audio section and pace frames on it`

### ✅ T1.5 — Documentation et ADR

- Objectif : mettre la doc à jour et passer l'ADR de T0.2 à son état final.
- Fichiers : `docs/engine/video.md`, `docs/engine/audio-system.md`, ADR de T0.2, `docs/decisions/0128-…md` (seulement la ligne « Status » si l'amendement est noté ainsi par le modèle).
- Étapes : usage, limites (taux, canaux, granularité de l'horloge), risques.
- Validation : liens vérifiés ; index des ADR à jour.
- Commit : `docs(video): describe video audio playback`

### 🧪 T1.6 — Sample : une vidéo synthétique avec son

- Objectif : démontrer l'image et le son synchronisés sans code de jeu.
- Fichiers : générateur `CasaEngine.Tests/Video/VideoSampleClip.cs` (ou un générateur voisin) étendu d'une piste synthétique (par exemple un bip par seconde aligné sur un changement d'image visible), un sample existant ou nouveau sous `Projects/` (O6), son `README.md`, le test de données correspondant.
- Étapes :
  1. Générer le clip et sa piste par code ; un test vérifie que le fichier du sample égale le générateur.
  2. README : objectif, contrôles, ce qu'il faut voir et entendre.
- Validation : build ; tests ; lancement du sample, écoute de l'alignement bip/image au début, au milieu et à la fin. Sans écoute possible : 🧪 avec la raison.
- Commit : `feat(samples): add a video sample with an audio track`

---

## Phase 2 — Durée de vie des voix et musiques de cutscene

### ✅ T2.1 — ADR et données : option de durée de vie

- Objectif : un champ additif sur `PlaySound` et `PlayMusic`, absent = comportement actuel.
- Fichiers : `docs/decisions/<n>-<titre>.md` et index ; `CasaEngine/Framework/Cutscenes/PlaySoundCutsceneActionData.cs`, `PlayMusicCutsceneActionData.cs`, `Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs`, `Cutscenes/CutsceneValidator.cs` ; `CasaEngine.EditorServices/Cutscenes/CutsceneActionPropertyEditor.cs`, `CutsceneActionSummary.cs` (côté éditeur) ; `CasaEngine.Tests/Audio/CutsceneAudioActionsTests.cs` et tests de l'éditeur concernés.
- Étapes :
  1. ADR : nom du champ JSON et de ses valeurs (O7), valeur par défaut = liée au monde, propriétaire utilisé pour la valeur « indépendante » (O8), moyen d'arrêter ensuite une telle voix (O9).
  2. Ajouter la propriété (énumération) aux deux données ; écrire le champ seulement s'il diffère du défaut, ou toujours (à fixer dans l'ADR) ; lire l'absence comme le défaut.
  3. Éditeur : exposer la propriété dans l'éditeur de propriétés existant ; runtime sans dépendance à l'éditeur.
  4. Tests : aller-retour des deux valeurs ; champ absent = lié au monde ; valeur inconnue refusée avec un message qui nomme l'action et le champ.
- Validation : `dotnet build CasaEngine.MonoGame.sln` ; `dotnet build CasaEngine.Editor.MonoGame.sln` ; tests.
- Commit : `feat(cutscenes): add a lifetime option to cutscene audio actions`

### ✅ T2.2 — Appliquer l'option à l'exécution

- Objectif : une voix ou une musique « indépendante du monde » n'est pas arrêtée par `World.Clear` ; le défaut reste inchangé.
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs` (`:576`, `:596`), tests `CasaEngine.Tests/Audio/` ou `CasaEngine.Tests/Cutscenes/`.
- Étapes :
  1. Passer le propriétaire décidé en T2.1 au lieu de `world` quand l'option le demande.
  2. Vérifier par la lecture et un test que `MusicPlayer` retire bien ses pistes dont la voix a été arrêtée par `StopVoicesOwnedBy`, et garde les autres.
  3. Tests : avec un backend de test, `World.Clear` arrête la voix par défaut et garde la voix indépendante ; idem pour un flux de musique ; `StopMusic` arrête aussi un flux indépendant (comportement actuel de `StopAll`, à confirmer dans l'ADR).
- Validation : build ; tests.
- Commit : `feat(cutscenes): keep world-independent cutscene audio across world changes`

### 🧪 T2.3 — Sample et documentation

- Objectif : démontrer une musique ou un son qui survit à un `ChangeWorld`, et le défaut qui s'arrête.
- Fichiers : un sample existant qui enchaîne déjà deux mondes (par exemple `Projects/VideoSpriteExitSample`, à confirmer en O6) ou un nouveau ; son README ; `docs/engine/audio-system.md`, `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`.
- Étapes : données seulement ; son synthétique généré par code ; README avec ce qu'il faut entendre.
- Validation : build ; tests de données du sample ; lancement et écoute. Sans écoute : 🧪.
- Commit : `feat(samples): show cutscene audio that outlives its world`

---

## Notes d'intégration (2026-11-26)`n`nFlux A et B fusionnés dans la branche d'intégration : build `CasaEngine.MonoGame.sln` 0 erreur, `dotnet test` 8878 réussis, 0 échec. `CutsceneSaveTests.RepositoryCutsceneCount` = 19 (conflit résolu). Écart du flux A : la position jouée n'ajoute pas de capacité de backend (ADR-0162). 🧪 : T1.6 et T2.3 attendent l'écoute (alignement bip/image ; survie d'un son `Game` à un `ChangeWorld`) ; latence réelle du backend MonoGame non mesurée ; un hôte qui cesse d'appeler `Advance` ne met pas la voix en pause.`n`n---`n`n## Phase 3 — Champ de collision triangulaire (esquisse, non exécutable)

Esquisse seulement (D3). Aucune tâche de cette phase ne démarre sans un plan détaillé distinct, approuvé.

### ⏳ T3.0 — Prérequis : étude de format

- Objectif : une description générique, écrite dans `docs/`, des données qu'un tel champ doit lire : sommets, triangles, voisinage par arête, groupes de triangles (sols), drapeaux d'activation et de masque par classe d'acteur, normales. Sources de l'étude hors de ce dépôt ; rien n'est supposé ici.
- Sources : l'étude fournie par l'auteur ; `CasaEngine/Engine/Physics/ICollisionField.cs`, `HeightGridCollisionField`, le contrôleur de personnage.
- Étapes : lister les opérations requises (échantillonnage du sol, franchissement d'arête, poussée par cercle de rayon, activation dynamique d'un triangle ou d'un groupe, filtre de masque modifiable) et ce que l'interface actuelle couvre déjà.
- Validation : relecture par l'auteur.
- Commit : `docs(physics): study a triangle collision field`

Sujets pressentis pour le plan détaillé (non ordonnés, non décidés) : format d'asset et importeur ; implémentation de `ICollisionField` ; voisinage et arêtes ; activation dynamique ; poussée par rayon ; debug draw (obligatoire, AGENTS.md §9.6) ; sample.

---

## Phase 4 — Candidats à étudier (sans engagement)

Chaque candidat demande d'abord une lecture du code pour confirmer le manque, puis une décision de l'auteur.

- **Balayage d'écran** : transition en dégradé à deux moitiés ; aucun « wipe » relevé dans `CasaEngine` ; `ScreenEffectService` (`Rendering/ScreenEffects/ScreenEffectService.cs`) gère des fondus uniformes. À vérifier aussi : le fondu survit-il à un `ChangeWorld` (propriétaire du service non établi).
- **Animation de palette** : aucune palette de couleurs dans les `.fx` (le seul « palette » est celui des os, `skinEffect.fx:307`).
- **Ombre en disque** : aucune ombre « blob » relevée ; seule l'ombre par carte de profondeur existe (à confirmer).
- **Projection arbitraire** : matrice ou distance de projection fournie par les données ; non vérifié dans les caméras actuelles.

---

## Points ouverts

O1 et O10 sont tranchés (D5, D6). O2 à O9 ont été tranchés par le coordinateur délégué (D7) le 2026-11-26, avant lancement ; chaque ADR de T0.2 et T2.1 les confirme ou les corrige en le signalant :`n`n- O2 : position jouée dérivée des tampons consommés du mixeur (granularité d'un tampon), capacité optionnelle des backends, repli sur l'horloge actuelle.`n- O3 : la vidéo finit à sa dernière image ; une piste plus longue est coupée, une piste plus courte laisse l'horloge actuelle reprendre ; aucun décalage de démarrage.`n- O4 : la voix appartient au lecteur vidéo ; arrêtée par `Dispose`, `Restart` et la fin de la vidéo.`n- O5 : bus par défaut de `PlaySound`, volume 1, pas de réglage par donnée dans ce plan.`n- O6 : nouveaux projets sample, les trois samples vidéo existants restent sans son.`n- O7 : champ JSON `lifetime`, valeurs `World` (défaut) et `Game`, écrit seulement hors défaut.`n- O8 : propriétaire nul pour `Game`.`n- O9 : pas d'action `StopSound` dans ce plan ; `StopMusic` et les groupes d'exclusion (ADR-0083) suffisent.

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Contenu de la section audio. Recommandé : WAV PCM 16 bits, comme réservé par ADR-0128:19 ; le décodage d'un ADPCM de type SPU est alors fait par l'outil qui écrit le conteneur, et le moteur n'a pas de nouveau décodeur. Variante : blocs ADPCM bruts stéréo dans la section, ce qui impose une nouvelle version de format (`MdecVideoAsset.cs:10-14`) et un décodeur en flux hors de `PsxSpu` (qui ne lit que sa RAM de registres). Quelle option ? | T0.2, phase 1 |
| O2 | Source de la position jouée : capacité optionnelle à l'échantillon (backend logiciel seulement ?) ou dérivée des tampons consommés (granularité d'un tampon, 16 Kio par défaut, `MusicPlayer.cs:27`) ? Granularité acceptable ? | T0.2, T1.3 |
| O3 | Si la piste est plus courte ou plus longue que les images : la vidéo finit à la dernière image ou à la fin du son ? Décalage de démarrage image/son à prévoir dans le format (inconnu à ce jour) ? | T0.2, T1.4 |
| O4 | Qui possède la voix de la vidéo : le lecteur (arrêtée à son `Dispose`), le monde pour `VideoSpriteComponent`, l'écran pour l'élément d'interface ? Et la vidéo d'un monde qui « continue après sa cutscene » (ADR-0132) ? | T0.2, T1.4 |
| O5 | Bus de la piste vidéo et réglage de volume par donnée (asset vidéo, composant, action) ? | T1.4 |
| O6 | Samples : étendre `VideoSample` / `VideoSpriteExitSample` ou créer de nouveaux projets ? | T1.6, T2.3 |
| O7 | Nom et valeurs du champ de durée de vie (par exemple `lifetime`: `World` / `Game`) ; écrit toujours ou seulement hors défaut ? | T2.1 |
| O8 | Propriétaire d'une voix indépendante : `null` (déjà accepté, `AudioService.cs:658`) ou un objet de jeu dédié, pour pouvoir arrêter ces voix en bloc à la fin d'une partie ? | T2.1, T2.2 |
| O9 | Arrêt ou fondu ultérieur d'un son indépendant : faut-il une action `StopSound` (ou un identifiant de voix nommé), ou le groupe d'exclusion (ADR-0083) et `StopMusic` suffisent-ils pour ce plan ? | T2.1 |
| O10 | La branche en cours `chantier/input-loss-after-cutscene-world-change` touche aussi le changement de monde après une cutscene : faut-il attendre sa clôture avant la phase 2 ? | T2.2 |

## Hors périmètre

- L'outil qui écrit les conteneurs `.mdecvideo` et le décodage de flux propres à un jeu : ils restent hors du moteur.
- Les flux entrelacés STR, l'audio XA, un thread de décodage vidéo, l'édition de l'asset vidéo dans l'éditeur (déjà différés par ADR-0128).
- La durée de vie des sons émis par des composants (`SoundEmitterComponent`) ou par les écrans d'interface : seules les actions de cutscene sont concernées.
- Le détail du champ de collision triangulaire (plan distinct après T3.0) et l'implémentation des candidats de la phase 4.
- Tout push et tout merge sur `main`.



