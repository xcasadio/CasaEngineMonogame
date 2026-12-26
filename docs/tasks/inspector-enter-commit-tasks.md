# Plan agent IA — Entrée dans un champ nombre de l'inspecteur

Plan issu d'un constat de recette de l'aperçu `.vfx` (chantier `chantier/vfx-preview-clip`, ADR-0377), vérifié le 2026-12-20 en pilotant l'éditeur par des touches système injectées :

1. Entrée n'a pas validé le champ `Clip speed` de l'aperçu `.vfx`, ni le champ existant `Seed`, alors que la perte du focus les valide. Le vérificateur ne savait pas si la cause était son injection ou le champ nombre de MGUI.
2. Dans `Projects/SkinnedAnimationSample/README.md`, la phrase « degrades the preview without stopping it » est fausse avec `SoldierHierarchy` : l'aperçu passe en **Blocked**, et aucune entité du sample ne montre « (missing) » avec un aperçu jouable.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

- Fixer par des tests de régression ce que le diagnostic a établi : dans le code, Entrée valide un champ nombre de l'inspecteur `.vfx`, `Seed` et `Clip speed` compris, que la touche arrive par l'état clavier, par l'état clavier avec le caractère natif `'\r'`, ou par le seul caractère natif `'\r'`.
- Corriger la phrase du README du sample sur le changement d'entité d'aperçu.
- Faire confirmer par l'auteur, à la main et sans injection, qu'Entrée valide ces champs dans l'éditeur réel, par un appui normal et par un appui très bref.

Ce que le plan ne livre pas est dans « Hors périmètre », en fin de plan.

## État vérifié du dépôt (2026-12-21, `main` = `0a7d6145e`, MGUI `eef1f783`)

### Chemin d'Entrée jusqu'au champ nombre

- **Le champ.** `InspectorNumberEditor<T>` s'appuie sur `InspectorTextField` (`MGUI/MGUI.Core/UI/Inspector/InspectorValueEditors.cs:380-412`). Ce dernier :
  - valide le texte quand il reçoit `Pressed` avec `Keys.Enter`, si la zone n'accepte pas le retour à la ligne, si elle a le focus clavier, et si l'événement n'est pas marqué traité par un autre élément que la zone (`InspectorValueEditors.cs:181-188`) ;
  - valide aussi quand le focus clavier du desktop quitte la zone (`FocusedKeyboardHandlerChanged`, `InspectorValueEditors.cs:189-195`) ;
  - passe dans les deux cas par la même méthode `CommitText` (`InspectorValueEditors.cs:268-297`). Seul le déclencheur diffère : Entrée valide en gardant le focus, la perte du focus valide en le quittant.
- **La zone de texte.** `MGTextBox` marque toujours `Pressed` comme traité par elle-même (`MGUI/MGUI.Core/UI/MGTextBox.cs:1292-1297`), ce que la garde du champ accepte. Pour une zone d'une ligne, Entrée n'est pas inséré (`MGTextBox.cs:1732`).
- **La navigation.** Le gestionnaire prioritaire du desktop envoie la touche à la navigation (`MGUI/MGUI.Core/UI/MGDesktop.cs:1517-1523`). Entrée y devient `Submit` (`MGDesktop.cs:212-222`) :
  - `MGTextBox` ne redéfinit pas `TryHandleNavigationAction`, et la version de base rend `false` (`MGUI/MGUI.Core/UI/MGElement.cs:3002`) ;
  - le repli ne traite pas `Submit` (`MGUI/MGUI.Core/UI/Navigation/UIFocusNavigationService.cs:351-361`).

  L'événement n'est donc pas marqué traité, et le champ le reçoit.
