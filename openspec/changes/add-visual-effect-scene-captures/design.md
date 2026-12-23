# Design

## Context

Les faits lus sont dans `proposal.md`. La décision est l'ADR-0413, commune aux deux changements du chantier : une seule notion, l'image nommée d'un effet, avec deux sources.

## Goals / Non-Goals

**Goals :** un effet unique qui déforme le sol de n'importe quel décor ; une image prête à la première image où le maillage paraît ; aucune allocation par image.

**Non-Goals :** voir « Hors périmètre » de `proposal.md`.

## Decisions

### 1. Des images nommées à la racine de l'effet (D1)

```json
"captures": {
  "ground": {
    "source": "entities",
    "targets": ["$ground"],
    "camera": {
      "projection": "orthographic",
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

### 2. Le groupe : des rôles ou un groupe de rendu (D2)

Exactement une clé : `targets`, une liste d'entités ou de `$role`, comme dans une ancre ; ou `group`, le nom porté par `RenderGroupComponent`, que crée `add-render-group-tint` (ADR-0404, encore sur la branche `chantier/scene-tint-and-cutscene-tracks`). Les enfants sont compris.

Un modèle n'a qu'un groupe de rendu. Un sol déjà dans le groupe teinté avec le reste du décor se désigne donc par `targets`, sans quitter ce groupe.

Une entité désignée est dessinée même si elle est cachée, car la cutscene cache souvent le vrai sol au pas où l'effet démarre. Ses enfants gardent leur propre visibilité. Une entité désactivée n'est pas dessinée. Un rôle absent fait échouer le départ de l'effet, avec le nom de la capture ; un groupe que personne ne porte donne un avertissement et une image vide.

### 3. La caméra (D3)

`projection` vaut `orthographic` (défaut, `width` et `height` en mètres) ou `perspective` (`vertical_fov_degrees`). `anchor` est une ancre d'élément, lue une fois ; `follow` y est refusé. Sans rotation la caméra regarde vers −Z, le haut vers +Y ; à −90° en X elle regarde le sol, et le haut de l'image est vers −Z.

Pour cette vue de dessus, un sommet au point `(x, z)` autour de l'ancre a les UV `u = 0,5 + x / width`, `v = 0,5 + z / height`. L'auteur du modèle les écrit sur la pose de repos ; la déformation ne les change pas.

`pixel_width` et `pixel_height` vont de 16 à 4096. `background` est une couleur RGBA, transparente par défaut.

### 4. Quand l'image est prise (D4)

L'effet dépose une demande. `RenderPipeline.Render` la sert avant toute vue, à la première image dessinée qui suit, une seule fois. Les maillages qui l'utilisent sont donc prêts dès leur première image. La prise a lieu dans la portée de rendu : elle voit les poses dessinées.

*Rejeté :* rendre pendant la mise à jour. L'image serait prise au milieu d'un pas, avant la fin des autres actions, et hors de la portée de rendu.

La passe dessine les entités par les moteurs de maillages statiques et à squelette, de sprites et de particules. Leurs soumissions en cours sont mises de côté puis rendues : une soumission du jeu n'est ni capturée ni perdue. Les lignes de débogage n'y sont pas. L'état du `GraphicsDevice` est restauré.

### 5. Ce que l'image contient (D5)

Les matériaux et les lumières du monde, tels quels. Sont exclus : ombres dynamiques, brouillard, déformation de profondeur, ciel, occlusion ambiante, bloom, retrait devant la caméra (ADR-0394) et teinte de groupe (ADR-0404). Ces effets dépendent de la vue du joueur ou de l'instant ; figés dans l'image, ils seraient faux ensuite. Un maillage qui remplace un sol teinté porte ses propres pistes `tint_color` et `tint_amount`.

### 6. Les couleurs font l'aller et retour (D6)

En `Legacy`, l'image est en 8 bits, en couleurs d'affichage. En `LinearHdr`, elle est en virgule flottante, en lumière linéaire, sans courbe de tons. Le matériau d'effet sait laquelle il lit : il ne décode pas une image linéaire. Le maillage posé exactement sur le sol a donc sa couleur dans les deux pipelines, la courbe de tons étant appliquée une seule fois.

La couleur d'une cible est déjà multipliée par l'alpha. Le shader la ramène à une couleur droite avant sa loi habituelle, pour ne pas assombrir les bords. Une texture ordinaire suit le chemin d'aujourd'hui, au bit près.

### 7. `surface: opaque` (D7)

Un sol en file transparente serait trié par son centre : une flamme plus lointaine que ce centre serait dessinée avant lui, puis recouverte. Ses propres bosses ne se cacheraient pas entre elles.

`surface` vaut `transparent` (défaut, comportement actuel) ou `opaque` : file opaque, profondeur lue et écrite, pixels d'alpha inférieur à 0,5 rejetés. Le maillage ne projette pas d'ombre et n'en reçoit pas. `blend`, et les pistes `blend` et `opacity`, sont refusés avec `opaque`. La clé vaut pour tout `mesh`, avec ou sans capture.

La passe de profondeur de l'occlusion ambiante doit dessiner la même géométrie que la passe de couleur. Si la déformation du chantier voisin se fait dans le vertex shader, elle doit aussi exister dans `SceneDepth.fx` ; la tâche 1.5 le vérifie après sa fusion.

### 8. Durée de vie (D8)

La cible vient de `RenderTargetPool` au départ de l'effet et y retourne quand l'effet est fini **et** que ses derniers éléments ont été dessinés (ADR-0378 les garde deux commits de plus). Un arrêt avant la prise annule la demande. Tant que l'image manque, le maillage n'est pas dessiné. Pause et monde endormi : l'image reste. Le démarrage alloue, pas les images suivantes.

### 9. Format (D9)

`captures`, `texture_capture` ou `surface: opaque` demandent la version du chantier ; dans une version plus ancienne, ils sont refusés avec leur chemin. Un défaut n'est pas écrit. Aucune migration n'est nécessaire : les fichiers existants n'ont pas ces clés. Une source inconnue est une erreur de validation, ce qui laisse la place à d'autres sources.

### 10. Éditeur et aperçu (D10)

L'inspecteur gagne une section « Captures » : ajouter, dupliquer, renommer, supprimer, régler. Renommer met à jour les éléments qui citent l'image, dans la même entrée d'historique. Supprimer une image citée laisse une erreur de validation visible. Le `mesh` choisit son image dans une liste. Une vignette montre l'image prise par l'aperçu.

L'aperçu lie les rôles des captures au sol témoin du chantier de la scène, visible, et le dit. Après un saut dans le temps, l'image est celle du moment où l'aperçu l'a dessinée.

## Risks / Trade-offs

- **Ombres des personnages** : elles n'apparaissent pas sur le sol de remplacement. Acceptable pour un effet court ; documenté.
- **Reflets** : le spéculaire est celui de la caméra de capture. Négligeable sur un sol mat.
- **Mémoire** : 1024 × 1024 coûte environ 4 Mo en 8 bits et 8 Mo en virgule flottante, plus la profondeur.
- **Finesse** : 40 m sur 1024 pixels donnent 4 cm par pixel. L'auteur choisit la taille.
- **Une image de plus à dessiner** au départ de l'effet, sur un groupe seulement.

## Migration Plan

Additif. Retour en arrière : retirer les clés.

## Open Questions

- Le crochet `StaticModelEffectDraw.TextureOverride` et la clé `surface` : à confirmer avec le chantier des éléments d'effet, dont le plan n'est pas encore écrit.
