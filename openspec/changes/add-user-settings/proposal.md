# Proposal

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

## Questions pour l'auteur

**Accord de l'auteur, 2026-12-23** : plan approuvé, avec l'option recommandée pour chaque question (Q1 : A, Q2 : A, Q3 : A).

**Q1. Quels types de réglage pour commencer ?**
- A (recommandée) : un choix dans une liste, et oui / non. Ces deux types suffisent aux besoins connus. Le format permet d'en ajouter.
- B : aussi un nombre avec bornes, par exemple pour les volumes. Il faut alors aussi un curseur dans les écrans en données.

**Q2. Les réglages d'affichage rejoignent-ils ce système ?**
Le moteur sait déjà écrire la taille de fenêtre, le plein écran et la synchronisation verticale dans un fichier choisi par le jeu.
- A (recommandée) : non, pas dans ce changement. Les deux restent séparés, et la documentation dit quand prendre l'un ou l'autre.
- B : oui, comme des réglages déclarés. Le changement devient plus gros et touche une API existante.

**Q3. Que se passe-t-il dans l'éditeur ?**
- A (recommandée) : l'éditeur ne lit pas le fichier du joueur et n'applique rien à son propre son. Le jeu lancé dans l'éditeur part des valeurs par défaut. Le premier écran et la mise en correspondance des touches de l'interface ne s'ouvrent déjà pas dans l'éditeur.
- B : le jeu lancé dans l'éditeur lit et écrit le même fichier que le jeu.

## Why

Un jeu a besoin de réglages que le joueur retrouve au lancement suivant. Le moteur a des sauvegardes de partie, mais rien pour déclarer un réglage, connaître ses valeurs permises, prévenir quand il change et le garder à part des parties. Un projet sans DLL ne peut donc avoir aucun réglage.

Origine du besoin : changement `add-options-menu-and-saves` du dépôt dbz-legends-decomp.

## What Changes

**Faits vérifiés**
- `SaveGameService` écrit des emplacements dans `LocalApplicationData/<ProjectName>/SaveGames`, avec écriture par remplacement et résultats typés (`CasaEngine/Framework/SaveGames/SaveGameService.cs`, `SaveGameFileStorage.cs`, ADR-0044). Il demande un objet C# (`ISaveGameData`).
- Le nom du dossier et l'extension sont fixes dans `SaveGameFileStorage`.
- `DisplaySettingsPersistence` écrit les réglages d'affichage dans un fichier donné par l'appelant. Il n'est appelé que par `CasaEngineGame.LoadDisplaySettings` et `SaveDisplaySettings` (`CasaEngineGame.cs:325`, `:383`), qu'aucun code du dépôt n'appelle. Son écriture n'est pas atomique.
- `docs/engine/audio-system-design-notes.md` décrit les réglages du joueur comme prévus et non faits.
- ADR-0388 décrit des données typées, en lecture seule à l'exécution : ce n'est pas un réglage du joueur.
- Un asset nommé par le projet existe déjà pour l'interface et le mixeur (`UIInputMapping`, `AudioMixerAsset`, `ProjectSettings.cs`).
- Aucun changement OpenSpec ouvert ne couvre ce besoin.

**Périmètre**
- Un asset `.userSettings` déclare les réglages : nom, type, valeurs permises, défaut.
- Une clé de projet `UserSettings` nomme cet asset. Absente : rien ne change.
- Un service donne la valeur active, la change, prévient du changement, remet le défaut, enregistre et recharge.
- Un réglage peut piloter une propriété du moteur, choisie dans une liste fermée. La première est le mode de sortie audio.

**Hors périmètre**
- L'écran qui montre les réglages : `add-ui-screen-settings-binding`.
- Les touches du joueur : `add-runtime-input-rebinding`, qui ajoute son type de réglage.
- Plusieurs profils de joueur, le stockage en ligne, l'écriture en arrière-plan.
- Un panneau d'éditeur : l'asset s'écrit à la main, comme un `.buttonsMapping` aujourd'hui.

## Capabilities

### New Capabilities

- `user-settings` : la déclaration, la valeur active, l'enregistrement et le chargement des réglages du joueur.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : nouveau dossier `CasaEngine/Framework/UserSettings/` ; `GameSettings.cs` ; `ProjectSettings.cs` et `ProjectSettingsHelper.cs` (clé `UserSettings`) ; `AssetLoaderRegistry.cs` ; `CasaEngineGame.cs` (lecture au démarrage) ; `SaveGameFileStorage.cs` (dossier et extension en paramètre).
- **Éditeur** : `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` (écriture de l'asset), et la garde de la clé de projet à l'enregistrement.
- **Sample** : `Projects/PixelUiSample`.
- **Documentation** : `docs/engine/user-settings.md` et son index ; `docs/engine/save-games.md` ; `docs/engine/audio-system-design-notes.md` ; un ADR.
- **Compatibilité** : additive. Un projet sans la clé se charge et se réécrit à l'identique.
- **Dépendance** : `add-audio-mono-output`, pour la seule tâche 3.1.
