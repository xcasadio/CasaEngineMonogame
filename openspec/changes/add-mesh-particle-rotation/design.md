# Design

## Context

Voir `proposal.md` et `specs/particle-simulation/spec.md`. Décision enregistrée dans l'ADR-0408.

## Goals / Non-Goals

**Goals** : une culbute lisible et réglable, exacte quelle que soit la cadence, qui se calme au rebond ; aucun changement pour les maillages existants.

**Non-Goals** : une physique de corps rigide, avec inertie et couple.

## Decisions

1. **Orientation finale = rotation propre, puis orientation de base.** L'orientation de base est celle de l'émetteur, de la vitesse ou de la caméra (`mesh_alignment`). La rotation propre est exprimée dans ses axes : un projectile peut ainsi vriller autour de son avant, et un halo tourner face à la caméra.
2. **Un vecteur de vitesse angulaire.** Les trois valeurs X, Y, Z forment un vecteur ω : son sens est l'axe, sa longueur la vitesse.
   - *Alternative :* trois angles additionnés. *Rejetée :* le résultat dépend de l'ordre des axes et la culbute se bloque près de certains angles.
3. **Intégration exacte.** L'axe d'une particule ne change pas ; l'angle d'un pas est `vitesse courante × durée du pas × moyenne de la courbe` entre les deux âges relatifs (`FloatCurve.Average`, livrée par `add-particle-forces`). L'amortissement est appliqué après la rotation du pas, par `exp(−k·dt)`, comme `Damping`. Sans amortissement ni contact, l'orientation ne dépend pas de la cadence.
4. **Rotation de départ.** `mesh_yaw_degrees`, puis la rotation X, Y, Z de départ. Les trois angles suivent la convention des rotations de `mesh` d'un `.vfx` (`VisualEffectRuntime.ComposeRotation`, `CreateFromYawPitchRoll(Y, X, Z)`) : Z, puis X, puis Y, autour des axes de base.
5. **Orientation stockée à part.** Le quaternion de la rotation propre, ω, la vitesse affichée et la dernière direction vont dans un tableau parallèle de l'émetteur, alloué seulement s'il en a besoin : la structure `Particle` ne grossit pas. En `World`, l'orientation de l'émetteur reste figée à la naissance, comme aujourd'hui. L'instantané de dessin copie le tout : pause, retour arrière et dessin à l'heure de l'horloge suivent sans code propre.
6. **Alignement sur la vitesse.** La **vitesse affichée** est `vitesse × courbe de vitesse + orbites (ω × r) + radiales`, calculée à la position courante, **dès la naissance**. À la naissance, la direction d'émission ne sert que si cette vitesse est nulle ; ensuite, la dernière direction connue est gardée. `add-particle-ribbons-and-stretch` réutilise cette direction pour le panneau étiré.
7. **Alignement sur la caméra** (`camera_plane`, le nom et la loi de l'élément `mesh`). Il est calculé au dessin, pour chaque vue : rien n'est stocké. Loi du plan de la caméra (tous les modèles ont la même orientation), plus stable qu'une visée du point de la caméra, et commune avec l'élément `mesh` d'un `.vfx` (voir `proposal.md`, « Coordination »).
8. **Rebond.** À chaque contact enregistré, y compris un contact différé au pas suivant, ω est multiplié par `angular_retention`. La valeur par défaut est 1 : un réglage absent ne freine rien. L'entrée au repos met ω à zéro : un objet posé ne tourne pas sur place.
   - *Limite :* le contact est daté à l'intérieur du pas, mais la rotation du pas utilise la vitesse d'avant le contact.
9. **Mode `Mesh` seulement.** Ces réglages sont refusés dans un autre mode. Quitter `Mesh` dans l'inspecteur les efface dans la même entrée d'annulation, comme les autres réglages incompatibles.
10. **Limites (boîte englobante).** Dès qu'une rotation propre ou un alignement autre que `emitter` est utilisé, la boîte d'une particule contient la sphère centrée sur elle qui englobe le modèle dans toutes ses orientations. Sinon, un modèle long qui culbute serait éliminé au bord du champ.
11. **Tirages** après ceux des forces, seulement pour un axe dont `min ≠ max`.
12. **Clés.** `initial.mesh_rotation_degrees`, `initial.mesh_angular_velocity`, `simulation.mesh_angular_damping`, `simulation.mesh_angular_velocity_over_lifetime`, `collision.angular_retention`, `renderer.mesh_alignment`.

## Risks / Trade-offs

- **Le maillage peut traverser le sol** : la collision est celle d'un point (ADR-0371). La culbute le rend plus visible ; un sol légèrement plus haut le corrige dans les données.
- **Débris figés de travers** : une particule au repos garde son dernier angle. C'est le comportement attendu d'un effet, pas d'un corps rigide.

## Migration Plan

Additif : fichiers 1 à 7 lus à l'identique. Les nouvelles clés dans une version inférieure à 8 sont refusées avec leur chemin.
