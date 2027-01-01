## Context

Voir `proposal.md`. Le client et l'éditeur partagent le protocole de `Tools/CasaEngine.Editor.Remote.Protocol/RemoteMessages.cs`. Une commande attend que l'éditeur la traite entre deux images ; une commande dont l'attente est terminée avant son tour n'est jamais exécutée.

## Goals / Non-Goals

**Goals:** une réponse de succès est vraie ; un refus dit pourquoi ; une commande abandonnée par le client ne s'exécute pas plus tard.

**Non-Goals:** interrompre une commande déjà commencée ; changer les délais par défaut ; piloter plusieurs éditeurs à la fois.

## Decisions

- **D1. `project.save`.** La réponse s'appuie sur la même liste de documents modifiés que la fenêtre de l'éditeur. S'il en reste un, la commande échoue et nomme chaque document. Écarté : ajouter les types oubliés un par un, le prochain type serait oublié aussi.
- **D2. Arguments inconnus.** Le refus devient la règle pour toutes les commandes, le choix `refusesUnknownArguments` est supprimé. Le message cite l'argument refusé et les noms acceptés. Un test parcourt toutes les commandes et vérifie que chaque argument lu figure dans leur schéma.
- **D3. Délai (ADR, numéro à attribuer).** La requête porte un champ facultatif : le nombre de secondes que le client attend. L'éditeur prend le plus court entre ce délai et le sien. Une requête sans ce champ se comporte comme aujourd'hui. Le client dit « l'éditeur n'a pas répondu à temps », avec un code de sortie différent de 3. Si la commande avait déjà commencé, le message dit qu'elle a pu aboutir.
- **D4. Éditeur gardé (même ADR).** Le serveur MCP garde l'éditeur de son premier appel, par identifiant de processus, comme il le fait déjà pour un jeu. Quand cet éditeur se ferme, l'appel suivant échoue une fois et le dit ; celui d'après choisit de nouveau. Dépend de la question Q1.
- **D5. Particules.** Une valeur refusée rend faux, avec la cause. Un échec d'écriture utilise `RemoteRefusedException`, comme `sound.create`.
- **D6. Réglages absents.** Mêmes noms et mêmes valeurs que dans les fichiers d'asset. Distance illimitée : la valeur `null`, celle que `sound.get` rend déjà. Reflet en cube : un fichier `.dds` est accepté seulement pour une propriété que le compilateur de matériaux reconnaît comme cube.

## Risks / Trade-offs

- [Un script existant envoie un argument inutile et échoue] → c'est le but ; la rupture est écrite dans la documentation et dans le rapport.
- [Une commande longue, comme une compilation, dépasse 120 s] → le délai par défaut ne change pas ; `--timeout` reste le moyen de l'allonger, et le message le rappelle.
