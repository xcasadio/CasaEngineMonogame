# World Message Bus Migration Tasks — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/world-message-bus-migration-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-10.md).

- **Sujet** : remplacer `MessageManagerRouter` (singleton global, horloge système) par un `WorldMessageBus` scopé au world et piloté par le temps de simulation, et porter `WestWorldWithMessaging` dessus.
- **Période** : état observé le 2026-03-23 (seule date écrite dans le plan).
- **Branche** : non précisé dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune.
- **Documents** : [world-message-bus-migration-notes.md](../../engine/world-message-bus-migration-notes.md) (non nommé dans le plan, trouvé par recherche).

## Résultat

Les neuf tâches (MSG-001 à MSG-009) sont ✅. Bus de messages world-scoped (`WorldMessageBus` / `IWorldMessageBus`) sous `CasaEngine/Framework/AI/Messaging/`, queue différée pilotée par le temps de simulation avec ordre stable, enregistrement d'endpoints d'entités adressés par `Guid`, réception via `FSMComponent` ou un composant inbox, `MessageManagerRouter` réduit à un adaptateur legacy ou obsolète, `WestWorldWithMessaging` porté dans `CasaEngine.AISamples` avec `GameplayProxy`, test borné de dispatch immédiat et différé, note de migration.

## Décisions

- E1, E2 : objectif et périmètre de la migration, sans ADR.
- E3 à E6 : architecture cible (bus scopé au world, endpoints par `IMessageable` ou composant inbox, router global obsolète, temps de simulation explicite), sans ADR.
- E7 : règles d'exécution (un commit par tâche, validations minimales), sans ADR.
- E8 à E12 : contrat du bus, queue différée à ordre stable, résolution des endpoints, réception par la FSM, retrait du router au rang d'adaptateur, sans ADR.
- E13 à E15 : port de `WestWorldWithMessaging`, validation bornée, documentation de la voie moderne, sans ADR.

## Restes à faire et points ouverts

- Aucun.
