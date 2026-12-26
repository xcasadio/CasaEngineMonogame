# Tasks

Écrit le 2026-12-26 sur `5d8b39a65`. **En attente de l'approbation de l'auteur** ; aucun code avant. Lire d'abord [design.md](design.md).

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Règles communes :

- Une tâche = un commit, dans le dépôt nommé au titre du groupe. Le statut est mis à jour ici : dans le même commit pour le moteur, dans un commit `docs(openspec)` pour les autres dépôts.
- Aucun push et aucune fusion sans accord de l'auteur. Chaque dépôt garde ses propres règles.
- Les groupes 2 et 3 se font par la session du projet, ou avec son accord. La prévenir avant ; ne jamais écrire dans sa copie de travail.
- Si les WAV ne sont pas identiques : passer la tâche en ⚠️ et s'arrêter.
- ADR réservé : 0540. Vérifier qu'il est encore libre avant de l'écrire.
- Tailles : S = quelques fichiers, M = plusieurs fichiers.

## 1. Dépôt partagé `PsxSpuCore`

- [ ] ⏳ 1.1 Créer le dépôt local avec l'ancienne version du calcul (M). Prendre les cinq fichiers et leurs tests à `2dd0bc7e5` ; appliquer D1 (projet, namespace, visibilité, licence, `README.md` avec les origines de D6). Validation : hors namespace et visibilité, aucune différence avec les fichiers du moteur ; tests verts ; aucune référence de projet ni de paquet dans la bibliothèque. Commit : `feat(spu): add the PlayStation sound chip taken from CasaEngine`
- [ ] ⏳ 1.2 Reprendre la correction du bruit (S, après 1.1). Prendre `PsxSpu.cs` et les tests à `79c51372d`. Validation : les tests ajoutés sont rouges sans la correction, verts avec ; même comparaison qu'en 1.1. Commit : `fix(spu): a new noise clock acts at the next frame`
- [ ] ⚠️ 1.3 Publier le dépôt (S, après 1.2). Attend la réponse à Q1. Avant le push, relire tous les fichiers : aucun son, aucune table de jeu, aucun nom de projet privé. Validation : un clone neuf se construit et ses tests sont verts. Pas de commit.

## 2. Convertisseur A

- [ ] ⏳ 2.1 Passer sur `PsxSpuCore`, au commit de 1.2 (M, après 1.3). Branche dédiée depuis son `main`. Ajouter le sous-module, remplacer les liens de fichiers du convertisseur et de l'outil de contrôle par une `ProjectReference`, changer les `using` et l'alias du projet de tests, noter la décision dans ses documents. Validation : contrôle D4 ; tests du convertisseur ; l'outil de contrôle donne les mêmes résultats ; plus aucun lien vers `Audio/Psx`. Commit : `refactor(converter): use the shared PlayStation sound chip`

## 3. Convertisseur B

- [ ] ⏳ 3.1 Passer sur `PsxSpuCore`, au commit de 1.1 (M, après 1.3). Partir de sa branche la plus avancée (D5). Ajouter le sous-module et la référence, changer les deux sources, compléter sa décision qui prévoyait ce cas. La référence au moteur reste si autre chose s'en sert. Validation : contrôle D4 ; tests du convertisseur ; plus aucun usage de `CasaEngine.Framework.Audio.Psx`. Commit : `refactor(converter): use the shared PlayStation sound chip`
- [ ] ⏳ 3.2 Avancer au commit de 1.2, avec la correction du bruit (S, après 3.1). Ne bloque pas le groupe 4. Validation : lister les WAV changés. Aucun : fini. Sinon, tâche en 🧪 et l'auteur écoute avant et après. Commit : `chore(converter): take the noise fix of the sound chip`

## 4. Moteur

Branche `refactor/remove-psx-audio` depuis `main` à jour. Ne commencer qu'après 2.1 et 3.1, reçus par la branche principale de travail de chaque projet.

- [ ] ⏳ 4.1 Retirer la puce de la démo audio et du panneau Audio (S). Enlever son démarrage par le test de charge, son arrêt et sa ligne de texte dans `AudioDemo*.cs`, et la ligne « SPU » d'`AudioProfilerModel.cs`. Docs : `demos-and-samples.md`, `audio-profiler-panel.md`, `docs/tutorials/sound-and-mixer.md` (étape 1), captures où la ligne se voit. Validation : adapter d'abord `AudioProfilerTests` à cinq lignes, le voir rouge, puis vert ; tests `AudioLevelHistoryTests` et `AudioMixerPanelTests` ; les deux solutions compilent. Commit : `refactor(audio): drop the sound chip from the demo and the audio panel`
- [ ] ⏳ 4.2 Supprimer la puce du moteur (M, après 4.1). Refaire d'abord la recherche des quatre noms de l'API dans les branches et copies de travail vivantes ; un usage trouvé = ⚠️ et arrêt. Supprimer `Audio/Psx/`, `Software/PsxSpuSource.cs`, leurs branchements, `CasaEngine.Tests/Audio/Psx/`, les deux fichiers de tests d'hébergement et les deux tests de la puce dans `AudioServiceBusRoutingTests` et `AudioServiceSuspensionMixTests`. ADR-0540, statuts des ADR remplacés et index ; supprimer `docs/engine/psx-spu.md` ; mettre à jour les autres documents de [proposal.md](proposal.md). Validation : `rg "PsxSpu"` ne trouve rien dans le code ; les deux solutions compilent ; tests ciblés `CasaEngine.Tests.Audio.` ; `python -I Tools/check_docs.py --strict`. Commit : `refactor(audio)!: remove the PlayStation sound chip`

## 5. Essai final

- [ ] ⏳ 5.1 Essai court (S, après 4.2). Lancer la démo audio : une musique en boucle, un bruitage, la réverbération, le filtre, puis quitter. Ouvrir le panneau Audio de l'éditeur : cinq lignes de texte, aucune erreur au journal. L'auteur écoute la démo deux minutes. Relecture indépendante du code et des documents. Commit : `docs(openspec): record the validation of the sound chip removal`

## Réponses de l'auteur (2026-12-26)

| Sujet | Réponse |
|---|---|
| Retrait du moteur, API publique comprise, sans version obsolète | Oui, après les deux convertisseurs |
| Où va le calcul | Un petit dépôt partagé |
| Réverbération | Gravée dans les musiques ; par le moteur pour les bruitages, seulement là où l'original en avait |
| Les deux autres portages | L'un plus tard, avec écoute ; l'autre hors du plan |
| Musiques Ogg lues en flux | Utile, plus tard, chantier à part |

## Points ouverts

- **Q1. Dépôt GitHub de `PsxSpuCore`** (bloque 1.3, donc les groupes 2 à 4). Acceptez-vous sa création, le push de ses deux commits, et en public ou en privé ? Conseil : oui, sous ce nom et en public. Le code est déjà public dans le moteur, sous licence MIT, et un sous-module public se clone sans droit particulier.
- **Q2. Quand passer les deux convertisseurs ?** (groupes 2 et 3). Conseil : confier chaque tâche à la session du projet, à sa prochaine pause. Pour le convertisseur B, partir de sa branche la plus avancée, sans attendre sa fusion dans `main`.