- **Le clavier.** L'éditeur fusionne `Keyboard.GetState()` avec les événements `Window.KeyDown` et `Window.KeyUp`, et verse les `Window.TextInput` à MGUI par `DrainTextInput`, puis `QueueTextInput` (`CasaEngine/Framework/Input/MonoGameWindowInputSource.cs:50-89`). `KeyboardTracker` produit alors un `Pressed` pour Entrée par trois chemins :
  - l'état clavier seul ;
  - l'état clavier avec le caractère natif `'\r'`, normalisé en `"\n"` (`MGUI/MGUI.Shared/Input/Keyboard/KeyboardTracker.cs:233-245`, `:366-373`) ;
  - le seul caractère natif `'\r'`, quand la touche a été enfoncée puis relâchée entre deux captures : c'est `CreateTextInputOnlyPressedEvents` qui produit alors le `Pressed` (`KeyboardTracker.cs:328-352`). C'est le chemin probable d'un appui très bref ou d'une injection rapide.
- **L'éditeur.** Aucun code de `CasaEngine.Editor` ni de `CasaEngine.EditorServices` ne lit `Keys.Enter` en dehors du navigateur de contenu, du renommage, de la timeline et de la liaison de texte des cutscenes (`rg -n "Keys\.Enter"`). Les raccourcis de la boucle de l'éditeur (`CasaEngine.Editor/GameEditor.cs:8285-8335`) ne lisent ni Entrée ni Retour.

### Les deux lignes

- `Seed` est un `uint` de l'asset, dans la catégorie `effect` (`CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs:1230-1234`).
- `Clip speed` est un `InspectorProperty<float>` non sauvé, dans la catégorie `preview` (`VisualEffectAssetInspectorPanel.cs:1910-1927`). Il appelle `ApplyPreviewClip`, qui redémarre l'aperçu si une vue existe (`VisualEffectAssetInspectorPanel.cs:1082-1091`).
- Les deux sont des `InspectorNumberEditor<T>`, comme `Duration`.

### Tests

- `InspectorHistoryShortcutTests.Effect_Keyboard_History_Switches_From_Draft_To_Document_At_Validation` (`CasaEngine.Tests/Editor/Inspector/InspectorHistoryShortcutTests.cs`) prouve déjà qu'Entrée valide `effect/duration` dans `VisualEffectAssetInspectorPanel`, sur un vrai `MGDesktop` sans GPU.
- **Reproduction du 2026-12-21.** Quatre cas ajoutés à titre temporaire dans ce fichier, puis retirés de l'arbre de travail, appliquaient la même méthode à `effect/seed` et à `preview/clip_speed` : clic dans le champ, Ctrl+A, un chiffre, puis Entrée, sans puis avec `QueueTextInput('\r', Keys.Enter)`. Chaque cas vérifiait :
  - qu'avant Entrée, la valeur est inchangée ;
  - qu'après Entrée, la valeur est écrite et le focus reste dans le champ.

  Commande : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~InspectorHistoryShortcutTests"`. Résultat : 10 réussis sur 10, aucun échec, aucun test ignoré.
- **Contre-vérification du 2026-12-21.** Le vérificateur du plan a refait la même reproduction avec un troisième mode, le seul caractère natif : `QueueTextInput('\r', Keys.Enter)`, puis deux images sans `Keys.Enter` dans l'état clavier. Trois modes sur deux champs donnent 6 cas temporaires, qui s'ajoutent aux 6 tests existants. Résultat : 12 réussis sur 12. Aucun test existant ne couvrait jusque-là Entrée reçu seulement en `'\r'` natif sur un champ d'inspecteur : les tests MGUI (`MGUI/MGUI.Tests/Input/KeyboardTrackerTextInputTests.cs:135-155`, `MGUI/MGUI.Tests/Input/TextBoxNativeTabInputRegressionTests.cs:43-52`) passent tous par l'état clavier.
- **Conclusion.** Dans le code, Entrée valide `Seed` et `Clip speed`. Le constat d'origine vient de l'injection ou d'une différence entre le harnais et l'éditeur réel que le code lu ne montre pas.
- **Ce qui n'est pas prouvé :**
  - le comportement de l'éditeur réel, avec sa source clavier (`FrameCachedWindowInputSource` sur `MonoGameWindowInputSource`, `GameEditor.cs:433`) et une vue d'aperçu ;
  - l'effet de touches injectées par `keybd_event` sur MonoGame DesktopGL. Le vérificateur d'origine a vu fonctionner Retour arrière injecté de la même façon. Or Retour arrière passe par les mêmes chemins (`'\b'` est aussi un caractère de contrôle), et le code lu n'explique pas cette différence.

  Ces deux points restent des hypothèses. Seule T1.3 les tranche, avec les sondes si Entrée échoue.
