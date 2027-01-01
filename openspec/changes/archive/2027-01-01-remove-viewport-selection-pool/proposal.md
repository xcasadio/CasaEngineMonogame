# Proposal

## Why

Le viewport garde une liste de tout ce qu'un clic peut choisir et la refait à chaque entité ajoutée ou retirée. [L'audit du 2026-12-31](../../../docs/audits/viewport-selection-audit.md) a mesuré 41 à 62 ms pour 160 retraits et 160 ajouts à 1 000 entités, 305 à 331 ms à 10 000. Il a surtout montré que ce travail casse la sélection. La liste n'apporte rien : parcourir le monde au moment du clic coûte à peu près autant (environ 3 ms à 10 000 entités). Décision de l'auteur, le même jour : option C, la liste est supprimée.

### Ce que l'on verra

- Une sélection de plusieurs objets reste quand une autre entité entre ou sort.
- Un composant choisi dans l'Inspector reste tenu par le gizmo dans le même cas, et un déplacement en cours continue.
- Un clic vise toujours l'état du moment : plus d'objet périmé ni caché.
- Le clic lui-même ne change pas ; c'est l'objet de `pick-viewport-entities-precisely`.

### Faits relus dans le code (`1a6e47c4a`)

- La liste est refaite à chaque événement du monde (`WorldViewportPanel.cs:3139-3176`), à chaque sélection, au changement des entités cachées et à l'attache d'un monde (`EditorViewportGizmoController.cs:128`, `:284`, `:325`, `:395`).
- Son seul vrai lecteur est `Gizmo.PickObject` (`Gizmo.cs:1007`). `TransformGizmoComponent.Update` ne fait que tester si elle est vide (`TransformGizmoComponent.cs:79-87`).
- `RefreshWorldSelection` vide la sélection du gizmo et n'y remet qu'un objet (`EditorViewportGizmoController.cs:330`, `:360-413`) : défauts V1 à V3 de l'audit.
- **Nouveau, non relevé par l'audit** : supprimer la liste ne suffit pas à garder une sélection multiple. Après **chaque commande d'historique** du monde, `GameEditor` redonne la sélection aux vues (`GameEditor.cs:2918-2925`, `:8776-8787`), par le même `SetSelectedTransformable`, qui vide tout et remet un objet. Déplacer deux objets ensemble enregistre une commande : à la lecture, il n'en reste ensuite qu'un de choisi. Lu, non observé à l'écran.

## What Changes

- **Suppression** de la liste, et de `SetSelectionPool` et `GetSelectionPool` dans `Gizmo` et `TransformGizmoComponent`, sans `[Obsolete]` (**rupture d'API publique acceptée par l'auteur**).
- `Gizmo.SelectEntities` reçoit les objets à tester au moment du clic : sa signature publique change, puisqu'il n'a plus de liste à lire.
- Une entité qui entre ne touche plus la sélection. Une entité qui sort en retire seulement ce qui lui appartient.
- Redonner aux vues la sélection qu'elles ont déjà ne la réduit plus (question Q1).

**Hors périmètre :** quel objet un clic choisit (changement suivant) ; montrer plusieurs objets choisis dans la hiérarchie ou l'Inspector (D14 de la revue) ; l'index de visibilité.

## Capabilities

### New Capabilities

- `viewport-selection` : ce qui est choisi dans le viewport et ce qui peut le changer.

### Modified Capabilities

Aucune.

## Impact

- `GizmoTool/Gizmo.cs`, `CasaEngine.Editor` (`TransformGizmoComponent.cs`, `EditorViewportGizmoController.cs`, `WorldViewportPanel.cs`, une ligne de `GameEditor.cs`). Runtime et MGUI : aucun changement.
- `EditorWorldEditingService.GetSelectableComponents`, public, n'a plus d'appelant. Il reste : l'accord de l'auteur ne le nomme pas.

## Questions pour l'auteur

- **Q1.** Après avoir déplacé plusieurs objets ensemble, garder toute la sélection, au lieu d'un seul objet aujourd'hui ? **Conseil : oui.** Sinon une sélection multiple se perd à chaque commande, même sans la liste.

**Réponse de l'auteur (2026-12-31)** : oui, toute la sélection est gardée après une commande sur plusieurs objets. Plan approuvé.

## Documentation Impact

- **Engine** : aucun.
- **Editor** : `world-editing.md` (Selection).
- **Architecture** : `world-editing.md` (lignes 95, 100, 190, 221 et 222 environ).
- **Tutorials** : aucun.
- **ADR** : ADR-0591.
- **Screenshots** : aucun.
- **Examples** : aucun.
- **Documentation validation** : `python -I Tools/check_docs.py --strict` ; ligne S29 de `docs/documentation-coverage.md`.
