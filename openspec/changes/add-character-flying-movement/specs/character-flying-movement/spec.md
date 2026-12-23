# Spec Delta

## Purpose

Décrire comment un personnage se déplace en trois dimensions, sans gravité ni sol, avec le contrôleur de personnage : choix du mode, intention, esquive, arrêts, collisions, état lisible et réglages.

## ADDED Requirements

### Requirement: Choix du mode de déplacement

Le contrôleur de personnage SHALL avoir un mode de déplacement, `Walking` ou `Flying`, lisible et modifiable en jeu. Le défaut SHALL être `Walking`. Un changement de mode SHALL conserver la position, la vitesse et la source de commande.

#### Scenario: Décollage

- **WHEN** un personnage au sol passe en `Flying`
- **THEN** il n'est plus au sol, son état est `Flying` et il ne tombe pas

#### Scenario: Retour à la marche en l'air

- **WHEN** un personnage en vol, loin du sol, repasse en `Walking`
- **THEN** son état est `Falling` et la gravité s'applique à la mise à jour suivante

#### Scenario: Saut ou échelle en cours

- **WHEN** un personnage passe en `Flying` pendant un `JumpMove` ou un `LadderMove`
- **THEN** ce mouvement est annulé et le personnage vole depuis sa position courante

#### Scenario: Commande désactivée puis rendue

- **WHEN** la source de commande d'un personnage en vol passe à `Disabled`, puis à `Player`
- **THEN** il reste immobile pendant `Disabled`, puis son état redevient `Flying`

### Requirement: Modes de marche inchangés

En mode `Walking`, le contrôleur SHALL donner exactement les mêmes positions, vitesses, états et événements qu'avant ce changement, pour les trois modes `Footprint`, `TriangleMover` et `HeadingDeflect`.

#### Scenario: Tests existants

- **WHEN** les tests existants du contrôleur et du déplacement de personnage sont lancés sans être modifiés
- **THEN** ils réussissent tous

### Requirement: Intention en trois dimensions

Le contrôleur SHALL accepter une intention en trois dimensions, exprimée dans le monde et de longueur 1 au plus. En vol, la vitesse visée SHALL être l'intention multipliée par la vitesse maximale de vol. En marche, seule sa partie horizontale SHALL compter.

#### Scenario: Montée en diagonale

- **WHEN** l'intention est (1, 1, 0) et la vitesse maximale de vol est 10
- **THEN** la vitesse atteinte a une longueur de 10, dans la direction (1, 1, 0)

#### Scenario: Intention à deux dimensions en vol

- **WHEN** une cinématique ou la navigation donne une intention à deux dimensions à un personnage en vol
- **THEN** il se déplace à l'horizontale, à hauteur constante

#### Scenario: Intention en trois dimensions en marche

- **WHEN** l'intention est (1, 1, 0) en `Walking`, avec Y vers le haut
- **THEN** le personnage marche vers +X et ne monte pas

### Requirement: Accélération et arrêt freiné

En vol, la vitesse SHALL rejoindre la vitesse visée à l'accélération de vol, ou au freinage de vol quand l'intention est nulle. La gravité, la vitesse de chute maximale, l'accroche au sol, la hauteur de marche et la vitesse d'une plateforme SHALL ne pas s'appliquer.

#### Scenario: Mise en vitesse

- **WHEN** un personnage immobile reçoit une intention de longueur 1, avec une vitesse de 10 et une accélération de 20
- **THEN** il atteint 10 en 0,5 seconde, après 2,5 unités

#### Scenario: Freinage

- **WHEN** l'intention devient nulle à la vitesse 10, avec un freinage de 40
- **THEN** le personnage s'arrête en 0,25 seconde, après 1,25 unité

#### Scenario: Immobile en l'air

- **WHEN** un personnage en vol n'a ni intention ni vitesse pendant 10 secondes, avec une gravité de 9,81
- **THEN** sa position ne change pas

#### Scenario: Demande de saut

