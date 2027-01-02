# Tâches

Plan approuvé par l'auteur le 2027-01-02. Branche créée depuis `main` (`0655d5558`), MGUI depuis `develop` (`13ba663b`).

- [x] ✅ 0. `fix(inspector)` MGUI : N1 (le trait se décale de 1 à 2 px sur un nom coupé, la marge intérieure du texte n'était pas retirée) et N2 (le test d'allocation tolérait 64 octets par tour) de la relecture du 2027-01-02. Validation : test rouge puis vert, tests de `MGUI.Tests/Inspector`.
- [x] ✅ 1. `test(inspector)` + `feat(inspector)` MGUI : double-clic sur le trait. Validation : tests rouges puis verts de `MGUI.Tests/Inspector`, build des deux solutions, essai par rejeu d'entrées avec captures.
- [ ] ⏳ 2. `feat(inspector)` MGUI : arrondi à l'affichage, texte complet au focus ; tests « aucune écriture » (clic, tabulation, validation en attente) et valeurs de la maquette. Validation : tests MGUI, build, capture avant et après.
- [ ] ⏳ 3. `feat(inspector)` moteur : `EditorOptionalNumberValueEditor` et référence du sous-module. Validation : tests `Editor.Inspector`, build.
- [ ] ⏳ 4. `docs(inspector)` : ADR MGUI, `docs/editor/editor-inspector.md`, couverture. Validation : `python -I Tools/check_docs.py --strict`, `openspec validate fit-inspector-column-and-round-numbers`.

## Points ouverts

Aucun. Réponses de l'auteur (2027-01-02) :

- Arrondi : six chiffres significatifs.
- Double-clic : toutes les lignes dépliées et filtrées, même hors de la zone de défilement.
- Les textes en lecture seule et les éditeurs hors `MGInspector` restent hors périmètre.
