## Context

Voir `proposal.md`. Le calcul vit dans un chemin chaud : aucune allocation par mise à jour.

## Goals / Non-Goals

**Goals:** après n'importe quel nombre de mélanges, un clip qui se balance laisse le personnage dans sa direction.

**Non-Goals:** rendre la pose différente ; changer le root motion d'un clip joué seul.

## Decisions

- **D1. Séparer le balancement du vrai tour (ADR, numéro à attribuer).** Un clip en boucle dont la racine finit avec la rotation du départ, à 1° près, et ne s'en écarte jamais de 90° ou plus, a un **balancement** : sa rotation au temps courant, par rapport à la rotation tenue au départ. Tout autre clip (sans boucle, demi-tour, pirouette) n'en a pas, et garde le calcul actuel. Le classement est fait une fois, quand le clip commence à jouer.
- **D2. Mélanger le balancement comme la pose.** Chaque nœud rend son déplacement hors balancement et son balancement du moment ; les nœuds de mélange pondèrent les deux. Le contrôleur garde le dernier balancement appliqué et donne au jeu la différence. À poids 1, le résultat est celui d'aujourd'hui ; à poids 0, le balancement est rendu en entier.
- **D3. La translation suit la même règle.** Elle est mélangée hors balancement, puis tournée par l'inverse du balancement appliqué à la mise à jour précédente : la trajectoire reste celle du clip.
- **D4. Départs.** `Play`, `PlayGraph`, `Stop` et `Seek` repartent du balancement de la nouvelle pose, sans tourner le personnage : règle de l'ADR-0579.

Écartés :

- Mesurer de nouveau sur la pose mélangée : le retour en arrière à la boucle reviendrait (S14-D24).
- Tenir de nouveau l'orientation quand le poids quitte zéro : essayé pour l'ADR-0579, 3,5° d'écart restaient.
- Rendre le balancement de tous les clips : un demi-tour interrompu se déferait pendant le fondu.

## Risks / Trade-offs

- [Un clip juste au-dessus d'un seuil garde la dérive] → limite écrite dans le guide.
- [Une marche en cercle qui se balance aussi garde sa dérive] → limite écrite : elle tourne vraiment.
- [Un jeu a compensé la dérive] → rupture signalée dans le rapport et l'ADR.
- La règle D1 à D3 est calculée, pas encore exécutée dans le moteur : les tests de la tâche 1.1 la prouvent ou arrêtent la tâche.
