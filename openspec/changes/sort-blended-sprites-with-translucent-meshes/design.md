# Design

## Context

Les faits sont dans `proposal.md`. Vocabulaire : une entrée **T** est une entrée de sprite `translucent` qui teste la profondeur ; la **coupure** est celle de l'ADR-0570, juste après la dernière entrée opaque qui précède la première entrée sans profondeur.

## Goals / Non-Goals

**Goals**

- Un sprite mélangé et un maillage translucide se recouvrent selon leur distance, comme dans Unity et Godot.
- L'ordre explicite du jeu (clé, `draw_order`) passe avant la distance, comme dans les trois moteurs.
- L'ordre entre une entrée T et une entrée qui n'est pas T ne change pas. Une scène 2D garde son image, sauf les cas du § 7.
- Aucune allocation, aucun appel de dessin de plus.

**Non-Goals**

- Trier juste deux objets qui se traversent. Aucun des trois moteurs ne le fait sans découper l'objet.

## Decisions

### 1. Comment font les moteurs modernes

Pages officielles consultées le 2026-12-31 : par extraits pour le plan, puis ouvertes lors de sa relecture. Ce qui est déduit est marqué « déduction ».

| | Sprite et maillage translucides | Priorité avant la distance | Point qui sert à la distance |
|---|---|---|---|
| Unity | même file `Transparent` (déduction : la page parle des « 2D Renderers », pas des maillages) | `Sorting Layer`, `Order in Layer`, puis file du matériau, puis distance ([2D renderer sorting](https://docs.unity3d.com/6000.2/Documentation/Manual/2d-renderer-sorting.html)) | `Sprite Sort Point`, « By default, a Sprite's Sort Point is set to its Center », ou pivot ([2D Sorting](https://docs.unity3d.com/2020.2/Documentation/Manual/2DSorting.html)) |
| Godot | même file, si `alpha_cut` est désactivé, ce qui est le défaut ([SpriteBase3D](https://docs.godotengine.org/en/stable/classes/class_spritebase3d.html)) | `render_priority`, « only applies to sorting of transparent objects » | origine du nœud, décalable par `sorting_offset` ([3D rendering limitations](https://docs.godotengine.org/en/stable/tutorials/3d/3d_rendering_limitations.html)) |
| Unreal | même passe, seulement si le matériau du sprite est translucide | `Translucency Sort Priority`, puis « back-to-front based on their bounds origin » ([PaperSpriteComponent](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/PaperSpriteComponent?application_version=5.2)) | origine des limites |

**Unreal, en détail.** « The default Material on Sprites and Flipbooks is Unlit Masked » ([Paper 2D Sprites](https://dev.epicgames.com/documentation/en-us/unreal-engine/paper-2d-sprites?application_version=4.27)) : un sprite y est découpé par défaut, il écrit la profondeur et n'est pas trié. Une version translucide existe ([Paper 2D Sprite Material](https://dev.epicgames.com/documentation/en-us/unreal-engine/paper-2d-sprite-material-in-unreal-engine)). C'est le modèle de CasaEngine : `Opaque` découpé par défaut, mélangé sur demande.

**Un écart avec Unity.** Avec une caméra en perspective, Unity mesure la distance directe entre la caméra et l'objet ; avec une caméra orthographique, la distance le long du regard. CasaEngine mesure toujours la profondeur le long du regard, comme il le fait déjà pour les maillages translucides (ADR-0160). Les deux mesures peuvent classer différemment deux objets quand l'un est plus écarté du centre de l'image que l'autre ; l'écart croît avec l'angle de vue. On garde la règle des maillages : une seule mesure pour tout l'ordre commun.

### 2. L'ordre commun

Deux objets de l'ordre commun se comparent ainsi, premier critère qui les sépare :

1. **File `Overlay`** d'un maillage : en dernier.
2. **Clé de tri**, la plus petite d'abord. Un maillage et un sprite sans clé ont la clé par défaut.
3. **`draw_order`**, le plus petit d'abord. Un maillage et un sprite à clé ont 0.
4. **Profondeur dans la vue**, le plus loin d'abord.
5. **À égalité** : le maillage avant le sprite, comme aujourd'hui.
6. **Entre objets de même nature** : ordre de soumission, puis les critères actuels des maillages.

**La file des sprites entière suit une seule suite de critères**, pas seulement la plage commune. Aujourd'hui, deux entrées se comparent par la clé seule dès que l'une des deux en a une. Un sprite à clé égale au défaut est alors « égal » à un sprite opaque sans clé et à un sprite `translucent` sans clé, qui ne sont pas égaux entre eux : le tri n'a pas de réponse fixe. Transmettre `translucent` aux sprites à clé ajouterait de tels cas. Pour **toute** entrée, dans cet ordre :

1. la clé de tri, celle par défaut si l'entrée n'en a pas ;
2. à clé égale, une entrée `translucent` après les autres ;
3. entre deux entrées `translucent` : `draw_order` croissant, puis la plus loin dans la vue d'abord ;
4. entre deux autres entrées : Z du monde décroissant, puis `draw_order` croissant ;
5. le rang de soumission.

Les nombres sont comparés par `CompareTo` : une position non finie a une place fixe au lieu de casser le tri. La suite est un ordre total dans une image donnée : le résultat ne dépend plus du tri instable de `List<T>.Sort`. Entre deux entrées sans clé, ou de clés différentes, elle donne l'ordre actuel, sauf entre deux entrées `translucent`.

D'une image à l'autre, le dernier critère peut changer : le rang de soumission vient de l'index spatial du monde (voir les risques).

| Réglage | Devient |
|---|---|
| Clé de tri | Inchangée entre sprites. Face aux maillages, elle joue le rôle du `Sorting Layer` d'Unity : une clé plus grande que le défaut met le sprite devant tout maillage translucide, une plus petite derrière. Un `DepthSortable2DComponent` par défaut est devant (`SortingLayer` 300). |
| `draw_order` | Pour une entrée T : une priorité, avant la distance. Pour les autres : inchangé, il ne sépare que des Z égaux. |
| Z du monde | N'est plus lu pour une entrée T. Reste le critère des autres entrées sans clé. |

**La profondeur d'un sprite** est le Z, dans l'espace de la vue, du centre de son rectangle : la mesure déjà faite pour un sous-maillage, et le défaut d'Unity. Le centre est pris sur la matrice réellement dessinée, y compris pour un sprite qui fait face à la caméra. Elle est calculée une fois par entrée T, au tri, qui se fait déjà à chaque vue.

**Pourquoi `draw_order` avant la distance.** Vus de biais, deux sprites du même plan n'ont pas la même profondeur. Si `draw_order` passait après la distance, il cesserait de les ordonner, alors que l'ADR-0131 l'a créé pour cela. Les trois moteurs mettent aussi la priorité avant la distance.

### 3. Une fusion, pas une file de plus

La file des sprites est triée comme aujourd'hui, avec le nouvel ordre entre entrées T. Rien n'y change de place pour les maillages :

1. les entrées avant la coupure sont dessinées (ADR-0570) ;
2. la **plage commune** est la suite d'entrées T qui commence à la coupure et s'arrête à la première entrée qui n'est pas T ;
3. la plage et la file des maillages, triées par le même ordre, sont **fusionnées** : on avance dans les deux et on dessine à chaque fois celle qui vient d'abord, par séries ;
4. les entrées après la plage sont dessinées.

Si la plage est vide, l'ordre est celui de l'ADR-0570.

Pourquoi s'arrêter à la première entrée qui n'est pas T : un film, un voile, une tuile mélangée ou un quad libre doivent rester après les maillages et garder leur place entre sprites. Aller les chercher plus loin réordonnerait une scène 2D.

En deux résolutions (`LayeredIntegerFit`, ADR-0333), les entrées qui écrivent la profondeur sont déjà dessinées ; la passe native les saute. La plage y est donc la suite des entrées T jusqu'à la première entrée sans profondeur.

Écarté :

- **Mettre les sprites dans `ViewTransparentQueue`** : elle perdrait la place des films, des voiles et des clés, qui dépend de toute la file des sprites.
- **Mettre toute entrée mélangée dans l'ordre commun**, tuiles et quads libres compris : ils comptent sur leur place dans la file.

### 4. Les sprites à clé de tri

**Oui, `translucent` leur est transmis ici**, dans son propre commit (tâche 1.2) : il ne dépend ni de Q1 ni de la fusion, et il donne le remède qui manque à l'ADR-0570. Sans cela, un sprite mélangé à clé écrit toujours la profondeur, cache ce qui est dessiné derrière lui, et aucun réglage ne l'évite.

- Effet : il n'écrit plus la profondeur, et il entre dans la plage commune à la place de sa clé.
- L'ordre entre sprites à clé ne change pas : la clé seule décide. À clés égales, l'ordre était laissé au tri ; il devient fixe.
- Un sprite à clé mélangé **sans** le drapeau garde son image : Q1 ne vaut que sans clé.
- En `LayeredIntegerFit`, un sprite `translucent` est dessiné dans la passe native, donc par-dessus les sprites opaques de même profondeur, même de clé plus grande. C'est déjà la règle du drapeau sans clé ; la documentation le dira.

### 5. Les cas laissés par l'option A

| Cas | Après ce changement |
|---|---|
| Maillage translucide devant un sprite mélangé | **Corrigé.** |
| Régression 1 : sprite mélangé sans `translucent`, trié avant un sprite opaque, cache un maillage placé derrière lui | **Corrigée** sans clé si Q1 est acceptée : le sprite passe dans la plage commune et n'écrit plus la profondeur. Avec une clé, le remède est `translucent`, qui a maintenant un effet : le maillage n'est plus caché. S'il reste un sprite opaque de clé plus grande, le cas devient la régression 2. |
| Régression 2 : sprite `translucent` trié avant un sprite opaque à clé plus grande, maillage derrière lui | **Pas corrigée.** Le sprite est avant la coupure ; le maillage se mélange encore par-dessus. Le corriger demanderait de dessiner l'opaque à clé avant le sprite, donc de casser l'ordre 2D quand ils sont au même Z. Remède : donner au sprite une clé plus grande que l'opaque, avec `translucent`. En `LayeredIntegerFit`, le cas est corrigé. |
| Film trié avant des sprites opaques : ils restent après les maillages translucides et les couvrent | **Pas corrigé.** Le film ignore la profondeur : tout ce qui le suit doit rester après lui. |
| Sprites `translucent` après un film | Pas de tri avec les maillages : le film les sépare. Même image qu'aujourd'hui. |

Pour les films, le remède moderne n'est pas dans le tri. Un film est une image opaque. Le dessiner comme un sprite opaque qui teste et écrit la profondeur supprimerait les deux cas, mais change la règle de l'ADR-0130. C'est une suite, pas ce changement. Pour un film derrière de la 3D, `view_background` existe déjà.

### 6. Particules, faisceaux et traînées : dehors

**Ce que font les moteurs.** Dans Unity et Unreal, un système de particules est trié **en entier** contre les autres objets translucides ; ses particules se trient entre elles à l'intérieur.

- Unity : le module `Renderer` a `Sorting Layer`, `Order in Layer` et `Sorting Fudge`, qui « only affects Particle Systems as a whole » ([Renderer module](https://docs.unity3d.com/6000.2/Documentation/Manual/PartSysRendererModule.html)). Une traînée a les deux premiers ([Trail Renderer](https://docs.unity3d.com/Manual/class-TrailRenderer.html)).
- Unreal : `NiagaraComponent` a la même priorité et la même distance que les autres objets translucides ([NiagaraComponent](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/NiagaraComponent?application_version=5.5)) ; le tri des particules se règle dans l'émetteur ([Niagara Renderers](https://dev.epicgames.com/documentation/en-us/unreal-engine/niagara-renderers?application_version=4.27)).
- Godot : `GPUParticles3D` a un `draw_order` entre ses particules ([GPUParticles3D](https://docs.godotengine.org/en/stable/classes/class_gpuparticles3d.html)) ; le nœud suivrait la règle des objets transparents (déduction : la page ne le dit pas).

**Dans CasaEngine**, `ParticleRendererComponent` reçoit un paquet **par particule**, sans lien avec son émetteur, et trie tous les paquets de la vue ensemble : file, couche, distance (`ParticleRenderPacketSorter.Compare`). Les faisceaux et les traînées y soumettent aussi leurs paquets.

**Décision : dehors.** Les faire entrer demande de grouper les paquets par système, donc de changer l'ordre entre particules de deux émetteurs, et de dire ce que devient leur `RenderQueue`. C'est un autre système, avec ses propres images à vérifier. En attendant, elles passent après tout translucide, comme aujourd'hui. L'équivalent complet demande cette suite (Q3). Q1 la rend nécessaire, et non facultative : tant qu'elle n'est pas faite, une fumée derrière un sprite mélangé s'affiche devant lui (§ 7).

### 7. Ce qui change à l'image

**Dans le dépôt**, relevé du 2026-12-31 sur les fichiers suivis (`.world`, `.entity`, `.cutscene`, `.uiscreen`, code des démos) : aucun `translucent: true`. Des sprites sans clé mélangés, donc touchés par Q1, existent dans deux mondes (leur fichier) et dans quatre autres (l'action de cinématique `ShowSprite`, qui pose un `blend_mode`). Aucun de ces mondes n'a de maillage translucide.

| Contenu | Effet attendu |
|---|---|
| `SpriteDrawOrderSample/DrawOrderWorld` : trois disques `AlphaBlend`, même Z, `draw_order` 0, 1, 2 | `draw_order` décide avant et après |
| `PerspectiveCameraSample/CameraWorld` : un fond `AlphaBlend` au Z 0, une boîte opaque au Z 15 | un seul sprite, dessiné après la boîte opaque dans les deux cas ; il n'écrit plus la profondeur, et rien n'est dessiné après lui qui en dépende |
| `SpriteCutsceneSample/SpriteWorld` et `RandomWorld` : lueurs additives et soustractives | tous les sprites sont au Z 0 et mélangés : même ordre entre eux |
| `SpriteCutsceneSample/LiveWorld` : `Marker`, soustractif, avec deux sprites opaques au même Z | identique : 24 instants des 480 premières images comparés, 0 pixel différent. `Marker` passe sous la boîte avant sa chute et s'arrête à côté d'elle : ils ne se croisent pas. S'ils se croisaient au même Z, `Marker` serait toujours par-dessus, au lieu de suivre la soumission |
| `VideoSpriteSample` : une lueur additive au Z 0 devant un film au Z 1 | elle est après le film dans les deux cas |
| `BufferedResolutionSample`, `OrientedSpriteSample` | sprites `Opaque` ou sans `blend_mode` |
| `VideoSpriteExitSample`, `VideoCameraTrackSample` | un film, aucun sprite |
| `Layers2dDemo`, `FrozenFrameDemo` | entrées à clé, sans le drapeau |
| `ColorPipelineDemo` | sprite opaque, deux sphères de verre |
| Voiles et fondus des écrans et des cinématiques | sans profondeur, à clé `ScreenEffects` |

Les mondes des cinq premières lignes sont comparés par capture (tâche 2.1). Seule la démo `TranslucentDrawOrderDemo` change, et c'est le but.

**Dans un jeu**, l'image change quand :

- un maillage translucide est devant un sprite mélangé : c'est la correction ;
- la caméra regarde vers les Z croissants ou de biais et que des sprites `translucent` se recouvrent : leur ordre devient juste ;
- des sprites `translucent` ont à la fois des `draw_order` et des distances différents (Q2) ;
- un sprite sans clé a un `blend_mode` sans `translucent` (Q1). Il laisse voir ce qui est plus loin au lieu de le cacher ; **une particule, un faisceau, une traînée ou une ligne 3D placés derrière lui s'affichent devant lui**, car ils sont dessinés après et il n'écrit plus la profondeur qui les cachait ; il passe devant un film même plus proche que lui ; en `LayeredIntegerFit`, il est dessiné à la résolution native, trié avec les maillages translucides, au lieu de la taille virtuelle ;
- un sprite à clé porte déjà `translucent: true`, sans effet jusqu'ici ; les particules et les lignes 3D derrière lui passent aussi devant ;
- un maillage `Overlay` est derrière un sprite `translucent` : il passe devant, comme sa file le demande.

### 8. Le coût

Lu dans le code, puis mesuré le 2026-12-31.

- **Appels de dessin** : les mêmes, un par sprite et un par sous-maillage.
- **Tri** : le tri des sprites existe déjà ; il s'y ajoute une transformation de point par entrée T. La fusion est linéaire.
- **Changements d'état** : une série de sprites repose les états et les constantes de `DrawEntries` et `DrawPass` (quatre états sauvés, posés puis rendus, deux tampons, la matrice de vue et projection). Une série de maillages repart d'un cache d'états vide (`ResetTransparentState`). Il y a au plus `2 × min(S, M) + 1` séries pour S sprites et M maillages : le pire cas est une alternance parfaite. Sans maillage translucide, rien ne change.
- **Mémoire** : un nombre de plus par entrée de sprite. Aucune allocation par image.

**Mesure du temps processeur** de `DefaultViewPipeline.FlushRenderers` (tri, sommets, appels de dessin), avant (`b95e86bec`) et après (`325f32769`) :

| Scène | Avant | Après | Écart |
|---|---|---|---|
| 2 000 sprites opaques | 2,29 ms | 2,38 ms | +4 % |
| 2 000 opaques et 2 000 mélangés | 4,65 ms | 4,72 ms | +2 % |
| 200 mélangés et 200 maillages translucides, séparés en profondeur | 0,69 ms | 0,70 ms | +2 % |
| 200 mélangés et 200 maillages translucides, alternés un à un | 0,44 ms | 1,03 ms | **+133 %** |
| 2 000 opaques, 2 000 mélangés et 200 maillages alternés | 4,84 ms | 5,71 ms | **+18 %** |

- **Lecture.** Les trois premières lignes sont dans le bruit : le premier décile y varie de −2 à 0 %. Les deux dernières sont un vrai surcoût, celui des changements d'état : environ 3 à 4 µs par maillage placé entre deux sprites. Il ne se paie que là où des sprites et des maillages translucides s'intercalent.
- **Méthode.** Même test jetable compilé en Release avec les deux moteurs, cible de rendu du banc de tests, profondeurs mélangées avec la même graine. Six tours, un processus par moteur, ordre inversé à chaque tour, aucun autre test ni replay pendant la mesure. Par processus : 60 images écartées, puis la médiane de 200 ; le tableau donne la médiane des six tours. La soumission et l'attente de la carte graphique sont hors mesure.
- **Suite possible, non faite** : ne poser qu'une fois par vue les constantes que chaque série de sprites repose.

## Tests prévus

Sans carte graphique : ordre entre entrées T (caméra vers les Z décroissants, croissants, de biais ; `draw_order` contre distance ; clés ; égalités), ordre de la file entière sur un mélange des trois familles (opaque sans clé, `translucent` sans clé, à clé égale au défaut) soumis dans plusieurs ordres, position non finie, plage commune (vide, bornée par un film, par une entrée mélangée sans drapeau, par un opaque à clé), fusion (chaque critère du § 2), aucune entrée perdue ni dessinée deux fois.

Sur un vrai périphérique, couleurs prédites puis relues, en statique et à squelette, en alpha et en additif :

- maillage devant, derrière, et entre deux sprites `translucent` ; sprite entre deux maillages ;
- sprite tourné, sprite face à la caméra, caméra de biais ;
- sprite à clé avec `translucent` : devant tout maillage par défaut, derrière avec une clé plus petite ;
- `blend_mode` sans `translucent` (Q1) ; régressions 1 et 2 ; film avant et après ;
- `Overlay` ; `HideTransparent` cache les maillages et garde les sprites ;
- `LinearHdr`, `LayeredIntegerFit`, vue de l'éditeur, image prise par un effet ;
- particule derrière un sprite mélangé : elle s'affiche devant lui (limite jusqu'à la suite de Q3) ;
- aucune allocation après la première image ; nombre d'appels de dessin inchangé.

Les tests de l'ADR-0570 qui fixent « le sprite mélangé passe par-dessus » sont réécrits avec le nouvel attendu, chacun cité dans le commit.

## Risks / Trade-offs

- [Un grand sprite et un maillage qui se traversent restent faux] → limite des trois moteurs ; `draw_order` permet de choisir.
- [L'ordre est fixe dans une image, pas d'une image à l'autre : deux sprites mélangés superposés au même endroit peuvent s'échanger. À égalité, le rang de soumission décide, et il peut changer quand une entité est ajoutée ou retirée (ADR-0574) ; deux sprites du même plan ont maintenant deux profondeurs calculées, qui peuvent différer d'un arrondi quand la caméra tourne] → leur donner des `draw_order` différents ; écrit dans la page des sprites. Pas de seuil de tolérance : il casserait l'ordre total.
- [Un sprite et un maillage presque à la même distance peuvent s'échanger de la même façon] → les écarter, ou donner un `draw_order` au sprite. Le maillage n'a pas encore de priorité à lui ; c'est une suite.
- [Un appel direct à `DrawSprite` mélangé sans le drapeau, ou un quad libre, coupe la plage et rend l'ordre de l'ADR-0570] → documenté ; un test fixe le repli.
- [Beaucoup d'alternances coûtent des états] → mesuré en 1.5 avec 200 sprites et 200 maillages alternés. Si le coût dépasse l'attendu, la tâche s'arrête et le dit.

## Migration Plan

Aucun fichier à migrer. Retour arrière : annuler les commits 1.1 à 1.4, du dernier au premier. 1.2 et 1.3 s'annulent séparément.

## Open Questions

Aucune. L'auteur a répondu « oui » aux trois questions le 2026-12-31, après avoir lu qu'une fumée derrière un sprite mélangé s'affichera devant lui jusqu'à la suite de Q3.

- **Q1.** Un sprite sans clé dont `blend_mode` est `AlphaBlend`, `Additive` ou `Subtractive` doit-il entrer tout seul dans l'ordre commun, sans qu'il faille ajouter `translucent` ? Unity et Godot n'ont pas de deuxième case à cocher. Alors : ce qui est derrière lui se voit à travers lui au lieu de disparaître ; il passe devant un film, même plus proche que lui ; une fumée, un faisceau, une traînée ou une ligne 3D derrière lui s'affiche devant lui, jusqu'à la suite de Q3 pour les trois premiers ; en deux résolutions, il est dessiné à la taille native. *Recommandé : oui.* Sinon, il faut cocher `translucent` sur chacun.
- **Q2.** Pour les sprites translucides, `draw_order` doit-il passer avant la distance ? Alors un sprite de `draw_order` 1 ou plus est devant **tous** les maillages translucides, même les plus proches de la caméra ; un `draw_order` négatif le met derrière tous. *Recommandé : oui*, comme dans les trois moteurs. Sinon, `draw_order` n'ordonne plus deux sprites du même plan dès que la caméra est de biais.
- **Q3.** Laisser les particules, faisceaux et traînées devant tout le reste pour l'instant, et les faire entrer dans le tri commun par un changement séparé, juste après ? L'image est celle d'aujourd'hui, sauf avec Q1 (voir ci-dessus). *Recommandé : oui.*
