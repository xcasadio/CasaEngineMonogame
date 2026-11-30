# Plan agent IA — Image complète du bureau MGUI sans allocation — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/mgui-desktop-frame-nonalloc-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-06.md).

- **Sujet** : une image complète du bureau MGUI (`MGDesktop.Update` puis `MGDesktop.Draw`), au repos et pendant un glissement de slider, sans allocation, dans le runtime de test de MGUI et sur le renderer réel de CasaEngine.
- **Période** : préparé le 2026-10-06 ; questions tranchées le 2026-11-14 ; exécution et acceptation le 2026-11-15
- **Branche** : `chantier/mgui-nonalloc` (moteur depuis `main` `f6f8006a`, MGUI depuis `develop` `e9d6a95d`) ; branche MGUI `chantier/mgui-nonalloc-t1.2-parked` laissée en place
- **Fusion** : non précisé dans le plan (le rapport de tri écrit : fusionné le 2026-11-15 dans `main` (moteur) et `develop` (MGUI), non poussé) ; commits cités : MGUI `1cb1442e`, `fda5cd1f`, `72aba460`, `89910c84`, `43c398b0`, `0af01881`, `f9c2a408`, `c0fca99d`, `7a3d1c97`, `c8781dae`, `77630db1`, `a1b77c9e`, `3a7c4e66` ; moteur `fdd7b215`
- **ADR produites** : [ADR-0097](../../decisions/0097-desktop-runtime-owns-its-draw-transaction.md) ; ADR de MGUI 0027 (`ClipScope` réutilisable), 0028 (`BeginDrawTransaction`), 0029 (`DrawSettings` sans cache d'inverse), dans `MGUI/Docs/decisions/`
- **Documents** : [casaengine-mgui-backend.md](../../engine/casaengine-mgui-backend.md) (section « Allocation-free desktop frame ») ; `MGUI/Docs/layout-architecture.md` (section « Image du bureau sans allocation »)

## Résultat

Toutes les tâches sont ✅ : T0.1 (banc de mesure), T1.0 à T1.5 (transaction de caractérisation, ordre des fenêtres, bureau sans fenêtre, fenêtre nue, barre de titre, conteneurs), T2.1 (layout complet), T3.1 à T3.8 (`ClipScope` réutilisable, backend du moteur, transaction gardée par `CasaDesktopRuntime` avec `CasaDrawTransaction.Rearm`, renommage en `BeginDrawTransaction`, `MGDesktop.Draw()` sans argument, `DrawSettings` sans cache d'inverse), T4.1 (documentation et clôture). `Update` et `Draw` d'un bureau (fenêtre, `MGStackPanel`, `MGTextBlock`, `MGSlider`, aussi dans `MGGrid`, `MGDockPanel`, `MGDockHost`) sont à 0 octet par image, au repos, en glissement et après un changement de texte, y compris sur GPU réel dans le moteur. Trois vérifications indépendantes CONFIRMED (suite O7, suite O8, chantier). Fin : `MGUI.Tests` 3656, `CasaEngine.Tests` 5550, aucun sauté.

## Décisions

- D1 : le reste d'une image complète du bureau est traité dans un chantier séparé ; sans ADR.
- D2 : périmètre fenêtre et conteneurs du slider, autres contrôles en plans par famille ; sans ADR.
- D3 : ordre des fenêtres par tri stable sans allocation dans une liste réutilisée (`FillUpdateOrder`, `FillDrawOrder`) ; sans ADR.
- D4 : mesure sur le runtime de test de MGUI et sur le renderer réel du moteur ; sans ADR.
- D5 : layout complet compris, en seconde phase ; sans ADR.
- D6 : périmètre étendu à `MGBorder`, la barre de titre et `MGResizeGrip` ; sans ADR.
- D7 : `ClipScope` réutilisable par changement additif de l'API (`ClipScope(Action)`, `Reset`, `ResetRectangle`) ; ADR de MGUI 0027.
- D8 : `CasaDesktopRuntime` possède une seule `CasaDrawTransaction`, pas de repli, `InvalidOperationException` si elle est déjà ouverte ; ADR-0097.
- D9 : `DrawSettings.InverseTransform` et `IsIdentityTransform` retirés ; ADR de MGUI 0029.
- E1 à E4, E6, E21 à E24 : mode AUTO sans push ni merge, règles communes de preuve, journal ordonné de caractérisation, interprétation de `OverlayWindow`, réponse « oui » sur `FocusArchitectureTests`, tests renforcés, `ClipScope` doublement libéré non traité, documentation, commits par la session principale ; sans ADR.
- E5, E7 à E10, E12, E20 : méthodes `internal virtual` de `MGElement`, `MGContentHost`, parcours par index, `EndingDrawInternal`, tableaux gardés de `MGGrid`, emplacements de scissor du backend, noms de clip de `MGTextBox` et `MGGridColorPicker` ; sans ADR.
- E11, E13 à E19 : forme exacte de l'API de `ClipScope`, `Rearm`, vues retirées et constructeur `internal`, renommage `BeginDrawTransaction`, réglages par défaut gardés par `MGDesktop`, jumeaux du réarmement retirés, `DrawSettings` `sealed`, paire de variantes lâchée ; ADR-0097 ou ADR de MGUI 0027, 0028, 0029.

## Restes à faire et points ouverts

- O1 (chiffres de « État vérifié » avec la transaction enregistreuse) et O2 (référence du sous-module MGUI déplacée de `a3c42cb0` à `e9d6a95d`, à confirmer par l'auteur avant tout merge) non marqués résolus dans le plan ; O3 à O7 résolus.
- Suite à planifier (README de l'époque) : `MGGrid` avec sélection `Row`, `Column` ou `Cell` ; `MGDockSplitContainer`, `MGDockAutoHideStrip`, `MGDockAutoHideDrawer`, `MGDockPreviewOverlay` ; `KeyboardTracker.IsControlDown` et `IsShiftDown` quand Tab est pressé ; `FullInDockHost` après un changement de texte (`Update` 32 octets, `MGDockTabGroup.cs:343` ; `Draw` intermittent jusqu'à ~15) ; fenêtre en `SizeToContent` (488 à 1422) ; grille aux cellules qui changent de bornes ; familles non mesurées (listes, arbres, onglets, menus, défilement, saisie) ; poignées à génération pour `ClipScope` et la transaction (décision de l'auteur) ; transaction du `MainRenderer` de MGUI.
- Alloue encore, hors plan : clip à stencil 1112 octets par paire, `SetDrawSettingsTemporary` 112, `SetTransformTemporary` 304 ; non mesuré : `CasaLegacyShapeRenderer2D.cs:86-93` (`Vector2[4]` par `FillRectangle` en primitives).
- Hors périmètre : `DrawSettings.Default` crée un objet par lecture ; pipeline de texte de `MGTextBlock`.
- Question ouverte à l'auteur : adapter ou non `ControlTemplateInfrastructureTests.cs:184` et `:208` (texte `child?.Draw(DA);` gardé dans `DrawChild`).
- Constats reportés : `protected override DrawContents` des hôtes de contenu (sans effet) ; `AnimatedSpriteLogicalEndClockTests.L14_AdvancingAllocatesNothing` échoué une fois, non étudié ; correctifs d'acceptation sans vérification indépendante ; non vérifié : journaux de `MGDockDropIndicators` et `MGDockTabGroup` pendant un vrai glissement, autre GPU ou pilote, renderer de formes externe, clip à masque par le résolveur normal ; pas de test MGUI pour T3.6.
- Branche MGUI `chantier/mgui-nonalloc-t1.2-parked` : suppression à l'auteur ; push à faire par l'auteur, MGUI d'abord (rapport de tri).
