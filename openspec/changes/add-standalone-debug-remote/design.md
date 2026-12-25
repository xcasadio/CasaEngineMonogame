# Design

Voir `proposal.md` et `specs/`. Abréviations : **E** = `CasaEngine.Editor/Remote`, **T** = `CasaEngine/Framework/DebugTools`, **P** = `Tools/CasaEngine.Editor.Remote.Protocol`.

## Context

- Repris du lot 1 : registre, horloge de simulation, caméra libre, commandes `debug.*`.
- Repris de l'éditeur : serveur à quatre clients, contrôle d'accès, file vidée par le fil du jeu, réponses différées (`EditorRemoteCall.Defer`), tests de `CasaEngine.Tests/Editor/Remote/`.
- Une image du jeu ne se lit qu'après le dessin et avant `Present`.

## Goals / Non-Goals

**Goals :** un seul serveur, deux hôtes ; aucune commande de l'éditeur changée ; rien dans le jeu publié.

**Non-Goals :** renommer la CLI, le MCP ou le projet du protocole.

## Decisions

### D1. Le projet `CasaEngine.Remote`

Il référence `CasaEngine` et le protocole. Y passent, sans changer de comportement : `EditorRemoteServer`, `EditorRemoteDispatcher`, `EditorRemoteCall`, `EditorRemoteCommand`, `EditorRemoteCommandRegistry`, la partie d'`EditorRemoteControl` qui ouvre, vide et ferme, et `EditorRemoteDebugCommands`. Ces types internes perdent le préfixe `Editor`. Les commandes parlent à une petite interface :

```csharp
internal interface IDebugRemoteHost
{
    CasaEngineGame Game { get; }                       // null while nothing is loaded
    void RequestCapture(bool withTools, Action<string> completed);
    RemoteLogPage ReadLogs(long? fromSequence, int maxEntries);
}
```

`IEditorRemoteHost` l'étend. `CasaEngine` ouvre ses membres internes à `CasaEngine.Remote`, comme il le fait pour `CasaEngine.EditorServices`.

Le launcher référence ce projet seulement si `CasaEngineDebugTools` vaut `true` : la DLL est absente d'une publication. `Tools/publish-launcher.sh` le vérifie.

*Écarté* : tout mettre dans le projet du protocole, que la CLI référence et qui ne connaît pas le moteur.

### D2. Découverte et cible

- `RemoteDiscoveryRecord` gagne `Kind`, `editor` par défaut. Le tuyau d'un jeu commence par `casaengine-game-` : une ancienne CLI, qui exige le préfixe de l'éditeur, ignore donc les jeux.
- CLI : `--target editor|game`, `editor` par défaut ; `editors` devient `targets` et montre les deux. MCP : argument `--target`, et une entrée `casa-game` à côté de `casa-editor`.
- Un MCP lié à un jeu le reste jusqu'à sa fin. Avec plusieurs jeux, il refuse et donne la liste.

### D3. Dans le launcher

`CASAENGINE_DEBUG_REMOTE=1` allume aussi les outils. `GameRemoteHost` s'accroche à deux points internes de `CasaEngineGame.DebugTools.cs` : début d'`Update`, où la file est vidée même en pause, et fin de `Draw`, où l'image est lue. Deux tests de null par image quand l'accès est éteint.

### D4. Images et journal

- `capture.game` lit le back buffer avant le dessin du menu, ou après avec `tools: true`. Dans l'éditeur, elle passe par la capture existante du viewport.
- Dossier du jeu : `%TEMP%/CasaEngine/debug-tools/` (`T/Internal/DebugOutputFolder.cs`, partagé avec le lot 3). Le MCP n'accepte de lire une image que dans ce dossier ou celui de l'éditeur.
- `logs.read` du jeu lit un tampon de 2 000 lignes, rempli par un `ILogger` ajouté quand l'accès s'ouvre.

### D5. Pause sur erreur

