# Design

## Context

Les faits sont dans `proposal.md`. En bref : la file translucide des maillages passe avant tous les sprites, alors qu'un sprite est opaque par défaut et écrit la profondeur.

## Comment font les moteurs modernes

Pages officielles lues le 2026-12-29 :

- **Unity**, [RenderQueue](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Rendering.RenderQueue.html) : « transparent objects are rendered after opaque objects » ; la file `Transparent` « is rendered after Geometry and AlphaTest, in back-to-front order ». L'ordre des files est `Geometry` 2000, `AlphaTest` 2450, `Transparent` 3000 ([Render queues](https://docs.unity3d.com/6000.0/Documentation/Manual/built-in-rendering-order.html)). « By default, 2D materials all have a render queue value of 3000 » ([Sorting sprites](https://docs.unity3d.com/6000.0/Documentation/Manual/2d-renderer-sorting.html)) : un sprite y est translucide par défaut et se trie avec les autres translucides ; sa file se change par le matériau.
- **Unreal**, [Graphics Programming Overview](https://dev.epicgames.com/documentation/en-us/unreal-engine/graphics-programming-overview-for-unreal-engine) : la passe de base « Renders opaque and masked materials » ; la passe « Translucency » vient ensuite, après l'éclairage et le brouillard. Les translucides se départagent par `Translucency Sort Priority` ([Using Transparency](https://dev.epicgames.com/documentation/en-us/unreal-engine/using-transparency?application_version=4.27)).
- **Godot**, [3D rendering limitations](https://docs.godotengine.org/en/stable/tutorials/3d/3d_rendering_limitations.html) : « In Godot, transparent materials are drawn after opaque materials. Transparent objects are sorted back to front before being drawn based on the Node3D's position ». Un `Sprite3D` choisit par `alpha_cut` ([SpriteBase3D](https://docs.godotengine.org/en/stable/classes/class_spritebase3d.html)) : `ALPHA_CUT_DISABLED` mélange, `ALPHA_CUT_DISCARD` « only allows fully transparent or fully opaque pixels » et « doesn't suffer from transparency sorting issues ». Le défaut est `ALPHA_CUT_DISABLED` (0) : un sprite de Godot est translucide par défaut, comme celui d'Unity (file `Transparent`, 3000).

Commun aux trois : l'opaque et le découpé d'abord, tout le translucide ensuite, et c'est le mélange d'un sprite qui décide de son groupe, pas le fait d'être un sprite. Le sprite par défaut de CasaEngine correspond à `ALPHA_CUT_DISCARD`.

Dans Unity et Godot, un sprite mélangé et un maillage translucide sont dans la même file et se trient ensemble : c'est l'option B du § 5. L'option A retenue ici est donc une **première étape**, pas l'équivalent complet.

## Goals / Non-Goals

**Goals**

- Un maillage translucide devant un sprite opaque ou découpé est visible ; derrière, il est caché, sauf par les trous.
- L'image est inchangée entre sprites, entre maillages, et dans toute vue sans maillage translucide.
- Un seul endroit décide de l'ordre, pour les jeux, l'éditeur et les images hors écran.
- Aucune allocation.

**Non-Goals**

- Un tri commun de tous les translucides, une transparence indépendante de l'ordre, un nouveau réglage.

## Decisions

### 1. L'ordre retenu (option A)

1. Image derrière la vue, couche d'arrière-plan, ombres, profondeur, ciel, maillages opaques et découpés.
2. Sprites opaques et découpés.
3. File translucide des maillages, du plus loin au plus proche, puis `Overlay`.
4. Sprites mélangés, translucides et sans profondeur, dans leur ordre actuel.
5. Particules (avec faisceaux et traînées), lignes 3D, reflets d'objectif.

### 2. Où la file des sprites est coupée

La file est triée comme aujourd'hui, puis coupée en un point. Les entrées avant la coupure sont dessinées à l'étape 2, les autres à l'étape 4. La coupure est :

- juste après la **dernière entrée opaque** (`BlendMode` = `Opaque`, ni `Translucent` ni `IgnoresDepth`) ;
- mais jamais au-delà de la **première entrée sans profondeur** : seules comptent les entrées opaques qui la précèdent. Un sprite mélangé placé entre la dernière d'entre elles et le film reste donc après les maillages translucides.

Pourquoi une coupure et non deux groupes : les sprites se recouvrent souvent à la même profondeur, dans l'ordre du tri. Sortir une entrée de sa place changerait l'image de scènes 2D. Une coupure garde l'ordre entre sprites par construction.

Pourquoi s'arrêter à la première entrée sans profondeur : un voile ou un film doit couvrir tout ce qui est dessiné avant lui, maillages translucides compris (ADR-0034). Un sprite trié au-dessus du voile reste au-dessus.

Conséquences à connaître :

| Situation | Aujourd'hui | Après |
|---|---|---|
| Maillage translucide devant un sprite opaque ou découpé | recouvert | visible, mélangé au sprite |
| Maillage translucide derrière un sprite opaque | caché | caché |
| Même place exacte (profondeur égale) | le sprite gagne | le maillage gagne |
| Maillage translucide derrière un sprite mélangé dessiné en dernier | vu à travers | vu à travers |
| Maillage translucide **devant** un sprite mélangé | le sprite passe par-dessus | inchangé (question O1) |
| Maillage translucide derrière un sprite mélangé **sans** `translucent`, trié avant un sprite opaque | vu à travers | caché : ce sprite écrit la profondeur (régression 1) |
| Maillage translucide derrière un sprite `translucent` sans clé, trié avant un sprite opaque à clé | vu à travers | mélangé **par-dessus** ce sprite (régression 2) |

Les deux dernières lignes sont les régressions connues.

**Régression 1.** Ce sprite cache déjà les sprites placés derrière lui, pour la même raison. Sans clé de tri, la réponse est la même : `translucent: true` (ADR-0170). **Avec** une clé de tri, `translucent` n'a aucun effet : un `StaticSpriteComponent` accompagné d'un `DepthSortable2DComponent` passe par la surcharge à clé, qui ne reçoit pas ce drapeau (`StaticSpriteComponent.Queue`), et aucune surcharge à clé de `SpriteRendererComponent` ne l'a. Un tel sprite mélangé écrit donc toujours la profondeur. C'est une limite de ce plan ; transmettre `translucent` aux entrées à clé est un autre plan.

**Régression 2.** Dès qu'une des deux entrées porte une clé, le tri ne compare que les clés, et une entrée sans clé prend la clé par défaut, `YSortedWorld` (300). Un sprite `translucent` sans clé passe donc avant tout sprite opaque à clé `Foreground` (400) ou `Effects` (500), et il est dessiné avant la coupure. Il n'écrit pas la profondeur : le maillage placé derrière lui réussit le test et se mélange par-dessus. Si aucun sprite n'a de clé, le cas n'existe pas, car les `translucent` sont triés en dernier. Remède : ne pas mêler les deux familles là où un maillage translucide passe derrière le sprite. Un test fixe ce comportement.

**Où tombe la coupure avec une entrée sans profondeur.** Sans clé, le tri dessine d'abord le Z du monde le plus grand.

| Entrée sans profondeur | Place dans le tri | Effet |
|---|---|---|
| Voile ou fondu, clé `ScreenEffects` (750) | après tous les autres | coupure juste |
| Film derrière le décor (Z plus petit), sans clé | après les sprites opaques | coupure juste |
| Film devant le décor (Z plus grand), sans clé | **en premier** | coupure à 0 : le défaut demeure pour toute la vue |
| Film sans clé et sprites opaques à clé `Foreground` | avant ces sprites | le défaut demeure pour ces sprites |

Le tri suit le Z du monde, pas la distance à la caméra : avec une caméra tournée, un film derrière le décor peut aussi sortir en premier. Ne pas dépasser le film reste le bon choix, car sinon un film cesserait de couvrir les maillages translucides.

### 3. La place de la file translucide

La file est dessinée à la place du **premier moteur de sprites qui suit le dernier moteur de maillages**. Sans un tel moteur, elle reste où elle est aujourd'hui.

On déplace donc la file, pas les sprites : l'ordre des autres moteurs entre eux ne bouge pas, ce que promet déjà l'ADR-0163. Un moteur de rendu ajouté par une vue entre les maillages et les sprites passe maintenant avant la file translucide. S'il est opaque, il ne la recouvre plus ; c'est la règle générale. Un moteur ajouté après les sprites reste après la file.

*Rejeté :* avancer les sprites opaques jusqu'aux maillages. Un moteur ajouté entre les deux, qui n'écrit pas la profondeur, serait alors dessiné par-dessus les sprites qu'il doit laisser devant.

### 4. Le code

- `SpriteRendererComponent` : `FillVertices` calcule la coupure pendant sa boucle et la garde avec `_filledEntryCount`. Deux méthodes internes dessinent un intervalle de la file : l'une avant la file translucide, elle garde la file et rend l'indice atteint ; l'autre à partir de cet indice, puis elle vide la file. L'indice est rendu et non mémorisé : une exception entre les deux ne laisse aucun indice périmé pour l'image suivante. La file des sprites, elle, n'est alors pas vidée (`ClearMeshSubmissions` ne la touche pas), comme aujourd'hui quand un moteur de maillages lève une exception ; ce plan n'y change rien.
- `DefaultViewPipeline.FlushRenderers` : la file translucide est dessinée au rang trouvé en § 3. Si elle est vide, ou si `SpriteRendererComponent.Pass` n'est pas `All`, les sprites sont vidés en une fois, comme aujourd'hui.
- `drawBeforeMeshTransparency` reste appelé juste après le dernier moteur de maillages : la grille au sol de l'éditeur garde sa place par rapport aux sprites.

Le test de type sur `SpriteRendererComponent` suit l'usage de ce fichier, qui reconnaît déjà les moteurs de maillages par leur type. Une interface publique de « phase opaque » n'aurait qu'un seul usage.

### 5. L'autre option : un tri commun (option B)

Sprites mélangés et maillages translucides dans une seule liste, du plus loin au plus proche.

| | A. Opaque d'abord (retenue) | B. Tri commun |
|---|---|---|
| Défaut signalé | corrigé | corrigé, car B contient A |
| Maillage translucide devant un sprite mélangé | le sprite passe par-dessus | juste |
| Ordre des sprites entre eux | inchangé | à redéfinir : clé de tri, `draw_order` et Z n'ont pas d'équivalent en profondeur de vue |
| Images 2D existantes | inchangées | peuvent changer |
| Changements d'état | un aller-retour au plus | un par alternance entre sprite et maillage |
| Taille | deux fichiers | la file translucide, le moteur de sprites et leurs règles de tri |

**Recommandation : A, comme première étape.** Elle applique la règle « l'opaque d'abord », sans toucher à l'ordre des sprites. Elle n'est pas l'équivalent complet d'Unity et de Godot, qui font B. B est la suite naturelle, limitée aux sprites `translucent` sans clé de tri, qui sont déjà triés du plus loin au plus proche. Elle mérite son propre plan (question O1).

## Réponses aux points demandés

### 1. Les sprites aujourd'hui

Voir le tableau de `proposal.md`. Oui, ils se dessinent déjà en deux fois (`EntryPass`), mais la frontière de l'ADR-0333 ne garde pas l'ordre entre sprites : elle est remplacée ici par une coupure.

### 2. Le plus petit changement

L'option A ci-dessus : deux fichiers du runtime.

### 3. Ce qui se trouve autour

| Élément | Place | Effet du changement |
|---|---|---|
| Image derrière la vue, ciel | avant tout | aucun |
| Couche d'arrière-plan des effets (`BackgroundMeshPass`) | avant les maillages | aucun ; sa partie translucide a sa propre file |
| Blocs statiques des cartes de tuiles | pendant `World.Draw` | aucun, déjà juste |
| Particules, faisceaux, traînées (même moteur) | après les sprites | aucun ; toujours après tout maillage translucide |
| Lignes 3D | après les particules | aucun |
| Reflets d'objectif | après la scène | aucun : la mesure de profondeur se fait au même rang, et la file translucide n'écrit en général pas la profondeur |
| Maillage translucide qui écrit la profondeur (`NearestLayer`, ADR-0316 ; matériau `Default`) | file translucide | corrigé aussi : le sprite placé derrière est maintenant dessiné avant, au lieu d'être rejeté |
| Voiles, couche 2D, interface, effets plein écran | après la scène | aucun |
| `LinearHdr` : SSAO, bloom, courbe de tons, FXAA | sur la scène finie | aucun changement d'ordre ; ils lisent l'image corrigée |
| Pré-passe de profondeur | dans les maillages statiques | aucun ; ni sprite ni maillage translucide n'y entre |
| Deux résolutions (ADR-0333) | sprites opaques composés avant la 3D | aucun, déjà juste : `Pass` vaut `Blended` et rien n'est coupé |
| Moteur ajouté par une vue (ADR-0163) | sa place dans la liste | § 3 ci-dessus |
| Vues et aperçus de l'éditeur (`OverlayViewPipeline`) | même `FlushRenderers` | même correction ; grille et poignées inchangées |
| Vues de débogage (`HideTransparent`) | la file se vide sans dessiner | les sprites restent complets |

### 4. Les images existantes

Relevé du 2026-12-29 : recherche des fichiers `.world`, `.entity` et `.prefab` de `Projects/` qui contiennent à la fois un sprite et un maillage ou des particules, et des démos qui créent les deux.

- **Projets** : `BufferedResolutionSample/LayeredWorld`, `OrientedSpriteSample/OrientedWorld` et `DistantWorld`, `PerspectiveCameraSample/CameraWorld`, `VideoCameraTrackSample/CameraTrackWorld`. Leur seul maillage est une boîte au matériau `Opaque`. `SpriteCutsceneSample/LiveWorld` n'a que des particules. Aucune image ne change.
- **Démos** : `ColorPipelineDemo` a un sprite gris et deux sphères de verre, sans recouvrement d'après leurs positions. `TextureFlipbookBoneAttachmentDemo` a un sprite et un modèle sans matériau `BLEND`. Aucun changement attendu ; les deux sont comparées par capture en tâche 2.1.
- **Tests** : aucun test trouvé ne dessine un sprite et un maillage translucide dans la même vue. `PerLayerResolutionGpuTests` couvre `LayeredIntegerFit` et doit rester vert sans modification.

**Aucun réglage de compatibilité.** L'ordre actuel ne sert à aucun contenu trouvé, contredit les trois moteurs cités, et un réglage garderait deux ordres à tester. Un jeu qui voulait voir le sprite devant met le sprite devant.

### 5. Le coût

- **Appels de dessin** : les mêmes. Chaque sprite a déjà le sien.
- **États** : dans une vue qui a des maillages translucides, une deuxième entrée dans la boucle des sprites : quatre états du périphérique sauvés et reposés, un tampon de sommets, les constantes de l'effet. Rien dans les autres vues.
- **Processeur** : une comparaison de plus par sprite dans une boucle qui existe déjà. Un seul tri et un seul envoi de sommets.
- **Carte graphique** : un maillage translucide caché par un sprite opaque est maintenant rejeté par la profondeur au lieu d'être calculé puis recouvert.
- **Allocations** : aucune.

### 6. La branche `feat/effect-captures`

Lue à `c30bc3001`, sans y toucher. Relue le 2026-12-31 après sa fusion dans cette branche (`9e2c23d70`) : les points ci-dessous tiennent toujours.

- **Quand** : `SceneCaptureService.Serve` prend les images au début de `RenderPipeline.Render`, avant toute vue. Une image ne lit donc jamais une vue à moitié dessinée, et le nouvel ordre ne change pas ce moment.
- **Comment** : `SceneCapturePass` appelle `DefaultViewPipeline.FlushRenderers` avec les moteurs statiques, à squelette, de sprites et de particules. Elle reçoit l'ordre corrigé sans code. C'est voulu : une image doit montrer la même chose que la vue.
- **Fond transparent** : la couverture est mesurée en dessinant sur du noir puis sur du blanc. Elle ne dépend pas de l'ordre.
- **Images de la vue et post-traitement** (`add-view-captures-and-post-process`, plan) : ils lisent la scène finie. Aucun effet.
- **`surface: opaque`** des maillages d'effet : ils passent avec les maillages opaques, donc avant les sprites. Aucun effet.
- **Conflit de texte** : cette branche échange la liste des sprites (`SwapAsideSubmissions`) et remet `_filledEntryCount` à -1. La coupure est gardée avec ce compteur, donc recalculée au même moment. Les deux pages de rendu et l'index des ADR sont aussi modifiés des deux côtés.

Ce changement se code donc après l'arrivée de `feat/effect-captures` sur `main`, sur une base à jour.

## Tests prévus

Sur un vrai périphérique graphique (`GpuFact`, collection `GpuDeviceCollection`), avec `DefaultViewPipeline.FlushRenderers`, le vrai moteur de maillages et le vrai moteur de sprites, couleurs prédites puis relues :

| Maillage translucide | Sprite opaque | Sprite découpé | Sprite mélangé (`translucent`) |
|---|---|---|---|
| devant | mélangé par-dessus le sprite | mélangé par-dessus les texels gardés et par-dessus le fond dans les trous | le sprite passe par-dessus (limite, O1) |
| derrière | caché | vu par les trous seulement | vu à travers le sprite |

Et aussi :

- maillage statique et maillage à squelette ; mélange alpha et additif ;
- sprite mélangé sans `translucent`, dernier puis avant un sprite opaque (régression 1) ;
- sprite mélangé à clé de tri avec `translucent: true` : il écrit la profondeur, le drapeau est sans effet (limite) ;
- sprite `translucent` sans clé avant un sprite opaque à clé `Foreground`, maillage translucide derrière lui (régression 2) ;
- voile sans profondeur avec un sprite opaque au-dessus ;
- film à ses deux places : trié après les sprites opaques (défaut corrigé) et trié en premier (défaut inchangé), et il couvre les maillages translucides dans les deux cas ;
- moteur ajouté avant et après les sprites ; liste sans moteur de sprites ; sprites placés avant les maillages ;
- un seul test en `LinearHdr` : SSAO et bloom lisent la scène finie, ils n'ont pas de test à eux ; `LayeredIntegerFit` ;
- `OverlayViewPipeline` avec sa grille au sol ;
- une image de `SceneCaptureService` qui contient un sprite opaque et un maillage translucide devant lui ;
- une vue sans maillage translucide : mêmes pixels, un seul vidage des sprites ;
- aucune allocation après la première image.

La coupure elle-même se teste sans carte graphique, sur `FillVertices`.

## Risks / Trade-offs

- [Un sprite mélangé sans `translucent`, trié avant un sprite opaque, cache un maillage translucide placé derrière lui] → documenté ; remède `translucent: true`, sans effet sur un sprite à clé de tri (limite écrite) ; un test fixe chaque comportement.
- [Un sprite `translucent` sans clé, trié avant un sprite opaque à clé, laisse un maillage placé derrière lui se mélanger par-dessus] → documenté ; un test fixe le comportement ; aucun cas trouvé dans le dépôt.
- [Profondeurs égales entre un sprite et un maillage translucide : le maillage gagne maintenant] → documenté ; aucun cas trouvé dans le dépôt.
- [Un sprite opaque trié après un film reste dessiné après la file translucide, donc le défaut y demeure : film au Z plus grand que le décor, ou sprites à clé `Foreground` et plus (tableau du § 2)] → un film couvre déjà les maillages opaques ; pour un film derrière de la 3D, la documentation renvoie au fond de vue.
- [Le dessin des sprites entre les maillages opaques et la file translucide change des états du périphérique] → la file remet déjà les états de chaque source avant de dessiner ; un test compare avec et sans sprites.

## Migration Plan

Aucun fichier à migrer. Retour arrière : annuler le commit de la tâche 1.2.

## Open Questions

Réponses de l'auteur, 2026-12-31 : **O1**, le tri commun n'est pas remis à plus tard, il se fait maintenant, à la suite de ce changement et dans son propre changement ; **O2**, oui. Les questions restent écrites telles qu'elles ont été posées.

- **O1.** Accepter pour l'instant qu'un sprite **mélangé** passe par-dessus un maillage translucide placé devant lui, comme aujourd'hui, et traiter le tri commun dans un plan séparé ? Unity et Godot trient les deux ensemble : l'option A est une première étape avant ce tri, pas l'équivalent complet. *Recommandé : oui.*
- **O2.** Corriger pour tous les jeux, sans réglage pour garder l'ancien ordre ? *Recommandé : oui.*
