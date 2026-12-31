# État des défauts relevés par la rétrodocumentation

- Date : 2026-12-31
- Commit lu : `c8050e70e` (`origin/main`)
- Objet : répondre à la question de l'auteur : les bugs et les points importants relevés pendant l'écriture de la documentation sont-ils tous traités ?
- Sources : les 34 revues `retrodoc-review-*.md`, le [rapport final](retrodoc-final-report.md), les [doublons](retrodoc-duplicates.md) et les [imitations PSX](retrodoc-psx-imitations.md). Ces fichiers ne sont pas modifiés.
- Méthode : chaque point est recherché dans le code d'aujourd'hui. Une case cochée dans un plan ou un message de commit ne compte pas comme preuve. Quatre sous-agents ont fait la première lecture. Tous les points bloquants et majeurs et tous les points encore ouverts ont été relus une seconde fois, ainsi qu'un échantillon des points mineurs corrigés.
- Portée : lecture seule. Aucun build, aucun test, aucun éditeur, aucune démo n'a été lancé. Rien n'est corrigé ici.

## 1. Réponse courte

**Non, pas tous. Ce qui était grave est traité ; la plupart des petits points ne le sont pas.**

- Les revues donnent 624 fiches. 7 répètent un point d'une autre fiche : il reste **617 points distincts**.
- **200 points sont clos** : 155 corrigés, 31 sans objet parce que le code a été supprimé, 13 tranchés par l'auteur, 1 faux dès le départ.
- **357 points sont toujours présents** et **52 sont corrigés en partie**. S'y ajoutent 6 points traités sur une branche non fusionnée et 2 à regarder à l'écran.
- **Bloquants : 65, aucun n'est resté entier.** 3 gardent un petit reste (S14-D1, S14-D2, S29-D2).
- **Majeurs : 104, aucun n'est resté entier.** 15 gardent un reste.
- Les points toujours présents sont donc 272 mineurs et 85 questions.

« Mineur » est la gravité donnée par les revues. Certains de ces points gênent pourtant vraiment. Les plus importants à mes yeux :

| Point | Ce qui arrive |
|---|---|
| S05-D4 | Un objet statique perd la masse saisie, et la sauvegarde écrit 0. |
| S31-D15 | Dans l'arbre du Content Browser, le clic droit agit sur le dossier ouvert et non sur le dossier cliqué : `Delete` peut viser le mauvais dossier. |
| S28-D7, S28-D8 | Charger ou réinitialiser la disposition fait disparaître les onglets des documents ouverts. |
| S28-D18 | Un fichier de préférences abîmé est remplacé sans copie. |
| S02-D18 | Une entité désactivée est enregistrée sans cette information. |
| S14-D24 | Un personnage déplacé par sa marche animée revient en arrière à chaque tour de boucle. |
| S19-D7, S19-D8 | Une explosion réglée « sans boucle » se répète en jeu ; un émetteur désactivé continue d'émettre. |
| S25-D19 | Un agent dont le déplacement est annulé reste « en chemin », et une cinématique sans délai attend pour toujours. |
| S06-D1 | Sur un walk mesh, un déplacement par root motion peut traverser un mur. |
| S07-D3, S07-D4 | Sans `dotnet` dans le PATH, l'erreur de compilation des scripts n'est pas rattrapée ; chaque compilation laisse une copie sur le disque `C:`. |

## 2. Totaux

| Gravité | corrigé | corrigé en partie | toujours présent | sans objet | décidé par l’auteur | faux dès le départ | sur une branche | à vérifier à l’écran | Total |
|---|---|---|---|---|---|---|---|---|---|
| Bloquant | 44 | 3 | 0 | 17 | 0 | 1 | 0 | 0 | 65 |
| Majeur | 78 | 15 | 0 | 2 | 9 | 0 | 0 | 0 | 104 |
| Mineur | 22 | 28 | 272 | 10 | 0 | 0 | 3 | 0 | 335 |
| Question | 11 | 6 | 85 | 2 | 4 | 0 | 3 | 2 | 113 |
| **Total** | 155 | 52 | 357 | 31 | 13 | 1 | 6 | 2 | **617** |

- Les fiches en double ne sont comptées qu'une fois.
- Le rapport final annonce 623 défauts. La fiche de plus est S06-D11, ajoutée après lui.
- « Sans objet » vient surtout du code d'IA sans appelant, supprimé par choix de l'auteur le 2026-12-25.
- « Corrigé » veut dire que le code lu ne contient plus le défaut. Les points suivants sont corrigés dans le code, mais leur contrôle à l'écran est encore marqué 🧪 dans leur plan : S01-D5, S11-D14, S12-D5, S12-D19, S14-D3, S14-D4, S15-D1, S17-D1, S24-D3, S24-D29, S25-D15, S28-D1, S28-D4, S29-D4, S31-D4, S31-D24.

## 3. Points encore ouverts

Taille du correctif : S, M ou L. Conseil : `corriger`, `laisser`, ou `auteur` quand le comportement voulu n'est écrit nulle part. Le lot renvoie à la partie 7. Conseils : 211 à corriger, 98 à décider, 100 à laisser.

### Bloquant : 3

| N° | État | Endroit | Ce qui se passe | Taille | Conseil | Lot |
|---|---|---|---|---|---|---|
| S14-D1 | en partie | `CasaEngine/Framework/Animations/AnimationController.cs:314` | Graphe et avance pas à pas font avancer les couches. Restent DriveCurrentState et l'absence d'état : pendant une cutscene qui pilote un clip, la couche (respiration) reste figée. Limite écrite dans le guide. | S | auteur |  |
| S14-D2 | en partie | `CasaEngine/Framework/Animations/AnimationController.cs:98` | Le fondu s'arrête bien en pause. IsPlaying dit pourtant toujours vrai pendant un fondu en pause : un script qui l'interroge croit que l'animation joue. Comportement écrit dans le guide. | S | laisser |  |
| S29-D2 | en partie | `CasaEngine/Framework/Scene/World/World.cs:2216` | Le lien vers le fichier .entity est gardé après suppression puis annulation. Reste : l’entité revient en fin de liste, donc l’ordre du fichier monde change. | S | laisser |  |

### Majeur : 15

| N° | État | Endroit | Ce qui se passe | Taille | Conseil | Lot |
|---|---|---|---|---|---|---|
| S02-D5 | en partie | `CasaEngine/Framework/Gameplay/GameplayModeAsset.cs:25` | Corrigé pour monde, entité, composants et réglages. Reste : un mode de jeu sans « mode_class_name » échoue sans nommer le fichier ; « player_index » hors limites est accepté. | S | corriger | F |
| S04-D4 | en partie | `CasaEngine/Framework/Input/PlayerInput.cs:215` | Une seule recherche par lecture, mais chaque lecture crée encore un petit objet. Le plan approuvé garde ButtonState en classe, car c’est un type public. | M | laisser |  |
| S09-D1 | en partie | `CasaEngine/Core/Serialization/JsonHelper.cs:17` | Des lectures qui nomment la clé et l'objet existent, Texture les utilise. Non convertis : SoundAsset, StaticModelNode, TileSetData, formes 3D ; un .sound sans une clé obligatoire échoue encore sans nommer la clé. | M | laisser |  |
| S09-D3 | en partie | `CasaEngine/Framework/Assets/AssetCatalog.cs:156` | Doublons et liste mal formée nomment le fichier. Reste : un id illisible dans AssetInfos.json lève une FormatException qui ne nomme ni le fichier ni l'entrée ; le catalogue reste à moitié rempli. | S | corriger | A |
| S11-D2 | en partie | `CasaEngine/Framework/Rendering/Environment/SettingsBlock.cs:29` | Clé fausse ou bloc de mauvaise forme : avertissement qui nomme la clé. Reste : un NaN pour une densité de l'atmosphère ou un exposant du ciel est accepté et donne un ciel faux. | S | laisser |  |
| S12-D1 | en partie | `CasaEngine/Framework/Materials/Runtime/LitDiffuseMaterial.cs:92` | La recherche de variante n'alloue plus (le nom est retenu). Reste : un maillage à couleurs de sommet, avec une seule lumière, un relief ou un reflet, crée encore une chaîne à chaque dessin. | S | corriger | E |
| S12-D2 | en partie | `CasaEngine/Framework/Rendering/Shaders/ShaderVariantLibrary.cs:305` | Un shader introuvable n'est plus recherché ni journalisé qu'une fois. Reste : un matériau dont l'effet n'a aucun nom de technique attendu écrit un avertissement à chaque dessin. | S | corriger | F |
| S12-D3 | en partie | `CasaEngine/Framework/Materials/Runtime/MaterialRuntimeResolver.cs:34` | L'aperçu passe par un cache et rend ses textures. Reste le repli du résolveur sans cache, jamais atteint dans un jeu ou l'éditeur, qui ont toujours un cache. | S | laisser |  |
| S12-D4 | en partie | `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs:611` | Textures, parents et fichiers fautifs donnent un avertissement avec la cause. Reste : l'inspecteur se tait quand il lit un parent abîmé, mais la compilation de l'aperçu le signale déjà. | S | laisser |  |
| S13-D4 | en partie | `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs:795` | Les files réutilisent leurs entrées et la boîte ne crée plus d'énumérateur. Reste : les ombres des modèles animés créent un petit tableau par passe, donc quelques octets à chaque image. | S | corriger | E |
| S14-D5 | en partie | `CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs:1347` | Un modèle illisible est maintenant nommé dans le journal. Chaque ouverture de clip relit encore tous les .model du catalogue : ouverture plus lente dans un gros projet, non mesurée. | S | laisser |  |
| S19-D2 | en partie | `CasaEngine/Framework/Particles/Serialization/ParticleEffectAssetJsonSerializer.cs:48` | Les valeurs qui ne marchent pas sont signalées avec le fichier. Reste : un émetteur qui n'est pas un bloc est ignoré sans message, puis disparaît du fichier au prochain enregistrement. | S | corriger | F |
| S24-D4 | en partie | `openspec/specs/screen-editor/spec.md:92` | Le texte corrigé attend dans le changement OpenSpec non archivé. La spec principale contredit encore le code : un agent qui la suit retirerait un comportement voulu. | S | corriger | H |
| S28-D10 | en partie | `CasaEngine.Editor/ProjectLauncher/ProjectLauncherWindow.cs:272` | Liste dans le dossier utilisateur, erreurs signalées, chemins échappés. Reste : un projet dont la création échoue figure quand même aux récents, et le nom n'est pas validé. | S | corriger | D |
| S31-D3 | en partie | `CasaEngine.Editor/Controls/OpenAssetFile.cs:17` | L'enregistrement suit le fichier renommé ou refuse s'il est supprimé. Reste : aucun document n'écoute ces événements ; l'onglet d'un fichier renommé garde l'ancien nom, celui d'un fichier supprimé reste ouvert. | M | laisser |  |

### Mineur : 300

