# Audit de séparation éditeur / runtime — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/audit-verify-editor-ingame-separation.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-01.md).

- **Sujet** : audit, sans refactor, de la séparation entre le code éditeur et le code runtime (usages de `#if EDITOR`, dépendances, pipeline d'assets, services), pour produire une liste d'actions exécutable par un autre agent.
- **Période** : non précisé dans le plan
- **Branche** : non précisé dans le plan
- **Fusion** : non précisé dans le plan
- **ADR produites** : aucune
- **Documents** : [editor-runtime-separation-audit-report.md](../../audits/editor-runtime-separation-audit-report.md)

## Résultat

Le plan est un cahier des charges en 14 tâches (inventaire des projets, racines de composition, `#if EDITOR`, responsabilités éditeur dans le runtime et inverse, pipeline d'assets, direction des dépendances, services, nommage, sévérités, architecture cible, liste d'actions, stratégie de commit, contrôle de complétude) sans statut par tâche. Son livrable est le rapport `editor-runtime-separation-audit-report.md`.

## Décisions

- E1 : audit sans refactor ; sans ADR.
- E2 : livrable et structure du rapport imposés ; sans ADR.
- E3 : définition de la bonne séparation runtime / éditeur ; sans ADR.
- E4 : échelle de sévérité Critical / High / Medium / Low et catégories ; sans ADR.
- E5 : architecture cible pragmatique, incrémentale, sans réécriture ; sans ADR.
- E6 : un commit par tâche, dépendances d'abord ; sans ADR.

## Restes à faire et points ouverts

- Aucun.
