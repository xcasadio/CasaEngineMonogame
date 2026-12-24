# Proposal

**Statut : plan approuvé par l'auteur le 2026-12-23 (« OK plugin »), avec les trois options recommandées.**

## Règle moteur moderne

Règle de l'auteur : « il faut implémenter le jeu et les features comme si on le faisait dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX, on ne rajoute pas au moteur d'exception de feature qui ne soit pas "moderne", et on ne contourne pas les features du moteur dans la DLL gameplay. » Durées en secondes, jamais en nombre d'images.

## Why

Un document `.typeddata` ne se charge que si son schéma (identifiant et version) a été associé à un type C# du jeu (ADR-0388). Le plugin de jeu est l'endroit naturel pour le déclarer, mais le moteur ne lui donne pas accès au registre. Un script doit donc le faire à sa place, trop tard et une fois de trop.

Le besoin vient de dbz-legends-decomp (plan `battle-flight-plan`), dont le plugin est vide pour cette raison (`GamePlugin.cs`) ; sa fonction `BattleData.Register` n'est encore appelée nulle part dans son code. Le besoin est générique : tout jeu qui a ses propres types de données le rencontre.

### Faits prouvés (lus dans le code, commit `e1f4dbe54`)

- `PluginContext` ne porte que `LaunchArguments` et `ProjectPath` (`CasaEngine/Engine/Plugins/PluginContext.cs:18`).
- Le registre appartient au gestionnaire de contenu (`CasaEngine/Framework/Assets/AssetContentManager.cs:35`).
- Le plugin s'initialise pendant `ProjectSettingsHelper.Load` (`ProjectSettingsHelper.cs:65`), avant le catalogue (`:76`), avant les chargeurs d'assets (`CasaEngineGame.cs:656`) et avant le premier monde. C'est le bon moment pour déclarer.
- **Dans l'éditeur, le gestionnaire de contenu n'existe pas encore** quand le plugin du premier projet s'initialise : `LoadProject` (`GameEditor.cs:3055`) précède la création de l'hôte du moteur (`GameEditor.cs:1213`). Le contexte d'exécution, lui, existe déjà.
- Ce gestionnaire est ensuite unique pour toute la vie de l'éditeur. Un second enregistrement du même schéma lève une exception (`TypedDataSchemaRegistry.cs:21`). **Un script qui enregistre sans précaution au début du monde échoue donc au deuxième Play.**
- Le rechargement des scripts appelle `AssemblyManager.Load(string)`, sans contexte d'exécution (`EditorScriptReloadCoordinator.cs:89`).
- Chaque `TypedDataAsset` garde une référence vers son schéma, donc vers le type C# de l'ancienne DLL (`TypedDataAsset.cs:12`).

### Probable et inconnu

