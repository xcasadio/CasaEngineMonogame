# CasaEngine Architecture Refactor Tasks — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/CasaEngine_architecture_refactor_tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-01.md).

- **Sujet** : huit tâches de refactor (CASA-ARCH-001 à 008) issues de l'audit d'architecture UI, pour rendre le moteur prêt à héberger MGUI.
- **Période** : non précisé dans le plan
- **Branche** : non précisé dans le plan
- **Fusion** : non précisé dans le plan
- **ADR produites** : aucune
- **Documents** : aucun (audit d'origine : [rapport d'audit](../../audits/CasaEngine_architecture_audit_report.md))

## Résultat

Les huit tâches sont ✅. Factory de runtime UI injectable hors de `CasaEngineGame` (`IUIViewRuntimeFactory`, `MguiViewRuntimeFactory`), chemin joueur → vue → `UIView` (`InputRouter`, `PlayerController`, `ViewManager`), dispatch input unique et contrat de focus/capture/modalité, chaîne world-space UI (`WorldUIComponent`), accès ciblé aux `UIView`, service de navigation d'écrans (`GameScreenManager`, RPGDemo), contexte de services explicite pour les factories UI.

## Décisions

- E1 (ARCH-001) : factory UI injectée depuis le composition root, MGUI par défaut ; sans ADR.
- E2 (ARCH-002) : affectation joueur → vue → `UIView` standardisée ; sans ADR.
- E3 (ARCH-003) : une seule source de vérité pour le dispatch input par vue, runtime et éditeur ; sans ADR.
- E4 (ARCH-004) : contrat unique de focus, capture et modalité ; sans ADR.
- E5 (ARCH-005) : world-space UI de bout en bout ; sans ADR.
- E6 (ARCH-006) : accès explicite à la `UIView` ciblée, plus de « première vue » ; sans ADR.
- E7 (ARCH-007) : navigation d'écrans comme service runtime ; sans ADR.
- E8 (ARCH-008) : contexte de services explicite pour les factories UI ; sans ADR.

## Restes à faire et points ouverts

- Aucun.
