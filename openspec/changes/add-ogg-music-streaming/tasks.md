# Tasks

Écrit le 2026-12-26 sur `4c8815398`. **Approuvé par l'auteur le 2026-12-26 (« oui partout »), pour l'essentiel : groupes 1 et 3, 6 tâches.** Le 2027-01-01, l'auteur a demandé la tâche 2.3 ; 2.1 et 2.2 restent reportées : ne pas les commencer sans son accord. Lire d'abord [design.md](design.md).

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Règles communes :

- Branche `feat/ogg-music-streaming` depuis `main` à jour. Une tâche = un commit, avec ses tests, ses documents et le statut ici. Ni push ni fusion sans accord de l'auteur.
- Chaque tâche de code compile les deux solutions et lance les tests ciblés `CasaEngine.Tests.Audio.`, sans carte son, avec les faux backends existants.
- Un test se voit d'abord rouge, puis vert.
- Une tâche qui touche un document lance `python -I Tools/check_docs.py --strict`.
- Rien de propre à Windows dans le lecteur Ogg (D10).
- ADR : 0549 pour le groupe 1. Numéro à attribuer pour le groupe 2 : 0548, réservé à l'origine, a été pris par un autre sujet.
- Tailles : S = quelques fichiers, M = plusieurs fichiers.

## 1. Lire l'Ogg en flux

- [x] ✅ 1.1 Contrat de lecture commun (S). D2 : `IMusicStreamReader`, rempli par `WavStreamReader` ; `MusicPlayer` et `StreamingWorker` s'en servent. Aucun changement de comportement. Validation : tests audio et vidéo verts sans être modifiés. Docs : `docs/architecture/audio.md`. Commit : `refactor(audio): let the music player read through a stream contract`
  Fait : `IMusicStreamReader` (interne). 1903 tests audio et vidéo verts sans modification, les deux solutions compilent.
- [x] ✅ 1.2 Lecteur Ogg (M, après 1.1). Ajouter VorbisPizza avec son alias, et `OggStreamReader`, pas encore branché. ADR-0549. Validation : 4 000 retours arrière exacts sur un fichier de plusieurs minutes fabriqué par le test ou léger dans le dépôt ; aucune allocation en lecture et en retour, après les premières lectures ; un fichier en qualité 10 ; mono, stéréo, 22 050 et 44 100 Hz ; fichier abîmé, coupé, faux ; aucun appel natif ni API Windows dans le lecteur (D10) ; un projet qui référence le moteur ne voit pas les types de VorbisPizza. Commit : `feat(audio): add a streaming Ogg Vorbis reader`
  Fait : ADR-0549. 4 000 retours exacts, aucune allocation. Écarts : sans détour par le début, VorbisPizza 1.4.2 ne rend jamais la main après un retour dans les dernières trames ; un passage abîmé est pris pour la fin du fichier, donc le lecteur lit lui-même la durée de la dernière page pour avertir.
- [x] ✅ 1.3 Jouer une musique Ogg en flux (M, après 1.2). Remplacer le refus dans `MusicPlayer.OpenReader`. Validation : boucle sur plusieurs tours comparée au fichier décodé ; fondu enchaîné WAV et Ogg ; pause, position, arrêt, fichier refermé ; cutscene `PlayMusic` ; aperçu d'un `.ogg` dans l'éditeur ; temps de `Play` mesuré, arrêt si plus de 8 ms. Docs : `audio-system.md`, avec la section de D8 pour les auteurs de convertisseurs, `audio-system-design-notes.md`, `audio.md`, `audio-editor.md`. Commit : `feat(audio): stream Ogg Vorbis music`
  Fait : mesure en Release de `Play` : 2,4 à 2,8 ms à chaud ; à froid, environ 40 ms au premier `Play` du processus puis environ 10 ms sur les premières dizaines d'appels. La limite de 8 ms à froid est traitée par la tâche 1.5. Aperçu de l'éditeur vérifié par un test, pas à la main.
