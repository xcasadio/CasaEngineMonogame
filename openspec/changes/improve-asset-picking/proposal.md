# Proposal

## Why

Donner un material à un objet demande aujourd'hui trop de détours : le Sub Mesh montre son material sans laisser le changer, le viewport refuse un material déposé, et les longues listes n'ont pas de filtre. Les fenêtres de choix ne se ferment pas avec Échap.

Source : demandes de l'auteur du 2026-12-26.

### Ce que l'on pourra faire

- Choisir le material d'une partie de modèle depuis cette partie, comme on choisit un modèle.
- Glisser un material du Content Browser sur une partie d'un modèle, dans le viewport.
- Taper quelques lettres pour trouver un composant ou un asset, puis valider avec Entrée.
- Fermer toute fenêtre de choix par la croix ou par Échap, sans rien changer.

### Faits vérifiés dans le code (`79c51372d`)

**Sub Mesh.** Les lignes Material, Texture et Material Index affichent les données du modèle, en lecture seule (`CasaEngine.Editor/Controls/ComponentEditors/StaticModelSubMeshComponentEditor.cs:37-45`).

| Donnée | À quoi elle sert | Qui l'écrit |
|---|---|---|
| Material | Material par défaut de la partie, lu au chargement (`CasaEngine/Framework/Rendering/Models/StaticModelMaterialResolver.cs:21`) | import (`CasaEngine.EditorServices/EditorAssetImportService.cs:1013-1016`), document « Static model » |
| Texture | **Encore utile au rendu, en secours seulement** : sans material chargeable, le moteur fabrique un material simple avec elle (`StaticModelMaterialResolver.cs:26-28`, `:51-53`) | import (`EditorAssetImportService.cs:964-971`) |
| Material Index | **Jamais lu par le rendu** (`CasaEngine/Framework/Rendering/Models/StaticModelMesh.cs:39`, « kept for info »). Numéro du material dans le fichier importé, relu par le réimport (`EditorAssetImportService.Reimport.cs:1034`, `:1085`, `:1251`) | import (`CasaEngine.EditorServices/Import/RiggedModelToStaticModelConverter.cs:336`) |

- Le choix par objet existe déjà : catégorie « Materials », repliée, du Static Model parent. Il est gardé dans `StaticModelComponent.MaterialOverrides`, pas dans le Sub Mesh, qui est reconstruit à chaque chargement et jamais sauvé (`CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:1078`).

**Fenêtres.** Essais jetables sur le bureau MGUI sans écran, retirés ensuite :

- la croix ferme une fenêtre modale ordinaire ; Échap ne la ferme jamais, champ de texte actif ou non ;
- la fenêtre de nom d'une entité est ajoutée deux fois (`EditorModalDialogHelper.cs:21`, `EntitiesPanel.cs:939`) : **sa croix ne la ferme pas** au premier clic ;
- un clic dehors ne ferme rien ;
- un asset déjà choisi mais plus bas que la partie visible de la liste n'est pas présélectionné : `MGListBox.SelectedValue` rend alors une valeur vide.

**Dépôt.** Le viewport accepte `.staticModel`, `.entity` et `.particle` seulement (`CasaEngine.Editor/Controls/WorldViewportPanel.cs:1899-1904`). Il ne teste pas le Play au survol (`:1763`), et l'historique refuse ensuite sans message à l'écran (`CasaEngine.Editor/History/EditorHistoryService.cs:235-244`).

### Hypothèses, chacune vérifiée par une tâche

- L'auteur demande la croix pour la fenêtre de choix d'un modèle, où elle marche dans l'essai sans écran. Un défaut propre à l'éditeur réel n'est pas exclu : tâche 1.1.
- Chercher la partie sous la souris reste imperceptible sur les plus gros modèles : tâche 3.1.

## What Changes

- **Une seule sorte de fenêtre de dialogue** dans l'éditeur, avec croix, Échap, Entrée et focus initial ; un test refuse une fenêtre créée autrement.
- **Une seule liste avec filtre**, pour les assets et pour l'ajout de composant.
- **Sub Mesh** : la ligne Material devient un choix ; les lignes Texture et Material Index disparaissent de l'Inspector. Les données restent dans le modèle.
- **Dépôt d'un `.material`** sur une partie d'un Static Model, dans la vue du monde et celle d'une entité.
- **Dépôt d'une `.texture`** (question Q1) : un material est créé à partir d'elle, puis appliqué.
- **Suppression** de `EditorModalDialogHelper`, remplacé.

**Hors périmètre :** material choisi pour un modèle animé (rien ne le sauve aujourd'hui, Q2) ; dépôt de sprites, d'animations ou de tuiles ; dépôt sur la Hierarchy ; filtre dans les listes déroulantes (classe de script, par exemple) ; sélection au clic, qui continue de viser l'entité par sa boîte ; dialogues de fichiers de Windows.

## Capabilities

### New Capabilities

- `editor-dialogs` : comportement commun des fenêtres de dialogue de l'éditeur.
- `asset-picking` : listes avec filtre, et choix du material d'une partie de modèle.
- `viewport-material-drop` : dépôt d'un material ou d'une texture dans le viewport.

### Modified Capabilities

Aucune.

## Impact

- **Éditeur seulement** : `Controls/` (dialogues, `AssetSelector`, `EntityDetailsPanel`, `EntitiesPanel`, `WorldViewportPanel`, `EntityAssetEditorPanel`), `ProjectLauncher/`, `Runtime/`. Q1 ajoute un service dans `CasaEngine.EditorServices`.
- Runtime : une méthode privée de `StaticModelSubMeshComponent` devient `internal`, sans effet en jeu. MGUI, les formats de fichiers et les commandes distantes ne changent pas. Aucune dépendance.

## Documentation Impact

- **Engine** : aucun ; le rendu et les formats ne changent pas.
- **Editor** : `world-editing.md`, `models-editor.md`, `materials-and-shaders-editor.md`, `content-browser.md`, `editor-inspector.md`, `editor-message-boxes.md`.
- **Architecture** : aucun ; la règle des dialogues vit dans `editor-message-boxes.md` et son ADR.
- **Tutorials** : `materials.md`, seulement si une étape décrit le détour par le parent.
- **ADR** : 0537, 0538, 0539.
- **Screenshots** : fenêtre de choix avec filtre, Sub Mesh, dépôt en cours, dans `docs/images/editor/`.
- **Examples** : aucun nouveau ; essai sur une copie de projet.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, relecture par `doc-verifier`, lignes S12, S13, S29 et S31 de `docs/documentation-coverage.md`.

## Questions à l'auteur

Le plan suit le conseil ; une autre réponse change les tâches citées.

- **Q1 — Que faire d'une texture déposée sur un objet ?** Aucun composant ne garde une texture simple. Conseil : créer un material à côté de la texture et l'appliquer. Autre choix : refuser avec un message. Tâche 4.1.
- **Q2 — Les modèles animés doivent-ils aussi accepter un material ?** Aujourd'hui ce choix ne peut pas être sauvé (`SkinnedMeshComponent.cs:160-165`). Conseil : refuser avec un message maintenant, et en faire un chantier à part, car le format des entités change.
- **Q3 — Retirer Texture et Material Index du Sub Mesh ?** Conseil : oui. Tâche 2.3.
- **Q4 — Un clic hors de la fenêtre doit-il la fermer ?** Conseil : non, comme aujourd'hui, pour ne pas la perdre par erreur. Tâche 1.1.
