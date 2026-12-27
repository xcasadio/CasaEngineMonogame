# Tasks

Écrit le 2026-12-26 sur `5d8b39a65`. Approuvé par l'auteur le 2026-12-26. Lire d'abord [design.md](design.md).

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Règles communes :

- Une tâche = un commit, dans le dépôt nommé au titre du groupe. Le statut est mis à jour ici : dans le même commit pour le moteur, dans un commit `docs(openspec)` pour les autres dépôts.
- Aucun push et aucune fusion sans accord de l'auteur. Chaque dépôt garde ses propres règles.
- Les groupes 2 et 3 se font par la session du projet, ou avec son accord. La prévenir avant ; ne jamais écrire dans sa copie de travail.
- Si les WAV ne sont pas identiques : passer la tâche en ⚠️ et s'arrêter.
- ADR réservé : 0540. Vérifier qu'il est encore libre avant de l'écrire.
- Tailles : S = quelques fichiers, M = plusieurs fichiers.

## 1. Projet `PsxSpuCore` dans le dépôt `PsxSdkMonogame`

- [x] ✅ 1.1 Créer le projet avec l'ancienne version du calcul (M). Prendre les cinq fichiers et leurs tests à `2dd0bc7e5` ; appliquer D1 (projet, namespace, visibilité, licence, `README.md` avec les origines de D6). Validation : hors namespace et visibilité, aucune différence avec les fichiers du moteur ; tests verts ; aucune référence de projet ni de paquet dans la bibliothèque. Commit : `feat(spu): add the PlayStation sound chip taken from CasaEngine` Fait : `7c1be81` ; l'aide de test `AllocationWindow` est reprise aussi ; 101 tests verts. Repris dans `PsxSdkMonogame`, branche `feat/psx-spu-core` : `39c82ac`, mêmes octets hors chemins, 101 tests verts, solution compilée.
- [x] ✅ 1.2 Reprendre la correction du bruit (S, après 1.1). Prendre `PsxSpu.cs` et les tests à `79c51372d`. Validation : les tests ajoutés sont rouges sans la correction, verts avec ; même comparaison qu'en 1.1. Commit : `fix(spu): a new noise clock acts at the next frame` Fait : `f69960d` ; sans la correction 4 tests rouges sur 110, avec 110 verts. Repris dans `PsxSdkMonogame` : `cbec71b`, 110 tests verts, solution compilée.
- [x] ✅ 1.3 Publier le projet (S, après 1.2). Avant le push, relire les fichiers ajoutés : aucun son, aucune table de jeu, aucun nom de projet privé. Validation : un clone neuf se construit et les tests de `PsxSpuCore` sont verts. Pas de commit. Fait le 2026-12-26 : `main` de `PsxSdkMonogame` = `cbec71b`, les deux commits gardés ; clone neuf, solution compilée sans erreur, 110 tests verts.

## 2. Convertisseur A

- [x] ✅ 2.1 Passer sur `PsxSpuCore`, au commit de 1.2 (M, après 1.3). Branche dédiée depuis son `main`. Ajouter `PsxSdkMonogame` en sous-module, épinglé à `cbec71b`, remplacer les liens de fichiers du convertisseur et de l'outil de contrôle par une `ProjectReference` vers `PsxSpuCore/PsxSpuCore.csproj`, changer les `using` et l'alias du projet de tests, noter la décision dans ses documents. Validation : contrôle D4 ; tests du convertisseur ; l'outil de contrôle donne les mêmes résultats ; plus aucun lien vers `Audio/Psx`. Commit : `refactor(converter): use the shared PlayStation sound chip` Fait le 2026-12-26 : dans la branche principale de travail, `46d8b7b`, poussé ; 209 WAV identiques.

## 3. Convertisseur B

- [x] ✅ 3.1 Passer sur `PsxSpuCore`, au commit de 1.1 (M, après 1.3). Partir de sa branche la plus avancée (D5). Ajouter `PsxSdkMonogame` en sous-module, épinglé à `39c82ac`, et la référence à `PsxSpuCore/PsxSpuCore.csproj`, changer les deux sources, compléter sa décision qui prévoyait ce cas. La référence au moteur reste si autre chose s'en sert. Validation : contrôle D4 ; tests du convertisseur ; plus aucun usage de `CasaEngine.Framework.Audio.Psx`. Commit : `refactor(converter): use the shared PlayStation sound chip` Fait le 2026-12-26 avec 3.2 en un seul commit, `384026b38`, local, dans la branche la plus avancée ; 2015 WAV identiques.
- [x] ✅ 3.2 Avancer au commit de 1.2, avec la correction du bruit (S, après 3.1). Ne bloque pas le groupe 4. Validation : lister les WAV changés. Aucun : fini. Sinon, tâche en 🧪 et l'auteur écoute avant et après. Commit : `chore(converter): take the noise fix of the sound chip` Fait dans le commit de 3.1 : aucun WAV ne change avec la correction du bruit, donc aucune écoute. Le sous-module est épinglé à la fusion `0df0d35`, dans `main` de `PsxSdkMonogame`.

