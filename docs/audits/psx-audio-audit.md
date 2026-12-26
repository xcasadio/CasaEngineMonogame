# Audit : le dossier `CasaEngine/Framework/Audio/Psx`

- Date : 2026-12-26
- Commit lu : `79c51372d` (`origin/main`). Les chemins sans dépôt sont ceux de ce commit.
- Demande de l'auteur : comprendre pourquoi ce dossier est dans le moteur, et savoir si les portages peuvent exporter leurs sons dans un format moderne, avec les effets du moteur.
- Méthode : lecture du code, des ADR, de l'historique Git, des trois portages, de DBZ et de RacingGame, puis des sources officielles des bibliothèques. **Aucun build, aucun test, aucune écoute, aucune mesure de son n'a été faite pour cet audit.** Les mesures citées viennent des dépôts nommés.
- Lecture : **[Fait]** = lu dans le code, un document ou une source citée. **[Hypothèse]** = déduit, à vérifier.

| Dépôt lu | Révision |
|---|---|
| `alundra-casaengine-project-converter` | `9cfc5fc2`, analyseur `a50c9ec6` |
| `ff7-casaengine-project` | `main`, `a0c19b4` |
| `ff9-casaengine-project` | `69bad6f` |
| `dbz-legends-decomp` | branche `xcasadio/vs-mode`, `2462ff5` (pas dans son `main`) |
| `RacingGame` | `f01137f` |

## 1. En bref

- Le dossier contient une **puce sonore de PlayStation simulée** (le « SPU »). Il a été ajouté le 2026-10-06 pour jouer en direct les bruitages et musiques des jeux PSX. Le même jour, l'auteur a décidé que la musique resterait en WAV ; la suite du module n'a pas été lancée.
- **Aucun jeu ne s'en sert pendant qu'il tourne.** Seuls deux convertisseurs s'en servent, hors ligne, pour fabriquer des WAV : **FF7** et **DBZ**.
- **Alundra et FF9 ne s'en servent pas.** Chacun a sa propre simulation, elle aussi hors ligne.
- L'idée de l'auteur est donc déjà la pratique des quatre projets : le jeu final lit des WAV. FF7 va plus loin : ses bruitages de combat sont secs et la réverbération vient du moteur.
- **Conseil : sortir la puce du moteur, et la garder dans un petit outil partagé par les convertisseurs.** Le moteur ne garde que le son moderne.

## 2. Ce que contient le dossier

### 2.1 Fichiers

| Fichier | Lignes | Rôle |
|---|---|---|
| `Psx/PsxSpu.cs` | 696 | La puce : 24 voix, décodage ADPCM, hauteur, enveloppes ADSR, bruit, modulation d'une voix par une autre |
| `Psx/PsxSpuReverb.cs` | 229 | La réverbération de la console, calculée à 22 050 Hz |
| `Psx/PsxSpuPort.cs` | 179 | L'accès du jeu à la puce, côté thread de jeu |
| `Psx/PsxSpuHardwareTables.cs` | 114 | Les tables de constantes et leur contrôle |
| `Psx/PsxSpuInterpolation.cs` | 69 | Interpolation gaussienne (console) ou cubique (défaut) |
| `Psx/PsxSpuDefaultReverbFir.cs` | 51 | Filtre de réverbération calculé par formule |
| `Psx/IPsxSpuHost.cs` | 19 | Capacité optionnelle d'un backend : héberger la puce |
| **Total du dossier** | **1357** | |
| `Software/PsxSpuSource.cs` (hors dossier) | 451 | Le branchement de la puce dans le mixeur, entre deux threads |

Les cinq fichiers de calcul (`PsxSpu`, `Reverb`, `HardwareTables`, `Interpolation`, `DefaultReverbFir`) ne dépendent pas du reste du moteur : FF7 les compile seuls (§3.2). Les deux autres, avec `PsxSpuSource`, ne servent qu'au jeu en direct.

### 2.2 Pourquoi et quand

