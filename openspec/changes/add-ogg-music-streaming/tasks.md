# Tasks

Écrit le 2026-12-26 sur `4c8815398`. **Approuvé par l'auteur le 2026-12-26 (« oui partout »), pour l'essentiel : groupes 1 et 3, 6 tâches.** Le groupe 2 est reporté : ne pas le commencer sans son accord. Lire d'abord [design.md](design.md).

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Règles communes :

- Branche `feat/ogg-music-streaming` depuis `main` à jour. Une tâche = un commit, avec ses tests, ses documents et le statut ici. Ni push ni fusion sans accord de l'auteur.
- Chaque tâche de code compile les deux solutions et lance les tests ciblés `CasaEngine.Tests.Audio.`, sans carte son, avec les faux backends existants.
- Un test se voit d'abord rouge, puis vert.
- Une tâche qui touche un document lance `python -I Tools/check_docs.py --strict`.
- Rien de propre à Windows dans le lecteur Ogg (D10).
- ADR réservés : 0547, et 0548 pour le groupe 2. Vérifier qu'ils sont libres avant de les écrire.
- Tailles : S = quelques fichiers, M = plusieurs fichiers.

## 1. Lire l'Ogg en flux

- [x] ✅ 1.1 Contrat de lecture commun (S). D2 : `IMusicStreamReader`, rempli par `WavStreamReader` ; `MusicPlayer` et `StreamingWorker` s'en servent. Aucun changement de comportement. Validation : tests audio et vidéo verts sans être modifiés. Docs : `docs/architecture/audio.md`. Commit : `refactor(audio): let the music player read through a stream contract`
  Fait : `IMusicStreamReader` (interne). 1903 tests audio et vidéo verts sans modification, les deux solutions compilent.
- [x] ✅ 1.2 Lecteur Ogg (M, après 1.1). Ajouter VorbisPizza avec son alias, et `OggStreamReader`, pas encore branché. ADR-0547. Validation : 4 000 retours arrière exacts sur un fichier de plusieurs minutes fabriqué par le test ou léger dans le dépôt ; aucune allocation en lecture et en retour, après les premières lectures ; un fichier en qualité 10 ; mono, stéréo, 22 050 et 44 100 Hz ; fichier abîmé, coupé, faux ; aucun appel natif ni API Windows dans le lecteur (D10) ; un projet qui référence le moteur ne voit pas les types de VorbisPizza. Commit : `feat(audio): add a streaming Ogg Vorbis reader`
  Fait : ADR-0547. 4 000 retours exacts, aucune allocation. Écarts : sans détour par le début, VorbisPizza 1.4.2 ne rend jamais la main après un retour dans les dernières trames ; un passage abîmé est pris pour la fin du fichier, donc le lecteur lit lui-même la durée de la dernière page pour avertir.
- [ ] ⚠️ 1.3 Jouer une musique Ogg en flux (M, après 1.2). Remplacer le refus dans `MusicPlayer.OpenReader`. Validation : boucle sur plusieurs tours comparée au fichier décodé ; fondu enchaîné WAV et Ogg ; pause, position, arrêt, fichier refermé ; cutscene `PlayMusic` ; aperçu d'un `.ogg` dans l'éditeur ; temps de `Play` mesuré, arrêt si plus de 8 ms. Docs : `audio-system.md`, avec la section de D8 pour les auteurs de convertisseurs, `audio-system-design-notes.md`, `audio.md`, `audio-editor.md`. Commit : `feat(audio): stream Ogg Vorbis music`
  Bloqué : lecteur branché et tests verts (non commités), mais le démarrage dépasse 8 ms à froid. Voir « Points ouverts ».
- [ ] ⏳ 1.4 Signaler une musique qui manque de données (S, après 1.3). D4 : un avertissement par musique, un compteur dans le panneau Audio. Validation : lecteur ralenti exprès, silence, reprise à la bonne trame, un seul message. Docs : `audio-profiler-panel.md` et sa capture. Commit : `feat(audio): report music that runs out of data`

## 2. Boucle et éditeur (reporté)

Reporté par l'auteur le 2026-12-26. Rien dans les groupes 1 et 3 n'en dépend.

- [ ] ⏳ 2.1 Fin de boucle dans le format (M, après 1.3). D6 : `loop_end_sample` lu et écrit, pour les musiques et les sons chargés en entier. ADR-0548. Validation : WAV et Ogg, en flux et en entier ; valeurs impossibles ; un ancien `.sound` s'enregistre à l'identique. Docs : `audio-system.md`. Commit : `feat(audio): add an optional loop end to sounds`
- [ ] ⏳ 2.2 Fin de boucle dans l'éditeur (S, après 2.1). Inspector, aperçu et commande `sound_set_property`. Validation : modifier, annuler, enregistrer, rouvrir ; écouter l'aperçu. Docs : `audio-editor.md` et sa capture. Commit : `feat(editor): edit the loop end of a sound`
- [ ] ⏳ 2.3 Forme d'onde d'un long Ogg (S, après 1.2). Calcul par morceaux dans `AudioWaveformBuilder`. Validation : même dessin qu'avant sur les fichiers courts ; mémoire bornée sur un Ogg de cinq minutes. Docs : `audio-editor.md`. Commit : `perf(editor): draw the waveform of a long Ogg without loading it`

## 3. Démo et fin

- [ ] ⏳ 3.1 Démo audio (S, après 1.3). Ajouter une version Ogg de la musique et de la boucle, avec un passage de l'une à l'autre, sans fin de boucle. Les Ogg sont encodés une seule fois, en qualité 10, avec la commande de D8, notée dans `demos-and-samples.md` ; environ 6 Mo de plus dans le dépôt. Le WAV reste, pour comparer. Validation : même nombre de trames que les WAV ; démo lancée sans erreur ; 🧪 écoute de l'auteur, cinq minutes : WAV contre Ogg, une boucle, un fondu enchaîné. Docs : `demos-and-samples.md`, `sound-and-mixer.md`. Commit : `feat(demos): play Ogg music in the audio demo`
- [ ] ⏳ 3.2 Contrôle final (S, après 1.4 et 3.1). Suite complète par groupes sous le chien de garde, relecture indépendante du code et des documents, `documentation-coverage.md` (S20). Validation : tout vert, écoute acceptée. Le changement reste ouvert pour le groupe 2 : ne pas l'archiver. Commit : `docs(audio): complete the Ogg music streaming essentials`

## Points ouverts

Aucun. Réponses de l'auteur, 2026-12-26 :

- **Q1. Dépendance VorbisPizza 1.4.2** : acceptée.
- **Q2. Qui encode** : le convertisseur de chaque jeu, pas l'éditeur ni le moteur (D8).
- **Q3. Qualité** : la meilleure, qualité 10.
- **Q4. Étendue** : l'essentiel d'abord, groupes 1 et 3. Le groupe 2 est reporté.

## Points ouverts

- **1.3, seuil de 8 ms.** Mesure dans le moteur, en Release, `Play` d'un Ogg en qualité 10 sur la musique de la démo (22 050 Hz) et sur sa version 44 100 Hz : 2,4 à 2,8 ms une fois le code chaud ; environ 40 ms au tout premier `Play` du processus, puis environ 10 ms pendant les premières dizaines d'appels (compilation à la volée). Un WAV prend 2 ms au premier appel. Un jeu lance peu de musiques : en pratique il paie le prix à froid. Question posée au coordinateur : (A) le seuil vise le régime établi, ou (B) le décodeur est préchauffé en tâche de fond au démarrage de l'audio, ou (C) autre choix.
