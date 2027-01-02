# Conception

## Décision de forme

La forme d'une ligne de vecteur est une fonction des largeurs seules :

`valeurs = largeur de l'Inspector - ascenseur (16, toujours compté) - colonne des noms - trait (6) - remise à zéro (20) - marges et bords des cellules`

Un axe a `(valeurs - 4 × (n - 1)) / n` pixels. La ligne passe sur deux niveaux quand c'est moins que la largeur mesurée de `-3.25` plus l'habillage de la case (marque de couleur, bords, marges).

La hauteur des lignes n'entre pas dans le calcul : l'apparition de l'ascenseur ne change pas la décision, donc pas de clignotement ni de marge entre l'aller et le retour.

## Mise en page sans déplacer les éléments

La ligne garde les mêmes éléments, dans les mêmes parents : le côté d'ancrage de la zone du nom passe de gauche à haut (`MGDockPanel.SetDock`, interne), le trait reste au bout de la ligne du nom, la zone des valeurs prend le retrait du nom, la ligne d'erreur aussi. Rien n'est détaché : le champ en cours de saisie garde le focus, le texte et le curseur, et l'ordre de tabulation ne change pas.

La largeur n'est connue que pendant la passe de mise en page, où un changement de forme se perd (les parents se déclarent valides au retour de la passe). La forme est donc appliquée à la mise à jour suivante (`MGInspector.UpdateSelf`) : une image après le changement de largeur.

## Glissement du trait

Pendant qu'un trait est tiré, aucune ligne ne change de forme : la ligne tirée bougerait sinon sous la souris, ou sortirait de la vue. La forme est recalculée au relâchement, ou à la mise à jour suivante quand la ligne tirée est sortie de la vue et ne voit pas le relâchement.

Sur une ligne à deux niveaux, le trait est à la colonne des noms (après un nom plus long) et son dessin n'apparaît qu'au survol et pendant le glissement : la colonne reste réglable quand toutes les lignes sont empilées, et l'aspect au repos ne change pas.

Le libellé prend une largeur minimale et non préférée : le thème de l'éditeur dimensionne les textes d'après leur contenu, ce qui ignore la largeur préférée.

## Noms coupés

L'Inspector calcule la place du nom, coupe le texte et ajoute « … », seulement quand la largeur, la forme ou la graisse change : rien n'est alloué au repos. L'infobulle montre le nom entier, suivi de la description.

## Décisions

MGUI ADR-0074.
