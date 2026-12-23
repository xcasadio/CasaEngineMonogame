# Proposal

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

## Questions pour l'auteur

**Accord de l'auteur, 2026-12-23** : plan approuvé, avec l'option recommandée pour chaque question (Q1 : A).

**Q1. Que faire avec le backend audio de repli (MonoGame) ?**
Il joue les sons par OpenAL, sans mixeur du moteur : il n'y a pas de sortie finale à replier.
- A (recommandée) : le mono n'a pas d'effet, et une ligne de journal le dit une fois. Le limiteur du Master suit déjà cette règle.
- B : approcher le mono en forçant le panoramique de chaque voix au centre. Les fichiers stéréo resteraient stéréo.

## Why

Un joueur avec une seule enceinte, un seul écouteur ou une audition différente d'une oreille à l'autre perd une partie d'un son stéréo. Une sortie mono est une option courante d'accessibilité. Le moteur n'en a pas.

Origine du besoin : changement `add-options-menu-and-saves` du dépôt dbz-legends-decomp (réglage « stéréo / mono »).

## What Changes

**Faits vérifiés**
- Aucun réglage mono n'existe dans `CasaEngine/Framework/Audio`, et aucun changement OpenSpec ouvert ne le couvre.
- Le mixeur logiciel finit par le limiteur du Master puis l'écrêtage (`CasaEngine/Framework/Audio/Software/SoftwareMixer.cs:1182`). La sortie est stéréo, en flottants.
- Un réglage de sortie passe déjà du jeu au mixeur par une commande : `TrySetMasterLimiter` (`IAudioBusBackend.cs:125`, `SoftwareMixer.cs:691`).
- Le backend logiciel est le défaut ; MonoGame est le repli (`docs/engine/audio-system.md`, §1 bis).
- Une capacité que tous les backends n'ont pas est une interface à part, comme `IAudioMeteringBackend`.

**Périmètre**
- Un mode de sortie, stéréo ou mono, sur `AudioService`. Stéréo par défaut.
- En mono, les deux canaux portent la même moyenne des deux canaux du mixage final.
- Le changement est immédiat, sans coupure ni clic.

**Hors périmètre**
- L'enregistrement du choix du joueur : `add-user-settings`.
- Un mono par bus, une balance gauche / droite.
- Une clé dans le fichier de projet : c'est un choix du joueur, pas du projet.

## Capabilities

### New Capabilities

- `audio-output-mode` : le mode de sortie stéréo ou mono du mixage final.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `AudioService.cs`, `Backends/SoftwareAudioBackend.cs`, `Software/SoftwareMixer.cs`, `Software/MixerMessages.cs`, une nouvelle interface de capacité dans `CasaEngine/Framework/Audio/`, `ProjectAudioSettings.cs`.
- **Démo** : la démo audio de `CasaEngine.Demos`.
- **Documentation** : `docs/engine/audio-system.md`, un ADR.
- **Compatibilité** : ajout seulement. Aucun format de fichier ne change, et la sortie stéréo reste identique à l'octet.
- **Dépendances** : aucune. `add-user-settings` s'en sert.
