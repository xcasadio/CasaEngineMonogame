## ADDED Requirements

### Requirement: Vecteur sur deux niveaux quand la place manque
La ligne d'un vecteur de l'Inspector SHALL montrer le nom au-dessus et les valeurs dessous sur toute la largeur quand un axe n'a pas la place d'environ cinq caractères à droite du nom, et SHALL garder la forme sur une ligne sinon. La décision SHALL compter la largeur de l'ascenseur, qu'il soit visible ou non. Les autres lignes SHALL NOT changer de forme.

#### Scenario: panneau étroit
- **WHEN** l'Inspector est rétréci jusqu'à ne plus laisser cinq caractères par axe
- **THEN** les lignes de vecteurs passent sur deux niveaux et les valeurs simples restent sur une ligne

#### Scenario: saisie en cours
- **WHEN** la largeur change pendant qu'un axe est en cours de saisie
- **THEN** le champ garde le focus, son texte et son curseur

#### Scenario: trait tiré
- **WHEN** l'utilisateur tire le trait de la colonne des noms
- **THEN** la forme des lignes ne change qu'au relâchement

#### Scenario: toutes les lignes empilées
- **WHEN** toutes les lignes visibles sont sur deux niveaux
- **THEN** la colonne des noms se règle encore à la souris, en tirant au bout d'une ligne de nom

### Requirement: Noms coupés signalés
Un nom qui ne tient pas SHALL finir par « … » et SHALL montrer le nom entier en infobulle.

#### Scenario: nom trop long
- **WHEN** un nom dépasse la place disponible
- **THEN** il est raccourci avec « … » et l'infobulle le donne en entier