| Date | Fait | Source |
|---|---|---|
| 2026-10-06 | Ajout en cinq commits : `67ee98448`, `da79057de`, `3aee1c186`, `a7bcafbed`, `ca8454818` | Plan `docs/tasks/audio-modern-tasks.md`, tranche X1 ; ADR-0058 |
| 2026-10-06 | L'auteur décide : musique en WAV, pas de séquenceur dans le moteur, pistes XA décodées hors ligne | ADR-0061 ; D24 et D31 du plan |
| 2026-10-06 | Les tranches X2 (données PSX) et X4 (bascule du jeu) ne sont pas lancées | D31 du plan |
| 2026-11-01 | La puce est alignée sur des captures publiées, à la demande du portage FF7 | `52d4fbdf9` à `7239bf7a7`, ADR-0084 ; D-40 et D-47 de FF7 |
| 2026-11-30 | Le niveau de la réverbération est corrigé (+6 dB) | `f124a0813`, ADR-0263 |
| 2026-12-24 | L'horloge du bruit est corrigée | `32cff068a` |
| 2026-12-25 | La suspension de tous les sons couvre aussi la puce | `bf1db55ff` |

Le contexte d'ADR-0058 donne la raison : « The author wants a PlayStation-specific audio path for PSX games (BGM and SFX) ». La décision d'ADR-0061 a retiré le besoin d'un chemin en direct, mais pas le code.

Autres ADR : 0062 (tables par défaut), 0230 (rappel de la mise en conformité, « Proposed »).

### 2.3 Qui l'utilise dans ce dépôt

| Où | Usage |
|---|---|
| `AudioService.cs:86`, `:1905-1945` | `TryCreatePsxSpu`, API publique |
| `Backends/SoftwareAudioBackend.cs:43`, `:505-563`, `:876-909`, `:1013` | Hébergement, suspension, bus |
| `IAudioBusBackend.cs:47-48` | `TrySetPsxSpuBus`, API publique |
| `Software/MixerMessages.cs:21-33`, `:87` ; `Software/SoftwareMixer.cs:101-103`, `:747`, `:1169-1171`, `:1791-1824` | Commandes et mixage |
| `CasaEngine.Editor/Controls/AudioProfilerModel.cs:595`, `:626` | Une ligne « SPU: hosted » du profileur |
| `CasaEngine.Demos/Demos/AudioDemo*.cs` | Quatre voix d'essai pendant le test de charge (`AudioDemo.Stress.cs:188-235`) |
| `CasaEngine.Tests/Audio/Psx/` (5 fichiers) et 2 fichiers de `Audio/Software/` | 2611 lignes de tests, plus deux tests dans `AudioServiceBusRoutingTests` et `AudioServiceSuspensionMixTests` |

Aucun composant de scène, aucun asset et aucun écran de l'éditeur ne crée la puce.

Audits qui le citent :

- [retrodoc-psx-imitations.md](retrodoc-psx-imitations.md) : S20-P1 à S20-P8 et S33-P1. Il note déjà que les seuls usages hors du dossier sont la démo et le profileur. Il n'avait pas regardé les convertisseurs.
- [retrodoc-duplicates.md](retrodoc-duplicates.md), S20-X1 : la même interpolation cubique est écrite trois fois, dont deux pour la puce.
- [retrodoc-review-audio.md](retrodoc-review-audio.md) : revue du système audio.

## 3. Qui s'en sert vraiment

### 3.1 Tableau

| Projet | Utilise `Audio/Psx` ? | Pendant le jeu ? | Simulation hors ligne | Sortie |
|---|---|---|---|---|
| FF7 | **Oui**, 5 fichiers compilés par lien | Non | `PsxSpu` + pilote AKAO réécrit | WAV + `.sound` + `.audioMixer` |
| DBZ | **Oui**, par référence au moteur | Non | `PsxSpu` + séquenceur du convertisseur | WAV + `.sound` |
| Alundra | Non | Non | Mixeur de l'analyseur, écrit à part | WAV + manifestes JSON |
| FF9 | Non | Non | `SpuCore` du convertisseur, écrit à part | WAV + `.sound` |
| RacingGame | Non | Non | Aucune : ses sons sont déjà des WAV | `.sound` |

[Fait] La recherche de `TryCreatePsxSpu`, `IPsxSpuHost` et `PsxSpuPort` dans le code propre à ces projets ne rend rien. Pour FF7, elle couvre aussi huit autres branches, dont celles du son.

