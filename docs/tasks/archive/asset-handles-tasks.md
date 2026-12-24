# Plan agent IA — Ressources comptées, libération différée et polices bitmap — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/asset-handles-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-01.md).

- **Sujet** : handles de ressources comptés avec libération différée, polices bitmap `.fnt` comme ressources et registre de polices du jeu, à la suite d'un défaut trouvé en jeu par un projet consommateur (police `font3` perdue après un changement de carte).
- **Période** : 2026-09-21
- **Branche** : `chantier/asset-handles` (moteur, depuis `main` `7413f54d`) et `chantier/asset-handles` dans MGUI (depuis `fbd6280`)
- **Fusion** : non fusionnée à la clôture, merge laissé à l'auteur (O2) ; commits cités : ADR `578a31f7`, MGUI `3075d93`
- **ADR produites** : [ADR-0036](../../decisions/0036-reference-counted-asset-handles-and-bitmap-fonts.md)
- **Documents** : [asset-handles-and-bitmap-fonts.md](../../engine/asset-handles-and-bitmap-fonts.md), [mgui-gaps-from-xaml-screens.md](../../audits/mgui-gaps-from-xaml-screens.md) (G5, G6)

## Résultat

Toutes les tâches sont ✅ (T0.1 à T4.1). `AssetHandle<T>`, `AssetContentManager.Acquire<T>` et `CollectUnreferenced()` (appelé au début de chaque changement de monde dans `GameManager.UpdateWorld`), `BitmapFont` et `BitmapFontLoader` pour les `.fnt`, `UIFontRegistry` exposé par `CasaEngineGame.UIFonts` et attaché par `UIRoot`, `FontStashSharpTextEngine.RemoveStaticFont` côté MGUI. `CasaEngine.Tests` 1738/1739 (échec préexistant hors périmètre), `MGUI.Tests` 2989/2989, recette D5.f du projet consommateur passée, vérificateur de clôture CONFIRMED.

## Décisions

- D1 à D5, D7, D8, D9 : instance unique par id, XAML par nom de famille, interface persistante et portées par carte en chantiers séparés, handles comptés sans portée Session, collecte au début du changement de monde, `RemoveStaticFont` dans MGUI, preuve par la recette du projet consommateur ; ADR-0036.
- D6 et D10 : police chargée seulement quand un objet l'utilise, écran qui la prend à sa construction et la rend à sa destruction ; sans ADR.
- P1, P2, P6, P8 : compatibilité de `Load<T>`, `Unload` sans handles vivants, résolution des pages `.fnt`, manques G5 et G6 ; ADR-0036. P3, P4, P5, P7 : point fixe de la collecte, chemins couverts, polices poussées aux moteurs, contrat de `RemoveStaticFont` ; sans ADR.
- E1 à E4 : `Acquire<Entity>` refusé, constructeur interne de `GameManager`, parties GPU prouvées par la recette, remarques A1 à A4 reportées ; sans ADR.

## Restes à faire et points ouverts

- O2 : merge de `chantier/asset-handles` (moteur et MGUI) et de la branche MGUI dans `develop`, décision de l'auteur ; recette en jeu D6 du plan parent.
- A1 à A4 (P4) : journal du harnais, deux polices de même `face`, `Unload("default")` et page en attente, `Texture.Dispose` d'une `Texture2D` partagée.
- Hors périmètre : portées par carte, migration des appelants de `Load<T>`, interface persistante, chargement asynchrone, correction de G6 ; suite dans [asset-handles-migration-tasks.md](../asset-handles-migration-tasks.md).
