# Revue du système S26 — IA : décision et apprentissage

- Date : 2026-12-23
- Commit lu : `580f03fd6`
- Objet : audit de revue du système S26, IA : décision et apprentissage, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.49). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S26 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Commit lu : `724ba94b7`. Outils : Read, `rg`, `fd`, Serena (`find_referencing_symbols`), `git log`. CodeGraph n'a pas été utilisé.

**Lu en entier :**
- `CasaEngine/Framework/AI/AIException.cs` (18 lignes).
- `CasaEngine/Framework/AI/Messaging/` : `WorldMessageBus.cs` (153), `IWorldMessageBus.cs` (23), `ScheduledMessageQueue.cs` (69), `Message.cs` (123), `MessageComparer.cs` (55), `MessageManagerHandler.cs` (108), `IMessageManager.cs` (11), `IMessageable.cs` (7), `MessageType.cs` (21), `MessageHandlerDelegate.cs` (2).
- `CasaEngine/Framework/AI/StateMachines/` : `FiniteStateMachine.cs` (95), `IFiniteStateMachine.cs` (13), `IState.cs` (10), `DefaultIdleState.cs` (17).
- `AI/Algorithms/BehaviourTree/` : `BehaviourTree.cs` (113), `BehaviourTreeNode.cs` (33), `IBehaviourTreeCapable.cs` (7).
- `AI/Algorithms/Goals/` : `Goal.cs` (55), `GoalComposite.cs` (87), `GoalProcessingState.cs` (11).
- `AI/Algorithms/FuzzyLogic/` : les 12 fichiers (`FuzzyModule.cs` 101, `FuzzyVariable.cs` 158, `FuzzyRule.cs` 30, `FuzzySet.cs` 50, `FzSet.cs` 35, `FuzzyOperators.cs` 166, `FuzzyHedges.cs` 81, `FuzzyTerm.cs` 14, `FuzzySet_LeftShoulder.cs` 50, `FuzzySet_RightShoulder.cs` 52, `FuzzySet_Singleton.cs` 40, `FuzzySet_Triangle.cs` 54).
- `AI/Algorithms/EvolutionaryComputing/` : `EvolutionaryAlgorithm.cs` (341), `Population.cs` (122), `Chromosome.cs` (122), `ChromosomeComparer.cs` (29), `IEvolutionaryProblem.cs` (17).
- `AI/Algorithms/NeuralNets/FeedForward/NeuralNetwork.cs` (155), `NeuralNetworkTraining.cs` (71).
- `AI/Algorithms/Probability/Bayesian.cs` (167).
- `AI/Algorithms/ReinforcementLearning/QLearning/` : `QLearning.cs` (120), `QLearner.cs` (20), `IQAgent.cs` (6).
- Preuves d'usage : `Projects/CasaEngine.RPGDemo/Controllers/Controller.cs` (52), `CasaEngine.Tests/Core/Collections/CollectionBehaviorTests.cs:55-127`.
- Documents : `docs/decisions/0245-backfill-world-message-bus-migration.md`, `world-message-bus-migration-notes.md` dans `docs/engine/`, la fiche S26 (`docs/audits/retrodoc-audit-systems.md:890-919`).

**Lu en partie :**
- `EvolutionaryComputing/Selection/SelectionAlgorithm.cs:40-122`, `RouletteWheelSelection.cs:18-41`, `SUSSelection.cs:18-48`, `Crossover/DiscreteCrossover.cs:18-42`, `Crossover/PartiallyMappedCrossover.cs:20-30`. Les autres opérateurs (`Crossover/` 7, `Mutation/` 9, `Replacement/` 5, `Scaling/` 5, `TournamentSelection.cs`, `NewStepEventHandler.cs`, `EvolutionObjective.cs`) : seulement les lignes relevées par `rg` (déclarations, `Random`, `Clone`, `AiException`).
- `NeuralNets/FeedForward/NeuralNetworkLayer.cs:150-180` (291 lignes), `NeuralNets/HopField/Hopfield.cs:120-145` (145 lignes).
- `ReinforcementLearning/QLearning/QPolicy.cs:1-81` (114 lignes).
- `CasaEngine/Framework/Scene/World/World.cs` : lignes 185-195, 295-301, 520-555, 930-942, 1180-1195, 1238-1248, 1545-1556, 1585-1595, 1672-1705.
- `CasaEngine/Framework/AI/Pathfinding/PathPlanner.cs:274-295` (S25, comme appelant du bus).
- `Projects/CasaEngine.RPGDemo` : `Controllers/Character.cs:240-265` et `315-340`, `Scripts/ScriptPlayer.cs:70-91`, les lignes `rg` de `ScriptEnemy.cs` et des états `Controllers/*State/*.cs`.
- `CasaEngine.Tests/Application/EntityLeavesWorldDetachTests.cs` et `FailedEntryRollbackTests.cs` : les lignes `rg` sur `MessageBus` et `IMessageable`.

## 1. Défauts de code

### D1 — Aucun code n'appelle `DispatchDueMessages` : les messages différés du bus du monde ne sont jamais livrés
- Gravité : majeur (contraire à ADR-0245, E3 et E9)
- Fichier : `CasaEngine/Framework/AI/Messaging/WorldMessageBus.cs:81-88, 91-107`, `CasaEngine/Framework/Scene/World/World.cs:299`
- Symbole : `WorldMessageBus.SendMessage`, `WorldMessageBus.DispatchDueMessages`
- Preuve :
  - `SendMessage` met un message avec délai en file et rend `true` : `message.DispatchTime = CurrentSimulationTime + delayTime; Enqueue(message); return true;` (lignes 86-88) ;
  - `rg "DispatchDueMessages"` dans tout le dépôt ne trouve que la déclaration (`WorldMessageBus.cs:91`, `IWorldMessageBus.cs:23`). Serena `find_referencing_symbols` sur `WorldMessageBus/DispatchDueMessages` : aucune référence ;
  - ADR-0245, E3 : « empties the queue at each world tick » ; E9 : « bus tickable from a world loop ».
- Faits :
  - `CurrentSimulationTime` ne change que dans `Reset` et `DispatchDueMessages` (lignes 19 et 93). Il reste donc à 0 pendant toute la vie d'un monde.
  - Un message différé reste dans `_scheduledMessages` jusqu'au prochain `Reset` (`World.cs:550`). `PendingMessagesCount` grandit.
  - L'expéditeur reçoit `true` alors que le message ne sera jamais livré.
  - Le document `world-message-bus-migration-notes.md` (`docs/engine/`) le dit : « Aucun code du moteur n'appelle `DispatchDueMessages` : c'est a l'appelant (le runner du gameplay) de le faire ». Aucun runner du dépôt ne le fait non plus.
  - Aucun test n'envoie de message différé : tous les appels de test passent `0.0` (`EntityLeavesWorldDetachTests.cs:272` et suivantes, `FailedEntryRollbackTests.cs:126`).
