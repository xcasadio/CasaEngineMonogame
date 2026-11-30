# Plan agent IA — Suite du zéro allocation MGUI (dessin, contrôles, texte) — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/mgui-nonalloc-suite-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-07.md).

- **Sujet** : retirer les allocations par image qui restent dans une interface MGUI dessinée par le moteur : API de dessin (poignées de changements temporaires et de clips, clip à stencil, transaction du `MainRenderer`), contrôles (grille, dock, listes, arbre, onglets, menus, saisie, entrée souris et clavier) et texte (soulignement, révélation, valeurs refusées, grammaire ASCII).
- **Période** : 2026-11-15 (demande, décisions D1 à D12) au 2026-11-17 (clôture) ; phase 5 décidée le 2026-11-16
- **Branche** : `chantier/mgui-nonalloc-suite` (moteur depuis `main` `6e21e841`, MGUI depuis `develop` `a693289f`), puis `chantier/mgui-nonalloc-phase5` dans les deux dépôts
- **Fusion** : phases 0 à 4 et T5.1 à T5.3 fusionnées en avance rapide le 2026-11-16, T5.4 à T5.10 le 2026-11-17, dans `develop` (MGUI) et `main` (moteur), non poussées ; hash des commits de fusion : non précisé dans le plan
- **ADR produites** : aucune dans `docs/decisions` ; ADR MGUI 0031 à 0037 (sous-module MGUI), contrat repris de l'[ADR-0097](../../decisions/0097-desktop-runtime-owns-its-draw-transaction.md)
- **Documents** : aucun dans `docs/engine` ni `docs/editor` ; docs du sous-module MGUI (`rendering-architecture.md`, `custom-render-backend-integration.md`, `controls-architecture.md`, `text-architecture.md`, `input-architecture.md`)

## Résultat

Toutes les tâches (T0.1, T1.1 à T1.7, T2.1 à T2.9, T3.1 à T3.4, T4.1, T5.1 à T5.10) sont ✅. Poignées `struct` `DrawStateHandle` et `ClipHandle` à génération, `DerivedDrawSettingsCache`, `ClipSlots` : changements temporaires et clip à stencil à 0 octet dans les deux backends ; `MainRenderer` garde sa transaction (6624 octets par image avant, 0 après). `MGScrollViewer`, `MGListBox`, `MGListView`, `MGTreeView`, `MGTabControl`, `MGContextMenu`, `MGMenuBar`, `MGGrid`, `MGDockHost` à 0 au repos et à l'interaction nommée ; `MGTextBox` : frappe de 3876 à 356 octets par image. Événements d'entrée souris et clavier réutilisés, clips rectangulaires par `PushRectangleClip`, cible de dépôt du dock gardée, géométrie du curseur lue dans les mises en page internes. Texte : soulignement, révélation, valeur refusée et grammaire ASCII à 0. Deux vérifications de phase 5 (T5.4, T5.9) CONFIRMED ; `MGUI.Tests` 3990 et `CasaEngine.Tests` 6124 verts, aucun sauté ; smoke à l'œil fait par l'auteur.

## Décisions

