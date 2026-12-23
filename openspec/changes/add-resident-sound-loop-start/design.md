# Design

## Context

### Ce que permet chaque backend

Tout est prouvé par lecture. Rien n'a été écouté ni lancé.

| Backend | Rôle | Boucle d'une partie d'un son court | Preuve |
|---|---|---|---|
| Logiciel (`SoftwareAudioBackend`) | par défaut | **Oui**, à l'échantillon près | `SoftwareMixer.cs` : `ApplyLoopRegion`, `RenderResident`, `Neighbor` ; tests `SoftwareMixerLoopRegionTests` ; défaut dans `AudioBackendSelection.DefaultKind` |
| MonoGame (`MonoGameAudioBackend`) | choix du projet ou de `CASAENGINE_AUDIO_BACKEND`, et secours si le backend logiciel n'a pas de sortie | **Non**, fichier entier | `VoiceSlot.ApplyParameters` ne pose que `IsLooped` |
| Muet (`NullAudioBackend`) | aucune sortie audio | sans objet, `Play` rend `None` | `NullAudioBackend.cs` |

**OpenAL n'est pas un backend du moteur.** C'est la sortie du backend logiciel (`Output/OpenAl/`), qui reçoit un son déjà mélangé, et la bibliothèque sous MonoGame DesktopGL.