- L'`ILogger` ne fait que déposer l'erreur ; la pause est posée par le fil du jeu, au début de l'image suivante, par `SimulationClock.Pause`. Une erreur de l'outil lui-même ne se rappelle donc pas.
- Les messages qui ont déjà arrêté le jeu sont retenus, 32 au plus, jusqu'à `errors.clear` ou la fin de la session.
- `Logs` remplace sa liste par un tableau copié à chaque ajout, et gagne `RemoveLogger`. Un journal ajouté pendant qu'un autre fil écrit ne casse plus rien.
- Dans l'éditeur, une exception de dessin arrête toujours le Play (ADR-0503) : l'outil n'y change rien, et le guide le dit.

| Identifiant | Type | Rôle |
|---|---|---|
| `errors.pause` | interrupteur, éteint | pause à la première erreur |
| `errors.last`, `errors.count` | lecture | dernier message avec son image ; nombre |
| `errors.clear` | action | oublie les erreurs vues |

`DebugToolRegistry.RequestPause(string reason)` est public et ne fait rien quand `IsAvailable` ou `IsEnabled` est faux. La raison se lit dans `errors.last`.

### D6. Constat

`debug.report` attend la fin du dessin, puis lit tout au même endroit : image, `time.frame`, monde, caméras des vues, valeurs de tous les outils disponibles, erreurs, 100 dernières lignes du journal. Les mesures du lot 3 sont des outils : elles y entrent d'elles-mêmes, sans dépendance. Le résultat est rendu et écrit dans un sous-dossier (`report.json`, `image.png`). Il reste sous la limite d'un message, 1 Mo (`P/RemoteMessages.cs:13`) : le journal est coupé d'abord, et le constat le dit.

### D7. Comparaison d'images

`ImageComparison`, dans `CasaEngine.Remote`, est une fonction pure sur des pixels RGBA. Paramètres : tolérance par canal (8 par défaut sur 255) et part maximale de pixels différents (0,1 % par défaut). Elle rend la part, l'écart maximal, le rectangle touché et l'image de différence.

`capture.compare` lit deux fichiers PNG locaux, jamais un chemin réseau, de 64 mégapixels au plus. PNG lu par `StbImageSharp`, déjà référencé par le moteur (`CasaEngine/CasaEngine.csproj:28`). Chaque capture garde à côté d'elle le nom de la carte graphique ; si les deux diffèrent, la réponse prévient.

## ADR

- **0504** : `CasaEngine.Remote`, un serveur pour l'éditeur et le jeu, cible explicite, activation par variable d'environnement.
- **0505** : pause sur erreur posée par le fil du jeu, une fois par message ; `Logs` sûr entre fils.

Numéros à revérifier au commit.

## Ordre avec les autres lots et branches

La table commune des fichiers partagés est dans le `design.md` d'`add-debug-measurements`.

- **`integration/audit-majors`** change `CasaEngineGame.cs`, `GameEditor.cs` et `GameEditor.Remote.cs`, et apporte ADR-0503 : à fusionner avant 1.1 (l'éditeur est touché), 2.1 et 3.1. 4.1 n'attend rien.
- `fix/dynamic-body-drawn-pose` ne touche aucun fichier de ce lot.
- Lots 3 et 4 : aucun fichier commun, sauf des ajouts d'une ligne. Lot 6 : attend ce lot pour lire les entités à distance (3.3).

## Risks / Trade-offs

- [Déplacer le serveur casse l'éditeur] → déplacement seul en 1.1, sans nouveauté ; ses tests existants doivent passer sans changement de sens.
- [Un agent pilote le mauvais programme] → cible par défaut fixe, genre dans la fiche, refus en cas de doute.
- [Les images diffèrent d'une carte graphique à l'autre] → tolérance, avertissement, et aucune image de référence dans le dépôt.
- [Une fenêtre sans focus tourne moins vite] → les réponses différées ont un délai et disent ce qui manque.

## Migration Plan

Les configurations MCP existantes continuent de viser l'éditeur. Retour arrière : retirer les commits du lot.
