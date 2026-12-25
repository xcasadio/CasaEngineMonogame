# Design

Voir `proposal.md` pour le besoin et `specs/` pour le comportement attendu. Abréviations de chemin : **A** = `CasaEngine/Framework/Application`, **R** = `CasaEngine/Framework/Rendering`, **T** = `CasaEngine/Framework/DebugTools` (nouveau), **E** = `CasaEngine.Editor`.

## Context

Ce qui contraint le design, lu dans le code :

- L'éditeur garde un seul `CasaEngineGame` hébergé, pour le monde édité et pour le Play (`E/GameEditor.cs:72`). Une session ne crée pas de jeu : l'état des outils doit être remis à zéro à Stop.
- Sous l'éditeur, les composants sont mis à jour un par un ; dans un jeu seul, par `Game.Update` (`A/CasaEngineGame.cs:1029-1045`).
- **Des composants soumettent leur image dans `Update`** : couches défilantes (`ScrollingLayerComponent.Update`, 47-67), couches cellulaires (`CellularLayerComponent.Update`, 81-101), quads d'effet (`EffectQuadComponent.Update`, 45-58) et effets d'écran (`ScreenEffectComponent.Update`, 151). Les sauter en pause les effacerait.
- Le chargement d'un monde demandé se fait en tête de `GameManager.UpdateWorld` (`A/GameManager.cs:298-399`), avant l'avance du temps (`:401-416`).
- `LoadTimeDiscard` annule le temps écoulé en modifiant le `GameTime` de MonoGame pendant l'image (`A/LoadTimeDiscard.cs`).
- L'interface d'une vue lit la souris et le clavier de la fenêtre sans passer par `InputRouter` (`CasaEngine/Framework/UI/ViewRenderHost.cs`, `GetMouseState` et `GetKeyboardState`). Neutraliser le seul `InputComponent` ne suffit donc pas.
- `KeyboardManager` et `MouseManager` calculent les appuis entre deux appels (`CasaEngine/Engine/Input/`) : ne plus les appeler laisserait un « vient d'être pressé » vrai à chaque image.
- Dans le mélangeur logiciel, un fondu continue sur une voix en pause (`CasaEngine/Framework/Audio/Software/SoftwareMixer.cs:1137-1142`).
- `RenderView.Camera` sert au rendu, mais aussi au jeu : dialogues, cutscenes, conversion écran vers monde (`R/ViewManager.cs:309-311`). Le Play la remet à chaque monde (`E/PlayMode/EditorGameHost.cs:144-162`).

## Goals / Non-Goals

**Goals:**

- Ajouter un outil = écrire un objet et l'enregistrer. Ni le menu, ni le panneau, ni le connecteur MCP ne changent.
- Outils éteints : aucune allocation, quelques tests de booléens par image.
- En marche normale, à vitesse 1 et sans pause passée, la boucle reçoit le même `GameTime` qu'aujourd'hui.
- Le runtime ne connaît pas l'éditeur. Aucun état statique.

**Non-Goals:**

- Une interface d'outils extensible au-delà des six types.
- Figer les aperçus de l'éditeur pendant la pause. Leur interface continue ; leur physique s'arrête, comme aujourd'hui.

## Decisions

### D1. Un registre par jeu, six types d'outils

`CasaEngineGame.DebugTools` tient le registre. Un registre statique garderait des outils d'une DLL de jeu déchargée et mélangerait éditeur et Play.

