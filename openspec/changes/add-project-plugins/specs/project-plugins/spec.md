## ADDED Requirements

### Requirement: Déclaration des plugins dans le projet

Le fichier projet SHALL accepter une clé facultative `Plugins`, liste ordonnée d'objets `Path` (relatif au dossier du projet) et `Enabled` (vrai par défaut). Une clé absente SHALL donner une liste vide, jamais celle du projet précédent.

Source du format actuel : `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs`

#### Scenario: Projet suivant sans plugin

- **WHEN** un projet sans clé `Plugins` est ouvert, ou créé, après un projet qui en déclare
- **THEN** sa liste de plugins est vide

### Requirement: Enregistrement de la liste des plugins

L'enregistrement du projet SHALL conserver la liste et son ordre. Il SHALL n'écrire `Plugins` que si la liste n'est pas vide, et `Enabled` que s'il vaut faux.

#### Scenario: Aller-retour

- **WHEN** un projet qui déclare deux plugins, dont un désactivé, est chargé puis enregistré
- **THEN** les deux entrées sont réécrites dans le même ordre, avec `Enabled` présent sur la seule entrée désactivée

### Requirement: Compatibilité des projets à une seule DLL

Un projet sans plugin activé SHALL être chargé comme avant ce changement : même chargeur, même choix de la première implémentation d'`IPlugin`, mêmes messages et mêmes exceptions. Son fichier SHALL être réécrit sans nouvelle clé.

Source : `CasaEngine/Engine/Plugins/AssemblyManager.cs`

#### Scenario: Projet existant

- **WHEN** un projet qui ne porte que `GameplayDllName` est ouvert par le launcher ou par l'éditeur
- **THEN** sa DLL est chargée et initialisée par le chemin existant, et le gestionnaire de plugins ne charge rien

#### Scenario: DLL de gameplay avec des plugins

- **WHEN** un projet déclare un plugin activé et un `GameplayDllName`
- **THEN** la DLL de gameplay est chargée après les plugins, dans le même contexte, et peut utiliser leurs types

### Requirement: Manifeste de plugin

Un plugin SHALL être décrit par un fichier JSON `.casaplugin` avec `FormatVersion` 1, `Id`, et au moins un module parmi `Runtime` et `Editor`. `DisplayName`, `Dependencies` et le `Csproj` d'un module SHALL être facultatifs. Le chemin `Assembly` SHALL être relatif au manifeste et rester dans le dossier du plugin. Les dossiers des deux assemblies MUST être distincts et non imbriqués. Une erreur de manifeste SHALL citer le fichier et le champ.

#### Scenario: Plugin à une seule partie

- **WHEN** un manifeste ne déclare que `Runtime`, ou que `Editor`
- **THEN** il est valide

#### Scenario: Chemin hors du plugin

- **WHEN** `Assembly` vaut `../Other/Other.dll`
- **THEN** le manifeste est refusé avec une erreur qui cite le fichier et le champ

#### Scenario: Version inconnue

- **WHEN** `FormatVersion` vaut 2
- **THEN** le manifeste est refusé avec la version lue et la version prise en charge

### Requirement: Ordre de chargement et dépendances

Les plugins SHALL être chargés et initialisés après leurs dépendances. À égalité, l'ordre du projet SHALL décider. Une dépendance absente, désactivée ou en échec MUST faire échouer le plugin qui la déclare. Un cycle MUST faire échouer tous ses membres. Un module qui référence un module d'un plugin non déclaré dans `Dependencies` MUST échouer.

#### Scenario: Dépendance listée après

- **WHEN** le projet liste A puis B, et que A dépend de B
- **THEN** B est initialisé avant A

#### Scenario: Cycle

- **WHEN** A dépend de B et B dépend de A
- **THEN** les deux échouent, l'erreur écrit le cycle, et un plugin C indépendant est chargé

### Requirement: Identité unique des types

