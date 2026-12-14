# Plan agent IA — Adoption du contrôle Inspector par toutes les vues — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 922626deb:docs/tasks/inspector-adoption-tasks.md`.

- **Sujet** : afficher les propriétés des 14 vues du dock Inspector dans `MGInspector` (catégories repliables, recherche, colonne de libellés, réinitialisation) et faire de chaque valeur validée depuis l'Inspector d'un document une entrée de l'historique de l'éditeur ; message d'erreur par propriété dans MGUI.
- **Période** : 2026-12-13.
- **Branches** : `chantier/inspector-adoption` (depuis `origin/main` `e53cec11e`), MGUI `feature/inspector-row-errors` (depuis `744e414b`).
- **Fusion** : `main` `a88f16457`, MGUI `develop` `b0101ebd`, poussés le 2026-12-13.
- **ADR produites** : [ADR-0315](../../decisions/0315-every-inspector-view-uses-the-inspector-control-and-the-editor-history.md), MGUI ADR-0045 (`MGUI/Docs/decisions/0045-a-property-row-shows-an-error-message-under-its-value.md`), toutes deux `Accepted`.
- **Documents** : [editor-inspector.md](../../editor/editor-inspector.md).

## Résultat

Toutes les tâches (T0.1 à T0.4, T1.1 à T1.10, T2.1 à T2.4) sont ✅. Les 14 vues (World, Entity, composants, Material, TileMap, AssetPreview, Texture, StaticModel, AnimationClip, Sound, Sprite, Particle, Animation2D, Cutscene, UIScreen) utilisent le contrôle ; les sections Physics, StaticModel et SubMesh sont des lignes du contrôle ; `DocumentInspectorHistory` et `DocumentInspectorSettings` sont les briques communes ; l'éditeur de curseur (`EditorSliderValueEditor`) sert au matériau et à AnimationClip. Revue `verifier` REFUTED (F1 P1, F2 et F3 P2), corrigée, puis CONFIRMED ; suite complète 11971/11973 (deux instabilités connues). Recette de l'auteur : éditeur lancé, « fusionne et pousse » sans défaut signalé.

## Décisions

- D1 : les 14 vues passent au contrôle ; en-têtes et barres Save / Reload au-dessus.
- D2 : annulation unifiée, une entrée par valeur validée, rien pour une valeur inchangée ; le contrôle à distance prend le même chemin.
- D3 : erreur par propriété, MGUI ADR-0045.
- D4 : ce qui n'est pas une propriété reste un élément de l'hôte dans une ligne libre ; chaque élément d'une liste est un groupe.
- D5 : une information non éditable est une propriété en lecture seule.
- D6 : le curseur du matériau devient un éditeur choisi par une clé.
- D7 : réglages de lecture d'AnimationClip avec historique (P1 = (b)).

## Restes à faire et points ouverts

- O1 : les points ouverts du plan précédent ([inspector-control-tasks.md](../inspector-control-tasks.md) : fonctionnalités P2 du contrôle, O8, O10 à O13) restent ouverts.
- O2 à O9 : traités par le plan [inspector-open-points-tasks.md](../inspector-open-points-tasks.md) (ADR-0316) : geste d'historique du curseur (O2), nombres optionnels et message d'un nombre illisible dans Cutscene (O3), enregistrement des réglages d'Inspector par l'éditeur (O4), comportements voulus documentés (O5, O6 en partie), journal des écritures refusées pendant le Play (O6), case « No limit » et liste des bus sans reconstruction de Sound (O7), marque « modifié » d'Animation2d hors des instantanés (O8), liaison de cutscene en propriétés (O9).
- Remarque P4 différée de la revue : l'assertion finale du test F3 (`InspectorPendingEditTests`) accepte aussi une valeur perdue.
