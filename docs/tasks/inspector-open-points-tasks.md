# Plan agent IA — Points ouverts O2 à O9 de l'adoption de l'Inspector

Plan d'exécution des points ouverts O2 à O9 de [inspector-adoption-tasks.md](archive/inspector-adoption-tasks.md) (chantier fusionné dans `main` le 2026-12-13, `a88f16457`).
Les décisions D1 → D9 ci-dessous ont été arbitrées avec l'auteur le 2026-12-13 : **ce plan les applique, il ne les rediscute pas**.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Traiter les huit points différés de l'adoption de l'Inspector :

- un glissement de curseur fait une seule entrée d'annulation ;
- les nombres de cutscene signalent une saisie illisible et affichent vide une valeur facultative non définie ;
- les réglages de l'Inspector s'enregistrent sans dépendre du panneau d'entité ;
- une écriture refusée pendant le Play est journalisée ;
- Max distance d'un son a une case « No limit » ;
- enregistrer le mixeur ne fait plus perdre le focus ;
- l'annulation d'Animation2d ne laisse plus une fausse marque « modifié » ;
- les listes du composant de liaison de cutscene deviennent des propriétés de l'Inspector.

O5 et la première partie d'O6 sont clos sans code : le comportement est voulu.

## État vérifié du dépôt (2026-12-13)

- Branche `chantier/inspector-open-points` créée depuis `main` `a88f16457`, worktree `D:\development\repo\CasaEngineMonogame-inspector-open-points`, sous-modules initialisés (MGUI `b0101ebd` = `origin/develop`, NvgSharp `9c0da031`).
- Numéros libres : ADR-0316 (`origin/main` s'arrête à 0315 ; renumérotée ADR-0318 à la fusion, voir O2), MGUI ADR-0046 (`origin/develop` s'arrête à 0045). À revérifier à la fusion.
- **O2.**
  - `EditorSliderValueEditor` (`CasaEngine.Editor/Inspector/EditorSliderValueEditor.cs:26-32`) écrit à chaque `ValueChangedNonAlloc`.
  - Ce curseur sert au matériau (`MaterialAssetInspectorPanel.cs:354`, écriture par `EditorHistoryService.Current.Execute`, `:657`) et à AnimationClip (`AnimationClipPreviewPanel.cs:303`, `:310`, par `DocumentInspectorHistory`).
  - `MGSlider` expose `IsDraggingThumb` et des `DragStart`/`DragEnd` internes à son `MouseHandler` (`MGUI/MGUI.Core/UI/MGSlider.cs:438`, `:764`, `:773`).
  - `EditorHistoryStack` a déjà les transactions : `BeginTransaction`, `CommitTransaction`, `CancelTransaction` ; une transaction ouverte bloque `Undo`.
  - `EditorHistoryService` les relaie par contexte (`EditorHistoryService.cs:124-144`).
- **O3.**
  - `InspectorNumberEditor.TryCommitText` (`MGUI/MGUI.Core/UI/Inspector/InspectorValueEditors.cs:367-376`) rend `false` sur un texte illisible, et le champ réaffiche la valeur sans message. `InspectorVectorEditor` fait de même (`:780`).
  - `CutsceneDetailsPanel.CreateValueProperty<T>` (`CutsceneDetailsPanel.cs:434-445`) montre `defaultValue` quand une propriété facultative (`property.IsNullable`) n'a pas de valeur.
  - `CutsceneAssetInspectorPanel.LoadAsset` (`CutsceneAssetInspectorPanel.cs:1171`) remplace `_session` puis lève `DocumentChanged`, sans faire valider l'édition en cours du panneau de détails.
- **O4.**
  - Les réglages partagés sont écrits seulement par `EntityDetailsPanel.SaveInspectorSettingsWhenDue` (`EntityDetailsPanel.cs:665-692`), appelé depuis son `Update`.
  - Ils sont aussi écrits au changement de projet (`GetSharedInspectorSettings`, `:645-660`).
  - `GameEditor.OnExiting` (`GameEditor.cs:3413`) ne les écrit pas.
