# Ordre d'exécution des quatre plans de la relecture du 2026-12-25

Quatre-vingt-une tâches, réparties en trois lots menés en même temps, un worktree et une branche par lot, puis une courte suite commune. Chaque tâche garde son texte et ses règles dans le `tasks.md` de son changement.

| Lettre | Changement |
|---|---|
| S | `fix-editor-file-safety` |
| C | `fix-runtime-core-audit-majors` |
| N | `fix-content-runtime-audit-majors` |
| U | `fix-editor-and-ui-audit-majors` |

## Avant de commencer

- `fix-audit-leftovers` est fini et fusionné : il touche `GameEditor`, `GameManager`, `RenderPipeline`, `AssetCatalog` et `AnimationClipPreviewPanel`.
- `remove-unused-ai-code` est fini et fusionné avant S 3.2 et U 6.1 (lot 2) et U 3.1 (lot 3). Le reste ne l'attend pas.

## Les trois lots

Dans un lot, suivre l'ordre des lignes. La sécurité des fichiers vient toujours en premier.

| Ordre | Lot 1 : éditeur, application, entrées (26 tâches) | Lot 2 : modèles, matériaux, 2D (26 tâches) | Lot 3 : imports, données, rendu (25 tâches) |
|---|---|---|---|
| 1 | **S 2.1 à 2.6**, Content Browser et écran ouvert | **S 3.1, 3.2**, réglages enregistrés | **S 1.1, 1.2**, imports |
| 2 | C 1.1 à 1.5, application et Play | U 6.1, voisinage des agents | N 7.1, import Tiled |
| 3 | U 4.1 à 4.6, éditeur | N 3.1 à 3.5, modèles | C 3.1 à 3.4, données |
| 4 | C 5.1, 5.2, entrées | N 5.1 à 5.3, 5.5 à 5.7, sprites | U 3.1, messages du monde |
| 5 | C 6.1, 6.2, physique | N 4.2 à 4.5, shaders | C 4.1 à 4.6, vues et ciel |
| 6 | C 7.1, création de projet | N 8.2, maillages statiques | C 2.1 à 2.4, rendu |
| 7 | U 1.1, 2.1, 2.2, cutscenes et dialogues | N 2.1 à 2.5, animation 2D | N 6.1 à 6.3, particules |
| 8 | U 8.1, projet d'exemple | N 1.1, 1.2, couches de fond | U 5.1 à 5.3, 7.1, interface et gizmo |

## Suite commune, après la réunion des trois lots

| Tâche | Pourquoi elle attend |
|---|---|
| S 3.3, champs de l'inspecteur | après S 3.2 (lot 2) ; partage `editor-remote-control.md` avec U 4.4 (lot 1) |
| N 4.1, matériau fautif | `GameEditor.cs` (lot 1) et `materials-and-shaders.md` (lot 2) |
| N 8.1, clip illisible | `GameEditor.cs` (lot 1) et `skeletal-animation.md` (lot 2) |
| N 5.4, champ manquant d'un sprite | après C 3.1 (lot 3) ; `sprites.md` (lot 2) |

Dans cet ordre, dans un seul worktree. Ensuite, une seule validation pour les quatre plans : S 4.1, C 8.1, N 9.1 et U 9.1 se font ensemble.

## Fichiers qui ont décidé la répartition

| Fichier | Tâches | Lot |
|---|---|---|
| `GameEditor.cs` | C 1.1, 1.3 ; U 4.1 à 4.5 ; N 4.1, 8.1 | 1, puis suite commune |
| `UIScreenPreviewPanel.cs`, `ui-screens-editor.md` | S 2.6 ; U 4.1, 4.3, 4.5 | 1 |
| `AnimatedSpriteComponent.cs` | N 2.1 à 2.5 | 2 |
| `AI/Navigation`, `ai-navigation.md` | S 3.2 ; U 6.1 | 2 |
| `StaticMeshRendererComponent.cs`, `models.md` | S 3.1 ; N 3.x, 4.4, 4.5, 8.2 | 2 |
| `World.cs` | C 3.2, 3.4 ; U 3.1 | 3 |
| `JsonHelper.cs` | C 3.1, dont dépendent C 4.2, 4.3 et N 5.4 | 3, puis suite commune |
| `EditorAssetImportServiceTests.cs`, `tilemaps-editor.md`, `docs/architecture/assets.md` | S 1.1, 1.2 ; N 7.1 ; C 3.1, 3.3 | 3 |

## Dépendances à respecter dans un lot

- Lot 1 : U 4.3 après S 2.6.
- Lot 2 : U 6.1 après S 3.2 ; N 4.4 après N 5.1 ; N 8.2 après les voies C et D de N.
- Lot 3 : N 7.1 après S 1.1 ; C 4.2 et 4.3 après C 3.1.

Entre les lots, aucune attente avant la réunion.

## Règles communes

- Seuls fichiers écrits par plusieurs lots : les quatre `tasks.md`, `docs/documentation-coverage.md` et l'index des ADR, sur des lignes distinctes. Le numéro d'une ADR se prend au moment du commit et se vérifie à la réunion.
- Si une tâche doit toucher un fichier d'un autre lot, elle s'arrête en ⚠️ et le dit.
- Tests ciblés seulement pendant les lots. Les tests graphiques ne tournent jamais dans deux worktrees à la fois. La suite complète tourne une fois, à la fin.
- Réunir les lots un par un : le lot 3 d'abord, puis le 2, puis le 1, avec un build des deux solutions après chacun.
- Fusionner dans `main` et pousser : seulement sur demande de l'auteur.

La répartition a été contrôlée sur les documents, les tests et les types cités par les quatre `tasks.md`, plus les fichiers des `design.md`. Un fichier non cité peut encore se révéler commun pendant le travail.
