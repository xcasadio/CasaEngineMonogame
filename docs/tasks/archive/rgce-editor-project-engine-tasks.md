# Plan agent IA — Fondations moteur et éditeur pour le projet éditeur d'un projet consommateur — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/rgce-editor-project-engine-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-09.md).

- **Sujet** : tranche S2 du programme éditeur d'un projet consommateur : corriger dans CasaEngine les manques qui bloquent le chargement et l'édition du contenu du projet consommateur dans l'éditeur (sauvegarde des composants de jeu, types inconnus, documents d'assets, réflexion de `lit-diffuse`, automatisation).
- **Période** : 2026-10-08 (plan, exécution T1 à T9 et archivage).
- **Branche** : `chantier/rgce-editor-project` (CasaEngine, depuis `main` `2435f8ab9` ; MGUI sur sa propre branche du même nom).
- **Fusion** : non précisé dans le plan (selon le rapport de tri : non fusionnée).
- **ADR produites** : [ADR-0118](../../decisions/0118-serialized-properties-of-game-components.md), [ADR-0119](../../decisions/0119-unresolved-components-are-kept.md), [ADR-0120](../../decisions/0120-preview-and-edit-documents-for-assets-without-one.md).
- **Documents** : [component-persistence.md](../../engine/component-persistence.md), [asset-documents.md](../../editor/asset-documents.md), [materials-workflow.md](../../engine/materials-workflow.md).

## Résultat

Les neuf tâches T1 à T9 sont ✅. Livrés : `[SerializedProperty]` et `SerializedProperties` (propriétés de composants de jeu gardées à l'enregistrement, sample `SampleAnnotatedComponent` dans RPGDemo) ; `UnresolvedComponent` et `ElementFactory.LoadComponent<T>` (type inconnu conservé) ; liste « Add Component » recalculée (`BuildAddableComponentTypes`) ; quatre propriétés de réflexion de `lit-diffuse` ; automatisation fiable (`--automation-timeout`, code de sortie, section `Logs:`) ; documents d'aperçu en lecture seule, `.texture` (`--set-texture-sampler`) et `.staticModel` (`--set-static-model-material`) ; catalogue du projet consommateur ouvert (94 entrées sur 94). `CasaEngine.Tests` 4 317 sur 4 317, deux solutions à 0 erreur. Premier vérificateur REFUTED sur la restauration octet pour octet d'un `.texture`, corrigé, contre-vérificateur CONFIRMED.

## Décisions

- D2, P1, E2 : propriétés sérialisées des composants de jeu par attribut ; ADR-0118.
- P2, E3 : composants de type inconnu conservés ; ADR-0119.
- D3, P6 à P8, E5, E6 : niveaux d'ouverture, aperçu générique, documents `.texture` et `.staticModel`, instantané en octets ; ADR-0120.
- P3, P4, P5, E4 : liste « Add Component », propriétés de réflexion de `lit-diffuse`, automatisation fiable, bornes des propriétés ; sans ADR.
- D1, D4, P9, E1, E7, E8 : branche dédiée, exécution enchaînée, ADR et docs, sample, règles d'exécution, plan égaré laissé tel quel ; sans ADR.

## Restes à faire et points ouverts

- Aucune tâche non ✅.
- Avis reportés : après `--set-texture-sampler` les listes du document gardent l'ancienne valeur dans la capture (le fichier est juste) ; `asset-documents.md` oublie `.retargetProfile` ; BMP et TGA affichent « Bits per pixel » ; avertissements de déchargement du contexte de scripts à chaque ouverture de projet (antérieur).
- Non vérifié en conditions réelles : lecture audio, clics des listes et boutons, libération à la fermeture d'onglet, disposition enregistrée avec un onglet de texture (« Panel unavailable »), sélecteur de matériau, sous-maillages. Limites : glTF brut en gris neutre, cadrage fixe de `ModelPreviewViewport`.
- O1 : plan égaré d'un projet consommateur `racinggame-car-profile-parity-plan.md`, laissé tel quel. Hors périmètre : éditeur de tracé de piste, édition de pixels ou d'échantillons, Play d'un jeu complet, entités enfants de « Add Entity » perdues à l'enregistrement, sélecteur d'asset typé, « cataloguer un fichier existant », jeu du projet consommateur.