- **O6, refus pendant le Play.** `EditorHistoryService.Execute` journalise un avertissement quand l'historique est suspendu (`EditorHistoryService.cs:115-119`). Inventaire par `rg -n "IsSuspended" CasaEngine.Editor --glob "*.cs"`. Les propriétés de l'Inspector qui refusent en amont, sans rien journaliser, sont les suivantes :
  - `EditorInspectorValueWriter.Write`, `:55` ;
  - `ComponentEditorBase.CreateProperty`, `:102` : toutes les propriétés de composant construites par la base ;
  - `PhysicsComponentEditor`, `:87` (couleur de debug) et `:185` (texte facultatif) ;
  - `EntityDetailsPanel`, `:816`, `:895`, `:918`, `:1019`, `:1073` ;
  - `CutsceneBindingComponentEditor.CreateParameterProperty`, `:179`.
- **Pas un refus.** `DocumentInspectorHistory` applique le changement pendant le Play et rend `Untracked` (`DocumentInspectorHistory.cs:17-19`, `:98-110`, `:151-156`) ; le panneau marque alors son propre état modifié. C'est le chemin de Sound, Sprite, StaticModel et Texture, et ce chantier le laisse inchangé.
- **Hors Inspector.** Les verrous du mixeur pendant le Play (`AudioMixerPanel`, `AudioMixerBusDetailView`) et de la cutscene (`CutsceneAssetInspectorPanel.cs:1044`) ne sont pas des propriétés de l'Inspector : ils restent hors périmètre.
- **O7.**
  - `SoundAsset` lit `max_distance` avec `float.MaxValue` par défaut (`CasaEngine/Framework/Audio/SoundAsset.cs:295`).
  - La ligne affiche `min(MaxDistance, 100000)` sans réinitialisation, avec une aide « Max distance: no limit. » (`SoundAssetInspectorPanel.cs:666-680`).
  - `RefreshBusChoices` reconstruit l'arbre (`:285-294`).
- **O8.**
  - `AnimationHistorySnapshot.IsDirty` (`Animation2dAssetInspectorPanel.cs:145`) est capturé et rendu par `ApplyHistorySnapshot` (`SetDirty(snapshot.IsDirty)`).
  - L'état modifié vaut `_editorDirtyState.IsDirty(contexte) || panel.IsDirty` (`GameEditor.cs:7405`).
  - Conséquence : modifier, enregistrer, annuler puis refaire laisse `IsDirty` à `true` alors que l'historique est revenu au point enregistré.
