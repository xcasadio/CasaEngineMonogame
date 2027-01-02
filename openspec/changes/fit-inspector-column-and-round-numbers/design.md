# Conception

## Maquette

Double-clic sur le trait (`|`) :

```text
Avant                                 Après
Posit… |[0      ][0      ][0    ]     Position     |[0    ][0    ][0    ]
Model… |[ground_ground1      ][▢]     Model Asset  |[ground_ground1 ][▢]
```

Arrondi (valeurs lues dans la capture `inspector-etroit-essai-6.png`) :

```text
Affiché aujourd'hui   Affiché au repos   Champ avec le focus
-6.1237245            -6.12372           -6.1237245
4.999999              5                  4.999999
45.000004             45                 45.000004
0.41500002            0.415              0.41500002
0.00001234            1.234E-05          1.234E-05
1234567               1234567            1234567
```

La dernière colonne est le texte que le champ montre aujourd'hui (`ToString` invariant).

## Arrondi

- Valeur absolue inférieure à 100000 : six chiffres significatifs (`G6`). Un nombre très petit passe en notation scientifique et ne devient jamais `0`.
- De 100000 à moins de 1e9 : la partie entière n'est pas arrondie (`0.#`).
- Au-delà : `G6`.
- Les types entiers ne changent pas.
- `NumericField` arrondit déjà à `G7` (`CasaEngine.Editor/Controls/NumericField.cs:125`) ; `G7` garderait `4.999999`, d'où `G6`.

## Aucune écriture par l'affichage

`InspectorTextField.CommitText` ne valide rien quand le texte est égal au dernier texte montré (`InspectorValueEditors.cs`). Le champ retient les deux textes : à la prise de focus il montre le texte complet, qui devient le texte de référence ; à la perte de focus sans saisie il remet le texte arrondi. Un clic, une tabulation ou un enregistrement ne valident donc rien. Un rafraîchissement pendant que le champ a le focus montre le texte complet. Le texte complet n'est formaté qu'à la prise de focus ; le formatage reste limité aux valeurs qui changent.

## Double-clic

- La largeur visée est le plus grand, sur les lignes dépliées et filtrées à un nom qui gardent ce nom à côté de la valeur à cette largeur, de : retrait de la ligne + flèche + largeur mesurée du nom entier. Les titres de catégorie n'ont pas de colonne de valeur et ne comptent pas. Les noms des lignes à deux niveaux disposent déjà de toute la largeur et ne comptent pas.
- La valeur est écrite dans `LabelColumnWidth`, que les bornes existantes limitent ; l'événement existant fait la mémorisation.
- Un double-clic sans mouvement ne démarre pas de glissement. Pas d'allocation hors du geste.
- La forme des lignes est recalculée à la mise à jour suivante, comme après un glissement : une colonne plus large peut faire passer un vecteur sur deux niveaux.

## Réalisation

- Un curseur placé à la fin par un clic reste à la fin quand le texte complet remplace le texte arrondi.
- Le nombre optionnel du moteur emploie la même règle, interne à MGUI : `CasaEngine.Editor` est ajouté à `InternalsVisibleTo`, sans API publique nouvelle ; `AssetSelector.OnThemeChanged` devient `protected internal`.
