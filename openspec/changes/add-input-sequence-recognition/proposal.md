# Proposal

## Règle moteur moderne

Règle de l'auteur (2026-12-22) : « il faut implémenter le jeu et les features comme si on le faisait dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX, on ne rajoute pas au moteur d'exception de feature qui ne soit pas "moderne", et on ne contourne pas les features du moteur dans la DLL gameplay. »

Les durées sont en secondes, jamais en nombre d'images.

## Décisions de l'auteur

**Accord de l'auteur, 2026-12-23** : plan approuvé, avec les choix suivants. La rotation est gardée.

| Question | Décision |
|---|---|
| Q1. Deux suites se terminent sur le même appui, comme « Bas, Droite, Attaque » et « Droite, Attaque » | **A.** Le moteur signale les deux. Le jeu les demande dans son ordre de priorité, et la première prise consomme l'appui. |
| Q2. Horloge des délais | **A.** Le temps réel. C'est une exception assumée à la règle d'échelle de temps d'`openspec/config.yaml` : les doigts du joueur ne ralentissent pas avec le jeu, et un arrêt sur image ne doit pas perdre ses appuis. |
| Q3. Inversion de gauche et droite selon le côté du personnage | **B.** Pas dans le moteur : le jeu déclare une suite par côté et lit la bonne. Aucune documentation moderne lue ne montre cette fonction. |
| Q4. Éditeur | **A.** Un document crée et modifie les suites, et montre les actions en lecture seule. |
| Q5. Lecture d'un appui récent | **A.** `TryConsumeAction(nom, secondes)` accepte un appui récent, une seule fois. |

## Why

Un jeu de combat ou d'action demande des doubles appuis, des suites, des rotations et des appuis répétés. Aujourd'hui, une action ne connaît que son état actuel et le précédent : chaque jeu devrait réécrire cette reconnaissance dans sa DLL.

Origine du besoin : `add-input-sequence-recognition`, §6 de `CASAENGINE_BATTLE_STUDY.md` dans le dépôt dbz-legends-decomp (branche `xcasadio/battle-study`). Il y bloque les futurs changements `add-fighter-melee-combat` et `add-fighter-ki-attacks`.

## What Changes

### Faits vérifiés dans le moteur

Lecture de `D:/development/repo/ce-rebinding`, commit `b2526a6a7`. Rien n'a été compilé ni lancé. Tout est **prouvé** par la lecture, sauf mention.

- Une action garde `Pressed` et `PressedPreviousFrame`, sans date (`CasaEngine/Framework/Input/InputMapping.cs:12-13`, `:81-83`).
- La clé de projet `PlayerInputMapping` donne à chacun des quatre joueurs sa copie des actions, sur sa manette (`PlayerInputMappings.cs`, `Load`). Le clavier reste partagé : une touche agit pour tous les joueurs (ADR-0398).
- Après un échange, un bouton encore tenu ne compte qu'une fois relâché (`InputMapping.cs:47-49`, `:68-72`).
- `PlayerInput` refuse la lecture si l'entrée du joueur est coupée, ou si le clavier est indisponible et qu'aucune manette n'est branchée (`PlayerInput.cs`, `FindReadableAction`).
- `InputComponent.Update` reçoit le temps écoulé, mais ne le donne pas aux actions (`InputComponent.cs`, `Update`). Il passe après le monde : le jeu lit l'état de la mise à jour précédente (`docs/architecture/input.md`, « Update and render order »).
- Fenêtre inactive : le clavier est vidé (`MonoGameWindowInputSource.cs:57`). Je n'ai trouvé aucun traitement semblable pour la manette. Son comportement réel dans ce cas est **inconnu**.
- L'éditeur écrit les `.buttonsMapping` (`EditorAssetJsonSerializer.cs`, `SaveButtonsMapping`), mais n'a aucun document pour eux (`GameEditor.cs`, `GetAssetDocumentRoutes` ; `docs/editor/asset-documents.md:124`).
- Le dossier `Engine/Input/Sequences` ne contient que `ButtonMapper`, une structure de l'ancien système de touches. Aucune reconnaissance n'existe.

### Ce que font les moteurs modernes