```csharp
namespace CasaEngine.Framework.DebugTools;

public enum DebugToolKind { Toggle, Number, Choice, Vector, Readout, Action }

/// A value without allocation: one kind and its fields.
public readonly struct DebugToolValue
{
    public DebugToolKind Kind { get; }
    public static DebugToolValue Toggle(bool value);
    public static DebugToolValue Number(float value);
    public static DebugToolValue Choice(int index);
    public static DebugToolValue Vector(Vector3 value);
    public static DebugToolValue Text(string value);
    // AsBool, AsNumber, AsChoice, AsVector, AsText
}

public abstract class DebugTool
{
    public string Id { get; }          // "time.pause": lower case, dots
    public string Title { get; }
    public string Category { get; }
    public string Help { get; }
    public abstract DebugToolKind Kind { get; }
    public Func<string> Unavailable { get; init; }   // null or null result: available
}

public sealed class DebugToggle  : DebugTool { /* Func<bool> read, Action<bool> write */ }
public sealed class DebugNumber  : DebugTool { /* Minimum, Maximum, Unit, read, write */ }
public sealed class DebugChoice  : DebugTool { /* IReadOnlyList<string> Options, read, write */ }
public sealed class DebugVector  : DebugTool { /* read, write */ }
public sealed class DebugReadout : DebugTool { /* Func<string> read, called on demand only */ }
public sealed class DebugAction  : DebugTool { /* Action<int> run, MaximumCount, Func<bool> isPending */ }

public readonly record struct DebugToolResult(bool Succeeded, string Error);

public sealed class DebugToolRegistry
{
    public bool IsAvailable { get; }       // false in a build without the tools
    public bool IsEnabled { get; set; }    // false by default
    public Keys MenuKey { get; set; }      // F10
    public int Version { get; }            // changes when a tool enters or leaves
    public IReadOnlyList<DebugTool> Tools { get; }

    public void Register(DebugTool tool);  // throws on a duplicate id or an invalid description
    public bool Unregister(DebugTool tool);
    public bool TryFind(string id, out DebugTool tool);
    public DebugToolValue Read(DebugTool tool);
    public DebugToolResult TrySet(DebugTool tool, in DebugToolValue value);
    public DebugToolResult TryRun(DebugTool tool, int count = 1);

    internal void BeginSession();          // what is registered from here belongs to the game
    internal void EndSession();            // removes it, then resets the tools of the engine
}
```

- `TrySet` et `TryRun` sont le seul chemin d'écriture : menu, panneau et accès distant y passent. Ils contrôlent type, bornes, valeurs finies et disponibilité.
- Une exception d'un outil est attrapée là, journalisée une fois et rendue comme erreur : un outil d'un jeu ne casse ni l'éditeur ni la boucle.
- L'éditeur ne voit pas les membres internes du moteur : il passe par `EditorGameSessionService`, dans `CasaEngine.EditorServices`, comme pour le reste de la session. Ce service donne aussi le contenu du panneau (D7).
- `EndSession` est appelé avant que l'éditeur puisse décharger les scripts.

Outils du lot :

| Identifiant | Type | Effet |
|---|---|---|
| `time.pause` | interrupteur | D2 |
| `time.step` | action, de 1 à 600 | D2 ; en attente tant qu'il reste des avances |
| `time.speed` | nombre, de 0,05 à 1 | D2 |
| `time.frame` | lecture | numéro de l'image du jeu |
| `camera.free` | interrupteur | D5 |
| `camera.position` | vecteur | unités du monde |
| `camera.yaw`, `camera.pitch` | nombre | degrés |
| `camera.speed` | nombre | unités par seconde |
| `physics.debug_draw` | interrupteur | lit et écrit `DisplayPhysics` |

Dans l'éditeur, les outils `time.*` et `camera.*` sont indisponibles hors session, avec la raison : le jeu hébergé met aussi à jour le monde édité.

### D2. Une horloge de simulation, séparée de `TimeScale`

