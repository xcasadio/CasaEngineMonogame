# Spec Delta

## Purpose

Décrire comment la boîte de dialogue du moteur présente une ligne : frappe progressive réglée en caractères par seconde et par le balisage de la ligne, placement ancré sur un point du monde avec sa queue, ouverture et fermeture animées en secondes.

## ADDED Requirements

### Requirement: Texte entier par défaut

La boîte SHALL afficher la ligne entière dès qu'elle est posée tant que la vitesse de frappe vaut 0, sa valeur par défaut, comme avant ce changement.

#### Scenario: Projet existant

- **WHEN** une ligne est montrée par une boîte dont la vitesse n'a pas été réglée
- **THEN** tous ses caractères sont visibles à la première image et la frappe est déjà terminée

### Requirement: Frappe en caractères par seconde

Avec une vitesse c strictement positive, la boîte SHALL rendre visibles les caractères de la ligne au rythme de c caractères par seconde de temps écoulé, le nom de l'orateur étant visible dès le départ. Le nombre de caractères visibles à un instant donné SHALL ne dépendre que du temps écoulé depuis le début de la frappe, pas de la cadence des mises à jour.

#### Scenario: Vitesse constante

- **WHEN** une ligne de 30 caractères est tapée à 60 caractères par seconde et que 0,25 seconde s'est écoulée
- **THEN** 15 caractères sont visibles

#### Scenario: Indépendance de la cadence

- **WHEN** la même ligne est tapée avec des mises à jour de 1/60 puis de 1/144 de seconde
- **THEN** le nombre de caractères visibles est le même aux mêmes instants

### Requirement: Mise en page du texte complet

La frappe SHALL cacher les caractères non encore révélés sans changer la mise en page : les retours à la ligne et la taille de la boîte sont ceux du texte complet dès le premier caractère.

#### Scenario: Pas de saut de ligne pendant la frappe

- **WHEN** une ligne qui tient sur deux lignes est tapée
- **THEN** la position de chaque caractère visible ne change pas entre le début et la fin de la frappe

### Requirement: Vitesse locale par balisage

Un attribut `speed` de la ligne, de valeur c strictement positive en caractères par seconde, SHALL fixer la vitesse de frappe des caractères qu'il couvre ; hors de sa plage, la vitesse de la boîte s'applique.

#### Scenario: Plage plus lente

- **WHEN** la ligne contient `[speed=10]abc[/speed]` et que la vitesse de la boîte est 60
- **THEN** les trois caractères `abc` sont révélés à 10 caractères par seconde, les autres à 60

#### Scenario: Vitesse invalide

- **WHEN** un attribut `speed` vaut 0, est négatif ou n'est pas un nombre, quelle que soit la vitesse de la boîte
- **THEN** la ligne est refusée avec une erreur qui nomme l'attribut et sa valeur, levée vers l'appelant qui montre la ligne avant que l'état du dialogue, sa ligne courante ou un événement ne change

### Requirement: Pause par balisage

Un attribut auto-fermant `pause` de valeur s, en secondes, positive ou nulle, SHALL suspendre la frappe pendant s secondes à sa position dans le texte.

#### Scenario: Pause au milieu

- **WHEN** la ligne contient `ab[pause=0.5/]cd` tapée à 10 caractères par seconde
- **THEN** `ab` est visible à 0,2 s, `c` n'apparaît qu'à 0,8 s

#### Scenario: Pause en fin de ligne

- **WHEN** la ligne `abc[pause=1/]` est tapée à 10 caractères par seconde
- **THEN** `abc` est visible à 0,3 s et la fin de la frappe n'est signalée qu'à 1,3 s

### Requirement: Espace fixe par balisage

Un attribut auto-fermant `space` de valeur n, nombre entier de 1 à 9999, SHALL devenir à sa position un espace horizontal de n pixels de mise en page dans le texte de la boîte, sans compter de caractère pour la frappe. Une autre valeur SHALL refuser la ligne comme une vitesse invalide.

#### Scenario: Espace transmis au texte

- **WHEN** la ligne `Hi[space=8/]there` est tapée à 60 caractères par seconde
- **THEN** le texte de la boîte contient un espace de 8 pixels entre `Hi` et `there`, et la frappe compte 7 caractères

#### Scenario: Espace invalide

- **WHEN** un attribut `space` vaut 0, plus de 9999, un nombre décimal ou n'est pas un nombre
- **THEN** la ligne est refusée avec une erreur qui nomme l'attribut et sa valeur, avant que l'état du dialogue ne change

### Requirement: Fin et saut de la frappe

