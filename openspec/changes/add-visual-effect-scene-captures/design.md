# Design

## Context

Les faits lus sont dans `proposal.md`. La décision est l'ADR-0568, commune aux deux changements du chantier : une seule notion, l'image nommée d'un effet, avec deux sources.

## Goals / Non-Goals

**Goals :** un effet unique qui déforme le sol de n'importe quel décor ; un groupe repris sur une surface en mouvement ; l'image d'une entité vue par le joueur, coupée en panneaux qui se séparent ; une image prête à la première image où le maillage paraît ; aucune allocation par image due aux captures.

**Non-Goals :** voir « Hors périmètre » de `proposal.md`.

## Decisions

### 1. Des images nommées à la racine de l'effet (D1)

```json
"captures": {
  "ground": {
    "source": "entities",
    "targets": ["$ground"],
    "camera": {
      "anchor": { "target": "$ground", "offset": { "x": 0, "y": 20, "z": 0 } },
      "rotation_degrees": { "x": -90, "y": 0, "z": 0 },
      "width": 40, "height": 40, "near": 0.1, "far": 50
    },
    "pixel_width": 1024, "pixel_height": 1024
  }
},
"elements": [
  { "type": "mesh", "name": "Raised ground", "model": "…", "texture_capture": "ground", "surface": "opaque" }
]
```

Comme `bone_walks`, un nom est unique, et plusieurs éléments peuvent citer la même image. `start_seconds` (0 par défaut) dit quand elle est prise.

*Rejetés :* un asset de texture de rendu, qu'il faudrait cataloguer et partager entre lectures ; une clé sur chaque `mesh`, qui prendrait la même image plusieurs fois.

### 2. Les entités : des noms ou des rôles (D2)

`targets` est une liste d'entités ou de `$role`, comme dans une ancre. Un rôle absent fait échouer le départ de l'effet, avec le nom de la capture.

La capture parcourt elle-même les entités, avec ces règles :

- Une entité désignée est dessinée même si elle est cachée, elle ou un parent : la cutscene cache souvent le vrai sol au pas où l'effet démarre.
- Un descendant suit sa propre visibilité, au pas dessiné. `Entity.Draw(…, drawHidden: true)` ne convient pas : il montrerait aussi les descendants cachés.
- Une entité inactive n'est pas dessinée, avec ses descendants.
- L'ombre reçue ou projetée n'est jamais prise (D5). Une ombre dessinée par une entité enfant est un descendant comme un autre : la cutscene cache cet enfant au pas où l'effet démarre, avec l'entité. La prise lit la visibilité de ce pas, et l'enfant n'y est pas.
- `GameplayProxy.Draw()` n'est pas appelé : c'est du code de jeu, prévu pour une vue du joueur.
- Une entité désignée deux fois, ou descendante d'une autre, n'est dessinée qu'une fois.
- Le masquage d'un groupe (ADR-0463) compte comme la visibilité : le groupe de l'entité désignée ne la cache pas, ni ses descendants du même groupe ; un descendant d'un autre groupe caché n'est pas dessiné.
- Une entité d'un élément d'effet est refusée, avec un message : une image se contiendrait elle-même. Ces entités ont un nom dans le monde (`Effect '…' element 0`), donc `targets` pourrait les nommer.

Un groupe de rendu peut remplacer cette liste : voir D15.

### 3. La caméra (D3)

Orthographique, `width` et `height` en mètres. `anchor` est une ancre d'élément, lue une fois ; `follow` y est refusé, sauf pour une image mise à jour (D14).

**Ce qui tourne la caméra.** `rotation_degrees`, puis la rotation de l'ancre si elle en demande une. `inherit_bone_rotation`, `offset_in_bone_space` et `axes` (ADR-0385, ADR-0396) sont donc permis avec une caméra déclarée : `axes: root_yaw` filme un groupe de face quel que soit son cap. Sans eux, le cap de la cible ne tourne rien. Avec la caméra de la vue, l'ancre ne donne qu'un point : `inherit_bone_rotation` y est refusé. `bone_walk` (un tirage par élément), `camera` et `capture` sont refusés partout.

 Sans rotation la caméra regarde vers −Z, le haut vers +Y ; à −90° en X elle regarde le sol, et le haut de l'image est vers −Z.

Les UV se lisent dans les axes de la caméra, `u` vers sa droite et `v` vers son bas, quelle que soit sa rotation. Pour cette vue de dessus, un sommet au point `(x, z)` autour de l'ancre a les UV `u = 0,5 + x / width`, `v = 0,5 + z / height`. L'auteur du modèle les écrit sur la pose de repos ; la déformation ne les change pas.

`pixel_width` et `pixel_height` vont de 16 à 4096. `background` est une couleur RVB, noire par défaut, montrée là où la caméra ne voit aucune des entités.

