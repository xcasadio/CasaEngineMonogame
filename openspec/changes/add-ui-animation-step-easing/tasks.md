# Tasks

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

**Statuts :** ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked. Une tâche = un commit buildable, message en anglais, qui met à jour ce fichier.

**Contrôles communs**, notés « contrôles » : `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`, puis les tests ciblés du projet touché par `--filter` (`AGENTS.md` §6). Pas de suite complète après chaque tâche.

**Sous-module :** une tâche MGUI fait un commit dans `MGUI/`, selon ses règles, puis un commit ici qui met à jour la référence et ce fichier. Jamais de push sans demande de l'auteur.

**Aucune tâche ne commence avant l'approbation du plan et les réponses à Q1 et Q2 (`proposal.md`).**

## 1. MGUI

- [ ] ⏳ 1.1 Ajouter l'easing intégré `Step`, son ADR et sa ligne d'index, sans numéro réservé d'avance. Mettre à jour la liste des easings et la règle « clé d'arrivée » dans `Docs/animation-architecture.md`. Validation : contrôles ; tests MGUI : valeurs en 0, juste avant 1 et en 1 ; piste avancée à 30, 60 et 144 images par seconde sans valeur intermédiaire ; dernière clé, répétition, aller-retour ; aller-retour JSON ; tests existants des easings adaptés au vingtième nom ; aucune allocation. Commit MGUI : `feat(animation): add the built-in Step easing`. Commit ici : `feat(ui): take the Step easing of MGUI`.
- [ ] ⏳ 1.2 (si Q2 = A) Refuser un easing de clé inconnu dans les trois lecteurs de clés, et corriger la phrase de `Docs/animation-architecture.md`. Validation : contrôles ; tests d'un nom inconnu, d'un nom absent et d'un `cubic-bezier` par lecteur ; nouveau scan des `.uiscreen` du dépôt. Commit MGUI : `fix(animation): refuse an unknown key frame easing`. Commit ici : `fix(ui): refuse an unknown easing on an animation key`.

## 2. CasaEngine

- [ ] ⏳ 2.1 Prouver le saut dans un écran en données et dans l'aperçu : tests dans `DataDrivenScreenAnimationTests` et `UIScreenPreviewAnimationsTests`, sans code de production. Mesurer aussi, à 30, 60 et 144 images par seconde, l'instant du saut d'un nœud de durée nulle placé dans une séquence, et noter le résultat ici. Validation : contrôles ; un test par scénario du delta de spec. Commit : `test(ui): cover stepped keys in a data-driven screen`.
- [ ] ⏳ 2.2 Dans `Projects/PixelUiSample`, faire clignoter `lblPress` de l'écran de démarrage par une piste `Step`, à la place des quatre nœuds de la séquence répétée, avec les mêmes durées. Mettre à jour son `README.md`. Validation : contrôles ; test qui charge le sample et lit l'opacité avant et après chaque saut ; essai de l'auteur dans le Launcher (🧪 jusque-là). Commit : `feat(samples): blink the splash prompt with stepped keys`.

## 3. Documentation et revue

- [ ] ⏳ 3.1 Compléter `docs/engine/data-driven-screens.md` (exemple, clé d'arrivée, correspondance avec Unity et Unreal, limites) et la ligne S24 de `docs/documentation-coverage.md`, d'après le diff réel. Validation : relecture contre le code ; `bash Tools/check-docs.sh --strict`. Commit : `docs(ui): document stepped animation keys`.
- [ ] ⏳ 3.2 Relecture indépendante, puis validation finale par groupes de tests sous le chien de garde (`Tools/test-resources/run-test-groups.sh`), quand aucun autre `testhost` ne tourne. Validation : `openspec validate add-ui-animation-step-easing --strict`. Commit : `docs(openspec): record the final validation of the step easing`.

## Points ouverts

- Q1 et Q2 de `proposal.md`.
- Non mesuré : le retard d'une image d'un nœud de durée nulle dans une séquence, déduit du code (tâche 2.1).
- Suite hors de ce dépôt : remplacer les clés 0,999 et 1 du convertisseur de dbz-legends-decomp par une clé `Step`.
