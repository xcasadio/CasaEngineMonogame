# Spec Delta

## Purpose

Décrire la forme, la vitesse et le virage d'un déplacement joué par une cutscene, pour obtenir un trajet souple avec peu de points.

## ADDED Requirements

### Requirement: Champs facultatifs de FollowPath

FollowPath SHALL accepter `shape` (`Linear` par défaut, ou `Smooth`), `ease` (`None` par défaut, `In`, `Out` ou `InOut`) et `turn_seconds` (0 par défaut, fini et supérieur ou égal à zéro), et SHALL ne pas écrire un champ à sa valeur par défaut ; le format reste en version 2.

#### Scenario: Fichier existant

- **WHEN** un fichier sans ces champs est lu, joué puis enregistré
- **THEN** le mouvement et le fichier sont ceux d'avant ce changement

#### Scenario: Valeur inconnue

- **WHEN** `shape` vaut `"Round"`
- **THEN** la validation produit une erreur sur `shape`

#### Scenario: Durée de virage négative

- **WHEN** `turn_seconds` vaut -1
- **THEN** la validation produit une erreur sur `turn_seconds`

### Requirement: Heures des points respectées

Quels que soient `shape` et `ease`, l'entité SHALL être exactement sur chaque point à l'heure de ce point, et la position à une heure donnée SHALL dépendre seulement des données de l'action et de cette heure.

#### Scenario: Deux cadences

- **WHEN** le même chemin est joué à 30 puis à 144 mises à jour par seconde
- **THEN** la position à une même heure est la même

#### Scenario: Aller à un instant

- **WHEN** l'aperçu va directement à 1,5 s puis y arrive en lecture
- **THEN** la position est la même, à l'arrondi du pas près

#### Scenario: Événement d'un point

- **WHEN** un point porte un événement et que `shape` vaut `Smooth`
- **THEN** l'événement est émis à l'heure du point, une fois, comme pour un chemin droit

### Requirement: Chemin souple

Avec `shape` à `Smooth`, le trajet SHALL passer par tous les points sans angle entre deux segments ; sa hauteur SHALL rester, sur chaque segment, entre celles des deux points de ce segment.

#### Scenario: Points très inégalement espacés

- **WHEN** deux points proches sont suivis d'un point éloigné
- **THEN** le trajet ne forme pas de boucle entre les deux points proches

#### Scenario: Marche puis montée

- **WHEN** deux points sont au sol et les deux suivants un mètre plus haut
- **THEN** le trajet ne passe jamais sous le sol entre les deux premiers points

#### Scenario: Deux points seulement

- **WHEN** le chemin a deux points
- **THEN** le trajet est la ligne droite entre eux

### Requirement: Vitesse le long du chemin

Avec `shape` à `Smooth` ou un `ease` autre que `None`, la vitesse SHALL varier sans saut aux points intermédiaires et l'entité SHALL ne jamais reculer sur son trajet ; `In` part de l'arrêt, `Out` finit à l'arrêt, `InOut` fait les deux.

#### Scenario: Heures proportionnelles aux distances

- **WHEN** `ease` vaut `None` et que les heures des points sont proportionnelles à la distance parcourue
- **THEN** la vitesse est constante

#### Scenario: Attente sur place

- **WHEN** deux points qui se suivent ont la même position
- **THEN** l'entité s'arrête entre leurs deux heures puis repart

### Requirement: Virage progressif

Avec `orient` à `Path` et `turn_seconds` positif, l'orientation SHALL tourner d'une direction à la suivante sur cette durée, centrée sur le changement, par le plus court ; avec 0, elle SHALL suivre à chaque instant la direction du trajet.

#### Scenario: Angle droit

- **WHEN** un chemin droit tourne de 90° au point 2, à 1 s, avec `turn_seconds` à 0,5
- **THEN** l'entité a tourné de 0° à 0,75 s, de 45° à 1 s et de 90° à 1,25 s

#### Scenario: Valeur absente

- **WHEN** `turn_seconds` est absent et que `shape` est `Linear`
- **THEN** l'entité tourne d'un coup au point, comme avant

### Requirement: Courbe smooth d'AnimateTransform

Les pistes d'AnimateTransform SHALL accepter la courbe `smooth`, pour la piste ou pour une clé : la valeur passe les clés intermédiaires sans saut de vitesse, et chaque composante reste entre les valeurs des deux clés du segment.

#### Scenario: Échelle toujours positive

- **WHEN** une piste d'échelle `smooth` a toutes ses clés au-dessus de zéro
- **THEN** l'échelle reste au-dessus de zéro à tout instant

#### Scenario: Deux tours

- **WHEN** une rotation `smooth` a deux clés, 0° et 720°
- **THEN** l'objet fait deux tours à vitesse constante

#### Scenario: Fichier d'effet visuel

- **WHEN** un fichier `.vfx` porte la courbe `smooth`
- **THEN** son chargement la signale comme une valeur non permise, et l'éditeur d'effets ne la propose pas

### Requirement: Répartir les heures

L'éditeur SHALL offrir une commande qui répartit les heures des points intermédiaires d'un FollowPath selon la distance parcourue, sans changer la première, la dernière ni aucune position, en une entrée d'annulation.

#### Scenario: Vitesse régulière

- **WHEN** l'utilisateur lance la commande sur un chemin `Smooth` sans `ease`
- **THEN** la vitesse jouée est constante

#### Scenario: Points confondus

- **WHEN** deux points qui se suivent ont la même position
- **THEN** la commande est refusée avec un message, car leurs heures deviendraient égales

### Requirement: Personnage à contrôleur

Un chemin `Smooth` SHALL être joué sur une entité à contrôleur de personnage par la même règle qu'un chemin droit : contrôleur suspendu pendant l'action, hauteur imposée par le trajet, mode rendu à la fin.

#### Scenario: Fin du chemin

- **WHEN** le chemin se termine, échoue ou est arrêté
- **THEN** le contrôleur retrouve le mode qu'il avait au début

### Requirement: Jeu sans allocation

Poser l'entité à chaque mise à jour SHALL ne rien allouer, pour toutes les valeurs de `shape`, `ease` et `turn_seconds` et pour la courbe `smooth`.

#### Scenario: Mesure

- **WHEN** un chemin `Smooth` adouci avec virage progressif est joué après son démarrage
- **THEN** la mesure des octets alloués par les mises à jour du trajet est zéro
