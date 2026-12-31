# Design

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## Context

L'ADR-0571 donne aux sprites translucides et aux maillages translucides d'une vue un seul ordre : `Overlay` en dernier, clé de tri, `draw_order`, profondeur dans la vue, soumission. Les particules restent après, toutes ensemble. Ce document dit comment elles y entrent.

## Goals / Non-Goals

**Buts** : une fumée derrière un objet translucide est couverte par lui ; une fumée devant le couvre ; deux effets se trient l'un contre l'autre ; un effet seul garde son image au pixel près.

**Hors buts** : un tri particule par particule contre les autres objets ; une image juste quand un objet traverse un effet.

## Decisions

### 1. L'objet trié est le composant

**Ce que font les moteurs.**

- Unity : le module `Renderer` a `Sorting Layer`, `Order in Layer` et `Sorting Fudge`, qui « only affects Particle Systems as a whole » ([Renderer module](https://docs.unity3d.com/6000.2/Documentation/Manual/PartSysRendererModule.html)). L'ordre des particules se règle à part, par `sortMode` ([ParticleSystemSortMode](https://docs.unity3d.com/ScriptReference/ParticleSystemSortMode.html)).
- Unreal : `NiagaraComponent` a la priorité et la distance de tri de tout objet translucide ([NiagaraComponent](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/NiagaraComponent?application_version=5.5)). Dans un système, les émetteurs se dessinent dans l'ordre de leur ajout, et `Sort Order Hint` l'affine ([SortOrderHint](https://docs.unrealengine.com/4.27/en-US/API/Plugins/Niagara/UNiagaraRendererProperties/SortOrderHint/index.html)).
- Godot : `GPUParticles3D` est un nœud trié comme les autres, par le centre de sa boîte ou par sa position ([VisualInstance3D](https://docs.godotengine.org/en/latest/classes/class_visualinstance3d.html)).

**Décision.** Un objet trié est un `ParticleSystemComponent` avec tous ses émetteurs, un `EffectTrailComponent` ou un `EffectBeamComponent`. C'est le modèle d'Unreal : un système, plusieurs émetteurs, un seul rang.

**Écarté : un objet par émetteur** (le modèle d'Unity, où un émetteur est un système). Un feu et sa fumée pourraient alors s'échanger d'une image à l'autre, et l'auteur a demandé « un effet entier trié comme un seul objet ».

**Un effet visuel composé** (`.vfx`) a un composant par élément. Chacun garde son rang, comme ses maillages aujourd'hui (P1). Son `draw_order` est donné à ses particules, traînées et faisceaux (§ 2).

### 2. Le rang d'un effet

Mêmes critères et même ordre que l'ADR-0571 : clé par défaut, `draw_order`, profondeur dans la vue, soumission. À valeurs égales : maillage, puis sprite, puis effet. C'est l'ordre d'aujourd'hui, mais seulement à profondeur exactement égale : une étincelle au Z d'un sprite, vue de face, garde son image. Une traînée près d'un modèle translucide suit la distance et peut passer derrière lui ; près d'un modèle opaque, rien ne change.

**Le point mesuré** est le centre de la boîte des positions dessinées dans cette vue : particules et rubans du système, segments de la traînée, milieu du faisceau. C'est la règle des maillages du moteur (centre du sous-maillage) et celle d'Unreal, « rendered from back-to-front based on their bounds origin » ([TranslucencySortPriority](https://docs.unrealengine.com/4.26/en-US/API/Runtime/Foliage/UFoliageType/TranslucencySortPriority/index.html)). La boîte se calcule en parcourant les paquets, déjà lus à la soumission.

**Écarté : la position du composant.** Godot la conseille quand on veut maîtriser l'ordre à la main. Elle est fausse pour un émetteur qui avance en laissant sa fumée derrière lui. Ici la maîtrise à la main est `draw_order` (P2).

**Limite.** Le centre bouge avec les naissances et les morts. Un effet à la même distance qu'un autre objet translucide peut s'échanger avec lui d'une image à l'autre, donc clignoter. Le cas courant est une aura autour d'un personnage **translucide** (fondu, fantôme) : chaque sous-maillage a son centre, et l'aura peut passer entre deux d'entre eux. Autour d'un personnage opaque, il n'y a rien à craindre : la profondeur cache les particules situées derrière lui.

**Remède : `draw_order`**, aux deux endroits où un effet se crée (P2) :

- sur `ParticleSystemComponent`, pour un système posé dans un monde ;
- à la racine d'un `.vfx`, pour ses particules, ses traînées et ses faisceaux. `VisualEffectRuntime` le donne à chaque composant qu'il crée.

Une aura de `draw_order` 1 passe toujours devant le personnage, comme aujourd'hui ; à -1, toujours derrière.

**Écarté : une priorité par élément** d'un `.vfx`. Une seule par effet suffit au remède et laisse les éléments entre eux à la distance. Elle pourra s'ajouter sans changer celle de l'effet.

**Limite.** Deux éléments de particules d'un même `.vfx` n'ont donc aucun réglage pour s'ordonner entre eux : `draw_order` vaut pour tout l'effet, et leurs files ne débordent plus de leur système (§ 3). Seule la distance décide. Remède : réunir les deux émetteurs dans un seul `.particle`, où `RenderQueue` et `Layer` les ordonnent.

Un centre non fini : l'effet passe **en premier** parmi les objets de même `draw_order`, comme un sprite translucide (`CompareTo` place `NaN` avant tout nombre). Il ne casse pas le tri. Un maillage dans ce cas n'est pas dessiné (ADR-0163) ; un effet l'est, pour ne pas perdre tout un système à cause d'une seule particule.

### 3. À l'intérieur d'un effet, rien ne change

Les paquets d'un effet se trient par le même comparateur qu'aujourd'hui : `RenderQueue`, `Layer`, distance si elle est demandée, soumission. Un effet seul dans une vue garde son image au pixel près.

**Ce qui change entre deux effets** : `RenderQueue` et `Layer` ne les classent plus. Un émetteur en file 3100 passait devant tout émetteur en file 3000 de la vue, même plus proche. Il passe maintenant devant ceux de son système seulement. `draw_order` sur le composant remplace cet usage (P3).

Deux nuages qui se pénètrent ne s'entrelacent plus particule par particule : l'un passe entièrement devant l'autre. C'est la règle des trois moteurs.

### 4. Où l'effet est dessiné

- `ParticleRendererComponent` garde une liste de groupes : premier paquet, nombre, `draw_order`, centre, soumission. Les composants du moteur ouvrent un groupe avant leurs appels et le ferment après, par deux méthodes internes : une traînée soumet un paquet par segment, par `SubmitExplicitQuad`, donc une surcharge de `Submit` ne suffit pas. Un appel hors d'un groupe ouvert est un groupe à lui seul. Un groupe vide n'est pas gardé.
- Avant l'ordre commun, il trie les paquets de chaque groupe, écrit une seule fois les sommets de la vue, et inscrit ses groupes dans `ViewTransparentQueue`, qui a déjà deux sources (maillages statiques, maillages à squelette). La fusion avec les sprites écrite pour l'ADR-0571 n'a donc toujours que deux listes.
- Dessiner un groupe, c'est dessiner une plage de paquets : `DrawPackets` reçoit un début et une fin.
- **Les sommets vont sur la carte une fois par vue.** Aujourd'hui, chaque appel passe par `DrawUserIndexedPrimitives` avec `quadCount * 4` sommets, ceux de toute la vue, et les renvoie. Avec 50 systèmes de 100 particules séparés par des maillages, ce serait 50 envois de 20 000 sommets. Le changement les écrit dans un `DynamicVertexBuffer`, rempli une fois par vue (`SetDataOptions.Discard`) et agrandi au besoin, comme la file des sprites. Les indices d'un quad ne dépendent que de son rang : un `IndexBuffer` fixe, agrandi au besoin, suffit. Une plage se dessine par `DrawIndexedPrimitives`, avec un premier indice et un nombre. Le tampon est rebranché à chaque plage dessinée après un maillage ou un sprite.
- Deux groupes voisins de même état se dessinent en un appel, comme aujourd'hui, quand rien ne s'est glissé entre eux.
- **Les groupes plus proches que tout le reste** sont dessinés à la place actuelle des particules, après le dernier sprite (§ 5).
- Une liste de renderers sans maillage ou sans sprite dessine les groupes à la place actuelle, triés entre eux.

**API publique.** Les deux `Submit` publics gardent leur signature. Un appel est un groupe, à `draw_order` 0, au centre de ses paquets. Un jeu qui soumet un paquet par appel a donc un objet par paquet : même image s'ils sont triés par distance ; sinon il soumet sa liste en un appel. À écrire dans la page des particules.

### 5. Les films et les voiles

Un film ignore la profondeur et couvre ce qui est dessiné avant lui (ADR-0571, § 5 de son plan). Une fumée devant un film se voit aujourd'hui, car elle est dessinée après. L'inscrire dans la suite commune la ferait disparaître sous le film. C'est pourquoi les effets plus proches que tous les objets translucides de la suite commune restent à leur place actuelle : dans un monde avec un film et sans autre objet translucide, l'image ne change pas.

**Limite.** Avec un film **et** un objet translucide plus proche que la fumée, la fumée est dessinée avant cet objet, donc avant le film, qui la couvre. Un maillage translucide a déjà ce sort. La suite « film qui teste et écrit la profondeur » lève les deux ; elle est à faire après, et ce plan ne la contourne pas.

La même règle vaut pour un voile, qui ignore aussi la profondeur, et pour les sprites opaques à clé triés après la suite commune.

### 6. Voisins

- **Deux résolutions** (`LayeredIntegerFit`) : les particules et les sprites mélangés sont déjà dessinés à la résolution native (`LayeredViewPipeline.cs:161`). L'ordre commun s'y applique sans changement.
- **`HideParticles` et `HideTransparent`** (outils de débogage) cachent chacun leur genre : `HideTransparent` ne doit pas cacher les effets.
- **Image capturée par un effet** (ADR-0568) : `SwapAsideSubmissions` échange aussi la liste des groupes.
- **Émetteur qui écrit la profondeur** (`DepthWrite`) ou qui l'ignore (`DepthTest` faux) : même rang que les autres. Il ne passe plus devant un objet translucide plus proche que lui.
- **Lignes 3D et halos** : après, comme aujourd'hui.

### 7. Ce qui change dans les images

| Contenu | Attendu |
|---|---|
| Un seul système, aucun autre objet translucide | identique au pixel près |
| Système derrière un sprite mélangé ou un maillage translucide | **change** : il est couvert par lui (le but) |
| Effet composé : particules et maillage translucide d'un même `.vfx` | **peut changer** : les particules passent aujourd'hui après tous les maillages ; la distance décidera, et une étincelle pourra passer derrière l'éclat de son effet. `draw_order` 1 sur l'effet rend l'image d'aujourd'hui. Neuf fichiers à comparer : `impact_sparks` (démos), et dans `SkinnedAnimationSample` `AnchorAxesHdr`, `AnchorDraws`, `AnchorPath`, `AttachPointSpark`, `CameraFrame`, `HandSparkPreview`, `MeshMotion` et `RenderClockImpact`. Aucun de leurs maillages n'est déclaré opaque |
| Effet devant un sprite `translucent` à clé de tri | **change** : la clé se compare avant tout le reste, et un `DepthSortable2DComponent` par défaut a la couche 300 quand un effet a la clé par défaut. Le sprite couvre toute fumée, même plus proche ; aujourd'hui la fumée est devant. `draw_order` n'y peut rien. Remède : retirer `translucent` ou donner au sprite la clé par défaut. Limite écrite ; la clé de tri d'un effet est dans les suites |
| Effet sans test de profondeur | **peut changer** : un objet translucide plus proche passe par-dessus |
| Deux systèmes de files ou de couches différentes | **peut changer** : le plus proche passe devant |
| Deux systèmes `None` (le `sort_mode` par défaut), de même file et de même couche | **peut changer**, le cas le plus courant : ils se dessinaient dans l'ordre de soumission, ils se dessinent du plus loin au plus proche. C'est le cas de `RenderClockImpact` (poussières d'une particule, à 4,85 et 4,91 de la caméra) et de `ParticleContacts` |
| Deux systèmes qui se pénètrent, triés par distance | **change** : ils ne s'entrelacent plus |
| `SpriteCutsceneSample/LiveWorld` | à comparer : `Sparks` et `Marker` au même Z |
| `ParticleSystemDemo` (files 3000, 3050 et 3100), `EffectAssetDemo` (3100 et 3200) | à comparer à l'œil, sous leur caméra |
| `FireLoop_Minimal`, `SparkBurst_Additive`, les deux `BillboardPivot*` | file ou couche non par défaut : relever où ils sont joués, puis comparer |

### 8. Coût

- Tri : par insertion dans chaque groupe au lieu de toute la vue. Le pire cas baisse.
- Envoi des sommets : une fois par vue, au lieu d'une fois par appel (§ 4).
- Appels de dessin : deux effets de même texture séparés par un autre objet font deux appels au lieu d'un. À mesurer : 50 systèmes de 100 particules, avec et sans 50 maillages translucides alternés, avant et après, en temps processeur et en appels. Le banc de l'ADR-0571 (`tasks.md` de son changement, 1.5) sert de modèle.
- Allocations : aucune par image une fois les listes à leur taille.

## Risks / Trade-offs

- **Une aura autour d'un personnage translucide clignote** → `draw_order` sur le système ou sur l'effet (§ 2), avec un test sur un modèle translucide animé.
- **Un jeu qui classe ses effets par `RenderQueue`** voit leur ordre changer → écrit dans les pages et l'ADR ; remède `draw_order` (P2 et P3).
- **Un grand effet qui entoure un objet** (pluie, brouillard) est entièrement devant ou derrière lui → limite des trois moteurs ; remède : deux systèmes, ou `draw_order`.
- **L'état du matériel entre deux sources** : `DrawPackets` règle ses états et les rend à la fin ; un groupe dessiné entre deux maillages oblige la source suivante à remettre les siens, ce que `ResetTransparentState` fait déjà → test avec les trois genres alternés.

## Open Questions

Aucune. L'auteur a répondu le 2026-12-31, comme recommandé :

- **P1, oui.** Un effet simple est trié comme un seul objet ; un effet composé (`.vfx`) est trié élément par élément. Le trier en bloc demanderait un regroupement de tri, comme le `Sorting Group` d'Unity, qui vaudrait aussi pour les entités : ce serait un autre changement. Une étincelle peut donc passer derrière l'éclat translucide de son propre effet ; `draw_order` 1 sur l'effet la remet devant.
- **P2, oui.** L'ordre peut être forcé dans l'éditeur par `draw_order`, sur `ParticleSystemComponent` et sur un `.vfx`. Celui d'un `.vfx` vaut pour ses particules, traînées et faisceaux, pas pour ses maillages.
- **P3, oui.** L'ordre interne d'un effet ne déborde pas sur les autres objets : `RenderQueue` et `Layer` d'un émetteur ne valent plus que dans son système.
