# Design

## Context

Unreal (`GameUserSettings`) et Godot (`ConfigFile` dans `user://`) gardent les réglages du joueur à part des parties. Ici, un projet sans DLL doit pouvoir le faire avec ses seules données.

## Goals / Non-Goals

**Goals:** des réglages déclarés en données ; une API simple pour un jeu avec DLL ; un fichier abîmé ne bloque jamais le jeu.

**Non-Goals:** profils multiples ; migration de fichiers entre versions, au-delà des règles de la décision 5.

## Decisions

1. **Un asset `.userSettings`, nommé par la clé de projet `UserSettings`.** Même forme que `UIInputMapping`. Exemple :

   ```json
   {
     "id": "…",
     "name": "player-settings",
     "settings": [
       { "name": "audio.output", "type": "choice", "values": [ "stereo", "mono" ], "default": "stereo", "engine_target": "audio.output_mode" },
       { "name": "game.hints", "type": "boolean", "default": true }
     ]
   }
   ```

   Autre choix : déclarer dans le fichier de projet ; refusé, car ce fichier mélange déjà beaucoup de sujets. Autre choix : `.typeddata` (ADR-0388) ; refusé, car il demande au code d'enregistrer un type C#.

2. **Un service `UserSettingsService`, propriété `GameSettings.UserSettings`.** Noms proposés. Il n'y a pas de localisateur de services dans le moteur ; `GameSettings.SaveGames` suit déjà ce modèle. Il offre : lire, changer, remettre au défaut, enregistrer, recharger, et un évènement de changement qui porte le nom du réglage. Changer pour la même valeur ne lève pas l'évènement. Un nom inconnu ou une valeur non permise venant du code est une erreur de développement : exception.

3. **Un fichier JSON lisible, à part des parties.** Chemin : `LocalApplicationData/<ProjectName>/UserSettings/settings.json`. L'écriture réutilise `SaveGameFileStorage` (remplacement atomique, taille bornée, erreurs journalisées), avec le dossier et l'extension en paramètre. `SaveGameService` n'est pas réutilisé tel quel : ses champs sont fixés par un objet C#, alors que la liste des réglages vient des données et change d'une version à l'autre. Pas de somme de contrôle : on doit pouvoir corriger ce fichier à la main.

4. **Un changement agit tout de suite ; l'écriture est demandée.** Le jeu choisit quand enregistrer. Un jeu qui veut enregistrer à chaque changement appelle « enregistrer » depuis l'évènement.

5. **Tout ou rien au chargement.** Le fichier entier est lu et vérifié avant d'appliquer quoi que ce soit.
   - Réglage absent du fichier : son défaut. Une nouvelle version du jeu peut donc ajouter un réglage.
   - Nom inconnu : ignoré. Une version peut donc retirer un réglage.
   - Valeur non permise ou JSON illisible : le fichier est refusé et rien ne change.

6. **Résultats typés.** Enregistrer : réussi, erreur disque. Recharger : chargé, absent, invalide, erreur disque. Un problème de fichier n'est jamais une exception (même règle qu'ADR-0044).

7. **Lecture au démarrage, avant le premier monde.** Après l'enregistrement des lecteurs d'assets et le mixeur du projet dans `CasaEngineGame.Initialize`. Absent, invalide ou erreur : les défauts, plus une ligne de journal sauf si le fichier est absent. Sous gestion externe des vues, donc dans l'éditeur, rien n'est lu au démarrage. *Correction du 2026-12-23* : le plan disait « sans objet dans l'éditeur », alors que Q3 : A veut un jeu qui part des défauts. Chaque session de Play déclare donc les réglages à leur défaut, garde ses enregistrements en mémoire et les oublie à l'arrêt ; le fichier du joueur n'est ni lu ni écrit.

8. **`engine_target` est une liste fermée, codée dans le moteur.** Chaque cible dit quelles valeurs elle accepte, et la déclaration est refusée si une valeur n'en fait pas partie. Pas de réflexion ni de chemin de propriété libre : une donnée ne doit pas pouvoir toucher n'importe quoi. La première cible, `audio.output_mode`, demande `add-audio-mono-output`. *Précisions du 2026-12-23* : deux réglages ne peuvent pas nommer la même cible ; pendant une session de Play, la cible suit les réglages du jeu, et l'éditeur reprend sa sortie stéréo à l'arrêt.

9. **ADR** : un seul, pour les décisions 1, 3, 5 et 8. Prendre le premier numéro libre au moment d'écrire.

## Risks / Trade-offs

- **Deux systèmes de réglages avec l'affichage** → limite écrite dans la documentation (Q2).
- **Une valeur retirée d'une liste fait refuser les anciens fichiers en entier** → c'est le prix du tout ou rien ; la documentation conseille de ne pas retirer une valeur publiée.
- **`ProjectName` absent ou invalide** → même erreur de développement que pour les parties, mais au démarrage ; le message nomme la clé à remplir.
- **Le nom du fichier est public et modifiable** → il est lu comme une entrée non fiable : taille bornée, valeurs vérifiées.

## Migration Plan

Rien à migrer : aucun projet n'a de réglages déclarés.

## Open Questions

Aucune. **Accord de l'auteur, 2026-12-23** : plan approuvé, avec l'option recommandée pour chaque question (Q1 : A, Q2 : A, Q3 : A).