| N° | État | Endroit | Ce qui se passe | Taille | Conseil | Lot |
|---|---|---|---|---|---|---|
| S01-D8 | présent | `CasaEngine/Framework/Application/GameManager.cs:286` | Un hôte qui donne ses propres réglages de projet au jeu lève « FirstWorldLoaded is undefined », car GameManager lit les réglages globaux. Aucun hôte ne le fait aujourd’hui. | S | laisser |  |
| S01-D9 | présent | `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs:26` | Un fichier de projet sans WindowTitle, ProjectName ou GameplayDllName ne s’ouvre pas, et l’erreur ne dit pas quelle clé manque. | S | corriger | F |
| S01-D10 | présent | `CasaEngine/Framework/Application/CasaEngineGame.cs:748` | Définir le symbole FINAL casse la compilation : ContentPath et les réglages Debug n’existent plus. Aucun projet ne le définit ; le chemin est mort. | S | corriger | H |
| S01-D11 | présent | `CasaEngine/Framework/Application/GameExtension.cs:59` | Les aides de GameExtension, ProjectFile, Arguments et DrawWorld en commentaire restent sans appelant. Aucun effet pour le joueur. | S | corriger | H |
| S01-D12 | présent | `CasaEngine/Framework/Application/CasaEngineGame.cs:976` | Un objet sans texture vu de loin peut montrer une couleur quelconque au lieu d’orange : les petites tailles de l’image ne sont jamais remplies. | S | corriger | I |
| S01-D13 | présent | `CasaEngine/Framework/Application/CasaEngineGame.cs:256` | Le gestionnaire n’est jamais retiré : chaque jeu créé dans le même processus (tests, éditeur) reste en mémoire. Un objet lancé qui n’est pas une Exception le fait échouer. | S | corriger | E |
| S01-D15 | présent | `CasaEngine/Framework/Application/Components/Physics/PhysicsDebugViewRendererComponent.cs:54` | Chaque vue ouverte avec les volumes physiques affichés laisse deux petites entrées jamais retirées. L’affichage est maintenant éteint par défaut dans un jeu. | S | corriger | E |
| S01-D17 | présent | `CasaEngine/Framework/Application/GameManager.cs:860` | SetWorldToLoad(null) est accepté, puis le jeu échoue à l’image suivante sans dire d’où vient l’appel. | S | corriger | I |
| S01-D25 | présent | `Projects/SandBoxGame/SandBoxGame.cs:60` | SandBoxGame charge son monde une fois lui-même, puis le moteur le charge encore au premier update : physique et initialisation faites deux fois. | S | corriger | I |
| S01-D26 | en partie | `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs:29` | Ouvrir dans l’éditeur un projet sans VSyncEnabled ou DebugWidth après un autre lui donne les valeurs du précédent. Le catalogue, lui, est vidé avant par ClearProject. | S | corriger | A |
| S01-D27 | présent | `CasaEngine/Framework/Application/GameManager.cs:849` | Le commentaire dit encore qu’un monde donné par objet n’est jamais vidé par le moteur, alors qu’il l’est s’il est remplacé par un nom. | S | corriger | H |
| S02-D11 | présent | `CasaEngine/Framework/Scene/Entities/Entity.cs:1151` | Chercher un composant rangé sous un composant de la liste rend « rien », alors que le même sous la racine est trouvé. | S | corriger | I |
| S02-D12 | présent | `CasaEngine/Framework/Scene/World/World.cs:2138` | Un même objet monde relu depuis un fichier sans mode de jeu garde le mode et les réglages du fichier précédent. | S | corriger | B |
| S02-D13 | présent | `CasaEngine/Framework/Scene/World/World.cs:431` | Un monde vidé puis rechargé garde les anciens contrôleurs, liés à des pions détruits, et en ajoute d’autres. ClearPlayerControllers existe mais n’est pas appelé. | S | corriger | B |
| S02-D14 | présent | `CasaEngine/Framework/Scene/World/World.cs:793` | Si un composant échoue en se détachant pendant le vidage, les autres entités restent et la physique du monde n’est pas libérée. | S | corriger | I |
| S02-D15 | présent | `CasaEngine/Framework/Gameplay/GameplayModeRunner.cs:96` | Après un redémarrage, un objectif déjà rempli le reste : la partie est aussitôt gagnée. Un mode qui s’annule reste aussi abonné aux événements. | S | corriger | B |
| S02-D16 | présent | `CasaEngine/Framework/Gameplay/PlayerStartupSettings.cs:14` | Une classe de contrôleur IA ou de HUD écrite dans les réglages n’a aucun effet en jeu : aucun code ne la lit. | S | auteur |  |
| S02-D17 | présent | `CasaEngine/Framework/Scene/Entities/Components/ChildActorComponent.cs:5` | ChildActorComponent est encore proposé dans « Add Component » et ne fait rien ; SpawnEntity échouerait pour un type dérivé d’Entity sans Clone. | S | auteur |  |
| S02-D20 | présent | `CasaEngine.Editor/GameEditor.cs:7295` | Si l’onglet ne peut pas être créé, le panneau et son monde d’aperçu restent en mémoire et sont encore parcourus à l’enregistrement. Cas rare. | S | corriger | I |
| S02-D21 | présent | `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:164` | Enregistrer une vieille entité efface sa clé « flow_graph ». Aucun code ne la lit ; l’auteur n’a pas dit si elle est abandonnée. | S | auteur |  |
| S02-D22 | présent | `CasaEngine.Editor/Controls/EntityAssetEditorPanel.cs:132` | Une entité modifiée hors de l’éditeur n’est pas relue tant que son onglet est ouvert, et aucun bouton ne permet de la recharger. | S | corriger | D |
| S02-D23 | présent | `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:1214` | Un modèle animé ajouté sous une racine fixe pendant le jeu laisse l’entité classée fixe : elle n’est pas mise à jour. Pas corrigé sur feat/visibility-index. | S | corriger | B |
| S02-D24 | présent | `CasaEngine/Framework/Scene/Entities/Entity.cs:416` | Cloner une entité enfant puis l’ajouter au monde : la copie suit encore le parent de l’original. Aucun appel de ce genre trouvé dans le dépôt. | S | corriger | I |
| S03-D6 | présent | `CasaEngine/Framework/Rendering/RenderTargetPool.cs:110` | Dans l’éditeur, redimensionner lentement un panneau garde une image en mémoire vidéo pour chaque taille traversée, jusqu’à la fermeture. Rien n’appelle Trim ni Dispose. | M | corriger | E |
| S03-D7 | présent | `CasaEngine/Framework/Rendering/DebugOverlay.cs:239` | Les deux petites textures de l’affichage de mise au point ne sont jamais libérées ; sans effet visible. | S | corriger | E |
| S03-D8 | en partie | `CasaEngine/Framework/Rendering/BackBufferHost.cs:7` | BackBufferPresenter est supprimé, mais BackBufferHost, RenderTargetHost et TexturePresenter restent, sans appelant hors des tests. | S | corriger | H |
| S03-D9 | présent | `CasaEngine/Framework/Rendering/ViewManager.cs:207` | Activer une vue jamais ajoutée est accepté : l’éditeur viserait alors une vue qui n’est pas affichée, sans message. | S | corriger | I |
| S03-D10 | présent | `CasaEngine/Framework/Rendering/ViewManager.cs:463` | Une petite allocation a lieu quand la vue active est masquée, pas à chaque image. Aucun effet visible. | S | laisser |  |
| S03-D11 | présent | `CasaEngine/Framework/Scene/Cameras/ViewportCameraNavigation.cs:94` | Tourner la caméra orbitale écrit cinq fois sa position par image, dont quatre intermédiaires. Coût seulement, rien de visible. | S | laisser |  |
| S03-D17 | présent | `CasaEngine/Framework/Application/DefaultRuntimeViewBootstrapper.cs:51` | Une caméra posée sur une entité enfant n’est pas trouvée au démarrage : le moteur en crée une par défaut. Une caméra désactivée peut aussi être prise. | S | corriger | I |
| S03-D18 | présent | `CasaEngine.Demos/Demos/RenderToTextureDemo.cs:43` | Le texte de la démo annonce un quad dans la scène, alors qu’elle montre une vignette en bas à droite ; le cadre sombre n’est jamais dessiné. | S | corriger | H |
| S04-D6 | présent | `CasaEngine/Framework/Input/InputComponent.cs:106` | Le gestionnaire d’axes tourne à chaque image sur une liste que personne ne peut remplir. Code mort, sans effet visible. | S | corriger | H |
| S04-D7 | présent | `CasaEngine/Framework/Input/InputConfigurations.cs:106` | L’ancienne configuration de boutons est toujours là, sans appelant, avec un Load vide : qui l’utiliserait ne chargerait rien. | S | corriger | H |
| S04-D8 | présent | `CasaEngine/Engine/Input/KeyboardManager.cs:131` | KeyToString rend un point pour la virgule et l’inverse. Aucun appelant aujourd’hui. | S | corriger | H |
| S04-D9 | présent | `CasaEngine/Framework/Input/Win32WindowInputSource.cs:137` | La source clavier Windows alloue à chaque lecture et ne retire pas son hook, mais personne ne la crée : code mort. | S | corriger | H |
| S04-D12 | présent | `CasaEngine/Framework/Input/InputMapping.cs:78` | Une action créée par code sans seconde touche fait échouer le jeu à chaque image, sans nommer l’action. | S | corriger | F |
| S04-D13 | présent | `CasaEngine/Engine/Input/MouseManager.cs:67` | Une valeur de bouton invalide lit le bouton X2 dans une méthode et lève dans l’autre. Aucun cas connu. | S | corriger | I |
| S04-D15 | présent | `CasaEngine/Framework/Input/MonoGameWindowInputSource.cs:178` | Chaque combinaison de touches nouvelle ajoute un petit tableau gardé jusqu’à la fermeture. Quantité négligeable en pratique. | S | laisser |  |
| S04-D16 | présent | `CasaEngine/Framework/Input/InputRoutingState.cs:8` | Le commentaire cite cinq niveaux de priorité, le code en applique six : la capture du pointeur par l’interface manque. | S | corriger | H |
| S05-D9 | présent | `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs:142` | Un composant physique initialisé dans un monde sans jeu (outil, test) échoue sur une référence nulle. Aucun chemin connu dans un jeu. | S | corriger | I |
| S05-D11 | en partie | `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs:64` | La valeur est sauvegardée et copiée. Mais la cocher en cours de jeu ne crée aucun corps : un ragdoll préparé éteint ne tombe pas. | M | corriger | B |
| S05-D12 | présent | `CasaEngine/Framework/Physics/Bepu/BepuNarrowPhaseCallbacks.cs:136` | Régler Restitution dans l’inspecteur n’a aucun effet : une balle ne rebondit pas plus. Le moteur physique n’a pas ce réglage. | M | auteur |  |
| S05-D13 | en partie | `CasaEngine/Framework/Application/Components/Physics/PhysicsDebugDrawComponent.cs:50` | Les deux lancers de rayon non faits sont supprimés. Draw3dText et ReportErrorWarning lèvent encore, sans appelant. | S | corriger | H |
| S05-D14 | présent | `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs:565` | Pour un balayage qui démarre déjà en contact, une des deux requêtes rend l’origine du monde comme point de contact : un effet placé là apparaîtrait au mauvais endroit. | S | corriger | B |
| S05-D15 | présent | `CasaEngine/Framework/Physics/ContactPoint.cs:37` | Le même contact lu dans l’ordre inverse serait compté deux fois. Aucun cas réel établi. | S | corriger | I |
| S05-D16 | présent | `CasaEngine/Framework/Scene/Entities/Components/CollisionComponent.cs:46` | Un volume décalé de son entité a une boîte étirée jusqu’à l’origine : dans l’éditeur, le cadrage est trop large et le clic trop large aussi. | S | corriger | I |
| S05-D17 | en partie | `CasaEngine/Framework/Physics/EventCollisionArgs.cs:5` | ReCreatePhysicsObject sert maintenant et rend son verrou. Restent sans usage EventCollisionArgs, trois champs de vitesse et deux options du moteur physique. | S | corriger | H |
| S05-D18 | présent | `CasaEngine/Framework/Physics/Bepu/BepuNarrowPhaseCallbacks.cs:141` | Un profil qui bloque un canal et chevauche un autre pousserait aussi le second. Aucun profil du dépôt n’est dans ce cas. | M | auteur |  |
| S05-D19 | présent | `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs:510` | Choisir « Debug Color » sur un composant Kinetic ne change pas la couleur affichée. | S | corriger | I |
| S06-D2 | présent | `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs:451` | Dans un monde où Z est vers le haut, le dash sans direction, le pilote MoveTo et la vitesse d’animation prennent la hauteur pour un axe horizontal. | M | corriger | B |
| S06-D3 | présent | `CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs:622` | Deux MoveTo qui se chevauchent laissent le personnage en mode Cutscene au lieu de Player. Seul un jeu qui lit ControlMode le voit. | S | corriger | B |
| S06-D4 | présent | `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs:1475` | Dans un cas rare d’arrondi, la dernière avance rendue n’a pas été testée : le personnage peut finir au contact d’un bloc, donc coincé. | S | corriger | I |
| S06-D5 | présent | `CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs:59` | MaxStepsPerFrame à 0 ou un pas fixe NaN fige tous les personnages, sans message. | S | corriger | F |
| S06-D6 | présent | `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerSettings.cs:242` | « slope_mode: 7 » dans un fichier est accepté et désactive la pente sans message. Même lecture pour l’état sauvegardé du personnage. | S | corriger | F |
| S06-D8 | présent | `CasaEngine/Framework/Scene/CharacterMotion/ICharacterMotionService.cs:8` | Un script qui passe par l’interface ne peut pas demander de suivre une entité ; il doit prendre la classe concrète. | S | corriger | I |
| S06-D9 | présent | `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs:464` | Sur un walk mesh, RequestDash répond oui mais le dash ne part jamais ; il peut partir plus tard, quand le personnage quitte ce mode. | S | corriger | B |
| S07-D1 | présent | `CasaEngine/Framework/Scripting/Coroutines/CoroutineManager.cs:81` | Le bloc finally d’une coroutine arrêtée attend l’update suivant ; quand le monde est vidé puis abandonné, il ne s’exécute jamais (son laissé ouvert, par exemple). | M | corriger | B |
| S07-D2 | présent | `CasaEngine.EditorServices/Scripting/EditorScriptBuildService.cs:58` | « Build Scripts » ou un Play après une modification fige l’éditeur pendant toute la compilation, jusqu’à trois minutes. | L | auteur | C |
| S07-D3 | en partie | `CasaEngine.Editor/GameEditor.cs:3487` | Certaines erreurs affichent un message et le monde est rouvert. Mais sans dotnet dans le PATH, ou avec un plugin qui échoue autrement, le menu lève encore et ferme peut-être l’éditeur. | S | corriger | C |
| S07-D4 | présent | `CasaEngine.EditorServices/Scripting/EditorScriptAssemblyService.cs:40` | Chaque compilation de scripts laisse un dossier complet dans le projet et une copie dans le dossier temporaire du disque C:, jamais supprimés. | S | corriger | C |
| S07-D5 | présent | `CasaEngine/Framework/Scripting/Coroutines/WaitForSeconds.cs:26` | Un WaitForSeconds gardé dans une variable et rendu une deuxième fois n’attend plus du tout, sans message. | S | auteur | B |
| S07-D9 | présent | `CasaEngine.EditorServices/Scaffolding/EditorGameplayProjectScaffolder.cs:184` | Un nouveau projet reçoit encore un message d’erreur et un commentaire en français dans ses fichiers de build. | S | corriger | C |
| S07-D10 | présent | `CasaEngine.EditorServices/Scaffolding/EditorGameplayProjectScaffolder.cs:284` | Un éditeur installé dans un dossier dont le nom contient « & » écrit un fichier de build invalide : les scripts ne compilent plus. | S | corriger | C |
| S07-D11 | présent | `CasaEngine.EditorServices/Scripting/EditorScriptReloadCoordinator.cs:62` | Supprimer un script puis lancer Play ne recompile pas : l’ancien code continue de tourner. | S | corriger | C |
| S07-D12 | présent | `CasaEngine/Framework/Scene/World/World.cs:1518` | Un script posé sur un monde doit écrire Draw et OnHit, mais le moteur ne les appelle jamais pour lui. | S | auteur |  |
| S08-D1 | présent | `CasaEngine/Framework/SaveGames/SaveGameFileStorage.cs:130` | Un fichier renommé à la main « Upper.sav » se charge par son nom mais n’apparaît pas dans la liste des sauvegardes. | S | laisser |  |
| S08-D2 | présent | `CasaEngine/Framework/SaveGames/SaveGameService.cs:258` | Une sauvegarde verrouillée par un autre programme écrit deux erreurs dans le journal à chaque liste. | S | laisser |  |
| S08-D4 | présent | `CasaEngine.Demos/Demos/SaveGameDemo.cs:151` | Dans la démo, un fichier de sauvegarde abîmé laisse la lampe grise, alors que le texte dit verte tant que le fichier existe. | S | corriger | I |
| S09-D4 | en partie | `CasaEngine/Framework/Assets/ElementFactory.cs:401` | L'assembly incomplète ne casse plus le cache (GetLoadableTypes). Reste : deux types de même nom court, le premier trouvé gagne ; un script homonyme d'un type du moteur donnerait un composant non résolu. | S | laisser |  |
| S09-D6 | présent | `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:607` | Des oublis précis sont corrigés, mais le repli reste muet : un nouveau composant qui lit ses clés dans Load, sans branche ni [SerializedProperty], perd ses réglages à l'enregistrement, sans avertissement. | S | laisser |  |
| S09-D9 | présent | `CasaEngine/Framework/Assets/AssetCatalog.cs:15` | Aucun tri à l'enregistrement. Supprimer un asset puis en ajouter un autre place le nouveau à la place libérée : le diff git d'AssetInfos.json change d'ordre sans raison. | S | laisser |  |
| S09-D11 | présent | `CasaEngine/Framework/Assets/Loaders/TextureCubeLoader.cs:82` | Inchangé : un .dds abîmé ou non cubemap est refusé sans nom de fichier, le test IsCubeMap ne sert à rien, et un fichier tronqué laisse une texture non libérée. | S | corriger | F |
| S09-D12 | présent | `CasaEngine/Framework/Assets/Loaders/CursorLoader.cs:28` | Code mort toujours présent : classe interne, enregistrement en commentaire, rend toujours null. Aucun effet en jeu. | S | corriger | H |
| S09-D13 | en partie | `CasaEngine/Framework/Assets/AssetContentManager.cs:193` | Message clair seulement pour les données typées. Sinon, demander comme Texture un id déjà chargé comme Texture2D lève une InvalidCastException sans l'id. | S | corriger | F |
| S09-D15 | en partie | `CasaEngine/Core/Serialization/SerializedProperties.cs:114` | Les lectures nommées refusent une valeur hors liste. Une propriété [SerializedProperty] et JsonHelper.GetEnum acceptent encore "99" : le composant reçoit une valeur qui n'existe pas, sans message. | S | corriger | F |
| S09-D17 | présent | `CasaEngine.Editor/Controls/WorldViewportPanel.cs:3231` | Inchangé : dans l'onglet d'une texture ou d'une image, on zoome à la molette, mais on ne peut ni déplacer la vue ni recadrer avec F, alors que les commentaires l'annoncent. | M | corriger | D |
| S09-D19 | présent | `CasaEngine.EditorServices/Textures/TextureAssetDocument.cs:107` | Un SamplerState neuf par réglage changé, l'ancien n'est jamais libéré. Coût très faible : quelques objets par session d'édition. | S | laisser |  |
| S09-D20 | présent | `CasaEngine/Framework/Assets/AssetCatalog.cs:218` | L'index par fichier n'a pas reçu la correction de D2. Deux entrées citant le même fichier : en supprimer une rend l'autre introuvable par son chemin. Un catalogue mal fusionné suffit. | S | corriger | A |
| S09-D21 | présent | `CasaEngine/Framework/Assets/AssetContentManager.cs:36` | Propriété toujours écrite par CasaEngineGame et jamais lue ; la changer ne fait rien. Membre public à retirer. | S | auteur |  |
| S09-D22 | présent | `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:530` | Déposer un dossier depuis Windows copie ses fichiers sans les inscrire au catalogue ni convertir modèles et cartes : les images déposées n'ont pas d'identifiant et ne peuvent pas être choisies. | M | corriger | D |
| S09-D23 | présent | `CasaEngine/Core/Serialization/SerializedProperties.cs:136` | Inchangé : une propriété internal ou private marquée [SerializedProperty] n'est jamais enregistrée ni signalée, contrairement à ce que dit la documentation du code. | S | corriger | F |
| S09-D25 | présent | `CasaEngine.Editor/Controls/TextureAssetDocumentPanel.cs:496` | Le message est toujours calculé avant la mise à jour de l'état modifié : modifier puis annuler affiche « not saved » alors que le document est comme sur le disque. | S | corriger | D |
| S10-D9 | présent | `CasaEngine.Editor/Controls/ComponentEditors/LightComponentEditor.cs:17` | L'éditeur montre « Cast Shadows » pour toutes les lumières : coché sur une lumière ponctuelle ou un spot, il ne produit aucune ombre et rien ne le dit. Le guide des lumières l'écrit. | S | auteur |  |
| S10-D10 | en partie | `CasaEngine/Framework/Rendering/RenderPipeline.cs:350` | Les cibles de scène sont libérées. Restent la texture d'un pixel, deux BlendState et la carte d'ombre : chaque fermeture de jeu dans l'éditeur en laisse un jeu en mémoire vidéo. | S | corriger | E |
| S10-D11 | présent | `CasaEngine/Framework/Rendering/IRenderPipeline3D.cs:15` | Rien n'a changé : interface à une seule implémentation, Initialize vide, OverlayPass et ValidateStatePerView inutilisés, doc « front-to-back » fausse. Trompe seulement le lecteur du code. | S | corriger | H |
| S10-D12 | présent | `CasaEngine/Framework/Rendering/Draw/SortKeyGenerator.cs:58` | Deux vitres à 500 et 600 unités ont la même clé et se dessinent dans le mauvais ordre, seulement si le rendu est vidé sans file de vue ; les vues normales en ont une. | S | laisser |  |
| S10-D16 | présent | `CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs:72` | Un jeu qui appelle cette méthode efface le rappel du rendu skinné : les décors ne reçoivent plus l'ombre des personnages. Aucun appelant connu hors moteur et tests. | S | corriger | I |
| S11-D4 | présent | `CasaEngine/Framework/Rendering/Environment/GeneratedAssetHandleCache.cs:9` | Un jeu qui fait varier le ciel procédural (jour et nuit) crée un cube et son éclairage par réglage, gardés jusqu'à la fin : la mémoire graphique monte sans cesse. | M | auteur | E |
| S11-D5 | présent | `CasaEngine/Framework/Rendering/Environment/EnvironmentResolver.cs:40` | Le cube est toujours calculé sur le processeur au premier dessin de la vue : une pause peut se voir à l'ouverture d'un monde à panorama. Durée non mesurée. | M | laisser |  |
| S11-D6 | présent | `CasaEngine/Framework/Rendering/Environment/SkyCubemapRenderer.cs:35` | Technique non vérifiée et cinq recherches de paramètre par nom à chaque image. Un shader de ciel sans sa technique n'échoue qu'au premier dessin, sans message clair. | S | laisser |  |
| S11-D7 | en partie | `CasaEngine/Framework/Rendering/SkyBackgroundViewPipeline.cs:12` | Le pipeline se libère maintenant. Reste : changer Sky à chaque image refait les textures pendant le rendu ; aucun appelant du dépôt ne le fait. | S | laisser |  |
| S11-D8 | présent | `CasaEngine/Framework/Rendering/Environment/IblCubeGenerator.cs:209` | Si le dessin ou la relecture échoue, la texture résultat n'est ni rendue ni libérée : une texture perdue par ciel en échec, jamais retenté. | S | corriger | E |
| S11-D9 | présent | `CasaEngine/Framework/Rendering/Environment/ReflectionProbe.cs:7` | Les sondes ne viennent toujours que du code : un auteur ne peut pas en poser dans l'éditeur ni les enregistrer dans un monde. Leur version n'est lue par personne. | L | auteur |  |
| S11-D10 | présent | `CasaEngine/Content/Content.mgcb:62` | Le shader est toujours compilé et aucun code ne le charge, sauf des tests qui lisent sa source. Seule gêne : du travail de compilation inutile. | S | auteur |  |
| S11-D11 | présent | `CasaEngine/Framework/Application/Components/LensFlareRendererComponent.cs:270` | Une vue supprimée garde ses mesures tant que le composant reste actif : un jeu qui recrée ses vues avec un reflet actif accumule des requêtes graphiques. | S | corriger | E |
| S11-D15 | en partie | `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:139` | Le service d'enregistrement de l'éditeur sait écrire un .environment, mais aucun menu ni panneau n'en crée : l'auteur doit toujours l'écrire à la main. | M | auteur |  |
| S11-D16 | présent | `CasaEngine/Framework/Rendering/Environment/EnvironmentLightingResolver.cs:3` | La classe publique n'a toujours aucun appelant. Sans effet à l'écran : seulement du code mort. | S | corriger | H |
| S12-D7 | en partie | `CasaEngine/Framework/Materials/Definitions/MaterialPropertyFlags.cs:9` | L'ancien format n'est plus écrit ni lu, et l'enregistreur le refuse clairement. Restent des indicateurs jamais lus, LegacyTypeNames, TryGetByRuntimeType et LegacySkyCube.fx : du code inutile, sans effet visible. | S | laisser |  |
| S12-D8 | présent | `CasaEngine/Framework/Materials/Serialization/MaterialAssetJsonSerializer.cs:58` | Une seule propriété inconnue ou hors bornes rend tout le matériau illisible : l'objet perd son matériau. Le NaN passe, et la commande distante refuse une casse que le moteur accepte. | S | auteur |  |
| S12-D9 | en partie | `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs:275` | Les états de rendu se changent par la commande distante seulement. Dans l'éditeur, file, transparence, ombres, shader et parent se modifient toujours à la main dans le fichier. | M | auteur |  |
| S12-D11 | présent | `CasaEngine.Shaders/ProcessLauncher.cs:59` | Dans un projet au chemin accentué, un fichier inclus par un effet est mal lu : le modifier peut ne pas relancer la compilation. Fichier temporaire et exceptions : inchangés. | S | corriger | I |
| S12-D13 | présent | `CasaEngine.Editor/Remote/EditorRemoteMaterialCommands.cs:79` | material.get, annoncée en lecture seule, ouvre toujours le document du matériau : un agent qui ne fait que lire change le panneau affiché. | S | auteur |  |
| S12-D15 | présent | `CasaEngine/Framework/Rendering/Shaders/RenderFeatureResolver.cs:176` | Pour un maillage sans couleur ni tangente, la description des sommets est relue à chaque dessin. Coût faible, non mesuré ; peut créer un tableau à chaque fois. | S | corriger | E |
| S12-D17 | présent | `CasaEngine/Framework/Materials/Runtime/MaterialPropertyBlock.cs:23` | Chaque réglage par objet emballe encore sa valeur : un script qui change la teinte de nombreux objets à chaque image crée des déchets mémoire. | M | laisser |  |
| S12-D18 | présent | `CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs:280` | Ni le gestionnaire de shaders ni le cache de matériaux du jeu ne sont vidés à la fermeture. Un jeu qui se ferme n'y perd rien ; seuls les tests perdent de la mémoire. | S | laisser |  |
| S12-D22 | présent | `CasaEngine.Editor/Remote/EditorRemoteMaterialCommands.cs:219` | Un agent ne peut pas donner un cube .dds comme reflet d'un matériau, et peut y poser une image ordinaire qui ne marchera pas. | S | corriger | G |
| S12-D23 | présent | `CasaEngine.Editor/Controls/MaterialPreviewViewport.cs:41` | L'aperçu reste figé sur la sphère ; le cube et le plan sont écrits mais aucun bouton ne les propose. | S | auteur |  |
| S12-D25 | présent | `CasaEngine.Demos/Demos/MaterialDemo.cs:60` | Le texte de la démo annonce une rangée, un panneau transparent et des sphères à reflet ; elle montre un anneau, un cube et une seule sphère à reflet. | S | corriger | H |
| S13-D5 | en partie | `CasaEngine/Framework/Rendering/Models/StaticModel.cs:101` | Les tampons d'un modèle remplacé par un réimport sont libérés. Un modèle simplement déchargé ou une flèche supprimée laisse les siens : la mémoire graphique dépend du ramasse-miettes. | M | corriger | E |
| S13-D8 | présent | `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs:770` | Les bornes partent toujours de l'origine. Un maillage sans boîtes d'os, posé loin de son origine, a une boîte trop grande : cadrage trop large et objet dessiné hors de la vue. | S | corriger | I |
| S13-D9 | présent | `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs:896` | Un glTF dont un nœud animé est écrit en matrice cisaillée refuse encore de se charger en entier, alors que le même nœud sans animation passe. | S | corriger | I |
| S13-D11 | présent | `CasaEngine/Framework/Rendering/Models/RiggedModel.cs:472` | L'ancien dessin direct, l'ancienne animation et la texture globale sont toujours là, utiles aux seuls tests. Aucun effet dans un jeu, mais du code trompeur à lire. | M | laisser |  |
| S13-D12 | présent | `CasaEngine/Framework/Rendering/Models/StaticModel.cs:180` | Un modèle rafraîchi avant sa première initialisation ne serait jamais dessiné. Pas atteint aujourd'hui : le rechargement de matériaux ne prend que les modèles déjà initialisés. | S | corriger | I |
| S13-D14 | présent | `CasaEngine/Framework/Rendering/Models/VertexElementByteOffset.cs:8` | Compteur global et tangentes déclarées comme normales : toujours là. Aucun défaut visible connu ; risque seulement pour qui réutiliserait ce type. | S | laisser |  |
| S14-D7 | présent | `CasaEngine/Framework/Animations/WeightedBlendAnimationNode.cs:6` | Avec tous les poids à zéro, valeur de départ, le personnage prend la pose de la première entrée et non la pose de repos annoncée. Limite écrite dans le guide. | S | corriger | I |
| S14-D8 | présent | `CasaEngine/Framework/Animations/BlendSpace2DNode.cs:153` | Avec des triangles qui se recouvrent, la pose peut sauter quand le paramètre change de triangle, et le coût monte au cube du nombre d'échantillons. Saut non observé. | M | auteur |  |
| S14-D9 | présent | `CasaEngine/Framework/Animations/BlendSpace1DNode.cs:40` | Deux animations posées à la même position peuvent s'échanger après le tri : ce n'est pas toujours la même qui joue. Le contrôle qui suit ne sert à rien. | S | laisser |  |
| S14-D10 | présent | `CasaEngine/Framework/Animations/SkinnedMeshAnimationRuntime.cs:602` | Visage animé sur un clip en boucle dont la période dépasse la durée des morphs : bouche et corps se décalent à chaque tour. Sous un graphe, aucun morph. Aucun importateur ne produit ces données. | M | laisser |  |
| S14-D11 | présent | `CasaEngine/Framework/Animations/SkinnedMeshAnimationRuntime.cs:747` | Dès le deuxième tour d'une boucle, CurrentFrame dépasse la longueur du clip : du code qui s'en sert pour lire une image se tromperait. Aucun lecteur dans le dépôt. | S | corriger | I |
| S14-D12 | présent | `CasaEngine/Framework/Animations/SkinnedMeshAnimationRuntime.cs:472` | Mettre en pause ou reprendre réapplique les contraintes sur la pose déjà contrainte : une tête tournée à moitié tourne un peu plus à chaque pause. Non observé à l'écran. | S | corriger | I |
| S14-D13 | présent | `CasaEngine/Framework/Animations/SkeletonDebugVisualizer.cs:65` | L'affichage de débogage trace l'axe Z des os à l'envers (vers -Z) : on lit une orientation opposée à la vraie. | S | corriger | I |
| S14-D14 | présent | `CasaEngine/Framework/Animations/RetargetProfile.cs:96` | Seule une source en double est refusée. Un profil avec deux os vers la même cible se charge, puis échoue à chaque retargeting sans nommer le profil. Le jeu n'appelle pas encore ce code. | S | corriger | F |
| S14-D15 | présent | `CasaEngine/Framework/Animations/FootLockController.cs:172` | Au changement de clip, un pied encore au sol saute d'un coup de l'ancien point d'appui à la nouvelle position. La doc du code décrit ce ré-ancrage ; saut non observé. | S | auteur |  |
| S14-D16 | présent | `CasaEngine/Framework/Animations/AnimationController.cs:610` | Un script qui joue un clip nul reçoit une NullReferenceException sans nom de paramètre, au lieu d'une erreur claire. | S | corriger | F |
| S14-D17 | présent | `CasaEngine/Framework/Animations/AnimationClipSampler.cs:98` | Un long clip très dense coûte de plus en plus cher vers sa fin, pour chaque os et chaque image. Aucune mesure n'a été faite. | M | laisser |  |
| S14-D18 | présent | `CasaEngine/Framework/Animations/SkinnedMeshAnimationRuntime.cs:627` | Un visage avec un morph actif renvoie tous ses sommets à la carte graphique à chaque image, même en pause. Aucun importateur ne produit ces morphs aujourd'hui. | S | laisser |  |
| S14-D25 | présent | `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:2088` | Dans l'aperçu vivant de l'éditeur, un gestionnaire d'événement de clip 3D peut s'exécuter alors que les scripts doivent se taire ; fin et boucle sont filtrées, pas lui. | S | corriger | I |
| S14-D26 | présent | `CasaEngine/Framework/Animations/AnimationController.cs:783` | Un coup joué en couche du haut du corps ne déclenche ni ses événements ni ses sons. Le message « UpperBody/Peak » de la démo ne peut pas s'afficher. | M | auteur | B |
| S14-D27 | présent | `CasaEngine/Framework/Animations/SkeletonPoseLocal.cs:78` | Aucun appel hors des tests : toute la pose est recalculée à chaque fois, même pour une jambe. Résultat juste, seul du temps de calcul est perdu. | S | laisser |  |
| S15-D9 | présent | `CasaEngine/Framework/Application/Components/Renderer2DComponent.cs:220` | Un sprite retourné verticalement dans cette file se place selon le sprite précédent ; rotation et découpe sont ignorées. Seule une démo appelle ce dessin, sans rotation ni retournement. | S | auteur |  |
| S15-D12 | présent | `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:1951` | Après un changement de monde, des textures et des composants de l'ancien monde restent retenus en mémoire par la réserve de dessins et la liste des avertis. | S | corriger | E |
| S15-D13 | présent | `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:1118` | Le commentaire promet que tous les champs sont remplis, mais QuadMatrix garde une ancienne valeur. Sans effet aujourd'hui : elle n'est lue que pour des entrées d'un autre type. | S | laisser |  |
| S15-D15 | présent | `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:1964` | Fermer un jeu dans l'éditeur laisse ses tampons de sprites et la texture d'un pixel en mémoire vidéo, jusqu'au ramasse-miettes ou la fin du programme. | S | corriger | E |
| S15-D16 | présent | `CasaEngine/Framework/Assets/Sprites/SpriteData.cs:44` | Un fichier qui écrit "2" au lieu d'un nom est lu comme Mode1 sans message : le sprite se mélange d'une façon non voulue. Il faut un fichier écrit à la main. | S | laisser |  |
| S15-D19 | en partie | `CasaEngine.Editor/Controls/SpriteAssetInspectorPanel.cs:343` | Line2d a disparu. Restent deux méthodes privées jamais appelées dans le panneau, dont une avec un test inversé. Aucun effet pour l'utilisateur. | S | corriger | H |
| S15-D20 | présent | `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:611` | Avec des milliers de sprites, le nom de chaque réglage est cherché pour chacun à chaque image : un peu de temps perdu, sans allocation ni image fausse. | S | laisser |  |
| S15-D21 | présent | `CasaEngine.Editor/Controls/SpriteAssetInspectorPanel.cs:379` | Pour changer la planche ou le mode PSX d'un sprite, il faut encore modifier le fichier à la main ; l'enregistrement garde bien ces valeurs. | M | auteur |  |
| S15-D23 | présent | `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:744` | Après un calque de tuiles statique, le tampon de sommets précédent n'est pas remis ; un dessin suivant qui compterait dessus échouerait. Aucun cas connu. | S | laisser |  |
| S15-D31 | présent | `CasaEngine.Editor/GameEditor.cs:3812` | Sans disposition enregistrée, l'éditeur oublie à chaque ouverture le mode 2D et la position de vue pourtant écrits à la fermeture. | S | corriger | D |
| S15-D32 | en partie | `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:709` | La distance de vue n'est plus écrite. La taille de la vue l'est encore : enregistrer un monde remplace 320x180 par la taille de l'éditeur, une différence non voulue dans git. | S | corriger | A |
| S15-D33 | présent | `CasaEngine.Editor/Controls/SpriteAssetInspectorPanel.cs:458` | Dans un Inspector étroit, « Add Circle » sort du cadre et ne peut pas être cliqué sans élargir le panneau. Code inchangé, écran non revérifié. | S | corriger | D |
| S15-D35 | présent | `CasaEngine.Editor/Controls/SpritePreviewViewport.cs:19` | Le commentaire promet déplacement et touche F, mais la vue n'a que le zoom : sur un grand sprite zoomé, on ne peut pas aller voir un coin. Le guide le dit. | S | auteur |  |
| S16-D7 | présent | `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:209` | Un .anim2d supprimé ou abîmé fait échouer l'initialisation de l'entité entière, alors qu'une image absente ne coûte qu'un message. | S | corriger | F |
| S16-D8 | présent | `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:242` | Plante si le monde n'a ni jeu ni politique ; situation de test ou d'outil, pas d'une partie normale. | S | laisser |  |
| S16-D9 | présent | `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:134` | Deux animations différentes de même nom : demander la seconde laisse jouer la première, sans message. | S | corriger | B |
| S16-D10 | présent | `CasaEngine/Framework/Assets/Animations/AnimationType.cs:6` | L'auteur choisit PingPong dans l'éditeur, le clip se joue une seule fois à l'endroit puis s'arrête, sans message. | S | auteur | B |
| S16-D11 | présent | `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:1199` | Un fichier d'entité sans clé « animations » ou « color » lève une référence nulle qui ne nomme pas la clé ; un second Load double la liste. | S | corriger | F |
| S16-D13 | présent | `CasaEngine/Framework/Assets/Animations/Animation2dTrackData.cs:61` | Un fichier qui porte « 3 » comme interpolation se charge, puis plante à l'entrée de l'entité dans le monde ; il faut un fichier écrit à la main. | S | laisser |  |
| S16-D17 | présent | `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs:143` | Après un gros ralentissement, deux événements de parties différentes peuvent partir dans le mauvais ordre ; comportement documenté. | S | laisser |  |
| S16-D19 | présent | `CasaEngine/Framework/Assets/Animations/AnimationData.cs:7` | Toujours là : une classe sans utilisateur et deux méthodes vides d'Animation2d ; aucun effet pour le joueur. | S | corriger | H |
| S16-D20 | présent | `CasaEngine.Editor/Controls/Animation2dTimelineControl.cs:56` | Commentaires en français dans la timeline et le panneau, contraires à la règle de langue ; aucun effet à l'usage. | S | corriger | H |
| S16-D22 | présent | `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:242` | Quand la politique coupe les sprites animés, les composants enfants ne sont plus mis à jour non plus ; la pause n'a pas cet effet. | S | corriger | I |
| S16-D23 | présent | `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:316` | Le texte d'état n'est toujours ajouté à aucun conteneur : ajouter un événement en double est refusé sans que l'auteur voie pourquoi. | S | corriger | D |
| S16-D24 | présent | `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:831` | Trois des quatre méthodes sans appelant restent (SaveLoadedAsset, ReloadLoadedAsset, AddAnimationEvent) ; BuildValidationMessages a disparu. | S | corriger | H |
| S17-D6 | présent | `CasaEngine.EditorServices/Tiled/TiledMapImporter.cs:1012` | Une tuile tournée de 90° dans Tiled s'affiche sans rotation ; l'import prévient. Laissé hors périmètre par un chantier, pas par une décision explicite de l'auteur. | M | auteur |  |
| S17-D7 | présent | `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:1765` | Une tuile avec une collision en cercle bloque toute sa case, sans aucun message. | S | corriger | F |
| S17-D11 | présent | `CasaEngine/Framework/Assets/TileMap/AutoTileSetData.cs:3` | Le code mort est toujours là : deux classes sans usage, une méthode vide d'appelants, une texture écrite et jamais lue. | S | corriger | H |
| S17-D12 | présent | `CasaEngine/Framework/Assets/TileMap/TileSetData.cs:93` | Un tileset avec deux tuiles de même numéro échoue avec une erreur de dictionnaire qui ne nomme pas le tileset. Les autres cas sont inchangés. | S | corriger | F |
| S17-D13 | présent | `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:196` | Un jeu qui règle des blocs de plus de 128 tuiles de côté a des tuiles mal dessinées : pas de limite haute. L'audit disait 128, corrigé par D21. | S | corriger | I |
| S17-D14 | présent | `CasaEngine.EditorServices/Tiled/TiledMapImporter.cs:211` | Une carte Tiled avec des couches rangées dans un groupe s'importe sans ces couches, et sans avertissement. | S | corriger | F |
| S17-D16 | présent | `CasaEngine.Editor/Controls/TileMapEditorPanel.cs:838` | L'éditeur montre les couches de collision seule que le jeu ne dessine pas, et une auto-tuile par sa première image seulement. | M | laisser |  |
| S17-D17 | présent | `CasaEngine.Editor/Controls/TileMapEditorPanel.cs:293` | Ouvrir une carte avec une seule tuile animée : tout le document est redessiné à chaque image, même quand rien ne change. | S | corriger | D |
| S17-D19 | présent | `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:1658` | Changer la taille des blocs après le démarrage : une tuile retirée garde son image et sa collision. Limite documentée, aucun appel hors des tests. | S | corriger | I |
| S17-D20 | présent | `CasaEngine/Framework/Assets/TileMap/AutoTile.cs:145` | Une auto-tuile retournée à la main s'affiche sans retournement ; sa collision suit maintenant cette même règle. L'intention n'est pas confirmée. | S | auteur |  |
| S17-D23 | présent | `CasaEngine.Editor/GameEditor.cs:7354` | Double-cliquer une carte déjà ouverte : les couches cachées réapparaissent, le zoom et la position sont perdus. | S | corriger | D |
| S18-D5 | présent | `CasaEngine/Framework/Application/Components/ScrollingLayerComponent.cs:364` | Si la carte graphique n'est pas disponible, l'erreur est avalée sans message, à chaque mise à jour, dans les quatre composants. Utile surtout aux tests. | S | laisser |  |
| S18-D6 | présent | `CasaEngine/Framework/Application/Components/ScrollingLayerComponent.cs:52` | Un jeu fournit lui-même les textures d'un calque : la mise à jour suivante les remplace par celles du chargeur. | S | corriger | I |
| S18-D7 | présent | `CasaEngine/Framework/Application/Components/FrozenFrameComponent.cs:90` | L'image figée laisse ses réglages de dessin sur la carte graphique. Aucun effet visible connu ; un futur dessin ajouté juste après pourrait perdre sa transparence. | S | laisser |  |
| S18-D8 | présent | `CasaEngine/Framework/Rendering/ScreenFeedback/ScreenFeedbackDecision.cs:11` | Cette valeur de la décision n'est lue que par les tests : la changer n'a aucun effet en jeu. | S | corriger | H |
| S18-D9 | présent | `CasaEngine/Framework/Application/Components/ScrollingLayerComponent.cs:148` | Une couche animée dont une image manque n'affiche que la première ; les autres, déjà chargées, restent en mémoire jusqu'au changement de couches. | S | laisser |  |
| S19-D6 | présent | `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs:1927` | Si une valeur est refusée au moment de l'écrire, la commande distante répond quand même « réussi » : l'agent croit l'effet modifié. L'erreur est au journal. | S | corriger | G |
| S19-D7 | présent | `CasaEngine/Framework/Scene/Entities/Components/ParticleSystemComponent.cs:395` | Une explosion réglée « sans boucle » dans l'éditeur se répète sans fin dans le jeu, car le réglage du composant, actif par défaut, écrase celui de chaque émetteur. | M | auteur | B |
| S19-D8 | en partie | `CasaEngine.Editor/Runtime/Overlays/EditorParticleWireOverlayRenderer.cs:215` | Le mode de rendu sert maintenant. Mais un émetteur désactivé dans l'éditeur continue de cracher ses particules en jeu ; « toujours visible » et le tri par couche restent sans effet. | M | corriger | B |
| S19-D10 | en partie | `CasaEngine/Framework/Particles/Rendering/ParticleRenderPacketSorter.cs:45` | Le tri déplace de petites clés, donc moins de copies. Il reste au carré du nombre de particules, et mêler émetteurs triés et non triés peut donner un ordre instable. | M | corriger | I |
| S19-D11 | présent | `CasaEngine/Framework/Particles/Authoring/ParticleBurst.cs:4` | Le commentaire annonce un temps de 0 à 1, le jeu lit des secondes : 0,5 donne une demi-seconde et non la moitié de l'effet. | S | corriger | H |
| S19-D12 | présent | `CasaEngine/Framework/Particles/Serialization/ParticleEffectAssetJsonSerializer.cs:35` | La conversion change toujours seulement le numéro. Sans perte, car chaque ajout vérifie sa version ; un fichier sans version est lu comme l'ancienne version, sans message. | S | laisser |  |
| S19-D16 | en partie | `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs:769` | L'inspecteur propose maintenant l'espace de simulation. La commande distante ne le connaît toujours pas : un agent ne peut pas passer un émetteur en espace monde. | S | corriger | G |
| S19-D18 | présent | `CasaEngine/Framework/Particles/Serialization/ParticleEffectAssetJsonSerializer.cs:32` | Un fichier de version 0 ou négative est refusé avec le message « plus récent que la version connue » : la cause annoncée est fausse. | S | corriger | F |
| S20-D2 | présent | `CasaEngine/Framework/Audio/SoundAsset.cs:275` | Un « volume » écrit en toutes lettres fait perdre le son entier, alors qu'une faute sur « priority » ne coûte qu'un avertissement. | S | corriger | F |
| S20-D3 | présent | `CasaEngine/Framework/Audio/Backends/MonoGameAudioBackend.cs:134` | Si la lecture lève une autre erreur, la voix prise n'est jamais rendue ; à force, plus aucun son ne part. Quelle erreur : non établi. | S | corriger | E |
| S20-D4 | présent | `CasaEngine/Framework/Audio/AssetContentManagerAudioClipProvider.cs:42` | Un bruit de pas dont le fichier est abîmé relance le chargement et une exception à chaque pas. | S | corriger | F |
| S20-D5 | présent | `CasaEngine/Framework/Audio/Software/SoftwareMixer.cs:502` | Ajouter une réverbération quand la file est pleine recrée ses tampons à chaque essai ; cas rare, coût non mesuré. | S | laisser |  |
| S20-D6 | présent | `CasaEngine/Framework/Audio/Software/SoftwareMixer.cs:1626` | Brancher ou couper un envoi vers la réverbération pendant un son change le niveau d'un coup : clic possible, jamais écouté. | S | auteur |  |
| S20-D8 | présent | `CasaEngine/Framework/Audio/AudioService.cs:105` | Un troisième moteur sonore lirait la musique sur le fil du jeu ; sans effet tant qu'il n'y en a que deux. La vidéo dépend aussi d'une constante MonoGame. | S | laisser |  |
| S20-D9 | présent | `CasaEngine/Framework/Audio/Mixing/AudioMixerAssetValidator.cs:325` | Un cycle avec un envoi posé par le code du jeu passe la validation ; l'application le refuse ensuite avec un avertissement et l'envoi manque. | S | laisser |  |
| S20-D10 | présent | `CasaEngine.Editor/Remote/EditorRemoteSoundCommands.cs:68` | Un agent qui a borné la distance d'un son ne peut plus la remettre sur « illimitée » à distance. | S | corriger | G |
| S20-D15 | présent | `CasaEngine.Editor/Controls/SoundAssetInspectorPanel.cs:72` | Un son ouvert affiche toujours « Open a .sound asset… » jusqu'au premier Save, Reload ou Play. | S | corriger | D |
| S20-D16 | présent | `CasaEngine.Editor/Controls/AudioMixerPanel.cs:1135` | Un petit objet créé à chaque mouvement de curseur dans l'éditeur, sans effet visible. | S | laisser |  |
| S21-D1 | présent | `CasaEngine/Framework/Video/MdecVideoAsset.cs:125` | Un flux autre qu'un fichier, qui livre l'en-tête en deux morceaux, est refusé comme « trop court ». Impossible en pratique avec un fichier sur disque. | S | corriger | I |
| S21-D2 | présent | `CasaEngine/Framework/Video/MdecVideoAsset.cs:96` | Un fichier abîmé ou de plusieurs gigaoctets peut donner des tailles négatives, ou une vidéo qui se termine aussitôt, sans message clair. Aucun vrai film n'atteint ces valeurs. | S | laisser |  |
| S21-D3 | présent | `CasaEngine/Framework/Scene/Entities/Components/VideoSpriteComponent.cs:36` | Le commentaire de la classe oublie toujours la clé draw_order : seul un lecteur du code peut l'ignorer. | S | corriger | H |
| S22-D5 | présent | `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:1221` | Une action Repeat sans fin et très courte crée des objets temporaires à chaque tour ; coût faible, au démarrage des actions seulement. | S | laisser |  |
| S22-D6 | présent | `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:85` | Un personnage ne trouve pas de chemin pendant une cinématique : l'échec est noté sur le composant, mais rien n'apparaît dans le journal. | S | corriger | I |
| S22-D7 | présent | `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:3550` | Le commentaire promet le temps réel, le code utilise le temps du jeu : temps en pause, le fondu de la musique s'arrête et la cinématique attend. | S | auteur |  |
| S22-D10 | présent | `CasaEngine.EditorServices/Cutscenes/CutsceneAssetJsonWriter.cs:47` | Une action de type inconnu n'a pas de cas à l'écriture. Risque faible : l'éditeur refuse déjà d'enregistrer une telle cinématique. | S | laisser |  |
| S22-D12 | présent | `CasaEngine.Editor/Controls/Timeline/Playback/TimelineTransportBar.cs:342` | Pendant la lecture, le texte du temps est refait à chaque changement de valeur ; coût faible, dans l'éditeur seulement. | S | laisser |  |
| S22-D13 | présent | `CasaEngine.EditorServices/Cutscenes/CutscenePreviewSettings.cs:102` | Une vue inconnue dans le fichier de réglages est ignorée sans message. | S | laisser |  |
| S22-D15 | en partie | `CasaEngine.Editor/GameEditor.Remote.cs:328` | Les refus d'écrans, de modes de jeu et d'assets partagés sont signalés. Une cinématique, un matériau ou un son refusé répond encore « saved: true ». | S | corriger | G |
| S23-D5 | présent | `CasaEngine/Framework/Dialogue/Serialization/DialogueAssetJsonSerializer.cs:32` | Un fichier de dialogue sans une de ses clés se charge sans message, et une version 0 est annoncée comme trop récente. | S | corriger | F |
| S23-D6 | présent | `CasaEngine/Framework/Dialogue/Yarn/YarnDialogueRunner.cs:95` | Lancer un dialogue sur un nœud mal orthographié ne fait rien et n'écrit rien : on ne sait pas pourquoi il ne s'ouvre pas. | S | corriger | F |
| S23-D7 | présent | `CasaEngine/Framework/Dialogue/Yarn/YarnDialogueRunner.cs:240` | Une réplique sans texte affiche son identifiant interne au joueur, sans message dans le journal. | S | corriger | F |
| S23-D8 | présent | `CasaEngine/Framework/Dialogue/Runtime/DialogueService.cs:57` | Afficher une réplique après un choix change l'état sans lever l'événement StateChanged. Aucun abonné dans le dépôt. | S | corriger | I |
| S23-D9 | présent | `CasaEngine/Framework/Dialogue/Runtime/DialogueService.cs:77` | Un libellé de choix nul est accepté et n'est découvert qu'à l'affichage du bouton. Seul du code peut en donner un. | S | laisser |  |
| S23-D10 | présent | `CasaEngine/Framework/Assets/Loaders/BitmapFontLoader.cs:34` | Une police aux lignes de caractères abîmées échoue avec une erreur qui ne nomme pas le fichier de police. | S | corriger | F |
| S23-D11 | présent | `CasaEngine.Compiler/Dialogue/YarnDialogueCompiler.cs:66` | Une panne interne du compilateur ressemble à une faute de script en ligne 0 ; le détail de l'erreur est perdu. | S | laisser |  |
| S23-D15 | présent | `CasaEngine/Framework/UI/UIFontRegistry.cs:136` | Deux polices portent le même nom de famille : libérer la première retire aussi la seconde, et les textes passent à la police par défaut. | S | corriger | B |
| S23-D16 | présent | `CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs:142` | Avec ce constructeur, cliquer sur Close ne ferme pas le dialogue, sauf si le code écoute l'événement Closed. Aucun appel dans le dépôt. | S | corriger | I |
| S24-D11 | présent | `CasaEngine/Framework/UI/UILayer.cs:5` | Un auteur d'écran qui choisit la couche Tooltip s'attend à le voir au-dessus ; seul l'ordre d'empilement compte. | S | corriger | I |
| S24-D12 | présent | `CasaEngine/Framework/UI/GameScreenManager.cs:144` | Un menu ouvert par-dessus l'écran d'état serait fermé à sa place. Toujours aucun appelant hors des tests. | S | laisser |  |
| S24-D13 | présent | `CasaEngine/Framework/UI/ScreenStack.cs:129` | Empiler deux fois le même menu pause le met à jour deux fois par frame, et il faut le fermer deux fois. | S | corriger | I |
| S24-D14 | présent | `CasaEngine/Framework/UI/Backend/MonoGame/Assets/CasaUIAssetProvider.cs:212` | Un écran qui change souvent d'image par son nom fait grossir la liste jusqu'à la fermeture de la vue. Nombre d'appels réels non mesuré. | S | corriger | E |
| S24-D15 | présent | `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs:123` | Un « theme_name » écrit comme un objet empêche le chargement de l'écran, et l'erreur ne nomme pas le champ fautif. | S | laisser |  |
| S24-D16 | présent | `CasaEngine/Framework/UI/UIFontRegistry.cs:149` | Une police libérée alors qu'un écran la tient encore serait redonnée au suivant, déjà disposée. Aucun cas réel établi. | S | laisser |  |
| S24-D17 | présent | `CasaEngine/Framework/UI/Backend/MonoGame/CasaDrawTransaction.cs:464` | Les deux commentaires TODO demandent encore ce qui est déjà écrit ; aucun effet à l'exécution. | S | corriger | H |
| S24-D18 | présent | `CasaEngine/Framework/UI/UIRoot.cs:64` | Parcours LINQ refait plusieurs fois par frame en jeu ; coût non mesuré, contraire à la règle des chemins chauds. | S | corriger | I |
| S24-D19 | présent | `CasaEngine/Framework/UI/UIRoot.cs:60` | Un jeu qui change UIScale ne voit rien changer à l'écran : personne ne lit cette valeur. | S | auteur |  |
| S24-D20 | présent | `CasaEngine/Framework/UI/UIRoot.cs:373` | Changer de monde avec un écran écrit en code ouvert laisse ses liaisons et son asset retenus, si le jeu ne le dispose pas. La règle est documentée depuis. | S | laisser |  |
| S24-D21 | présent | `CasaEngine/Framework/UI/Backend/MonoGame/CasaDrawTransaction.cs:621` | Deux recherches par nom à chaque triangle texturé de l'interface ; petit coût, non mesuré. | S | laisser |  |
| S24-D22 | présent | `CasaEngine/Framework/UI/MGUI/UIScreenLoader.cs:116` | Un écran sans XAML dit qu'il manque « SourceXamlFile », alors que la clé à écrire est « source_xaml_file ». | S | corriger | F |
| S24-D25 | présent | `CasaEngine/Framework/UI/ScreenStack.cs:335` | Le commentaire dit encore l'inverse du code ; aucun effet à l'exécution. | S | corriger | H |
| S24-D26 | présent | `CasaEngine/Framework/UI/IUIScreen.cs:16` | Pendant la pause, un clic hors du menu actionne encore un bouton du HUD écrit en code, alors que la documentation promet le contraire. | S | auteur |  |
| S24-D28 | présent | `CasaEngine.EditorServices/ScreenEditor/Preview/UIScreenPreviewBuilder.cs:238` | Après une première modification, un bouton « Play » s'affiche « (btnPlay) » dans l'aperçu, pour tous les écrans de la session. | S | corriger | D |
| S25-D13 | présent | `CasaEngine/Framework/Scene/World/World.cs:1440` | Chaque mise à jour parcourt toutes les entités deux fois, même sans agent ; la seconde structure ne sert qu'aux tests. | S | auteur |  |
| S25-D14 | présent | `CasaEngine/Framework/AI/Navigation/SteeringAgentComponent.cs:245` | Cent poursuivants dans un monde de mille entités comparent cent mille noms par pas ; deux entités de même nom : la première est suivie. | S | laisser |  |
| S25-D16 | présent | `CasaEngine/Framework/AI/Navigation/UniformGridSteeringSpatialIndex.cs:262` | Une caisse déplacée pendant la partie reste évitée à son ancienne place, et les agents traversent la nouvelle. | S | corriger | B |
| S25-D17 | présent | `CasaEngine/Framework/AI/Navigation/CharacterControllerNavigationDriverComponent.cs:235` | Deux ordres de déplacement à la suite : à l'arrivée le personnage reste en mode IA et le joueur ne reprend pas la main. | S | corriger | B |
| S25-D18 | présent | `CasaEngine/Framework/AI/Navigation/SteeringPhysicsBridgeComponent.cs:69` | Un agent de conduite dans un monde à Y vers le haut perd un axe horizontal ; la navigation, elle, travaille bien en X/Z. | L | auteur |  |
| S25-D19 | présent | `CasaEngine/Framework/AI/Navigation/NavigationAgentComponent.cs:124` | Le pilote est annulé en chemin par un autre code : l'agent reste « en chemin » et une cinématique sans délai attend pour toujours. | S | corriger | B |
| S25-D21 | présent | `CasaEngine/Framework/AI/Navigation/GridPathfinder2D.cs:175` | Avec une route à coût 0,5, le chemin rendu peut couper à travers champs au lieu de prendre la route moins chère. | S | corriger | I |
| S25-D22 | présent | `CasaEngine/Framework/AI/Navigation/NavigationQuery.cs:5` | Rayon, hauteur et second masque sont maintenant affichés et enregistrés par l'éditeur, mais la recherche ne les lit toujours pas : régler le rayon ne change rien. | M | auteur |  |
| S25-D23 | présent | `CasaEngine/Framework/AI/Navigation/SteeringAgentComponent.cs:672` | Renommer un comportement change son poids dans le mélange des forces ; valeurs 0,93 et 0,945 sans explication. | M | auteur |  |
| S25-D24 | présent | `CasaEngine/Framework/AI/Navigation/SteeringPerformanceDiagnostics.cs:326` | Personne n'active ce diagnostic : le fichier entier est sans effet. | S | auteur |  |
| S25-D26 | présent | `CasaEngine/Framework/AI/Navigation/WanderSteeringBehaviorRuntime.cs:7` | Deux parties identiques donnent des errances différentes ; aucune graine ne peut être donnée. | S | laisser |  |
| S25-D28 | présent | `CasaEngine/Framework/AI/Navigation/GridPathfinder2D.cs:42` | Chaque demande de chemin crée trois tableaux de la taille de la grille ; gênant seulement avec beaucoup d'agents sur une grande carte. | S | laisser |  |
| S26-D4 | présent | `CasaEngine/Framework/AI/Messaging/WorldMessageBus.cs:100` | Un message différé, désormais vraiment livré, dont le destinataire a quitté le monde est perdu sans aucune trace dans le journal. | S | corriger | I |
| S26-D6 | présent | `CasaEngine/Framework/AI/Messaging/WorldMessageBus.cs:99` | Un objet créé par envoi, retrait en tête de liste ; coût visible seulement si un jeu envoie beaucoup de messages par image. | S | laisser |  |
| S26-D7 | présent | `CasaEngine/Framework/AI/Messaging/Message.cs:6` | Envoyer un message sans expéditeur lève une erreur qui parle d'un identifiant supérieur à -1 alors qu'il s'agit d'un Guid ; fichier toujours hors UTF-8. | S | corriger | I |
| S26-D8 | présent | `CasaEngine/Framework/AI/StateMachines/FiniteStateMachine.cs:54` | L'état global posé par RPGDemo ne reçoit jamais Enter ; texte construit à chaque transition même sans trace ; Transition(null) plante sans message clair. | S | corriger | I |
| S26-D21 | présent | `CasaEngine/Framework/AI/Messaging/WorldMessageBus.cs:19` | Un temps négatif est accepté puis chaque envoi lève une erreur ; le monde passe son temps mis à l'échelle, donc seul un appel à la main y mène. | S | laisser |  |
| S28-D6 | en partie | `CasaEngine.Editor/GameEditor.cs:6387` | Seule la timeline flottante n'est plus ajoutée deux fois. Rouvrir l'asset d'un document détaché ajoute encore un second onglet, et son titre ne montre pas « * ». | M | corriger | A |
| S28-D7 | présent | `CasaEngine.Editor/GameEditor.cs:3672` | Charger une disposition avec un sprite, une texture ou un son ouvert remplace son onglet par « Panel unavailable », alors que le document est toujours ouvert. | M | corriger | A |
| S28-D8 | présent | `CasaEngine.Editor/GameEditor.cs:3852` | Reset Layout avec des documents ouverts : leurs onglets disparaissent sans question, mais ils restent ouverts et modifiés en mémoire ; les fenêtres détachées ne sont pas remises. | M | corriger | A |
| S28-D9 | présent | `CasaEngine.Editor/GameEditor.cs:568` | Lancer l'éditeur sans projet puis fermer le lanceur (croix ou Échap) : fenêtre vide sans menu, il faut relancer l'éditeur. | S | corriger | D |
| S28-D11 | présent | `CasaEngine.Editor/GameEditor.cs:3875` | Sans projet, l'état de vue irait dans le dossier de lancement ; cas presque inatteignable, car il faut un état de vue sans projet ouvert. | S | laisser |  |
| S28-D12 | présent | `CasaEngine.Editor/GameEditor.cs:695` | « About » ne fait rien, « New Project » ouvre la liste des récents, et Ctrl+C dans le monde remplace le presse-papiers par un nœud du dernier écran ouvert. | S | corriger | D |
| S28-D13 | en partie | `CasaEngine.Editor/History/EditorHistoryService.cs:313` | Undo ne ment plus : il annule d'abord le geste ouvert ou rend faux. Reste : Ctrl+Z pendant le Play ne fait rien, sans aucun message. | S | laisser |  |
| S28-D16 | présent | `CasaEngine.Editor/Program.cs:20` | Lancé depuis un dossier protégé, un plantage de l'éditeur échoue aussi à écrire ce fichier : l'erreur d'origine est perdue. | S | corriger | I |
| S28-D17 | présent | `CasaEngine.Editor/GameEditor.cs:12322` | Une texture modifiée par l'auteur pendant une exécution d'automation est écrasée par l'ancienne version ; les fichiers texte sont protégés, pas les binaires. | S | corriger | A |
| S28-D18 | présent | `CasaEngine.Editor/Runtime/EditorPreferencesStore.cs:123` | Un fichier de préférences abîmé, ou écrit par un éditeur plus récent, est remplacé sans copie dès qu'une préférence change. | S | corriger | A |
| S28-D21 | présent | `CasaEngine.Editor/Controls/LogsPanel.cs:379` | Filtre « Warning » : les erreurs sont cachées. Et chaque nouvelle ligne ramène en bas la lecture du journal. | S | corriger | D |
| S28-D22 | présent | `CasaEngine.Editor/Workspaces/EditorPanelRegistry.cs:23` | Deux panneaux déclarés avec le même identifiant : le premier disparaît sans message. Aucun doublon aujourd'hui. | S | laisser |  |
| S28-D23 | présent | `CasaEngine.Editor/GameEditor.cs:2820` | Avec le monde actif et un nœud d'écran resté sélectionné, Ctrl+X remplace le presse-papiers d'écran sans rien couper. | S | corriger | D |
| S28-D26 | présent | `CasaEngine.Editor/InternalsVisibleTo.SimpleEditor.cs:3` | L'attribut mort est toujours là, sans effet à l'exécution ; il suffit de supprimer le fichier. | S | corriger | H |
| S29-D10 | présent | `CasaEngine.Editor/Controls/EntityDetailsPanel.cs:410` | Taper « Crate » dans l’Inspector crée une étape d’annulation par lettre : il faut plusieurs Ctrl+Z pour retrouver l’ancien nom. | S | corriger | D |
| S29-D11 | présent | `GizmoTool/Gizmo.cs:1038` | Alt+clic pour retirer une entité de la sélection peut ajouter celle qui se trouve derrière. | S | corriger | D |
| S29-D12 | présent | `GizmoTool/Gizmo.cs:566` | Le même geste de souris tourne deux fois moins un objet à 120 images par seconde qu’à 60. | S | corriger | D |
| S29-D13 | présent | `CasaEngine.Editor/Runtime/DebugTools/TransformGizmoComponent.cs:247` | Sur un objet tourné, tirer l’axe X du monde étire son axe X à lui. Une taille ramenée à zéro ne remonte plus en échelle uniforme. | M | auteur |  |
| S29-D14 | présent | `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs:750` | Ctrl+clic sur trois entités : les panneaux n’en montrent qu’une, mais Suppr supprime les trois. | M | corriger | D |
| S29-D15 | présent | `CasaEngine.Editor/Runtime/EditorWorldOperations.cs:478` | Aucun bouton de l’éditeur ne retire un composant ni ne change le parent d’une entité ; seul le pilotage à distance le peut. | M | auteur |  |
| S29-D16 | présent | `CasaEngine.Editor/Runtime/DebugTools/TransformGizmoComponent.cs:52` | Rien n’a été nettoyé : police Arial chargée pour rien par le gizmo, événement de copie sans abonné, paquet FontStashSharp inutile dans GizmoTools, repli jamais atteint. | S | corriger | H |
| S29-D21 | présent | `GizmoTool/Gizmo.cs:951` | En vue 2D, le mode rotation ne permet pas de tourner un sprite dans son plan ; les deux poignées offertes le font basculer hors du plan. | S | corriger | D |
| S29-D22 | présent | `CasaEngine.Editor/Runtime/EditorWorldOperations.cs:574` | Pendant un Play, renommer depuis la Hierarchy répond « réussi » alors que rien n’a changé. Aucun appelant actuel n’en souffre. | S | laisser |  |
| S29-D23 | présent | `CasaEngine.Editor/Runtime/Overlays/EditorHiddenEntityOverlayCollector.cs:45` | Une entité désactivée n’est pas dessinée, mais un clic à son emplacement la sélectionne ; cachée en plus, elle montre une boîte vide. | S | corriger | D |
| S29-D24 | présent | `CasaEngine.Editor/Runtime/Rendering/OverlayViewPipeline.cs:58` | Le contour de sélection annoncé n’est jamais dessiné : personne ne branche cette étape. Code mort, sans effet visible. | S | auteur |  |
| S29-D25 | présent | `CasaEngine.Editor/Controls/WorldViewportPanel.cs:2360` | Déposer trois sprites ensemble en vue 2D les empile presque : 2,5 pixels d’écart, selon l’orientation de la caméra 3D cachée. | S | corriger | D |
| S29-D27 | présent | `CasaEngine.Editor/Runtime/Rendering/OverlayViewPipeline.cs:17` | Le commentaire parle encore d’un symbole de compilation et d’une séparation de projets qui n’existent pas. Sans effet à l’exécution. | S | corriger | H |
| S30-D8 | présent | `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:107` | Lancer le Play réécrit encore la pose initiale des références du monde édité, malgré le commentaire « never touched ». Aucun effet visible établi ; le document le dit désormais. | S | laisser |  |
| S30-D9 | présent | `CasaEngine.Editor/GameEditor.cs:9615` | Ces trois lignes disent toujours PASS ; un échec n'apparaît qu'après 15 s sur une ligne unique, mais donne quand même le code 1. | S | laisser |  |
| S30-D12 | présent | `CasaEngine.EditorServices/PlayMode/EditorWorldSleepService.cs:8` | Le commentaire dit encore internes des méthodes devenues publiques ; aucun effet à l'exécution. | S | corriger | H |
| S31-D6 | présent | `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:582` | Inchangé : supprimer un fichier écrit AssetInfos.json hors de la suspension, donc l'éditeur relit tout le projet et refait toutes les vignettes. Lenteur sur un gros projet. | M | corriger | D |
| S31-D7 | présent | `CasaEngine.Editor/ContentBrowser/ContentBrowserItemQuery.cs:52` | La recherche descend toujours dans les dossiers cachés : chercher « ryu » après l'avoir supprimé montre la copie de la corbeille, que l'on peut ouvrir ou renommer. | S | corriger | D |
| S31-D10 | présent | `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:1628` | Entrée ouvre toujours le fichier sans lever Events.FileOpened. Sans effet : personne n'est abonné à cet événement. | S | laisser |  |
| S31-D11 | présent | `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:123` | Renommer hero.png en Hero.png laisse le champ ouvert sans explication ; pour un nom interdit ou déjà pris, seule la bordure change, le texte de l'erreur est jeté. | S | corriger | D |
| S31-D12 | présent | `CasaEngine.Editor/ContentBrowser/Views/GridView.cs:600` | Inchangé : brosses, textes et données d'image créés à chaque carte affichée ou survolée, et vue Détails sans virtualisation. Possible lenteur dans un dossier de plusieurs milliers de fichiers. | M | laisser |  |
| S31-D13 | présent | `CasaEngine.Editor/ContentBrowser/Views/DetailView.cs:37` | En vue Détails, on ne peut toujours choisir qu'un fichier : pas de suppression ni de copie en lot. Ctrl est lu directement au clavier, donc invisible pour l'automation. | M | auteur |  |
| S31-D14 | présent | `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:430` | Toujours pas de Dispose sur le panneau. Le panneau vit autant que l'éditeur : rien ne fuit pendant une session. | S | laisser |  |
| S31-D16 | présent | `CasaEngine.Editor/GameEditor.cs:6932` | Inchangé : modifier une image ou un texte hors de l'éditeur puis le rouvrir montre l'ancien contenu tant que l'onglet n'est pas fermé. | S | corriger | D |
| S31-D20 | présent | `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:875` | Les boutons Back, Forward, Parent folder et Refresh n'ont toujours ni texte ni infobulle quand leur icône est chargée. | S | corriger | D |
| S31-D23 | présent | `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:2816` | Inchangé : survoler un .tga, un .dds ou une image illisible affiche « loading... » pour toujours. | S | corriger | D |
| S32-D3 | en partie | `CasaEngine.Editor/GameEditor.Remote.cs:353` | Le fichier est maintenant réservé. Reste : un monde créé à distance, sans project.save ensuite, est absent du catalogue au prochain démarrage. | S | corriger | A |
| S32-D4 | en partie | `CasaEngine.Editor/GameEditor.Remote.cs:649` | Catalogue verrouillé : retour arrière correct, matériau compris. Reste : une exception d'un autre type laisse le fichier vide et l'entrée d'une particule ou d'un son. | S | laisser |  |
| S32-D5 | présent | `CasaEngine.Editor/Remote/EditorRemoteMaterialCommands.cs:140` | Un client MCP qui laisse passer les outils non destructifs réécrit les fichiers par material.save ou project.save sans demander ; et entity_asset.get, dit en lecture seule, exécute du code. | S | auteur |  |
| S32-D6 | présent | `CasaEngine.Editor/Remote/EditorRemoteReadCommands.cs:62` | Lire les diagnostics avec from_sequence rend toujours les dernières lignes : un script ne peut pas reprendre sa lecture. La limite est documentée depuis. | S | laisser |  |
| S32-D7 | présent | `Tools/CasaEngine.Editor.Cli/CliApp.cs:107` | Éditeur occupé plus de 120 s : le CLI répond « pas d'éditeur » (code 3), puis la commande s'exécute quand même plus tard. | M | corriger | G |
| S32-D10 | présent | `Tools/CasaEngine.Editor.Mcp/EditorConnection.cs:155` | Ouvrir un second éditeur pendant une session : les commandes suivantes de l'agent partent vers lui sans avertissement. Corrigé pour les jeux seulement. | S | corriger | G |
| S32-D11 | en partie | `CasaEngine.Remote/RemoteDispatcher.cs:163` | Le refus existe pour les commandes de jeu et de débogage. Côté éditeur, entity.create avec « parent » au lieu de « parent_id » crée encore l'entité à la racine. | S | corriger | G |
| S32-D12 | présent | `CasaEngine.Editor/GameEditor.cs:12350` | Avec --keep-open, un échec ne donne aucun code de sortie et la particule de test reste dans le projet. Documenté depuis, peut-être voulu. | S | laisser |  |
| S32-D13 | présent | `CasaEngine.Editor/GameEditor.cs:10116` | Le fichier de diagnostics est écrit avant la restauration : il ne dit pas si les fichiers ont bien été remis. | S | laisser |  |
| S32-D14 | présent | `CasaEngine.Editor/Remote/EditorRemoteParticleCommands.cs:107` | Disque plein pendant particle.create : l'agent reçoit « argument invalide » au lieu d'un échec d'écriture. | S | corriger | G |
| S33-D1 | en partie | `CasaEngine.Launcher/Program.cs:30` | Sans argument, l'usage s'affiche. Mais le fichier n'est pas vérifié, et lancer avec « jeu.json » sans dossier fait planter : chemin vide. | S | corriger | F |
| S33-D2 | présent | `CasaEngine.Demos/DemosGame.cs:124` | Lancer les démos depuis un autre dossier que celui de l'exécutable : le projet n'est pas trouvé. | S | corriger | I |
| S33-D4 | en partie | `Projects/SandBoxGame/SandBoxGame.cs:54` | Le dessin mort est retiré. La texture dépend encore du dossier courant, n'est pas libérée, et le projet n'a pas de README. | S | laisser |  |
| S33-D5 | présent | `CasaEngine.Demos/PlayerComponent.cs:83` | Garder la touche enfoncée dans la démo de carte : l'animation change à chaque image au lieu d'une fois par appui. | S | corriger | I |
| S33-D6 | présent | `CasaEngine.Demos/Demos/TileMapDemo.cs:135` | La démo charge encore des sprites dont elle ne se sert pas ensuite. | S | corriger | H |
| S33-D7 | présent | `CasaEngine.Demos/Demos/LoadingAModelDemo.cs:39` | La démo de chargement d'un modèle renvoie à la page des polices ; quatre autres démos renvoient aussi à une page d'un autre sujet. | S | corriger | H |
| S33-D8 | présent | `CasaEngine.Demos/Demo.cs:29` | Les cinq démos citées n'indiquent toujours aucune page de documentation. Le champ n'est pas obligatoire. | S | laisser |  |
| S33-D9 | présent | `CasaEngine.Demos/Demos/SkinnedTintBlendDemo.cs:92` | Le texte du menu décrit trois états alors que la démo en montre six ; la copie bleue transparente n'y est pas annoncée. | S | corriger | H |
| S33-D10 | présent | `CasaEngine.Demos/DemoFrameStats.cs:12` | Le commentaire décale d'une image la fenêtre mesurée (100 à 699 au lieu de 101 à 700). Le calcul est juste. | S | corriger | H |
| S33-D11 | présent | `CasaEngine.Demos/CasaEngine.Demos.csproj:47` | Cinq images sont copiées à chaque build alors qu'aucune démo ne les utilise. | S | corriger | H |
| S33-D12 | présent | `CasaEngine.Demos/Demos/TileMapDemo.cs:88` | Si la carte manque dans le catalogue, la démo plante avec une erreur qui ne nomme pas le fichier. | S | laisser |  |

