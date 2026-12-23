# Proposal

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

## Questions pour l'auteur

**Accord de l'auteur, 2026-12-23** : plan approuvé, avec l'option recommandée pour chaque question (Q1 : A, Q2 : A (plan `add-ui-input-for-every-gamepad`)).

**Q1. La souris change-t-elle un sélecteur ?**
- A (recommandée) : oui. Une option peut nommer un bouton, et un clic la choisit. Un menu d'options utilisable seulement à la manette surprendrait sur PC.
- B : non, clavier et manette seulement pour commencer.

**Q2. Une seconde manette peut-elle piloter les menus ?**
Aujourd'hui, une action d'interface liée à une autre manette que la première est refusée au chargement. Un menu à deux joueurs en a besoin.
- A (recommandée) : un autre changement, petit, qui laisse la mise en correspondance de l'interface lire plusieurs manettes. Ce n'est pas un sujet de réglages.
- B : l'ajouter ici.

## Why

Un projet sans DLL peut ouvrir un écran, mais ses écrans ne savent ni montrer un réglage, ni le changer, ni l'enregistrer. Un menu d'options demande aujourd'hui une classe C#, qui perd alors les champs de données de l'écran.

Origine du besoin : changement `add-options-menu-and-saves` du dépôt dbz-legends-decomp.

## What Changes

**Faits vérifiés**
- Les dix actions d'écran sont `open_screen`, `close_screen`, `change_world`, `play_sound`, `quit`, `fade_screen`, `wait_fade`, `animate`, `wait_animations` et `play_animation` (`CasaEngine/Framework/UI/MGUI/UIScreenCommandData.cs`). Aucune ne touche un réglage.
- La spec `ui-screen-commands` n'en cite que huit : `animate` et `wait_animations` y manquent. Ce changement corrige cette liste en y ajoutant les siennes.
- Un écran en données n'a pas de modèle de vue, et une sous-classe C# ne lit aucun champ de l'enveloppe (ADR-0038, ADR-0078, `docs/engine/data-driven-screens.md`).
- `focus_markers` montre déjà un élément selon l'état du focus, à place constante.
- Un bouton MGUI ne consomme que Submit (`MGUI.Core/UI/MGButton.cs`, `TryHandleNavigationAction`) ; gauche et droite déplacent alors le focus. `navigation_directions` filtre les directions avant l'envoi (`CasaEngine/Framework/UI/UINavigationInput.cs`, `IsAccepted`).
- `default_focus` est fixe et appliqué une fois (`DataDrivenScreen.cs:1260`). Rien ne garde la dernière ligne : `open_screen` crée un nouvel écran.
- `GamePadManager.IsGamePadConnected` existe (`CasaEngine/Engine/Input/GamePadManager.cs:59`).
- Aucun changement OpenSpec ouvert ne couvre ce besoin.

**Périmètre**
- Un champ `selectors` : un élément focalisable, des options, et gauche / droite pour changer.
- Un sélecteur est lié à un réglage, ou à un état propre à l'écran.
- Une option peut avoir une condition « manette branchée », et une commande lancée quand on valide.
- Trois actions : `save_settings`, `reload_settings`, `reset_setting`, avec une commande par résultat pour les deux premières.
- Un champ `remember_state` : l'écran retrouve son focus et ses états pendant la session.

**Hors périmètre**
- L'écran de réglage des touches : `add-runtime-input-rebinding`.
- Les curseurs et les nombres.
- Un langage de conditions, ou des conditions entre actions.
- Un panneau d'éditeur : ces champs s'écrivent à la main, comme les commandes.

## Capabilities

### New Capabilities

- `ui-screen-settings` : les sélecteurs, les actions de réglages et la mémoire d'un écran en données.

### Modified Capabilities

- `ui-screen-commands` : la liste des types d'action reconnus.

## Impact

- **Runtime** : `UIScreenAsset.cs`, `UIScreenCommandData.cs`, `DataDrivenScreen.cs`, `UIScreenActionContext.cs`, `UINavigationInput.cs`, `UIRoot.cs`, `GameManager.cs`, `ScreenGameServices.cs`.
- **Éditeur** : `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`.
- **MGUI** : aucun changement prévu.
- **Sample** : l'écran d'options de `Projects/PixelUiSample`.
- **Documentation** : `docs/engine/data-driven-screens.md`, un ADR.
- **Compatibilité** : additive. Un `.uiscreen` sans ces champs se réécrit à l'identique.
- **Dépendance** : `add-user-settings`.