```csharp
namespace CasaEngine.Framework.Application;

public sealed class SimulationClock
{
    public const float MinimumSpeed = 0.05f;
    public bool IsPaused { get; }
    public float Speed { get; set; }        // 0.05 to 1
    public int PendingSteps { get; }
    public bool IsNextFrameHalted { get; }  // before the update of the game
    public bool IsFrameHalted { get; }      // during and after it
    public event Action PausedChanged;

    public void Pause();
    public void Resume();                   // drops the pending steps
    public void RequestSteps(int count);    // pauses first

    internal GameTime BeginFrame(GameTime real, float fixedStepSeconds);
    internal bool IsStepFrame { get; }
    internal float RealElapsedSeconds { get; }
    internal float DrawElapsedSeconds { get; }  // simulated time since the last draw
    internal void DropFrameTime();          // called with the reset of LoadTimeDiscard
    internal void Reset();
}
```

`CasaEngineGame.SimulationClock` la porte. `BeginFrame` rend le `GameTime` de l'image simulée :

| État | Temps écoulé | Temps total |
|---|---|---|
| Marche, vitesse 1, jamais arrêtée | l'objet de MonoGame, tel quel | le sien |
| Marche, ensuite | temps réel × vitesse | total simulé, sans saut après une pause |
| Pause | 0 | inchangé |
| Avance | pas fixe de la physique | total simulé + pas |

- `TimeScale` reste au jeu et s'applique ensuite, comme aujourd'hui (`A/GameManager.cs:402-406`).
- **Le pas** est `PhysicsEngineSettings.FixedTimeStep` (1/60 s par défaut), ou 1/60 s s'il n'est pas positif. Ce n'est pas un nombre d'images : la durée avancée est la même quelle que soit la cadence. La vitesse de l'outil ne s'y applique pas.
- **Physique.** Quand `TimeScale` vaut 1, une avance fait un seul pas du moteur physique, sans toucher à l'accumulateur : `6 × (1/60)` en flottants peut tomber juste à côté d'un pas. Sinon, elle donne `pas × TimeScale` à l'accumulateur, comme en marche.
- **Pas de vitesse au-dessus de 1.** `MaxSubSteps` vaut 1 (`PhysicsEngineSettings.cs:10`) et le surplus de pas est jeté (`BepuPhysicsEngine.cs:758-759`) : la physique prendrait du retard sur le monde.

*Écarté* : garder `TimeScale = 0`, qui laisse tourner les scripts et se confond avec le menu de pause du jeu. *Écarté* : arrêter la boucle entière, qui figerait aussi les outils et effacerait les couches soumises à chaque image.

### D3. Ordre exact d'une image

Mise à jour (`A/CasaEngineGame.cs:966-1071`). « Zéro » : appelé avec un temps écoulé nul.

| # | Étape | Marche | Pause | Avance |
|---|---|---|---|---|
| 1 | `LoadTimeDiscard`, capture des entrées (976-992) | oui | oui | oui |
| 2 | `SimulationClock.BeginFrame` (nouveau) | temps réel × vitesse | zéro | pas fixe |
| 3 | `PreviewUpdate` (995) : interfaces du jeu | oui | **non** | oui |
| 4 | Menu des outils (nouveau) | temps réel | temps réel | temps réel |
| 5 | Interface des vues du jeu, de la fenêtre, du monde (1000-1025) | oui | **non** | oui |
| 6 | Changement de monde demandé (`GameManager`, 298-399) | oui | **oui** | oui |
| 7 | Numéro d'image, `LastFrameTime`, `World.Update` (401-416) | oui | **non** | une fois |
| 8 | Vues dont la caméra est inactive (420) | oui | non | oui |
| 9 | `InputComponent` | état réel | dernier état rejoué | état réel |
| 10 | Caméra libre, dans l'étape 9 | temps réel | temps réel | temps réel |
| 11 | Physique | oui | non (`:67-70`, temps nul) | un pas |
| 12 | Audio | oui | suspendu | suspendu |
| 13 | Autres composants : effets d'écran, couches, reflets, particules | oui | **zéro** | pas fixe |
| 14 | `EndUpdate`, interfaces du jeu | oui | non | oui |
| 15 | `FrameComputed` | oui | oui | oui |
| 16 | `GameInstance.OnUpdate` (1053) | oui | **non** | une fois |

