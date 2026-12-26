# Design

## Context

Voir `proposal.md` et `specs/effect-mesh-texture-inputs/spec.md`. Décision enregistrée dans l'ADR-0414.

## Goals / Non-Goals

**Goals** : un défilement fluide, réglé par clés ; une entrée unique pour une texture produite pendant le jeu.

**Non-Goals** : produire cette texture ; un système général de paramètres de matériau.

## Decisions

### Piste `uv_offset`

1. **Loi.** `uv' = uv + décalage`, en tailles de texture : 1 fait un tour complet. La valeur n'est pas ramenée dans [0, 1], comme `uv_offset` d'un matériau (ADR-0324, D3). Un défilement constant s'écrit avec deux clés. La répétition vient du mode d'adressage du matériau d'origine, qui est conservé.
2. **Nouveau genre de piste `Vector2`**, écrit `{ "x", "y" }`. *Alternative :* deux pistes de nombres. *Rejetée :* un décalage est une seule valeur, comme `rotation` et `position`.
3. **Dessin interpolé.** Un défilement est un mouvement : sur une horloge de rendu, une piste `linear` ou `ease` est interpolée entre les deux derniers pas, comme la position de l'élément. Une piste `step` reste affichée par pas. À la naissance, les deux états sont égaux.
   - *Alternative :* par pas, comme la couleur. *Rejetée :* à 15 pas par seconde et 60 images par seconde, la texture saccade sur un objet qui glisse.
4. **Incompatible avec `flipbook`** : un décalage sortirait de la case et montrerait la voisine. La validation le refuse.

### Texture d'exécution

5. **Une propriété, `StaticModelEffectDraw.TextureOverride`.** `Resolve` la prend à la place de la texture de base quand elle n'est pas nulle, pour tous les emplacements, y compris un emplacement sans texture.
   - *Alternative :* un nom déclaré dans le `.vfx` et fourni par le jeu au lancement. *Rejetée :* le chantier des captures déclare déjà ses images nommées dans l'effet ; deux systèmes de noms feraient la même chose.
6. **Ce qui reste** : le facteur de couleur, l'échantillonneur, les coordonnées du maillage, les pistes et `uv_offset`.
7. **Appartenance.** Celui qui pose la texture la possède. Le moteur ne la copie pas et ne la libère pas.
8. **Texture libérée.** Le modèle reprend sa propre texture et un seul avertissement est écrit ; le dessin n'échoue pas.
9. **Horloge.** La propriété est lue au dessin ; elle n'est pas gardée par pas.
10. **Couleur.** La texture est lue comme toute texture de base, en couleurs d'affichage (ADR-0106). Une image linéaire n'est pas prévue ici : l'ADR-0413 des captures ajoutera un indicateur « image linéaire », posé avec `TextureOverride`. L'image capturée sera toujours opaque, sans alpha prémultiplié.

### Éditeur

11. `uv_offset` apparaît avec les autres pistes, dans l'inspecteur et dans la timeline. `TextureOverride` n'est pas un réglage d'asset et n'est pas montrée.

## Risks / Trade-offs

- **Saut de valeur** : dans une piste `linear`, un retour brusque à 0 s'affiche comme un défilement arrière pendant un pas. On laisse la valeur dépasser 1, ou on utilise `step`.
- **Mode `Clamp`** : la texture s'étire au bord. C'est celui du matériau ; la documentation le dit.
- **Une texture lue pendant qu'on dessine dedans** : interdit par la carte graphique. La documentation de la propriété le rappelle ; le chantier des captures écrit avant la passe qui lit.

## Migration Plan

Additif : la piste et la propriété sont nouvelles.
