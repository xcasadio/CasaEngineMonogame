# Tasks

Écrit le 2026-12-26 sur `4c8815398`. **À approuver par l'auteur : aucun code avant.** Lire d'abord [design.md](design.md).

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Règles communes :

- Branche `feat/ogg-music-streaming` depuis `main` à jour. Une tâche = un commit, avec ses tests, ses documents et le statut ici. Ni push ni fusion sans accord de l'auteur.
- Chaque tâche de code compile les deux solutions et lance les tests ciblés `CasaEngine.Tests.Audio.`, sans carte son, avec les faux backends existants.
- Un test se voit d'abord rouge, puis vert.
- Une tâche qui touche un document lance `python -I Tools/check_docs.py --strict`.
- ADR réservés : 0547 et 0548. Vérifier qu'ils sont libres avant de les écrire.
- Tailles : S = quelques fichiers, M = plusieurs fichiers.

## 1. Lire l'Ogg en flux

- [ ] ⏳ 1.1 Contrat de lecture commun (S). D2 : `IMusicStreamReader`, rempli par `WavStreamReader` ; `MusicPlayer` et `StreamingWorker` s'en servent. Aucun changement de comportement. Validation : tests audio et vidéo verts sans être modifiés. Docs : `docs/architecture/audio.md`. Commit : `refactor(audio): let the music player read through a stream contract`
- [ ] ⏳ 1.2 Lecteur Ogg (M, après 1.1 et Q1). Ajouter VorbisPizza avec son alias, et `OggStreamReader`, pas encore branché. ADR-0547. Validation : 4 000 retours arrière exacts sur un fichier de plusieurs minutes fabriqué par le test ou léger dans le dépôt ; aucune allocation en lecture et en retour ; mono, stéréo, 22 050 et 44 100 Hz ; fichier abîmé, coupé, faux ; un projet qui référence le moteur ne voit pas les types de VorbisPizza. Commit : `feat(audio): add a streaming Ogg Vorbis reader`
- [ ] ⏳ 1.3 Jouer une musique Ogg en flux (M, après 1.2). Remplacer le refus dans `MusicPlayer.OpenReader`. Validation : boucle sur plusieurs tours comparée au fichier décodé ; fondu enchaîné WAV et Ogg ; pause, position, arrêt, fichier refermé ; cutscene `PlayMusic` ; aperçu d'un `.ogg` dans l'éditeur ; temps de `Play` mesuré, arrêt si plus de 8 ms. Docs : `audio-system.md`, `audio-system-design-notes.md`, `audio.md`, `audio-editor.md`. Commit : `feat(audio): stream Ogg Vorbis music`
- [ ] ⏳ 1.4 Signaler une musique qui manque de données (S, après 1.3). D4 : un avertissement par musique, un compteur dans le panneau Audio. Validation : lecteur ralenti exprès, silence, reprise à la bonne trame, un seul message. Docs : `audio-profiler-panel.md` et sa capture. Commit : `feat(audio): report music that runs out of data`

## 2. Boucle et éditeur

- [ ] ⏳ 2.1 Fin de boucle dans le format (M, après 1.3). D6 : `loop_end_sample` lu et écrit, pour les musiques et les sons chargés en entier. ADR-0548. Validation : WAV et Ogg, en flux et en entier ; valeurs impossibles ; un ancien `.sound` s'enregistre à l'identique. Docs : `audio-system.md`. Commit : `feat(audio): add an optional loop end to sounds`
- [ ] ⏳ 2.2 Fin de boucle dans l'éditeur (S, après 2.1). Inspector, aperçu et commande `sound_set_property`. Validation : modifier, annuler, enregistrer, rouvrir ; écouter l'aperçu. Docs : `audio-editor.md` et sa capture. Commit : `feat(editor): edit the loop end of a sound`
- [ ] ⏳ 2.3 Forme d'onde d'un long Ogg (S, après 1.2). Calcul par morceaux dans `AudioWaveformBuilder`. Validation : même dessin qu'avant sur les fichiers courts ; mémoire bornée sur un Ogg de cinq minutes. Docs : `audio-editor.md`. Commit : `perf(editor): draw the waveform of a long Ogg without loading it`

## 3. Outil, démo et fin

- [ ] ⏳ 3.1 Outil d'encodage (S, après Q2). D8. Validation : un WAV de la démo encodé, même nombre de trames ; refus d'un fichier qui existe déjà ; message clair sans ffmpeg. Docs : `audio-system.md`, `sound-and-mixer.md`. Commit : `feat(tools): encode a music WAV to Ogg Vorbis`
- [ ] ⏳ 3.2 Démo audio (S, après 1.3 et 3.1). Ajouter une version Ogg de la musique et de la boucle, avec une fin de boucle si 2.1 est faite, avec un passage de l'une à l'autre. Le WAV reste, pour comparer. Validation : démo lancée sans erreur ; 🧪 écoute de l'auteur, cinq minutes : WAV contre Ogg, une boucle, un fondu enchaîné. Docs : `demos-and-samples.md`. Commit : `feat(demos): play Ogg music in the audio demo`
- [ ] ⏳ 3.3 Contrôle final (S, après tout). Suite complète par groupes sous le chien de garde, relecture indépendante du code et des documents, `documentation-coverage.md` (S20). Validation : tout vert, écoute acceptée. Commit : `docs(audio): close the Ogg music streaming change`

## Points ouverts

- **Q1. Accepter la dépendance VorbisPizza 1.4.2 ?** Conseil : oui. C'est le seul décodeur essayé qui n'alloue rien et ne se trompe jamais de place. Sinon : NVorbis 0.10.4, déjà là, avec une exception à la règle des allocations. Bloque 1.2.
- **Q2. Qui encode ?** Conseil : le petit script avec ffmpeg, sans bouton dans l'éditeur. Un bouton pourra venir plus tard. Bloque 3.1.
- **Q3. Quelle qualité par défaut ?** Conseil : qualité 5, environ 160 kbit/s. À confirmer à l'écoute de 3.2.
- **Q4. Faire le chantier maintenant ?** Conseil : oui si la taille du plus gros projet gêne. Les groupes 1 et 3 suffisent pour ce gain. Le groupe 2 (fin de boucle, forme d'onde) peut attendre.
