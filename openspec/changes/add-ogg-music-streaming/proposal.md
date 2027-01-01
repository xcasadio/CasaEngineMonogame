# Proposal

## Why

Les musiques des jeux sont en WAV : environ 10 Mo par minute. Un des projets de l'auteur en a 1 349 Mo ; en Ogg de la meilleure qualité, il en aurait entre 300 et 490 ([mesures](../../../docs/audits/ogg-music-measures.md)).

Le moteur lit déjà un Ogg, mais seulement chargé en entier. Une musique de cinq minutes prend alors environ 50 Mo de mémoire. Un Ogg marqué « en flux » est refusé (`CasaEngine/Framework/Audio/Streaming/MusicPlayer.cs`, `OpenReader`).

**Le gain est la place sur le disque, pas la mémoire.** Une musique en WAV est déjà lue au fur et à mesure et tient dans environ 1,2 Mo.

## What Changes

- Un `.sound` avec `is_streaming: true` accepte un fichier Ogg Vorbis, décodé au fur et à mesure.
- La boucle revient à la trame exacte. Plus tard, une fin de boucle facultative : `loop_end_sample`.
- Une musique qui manque de données est signalée une fois, et comptée dans le panneau Audio.
- L'éditeur joue l'aperçu d'un `.ogg`, ce qui échoue aujourd'hui, et, plus tard, dessine la forme d'onde d'un long Ogg sans le charger en entier.
- Le guide du moteur dit aux auteurs de convertisseurs quel Ogg et quel `.sound` écrire.
- Nouvelle dépendance du moteur, approuvée : **VorbisPizza 1.4.2** (MIT, code géré).
- Le lecteur Ogg n'a rien de propre à Windows.

« Plus tard » : reporté par l'auteur le 2026-12-26 (groupe 2 de [tasks.md](tasks.md)).

Ne change pas : les WAV, les bruitages chargés en entier, les fichiers `.sound` existants. Ni le moteur ni l'éditeur n'encode de l'Ogg : c'est le travail du convertisseur de chaque jeu (décision de l'auteur, 2026-12-26).

**Hors périmètre** : les convertisseurs des jeux ([design.md](design.md) D9 dit ce qu'ils auraient à faire), les vidéos, MP3, FLAC et Opus, la lecture d'une musique depuis une position donnée, la reprise d'une musique dans une sauvegarde de partie.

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
- **ADR** : 0549 (décodeur et lecture en flux ; amende 0057 et 0061) et un second, numéro à attribuer (fin de boucle ; complète 0074 et 0419).
- **Screenshots** : Inspector d'un `.sound` et panneau Audio.
- **Examples** : `AudioDemo`.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, `docs/documentation-coverage.md` (S20) et relecture indépendante.
