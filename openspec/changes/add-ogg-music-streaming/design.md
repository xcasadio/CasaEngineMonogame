# Design

Lu dans le code à `4c8815398`. Chiffres : [mesures](../../../docs/audits/ogg-music-measures.md).

## Context

Ce qui existe, dans `CasaEngine/Framework/Audio/` :

- `Streaming/MusicPlayer.cs` joue les musiques en WAV depuis le disque. Il gère déjà le fondu, le fondu enchaîné, la pause, la position et plusieurs musiques.
- `Streaming/StreamingWorker.cs` : un fil de fond lit le disque pour toutes les musiques et remplit un anneau par musique. À 44 100 Hz stéréo, il y a environ 2,2 s dans la file de la voix et 4,4 s dans l'anneau.
- `Streaming/WavStreamReader.cs` : le lecteur WAV, 16 bits. La vidéo MDEC et `SoundEffectLoader` s'en servent aussi.
- `Decoding/OggDecoder.cs` décode un Ogg en entier avec NVorbis 0.10.4.
- `SoundAsset` porte déjà `is_streaming` et `loop_start_sample`. Il n'y a pas de fin de boucle.
- Les cutscenes (`PlayMusic`) et `SoundEmitterComponent` passent par `MusicPlayer.Play` : elles n'ont rien à changer.
- Les sons d'animation selon le sol (ADR-0545, ADR-0546) jouent des `.sound` de bruitage. Ils ne sont pas touchés.
- Les sauvegardes de partie ne contiennent rien sur la musique.

L'Ogg en flux avait été refusé parce que NVorbis 0.10.4 alloue à chaque lecture : 470 Ko par seconde de musique dans notre essai. Les règles du moteur l'interdisent.

## Goals / Non-Goals

**Goals :**

- Une musique Ogg se joue comme une musique WAV, avec les mêmes tampons.
- Boucle exacte à la trame, aucune allocation pendant la lecture.
- Les WAV et les `.sound` existants donnent le même résultat qu'avant.

**Non-Goals :**

- Réduire la mémoire d'une musique WAV : elle est déjà petite.
- Changer la façon de charger les bruitages.
- Convertir les musiques des jeux.

## Decisions

### D1. Décodeur : VorbisPizza 1.4.2

.NET n'a pas de décodeur Vorbis. MonoGame apporte NVorbis 0.10.4.

