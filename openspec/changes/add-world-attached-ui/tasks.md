# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked. Branche `chantier/world-attached-ui`. Base d'exécution : le `main` local du moteur après la fusion de `chantier/cutscene-seconds`. Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests : tests ciblés par tâche, `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~CasaEngine.Tests.<Dossier>."` ou le filtre d'une classe ; la suite entière seulement en 5.1 (`AGENTS.md` §6, ADR-0390). Lancement accordé par l'auteur le 2026-12-23, dès que le plan corrigé est approuvé ; aucune tâche ne commence avant la fusion de cette base.

## 1. Calcul

- [x] ✅ 1.1 Relire les lignes citées par `design.md` sur la base d'exécution, puis écrire le calcul de placement, une fonction pure sans MGUI ni carte graphique (design, décisions 4, 5, 6 et 10) : projection, plans proche et lointain, bornes, pivot, décalage, échelle et origine de la fenêtre, arrondi du coin haut gauche. Validation : tests au centre et aux bords, derrière la caméra, `none`, `clamp` et `hide` avec marges, marges plus grandes que la fenêtre, pivot 0,5 avec une largeur impaire, échelles 1 et 3, caméra perspective et orthographique ; zéro allocation. Build runtime et tests ciblés verts.
  - Résultat (2026-12-23) : base `eac874e4a`, fusion du `main` local `b59012862`. Il ne diffère de `e9bd90a43` que par deux documents : les lignes citées tiennent. Calcul dans `CasaEngine/Framework/UI/WorldAttachments/UIWorldAttachmentPlacement.cs`, 25 tests.
- [x] ✅ 1.2 Écrire `UIWorldAnchor`, sa lecture à la pose présentée et le compteur de sorties de `Entity` (design, décisions 2 et 7) : point fixe, entité, os, cible perdue. Partager avec le suivi de caméra ce qui peut l'être sans changer son comportement. Validation : tests dans et hors d'une portée de rendu, entité retirée, entité enfant, entité en attente d'entrée, entité sortie puis rentrée entre deux dessins, entité reconstruite sans sortir, pose d'os pas encore disponible, squelette chargé après l'attache, os absent dans les deux cas, squelette changé. Build runtime et tests ciblés verts.
  - Résultat (2026-12-23) : `UIWorldAnchor`, `UIWorldAnchorReader`, `Entity.WorldExitCount`. Le suivi de caméra partage `SkinnedMeshComponent.TryGetDrawnJointPosition`. 16 tests, et 207 tests voisins verts (suivi de caméra, activité des composants, pose dessinée).

## 2. Runtime

- [x] ✅ 2.1 Lire et écrire `world_attachments` (`UIScreenAsset`, `EditorAssetJsonSerializer`), et le vérifier au chargement de `XamlUIScreenBase` (design, décisions 5 et 9). Validation : aller-retour, une erreur par règle de la spec, animations comprises, un écran C# avec une erreur d'un autre champ qui se charge comme avant, lecteurs vidéo libérés après un refus, `preview_point` mal formé sans effet sur le jeu, un `.uiscreen` sans le champ réécrit à l'identique. Les deux builds et tests ciblés verts.
  - Résultat (2026-12-23) : lecture, écriture et contrôles au chargement, 40 tests dans `UIScreenWorldAttachmentTests`. Ajout accepté par le coordinateur : une attache placée dans une autre est refusée (exigence « Attaches imbriquées »). La fenêtre n'est pas dans ses propres noms : son nom est refusé avec sa raison. 535 tests ciblés et voisins et les deux builds verts, communs à 2.1, 2.2 et 2.3.
- [x] ✅ 2.2 Ajouter `IUIViewRuntime.Draw(in RenderFrame)` et l'appel de `ComposeScreen`, sans changement visible. Validation : `DefaultUICompositionServiceTests` étendu (frame de la vue reçu, ordre d'ADR-0391 inchangé, implémentation sans la surcharge). Les deux builds et tests ciblés verts.
  - Résultat (2026-12-23) : `IUIViewRuntime.Draw(in RenderFrame)` appelle `Draw()` par défaut ; `ComposeScreen` donne le frame de la vue. 5 tests dans `DefaultUICompositionServiceTests`.
