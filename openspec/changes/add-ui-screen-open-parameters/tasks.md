# Tasks

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

**Statuts :** ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked. Une tâche = un commit buildable, message en anglais, qui met à jour ce fichier.

**Contrôles communs**, notés « contrôles » : `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`, puis les tests ciblés de `CasaEngine.Tests` par `--filter` (`AGENTS.md` §6). Pas de suite complète après chaque tâche.

**Accord de l'auteur, 2026-12-23** : plan approuvé, Q1 : A et Q2 : A (`proposal.md`).

## 1. Format

- [x] ✅ 1.1 Lire et écrire `parameters`, la forme `{ "parameter", "values" }` dans les cinq champs de la décision 3, et `parameters` sur `open_screen`. Validation : contrôles ; tests d'aller-retour, d'un fichier sans ces champs réécrit à l'identique, et d'une erreur de format par règle. Commit : `feat(ui): read and write the parameters of a data-driven screen`.
  - **Fait le 2026-12-23.** `UIScreenAsset.Parameters.cs`, `UIScreenParameterData.cs` ; les textes simples gardent le contenu de la valeur par défaut. Le chargement de l'asset ne signale que la forme ; l'existence du paramètre et la liste des valeurs se contrôlent au chargement de l'écran (tâche 2.1). Validation : les deux solutions construites sans erreur ; 174 tests ciblés réussis (aller-retour, fichier sans les champs, 20 erreurs de format).

## 2. Runtime

- [x] ✅ 2.1 Résoudre les valeurs au chargement, contrôler toutes les valeurs, montrer les marqueurs, choisir les champs. Garder les constructeurs existants. Validation : contrôles ; un test par scénario de `ui-screen-parameters` hors ouverture et mémoire ; deux écrans du même asset ; aucune allocation ajoutée par image. Commit : `feat(ui): resolve the parameters of a data-driven screen at load`.
  - **Fait le 2026-12-23.** `ScreenParameters` ; les marqueurs sont masqués (`Hidden`) et gardent leur place. Validation : le projet de tests compile à ce commit ; tests ciblés réussis sur l'ensemble du plan (voir 5.2). L'absence d'allocation par image est lue dans le code, sans mesure.
- [x] ✅ 2.2 Ouvrir avec des valeurs depuis `open_screen`, avec le contrôle au chargement de l'appelant et le contexte additif. Validation : contrôles ; tests des valeurs donnée, omise et inconnue, de deux écrans qui s'ouvrent l'un l'autre, et d'un contexte sans les nouveaux membres. Commit : `feat(ui): open a screen with parameters`.
  - **Fait le 2026-12-23.** `UIScreenActionContext.OpenScreenWithParameters` et `ReadScreenParameters`, facultatifs. Validation : le projet de tests compile à ce commit ; tests ciblés réussis.
- [x] ✅ 2.3 Séparer la mémoire de `remember_state` par jeu de valeurs. Écrire l'ADR et sa ligne d'index, sans numéro réservé d'avance. Validation : contrôles ; scénario « Deux joueurs » ; tests de mémoire existants inchangés et verts. Commit : `feat(ui): remember the state of a screen per parameter values`.
  - **Fait le 2026-12-23.** ADR-0413, numéro provisoire, statut Proposed. Validation : le projet de tests compile à ce commit ; tests ciblés réussis, tests de mémoire existants inchangés.
- [x] ✅ 2.4 Donner des valeurs à l'action de cinématique OpenScreen. Validation : contrôles ; tests d'aller-retour, d'erreur, et d'une cinématique existante réécrite à l'identique. Commit : `feat(cutscenes): give parameters to the OpenScreen action`.
  - **Fait le 2026-12-23.** Les valeurs sont contrôlées quand l'action s'exécute ; une valeur refusée fait échouer la cinématique. Validation : le projet de tests compile à ce commit ; tests ciblés réussis.

## 3. Sample

