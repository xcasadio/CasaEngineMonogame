# Proposal

## Why

Mettre au point un jeu CasaEngine demande de le figer, d'avancer image par image et de regarder autour. Rien ne le permet aujourd'hui dans un jeu lancé seul, et la pause du Play laisse tourner les scripts. Ce lot pose la base commune des outils de débogage, utilisable par un humain comme par un agent. Les lots suivants s'y brancheront.

Source : étude [debug-tools-study.md](../../../docs/audits/debug-tools-study.md), approuvée par l'auteur le 2026-12-25 avec les conseils Q1 à Q10. Ce lot couvre T01 à T06 et l'affichage de débogage de la physique.

### Faits vérifiés dans le code

- **La pause du Play n'arrête pas les scripts.** Elle met `TimeScale` à 0 et coupe les voix (`CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs:267-298`). `World.Update` est toujours appelé (`CasaEngine/Framework/Application/GameManager.cs:416`), donc les scripts et les coroutines aussi.
- **Le jeu écrit lui-même `TimeScale`** pour ses menus. L'éditeur compte ces écritures pour ne pas les écraser (`GameManager.cs:106-122`).
- **Le temps avance à deux endroits** : le monde par `GameManager.UpdateWorld`, la physique par son composant, qui relit `TimeScale` (`CasaEngine/Framework/Application/Components/Physics/PhysicsSystemComponent.cs:56-101`).
- **Une image ne vaut pas toujours un pas de physique** : un accumulateur en décide (`CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs:750-766`). Le nombre de pas par image est plafonné à 1 par défaut (`CasaEngine/Engine/Physics/PhysicsEngineSettings.cs:10`).
- **Une voix lancée pendant la pause s'entend** : `PauseAllExceptBus` ne traite que les voix déjà en cours (`CasaEngine/Framework/Audio/AudioService.cs:1652-1671`).
- **Le dessin de débogage de la physique est allumé par défaut**, même dans un jeu lancé seul (`CasaEngine/Framework/Application/Components/Physics/PhysicsDebugViewRendererComponent.cs:14`).
- **Le serveur MCP crée un outil par commande de l'éditeur** (`Tools/CasaEngine.Editor.Mcp/EditorToolCatalog.cs`) : quatre commandes générales suffisent, sans le modifier.

### Hypothèses, chacune vérifiée par une tâche

- Une voix logicielle lancée puis suspendue avant le bloc audio suivant ne produit aucun son (tâche 2.3).
- `dotnet publish` avec `--artifacts-path` laisse intacts les dossiers `bin` et `obj` du dépôt (tâche 6.1).

## What Changes

- **Registre d'outils** par jeu : chaque outil y est décrit une fois (identifiant, titre, aide, type, bornes, valeur). Un jeu ajoute les siens ; ils partent avec la session.
- **Menu en jeu** avec recherche, ouvert par `F10`, construit depuis le registre. Dans l'éditeur, le même contenu est un panneau.
- **Quatre commandes distantes** : `debug.list`, `debug.get`, `debug.set`, `debug.run`, par CLI et MCP, permises pendant le Play.
- **Vraie pause** : monde, scripts, physique, interface du jeu et son sont figés. Seuls les outils restent actifs.
- **Avance d'une image** : un pas de durée fixe, avec un seul pas de physique.
- **Ralenti**, de 0,05 à 1, multiplié par le `TimeScale` du jeu sans l'écrire.
- **Caméra libre**, au rendu seulement.
- **BREAKING** (comportement) : le bouton Pause du Play utilise la vraie pause. Les scripts ne tournent plus pendant la pause.
- **BREAKING** (comportement) : `PhysicsDebugViewRendererComponent.DisplayPhysics` vaut `false` par défaut. L'éditeur l'allume lui-même hors du Play.
- **Supprimés**, sans `[Obsolete]` : `GameManager.TimeScaleWrites` et `EditorGameSessionService.CountTimeScaleWrites`, internes, sans autre appelant que la pause du Play.
- **Jeu publié** : une propriété MSBuild retire les outils de la DLL du moteur, et un script le prouve.
- **Démo** `DebugToolsDemo`, documentation et trois ADR.

**Hors périmètre :**