### Question : 91

| N° | État | Endroit | Ce qui se passe | Taille | Conseil | Lot |
|---|---|---|---|---|---|---|
| S01-D18 | présent | `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs:21` | Lancer le jeu avec « Jeu.json », sans dossier, donne un chemin de projet vide, car .NET rend une chaîne vide et non null : le repli ne sert pas. | S | corriger | F |
| S01-D20 | en partie | `CasaEngine/Core/Logging/FileLogger.cs:32` | La liste des journaux est protégée, mais FileLogger écrit toujours sans verrou : deux threads qui journalisent ensemble peuvent mêler ou perdre des lignes de log.txt. | S | corriger | I |
| S01-D21 | présent | `CasaEngine/Framework/Application/GameManager.cs:1021` | Au retour dans un monde endormi, le temps passé à reconstruire les vues est rejoué : le monde repris peut avancer de plusieurs pas d’un coup. | S | auteur |  |
| S01-D23 | présent | `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs:143` | « "Mode": 1 » dans le fichier de projet est accepté sans erreur et choisit un mode par son numéro, au lieu d’être refusé. | S | corriger | F |
| S02-D10 | présent | `CasaEngine/Framework/Scene/Entities/Entity.cs:1491` | Un modèle placé sous un sprite, une tilemap ou une vidéo n’est pas dessiné, sans message. Personne n’a tranché la règle. | M | auteur |  |
| S02-D18 | en partie | `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:224` | Les entités enfants sont écrites et relues. Reste : une entité désactivée est enregistrée sans cette information et revient active au chargement. | S | auteur | A |
| S02-D19 | présent | `CasaEngine.Editor/Controls/EntityAssetEditorPanel.cs:343` | L’aperçu fait vivre l’entité même qui sera enregistrée : ce qu’un composant change en tournant peut être écrit dans le fichier. | M | auteur |  |
| S03-D12 | présent | `CasaEngine/Framework/Rendering/PixelPerfectDiagnostics.cs:53` | L’affichage dit « PixelPerfect: OK » alors que l’image finale est étirée d’un facteur non entier ; après un changement de caméra, plus aucun avertissement. | S | auteur |  |
| S03-D13 | présent | `CasaEngine/Framework/Scene/Entities/Components/CameraComponent.cs:260` | Un fichier de caméra avec un viewport en x ou y non nul décale le clic dans la scène. Il faut l’écrire à la main : l’audit n’en a vu aucun. | S | corriger | I |
| S03-D14 | en partie | `CasaEngine/Framework/Rendering/RenderPipeline.cs:538` | Une version sans allocation existe, mais le rendu de chaque vue utilise encore l’ancienne : un petit tableau par vue et par image quand une cible est liée. | S | corriger | E |
| S03-D16 | présent | `CasaEngine/Framework/Scene/Entities/Components/Follow2dCameraComponent.cs:54` | Copier une caméra qui suit déjà un personnage garde la référence à celui de l’original, même dans un autre monde. | S | auteur |  |
| S03-D19 | présent | `CasaEngine.Demos/Demos/ViewManagerSandbox.cs:77` | Dans la démo ViewManagerSandbox, le quadrant « à la demande » devient blanc au lieu de garder son image : rien ne conserve ses pixels à l’écran. | M | auteur |  |
| S04-D11 | présent | `CasaEngine/Framework/Input/InputRouter.cs:185` | Dans un jeu, une interface modale coupe toute entrée du jeu, car seule une source de repli existe. Peut-être voulu ; personne n’a tranché. | S | auteur |  |
| S04-D14 | présent | `CasaEngine/Engine/Input/KeyButton.cs:57` | Une action « n’importe quelle touche » n’est pressée qu’une image, même si la touche est tenue. Personne n’a dit si c’est voulu. | S | auteur |  |
| S05-D4 | présent | `CasaEngine/Framework/Application/Components/Physics/PhysicsWorld.cs:93` | Dans l’éditeur, un objet statique perd la masse saisie dès que son corps est créé, et la sauvegarde écrit 0. En monde 2D, les facteurs sont aussi remplacés. | M | corriger | A |
| S05-D5 | en partie | `CasaEngine/Framework/Scene/Entities/Components/SpriteCollisionHelper.cs:46` | Le moteur passe maintenant une pose sans échelle. Seule l’ancienne méthode publique garde la faute, pour un jeu qui l’appellerait avec un sprite tourné et agrandi. | S | laisser |  |
| S05-D6 | présent | `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs:451` | Un balayage de forme traverse toute plate-forme de type Kinetic, même si son profil bloque tout. Ce n’est écrit ni sur l’API ni dans une décision. | S | auteur |  |
| S05-D8 | présent | `CasaEngine/Engine/Physics/PhysicsEngineSettings.cs:15` | La gravité par défaut est 9,87 pour les corps et 9,81 pour les personnages et les particules : faute de frappe probable, personne n’a tranché. | S | auteur |  |
| S06-D1 | présent | `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs:513` | Sur un walk mesh, un déplacement par root motion bouge le personnage sans changer son triangle : il peut traverser un mur ou se bloquer au pas suivant. | M | auteur | B |
| S06-D7 | présent | `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.WalkMesh.cs:735` | Sur un walk mesh, relâcher la direction arrête le personnage d’un coup : le réglage Deceleration ne sert pas. Personne n’a dit si c’est voulu. | S | auteur |  |
| S06-D10 | présent | `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.WalkMesh.cs:279` | Un personnage posé un peu sous le walk mesh reste figé pour toujours, sans gravité ni message. | S | auteur |  |
| S07-D8 | présent | `CasaEngine/Framework/Scripting/GameplayProxy.cs:63` | Un état de script auquel manque « name » perd aussi son « id », sans avertissement. La tolérance est écrite dans le code ; l’auteur n’a pas tranché. | S | auteur |  |
| S08-D3 | présent | `CasaEngine/Framework/SaveGames/SaveGameFileStorage.cs:254` | Si le joueur n’a pas le droit de lire le dossier, supprimer une sauvegarde répond « absente » au lieu d’une erreur, sans journal. | S | auteur |  |
| S09-D5 | présent | `CasaEngine/Framework/Assets/ElementFactory.cs:455` | Toujours aucun verrou sur ce dictionnaire partagé. Deux fils qui demandent en même temps des types dérivés pourraient l'abîmer ; aucun appel concurrent réel n'est prouvé. | S | laisser |  |
| S09-D14 | présent | `CasaEngine/Framework/Assets/AssetContentManager.cs:254` | L'instance remplacée quitte toujours le collecteur sans être libérée. Enregistrer souvent un sprite dans l'éditeur garde ses prises sur les textures jusqu'à la fermeture. | M | laisser |  |
| S09-D18 | présent | `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:107` | Sérialiser un monde modifie toujours ses références d'entités. Un instantané pris pour l'historique change donc le monde ; aucun effet fautif constaté. | S | laisser |  |
| S10-D13 | présent | `CasaEngine/Framework/Rendering/Draw/ShadowPass.cs:92` | Le test est inchangé. Le compilateur copie la file du matériau : l'écart n'apparaît que si du code change Queue après compilation ; l'objet garderait alors ou perdrait son ombre à tort. | S | corriger | I |
| S10-D14 | présent | `CasaEngine/Framework/Rendering/Draw/RenderPass.cs:176` | Seulement sans sous-maillage : un modèle en bande de triangles serait dessiné au tiers. Aucun importateur du moteur n'en produit ; il faudrait un fichier .model écrit autrement. | S | laisser |  |
| S11-D3 | en partie | `CasaEngine/Framework/Rendering/Environment/WorldEnvironmentSettings.cs:95` | Le monde relu en place est corrigé : la version augmente. Reste : un script qui change une propriété sans appeler MarkDirty ne voit aucun changement à l'écran. | S | laisser |  |
| S11-D12 | présent | `CasaEngine/Framework/Rendering/Environment/PhysicalAtmosphereSettings.cs:10` | Les deux conventions opposées restent, sans commentaire ici. Copier la direction de la lumière dans l'atmosphère place le soleil du mauvais côté. | S | auteur |  |
| S12-D10 | présent | `CasaEngine/Framework/Materials/Runtime/UnlitTextureMaterial.cs:35` | Un modèle à couleurs de sommet avec un matériau non éclairé s'affiche toujours sans ses couleurs et sans message. Le repli vers les noms de l'autre effet reste aussi. | M | auteur |  |
| S12-D12 | présent | `CasaEngine.Editor/Runtime/EditorShaderSourceHotReloadService.cs:131` | Enregistrer un shader intégré fige l'éditeur le temps de la compilation. Ne concerne que ceux qui modifient les shaders du moteur. | M | laisser |  |
| S12-D20 | présent | `CasaEngine/Framework/Rendering/Shaders/ShaderVariantLibrary.cs:329` | Un effet de projet sans technique transparente ou à découpe est dessiné opaque sans aucun message : l'auteur voit une vitre pleine sans savoir pourquoi. | S | auteur |  |
| S13-D13 | présent | `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs:343` | Les ombres des modèles animés sont dessinées par ce rappel puis encore à la vidange du rendu animé : même image, mais travail en double pour chaque personnage. | S | auteur |  |
| S13-D15 | présent | `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs:162` | Un glTF à deux peaux qui partagent un os avec des poses de liaison différentes affiche le second maillage déformé, sans avertissement. | M | auteur |  |
| S14-D21 | présent | `CasaEngine/Framework/Animations/RetargetProcessor.cs:73` | Si les deux squelettes ont des axes différents, les déplacements des os enfants partent dans la mauvaise direction. Personne n'a répondu ; aucun code du jeu n'utilise encore ce retargeting. | M | auteur |  |
| S14-D22 | présent | `CasaEngine/Framework/Animations/MorphVertexApplicator.cs:76` | Question sans réponse. Un programme qui fournirait des déplacements, comme glTF, verrait le maillage s'effondrer. Le lecteur glTF ne remplit pas ces cibles skinnées ; il ne sert que les modèles statiques. | S | auteur |  |
| S14-D24 | présent | `CasaEngine/Framework/Animations/AnimationController.cs:678` | Clip de marche en boucle dont la racine avance : au tour, le personnage revient d'un coup en arrière de toute la distance parcourue. Écrit dans le guide, non observé faute de clip. | M | corriger | B |
| S15-D11 | présent | `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:86` | Un sprite PSX semi-transparent posé comme sprite statique est dessiné opaque. Le commentaire et le guide disent la limite ; aucune réponse de l'auteur trouvée. | M | auteur |  |
| S15-D14 | présent | `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:187` | Question sans réponse. Deux périphériques graphiques dans un même processus partageraient ces états ; l'éditeur et les tests n'en montrent qu'un à la fois. Refus par MonoGame non vérifié. | S | laisser |  |
| S15-D17 | présent | `CasaEngine.Editor/ContentBrowser/Services/SpriteSceneThumbnailRenderer.cs:290` | Sprite modifié mais non enregistré : si sa vignette est refaite, une entité créée ensuite montre la version du disque, pas les modifications. Déduit du code, non observé. | S | corriger | A |
| S15-D18 | présent | `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:789` | Deux sprites de même nom : enregistrer l'un change aussi l'image des entités qui utilisent l'autre dans le monde ouvert, jusqu'au rechargement. | S | corriger | A |
| S15-D22 | présent | `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:853` | Un sprite trié dont la clé vaut exactement la valeur par défaut, mêlé à des sprites sans clé, peut rendre l'ordre de dessin imprévisible. Très rare : l'identifiant devrait valoir zéro. | S | laisser |  |
| S15-D26 | présent | `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:467` | Un composant posé sous un sprite statique n'apparaît pas à l'écran, alors qu'il est mis à jour. Un commentaire et le guide le disent, sans réponse de l'auteur. | S | auteur |  |
| S15-D28 | présent | `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:799` | Après l'enregistrement d'un sprite, l'entité garde ses données sans les compter. Elles restent valides en mémoire ; seul le suivi du gestionnaire est faux. Effet visible non trouvé. | S | laisser |  |
| S15-D29 | présent | `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:1028` | Les deux passes d'un sprite PSX trié ont la même clé : leur ordre n'est pas garanti. Comme elles touchent des pixels différents, l'image seule ne change pas. | S | laisser |  |
| S16-D15 | présent | `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs:170` | Question sans réponse : tête de lecture posée à la fin d'une boucle, on voit la dernière clé et non le début ; un test fixe ce choix. | S | auteur |  |
| S16-D16 | présent | `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:462` | Question sans réponse : une image ou une arme attachée comme composant enfant d'un sprite animé n'est jamais dessinée. | S | auteur |  |
| S17-D5 | présent | `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:419` | Un sprite placé sous une carte est mis à jour mais jamais dessiné, et maintenant son ombre non plus. Question sans réponse. | S | auteur |  |
| S17-D8 | en partie | `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:1536` | La rotation du volume est appliquée. Le profil de collision écrit dans un tileset reste sans effet et sans message. | S | auteur |  |
| S17-D9 | présent | `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:1520` | Une carte déplacée en jeu laisse ses murs invisibles à l'ancienne place. Question sans réponse. | M | auteur | B |
| S17-D10 | présent | `CasaEngine/Framework/Assets/TileMap/TileMapDepthSettings.cs:55` | Régler l'ancre de tri ou « spawnAsEntity » d'une couche ne change rien : ces réglages sont lus et jamais utilisés dans le dépôt. | S | auteur |  |
| S17-D15 | présent | `CasaEngine.EditorServices/Tiled/TiledMapImporter.cs:905` | Une carte Tiled au format XML simple, avec des cases vides sans « gid », serait refusée. Ce que Tiled écrit vraiment n'a pas été vérifié. | S | corriger | I |
| S17-D18 | présent | `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:212` | Dupliquer une carte créée par code, sans asset : casser une tuile dans la copie la casse aussi dans l'original. Cas rare. | S | laisser |  |
| S18-D3 | présent | `CasaEngine/Framework/Application/Components/ScrollingLayerComponent.cs:63` | En pas fixe, après un ralentissement, deux mises à jour précèdent un dessin : une couche additive est mélangée deux fois, donc trop claire. Accepté seulement pour les quads d'effet. | S | auteur | B |
| S18-D4 | présent | `CasaEngine/Framework/Application/Components/ScrollingLayerComponent.cs:371` | Le commentaire dit que le rectangle de découpe de l'écran n'est pas utilisé, or il l'est. Sans doute sans effet visible : le découpage semble désactivé dans ces états (non vérifié). | S | laisser |  |
| S18-D10 | présent | `CasaEngine/Framework/Rendering/CellularLayers/CellularLayerService.cs:149` | Donner une liste de couches vide fait quand même avancer le compteur de vague. On ne sait pas si le jeu d'origine fait pareil. | S | auteur |  |
| S18-D11 | présent | `CasaEngine/Framework/Rendering/CellularLayers/CellularLayerService.cs:474` | Une cellule animée proche du bas de la planche lit des lignes hors de l'image. On ne sait pas si le jeu d'origine revient en haut. | S | auteur |  |
| S19-D13 | présent | `CasaEngine/Framework/Particles/Runtime/ParticleRuntimeModuleInterfaces.cs:120` | Un dégradé posé comme couleur de naissance ne montre que sa première couleur : toutes les particules naissent identiques. Question sans réponse écrite trouvée. | S | auteur |  |
| S19-D14 | présent | `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs:470` | Boucle inchangée. Qu'elle crée ou non un objet à chaque groupe de particules dépend de MonoGame, non vérifié ici. Au pire quelques octets par image. | S | laisser |  |
| S20-D7 | présent | `CasaEngine/Framework/Audio/Software/SoftwareMixer.cs:947` | Question sans réponse : volume et côté peuvent venir de deux images différentes pendant un bloc, sans doute inaudible. | S | laisser |  |
| S20-D11 | présent | `CasaEngine.Editor/Remote/EditorRemoteSoundCommands.cs:113` | Question sans réponse : une commande dite en lecture seule ouvre un onglet dans l'éditeur ; sa description le dit. | S | auteur |  |
| S20-D12 | présent | `CasaEngine/Framework/Audio/Backends/SoftwareAudioBackend.cs:47` | Question sans réponse : si le fil sonore prend du retard, le jeu peut se figer jusqu'à 100 ms par commande. | S | laisser |  |
| S20-D17 | présent | `CasaEngine.Editor/Controls/SoundAssetInspectorPanel.cs:310` | Question sans réponse : cliquer Reload efface sans demander les réglages non enregistrés du son ; le mixeur et les particules refusent. | S | auteur | A |
| S21-D4 | présent | `CasaEngine/Framework/Scene/Entities/Components/VideoSpriteComponent.cs:180` | Le code confirme : charger un monde dans l'éditeur cache l'entité vidéo, et l'enregistrer ajoute is_visible: false. Le jeu ignore cette valeur ; il reste une différence inutile dans git. | S | laisser |  |
| S22-D4 | présent | `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs:1098` | Une entrée de la liste d'actions qui n'est pas un objet disparaît sans message en jeu. La spec le permet et l'éditeur refuse d'enregistrer un tel fichier. | S | auteur |  |
| S22-D8 | présent | `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:1894` | Un son introuvable est noté dans le journal et la cinématique continue, alors qu'un écran ou une vidéo introuvable l'arrête. À confirmer par l'auteur. | S | auteur |  |
| S22-D9 | présent | `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:3466` | ExitOnInput n'attrape qu'un type d'erreur : un fichier de touches abîmé qui en lève un autre pourrait laisser la cinématique bloquée en lecture. Cas non reproduit. | S | corriger | F |
| S23-D13 | présent | `CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs:1174` | Un nom de personnage qui contient des crochets passe tel quel dans la mise en forme de l'interface et peut être mal affiché. Non essayé. | S | corriger | I |
| S23-D14 | présent | `CasaEngine/Framework/Dialogue/Yarn/YarnDialogueRunner.cs:133` | Arrêter le lanceur ferme aussi un dialogue ouvert par quelqu'un d'autre sur le même affichage. Question sans réponse. | S | auteur |  |
| S24-D23 | présent | `CasaEngine/Framework/Rendering/DefaultUICompositionService.cs:50` | Un overlay qui ne fixe pas ses états hérite de ceux de l'interface et peut s'afficher mal. Question sans réponse de l'auteur. | S | auteur |  |
| S24-D24 | présent | `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:651` | L'éditeur n'écrit que world_attachments et garde les autres clés. Une réécriture complète de l'asset perdrait encore un champ mal formé ; question sans réponse. | S | auteur |  |
| S24-D30 | présent | `CasaEngine.EditorServices/ScreenEditor/Factory/UIScreenNodeFactory.cs:91` | Sélectionner le premier texte d'une liste puis ajouter un bouton : il arrive en dernier, pas juste après le texte. Question sans réponse. | S | auteur |  |
| S25-D20 | présent | `CasaEngine/Framework/AI/Navigation/GridPathfinder2D.cs:158` | Question sans réponse : l'agent va d'abord au centre de sa case, parfois à reculons, et s'arrête au centre de la case visée. | S | auteur |  |
| S25-D27 | présent | `CasaEngine/Framework/AI/Navigation/SteeringPhysicsBridgeComponent.cs:77` | Question sans réponse : une entité qui porte les deux ponts est déplacée deux fois par pas, sans avertissement. | S | auteur |  |
| S25-D30 | présent | `CasaEngine/Framework/AI/Navigation/NavigationGrid2D.cs:76` | Question sans réponse : une carte posée ailleurs qu'à l'origine donne des chemins décalés. | S | auteur |  |
| S26-D5 | présent | `CasaEngine/Framework/Scene/World/World.cs:2226` | Question sans réponse : un composant IMessageable ajouté à une entité déjà dans le monde ne reçoit aucun message, sauf inscription à la main. | S | auteur |  |
| S28-D14 | présent | `CasaEngine.Editor/GameEditor.cs:450` | Le clavier est toujours lu fenêtre inactive (effet réel non vérifié). Seul ajout : raccourcis bloqués derrière une fenêtre modale (fa7e6cc84). Personne n'a répondu à la question. | S | corriger | I |
| S29-D3 | présent | `CasaEngine.Editor/Controls/WorldViewportPanel.cs:2037` | Un .entity déposé dans la vue devient une copie : modifier ensuite le fichier ne change pas l’objet posé. Aucune décision de l’auteur trouvée. | S | auteur |  |
| S29-D19 | présent | `CasaEngine.Editor/Controls/ComponentEditors/CameraComponentEditor.cs:42` | On peut saisir un plan proche plus loin que le plan lointain : l’éditeur l’accepte sans message, puis refuse de piloter la caméra. | S | corriger | D |
| S29-D20 | présent | `GizmoTool/Gizmo.cs:1` | Le dossier Licences ne cite pas ce gizmo et n’a pas le texte Ms-PL correspondant. À régler avant toute diffusion. | S | auteur |  |
| S30-D7 | présent | `CasaEngine.Editor/Inspector/DocumentInspectorHistory.cs:210` | Pendant le Play, modifier un sprite ou un son dans l'Inspector s'applique sans pouvoir être annulé ; une entité, elle, est refusée. Question sans réponse de l'auteur. | S | auteur |  |
| S30-D11 | présent | `CasaEngine/Framework/Application/GameManager.cs:1041` | Après une partie passée dans un monde d'une autre résolution, Stop garde cette résolution virtuelle. Effet visible dans l'éditeur non établi. Question sans réponse. | S | auteur |  |
| S31-D8 | présent | `CasaEngine.Editor/ContentBrowser/Services/ContentBrowserTrashService.cs:45` | Les fichiers supprimés restent sans limite dans le projet, session après session. Seules les copies de réimport ont une règle de nettoyage. | M | auteur |  |
| S31-D15 | présent | `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:1034` | MGUI ne sélectionne pas le nœud au clic droit (lu dans l'autre clone) : clic droit sur B alors que A est choisi, puis Delete, propose de supprimer A. « Open » ne fait rien. | S | corriger | A |
| S31-D17 | présent | `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:1525` | Chemins toujours comparés sans normaliser les séparateurs : supprimer un fichier inscrit « Meshes/a.mesh » laisserait son entrée au catalogue. Aucun catalogue de ce type connu. | S | corriger | A |
| S31-D18 | présent | `CasaEngine.Editor/ContentBrowser/Services/SpriteSceneThumbnailRenderer.cs:283` | Dupliquer un sprite garde l'identifiant de l'original dans la copie ; sa vignette remplace alors l'original en mémoire. Déplacer une police sans ses pages casse son image. | M | auteur | A |
| S31-D19 | présent | `CasaEngine.Editor/Controls/AssetPreviewPanel.cs:128` | Le code montre toujours une image grise pour un binaire carré, alors qu'ADR-0307 dit « vue texte ». Aucune réponse trouvée : il suffit de corriger l'ADR ou le code. | S | auteur |  |
| S31-D22 | présent | `CasaEngine.Editor/GameEditor.cs:8548` | Renommer un fichier met une étoile sur l'onglet Content Browser ; Ctrl+S ne l'efface pas, alors que tout est déjà écrit sur le disque. | S | auteur |  |
| S32-D8 | présent | `CasaEngine.Remote/RemoteServer.cs:290` | Quatre clients bloqués qui ne lisent plus leur réponse rendraient l'éditeur injoignable. Comportement réel du tube Windows non vérifié ; question sans réponse. | S | corriger | G |
| S32-D9 | présent | `CasaEngine.Editor/GameEditor.Remote.cs:56` | Seule la cible de rendu est remise après une capture ; aucun effet visible établi. Question sans réponse. | S | laisser |  |

### Sur une branche non fusionnée, ou à vérifier à l'écran

| N° | Gravité | État | Où | Note |
|---|---|---|---|---|
| S01-D14 | Mineur | sur une branche | xcasadio/editor-script-unload 2c30eacea | Un monde vidé qu’une vue montre encore reçoit une physique vide, simulée pour rien et gardée en mémoire. Corrigé seulement sur la branche citée (commit « wip »). |
| S02-D8 | Question | sur une branche | feat/visibility-index 9fc711df5 | La branche supprime tout l’octree et le remplace par un index à plat. Sur main, le code fautif est encore là. |
| S02-D9 | Mineur | sur une branche | feat/visibility-index 9fc711df5 | La branche supprime l’octree et ces déplacements différés. Sur main, l’arbre est encore parcouru pour rien à chaque image. |
| S04-D10 | Mineur | sur une branche | xcasadio/dbz-engine-union-main (ADR-0483) | Quand le jeu reprend l’entrée, une touche tenue compte comme « vient d’être pressée » et une action liée au mouvement de souris fait un bond. La branche ne mesure plus de mouvement ni de nouvel appui au retour des entrées. |
| S12-D14 | Question | à vérifier à l’écran | `CasaEngine/Content/Shaders/DebugSolidColor.fx:31` | Le shader ne convertit toujours pas sa couleur. Il sert aux poignées pleines du gizmo : comparer leurs couleurs dans un monde en pipeline linéaire et dans un monde classique. |
| S12-D24 | Question | à vérifier à l’écran | `CasaEngine.Demos/Demos/MaterialDemo.cs:316` | La démo n'a pas changé sur ce point. Lancer MaterialDemo et chercher le disque vert découpé et le cube de verre translucide. |
| S13-D10 | Question | sur une branche | feature/skinned-pbr, en pause depuis le 2026-11-26 | Un personnage glTF rouge sans image s'affiche blanc, et ses cartes de relief ou de métal sont ignorées, sauf matériau posé par code. Question toujours sans réponse. |
| S16-D14 | Question | sur une branche | d74579341 (xcasadio/animation2d-event-at-zero) | Sur main un événement placé à 0 s ne part jamais ; la branche le déclenche au lancement et à chaque tour de boucle, spec comprise. |

## 4. Points importants sans fiche de défaut

Ces points viennent du rapport final, de la passe transverse ou des fiches de système.

| Point | État au `c8050e70e` |
|---|---|
| Lancers de rayon non écrits de la physique (`NearBodyWorldRayCast`, `WorldRayCast`) | Corrigé : supprimés (e0c4015c6). |
| Boîte noire de `BackBufferPresenter` | Sans objet : classe supprimée (ADR-0502). |
| Projet `CasaEngine.DotNetCompiler` sans usage | Sans objet : supprimé. |
| Puce sonore PSX et ses questions | Sans objet : supprimée (87a2aac82). |
| Guide de l'Inspector non réalisé | Corrigé : le guide est marqué « Implemented ». |
| Test d'allocation instable (tâche 7.1) | Suivi sous S06-D11. |
| Seconde passe de vérification des documents (tâche 7.3) | Toujours ouverte (🧪). |
| Une file de priorité lève `NotImplementedException` | Toujours présent : `CasaEngine/Core/Collections/PriorityQueue.cs:372`. S, laisser. |
| Membres `[Obsolete]` | Toujours présents : `CasaEngine/Framework/Scene/Entities/Entity.cs:392`, `EntityComponent`, `SoundEffectLoader`. S, laisser. |
| TODO de `World.cs:882` et de `OctreeNode.cs:289` | Toujours présents. Le chantier `feat/visibility-index` travaille sur cette zone. |
| Bloc TODO de `RiggedModel.cs:11` et `Initialize` vide de `ForwardRenderPipeline.cs:108` | Toujours présents. S, lot H. |
| 16 `NotImplementedException` dans le rendu de l'UI | Toujours présents : ce sont des gardes sur des valeurs non prévues. Laisser. |
| Aucun README pour RPGDemo, aucun `global.json` | Toujours absents. S, laisser. |
| ADR-0173 toujours `Proposed` | Toujours vrai. S, à accepter par l'auteur. |
| Un modèle déplacé par la démo `MovingAnEntityDemo` reste classé fixe | Non tranché par la lecture. Lié à `feat/visibility-index`. |
| Souris en pixels de fenêtre contre pixels virtuels de l'UI dans une vue tamponnée | Non tranché par la lecture. À regarder à l'écran. |

Les fichiers `*-design-notes.md` décrivent des fonctions non réalisées. Une recherche n'y a trouvé aucun défaut de plus.

## 5. Doublons de code et imitations PSX

Ce ne sont pas des bugs. Ils sont comptés à part. Pour 107 doublons de code et 25 imitations, seul un script a vérifié que les lignes citées existent encore. Les simples candidats au doublon ne sont pas repris.

| Sorte | corrigé | corrigé en partie | toujours présent | sans objet | décidé | Total |
|---|---|---|---|---|---|---|
| Doublons de fonctions constatés | 6 | 0 | 21 | 0 | 0 | 27 |
| Doublons de code constatés | 8 | 2 | 146 | 1 | 0 | 157 |
| Imitations PSX établies | 0 | 0 | 33 | 9 | 0 | 42 |
| Imitations PSX supposées | 0 | 1 | 26 | 3 | 1 | 31 |

- Doublons corrigés ou sans objet : S03-X3, S12-X2, S25-X1, S25-X3, S26-X1, T15, S01-X4, S02-X7, S16-X1, S16-X2, S20-X1, S25-X4, S29-X5, S34-X4, T9. En partie : S03-X2, S29-X1. Tous les autres sont encore là.
- Imitations PSX sans objet : S20-P1, S20-P2, S20-P3, S20-P4, S20-P5, S20-P6, S20-P7, S20-P8, S33-P1. Toutes venaient de la puce sonore supprimée.
- Suppositions closes : S03-H3, S18-H1, S22-H1, S25-H3. En partie : S07-H1.
- **Sept suppositions encore présentes contredisent la règle de l'auteur du 2026-12-22** (tout avance avec le temps écoulé, `openspec/config.yaml:37`) : S04-H1 et S04-H2 (axes d'entrée), S05-H2 (pas de physique perdus), S06-H1 (saut), S18-H3 (démo des couches), S25-H1 et S25-H2 (steering). Ce sont des écarts de comportement, donc plus importants que le reste de cette partie. Conseil : corriger.

