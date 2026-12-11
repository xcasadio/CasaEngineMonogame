# Analyse — contrôle Inspector MGUI (property grid + arbre + expanders)

Analyse du 2026-12-11, sur `main` `62897f838` et le sous-module `MGUI` `e9441360` (branche `fix/deferred-keyboard-focus` de l'auteur ; `develop` = `466b7c7a`, sans différence sur les fichiers cités). Elle prépare le plan [inspector-control-tasks.md](../tasks/inspector-control-tasks.md). Lecture seule une fois le plan approuvé.

Sources :

- Captures de l'auteur : Unreal, panneau *Details* (notée **C-UE**) ; Unity, *Inspector* (notée **C-U**).
- Documentation officielle consultée le 2026-12-11 (préfixes : `UE` = `https://dev.epicgames.com/documentation/en-us/unreal-engine/`, `UEg` = `https://dev.epicgames.com/documentation/unreal-engine/`, `U` = `https://docs.unity.com/en-us/engine/current/`, cible des redirections de `docs.unity3d.com`) :
  - **UE-DP** `UE level-editor-details-panel-in-unreal-engine` ; **UE-UI** `UE details-panel-ui?application_version=4.27` (page 4.27) ; **UE-PROP** `UE unreal-engine-uproperties` ; **UE-META** `UE metadata-specifiers-in-unreal-engine` ; **UE-EC** `UE edit-conditions-for-properties-in-the-details-panel-in-unreal-engine` ; **UE-CUST** `UEg details-panel-customizations-in-unreal-engine` ; **UE-QS** `UEg details-panel-quickstart-guide-for-unreal-engine`.
  - **U-INSP** `U manual/unity-editor/editor-windows-views-reference/using-the-inspector` ; **U-OPT** `…/using-the-inspector/inspector-options` ; **U-CE** `U manual/uitoolkits/ui-imgui/extending-the-editor/editor-custom-editors` ; **U-PD** `U script-reference/unityeditor/propertydrawer` ; **U-DD** `…/unityeditor/decoratordrawer` ; **U-FHG** `…/unityeditor/editorguilayout/beginfoldoutheadergroup` ; **U-FO** `…/editorguilayout/foldout` ; **U-LW** `…/editorguiutility/labelwidth` ; **U-PF** `U manual/uitoolkits/uielements/uie-element-ref/uie-uxml-element-property-field` ; **U-IE** `…/unityeditor/uielements/inspectorelement` ; **U-CIG** `…/unityeditor/editor/createinspectorgui` ; **U-CEM** `…/unityeditor/caneditmultipleobjects` ; **U-UNDO** `…/unityeditor/undo/recordobject` ; **U-MIX** `…/unityeditor/editorgui/showmixedvalue` ; **U-OBJ** `…/editorguilayout/objectfield` ; **U-PREF** `U manual/working-with-gameobjects/prefabs/override/prefab-instance-overrides` ; **U-HDR**, **U-TIP**, **U-RNG**, **U-MIN**, **U-TA**, **U-ML**, **U-HIDE** `U script-reference/unityengine/{headerattribute, tooltipattribute, rangeattribute, minattribute, textareaattribute, multilineattribute, hideininspector}`.
- Ce que ni une capture ni une page lue ne montre est marqué **non confirmé** : à ne pas spécifier sans autre source.

## 1. Fonctionnalités de ce type de contrôle

Priorité proposée : **P1** = première version (V1) ; **P2** = suite proche ; **P3** = plus tard ou jamais. Origine : UE = Unreal, U = Unity.

### 1.1 Structure et mise en page

| # | Fonctionnalité | Origine | Sources | Priorité |
|---|---|---|---|---|
| F1 | Groupes repliables par catégorie (Transformations, Matériaux, Collision ; Transform, Mesh Renderer) | UE + U | C-UE, C-U, UE-DP, U-FHG, U-FO | P1 |
| F2 | Sous-groupes imbriqués (« Avancé » ; Lighting, Probes sous Mesh Renderer) | UE + U | C-UE, C-U ; `Category` avec `\|` : UE-PROP | P1 |
| F3 | Section « avancée » repliée par défaut (`AdvancedDisplay`) | UE | C-UE, UE-PROP | P2 |
| F4 | Deux colonnes libellé / valeur, largeur de libellé commune à tout le panneau | UE + U | C-UE, C-U, U-LW, U-PF (`.unity-base-field__aligned`) | P1 |
| F5 | Séparateur de colonnes déplaçable à la souris | UE | C-UE (trait vertical commun) ; poignée **non confirmée** par une page | P1 |
| F6 | Propriétés indentées sous leur parent (Receive Global Illumination, Collision Enabled) | UE + U | C-UE, C-U | P1 |
| F7 | Propriétés désactivées en grisé, non éditables | UE + U | C-UE, C-U ; `EditConst` : UE-DP | P1 |
| F8 | Propriété masquée ou grisée selon une condition (`EditCondition`, `EditConditionHides`) | UE | UE-EC | P2 |
| F9 | Case d'activation dans la marge gauche d'une propriété (`InlineEditConditionToggle`) | UE | UE-DP, UE-EC | P3 |
| F10 | Titres et espaces décoratifs (`[Header]`, `[Space]`) | U | U-HDR, U-DD | P2 |
| F11 | Propriété cachée mais sérialisée (`[HideInInspector]`, `[Browsable(false)]`) | U (+ .NET) | U-HIDE | P1 |
| F12 | En-tête d'objet : nom éditable, case « actif », étiquette « Static », Tag / Layer | UE + U | C-UE (nom, « (Instance) »), C-U | P2 |
| F13 | Arbre des composants de l'objet au-dessus des propriétés | UE | C-UE (StaticMeshComponent) | P1 (existe déjà dans CasaEngine, §2.2) |
| F14 | En-tête de composant : case d'activation, icône, aide (?), préréglages, menu (⋮) | U | C-U ; `menuAction` du foldout : U-FHG ; aide et préréglages **non confirmés** par une page | P2 |

### 1.2 Éditeurs de valeur

| # | Fonctionnalité | Origine | Sources | Priorité |
|---|---|---|---|---|
| F15 | Booléen (case), texte, entier, flottant | UE + U | C-UE, C-U | P1 |
| F16 | Énumération en liste déroulante | UE + U | C-UE (Préréglages de collision), C-U (Cast Shadows) | P1 |
| F17 | Énumération courte en boutons segmentés (Mobilité : Statique / Fixe / Mobile) | UE | C-UE | P3 |
| F18 | Vecteurs X/Y/Z avec repère de couleur par axe (rouge, vert, bleu) | UE + U | C-UE (couleurs), C-U (X Y Z) | P1 |
| F19 | Verrou de proportions de l'échelle | UE + U | C-UE (cadenas), C-U (icône lien) | P2 |
| F20 | Menu de mode sur le libellé (Translation ▾ : relatif / absolu) | UE | C-UE | P3 |
| F21 | Couleur | UE + U | existant MGPropertyGrid ; `HideAlphaChannel` : UE-PROP | P1 |
| F22 | Plage et curseur (`[Range]`, `ClampMin/Max`, `[Min]`) | UE + U | U-RNG, U-MIN, UE-PROP ; `UIMin/UIMax` **non confirmés** | P2 |
| F23 | Texte multiligne (`[TextArea]`, `[Multiline]`) | U | U-TA, U-ML | P3 |
| F24 | Sélecteur d'asset avec vignette, liste, boutons « utiliser la sélection » et « parcourir » | UE + U | C-UE (Static Mesh, Élément 0), C-U (Mesh ⊙), U-OBJ ; `DisplayThumbnail` nommé dans UE-PROP | P1 |
| F25 | Glisser-déposer d'un asset sur le champ | U | U-OBJ | P2 |
| F26 | Valeur en lecture seule affichée (texte d'information) | UE + U | UE-PROP (`VisibleAnywhere`) ; besoin de la branche aperçus (§2.4) | P1 |

### 1.3 Collections

| # | Fonctionnalité | Origine | Sources | Priorité |
|---|---|---|---|---|
| F27 | Liste d'éléments avec compteur, boutons + / − | U | C-U (Materials, 1, + −) | P2 |
| F28 | Réordonnancement par poignée (≡) | U | C-U (poignée) ; `ReorderableList` **non confirmé** (page 404) | P3 |
| F29 | Taille fixe (`EditFixedSize`) | UE | UE-PROP | P3 |
| F30 | Insérer / dupliquer / supprimer un élément par menu | UE | **non confirmé** | P3 |

### 1.4 État, réinitialisation, persistance

| # | Fonctionnalité | Origine | Sources | Priorité |
|---|---|---|---|---|
| F31 | Flèche de réinitialisation à la valeur par défaut, visible seulement si la valeur diffère | UE | C-UE (↶), UE-DP | P1 |
| F32 | Marque visuelle d'une valeur modifiée / surchargée (gras + barre bleue) et « Revert » | U | U-PREF | P2 (le matériau de CasaEngine a déjà un badge Override, §2.2) |
| F33 | État replié des groupes conservé d'une sélection à l'autre et entre sessions | UE + U | U-PF (`view-data-key`) ; comportement Unreal **non confirmé** | P1 |
| F34 | Verrouiller le panneau sur l'objet courant | UE + U | C-UE, C-U (cadenas), UE-UI, U-OPT | P2 |
| F35 | Favoris en tête du panneau (expérimental) | UE | UE-DP | P3 |
| F36 | Mode Debug (propriétés privées) | U | U-OPT | P3 |

### 1.5 Recherche et filtres

| # | Fonctionnalité | Origine | Sources | Priorité |
|---|---|---|---|---|
| F37 | Champ de recherche qui filtre les propriétés à la frappe, bouton d'effacement | UE | C-UE, UE-DP, UE-UI | P1 |
| F38 | Boutons de filtre par catégorie (Général, Acteur, LOD, … Tout) | UE | C-UE ; options exactes **non confirmées** | P2 |
| F39 | « Afficher seulement les propriétés modifiées » | UE | **non confirmé** | P3 |
| F40 | Matrice de propriétés multi-objets | UE | UE-UI | P3 |

### 1.6 Multi-édition et annulation

| # | Fonctionnalité | Origine | Sources | Priorité |
|---|---|---|---|---|
| F41 | Édition de plusieurs objets ; valeur mixte affichée quand elles divergent | UE + U | U-INSP, U-CEM, U-MIX ; UE-UI (nom grisé) | P2 (modèle prêt dès P1) |
| F42 | Chaque modification est une entrée d'annulation | UE + U | U-UNDO ; Unreal **non confirmé** | P1 |
| F43 | Édition par glissement sur le libellé d'un nombre | UE + U | **non confirmé** par une page | P2 |

### 1.7 Extensibilité

| # | Fonctionnalité | Origine | Sources | Priorité |
|---|---|---|---|---|
| F44 | Inspecteur généré par réflexion à partir des métadonnées (catégorie, nom affiché, info-bulle, lecture seule) | UE + U | UE-PROP, UE-META, U-IE, U-PF | P1 |
| F45 | Personnalisation par type d'objet : bâtisseur de catégories, ajout de propriétés et de lignes libres | UE + U | UE-CUST, UE-QS (`EditCategory`, `AddProperty`, `AddCustomRow`), U-CE, U-CIG | P1 |
| F46 | Éditeur de valeur par type de propriété (drawer / type customization) | UE + U | U-PD, UE-CUST (`IPropertyTypeCustomization`) | P1 |
| F47 | Décorateurs empilables sur un champ | U | U-DD | P3 |

### 1.8 Aide et actions contextuelles

| # | Fonctionnalité | Origine | Sources | Priorité |
|---|---|---|---|---|
| F48 | Info-bulle sur le libellé (`ToolTip`, `[Tooltip]`) | UE + U | UE-META, U-TIP | P1 |
| F49 | Aide étendue en maintenant Ctrl+Alt | UE | C-UE (« Maintenir Ctrl+Alt pour en savoir plus ») | P3 |
| F50 | Menu contextuel d'une propriété (copier, coller, réinitialiser) | UE + U | U-PREF (Apply / Revert) ; copier-coller **non confirmé** | P2 |
| F51 | Bouton « Ajouter » / « Add Component » | UE + U | C-UE, C-U | P1 (existe déjà, §2.2) |
| F52 | Lien « Modifier dans C++ », utilitaires par type (export FBX) | UE | C-UE, UE-DP | P3 |

## 2. État actuel

### 2.1 Briques MGUI (`MGUI/MGUI.Core/UI/`)

- **`MGPropertyGrid`** (`MGPropertyGrid.cs`, 1240 lignes) : propriétés d'**un** objet par réflexion. Catégories repliables (`PropertyGridCategoryView`, bouton d'en-tête, état replié gardé par nom de catégorie dans un dictionnaire en mémoire, `:285`, `:358`), ligne = `MGDockPanel` libellé de largeur `LabelColumnWidth` (180 par défaut, `:33`, `:765`) + éditeur. Éditeurs internes (`IPropertyGridEditor`, classes imbriquées privées, `:847`) : `Bool`, `Int`, `Float`, `Double`, `String`, `Color` (`MGPropertyGridEditorKind.cs`). Lignes hors du viewport ni mises à jour ni parcourues (`PropertyGridRowsPanel`, `:667-725`) ; rafraîchissement des seules valeurs visibles changées (`RefreshVisibleValues`, `:169`). Descripteurs mis en cache par type (`MGPropertyGridDescriptorCache`, honore `Category`, `DisplayName`, `ReadOnly`). Thème `MGThemePropertyGridSettings`, template `PropertyGrid.Default`. Manquent : arbre (pas de sous-groupe ni d'indentation), séparateur déplaçable, vecteurs, énumérations, assets, réinitialisation, recherche, multi-objets, annulation, éditeurs extensibles de l'extérieur. Doc : `MGUI/docs/controls-architecture.md` §PropertyGrid. Plan MGUI `MGUI/docs/Tasks/propertygrid-tasks.md` : 4 tâches ⚪ (énumérations, vecteurs, undo + multi-sélection, recherche).
- **`MGExpander`** (426 l.) : en-tête + contenu, `IsExpanded`, événement `ExpandedStateChanged`.
- **`MGTreeView` / `MGTreeViewItem`** (964 + 707 l.) : `ItemsSource`, `IsExpanded` par nœud, flèche dessinée, navigation clavier, sélection. Pas de colonnes ni de virtualisation.
- **`VirtualizingStackPanel`** (`Containers/`) : réalise seulement les éléments visibles, recyclage (`ItemGenerator`, `ItemRecycler`, `TryDequeueRecycledElement`), **hauteur d'élément uniforme** obligatoire ; utilisé par `MGListBox`.
- **`MGGrid` + `MGGridSplitter`** : grille à colonnes, séparateur avec capture souris (`IActiveMouseDragCapture`) ; un séparateur vaut pour une grille, pas pour une pile de grilles.
- **`MGNumericUpDown`**, `MGComboBox`, `MGCheckBox`, `MGTextBox`, `MGToggleButton`, `MGToolTip`, `MGContextMenu`, `MGGridColorPicker` : briques d'éditeurs disponibles.

### 2.2 Inspecteurs de CasaEngine (`CasaEngine.Editor/Controls/`)

- **Aucun inspecteur n'utilise `MGPropertyGrid`** (`rg MGPropertyGrid` hors `MGUI/` : aucun résultat).
- **Entité** : `EntityDetailsPanel.cs` (1813 l.) : barre d'outils, arbre des composants `MGTreeView` (`:125`, `BuildComponentTreeItem :467`), puis `MGScrollViewer` sur une pile. Ligne = `MGGrid` à 2 colonnes, libellé fixe 160 px (`CreatePropertyGrid :1492-1502`, `AddPropertyRow :1507`), pas de séparateur commun. Reconstruction complète à chaque changement de sélection (`RebuildPropertyEditors :545`) ; `Update` ne teste qu'un drapeau sale. Annulation par `ExecuteHistoryCommand` (`:1664`). Sélection unique.
- **Composants** : `ComponentEditors/` (1355 l.) : registre type → éditeur (`ComponentEditorRegistry`), sections `MGExpander` ouvertes par défaut, état non persisté (`ComponentEditorBase.CreateSection :76`), même grille 160 px (`:107`). Section générique par réflexion `TypeDescriptor.GetProperties` (`:135`) avec type → éditeur codé en dur (`CreatePropertyEditor`, ~`:257-371` : texte, case, `NumericField`, `Vector3Editor` / `Vector3ColorEditor` choisi sur le nom « color/tint », `ColorEditor`, `AssetSelector` pour un `Guid` nommé `*AssetId`, combo d'énumération). Éditeurs écrits à la main : Transform, Camera, Light, Physics, StaticModel, StaticModelSubMesh. Attributs lus : `Browsable`, `ReadOnly`, `DisplayName` ; `Category`, `Description`, `DefaultValue` ignorés. Dans `CasaEngine/Framework/Scene` : 29 `[DisplayName]`, 15 `[Browsable]`, 11 `[EditorBrowsable]`, aucun `[Category]`.
- **Assets** (Material, Particle, Sprite, Sound, UIScreen, Animation2d, Cutscene, TileMap) : construits à la main, chacun avec sa ligne `MGDockPanel` + libellé de largeur fixe différente (140, 132, 120, 110, 90, 82…), son en-tête de section en texte gras, ses fabriques `CreateFloatField` / `CreateIntField` / `CreateCheckBox` recopiées (Particle `:656` ≈ Sprite `:622`, quatre `CreateCheckBox` identiques dans les aperçus). Seul **Material** a une réinitialisation et un badge Override / Inherited / Default (`BuildPropertyRow :372`, `BuildResetButton :580`). **Sound** reconstruit tout à chaque édition (`ApplyChange :342-360` → `RefreshInspector`) et ne passe pas par l'historique (déduit du corps de la méthode). Cutscene a sa propre hiérarchie de lignes (`CutsceneDetailsPanel.CreateRow :322`).
- Aucune recherche, aucun filtre, aucune sélection multiple, aucune largeur de libellé réglable, aucun état replié persisté.

### 2.3 Ce qui manque, en résumé

Un contrôle unique qui fournisse : arbre de groupes et de propriétés, colonnes communes réglables, éditeurs enregistrables par type (dont vecteurs, énumérations, assets avec vignette), réinitialisation, désactivation, recherche, état replié persisté, annulation déléguée à l'hôte. Aujourd'hui chaque panneau refait une partie de cela, différemment.

### 2.4 Besoins créés par la branche `chantier/asset-preview-standardization` (non fusionnée)

Signatures relevées dans son worktree, pas de diff complet lu. Elle déplace dans l'Inspector, toujours en lignes faites à la main, sans contrôle commun :

- lignes d'information en lecture seule libellé / valeur (`AssetPreviewPanel.CreateInspectorContent`, glTF) → F26 ;
- section spatiale du son avec `CreateEnumRow` et textes d'aide (`SoundAssetInspectorPanel`) → F16, F48 ;
- options de lecture d'un clip avec `CreateSliderRow` (`AnimationClipPreviewPanel :541`) → F22 ;
- lignes de matériau par maillage / sous-maillage indentées (`StaticModelAssetDocumentPanel.CreateMaterialRow :444`) → F6, F24 ;
- choix de l'échantillonneur d'une texture (`TextureAssetDocumentPanel.CreateChoiceRow :398`) → F16 ;
- boutons d'action dans l'Inspector (Save / Reload du son) → ligne libre F45.

Le nouveau contrôle doit couvrir ces lignes ; leur migration n'est faite qu'après la fusion de cette branche.

## 3. Proposition d'architecture

Nom de travail : **`MGInspector`** (à confirmer, Q2 du plan). Nouveau contrôle dans `MGUI.Core/UI/Inspector/`, à côté de `MGPropertyGrid`, qui reste inchangé.

### 3.1 Trois couches

1. **Modèle (sans UI)** : un arbre de nœuds construit une fois par sélection.
   - `InspectorNode` : `Id` (chemin stable, ex. `Transform/Position`), `DisplayName`, `ToolTip`, `Depth`, `IsExpanded`, `Children`.
   - Sortes : `Category` (en-tête de groupe), `Group` (sous-groupe, ex. « Avancé »), `Property` (porte un `IInspectorProperty`), `CustomRow` (élément fourni par l'hôte, pleine largeur ou colonne valeur), `Decorator` (titre, espace).
   - `IInspectorProperty` : `ValueType`, `EditorKey`, `GetValue()`, `TrySetValue(object)` (renvoie l'échec sans exception), `IsReadOnly`, `IsEnabled`, `HasMixedValues`, `CanResetToDefault`, `ResetToDefault()`, `Metadata` (plage, pas, multiligne…). Implémentée par l'hôte ; MGUI fournit une implémentation par réflexion qui réutilise `MGPropertyGridDescriptorCache`.
   - **Bâtisseur** façon `IDetailLayoutBuilder` (UE-QS) : `builder.Category("Transform").Property(p).Group("Advanced", collapsed: true).CustomRow(element)`. Un fournisseur par réflexion remplit le bâtisseur depuis les attributs .NET (`Category`, `DisplayName`, `Description`, `Browsable`, `ReadOnly`, `DefaultValue`).
2. **Éditeurs de valeur** : contrat **public** `IInspectorValueEditor` (dérivé du contrat interne actuel : `Element`, `IsEditing`, `Bind(IInspectorProperty)`, `Refresh(force)`, `SetReadOnly`, `SetMixed`, `ApplyTheme`, `Unbind`), fabriques enregistrées par `EditorKey` ou par type dans un `InspectorEditorRegistry` (instance par contrôle, défauts MGUI : bool, entiers, flottants, texte, énumération, couleur, Vector2/3/4 à axes colorés, lecture seule). L'hôte ajoute les siens (sélecteur d'asset CasaEngine avec vignette). Les éditeurs sont **mis en commun par clé** et réattachés (`Bind`/`Unbind`) au lieu d'être recréés à chaque sélection.
3. **Vue** : `MGInspector`.
   - Liste **aplatie** des nœuds visibles (dépliés et passant le filtre), recalculée seulement sur dépliage, filtre ou nouvelle sélection, dans une `List<>` conservée (`Clear()`).
   - Ligne = retrait (`Depth × IndentWidth`) + flèche si enfants + libellé | séparateur | éditeur | colonne fixe de réinitialisation. La largeur de libellé est **une** valeur du contrôle (pixels ou fraction, Q8) ; le séparateur est une poignée dessinée par le contrôle, avec capture souris ; changer la largeur invalide l'arrangement des lignes (pas leur mesure verticale).
   - Grisé : `IsEnabled == false` → libellé et éditeur désactivés, hit-test ignoré.
   - Valeur modifiée : flèche ↶ visible si `CanResetToDefault`, clic → `ResetToDefault()`.
   - Recherche : texte comparé, sans tenir compte de la casse et sans allocation, aux noms affichés calculés une fois à la construction ; les ancêtres d'un résultat restent visibles et dépliés temporairement, sans toucher l'état replié enregistré.
   - État replié : `IInspectorExpansionStore` fourni par l'hôte, clé = `Id` du nœud préfixé d'un contexte (ex. type du composant). Défaut MGUI : dictionnaire en mémoire.

### 3.2 Virtualisation

Les inspecteurs du moteur comptent des dizaines à quelques centaines de lignes ; certaines lignes sont plus hautes (vignette d'asset, courbe, liste). `VirtualizingStackPanel` exige une hauteur uniforme : inutilisable tel quel. Deux voies (Q3) :

- **(a) recommandée en V1** : tous les nœuds d'une sélection ont leur ligne, mais le contenu d'un groupe replié n'est créé qu'à son premier dépliage, et les lignes hors du viewport ne sont ni mises à jour, ni dessinées, ni parcourues par le hit-test (même mécanisme que `PropertyGridRowsPanel`). Les éditeurs sont réutilisés d'une sélection à l'autre.
- **(b)** vraie virtualisation à hauteur variable : décalages cumulés en cache, lignes réalisées seulement dans le viewport, recyclées par clé d'éditeur. Plus de code et de risques (focus d'un champ en cours d'édition qui sort de la vue) ; à réserver si la mesure de (a) le justifie.

### 3.3 Règles MGUI respectées

- Aucune allocation dans `Update`, `Draw`, layout et input : listes conservées, boucles `for`, chaînes d'affichage précalculées, délégués d'événement mis en cache, pas de LINQ ni de closure par frame ; un test d'allocation (patron `MGUI.Tests` existant) sur défilement, survol, glisser du séparateur.
- Toute propriété qui change une taille (largeur de libellé, retrait, police, visibilité d'une ligne, dépliage, filtre) invalide le layout ; rien n'est reconstruit par frame.
- Rafraîchissement des valeurs : comme `RefreshVisibleValues`, seulement les lignes visibles, seulement si la valeur a changé, jamais une ligne en cours d'édition.
- Hit-test : z-order, visibilité, état activé, clipping du `MGScrollViewer` ; capture souris pour le séparateur ; focus clavier unique (Tab passe d'éditeur en éditeur visible).
- Thème : nouvelle section `MGThemeInspectorSettings` (couleurs d'en-tête, retrait, couleurs X/Y/Z, flèche de réinitialisation), invalidation de layout ciblée comme `MGPropertyGrid.GetThemeInvalidation`.
- Annulation hors de MGUI : `TrySetValue` de l'hôte passe par `EditorHistoryService` ; MGUI ne tient aucune pile.

### 3.4 Côté CasaEngine

- `CasaEngine.Editor/Inspector/` : implémentations `IInspectorProperty` sur un composant / un asset qui passent par l'historique (une entrée par commit), éditeur d'asset (réutilise `AssetSelector` + vignette), magasin d'état replié et de largeur de libellé dans un fichier de réglages utilisateur de l'éditeur (Q7).
- Migration progressive : section générique de `ComponentEditorBase`, puis Transform, puis la coque de `EntityDetailsPanel`, puis Material ; les autres inspecteurs d'asset dans un plan suivant.
- Le runtime ne dépend pas de MGUI : métadonnées par attributs .NET standard (`System.ComponentModel`), complétés par des attributs neutres du runtime CasaEngine pour la plage, le pas et la section avancée (décision D11 du plan, 2026-12-11).
