# Spécification — Système de coroutines pour CasaEngine

> **Status:** Partial
> **Verified against:** `caf1c6e8`
> **Summary:** World-scoped coroutine system (IEnumerator based, Unity-like) with wait instructions, nesting, handles, ownership, debug API and per-coroutine exception isolation. Planned extensions are in the design notes.
> **Code:** `CasaEngine/Framework/Scripting/Coroutines/` (`CoroutineManager`, `CoroutineHandle`, `ICoroutineInstruction`), `WorldRuntimeSystems`, `Entity`, `EntityComponent`

Les propositions non implémentées (phases `LateUpdate`/`FixedUpdate`/`EndOfFrame`, politiques de propriétaire, instructions d'attente supplémentaires, fenêtre d'éditeur, couche de commandes séquentielles, optimisations) sont dans [coroutines_specifications-design-notes.md](coroutines_specifications-design-notes.md). Les décisions sont dans [ADR-0021](../decisions/0021-coroutines-v1.md).

## Principe

Une coroutine est une méthode C# retournant `IEnumerator`. Elle s'exécute jusqu'à un `yield return`, puis le moteur la reprend plus tard selon la valeur rendue. Elle permet d'écrire une séquence dans le temps sans état, timer ni booléen dans `Update`.

```csharp
IEnumerator IntroSequence()
{
    playerInput.Enabled = false;

    yield return MoveEntityTo(npc, targetPosition, 1.5f);
    yield return new WaitForSeconds(0.5f);

    dialogueBox.Show("Bienvenue !");
    yield return new WaitUntil(() => dialogueBox.IsClosed);

    playerInput.Enabled = true;
}
```

`MoveEntityTo` et `dialogueBox` sont des exemples d'écriture, pas des types du moteur. Une démonstration jouable existe : `CoroutineDemo` (`CasaEngine.Demos/Demos/CoroutineDemo.cs`, thème Gameplay de `DemosGame`).

## Portée : un manager par World

Chaque `World` possède son `CoroutineManager` : `World.CoroutineManager` est `RuntimeSystems.CoroutineManager` (`WorldRuntimeSystems`), aussi exposé par `GameplayContext.CoroutineManager`. `ManagerId` est unique par instance (compteur statique incrémenté de façon atomique). Il n'existe pas de manager global, UI ou éditeur.

`WorldRuntimeSystems.Update(FrameTime)` appelle `CoroutineManager.Update(new CoroutineUpdateContext(frameTime))` en premier, puis `CutsceneDirector.AdvancePlayClock`, puis `CharacterMotion.Update` : une coroutine qui émet une demande de mouvement la voit prise en compte à la même frame. `World.Update(float)` convertit le temps écoulé avec `FrameTime.FromElapsedTime` (échelle 1) et appelle `World.Update(FrameTime)`. `WorldRuntimeSystems.Clear()` stoppe toutes les coroutines.

Une seule phase existe : `Update`.

## Temps

`FrameTime` (`CasaEngine/Core/Time/FrameTime.cs`) contient `DeltaTime`, `UnscaledDeltaTime`, `TotalTime`, `UnscaledTotalTime`, `TimeScale`, `FrameIndex`. `CoroutineUpdateContext` en reprend `DeltaTime`, `UnscaledDeltaTime`, `TimeScale`, `FrameIndex` (constructeur depuis les quatre valeurs, ou depuis un `FrameTime`).

La pause est représentée par `TimeScale = 0` : `DeltaTime` est alors nul, donc `WaitForSeconds` ne progresse pas ; `WaitForSecondsRealtime` (qui lit `UnscaledDeltaTime`) et `WaitForFrames` continuent tant que `World.Update` est appelé.

## API

`ICoroutineManager` (implémentée par `CoroutineManager`) :