## 4. Moteur

Branche `refactor/remove-psx-audio` depuis `main` à jour. Ne commencer qu'après 2.1 et 3.1, reçus par la branche principale de travail de chaque projet.

- [x] ✅ 4.1 Retirer la puce de la démo audio et du panneau Audio (S). Enlever son démarrage par le test de charge, son arrêt et sa ligne de texte dans `AudioDemo*.cs`, et la ligne « SPU » d'`AudioProfilerModel.cs`. Docs : `demos-and-samples.md`, `audio-profiler-panel.md`, `docs/tutorials/sound-and-mixer.md` (étape 1), captures où la ligne se voit. Validation : adapter d'abord `AudioProfilerTests` à cinq lignes, le voir rouge, puis vert ; tests `AudioLevelHistoryTests` et `AudioMixerPanelTests` ; les deux solutions compilent. Commit : `refactor(audio): drop the sound chip from the demo and the audio panel` Fait le 2026-12-26 : 247 tests du profileur, de l’historique des niveaux et du panneau mixeur verts, deux solutions compilées ; les cinq captures où la ligne se voyait sont refaites.
- [x] ✅ 4.2 Supprimer la puce du moteur (M, après 4.1). Refaire d'abord la recherche des quatre noms de l'API dans les branches et copies de travail vivantes ; un usage trouvé = ⚠️ et arrêt. Supprimer `Audio/Psx/`, `Software/PsxSpuSource.cs`, leurs branchements, `CasaEngine.Tests/Audio/Psx/`, les deux fichiers de tests d'hébergement et les deux tests de la puce dans `AudioServiceBusRoutingTests` et `AudioServiceSuspensionMixTests`. ADR-0540, statuts des ADR remplacés et index ; supprimer `psx-spu.md` ; mettre à jour les autres documents de [proposal.md](proposal.md). Validation : `rg "PsxSpu"` ne trouve rien dans le code ; les deux solutions compilent ; tests ciblés `CasaEngine.Tests.Audio.` ; `python -I Tools/check_docs.py --strict`. Commit : `refactor(audio)!: remove the PlayStation sound chip`
  Fait le 2026-12-26 : puce et tests supprimés, ADR-0540, `rg "PsxSpu"` vide dans le code, deux solutions et build sans outils sans erreur, 1699 tests ciblés (audio et panneaux audio) réussis, démo audio lancée sans erreur ; aucun usage de l'API hors du moteur dans les branches et copies de travail cherchées.
  Écart au design (accord du coordinateur) : dans `openspec/changes/retrodocument-engine-and-editor/tasks.md`, le chemin du guide supprimé devient le nom `psx-spu.md`, pour `check_docs.py --strict`.

## 5. Essai final

- [x] ✅ 5.1 Essai court (S, après 4.2). Lancer la démo audio : une musique en boucle, un bruitage, la réverbération, le filtre, puis quitter. Ouvrir le panneau Audio de l'éditeur : cinq lignes de texte, aucune erreur au journal. L'auteur écoute la démo deux minutes. Relecture indépendante du code et des documents. Commit : `docs(openspec): record the validation of the sound chip removal`
  Partie faite le 2026-12-26 : l'auteur a écouté la démo (commit `b556c0d36`) et répondu « son ok » ; relecture indépendante de `2742130c9..87a2aac82` : CONFIRMED, ses six points mineurs corrigés dans `b556c0d36`. Panneau Audio : cinq lignes vues à la capture de la 4.1, l'éditeur n'avait alors pas été relancé après la 4.2.
  Complété le 2026-12-26 sur la branche d'intégration (`3094d1a4d`) : suite complète du moteur par groupes, 21407 réussis, 0 échec (122 de moins qu'au lot précédent, tous dans le groupe Audio) ; suite MGUI 5629 sur 5629 ; panneau Audio relu dans l'éditeur construit après la 4.2 : cinq lignes, aucune erreur au journal lu.

## Réponses de l'auteur (2026-12-26)

| Sujet | Réponse |
|---|---|
| Retrait du moteur, API publique comprise, sans version obsolète | Oui, après les deux convertisseurs |
| Où va le calcul | Un projet `PsxSpuCore` dans le dépôt `PsxSdkMonogame` |
| Réverbération | Gravée dans les musiques ; par le moteur pour les bruitages, seulement là où l'original en avait |
| Les deux autres portages | L'un plus tard, avec écoute ; l'autre hors du plan |
| Musiques Ogg lues en flux | Utile, plus tard, chantier à part |
| Q1. Dépôt GitHub de `PsxSpuCore` | Le dépôt public `PsxSdkMonogame`, pas un nouveau dépôt (remplace la réponse du même jour, un dépôt vide créé par l'auteur) |
| Q2. Quand passer les deux convertisseurs | Chaque projet à sa prochaine pause ; le convertisseur B depuis sa branche la plus avancée |

## Points ouverts

Aucun.
