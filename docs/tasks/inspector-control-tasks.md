# Plan agent IA — Contrôle Inspector MGUI (property grid + arbre + expanders)

Plan d'exécution du chantier décrit dans [inspector-control-analysis.md](../audits/inspector-control-analysis.md) (fonctionnalités F1 à F52 avec sources, état actuel, architecture proposée).
**Statut : Q1 à Q11 tranchées le 2026-12-11 (D1 à D11) ; en attente de l'approbation du plan.** Aucune modification de code avant.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Livrer dans MGUI un contrôle d'inspection réutilisable, sur le modèle des panneaux *Details* d'Unreal et *Inspector* d'Unity : groupes et sous-groupes repliables en arbre, deux colonnes libellé / valeur avec séparateur commun déplaçable, éditeurs de valeur enregistrables par type (dont vecteurs X/Y/Z colorés, énumérations, sélecteur d'asset avec vignette), propriétés indentées et grisées, réinitialisation à la valeur par défaut, recherche, état replié persisté, sans allocation dans layout, input et draw. Puis l'adopter dans l'Inspector de l'éditeur CasaEngine pour l'entité, ses composants et le matériau.

Fonctionnalités de la V1 : celles notées P1 dans l'analyse (F1, F2, F4 à F7, F11, F13, F15, F16, F18, F21, F24, F26, F31, F33, F37, F42, F44 à F46, F48, F51).

## État vérifié du dépôt (2026-12-11)

- `main` `62897f838` ; `MGUI` `develop` `466b7c7a` (le checkout principal a `MGUI` sur `e9441360`, branche `fix/deferred-keyboard-focus` de l'auteur). L'arbre de travail principal montre `MGUI` modifié (` M MGUI`), `.vscode/settings.json` et `Projects/SampleProject/.casaeditor/viewport.editor.json` non suivis : changements de l'auteur, **jamais indexés**.
- `MGPropertyGrid` existe (`MGUI/MGUI.Core/UI/MGPropertyGrid.cs`), avec un plan MGUI à 4 tâches ⚪ (`MGUI/docs/Tasks/propertygrid-tasks.md`) ; aucun inspecteur de CasaEngine ne l'utilise (`rg MGPropertyGrid` hors `MGUI/`).
- `EntityDetailsPanel` et `ComponentEditors/` construisent des grilles 2 colonnes à libellé fixe de 160 px ; les inspecteurs d'asset ont chacun leurs lignes faites à la main (détail : analyse §2.2).
- `VirtualizingStackPanel` impose une hauteur d'élément uniforme (`MGUI/MGUI.Core/UI/Containers/VirtualizingStackPanel.cs`, résumé de classe).
- Branche `chantier/asset-preview-standardization` non fusionnée, worktree séparé : elle ajoute des lignes d'Inspector faites à la main (analyse §2.4). ADR-0300 y est réservée ; ce plan prévoit **ADR-0301** côté CasaEngine et **ADR-0042** dans MGUI.

## Questions à l'auteur (à trancher avant approbation)

| Réf | Question | Options | Recommandation |
|---|---|---|---|
| Q1 | Nouveau contrôle ou extension de `MGPropertyGrid` ? | (a) nouveau contrôle à côté, `MGPropertyGrid` inchangé, son plan MGUI marqué « remplacé » ; (b) faire évoluer `MGPropertyGrid` (son API publique `SelectedObject` / `LabelColumnWidth` gardée) | (a) : le modèle en arbre, les éditeurs publics et la liaison par l'hôte changent trop sa structure |
| Q2 | Nom du contrôle | `MGInspector`, `MGDetailsView`, `MGPropertyTree` | `MGInspector` |
| Q3 | Virtualisation en V1 | (a) culling des lignes hors vue + création paresseuse des groupes repliés + réutilisation des éditeurs ; (b) vraie virtualisation à hauteur variable | (a), avec mesure ; (b) seulement si la mesure le justifie |
| Q4 | Annulation | (a) chez l'hôte, via la liaison de propriété (`EditorHistoryService`) ; (b) pile dans MGUI, comme le prévoyait la tâche 3 du plan MGUI | (a) : l'éditeur a déjà son historique |
| Q5 | Multi-sélection | (a) modèle et affichage « valeur mixte » prêts en V1, sélection multiple de l'éditeur hors chantier ; (b) multi-édition complète dans ce chantier | (a) : l'éditeur est aujourd'hui à sélection unique |
| Q6 | Périmètre de migration de la V1 | (a) entité + composants + Material ; (b) (a) + tous les inspecteurs d'asset ; (c) seulement la section générique des composants | (a) ; le reste dans un plan suivant, après fusion de la branche aperçus |
| Q7 | Persistance de l'état replié et de la largeur de libellé | (a) fichier de réglages par utilisateur et par projet, à côté de `viewport.editor.json` dans `.casaeditor/` ; (b) réglages globaux de l'éditeur ; (c) mémoire de session seulement | (a) |
| Q8 | Largeur de la colonne libellé | (a) fraction de la largeur (Unreal) ; (b) pixels (Unity `labelWidth`) ; (c) pixels avec minimum et maximum en fraction | (c) |
| Q9 | Métadonnées non couvertes par `System.ComponentModel` (plage, pas, section avancée, info-bulle longue) | (a) attributs neutres dans le runtime CasaEngine (`CasaEngine.Core`), lus par l'éditeur ; (b) table de métadonnées côté éditeur par type, runtime intouché ; (c) rien en V1 | (b) en V1, (a) à décider plus tard |
| Q10 | Ordre avec la branche `chantier/asset-preview-standardization` | (a) phase 1 (MGUI) tout de suite, phase 2 (CasaEngine) après sa fusion ; (b) les deux tout de suite, conflits à gérer | (a) |
| Q11 | Démonstration | (a) page dans `MGUI.Samples` + l'Inspector de l'éditeur ; (b) l'éditeur seulement | (a) (règle MGUI : toute nouvelle feature dans un sample) |

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Q1 (2026-12-11) : nouveau contrôle à côté de `MGPropertyGrid`, qui reste inchangé ; le plan MGUI `propertygrid-tasks.md` est marqué « remplacé ». |
| D2 | Q2 : nom `MGInspector`. |
| D3 | Q3 : pas de virtualisation à hauteur variable en V1 : culling des lignes hors vue, création paresseuse des groupes repliés, réutilisation des éditeurs ; mesure à l'appui. |
| D4 | Q4 : annulation chez l'hôte, via la liaison de propriété et `EditorHistoryService` ; aucune pile dans MGUI. |
| D5 | Q5 : modèle et affichage « valeur mixte » prêts en V1 ; sélection multiple de l'éditeur hors chantier. |
| D6 | Q6 : migration V1 = entité, composants, matériau ; les autres inspecteurs dans un plan suivant. |
| D7 | Q7 : état replié et largeur de libellé dans un fichier par utilisateur et par projet sous `.casaeditor/`. |
| D8 | Q8 : largeur de libellé en pixels, bornée par un minimum et un maximum exprimés en fraction de la largeur. |
| D9 | Q10 : phase 1 (MGUI) tout de suite ; phase 2 (éditeur) après fusion de `chantier/asset-preview-standardization`. |
| D10 | Q11 : page dans `MGUI.Samples` et Inspector de l'éditeur. |
| D11 | Q9 (2026-12-11) : les métadonnées absentes de `System.ComponentModel` sont des attributs du runtime CasaEngine, posés sur la propriété (comme `[Range]` d'Unity) : plage min / max, pas, section avancée. Attributs neutres, sans dépendance à MGUI ni à l'éditeur, lus par l'éditeur ; ajout d'API publique additif, consigné dans ADR-0301. |

## Règles d'exécution pour l'agent

- **Branches dédiées, dans un worktree séparé** `D:/development/repo/CasaEngineMonogame-inspector` (le checkout principal est partagé, on n'y change pas de branche) : `chantier/inspector-control` dans CasaEngine, créée depuis `main` ; `MGUI` y est un worktree du dépôt MGUI sur `feature/inspector-control`, créée depuis `develop` ; `NvgSharp` un worktree détaché sur le commit enregistré. Les commits MGUI se font dans le sous-module (`git -C MGUI`), selon ses règles ; la référence du sous-module n'est mise à jour ici qu'à la tâche qui l'utilise. Ne jamais committer sur `main` ni `develop`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge reste une décision humaine.
- **Ne rien inventer** ; une fonctionnalité notée « non confirmé » dans l'analyse ne se spécifie pas sans source. Sinon : ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build obligatoire** avant ✅ : `dotnet build MGUI/MGUI.Tests/MGUI.Tests.csproj`, `dotnet build MGUI/MGUI.Samples/MGUI.Samples.csproj` pour la phase 1 ; `dotnet build CasaEngine.Editor.MonoGame.sln` pour la phase 2. **Tests** : `dotnet test MGUI/MGUI.Tests/MGUI.Tests.csproj --filter "FullyQualifiedName~Inspector"` ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès que la phase 2 touche du code testé. Baseline à relever avant la première tâche (un échec connu `EditorThemeAsset` côté CasaEngine).
- Le serveur MCP `casa-editor` verrouille les binaires de l'éditeur : l'arrêter avant un build.
- **Ne jamais indexer** les modifications préexistantes : `git add` fichier par fichier.
- **Langue** : plan en français ; code, commits, docs de `docs/` et ADR en anglais.
- Rappel MGUI : aucune allocation en layout, input, draw ; toute propriété de taille invalide le layout ; capture souris pour le glisser ; Push/Pop du clipping.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- Builds et tests ci-dessus verts (hors baseline relevée).
- Test d'allocation MGUI : zéro octet alloué par frame pendant défilement, survol, dépliage déjà réalisé et glisser du séparateur.
- Smoke : page Inspector de `MGUI.Samples` ; dans l'éditeur, sélectionner une entité avec Transform + StaticModel, replier un groupe, changer de sélection et revenir (groupe toujours replié), redémarrer l'éditeur (toujours replié), chercher « scale », modifier une valeur puis Ctrl+Z, réinitialiser une valeur.
- Revue indépendante (`verifier`) à la fin de chaque phase.

---

## Phase 0 — Décisions

### ✅ T0.1 — ADR MGUI et ADR CasaEngine

- Objectif : enregistrer les décisions Q1 à Q11 arbitrées.
- Fichiers : `MGUI/docs/decisions/0042-<titre>.md` + `MGUI/docs/decisions/README.md` (architecture du contrôle : modèle en arbre, éditeurs publics enregistrables, annulation chez l'hôte, virtualisation retenue) ; `docs/decisions/0301-<titre>.md` + `docs/decisions/README.md` (l'Inspector de l'éditeur adopte le contrôle, persistance, métadonnées) ; `MGUI/docs/Tasks/propertygrid-tasks.md` (statut selon Q1).
- Validation : `bash Tools/check-docs.sh --strict` sans nouvelle erreur.
- Commits : `docs(decisions): inspector control architecture` (MGUI) ; `docs(decisions): the editor inspector uses the MGUI inspector control` (CasaEngine).
- Note de validation (2026-12-11) : MGUI ADR-0042 `Accepted` (0041 est prise par l'ADR non fusionnée de `fix/deferred-keyboard-focus`), ADR-0301 `Proposed` (attributs `InspectorRangeAttribute`, `InspectorStepAttribute`, `InspectorAdvancedAttribute` dans `CasaEngine/Core/Inspection/`) ; `propertygrid-tasks.md` marqué remplacé ; `check-docs.sh --strict` : code de sortie 0.

---

## Phase 1 — Contrôle dans MGUI (sous-module, branche `feature/inspector-control`)

### ✅ T1.1 — Modèle et bâtisseur (sans UI)

- Objectif : `InspectorNode` (catégorie, groupe, propriété, ligne libre, décorateur), `IInspectorProperty`, bâtisseur fluide, fournisseur par réflexion réutilisant `MGPropertyGridDescriptorCache` (`Category`, `DisplayName`, `Description`, `Browsable`, `ReadOnly`, `DefaultValue`), identifiants de chemin stables, aplatissement des nœuds visibles dans une liste conservée.
- Fichiers : `MGUI/MGUI.Core/UI/Inspector/*.cs` ; `MGUI/MGUI.Tests/Inspector/InspectorModelTests.cs`.
- Validation : tests (ordre stable, chemins uniques, aplatissement selon dépliage, `[Browsable(false)]` exclu, lecture seule détectée).
- Commit : `feat(inspector): add the inspector node model and builder`
- Note de validation (2026-12-11) : MGUI `86e34c73` ; 9 tests `InspectorModelTests` verts, dont l'aplatissement sans allocation. Écart : le fournisseur par réflexion a son propre cache par type avec accesseurs typés (`MGPropertyGridDescriptorCache` ne connaît que six sortes et lit en boxing) ; ADR-0042 corrigée dans le même commit. `IInspectorExpansionStore` et son défaut en mémoire sont livrés ici (nécessaires à l'aplatissement) ; `IInspectorValueWriter` permet à l'hôte d'enregistrer l'annulation autour de chaque écriture.

### ✅ T1.2 — Contrôle `MGInspector` : arbre, deux colonnes, séparateur

- Objectif : vue sur le modèle ; en-têtes de catégorie et de groupe repliables (F1, F2), retrait par profondeur (F6), libellé / valeur avec largeur commune et séparateur déplaçable à capture souris (F4, F5), colonne fixe de réinitialisation, lignes grisées (F7), info-bulles (F48), lignes libres (F45), culling hors viewport et création paresseuse des groupes repliés (selon Q3), section de thème `MGThemeInspectorSettings` et template.
- Fichiers : `MGUI/MGUI.Core/UI/Inspector/MGInspector.cs` et voisins, `MGTheme.cs`, catalogue de templates, `MGElementType` ; tests d'intégration.
- Validation : tests de layout (largeur commune après glisser, invalidation sur changement de largeur, retrait, ligne repliée absente du hit-test) ; test d'allocation.
- Commit : `feat(inspector): add the inspector control with a shared label column`
- Note de validation (2026-12-11) : MGUI `2d868dc5` ; 8 tests `InspectorControlTests` verts (colonne commune quelle que soit la profondeur, borne en fraction, clic d'en-tête et état gardé d'un arbre à l'autre, glisser du séparateur à la souris, grisé et bouton de réinitialisation, rafraîchissement sans allocation, éditeurs libérés) ; suite MGUI complète 5322/5322 ; `MGUI.Samples` compile. Écart : pas de section de thème `MGThemeInspectorSettings` ni de template ; les lignes lisent `MGThemePropertyGridSettings` (O5). Le contrat public `IInspectorValueEditor` et l'éditeur texte de repli sont livrés ici. Vue à l'écran faite avec le sample de T1.5.

### ✅ T1.3 — Éditeurs de valeur publics et registre

- Objectif : contrat public `IInspectorValueEditor`, `InspectorEditorRegistry` par contrôle, mise en commun par clé ; éditeurs par défaut : bool, entiers, flottants, texte, énumération en combo (F16), couleur (F21), Vector2/3/4 à axes colorés et commit atomique (F18), lecture seule (F26) ; affichage « valeur mixte » (préparation F41).
- Fichiers : `MGUI/MGUI.Core/UI/Inspector/Editors/*.cs` ; tests.
- Validation : commit seulement si la valeur change, saisie invalide refusée sans setter, éditeur réutilisé après changement de sélection, rafraîchissement sans perturber une édition en cours.
- Commit : `feat(inspector): add the value editor registry and default editors`
- Note de validation (2026-12-11) : MGUI `a97f224c` (`feat(inspector): add typed value editors and an editor registry`) et `1ab65802` (test de saisie) ; 9 tests `InspectorEditorTests` verts (choix par type et par clé, écriture par l'éditeur, texte invalide refusé, bornes de métadonnées, valeur mixte « — », lecture seule, réutilisation d'un arbre à l'autre, texte en cours de saisie non écrasé par un rafraîchissement et validé à la perte du focus, rafraîchissement sans allocation) ; suite MGUI 5330/5330. Écarts : fichiers dans `Inspector/` (pas de sous-dossier `Editors/`) ; repli en texte lecture seule typé `InspectorReadOnlyTextEditor<T>` (l'éditeur non typé mettait la valeur en boîte à chaque rafraîchissement) ; `InspectorProperty<T>.WithMixedValues` ajouté pour la valeur mixte.

### ✅ T1.4 — Réinitialisation, recherche, état replié

- Objectif : flèche ↶ visible si `CanResetToDefault` (F31) ; champ de recherche optionnel en tête, filtre sans allocation par frappe au-delà du texte saisi, ancêtres visibles (F37) ; `IInspectorExpansionStore` avec défaut en mémoire (F33) ; largeur de libellé exposée pour persistance.
- Fichiers : `MGUI/MGUI.Core/UI/Inspector/*.cs` ; tests.
- Validation : tests (filtre et effacement, état replié non modifié par la recherche, restauration de l'état replié à la reconstruction).
- Commit : `feat(inspector): add reset to default, search and expansion state`
- Note de validation (2026-12-11) : MGUI `5eeace92` (`feat(inspector): add search, and test reset to default`) ; le bouton de réinitialisation et `IInspectorExpansionStore` étaient livrés en T1.1-T1.2, `LabelColumnWidth` et `LabelColumnWidthChanged` exposent la largeur à persister. 6 tests `InspectorSearchTests` verts (correspondances avec ancêtres dans un groupe replié, catégorie correspondante entière, recherche sur le nom affiché, effacement qui rend l'état replié inchangé, champ de recherche, clic sur ↶ qui écrit la valeur par défaut, filtre sans allocation) ; suite MGUI 5337/5337. Choix : pendant la recherche tout est affiché déplié et un clic d'en-tête est ignoré. Portée réduite : seul le filtre du modèle (`CollectMatching`) est sans allocation ; chaque frappe reconstruit les lignes visibles du panneau, qui alloue (O8).

### ✅ T1.5 — Sample et documentation MGUI

- Objectif : page `Inspector` dans `MGUI.Samples` (toutes les fonctionnalités de la V1, objet de démonstration avec vecteurs, énumérations, groupe avancé, ligne grisée) ; section dans `MGUI/docs/controls-architecture.md`.
- Validation : build Samples ; lancement de la page, observation listée dans la note de tâche (🧪 si la vue manque).
- Commit : `docs(inspector): add the inspector sample and architecture notes`
- Note de validation (2026-12-11) : MGUI `a9d14b2a` ; `MGUI.Samples` compile ; page lancée et observée (thème Dark_Blue) : catégories repliées au clic et état gardé au changement d'objet, largeur de colonne gardée, séparateur déplacé à la souris, vecteurs à axes colorés, flèche ↶ sur Position et Tint (différents de leur défaut), Shadow Distance grisé quand Cast Shadows est décoché, recherche « damp » qui montre Physics > Damping, ligne personnalisée « Reset Transform ». Défaut constaté hors chantier : le texte de `MGColorField` est illisible en thème sombre (bande de texte claire codée en dur, `MGColorField.cs:398`, texte à la couleur du thème) ; il touche aussi `MGPropertyGrid` (O6). Revue `verifier` de la phase 1 : CONFIRMED (builds, 5337/5337 tests, critères T1.1-T1.4, règles de chemin chaud) ; deux P3 et des P4 reportés en O7-O9.

---

## Phase 2 — Adoption dans l'éditeur CasaEngine (branche `chantier/inspector-control`, après fusion de la branche aperçus si Q10 = (a))

### ✅ T2.0 — Attributs d'inspection dans le runtime (D11)

- Objectif : attributs additifs pour la plage (min, max), le pas et la section avancée, dans le projet `CasaEngine`, dossier `CasaEngine/Core/` à côté de `Core/Serialization/SerializedPropertyAttribute.cs` (nom exact du dossier et des attributs fixé dans ADR-0301) ; aucune référence à MGUI ni à l'éditeur ; doc XML courte ; aucun changement de sérialisation.
- Fichiers : nouveaux fichiers d'attributs ; quelques propriétés de composants annotées pour la démonstration (Light, Camera : liste dans la note de tâche).
- Validation : `dotnet build CasaEngine.MonoGame.sln` ; tests `CasaEngine.Tests` (attribut lu sur une propriété annotée, valeurs invalides min > max refusées à la construction).
- Commit : `feat(engine): add inspector metadata attributes for component properties`
- Résultat : `InspectorRangeAttribute`, `InspectorStepAttribute`, `InspectorAdvancedAttribute` dans `CasaEngine/Core/Inspection/` ; annotées : Light (`Intensity` pas 0,1 ; angles de cône 0–89 ; `SpecularColor` avancé), caméra perspective (`FieldOfView` 0,1–π−0,1 ; `PictureOffset`, `PictureScale` avancés). Le runtime référence déjà MGUI pour l'UI des jeux : la neutralité tient au code des attributs (aucun `using` MGUI ou éditeur), pas à l'assemblage.

### ✅ T2.1 — Référence du sous-module et liaisons éditeur

- Objectif : référence `MGUI` sur `feature/inspector-control` ; `CasaEngine.Editor/Inspector/` : `IInspectorProperty` sur composant et sur asset qui passent par `EditorHistoryService` (une entrée par commit, F42), éditeur d'asset avec vignette sur `AssetSelector` (F24), magasin d'état replié et de largeur de libellé (D7), lecture des attributs de T2.0 vers les métadonnées du modèle MGUI (curseur si plage, groupe « Advanced » si section avancée).
- Validation : build éditeur ; tests `CasaEngine.Tests` (commit → entrée d'historique, annulation restaure, valeur inchangée → pas d'entrée).
- Commit : `feat(editor): bind the inspector control to the editor history`
- Résultat : MGUI `25336788` ajoute `InspectorReflectionOptions.EditorKeyResolver` et `InspectorReflection.AddProperties(InspectorNodeBuilder, ...)` (propriétés sous un nœud de l'hôte). Côté éditeur, `CasaEngine.Editor/Inspector/` : `EditorInspectorValueWriter` (une entrée d'historique par valeur, aucune si inchangée, refus pendant le Play), `EditorInspectorOptions` (filtre identique à `EditorPropertyRules`, attributs de T2.0 vers métadonnées et groupe « Advanced », clé `asset` pour un `Guid` `...AssetId`, clé `color` pour un `Vector3` coloré, registre avec l'éditeur d'asset), `EditorAssetValueEditor` (sur `AssetSelector`, sans vignette : O11), `EditorInspectorSettings` (`.casaeditor/inspector.editor.json`, état replié et largeur de libellé par inspecteur). Une plage borne la valeur mais n'affiche pas de curseur, et le pas n'est pas utilisé (O12).

### ✅ T2.2 — Composants : section générique et Transform

- Objectif : `ComponentEditorBase.CreateGenericSection` et `TransformComponentEditor` produisent des nœuds du bâtisseur au lieu de grilles ; le type → éditeur codé en dur (`CreatePropertyEditor`) passe au registre. Les éditeurs de composants spécialisés restants deviennent des lignes libres en attendant.
- Validation : build, tests ; smoke éditeur (édition Transform, annulation, recherche).
- Commit : `refactor(editor): show component properties in the inspector control`
- Résultat : `ComponentEditorBase` construit un `InspectorTree` (`BuildTree`, `BuildInspector`) ; `AddGenericSection` passe par `InspectorReflection` et `EditorInspectorOptions` (le type → éditeur codé en dur `CreatePropertyEditor` est supprimé) ; `CreateProperty<T>` relie une ligne par délégués à `ApplyValueChange` (historique, refus pendant le Play). Transform (position, rotation lacet/tangage/roulis, échelle), Light (section par réflexion filtrée selon le type, reconstruction quand le type change, y compris à l'annulation) et Camera (champ de vision borné par `InspectorRange`, plans proches et lointains avec leurs minimums) sont des nœuds ; Physics, StaticModel et SubMesh gardent leurs grilles dans une ligne libre par section (`ComponentSection`). `EntityDetailsPanel.Update` rafraîchit les valeurs visibles à chaque frame. Tests : `ComponentEditorInspectorTests` (5). Défaut existant relevé, non corrigé : `GetYawPitchRoll` ne relit pas l'angle écrit par `CreateFromYawPitchRoll` (lacet 0,5 relu 1,07), comme avec l'ancien `Vector3Editor` (O13).

### 🧪 T2.3 — Coque de l'Inspector d'entité

- Objectif : `EntityDetailsPanel` héberge un seul `MGInspector` (arbre des composants gardé, F13, F51) ; groupes par composant, état replié persisté par type de composant ; éditeurs spécialisés (Camera, Light, Physics, StaticModel) migrés ou gardés en lignes libres selon leur taille, liste dans la note de tâche.
- Validation : build, tests, smoke complet de la validation globale.
- Commit : `refactor(editor): host the entity inspector in the inspector control`
- Résultat : `EntityDetailsPanel` garde un seul `MGInspector` (champ de recherche visible) pour le composant sélectionné, à côté de l'arbre des composants ; les lignes du monde et de l'entité (script, modes de jeu, visibilité) restent dans l'ancienne pile, hors du contrôle. L'état replié est rangé par type de composant (`entity:<type>`) et la largeur de libellé est partagée (`entity`), dans `.casaeditor/inspector.editor.json`, écrit une seconde après le dernier changement. Transform a des valeurs par défaut (position et rotation nulles, échelle 1), donc un bouton de réinitialisation. Les éditeurs spécialisés (Physics, StaticModel, SubMesh) restent en lignes libres. Tests : `EntityDetailsInspectorTests` (5) ; tests `EntityDetails` existants verts.
- Revue `verifier` (2026-12-11) : REFUTED sur un P2 introduit en T2.1 (une largeur hors des entiers 64 bits dans `inspector.editor.json` levait `OverflowException` au chargement) ; corrigé avec trois P3 : réglages partagés par les deux panneaux d'entité (monde et inspecteur d'asset d'entité, qui reçoit aussi `Update`), aucune sauvegarde vers un dossier de projet vide, pas de valeur par défaut sur la rotation (bouton de réinitialisation permanent à cause d'O13). Différés (P4) : un `HistoryContext` changé après `BuildTree` n'atteint pas les lignes par réflexion (aucun chemin de production) ; Light `Intensity` et `Range` ont perdu le minimum 0 et le pas 0,5 des anciens champs (le setter borne toujours ; une saisie négative à 0 ajoute une entrée sans effet).
- Retours de l'auteur (2026-12-12) : les cases de flèche, de valeur et de réinitialisation des lignes n'ont plus la bordure noire de 1 px par défaut de `MGBorder` (rectangle avant les libellés, contour du triangle, trait vertical de fin) ; le texte « N component(s) » sous l'arbre des composants est retiré. Second retour : ces choix de style appartiennent au thème `Dark` de MGUI, pas au code ni à l'éditeur ; cinq valeurs de thème (`CategoryHeaderBorderBrush`/`Thickness`, `CellBorderBrush`/`Thickness`, `CellBackground`) gardent l'ancien rendu par défaut, et le thème `Dark` retire bordures et fond (en-têtes compris) et passe les séparateurs de lignes au noir. Troisième retour : les séparateurs de `MGPropertyGrid` restent gris (`InspectorRowSeparatorBrush` noir, propre à l'Inspector) et un trait noir sépare chaque en-tête de ses lignes.
- Reste : smoke manuel dans l'éditeur (replier un groupe, changer de sélection et revenir, redémarrer, chercher « scale », modifier puis Ctrl+Z, réinitialiser) non lancé par l'agent.

### 🧪 T2.4 — Inspector de matériau

- Objectif : `MaterialAssetInspectorPanel` sur le contrôle ; ses badges Override / Inherited / Default et sa réinitialisation passent par `CanResetToDefault` et une marque de valeur surchargée.
- Validation : build, tests, smoke (surcharger, réinitialiser, annuler).
- Commit : `refactor(editor): show the material inspector in the inspector control`
- Prérequis levé (2026-12-12) : `main` (aperçus d'assets fusionnés) fusionné dans la branche, conflit seulement sur l'index des ADR.
- Résultat : MGUI `3dda6bc9` ajoute `IInspectorProperty.IsOverridden` (membre d'interface par défaut, faux) : une ligne surchargée affiche son libellé en gras. Le panneau garde chargement, sauvegarde, historique, aperçu et commandes à distance ; son contenu est un `MGInspector` avec recherche, une catégorie par section du registre. Chaque propriété est une `MaterialInspectorProperty<T>` : valeur effective (locale, sinon du parent, sinon défaut de la définition), `CanResetToDefault` et `IsOverridden` vrais quand le matériau fixe la valeur, réinitialisation = retrait de la surcharge (entrée d'historique « Reset … », comme l'ancien bouton). Éditeurs : curseur (`Slider`), drop-down des options (enum), sélecteur d'asset filtré par type (texture), couleur (`Color` et `Vector3` `ColorPicker`), vecteurs 2 et 4 avec champs par axe (avant : un champ texte), texte validé à Entrée ou à la perte du focus (avant : à chaque frappe ; un texte vide retire toujours la surcharge). Les badges et le texte « From … » sont remplacés par le libellé en gras et une infobulle qui nomme ce que retrouve une réinitialisation (parent ou défaut de la définition). Tests : `MaterialInspectorPanelTests` (3) ; 362 tests `Material` verts.
- Écarts : l'état replié des sections n'est pas sauvegardé (magasin en mémoire, contrairement à l'Inspector d'entité) ; l'infobulle d'héritage est calculée au chargement du matériau.
- Reste : smoke manuel (surcharger, réinitialiser, annuler) non lancé par l'agent.
- Retour de l'auteur (2026-12-12) : les traits horizontaux de l'Inspector (séparateurs de lignes, trait sous les en-têtes) doivent être gris clair comme le trait vertical. MGUI `aa674505` : thème `Dark`, `InspectorRowSeparatorBrush` et `CategoryHeaderBorderBrush` à rgb(70,70,70), couleur du séparateur de colonnes.

### ✅ T2.5 — Documentation éditeur et vérification

- Objectif : `docs/editor/` (nouveau document ou section de l'Inspector, en-tête `Status` / `Verified against` / `Summary` / `Code`), index ; revue `verifier` sur la phase 2.
- Validation : `bash Tools/check-docs.sh --strict` ; verdict CONFIRMED.
- Commit : `docs(editor): document the inspector control adoption`
- Résultat : `docs/editor/editor-inspector.md` (Partial) et son entrée dans `docs/editor/README.md` ; `check-docs.sh --strict` : 0 violation. Revue `verifier` (2026-12-12) des retouches de thème, de la marque surchargée et de T2.4 : CONFIRMED ; MGUI 5360/5360, CasaEngine.Tests 11222/11223 (un test de temporisation audio, hors chantier, vert en relance), build éditeur sans erreur. Sondes : changement de thème à chaud, panneau sans matériau, enum / Vector2 / Vector4 / String, historique et refaire, commandes à distance, réutilisation des éditeurs d'un matériau à l'autre. Deux remarques différées (O14, O15).

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Fonctionnalités P2 (F3, F8, F10, F12, F14, F19, F22, F25, F27, F32, F34, F38, F41, F43, F50) : plan suivant, à prioriser par l'auteur | après T2.5 |
| O2 | Migration des inspecteurs Particle, Sprite, Sound, UIScreen, Animation2d, Cutscene, TileMap et des lignes ajoutées par la branche aperçus (analyse §2.4) | plan suivant |
| O3 | Sound ne passe pas par l'historique (déduit, à confirmer en lisant `SoundAssetInspectorPanel.ApplyChange`) : hors chantier, à signaler | — |
| O6 | ✅ Résolu le 2026-12-11 (MGUI `6f827c98`) : `MGColorField` a ses propres couleurs de bande de texte, texte sombre par défaut ; vérifié à l'écran dans le sample Inspector (thème Dark_Blue) | — |
| O7 | ✅ Résolu le 2026-12-11 (MGUI `531e103e`) : « NaN » refusé par les champs numériques et les axes de vecteur ; l'infini reste borné | — |
| O8 | Une frappe de recherche ou un repli reconstruit les lignes visibles (`TryRemoveAll` puis ajout) : environ 20 Ko par ligne visible, coût existant de MGUI ; viser une mise à jour incrémentale de la liste | Plan suivant |
| O9 | ✅ Résolu le 2026-12-11 (MGUI `531e103e`) : comparaison sans boxing des structs sans `IEquatable<T>` ni référence (`InspectorValueComparer<T>` ; une struct avec références reste en boxing, limite documentée) ; énumération dans l'ordre de déclaration sans valeur répétée ; `/` d'une `Category` gardé dans le nom affiché ; texte en cours de saisie validé quand l'arbre change ; `IInspectorMultiTargetProperty<T>` pour l'axe d'un vecteur mixte. Une première version validait le texte dans `Unbind` et rappelait l'hôte depuis le setter de `Tree` (récursion, P2 trouvé par la revue) : corrigé par MGUI `d9bcfe0b` (validation avant le remplacement des lignes, réentrance ignorée) ; revue de clôture `verifier` CONFIRMED, suite MGUI 5353/5353 | — |
| O10 | Après Entrée, si l'hôte reconstruit l'arbre dans son setter, l'éditeur qui a le focus peut être réutilisé pour une autre ligne du même type (pile LIFO) : le curseur saute de champ, sans écriture erronée. Antérieur aux correctifs (déjà présent en `a9d14b2a`) | Plan suivant |
| O11 | F24 : la vignette de l'asset n'est pas dans `AssetSelector` ; l'éditeur d'asset de l'Inspector montre le nom et le bouton Parcourir comme avant | Plan suivant |
| O12 | Une plage (`InspectorRange`) borne la valeur saisie mais l'éditeur numérique MGUI n'affiche pas de curseur, et le pas (`InspectorStep`) n'est lu par aucun éditeur (pas d'édition par glissement en V1, O4) | Plan suivant |
| O14 | ✅ Résolu le 2026-12-12 (MGUI `860d5ce9`) : `MGInspector.CommitPendingEdit()` valide le texte en cours ; le panneau de matériau l'appelle avant de charger un autre matériau (le texte va au matériau pour lequel il a été tapé) et avant le test `IsDirty` de `ReloadFromDisk` (le rechargement est refusé, la saisie gardée comme modification non sauvegardée). Tests : `MaterialInspectorPanelTests` (2 de plus), `InspectorFixesTests` | — |
| O15 | ✅ Résolu le 2026-12-12 (MGUI `aa674505`) : la doc XML de `CategoryHeaderBorderBrush` / `CategoryHeaderBorderThickness` ne parle plus que des en-têtes de catégorie | — |
| O13 | Défaut existant : la ligne Rotation relit l'orientation par `QuaternionExtension.GetYawPitchRoll`, qui ne rend pas les angles donnés à `Quaternion.CreateFromYawPitchRoll` (lacet 0,5 relu 1,07) ; déjà le cas avec l'ancien `Vector3Editor` | Hors chantier, à signaler |
| O5 | Section de thème propre à l'Inspector (`MGThemeInspectorSettings`, couleurs d'axes, retrait) : les lignes réutilisent les réglages de `MGPropertyGrid` en V1 | T1.5 ou plan suivant |
| O4 | Comportements Unreal / Unity « non confirmés » dans l'analyse (poignée du séparateur, édition par glissement, copier-coller) : source à trouver avant toute spécification | O1 |

## Hors périmètre

- Sélection multiple dans l'éditeur (Q5), matrice de propriétés, favoris, mode Debug, aide Ctrl+Alt, réordonnancement de listes, boutons segmentés.
- Toute modification de `MGPropertyGrid` (si Q1 = (a)).
- Changement de format sérialisé des composants ou des assets.
