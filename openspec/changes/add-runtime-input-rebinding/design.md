# Design

## Context

Le fichier `.buttonsMapping` reste la source des défauts. Le choix du joueur est une couche au-dessus : on ne réécrit jamais l'asset. Unity procède ainsi avec ses « binding overrides ».

## Goals / Non-Goals

**Goals:** même nom d'action pour tous les joueurs ; un choix gardé ; un échange toujours valide.

**Non-Goals:** un système d'actions nouveau ; la capture d'une touche.

## Decisions

1. **`PlayerInputMapping`, une clé de projet.** Elle nomme un `.buttonsMapping`. Le moteur en charge une copie par joueur, avec la manette de ce joueur (`LoadCopy`, comme pour l'interface). `PlayerInput.GetButtonState` cherche l'action dans la copie du joueur, puis dans la liste partagée. Les jeux qui remplissent la liste partagée par code ne changent pas (Q1).

2. **Un type de réglage `input_bindings`.** Exemple :

   ```json
   { "name": "input.player1", "type": "input_bindings", "player": 1, "actions": [ "Attack", "Guard", "Jump" ] }
   ```

   `actions` liste ce que le joueur peut changer. Une action doit avoir exactement un bouton de manette parmi ses deux premières entrées, et deux actions de la liste ne peuvent pas partager un bouton. Le défaut vient de l'asset : il n'est pas recopié.

3. **On enregistre les différences seulement.** Le fichier garde, par action changée, le nom du bouton. Un défaut modifié dans une nouvelle version du jeu profite donc aux actions que le joueur n'a pas touchées.

4. **Un choix chargé doit rester un échange.** Les boutons du joueur doivent être une permutation des boutons par défaut de la liste. Sinon la valeur n'est pas permise, et le fichier est refusé en entier, comme pour tout réglage. Conséquence de la décision 3 : si une nouvelle version change un défaut, un ancien choix peut ne plus être une permutation. Dans ce seul cas, ce réglage revient à ses défauts avec une ligne de journal, et les autres sont gardés. Le fichier garde pour cela les boutons par défaut du moment où il a été écrit.

5. **L'échange s'applique tout de suite.** L'action échangée ne compte comme pressée qu'une fois le bouton relâché : sinon le bouton encore tenu lancerait l'autre action.

6. **Un champ d'écran `input_binding_rows`.** Exemple :

   ```json
   "input_binding_rows": {
     "setting": "input.player1",
     "action_images": { "Attack": "label-attack", "Guard": "label-guard", "Jump": "label-jump" },
     "rows": [
       { "element": "rowA", "button": "A", "image": "imgA", "held_marker": "heldA" },
       { "element": "rowB", "button": "B", "image": "imgB", "held_marker": "heldB" } ]
   }
   ```

   Une ligne est un bouton de la manette ; son image montre l'action qu'il porte. Valider prend la ligne ; valider sur une autre échange.

7. **Une ligne prise ne peut pas être sa propre cible.** Le focus passe donc à la ligne suivante, et la navigation saute la ligne prise. Annuler la relâche et lui rend le focus, sans lancer `cancel_command`.

8. **Animation facultative de l'échange.** Une ligne peut nommer `leave_animation` et `enter_animation`, déclarées dans `ui_animations`. Les deux lignes jouent la première, les images changent, puis elles jouent la seconde. L'écran ne lit aucune entrée pendant ce temps, comme pendant une attente. Les durées sont dans les animations, en secondes.

9. **L'interface garde sa propre mise en correspondance.** Elle est déjà une copie séparée. Un test vérifie qu'un échange ne la change pas, même si le même fichier sert aux deux.

10. **ADR** : un seul, pour les décisions 1 à 4 et 6. Prendre le premier numéro libre au moment d'écrire.

## Risks / Trade-offs

- **Deux sources pour une action, la copie du joueur et la liste partagée** → ordre fixe et documenté ; une action présente dans les deux donne un avertissement au démarrage.
- **Un seul bouton de manette par action réglable** → limite de la décision 2, écrite dans la documentation ; les autres entrées de l'action restent fixes.
- **Un joueur sans manette** → ses boutons se règlent quand même ; l'écran décide s'il propose ce joueur.

## Migration Plan

Rien à migrer. `InputConfigurations` reste en place ; son retrait est une amélioration à part.

## Open Questions

Aucune. **Accord de l'auteur, 2026-12-23** : plan approuvé, avec l'option recommandée pour chaque question (Q1 : A, Q2 : A).
