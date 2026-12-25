Plan écrit sur `56f758009`. À exécuter sur une branche dédiée créée depuis `main`, après approbation de l'auteur.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Règles de chaque suppression : refaire la recherche d'appelants, écrire le test et le voir rouge, supprimer, le voir vert ; builder `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` ; tests ciblés `CasaEngine.Tests.AI.` ; documents cités, leur en-tête et ce fichier dans le même commit.

Après 1.1, les voies 2 et 3 sont parallélisables : aucun fichier commun, sauf `tasks.md`, sur des sections distinctes.

## 1. Décision

- [x] ✅ 1.1 ADR de suppression, avec la liste des espaces de noms, la rupture d'API et la commande pour retrouver le code ; statuts d'ADR-0023 et d'ADR-0245 (« superseded in part ») ; index `docs/decisions/README.md`. Validation : `bash Tools/check-docs.sh --strict`. Commit : `docs(decisions): remove the AI code nobody calls`

## 2. Voie décision et messages

- [x] ✅ 2.1 Supprimer `Algorithms/` (65 fichiers ; S26 D9, D10, D12, D13, D15, D16, D18). Test : `CasaEngine.Tests/AI/RemovedAiDecisionTypesTests.cs`, rouge avant. Docs : `docs/engine/ai-decision.md`. Commit : `refactor(ai): remove the unused decision and learning algorithms`
- [x] ✅ 2.2 Supprimer `MessageManagerHandler`, `IMessageManager` et `MessageHandlerDelegate` (3 fichiers ; S26 D3). Test : même fichier, rouge avant ; tests existants qui passent par `World.MessageBus` verts (`EntityLeavesWorldDetachTests`, `FailedEntryRollbackTests`). Docs : `docs/engine/ai-decision.md`, `docs/engine/world-message-bus-migration-notes.md` (y compris son renvoi à `PathPlanner`). Commit : `refactor(ai): remove the unused global message manager`

## 3. Voie navigation

- [x] ✅ 3.1 Supprimer `Graphs/`, `Pathfinding/` et `NavigationEdge` (24 fichiers ; S25 D3 à D9). Test : `CasaEngine.Tests/AI/RemovedAiNavigationTypesTests.cs`, rouge avant ; tests de la grille de navigation verts. Docs : `docs/engine/ai-navigation.md`, `docs/engine/navigation-engine-features.md`, `docs/architecture/ai-navigation.md`, `docs/editor/graph_node_architecture_recommendation.md`. Commit : `refactor(ai): remove the unused graph search`
- [x] ✅ 3.2 Supprimer `Navigation/SteeringsBehaviors/` et `MovingObject` (13 fichiers ; S25 D1, D2). Test : même fichier que 3.1, rouge avant ; tests des composants de conduite verts. Docs : `docs/engine/ai-navigation.md`, `docs/architecture/ai-navigation.md`. Commit : `refactor(ai): remove the older steering behaviours`

- [x] ✅ 3.3 Supprimer `IPhysicsWorld.WorldRayCast` et `NearBodyWorldRayCast` (interface, `PhysicsWorld`, `BepuPhysicsEngine`, faux de test). Ajoutée après la réponse de l'auteur du 2026-12-25 ; aucun appelant, y compris dans les projets consommateurs (toutes branches). Test : `CasaEngine.Tests/Physics/RemovedRayCastTests.cs`, rouge avant. Docs : ADR-0465, pages physiques. Commit : `refactor(physics): remove the two ray casts that were never implemented`

## 4. Clôture et validation finale unique

- [x] ✅ 4.1 Une fois les voies réunies : lignes S25 et S26 de `docs/architecture/overview.md` et de `docs/documentation-coverage.md` ; build des deux solutions ; lancer une démo de navigation (`CutsceneNavigateToDemo`) ; suite complète par groupes sous le chien de garde (`Tools/test-resources/run-test-groups.sh`, un groupe par dossier de `CasaEngine.Tests`, graphiques en série, aucun autre `testhost` en cours) ; `openspec validate --all` ; `bash Tools/check-docs.sh --strict` ; relecture indépendante. Commit : `docs(ai): record the removal of the unused AI code`

## Points ouverts

- 4.1 est fait : builds des deux solutions, démo `Cutscene NavigateTo demo` lancée et capturée, `openspec validate --all`, contrôle des documents, relecture indépendante, puis la suite complète à l'intégration. 2026-12-25, sur `78b44469c` (`integration/audit-leftovers` ; `origin/main` `56f758009` inclus). Les deux solutions compilent. Suite complète par `Tools/test-resources/run-test-groups.sh`, 39 groupes : 19649 réussis, 0 échec, 0 ignoré ; le groupe `Diagnostics` n'a aucun test. Aucun arrêt par le chien de garde (pics : 18 objets USER, 17 GDI). Référence 19537 (`2e6d58e79`), écart +112 : +51 venus d'`origin/main` (action `SetVisible`, dont 2 cas pilotés par le catalogue des actions) ; +61 de `fix-audit-leftovers` et `remove-unused-ai-code` (68 cas ajoutés, dont 7 sur les types et rayons retirés, moins 7 cas de l'ancien code de sortie remplacés). Le retrait de l'IA n'a supprimé aucun test.

Réponses de l'auteur (2026-12-25), qui ferment Q1 à Q3 : tout supprimer, d'un coup, sans `[Obsolete]` ; garder les 14 conduites récentes (`*SteeringBehaviorRuntime`) et les trois petites classes nommées (`NavigationDebugDraw3D`, `ScheduledMessageQueue`, `MessageComparer`). L'ADR est le 0465 (0464 est laissé à `fix-audit-leftovers`).

- Q1 : tout supprimer, ou garder et réparer une partie (arbre de comportement, logique floue, buts, A* sur graphe) ? Conseil : tout supprimer ; git garde le code, et aucune partie n'a d'utilisateur connu.
- Q2 : supprimer d'un coup, ou marquer `[Obsolete]` d'abord ? Conseil : d'un coup.
- Q3 : garder les 14 `*SteeringBehaviorRuntime`, `NavigationDebugDraw3D`, `ScheduledMessageQueue` et `MessageComparer`, sans appelant hors tests ? Conseil : oui, ils n'ont pas de défaut bloquant et les conduites vont avec des composants utilisables.
- Numéro de l'ADR : à prendre au moment du commit. Le prochain libre sur `origin/main` est 0464, mais une branche d'union non fusionnée utilise déjà 0464 à 0483, et le changement `fix-audit-leftovers` en demande un aussi.
- Ordre des deux changements : libre, aucun fichier de code commun. Ne pas lancer leurs suites complètes en même temps.
