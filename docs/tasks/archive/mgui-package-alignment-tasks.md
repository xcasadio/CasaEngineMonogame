# Plan agent IA — Alignement sur la mise à jour du sous-module MGUI — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/mgui-package-alignment-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-07.md).

- **Sujet** : après la mise à jour du sous-module MGUI (commit `72394285`), restaurer, compiler, tester et lancer l'éditeur : versions de packages alignées sur MGUI, FontStashSharp épinglé, namespaces de brushes renommés, packages de test et outils `dotnet-mgcb` alignés.
- **Période** : 2026-09-13 (décisions arbitrées, révision 2, exécution et clôture)
- **Branche** : `fix/mgui-package-versions` (moteur, depuis `main`) ; dans MGUI : `develop` (`a3ead0f`) et `casaengine/pin-fontstashsharp` (`0f7eb16`, depuis `df22af7`)
- **Fusion** : non précisé dans le plan ; le rapport de tri note un merge dans `main` le 2026-09-14, non poussé, et `casaengine/pin-fontstashsharp` mergée dans `develop` de MGUI (`23cab97`), non poussé
- **ADR produites** : aucune
- **Documents** : aucun

## Résultat

T1.1 à T1.6 sont ✅. `Directory.Packages.props` : MonoGame 3.8.5.1, MonoGame.Extended 6.1.1, `Microsoft.NET.Test.Sdk` 18.10.0, `xunit.runner.visualstudio` 4.0.0. `FontStashSharp.MonoGame` épinglé en 1.5.7 dans `MGUI/Directory.Packages.props` (cause du `MissingMethodException` de l'éditeur : deux versions résolues). 9 fichiers de `using` de brushes renommés (`FillBrushes`, `BorderBrushes`) avec les 19 fichiers de l'auteur. 35 entrées `dotnet-mgcb*` passées en 3.8.5.1 dans 7 manifestes. Les deux solutions compilent à 0 erreur avec un seul numéro de version par package ; `CasaEngine.Tests` : 1618 tests, 1617 réussis, 1 échec (O2) ; `--play-smoke` SampleProject et RPGDemo : 15 PASS, 0 FAIL ; `verifier` CONFIRMED.

## Décisions

- D1 : packages MonoGame de la racine alignés sur MGUI (3.8.5.1 et 6.1.1) ; sans ADR.
- D2 : renommage `Fill_Brushes` vers `FillBrushes` suivi, commit distinct incluant les 19 fichiers de l'auteur ; sans ADR.
- D3 : packages de test alignés (18.10.0 et 4.0.0), `xunit` reste en 2.9.3 ; sans ADR.
- D4 : 5 outils `dotnet-mgcb*` de 7 manifestes en 3.8.5.1 ; sans ADR.
- D5 : `FontStashSharp.MonoGame` épinglé en 1.5.7 dans MGUI, code de CasaEngine inchangé ; sans ADR.
- D6 : CasaEngine reste sur la base MGUI `df22af7`, les 11 commits de `develop` n'entrent pas ; sans ADR.
- D7 : épinglage commité sur `develop` de MGUI puis cherry-pick sur une branche depuis `df22af7`, rien n'est poussé ; sans ADR.
- E1 à E8 : P1 de la première version (racine en 1.6.0) écartée, règles de branche et de commit, exceptions d'indexation, règle des smokes, référence de tests 1618/1617/1, 22 échecs `MGUI.Tests` préexistants, `/rebuild` des contenus (rien à recompiler dans `CasaEngine.Shaders`), `verifier` CONFIRMED ; sans ADR.

## Restes à faire et points ouverts

- O1 : Content Browser dessiné en blocs blancs, cause non attribuée dans le plan ; corrigé le 2026-09-14 sur `fix/ui-primitive-blend-state` selon le rapport de tri.
- O2 : test `EditorThemeAsset_Disables_Docking_Accent_Bars` en échec (partie `Accent` `Hidden` au lieu de `Collapsed`) ; cause non démontrée, décision de l'auteur ; reste à trancher selon le rapport de tri.
- 22 échecs préexistants de `MGUI.Tests` sur `casaengine/pin-fontstashsharp`.
- Push à faire par l'auteur : `develop` et `casaengine/pin-fontstashsharp` de MGUI avant `main` ; un `pull --rebase` de `develop` réécrira `a3ead0f` sans toucher la copie référencée.
- Hors périmètre : les 11 commits de `develop` de MGUI postérieurs à `df22af7` ; autres versions flottantes et manifestes `dotnet-tools.json` de MGUI ; sous-module NvgSharp ; `xunit` et autres packages de la racine ; audits et plans citant MonoGame 3.8.4.1.
