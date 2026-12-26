# Mesures : musiques en Ogg lues en flux

- Date : 2026-12-26. Moteur lu à `4c8815398`. C'est une photo.
- Sert au plan [add-ogg-music-streaming](../../openspec/changes/add-ogg-music-streaming/tasks.md), qui ne nomme pas les projets (ADR-0448).
- Méthode : en-têtes des WAV des projets lus en lecture seule, rien de copié. Décodeurs essayés dans un programme jetable, hors du moteur, sur la musique de la démo audio. Une seule machine Windows, .NET 9, version Release. **Rien n'a été mesuré dans un jeu qui tourne.**

## 1. Musiques des projets

Est comptée comme musique une piste d'au moins 20 secondes.

| Nom dans le plan | Projet | Pistes | Durée | WAV aujourd'hui | Ogg qualité 10 (estimé) | Ogg qualité 8 (estimé) |
|---|---|---|---|---|---|---|
| Projet A | Alundra | 45 | 127 min | 1 349 Mo | 300 à 490 Mo | 190 à 330 Mo |
| Projet B | DBZ | 19 | non relue | 185 à 194 Mo | 43 à 69 Mo | 27 à 46 Mo |
| Projet C | FF7 | environ 3, sans le dossier en double | 14 min | 146 Mo | 33 à 53 Mo | 21 à 36 Mo |
| Projet D | FF9 | 4 | 3 min | 29 Mo | 7 à 11 Mo | 4 à 7 Mo |

- L'auteur a choisi la meilleure qualité le 2026-12-26 : qualité 10.
- L'estimation basse prend le rapport mesuré sur la musique de la démo à 44 100 Hz. L'estimation haute prend celui d'un bruit plein, le pire cas (§2). Les musiques des projets n'ont pas été encodées.
- Projet B : le projet généré n'est pas sur le disque. Les chiffres viennent de ses documents.
- Aucun de ces projets n'a de musique en Ogg.
- Le projet A garde ses deux tours de boucle : décision de l'auteur du 2026-12-26, « on garde les deux tours, aucune coupe, on attend l'Ogg ». Un seul tour pour 31 pistes enlèverait encore environ un tiers. Sept pistes ont un second tour différent.

## 2. Musique de la démo

`racing_game_music_1.wav` : 280,75 s, stéréo, 22 050 Hz. Encodée par ffmpeg (`libvorbis`).

| Son | WAV | Qualité 5 | Qualité 8 | Qualité 10 |
|---|---|---|---|---|
| Musique d'origine, 22 050 Hz | 24,8 Mo | 3,0 Mo | 4,8 Mo | **6,1 Mo**, 4,0 fois moins |
| La même convertie à 44 100 Hz | 49,5 Mo | 4,6 Mo | 7,0 Mo | **11,1 Mo**, 4,5 fois moins |
| Bruit plein, 60 s à 44 100 Hz (pire cas) | 10,6 Mo | 1,3 Mo | 2,6 Mo | **3,9 Mo**, 2,7 fois moins |

Débits en qualité 10 : 175, 317 et 515 kbit/s. En qualité 8 : 136, 200 et 343 kbit/s. La version à 44 100 Hz n'a pas d'aigus au-delà de 11 kHz : une vraie musique à 44 100 Hz peut être plus grosse.

Écart avec le WAV, sur la version à 44 100 Hz : 8,0 % en qualité 5, 3,8 % en qualité 8, 1,4 % en qualité 10.

## 3. Mémoire

| Cas, pour ces 280 s à 44 100 Hz | Mémoire tenue |
|---|---|
| WAV en flux (aujourd'hui) | environ 1,2 Mo de tampons |
| Ogg chargé en entier (aujourd'hui, seul choix) | 49,5 Mo |
| Ogg en flux (prévu) | environ 1,2 Mo de tampons, plus environ 0,9 Mo alloué par le décodeur au démarrage |

Les 1,2 Mo sont calculés d'après le code : 24 tampons en file et 48 dans l'anneau, de 16 Kio chacun. Ils contiennent du son déjà décodé : leur taille ne dépend pas de la qualité.

## 4. Décodeurs

Fichier de 280 s à 44 100 Hz stéréo, en qualité 5, lectures de 4 096 trames.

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
- La vitesse change d'un essai à l'autre sur cette machine. Ne comparer que les lignes d'un même tableau.

**VorbisPizza selon la qualité**, second essai, même fichier :

| Qualité | Débit | Vitesse | Ouverture et 2,2 s de son | Alloué au démarrage | Alloué ensuite | Retours faux sur 4 000 |
|---|---|---|---|---|---|---|
| 5 | 132 kbit/s | 1 424 fois le temps réel | 3,8 ms | 1,0 Mo | 0 | 0 |
| 8 | 200 kbit/s | 1 453 fois | 3,1 ms | 0,9 Mo | 0 | 0 |
| 10 | 317 kbit/s | 1 289 fois | 2,8 ms | 0,9 Mo | 0 | 0 |

- Le bruit plein en qualité 10, à 515 kbit/s : 1 262 fois le temps réel, 0 erreur, 0 allocation.
- « Ensuite » : après les trois premières lectures, y compris vingt retours arrière suivis de cent lectures.
- NVorbis 0.10.4 en qualité 10 : 537 Ko alloués par seconde de musique.
- `StbVorbisSharp` 1.22.4 n'ouvre qu'un fichier déjà entier en mémoire (`FromMemory(byte[])`). Il n'a pas été mesuré.

## 5. Encodeurs

| Encodeur | Nombre de trames | Qualité 10 |
|---|---|---|
| ffmpeg (`libvorbis`) | identique, sans décalage | bonne : l'écart avec le WAV baisse quand la qualité monte |
| OggVorbisEncoder 1.2.2, code géré, MIT | 512 ou 1 024 trames perdues **au début** : tout est décalé | mauvaise : l'écart monte à partir de la qualité 8 |

- OggVorbisEncoder, trames perdues : ajouter 1 024 trames de silence avant le son corrige le décalage à 44 100 Hz. À 22 050 Hz, il en manque 512.
- OggVorbisEncoder, écart moyen avec le WAV sur la musique à 44 100 Hz : 0,016 en qualité 5, 0,067 en qualité 8, 0,098 en qualité 10, sur une échelle de 1. Sur le son simple de `loop_point_demo.wav`, le résultat en qualité 8 et plus ne ressemble plus à l'original. Notre façon de l'appeler peut être en cause.
- ffmpeg est dans le cache NuGet de MonoGame, sous licence GPL 2.
- Aucun fichier de projet cherché sous `D:/development/repo` ne référence déjà un encodeur Vorbis.
- Jointure de boucle, WAV de la démo encodé par ffmpeg : le compte de 132 300 trames est exact. L'écart à la jointure passe de 154 en qualité 5 à 31 en qualité 10, sur une échelle de 32 768.

## 6. Limites

- Le temps de démarrage d'une musique dans le moteur n'est pas mesuré. Le décodeur seul demande de 3 à 6 ms : ouverture, puis 2,2 s de son.
- Les tailles des projets A à D sont estimées, pas mesurées.