**MonoGame 3.8.5.1** (version de `Directory.Packages.props`) ne peut pas aider : un constructeur public de `SoundEffect` accepte `loopStart` et `loopLength`, mais [la version OpenAL](https://github.com/MonoGame/MonoGame/blob/v3.8.5.1/MonoGame.Framework/Platform/Audio/SoundEffect.OpenAL.cs) ne s'en sert pas (`PlatformInitializePcm` ne transmet que les données, le format et la fréquence). OpenAL Soft a bien une [extension de points de boucle](https://openal-soft.org/openal-extensions/SOFT_loop_points.txt), que MonoGame n'expose pas publiquement.

### Ce qui manque

`AudioVoiceParameters.WithLoopRegion(start, end)` existe depuis ADR-0056. Mais `SoundAsset.CreateVoiceParameters` ne transmet que volume, hauteur et boucle, et aucun code de production n'appelle `WithLoopRegion`. Il ne manque donc que le lien entre le `.sound` et la voix.

### Effet du reste sur la boucle, avec le backend logiciel

| Sujet | Comportement | Classement |
|---|---|---|
| Hauteur, vitesse, Doppler | Ils changent le pas de lecture. Les bornes sont en échantillons du fichier et ne bougent pas. | Prouvé (`SetParameters`, `RenderResident`) |
| Raccord | Le surplus de position est reporté et l'interpolation lit de l'autre côté du raccord : ni trou, ni dérive | Prouvé, testé à un pas fractionnaire |
| Arrêt | Immédiat, où que soit la lecture | Prouvé (`MixerCommandKind.Stop`) |
| Pause | La position ne bouge pas ; la reprise continue au même endroit | Prouvé (la voix en pause n'est pas rendue) |
| Fondus | Ils ne touchent que le volume | Prouvé (`RampVoice`) |
| Fondu, panoramique, volume de bus en cours de lecture | La région est gardée par toutes les méthodes `With*` | Prouvé (`AudioServiceLoopRegionTests`) |
| Bus et effets | Appliqués après la voix, sur le son déjà bouclé | Prouvé (la voix écrit dans son bus) |
| Priorité, groupe d'exclusion | Ils choisissent les voix à arrêter, sans lire la boucle | Prouvé (`TryFreeVoiceFor`, `StopExclusionGroup`) |
| Format | `.wav` et `.ogg` sont décodés en entier, à leur fréquence, dans le même `PcmAudioClip`, mono ou stéréo | Prouvé (`AudioClipLoader`) |
| Raccord inaudible sur un vrai son | Dépend du fichier : le moteur n'ajoute pas de fondu | À écouter (tâches 2.1 et 3.1) |

## Goals / Non-Goals

**Goals:**

- La même clé donne la même boucle pour un son court et pour une musique.
- Le son produit ne dépend pas de la cadence d'images.
- Les fichiers existants ne changent pas.

**Non-Goals:**

- Ceux de la section « Hors périmètre » de la proposition.
- Modifier le mélangeur ou le contrat `IAudioBackend`.

## Decisions

### 1. `AudioService` pose la région quand il joue un `.sound`

Dans `PlaySoundCore`, une fois le clip résolu et les réglages de l'appel appliqués : si la voix boucle et que `LoopStartSample` n'est pas nul, les paramètres reçoivent `WithLoopRegion(LoopStartSample, nombre d'échantillons du clip)`.

- C'est le seul endroit qui connaît à la fois le `.sound`, le fichier tiré au sort et la boucle demandée par l'appel. `SoundEmitterComponent`, les cinématiques, les écrans et l'aperçu de l'éditeur passent tous par là.
- Le nombre d'échantillons vient de `PcmAudioClip.FrameCount`, seul type que produit `AudioClipLoader`. Un autre type de clip n'expose pas sa longueur : il garde la boucle entière.
- Écarté : le faire dans `SoundAsset.CreateVoiceParameters`. Le `.sound` ne connaît pas la longueur du fichier, et la musique en flux utilise aussi cette méthode.
- Écarté : ajouter la longueur à `IAudioClip`. Ce serait un changement d'API publique sans besoin.

« Échantillon » veut dire ici une valeur par canal, comptée depuis le début du son décodé, à la fréquence du fichier. C'est le sens de la clé depuis ADR-0074.

### 2. La fin de boucle est la fin du fichier

La région va de `loop_start_sample` inclus au nombre total d'échantillons, exclu. Le dernier échantillon du fichier est suivi de celui du point de reprise.

- Le mélangeur accepte déjà une autre fin. Une clé `loop_end_sample` pourrait donc s'ajouter plus tard sans toucher au mélangeur (question 2).

### 3. Une valeur invalide est signalée avec le nom du son

Une valeur égale ou supérieure à la longueur du fichier donne un avertissement limité dans le temps, puis une boucle entière. `MusicPlayer.ResolveLoopStart` fait de même. Le contrôle a lieu dans `AudioService`, car le message du mélangeur ne nomme pas le son.

Avec des fichiers de variation, la même valeur s'applique au fichier tiré et se contrôle sur lui. Des variations de longueurs différentes doivent donc partager le même point de reprise. C'est documenté, sans clé par variation.

### 4. Le backend MonoGame prévient, sans émulation

Quand `Play` reçoit une boucle dont la région n'est pas le clip entier, le backend l'écrit une fois, avec le limiteur de journal déjà utilisé pour ses autres refus. Il répète ensuite le clip entier (question 1).

- Écarté : enchaîner deux sons, l'attaque puis la boucle. L'enchaînement dépendrait des mises à jour du jeu et laisserait un trou.
- Écarté : passer par une voix en flux nourrie par le moteur. C'est un second chemin de lecture, refusé hors de 8000 à 48000 Hz, pour un backend de secours.

### 5. Résultat indépendant de la cadence d'images

La position avance dans le mélangeur, d'un pas par échantillon de sortie, sur le fil audio. `AudioService.Update` n'y participe pas. À 30, 60 ou 144 images par seconde, la suite d'échantillons d'une voix est la même à partir de son départ.

L'instant du départ, lui, reste celui de l'image qui appelle `PlaySound`, comme pour tout son du moteur. De même, un arrêt demandé par le jeu tombe sur une image.

Aucune durée n'est ajoutée. `loop_start_sample` est une position dans un fichier, ni un temps de jeu, ni un nombre d'images.

### 6. Éditeur

- Une ligne « Loop start » dans la catégorie « Playback » de `SoundAssetInspectorPanel`, sous « Streaming », de type entier long. Elle est active seulement si « Looped » est coché. L'annulation et l'enregistrement passent par l'historique du panneau, comme les autres lignes.
- L'info-bulle donne l'unité et rappelle que 0 veut dire « début du fichier ».
- ADR-0074 n'avait pas mis de ligne parce que le champ numérique d'alors était un réel. L'Inspector de MGUI a depuis un éditeur d'entier long (`InspectorEditorRegistry`, `RegisterNumber<long>`, lu dans un autre worktree, car le sous-module n'est pas initialisé ici).
- `sound.get` rend la clé, et `sound.set_property` l'accepte, entre 0 et le plus grand entier 32 bits, limite du type entier de cette commande. Le test qui la refuse aujourd'hui (`EditorRemoteSoundCommandsTests`) change donc de sens.
- L'aperçu d'un son court joue l'asset par `PlaySound` : il fait entendre la boucle sans code de plus.
- Écarté : un repère sur la forme d'onde. Utile, mais hors du besoin.

### 7. Démo

Une touche de l'Audio demo joue et arrête un nouveau `loop_point_resident_demo.sound`. Il réutilise `loop_point_demo.wav` : un son de 440 Hz pendant 1 s, puis des bips de 660 Hz pendant 2 s. Mêmes données et même point, 44 100, mais court et sur le bus Sfx. Les deux touches doivent faire entendre la même chose.

### 8. ADR

Un ADR consigne les décisions 1 à 4, en anglais, sans numéro fixé ici. Il remplace en partie ADR-0074, dont seul le statut change.

## Risks / Trade-offs

- [Un `.sound` court avec une valeur ignorée change de son] → aucun trouvé ; écrit dans la documentation et l'ADR (question 3).
- [Un point mal placé claque au raccord] → le moteur joue le fichier tel quel, comme pour la musique. L'aperçu de l'éditeur permet de l'entendre.
- [Avec le backend MonoGame, l'attaque se répète] → message dans le journal et limite documentée.
- [Un fichier rééchantillonné hors du moteur décale le point] → la valeur est en échantillons du fichier livré ; c'est à l'outil qui l'écrit de la recalculer.

## Migration Plan

Aucune migration. Pour revenir en arrière, il suffit d'annuler les commits : la clé redevient ignorée pour les sons courts.

## Open Questions

Aucune. L'auteur a retenu les quatre recommandations de la proposition le 2026-12-23 ; ce design les décrit.