- **Sondes disponibles pour T1.3 :**
  - `CASA_EDITOR_INPUT_PROBE` (`GameEditor.cs:8604-8615`) écrit les touches brutes, les touches vues par MGUI et le focus de chaque image ;
  - `CASA_MGUI_INPUT_PROBE` (`MGUI/MGUI.Shared/Input/Keyboard/KeyboardInputProbe.cs:11`) écrit chaque `Pressed` produit et à qui il est remis (`MGUI/MGUI.Shared/Input/Keyboard/KeyboardHandler.cs:194`).

### Le README du sample

- `Projects/SkinnedAnimationSample/README.md:117` se termine par : « Choosing another **Preview entity** keeps the clip, marked **(missing)** if that entity does not have it, and degrades the preview without stopping it. »
- Constat de la vérification du 2026-12-20, avec `SoldierHierarchy` :
  - le message « Preview clip 'Soldier_Walk': preview entity 'SoldierHierarchy' has no skinned mesh; the effect plays without the clip. » apparaît (`CasaEngine.EditorServices/Effects/VisualEffectPreviewPlayback.cs:380`) ;
  - les ancres d'os de `AnchorStepPose.vfx` échouent elles aussi, et l'aperçu passe en **Blocked**. Ce comportement existait avant le chantier du clip.
- **`SoldierHierarchy` a pourtant un maillage à squelette**, mais sur une entité enfant : le `SkinnedMeshComponent` « SoldierMesh » est la racine de l'enfant `Rig/Soldier` (`Projects/SkinnedAnimationSample/Entities/SoldierHierarchy.entity:17-41`). L'entité elle-même n'a qu'un `TransformComponent` en racine et aucun composant. Or `PreviewClipLookup.FindSkinnedMesh` ne lit que le composant racine et les composants de l'entité elle-même, comme une action `PlayClip` (`CasaEngine.EditorServices/Cutscenes/PreviewClipLookup.cs:17-18`) : l'aperçu ne trouve donc pas ce maillage, d'où le message.
- Les entités du sample sont `AnchorPoseRig`, `RenderClockRig` et `SoldierHierarchy` (`Projects/SkinnedAnimationSample/Entities/`). Les trois ont un maillage à squelette : `AnchorPoseRig` et `RenderClockRig` en racine, `SoldierHierarchy` sur l'enfant `Rig/Soldier`. Aucune n'offre donc un maillage trouvé par l'aperçu sans `Soldier_Walk`, et aucune ne montre « (missing) » (`CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs:2007`) avec un aperçu jouable. Ce cas est couvert par le test GPU sur `AnchorPoseRig` du chantier du clip.

### Arbre de travail

- La worktree `D:/development/repo/CasaEngineMonogame-inspector-enter` est sur `chantier/inspector-enter-commit`, avec MGUI à `eef1f783` et NvgSharp à `9c0da031`.
- Elle était propre après le retrait des tests temporaires.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Pas de changement de MGUI ni du code de l'éditeur dans ce plan : le diagnostic ne montre aucun défaut. |
| D2 | Pas d'ADR : ni architecture, ni format, ni API ne changent. Le numéro ADR-0379 reste réservé au plan à part qui suivrait un échec de T1.3 (O1). |

## Équivalent moderne

Les moteurs courants valident un champ nombre de l'inspecteur de deux façons : par Entrée en gardant l'édition, et par la perte du focus. Ils gardent aussi la saisie en cours tant que rien n'est validé.