À l'intérieur de l'étape 7, l'ordre ne change pas (`CasaEngine/Framework/Scene/World/World.cs:1228-1322`, `WorldRuntimeSystems.cs:191-259`) :

1. temps du monde, puis horloges d'interpolation de rendu ;
2. mode de jeu, entités ajoutées ;
3. coroutines, horloge des cutscenes, mouvement des personnages ;
4. entités : composants, scripts, animation, particules ;
5. entités retirées ;
6. plans de caméra, effets et sons tenus des cutscenes, secousses de caméra ;
7. script du monde.

Dessin (`:1130-1223`) :

| Étape | Marche | Pause | Avance |
|---|---|---|---|
| Interpolation de rendu | entre deux pas | figée : son horloge n'avance pas | avancée d'un pas |
| Occulteurs de caméra (1140) | temps simulé | zéro | pas fixe |
| Pipeline, vues à cadence limitée | temps réel | temps réel | temps réel |
| Interface du jeu, puis de la fenêtre | dessinées | dessinées, immobiles | dessinées |
| Menu des outils, en dernier (nouveau) | dessiné | dessiné | dessiné |

Précisions :

- « Vues du jeu » veut dire `GameManager.GameViews` (`A/GameManager.cs:72`, `:237`). Les vues d'aperçu de l'éditeur gardent leur interface active.
- Un pas validé par une horloge d'interpolation est dessiné avec un pas de retard au plus : c'est déjà le cas en marche.
- Un composant ajouté par un jeu reçoit un temps nul en pause ; il n'est pas sauté.
- **Limite.** Le code d'une surcharge de `CasaEngineGame.Update` est hors de cette table. Il lit `SimulationClock.IsNextFrameHalted` avant `base.Update`, ou `IsFrameHalted` après. `DemosGame` donne l'exemple (`CasaEngine.Demos/DemosGame.cs:725-760`).

### D4. Clavier, souris et manette

Une valeur interne `DebugInputCapture` (`None`, `Keyboard`, `Mouse`) dit ce que les outils prennent. `InputComponent` et `ViewRenderHost` la lisent.

| Situation | Clavier | Souris | Manette |
|---|---|---|---|
| Menu fermé, caméra éteinte | jeu | jeu | jeu |
| Menu ouvert | menu | menu si elle le survole ou y a commencé un geste, sinon jeu | jeu |
| Caméra libre | caméra | caméra | jeu |
| Menu et caméra | menu | menu si elle le survole, sinon caméra | jeu |
| Pause | jamais au jeu | jamais au jeu | jamais au jeu |

- **Pris par un outil** : le jeu voit un clavier vide et une souris aux boutons relâchés, à sa dernière position et à sa dernière molette. Il reçoit donc un relâchement normal.
- **En pause** : les gestionnaires reçoivent leur propre dernier état. Rien n'est « juste pressé », les touches tenues le restent. Une avance donne l'état réel : les appuis se comptent d'une image simulée à la suivante.
- **À la première image simulée après une pause**, la position et la molette de la souris repartent de leur valeur du moment : aucun déplacement.
- `CurrentViewInputContext` continue d'être calculé en pause, car l'éditeur le lit (`E/Controls/WorldViewportPanel.cs`, `UpdateInput`).
- La touche du menu est lue sur l'état réel, dans `InputComponent`. Le jeu la voit aussi au moment de l'ouverture.
- Dans l'éditeur, la caméra libre ne reçoit que ce que le routeur donne à la vue du jeu : écrire dans un panneau ne la déplace pas.
- **Limite** : un jeu qui lit directement `Keyboard.GetState()` échappe à ces règles.

### D5. Caméra libre : un point de vue de remplacement, au rendu