La boîte SHALL indiquer si une frappe est en cours, SHALL permettre au jeu de la terminer d'un coup (tous les caractères visibles), et SHALL signaler une seule fois par ligne la fin de la frappe, qu'elle soit atteinte ou sautée. Une nouvelle ligne SHALL recommencer la frappe au début.

#### Scenario: Saut

- **WHEN** le jeu termine la frappe d'une ligne à moitié tapée
- **THEN** tous les caractères sont visibles, la frappe n'est plus en cours et la fin est signalée une fois

### Requirement: Placement sans ancrage inchangé

Sans ancrage, la boîte SHALL garder son placement actuel : largeur entre 320 et 720 pixels, centrée, ancrée en bas, hauteur qui suit le contenu.

Source : `CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs:145-152`, `:337-352`

#### Scenario: Projet existant

- **WHEN** une boîte sans ancrage montre une ligne
- **THEN** sa place est celle d'avant ce changement

### Requirement: Boîte ancrée sur un point du monde

Avec un ancrage (entité plus décalage, ou point fixe du monde), la boîte SHALL placer son pivot sur la projection de ce point à chaque image, et SHALL rester dans les limites valides de l'écran avec une marge.

#### Scenario: Personnage qui marche

- **WHEN** l'entité de l'ancrage se déplace
- **THEN** la boîte suit la projection du point à l'image suivante

#### Scenario: Bord de l'écran

- **WHEN** la projection du point placerait la boîte hors de l'écran
- **THEN** la boîte est ramenée dans l'écran

#### Scenario: Point derrière la caméra

- **WHEN** le point ancré est derrière la caméra
- **THEN** le pivot de la boîte garde sa dernière place valide, même si la boîte change de taille

#### Scenario: Boîte mise à l'échelle par son balisage

- **WHEN** le balisage de la boîte déclare une échelle de fenêtre
- **THEN** le pivot et le maintien dans l'écran utilisent la taille dessinée de la boîte

### Requirement: Largeur d'une boîte ancrée

Une boîte ancrée SHALL prendre la largeur de son texte complet, bornée par une largeur minimale et une largeur maximale réglables (défauts 320 et 720 pixels), mesurée une fois par ligne.

#### Scenario: Ligne courte

- **WHEN** une ligne courte est montrée dans une boîte ancrée
- **THEN** la boîte est plus étroite que la largeur maximale, sans être plus étroite que la minimale

### Requirement: Queue de la boîte

La boîte SHALL montrer l'élément de queue du côté choisi par le jeu (`Left` ou `Right`), placé vers le point ancré, et aucune queue pour `None` (défaut). Un élément de queue absent du balisage SHALL ne pas être montré, sans erreur.

#### Scenario: Queue à droite

- **WHEN** le jeu choisit `Right` sur une boîte ancrée dont le balisage déclare les deux éléments de queue
- **THEN** seule la queue de droite est visible

#### Scenario: Pointe sous le point ancré

- **WHEN** une boîte ancrée montre une queue et que son point se projette dans la largeur de la boîte, y compris quand la boîte est retenue au bord de l'écran
- **THEN** la pointe de la queue est sous le point projeté, à un pixel près

#### Scenario: Point au-delà de la boîte

- **WHEN** le point projeté est au-delà de la largeur de la boîte retenue au bord de l'écran
- **THEN** la queue s'arrête au bout de sa rangée, dans la boîte

### Requirement: Ouverture et fermeture animées

Avec une animation réglée (durée en secondes, échelle et opacité de départ, courbe nommée), la boîte SHALL s'ouvrir de ces valeurs vers l'échelle et l'opacité pleines autour de son pivot, puis commencer la frappe ; à la fermeture, elle SHALL jouer l'animation inverse et ne se cacher qu'à sa fin. Sans animation réglée (défaut), ouverture et fermeture restent immédiates.

#### Scenario: Ouverture

- **WHEN** une boîte a une ouverture de 0,2 s depuis l'échelle 0
- **THEN** à 0,1 s elle est à mi-chemin selon la courbe, et le premier caractère n'apparaît qu'après 0,2 s

#### Scenario: Fermeture

- **WHEN** le jeu ferme une boîte dont la fermeture dure 0,2 s
- **THEN** elle reste visible pendant 0,2 s, puis est cachée

### Requirement: Navigation suspendue pendant les animations

Pendant son ouverture et sa fermeture animées, la boîte SHALL suspendre la navigation de l'UI, sauf si le jeu a désactivé ce réglage.

#### Scenario: Appui pendant l'ouverture

- **WHEN** le joueur valide pendant l'ouverture animée
- **THEN** aucun choix n'est validé