| Moteur | Ce que dit sa documentation | Ce que je reprends |
|---|---|---|
| [Unity, Interactions](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.15/manual/Interactions.html) | `MultiTap` compte des appuis courts, avec `tapTime`, `tapDelay` et `tapCount`, en secondes. L'ordre des interactions change le résultat. | Le nombre d'appuis et un délai en secondes |
| [Unity, InputSettings](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.15/api/UnityEngine.InputSystem.InputSettings.html) | `shortcutKeysConsumeInput` : une action peut consommer l'entrée et bloquer celles qui la partagent. | La consommation d'un appui |
| [Unreal, trigger Combo](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/InputTriggerCombo?application_version=5.3) | Les étapes sont des actions, dans l'ordre. Le déclencheur agit une image, puis repart de zéro. | Des étapes qui nomment des actions, et la remise à zéro |
| [Unreal, étape de Combo](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/InputComboStepData?application_version=5.3) | `time_to_press_key` part de l'étape précédente et ne sert pas à la première. | Le champ `within` |
| [Unreal, Enhanced Input](https://dev.epicgames.com/documentation/en-us/unreal-engine/enhanced-input-in-unreal-engine) | « Chorded Action » ne se déclenche qu'avec une autre action. Des contextes avec priorité règlent les conflits. | Rien : le jeu teste déjà deux actions ensemble |
| [Godot, Input](https://docs.godotengine.org/en/stable/classes/class_input.html), [InputMap](https://docs.godotengine.org/en/stable/classes/class_inputmap.html), [souris](https://docs.godotengine.org/en/stable/classes/class_inputeventmousebutton.html) | Des actions nommées et `is_action_just_pressed`. Le double clic existe pour la souris. Je n'ai pas trouvé de suite d'actions dans ces pages. | La lecture par nom |

Aucune de ces pages ne décrit de rotation. C'est un ajout générique, utile pour les demi-tours et tours de stick.

### Périmètre

- Un champ facultatif `sequences` dans `.buttonsMapping`. Une suite a un nom, lu comme celui d'une action.
- Trois sortes d'étapes : un appui, des appuis répétés, une rotation.
- Une lecture qui consomme l'appui, avec une petite tolérance de temps (Q5).
- Des règles fixes pour la pause, la perte du focus, l'entrée coupée et les suites proches.
- L'éditeur (Q4), une démo, la documentation et un ADR.

### Hors périmètre

- L'inversion de gauche et droite selon le côté du personnage (Q3).
- La modification des actions et de leurs touches dans l'éditeur (Q4).
- Maintenir une direction pendant un temps donné, relâcher un bouton comme étape, ou exiger deux boutons ensemble dans une étape. Le format permet de les ajouter plus tard.
- Des actions qui annulent une suite, comme `input_cancel_actions` d'Unreal.
- Une suite dans la liste partagée ou dans les touches de l'interface.
- Des touches de clavier différentes par joueur.
- La lecture des appuis plus courts qu'une mise à jour.

## Capabilities

### New Capabilities

- `input-sequences` : la déclaration, la reconnaissance et la lecture des suites d'entrées d'un joueur, et leur édition.

### Modified Capabilities

Aucune. `input-rebinding`, encore dans le changement `add-runtime-input-rebinding`, garde ses règles.

## Impact

- **Runtime** : `CasaEngine/Framework/Input/` (`ButtonsMapping`, `PlayerInputMappings`, `PlayerInput`, `InputComponent`, et de nouveaux fichiers), `CasaEngineGame.cs`.
- **Éditeur** : `EditorAssetJsonSerializer.cs`, un document dans `CasaEngine.EditorServices/` et son panneau dans `CasaEngine.Editor/Controls/`, une route dans `GameEditor.cs`.
- **Démo** : `CasaEngine.Demos/Demos/`.
- **Compatibilité** : additive. Un fichier sans `sequences` se lit et se réécrit à l'identique.
- **Dépendance obligatoire** : `add-runtime-input-rebinding` (branche `xcasadio/input-rebinding`), absent d'`origin/main` au commit `658c11f71`. Il doit être fini, mais pas forcément dans `main` : le coordinateur donnera le commit de cette branche à fusionner dans `xcasadio/input-sequence-plan`. Aucun code avant cette fusion.
- Aucune nouvelle bibliothèque.

## Documentation Impact

- **Engine** : nouveau `docs/engine/input-sequences.md` ; liens et limites dans `player-input.md` et `input.md`.
- **Editor** : nouveau `docs/editor/buttons-mapping-editor.md` ; retirer `.buttonsMapping` des formats sans document dans `asset-documents.md` et `content-browser.md`.
- **Architecture** : `docs/architecture/input.md` (ordre de mise à jour, mémoire, format).
- **Tutorials** : aucun. Le guide et la démo suffisent pour une fonction de quelques lignes de données.
- **ADR** : un, sans numéro fixé. Prendre le premier numéro libre au moment d'écrire.
- **Screenshots** : une image du document de l'éditeur.
- **Examples** : la démo, et un exemple de fichier dans le guide.
- **Documentation validation** : relecture par `doc-verifier`, `bash Tools/check-docs.sh --strict`, ligne S04 de `docs/documentation-coverage.md`.
