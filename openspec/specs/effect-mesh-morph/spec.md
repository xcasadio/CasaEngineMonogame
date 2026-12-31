# effect-mesh-morph Specification

## Purpose

Définir la lecture des cibles de morphing d'un glTF par les maillages d'effet : import, données, horloge, passes de rendu et limites.

## Requirements

### Requirement: Import des cibles de morphing

L'import d'un glTF sans squelette SHALL écrire dans le `.staticModel` les écarts `POSITION` et `COLOR_0` de chaque cible, sans limite du nombre de cibles, et chaque animation de poids comme un clip. Un fichier dont les seules animations sont des poids MUST être importé comme modèle statique.

Source : ADR-0410

#### Scenario: Suite de cent formes

- **WHEN** un glTF porte 100 cibles et une animation de 100 clés dont chacune donne le poids 1 à une seule cible
- **THEN** le modèle porte 100 cibles et un clip dont chaque clé ne garde qu'un poids

#### Scenario: Attribut non joué

- **WHEN** une cible porte des écarts `TEXCOORD_0`
- **THEN** l'import réussit, un seul avertissement nomme le fichier et l'attribut, et les positions sont lues

#### Scenario: Modèle à squelette

- **WHEN** un glTF porte un squelette et des cibles
- **THEN** il est importé comme avant, et un avertissement dit que ses cibles ne sont pas lues

### Requirement: Données de morphing du modèle

Les données de morphing d'un `.staticModel` SHALL être facultatives et écrites en texte. Un modèle sans cible MUST garder ses octets. Un nombre d'écarts, un indice, un nœud ou une valeur invalide MUST faire refuser le modèle avec son chemin.

Source : ADR-0410

#### Scenario: Cible incomplète

- **WHEN** une cible sans `vertices` donne moins d'écarts que le maillage n'a de sommets
- **THEN** le chargement échoue avec le nom du maillage et de la cible

### Requirement: Lecture d'un clip de morphing

Un élément `mesh` SHALL accepter `morph` avec `clip`, `speed`, `loop` et `start_seconds`. La forme dessinée MUST être celle de base plus la somme des écarts multipliés par leurs poids, au temps `start_seconds + âge × speed` du clip. Sans `loop`, la dernière forme SHALL être tenue.

Source : ADR-0410

#### Scenario: Entre deux formes

- **WHEN** deux clés voisines donnent le poids 1 à deux cibles différentes et que le temps est à mi-chemin
- **THEN** chaque sommet est au milieu de ses deux positions

#### Scenario: Poids hors de 0 à 1

- **WHEN** deux cibles ont les poids −1 et 1,5
- **THEN** la position est la base, moins l'écart de la première, plus 1,5 fois celui de la seconde, sans bornage

#### Scenario: Couleur bornée

- **WHEN** le mélange donne à une composante de couleur une valeur supérieure à 1
- **THEN** elle est dessinée à 1

#### Scenario: Clip absent

- **WHEN** le modèle n'a pas le clip nommé
- **THEN** l'effet ne part pas et le message nomme l'élément, le modèle et le clip

### Requirement: Indépendance des éléments

Deux éléments qui jouent le même modèle à deux temps différents MUST avoir chacun leur forme, et le modèle partagé MUST rester inchangé.

Source : ADR-0410

#### Scenario: Deux éclats décalés

- **WHEN** deux éléments du même modèle partent à 0,2 s d'écart
- **THEN** chacun montre la forme de son âge

### Requirement: Horloge, vues et coût du morphing

Sur une horloge de rendu, le temps du clip MUST être interpolé entre les deux derniers pas, sans être replié, et le clip évalué à ce temps. Toutes les vues d'une image MUST montrer la même forme. Un pas ou un dessin MUST n'allouer aucune mémoire, et le mélange SHALL être fait au plus une fois par image et par maillage.

Source : ADR-0410, ADR-0378

#### Scenario: Deux vues

- **WHEN** deux caméras dessinent le même élément dans la même image
- **THEN** le mélange n'est fait qu'une fois et les deux vues montrent la même forme

#### Scenario: Pas qui boucle

- **WHEN** un clip en boucle de 1 s passe de 0,95 s à 1,05 s entre deux pas et que l'image est dessinée à mi-intervalle
- **THEN** elle montre la forme du temps 0 du clip, et au quart de l'intervalle celle de 0,975 s

#### Scenario: Clé STEP sur un pas

- **WHEN** une clé `STEP` tombe exactement sur un pas
- **THEN** la forme d'avant est dessinée pendant tout l'intervalle, et celle de la clé quand il s'achève

### Requirement: Même forme dans toutes les passes

Toute passe qui dessine l'élément MUST lire les mêmes sommets déformés, sans code de déformation dans un shader.

Source : ADR-0410

#### Scenario: Maillage opaque déformé

- **WHEN** un maillage qui se déforme est dessiné dans la file opaque, avec la passe de profondeur active
- **THEN** la profondeur et la couleur ont la même forme

### Requirement: Limites d'un maillage qui se déforme

L'élément MUST rester dessiné tant qu'une partie de sa forme courante est dans la vue, même quand sa forme de base n'y est pas.

Source : ADR-0410

#### Scenario: Éclatement large

- **WHEN** les morceaux entrent dans la vue alors que la forme de base est dehors
- **THEN** ils sont dessinés
