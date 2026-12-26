## Why

`CasaEngine/Framework/AI/` contient deux générations de code. L'ancienne (graphes, recherche de chemin sur graphe, premières conduites, algorithmes de décision et d'apprentissage, routeur global de messages) n'a aucun appelant. Les relectures y ont trouvé dix-sept défauts bloquants ou majeurs : S25 D1 à D9, et S26 D3, D9, D10, D12, D13, D15, D16, D18. Une partie échoue dès le premier appel.

Faits vérifiés sur `56f758009`, par lecture du code et recherche des imports et des noms :

- Rien en dehors de `Framework/AI` n'importe les espaces de noms concernés : ni moteur, ni éditeur, ni démo, ni jeu d'exemple, ni test.
- Aucun fichier de données ne nomme un de ces types.
- Les projets consommateurs connus ont été relus en lecture seule, toutes branches comprises : aucune utilisation.
- Les guides déclarent déjà ce code inutilisable (`docs/engine/ai-decision.md:134-150`, `docs/engine/ai-navigation.md:189-190`).

Un projet inconnu de l'auteur pourrait s'en servir : cela ne peut pas être vérifié.

## What Changes

- **BREAKING** : suppression de 105 fichiers, environ 7 680 lignes, tous dans `CasaEngine/Framework/AI/`. La liste exacte est dans `design.md`.
- Un test par lot vérifie que les types supprimés ne sont plus dans l'assembly du moteur.
- Les guides ne décrivent plus ce code.

**Reste en place, car utilisé** : `StateMachines/`, `Message`, `MessageType` (valeurs inchangées), `IMessageable`, `WorldMessageBus` et `IWorldMessageBus`, `AiException`, la grille de navigation et `GridPathfinder2D`, l'agent et le pilote de navigation, les composants de conduite.

**Reste en place, sans appelant mais sans défaut bloquant** : les 14 classes `*SteeringBehaviorRuntime`, `NavigationDebugDraw3D`, `ScheduledMessageQueue`, `MessageComparer`, et `IndexedPriorityQueue` (hors de `Framework/AI`), qui ne servira plus qu'à des tests.

**Hors périmètre** : nouvel arbre de comportement, nouvelle recherche sur graphe, défauts mineurs du code gardé, défaut du bus de messages (messages différés jamais remis).

## Capabilities

### New Capabilities

- `ai-framework` : ce que le moteur offre pour l'IA, et ce qu'il n'offre plus.

### Modified Capabilities

Aucune.

## Impact

- API publique : **rupture**. Les types publics listés dans `design.md` disparaissent. Aucun utilisateur connu.
- Données : aucune. `MovingObject` est un composant abstrait, donc jamais proposé par l'éditeur ni sérialisé.
- `ElementFactory` trouve un type par son nom simple : la suppression retire aussi un homonyme possible (`Edge` ; `Node` reste porté par un type de l'éditeur).
- Dépendances : aucune.

## Documentation Impact

- Engine : `docs/engine/ai-decision.md`, `docs/engine/ai-navigation.md`, `docs/engine/navigation-engine-features.md`, `docs/engine/world-message-bus-migration-notes.md`.
- Editor : `docs/editor/graph_node_architecture_recommendation.md:33`.
- Architecture : `docs/architecture/ai-navigation.md`, `docs/architecture/overview.md:227-228`.
- Tutorials : aucun, aucun ne cite ce code.
- ADR : un nouveau, qui remplace la clause d'ADR-0023 sur la réparation de `PathPlanner` et clôt la tolérance d'ADR-0245 pour un adaptateur ancien.
- Screenshots : aucune.
- Examples : aucun.
- Documentation validation : `openspec validate --all`, `bash Tools/check-docs.sh --strict`, lignes S25 et S26 de `docs/documentation-coverage.md`. Les audits restent tels quels (lecture seule).