Une caméra peut aussi être celle de la vue : voir D11. Une projection perspective **déclarée** reste hors périmètre : aucun besoin ne la demande.

### 4. Quand l'image est prise (D4)

L'effet dépose une demande. `RenderPipeline.Render` la sert avant toute vue, une seule fois, au premier rendu qui dessine le pas de `start_seconds` : celui où les maillages qui l'utilisent paraissent (« Instant de la prise », D13). La prise a lieu dans la portée de rendu : elle voit les poses dessinées. Elle passe après `DrawWorldUIToTextures` et `DrawTileMapSurfacesToTextures`, dont le sol peut porter les textures.

*Rejeté :* rendre pendant la mise à jour. L'image serait prise au milieu d'un pas, avant la fin des autres actions, et hors de la portée de rendu.

La passe pose `World.CurrentRenderFrame`, que les composants lisent, et le remet ensuite. Elle dessine par les moteurs de maillages statiques et à squelette, de sprites et de particules. Chacun met ses soumissions en cours de côté puis les reprend : une soumission du jeu n'est ni capturée ni perdue, même si la prise échoue. Le moteur des lignes de débogage est isolé aussi, mais pas dessiné : les lignes qu'une entité soumet pendant la prise sont abandonnées, ni dans l'image ni en double dans les vues. L'état du `GraphicsDevice` est restauré.

### 5. Ce que l'image contient (D5)

Les matériaux et les lumières du monde, tels quels. Avec une caméra déclarée, sont exclus : ombres dynamiques, brouillard, déformation de profondeur, ciel, occlusion ambiante, bloom, retrait devant la caméra (ADR-0394) et teinte de groupe (ADR-0436). Ces effets dépendent de la vue du joueur ou de l'instant ; figés dans l'image, ils seraient faux ensuite. Un maillage qui remplace un sol teinté porte ses propres pistes `tint_color` et `tint_amount`.

**L'image est opaque par défaut.** Les shaders éclairés écrivent l'alpha de la texture même pour un matériau opaque : ce n'est pas une couverture. La passe écrit donc un alpha de 1 partout, à la fin. Aucun lecteur n'a de cas particulier, et la vignette de l'éditeur est juste. Un fond transparent se demande (D12), et ne lit pas non plus l'alpha des shaders. La cible n'a pas de multi-échantillonnage : aucun bord n'a de couverture partielle.

### 6. Les couleurs font l'aller et retour (D6)

**Mode de la prise.** Une image est en couleurs d'affichage, en 8 bits, ou en lumière linéaire, en virgule flottante et sans courbe de tons. Le mode est celui de la vue active si elle montre le monde de l'effet, sinon de la première vue dessinée de ce monde, d'après `RenderPipeline.ResolveColorPipelineMode`. Si la carte refuse les formats flottants, l'image est en couleurs d'affichage.

**Lecture.** La même image peut être lue par des vues de modes différents. `StaticModelEffectDraw` reçoit l'image elle-même (`ShowImage`), qui dit si elle est linéaire : à chaque dessin il lit sa texture du moment, à la place de `TextureOverride` (ADR-0414), et passe l'indicateur au shader. Sans image à montrer, le maillage n'est pas dessiné. Une image linéaire est encodée à la lecture, avant la loi habituelle, dont le décodage est l'inverse exact :

| Image | Vue `Legacy` | Vue `LinearHdr` |
|---|---|---|
| D'affichage | lue telle quelle, comme toute texture | décodée, comme toute texture |
| Linéaire | encodée ; au-dessus de 1, coupée à 1 | encodée puis décodée : lumière inchangée, valeurs au-dessus de 1 comprises |

La teinte et la couleur de sommet gardent ainsi une seule loi, en couleurs d'affichage. Ce point amende l'ADR-0414, qui lit la texture en couleurs d'affichage ; l'ADR-0568 le dit. Sans l'indicateur, le shader rend l'image d'aujourd'hui, au bit près.

### 7. `surface: opaque` (D7)

Un sol en file transparente serait trié par son centre : une flamme plus lointaine que ce centre serait dessinée avant lui, puis recouverte. Ses propres bosses ne se cacheraient pas entre elles.

`surface` vaut `transparent` (défaut, comportement actuel) ou `opaque` : file opaque, profondeur lue et écrite, pixels d'alpha inférieur à 0,5 rejetés. L'alpha testé est celui de la texture seule : celui du matériau et des sommets n'est pas lu, car la passe de profondeur ne connaît que la texture. Avec une image capturée, aucun pixel n'est rejeté. Le maillage ne projette pas d'ombre et n'en reçoit pas. La clé vaut pour tout `mesh`, avec ou sans capture.