### 3.2 FF7

- **Sources** : séquences et instruments AKAO, sons `EFFECT.ALL`, audio XA des films.
- **Usage de la puce** : `src/converter/Converter.csproj:23-27` compile les cinq fichiers de calcul. `SpuHost.cs:97` crée la puce. L'outil `tools/spu-check` la compare à des captures et lit son champ privé `_outx` par réflexion (`CaptureCheck.cs:23`).
- **Converti hors ligne** : musiques avec leur réverbération gravée ; bruitages **secs** (`TitleSounds.cs`, D-38 et D-60).
- **Fait pendant le jeu, par le moteur** : réverbération du combat par un bus de retour (`ProjectWriterBattleSounds.cs:26-39`, `:86`), placement 3D, groupes d'exclusion, boucles de musique.
- **Sensible à la précision** : bruit et modulation d'une voix par une autre dans certains sons de combat ; tempo du pilote. Deux sons dépendent aussi du son joué juste avant.
- **Besoins dynamiques relevés** par `docs/etude/son.md:190-204` : reprise d'une musique à sa position, fondu croisé, tempo et hauteur séparés, hauteur et position d'un bruitage changées par script. La même étude compte 626 sons qui demandent la réverbération de la musique en cours.

### 3.3 DBZ

- **Sources** : banques VAB, séquences SEQ, échantillons ADPCM.
- **Usage de la puce** : `SequenceRenderer.cs:46` rend les 19 musiques ; `AdsrEnvelope.cs:46` calcule les enveloppes. Le convertisseur référence `CasaEngine.csproj` (`DbzLegendsConverter.csproj:21`).
- **Converti hors ligne** : tout. Les bruitages sont décodés à leur fréquence ; seules les musiques ont de la réverbération, gravée.
- **Fait pendant le jeu** : lecture, boucles, volume.
- **Décision déjà écrite** : son ADR-0010 prévoit le retrait : « If the engine drops it, the converter must keep its own copy. »
- **Mesure du projet** : musique 0,17 % plus rapide que l'émulateur, au plus 1,6 dB plus brillante au-dessus de 5 kHz.

### 3.4 Alundra

- **Sources** : banques VAB, séquences SEQ, pistes XA.
- **Pas d'usage de la puce du moteur.** L'extracteur utilise `SpuMixerSoundPlaybackBackend` (582 lignes) de `alundra-datas-analyser`, appelé par `AudioExtraction.cs:144`.
- **Converti hors ligne** : 45 musiques avec réverbération et point de boucle ; 996 échantillons de bruitages. Les pistes XA passeront par la même voie (son ADR-0076).
- **Fait pendant le jeu** : musique en flux avec point de boucle (`BgmPlayer.cs:327`) ; volumes gauche et droit de chaque bruitage (`SoundPlayer.cs:216`), calculés par `SpuVoiceVolume.cs`. Cette dernière classe est une formule du jeu, pas la puce.
- **Non porté, déclaré par le projet** : enveloppes et réverbération des bruitages, limite de 24 voix (`docs/plan-audio-mix-exact-muet.md:1034`).

### 3.5 FF9

- **Sources** : séquences et instruments AKAO, sons de terrain, audio des films.
- **Pas d'usage de la puce du moteur.** Des fichiers hérités de FF7 la citent (`src/converter/SpuHost.cs`, `Program.cs`), mais ils **ne sont pas compilés** : `Converter.csproj:14-19` ne prend que `FF9\*.cs` et deux autres fichiers.
- **Sa simulation** : `FF9/SpuCore.cs` et `FF9/AkaoDriver.cs`. Elle est plus simple : interpolation linéaire, pas de bruit (`docs/conversion/akao-music.md`).
- **Converti hors ligne** : tout, réverbération gravée. Le moteur fait la lecture, la boucle et les fondus.

### 3.6 Conséquence

[Fait] La même puce est écrite au moins trois fois : dans le moteur, chez Alundra et chez FF9. Aucune des trois ne tourne dans un jeu CasaEngine.

## 4. Ce que sait faire le son moderne du moteur

Le backend logiciel est le choix par défaut (`AudioBackendSelection.cs:30`), avec 64 voix (`SoftwareAudioBackend.cs:45`). Les effets et les bus d'effets n'existent que sur lui.

