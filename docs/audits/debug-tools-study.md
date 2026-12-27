# Outils de débogage des moteurs modernes : étude et choix pour CasaEngine

- Date : 2026-12-25
- Commit lu : `56f758009`
- Objet : aider l'auteur à choisir les outils de débogage, de diagnostic et de profilage à ajouter au moteur. Aucun code. Les avis et le découpage étaient des propositions : l'auteur les a approuvés le 2026-12-25, avec les changements de la section « Décisions du 2026-12-25 ».
- Méthode : lecture du code de CasaEngine et des documentations officielles d'Unreal Engine 5 (jusqu'à 5.9), Unity 6 (6000.3), Godot 4 (branche 4.8), RenderDoc et MonoGame 3.8.5.1. La classe `GraphicsDevice` de la version MonoGame utilisée a été décompilée pour vérifier ses compteurs. Ni build, ni test, ni lancement ; aucun coût mesuré.
- Lecture : « non trouvé » veut dire absent des pages ou du code lus, pas preuve d'absence. Ce qui est déduit est marqué *(supposition)*.

## 1. En bref

- CasaEngine a déjà des morceaux utiles : statistiques par vue, overlay, dessins de collision, pause du Play, pilotage à distance de l'éditeur. Ils n'ont ni point d'accès commun ni commande à distance, et presque aucun n'est accessible dans un jeu lancé seul.
- 44 outils candidats : 9 à faire d'abord, 26 ensuite, 4 plus tard, 5 à écarter.
- Huit lots, plus un lot « 5 bis » ajouté par l'auteur. Le premier pose le registre commun et le prouve avec la pause, l'avance d'une image, la caméra libre et le debug physique.
- Deux points demandent un essai avant de s'engager : la mesure du temps GPU et les noms de passes pour RenderDoc. Tous deux exigent des appels OpenGL que MonoGame n'offre pas.

Décisions de l'auteur déjà prises, qui cadrent l'étude :

- les outils marchent dans l'éditeur et dans le jeu lancé seul, et sont désactivés dans la version publiée ;
- la 3D d'abord, la 2D ensuite ;
- un registre unique : chaque outil est défini une fois, accessible en jeu, dans l'éditeur et à distance ;
- ils servent à un humain et à un agent IA ;
- pas de copie de RenderDoc ;
- un changement OpenSpec par lot, après le choix.

### Décisions du 2026-12-25

L'auteur approuve les huit lots et les conseils Q1 à Q10 (section 4). Il précise :

- la pause fige le monde, les scripts, la physique, l'interface du jeu et le son ; seuls les outils restent actifs, et le bouton Pause du Play suit cette règle ;
- la caméra libre remplace la caméra au rendu seulement ;
- un menu avec recherche d'abord, la console plus tard ;
- quatre commandes `debug.list`, `debug.get`, `debug.set` et `debug.run`, par CLI et MCP ;
- accès local, éteint par défaut, sans port réseau ; outils retirés du jeu publié ;
- jamais d'`[Obsolete]` : ce qui est remplacé se supprime.

Deux priorités changent :

- **T43** (comparer deux images) passe de « plus tard » au lot 2 ;
- **T29** (liste des dessins : objet, matériau, passe) passe de « plus tard » à son propre lot, « 5 bis », juste après le lot 5. Les autres lots gardent leur numéro.

## 2. Outils candidats

- U, Y, G : Unreal, Unity, Godot. ● documenté, ◐ partiel, – non trouvé. Les liens sont en annexe A.
- Humain, IA : utilité forte, moyenne ou faible.
- Taille : S = une tâche ou deux, M = plusieurs tâches, L = un chantier à lui seul.

### 2.1 Base commune

| N° | Outil et ce qu'il permet | U | Y | G | CasaEngine aujourd'hui | Humain | IA | Taille | Obstacle réel | Avis |
|---|---|---|---|---|---|---|---|---|---|---|
| T01 | **Registre et menu en jeu** : trouver et régler tous les outils au même endroit | ● | ● | ◐ | Rien de commun : des booléens épars | forte | forte | M | L'éditeur et le jeu en Play partagent un processus : registre par jeu, jamais statique | **d'abord** |
| T02 | **Outils à distance par l'éditeur** : lire et régler le registre par CLI et MCP | ● | ● | – | 62 commandes d'éditeur, aucune pour ces outils | faible | forte | S | Les commandes actuelles refusent de modifier pendant le Play ; celles-ci doivent y marcher | **d'abord** |
| T03 | **Vraie pause** : figer le jeu et garder les outils actifs | ● | ● | ● | Play seulement, par `TimeScale = 0` ; les scripts tournent encore | forte | forte | M | Physique et monde avancent à deux endroits différents | **d'abord** |
| T04 | **Avance d'une image** : voir une image de jeu après l'autre | – | ● | ● | Seulement dans l'aperçu de cutscene | forte | forte | M | L'accumulateur physique peut donner zéro pas ou plusieurs | **d'abord** |
| T05 | **Ralenti et accéléré** | ● | ● | ● | `GameManager.TimeScale`, sans commande | forte | moyenne | S | Le jeu écrit aussi `TimeScale` : multiplier, ne pas remplacer | **d'abord** |
| T06 | **Caméra libre** : se déplacer sans toucher au joueur | ● | ◐ | ● | Contrôleurs existants, pas d'outil | forte | forte | M | Au changement de monde, le Play remet la caméra du jeu dans la vue ; les dialogues lisent `view.Camera` | **d'abord** |
| T07 | **Outils à distance dans un jeu lancé seul** | ● | ● | ● | Rien : le serveur est dans l'éditeur | moyenne | forte | M | Sortir le serveur de l'éditeur ; le launcher passe tous ses arguments au jeu | ensuite |
| T08 | **Console texte en jeu** : taper une commande | ● | – | – | Aucune trouvée | moyenne | faible | M | Saisie de texte et complétion ; double emploi avec le menu et la CLI | plus tard |

### 2.2 Mesures

