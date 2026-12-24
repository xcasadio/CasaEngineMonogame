# Design

## Context

Voir `proposal.md` et `specs/particle-simulation/spec.md`. Décision enregistrée dans l'ADR-0439. Dépend de `add-subtractive-particle-blend` pour la démo et la version 8 du format.

Deux lectures existent : `Update(elapsed)`, au temps variable, et `Step(stepsPerSecond)`, avancée par l'horloge du jeu. Les deux passent par `Integrate`, donc les forces y vont une seule fois.

## Goals / Non-Goals

**Goals** : décrire un anneau, une spirale, un tourbillon ou une aspiration sans code de jeu ; un résultat d'orbite et de radiale indépendant de la cadence ; aucun changement, au bit près, pour un émetteur sans force.

**Non-Goals** : un graphe de modules libre, une simulation physique entre particules.

## Decisions

1. **Une liste typée, pas quatre modules fixes.** Un effet peut combiner deux attractions ou une orbite et une radiale. Chaque objet porte `type`, et un type inconnu est une erreur de chargement.
   ```json
   "simulation": { "forces": [
     { "type": "orbit",  "center": [0, 0, 0], "axis": [0, 1, 0], "strength": { "min": 180, "max": 240 } },
     { "type": "radial", "from": "axis", "strength": { "min": -1.5, "max": -1.5 },
       "over_lifetime": [ { "time": 0, "value": 0 }, { "time": 1, "value": 1 } ] } ] }
   ```
   `center` vaut (0, 0, 0) par défaut, `axis` (0, 1, 0), `from` `point`, `over_lifetime` 1. L'écriture des plages et des courbes reprend la forme exacte du sérialiseur existant.
2. **Accélérations et déplacements.** `attraction` et `vortex` s'ajoutent à l'accélération, comme la gravité : elles subissent le frein, l'amortissement et la courbe de vitesse. `orbit` et `radial` déplacent la position sans toucher à la vitesse stockée ; frein, amortissement et courbe de vitesse ne les changent pas (Godot dit la même chose de `orbit_velocity`).
3. **Ordre d'un pas.** Gravité et accélérations dans l'ordre de la liste ; frein ; déplacement par la vitesse ; orbites et radiales dans l'ordre de la liste ; amortissement ; puis la rotation, la taille et la couleur, inchangées. Les accélérations lisent la position du début du pas.
4. **Indépendance de la cadence.** L'angle d'une orbite et la distance d'une radiale sur un pas sont `intensité × durée du pas × moyenne de la courbe` entre les deux âges relatifs. La moyenne est exacte (nouvelle méthode `FloatCurve.Average`). La durée de vie n'entre pas dans la formule : en `Step`, elle est arrondie à un nombre entier de pas, et l'orbite ne tournerait plus à la vitesse écrite. Les accélérations restent en Euler semi-implicite, comme la gravité : elles convergent avec la cadence, sans être exactes.
5. **Repère.** Centre et axe sont dans les axes de l'émetteur. En simulation `World`, ils sont placés à chaque pas par la matrice courante de l'émetteur : un anneau suit donc l'émetteur qui bouge. L'axe tourne sans subir l'échelle, avec la même rotation que l'émission (`WorldEmissionRotation` quand un `.vfx` la donne). En `Local`, mètres et m/s suivent l'échelle de l'émetteur au dessin ; en `World`, non. Un décalage d'origine déplace l'émetteur et ses particules ensemble : rien d'autre à faire.
6. **Forces et sol ensemble.** `MoveAgainstGround` ne demande une accélération constante que pendant un pas, et les forces sont évaluées une fois, au début du pas.
   - `attraction` et `vortex` s'ajoutent à l'accélération donnée au calcul du rebond.
   - `orbit` et `radial` s'appliquent après le vol. Une particule posée n'en garde que la part horizontale ; sinon, sa hauteur est ramenée au sol si elle passe dessous, et le contact a lieu au pas suivant.
   - Les deux branches de petit rebond n'ajoutent aujourd'hui que l'accélération verticale à la vitesse : l'horizontale y est perdue pendant un pas, déjà avec une gravité oblique. Elles l'ajouteront. Avec une gravité verticale, le résultat reste identique au bit près.
   - Un retour au sol dans le même pas tient toujours la particule à son point d'impact jusqu'au pas suivant (ADR-0374) : elle perd alors la fin du pas, accélération latérale comprise.
   - *Limite :* une orbite **inclinée** qui traverse le sol reste sûre, mais sa position finale dépend nettement de la cadence.
7. **Centre dans l'émetteur seulement.** Une convergence vers une ancre s'écrit avec un émetteur posé sur cette ancre, une forme en coquille (`emit_from_shell`) et une `radial` négative. Une clé désignant une autre entité pourra s'ajouter plus tard sans changer les autres.
8. **Tirage.** Une intensité par particule et par force, tirée après tous les tirages existants, seulement si `min ≠ max`. Les valeurs vivent dans un tableau de l'émetteur `[capacité × forces]`, alloué à sa construction : la structure `Particle` ne grossit pas.
9. **Cas dégénérés.** Sur le centre ou sur l'axe, aucune direction n'existe : la force n'agit pas à ce pas. Une radiale négative s'arrête au centre.
10. **Combinaisons plutôt que types nouveaux.** Un rayon variable est une `orbit` et une `radial` depuis l'axe, avec sa courbe ; une montée est une vitesse de départ le long de l'axe, que l'orbite ne change pas : elle tourne la position, pas la vitesse stockée. Un jet radial est une `radial` positive, ou la vitesse de départ d'une forme. Une vitesse de départ radiale avec une `orbit` ne donne pas une spirale, puisque la vitesse stockée ne tourne pas : il faut une `radial`.
11. **Éditeur.** Le groupe reprend le modèle de **Sub Emitters** : lignes ajoutées, retirées et déplacées, chaque geste est une entrée d'annulation. Le repère (point, axe, sens de rotation) se dessine pour la force sélectionnée, par le moteur de lignes de l'éditeur, et jamais dans la miniature.

## Risks / Trade-offs

- **Une attraction dépasse son centre** : c'est une accélération, la particule oscille. Pour converger sans dépasser, on utilise `radial` négatif ; la documentation le dit.
- **Coût** : quelques produits vectoriels par force et par particule. Une mesure avec 10 000 particules et quatre forces est notée dans la tâche 1.3.

## Migration Plan

Additif : les fichiers 1 à 7 se lisent à l'identique. `simulation.forces` dans une version inférieure à 8 est refusé avec le chemin.