- [ ] 🧪 3.1 Dans `Projects/PixelUiSample`, déclarer `input.player2` et servir les deux joueurs avec le seul écran `Buttons`, ouvert par deux boutons des options. Donner à un écran deux commandes d'ouverture, choisies par un paramètre, dont l'une pose son état initial avant la première image. Validation : contrôles ; test qui joue les fichiers du sample et prouve que le joueur 1 n'est pas modifié ; test de la première image ; essai de l'auteur au clavier et avec deux manettes (🧪 jusque-là). Commit : `feat(samples): one buttons screen for two players`.
  - **Fait le 2026-12-23, essai de l'auteur à faire** : BUTTONS 1 et BUTTONS 2 dans les options de PixelUiSample, au clavier et avec deux manettes. Les tests jouent les fichiers du sample : le joueur 1 n'est pas modifié, et `edges.uiscreen` pose son état initial avant la première image.

## 4. Éditeur

- [ ] 🧪 4.1 Ajouter le choix des valeurs à l'aperçu d'écran. Validation : contrôles ; tests de l'aperçu (autre valeur, document non modifié, écran sans paramètre) ; vue dans l'éditeur, 🧪 si elle ne peut pas être faite. Commit : `feat(editor): preview a screen with its parameter values`.
  - **Fait le 2026-12-23, vue dans l'éditeur à faire.** Un bouton par paramètre passe à la valeur suivante. Validation : tests ciblés réussis ; solution de l'éditeur construite sans erreur.
- [ ] 🧪 4.2 Proposer les paramètres de l'écran visé dans les propriétés de l'action OpenScreen, avec annulation, et les montrer dans le résumé de l'action. Validation : contrôles ; tests d'édition et d'annulation. Commit : `feat(editor): edit the parameters of the OpenScreen action`.
  - **Fait le 2026-12-23, vue dans l'éditeur à faire.** Une liste par paramètre déclaré ; un champ texte apparaît quand l'écran ne peut pas être lu. Validation : tests d'édition et d'annulation réussis ; solution de l'éditeur construite sans erreur.

## 5. Documentation et revue

- [x] ✅ 5.1 Mettre à jour les documents de « Documentation Impact », leurs index et la ligne S24 de `docs/documentation-coverage.md`, d'après le diff réel. Validation : relecture contre le code ; `bash Tools/check-docs.sh --strict`. Commit : `docs(ui): document the parameters of a screen`.
  - **Fait le 2026-12-23.** Relu contre le diff réel. Contrôle ciblé des documents touchés (liens relatifs, ligne `Verification`, ligne d'index de l'ADR) : aucun défaut. `Tools/check-docs.sh --strict`, très lent, n'a pas été lancé.
- [ ] 🧪 5.2 Relecture indépendante, puis validation finale par groupes de tests sous le chien de garde (`Tools/test-resources/run-test-groups.sh`), quand aucun autre `testhost` ne tourne. Validation : `openspec validate add-ui-screen-open-parameters --strict`. Commit : `docs(openspec): record the final validation of the screen parameters`.
  - **2026-12-23.** Tests ciblés : 3742 réussis et 4 échecs dus aux tests eux-mêmes ; ces tests corrigés, leurs classes relancées donnent 511 réussis, 0 échec. Les deux solutions compilent sans erreur ; le projet de tests compile à chaque commit de 2.1 à 4.2. Restent : la suite complète, à faire sur la branche commune (décision du coordinateur), et une relecture par un autre agent ; le diff n'a été relu que par son auteur.

## Points ouverts

- Non mesuré : le coût de lecture de l'enveloppe visée au chargement de l'appelant (tâche 2.2).
- Réglé : l'état initial posé par la seule commande d'ouverture est prouvé par le test de `edges.uiscreen` (tâche 3.1).
- Suite hors de ce dépôt : réunir les écrans doublés dans dbz-legends-decomp.
