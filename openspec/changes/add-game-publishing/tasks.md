# Tasks

Une tâche = un commit atomique et buildable, qui inclut la mise à jour de ce fichier. Icônes : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked.

**Builds** : `dotnet build CasaEngine.MonoGame.sln` (« jeu ») et `dotnet build CasaEngine.Editor.MonoGame.sln` (« éditeur »). **Tests** : ciblés, dans `CasaEngine.Tests/EditorServices/Publishing/`, selon `AGENTS.md` §6. Les sorties d'essai vont dans `E:\temp-ai\CasaEngineMonogame\`.

**Première tâche : 1.1**, après la fin de `prepare-launcher-for-players`. Vérifier d'abord que le numéro ADR-0602 est toujours libre.

## 1. Contenu de `Game/`

- [x] ✅ 1.1 Lire `publish.json` et calculer la liste des fichiers publiés et exclus, sans rien écrire. Tests rouges d'abord : chaque exclusion fixe, motifs, clé inconnue, icône absente, plugin, asset exclu, fichier hors catalogue listé.
  - Dépend de : `prepare-launcher-for-players` terminé.
  - Fichiers : `CasaEngine.EditorServices/Publishing/`, ADR-0602 et son index.
  - Validation : tests ciblés ; extensions exclues comparées à celles des loaders enregistrés ; build éditeur.
  - Commit : `feat(publishing): decide which files a published game holds`
- [x] ✅ 1.2 Écrire `Game/` dans un dossier de travail : copie, `project.json` nettoyé, catalogue trié. Tests rouges d'abord : identifiants et noms conservés, clés retirées, deux écritures identiques, projet intact.
  - Dépend de : 1.1.
  - Fichiers : `CasaEngine.EditorServices/Publishing/`.
  - Validation : tests ciblés ; le `Game/` de PixelUiSample s'ouvre avec le launcher.
  - Commit : `feat(publishing): write the project of a published game`
- [x] ✅ 1.3 Publier les effets compilés, sans sources. Test rouge d'abord : un test graphique charge `Ripple` depuis un projet copié qui ne contient que le `.mgfxc`. Si ce chargement échoue pour une raison du runtime, passer en ⚠️ et demander.
  - Dépend de : 1.2.
  - Fichiers : `CasaEngine.EditorServices/Publishing/`, tests `Assets` et `Publishing`, `docs/engine/project-effect-cache.md`.
  - Validation : test graphique ; projet dont le chemin contient un accent et une espace ; build éditeur.
  - Commit : `feat(publishing): ship compiled effects without their sources`
- [x] ✅ 1.4 Compiler les scripts et les modules runtime en Release, sans étape placée après la compilation. Tests rouges d'abord : projet C# qui recopie sa DLL, erreur de compilation, DLL sans projet C#, DLL absente, dépendance privée signalée. Nommer le projet C# des quatre samples cités dans la proposition.
  - Dépend de : 1.2. Peut avancer en même temps que 1.3.
  - Fichiers : `EditorScriptBuildService.cs`, `CasaEngine.EditorServices/Publishing/`, `WalkMeshSample.json`, `PerspectiveCameraSample.json`, `OrientedSpriteSample.json`, `GameInstanceSample.json`.
  - Validation : tests ciblés `Publishing`, `Scripting`, `Plugins` ; les quatre samples s'ouvrent dans l'éditeur ; RPGDemo et PluginSample compilés sans qu'aucun fichier du dépôt change.
  - Commit : `feat(publishing): build scripts and plugins in release`

## 2. Outil en ligne de commande

- [x] ✅ 2.1 Créer `casa-publish` : publication du launcher avec nom et icône, assemblage, licences, remplacement protégé du dossier de sortie. Tests rouges d'abord : sortie dans le projet, dossier étranger refusé, ancienne publication gardée après un échec.
  - Dépend de : 1.3 et 1.4.
  - Fichiers : `Tools/CasaEngine.Publish/`, `CasaEngine.Editor.MonoGame.sln`, `CasaEngine.EditorServices/Publishing/`, `Projects/RPGDemo/publish.json`.
  - Validation : builds jeu et éditeur ; RPGDemo publié puis ouvert par un double-clic.
  - Commit : `feat(publishing): add the casa-publish command`
- [x] ✅ 2.2 Ajouter les contrôles : outils de débogage absents, fichiers du catalogue présents, chemins absolus, projet intact, lancement du jeu publié. Partager la liste des types interdits avec `publish-launcher.sh`. Tests rouges d'abord : un échec par contrôle.
  - Dépend de : 2.1.
  - Fichiers : `CasaEngine.EditorServices/Publishing/`, `Tools/publish-launcher.sh`, `Tools/debug-tool-types.txt`.
  - Validation : tests ciblés ; `Tools/publish-launcher.sh` réussit ; une erreur de script volontaire fait échouer l'essai final.
  - Commit : `feat(publishing): check and start the published game`
- [x] ✅ 2.3 Publier deux fois chaque projet de `Projects/` qui a un premier monde, comparer les octets, et écrire le tableau des résultats dans le guide. SampleProject doit échouer, avec les 14 fichiers absents de son catalogue nommés : ne pas les masquer.
  - Dépend de : 2.2.
  - Fichiers : `publishing-a-game.md` dans `docs/engine/`, `game-publishing.md` dans `docs/architecture/`, leurs index, `docs/documentation-coverage.md`, corrections directement liées.
  - Validation : tableau rempli ; un jeu publié essayé avec la variable `DOTNET_ROOT` vide et `dotnet` absent du `PATH` ; `python -I Tools/check_docs.py --strict`.
  - Commit : `docs(publishing): explain how to publish a game`

## 3. Éditeur

