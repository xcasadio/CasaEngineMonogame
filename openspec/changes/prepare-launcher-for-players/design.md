# Design

## Context

Voir `proposal.md`. Le launcher crée son journal avant toute autre chose, donc avant de connaître le nom du projet. Le nom est lu bien plus tard, dans `CasaEngineGame.Initialize`, par `ProjectSettingsHelper.Load`.

## Goals / Non-Goals

**Goals:** un double-clic suffit ; aucun dossier du jeu n'est écrit ; le développeur garde sa façon de lancer un projet.

**Non-Goals:** un second launcher réservé aux joueurs ; un fichier de réglages du launcher.

## Decisions

### 1. Un emplacement fixe : `Game/project.json` (ADR-0601)

La présence du fichier décide de tout. Un jeu publié ne prend donc jamais un argument du joueur pour un projet.

- Écarté : chercher un `.json` quelconque à côté de l'exécutable. Le dossier en contient plusieurs (`*.deps.json`, `*.runtimeconfig.json`), et le résultat dépendrait de leur nombre.
- Écarté : écrire le projet dans l'exécutable à la compilation. Il faudrait alors recompiler pour essayer un autre projet.

La recherche part d'`AppContext.BaseDirectory`, jamais du dossier courant. La décision est une fonction pure (`LauncherCommandLine.Resolve`) : dossier de base, arguments et existence du fichier en entrée ; projet et arguments du jeu en sortie. Elle se teste sans fenêtre.

### 2. Journal à côté des sauvegardes (ADR-0601)

Dossier : `LocalApplicationData/<ProjectName>/Logs/`. Un joueur trouve tout au même endroit. Choix confirmé par l'auteur le 2026-12-31 : le journal du jeu va dans `AppData/Local/<nom du jeu>/Logs`, à côté des sauvegardes.

`ProjectSettingsHelper` reçoit une lecture du seul `ProjectName`, sans toucher aux réglages globaux. Le launcher l'appelle avant de créer le journal. Si le fichier est absent ou invalide, le journal va sous `CasaEngine` ; l'erreur elle-même est signalée ensuite par le chargement normal. Le nom suit la même règle de dossier que `SaveGameFileStorage`, extraite pour servir aux deux.

`CASAENGINE_LOG_FILE` remplace le chemin. Le nom suit celui des variables existantes (`CASAENGINE_DEBUG_TOOLS`, `CASAENGINE_DEBUG_REMOTE`).

### 3. `FileLogger` protégé

- La création attrape `IOException` et `UnauthorizedAccessException`, puis laisse le journal inactif, avec un message dans la sortie de débogage. Le même traitement ferme le journal si une écriture échoue.
- Un verrou entoure chaque ligne, ce qui termine le défaut S01-D20.
- Le constructeur public reste. `RuntimeWriteRuleTests` compare le code compilé à une liste : la ligne `The log` y est complétée pour la création du dossier.

### 4. Nom et icône par propriétés MSBuild

Le `.csproj` du launcher lit `CasaEngineGameName` et `CasaEngineGameIcon`, et n'en tire `AssemblyName` et `ApplicationIcon` que chez lui. Passer `AssemblyName` en ligne de commande renommerait toutes les bibliothèques. L'outil de publication, au changement suivant, fournira ces deux valeurs.

Constaté à l'essai : l'icône de l'exécutable ne suffit pas, la fenêtre et la barre des tâches gardaient le logo MonoGame. MonoGame donne à sa fenêtre la ressource `Icon.bmp` de l'assembly de l'exécutable, sinon son logo. Le `.ico` du jeu est embarqué sous ce nom : SDL le refuse (`SDL_LoadBMP_RW`, « File is not a Windows BMP file », mesuré à la relecture), MonoGame ne pose alors aucune icône et la fenêtre garde celle de l'exécutable. Cela tient à un échec silencieux : à revérifier après une mise à jour de MonoGame ou de SDL.

### 5. Niveau du journal

`CASAENGINE_DEBUG_TOOLS` existe déjà à la compilation du launcher. Elle choisit `Trace` ou `Info`.

## Risks / Trade-offs

- **Un outil lit encore `log.txt` dans le dossier courant** → `Tools/publish-launcher.sh` est adapté dans la même tâche ; la variable permet aux autres de garder un chemin fixe ; l'ADR le signale.
- **Un développeur ne trouve plus son journal** → le chemin est écrit dans la sortie de débogage au démarrage et dans le guide.
- **Deux jeux de même `ProjectName`** partagent sauvegardes et journal → situation déjà vraie pour les sauvegardes, inchangée.
