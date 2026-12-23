# Plan agent IA — Intégrer `origin/main` dans la ligne locale du moteur (seconde fois) et pousser — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/origin-main-integration-2-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-08.md).

- **Sujet** : fusionner `origin/main` (`760734aea`, 197 commits d'ailleurs) dans la ligne locale du moteur, renuméroter deux ADR locales, refuser les dossiers de création écrits avec des segments à point, revérifier moteur, éditeur et jeu, puis pousser `main` du moteur et `remaster` du jeu.
- **Période** : 2026-11-19 (plan, approbation, exécution, push et clôture le même jour).
- **Branche** : moteur `chantier/integrate-origin-main-2` (depuis `chantier/entity-asset-remote` `ce3604758`) ; jeu : une branche du projet consommateur.
- **Fusion** : `main` du moteur avancé `be750e7db` → `f82f213fc` et `remaster` du jeu `6fe9ee8` → `0ee00f1`, poussés le 2026-11-19 (contrôle par `git ls-remote`) ; têtes vérifiées : moteur `4d3f4298f`, jeu `a0462dcd5`.
- **ADR produites** : aucune propre au plan ; renumérotation des [ADR-0144](../../decisions/0144-a-world-file-can-be-written-from-entities-that-are-not-initialized.md) et [ADR-0145](../../decisions/0145-editor-remote-control-edits-entity-assets.md) (ex-0128 et 0129), acceptées le 2026-11-19.
- **Documents** : [editor-remote-control.md](../../editor/editor-remote-control.md) (règle de `*.create` et résidus).

## Résultat

T0.1 à T4.2 faits. ADR locales 0128 et 0129 devenues 0144 et 0145 ; MGUI avancé à `2f9773d0` ; fusion sans aucune réparation (un seul conflit, l'index des ADR), 8182 puis 8241 tests verts ; l'hôte du pilotage (`GameEditor.Remote.cs`) enregistre un asset d'entité par `TrySaveEntityDocument` et lit `IsEntityDocumentModified` ; `EditorRemoteAssetCreation.Prepare` refuse un segment vide ou finissant par un point ou une espace (une vraie sortie du projet prouvée par essai, avant correction). Éditeur lancé : parcours, refus, contrat des 54 commandes et smokes S1 à S8 inchangés ; jeu : 76 images de parité identiques, M9 31 sur 31 ; vérification indépendante CONFIRMED.

## Décisions

- D1, D2, D4, D5 : plan d'intégration, `main` et `remaster` laissés en local, push en avance rapide, archivage de `entity-asset-remote` : sans ADR (conduite de chantier).
- D3, P7, S4-1, S4-9 : refus des dossiers de création écrits avec `..`, étendu aux segments vides ou finissant par un point ou une espace : sans ADR (architecture/API, documenté dans `editor-remote-control.md`).
- P6, S4-2, E3 : l'hôte du pilotage enregistre un asset d'entité par la méthode de l'éditeur, échec = `failed` et panneau modifié : sans ADR (architecture/API).
- P1 à P5, P8 à P12, S4-3 à S4-8, E1, E2, E4 à E6 : branches, numéros publiés gagnants, avance de MGUI, réparations par `security-executor`, contrôles (tests, smokes, parité, push, copies), clôture : sans ADR (conduite de chantier).

## Restes à faire et points ouverts

- Aucune tâche non ✅ après la note de clôture du 2026-11-19 ; ADR-0144 et 0145 acceptées, plan archivé.
- O4 (contrôle des liens pour les références d'assets et les chemins d'automatisation) : repris par [remote-path-segments-tasks.md](remote-path-segments-tasks.md), terminé le 2026-11-19.
- Résidus de P7 non corrigés : nom 8.3 ou autre casse, références et noms de catalogue non normalisés.
- A3 (DEFER) : vingt captures sous `%LOCALAPPDATA%/CasaEngine/<projet consommateur>/Screenshots/`, non supprimées.
- Non rejoués par le vérificateur : smokes d'automatisation, cinq des six genres de la parité.
- Hors périmètre : modifier le comportement d'`origin/main`, les branches matériau, particule et son de l'hôte, l'ADR-0143 ; pousser MGUI ou NvgSharp ; accepter les ADR `Proposed` 0041 et 0042 du jeu ; O5 du plan précédent ; écarts de rendu du jeu connus.
- Un test d'audio d'`origin/main` (`OpenAlCallbackDeviceLossTests`) échoué une fois sur une mesure de temps, puis passé.
