# skeletal-animation-events Specification

## Purpose

Événements des clips d'animation à squelette : leur franchissement pendant la lecture, leur signal au jeu, le son que le moteur joue lui-même pour un événement qui en porte un, et la source des événements des clips lus depuis un glTF.

## Requirements

### Requirement: Franchissement des événements d'un clip

Le moteur SHALL signaler un événement d'un clip à squelette quand la lecture normale fait passer le temps du clip d'un instant `début` à un instant `fin` avec `début < time_seconds <= fin`, une fois par tour franchi pour un clip qui boucle ; un `Seek` ne SHALL signaler aucun événement. Un événement à 0 s suit l'exigence « Événement à 0 s ».

Source : `CasaEngine/Framework/Animations/AnimationController.cs:948-994`, `CasaEngine.Tests/Animation/AnimationControllerTests.cs:180-252`

#### Scenario: Événement franchi

- **WHEN** un clip porte un événement `Footstep` à 0,25 s et qu'une mise à jour avance sa lecture de 0 s à 0,3 s
- **THEN** `Footstep` est signalé une fois

#### Scenario: Boucle

- **WHEN** un clip qui boucle sur 1 s porte des événements à 0,1 s et 0,9 s, et que la lecture avance de 0 s à 0,95 s puis à 1,15 s
- **THEN** les événements sont signalés dans l'ordre 0,1 s, 0,9 s, 0,1 s

#### Scenario: Seek

- **WHEN** la lecture est repositionnée de 0 s à 0,5 s par `Seek` sur un clip qui porte un événement à 0,25 s
- **THEN** aucun événement n'est signalé

### Requirement: Événement à 0 s

Le moteur SHALL signaler un événement placé à 0 s quand le clip commence à jouer (première mise à jour qui avance le temps), puis une fois à chaque nouveau tour ; à l'envers, chaque fois que la lecture atteint le début, et pas quand elle y commence. Il ne SHALL pas le signaler deux fois pour un même passage, ni à une pause suivie d'une reprise, ni après un `Seek`. Un événement à 0 s et un autre à la durée SHALL partir chacun une fois par tour, à l'endroit celui de la durée d'abord, à l'envers celui de 0 s d'abord. Cette règle vaut pour l'état courant et les couches. Un clip lancé avec une couche muette, ou comme cible d'une transition, ne SHALL pas signaler son début après coup.

Source : `CasaEngine/Framework/Animations/AnimationController.cs`, `CasaEngine.Tests/Animation/AnimationStartEventTests.cs`

#### Scenario: Début de lecture

- **WHEN** un clip qui porte un événement à 0 s est lancé puis mis à jour deux fois
- **THEN** l'événement est signalé une fois, à la première mise à jour qui avance le temps

#### Scenario: Deux bornes

- **WHEN** un clip qui boucle sur 1 s porte un événement à 0 s et un à 1 s, et avance de 0 s à 2,5 s
- **THEN** l'ordre est : 0 s, 1 s, 0 s, 1 s, 0 s

#### Scenario: Seek vers le début

- **WHEN** la lecture est repositionnée à 0 s par `Seek` puis avance
- **THEN** l'événement à 0 s n'est pas signalé

### Requirement: Événements d'une lecture inversée

Quand le temps d'un clip recule (vitesse négative), de l'état courant comme d'une couche, le moteur SHALL signaler les événements que ce recul franchit, une fois par tour pour un clip qui boucle, dans l'ordre inverse de la lecture à l'endroit : un événement est franchi quand `fin <= time_seconds < début`. L'instant où la lecture commence, ou que donne un `Seek`, ne SHALL pas être franchi.

Source : `CasaEngine/Framework/Animations/AnimationController.cs`, `CasaEngine.Tests/Animation/AnimationRootMotionChangeTests.cs`

#### Scenario: Ordre inverse

- **WHEN** un clip qui boucle sur 1 s porte des événements à 0,25 s et 0,75 s, et que la lecture à la vitesse -1 avance d'une seconde depuis 0 s
- **THEN** les événements sont signalés dans l'ordre 0,75 s, 0,25 s

#### Scenario: Plusieurs tours en une mise à jour

- **WHEN** une mise à jour de 3 s fait reculer le même clip
- **THEN** chaque événement est signalé trois fois, dans l'ordre inverse, tour après tour

#### Scenario: Demi-tour sur un événement

- **WHEN** la lecture atteint à l'endroit l'instant d'un événement, puis repart à l'envers
- **THEN** l'événement n'est pas signalé une seconde fois

### Requirement: Événements pendant une transition

