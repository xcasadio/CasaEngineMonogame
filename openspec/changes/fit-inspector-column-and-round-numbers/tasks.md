# Tâches

Rien n'est commencé : l'auteur approuve d'abord le plan. Branche à créer depuis `main` après le lot 6.

- [ ] ⏳ 1. `test(inspector)` + `feat(inspector)` MGUI : double-clic sur le trait. Validation : tests rouges puis verts de `MGUI.Tests/Inspector`, build des deux solutions, essai par rejeu d'entrées avec captures.
- [ ] ⏳ 2. `feat(inspector)` MGUI : arrondi à l'affichage, texte complet au focus ; tests « aucune écriture » (clic, tabulation, validation en attente) et valeurs de la maquette. Validation : tests MGUI, build, capture avant et après.
- [ ] ⏳ 3. `feat(inspector)` moteur : `EditorOptionalNumberValueEditor` et référence du sous-module. Validation : tests `Editor.Inspector`, build.
- [ ] ⏳ 4. `docs(inspector)` : ADR MGUI, `docs/editor/editor-inspector.md`, couverture. Validation : `python -I Tools/check_docs.py --strict`, `openspec validate fit-inspector-column-and-round-numbers`.

## Points ouverts

- Arrondi : six chiffres significatifs (proposé) ou un nombre fixe de décimales (trois ou quatre) ?
- Double-clic : « visible » proposé comme les lignes affichées par l'arbre (dépliées et filtrées), même hors de la zone de défilement. Seulement celles à l'écran ?
- Les textes en lecture seule et les éditeurs hors `MGInspector` restent-ils hors périmètre ?
