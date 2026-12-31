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

L'Ogg en flux avait été refusé parce que NVorbis 0.10.4 alloue à chaque lecture : environ 500 Ko par seconde de musique dans nos essais. Les règles du moteur l'interdisent.

## Goals / Non-Goals

**Goals :**

- Une musique Ogg se joue comme une musique WAV, avec les mêmes tampons.
- Boucle exacte à la trame, aucune allocation pendant la lecture.
- Les WAV et les `.sound` existants donnent le même résultat qu'avant.

**Non-Goals :**

- Réduire la mémoire d'une musique WAV : elle est déjà petite.
- Changer la façon de charger les bruitages.
- Convertir les musiques des jeux, ou fournir un encodeur.

## Decisions

### D1. Décodeur : VorbisPizza 1.4.2

.NET n'a pas de décodeur Vorbis. MonoGame apporte NVorbis 0.10.4.

| Choix | Pour | Contre |
|---|---|---|
| **VorbisPizza 1.4.2** | aucune allocation ; 0 erreur sur tous les retours arrière essayés, jusqu'à la qualité 10 ; code géré ; MIT | peu connu ; dernier envoi en janvier 2025 |
| NVorbis 0.10.4 | déjà là | 470 à 540 Ko alloués par seconde ; retour faux dans la dernière page du fichier |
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

- Le fil de fond décode, au moment où il lit le disque. Il va plus de 700 fois plus vite que la musique. La qualité 10 coûte environ 10 % de plus que la qualité 5.
- Les tampons gardent la même taille, environ 1,2 Mo par musique : ils contiennent du son déjà décodé. En qualité 10, le disque fournit au plus 65 Ko par seconde et par musique, contre 176 pour un WAV.
- Au démarrage, `Play` remplit la première file sur le fil du jeu, comme pour un WAV. L'ouverture et ces 2,2 s de son demandent de 3 à 6 ms au décodeur seul. La tâche 1.3 le mesure dans le moteur. Au-delà de 8 ms, on s'arrête et on demande à l'auteur.
- Le décodeur alloue environ 1 Mo à l'ouverture et dans les trois premières lectures, puis rien.
- Un test lit de longues musiques, revient à des milliers d'endroits et compare avec la lecture dans l'ordre. C'est lui qui garde la boucle exacte si le décodeur change.

### D4. Ce que l'on entend si le disque est lent

1. Jusqu'à environ 6,6 s de retard : rien, si les tampons sont pleins.
2. Au-delà : un silence. Le jeu ne se fige pas. La musique reprend là où elle s'est arrêtée, sans rien sauter.
3. Un avertissement est écrit une fois par musique, et le panneau Audio compte ces manques.

Toutes les musiques partagent le même fil : un fichier bloqué peut retarder les autres. C'est déjà vrai avec les WAV.

### D5. Erreurs de fichier

- Fichier absent, illisible, ou avec plus de deux canaux : une erreur, et la musique ne démarre pas.
- Erreur pendant la lecture : une erreur, et la musique s'arrête, comme pour un WAV.
- Fichier abîmé au milieu : VorbisPizza prend le passage pour la fin du fichier, sans rien dire. Le lecteur compare donc les trames lues avec le nombre annoncé, qu'il lit sur la dernière page entière, et avertit une fois si elles manquent. Sans boucle, la musique s'arrête là ; en boucle, elle revient au point de boucle, ou au début si ce point est après le passage.
- Fichier coupé : il paraît seulement plus court. Le moteur ne peut pas toujours le voir ; le convertisseur vérifie le nombre de trames (D8).

### D6. Format : une seule clé ajoutée (reporté avec le groupe 2)

« En flux » se dit déjà `is_streaming: true`. L'extension du fichier ne décide de rien.

`loop_end_sample` est ajouté. C'est la première trame qui n'est plus jouée. Absent ou 0, la boucle va jusqu'à la fin du fichier. La clé vaut pour les musiques et pour les sons chargés en entier, en WAV et en Ogg. Une valeur trop grande, ou placée avant le début de boucle, donne un avertissement et la fin du fichier est utilisée.

Quand un son boucle, ce qui suit la fin de boucle n'est jamais joué. L'écriture de la clé arrive dans la même tâche que sa lecture : sinon l'éditeur l'effacerait en sauvegardant.

Rejeté : lire les points de boucle dans les commentaires de l'Ogg. Il y aurait deux endroits pour la même valeur.

### D7. Éditeur

- L'aperçu d'un `.ogg` demande déjà la lecture en flux (`AssetPreviewPanel.cs:342`) : il se met à marcher avec la tâche 1.3.
- L'Inspector montre la fin de boucle à côté du début.
- La forme d'onde se calcule par morceaux avec le lecteur en flux, sans garder le son entier.
- Le bouton Play utilise le même `MusicPlayer`.

