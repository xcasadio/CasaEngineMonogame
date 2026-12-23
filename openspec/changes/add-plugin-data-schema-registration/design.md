# Design

## Context

Motivation et faits : voir `proposal.md`. Ordre de démarrage lu dans le code :

| Hôte | Ordre |
|---|---|
| Launcher | contexte d'exécution → jeu et gestionnaire de contenu (`CasaEngine.Launcher/Program.cs:33`) → `ProjectSettingsHelper.Load` (`CasaEngineGame.cs:540`) → **plugin** → catalogue → chargeurs d'assets → monde |
| Éditeur, premier projet | contexte d'exécution → `ProjectSettingsHelper.Load` → **plugin** → catalogue → création du jeu et du gestionnaire → monde |
| Éditeur, projet suivant | même contexte et même gestionnaire → **nouveau plugin** → catalogue → monde |
| Éditeur, rechargement | monde vidé → ancienne DLL déchargée → **nouveau plugin** ; le gestionnaire et son cache restent |
| Play | nouveau monde dans le même gestionnaire ; le plugin n'est rechargé que si les scripts ont changé |

L'automation de l'éditeur peut charger le projet deux fois (commentaire de `GameEditor.cs`, synchronisation du mixage). Un chargement répété doit donc remplacer, jamais ajouter.

## Goals / Non-Goals

**Goals:** un seul point de déclaration, valable dans tous les hôtes ; remplacement propre au rechargement ; aucune référence vers une ancienne DLL à cause des schémas.

**Non-Goals:** nouveau format, nouvelle interface de plugin, interface d'éditeur, conteneur de services général pour les plugins.

## Decisions

### D1. Le registre appartient à `EngineRuntimeContext`

- `EngineRuntimeContext.TypedDataSchemas` est créé avec le contexte. `Clone` partage la même instance, comme les autres services.
- `AssetContentManager.TypedDataSchemas` rend le registre de son `RuntimeContext`, ou le sien s'il n'en a pas. Sa signature ne change pas.
- Donner un `RuntimeContext` à un gestionnaire dont le registre propre contient déjà des schémas lève une exception. Sans cela, ils disparaîtraient en silence. `CasaEngineGame` pose le contexte dans son constructeur (`CasaEngineGame.cs:198`), avant tout enregistrement.

Pourquoi : c'est le seul objet qui existe avant le plugin dans tous les hôtes et qui suit déjà les données d'un lancement (ADR-0330, D20).

Écartés :
- passer le gestionnaire de contenu au plugin : il n'existe pas encore dans l'éditeur, et il inviterait à charger du contenu avant le catalogue ;
- un registre dans `GameSettings` : état global caché ;
- mémoriser une fonction de déclaration et la rejouer sur chaque gestionnaire : un mécanisme de plus, et elle retiendrait la DLL.

### D2. `PluginContext` gagne une propriété

- `TypedDataSchemas`, jamais `null`.
- Un constructeur à trois paramètres s'ajoute. Celui à deux paramètres reste et crée un registre indépendant.
- `ProjectSettingsHelper.Load` passe le registre de son contexte.
- `AssemblyManager.Load(string)` garde sa signature. Comme ses déclarations n'iraient dans aucun projet, il écrit un avertissement si le plugin en a fait.

Écarté : une nouvelle interface, par exemple `IPluginWithDataSchemas`. `IPluginWithContext` existe pour cet usage.

### D3. Le moteur sait quels schémas viennent du plugin

`AssemblyManager.Load` suit cet ordre :

1. retirer du registre les schémas du plugin précédent ;
2. charger la DLL, ce qui décharge l'ancienne dans l'éditeur ;
3. marquer comme « du plugin » tout enregistrement fait pendant `Initialize` ;
4. si `Initialize` échoue, retirer ces enregistrements et laisser remonter l'erreur.

Le retrait a lieu même si la nouvelle DLL est introuvable. `ProjectSettingsHelper.Load` le fait aussi pour un projet sans DLL, et `EditorProjectAuthoringService.CreateProject` pour un nouveau projet. Ces opérations sont `internal` : un jeu ne voit que `Register`.