## 6. Constats nouveaux

Vus pendant ce contrôle, absents des revues et des totaux.

| Constat | Endroit | Taille | Conseil |
|---|---|---|---|
| Le launcher échoue avec un nom de projet sans dossier (suite de S01-D18 et S33-D1) | `CasaEngine.Launcher/Program.cs:30` | S | corriger, lot F |
| Les préférences, la disposition et l'état des vues sont écrits sans l'écriture sûre utilisée ailleurs : une coupure peut abîmer le fichier | `EditorPreferencesStore` | S | corriger, lot A |
| La sauvegarde ne rattrape que trois types d'erreur | éditeur | S | corriger, lot A |
| Un commentaire dit que les sons n'ont pas d'historique | `CasaEngine.Editor/GameEditor.Remote.cs:572` | S | corriger, lot H |
| Trois documents disent encore que les entités enfants ne sont pas enregistrées ; elles le sont depuis fce59d64c | `docs/engine/world-and-entities.md:283`, `docs/editor/world-and-entities-editor.md:11`, `docs/architecture/world-and-entities.md:239` | S | corriger, lot H |
| Le guide des sprites de l'éditeur se contredit sur la rotation des collisions | `docs/editor/sprites-editor.md:107` | S | corriger, lot H |
| Le guide des sprites décrit S15-D3 et S15-D7 comme non corrigés | `docs/engine/sprites.md:214` | S | corriger, lot H |
| Le guide des écrans d'UI semble décrire des défauts corrigés | `docs/engine/ui-screens.md:280` | S | à relire, lot H |
| ADR-0313 et ADR-0363 sont encore `Proposed` alors que leur contenu est réalisé | `docs/decisions/` | S | auteur |

## 7. Lots proposés

| Lot | Sujet | Points | Taille des points (S, M, L) |
|---|---|---|---|
| A | Données perdues ou écrites au mauvais endroit (18) | S05-D4, S02-D18, S28-D6, S28-D7, S28-D8, S28-D17, S28-D18, S09-D3, S09-D20, S15-D17, S15-D18, S15-D32, S31-D15, S31-D17, S31-D18, S32-D3, S20-D17, S01-D26 | 13, 5, 0 |
| B | Résultat faux en jeu, sans message (24) | S19-D7, S19-D8, S14-D24, S14-D26, S06-D1, S06-D2, S06-D3, S06-D9, S25-D16, S25-D17, S25-D19, S05-D11, S05-D14, S02-D12, S02-D13, S02-D15, S02-D23, S07-D1, S07-D5, S17-D9, S16-D9, S16-D10, S18-D3, S23-D15 | 15, 9, 0 |
| C | Scripts dans l’éditeur (6) | S07-D2, S07-D3, S07-D4, S07-D9, S07-D10, S07-D11 | 5, 0, 1 |
| D | Confort de l’éditeur (30) | S29-D10, S29-D11, S29-D12, S29-D14, S29-D19, S29-D21, S29-D23, S29-D25, S28-D9, S28-D12, S28-D21, S28-D23, S28-D10, S31-D6, S31-D7, S31-D11, S31-D16, S31-D20, S31-D23, S09-D17, S09-D22, S09-D25, S24-D28, S16-D23, S20-D15, S17-D17, S17-D23, S15-D31, S15-D33, S02-D22 | 26, 4, 0 |
| E | Mémoire et ressources GPU (17) | S11-D4, S11-D8, S11-D11, S03-D6, S03-D7, S03-D14, S10-D10, S13-D4, S13-D5, S15-D12, S15-D15, S24-D14, S01-D13, S01-D15, S12-D1, S12-D15, S20-D3 | 14, 3, 0 |
| F | Fichiers invalides : message qui nomme le fichier et la clé (30) | S01-D9, S01-D18, S01-D23, S33-D1, S02-D5, S04-D12, S06-D5, S06-D6, S09-D11, S09-D13, S09-D15, S09-D23, S12-D2, S14-D14, S14-D16, S16-D7, S16-D11, S17-D7, S17-D12, S17-D14, S19-D2, S19-D18, S20-D2, S20-D4, S22-D9, S23-D5, S23-D6, S23-D7, S23-D10, S24-D22 | 30, 0, 0 |
| G | Pilotage à distance (10) | S32-D7, S32-D8, S32-D10, S32-D11, S32-D14, S19-D6, S19-D16, S20-D10, S22-D15, S12-D22 | 9, 1, 0 |
| H | Code mort, commentaires, textes de démo (36) | S01-D10, S01-D11, S01-D27, S03-D8, S03-D18, S04-D6, S04-D7, S04-D8, S04-D9, S04-D16, S05-D13, S05-D17, S09-D12, S10-D11, S11-D16, S12-D25, S15-D19, S16-D19, S16-D20, S16-D24, S17-D11, S18-D8, S19-D11, S21-D3, S24-D4, S24-D17, S24-D25, S28-D26, S29-D16, S29-D27, S30-D12, S33-D6, S33-D7, S33-D9, S33-D10, S33-D11 | 36, 0, 0 |
| I | Petits correctifs restants (52) | S01-D12, S01-D17, S01-D20, S01-D25, S02-D11, S02-D14, S02-D20, S02-D24, S03-D9, S03-D13, S03-D17, S04-D13, S05-D9, S05-D15, S05-D16, S05-D19, S06-D4, S06-D8, S08-D4, S10-D13, S10-D16, S12-D11, S13-D8, S13-D9, S13-D12, S14-D7, S14-D11, S14-D12, S14-D13, S14-D25, S16-D22, S17-D13, S17-D15, S17-D19, S18-D6, S19-D10, S21-D1, S22-D6, S23-D8, S23-D13, S23-D16, S24-D11, S24-D13, S24-D18, S25-D21, S26-D4, S26-D7, S26-D8, S28-D14, S28-D16, S33-D2, S33-D5 | 51, 1, 0 |

- Ordre conseillé : A, B, C, puis F. Ce sont les lots qui évitent une perte de travail ou un résultat faux.
- D et G se font ensuite. E demande une mesure avant et après. H et I se font par petits groupes, en passant dans chaque système.
- Dans un lot, les points marqués `auteur` en partie 3 attendent une réponse.
- S02-D23 doit attendre la fusion de `feat/visibility-index`, qui touche la même zone sans le corriger.

## 8. Questions à l'auteur

1. **Copier, couper, coller et dupliquer une entité au clavier (S29-D9) : le veux-tu ?** Conseil : oui, en reprenant la duplication de la Hierarchy. Taille M.
2. **Un événement placé à 0 s doit-il partir au début du clip ?** Pour les clips 3D, il a été décidé le 2026-12-31 qu'il ne part jamais (S14-D20). La branche `xcasadio/animation2d-event-at-zero` fait l'inverse en 2D (S16-D14). Conseil : une seule règle, il part au début, et la choisir avant de fusionner la branche.
3. **Qui décide de la boucle d'un effet de particules (S19-D7) ?** Conseil : l'asset, sauf réglage explicite sur le composant.
4. **Un clip joué sur une couche doit-il lancer ses événements et ses sons (S14-D26) ?** Conseil : oui.
5. **Sur un walk mesh, le root motion doit-il respecter les bords (S06-D1) ?** Conseil : oui.
6. **Un composant placé sous un sprite, une tilemap ou une vidéo n'est pas dessiné (S02-D10, S15-D26, S16-D16, S17-D5). Est-ce voulu ?** Conseil : non, le dessiner, avec une seule règle pour les quatre.
7. **Une carte de tuiles déplacée en jeu laisse ses murs à l'ancienne place (S17-D9).** Conseil : déplacer les collisions avec elle ; à défaut, un avertissement.
8. **`PingPong` en animation 2D (S16-D10) : le réaliser ou le retirer ?** Conseil : le réaliser.
9. **Des réglages affichés n'ont aucun effet** : Restitution (S05-D12), ombres des lumières ponctuelles et spots (S10-D9), taille de l'agent (S25-D22), classes de contrôleur IA et de HUD (S02-D16), `ChildActorComponent` (S02-D17), ancre de tri (S17-D10), `UIScale` (S24-D19). Conseil : les cacher tant qu'ils ne sont pas réalisés.
10. **L'état désactivé d'une entité doit-il être enregistré (S02-D18) ?** Conseil : oui.
11. **`Reload` sur un son efface les réglages non enregistrés sans demander (S20-D17).** Conseil : demander, comme ailleurs.
12. **La corbeille du projet grossit sans limite (S31-D8).** Conseil : une limite d'âge ou de taille.
13. **Gravité 9,87 pour les corps et 9,81 pour les personnages (S05-D8).** Conseil : 9,81 partout.
14. **Licence Ms-PL du gizmo absente de `Licences/` (S29-D20).** Conseil : ajouter le texte avant toute diffusion.
15. **« Windows seulement » (S11-D13) n'est écrit que dans la mémoire de l'agent.** Conseil : en faire une ADR.
16. **Peux-tu regarder à l'écran S12-D14 et S12-D24, puis les 16 points 🧪 de la partie 2 ?**
17. **Sept comportements avancent encore par image ou par appel, contre ta règle du temps écoulé (partie 5). Les corriger ?** Conseil : oui, dans un lot à part, après le lot B.

Pour les autres points marqués `auteur`, conseil : garder le comportement actuel et l'écrire dans le guide du système, sauf demande contraire.

## 9. Points par système

Un point ouvert renvoie à la partie 3, qui donne l'endroit et le scénario.

### S01 : [retrodoc-review-application-and-game-loop.md](retrodoc-review-application-and-game-loop.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S01-D1 | `SetWorldToLoad(World)` laisse en attente un monde demandé par nom : la dernière demande ne gagne pas, et le monde de l'appelant est vidé | bloquant | corrigé | `CasaEngine/Framework/Application/GameManager.cs:867` ; e1068fa70 ; Donner un monde par objet oublie le nom de monde en attente : la dernière demande gagne et ce monde n’est plus vidé. |
| S01-D2 | `SetWorldToLoad(World)` change le monde courant tout de suite, contrairement à ADR-0293 | majeur | décidé par l’auteur | `openspec/changes/fix-runtime-core-audit-majors/proposal.md:53` ; openspec/changes/fix-runtime-core-audit-majors/proposal.md ; L’auteur a choisi de garder le changement immédiat. Les commentaires de GameManager le disent maintenant. |
| S01-D3 | Un monde inconnu vide le monde courant avant l'erreur, et l'erreur revient à chaque frame | majeur | corrigé | `CasaEngine/Framework/Application/GameManager.cs:361` ; ac8746c72 ; Le nom est cherché avant de vider le monde courant, puis oublié : le monde reste et l’erreur ne sort qu’une fois. |
| S01-D4 | La boucle de jeu alloue à chaque frame dans `Update` et `Draw` | majeur | corrigé | `CasaEngine/Framework/Application/CasaEngineGame.cs:1290` ; b4245ad41 ; Update et Draw réutilisent leurs listes, avec un tri par insertion sans allocation. |
| S01-D5 | `Draw` avale toute exception et la journalise à chaque frame | majeur | corrigé | `CasaEngine/Framework/Application/CasaEngineGame.cs:1353` ; a5825b3a3 ; ADR-0503 ; En Play dans l’éditeur l’erreur de dessin arrête le Play ; ailleurs elle est écrite une seule fois. Reste un contrôle manuel noté dans le plan. |
| S01-D6 | Le rechargement à chaud des assets, appelé seulement par l'éditeur, vit dans la classe de jeu du runtime | majeur | décidé par l’auteur | `openspec/changes/fix-runtime-core-audit-majors/proposal.md:42` ; openspec/changes/fix-runtime-core-audit-majors/proposal.md:42 ; L’auteur a répondu que le rechargement à chaud reste dans le moteur pour l’instant. |
| S01-D7 | Le rechargement d'un matériau couvre moins que celui d'un sprite ou d'une particule | mineur | corrigé | `CasaEngine/Framework/Application/CasaEngineGame.cs:1886` ; 9bada3225 ; Le rechargement d’un matériau parcourt tous les mondes affichés et tous les modèles statiques de chaque entité. |
| S01-D8 | `GameManager` lit les réglages du projet dans le global, et le jeu dans son contexte | mineur | toujours présent | voir partie 3 |
| S01-D9 | Une clé obligatoire absente du fichier de projet donne une exception qui ne la nomme pas | mineur | toujours présent | voir partie 3 |
| S01-D10 | La configuration `FINAL` ne compile pas | mineur | toujours présent | voir partie 3 |
| S01-D11 | Code mort dans la boucle de jeu et ses aides | mineur | toujours présent | voir partie 3 |
| S01-D12 | La texture par défaut déclare des mipmaps mais ne remplit que le premier niveau | mineur | toujours présent | voir partie 3 |
| S01-D13 | Gestionnaire d'exceptions non gérées jamais retiré, et fragile | mineur | toujours présent | voir partie 3 |
| S01-D14 | Le composant physique recrée un contexte pour un monde déjà vidé | mineur | sur une branche | `CasaEngine/Framework/Application/Components/Physics/PhysicsSystemComponent.cs:108` ; xcasadio/editor-script-unload 2c30eacea ; Un monde vidé qu’une vue montre encore reçoit une physique vide, simulée pour rien et gardée en mémoire. Corrigé seulement sur la branche citée (commit « wip »). |
| S01-D15 | Les tables par vue du debug physique ne sont jamais vidées | mineur | toujours présent | voir partie 3 |
| S01-D16 | Deux méthodes du dessinateur de debug physique lèvent `NotImplementedException` | mineur | doublon de S05-D13 |  |
| S01-D17 | `SetWorldToLoad(World)` accepte null | mineur | toujours présent | voir partie 3 |
| S01-D18 | `ProjectPath` vide quand le fichier de projet est donné sans dossier | question | toujours présent | voir partie 3 |
| S01-D19 | Le debug physique est affiché par défaut, y compris dans le jeu | question | corrigé | `CasaEngine/Framework/Application/Components/Physics/PhysicsDebugViewRendererComponent.cs:15` ; 872a069fe ; Les volumes physiques sont éteints par défaut dans un jeu ; l’éditeur et un outil de débogage les allument. |
| S01-D20 | `Logs` et `FileLogger` ne sont pas protégés contre l'accès concurrent | question | corrigé en partie | voir partie 3 |
| S01-D21 | La reprise d'un monde ne retire pas le temps qu'elle a pris | question | toujours présent | voir partie 3 |
| S01-D22 | La vue par défaut peut prendre une caméra inactive | question | doublon de S03-D17 |  |
| S01-D23 | `VirtualResolution.Mode` accepte peut-être une valeur numérique | question | toujours présent | voir partie 3 |
| S01-D24 | SandBoxGame dépend de D2 pour installer son premier monde | question | décidé par l’auteur | `openspec/changes/fix-runtime-core-audit-majors/design.md:19` ; openspec/changes/fix-runtime-core-audit-majors/proposal.md (réponses de l’auteur) ; La question tombe : l’auteur garde l’appel immédiat, donc SandBoxGame continue de marcher. |
| S01-D25 | SandBoxGame charge son monde deux fois | mineur | toujours présent | voir partie 3 |
| S01-D26 | Un second chargement de projet garde des réglages et le catalogue du projet précédent (application et boucle de jeu) | mineur | corrigé en partie | voir partie 3 |
| S01-D27 | Le commentaire de `SetWorldToLoad(World)` attribue le vidage à l'origine du monde remplacé, pas à la façon de le remplacer | mineur | toujours présent | voir partie 3 |