`RenderView` gagne une valeur interne `ViewpointOverride` (matrice de vue et position de l'œil). `RenderPipeline` la consulte à deux endroits :

- `WorldLightCollector.Collect` reçoit l'œil libre (`R/RenderPipeline.cs:505`) ;
- la `RenderFrame` est construite depuis la caméra du jeu, puis reçoit `View`, `ViewProjection` et `CameraPosition` de la caméra libre (`:571`).

Le choix des sondes de réflexion suit aussi l'œil libre (`R/Environment/ReflectionProbeResolver.cs:17`). `RenderFrame.Camera`, `UnshakenView` et `UnshakenCameraPosition` gardent les valeurs du jeu : les occulteurs s'effacent alors comme pour le joueur (`CameraOccluderSystem.cs:200-219`), et l'on voit de l'extérieur ce que le jeu fait.

- Le déplacement réutilise `ViewportCameraNavigation`, déjà dans le runtime (`CasaEngine/Framework/Scene/Cameras/ViewportCameraNavigation.cs:153`) : mêmes gestes que le viewport de l'éditeur, clic droit et touches pour voler, molette pendant le clic droit pour la vitesse, molette seule pour avancer (`:247-300`).
- La projection reste celle de la caméra du jeu. Une scène 2D se déplace donc, mais ne zoome pas.
- La secousse de caméra du jeu ne s'applique pas à la caméra libre.
- L'état appartient au jeu, pas à la vue : il survit à un changement de monde, où un jeu seul reçoit une nouvelle vue. Il s'applique à la vue active parmi les vues du jeu.
- Un déplacement appelle `RenderView.Invalidate()`, pour les vues dessinées à la demande.

*Écarté* : remplacer `RenderView.Camera`, que le Play et le moteur réécrivent et que le jeu lit.

### D6. Son : une suspension propre, une quatrième raison de silence

```csharp
// AudioService
internal void SetSuspended(bool suspended, string preservedBusName);
```

- Un indicateur de voix distinct de `IsPausedBySystem`, `IsPausedByCaller` et `IsHeldByOwner`. Un jeu qui appelle `PauseAllExceptBus` pour son menu garde ainsi ses voix en pause à la reprise : aujourd'hui les deux pauses se confondraient.
- Une voix créée pendant la suspension est mise en pause avant le bloc audio suivant.
- Les fondus de voix et de bus n'avancent pas. Un fondu confié au mélangeur est figé par `FreezeVoiceVolume`, déjà utilisé par `CancelFade` (`AudioService.cs:1587-1600`), puis redemandé à la reprise pour sa durée restante.
- Le bus `Editor` garde le temps réel. Dans un jeu seul, aucun bus n'est préservé.
- Une avance laisse le son suspendu : un pas de 1/60 s donnerait un claquement.
- Ajouté à la tâche 2.3 : le SPU n'est pas une voix, il est figé entier par une commande interne du mélangeur ; `IsPlaying`, les groupes d'exclusion et `PauseAllExceptBus` tiennent pour jouée une voix que la seule suspension rend muette, pour que le jeu ne voie pas l'outil.

### D7. Menu en jeu et panneau : un seul contenu

`DebugToolsPanel` (T, dossier `Internal`) construit le contenu MGUI depuis le registre, avec `MGInspector`, qui a déjà son champ de recherche (`MGUI/MGUI.Core/UI/Inspector/MGInspector.cs:42`, `:138`). Il se reconstruit quand `Version` change et relit les valeurs tant qu'il est visible.

- **Jeu seul** : `DebugToolsMenu` a sa propre `UIRoot` sur la fenêtre, créée à la première ouverture, dessinée après l'interface de fenêtre du jeu. Il n'utilise pas `SetWindowUI`, que des jeux occupent déjà et qui n'a qu'une place (`A/CasaEngineGame.cs:1271-1296`).
- **Éditeur** : un panneau ancrable, ouvert depuis le menu qui ouvre déjà le profileur audio (`E/GameEditor.cs:705`). Pas de menu par-dessus la vue.
- **Barre du Play** : un bouton d'avance à côté de Pause (`E/Controls/WorldViewportPanel.cs:2423`, `:2502`).

### D8. Quatre commandes distantes

| Commande | Arguments | Réponse |
|---|---|---|
| `debug.list` | `search`, `category`, facultatifs | outils décrits, avec leur valeur |
| `debug.get` | `tool` | un outil |
| `debug.set` | `tool`, `value` | l'outil, avec sa nouvelle valeur |
| `debug.run` | `tool`, `count` facultatif | l'outil et `frame`, une fois l'action finie |

```json
{"id":"time.speed","title":"Speed","category":"Time","kind":"number","help":"Slows the game down. Multiplies the time scale of the game.","minimum":0.05,"maximum":1,"unit":"x","value":0.25,"available":true}
```

- `value` est un booléen, un nombre, le nom d'un choix ou `[x, y, z]`. Le nom d'un choix est plus clair que son indice pour un agent.
- Un refus dit ce qui est permis et la valeur courante. Le registre valide lui-même, car le serveur n'applique pas les schémas.
- `debug.list` et `debug.get` sont en lecture seule ; les deux autres ne sont pas destructives, leur effet disparaît à Stop.
- `debug.run` attend la fin de l'action par le mécanisme différé des captures (`E/Remote/EditorRemoteCall.cs:58`).
- Ces commandes n'appellent pas `RequireEditable`, qui refuse pendant le Play. Transport, jeton et arrêt par défaut ne changent pas.

### D9. Le Play utilise l'horloge

- `EditorPlaySessionController.SetPaused` appelle `Pause` ou `Resume`. `_timeScaleBeforePause`, `_timeScaleWritesAtPause`, `TimeScaleWrites` et `CountTimeScaleWrites` sont supprimés.
- `PausedChanged` met à jour `EditorPlayModeService` : la pause demandée par le panneau ou à distance change aussi le bouton.
- `StartSession` active le registre et ouvre sa portée. `StopSession` la ferme, remet l'horloge, la caméra et `DisplayPhysics` dans leur état d'avant Play, chacun par `Try` comme les autres étapes.
- Un échec au démarrage passe déjà par `StopSession` : même remise en état.

### D10. Volumes physiques

`DisplayPhysics` passe à `false`. L'éditeur le met à `true` après `InitializeHost`. À l'entrée en Play il devient `false`, à la sortie il reprend sa valeur d'avant. `DemosGame` l'allume déjà (`DemosGame.cs:159`).

### D11. Retrait du jeu publié

- `Directory.Build.props`, à côté de `FirstWorldUpdateProbe` : `CasaEngineDebugTools` vaut `true` par défaut et définit `CASAENGINE_DEBUG_TOOLS`.
- Avec `false`, `CasaEngine.csproj` retire `Framework/DebugTools/Internal/**` de la compilation : menu, caméra libre, outils. Les types publics restent, donc une DLL de jeu déjà compilée se charge. `IsAvailable` est faux, `Register` et `IsEnabled` sont sans effet, l'horloge ne s'arrête jamais. La première demande écrit un avertissement.
- La propriété doit être **globale** : écrite dans un `.pubxml` du launcher, elle ne vaudrait pas pour `CasaEngine.csproj`, construit par référence. D'où un script, `Tools/publish-launcher.sh <dossier>`, plutôt qu'un profil.
- Le script publie, puis **prouve** : `FreeCamera`, `DebugToolsMenu` et `BuiltInDebugTools` existent dans la `CasaEngine.dll` ordinaire, témoin positif, et manquent dans la publiée. Il lance ensuite le jeu publié avec `CASAENGINE_DEBUG_TOOLS=1` et cherche l'avertissement dans le journal.
- `dotnet publish` du launcher sans la propriété écrit un avertissement. `CasaEngine.Editor.csproj` refuse `false` avec une erreur claire : l'éditeur a besoin de la pause.
- Activation d'un jeu seul : la variable d'environnement `CASAENGINE_DEBUG_TOOLS=1`, lue par le launcher, ou `DebugTools.IsEnabled` par code. Aucun argument n'est réservé (ADR-0330).

### ADR

Numéros à prendre au commit. Dernier de cette branche : 0463. `refactor/remove-unused-ai-code` prend 0465 et une branche moteur non fusionnée va jusqu'à 0484 : commencer à 0485 si rien d'autre n'arrive.

1. Registre d'outils par jeu, commandes générales, retrait à la compilation (D1, D8, D11) : tâche 1.1.
2. Horloge de simulation séparée de `TimeScale`, entrées et son en pause (D2, D3, D4, D6) : tâche 2.1.
3. Caméra de débogage au rendu seulement (D5) : tâche 3.1.

## Risks / Trade-offs

- [Un oubli dans la table D3 laisse un système vivre en pause] → test de l'ordre complet avec un jeu sans fenêtre, et démo qui montre chaque système.
- [Un temps nul révèle une division dans un composant d'un jeu] → la pause actuelle du Play donne déjà 0 au monde, et un chargement donne 0 à tous (`LoadTimeDiscard`). Signalé dans le guide.
- [`GameTime` recalculé diffère de celui de MonoGame] → même objet tant que l'horloge n'a ni ralenti ni arrêté ; test d'identité.
- [Une voix lancée en pause laisse passer un bloc audio] → test sur le mélangeur logiciel : zéro échantillon non nul. Sur l'autre backend, essai à l'oreille.
- [Le menu en MGUI prend le focus de l'interface du jeu] → `UIRoot` séparée ; test avec une interface de fenêtre déjà installée.
- [Un outil d'un jeu garde sa DLL en mémoire] → `EndSession` vide la portée ; test avec une référence faible.
- [Construire sans les outils laisse une `CasaEngine.dll` incomplète dans `bin`] → `--artifacts-path` à part ; à vérifier en 6.1.
- [Changement de comportement de la pause du Play] → voulu par l'auteur, documenté, ADR.

## Ordre avec les autres branches

Comparé à `origin/main` (`56f758009`) le 2026-12-25.

| Branche | Fichiers communs | Ordre |
|---|---|---|
| `fix/audit-leftovers` | `GameManager.cs` (une ligne), `InputRouter.cs`, `RenderPipeline.cs` (taille des cibles), `RenderTargetSurface.cs` | à la fusion |
| `fix/audit-leftovers-editor` | aucun à ce jour | libre |
| branche moteur non fusionnée d'un jeu consommateur (255 commits) | `CasaEngineGame.cs`, `GameManager.cs`, `InputComponent.cs`, `AudioService.cs`, `EditorPlaySessionController.cs`, `GameEditor.cs`, `DemosGame.cs` | non attendue ; conflits résolus à sa fusion |
| `plan/audit-majors`, contenu et rendu | aucun parmi les fichiers de ce lot, d'après ses tâches | libre |
| `plan/audit-majors`, éditeur et interface | `ViewRenderHost.cs` (sa tâche 5.2) | l'une puis l'autre avec 2.2 |
| `refactor/remove-unused-ai-code` | aucun ; ADR et index seulement | libre |

Décision de l'auteur (2026-12-25) : aucune de ces branches n'est attendue. La branche des 255 commits remanie `StartSession` et `StopSession` : les conflits se résoudront à sa fusion. Les changements de `CasaEngineGame`, `GameManager`, `GameEditor` et `ViewRenderHost` restent donc courts et localisés.

## Migration Plan

1. Voies 1, 2, 2 bis et 3 dès l'approbation, depuis `main`.
2. Voies 4 et 5 après leurs dépendances de `tasks.md`.
3. Retour arrière : chaque tâche est un commit. La pause du Play (5.1) s'annule seule ; l'horloge reste alors sans utilisateur dans l'éditeur.
4. Un jeu qui veut voir ses volumes physiques met `DisplayPhysics` à `true`, ou active l'outil.
