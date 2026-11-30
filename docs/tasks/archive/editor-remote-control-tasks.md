# Plan agent IA — Pilotage de l'éditeur par une CLI et un serveur MCP — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/editor-remote-control-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-04.md).

- **Sujet** : un agent IA ou un script pilote l'éditeur ouvert (lire, créer, modifier, sauvegarder, capturer, Play) par une CLI `casa-editor` et un serveur MCP sur une couche de commandes typées tenue par l'éditeur.
- **Période** : demandé, approuvé et terminé le 2026-11-14.
- **Branche** : `chantier/editor-remote-control`, worktree `D:\development\repo\CasaEngineMonogame-prefs`.
- **Fusion** : non précisé dans le plan (le rapport de tri note une fusion en avance rapide `8e668edc` le 2026-11-14, non poussée).
- **ADR produites** : [ADR-0092](../../decisions/0092-editor-remote-control-for-tools-and-ai-agents.md).
- **Documents** : [editor-remote-control.md](../../editor/editor-remote-control.md).

## Résultat

Toutes les tâches T0.1 à T5.2 sont ✅. Projets `Tools/CasaEngine.Editor.Remote.Protocol`, `CasaEngine.Editor.Cli` (`casa-editor`) et `CasaEngine.Editor.Mcp` (`casa-editor-mcp`, `ModelContextProtocol` 2.4.0) ; côté éditeur `CasaEngine.Editor/Remote/` (registre, dispatcher, serveur sur tube nommé), `EditorWorldOperations` partagé avec les panneaux, 24 outils MCP. Smoke de bout en bout réussi, deux défauts trouvés et corrigés (récursion du panneau des entités au Play, découverte sans projet). `CasaEngine.Tests` 5356/5356, vérification n°1 REFUTED (F1 corrigé), n°2 CONFIRMED, recette de l'auteur acceptée.

## Décisions

- D1 à D4, P1 à P5, P7, P8, P11, R1 : CLI et MCP séparés, périmètre de la première tranche, historique, SDK officiel, tube local durci, désactivé par défaut, protocole, emplacement, règles des commandes, outils MCP, fichiers écrits, données sortantes (ADR-0092).
- P6, P10, E2 à E8, E11, E12 : service partagé `EditorWorldOperations`, limites anti-blocage, API par tâche, défauts corrigés, dispositions de la vérification (sans ADR). E9 : ADR-0092 pour l'outil par commande, noms et plafonds sans ADR.
- P9, E1, E10, R2 : documentation et déclaration MCP, règles d'exécution, risque des panneaux (conduite de chantier, sans ADR).

## Restes à faire et points ouverts

- Avis A5 : propriétés masquées par les inspecteurs spécialisés visibles si elles passent le filtre générique.
- Avis reportés (vérification n°2) : MCP qui croit l'éditeur absent quand un autre client garde le tube plus de 10 s ; client tué qui occupe le tube jusqu'à 5 min ; titre « [Remote Control] » qui reste si la boucle meurt ; petite fenêtre d'un appel expiré ; `EditorConnection.DisposeAsync` sans verrou (plusieurs repris par `editor-remote-control-2-tasks.md`).
- Test instable vu une fois : `StaticModelMaterialOverrideResolverTests.ResolveForMesh_UsesOverrideMaterialAssetAndInstanceOverrides`, non reproduit.
- Échec réel de `SaveCurrentProject` testé via un hôte factice ; refus en administrateur non testable sans élévation.
- Hors périmètre : migration des options d'automatisation vers le registre, reparentage, édition d'assets autres que le monde, gestion des panneaux, accès distant et plusieurs clients, mode sans fenêtre.
- Non poussé (rapport de tri).
