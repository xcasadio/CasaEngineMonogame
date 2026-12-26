# Proposal

## Why

Les musiques des jeux sont en WAV : environ 10 Mo par minute. Un des projets de l'auteur en a 1 349 Mo ; en Ogg, il en aurait environ 153 ([mesures](../../../docs/audits/ogg-music-measures.md)).

Le moteur lit déjà un Ogg, mais seulement chargé en entier. Une musique de cinq minutes prend alors environ 50 Mo de mémoire. Un Ogg marqué « en flux » est refusé (`CasaEngine/Framework/Audio/Streaming/MusicPlayer.cs`, `OpenReader`).

**Le gain est la place sur le disque, pas la mémoire.** Une musique en WAV est déjà lue au fur et à mesure et tient dans environ 1,2 Mo.

## What Changes

- Un `.sound` avec `is_streaming: true` accepte un fichier Ogg Vorbis, décodé au fur et à mesure.
- La boucle revient à la trame exacte. Une fin de boucle devient possible, avec une clé facultative : `loop_end_sample`.
- Une musique qui manque de données est signalée une fois, et comptée dans le panneau Audio.
- L'éditeur joue l'aperçu d'un `.ogg`, ce qui échoue aujourd'hui, et dessine la forme d'onde d'un long Ogg sans le charger en entier.
- Un petit outil hors du moteur encode un WAV en Ogg et vérifie le nombre de trames.
- Nouvelle dépendance du moteur, à approuver : **VorbisPizza 1.4.2** (MIT, code géré).

Ne change pas : les WAV, les bruitages chargés en entier, les fichiers `.sound` existants. Aucun fichier n'est converti sans demande.

**Hors périmètre** : les convertisseurs des jeux ([design.md](design.md) dit ce qu'ils auraient à faire), les vidéos, MP3, FLAC et Opus, la lecture d'une musique depuis une position donnée, la reprise d'une musique dans une sauvegarde de partie.

## Capabilities

### New Capabilities

- `music-streaming` : lecture des musiques au fur et à mesure, en WAV et en Ogg, avec leur boucle.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `CasaEngine/Framework/Audio/Streaming/`, `SoundAsset.cs`, `AudioService.cs`, `CasaEngine.csproj`, `Directory.Packages.props`.
- **Éditeur** : `EditorAssetJsonSerializer.cs`, `AudioWaveformBuilder.cs`, `SoundAssetInspectorPanel.cs`, `AudioProfilerModel.cs`, `EditorRemoteSoundCommands.cs`.
- **Démo** : `AudioDemo`.
- **API publique** : seulement des ajouts. `MusicPlayer.Play(WavStreamReader, …)` reste.
- **Format** : une clé facultative dans `.sound`, écrite seulement si elle est différente de 0.

## Documentation Impact

- **Engine** : `audio-system.md`, `audio-system-design-notes.md`, `audio.md`, `demos-and-samples.md`, `README.md`.
- **Editor** : `audio-editor.md`, `audio-profiler-panel.md`.
- **Architecture** : `docs/architecture/audio.md`.
- **Tutorials** : `docs/tutorials/sound-and-mixer.md`.
- **ADR** : 0547 (décodeur et lecture en flux ; amende 0057 et 0061) et 0548 (fin de boucle ; complète 0074 et 0419).
- **Screenshots** : Inspector d'un `.sound` et panneau Audio.
- **Examples** : `AudioDemo`.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, `docs/documentation-coverage.md` (S20) et relecture indépendante.
