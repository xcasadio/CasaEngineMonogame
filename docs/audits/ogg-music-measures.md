# Mesures : musiques en Ogg lues en flux

- Date : 2026-12-26. Moteur lu à `4c8815398`. C'est une photo.
- Sert au plan [add-ogg-music-streaming](../../openspec/changes/add-ogg-music-streaming/tasks.md), qui ne nomme pas les projets (ADR-0448).
- Méthode : en-têtes des WAV des projets lus en lecture seule, rien de copié. Décodeurs essayés dans un programme jetable, hors du moteur, sur la musique de la démo audio. Une seule machine Windows, .NET 9, version Release. **Rien n'a été mesuré dans un jeu qui tourne.**

## 1. Musiques des projets

Est comptée comme musique une piste d'au moins 20 secondes.

| Nom dans le plan | Projet | Pistes | Durée | WAV aujourd'hui | Ogg à 160 kbit/s (calculé) |
|---|---|---|---|---|---|
| Projet A | Alundra | 45 | 127 min | 1 349 Mo | 153 Mo |
| Projet B | DBZ | 19 | non relue | 185 à 194 Mo | environ 21 Mo |
| Projet C | FF7 | environ 3, sans le dossier en double | 14 min | 146 Mo | 17 Mo |
| Projet D | FF9 | 4 | 3 min | 29 Mo | 3 Mo |

- Projet B : le projet généré n'est pas sur le disque. Les chiffres viennent de ses documents.
- Aucun de ces projets n'a de musique en Ogg.
- Le projet A garde ses deux tours de boucle : décision de l'auteur du 2026-12-26, « on garde les deux tours, aucune coupe, on attend l'Ogg ». Avec un seul tour pour 31 pistes, il ferait environ 101 Mo. Sept pistes ont un second tour différent.

## 2. Musique de la démo

`racing_game_music_1.wav` : 280,75 s, stéréo, 22 050 Hz. Encodée par ffmpeg (`libvorbis`).

| Fichier | Taille | Rapport |
|---|---|---|
| WAV | 24,8 Mo | 1 |
| Ogg qualité 4 | 2,5 Mo | 9,9 |
| Ogg qualité 5 | 3,0 Mo | 8,2 |
| Ogg qualité 6 | 3,5 Mo | 7,0 |

La même musique convertie à 44 100 Hz : 49,5 Mo en WAV, 4,6 Mo en Ogg qualité 5. Ce rapport est flatteur, car le son d'origine n'a pas d'aigus au-delà de 11 kHz.

## 3. Mémoire

| Cas, pour ces 280 s à 44 100 Hz | Mémoire tenue |
|---|---|
| WAV en flux (aujourd'hui) | environ 1,2 Mo de tampons |
| Ogg chargé en entier (aujourd'hui, seul choix) | 49,5 Mo |
| Ogg en flux (prévu) | environ 1,2 Mo de tampons, plus environ 1 Mo alloué par le décodeur à l'ouverture |

Les 1,2 Mo sont calculés d'après le code : 24 tampons en file et 48 dans l'anneau, de 16 Kio chacun.

## 4. Décodeurs

Fichier de 280 s à 44 100 Hz stéréo, lectures de 4 096 trames.

| Décodeur | Alloué par seconde de musique | Vitesse | Retours arrière faux, sur 4 000 (44 100 Hz / 22 050 Hz) |
|---|---|---|---|
| NVorbis 0.10.4 (déjà dans le moteur) | 470 Ko | 790 fois le temps réel | 1 / 2, tous dans la dernière page du fichier |
| NVorbis 0.10.5 | 470 Ko | 799 fois | essai arrêté par une exception sur un retour arrière |
| NVorbis 1.0.0-rc.3 (2026-12-24) | 0 | 1 095 fois | 19 / 17, décalés de 448 et 128 trames (10 et 6 ms) |
| VorbisPizza 1.4.2 | 0 | 766 fois | 0 / 0 |

- Un retour est « faux » si une valeur s'écarte de plus de 0,0001 du même endroit lu dans l'ordre.
- Les erreurs de la rc.3 tombent dans des zones précises du fichier. Partir 8 192 trames plus tôt et jeter le début ne les corrige pas.
- VorbisPizza : 0,17 ms par retour arrière en moyenne, 1,2 ms au pire ; ouverture en 2,7 ms ; aucune allocation par retour.
- Lecture entière : VorbisPizza, NVorbis 0.10.4 et ffmpeg donnent les mêmes valeurs, à 0,0000005 près.
- Soixante fichiers abîmés ou coupés : VorbisPizza ne lève aucune exception et ne se bloque pas. Avec 2 000 octets effacés, il rend moins de trames qu'annoncé, dix fois sur dix. Un fichier coupé annonce simplement sa nouvelle durée.
- `StbVorbisSharp` 1.22.4 n'ouvre qu'un fichier déjà entier en mémoire (`FromMemory(byte[])`). Il n'a pas été mesuré.

## 5. Encodeurs

| Encodeur | Nombre de trames | Note |
|---|---|---|
| ffmpeg (`libvorbis`) | identique, sans décalage | présent dans le cache NuGet de MonoGame, licence GPL 2 |
| OggVorbisEncoder 1.2.2, code géré, MIT | 1 024 trames perdues à la fin dans notre essai | peut venir de notre façon de l'appeler |

Sur le WAV à point de boucle de la démo, Ogg qualité 5 garde le compte exact de 132 300 trames. À la jointure, il ajoute un petit écart : 122 et 154 au lieu de 0 et 0, sur une échelle de 32 768. À vérifier à l'oreille.

## 6. Limites

- Le temps de démarrage d'une musique dans le moteur n'est pas mesuré. Le décodeur seul demande environ 6 ms : ouverture, puis 2,2 s de son.
- Les tailles des projets A à D sont calculées à 160 kbit/s, pas mesurées.