- `blend`, les pistes `blend` et `opacity`, et `render_layer: background` (ADR-0415) sont refusés avec `opaque`.
- Une image prise par la caméra de la vue, une image de la source `view` ou une image à fond transparent est refusée avec `opaque` : les deux premières contiennent déjà la déformation de profondeur (D11), la dernière a besoin du mélange.
- `facing`, l'ancre `camera` (ADR-0412), `morph` (ADR-0410), `flipbook` et `uv_offset` (ADR-0414) sont permis.

`SceneDepthPass` lit `ShadowMaskTexture`, que `StaticEffectMaterial` ne donne pas, et la transformation d'UV de l'item, pas celle de l'effet. La découpe de la profondeur doit utiliser la texture, le seuil et la transformation de la couleur. La déformation est dans le tampon de sommets (ADR-0410) : la passe de profondeur la dessine déjà.

**Déformation de profondeur (ADR-0322).** `SceneDepth.fx` l'applique à tout ce qu'il dessine ; les techniques d'effet d'`UnlitTexture.fx` ne l'appliquent pas (`VS_Effect`, `VS_EffectVertexColor`). Un maillage opaque aurait donc deux profondeurs, et un sol de remplacement ne suivrait pas le décor déformé. La surface opaque a ses propres techniques, qui appliquent la déformation comme `VS_Main` et rejettent les pixels sous le seuil. `StaticEffectMaterial` y écrit les constantes par `DepthWarpShaderBinder`. Les techniques transparentes ne changent pas.

**Brouillard de la vue.** La surface opaque le reçoit, comme le décor qu'elle remplace ; une image à caméra déclarée n'en contient pas, il n'est donc compté qu'une fois. Les éléments transparents n'en reçoivent toujours pas.

**Sans capture.** La même surface sert un maillage non éclairé à `morph` et à couleurs de sommet, texturé ou non, dont une partie surplombe l'autre. Relais avec un élément transparent : le premier finit à l'instant où le second commence, et le second reprend le clip de formes où le premier l'a laissé, par `morph.start_seconds` (ADR-0410). Les deux éléments suivent la même horloge et l'intervalle d'un élément exclut sa fin : chaque rendu dessine l'un ou l'autre, jamais les deux, jamais aucun. Limite : dans une vue à profondeur déformée ou à brouillard, l'élément transparent ne reçoit ni l'une ni l'autre, comme avant ; la forme y change donc de place ou de couleur au relais.

### 8. Durée de vie (D8)

La cible vient de `RenderTargetPool` à la prise et y retourne quand l'effet est fini **et** que ses derniers éléments ont été dessinés (ADR-0378 les garde deux commits de plus). Un arrêt avant la prise annule la demande. Tant que l'image manque, le maillage n'est pas dessiné. Pause et monde endormi : l'image reste.

- **Échec.** Une prise qui lève une exception est abandonnée : sa cible retourne à la réserve, une seule erreur la nomme, elle n'est pas réessayée. Les autres images et toutes les vues sont dessinées.

- **Mémoire.** Une cible rendue et restée libre est libérée par la règle d'`HdrTargetEviction` : plus de quatre rendus sans usage. Le service des captures suit ses propres clés, avec ses propres compteurs, car `RenderPipeline` compte toute clé `Depth24` comme une profondeur de scène.
- **Niveaux de détail.** Une image a toujours sa chaîne complète, remplie par la carte à chaque prise, comme l'option d'Unity (`autoGenerateMips`) et d'Unreal (`bAutoGenerateMips`). Aucune clé : l'auteur choisit le filtre du modèle. Les cibles de travail d'une image transparente n'en ont pas. `RenderTargetPool.Acquire` reçoit pour cela un paramètre facultatif. Mesures dans « Risques ».
- **Contenu perdu.** Si le périphérique perd le contenu, une image `entities` est reprise une fois, à l'état du moment. À la seconde perte elle n'est plus dessinée. Un seul avertissement par image.
- **Redimensionnement.** La taille est écrite dans l'effet : la fenêtre ne la change pas.

### 9. Format (D9)

`captures`, `texture_capture` ou `surface: opaque` demandent la version 14 ; dans une version plus ancienne, ils sont refusés avec leur chemin. Un défaut n'est pas écrit. Les clés de D11 à D15 en font partie. Aucune migration n'est nécessaire : les fichiers existants n'ont pas ces clés.

**Avec la version 15 du faisceau (ADR-0416), fusionnée avant celle-ci.** Quatre règles :

