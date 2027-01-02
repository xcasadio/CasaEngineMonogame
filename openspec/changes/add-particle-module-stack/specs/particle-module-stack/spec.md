# Spec Delta

## Purpose

Décrire un émetteur de particules comme une pile ordonnée de modules : ce que l'on peut y changer, l'ordre d'exécution garanti, le format et l'édition, sans changer les effets existants.

## ADDED Requirements

### Requirement: Pile de modules

Un émetteur SHALL avoir une pile de modules répartis en quatre sections : Émission, Naissance, Mise à jour, Dessin. Les modules `particle`, `move` et `draw` MUST toujours être présents, une fois et actifs. Tout autre module SHALL pouvoir être ajouté, dupliqué si son type admet plusieurs exemplaires, retiré, coupé et déplacé dans son groupe.

#### Scenario: Deux exemplaires

- **WHEN** un émetteur a deux modules `size_over_life`
- **THEN** la taille d'une particule est sa taille de départ multipliée par les deux courbes

#### Scenario: Module coupé

- **WHEN** un module `orbit` est coupé
- **THEN** les particules se comportent comme si ce module n'était pas dans la pile, et ses réglages sont gardés dans le fichier

#### Scenario: Type limité à un exemplaire

- **WHEN** un fichier a deux modules `shape` dans le même émetteur
- **THEN** le chargement est refusé avec le chemin du second

### Requirement: Ordre garanti

Les groupes SHALL s'exécuter dans l'ordre : forces, déplacement, après le déplacement, aspect. Dans un groupe, les modules SHALL s'exécuter dans l'ordre de la pile.

#### Scenario: Orbite puis radiale

- **WHEN** on échange un module `orbit` et un module `radial` d'axes ou de centres différents
- **THEN** le second part de la position laissée par le premier, dans le nouvel ordre

### Requirement: Ordre des tirages

Les tirages au sort MUST suivre un rang fixe par tirage, indépendant de la place du module. Les cinq types de force (`attraction`, `vortex`, `directional`, `orbit`, `radial`) MUST former une seule famille de tirage, tirée dans l'ordre de la pile. La conversion, l'écriture et l'éditeur MUST garder l'ordre relatif des forces d'un groupe à l'autre.

#### Scenario: Déplacer sans redistribuer

- **WHEN** on déplace un module `flip` au-dessus d'un module `add_velocity`
- **THEN** chaque particule garde les mêmes valeurs tirées, au bit près

#### Scenario: Ancien fichier aux forces mêlées

- **WHEN** un fichier d'ancienne version liste une force `orbit` puis une force `attraction`, toutes deux à intensité variable, et qu'il est converti, enregistré puis relu
- **THEN** les deux modules gardent cet ordre et chaque particule garde les mêmes intensités, au bit près

#### Scenario: Déplacer une force

- **WHEN** on change l'ordre relatif de deux modules de force à intensité variable
- **THEN** leurs intensités sont redistribuées entre les particules, comme en réordonnant la liste des forces d'aujourd'hui

### Requirement: Fichiers existants identiques

Un `.particle` d'une version antérieure à celle de la pile SHALL se charger sans être réécrit et donner les mêmes particules, le même ordre de dessin, les mêmes limites et les mêmes paquets de dessin, au bit près, en temps écoulé et par pas entiers. Une clé absente MUST prendre la valeur par défaut qu'elle avait.

#### Scenario: Chaque fichier du dépôt

- **WHEN** chaque `.particle` de `Projects/` est joué avec la même graine avant et après le changement
- **THEN** les empreintes des particules, de l'ordre des vivantes et de l'état du hasard sont égales à chaque pas

#### Scenario: Morts mêlées

- **WHEN** au même pas une particule meurt au sol et une autre de vieillesse
- **THEN** l'ordre des particules restantes et les rebonds tirés ensuite sont ceux d'avant le changement

### Requirement: Format de la pile

Un émetteur SHALL s'écrire avec une liste `modules`, dans une nouvelle version de `.particle`. Un enregistrement MUST écrire cette version. `modules` dans une version plus ancienne, un ancien objet fixe dans la nouvelle ou un `type` inconnu MUST être refusé avec son chemin.

#### Scenario: Aller-retour

- **WHEN** un effet en nouvelle version est lu puis enregistré sans modification
- **THEN** les octets du fichier sont les mêmes

#### Scenario: Mélange refusé

- **WHEN** un fichier en nouvelle version contient un objet `simulation`
- **THEN** le chargement est refusé et l'erreur nomme `emitters[0].simulation`

