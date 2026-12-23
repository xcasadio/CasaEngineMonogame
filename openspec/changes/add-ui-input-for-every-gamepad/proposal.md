# Proposal

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

**État : approuvé par l'auteur le 2026-12-23, option A pour Q1, Q2 et Q3.**

## Questions pour l'auteur

**Réponses du 2026-12-23 : A pour Q1, A pour Q2, A pour Q3.**

**Q1. Que fait un projet qui ne dit rien ?**
- A (recommandée) : il garde la première manette, comme aujourd'hui. Aucun projet existant ne change ; un projet demande « toutes » en une ligne.
- B : toutes les manettes pilotent les menus dès la mise à jour, y compris dans les projets existants.

**Q2. Où le projet choisit-il ses manettes ?**
- A (recommandée) : une clé `UIGamePads` dans le fichier de projet, à côté de `UIInputMapping`. Elle vaut `"All"` ou une liste, par exemple `[1, 2]`. Chaque action de l'interface est alors lue sur toutes ces manettes, et le numéro de manette écrit dans chaque action n'a plus d'effet sur l'interface.
- B : action par action, dans le `.buttonsMapping`, avec le numéro qui s'y trouve déjà. C'est plus fin, mais il faut répéter chaque action pour chaque manette, et le format n'a pas de valeur « toutes ».

**Q3. Un jeu doit-il pouvoir changer ces manettes pendant la partie ?**
Exemple : seul le joueur qui a mis en pause pilote le menu de pause.
- A (recommandée) : pas dans ce changement. Le choix est fixe pour tout le jeu.
- B : oui, par écran ou par code. Le plan est alors à agrandir.

## Why

L'auteur veut que n'importe quelle manette, ou des manettes choisies par le projet, pilote les menus. Aujourd'hui, seule la première le peut. Origine du besoin : question 2 de `add-ui-screen-settings-binding`, menu à deux joueurs de `add-options-menu-and-saves` (dépôt dbz-legends-decomp).

## What Changes

**Faits vérifiés dans le code**
- `UINavigationInput` refuse une action d'interface liée à une autre manette que celle du lecteur de MGUI (`CasaEngine/Framework/UI/UINavigationInput.cs`, `CheckGamePad`). Une entrée nommée, lue par `input_commands`, est ignorée en silence dans le même cas (`AddNamedInput`).
- L'état lu est toujours celui de `Desktop.InputTracker.GamePad` (`IsHeldOnDevices`, `ReadAxisOnDevices`). Ce lecteur n'a qu'un `PlayerIndex`, la première manette par défaut (`MGUI.Shared/Input/GamePad/GamePadTracker.cs`).
- `UIRoot.Update` passe avant les composants du jeu : `InputComponent.GamePadManager` donnerait à l'interface l'état de l'image précédente (`CasaEngineGame.Update`).
- `TryHandleInputAction` ne reçoit pas de numéro de manette, seulement la source « manette » : MGUI n'a pas besoin de savoir laquelle (`MGUI.Core/UI/MGDesktop.cs`).
- Sans `UIInputMapping`, c'est MGUI qui lit la manette, avec ses tables fixes et ce seul lecteur.
- Un projet sans la clé de mise en correspondance ne construit pas de `UINavigationInput` (`UIRoot`).

**Périmètre**
- La clé de projet `UIGamePads` : absente, `"All"`, ou une liste de numéros de 1 à 4.
- La navigation, les demi-axes, la répétition et `input_commands` lus sur toutes les manettes choisies.
- Une manette branchée ou débranchée pendant le jeu.

**Hors périmètre**
- Un focus par joueur, ou deux joueurs qui naviguent chacun dans leur menu en même temps.
- L'attribution des manettes aux joueurs dans le jeu.
- La lecture propre à MGUI, sans `UIInputMapping` : la clé est alors refusée avec un message clair.
- Le numéro de la manette donné aux commandes d'écran.

## Place dans l'ordre

Juste après `add-ui-screen-settings-binding` et avant `add-runtime-input-rebinding`. Il touche la même classe que les sélecteurs, donc mieux vaut passer après eux ; l'écran des touches du joueur 2 en profite ensuite. Rien n'en dépend : si l'accord n'est pas arrivé à ce moment, `add-runtime-input-rebinding` commence et ce plan passe en dernier.

## Capabilities

### New Capabilities

- `ui-gamepads` : les manettes qui pilotent l'interface.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `ProjectSettings.cs`, `ProjectSettingsHelper.cs`, `CasaEngineGame.cs`, `UIRoot.cs`, `UINavigationInput.cs`.
- **Éditeur** : aucun ; la clé est gardée à l'enregistrement du projet par le même `ProjectSettingsHelper`.
- **MGUI** : aucun changement prévu.
- **Compatibilité** : additive avec Q1-A. Sans la clé, les mêmes mises en correspondance sont acceptées et refusées.
- **Dépendances** : aucune obligatoire.

## Documentation Impact

- **Engine** : `docs/engine/data-driven-screens.md` et `docs/engine/input.md` (la clé, ses erreurs, ses limites).
- **Editor** : None, aucun écran d'éditeur ne change.
- **Architecture** : `docs/architecture/input.md` (d'où l'interface lit les manettes).
- **Tutorials** : None, aucun tutoriel ne parle de ce sujet.
- **ADR** : un, qui complète ADR-0080.
- **Screenshots** : None, rien de visible.
- **Examples** : `Projects/PixelUiSample` accepte toutes les manettes.
- **Documentation validation** : relecture contre le code, liens contrôlés.
