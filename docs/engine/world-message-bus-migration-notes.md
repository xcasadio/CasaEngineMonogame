# World Message Bus Migration Notes

> **Status:** Implemented
> **Verified against:** `7bb760f7`
> **Summary:** Describes the world-scoped message bus (`World.MessageBus`, `IWorldMessageBus`) used for AI messaging between entities, its simulation-time dispatch, and the endpoint resolution rules.
> **Code:** `CasaEngine/Framework/AI/Messaging/` (`IWorldMessageBus`, `WorldMessageBus`, `IMessageable`), `World.MessageBus`, `PathPlanner`

## Direction moderne

Le gameplay IA du depot passe par un bus scope au `World`.

Point d'entree :

- `World.MessageBus` (propriete `IWorldMessageBus`, un `WorldMessageBus` cree par le constructeur du `World`)
- ou l'abstraction `IWorldMessageBus`

Le bus apporte :

- un scope par world, donc compatible multi-world et runtime multi-instance ;
- un temps de simulation explicite via `CurrentSimulationTime` et `DispatchDueMessages(double)` ;
- un enregistrement automatique d'endpoints a partir des `Entity` (et de leurs enfants) : `World` appelle `MessageBus.RegisterEntity` quand une entite est ajoutee et `UnregisterEntity` quand elle est retiree, `MessageBus.Reset()` au nettoyage du world ;
- une file differee stable : les messages sont tries par `DispatchTime`, puis par ordre d'envoi.

`RegisterEntity` resout l'endpoint d'une entite dans cet ordre : l'entite elle-meme si elle implemente `IMessageable`, sinon un composant `IMessageable` (`GetComponent<IMessageable>()`), sinon son `GameplayProxy` s'il implemente `IMessageable`.

`SendMessage(senderId, receiverId, delayTime, type, extraInfo)` dispatche immediatement quand `delayTime <= 0`, sinon met le message en file avec `DispatchTime = CurrentSimulationTime + delayTime`. `DispatchDueMessages(currentSimulationTime)` met a jour `CurrentSimulationTime` et livre les messages dus. Aucun code du moteur n'appelle `DispatchDueMessages` : c'est a l'appelant (le runner du gameplay) de le faire avec le temps de simulation, pas avec l'horloge machine.

## Pattern recommande

1. Construire les agents IA comme `Entity` + `EntityComponent`.
2. Exposer la reception de messages via un composant `IMessageable` proche de la logique IA.
3. Enregistrer les entites dans `World.MessageBus` via le cycle de vie du world (automatique, voir ci-dessus).
4. Dispatcher les messages differes avec le temps de simulation du runner.

`FiniteStateMachine<T>` implemente `IMessageable` (via `IFiniteStateMachine<T>`) ; `Goal<T>` aussi. Le moteur ne fournit pas de composant d'entite dedie qui enveloppe une FSM : un tel composant est a ecrire cote jeu.

## PathPlanner

`PathPlanner` notifie son proprietaire par `World.MessageBus.SendMessage(...)` quand l'entite a un world. Hors contexte world, il appelle directement `HandleMessage` sur l'entite si elle est `IMessageable`, sinon sur son composant `IMessageable`.

L'ancien `MessageManagerRouter` (singleton global) n'existe plus dans le code.

## Ecart volontaire avec Buckland

Le pattern original Buckland repose sur un dispatcher global singleton. Le port a un bus attache au world, des endpoints d'entites, une simulation deterministic-friendly (temps de simulation, ordre stable) et des FSM alimentees par messages.

## Validation

Commande de build :

- `dotnet build CasaEngine/CasaEngine.csproj -c Debug`

Le projet `CasaEngine.AISamples` et ses samples `westworld` ne sont pas dans le depot : aucune commande de validation par sample n'existe.
