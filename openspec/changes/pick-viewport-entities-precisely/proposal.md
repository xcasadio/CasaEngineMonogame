# Proposal

## Why

Un clic dans le viewport choisit aujourd'hui par une boîte droite autour de la racine de chaque entité. Il manque des objets, en choisit d'autres à côté, et une pièce qui entoure la caméra cache tout ce qu'elle contient ([audit du 2026-12-31](../../../docs/audits/viewport-selection-audit.md), défauts V5 à V8 et V10).

### Décisions de l'auteur (2026-12-31)

| N° | Règle | Réponse |
|---|---|---|
| 3 | Clic précis ; une boîte qui contient la caméra est ignorée | Oui |
| 4 | Ctrl+clic retire un objet déjà choisi | **Non.** Le comportement actuel reste (V9) |
| 5 | Alt+clic retire seulement l'objet choisi le plus proche sous le pointeur, sans jamais ajouter | Oui |
| 6 | Recliquer au même endroit passe à l'objet derrière, comme Unity | Oui |

### Ce que l'on verra

- Un clic à côté d'une barre tournée, ou dans le trou d'un modèle, ne la choisit plus.
- Un maillage placé loin de la racine de son entité, ou sous un corps physique, se choisit en cliquant dessus.
- Depuis l'intérieur d'une pièce, on choisit les meubles, pas la pièce.
- Des clics répétés parcourent les objets empilés.
- Lumières, caméras, volumes, départs de joueur et entités vides restent cliquables.

### Faits relus dans le code (`1a6e47c4a`)

- Le choix est `Gizmo.PickObject` : boîte de monde de la racine, la plus proche gagne, et une boîte qui contient l'origine du rayon est à distance 0 (`Gizmo.cs:1007-1048`). Alt y retire des objets au fil du parcours, puis en ajoute un.
- L'ordre d'un clic : axe du gizmo, poignée de composant, icône de caméra ou de lumière, puis entités (`EditorViewportGizmoController.cs:623-650`).
- `StaticModelPartPicker` teste déjà les triangles des modèles statiques, faces cachées exclues, et `EditorDrawnBounds` la boîte des autres composants qui dessinent, boîte autour de la caméra ignorée ([ADR-0539](../../../docs/decisions/0539-a-material-dropped-in-a-viewport-goes-to-the-aimed-part.md)).
- Vue 3D : le clic agit au relâchement, si la souris a bougé de moins de 4 pixels (préférence « Click / drag threshold ») ; Ctrl ou Maj ajoute ; Alt n'est pas lu. Vues 2D : il agit à l'appui ; Ctrl ajoute, Alt retire (`EditorViewportGizmoInput.ReadSelection`).
- **Le viewport n'a pas de double-clic.** Celui qui cadre une entité est dans la hiérarchie (`GameEditor.cs:5661`).

## What Changes

- Le clic teste ce que l'entité dessine : triangles d'un modèle statique, boîtes des os d'un maillage animé, boîte des autres (tableau de `design.md`). Une entité qui ne dessine rien garde ses petites boîtes de repère.
- Une boîte qui contient l'origine du rayon est ignorée.
- Alt+clic, vues 2D : retire un objet, n'ajoute jamais.
- Clics répétés au même endroit : l'objet suivant derrière, puis retour au premier.
- `Gizmo.SelectEntities` et `Gizmo.PickObject` disparaissent : le choix quitte l'outil gizmo pour l'éditeur (**rupture d'API de `GizmoTools`**, suite de l'ADR-0591).

**Hors périmètre :** Ctrl+clic (refusé, point 4) ; Alt en vue 3D, où il fait tourner la caméra ; les pixels transparents d'un sprite et les cases vides d'une carte ; un rectangle de sélection ; choisir un sous-composant par un clic ; les vues d'aperçu, qui ont leur propre règle.

## Capabilities

### New Capabilities

Aucune.

### Modified Capabilities

- `viewport-selection` : exigences ajoutées sur l'objet qu'un clic choisit. La capacité vient de `remove-viewport-selection-pool`, à archiver avant ce changement.

## Impact

- `CasaEngine.Editor/Runtime` (nouveau `ViewportEntityPicker.cs`, nouveau `ViewportClickCycle.cs`, `EditorViewportGizmoController.cs`, `StaticModelPartPicker.cs`), `CasaEngine.EditorServices/EditorDrawnBounds.cs`, `GizmoTool/Gizmo.cs`. Runtime et MGUI : aucun changement. Aucun format touché.

## Questions pour l'auteur

- **Q1.** Après un premier clic au centre d'un objet, le gizmo apparaît sous la souris. Un second clic sur une de ses poignées la saisit et ne passe pas derrière. Garder cette priorité ? **Conseil : oui.** Sinon, un appui destiné à déplacer changerait la sélection ; il suffit de cliquer un peu à côté.

**Réponse de l'auteur (2026-12-31)** : oui, une poignée du gizmo garde la priorité. Plan approuvé.

## Documentation Impact

- **Engine** : aucun.
- **Editor** : `world-editing.md` (Selection), `viewport-camera-controls.md` (clic, Alt), `editor-2d-viewport.md` (Alt, limite D11 retirée).
- **Architecture** : `world-editing.md` (ordre du clic, règle de choix).
- **Tutorials** : `first-world-in-the-editor.md`, à relire ; pas de changement attendu.
- **ADR** : ADR-0592, qui inscrit aussi le refus du point 4.
- **Screenshots** : aucun, le clic ne change pas l'aspect de la vue.
- **Examples** : aucun.
- **Documentation validation** : `python -I Tools/check_docs.py --strict` ; ligne S29 de `docs/documentation-coverage.md`.