### S02 : [retrodoc-review-world-and-entities.md](retrodoc-review-world-and-entities.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S02-D1 | `SceneComponent.Orientation` additionne les quaternions au lieu de les composer | bloquant | corrigé | `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:206` ; 9fa09c554 ; L’orientation monde vient de la matrice composée avec les parents, plus d’une addition de quaternions. |
| S02-D2 | `SceneComponent.Position` et `Scale` ignorent la rotation et l'échelle du parent | bloquant | corrigé | `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:159` ; bcd94e549 ; Position et échelle monde tiennent compte de la rotation et de l’échelle des parents (échelle : 878330d6d). |
| S02-D3 | Le transform de l'entité parente est appliqué deux fois aux composants enfants d'une entité enfant | bloquant | corrigé | `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:47` ; dbf765d70 ; Chaque composant n’a plus qu’un seul parent spatial : l’entité parente est appliquée une fois. |
| S02-D4 | Allocations à chaque frame dans `World.Update` et `World.Draw` | majeur | corrigé | `CasaEngine/Framework/Scene/World/World.cs:1904` ; 6fe08b99a ; Volume de vue et liste de retrait gardés d’une image à l’autre ; boucles par index (0edad9e94). |
| S02-D5 | Les chargeurs du monde et des entités échouent sans contexte sur une clé absente | majeur | corrigé en partie | voir partie 3 |
| S02-D6 | `EntityAssetEditorPanel.TryLoadAsset` avale toutes les exceptions | majeur | corrigé | `CasaEngine.Editor/GameEditor.cs:7281` ; d069aed1c ; Une entité illisible donne un avertissement avec le fichier et la cause. |
| S02-D7 | `AddChild`, `RemoveChild`, `AddChildComponent` et `RemoveChildComponent` n'échouent pas sur un usage invalide | majeur | décidé par l’auteur | `CasaEngine/Framework/Scene/Entities/Entity.cs:1002` ; openspec/changes/fix-runtime-core-audit-majors/tasks.md:62 ; Laissé de côté : aucun appel fautif trouvé, et une exception pourrait arrêter un jeu qui marche. Confirmé par l’auteur le 2026-12-25. Le code n’a pas changé. |
| S02-D8 | `OctreeNode.MoveContainedItem` peut lever une `NullReferenceException` et perdre l'ancienne racine | question | sur une branche | `CasaEngine/Framework/Scene/Spatial/Octree/OctreeNode.cs:109` ; feat/visibility-index 9fc711df5 ; La branche supprime tout l’octree et le remplace par un index à plat. Sur main, le code fautif est encore là. |
| S02-D9 | Chemin des déplacements différés mort, recherche linéaire à chaque déplacement | mineur | sur une branche | `CasaEngine/Framework/Scene/World/World.cs:1501` ; feat/visibility-index 9fc711df5 ; La branche supprime l’octree et ces déplacements différés. Sur main, l’arbre est encore parcouru pour rien à chaque image. |
| S02-D10 | Le dessin des enfants repose sur le corps virtuel de `SceneComponent.Draw`, et `Entity.Draw` ne dessine de sa liste que les `PrimitiveComponent` | question | toujours présent | voir partie 3 |
| S02-D11 | `Entity.GetComponent<T>` cherche sous la racine mais pas sous les composants de la liste | mineur | toujours présent | voir partie 3 |
| S02-D12 | `World.Load` garde les ids de réglages et de mode de jeu du document précédent | mineur | toujours présent | voir partie 3 |
| S02-D13 | `World.Clear` ne vide pas les contrôleurs de joueur | mineur | toujours présent | voir partie 3 |
| S02-D14 | Une exception de `Detach` arrête le vidage du monde à mi-chemin | mineur | toujours présent | voir partie 3 |
| S02-D15 | `GameplayModeRunner.Restart` ne remet pas les objectifs à zéro, et un mode annulé n'est pas arrêté | mineur | toujours présent | voir partie 3 |
| S02-D16 | `PlayerStartupSettings` : nom court par défaut et champs sans lecteur | mineur | toujours présent | voir partie 3 |
| S02-D17 | Code mort ou inutilisable : `ChildActorComponent`, `SpawnEntity<T>` | mineur | toujours présent | voir partie 3 |
| S02-D18 | Les entités enfants et `IsEnabled` ne sont ni écrits ni lus | question | corrigé en partie | voir partie 3 |
| S02-D19 | L'aperçu d'un asset d'entité fait tourner l'instance qui sera sauvegardée | question | toujours présent | voir partie 3 |
| S02-D20 | Un panneau d'asset d'entité reste enregistré quand son onglet n'a pas pu être créé | mineur | toujours présent | voir partie 3 |
| S02-D21 | Enregistrer une entité supprime la clé `flow_graph` du fichier | mineur | toujours présent | voir partie 3 |
| S02-D22 | `EntityAssetEditorPanel.ReloadFromDisk` n'a aucun appelant | mineur | toujours présent | voir partie 3 |
| S02-D23 | Le cache des politiques d'une entité ne suit pas l'ajout ou le retrait d'un composant enfant | mineur | toujours présent | voir partie 3 |
| S02-D24 | La copie d'une entité enfant garde le `Parent` de l'original sans être dans ses enfants | mineur | toujours présent | voir partie 3 |

### S03 : [retrodoc-review-cameras-and-views.md](retrodoc-review-cameras-and-views.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S03-D1 | La mise en page automatique plante avec plus de quatre vues sur le back buffer | bloquant | corrigé | `CasaEngine/Framework/Rendering/ViewManager.cs:101` ; 5a30348af ; Plus de quatre vues en écran partagé donne une erreur claire, avant de toucher une vue. |
| S03-D2 | `ResolutionScale` différent de 1 réduit ou agrandit la cible de la vue à chaque frame | bloquant | corrigé | `CasaEngine/Framework/Rendering/RenderPipeline.cs:1693` ; 25fc167ba ; La réduction part toujours de la taille demandée : l’image ne rétrécit plus à chaque image. |
| S03-D3 | `BackBufferPresenter` ne tient pas son contrat et ne restaure pas l'état du GPU | majeur | corrigé | `docs/decisions/README.md:487` ; 9bea60fa0 ; BackBufferPresenter et PresentMode sont supprimés, choix de l’auteur ; VirtualResolutionPresenter fait le travail. |
| S03-D4 | `DebugOverlay.Draw` alloue à chaque frame | majeur | corrigé | `CasaEngine/Framework/Rendering/DebugOverlay.cs:115` ; 0eaf560ef ; Les textes de l’affichage de mise au point sont gardés et refaits deux fois par seconde. |
| S03-D5 | Le chargement des caméras lève sans contexte sur une clé absente et corrige en silence des valeurs invalides | majeur | corrigé | `CasaEngine/Framework/Scene/Entities/Components/Camera2dComponent.cs:132` ; 679b60b7f ; Une clé de caméra absente ou hors limites donne une valeur sûre et un avertissement qui nomme la caméra et la clé. |
| S03-D6 | Le pool de render targets n'est jamais vidé ni libéré en production | mineur | toujours présent | voir partie 3 |
| S03-D7 | `DebugOverlay` n'est jamais libéré | mineur | toujours présent | voir partie 3 |
| S03-D8 | Types publics de vue sans appelant hors des tests | mineur | corrigé en partie | voir partie 3 |
| S03-D9 | `ViewManager.SetActive` accepte une vue non enregistrée | mineur | toujours présent | voir partie 3 |
| S03-D10 | LINQ et délégué alloués sur le chemin de l'input | mineur | toujours présent | voir partie 3 |
| S03-D11 | `ViewportCameraState.ApplyTo` pose la caméra cinq fois par changement | mineur | toujours présent | voir partie 3 |
| S03-D12 | Les diagnostics « pixel perfect » ignorent la présentation et ne se réarment pas | question | toujours présent | voir partie 3 |
| S03-D13 | La position du viewport de la caméra, lue dans le fichier, décale le rayon de picking | question | toujours présent | voir partie 3 |
| S03-D14 | `GraphicsStateGuard` lit les render targets à chaque capture | question | corrigé en partie | voir partie 3 |
| S03-D15 | `view_distance` est exigé par `Load` mais jamais utilisé (complément de D32) | mineur | corrigé | `CasaEngine/Framework/Scene/Entities/Components/CameraComponent.cs:261` ; b265840c3 ; La clé view_distance n’est plus lue ni exigée ; la distance est toujours recalculée. |
| S03-D16 | Le clone de `Follow2dCameraComponent` suit la cible de l'original | question | toujours présent | voir partie 3 |
| S03-D17 | La vue par défaut ignore les caméras des entités enfants et ne regarde pas si la caméra est active | mineur | toujours présent | voir partie 3 |
| S03-D18 | La description de `RenderToTextureDemo` parle d'un quad que la démo ne dessine pas | mineur | toujours présent | voir partie 3 |
| S03-D19 | Une vue `OnDemand` sur le back buffer n'est pas redessinée et rien ne garde ses pixels | question | toujours présent | voir partie 3 |
| S03-D20 | `[InspectorAdvanced]` sur `PictureOffset` et `PictureScale` est sans effet | question | corrigé | `CasaEngine/Framework/DebugTools/Internal/InspectableProperties.cs:45` ; c1abd55e7 ; L’inspecteur accepte maintenant les Vector2 : les deux propriétés passent son filtre et l’attribut sert. |

### S04 : [retrodoc-review-input.md](retrodoc-review-input.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S04-D1 | Le delta de molette d'une vue compte le défilement fait pendant qu'elle ne recevait pas l'entrée | bloquant | corrigé | `CasaEngine/Framework/Input/InputRouter.cs:220` ; bf3293920 ; L’état de la molette ne vaut que si la cible n’a pas changé : plus de saut de zoom au retour sur une vue. |
| S04-D2 | `PlayerInput.GetButtonState` n'est pas propre au joueur | majeur | décidé par l’auteur | `openspec/changes/fix-runtime-core-audit-majors/proposal.md:43` ; openspec/changes/fix-runtime-core-audit-majors/proposal.md:43 ; L’auteur a répondu « plus tard » : il faut d’abord décider comment une manette est attribuée à un joueur. |
| S04-D3 | `GetButtonState` lit le clavier alors que l'UI l'a capturé, dès qu'un gamepad est connecté | majeur | corrigé | `CasaEngine/Framework/Input/PlayerInput.cs:194` ; 5c4f00ae3 ; Une action ignore le clavier pris par l’interface, même avec une manette branchée ; même règle pour la souris. |
| S04-D4 | `GetButtonState` alloue un objet à chaque appel et parcourt trois fois la liste | majeur | corrigé en partie | voir partie 3 |
| S04-D5 | Le chargement d'un `.buttonsMapping` ne valide pas les champs | majeur | corrigé | `CasaEngine/Framework/Input/InputMapping.cs:167` ; 894d32a67 ; Une clé absente ou une touche inconnue donne une erreur qui nomme l’action et la clé. |
| S04-D6 | `Axis` et `AxisManager` sont inatteignables, mais mis à jour à chaque frame | mineur | toujours présent | voir partie 3 |
| S04-D7 | Configuration de boutons héritée : sans appelant, avec un `Update` et un `Load` vides | mineur | toujours présent | voir partie 3 |
| S04-D8 | `KeyboardManager.KeyToString` rend des caractères faux, sur un chemin sans appelant | mineur | toujours présent | voir partie 3 |
| S04-D9 | `Win32WindowInputSource` alloue à chaque lecture, ne retire jamais son hook et n'a pas d'instance | mineur | toujours présent | voir partie 3 |
| S04-D10 | Les deltas de la souris et les « just pressed » sautent quand le routage change de source | mineur | sur une branche | `CasaEngine/Engine/Input/MouseManager.cs:84` ; xcasadio/dbz-engine-union-main (ADR-0483) ; Quand le jeu reprend l’entrée, une touche tenue compte comme « vient d’être pressée » et une action liée au mouvement de souris fait un bond. La branche ne mesure plus de mouvement ni de nouvel appui au retour des entrées. |
| S04-D11 | Une vue modale ou capturée sans source enregistrée coupe toute l'entrée, même avec une source de repli | question | toujours présent | voir partie 3 |
| S04-D12 | Un `KeyButton` nul dans un mapping lève à chaque frame | mineur | toujours présent | voir partie 3 |
| S04-D13 | `MouseManager.ButtonPressed` et `ButtonJustPressed` traitent différemment une valeur hors de l'enum | mineur | toujours présent | voir partie 3 |
| S04-D14 | Un `KeyButton` « AnyKey » n'est pressé qu'un frame, même tenu | question | toujours présent | voir partie 3 |
| S04-D15 | Le cache de tableaux de touches de `MonoGameWindowInputSource` ne se vide jamais | mineur | toujours présent | voir partie 3 |
| S04-D16 | Le commentaire d'`InputRoutingState` omet la capture de pointeur par l'UI dans l'ordre de priorité | mineur | toujours présent | voir partie 3 |

### S05 : [retrodoc-review-physics-and-collision.md](retrodoc-review-physics-and-collision.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S05-D1 | `HeightGridCollisionField` accepte un axe haut négatif mais en ignore le signe | bloquant | corrigé | `CasaEngine/Engine/Physics/HeightGridCollisionField.cs:158` ; f70755045 ; Le signe de l’axe vertical est appliqué : un sol vers le bas est maintenant du bon côté. |
| S05-D2 | Un composant `Dynamic` sans masse crée un corps statique, sans le signaler | majeur | corrigé | `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs:479` ; 56111765c ; Un corps dynamique sans masse donne un avertissement avec son nom ; l’éditeur propose une masse de 1. Une masse négative reste acceptée. |
| S05-D3 | Des erreurs de données de `PhysicsBaseComponent` lèvent sans nommer l'entité ni le composant | majeur | corrigé | `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs:631` ; 627aabbb4 ; Les messages sur les profils et la forme nomment l’entité et le composant ; le bloc absent nomme le composant. |
| S05-D4 | Le runtime réécrit des valeurs d'auteur de `PhysicsDefinition`, que l'éditeur sauvegarde | question | toujours présent | voir partie 3 |
| S05-D5 | `SpriteCollisionHelper` passe au backend une matrice avec échelle, contre le contrat de `BepuConversions` | question | corrigé en partie | voir partie 3 |
| S05-D6 | Une requête de balayage ignore tous les corps cinématiques, quel que soit leur profil | question | toujours présent | voir partie 3 |
| S05-D7 | La vue de debug physique est active par défaut dans tout `CasaEngineGame` | question | doublon de S01-D19 |  |
| S05-D8 | Gravité par défaut `(0, -9.87, 0)` | question | toujours présent | voir partie 3 |
| S05-D9 | `PhysicsBaseComponent` déréférence `World.ExecutionPolicy`, qui peut être null | mineur | toujours présent | voir partie 3 |
| S05-D10 | `PhysicsSystemComponent` recrée un contexte physique orphelin pour un monde vidé qu'une vue montre encore | mineur | doublon de S01-D14 |  |
| S05-D11 | `SimulatePhysics` n'agit qu'à la création des corps et n'est pas sauvegardé ; `DisablePhysics` est temporaire | mineur | corrigé en partie | voir partie 3 |
| S05-D12 | `PhysicsDefinition.Restitution` est chargé, sauvegardé et modifiable, mais le backend ne le lit pas | mineur | toujours présent | voir partie 3 |
| S05-D13 | Membres publics qui lèvent `NotImplementedException` | mineur | corrigé en partie | voir partie 3 |
| S05-D14 | Les deux gestionnaires de balayage rendent un point différent pour un contact à t = 0 | mineur | toujours présent | voir partie 3 |
| S05-D15 | `ContactPoint.GetHashCode` n'est pas cohérent avec `Equals` | mineur | toujours présent | voir partie 3 |
| S05-D16 | La boîte de `CollisionComponent` contient toujours l'origine locale | mineur | toujours présent | voir partie 3 |
| S05-D17 | Code mort | mineur | corrigé en partie | voir partie 3 |
| S05-D18 | La réponse `Overlap` n'est pas appliquée par paire : un profil non capteur pousse les canaux auxquels il répond `Overlap` | mineur | toujours présent | voir partie 3 |
| S05-D19 | `PhysicsDefinition.DebugColor` n'a aucun effet sur un composant `Kinetic` | mineur | toujours présent | voir partie 3 |

### S06 : [retrodoc-review-character-motion.md](retrodoc-review-character-motion.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S06-D1 | `Move` ignore le mode « heading » et laisse le triangle courant périmé | question | toujours présent | voir partie 3 |
| S06-D2 | Plan horizontal figé à X/Z (Y vers le haut) dans trois endroits | mineur | toujours présent | voir partie 3 |
| S06-D3 | Deux déplacements qui se chevauchent rendent un mauvais mode de contrôle | mineur | toujours présent | voir partie 3 |
| S06-D4 | La contre-vérification d'`AdvanceBlockedAxisToContact` peut rendre une avance non validée | mineur | toujours présent | voir partie 3 |
| S06-D5 | `FixedTimeStep` et `MaxStepsPerFrame` ne sont pas validés | mineur | toujours présent | voir partie 3 |
| S06-D6 | Des enums lues sous forme de nombre ne sont pas validées | mineur | toujours présent | voir partie 3 |
| S06-D7 | En mode heading, la vitesse baisse sans délai : `Deceleration` n'est pas utilisée | question | toujours présent | voir partie 3 |
| S06-D8 | `ICharacterMotionService` n'expose pas la surcharge `MoveTo(Entity, Entity, ...)` | mineur | toujours présent | voir partie 3 |
| S06-D9 | `RequestJump` et `RequestDash` acceptés sans effet en mode heading | mineur | toujours présent | voir partie 3 |
| S06-D10 | Un contrôleur en mode heading qui ne trouve aucun triangle sous son pied reste figé, sans message | question | toujours présent | voir partie 3 |
| S06-D11 | Le test `WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` est intermittent | mineur | corrigé | `CasaEngine.Tests/Physics/CharacterControllerSolidTests.cs:527` ; cc2e5ef0d ; 9f76454e5 ; La cause est trouvée et corrigée : Validate n’utilise plus Enum.IsDefined, et la mesure commence sur un contexte propre. |

### S07 : [retrodoc-review-scripting-and-coroutines.md](retrodoc-review-scripting-and-coroutines.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S07-D1 | Une coroutine arrêtée n'est disposée qu'à l'update suivant, et jamais si aucun update ne suit | mineur | toujours présent | voir partie 3 |
| S07-D2 | Le build des scripts bloque l'éditeur jusqu'à 180 s | mineur | toujours présent | voir partie 3 |
| S07-D3 | Une erreur après le vidage du monde laisse l'éditeur sans assembly de scripts, et le menu ne l'attrape pas | mineur | corrigé en partie | voir partie 3 |
| S07-D4 | Dossiers de build et copies shadow jamais supprimés | mineur | toujours présent | voir partie 3 |
| S07-D5 | Une instruction d'attente ne se réutilise pas, même l'une après l'autre | mineur | toujours présent | voir partie 3 |
| S07-D6 | Le compilateur de scripts dynamiques n'a aucun appelant | mineur | corrigé | `docs/decisions/README.md:505` ; d6a195143 ; ADR-0520 ; Le compilateur de scripts dynamiques et ses types sont supprimés. |
| S07-D7 | Défauts latents du compilateur dynamique | mineur | sans objet | `CasaEngine.DotNetCompiler/` ; d6a195143 ; ADR-0520 ; Le code concerné a été supprimé avec le compilateur dynamique. |
| S07-D8 | `GameplayProxy.Load` ignore sans message un nœud sans `id` ou sans `name` | question | toujours présent | voir partie 3 |
| S07-D9 | Les fichiers générés pour le projet gameplay contiennent du texte en français | mineur | toujours présent | voir partie 3 |
| S07-D10 | Le chemin du moteur est écrit sans échappement XML dans les props générés | mineur | toujours présent | voir partie 3 |
| S07-D11 | La détection des scripts périmés ne voit ni les fichiers supprimés ni les projets référencés | mineur | toujours présent | voir partie 3 |
| S07-D12 | Le proxy de script d'un monde ne reçoit jamais `Draw`, `OnHit` ni `OnHitEnded` | mineur | toujours présent | voir partie 3 |
| S07-D13 | `CreateProject` avale toute exception sans message hors Debug | majeur | corrigé | `CasaEngine.EditorServices/EditorProjectAuthoringService.cs:150` ; a2e054173 ; Le catch vide réservé au Release a disparu : l’erreur remonte et l’éditeur l’affiche. |
| S07-D14 | New Project écrase sans prévenir le monde, le catalogue et le fichier projet d'un dossier existant | bloquant | corrigé | `CasaEngine.EditorServices/EditorProjectAuthoringService.cs:125` ; 0d3ba3638 ; Créer un projet dans un dossier qui en contient déjà un est refusé avant toute écriture. |

### S08 : [retrodoc-review-save-games-guide.md](retrodoc-review-save-games-guide.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S08-D1 | `ListSlots` omet des slots que `Exists` et `TryLoad` trouvent | mineur | toujours présent | voir partie 3 |
| S08-D2 | Un slot verrouillé est journalisé deux fois en erreur par `ListSlots` | mineur | toujours présent | voir partie 3 |
| S08-D3 | `Delete` et `Exists` peuvent répondre « absent » pour un fichier inaccessible | question | toujours présent | voir partie 3 |
| S08-D4 | La lampe de la démo ne dit pas toujours si le fichier existe | mineur | toujours présent | voir partie 3 |

### S09 : [retrodoc-review-assets.md](retrodoc-review-assets.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S09-D1 | `JsonHelper` ne peut pas nommer la clé absente : c'est la cause commune des « clés absentes sans contexte » | majeur | corrigé en partie | voir partie 3 |
| S09-D2 | L'index par nom du catalogue écrase les noms en double, et une suppression ou un renommage peut retirer l'entrée d'un autre asset | bloquant | corrigé | `CasaEngine/Framework/Assets/AssetCatalog.cs:217` ; df701394f, ADR/plan fix-audit-leftovers Q5 ; La clé n'est retirée que si elle désigne l'asset traité, puis un homonyme la reprend. Recherche par nom et type refusée par l'auteur ; Get(nom) rend toujours le dernier homonyme chargé. |
| S09-D3 | `AssetCatalog.Load` vide le catalogue puis peut échouer sans nommer le fichier, et ignore en silence un `asset_infos` mal formé | majeur | corrigé en partie | voir partie 3 |
| S09-D4 | Le cache des types de composants choisit au hasard parmi les noms courts en double et casse sur une assembly incomplète | mineur | corrigé en partie | voir partie 3 |
| S09-D5 | Les caches de `ElementFactory` sont écrits sans verrou alors que le code prévoit des lectures concurrentes | question | toujours présent | voir partie 3 |
| S09-D6 | Le sérialiseur d'entités de l'éditeur perd en silence les réglages d'un composant qui n'a pas sa branche | mineur | toujours présent | voir partie 3 |
| S09-D7 | Trois sauvegardes lisent un champ privé par réflexion et écrivent une valeur vide si le champ disparaît | mineur | corrigé | `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:469` ; 55aa51769 ; Plus aucune lecture par réflexion : la liste des entités, l'image et le sprite sont lus par des membres internes, vérifiés à la compilation. |
| S09-D8 | Le catalogue et les documents sont réécrits sur place, sans fichier temporaire | question | corrigé | `CasaEngine.EditorServices/EditorAssetCatalogService.cs:104` ; 4c9331d86, ADR-0528 ; Catalogue et documents sont écrits dans un fichier voisin, puis échangés : une écriture interrompue laisse l'ancien fichier entier. |
| S09-D9 | L'ordre des entrées écrites dans `AssetInfos.json` n'est pas fixé | mineur | toujours présent | voir partie 3 |
| S09-D10 | `Texture2DLoader` et `EffectLoader` ouvrent l'asset en lecture-écriture | mineur | corrigé | `CasaEngine/Framework/Assets/Loaders/Texture2DLoader.cs:19` ; 56e78210a ; Images et effets compilés sont ouverts en lecture seule (même correction dans EffectLoader.cs). |
| S09-D11 | `TextureCubeLoader` : messages sans fichier, test mort et texture non libérée sur erreur | mineur | toujours présent | voir partie 3 |
| S09-D12 | `CursorLoader` est du code mort | mineur | toujours présent | voir partie 3 |
| S09-D13 | `Acquire<T>` lève une `InvalidCastException` sans contexte quand le type ne correspond pas | mineur | corrigé en partie | voir partie 3 |
| S09-D14 | Une instance remplacée par `Replace` sort du collecteur et n'est jamais libérée par le gestionnaire | question | toujours présent | voir partie 3 |
| S09-D15 | Une énumération sérialisée accepte un nombre ou une valeur non définie | mineur | corrigé en partie | voir partie 3 |
| S09-D16 | Un modèle que le lecteur refuse reste copié et catalogué | mineur | corrigé | `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:588` ; ce0809418, 8660d368b, 4d96feee1, ADR-0526 ; Un modèle refusé, ou une erreur en plein import, retire les fichiers écrits et leurs entrées de catalogue, et dit pourquoi. |
| S09-D17 | Les vues d'image de l'éditeur annoncent « pan » et « F », mais n'ont que le zoom à la molette | mineur | toujours présent | voir partie 3 |
| S09-D18 | Sérialiser un monde modifie ses références d'entités | question | toujours présent | voir partie 3 |
| S09-D19 | L'éditeur de texture alloue un `SamplerState` par modification, sans libérer les précédents | mineur | toujours présent | voir partie 3 |
| S09-D20 | L'index du catalogue par nom de fichier écrase les doublons, et une suppression retire la clé d'un autre asset | mineur | toujours présent | voir partie 3 |
| S09-D21 | `AssetContentManager.RootDirectory` est écrit mais jamais lu | mineur | toujours présent | voir partie 3 |
| S09-D22 | Un dossier importé dans le Content Browser est copié sans que ses fichiers entrent au catalogue | mineur | toujours présent | voir partie 3 |
| S09-D23 | Une propriété non publique marquée `[SerializedProperty]` est ignorée sans erreur | mineur | toujours présent | voir partie 3 |
| S09-D24 | L'import d'un modèle peut réécrire l'enveloppe `.texture` d'une autre image de même nom de base | bloquant | corrigé | `CasaEngine.EditorServices/EditorAssetImportService.cs:1233` ; d4236faee, bfca9866b, ADR-0532 ; Un .texture présent n'est plus jamais réécrit : il sert s'il désigne l'image, sinon la nouvelle image reçoit une enveloppe d'un autre nom. |
| S09-D25 | Après une annulation ou un rétablissement, la ligne d'état du document de texture donne l'état modifié d'avant | mineur | toujours présent | voir partie 3 |
| S09-D26 | L'import d'une carte Tiled peut réécrire le `.tileMap` et les `.tileset` d'une autre carte du même dossier | majeur | corrigé | `CasaEngine.EditorServices/EditorAssetImportService.cs:1319` ; 50ae1a772 ; La carte et ses tilesets passent par un nom libre, numéroté, ou réutilisent un fichier de même contenu ; rien n'est réécrit. |
| S09-D27 | L'image intégrée d'un modèle réécrit le fichier `<modèle>-image-<n>` déjà présent dans le dossier | majeur | corrigé | `CasaEngine.EditorServices/EditorAssetImportService.cs:1189` ; 4e97a1140 ; Une image intégrée n'est plus prise pour une image déjà en place : elle réutilise une copie identique ou prend un nom libre. |

### S10 : [retrodoc-review-render-pipeline.md](retrodoc-review-render-pipeline.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S10-D1 | LINQ, lambdas et ensemble temporaire à chaque frame dans `RenderPipeline.Render` | majeur | corrigé | `CasaEngine/Framework/Rendering/RenderPipeline.cs:428` ; 626088161 (fix-runtime-core-audit-majors) ; Plus de LINQ ni d'ensemble temporaire : les vues et les mondes sont parcourus par des boucles for, sans allocation. |
| S10-D2 | La cible de scène partagée est recréée à chaque frame quand deux vues de tailles différentes la prennent | majeur | corrigé | `CasaEngine/Framework/Rendering/RenderPipeline.cs:1756` ; 76fc251fb (fix-runtime-core-audit-majors) ; Une cible de scène est gardée par taille de vue et libérée après quelques rendus sans usage. |
| S10-D3 | `ShadowPass.Execute` parcourt la liste par `foreach` sur une interface | majeur | corrigé | `CasaEngine/Framework/Rendering/Draw/ShadowPass.cs:88` ; 75eda2c1e (fix-shadow-casters-and-content) ; La passe d'ombre parcourt ses listes par une boucle for, donc sans énumérateur alloué. |
| S10-D4 | La création ratée de l'atlas d'ombres est avalée sans journal, et retentée à chaque frame | majeur | corrigé | `CasaEngine/Framework/Rendering/Draw/ShadowPass.cs:195` ; 9e10bd851 (fix-runtime-core-audit-majors) ; Une taille refusée est signalée une fois par un avertissement et n'est plus retentée. La résolution n'a toujours pas de borne haute, mais l'échec se voit. |
| S10-D5 | `ViewTransparentQueue.Add` lève une exception dans le chemin de dessin | majeur | corrigé | `CasaEngine/Framework/Rendering/Draw/ViewTransparentQueue.cs:47` ; cc174c6e2 (fix-runtime-core-audit-majors) ; Le maillage à position invalide n'est pas dessiné, avec un seul avertissement qui nomme maillage et matériau. Plus d'exception. |
| S10-D6 | Le chargement des réglages d'ombre et de couleur corrige en silence ou lève sans contexte | majeur | corrigé | `CasaEngine/Framework/Rendering/Environment/SettingsBlock.cs:37` ; d71e1d9a5, ADR-0500 (fix-runtime-core-audit-majors) ; Ombres et couleurs se lisent clé par clé : valeur illisible, mode inconnu ou valeur corrigée donnent un avertissement avec le bloc et la clé. |
| S10-D7 | Le temps d'effacement de chaque vue est toujours 0 dans les statistiques | mineur | corrigé | `CasaEngine/Framework/Rendering/RenderPipeline.cs:660` ; 8bd4515ce ; Les compteurs sont maintenant remis à zéro avant l'effacement : la mesure reste. Un test GPU la contrôle. |
| S10-D8 | Le chemin d'instanciation matérielle est mort, et faux s'il était allumé | mineur | sans objet | `CasaEngine/Framework/Rendering/Draw/` ; 6a8b431d3, ff657028c ; Le rendu par instances, jamais utilisé, a été supprimé avec sa classe et son indicateur de shader. |
| S10-D9 | Les ombres ne gèrent qu'une lumière directionnelle ; `CastShadows` des lumières ponctuelles et spots n'a aucun effet | mineur | toujours présent | voir partie 3 |
| S10-D10 | Ressources GPU non libérées par le pipeline et les passes | mineur | corrigé en partie | voir partie 3 |
| S10-D11 | Abstractions et valeurs sans usage, documentation contraire au code | mineur | toujours présent | voir partie 3 |
| S10-D12 | La clé de tri des transparents sature à 409,5 unités et mesure depuis l'origine du maillage | mineur | toujours présent | voir partie 3 |
| S10-D13 | Deux règles différentes pour savoir si un élément est transparent | question | toujours présent | voir partie 3 |
| S10-D14 | Le nombre de primitives suppose partout une liste de triangles | question | toujours présent | voir partie 3 |
| S10-D15 | Un caster hors du frustum de la caméra n'est pas dessiné dans la shadow map | bloquant | corrigé | `CasaEngine/Framework/Scene/World/World.cs:1932` ; 75eda2c1e, 13f51e13e (fix-shadow-casters-and-content) ; Une seconde recherche, avec le volume de la carte d'ombre, soumet les objets hors champ comme projeteurs d'ombre. |
| S10-D16 | `RegisterPostShadowCallback` remplace le rappel existant au lieu de l'ajouter | mineur | toujours présent | voir partie 3 |

