# Plan agent IA — Pipeline de texte de `MGTextBlock` sans allocation — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/mgui-text-nonalloc-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-07.md).

- **Sujet** : un `MGTextBlock` dont le texte change n'alloue plus rien (setter, mesure, layout, dessin, balises, révélation progressive, listes de bornes) ; décision D7 du plan du slider.
- **Période** : 2026-11-14 (questions tranchées, plan relu READY) au 2026-11-15 (clôture et acceptation par l'auteur)
- **Branche** : `chantier/mgui-nonalloc` (moteur depuis `main` `f6f8006a`, MGUI depuis `develop` `e9d6a95d`)
- **Fusion** : fusionnée le 2026-11-15 dans `main` (moteur) et `develop` (MGUI) à la demande de l'auteur, non poussée (rapport de tri) ; hash des commits de fusion : non précisé dans le plan (MGUI `06b5c965` pour la clôture)
- **ADR produites** : aucune dans `docs/decisions` ; ADR MGUI 0026 (texte en span de caractères) et 0030 (`[` sans balise littéral), sous-module MGUI
- **Documents** : [casaengine-mgui-backend.md](../../engine/casaengine-mgui-backend.md) (section « Allocation-free text »), `MGUI/Docs/text-architecture.md`

## Résultat

T0.1 à T4.1 sont ✅. Surcharges `ReadOnlySpan<char>` des moteurs de texte et de `IUIDrawContext` (`SpriteFontTextEngine`, `FontStashSharpTextEngine`, `DrawTransaction`, `CasaDrawTransaction`), `MGTextBlock.SetText(ReadOnlySpan<char>)`, `PlainTextLayout` (texte sans balise), lecteur `FormattedTextScanner` avec `FormattedTextRuns` et `FormattedTextLayout` (balises), `TextBoundsTracker` (bornes d'actions et d'infobulles). Setter, mesure, lignes et dessin à 0 octet, contre 46 600 octets par changement de texte à balises avant ; anciens chemins gardés par `ForceLegacyTextPath` pour les tests différentiels. `MGUI.Tests` 3543 et `CasaEngine.Tests` 5455 verts, aucun sauté, trois solutions à 0 erreur ; deux vérifications indépendantes REFUTED puis CONFIRMED après correctifs (culture turque, lecture quadratique du `[` littéral).

## Décisions

- D1 : tout le pipeline de `MGTextBlock` sans allocation, dans ce chantier ; sans ADR.
- D2 : surcharges `ReadOnlySpan<char>` sur les trois interfaces, surcharges `string` gardées ; ADR MGUI 0026.
- D3 : représentation interne réutilisable, `Runs` et `Lines` construits à la lecture ; sans ADR.
- D4 : seule la mesure du `MGTextBlock` ici, layout du parent dans le plan du bureau ; sans ADR.
- D5 : texte sans balise d'abord, balises ensuite ; sans ADR.
- D6 : révélation progressive et listes de bornes en dernier ; sans ADR.
- E1 à E17 : règles du plan du slider, banc de mesure, implémentations par défaut et `StringBuilder` par moteur (ADR MGUI 0026), référence du sous-module avancée, API `SetText(span)`, `PlainTextLayout`, vérification REFUTED puis CONFIRMED, bizarreries de `ParseLines` gardées, lecteur sans Regex, `FormattedTextLayout`, `TextBoundsTracker`, regex `CultureInvariant`, corrections demandées par l'auteur, `[` littéral et règle de fin de balise (ADR MGUI 0030), paires de barres obliques inchangées (ADR MGUI 0030), clôture ; sans ADR hors celles citées.

## Restes à faire et points ouverts

- O1 : refaire la mesure du dessin de T0.1 avec une transaction non enregistreuse (non résolu dans le plan) ; O3 renvoie à O2 du plan du bureau.
- Constats P4 de T1.4, non corrigés : `Lines` mesuré par le nouveau moteur après un changement de moteur de texte ; premier changement de police après un layout : environ 11,7 Ko (un zoom qui change la police à chaque image alloue) ; tampons qui ne rétrécissent jamais ; bizarreries de `ParseLines` reproduites telles quelles.
- Constats de T3.1, non corrigés : plafonds de cache (64 noms et 128 valeurs selon le plan) au-delà desquels le cache vidé réalloue ; bloc sans balise souligné ou à fond par l'ancienne boucle qui alloue ; environ 4 à 5 Ko gardés par bloc à balises ; aucun test ne mesure moteurs réels et bloc ensemble.
- Code historique non corrigé : quadratique sur une longue suite de barres obliques inverses devant un `[`, copie du reste du texte par jeton, exception rattrapée à chaque lecture d'une valeur refusée.
- Suites possibles hors plan : bloc sans balise souligné ou à fond par le chemin sans allocation ; `TextCharactersPerSecond` sans `TextRevealRun` par changement ; reste de l'image du bureau.
- Push à faire par l'auteur, MGUI d'abord (rapport de tri).
- Hors périmètre : le reste d'une image du bureau (`mgui-desktop-frame-nonalloc-tasks.md`).