- **Probable** : un schéma resté enregistré empêche l'ancienne DLL de se décharger, puisqu'il référence un de ses types. Non mesuré.
- **Probable** : le cache de `System.Text.Json` la retient aussi, car la lecture utilise les options par défaut (`TypedDataSchemaRegistry.cs:88`). Un [ticket du dépôt .NET](https://github.com/dotnet/runtime/issues/138673) décrit ce défaut ; vu par un extrait de recherche seulement, et pour .NET 11.
- **Mesuré par la tâche 2.1** : des options propres à chaque schéma libèrent la DLL, mais seulement à la lecture suivante d'un document. L'auteur a accepté ce délai le 2026-12-23.

### Ce que font les autres moteurs (documentations officielles, lues le 2026-12-23)

| Moteur | Types de données du jeu | Moment et nettoyage |
|---|---|---|
| **Unreal** | Classes dérivées de `UPrimaryDataAsset`. Déclaration par les réglages, ou par le code dans `StartInitialLoading` ([Asset Management](https://dev.epicgames.com/documentation/en-us/unreal-engine/asset-management-in-unreal-engine)). | Un module s'initialise après son chargement et se nettoie avant son déchargement, rechargement à chaud (« Hot Reload (Legacy) ») compris ([IModuleInterface](https://dev.epicgames.com/documentation/unreal-engine/API/Runtime/Core/IModuleInterface)). |
| **Godot** | Classes `Resource`, déclarées par l'attribut `[GlobalClass]` en C# ([C# global classes](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_global_classes.html)). | Une extension native déclare ses classes avec `GDREGISTER_CLASS` dans sa fonction d'initialisation, et a une fonction de fin ([GDExtension](https://docs.godotengine.org/en/stable/tutorials/scripting/cpp/gdextension_cpp_example.html)). |
| **Unity** | Classes `ScriptableObject` ; l'attribut [`CreateAssetMenu`](https://docs.unity3d.com/ScriptReference/CreateAssetMenuAttribute.html) les ajoute au menu de création. | `AfterAssembliesLoaded` est appelé quand les assemblies sont chargées et avant les objets de la première scène ([RuntimeInitializeLoadType](https://docs.unity3d.com/ScriptReference/RuntimeInitializeLoadType.html)). |

**Trouvé** : déclarer ses types au démarrage du module de jeu, avant le contenu, est un usage moderne (Unreal, extensions Godot). **Non trouvé** dans ces pages : un registre public « identifiant de schéma + version → type », comme celui d'ADR-0388. Ces moteurs partent de la classe elle-même. Ce changement ne crée pas ce registre, qui existe déjà ; il lui donne seulement le point de déclaration habituel.

## What Changes

- **`PluginContext.TypedDataSchemas`** : le plugin reçoit le registre du projet et y déclare ses schémas dans `Initialize(PluginContext)`. C'est la seule addition visible par un jeu.
- **Le registre appartient au contexte d'exécution** (`EngineRuntimeContext`), et le gestionnaire de contenu montre ce même registre. Aucun registre global.
- **Rechargement** : les schémas du plugin précédent sont retirés avant le chargement de la nouvelle DLL, puis redéclarés. Ceux qu'un hôte a enregistrés lui-même restent.
- **Documents déjà en mémoire** : ils restent lisibles après un rechargement, avec le nouveau type.
- **Échec clair** : un doublon ou une exception du plugin annule toutes ses déclarations, et l'erreur remonte.
- **Exemple, documentation et ADR.**

```csharp
public void Initialize(PluginContext context)
{
    context.TypedDataSchemas.Register<RulesDto>("my-game.rules", version: 1);
}
```

Aucune rupture de compilation : `IPlugin`, `IPluginWithContext`, le constructeur actuel de `PluginContext` et `AssetContentManager.TypedDataSchemas` restent. Les fichiers `.typeddata`, les projets et les catalogues ne changent pas. Rien ne dépend du temps ni de la cadence : le résultat est le même à 30, 60 et 144 images par seconde.

### Hors périmètre

- Une interface de l'éditeur pour créer ou modifier un `.typeddata`.
- La migration automatique entre versions de schéma.
- La découverte automatique par attribut (question 1).
- Une méthode de fermeture sur `IPlugin` : le moteur retire lui-même les schémas.
- La libération du reste d'une ancienne DLL retenue par autre chose qu'un schéma.

## Capabilities

### New Capabilities

- `plugin-data-schemas` : déclaration des schémas de données par le plugin de jeu, et durée de vie de ces déclarations.

### Modified Capabilities

Aucune. Aucune spec existante ne couvre les données typées ni les plugins.

## Impact

- **Runtime** : `PluginContext`, `AssemblyManager`, `EngineRuntimeContext`, `AssetContentManager`, `ProjectSettingsHelper`, `TypedDataSchemaRegistry`, `TypedDataAsset`.
- **Éditeur** : `EditorScriptReloadCoordinator`, `EditorProjectAuthoringService`, `TypedDataAssetSerializer`, l'appel de rechargement dans `GameEditor`, le plugin généré par `EditorGameplayProjectScaffolder`.
- **Exemple** : `Projects/CasaEngine.RPGDemo` et `Projects/RPGDemo`.
- **Dépendances** : aucune, ni paquet, ni autre changement OpenSpec. Le jeu DBZ pourra ensuite appeler `BattleData.Register(context.TypedDataSchemas)` dans son plugin, sans passer par un script.

## Documentation Impact

- **Engine:** `docs/engine/asset-handles-and-bitmap-fonts.md` (section « Typed data »), `docs/engine/launch-arguments.md` (contenu de `PluginContext`), `docs/engine/application-and-game-loop.md` (section du plugin).
- **Editor:** `docs/editor/gameplay-csproj-scaffolding.md` (plugin généré), `docs/editor/scripting-and-coroutines-editor.md` (rechargement).
- **Architecture:** `docs/architecture/scripting-and-coroutines.md` et `docs/architecture/assets.md` (propriétaire et durée de vie du registre).
- **Tutorials:** None.
- **ADR:** un ADR, numéro libre au moment de l'écriture, statut `Proposed`. Il complète ADR-0330 et remplace la portée « par gestionnaire de contenu » d'ADR-0388.
- **Screenshots:** None, aucune interface ne change.
- **Examples:** l'extrait de `asset-handles-and-bitmap-fonts.md` et le plugin de RPGDemo.
- **Documentation validation:** `bash Tools/check-docs.sh --strict`, relecture bornée, lignes S01, S07, S09 et S33 de `docs/documentation-coverage.md`.

## Questions pour l'auteur

**Réponses de l'auteur du 2026-12-23 : les trois recommandations sont acceptées.** Les schémas se déclarent par un appel explicite. Un doublon fait refuser l'ouverture du projet, avec une erreur qui nomme le schéma. RPGDemo sert d'exemple, avec des valeurs inchangées.

1. **Déclaration par un appel explicite, ou par un attribut sur la classe de données ?** Recommandation : l'appel explicite. C'est la voie d'Unreal par le code et des extensions Godot, elle suit ADR-0388 et n'ajoute qu'une propriété. L'attribut, comme `[GlobalClass]` de Godot, pourra venir plus tard sans rien casser.
2. **Si le plugin déclare deux fois le même schéma, faut-il refuser d'ouvrir le projet ?** Recommandation : oui. L'erreur nomme le schéma, le launcher s'arrête et l'éditeur affiche le message. Continuer donnerait des documents illisibles plus tard, loin de la cause.
3. **RPGDemo peut-il servir d'exemple ?** Recommandation : oui, avec deux réglages du joueur aujourd'hui écrits dans le code, la vitesse maximale (120) et le délai entre deux attaques (1 seconde). Les valeurs restent les mêmes, donc le jeu aussi.

## Après la fusion de `main` (2026-12-24)

`main` avait ajouté en parallèle l'enregistrement des schémas par les plugins (`PluginContext.Assets`, `HostAssetRegistry`, ADR-0406) : c'est la seule voie gardée, la nôtre (`PluginContext.TypedDataSchemas`, `EngineRuntimeContext.TypedDataSchemas`) est retirée. L'ADR-0481 est remplacée par l'ADR-0406. Ce changement est à archiver sans synchroniser son delta. Une différence : un document gardé pendant un rechargement des scripts conserve l'ancien type, il faut le relâcher et le reprendre.