- D1 : ordre mesure, dessin, contrôles, texte, clôture ; sans ADR.
- D2 : rupture d'API sans alias `[Obsolete]`, poignées `struct` à la place de `IDisposable` et de `ClipScope` ; ADR MGUI 0031.
- D3 : poignée avec propriétaire, emplacement et génération, `Dispose` périmé sans effet ; ADR MGUI 0031.
- D4 : `DrawSettings` reste immuable, réglages dérivés gardés par le backend ; ADR MGUI 0031.
- D5 : `MainRenderer` garde sa transaction, une ouverte à la fois ; ADR MGUI 0032.
- D6 : chemin de clip à masque non amené à zéro ; sans ADR.
- D7 : définition d'un contrôle « à zéro » (500 images après 500 de chauffe) ; sans ADR.
- D8 : cas mesuré à 0 fermé sans code, cause hors fichiers : arrêt en ⚠️ ; sans ADR.
- D9 : grammaire des balises en ASCII ; ADR MGUI 0033.
- D10 : code historique du texte gardé comme référence ; sans ADR.
- D11 : valeur de balise refusée gardée en cache ; ADR MGUI 0030.
- D12 : limites documentées (plafond de 128, tampons, changement de police) ; sans ADR.
- D13 à D15 : événements d'entrée réutilisés avec durées de validité, membres `PreviousClickInSequence`, `FirstClick` et `LatestClick` retirés, `IsAnyPressed` gardée ; ADR MGUI 0034.
- D16 : clips rectangulaires d'élément par `PushRectangleClip` ; ADR MGUI 0035.
- D17 : `FillPolygon` sans copie des sommets, `DrawSolidPolygon` non remplacé ici ; sans ADR.
- D18 : une instance de `DockDropTarget`, notification sur changement de valeur ; ADR MGUI 0036.
- D19 : curseur de `MGTextBox` lu dans les mises en page internes ; ADR MGUI 0037.
- D20 : taille d'image en chiffres non ASCII, comportement livré gardé ; ADR MGUI 0033.
- E1 à E40 : règles d'exécution, résultats de mesure (T0.1), mécanismes et types de la phase 1 (ADR MGUI 0031 et 0032), choix internes des contrôles (T2.1 à T2.9) et du texte (T3.1 à T3.4, ADR MGUI 0030 et 0033), phase 5 (ADR MGUI 0034 à 0037, `FillPolygon` sans ADR), vérifications, réponses de l'auteur (O15, abandon de la première machine) et règles apprises ; sans ADR pour la conduite de chantier et les choix internes.

## Restes à faire et points ouverts

- O16, hors plan : `DrawSolidPolygon` de MonoGame.Extended 6.1.1 alloue à chaque polygone (traité par `mgui-polygon-triangulation-tasks.md`, plan de ce lot).
- O15 : relance des suites sur la première machine abandonnée par l'auteur le 2026-11-17.
- Push à faire par l'auteur, MGUI d'abord : `git -C MGUI push origin develop`, puis `git push origin main`.
- D6 (clip à masque), D12 (caches de 128, tampons, changement de police), D4 (32 réglages dérivés, 120 octets pour une valeur nouvelle par appel), D10 (code historique du texte non corrigé).
- Constats de T1.7 : stencil libéré hors ordre (P3) ; emplacement pris avant un changement qui lève (P4) ; entrée de cache qui garde son effet (P4) ; copie de transaction libérée après réarmement (P4) ; génération qui reboucle après 2^32 libérations (P4).
- Laissés : LINQ de `DockDropCalculator` et `RefreshActiveGroupHighlight` ; `HasFlag` de `MGGrid.CheckIfOuterPaddingChanged` et `MGUniformGrid.cs` ; lambdas de `MGTextCaret` ; `ColorStringConverter` et `RGBColorRegex` ; analyseurs `FTTokenizer.ParseUnderlineValue` et `ParseBackgroundValue` ; fond de texte d'un bloc sans balise.
- Avis P4 de T5.4 et T5.9 : appui gardé d'un `MGButton` sans relâchement, liens de `RecentButtonClickedEvents`, `CreateBorderBackedContentsClipDefinition` à définition unique, `TransformedClipTests` sans l'élément, chemin Apos de `FillPolygon` non exécuté, parts de 32 et 48 octets non mesurées ; non vérifié : empreinte de glissement sur la première machine.
- Restes de mesure : `MGTextBox` frappe 356 octets par image ; glissement de dock qui change de groupe 0 à 32 (96 à 128 selon l'exécutant, non reproduit) ; arguments de notification de `CurrentDropTarget` ; saisie IME de code 256 ou plus ; triangle de `MGRatingControl` et progression de `MGHighlightBorderBrush` avec LINQ.
- Suites possibles non planifiées : réutiliser les `LineRenderInfo` du curseur ; saisie de code 256 ou plus ; `MGRatingControl` et `MGHighlightBorderBrush`.
- Hors périmètre : opérations ponctuelles des contrôles et remplissage des listes ; `MGUI.Editor`, `CasaEngine.Editor` et contrôles d'éditeur du moteur ; toute fusion ou push.
