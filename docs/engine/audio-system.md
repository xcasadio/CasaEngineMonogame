# Système audio CasaEngine — V1

> **Status:** Partial
> **Verified against:** `4b947e4c`
> **Summary:** The engine audio runtime: sound assets, voices, streamed music, mixing buses with effects, spatial sound, the software mixer backend and the audio demo. What is not built (Ogg streaming, persisted player volumes, a PSX sequencer) is in the design notes.
> **Code:** `CasaEngine/Framework/Audio/` (`AudioService`, `SoundAsset`, `MusicPlayer`, `SoftwareAudioBackend`, `AudioMixer`), `AudioSystemComponent`, `SoundEmitterComponent`, `AudioListenerComponent`

Sons courts, musiques streamées et bus de mixage. Les décisions d'architecture sont figées dans
[analysis-audio-system.md](../audits/analysis-audio-system.md) (§3).
Decisions: see [ADR-0001](../decisions/0001-audio-runtime-architecture-v1.md), [ADR-0002](../decisions/0002-audio-asset-format-and-editor-scope-v1.md), [ADR-0039](../decisions/0039-software-stereo-voices.md), [ADR-0040](../decisions/0040-project-audio-mute-setting.md) and [ADR-0055](../decisions/0055-engine-owned-software-audio-mixer-with-thin-native-outputs.md) (mixeur logiciel du moteur, §1 bis).
SPU PlayStation logiciel, hébergé par le backend logiciel : [psx-spu.md](psx-spu.md) ([ADR-0058](../decisions/0058-a-software-playstation-spu-hosted-by-the-software-audio-backend.md)).
Graphe de bus, effets, départs, ducking, fondus et snapshots du backend logiciel : §2 bis ([ADR-0059](../decisions/0059-a-bus-graph-with-effects-mixed-by-the-software-audio-backend.md)).
Variations aléatoires et priorités de voix : §3 et §4 ([ADR-0063](../decisions/0063-sound-variations-and-voice-priorities.md)).
Écouteur, sons 2D et 3D, Doppler et paramètres de jeu : §5 quater ([ADR-0064](../decisions/0064-listener-spatial-audio-doppler-and-game-parameters.md)).
Asset de mixeur `.audioMixer` du projet : §2 ter ([ADR-0067](../decisions/0067-a-project-mixer-asset-applied-to-the-live-mixer.md)) ; panneau de mixage de l'éditeur : [audio-mixer-panel.md](../editor/audio-mixer-panel.md).
Ce qui n'est pas construit (streaming Ogg, persistance des volumes du joueur, séquenceur PSX) : [audio-system-design-notes.md](audio-system-design-notes.md).

---

## 1. Vue d'ensemble

```text
SoundAsset (.sound)          asset JSON : fichier audio + volume + pitch + loop + bus + streaming
                             + variations aléatoires + priorité + mode spatial + liaisons
        ↓
AudioService                 pool de voix, routage vers les bus, fades, propriété (owner),
                             tirage des variations, vol de voix par priorité,
                             écouteur, voix spatiales, Doppler, paramètres de jeu
   ├─ AudioMixer             arbre de bus nommés, gain effectif
   ├─ MusicPlayer            pistes streamées, fade in/out, crossfade
   └─ IAudioBackend          frontière plateforme
              ├─ SoftwareAudioBackend   mixeur C# du moteur + sortie native mince (§1 bis)
              ├─ MonoGameAudioBackend   OpenAL, SoundEffect + DynamicSoundEffectInstance
              ├─ NullAudioBackend       aucun périphérique : tout devient silencieux
              └─ FakeAudioBackend       tests (dans CasaEngine.Tests)
        ↑
AudioSystemComponent         GameComponent : choisit et possède le backend, appelle Update
```

Les fichiers `.wav` et `.ogg` sont chargés par `AudioClipLoader` en `PcmAudioClip` : PCM 16 bits
entrelacé, mono ou stéréo, sans aucun type MonoGame, lisible par les deux backends (§1 bis).
Formats lus (ADR-0057) : WAV en PCM entier 8/16/24/32 bits, flottant 32 bits, ADPCM Microsoft et
IMA/DVI ; Ogg Vorbis (NVorbis 0.10.4, la version déjà livrée par MonoGame). Le décodage est
complet, au chargement.

Point d'entrée depuis le jeu : `game.AudioSystemComponent.Service`.

`AudioService` ne contient **aucun type MonoGame ni `Game`** : c'est ce qui rend les bus, les voix,
les fades et le streaming testables, un périphérique OpenAL ne pouvant pas être ouvert en CI.

---

## 1 bis. Mixeur logiciel du moteur (ADR-0055)

Le moteur mixe lui-même son audio, en C# ; une sortie native minimale envoie le flux à la carte.
C'est OpenAL Soft qui demande le mix, au moment où il en a besoin (ADR-0133) : le moteur ne
garde pas d'avance. Le backend implémente le même contrat `IAudioBackend` que les autres,
et le jeu utilise la même API d'`AudioService`.

```text
thread de jeu                               thread de mix d'OpenAL Soft (WASAPI)
AudioService ─▶ SoftwareAudioBackend         rappel du tampon à rappel, environ toutes les 10 ms
                 table des voix, états          │ OpenAlCallbackFeeder.Fill
                 │ commandes (file sans verrou)  ▼
                 └──────────────▶ SoftwareMixer.Render ─▶ écrit dans la mémoire d'OpenAL Soft
                 ◀────────────── fins de voix, buffers de streaming consommés
thread « CasaEngine Audio » : ouverture, fermeture, latence, perte du périphérique
```

- **Choix du backend**, une fois au démarrage, dans cet ordre :
  1. la variable d'environnement `CASAENGINE_AUDIO_BACKEND` (`Software` ou `MonoGame`), valable
     pour tous les hôtes, éditeur compris ;
  2. sinon le réglage de projet `AudioBackend` (absent = non renseigné) ;
  3. sinon le défaut, `AudioBackendSelection.DefaultKind` : **`Software`**. Pour utiliser le
     backend MonoGame : `CASAENGINE_AUDIO_BACKEND=MonoGame` (tous les hôtes) ou
     `"AudioBackend": "MonoGame"` dans le fichier de projet.

  La ligne `Audio backend: <type> (source: environment|project|default)` est consignée au
  démarrage. Si la sortie logicielle ne s'ouvre pas, le moteur revient au backend MonoGame
  (`(fallback from Software)`). L'éditeur crée son runtime sans projet : il suit la variable ou le
  défaut, jamais le réglage du projet ouvert ensuite.