- [x] ✅ 1.5 Préchauffer le décodeur Ogg (S, après 1.3, avant 1.4). Décision du coordinateur, 2026-12-26. Une fois par processus, en tâche de fond, sans jamais bloquer ni retarder le démarrage du son ni un `Play` ; un `Play` Ogg qui arrive avant la fin se fait normalement. Un échec est journalisé une fois et n'empêche rien. Un Ogg minuscule embarqué, fabriqué par nous, passe par le vrai chemin (ouverture, lecture, retour arrière) et reste valable hors de Windows. Rien quand l'audio est coupé. Validation : mesure en Release, dans un processus neuf, du premier `Play` puis des dizaines suivantes ; 8 ms au plus une fois le préchauffage fini, sinon écrire au coordinateur avec les chiffres et l'option d'ouvrir le lecteur sur le fil de flux. Docs : `audio-system.md`, `audio.md`. Commit : `feat(audio): warm up the Ogg decoder in the background`
  Codée et testée. Mesure en Release, 16 processus neufs, préchauffage fini : premier `Play` 6,0 à 8,8 ms (2 au-dessus de 8 ms), appels suivants 2,6 à 3,8 ms. Sans préchauffage : 40 ms puis 10 ms. Le préchauffage dure 0,7 s en tâche de fond. Critère de 8 ms pas tenu à tous les coups : écart accepté par le coordinateur le 2026-12-26 (moins d'une image à 60 par seconde).

- [x] ✅ 1.4 Signaler une musique qui manque de données (S, après 1.3). D4 : un avertissement par musique, un compteur dans le panneau Audio. Validation : lecteur ralenti exprès, silence, reprise à la bonne trame, un seul message. Docs : `audio-profiler-panel.md` et sa capture. Commit : `feat(audio): report music that runs out of data`
  Fait : `MusicPlayer.UnderrunCount`, affiché sur la ligne des voix du panneau Audio ; un avertissement par piste. Testé avec un flux bloqué exprès.

## 2. Boucle et éditeur (2.3 demandée, 2.1 et 2.2 reportées)

Réponse de l'auteur, 2027-01-01 : **la forme d'onde (2.3) maintenant, la fin de boucle (2.1 et 2.2) plus tard**. Relance de 2.1 et 2.2 : un jeu demande une fin de boucle.

Reporté par l'auteur le 2026-12-26. Rien dans les groupes 1 et 3 n'en dépend. **Repris et vérifié le 2027-01-01 sur `d7474c7ac` : rien n'est fait, l'accord de l'auteur est attendu.** Encoder les musiques reste le travail des convertisseurs des jeux.

Conseil : faire 2.3 seule. Attendre qu'un jeu demande une fin de boucle pour 2.1 et 2.2 : un convertisseur peut aussi couper le fichier à la fin de la boucle.

- [ ] ⏳ 2.1 Fin de boucle dans le format (M, après 1.3). D6 : `loop_end_sample` lu et écrit, pour les musiques et les sons chargés en entier. ADR (numéro à attribuer : 0548 est pris).
  - Fichiers : `SoundAsset.cs`, `EditorAssetJsonSerializer.cs`, `MusicPlayer.cs` et `StreamingWorker.cs` (les deux endroits qui reviennent au début de boucle), `AudioService.ApplyLoopStart`.
  - Limite connue : le backend MonoGame ne sait pas répéter une partie d'un son chargé en entier (`MonoGameAudioBackend.cs`, `ApplyParameters`). La fin de boucle y est sans effet, comme le début aujourd'hui. Les musiques en flux ne sont pas concernées.
  - Validation : WAV et Ogg, en flux et en entier ; valeurs impossibles ; un ancien `.sound` s'enregistre à l'identique. Docs : `audio-system.md`. Commit : `feat(audio): add an optional loop end to sounds`
- [ ] ⏳ 2.2 Fin de boucle dans l'éditeur (S, après 2.1). `SoundAssetInspectorPanel.cs`, aperçu, et commande `sound_set_property` (`EditorRemoteSoundCommands.cs`). Validation : modifier, annuler, enregistrer, rouvrir ; essai joué par l'agent dans l'éditeur sur une copie, avec captures ; 🧪 écoute de l'auteur, une minute. Docs : `audio-editor.md` et sa capture. Commit : `feat(editor): edit the loop end of a sound`
- [x] ✅ 2.3 Forme d'onde d'un long Ogg (S, après 1.2, indépendante de 2.1 et 2.2). `AudioWaveformBuilder` décode aujourd'hui le fichier entier, environ 50 Mo pour cinq minutes, puis le jette. Le lire par morceaux avec `OggStreamReader`. Validation : même dessin qu'avant sur les fichiers courts ; mémoire bornée sur un Ogg de cinq minutes fabriqué par le test ; capture de l'éditeur avant et après. Docs : `audio-editor.md`. Commit : `perf(editor): draw the waveform of a long Ogg without loading it`
  Fait le 2027-01-01. Mesure en Release, 3 processus par cas, Ogg stéréo de qualité 10 :

  | | Ogg de 5 min, 44 100 Hz (synthétique) | Musique de la démo, 4 min 40, 22 050 Hz |
  |---|---|---|
  | Mémoire allouée, avant puis après | 307 Mo puis 1,0 Mo | 172 Mo puis 0,9 Mo |
  | Hausse du pic de mémoire du processus | 138 Mo puis 2,5 Mo | 88 Mo puis 2,3 à 2,9 Mo |
  | Temps médian de 7 appels | 571 à 690 ms puis 178 à 200 ms | 346 à 458 ms puis 143 à 187 ms |

  Essai joué dans l'éditeur sur une copie de projet : les captures avant et après sont identiques pour les deux fichiers. Un Ogg abîmé se dessine maintenant jusqu'où le décodeur de lecture va (l'ancien décodeur sautait le passage), avec un avertissement. Écart : le test de mémoire utilise l'Ogg de 3 minutes du dépôt, le test ne pouvant pas encoder ; les cinq minutes sont mesurées à part, avec ffmpeg.

## 3. Démo et fin

- [x] ✅ 3.1 Démo audio (S, après 1.3). Ajouter une version Ogg de la musique et de la boucle, avec un passage de l'une à l'autre, sans fin de boucle. Les Ogg sont encodés une seule fois, en qualité 10, avec la commande de D8, notée dans `demos-and-samples.md` ; environ 6 Mo de plus dans le dépôt. Le WAV reste, pour comparer. Validation : même nombre de trames que les WAV ; démo lancée sans erreur ; 🧪 écoute de l'auteur, cinq minutes : WAV contre Ogg, une boucle, un fondu enchaîné. Docs : `demos-and-samples.md`, `sound-and-mixer.md`. Commit : `feat(demos): play Ogg music in the audio demo`
  Fait : Ogg de qualité 10 aux mêmes nombres de trames que les WAV (6 190 583 et 132 300) ; touche F ; démo lancée sur le backend logiciel avec bascules et fondus, aucun manque de données (par un changement temporaire, les touches n'ont pas été pressées). Reste : écoute de l'auteur.
  Écoute de l'auteur le 2026-12-27 : « Musique Ogg recette OK ».
- [x] ✅ 3.2 Contrôle final (S, après 1.4 et 3.1). Suite complète par groupes sous le chien de garde, relecture indépendante du code et des documents, `documentation-coverage.md` (S20). Validation : tout vert, écoute acceptée. Le changement reste ouvert pour le groupe 2 : ne pas l'archiver. Commit : `docs(audio): complete the Ogg music streaming essentials`
  Fait : relecture indépendante (défauts corrigés), S20 de documentation-coverage, 3 349 tests Audio, Cutscenes et Architecture verts, deux solutions compilées, check_docs sans violation. Restent : la suite complète par groupes (à l'intégrateur) et l'écoute de l'auteur.
  Intégration du 2026-12-26 (branche `integration/ogg-music`, `725c53f91`) : les deux solutions et le build sans outils réussis ; suite moteur par groupes 21638 réussis, 0 échec (`Diagnostics` vide, connu) ; MGUI inchangé, sa suite n'est pas relancée ; `check_docs.py --strict` sans violation ; `openspec validate --all` 73/73. Reste : l'écoute de l'auteur.
  Écoute de l'auteur le 2026-12-27 : « Musique Ogg recette OK ».
  Intégration avec la timeline (branche `integration/timeline`, sur `origin/main` `9e2c23d7`) : suite complète par groupes sur `78bf22835` le 2026-12-31 : 22486 réussis, 5 échecs, 0 ignoré (`Diagnostics` vide, connu). Les 5 échecs, dans `CutsceneRandomPreviewPanelTests`, venaient du test, qui cherchait les boutons dans le document ; corrigés par `e86695858`. Ensuite, groupe `Editor` relancé sans les tests graphiques (`Category!=Graphics`) sur `e86695858` : 3281 réussis, 0 échec ; les tests graphiques n'ont pas été relancés, le correctif ne touchant qu'un fichier de test.

## Suites possibles

- Ouvrir le lecteur et décoder la première file sur le fil de flux, pour que `Play` ne coûte plus rien au fil du jeu, même à froid. Change `MusicPlayer` : le format n'est connu qu'après l'ouverture.
