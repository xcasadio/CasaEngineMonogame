# Proposal

## Why

Un script de gameplay qui lit une clé de son état sans l'écrire dans `Save` perd cette clé au premier enregistrement. L'éditeur crée le script dès l'ouverture du monde, puis n'écrit que la sortie de `Save` (`EditorEntityJsonSerializer.AddGameplayProxyState`). Rien ne le dit.

Une relecture l'a mesuré sur un projet qui utilise le moteur : deux mondes perdent leurs 15 clés de script au premier enregistrement, puis ne se rouvrent plus. Aucun projet d'exemple du dépôt n'est touché : aucun de leurs scripts n'a d'état enregistré.

### Faits vérifiés par des essais

Essais du 2026-12-26 sur `79c51372d`, avec un script qui a besoin de `speed` et n'écrit que `id` et `name` :

| Geste | Aujourd'hui | Résultat voulu |
|---|---|---|
| Enregistrer un monde ou une entité | `speed` perdue ; la réouverture lève une exception | `speed` gardée ; un second enregistrement donne le même fichier |
| Copier l'entité | `speed` absente de la copie enregistrée | Gardée |
| Jouer dans l'éditeur | La copie de jeu ne s'ouvre pas | Elle s'ouvre avec la bonne valeur |
| Recharger le code | Le monde ne se rouvre pas | Même état qu'avant |
| Changer la classe du script, puis enregistrer | L'état de l'ancienne classe est écrit sous la nouvelle | Aucun état écrit ; annuler le changement le rend |
| Un script modifie le nœud reçu dans `Load` | Sans effet sur le fichier | Toujours sans effet, ni sur le fichier ni sur une copie |
| `Save` lève une exception | Elle traverse l'enregistrement du monde | L'enregistrement est refusé et nomme le script |

Un monde qui contient une référence d'entité avec un tel script s'enregistre déjà : l'éditeur capture l'état de la référence après la création du script (`World.LoadContent`, `EditorWorldEditingService.AddEntityReference`). Ce cas doit le rester.

## What Changes

1. **Scripts de monde et d'entité.** Une clé de l'état chargé que `Save` n'écrit pas est gardée dans le fichier, objets imbriqués compris. Le journal le dit une fois par session, avec le nom du script et de la clé.
2. **Listes.** Une liste que le script écrit est à lui. Une clé d'un élément qu'il n'écrit pas n'est pas gardée ; le journal la nomme si aucun élément écrit ne l'a.
3. **Classe changée.** L'état appartient à la classe qui l'a enregistré. Une autre classe ne le reçoit pas et ne l'écrit pas.
4. **État protégé.** Le script reçoit sa propre copie de l'état. Ce qu'il en fait ne change ni le fichier, ni les copies de l'entité.
5. **Erreur dans `Save`.** L'enregistrement est refusé avec un message qui nomme le script, et l'éditeur reste ouvert.

**Règle moderne** : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

**Équivalent moderne** : dans ces moteurs, un jeu n'écrit pas de code pour que l'éditeur garde les données de ses scripts. Ici, un script sans `Save` ne perd plus son état.

### Hors périmètre

- Les clés inconnues des autres formats, et une ligne de journal pour elles. Si l'auteur la veut, elle aura son propre change.
- `[SerializedProperty]` pour les scripts, comme pour les composants (ADR-0118). C'est la suite naturelle, à planifier à part.
- `project.save` qui répond `saved: true` quand une cutscene n'a pas été enregistrée (D15).

## Capabilities

### New Capabilities

- `script-saved-state`: ce que l'éditeur enregistre de l'état d'un script de gameplay, et à quelle classe cet état appartient.

### Modified Capabilities

Aucune.

## Impact

- **Services d'édition** : `EditorEntityJsonSerializer`.
- **Runtime** : `Entity` et `World` retiennent le nom de la classe à qui appartient l'état, ne le donnent plus à une autre classe, et en donnent une copie au script. Un jeu qui remplace la classe de script d'une entité chargée est concerné : le nouveau script ne reçoit plus l'ancien état. Rien n'est enregistré par le runtime (ADR-0527).
- **Formats** : aucun nouveau champ. Seuls changent les fichiers dont un script perdait des clés, et ceux dont la classe du script a changé.
- **Taille** : S. 2 tâches, un commit chacune.

## Documentation Impact

- **Engine** : `scripting-and-coroutines.md` (état enregistré, limites, renommage d'une clé), `world-and-entities.md` (clé `script`).
- **Editor** : `scripting-and-coroutines-editor.md` (enregistrement, classe changée), `world-and-entities-editor.md` (section Saving).
- **Architecture** : `scripting-and-coroutines.md` (lignes « State » et « Script state »).
- **Tutorials** : aucun.
- **ADR** : ADR-0543, `Accepted` by the author.
- **Screenshots** : aucune.
- **Examples** : aucun.
- **Documentation validation** : `python Tools/check_docs.py --strict` à chaque tâche.
