# Spec Delta

## Purpose

Décrit comment un outil fige un jeu, l'avance d'une image ou le ralentit, sans toucher à l'échelle de temps que le jeu règle lui-même.

## ADDED Requirements

### Requirement: Pause complète

Pendant la pause, le monde, les scripts, les coroutines, les cutscenes, la physique, l'animation, les particules, l'interface du jeu et ses effets d'écran SHALL être figés. Le compteur d'images du jeu MUST NOT avancer. L'image SHALL rester affichée entière.

#### Scenario: Script et coroutine

- **WHEN** le jeu est en pause pendant dix images affichées
- **THEN** aucun script n'a été mis à jour, et une coroutine qui attend une image attend encore

#### Scenario: Effets soumis à chaque image

- **WHEN** le jeu affiche un voile, un décor défilant et des effets au moment de la pause
- **THEN** ils restent visibles et immobiles

### Requirement: Son suspendu

Pendant la pause, les sons du jeu SHALL être silencieux, y compris un son lancé pendant la pause ou une avance. Les fondus SHALL être figés. À la reprise, un son que le jeu avait lui-même mis en pause MUST rester en pause. Dans l'éditeur, les aperçus SHALL continuer.

#### Scenario: Pause du jeu puis pause d'outil

- **WHEN** le jeu a mis sa musique en pause, puis la pause d'outil est mise et levée
- **THEN** la musique reste en pause

#### Scenario: Fondu interrompu

- **WHEN** la pause arrive au milieu d'un fondu de deux secondes et dure dix secondes
- **THEN** à la reprise, le fondu continue du même volume et dure encore une seconde

### Requirement: Outils actifs pendant la pause

Le menu, le panneau, la caméra libre, les commandes distantes et le rendu SHALL continuer en temps réel pendant la pause.

#### Scenario: Caméra libre en pause

- **WHEN** la caméra libre est déplacée pendant la pause
- **THEN** l'image suit la caméra et le jeu reste figé

### Requirement: Avance d'une image

Une avance SHALL exécuter une seule mise à jour du jeu, d'une durée égale au pas fixe de la physique, puis rester en pause. Avec un `TimeScale` de 1, elle MUST faire exactement un pas de physique. Demandée en marche, elle SHALL d'abord mettre en pause.

#### Scenario: Résultat indépendant de la cadence

- **WHEN** dix avances sont faites sur un écran à 30 Hz, puis la même scène à 144 Hz
- **THEN** l'état du monde est le même

#### Scenario: Avance à distance

- **WHEN** un client demande trois avances par `debug.run`
- **THEN** la réponse arrive une fois les trois images faites et donne le numéro de l'image

### Requirement: Entrées pendant la pause

Le jeu MUST NOT recevoir de nouvel appui pendant la pause. Une avance SHALL lire l'état réel des touches et le comparer à celui de la dernière image simulée. La souris bougée pendant la pause MUST NOT produire de déplacement à la reprise.

#### Scenario: Touche tenue sur deux avances

- **WHEN** une touche est tenue pendant deux avances successives
- **THEN** le jeu la voit pressée à la première, et seulement tenue à la seconde

#### Scenario: Molette tournée en pause

- **WHEN** la molette est tournée pendant la pause, puis le jeu reprend
- **THEN** le jeu ne voit aucun mouvement de molette

### Requirement: Ralenti

Un facteur de 0,05 à 1 SHALL ralentir ensemble le monde, la physique, l'interface du jeu et ses effets. Il SHALL se multiplier avec le `TimeScale` du jeu, sans jamais l'écrire. Le son SHALL garder sa vitesse.

#### Scenario: Ralenti et échelle du jeu

- **WHEN** le jeu règle `TimeScale` à 0,5 et l'outil à 0,5
- **THEN** le monde et la physique avancent au quart de la vitesse, et le jeu lit toujours 0,5

### Requirement: Chargement de monde pendant la pause

Un changement de monde déjà demandé SHALL se terminer pendant la pause. Le nouveau monde SHALL être affiché à son premier instant, sans avancer.

#### Scenario: Monde demandé juste avant la pause

- **WHEN** le jeu demande un monde pendant une avance
- **THEN** ce monde se charge à l'image suivante et reste immobile

### Requirement: Pause du Play

Le bouton Pause du Play SHALL utiliser cette pause, et la barre SHALL offrir une avance d'une image. Le bouton, l'outil et `play.status` MUST toujours donner le même état. Stop SHALL lever la pause et le ralenti.

#### Scenario: Pause demandée à distance

- **WHEN** un client met la pause par `debug.set`
- **THEN** le bouton Pause est enfoncé et `play.status` répond `paused`

#### Scenario: Échelle changée par le jeu

- **WHEN** le jeu avait réglé son `TimeScale` à 0,3 avant la pause
- **THEN** il vaut 0,3 pendant et après la pause
