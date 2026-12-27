# Spec Delta

## ADDED Requirements

### Requirement: Action RandomChoice

Le moteur SHALL reconnaître le type d'action `RandomChoice`, qui porte un tableau `actions`. À chaque passage, il SHALL jouer un seul enfant, tiré avec une probabilité proportionnelle à son `weight` (nombre, défaut 1), puis se terminer avec lui. Un enfant de poids 0 MUST NOT être tiré. Les tirages successifs sont indépendants.

#### Scenario: Poids inégaux

- **WHEN** un RandomChoice a deux enfants de poids 3 et 1 et passe un grand nombre de fois
- **THEN** le premier est joué environ trois fois sur quatre

#### Scenario: Dans un Parallel

- **WHEN** un RandomChoice est une branche d'un Parallel
- **THEN** le Parallel attend la fin de l'enfant tiré, et les autres enfants ne démarrent pas

#### Scenario: Arrêt pendant une branche

- **WHEN** la lecture est arrêtée pendant l'enfant tiré
- **THEN** l'enfant s'arrête comme dans une Sequence, et aucune autre branche ne démarre

### Requirement: Durée variable de Wait et At

Wait et At SHALL accepter `random_extra_seconds` (secondes, défaut 0) : à chaque passage, une durée tirée uniformément entre 0 exclu et cette valeur incluse s'ajoute à `seconds`. À 0, l'action SHALL se jouer comme sans ce champ.

#### Scenario: Attente entre deux bornes

- **WHEN** un Wait porte `"seconds": 1` et `"random_extra_seconds": 2` dans un Repeat
- **THEN** chaque tour attend une durée tirée entre 1 et 3 secondes

### Requirement: Graine d'une lecture

Chaque lecture SHALL avoir une graine : celle que le jeu donne au directeur, sinon une graine tirée au départ, que le jeu peut lire. Les tirages SHALL dépendre seulement de la graine, de la place de l'action parmi celles qui tirent et du numéro de son passage, et non de la cadence ou d'une autre cutscene.

#### Scenario: Rejeu

- **WHEN** la même cutscene est jouée deux fois avec la même graine, à 30 puis à 144 mises à jour par seconde
- **THEN** les branches et les durées tirées sont les mêmes

#### Scenario: Boucles simultanées

- **WHEN** deux boucles d'un Parallel tirent des valeurs et que la durée fixe de l'une change
- **THEN** la suite des tirages de l'autre ne change pas

#### Scenario: Sans graine donnée

- **WHEN** le jeu ne donne pas de graine et joue la cutscene deux fois
- **THEN** chaque lecture tire sa propre graine

#### Scenario: Lecture remplacée pendant une notification

- **WHEN** un abonné au démarrage d'une action à hasard relance la cutscene
- **THEN** la nouvelle lecture donne les tirages complets de sa graine

### Requirement: Validation du hasard

La validation SHALL refuser un `weight` ou un `random_extra_seconds` négatif ou non fini, un RandomChoice dont tous les poids sont nuls, et un Repeat sans fin dont un tour est connu comme instantané avec un enfant de poids positif. Les règles des actions, des rôles et des paramètres SHALL valoir pour tous les enfants, tirés ou non.

#### Scenario: Branche vide dans une boucle sans fin

- **WHEN** un Repeat de `count` 0 ne contient qu'un RandomChoice dont un enfant est une Sequence vide
- **THEN** la validation produit une erreur qui nomme le Repeat

#### Scenario: Parallel d'actions instantanées

- **WHEN** un Repeat de `count` 0 ne contient qu'un RandomChoice dont l'enfant est un Parallel d'Event
- **THEN** la validation l'accepte et il se joue sur l'horloge du monde

#### Scenario: Poids mal formé

- **WHEN** un enfant d'un RandomChoice porte `"weight": "abc"`
- **THEN** la validation signale `weight`

#### Scenario: Rôle manquant dans une branche

- **WHEN** un enfant de poids positif cible un rôle que la cutscene ne déclare pas
- **THEN** la lecture ne démarre pas, quel que soit le tirage

### Requirement: Format des champs aléatoires

Le format SHALL rester en version 2. L'enregistrement MUST NOT écrire `weight` à 1, `random_extra_seconds` à 0, ni `weight` sur une action qui n'est pas un enfant direct d'un RandomChoice.

#### Scenario: Fichier sans hasard

- **WHEN** un fichier de version 2 sans hasard est chargé puis enregistré
- **THEN** le résultat est le même qu'avant l'ajout de ces champs