- **Accélérer** le jeu : avec un seul pas de physique par image, la physique prendrait du retard sur le monde ;
- l'accès distant à un jeu lancé seul, la pause sur erreur, le constat en une commande et la comparaison d'images : lot 2 ;
- les mesures (lot 3), les vues 3D et interrupteurs de rendu (lot 4), les images intermédiaires (lot 5), la liste des dessins (lot 5 bis) ;
- les autres dessins de débogage et l'inspection des entités : lot 6 ;
- la console texte ; l'enregistrement des réglages d'outils d'une partie à l'autre ;
- le tri des objets visibles vu par la caméra du jeu (T24).

## Capabilities

### New Capabilities

- `debug-tools` : registre, menu, panneau, commandes distantes, portée de session, retrait du jeu publié, affichage de débogage de la physique.
- `simulation-pause` : pause, avance d'une image et ralenti d'un jeu, bouton Pause du Play compris.
- `debug-camera` : caméra libre au rendu, et partage du clavier et de la souris avec le jeu.

### Modified Capabilities

Aucune. `play-in-editor` n'est pas encore dans `openspec/specs/` : elle vient de `add-game-lifecycle-and-full-play`, non archivé, qui ne dit rien de la pause. La règle du bouton Pause est donc dans `simulation-pause`.

## Impact

- **Runtime** (`CasaEngine`) : nouveau dossier `Framework/DebugTools/` ; `CasaEngineGame`, `GameManager`, `PhysicsSystemComponent`, `PhysicsDebugViewRendererComponent`, `InputComponent`, `ViewRenderHost`, `AudioService`, `AudioSystemComponent`, `RenderView`, `RenderPipeline`.
- **Éditeur** (`CasaEngine.Editor`, `CasaEngine.EditorServices`) : contrôleur de Play, barre du Play, panneau, commandes `debug.*`.
- **Construction** : `Directory.Build.props`, `CasaEngine.csproj`, projets du launcher et de l'éditeur, un script dans `Tools/`.
- **Aucun** changement de format d'asset, de projet ou de monde. Aucune dépendance ajoutée.
- **Jeux consommateurs** : l'API publique ne perd aucun membre. Un menu de pause fondé sur `TimeScale` ou sur `PauseAllExceptBus` garde son sens. Trois effets possibles :
  - un jeu qui comptait sur les volumes physiques visibles par défaut doit les allumer ;
  - du code placé dans une surcharge de `CasaEngineGame.Update` tourne encore pendant la pause, sauf s'il lit l'horloge ;
  - `F10` est prise quand les outils sont activés.

## Documentation Impact

- **Engine** : nouveau `debug-tools.md` dans `docs/engine/` ; `application-and-game-loop.md`, `cameras-and-views.md`, `input.md`, `audio.md`, `physics-and-collision.md`, `collision-2d-3d-architecture.md`, `demos-and-samples.md`.
- **Editor** : `play-in-editor.md` (pause, avance, limite D6 levée), `editor-remote-control.md` (quatre commandes).
- **Architecture** : nouveau `debug-tools.md` dans `docs/architecture/` ; `application-and-game-loop.md`, `play-in-editor-guide.md`, `remote-control-and-automation.md`, `physics-and-collision.md`, `input.md`, `audio.md`.
- **Tutorials** : aucun. Le guide et la démo suffisent pour cette base.
- **ADR** : trois, listés dans `design.md`.
- **Screenshots** : menu en jeu et panneau de l'éditeur, dans `docs/images/engine/` et `docs/images/editor/`.
- **Examples** : `DebugToolsDemo` ; l'extrait « ajouter un outil » du guide vient de la démo.
- **Documentation validation** : `bash Tools/check-docs.sh --strict`, relecture par `doc-verifier`, nouvelle ligne et lignes S01, S03, S04, S05, S30 de `docs/documentation-coverage.md`.

## Réponses de l'auteur

Plan approuvé par l'auteur le 2026-12-25, avec les conseils de tous les points ouverts. Aucun `[Obsolete]` : ce qui est inutile est supprimé.

1. **Touche du menu** : `F10` ouvre le menu. (4.1)
2. **Son au ralenti** : il garde sa vitesse normale. (2.3)
3. **Branche moteur d'un jeu consommateur** : on n'attend pas sa fusion. « Branches fusionnées » n'est plus une dépendance d'aucune tâche. Les changements de `CasaEngineGame`, `GameManager`, `GameEditor` et `ViewRenderHost` restent courts et localisés, pour faciliter les fusions à venir. (`design.md`, « Ordre avec les autres branches »)
