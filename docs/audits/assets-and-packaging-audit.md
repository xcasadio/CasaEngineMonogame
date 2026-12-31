# Assets et empaquetage : audit et choix pour CasaEngine

- Date : 2026-12-31
- Commit lu : `533b96177`
- Objet : dire où en sont les assets pour l'éditeur, pour le jeu et pour une future version publiée ; dire quels formats garder, convertir ou changer ; proposer un ordre de travail. Aucun code ni format n'est modifié. L'auteur décide ensuite.
- Méthode : lecture du code, des ADR et des guides ; documentations officielles d'Unreal, Unity, Godot, MonoGame et .NET (annexe A) ; un programme de mesure jetable, hors du dépôt ; comptage en lecture seule de quatre projets de jeu réels, appelés ici Projet A à D. Aucune suite de tests lancée, éditeur non ouvert.
- Lecture : **[lu]** vient du code, **[mesuré]** d'une exécution (section 9), **[doc]** d'une documentation officielle, **[estimé]** d'un calcul à partir de mesures, **[hypothèse]** n'est pas prouvé.
- Un « asset » est ici tout fichier de contenu du projet. « Convertir pour le jeu » veut dire fabriquer, à partir du fichier d'édition, un second fichier que le jeu lit plus vite. Le fichier d'édition ne change pas.

## 1. Réponses courtes

1. **Garder les fichiers actuels pour l'édition.** Le JSON et le PNG sont lisibles, réparables et suivis par git. Ce choix est aussi celui de Godot pour ses scènes et d'Unity pour ses sources.
2. **Convertir certains fichiers pour le jeu publié**, dans un dossier jetable que l'on peut toujours refaire. C'est l'idée commune à Unreal, Unity et Godot, sans leur lourdeur.
3. **Le plus gros gain de taille est le son, pas la texture.** Dans le Projet A, les WAV font 1 310 Mo sur 1 870. Le moteur sait déjà lire l'Ogg en flux.
4. **Textures : ne jamais compresser avec perte les sprites et le pixel art.** Même BC7, le meilleur format essayé, change un tiers des pixels de nos planches. La compression BC1/BC3 convient aux couleurs des modèles 3D : 4 à 8 fois moins de données en mémoire vidéo. Le MonoGame du dépôt n'offre ni BC4, ni BC5, ni BC7.
5. **Le démarrage dépend surtout du moteur.** Un projet presque vide met 1,1 à 1,3 s à afficher son premier monde. Changer les formats ne réduira donc pas ce temps.
6. **On ne peut pas publier un jeu proprement aujourd'hui.** Aucun outil n'assemble le jeu et le projet, et des polices de Microsoft sont incluses sans licence trouvée dans le dépôt. Ce sont les premiers points à traiter.

## 2. État actuel (partie A)

### 2.1 Le chemin d'un asset [lu]

1. L'éditeur écrit un fichier par asset, surtout en JSON indenté, par un fichier temporaire puis un remplacement (`CasaEngine.EditorServices/SafeFileWrite.cs`, ADR-0528).
2. Un catalogue unique, `AssetInfos.json`, relie un identifiant, un nom, un fichier et un type (`CasaEngine/Framework/Assets/AssetCatalog.cs`).
3. Le jeu demande un identifiant à `CasaEngine/Framework/Assets/AssetContentManager.cs`, qui cherche le fichier, le lit et garde une seule instance, comptée par des handles.
4. `CollectUnreferenced` libère ce que personne ne tient. Il est appelé au **début** d'un changement de monde (`CasaEngine/Framework/Application/GameManager.cs`, `ChangeWorld`).

Le jeu et l'éditeur lisent donc exactement les mêmes fichiers. Il n'existe aucune étape entre les deux, sauf pour les effets `.fx`.

### 2.2 Règles communes à tous les types [lu]

- **Lecture synchrone, sur le fil du jeu.** Aucun chargeur n'utilise un autre fil. Seuls le flux audio et la préparation du décodeur Ogg en ont un.
- **Fichier absent ou invalide.** `AssetLoader<T>` et la plupart des chargeurs JSON ou audio dédiés écrivent l'erreur au journal et rendent `null` ; `AssetContentManager` lève alors `InvalidOperationException`. Les images, les effets, les polices, les données typées et les maillages de collision laissent passer leur propre exception.
- **Libération.** Au changement de monde suivant, sauf mention contraire. Exceptions : les mondes, entités et cutscenes sont relus à chaque usage (`LoadCopy`) et ne sont pas gardés.

### 2.3 Tableau par type

« Éditeur » désigne `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`, sauf mention contraire. « V » indique si le fichier porte un numéro de version.