Tous les modules d'un projet, runtime et éditeur, SHALL être chargés dans un seul contexte. Un assembly fourni par l'hôte SHALL toujours être celui de l'hôte, même si une copie se trouve à côté du plugin. Un type d'un module runtime SHALL être le même type pour tous les plugins, la DLL de gameplay et les modules éditeur.

#### Scenario: Type partagé entre plugins

- **WHEN** un plugin crée un objet d'une classe définie par sa dépendance et le lui passe
- **THEN** la conversion vers cette classe réussit

#### Scenario: Copie du moteur à côté du plugin

- **WHEN** le dossier d'un module contient une copie de `CasaEngine.dll` ou d'un assembly de l'hôte pas encore chargé
- **THEN** la copie n'est pas chargée, et les types du module dérivent de ceux de l'hôte

#### Scenario: Dépendance privée trop ancienne

- **WHEN** un second plugin demande une version supérieure à celle déjà chargée d'une dépendance privée
- **THEN** ce second plugin échoue, avec les deux versions dans l'erreur

### Requirement: Isolation des échecs

L'échec d'un plugin SHALL être rapporté avec son identifiant, l'étape et la cause. Il MUST ne laisser aucun type ni enregistrement actif, et MUST ne pas empêcher l'essai des plugins qui n'en dépendent pas. Dans un jeu lancé hors de l'éditeur, le chargement SHALL ensuite s'arrêter par une exception qui liste tous les échecs. Dans l'éditeur, le projet SHALL s'ouvrir.

#### Scenario: Exception à l'initialisation dans l'éditeur

- **WHEN** l'`Initialize` d'un plugin lève une exception après un enregistrement
- **THEN** cet enregistrement est défait, les autres plugins sont chargés et le projet s'ouvre

#### Scenario: Échec dans le launcher

- **WHEN** deux plugins activés échouent au lancement du jeu
- **THEN** le jeu ne démarre pas et l'exception liste les deux échecs

#### Scenario: Dépendance de DLL manquante

- **WHEN** les types d'un module ne peuvent pas tous être chargés
- **THEN** le plugin échoue avant d'être enregistré, et les composants des autres assemblies se résolvent encore

#### Scenario: Monde d'un plugin en échec

- **WHEN** l'éditeur ouvre puis enregistre un monde qui contient des composants d'un plugin en échec
- **THEN** ces composants sont conservés sans perte

### Requirement: Arrêt et enregistrements

Un plugin SHALL pouvoir confier au moteur ce qui doit être défait à son arrêt. L'arrêt SHALL suivre l'ordre inverse du chargement : `Shutdown` si le plugin l'implémente, puis ses enregistrements en ordre inverse, chacun une seule fois. Une exception pendant l'arrêt SHALL être journalisée et MUST ne pas interrompre les suivants.

#### Scenario: Ordre d'arrêt

- **WHEN** A dépend de B et que les plugins sont arrêtés
- **THEN** A est arrêté avant B

#### Scenario: Sortie du jeu

- **WHEN** le jeu se ferme
- **THEN** chaque plugin est arrêté une seule fois, après l'instance de jeu et avant la libération du contenu

#### Scenario: Abonnement non répété

- **WHEN** un plugin confie un abonnement à un événement statique, puis est rechargé
- **THEN** l'événement appelle une seule fois le nouveau code, et jamais l'ancien

### Requirement: Schémas typés et loaders d'un plugin

Un module runtime SHALL pouvoir déclarer des schémas de données typées et des loaders d'assets pendant son initialisation, dans le jeu comme dans l'éditeur hors de Play. Une déclaration faite trop tôt SHALL être appliquée avant la première lecture d'un asset. Une clé déjà prise par le moteur ou par un autre plugin MUST faire échouer le plugin.

Source : `CasaEngine/Framework/Assets/AssetContentManager.cs`

#### Scenario: Déclaration avant le gestionnaire

- **WHEN** le launcher initialise un plugin qui déclare un schéma, avant l'inscription des loaders du moteur
- **THEN** le premier monde peut lire un document de ce schéma

#### Scenario: Éditeur hors de Play

