# Design

## Context

Voir `proposal.md` et `specs/particle-simulation/spec.md`. Décision enregistrée dans l'ADR-0407. Dépend de `add-subtractive-particle-blend` pour la démo et la version 8 du format.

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
4. **Indépendance de la cadence.** L'angle d'une orbite et la distance d'une radiale sur un pas sont `intensité × durée de vie × ∫ courbe`, l'intégrale étant exacte entre les deux âges relatifs (nouvelle méthode `FloatCurve.Integrate`). Les accélérations restent en Euler semi-implicite, comme la gravité : elles convergent avec la cadence, sans être exactes.
5. **Repère.** Centre et axe sont dans les axes de l'émetteur. En simulation `World`, ils sont placés à chaque pas par la matrice courante de l'émetteur : un anneau suit donc l'émetteur qui bouge. L'axe tourne sans subir l'échelle, avec la même rotation que l'émission (`WorldEmissionRotation` quand un `.vfx` la donne). Un décalage d'origine déplace l'émetteur et ses particules ensemble : rien d'autre à faire.
6. **Sol refusé.** Un émetteur avec un sol et au moins une force est invalide. Le calcul du rebond suppose une accélération constante ; le mélanger donnerait des impacts faux.
   - *Alternative :* couper le vol en segments. *Reportée :* aucun besoin connu ; la validation pourra être levée sans changer le format.
   - Refus retenu pour cette version (décision du coordinateur du 2026-12-24), avec une erreur claire et la limite documentée, sauf si la vérification du plan montre un moyen simple de l'éviter.
7. **Centre dans l'émetteur seulement.** Une convergence vers une ancre s'écrit avec un émetteur posé sur cette ancre, une forme en coquille (`emit_from_shell`) et une `radial` négative. Une clé désignant une autre entité pourra s'ajouter plus tard sans changer les autres.
8. **Tirage.** Une intensité par particule et par force, tirée après tous les tirages existants, seulement si `min ≠ max`. Les valeurs vivent dans un tableau de l'émetteur `[capacité × forces]`, alloué à sa construction : la structure `Particle` ne grossit pas.
9. **Cas dégénérés.** Sur le centre ou sur l'axe, aucune direction n'existe : la force n'agit pas à ce pas. Une radiale négative s'arrête au centre.
10. **Combinaisons plutôt que types nouveaux.** Un rayon variable est une `orbit` et une `radial` depuis l'axe, avec sa courbe ; une montée est une vitesse de départ le long de l'axe, que l'orbite ne change pas : elle tourne la position, pas la vitesse stockée. Un jet radial est une `radial` positive, ou la vitesse de départ d'une forme.
11. **Éditeur.** Le groupe reprend le modèle de **Sub Emitters** : lignes ajoutées, retirées et déplacées, chaque geste est une entrée d'annulation. Le repère (point, axe, sens de rotation) se dessine pour la force sélectionnée, par le moteur de lignes de l'éditeur, et jamais dans la miniature.

## Risks / Trade-offs

- **Une attraction dépasse son centre** : c'est une accélération, la particule oscille. Pour converger sans dépasser, on utilise `radial` négatif ; la documentation le dit.
- **Coût** : quelques produits vectoriels par force et par particule. Une mesure avec 10 000 particules et quatre forces est notée dans la tâche 1.3.

## Migration Plan

Additif : les fichiers 1 à 7 se lisent à l'identique. `simulation.forces` dans une version inférieure à 8 est refusé avec le chemin.
