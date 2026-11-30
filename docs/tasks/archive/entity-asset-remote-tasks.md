# Plan agent IA — Le pilotage à distance de l'éditeur édite les assets `.entity` — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/entity-asset-remote-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-05.md).

- **Sujet** : étendre les commandes du pilotage à distance (CLI `casa-editor`, serveur MCP) à l'édition d'un asset `.entity` par le panneau existant de l'éditeur (ouvrir, lire, modifier, ajouter et retirer un composant, annuler, rétablir, enregistrer, créer).
- **Période** : 2026-11-19 (plan demandé, approuvé, exécuté et archivé le même jour)
- **Branche** : `chantier/entity-asset-remote` (depuis `main` `1ed32d862`) ; côté jeu RacingGame, `chantier/rgce-worlds-as-assets`
- **Fusion** : `main` du moteur avancé en local de `1ed32d862` à `be750e7db`, push bloqué (O7) ; `origin/main` intégré ensuite par [origin-main-integration-2-tasks.md](origin-main-integration-2-tasks.md), dont le push est la dernière étape
- **ADR produites** : [ADR-0145](../../decisions/0145-editor-remote-control-edits-entity-assets.md) (étend [ADR-0093](../../decisions/0093-editor-remote-control-covers-assets-panels-and-automation.md))
- **Documents** : [editor-remote-control.md](../../editor/editor-remote-control.md)

## Résultat

T0.1 à T4.1 toutes ✅. Nouvelle famille `entity_asset.*` (`create`, `get`, `set_property`, `add_component`, `remove_component`, `save`) dans `CasaEngine.Editor/Remote/EditorRemoteEntityAssetCommands.cs`, règle « le panneau tient le fichier résolu » dans `EditorRemoteEntityAssets.IsLoadedFile`, `asset.open`, `panel.list`, `panel.close` et `history.*` étendus au `.entity`. `CasaEngine.Tests` 6620/6620, smokes d'automatisation identiques à la référence, parcours dans l'éditeur lancé 132/132, vérification indépendante CONFIRMED. Tranche du jeu : `PlayerCar.entity` enregistré par l'éditeur diffère de celui de l'outil par huit valeurs, écart admis par l'auteur.

## Décisions

- D1 à D2, P1 à P5, P7, P13 à P15, S3-1, S3-2, S3-4, S3-6 à S3-9, E1 : périmètre complet, famille `entity_asset.*`, une entité par asset, édition par le panneau, refus en Play, contrat des commandes existantes ; ADR-0145.
- P6 : création d'un asset vide, ordre réservation, écriture, catalogue, nettoyage sur toute exception ; ADR-0145 (la fonction `EditorRemoteEntityAssets.Create` à délégués : sans ADR).
- D6, P8, E2, E4, E5 : refus de `..` dans le dossier de création, membres ajoutés à `IEditorRemoteHost`, garde du genre de contexte, comportement du panneau, chemin non normalisé ; sans ADR (architecture/format/API/backend).
- D3 à D5, D7, D8, P9 à P12, S3-3, S3-5, S3-10, E3, E6 : branche, mode `AUTO`, copies, tranche du jeu, écart `PlayerCar.entity` admis, avis du vérificateur ; sans ADR (conduite de chantier).

## Restes à faire et points ouverts

- O5 : le panneau enregistre l'état après initialisation dans le monde d'aperçu ; rien décidé, à l'auteur.
- O7 : push bloqué, confié au plan `origin-main-integration-2-tasks.md` (sa T4.2) ; parité du jeu (banc) à rejouer après intégration.
- R3 : édition manuelle sans entrée d'historique, panneau « non modifié » fermable par `panel.close`, non traité.
- Manques non corrigés : `OnEditorAssetSaved` sans branche `.entity` (mondes ouverts non rafraîchis), `EditorEntityWriter.SaveEntity` sans appelant, `component.add` ne nomme pas le composant.
- Hors périmètre : entités enfants, renommage et suppression d'asset, script et politiques de l'entité, autres types d'assets, docking, résidus ADR-0093 ; résidu S3-1 : même schéma d'id de panneau pour matériau, particule, son.
- Non couvert par la vérification : panneau sans onglet, valeur numérique hors bornes dans l'éditeur lancé, liens physiques et course, jeu lancé avec un `PlayerCar.entity` enregistré par l'éditeur.
- Test signalé : `EditorRemoteServerTests.NetworkRedirectorClient_IsDroppedWithoutAnAnswer("127.0.0.1")` échoué une fois sur cinq en lancement filtré.
