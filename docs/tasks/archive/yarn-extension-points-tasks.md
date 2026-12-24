# Plan agent IA — Points d'extension du runner Yarn — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/yarn-extension-points-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-10.md).

- **Sujet** : donner à `YarnDialogueRunner` des points d'extension génériques (stockage de variables injectable, commandes par nom, fonctions, markup, lecture d'une ligne hors dialogue) demandés par un projet consommateur, sans code propre à un jeu dans le moteur.
- **Période** : 2026-09-27.
- **Branche** : `chantier/yarn-extension-points`.
- **Fusion** : non précisé dans le plan (le rapport de tri indique : mergé dans `main` le 2026-09-28, `793d1ee8`).
- **ADR produites** : [ADR-0042](../../decisions/0042-yarn-runner-extension-points.md), [ADR-0043](../../decisions/0043-yarn-function-declarations-at-compile-time.md).
- **Documents** : [yarn_spinner_integration.md](../../engine/yarn_spinner_integration.md) (section « Points d'extension du runner Yarn »).

## Résultat

Toutes les tâches (T0.1, T1.1 à T1.5, T2.1, T2.2) sont ✅. `YarnDialogueRunner` gagne `VariableStorage`, `AddCommandHandler`/`RemoveCommandHandler`/`UnhandledCommand`, `RegisterFunction`, `LocaleCode` ; `YarnDialogueCompiler` accepte une `Yarn.Library` de déclarations ; `DialogueLine.Attributes` et `DialogueMarkupAttribute` livrent le markup au présentateur ; `DialogueAsset.TryGetLineText` et `YarnLineTextParser` lisent une ligne hors dialogue. Vérificateur de clôture REFUTED sur un constat (trois validations sans test), corrigé, puis CONFIRMED ; `CasaEngine.Tests` 1991/1991.

## Décisions

- D1, D2, D4, E1 à E9, E13, E19 : points d'extension génériques, ajouts seulement, liaison du stockage au `Start` acquis, commande inconnue qui ne bloque plus, reprise conditionnelle, noms ordinaux, commandes synchrones, markup visible, pas de démo, ligne hors dialogue, conflit de nom reporté, ADR-0042.
- E11 : fonctions déclarées au compilateur par le jeu, ADR-0043.
- D3 : phrases partagées dans des fichiers Yarn partagés, sans ADR.
- E10, E12 : reprise par `SignalContentComplete()` (réentrance de `Continue()`), détails du parsing de markup, sans ADR.
- E14 à E18, E20, E21 : documentation, vérification de clôture, budget, branche, O2, périmètre, statut du plan, sans ADR.

## Restes à faire et points ouverts

- O3 : contrôle à l'enregistrement d'un nom de fonction en conflit avec une fonction intégrée de Yarn (échoue seulement au `Start`), reporté.
- O5 : aucun test que l'avertissement d'une commande inconnue n'est journalisé qu'une fois par nom ; O6 : aucun test dédié que `DialogueScreen` affiche toujours `Text` (avis P4 reportés).
- Hors périmètre : options Yarn (`->`), commandes asynchrones, import `.yarn` de l'éditeur, localisation multi-langue, pluriel français de Yarn Spinner 3.2.1 (tout ≥ 2 en `many`), shadow lines (défaut à `YarnDialogueCompiler.cs:55`), action de cinématique « démarrer un dialogue ».
- Le plan Yarn `docs/tasks/yarn-spinner-integration-agent-plan.md` garde les tâches 12, 13 et 16 à 18 en ⏳ (ce plan ne réalise que 14 et 15).
