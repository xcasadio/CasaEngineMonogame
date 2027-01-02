# Proposition : colonne des noms ajustée par double-clic et nombres arrondis à l'affichage

## Why

La colonne des noms de l'Inspector ne se règle qu'en tirant le trait à la main (`MGUI/MGUI.Core/UI/Inspector/InspectorRow.cs`, `InspectorSplitterHandle`). Les nombres sont affichés avec tous leurs chiffres (`InspectorValueEditors.cs`, `InspectorNumberEditor.Show` et l'éditeur de vecteurs) : on lit `45.000004`, `4.999999` ou `-6.1237245` dans des champs étroits (capture `inspector-etroit-essai-6.png`, panneau Debug Tools).

## What Changes

- Double-clic sur le trait entre noms et valeurs : la colonne prend la largeur du plus long nom visible, dans les bornes actuelles (`MinimumLabelColumnFraction`, `MaximumLabelColumnFraction`). La largeur est gardée comme après un glissement (`LabelColumnWidthChanged`). Le glissement ne change pas.
- Un nombre à virgule est affiché arrondi (`0.415` pour `0.41500002`). La valeur n'est jamais modifiée par l'affichage ; elle apparaît en entier tant que le champ a le focus. Un nombre non nul ne s'affiche jamais `0`.

Hors périmètre : les éditeurs qui ne sont pas des champs de `MGInspector` (`Vector3Editor`, `NumericField`, courbes, préférences, mixeur), les textes en lecture seule (`InspectorReadOnlyTextEditor`, `InspectorTextValueEditor`, onglet Entities du débogage), les étiquettes de curseur (`EditorSliderValueEditor`, déjà en `F2`), un réglage du nombre de chiffres.

## Capabilities

- `inspector-column-autofit` (nouvelle).
- `inspector-number-display` (nouvelle).

## Impact

MGUI : `MGInspector`, `InspectorRow`, `InspectorValueEditors`, tests, un ADR. Aucune API publique nouvelle ni modifiée. Moteur : `CasaEngine.Editor/Inspector/EditorOptionalNumberValueEditor.cs`, référence du sous-module, guide de l'éditeur. La branche de code partira de `main` une fois le lot 6 poussé.

## Documentation Impact

- Engine : None.
- Editor : `docs/editor/editor-inspector.md` (double-clic, arrondi).
- Architecture : None.
- Tutorials : None.
- ADR : un ADR MGUI (règle d'arrondi et ajustement de la colonne).
- Screenshots : captures avant et après hors dépôt pour l'auteur.
- Examples : None, l'éditeur est la démonstration.
- Documentation validation : `python -I Tools/check_docs.py --strict`.
