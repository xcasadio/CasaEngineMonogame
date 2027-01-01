# Proposal

## Why

Aucun outil n'assemble un jeu que l'on peut donner à quelqu'un. Il faut publier le launcher, puis copier le projet à la main, avec ses sources et ses fichiers d'édition. L'auteur a choisi, le 2026-12-31, un outil qui produit un simple dossier, avec .NET inclus, pour Windows 64 bits. Source : `docs/audits/assets-and-packaging-audit.md`, points P2 et P5.

## Faits vérifiés

- `Tools/publish-launcher.sh` publie le launcher sans les outils de débogage, le prouve, puis lance un sample (ADR-0485, ADR-0504). Il n'assemble pas de jeu.
- Mesure du 2026-12-31, launcher `win-x64` avec .NET inclus, sans outils ni `.pdb` : 387 fichiers, 207 Mo. Deux publications des mêmes sources, avec des dossiers intermédiaires différents, donnent des fichiers identiques à l'octet près. `CasaEngine.dll` ne contient plus le chemin du dossier de compilation.
- `CompiledEffectCacheFile` exige les sources `.fx` et `.fxh` à côté de l'effet compilé. `EffectLoader` sait aussi lire un `.mgfxc`, un effet compilé seul. Aucun jeu publié n'a encore été essayé avec un `.mgfxc` : la tâche 1.3 commence par ce test.
- `ShaderCompiler.Compile` (`CasaEngine.Shaders`) rend l'effet compilé sans écrire dans le projet.
- `EditorScriptBuildService.Build` compile toujours en `Debug`.
- `Projects/CasaEngine.RPGDemo/CasaEngine.RPGDemo.csproj` recopie sa DLL dans le dossier du projet après chaque compilation. Lancer seulement les cibles `Compile` et `CopyFilesToOutputDirectory` compile en Release, en 12 s ici, sans exécuter cette recopie.
- `EditorPluginBuildService.FindModules` liste déjà les modules d'un projet. La règle de livraison d'un plugin existe : sans `Binaries/Editor/` ni `Source/` (`docs/engine/project-plugins.md`).
- Aucun code du runtime ne lit de `.tmj`, de `.yarn` ni `ImportSources.json`.
- `ProjectSettingsJsonWriter` écrit une liste fixe de clés : une clé inconnue du fichier de projet serait perdue à l'enregistrement.
- WalkMeshSample, PerspectiveCameraSample, OrientedSpriteSample et GameInstanceSample ont une DLL de scripts, mais ne disent pas quel projet C# la produit.

## What Changes

- Nouvel outil en ligne de commande `casa-publish` : un fichier de projet en entrée, un dossier jouable en sortie.
- Ce dossier contient l'exécutable au nom du jeu, .NET, le moteur, le projet nettoyé dans `Game/`, et les licences. Rien d'autre à installer.
- Les scripts et les plugins sont compilés en Release. Les effets sont compilés et livrés sans leurs sources.
- Un fichier facultatif, `publish.json`, à côté du projet, donne le nom, l'icône, les fichiers à ajouter (`Include`) et les fichiers à exclure.
- L'outil contrôle le résultat, le lance quelques secondes et refuse une publication en erreur.
- Aucun fichier du projet n'est modifié, et deux publications du même projet sont identiques.
- Bouton `Publish Game…` dans l'éditeur, qui appelle le même code.
- Les quatre samples cités plus haut nomment leur projet C#.

## Hors périmètre

- Retirer automatiquement les assets sans utilisateur trouvé. Tout le catalogue est publié ; le changement `add-asset-dependency-report` les signale.
- Archive, installateur, signature de l'exécutable, mises à jour, mods, autre plateforme que Windows 64 bits.
- Réduire les 61 Mo de bibliothèques de bureau Windows que MGUI demande.

Les étapes suivantes de l'audit viendront plus tard, chacune dans son changement :

- **Étape 4** : les convertisseurs des jeux écrivent les musiques et les sons longs en Ogg, et gardent les sons courts en WAV.
- **Étape 5** : le modèle d'une entité reste en mémoire, les sons se libèrent avec leur monde, et une image n'est plus gardée en double.
- **Étape 6** : un seul point d'accès aux fichiers, puis des modèles, cartes et sprites convertis pour le jeu publié.
- **Étape 7** : l'usage d'une image dans `.texture`, des mipmaps préparés d'avance, et la compression BC des textures 3D seulement si l'asset la demande.
- **Étape 8** : le chargement des mondes en arrière-plan.
- **Étape 9** : une archive simple, si le nombre de fichiers devient un problème mesuré.

## Capabilities

### New Capabilities

- `game-publishing` : contenu d'un jeu publié, contrôles et garanties de la publication.

### Modified Capabilities

Aucune.

## Impact

- **Outillage** : `CasaEngine.EditorServices/Publishing/` (nouveau), `Tools/CasaEngine.Publish/` (nouvel exécutable, ajouté à `CasaEngine.Editor.MonoGame.sln`), `Tools/publish-launcher.sh`, `EditorScriptBuildService`.
- **Éditeur** : un bouton près de `Build Scripts` (`CasaEngine.Editor/GameEditor.cs:662`).
- **Runtime** : aucun changement. Aucune dépendance externe nouvelle.
- **Jeux existants** : aucun fichier à refaire. Un jeu ajoute, s'il le veut, un `publish.json`. Un jeu dont les scripts utilisent un type des outils de débogage ne se publie pas tant que cet usage n'est pas conditionnel ; l'outil montre l'erreur de compilation.
- **Convertisseurs des jeux** : rien à changer. Leurs fichiers intermédiaires, s'ils sont dans le dossier du projet, s'ajoutent à la liste `Exclude`.
- **Dépend de** `prepare-launcher-for-players` (dossier `Game`, nom, icône, journal choisi). La publication d'un jeu à des joueurs attend aussi `replace-microsoft-fonts`.

## Documentation Impact

- **Engine** : nouveau `publishing-a-game.md` dans `docs/engine/` ; liens depuis `project-plugins.md` et `project-effect-cache.md`.
- **Editor** : la commande `Publish Game…` dans le guide de l'éditeur qui décrit `Build Scripts`.
- **Architecture** : nouveau `game-publishing.md` dans `docs/architecture/`.
- **Tutorials** : aucun ; le guide contient un parcours court sur PixelUiSample.
- **ADR** : ADR-0602 (dossier publié, `publish.json`, conversion à la publication seulement).
- **Screenshots** : la fenêtre de publication de l'éditeur.
- **Examples** : `publish.json` de RPGDemo.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, nouvelle ligne « Game publishing » dans `docs/documentation-coverage.md`.