- Hypothèses : ADR-0245 est au statut `Proposed`. Le document et l'ADR se contredisent sur qui doit appeler `DispatchDueMessages`. L'auteur doit trancher.

### D2 — `MessageManagerHandler` : singleton global sur l'horloge machine, encore présent alors qu'ADR-0245 l'écarte
- Gravité : majeur (contraire à ADR-0245, E1, E5 et E6 ; état global mutable, `AGENTS.md` §9.2)
- Fichier : `CasaEngine/Framework/AI/Messaging/MessageManagerHandler.cs:6, 24, 82, 89`
- Symbole : `MessageManagerHandler.Instance`, `SendMessage`, `Update`
- Preuve : `private static readonly MessageManagerHandler Manager = new();` (ligne 6) ; `message.DispatchTime = DateTime.Now.Ticks + delayTime;` (ligne 82) ; `double currentTime = DateTime.Now.Ticks;` (ligne 89). ADR-0245, E6 : « driven by an explicit simulation time [...], not by the machine clock ».
- Faits :
  - Le délai (en secondes pour l'appelant, d'après l'interface du bus) est ajouté à un nombre de ticks de 100 ns. Un délai de 1,0 vaut 100 ns.
  - Le document du bus dit « L'ancien `MessageManagerRouter` (singleton global) n'existe plus dans le code ». Le type a changé de nom, le motif est resté.
  - Aucun appelant : `rg "MessageManagerHandler|IMessageManager"` hors du dossier ne trouve rien ; Serena ne trouve que les références internes (lignes 5 et 23).
- Hypothèses : `MessageManagerHandler` est le `MessageManagerRouter` de l'ADR renommé. Non vérifié dans l'historique git.

### D3 — `MessageManagerHandler.RegisterForMessage` lève `KeyNotFoundException` au premier appel
- Gravité : bloquant (plantage), sur du code sans appelant
- Fichier : `CasaEngine/Framework/AI/Messaging/MessageManagerHandler.cs:36, 49, 66, 71, 95, 100`
- Symbole : `MessageManagerHandler.RegisterForMessage`, `UnregisterForMessage`, `SendMessage`, `Update`
- Preuve : `if (RegisteredEntities[type] == null)` (ligne 36) sur un `Dictionary<int, Dictionary<Guid, MessageHandlerDelegate>>` vide.
- Faits :
  - L'indexeur d'un `Dictionary` lève sur une clé absente. Il ne rend jamais `null`. Aucune inscription ne peut donc réussir. Même motif aux lignes 49, 66, 71, 95 et 100.
  - Dans `Update`, les `return` des lignes 97 et 102 arrêtent la boucle. Le message déjà retiré (ligne 93) est perdu, et les suivants attendent.
- Hypothèses : aucune.

### D4 — Un message du bus vers un destinataire absent est jeté sans trace
- Gravité : mineur (`AGENTS.md` §9.10, erreur avalée)
- Fichier : `CasaEngine/Framework/AI/Messaging/WorldMessageBus.cs:100-103, 109-117`
- Symbole : `WorldMessageBus.TryDispatch`, `DispatchDueMessages`
- Preuve : `if (!_endpoints.TryGetValue(message.RecieverID, out IMessageable endpoint)) { return false; }`. Dans `DispatchDueMessages`, un `false` ne fait que ne pas incrémenter `dispatchCount`.
- Faits :
  - Pour un envoi immédiat, l'appelant reçoit `false`. `PathPlanner.cs:281` ignore cette valeur.
  - Pour un message différé (D1), le message est retiré de la file et perdu, sans journal. C'est le cas quand le destinataire a quitté le monde entre l'envoi et l'échéance (`UnregisterEntity` aux lignes 531, 938, 1245, 1592 et 1701 de `World.cs`).
  - Un message différé reste en file après le départ de son destinataire, puisque `UnregisterEndpoint` ne touche pas `_scheduledMessages` (ligne 40). Si une entité de même `Id` est inscrite de nouveau, elle le reçoit.
- Hypothèses : ce silence est peut-être voulu. Non documenté.

### D5 — L'adresse d'une entité n'est résolue qu'à son entrée dans le monde
- Gravité : question
- Fichier : `CasaEngine/Framework/AI/Messaging/WorldMessageBus.cs:43-61, 131-137`
- Symbole : `WorldMessageBus.RegisterEntity`, `TryResolveEndpoint`
- Preuve : `endpoint = entity as IMessageable ?? entity.GetComponent<IMessageable>() ?? entity.GameplayProxy as IMessageable;`. Les seuls appels sont dans `World.cs:1189, 1552, 1680` (entrée).
- Faits :
  - Un composant `IMessageable` ajouté après l'entrée de l'entité n'est pas inscrit. Un `GameplayProxy` posé après l'entrée ne l'est pas non plus.
  - Une entité qui n'a aucune adresse à l'entrée n'est jamais inscrite.
  - Un seul `IMessageable` par entité : le premier composant trouvé.
- Hypothèses : non vérifié si un composant peut être ajouté à une entité déjà dans le monde sans repasser par ces chemins.

### D6 — Allocations à chaque message dans le bus
- Gravité : mineur (`AGENTS.md` §9.3)
- Fichier : `CasaEngine/Framework/AI/Messaging/WorldMessageBus.cs:79, 98-99, 121, 128`
- Symbole : `WorldMessageBus.SendMessage`, `Enqueue`, `DispatchDueMessages`
- Preuve : `Message message = new(...)` (ligne 79) ; `new(message, _nextSequence++)` sur un `sealed record` classe (lignes 7 et 121) ; `_scheduledMessages.RemoveAt(0)` (ligne 99) ; `_scheduledMessages.Insert(insertIndex, ...)` (ligne 128).
- Faits :
  - Chaque envoi alloue un `Message`. Chaque envoi différé alloue en plus un `ScheduledMessage`.
  - Retirer en tête d'une `List` coûte O(n) par message livré.
  - `DispatchDueMessages` n'alloue rien d'autre. Aujourd'hui, il n'est jamais appelé (D1).
  - `PathPlanner` envoie à chaque fin de recherche de chemin, pas à chaque frame (`PathPlanner.cs:58, 212, 218`).
- Hypothèses : aucune.

### D7 — `Message` : constante `NoSenderId` et texte d'erreur hérités d'identifiants entiers
- Gravité : mineur
- Fichier : `CasaEngine/Framework/AI/Messaging/Message.cs:6, 102-111`
- Symbole : `Message.NoSenderId`, `Message.ValidateId`
- Preuve : `public const int NoSenderId = -1;` alors que les identifiants sont des `Guid`. `ValidateId` refuse `Guid.Empty` avec le texte « ID must  be greater or equal than -1 ».
- Faits :
  - La constante ne peut pas servir d'expéditeur.
  - Il n'y a aucun moyen d'envoyer un message sans expéditeur : `Guid.Empty` lève `AiException`.
  - Le fichier n'est pas en UTF-8 valide (lignes 117 de `Message.cs`, 39 de `MessageComparer.cs`, 35 de `MessageManagerHandler.cs` : caractère illisible). Mêmes octets dans `Goal.cs:28, 33` et `EvolutionaryAlgorithm.cs:166`.
- Hypothèses : aucune.

### D8 — `FiniteStateMachine` : état initial sans `Enter`, setters qui contournent `Exit`/`Enter`, trace formatée à chaque transition
- Gravité : mineur (`AGENTS.md` §9.3 pour la trace)
- Fichier : `CasaEngine/Framework/AI/StateMachines/FiniteStateMachine.cs:25-32, 34-44, 52-62`
- Symbole : `FiniteStateMachine<T>` (constructeur à trois arguments), `CurrentState`, `GlobalState`, `Transition`
- Preuve : le constructeur pose `_currentState = currentState;` sans `Enter` ; `set => _currentState = value;` ; `Logs.WriteTrace($"FSM: transition {_currentState.Name} -> {newState.Name}");`.
- Faits :
  - Le constructeur à trois arguments et les setters changent d'état sans appeler `Exit` ni `Enter`.
  - `RPGDemo` pose `StateMachine.GlobalState = new EnemyGlobalState();` (`EnemyController.cs:21, 29`) et `PlayerGlobalStateState` (`HumanPlayerController.cs:36`) : l'état global n'a donc jamais son `Enter`.
  - La chaîne interpolée est construite à chaque transition, même si la trace est désactivée. Les transitions se font depuis `Update` des états (chemin chaud).
  - `Transition(null)` lève `NullReferenceException` sur `newState.Name`, sans message.
- Hypothèses : non vérifié si `Logs.WriteTrace` accepte un gestionnaire d'interpolation qui évite le formatage.

### D9 — `BehaviourTree.Update` plante dès qu'un premier nœud est choisi
- Gravité : bloquant (plantage), sur du code sans appelant
- Fichier : `CasaEngine/Framework/AI/Algorithms/BehaviourTree/BehaviourTree.cs:36-41`
- Symbole : `BehaviourTree<T>.Update`
- Preuve : `if (_currentNode != node) { _currentNode.Exit(Owner); ... }`
- Faits :
  - Au premier passage, `_currentNode` vaut `null`. Ligne 38 : `NullReferenceException`. Les lignes 21 et 30 utilisent `?.`, pas la ligne 38.
  - Quand la condition de la racine est fausse (ligne 19), l'arbre quitte le nœud courant puis évalue quand même les enfants (ligne 26). Le commentaire ligne 23 dit « rester dans l'etat ?? ».
  - `BehaviourTreeNode<T>.Update(T)` n'est jamais appelé par l'arbre.
  - `Owner` (ligne 7) n'est jamais assigné dans le fichier.
- Hypothèses : aucune.

### D10 — `BehaviourTree.AddNode` ne peut pas poser la racine, et la recherche par nom ne visite que la première branche
- Gravité : bloquant (résultat faux), sur du code sans appelant
- Fichier : `CasaEngine/Framework/AI/Algorithms/BehaviourTree/BehaviourTree.cs:78-91, 100-112`
- Symbole : `BehaviourTree<T>.AddNode`, `SearchNodeByName`
- Preuve :
  - `if (string.IsNullOrEmpty(parentNodeName)) { _root = node; }` n'a pas de `return`. La suite cherche `GetNodeByName("")`, ne trouve rien et lève `InvalidOperationException` (lignes 105-110). Seule exception : une racine dont le nom est vide, qui serait alors ajoutée comme sa propre enfant (ligne 112).
  - Dans `SearchNodeByName`, `return SearchNodeByName(name, node.Children);` est dans la boucle (ligne 87) : seuls le premier enfant et sa descendance sont visités.
- Faits : on ne peut pas bâtir un arbre avec l'API publique.
- Hypothèses : aucune.

### D11 — `BehaviourTreeNode<T>` dérive d'`Entity` et masque `Entity.Name`
- Gravité : question
- Fichier : `CasaEngine/Framework/AI/Algorithms/BehaviourTree/BehaviourTreeNode.cs:5, 13`
- Symbole : `BehaviourTreeNode<T>`
- Preuve : `public abstract class BehaviourTreeNode<T> : Entity` ; `public string Name => _name;`. `Entity.cs:71` déclare `public new string Name`.
- Faits : chaque nœud est une `Entity` complète, avec ses composants et son `Id`. `Name` la masque sans `new`. Le nœud a un `HandleMessage(T, Message)` mais n'implémente pas `IMessageable`.
- Hypothèses : l'héritage d'`Entity` vient peut-être d'un ancien `BaseObject`. L'auteur dira si c'est voulu.

### D12 — `Chromosome.Clone` vide le génotype de l'original et de la copie
- Gravité : bloquant (résultat faux), sur du code sans appelant hors du dossier
- Fichier : `CasaEngine/Framework/AI/Algorithms/EvolutionaryComputing/Chromosome.cs:53-59, 67-73`
- Symbole : `Chromosome<T>.Clone`
- Preuve : `newChrom = (Chromosome<T>)MemberwiseClone(); newChrom.Genotype.Clear(); for (var i = 0; i < genotype.Count; i++) { newChrom.Genotype.Add(genotype[i]); }`
- Faits :
  - `MemberwiseClone` copie la référence de la liste : la copie et l'original partagent `genotype`.
  - `Clear()` vide cette liste commune, puis la boucle ne tourne pas (`genotype.Count` vaut 0).
  - Tous les croisements et toutes les sélections passent par `Clone` (`DiscreteCrossover.cs:26`, `ArithmethicCrossover.cs:38-39`, `LinealCrossover.cs:42-43`, `MultiPointCrossover.cs:47-48`, `PartiallyMappedCrossover.cs:27`, `RouletteWheelSelection.cs:37`, `SUSSelection.cs:41`, `TournamentSelection.cs:83`, `PermutationInversionMutation.cs:43`). Le calcul évolutionnaire ne peut pas donner de résultat juste.
  - Si `T` n'est ni un type valeur ni `ICloneable`, `Clone` rend `this` (ligne 79) : la « copie » est l'original.
- Hypothèses : aucune.

### D13 — `Population.Clone` boucle sans fin
- Gravité : bloquant (plantage), sur du code sans appelant
- Fichier : `CasaEngine/Framework/AI/Algorithms/EvolutionaryComputing/Population.cs:72-76`
- Symbole : `Population<T>.Clone`
- Preuve : `newPopulation = (Population<T>)MemberwiseClone(); for (var i = 0; i < genome.Count; i++) { newPopulation.Genome.Add(...); }`
- Faits :
  - `newPopulation.Genome` est la même liste que `genome`. Chaque tour en ajoute un élément, donc `genome.Count` grandit à chaque tour et la boucle ne s'arrête qu'à l'épuisement de la mémoire.
  - `rg "\.Clone\(\)"` dans le dossier ne trouve aucun appel sur une `Population`.
- Hypothèses : aucune.

### D14 — Opérateurs évolutionnaires : bornes de tirage et index de départ faux
- Gravité : mineur (résultat biaisé)
- Fichier : `Crossover/DiscreteCrossover.cs:26, 36`, `Crossover/PartiallyMappedCrossover.cs:27`, `Selection/RouletteWheelSelection.cs:30-37`, `Selection/SUSSelection.cs:31-41`, `Selection/SelectionAlgorithm.cs:64-67`
- Symbole : `DiscreteCrossover.Crossover`, `PartiallyMappedCrossover.Crossover`, `RouletteWheelSelection.Select`, `SusSelection.Select`, `SelectionAlgorithm.Selection`
- Preuve :
  - `Generator.Next(0, parents.Count - 1)` : la borne haute est exclusive, le dernier parent n'est jamais tiré. `Generator.Next(0, 1)` rend toujours 0.
  - Roulette : `j = -1; while (total < selectedFitness) { j++; ... }`. Si `NextDouble()` rend 0, `j` reste à -1 et `Chromosomes[j]` lève une exception.
  - SUS : `j = 0` puis `j++` avant la première somme. Le chromosome 0 n'est jamais compté.
  - `if (Scaling != null) { ScaledPopulation = Scaling(population); }` : sans mise à l'échelle, `ScaledPopulation` reste nul, et la roulette et le SUS lèvent `NullReferenceException`.
- Faits : le tirage aléatoire vient du `Random` passé au constructeur de chaque opérateur (`CrossoverAlgorithm.cs:8-10`, `MutationAlgorithm.cs:8-12`, `SelectionAlgorithm.cs:11, 25`). L'appelant choisit la graine, donc le calcul est déterministe à graine égale.
- Hypothèses : les autres opérateurs (mutations, remplacements, mises à l'échelle) n'ont pas été relus en entier.

### D15 — `NeuralNetwork` : couches jamais créées
- Gravité : bloquant (plantage), sur du code sans appelant
- Fichier : `CasaEngine/Framework/AI/Algorithms/NeuralNets/FeedForward/NeuralNetwork.cs:5-7, 23-28`
- Symbole : `NeuralNetwork.Initialize`
- Preuve : `private NeuralNetworkLayer _inputLayer = null;` (et `_hiddenLayer`, `_outputLayer`). `rg "_inputLayer =|new NeuralNetworkLayer"` ne trouve que ces déclarations.
- Faits :
  - Le premier accès, `_inputLayer.NumberOfNodes = nNodesInput;` (ligne 25), lève `NullReferenceException`. Toutes les méthodes publiques font de même.
  - `Update(float elapsedTime)` ignore le temps (ligne 15). `DumpData` est vide (lignes 152-155). `GetOutput` rend `int.MaxValue` en cas d'erreur (ligne 65).
- Hypothèses : aucune.

### D16 — `NeuralNetworkTraining.Training` ne pose jamais les sorties voulues et divise l'erreur par 14
- Gravité : bloquant (résultat faux), sur du code sans appelant
- Fichier : `CasaEngine/Framework/AI/Algorithms/NeuralNets/FeedForward/NeuralNetworkTraining.cs:33-40, 59-62, 68`
- Symbole : `NeuralNetworkTraining.Training`, `InitTrainingData(int, string)`
- Preuve :
  - `for (var j = _neuralNetwork.NumberOfInputNode; j < _neuralNetwork.NumberOfOutputNode; j++) { _neuralNetwork.SetDesiredOutput(j, ...); }` : la boucle va de « nombre d'entrées » à « nombre de sorties », et l'index n'est pas ramené à 0 ;
  - `error = error / 14.0f;` ;
  - `InitTrainingData(int, string)` ignore le fichier et passe `data = null`.
- Faits :
  - Quand le réseau a au moins autant d'entrées que de sorties, aucune sortie voulue n'est posée. Sinon, les index passés à `SetDesiredOutput` sont décalés.
  - La division par 14 ne dépend pas de `_numberOfData`.
- Hypothèses : aucune.

### D17 — Réseaux de neurones et Hopfield : `new Random()` sans graine
- Gravité : question (déterminisme)
- Fichier : `NeuralNets/FeedForward/NeuralNetworkLayer.cs:164`, `NeuralNets/HopField/Hopfield.cs:132, 137`
- Symbole : `NeuralNetworkLayer.RandomizeWeights`, `Hopfield.PropagateNet`
- Preuve : `var rand = new Random();` dans les deux. Hopfield tire `rand.Next(0, _numUnits - 1)` : la dernière unité n'est jamais tirée.
- Faits :
  - Les poids initiaux et l'ordre de propagation changent d'une exécution à l'autre. On ne peut pas passer de générateur.
  - Le calcul évolutionnaire, lui, reçoit son `Random` (D14).
- Hypothèses : l'auteur dira si le déterminisme est exigé ici. La règle « pas fixe déterministe » d'`AGENTS.md` §9.6 vise la physique.

### D18 — `QLearning.Learn` : formule de mise à jour fausse, l'état ne change jamais
- Gravité : bloquant (résultat faux), sur du code sans appelant
- Fichier : `CasaEngine/Framework/AI/Algorithms/ReinforcementLearning/QLearning/QLearning.cs:67, 70-91`, `QPolicy.cs:18-37, 60-79`
- Symbole : `QLearning.Learn`, `QPolicy.GetNewStateFromAction`, `QPolicy.GetQValues(string, int)`
- Preuve :
  - la formule écrite, `res = (1.0f - alpha) * _policy.GetQValues(currentState, i) + (reward + gamma * MaxValueState(agent, /*newState*/currentState));` (ligne 77), n'a pas le facteur `alpha` que porte la version en commentaire (ligne 67, `+ _Alpha * (reward * _Gamma * ...)`). Elle prend `currentState` à la place de `newState` (commentaire dans l'appel) ;
  - `GetNewStateFromAction` rend `pair.Key.Key`, c'est-à-dire l'état reçu (`QPolicy.cs:70`).
- Faits :
  - `State = maxNewState` (ligne 90) reprend donc toujours l'état courant.
  - `GetQValues(state, i)` numérote toutes les actions de l'état, alors que `GetNumberOfActions` et `GetNewStateFromAction` ne comptent que les actions possibles (`agent.IsActionIsPossible`). L'index `i` ne désigne pas la même action dans les deux.
  - `epsilon` (ligne 7) et `_pastReward` (ligne 21) ne servent jamais. `QLearner.Update(float dt)` est vide (`QLearner.cs:10-15`).
  - Le commentaire ligne 87 dit « on change les reward ou probabilité ?? ».
- Hypothèses : aucune.

### D19 — `Bayesian` : énumération des motifs inachevée
- Gravité : mineur
- Fichier : `CasaEngine/Framework/AI/Algorithms/Probability/Bayesian.cs:3-32, 81-122, 134`
- Symbole : `Bayesian.CreatePattern`, `Pattern`, `Bayesian.ComputeProbabilities`
- Preuve : `//TODO : quand p > 0 remettre a zero` (ligne 89) ; `pattern[pos]++;` (ligne 100) avec `pos = 1` au premier appel (ligne 71).
- Faits :
  - Avec `nbPossibilities == 1`, `pattern[1]` sort du tableau (`IndexOutOfRangeException`).
  - `CreatePattern` est récursif, une fois par motif : la profondeur de pile vaut le nombre de motifs (`nbActions ^ nbPossibilities`).
  - `Pattern` implémente `IEquatable<Pattern>` sans redéfinir `Equals(object)` ni `GetHashCode`. Le dictionnaire marche seulement parce que `GetPattern` rend l'instance déjà stockée, par une recherche linéaire (lignes 153-165).
  - Un motif jamais mis à jour donne `0 / 0` (NaN) à la ligne 134, et l'action 0 est rendue.
- Hypothèses : le TODO dit peut-être qu'il manque une remise à zéro dans la boucle des lignes 87-95. Non tranché.

### D20 — Logique floue : validations jamais vraies, haie `FzVery` impossible à construire
- Gravité : mineur
- Fichier : `FuzzyLogic/FuzzyVariable.cs:18, 136-147`, `FuzzyLogic/FuzzySet.cs:17`, `FuzzyLogic/FuzzyHedges.cs:16-24`, `FuzzyLogic/FuzzyModule.cs:89-100`
- Symbole : `FuzzyVariable.Fuzzify`, `FuzzySet.Dom`, `FzVery`, `FuzzyModule.WriteAllDoMs`
- Preuve :
  - `if (val < _dMinRange && val > _dMaxRange)` et `if (value > 1 && value < 0)` ne sont jamais vrais ;
  - `FzVery` : le seul constructeur public prend un `FzVery` (copie) ; celui qui prend un `FzSet` est `private`.
- Faits :
  - Une valeur hors bornes ou un degré hors de [0, 1] passent sans erreur.
  - `_dMinRange` et `_dMaxRange` partent de 0 : la plage d'une variable contient toujours 0, ce qui fausse l'échantillonnage du centroïde si toutes les bornes sont du même signe.
  - `WriteAllDoMs` écrit avec `BinaryWriter.Write(string)`, donc en chaînes préfixées par leur longueur, pas en texte lisible.
  - `FzOr.ClearDom` et `ORwithDom` lèvent `InvalidOperationException` (`FuzzyOperators.cs:152-160`) : un `FzOr` ne peut pas être conséquent d'une règle. Le message le dit.
- Hypothèses : aucune.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. Cherché : `rg -i "psx|playstation"` et les mots « décompilation » ou « frame » dans les trois dossiers et dans `AIException.cs` : aucun résultat.

### 2.2 Hypothèses, à confirmer par l'auteur

Aucune relevée à la lecture. Ce qui a été regardé, au regard de la règle « tout avance avec le temps écoulé » :
- `FiniteStateMachine.Update(float elapsedTime)` passe bien le temps écoulé aux états (`FiniteStateMachine.cs:46-50`).
- `BehaviourTree.Update()` (sans temps) et `GoalComposite.ProcessSubgoals()` font une évaluation par appel. Ils n'ont ni minuterie ni grandeur qui avance par appel.
- `NeuralNetwork.Update(float)` ignore son argument. Il ne fait qu'une propagation (D15).
- Le bus est piloté par un temps de simulation explicite, qui n'est jamais fourni (D1). `MessageManagerHandler` utilise l'horloge machine (D2).
Aucun de ces cas ne compte des frames.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Deux répartiteurs de messages temporisés : `WorldMessageBus` et `MessageManagerHandler`
- Fichiers et symboles : A = `WorldMessageBus` (`IWorldMessageBus`), B = `MessageManagerHandler` (`IMessageManager`).
- Preuve : A, `SendMessage(Guid senderId, Guid receiverId, double delayTime, int type, object extraInfo)` (`WorldMessageBus.cs:77`) ; B, la même signature (`MessageManagerHandler.cs:57`). Les deux livrent immédiatement sans délai et mettent en file sinon.
- Ce qu'ils font en commun : livrer un `Message` à un destinataire désigné par `Guid`, tout de suite ou après un délai.
- Divergences : A est propre à chaque monde et sur temps de simulation ; il adresse un `IMessageable`. B est un singleton global sur `DateTime.Now.Ticks` ; il adresse un délégué par couple (type, destinataire), et il ne marche pas (D3).
- Qui appelle A : `World.cs:299` (création), `PathPlanner.cs:281` (envoi), les tests `EntityLeavesWorldDetachTests` et `FailedEntryRollbackTests`. Qui appelle B : personne (`rg` et Serena).
- Systèmes qui en dépendent : S26 ; le monde (S03 ou équivalent) pour A ; S25 (`PathPlanner`) pour A.
- Piste : ADR-0245 prévoit de retirer B ou de le marquer obsolète.

### X2 — Deux files de messages différés ordonnées par (échéance, ordre d'envoi)
- Fichiers et symboles : A = `WorldMessageBus._scheduledMessages`, avec `ScheduledMessageComparer` ; B = `ScheduledMessageQueue`, avec `ScheduledMessagePriority`.
- Preuve : A, `int timeComparison = x.Message.DispatchTime.CompareTo(y.Message.DispatchTime); ... return x.Sequence.CompareTo(y.Sequence);` (`WorldMessageBus.cs:145-151`) ; B, le même ordre (`ScheduledMessageQueue.cs:61-67`).
- Ce qu'ils font en commun : ranger les messages par échéance, puis par ordre d'envoi à échéance égale.
- Divergences : A est une `List` triée par recherche dichotomique, sans dédoublonnage. B est un `PriorityQueue`, avec un dédoublonnage par `MessageComparer`.
- Qui appelle A : `WorldMessageBus.Enqueue` et `DispatchDueMessages`. Qui appelle B : seulement `MessageManagerHandler` (sans appelant, X1) et le test `CollectionBehaviorTests.cs:94-126`.
- Systèmes qui en dépendent : S26 seul.
- Piste : une seule file, si B survit à X1.

### 3.2 Candidats

### C1 — `UniquePriorityQueue<Message>` avec `MessageComparer` et `ScheduledMessageQueue`
- Fichiers et symboles : `CasaEngine/Core/Collections/UniquePriorityQueue.cs:14-15` (S27) et `ScheduledMessageQueue`.
- Preuve : `UniquePriorityQueue` est marqué `[Obsolete("Use System.Collections.Generic.PriorityQueue<TElement, TPriority> plus an explicit deduplication policy ...")]`. Le test `CollectionBehaviorTests.cs:57-91` le monte encore avec `new MessageComparer(...)`, et `ScheduledMessageQueue` répond à ce texte.
- Ce qu'ils font en commun : file de priorité de messages avec dédoublonnage dans une précision de temps.
- Qui appelle chacun : `UniquePriorityQueue` hors tests, non cherché en dehors de `rg "UniquePriorityQueue"` (aucun appelant hors de sa déclaration et des tests) ; `ScheduledMessageQueue`, voir X2.
- Piste : à trancher avec S27.

## 4. Réponses aux points de la fiche S26

Tableau d'usage (objet principal de la revue). « Hors dossier » veut dire hors du sous-dossier du type. Les recherches : `rg` sur les noms de types et sur les espaces de noms `CasaEngine.Framework.AI.(Messaging|StateMachines|Algorithms)` dans tout le dépôt (tous les `*.cs`, sous-modules et tests compris), plus `rg` hors `*.cs` sur les noms principaux. Aucun `global using` n'importe ces espaces de noms, sauf l'alias `Message` (`CasaEngine/GlobalUsings.cs:12`). Serena `find_referencing_symbols` a été passé sur `EvolutionaryAlgorithm` (aucune référence), `MessageManagerHandler` (références internes seulement) et `WorldMessageBus.DispatchDueMessages` (aucune).

| Sous-ensemble / type | Appelé hors de son dossier | Par quoi (preuve) | Couvert par un test |
|---|---|---|---|
| `Messaging/WorldMessageBus`, `IWorldMessageBus` | oui | moteur : `World.cs:192, 299` (création), `531, 550, 938, 1189, 1245, 1552, 1592, 1680, 1701` (inscription, retrait, `Reset`) ; S25 : `PathPlanner.cs:281` (`SendMessage` immédiat) | oui, envoi immédiat seulement : `EntityLeavesWorldDetachTests.cs:269-285, 310-319, 359, 419-469`, `FailedEntryRollbackTests.cs:126`. Pas de test de `DispatchDueMessages`, du délai ni de `Reset` (D1) |
| `WorldMessageBus.DispatchDueMessages`, `CurrentSimulationTime`, `PendingMessagesCount` | non | aucun appelant (`rg`, Serena) | non |
| `Messaging/Message` | oui | alias global `GlobalUsings.cs:12` ; S25 `PathPlanner.cs:285` ; `RPGDemo` : `Character.cs:254`, `ScriptPlayer.cs:80`, `ScriptEnemy.cs:83`, signatures `HandleMessage` des états | oui, indirectement : `CollectionBehaviorTests.cs:67-125` |
| `Messaging/IMessageable` | oui | S25 `PathPlanner.cs:287, 293` ; `Goal<T>` (`Goal.cs:7`) ; `IFiniteStateMachine<T>` (`IFiniteStateMachine.cs:5`) ; tests `EntityLeavesWorldDetachTests.cs:28, 84` | oui, par les tests du bus |
| `Messaging/MessageType` | oui | S25 `PathPlanner.cs:58, 212, 218` ; `RPGDemo` : `ScriptPlayer.cs:81`, `ScriptEnemy.cs:84`, `Character.cs:254`, états (`PlayerWalkState.cs:57`, `PlayerIdleState.cs:55`, `PlayerHitState.cs:27`, `PlayerAttackState.cs:39`, `PlayerAttack2State.cs:39`, `PlayerAttack3State.cs:32`, `EnemyGlobalState.cs:30`, `EnemyAttackState.cs:33`) | non |
| `Messaging/ScheduledMessageQueue` (interne) | non (code) | seulement `MessageManagerHandler.cs:8, 18, 29` | oui : `CollectionBehaviorTests.cs:94-126` |
| `Messaging/MessageComparer` | non (code) | seulement `ScheduledMessageQueue.cs:11` | oui : `CollectionBehaviorTests.cs:64, 81` (avec `UniquePriorityQueue`, obsolète) |
| `Messaging/MessageManagerHandler`, `IMessageManager`, `MessageHandlerDelegate` | non | aucun appelant (`rg`, Serena) | non |
| `AI/AiException` | oui | S25 : `Graphs/Edge.cs`, `Graphs/Node.cs`, `Graphs/WeightedEdge.cs`, `Pathfinding/GraphSearchAlgorithm.cs:26, 77, 82` ; `Message.cs`, `MessageComparer.cs` ; tout `EvolutionaryComputing/` | non (aucun test ne l'attend) |
| `StateMachines/FiniteStateMachine<T>`, `IFiniteStateMachine<T>` | oui | sample `Projects/CasaEngine.RPGDemo` : `Controllers/Controller.cs:10, 14, 20, 50`, appelé par `Scripts/ScriptPlayer.cs:35` et `ScriptEnemy.cs:47` (`Controller.Update`) ; `Transition` dans `HumanPlayerController.cs:45`, `EnemyController.cs:28`, `CpuPlayerController.cs:25`, `ScriptPlayer.cs:90`, `ScriptEnemy.cs:90` ; `HandleMessage` dans `Character.cs:253`, `ScriptPlayer.cs:80`, `ScriptEnemy.cs:83` | non |
| `StateMachines/IState<T>` | oui | `RPGDemo` : 16 états `Controllers/PlayerState/*`, `EnemyState/*`, `CpuPlayerState/CpuPlayerIdleState.cs:6`, et `Controller.cs:11, 24, 29` | non |
| `StateMachines/DefaultIdleState<T>` | non | seulement `FiniteStateMachine.cs:20-22, 31` | non |
| `Algorithms/BehaviourTree/` (3 types) | non | aucun (`rg` sur `BehaviourTree`, `BehaviourTreeNode`, `IBehaviourTreeCapable` et sur l'espace de noms ; Serena n'a pas résolu le nom générique) | non |
| `Algorithms/EvolutionaryComputing/` (38 fichiers) | non | aucun (`rg` sur l'espace de noms et sur `EvolutionaryAlgorithm`, `Chromosome`, `Population` ; Serena sur `EvolutionaryAlgorithm`) | non |
| `Algorithms/FuzzyLogic/` (12 fichiers) | non | aucun (`rg` sur l'espace de noms et sur `FuzzyModule`, `FuzzyVariable`, `FuzzyRule`, `FzSet`, `FzAnd`, `FzOr`, `FzVery`, `FzFairly`, `FuzzySet`, `IFuzzyTerm`) | non |
| `Algorithms/Goals/` (3 types) | non | aucun (`rg` sur `Goal`, `GoalComposite`, `GoalProcessingState` et sur l'espace de noms) | non |
| `Algorithms/NeuralNets/` (`FeedForward` 3, `HopField` 1) | non | aucun (`rg` sur `NeuralNetwork`, `NeuralNetworkLayer`, `NeuralNetworkTraining`, `Hopfield` et sur les espaces de noms) | non |
| `Algorithms/Probability/Bayesian` | non | aucun (`rg`) | non |
| `Algorithms/ReinforcementLearning/QLearning/` (4 types) | non | aucun (`rg` sur `QLearning`, `QLearner`, `QPolicy`, `IQAgent`) | non |

Conséquence pour la documentation : seuls le bus (`World.MessageBus`, envoi immédiat, inscription automatique), `Message`, `MessageType`, `IMessageable` et la machine à états (`FiniteStateMachine<T>`, `IState<T>`, par le sample `RPGDemo`) sont en usage. Le sample n'emprunte pas le bus : il appelle `StateMachine.HandleMessage` directement (`Character.cs:253`, `ScriptPlayer.cs:80`). `ScriptPlayer` et `ScriptEnemy` sont des `GameplayProxy` qui n'implémentent pas `IMessageable` (`ScriptPlayer.cs:17`, `ScriptEnemy.cs:15`), donc le bus ne les inscrit pas. Tout `AI/Algorithms/` est sans appelant et sans test.

Réponses aux points de la fiche :

1. `WorldMessageBus` « lu lignes 1-70 » : lu en entier. Temps simulé fourni par l'appelant, jamais fourni (D1). Ordre des messages différés : échéance puis ordre d'envoi (`WorldMessageBus.cs:139-152`). Un destinataire absent fait jeter le message sans trace (D4). `Reset` est appelé par `World.ClearEntitiesCore` (`World.cs:550`) ; non vérifié si ce chemin sert à chaque changement de monde. Allocations : D6.
2. `FiniteStateMachine` : confirmé (`Update` : état global puis courant, lignes 48-49 ; `Transition` : `Exit`, trace, `Enter`, lignes 52-62). Voir D8.
3. `BehaviourTree.Update` : confirmé, avec D9 et D10.
4. `BehaviourTreeNode` : confirmé, voir D11.
5. `GoalComposite` (lu lignes 1-40) : lu en entier. Aucun défaut propre relevé.
6. `FuzzyModule` : confirmé (`NumSamples = 15`, `KeyNotFoundException`, `MaxAv`/`Centroid`). Voir D20.
7. `EvolutionaryAlgorithm` : confirmé (validation et `AiException`, lignes 28-55). Voir D12 à D14.
8. `NeuralNetwork` « non lu » : lu, D15.
9. `Bayesian` « lu seulement à la ligne 89 » : lu, D19.
10. `QLearning` : confirmé (`gamma`, `alpha`, `epsilon`, `_pastReward`). Voir D18.
11. Composants d'entité : aucun, confirmé. `BehaviourTreeNode<T>` dérive d'`Entity` (D11). Il n'existe aucun composant qui enveloppe une FSM, ce que le document du bus dit aussi.
12. Outil d'éditeur : aucun, confirmé (`rg` sur les noms principaux dans `CasaEngine.Editor` et `CasaEngine.EditorServices` : rien).
13. Démos, samples, tests : la fiche dit « aucune démo ni projet ». Contredit en partie : le sample `Projects/CasaEngine.RPGDemo` utilise la machine à états et les messages (tableau ci-dessus). Les tests existent pour le bus, `ScheduledMessageQueue` et `MessageComparer`, mais hors de `CasaEngine.Tests/AI/`, qui ne contient bien que de la navigation (6 fichiers `AI/Navigation/*`). Le document du bus dit que `CasaEngine.AISamples` (`westworld`) n'est pas dans le dépôt : confirmé par `fd`.
14. Marqueur `Bayesian.cs:89` (TODO) : confirmé, D19.
15. Marqueur `EvolutionaryAlgorithm.cs:9` (événement `NewStep` en commentaire) : confirmé. `NewStepEventHandler<T>` (`NewStepEventHandler.cs:3`) n'a aucun usage.
16. Marqueur `BehaviourTree.cs:23` : confirmé, D9.
17. « Aucun `NotImplementedException` ni `[Obsolete]` » : confirmé dans le périmètre (`rg`).
18. Mentions PSX : aucune, confirmé.
19. Soupçons PSX : aucun, voir 2.2.
20. Doublon candidat `IWorldMessageBus` / `IMessageManager` : confirmé, X1.
21. Doublon candidat `FzSet` / `FuzzySet` : écarté. `FuzzySet` est la fonction d'appartenance abstraite (`FuzzySet.cs:3, 36`). `FzSet` est un terme `IFuzzyTerm` qui pointe vers un `FuzzySet` pour l'écrire dans les règles (`FzSet.cs:3-17`). Les rôles diffèrent.
22. Doublon candidat `FuzzySetLeftShoulder` / `FuzzySetRightShoulder` : écarté. Ce sont deux formes miroirs (plateau à gauche, plateau à droite : `FuzzySet_LeftShoulder.cs:41-44`, `FuzzySet_RightShoulder.cs:42-45`). Seul le nom de fichier (`FuzzySet_*.cs`) diffère du nom de type (`FuzzySet*`), comme pour `Triangle` et `Singleton`.
23. `SusSelection` : nommage confirmé (fichier `SUSSelection.cs`, type `SusSelection`). Pas de doublon. Voir D14 pour son index.
24. Points ajoutés par la consigne :
    - Machines à états et états de script : `retrodoc-review-scripting-and-coroutines.md` ne mentionne ni `FiniteStateMachine` ni `IState` (`rg`). Relation constatée : les états du sample sont pilotés depuis un `GameplayProxy` (`ScriptPlayer.Update` → `Controller.Update` → `FiniteStateMachine.Update`). Avec la messagerie : `IFiniteStateMachine<T> : IMessageable`, mais le sample n'inscrit pas la FSM au bus.
    - Doublon avec une autre machine à états du dépôt : aucune autre trouvée. `rg` sur `class *State*|*StateMachine*|*Fsm*` dans `CasaEngine/` ne donne que des états de données (`AnimationState`, `GameplayState` qui est un sac de valeurs, etc.) et aucune machine à transitions.
    - Origine portée : `world-message-bus-migration-notes.md` (`docs/engine/`, lignes 43-45) nomme Buckland comme modèle d'origine du bus (« Le pattern original Buckland repose sur un dispatcher global singleton ») ; ADR-0245 cite `WestWorldWithMessaging`. Pour le reste, le code ne cite aucune source et n'a aucun en-tête de licence (`rg -i "buckland|copyright|license|author|http"` : rien). La logique floue porte des commentaires C++ (`FuzzyRule.cs:10-11` : `//FuzzyRule& operator=(const FuzzyRule&);` ; `FuzzyOperators.cs:11` : `//FzAND operator=(FzAND&);` ; `FuzzyHedges.cs:9`), ce qui établit un portage depuis du C++. Qu'il s'agisse de Buckland (*Programming Game AI by Example*) pour la logique floue, les buts (`Goal`, `GoalComposite`, `ProcessSubgoals`, `ForwardMessage`) et la FSM, c'est une hypothèse tirée des noms, que l'auteur doit confirmer. Ce n'est pas une imitation PSX.
    - Aléatoire : calcul évolutionnaire sur un `Random` injecté (D14) ; réseaux de neurones et Hopfield sur `new Random()` sans graine (D17). Q-learning : aucun tirage (`epsilon` inutilisé).
    - Doublons avec S25 : aucun constaté. S25 consomme le bus (`PathPlanner`) et `AiException`. `Wander.cs:18, 26` (S25) utilise aussi `new Random()` sans graine, à signaler à S25.

## 5. Rattachements (P21)

- `AI/AIException.cs` (`AiException`) : partagé par S25 (`Graphs/`, `Pathfinding/`) et S26. Le garder en S26 se tient, mais c'est un type commun à tout `AI/`.
- `AI/Messaging/` : son seul consommateur moteur est le monde (`World.cs`) et S25 (`PathPlanner`). Rien dans le bus n'est propre à l'IA : il adresse n'importe quelle entité. Il irait aussi bien avec le monde et les entités. À trancher par l'auteur.
- `MessageType` : mélange des valeurs du moteur (`PathReady`, `PathNotAvailable`, pour S25) et des valeurs du sample `RPGDemo` (`AnimationChanged`, `Hit`, `HitSomeone`). Les valeurs du sample iraient mieux dans le sample.

## 6. Limites de lecture

- Lus en partie seulement : les opérateurs de `EvolutionaryComputing/` (mutations, remplacements, mises à l'échelle, `TournamentSelection`), `NeuralNetworkLayer.cs` hors des lignes 150-180, `Hopfield.cs` hors des lignes 120-145, `QPolicy.cs` au-delà de la ligne 81. Ils n'ont pas d'appelant hors de leur dossier.
- `World.cs` : seulement les lignes des appels au bus. Non vérifié quels chemins appellent `ClearEntitiesCore`, donc si `Reset` sert à chaque changement de monde.
- `RPGDemo` : les états `Controllers/*State/*.cs` ne sont lus que par `rg`. `HumanPlayerController`, `EnemyController` et `CpuPlayerController` aussi.
- Absence d'appelant établie par `rg` pour tous les types, et par Serena pour trois symboles seulement. Serena n'a pas résolu `BehaviourTree` (nom générique). CodeGraph n'a pas été utilisé. Les fichiers non `.cs` (assets, JSON) ont été cherchés seulement sur les noms principaux.
- Les tests ne sont lus que comme preuve d'usage, aux lignes citées.
- Aucun build ni test lancé, conformément à la consigne.

## 7. Décompte

- Défauts (D) : 20 (8 bloquants, 2 majeurs, 7 mineurs, 3 questions). Les 8 bloquants (D3, D9, D10, D12, D13, D15, D16, D18) sont tous dans du code sans appelant hors de son dossier.
- Imitations PSX établies (P) : 0
- Hypothèses PSX (H) : 0
- Doublons constatés (X) : 2
- Doublons candidats (C) : 1
- Défaut ajouté le 2026-12-23, partie 8 (D21) : 1 (1 mineur)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.50), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `eddd3b224`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.
- Précision de l'audit, relevée pendant la vérification des documents et contrôlée par le coordinateur : dans D1, la gravité dit « contraire à ADR-0245, E3 et E9 » et les hypothèses disent que le document et l'ADR se contredisent sur qui doit appeler `DispatchDueMessages`. À la lecture de `docs/decisions/0245-backfill-world-message-bus-migration.md:14-19`, le code n'est contraire qu'à E3 (« empties the queue at each world tick ») ; E6 (« counter of the runner ») et E9 (« tickable from a world loop or a deterministic sample loop ») sont compatibles avec l'ancien texte du document, qui laissait l'appel au runner du gameplay. Le fait décrit par D1 ne change pas : aucun code du dépôt n'appelle `DispatchDueMessages`.
- Correction de l'audit, même origine : le tableau d'usage (ligne `Messaging/MessageType`) et la section 5 rangent `HitSomeone` parmi les valeurs que le sample `RPGDemo` utilise. Le sample n'utilise que `AnimationChanged` et `Hit` ; `HitSomeone` n'apparaît que dans `MessageType.cs:20`, et le sample ne le nomme qu'en commentaire sous un autre nom (`IHitSomeone`, `PlayerWalkState.cs:62`, `PlayerIdleState.cs:61`, `Character.cs:326`).
- Précision de l'audit, même origine : le tableau d'usage range `DefaultIdleState<T>` avec le code non appelé. Il n'a pas d'appelant hors de `FiniteStateMachine.cs:20-22`, mais ce constructeur à un argument est celui que le sample `RPGDemo` appelle (`Controller.cs:20`) : l'état est donc actif dans le sample comme état initial, précédent et global de chaque machine.

### D21 — `WorldMessageBus.Reset` et `DispatchDueMessages` acceptent un temps négatif, et chaque envoi suivant lève `AiException`
- Gravité : mineur (`AGENTS.md` §9.10 : l'erreur ne se signale pas à l'endroit fautif mais plus tard, sur un autre appel)
- Fichier : `CasaEngine/Framework/AI/Messaging/WorldMessageBus.cs:17-19, 79, 91-93`
- Symbole : `WorldMessageBus.Reset`, `DispatchDueMessages`, `SendMessage`
- Preuve : `CurrentSimulationTime = currentSimulationTime;` sans contrôle (lignes 19 et 93) ; `Message message = new(senderId, receiverId, type, CurrentSimulationTime, extraInfo);` (ligne 79) ; `Message.ValidateTime` refuse `dispatchTime < 0` et le constructeur lève `AiException("dispatchTime", …)` (`Message.cs:28-31, 113-119`).
- Faits : après `Reset(-1)` ou `DispatchDueMessages(-1)`, tout `SendMessage`, immédiat ou différé, lève `AiException` jusqu'à ce qu'un temps positif ou nul soit posé de nouveau. Le temps fautif est accepté sans erreur à l'appel qui le pose. Aucun appelant du dépôt ne passe aujourd'hui de temps négatif : `World.cs:550` appelle `Reset()` avec 0, et `DispatchDueMessages` n'a aucun appelant (D1).
- Hypothèses : aucune.