### S11 : [retrodoc-review-environment-and-sky.md](retrodoc-review-environment-and-sky.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S11-D1 | `SkyBackgroundViewPipeline` ne rend pas l'état du GPU qu'il change | majeur | corrigé | `CasaEngine/Framework/Rendering/SkyBackgroundViewPipeline.cs:130` ; 92650ce04 (fix-runtime-core-audit-majors) ; Les quatre états (mélange, profondeur, raster, échantillonneur 0) sont lus avant le dégradé et remis après le soleil. |
| S11-D2 | Chargement de l'environnement du monde et des réglages de ciel sans validation ni contexte | majeur | corrigé en partie | voir partie 3 |
| S11-D3 | Le cache de l'environnement résolu dépend d'un `MarkDirty` manuel, et un monde relu en place garde son ancienne version | question | corrigé en partie | voir partie 3 |
| S11-D4 | Les cubes procéduraux et d'atmosphère, et leur IBL, ne sont jamais libérés | mineur | toujours présent | voir partie 3 |
| S11-D5 | Les cubes de panorama, procédural et d'atmosphère sont construits sur le processeur pendant le rendu d'une vue | mineur | toujours présent | voir partie 3 |
| S11-D6 | `SkyCubemapRenderer` ne vérifie pas sa technique et cherche ses paramètres par nom à chaque frame | mineur | toujours présent | voir partie 3 |
| S11-D7 | `SkyBackgroundViewPipeline` possède des ressources GPU sans `Dispose` et les recrée à chaque nouvelle valeur de `Sky` | mineur | corrigé en partie | voir partie 3 |
| S11-D8 | La texture résultat de l'IBL fuit quand la génération échoue | mineur | toujours présent | voir partie 3 |
| S11-D9 | Les sondes de réflexion n'ont ni sérialisation, ni composant, ni éditeur ; la version de leur collection n'est lue par personne | mineur | toujours présent | voir partie 3 |
| S11-D10 | `LegacySkyCube.fx` est compilé mais aucun code ne le charge | mineur | toujours présent | voir partie 3 |
| S11-D11 | Les mesures d'occlusion d'un flare ne sont jamais vidées quand une vue disparaît | mineur | toujours présent | voir partie 3 |
| S11-D12 | Deux conventions opposées pour la direction du soleil | question | toujours présent | voir partie 3 |
| S11-D13 | `OpenGlSeamlessCubeMaps` n'appelle que `opengl32.dll` | question | décidé par l’auteur | `CasaEngine/Framework/Rendering/OpenGlSeamlessCubeMaps.cs:20` ; C:/Users/casad/.claude/projects/D--development-repo-CasaEngineMonogame/memory/windows-only-for-now.md:8 ; Code inchangé, mais l'auteur a décidé le 2026-12-26 que le moteur reste sur Windows. Décision trouvée seulement dans la mémoire de l'agent, pas dans le dépôt. |
| S11-D14 | Les drapeaux « cube linéaire » sont calculés par la résolution mais jamais affectés | bloquant | corrigé | `CasaEngine/Framework/Rendering/Environment/EnvironmentResolver.cs:116` ; 78332cc40 (fix-audit-leftovers 6.1) ; Les deux drapeaux sont affectés dans le résultat de la résolution. Le contrôle à l'écran par l'auteur reste marqué à faire. |
| S11-D15 | Les assets `.environment` ont un chargeur mais aucun écrivain hors tests | mineur | corrigé en partie | voir partie 3 |
| S11-D16 | `EnvironmentLightingResolver` n'a aucun appelant | mineur | toujours présent | voir partie 3 |
| S11-D17 | Un fichier de panorama absent échoue sans message | majeur | corrigé | `CasaEngine/Framework/Rendering/Environment/PanoramaEnvironmentGenerator.cs:72` ; 93c5daebf (fix-runtime-core-audit-majors) ; Un fichier de panorama absent donne un avertissement avec son chemin, une seule fois. |

### S12 : [retrodoc-review-materials-and-shaders.md](retrodoc-review-materials-and-shaders.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S12-D1 | Résolution de variante : délégués et chaînes alloués à chaque draw | majeur | corrigé en partie | voir partie 3 |
| S12-D2 | Un shader introuvable est recherché et journalisé à chaque draw | majeur | corrigé en partie | voir partie 3 |
| S12-D3 | L'aperçu et le résolveur sans cache ne rendent jamais leurs prises de texture | majeur | corrigé en partie | voir partie 3 |
| S12-D4 | Exceptions avalées sans log dans la compilation et l'ouverture des matériaux | majeur | corrigé en partie | voir partie 3 |
| S12-D5 | Les renderers statique, skinné et le pipeline disposent un effet appartenant à `Game.Content` (extension du D30 des sprites) | majeur | corrigé | `CasaEngine/Framework/Rendering/Shaders/ShaderWrapper.cs:61` ; fix-content-runtime-audit-majors 4.4 ; L'enveloppe ne libère que les effets reçus par remplacement, jamais celui du premier chargement. Le ciel travaille sur une copie. Le rechargement reste à essayer à la main. |
| S12-D6 | Un effet de projet recompilé n'atteint jamais les matériaux | question | corrigé | `CasaEngine/Framework/Rendering/Shaders/ShaderManager.cs:134` ; f8a248734, ADR-0512 ; Un effet de projet recompilé est repris par les matériaux déjà affichés, sans redémarrage. |
| S12-D7 | Code mort et ancien format de matériau illisible | mineur | corrigé en partie | voir partie 3 |
| S12-D8 | Une seule valeur invalide rend tout le matériau illisible | mineur | toujours présent | voir partie 3 |
| S12-D9 | L'inspecteur de matériau ne modifie que les propriétés de la définition | mineur | corrigé en partie | voir partie 3 |
| S12-D10 | `UnlitTextureMaterial` : repli vers des techniques d'un autre effet, couleurs de sommet ignorées | question | toujours présent | voir partie 3 |
| S12-D11 | Compilation des shaders : fichier temporaire, encodage et exceptions | mineur | toujours présent | voir partie 3 |
| S12-D12 | Rechargement des shaders intégrés compilé de façon synchrone sur le thread du jeu | question | toujours présent | voir partie 3 |
| S12-D13 | Commandes distantes : `material.get` déclarée en lecture seule ouvre un panneau | mineur | toujours présent | voir partie 3 |
| S12-D14 | `DebugSolidColor.fx` ne suit pas le pipeline couleur linéaire | question | à vérifier à l’écran | `CasaEngine/Content/Shaders/DebugSolidColor.fx:31` ; Le shader ne convertit toujours pas sa couleur. Il sert aux poignées pleines du gizmo : comparer leurs couleurs dans un monde en pipeline linéaire et dans un monde classique. |
| S12-D15 | Déclaration de sommets relue à chaque draw | mineur | toujours présent | voir partie 3 |
| S12-D16 | `MaterialCache.Invalidate` rend des textures encore utilisées (complément du D7 du game loop) | question | corrigé | `CasaEngine/Framework/Application/CasaEngineGame.cs:1886` ; 9bada3225 ; Le rechargement atteint les modèles en cache, tous les mondes affichés et les mondes en sommeil à leur réveil. Les modèles animés n'utilisent pas ce cache. |
| S12-D17 | `MaterialPropertyBlock` : boxing et recherche de paramètre par chaîne à chaque draw | mineur | toujours présent | voir partie 3 |
| S12-D18 | `MaterialCache.Clear`, `ShaderManager.Clear` et `ShaderManager.Dispose` sans appelant de production | mineur | toujours présent | voir partie 3 |
| S12-D19 | Rechargement à chaud des shaders intégrés compilé en DirectX_11 pour un runtime DesktopGL (complément de D11) | question | corrigé | `CasaEngine.Editor/Runtime/EditorShaderSourceHotReloadService.cs:24` ; b8e45e99e (fix-content-runtime-audit-majors 4.4) ; Les shaders intégrés sont recompilés pour OpenGL, comme les effets de projet. L'essai à la main dans l'éditeur reste marqué à faire. |
| S12-D20 | Le dernier repli de technique perd `AlphaTest`, `Transparent` et `Skinned` sans avertissement | question | toujours présent | voir partie 3 |
| S12-D21 | Libellé surchargé de l'Inspector affiché avec ses balises `[b]…[/b]` (sous-module MGUI) | mineur | corrigé | `MGUI/MGUI.Core/UI/Inspector/InspectorRow.cs:375` ; MGUI ff583b02 ; Le gras n'est plus fait avec des balises : le nom s'affiche tel quel. Lu dans MGUI du dépôt principal, au même commit que la référence du sous-module. |
| S12-D22 | `material.set_property` contrôle une texture par l'extension `texture`, sans regarder le type d'asset demandé par la définition | mineur | toujours présent | voir partie 3 |
| S12-D23 | L'aperçu de matériau est figé sur la sphère : le cube et le plan sont du code mort | mineur | toujours présent | voir partie 3 |
| S12-D24 | MaterialDemo : le cube de verre et le panneau alpha-test ne se voient pas comme le code les décrit | question | à vérifier à l’écran | `CasaEngine.Demos/Demos/MaterialDemo.cs:316` ; La démo n'a pas changé sur ce point. Lancer MaterialDemo et chercher le disque vert découpé et le cube de verre translucide. |
| S12-D25 | MaterialDemo : les textes affichés par la démo contredisent son code | mineur | toujours présent | voir partie 3 |

### S13 : [retrodoc-review-models.md](retrodoc-review-models.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S13-D1 | La copie d'un `SkinnedMeshComponent` perd `SkinnedMeshAssetId` : une entité dupliquée dans l'éditeur est sauvée sans son maillage | bloquant | corrigé | `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:605` ; f3f5a777e, a69c40c87 ; La copie garde l'identifiant du modèle animé : une entité dupliquée s'enregistre avec son maillage et prend sa propre référence en entrant dans le monde. |
| S13-D2 | `SkinnedMesh.Initialize` réécrit les clips et le squelette du `RiggedModel` partagé | majeur | corrigé | `CasaEngine/Framework/Rendering/Models/SkinnedMesh.cs:43` ; 7b6521bca (fix-content-runtime-audit-majors 3.1), ADR-0492 ; Chaque modèle a son squelette et ses clips ; la géométrie partagée n'est plus réécrite. |
| S13-D3 | Aucun contrôle du nombre d'os : au-delà de 127 articulations, le modèle refuse de charger par une `IndexOutOfRangeException` sans contexte | majeur | corrigé | `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs:174` ; dadaad7cc (fix-content-runtime-audit-majors 3.3) ; Au-delà de 127 articulations, le chargement s'arrête avec un message qui donne le fichier, le nombre et la limite. |
| S13-D4 | Allocations à chaque frame dans les renderers de maillages et dans les bornes d'un sous-maillage | majeur | corrigé en partie | voir partie 3 |
| S13-D5 | Les tampons GPU d'un `StaticModel` ne sont libérés par personne au runtime | mineur | corrigé en partie | voir partie 3 |
| S13-D6 | `StaticMeshRendererComponent.TryReloadBuiltInShader` dispose l'effet du ciel chargé par `Game.Content` | majeur | doublon de S12-D5 |  |
| S13-D7 | Les plages d'indices d'un `.staticModel` ne sont pas validées au chargement : l'erreur sort dans le dessin, à chaque frame, et la file du renderer grossit | majeur | corrigé | `CasaEngine/Framework/Rendering/Models/StaticModelMesh.cs:370` ; 5118447ea (fix-content-runtime-audit-majors 3.2) ; Les plages d'indices sont contrôlées au chargement : une erreur nomme le maillage, qui n'est pas dessiné, et la file est vidée même en cas d'échec. |
| S13-D8 | Les bornes d'un maillage glTF incluent toujours l'origine | mineur | toujours présent | voir partie 3 |
| S13-D9 | Un nœud animé écrit en matrice non décomposable fait échouer tout le chargement | mineur | toujours présent | voir partie 3 |
| S13-D10 | Le rendu skinné n'utilise du matériau glTF que l'alpha, les deux faces, la coupure et le filtre | question | sur une branche | `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs:38` ; feature/skinned-pbr, en pause depuis le 2026-11-26 ; Un personnage glTF rouge sans image s'affiche blanc, et ses cartes de relief ou de métal sont ignorées, sauf matériau posé par code. Question toujours sans réponse. |
| S13-D11 | Code mort et état global dans `RiggedModel` et autour | mineur | toujours présent | voir partie 3 |
| S13-D12 | `StaticModel.RefreshResolvedMaterials` marque le modèle initialisé sans créer ses tampons | mineur | toujours présent | voir partie 3 |
| S13-D13 | Les ombres des maillages skinnés sont peut-être dessinées deux fois par frame | question | toujours présent | voir partie 3 |
| S13-D14 | Déclaration de sommet bâtie par un compteur statique mutable, et tangentes déclarées comme normales | mineur | toujours présent | voir partie 3 |
| S13-D15 | Plusieurs peaux : la première matrice inverse de liaison d'une articulation gagne pour toutes | question | toujours présent | voir partie 3 |
| S13-D16 | `skinning_mode_selection` est lu par `SkinnedMeshComponent.Load` mais jamais écrit : le mode de skinning d'un composant est perdu à la sauvegarde | majeur | corrigé | `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:1229` ; c954f81bd (fix-editor-file-safety 3.1) ; Le mode de déformation est enregistré quand il diffère du défaut, puis relu. |
| S13-D17 | `RootMotionMode` d'un `SkinnedMeshComponent` n'est ni lu ni écrit dans un fichier de monde ou d'entité | question | corrigé | `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:1234` ; 6c0509e1e, 4915df501 ; Le mode de déplacement racine est maintenant enregistré et relu avec le composant. |

### S14 : [retrodoc-review-skeletal-animation.md](retrodoc-review-skeletal-animation.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S14-D1 | Les couches d'animation ne sont pas avancées pendant la lecture d'un graphe, `Advance` et `DriveCurrentState` | bloquant | corrigé en partie | voir partie 3 |
| S14-D2 | En pause, un fondu croisé continue d'avancer et se termine | bloquant | corrigé en partie | voir partie 3 |
| S14-D3 | La lecture d'un graphe ne déclenche aucun événement : la ligne « Last Event » de l'éditeur reste vide | bloquant | corrigé | `CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs:781` ; c3ed9ebed (fix-audit-leftovers 7.4 ; réponse Q2, tasks.md:67) ; L'aperçu calcule lui-même les événements franchis, boucle comprise. Le graphe n'en émet toujours pas : choix de l'auteur (Q2). Le changement garde cette tâche en attente de contrôle. |
| S14-D4 | L'aperçu de clip applique le root motion sans tourner le déplacement par l'orientation du personnage | bloquant | corrigé | `CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs:804` ; aed97b302 (fix-audit-leftovers 7.3) ; Le déplacement est tourné par l'orientation du personnage, comme dans la démo. Le contrôle visuel de l'auteur reste noté « à faire » dans le plan. |
| S14-D5 | L'aperçu de clip avale toutes les exceptions en cherchant un maillage, et relit chaque `.model` du disque à chaque ouverture | majeur | corrigé en partie | voir partie 3 |
| S14-D6 | Des champs absents ou invalides des assets d'animation prennent une valeur par défaut sans avertissement | majeur | corrigé | `CasaEngine/Framework/Assets/Animations/AnimationClipAsset.cs:224` ; 7ad7b1181 (fix-content-runtime-audit-majors 3.4) ; Une clé sans valeur est ignorée au lieu de valoir zéro ; temps, parent et axe faux donnent un avertissement avec fichier et champ. Une clé absente d'un profil de retargeting reste muette. |
| S14-D7 | `WeightedBlendAnimationNode` ne retombe pas sur la pose de liaison, contrairement à sa doc | mineur | toujours présent | voir partie 3 |
| S14-D8 | `BlendSpace2DNode` cherche un triangle parmi tous les triplets à chaque évaluation | mineur | toujours présent | voir partie 3 |
| S14-D9 | `BlendSpace1DNode` : vérification d'ordre morte après un tri instable | mineur | toujours présent | voir partie 3 |
| S14-D10 | Les morphs suivent mal la boucle, l'inertialisation et les graphes | mineur | toujours présent | voir partie 3 |
| S14-D11 | `CurrentFrame` croît sans fin pour un clip en boucle | mineur | toujours présent | voir partie 3 |
| S14-D12 | Les contraintes peuvent être résolues sur une pose déjà contrainte | mineur | toujours présent | voir partie 3 |
| S14-D13 | Le debug draw du squelette trace l'axe Z vers -Z | mineur | toujours présent | voir partie 3 |
| S14-D14 | Deux correspondances vers la même articulation cible ne sont refusées qu'au retargeting | mineur | toujours présent | voir partie 3 |
| S14-D15 | `FootLockController.Release` suivi d'un contact déplace l'ancrage d'un coup, sans fondu de sortie | mineur | toujours présent | voir partie 3 |
| S14-D16 | `ValidateClip` lève une `NullReferenceException` pour un clip nul | mineur | toujours présent | voir partie 3 |
| S14-D17 | Échantillonnage coûteux : recherche linéaire des clés, et squelette entier rééchantillonné pour la seule racine | mineur | toujours présent | voir partie 3 |
| S14-D18 | Le tampon de sommets des morphs est recalculé et envoyé à chaque frame, même sans changement de poids | mineur | toujours présent | voir partie 3 |
| S14-D19 | L'aperçu de clip affiche le temps ramené sur la durée et non sur la période de boucle | mineur | corrigé | `CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs:1112` ; 8745ce4ca, 9c9521924 ; La nouvelle timeline s'arrête sur la durée jusqu'au vrai retour au début ; elle ne repart plus près de zéro trop tôt. |
| S14-D20 | Un événement placé au temps 0 n'est jamais déclenché | question | décidé par l’auteur | `openspec/changes/archive/2026-12-31-edit-clip-events-on-timeline/proposal.md:116` ; proposal.md:111 (« d'accord partout ») ; L'auteur a accepté la recommandation le 2026-12-31 : le jeu ne déclenche pas un événement à 0 s ; l'éditeur le bloque à la souris et avertit au clavier. |
| S14-D21 | Retargeting : la conversion de repère s'applique aux translations de toutes les articulations, mais aux rotations de la seule racine | question | toujours présent | voir partie 3 |
| S14-D22 | Les cibles de morph sont appliquées comme des positions absolues | question | toujours présent | voir partie 3 |
| S14-D23 | L'ouverture d'un `.skeletonAnim` depuis le Content Browser échoue sans message | majeur | corrigé | `CasaEngine.Editor/GameEditor.cs:8652` ; cc9ce1045 (fix-content-runtime-audit-majors 8.1) ; Un clip qui ne s'ouvre pas donne maintenant un avertissement avec le fichier et la cause, clé absente ou fichier illisible. |
| S14-D24 | Le delta de root motion ne tient pas compte du retour au début d'une boucle | question | toujours présent | voir partie 3 |
| S14-D25 | `SkinnedMeshComponent` relaie `AnimationEventTriggered` sans tenir compte de la politique d'exécution | mineur | toujours présent | voir partie 3 |
| S14-D26 | Les événements d'un clip joué en couche ne sont jamais déclenchés ; l'événement de `AnimationBlendDemo` ne part jamais | mineur | toujours présent | voir partie 3 |
| S14-D27 | L'index de début de recalcul de la pose n'est jamais remis à zéro au runtime : la mise à jour partielle de la pose modèle ne sert jamais | mineur | toujours présent | voir partie 3 |

### S15 : [retrodoc-review-sprites.md](retrodoc-review-sprites.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S15-D1 | Le cercle de collision affiché par l'éditeur n'est pas à la place du corps physique | bloquant | corrigé | `CasaEngine.Editor/Runtime/Overlays/EditorSpriteOverlayRenderer.cs:213` ; e0d34a935 (fix-audit-leftovers 4.3) ; Le cercle dessiné ajoute maintenant le rayon, comme le corps physique. Le contrôle à l'écran par l'auteur reste noté « à faire » dans le plan. |
| S15-D2 | L'aperçu de sprite de l'éditeur ne libère jamais son `Sprite` | majeur | corrigé | `CasaEngine.Editor/Runtime/EditorSpritePreviewComponent.cs:96` ; cc2261609 (fix-content-runtime-audit-majors 5.5) ; L'aperçu libère l'ancien sprite à chaque changement. |
| S15-D3 | `Renderer2DComponent` change l'état du GPU sans le restaurer | majeur | corrigé | `CasaEngine/Framework/Application/Components/Renderer2DComponent.cs:190` ; 12d8f9b69 (fix-content-runtime-audit-majors 5.7) ; Profondeur, faces, mélange et échantillonneur sont lus avant le dessin des files 2D puis remis après. |
| S15-D4 | `SpriteRendererComponent.DrawDirectly` laisse l'état du GPU modifié et alloue à chaque appel | majeur | sans objet | `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs` ; e6780ce37, ADR-0498 ; DrawDirectly a été supprimé, avec l'accord de l'auteur ; aucun jeu ne l'appelait. |
| S15-D5 | `DepthSortable2DComponent.Load` remplace en silence les valeurs invalides par les valeurs par défaut | majeur | corrigé | `CasaEngine/Framework/Scene/Entities/Components/DepthSortable2DComponent.cs:161` ; b971e6064 (fix-content-runtime-audit-majors 5.3) ; Une clé de tri illisible ou trop grande donne un avertissement avec le composant, la clé et la valeur ; plus d'exception. |
| S15-D6 | Une clé absente dans un `.sprite` produit une `NullReferenceException` sans contexte | majeur | corrigé | `CasaEngine/Framework/Assets/Sprites/SpriteData.cs:60` ; 21a9af926 (fix-content-runtime-audit-majors 5.4) ; Une clé absente donne une erreur qui nomme le sprite et le champ, collisions et points d'accroche compris. |
| S15-D7 | `SpriteAssetInspectorPanel.TryLoadAsset` avale toutes les exceptions | majeur | corrigé | `CasaEngine.Editor/Controls/SpriteAssetInspectorPanel.cs:336` ; 8abdf5613 (fix-content-runtime-audit-majors 5.2) ; Le fichier et la cause sont écrits dans le journal, clé absente comprise. |
| S15-D8 | Au runtime, le debug draw ne dessine que les collisions rectangulaires | majeur | décidé par l’auteur | `openspec/changes/fix-content-runtime-audit-majors/proposal.md:66` ; proposal.md:64, tasks.md:69 ; Mis à l'écart avec l'accord de l'auteur le 2026-12-25 : affichage allumé nulle part, et le débogage de la physique dessine déjà les ronds. |
| S15-D9 | La file de sprites de `Renderer2DComponent` place et coupe faux, sur un chemin sans appelant | mineur | toujours présent | voir partie 3 |
| S15-D10 | `StaticSpriteComponent.SpriteEffect` est une propriété publique morte | mineur | sans objet | `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs` ; c913f251e ; La propriété sans effet a été supprimée. |
| S15-D11 | `StaticSpriteComponent` ignore `SpriteData.PsxSemiTransparency` | question | toujours présent | voir partie 3 |
| S15-D12 | Références conservées indéfiniment par `SpriteRendererComponent` | mineur | toujours présent | voir partie 3 |
| S15-D13 | `QueuePsxQuad` n'assigne pas tous les champs, contrairement à son commentaire | mineur | toujours présent | voir partie 3 |
| S15-D14 | Des `BlendState` statiques partagés entre plusieurs `GraphicsDevice` | question | toujours présent | voir partie 3 |
| S15-D15 | Les ressources GPU ne sont pas libérées | mineur | toujours présent | voir partie 3 |
| S15-D16 | `psx_semi_transparency` accepte aussi un nombre écrit en chaîne | mineur | toujours présent | voir partie 3 |
| S15-D17 | Une vignette remplace l'instance d'asset du gestionnaire | question | toujours présent | voir partie 3 |
| S15-D18 | `ReloadSpriteAsset` reconnaît un sprite par son nom et peut garder un sprite périmé | question | toujours présent | voir partie 3 |
| S15-D19 | Code mort | mineur | corrigé en partie | voir partie 3 |
| S15-D20 | Recherche des paramètres d'effet par chaîne, pour chaque entrée et chaque frame | mineur | toujours présent | voir partie 3 |
| S15-D21 | L'inspecteur de sprite ne permet de modifier ni le mode PSX ni la planche | mineur | toujours présent | voir partie 3 |
| S15-D22 | Le comparateur mélange entrées triées par clé et entrées sans clé | question | toujours présent | voir partie 3 |
| S15-D23 | `DrawStaticBatch` vide le vertex buffer au lieu de restaurer le précédent | mineur | toujours présent | voir partie 3 |
| S15-D24 | Rouvrir un sprite ouvert et modifié relit le fichier et perd les changements suivis par l'historique | bloquant | corrigé | `CasaEngine.Editor/GameEditor.cs:7100` ; 07d5bf55c (fix-editor-data-loss 3.4) ; Rouvrir un sprite modifié ne relit plus le fichier : le test tient compte de l'historique. |
| S15-D25 | La rotation d'une collision de sprite est enregistrée et modifiable, mais n'a aucun effet | bloquant | corrigé | `CasaEngine/Framework/Scene/Entities/Components/SpriteCollisionHelper.cs:65` ; b2fada337, c2c87b500, 631bb747a, ADR-0443 ; La rotation d'un rectangle tourne maintenant le corps et le dessin de l'éditeur. Le guide de l'éditeur dit encore qu'elle n'a aucun effet. |
| S15-D26 | `StaticSpriteComponent.Draw` ne dessine pas les composants enfants | question | toujours présent | voir partie 3 |
| S15-D27 | Un nom de profil de collision inconnu lève une exception à la création des corps, y compris au rechargement qui suit une sauvegarde | bloquant | corrigé | `CasaEngine/Framework/Scene/Entities/Components/SpriteCollisionHelper.cs:26` ; e0d2a88a6 (fix-audit-leftovers 4.2) ; Un profil inconnu donne un avertissement qui le nomme, puis le profil Trigger ; plus d'exception ni de faux échec d'enregistrement. |
| S15-D28 | Après `ReloadSpriteAsset`, `StaticSpriteComponent` ne tient plus sa `SpriteData` par une prise comptée | question | toujours présent | voir partie 3 |
| S15-D29 | Un sprite à clé de tri qui porte un mode PSX met en file deux entrées de même clé, sans départage | question | toujours présent | voir partie 3 |
| S15-D30 | `SpriteRendererComponent.TryReloadBuiltInShader` dispose un effet chargé par `Game.Content` | majeur | corrigé | `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:265` ; 4f1365fd7 (fix-content-runtime-audit-majors 5.1) ; Le composant possède maintenant sa copie du shader : le rechargement ne détruit plus l'exemplaire partagé. |
| S15-D31 | L'éditeur écrit `viewport.editor.json` à chaque fermeture, mais ne le relit que si `layout.editor.json` existe | mineur | toujours présent | voir partie 3 |
| S15-D32 | La sauvegarde d'un monde par l'éditeur réécrit le viewport et la distance de vue de la caméra | mineur | corrigé en partie | voir partie 3 |
| S15-D33 | La ligne « Collision Tools » de l'Inspector de sprite ne passe pas à la ligne et ne défile pas horizontalement | mineur | toujours présent | voir partie 3 |
| S15-D34 | `PhysicsBaseComponent.Update` écrit la pose monde du corps dans le transform local de son parent | bloquant | corrigé | `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs:343` ; f0c2b0024, ADR-0431 (fix-child-entity-world-pose 2.1) ; La pose du corps est convertie dans le repère du parent, y compris sous un parent en miroir ; le « TODO bug » a disparu. |
| S15-D35 | Le commentaire de `SpritePreviewViewport` annonce « pan, zoom, F » alors que la vue n'a que le zoom à la molette | mineur | toujours présent | voir partie 3 |

### S16 : [retrodoc-review-animation2d.md](retrodoc-review-animation2d.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S16-D1 | Toute modification faite dans l'éditeur Animation2D efface les keyframes de collision de l'animation | bloquant | corrigé | `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:3189` ; 7c9ca3692 ; L'historique de l'éditeur passe par l'écriture complète de l'asset : les volumes de collision sont gardés. |
| S16-D2 | Un clip `Once` dont le temps tombe exactement sur sa durée n'est pas déclaré terminé | majeur | corrigé | `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs:77` ; 447c438ed ; Le clip se termine dès que le temps atteint exactement la durée. |
| S16-D3 | `Draw` journalise une erreur à chaque frame pour toute partie visible sans sprite résolu | majeur | corrigé | `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:583` ; d91ee5848 ; Une partie sans image ne dit rien ; une image introuvable est signalée une seule fois. |
| S16-D4 | L'ouverture et le rechargement d'un `.anim2d` dans l'éditeur avalent l'exception sans la journaliser | majeur | corrigé | `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:628` ; 3103c90a1 ; Le fichier et la cause sont journalisés, à l'ouverture comme au rechargement. |
| S16-D5 | Une erreur de donnée des keyframes de collision lève depuis `Update` | majeur | corrigé | `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:973` ; c83ab91bc ; Profil inconnu : repli sur Trigger avec un avertissement. L'exception « has no shape » reste, mais un fichier sans forme échoue dès le chargement ; seul du code peut y mener. |
| S16-D6 | Des keyframes de piste hors ordre donnent une durée fausse et un échantillonnage faux, sans aucun signalement | majeur | corrigé | `CasaEngine/Framework/Assets/Animations/Animation2dData.cs:275` ; 89e086104 ; Les clés de toutes les pistes sont triées au chargement, avec un avertissement. |
| S16-D7 | Une animation introuvable fait échouer `InitializeWithWorld`, alors qu'un sprite introuvable est rattrapé | mineur | toujours présent | voir partie 3 |
| S16-D8 | `Update` déréférence `World.ExecutionPolicy` sans la tolérance au null des autres lecteurs du même fichier | mineur | toujours présent | voir partie 3 |
| S16-D9 | `SetCurrentAnimation` compare les animations par nom | mineur | toujours présent | voir partie 3 |
| S16-D10 | La valeur `PingPong` d'`AnimationType` est acceptée et proposée, mais jouée comme `Once` | mineur | toujours présent | voir partie 3 |
| S16-D11 | `AnimatedSpriteComponent.Load` plante sur `animations` absent et accumule les ids s'il est appelé deux fois | mineur | toujours présent | voir partie 3 |
| S16-D12 | `lane_id` est lu mais jamais écrit par la sauvegarde d'asset, alors que le snapshot d'historique l'écrit | mineur | corrigé | `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:386` ; e0e2d1ec8 ; La sauvegarde écrit la ligne de la piste. |
| S16-D13 | Une propriété ou une interpolation donnée par un nombre se charge, puis lève à l'enregistrement de l'animation | mineur | toujours présent | voir partie 3 |
| S16-D14 | Un événement placé à 0 s n'est jamais déclenché | question | sur une branche | `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs:146` ; d74579341 (xcasadio/animation2d-event-at-zero) ; Sur main un événement placé à 0 s ne part jamais ; la branche le déclenche au lancement et à chaque tour de boucle, spec comprise. |
| S16-D15 | `Seek(Duration)` sur un clip `Loop` échantillonne la clé de fin au lieu de 0 | question | toujours présent | voir partie 3 |
| S16-D16 | `AnimatedSpriteComponent.Draw` n'appelle pas `base.Draw` | question | toujours présent | voir partie 3 |
| S16-D17 | Les événements d'un même pas sont déclenchés dans l'ordre de la liste (partie, puis temps), pas dans l'ordre du temps | mineur | toujours présent | voir partie 3 |
| S16-D18 | Le panneau Animation2D formate deux chaînes à chaque `Update` de l'éditeur | majeur | corrigé | `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:1318` ; 00d3ae58e ; Écarté par l'auteur le 2026-12-25, puis corrigé en passant : le texte du zoom n'est refait que s'il change, le temps est tenu par la barre de lecture commune. |
| S16-D19 | Code mort : `AnimationData`, `Animation2d.Initialize` et `Animation2d.Reset` | mineur | toujours présent | voir partie 3 |
| S16-D20 | Commentaires de code en français dans l'outil d'éditeur | mineur | toujours présent | voir partie 3 |
| S16-D21 | `CreatePhysicsForEachFrame` est public et modifiable, mais ni sauvegardé ni chargé | mineur | corrigé | `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:105` ; cee2308f7 ; Le réglage est enregistré et relu. |
| S16-D22 | `Update` quitte avant `base.Update` quand la politique coupe les sprites animés : ni les enfants ni le cache de matrice ne sont mis à jour | mineur | toujours présent | voir partie 3 |
| S16-D23 | Le texte d'état du panneau Animation2D n'est jamais placé dans l'interface : tous ses messages sont invisibles | mineur | toujours présent | voir partie 3 |
| S16-D24 | Code mort dans le panneau Animation2D : sauvegarde, rechargement, ajout d'événement et validation sans appelant | mineur | toujours présent | voir partie 3 |

