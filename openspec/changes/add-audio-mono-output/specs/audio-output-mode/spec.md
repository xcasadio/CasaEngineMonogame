## Purpose

Permettre à un jeu de faire sortir tout son mixage en mono, à la demande du joueur, sans changer ses sons ni son mixeur.

## ADDED Requirements

### Requirement: Mode de sortie

Le moteur SHALL offrir un mode de sortie audio, stéréo ou mono, lisible et modifiable pendant le jeu. Le mode par défaut SHALL être stéréo, et SHALL laisser la sortie identique à celle d'avant ce changement.

#### Scenario: Défaut

- **WHEN** un jeu ne touche pas au mode de sortie
- **THEN** le rendu hors ligne d'un même mixage est identique, échantillon par échantillon, à celui d'avant ce changement

### Requirement: Repli en mono

En mono, chaque échantillon des deux canaux de sortie SHALL être la moyenne des deux canaux du mixage final, prise après le gain du Master et avant le limiteur.

#### Scenario: Canaux identiques

- **WHEN** la sortie est en mono et une musique stéréo joue
- **THEN** les deux canaux de sortie sont identiques à chaque échantillon

#### Scenario: Son centré

- **WHEN** un son a la même valeur à gauche et à droite et que la sortie passe en mono
- **THEN** son niveau de sortie ne change pas

#### Scenario: Son d'un seul côté

- **WHEN** un son n'existe qu'à gauche, à l'amplitude 0,8, et que la sortie est en mono
- **THEN** il sort des deux côtés à l'amplitude 0,4

### Requirement: Changement sans coupure

Un changement de mode SHALL s'appliquer aux voix déjà en cours, sans les relancer, par un fondu de 10 ms.

#### Scenario: Passage en mono pendant une musique

- **WHEN** le jeu passe en mono pendant qu'une musique joue
- **THEN** la position de lecture n'est pas interrompue, et la sortie est en mono après 10 ms

#### Scenario: Taille de bloc

- **WHEN** le même changement est rendu par blocs de 128 puis de 1024 trames
- **THEN** le fondu a la même durée dans les deux cas

### Requirement: Éditeur

Dans l'éditeur, ouvrir un projet ou arrêter une session de Play SHALL remettre la sortie en stéréo.

#### Scenario: Arrêt du Play

- **WHEN** un jeu joué dans l'éditeur a mis la sortie en mono et que la session s'arrête
- **THEN** l'aperçu d'un son dans l'éditeur sort en stéréo

### Requirement: Backend sans mixeur

Sous un backend sans mixeur final, le mode SHALL être accepté sans effet et sans erreur, et le moteur SHALL l'écrire dans le journal.

#### Scenario: Repli MonoGame

- **WHEN** le backend est MonoGame et que le jeu demande le mono
- **THEN** le son continue en stéréo et une ligne de journal explique pourquoi