1. `CurrentVersion` reste 15. La lecture accepte la 14 et refuse encore la 13, réservée à un élément qui n'est pas dans le moteur (`IsVersionOfAnotherFeature`).
2. L'écriture (`VisualEffectAssetJsonWriter.Save`, ADR-0527) choisit la version par affectations successives, la dernière gagne : le bloc de la version 14 reste **avant** celui de la 15.
3. Un effet qui a une capture et un `beam`, ou une capture et `random_seed`, s'écrit en 15 ; un test d'aller-retour le contrôle.
4. L'ancre `capture` est refusée aux deux bouts d'un `beam`, comme sur tout élément qui n'est pas un `mesh`.

**Clés pas encore branchées.** Entre la tâche qui ajoute une clé au format et celle qui la branche, le départ de l'effet échoue avec un message qui nomme la clé : elle n'est jamais ignorée en silence.

 `source` est donc toujours écrite, et une source inconnue est une erreur de validation, ce qui laisse la place à d'autres sources.

**Valeurs.** `width`, `height`, `pixel_width`, `pixel_height`, `camera.anchor` et, pour une caméra déclarée, `near` et `far` sont obligatoires. `background` s'écrit `{ "r", "g", "b" }`, de 0 à 1. `follow` d'une ancre de caméra vaut vrai par défaut, comme pour toute ancre, et n'a de sens qu'avec `every_frame` : la clé, vraie ou fausse, est refusée avec `once`. Un élément qui commence avant l'image qu'il cite est refusé : il ne pourrait pas être dessiné dès sa première image.

### 10. Éditeur et aperçu (D10)

L'inspecteur gagne une section « Captures » : ajouter, dupliquer, renommer, supprimer, régler. Renommer met à jour les éléments qui citent l'image, dans la même entrée d'historique. Supprimer une image citée laisse une erreur de validation visible. Le `mesh` choisit son image dans une liste. Une vignette montre l'image prise par l'aperçu.

**Témoins.** Chaque rôle reste lié à l'entité témoin, comme aujourd'hui : c'est elle que l'aperçu capture et coupe. Un réglage « Captured stand-in » choisit le sol témoin à la place ; seuls les rôles nommés par `targets` changent alors de témoin, avec les ancres qui citent les mêmes rôles. Pour une capture par `group`, le témoin choisi porte le groupe demandé. Le sol témoin paraît donc aussi pour une capture, et plus seulement pour un `group_tint`.

**Original.** « Hide the original », coché par défaut, cache le témoin capturé à partir du pas de la première prise, comme le ferait la cutscene : sinon il masque ses propres morceaux. Le panneau dit quel témoin est pris. Le témoin reparaît quand l'effet est arrêté ou relancé, pas à sa fin naturelle : c'est la cutscene qui le montrerait de nouveau.

**Groupes.** Le témoin porte le premier groupe capturé ; l'image d'un autre groupe reste vide dans l'aperçu, et son texte le dit. Quand un `group_tint` teinte le même groupe que celui de l'image, le sol de la teinte n'est pas ajouté à côté de l'entité témoin : il serait pris avec elle. Sans entité témoin ni sol choisi, un effet qui capture un rôle ne se lance pas, comme aujourd'hui pour tout rôle sans témoin.

Après un saut dans le temps, une image `once` est celle de son propre pas, avec la pose et la caméra de ce pas : l'aperçu de l'effet et celui d'une cutscene prennent les images dues avant chaque pas, sans dessiner le reste de la vue ; un pas sans image due ne dessine rien. Une caméra `view` y est celle de l'aperçu ; la vignette d'une image transparente est posée sur un damier.

### 11. La caméra de la vue (D11)

Besoin : une entité est coupée en deux. Son image, vue par le joueur, est montrée par deux panneaux qui se séparent en une demi-seconde environ.

```json
"captures": {
  "cut": {
    "source": "entities",
    "targets": ["$target"],
    "camera": { "type": "view", "anchor": { "target": "$target", "offset": { "x": 0, "y": 1, "z": 0 } }, "width": 3, "height": 3 },
    "transparent": true,
    "pixel_width": 512, "pixel_height": 512
  }
},
"elements": [
  { "type": "mesh", "name": "Upper half", "model": "…", "texture_capture": "cut", "anchor": { "capture": "cut" },
    "tracks": { "position": "…" } }
]
```

`camera.type` vaut `declared` (défaut, non écrit, D3) ou `view`. Avec `view`, `anchor`, `width` et `height` décrivent un **cadre** : un rectangle en mètres, centré sur le point de l'ancre, parallèle au plan de l'image de la vue. `rotation_degrees`, `near` et `far` y sont refusés : l'orientation et les plans sont ceux de la vue.