### Requirement: Rien n'est perdu à la lecture de la nouvelle version

La lecture d'un fichier en nouvelle version MUST refuser avec son chemin ce que l'enregistrement suivant laisserait tomber : une clé inconnue de la racine, d'un émetteur, d'une règle de sous-émission, d'un module ou de l'objet d'un réglage, une courbe sans clé et une clé de courbe ou de dégradé incomplète.

#### Scenario: Faute de frappe

- **WHEN** une clé de courbe s'écrit `vlaue` au lieu de `value`
- **THEN** le chargement est refusé et l'erreur nomme cette clé

### Requirement: Enregistrer un ancien fichier sans changer l'image

Un `.particle` de toute version encore lue SHALL pouvoir être ouvert dans l'éditeur et enregistré dans la nouvelle version sans changer son image : mêmes particules, même ordre de dessin, mêmes limites et mêmes paquets, au bit près, pour chaque champ que sa version accepte. L'ouvrir sans l'enregistrer MUST ne rien écrire.

#### Scenario: Fichier de convertisseur en version 2 ou 3

- **WHEN** un fichier de version 2 ou 3 est ouvert dans l'éditeur, enregistré, puis relu
- **THEN** le fichier est en nouvelle version et, avec la même graine, ses empreintes sont celles du fichier d'origine à chaque pas, en temps écoulé et par pas entiers

#### Scenario: Toutes les versions, tous les champs

- **WHEN** le même essai est fait pour chaque version lue, chaque champ de cette version étant à son tour absent, puis à une valeur autre que son défaut
- **THEN** les empreintes sont égales dans chaque cas

#### Scenario: Ouvert sans enregistrer

- **WHEN** un ancien fichier est ouvert puis fermé sans modification
- **THEN** ses octets ne changent pas et l'éditeur ne le dit pas modifié

### Requirement: Coût du calcul

La lecture d'un effet MUST ne rien allouer par pas ni par image, quels que soient les modules. Le calcul MUST ne faire aucun appel virtuel par particule. Son temps SHALL être mesuré avant et après sur les mêmes effets, et un écart de plus de 5 % au-delà du bruit MUST arrêter le travail pour décision.

#### Scenario: Pile complète

- **WHEN** un émetteur de 1 000 particules avec un exemplaire de chaque module joue 600 pas
- **THEN** aucun octet n'est alloué

### Requirement: Édition de la pile

L'éditeur SHALL montrer la pile dans l'Inspector et dans System Overview. Ajouter, dupliquer, retirer, couper, déplacer et régler un module SHALL être chacun une entrée d'annulation. Chaque réglage d'un module SHALL avoir une ligne. L'aperçu SHALL revenir au même instant.

#### Scenario: Annuler un ajout

- **WHEN** l'auteur ajoute un module `vortex` puis annule
- **THEN** la pile, l'aperçu et l'état « modifié » sont ceux d'avant l'ajout

#### Scenario: Module non ajoutable

- **WHEN** un émetteur a déjà un module `ground`
- **THEN** la liste d'ajout le montre indisponible, avec la raison

### Requirement: Retrait d'un émetteur visé

Retirer un émetteur SHALL retirer, dans la même entrée d'annulation, les règles de sous-émetteur des autres émetteurs qui le visent, et la ligne d'état SHALL dire combien de règles sont parties et de quels émetteurs.

#### Scenario: Cible retirée puis annulation

- **WHEN** l'auteur retire un émetteur visé par la règle d'un autre, puis annule
- **THEN** l'effet s'enregistre après le retrait, et l'annulation remet l'émetteur et la règle

### Requirement: Pas de modification pendant un Play

Pendant une session de Play, où l'historique est suspendu, une modification de l'effet SHALL être refusée avec un message et SHALL laisser l'effet inchangé.

#### Scenario: Réglage pendant un Play

- **WHEN** une valeur est changée pendant un Play, dans l'Inspector ou par une commande à distance
- **THEN** l'effet garde sa valeur, n'est pas marqué modifié et l'historique ne change pas

### Requirement: Commande à distance de la pile

`particle.get` SHALL rendre les modules de chaque émetteur avec leurs clés. Une commande SHALL pouvoir ajouter, retirer, déplacer, couper et régler un module, avec les mêmes bornes et la même annulation que l'Inspector.

#### Scenario: Adresse inconnue

- **WHEN** une commande vise `emitter0.modules[12].rate` et que ce module n'existe pas
- **THEN** elle échoue, nomme l'adresse et ne change rien