| Besoin PSX | Équivalent moderne | État | Différence à l'oreille |
|---|---|---|---|
| Échantillon ADPCM de la PSX | WAV décodé à la conversion | Existe | Aucune, si le décodage est juste |
| Boucle dans un échantillon | `loop_start_sample` | Existe, en flux (ADR-0074) et en mémoire (ADR-0419, `AudioService.cs:767-781`) | Aucune sur le backend logiciel |
| Hauteur fixe ou variable | `Pitch` de ±1 octave ; facteur de vitesse jusqu'à 16 pour les réglages internes (`AudioVoiceParameters.cs:18-25`) | Existe pour un son ; **absent** de l'API de `MusicPlayer` | Interpolation cubique : aigus un peu plus clairs que la console |
| Enveloppe ADSR | Gravée dans le WAV ; fondu à l'arrêt (`StopWithFade`) | Suffit pour un son rendu ; pas d'ADSR par voix | Fin de note approchée quand le jeu coupe le son |
| Vibrato, trémolo, glissando | Gravés dans le WAV | Suffit ; pas d'oscillateur par voix | Aucune si gravé |
| Bruit, modulation entre voix | Gravés dans le WAV | Suffit | Variation figée : le son est le même à chaque lecture |
| Volume gauche et droit exacts | `PlayClipStereo` (`AudioService.cs:912`) | Existe | Aucune |
| Réverbération par voix | Bus d'envoi + bus de retour + `ReverbEffect` | Existe, **par bus**, pas par voix (4 envois et 4 effets par bus, `AudioBus.cs:85`, `:148`) | Tout le son part en réverbération, même si une seule de ses voix y allait |
| Type de réverbération (salles, studios) | Taille et amortissement du Freeverb | Existe, à régler | Couleur différente |
| Modes écho et délai | Effet de délai | **À ajouter si un jeu s'en sert** | Non reproduit par le Freeverb |
| Réverbération qui change avec la scène | Instantané de mixeur (`CaptureSnapshot`, `ApplySnapshot`) | Existe ; les volumes glissent, mais les réglages d'effet changent d'un coup (`AudioService.cs:1575-1610`) | Changement de salle brusque, comme un changement de registre |
| Fondu, fondu croisé de musique | `MusicPlayer.FadeVolume`, `Crossfade` | Existe | Aucune |
| Reprise d'une musique à sa position | `Pause` et `Resume` de la même piste | Existe ; pas de départ à une position choisie | Aucune en pause/reprise |
| Tempo ou instruments changés en cours de musique | Partition + instruments, ou plusieurs WAV | **Absent** | Impossible avec un seul WAV |
| Musique longue et légère | Flux compressé | **Absent** : l'Ogg n'est pas lu en flux (`MusicPlayer.cs:544-548`, O11 et D28 du plan audio) | Sans objet : c'est une question de poids |

### La preuve la plus utile : le combat de FF7

[Fait] FF7 a déjà essayé l'idée de l'auteur le 2026-12-14 (`docs/plans/combat-2-sons-effets.md`, §10.9). Les WAV sont secs et la réverbération vient du moteur. Trois sons ont été comparés à une capture prise dans l'émulateur :

| Son | Ressemblance d'enveloppe, sec | Avec le bus du moteur | Avec la réverbération PSX simulée |
|---|---|---|---|
| A | 0,52 | **0,91** | 0,87 |
| B | 0,59 | **0,89** | 0,82 |
| C | 0,65 | **0,77** | 0,69 |

- Sur l'enveloppe, le Freeverb du moteur fait donc **aussi bien ou mieux que la réverbération simulée** pour ces trois sons.
- Le seuil du projet (0,90 et ±3 dB par octave) n'est pas atteint partout. L'étude montre que l'écart restant ne vient pas du type de réverbération. Une partie venait d'un défaut du bruit, corrigé depuis.
- Limites : trois sons, un seul type de réverbération, et l'écoute finale de l'auteur était encore à faire dans ce document. Rien n'est mesuré pour une musique.

## 5. Les choix possibles

### 5.1 Comparaison