Le moteur SHALL, pendant un cross-fade ou une inertialisation, ne signaler que les événements du clip courant (celui qui s'efface), quel que soit son poids ; les événements du clip cible franchis avant la fin de la transition ne SHALL pas être signalés. Une lecture par graphe d'animation ne SHALL signaler aucun événement de clip.

Source : `CasaEngine/Framework/Animations/AnimationController.cs:362-372`, `:466-531`

#### Scenario: Clip cible pendant le cross-fade

- **WHEN** un cross-fade de 0,5 s vers un clip qui porte un événement à 0,2 s se déroule jusqu'à son terme
- **THEN** cet événement n'est pas signalé pendant le cross-fade, et il l'est au tour suivant si le clip cible boucle

### Requirement: Son porté par un événement

Le moteur SHALL lire la clé optionnelle `sound` d'un événement de clip à squelette : un objet portant `sound_asset_id` (identifiant d'un `.sound`, requis), `volume` (multiplicateur, défaut 1), `bone` (nom d'un os, défaut vide), `follow` (booléen, défaut faux) et `group` (texte, défaut vide). Une clé à sa valeur par défaut ne SHALL pas être écrite à la sauvegarde.

#### Scenario: Aller-retour

- **WHEN** un `.skeletonAnim` dont un événement porte `"sound": { "sound_asset_id": "<id>", "bone": "LeftFoot", "group": "feet" }` est chargé puis sauvegardé
- **THEN** le fichier réécrit porte le même `sound`, sans `volume` ni `follow`

#### Scenario: Événement sans son

- **WHEN** un `.skeletonAnim` existant, dont les événements n'ont que `time_seconds` et `event_name`, est chargé puis sauvegardé
- **THEN** le fichier réécrit est identique à celui d'avant ce changement

### Requirement: Validation du son d'un événement

Le moteur SHALL refuser au chargement, avec un message qui nomme le clip, l'événement et la clé, un `sound` sans `sound_asset_id` valide, un `volume` négatif ou non fini, ou un `bone` absent du squelette du clip ; `follow` sans `bone` SHALL suivre l'origine de l'entité.

#### Scenario: Os inconnu

- **WHEN** un événement porte `"bone": "Tail"` et que le squelette du clip n'a pas d'os `Tail`
- **THEN** le chargement du clip échoue avec un message qui nomme le clip, l'événement et `Tail`

### Requirement: Le moteur joue le son d'un événement

Quand un événement qui porte un son est signalé sur un composant de maillage à squelette d'un monde qui a un service audio, le moteur SHALL jouer ce `.sound` une fois, sur son bus, avec son tirage de variantes, de volume et de hauteur, son volume multiplié par `volume`. L'événement SHALL rester signalé au jeu comme un événement sans son.

#### Scenario: Pas sans code de jeu

- **WHEN** le clip d'un composant franchit un événement `Footstep` qui porte un son, et qu'aucun code de jeu n'est abonné aux événements
- **THEN** le son est joué une fois

#### Scenario: Signal conservé

- **WHEN** le même événement est franchi et que le jeu est abonné à `AnimationEventTriggered`
- **THEN** le jeu reçoit l'événement, avec son nom et son son, et le son est joué une fois

### Requirement: Position du son d'un événement

Le moteur SHALL jouer le son à l'origine de l'os `bone` dans la pose du composant calculée par la mise à jour qui a franchi l'événement, placée par la matrice du monde du composant ; sans `bone`, à la position du monde de la racine de l'entité. Un `.sound` non spatial SHALL être joué comme sans position.

#### Scenario: Son sur un os

- **WHEN** un événement à `"bone": "LeftFoot"` est franchi par une mise à jour qui pose l'os `LeftFoot` en (1, 0, 2) dans le monde
- **THEN** la voix démarre en (1, 0, 2), et non à la position de l'os de la mise à jour précédente

### Requirement: Suivi de l'os

Avec `follow`, le moteur SHALL déplacer la voix, à chaque mise à jour du composant, à la position définie par l'exigence « Position du son d'un événement », jusqu'à la fin de la voix, la désactivation ou le retrait du composant, ou la perte de l'os ; la voix SHALL alors continuer à sa dernière position.

#### Scenario: Composant retiré

- **WHEN** l'entité d'une voix suivie quitte le monde avant la fin du son
- **THEN** la voix n'est plus déplacée et continue de jouer à sa dernière position, jusqu'à sa fin ou au nettoyage du monde

### Requirement: Une voix par groupe et par composant

Quand un son d'événement à `group` non vide démarre, le moteur SHALL arrêter la voix encore vivante qu'un son d'événement du même `group` a démarrée sur le même composant, et SHALL laisser intactes les voix des autres composants. Les noms de groupe SHALL être comparés sans tenir compte de la casse. Le groupe d'exclusion du `.sound` SHALL s'appliquer en plus.

#### Scenario: Voix coupée sur la même entité

- **WHEN** un composant franchit un événement de groupe `voice` alors que le son précédent du groupe `voice` de ce composant joue encore
- **THEN** le son précédent s'arrête et le nouveau démarre

#### Scenario: Autre entité intacte

- **WHEN** deux composants jouent chacun un son de groupe `voice`
- **THEN** les deux voix jouent ensemble

### Requirement: Sons d'une même mise à jour

Le moteur SHALL jouer au plus un son par événement du clip et par mise à jour, même si la mise à jour franchit plusieurs tours de boucle, et, parmi les sons d'un même `group` franchis par une mise à jour, seulement le dernier dans l'ordre de franchissement. Le signal au jeu SHALL rester émis pour chaque franchissement.

#### Scenario: Grand pas de temps

- **WHEN** une mise à jour de 3,5 s avance un clip qui boucle sur 1 s et porte un son à 0,5 s
- **THEN** l'événement est signalé quatre fois et le son est joué une fois

### Requirement: Cas sans son

Le moteur SHALL ne jouer aucun son d'événement, sans erreur ni message à chaque mise à jour, quand le monde n'a pas de service audio, quand la politique d'exécution du monde est l'aperçu d'édition, ou quand le `.sound` n'a pas pu être chargé ; l'événement SHALL rester signalé au jeu.

#### Scenario: Monde sans audio

- **WHEN** un événement qui porte un son est franchi dans un monde sans service audio
- **THEN** aucun son n'est joué, aucune exception n'est levée, et l'événement est signalé

### Requirement: Service audio des sons d'événement

Le moteur SHALL jouer les sons d'événement sur le service audio de l'hôte d'effets du directeur de cinématique du monde quand un hôte est défini, comme les actions sonores d'une lecture, et sur celui du jeu du monde sinon. Un hôte qui ne donne aucun service SHALL ne faire jouer aucun son. Quand le service change, les voix lancées sur le précédent SHALL n'être ni arrêtées par un groupe ni suivies.

#### Scenario: Hôte d'une lecture

- **WHEN** un événement qui porte un son est franchi dans un monde dont le directeur de cinématique a un hôte d'effets qui donne un service audio
- **THEN** le son est joué sur ce service, pas sur celui du jeu

#### Scenario: Hôte muet

- **WHEN** l'hôte d'effets du directeur ne donne aucun service audio
- **THEN** aucun son n'est joué et l'événement est signalé

### Requirement: Sons acquis avec leur clip

Le moteur SHALL acquérir chaque `.sound` cité par les événements d'un clip quand ce clip ou le modèle qui l'enrichit est chargé, le garder tant que ce clip ou ce modèle est tenu, et le rendre avec lui ; aucun chargement de `.sound` ne SHALL avoir lieu au franchissement d'un événement.

#### Scenario: Rendu avec le clip

- **WHEN** le dernier détenteur d'un `.skeletonAnim` dont un événement cite un `.sound` le rend
- **THEN** le `.sound` est rendu lui aussi

### Requirement: Événements des clips d'un glTF

Le moteur SHALL lire la clé optionnelle `animation_events` d'un `.model` : un objet dont chaque clé est le nom d'un clip du modèle et chaque valeur un tableau d'événements au format des événements de `.skeletonAnim`, son compris. Ces événements SHALL être ajoutés à ce clip, rangés par instant, après ses propres événements au même instant.

#### Scenario: Pas sur un clip glTF

- **WHEN** un `.model` qui ne référence qu'un glTF porte `"animation_events": { "Walk": [ { "time_seconds": 0.4, "event_name": "Footstep" } ] }`
- **THEN** le clip `Walk` du composant qui affiche ce modèle signale `Footstep` à 0,4 s

#### Scenario: Clip inconnu

- **WHEN** `animation_events` nomme un clip que le modèle n'a pas
- **THEN** le chargement du modèle écrit une erreur qui nomme le modèle et le clip, et les autres clips reçoivent leurs événements

#### Scenario: Modèle sans la clé

- **WHEN** un `.model` existant, sans `animation_events`, est chargé puis sauvegardé
- **THEN** ses clips ont les mêmes événements qu'avant ce changement et le fichier réécrit n'a pas de clé `animation_events`

### Requirement: Sons par surface d'un événement

Le moteur SHALL lire la clé optionnelle `surfaces` du `sound` d'un événement de clip à squelette : un tableau d'objets `{ surface, sound_asset_id }`, tous deux requis. Le `sound_asset_id` du `sound` SHALL rester requis et servir de son par défaut ; `volume`, `bone`, `follow` et `group` SHALL s'appliquer au son choisi.

Source : `CasaEngine/Framework/Assets/Animations/AnimationEventAssetJsonSerializer.cs`

#### Scenario: Entrée de surface

- **WHEN** un événement porte `"sound": { "sound_asset_id": "<défaut>", "bone": "LeftFoot", "surfaces": [ { "surface": "wood", "sound_asset_id": "<bois>" } ] }`
- **THEN** le clip chargé a un son par défaut `<défaut>` et une entrée `wood` → `<bois>`, à l'os `LeftFoot`

### Requirement: Aller-retour des sons par surface

Un `surfaces` vide ne SHALL pas être écrit ; l'ordre des entrées SHALL être conservé. La clé SHALL être lue aussi dans `animation_events` d'un `.model` et conservée à l'aller-retour d'un `.anim2d`, sans y être jouée.

Source : `CasaEngine.EditorServices/Animations/AnimationEventAssetJsonWriter.cs`

#### Scenario: Aller-retour avec surfaces

- **WHEN** un `.skeletonAnim` dont un `sound` porte deux entrées `wood` puis `grass` est chargé puis sauvegardé
- **THEN** le fichier réécrit porte les deux entrées dans le même ordre

#### Scenario: Événement d'ADR-0444 inchangé

- **WHEN** un `.skeletonAnim` dont les `sound` n'ont pas de `surfaces` est chargé puis sauvegardé
- **THEN** le fichier réécrit est identique à celui d'avant ce changement

### Requirement: Validation des sons par surface

Le moteur SHALL refuser à la lecture du fichier un `surfaces` qui n'est pas un tableau ou une entrée mal typée. Il SHALL refuser à la création du clip, avec un message qui nomme le clip, l'événement et la clé, une `surface` vide, un `sound_asset_id` d'entrée vide, et deux `surface` égales sans tenir compte de la casse.

#### Scenario: Surface en double

- **WHEN** un événement porte deux entrées `"surface": "Wood"` et `"surface": "wood"`
- **THEN** la création du clip échoue avec un message qui nomme le clip, l'événement et `surfaces`

### Requirement: Valeurs facultatives mal typées d'un son d'événement

Le moteur SHALL donner leur valeur par défaut aux clés `volume`, `follow`, `bone` et `group` d'un `sound` quand leur type est faux, avec un avertissement qui nomme l'asset, l'événement et la clé. Une clé absente ou nulle SHALL prendre sa valeur par défaut sans avertissement.

Source : `CasaEngine/Framework/Assets/Animations/AnimationEventAssetJsonSerializer.cs`

#### Scenario: Volume en texte

- **WHEN** un événement porte un `sound` valide dont `volume` vaut `"loud"`
- **THEN** le clip est chargé, le volume vaut 1 et un avertissement nomme le clip, l'événement et `volume`

### Requirement: Son d'entrée non chargé

Un `.sound` d'entrée qui ne peut pas être chargé SHALL être journalisé une fois au chargement ; l'entrée ne SHALL alors rien jouer, et le défaut ne SHALL pas être joué à sa place.

#### Scenario: Son d'entrée introuvable

- **WHEN** le `.sound` de l'entrée `wood` n'existe pas et qu'une entité sur un sol de tag `wood` franchit l'événement
- **THEN** aucun son n'est joué, sans exception

### Requirement: Choix du son selon la surface

Pour un événement qui a des `surfaces`, le moteur SHALL lire une fois par mise à jour le tag du sol sous l'entité (capacité `ground-surface`) et jouer l'entrée dont `surface` lui est égale sans tenir compte de la casse ; sans tag ou sans entrée, il SHALL jouer le défaut. Le choix ne SHALL allouer aucune mémoire managée ni lire aucun fichier.

Source : `CasaEngine/Framework/Scene/Entities/Components/AnimationEventSoundPlayer.cs:148-187`, `:240-282`

#### Scenario: Pas sur bois

- **WHEN** une entité dont le sol a le tag `wood` franchit un événement dont le `sound` a une entrée `wood`
- **THEN** le `.sound` de l'entrée `wood` est joué, à l'os du `sound`, et pas le défaut

#### Scenario: Surface inconnue

- **WHEN** le tag du sol est `stone` et que l'événement n'a pas d'entrée `stone`
- **THEN** le son par défaut est joué

#### Scenario: Aucun sol

- **WHEN** l'entité n'a pas de contrôleur au sol et que le monde n'a pas de champ de collision
- **THEN** le son par défaut est joué

### Requirement: Règles d'ADR-0444 conservées par le choix

Le choix de surface ne SHALL changer ni la file, ni le dédoublonnage par événement et par groupe, ni la position, le suivi et le groupe par composant. Dans un monde dont la politique est `IsEditorPreview`, rien ne SHALL être joué et aucun sol ne SHALL être lu.

#### Scenario: Groupe conservé

- **WHEN** deux événements du groupe `feet` sont franchis dans des mises à jour successives sur des sols `wood` puis `grass`
- **THEN** la voix du premier pas est arrêtée au départ du second

#### Scenario: Aperçu de l'éditeur

- **WHEN** l'événement est franchi dans un monde dont la politique est `IsEditorPreview`
- **THEN** aucun son n'est joué et aucun échantillon du champ n'est pris
