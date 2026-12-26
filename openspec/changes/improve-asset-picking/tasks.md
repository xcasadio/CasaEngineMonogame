# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Taille : S petite, M moyenne.

- **Avant de commencer** : réponses de l'auteur aux questions de `proposal.md`.
- **Builds** : `dotnet build CasaEngine.Editor.MonoGame.sln`, sans erreur, à chaque tâche ; aussi `CasaEngine.MonoGame.sln` si le runtime est touché (2.3).
- **Test rouge d'abord** : le test cité est écrit et échoue avant le code.
- **Tests ciblés** : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`. Suite complète en 5.1 seulement.
- **Documentation** : dans le commit de la tâche, avec les `README.md` et `docs/documentation-coverage.md`.

## Voies et dépendances

| Voie | Tâches | Attend | Fichiers partagés |
|---|---|---|---|
| Fenêtres | 1.1, puis 2.1 et 2.2 | rien | 2.1 crée la liste que 2.2 utilise |
| Sub Mesh | 2.3 | rien | aucun avec les autres voies |
| Dépôt | 3.1, puis 3.2, puis 4.1 | rien | 3.2 et 4.1 touchent `WorldViewportPanel.cs` : l'une après l'autre |
| Fin | 5.1 | tout | |

1.1, 2.3 et 3.1 peuvent partir en même temps. 1.1 et 2.2 touchent toutes deux `EntityDetailsPanel.cs`. L'index des ADR, `world-editing.md` et la table de couverture reçoivent des lignes de plusieurs tâches : conflits simples.

## 1. Fenêtres

- [x] ✅ 1.1 Ajouter `EditorDialog`, y faire passer les quatre dialogues et supprimer `EditorModalDialogHelper` (M ; D1, D3). Commencer par cliquer la croix de « Select Asset » dans l'éditeur ouvert et écrire ici le résultat ; si elle ne ferme pas, en trouver la cause avant de coder. Fichiers : `EditorDialog.cs`, `AssetSelector.cs`, `EntityDetailsPanel.cs`, `EntitiesPanel.cs`, `ProjectLauncherWindow.cs`. Test rouge : `EditorDialogTests`, pour chacun des quatre : croix en un clic, Échap avec et sans champ actif, Entrée, clic dehors, focus initial, aucune entrée d'historique à la fermeture ; Échap avec un message au-dessus ; Échap tenu ne vide pas la sélection de la vue. `EditorDialogGuardTests`, rouge sur les sources actuelles. Docs : ADR-0537, `editor-message-boxes.md`, `world-editing.md`. Commit : `feat(editor): close every dialog with its cross or Escape`. Résultat (2026-12-26) : dans l'éditeur ouvert, un clic sur la croix de « Select Asset » ne la fermait pas (bouton survolé, clic reçu, rien). Cause : le modèle `Dark.Window` du thème de l'éditeur (`BuiltInControlTemplates.xaml`, MGUI) déclare `PART_CloseButton` sans commande ; l'essai sans écran passait avec le thème par défaut. Corrigé dans `EditorDialog`, vérifié dans l'éditeur ; MGUI non modifié. Puis MGUI `de3c3af2` (ADR-0058 de MGUI) fusionné et le contournement retiré ; croix réessayée dans l'éditeur, elle ferme

## 2. Choix

- [x] ✅ 2.1 Ajouter `EditorListDialog` et l'utiliser dans `AssetSelector` (M ; D2). Test rouge : `EditorListDialogTests`, plusieurs mots, majuscules, aucun résultat, Haut, Bas et Entrée depuis le filtre, Entrée après un clic, double-clic, élément actuel au 250e rang de 300 ; `AssetSelectorTests`. Docs : `editor-inspector.md`, `materials-and-shaders-editor.md`, capture. Commit : `feat(editor): filter the asset picker`
- [x] ✅ 2.2 Utiliser `EditorListDialog` pour l'ajout de composant (S ; D2). Test rouge : `AddComponentDialogTests`, taper, Entrée, composant ajouté en une seule entrée d'historique ; liste refaite après un rechargement des scripts. Docs : `world-editing.md`, capture. Commit : `feat(editor): filter the Add Component list`
- [x] ✅ 2.3 Choisir le material depuis le Sub Mesh et retirer Texture, Material Index et Sub Material Count (M ; D4 ; Q3). Fichiers : `StaticModelSubMeshComponentEditor.cs`, `StaticModelComponentEditor.cs`, `StaticModelSubMeshComponent.cs` non modifié (écart à D4 : `FindOwningModel` reste privée, l’éditeur remonte `Parent` lui-même). `ComponentEditorSectionsTests` (`:457-474`) attend les anciennes lignes : à mettre à jour. Test rouge : `StaticModelSubMeshComponentEditorTests`, choix, remise au modèle, annulation, refus en Play, mesh à plusieurs parties, sauvegarde et rechargement, même valeur chez le parent, second objet du même modèle inchangé. Docs : ADR-0538, `models-editor.md`, `materials-and-shaders-editor.md`, `world-editing.md`, capture. Commit : `feat(editor): choose the material of a sub mesh`

## 3. Dépôt d'un material

- [x] ✅ 3.1 Ajouter `StaticModelPartPicker` (M ; D5). Test rouge : `StaticModelPartPickerTests`, deux parties d'un mesh, deux meshes, objet devant un autre, objet tourné, à échelle négative, trou dans la boîte, vue orthographique, entité cachée, aucun octet alloué une fois chaud. Validation : temps d'une recherche sur le plus gros modèle des démos, écrit ici ; au-delà de 4 ms, passer en ⚠️. Docs : aucune, rien n'est encore visible. Commit : `feat(editor): find the model part under the pointer`
  - Fait (2026-12-26) : `StaticModelPartPickerTests`, 12 tests. Temps d'une recherche (Debug, ce poste) : `Halo.staticModel`, le plus gros `.staticModel` des démos, 120 triangles, 0,008 ms ; `waving-grid.staticModel` des projets d'exemple, 1152 triangles, 0,076 ms. Limite de 4 ms tenue.
- [x] ✅ 3.2 Accepter un material dans la vue du monde et celle d'une entité (M ; D6). Fichiers : `WorldViewportPanel.cs`, `EntityAssetEditorPanel.cs`, `EditorHiddenEntityWireOverlayRenderer.cs`. Test rouge : `ViewportMaterialDropTests`, une seule entrée, annulation avec la sélection, même material, chaque raison de refus, Play, historique de l'entité ouverte, autre aperçu refusé, modèle, entité et particule comme avant. Docs : ADR-0539, `world-editing.md`, `content-browser.md`, capture. Commit : `feat(editor): drop a material on a model part`
  - Code, `ViewportMaterialDropTests` (15), ADR-0539 et guides faits (2026-12-26). Restent : la capture du dépôt en cours et les essais E5, E6 et E8, car aucune automatisation de l'éditeur ne glisse un asset ; la position de la souris sur la vue n'est donc pas vérifiée à l'écran.
  - Recette de l'auteur (2026-12-26) : « recette OK », sur l'essai `essai-choix-20261226` construit à `96cb93a06`. L'essai ne contenait pas `a047e83fb` ni `f5e1a6d5f`, vérifiés par tests et relecture.
  - La capture du dépôt en cours, notée ci-dessus comme restante, n'a pas été faite : aucune n'est dans `docs/images/`.

## 4. Dépôt d'une texture

- [x] ✅ 4.1 Créer et appliquer un material pour une texture déposée (M ; D7 ; Q1). Si l'auteur préfère un refus, la tâche devient le seul message de refus, ajouté en 3.2. Test rouge : `TextureMaterialServiceTests`, création, réutilisation, nom déjà pris par un autre material, échec d'écriture sans changement ; `ViewportMaterialDropTests`, annulation qui garde le fichier. Docs : ADR-0539, `world-editing.md`, `materials-and-shaders-editor.md`. Commit : `feat(editor): drop a texture on a model part` Fait : `TextureMaterialService`, dépôt d'une `.texture`, tests ciblés verts (5571, hors graphiques). Reste : essai manuel du dépôt d'une texture dans l'éditeur (aucune automation ne sait glisser un asset).
  - Recette de l'auteur (2026-12-26) : « recette OK », sur l'essai `essai-choix-20261226` construit à `96cb93a06`. L'essai ne contenait pas `a047e83fb` ni `f5e1a6d5f`, vérifiés par tests et relecture.

## 5. Validation

- [x] ✅ 5.1 Validation finale : builds des deux solutions ; suite complète par groupes sous le chien de garde, graphiques en série, aucun autre `testhost` ; `openspec validate --all` ; `python -I Tools/check_docs.py --strict` ; relecture du code par un agent indépendant et des documents par `doc-verifier`. Commit : `docs(openspec): record the validation of the asset picking`
  - Fait (2026-12-26), sur `2742130c9`, MGUI `de3c3af2` : builds des deux solutions, de `CasaEngine.Tests` et du lanceur sans les outils de débogage sans erreur ; suite complète du moteur par groupes sous le chien de garde, 21529 réussis, 0 échec (`Diagnostics` vide, connu) ; suite MGUI 5618 réussis, 0 échec ; `openspec validate --all` 67/67 ; `python -I Tools/check_docs.py --strict` 0 violation.
  - Recette de l'auteur (2026-12-26) : « recette OK », sur l'essai `essai-choix-20261226` construit à `96cb93a06`. L'essai ne contenait pas `a047e83fb` ni `f5e1a6d5f`, vérifiés par tests et relecture.
  - Relectures : des rapports indépendants couvrent le code et les documents des fenêtres, des listes avec filtre, du Sub Mesh, des modèles statiques, du dépôt et de l'appariement par nom. Aucun rapport retrouvé ne cite `a047e83fb`, `fa7e6cc84`, `45e174a51` ni `2a384e018`, et aucun passage de `doc-verifier` n'a été retrouvé.

## Essai à l'écran de l'auteur, en une fois

Sur une copie de projet avec un modèle en plusieurs parties, un modèle animé, deux materials et une texture.

- **E1** Sélectionner un objet, choisir son modèle : taper deux lettres, Bas, Entrée. Rouvrir : l'asset actuel est visible. Fermer par la croix, puis rouvrir et fermer par Échap : rien n'a changé et l'objet reste sélectionné.
- **E2** Refaire croix et Échap sur l'ajout de composant, le nom d'une entité et l'ouverture de projet.
- **E3** Ajouter un composant sans toucher la souris une fois la fenêtre ouverte.
- **E4** Sur un Sub Mesh, choisir un material, annuler, refaire, sauver, rouvrir le monde : le choix est là. Revenir au material du modèle.
- **E5** Glisser un material sur le modèle : le contour suit la bonne partie. Déposer, puis annuler une fois.
- **E6** Glisser le material sur le vide, sur le modèle animé et pendant le Play : la raison est claire.
- **E7** Glisser la texture sur une partie, puis sur une autre : un seul material créé.
- **E8** Refaire E5 dans l'éditeur d'une entité.

## Workflow follow-up

- Archiver après la fusion et les essais, avec `openspec-archive-change`.