### S17 : [retrodoc-review-tilemaps.md](retrodoc-review-tilemaps.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S17-D1 | Le collisionneur d'un rectangle de collision fusionné ne connaît que sa cellule en haut à gauche | bloquant | corrigé | `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:1756` ; 9a77c8637 ; Chaque tuile cassable a son propre corps. Les murs non cassables restent fusionnés et ne donnent que leur première cellule, limite documentée. Essai en jeu encore marqué à faire. |
| S17-D2 | `TileCollisionManager.GetTileData` lit toujours le premier tileset | bloquant | corrigé | `CasaEngine/Framework/Assets/TileMap/TileCollisionManager.cs:73` ; ccb9be537 ; La tuile est cherchée dans le tileset que nomme sa cellule. |
| S17-D3 | Une auto-tuile sur une couche à tri dynamique lève une exception à chaque dessin | bloquant | corrigé | `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:725` ; 7d1e3a472 ; Plus d'exception : l'auto-tuile est sautée dans une couche triée, avec un seul avertissement. Elle y reste donc invisible. |
| S17-D4 | L'importeur Tiled donne aux couches un `zOffset` qui atteint 1 dès la onzième couche | majeur | corrigé | `CasaEngine.EditorServices/Tiled/TiledMapImporter.cs:119` ; 1b2584c88 ; Le décalage reste sous 1 quel que soit le nombre de couches. Les cartes déjà importées ne changent pas. |
| S17-D5 | `TileMapComponent.Draw` ne dessine pas les composants enfants | question | toujours présent | voir partie 3 |
| S17-D6 | Les drapeaux de rotation diagonale et hexagonale sont importés et enregistrés mais jamais rendus | mineur | toujours présent | voir partie 3 |
| S17-D7 | Une collision de tuile non rectangulaire devient une boîte de la taille de la tuile, sans message | mineur | toujours présent | voir partie 3 |
| S17-D8 | Les collisions de tuile ignorent le profil et la rotation de leur `Collision2d` | question | corrigé en partie | voir partie 3 |
| S17-D9 | Les corps de collision ne suivent pas un déplacement de la carte | question | toujours présent | voir partie 3 |
| S17-D10 | Des réglages lus et sauvegardés n'ont aucun consommateur dans le dépôt | question | toujours présent | voir partie 3 |
| S17-D11 | Code mort dans le périmètre | mineur | toujours présent | voir partie 3 |
| S17-D12 | Des erreurs de données de tileset sortent sans contexte, ou pas du tout | mineur | toujours présent | voir partie 3 |
| S17-D13 | `ChunkTileSize` n'a pas de borne haute alors que les index du chunk sont sur 16 bits | mineur | toujours présent | voir partie 3 |
| S17-D14 | L'importeur Tiled ignore des couches sans prévenir et valide peu ses entrées | mineur | toujours présent | voir partie 3 |
| S17-D15 | Le format XML de Tiled exige un attribut `gid` sur chaque `<tile>` | question | toujours présent | voir partie 3 |
| S17-D16 | L'aperçu de l'éditeur ne rend pas la carte comme le runtime | mineur | toujours présent | voir partie 3 |
| S17-D17 | Le document de carte se redessine à chaque frame dès qu'une cellule est animée | mineur | toujours présent | voir partie 3 |
| S17-D18 | La copie d'un `TileMapComponent` partage la `TileMapData` de l'original | question | toujours présent | voir partie 3 |
| S17-D19 | Changer `ChunkTileSize` après l'initialisation désaligne le marquage des chunks | mineur | toujours présent | voir partie 3 |
| S17-D20 | Une auto-tuile ignore les drapeaux de retournement de sa cellule | mineur | toujours présent | voir partie 3 |
| S17-D21 | Correction de D13 : 128 cellules par côté tiennent dans les index 16 bits | question | doublon de S17-D13 |  |
| S17-D22 | Un import Tiled refusé laisse dans le dossier la copie de la carte et les fichiers déjà écrits, sans entrée d'historique | mineur | corrigé | `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:588` ; 09a61563c, 4d96feee1 ; Un import refusé retire les fichiers qu'il a écrits et ses entrées du catalogue. |
| S17-D23 | Rouvrir une carte déjà ouverte relit le fichier et remet à zéro la vue du document | mineur | toujours présent | voir partie 3 |

### S18 : [retrodoc-review-backdrop-layers-and-screen-effects.md](retrodoc-review-backdrop-layers-and-screen-effects.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S18-D1 | Une texture absente du catalogue fait lever `Update` des couches défilantes et cellulaires à chaque frame | majeur | corrigé | `CasaEngine/Framework/Application/Components/ScrollingLayerComponent.cs:125` ; 99874affb ; Le chargement d'une texture de calque est protégé ; même correction dans le composant des calques cellulaires. |
| S18-D2 | Des couches défilantes sans `SetConfiguration` divisent par zéro à chaque `Update` | majeur | corrigé | `CasaEngine/Framework/Rendering/ScrollingLayers/ScrollingLayerService.cs:179` ; 54022f395 ; Le service vérifie maintenant que le canevas existe. |
| S18-D3 | Les soumissions faites depuis `Update` se répètent quand plusieurs `Update` précèdent un `Draw` | question | toujours présent | voir partie 3 |
| S18-D4 | Les couches et les quads d'effet prennent le ciseau du device au moment de `Update`, et leur documentation dit le contraire | question | toujours présent | voir partie 3 |
| S18-D5 | Exceptions du getter `GraphicsDevice` avalées en silence, à chaque `Update` | mineur | toujours présent | voir partie 3 |
| S18-D6 | `ResolveTextures` public des couches est réécrit par l'`Update` suivant | mineur | toujours présent | voir partie 3 |
| S18-D7 | `FrozenFrameComponent.Draw` laisse l'état du GPU modifié | mineur | toujours présent | voir partie 3 |
| S18-D8 | `ScreenFeedbackDecision.CopyOutputToRetainedTarget` est calculé et jamais lu | mineur | toujours présent | voir partie 3 |
| S18-D9 | Les prises de texture des images tronquées restent tenues jusqu'à la résolution suivante | mineur | toujours présent | voir partie 3 |
| S18-D10 | Un `SetLayers` vide fait tourner le compteur de vague | question | toujours présent | voir partie 3 |
| S18-D11 | La ligne source d'une cellule s'enroule sur 256, pas sa hauteur | question | toujours présent | voir partie 3 |

### S19 : [retrodoc-review-particles.md](retrodoc-review-particles.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S19-D1 | Un émetteur en espace `Local`, valeur par défaut, est dessiné autour de l'origine du monde et non de l'entité | bloquant | corrigé | `CasaEngine/Framework/Particles/Rendering/ParticleRenderPacketExtractor.cs:104` ; 3d1f2936f ; Un émetteur local est dessiné et trié autour de son entité. |
| S19-D2 | Le chargement d'un `.particle` ne valide rien et ne signale aucun champ manquant | majeur | corrigé en partie | voir partie 3 |
| S19-D3 | `ParticleRendererComponent` avale l'échec de chargement d'une texture et ne réessaie jamais | majeur | corrigé | `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs:663` ; c9cd00865, 58dcf5339 (fix-content-runtime-audit-majors) ; Une image absente donne un avertissement, une fois. L'aperçu de l'éditeur réessaie au redémarrage ; en jeu l'image de repli reste. |
| S19-D4 | L'ouverture d'un `.particle` dans l'éditeur échoue sans rien journaliser, alors que la commande distante renvoie aux journaux | majeur | corrigé | `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs:526` ; 59674e243 (fix-content-runtime-audit-majors) ; L'échec d'ouverture est écrit au journal avec le fichier et la cause. |
| S19-D5 | La vignette d'un `.particle` jette l'exception et les erreurs de validation | majeur | corrigé | `CasaEngine.Editor/ContentBrowser/Services/ParticleSceneThumbnailRenderer.cs:343` ; 59674e243 (fix-content-runtime-audit-majors) ; La vignette qui échoue écrit un avertissement avec le fichier et la cause. |
| S19-D6 | `particle.set_property` répond succès quand la modification a levé | mineur | toujours présent | voir partie 3 |
| S19-D7 | Le `Looping` de chaque émetteur est écrasé par celui du composant | mineur | toujours présent | voir partie 3 |
| S19-D8 | Quatre champs d'authoring sont stockés et édités sans effet au runtime, dont `Enabled`, que le gizmo respecte | mineur | corrigé en partie | voir partie 3 |
| S19-D9 | L'aperçu de l'éditeur reformate son texte de métriques à presque chaque frame | majeur | décidé par l’auteur | `CasaEngine.Editor/Controls/ParticlePreviewViewport.cs:263` ; openspec/changes/fix-content-runtime-audit-majors/proposal.md:68 (approbation ligne 64) ; Code inchangé : l'auteur a approuvé cette mise à l'écart le 2026-12-25 (éditeur seulement, coût non mesuré). |
| S19-D10 | Le tri des paquets est un tri par insertion de toute la liste à chaque flush, et sa comparaison n'est pas transitive | mineur | corrigé en partie | voir partie 3 |
| S19-D11 | `ParticleBurst` se dit en temps normalisé, le runtime le lit en secondes | mineur | toujours présent | voir partie 3 |
| S19-D12 | La « migration » v1 vers v2 ne fait que réécrire le numéro, et un fichier sans version est lu comme courant | mineur | toujours présent | voir partie 3 |
| S19-D13 | Le dégradé de couleur initiale n'est lu qu'en t = 0 | question | toujours présent | voir partie 3 |
| S19-D14 | `foreach` sur les passes d'effet dans le flush des particules | question | toujours présent | voir partie 3 |
| S19-D15 | Un `.particle` illisible ou absent du catalogue fait échouer `InitializeWithWorld` | mineur | corrigé | `CasaEngine/Framework/Scene/Entities/Components/ParticleSystemComponent.cs:506` ; e1bb1e6a1, a20a6f7f0 ; Un effet illisible ou absent donne une erreur avec l'entité ; le monde continue de se charger. |
| S19-D16 | Ni l'Inspector de particules ni `particle.set_property` n'exposent l'espace de simulation ; Add Emitter crée un émetteur `Local` qu'on ne peut pas corriger dans l'outil | mineur | corrigé en partie | voir partie 3 |
| S19-D17 | Les dégradés Fire, Smoke et Magic ont un alpha nul en t = 0 : pris comme couleur initiale, ils rendent chaque particule transparente toute sa vie | bloquant | corrigé | `CasaEngine.Editor/ParticleEmitterPresets.cs:89` ; 8f01c9527, 79ad443df, 4a1fcd6dd (fix-shadow-casters-and-content) ; Les préréglages et la démo partent d'une couleur visible, le fondu est joué sur la vie, et l'éditeur refuse les dégradés invisibles comme couleur de départ. |
| S19-D18 | Une version 0 ou négative est refusée avec le message « newer than supported » | mineur | toujours présent | voir partie 3 |

### S20 : [retrodoc-review-audio.md](retrodoc-review-audio.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S20-D1 | La doc de `PsxSpu` dit que l'hébergement par le mixeur n'existe pas encore | mineur | sans objet | 87a2aac82 (remove-psx-audio) ; La puce sonore PlayStation a été retirée du moteur. |
| S20-D2 | `.sound` et `SoundEmitterComponent` : une partie des clés est lue sans contrôle de type | mineur | toujours présent | voir partie 3 |
| S20-D3 | `MonoGameAudioBackend.Play` perd son slot si `Bind`, `ApplyParameters` ou `Play` lève autre chose que les deux exceptions attendues | mineur | toujours présent | voir partie 3 |
| S20-D4 | Un clip qui ne se charge pas est redemandé à chaque `PlaySound` | mineur | toujours présent | voir partie 3 |
| S20-D5 | L'ajout d'un effet de bus recrée l'état DSP à chaque tentative de la file | mineur | toujours présent | voir partie 3 |
| S20-D6 | Un envoi de bus ajouté ou retiré change de niveau d'un coup, sans rampe | mineur | toujours présent | voir partie 3 |
| S20-D7 | Gain, pan et débit de modulation publiés en trois écritures séparées | question | toujours présent | voir partie 3 |
| S20-D8 | Types concrets de backend testés hors du mécanisme des capacités optionnelles | mineur | toujours présent | voir partie 3 |
| S20-D9 | Le validateur du `.audioMixer` ignore les envois et les duckings du mixeur vivant | mineur | toujours présent | voir partie 3 |
| S20-D10 | `sound.set_property` ne peut pas rendre sa distance illimitée à un son | mineur | toujours présent | voir partie 3 |
| S20-D11 | `sound.get` est déclaré en lecture seule mais ouvre le son dans son panneau | question | toujours présent | voir partie 3 |
| S20-D12 | Attente active bornée du thread du jeu quand la file de commandes est pleine | question | toujours présent | voir partie 3 |
| S20-D13 | `SoundEmitterComponent.Load` : trois autres clés lues sans contrôle de type | mineur | doublon de S20-D2 |  |
| S20-D14 | `sound.set_property` se dit non annulable alors que le changement entre dans l'historique, que `history.undo` n'atteint pas | mineur | corrigé | `CasaEngine.Editor/Remote/EditorRemoteSoundCommands.cs:148` ; ccacab15f ; La description dit maintenant la vérité : l'éditeur annule, history.undo non. Un vieux commentaire « Sounds have no history » reste dans GameEditor.Remote.cs:572. |
| S20-D15 | La ligne d'état de l'Inspector du son garde son texte de départ après le chargement | mineur | toujours présent | voir partie 3 |
| S20-D16 | Les faders du mixer s'abonnent à l'événement de `MGSlider` qui alloue | mineur | toujours présent | voir partie 3 |
| S20-D17 | Reload d'un son abandonne sans demander les modifications non sauvées et l'historique | question | toujours présent | voir partie 3 |

### S21 : [retrodoc-review-video-guide.md](retrodoc-review-video-guide.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S21-D1 | L'en-tête du conteneur est lu par un seul `Stream.Read` | mineur | toujours présent | voir partie 3 |
| S21-D2 | Des champs `u32` de l'en-tête sont convertis en `int` ou en `long` sans borne | mineur | toujours présent | voir partie 3 |
| S21-D3 | Le commentaire de `VideoSpriteComponent` ne cite pas la clé JSON `draw_order` | mineur | toujours présent | voir partie 3 |
| S21-D4 | `InitializeWithWorld` cache l'entité, et la sauvegarde de l'éditeur écrit alors `is_visible: false` | question | toujours présent | voir partie 3 |

### S22 : [retrodoc-review-cutscenes.md](retrodoc-review-cutscenes.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S22-D1 | Un `blend_mode` inconnu de `FadeScreen` devient `Additive` sans erreur de format | majeur | corrigé | `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs:235` ; 099cc7688 ; Une valeur inconnue est relevée comme erreur de format au lieu d'être remplacée sans rien dire. |
| S22-D2 | Les champs des premières actions sont lus sans erreur de format : une valeur mal formée fait échouer le chargement de tout l'asset | majeur | corrigé | `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs:137` ; 099cc7688 ; Un nombre invalide est relevé comme erreur de format, avec le nom du champ. |
| S22-D3 | Version : message faux pour une version nulle ou négative, `schema_version` écrit mais jamais lu | mineur | corrigé | `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs:26` ; 9d58447dd ; La version du fichier est lue et contrôlée, et la version 1 est convertie. Une version qui n'est pas un entier lève encore une autre exception. |
| S22-D4 | Valeurs ignorées sans message au chargement, conformément à la spec | question | toujours présent | voir partie 3 |
| S22-D5 | Allocations par tour de `Repeat` et à chaque `Parallel` dans la mise à jour des coroutines | mineur | toujours présent | voir partie 3 |
| S22-D6 | L'échec d'un `NavigateTo` n'est pas journalisé, contrairement aux autres actions | mineur | toujours présent | voir partie 3 |
| S22-D7 | `FadeMusic` dit avancer avec le delta réel, il avance avec le delta mis à l'échelle | mineur | toujours présent | voir partie 3 |
| S22-D8 | Un son introuvable ou un monde sans jeu ne fait pas échouer la lecture | question | toujours présent | voir partie 3 |
| S22-D9 | `ExitOnInput` n'attrape que `InvalidOperationException` en lisant le mapping et la cutscène suivante | question | toujours présent | voir partie 3 |
| S22-D10 | `Save` d'une action inconnue n'écrit que son `type` | mineur | toujours présent | voir partie 3 |
| S22-D11 | `CutsceneBindingComponent`, donnée de l'éditeur, est un composant du runtime | question | décidé par l’auteur | `CasaEngine/Framework/Scene/Entities/Components/CutsceneBindingComponent.cs:26` ; ADR-0313:5, choix approuvés par l'auteur le 2026-12-12 ; L'ADR porte l'accord de l'auteur, mais son statut est encore « Proposed ». |
| S22-D12 | La ligne de temps de l'aperçu formate une chaîne à chaque dixième de seconde | mineur | toujours présent | voir partie 3 |
| S22-D13 | `CutscenePreviewSettings.Load` écarte sans message les entrées invalides | mineur | toujours présent | voir partie 3 |
| S22-D14 | L'écriture JSON des assets vit dans le runtime | question | corrigé | `CasaEngine.EditorServices/Cutscenes/CutsceneAssetJsonWriter.cs:17` ; 893877e91, ADR-0527 ; L'écriture des cinématiques a quitté le moteur pour les services de l'éditeur. |
| S22-D15 | `project.save` répond `saved: true` quand la sauvegarde d'une cutscene est refusée | mineur | corrigé en partie | voir partie 3 |

### S23 : [retrodoc-review-dialogue-and-fonts.md](retrodoc-review-dialogue-and-fonts.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S23-D1 | Les options Yarn (`->`) bloquent le dialogue sans aucun signal | majeur | corrigé | `CasaEngine/Framework/Dialogue/Yarn/YarnDialogueRunner.cs:183` ; 276a88ba5 ; Un choix écrit un message et arrête le dialogue, selon la réponse de l'auteur ; les choix ne sont toujours pas affichés. |
| S23-D2 | `DialogueService` n'est attaché ni au `World` ni au contexte de jeu, contrairement à ADR-0022 | majeur | décidé par l’auteur | `CasaEngine/Framework/Dialogue/Runtime/DialogueService.cs:5` ; ADR-0022, note du 2026-12-25 (S23-D2) ; L'auteur a répondu que le rattachement du dialogue au monde est laissé pour plus tard. |
| S23-D3 | Erreurs de markup avalées : journal par `Debug.WriteLine`, absent en Release | majeur | corrigé | `CasaEngine/Framework/Dialogue/Yarn/YarnLineTextParser.cs:70` ; 276a88ba5 ; Un balisage invalide est signalé puis affiché tel quel ; une commande non prise en charge est aussi écrite dans le journal. |
| S23-D4 | Sauvegarde d'un asset de dialogue dans le runtime, sans appelant de production | majeur | corrigé | `CasaEngine.EditorServices/Dialogue/DialogueAssetJsonWriter.cs:8` ; 4e27e26bb ; L'écriture du dialogue existe dans les services de l'éditeur. Mais seuls les tests appellent le compilateur Yarn : aucun import .yarn dans l'éditeur. |
| S23-D5 | Chargement d'un `.dialogue` : valeurs manquantes remplacées en silence, message de version faux, texte `null` qui casse plus tard | mineur | toujours présent | voir partie 3 |
| S23-D6 | `YarnDialogueRunner.Start` refuse sans dire pourquoi, et un programme corrompu lève sans contexte | mineur | toujours présent | voir partie 3 |
| S23-D7 | Une ligne sans texte affiche son identifiant, sans avertissement | mineur | toujours présent | voir partie 3 |
| S23-D8 | `StateChanged` manque la sortie de `AwaitingChoice` par `ShowLine`, et se lève sans transition par `ShowChoices` | mineur | toujours présent | voir partie 3 |
| S23-D9 | Libellés de choix non validés un par un | mineur | toujours présent | voir partie 3 |
| S23-D10 | Le chargeur de police ne valide que le `face` et les lignes `page` ; le reste échoue dans FontStashSharp sans le nom du fichier | mineur | toujours présent | voir partie 3 |
| S23-D11 | `YarnDialogueCompiler.CompileString` convertit toute exception en diagnostic | mineur | toujours présent | voir partie 3 |
| S23-D12 | Analyseur de markup statique partagé au lieu d'un par runner | mineur | corrigé | `CasaEngine/Framework/Dialogue/Yarn/YarnLineTextParser.cs:19` ; cf8cca874 ; L'analyseur n'est plus recréé à chaque réplique : il y en a un par fil d'exécution. |
| S23-D13 | Le nom du locuteur et le texte sont réinjectés dans le markup de MGUI | question | toujours présent | voir partie 3 |
| S23-D14 | Deux propriétaires peuvent fermer la boîte : `YarnDialogueRunner.Stop` ferme le présentateur même ouvert par un autre | question | toujours présent | voir partie 3 |
| S23-D15 | Libérer une police retire du moteur de texte la famille d'une autre police encore tenue | mineur | toujours présent | voir partie 3 |
| S23-D16 | `DialogueScreen(IDialoguePresenter)` affiche un bouton Close qui ne fait rien | mineur | toujours présent | voir partie 3 |

### S24 : [retrodoc-review-ui-screens.md](retrodoc-review-ui-screens.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S24-D1 | Rétablir un ajout ou une duplication recrée un autre nœud et détache la suite de l'historique | bloquant | corrigé | `CasaEngine.EditorServices/ScreenEditor/Commands/AddNodeCommand.cs:54` ; fa628386e (fix-editor-data-loss) ; Rétablir remet les mêmes nœuds, pour l'ajout comme pour la duplication : la suite de l'historique reste valable. |
| S24-D2 | Le rechargement sur changement externe jette les modifications non enregistrées | bloquant | corrigé | `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs:1187` ; 0841d114e, 63a4cfe31, 4ace0991f (fix-editor-data-loss) ; Les modifications non enregistrées sont gardées avec un avertissement, et l'enregistrement demande avant d'écraser. L'historique d'un écran rechargé est oublié (d86322e6c). |
| S24-D3 | L'export PNG ne restaure pas la cible de rendu sur exception, avale l'erreur et n'écrase pas proprement le fichier | majeur | corrigé | `CasaEngine.Editor/Controls/UIScreenPngExport.cs:45` ; ac764fa9a (fix-editor-and-ui-audit-majors) ; Cible toujours restaurée, erreur signalée, fichier remplacé en entier, et seul le cadre d'aperçu visible est exporté. Contrôle visuel de l'auteur encore noté en attente. |
| S24-D4 | L'aperçu démarre à `preview_resolution`, contrairement à la spec | majeur | corrigé en partie | voir partie 3 |
| S24-D5 | Un `UIRoot` disposé reste abonné au jeu et ne libère pas ses ressources GPU | majeur | décidé par l’auteur | `openspec/changes/fix-editor-and-ui-audit-majors/tasks.md:57` ; openspec/changes/fix-editor-and-ui-audit-majors/tasks.md:57; e546441ed ; La fuite principale est corrigée : la vue quitte les événements du jeu. Restent un SpriteBatch, un PrimitiveBatch et un ContentManager par vue, laissés de côté par l'auteur. |
| S24-D6 | `ViewRenderHost.GetMouseState` alloue une closure LINQ à chaque frame | majeur | corrigé | `CasaEngine/Framework/UI/ViewRenderHost.cs:116` ; 0262ecd7d (fix-editor-and-ui-audit-majors) ; La vue est cherchée sans LINQ ni closure. |
| S24-D7 | Allocations pendant le dessin de l'UI | majeur | corrigé | `CasaEngine/Framework/UI/Backend/MonoGame/Primitives/CasaLegacyShapeRenderer2D.cs:135` ; 913573d87 (fix-editor-and-ui-audit-majors) ; Réglages, points et portées de masque sont réutilisés. Il reste un ToList, seulement pour un appelant qui ne donne pas une liste. |
| S24-D8 | `CasaUIAssetProvider.TryLoadTexture` avale l'exception sans trace | majeur | corrigé | `CasaEngine/Framework/UI/Backend/MonoGame/Assets/CasaUIAssetProvider.cs:147` ; 55e77c987 (fix-editor-and-ui-audit-majors) ; Une image d'interface illisible donne un avertissement par nom. |
| S24-D9 | L'éditeur d'écrans échoue en silence à l'ouverture et à la copie | majeur | corrigé | `CasaEngine.Editor/GameEditor.cs:8568` ; d260bd8e8, be48e7c9a (fix-editor-and-ui-audit-majors) ; Un écran illisible et une copie refusée écrivent maintenant un avertissement. |
| S24-D10 | Fermer un écran pendant l'`Update` de la pile fait sauter l'écran suivant, et un commentaire l'ignore | mineur | corrigé | `CasaEngine/Framework/UI/ScreenStack.cs:259` ; 7713aa428, ADR-0453 (fix-screen-stack-removal-during-update) ; Un retrait pendant la mise à jour recule l'index : aucun écran n'est sauté. |
| S24-D11 | La documentation de l'ordre et des couches contredit le code | mineur | toujours présent | voir partie 3 |
| S24-D12 | `GameScreenManager.TransitionTo` dépile le sommet quel que soit l'écran de l'état | mineur | toujours présent | voir partie 3 |
| S24-D13 | `ScreenStack.Push` accepte un écran déjà empilé ou déjà disposé | mineur | toujours présent | voir partie 3 |
| S24-D14 | `TryResolveImage` n'a pas de cache et ses listes de détention grossissent à chaque appel | mineur | toujours présent | voir partie 3 |
| S24-D15 | Les champs de base de `UIScreenAsset` sont lus sans contrôle de type | mineur | toujours présent | voir partie 3 |
| S24-D16 | `UIFontRegistry` garde une police disposée tant qu'elle a des détenteurs | mineur | toujours présent | voir partie 3 |
| S24-D17 | Marqueurs `TODO` périmés dans `CasaDrawTransaction` | mineur | toujours présent | voir partie 3 |
| S24-D18 | `UIRoot.InputState` recalcule trois parcours `Any` à chaque accès | mineur | toujours présent | voir partie 3 |
| S24-D19 | `UIRoot.UIScale` n'a aucun lecteur | mineur | toujours présent | voir partie 3 |
| S24-D20 | `UIRoot.Dispose` cache les écrans sans les disposer | mineur | toujours présent | voir partie 3 |
| S24-D21 | Paramètre d'effet résolu par nom à chaque dessin texturé | mineur | toujours présent | voir partie 3 |
| S24-D22 | Le message d'erreur du chargeur nomme une clé qui n'existe pas | mineur | toujours présent | voir partie 3 |
| S24-D23 | Ni le backend ni le compositeur ne restaurent l'état du device entre l'UI et les overlays post-UI | question | toujours présent | voir partie 3 |
| S24-D24 | L'éditeur d'écrans n'écrit jamais l'enveloppe, et un champ rejeté à la lecture disparaîtrait à l'écriture | question | toujours présent | voir partie 3 |
| S24-D25 | Le commentaire de `ScreenStack.Update` dit « lowest blocking screen » alors que le code prend le plus haut | mineur | toujours présent | voir partie 3 |
| S24-D26 | La documentation de `IsModal` et des démos dit qu'un écran modal bloque l'input des écrans en dessous ; le code n'arrête que leur `Update` | mineur | toujours présent | voir partie 3 |
| S24-D27 | Une propriété vidée ou rendue à `null` est écrite en attribut vide, l'aperçu tombe et l'écran n'est plus enregistrable | bloquant | corrigé | `CasaEngine.EditorServices/ScreenEditor/Xaml/UIScreenXamlSerializer.cs:109` ; e37bf4f7f, 31257d715 (fix-editor-data-loss) ; Une propriété sans valeur n'est plus écrite, et un aperçu qui échoue garde le document. |
| S24-D28 | Les données d'exemple de design-time écrasent dans l'aperçu le `Content` d'un `Button`, et le mode design-time n'est jamais quitté | mineur | toujours présent | voir partie 3 |
| S24-D29 | Un ajout sans sélection sur une racine feuille ne fait rien, mais laisse une entrée d'historique dont l'annulation efface la racine | bloquant | corrigé | `CasaEngine.Editor/GameEditor.cs:2669` ; e31541dd5 (fix-editor-data-loss) ; L'ajout impossible est refusé avant d'entrer dans l'historique. Contrôle manuel encore noté en attente au plan. |
| S24-D30 | L'ajout par la toolbox sur une feuille sélectionnée va en fin de parent, pas après le nœud sélectionné comme le dit la spec | question | toujours présent | voir partie 3 |
| S24-D31 | Une propriété vidée par l'Inspector ou `screen.set_property` est corrigée dans l'aperçu sans reconstruction : l'aperçu reste juste et l'enregistrement écrit l'attribut vide sur le disque | majeur | corrigé | `CasaEngine.EditorServices/ScreenEditor/Xaml/UIScreenXamlSerializer.cs:111` ; e37bf4f7f (fix-editor-data-loss) ; L'enregistrement omet la propriété vidée au lieu d'écrire Width="". |

### S25 : [retrodoc-review-ai-navigation.md](retrodoc-review-ai-navigation.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S25-D1 | Le constructeur de `Steeringbehaviors` s'affecte le paramètre à lui-même : `owner` reste null | bloquant | sans objet | 5cabd000f ; Ancienne famille de conduites supprimée. |
| S25-D2 | `Pursuit.IgnoreX`, `IgnoreY` et `IgnoreZ` s'appellent eux-mêmes | bloquant | sans objet | 5cabd000f ; Ancienne famille de conduites supprimée. |
| S25-D3 | `PathPlanner.GetNowPathOf…ToPosition` cherche de la source vers la source | bloquant | sans objet | cd59c1009 ; Dossier Pathfinding supprimé. |
| S25-D4 | `PathPlanner` confond l'indice dans une liste et l'indice de nœud | bloquant | sans objet | cd59c1009 ; Dossier Pathfinding supprimé. |
| S25-D5 | `PathSmoothPrecise` supprime l'arête qu'il vient d'allonger | bloquant | sans objet | cd59c1009 ; Dossier Pathfinding supprimé. |
| S25-D6 | Le budget de temps de `PathManager` est toujours nul : la boucle tourne jusqu'à la fin de toutes les recherches | bloquant | sans objet | cd59c1009 ; Dossier Pathfinding supprimé. |
| S25-D7 | `Graph` : orientation inversée et suppression de nœud qui casse les indices | bloquant | sans objet | cd59c1009 ; Dossier Graphs supprimé. |
| S25-D8 | `WidthFirstSearch` marque visité le nœud courant au lieu du voisin mis en file | bloquant | sans objet | cd59c1009 ; Dossier Pathfinding supprimé. |
| S25-D9 | L'heuristique « euclidienne » rend la distance au carré | bloquant | sans objet | cd59c1009 ; Dossier Graphs supprimé. |
| S25-D10 | `DepthFirstSearch` et `WidthFirstSearch` rendent un chemin sans la source, et null en cas d'échec | mineur | sans objet | cd59c1009 ; Dossier Pathfinding supprimé. |
| S25-D11 | Alignment, Cohesion et Separation parcourent les voisins par `foreach` sur une interface : un énumérateur alloué par évaluation | majeur | corrigé | `CasaEngine/Framework/AI/Navigation/AlignmentSteeringBehaviorRuntime.cs:28` ; f66aefe72 ; Les trois comportements parcourent leurs voisins avec une boucle for. |
| S25-D12 | L'index de voisinage recrée une liste par cellule occupée à chaque update du monde | majeur | corrigé | `CasaEngine/Framework/AI/Navigation/UniformGridSteeringSpatialIndex.cs:254` ; f66aefe72 ; Les listes de cellules sont vidées et réutilisées d'une mise à jour à l'autre. |
| S25-D13 | Deux structures de voisinage reconstruites à chaque update, dont une sans appelant de production | mineur | toujours présent | voir partie 3 |
| S25-D14 | Les comportements retrouvent leur cible par nom à chaque évaluation | mineur | toujours présent | voir partie 3 |
| S25-D15 | Les composants de navigation et de steering ne sauvegardent ni ne relisent leur état | majeur | corrigé | `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:633` ; b26a2a1c8, c1abd55e7, ADR-0491 ; Tous les réglages des sept composants sont écrits et relus ; grille, comportements et destination restent posés par code, comme l'écrit ADR-0491. Contrôle à l'écran encore ouvert. |
| S25-D16 | L'index des obstacles et des murs n'est pas mis à jour quand ils bougent ou changent de taille | mineur | toujours présent | voir partie 3 |
| S25-D17 | Deux navigations qui se chevauchent sur le même pilote rendent un mauvais mode de contrôle | mineur | toujours présent | voir partie 3 |
| S25-D18 | Deux conventions d'axes dans le même système : steering en X/Y (Z haut), navigation en X/Z (Y haut) | mineur | toujours présent | voir partie 3 |
| S25-D19 | Un agent de navigation dont le pilote s'arrête sans arriver reste « en chemin » : un `NavigateTo` sans délai attend sans fin | mineur | toujours présent | voir partie 3 |
| S25-D20 | Le chemin de grille commence au centre de la case de départ et finit au centre de la case d'arrivée | question | toujours présent | voir partie 3 |
| S25-D21 | L'heuristique de grille suppose un coût de case minimal de 1, alors qu'un coût plus petit est accepté | mineur | toujours présent | voir partie 3 |
| S25-D22 | `NavigationQuery.AgentSettings` n'est lu par personne, dont un second masque de couches | mineur | toujours présent | voir partie 3 |
| S25-D23 | L'accumulation priorisée dépend du nom des comportements et de rapports numériques non expliqués | mineur | toujours présent | voir partie 3 |
| S25-D24 | Le diagnostic de performance du steering n'est jamais activé | mineur | toujours présent | voir partie 3 |
| S25-D25 | Code mort et bouchons dans l'ancienne famille de steering | mineur | sans objet | 5cabd000f, cd59c1009 ; Toute l'ancienne famille est supprimée. |
| S25-D26 | Wander tire au hasard sans graine : le comportement n'est pas reproductible | mineur | toujours présent | voir partie 3 |
| S25-D27 | Qui pilote le transform d'un agent de steering n'est pas défini quand deux ponts coexistent | question | toujours présent | voir partie 3 |
| S25-D28 | Chaque recherche sur grille alloue trois tableaux de la taille de la grille | mineur | toujours présent | voir partie 3 |
| S25-D29 | `GraphBuilder` relie aussi les cases interdites, au coût `float.MaxValue` | mineur | sans objet | cd59c1009 ; GraphBuilder supprimé. |
| S25-D30 | La grille construite depuis une tile map est toujours à l'origine du monde | question | toujours présent | voir partie 3 |