- **Unity.** Avec `isDelayed`, la valeur d'un `FloatField` de UI Toolkit n'est mise à jour que quand l'utilisateur appuie sur Entrée ou quand le champ perd le focus. Il en va de même pour `EditorGUI.DelayedFloatField` en IMGUI. Sources : <https://docs.unity3d.com/2021.2/Documentation/ScriptReference/UIElements.TextInputBaseField_1-isDelayed.html>, <https://docs.unity3d.com/ScriptReference/EditorGUI.DelayedFloatField.html>.
- **Unreal.** `SNumericEntryBox` et `SSpinBox` lèvent `OnValueCommitted` avec un `ETextCommit::Type` qui vaut `OnEnter`, `OnUserMovedFocus`, `OnCleared` ou `Default`. Source : <https://docs.unrealengine.com/4.27/API/Runtime/SlateCore/Types/ETextCommit__Type/index.html>.
- **Godot.** Par défaut (`update_on_text_changed = false`), la valeur d'un `SpinBox` est appliquée quand l'utilisateur appuie sur Entrée. `apply()` est décrit comme équivalent à Entrée. La documentation consultée ne dit rien de la perte du focus. Source : <https://docs.godotengine.org/en/4.5/classes/class_spinbox.html>.

`InspectorTextField` suit déjà ce modèle. Ce plan ne fait qu'en fixer la preuve et corriger un texte. Aucun écart n'est assumé.

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/inspector-enter-commit`**, créée depuis `main` (`0a7d6145e`). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin :
  1. lancer la validation indiquée ;
  2. remplacer l'icône par `✅`, `🧪` ou `⚠️` ;
  3. ajouter une courte note de validation sous la tâche ;
  4. **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, avec un message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer.** Toute question passe la tâche en ⚠️ Blocked : l'écrire dans « Points ouverts » et s'arrêter.
- **Build et tests.**
  - Build obligatoire avant de passer en ✅ une tâche qui touche du code : `dotnet build CasaEngine.Editor.MonoGame.sln`.
  - Tests : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- **Indexation.** `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue.** Ce plan est en français ; le code, les commits et les docs de `docs/` sont en anglais.
- **MGUI.** Ce plan ne touche pas MGUI. Si le plan à part de O1 le touche, il suit les règles de MGUI : plan et branche dans le sous-module depuis `develop`, commit dans MGUI, puis mise à jour de la référence ici.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build et tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~InspectorHistoryShortcutTests"` : tout réussi. Ensuite, la suite complète, sans nouvel échec.
- `python -I Tools/check_docs.py --strict` : 0 violation.
- Recette manuelle de l'auteur (T1.3, faite le 2026-12-22) : Entrée, tapé au clavier par un appui normal puis par un appui très bref, valide `Seed` et `Clip speed` dans l'éditeur réel.

---

## Phase 1 — Preuve, texte et recette

### ✅ T1.1 — Tests : Entrée valide `Seed` et `Clip speed`

- Objectif : fixer en régression la reproduction du 2026-12-21.
- Fichiers : `CasaEngine.Tests/Editor/Inspector/InspectorHistoryShortcutTests.cs`. Ce fichier a déjà le harnais : `OpenEffect`, `Focus`, `ReplaceWith`, `Press`, `NumberField<T>`.
- Étapes :
  1. Ajouter une théorie sur `effect/seed` (`NumberField<uint>`), avec trois modes d'arrivée d'Entrée :
     - `state` : `Press(Keys.Enter)` ;
     - `state+native` : `_runtime.Input.Keyboard.QueueTextInput('\r', Keys.Enter)`, puis `Press(Keys.Enter)` ;
     - `native-only` : `_runtime.Input.Keyboard.QueueTextInput('\r', Keys.Enter)`, puis deux images sans `Keys.Enter` dans l'état clavier (`Frame()` deux fois). Ce mode couvre `KeyboardTracker.CreateTextInputOnlyPressedEvents`, le chemin d'un appui bref entre deux captures.

     Pour chaque mode :
     - avant Entrée, la valeur de l'asset est inchangée et le texte est le nouveau chiffre ;
     - après Entrée, `panel.Asset.Seed` vaut le chiffre et `FocusedKeyboardHandler` reste le champ.
  2. Ajouter la même théorie, avec les mêmes trois modes, sur `preview/clip_speed` (`NumberField<float>`), après `SetExpanded` de la catégorie `preview`. La valeur se lit par `IInspectorProperty<float>.GetValue()` sur `node.Property`, et se compare en valeur typée, pas en objet encadré. Le champ est non sauvé : aucune assertion sur l'état modifié du document.
  3. Ne rien changer au code testé.
