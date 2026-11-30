# Plan agent IA — Pont XAML runtime pour les écrans MGUI — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/xaml-runtime-bridge-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-10.md).

- **Sujet** : charger un écran MGUI au runtime depuis un couple « enveloppe JSON + `.xaml` » (règle de l'auteur : l'UI et les contrôles se définissent en XAML), puis migrer les dix écrans du dépôt.
- **Période** : 2026-09-20.
- **Branche** : `chantier/xaml-runtime-bridge` (depuis `main` `994c4975`), treize commits non poussés.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : [ADR-0035](../../decisions/0035-xaml-authored-ui-screens.md).
- **Documents** : [screen-authoring-conventions.md](../../editor/ui-screen-editor/screen-authoring-conventions.md) (corrigé) ; rapport [mgui-gaps-from-xaml-screens.md](../../audits/mgui-gaps-from-xaml-screens.md).

## Résultat

Treize tâches ✅ ou 🧪, vérificateur de clôture CONFIRMED (aucun constat P0 à P2, sept avis P4), suite 1687 / 1686 verts (+54, seul échec celui de la ligne de base). `UIScreenLoader` (deux portes, mode `Strict`, erreurs portant le fichier) et `XamlUIScreenBase` (couture `BuildWindow(MGDesktop)`, `FindControl<T>`) ; les dix écrans (six de démo, trois de RPGDemo, `DialogueScreen` du moteur) déclarent leur arbre en XAML ; route d'éditeur `.uiscreen` ajoutée ; quatre `.screen` hérités supprimés.

## Décisions

- D1, D4 à D8, D10, D11 : couple enveloppe + XAML, mode `Strict`, aucun usage d'`EditorServices`, `ThemeName` actif, le code pousse les données, deux portes, couture `MGDesktop`, extension `.uiscreen`, ADR-0035.
- D2, D3 : XAML du portage dans le dépôt, onze écrans par tranches (dix ici), sans ADR.
- D9, D12 : résolution de `SourceXamlFile`, suppression des quatre `.screen` hérités sans retirer la constante `.screen`, sans ADR.
- E3, E4, E6 : chemin d'asset en paramètre, `XamlLoaderException` pour les erreurs nues de MGUI, `FindControl<T>`, ADR-0035.
- E1, E5, E7 à E15, E17 à E19 : provenance des décisions, harnais partagé, numérotation d'ADR, relevé des `.screen`, choix de migration par écran, dispositions des avis A1 à A7, règles et périmètre, sans ADR.
- E2, E8, E16 : résolution de chemin du chargeur, route `.uiscreen` additive, XAML du dialogue en ressource embarquée, sans ADR.

## Restes à faire et points ouverts

- Validations à l'œil par l'auteur (statut 🧪) : double-clic sur un `.uiscreen` dans l'éditeur, RPGDemo et projet d'échantillon sans avertissement de catalogue, les neuf écrans en jeu, une vue de moins de 460 px de haut (clôture de l'avis A1).
- O4 : sens de `ResourceFiles` (aucun consommateur).
- O6 : la constante `FileNameExtensions.Screen` et sa route ne correspondent plus à rien ; les retirer est une rupture d'API, décision de l'auteur.
- O7 : cinq copies du harnais headless et trois de `FindRepositoryRoot` dans les tests, à faire converger (refactor hors périmètre).
- Trois manques de MGUI (G1, G2, G3) du rapport dédié, avec deux contournements dans le code (formats des curseurs, `MinHeight` du dialogue).
- A1 : mesure manquante ; A2 : `Command` devenu `AddCommandHandler`, sémantique différente pour un bouton à répétition.
- `ScreenEffectSmokeHudScreen.ReferenceColor` non lu et `see cref` pendant sur cette branche ; flake de suite non nommé.
- Hors périmètre : convertisseur du portage et `AlundraHudScreen` (dépôt parent), conversion des `.screen`, ancienne boîte à outils de widgets, binding en ligne.
