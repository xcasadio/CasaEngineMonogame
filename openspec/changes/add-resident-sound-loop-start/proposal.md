# Proposal

## Why

Un son en boucle a souvent une attaque, puis une partie qui se répète : moteur, alarme, bouclier, vent. Il faut alors jouer l'attaque une fois, puis répéter la suite.

Le moteur sait déjà le faire pour une musique en flux, avec la clé `loop_start_sample` du `.sound` (ADR-0074). Pour un son court, gardé en mémoire, la clé est lue puis ignorée : la boucle repart du début du fichier et l'attaque est rejouée à chaque tour (`SoundAsset.cs`, commentaire de `LoopStartSample` ; `docs/engine/audio-system.md`, « Loop point »).

Le besoin vient du dépôt dbz-legends-decomp, changement `add-battle-sound-conversion`, décision 3 : 40 bruitages bouclent, et 29 doivent reprendre après leur attaque. Il est formulé ici de façon générique : rien de propre à DBZ n'entre dans le moteur. L'auteur a accepté le principe le 2026-12-23.

**Règle de l'auteur :** « il faut implémenter le jeu et les features comme si on le faisait dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX, on ne rajoute pas au moteur d'exception de feature qui ne soit pas "moderne", et on ne contourne pas les features du moteur dans la DLL gameplay. »

### Est-ce une fonction « moderne » ?

Oui : Godot et Unreal la documentent. Unity ne la documente que très partiellement.

