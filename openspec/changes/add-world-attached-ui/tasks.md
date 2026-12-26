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
- [x] ✅ 2.3 Ajouter `AttachToWorld`, `UIWorldAttachment`, la fin des attaches par `ScreenStack` et le placement dans `UIRoot` avant le dessin (design, décisions 1, 2, 3, 5 et 8). Écrire ADR-0435 (`Proposed`), son index, et `docs/engine/ui-screens.md`. Validation : tests du placement avec la caméra interpolée, d'un écran gelé, de deux vues, de l'interface sans caméra (un seul avertissement), de l'écran retiré puis remis, sans attache ni référence restante, y compris quand `Hide` est redéfini sans appeler la base, de la poignée périmée ; zéro allocation et aucune mise en page avec 32 attaches. Les deux builds, tests ciblés et `check-docs` verts.
  - Résultat (2026-12-23) : `AttachToWorld`, `UIWorldAttachment`, fin des attaches par `ScreenStack`, placement avant le dessin. 22 tests dans `UIScreenAttachToWorldTests`. ADR-0435 `Proposed`, `check-docs` vert.

## 3. Éditeur

- [ ] 🧪 3.1 Placer les éléments attachés à leur point d'essai dans l'aperçu (design, décision 10). Mettre à jour la doc de l'éditeur. Validation : tests de l'aperçu à deux résolutions, avec `fill_view` et sans ; cadre de sélection et clic sur l'élément placé et sur son enfant ; zoom 50 % et 200 % ; facteur de conception 3 ; glissement sans effet ; point d'essai mal formé signalé. Build éditeur et tests ciblés verts ; 🧪 jusqu'à la recette de l'auteur.
  - Résultat (2026-12-23) : `UIScreenPreviewWorldAttachments`, placé avant chaque dessin de l'aperçu. 19 tests dans `UIScreenPreviewWorldAttachmentTests`, 225 ciblés verts, build éditeur vert. Recette : coordinateur, à revoir par l'auteur. Constat hors tâche : la fenêtre MGUI marque le début de tout glissement comme traité, et l'aperçu n'en reçoit pas la fin ; dans le banc de test, un glissement n'aboutit qu'avec `AllowsClickThrough`, que l'éditeur ne pose pas.
- [x] ✅ 3.2 Enregistrer `world_attachments` dans `TrySaveDocument` (design, décision 10). Validation : seule la clé change, clés inconnues gardées, conflit refusé puis accepté, enveloppe en erreur refusée sans écriture, échec du second fichier puis nouvelle tentative, aucun rechargement après l'écriture, `.uiscreen` non réécrit sans changement. Corriger `docs/editor/ui-screens-editor.md`, `docs/editor/ui-screen-editor/architecture.md`, `docs/engine/ui-screens.md`, `docs/architecture/ui-screens.md`, `docs/tutorials/ui-screen.md` et la ligne S24 de `docs/documentation-coverage.md`, qui disent que l'éditeur n'écrit que le XAML. Build éditeur, tests ciblés et `check-docs` verts.
  - Résultat (2026-12-23) : `UIScreenWorldAttachmentFileWriter` ne remplace que `world_attachments` dans le fichier relu ; le contenu des deux fichiers est préparé avant la première écriture. 13 tests dans `UIScreenSaveWorldAttachmentTests`, 71 ciblés verts, build éditeur et `check-docs` verts.
- [ ] 🧪 3.3 Ajouter la section « World attachment » de l'inspecteur : ajout, réglage, retrait, par des commandes `IUIScreenCommand` ; renommer un nœud attaché renomme `element` dans la même commande, le supprimer retire l'entrée, et annuler rétablit les deux. Dépend de 3.2. Validation : annuler et rétablir, état modifié, renommage et suppression. Build éditeur et tests ciblés verts ; 🧪 jusqu'à la recette de l'auteur.
  - Résultat (2026-12-23) : section « World attachment » de l'inspecteur, commandes annulables (ajout, réglage, retrait, renommage, suppression). Les deux solutions se construisent, 202 tests ciblés sur 202, documentation conforme. Recette : coordinateur, à revoir par l'auteur.

## 4. Démo et documentation

