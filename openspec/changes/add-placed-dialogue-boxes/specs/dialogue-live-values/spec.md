# Spec Delta

## Purpose

Décrire les valeurs nommées qu'une ligne de dialogue montre et met à jour pendant son affichage.

## ADDED Requirements

### Requirement: Valeur nommée dans une ligne

La balise `[value=nom/]` SHALL montrer la valeur donnée par le jeu sous ce nom et la relire à chaque mise à jour. Les espaces autour de la balise SHALL être gardés. Un nom inconnu SHALL montrer ce nom et écrire un seul avertissement.

Source : `CasaEngine/Framework/Dialogue/Yarn/YarnLineTextParser.cs`

#### Scenario: Décompte

- **WHEN** le jeu change la valeur `clock` pendant que la ligne est affichée
- **THEN** la ligne montre la nouvelle valeur sans être donnée de nouveau

#### Scenario: Espace après la balise

- **WHEN** la ligne est `Reste [value=charges/] charges`
- **THEN** un espace sépare la valeur du mot qui suit

#### Scenario: Balise placée après une valeur

- **WHEN** une ligne contient une valeur, puis `[pause=0.5/]` plus loin
- **THEN** la pause a lieu à l'endroit où elle est écrite

### Requirement: Formats

`format` SHALL valoir `number` (par défaut, entier arrondi) ou `time` (minutes et secondes entières écoulées, `mm:ss`, jamais sous `00:00`). Un autre format, ou un `digits` qui n'est pas un entier positif, MUST être refusé comme les autres balises invalides. Le résultat SHALL être le même sous toutes les cultures du système.

#### Scenario: Temps

- **WHEN** la valeur vaut 125,9 avec `format=time`
- **THEN** la ligne montre `02:05`

#### Scenario: Temps écoulé

- **WHEN** la valeur vaut -1 avec `format=time`
- **THEN** la ligne montre `00:00`

### Requirement: Ligne stable

Un changement de valeur MUST NOT relancer la frappe, ni en changer l'avancement. Tant que la valeur tient dans sa place réservée, la taille de la boîte et les retours à la ligne MUST NOT changer. Une ligne MUST NOT se couper entre la place réservée et la valeur. Une valeur plus large SHALL être montrée entière.

#### Scenario: Pendant la frappe

- **WHEN** la valeur passe de 10 à 9 pendant la frappe, avec `digits=2`
- **THEN** la frappe continue au même caractère et la boîte garde sa taille

#### Scenario: Police proportionnelle

- **WHEN** la valeur parcourt 0 à 99 avec `digits=2` et une police où le 1 est étroit
- **THEN** le texte qui suit la valeur ne bouge pas

#### Scenario: Valeur en fin de ligne

- **WHEN** la valeur est au bord droit de la boîte et passe de 19 à 9
- **THEN** elle reste sur la même ligne

#### Scenario: Dépassement

- **WHEN** la valeur passe à 100 avec `digits=2`
- **THEN** les trois chiffres sont montrés et un seul avertissement est écrit

### Requirement: Mise à jour sans allocation

Quand le texte affiché d'une valeur ne change pas, la mise à jour de la boîte MUST NOT allouer pour elle ni refaire la mise en page.

#### Scenario: Même seconde

- **WHEN** la valeur passe de 9,8 à 9,7 avec `format=time`
- **THEN** la mise à jour n'alloue rien et la mise en page n'est pas refaite