| N° | Outil et ce qu'il permet | U | Y | G | CasaEngine aujourd'hui | Humain | IA | Taille | Obstacle réel | Avis |
|---|---|---|---|---|---|---|---|---|---|---|
| T09 | **Statistiques complètes à l'écran et à distance** : images par seconde, temps CPU, vrais totaux de dessin | ● | ● | ● | `DebugOverlay` et `RenderStats`, qui oublient 2D, UI et post-traitement | forte | forte | S | Lire `GraphicsDevice.Metrics` avant `Present` ; l'overlay alloue à chaque image | **d'abord** |
| T10 | **Courbe des temps et détection des à-coups** | ● | ● | ● | Moyenne et maximum sur 10 s | forte | moyenne | S | Ne rien allouer pendant la mesure | ensuite |
| T11 | **Profileur CPU par étapes imbriquées** : où passe le temps | ● | ● | ● | Sonde à phases plates, éditeur seulement | forte | forte | M | Étapes à poser dans tout le moteur, coût nul quand il est retiré | ensuite |
| T12 | **Temps GPU par passe** | ● | ● | ● | Rien | forte | forte | M | Absent de MonoGame ; appels OpenGL directs à essayer | ensuite, après essai |
| T13 | **Mémoire** : allocations par image, passages du ramasse-miettes, cibles de rendu | ● | ● | ● | Nombre de cibles du pool | moyenne | moyenne | S | Le moteur alloue déjà à chaque image : ce bruit apparaîtra d'abord | ensuite |
| T14 | **Export des mesures et comparaison de deux réglages** : CSV ou JSON, avant et après | ● | ◐ | – | Une ligne texte dans les démos | moyenne | forte | S | Dépend de T09 à T12 ; comparer des images semblables | ensuite |
| T15 | **Instantané mémoire détaillé** : qui garde quoi, et les fuites | ● | ● | ● | Rien | faible | faible | L | Les outils .NET le font déjà hors du moteur *(supposition)* | écarter |

### 2.3 Vues et interrupteurs 3D

| N° | Outil et ce qu'il permet | U | Y | G | CasaEngine aujourd'hui | Humain | IA | Taille | Obstacle réel | Avis |
|---|---|---|---|---|---|---|---|---|---|---|
| T16 | **Fil de fer** : voir les triangles | ● | ● | ● | États surchargeables, aucun mode | forte | moyenne | S | Trois chemins : statiques, instances, skinnés | ensuite |
| T17 | **Sans éclairage, éclairage seul, sans texture** | ● | ● | ● | Aucun mode | forte | moyenne | M | Variantes de `LitForward`, `LitPbr` et `skinEffect` | ensuite |
| T18 | **Normales** | ● | ● | ● | `RiggedModelNormalDraw` : trompeur, sans appelant | forte | moyenne | M | Shader à écrire, statique et skinné | ensuite |
| T19 | **Profondeur** | ● | ● | – | Cible couleur, seulement avec SSAO | moyenne | moyenne | S | Prépasse absente des vues de l'éditeur | ensuite |
| T20 | **Surdessin** : pixels peints plusieurs fois | – | ● | ● | Aucun mode | forte | faible | M | Remplacer shader et mélange dans les trois chemins | ensuite |
| T21 | **Canaux de matière** : rugosité, métal, occlusion, émissif | ● | ● | – | Aucun mode | moyenne | faible | M | Une variante par canal dans `LitPbr` | plus tard |
| T22 | **Interrupteurs d'effets** : ombres, bloom, SSAO, brouillard, exposition | ● | ● | ◐ | Réglages prêts par vue (`EnvironmentOverride`) | forte | forte | S | Partir d'une copie de l'environnement du monde | **d'abord** |
| T23 | **Interrupteurs par famille** : ciel, opaques, transparents, particules, interface | ● | ◐ | – | Rien | forte | forte | M | Un test dans chaque renderer | ensuite |
| T24 | **Figer le tri des objets visibles** puis tourner autour | ● | – | – | Rien | moyenne | faible | M | Séparer caméra de vue et caméra de tri ; demande T06 | ensuite |
| T25 | **Coût des shaders, densité des lumières, mipmaps, niveaux de détail** | ● | ● | ◐ | Rien ; aucun système de niveaux de détail trouvé | faible | faible | L | Aucun besoin connu, coût de shader non mesurable simplement en OpenGL *(supposition)* | écarter |

### 2.4 Analyse d'image

| N° | Outil et ce qu'il permet | U | Y | G | CasaEngine aujourd'hui | Humain | IA | Taille | Obstacle réel | Avis |
|---|---|---|---|---|---|---|---|---|---|---|
| T26 | **Images intermédiaires** : ombres, profondeur, SSAO, bloom, scène HDR | ● | ● | ● | Atlas d'ombres public, le reste interne | forte | forte | M | Cibles sans nom, rendues au pool avant la fin de la vue | ensuite |
| T27 | **Valeur d'un pixel et pixels invalides** (NaN, infini) | ◐ | ● | – | Rien | moyenne | forte | S | Lecture bloquante, donc à la demande ; dépend de T26 | ensuite |
| T28 | **Noms dans RenderDoc et capture déclenchée** par le moteur | ● | ● | ◐ | Rien | forte | moyenne | M | Étiquettes OpenGL à charger soi-même ; RenderDoc doit être lancé avant le jeu | ensuite, après essai |
| T29 | **Liste des dessins** : objet, matériau, passe | ◐ | ● | – | Des comptes, sans objet | moyenne | forte | L | Aucune soumission ne porte l'entité | ensuite, lot 5 bis |
| T30 | **Rejouer l'image jusqu'au dessin N, déboguer un shader** | ◐ | ◐ | – | Rien | moyenne | faible | L | Copie de RenderDoc, contraire à la décision prise. RenderDoc ne débogue pas les shaders en OpenGL | écarter |

### 2.5 Inspection du jeu