- **WHEN** l'éditeur ouvre un projet dont un plugin déclare un schéma, sans lancer Play
- **THEN** un document de ce schéma peut être lu

#### Scenario: Clé déjà prise

- **WHEN** deux plugins déclarent le même schéma dans la même version
- **THEN** le second échoue, et l'erreur nomme le schéma et le premier plugin

### Requirement: Inscription directe par un hôte

Un hôte qui ne charge pas le plugin SHALL pouvoir appeler la même fonction d'inscription, sur le gestionnaire de contenu de son choix, avant ou après l'inscription des loaders du moteur. Les mêmes refus SHALL s'appliquer. Inscrire la même clé par le plugin et par l'hôte MUST être une erreur qui nomme la clé.

#### Scenario: Exécutable sans plugin chargé

- **WHEN** un exécutable référence l'assembly du jeu, ne charge aucun plugin et appelle sa fonction d'inscription
- **THEN** il lit les mêmes documents qu'un hôte à plugins

#### Scenario: Les deux chemins à la fois

- **WHEN** l'hôte a inscrit un schéma, et qu'un plugin déclare le même
- **THEN** une erreur nomme le schéma, et l'inscription n'est pas remplacée en silence

### Requirement: Retrait des schémas typés et des loaders

À l'arrêt d'un plugin, l'hôte SHALL retirer ses schémas, ses loaders et les assets en cache qui en dépendent, sans action du plugin. Il MUST le faire avant le déchargement de l'ancien code. Un asset encore tenu SHALL être retiré du cache avec un avertissement qui le nomme, sans être libéré. Une ancienne prise rendue ensuite MUST ne pas changer le compte du nouvel asset. La règle SHALL valoir aussi pour un projet à `GameplayDllName` seul.

#### Scenario: Deux rechargements de suite

- **WHEN** un document a été lu puis rendu, et que les scripts sont rechargés deux fois
- **THEN** la même inscription réussit chaque fois, le document est relu avec le nouveau type et l'ancien contexte est déchargé

#### Scenario: Document encore tenu

- **WHEN** un document est encore tenu au moment du rechargement
- **THEN** un avertissement nomme le plugin et l'asset, et la lecture suivante donne le nouveau type

#### Scenario: Initialisation en échec

- **WHEN** un plugin déclare un schéma puis lève une exception dans `Initialize`
- **THEN** le schéma n'est plus inscrit

### Requirement: Compilation de tous les modules

`Build Scripts`, et Play quand une source a changé, SHALL compiler tous les modules qui déclarent un `Csproj`, runtime avant éditeur et dans l'ordre des dépendances, ainsi que `GameplayCsprojName`. Les binaires du projet MUST n'être remplacés qu'après le succès de toutes les compilations.

#### Scenario: Une compilation échoue

- **WHEN** le second de trois modules ne compile pas
- **THEN** les erreurs citent ce module, aucun binaire du projet ne change et les plugins chargés restent actifs

#### Scenario: Module sans projet C#

- **WHEN** un module ne déclare pas de `Csproj`
- **THEN** sa DLL est utilisée telle quelle

### Requirement: Refus de recharger des modifications non enregistrées

L'éditeur SHALL refuser de recharger les plugins tant qu'un document ouvert par un plugin, ou un asset partagé modifié par une poignée de viewport, n'est pas enregistré. Le message SHALL nommer chaque élément. Le refus MUST précéder toute compilation et tout déchargement.

#### Scenario: Document de plugin modifié

- **WHEN** un document ouvert par un plugin est modifié et que l'auteur lance `Build Scripts`
- **THEN** rien n'est compilé ni déchargé, et un message nomme le document à enregistrer

#### Scenario: Asset partagé modifié dans le viewport

- **WHEN** une poignée a modifié un asset partagé non enregistré, et que l'auteur lance `Build Scripts`, ou Play avec des sources modifiées
- **THEN** rien n'est compilé ni déchargé, et un message nomme l'asset

#### Scenario: Asset enregistré ou annulé