| Type | Source | Fichier lu par le jeu | Écrit par | Travail au chargement | En mémoire | V |
|---|---|---|---|---|---|---|
| Image | PNG, JPG, BMP, TGA, GIF | le même fichier | outil externe | décodage complet, envoi à la carte | RGBA 8 bits, un niveau | non |
| `.texture` | une image | JSON : id de l'image et réglages | éditeur | mipmaps calculés sur le processeur si demandés | image propre avec ses niveaux | non |
| Cubemap | DDS | DDS, six faces | outil externe | lecture d'en-tête | DXT1/3/5 ou 24/32 bits, sans mipmap | DDS |
| Sprite | planche PNG | `.sprite`, JSON | éditeur, convertisseurs | analyse JSON | `SpriteData` | non |
| Animation 2D | sprites | `.anim2d`, JSON | éditeur, convertisseurs | analyse JSON | listes de clés | non |
| Tile map | carte Tiled `.tmj` ou éditeur | `.tileMap`, JSON, un nombre par case | éditeur, convertisseurs | analyse JSON, copie de travail par monde | listes d'entiers | non |
| Tile set | image | `.tileset`, JSON | éditeur | analyse JSON | `TileSetData` | non |
| Modèle statique | glTF, FBX à l'import | `.staticModel`, JSON, un objet par sommet | éditeur | analyse JSON, tampons GPU | 32 octets par sommet, index 32 bits | non |
| Modèle à squelette | glTF / GLB | le même fichier, plus `.model` | outil externe | lecture SharpGLTF, décodage d'images | maillages, textures sans mipmap | glTF |
| Squelette, animation 3D | modèle importé | `.skeleton`, `.skeletonAnim`, JSON | éditeur | analyse JSON | os et clés | non |
| Profil de reciblage | éditeur | JSON | éditeur | analyse JSON | objet | non |
| Monde, entité | éditeur | `.world`, `.entity`, JSON | éditeur | relu à chaque chargement ou apparition | objets du monde | non |
| Matériau, environnement | éditeur | JSON | éditeur | analyse JSON, textures liées | objet | non |
| Effet graphique | `.fx`, `.fxh` | `.cfx` dans `.cache/effects` **et** les sources | service d'effets de l'éditeur | SHA-256 de chaque source | `Effect` | oui |
| Particules, effet visuel | éditeur | JSON | éditeur | analyse JSON | objet | oui |
| Son | WAV, Ogg | le même fichier, plus `.sound` | outil externe, éditeur | décodage complet, ou flux pour WAV et Ogg | PCM en `float` | non |
| Mixeur, dialogue | éditeur | JSON | éditeur | analyse JSON | objet | oui |
| Cutscene, piste de caméra | éditeur | JSON | éditeur | analyse JSON, mise à niveau | objet | oui |
| Spline | éditeur | JSON | éditeur | analyse JSON | objet | non |
| Vidéo | convertisseur | `.mdecvideo`, binaire | convertisseur | lue au fil de la lecture | tampons | oui |
| Maillage de collision | OBJ ou convertisseur | `.collisionMesh`, binaire | `CasaEngine.EditorServices/Physics/ObjCollisionMeshImporter.cs` | lecture directe | tableaux | oui (v2, lit v1) |
| Écran | XAML | `.uiscreen` JSON **et** le XAML | éditeur, texte | analyse XAML à l'exécution | arbre MGUI | non |
| Police bitmap | `.fnt` texte et images | le même fichier | outil externe | analyse texte | table de glyphes | non |
| Données typées | éditeur | JSON | éditeur | validation contre le schéma | objet typé | oui (schéma) |
| Touches, démarrage, mode de jeu | éditeur | JSON | éditeur | analyse JSON | objet | non |

Preuves principales :

- images : `CasaEngine/Framework/Assets/Loaders/Texture2DLoader.cs:17` ; cubemap : `CasaEngine/Framework/Assets/Loaders/TextureCubeLoader.cs` ;
- mipmaps : `CasaEngine/Framework/Assets/Textures/Texture.cs:103` ;
- sommets et index : `CasaEngine/Framework/Rendering/Models/StaticModelMesh.cs:339` et `:269` ;
- cases : `CasaEngine/Framework/Assets/TileMap/TileMapLayerData.cs:58` ;
- effets : `CasaEngine/Framework/Assets/Loaders/CompiledEffectCacheFile.cs:48` ;
- sons : `CasaEngine/Framework/Audio/AssetContentManagerAudioClipProvider.cs:22` et `:58` ;
- collision : `CasaEngine/Engine/Physics/CollisionTriangleMeshFormat.cs`. C'est le meilleur modèle interne d'un format binaire : signature, version, ordre des octets fixé, erreurs qui nomment le fichier et le champ.

## 3. L'éditeur (partie B)

| Sujet | Aujourd'hui [lu] | Avis |
|---|---|---|
| Import et réimport | Le réimport n'existe que pour les modèles (`ImportSources.json`, ADR-0513 et ADR-0525). Une image est utilisée telle quelle. | Suffisant : une image n'a pas besoin de réimport tant qu'elle est lue directement. |
| Source gardée | Images et sons : la source est l'asset. Modèles : le chemin et l'empreinte sont notés. | Bien. |
| Identifiants | Un GUID par asset, dans le fichier et dans le catalogue. Un renommage le garde, une copie en reçoit un autre (ADR-0577). | Bon socle, à ne pas toucher. |
| Références par nom | Des composants, l'interface, les cutscenes et des scripts cherchent par nom ou par chemin (section 5.4). Un renommage ne les corrige pas. | À corriger ou au moins à signaler. |
| Dépendances | Aucun index général « qui utilise cet asset ». Supprimer n'avertit pas. | **Manque principal.** Il sert à l'éditeur et à la publication. |
| Catalogue et git | Un seul fichier indenté, non trié, réécrit en entier (`CasaEngine.EditorServices/EditorAssetCatalogService.cs:101`). Deux branches qui ajoutent un asset se gênent. | Trier par identifiant réduit les conflits à peu de frais. |
| Changement extérieur | Un observateur lève un drapeau et relance un parcours (`CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:1033`). Pas d'empreinte. Un monde ouvert ne recharge pas l'image. | À faire quand les fichiers convertis existeront : l'empreinte y est nécessaire. |
| Fichier abîmé | L'écriture protège contre une coupure. Un fichier déjà cassé donne une erreur, sans réparation. Le JSON reste réparable à la main. | Suffisant. |
| Gros projet | Le parcours des dossiers est complet et synchrone (`CasaEngine.Editor/ContentBrowser/Services/FileSystemScanner.cs`). Le Projet A a 24 107 fichiers. | Temps d'ouverture **non mesuré** : il faudrait ouvrir l'éditeur sur ce projet, ce qui était exclu. |

La lecture du catalogue n'est pas un problème : 0,9 ms pour 958 entrées, 18 ms pour 20 000 **[mesuré]**. Le catalogue binaire envisagé auparavant ferait gagner environ 10 ms sur 20 000 entrées. Il ne mérite pas une étape à lui seul.

