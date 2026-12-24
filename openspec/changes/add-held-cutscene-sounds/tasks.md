# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked. Branche `chantier/sound-loops-in-cutscenes`. Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests ciblés par tâche ; la suite entière une seule fois, en 4.3. Feu vert du coordinateur reçu le 2026-12-24, avec les corrections de la vérification et les réponses à Q1-Q4.

## 1. Boucle d'un effet sonore

- [x] ✅ 1.1 Poser la région de boucle au lancement d'un `SoundAsset` gardé en mémoire (design, décision 1). Validation : début joué une fois puis boucle exacte à l'échantillon ; sans la clé, paramètres envoyés identiques ; son non bouclé ; boucle demandée par l'appel ; mono et stéréo ; hauteur changée en cours de lecture ; variation plus courte que le début ; début au-delà des données, avec un avertissement ; flux inchangé. Build runtime et tests `Audio`. Commit : `feat(audio): loop resident sounds from their loop start sample`

## 2. Sons tenus d'une cutscene

- [x] ✅ 2.1 Ajouter `PlaySound.name`, sa ligne dans les propriétés de l'éditeur (un test exige une ligne par clé écrite) et la vie d'un son tenu (design, décisions 2, 4 et 8). Validation : aller-retour, fichiers existants réécrits à l'octet, `name` refusé avec `Game` ; chaque cause de fin de la table, avec son fondu court, et voix en pause arrêtée net ; son sans nom inchangé ; service changé entre deux pas ; les deux horloges ; mille tours de `Repeat`, liste bornée et aucune allocation une fois la capacité atteinte. Build runtime et tests ciblés. Commit : `feat(cutscenes): let a named sound belong to its play`
- [x] ✅ 2.2 Ajouter l'action `StopSound` et son entrée au catalogue de l'éditeur, propriétés et résumé compris, qu'un test exige pour chaque type (design, décisions 3 et 7). Validation : aller-retour, une erreur par règle, durée NaN et infinie refusées, nom inconnu, avertissement du `Repeat` ; arrêt avec et sans fondu ; plusieurs voix d'un nom ; aucune voix ; second `StopSound` ; deux directeurs ; fondu en cours à la fin normale et à l'interruption. Les deux builds, tests ciblés et tests `EditorServices.Cutscenes`. Commit : `feat(cutscenes): add the StopSound action`
- [x] ✅ 2.3 Mettre les sons tenus en pause (design, décision 5). Validation : échelle à 0 puis 1 ; échelle lente ; horloge du jeu avec l'appel du service ; `Sleep` et `Wake`, réveil à l'échelle 0 ; son lancé pendant chaque pause ; les raisons de pause dans tous les ordres ; pause demandée par un appel respectée ; arrêt pendant la pause ; autres voix inchangées. Build runtime et tests ciblés. Commit : `feat(cutscenes): pause held sounds with the world time`

## 3. Éditeur

- [ ] 🧪 3.1 Ajouter la ligne « Loop start » et les commandes distantes (design, décision 7). Validation : ligne inactive sans boucle, aide en secondes, annulation, rétablissement, enregistrement à l'octet, écoute avec la région, bornes des commandes. Corriger aussi le commentaire périmé de `EditorRemoteSoundCommands.cs`, qui dit qu'un son n'a pas d'historique. Build éditeur et tests ciblés ; 🧪 jusqu'à la recette de l'auteur. Commit : `feat(editor): edit the loop start of a sound`
- [ ] 🧪 3.2 Éditer `name` et `StopSound` (design, décision 7). Validation : résumé, durée étirée sur la timeline, document, annulation, enregistrement, aperçu arrêté ou en pause sans voix restante. Build éditeur et tests ciblés ; 🧪 jusqu'à la recette de l'auteur. Commit : `feat(editor): edit held sounds in cutscenes`

## 4. Exemple, documentation et contrôle final