- **WHEN** un saut est demandé en vol
- **THEN** il est ignoré, et ne part pas non plus au retour en `Walking`

### Requirement: Arrêt immédiat

L'arrêt immédiat SHALL annuler la vitesse, l'intention et l'esquive d'un personnage en vol, sans quitter le mode `Flying`.

#### Scenario: Arrêt en pleine vitesse

- **WHEN** l'arrêt immédiat est demandé à la vitesse maximale
- **THEN** la position ne change plus dès la mise à jour suivante, et l'état reste `Flying`

### Requirement: Esquive en trois dimensions

En vol, une esquive SHALL déplacer le personnage dans une direction quelconque, à la vitesse, pour la durée et avec le délai de reprise des réglages d'esquive existants. À la fin, la vitesse SHALL être limitée à la vitesse de sortie réglée, nulle par défaut.

#### Scenario: Esquive vers le haut

- **WHEN** une esquive part vers le haut, à 100 unités par seconde pendant 0,5 seconde, sans obstacle
- **THEN** le personnage monte de 50 unités, puis s'arrête

#### Scenario: Fin au milieu d'une mise à jour

- **WHEN** l'esquive se termine au milieu d'une mise à jour et que l'intention n'est pas nulle
- **THEN** le reste de cette mise à jour sert à accélérer depuis la vitesse de sortie

#### Scenario: Esquive refusée

- **WHEN** une esquive est demandée pendant une esquive, pendant le délai de reprise ou avec une durée nulle
- **THEN** elle est refusée et l'appelant le sait

### Requirement: Direction et annulation de l'esquive

Pendant une esquive en vol, l'appelant SHALL pouvoir changer sa direction sans changer sa vitesse ni sa durée restante. Il SHALL aussi pouvoir l'annuler, ce qui applique la vitesse de sortie et lance le délai de reprise.

#### Scenario: Virage

- **WHEN** la direction passe de +X à +Z à la moitié d'une esquive de 100 unités
- **THEN** le personnage parcourt 50 unités vers +X, puis 50 vers +Z

#### Scenario: Direction donnée sans esquive

- **WHEN** une direction d'esquive est donnée alors qu'aucune esquive n'est en cours
- **THEN** rien ne change et l'appelant sait que l'appel est refusé

#### Scenario: Annulation contre un mur

- **WHEN** le jeu annule l'esquive après avoir lu un contact
- **THEN** l'esquive est finie et le délai de reprise commence

### Requirement: Collisions et glissement en vol

En vol, le contrôleur SHALL être arrêté par les volumes que bloque son profil de collision, dans toutes les directions, et SHALL glisser le long d'eux. La sonde d'obstacles du jeu SHALL être consultée comme en marche. La vitesse SHALL perdre sa partie dirigée vers la surface touchée.

#### Scenario: Glissement contre un plafond

- **WHEN** un personnage vole en diagonale vers le haut contre un plafond horizontal
- **THEN** il reste sous le plafond et continue à l'horizontale

#### Scenario: Sol touché en vol

- **WHEN** un personnage en vol descend jusqu'à un sol
- **THEN** il s'arrête dessus, reste en `Flying` et ne déclenche pas d'événement d'atterrissage

#### Scenario: Mur mince à grande vitesse

- **WHEN** une esquive déplace le personnage de plus que l'épaisseur d'un mur en une mise à jour
- **THEN** il ne traverse pas le mur

### Requirement: Champ de collision ignoré en vol

En vol, le champ de collision du monde SHALL ne pas bloquer ni porter le personnage. Le moteur SHALL l'écrire une seule fois dans le journal pour chaque contrôleur concerné.

#### Scenario: Vol au-dessus du vide

- **WHEN** un personnage vole hors de la surface du champ de collision
- **THEN** son déplacement n'est pas bloqué

### Requirement: Volume de collision d'orientation fixe

En vol, le volume testé SHALL garder la même orientation que dans le mode `Footprint`, quelle que soit la rotation de l'entité ou de son modèle.

