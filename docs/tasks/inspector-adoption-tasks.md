# Plan agent IA — Adoption du contrôle Inspector par toutes les vues

Suite du plan [inspector-control-tasks.md](inspector-control-tasks.md), point ouvert O2. Il s'appuie sur l'analyse [inspector-control-analysis.md](../audits/inspector-control-analysis.md) (§2.2, §2.4) et sur [ADR-0308](../decisions/0308-the-editor-inspector-uses-the-mgui-inspector-control.md).
Les décisions D1 → D7 ci-dessous ont été arbitrées avec l'auteur le 2026-12-13 (plan approuvé le 2026-12-13, P1 = (b)) : **ce plan les applique, il ne les rediscute pas**.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Toute vue affichée dans le dock Inspector contextuel de l'éditeur présente ses propriétés dans `MGInspector` : catégories repliables, recherche, une colonne de libellés, bouton de réinitialisation. Toute modification faite depuis l'Inspector d'un document, ou par le contrôle à distance sur ce document, est une entrée de l'historique de l'éditeur : Ctrl+Z et Ctrl+Y l'annulent et la refont, quel que soit le document. Une propriété peut porter un message d'erreur, affiché sous sa ligne.

## État vérifié du dépôt (2026-12-13)

- Branche créée depuis `origin/main` (`e53cec11e`) : le `main` local avait 50 commits de retard. Les ADR publiées vont jusqu'à 0313 : ce chantier écrit **ADR-0315**.
- Sous-modules initialisés dans le worktree (`git submodule update --init MGUI NvgSharp`). MGUI est à `744e414b`, le commit de `origin/main`, égal à `origin/develop`, qui contient `38bc6a8e`, la fusion du chantier précédent. La branche MGUI `feature/inspector-row-errors` est créée à ce commit. Les ADR MGUI vont jusqu'à 0044 : ce chantier écrit **MGUI ADR-0045**. `MGUI/MGUI.Core/UI/Inspector/` contient bien `IInspectorProperty.cs`, `InspectorProperty.cs`, `InspectorRow.cs` et `MGInspector.cs`.
- 14 vues sont enregistrées dans le dock Inspector (`GameEditor.GetOrCreateInspectorContent`, `GameEditor.cs:1807` et suivantes) : World, UIScreen, Material, Entity, Sprite, Particle, TileMap, Animation2d, Cutscene, AssetPreview, StaticModel, AnimationClip, Texture, Sound.
- Déjà dans `MGInspector` : le matériau en entier et les composants des panneaux d'entité, à part les sections Physics, StaticModel et SubMesh, qui restent chacune une ligne libre (`ComponentEditorBase.AddSection`).
- Lignes faites à la main, sans contrôle commun :
  - World et Entity (`EntityDetailsPanel`) : script, environnement du monde (combos, couleurs, assets, nombres, cases, sous-grille des ombres), modes du monde, visibilité et politiques d'entité, politique effective en lecture seule.
  - Physics (simulation, type, gravité, couleur de debug, liste des fixtures avec position, rotation et forme), StaticModel (asset de modèle, matériaux par sous-maillage), SubMesh (5 valeurs en lecture seule).
  - UIScreen (`UIScreenInspectorPanel`) : nom, textes, cases, sélecteurs d'asset, une erreur sous chaque champ.
  - TileMap (`TileMapInspectorPanel`) : lecture seule.
  - Sprite : rectangle de texture, origine, liste de sockets, liste de collisions.
  - Particle : nom, liste d'émetteurs avec nombres, combos, plages `Vector2`, couleur, texture, éditeurs de courbe et de dégradé, bursts.
  - Sound : fichier audio, variations, nombres, priorité, exclusion, bus, cases, spatialisation, textes d'aide.
  - Animation2d : type d'animation, temps et type de l'événement sélectionné, propriétés de la partie sélectionnée.
  - Cutscene (`CutsceneDetailsPanel`) : propriétés de l'action par sorte (choix, nombre, case, enum, couleur, RGB, vecteur, texte), une erreur sous chaque ligne, un bouton d'effacement pour une valeur nullable ; rôles, validation, messages, état du mode Play.
  - AssetPreview : en-tête et lignes `libellé: valeur` en lecture seule, détails ajoutés par chaque aperçu.
  - StaticModel (document) : matériau par maillage et sous-maillage.
  - Texture : 5 choix d'échantillonneur.
  - AnimationClip : Loop, Apply Root Motion, curseurs Speed et Blend Weight.
- Historique, avant ce chantier :
  - Entrée d'historique : World, Entity, Material, Cutscene (`CutsceneAssetInspectorPanel.cs:878-895`), Animation2d (`ExecuteHistoryMutation`, `Animation2dAssetInspectorPanel.cs:3600`), UIScreen (`UICommandStack`, posé sur la pile `EditorHistoryContextKind.UIScreen`, `GameEditor.cs:2323`). Particle aussi : `ParticleAssetInspectorPanel.ApplyChange` (`:1075`) compare des instantanés sérialisés avant et après, n'ajoute rien s'ils sont égaux, et exécute un `EditorDelegateCommand`. La commande à distance passe par cet historique (`EditorRemoteParticleCommands.cs:146`), et le smoke d'automation fait annuler et refaire (`GameEditor.cs:10746-10750`).
  - Écriture directe et marque « modifié », sans historique :
    - Sprite : `SpriteAssetInspectorPanel.ApplyChange`, `:558`, bien que le panneau ait un contexte d'historique.
    - Sound : `SoundAssetInspectorPanel.ApplyChange`, `:373`, qui le dit dans sa documentation.
    - Texture : `TextureAssetDocumentPanel.TryApplySamplerEdit`.
    - StaticModel : `StaticModelAssetDocumentPanel.TryApplyMaterial`.
  - Câblage manquant pour annuler ces documents, côté `GameEditor`.
    - `EditorHistoryContext.FromDocument` n'a pas de cas Sound (`History/EditorHistoryContext.cs:22-35`) : le contexte actif d'un son est vide, et l'historique est désactivé (`GameEditor.cs:3791-3795`).
    - Le son n'a pas d'état « modifié » dans `_editorDirtyState` (`GameEditor.cs:7365-7367`).
    - L'état « modifié » d'un document vaut `_editorDirtyState.IsDirty(ctx) || panel.IsDirty` (`GameEditor.cs:7393-7399`). Un panneau qui garde son `SetDirty(true)` empêche donc l'annulation de revenir à l'état enregistré.
    - Fermer une Texture ou un StaticModel retire l'état « modifié » mais pas l'historique (`GameEditor.cs:5856`, `:5968`).
    - Sound, Texture et StaticModel n'effacent pas leur historique au rechargement, contrairement à Sprite et Particle (`GameEditor.cs:1004-1006`, `:1074-1076`).
    - `RefreshViewsAfterHistoryCommand` (`GameEditor.cs:2562-2589`) n'a aucun cas pour Sprite, Particle, Sound, Texture, StaticModel, Cutscene ni Animation2d.
  - Lecture seule, rien à annuler : TileMap, AssetPreview, SubMesh.
- `EditorHistoryContextKind` a Sprite, Particle, Texture, StaticModel, AnimationClip et TileMap, mais pas Sound.
- API MGUI disponible (`MGUI.Core/UI/Inspector/`) :
  - Le bâtisseur `Category`, `Group`, `Property`, `CustomRow`, `Header`.
  - `InspectorProperty<T>` par délégués : lecture seule sans setter, valeur par défaut, clé d'éditeur, métadonnées.
  - Les éditeurs MGUI : bool, nombres, texte, enum, couleur, vecteurs, texte en lecture seule.
  - Les éditeurs de l'éditeur : asset et couleur (`EditorInspectorOptions`), curseur, choix et texture du matériau (`MaterialInspectorEditors`).
  - Aucun message d'erreur par propriété.