- [ ] 🧪 4.1 Étendre `Projects/CutsceneAudioLifetimeSample` d'un son synthétique avec attaque et boucle, tenu puis arrêté avec un fondu, et écrire la documentation de `proposal.md`. Validation : données contrôlées par `CutsceneAudioLifetimeSampleDataTests`, exemple lancé, contrôle de la documentation vert ; 🧪 jusqu'à l'écoute de l'auteur. Commit : `docs(cutscenes): document and demonstrate held sounds`
- [x] ✅ 4.2 Intégrer `main` quand le coordinateur le dit, avant `chantier/scene-tint-and-cutscene-tracks` qui recomptera après, puis recompter les types d'action du code et corriger le nombre, la liste et les scénarios de la spec. Validation : les deux builds, tests ciblés des cutscenes et de l'audio, nombre de la spec égal à celui du code. Commit : la fusion, puis `docs(openspec): recount the cutscene actions after the merge`
- [x] ✅ 4.3 Faire le contrôle final : les deux builds ; après l'accord du coordinateur, la suite entière par groupes, sans autre `testhost` sur la machine ; `openspec validate add-held-cutscene-sounds --strict` ; le contrôle de la documentation ; puis la vérification indépendante. Validation : sorties et verdict notés ici. Commit : `docs(openspec): record the final checks of held sounds`
  - Résultats du 2026-12-24, sur l'arbre de 4.2 : les deux solutions et le projet de tests à 0 erreur ; suite entière par 37 groupes d'espaces de noms, l'un après l'autre, 16 025 tests, 0 échec, 0 ignoré, 20 objets USER au plus, aucun groupe relancé. Le groupe `Diagnostics` ne contient aucun test. D'autres sessions lançaient des builds et des tests ciblés pendant la suite, avec l'accord du coordinateur.
  - `openspec validate --strict` valide ; contrôle de la documentation à 0 violation.
  - Verdict de la vérification indépendante de `285859ccd` : approuvé avec réserves ; les réserves sont levées en section 5.
  - Après la section 5 et la fusion de `main` (`b3ec8ecc2`) : les deux solutions et le projet de tests à 0 erreur ; groupes `Audio`, `Cutscenes`, `Scene`, `Editor`, `EditorServices`, `ScreenEditor`, `UI`, `Controls` et `ContentBrowser` à 0 échec. La suite entière n'a pas été relancée.
  - Seconde vérification, celle de B1 : approuvée, voir 5.1.

## 5. Réserves de la vérification indépendante

Verdict sur `f2976c5ed..285859ccd` : approuvé avec réserves, dont une bloquante, B1.

- [x] ✅ 5.1 B1 : le fondu court n'avait aucun effet dans le jeu, car la voix était coupée avant que le mixeur ait rendu sa rampe. Le mixeur finit lui-même la voix avec sa rampe (design, décision 4). Validation : `AudioServiceStopFadeTests` sur le mixeur logiciel, à 30, 60 et 144 images par seconde, en échec avant la correction (saut de 0,5 pour un signal de 0,5) ; fondus de 0,1 et 1 s, son résident et flux, de la durée demandée à deux échantillons près ; mixeur plein, `StopAll`, voix en pause. Commit : `fix(audio): let a voice that fades to a stop end with its ramp`
  - Verdict de la seconde vérification, sur `285859ccd..2b5a7e3f4` : approuvé pour une fusion locale, B1 levée, aucune réserve bloquante. Sa réserve N1, un test manquant, est levée par `AnotherStart_DoesNotTakeThePlaceOfAFade_WhileOneIsFree` : un son lancé pendant un fondu n'en prend pas la place tant qu'une autre est libre. Il échoue avec la mutation 2 (place rendue avant la fin du fondu) et avec la mutation 7 (annonce de fin ignorée). Commit : `test(audio): keep the place of a fading voice while another is free`
- [x] ✅ 5.2 Couvrir les deux mutations qui survivaient : un son lancé pendant que le temps est arrêté est muet dès son départ, et un son dont la lecture finit au moment où il part (un gestionnaire de `ActionStarted` l'arrête ou la remplace) est arrêté aussitôt. Validation : chaque mutation refaite fait échouer son test. Commit : `test(cutscenes): cover a held sound that starts stopped or too late`

## Workflow follow-up

- Recette de l'auteur : écoute de l'exemple, inspecteur du son, aperçu de cutscene.
- ADR-0419 de `Proposed` à `Accepted`, puis `openspec archive add-held-cutscene-sounds`.