**Projection.** L'œil et l'orientation sont lus dans le `RenderFrame` de la vue source, construit par la même fabrique (`RenderFrameFactory`) que celui qui la dessine, jamais dans `camera.Position` : une secousse de caméra (ADR-0417) déplace l'image dessinée sans déplacer la caméra. L'image et l'ancre `capture` partagent cet œil secoué, et le panneau reste sur l'entité. La projection est celle de la vue, recadrée : le cadre est parallèle au plan de l'image, donc il y est aussi un rectangle, et un recadrage (échelle et décalage) l'étend à toute l'image. Les profondeurs restent celles de la vue. Rien ne distingue la perspective de l'orthographique. Le champ de vision, le format et la taille de la fenêtre n'interviennent pas.

**Quelle vue.** Celle de D6 : la vue active si elle montre le monde de l'effet, sinon la première dessinée. Une seule vue donne la caméra, l'environnement et le mode de couleur. Pour `view`, elle doit être redessinée à ce rendu même : une vue ralentie ou à la demande fait attendre l'image, et les panneaux ne sont pas dessinés d'ici là. Si l'entité est déjà cachée, une autre vue, redessinée entre-temps, ne montre alors ni l'entité ni les panneaux : c'est une limite, sans effet pour une vue de jeu dessinée à chaque image.

**Une seule décision de cadence.** `RenderPipeline.ShouldRenderThisFrame` avance et remet à zéro le compteur d'une vue ralentie : l'appeler deux fois fausserait sa cadence. `Render` fixe donc une fois la liste des vues redessinées, dans leur ordre, après les textures du monde et avant les captures ; les captures et la boucle des vues la lisent. Dans les autres vues, les panneaux sont les mêmes objets plats, vus de biais.

**Contenu.** L'image remplace ce que cette vue montre. Le brouillard, la déformation de profondeur et la teinte de groupe sont donc **gardés**, à l'inverse de D5 : les techniques transparentes d'effet ne les appliquent pas, il n'y a pas de double effet. Le centre du cadre est le point de l'ancre, lu à `start_seconds`, puis déformé comme le décor (`DepthWarp.Apply`). Il ne décide que du cadrage : l'exactitude de D13 vaut pour tout centre. Restent exclus : ombres dynamiques, ciel, occlusion ambiante, bloom et retrait devant la caméra.

**Cas refusé.** Un centre qui n'est pas entre les plans proche et lointain : l'image n'est pas prise, le maillage n'est pas dessiné, un seul avertissement.

*Rejetés :* l'image entière de la vue sur des panneaux ancrés à la caméra (`unit: view`, ADR-0412) : la ligne de coupe ne suivrait pas l'entité, la profondeur des panneaux serait à deviner, et la cible aurait la taille de la fenêtre. Un cadre calculé sur les limites de l'entité : il changerait avec la pose, et l'auteur du modèle ne pourrait pas écrire ses UV.

### 12. Le fond transparent (D12)

`transparent` vaut `false` par défaut, non écrit. `background` y est refusé. La clé vaut pour les deux caméras.

**Couverture.** L'alpha écrit par un shader n'est pas une couverture (D5). Elle est donc mesurée sur les couleurs : la passe dessine deux fois les mêmes entités, sur fond noir puis sur fond blanc.

- `couverture = 1 − moyenne(blanc − noir)`, bornée à [0, 1] ; la moyenne pèse les canaux par 1/4, 1/2 et 1/4, exacts en binaire : un opaque donne exactement 1, le vide exactement 0 ;
- `couleur prémultipliée = noir`.

Un pixel opaque a la même couleur sur les deux fonds : couverture de 1, quel que soit l'alpha de sa texture. Un pixel mélangé laisse passer une part du fond : la couverture est l'autre part. Aucun matériau ni aucun moteur de rendu ne change. Un petit shader (`CaptureCoverage.fx`) combine les deux images. Chaque rendu vide sa profondeur. Les deux cibles de travail retournent aussitôt à la réserve et entrent dans le suivi d'éviction de D8 ; l'image finale n'a pas de profondeur.

**Bords.** L'image est gardée prémultipliée : le filtrage mélange alors la couleur et la couverture dans les mêmes proportions. Un second indicateur, tiré lui aussi de l'image, le dit au shader d'effet, qui lit le texel **filtré** :

| Image et vue | Lecture |
|---|---|
| Même mode de couleur | aucune division : `texel × modulation × autres alphas`, la modulation décodée en lumière linéaire. `DecodeColor` est une puissance : elle se distribue sur le produit, et c'est la loi habituelle |
| Modes différents | divisé par la couverture (couverture nulle : couleur nulle), converti comme en D6, puis la loi habituelle |

Un bord n'est ni assombri ni éclairci, et la teinte et l'opacité gardent leur loi. Une image opaque ne porte pas l'indicateur : aucun changement.

**Limites.** Un rendu additif ou soustractif est juste **sur** la silhouette. **Hors** d'elle (lueur, particules) :

