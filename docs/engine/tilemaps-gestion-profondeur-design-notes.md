# Gestion de la profondeur des TileMaps : notes de conception

> **Status:** Design only
> **Verified against:** `3488c77ec`
> **Verification:** code
> **Summary:** Proposals for TileMap depth handling that the code does not contain: elevation resolver, sortable objects from object layers, sorting groups, a per-view 2D render queue, and the matching samples.
> **Code:** none yet; the built part is described in [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md)

Ces passages decrivent des elements absents du code (aucun `TileMapDepthResolver`, `SortingGroup2D`, `RenderItem2D` ni `RenderQueue2D` n'existe ; `TileMapDepthSettings.SpawnAsEntity` et `EmitsSortableObjects` ne sont lus par aucun code de rendu). Le contenu est repris tel quel du document principal.

---

## Resolution de l'elevation

Pour les personnages, l'elevation peut venir de plusieurs sources :

```text
- valeur explicite sur l'entity ;
- volume ou zone de la map ;
- object layer TileMap ;
- custom property de tile ou layer ;
- script de gameplay lors d'une transition escalier / pont.
```

Nom possible : `TileMapDepthResolver`.

Responsabilites :

```text
- convertir un SortAnchor monde en cellule TileMap si necessaire ;
- lire les zones de profondeur pertinentes ;
- retourner une elevation et eventuellement une pass/layer conseillee ;
- ne pas gerer la collision a la place du systeme physique.
```

Cette resolution doit etre optionnelle. Une entity hors TileMap ou dans une scene non tilemap doit rester rendable.

---

## Objets sortables issus de la TileMap

Les objets hauts ne doivent pas rester une collection de tiles independantes si un personnage doit passer devant ou derriere eux.

Ils doivent devenir des objets sortables ou des entities.

Exemples :

```text
TreeProp
LampPostProp
ColumnProp
ChestEntity
BridgeEntity
DoorEntity
```

Sources possibles :

```text
- object layer Tiled ;
- object layer CasaEngine ;
- tile avec custom properties indiquant un prefab ;
- layer marque ObjectSource ;
- conversion editor depuis une selection de tiles vers un prop.
```

Exemples de proprietes sur un objet :

```text
entity.prefab = Props/Tree01
depth.renderPass = YSortedWorld
depth.sortingLayer = Props
depth.sortAnchor = 16,48
depth.elevation = 0
depth.localSortOffset = 0
collision.profile = TreeTrunk
```

Le runtime peut alors creer une entity ou un renderable sortable a partir de cet objet.


---

## Objets composes et SortingGroup

Un objet compose ne doit pas etre melange avec le joueur tile par tile.

Exemple d'arbre compose :

```text
Tree01
    tronc gauche
    tronc droite
    feuillage gauche
    feuillage droite
```

Le groupe complet doit avoir un seul `SortAnchor`, generalement la base du tronc.

Nom possible : `SortingGroup2D`.

Responsabilites :

```text
- fournir une cle de tri externe unique ;
- conserver un ordre interne stable ;
- contenir plusieurs sprites ou sous-renderables ;
- permettre des parties foreground separees si necessaire.
```

Deux modeles sont utiles.

### Mode A : objet entier sortable

```text
Tree01
    RenderPass = YSortedWorld
    SortAnchor = base du tronc
    parties internes = tronc + feuillage
```

Simple et suffisant pour beaucoup de props.

### Mode B : objet splitte

```text
Tree01Trunk
    RenderPass = YSortedWorld
    SortAnchor = base du tronc

Tree01Canopy
    RenderPass = Foreground
    toujours devant
```

Plus propre pour les grands arbres, arches, toits et entrees de grotte.

---

---

## Rendu : integration recommandee

Le systeme cible doit collecter les items 2D visibles dans la vue courante, calculer leur `RenderSortKey2D`, puis les dessiner dans l'ordre.

Important : il faut eviter les delegates capturants et allocations par frame dans les chemins `Draw`.

Un `RenderItem2D` ne devrait donc pas etre un simple `Action Draw`. Il devrait plutot contenir une commande de rendu ou une reference vers un renderer existant avec des donnees preparees.

Forme conceptuelle :

```text
RenderItem2D
    SortKey
    Kind
    RendererId ou RenderQueue
    Texture / Buffer / SpriteId / Material selon le type
    WorldMatrix
    SourceRectangle
    Color
```

Le systeme doit rester compatible avec les renderers existants :

```text
SpriteRendererComponent
Renderer2DComponent
ParticleRendererComponent
Line3dRendererComponent
```

Approche recommandee :

```text
1. Les composants produisent des commandes de rendu 2D.
2. Les commandes portent une cle de tri.
3. Une queue 2D par vue trie les commandes.
4. Les commandes sont dispatch vers les renderers existants.
5. Les renderers flushent dans le contexte du RenderFrame courant.
```

Cette approche permet aux personnages et aux TileMaps de participer au meme ordre visuel sans que `TileMapComponent` connaisse les classes de gameplay.

---

## Cas pratiques

### Personnage et arbre

```text
Player
    RenderPass = YSortedWorld
    SortingLayer = Characters
    SortAnchor = pieds

TreeTrunk
    RenderPass = YSortedWorld
    SortingLayer = Props
    SortAnchor = base du tronc
```

Si le `SortCoordinate` du joueur est plus petit que celui de l'arbre, le joueur est dessine avant l'arbre et apparait derriere.

Si le `SortCoordinate` du joueur est plus grand, le joueur est dessine apres l'arbre et apparait devant.

### Feuillage toujours devant

```text
TreeCanopy
    RenderPass = Foreground
    SortingLayer = ForegroundCanopy
```

La canopee ne participe pas au Y-sort avec le joueur. Elle reste devant.

### Pont

```text
BridgeDeck
    RenderPass = YSortedWorld
    Elevation = 1

PlayerUnderBridge
    RenderPass = YSortedWorld
    Elevation = 0

PlayerOnBridge
    RenderPass = YSortedWorld
    Elevation = 1
```

Un joueur au sol ne passe pas devant le pont uniquement parce qu'il est plus bas a l'ecran. Un joueur sur le pont est trie dans la meme elevation que le pont.

### Ombre et personnage

```text
CharacterShadow
    meme SortAnchor que le personnage
    LocalSortOffset = -10

CharacterBody
    meme SortAnchor que le personnage
    LocalSortOffset = 0
```

L'ombre reste juste derriere le corps sans changer la position de l'entity.

---

## Proprietes d'objet non lues par le runtime

Les cles `entity.prefab` et `collision.profile` et la cle de couche `depth.spawnAsEntities` citees dans les exemples ne sont lues par aucun code (seule `depth.spawnAsEntity` l'est, et son resultat n'est pas consomme au rendu).

Exemple d'objet Tiled :

```text
name = tree_01
type = Prop
entity.prefab = Props/Tree01
depth.renderPass = YSortedWorld
depth.sortingLayer = Props
depth.sortAnchorX = 16
depth.sortAnchorY = 48
depth.elevation = 0
collision.profile = TreeTrunk
```

---

## Separation avec collision, navigation et gameplay

La profondeur visuelle ne doit pas piloter directement la collision.

Un meme objet peut avoir :

```text
VisualBounds
    toute la taille visible

SortAnchor
    point de contact visuel avec le sol

CollisionShape
    zone physique reelle

NavigationCost
    information pour pathfinding

InteractionBounds
    zone d'interaction gameplay
```

Exemple arbre :

```text
VisualBounds = tronc + feuillage
SortAnchor = base du tronc
CollisionShape = petit rectangle autour du tronc
InteractionBounds = zone proche du tronc
```

Exemple pont :

```text
VisualElevation = 1
WalkableElevation = 1 sur le tablier
GroundPassageElevation = 0 sous le pont
Collision = depend de l'etat du joueur et de la zone
```

---

---
## Etapes restantes de la migration

### Etape 6 : convertir les object layers en entities ou props sortables (non fait)

Utiliser `TileMapObjectLayerData` et les proprietes `entity.*` / `depth.*` pour creer des entities ou renderables sortables.

Resultat attendu : arbres, coffres, poteaux et ponts peuvent etre places dans l'editeur TileMap et rendus avec les personnages.

**Non construit.** `TileMapDepthSettings.SpawnAsEntity` et `EmitsSortableObjects` sont lus au chargement (`TileMapObjectLayerData`, `TileMapLayerData`) mais aucun code de rendu ne convertit un object layer en entity ou en renderable sortable.

### Etape 7 : gerer elevation et zones speciales

Ajouter une resolution d'elevation optionnelle pour ponts, escaliers et plateformes.

Resultat attendu : un personnage peut passer sous un pont ou dessus sans tricher avec un `z_offset` global.

### Etape 8 : ajouter samples et validations

Creer une scene de test contenant au minimum :

```text
- joueur devant / derriere arbre ;
- canopee foreground ;
- coffre sortable ;
- pont avec deux elevations ;
- deux entities au meme Y pour tester StableId ;
- TileMap ground chunked conservee.
```

---

## Synthese

La gestion moderne de profondeur pour CasaEngine doit etre un systeme de rendu 2D commun, pas une logique cachee dans la TileMap.

Le modele cible est :

```text
TileMap
    fournit layers fixes, chunks, object layers, zones et metadata

Entities
    fournissent SortAnchor, layer, elevation et offsets locaux

DepthResolver
    resout les informations de map utiles aux entities

RenderSortKey2D
    fournit un ordre stable et explicite

RenderQueue2D par vue
    trie TileMap, props, personnages et effets dans le meme espace visuel
```

Avec ce modele, les personnages s'integrent naturellement dans un monde TileMap sans devenir des tiles, sans casser le chunking, et sans multiplier les cas speciaux dans `TileMapComponent`.
