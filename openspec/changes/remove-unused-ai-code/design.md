## Context

Les faits sont dans `proposal.md`. Deux ADR parlent de ce code : ADR-0023 laisse `PathPlanner<T>` « à réparer dans une tâche séparée », ADR-0245 permet de garder un routeur ancien « temporairement ».

## Goals / Non-Goals

**Goals:** retirer le code sans appelant qui porte des défauts bloquants ou majeurs ; garder un dépôt buildable à chaque commit.

**Non-Goals:** remplacer ce code, retoucher le code gardé, réécrire les audits.

## Decisions

### Supprimer plutôt que réparer

Réparer demanderait dix-sept corrections et leurs tests pour du code que personne n'appelle. L'historique git garde tout. La décision est écrite dans un ADR.

### Supprimer d'un coup plutôt que passer par `[Obsolete]`

Une étape `[Obsolete]` protège un utilisateur existant ; aucun n'est connu, et plusieurs de ces types échouent au premier appel.

### Fichiers supprimés (105, sous `CasaEngine/Framework/AI/`)

- `Algorithms/BehaviourTree/` (3) : `BehaviourTree`, `BehaviourTreeNode`, `IBehaviourTreeCapable`.
- `Algorithms/EvolutionaryComputing/` (7) : `Chromosome`, `ChromosomeComparer`, `EvolutionObjective`, `EvolutionaryAlgorithm`, `IEvolutionaryProblem`, `NewStepEventHandler`, `Population`.
- `Algorithms/EvolutionaryComputing/Crossover/` (7) : `ArithmethicCrossover`, `CrossoverAlgorithm`, `CrossoverMethod`, `DiscreteCrossover`, `LinealCrossover`, `MultiPointCrossover`, `PartiallyMappedCrossover`.
- `Algorithms/EvolutionaryComputing/Mutation/` (9) : `AleatoryMutation`, `BinaryInversionMutation`, `DisplacementMutation`, `ExchangeMutation`, `InsertionMutation`, `MutationAlgorithm`, `MutationMethod`, `PermutationInversionMutation`, `ScrambleMutation`.
- `Algorithms/EvolutionaryComputing/Replacement/` (5) : `ChildrenReplacement`, `CompetenceReplacement`, `ElitismReplacement`, `ReplacementAlgorithm`, `ReplacementMethod`.
- `Algorithms/EvolutionaryComputing/Scaling/` (5) : `FitnessScaling`, `RankScaling`, `ScalingAlgorithm`, `ScalingMapping`, `ScalingMethod`.
- `Algorithms/EvolutionaryComputing/Selection/` (5) : `RouletteWheelSelection`, `SUSSelection`, `SelectionAlgorithm`, `SelectionMethod`, `TournamentSelection`.
- `Algorithms/FuzzyLogic/` (12) : `FuzzyHedges`, `FuzzyModule`, `FuzzyOperators`, `FuzzyRule`, `FuzzySet`, `FuzzySet_LeftShoulder`, `FuzzySet_RightShoulder`, `FuzzySet_Singleton`, `FuzzySet_Triangle`, `FuzzyTerm`, `FuzzyVariable`, `FzSet`.
- `Algorithms/Goals/` (3) : `Goal`, `GoalComposite`, `GoalProcessingState`.
- `Algorithms/NeuralNets/FeedForward/` (3) : `NeuralNetwork`, `NeuralNetworkLayer`, `NeuralNetworkTraining`.
- `Algorithms/NeuralNets/HopField/` (1) : `Hopfield`.
- `Algorithms/Probability/` (1) : `Bayesian`.
- `Algorithms/ReinforcementLearning/QLearning/` (4) : `IQAgent`, `QLearner`, `QLearning`, `QPolicy`.
- `Graphs/` (11) : `AnnotatedEdge`, `Edge`, `EdgeInformation`, `Graph`, `GraphBuilder`, `HeuristicMethod`, `Heuristics`, `NavigationNode`, `Node`, `SpacePartitionNode`, `WeightedEdge`.
- `Messaging/` (3) : `IMessageManager`, `MessageHandlerDelegate`, `MessageManagerHandler`.
- `Navigation/` (2) : `MovingObject`, `NavigationEdge`.
- `Navigation/SteeringsBehaviors/` (12) : `Arrive`, `Evade`, `Flee`, `Interpose`, `Pursuit`, `Seek`, `SteeringBehavior`, `SteeringBehaviors`, `SumAlgorithms`, `SumMethod`, `WallAvoidance`, `Wander`.
- `Pathfinding/` (12) : `AStarSearch`, `DepthFirstSearch`, `DijkstraSearch`, `GraphSearchAlgorithm`, `IGraphSearchAlgorithm`, `PathManager`, `PathPlanner`, `PathSmoothAlgorithms`, `PathSmoother`, `SearchState`, `Visibility`, `WidthFirstSearch`.

