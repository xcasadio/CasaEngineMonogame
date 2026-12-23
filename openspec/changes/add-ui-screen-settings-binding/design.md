# Design

## Context

Un `.uiscreen` décrit le comportement d'un écran sans code. Ses commandes sont des listes d'actions sans condition (ADR-0078). Il faut garder cette simplicité : les conditions vont dans les sélecteurs, pas dans les listes.

## Goals / Non-Goals

**Goals:** un menu d'options complet sans DLL ; aucune image ni aucun texte imposé par le moteur.

**Non-Goals:** un système de liaison de données général pour les écrans sans code.

## Decisions

1. **Un champ `selectors` dans l'enveloppe.** Exemple :

   ```json
   "remember_state": true,
   "selectors": [
     { "element": "rowSound", "setting": "audio.output",
       "options": [
         { "value": "stereo", "marker": "soundStereoOn" },
         { "value": "mono", "marker": "soundMonoOn" } ] },
     { "element": "rowPlayer", "state": "player",
       "options": [
         { "value": "one", "marker": "playerOneOn", "command": "ConfigureOne" },
         { "value": "two", "marker": "playerTwoOn", "command": "ConfigureTwo",
           "available_when": { "gamepad_connected": 2 } } ] }
   ]
   ```

   Un sélecteur a soit `setting`, soit `state`, jamais les deux. Autre choix : `ComboBox` de MGUI ; refusé, car il lit haut et bas, ouvre une liste et impose son dessin. Autre choix : un modèle de vue générique ; refusé, car il ouvre un système de liaison entier pour un seul besoin.

2. **La valeur choisie se montre par un marqueur.** `marker` nomme un élément visible seulement quand l'option est choisie, et qui garde sa place une fois caché, comme dans `focus_markers`. L'écran dessine donc ce qu'il veut : texte, image ou les deux.

3. **Gauche et droite vont d'abord au sélecteur qui a le focus.** `UINavigationInput` demande à l'écran du dessus avant d'envoyer la direction à MGUI, sur le modèle de `SubmitOrCancelPressed`. Cette demande passe avant le filtre `navigation_directions` : un écran `vertical` garde ses sélecteurs horizontaux. La répétition d'une direction tenue est celle de la mise en correspondance. Un projet sans `UIInputMapping` est refusé au chargement, comme pour `cancel_command`.

4. **Le changement boucle par défaut.** `wrap: false` l'arrête aux bouts. Une option non disponible est sautée. Si la valeur active devient non disponible, elle reste montrée, et sa commande ne part pas.

5. **Valider lance la commande de l'option choisie.** C'est ce qui remplace une condition dans une liste d'actions. Sans `command` sur l'option, le `CommandName` du bouton garde son effet. Un bouton avec les deux est refusé au chargement.

6. **`available_when` n'a qu'une condition : `gamepad_connected`, de 1 à 4.** Elle est lue quand le joueur agit (gauche, droite, clic, valider), sans allocation : rien ne la montre à l'écran, la relire à chaque image n'apporterait rien. D'autres conditions s'ajouteront quand un besoin existera.

7. **Une action de réglages finit sa liste, puis donne la main à une commande.** `save_settings` porte `succeeded_command` et `failed_command` ; `reload_settings` porte aussi `not_found_command`. Toutes sont facultatives. L'action doit être la dernière de sa liste : la suite est la commande du résultat, lancée comme une commande de fin d'animation. Un résultat « invalide » ou « erreur disque » lance `failed_command`.

8. **Un message « en cours » n'a pas besoin de nouveauté.** `animate`, `wait_animations`, puis `save_settings` : l'attente bloque déjà les entrées. Le moteur n'impose aucune durée.

9. **`remember_state` garde le focus et les états en mémoire vive.** La clé est l'identifiant de l'asset. Rien n'est écrit sur le disque. La mémoire est vidée quand une session de Play commence dans l'éditeur ; un jeu n'a qu'une session et ne charge qu'un projet. Un élément retrouvé qui ne peut plus prendre le focus laisse la place à `default_focus`.

10. **Un sélecteur suit la valeur active.** Il s'abonne à l'évènement de changement et se désabonne à la fermeture : un rechargement ou un changement venu du code se voit tout de suite.

11. **Contrôle au chargement, avec contexte.** Comme pour le reste de l'enveloppe : élément, réglage, valeur, marqueur ou commande inconnus, valeurs manquantes d'un réglage, marqueur partagé. L'erreur nomme l'enveloppe et le sélecteur.

12. **ADR** : un seul, pour les décisions 1, 3, 5, 7 et 9. Prendre le premier numéro libre au moment d'écrire.

## Risks / Trade-offs

- **La direction passe par un nouveau chemin avant MGUI** → tests sur l'ordre : sélecteur, puis filtre, puis MGUI ; et sur l'attente, qui doit tout bloquer.
- **Les écritures se font sur le thread du jeu** → fichier petit et écrit à la demande, même choix qu'ADR-0044.
- **La manette n'a pas été essayée en vrai par les tests existants** → essai manuel de l'auteur dans la tâche 4.1.

## Migration Plan

Rien à migrer.

## Open Questions

Aucune. **Accord de l'auteur, 2026-12-23** : plan approuvé, avec l'option recommandée pour chaque question (Q1 : A, Q2 : A (plan `add-ui-input-for-every-gamepad`)).