| Moteur | Début de boucle | Fin de boucle | Source officielle |
|---|---|---|---|
| Godot | `loop_begin`, en échantillons depuis le début du son | `loop_end`, en échantillons ; à l'import, `-1` = fin du fichier | [AudioStreamWAV](https://docs.godotengine.org/en/latest/classes/class_audiostreamwav.html), [ResourceImporterWAV](https://docs.godotengine.org/en/latest/classes/class_resourceimporterwav.html) |
| Unreal | entrée `Loop Start` du nœud MetaSound Wave Player, un point dans le temps | `Loop Start` + `Loop Duration` ; `-1` = tout le fichier | [MetaSound Function Nodes](https://dev.epicgames.com/documentation/en-us/unreal-engine/metasound-function-nodes-reference-guide-in-unreal-engine) |
| Unity | **aucun réglage trouvé** : `AudioSource.loop` rejoue le clip entier | aucun réglage trouvé | [AudioSource.loop](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/AudioSource-loop.html) |

Pour Unity, une seule page parle d'un début de boucle : [Audio in Web](https://docs.unity3d.com/6000.0/Documentation/Manual/webgl-audio.html) conseille de modifier le bloc `smpl` du WAV « so the loop starts after the added silence ». Les pages Audio Clip et AudioImporter consultées n'en disent rien.

## What Changes

- **Un son court en boucle reprend à `loop_start_sample`.** Le fichier est joué une fois en entier, puis la partie qui va de ce point à la fin du fichier se répète sans trou. C'est la règle de la musique en flux, avec la même clé et la même unité.
- **La fin de boucle est la fin du fichier**, comme pour la musique. Aucune clé de fin n'est ajoutée (question 2).
- **Une valeur trop grande** donne un avertissement qui nomme le son, et la boucle repart du début, comme pour la musique.
- **Backend MonoGame** (secours, ou choix du projet) : il ne sait pas boucler une partie d'un son. Il répète le fichier entier, comme aujourd'hui, mais le dit une fois dans le journal (question 1).
- **Éditeur** : une ligne « Loop start » dans l'Inspector du son, en échantillons, annulable, et la même clé dans la commande à distance `sound.set_property`.
- **Démo** : une touche de l'Audio demo joue un son court avec une attaque et une boucle.
- **Documentation** et un ADR.

Le format du `.sound` ne change pas : la clé existe déjà, vaut 0 par défaut et n'est écrite que si elle n'est pas nulle.

### Fichiers existants

| Fichier `.sound` | Effet |
|---|---|
| Sans la clé, ou à 0 | Aucun changement, à la lecture comme à l'enregistrement |
| En flux, avec la clé | Aucun changement |
| Court, sans boucle, avec la clé | Aucun changement, sauf si l'appel demande la boucle |
| **Court, en boucle, avec la clé** | **Le son change** : la valeur ignorée jusqu'ici s'applique |

Dans ce dépôt, un seul `.sound` porte la clé, `loop_point_demo.sound`, et il est en flux. Aucun autre n'a été trouvé dans les projets Alundra, FF7, FF9, DBZ, FightingGame3D et RacingGame de la machine (recherche du 2026-12-23, hors fichiers ignorés par git).

### Hors périmètre

- Une fin de boucle réglable, la boucle aller-retour ou à l'envers de Godot, un fondu au raccord.
- La lecture du bloc `smpl` des fichiers WAV.
- Sortir de la boucle pour jouer une fin de son.
- Boucler une partie d'un son avec le backend MonoGame.
- `PlayClipStereo` et `PlayClip` : ils prennent un clip, pas un `.sound`, et acceptent déjà une région de boucle par code.

## Questions pour l'auteur

**Réponse de l'auteur (2026-12-23, « OK boucle ») : plan approuvé, avec les quatre recommandations.**

1. **Que fait le backend MonoGame, qui ne sait pas boucler une partie d'un son ?**
   - **Recommandation** : il répète le fichier entier et l'écrit une fois dans le journal. Ce n'est pas le backend par défaut, et les effets de bus lui manquent déjà.
   - Autre choix : refuser de jouer le son. Un bruitage absent serait pire qu'une attaque répétée.
2. **Faut-il aussi une fin de boucle réglable ?** Godot et Unreal en ont une.
   - **Recommandation** : non, pas maintenant. Aucun besoin connu ne la demande, et un fichier peut toujours être coupé à la fin de sa boucle. La clé pourra s'ajouter plus tard sans casser les fichiers.
3. **Un `.sound` court et en boucle qui porte déjà une valeur ignorée changera de son. Est-ce accepté ?**
   - **Recommandation** : oui, sans migration. La valeur écrite prend enfin son sens, et aucun fichier concerné n'a été trouvé.
4. **Dans quelle unité afficher la ligne « Loop start » de l'éditeur ?**
   - **Recommandation** : en échantillons, comme le fichier et comme Godot. C'est une position exacte dans le fichier, pas une durée de jeu : des secondes arrondies créeraient un claquement au raccord.

## Capabilities

### New Capabilities

- `sound-looping` : la boucle des sons décrits par un `.sound`. Couvre le point de reprise, la fin de boucle, les valeurs invalides, l'indépendance à la cadence d'images, les limites par backend et l'édition du réglage.

### Modified Capabilities

Aucune : `openspec/specs/` ne contient pas de spec audio.

## Impact

- **Runtime** : `CasaEngine/Framework/Audio/AudioService.cs` (`PlaySoundCore`), `Backends/MonoGameAudioBackend.cs` (avertissement), commentaires de `SoundAsset.cs` et `AudioVoiceParameters.cs`. Le mélangeur n'est pas modifié. Aucune API publique ne change.
- **Éditeur** : `CasaEngine.Editor/Controls/SoundAssetInspectorPanel.cs`, `CasaEngine.Editor/Remote/EditorRemoteSoundCommands.cs`.
- **Tests** : `CasaEngine.Tests/Audio/`, `CasaEngine.Tests/Editor/`.
- **Démo** : `CasaEngine.Demos` (Audio demo), sans nouveau fichier audio.
- **Dépendances** : aucune. `add-battle-sound-conversion` (dbz-legends-decomp) attend ce changement pour que ses boucles sonnent juste, mais peut écrire la bonne valeur sans l'attendre.

## Documentation Impact

- **Engine:** `docs/engine/audio-system.md` (table des clés, « Loop point », « Loop region and speed », limites, touches de la démo) et `docs/engine/audio.md` (liste des fonctions, exemples).
- **Editor:** `docs/editor/audio-editor.md` : table « Playback », et les deux passages qui disent que le début de boucle n'a pas de ligne.
- **Architecture:** None
- **Tutorials:** `docs/tutorials/sound-and-mixer.md` : la nouvelle touche dans la liste des touches non rejouées.
- **ADR:** un nouvel ADR, numéro pris dans l'index au moment de l'écrire. Il remplace en partie ADR-0074 : point de boucle des sons courts et ligne d'Inspector.
- **Screenshots:** None. Les captures existantes sont relues ; une capture devenue fausse est signalée ou refaite.
- **Examples:** `loop_point_resident_demo.sound`, nouveau, cité par `docs/engine/audio.md`.
- **Documentation validation:** `bash Tools/check-docs.sh --strict`, et la ligne S20 de `docs/documentation-coverage.md`.

## Après la fusion de `main` (2026-12-24)

`main` avait fait le même choix en parallèle (ADR-0419) : son code est gardé, le nôtre est retiré. L'ADR-0466 est remplacée par l'ADR-0419. Ce changement est à archiver sans synchroniser son delta.
