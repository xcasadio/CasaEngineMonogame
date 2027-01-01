# Design

## Context

Les faits lus sont dans `proposal.md`. Le besoin, en mots du moteur : des couches d'image qui avancent seules, qui suivent une part du mouvement de la vue, ou qui restent fixes devant elle ; opaques ou mélangées ; placées entre d'autres sprites et des modèles ; dont la vitesse change en jeu et en cutscene.

## Comment font les moteurs modernes

Pages officielles lues le 2027-01-01.

| Choix | Godot | Unity | Unreal |
|---|---|---|---|
| Forme | [Parallax2D](https://docs.godotengine.org/en/stable/classes/class_parallax2d.html), « A node used to create a parallax scrolling background » : un nœud à part, qui agit sur les sprites placés sous lui | pas de composant trouvé dans les pages lues ; les briques sont le [Sprite Renderer](https://docs.unity3d.com/6000.2/Documentation/ScriptReference/SpriteRenderer.html) et un script | pas de composant trouvé dans les pages lues ; les briques sont le sprite et son matériau |
| Part de la vue | `scroll_scale` : « a value of 1 scrolls at the same speed as the camera […] a value of 0 stops the objects completely » | script | matériau ou script |
| Vitesse | `autoscroll` : « Velocity at which the offset scrolls automatically, in pixels per second » | [mainTextureOffset](https://docs.unity3d.com/6000.2/Documentation/ScriptReference/Material-mainTextureOffset.html), dont l'exemple fait défiler la texture avec le temps | [Panner](https://dev.epicgames.com/documentation/en-us/unreal-engine/coordinates-material-expressions-in-unreal-engine) : « can be used to create panning, or moving, textures », `SpeedX` et `SpeedY` |
| Décalage | `scroll_offset` | décalage de texture | entrée `Coordinate` du Panner |
| Répétition | `repeat_size` : « If an axis is set to 0, the Texture2D will not be repeated » ; `repeat_times` à régler quand la vue dépasse l'image | [Tiled](https://docs.unity3d.com/6000.2/Documentation/ScriptReference/SpriteDrawMode.Tiled.html), pour une image en neuf morceaux dont les coins ne se répètent pas, ou [TextureWrapMode.Repeat](https://docs.unity3d.com/6000.2/Documentation/ScriptReference/TextureWrapMode.Repeat.html) | adressage de la [texture](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/Texture2D?application_version=5.2), `address_x` et `address_y` |
| Ordre | place dans la scène et ordre des sprites | [Sorting Layer et Order in Layer, puis la file de rendu, puis la distance à la caméra](https://docs.unity3d.com/6000.2/Documentation/Manual/2d-renderer-sorting.html) | [translucency_sort_priority](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/PaperSpriteComponent?application_version=5.2), puis de l'arrière vers l'avant |
| Plusieurs vues | les textures « can't be in two places at once » : il faut [cloner les nœuds](https://docs.godotengine.org/en/stable/tutorials/2d/2d_parallax.html) par écran | une place par caméra demande un script | idem |
| Éditeur | la [même page](https://docs.godotengine.org/en/stable/tutorials/2d/2d_parallax.html) conseille une extension pour l'aperçu ; nous en déduisons qu'il n'est pas intégré | non cherché | non cherché |
| Secousse | [`offset`](https://docs.godotengine.org/en/stable/classes/class_camera2d.html) de la caméra, « Useful for looking around or camera shake animations » ; il est compris dans la position donnée aux couches ([source](https://github.com/godotengine/godot/blob/4.5-stable/scene/2d/camera_2d.cpp)) : une couche de part 0 ne tremble pas | la secousse « [applies the signal verbatim to the camera’s Transform](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineImpulseListener.html) » ; l'[état de la caméra](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/api/Unity.Cinemachine.CameraState.html) garde à part la position brute et sa correction : le script de la couche choisit | la secousse est ajoutée à la vue finale ([PlayerCameraManager](https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Runtime/Engine/APlayerCameraManager)) ; nous en déduisons qu'une image posée devant la caméra tremble avec le décor |

Le composant proposé reprend les réglages de Godot. Il lève deux de ses limites : la taille de la vue, et une seule vue à la fois.

## Goals / Non-Goals

**Goals :** une couche réglée dans l'inspecteur, sans code de jeu ; la même image à un instant donné, quelles que soient la cadence et la taille de la fenêtre ; chaque vue juste, celle de l'éditeur comprise ; un seul dessin par image, sans allocation ; un sprite sans ce composant identique au bit près.

**Non-Goals :** voir « Hors périmètre » de `proposal.md`.

## Decisions

### 1. Un composant à part, à côté du sprite (ADR-0612 D1, question O1)

`ParallaxLayerComponent` n'a pas d'image. Il agit sur **le sprite statique qui est le composant racine de son entité** : une entité, une image, une couche. L'image, la distance, le mélange, la teinte et l'ordre restent ceux du sprite.

```json
{
  "name": "ParallaxLayerComponent",
  "type": "ParallaxLayerComponent",
  "view_share": { "x": 0.3, "y": 1.0 },
  "scroll_speed": { "x": -12.0, "y": 0.0 },
  "offset": { "x": 0.0, "y": 0.0 },
  "repeat_size": { "x": 512.0, "y": 0.0 }
}
```

| Clé | Défaut | Sens |
|---|---|---|
| `view_share` | (1, 1) | 1 : bouge comme le monde ; 0 : fixe devant la vue ; entre les deux : plus lointain ; au-dessus de 1 : plus proche ; négatif : à contresens |
| `scroll_speed` | (0, 0) | vitesse, en unités du monde par seconde |
| `offset` | (0, 0) | décalage de départ, en unités du monde |
| `repeat_size` | (0, 0) | distance entre deux répétitions, en unités du monde ; 0 ou moins : pas de répétition sur cet axe |

- Les axes sont ceux du sprite : x vers sa droite, y vers son haut, rotation comprise. **Son échelle ne change pas ces quatre valeurs** ; Godot fait de même pour `repeat_size`.
- Avec les valeurs par défaut, le sprite est dessiné comme sans le composant.
- Une valeur non finie est refusée, comme pour `PictureScale`. Les quatre propriétés sont lues, écrites, copiées et montrées ensemble (`[SerializedProperty]`).
- Ajouter, retirer, activer ou désactiver le composant prend effet au dessin suivant, dans l'éditeur aussi, sans recharger le monde. L'entité garde la référence, mise à jour quand le composant est attaché ou détaché : aucune recherche par image. Désactivé, il ne change plus rien au sprite.
- Un second composant sur la même entité est ignoré, avec un avertissement.

**Une entité qui a plusieurs sprites.** Seul le sprite racine est une couche. Le code mène à cette règle :

- `StaticSpriteComponent.Draw` ne dessine pas ses enfants, et `Entity.Draw` ne dessine, hors de la racine, que les `PrimitiveComponent` de la liste. Sous un sprite racine, ou à côté de lui dans la liste, un second sprite ne se voit donc pas.
- Avec une racine neutre, deux sprites enfants se voient. Mais `ShowSprite`, `HideSprite`, `MoveSprite` et `TintSprite` exigent que la racine soit le sprite (`CutsceneActionCoroutineFactory.cs:2732`) : elles échoueraient sur cette couche.

Quand la racine n'est pas un sprite statique, le composant ne fait rien : les sprites placés dessous se dessinent comme sans lui. **L'inspecteur le dit en haut du composant**, comme le font déjà d'autres composants (`ComponentEditorBase.CreateMessage`), et le journal le dit une fois. Le message couvre trois cas : racine absente ou qui n'est pas un sprite statique, autre sprite statique dans l'entité, second `ParallaxLayerComponent`.

**Une couche faite de plusieurs images** s'écrit avec une entité par image, chacune avec son composant et les mêmes réglages. À vitesse égale depuis le même instant, leurs avances sont égales, donc elles ne se séparent pas. Chaque image est mesurée depuis sa propre place. Si les images sont posées au même point, il n'y a rien à ajouter. Sinon, leur écart est multiplié par la part : 20 unités deviennent 6 à part 0,3, et 0 à part 0. Pour garder l'écart, chaque image prend `offset = (sa place − place commune) × (1 − view_share)`. Limite documentée.

*Rejeté.* **Propriétés ajoutées au sprite statique** : chaque sprite de chaque monde montrerait quatre réglages qui ne servent qu'à quelques-uns. **Un composant complet, avec son image** : il recopierait l'image, le mélange, la teinte, l'échelle de couleur et l'ordre, et `ShowSprite` et `TintSprite`, qui demandent un `StaticSpriteComponent`, ne marcheraient pas sur lui. **Agir sur tous les sprites de l'entité, avec un repère commun** : il faudrait une racine neutre, et les actions de sprite échoueraient.

### 2. La part de la vue (ADR-0612 D2, question O2)

**La règle.** Une couche est à sa place quand le milieu de la vue passe sur elle. Quand la vue s'en écarte, la couche garde `view_share` fois le mouvement qu'un objet du monde aurait à l'écran, à la même place.

**Le calcul**, pour une vue et un sprite. Le plan est celui du sprite ; `O` est son origine. La caméra est celle de la vue **sans ses secousses** (`RenderFrame.UnshakenView`), qui existe déjà.

1. Le point `F` est le pied de la caméra sur ce plan : sa position, projetée à angle droit.
2. Le décalage de l'image est lu dans la projection : le rayon du milieu de la fenêtre s'écarte de l'axe de la caméra de `(M31 / M11, M32 / M22)` par unité de distance. Il est multiplié par la distance de la caméra au plan, puis ajouté à `F`. En orthographique, l'écart est `(-M41 / M11, -M42 / M22)`, sans la distance.
3. `C` est ce point, mesuré depuis `O` le long des axes du sprite.
4. La couche est dessinée à `O + C × (1 − view_share) + offset + avance`.

**Ce que cela donne.**

- **Caméra 2D** : `C` est la position de la caméra. Le zoom n'y change rien.
- **Caméra perspective qui se déplace** : `C` est la position de la caméra dans le plan. Un objet lointain bouge déjà moins à l'écran ; la part multiplie ce mouvement-là.
- **Caméra perspective fixe, image décalée** : `C` ne vient que du décalage. Une couche de part 0,3 se déplace à l'écran de 30 % du décalage, **quelle que soit sa distance**, si son plan est parallèle à l'image. Sur un plan incliné, la part n'est plus un pourcentage exact de pixels, parce que la perspective change le long du plan.
- Toute caméra qui donne une vue et une projection marche, sans cas par type. `PictureOffset`, `PictureScale`, une piste de caméra et le décalage proposé par l'ADR-0609 sont déjà dans la projection.
- **Une image capturée depuis la caméra de la vue** (ADR-0568) recadre la projection sur un rectangle (`SceneCaptureCamera.TryCreateShot`). Lue telle quelle, elle placerait la couche d'après le milieu du rectangle. La capture transmet donc la vue sans secousse et la projection entière de sa vue, pour ce seul calcul ; la coupe et le dessin gardent la projection recadrée. Une capture qui déclare sa propre caméra est une vue comme une autre.
- Rien n'est gardé d'une image à l'autre : une coupe, une téléportation ou une nouvelle vue est juste dès la première image. Un déplacement de tout un groupe (`ShiftEntities`) ne change rien, si la caméra en fait partie.

**Les secousses (question O6).** Une secousse de caméra (ADR-0417) n'est pas un mouvement de la vue : elle ne compte pas dans `C`. La place de la couche dans le monde ne change donc pas pendant une secousse, et la vue secouée la dessine comme un sprite ordinaire posé là. Une couche de part 0 tremble avec le décor, et une couche de part 0,3 ne tremble pas moins qu'un sprite à la même distance.

- C'est la forme d'Unreal, d'après notre déduction, et celle de l'ADR-0417 : la secousse s'ajoute à l'image finale. Le système qui écarte les décors devant la caméra lit déjà cette vue sans secousse.
- Une secousse en position bouge moins ce qui est loin, comme dans toute vue en perspective. Une secousse en rotation bouge toute l'image presque autant.
- La coupe de la décision 4 et le dessin gardent la vue secouée : la répétition couvre aussi les bords pendant une secousse.
- Il n'y a pas de réglage par couche. Une image qui ne doit pas trembler appartient à l'interface.
- Limites : seules les secousses du moteur comptent, et elles demandent une caméra perspective. Un jeu qui secoue en déplaçant la caméra, ou son `PictureOffset`, fait un mouvement de la vue.
- La caméra libre des outils de mise au point ne change pas `UnshakenView` (ADR-0490) : elle montre les couches là où la caméra du jeu les place. La coupe suit la caméra libre.

*Rejeté.* **Compter la secousse comme un mouvement, comme Godot** : pendant une explosion, un ciel fixe resterait immobile derrière un décor qui tremble. **Un réglage par couche** : aucun besoin connu.

**Pourquoi le pied, et non le point visé.** Pour un plan parallèle à l'image, les deux sont le même point. Pour un plan incliné, le point visé part à l'infini quand la caméra regarde le long du plan. Le pied existe toujours et ne saute jamais. Limite : une caméra qui **tourne** sans bouger ne fait pas glisser la couche, même de part 0.

**Pourquoi la place de la couche comme repère.** Godot part du coin (0, 0) du monde, et son tutoriel passe une section à expliquer les erreurs que cela cause. Ici, une couche posée n'importe où dans le monde se voit où on l'a posée quand la vue passe dessus. Conséquence à documenter : pour une part de 0, déplacer l'entité dans son plan ne change rien à l'image, seul `offset` compte ; `MoveSprite` déplace la couche de `view_share` fois la distance demandée. L'avantage de la règle de Godot est que deux images de même part gardent toujours leur écart ; ici, il faut l'`offset` de la décision 1.

*Rejeté.* **La première vue comme repère** : l'image dépendrait de l'endroit où la partie commence. **Un cinquième réglage pour le repère** : `offset` suffit.

### 3. L'ordre et les mélanges (ADR-0612 D3)

- L'entrée de la couche est une entrée de sprite ordinaire : clé de tri, `draw_order`, `translucent`, `blend_mode`, `color` et `color_scale` gardent leur sens. L'ADR-0571 s'applique sans règle neuve.
- Le tri lit la place de la copie posée, comme pour un sprite ordinaire, et non le centre du grand rectangle de la répétition, qui peut être très loin sur un plan incliné. La distance dans la vue ne trie que les sprites **translucides** ; les opaques suivent le Z du monde, puis la profondeur les sépare (`SpriteDrawSort.cs`). Une couche parallèle à l'image garde toujours la même distance. Deux couches mélangées dans le même plan demandent deux `draw_order`.
- **Le mouvement reste dans le plan** : la distance à la caméra ne change pas, l'ordre non plus.
- Une couche opaque écrit la profondeur ; un modèle derrière elle est caché, un modèle devant la couvre.
- Une image opaque et une image additive qui bougent ensemble sont deux entités posées au même point, avec les mêmes réglages (décision 1) et deux `draw_order`.

*Rejeté :* une passe de fond à part. Une couche ne pourrait plus passer entre un modèle et un décor.

### 4. La répétition (ADR-0612 D4)

**Un seul rectangle, et le shader répète.**

1. À la mise en file, le volume **borné** de la vue dessinée est coupé par le plan du sprite. Le rectangle qui entoure cette coupe, dans les axes du sprite, est ce que la vue peut montrer.
2. Sur un axe répété, le rectangle dessiné est celui-là. Sur un axe non répété, c'est celui de l'image. S'ils ne se croisent pas, rien n'est mis en file.
3. Le shader `LayerSprite.fx` ramène chaque pixel dans une case de `repeat_size`, jette ce qui est hors de l'image, et lit le texel **dans le rectangle de l'image**.

**La borne, dans toute vue.** La caméra 3D de l'éditeur a un plan lointain infini (`EditorCameraFactory.FarPlane`) : les coins lointains de son volume ne sont pas finis, et un plan vu de biais s'étend sans fin. Le volume est donc construit avec les rayons des quatre coins de la fenêtre, lus dans la projection, du plan proche jusqu'à une profondeur finie :

- en perspective, la plus petite de deux profondeurs : le plan lointain, ou **1 000 fois la distance de la caméra au plan du sprite** ;
- en orthographique, le plan lointain.

Ce que donne cette borne :

- **De face**, la coupe est exacte à toute distance : tout le plan est à une fois cette distance, loin avant la borne.
- **De biais**, la répétition s'arrête juste avant la ligne d'horizon du plan. La bande qui manque est toujours collée à cette ligne : moins de 4 pixels d'épaisseur dans une vue de 3840 × 2160 avec le champ par défaut (45°), moins de 1 dans une vue de 1280 × 720 à 60° (calculé, pas encore mesuré à l'écran). Un agrandissement de l'image (`PictureScale`) la multiplie d'autant. Ces valeurs valent pour une image qui n'est pas décalée : avec un fort décalage, la bande d'un plan incliné peut être un peu plus épaisse. À cette distance, les copies sont en général plus petites qu'un pixel.
- **Par la tranche**, quand la caméra est dans le plan, la distance est nulle : rien n'est mis en file. Un résultat non fini donne la même chose.
- Le rectangle est toujours fini, et sa taille suit la distance de la caméra : il n'y a aucune taille à régler.

Ce que la répétition garantit :

- **Pas de couture** : il n'y a pas de bord entre deux copies, donc ni trait ni recouvrement. Une image prise dans une planche se répète sans montrer ses voisines. Le niveau de mipmap est choisi avant de ramener le pixel dans la case, sinon il sauterait au bord.
- **Toute taille de fenêtre et tout zoom**, sans `repeat_times`.
- **Coût fixe** : une entrée et quatre sommets par sprite et par vue, quel que soit le nombre de copies ; aucune allocation.
- **Précision** : l'avance est gardée en double et ramenée dans une case ; les coordonnées partent de la case la plus proche du rectangle.
- **Changer `repeat_size` en marche** change l'écart entre les copies : la copie posée reste en place, les autres se déplacent. Limite documentée.

Détails :

- Une case plus grande que l'image laisse un vide entre les copies. Une case plus petite coupe l'image ; un avertissement le dit une fois.
- **Calage sur les pixels** (`screen_texel_snap`, ADR-0301) : la grille est calculée sur une copie de référence, et le shader a la même variante. Une couche calée reste alignée sur un décor calé.
- **Vue en deux résolutions** (ADR-0333) : le shader a la technique `Depth`.
- `billboard` : le plan de la couche est celui dans lequel la vue dessine le sprite.
- Une échelle en miroir retourne l'image, pas le sens du défilement.
- Sans répétition, l'entrée passe par le shader de sprite d'aujourd'hui, avec sa matrice déplacée.

*Rejeté.* **Une entrée par copie**, comme `ScrollingLayerService` : une petite image dans une grande fenêtre en demande des centaines, à trier à chaque image. **L'adressage répété de la texture** : il ne vaut que pour une image seule dans sa texture, sans vide. **Un modèle plat avec `uv_scroll_velocity`** : pas de part de la vue, et il y aurait deux façons de faire la même couche. **Une étendue maximale fixe, en unités du monde** : elle serait trop petite dans un grand monde et trop grande dans un petit.

### 5. Toujours candidate au dessin (ADR-0612 D5)

La boîte du sprite dit où il est posé, pas où la vue le montre. L'entité d'une couche active, dont un réglage n'est pas celui par défaut, est donc donnée à chaque vue, comme un effet « Always Visible » (ADR-0584) ; la liste du monde accepte alors tout composant. Elle reste dans l'index : les recherches la trouvent à sa place. La coupe de la décision 4 écarte ensuite ce que la vue ne voit pas.

La liste est mise à jour quand un réglage ou l'activation change, pas dans `Update` : un monde ouvert dans l'éditeur n'en a pas.

### 6. Le défilement (ADR-0612 D6)

- `Update` ajoute `vitesse × temps` à l'avance, avec le temps du monde, échelle comprise. Une pause arrête la couche. Le résultat ne dépend pas de la cadence.
- **Changer la vitesse ne fait jamais sauter la couche** : l'avance continue d'où elle est. La ramener à zéro arrête la couche sur place.
- `StartScrollSpeed(target, seconds)` passe de la vitesse courante à la nouvelle, en ligne droite. L'avance pendant ce temps est l'intégrale exacte : dix petites mises à jour ou une grande donnent la même place. Durée 0 : tout de suite. Un nouvel appel, ou une écriture de `ScrollSpeed`, remplace la transition en cours.
- `Scroll` se lit ; `ResetScroll()` remet l'avance à zéro. L'avance n'est pas enregistrée.
- Une entité cachée continue d'avancer, comme un sprite caché garde sa teinte en cours. Un composant désactivé n'avance pas.
- **Horloge de rendu** (ADR-0350) : l'avance suit le temps de chaque mise à jour du monde, pas les pas du jeu. Elle est déjà lisse et n'est pas interpolée. Un jeu qui écrit `Offset` à ses pas le verra avancer par pas : il doit utiliser la vitesse. Limite documentée.

### 7. La cutscene (ADR-0612 D7, question O5)

```json
{ "type": "ScrollLayer", "entity": "sky", "speed": { "x": 0.0, "y": 0.0 }, "duration": 1.5 }
```

- Elle appelle `StartScrollSpeed`. `entity` accepte un `$role`. `duration` vaut 0 quand elle est absente ; une valeur négative est une erreur.
- Comme `TintSprite`, elle rend la main tout de suite, et la couche garde sa vitesse après la cutscene.
- L'entité sans `ParallaxLayerComponent` fait échouer la lecture avec son nom, comme `TintSprite` sans sprite.
- Sur une horloge avancée par le jeu (ADR-0304), une durée au-dessus de 0 est refusée, parce qu'elle suit le temps du monde ; un changement immédiat est accepté. C'est la règle du fondu de `PlayClip`.
- Une boucle sans fin qui ne contient que cette action est une boucle instantanée (`CanBeInstant`).
- Montrer, cacher et teindre une couche se fait avec les actions de sprite d'aujourd'hui.

### 8. L'éditeur (ADR-0612 D8, question O3)

- **Inspecteur** : les quatre réglages, par la section de propriétés commune, avec annulation et enregistrement ; au-dessus, le message de la décision 1 quand la couche ne peut pas agir comme attendu.
- **Vue d'édition** : par défaut, la couche est montrée **à sa place**, avec `offset` et sa répétition, comme si sa part valait 1. On peut ainsi la poser avec le gizmo.
- **Une répétition vue de près, de loin ou de biais** reste bornée par la règle de la décision 4, malgré le plan lointain infini de cette vue.
- **Bouton « Parallax »** de la vue, éteint par défaut et gardé dans les préférences (`viewport.show_parallax`) : la vue applique alors la part avec sa propre caméra. C'est nécessaire en 2D, où ni l'aperçu dans le coin ni la vue pilotée n'existent.
- **Le mouvement est toujours montré** dans l'aperçu dans le coin, la vue pilotée, l'aperçu de cutscene et le Play : ces vues montrent le jeu.
- Le réglage appartient à la vue. Il est distinct de celui des entités cachées, que l'utilisateur peut couper à part.
- **Désignation à la souris** : un clic prend la copie posée à la place du sprite, `offset` compris, pas les autres copies. Sinon, un ciel répété serait pris à chaque clic dans le vide.
- Un monde ouvert ne défile pas ; l'aperçu de cutscene et le Play, si.

### 9. `ScrollingLayerService` (ADR-0612 D9, question O4)

Il reste tel quel, et rien ne lui est ajouté. Sa page et `docs/engine/README.md` renvoient au nouveau composant pour toute nouvelle couche. Son retrait est un autre change : il casse une API publique, donc il demande l'accord de l'auteur et un relevé de ses utilisateurs hors du dépôt. Ce qui lui resterait de propre : l'animation d'images par couche, la teinte plein écran et les quatre modes de semi-transparence.

## Croisement

- **`feat/follow-camera-plan`** (ADR-0609) : aucun fichier de rendu commun. Son décalage passe par la projection, que la couche lit ; aucun ordre imposé.
- **`feat/night-engine` et `feat/particle-draw-order`** modifient `SpriteRendererComponent.cs`, `StaticSpriteComponent.cs` et `EditorEntityJsonSerializer.cs`. Ce change part après leur fusion.
- **`add-sprite-scale-rotation-tween`, `feat/flipbook-hold-plan` et `chantier/model-sockets`** touchent les listes d'actions de cutscene : garder les lignes des deux côtés.

## Options étudiées

| Option | Part de la vue | Éditeur | Coût | Verdict |
|---|---|---|---|---|
| Composant à côté du sprite | oui, par vue | oui | un dessin | retenue |
| Propriétés sur le sprite statique | oui, par vue | oui, sur tous les sprites | un dessin | écartée |
| Composant complet, avec son image | oui | oui | copie du sprite et de ses actions | écartée |
| Étendre `ScrollingLayerService` | une seule vue | non | tout à reprendre | écartée |
| Matériau qui défile | non | oui | un modèle par couche | écartée |
| Code du jeu à chaque image | à écrire | non | contourne le moteur | écartée |

## Coût

- Par couche et par vue : un pied, huit coins du volume borné, une coupe de douze arêtes. À mesurer avec 50 couches ; rien n'a été mesuré.
- Une couche répétée remplit l'écran une fois, comme tout fond.
- Un shader de plus, chargé à la première couche répétée.

## Tests prévus

**Écrits d'abord, rouges sans le code**

- **Place** : caméra 2D à trois zooms ; perspective qui se déplace ; perspective fixe avec `PictureOffset` et `PictureScale` ; parts 0, 0,3, 1, 1,5 et −0,5 ; sprite tourné avec sa caméra ; plan incliné. Pour la part 0, l'image ne bouge pas à l'écran.
- **Secousse** : en position et en rotation, parts 0, 0,3 et 1. À chaque instant, chaque couche a dans le monde la même place que sans la secousse, et à l'écran la même que le même sprite sans composant posé là. La répétition couvre encore les bords.
- **Plusieurs sprites** : racine qui est un sprite avec un autre dessous ; racine neutre avec deux sprites, qui restent à leur place ; messages de l'inspecteur dans les trois cas. Deux entités à des places différentes, parts 0 et 0,3 : écart multiplié par la part, puis gardé avec l'`offset` de la décision 1. Deux entités au même point : superposées après une transition de vitesse.
- **Deux vues** de la même couche dans la même image, avec deux caméras : chacune est juste, et aucune ne change l'autre.
- **Capture** d'un rectangle décentré de la vue, avec et sans secousse : la couche y est au même endroit que dans la vue, aux parts 0 et 0,3.
- **Répétition, en pixels** : image d'une planche entourée d'une couleur témoin, vues de 320 × 240, 1280 × 720 et 3840 × 2160, échelles entière et non entière, avances qui tombent sur un bord et entre deux. L'image attendue est composée à part ; ni la couleur témoin ni le fond n'apparaissent.
- **Répétition, cas limites** : un seul axe, case plus grande et plus petite que l'image, miroir, calage sur les pixels, mipmaps, vue en deux résolutions, sprite qui fait face à la caméra.
- **Borne** : caméra de l'éditeur au plan lointain infini, de face à trois distances, de biais, rasante et dans le plan. Le rectangle est fini, la vue de face est toute couverte, et la bande qui manque ne dépasse pas la valeur de la décision 4. Même chose avec une caméra orthographique vue de biais et par la tranche.
- **Élagage** : couche visible alors que la boîte du sprite est hors de la vue ; rien en file quand la vue ne voit pas le plan.
- **Ordre** : couche additive entre un modèle translucide proche et un lointain ; deux couches du même plan avec deux `draw_order` ; couche répétée sur un plan incliné, triée comme le même sprite sans répétition.
- **Défilement** : même avance à 30, 60 et 144 mises à jour par seconde ; vitesse à zéro sans saut ; transition coupée en mises à jour inégales ; pause ; dix heures d'avance sans perte de précision.
- **Données** : lecture, écriture, copie, annulation, valeur non finie, ajout et retrait dans un monde sans `Update`, second composant.
- **Action** : lecture, écriture, `$role`, entité sans couche, horloge du jeu avec et sans durée, retour en arrière dans l'aperçu : vitesse et avance.
- **Éditeur** : vue d'édition, bouton, aperçu dans le coin, clic sur la copie posée et sur une autre.

**Garde-fous, verts avec ou sans le code**

- Des mondes sans couche, à pose et horloge fixées, capturés sur le commit de départ et sur le nouveau, sur la même machine, et comparés par empreinte des pixels.
- Un sprite avec le composant aux valeurs par défaut est identique au même sprite seul.
- Aucune allocation par image avec 50 couches.
- Un monde existant enregistré est identique à l'octet près.
- Les tests de `ScrollingLayerService` ne changent pas.

## Risks / Trade-offs

- **Une caméra qui tourne** : voir la décision 2. Limite documentée.
- **Des corps de collision** sur le sprite d'une couche restent à sa place dans le monde. Limite documentée.
- **Un plan vu de biais** ne se répète pas jusqu'à sa ligne d'horizon : voir la décision 4.
- **Deux plans presque confondus** et opaques peuvent scintiller, comme deux sprites aujourd'hui. Les écarter.
- **Une couche au-delà du plan lointain** ou avant le plan proche n'est pas dessinée, comme tout objet.
- **Une entité à part différente de 1** n'est pas dessinée où le jeu la lit : `Position` reste sa place dans le monde.

## Migration Plan

Additif. Un moteur plus ancien signale le composant inconnu et montre le sprite immobile ; il refuse l'action.

## Open Questions

Six choix attendent l'auteur, chacun avec la recommandation que le plan applique.

1. **O1. Où mettre les réglages ?** Dans un composant à part, posé à côté du sprite, ou dans le sprite lui-même ? *Recommandation : un composant à part.* Les sprites ordinaires ne changent pas, et la couche garde l'image et la teinte du sprite. Une entité porte une seule couche, et le sprite doit en être la racine : c'est aussi ce que demandent les actions de cutscene des sprites.
2. **O2. Quand une couche est-elle exactement où on l'a posée ?** Quand le milieu de la vue passe sur elle, ou quand la vue est au point (0, 0) du monde, comme dans Godot ? *Recommandation : quand la vue passe sur elle.* On peut la poser n'importe où sans calcul. En échange, deux images écartées d'une même couche demandent un petit décalage pour garder leur écart.
3. **O3. Que montre la vue d'édition ?** La couche à sa place, ou déjà en mouvement avec la vue ? *Recommandation : à sa place, avec un bouton « Parallax » pour voir le mouvement.* Sans cela, la couche glisserait pendant qu'on la pose.
4. **O4. Que devient l'ancien service de couches ?** Le garder à côté, ou le retirer ? *Recommandation : le garder sans y toucher, et proposer son retrait dans un change à part.* Un jeu hors du dépôt peut s'en servir.
5. **O5. Que change une cutscene ?** La vitesse seulement, ou aussi la part de la vue, le décalage et la répétition ? *Recommandation : la vitesse seulement.* Montrer, cacher, teindre et éloigner une couche se fait déjà avec les actions d'aujourd'hui, et aucun besoin connu ne demande le reste.
6. **O6. Pendant une secousse de la caméra, une couche fixe devant la vue tremble-t-elle avec le décor ?** Oui, toute l'image tremble ensemble, comme dans Unreal d'après notre déduction ; ou non, la couche reste immobile pendant que le décor tremble, comme dans Godot. *Recommandation : oui.* Un ciel immobile derrière un décor qui tremble se remarque. Une image qui ne doit pas trembler se place dans l'interface.
