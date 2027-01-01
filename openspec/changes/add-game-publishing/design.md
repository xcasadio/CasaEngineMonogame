# Design

## Context

Voir `proposal.md`. Contraintes : le runtime n'écrit aucun asset (ADR-0527), les fichiers d'édition ne changent pas, et la conversion n'existe que dans la copie publiée. L'outil a besoin du SDK .NET et des sources du moteur, comme la compilation actuelle du launcher.

Dossier produit :

```text
Mon Jeu/
  Mon Jeu.exe          exécutable, au nom et à l'icône du jeu
  *.dll, *.json        .NET, moteur, MonoGame
  Content/             contenu du moteur : effets intégrés, polices et leurs licences
  Licences/            licences du moteur, des polices et de chaque dépendance livrée (`Licences/ThirdParty/<id>.txt`)
  Game/
    project.json       fichier de projet nettoyé
    AssetInfos.json    catalogue de la copie
    ...                assets, écrans, vidéos, sons : mêmes chemins que dans le projet
    MonJeu.Scripts.dll scripts, en Release
    Plugins/<id>/      manifeste et Binaries/Runtime seulement
```

## Goals / Non-Goals

**Goals:** une commande, un dossier, des contrôles qui échouent clairement ; un seul code pour la ligne de commande et pour l'éditeur.

**Non-Goals:** un cache de publication ; une publication partielle ; un format de paquet.

## Decisions

### 1. Où vit le code

La logique est dans `CasaEngine.EditorServices/Publishing/`. `CasaEngine.EditorServices` ne référence pas `CasaEngine.Shaders` : le compilateur d'effets est donc reçu sous forme de délégué, comme `PluginModuleBuilder` pour les plugins. `Tools/CasaEngine.Publish` et l'éditeur fournissent le vrai compilateur ; les tests, un faux.

Écarté : tout écrire dans un script Bash. L'éditeur ne pourrait pas s'en servir, et les règles de contenu ne seraient pas testées.

Commande : `casa-publish <projet.json> <sortie> [--no-run] [--run-seconds N] [--engine <dossier>]`. La racine du moteur est cherchée en remontant depuis l'outil. Code de sortie : 0 réussite, 1 refus ou échec, 2 mauvais usage.

### 2. Publier ce que le moteur lit et ce que l'auteur nomme

Changé après la relecture du 2027-01-01 : « tout sauf ce que l'on sait inutile » publiait des fichiers privés (`.env`, clés, certificats, archives, fichiers de travail). Un fichier est publié s'il est au catalogue, s'il est nommé par `Include` dans `publish.json`, ou s'il a un type que le moteur lit (liste dans `PublishExclusions`). Tout autre fichier est écarté et nommé dans un avertissement, dans la commande et dans l'éditeur. Ce qui contient d'habitude une clé ou un mot de passe n'est jamais publié, même catalogué, et est signalé. Aucun asset du catalogue n'est perdu, et un fichier lu par un script par son chemin se déclare dans `Include`.

Exclusions fixes, écrites à un seul endroit et testées une par une :

- dossiers : ceux dont le nom commence par un point (`.cache`, `.casaeditor`), `bin`, `obj`, et dans un plugin `Source` et `Binaries/Editor` ;
- sources : `.fx`, `.fxh`, `.cs`, `.csproj`, `.props`, `.targets`, `.sln`, `.tmj`, `.tsx`, `.yarn` ;
- outillage : `ImportSources.json`, `publish.json`, fichiers `*.editor.json`, `.pdb`, `.md`, `.ps1`, `.sh`, `.py`, restes d'une écriture sûre (`SafeFileWrite.IsLeftover`).

La tâche 1.1 vérifie chaque extension contre les loaders enregistrés. Une extension que le runtime lit sort de la liste.

Les fichiers publiés sans entrée au catalogue restent listés dans le rapport, et `Exclude` permet d'en écarter.

### 3. `publish.json` plutôt que des clés du projet (ADR-0602)

```json
{ "Name": "Mon Jeu", "Icon": "Publish/game.ico", "Include": ["Data/*.json"], "Exclude": ["Skins/**", "Models/sources/**"] }
```

Choix confirmé par l'auteur le 2026-12-31 : les réglages de publication vont dans `publish.json`, à part. Le runtime n'a pas besoin de ces valeurs, et il ne doit rien charger qui serve seulement à l'édition. Un fichier à part évite aussi que `ProjectSettingsJsonWriter` les perde. Toutes les clés sont facultatives. Les motifs utilisent `/`, sans tenir compte des majuscules.

