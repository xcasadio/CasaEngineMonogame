# Proposal

## Why

Étape 5 de l'[audit des assets](../../../docs/audits/assets-and-packaging-audit.md) (défauts P9, P11 et P12). Trois petites pertes, chacune corrigeable seule : une image gardée en double, des sons gardés jusqu'à la fin du jeu, un fichier relu à chaque apparition d'une entité.

## Faits vérifiés (`d7474c7ac`)

- **Image en double.** `Texture.LoadMipmapped` (`CasaEngine/Framework/Assets/Textures/Texture.cs`) prend l'image partagée, en fait une copie avec mipmaps, puis rend l'image. Elle reste en mémoire jusqu'au prochain changement de monde. Mesuré par l'audit : 36 Mo réservés au lieu d'environ 22 pour 2048 × 2048.
- **Sons.** `AssetContentManagerAudioClipProvider` garde un handle par son jusqu'à `Dispose`, donc jusqu'à la fin du jeu. Son commentaire annonce une libération par monde, jamais faite.
- **Entités.** `World.SpawnEntity` et `EntityReference` relisent le fichier par `LoadCopy<Entity>` à chaque apparition.

Mesure du 2027-01-01, hors du dépôt : moteur en Release du 2026-12-31, fichiers déjà dans le cache de Windows, tests d'autres lots en cours. Médianes de 40 essais par entité :

| Une apparition (lecture et copie, sans l'entrée dans le monde) | 6 entités de RPGDemo | 60 entités du Projet A |
|---|---|---|
| Aujourd'hui | 0,15 ms, 72 Ko alloués | 0,23 ms, 170 Ko alloués (318 au plus) |
| Texte JSON déjà analysé et gardé | 0,019 ms | 0,034 ms |
| Objet gardé, puis copié | 0,001 ms, 4 Ko | 0,004 ms, 9 Ko |

**Conclusion : le gain des entités est petit.** Dix apparitions dans la même image coûtent environ 2 ms. La tâche ne sert qu'aux jeux qui font apparaître beaucoup d'entités. Elle est donc facultative.

## What Changes

- L'image d'origine d'une texture avec mipmaps est libérée tout de suite si personne d'autre ne s'en sert.
- Un son inutilisé pendant un monde entier est libéré au changement de monde suivant, sauf s'il joue encore.
- Facultatif : le JSON analysé d'une entité est gardé jusqu'au changement de monde, et relu si le fichier change.

## Hors périmètre

- Le chargement en arrière-plan, le moment du nettoyage (ADR-0036), les musiques en flux, qui ne sont pas gardées.
- Garder l'objet `Entity` au lieu de son JSON : plus rapide de 0,03 ms, mais chaque composant, y compris ceux des jeux, devrait alors ne rien partager avec sa copie.

## Capabilities

### New Capabilities

- `asset-memory` : quand le moteur libère les images et les sons, et ce qu'il garde pour les entités.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `Texture.cs`, `AssetContentManager.cs`, `AssetContentManagerAudioClipProvider.cs`, `AudioService.cs`, `GameManager.cs`.
- **Éditeur, formats, convertisseurs, fichiers des jeux** : aucun changement.
- **Jeux existants** : un son qui n'a pas servi pendant un monde entier est relu à sa prochaine utilisation.

## Documentation Impact

- **Engine** : `texture-mipmaps.md`, `audio-system.md`, `assets.md`.
- **Editor** : aucun.
- **Architecture** : `assets.md`, `audio.md`.
- **Tutorials** : aucun.
- **ADR** : un, numéro à attribuer (libération des sons par monde ; complète ADR-0037). Le JSON gardé des entités en demande un second si la tâche 1.3 est retenue.
- **Screenshots** : aucune.
- **Examples** : aucun.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, lignes S09 et S20 de `docs/documentation-coverage.md`.