- **O9.** `CutsceneBindingComponentEditor.AddCutsceneRow` et `AddRoleRow` (`CasaEngine.Editor/Controls/ComponentEditors/CutsceneBindingComponentEditor.cs:104-170`) posent un `MGComboBox` fait main dans `CustomRow`. Les paramètres sont déjà des propriétés.
- Arbre de travail du checkout principal : MGUI sur la branche de l'auteur `fix/deferred-keyboard-focus` et fichiers non suivis de l'auteur. Ce chantier n'y touche pas : tout se fait dans le worktree.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | **O2.** Un glissement de curseur est un **geste** : `EditorHistoryService.BeginGesture(description)` et `EndGesture()`. Pendant un geste, le premier `Execute` sur un contexte y ouvre une transaction, et les suivants s'y ajoutent. `EndGesture` valide toutes les transactions ouvertes par le geste, ce qui fait une entrée par contexte. `EditorSliderValueEditor` ouvre le geste au début du glissement du pouce et le ferme à la fin. Il le ferme aussi quand il est délié ou que le bouton est relâché hors de lui, pour qu'aucune transaction ne reste ouverte. Un clic sur la piste sans glissement reste une écriture simple. Comme le matériau, AnimationClip et `DocumentInspectorHistory` passent tous par `EditorHistoryService.Execute`, aucun appelant ne change. |
| D2 | **O3, réponse de l'auteur.** MGUI : un texte illisible dans un éditeur de nombre ou de vecteur réaffiche la valeur, comme avant, et montre un message sous la ligne, « '<texte>' is not a number. ». Le message s'efface à la prochaine validation réussie ou quand l'éditeur est délié. Il passe par un membre de `IInspectorValueEditor` que `InspectorRow` affiche, avec le style et le thème du message d'erreur d'ADR-0045. MGUI ADR-0046. |
| D3 | **O3, réponse de l'auteur.** Cutscene : une propriété facultative de sorte Number, Integer ou Byte s'affiche **vide** tant qu'elle n'a pas de valeur. Elle utilise un éditeur de nombre facultatif de l'éditeur, enregistré pour `float?`, `int?` et `byte?`. Le bouton de réinitialisation l'efface, et un texte vide validé l'efface aussi. Les autres sortes facultatives (booléen, énumération, couleur, vecteur) gardent l'affichage actuel : la valeur par défaut, effacée par la réinitialisation. Pas de boutons +/-. `CutsceneAssetInspectorPanel.LoadAsset` fait valider l'édition en cours avant de remplacer la session. |
| D4 | **O4.** L'écriture différée des réglages de l'Inspector quitte `EntityDetailsPanel` pour l'`Update` de `GameEditor`, avec le même délai d'une seconde. Les réglages sont aussi écrits dans `OnExiting`, une fois la fermeture acceptée. |
| D5 | **O6, deuxième partie.** Une écriture de l'Inspector refusée parce que l'historique est suspendu journalise le même avertissement que `EditorHistoryService.Execute`. Une méthode unique, `EditorHistoryService.RefuseWhileSuspended(description)`, journalise et rend `true` quand l'historique est suspendu. Elle est appelée par les seuls sites qui refusent vraiment, ceux de la liste « O6, refus pendant le Play » de l'état vérifié. `DocumentInspectorHistory` garde son comportement : il applique le changement pendant le Play sans l'enregistrer, et ne journalise rien. Le refus vient d'une action de l'utilisateur, jamais d'une frame. |
| D6 | **O7, réponse de l'auteur.** Sound : une case « No limit », vraie quand `MaxDistance == float.MaxValue`. La cocher écrit `float.MaxValue`, la décocher écrit `100000`, la valeur affichée jusque-là. Chaque changement fait une entrée d'annulation. Le nombre n'est actif que si la case est décochée, et l'aide « Max distance: no limit. » disparaît. `RefreshBusChoices` met à jour la liste des bus sans reconstruire l'arbre (`RefreshValues`), et le focus reste en place. |
| D7 | **O8.** Les instantanés d'historique d'Animation2d ne portent plus `IsDirty`. Un changement fait par l'historique ne touche pas `_isDirty`, qui ne compte que les changements hors historique, et l'état modifié suit `_editorDirtyState`. Cas d'acceptation : modifier puis annuler donne non modifié ; modifier, enregistrer puis annuler donne modifié ; modifier, enregistrer, annuler puis refaire donne non modifié. |
| D8 | **O9.** Les lignes Cutscene et rôle du composant de liaison deviennent des propriétés de l'Inspector. Elles utilisent l'éditeur de choix existant `asset:<type>` ou `CutsceneChoiceValueEditor` ; si aucun ne convient, un éditeur de choix de texte. Elles gardent « (none) », la valeur absente marquée et gardée, et l'écriture par `ApplyValueChange`. |
| D9 | **O5 et O6, première partie, réponse de l'auteur.** Clos sans code. UIScreen n'écrit rien quand l'asset choisi est celui que le nom désigne déjà, et le panneau d'entité ne montre les catégories monde et entité que sans composant sélectionné. Les deux sont voulus et notés dans `docs/editor/editor-inspector.md`. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/inspector-open-points`**, créée depuis `main`. Ne jamais committer sur `main`. MGUI : branche `feature/inspector-input-error` depuis `develop` `b0101ebd`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.Editor.MonoGame.sln`) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (filtrés sur les tests touchés, suite complète en T2.1), et pour MGUI la suite de tests de MGUI. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; le runtime ne dépend pas de l'éditeur ; sérialisation inchangée (aucun format d'asset ne change dans ce chantier).
- `Tools/check-docs.sh --strict` prend environ 15 minutes dans ce worktree (sous-modules initialisés) : le lancer en arrière-plan, et ne jamais enchaîner un commit après lui dans la même commande.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- Tests MGUI : tous verts. `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous verts, hors les instabilités connues (allocation WalkMesh, temporisation OpenAL), qui doivent passer en relance seule.
- Chaque point a un test qui échoue avant la tâche et passe après :

  | Point | Tâche | Test |
  |---|---|---|
  | O2 | T1.2 | glissement de N positions = une entrée ; l'annulation rend la valeur d'avant ; délier pendant un geste ne laisse aucune transaction ouverte ; clic simple = une entrée ; matériau et AnimationClip |
  | O3 | T1.1, T1.3 | message sous la ligne pour un texte illisible (MGUI) ; nombre facultatif vide, réinitialisé, texte vide ; `LoadAsset` valide l'édition en cours dans l'ancienne session |
  | O4 | T1.4 | réglages écrits sans `EntityDetailsPanel` après le délai, et à la fermeture |
  | O6 | T1.5 | pendant le Play, une écriture refusée journalise un seul avertissement : propriété de composant de `ComponentEditorBase.CreateProperty`, écriture par `EditorInspectorValueWriter`, ligne d'`EntityDetailsPanel` ; une écriture de document par `DocumentInspectorHistory` est appliquée sans entrée et ne journalise rien |
  | O7 | T1.6 | case « No limit » écrite et annulée ; `RefreshBusChoices` garde l'arbre (même instance de ligne) |
  | O8 | T1.7 | les trois cas de D7 |
  | O9 | T1.8 | rôle et cutscene écrits, annulés, valeur absente gardée, par des propriétés |

- Revue `verifier` indépendante (T2.1), puis recette de l'auteur (T2.2) :
  - glisser un curseur de matériau, puis Ctrl+Z, qui doit annuler tout le geste ;
  - nombre de cutscene illisible ;
  - valeur facultative vide ;
  - Max distance « No limit » ;
  - enregistrer le mixeur pendant que la vue Sound est ouverte ;
  - Animation2d, modifier, enregistrer, annuler puis refaire ;
  - composant de liaison de cutscene.

---

## Phase 0 — Plan

### ✅ T0.1 — Plan et décisions

- Objectif : ce plan, ADR-0318 (D1, D3 à D7) `Proposed`, et la ligne de `docs/tasks/README.md`.
- Fichiers : `docs/tasks/inspector-open-points-tasks.md`, `docs/tasks/README.md`, `docs/decisions/0318-inspector-open-points-of-the-adoption.md`, `docs/decisions/README.md`.
- Validation : `bash Tools/check-docs.sh --strict` sans violation (en arrière-plan).
- Commit : `docs(editor): plan the open points of the inspector adoption`
- Validation faite : check-docs --strict, 0 violation (2026-12-14).

---

## Phase 1 — Points ouverts

### ✅ T1.1 — MGUI : message d'une saisie illisible (O3, D2)

- Fichiers : MGUI `InspectorValueEditors.cs` (`InspectorValueEditor<T>`, `InspectorNumberEditor<T>`, `InspectorVectorEditor<T>`), `IInspectorValueEditor.cs`, `InspectorRow.cs`, tests MGUI, `Docs/decisions/0046-…md`, `Docs/decisions/README.md` ; dans ce dépôt, le pointeur MGUI.
- Étapes :
  1. Un membre de `IInspectorValueEditor` porte le message de saisie. Il est posé par l'éditeur de nombre ou de vecteur sur un texte illisible, et effacé à la validation suivante et au déliage.
  2. `InspectorRow` affiche le message de propriété et le message de saisie, celui de la propriété en premier.
  3. Tests : texte illisible, message affiché ; saisie valide, message effacé ; déliage, message effacé.
- Validation : suite MGUI verte ; build de l'éditeur.
- Commit MGUI : `feat(inspector): show a message for an unreadable number` ; ici : `chore(mgui): bump to the inspector input error message`
- Validation faite : MGUI b46d7d64 sur feature/inspector-input-error ; tests Inspector MGUI 67/67, suite MGUI 5379/5379 ; build de l'éditeur 0 erreur.

### ✅ T1.2 — Un glissement de curseur, une entrée d'annulation (O2, D1)

- Fichiers : `CasaEngine.Editor/History/EditorHistoryService.cs`, `CasaEngine.Editor/Inspector/EditorSliderValueEditor.cs` ; MGUI seulement si `MGSlider` n'expose pas le début et la fin du glissement (alors un événement public additif sur la même branche MGUI, `feat(slider): raise the start and end of a thumb drag`) ; tests.
- Validation : tests de la table ; tests d'historique existants verts.
- Commit : `feat(editor): record a slider drag as one undo entry`
- Validation faite : SliderGestureTests (5) ; tests d'historique et d'Inspector 205/205 ; build de l'éditeur 0 erreur. `EditorHistoryService.cs` : le refus journalisé de T1.5 est dans le commit de T1.5.

### ✅ T1.3 — Cutscene : nombre facultatif vide, validation avant chargement (O3, D3)

- Fichiers : nouvel éditeur de nombre facultatif dans `CasaEngine.Editor/Inspector/`, `EditorInspectorOptions.cs` (enregistrement), `CutsceneDetailsPanel.cs`, `CutsceneAssetInspectorPanel.cs`, tests.
- Validation : tests de la table ; tests Cutscene existants verts.
- Commit : `feat(editor): show an unset optional cutscene number as empty`
- Validation faite : 3 tests ajoutés à CutsceneDetailsPanelTests ; filtre Cutscene 2129/2129 ; build de l'éditeur 0 erreur.

### ✅ T1.4 — Réglages de l'Inspector écrits par l'éditeur (O4, D4)

- Fichiers : `EntityDetailsPanel.cs`, `GameEditor.cs` (`Update`, `OnExiting`), `DocumentInspectorSettings.cs` si son commentaire nomme `EntityDetailsPanel.Update`, tests.
- Validation : tests ; build.
- Commit : `fix(editor): save the inspector settings without the entity panel`
- Validation faite : SharedInspectorSettingsSaveTests (2), EntityDetailsInspectorTests adaptés ; 150 tests ciblés passés ; build de l'éditeur 0 erreur. `EntityDetailsPanel.cs` : les refus de T1.5 et le registre de T1.8 sont dans leurs commits.

### ✅ T1.5 — Refus pendant le Play journalisé (O6, D5)

- Fichiers : `EditorHistoryService.cs`, `EditorInspectorValueWriter.cs`, `ComponentEditorBase.cs`, `PhysicsComponentEditor.cs`, `EntityDetailsPanel.cs`, `CutsceneBindingComponentEditor.cs`, tests. `DocumentInspectorHistory.cs` n'est pas touché.
- Validation : tests ; build.
- Commit : `fix(editor): log an inspector edit refused during play`
- Validation faite : PlayRefusalLogTests (4) ; 256 tests ciblés passés ; build de l'éditeur 0 erreur.

### ✅ T1.6 — Sound : « No limit » et liste des bus sans reconstruction (O7, D6)

- Fichiers : `SoundAssetInspectorPanel.cs`, `SoundBusValueEditor` si la liste doit se relire à `RefreshValues`, tests.
- Validation : tests ; build.
- Commit : `feat(editor): edit the no-limit max distance of a sound with a check box`
- Validation faite : 2 tests ajoutés à SoundAssetInspectorPanelTests ; filtre Sound 502/502 ; build de l'éditeur 0 erreur.

### ✅ T1.7 — Animation2d : marque « modifié » après refaire (O8, D7)

- Fichiers : `Animation2dAssetInspectorPanel.cs`, tests.
- Validation : les trois cas de D7 ; tests Animation2d existants verts.
- Commit : `fix(editor): keep the modified mark of an animation 2d in step with its history`
- Validation faite : test The_Modified_Mark_Follows_The_History_And_Its_Save_Point (3 cas de D7) ; filtre Animation2d 68/68 ; build de l'éditeur 0 erreur.

### ✅ T1.8 — Composant de liaison de cutscene en propriétés (O9, D8)

- Fichiers : `CutsceneBindingComponentEditor.cs`, éditeur de choix si un nouveau est nécessaire, tests.
- Validation : tests ; tests du composant existants verts.
- Commit : `refactor(editor): show the cutscene binding choices as inspector properties`
- Validation faite : 2 tests ajoutés à CutsceneBindingComponentEditorTests (5/5) ; filtre CutsceneBinding 16/16 ; build de l'éditeur 0 erreur ; suite complète 12042/12044 (WalkMesh et OpenAL, instabilités connues, vertes en relance).

---

## Phase 2 — Vérification et recette

### ✅ T2.1 — Documentation, vérification, clôture du plan précédent

- Objectif :
  - `docs/editor/editor-inspector.md` : geste du curseur, nombres facultatifs, « No limit », comportements voulus de D9, « Verified against » mis à jour.
  - Dans `inspector-adoption-tasks.md`, O2 à O9 marqués traités par ce plan, puis le plan réduit à son résumé, déplacé dans `docs/tasks/archive/` avec O1 recopié dans ses restes, et `docs/tasks/README.md` et `archive/README.md` mis à jour.
  - Build, suite complète, check-docs, revue `verifier`.
- Commit : `docs(editor): document the inspector open points and archive the adoption plan`
- Validation faite (2026-12-14) :
  - chaque commit de T1.2 à T1.7 compile (`CasaEngine.Tests.csproj` construit commit par commit dans un worktree détaché, 0 erreur) ;
  - build `CasaEngine.Editor.MonoGame.sln` 0 erreur ; suite complète 12044/12044 (relance du verifier) ; MGUI 5379/5379 ; check-docs `--strict` 0 violation ;
  - revue `verifier` : CONFIRMED, aucun constat P0 à P2. Avis P4 : A1 le refus de `CutsceneAssetInspectorPanel` pendant le Play garde son message de ligne sans journal (hors inventaire du plan, voulu) ; A2 un geste ouvert couvre tout le service, une autre transaction ouverte pendant un glissement lèverait (aucun appelant aujourd'hui), O3 ; A3 formulation de `editor-inspector.md` sur les rôles de cutscene, corrigée.

### ✅ T2.2 — Recette de l'auteur

- Objectif : la recette de la validation globale, faite par l'auteur dans l'éditeur. ADR-0318 et MGUI ADR-0046 passent `Accepted` à la fusion.
- Validation faite (2026-12-14) : recette de l'auteur OK dans l'éditeur de la branche (`05d9dbfe1`), sur SkinnedAnimationSample, CutsceneAudioLifetimeSample et SpriteCutsceneSample.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Les points ouverts O1 du plan précédent (fonctionnalités P2, O8, O10 à O13 du plan inspector-control) restent hors de ce chantier | — |
| O2 | ✅ Numéro d'ADR : `origin/main` a pris ADR-0316 et ADR-0317 pendant le chantier ; l'ADR de ce plan, numérotée ADR-0316 jusque-là, est renumérotée ADR-0318 à la fusion (fichier, index, références dans le code et les docs) et acceptée avec MGUI ADR-0046 | T2.2 |
| O3 | Avis P4 du verifier (A2) : un geste ouvert (`EditorHistoryService.BeginGesture`) couvre tous les contextes ; ouvrir une autre transaction sur une pile déjà prise par le geste lèverait « A history transaction is already open. ». Aucun appelant ne le fait pendant un glissement | suite |

## Hors périmètre

- Les boutons +/- des nombres (réponse de l'auteur : non).
- Un affichage vide pour les autres sortes facultatives de cutscene (booléen, énumération, couleur, vecteur).
- La remarque P4 sur l'assertion finale du test F3 du chantier précédent.
- Un geste pour d'autres contrôles que le curseur (glisser une couleur, un vecteur).