| | a) WAV tels quels | b) WAV + effets du moteur | c) Partition + instruments | d) Simulation hors du moteur |
|---|---|---|---|---|
| Principe | Tout est gravé | Son sec, réverbération par bus | MIDI + SoundFont, joués en direct | La puce devient un outil de conversion |
| Perte à l'oreille | Aucune par rapport au rendu ; rien ne varie | Couleur de la réverbération | Forte : enveloppes, bruit, modulation et réverbération propres à la PSX à refaire | Aucune : mêmes WAV |
| Poids | Élevé en musique | Identique | Très faible | Identique |
| Travail | Déjà fait | Déjà fait pour le combat de FF7 ; réglage par jeu ailleurs | Grand : export, synthétiseur, éditeur, réglage piste par piste | Petit |
| Risque | Fichiers lourds | Réglage à l'oreille | Toutes les musiques à revalider | Faible, contrôlable octet par octet |

a), b) et d) ne s'opposent pas : d) dit **où** vit la simulation, a) et b) disent **ce qu'elle produit**.

### 5.2 Jeu par jeu

Poids lus sur les projets générés présents sur la machine ; celui de DBZ vient de son ADR-0010.

| Jeu | Aujourd'hui | Musique en WAV | Gain de b) | Intérêt de c) |
|---|---|---|---|---|
| Alundra | a) | 1349 Mo (46 fichiers) | Bruitages : réverbération absente aujourd'hui | Poids seulement ; aucun changement de tempo relevé dans ses ADR |
| FF7 | a) musique, b) combat | 126 Mo pour 2 musiques (projet local du 2026-12-11) | Déjà en place | Le plus grand : tempo et hauteur séparés existent dans le jeu |
| FF9 | a) | 15 Mo pour la musique du titre ; début du portage | Bruitages de terrain | Inconnu : trop peu de musiques portées |
| DBZ | a) | 185 Mo (19 fichiers) | Aucun : ses bruitages n'ont pas de réverbération | Refusé par son ADR-0010 |
| RacingGame | a) | Sans objet | Sans objet | Aucun |

[Hypothèse] Une compression de type Ogg diviserait le poids des musiques par environ dix. Ce chiffre n'est pas mesuré ici.

## 6. Bibliothèques et outils existants

État relevé le 2026-12-26 sur les dépôts et NuGet officiels.

### 6.1 Bibliothèques

