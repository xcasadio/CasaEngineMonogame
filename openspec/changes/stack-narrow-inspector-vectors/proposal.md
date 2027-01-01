# Proposition : vecteurs de l'Inspector sur deux niveaux quand la place manque

## Why

Dans un Inspector étroit, chaque axe d'un vecteur n'a la place que d'un ou deux caractères (à 1600 px de large, `-3.25` est illisible), et un nom coupé n'est signalé par rien (étude du 2027-01-01, `MGUI/MGUI.Core/UI/Inspector/InspectorRow.cs`, `InspectorValueEditors.cs`). L'auteur a choisi la solution 2 : nom au-dessus, valeurs dessous sur toute la largeur.

## What Changes

- Quand un axe n'a plus la place d'environ 5 caractères, la ligne d'un vecteur (2, 3 ou 4 axes) passe sur deux niveaux : nom au-dessus, valeurs dessous sur toute la largeur, le trait de réglage restant au bout du nom, visible au survol seulement. Sinon rien ne change. Automatique, sans réglage.
- Un nom coupé finit par « … » et son nom entier est montré en infobulle (avant la description quand il y en a une).
- Le changement est dans le contrôle `MGInspector` de MGUI : il s'applique à tous les panneaux qui l'utilisent, panneaux de débogage du jeu compris.

Hors périmètre : les couleurs, les valeurs simples, l'arrondi des nombres, le changement d'une valeur en glissant, l'ajustement de la colonne par double-clic.

## Capabilities

- `inspector-narrow-layout` (nouvelle).

## Impact

MGUI : `MGInspector`, `InspectorRow`, `InspectorValueEditors`, `MGDockPanel` (ajout interne), tests, ADR-0074. Aucune API publique nouvelle ni modifiée. Moteur : référence du sous-module, guide de l'éditeur.

## Documentation Impact

- Engine : None.
- Editor : le guide de l'éditeur qui décrit l'Inspector (ligne sur deux niveaux, noms coupés).
- Architecture : None.
- Tutorials : None.
- ADR : MGUI ADR-0074.
- Screenshots : captures avant et après hors dépôt pour l'auteur ; aucune image du dépôt à refaire.
- Examples : None, l'éditeur est la démonstration.
- Documentation validation : `python -I Tools/check_docs.py --strict`.
