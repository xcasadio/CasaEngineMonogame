# Character Controller: design notes

> **Status:** Design only
> **Verified against:** `7bb760f7`
> **Summary:** Character controller features that the code does not contain: crouch and prone, full moving platforms, controller-integrated foot IK, ladders and other traversal moves, network prediction, deterministic replay, a dedicated debug draw and initial depenetration.
> **Code:** none yet; the implemented controller is described in [character-controller-features.md](character-controller-features.md)

## Exclusions restantes de la V1

Ces sujets ne sont pas construits ; les requetes physiques (sweeps) et le solveur de base sont en place pour les accueillir :

- Crouch/prone.
- Moving platforms completes : rotation et attache ne sont pas suivies, seule la vitesse lineaire du sol est heritee (c'est la partie implementee).
- IK pieds integre au controller ; un solveur IK deux os existe cote animation (`IkSolverTwoBone`).
- Ladders, ledge grab, wall jump, swimming, flying.
- Prediction reseau.
- Replay deterministe.

## Travail propose non realise

- Depenetration initiale dediee : exposer et utiliser une requete overlap ou depenetration pour sortir d'un etat initial deja en collision (le multi-hit `ShapeSweepPenetrating` existe, le controller ne l'utilise pas).
- Rendu debug dedie au controller : rendu de la capsule, des sweeps, des normales et du sol. Aujourd'hui seules des donnees de debug sont exposees.
- Abstraction de masque de collision propre a CasaEngine : si elle est creee, elle devra mapper vers le filtrage physique existant (les canaux du profil de collision).
- Controleur 2D : a traiter separement du controleur 3D.
- Controleur dynamique base sur rigid body : utile plus tard pour ragdoll, objets physiques, knockback violent ou vehicules ; il ne donne pas le niveau de controle attendu pour la locomotion principale.