| Membre | Rôle |
|---|---|
| `StartCoroutine(IEnumerator)` / `(…, object owner)` / `(…, object owner, string name)` | démarre une coroutine ; retourne un `CoroutineHandle`. Un `routine` nul lève `ArgumentNullException`. La coroutine est placée en attente de démarrage et rejoint la liste active au prochain `Update` ; sa première exécution a lieu à ce `Update` |
| `StopCoroutine(handle)` | marque la coroutine comme stoppée ; un handle périmé est ignoré |
| `StopAllCoroutines()` | stoppe toutes les coroutines du manager |
| `StopAllCoroutines(object owner)` | stoppe celles dont `Owner` est la même référence (`owner` nul lève `ArgumentNullException`) |
| `IsRunning(handle)` | vrai si le handle désigne une coroutine ni stoppée ni terminée |
| `SetCoroutineName(handle, name)` | nomme une coroutine existante |
| `GetActiveCoroutines()` | liste de `CoroutineDebugInfo` |
| `Update(CoroutineUpdateContext)` | avance toutes les coroutines actives |

`CoroutineManager` ajoute `ManagerId` et `ThrowCoroutineExceptionsInDebug` (hors interface).

### `CoroutineHandle`

Struct `readonly` avec `ManagerId`, `Slot`, `Generation`, `IsValid` (`ManagerId != 0`, `Slot >= 0`, `Generation > 0`), la valeur `CoroutineHandle.Invalid`, l'égalité et les opérateurs `==`/`!=`. Les coroutines vivent dans des slots réutilisés ; chaque démarrage reçoit une génération unique (compteur qui repart à 1 avant `int.MaxValue`), de sorte qu'un handle périmé ne désigne jamais une nouvelle coroutine.

### Instructions

Un `yield return` accepte :

| Valeur rendue | Effet |
|---|---|
| `null` | reprise à la frame suivante (`FrameIndex + 1`) |
| `ICoroutineInstruction` | reprise quand `IsCompleted(context)` rend vrai, testé à chaque `Update` |
| `IEnumerator` | coroutine imbriquée : poussée sur la pile de la coroutine ; le parent reprend quand elle est finie |
| `CoroutineHandle` | attend la fin de la coroutine ciblée |
| autre type | `InvalidOperationException` ("Unsupported coroutine yield type"), traitée comme une exception de coroutine |

Instructions fournies, toutes `sealed` dans `CasaEngine.Framework.Scripting.Coroutines` :

| Type | Comportement |
|---|---|
| `WaitForSeconds(float duration)` | soustrait `DeltaTime` d'un reste gardé en `double` (ADR-0392) ; terminé quand le reste est ≤ 1e-6 ; expose `Duration`, `RemainingTime` (arrondi en `float`) |
| `WaitForSecondsRealtime(float duration)` | idem avec `UnscaledDeltaTime`, reste gardé en `float` |
| `WaitForFrames(int frameCount)` | décrémente à chaque `Update` ; terminé quand le reste est ≤ 0 ; expose `FrameCount`, `RemainingFrames` |
| `WaitUntil(Func<bool>)` | terminé quand le prédicat rend vrai ; prédicat nul : `ArgumentNullException` |
| `WaitWhile(Func<bool>)` | terminé quand le prédicat rend faux |

Les instructions portent leur état (temps restant) : une instance ne se réutilise pas pour deux attentes simultanées.

`yield return CoroutineHandle` : un handle terminé ou stoppé reprend immédiatement ; un handle invalide ou d'un autre `CoroutineManager` produit un avertissement (`Logs.WriteWarning`) et la coroutine reprend, ou une `InvalidOperationException` si `ThrowCoroutineExceptionsInDebug` est vrai ; un handle qui désigne la coroutine courante lève toujours `InvalidOperationException`.

Une coroutine se termine quand sa pile d'énumérateurs est vide ; les énumérateurs `IDisposable` sont disposés (à la fin, à l'arrêt, à la libération du slot).

## Propriétaire (owner)

Le propriétaire est un `object` quelconque ; `StopAllCoroutines(owner)` compare par référence. Les helpers :