| | Image et vue en lumière linéaire | Image en couleurs d'affichage (8 bits) | Image linéaire, vue `Legacy` |
|---|---|---|---|
| Additif, lueur `e` | exact | le blanc sature : couverture `e`, mélange ordinaire, un peu moins lumineux | perdu |
| Soustractif, part `s` | exact | le noir sature : couverture `s`, couleur noire, assombrit en proportion du décor | perdu |

Un mélange multiplicatif garde son assombrissement moyen et perd sa couleur : une couverture est un seul nombre.

*Rejetés :* forcer l'alpha à 1 dans les shaders opaques : cela changerait tous les matériaux et ne donnerait pas la couverture d'un décalque posé dessus. Lire la profondeur : les parties transparentes n'y sont pas. Toujours diviser : la lueur hors silhouette serait perdue en lumière linéaire aussi.

### 13. Poser un panneau sur le cadre (D13)

Une nouvelle source d'ancre d'un `mesh` : `"anchor": { "capture": "cut" }`. Le repère de l'élément est le cadre de la prise : origine au centre, x à droite, y en haut, z vers l'œil, en mètres. Il est **figé dans le monde** à l'instant de la prise.

- **Exactitude.** L'image est la projection des entités sur ce rectangle, depuis cet œil. Un panneau de `width` × `height` posé dessus se projette donc sur les pixels mêmes de l'entité, pour tous ses points, proches ou lointains. L'image et les panneaux paraissent au même rendu, avec la même caméra.
- **UV.** `u = 0,5 + x / width`, `v = 0,5 − y / height`, sur la pose de repos. Les deux moitiés sont deux modèles qui partagent les mêmes sommets sur la coupe : ni trou ni recouvrement avant la séparation.
- **Glissement.** Les pistes `position` (mètres), `rotation` et `scale`, et `offset`, sont dans les axes du cadre. Avec `facing: camera_plane`, l'orientation serait juste, mais une piste `position` suit les axes du monde (ADR-0396) : le panneau sortirait de son plan.
- **Ensuite.** Si la caméra bouge, les panneaux restent à leur place dans le monde.
- **Secousse.** Le cadre vient de l'œil du `RenderFrame` (D11), secousse comprise (ADR-0417). Les lumières sont classées depuis l'œil sans secousse, comme celles de la vue.
- **Refusés :** `facing`, `follow`, `end_anchor`, les autres clés d'ancre, une capture autre qu'une source `entities` à caméra `view`, et cette source sur un autre type d'élément.

La pose est connue au rendu, pas au pas. Le mécanisme est celui de l'ancre `camera` de l'ADR-0412 : la pose de l'élément reste dans le repère, une matrice s'applique au dessin, et `World` dessine l'élément hors de l'index spatial. La matrice est celle du cadre au lieu de celle de la vue.

**Instant de la prise.** Une demande est servie au premier rendu qui dessine le pas de `start_seconds`, celui où ses maillages paraissent. Sur une horloge interpolée (ADR-0378), ce rendu peut venir après la demande : prise plus tôt, l'image aurait une autre caméra que les panneaux. La règle vaut pour toutes les captures : l'image suit l'horloge du premier maillage qui la montre, celle du directeur si aucun ne la montre. La caméra d'une image mise à jour est interpolée entre les deux derniers pas, comme les corps qu'elle filme. Pour un relais sans image vide ni double, la cutscene cache l'entité au pas où elle joue l'effet. `SetVisible` l'attache à l'horloge de rendu du directeur (ADR-0463) : même un sol que rien ne bouge disparaît au rendu où l'image paraît.

**Contenu perdu.** La reprise de D8 garde l'œil et le cadre de la première prise ; la pose est celle du moment.

### 14. Une image mise à jour (D14)

Besoin : un groupe de personnages en mouvement est repris sur une surface elle-même animée.

`"update": "every_frame"` redessine l'image à chaque rendu, de `start_seconds` à la fin de l'effet. `once` (défaut, non écrit) garde la prise unique. C'est le choix d'Unreal (`bCaptureEveryFrame`) et de Godot (`SubViewport.render_target_update_mode`, `Once` ou `Always`).

