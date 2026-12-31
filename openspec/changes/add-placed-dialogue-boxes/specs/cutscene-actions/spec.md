# Spec Delta

## ADDED Requirements

### Requirement: Action ShowDialogue

Le moteur SHALL reconnaître `ShowDialogue`, qui montre une ligne dans la boîte nommée `box`. La ligne est `text`, ou la ligne `line` de l'asset `dialogue`. `x`, `y`, `width` et `height` SHALL donner ensemble son rectangle ; sans eux, la boîte a sa place par défaut. Sans `characters_per_second`, la vitesse SHALL être celle des options par défaut du monde.

#### Scenario: Ligne d'un asset

- **WHEN** l'action nomme un asset `dialogue` et une de ses lignes
- **THEN** la boîte montre le texte de cette ligne

#### Scenario: Sans rectangle

- **WHEN** l'action ne donne aucun champ de place
- **THEN** la boîte est centrée en bas, comme une boîte sans réglage

### Requirement: Attente et joueur pendant ShowDialogue

Avec `accepts_input` (défaut vrai), l'action SHALL se terminer quand le joueur continue après la ligne entière ; sinon elle SHALL se terminer aussitôt. Si la boîte attendue est fermée par le jeu ou perd sa vue, l'action SHALL se terminer. Dans un projet sans `UIInputMapping`, une action qui attend le joueur SHALL échouer avec un message qui nomme ce réglage. `blocks_player` (défaut vrai) SHALL bloquer le joueur tant que la boîte est ouverte.

#### Scenario: Ligne qui attend

- **WHEN** le joueur valide pendant la frappe, puis valide encore
- **THEN** la première pression montre la ligne entière et la seconde termine l'action

#### Scenario: Deux boîtes et un décompte

- **WHEN** un `ShowDialogue` sans attente montre un décompte à gauche, puis un second attend à droite
- **THEN** les deux boîtes sont visibles et le décompte avance pendant l'attente

#### Scenario: Projet sans touches d'interface

- **WHEN** un projet sans `UIInputMapping` joue un `ShowDialogue` qui attend le joueur
- **THEN** la lecture échoue avec un message qui nomme `UIInputMapping`

#### Scenario: Vue perdue

- **WHEN** le monde dort puis reprend pendant qu'une boîte attend le joueur
- **THEN** l'action se termine et la cutscene continue

### Requirement: Durée de vie des boîtes d'une lecture

Une boîte SHALL rester ouverte après son `ShowDialogue`, sans attendre de touche, jusqu'à `CloseDialogue`, une nouvelle ligne au même nom ou la fin de la lecture. La fin, l'arrêt et l'échec SHALL fermer les boîtes ouvertes par cette lecture, et elles seules. Une lecture MUST NOT utiliser une boîte ouverte par un script ou une autre lecture : elle SHALL échouer avec un message.

#### Scenario: Arrêt

- **WHEN** la lecture est arrêtée pendant qu'une boîte attend, et qu'un script avait ouvert une autre boîte
- **THEN** la boîte de la lecture se ferme et celle du script reste

#### Scenario: Fermeture d'une boîte absente

- **WHEN** `CloseDialogue` nomme une boîte qui n'est pas ouverte
- **THEN** la lecture continue et un avertissement est écrit

### Requirement: Validation des actions de dialogue

La validation SHALL refuser un `box` vide, une ligne absente, `text` donné avec `dialogue` ou `line`, un rectangle incomplet ou de taille nulle ou négative, un `characters_per_second` négatif ou non fini, et une balise invalide. Les deux actions SHALL marcher sur l'horloge du monde et sur une horloge pilotée. La version du format SHALL rester 2, et les valeurs par défaut MUST NOT être écrites.

#### Scenario: Rectangle incomplet

- **WHEN** une action porte `x` et `y` sans `width` ni `height`
- **THEN** la validation signale une erreur sur cette action

#### Scenario: Cutscene existante

- **WHEN** une cutscene sans dialogue est ouverte puis enregistrée
- **THEN** le fichier est identique à celui d'avant ce changement
