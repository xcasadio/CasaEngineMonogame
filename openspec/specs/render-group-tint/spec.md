# render-group-tint Specification

## Purpose

Définir la teinte d'un groupe de rendu : marquage des composants, contributions et loi de la teinte, élément `group_tint`, action `TintGroup` et réglage dans l'éditeur.

## Requirements

### Requirement: Marqueur de groupe

Le moteur SHALL fournir un composant « Render Group » avec un nom `group`. Le groupe d'un modèle SHALL être celui du premier marqueur trouvé en remontant de son entité vers ses parents. Un `group` vide SHALL exclure les modèles qui en dépendent.

#### Scenario: Enfant du décor

- **WHEN** une entité marquée `scenery` a un enfant sans marqueur
- **THEN** les modèles de l'enfant appartiennent à `scenery`

#### Scenario: Enfant exclu

- **WHEN** cet enfant porte un marqueur dont `group` est vide
- **THEN** ses modèles n'appartiennent à aucun groupe

### Requirement: Contributions de teinte

Le moteur SHALL garder, par groupe, une liste ordonnée de contributions couleur et quantité, chacune tenue par une poignée. Il SHALL les appliquer dans l'ordre de leur création. Retirer une contribution SHALL rendre exactement l'image des contributions restantes. Une poignée périmée SHALL être sans effet.

#### Scenario: Deux sources

- **WHEN** deux sources teintent le même groupe et que la première se retire
- **THEN** seule la teinte de la seconde reste, et le retrait de la seconde rend l'image d'origine

#### Scenario: Monde vidé

- **WHEN** le monde est vidé pendant une teinte
- **THEN** toutes les contributions sont retirées

### Requirement: Loi de la teinte

Le moteur SHALL dessiner chaque surface d'un groupe par `texel × lerp(modulation, couleur, quantité)`, en couleurs d'affichage, avant le décodage linéaire. Il SHALL l'appliquer aux modèles statiques des matériaux du moteur et aux modèles à squelette, après la teinte de base du composant. L'alpha, la profondeur, les ombres et la lumière ajoutée ne SHALL pas changer. Sans contribution, l'image SHALL être identique au bit près.

#### Scenario: Décor noir

- **WHEN** un groupe mat reçoit du noir à la quantité 1
- **THEN** ses surfaces sont noires, et les modèles hors du groupe sont inchangés

#### Scenario: Cible grise à pleine quantité

- **WHEN** un groupe texturé reçoit un gris à la quantité 1
- **THEN** chaque surface vaut sa texture multipliée par ce gris, et la texture reste visible

#### Scenario: Modèle d'effet

- **WHEN** un effet dessine un modèle sous une entité du groupe
- **THEN** ce modèle garde ses couleurs

#### Scenario: Shader de projet

- **WHEN** un matériau du groupe utilise un shader qui ne déclare pas la teinte
- **THEN** il se dessine sans teinte et une seule note nomme le matériau

### Requirement: Élément group_tint

Le format `.vfx` SHALL accepter un élément `group_tint` avec `group`, une piste `tint_color` et une piste `tint_amount`, tous obligatoires. L'élément SHALL teinter le groupe de son début à sa fin, puis retirer sa contribution, y compris à un arrêt. Un fichier sans cet élément SHALL être réécrit à l'identique.

#### Scenario: Couleur changée à pleine quantité

- **WHEN** `tint_amount` reste à 1 et que `tint_color` passe d'une clé à la suivante
- **THEN** le groupe change de couleur sans que la quantité bouge

#### Scenario: Effet arrêté

- **WHEN** l'effet est arrêté au milieu de sa rampe
- **THEN** le groupe retrouve ses couleurs au dessin suivant

#### Scenario: Version trop ancienne

- **WHEN** un fichier de version 10 porte un élément `group_tint`
- **THEN** la lecture le refuse, avec le chemin de l'élément et la version requise

### Requirement: Action TintGroup

Le moteur SHALL fournir l'action de cutscene TintGroup (`group`, `color`, `amount`, `seconds`, `interpolation`), bloquante pendant `seconds` sur l'horloge de la lecture. Elle SHALL partir de la valeur courante de la lecture pour ce groupe et atteindre la cible exacte. Une action plus récente SHALL remplacer seulement les propriétés qu'elle donne. La teinte SHALL être retirée à toute fin de la lecture.

#### Scenario: Nouvelle cible en cours de rampe

- **WHEN** un TintGroup commence pendant qu'un autre amène le même groupe vers le noir
- **THEN** la teinte repart de la valeur atteinte, sans saut, et l'ancienne action n'écrit plus

#### Scenario: Couleur changée pendant une rampe de quantité

- **WHEN** un TintGroup sans `amount` change la couleur pendant qu'un autre amène la quantité de 0 à 1
- **THEN** la quantité continue sa rampe jusqu'à 1, et la couleur va vers sa nouvelle cible

#### Scenario: Pas de l'horloge du jeu

- **WHEN** un TintGroup de quantité 1 et de 0,2 seconde joue à 10 pas par seconde
- **THEN** la quantité vaut exactement 1 au bout de deux pas, et un pas retenu ne la change pas

#### Scenario: Ni couleur ni quantité

- **WHEN** un TintGroup n'a ni `color` ni `amount`
- **THEN** la validation produit une erreur

### Requirement: Teinte au temps de rendu

Le moteur SHALL dessiner la teinte d'un directeur muni d'une horloge de rendu au pas dessiné, comme les valeurs de matériau des modèles à squelette. Il ne SHALL rien allouer par pas ni par dessin.

#### Scenario: Personnage et décor ensemble

- **WHEN** une même cutscene pose un personnage et teinte le décor sur une horloge de rendu
- **THEN** la teinte du pas k est dessinée avec la pose du pas k

### Requirement: Réglage dans l'éditeur

L'éditeur SHALL permettre d'ajouter, de régler, d'annuler, d'enregistrer et de prévisualiser le composant, l'élément `group_tint` et l'action TintGroup.

#### Scenario: Aperçu d'un effet

- **WHEN** l'aperçu ouvre un effet qui teinte un groupe
- **THEN** le sol témoin montre la teinte, et le modèle témoin garde ses couleurs
