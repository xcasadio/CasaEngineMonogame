# Proposal

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

## Questions pour l'auteur

**Accord de l'auteur, 2026-12-23** : plan approuvé, avec l'option recommandée pour chaque question (Q1 : A, Q2 : A).

**Q1. Comment deux joueurs ont-ils chacun leurs touches ?**
Aujourd'hui, toutes les actions vont dans une seule liste, cherchée par nom, et chaque action nomme sa manette. Deux joueurs ne peuvent donc pas avoir la même action « Attack ».
- A (recommandée) : le projet nomme une seule mise en correspondance de jeu, et le moteur en fait une copie par joueur, sur sa manette. Unreal et Unity donnent aussi à chaque joueur local ses propres touches.
- B : deux fichiers, avec des noms d'action différents par joueur (`P1.Attack`, `P2.Attack`). Moins de travail dans le moteur, mais chaque lecture doit composer le nom.

**Q2. Quelle façon de changer une touche ?**
- A (recommandée) : seulement l'échange de deux boutons de manette. Il ne crée ni doublon ni action sans bouton, et suffit au besoin connu.
- B : aussi « appuyer sur la nouvelle touche », pour la manette et le clavier. Il faut alors gérer les doublons, l'annulation et le nom des touches à l'écran. Je le proposerais dans un autre changement.

## Why

Un joueur doit pouvoir choisir les boutons de sa manette et retrouver ce choix. Le moteur lit les touches depuis un asset et n'a aucune couche pour le joueur.

Origine du besoin : changement `add-options-menu-and-saves` du dépôt dbz-legends-decomp.

## What Changes

**Faits vérifiés**
- Une action (`InputMapping`) a une manette, deux entrées et des entrées en plus, toutes lues depuis l'asset (`CasaEngine/Framework/Input/InputMapping.cs`). `KeyButton` peut changer à l'exécution, mais rien ne le fait ni ne le garde.
- `InputMappingManager` cherche une action par son nom dans une liste unique, partagée par tous les joueurs (`InputMappingManager.cs`, `PlayerInput.cs:175`, `InputComponent.cs:17`).
- Aucune clé de projet ne charge une mise en correspondance de jeu : c'est toujours du code qui appelle `AddInputMapping`, comme `CasaEngine.Demos/DemoInput.cs`. Seule celle de l'interface est chargée par le moteur (`CasaEngineGame.cs`, `LoadUIInputMapping`), dans sa propre copie.
- `InputConfigurations.ReplaceButton` est un autre système, plus ancien, avec des touches fixées dans le code. Il ne garde rien et ne lit pas les assets.
- `MGImage.SourceName` se change à l'exécution : une image peut donc suivre une action.
- Aucun changement OpenSpec ouvert ne couvre ce besoin.

**Périmètre**
- Une clé de projet `PlayerInputMapping` nomme la mise en correspondance de jeu. Le moteur en fait une copie par joueur.
- Un type de réglage `input_bindings` : les boutons qu'un joueur a choisis, gardés avec ses autres réglages.
- L'échange de deux boutons, et le retour aux défauts.
- Un champ d'écran `input_binding_rows`, pour faire l'écran sans code.

**Hors périmètre**
- Le clavier, la souris, les axes et la capture d'une touche (Q2).
- Les touches de l'interface : elles restent celles du projet, pour que le joueur ne puisse pas se bloquer.
- La suppression de `InputConfigurations`.

## Capabilities

### New Capabilities

- `input-rebinding` : les touches de jeu par joueur, leur échange, leur enregistrement et leur écran.

### Modified Capabilities

Aucune. Le type de réglage s'ajoute à la capacité `user-settings`, créée par `add-user-settings`, sans changer ses règles.

## Impact

- **Runtime** : `CasaEngine/Framework/Input/` (copie par joueur, `PlayerInput.cs`, `InputComponent.cs`), `CasaEngine/Framework/UserSettings/`, `ProjectSettings.cs` et `ProjectSettingsHelper.cs`, `CasaEngineGame.cs`, `UIScreenAsset.cs`, `DataDrivenScreen.cs`.
- **Éditeur** : `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`.
- **Sample** : `Projects/PixelUiSample`.
- **Documentation** : `docs/engine/player-input.md`, `docs/engine/user-settings.md`, `docs/engine/data-driven-screens.md`, un ADR.
- **Compatibilité** : additive. Sans la clé de projet, `PlayerInput.GetButtonState` lit la liste partagée comme avant.
- **Dépendances** : `add-user-settings`, et `add-ui-screen-settings-binding` pour l'écran (`reset_setting`).