- Validation : build de `CasaEngine.Editor.MonoGame.sln`, puis la commande filtrée de la validation globale. Résultat attendu : 12 réussis (les 6 tests existants et les 6 nouveaux cas, 3 modes × 2 champs).
- Commit : `test(editor): cover Enter on the effect seed and preview clip speed fields`
- Validation du 2026-12-21 : `dotnet build` des deux solutions, 0 erreur. `InspectorHistoryShortcutTests` : 12 réussis sur 12. Suite complète de `CasaEngine.Tests` : 13510 réussis sur 13510 ; un premier passage, lancé en parallèle de `check-docs`, avait eu 3 échecs de temporisation audio (`OpenAlCallbackDeviceLossTests`), absents au second passage seul.

### ✅ T1.2 — README du sample : un autre `Preview entity`

- Objectif : remplacer la fin fausse de l'étape de `Projects/SkinnedAnimationSample/README.md:117`.
- Fichiers : `Projects/SkinnedAnimationSample/README.md`.
- Étapes :
  1. Remplacer « Choosing another **Preview entity** keeps the clip, marked **(missing)** if that entity does not have it, and degrades the preview without stopping it. » par un texte qui dit, en anglais :
     - le clip choisi est gardé ;
     - une entité qui n'a pas ce clip le montre marqué **(missing)** ;
     - `SoldierHierarchy` porte son maillage à squelette sur l'entité enfant `Rig/Soldier` et non sur elle-même, et l'aperçu, comme `PlayClip`, ne le trouve donc pas. **Problems** dit alors, mot pour mot : « Preview clip 'Soldier_Walk': preview entity 'SoldierHierarchy' has no skinned mesh; the effect plays without the clip. » Les ancres d'os de cet effet échouent aussi, et l'aperçu est **Blocked** ;
     - aucune entité de ce sample ne montre **(missing)** avec un aperçu jouable.

     Ne pas écrire que `SoldierHierarchy` n'a pas de maillage à squelette. La formulation exacte est soumise à l'auteur (point ouvert O2).
  2. Laisser la dernière phrase (« None of these settings mark the effect modified or are saved. ») telle quelle.
- Validation : `bash Tools/check-docs.sh --strict` : 0 violation. Relecture de l'étape entière.
- Commit : `docs(samples): state what another preview entity does to the preview clip`
- Validation du 2026-12-21 : `bash Tools/check-docs.sh --strict` : 0 violation. Étape relue en entier ; aucun code touché, donc ni build ni test.

### ✅ T1.3 — Recette de l'auteur : Entrée tapé au clavier

- Objectif : trancher ce que les tests ne couvrent pas, c'est-à-dire l'éditeur réel avec sa source clavier et une vue d'aperçu.
- Fichiers : ce plan seulement (note de recette).
- Étapes, pour l'auteur, sur une copie du sample, dans l'éditeur Debug de la branche :
  1. Ouvrir `Effects/AnchorStepPose.vfx` et choisir `AnchorPoseRig` comme **Preview entity**.
  2. Cliquer dans **Seed**, taper un autre nombre, puis appuyer sur Entrée sans quitter le champ. Attendu :
     - l'onglet est marqué modifié ;
     - Ctrl+Z rend l'ancienne valeur ;
     - le champ garde le focus.
  3. Choisir **Soldier_Walk** comme **Preview clip**, avancer de quelques **Step**, puis taper `3` dans **Clip speed** et appuyer sur Entrée par un appui normal. Attendu :
     - l'aperçu revient au pas 0 ;
     - le champ garde le focus et montre `3`.

     Avancer de nouveau de quelques **Step**, taper `2`, puis appuyer sur Entrée par un appui très bref. Les attendus sont les mêmes, avec `2`. L'appui bref passe probablement par le seul caractère natif `'\r'` (mode `native-only` de T1.1).
  4. Si l'un des deux appuis ne valide pas : relancer l'éditeur avec `CASA_EDITOR_INPUT_PROBE=1` et `CASA_MGUI_INPUT_PROBE=<fichier>`, refaire l'étape 3 et joindre les deux journaux. Le premier s'écrit dans `editor-input-probe.txt` du dossier courant. Si l'un échoue et pas l'autre, le dire dans la note de recette.
