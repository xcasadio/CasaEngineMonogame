# Plan agent IA — Effet d'écran au-dessus de l'interface — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/screen-effect-above-ui-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-09.md).

- **Sujet** : donner à l'effet d'écran plein viewport (fondu, teinte) une couche `AboveUI` dessinée après la composition de l'interface MGUI, sans changer le comportement par défaut (`BelowUI`), pour que l'interface s'assombrisse avec la scène pendant un fondu (besoin d'un projet consommateur).
- **Période** : 2026-09-19 (plan, relectures, approbation, exécution) au 2026-09-20 (validation en jeu, clôture).
- **Branche** : `chantier/effet-ecran-au-dessus-ui` (depuis `main`) ; chantier voisin `chantier/effet-ecran-alpha` ; correctif O6 `chantier/fix-animated-sprite-code-animations` (`ac56aab0`).
- **Fusion** : non précisé dans le plan (O6 « fusionnée ici »).
- **ADR produites** : [ADR-0033](../../decisions/0033-screen-effect-above-ui-layer.md), [ADR-0034](../../decisions/0034-screen-effect-alpha-and-depthless-veil.md).
- **Documents** : [screen-effects.md](../../engine/screen-effects.md).

## Résultat

Les six tâches (T0.1, T1.1, T1.2, T2.1, T2.2, T3.1) sont ✅. Livrés : `ScreenEffectLayer` et `ScreenEffectService.Layer` ; crochet `IPostUIOverlay` enregistré sur `RenderView` et appelé par `DefaultUICompositionService.Compose` après `UIView.Draw()` (les trois pipelines couverts) ; `ScreenEffectComponent` qui se dessine depuis ce crochet avec vidage immédiat, `SpriteRendererComponent.Flush` restaurant les états GPU ; démo `TileMapDemo` avec `ScreenEffectSmokeHudScreen` (touches 1 et 2). Chantier voisin (ADR-0034) : canal alpha sur le service et voile qui ignore la profondeur. Trois builds à 0 erreur, suite à 1642 tests dont un échec préexistant (thème d'éditeur), verifier frais CONFIRMED, smoke validé en jeu par l'auteur.

## Décisions

- D1 à D5, E1 à E3, E2 : couche `BelowUI` par défaut, crochet dans la composition, pas de seconde file ni nouvelle passe, restauration des états GPU, ADR et smoke, voies écartées, `Clear()` sans effet sur `Layer`, trois pipelines couverts ; ADR-0033.
- E4, E5 : forme de l'enregistrement sur `RenderView` (liste préallouée), enregistrement sur la vue active ; sans ADR.
- E12 à E14 : canal alpha additif, voile sans test de profondeur, dérogation de plan écrit, limite résiduelle des phases de l'image ; ADR-0034.
- E6 à E11, E15, E16 : paramètre `stats`, smoke dans `TileMapDemo`, démo ré-ajoutée et écran de smoke, bug O6, règles d'exécution, journal de relecture, clôture de T1.2, dispositions de T3.1 ; sans ADR.

## Restes à faire et points ouverts

- Aucune tâche non ✅.
- Pour l'auteur (décision d'architecture) : quelles phases de l'image un voile plein écran doit couvrir ; `BelowUI` reste dépassée par les composants dessinés en phase 3 (environ 7 000 pixels mesurés).
- Avis au bump du pointeur de sous-module : paramètre optionnel compatible en source mais pas en binaire ; le voile ignore la profondeur inconditionnellement, donc un fondu soustractif assombrit des sprites qu'il épargnait ; trois P4 notés sans action (le troisième non détaillé dans le plan).
- Limites : restauration d'état GPU non figée par un test unitaire (couverte par le smoke) ; un test d'éditeur préexistant en échec (`EditorThemeAsset_Disables_Docking_Accent_Bars`).
- Recette de bout en bout : tranche C4.dll du projet consommateur (dépôt parent, hors dépôt), après bump du pointeur de sous-module.
- Hors périmètre : capture d'image de la PSX pendant un warp, `UIRoot.Draw`, pipelines de vue, `RenderPass2D` et `RenderPassDepthOffset`.