### 4. Fichier de projet et catalogue de la copie

- `project.json` reprend le document JSON d'origine. `GameplayDllName` devient le seul nom du fichier ; `GameplayCsprojName`, `ExternalToolsDirectory` et `ProjectFileOpened` sont retirés. Les plugins gardent leur chemin.
- Le catalogue garde les mêmes identifiants et les mêmes noms. Il est trié par identifiant. Les entrées exclues disparaissent.
- Un effet `.fx` devient un `.mgfxc` au même endroit, et seuls `file_name` et, si le chargement l'exige, `asset_type` changent. Le format du runtime ne change donc pas. Essai du 2027-01-01 : un `.mgfxc` seul se charge avec `asset_type` `fx` comme `mgfxc` (`CompiledEffectAloneGpuTests`) ; seul `file_name` change.

### 5. Compiler sans toucher au projet

- Launcher : `dotnet publish -c Release -r win-x64 --self-contained true`, sans outils de débogage, sans `.pdb`, avec `ContinuousIntegrationBuild` et `PathMap`. Ce sont les options mesurées. Pas de `PublishTrimmed`, pas de fichier unique, pas de changement de `TieredCompilation` ni de `PublishReadyToRun`.
- Scripts et modules runtime : cibles `Compile` et `CopyFilesToOutputDirectory` seulement, avec les mêmes propriétés. Les étapes placées après la compilation ne s'exécutent pas. Les fichiers intermédiaires vont dans le dossier de travail (`--artifacts-path`), et le chemin du moteur est passé en propriété au lieu d'écrire `CasaEngine.EnginePath.props`.
- `EditorScriptBuildService` reçoit une surcharge avec ces options. `Build Scripts` garde son comportement.
- Seule la DLL du jeu est copiée, comme aujourd'hui dans `EditorPluginBuildService`. Une autre DLL dont les scripts dépendent, et que le moteur ne fournit pas, est signalée.
- Un relevé (chemin, taille, SHA-256) du projet et des dossiers de ses projets C#, avant et après, prouve que rien n'a changé.

### 6. Remplacer une publication

Le travail se fait dans `<sortie>.work`, sur le même disque. Après les contrôles, le dossier prend son nom définitif. Un fichier `publication.json` contient le nom du jeu, la version du format et les fichiers et dossiers écrits (chemins relatifs), avec l'empreinte de chaque fichier. Une sortie n'est remplacée que si elle est vide, ou si ce marqueur nomme le même jeu et que tout ce qu'elle contient est dans la liste et inchangé ; un lien arrête la publication. L'ancien dossier passe dans `<sortie>.previous` et seules ses entrées listées sont supprimées, une à une. Il ne contient ni date ni chemin de la machine.

### 7. Contrôles, et rôle de `publish-launcher.sh`

Le script reste la preuve propre au moteur : il a un témoin positif. La liste des types interdits passe dans un fichier, `Tools/debug-tool-types.txt`, que le script et l'outil lisent tous les deux.

L'essai final lance l'exécutable sans argument, 10 secondes par défaut, avec `CASAENGINE_LOG_FILE` dans le dossier de travail. L'outil arrête seulement le processus qu'il a lancé, par son identifiant. Le jeu lancé est le vrai : s'il écrit une sauvegarde au démarrage, il l'écrit aussi pendant l'essai. `--no-run` l'évite.

### 8. Bouton de l'éditeur

`Publish Game…` demande un dossier, vérifie que tout est enregistré, puis lance le même service hors du fil de l'interface. Les étapes et les erreurs vont dans la console. À la fin, un bouton ouvre le dossier.

## Risks / Trade-offs

- **Un `.mgfxc` se charge autrement que prévu** → la tâche 1.3 commence par ce test, avant le reste de la conversion. S'il échoue, s'arrêter et demander.
- **Une exclusion fixe retire un fichier que le jeu lit par son chemin** → le rapport liste aussi les fichiers exclus ; l'essai final montre l'erreur si elle a lieu au démarrage seulement.
- **L'essai final ne voit que le début du jeu** → le dire dans le guide ; l'auteur du jeu joue une partie.
- **Le projet C# d'un jeu s'appuie sur une étape placée après la compilation** → sa DLL compile, mais un fichier produit par cette étape manque ; le guide le dit.
- **Windows peut avertir le joueur, car l'exécutable n'est pas signé** → hors périmètre, cité dans le guide.
- **207 Mo avant le contenu du jeu** → accepté ici ; la réduction demande un travail dans MGUI.