- [ ] 🧪 4.1 Ajouter la démo « World-attached UI » : deux vues, un point fixe, une entité qui bouge et disparaît, un os, une caméra mobile, et au moins trois textes réutilisés qui montent par l'API d'animation de MGUI sur l'enfant de l'élément attaché, avec une durée en secondes. Compléter `docs/engine/data-driven-screens.md`, `docs/tutorials/ui-screen.md` et `docs/documentation-coverage.md`, avec la recette de plusieurs textes. Validation : démo lancée, captures par le jeu lui-même, `check_docs.py` vert ; 🧪 jusqu'à la recette de l'auteur.
  - Résultat (2026-12-24) : démo « World-attached UI demo » écrite, lancée et capturée par le programme lui-même : 144 images de 3 à 15 s, étiquettes sur leurs cibles dans les deux vues, étiquette cachée sans entité, trois textes qui montent. Deux faits trouvés en la lançant, corrigés dans la démo et écrits dans la documentation : un écran qui a sa propre classe dimensionne sa fenêtre lui-même, car `fill_view` n'est lu que par `DataDrivenScreen` ; MGUI coupe un enfant aux bords de son parent, donc l'élément attaché d'un texte qui monte porte `ClipToBounds="False"`. Lancement par `dotnet <hôte>.dll`, car Windows laissait le `.exe` suspendu. Les deux solutions se construisent, documentation conforme. Recette : coordinateur, à revoir par l'auteur.

## 5. Intégration

- [ ] 🧪 5.1 Les deux builds complets ; la suite entière par `Tools/test-resources/run-test-groups.sh`, par groupes, sans autre `testhost` sur la machine ; `openspec validate --all` ; puis la vérification indépendante. Validation : sorties et verdict notés ici.
  - Résultat (2026-12-24), code au commit `30f8c4e33` : les deux solutions se construisent. Suite entière : 15904 tests réussis, 0 échec, 0 ignoré, en 36 groupes lancés un par un ; le groupe `Diagnostics` ne contient aucun test, et la liste complète des tests ne montre aucun groupe oublié. `openspec validate --all` : 15 réussis, 0 échec, avec des avertissements de longueur. Pic de 20 objets USER pour une limite de 2000. Mode de lancement : cette nuit-là, Windows laissait des `.exe` suspendus à leur création, dont `testhost.exe` ; l'hôte de test a donc tourné dans `dotnet` (`RunConfiguration.DotNetHostPath`). `run-test-groups.sh` ne prévoit pas ce mode et son chien de garde ne suit que `testhost.exe` : un lanceur hors dépôt a repris les mêmes groupes, la même exécution en série et le même chien de garde. D'autres sessions utilisaient la machine. Reste la vérification indépendante.

## 6. Réserves de la vérification indépendante

- [x] ✅ 6.1 R1 : une attache ajoutée par un autre programme, puis acceptée, ne doit plus disparaître à un enregistrement suivant.
  - Résultat (2026-12-24) : `TrySaveDocument` donne au document les attaches de la version acceptée quand l'éditeur n'en a changé aucune ; les annulations d'ajout, de réglage, de renommage et de suppression ne touchent que leurs entrées (l'annulation restaurait la liste entière, et perdait aussi l'attache externe). 5 cas de test échouaient avant la correction ; `Controls` et `Editor.Inspector` verts.

- [x] ✅ 6.2 R2 : un autre nœud ne peut pas prendre un nom porté par `world_attachments`.
  - Résultat (2026-12-24) : l'inspecteur refuse le renommage avec sa raison ; le collage, la duplication et l'ajout (`UIScreenNodeNames`) comptent ces noms comme pris. L'annulation rend les anciens noms et ne passe pas par ce contrôle. 2 tests échouaient avant la correction.

