## Context

Voir `proposal.md`. Le walk mesh se parcourt de triangle en triangle depuis `_currentTriangleId` ; `TryJumpOnWalkMesh` montre l'usage de `Locator.TryWalk`, mais refuse tout le déplacement au premier mur.

## Goals / Non-Goals

**Goals:** un déplacement demandé finit, à un endroit permis, et rend le mode du joueur.

**Non-Goals:** nouveau mode de déplacement ; événements de segment pendant le root motion au-delà de ce que fait la marche.

## Decisions

- **D1. Root motion sur walk mesh (ADR-0582).** `Move` choisit le chemin du walk mesh quand le contrôleur est dans ce mode. Le déplacement horizontal passe par le même code que la marche : glissement le long du bord, triangles verrouillés, obstacles. La hauteur vient de la surface ; la part verticale du clip est ignorée. Un déplacement plus long qu'un pas de marche est découpé, pour ne sauter aucun triangle. Écarté : s'arrêter net au bord, qui bloque un personnage qui frôle un mur.
- **D2. Axes.** Tous les calculs passent par `GetMotionAxes`. Le résultat pour Y vers le haut est identique, valeur pour valeur.
- **D3. Mode rendu.** Le mode à rendre est mémorisé quand aucun ordre n'est en cours, et passé de l'ordre remplacé à celui qui le remplace. Si le jeu change le mode pendant l'ordre, la règle actuelle est gardée.
- **D4. Dash sur walk mesh (ADR-0582).** `RequestDash` répond faux et ne garde rien.
- **D5. Obstacles.** Une fois par mise à jour du monde, l'index compare position et taille de chaque obstacle et mur à celles inscrites, et ne se reconstruit que si l'une a changé. Pas d'allocation quand rien ne bouge.
- **D6. Fin de navigation.** Quand le pilote s'arrête sans être arrivé, ou quand aucun chemin n'existe, l'agent n'a plus ni chemin ni destination. La cinématique lit déjà cet état comme « Cancelled ». Un ordre nouveau donné dans la même mise à jour n'est pas annulé.

## Risks / Trade-offs

- [Un chemin introuvable était peut-être redemandé plus tard] → `_needsPath` n'est vrai qu'une fois : aucune nouvelle demande n'a lieu aujourd'hui. Un test le fixe.
- [Comparer les obstacles coûte à chaque mise à jour] → une boucle simple sur les inscrits ; mesure avec mille obstacles notée dans la tâche.
