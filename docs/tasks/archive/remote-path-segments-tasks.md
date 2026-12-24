# Plan agent IA — Le pilotage refuse tout chemin dont un segment finit par un point ou une espace — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/remote-path-segments-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-09.md).

- **Sujet** : fermer le point ouvert O4 du plan `origin-main-integration-2-tasks.md` : le contrôle des liens du pilotage de l'éditeur est trompé par un dossier dont le nom finit par un point ou une espace ; le contrôle commun refuse désormais tout chemin dont un segment finit ainsi.
- **Période** : 2026-11-19 (plan, approbation, exécution en mode `AUTO`, vérification, archivage).
- **Branche** : moteur `chantier/remote-path-segments` (sur `9d15c42b8`) ; jeu : une branche du projet consommateur (pointeur et documents).
- **Fusion** : correctif `40681136e` ; têtes vérifiées moteur `2a692800b`, jeu `29b99c1` ; avance rapide de `main` et de `remaster` puis push prévus (P9, D2), « faite pour le moteur si ce commit est lu sur `origin/main` » ; hash de fusion non précisé dans le plan.
- **ADR produites** : aucune nouvelle ; une phrase ajoutée à la note A3 de l'[ADR-0093](../../decisions/0093-editor-remote-control-covers-assets-panels-and-automation.md).
- **Documents** : [editor-remote-control.md](../../editor/editor-remote-control.md) (règle et limites).

## Résultat

Les six tâches (T0.1, T1.1, T2.1, T3.1, T4.1, T4.2) sont ✅. T0.1 a prouvé la sortie du projet par référence d'asset, `world.open` et `--open-asset`. T1.1 ajoute dans `IsFreeOfLinksBelowRoot` (`EditorRemoteValidation.cs`) une passe de texte refusant tout segment finissant par un point ou un blanc, avec messages dédiés (`DescribeNameEnding`) et 73 lignes de test (`EditorRemotePathSegmentTests.cs`, `PathSegmentJunctions.cs`). `CasaEngine.Tests` 8314/8314 ; éditeur lancé : essai refusé, parcours 185/185, contrat des 54 commandes et smokes inchangés ; jeu compilé, M9 identique. Vérification indépendante CONFIRMED (une condition documentaire réfutée puis corrigée).

## Décisions

- D1, P2, P6 : refus partout par une règle de texte dans le contrôle commun, documentée par une phrase de l'ADR-0093 ; ADR-0093.
- D2, D3, P1, P5, P7 à P10, P12, S5-2 à S5-6, S5-8, S5-9, E1 à E3 : avance et push, mode `AUTO`, branches, preuve des tests, essais dans l'éditeur lancé, jeu, copies et jonctions, statut de T4.2, règles d'exécution ; sans ADR.
- P3, P4, P11, S5-1, S5-7 : messages de nom, rien n'est retiré, résidus acceptés (noms réservés de Windows, racine du projet, liens physiques), sens de `linkPath` ; sans ADR.

## Restes à faire et points ouverts

- Aucune tâche non ✅.
- O3 (pour l'auteur) : étendre ou non le refus aux noms réservés de Windows (`NUL`, `CON`, `COM1`…) ; Windows 10 non essayé.
- O4 (pour l'auteur, défaut existant) : un nom court 8.3 en dernière position d'un drapeau de dossier de l'automatisation (`--content-folder`, `--create-particle-asset`) échappe à la règle ; un nom long finissant par un point se comporterait probablement de même (non essayé).
- Résidus non traités (P11) : racine du projet et ancêtres, liens physiques, course entre contrôle et usage ; smokes d'automatisation et Windows 10 non rejoués par les vérificateurs.
- Archivage du plan `offline-world-writer-tasks.md` laissé à l'auteur (hors périmètre).