- [x] ✅ 3.1 Ajouter `Publish Game…` près de `Build Scripts`, avec le refus des modifications non enregistrées. Tests rouges d'abord sur ce refus et sur l'exécution hors du fil de l'interface.
  - Dépend de : 2.2.
  - Fichiers : `CasaEngine.Editor/`, guide de l'éditeur, capture d'écran.
  - Validation : build éditeur ; publication de PixelUiSample depuis l'éditeur, identique octet pour octet à celle de la commande.
  - Commit : `feat(editor): publish the game from the editor`

## 4. Essai de l'auteur (5 minutes)

- [x] ✅ 4.1 Publier RPGDemo depuis l'éditeur, copier le dossier ailleurs et lancer le jeu.
  - Dépend de : 3.1 et `replace-microsoft-fonts`.
  - Attendu : le jeu démarre par un double-clic, avec son nom ; `git status` reste vide. Le reste de l'essai prévu est en 4.2.
  - Essai de l'agent le 2027-01-01, sur une copie, avec `--publish-game` à la place du clic : publication en 84 s, 228 Mo, copie ailleurs, écran titre pendant 60 s sans erreur au journal, sources identiques octet pour octet. Captures jugées et acceptées par l'auteur le 2027-01-01 (`essai-publication-*`). Le 2027-01-01, l'auteur a aussi accepté le refus de publier par-dessus un fichier publié puis modifié, et les messages affichés au joueur.
  - Commit : `docs(publishing): record the author's check`
- [ ] ⏳ 4.2 Reste non joué de l'essai : cliquer `File > Publish Game…` et choisir le dossier à la main, jouer une minute dans le jeu publié, et un essai sur un PC sans .NET (souhaitable).

## 5. Corrections après relecture (2027-01-01)

- [x] ✅ 5.1 Majeur 1 : seul un dossier vide, ou une publication du même jeu ne contenant que ce qu'elle a écrit, est remplacé. Suppression fichier par fichier selon la liste de `publication.json` ; tout le reste arrête la publication en le nommant ; les liens ne sont jamais suivis.
- [x] ✅ 5.2 Majeur 2 : seuls sont publiés les assets du catalogue, les types que le moteur lit et ce que `Include` de `publish.json` nomme ; les fichiers qui contiennent d'habitude un secret ne le sont jamais. Tout fichier écarté pour l'une de ces raisons est signalé, dans la commande et dans la boîte de fin de l'éditeur.
- [x] ✅ 5.3 Majeur 3 : un texte de licence par paquet et runtime livré (`Licences/ThirdParty/`), pris dans le paquet ou au dépôt officiel au commit du paquet ; la publication s'arrête s'il en manque un, et un test restaure le launcher pour le vérifier. Points juridiques laissés à l'auteur : Arial, Tahoma, planche d'icônes AngryMeteor, binaires Windows de .NET, OpenAL Soft (LGPL), bibliothèques Stb sans fichier de licence.
- [x] ✅ 5.4 Mineur 1 : `,` et `=` dans un chemin sont échappés ; un apostrophe dans le nom de la sortie passe (le travail se fait sous un nom voisin sans lui) ; ailleurs, la publication refuse dès le début et le dit.
- [x] ✅ 5.5 Mineur 2 : un asset du catalogue derrière une jonction ou un lien arrête la publication en le nommant ; un dossier lié que le catalogue n'utilise pas est signalé.
- [x] ✅ 5.6 Mineur 4 : un fichier du catalogue absent est signalé avant toute compilation.
- [x] ✅ 5.8 Mineur 3 : un fichier cassé (écran, catalogue, projet, manifeste de plugin) ou un exécutable qui ne démarre pas arrête la publication avec son nom ; la commande ne plante plus.
- [x] ✅ 5.9 Mineur 5 : une publication s'annule (Ctrl+C dans la commande ; `Publish Game…` de nouveau dans l'éditeur) ; les compilations et le jeu d'essai s'arrêtent avec leurs enfants, aussi quand l'outil est tué (job Windows).
- [x] ✅ 5.17 n7 : sortie vide ou version de marqueur démesurée donnent un message ; le `.deps.json` d'un module n'est plus signalé comme inconnu.
- [x] ✅ 5.16 n5 : une seconde publication vers la même sortie est refusée tant que la première tourne.
- [x] ✅ 5.15 n3 : les copies publiées ne gardent pas l'attribut « lecture seule » de leurs sources.
- [x] ✅ 5.14 n2 : un motif d'`Include` qui ne publie rien, ou un fichier qu'il nomme et qui est écarté malgré tout, donne un avertissement.
- [x] ✅ 5.13 n1 : le marqueur garde l'empreinte de chaque fichier ; un fichier publié puis modifié arrête la publication en le nommant (choix pris en l'absence de l'auteur).
- [x] ✅ 5.12 n4 : l'essai du jeu se fait sur une copie ; ce qu'il réécrit ne part pas dans la publication.
- [x] ✅ 5.11 N1 (contre-relecture) : seuls les processus d'une publication sont dans le job Windows, et ils ne démarrent ni ne réutilisent aucun serveur de compilation. Les compilations ordinaires de l'éditeur reprennent leur comportement d'avant.
- [x] ✅ 5.10 Mineur 6 : une sortie dans le dossier du projet ou d'un de ses projets C#, même atteinte par une jonction, est refusée dès le début.
- [x] ✅ 5.7 Mineur 7 : une publication précédente n'est jamais perdue. Elle passe dans `<sortie>.previous`, hors du dossier de travail, et n'est supprimée qu'une fois la nouvelle en place ; si rien ne peut être remis, le message la nomme. La publication refuse de commencer si `<sortie>.previous` existe.
