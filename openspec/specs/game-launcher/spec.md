# game-launcher Specification

## Purpose

Décrire comment un jeu démarre depuis son exécutable, chez un joueur comme chez un développeur, et où il écrit son journal.

## Requirements

### Requirement: Projet à côté de l'exécutable

Quand le fichier `Game/project.json` existe à côté de l'exécutable, le launcher SHALL ouvrir ce projet et SHALL transmettre tous les arguments au jeu, tels quels et dans l'ordre. Le dossier courant MUST ne pas compter.

#### Scenario: Double-clic

- **WHEN** le joueur ouvre l'exécutable sans argument, depuis un autre dossier courant
- **THEN** le jeu du dossier `Game` démarre

#### Scenario: Arguments d'un jeu publié

- **WHEN** l'exécutable publié est lancé avec `other.json --level 3`
- **THEN** le jeu du dossier `Game` démarre et reçoit `other.json`, `--level` et `3`

### Requirement: Projet donné en argument

Sans fichier `Game/project.json`, le premier argument SHALL être le fichier de projet et les suivants SHALL aller au jeu. Sans argument, le launcher SHALL expliquer l'usage dans son journal et SHALL finir avec le code 1.

Source : `CasaEngine.Launcher/Program.cs`, ADR-0330.

#### Scenario: Lancement par un développeur

- **WHEN** le launcher est lancé avec `Projects/VideoSample/VideoSample.json --test`
- **THEN** ce projet démarre et reçoit `--test`

### Requirement: Journal dans le dossier de l'utilisateur

Le journal SHALL être `LocalApplicationData/<nom du projet>/Logs/log.txt`. Un projet sans nom utilisable SHALL avoir un journal commun sous `CasaEngine`. La variable `CASAENGINE_LOG_FILE`, si elle est définie, SHALL donner le fichier à la place.

#### Scenario: Jeu installé dans un dossier protégé

- **WHEN** le jeu démarre depuis un dossier où l'utilisateur ne peut pas écrire
- **THEN** il démarre, et son journal est dans le dossier de l'utilisateur

#### Scenario: Essai automatique

- **WHEN** `CASAENGINE_LOG_FILE` désigne un fichier
- **THEN** le journal est écrit dans ce fichier

### Requirement: Le journal n'arrête jamais le jeu

Un journal impossible à créer ou à écrire MUST ne pas arrêter le jeu. Le journal SHALL alors cesser, avec un seul message dans la sortie de débogage. Des lignes écrites en même temps MUST rester entières.

#### Scenario: Fichier déjà pris

- **WHEN** une seconde copie du jeu démarre pendant que la première tient le journal
- **THEN** la seconde copie démarre sans journal

#### Scenario: Disque plein

- **WHEN** une écriture du journal échoue pendant la partie
- **THEN** la partie continue

### Requirement: Journal précédent et taille

Au démarrage, le launcher SHALL renommer le journal précédent du dossier de l'utilisateur en `log.previous.txt`, un seul fichier. Un journal SHALL s'arrêter à une taille fixe, avec une dernière ligne qui le dit.

#### Scenario: Jeu relancé après un plantage

- **WHEN** le joueur relance le jeu
- **THEN** le journal du lancement précédent est dans `log.previous.txt`

### Requirement: Échec dit au joueur

Quand le jeu ne démarre pas, s'arrête sur une erreur du fil principal ou qu'aucun projet n'est trouvé, le launcher SHALL écrire le journal puis SHALL afficher un message qui donne le chemin du journal, sans changer le code de sortie. Un lancement que personne ne regarde (`CASAENGINE_NO_ERROR_DIALOG=1`, `CASAENGINE_LOG_FILE` ou `CASAENGINE_DEBUG_REMOTE=1`) MUST ne pas être retenu par un message.

#### Scenario: Premier monde absent

- **WHEN** le joueur ouvre un jeu dont le premier monde manque
- **THEN** un message dit que le jeu s'est arrêté et nomme le journal

#### Scenario: Lancement par un outil

- **WHEN** `CASAENGINE_NO_ERROR_DIALOG` vaut 1 et le jeu échoue
- **THEN** le processus se termine seul

### Requirement: Niveau du journal

Un launcher construit sans les outils de débogage SHALL écrire les messages à partir du niveau « Info ». Un launcher construit avec eux SHALL garder tous les messages.

#### Scenario: Jeu publié

- **WHEN** un jeu sans outils de débogage charge un monde
- **THEN** son journal ne contient aucune ligne `[Trace]` ni `[Debug]`

### Requirement: Nom et icône du jeu

La publication du launcher SHALL accepter un nom d'exécutable et une icône. Sans eux, ceux du moteur SHALL rester. Le nom MUST ne changer celui d'aucune autre bibliothèque.

#### Scenario: Nom avec une espace

- **WHEN** le launcher est publié avec le nom « Mon Jeu »
- **THEN** la publication contient `Mon Jeu.exe`, `CasaEngine.dll` garde son nom, et le jeu démarre

### Requirement: Chemin absolu signalé

Un écran dont le fichier XAML est donné par un chemin absolu SHALL être chargé avec un avertissement qui nomme l'écran.

Source : `CasaEngine/Framework/UI/MGUI/UIScreenLoader.cs`, qui l'accepte aujourd'hui en silence.

#### Scenario: Écran lié à une machine

- **WHEN** un écran désigne `C:\dossier\menu.xaml`
- **THEN** il est chargé si ce fichier existe, et le journal contient un avertissement