| N° | Outil et ce qu'il permet | U | Y | G | CasaEngine aujourd'hui | Humain | IA | Taille | Obstacle réel | Avis |
|---|---|---|---|---|---|---|---|---|---|---|
| T31 | **Dessins de debug réunis** : collisions, navigation, octree, squelettes, occulteurs | ● | ● | ● | Tous écrits, dispersés | forte | moyenne | S | Mode physique fixé ; plafond de 5 000 lignes | **d'abord** |
| T32 | **Dessin et texte de debug par script**, avec durée et catégorie | ● | ● | – | Lignes 3D sans durée ni texte | forte | moyenne | M | Test de profondeur toujours actif | ensuite |
| T33 | **Entités du jeu en cours** : arbre, valeurs, clic dans l'image | ● | ● | ● | Lecture à distance par l'éditeur ; rien en jeu seul | forte | forte | M | Changer une valeur en jeu doit rester hors du monde édité | ensuite |
| T34 | **État au-dessus d'une entité** : contrôleur, IA, animation | ● | – | – | Instantanés lisibles par code | forte | moyenne | M | Dépend de T32 | ensuite |
| T35 | **Coroutines, scripts et cutscenes en cours** | ◐ | – | – | `GetActiveCoroutines`, `GetDebugSnapshot` | moyenne | forte | S | Allocations à la demande, à n'activer que panneau ouvert | ensuite |
| T36 | **Inspecteur d'interface** : élément cliqué, focus, origine des valeurs | ● | ● | ● | Services MGUI prêts, sans panneau en jeu | forte | forte | M | L'outil est lui-même en MGUI : ne pas s'inspecter soi-même | ensuite |
| T37 | **Son en direct** : voix, bus, volumes, en jeu seul aussi | ● | ● | ◐ | Panneau de l'éditeur | moyenne | faible | S | Vumètres avec le backend logiciel seulement | plus tard |
| T38 | **Journal visuel et retour en arrière** : revoir l'état d'il y a dix secondes | ● | – | – | Rien | forte | moyenne | L | Enregistrer l'état sans allouer ; contrat avec chaque système | plus tard |
| T39 | **Triche** : invincible, voler, traverser, se téléporter | ● | – | – | Rien | moyenne | moyenne | S | Règles propres à chaque jeu | écarter du moteur : le jeu les ajoute par T01 |

### 2.6 Reproductibilité et agents

| N° | Outil et ce qu'il permet | U | Y | G | CasaEngine aujourd'hui | Humain | IA | Taille | Obstacle réel | Avis |
|---|---|---|---|---|---|---|---|---|---|---|
| T40 | **Pause à la première erreur ou sur condition** | ◐ | ● | ● | `Draw` journalise l'exception et continue | forte | forte | S | Accrocher `Logs` sans boucle d'erreurs ; demande T03 | ensuite |
| T41 | **Constat en une commande** : image, état, mesures et journal du même instant | – | – | – | Commandes séparées | moyenne | forte | S | Prendre le tout sur la même image ; demande T02 | ensuite |
| T42 | **Partie reproductible** : pas fixe, graine, entrées enregistrées, arrêt après N images | ◐ | ◐ | ◐ | Clavier et souris rejouables par code | moyenne | forte | L | Manette et texte à part, hasard sans graine commune | ensuite |
| T43 | **Comparer deux images** avec une tolérance | ● | ● | ◐ | Captures des démos, sans comparaison commune | moyenne | forte | S | Les images diffèrent selon la carte graphique | ensuite, lot 2 |
| T44 | **Exécuter du code libre à distance** | ● | ● | ◐ | Rien | faible | moyenne | M | Porte ouverte à tout programme ; contraire aux commandes typées d'ADR-0092 | écarter |

