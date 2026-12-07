# Plan agent IA — Isoler et fusionner les correctifs des iris et des sphères — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/iris-fix-integration-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-05.md).

- **Sujet** : conserver le chantier PBR suspendu sur `feature/skinned-pbr` et fusionner dans `main` les corrections des iris, de la transparence associée et du raccord IBL des sphères.
- **Période** : 2026-11-26
- **Branche** : `feature/skinned-pbr` (chantier PBR conservé), `fix/iris-and-ibl-integration` (branche corrective depuis `main`)
- **Fusion** : plan clos le 2026-11-26, `9603ca1d` livré par l'avance rapide de `main` sur le commit de clôture ; aucun push
- **ADR produites** : aucune (les ADR-0163 et ADR-0164 citent ce plan comme livraison)
- **Documents** : aucun

## Résultat

T0.1, T1.1 et T2.1 sont ✅. `feature/skinned-pbr` créée depuis `5f441017` avec T3.2 en 🧪. La branche corrective applique les six commits cités (`57c33878`, `c359e052`, `d96a6554`, `5868d1bc`, `03efad02`, `c37d6536`) sans les évolutions UV, morphs et PBR. 8 879 tests complets réussis, builds Release moteur et éditeur sans erreur, comparaison RGB des sphères à 1024×768 : 0 pixel différent sur 786 432 entre le correctif IBL seul et les corrections réunies ; cinq démos lancées, revue indépendante sans défaut d'intégration.

## Décisions

- D1 à D3, E1 à E4 : fusion des correctifs sans push, exclusion des évolutions UV, morphs et PBR, PBR conservé sur `feature/skinned-pbr`, assertions obsolètes adaptées, instrumentation de caméra retirée, erreurs glTF conservées, fusion par avance rapide ; toutes sans ADR (conduite de chantier).

## Restes à faire et points ouverts

- Aucun point ouvert. Réserves : captures de démarrage vides pour Loading et IK (symptôme antérieur), erreurs glTF préexistantes des trois GLB conservées.
- Hors périmètre : reprise du PBR importé, des UV, des morphs, des sondes et du clear coat (T3.2 en 🧪 sur `feature/skinned-pbr`) ; push, suppression de branches ou de stashes.
