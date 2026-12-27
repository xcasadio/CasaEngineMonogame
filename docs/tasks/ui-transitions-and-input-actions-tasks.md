# Plan agent IA — Animations d'éléments d'écran, entrée bloquée pendant les transitions, actions à liaisons multiples

Statut : **approuvé avec les recommandations, lancé le 2026-12-22**.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Quatre fonctions génériques, telles qu'un moteur moderne les offre, pour un écran piloté par les données (`.uiscreen`) et pour les mappings d'entrée (`.buttonsMapping`) :

1. **Animation temporisée d'un élément d'écran** (tween) : opacité, couleur, translation ou échelle d'un élément nommé du XAML, déclarée dans une commande de l'enveloppe, durée et délai en secondes, courbe d'accélération nommée ; enchaînement par l'ordre des actions et une attente d'animation.
2. **Entrée bloquée pendant une transition** : la navigation est suspendue pendant une attente de fondu ou d'animation (généralisation de l'existant), et l'écran peut cacher ses marqueurs de focus tant qu'elle l'est.
3. **Actions à liaisons multiples** : une entrée de mapping lie autant d'entrées que voulu (Entrée, A, Start…), pour l'UI comme pour le gameplay ; une liaison peut être une direction de stick avec seuil (zone morte).
4. **Configuration de navigation par écran** : un écran déclare les directions qui naviguent (une liste verticale ignore gauche et droite).

Ce que le chantier ne livre pas est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-22, `main` = `521052afc`)

Lecture faite dans le worktree de la branche, créé depuis `main` à `521052afc`. Arbre de travail propre à la création.

### Animation (fonction 1)

