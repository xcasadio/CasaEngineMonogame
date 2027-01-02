# Tâches

Plan approuvé par l'auteur le 2027-01-02. Branche créée depuis `main` (`0655d5558`), MGUI depuis `develop` (`13ba663b`).

- [x] ✅ 0. `fix(inspector)` MGUI : N1 (le trait se décale de 1 à 2 px sur un nom coupé, la marge intérieure du texte n'était pas retirée) et N2 (le test d'allocation tolérait 64 octets par tour) de la relecture du 2027-01-02. Validation : test rouge puis vert, tests de `MGUI.Tests/Inspector`.
- [x] ✅ 1. `test(inspector)` + `feat(inspector)` MGUI : double-clic sur le trait. Validation : tests rouges puis verts de `MGUI.Tests/Inspector`, build des deux solutions, essai par rejeu d'entrées avec captures.
- [x] ✅ 2. `feat(inspector)` MGUI : arrondi à l'affichage, texte complet au focus ; tests « aucune écriture » (clic, tabulation, validation en attente) et valeurs de la maquette. Validation : tests MGUI, build, capture avant et après.
- [x] ✅ 3. `feat(inspector)` moteur : `EditorOptionalNumberValueEditor` et référence du sous-module. Validation : tests `Editor.Inspector`, build.
- [x] ✅ 4. `docs(inspector)` : ADR MGUI, `docs/editor/editor-inspector.md`, couverture. Validation : `python -I Tools/check_docs.py --strict`, `openspec validate fit-inspector-column-and-round-numbers`.

  **Suite complète.** Lot jour 8 (`integration/day-lot-8`, `714da9676`, MGUI `140f9ae5`), 2027-01-02 : suite complète par groupes sous le chien de garde, MGUI 6089 tests réussis (24 groupes), moteur 26065 réussis et 1 mesure non lancée (43 groupes), aucun échec. Les tâches encore ouvertes le restent.

## Points ouverts

Aucun. Réponses de l'auteur (2027-01-02) :

- Arrondi : six chiffres significatifs.
- Double-clic : toutes les lignes dépliées et filtrées, même hors de la zone de défilement.
- Les textes en lecture seule et les éditeurs hors `MGInspector` restent hors périmètre.
- Accepté : après un double-clic qui élargit la colonne, un vecteur peut passer sur deux niveaux.
- Accepté : `InternalsVisibleTo` de `MGUI.Core` vers `CasaEngine.Editor`, sans API publique nouvelle.
- Corrigé à la demande de l'auteur (P1 de la relecture) : dans un nombre optionnel, `1,5` se lit 1.5 comme dans les autres champs de l'Inspector (ADR MGUI 0053) ; `1 000` y reste refusé, comme ailleurs dans l'Inspector.
