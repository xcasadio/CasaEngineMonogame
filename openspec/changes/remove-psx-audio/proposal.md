# Proposal

## Why

Le moteur contient une puce sonore de PlayStation simulée. Aucun jeu ne s'en sert pendant qu'il tourne : seuls deux convertisseurs l'utilisent, hors ligne, pour fabriquer des WAV ([audit](../../../docs/audits/psx-audio-audit.md), §3). L'auteur a accepté le 2026-12-26 de la sortir du moteur.

## What Changes

- Un projet partagé, `PsxSpuCore`, dans le dépôt `PsxSdkMonogame`, reçoit le calcul de la puce et ses tests.
- Les deux convertisseurs qui s'en servent passent sur ce projet, avec des WAV identiques octet pour octet.
- **BREAKING** : le moteur perd ensuite la puce, sans version `[Obsolete]` : le dossier `CasaEngine/Framework/Audio/Psx/`, `AudioService.TryCreatePsxSpu`, `IAudioBusBackend.TrySetPsxSpuBus`, `IPsxSpuHost` et les commandes de la puce dans le mixeur.
- La démo audio perd son essai de la puce, et le panneau Audio de l'éditeur sa ligne « SPU ».
- Règle pour les portages : musiques avec leur réverbération gravée ; bruitages secs, avec la réverbération du moteur seulement là où le jeu d'origine en avait.

Ce qui reste dans le moteur : WAV et Ogg, voix stéréo, points de boucle, bus, effets, réverbération, limiteur, vidéo MDEC.

**Hors périmètre** : les deux autres portages qui ont leur propre simulation. L'un passera sur l'outil partagé plus tard, avec écoute. L'autre reste comme il est ; ses musiques trop longues sont étudiées à part. La lecture des musiques Ogg en flux est un chantier à part, plus tard.

## Capabilities

### New Capabilities

- `game-audio-scope` : ce que le moteur joue pendant un jeu, et ce qui doit être préparé avant, à la conversion.

### Modified Capabilities

Aucune : aucune spec actuelle ne parle de la puce.

## Impact

- **Runtime** : environ 1 800 lignes supprimées dans `CasaEngine/Framework/Audio/`, et les branchements dans `AudioService`, `SoftwareAudioBackend`, `SoftwareMixer`, `MixerMessages` et `IAudioBusBackend`.
- **Éditeur** : `CasaEngine.Editor/Controls/AudioProfilerModel.cs`.
- **Démo** : les trois fichiers `CasaEngine.Demos/Demos/AudioDemo*.cs`.
- **Tests** : cinq fichiers de calcul déplacés dans l'outil, deux fichiers supprimés, deux tests retirés d'autres fichiers.
- **Convertisseurs** : chaque projet épingle sa version du moteur. Rien ne casse chez lui tant qu'il n'avance pas cette version.
- **Fichiers de jeu** : aucun format ne change.

## Documentation Impact

- **Engine** : supprimer `docs/engine/psx-spu.md` ; mettre à jour `audio-system.md`, `audio-system-design-notes.md`, `audio.md`, `demos-and-samples.md` et `README.md`.
- **Editor** : `docs/editor/audio-profiler-panel.md`.
- **Architecture** : `docs/architecture/audio.md` et sa ligne dans `README.md`.
- **Tutorials** : `docs/tutorials/sound-and-mixer.md`, qui cite la ligne « SPU » de la démo audio.
- **ADR** : 0540. Il remplace 0058, 0084, 0230 et 0263, et 0062 pour ses tables (son réglage du limiteur reste). Il amende 0059 et 0061.
- **Screenshots** : refaire celles du panneau Audio et de la démo audio où la puce est visible.
- **Examples** : `AudioDemo`.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, `docs/documentation-coverage.md` et relecture indépendante.