Les modes 2D (contours, origines, lots et surdessin des sprites et des tuiles, redessins de l'interface) ne sont pas de nouveaux outils : ils étendent T16, T20, T23 et T31. Ils forment le lot 8, puisque la 3D passe d'abord.

**Neuf outils « d'abord »** : T01 à T06, T09, T22 et T31. Les six premiers forment le lot 1. Les trois autres coûtent peu, car leur matière existe déjà : ils ouvrent les lots 3, 4 et 6.

Non retenus dans le tableau, faute de besoin exprimé : débogage réseau, ray tracing, simulateur d'appareil, enregistrement vidéo.

## 3. Lots approuvés

| Lot | Contenu | Ce qu'il permet | Dépend de |
|---|---|---|---|
| **1. Base commune** | T01, T02, T03, T04, T05, T06, et le debug physique comme premier interrupteur | Figer le jeu, avancer d'une image, tourner autour, en jeu, dans l'éditeur ou par un agent | – |
| **2. Jeu seul à distance** | T07, T40, T41, T43 | Un agent lance un vrai jeu, l'arrête sur l'erreur, en tire un constat complet et compare deux images | 1 |
| **3. Mesures** | T09, T10, T11, T13, T14 ; T12 après essai | Savoir ce qui est lent et prouver un gain | 1 |
| **4. Vues et interrupteurs 3D** | T16 à T20, T22, T23, T24 | Isoler un défaut d'image en coupant ou en remplaçant une partie du rendu | 1 |
| **5. Images intermédiaires et RenderDoc** | T26, T27 ; T28 après essai | Voir quelle étape abîme l'image, puis passer à RenderDoc avec des noms lisibles | 1, puis 4 pour éviter les conflits |
| **5 bis. Liste des dessins** | T29 | Savoir quel objet, avec quel matériau et dans quelle passe, a produit un dessin | 5 |
| **6. Inspection du jeu** | T31 à T36 | Comprendre pourquoi un personnage, un script ou un écran se comporte mal | 1 |
| **7. Parties reproductibles** | T42 | Rejouer un bogue à l'identique ou presque | 1, 2 |
| **8. La 2D** | Extensions 2D de T16, T20, T23, T31 | Les mêmes vues pour sprites, tuiles et interface | 4, 6 |

```text
                 ┌─ 2. Jeu seul à distance ── 7. Parties reproductibles
1. Base commune ─┼─ 3. Mesures
                 ├─ 4. Vues 3D ─┬─ 5. Images intermédiaires, RenderDoc ── 5 bis. Liste des dessins
                 │              └─ 8. La 2D (demande aussi 6)
                 └─ 6. Inspection du jeu
```

- **En parallèle après le lot 1** : 2, 3, 4 et 6. Le lot 3 pose des mesures dans `RenderPipeline`, que le lot 4 modifie aussi : se répartir ce fichier avant de commencer.
- **L'un après l'autre** : 4, 5 puis 5 bis, qui touchent les mêmes passes.
- **Ordre conseillé si un seul chantier avance** : 1, 3, 4, 2, 6, 5, 5 bis, 7, 8. Si l'usage par un agent prime, remonter le lot 2 juste après le lot 1.
- **Essais préalables**, petits et jetables, à faire pendant le lot 1 : temps GPU (T12) et étiquettes OpenGL (T28). Ils utilisent le même chargement de fonctions.
- **Plus tard, sans lot** : T08, T21, T37, T38. **Écartés** : T15, T25, T30, T39 (laissé au jeu), T44.

## 4. Choix tranchés avant le plan du lot 1

L'auteur a retenu chaque conseil le 2026-12-25.

### Q1. Forme du registre

| Option | Pour | Contre |
|---|---|---|
| **A. Un registre par jeu, dans le runtime** | Suit la vie du jeu ; l'éditeur et le Play ne se mélangent pas | Un accès à passer aux outils |
| B. Un registre statique | Très simple | Garde des outils d'une assembly de jeu déchargée ; mélange éditeur et Play |

**Conseil : A.** Un outil y est décrit une fois : identifiant (`time.pause`), titre, catégorie, type (action, interrupteur, choix, nombre, lecture) et effet (lecture seule ou non). Le menu et l'accès distant se construisent à partir de cette description. Un jeu ajoute les siens, retirés à la fin de la partie.

### Q2. Accès distant : une commande par outil ou quatre commandes générales

**Conseil : quatre commandes**, `debug.list`, `debug.get`, `debug.set` et `debug.run`. Le serveur MCP expose déjà 60 outils d'après [sa documentation](../editor/editor-remote-control.md) ; une commande par outil alourdirait le contexte de l'agent, et la liste changerait avec chaque jeu. En échange, l'aide de chaque outil se lit par `debug.list`, et ses arguments sont contrôlés par le registre : le serveur actuel n'applique pas les schémas (D11 de la [revue](retrodoc-review-remote-control-and-automation.md)).

### Q3. Console ou menu

**Conseil : un menu MGUI avec un champ de recherche**, construit depuis le registre et ouvert par une touche réglable. La console texte (T08) attend : la CLI rend déjà ce service. Dans l'éditeur, le même contenu devient un panneau, et les boutons Pause et Avance rejoignent la barre du Play.

### Q4. Retrait du jeu publié

| Option | Effet |
|---|---|
| **A. Propriété MSBuild, active par défaut** (`-p:CasaEngineDebugTools=false` pour publier) | Outils disponibles en Debug et en Release, corps absents de la version publiée |
| B. Présents seulement en Debug | Simple, mais fausse les mesures, qui se font en Release |
| C. Simple réglage à l'exécution | Le code et l'accès distant restent dans le jeu publié |

**Conseil : A, doublée d'un interrupteur éteint au démarrage.** Le précédent existe : `FirstWorldUpdateProbe` dans `Directory.Build.props`. Trois précautions :

- garder les types publics, vides, pour qu'une DLL de jeu compilée avec les outils se charge encore ;
- ne pas compter sur `[Conditional]` pour les projets de jeu hors dépôt : l'attribut dépend des constantes du projet appelant ;
- créer un profil de publication, car il n'en existe pas : sans lui, quelqu'un oubliera la propriété. `FINAL`, présent dans le code, n'est défini nulle part et ne convient pas.

### Q5. Ce qui bouge pendant la pause

Aujourd'hui, à l'échelle 0, les scripts, les coroutines qui attendent une image, l'interface, les effets d'écran et les fondus audio continuent. La revue du Play a laissé la question ouverte (D6 de [cette revue](retrodoc-review-play-in-editor-guide.md)).

**Conseil : une pause d'outil séparée de `TimeScale`.**

| Figé | Actif |
|---|---|
| Monde, scripts, coroutines, compteur d'images, `GameInstance.OnUpdate` | Menu et panneaux des outils |
| Physique et composants de jeu | Caméra libre |
| Interface du jeu, effets d'écran, occulteurs de caméra | Rendu, vues et interrupteurs |
| Voix audio, sauf le bus Editor | Accès distant, journal, rechargement à chaud |

- `TimeScale` reste au jeu : son menu de pause garde son sens, et le ralenti de l'outil le multiplie.
- `GameManager` et `PhysicsSystemComponent` lisent une seule horloge : marche, arrêt ou avance de N images.
- Une avance utilise un pas fixe, celui de la physique, avec exactement un pas de simulation. Elle ne dépend plus du temps réel ni du reste de l'accumulateur.
- Un chargement de monde déjà demandé se termine même en pause, sinon l'éditeur pourrait rester bloqué *(supposition à vérifier dans le plan)*.
- La pause actuelle du Play passe à ce mécanisme : c'est un changement de comportement à documenter.

### Q6. Caméra libre

**Conseil : une caméra de remplacement propre à la vue**, utilisée par le rendu, sans toucher à `RenderView.Camera`. Le jeu et ses dialogues gardent la leur. Remplacer `RenderView.Camera` serait fragile : le Play y remet la caméra du jeu à chaque nouveau monde (`CasaEngine.Editor/PlayMode/EditorGameHost.cs:144-162`), et les dialogues ancrés la lisent (`CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs:879`). Clavier et souris vont à la caméra libre tant qu'elle est active ; le jeu peut continuer ou non selon la pause.

### Q7. Images intermédiaires (lot 5, à connaître dès maintenant)

**Conseil : une copie sur le GPU, seulement pour l'image demandée**, à des points nommés du pipeline (`scene.hdr`, `shadow.atlas`…). Rien n'est copié sans demande. La lecture par le processeur, qui bloque, est réservée à l'export et à la valeur d'un pixel. Garder les cibles hors du pool serait plus simple, mais changerait la mémoire et l'ordre des passes que l'on veut observer.

### Q8. Temps GPU

- **Fait** : MonoGame n'offre qu'`OcclusionQuery`. Sa DLL ne contient ni `glQueryCounter`, ni `glGetQueryObjectui64v`, ni `GL_ARB_timer_query`.
- **Fait** : le moteur appelle déjà OpenGL directement (`OpenGlSeamlessCubeMaps`), et la DLL de MonoGame utilise `SDL_GL_GetProcAddress`.
- **Supposition** : on peut charger soi-même les fonctions d'horodatage, présentes dans OpenGL depuis la version 3.3, écrire un horodatage au début et à la fin de chaque passe, et lire le résultat deux ou trois images plus tard sans bloquer. À confirmer sur les cartes de l'auteur.

**Conseil : un essai jetable avant de promettre T12.** S'il échoue, garder le temps CPU et renvoyer à RenderDoc. Ne pas estimer le GPU par un `Finish` : cela ralentit et fausse l'image mesurée *(supposition)*.

### Q9. Sécurité de l'accès distant

Le serveur actuel est une bonne base : tuyau local réservé à l'utilisateur courant, connexions réseau refusées, jeton, refus en administrateur, éteint par défaut. **Conseil** :

- garder ce transport pour le jeu seul, sans port réseau ni HTTP ;
- l'éteindre par défaut et l'absenter de la version publiée ;
- refuser le code libre (T44) et n'écrire les captures que dans le dossier prévu ;
- marquer chaque outil en lecture ou en modification, sans refaire les erreurs de drapeaux de D5 ;
- distinguer jeu et éditeur dans la découverte, sinon le MCP peut changer de cible d'un appel à l'autre (D10) ;
- choisir comment l'activer : le launcher transmet tous ses arguments au jeu ([ADR-0330](../decisions/0330-launch-arguments-reach-the-gameplay-code.md)). Une variable d'environnement évite d'en réserver un.

À titre de comparaison, le serveur MCP d'Unreal n'a [aucune authentification][ue_unreal-mcp-in-unreal-editor] et peut tourner dans un jeu publié : ne pas suivre cet exemple.

### Q10. Où ranger le code

**Conseil : le registre et les collecteurs dans `CasaEngine`, à côté de `CasaEngine/Framework/Debug`, et le panneau dans `CasaEngine.Editor`.** Aucun nouveau projet au lot 1. Le lot 2 devra partager le serveur entre éditeur et jeu, donc peut-être créer une assembly : la question se posera à ce moment-là. Cela change la structure du dépôt et demande l'accord de l'auteur.

## 5. Défauts trouvés à l'inventaire

| Défaut | Preuve | Déjà consigné | Lot |
|---|---|---|---|
| Le debug physique est allumé par défaut, même dans un jeu lancé seul | `CasaEngine/Framework/Application/Components/Physics/PhysicsDebugViewRendererComponent.cs:14` | [Application](retrodoc-review-application-and-game-loop.md), [physique](retrodoc-review-physics-and-collision.md) | **1** : premier interrupteur du registre, éteint par défaut. L'éditeur doit alors l'allumer lui-même |
| `ClearCpuMilliseconds` vaut toujours 0 : écrit, puis effacé par `Reset()` | `CasaEngine/Framework/Rendering/RenderPipeline.cs:568`, `:579` | D7 de la [revue du pipeline](retrodoc-review-render-pipeline.md) | **3** |
| Au-delà de 5 000 lignes de debug, le surplus disparaît sans avertissement | `CasaEngine/Framework/Application/Components/Line3dRendererComponent.cs:35`, `:101` | non trouvé | **6** : compter et afficher le surplus, puis décider du plafond |

Point voisin, à traiter avec T40 au lot 2 : `CasaEngineGame.Draw` attrape toute exception, la journalise et recommence à l'image suivante (`CasaEngine/Framework/Application/CasaEngineGame.cs:1209-1212`).

## Annexe A. Ce que font les autres moteurs

| Outils | Unreal | Unity | Godot |
|---|---|---|---|
| T01, T08 | [Commandes][ue_unreal-engine-console-commands-reference], [variables][ue_unreal-engine-console-variables-reference] | [Rendering Debugger extensible][un_urp_features_rendering-debugger-add-controls] | [Débogueur extensible][gd_class_editordebuggerplugin] |
| T02, T07 | [MCP][ue_unreal-mcp-in-unreal-editor], [Remote Control][ue_remote-control-for-unreal-engine] | [CLI et MCP][un_cli_replace], [Frame Debugger sur un build][un_FrameDebugger-attach] | [`--remote-debug`][gd_command_line_tutorial] |
| T03, T04, T05 | [Pause][ue_ineditor-testing-play-and-simulate-in-unreal-engine], [`Slomo`][ue_API_Runtime_Engine_UCheatManager] | [Pause et Step][un_toolbar-reference], [`timeScale`][un_Time-timeScale] | [Pause, avance, vitesse][gd_game_embedding] |
| T06 | [Debug Camera][ue_API_Runtime_Engine_ADebugCameraController] | [Scene view][un_SceneViewNavigation], dans l'éditeur | [Camera override][gd_game_embedding] |
| T09, T10 | [`stat`][ue_stat-commands-in-unreal-engine] | [Statistics][un_RenderingStatistics], [Highlights][un_ProfilerHighlights] | [Monitors][gd_class_performance] |
| T11 | [Timing Insights][ue_timing-insights-in-unreal-engine] | [Profiler][un_ProfilerCPU] | [Profiler][gd_the_profiler], sans C# |
| T12 | [`stat gpu`, `ProfileGPU`][ue_stat-commands-in-unreal-engine] | [GPU Usage][un_ProfilerGPU] | [Visual Profiler][gd_debugger_panel] |
| T13, T15 | [Memory Insights][ue_memory-insights-in-unreal-engine] | [Memory Profiler][pk_memprof] | [ObjectDB][gd_objectdb_profiler] |
| T14 | [`CsvProfile`, `abtest`][ue_unreal-engine-console-commands-reference] | [Profile Analyzer][pk_analyzer] | non trouvé |
| T16 à T21, T25 | [View Modes][ue_viewport-modes-in-unreal-engine] | [Rendering Debugger][un_urp_features_rendering-debugger-reference], [draw modes][un_overlays-reference-draw-modes] | [`Viewport.debug_draw`][gd_class_viewport] |
| T22, T23 | [Show Flags][ue_viewport-show-flags-in-unreal-engine] | [View Options][un_overlays-reference-view-options] | [Environment][gd_class_environment] |
| T24 | [`FreezeRendering`][ue_visibility-and-occlusion-culling-in-unreal-engine] | non trouvé | non trouvé |
| T26, T27 | [Buffer Visualization][ue_viewport-modes-in-unreal-engine] | [Map Overlays, Pixel Validation][un_urp_features_rendering-debugger-reference] | [tampons internes][gd_class_viewport] |
| T28 | [Plugin RenderDoc][ue_using-renderdoc-with-unreal-engine] | [Intégration RenderDoc][un_RenderDocIntegration] | [option de shader][gd_command_line_tutorial] |
| T29, T30 | [GPUDump][ue_gpudump-viewer-tool-in-unreal-engine] | [Frame Debugger][un_FrameDebugger-debug] | non trouvé |
| T31, T32 | [View Modes][ue_viewport-modes-in-unreal-engine], [Draw Debug Line][ue_BlueprintAPI_Rendering_Debug_DrawDebugLine] | [Physics Debug][un_PhysicsDebugVisualization], [`Debug.DrawLine`][un_Debug.DrawLine] | [formes de collision][gd_overview_of_debugging_tools] |
| T33 | [Outliner et Details en Play][ue_ineditor-testing-play-and-simulate-in-unreal-engine] | [Inspector][un_UsingTheInspector] | [arbre distant][gd_game_embedding] |
| T34 | [Gameplay Debugger][ue_using-the-gameplay-debugger-in-unreal-engine] | non trouvé | non trouvé |
| T35 | [Blueprint Debugger][ue_blueprint-debugger-in-unreal-engine] | non trouvé | non trouvé |
| T36 | [Widget Reflector][ue_using-the-slate-widget-reflector-in-unreal-engine] | [UI Toolkit Debugger][un_UIE-ui-debugger] | [onglet Misc][gd_debugger_panel] |
| T37 | [Audio Insights][ue_audio-insights-in-unreal-engine] | [module audio][un_profiler-introduction] | [latence audio][gd_class_performance] |
| T38 | [Visual Logger][ue_visual-logger-in-unreal-engine], [Rewind Debugger][ue_animation-rewind-debugger-in-unreal-engine] | non trouvé | non trouvé |
| T39 | [Cheat Manager][ue_API_Runtime_Engine_UCheatManager] | non trouvé | non trouvé |
| T40 | [`check`, `ensure`][ue_asserts-in-unreal-engine] | [Error Pause][un_class-Debug], [`Debug.Break`][un_Debug.Break] | [`breakpoint`][gd_overview_of_debugging_tools] |
| T42 | [pas fixe, graine][ue_unreal-engine-commandline-arguments-reference] | [`InputEventTrace`][pk_input_events] | [`--fixed-fps`, `--quit-after`][gd_command_line_tutorial] |
| T43 | [Screenshot Comparison][ue_screenshot-comparison-tool-in-unreal-engine] | [Graphics Test Framework][pk_gfxtest] | [`compute_image_metrics`][gd_class_image] |
| T44 | [Python][ue_scripting-the-unreal-editor-using-python] | [`unity eval`][un_cli_replace] | [`--script`][gd_command_line_tutorial], au lancement |

Pratiques communes utiles ici :

- les compteurs simples restent actifs, le profilage s'allume à la demande ;
- le projet peut ajouter ses propres compteurs et panneaux ;
- la ligne de commande et la console rendent les mêmes services à un humain et à un programme ;
- les trois ont une configuration de build qui retire les outils, avec des exceptions documentées.

## Annexe B. Limites de MonoGame et de RenderDoc

| Sujet | Constat | Source |
|---|---|---|
| Plateforme | DesktopGL 3.8.5.1, donc OpenGL ; aucun projet WindowsDX | fichiers de projet |
| Compteurs | `GraphicsMetrics` : draws, primitives, sprites, cibles, textures, shaders, effacements. Toutes les méthodes `Draw*` de `GraphicsDevice` incrémentent le compteur de draws, instances comprises | [API][mg_metrics], décompilation |
| Remise à zéro | Dans `Present()` | [source][mgs_GraphicsDevice] |
| Temps GPU | Aucune requête de temps ; `OcclusionQuery` seulement | [API][mg_occl] |
| Noms | `GraphicsResource.Name` est une simple propriété C#, non transmise à OpenGL dans les fichiers lus | [source][mgs_GraphicsResource] |
| Messages du pilote | `GraphicsDebug.TryDequeueMessage` ne rend rien en OpenGL | [source][mgs_dbg_def] |
| Tampon de profondeur | Non lisible ; il faut écrire la profondeur dans une cible couleur, ce que fait déjà `SceneDepthPrepass` | [source][mgs_dev_gl] |
| Lecture d'une image | Synchrone, par `glReadPixels` | [source][mgs_dev_gl] |
| RenderDoc | L'API ne fait rien si RenderDoc n'est pas chargé ; elle peut déclencher et nommer une capture | [API][rd_inapp] |
| Débogage de shader | Direct3D 11, 12 et Vulkan ; pas OpenGL | [RenderDoc][rd_pixel] |

## Annexe C. L'existant dans CasaEngine

Préfixes : `R/` = `CasaEngine/Framework/Rendering/`, `A/` = `CasaEngine/Framework/Application/`, `Ed/` = `CasaEngine.Editor/`.

| Sujet | Constat | Source |
|---|---|---|
| Statistiques | Toujours actives, par vue ; ignorent sprites, tuiles, UI, ciel et post-traitement | `R/RenderStats.cs:7`, `A/Components/SpriteRendererComponent.cs:279` |
| Overlay | `RenderView.ShowDebugOverlay`, allumé par les démos seulement | `R/DebugOverlay.cs`, `R/RenderView.cs:362` |
| Échelle de temps | Refuse les valeurs négatives | `A/GameManager.cs:106` |
| Mise à jour du monde | Appelée à chaque image, même à l'échelle 0 | `A/GameManager.cs:402-416` |
| Physique | Calcule son delta à part ; accumulateur | `A/Components/Physics/PhysicsSystemComponent.cs:63-70`, `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs:750-766` |
| Pause du Play | Échelle 0 et voix suspendues | `Ed/PlayMode/EditorPlaySessionController.cs:267-298` |
| Interface et composants | Mis à jour en temps réel, hors de l'échelle | `A/CasaEngineGame.cs:1000-1050` |
| Dessin des maillages statiques | Un point commun | `R/Draw/RenderPass.cs:89` |
| Autres dessins | Chemins séparés : instances, skinnés, sprites | `A/Components/StaticMeshRendererComponent.cs:540`, `A/Components/SkinnedMeshRendererComponent.cs:940`, `A/Components/SpriteRendererComponent.cs:380` |
| Réglages par vue | Environnement, pipeline, overlay après l'interface | `R/RenderView.cs:44`, `R/RenderView.cs:141`, `R/RenderView.cs:196` |
| Prépasse de profondeur | SSAO, HDR et perspective requis ; absente des vues de l'éditeur | `R/RenderPipeline.cs:1168` |
| Cibles rendues au pool | Avant la fin de la vue ; pool sans nom | `R/RenderPipeline.cs:1246-1257`, `R/RenderTargetPool.cs` |
| Élément de dessin | Maillage, matériau, shader ; pas d'entité | `R/Draw/RenderItem.cs:13` |
| Techniques de debug sans appelant | Normales mêlées de texture ; poids d'un os | `CasaEngine/Content/Shaders/skinEffect.fx:858`, `CasaEngine/Content/Shaders/skinEffect.fx:895` |
| Dessins de debug | Octree, occulteurs, squelette, navigation | `CasaEngine/Framework/Debug/OctreeVisualizer.cs`, `CasaEngine/Framework/Scene/World/World.cs:230-233`, `CasaEngine/Framework/Animations/SkeletonDebugVisualizer.cs:23` |
| Coroutines, cutscenes | Listes et instantanés à la demande | `CasaEngine/Framework/Scripting/Coroutines/CoroutineManager.cs:129`, `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs:582` |
| Écoute audio | Suit le dernier écouteur inscrit, pas la caméra de la vue | `CasaEngine/Framework/Audio/AudioService.cs:67` |
| Sonde CPU de l'éditeur | Phases plates, fichier texte | `Ed/Diagnostics/EditorPerformanceProbe.cs` |
| Entrées | Instantané clavier et souris, remplaçable | `CasaEngine/Framework/Input/FrameCachedWindowInputSource.cs:31` |
| Manette | Fournisseur remplaçable, à part | `CasaEngine/Framework/Input/InputComponent.cs:45` |
| Hasard sans graine commune | Steering, maillages skinnés | `CasaEngine/Framework/AI/Navigation/SteeringsBehaviors/Wander.cs:18`, `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:71` |
| Serveur distant | Tuyau local, droits de l'utilisateur, jeton | `Ed/Remote/EditorRemoteServer.cs:129`, `Ed/Remote/EditorRemoteControl.cs:355` |
| Registre des commandes | Interne à l'éditeur | `Ed/Remote/EditorRemoteCommandRegistry.cs:58` |
| Refus pendant le Play | Pour toute modification du monde | `Ed/Remote/EditorRemoteEditCommands.cs:348` |
| Appel OpenGL direct | Précédent | `R/OpenGlSeamlessCubeMaps.cs:42` |
| Exclusion à la compilation | Précédent | `Directory.Build.props:10` |
| Allocations déjà présentes à chaque image | `ToArray`, `ToList`, LINQ | `A/CasaEngineGame.cs:1000-1015`, `R/RenderPipeline.cs:369-386` |

## Annexe D. Concordance des deux études et limites

- **Aucune contradiction de fond** entre l'inventaire de CasaEngine et l'étude des moteurs. La seconde répond à deux inconnues de la première : `GraphicsResource.Name` n'atteint pas OpenGL, et `GraphicsDebug` n'y rend rien.
- **Deux corrections à l'inventaire**, faites pendant cette synthèse : l'écoute audio ne suit pas la caméra de la vue, comme il le supposait ; `GraphicsMetrics` compte bien tous les types de dessin, ce qu'il laissait à vérifier.
- **Non établi** : coût de chaque outil, version du contexte OpenGL, temps GPU et étiquettes sur les cartes de l'auteur, effet de la caméra libre sur la sélection à la souris.
- L'étude des moteurs vient des documentations, sans exécution. Une case « non trouvé » est à revérifier avant d'en tirer argument.

[gd_class_editordebuggerplugin]: https://docs.godotengine.org/en/stable/classes/class_editordebuggerplugin.html
[gd_class_environment]: https://docs.godotengine.org/en/stable/classes/class_environment.html
[gd_class_image]: https://docs.godotengine.org/en/stable/classes/class_image.html
[gd_class_performance]: https://docs.godotengine.org/en/stable/classes/class_performance.html
[gd_class_viewport]: https://docs.godotengine.org/en/stable/classes/class_viewport.html
[gd_command_line_tutorial]: https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html
[gd_debugger_panel]: https://docs.godotengine.org/en/stable/tutorials/scripting/debug/debugger_panel.html
[gd_game_embedding]: https://docs.godotengine.org/en/stable/tutorials/editor/game_embedding.html
[gd_objectdb_profiler]: https://docs.godotengine.org/en/stable/tutorials/scripting/debug/objectdb_profiler.html
[gd_overview_of_debugging_tools]: https://docs.godotengine.org/en/stable/tutorials/scripting/debug/overview_of_debugging_tools.html
[gd_the_profiler]: https://docs.godotengine.org/en/stable/tutorials/scripting/debug/the_profiler.html
[mg_metrics]: https://docs.monogame.net/api/Microsoft.Xna.Framework.Graphics.GraphicsMetrics.html
[mg_occl]: https://docs.monogame.net/api/Microsoft.Xna.Framework.Graphics.OcclusionQuery.html
[mgs_GraphicsDevice]: https://github.com/MonoGame/MonoGame/blob/v3.8.5.1/MonoGame.Framework/Graphics/GraphicsDevice.cs
[mgs_GraphicsResource]: https://github.com/MonoGame/MonoGame/blob/v3.8.5.1/MonoGame.Framework/Graphics/GraphicsResource.cs
[mgs_dbg_def]: https://github.com/MonoGame/MonoGame/blob/v3.8.5.1/MonoGame.Framework/Platform/Graphics/GraphicsDebug.Default.cs
[mgs_dev_gl]: https://github.com/MonoGame/MonoGame/blob/v3.8.5.1/MonoGame.Framework/Platform/Graphics/GraphicsDevice.OpenGL.cs
[pk_analyzer]: https://docs.unity3d.com/Packages/com.unity.performance.profile-analyzer@1.5/manual/index.html
[pk_gfxtest]: https://docs.unity3d.com/Packages/com.unity.testframework.graphics@9.0/manual/index.html
[pk_input_events]: https://docs.unity3d.com/Packages/com.unity.inputsystem@1.14/manual/Events.html
[pk_memprof]: https://docs.unity3d.com/Packages/com.unity.memoryprofiler@1.2/manual/index.html
[rd_inapp]: https://renderdoc.org/docs/in_application_api.html
[rd_pixel]: https://renderdoc.org/docs/how/how_debug_shader.html
[ue_API_Runtime_Engine_ADebugCameraController]: https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Runtime/Engine/ADebugCameraController
[ue_API_Runtime_Engine_UCheatManager]: https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Runtime/Engine/UCheatManager
[ue_BlueprintAPI_Rendering_Debug_DrawDebugLine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/BlueprintAPI/Rendering/Debug/DrawDebugLine
[ue_animation-rewind-debugger-in-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/animation-rewind-debugger-in-unreal-engine
[ue_asserts-in-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/asserts-in-unreal-engine
[ue_audio-insights-in-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/audio-insights-in-unreal-engine
[ue_blueprint-debugger-in-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/blueprint-debugger-in-unreal-engine
[ue_gpudump-viewer-tool-in-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/gpudump-viewer-tool-in-unreal-engine
[ue_ineditor-testing-play-and-simulate-in-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/ineditor-testing-play-and-simulate-in-unreal-engine
[ue_memory-insights-in-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/memory-insights-in-unreal-engine
[ue_remote-control-for-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/remote-control-for-unreal-engine
[ue_screenshot-comparison-tool-in-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/screenshot-comparison-tool-in-unreal-engine
[ue_scripting-the-unreal-editor-using-python]: https://dev.epicgames.com/documentation/en-us/unreal-engine/scripting-the-unreal-editor-using-python
[ue_stat-commands-in-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/stat-commands-in-unreal-engine
[ue_timing-insights-in-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/timing-insights-in-unreal-engine
[ue_unreal-engine-commandline-arguments-reference]: https://dev.epicgames.com/documentation/en-us/unreal-engine/unreal-engine-commandline-arguments-reference
[ue_unreal-engine-console-commands-reference]: https://dev.epicgames.com/documentation/en-us/unreal-engine/unreal-engine-console-commands-reference
[ue_unreal-engine-console-variables-reference]: https://dev.epicgames.com/documentation/en-us/unreal-engine/unreal-engine-console-variables-reference
[ue_unreal-mcp-in-unreal-editor]: https://dev.epicgames.com/documentation/en-us/unreal-engine/unreal-mcp-in-unreal-editor
[ue_using-renderdoc-with-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/using-renderdoc-with-unreal-engine
[ue_using-the-gameplay-debugger-in-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/using-the-gameplay-debugger-in-unreal-engine
[ue_using-the-slate-widget-reflector-in-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/using-the-slate-widget-reflector-in-unreal-engine
[ue_viewport-modes-in-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/viewport-modes-in-unreal-engine
[ue_viewport-show-flags-in-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/viewport-show-flags-in-unreal-engine
[ue_visibility-and-occlusion-culling-in-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/visibility-and-occlusion-culling-in-unreal-engine
[ue_visual-logger-in-unreal-engine]: https://dev.epicgames.com/documentation/en-us/unreal-engine/visual-logger-in-unreal-engine
[un_Debug.Break]: https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/debug/break
[un_Debug.DrawLine]: https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/debug/drawline
[un_FrameDebugger-attach]: https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/profile-rendering/frame-debugger/attach
[un_FrameDebugger-debug]: https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/profile-rendering/frame-debugger/debug
[un_PhysicsDebugVisualization]: https://docs.unity.com/en-us/engine/6000.3/manual/physics-section/physics-overview/physics-debug-visualization
[un_ProfilerCPU]: https://docs.unity.com/en-us/engine/6000.3/manual/analysis/profiler/visualizing-data/cpu/cpu
[un_ProfilerGPU]: https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/profile-rendering/profiler-gpu
[un_ProfilerHighlights]: https://docs.unity.com/en-us/engine/6000.3/manual/analysis/profiler/visualizing-data/highlights
[un_RenderDocIntegration]: https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/profiling/render-doc-integration
[un_RenderingStatistics]: https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/profiling/rendering-statistics
[un_SceneViewNavigation]: https://docs.unity.com/en-us/engine/6000.3/manual/unity-editor/editor-windows-views-reference/using-the-scene-view/scene-view-navigation
[un_Time-timeScale]: https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/time/timescale
[un_UIE-ui-debugger]: https://docs.unity.com/en-us/engine/6000.3/manual/uitoolkits/uielements/uie-test-ui/uie-ui-debugger
[un_UsingTheInspector]: https://docs.unity.com/en-us/engine/6000.3/manual/unity-editor/editor-windows-views-reference/using-the-inspector
[un_class-Debug]: https://docs.unity.com/en-us/engine/6000.3/manual/programming-environment/environment-and-tools/debugging-and-diagnostics/class-debug
[un_cli_replace]: https://docs.unity.com/en-us/unity-cli/replace-mcp-server-unity-cli
[un_overlays-reference-draw-modes]: https://docs.unity.com/en-us/engine/6000.3/manual/working-with-scenes/scenes-manage-gameobjects/overlays/reference/draw-modes
[un_overlays-reference-view-options]: https://docs.unity.com/en-us/engine/6000.3/manual/working-with-scenes/scenes-manage-gameobjects/overlays/reference/view-options
[un_profiler-introduction]: https://docs.unity.com/en-us/engine/6000.3/manual/analysis/profiler/introduction
[un_toolbar-reference]: https://docs.unity.com/en-us/engine/6000.3/manual/unity-editor/editor-navigating-managing/toolbar-lp/toolbar-reference
[un_urp_features_rendering-debugger-add-controls]: https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/in-urp/understand-performance/rendering-debugger/add-controls
[un_urp_features_rendering-debugger-reference]: https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/in-urp/understand-performance/rendering-debugger/reference