Écarté : vider tout le registre, ce qui effacerait les schémas d'un hôte.

Limite : un schéma enregistré plus tard par un script compte comme celui d'un hôte. Il n'est pas retiré, et une seconde déclaration échoue, comme aujourd'hui. La documentation demande de déclarer dans le plugin.

### D4. Le rechargement reçoit le contexte d'exécution

`EditorScriptReloadCoordinator.TryRebuildAndReload` gagne une surcharge avec le contexte ; `GameEditor` l'utilise. Le plugin reçoit ainsi le registre du projet. Les arguments de lancement restent vides dans l'éditeur (ADR-0330, D19).

### D5. Un document retrouve son schéma au moment de la lecture

`TypedDataAsset` garde le registre au lieu du schéma, et le cherche par identifiant et version à chaque `ReadData`. Le document en mémoire n'est alors que du JSON : il survit au rechargement et ne retient aucun type.

- Coût : une recherche dans un dictionnaire, négligeable devant la désérialisation. `ReadData` n'est pas fait pour un appel à chaque image, et sa documentation demande déjà de garder le résultat.
- Écarté : vider le cache des documents au rechargement. Un document encore tenu garderait l'ancien type, et la lecture échouerait avec deux noms de type identiques.
- Conséquence : un contenu qui ne convient plus à la nouvelle classe échoue à la lecture, et non au chargement, pour les documents déjà en mémoire.

### D6. La désérialisation ne doit pas retenir la DLL

La tâche 2.1 mesure d'abord, avec un test de déchargement. Si les options par défaut de `System.Text.Json` retiennent la DLL, chaque schéma garde ses propres options, avec les mêmes réglages et son propre résolveur de types ; elles disparaissent avec lui. `TypedDataAssetSerializer` utilise alors les mêmes options.

Mesuré : les options propres au schéma sont nécessaires, mais la libération est différée. L'ancienne DLL reste en mémoire après le rechargement, puis part à la lecture suivante d'un document. La cause probable est un cache interne de `System.Text.Json`, qui ne retire ses vieilles entrées que lors d'un accès suivant, et seulement si elles n'ont pas servi depuis un court délai (1,5 s suffit dans les mesures).

L'auteur a accepté cette libération différée le 2026-12-23. Avec des rechargements qui se suivent sans pause, une ancienne version au plus reste en mémoire. Écarté : vider ce cache en appelant par réflexion une méthode interne de .NET.

### D7. Exemple : RPGDemo

- Une classe `CharacterSettings` (`MaxSpeed`, en unités par seconde, et `AttackCooldownSeconds`), déclarée par `Plugin.cs`, sous le schéma `rpg-demo.character-settings` version 1.
- Un fichier `.typeddata` dans `Projects/RPGDemo`, inscrit au catalogue, avec les valeurs actuelles : 120 (`Character.cs:139`) et 1 seconde (`Character.cs:299`).
- Le joueur le lit une fois au début du monde. Les ennemis gardent les valeurs par défaut de la classe.

### ADR

Un ADR regroupe D1 à D6, numéro libre au moment de l'écriture, statut `Proposed`. Il cite ADR-0330 et précise la portée d'ADR-0388.

## Risks / Trade-offs

- [La DLL reste retenue par `System.Text.Json`] → D6 : elle part à la lecture suivante d'un document. Le moteur peut donc écrire son avertissement de déchargement au rechargement, puis il continue.
- [Deux gestionnaires liés au même contexte partagent leurs schémas] → c'est voulu : un contexte correspond à un projet. Écrit dans l'ADR, car ADR-0388 parlait d'un registre par gestionnaire.
- [Un jeu garde l'appel dans son script après être passé au plugin] → l'erreur de doublon nomme le schéma. La documentation donne la migration.
- [Le plugin échoue pendant un rechargement] → l'ancienne DLL est déjà déchargée. Les schémas sont vides et la correction suivante repart proprement ; le reste du comportement ne change pas.

## Migration Plan

Aucune migration de fichier. Un jeu déplace son appel `Register` du script vers `Initialize(PluginContext)`. Retour arrière : annuler les commits, aucun fichier de projet n'a changé hors RPGDemo.