| Choix | Pour | Contre |
|---|---|---|
| **VorbisPizza 1.4.2** | aucune allocation ; 0 erreur sur 8 000 retours arrière ; code géré ; MIT | peu connu ; dernier envoi en janvier 2025 |
| NVorbis 0.10.4 | déjà là | 470 Ko alloués par seconde ; retour faux dans la dernière page du fichier |
| NVorbis 1.0.0-rc.3 | aucune allocation ; projet actif | version d'essai ; environ 0,5 % des retours décalés de 3 à 10 ms |
| StbVorbisSharp 1.22.4 | code géré | veut tout le fichier en mémoire |
| libvorbisfile | décodeur de référence, [recherche à l'échantillon](https://www.xiph.org/vorbis/doc/vorbisfile/ov_pcm_seek.html) | code natif à livrer pour chaque plateforme |

Sources : [VorbisPizza](https://github.com/TechPizzaDev/VorbisPizza), [NVorbis](https://github.com/NVorbis/NVorbis/releases), [StbVorbisSharp](https://www.nuget.org/packages/StbVorbisSharp/).

**Repli** : NVorbis 0.10.4, sans nouvelle dépendance, avec une exception écrite à la règle des allocations. Une seule classe change. Quand NVorbis 1.0 sera stable, le test de D3 dira s'il peut remplacer VorbisPizza.

VorbisPizza est une copie de NVorbis et utilise les mêmes noms de types. La référence a donc un alias (`Aliases`), et `PrivateAssets="compile"` pour que les projets de jeu ne voient pas ces noms. Les deux ont été essayés avec succès dans un petit projet, à côté de NVorbis 0.10.4.

`OggDecoder` reste sur NVorbis pour les bruitages : le changer n'apporte rien ici.

### D2. Un contrat de lecture commun

Une petite interface, `IMusicStreamReader`, donne le format, `Read`, la position, le nombre de trames et `SeekToSample`. `WavStreamReader` et le nouveau `OggStreamReader` la remplissent. `MusicPlayer` et `StreamingWorker` ne connaissent plus qu'elle. Le type du fichier est reconnu à son contenu (`OggS`), comme aujourd'hui.

Rejeté : un second lecteur de musique pour l'Ogg. Il copierait les fondus, la pause et la position.

### D3. Qui décode, et quand

- Le fil de fond décode, au moment où il lit le disque. Le décodage va environ 770 fois plus vite que la musique.
- Au démarrage, `Play` remplit la première file sur le fil du jeu, comme pour un WAV. L'ouverture et ces 2,2 s de son demandent environ 6 ms au décodeur seul. La tâche 1.3 le mesure dans le moteur. Au-delà de 8 ms, on s'arrête et on demande à l'auteur.
- Le décodeur alloue environ 1 Mo à l'ouverture, puis rien.
- Un test lit de longues musiques, revient à des milliers d'endroits et compare avec la lecture dans l'ordre. C'est lui qui garde la boucle exacte si le décodeur change.

### D4. Ce que l'on entend si le disque est lent

1. Jusqu'à environ 6,6 s de retard : rien, si les tampons sont pleins.
2. Au-delà : un silence. Le jeu ne se fige pas. La musique reprend là où elle s'est arrêtée, sans rien sauter.
3. Un avertissement est écrit une fois par musique, et le panneau Audio compte ces manques.

Toutes les musiques partagent le même fil : un fichier bloqué peut retarder les autres. C'est déjà vrai avec les WAV.

### D5. Erreurs de fichier

- Fichier absent, illisible, ou avec plus de deux canaux : une erreur, et la musique ne démarre pas.
- Erreur pendant la lecture : une erreur, et la musique s'arrête, comme pour un WAV.
- Fichier abîmé au milieu : VorbisPizza saute le passage sans rien dire. Le lecteur compare donc les trames lues avec le nombre annoncé, et avertit une fois si elles manquent.
- Fichier coupé : il paraît seulement plus court. Le moteur ne peut pas toujours le voir ; l'outil de D8 le vérifie à l'encodage.

### D6. Format : une seule clé ajoutée

« En flux » se dit déjà `is_streaming: true`. L'extension du fichier ne décide de rien.

`loop_end_sample` est ajouté. C'est la première trame qui n'est plus jouée. Absent ou 0, la boucle va jusqu'à la fin du fichier. La clé vaut pour les musiques et pour les sons chargés en entier, en WAV et en Ogg. Une valeur trop grande, ou placée avant le début de boucle, donne un avertissement et la fin du fichier est utilisée.

Quand un son boucle, ce qui suit la fin de boucle n'est jamais joué. L'écriture de la clé arrive dans la même tâche que sa lecture : sinon l'éditeur l'effacerait en sauvegardant.

Rejeté : lire les points de boucle dans les commentaires de l'Ogg. Il y aurait deux endroits pour la même valeur.

### D7. Éditeur

- L'aperçu d'un `.ogg` demande déjà la lecture en flux (`AssetPreviewPanel.cs:342`) : il se met à marcher avec la tâche 1.3.
- L'Inspector montre la fin de boucle à côté du début.
- La forme d'onde se calcule par morceaux avec le lecteur en flux, sans garder le son entier.
- Le bouton Play utilise le même `MusicPlayer`.

### D8. Encodage : un outil, pas l'éditeur

Un script `Tools/encode-music-ogg.py` prend un WAV, écrit un Ogg à côté et ne touche pas au WAV. Il appelle `ffmpeg`, trouvé dans le `PATH`, dans le cache de MonoGame ou donné en option. Il refuse le résultat si le nombre de trames change. Qualité 5 par défaut.

ffmpeg n'est ni copié dans le dépôt ni livré avec un jeu : celui de MonoGame est sous licence GPL 2.

Rejetés pour l'instant : un bouton dans l'éditeur, qui demande une dépendance de plus ; OggVorbisEncoder, qui a perdu 1 024 trames dans notre essai.

### D9. Ce que les convertisseurs des jeux auraient à faire

Pour mémoire ; aucune tâche ici.

1. Fabriquer le WAV comme aujourd'hui, puis l'encoder.
2. Vérifier que le nombre de trames n'a pas changé.
3. Mettre l'Ogg dans le `.sound`. Garder `is_streaming` et `loop_start_sample` tels quels.
4. Écouter quelques boucles.

Le projet dont les musiques gardent deux tours exprès n'a rien à couper. Il passe d'environ 1 349 à 153 Mo. Un seul tour ne gagnerait que 52 Mo de plus, et sept pistes ont un second tour différent : l'Ogg enlève la raison de couper.

## Risks / Trade-offs

- **VorbisPizza est peu suivi** → version fixée, une seule classe l'utilise, repli prêt.
- **L'Ogg perd un peu de qualité, et la jointure d'une boucle peut s'entendre** → écoute de l'auteur en 3.2 ; une musique gênante reste en WAV.
- **Une tâche casse les WAV** → 1.1 ne change aucun comportement, et les tests actuels doivent rester verts sans être modifiés.
- **Noms en double avec NVorbis** → vérifié en 1.2 par la compilation des deux solutions.
- **Peu utile pour un petit projet** → le WAV reste permis partout.

## Migration Plan

Rien à migrer. Un jeu qui veut l'Ogg doit d'abord prendre cette version du moteur. Une version plus ancienne refuse la musique, avec un message. Retour en arrière : remettre le WAV dans le `.sound`.

## Open Questions

Elles sont dans [tasks.md](tasks.md), « Points ouverts ».
