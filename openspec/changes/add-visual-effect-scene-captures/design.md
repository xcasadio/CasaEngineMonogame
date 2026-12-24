# Design

## Context

Les faits lus sont dans `proposal.md`. La décision est l'ADR-0413, commune aux deux changements du chantier : une seule notion, l'image nommée d'un effet, avec deux sources.

## Goals / Non-Goals

**Goals :** un effet unique qui déforme le sol de n'importe quel décor ; une image prête à la première image où le maillage paraît ; aucune allocation par image due aux captures.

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
- `GameplayProxy.Draw()` n'est pas appelé : c'est du code de jeu, prévu pour une vue du joueur.
- Une entité désignée deux fois, ou descendante d'une autre, n'est dessinée qu'une fois.

*Rejeté :* un groupe de rendu (`RenderGroupComponent`, ADR-0404). Aucun besoin ne le demande, et un modèle n'en a qu'un : un sol sorti du groupe du décor n'en suivrait plus la teinte.

### 3. La caméra (D3)

Orthographique, `width` et `height` en mètres. `anchor` est une ancre d'élément, lue une fois ; `follow` y est refusé. Sans rotation la caméra regarde vers −Z, le haut vers +Y ; à −90° en X elle regarde le sol, et le haut de l'image est vers −Z.

Pour cette vue de dessus, un sommet au point `(x, z)` autour de l'ancre a les UV `u = 0,5 + x / width`, `v = 0,5 + z / height`. L'auteur du modèle les écrit sur la pose de repos ; la déformation ne les change pas.

`pixel_width` et `pixel_height` vont de 16 à 4096. `background` est une couleur RVB, noire par défaut, montrée là où la caméra ne voit aucune des entités.

*Rejetée :* une projection perspective. Aucun besoin ne la demande ; une clé `projection` pourra l'ajouter.

### 4. Quand l'image est prise (D4)

L'effet dépose une demande. `RenderPipeline.Render` la sert avant toute vue, à la première image dessinée qui suit, une seule fois. Les maillages qui l'utilisent sont donc prêts dès leur première image. La prise a lieu dans la portée de rendu : elle voit les poses dessinées. Elle passe après `DrawWorldUIToTextures` et `DrawTileMapSurfacesToTextures`, dont le sol peut porter les textures.

*Rejeté :* rendre pendant la mise à jour. L'image serait prise au milieu d'un pas, avant la fin des autres actions, et hors de la portée de rendu.

La passe pose `World.CurrentRenderFrame`, que les composants lisent, et le remet ensuite. Elle dessine par les moteurs de maillages statiques et à squelette, de sprites et de particules. Chacun met ses soumissions en cours de côté puis les reprend : une soumission du jeu n'est ni capturée ni perdue, même si la prise échoue. Les lignes de débogage n'y sont pas. L'état du `GraphicsDevice` est restauré.

### 5. Ce que l'image contient (D5)

Les matériaux et les lumières du monde, tels quels. Sont exclus : ombres dynamiques, brouillard, déformation de profondeur, ciel, occlusion ambiante, bloom, retrait devant la caméra (ADR-0394) et teinte de groupe (ADR-0404). Ces effets dépendent de la vue du joueur ou de l'instant ; figés dans l'image, ils seraient faux ensuite. Un maillage qui remplace un sol teinté porte ses propres pistes `tint_color` et `tint_amount`.

**L'image est opaque.** Les shaders éclairés écrivent l'alpha de la texture même pour un matériau opaque : ce n'est pas une couverture. La passe écrit donc un alpha de 1 partout, à la fin. Aucun lecteur n'a de cas particulier, et la vignette de l'éditeur est juste. La cible n'a pas de multi-échantillonnage : aucun bord n'a de couverture partielle.

### 6. Les couleurs font l'aller et retour (D6)

**Mode de la prise.** Une image est en couleurs d'affichage, en 8 bits, ou en lumière linéaire, en virgule flottante et sans courbe de tons. Le mode est celui de la vue active si elle montre le monde de l'effet, sinon de la première vue dessinée de ce monde, d'après `RenderPipeline.ResolveColorPipelineMode`. Si la carte refuse les formats flottants, l'image est en couleurs d'affichage.

**Lecture.** La même image peut être lue par des vues de modes différents. `StaticModelEffectDraw` reçoit, avec `TextureOverride` (ADR-0414), un indicateur interne `TextureOverrideIsLinear`. Une image linéaire est encodée à la lecture, avant la loi habituelle, dont le décodage est l'inverse exact :

| Image | Vue `Legacy` | Vue `LinearHdr` |
|---|---|---|
| D'affichage | lue telle quelle, comme toute texture | décodée, comme toute texture |
| Linéaire | encodée ; au-dessus de 1, coupée à 1 | encodée puis décodée : lumière inchangée, valeurs au-dessus de 1 comprises |

La teinte et la couleur de sommet gardent ainsi une seule loi, en couleurs d'affichage. Ce point amende l'ADR-0414, qui lit la texture en couleurs d'affichage ; l'ADR-0413 le dit. Sans l'indicateur, le shader rend l'image d'aujourd'hui, au bit près.