#### Scenario: Corps incliné

- **WHEN** l'entité est inclinée de 90 degrés et avance vers un mur
- **THEN** elle s'arrête à la même distance du mur que sans inclinaison

### Requirement: Contact lisible

Après chaque mise à jour, le contrôleur SHALL dire si un volume a été touché et donner la normale la plus opposée au déplacement demandé. Tant que le personnage pousse contre une surface, le contact SHALL être signalé à chaque mise à jour, à toute cadence.

#### Scenario: Mur de face

- **WHEN** le personnage pousse vers +X contre un mur pendant une seconde, à 144 mises à jour par seconde
- **THEN** après le premier contact, chaque mise à jour donne la normale (−1, 0, 0) et une vitesse nulle

#### Scenario: Mouvement libre

- **WHEN** rien n'est touché pendant une mise à jour
- **THEN** aucun contact n'est signalé et la normale est nulle

### Requirement: État lisible par les animations

Les données d'animation du contrôleur SHALL dire si le personnage vole et s'il esquive, et donner sa vitesse en trois dimensions, sa vitesse verticale et sa vitesse rapportée au maximum du vol. Les données existantes SHALL garder leur sens en marche.

#### Scenario: Montée verticale

- **WHEN** un personnage monte tout droit à sa vitesse maximale de vol
- **THEN** les données indiquent le vol, un mouvement en cours, une vitesse rapportée de 1 et une direction vers le haut

### Requirement: Indépendance de la cadence

Pour des ordres constants et sans obstacle, la position SHALL être la même à 30, 60 et 144 mises à jour par seconde, à 0,1 % de la distance près. Avec le pas fixe du système de déplacement et des ordres donnés à chaque pas, les positions SHALL être identiques après le même nombre de pas.

#### Scenario: Accélération, vitesse constante et esquive

- **WHEN** le même vol, puis la même esquive, sont joués à 30, 60 et 144 mises à jour par seconde
- **THEN** les positions aux mêmes instants diffèrent de moins de 0,1 % de la distance parcourue

#### Scenario: Esquive en courbe au pas fixe

- **WHEN** la direction de l'esquive est recalculée à chaque pas fixe, à 30, 60 et 144 images par seconde
- **THEN** les trajectoires sont identiques après le même nombre de pas

#### Scenario: Arrêt contre un mur

- **WHEN** le personnage vole droit vers un mur à 30, 60 et 144 mises à jour par seconde
- **THEN** les positions d'arrêt diffèrent de moins que la marge de contact

### Requirement: Réglages et fichiers

Les réglages de vol et le mode SHALL être enregistrés avec le composant et avoir un défaut quand ils sont absents. Une valeur égale au défaut SHALL ne pas être écrite. Une valeur invalide ou un mode inconnu SHALL être refusé au chargement avec un message clair.

#### Scenario: Fichier existant

- **WHEN** un monde sans réglage de vol est chargé puis enregistré
- **THEN** le personnage est en `Walking` et aucune clé de vol n'est ajoutée

#### Scenario: Personnage en vol dès le départ

- **WHEN** le fichier demande le mode `Flying`
- **THEN** le personnage vole dès la première mise à jour

#### Scenario: Reprise d'un état capturé

- **WHEN** l'état d'un personnage est capturé pendant une esquive en vol, puis restauré
- **THEN** le mode, la vitesse, la direction et la durée restante de l'esquive sont les mêmes

### Requirement: Réglages dans l'Inspecteur

L'Inspecteur SHALL montrer le mode de déplacement et les réglages du contrôleur de personnage. Chaque modification SHALL être annulable. Une valeur invalide SHALL être refusée sans changer le composant.

#### Scenario: Modification annulée

- **WHEN** l'auteur change la vitesse maximale de vol puis annule
- **THEN** l'ancienne valeur revient

#### Scenario: Rayon nul

- **WHEN** l'auteur saisit 0 comme rayon
- **THEN** la valeur est refusée et le composant garde l'ancienne
