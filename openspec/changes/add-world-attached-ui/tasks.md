# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked. Branche `chantier/world-attached-ui`. Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`. Aucune tâche ne commence avant le lancement par l'auteur.

## 1. Calcul

- [ ] ⏳ 1.1 Écrire le calcul de placement, sans MGUI ni carte graphique : projection, plans proche et lointain, bornes, pivot, décalage, échelle de la fenêtre, arrondi. Validation : tests au centre et aux bords, derrière la caméra, `none`, `clamp` et `hide` avec marges, échelles 1 et 3, caméra perspective et orthographique ; zéro allocation. Build runtime et tests verts.
- [ ] ⏳ 1.2 Écrire `UIWorldAnchor` et sa lecture à la pose présentée : point fixe, entité, os, cible perdue. Partager avec le suivi de caméra ce qui peut l'être sans changer son comportement. Validation : tests dans et hors d'une portée de rendu, entité retirée, os absent, squelette changé. Build runtime et tests verts.

## 2. Runtime

- [ ] ⏳ 2.1 Lire et écrire `world_attachments` (`UIScreenAsset`, `EditorAssetJsonSerializer`), et le vérifier au chargement de `XamlUIScreenBase`. Validation : aller-retour, une erreur par règle de la spec, un `.uiscreen` sans le champ réécrit à l'identique. Les deux builds et tests verts.
- [ ] ⏳ 2.2 Ajouter `AttachToWorld`, `UIWorldAttachment` et `IUIViewRuntime.Draw(in RenderFrame)`, et placer les attaches dans `UIRoot` avant le dessin. Écrire ADR-0399 (`Proposed`), son index, et `docs/engine/ui-screens.md`. Validation : tests du placement avec la caméra interpolée, d'un écran gelé, de deux vues, de l'interface sans caméra (un seul avertissement), de la fermeture de l'écran ; zéro allocation avec 32 attaches ; `DefaultUICompositionServiceTests` étendu. Les deux builds, tests et `check-docs` verts.

## 3. Éditeur

- [ ] ⏳ 3.1 Placer les éléments attachés à leur point d'essai dans l'aperçu. Mettre à jour la doc de l'éditeur. Validation : tests de l'aperçu à deux résolutions, avec `fill_view` et sans. Build éditeur et tests verts ; 🧪 jusqu'à la recette de l'auteur.
- [ ] ⏳ 3.2 Ajouter la section « World attachment » de l'inspecteur, avec annulation, et l'enregistrement du `.uiscreen` (design, décision 10). Dépend de la question ouverte 1. Validation : tests d'annulation, d'enregistrement, de refus sur une enveloppe en erreur, et d'un `.uiscreen` non réécrit quand rien n'a changé. Build éditeur et tests verts ; 🧪 jusqu'à la recette de l'auteur.

## 4. Démo et documentation

- [ ] ⏳ 4.1 Ajouter la démo « World-attached UI » : deux vues, un point fixe, une entité qui bouge et disparaît, un os, une caméra mobile, un texte qui monte par une animation d'interface. Compléter `docs/engine/data-driven-screens.md`, `docs/tutorials/ui-screen.md` et `docs/documentation-coverage.md`. Validation : démo lancée, captures par le jeu lui-même, `check-docs` vert ; 🧪 jusqu'à la recette de l'auteur.

## 5. Intégration

- [ ] ⏳ 5.1 Les deux builds complets, toute la suite de tests, `openspec validate --all`, puis la vérification indépendante. Validation : sorties et verdict notés ici.

## Workflow follow-up

- Recette de l'auteur : démo, aperçu et inspecteur.
- ADR-0399 de `Proposed` à `Accepted`, puis `openspec archive add-world-attached-ui`, après la fusion.