| Bibliothèque | État | Licence | Plateformes | Couvre | Ne couvre pas |
|---|---|---|---|---|---|
| [MeltySynth](https://github.com/sinshu/meltysynth) | [2.4.1](https://www.nuget.org/packages/MeltySynth), dernier dépôt 2026-03 | MIT | Tout .NET Standard 2.1, sans dépendance | SoundFont, MIDI, tempo variable, boucle, réverbération, chorus | Sortie son, formats PSX, ADSR exact de la PSX |
| [NAudio](https://github.com/naudio/NAudio) | [3.4.0](https://www.nuget.org/packages/NAudio), 2026-12-17, très actif | MIT | [Cœur portable depuis la version 3](https://markheath.net/post/2026/8/15/naudio-3-release), sorties surtout Windows | Fichiers, conversion, MIDI | Un mixeur de jeu ; doublon avec le nôtre |
| [SoundFlow](https://github.com/LSXPrime/SoundFlow) | 1.4.2, 2026-10-23 ; mainteneur [en pause jusqu'en février 2027](https://github.com/LSXPrime/SoundFlow/discussions/102) | MIT | Windows, macOS, Linux, Android, iOS, FreeBSD | Mixage, effets, SoundFont, MIDI | Formats PSX ; remplacerait tout notre mixeur |
| [FMOD](https://www.fmod.com/licensing) | Commercial, entretenu | Propriétaire ; licence indépendante sous conditions de budget, [à lire sur le site](https://www.fmod.com/legal) | Non vérifié ici | Moteur et éditeur de son complets | Code fermé ; formats PSX |
| [SoLoud](https://github.com/jarikomppa/soloud) | Dernière version 2020-02, dernier dépôt 2024-08 | [zlib/libpng](https://solhsa.com/soloud/legal.html) | Bibliothèque native ; liaison C# tierce [SoLoudSharp](https://github.com/vrimar/SoLoudSharp), très peu utilisée | Mixage, filtres | Entretien, formats PSX |
| [OpenAL Soft](https://github.com/kcat/openal-soft) + EFX | 1.25.2, 2026-05-12, très actif | LGPL 2 ou plus | Multiplateforme | 3D, réverbération EFX | Notre mixeur est au-dessus : ses bus ne passent pas par EFX |
| [MonoGame](https://github.com/MonoGame/MonoGame) (`Microsoft.Xna.Framework.Audio`) | 3.8.6.1, 2026-11-04 ; le moteur est en 3.8.5.1 | Ms-PL, sauf quelques parties | Celles de MonoGame | Lecture, [boucle à la création](https://docs.monogame.net/api/Microsoft.Xna.Framework.Audio.SoundEffect.html) | Bus, effets de bus, SoundFont |
| [MonoSound](https://github.com/absoluteAquarian/MonoSound) | 1.8.1.1, 2026-06-10 | MIT | DesktopGL et Android testés | Filtres repris de SoLoud, Ogg, MP3 | Bus, formats PSX |

Constats :

- **Aucune de ces bibliothèques ne lit les sons d'un jeu PSX ni ne simule sa puce**, d'après leur documentation.
- Pour les effets, le moteur a déjà l'essentiel. Remplacer son mixeur coûterait cher et n'apporterait rien aux portages.
- **MeltySynth est la seule piste utile plus tard** : petite, sans dépendance, et elle produit des échantillons que notre mixeur saurait recevoir en flux. Elle ne sert que si un jeu exige le choix c).

### 6.2 Outils hors ligne

| Outil | État | Licence | Utile pour | Limite |
|---|---|---|---|---|
| [vgmstream](https://github.com/vgmstream/vgmstream) | r2168, 2026-10-25, actif | [Type ISC](https://github.com/vgmstream/vgmstream/blob/master/COPYING), avec des parties tierces | Contrôler nos décodages de flux ; [options de boucle](https://github.com/vgmstream/vgmstream/blob/master/doc/USAGE.md) | Ne joue pas les partitions |
| [VGMTrans](https://github.com/vgmtrans/vgmtrans) | v1.3, 2026-01-18, actif | zlib | Exporter AKAO, SEQ et VAB en MIDI, SF2 ou DLS | Précision « variable » selon son README ; conversion décrite par menus, pas de ligne de commande trouvée |

Pour a) et b), nos convertisseurs font déjà mieux : leurs rendus sont automatiques, répétables et contrôlés.

## 7. Conseil

### 7.1 La cible

**Le moteur ne connaît plus la PSX pour le son. Les convertisseurs produisent des WAV avec un petit outil de simulation partagé, hors du moteur. Les jeux utilisent les bus et effets modernes.** C'est d), avec a) pour les musiques et b) pour les bruitages.

- **Musiques** : réverbération gravée. Elle y est déjà et ne coûte rien pendant le jeu.
- **Bruitages** : secs, réverbération par bus, comme le combat de FF7. À faire seulement là où le jeu d'origine en avait.
- **Partition en direct** : non, tant qu'aucun portage ne prouve qu'il en a besoin.

L'idée de l'auteur est donc bonne, avec une précision : la simulation reste utile **pendant la conversion**. Une musique PSX est une partition ; il faut bien la jouer une fois pour obtenir un WAV.

### 7.2 Le chemin

Le moteur est un sous-module dans chaque portage : tant qu'un portage ne change pas de version du moteur, rien ne casse chez lui.

| Étape | Où | Travail | Contrôle |
|---|---|---|---|
| 1 | Nouvel outil, hors moteur | Y copier les 5 fichiers de calcul et les tests de `CasaEngine.Tests/Audio/Psx` | Tests verts |
| 2 | FF7 | Pointer les 5 liens de `Converter.csproj`, et `tools/spu-check`, sur l'outil | WAV identiques octet pour octet |
| 3 | DBZ | Référencer l'outil dans le convertisseur, avant la fusion de sa branche si possible | WAV identiques octet pour octet |
| 4 | Moteur | Écrire l'ADR, puis supprimer la puce en un commit (§7.3) | Deux solutions compilées, tests audio ciblés |
| 5 | FF9, facultatif | Remplacer `SpuCore` par l'outil | **Le son change** : mesure et écoute |
| 6 | Alundra, facultatif | Même remplacement dans l'analyseur | **Le son change** : 45 musiques à revalider |

- Les étapes 5 et 6 enlèvent des doublons, mais ne sont pas nécessaires au retrait. Je conseille de ne pas faire l'étape 6 : ses musiques sont validées.
- Les fichiers hérités de FF7 et non compilés chez FF9 peuvent être supprimés à part. Ce n'est pas un travail du moteur.

### 7.3 Ce qui peut être supprimé du moteur

À l'étape 4, d'un seul coup, sans `[Obsolete]` :

- le dossier `Audio/Psx/` (1357 lignes) et `Software/PsxSpuSource.cs` (451 lignes) ;
- `AudioService.TryCreatePsxSpu`, `IAudioBusBackend.TrySetPsxSpuBus`, `IPsxSpuHost` et les commandes de la puce dans le mixeur ;
- la ligne « SPU » du profileur et la partie SPU d'`AudioDemo` ;
- les tests du §2.3 (2611 lignes et deux tests), ceux du calcul étant déplacés à l'étape 1 ;
- `docs/engine/psx-spu.md` et les passages de `audio-system.md`, `audio.md`, `demos-and-samples.md`, `docs/architecture/audio.md`, `audio-profiler-panel.md` et `documentation-coverage.md`.

C'est une **rupture d'API publique**. Aucun des cinq projets lus n'appelle cette API en jeu. Une nouvelle ADR doit remplacer 0058, 0062 (pour les tables ; son réglage du limiteur reste), 0084, 0230 et 0263, et amender 0061.

**Ne pas supprimer** : `PlayClipStereo`, les points de boucle, `ReverbEffect` et les bus. Ce sont des fonctions modernes, et les portages s'en servent. La vidéo MDEC (`Framework/Video/Mdec`) est un autre sujet.

### 7.4 Comparer le son avant et après

1. **Déplacement (étapes 2 et 3)** : comparer l'empreinte SHA-256 de chaque WAV. Si elles sont égales, aucune écoute n'est nécessaire.
2. **Changement réel (bus, étapes 5 et 6)** : comparer à une capture de l'émulateur. Mesures : durée, position de la boucle, ressemblance d'enveloppe, niveau par octave de 63 Hz à 8 kHz, niveau maximal. FF7 a déjà les outils et des seuils : enveloppe ≥ 0,90, octaves à ±3 dB.
3. **Écoute par l'auteur** : version A et version B au même volume, sans dire laquelle est laquelle. Prendre peu de sons, mais variés : un bruit, un son en boucle, une voix, une musique avec beaucoup de réverbération, un raccord de boucle.
4. Aucune capture ni aucun son de jeu n'est mis dans Git.

## 8. Questions à l'auteur

| N° | Question | Conseil |
|---|---|---|
| Q1 | Retirer la puce PSX du moteur, y compris l'API publique `TryCreatePsxSpu` et l'essai d'`AudioDemo` ? | Oui |
| Q2 | Où mettre l'outil : un petit dépôt partagé par les convertisseurs, ou une copie dans FF7 et une dans DBZ ? | Un dépôt partagé : un correctif sert à tous |
| Q3 | Garder la réverbération gravée dans les musiques, et la faire par bus pour les bruitages ? | Oui |
| Q4 | FF9 doit-il passer sur l'outil partagé, en sachant que son rendu changera un peu ? | Oui, mais après, avec écoute. Pas Alundra |
| Q5 | Le poids des musiques est-il un problème (1,35 Go pour Alundra) ? Si oui, il faut rouvrir la lecture de l'Ogg en flux, écartée par D28. | Oui, dans un chantier à part |

## 9. Limites de cet audit

- Aucun son n'a été écouté ni rendu.
- Les poids viennent de projets générés à des dates différentes.
- La liste complète des modes de réverbération et des musiques dynamiques de chaque jeu n'est pas faite. Avant d'écrire un effet de délai ou un lecteur de partition, il faut prouver qu'un portage en a besoin.
- Les plateformes et les seuils de prix de FMOD n'ont pas été vérifiés sur son site.