- MGUI a déjà un système d'animation complet : `MGUI/MGUI.Core/UI/Animation/` (`UIAnimationManager`, `UIPropertyAnimation`, `UIStoryboard`, `UISequenceAnimation`, `UIDelayAnimation`, keyframes, transitions, états visuels).
- Chaque élément expose `Animations` (`MGUI/MGUI.Core/UI/MGElement.cs:4757`) ; le bureau a son gestionnaire (`MGUI/MGUI.Core/UI/MGDesktop.cs:91`) avancé par `Animations.Update(Runtime.UpdateArgs.FrameElapsed)` (`MGDesktop.cs:1593`), donc en temps réel.
- API fluide en secondes : `element.Animate(property, from, to, seconds)` (`MGUI/MGUI.Core/UI/Animation/UIAnimateExtensions.cs:17`), `.Ease(name)` (`:175`), `.Delay(seconds)` (`:191`), `.Then(...)` (`:64`), `.Play()` (`:112`).
- Courbes nommées : `UIEasing` (`MGUI/MGUI.Core/UI/Animation/Easing/UIEasing.cs:12`, `Linear`, `QuadIn`… `ElasticIn`, lignes 14 à 51).
- Cibles enregistrées par chemin : `Opacity`, `RenderTransform.Translation`, `RenderTransform.Scale`, `RenderTransform.Rotation`, `RenderScale`, `Margin`… (`MGUI/MGUI.Core/UI/Animation/Targets/UIBuiltInAnimationTargets.cs:24-42`) ; couleurs `Background`, `Foreground`, `TextForeground`, `BorderBrush` (`UIColorAnimationTargets.cs:23-29`). Registre public : `UIAnimationTargets.Register<T>` (`UIAnimationTargets.cs:25`), `TryGet<T>` (`:71`), `GetValueType` (`:47`), `IsApplicable` (`:59`).
- `MGImage.TextureColor` (`MGUI/MGUI.Core/UI/MGImage.cs:234`) et `MGImage.BlendMode` (`MGImage.cs:275`) existent ; `TextureColor` n'est **pas** une cible d'animation enregistrée (absente des deux listes ci-dessus).
- Un format JSON d'arbre d'animation existe dans MGUI : `UIAnimationSerializer.Serialize/Deserialize` (`MGUI/MGUI.Core/UI/Animation/KeyFrames/UIAnimationSerializer.cs:63`, `:97`), durées au format `TimeSpan` (`"00:00:00.3"`, commentaire lignes 14 à 33). Utilisé seulement par les samples MGUI (`MGUI/MGUI.Samples/Features/AnimationDemo.xaml.cs:191`, `:331`).
- Le moteur n'utilise aucune animation MGUI dans `CasaEngine/` (recherche `Animations\.|UIAnimationManager|\.Animate\(` : aucun résultat côté UI).
- Les actions d'une commande d'enveloppe : `open_screen`, `close_screen`, `change_world`, `play_sound`, `quit`, `fade_screen`, `wait_fade` (`CasaEngine/Framework/UI/MGUI/UIScreenCommandData.cs:41-47`) ; données d'une action : `UIScreenActionData` (`UIScreenCommandData.cs:130-156`, `Target`, `Layer`, `BlendMode`, `From`, `To`, `DurationSeconds`, `UnknownData`).
- Lecture : `UIScreenAsset.ReadFade` (`CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs:305-312`), `ReadColor` (`:333`), `ReadSeconds` (`:311`). Écriture éditeur : `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:656-690` (actions), `:591-608` (clés d'enveloppe).
- `on_open_command` n'accepte que `play_sound`, `fade_screen`, `wait_fade` (`CasaEngine/Framework/UI/DataDrivenScreen.cs:399-402`) ; une attente ne peut suivre que `play_sound` et `fade_screen` (`DataDrivenScreen.cs:537-556`).

### Entrée bloquée pendant une transition (fonction 2)

- Une commande qui attend un fondu suspend la navigation : `DataDrivenScreen.IsCommandSuspended` (`DataDrivenScreen.cs:117`), `ScreenStack.IsNavigationSuspended` (`CasaEngine/Framework/UI/ScreenStack.cs:35`, sommet de pile seulement), recopié chaque image dans `UINavigationInput.IsSuspended` et `MGDesktop.IsNavigationInputSuspended` (`CasaEngine/Framework/UI/UIRoot.cs:177-190`) ; ADR-0081.
- L'attente s'arrête sur `wait_fade` tant que `IsFadeRunning()` (`DataDrivenScreen.cs:999`), fourni par `ScreenEffectService.IsFading` (`CasaEngine/Framework/Application/GameManager.cs:458`, `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs:61`).
- Un clic ou une commande arrivée pendant l'attente est ignoré (`DataDrivenScreen.Remember`, `DataDrivenScreen.cs:953`).
- Une entrée tenue pendant la suspension ne déclenche rien avant d'avoir été relâchée (`CasaEngine/Framework/UI/UINavigationInput.cs:63-66`, `:129-136`).
- Les marqueurs de focus (`focus_markers`) suivent le focus chaque image et ne regardent pas la suspension (`DataDrivenScreen.cs:711-727`) : un marqueur reste visible pendant un fondu.

### Liaisons et répétition (fonction 3)

- Une entrée de mapping a **deux** liaisons : `InputMapping.KeyButton` et `AlternativeKeyButton` (`CasaEngine/Framework/Input/InputMapping.cs:16-17`), lues par `Load` (`:72-76`) et par `Update` (`:33-34`), écrites par `EditorAssetJsonSerializer.cs:176-183`.
- Le lecteur UI suppose deux entrées par action : `InputsPerSlot = 2`, `SlotInputsMask = 0b11` (`UINavigationInput.cs:47-48`), masques de 2 bits par slot (`:58-61`, `:157-178`), `Slot.First`/`Second` (`:381-399`), construction depuis les deux liaisons (`:292-297`).
- Une action UI déclarée deux fois est refusée (`UINavigationInput.cs:282-285`) : on ne contourne pas la limite par deux entrées.
- Les gameplay et démos lisent les deux liaisons en dur : `CasaEngine.Demos/DemoInput.cs:74-75`, `:108-112`, `Projects/CasaEngine.RPGDemo/Scripts/ScriptSign.cs:29`. Recherche par nom : `CasaEngine/Framework/Input/InputMappingManager.cs:30`.
- La répétition existe déjà pour les directions : `ButtonsMapping.RepeatInitialDelayMs` et `RepeatIntervalMs` (`CasaEngine/Framework/Input/ButtonsMapping.cs:10-20`, clés `repeat_initial_delay_ms` et `repeat_interval_ms` lues en entier, `:35-53`), défauts 350 et 120 ms (`UINavigationInput.cs:25-29`), contrôle des valeurs (`:365-376`), échéance par `KeyboardTracker.IsRepeatDue` (`MGUI/MGUI.Shared/Input/Keyboard/KeyboardTracker.cs:407`, appel `UINavigationInput.cs:150`). Seules les directions répètent (`UINavigationInput.cs:17-18`, `:297`, `:362-363`). Ce sont des durées réelles, pas des images.

### Stick et directions (fonction 4)

- Le lecteur UI refuse une entrée analogique : `UINavigationInput.cs:287-290`. Il lit la manette par `_desktop.InputTracker.GamePad.CurrentState.IsButtonDown` (`UINavigationInput.cs:264`), un `GamePadState` lu avec `GamePadDeadZone.IndependentAxes` (`MGUI/MGUI.Shared/Input/GamePad/GamePadTracker.cs:43`, `:111`).
- Le format a déjà les données d'un axe : `AnalogAxis` (dont `LeftStickX`, `LeftStickY`), `Invert`, `DeadZone` (défaut 0,75), `Pressed = valeur >= DeadZone` (`InputMapping.cs:15-19`, `:24`, `:36-58`), clés `analog_axis`, `invert`, `dead_zone` (`:68-70`).
- Le chemin MGUI sans mapping lie déjà le stick gauche comme une croix (`MGUI/MGUI.Core/UI/MGDesktop.cs:271-283`, seuil `ThumbstickThreshold = 0.5f`, `GamePadTracker.cs:44`). Le chemin par mapping (ADR-0080) désactive ce chemin (`UINavigationInput.cs:94`).
- Les six actions `Submit`, `Cancel`, `NavigateUp/Down/Left/Right` sont obligatoires dans un mapping UI (`UINavigationInput.cs:34-42`, `:301-307`).
- La navigation directionnelle de MGUI : voisin explicite puis géométrie (`MGUI/MGUI.Core/UI/Navigation/UIFocusNavigationService.cs:160-196`) ; `NavigationNeighbors` (`MGElement.cs:3019`). L'enveloppe a déjà `focus_wrap` (`vertical`, `horizontal`), appliqué par `DataDrivenScreen.ApplyFocusWrap` (`DataDrivenScreen.cs:881-900`).
- Une clé d'enveloppe qui n'a de sens qu'avec un mapping UI échoue déjà au chargement sans mapping (`cancel_command`, `CasaEngine/Framework/UI/UIScreenActionContext.cs:61-65`).

### Validation existante

- Tests : `CasaEngine.Tests/UI/UINavigationInputTests.cs`, `CasaEngine.Tests/UI/DataDrivenScreenTests.cs`, `CasaEngine.Tests/Input/ButtonsMappingAssetLoaderTests.cs`.
- Sample de référence des écrans pilotés par les données : `Projects/PixelUiSample` (titre avec fondu d'ouverture, `focus_wrap`, marqueur de focus, mapping `ui-input.buttonsMapping`), décrit dans `docs/engine/data-driven-screens.md`.
- Dernier ADR : `docs/decisions/0333-…` ; les nouveaux prennent les prochains numéros libres à leur création.

## Décisions verrouillées

Les recommandations de P1.1 à P4.3 (« Points à valider ») sont approuvées par l'auteur le 2026-12-22 et enregistrées dans ADR-0334 à ADR-0337. Contraintes de cadrage déjà données par l'auteur :

| Réf | Contrainte |
|---|---|
| C1 | Chaque fonction est ce que Unity, Unreal ou Godot offrent de façon générique ; aucun comportement ajouté pour reproduire une plateforme ancienne. |
| C2 | Temps en secondes (ou durées réelles existantes en millisecondes), jamais en images ni en synchronisations verticales. |
| C3 | Formats et API publique : changements additifs seulement ; un fichier existant se charge et se comporte comme avant. |
| C4 | `MGUI/` est un sous-module à ses propres règles : le plan ne le modifie pas (voir P1.3). |

## Comment les moteurs modernes le font

Seules les affirmations dont je suis sûr sont écrites sans réserve ; les autres sont marquées « (à vérifier) ».

### Fonction 1 — animation d'un élément

- **Unity** : uGUI anime l'`alpha` d'un `CanvasGroup` ou la couleur d'un `Graphic` par l'Animator ou par code (`Graphic.CrossFadeAlpha`, `CrossFadeColor`, durée en secondes). UI Toolkit a des transitions USS déclaratives (`transition-property`, `transition-duration`, `transition-timing-function`, `transition-delay`) sur `opacity`, `translate`, `scale`, couleurs.
- **Unreal** : UMG a des Widget Animations (pistes de propriétés, courbes) jouées par `PlayAnimation`, avec l'événement de fin `OnAnimationFinished`.
- **Godot** : `Tween` (`create_tween().tween_property(node, "modulate:a", 0.0, 0.5).set_trans(...).set_ease(...)`), enchaînement par défaut séquentiel, `parallel()` pour paralléliser, signal `finished` ; aussi `AnimationPlayer`.
- Commun : propriété, valeur de départ optionnelle, valeur d'arrivée, durée en secondes, délai, courbe ; enchaînement séquentiel ou parallèle ; événement ou attente de fin.

### Fonction 2 — entrée bloquée pendant une transition

- **Unity** : `CanvasGroup.interactable` et `blocksRaycasts` à faux coupent l'interaction d'un sous-arbre ; `EventSystem` peut être désactivé. Le visuel de sélection d'un `Selectable` dépend de son état (`Selected`, `Disabled`).
- **Godot** : `Viewport.gui_disable_input` coupe l'entrée de l'interface ; le style de focus d'un `Control` n'est dessiné que s'il a le focus.
- **Unreal** : `SetIsEnabled(false)` ou une visibilité `HitTestInvisible` ; CommonUI peut suspendre l'entrée d'un joueur pendant une transition (`SuspendInputForPlayer`, à vérifier).

### Fonction 3 — liaisons multiples et répétition

- **Unity Input System** : une `InputAction` a un nombre quelconque de bindings ; le module UI (`InputSystemUIInputModule`) a `moveRepeatDelay` et `moveRepeatRate` en secondes pour la navigation.
- **Unreal Enhanced Input** : un Input Mapping Context associe autant de touches que voulu à une Input Action, avec des modifiers (dont `Dead Zone`) et des triggers (dont `Hold`, `Pulse`).
- **Godot** : `InputMap` associe une liste d'`InputEvent` à une action, chacune touche, bouton ou axe (`InputEventJoypadMotion`) ; une action a une `deadzone` (défaut 0,5 en Godot 4, à vérifier). La répétition clavier vient de l'écho du système ; pas de répétition générique pour la manette (à vérifier).
- Commun : une action, N liaisons hétérogènes (touche, bouton, demi-axe avec seuil), répétition de la navigation réglée en temps.

### Fonction 4 — directions par écran

- **Unity uGUI** : `Selectable.navigation.mode` = `None`, `Horizontal`, `Vertical`, `Automatic`, `Explicit` ; `wrapAround` pour boucler.
- **Godot** : `focus_neighbor_left/right/top/bottom` et `focus_next/previous` par `Control` ; un voisin pointant sur lui-même bloque la direction (à vérifier).
- **Unreal UMG** : règles de navigation par direction sur un widget (`Escape`, `Stop`, `Wrap`, `Explicit`, `Custom`) ; Slate a une configuration de navigation analogique avec seuils (`FNavigationConfig`, à vérifier).

## Points à valider (avec recommandation)

| Réf | Question | Options | Recommandation |
|---|---|---|---|
| P1.1 | Forme de l'animation dans l'enveloppe | (a) action `animate` à clés plates (`target`, `property`, `from`, `to`, `duration_seconds`, `delay_seconds`, `easing`), jouée par l'API MGUI existante ; (b) action `play_animation` qui embarque un document `UIAnimationSerializer` (durées `TimeSpan`, storyboards imbriqués) | **(a)** : même style que `fade_screen` (`duration_seconds`, couleurs en tableau), validation au chargement avec contexte ; l'enchaînement passe par la liste d'actions. (b) reste possible plus tard. |
| P1.2 | Enchaînement | (a) l'ordre des actions + une action `wait_animations` qui attend la fin des animations lancées par l'écran ; (b) en plus, `sequence`/`parallel` imbriqués | **(a)** : plusieurs `animate` sans attente jouent en parallèle, une attente les sépare (le modèle de Godot `Tween` + `finished`). |
| P1.3 | Teinte d'une image (`MGImage.TextureColor`) | (a) enregistrer la cible depuis le moteur par `UIAnimationTargets.Register` + `UIDelegateAnimationTarget` (API publique de MGUI) ; (b) l'ajouter dans MGUI (sous-module, autre plan) ; (c) hors périmètre | **(a)** : aucune modification de MGUI ; chemin `Image.TextureColor`. |
| P1.4 | Propriétés acceptées | (a) toute cible enregistrée de type `float`, `Color` ou `Vector2` ; (b) liste fermée (`Opacity`, couleurs, `RenderTransform.Translation`, `RenderTransform.Scale`) | **(a)**, refus au chargement d'un autre type, avec le chemin et l'élément nommés. |
| P1.5 | Mode de mélange d'un élément | (a) déjà déclarable sur une image en XAML (à vérifier en T0.1), rien à ajouter ; (b) animable | **(a)** : un mode de mélange ne s'interpole pas ; le vérifier et le documenter seulement. |
| P2.1 | Marqueurs de focus pendant le blocage | (a) clé d'enveloppe optionnelle `hide_focus_markers_while_blocked` (défaut faux, comportement actuel) ; (b) toujours cachés | **(a)** : additif, pas de changement pour les écrans existants. |
| P2.2 | Ce qui bloque l'entrée | (a) une commande qui attend (`wait_fade` ou `wait_animations`) ; (b) en plus, un drapeau `blocking` sur `animate` | **(a)** : « bloquant » = « la commande attend » ; un seul mécanisme, déjà celui d'ADR-0081. |
| P3.1 | Forme des liaisons en plus | (a) tableau optionnel `additional_bindings` sur une entrée, chaque élément étant soit un `key_button` (forme existante), soit un demi-axe `{ "analog_axis", "invert", "dead_zone" }` ; (b) remplacer `key_button`/`alternative_key_button` par un tableau unique | **(a)** : additif, les fichiers existants ne changent pas ; `key_button` et `alternative_key_button` restent les deux premières liaisons. |
| P3.2 | Stockage dans le lecteur UI | (a) tableau plat des liaisons + tableaux de booléens réutilisés (aucune limite) ; (b) masque 64 bits avec plafond et refus au-delà | **(a)** : pas de plafond arbitraire, pas d'allocation par image. |
| P3.3 | Répétition | (a) garder `repeat_initial_delay_ms` et `repeat_interval_ms` (durées réelles, déjà conformes à C2), directions seulement ; (b) ajouter des clés en secondes ; (c) répétition réglable par action | **(a)** : rien à changer ; (c) n'a pas de besoin exprimé. |
| P4.1 | Directions par écran | (a) clé d'enveloppe optionnelle `navigation_directions` = `all` (défaut), `vertical`, `horizontal`, appliquée par `UINavigationInput` quand l'écran est au sommet ; (b) par élément (`Selectable.navigation.mode` de Unity) | **(a)** : même niveau que `focus_wrap`, refus au chargement sans mapping UI (comme `cancel_command`). (b) demanderait de toucher MGUI. |
| P4.2 | Liaisons gauche et droite obligatoires | (a) les garder obligatoires ; (b) les rendre optionnelles | **(a)** : P4.1 couvre le besoin d'un écran vertical sans changer une règle de validation. |
| P4.3 | Stick vers navigation | (a) demi-axe dans `additional_bindings` (P3.1), tenu quand la valeur après `invert` atteint `dead_zone`, répété comme une direction ; (b) lier `Buttons.LeftThumbstickUp…` comme bouton (seuil interne de MonoGame, non réglable, à vérifier) | **(a)** : seuil réglable, modèle de Godot et d'Enhanced Input. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/ui-transitions-and-input-actions`**, créée depuis `main` (`521052afc`). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build** `dotnet build CasaEngine.MonoGame.sln` et, dès que `CasaEngine.EditorServices` est touché, `dotnet build CasaEngine.Editor.MonoGame.sln` ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- `🧪 Needs testing` si une vérification visuelle manque (recette de l'auteur sur le sample).
- **Ne jamais laisser une tâche en 🚧** en fin de session ; `git add` fichier par fichier.
- **Langue** : plan en français ; code, commits, `docs/` et ADR en anglais.
- Dépôt public : aucun nom de jeu ni de projet tiers dans le code, les docs, les commits.
- Chemins chauds : `UINavigationInput.Update`, `DataDrivenScreen.Update`, `UIRoot.RunFrame` restent sans allocation, LINQ ni closure ; les animations et délégués sont préparés au chargement.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous verts, nouveaux tests compris.
- `python -I Tools/check_docs.py --strict` : propre.
- Smoke : `Projects/PixelUiSample` lancé ; au titre, les choix apparaissent en fondu d'opacité sans marqueur ni navigation pendant l'apparition ; Entrée, Z et Start valident ; gauche et droite ne font rien ; le stick gauche navigue avec répétition.

---

## Phase 0 — ADR

### ✅ T0.1 — ADR des quatre décisions

- Objectif : enregistrer les choix validés de P1 à P4 avant le code.
- Fichiers : `docs/decisions/<n>-data-driven-screen-element-animations.md`, `docs/decisions/<n+1>-input-blocking-and-focus-markers-during-transitions.md`, `docs/decisions/<n+2>-input-mappings-bind-any-number-of-inputs.md`, `docs/decisions/<n+3>-per-screen-navigation-directions.md`, `docs/decisions/README.md`.
- Étapes :
  1. Vérifier P1.5 (un mode de mélange d'image déclarable en XAML) et consigner le résultat.
  2. Écrire les ADR (skill `adr`, modèle `docs/decisions/template.md`), statut `Proposed`, avec « How modern engines do it », formats ajoutés et note de migration (aucune migration : clés optionnelles).
  3. Index.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(decisions): record UI animation, transition input blocking, multi-binding and navigation directions`
- Note de validation : ADR-0334 (animations), ADR-0335 (blocage et marqueurs), ADR-0336 (liaisons multiples), ADR-0337 (directions), au statut `Accepted` (approbation des recommandations par l'auteur), numéros 0334 à 0337 réservés à ce chantier. P1.5 vérifié : `<Image BlendType="..."/>` règle déjà `MGImage.BlendMode` (`MGUI/MGUI.Core/UI/XAML/Controls.cs:1278-1308`), rien à ajouter. `Tools/check-docs.sh --strict` non lancé (plus de 30 minutes) : liens relatifs des quatre ADR et lignes de `docs/decisions/README.md` vérifiés à la main.

---

## Phase 1 — Liaisons multiples (fonction 3)

### ✅ T1.1 — Format : `additional_bindings` sur une entrée de mapping

- Objectif : une entrée lit et écrit un nombre quelconque de liaisons en plus des deux existantes.
- Fichiers : `CasaEngine/Framework/Input/InputMapping.cs`, nouveau type de liaison (par exemple `CasaEngine/Framework/Input/InputBinding.cs`), `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`, `CasaEngine.Tests/Input/ButtonsMappingAssetLoaderTests.cs`.
- Étapes :
  1. Liaison = `KeyButton` ou demi-axe (`AnalogAxis`, `Invert`, `DeadZone`) ; liste `AdditionalBindings` (lecture seule exposée, ajout public), vide par défaut.
  2. `Load` : clé optionnelle `additional_bindings`, erreur avec l'index et la clé fautive ; écriture seulement si la liste n'est pas vide.
  3. `InputMapping.Update` (gameplay) : `Pressed` vrai si une liaison quelconque l'est ; un demi-axe est tenu quand sa valeur atteint son seuil.
  4. Tests : chargement sans la clé (inchangé), avec touches, boutons et demi-axes, aller-retour d'écriture, valeurs invalides refusées.
- Validation : build des deux solutions, tests.
- Commit : `feat(input): let a mapping entry bind any number of inputs`
- Note de validation : `InputBinding` (touche ou bouton, ou demi-axe de manette avec seuil dans ]0, 1]), `InputMapping.AdditionalBindings` et `AddBinding`, lecture stricte de `additional_bindings` (erreur `InvalidDataException` qui nomme l'entrée, l'index et la clé), écriture éditeur seulement si la liste n'est pas vide. Gameplay : `Pressed` vrai si une liaison quelconque l'est, `Value` inchangée. Les deux solutions buildent (0 erreur) ; tests 12508/12509, le seul échec `WalkMeshStep_DoesNotAllocate` (instable connu) passe seul ; 31 tests de `ButtonsMappingAssetLoaderTests` dont 21 nouveaux. O3 : aucune interface d'édition des mappings trouvée hors sérialiseur ; `CasaEngine.Demos/DemoInput.cs` décrit toujours les deux premières liaisons pour ses fiches (hors périmètre, non modifié).

### ✅ T1.2 — Lecteur UI : N liaisons par action, demi-axes

- Objectif : `UINavigationInput` lit toutes les liaisons d'une action UI, demi-axes de stick compris pour les directions.
- Fichiers : `CasaEngine/Framework/UI/UINavigationInput.cs`, `CasaEngine.Tests/UI/UINavigationInputTests.cs`.
- Étapes :
  1. Remplacer les masques de 2 bits (`UINavigationInput.cs:47-61`, `:157-205`) par un tableau plat de liaisons et des tableaux de booléens réutilisés (P3.2).
  2. Accepter un demi-axe sur une direction ; le refuser avec contexte sur une autre action (le refus actuel `:287-290` reste pour l'entrée analogique principale).
  3. Lecture du stick par `GamePadState.ThumbSticks` du traqueur du bureau ; `Update(TimeSpan, Func<KeyButton,bool>)` interne reçoit un lecteur de liaison injectable pour les tests.
  4. Tests : trois liaisons sur `Submit`, front unique quand deux liaisons sont tenues, répétition d'un demi-axe, seuil, entrée tenue pendant la suspension ignorée jusqu'au relâchement (comportement existant conservé).
- Validation : build, tests.
- Commit : `feat(ui): read every binding of a UI action, stick directions included`
- Note de validation : masques de 2 bits remplacés par des tableaux plats (touche ou demi-axe par liaison, emplacement de chaque liaison) et deux tableaux d'états échangés au changement ; règles d'origine conservées (front par action, liaison tenue à la construction ou pendant la suspension ignorée jusqu'au relâchement, minuterie unique). Demi-axe accepté sur les quatre directions seulement, refusé avec l'index sur une autre action ; même contrôle de manette que les boutons. Surcharge interne `Update(TimeSpan, Func<KeyButton,bool>, Func<AnalogAxis,float>)`, l'ancienne garde un stick au repos. `CasaEngine.MonoGame.sln` builde (0 erreur) ; tests 12517/12517 ; 61 tests de `UINavigationInputTests` dont 8 nouveaux (trois liaisons, front unique, seuil et répétition d'un demi-axe, suspension, refus, aucune allocation par image).

---

### ✅ T1.3 — Hystérésis du relâchement d'un demi-axe (O2)

- Objectif : décision de l'auteur du 2026-12-22 sur O2 : un demi-axe de `additional_bindings` tenu n'est relâché que sous un seuil plus bas que son seuil d'appui, réglable.
- Fichiers : `CasaEngine/Framework/Input/InputBinding.cs`, `CasaEngine/Framework/Input/InputMapping.cs`, `CasaEngine/Framework/UI/UINavigationInput.cs`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`, tests, `docs/engine/data-driven-screens.md`, `docs/decisions/0338-half-axis-release-threshold.md`.
- Étapes : clé optionnelle `release_threshold`, fraction de `dead_zone` dans ]0, 1], 0,75 par défaut (valeur par défaut dans le source d'Unity de `InputSettings.buttonReleaseThreshold`, lue le 2026-12-22 ; la page de documentation ne donne pas de défaut) ; écrite seulement si elle diffère du défaut ; lecteur UI et lecteur de gameplay.
- Validation : build, tests.
- Commit : `feat(input): release a held half axis below a lower threshold`
- Note de validation : `InputBinding.ReleaseThreshold`, `ReleasePoint`, `IsHeldAt(valeur, wasHeld)`, surcharges additives de `ForHalfAxis` et `IsPressed`. `UINavigationInput` passe l'état tenu de l'image précédente (une entrée ignorée jusqu'au relâchement comptée comme tenue) ; `InputMapping.Update` garde un état par liaison et lit toutes les liaisons à chaque mise à jour. 16 nouveaux tests (14 dans `ButtonsMappingAssetLoaderTests`, 2 dans `UINavigationInputTests`). Le chemin de gameplay n'est couvert que par `IsHeldAt` : `GamePad` n'a pas d'état injectable. Aucune allocation par image (tableaux et liste créés au chargement). ADR-0338.

## Phase 2 — Animations d'éléments (fonction 1)

### ✅ T2.1 — Format : actions `animate` et `wait_animations`

- Objectif : l'enveloppe déclare une animation d'élément et son attente.
- Fichiers : `CasaEngine/Framework/UI/MGUI/UIScreenCommandData.cs`, `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`, tests de chargement de l'enveloppe.
- Étapes :
  1. Types `Animate` (`animate`) et `WaitAnimations` (`wait_animations`) ; données : `target` (élément), `property` (chemin), `from` (optionnel), `to`, `duration_seconds`, `delay_seconds` (optionnel, défaut 0), `easing` (optionnel, défaut `Linear`).
  2. Valeur lue selon le type de la cible : nombre, couleur en tableau (forme de `ReadColor`), paire de nombres.
  3. Écriture éditeur des nouvelles clés, ordre stable.
- Validation : build des deux solutions, tests.
- Commit : `feat(ui): declare element animations in screen commands`
- Note de validation : types `Animate` et `WaitAnimations` ajoutés en fin d'énumération ; `UIScreenActionData` gagne `Property`, `AnimationFrom`, `AnimationTo` (`UIScreenAnimationValue` : un nombre ou un tableau de nombres, le sens dépend du type de la cible et n'est vérifié qu'au chargement de l'écran, T2.2), `DelaySeconds`, `Easing` ; `DurationSeconds` sert aussi à `animate`. Écriture éditeur dans l'ordre `type`, `target`, `property`, `from`, `to`, `duration_seconds`, `delay_seconds`, `easing`, nombre entier écrit en entier. Jusqu'à T2.2, un écran qui contient `animate` est refusé au chargement (type d'action non exécuté). Les deux solutions buildent ; tests 12530/12531, seul échec `WalkMeshStep_DoesNotAllocate` (instable connu), qui passe seul ; 15 nouveaux tests dans `UIScreenAssetSerializationTests`.

### ✅ T2.2 — Exécution dans `DataDrivenScreen`

- Objectif : jouer et attendre les animations, élargir les règles d'ouverture et d'attente.
- Fichiers : `CasaEngine/Framework/UI/DataDrivenScreen.cs`, `CasaEngine/Framework/UI/UIScreenActionContext.cs` si besoin, `CasaEngine.Tests/UI/DataDrivenScreenTests.cs`.
- Étapes :
  1. Au chargement : élément nommé existant, chemin enregistré et applicable (`UIAnimationTargets.IsApplicable`), type accepté (P1.4), courbe connue, durée et délai positifs ou nuls ; animation préparée une fois.
  2. Cible `Image.TextureColor` enregistrée depuis le moteur (P1.3), une seule fois.
  3. `animate` démarre l'animation ; `wait_animations` arrête la liste tant qu'une animation lancée par l'écran tourne (même mécanique que `wait_fade`, `DataDrivenScreen.cs:999`).
  4. `on_open_command` et `CheckWaits` acceptent `animate` et `wait_animations` (`DataDrivenScreen.cs:399-402`, `:537-556`).
  5. Fermeture ou destruction de l'écran : animations annulées.
  6. Tests : refus au chargement avec contexte, valeur finale après la durée, attente puis suite de la liste.
- Validation : build, tests.
- Commit : `feat(ui): run and wait for element animations in data-driven screens`
- Note de validation : chaque `animate` construit une fois au chargement un `UIPropertyAnimation<float|Vector2|Color>` de MGUI (élément nommé, chemin enregistré et applicable, type accepté, valeurs à la forme du type, courbe connue, durée et délai finis et positifs ou nuls ; refus avec la commande, l'élément et le chemin nommés) ; `animate` le démarre par `element.Animations.Start`, `wait_animations` arrête la liste tant qu'une animation de l'écran est active ; les deux entrent dans `on_open_command` et avant une attente ; `Dispose` annule les animations. Chemin `Image.TextureColor` enregistré par `UIEngineAnimationTargets` (moteur, MGUI inchangé). `CasaEngine.MonoGame.sln` builde ; tests 12557/12558 au dernier passage complet, les échecs vus (`WalkMeshStep_DoesNotAllocate`, `WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, `OpenAlCallbackDeviceLossTests`, physique et audio, hors chantier) passent seuls ; 27 nouveaux tests dans `DataDrivenScreenTests`, dont l'absence d'allocation par `Update` pendant l'attente.

---

## Phase 3 — Entrée bloquée et directions par écran (fonctions 2 et 4)

### ✅ T3.1 — Marqueurs de focus cachés pendant le blocage

- Objectif : `hide_focus_markers_while_blocked` cache les marqueurs tant que la commande de l'écran attend (fondu ou animation).
- Fichiers : `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs`, `CasaEngine/Framework/UI/DataDrivenScreen.cs`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`, `CasaEngine.Tests/UI/DataDrivenScreenTests.cs`.
- Étapes :
  1. Clé booléenne optionnelle, défaut faux.
  2. `ShowFocusMarkers` (`DataDrivenScreen.cs:711-727`) tient compte de `IsCommandSuspended` ; réécrit seulement sur changement.
  3. Tests : marqueur caché pendant `wait_fade` et `wait_animations`, réapparu au focus ensuite, comportement inchangé sans la clé.
- Validation : build des deux solutions, tests.
- Commit : `feat(ui): optionally hide focus markers while a screen waits`
- Note de validation : clé `hide_focus_markers_while_blocked` lue (booléen, sinon erreur de format), écrite seulement si vraie. `ShowFocusMarkers` cache tous les marqueurs tant que la commande attend et les réécrit seulement quand le focus ou l'état d'attente change ; un second appel après la commande, limité au changement d'état d'attente, fait apparaître le marqueur sur l'image où l'attente finit (un marqueur d'un écran gelé sous un écran modal n'est pas touché, ADR-0082). O1 mesuré (voir « Points ouverts »). Les deux solutions buildent ; tests 12563/12566, échecs `EvaluatingTheSegments_AllocatesNothing`, `WalkMeshStep_DoesNotAllocate`, `OpenAlCallbackDeviceLossTests` (hors chantier) qui passent seuls ; 8 nouveaux tests (5 dans `DataDrivenScreenTests`, 3 dans `UIScreenAssetSerializationTests`).

### ✅ T3.2 — `navigation_directions` par écran

- Objectif : un écran au sommet de pile limite les directions qui naviguent.
- Fichiers : `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs`, `CasaEngine/Framework/UI/DataDrivenScreen.cs`, `CasaEngine/Framework/UI/ScreenStack.cs`, `CasaEngine/Framework/UI/UIRoot.cs`, `CasaEngine/Framework/UI/UINavigationInput.cs`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`, tests UI.
- Étapes :
  1. Clé `navigation_directions` (`all`, `vertical`, `horizontal`), refus sans mapping UI.
  2. Propriété publique additive sur `UINavigationInput` (directions acceptées), recopiée chaque image depuis le sommet de pile dans `UIRoot.RunFrame` comme `IsSuspended` (`UIRoot.cs:177-180`).
  3. Une direction écartée n'envoie rien et ne répète pas.
  4. Tests : gauche et droite ignorées sur un écran vertical, rétablies sur un écran `all` au-dessus.
- Validation : build des deux solutions, tests.
- Commit : `feat(ui): let a data-driven screen choose the directions that navigate`
- Note de validation : `UIScreenNavigationDirections` (`all`, `vertical`, `horizontal`) lu par l'enveloppe (erreur de format sinon), écrit seulement s'il n'est pas `all` ; refus au chargement sans mapping UI. `ScreenStack.NavigationDirections` donne celles de l'écran au sommet (`All` sinon), recopiées chaque image dans `UINavigationInput.NavigationDirections` par `UIRoot.RunFrame`. Une liaison d'une direction écartée est ignorée jusqu'à son relâchement (même mécanique que la suspension), donc ne déclenche ni ne répète. Les deux solutions buildent ; tests 12578/12579, échec `EvaluatingTheSegments_AllocatesNothing` (hors chantier) qui passe seul ; 13 nouveaux tests (3 dans `UINavigationInputTests`, 3 dans `DataDrivenScreenTests`, 7 dans `UIScreenAssetSerializationTests`).

---

### ✅ T3.3 — Souris bloquée pendant l'attente (O1)

- Objectif : décision de l'auteur du 2026-12-22 sur O1 : pendant une attente (`wait_fade`, `wait_animations`), un clic ne déplace pas non plus le focus ; toutes les entrées sont bloquées, comme CommonUI suspend l'entrée pendant une transition.
- Fichiers : `CasaEngine/Framework/UI/UIRoot.cs`, `CasaEngine.Tests/UI/DataDrivenScreenTests.cs`, `docs/engine/data-driven-screens.md`, `docs/decisions/0335-input-blocking-and-focus-markers-during-transitions.md` (amendement).
- Étapes : `UIRoot.BlockPointerWhileSuspended` s'abonne une fois au gestionnaire souris prioritaire du bureau MGUI et marque l'appui et la molette comme traités tant que `MGDesktop.IsNavigationInputSuspended` est vrai, avant toute fenêtre ; MGUI n'est pas modifié.
- Validation : build, tests.
- Commit : `feat(ui): block the mouse while a screen waits`
- Note de validation : 4 nouveaux tests dans `DataDrivenScreenTests` (clic sans effet sur le focus pendant l'attente puis effectif après, bouton appuyé pendant l'attente et relâché après sans commande, molette bloquée puis rétablie, clic hors attente) ; sans l'appel, 3 d'entre eux échouent. Le survol reste libre (il ne déplaçait déjà pas le focus). Abonnement unique, aucune allocation par image.

## Phase 4 — Sample et documentation

### ✅ T4.1 — Sample

- Objectif : montrer les quatre fonctions dans `Projects/PixelUiSample`.
- Fichiers : `Projects/PixelUiSample/Screens/title.uiscreen`, `Projects/PixelUiSample/ui-input.buttonsMapping`, `Projects/PixelUiSample/README.md`.
- Étapes :
  1. Apparition des choix en `animate` d'opacité avec `wait_animations` dans `on_open_command`, marqueurs cachés pendant ce temps.
  2. `Submit` lié à Z, A et Start (et Entrée) ; directions liées au stick gauche avec seuil.
  3. `navigation_directions: "vertical"` sur le titre.
- Validation : lancer le sample, observer le smoke de « Validation globale » ; 🧪 jusqu'à la recette de l'auteur.
- Commit : `feat(samples): show element animations, multi-binding and vertical navigation`
- Note de validation : `title.xaml` regroupe les quatre boutons dans un panneau `Choices` (`Opacity="0"`) ; `on_open_command` fait le fondu existant, `wait_fade`, puis deux `animate` (opacité 0 à 1 et translation de [0, 8] à [0, 0], 0,6 s, `QuadOut`) et `wait_animations` ; `hide_focus_markers_while_blocked` et `navigation_directions: "vertical"` sur le titre ; `Submit` reçoit Entrée et Start, chaque direction un demi-axe du stick gauche au seuil 0,5. `ProjectScreenAssetTests` (écrans et mapping du sample) passe. Sample lancé le 2026-12-22 sous verrou d'écran : ouverture animée observée image par image, gauche et droite sans effet sur le titre, Entrée lance FADE OUT, curseur caché pendant ce fondu. Manette non essayée (aucune branchée). Recette de l'auteur le 2026-12-22 sur la page `uit-recette.html` : « Conforme, recommandations OK, fusion locale OK ».

### ✅ T4.2 — Documentation

- Objectif : documenter les formats et le comportement.
- Fichiers : `docs/engine/data-driven-screens.md` (en-tête `Verified against` mis à jour), doc du format des mappings s'il en existe une (à localiser), `docs/engine/README.md` si un fichier est ajouté.
- Étapes : clés nouvelles, exemples, limites (pas de storyboard imbriqué, directions au niveau de l'écran), risques.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(engine): describe element animations, input blocking, bindings and navigation directions`
- Note de validation : `docs/engine/data-driven-screens.md` (en-tête vérifié contre `e662f842a`) décrit `animate` et `wait_animations` (nouvelle section « Element animations »), `hide_focus_markers_while_blocked` (enveloppe et attente), `additional_bindings` et les demi-axes (nouvelle section « Several inputs for one action »), `navigation_directions` (« What a screen declares »), les nouvelles erreurs et les limites (pas de storyboard imbriqué, chemins `Thickness` refusés, directions au niveau de l'écran, seuil sans hystérésis, clic pendant une attente, manette non essayée). Ligne de `docs/engine/README.md` alignée sur le nouveau résumé ; aucun fichier ajouté. O4 : le format `.buttonsMapping` est documenté dans ce même fichier, section « The input mapping » ; aucune autre doc trouvée. `Tools/check-docs.sh --strict` non lancé (trop lent, consigne du lancement) : ancres internes (`#element-animations`, `#fades`, `#navigation`) et lien de la ligne d'index vérifiés à la main.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Mesuré le 2026-12-22 (bureau sans affichage des tests) : pendant une attente, le survol d'un bouton ne déplace pas le focus (test `TheMouseOverAButtonDuringAWait_DoesNotMoveTheFocus`) ; un clic sur un autre bouton déplace le focus MGUI vers ce bouton, sa commande étant ignorée (`DataDrivenScreen.Remember`). Décision de l'auteur le 2026-12-22 : toutes les entrées sont bloquées, souris comprise ; fait en T3.3 (amendement de l'ADR-0335). | T3.1, T3.3 |
| O2 | Décision de l'auteur le 2026-12-22 : hystérésis ajoutée en T1.3 (`release_threshold`, ADR-0338). | T1.2, T1.3 |
| O3 | Éditeur : aucune interface d'édition des mappings ni des commandes d'enveloppe n'a été trouvée hors sérialiseur ; si elle existe, elle doit montrer les nouvelles clés. | T1.1, T2.1 |
| O4 | Résolu le 2026-12-22 : le format `.buttonsMapping` est décrit dans `docs/engine/data-driven-screens.md` (« The input mapping »), complété par « Several inputs for one action ». | T4.2 |

## Hors périmètre

- Modification de `MGUI/` (nouvelle cible ou navigation par élément).
- Document d'animation `UIAnimationSerializer` embarqué, storyboards imbriqués (P1.1 b).
- Répétition réglable par action, autre que les directions (P3.3 c).
- Navigation par élément (P4.1 b) et règles `Stop`/`Escape` par direction.
- Interface d'édition dédiée des mappings et des commandes dans l'éditeur.