- Tests existants des vues touchées :
  - Entité : `EntityDetailsInspectorTests`, `EntityDetailsDefaultPawnRowTests`, `EntityDetailsGameModeRowsTests`, `EntityDetailsScriptRowTests`.
  - Cutscene : `CutsceneDetailsPanelTests`, `CutsceneAssetInspectorPanelTests`.
  - Son : `SoundAssetInspectorPanelTests`.
  - UIScreen : `UIScreenImageSourcePickerTests`.
  - Contrôle à distance : `Editor/Remote/*`.
  - Aucun test de panneau pour Sprite, Particle, Animation2d, TileMap, AnimationClip, Texture, StaticModel, ni pour les éditeurs de composant Physics, StaticModel et SubMesh.
- Checkout principal : MGUI sur la branche de l'auteur `fix/deferred-keyboard-focus`, fichiers non suivis de l'auteur. Ce chantier ne travaille que dans le worktree `D:/development/repo/CasaEngineMonogame-inspector-adoption`.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Les 14 vues du dock Inspector passent à `MGInspector` (demande de l'auteur du 2026-12-13). En-têtes de document (titre, chemin source, état) et barres Save / Reload restent au-dessus du contrôle, comme dans l'inspecteur de matériau. |
| D2 | Annulation unifiée (réponse de l'auteur du 2026-12-13, « toutes les visualisations puissent faire redo/undo ») : chaque valeur validée depuis l'Inspector d'un document est une entrée de l'historique de l'éditeur, dans le contexte de ce document. Une valeur inchangée n'ajoute rien. Annuler ou refaire remet l'asset, la marque « modifié » et l'aperçu dans l'état voulu. Ajouter, retirer ou réordonner un élément d'une liste est une entrée. Les commandes du contrôle à distance qui écrivent dans ces documents passent par le même chemin. |
| D3 | Erreur par propriété dans MGUI (réponse de l'auteur du 2026-12-13) : une propriété peut exposer un message d'erreur, que `MGInspector` affiche sous sa ligne, dans la couleur d'erreur du thème, et qui est relu avec les valeurs. MGUI ADR-0045. |
| D4 | Ce qui n'est pas une propriété reste un élément de l'hôte dans une ligne libre (`CustomRow`) de sa catégorie. Exemples : éditeurs de courbe et de dégradé, boutons d'ajout et de retrait, rôles de cutscene, messages de validation, textes d'aide. Chaque élément d'une liste (socket, collision, émetteur, fixture, variation, rôle) est un groupe repliable portant ses propriétés. |
| D5 | Une information affichée sans être éditable est une propriété en lecture seule, montrée par l'éditeur de texte en lecture seule. Cela vaut pour TileMap, AssetPreview, SubMesh, la politique effective et l'état du mode Play. |
| D6 | Le curseur de l'inspecteur de matériau devient un éditeur de l'éditeur, choisi par une clé, et utilisable par toute propriété qui porte une plage. Il sert à AnimationClip et ne change pas le comportement du matériau. Le curseur MGUI générique d'O12 reste hors chantier. |
| D7 | Réglages de lecture d'un aperçu, qui ne sont pas des données de l'asset et ne sont pas enregistrés : AnimationClip Loop, Apply Root Motion, Speed et Blend Weight. Réponse de l'auteur à l'approbation (2026-12-13, P1 = (b)) : ils passent à `MGInspector` **avec** une entrée d'historique par valeur validée, dans le contexte `AnimationClip` du document. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/inspector-adoption`** dans le worktree `D:/development/repo/CasaEngineMonogame-inspector-adoption`, créée depuis `origin/main` `e53cec11e`. MGUI : branche `feature/inspector-row-errors` créée à `744e414b` (`origin/develop`), dans le sous-module de ce worktree. Ne jamais committer sur `main` ni sur `develop`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Une tâche MGUI committe d'abord dans le sous-module, puis la référence du sous-module avec la tâche CasaEngine.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier ou toute règle utilisée existe dans le dépôt, ou vient d'une réponse de l'auteur. Sinon, passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Comportement gardé** : une vue migrée garde ses validations, ses bornes, ses rafraîchissements d'aperçu, ses commandes à distance et son format d'asset. Toute différence voulue est écrite dans la note de validation de la tâche.
- **Build** `dotnet build CasaEngine.Editor.MonoGame.sln` obligatoire avant ✅. **Tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (filtre de la vue, puis suite complète en fin de phase). Les tests MGUI se lancent avec `dotnet test MGUI/MGUI.Tests/MGUI.Tests.csproj`.
- Avant un build, n'arrêter que l'éditeur lancé par l'agent, par son PID. Ne pas lancer SampleProject (voir les pièges d'automation de l'éditeur).
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds. Le rafraîchissement des valeurs par frame passe par `MGInspector.RefreshValues`, sans allocation quand rien ne change. Le runtime ne dépend pas de l'éditeur. Aucun format d'asset n'est changé.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.Editor.MonoGame.sln` et `dotnet build CasaEngine.MonoGame.sln` : 0 erreur.
- `dotnet test MGUI/MGUI.Tests/MGUI.Tests.csproj` : tout vert.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout vert. Tests connus pour échouer de façon intermittente sous charge : les mesures d'allocation WalkMesh et la temporisation audio ; ils doivent passer quand on les relance seuls.
- `bash Tools/check-docs.sh --strict` : 0 violation.
- Adoption, vue par vue : chaque vue a un test qui construit son contenu d'Inspector et vérifie qu'il contient un `MGInspector` avec les catégories attendues, et aucune ligne de propriété faite à la main hors des lignes libres de D4. Ce test échoue tant que la vue n'est pas migrée.

  | Vue enregistrée (`GameEditor.cs:1807`) | Tâche | Test d'adoption |
  |---|---|---|
  | World | T2.1 | `EntityDetailsInspectorTests` (étendu) |
  | Entity | T2.1, T2.2 | `EntityDetailsInspectorTests` (étendu) |
  | Material | fait | `MaterialInspectorPanelTests` |
  | UIScreen | T1.10 | `UIScreenInspectorPanelInspectorTests` (nouveau) |
  | Sprite | T1.6 | `SpriteAssetInspectorPanelTests` (nouveau) |
  | Particle | T1.7 | `ParticleAssetInspectorPanelTests` (nouveau) |
  | TileMap | T1.1 | `TileMapInspectorPanelTests` (nouveau) |
  | Animation2d | T1.8 | `Animation2dInspectorPanelTests` (nouveau) |
  | Cutscene | T1.9 | `CutsceneDetailsPanelTests` (étendu) |
  | AssetPreview | T1.1 | `AssetPreviewInspectorTests` (nouveau) |
  | StaticModel | T1.3 | `StaticModelAssetDocumentPanelTests` (nouveau) |
  | AnimationClip | T1.4 | `AnimationClipPreviewPanelTests` (nouveau) |
  | Texture | T1.2 | `TextureAssetDocumentPanelTests` (nouveau) |
  | Sound | T1.5 | `SoundAssetInspectorPanelTests` (étendu) |

- Annulation au niveau de l'éditeur : smoke `--document-undo-smoke` de T0.4 sur Sound, Texture, StaticModel et Sprite, avec les lignes de diagnostic attendues de T0.4.
- Vérification indépendante (`verifier`) de la phase 2 avant la recette.
- Recette de l'auteur : chaque vue s'ouvre, une valeur se modifie, Ctrl+Z l'annule, Ctrl+Y la refait, la marque « modifié » suit, et l'enregistrement écrit le même fichier qu'avant.

---

## Phase 0 — Fondations

### ✅ T0.1 — ADR et plan

- Objectif : enregistrer D1 à D7 dans ADR-0315, qui cite ADR-0307 et ADR-0308, et inscrire ce plan dans l'index.
- Fichiers : `docs/decisions/0315-every-inspector-view-uses-the-inspector-control-and-the-editor-history.md`, `docs/decisions/README.md`, `docs/tasks/README.md`, ce plan.
- Validation : `bash Tools/check-docs.sh --strict` donne 0 violation.
- Commit : `docs(editor): plan the inspector control adoption by every inspector view`
- Note de validation (2026-12-13) : ADR-0315 écrite et indexée, plan inscrit dans `docs/tasks/README.md`, P1 = (b) reporté dans D7.

### ✅ T0.2 — Erreur par propriété dans MGUI

- Objectif : D3.
- Étape préalable faite à l'écriture du plan : sous-modules initialisés, MGUI à `744e414b`, branche `feature/inspector-row-errors` créée. Build de référence de la branche propre (2026-12-13) : `dotnet build CasaEngine.Editor.MonoGame.sln` réussi, code de sortie 0.
- Fichiers (MGUI) : `IInspectorProperty.cs` (membre par défaut `string ErrorMessage => null`), `InspectorProperty.cs` (`WithErrorMessage(Func<string>)`), `InspectorRow.cs` et `MGInspector.cs` (texte sous la ligne, relu par `RefreshValues` ; un changement de présence invalide la mesure), thème (couleur d'erreur, Dark et Light), `Docs/controls-architecture.md`, `Docs/decisions/0045-*.md` et son index, `MGUI.Tests` (nouveau `InspectorErrorMessageTests`).
- Étapes :
  1. Écrire les tests : l'erreur apparaît et disparaît avec la valeur ; une propriété sans erreur ne change pas de hauteur ; aucune allocation par `RefreshValues` quand rien ne change ; la recherche garde la ligne d'erreur avec sa propriété.
  2. Implémenter, mettre à jour la doc et l'ADR.
- Validation : suite MGUI verte ; build de l'éditeur.
- Commit : MGUI `feat(inspector): show an error message under a property`, puis CasaEngine `chore(mgui): bump to the inspector error message`.
- Note de validation (2026-12-13) :
  - MGUI `780645c4`. La ligne d'erreur est dans la colonne des valeurs, sous le libellé et l'éditeur, entre le séparateur et la colonne de réinitialisation. Elle passe à la ligne et ne s'affiche que pour une ligne de propriété.
  - Couleur de thème `PropertyGrid.InspectorErrorColor`, posée dans Dark, Dark_Blue et Light_Gray. MGUI n'avait pas de couleur de texte d'erreur à réutiliser.
  - Chaque ligne de propriété enveloppe maintenant sa ligne de mise en page dans une pile verticale, avec une hauteur minimale de 22 px.
  - 7 tests `InspectorErrorMessageTests` ; suite MGUI 5375/5375 ; build de l'éditeur sans erreur.

### ✅ T0.3 — Câblage de l'historique et de l'état « modifié » des documents

- Objectif : que Ctrl+Z atteigne chaque document de l'Inspector et que la marque « modifié » suive l'annulation (D2). La tâche corrige les manques relevés dans « État vérifié ».
- Fichiers : `CasaEngine.Editor/History/EditorHistoryContextKind.cs` (`Sound` en fin d'énumération), `History/EditorHistoryContext.cs` (cas Sound), `GameEditor.cs` (état « modifié » du son par `_editorDirtyState` avec `MarkSaved` à l'enregistrement et au rechargement ; `Remove` de l'historique à la fermeture et `Clear` au rechargement pour Sound, Texture et StaticModel ; cas de `RefreshViewsAfterHistoryCommand` pour Sprite, Particle, Sound, Texture, StaticModel, Cutscene et Animation2d quand l'Inspector doit être relu), tests.
- Étapes :
  1. Lire comment Sprite et Particle font déjà ce câblage (`GameEditor.cs:1004-1006`, `:1074-1076`), puis l'appliquer à Sound, Texture et StaticModel de la même façon.
  2. Règle : une écriture qui passe par l'historique ne met plus la marque locale du panneau. La marque locale ne reste que pour ce qui n'est pas dans l'historique (fichier absent, erreur de chargement), et chaque exception est notée.
- Validation : build ; tests existants des documents verts. La preuve au niveau de l'éditeur est le smoke `--document-undo-smoke` de T0.4 : T0.3 reste 🧪 jusqu'à ce qu'il passe, puis passe ✅ dans le commit de T0.4.
- Commit : `fix(editor): route sound, texture and static model documents through the editor history`
- Note de validation (2026-12-13) :
  - Fait : `EditorHistoryContextKind.Sound` (en fin d'énumération) et son cas dans `FromDocument` ; état « modifié » du son par `_editorDirtyState` (`IsSoundDocumentModified(panelId, panel)`, `MarkSaved` à l'enregistrement, y compris par le contrôle à distance) ; `Remove` de l'historique à la fermeture pour Sound, Texture et StaticModel ; `Clear` de l'historique aux deux rechargements d'automatisation de Texture et StaticModel (`ReloadRestoredAutomationAsset`) ; titre de l'onglet du son suivi par l'historique.
  - `RefreshViewsAfterHistoryCommand` : aucun cas ajouté. Les commandes de T0.4 relisent elles-mêmes l'Inspector et l'aperçu de leur panneau dans `Undo` et `Execute` (patron de Particle), et le titre suit déjà `DirtyStateChanged`.
  - La règle « une écriture qui passe par l'historique ne met plus la marque locale » et la pose du contexte sur les panneaux (`SetHistoryContextId`) sont dans T0.4 : sans elles aucun panneau n'écrit encore dans l'historique, donc rien n'est observable avant le smoke. Le `Clear` du bouton Reload des panneaux est aussi dans T0.4.
  - Test mis à jour : `AssetDocumentHistoryContextTests` (le son a maintenant un contexte). Build de `CasaEngine.Editor.MonoGame.sln` sans erreur.
  - Preuve au niveau de l'éditeur : le smoke `--document-undo-smoke` de T0.4 passe pour les 4 sortes (voir la note de T0.4). T0.3 passe ✅ dans le commit de T0.4.

### ✅ T0.4 — Briques communes de l'éditeur

- Objectif : les pièces que chaque vue réutilise, pour ne pas écrire une solution par vue.
- Fichiers : `CasaEngine.Editor/Inspector/` :
  - `DocumentInspectorHistory` : exécute une modification d'un document comme une entrée d'historique dans son contexte. Elle reprend le patron d'instantanés de `ParticleAssetInspectorPanel.ApplyChange` (`:1075`) : instantané sérialisé avant et après, aucune entrée s'ils sont égaux, `EditorDelegateCommand` qui remet l'instantané. Elle accepte aussi une valeur avant et après quand l'instantané coûte trop. Particle et Animation2d gardent leur chemin actuel ; les adapter n'est fait que si la tâche de la vue le rend plus simple. La marque « modifié » et l'aperçu suivent à l'annulation.
  - L'éditeur de curseur, sorti de `MaterialInspectorEditors` et enregistré par clé dans `EditorInspectorOptions` (D6).
  - Tests dans `CasaEngine.Tests/Editor/Inspector/`.
- Validation :
  - Tests du nouveau code : une seule entrée, aucune entrée si rien ne change, annuler puis refaire.
  - Preuve au niveau de l'éditeur : un smoke d'automation `--document-undo-smoke`, sur le modèle de `--particle-undo-redo-smoke` (`EditorAutomationOptions.cs:258`, `GameEditor.cs:10728-10756`). `RemoteTestHost` ne convient pas : c'est un hôte factice, sans document, sans historique et sans `GameEditor`.
    - Fichiers en plus : `CasaEngine.Editor/EditorAutomationOptions.cs` (drapeau) et `CasaEngine.Editor/GameEditor.cs` (ou un fichier partiel `GameEditor.DocumentUndoSmoke.cs`).
    - Fonctionnement :
      - Le smoke agit sur le document ouvert par l'option existante `--open-asset`, dans le projet donné par `--project`.
      - Il fait une modification fixe par sorte, par `DocumentInspectorHistory` : volume du son +0,1 (−0,1 au maximum) ; filtre de la texture changé ; matériau du maillage 0 du static model mis au premier matériau du catalogue puis remis ; origine X du sprite +1.
      - Il enchaîne : modification, `Undo`, `Redo`, enregistrement pour le son seulement, modification, rechargement depuis le disque, fermeture.
      - Il écrit une ligne de diagnostic par étape dans `--diagnostics-out`.
    - Entrées :
      - Copies jetables, dans le scratchpad de la session, de `Projects/PixelUiSample` (`Audio/cursor_move.sound`, `Cursor/cursor.texture`, `Cursor/cursor-body.sprite`) et de `Projects/PerspectiveCameraSample` (`Models/box.staticModel`).
      - Une exécution de l'éditeur par asset, jamais SampleProject.
      - Si le monde de départ bloque l'automation (piège connu d'un monde sans entité), la note de la tâche dit quel monde a été ouvert à la place.
    - Résultat attendu, pour chacune des 4 sortes, ces lignes dans le fichier de diagnostics :
      - `[Automation] Document undo smoke kind=<Sound|Texture|StaticModel|Sprite> step=edit dirty=True`
      - `step=undo restored=True dirty=False`
      - `step=redo dirty=True`
      - pour Sound seulement, `step=save dirty=False`
      - `step=reload undo=False dirty=False`
      - `step=close context=False`
      - Toute autre valeur est un échec.
  - Tests matériau inchangés et verts ; build.
- Commit : `feat(editor): add shared pieces for document inspectors`
- Note de validation (2026-12-13) :
  - Pièces : `DocumentInspectorHistory` (formes instantané et valeur avant / après ; résultat `Recorded`, `Unchanged` ou `Untracked` ; `Clear`, `MarkSaved`), `EditorSliderValueEditor<T>` enregistré sous `EditorInspectorOptions.SliderEditorKey` (`"slider"`, float et int ; le matériau l'utilise, comportement inchangé), `EditorAssetWriterService.TrySerializeAsset` (API publique additive : l'éditeur ne peut pas appeler le sérialiseur interne pour prendre ses instantanés).
  - Panneaux routés : Sound (`ApplyChange`, ajout et retrait de variation, tous les champs ; instantané du fichier plus les variations vides, que le fichier n'écrit pas), Texture (`TryApplySamplerEdit`, forme valeur), StaticModel (`TryApplyMaterial`, forme valeur), Sprite (`ApplyChange`, instantané). Chacun reçoit `SetHistoryContextId` ; sans contexte (tests, usage isolé) l'ancien comportement reste : la marque du panneau. `ReloadFromDisk` efface l'historique du document ; celui du Sprite refuse toujours de recharger un document modifié, sauf `ReloadFromDisk(discardChanges: true)` (utilisé par le smoke). Les lignes d'interface sont inchangées.
  - Effet voulu : une valeur inchangée ne marque plus le panneau modifié (D2). Pendant une session Play, l'historique est suspendu : le changement est fait et le panneau se marque lui-même (`Untracked`).
  - Tests : suite complète 11905 réussis, 1 échec connu d'horloge audio (`OpenAlCallbackDeviceLossTests`), vert une fois relancé seul ; filtre Inspector, Material, Sound, Particle, Remote, History, Sprite, Texture, StaticModel : 2429/2429. 11 tests `DocumentInspectorHistoryTests` (dont la clé du curseur), 4 tests d'historique ajoutés à `SoundAssetInspectorPanelTests`. Deux tests existants adaptés : `AssetDocumentHistoryContextTests` (T0.3) et `MaterialInspectorPanelTests` (le type de l'éditeur curseur s'appelle `EditorSliderValueEditor`).
  - Smoke `--document-undo-smoke` (fichier `GameEditor.DocumentUndoSmoke.cs`, drapeau dans `EditorAutomationOptions.cs`), sur des copies jetables des projets, un lancement par asset, code de sortie 0. Mondes de départ : `TitleWorld.world` (PixelUiSample) et `CameraWorld.world` (PerspectiveCameraSample), aucun blocage d'automatisation. Lignes obtenues, toutes en niveau Info :
    - Sound : `edit dirty=True`, `undo restored=True dirty=False`, `redo dirty=True`, `save dirty=False`, `reload undo=False dirty=False`, `close context=False`.
    - Texture, StaticModel, Sprite : les mêmes sans `save`.
  - Écarts de l'asset par rapport au texte du plan, pour que l'édition change vraiment quelque chose : (1) le volume de `cursor_move.sound` vaut déjà 1, le maximum : +0,1 est borné, donc le smoke fait +0,1, ou −0,1 quand il dépasserait 1 ; (2) le maillage 0 de `box.staticModel` n'a aucun matériau : le smoke le règle sur le premier matériau du catalogue (`box-material`), puis la seconde modification le remet à son état d'origine ; (3) le filtre de la texture passe de `Point` à `Linear`.

## Phase 1 — Vues des assets

Pour chaque tâche : le contenu de l'Inspector est construit avec `InspectorBuilder` et affiché dans un `MGInspector`, avec la recherche et l'état replié sous la clé `<sorte>`. Les écritures passent par `DocumentInspectorHistory` (D2). Les tests du panneau couvrent l'affichage, une écriture, l'annulation et la reprise, et la commande à distance quand elle existe. Les éléments qui ne sont pas des propriétés suivent D4.

### ✅ T1.1 — TileMap et AssetPreview (lecture seule)

- Fichiers : `TileMapInspectorPanel.cs`, `AssetPreviewPanel.cs` (`CreateInspectorContent`, détails ajoutés par les aperçus), tests nouveaux.
- Validation : tests du panneau ; build ; ouverture d'un `.tilemap` et d'un `.glb` dans l'éditeur.
- Commit : `refactor(editor): show the tile map and asset preview details in the inspector control`
- Note de validation (2026-12-13) :
  - Pièce commune ajoutée : `DocumentInspectorSettings` (`Attach` pose l'état replié et la largeur de la colonne des libellés d'une clé, `RememberLabelColumnWidth` retient la largeur). Elle utilise les réglages partagés du projet, qui sont ceux d'`EntityDetailsPanel` (nouvelle méthode statique `GetSharedInspectorSettings`, extraite de `GetInspectorSettings`) : un seul objet écrit `.casaeditor/inspector.editor.json`, `EntityDetailsPanel.Update` l'enregistre. Clés : `tilemap`, `assetpreview`, `texture`, `staticmodel`, `animationclip`.
  - TileMap : `TileMapInspectorPanel` affiche catégories « Tile map » et « Selected Layer » en propriétés en lecture seule ; une note au-dessus dit « No TileMap layer selected. » ou « Select a layer in Hierarchy. ». Les comptes sont lus à chaque reconstruction (`LayersChanged`, `SelectedLayerChanged`), comme avant. La construction passe par `Show(...)` (interne) pour que le test n'ait pas besoin d'un `TileMapEditorPanel` (GPU).
  - AssetPreview : pour les sortes affichées dans l'Inspector, en-tête au-dessus, puis catégories « File » (lignes lues, statut) et « Details » (page de police, faces du cube, échantillon de texte en ligne libre). Le statut se relit par `RefreshValues` ; l'arbre est reconstruit à la fin de `CreateContent` (les détails y sont ajoutés). Les sortes dont les détails restent dans l'onglet (audio exclu : texte, binaire, maillage de collision) gardent leurs lignes dans l'onglet et une note dans l'Inspector.
  - Tests : `TileMapInspectorPanelTests` (3), `AssetPreviewInspectorTests` (2), assistant `InspectorAdoptionAssert`. Build de `CasaEngine.Editor.MonoGame.sln` sans erreur.
  - Reste (🧪) : ouvrir un `.tilemap` et un `.glb` dans l'éditeur et vérifier à l'œil l'affichage de l'Inspector (non fait : l'agent ne peut pas juger le rendu).
  - Clos le 2026-12-13 avec T2.4 : l'auteur a demandé la fusion après avoir lancé l'éditeur de la branche.

### ✅ T1.2 — Texture

- Fichiers : `TextureAssetDocumentPanel.cs` (choix d'échantillonneur en propriétés à options, avec historique), tests nouveaux.
- Commit : `refactor(editor): show the texture inspector in the inspector control with undo`
- Note de validation (2026-12-13) :
  - En-tête, source, statut et barre Save / Reload restent au-dessus. Dans le `MGInspector` (clé `texture`) : catégorie « Image » (fichier image, lecture seule) et « Sampler » : Filter, Address U, V, W en énumérations (liste déroulante par défaut de MGUI) et Max anisotropy en nombre borné 1 à 16 (c'était une liste de 16 textes). Chaque écriture appelle `TryApplySamplerEdit`, donc l'entrée d'historique de T0.4 ; le même texte ne crée rien. L'annulation reconstruit l'arbre. `LoadAsset` valide le texte en cours de saisie avant de changer de document. `CreateChoiceRow` et les anciens champs sont supprimés.
  - Tests : `TextureAssetDocumentPanelTests` (4 : contenu et absence de ligne faite à la main, écriture + annulation + reprise, valeur identique, anisotropie). Smoke `--document-undo-smoke` Texture sur la copie jetable de `PixelUiSample` : `edit dirty=True`, `undo restored=True dirty=False`, `redo dirty=True`, `reload undo=False dirty=False`, `close context=False`. `--set-texture-sampler texture_filter=Anisotropic` : « Updated texture sampler … (saved file: texture_filter=Anisotropic) ».

### ✅ T1.3 — StaticModel (document)

- Fichiers : `StaticModelAssetDocumentPanel.cs` (un groupe par maillage, matériau en propriété d'asset avec « None » = réinitialisation, avec historique), tests nouveaux.
- Commit : `refactor(editor): show the static model inspector in the inspector control with undo`
- Note de validation (2026-12-13) :
  - Dans le `MGInspector` (clé `staticmodel`) : catégorie « Meshes », un groupe par maillage (sommets et indices en lecture seule, matériau), un sous-groupe par sous-maillage (primitives en lecture seule, matériau). Le matériau est une propriété d'asset avec une clé d'éditeur propre (`static-model-material`, sélecteur d'asset réduit aux assets `material`, sur `EditorAssetValueEditor`) ; la réinitialisation vaut « None » (`Guid.Empty`). Chaque écriture appelle `TryApplyMaterial` (historique de T0.4). Les lignes faites à la main (`CreateMaterialRow`, bouton « None », texte de l'identifiant) sont supprimées : l'identifiant brut n'est plus affiché, le sélecteur montre le nom de l'asset.
  - Tests : `StaticModelAssetDocumentPanelTests` (4 : contenu, écriture + annulation + reprise, réinitialisation annulable, même matériau). Smoke `--document-undo-smoke` StaticModel sur la copie jetable de `PerspectiveCameraSample` : les 5 lignes attendues sans `save`. `--set-static-model-material 0=<box-material>` : « Updated static model material … (saved file: mesh 0 material_asset_id=…) ».

### ✅ T1.4 — AnimationClip

- Fichiers : `AnimationClipPreviewPanel.cs` (cases et curseurs, avec historique dans le contexte `AnimationClip`, D7), `GameEditor.cs` si `RefreshViewsAfterHistoryCommand` doit relire l'aperçu, tests nouveaux.
- Commit : `refactor(editor): show the animation clip options in the inspector control`
- Note de validation (2026-12-13) :
  - Titre, source, statut et métriques restent au-dessus. Dans le `MGInspector` (clé `animationclip`), catégorie « Playback » : Loop et Apply Root Motion (cases), Speed (curseur 0,1 à 2,5) et Blend Weight (curseur 0 à 1, actif seulement en mode Blend avec un second clip) ; curseurs par la clé `"slider"` de D6, réinitialisation à 1 / 0,5 / vrai / faux. Les cases, curseurs et `SynchronizeControlsFromState` sont supprimés.
  - D7 / P1 = (b) : chaque valeur validée passe par `DocumentInspectorHistory` (forme valeur, contexte `AnimationClip` du document). `GameEditor` pose maintenant `SetHistoryContextId(panelId)` à la création du panneau (il n'était pas câblé). Annuler ou refaire remet la valeur, applique la configuration de lecture (l'aperçu suit) et relit l'Inspector par `RefreshValues` ; `RefreshViewsAfterHistoryCommand` n'a pas besoin de cas. `LoadAsset` remet les valeurs par défaut et efface l'historique du document.
  - Écarts connus : (1) un curseur écrit à chaque déplacement, donc une entrée d'historique par valeur intermédiaire pendant un glissement (comme le matériau ; pas de fusion d'entrées dans `EditorHistoryService`) ; (2) ces réglages ne sont pas enregistrés : l'état « modifié » du contexte `AnimationClip` change mais aucun titre ni invite de fermeture ne le lit (le titre de l'onglet n'est pas décoré, comme avant).
  - Tests : `AnimationClipPreviewPanelTests` (3 : contenu, un réglage = une entrée avec annulation et reprise des 4 réglages, valeur identique), sans clip ni runtime. Non exercé dans l'éditeur : aucun `.skeletonAnim` n'est dans les copies jetables, la lecture réelle n'a pas été lancée.

### ✅ T1.5 — Sound

- Fichiers : `SoundAssetInspectorPanel.cs` (le fichier audio et les variations en groupes, le bus en choix, les enums, les nombres, les textes d'aide en lignes libres ; `ApplyChange` et les écritures à distance avec historique), `SoundAssetInspectorPanelTests`, tests à distance du son.
- Commit : `refactor(editor): show the sound inspector in the inspector control with undo`
- Note de validation (2026-12-13) :
  - Titre, source, statut, Save / Reload et l'aperçu restent comme avant. Dans le `MGInspector` (clé `sound`) : « Audio » (groupe « Audio file » ; groupe « Variations » avec un groupe par variation portant son fichier et sa ligne libre Remove, puis la ligne libre Add), « Mix » (volume, pitch, groupes de plages de variation, priorité, groupe d'exclusion, fondu, textes d'aide en lignes libres), « Playback » (Looped, Streaming, Bus), « Spatial » (mode, modèle de distance, distances, rolloff, Doppler, textes d'aide). Bornes, pas et arrondis à deux décimales gardés ; la priorité est un entier (plus d'arrondi d'un nombre flottant). Le `MGScrollViewer` et la pile de lignes à la main, tous les `CreateXxxRow`, `CreateNumericField` et `CreateEnumRow` sont supprimés.
  - Écritures : chaque ligne passe par `Edit` (donc `DocumentInspectorHistory`, instantané), une valeur inchangée n'ajoute rien ; `ApplyChange`, `AddVariationFile` et `RemoveVariationFile` sont inchangés. Chaque propriété a pour réinitialisation la valeur d'un `SoundAsset` neuf, sauf « Max distance » (la valeur de départ, sans limite, n'est pas un nombre que la ligne peut tenir ; la ligne montre 100000 tant que l'asset garde `float.MaxValue`, avec la note « no limit »).
  - Bus : propriété `SoundBusChoice` avec l'éditeur `SoundBusValueEditor` (clé `sound-bus`, nouveau fichier), qui lit la liste résolue à la construction de l'arbre ; le choix « inconnu » (orange) est refusé par la propriété, la ligne montre alors le vrai bus. Écart : `RefreshBusChoices` reconstruit l'arbre au lieu de remplacer la liste du même combo (les lignes sont recréées), l'asset n'est pas touché.
  - Fichiers audio : éditeur `sound-audio-file` (sélecteur d'asset limité à .wav et .ogg). Le titre de l'entrée d'historique d'une variation est « Set Variation N ».
  - Tests : `SoundAssetInspectorPanelTests` réécrit sur les propriétés (72 tests avec `AssetSelectorTests` : contenu, une seule `MGInspector`, catégories, lignes libres, une entrée par sorte de ligne avec annulation et reprise, réinitialisation, bus, sauvegarde) ; le harnais `ContentBrowserViewTestHarness` accepte une hauteur d'écran (le clic sur un bouton de ligne libre en bas du panneau tombait hors de l'écran de 480 px). Filtre Inspector, Sound, Remote, History : 1225/1225. Build de `CasaEngine.Editor.MonoGame.sln` sans erreur.
  - Smoke `--document-undo-smoke` Sound (copie jetable de `PixelUiSample`, code de sortie 0) : `edit dirty=True`, `undo restored=True dirty=False`, `redo dirty=True`, `save dirty=False`, `reload undo=False dirty=False`, `close context=False`.
  - Non jugé par l'agent : le rendu (colonne des libellés, liste déroulante du bus).

### ✅ T1.6 — Sprite

- Fichiers : `SpriteAssetInspectorPanel.cs` (rectangle et origine, sockets et collisions en groupes, ajout et retrait en lignes libres, avec historique), tests nouveaux.
- Commit : `refactor(editor): show the sprite inspector in the inspector control with undo`
- Note de validation (2026-12-13) :
  - Dans le `MGInspector` (clé `sprite`, sans en-tête ni barre, comme avant) : « Texture Rectangle » (X, Y, Width, Height en entiers, largeur et hauteur au moins 1), « Origin » (X, Y), « Sockets (n) » (ligne libre Add Socket, puis un groupe par socket : nom, X, Y, ligne libre Remove Socket), « Collisions (n) » (ligne libre avec Add Rectangle et Add Circle, puis un groupe par forme : profil, tag, X, Y, largeur et hauteur ou rayon, forme en lecture seule, rotation, ligne libre Remove Collision). Les bornes des anciens champs sont gardées, aussi à l'écriture (une valeur hors bornes est ramenée dedans). Réinitialisation : seulement pour les textes (vide) et la rotation (0). Le `MGScrollViewer`, la pile de lignes et les assistants `BuildPropertyRow`, `CreateIntField`, `CreateFloatField`, `CreateTextBox`, `CreateEnumCombo`, `BuildSectionHeader`, `BuildText`, `IsTextureAsset`, `EscapeMarkup` sont supprimés (aucun n'avait d'autre appelant). Le rectangle et l'origine sont des entiers, sans éditeur `Rectangle` ou `Point` dans MGUI.
  - Écritures : chaque propriété passe par `ApplyChange` (instantané de `DocumentInspectorHistory`) ; `TryMoveOriginX` du smoke inchangé. Écart de comportement : le titre de l'entrée d'historique d'une origine est « Set Origin X » dans le smoke (inchangé) et « Set X » depuis une ligne (le libellé d'avant). Le panneau tolère un `HostedEditorGameAdapter` nul (`_editorRuntime?.AssetContentManager`), pour les tests sans runtime.
  - Tests : `SpriteAssetInspectorPanelTests` (6 : contenu et absence de ligne faite à la main, écriture + annulation + reprise, tous les genres de ligne avec bornes et 7 annulations, ajout et retrait par les boutons avec annulation et reprise, sprite vide, rechargement). Filtre Inspector, Sprite, Remote, History, Sound : 1836/1836. Build de `CasaEngine.Editor.MonoGame.sln` sans erreur.
  - Smoke `--document-undo-smoke` Sprite (copie jetable de `PixelUiSample`, code de sortie 0) : `edit dirty=True`, `undo restored=True dirty=False`, `redo dirty=True`, `reload undo=False dirty=False`, `close context=False`.
  - Non jugé par l'agent : le rendu.

### ✅ T1.7 — Particle

- Fichiers : `ParticleAssetInspectorPanel.cs` (un groupe par émetteur ; courbes, dégradés et bursts en lignes libres ; chaque ligne écrit par l'`ApplyChange` actuel, qui garde son historique par instantanés), tests nouveaux.
- Validation : les tests à distance du particle et le smoke d'automation d'annulation et de reprise (`GameEditor.cs:10746-10750`) restent verts.
- Commit : `refactor(editor): show the particle inspector in the inspector control with undo`
- Note de validation (2026-12-13) :
  - Dans le `MGInspector` (clé `particle`, en-tête, Save, Reload et section de l'aperçu inchangés au-dessus) : catégorie « Asset » (nom) et catégorie « Emitters (n) » (ligne libre Add Emitter, puis un groupe par émetteur `emitterN`). Chaque groupe : ligne libre Remove, nom, activé, durée, boucle, particules max, débit, groupe « Bursts (n) » (ligne libre Add Burst, un groupe par burst avec temps, min, max et ligne libre Remove), forme, durée de vie et vitesse (min, max), taille min et max (`Vector2`), couleur, texture (propriété `Guid` avec l'éditeur d'actif filtré sur les textures, clé `particle-texture`), blend, flipbook (colonnes, lignes, images, image aléatoire, FPS) ; courbes (flipbook, taille, alpha, vitesse) et dégradés (départ, couleur sur la durée de vie) en lignes libres sur toute la largeur, chacun dans un groupe nommé. Les bornes des anciens champs sont gardées, aussi à l'écriture ; réinitialisation vers les valeurs d'un `ParticleEmitterDefinition` neuf.
  - Écritures : chaque propriété, chaque bouton et chaque éditeur de courbe ou de dégradé passe par `ApplyChange` (historique par instantanés conservé tel quel) ; l'annulation remplace l'asset par un asset reconstruit, donc les tests relisent `LoadedAsset`. Supprimés : `_emitterStack`, le `MGScrollViewer`, `BuildPropertyRow`, `CreateTextBox`, `CreateCheckBox`, `CreateFloatField`, `CreateIntField`, `CreateVector2RangeEditor`, `CreateColorEditor`, `CreateLabeledIntField`, `CreateTextureSelector`, `CreateEnumCombo`, `BuildSectionHeader`, `BuildText`, `BuildBurstEditor`. Gardés : `CreateLabeledFloatField`, `CreateCompactButton` et les éditeurs de courbe et de dégradé, qui vivent dans les lignes libres. Écart : le temps d'un burst est borné à la durée de l'émetteur au moment de l'écriture (avant, au moment de la construction de la ligne) ; les noms d'entrée d'historique sont ceux d'avant (« Set Duration », « Add Burst »...).
  - Tests : `ParticleAssetInspectorPanelTests` (7 : contenu et absence de ligne faite à la main, écriture + annulation + reprise, tous les genres de ligne avec bornes et 12 annulations, courbe et dégradé par leurs boutons, ajout et retrait d'émetteur et de burst par les boutons, asset sans émetteur, enregistrement puis annulation). Filtre Inspector, Particle, Remote, History, Sprite, Sound : 1956/1956 (dont les tests à distance du particle). Build de `CasaEngine.Editor.MonoGame.sln` sans erreur.
  - Smoke `--particle-undo-redo-smoke --set-particle-property emitter0.duration=3 --open-asset Particles/Sparks.particle` (copie jetable de `SpriteCutsceneSample`, seul projet sous `Projects/` hors `SampleProject` qui contient un `.particle`) : code de sortie 0, `Particle undo/redo smoke undo=True redo=True`, durée 3 après la reprise, fichier du disque inchangé. `--document-undo-smoke` ne gère pas le particle (aucune cible), il n'a pas été utilisé.
  - Les lignes hors de la fenêtre du contrôle ne sont pas construites (virtualisation) : le test des boutons utilise l'émetteur 0, le plus haut. Non jugé par l'agent : le rendu.

### ✅ T1.8 — Animation2d

- Fichiers : `Animation2dAssetInspectorPanel.cs` (`CreateInspectorContent`, garde `ExecuteHistoryMutation`), `Animation2dInspectorView.cs`, tests nouveaux.
- Commit : `refactor(editor): show the 2D animation inspector in the inspector control`
- Note de validation (2026-12-13) :
  - Dans le `MGInspector` (clé `animation2d`, recherche visible) : catégorie « Animation » (Type, énumération), puis selon la sélection de la timeline : « part » (voie sélectionnée : nom, sprite, Position X et Y, Rotation, Draw Order, Visible, Flip X et Y, plus l'identifiant et `index=` en lignes libres de texte), ou « event » (élément sélectionné : Time borné à 0 ou plus, puis Type et Sprite pour un événement, Sprite, Pos X et Y, ou Value pour un keyframe selon sa propriété), ou « selection » (texte d'aide et ligne libre Add track quand la timeline est vide). Le sprite d'une partie ou d'un élément est une propriété d'asset (clé d'éditeur `animation2d-sprite`, sélecteur limité aux sprites) : le GUID n'est plus saisi en texte.
  - `ExecuteHistoryMutation` est gardé tel quel. Écart voulu (D2) : les valeurs de la partie (nom, sprite, position, rotation, draw order, visible, flips) n'étaient pas dans l'historique ; chacune y entre maintenant (« Update part ... »). Les écritures de keyframe et d'événement y étaient déjà. Les valeurs numériques sont typées (`float`, `int`) : plus de message « Invalid ... » par parsing ; un temps négatif reste refusé (statut « Invalid event time. », ligne remise à sa valeur).
  - Supprimés : `CreateAnimationTypeRow`, `AddEditablePart`, `CreateTextBoxRow`, `CreateCommittedTextBoxRow`, `CreateCheckBoxRow`, `CreateSelectedEventTypeBox`, `CreateSpriteSelectorRow`, `AddSection`, `AddText`, `AddProperty`, `AddButton`, `TryParseFloat`, et le code mort qui seul les appelait (`AddTrack`, `AddEditable*Keyframes`, `GetTrackKeyCount`, `ApplyXxxKeyframeTime/Value/X/Y`, `ApplyEventTime`). `AddAnimationEvent` (sans appelant déjà avant) est laissé. `Animation2dInspectorView` n'a pas changé : le contenu de l'Inspector vient de `CreateInspectorContent`, la vue garde seulement son texte « No Animation2D selected. ».
  - Pour que le panneau se teste sans runtime, `Animation2dAssetInspectorPanel` accepte un `HostedEditorGameAdapter` nul : il n'y a alors pas de monde d'aperçu (le pilote d'aperçu est nul et `RebuildPreviewState` s'arrête après la timeline). Aucun changement avec un runtime.
  - Tests : `Animation2dInspectorPanelTests` (4 : contenu et absence de ligne faite à la main, chaque valeur de partie = une entrée avec annulation et reprise, keyframe sélectionné avec temps négatif refusé, timeline vide avec Add track annulable). Filtre Inspector, Animation2d, Remote, History, Timeline : 1134/1134. Build de `CasaEngine.Editor.MonoGame.sln` sans erreur.
  - Non jugé par l'agent : le rendu (🧪 non retenu : aucune validation manuelle bloquante, la recette de T2.4 couvre l'œil).

### ✅ T1.9 — Cutscene

- Fichiers : `CutsceneDetailsPanel.cs` :
  - Les propriétés de l'action deviennent des propriétés, avec leur erreur (T0.2). L'effacement d'une valeur nullable devient la réinitialisation.
  - Les rôles, la validation et les messages deviennent des lignes libres ; l'état du mode Play passe en lecture seule.
  - Tests : `CutsceneDetailsPanelTests`.
- Commit : `refactor(editor): show the cutscene details in the inspector control`
- Note de validation (2026-12-13) : build `CasaEngine.Editor.MonoGame.sln` 0 erreur ; tests filtrés Cutscene, Inspector, Remote, History : 2888 verts. Une propriété par genre (choix par éditeur `CutsceneChoiceValueEditor`, nombre, booléen, énumération, couleur, RVB du fondu en une couleur, vecteur, texte), erreur par `ErrorMessage`, effacement d'une valeur nullable = réinitialisation, mode Play en lecture seule, rôles et messages en lignes libres. Écarts : un texte non numérique est refusé sans message par l'éditeur numérique (les bornes gardent leur message), les boutons +/- et le texte vide « sans valeur » disparaissent (la réinitialisation les remplace), une valeur nullable absente montre sa valeur par défaut. Rendu à juger par l'auteur.

### ✅ T1.10 — UIScreen

- Fichiers : `UIScreenInspectorPanel.cs` (garde `UICommandStack` et ses transactions de texte ; erreurs par T0.2), tests UIScreen.
- Commit : `refactor(editor): show the UI screen inspector in the inspector control`
- Note de validation (2026-12-13) : build `CasaEngine.Editor.MonoGame.sln` 0 erreur ; tests filtrés UIScreen, ScreenEditor, Inspector, Remote, History, Cutscene : 3151 verts. Nom, textes, booléens et références d'asset sont des propriétés d'un seul `MGInspector` (clé `uiscreen`), erreurs par `WithErrorMessage`, écritures par `UICommandStack` (transaction de texte gardée, fermée au changement de focus), aperçu patché par `PropertyModified`. La référence d'asset garde son texte (nom ou binding) et ajoute une propriété asset « Source asset ». Écarts : un texte s'écrit à la validation (Entrée ou perte du focus), plus à chaque frappe ; choisir l'asset que le nom désigne déjà n'écrit rien (l'éditeur ne réécrit pas la valeur affichée). Rendu à juger par l'auteur.

## Phase 2 — Panneaux d'entité et sections restantes

### ✅ T2.1 — Lignes du monde et de l'entité

- Fichiers : `EntityDetailsPanel.cs` :
  - Le script, l'environnement du monde et ses ombres, les modes du monde, la visibilité, les politiques et la politique effective deviennent des catégories du même `MGInspector`, au-dessus des composants.
  - Tests : `EntityDetails*Tests`.
- Commit : `refactor(editor): show the world and entity rows in the inspector control`
- Note de validation (2026-12-13) : build `CasaEngine.Editor.MonoGame.sln` 0 erreur ; tests filtrés EntityDetails, Inspector, ComponentEditor, Physics, StaticModel, Remote, History, AddComponent, EditorComponentNames : 1745 dont 1 échec connu (`WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, allocation sous charge), vert relancé seul.
  - Le panneau n'a plus de zone à défilement faite à la main : le même `MGInspector` montre, selon la sélection, les catégories du monde (`script`, `modes`, `environment`, `shadows`), de l'entité (`script`, `entity`) ou du composant. Quand un composant est sélectionné, seules ses catégories sont montrées (comme avant : les lignes d'entité n'étaient pas affichées avec un composant) ; « au-dessus des composants » est lu comme la place de ces vues dans le panneau, au-dessus de la liste des composants. Clés de réglages : `entity:world` et `entity:entity` (état replié), `entity` (largeur de colonne, partagée).
  - Chaînes d'écriture gardées : `ApplyWorldEnvironmentChange`, `ApplyEntityPolicyChange`, `ApplyScriptChange`, `GameModeEdits.Record`, `EditorWorldOperations.SetEntityVisibleInGame`, tous annulables. Une reconstruction de l'arbre n'a lieu que là où sa forme change (script : ligne de message ; mode de jeu : note du pion) ; les autres écritures relisent les valeurs (`RefreshValues`). Politiques de Mobility, Tick, Spatial et Render : activées seulement en source Explicit (`WithIsEnabled`). Politique effective : propriété texte en lecture seule, reformatée seulement quand elle change.
  - Nouveaux éditeurs : `ScriptValueEditor` (liste des scripts, élément d'avertissement, recalculés à chaque affichage), `IntChoiceValueEditor` (résolution et taps des ombres, comme avant : valeur hors liste ajoutée). Sélecteurs d'asset filtrés par clé `asset:<type>` (gamemode, gameplaymode, entity, environment, dds, material).
  - Écarts : une écriture refusée pendant le Play (historique suspendu) laisse la valeur affichée telle quelle au lieu d'un avertissement au journal ; les propriétés d'environnement et d'ombres ont la réinitialisation (valeurs d'un `WorldEnvironmentSettings` neuf), que les anciennes lignes n'avaient pas ; l'état replié des catégories s'enregistre. `OtherListsOfThePanel_StillHaveASelection` : les listes de politique n'étant plus des combos faits à la main, il vérifie que chaque propriété de politique est une énumération avec une valeur.
  - Tests : `EntityDetailsInspectorTests` étendu (6 : catégories du monde et de l'entité, aucun contrôle de propriété fait à la main hors la zone de nom de l'entité de la barre, écriture + annulation de l'environnement, listes d'ombres, politiques activées en Explicit, Visible in game, état replié par vue) ; `EntityDetailsScriptRowTests`, `EntityDetailsDefaultPawnRowTests`, `EntityDetailsGameModeRowsTests` : seules les recherches changent (éditeur lié à la propriété par `InspectorAdoptionAssert.BindEditor`). Rendu à juger par l'auteur.

### ✅ T2.2 — Sections Physics, StaticModel et SubMesh

- Fichiers : `PhysicsComponentEditor.cs` (fixtures en groupes), `StaticModelComponentEditor.cs`, `StaticModelSubMeshComponentEditor.cs`, `ComponentEditorBase.cs` (supprimer `AddSection` s'il n'a plus d'appelant), tests nouveaux.
- Commit : `refactor(editor): show the physics and static model sections in the inspector control`
- Note de validation (2026-12-13) : build `CasaEngine.Editor.MonoGame.sln` 0 erreur ; tests filtrés EntityDetails, Inspector, ComponentEditor, Physics, StaticModel, Remote, History, AddComponent, EditorComponentNames : 1757/1757.
  - Physics : catégorie « Physics » (simulation, type, masse, frottement, restitution, seuil de sommeil, gravité, couleur de debug), catégorie « Collision Fixtures » (absente sans fixture) avec un groupe par fixture : forme en lecture seule, valeurs de la forme (taille, rayon, longueur, bornées à 0 ou plus), position locale, rotation locale (angles d'Euler en degrés, sans valeur par défaut comme la rotation du Transform), profil, tag. La couleur de debug montre blanc tant que la définition n'en a pas ; l'annulation remet « aucune ». Profil et tag restent `null` après annulation (texte vide affiché). Masse, frottement, restitution et seuil gardent leurs bornes et pas.
  - StaticModel : catégorie « Model » (asset du modèle, écriture, `InitializeWithWorld` et reconstruction des détails comme avant) ; catégorie « Materials » repliée par défaut : un groupe par emplacement avec le matériau de remplacement (sélecteur d'asset limité aux matériaux, clé `asset:material`, réinitialisation = « aucun », qui remplace le bouton Reset) et une ligne `Material` en lecture seule (défaut et remplacement, reformatée seulement quand le remplacement change) ; messages et remplacements orphelins en lignes libres.
  - SubMesh : catégorie « Mesh » : maillage, matériau, texture, indice de matériau et nombre de sous-matériaux en propriétés en lecture seule, lus à la construction de l'arbre comme avant.
  - Supprimés dans `ComponentEditorBase` : `AddSection`, `CreateSection`, `ComponentSection`, et les assistants de grille qui n'avaient plus d'appelant (`CreatePropertyGrid`, `AddPropertyRow`, `CreateReadOnlyValue`).
  - Écarts : les valeurs numériques et les textes se valident à Entrée ou à la perte du focus (éditeurs MGUI), au lieu de chaque frappe ; une écriture refusée pendant le Play laisse la valeur affichée telle quelle.
  - Tests : `ComponentEditorSectionsTests` (12 : adoption des trois éditeurs, écriture et annulation Physics, couleur de debug, fixtures, asset du modèle, remplacement de matériau avec réinitialisation, remplacement orphelin, sous-maillage). Rendu à juger par l'auteur.

### ✅ T2.3 — Documentation et vérification

- Objectif : mettre `docs/editor/editor-inspector.md` à jour (vues, historique, limites). Passer ADR-0315 et MGUI ADR-0045 dans leur statut final. Lancer la validation globale et la revue `verifier`.
- Commit : `docs(editor): document the inspector control adoption by every view`
- Revue verifier 2026-12-13 : REFUTED, F1 (P1) et F2, F3 (P2) corrigés : F1, la ligne Script ne lève plus sans classe de script (`ScriptValueEditor` lie toujours sa liste, même vide ; cassait l'inspecteur monde et entité des projets sans assembly gameplay) ; F2, `UIScreenInspectorPanel.SetDocument` valide l'édition en cours avant de changer de document, tant que la pile de commandes de l'ancien est attachée ; F3, `EntityDetailsPanel` valide l'édition en cours avant de changer de monde, d'entité ou de composant ; audit des autres vues : `AnimationClipPreviewPanel.LoadAsset` ne validait rien, corrigé, les autres `LoadAsset` et `ReloadFromDisk` le faisaient déjà. Tests : `InspectorPendingEditTests` (4). Différés : voir O2 à O9.
- Relecture ciblée (`verifier`, 2026-12-13) : CONFIRMED.
  - F1 refait dans l'éditeur réel sur des copies de BufferedResolutionSample et PixelUiSample : ni `selection.set failed` ni exception, et l'inspecteur montre la ligne Script et la catégorie Entity.
  - F2 et F3 : les sondes d'origine donnent le bon document et la bonne pile.
  - Suite complète : 11971/11973 ; les 2 échecs sont les instabilités connues (allocation WalkMesh, temporisation OpenAL), vertes en relance seule.
  - Remarque P4 différée : l'assertion finale du test F3 accepte aussi une valeur perdue.
- Documentation : `docs/editor/editor-inspector.md` réécrite (Implemented) : tableau des 14 vues, chemin d'historique, clés de réglages, limites.
- ADR-0315 et MGUI ADR-0045 restent `Proposed` jusqu'à la recette de l'auteur (T2.4) ; acceptées le 2026-12-13 avec la fusion.

### ✅ T2.4 — Recette de l'auteur

- Validation : la recette ci-dessus, vue par vue, selon le tableau de la validation globale.

- Objectif : la recette de la validation globale, faite par l'auteur dans l'éditeur.
- Note (2026-12-13) : l'auteur a lancé l'éditeur de la branche puis a demandé « fusionne et pousse », sans défaut signalé. ADR-0315 (renumérotée : 0314 était prise sur `origin/main`) et MGUI ADR-0045 passent `Accepted`. Branche fusionnée dans `main` et poussée, MGUI `feature/inspector-row-errors` dans `develop`.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| P1 | ~~D7 : réglages de lecture d'AnimationClip avec ou sans historique~~ Tranché le 2026-12-13 : (b), avec historique | T1.4 |
| O1 | Les points ouverts du plan précédent (O1 fonctionnalités P2, O8, O10 à O13) restent hors de ce chantier | — |
| O2 | Revue verifier (b), P3 : un glissement de curseur (`EditorSliderValueEditor`) écrit à chaque position, donc une entrée d'historique par valeur intermédiaire ; déjà le cas pour le matériau, nouveau pour AnimationClip. Piste : une transaction d'historique pendant le glissement | suite |
| O3 | Revue verifier (e), P3 : Cutscene, un nombre illisible est annulé sans message ; les boutons +/- et « texte vide = pas de valeur » ont disparu (remplacés par la réinitialisation) ; une valeur nullable non définie affiche sa valeur par défaut. Aussi : `CutsceneAssetInspectorPanel.LoadAsset` remplace la session avant que `CutsceneDetailsPanel` valide un texte en attente (cas rare, un panneau par document) | suite |
| O4 | Revue verifier (a), P4 : les réglages d'Inspector (état replié, largeur) de toutes les vues ne sont enregistrés que par `EntityDetailsPanel.Update` (`GameEditor.cs:8104-8105`), panneau normalement créé au démarrage ; une modification dans la dernière seconde avant fermeture n'est pas enregistrée | suite |
| O5 | Revue verifier (d), P4 : UIScreen, choisir l'asset que le nom désigne déjà n'écrit rien (même sens) | — |
| O6 | Revue verifier (f), P4 : panneau d'entité, les catégories du monde et de l'entité ne s'affichent que sans composant sélectionné (comme avant) ; une écriture refusée pendant le Play ne journalise plus d'avertissement | suite |
| O7 | Revue verifier (g), P4 : Sound, Max distance n'a pas de réinitialisation (valeur « sans limite » non affichable) ; enregistrer le mixeur reconstruit l'arbre et fait perdre le focus | — |
| O8 | Revue verifier (h), P4, antérieur : Animation2d garde `IsDirty` dans ses instantanés d'historique ; refaire au-delà d'un enregistrement peut laisser la marque « modifié » | suite |
| O9 | Revue verifier, P3, antérieur à la branche : `CutsceneBindingComponentEditor.cs:131` et `:160` mettent des `MGComboBox` faits main dans des lignes libres | suite |

## Hors périmètre

- Les vues qui ne sont pas dans le dock Inspector : timelines, viewports, mixeur audio, hiérarchies, toolbox.
- Les fonctionnalités P2 du contrôle (O1 du plan précédent), le curseur MGUI générique (O12), la vignette d'asset (O11).
- Tout changement de format d'asset.
