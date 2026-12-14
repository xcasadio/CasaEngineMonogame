# Coroutines — design notes

> **Status:** Design only
> **Verified against:** `caf1c6e8`
> **Summary:** Coroutine features proposed in the original specification and not built: extra update phases, owner policies, more wait instructions, an editor debug window, a sequence-command layer, performance options.
> **Code:** none (see [coroutines_specifications.md](coroutines_specifications.md) for what exists)

Text moved unchanged in substance from `coroutines_specifications.md`. Nothing here exists in the code (`rg` for `CoroutineUpdatePhase`, `CoroutineOwnerPolicy`, `ISequenceCommand`, `WaitForAnimation`, `WaitForEvent`, `WaitForEndOfFrame` finds no match). The built equivalent of the sequence layer is the cutscene system, see [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md).

## Phases d'exécution (V2)

Pour la V1, une seule phase suffit :

```text
Update
```

Pour une V2, le système peut gérer plusieurs phases :

```csharp
public enum CoroutineUpdatePhase
{
    Update,
    LateUpdate,
    FixedUpdate,
    EndOfFrame
}
```

Instructions futures :

```csharp
yield return new WaitForFixedUpdate();
yield return new WaitForLateUpdate();
yield return new WaitForEndOfFrame();
```

---

## Politique de propriétaire

État réel : un propriétaire désactivé ne stoppe pas ses coroutines ; la destruction, le `Detach()` et le retrait du monde les stoppent. Le tableau ci-dessous est la recommandation d'origine, non implémentée au-delà de ce comportement.

Le moteur doit définir clairement ce qui arrive aux coroutines quand leur propriétaire change d’état.

Recommandation V1 :

| Événement propriétaire | Comportement recommandé |
|---|---|
| Composant désactivé | Option configurable |
| GameObject désactivé | Stop automatique par défaut |
| Scène déchargée | Stop automatique |
| Objet détruit | Stop automatique |
| Changement de monde | Stop automatique sauf coroutines globales |

Option possible :

```csharp
public enum CoroutineOwnerPolicy
{
    StopWhenOwnerDisabled,
    ContinueWhenOwnerDisabled,
    StopWhenOwnerDestroyed
}
```

Pour la V1, on peut commencer avec :

```text
StopWhenOwnerDestroyed
```

et ajouter les autres politiques ensuite.

## Instructions d'attente à prévoir

## 4.2 V2 utile

```text
WaitForAnimation
WaitForTween
WaitForDialogueClosed
WaitForSceneLoaded
WaitForAssetLoaded
WaitForInput
WaitForEvent
WaitForEndOfFrame
WaitForFixedUpdate
WaitForLateUpdate
```

---

## 4.3 V3 avancée

```text
WaitForTask
WaitForJob
WaitForSignal
WaitForTimelineMarker
WaitForNetworkResponse
WaitForPhysicsStep
WaitForRenderFence
```

## Fenêtre d'éditeur Debug > Coroutines

Dans l’éditeur CasaEngine, prévoir une fenêtre :

```text
Debug > Coroutines
```

Informations à afficher :

| Colonne | Description |
|---|---|
| Id | identifiant interne |
| Name | nom de la coroutine |
| Owner | objet ou composant propriétaire |
| Current Yield | instruction en attente |
| Remaining Time | temps restant si connu |
| State | Running / Waiting / Stopped / Completed |
| Started At | frame ou temps de démarrage |

Actions utiles :

- arrêter une coroutine ;
- arrêter toutes les coroutines d’un objet ;
- filtrer par scène ;
- filtrer par propriétaire ;
- afficher les coroutines globales ;
- afficher les coroutines bloquées depuis trop longtemps.


## Sérialisation : alternative recommandée

Pour les séquences qui doivent être sauvegardées, utiliser un système de script explicite.

Exemple :

```json
{
  "actions": [
    { "type": "MoveEntity", "entity": "npc_01", "target": [10, 0, 4], "duration": 1.5 },
    { "type": "Wait", "duration": 0.5 },
    { "type": "Dialogue", "textId": "intro_hello" }
  ],
  "currentActionIndex": 1,
  "elapsedInCurrentAction": 0.3
}
```

La coroutine peut servir à exécuter ce script, mais l’état sauvegardable doit appartenir au système de script, pas à l’`IEnumerator`.

## Extension vers un système de commandes séquentielles

À terme, les coroutines peuvent servir de base à un système plus haut niveau :

```csharp
public interface ISequenceCommand
{
    IEnumerator Execute(SequenceContext context);
}
```

Exemples de commandes :

```text
MoveEntityCommand
PlayAnimationCommand
WaitCommand
ShowDialogueCommand
SetCameraTargetCommand
FadeScreenCommand
EnableInputCommand
LoadSceneCommand
```

Exemple :

```csharp
public sealed class WaitCommand : ISequenceCommand
{
    public float Duration { get; set; }

    public IEnumerator Execute(SequenceContext context)
    {
        yield return new WaitForSeconds(Duration);
    }
}
```

Cela permettrait à CasaEngine d’avoir :

- un runtime simple ;
- une représentation éditable ;
- une sérialisation propre ;
- un affichage des actions dans l’éditeur ;
- une base pour les cinématiques et événements scriptés.

## Optimisations possibles (V2/V3)

Pour une V2/V3 :

- pooler certaines instructions ;
- éviter les lambdas dans les chemins critiques ;
- utiliser des structs pour certaines instructions ;
- créer des instructions réutilisables ;
- ajouter des compteurs de coroutines actives ;
- profiler les allocations ;
- limiter les coroutines par propriétaire si nécessaire.