- **WHEN** le projet est enregistré, ou la modification annulée jusqu'au contenu d'origine
- **THEN** le rechargement est accepté

### Requirement: Ordre au départ de Play

Au départ de Play, l'éditeur SHALL, dans cet ordre : abandonner le geste de poignée en cours, recharger les scripts si leurs sources ont changé, copier le monde, puis démarrer la session. Un module remplacé sur le disque depuis son chargement SHALL compter comme une source changée. Un rechargement refusé ou en échec MUST annuler le départ, de même qu'un plugin qui ne tourne pas, avec un message qui le nomme.

#### Scenario: Geste en cours et sources modifiées

- **WHEN** Play est lancé pendant un geste de poignée, avec des sources modifiées
- **THEN** la copie du monde ne contient pas le geste abandonné, et ses composants sont du nouveau type

#### Scenario: Module remplacé hors de l'éditeur

- **WHEN** un IDE a compilé un module pendant que le projet est ouvert, et que Play est lancé
- **THEN** les plugins sont rechargés avant la session

#### Scenario: Plugin en échec

- **WHEN** l'initialisation d'un plugin a échoué au rechargement, et que Play est lancé sans modification des sources
- **THEN** la session ne démarre pas et un message nomme le plugin et la cause

### Requirement: Rechargement dans l'éditeur

Après une compilation réussie, l'éditeur SHALL arrêter et recharger tous les plugins ensemble, SHALL conserver le contenu du monde ouvert et SHALL vider les historiques d'annulation. Il SHALL refuser l'opération pendant Play. Un déchargement incomplet SHALL donner un avertissement sans bloquer l'éditeur.

#### Scenario: Valeur conservée

- **WHEN** un monde non enregistré contient un composant de plugin dont une propriété sérialisée vaut 3, et que les plugins sont rechargés
- **THEN** le composant est du nouveau type et la propriété vaut 3

#### Scenario: Le nouveau code n'ouvre pas le monde

- **WHEN** le nouveau code lève une exception pendant l'ouverture du monde modifié
- **THEN** un monde vide est montré avec l'erreur, le contenu et ses modifications sont gardés, l'enregistrement écrit ce contenu et le prochain rechargement réussi le rouvre

#### Scenario: Un monde ne s'ouvre pas au démarrage ou depuis le Content Browser

- **WHEN** le code du projet lève une exception pendant l'ouverture d'un monde, sans rechargement
- **THEN** l'éditeur reste ouvert sur un monde vide avec l'erreur, le fichier n'est pas modifié, un contenu déjà gardé le reste, et le prochain rechargement réussi ouvre le monde qui attend

#### Scenario: La compilation ne peut pas être lancée

- **WHEN** `Build Scripts` ne peut pas lancer la compilation, par exemple parce que `dotnet` est introuvable
- **THEN** un message donne la raison, et les plugins et le monde continuent sans changement

#### Scenario: Le monde ne peut pas être copié

- **WHEN** la copie du monde échoue avant l'arrêt des plugins
- **THEN** le rechargement est refusé avec la raison et les plugins chargés continuent

#### Scenario: Binaires remplaçables

- **WHEN** un projet à plugins est ouvert dans l'éditeur
- **THEN** les DLL de ses plugins sur le disque peuvent être remplacées

### Requirement: Partie éditeur absente du jeu livré

Le runtime MUST ne jamais charger ni exiger un module éditeur. L'éditeur SHALL refuser un module runtime qui référence `CasaEngine.Editor`, `CasaEngine.Editor.Extensibility`, `CasaEngine.EditorServices` ou un module éditeur.

#### Scenario: Binaires éditeur supprimés

- **WHEN** un jeu est lancé par le launcher alors que les dossiers des modules éditeur sont absents
- **THEN** il démarre sans erreur ni avertissement à leur sujet

#### Scenario: Dépendance inversée

- **WHEN** un module runtime référence son module éditeur
- **THEN** l'éditeur refuse le plugin et nomme la référence interdite