- **Jusqu'à quand.** Tant qu'un élément vivant ou à venir cite l'image. Après le dernier, elle n'est plus redessinée, et sa cible attend la fin de l'effet. Une image que personne ne cite est prise une seule fois.
- **Quand.** Avant les vues, comme D4, si une vue du monde est redessinée à ce rendu ; avec la caméra de la vue, si la vue source l'est. L'image et les vues montrent donc le même instant. Un monde qu'aucune vue ne redessine ne coûte rien.
- **Cible.** Une seule cible, la même d'un rendu à l'autre. Elle n'est rendue à la réserve et reprise que si la vue source change de mode de couleur.
- **Caméra.** `camera.anchor.follow` est permis avec `every_frame`, et refusé avec `once` : l'ancre est alors relue à chaque pas. Avec la caméra de la vue, le cadre de D13 est celui de la dernière prise, et un `mesh` ancré à la capture le suit. Un centre qui sort des plans de la vue suspend l'image et ses maillages jusqu'à son retour, avec un seul avertissement par lecture.
- **Pause.** L'image montre ce que les vues montrent : une entité arrêtée y est arrêtée.
- **Perte et échec.** Un contenu perdu est refait au rendu suivant, sans avertissement. Un échec abandonne l'image, comme en D8.
- **Pas de boucle.** Les maillages d'un effet ne sont jamais des entités désignées : une image ne se contient pas elle-même.
- **Source `view`.** `update` y est refusé : le maillage qui montre l'image est dans la vue, l'image suivante le contiendrait. Déformer la vue courante est le rôle de `post_process`.

*Rejetés :* une cadence réglable et une date de fin des mises à jour : aucun besoin ne les demande.

### 15. Un groupe d'entités (D15)

`targets` liste déjà plusieurs entités ou rôles, et suffit quand leur nombre est connu. Il ne suffit pas pour un groupe de taille variable : un rôle absent fait échouer le départ.

`"group": "party"` désigne à la place les membres d'un groupe de rendu (`RenderGroupComponent`, ADR-0436), sans nouveau composant. Exactement une des deux clés, `targets` ou `group`, est obligatoire. L'équivalent est la liste par étiquette d'Unreal ou la couche de rendu d'Unity et de Godot.

- Les membres sont lus à chaque prise, avec la règle du groupe : le marqueur actif le plus proche, sur l'entité puis ses parents (`RenderGroupSystem.GetGroup`). Un descendant qui appartient à un autre groupe n'est pas dessiné.
- Un membre est dessiné même caché, comme une entité désignée (D2) : la cutscene cache le groupe au pas où l'effet démarre, par `SetVisible` avec `group` (ADR-0463), qui vaut aussi pour les membres arrivés ensuite. Un membre absent est donc désactivé, ou sans marqueur, pas seulement caché. La page le dit.
- `group` ne donne pas le centre du cadre : l'ancre de la caméra nomme un rôle, une position ou `targets`. La taille du cadre est fixe, et un membre qui en sort est coupé.
- Un groupe sans membre à la prise donne le fond seul, avec un avertissement par lecture.

Le rejet de D2 tenait à l'absence de besoin. Sa seconde raison reste : un modèle n'a qu'un groupe. Un sol qui suit la teinte du décor se désigne par `targets`.

### 16. Qui demande l'image, qui la libère (D16)

L'effet seul déclare des images. Une cutscene les demande par `PlayEffect`, qui donne les rôles, l'horloge et l'ancre ; l'arrêt de l'effet, de la cutscene ou du monde rend les cibles (D8). Le jeu n'a ni texture à poser, ni cible à libérer.

*Rejetée :* une action de cutscene « capturer ». Elle devrait nommer l'image, sa durée et ses maillages : ce serait un second format de `.vfx`.

### 17. Ce qui existe et suffit (D17)

| Besoin | Réponse | Ajouté ici |
|---|---|---|
| Un sol pris dans l'image, puis déformé par un maillage à sommets animés | capture `entities` du sol vu de dessus, montrée par un `mesh` à `morph` (ADR-0410), `surface: opaque` | D1 à D10 |
| Un groupe repris sur une surface en mouvement | capture `entities` d'un `group`, fond transparent, `every_frame` si le groupe bouge, montrée par un `mesh` à pistes ou à `morph` | D12, D14, D15 |
| Une entité coupée en deux morceaux qui se séparent | capture par la caméra de la vue, deux `mesh` ancrés au cadre | D11 à D13 |
| L'image de la vue qui ondule moins d'une seconde | élément `post_process` | `add-view-captures-and-post-process` |

- **Texture d'exécution (ADR-0414)** : elle suffit pour montrer une image sur un modèle. `texture_capture` la pose, sans autre chemin de dessin. Il ne manque que les deux indicateurs de couleur (D6, D12).
- **`morph`, pistes, ancres, `facing` et ancre `camera` (ADR-0396, 0410 à 0412, 0414)** : ils suffisent pour animer la surface. Rien n'est ajouté à la géométrie.
- **Passe plein écran avec historique (ADR-0288)** : elle ne donne pas d'image d'entités, et lit la vue interface comprise. Elle ne sert à aucun de ces besoins ; l'autre change dit pourquoi.
- **Image figée (ADR-0086) et transitions (ADR-0456)** : la vue entière, interface comprise, pilotée par le jeu. Elles ne couvrent pas ces besoins non plus.