### D8. Encodage : le convertisseur de chaque jeu

Décision de l'auteur, 2026-12-26 : « c'est les convertisseurs qui doivent le faire et non l'éditeur ». Le moteur n'a ni outil, ni bouton, ni encodeur. Le convertisseur écrit directement l'Ogg et son `.sound`.

Le guide `audio-system.md` reçoit une courte section pour leurs auteurs, dans la tâche 1.3 :

- **Fichier** : Ogg Vorbis, un seul flux, mono ou stéréo. Garder la fréquence du WAV ; entre 8 000 et 48 000 Hz, il marche avec les deux backends.
- **Durée** : exactement le même nombre de trames que le WAV. Sinon la boucle tombe à côté.
- **`.sound`** : `is_streaming: true`, et `loop_start_sample` en trames, le même que pour le WAV.
- **Qualité** : 10, la meilleure (décision de l'auteur, 2026-12-26 : « meilleure qualité pour Ogg »).
- **Commande** : `ffmpeg -i musique.wav -map_metadata -1 -c:a libvorbis -q:a 10 musique.ogg`
- **Vérifier** : décoder avec `ffmpeg -i musique.ogg -c:a pcm_s16le verif.wav`, comparer le nombre de trames avec celui du WAV, puis écouter la boucle.

**ffmpeg ou un encodeur C# ?** ffmpeg, avec `libvorbis`. Un encodeur C# serait plus simple à appeler, et OggVorbisEncoder 1.2.2 est léger et sous licence MIT. Mais dans nos essais il décale le son de 512 ou 1 024 trames, et le son se dégrade à partir de la qualité 8. Il ne convient donc pas à la qualité 10. Le convertisseur lance ffmpeg comme un programme à part ; il n'est pas livré avec le jeu.

### D9. Ce que les convertisseurs des jeux auraient à faire

Pour mémoire ; aucune tâche ici.

1. Fabriquer le son comme aujourd'hui, puis l'encoder en qualité 10.
2. Vérifier que le nombre de trames n'a pas changé.
3. Écrire le `.sound` vers l'Ogg. Garder `is_streaming` et `loop_start_sample` tels quels.
4. Écouter quelques boucles.

Le projet dont les musiques gardent deux tours exprès n'a rien à couper. Il passe d'environ 1 349 Mo à une taille entre 300 et 490 Mo. Garder un seul tour enlèverait encore environ un tiers, mais sept pistes ont un second tour différent, et l'auteur a choisi de garder les deux.

### D10. Rien de propre à Windows

L'auteur pense à Linux, Mac, Android et iOS. Le lecteur Ogg n'utilise donc que du code géré : pas d'appel natif, pas d'API Windows, pas de chemin écrit à la façon de Windows. Il lit un `Stream` donné par `ClipProvider.OpenStream` et n'ouvre aucun fichier lui-même. Si ce `Stream` ne permet pas le retour arrière, la musique est refusée avec un message.

Lu dans le code de VorbisPizza 1.4.2 : aucun appel natif, aucune génération de code. Les calculs rapides pour x86 et ARM sont choisis par des tests `IsSupported`. NVorbis 1.0.0-rc.2 [plantait sur Android](https://github.com/NVorbis/NVorbis/issues/87) ; la partie en cause est écrite autrement dans VorbisPizza.

**Non vérifié** : VorbisPizza n'a été essayé que sous Windows. Le reste du moteur n'est pas jugé ici.

## Risks / Trade-offs

- **VorbisPizza pas essayé hors de Windows** → D10 ; à essayer sur chaque plateforme quand le moteur y tournera. Le repli reste possible.

- **VorbisPizza est peu suivi** → version fixée, une seule classe l'utilise, repli prêt.
- **L'Ogg perd un peu de qualité, et la jointure d'une boucle peut s'entendre** → qualité 10, puis écoute de l'auteur en 3.1 ; une musique gênante reste en WAV.
- **Une tâche casse les WAV** → 1.1 ne change aucun comportement, et les tests actuels doivent rester verts sans être modifiés.
- **Noms en double avec NVorbis** → vérifié en 1.2 par la compilation des deux solutions.
- **Peu utile pour un petit projet** → le WAV reste permis partout.

## Migration Plan

Rien à migrer. Un jeu qui veut l'Ogg doit d'abord prendre cette version du moteur. Une version plus ancienne refuse la musique, avec un message. Retour en arrière : remettre le WAV dans le `.sound`.

## Open Questions

Aucune. Les réponses de l'auteur sont dans [tasks.md](tasks.md).
