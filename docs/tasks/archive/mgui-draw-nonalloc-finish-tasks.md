# Plan agent IA — Fin du zéro allocation du dessin MGUI (contours, géométries de clip, appelants) — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/mgui-draw-nonalloc-finish-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-06.md).

- **Sujet** : dessiner sans allocation et avec le même rendu les restes du dessin de MGUI : contour d'un polygone, géométrie de clip des formes, triangle de `MGRatingControl`, animations de `MGHighlightBorderBrush`, glissement d'onglet qui change de groupe.
- **Période** : 2026-11-17 (demande, approbation, exécution et clôture)
- **Branche** : `chantier/mgui-draw-nonalloc-finish` (moteur depuis `main` `52781879`, MGUI depuis `develop` `98bf9edf`)
- **Fusion** : fusion en avance rapide dans `develop` (MGUI) et `main` (moteur) à la demande de l'auteur, rien n'est poussé ; validation sur moteur `c23f9bcd` et MGUI `a498bd81` ; hash des commits de fusion : non précisé dans le plan
- **ADR produites** : aucune (le plan : aucune API publique ni décision d'architecture ne change)
- **Documents** : `MGUI/Docs/rendering-architecture.md` et `MGUI/Docs/controls-architecture.md` (mis à jour)

## Résultat

T0.1 à T2.2 sont ✅. Contour d'un polygone (`StrokePolygon`, `StrokeAndFillPolygon`, dans `DrawTransaction.cs` de MGUI et `CasaLegacyShapeRenderer2D.cs` du moteur) : 48 à 632 octets par appel avant, 0 après. Géométrie de clip de `MGEllipse`, `MGPolygon` et `MGPathLite` gardée par `MGTriangulatedClipEntry` : 1136 à 8784 octets par image avant, 0 après. Triangle de `MGRatingControl` : 1712 à 4096 avant, 0 après. `MGHighlightBorderBrush` : `Progress` 488 à 2472 et `Scan` 240 à 448 avant, 0 après (`Pulse` et `Flash` déjà à 0). Glissement d'onglet sur le bord haut de l'hôte : 32 octets par image avant (pinceau du liseré recréé dans `MGDockTabItem.UpdateVisuals`), 0 après. Chaque tâche de code contestée par trois relecteurs ; vérification finale CONFIRMED ; `MGUI.Tests` 5284 et `CasaEngine.Tests` 6135 verts, aucun sauté ; smoke à l'œil validé par l'auteur.

## Décisions

- D1 : plan « fin du zéro allocation du dessin » demandé par l'auteur le 2026-11-17 ; sans ADR.
- D2 : plan approuvé le 2026-11-17, P1 à P7 compris ; sans ADR.
- P1 : mesurer d'abord, un cas à 0 est fermé sans code ; sans ADR.
- P2 : contour même géométrie et même ordre, boucles par index, `SpriteBatch.DrawPolygon` gardé ; sans ADR.
- P3 : une entrée de géométrie de clip gardée par usage, refaite au moindre changement ; sans ADR.
- P4 : `MGHighlightBorderBrush` même algorithme, collections gardées ; sans ADR (réalisé par thread, voir E7).
- P5 : glissement d'onglet traité par enquête à quatre issues ; sans ADR.
- P6 : frappe dans `MGTextBox` hors du plan ; sans ADR.
- P7 : preuves par sonde des sommets, journaux figés, pixels comparés, une mutation par preuve ; sans ADR.
- E1 à E11 : fichiers de build verrouillés par le MCP `casa-editor` renommés, vue inversée `ReversedPolygonView`, deux variantes de sens d'enroulement, `MGTriangulatedClipEntry`, test du sens d'enroulement deux fois, `GetScaledVertices` pour le triangle, tampons par thread (écart avec P4), `Pulse` et `Flash` sans code, `GetAccentBrush` du liseré d'onglet, vérification CONFIRMED, clôture sans ADR ; sans ADR.

## Restes à faire et points ouverts

- Frappe dans `MGTextBox` (P6) : 356 octets par image (géométrie gardée par le curseur, arguments de `TextChanged` et du changement de bornes de layout, `EscapeMarkdown`, chaîne de la touche) ; demande sa propre décision de contrat.
- `CasaAposShapeRenderer2D.StrokePolygon` non mesuré ; contour non mesuré dans les fixtures de `MGUI.Core`.
- Une forme déplacée ou redimensionnée à chaque image reconstruit sa géométrie de clip (264 à 760 octets par image).
- `MGEllipse` ne recalcule pas ses sommets quand `StrokeThickness` change (préexistant).
- `MGDockTabGroup.SyncHeaderVisuals` crée un pinceau à chaque appel (aucun montage ne le montre par image).
- Les 96 à 128 octets vus en T5.7 du plan archivé `mgui-nonalloc-suite-tasks.md`, jamais reproduits.
- Avis P4 reportés : source de la vue inversée non remise à zéro dans un `finally` ; plancher du test de pixels lâche ; chemin sprites sans mutation ciblée ; cache de clips supposant un tableau de sommets jamais écrit en place ; triangulateurs aux tampons maximaux ; forme dessinée deux fois par image à des décalages différents ; mode de capture `RATING_TRIANGLE_CAPTURE` ; tampons par thread sans réentrance et à taille maximale ; test de zéro de T1.4 sans le chemin des coins arrondis sans maillage ni pinceau avec fond ; `Color` public du pinceau gardé du liseré ; `IUIDrawTransaction` tiers.
- Non vérifié : backend du moteur non sondé avec les entrées du vérificateur pour T1.1 ; états de survol et de thème de T1.5 non pilotés.
- Hors périmètre : retirer MonoGame.Extended ou remplacer `SpriteBatch.DrawPolygon` ; opérations ponctuelles (déplacement, redimensionnement, changement de police, ouverture d'un menu) ; contrôles et familles non mesurés par T0.1.
- Écart avec P4 : tampons par thread et non par instance, signalé à l'auteur.
- Push à faire par l'auteur, MGUI d'abord (rapport de tri).