- `Entity.StartCoroutine(routine)` / `(routine, name)`, `StopCoroutine`, `StopAllCoroutines()` (publics) : propriétaire = l'entité ; lèvent `InvalidOperationException` si l'entité n'est pas dans un `World` (pour le démarrage).
- `EntityComponent.StartCoroutine(routine)` / `(routine, name)`, `StopCoroutine`, `StopAllCoroutines()` (protégés) : propriétaire = le composant ; démarrage impossible hors d'une entité dans un `World`.

Arrêt automatique :

- `Entity.Destroy()` appelle `StopAllOwnedCoroutines()` : coroutines de l'entité, de ses composants (racine, liste, enfants de `SceneComponent`) et de ses entités enfants.
- `World` appelle `StopAllOwnedCoroutines()` au retrait effectif de l'entité.
- `EntityComponent.Detach()` stoppe les coroutines du composant.
- `WorldRuntimeSystems.Clear()` stoppe tout.

Désactiver un propriétaire (`IsEnabled`, `Enabled`) ne stoppe pas ses coroutines.

## Erreurs

Une exception levée dans `MoveNext` ou par une instruction : la coroutine est marquée fautive (`Fault`) et stoppée, l'exception est enveloppée avec le nom, le propriétaire et le handle (`Coroutine '<name>' failed. Owner: … Handle: …`) et écrite par `Logs.WriteException` ; les autres coroutines continuent. Si `ThrowCoroutineExceptionsInDebug` est vrai, le manager nettoie ses listes puis relance l'exception d'origine après avoir traité la coroutine fautive.

Une boucle sans `yield` dans une coroutine bloque le thread dans `MoveNext()` : le manager ne peut pas l'empêcher.

## Debug

`GetActiveCoroutines()` rend un `CoroutineDebugInfo` par coroutine ni stoppée ni terminée : `Id` (= `Handle.Slot`), `Handle`, `Name`, `OwnerName` (`ObjectBase.Name` ou `ToString()`), `CurrentInstruction` (nom du type de l'instruction, `CoroutineHandle`, `NextFrame`, ou type de la dernière valeur rendue), `IsPaused` (vrai à l'état `Waiting`), `RemainingTime` (renseigné pour `WaitForSeconds` et `WaitForSecondsRealtime`), `State` (`Running`, `Waiting`, `Stopped`, `Completed`, `Faulted`).

Le seul consommateur dans l'éditeur est le panneau de détails de cinématique (`CutsceneDetailsPanel`, ligne "Coroutines" : nombre de coroutines actives, via `CutsceneDebugSnapshot`). Il n'existe pas de fenêtre dédiée (voir les notes de conception).

## Sérialisation

L'état interne des coroutines n'est pas sérialisé : une coroutine runtime n'est pas sauvegardée. Les séquences sauvegardables et éditables sont portées par les cinématiques ([cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md)), qui s'exécutent au-dessus des coroutines.

## Règles d'usage

- Mettre un `yield` dans toute boucle longue ; ne pas faire de calcul bloquant dans une coroutine ; ne pas l'utiliser comme thread.
- Ne pas démarrer une coroutine à chaque frame sans contrôle : chaque appel alloue un énumérateur.
- Associer une coroutine à un propriétaire quand elle dépend d'un objet.
- `WaitForSeconds` est limité par la granularité de la frame (reprise à la première frame après expiration).
- `WaitUntil` prend un délégué : le créer une fois plutôt qu'à chaque attente (voir `CoroutineDemo`).

## Tests

`CasaEngine.Tests/Scripting/Coroutines/` : `CoroutineManagerCoreTests` (fin naturelle, `yield return null`, arrêt, handle périmé sur slot réutilisé, arrêt par propriétaire), `CoroutineManagerInstructionTests` (les cinq instructions, imbrication, attente d'un handle, handle terminé ou invalide, auto-attente), `CoroutineManagerDebugTests` (infos de debug, nom, exception isolée, mode strict, helpers `Entity` et composant), `CoroutineWorldOwnershipTests` (`World.Clear`, `Entity.Destroy`, `Detach`).
