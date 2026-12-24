## Decisions

- **Une règle, une place** : `Collision2d.GetRectangleCorners` donne les quatre coins du volume dans l'espace de saisie (pixels, Y vers le bas) ; corps et dessins en partent. Rotation nulle : les valeurs exactes d'avant, sans trigonométrie.
- **Unité et sens** : degrés (l'inspecteur de sprite borne la valeur à -360..360), horaire sur l'image, comme Tiled. L'éditeur ne montrait aucune rotation jusqu'ici.
- **Corps** : les axes du volume passent par la matrice dessinée (miroirs et rotations des parents compris). La taille suit la règle existante (échelle locale du composant, parents exclus), mesurée le long des axes tournés.
- **Limite** : sous une échelle non uniforme avec un angle non multiple de 90 degrés, l'image d'un rectangle tourné est un parallélogramme ; le corps reste une boîte qui suit le bord de la largeur.
- **Cercle** : la rotation autour du centre ne le change pas.
- **Tuiles** : la position est déjà retournée dans la cellule ; l'angle change de signe avec exactement un retournement. Une auto-tuile ignore les drapeaux.
- **Tiled** : centre = coin + rotation horaire de (l/2, h/2) ; `LocalPosition` = centre - (l/2, h/2).