Types dont le nom diffère du fichier : `DefuzzifyMethod`, `FuzzySetLeftShoulder`, `FuzzySetRightShoulder`, `FuzzySetSingleton`, `FuzzySetTriangle`, `FzAnd`, `FzFairly`, `FzOr`, `FzVery`, `IFuzzyTerm`, `Pattern`, `Steeringbehaviors`, `SusSelection`, `UpdateDelegate`.

### Ordre

`Pathfinding` utilise `Graphs`, `NavigationEdge` et `MovingObject` ; `SteeringsBehaviors` utilise `MovingObject`. On supprime donc les graphes et la recherche avec `NavigationEdge`, puis les anciennes conduites avec `MovingObject`. Les algorithmes et le routeur de messages ne dépendent pas de ce lot.

### Test rouge avant

Un test par lot cherche dans l'assembly du moteur les espaces de noms et les noms complets retirés. Il échoue tant que les fichiers existent. Il compare des noms complets, car des noms simples comme `Node` existent ailleurs.

### Si l'auteur garde une partie

La partie gardée sort de la liste et reçoit une tâche de réparation, avec un test rouge avant :

| Défaut | Code | Réparation |
|---|---|---|
| S25 D1 | `SteeringBehaviors` | affecter le champ : `this.owner = owner` |
| S25 D2 | `Pursuit` | relayer vers `base` et vers `Seek` |
| S25 D3 | `PathPlanner` | donner le nœud de destination à la recherche |
| S25 D4 | `PathPlanner` | rendre l'index du nœud ; lire `GetNode(nodes[i])` |
| S25 D5 | lissage de chemin | `RemoveRange(i + 1, j - i)` |
| S25 D6 | `PathManager` | mesurer avec `Stopwatch` |
| S25 D7 | `Graph` | contrôler les bornes, renuméroter, fixer le sens de `digraph` |
| S25 D8 | recherche en largeur | marquer le nœud à l'entrée dans la file |
| S25 D9 | `Heuristics` | utiliser `.Length()` |
| S26 D3 | `MessageManagerHandler` | `TryGetValue` à la première inscription |
| S26 D9 | `BehaviourTree` | `_currentNode?.Exit` |
| S26 D10 | `BehaviourTree` | sortir après la racine et continuer la boucle |
| S26 D12 | algorithmes évolutionnaires | nouvelle liste au lieu de la liste partagée |
| S26 D13 | algorithmes évolutionnaires | créer la liste avant la boucle |
| S26 D15 | `NeuralNetwork` | créer les trois couches |
| S26 D16 | `NeuralNetworkTraining` | boucler sur les sorties, diviser par `_numberOfData` |
| S26 D18 | `QLearning` | corriger la formule et ajouter une transition à `IQAgent` |

### Parallélisme

Deux voies sans fichier de code, de test ni de document commun : la voie 2 (algorithmes, messages) et la voie 3 (graphes, conduites). Seul `tasks.md` est écrit par les deux, sur des sections distinctes. Les lignes S25 et S26 de `docs/documentation-coverage.md` et de `docs/architecture/overview.md` se suivent : elles sont mises à jour ensemble en 4.1, pour éviter un conflit.

## Risks / Trade-offs

- Un projet inconnu utilise un type supprimé → erreur de compilation nette ; l'ADR donne la commande git pour retrouver le code.
- Un usage caché par réflexion → aucun trouvé dans les données ; les deux solutions et la suite complète le confirment à la fin.
- Une branche non fusionnée touche ces fichiers → aucun appelant trouvé sur la branche d'union ; conflits « modifié / supprimé » possibles.

## Migration Plan

Aucune donnée à migrer. Chaque suppression est un commit, annulable par `git revert`.

## Open Questions

Dans « Points ouverts » de `tasks.md`.
