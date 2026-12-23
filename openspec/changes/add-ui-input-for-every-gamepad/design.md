# Design

## Context

`UINavigationInput` garde un état par liaison (« cette touche est tenue »), compare deux images et envoie les fronts à MGUI. Il reçoit déjà ses états par des fonctions injectées, ce qui permet de tester sans manette.

## Goals / Non-Goals

**Goals:** toute manette choisie pilote les menus, avec les mêmes règles de front, de répétition et de suspension.

**Non-Goals:** un focus par joueur ; changer MGUI.

## Decisions

1. **Une clé de projet `UIGamePads`** (Q2). `"All"` ou une liste non vide de numéros distincts de 1 à 4. Toute autre valeur arrête le chargement avec un message. Absente : la première manette (Q1), et la clé n'est pas ajoutée à l'enregistrement. Autre choix : une clé dans le `.buttonsMapping` ; refusé, car ce fichier peut aussi servir au jeu, où le numéro de manette a un autre sens.

2. **Avec la clé, le numéro de manette d'une action ne compte plus pour l'interface.** L'action est lue sur chaque manette choisie. Sans la clé, le contrôle actuel reste, message compris.

3. **Une liaison de manette devient une liaison par manette choisie.** Le constructeur multiplie les liaisons ; le reste de l'algorithme ne change pas. L'hystérésis d'un demi-axe et « tenu avant l'ouverture » restent donc propres à chaque manette.

4. **Une action reste tenue tant qu'une manette la tient.** C'est la règle actuelle entre deux touches de la même action : un second appui, pendant que le premier est tenu, ne relance pas l'action. Il n'y a qu'un focus, donc une seule horloge de répétition.

5. **L'état des manettes est lu une fois par image, au début de `Update`.** La lecture passe par une fonction injectée `PlayerIndex → GamePadState`, avec la même zone morte que le lecteur de MGUI. La manette que MGUI lit déjà est prise chez lui. Aucune allocation.

6. **Une manette absente est une manette au repos.** Débranchée pendant un appui, elle relâche. Rebranchée, elle marche sans rien recharger.

7. **La clé sans `UIInputMapping` est refusée**, comme les autres champs qui ont besoin de ce lecteur.

8. **ADR** : un seul, pour les décisions 1, 2 et 4. Premier numéro libre au moment d'écrire.

## Risks / Trade-offs

- **Le premier appui quand rien n'a le focus** : l'activité lue par MGUI vient de sa seule manette. Une autre manette passe par `TryHandleInputAction`, qui change le mode d'entrée ; l'image exacte où le focus arrive est à mesurer par un test, puis à documenter.
- **Deux joueurs appuient ensemble** : le menu suit les deux. C'est voulu ; un menu par joueur est hors périmètre.
- **Aucune vraie manette dans les tests** : états injectés, puis essai de l'auteur.

## Migration Plan

Rien à migrer avec Q1-A. Avec Q1-B, le changement de comportement serait à annoncer dans la documentation.

## Open Questions

Aucune. Q1 à Q3 (en tête de `proposal.md`) : option A pour les trois, décision de l'auteur du 2026-12-23.
