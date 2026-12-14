# Plan agent IA — Coroutines V1 CasaEngine — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/coroutines-v1-implementation-plan.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-01.md).

- **Sujet** : implémentation des coroutines V1 de CasaEngine (`FrameTime`, `CoroutineManager`, instructions d'attente, intégration au `World`, helpers et API de debug).
- **Période** : non précisé dans le plan
- **Branche** : non précisé dans le plan
- **Fusion** : non précisé dans le plan
- **ADR produites** : aucune (décisions portées par [ADR-0021](../../decisions/0021-coroutines-v1.md))
- **Documents** : [coroutines_specifications.md](../../engine/coroutines_specifications.md)

## Résultat

Les 7 tâches sont ✅. `FrameTime` dans `CasaEngine.Core.Time`, `CoroutineHandle`, `ICoroutineManager`, `CoroutineManager` et `CoroutineInstance` sous `CasaEngine/Framework/Scripting/Coroutines`, instructions `WaitForSeconds`, `WaitForSecondsRealtime`, `WaitForFrames`, `WaitUntil`, `WaitWhile`, coroutines imbriquées, `CoroutineManager` dans le `World` avec `World.Update(FrameTime)` et ownership (`World.Clear()`, `Entity.Destroy()`, `Detach()`), `CoroutineDebugInfo` et `GetActiveCoroutines()`, validation par `dotnet test` filtré sur `Coroutines` et build de solution.

## Décisions

- E1 à E9 : scope par `World`, `FrameTime`, pause par `TimeScale`, ownership, structure du handle, `yield return CoroutineHandle`, exceptions, phase `Update` seule, API de debug ; ADR-0021.
- E10 : adaptations au code existant (chemin réel, `EntityComponent`, `World.Update(float)` conservé) ; sans ADR.
- E11 : un commit par tâche, build avant de finir ; sans ADR.

## Restes à faire et points ouverts

- Aucun.
