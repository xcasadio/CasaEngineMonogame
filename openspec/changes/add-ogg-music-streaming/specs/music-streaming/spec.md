# Spec Delta

## Purpose

Dire comment le moteur joue une musique depuis le disque, en WAV ou en Ogg Vorbis, et ce que l'on entend aux boucles et en cas de problème.

## ADDED Requirements

### Requirement: Musique Ogg lue au fur et à mesure

Le moteur SHALL jouer un `.sound` dont `is_streaming` est vrai et dont le fichier est un Ogg Vorbis mono ou stéréo, sans décoder le fichier entier à l'avance. Les fondus, la pause, l'arrêt et la position MUST se comporter comme pour un WAV.

#### Scenario: Longue musique

- **WHEN** un jeu joue une musique Ogg de cinq minutes marquée en flux
- **THEN** elle s'entend du début à la fin, et la mémoire tenue ne dépend pas de sa durée

#### Scenario: Fondu enchaîné entre deux formats

- **WHEN** une musique Ogg remplace une musique WAV avec un fondu enchaîné
- **THEN** les deux se mélangent pendant la durée demandée, puis la première s'arrête et ferme son fichier

### Requirement: Lecture indépendante du système

Le lecteur Ogg MUST NOT utiliser d'appel natif ni d'API propre à un système d'exploitation. Il SHALL lire le flux que le moteur lui donne.

#### Scenario: Musique donnée par un flux en mémoire

- **WHEN** le fournisseur de fichiers donne un Ogg depuis la mémoire et non depuis un fichier
- **THEN** la musique se joue et boucle de la même façon

### Requirement: Fichiers existants inchangés

Le moteur SHALL jouer les musiques WAV et les sons chargés en entier comme avant. L'éditeur MUST NOT convertir un fichier audio, ni ajouter une clé à un `.sound` qui n'en a pas besoin.

#### Scenario: Ancien fichier

- **WHEN** l'éditeur ouvre puis enregistre un `.sound` sans fin de boucle
- **THEN** le fichier ne contient pas `loop_end_sample`

### Requirement: Boucle exacte

Une musique en boucle SHALL passer de la dernière trame de la boucle à `loop_start_sample`, sans trame perdue, répétée ou décalée, en WAV comme en Ogg.

#### Scenario: Plusieurs tours

- **WHEN** une musique Ogg fait plusieurs tours de boucle
- **THEN** le son produit est le même que celui du fichier entièrement décodé, mis bout à bout

### Requirement: Fin de boucle facultative

Un `.sound` SHALL accepter `loop_end_sample`, première trame qui n'est plus jouée. Absente ou à 0, la boucle MUST aller jusqu'à la fin du fichier.

#### Scenario: Fin de boucle donnée

- **WHEN** un son en boucle a un début à 1000 et une fin à 5000
- **THEN** la trame 4999 est suivie de la trame 1000

#### Scenario: Valeur impossible

- **WHEN** la fin de boucle dépasse le fichier ou n'est pas après le début
- **THEN** un avertissement est écrit une fois et la fin du fichier est utilisée

### Requirement: Aucune allocation pendant la lecture

Une fois la musique démarrée, lire, décoder et boucler MUST NOT allouer de mémoire gérée, sur aucun fil.

#### Scenario: Musique en régime normal

- **WHEN** une musique Ogg joue et boucle après son démarrage
- **THEN** la mesure d'allocation des fils concernés reste à zéro

### Requirement: Disque lent

Quand les données manquent, le moteur SHALL faire un silence sans bloquer le jeu, puis reprendre à l'endroit exact où la musique s'est arrêtée.

#### Scenario: Lecture trop en retard

- **WHEN** le disque ne répond pas plus longtemps que la réserve de son
- **THEN** la musique se tait, un seul avertissement est écrit pour elle, le compteur du panneau Audio augmente, et aucune trame n'est sautée à la reprise

### Requirement: Fichier abîmé signalé une fois

Un fichier impossible à lire SHALL donner une seule erreur qui nomme le son, et MUST NOT arrêter le jeu.

#### Scenario: Fichier illisible

- **WHEN** le fichier n'est pas un Ogg Vorbis ou un WAV lisible
- **THEN** la musique ne démarre pas et l'erreur est écrite une fois

#### Scenario: Passage abîmé

- **WHEN** des trames manquent par rapport au nombre annoncé par le fichier
- **THEN** le passage abîmé est pris pour la fin du fichier : une musique sans boucle s'arrête là, une musique en boucle revient à son point de boucle, ou au début si ce point est après le passage, et un avertissement est écrit une fois

### Requirement: Longs Ogg dans l'éditeur

L'éditeur SHALL jouer l'aperçu d'un `.ogg` et dessiner sa forme d'onde sans garder le son entier en mémoire.

#### Scenario: Aperçu

- **WHEN** l'auteur lance l'aperçu d'un `.ogg`
- **THEN** il s'entend, et un autre aperçu l'arrête