- [x] ✅ 6.3 R3 : tests pour les mutations survivantes de la vérification.
  - Résultat (2026-12-24) : tests pour les mutations 1 (mise en page avant le placement), 11 (`keep` relâche l'entité perdue), 28 (seul `preview_point` changé), 34 (mesh passé à une autre entité) et 37 (une nouvelle attache oublie le dernier point). Chaque mutation, réappliquée, fait échouer son test. Sans test : 15 et 16 (`UIRoot.Draw`), car un `UIRoot` demande un `CasaEngineGame` et `Desktop.Draw` une carte graphique ; la démo montre la mutation 16.

- [x] ✅ 6.4 R4 : couper puis coller garde l'attache.
  - Résultat (2026-12-24) : la coupe garde les attaches retirées à côté du presse-papiers XAML, `PasteNodeCommand` les redonne sous les nouveaux noms. Commandes testées ; le câblage dans `GameEditor` (Ctrl+X, Ctrl+V) n'a pas de test automatisé.
  - Essai du vérificateur (2026-12-24), accepté par le coordinateur : dans un vrai `GameEditor`, les méthodes du menu Edit coupent et collent avec l'attache. Le raccourci clavier et le clic de menu eux-mêmes n'ont pas été essayés ; ils appellent ces méthodes.

- [x] ✅ 6.5 N1 (vérification des corrections) : jamais deux entrées du même élément, et l'éditeur répare un tel fichier.
  - Résultat (2026-12-24) : le renommage, annulé ou rétabli, écarte l'entrée qui porte déjà le nom et la rend au pas inverse ; à l'ouverture et à la prise d'une version externe, la première entrée d'un élément est gardée, et l'enregistrement suivant la réécrit seule. 4 tests échouaient avant la correction.

- [x] ✅ 6.6 N2 : une entrée sans nœud peut être rattachée depuis l'éditeur.
  - Résultat (2026-12-24) : l'inspecteur ne refuse un nom de `world_attachments` que si un nœud le porte. Le champ valide à Entrée ou à la perte du focus, pas à chaque touche. 1 test échouait avant la correction.

- [x] ✅ 6.7 N3 : l'aperçu est reconstruit dès la prise des attaches d'une version externe, même si l'écriture échoue ensuite.
  - Résultat (2026-12-24) : la reconstruction précède les écritures. 1 test échouait avant la correction.

## 7. Réserves de la vérification des corrections

- [x] ✅ 7.1 V1 : une entrée répétée retirée par un enregistrement est annoncée, aussi quand elle vient d'une version externe acceptée.
  - Résultat (2026-12-24) : avertissement au journal et ligne d'état à l'écriture du `.uiscreen`. 1 test échouait avant la correction.

- [x] ✅ 7.2 V2 : des entrées répétées qu'on ne peut pas réparer n'empêchent plus d'enregistrer le XAML, et restent dans le fichier.
  - Résultat (2026-12-24) : le `.uiscreen` n'est réécrit pour les doublons que si cela le rend lisible ; deux entrées sans `element` ne comptent plus pour un doublon. 2 tests échouaient avant la correction.

- [x] ✅ 7.3 V3 : le message dit qu'il faut modifier l'écran puis l'enregistrer pour réécrire le fichier.
  - Résultat (2026-12-24) : l'ouverture ne marque pas l'écran modifié ; le message le dit. 1 test échouait avant la correction.

- [x] ✅ 7.4 V4 : tests de l'avertissement à l'ouverture et de l'effacement des erreurs de format après la réparation.
  - Résultat (2026-12-24) : l'avertissement est couvert par le test de 7.3 ; un test échoue quand on retire l'effacement des erreurs de l'asset chargé.

## Workflow follow-up

- Recette de l'auteur : démo, aperçu et inspecteur. Recette du 2026-12-24 acceptée par le coordinateur sur captures, à revoir par l'auteur.
- Éditeur, glisser dans l'aperçu d'un écran : à la lecture du code, la fenêtre principale n'a pas `AllowsClickThrough`, et chaque fenêtre MGUI marque alors le début d'un glisser comme traité. La fin du glisser n'arriverait donc pas à l'aperçu (déplacer, redimensionner). Le défaut est antérieur à ce changement et n'a pas été essayé dans l'éditeur.
- `openspec/changes/add-sprite-scale-rotation-tween/proposal.md` nomme un jeu : à reformuler avant une publication.
- `docs/engine/demos-and-samples.md` et `docs/engine/README.md` annoncent 46 démos, le code en enregistre 62 : le catalogue est à compléter.
- ADR-0435 de `Proposed` à `Accepted`, puis `openspec archive add-world-attached-ui`, après la fusion.
