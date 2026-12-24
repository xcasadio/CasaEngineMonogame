# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked. Branche `chantier/sound-loops-in-cutscenes`. Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests ciblés par tâche ; la suite entière une seule fois, en 4.2. Aucun code avant l'approbation du plan et les réponses à Q1-Q4 de `design.md`.

## 1. Boucle d'un effet sonore

- [ ] ⏳ 1.1 Poser la région de boucle au lancement d'un `SoundAsset` gardé en mémoire (design, décision 1). Validation : début joué une fois puis boucle exacte à l'échantillon ; sans la clé, paramètres envoyés identiques ; son non bouclé ; boucle demandée par l'appel ; mono et stéréo ; hauteur changée en cours de lecture ; variation plus courte que le début ; début au-delà des données, avec un avertissement ; flux inchangé. Build runtime et tests `Audio`. Commit : `feat(audio): loop resident sounds from their loop start sample`

## 2. Sons tenus d'une cutscene

- [ ] ⏳ 2.1 Ajouter `PlaySound.name` et l'action `StopSound`, avec la vie d'un son tenu (design, décisions 2, 3, 4 et 8). Validation : aller-retour, fichiers existants réécrits à l'octet, une erreur par règle ; arrêt net et avec fondu ; plusieurs voix d'un nom ; aucune voix ; deux directeurs ; chaque cause de la table, fondu en cours compris ; son sans nom inchangé ; service changé entre deux pas ; les deux horloges ; zéro allocation par mise à jour. Build runtime et tests ciblés. Commit : `feat(cutscenes): hold named sounds and stop them with StopSound`
- [ ] ⏳ 2.2 Mettre les sons tenus en pause (design, décision 5). Validation : échelle à 0 puis 1 ; échelle lente ; horloge du jeu avec l'appel du service ; `Sleep` et `Wake` ; les deux raisons de pause dans les deux ordres ; arrêt pendant la pause ; autres voix inchangées. Build runtime et tests ciblés. Commit : `feat(cutscenes): pause held sounds with the world time`

## 3. Éditeur

- [ ] ⏳ 3.1 Ajouter la ligne « Loop start » et les commandes distantes (design, décision 7). Validation : ligne inactive sans boucle, aide en secondes, annulation, rétablissement, enregistrement à l'octet, écoute avec la région, bornes des commandes. Build éditeur et tests ciblés ; 🧪 jusqu'à la recette de l'auteur. Commit : `feat(editor): edit the loop start of a sound`
- [ ] ⏳ 3.2 Éditer `name` et `StopSound` (design, décision 7). Validation : catalogue, propriétés, résumé, durée étirée sur la timeline, document, annulation, enregistrement, aperçu arrêté ou en pause sans voix restante. Build éditeur et tests ciblés ; 🧪 jusqu'à la recette de l'auteur. Commit : `feat(editor): edit held sounds in cutscenes`

## 4. Exemple, documentation et contrôle final

- [ ] ⏳ 4.1 Étendre `Projects/CutsceneAudioLifetimeSample` d'un son synthétique avec attaque et boucle, tenu puis arrêté avec un fondu, et écrire la documentation de `proposal.md`. Validation : données contrôlées par `CutsceneAudioLifetimeSampleDataTests`, exemple lancé, contrôle de la documentation vert ; 🧪 jusqu'à l'écoute de l'auteur. Commit : `docs(cutscenes): document and demonstrate held sounds`
- [ ] ⏳ 4.2 Faire le contrôle final : les deux builds ; la suite entière par `Tools/test-resources/run-test-groups.sh`, par groupes, sans autre `testhost` sur la machine ; `openspec validate add-held-cutscene-sounds --strict` ; le contrôle de la documentation ; puis la vérification indépendante. Validation : sorties et verdict notés ici. Commit : `docs(openspec): record the final checks of held sounds`

## Workflow follow-up

- Recette de l'auteur : écoute de l'exemple, inspecteur du son, aperçu de cutscene.
- Fusion après `chantier/scene-tint-and-cutscene-tracks` ; sinon, recompter les types d'action de la spec.
- ADR-0419 de `Proposed` à `Accepted`, puis `openspec archive add-held-cutscene-sounds`.
