## Context

Voir `proposal.md`. `AnimationState.TimeSeconds` n'est pas ramené dans la boucle : le nombre de tours se calcule, comme `DispatchAnimationEvents` le fait déjà. Le code de l'animation est un chemin chaud : aucune allocation.

## Goals / Non-Goals

**Goals:** le résultat d'une seconde d'animation est le même en une mise à jour ou en cent vingt.

**Non-Goals:** événements des nœuds d'un graphe d'animation ; mélange du root motion d'une couche ; nouvelle API de choix de couche.

## Decisions

- **D1. Root motion d'un tour (ADR-0579).** Quand l'état a passé la fin de sa boucle, le déplacement est la somme : position précédente → fin du clip, tours entiers, début du clip → position actuelle. La rotation se compose dans le même ordre. Les poses de début et de fin de la racine sont lues une fois au départ de l'état. En fondu, chaque état donne son propre déplacement et le poids du fondu les mélange. Un nœud de graphe donne le déplacement de son clip et le nœud de mélange applique ses poids ; un nœud qui ne sait pas le donner garde le calcul actuel et la documentation le dit. Écarté : ignorer l'image du tour, qui perd un morceau de marche.
- **D2. Événements des couches (ADR-0579).** Après l'avance des couches, chaque couche active lance ses événements par le même événement public, puis par le même lecteur de sons. Ordre : état courant, puis couches par numéro. Une couche de poids nul, désactivée ou en pause ne lance rien. Aucun événement n'est perdu si un abonné change une couche pendant l'appel : la mise à jour suivante repart du nouvel état.
- **D3. PingPong (ADR-0580).** Aller puis retour, sans fin (réponse de l'auteur du 2026-12-31). Une période vaut deux fois la durée. Un événement part à l'aller et au retour, une seule fois au point où le sens change. Le signal de boucle part à la fin de chaque période. L'éditeur lit le clip de la même façon.
- **D4. Même animation.** `SetCurrentAnimation` compare l'animation elle-même ; demander celle qui joue la laisse continuer, comme aujourd'hui.
- **D5. Police.** Quand une police est libérée, l'entrée encore tenue de même famille est inscrite à nouveau ; sinon la famille est retirée.
- **D6. Calques (ADR-0581, accepté par l'auteur le 2026-12-31).** L'avance reste dans `Update`. La soumission passe au début du dessin, avant la passe des vues. Les quads d'effet (`EffectQuadComponent`) ont le même défaut, accepté dans son commentaire : ils passent avec les calques, sinon leur ordre changerait à clé de tri égale.

## Risks / Trade-offs

- [Le root motion d'un graphe est plus large que celui d'un clip] → tâche séparée ; si un nœud demande une nouvelle API publique, elle passe en ⚠️.
- [Un son de couche double celui du corps] → c'est le contenu qui décide ; l'effet est écrit dans le guide.
- [Ordre des calques à l'écran] → les tests de soumission existants restent verts sans être modifiés, sauf le moment de l'appel.
