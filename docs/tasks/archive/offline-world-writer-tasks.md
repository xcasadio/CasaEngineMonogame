# Plan agent IA — Écrire un monde depuis des entités non initialisées — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/offline-world-writer-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-08.md).

- **Sujet** : donner à `CasaEngine.EditorServices` une voie publique pour écrire un fichier `.world` depuis un monde et une liste d'entités construites en code, sans les initialiser ni les ajouter au monde.
- **Période** : 2026-11-18 (plan, T0 à T2) ; ADR acceptée et `main` avancé le 2026-11-19.
- **Branche** : `chantier/offline-world-writer` (depuis `main` `da32906e2`).
- **Fusion** : T1 `de9770f10` ; `main` avancé et poussé le 2026-11-19 avec l'intégration d'`origin/main` (`f82f213fc`).
- **ADR produites** : [ADR-0144](../../decisions/0144-a-world-file-can-be-written-from-entities-that-are-not-initialized.md).
- **Documents** : [asset-documents.md](../../editor/asset-documents.md) (section « Writing a world from code »).

## Résultat

Surcharge publique `EditorWorldWriter.SaveWorld(World world, IReadOnlyList<Entity> entities)` : elle écrit `world.FileName` avec les clés de niveau monde de `SaveWorld(World)` et une référence en ligne par entité, sans effet de bord. Les deux surcharges partagent `EditorEntityJsonSerializer.SaveWorld(world, entityReferences, node)`. Six tests (`EditorWorldWriterTests`), build à 0 erreur, 6475 tests sans échec. Vérification indépendante CONFIRMED : le texte écrit par la voie existante est identique pour les 14 `.world` des projets du dépôt.

## Décisions

- D1 : une petite API publique dans le moteur, avec tests et ADR, plutôt qu'une réflexion sur un champ privé : ADR-0144.
- P1 à P4 : forme de la surcharge, garde-fous (`ArgumentNullException`, `InvalidOperationException`), aucun effet de bord, une seule écriture du format : ADR-0144.
- E1 à E4 : règles d'exécution, collection de tests non parallèle pour `ProjectPath`, repli sur les ids du test d'équivalence, comparaison par texte : sans ADR (conduite de chantier).
- E5 : `GetEntityReferences` passe de `private` à `public` (interne à l'assembly) : sans ADR.
- E6 : limites reportées par la vérification (dossier inexistant, état avant initialisation) : ADR-0144.

## Restes à faire et points ouverts

- Aucune tâche non ✅ ; O1 répondu le 2026-11-19.
- Hors périmètre : écrire un `.entity` depuis du code ; fixer les ids des entités et composants ; toute voie d'exécution (ajouter une entité à un monde vivant sans l'initialiser) ; push et avance de `main`.
- Limites : seules les entités en ligne sont écrites ; un composant sans constructeur à id reçoit un id aléatoire ; le test 4 ne contrôle après `World.Load` que le nom et `FilterTaps`.