- **Sortie** : OpenAL Soft livré par MonoGame (`openal`), lié directement. Le moteur ouvre **son
  propre** périphérique et contexte, rendu courant sur le seul thread audio
  (`ALC_EXT_thread_local_context`), et ne touche jamais le contexte global de MonoGame. Le flux
  est stéréo, en flottant 32 bits, joué sans spatialisation (`AL_SOFT_direct_channels`) au débit
  du périphérique. **Mode rappel** (ADR-0133) : avec l'extension `AL_SOFT_callback_buffer`, la
  source joue un seul tampon à rappel ; OpenAL Soft appelle le mixeur quand il lui faut des
  échantillons, et rien n'est mis en file (avance de 0 ms). La liaison passe par des délégués
  gardés en champ, sans code `unsafe`. Sans l'extension, la sortie revient à la file de l'ADR-0055
  (4 buffers de 10 ms, 40 ms d'avance) et consigne un avertissement. **Tampon du périphérique** :
  le moteur livre un `alsoft.ini` à côté de chaque exécutable (`period_size = 480`, `periods = 2`),
  qu'OpenAL Soft lit après `%AppData%\alsoft.ini` et avant le fichier nommé par `ALSOFT_CONF` ;
  pour un autre réglage, nommer son propre fichier par `ALSOFT_CONF`. Windows accorde la taille
  finale en mode partagé. Avec ce backend, l'audio de MonoGame n'est jamais initialisé.
- **Sémantique** : volume linéaire [0, 1] ; pitch en octaves (±1), appliqué comme 2^pitch ; boucle
  du clip entier. Un clip mono est panoramiqué à **puissance constante** (−3 dB au centre), un clip
  stéréo par **balance** ; une voix stéréo (musique, `PlayClipStereo`) est restituée exactement,
  gauche vers gauche et droite vers droite. C'est un changement audible par rapport au backend
  MonoGame, qui tourne la position OpenAL de la source. Un son spatial (§5 quater) remplace le pan
  de la voix par son pan spatial, avec la même loi.
- **Mixage** : flottant 32 bits, rééchantillonnage cubique (Hermite à 4 points), rampe linéaire
  des gains sur un bloc quand le volume ou le pan change (pas de clic), écrêtage dur en sortie.
  Tout débit de clip ou de flux positif est accepté (pas de bornes 8–48 kHz). Le rendu ne fait
  aucune allocation.
- **Tests** : le mixeur se rend hors ligne, à l'échantillon près, sans carte son ; une suite de
  conformité vérifie le même contrat sur le faux backend et le backend logiciel. La tenue en temps
  réel se mesure avec le mode stress de la démo (§11).

---

## 2. Bus de mixage

Les « channels » du moteur sont des **bus nommés**, créés par défaut sous `Master` :

| Bus | Usage |
|---|---|
| `Master` | racine : son volume et son mute s'appliquent à tout |
| `Music` | musiques et ambiances (streamées) |
| `Sfx` | effets sonores de gameplay |
| `Voice` | dialogues et voix |
| `Ui` | retours d'interface |
| `Editor` | **éditeur uniquement** : preview d'asset, isolée des bus du jeu |

Le volume envoyé au périphérique est `volume de la voix × gain effectif du bus`, le gain effectif
étant le produit des volumes jusqu'à `Master` (0 si un ancêtre est muet). Les gains ne sont
recalculés que lorsqu'un volume ou un mute change, jamais par frame.

```csharp
var mixer = game.AudioSystemComponent.Mixer;
mixer.GetBus(AudioBusNames.Music).Volume = 0.5f;
mixer.GetBus(AudioBusNames.Sfx).IsMuted = true;
```

Le parent d'un bus est fixé à la création et ne change jamais : l'arbre ne peut pas contenir de
cycle. Les bus par défaut sont figés dans le moteur ; un projet peut en ajouter au-dessus.

---

## 2 bis. Graphe de bus, effets et fondus sous le backend logiciel (ADR-0059)

Avec le backend logiciel (capacité `IAudioBusBackend`), les bus deviennent un vrai graphe mixé sur
le thread audio : chaque voix (y compris les voix stéréo, la musique streamée et le SPU PSX) est
mixée dans le tampon de son bus, puis chaque bus applique ses effets, son gain propre, ses départs,
et s'ajoute à son parent, jusqu'à `Master`. `AudioService` ne multiplie plus le gain du bus dans le
volume de chaque voix. Les autres backends (MonoGame, faux backends de test) gardent exactement le
comportement du §2 ; effets, départs et ducking y sont absents, avec une ligne de journal limitée.

```csharp
var mixer = game.AudioSystemComponent.Mixer;
var service = game.AudioSystemComponent.Service;
var music = mixer.GetBus(AudioBusNames.Music);
var sfx = mixer.GetBus(AudioBusNames.Sfx);

music.AddEffect(new BiquadFilterEffect(BiquadFilterType.LowPass, 800f)); // au plus 4 effets par bus
music.AddEffect(new DuckingEffect(source: mixer.GetBus(AudioBusNames.Voice), depthDb: 12f));

var reverbBus = mixer.CreateBus("Reverb", AudioBusNames.Master);
reverbBus.AddEffect(new ReverbEffect(roomSize: 0.8f));
sfx.SetSend(reverbBus, 0.4f);                       // départ post-fader ; 0 le retire

service.FadeBus(AudioBusNames.Music, 0.2f, 1.5f);   // fondu de bus à durée explicite
var calm = service.CaptureSnapshot();
// ... changements de volumes et d'effets ...
service.ApplySnapshot(calm, 0.5f);                  // retour en rampe
service.MasterLimiter.CeilingDb = -1f;              // actif par défaut
```

- **Ordre du mix** : un bus est mixé après tous ceux qui l'alimentent (ses enfants, les bus qui lui
  envoient un départ, la source d'un ducking). Dans le tampon d'un bus : effets insérés dans l'ordre
  d'ajout, puis gain propre, puis départs et parent. Après `Master` : le limiteur, puis l'écrêtage
  dur conservé en dernier recours.
- **Gains** : le gain propre d'un bus (`muet ? 0 : volume`) est publié en dernière valeur, jamais
  perdu, et rampé sur un bloc audio (10 ms). Au plus 32 bus ; au-delà, un avertissement et le bus
  est mixé directement dans `Master`, sans son gain propre ni celui de ses parents.
- **Fondus** : `FadeVoice`, les fondus de `MusicPlayer` et `FadeBus` deviennent des rampes
  interpolées à l'échantillon sur le thread audio, qui démarrent au bloc suivant. Le contrat public
  ne change pas : `GetVoiceVolume`, `IsFading`, la fin de `StopWithFade` et les fondus enchaînés
  suivent une chronologie tenue sur le thread de jeu, à un bloc près du son. Couper le son d'un bus
  pendant un fondu prend effet au `Update` suivant.
- **Effets** (`CasaEngine.Framework.Audio.Effects`) : `BiquadFilterEffect` (passe-bas, passe-haut,
  passe-bande, crête, plateaux ; Audio EQ Cookbook du W3C), `CompressorEffect` (Giannoulis,
  Massberg et Reiss, 2012), `ReverbEffect` (Freeverb, d'après J. O. Smith, CCRMA), `LimiterEffect`,
  `DuckingEffect`. Les paramètres se changent à tout moment depuis le thread de jeu ; ils sont lus
  au bloc suivant, sans lissage.
- **Départs** : au plus 4 par bus, niveau dans [0, 1], pris après les effets et le gain propre du bus
  (pas celui de ses ancêtres). Un départ ou un ducking qui fermerait une boucle est refusé
  (`InvalidOperationException`).
- **Ducking** : `DuckingEffect`, inséré sur le bus à atténuer, suit le niveau du bus source dans le
  même bloc et réduit le bus cible de `DepthDb` au-dessus de `ThresholdDb`, avec attaque et
  relâchement.
- **Limiteur du Master** : `AudioService.MasterLimiter`, actif par défaut à −1 dBFS ;
  `IsEnabled = false` le coupe. Tout son au-dessus du plafond est réduit au lieu d'être écrêté.
  Un projet peut le couper par le réglage `IsMasterLimiterEnabled: false` de son fichier de projet
  (sans interface, comme `IsAudioMuted`), appliqué au démarrage et, dans l'éditeur, à chaque
  ouverture de projet ; sans ce réglage le limiteur est actif (ADR-0062).
- **Snapshots** : `CaptureSnapshot` retient le volume propre de chaque bus et les paramètres des
  effets insérés ; `ApplySnapshot` rétablit les volumes par `FadeBus` et les paramètres aussitôt.
  Le bus `Editor`, le muet des bus (donc le muet projet du `Master`) et le limiteur ne sont jamais
  touchés.
- **Mesure des niveaux** (capacité `IAudioMeteringBackend`, ADR-0060) : le thread audio publie, pour
  chaque bloc, la crête par canal et la valeur efficace de chaque bus (après ses effets et son gain)
  et de la sortie, et compte les échantillons au-delà de la pleine échelle avant le limiteur. Chaque
  lecteur garde son curseur (`AudioMeterCursor`) ; l'historique garde 64 blocs
  (`SoftwareMixer.MeterHistoryBlocks`), donc aucune crête n'est perdue pour un lecteur qui lit au moins toutes
  les 80 ms tant qu'un bloc dure 1,25 ms ou plus (ADR-0060), et un lecteur plus lent connaît le nombre de
  blocs manqués (`AudioMeterRead.MissedBlockCount`) ; rien n'est verrouillé ni alloué.

```csharp
var cursor = default(AudioMeterCursor);        // un par lecteur
Span<AudioLevel> buses = stackalloc AudioLevel[32];
if (service.TryGetMeterBusIndex(AudioBusNames.Music, out var music)
    && service.TryReadLevels(ref cursor, buses, out var output, out var read))
{
    var musicPeak = buses[music].Peak;          // linéaire, 1 = pleine échelle
    var overs = output.Overs;
}
```

  Le panneau « Audio » de l'éditeur (Windows > Audio) affiche ces niveaux :
  [audio-profiler-panel.md](../editor/audio-profiler-panel.md).

---

## 2 ter. Asset de mixeur `.audioMixer` (ADR-0067)

Un projet peut décrire ses bus dans **un** asset `.audioMixer`, désigné par le réglage de projet
facultatif `AudioMixerAsset` (id de l'asset, recommandé, ou son nom ; vide = mixeur par défaut du
moteur). L'asset est la seule source de vérité : il est appliqué au mixeur vivant, jamais l'inverse.

```json
{
  "id": "…",
  "name": "demo_mixer",
  "type": "AudioMixerAsset",
  "version": 1,
  "schema_version": 1,
  "buses": [
    { "name": "Music", "parent": "Master", "volume": 1.0, "effects": [], "sends": [] },
    { "name": "Sfx", "parent": "Master", "volume": 1.0, "effects": [],
      "sends": [ { "target": "DemoMixerReverb", "level": 0.3 } ] },
    { "name": "DemoMixerReverb", "parent": "Master", "volume": 1.0,
      "effects": [ { "type": "reverb", "room_size": 0.5, "damping": 0.5, "wet": 1.0, "dry": 0.0, "stereo_separation": 1.0 } ],
      "sends": [] }
  ]
}
```

- **Contenu** : bus (nom, parent, volume), effets insérés (`biquad` : `filter`, `frequency_hz`, `q`,
  `gain_db` ; `compressor` : `threshold_db`, `ratio`, `knee_db`, `attack_seconds`, `release_seconds`,
  `makeup_gain_db` ; `reverb` : `room_size`, `damping`, `wet`, `dry`, `stereo_separation` ;
  `ducking` : `source`, `depth_db`, `threshold_db`, `attack_seconds`, `release_seconds`) et départs
  (`target`, `level`). Le bus **Master** n'y figure pas (son muet appartient au projet, §5 ter), ni
  Editor, ni les muets, ni le limiteur, ni de snapshots.
- **Version** : `version` absente = 1 ; une version plus récente ou nulle est refusée (le projet garde
  le mixeur par défaut, avec un avertissement). Les clés sont dans le runtime, l'écriture dans
  l'éditeur.
- **Validation tolérante, entrée par entrée** : nom vide, réservé (Master, Editor) ou en double ;
  parent inconnu ou en cycle (le bus et ses descendants sont ignorés) ; effet, départ ou ducking
  invalide ; plus de 4 effets ou 4 départs ; au-delà de la capacité de bus du backend logiciel (32,
  Master compris, donc 26 bus d'asset au plus). Chaque entrée écartée est consignée avec le nom de
  l'asset et du bus ; seul un fichier illisible ou d'une version plus récente est refusé en entier.
  Aucune exception n'atteint le démarrage du jeu.
- **Application** (`AudioMixerAssetApplier`, idempotente) : au démarrage, juste après
  l'enregistrement des chargeurs d'assets, puis dans l'éditeur à chaque ouverture de projet. Deux
  passes : création des bus (parents d'abord) et volumes, puis effets et départs. Elle ne retire,
  ne renomme ni ne reparente jamais un bus (le moteur ne le sait pas), et ne touche ni Master, ni
  Editor, ni les muets, ni le limiteur, ni les effets et départs posés par le jeu. Un paramètre
  d'effet changé est modifié sur place ; un changement de type ou de source de ducking remplace
  l'effet. Les volumes de l'asset sont des valeurs de départ : le jeu peut les réécrire.

```csharp
var applier = new AudioMixerAssetApplier(audioService);
applier.Apply(mixerAsset);   // asset -> mixeur vivant
applier.Release();           // volumes d'origine, effets et départs retirés
```

Exemple livré, **non activé** : `CasaEngine.Demos/Content/Audio/demo_mixer.audioMixer`. Pour l'essayer,
ajouter à la racine de `CasaEngine.Demos/Content/DemosGame.json` la ligne
`"AudioMixerAsset": "23ddf15f-ea55-4c8b-9077-9b033f10b0f9"`.

---

## 3. L'asset `.sound`

Un `.sound` référence son fichier audio par identifiant de catalogue, comme un `.texture`
référence son `.png`.

```json
{
  "id": "b41f0a6c-2d58-4a19-9f73-0c5e8a91d2b4",
  "name": "menu_click",
  "audio_file_asset_id": "3f8c1b52-9a47-4c6e-a0d5-1e7b24c9f018",
  "volume": 1.0,
  "pitch": 0.0,
  "is_looped": false,
  "bus_name": "Sfx",
  "is_streaming": false
}
```

| Champ | Sens |
|---|---|
| `audio_file_asset_id` | id du `.wav` dans `AssetInfos.json` |
| `volume` | 0..1, avant le gain du bus |
| `pitch` | -1..1 (une octave en dessous / au-dessus) |
| `is_looped` | boucle |
| `bus_name` | bus par défaut, surchargeable à l'appel |
| `is_streaming` | `true` = décodé à la volée (musique), `false` = chargé en mémoire (SFX) |

Le streaming est **authoré**, pas déduit de l'extension : le même `.wav` peut servir aux deux.
Tout champ absent prend sa valeur par défaut, donc un document incomplet se charge au lieu
d'échouer.

**Variations aléatoires, priorité, spatialisation, liaisons et point de boucle** (ADR-0063, ADR-0064, ADR-0074), champs additifs : chaque clé n'est écrite que si
sa valeur diffère de son défaut, donc un `.sound` qui ne s'en sert pas garde exactement les clés
ci-dessus.

```json
{
  "id": "…",
  "name": "footstep",
  "audio_file_asset_id": "…",
  "volume": 0.8,
  "pitch": 0.0,
  "is_looped": false,
  "bus_name": "Sfx",
  "is_streaming": false,
  "priority": 20,
  "variation_audio_file_asset_ids": [ "…", "…" ],
  "variation_volume_min": 0.7,
  "variation_pitch_min": -0.1,
  "variation_pitch_max": 0.1
}
```

| Champ | Défaut | Sens |
|---|---|---|
| `variation_audio_file_asset_ids` | aucun | fichiers tirés en plus de `audio_file_asset_id` ; chacun doit être catalogué dans `AssetInfos.json` |
| `variation_volume_min` / `variation_volume_max` | 1 / 1 | facteur de volume tiré dans [min, max], borné à [0, 1] : la variation ne fait qu'atténuer |
| `variation_pitch_min` / `variation_pitch_max` | 0 / 0 | décalage de pitch en octaves tiré dans [min, max], borné à [-1, 1] |
| `priority` | 0 | priorité de vol de voix, 0..100 ; 0 = aucune (§4) |
| `exclusion_group` | vide | groupe de sons qui ne se superposent pas : lancer un son du groupe arrête les voix de ce groupe, quel que soit l'asset (ADR-0083). Casse ignorée, sans effet sur un flux |
| `exclusion_fade_seconds` | 0 | fondu que le son qui arrive donne aux voix qu'il arrête, 10 s au plus ; 0 = arrêt net. L'arrêt est net aussi si le backend est plein ou si la voix est en pause. Sous le repli MonoGame, le fondu avance par image |
| `spatial_mode` | `None` | `None`, `Spatial2D` ou `Spatial3D` (§5 quater) |
| `distance_model` | `InverseDistanceClamped` | modèle de distance d'OpenAL 1.1 (§5 quater) |
| `reference_distance` / `max_distance` / `rolloff_factor` | 1 / sans limite / 1 | réglages du modèle, en unités monde |
| `doppler_factor` | 0 | 0 = Doppler désactivé |
| `parameter_bindings` | aucune | liaisons de paramètres de jeu vers le volume ou le pitch (§5 quater), huit au plus |
| `loop_start_sample` | 0 | entier, en trames (un échantillon par canal) à partir du premier octet audio : la trame où une piste streamée et bouclée revient à la fin de ses données ; 0 = le début du fichier (§5) |

Les plages sont **relatives** à la valeur jouée : le facteur multiplie le volume, le décalage
s'ajoute au pitch. Le tirage est uniforme ; une plage inversée est triée au tirage, une plage
dégénérée (min = max) ne tire rien. Le fichier est tiré uniformément parmi le fichier principal et
les variations non vides, sans anti-répétition (le même fichier peut sortir deux fois de suite).
Le chargement est tolérant : une valeur d'un type inattendu (texte, `null`, objet) garde le défaut
avec un avertissement qui nomme l'asset et la clé ; une entrée de liste qui n'est pas un GUID est
ignorée de même. Un asset marqué streaming est refusé par `PlaySound` (journal étranglé, `AudioVoiceHandle.None`) : il se joue par
`MusicPlayer.Play` (§5), qui n'applique ni variations, ni priorité, ni groupe d'exclusion.

**Point de boucle** (`loop_start_sample`, ADR-0074). `SoundAsset.LoopStartSample` est un `long`, lu comme un entier
JSON exact (pas par un flottant : 16 777 217 reste 16 777 217) ; une valeur négative devient 0 ; un jeton d'un autre
type (texte, nombre à virgule, booléen) garde 0 avec un avertissement qui nomme l'asset et la clé. La clé n'est écrite
qu'à une valeur non nulle, juste après `is_streaming`. Elle ne sert qu'à un son à la fois bouclé et streamé : un son
résident l'ignore. L'inspecteur n'a pas de ligne pour ce champ (son champ numérique est flottant) : on le règle dans
le fichier `.sound` ; la copie d'aperçu de l'inspecteur le garde.

Dans l'éditeur : clic droit sur un dossier → **Create Sound**, puis double-clic pour ouvrir
le document (ADR-0307) : l'onglet montre la forme d'onde du fichier principal et les boutons Play et Stop (preview) ;
les paramètres sont dans l'Inspector tant que l'onglet est le document actif (fichier, fichiers de variation, volume,
pitch, plages de variation, priorité, groupe d'exclusion, loop, bus, mode spatial, modèle et distances, Doppler,
nombre de liaisons, streaming, avec Save et Reload). La liste
des bus propose les quatre bus du moteur puis les autres bus de l'asset de mixeur du projet (§2 ter) ;
un bus du `.sound` absent des deux s'affiche « (unknown bus) » sans être sélectionnable. La forme d'onde
de l'onglet dessine le fichier audio principal (décodé une fois à l'ouverture et au changement de
fichier, jusqu'à 64 Mo de fichier).

---

## 4. Jouer un son

```csharp
var audio = game.AudioSystemComponent.Service;
var asset = game.AssetContentManager.Load<SoundAsset>(soundAssetId);

// One-shot, avec les réglages de l'asset, rattaché au monde courant.
var voice = audio.PlaySound(asset, world);

// Avec surcharges : tout champ laissé à null garde la valeur de l'asset.
audio.PlaySound(asset, new SoundPlaybackOverrides(volume: 0.5f, isLooped: true), world);

// Fade out puis libération.
audio.StopWithFade(voice, 1f);
```

`PlaySound` retourne `AudioVoiceHandle.None` quand l'asset est cassé, le fichier introuvable ou
le backend saturé : c'est un log throttlé, jamais une exception. **Le code gameplay n'a pas à se
protéger d'un asset son cassé.**

Le paramètre `owner` porte la durée de vie : une voix appartenant à un monde est coupée par
`World.Clear()`, une voix sans propriétaire (UI, preview éditeur) survit aux changements de monde.

**Composition avec les variations.** Les surcharges remplacent les valeurs de l'asset, puis le
tirage des variations s'applique par-dessus (facteur de volume, décalage de pitch), et le résultat
est borné (volume dans [0, 1], pitch dans [-1, 1]). Un seul tirage par lecture : une voix en boucle
garde le sien. La source aléatoire est `AudioService.VariationRandom` (`Random.Shared` par défaut,
thread de jeu seulement), remplaçable pour un test ou un rejeu déterministe. Si le fichier tiré ne
se charge pas, rien ne joue (journal étranglé), sans repli sur un autre fichier. Chaque fichier
tiré est chargé et décodé à sa première lecture, sur le thread de jeu, puis reste en mémoire pour
la vie du fournisseur de clips.

**Priorités et vol de voix.** Quand toutes les voix du backend sont prises, un son sans priorité
est refusé. Un son de priorité `p > 0` (celle de l'asset, ou
`SoundPlaybackOverrides.Priority`, dont 0 retire la priorité) libère d'abord une voix déjà
terminée qui n'a pas encore été recyclée ; sinon il coupe la voix de priorité la plus basse
strictement inférieure à `p`, la plus ancienne à égalité, et prend sa place. Une voix sans
priorité, une voix streamée (musique) et une voix stéréo du backend ne sont jamais volées ;
`PlayClip`, `PlayClipStereo` et `PlayStream` jouent toujours sans priorité. Une voix en pause ou
en fondu peut être volée ; sa poignée devient périmée (`IsAlive` faux), et un émetteur en boucle de
basse priorité le voit par `IsPlaying`. `AudioService.StolenVoiceCount` compte les vols ; si le
backend refuse quand même la nouvelle voix après un vol (cas dégradé), c'est un refus et la
victime reste perdue. Il n'y a pas de voix virtuelles.

```csharp
// Ce son peut prendre la place d'une voix de priorité plus basse.
audio.PlaySound(asset, new SoundPlaybackOverrides(volume: 0.5f) { Priority = 30 }, world);
```

---

## 5. Musique streamée

```csharp
var music = game.AudioSystemComponent.Service.Music;

var track = music.Play(themeAsset, fadeInSeconds: 1f, world);
music.Stop(track, fadeOutSeconds: 2f);

// Deux pistes jouent en même temps pendant la transition.
var next = music.Crossfade(track, battleThemeAsset, durationSeconds: 2f, world);
```

Le fichier est lu par blocs et jamais chargé entièrement. La boucle **replace le lecteur au point de
boucle du son** (`loop_start_sample`, §3 ; 0 par défaut, le début du fichier) ; elle ne passe pas par
`IsLooped`, que MonoGame refuse sur une voix dynamique. Le premier passage joue tout le fichier, les
suivants repartent du point de boucle. Une lecture s'arrête toujours à la fin des données : chaque raccord
soumet donc un buffer plus court que les autres (la région bouclée restante), sans remplissage à travers
le raccord. Le point de boucle est vérifié une fois dans `Play` : à la fin des données ou au-delà, un
avertissement (soumis au délai unique du lecteur) et la boucle revient à 0. Une piste n'est
abandonnée qu'une fois sa file de buffers vidée, jamais sur une famine passagère.

**Profondeur de la file (ADR-0073).** `MusicPlayer.DefaultQueuedBufferTarget` vaut 24 buffers de 16 Kio, soit environ
2,2 s d'avance à 44,1 kHz stéréo 16 bits (environ 4,5 s à 22,05 kHz). À un raccord de boucle, le buffer court réduit
cette marge. Coût par piste jouée : 384 Kio de file, un anneau de
768 Kio côté travailleur et une lecture de 384 Kio, synchrone, dans `Play` ; le mélangeur logiciel accepte 64 buffers par
voix. `GetPosition` peut précéder le son entendu d'environ 2,2 s. La voix stéréo logicielle (§5 bis) garde sa propre
file, de 3 buffers d'environ 20 ms.

> **Unverified:** les mesures citées par l'ADR-0073 (marge de 2045 ms au pire raccord mesuré, 81 trames, piste 13 de
> l'extraction Alundra, contre 96 ms avec 3 buffers ; pire arrêt du thread de jeu de 351,5 ms, O-E19-63) viennent
> d'une campagne de mesure hors du dépôt ; le code ne les reproduit pas.

**Lecture hors du thread de jeu (ADR-0056).** Avec un backend réel (logiciel ou MonoGame), `Play`
ouvre le fichier, lit l'en-tête et remplit la première file de façon synchrone, puis un thread
« CasaEngine Audio Streaming » lit et boucle le fichier dans un anneau par piste ; `Update` ne
fait plus que transmettre les buffers prêts à la voix. Les faux backends des tests gardent la
lecture en ligne. En mode travailleur, `GetPosition` donne la position du dernier buffer transmis.

**Position jouée d'une voix en flux (ADR-0162).** `AudioService.GetStreamPlayedFrames(voice)` donne le nombre cumulé de trames (une par canal) que le backend a fini de jouer sur une voix créée par `PlayStream`. Elle est déduite de `GetPendingBufferCount` : le service garde, par voix, un anneau (alloué une fois, `StreamPositionHistoryCapacity` = 256 entrées) du total soumis après chaque buffer, et la position est le total au rang `soumis - en attente`. Elle vaut 0 tant qu'aucun buffer n'est consommé (voix non démarrée comprise), ne recule jamais, ne dépasse jamais ce qui a été soumis, reste figée en pause ou en famine, et vaut 0 pour une voix résidente, un handle périmé ou `None`. Granularité : un buffer soumis ; sur le backend logiciel un buffer compte comme consommé environ deux trames de sortie avant d'être audible ; sur MonoGame s'ajoute la latence du backend. Moins de 256 buffers en file par voix ; un buffer abandonné par le backend (journalisé) décale le compte. Elle sert à la vidéo ([video.md §3.1](video.md)) ; `MusicPlayer.GetPosition` mesure autre chose : jusqu'où le décodeur a lu dans le fichier.

**Exact played position of a streaming voice (ADR-0264, kept by ADR-0281).** The video player paces its picture on it when the backend has it, else on `GetStreamPlayedFrames` above.
`IAudioStreamPositionBackend` is an optional backend capability, detected by a type test like the other ones (ADR-0056); `IAudioBackend` is unchanged.
Its `TryGetPlayedFrames(voice, out long frames)` gives the source frames a streaming voice has pulled from its queue since it was created, at the rate of the stream, whatever the pitch and the output rate.

```csharp
var service = game.AudioSystemComponent.Service;

if (service.TryGetPlayedFrames(voice, out var frames))
{
    var seconds = frames / (double)sampleRate;
}
```

- **Who has it.** `SoftwareAudioBackend` does. `MonoGameAudioBackend` and `NullAudioBackend` do not: `AudioService.TryGetPlayedFrames` returns false, with 0, for them, and also for a stale handle and for a voice that is not a stream. `FakeAudioBackend` (tests) has it, with `ReportsPlayedFrames` to turn it off and `AdvancePlayedFrames(voice, frames)` to drive the position.
- **How the mixer counts.** `SoftwareMixer` counts the frames pulled in `RenderStreaming` and publishes the count once per block, together with the voice generation, in one `Volatile` store, like the consumed buffers. The game thread reads it without a lock and without allocating (`GetPulledFrameCount`).
- **What the count means.** It is 0 until the voice is started, and stays 0 (still a valid position) until the audio thread has applied the creation of the voice. It stands still in pause and on an underrun, and counts again when the voice is fed. At the rate of the output, `N` rendered frames give `N + 2` counted frames, because the 4-frame interpolation window pulls 3 frames on the first render: the count leads the audible position by about two frames of the stream, and it ignores the latency of the output device (see section 9).
- **Wrap.** The count is carried by 32 bits and wraps after 2^32 frames, about 24.8 hours at 48 kHz.
- **A stopped voice.** The position does not require the mixer to still hold the voice: a stopped stream that is still held reports its last count. A released handle gives false.

**Playing a reader (ADR-0264).** `MusicPlayer.Play(SoundAsset, ...)` opens a whole file by asset id. For a sound that is not an asset, for example a WAV stored inside another file, the caller opens a `WavStreamReader` and gives it to `MusicPlayer.Play(WavStreamReader reader, string busName, object owner, bool start)`:

```csharp
var window = new WindowedReadStream(fileStream, offset, length);   // [offset, offset + length) of the file
var reader = new WavStreamReader(window, ownsStream: true);
var track = music.Play(reader, "Music", owner, start: false);

music.Start(track);                          // starts a track created with start: false
music.TryGetPlayedFrames(track, out var f);  // false: no position; true with 0 before the start
```

- **`WindowedReadStream`** is a read-only, seekable view on a range of a readable and seekable stream. Its position 0 is the start of the range and its `Length` the length of the range; a seek before 0 throws `IOException`, a position past the end is allowed and reads return 0; the inner position is restored before each read, so it does not matter where the inner stream was left; `Read(Span<byte>)` does not allocate. It disposes the inner stream with itself by default. `WavStreamReader` reads it unchanged.
- **The track** is never looped, runs at the default voice parameters, and has every command of a track (`Stop`, `Pause`, `Resume`, `FadeVolume`). With `start: false` the voice is created and its queue filled, but it is silent and still until `Start`. `Start` does nothing for a track already started or a stale handle, and does not resume a paused track.
- **Ownership.** The player owns the reader from the call on, and disposes it when the track ends and when no track could start (voice refused, player disposed). `Play` returns `MusicTrackHandle.None` then. The owner given is the one of the voice, so `AudioService.StopVoicesOwnedBy(owner)` stops it and the track is dropped at the next `Update`.
- **End of a track.** A track that plays to its end is released by `MusicPlayer.Update`: the voice is stopped and the handle is stale, so `TryGetPlayedFrames` returns false. A caller that needs the position after the end keeps its last value.
- **Not used by the video player**, which plays its sound on a streaming voice of its own (ADR-0281, [video.md](video.md#31-sound)).

---

## 5 bis. Voix stéréo logicielles

Une voix mono ne peut porter qu'un couple (volume, pan) : sur DesktopGL, le pan d'une source mono
ne fait que tourner sa position OpenAL, ce qui ne donne jamais des gains gauche/droite choisis. Le
port Alundra a besoin des volumes gauche et droite exacts que l'original écrit par tonalité — une
**voix stéréo logicielle** joue un clip mono sur une voix de streaming stéréo que le moteur nourrit
lui-même, chaque frame de sortie étant `gauche = son × gainGauche`, `droite = son × gainDroite`.

```csharp
var voice = audio.PlayClipStereo(clip, AudioBusNames.Sfx, AudioVoiceParameters.Default, leftGain: 0.8f, rightGain: 0.2f);
audio.SetVoiceStereoGains(voice, leftGain: 0.5f, rightGain: 0.5f); // remix en direct
audio.GetVoiceStereoGains(voice, out var left, out var right);
```

`parameters.Volume` et `IsLooped` s'appliquent normalement (bus compris) ; `Pan` et `Pitch` sont
**ignorés**, les gains explicites en tenant déjà lieu. La voix retournée est une voix ordinaire
pour tout le reste : `Stop`, `StopVoicesOwnedBy`, `StopAll`, `Pause`, `Resume`, `FadeVoice`.

Un clip ne peut être joué en stéréo que s'il expose ses échantillons mono 16 bits
(`IAudioClipSamples`, porté par `PcmAudioClip` pour un clip mono) ; sinon `PlayClipStereo` renvoie
`AudioVoiceHandle.None`.

**Sous le backend logiciel (ADR-0056)**, un `PcmAudioClip` mono est joué par la capacité
`IStereoVoiceBackend` : une voix résidente dont les gains gauche et droite sont appliqués au
mixage, au bloc suivant, à n'importe quel débit, avec le rééchantillonnage cubique du mixeur. Les
limites ci-dessous ne valent alors plus ; elles restent celles des autres backends et des clips qui
ne sont pas des `PcmAudioClip`.

**Région de boucle et vitesse (ADR-0056).** `AudioVoiceParameters.WithLoopRegion(début, fin)` fait
boucler une voix résidente ou stéréo sur `[début, fin[` (en trames du clip, après une éventuelle
intro) ; `WithRateMultiplier(r)` (]0, 16]) multiplie la vitesse, au-delà de l'octave du pitch.
Toutes les méthodes `With*` les conservent. Le backend MonoGame ignore la région (boucle du clip
entier) et replie le multiplicateur sur son pitch borné à ±1 octave.

Limites du chemin historique (voir [ADR-0039](../decisions/0039-software-stereo-voices.md)) :

- Un changement de gain n'atteint que les buffers pas encore soumis : jusqu'à ~60 ms de latence à
  la profondeur de file par défaut, contre un changement immédiat côté PSX d'origine.
- MonoGame refuse une voix de streaming hors 8 000-48 000 Hz : un clip hors de cette plage est
  rééchantillonné par le moteur (facteur entier, interpolation linéaire en dessous, moyenne par
  blocs au-dessus), une approximation déclarée.
- La boucle reprend le clip entier, sans points de boucle.
- Le PCM mono de chaque clip chargé est gardé deux fois (dans le `SoundEffect` et pour la voix
  stéréo).

---

## 5 ter. Muet projet

Le mute est un **réglage projet**, pas un réglage utilisateur local (ADR-0040) : la clé
`IsAudioMuted` du fichier `.json` du projet mute le bus `Master`. Absente, elle vaut `false` ;
elle n'est écrite dans le fichier que si elle vaut `true`, donc un projet non muet garde un
fichier identique au bit près.

Appliquée au démarrage (le runtime charge le projet avant de créer `AudioSystemComponent`) et, côté
éditeur, à chaque ouverture de projet — muter `Master` coupe donc aussi les previews de l'éditeur,
puisque le bus `Editor` en descend. Accès en jeu :

```csharp
game.AudioSystemComponent.IsMuted = true; // mute Master et répercute dans les réglages projet
```

Pas d'interface utilisateur : le réglage s'édite dans le fichier projet. Autres réglages audio du projet :
`AudioBackend` (§1 bis), `IsMasterLimiterEnabled` (§2 bis) et `AudioMixerAsset` (§2 ter).

---

## 5 quater. Écouteur, spatialisation, Doppler et paramètres de jeu (ADR-0064)

**Écouteur.** Le point d'écoute vient d'un `AudioListenerComponent` (composant de scène, « Audio
Listener » dans « Add Component ») qui pousse sa pose monde dans `AudioService` chaque fois qu'elle
change ; son entité est toujours mise à jour (politique `DynamicDefault`). Le code peut aussi appeler
`AudioService.SetListener(source, pose)` et `RemoveListener(source)`. Le dernier écouteur enregistré
gagne ; un second écouteur est signalé une fois au journal ; quand il disparaît (détachement, entité
désactivée), le précédent reprend. **Sans écouteur, rien n'est spatialisé** : les sons jouent sans
spatialisation. C'est un état de chaque frame : un son spatial lancé avant l'arrivée de l'écouteur se
spatialise dès l'`Update` qui suit.

**Mode spatial par asset** (`spatial_mode`, §3) : `None` (défaut), `Spatial2D` (distances, directions
et vitesses projetées sur le plan X/Y, Z ignoré : un monde en pixels, +Y vers le haut) ou `Spatial3D`.
Seuls `PlaySoundAt(asset, position, overrides, owner)` et `SetVoicePosition(voice, position)`
spatialisent ; un asset spatial joué par `PlaySound` sans position, par une cinématique ou par la
prévisualisation de l'inspecteur joue comme un son non spatial. Positions en
`System.Numerics.Vector3`, en **unités monde** : la spécification ne fixe aucune unité, les distances
de l'asset se règlent dans celles du jeu.

**Atténuation.** Les modèles de distance de la spécification OpenAL 1.1
(<https://www.openal.org/documentation/openal-1.1-specification.pdf>, §3.4.1 à §3.4.6), formules
appliquées à la lettre, aucun code repris : `InverseDistance`, `InverseDistanceClamped` (défaut, celui
de la spécification), `LinearDistance`, `LinearDistanceClamped`, `ExponentDistance`,
`ExponentDistanceClamped`, `None`. Réglages par asset : `reference_distance` (défaut 1),
`max_distance` (défaut sans limite), `rolloff_factor` (défaut 1). Ajouts du moteur : le gain est
borné à [0, 1] (un volume ne dépasse jamais 1) ; une formule non évaluable (division par zéro,
dénominateur négatif ou nul du modèle inverse, référence égale au maximum en linéaire) n'atténue pas.

**Pan spatial.** Produit scalaire de la direction de la source avec le vecteur droit de l'écouteur
(sinus de l'azimut, sans distinction avant/arrière) ; la spécification ne définit pas le
panoramique, c'est un choix du moteur. Il remplace le pan propre de la voix tant que la voix est
spatiale et qu'un écouteur est actif (`SetVoicePan` est alors sans effet audible ; sans écouteur, le pan
propre s'applique de nouveau).

**Doppler** (désactivé par défaut) : `doppler_factor` de l'asset (0 = désactivé), formule de la
spécification (§3.5.2) ; vitesse du son `AudioService.SpeedOfSound`, défaut 343,3 **unités monde par
seconde** (la valeur de la spécification, pensée pour des mètres) : à régler selon l'échelle du jeu
(dans un monde en pixels, des vitesses ordinaires approchent 343,3 et saturent l'effet). Les vitesses
sont dérivées des poses poussées d'une frame à l'autre (nulles quand la pose n'a pas été poussée dans
la frame). Ajout du moteur : rapport borné à [0,25 ; 4]. Il n'y a pas de détection de téléportation :
un saut de position donne un rapport extrême, borné, pendant une frame.

**Paramètres de jeu.** Une liaison du `.sound` relie un paramètre nommé au volume ou au pitch :

```json
"parameter_bindings": [
  { "parameter": "intensity", "target": "Volume", "input_min": 0.0, "input_max": 1.0, "output_min": 0.3, "output_max": 1.0 },
  { "parameter": "intensity", "target": "Pitch",  "input_min": 0.0, "input_max": 1.0, "output_min": -0.3, "output_max": 0.3 }
]
```

L'entrée est bornée à sa plage, la sortie est interpolée linéairement (une plage d'entrée dégénérée
fait une marche) ; une sortie `Volume` est un facteur dans [0, 1], une sortie `Pitch` des octaves
dans [-1, 1] ; les liaisons de volume se multiplient, celles de pitch s'additionnent et la somme est
bornée à une octave. Un paramètre jamais écrit est neutre. Huit liaisons au plus par son.

```csharp
var intensity = audio.GetGameParameterIndex("intensity"); // une fois
audio.SetGameParameter(intensity, 0.8f);                   // à chaque changement, sans allocation
```

Registre de 64 paramètres ; `SetGameParameter(string, float)` ne crée le nom qu'une fois. Les pistes
de musique (`MusicPlayer`) reçoivent les liaisons de leur asset, pas la spatialisation. Le volume et
le pitch liés font partie des valeurs de départ de la voix : un son ou une piste liés ne jouent jamais
leur premier bloc à plein volume.

**Composition.** Gain de distance × facteurs des liaisons de volume, pan spatial, et rapport de vitesse
(Doppler × `2^somme` des liaisons de pitch) forment une modulation par voix, orthogonale au volume de
la voix, à ses fondus et aux bus. Sous le backend logiciel elle passe par un canal de dernières valeurs
au thread audio (capacité `IAudioVoiceModulationBackend`, aucune file, aucune attente) ; sous le
backend MonoGame, elle est repliée dans le volume et les paramètres envoyés, et le pitch total reste
borné à ±1 octave. Seuls les changements au-delà de petits seuils sont envoyés. `SetVoicePitch` et
`GetVoicePitch` règlent le pitch de base d'une voix.

**Composants.** La pose d'un écouteur ou d'un émetteur est lue dans la matrice monde sans échelle du
composant (`WorldMatrixNoScale`), qui compose les rotations des parents. Un composant placé au niveau
de l'entité (sans parent) garde sa propre matrice, comme le gizmo de l'éditeur ; dans une entité
enfant, la racine de l'entité parente est appliquée deux fois par le moteur (comportement existant).
Un émetteur ne suit son entité que si celle-ci est mise à jour (politique de tick).

---

## 6. Composant d'entité

`SoundEmitterComponent` pose un son sur une entité. C'est un **composant de scène** (ADR-0064) : il a
un transform, peut être racine ou enfant d'un composant de scène, et l'éditeur l'édite avec la section
Transform. Il apparaît automatiquement dans « Add Component ». Un émetteur sauvegardé sous l'ancienne
forme (sans transform ni enfants) se charge toujours, avec un transform identité.

| Propriété | Sens |
|---|---|
| `SoundAssetId` | asset `.sound` à jouer |
| `PlayOnStart` | joue dès l'entrée dans le monde |
| `IsLoopedOverride` | `null` garde la valeur de l'asset |
| `BusName` | vide garde le bus de l'asset |
| `VolumeOverride` | multiplie le volume de l'asset |
| `PitchOverride` | s'ajoute au pitch de l'asset |

Un asset marqué streaming part vers le `MusicPlayer`, les autres deviennent une voix normale.
Détacher le composant coupe le son.

Les surcharges du composant composent avec les variations de l'asset (§4) : `VolumeOverride` et
`PitchOverride` donnent la valeur de base, le tirage s'applique par-dessus. Le composant joue avec
la priorité de l'asset. Si l'asset a un mode spatial, l'émetteur joue à sa position monde
(`PlaySoundAt`) et la suit quand elle change (§5 quater) ; sinon il joue comme un son non spatial.

**Sons des événements d'animation** ([ADR-0362](../decisions/0362-an-animation-event-can-play-a-sound.md)).
Un événement de `.skeletonAnim` peut porter un `sound` que `SkinnedMeshComponent` joue lui-même,
sur un os ou à la racine de l'entité, avec suivi et groupe par composant : voir
[skinned-mesh-animation.md](skinned-mesh-animation.md). Le volume de l'événement multiplie celui de
l'asset, puis le tirage s'applique ; la voix appartient au monde.

**Préchargement.** `AudioService.PreloadSound(asset)` charge tout de suite, par le fournisseur de
clips, le fichier principal et les variations de l'asset, pour que la première lecture ne lise aucun
fichier. Il rend le nombre de fichiers chargés ; sans fournisseur, pour un son streamé ou après
`Dispose`, il ne charge rien. Le composant de maillage animé l'appelle pour les sons de ses événements.

---

## 7. Cutscenes

Quatre actions sont disponibles :

| Action | Bloquante ? | Champs |
|---|---|---|
| `PlaySound` | non | `sound_asset_id`, `volume`, `bus_name`, `lifetime` |
| `PlayMusic` | non | `sound_asset_id`, `fade_in_seconds`, `crossfade`, `lifetime` |
| `StopMusic` | non | `fade_out_seconds` |
| `FadeMusic` | **oui** | `target_volume`, `duration_seconds` |

Les trois premières sont non bloquantes : une cutscene veut en général un son **par-dessus** une
action, pas à la place. `FadeMusic` attend la fin de la rampe, parce que l'action suivante doit
démarrer sur le nouveau niveau ; elle ramène le volume du bus `Music` à `target_volume` (borné à [0, 1]) sur
`duration_seconds`, elle n'agit pas piste par piste. `StopMusic` appelle `MusicPlayer.StopAll(fade_out_seconds)` ;
`PlayMusic` avec `crossfade` arrête d'abord les pistes en cours avec le fondu de `fade_in_seconds`.

`PlaySound` compose avec les variations de l'asset comme l'émetteur (§6) : `volume` multiplie le
volume de l'asset, puis le tirage s'applique ; le son joue avec la priorité de l'asset.

**Durée de vie** (`lifetime`, [ADR-0161](../decisions/0161-a-cutscene-sound-or-music-can-outlive-its-world.md)).
Par défaut (`"World"`, clé absente du fichier) la voix appartient au monde courant : `ChangeWorld`
vide ce monde et `StopVoicesOwnedBy` l'arrête. Avec `"lifetime": "Game"`, la voix n'a pas de
propriétaire (`owner` nul de `PlaySound` et de `MusicPlayer.Play`) et survit au changement de
monde. Une voix `Game` s'arrête par `StopMusic` (qui coupe toutes les pistes, comme un
`PlayMusic` en `crossfade`), par son groupe d'exclusion (ADR-0083), par la fin d'une session
play-in-editor ou par la libération du service audio. **Limites** : il n'y a pas d'action
`StopSound`, donc un son `Game` en boucle ne s'arrête que par son groupe d'exclusion ; seuls les
sons des deux actions sont concernés (pas `SoundEmitterComponent` ni les écrans UI). Exemple :
`Projects/CutsceneAudioLifetimeSample` (données testées ; l'écoute n'a pas été vérifiée).

---

## 8. Play-in-editor

L'éditeur et le jeu partagent le même processus et le même périphérique. La règle :

- **Stop** coupe toutes les voix du jeu, y compris celles qu'aucun monde ne possède ;
- **Pause** met ces voix en pause (un `TimeScale` à zéro gèle la simulation, pas le matériel
  audio) et **Resume** ne relance que ce que la pause de session avait arrêté ;
- le bus **`Editor`** est épargné dans les deux cas : une preview d'asset survit au Stop et reste
  audible pendant une session ;
- la preview de l'inspecteur de son joue **sans priorité** : elle ne vole jamais une voix du jeu,
  et elle est refusée quand toutes les voix sont prises. Elle tire les variations à chaque appui.
  Le bus `Editor` reste hors des groupes d'exclusion : une preview n'arrête aucune voix du jeu, et un son du jeu n'arrête pas une preview ;
- une seule preview joue à la fois dans tout l'éditeur (`EditorAudioPreviewPlayer`, porté par
  `HostedEditorGameAdapter.AudioPreview`) : lancer celle d'un onglet (`.sound`, `wav`, `ogg`) arrête celle d'un autre onglet,
  dont la ligne de statut l'indique ; Stop et la fermeture d'un onglet n'arrêtent que sa propre preview, la perte du focus rien ;

---

## 9. Limites connues (V1)

- **Pas de MP3, de FLAC ni d'Opus.** Ce seraient de nouvelles dépendances (question ouverte O13 du
  plan). Le `.mp3` n'est pas annoncé comme jouable dans le Content Browser. Convertir en `.wav` ou
  en `.ogg`.
- **Streaming : WAV PCM 16 bits uniquement.** C'est le format du contrat
  `IAudioBackend.SubmitBuffer`. Une piste **Ogg** marquée streaming est refusée avec un message
  clair : NVorbis alloue à chaque paquet décodé, ce que les règles du moteur interdisent pour le
  streaming (question ouverte O11). Un `.ogg` se joue donc en clip résident (`is_streaming` à faux).
- **Clips résidents** : WAV PCM entier 8/16/24/32 bits, flottant 32 bits (`WAVE_FORMAT_EXTENSIBLE`
  compris), ADPCM Microsoft (étiquette 2) et IMA/DVI (étiquette 0x11), Ogg Vorbis ; mono ou stéréo.
  L'ADPCM dans `WAVE_FORMAT_EXTENSIBLE` et les autres étiquettes (MP3 dans un WAV, a-law…) sont
  refusés avec une erreur consignée.
- **Backend MonoGame : streaming entre 8 000 et 48 000 Hz.** Limite de `DynamicSoundEffectInstance`
  (`MonoGameAudioBackend.MinStreamingSampleRate` / `MaxStreamingSampleRate`) : une piste hors plage
  est refusée avec un log throttlé, sans exception ni voix perdue. Le backend logiciel n'a pas cette
  limite. Sur le chemin historique (§5 bis), les voix stéréo rééchantillonnent encore par facteur
  entier.
- **Spatialisation** (§5 quater) : un seul point d'écoute ; pas de cône directionnel, de gain
  d'écouteur, de gain minimal ou maximal par source, ni de HRTF ; les pistes de musique et les sons de
  cinématique ne sont pas spatialisés ; pas de détection de téléportation pour le Doppler ; le mode
  spatial vient de l'asset seul (pas de surcharge par l'émetteur). les liaisons de paramètres ne
  s'éditent pas dans l'inspecteur (le fichier `.sound` seulement).
- **Débranchement du périphérique** : le son s'arrête jusqu'au relancement du jeu (pas de reprise automatique,
  statu quo décidé : D27 de [audio-modern-tasks.md](../tasks/audio-modern-tasks.md)).
  Si le thread audio meurt, le backend logiciel devient muet sans faire attendre le jeu.
- **Limite de voix.** 64 par défaut côté backend. Au-delà, la voix est refusée avec un log
  throttlé, jamais une exception, sauf pour un son de priorité explicitement plus haute qu'une voix
  en cours, qui la vole (§4). Voix sans priorité et voix streamées jamais volées ; pas de voix
  virtuelles (une voix volée est perdue, elle ne reprend pas) ; pas de délai ni de séquence de
  sons.
- **Point de boucle** (§3, §5) : un seul point, celui du début de la boucle ; pas de point de fin (la boucle part de la
  fin des données), pas de fondu de raccord du moteur (il se cuit dans le fichier) ; un son résident ignore la clé ;
  pas de ligne d'inspecteur. Une région bouclée plus courte qu'un buffer fait soumettre des buffers courts, donc
  une file moins profonde en durée (le cas extrême, un point sur la dernière trame, soumet des buffers d'une trame).
- **Variations** : pas d'anti-répétition du fichier tiré ; un fichier de variation est chargé à sa
  première lecture, sur le thread de jeu (à-coup possible pour un gros fichier), et reste en
  mémoire ensuite.
- **Effets, départs, ducking et limiteur : backend logiciel seulement** (§2 bis). Sous le backend
  MonoGame, la sortie est seulement écrêtée.
- **Asset de mixeur** (§2 ter) : un bus ne se retire, ne se renomme ni ne se reparente pas à chaud ;
  après un changement de projet dans l'éditeur, les bus du projet précédent restent vivants (remis à
  leur volume d'origine, sans effet ni départ) jusqu'au redémarrage. Les muets ne sont pas dans
  l'asset. Le dessin d'un gros Ogg décode tout le fichier (comme sa lecture, l'Ogg étant résident).
- **Latence du backend logiciel** (ADR-0133) : en mode rappel, le tampon du périphérique que
  Windows accorde, plus l'attente du prochain appel d'OpenAL Soft (environ 10 ms). La latence de
  Windows et du matériel après OpenAL Soft n'est pas mesurée. À la fin d'une fenêtre de
  500 ms après le départ (`OpenAlLatencyWindow.WindowMilliseconds`), la sortie consigne une ligne
  `OpenAL audio output: mode=…, sample rate=…, device latency=…, lead=…` (et le seuil des
  sous-alimentations en mode rappel).

  > **Unverified:** la mesure faite sur le PC de l'auteur, à 48 kHz : 22 ms de tampon (60 ms sans le `alsoft.ini`
  > du moteur), donc environ 22 à 32 ms entre la demande d'un son et sa sortie d'OpenAL Soft. C'est un résultat
  > de mesure sur une machine, que le code ne reproduit pas.
- **Sous-alimentations en mode rappel** : une estimation, pas un compte du périphérique. Un appel
  d'OpenAL Soft qui arrive plus tard que le seuil après le précédent est compté ; le seuil est la
  plus grande des valeurs entre la plus grande latence du périphérique lue pendant la fenêtre et
  deux fois la durée de la plus grande demande. Une pause du ramasse-miettes doit tenir dans le
  tampon du périphérique.

  > **Unverified:** le résultat de deux passages de 60 s du mode stress (ramasse-miettes forcé toutes les 500 ms) :
  > 1 coupure estimée dans la première seconde du premier, 0 ensuite, et le choix de l'auteur de garder le tampon
  > de 22 ms. Mesure sur une machine, que le code ne reproduit pas.
- **Perte du périphérique en mode rappel** : OpenAL Soft n'appelle plus le rappel. Le thread
  « CasaEngine Audio » lit `ALC_CONNECTED` à chaque passage ; une fois le périphérique perdu, il
  consigne une ligne et rend lui-même le mixeur au rythme du périphérique, dans un tampon jeté :
  les commandes du jeu sont vidées, les voix avancent et finissent, la sortie reste disponible.
  Pas de réouverture. Ce thread se réveille au rythme de la minuterie Windows :
  un appel du jeu qui trouverait l'anneau de commandes plein attendrait jusqu'à ce délai.

  > **Unverified:** la valeur « environ 15,6 ms » de cette minuterie : elle dépend de la résolution de minuterie de
  > Windows (le code ne fait qu'un `Thread.Sleep` dans `OpenAlAudioOutput`).
- **Played position of a streaming voice** (ADR-0264, section 5): the software backend only; the MonoGame backend has none. The count leads the audible position by about two frames of the stream and ignores the output latency, and it wraps after 2^32 frames. A device that stops consuming freezes it.
- **Pas de persistance des volumes utilisateur.** Les réglages de bus ne sont pas sauvegardés.
- **La sortie vers la carte son n'est pas couverte par les tests automatiques.** Le mixeur logiciel
  l'est, à l'échantillon près, hors ligne ; la sortie OpenAL passe par le mode stress de la démo.

---

## 10. Évolutions prévues

Les évolutions non construites (streaming Ogg, persistance des volumes du joueur, séquenceur SEQ/VAB et XA du
module PSX) sont dans [audio-system-design-notes.md](audio-system-design-notes.md).

---

## 11. Démo

`AudioDemo` dans `CasaEngine.Demos` :

| Touche | Effet |
|---|---|
| `Espace` | joue le SFX une fois |
| `L` | boucle le SFX / l'arrête |
| `U` | fade out du SFX bouclé (1 s) |
| `S` | arrête tout |
| `B` | bip mono sur une voix stéréo logicielle : gauche seule, puis droite seule, puis les deux (un pas par appui) |
| `P` | démarre la musique (fade in 1 s) / la fade out (2 s) |
| `C` | crossfade vers l'autre piste (2 s) |
| `Q` | point de boucle (E19.L-a) : joue / arrête `loop_point_demo.sound`, un flux de 3 s à 44,1 kHz dont la boucle repart à 1 s (`loop_start_sample` 44 100). À entendre : un ton de 440 Hz une seule fois, puis des bips de 660 Hz toutes les 0,5 s sans fin, sans trou ni clic au raccord ; la position affichée revient d'environ 3 s à 1 s (elle précède le son d'environ 2 s, la profondeur de la file). Le WAV (`CasaEngine.Demos/Content/Audio/loop_point_demo.wav`, 529 260 octets) est versionné avec la démo |
| `PagePréc` / `PageSuiv` | volume du bus `Music` |
| `Haut` / `Bas` | volume du bus `Master` |
| `Gauche` / `Droite` | volume du bus `Sfx` |
| `M` / `N` | mute `Master` / `Sfx` |
| `R` | Réverbération : envoi de `Sfx` vers un bus de retour `DemoReverb` (enfant de Master, `ReverbEffect`), niveau 0,5, activé ou désactivé (backend logiciel seulement) |
| `T` | Filtre passe-bas à 600 Hz (`BiquadFilterEffect`) inséré sur le bus `Music`, activé ou désactivé (backend logiciel seulement) |
| `D` | Ducking (`DuckingEffect`) de `Music` par `Sfx`, activé ou désactivé : lancer la musique (`P`) puis un son (`Espace` ou `L`) pour entendre la musique baisser (backend logiciel seulement) |
| `G` | mode stress : SFX en boucle et musique, allocations massives et ramasse-miettes forcé toutes les 500 ms, avec le SPU PSX, une réverbération en départ et le limiteur du Master actifs ; arrêt par un second appui |
| `V` | joue `menu_click_varied.sound` : volume tiré dans [0,6 ; 1], pitch dans [-0,15 ; 0,15] octave |
| `J` | remplit toutes les voix libres de boucles du clic à faible volume, de priorité 1 (`S` les arrête) |
| `H` | joue le clic avec la priorité 10 : après `J`, il vole une boucle de priorité 1 ; `Espace` (sans priorité) est refusé |
| `O` | son spatial 3D (boucle du clic) en orbite autour de l'écouteur posé à l'origine : le pan passe de droite à gauche, le volume suit la distance (rayon de 2 à 12 unités sur 8 s) ; second appui : arrêt |
| `K` | Doppler activé ou coupé sur ce son (`SpeedOfSound` à 16 unités/s pour la démo : seule la variation du rayon le rend audible) ; la voix est relancée |
| `I` | paramètre de jeu `demo_intensity` à 0, 0,5 puis 1, lié au volume (0,3 à 1) et au pitch (−0,3 à +0,3 octave) du son spatial |

> **Unverified:** l'offset 60 des données du WAV et sa génération par `docs/plan-e19-loop-annexe/la-1008/gen_loop_point_demo.py`
> « du dépôt parent » (D-E19-107) : ce script n'est pas dans ce dépôt.

L'écran affiche le backend actif et le nombre de voix (actives, refusées, volées) ; avec le backend
logiciel, aussi l'avance, le débit de sortie et le compteur de sous-alimentations.

Mode stress sans clavier, depuis `CasaEngine.Demos/bin/Debug/net9.0-windows/` :

```bash
CASAENGINE_START_DEMO="Audio demo" CASAENGINE_AUDIO_BACKEND=Software CASAENGINE_AUDIO_STRESS_SECONDS=60 ./CasaEngine.Demos.exe
```

Le jeu se ferme seul ; `log.txt` contient une ligne `Audio stress: backend=… elapsed=… underruns=…`
par seconde, puis `Audio stress done: backend=… seconds=60 underruns=… gc=…`.