Le sol est pris de dessus, pas découpé dans l'image du joueur : chaque point a sa couleur même caché ou hors de l'écran, et les UV du modèle ne dépendent pas de la caméra.

## Risks / Trade-offs

- **Scintillement** : mesuré (tâche 2.4a), et réglé par les niveaux de détail de D8. Un sol de 20 m au grain fin, texture d'origine de 1280 pixels, vu en 480 × 270 pendant 24 images d'un mouvement lent. Le chiffre est l'écart d'une image à la suivante de l'erreur, en niveaux de vert sur 255, contre un rendu 64 fois plus dense :

  | Vue | Sol d'origine, avec niveaux | Sol d'origine, sans | Image de 1024, sans | Image de 1024, avec |
  |---|---|---|---|---|
  | en biais, à 9 m | 5,6 | 10,8 | 10,9 | 10,3 |
  | en biais, à 29 m | 4,1 | 9,5 | 7,5 | 4,4 |
  | de dessus, à 42 m | 4,7 | 22,7 | 17,7 | 5,3 |

  De près, le reste vient de la taille de l'image, pas du filtre : 51 pixels par mètre contre 64. Avec 512 pixels il monte à 22,9. L'auteur choisit une image au moins aussi dense que le sol.
- **Dix effets à la fois** : chaque lecture a sa propre cible. Dix images de 1024 × 1024 prennent 93 Mo en 8 bits et 147 Mo en virgule flottante, profondeur et niveaux de détail compris ; transparentes, 53 et 107 Mo, plus deux cibles de travail communes. Temps mesurés sur une carte de bureau récente (Radeon RX 9060 XT), en Debug, pour un sol d'un seul maillage. Figées : la prise des dix prend 5 à 16 ms, une seule fois, au rendu où elles paraissent ; ensuite 0,1 ms par rendu au plus. Un premier passage a donné 27 à 310 ms à la prise de dix images, non revu dans les deux passages suivants, ni en créant les cibles seules : cause inconnue. Mises à jour à chaque rendu : 1,0 à 2,7 ms opaques, 1,4 à 3,1 ms transparentes. Le coût des entités dessinées s'y ajoute.

- **Coût d'une image mise à jour** : les entités désignées sont redessinées à chaque rendu, deux fois sur fond transparent. La page conseille `once` par défaut.

- **Relais entité → panneaux** : une entité à l'ombre s'éclaire au relais, car l'image n'a pas d'ombre dynamique. Le grain peut changer si `pixel_width` est loin de la taille à l'écran.
- **Profondeur des panneaux** : ils sont au plan du cadre, pas à celle de chaque point de l'entité. Un mur contre l'entité peut couper le haut d'un panneau quand la caméra plonge ; `offset` sur z le rapproche, au prix d'un léger grossissement.
- **Cadre trop petit** : ce qui en dépasse est coupé. En perspective, une partie plus proche de l'œil que l'ancre demande un cadre un peu plus grand.
- **Coût du fond transparent** : les entités désignées sont dessinées deux fois, une seule fois par lecture.
- **Bords sans multi-échantillonnage** : si la vue en a, le contour de l'entité est un peu moins lisse après le relais.
- **Ombres des personnages** : elles n'apparaissent pas sur le sol de remplacement. Acceptable pour un effet court ; documenté.
- **Reflets** : le spéculaire est celui de la caméra de capture. Négligeable sur un sol mat.
- **Mémoire** : 1024 × 1024 coûte 5,3 Mo en 8 bits et 10,7 Mo en virgule flottante, niveaux de détail compris, plus 4 Mo de profondeur pour une image opaque, gardés avec elle.
- **Finesse** : 40 m sur 1024 pixels donnent 4 cm par pixel. L'auteur choisit la taille.
- **Éclairage par l'image (IBL)** : un cube d'environnement jamais utilisé avant la prise n'est prêt qu'à l'image suivante. Le sol visible avant l'effet l'a déjà demandé.
- **Une image de plus à dessiner** au départ de l'effet, sur quelques entités seulement.

## Migration Plan

Additif. Retour en arrière : retirer les clés.

## Open Questions

Aucune. Depuis la fusion du faisceau, `main` écrit la version 15 et réserve la 13 : la version 14 reste celle de ces deux changements.

Réponses du coordinateur (2026-12-24) : version 14 pour les deux changements ; `TextureOverride` au chantier des éléments d'effet, `captures`, `texture_capture` et `surface` à celui-ci ; sol désigné par `targets` ; ni `group`, ni perspective déclarée (`group` est revenu avec la demande du 2026-12-25, D15). La caméra de la vue et le fond transparent (D11 à D13) sont ajoutés à sa demande, sous réserve de vérification.
