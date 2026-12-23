# Proposal

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

## Why

Un écran en données ne peut pas porter de règles de jeu : `open_screen` crée toujours un `DataDrivenScreen`, qui est scellé. Dans dbz-legends-decomp, le changement `add-vs-character-select` (décision 2) est bloqué par ce manque : trois écrans ont besoin d'une petite classe à côté de leur mise en page.

## What Changes

- L'enveloppe `.uiscreen` accepte un champ facultatif `screen_class_name` : le nom complet d'une classe de la DLL du jeu, dérivée de `DataDrivenScreen`.
- `DataDrivenScreen` n'est plus scellé. Une classe dérivée lit les paramètres d'ouverture, choisit le focus de départ, est prévenue des commandes, peut en lancer, et joue ses animations sans passer par une commande.
- Une classe absente ou d'un mauvais type fait échouer l'ouverture de l'écran, avec une erreur qui nomme la classe et le fichier.
- L'éditeur affiche l'écran sans créer la classe.

Un écran sans `screen_class_name` ne change pas.

### Faits vérifiés

Au commit `1f6ca71fe` :

- `GameplayModeAsset.CreateMode` crée sa classe par `ElementFactory.CreateScriptObject<GameplayMode>` : nom complet exact, cherché dans les seules DLL de jeu inscrites, constructeur public sans paramètre obligatoire (ADR-0075). L'erreur nomme déjà la clé, la classe, le fichier et les DLL.
- Les constructeurs de `DataDrivenScreen` ont tous des paramètres. `XamlUIScreenBase` garde son enveloppe dans des champs `readonly`. Une classe trouvée par ce mécanisme ne peut donc pas encore recevoir son enveloppe.
- `GameManager.CreateDataDrivenScreen` est le point de passage de `open_screen`, de `FirstScreenName` et des actions de cinématique `OpenScreen` et `PlayVideo`.
- L'aperçu de l'éditeur construit la fenêtre par `UIScreenPreviewBuilder`, sans `DataDrivenScreen`.
- L'éditeur n'ouvre aucun écran en données, même en Play : ses trois politiques ont `UseExternalViewManagement`, et `OpenFirstScreen` et `OpenScreenFromCutscene` s'arrêtent alors.
- Le `Dispose` d'un écran retire ses liaisons du registre statique de MGUI.

### Comparaison avec les moteurs modernes

| Moteur | Documentation officielle | Conséquence ici |
|---|---|---|
| Unreal | [`UUserWidget`](https://dev.epicgames.com/documentation/unreal-engine/API/Runtime/UMG/UUserWidget) est la classe C++ de base d'un widget, avec `NativeOnInitialized`, `PlayAnimation` et `StopAnimation`. Un [Widget Blueprint](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/WidgetBlueprint?application_version=5.6) l'étend. | La mise en page nomme sa classe, et le moteur appelle une méthode d'initialisation. |
| Unity | [UI à l'exécution](https://docs.unity3d.com/6000.0/Documentation/Manual/UIE-get-started-with-runtime-ui.html) : un `MonoBehaviour` agit sur les contrôles d'un `UIDocument`, dans `OnEnable`, une fois le document chargé. Unity 6.7 remplace [`UIDocument`](https://docs.unity3d.com/Manual/UIE-create-ui-document-component.html) par `PanelRenderer`. | Le code arrive après le chargement de la mise en page. |
| Godot | Un [script s'attache à un nœud](https://docs.godotengine.org/en/stable/getting_started/step_by_step/scripting_first_script.html). Il ne tourne [dans l'éditeur](https://docs.godotengine.org/en/stable/tutorials/plugins/running_code_in_the_editor.html) qu'avec `@tool`. | L'éditeur montre l'écran sans exécuter sa classe. |

Non trouvé dans une page officielle : le guide du changement de classe parente d'un Widget Blueprint. Seuls des fils du forum d'Epic le décrivent.

### Hors périmètre

- Ouvrir les écrans pendant le Play de l'éditeur : il ne le fait pas aujourd'hui.
- Exécuter la classe dans l'aperçu, ou choisir la classe dans une liste de l'éditeur : l'enveloppe ne s'y édite pas.
- Focus d'interface par joueur, session de jeu qui survit au changement de monde.
- Le bloc d'échelle de `DataDrivenScreen`, déplacé en ce moment par `xcasadio/bound-screen-scale`.

## Capabilities

### New Capabilities

- `ui-screen-class` : classe de jeu nommée par un écran en données.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `UIScreenAsset`, `XamlUIScreenBase`, `DataDrivenScreen`, `UIScreenActionContext`, `GameManager`.
- **Éditeur** : aucun code ; des tests seulement.
- **API publique** : ajouts seulement ; `DataDrivenScreen` devient héritable.
- **Format** : un champ facultatif.
- **MGUI** : aucun changement.
- **Dépendance** : `add-ui-screen-open-parameters`, sur lequel cette branche est posée.

## Documentation Impact

- **Engine** : `docs/engine/data-driven-screens.md`, section sur la classe d'un écran.
- **Editor** : `docs/editor/ui-screens-editor.md`, une phrase : la classe n'est pas exécutée.
- **Architecture** : `docs/architecture/ui-screens.md`, création et durée de vie.
- **Tutorials** : aucun ; le tutoriel d'écran ne touche pas l'enveloppe.
- **ADR** : un ADR, statut Proposed, numéro provisoire.
- **Screenshots** : aucune, rien de visible ne change.
- **Examples** : un extrait de classe dans le guide, repris d'un test. `Projects/PixelUiSample` n'a pas de DLL de jeu.
- **Documentation validation** : relecture contre le code, contrôle ciblé des liens, ligne S24 de `docs/documentation-coverage.md`.