- [x] ✅ 2.3 Ajouter `AttachToWorld`, `UIWorldAttachment`, la fin des attaches par `ScreenStack` et le placement dans `UIRoot` avant le dessin (design, décisions 1, 2, 3, 5 et 8). Écrire ADR-0399 (`Proposed`), son index, et `docs/engine/ui-screens.md`. Validation : tests du placement avec la caméra interpolée, d'un écran gelé, de deux vues, de l'interface sans caméra (un seul avertissement), de l'écran retiré puis remis, sans attache ni référence restante, y compris quand `Hide` est redéfini sans appeler la base, de la poignée périmée ; zéro allocation et aucune mise en page avec 32 attaches. Les deux builds, tests ciblés et `check-docs` verts.
  - Résultat (2026-12-23) : `AttachToWorld`, `UIWorldAttachment`, fin des attaches par `ScreenStack`, placement avant le dessin. 22 tests dans `UIScreenAttachToWorldTests`. ADR-0399 `Proposed`, `check-docs` vert.

## 3. Éditeur

- [ ] ⏳ 3.1 Placer les éléments attachés à leur point d'essai dans l'aperçu (design, décision 10). Mettre à jour la doc de l'éditeur. Validation : tests de l'aperçu à deux résolutions, avec `fill_view` et sans ; cadre de sélection et clic sur l'élément placé et sur son enfant ; zoom 50 % et 200 % ; facteur de conception 3 ; glissement sans effet ; point d'essai mal formé signalé. Build éditeur et tests ciblés verts ; 🧪 jusqu'à la recette de l'auteur.
- [ ] ⏳ 3.2 Enregistrer `world_attachments` dans `TrySaveDocument` (design, décision 10). Validation : seule la clé change, clés inconnues gardées, conflit refusé puis accepté, enveloppe en erreur refusée sans écriture, échec du second fichier puis nouvelle tentative, aucun rechargement après l'écriture, `.uiscreen` non réécrit sans changement. Corriger `docs/editor/ui-screens-editor.md`, `docs/editor/ui-screen-editor/architecture.md`, `docs/engine/ui-screens.md`, `docs/architecture/ui-screens.md`, `docs/tutorials/ui-screen.md` et la ligne S24 de `docs/documentation-coverage.md`, qui disent que l'éditeur n'écrit que le XAML. Build éditeur, tests ciblés et `check-docs` verts.
- [ ] ⏳ 3.3 Ajouter la section « World attachment » de l'inspecteur : ajout, réglage, retrait, par des commandes `IUIScreenCommand` ; renommer un nœud attaché renomme `element` dans la même commande, le supprimer retire l'entrée, et annuler rétablit les deux. Dépend de 3.2. Validation : annuler et rétablir, état modifié, renommage et suppression. Build éditeur et tests ciblés verts ; 🧪 jusqu'à la recette de l'auteur.

## 4. Démo et documentation

- [ ] ⏳ 4.1 Ajouter la démo « World-attached UI » : deux vues, un point fixe, une entité qui bouge et disparaît, un os, une caméra mobile, et au moins trois textes réutilisés qui montent par l'API d'animation de MGUI sur l'enfant de l'élément attaché, avec une durée en secondes. Compléter `docs/engine/data-driven-screens.md`, `docs/tutorials/ui-screen.md` et `docs/documentation-coverage.md`, avec la recette de plusieurs textes. Validation : démo lancée, captures par le jeu lui-même, `check-docs` vert ; 🧪 jusqu'à la recette de l'auteur.

## 5. Intégration

- [ ] ⏳ 5.1 Les deux builds complets ; la suite entière par `Tools/test-resources/run-test-groups.sh`, par groupes, sans autre `testhost` sur la machine ; `openspec validate --all` ; puis la vérification indépendante. Validation : sorties et verdict notés ici.

## Workflow follow-up

- Recette de l'auteur : démo, aperçu et inspecteur.
- ADR-0399 de `Proposed` à `Accepted`, puis `openspec archive add-world-attached-ui`, après la fusion.