État des catalogues des samples **[mesuré]** : `Projects/SampleProject` cite 14 fichiers absents de git. Trois projets ont des noms en double (6, 6 et 12), ainsi que `CasaEngine.Demos/Content` (16). Aucun écart de majuscules dans les chemins.

## 4. Le jeu (partie C)

### 4.1 Démarrage

Temps entre le lancement du processus et la fin du chargement du premier monde, trois essais **[mesuré]** :

| Projet | Temps | Lire *tous* ses assets une fois |
|---|---|---|
| `VideoSample`, presque vide | 1,13 à 1,27 s | non mesuré |
| `SampleProject` | 1,42 à 2,06 s | 0,19 s |
| `SkinnedAnimationSample` | 1,43 à 2,17 s | 0,29 s |

Le démarrage des petits projets vient donc surtout du moteur et de .NET. Changer les formats n'y ferait presque rien.

Effet des réglages .NET sur `VideoSample` **[mesuré, trois essais, machine partagée avec d'autres travaux]** :

| Réglage | Temps |
|---|---|
| .NET par défaut | 1,18 à 1,25 s |
| `TieredCompilation` coupé, comme dans `CasaEngine.Launcher/CasaEngine.Launcher.csproj` | 1,55 à 1,93 s |
| Code précompilé (`PublishReadyToRun`) | 0,90 et 0,99 s, plus 1,98 s au tout premier lancement |

**Il faut garder le réglage actuel.** La documentation de MonoGame conseille de couper ces deux options pour un jeu, car le code recompilé pendant la partie crée de petites saccades [M2]. Le prix est ici d'environ 0,5 s au démarrage. Je n'ai pas mesuré les saccades.

### 4.2 Ce que coûte chaque type

Tous les assets du catalogue, lus une fois chacun par leur vrai chargeur, médiane de cinq passes **[mesuré]** :

| Projet | Total | Part des principaux types |
|---|---|---|
| `SampleProject` | 189 ms | PNG 73 %, sprites 15 %, animations 2D 7 %, modèles statiques 3 % |
| `Projects/RPGDemo` | 34 ms | PNG 31 %, animations 2D 30 %, sprites 28 %, tile map 3 % |
| `SkinnedAnimationSample` | 287 ms | GLB 66 %, modèles statiques 14 %, animations 3D 9 %, PNG 4 % |
| `CasaEngine.Demos/Content` | 816 ms | Ogg décodés en entier 43 %, GLB 29 %, PNG 22 % |

Dans `SampleProject`, 10 lectures ont échoué parce que des fichiers manquent. Pour les démos, des tests d'une autre session ont tourné pendant la mesure. Un jeu réel ne lit pas l'Ogg des musiques en entier : il le lit en flux (ADR-0549).

### 4.3 Saccades, mémoire et doublons [lu]

- **Changement de monde.** Tout se fait dans un seul `Update`. L'image reste figée pendant la durée complète.
- **Deux mondes en mémoire.** Le nettoyage a lieu avant de quitter l'ancien monde. Ses assets restent donc jusqu'au changement *suivant*. C'est voulu : ce qui sert aux deux mondes n'est pas relu (ADR-0036). Le prix est un pic de mémoire.
- **Apparition d'une entité.** Chaque apparition relit et réanalyse le fichier (`CasaEngine/Framework/Scene/World/World.cs:479` et `:486`). C'est un accès disque et des allocations en plein jeu.
- **Premier usage.** Une cutscene charge dialogues, images, sons et effets au moment de s'en servir. Un sprite se charge au premier affichage (`CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:703`).
- **Animations.** Un composant prend toutes ses animations dès l'initialisation (même fichier, `:207`).
- **Sons.** Le fournisseur garde les sons jusqu'à la fin du jeu : ils ne sont jamais libérés au changement de monde.
- **Doublon d'image.** Une `.texture` avec mipmaps garde l'image d'origine en plus de la sienne jusqu'au prochain nettoyage. Le nettoyage libère bien un objet, et le pilote a réservé 36 Mo pour une image 2048 × 2048 au lieu d'environ 22 **[mesuré]**.

La durée des saccades en jeu et la mémoire vidéo d'un monde complet **n'ont pas été mesurées**.

## 5. L'empaquetage (partie D)

### 5.1 Ce qui existe

- `CasaEngine.Launcher/Program.cs` lance un projet donné en argument.
- `Tools/publish-launcher.sh` publie ce launcher sans les outils de débogage et le vérifie (ADR-0485, ADR-0504). Il ne prend pas le projet.
- `docs/engine/project-plugins.md` dit quoi retirer d'un plugin, et confirme : « The engine has no packaging tool ».
- Les sauvegardes vont dans le dossier de données de l'utilisateur, sous le nom du projet. C'est déjà correct pour un jeu publié.

### 5.2 Ce que contient une publication aujourd'hui [mesuré]

| Publication du launcher seul | Taille | Fichiers | En ZIP |
|---|---|---|---|
| .NET à installer par le joueur | 88 Mo | 167 | 25 Mo |
| .NET inclus (`win-x64`) | 228 Mo | 602 | 84 Mo |

- 33 Mo sont des bibliothèques natives, surtout pour Android, iOS, macOS et Linux. Publier pour `win-x64` les écarte.
- 32 Mo sont des polices déjà converties, surtout Arial en plusieurs tailles, venues de MGUI.
- Au moins 61 Mo de la version avec .NET inclus sont des bibliothèques de bureau Windows (WPF, Windows Forms). Elles viennent de `UseWindowsForms` dans le launcher et de `UseWPF` dans `MGUI/MGUI.Core/MGUI.Core.csproj`, dont le code de liaison de données de MGUI se sert. Les retirer demande donc un travail dans MGUI, à étudier à part.
- Il faut y ajouter à la main le dossier du projet, sources et fichiers d'édition compris.

### 5.3 Ce qui bloque

| Point | Preuve | Gravité |
|---|---|---|
| **Polices de Microsoft.** `tahoma.ttf` et `tahomabd.ttf` sont dans ce dépôt public et copiées dans chaque jeu. Arial est convertie en images de caractères par MGUI. Aucune licence dans `Licences/`. | `CasaEngine/Framework/Application/CasaEngineGame.cs:782`, `MGUI/MGUI.Core/Content/MGUI.Core.Content.mgcb` | bloquant |
| **Pas d'assemblage** du jeu et du projet, ni choix des fichiers. | 5.1 | bloquant |
| **Double-clic sans effet.** Sans argument, le launcher s'arrête avec le code 1. Son nom et son icône sont ceux du moteur. | `CasaEngine.Launcher/Program.cs:22`, vérifié | bloquant |
| **Dossier protégé.** Le jeu écrit `log.txt` dans le dossier courant. Si c'est interdit, il plante avant la fenêtre. | `CasaEngine/Core/Logging/FileLogger.cs:13`, reproduit | bloquant |
| **Sources des effets.** Le jeu exige les `.fx` et `.fxh` pour comparer leur empreinte, et le dossier `.cache`. Aucun outil sans éditeur ne refait ce cache. | `CasaEngine/Framework/Assets/Loaders/CompiledEffectCacheFile.cs:48` | majeur |
| **.NET à installer**, si l'on ne choisit pas la publication avec .NET inclus. | 5.2 | majeur, réglage |
| **Journal** au niveau le plus bavard, toujours. | `CasaEngine.Launcher/Program.cs:20` | mineur |
| **Chemins absolus.** Un écran en accepte un. Un projet du dépôt en contient un, sans lecteur trouvé dans le code. | `CasaEngine/Framework/UI/MGUI/UIScreenLoader.cs:119`, `Projects/EmptyProject/empty.json:13` | mineur |
| **Chemins de compilation.** Les `.pdb` publiés font apparaître les dossiers du développeur dans un rapport d'erreur. | constaté en reproduisant le plantage | mineur |
| **Majuscules.** La recherche d'un fichier dans le catalogue y est sensible, ainsi qu'au sens des barres. Sans effet constaté sous Windows. | `CasaEngine/Framework/Assets/AssetCatalog.cs` | à retenir pour une autre plateforme |

Je ne suis pas juriste. Pour les polices, le fait est que Tahoma est une police de Microsoft et que je n'ai trouvé aucune autorisation dans le dépôt. Le plus simple est de ne plus en dépendre : JetBrains Mono, sous licence libre OFL, est déjà dans `CasaEngine/Content/Fonts`.

### 5.4 Choisir les assets d'un jeu

On part de racines, puis on suit les identifiants.

- **Racines sûres :** premier monde, premier écran, mode de jeu, plugins, mixeur du projet.
- **Références cachées :** ce qui est cherché par nom. Exemples dans le moteur : `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:740`, `CasaEngine/Framework/Scene/World/World.cs:478`, `CasaEngine/Framework/UI/Backend/MonoGame/Assets/CasaUIAssetProvider.cs:169`. Exemple dans un script : `Projects/CasaEngine.RPGDemo/Scripts/ScriptPlayer.cs:60`.
- **Conséquence :** aucun outil ne peut trouver seul un nom fabriqué par du code. Unity a le même problème et inclut toujours un dossier « Resources » **[doc]**. Il faut donc une liste « toujours inclure », écrite dans le projet.
- **Règle prudente :** au début, publier tous les assets du catalogue et seulement *signaler* ceux qui semblent inutilisés. Retirer automatiquement viendra quand le rapport sera fiable.

À ne jamais publier : les cartes Tiled `.tmj` et textes `.yarn` (114 Mo dans le Projet A), `ImportSources.json`, `.casaeditor`, les sources des plugins et leurs modules d'éditeur, les `.pdb`.

### 5.5 Fichiers séparés ou archive

| Critère | Fichiers séparés | Une archive |
|---|---|---|
| Mise en œuvre | immédiate | demande d'abord une couche d'accès aux fichiers |
| Correctif | remplacer un fichier | ajouter une archive prioritaire |
| Mods | faciles | possibles, avec la même règle de priorité |
| Taille des petits fichiers | perdue en blocs de 4 Ko : 14,0 Mo occupent 19,3 Mo dans `Projects` **[mesuré]** | évitée |
| Ouverture de milliers de fichiers | lente | un seul fichier ouvert |

La couche d'accès manque : les chargeurs, le catalogue, les vidéos, les sons, les effets et les écrans ouvrent chacun leur fichier par son chemin.

Compression sans perte **[mesuré]** : 859 sprites passent de 679 à 243 Ko un par un, et à 49 Ko ensemble. Les modèles statiques en JSON passent de 1 016 à 52 Ko. Les PNG et les Ogg ne gagnent presque rien. Il faut donc grouper les petits fichiers et ne pas recompresser le reste.

### 5.6 Intégrité et protection

- **Intégrité :** une empreinte par fichier détecte un téléchargement abîmé. Utile et simple.
- **Protection :** faible par nature. La clé doit être dans le jeu, donc une personne motivée la trouve. Godot l'écrit pour ses propres fichiers **[doc]**. Une archive décourage la curiosité, rien de plus.
- **Mon avis :** pas de chiffrement. Il compliquerait les correctifs et les mods pour un gain réel presque nul.

## 6. Comparaison (partie E)

| Idée | Unreal | Unity | Godot | Pour CasaEngine |
|---|---|---|---|---|
| Source gardée, résultat refaisable | cache de données dérivées [U1] | dossier `Library`, non versionné [Y1] | `.godot/imported`, ignoré par git [G1] | **À prendre.** C'est l'idée centrale. |
| Réglages d'import à côté de la source | dans le `.uasset` | fichier `.meta` avec GUID [Y2] | fichier `.import` versionné [G1] | **Déjà là en partie :** `.texture` et `.sound` jouent ce rôle. |
| Format d'édition lisible | non, `.uasset` binaire | non vérifié | `.tscn`, texte, converti en binaire [G4] | **Garder** notre JSON. |
| Préparation avant publication | « cook » [U2] | à la construction du jeu | à l'export | **À prendre**, en petit : un outil en ligne de commande. |
| Choix du contenu | Asset Manager : assets primaires, puis leurs références [U3] | scènes et leurs références, plus « Resources » [Y4] | réglages d'export | **À prendre :** racines, références et liste « toujours inclure ». |
| Archive | pak et IoStore [U4] | AssetBundles, blocs LZ4 [Y3] | PCK ou ZIP, correctifs et mods [G2] | **Plus tard**, sur le modèle simple du PCK. |
| Livraison par morceaux, à distance | chunks | Addressables [Y5] | PCK additionnels | **Trop lourd** sans besoin de téléchargement. |
| Cache partagé en équipe | oui [U1] | non vérifié | non vérifié | **Trop lourd** ici. |
| Pixel art | réglage 2D sans mipmap, filtre au plus proche [U5] | compression « None » possible [Y6] | sans perte conseillé, compression vidéo à éviter [G3] | **Même règle.** |

**MonoGame Content Pipeline (`.xnb`, MGCB).** Il produit des textures compressées et des effets prêts à lire [M1]. Il reste adapté aux shaders intégrés au moteur, où il sert déjà. Je le déconseille pour les projets :

- il désigne un contenu par son chemin, alors que le moteur utilise des identifiants ;
- il ne connaît aucun de nos types : il faudrait écrire un importeur et un lecteur pour chacun ;
- l'outil change : à partir de MonoGame 3.8.6, le Content Builder remplace MGCB [M3].

## 7. Les formats, un par un (partie F)

« Garder » : même fichier partout. « Convertir » : fichier d'édition inchangé, second fichier pour le jeu publié.

| Format | Avis | Gain | Coût | Risque | Effet sur les jeux existants |
|---|---|---|---|---|---|
| Image de sprite, d'interface, pixel art | **Garder** PNG ; convertir plus tard en RGBA prêt, sans perte | lecture 13 à 27 fois plus rapide [mesuré] ; mémoire vidéo identique | moyen | faible | aucun |
| Texture de couleur 3D | **Convertir** en BC1 ou BC3 avec mipmaps, au choix de l'auteur du jeu | données 8 ou 4 fois plus petites, lecture 44 à 97 fois plus rapide [mesuré] | moyen | visible sur certains dégradés | aucun sans le réglage |
| Carte de normales | **Garder** RGBA, ajouter les mipmaps | qualité à distance | faible | BC1 et BC3 l'abîment [mesuré] | aucun |
| Cubemap | **Garder** DDS, accepter les mipmaps | qualité des reflets | faible | faible | aucun |
| `.texture` | **Changer** par ajout : usage de l'image et version | rend tout le reste possible | faible | faible, valeur par défaut | aucun fichier à refaire |
| `.sprite`, `.anim2d` | **Convertir** en une table binaire par projet | 859 sprites : 79 ms → 0,7 ms [mesuré] | moyen | moyen : deux lecteurs à tenir d'accord | aucun |
| `.tileMap`, `.tileset` | **Convertir** en binaire | grande carte : 80 → 0,5 ms, 73 → 3 Mo alloués [mesuré] | faible | faible | aucun |
| `.staticModel` | **Convertir** en binaire | 292 → 33 Ko, 7,8 → 0,05 ms hors envoi à la carte [mesuré] | faible | faible | aucun |
| Squelettes, animations 3D | **Convertir** avec les modèles statiques | 26 ms pour 4 fichiers aujourd'hui [mesuré] ; gain non mesuré | moyen | faible | aucun |
| Modèle glTF / GLB | **Garder**, convertir en dernier | 189 ms pour un GLB [mesuré] ; gain non mesuré | élevé | moyen | aucun |
| `.world`, `.entity` | **Garder** le JSON ; garder en mémoire le modèle d'une entité | évite un accès disque par apparition | faible | moyen : bien copier l'état | aucun |
| Matériaux, particules, effets visuels, cutscenes, dialogues, données typées | **Garder** | moins de 4 % du temps chacun dans les samples [mesuré] | – | – | aucun |
| Effets `.fx` | **Convertir** : publier le `.cfx` seul, sans les sources | sources retirées, pas d'empreinte à calculer | faible | faible | aucun |
| Musiques et sons longs | **Remplacer** WAV par Ogg lu en flux | 4 à 4,5 fois plus petit ([mesures](ogg-music-measures.md)) | faible | perte légère ; points de boucle à contrôler | convertisseurs : une étape à ajouter |
| Sons courts | **Garder** WAV | lecture immédiate | – | – | aucun |
| Vidéo `.mdecvideo` | **Garder** : binaire, versionné, lu en flux | – | – | – | aucun |
| `.collisionMesh` | **Garder** : c'est le modèle à suivre | – | – | – | aucun |
| Polices | **Garder** les formats, **remplacer** Tahoma et Arial | publication permise | faible | textes de largeur différente | écrans à revoir |
| Écrans XAML | **Garder** ; valider à la publication | erreurs trouvées avant le joueur | faible | faible | aucun |
| Catalogue | **Garder** le JSON, le **trier** ; le binaire vient avec l'archive | moins de conflits git ; environ 10 ms à 20 000 entrées [mesuré] | faible | faible | un gros diff, une fois |

### 7.1 Textures : ce que lit vraiment MonoGame 3.8.5.1

- La liste `SurfaceFormat` contient DXT1, DXT3 et DXT5, avec leurs variantes sRGB. Ce sont BC1, BC2 et BC3. Elle ne contient **ni BC4, ni BC5, ni BC7** **[mesuré]**.
- Ces formats se créent sur la machine de mesure. ETC2, ASTC et PVRTC y sont refusés.
- La documentation demande des dimensions multiples de 4 [M4]. Une texture DXT5 de 30 × 30 a pourtant été acceptée ici : ne pas s'y fier.
- Avoir BC7 demanderait de modifier MonoGame ou d'appeler OpenGL directement. Le gain ne le justifie pas aujourd'hui.

**Conteneur.** Je conseille DDS pour les textures BC : le moteur en lit déjà un pour les cubemaps, et le format porte les mipmaps. KTX2 apporte surtout une compression Zstandard par niveau [K1], donc une dépendance de plus. Un format propre n'est utile que pour l'archive.

**sRGB et alpha.** Le moteur convertit les couleurs dans les shaders et dessine les sprites en alpha non prémultiplié (`CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:743`). Changer l'un ou l'autre modifierait l'image de tous les jeux. À ne pas mêler à ce chantier. Les mipmaps calculés d'avance devront tenir compte de l'alpha, sinon les bords transparents se teintent.

**Atlas.** Les sprites sont déjà des rectangles dans des planches. Fusionner des planches n'est utile que si le nombre de dessins devient un problème mesuré.

### 7.2 Qualité de la compression [mesuré]

Une valeur PSNR plus haute est meilleure. « Pire écart » est l'écart maximal d'une couleur, sur 255.

| Image | Format | PSNR | Pire écart | Pixels changés |
|---|---|---|---|---|
| Planche de personnage, 23 512 couleurs | BC3 | 32,7 dB | 240 | 36 % |
| | BC7 | 36,4 dB | 132 | 35 % |
| Tuiles, 152 couleurs | BC3 | 30,9 dB | 247 | 36 % |
| | BC7 | 36,4 dB | 183 | 34 % |
| Texture de visage 3D | BC1 | 43,5 dB | 27 | 99 % |
| Texture de veste 3D | BC1 | 42,6 dB | 65 | 98 % |
| Carte de normales 3D | BC3 | 28,1 dB | 135 | 99 % |

Sur la 3D, presque tous les pixels changent, mais de peu. Sur les sprites, un tiers des pixels changent et certains beaucoup. BC1 seul détruit la transparence des sprites. Ces chiffres dépendent aussi de l'encodeur essayé, et je n'ai pas jugé les images à l'œil.

### 7.3 Échelle réelle des projets [mesuré, comptage]

| Projet | Fichiers | Taille | Ce qui pèse le plus | Images : RGBA → BC3 → BC1 |
|---|---|---|---|---|
| A | 24 107 | 1 870 Mo | WAV 1 310, tile maps 198, animations 2D 117, sources Tiled 110 | 568 → 142 → 71 Mo |
| B | 2 405 | 216 Mo | modèles statiques 77, vidéos 67, WAV 33, PNG 22 | 155 → 39 → 19 Mo |
| C | 1 710 | 206 Mo | WAV 121, vidéos 37, PNG 23 | 162 → 41 → 20 Mo |
| D | 939 | 255 Mo | WAV 67, PNG 66, XNB 59, modèles statiques 28 | 232 → 58 → 29 Mo |
| Samples | 1 933 | 14 Mo | PNG 6 | 31 → 8 → 4 Mo |

La dernière colonne additionne toutes les images du projet. Un jeu ne les charge jamais toutes ensemble : ce n'est pas un gain par monde. Un cinquième projet n'avait pas de contenu généré à compter.

Pour le Projet A **[estimé]** :

- passer tous les WAV en Ogg enlèverait environ 1 000 Mo. C'est une borne haute, car les sons courts devraient rester en WAV ;
- ne pas publier les sources Tiled et Yarn enlèverait 114 Mo ;
- une carte pèse en moyenne 0,4 Mo de JSON, soit environ 6 ms d'analyse. Le gain par changement de carte serait donc réel mais petit.

## 8. Défauts

| N° | Gravité | Défaut | Où |
|---|---|---|---|
| P1 | bloquant pour publier | Polices Microsoft sans licence trouvée | 5.3 |
| P2 | bloquant pour publier | Aucun outil n'assemble un jeu publiable | 5.1 |
| P3 | bloquant pour publier | Le launcher ne sait pas quel projet lancer sans argument | `CasaEngine.Launcher/Program.cs:22` |
| P4 | bloquant pour publier | Plantage si `log.txt` ne peut pas être écrit | `CasaEngine/Core/Logging/FileLogger.cs:13` |
| P5 | majeur | Sources `.fx` et `.cache` exigées par le jeu, sans outil hors éditeur | `CompiledEffectCacheFile.cs:48` |
| P6 | majeur | Aucun index des dépendances : suppression sans avertissement, choix du contenu impossible | section 3 |
| P7 | majeur | Références par nom, non corrigées au renommage, invisibles pour un outil | 5.4 |
| P8 | majeur | Changement de monde figé, sans chargement en arrière-plan | `GameManager.cs`, `ChangeWorld` |
| P9 | majeur | Entité relue du disque à chaque apparition | `World.cs:479`, `:486` |
| P10 | majeur | Pas de version dans les formats les plus nombreux : sprite, animation 2D, tile map, texture, monde, entité, matériau | 2.3 |
| P11 | mineur | Image en double en mémoire vidéo avec les mipmaps | `Texture.cs:103` |
| P12 | mineur | Sons jamais libérés avant la fin du jeu | `AssetContentManagerAudioClipProvider.cs:22` |
| P13 | mineur | Catalogue non trié : conflits git | `EditorAssetCatalogService.cs:101` |
| P14 | mineur | 14 fichiers cités mais absents dans `Projects/SampleProject` | `Projects/SampleProject/AssetInfos.json` |
| P15 | mineur | Noms en double dans des catalogues : une recherche par nom n'en trouve qu'un | section 3 |
| P16 | mineur | Chemin absolu personnel dans un fichier de projet | `Projects/EmptyProject/empty.json:13` |

D'autres défauts des assets, déjà connus, sont dans [la revue des assets](retrodoc-review-assets.md) et ne sont pas recomptés.

## 9. Mesures : conditions

- Windows 11, 24 fils d'exécution, carte AMD Radeon RX 9060 XT, OpenGL, .NET 9.0.23, compilation Release, sans débogueur.
- **Fichiers déjà dans le cache disque de Windows.** Aucun chiffre n'est un démarrage à froid. Sur un disque lent, l'écart en faveur d'un fichier unique serait plus grand **[hypothèse]**.
- Un passage de chauffe, puis médiane de 9 essais (petits fichiers, géométrie) ou de 15 (catalogue, textures). Les temps de texture attendent la fin du travail de la carte (`glFinish`).
- D'autres sessions travaillaient sur la machine. Le programme attendait la fin des tests avant de partir et signalait un test commencé pendant la mesure. C'est arrivé pour les tailles en mémoire vidéo, la qualité, les démos et une partie des démarrages. Seuls les temps peuvent en souffrir.

| Mesure | Aujourd'hui | Prêt à lire |
|---|---|---|
| 859 `.sprite` | 79 ms, 24 Mo alloués | une table binaire : 0,7 ms, 0,9 Mo |
| dont ouverture et lecture seules | 26 ms | – |
| dont analyse JSON seule | 12 ms | – |
| les mêmes dans **un seul fichier JSON** | 11 ms, 15 Mo alloués | – |
| 329 `.anim2d` | 24 ms, 16 Mo alloués | non mesuré |
| Catalogue de 958 entrées | 0,9 ms | 0,24 ms |
| Catalogue de 20 000 entrées | 18 ms | 7,7 ms |
| Modèle statique, 625 sommets | 7,8 ms, 5 Mo alloués | 0,05 ms |
| Tile map fabriquée, 256 × 256 × 6 | 80 ms, 73 Mo alloués | 0,5 ms, 3 Mo |

Le chargeur complet des sprites coûte plus que la somme lecture plus analyse. Je n'ai pas cherché pourquoi. Réunir les fichiers apporte à lui seul l'essentiel du gain ; le binaire ajoute le reste.

| Texture, temps de chargement | PNG | PNG + mipmaps calculés | RGBA prêt | BC3 prêt | BC1 prêt |
|---|---|---|---|---|---|
| 1024 × 1024 | 26,9 ms | 33,0 ms | 2,0 ms | 0,6 ms | 0,4 ms |
| 2048 × 2048 | 115,1 ms | 133,0 ms | 4,2 ms | 2,0 ms | 1,2 ms |
| 2671 × 1824 | 83,2 ms | 102,5 ms | 4,8 ms | – | – |

| Mémoire vidéo, 2048 × 2048 | Données exactes (OpenGL) | Réservé par le pilote |
|---|---|---|
| RGBA | 16 Mo | 16 Mo |
| RGBA + mipmaps | 21,3 Mo | 22 Mo |
| BC3 | 4 Mo | 4 Mo |
| BC3 + mipmaps | 5,3 Mo | 6 Mo |
| BC1 | 2 Mo | 4 Mo |
| BC1 + mipmaps | 2,7 Mo | 4 Mo |

Le pilote réserve par blocs. Sur cette carte, BC1 ne gagne donc pas toujours la moitié par rapport à BC3. En 1024 × 1024 : RGBA 4 Mo, BC3 1,3 Mo, BC1 0,6 Mo réservés.

Les fichiers BC de ces mesures contiennent des données au hasard : cela ne change ni leur taille ni leur envoi. La qualité a été mesurée à part, avec BCnEncoder.Net 2.1.0, sur un carré de 512 pixels au plus.

## 10. Proposition (partie G)

### 10.1 Trois options

| | 1. Copier et publier | 2. Convertir pour le jeu | 3. Tout en binaire |
|---|---|---|---|
| Principe | un outil assemble le launcher et les fichiers actuels | l'option 1, plus un dossier refaisable de fichiers convertis | l'éditeur écrit directement du binaire |
| Édition | inchangée | inchangée | fichiers illisibles, git inutilisable pour fusionner |
| Vitesse du jeu | inchangée | bonne | bonne |
| Coût | faible | moyen, par étapes | élevé, avec migration de tous les jeux |
| Risque | faible | deux lecteurs par type converti | perte de données lors des migrations |

**Je conseille l'option 2, en commençant par l'option 1**, qui en est la première étape. L'option 3 est à écarter.

### 10.2 Étapes, chacune utile seule

| Ordre | Étape | Ce qu'on y gagne | Taille |
|---|---|---|---|
| 1 | Lever les blocages : polices, journal, projet trouvé à côté de l'exécutable, effets sans sources | un jeu que l'on a le droit de publier et qui démarre | petite |
| 2 | Outil `publish-game` : launcher avec .NET inclus et projet nettoyé dans un dossier | un premier jeu publiable | moyenne |
| 3 | Liste des dépendances : contrôle des fichiers absents, des noms en double et des assets inutilisés ; avertissement à la suppression | moins d'erreurs, en édition aussi | moyenne |
| 4 | Musiques en Ogg dans les convertisseurs des jeux | jusqu'à 1 Go sur le Projet A [estimé] | petite, hors moteur |
| 5 | Modèle d'entité gardé en mémoire ; sons libérés par monde ; image en double supprimée | moins de saccades et de mémoire | petite |
| 6 | Couche unique d'accès aux fichiers, puis fichiers convertis : modèles statiques, tile maps, tables de sprites et d'animations | chargements plus rapides, beaucoup moins d'allocations | grande |
| 7 | Usage dans `.texture`, puis mipmaps calculés d'avance et BC1/BC3 pour la 3D | mémoire vidéo divisée par 4 environ sur ces images | moyenne |
| 8 | Chargement en arrière-plan pendant un écran d'attente | plus d'image figée | grande |
| 9 | Archive simple avec priorité entre archives | correctifs, mods, milliers de fichiers évités | moyenne |

L'étape 6 crée la seconde lecture de chaque type. Elle doit donc venir avec un test qui compare, champ par champ, l'objet lu du JSON et l'objet lu du binaire. Avant l'étape 8, il faut séparer la lecture, possible sur un autre fil, de l'envoi à la carte graphique, qui reste sur le fil du jeu.

### 10.3 À ne pas faire

- Compresser avec perte par défaut, ou compresser les sprites.
- Prendre `.xnb` comme format des projets.
- Copier le cache partagé d'Unreal, IoStore ou Addressables.
- Chiffrer les assets.
- Convertir les formats qui ne coûtent rien : matériaux, dialogues, cutscenes, données typées.
- Retirer automatiquement un asset jugé inutilisé.
- Activer `TieredCompilation` ou `PublishReadyToRun` dans le launcher (section 4.1).
- Réduire l'exécutable par *trimming* : cela casse le code qui utilise la réflexion [N1], ce que font les scripts et les plugins chargés dynamiquement.

### 10.4 À décider maintenant ou plus tard

- **Maintenant**, car chaque nouveau jeu augmente le coût : la règle « une référence est un identifiant, pas un nom » ; un numéro de version dans tout format nouveau ou modifié ; le champ d'usage de `.texture` ; la liste « toujours inclure ».
- **Plus tard**, sans perte : archive, correctifs, mods, BC7, autres plateformes.

## 11. Questions pour l'auteur

1. **Option 2, en commençant par un dossier publié simple ?** Conseil : oui.
2. **Remplacer Tahoma et Arial par une police libre, même si la largeur des textes change ?** Conseil : oui, avant toute publication. JetBrains Mono est disponible, mais sa largeur est fixe ; une police libre à largeur variable serait plus proche.
3. **Publier avec .NET inclus ?** Conseil : oui. Le jeu est plus gros (84 Mo en ZIP au lieu de 25), mais le joueur n'installe rien.
4. **Compression BC pour la 3D seulement, et seulement si l'asset le demande ?** Conseil : oui, jamais par défaut.
5. **Musiques en Ogg dans les jeux existants ?** Conseil : oui pour les musiques et sons longs, WAV pour les sons courts.
6. **Interdire peu à peu les références par nom ?** Conseil : d'abord un avertissement dans l'éditeur et l'outil de publication, sans rien casser.
7. **Les mods sont-ils souhaités ?** Conseil : ne rien construire maintenant, mais garder des fichiers séparés tant que la réponse n'est pas connue.

## Annexe A. Sources officielles

- U1 : [Unreal, cache de données dérivées](https://dev.epicgames.com/documentation/unreal-engine/using-derived-data-cache-in-unreal-engine)
- U2 : [Unreal, cook et chunks](https://dev.epicgames.com/documentation/en-us/unreal-engine/cooking-content-and-creating-chunks-in-unreal-engine) ; [empaquetage](https://dev.epicgames.com/documentation/unreal-engine/packaging-your-project)
- U3 : [Unreal, Asset Manager et cook](https://dev.epicgames.com/documentation/unreal-engine/cplusplus-cooking-development-reference)
- U4 : [Unreal, réglages IoStore et chiffrement](https://dev.epicgames.com/documentation/en-us/unreal-engine/project-section-of-the-unreal-engine-project-settings)
- U5 : [Unreal, import Paper 2D](https://dev.epicgames.com/documentation/en-us/unreal-engine/paper2d-import-settings-in-the-unreal-engine-project-settings)
- Y1 : [Unity, contenu de l'Asset Database](https://docs.unity3d.com/Manual/asset-database-contents.html)
- Y2 : [Unity, fichiers `.meta`](https://docs.unity3d.com/Manual/AssetMetadata.html)
- Y3 : [Unity, compression des AssetBundles](https://docs.unity3d.com/6000.3/Documentation/Manual/assetbundles-compression-format.html)
- Y4 : [Unity, réduire la taille du jeu](https://docs.unity3d.com/6000.4/Documentation/Manual/ReducingFilesize.html)
- Y5 : [Unity, Addressables](https://docs.unity3d.com/Packages/com.unity.addressables@2.3/manual/ContentPackingAndLoadingSchema.html)
- Y6 : [Unity, réglages d'un Sprite Atlas](https://docs.unity3d.com/6000.0/Documentation/Manual/sprite/atlas/sprite-atlas-reference.html)
- G1 : [Godot, import](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/import_process.html)
- G2 : [Godot, PCK, correctifs et mods](https://docs.godotengine.org/en/stable/tutorials/export/exporting_pcks.html)
- G3 : [Godot, import des images](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/importing_images.html)
- G4 : [Godot, format TSCN](https://docs.godotengine.org/en/4.4/contributing/development/file_formats/tscn.html)
- G5 : [Godot, clé de chiffrement](https://docs.godotengine.org/en/stable/engine_details/development/compiling/compiling_with_script_encryption_key.html) (section 5.6)
- M1 : [MonoGame, rôle du Content Pipeline](https://docs.monogame.net/articles/getting_started/content_pipeline/why_content_pipeline.html)
- M2 : [MonoGame, empaqueter un jeu](https://docs.monogame.net/articles/getting_started/packaging_games.html)
- M3 : [MonoGame, passage de MGCB au Content Builder](https://docs.monogame.net/articles/getting_started/content_pipeline/content_builder/migrating_from_mgcb.html)
- M4 : [MonoGame, `SurfaceFormat`](https://docs.monogame.net/api/Microsoft.Xna.Framework.Graphics.SurfaceFormat.html)
- K1 : [Khronos, KTX 2.0](https://registry.khronos.org/KTX/specs/2.0/ktxspec.v2.html)
- N1 : [.NET, modes de publication](https://learn.microsoft.com/en-us/dotnet/core/deploying/)
- [Microsoft, police Tahoma](https://learn.microsoft.com/en-us/typography/font-list/tahoma) (section 5.3)