- Validation : réponse de l'auteur.
  - Si les deux appuis valident les deux champs : ✅, avec un commit de ce plan seul, et le plan est clos.
  - Sinon : ⚠️ Blocked, avec dans la note quel appui échoue sur quel champ et les deux journaux. La suite est un plan à part (O1). ADR-0379 seulement si une décision d'architecture ou d'API en sort.
- Commit : `docs(tasks): record the Enter commit recipe`
- Statut du 2026-12-22 : ✅. Recette de l'auteur OK, faite sur les captures `D:/development/r7-runs/inspector-enter-20261222/` (rapport `inspector-enter-caps.md`). Citation de l'auteur : « Recette OK, fusionne — Je consigne la recette sur la branche et je fusionne dans le main local du moteur, sans push. Comme la branche part d'une base plus ancienne, j'intègre d'abord main 49f486154 et je relance les tests. » Le plan est clos.
- Limites de la recette, relevées par le rapport de captures :
  - les touches ont été envoyées par `SendInput` et non par un clavier physique ;
  - Échap n'a aucun effet sur une saisie non validée : le comportement n'est pas cité par ce plan, donc ni attendu ni exclu.

---

## Points ouverts

**Tranchés le 2026-12-21** par le coordinateur, sur délégation explicite de l'auteur (« Approuvé les plan de manière autonome »), avec les recommandations du vérificateur (`two-plans-close.md`, APPROVE) : **O1 (a)**, **O2 (a)** correction de texte seule, **O3 (a)**. Le tableau garde le texte d'origine des questions.

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | **Suite si T1.3 échoue.** Le diagnostic du code ne montre aucun défaut. Le constat d'origine a été fait avec des touches injectées par `keybd_event`, et seule une frappe réelle de l'auteur dit si le défaut existe. **Recommandation :** si l'auteur reproduit le défaut, T1.3 passe en ⚠️, puis un **plan à part** est écrit d'après les deux journaux de sonde ; si la cause est dans MGUI, ce plan passe par une branche du sous-module depuis `develop`, selon les règles de MGUI. Sinon, T1.3 passe en ✅ et ce plan est clos. | T1.3 |
| O2 | **Texte du README.** La formulation de T1.2 convient-elle ? Une autre voie serait d'ajouter au sample une entité dont l'aperçu trouve le maillage à squelette mais qui n'a pas `Soldier_Walk`, pour voir « (missing) » avec un aperçu jouable. **Recommandation :** correction du texte seule, sans nouvelle entité. Le cas « (missing) » jouable est déjà couvert par le test GPU sur `AnchorPoseRig`. | T1.2 |
| O3 | **Garder T1.1 ?** Rien n'est corrigé, donc les tests ne prouvent que la non-régression. **Recommandation :** garder T1.1, avec le mode `native-only`. Il fixe le contrat d'Entrée sur les deux champs du constat, et aucun test existant ne couvre Entrée reçu seulement en `'\r'` natif sur un champ d'inspecteur. Le coût est faible : un seul fichier de test, avec un harnais déjà en place. | T1.1 |

## Hors périmètre

- Aucune modification de MGUI ni du code de l'éditeur ou du runtime : le diagnostic n'a trouvé aucun défaut dans le code (D1).
- Aucune nouvelle entité dans le sample, et aucun changement de la recherche du maillage à squelette de l'aperçu (`PreviewClipLookup`) : seul le texte du README est corrigé (O2).
- Le diagnostic et la correction qui suivraient un échec de T1.3 : ils feraient l'objet d'un plan à part, écrit d'après les journaux de sonde (O1).