### S26 : [retrodoc-review-ai-decision.md](retrodoc-review-ai-decision.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S26-D1 | Aucun code n'appelle `DispatchDueMessages` : les messages différés du bus du monde ne sont jamais livrés | majeur | corrigé | `CasaEngine/Framework/Scene/World/World.cs:1438` ; ccf3a9964, ADR-0501 ; Le monde livre les messages différés à chaque mise à jour, sur son temps mis à l'échelle. |
| S26-D2 | `MessageManagerHandler` : singleton global sur l'horloge machine, encore présent alors qu'ADR-0245 l'écarte | majeur | sans objet | 39c3a70c7 (remove-unused-ai-code 2.2) ; Classe MessageManagerHandler supprimée, avec son singleton et son horloge machine. |
| S26-D3 | `MessageManagerHandler.RegisterForMessage` lève `KeyNotFoundException` au premier appel | bloquant | sans objet | 39c3a70c7 (remove-unused-ai-code 2.2) ; Classe MessageManagerHandler supprimée. |
| S26-D4 | Un message du bus vers un destinataire absent est jeté sans trace | mineur | toujours présent | voir partie 3 |
| S26-D5 | L'adresse d'une entité n'est résolue qu'à son entrée dans le monde | question | toujours présent | voir partie 3 |
| S26-D6 | Allocations à chaque message dans le bus | mineur | toujours présent | voir partie 3 |
| S26-D7 | `Message` : constante `NoSenderId` et texte d'erreur hérités d'identifiants entiers | mineur | toujours présent | voir partie 3 |
| S26-D8 | `FiniteStateMachine` : état initial sans `Enter`, setters qui contournent `Exit`/`Enter`, trace formatée à chaque transition | mineur | toujours présent | voir partie 3 |
| S26-D9 | `BehaviourTree.Update` plante dès qu'un premier nœud est choisi | bloquant | sans objet | 808d48fc5 ; Arbre de comportement supprimé (choix de l'auteur du 2026-12-25 : tout supprimer). |
| S26-D10 | `BehaviourTree.AddNode` ne peut pas poser la racine, et la recherche par nom ne visite que la première branche | bloquant | sans objet | 808d48fc5 ; Arbre de comportement supprimé. |
| S26-D11 | `BehaviourTreeNode<T>` dérive d'`Entity` et masque `Entity.Name` | question | sans objet | 808d48fc5 ; Arbre de comportement supprimé, la question n'a plus d'objet. |
| S26-D12 | `Chromosome.Clone` vide le génotype de l'original et de la copie | bloquant | sans objet | 808d48fc5 ; Calcul évolutionnaire supprimé. |
| S26-D13 | `Population.Clone` boucle sans fin | bloquant | sans objet | 808d48fc5 ; Calcul évolutionnaire supprimé. |
| S26-D14 | Opérateurs évolutionnaires : bornes de tirage et index de départ faux | mineur | sans objet | 808d48fc5 ; Calcul évolutionnaire supprimé. |
| S26-D15 | `NeuralNetwork` : couches jamais créées | bloquant | sans objet | 808d48fc5 ; Réseaux de neurones supprimés. |
| S26-D16 | `NeuralNetworkTraining.Training` ne pose jamais les sorties voulues et divise l'erreur par 14 | bloquant | sans objet | 808d48fc5 ; Réseaux de neurones supprimés. |
| S26-D17 | Réseaux de neurones et Hopfield : `new Random()` sans graine | question | sans objet | 808d48fc5 ; Réseaux de neurones et Hopfield supprimés, la question n'a plus d'objet. |
| S26-D18 | `QLearning.Learn` : formule de mise à jour fausse, l'état ne change jamais | bloquant | sans objet | 808d48fc5 ; Apprentissage par renforcement supprimé. |
| S26-D19 | `Bayesian` : énumération des motifs inachevée | mineur | sans objet | 808d48fc5 ; Classe Bayesian supprimée. |
| S26-D20 | Logique floue : validations jamais vraies, haie `FzVery` impossible à construire | mineur | sans objet | 808d48fc5 ; Logique floue supprimée. |
| S26-D21 | `WorldMessageBus.Reset` et `DispatchDueMessages` acceptent un temps négatif, et chaque envoi suivant lève `AiException` | mineur | toujours présent | voir partie 3 |

### S28 : [retrodoc-review-editor-shell.md](retrodoc-review-editor-shell.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S28-D1 | Une erreur d'écriture pendant `Save` ou `Save Layout` fait planter l'éditeur | bloquant | corrigé | `CasaEngine.Editor/GameEditor.cs:3487` ; 6e0a2c4b7, ea7954f66 (fix-editor-data-loss) ; Les erreurs du monde et de la disposition sont rattrapées et montrées ; « Project saved » seulement si tout est écrit. Contrôle manuel encore noté en attente au plan. |
| S28-D2 | Au-delà de 100 entrées, annuler jusqu'au bout marque comme non modifié un document qui l'est encore | bloquant | corrigé | `CasaEngine.EditorServices/History/EditorHistoryStack.cs:42` ; 66ed5521a (fix-editor-data-loss) ; La révision de la dernière entrée retirée est gardée : annuler jusqu'au bout laisse le document modifié. |
| S28-D3 | Fermer un document Animation2D garde son historique : rouvert, ses annulations visent l'ancien panneau disposé | bloquant | corrigé | `CasaEngine.Editor/GameEditor.cs:4344` ; 8c811c38d (fix-audit-leftovers) ; L'historique du document Animation2D fermé est retiré comme pour les autres types. |
| S28-D4 | `SyncActiveEditorDocumentFromDockState` ignore les documents Sprite et rend le monde actif | bloquant | corrigé | `CasaEngine.Editor/GameEditor.cs:5453` ; 2c0575bc2 (fix-editor-data-loss) ; La synchronisation a maintenant une branche sprite. Contrôle manuel encore noté en attente au plan. |
| S28-D5 | Le code de sortie de l'automation ne voit que les 256 dernières lignes de diagnostic | bloquant | corrigé | `CasaEngine.Editor/GameEditor.cs:10128` ; f0a697532, d545e1ab6, ADR-0480 ; Le code de sortie vient d'un drapeau d'échec, plus du tampon de 256 lignes. |
| S28-D6 | Le shell ne cherche ses panneaux que dans l'arbre docké : flottants et masqués lui échappent | mineur | corrigé en partie | voir partie 3 |
| S28-D7 | Une disposition rechargée affiche « Panel unavailable » pour sept types de documents, même ouverts | mineur | toujours présent | voir partie 3 |
| S28-D8 | Reset Layout ne remet que l'arbre docké, et retire les onglets des documents sans les fermer | mineur | toujours présent | voir partie 3 |
| S28-D9 | Fermer le lanceur au démarrage laisse un éditeur sans menu et sans moyen d'ouvrir un projet | mineur | toujours présent | voir partie 3 |
| S28-D10 | Le lanceur garde les projets récents dans le dossier courant et avale ses erreurs | majeur | corrigé en partie | voir partie 3 |
| S28-D11 | Sans projet, la disposition et l'état de vue s'écrivent dans le dossier courant | mineur | toujours présent | voir partie 3 |
| S28-D12 | Menus : entrées sans effet ou sans cible | mineur | toujours présent | voir partie 3 |
| S28-D13 | Historique : Undo annoncé réussi sans effet, refus muet pendant le Play, `Clear` qui défait une transaction ouverte | mineur | corrigé en partie | voir partie 3 |
| S28-D14 | Raccourcis globaux lus au clavier brut, même fenêtre inactive et sans regarder si MGUI les a traités | question | toujours présent | voir partie 3 |
| S28-D15 | Une option de ligne de commande inconnue ou mal formée est ignorée sans message | majeur | corrigé | `CasaEngine.Editor/EditorAutomationOptions.cs:558` ; 3fef6c982 (fix-editor-and-ui-audit-majors) ; Option inconnue, valeur absente ou illisible : erreur enregistrée. |
| S28-D16 | `Program.Main` écrit `editor-automation-error.txt` pour tout plantage, et cette écriture peut masquer l'exception | mineur | toujours présent | voir partie 3 |
| S28-D17 | Restauration des fichiers modifiés par l'automation : les cas où elle n'a pas lieu | mineur | toujours présent | voir partie 3 |
| S28-D18 | Un fichier de préférences illisible ou d'une version future est écrasé à la première modification | mineur | toujours présent | voir partie 3 |
| S28-D19 | La règle de la timeline formate une chaîne par graduation majeure à chaque dessin | majeur | corrigé | `CasaEngine.Editor/Controls/Timeline/TimelineTimeLabelCache.cs:28` ; 04000e145 (fix-editor-and-ui-audit-majors) ; Les libellés de la règle sont mis en cache. |
| S28-D20 | Exceptions avalées sans trace dans le shell | majeur | corrigé | `CasaEngine.Editor/Controls/EditorClipboard.cs:45` ; be48e7c9a (fix-editor-and-ui-audit-majors) ; La copie et le collage refusés écrivent un avertissement. |
| S28-D21 | Panneau Logs : filtre exact, défilement forcé, re-projection entière | mineur | toujours présent | voir partie 3 |
| S28-D22 | `EditorPanelRegistry` accepte deux descripteurs de même identifiant sans le signaler | mineur | toujours présent | voir partie 3 |
| S28-D23 | Edit > Cut et Ctrl+X hors écran écrasent le presse-papiers de nœuds | mineur | toujours présent | voir partie 3 |
| S28-D24 | La zone des pistes de la timeline alloue un contexte de rendu et résout la police à chaque dessin | majeur | corrigé | `CasaEngine.Editor/Controls/Timeline/Rendering/TimelineRenderContext.cs:29` ; 04000e145 (fix-editor-and-ui-audit-majors) ; Le contexte est réutilisé ; la police est encore demandée à chaque dessin, mais MGUI la rend depuis son cache (lu dans l'autre clone). |
| S28-D25 | Le survol de la timeline alloue un résultat de hit-test à chaque mouvement du pointeur | majeur | corrigé | `CasaEngine.Editor/Controls/Timeline/TimelineHitTestResult.cs:17` ; 04000e145 (fix-editor-and-ui-audit-majors) ; Le résultat est une structure : plus d'allocation au survol. |
| S28-D26 | `CasaEngine.Editor` ouvre ses internes à un assembly `CasaEngine.SimpleEditor` qui n'existe plus | mineur | toujours présent | voir partie 3 |

### S29 : [retrodoc-review-world-editing.md](retrodoc-review-world-editing.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S29-D1 | Une entité du monde qui référence un asset `.entity` ne sauvegarde que sa pose : renommage, composants et propriétés sont perdus | bloquant | corrigé | `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:93` ; 65fd62c5d ; ADR-0363 ; Le nouveau nom est écrit ; toute autre modification fait refuser l’enregistrement avec un message, au lieu d’être perdue sans rien dire. |
| S29-D2 | Supprimer puis annuler, ou reparenter, une entité qui référence un asset la change en entité inline et la met en fin de liste | bloquant | corrigé en partie | voir partie 3 |
| S29-D3 | Un `.entity` déposé dans le viewport devient une copie inline : la référence créée est jetée | question | toujours présent | voir partie 3 |
| S29-D4 | La touche Suppr tenue supprime une entité à chaque frame et remonte jusqu'à la racine | bloquant | corrigé | `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs:531` ; a242682d7 ; Une seule suppression par appui, avec le focus de la vue. Il reste une vérification à la main dans le plan (tâche 🧪). |
| S29-D5 | « Add Entity » avec une entité sélectionnée crée un enfant qui n'est pas sauvegardé | bloquant | corrigé | `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:224` ; fce59d64c ; Une entité créée sous une autre est maintenant écrite dans le fichier avec son parent. |
| S29-D6 | Le gizmo laisse `RasterizerState`, `BlendState` et `DepthStencilState` modifiés après son dessin | majeur | corrigé | `GizmoTool/Gizmo.cs:1267` ; 2c0093922 ; Les trois états graphiques sont rendus après le dessin. L’exception sur une vue ou projection identité existe toujours, comme garde. |
| S29-D7 | Allocations à chaque frame pendant un glisser du gizmo : `TransformationEventArgs` et boxing | majeur | décidé par l’auteur | `GizmoTool/TransformationEventArgs.cs:7` ; openspec/changes/fix-editor-and-ui-audit-majors/tasks.md:57 ; Laissé de côté par l’auteur le 2026-12-25 : gain non mesuré et événements publics à changer. Le code n’a pas changé. |
| S29-D8 | Dans les vues 2D, un glisser du gizmo n'est pas capturé : en sortant de la vue, la manipulation est perdue sans entrée d'historique | majeur | corrigé | `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs:911` ; 599616503 ; Le glisser continue si la souris sort de la vue 2D bouton tenu ; s’il est abandonné, les positions de départ sont remises (744da1873). |
| S29-D9 | Ctrl+D, Ctrl+X et Ctrl+V dans le monde agissent sur le dernier écran d'UI actif ; aucun couper, copier, coller ou dupliquer d'entité par raccourci | bloquant | faux dès le départ | `CasaEngine.Editor/GameEditor.cs:2766` ; La garde qui refuse la commande hors d’un écran d’UI existait déjà au commit de la revue (297800529) : aucun écran caché n’est modifié. Reste un manque, pas un défaut : pas de copier, couper, coller ni dupliquer d’entité par raccourci (question 1). |
| S29-D10 | Renommer depuis l'Inspector crée une entrée d'historique et reconstruit la Hierarchy à chaque caractère | mineur | toujours présent | voir partie 3 |
| S29-D11 | Alt+clic (retrait de la sélection) ajoute l'entité la plus proche non sélectionnée | mineur | toujours présent | voir partie 3 |
| S29-D12 | La rotation au gizmo dépend de la cadence d'images | mineur | toujours présent | voir partie 3 |
| S29-D13 | Espace local ignoré en rotation et en échelle ; l'échelle « monde » est écrite dans l'échelle locale ; une échelle nulle ne remonte plus | mineur | toujours présent | voir partie 3 |
| S29-D14 | La sélection multiple du viewport n'est pas celle de la Hierarchy ni de l'Inspector | mineur | toujours présent | voir partie 3 |
| S29-D15 | Retirer un composant et reparenter une entité ne sont possibles que par le pilotage à distance | mineur | toujours présent | voir partie 3 |
| S29-D16 | Code mort et dépendances sans usage dans le gizmo | mineur | toujours présent | voir partie 3 |
| S29-D17 | Noms d'entités et de composants passés au balisage MGUI sans échappement | mineur | corrigé | `CasaEngine.Editor/Controls/EntitiesPanel.cs:569` ; 8ee921826 ; Les noms d’entité, de monde et de composant sont affichés tels quels, crochets compris. |
| S29-D18 | `SaveCurrentProject` : exception non attrapée, et état « modifié » effacé sans regarder l'écriture du monde | question | corrigé | `CasaEngine.Editor/GameEditor.cs:3479` ; 65fd62c5d ; Une erreur d’écriture affiche un message et le monde reste marqué modifié. Quelques types d’exception ne sont pas attrapés (voir S07-D3). |
| S29-D19 | Plans proche et lointain de la caméra sans contrôle croisé dans l'Inspector | question | toujours présent | voir partie 3 |
| S29-D20 | Licence Ms-PL du gizmo : en-tête présent, texte et mention absents | question | toujours présent | voir partie 3 |
| S29-D21 | En vue 2D, le mode rotation n'offre aucune rotation autour de Z ; les poignées restantes font sortir l'objet du plan XY | mineur | toujours présent | voir partie 3 |
| S29-D22 | Les opérations d'`EditorWorldOperations` ne disent pas à l'appelant que l'historique a refusé la commande pendant un Play | mineur | toujours présent | voir partie 3 |
| S29-D23 | Une entité désactivée reçoit la boîte des entités cachées et reste cliquable, alors qu'elle n'est jamais dessinée | mineur | toujours présent | voir partie 3 |
| S29-D24 | La passe « selection outline » d'`OverlayViewPipeline` n'est jamais branchée | mineur | toujours présent | voir partie 3 |
| S29-D25 | Un dépôt de plusieurs assets en vue 2D espace les entités de 2,5 unités le long de l'axe droit de la caméra 3D | mineur | toujours présent | voir partie 3 |
| S29-D26 | La ligne `Rotation` de l'Inspector affiche des angles que son écriture ne relit pas : taper une valeur écrit une autre rotation | bloquant | corrigé | `CasaEngine/Core/Math/Extensions/QuaternionExtension.cs:27` ; 1715cd683 ; Les angles affichés sont maintenant ceux que l’éditeur réécrit ; un objet non tourné affiche zéro. |
| S29-D27 | Le commentaire XML d'`OverlayViewPipeline` décrit un symbole de compilation et une frontière d'assembly qui n'existent pas | mineur | toujours présent | voir partie 3 |

### S30 : [retrodoc-review-play-in-editor-guide.md](retrodoc-review-play-in-editor-guide.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S30-D1 | Un monde vers lequel un script bascule pendant le Play n'est vidé ni au Stop ni à la fermeture de l'éditeur | majeur | corrigé | `CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs:298` ; 51cc9b0a5 (add-game-lifecycle-and-full-play) ; Au Stop, la fin de la partie vide le monde courant ; à la fermeture, c'est aussi le monde courant qui est vidé, même chargé par un script. |
| S30-D2 | Après un changement de monde par un script pendant le Play, la vue garde la caméra du monde vidé | majeur | corrigé | `CasaEngine.Editor/PlayMode/EditorGameHost.cs:83` ; e87c462d4 (add-game-lifecycle-and-full-play) ; Chaque monde de la partie relie la vue à sa propre caméra, plus seulement le premier. |
| S30-D3 | Une exception levée après l'installation du monde de jeu laisse l'éditeur à moitié en Play, en état `Editing` | mineur | corrigé | `CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs:122` ; 51cc9b0a5 (add-game-lifecycle-and-full-play) ; Un démarrage qui lève est rattrapé et la session est arrêtée : le monde d'édition est réveillé et remis. |
| S30-D4 | F5 pendant le Play avec des scripts modifiés écrit une fausse erreur « Play mode canceled » | mineur | corrigé | `CasaEngine.Editor/GameEditor.cs:1635` ; e87c462d4 (add-game-lifecycle-and-full-play) ; F5 pendant une partie sort tout de suite, sans vérifier les scripts ni écrire d'erreur. |
| S30-D5 | La sélection n'est pas vidée au Stop : une entité du monde de jeu détruit peut rester sélectionnée | mineur | corrigé | `CasaEngine.Editor/Controls/WorldViewportPanel.cs:3061` ; add-game-lifecycle-and-full-play ; La sélection est vidée quand la vue change de monde, donc au Stop ; vu dans l'éditeur par un agent selon docs/editor/play-in-editor.md. |
| S30-D6 | La pause ne fige pas tout ce que le document dit figé | question | corrigé | `CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs:337` ; dfdf9be44, ADR-0486 ; La pause arrête l'horloge de la simulation : interface du jeu, fondus et sons compris ; pas à pas ajouté. |
| S30-D7 | Pendant le Play, les documents Sound, Sprite, StaticModel et Texture sont modifiés sans entrée d'historique, contre le contrat d'`IsSuspended` | question | toujours présent | voir partie 3 |
| S30-D8 | La capture du monde pour le Play modifie le monde d'édition, contrairement à ce qu'elle annonce | mineur | toujours présent | voir partie 3 |
| S30-D9 | Trois contrôles du `--play-smoke` ne peuvent jamais échouer | mineur | toujours présent | voir partie 3 |
| S30-D10 | Un changement de projet demandé depuis un lanceur déjà ouvert n'est pas gardé contre le Play | question | corrigé | `CasaEngine.Editor/GameEditor.cs:3389` ; f133c4fbd (add-game-lifecycle-and-full-play) ; Choisir un projet pendant le Play arrête d'abord la partie. |
| S30-D11 | Le retour au monde d'édition ne remet ni sa résolution virtuelle ni la taille de fenêtre | question | toujours présent | voir partie 3 |
| S30-D12 | Le commentaire d'`EditorWorldSleepService` dit le sommeil du monde interne au moteur, alors qu'il est public | mineur | toujours présent | voir partie 3 |

### S31 : [retrodoc-review-content-browser.md](retrodoc-review-content-browser.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S31-D1 | Annuler une copie, une duplication ou un import une deuxième fois laisse les fichiers sur le disque | bloquant | corrigé | `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:722` ; c6b72594e ; Après la première annulation, chaque annulation suivante remet bien les fichiers à la corbeille ; un premier échec remet la liste à null. |
| S31-D2 | Restaurer depuis la corbeille supprime ce qui occupe entre-temps le chemin d'origine | bloquant | corrigé | `CasaEngine.Editor/ContentBrowser/Services/ContentBrowserTrashService.cs:102` ; dcd59681d ; Une restauration n'efface plus rien : l'élément revient sous un nom libre, avec un avertissement. |
| S31-D3 | Renommer, déplacer ou supprimer un fichier ouvert dans un document n'en informe personne | majeur | corrigé en partie | voir partie 3 |
| S31-D4 | Les textures de vignette sont libérées alors que la vue et les infobulles les gardent | majeur | corrigé | `CasaEngine.Editor/ContentBrowser/Services/ThumbnailCache.cs:433` ; 0de6f38b7, 9827d8e81 ; Cartes, éléments et infobulles lâchent la vignette avant sa libération. Le plan garde un contrôle visuel de l'auteur (plus de 500 images). |
| S31-D5 | Un déplacement ou une copie de plusieurs éléments qui échoue au milieu laisse un état partiel, hors historique | majeur | corrigé | `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:1573` ; 93cf7a1f2, 2e14052dd ; Déplacement et copie sont tout ou rien, catalogue compris ; le message nomme l'élément fautif. |
| S31-D6 | Chaque opération du Content Browser relance un scan complet et invalide toutes les vignettes | mineur | toujours présent | voir partie 3 |
| S31-D7 | La recherche descend dans les dossiers exclus et montre les fichiers de la corbeille | mineur | toujours présent | voir partie 3 |
| S31-D8 | La corbeille de l'éditeur, dans le dossier du projet, n'est jamais vidée | question | toujours présent | voir partie 3 |
| S31-D9 | Exceptions avalées sans trace dans les vignettes et les commandes du panneau | majeur | corrigé | `CasaEngine.Editor/ContentBrowser/Services/ThumbnailCache.cs:272` ; c4eb0c359 ; Images, sprites, particules et dossiers illisibles donnent un avertissement avec le chemin ; Show in Explorer et le renommage sans ancre écrivent au journal. |
| S31-D10 | Entrée ouvre un fichier sans lever `Events.FileOpened` | mineur | toujours présent | voir partie 3 |
| S31-D11 | Renommer en changeant seulement la casse est refusé sans message | mineur | toujours présent | voir partie 3 |
| S31-D12 | Allocations à chaque carte réalisée pendant le défilement et à chaque survol | mineur | toujours présent | voir partie 3 |
| S31-D13 | Ctrl lu par `Keyboard.GetState`, et une seule sélection en vue Détails | mineur | toujours présent | voir partie 3 |
| S31-D14 | Le panneau ne libère ni son cache, ni ses rendus de vignettes, ni ses abonnements statiques | mineur | toujours présent | voir partie 3 |
| S31-D15 | Le menu de l'arbre agit sur la sélection, pas sur le nœud cliqué, et pas toujours sur la même cible | question | toujours présent | voir partie 3 |
| S31-D16 | Rouvrir un aperçu déjà ouvert garde l'ancien contenu | mineur | toujours présent | voir partie 3 |
| S31-D17 | Une entrée de catalogue écrite avec `/` échappe au suivi des opérations | question | toujours présent | voir partie 3 |
| S31-D18 | Les références par chemin, et l'identifiant interne d'un fichier dupliqué, ne suivent pas l'opération | question | toujours présent | voir partie 3 |
| S31-D19 | L'aperçu binaire et le maillage de collision s'écartent du texte d'ADR-0307 | question | toujours présent | voir partie 3 |
| S31-D20 | « Back », « Forward », « Parent folder », « Refresh » ne s'affichent jamais | mineur | toujours présent | voir partie 3 |
| S31-D21 | La touche Suppr de l'arbre propose de supprimer le dossier racine du projet | majeur | corrigé | `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:1167` ; b8be3b47d ; Suppr sur la racine ne pose plus de question et ne touche à rien. |
| S31-D22 | La marque ` *` de l'onglet Content Browser ne s'efface par aucune sauvegarde | question | toujours présent | voir partie 3 |
| S31-D23 | L'infobulle affiche « Dimensions: loading... » sans fin pour `.tga`, `.dds` et une image illisible | mineur | toujours présent | voir partie 3 |
| S31-D24 | En vue Détails, le clic droit ne sélectionne pas la ligne et aucun clic ne vide la sélection | majeur | corrigé | `CasaEngine.Editor/ContentBrowser/Views/DetailView.cs:138` ; 7fef1a3af ; Le clic droit choisit la ligne pointée ; hors d'une ligne, le menu du dossier s'ouvre. Un clic gauche dans le vide ne vide toujours pas la sélection. Contrôle manuel prévu au plan. |

### S32 : [retrodoc-review-remote-control-and-automation.md](retrodoc-review-remote-control-and-automation.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S32-D1 | Le code de sortie de l'automation ignore la plupart des échecs d'étape | bloquant | corrigé | `CasaEngine.Editor/GameEditor.cs:10136` ; f0a697532, d545e1ab6, ADR-0480 ; Chaque étape demandée et non faite passe par ce drapeau et donne le code 1. |
| S32-D2 | `--document-undo-smoke` sur un son écrit le fichier `.sound` du projet sans le restaurer | bloquant | corrigé | `CasaEngine.Editor/GameEditor.DocumentUndoSmoke.cs:216` ; 1a760c648 (fix-audit-leftovers) ; Le fichier est copié avant l'essai puis restauré à la fin. |
| S32-D3 | `world.create` ne sauvegarde pas le catalogue et ne réserve pas son fichier | mineur | corrigé en partie | voir partie 3 |
| S32-D4 | Retour arrière incohérent quand une création d'asset échoue | mineur | corrigé en partie | voir partie 3 |
| S32-D5 | Les drapeaux `readOnly` et `destructive` ne suivent pas la définition du protocole | mineur | toujours présent | voir partie 3 |
| S32-D6 | `logs.read` avec `source: diagnostics` n'a pas de curseur | mineur | toujours présent | voir partie 3 |
| S32-D7 | Un client qui abandonne ne retire pas sa commande, et le CLI appelle « pas d'éditeur » un délai dépassé | mineur | toujours présent | voir partie 3 |
| S32-D8 | Une écriture de réponse vers un client qui ne lit pas n'a pas de délai | question | toujours présent | voir partie 3 |
| S32-D9 | Capture de la fenêtre : seule la cible de rendu est restaurée, et l'automation la prend pendant `Update` | question | toujours présent | voir partie 3 |
| S32-D10 | Sans `--pid`, le serveur MCP peut changer d'éditeur d'un appel à l'autre | mineur | toujours présent | voir partie 3 |
| S32-D11 | Les schémas d'arguments ne sont pas appliqués : un argument inconnu est ignoré | mineur | corrigé en partie | voir partie 3 |
| S32-D12 | `--keep-open` : pas de code de sortie, et la particule créée reste alors que les fichiers édités sont restaurés | mineur | toujours présent | voir partie 3 |
| S32-D13 | Le fichier de diagnostics est écrit avant la restauration et la suppression | mineur | toujours présent | voir partie 3 |
| S32-D14 | Réponses d'échec mal qualifiées | mineur | toujours présent | voir partie 3 |

### S33 : [retrodoc-review-demos-and-samples.md](retrodoc-review-demos-and-samples.md)

| N° | Défaut relevé | Gravité | État | Preuve |
|---|---|---|---|---|
| S33-D1 | Le lanceur lit `args[0]` sans vérification | mineur | corrigé en partie | voir partie 3 |
| S33-D2 | L'hôte des démos dépend du dossier courant, alors que ses écrans dépendent du dossier de l'exécutable | mineur | toujours présent | voir partie 3 |
| S33-D3 | `SandBoxGame.Draw` alloue un `SamplerState` à chaque image et laisse l'état du GPU modifié | majeur | corrigé | `Projects/SandBoxGame/SandBoxGame.cs:33` ; 851a3914c ; La méthode Draw en cause a été retirée du jeu. |
| S33-D4 | `SandBoxGame` ne dessine rien de ce qu'il prépare : deux tiers du fichier sont du code mort | mineur | corrigé en partie | voir partie 3 |
| S33-D5 | `PlayerComponent` change d'animation à chaque image tant que la touche est tenue | mineur | toujours présent | voir partie 3 |
| S33-D6 | `TileMapDemo.LoadSprites` charge une copie de chaque sprite du catalogue et la jette | mineur | toujours présent | voir partie 3 |
| S33-D7 | Des `DocumentationPath` mènent à une page d'un autre sujet | mineur | toujours présent | voir partie 3 |
| S33-D8 | Cinq démos n'ont pas de page de documentation | mineur | toujours présent | voir partie 3 |
| S33-D9 | La fiche de `SkinnedTintBlendDemo` décrit trois états sur six | mineur | toujours présent | voir partie 3 |
| S33-D10 | Le commentaire de `DemoFrameStats` décale d'une image la fenêtre mesurée | mineur | toujours présent | voir partie 3 |
| S33-D11 | Contenu PSX orphelin depuis le retrait des démos PSX | mineur | toujours présent | voir partie 3 |
| S33-D12 | Un asset de carte absent donne une `NullReferenceException` sans contexte | mineur | toujours présent | voir partie 3 |

## 10. Limites

- Tout vient de la lecture du code. Un point « corrigé » n'a pas été rejoué, un point « toujours présent » n'a pas été reproduit.
- Les corrections mineures n'ont été relues une seconde fois que par échantillon.
- Le point S12-D21 a été lu dans le clone principal de MGUI, au même commit `4e33c324` que la référence du sous-module.
- Le sous-module MGUI n'est pas initialisé dans ce worktree : git refuse le clone depuis un chemin local. `Tools/check_docs.py --strict` y signale donc sept liens cassés, tous de `docs/tasks/inspector-undo-tasks.md` vers MGUI. Il ne signale rien sur ce document.
- Les branches non fusionnées ont été comparées par recherche des lignes en cause. Un correctif fait autrement peut avoir échappé à cette recherche.
- L'audit d'origine n'a pas tout couvert : sur 1 749 fichiers de code, 1 259 ont été lus en entier, 204 en partie et 286 ne l'ont pas été. Les fichiers non lus sont surtout côté éditeur. Ce document ne dit rien d'eux.