### 7. `surface: opaque` (D7)

Un sol en file transparente serait trié par son centre : une flamme plus lointaine que ce centre serait dessinée avant lui, puis recouverte. Ses propres bosses ne se cacheraient pas entre elles.

`surface` vaut `transparent` (défaut, comportement actuel) ou `opaque` : file opaque, profondeur lue et écrite, pixels d'alpha inférieur à 0,5 rejetés. Avec une image capturée, aucun pixel n'est rejeté. Le maillage ne projette pas d'ombre et n'en reçoit pas. La clé vaut pour tout `mesh`, avec ou sans capture.

- `blend`, les pistes `blend` et `opacity`, et `render_layer: background` (ADR-0415) sont refusés avec `opaque`.
- `facing`, l'ancre `camera` (ADR-0412), `morph` (ADR-0410), `flipbook` et `uv_offset` (ADR-0414) sont permis.

`SceneDepthPass` lit `ShadowMaskTexture`, que `StaticEffectMaterial` ne donne pas, et la transformation d'UV de l'item, pas celle de l'effet. La découpe de la profondeur doit utiliser la texture, le seuil et la transformation de la couleur. La déformation est dans le tampon de sommets (ADR-0410) : la passe de profondeur la dessine déjà.

**Déformation de profondeur (ADR-0322).** `SceneDepth.fx` l'applique à tout ce qu'il dessine ; les techniques d'effet d'`UnlitTexture.fx` ne l'appliquent pas (`VS_Effect`, `VS_EffectVertexColor`). Un maillage opaque aurait donc deux profondeurs, et un sol de remplacement ne suivrait pas le décor déformé. La surface opaque a ses propres techniques, qui appliquent la déformation comme `VS_Main` et rejettent les pixels sous le seuil. `StaticEffectMaterial` y écrit les constantes par `DepthWarpShaderBinder`. Les techniques transparentes ne changent pas.

### 8. Durée de vie (D8)

La cible vient de `RenderTargetPool` à la prise et y retourne quand l'effet est fini **et** que ses derniers éléments ont été dessinés (ADR-0378 les garde deux commits de plus). Un arrêt avant la prise annule la demande. Tant que l'image manque, le maillage n'est pas dessiné. Pause et monde endormi : l'image reste.

- **Mémoire.** Une cible rendue et restée libre est libérée par la règle d'`HdrTargetEviction` : plus de quatre rendus sans usage. Le service des captures suit ses propres clés, avec ses propres compteurs, car `RenderPipeline` compte toute clé `Depth24` comme une profondeur de scène.
- **Contenu perdu.** Si le périphérique perd le contenu, une image `entities` est reprise une fois, à l'état du moment. À la seconde perte elle n'est plus dessinée. Un seul avertissement par image.
- **Redimensionnement.** La taille est écrite dans l'effet : la fenêtre ne la change pas.

### 9. Format (D9)

`captures`, `texture_capture` ou `surface: opaque` demandent la version 14 ; dans une version plus ancienne, ils sont refusés avec leur chemin. Un défaut n'est pas écrit. Aucune migration n'est nécessaire : les fichiers existants n'ont pas ces clés. Une source inconnue est une erreur de validation, ce qui laisse la place à d'autres sources.

### 10. Éditeur et aperçu (D10)

L'inspecteur gagne une section « Captures » : ajouter, dupliquer, renommer, supprimer, régler. Renommer met à jour les éléments qui citent l'image, dans la même entrée d'historique. Supprimer une image citée laisse une erreur de validation visible. Le `mesh` choisit son image dans une liste. Une vignette montre l'image prise par l'aperçu.

L'aperçu lie les rôles des captures au sol témoin du chantier de la scène, visible, et le dit. Après un saut dans le temps, l'image est celle du moment où l'aperçu l'a dessinée.

## Risks / Trade-offs

- **Ombres des personnages** : elles n'apparaissent pas sur le sol de remplacement. Acceptable pour un effet court ; documenté.
- **Reflets** : le spéculaire est celui de la caméra de capture. Négligeable sur un sol mat.
- **Mémoire** : 1024 × 1024 coûte 4 Mo en 8 bits et 8 Mo en virgule flottante, plus 4 Mo de profondeur, gardés avec l'image.
- **Finesse** : 40 m sur 1024 pixels donnent 4 cm par pixel. L'auteur choisit la taille.
- **Éclairage par l'image (IBL)** : un cube d'environnement jamais utilisé avant la prise n'est prêt qu'à l'image suivante. Le sol visible avant l'effet l'a déjà demandé.
- **Une image de plus à dessiner** au départ de l'effet, sur quelques entités seulement.

## Migration Plan

Additif. Retour en arrière : retirer les clés.

## Open Questions

Aucune. Réponses du coordinateur (2026-12-24) : version 14 pour les deux changements ; `TextureOverride` au chantier des éléments d'effet, `captures`, `texture_capture` et `surface` à celui-ci ; sol désigné par `targets` ; ni `group`, ni perspective.
