# Proposal

## Règle moteur moderne

Toute décision suit cette règle : il faut implémenter le jeu et les features comme si on le faisait dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX, on ne rajoute pas au moteur d'exception de feature qui ne soit pas « moderne », et on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

## Questions pour l'auteur

**Accord de l'auteur, 2026-12-23** : plan approuvé, avec l'option recommandée pour chaque question (Q1 : A, valeurs dans une liste déclarée ; Q2 : A, `change_world` ne transmet rien).

**Q1. Un paramètre prend-il ses valeurs dans une liste déclarée, ou accepte-t-il un texte libre ?**
- A (recommandée) : une liste déclarée (`one`, `two`). Tout se contrôle au chargement, pour chaque valeur, et l'aperçu de l'éditeur sait quoi proposer. Les deux besoins connus ont deux valeurs chacun.
- B : du texte libre, inséré dans les champs et dans les textes. Plus souple, mais une faute ne se voit qu'à l'ouverture, et il faut une syntaxe d'insertion.

**Q2. L'action `change_world` transmet-elle aussi des paramètres ?**
- A (recommandée) : non, pas dans ce changement. Un monde ouvre son écran par sa cinématique de démarrage, qui pourra passer des paramètres fixes. Aucun des deux écrans doublés n'a besoin de plus.
- B : oui. Il faut alors décider où ces valeurs vivent pendant le chargement et qui les lit. Unreal a un équivalent (les options d'Open Level) ; aucun équivalent direct n'a été trouvé dans les pages lues de Unity et de Godot.

## Why

Un écran en données ne reçoit rien à son ouverture. Un jeu qui veut le même écran pour le joueur 1 et le joueur 2, ou le même menu avec une autre arrivée, doit écrire deux fichiers presque identiques. Les moteurs modernes évitent cette copie : une instance reçoit ses valeurs quand on la crée.

## What Changes

### Faits vérifiés

Moteur, au commit `061506512` :

- `DataDrivenScreen` se construit avec un nom d'asset et un contexte, sans valeur d'ouverture (`CasaEngine/Framework/UI/DataDrivenScreen.cs:149`, `:159`).
- `open_screen` ne contrôle que l'existence de l'écran visé (`DataDrivenScreen.cs:740`) et n'en transmet que le nom ; le contexte public expose `Action<string> OpenScreen` et `Action<string> ChangeWorld` (`CasaEngine/Framework/UI/UIScreenActionContext.cs:27`, `:33`).
- L'action de cinématique `OpenScreen` ne porte que `target` (`CasaEngine/Framework/Cutscenes/OpenScreenCutsceneActionData.cs`) et passe par `GameManager.OpenScreenFromCutscene` (`CasaEngine/Framework/Application/GameManager.cs:411`).
- `on_open_command` part au chargement, avant la première image (`DataDrivenScreen.cs:706`, ADR-0082).
- `remember_state` range le focus et les états par identifiant d'asset seul (`CasaEngine/Framework/UI/ScreenMemory.cs`) : deux usages d'un même écran se les partageraient.
- Un champ texte de l'enveloppe refuse aujourd'hui un objet JSON avec une erreur de format (`UIScreenAsset.ReadOptionalString`). Accepter un objet à cet endroit ne change donc la lecture d'aucun fichier valide.
- Aucun écran en données n'a de `DataContext` : rien n'en pose un dans `CasaEngine/Framework/UI` (recherche textuelle). Il n'existe donc pas de liaison de texte à réutiliser.

Équivalents déjà présents, et pourquoi ils ne suffisent pas :

- Un sélecteur peut ouvrir un écran différent par option (`ScreenSelectors`) : cela choisit entre deux fichiers, sans éviter le second.
- Un sélecteur `state` montre un marqueur par valeur, mais sa valeur vient du joueur et de l'écran lui-même, pas de l'appelant.

Besoin, dans dbz-legends-decomp (changements DBZ `add-options-menu-and-saves`, décision 7, et `add-mode-select-menu`, décision 4) :

- `ButtonScreenUiWriter.cs` écrit un écran de boutons par joueur. Les deux ne diffèrent que par le réglage lu (`:179`), le réglage remis au défaut (`:207`) et une image (`:115`).
- `ModeSelectUiWriter.cs` écrit `ModeSelect` et `ModeSelectReturn` (`:77`). Ils diffèrent par le focus de départ (`:314`), la commande d'ouverture (`:325`) et des éléments propres à l'entrée complète (`:101`, `:109`, `:130`). L'écran des options revient par `open_screen`, dans le même monde.

Hypothèse à confirmer dans la tâche 3.1 : la commande d'ouverture choisie par le paramètre suffit à poser l'état initial du menu de retour (déduit du départ avant la première image ; non essayé).

### Comparaison avec les moteurs modernes

| Moteur | Ce que dit la documentation officielle | Conséquence ici |
|---|---|---|
| Unreal | [Expose on Spawn](https://dev.epicgames.com/documentation/en-us/unreal-engine/blueprint-variables-in-unreal-engine) rend une variable réglable à la création d'un Blueprint. Le guide des [modèles de widgets UMG](https://dev.epicgames.com/documentation/en-us/unreal-engine/creating-umg-widget-templates-in-unreal-engine) coche cette option pour régler la variable depuis un autre widget. | Même idée : paramètre déclaré par l'écran, donné par l'appelant. |
| Unity | En UXML, les [attribute overrides](https://docs.unity3d.com/Manual/UIE-reuse-uxml-files.html) instancient le même modèle plusieurs fois avec d'autres valeurs. | Même idée, à l'instanciation d'un modèle. |
| Godot | Une propriété [`@export`](https://docs.godotengine.org/en/stable/tutorials/scripting/gdscript/gdscript_exports.html) a une valeur par défaut, et [chaque instance](https://docs.godotengine.org/en/stable/getting_started/step_by_step/instancing.html) peut la changer sans toucher aux autres. | Même idée, avec valeur par défaut. |

Non trouvé dans les pages lues :

- une action toute faite « ouvrir cet écran avec ces paramètres », en données, dans Unity ou Godot : on y instancie puis on règle, par script ;
- une phrase officielle disant que le nœud Create Widget d'Unreal affiche les variables Expose on Spawn ; la page le montre pour Spawn Actor from Class.

Pour un changement de monde, Unreal passe une [chaîne d'options](https://dev.epicgames.com/documentation/en-us/unreal-engine/BlueprintAPI/Game/OpenLevel_byObjectReference) à Open Level. [`LoadSceneParameters`](https://docs.unity3d.com/ScriptReference/SceneManagement.LoadSceneParameters.html) d'Unity ne porte que deux modes de chargement. [`change_scene_to_file`](https://docs.godotengine.org/en/stable/classes/class_scenetree.html) de Godot ne prend qu'un chemin, et sa documentation oriente vers un [autoload](https://docs.godotengine.org/en/stable/tutorials/scripting/singletons_autoload.html) pour garder des données entre scènes.

### Périmètre

- L'enveloppe `.uiscreen` déclare des paramètres : un nom, des valeurs, une valeur par défaut, et les éléments montrés pour chaque valeur.
- Une liste fermée de champs choisit son contenu selon un paramètre : focus de départ, commande d'ouverture, réglage des lignes de boutons, réglage d'un sélecteur, cible de `reset_setting`.
- `open_screen` et l'action de cinématique `OpenScreen` donnent des valeurs.
- `remember_state` garde une mémoire par jeu de valeurs.
- L'aperçu de l'éditeur choisit les valeurs à montrer ; l'enregistrement garde les nouveaux champs.

Un écran sans paramètre, et une ouverture sans paramètre, ne changent pas.

### Hors périmètre

- Paramètres transportés par `change_world` (Q2), texte libre et nombres (Q1).
- Transmettre le paramètre reçu à un autre écran ; rendre un résultat à l'appelant.
- Liaison de données générale, éditeur visuel de l'enveloppe.
- Conversion des écrans de dbz-legends-decomp : elle se fait dans ce dépôt, après ce changement.

## Capabilities

### New Capabilities

- `ui-screen-parameters` : déclaration, choix de contenu, ouverture et mémoire d'un écran qui reçoit des paramètres.

### Modified Capabilities

- `cutscene-actions` : l'action OpenScreen accepte des paramètres.
- `screen-editor` : aperçu par valeur et conservation des champs.

## Impact

- **Runtime** (`CasaEngine`) : `UIScreenAsset`, `UIScreenCommandData`, `DataDrivenScreen`, `ScreenMemory`, `UIScreenActionContext`, `GameManager`, action de cinématique OpenScreen.
- **Éditeur** (`CasaEngine.EditorServices`, `CasaEngine.Editor`) : écriture de l'enveloppe et des cinématiques, aperçu d'écran, propriétés de l'action OpenScreen.
- **API publique** : ajouts seulement.
- **Format** : champs facultatifs ; les fichiers existants se lisent et se réécrivent à l'identique.
- **MGUI** : aucun changement.
- **Dépendances** : `add-ui-screen-settings-binding` et `add-runtime-input-rebinding`, présents dans la base et non archivés. Ce changement n'ajoute que des exigences nouvelles, pour ne pas entrer en conflit avec leurs deltas. Il est indépendant de `add-ui-animation-step-easing`.

## Documentation Impact

- **Engine** : `docs/engine/data-driven-screens.md` (enveloppe, actions, mémoire, erreurs, limites, cinématique de démarrage).
- **Editor** : `docs/editor/ui-screens-editor.md` (choix des valeurs dans l'aperçu) et le guide de l'éditeur de cinématiques pour l'action OpenScreen.
- **Architecture** : `docs/architecture/ui-screens.md` (résolution des valeurs, mémoire).
- **Tutorials** : aucun ; le tutoriel d'écran ne touche pas l'enveloppe.
- **ADR** : un ADR, numéro pris au moment de l'écrire.
- **Screenshots** : une capture de l'aperçu avec le choix des valeurs, si l'éditeur peut être piloté.
- **Examples** : `Projects/PixelUiSample`, un écran de boutons pour deux joueurs, et son `README.md`.
- **Documentation validation** : relecture contre le code, `Tools/check-docs.sh --strict`, ligne S24 de `docs/documentation-coverage.md`.
