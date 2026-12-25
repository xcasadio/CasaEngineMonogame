# Proposal

## Why

Un agent IA sait piloter l'éditeur, mais pas un jeu lancé seul. Il ne peut donc ni l'arrêter quand une erreur survient, ni voir ce qui est affiché, ni vérifier qu'une image n'a pas changé. Ce lot lui donne ces moyens, et l'auteur en profite aussi.

Source : lot 2 de l'étude [debug-tools-study.md](../../../docs/audits/debug-tools-study.md), approuvée le 2026-12-25 (T07, T40, T41, T43).

### Ce que l'on pourra faire

- Lancer un jeu, puis le mettre en pause, l'avancer image par image et régler tous ses outils depuis une ligne de commande ou un agent.
- Faire s'arrêter le jeu tout seul à la première erreur, ou quand un script le demande.
- Obtenir en une commande un constat : l'image, l'état du jeu, les mesures et le journal du même instant.
- Comparer deux images avec une tolérance, et voir où elles diffèrent.

### Faits vérifiés dans le code (`583a82b86`)

- **Le serveur est dans l'éditeur** (`CasaEngine.Editor/Remote/EditorRemoteServer.cs`), mais lui, sa file et son registre de commandes ne dépendent pas de l'interface.
- **Le protocole est un projet à part**, sans dépendance au moteur (`Tools/CasaEngine.Editor.Remote.Protocol/`), présent dans la seule solution de l'éditeur.
- **La découverte ne dit pas à qui l'on parle** : la fiche n'a pas de genre, et le nom du tuyau commence toujours par `casaengine-editor-`. Sans numéro de processus, le connecteur MCP prend l'éditeur le plus récent (`Tools/CasaEngine.Editor.Mcp/EditorConnection.cs`).
- **Le launcher donne tous ses arguments au jeu** (ADR-0330 ; `CasaEngine.Launcher/Program.cs`). Une variable d'environnement allume déjà les outils.
- **Une erreur de dessin est journalisée et le jeu continue** (`CasaEngine/Framework/Application/CasaEngineGame.cs:1243-1246`). ADR-0503, sur `integration/audit-majors`, arrête le Play de l'éditeur dans ce cas, et ne journalise l'erreur qu'une fois dans un jeu seul.
- **Les journaux ne sont pas protégés entre fils** : `Logs` garde une simple `List<ILogger>` (`CasaEngine/Core/Logging/Logs.cs`).
- **Aucune comparaison d'images commune** n'existe (étude, T43).

## What Changes

- **Serveur partagé** : le serveur, sa file, son registre et les commandes `debug.*` quittent l'éditeur pour un projet commun, `CasaEngine.Remote`. L'éditeur garde ses propres commandes.
- **Jeu seul** : avec `CASAENGINE_DEBUG_REMOTE=1`, le launcher ouvre le même tuyau local que l'éditeur, avec les mêmes protections.
- **Cible explicite** : la fiche de découverte dit « éditeur » ou « jeu ». La CLI et le MCP parlent à l'éditeur, sauf demande d'un jeu ; une seconde entrée MCP, `casa-game`, vise le jeu.
- **Outils `errors.*`** : pause à la première erreur (à cocher), dernière erreur, nombre d'erreurs.
- **Pause demandée par un script** : `DebugTools.RequestPause("raison")`, sans effet dans un jeu publié.
- **Commandes** `capture.game`, `logs.read`, `debug.report` et `capture.compare`.

**Hors périmètre :** port réseau ou HTTP ; exécution de code libre (T44, écarté) ; édition du monde d'un jeu seul ; lecture des entités (lot 6) ; partie rejouable (lot 7) ; images de référence rangées dans le dépôt.

## Capabilities

### New Capabilities

- `standalone-debug-remote` : accès distant à un jeu lancé seul, pause sur erreur, constat, comparaison d'images.

### Modified Capabilities

Aucune. `debug-tools`, non archivée, garde ses quatre commandes telles quelles.

## Impact

- **Nouveau projet** `CasaEngine.Remote`, dans les deux solutions ; le projet du protocole entre dans `CasaEngine.MonoGame.sln`.
- **Runtime** : `Logs`, `CasaEngineGame.DebugTools.cs`, `DebugToolRegistry`, `Framework/DebugTools/Internal/`.
- **Launcher, éditeur, CLI, MCP** ; `.mcp.json` et `.vscode/mcp.json` gagnent une entrée.
- La fiche de découverte gagne un champ facultatif : absent, il veut dire « éditeur ». Aucune dépendance externe ajoutée.

## Documentation Impact

- **Engine** : `debug-tools.md` (« Drive a game from outside », « Stop on an error »), `application-and-game-loop.md`.
- **Editor** : `editor-remote-control.md` (choix de la cible, nouvelles commandes).
- **Architecture** : `remote-control-and-automation.md`, `debug-tools.md`, `overview.md` (nouveau projet).
- **Tutorials** : aucun.
- **ADR** : 0504 et 0505.
- **Screenshots** : une image de différence, dans `docs/images/engine/`.
- **Examples** : une séance complète d'un agent sur `DebugToolsDemo` ou un projet d'exemple, dans le guide.
- **Documentation validation** : `bash Tools/check-docs.sh --strict`, `doc-verifier`, lignes S01, S32 et S37 de `docs/documentation-coverage.md`.

## Questions à l'auteur

1. **Un nouveau projet `CasaEngine.Remote` te convient-il ?** L'éditeur et le jeu doivent partager le même serveur. *Conseil : oui.* Le code reste écrit une seule fois, et le jeu publié ne contient tout simplement pas ce projet. Sinon, on le met dans `CasaEngine`, retiré à la publication ; le moteur dépendrait alors du projet du protocole. Bloque 1.1 et toute la suite, sauf 3.1 et 4.1.
