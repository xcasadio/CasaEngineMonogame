## Context

Voir `proposal.md`. Les réglages existants ont été choisis à 60 mises à jour par seconde. Le déplacement des personnages rattrape déjà jusqu'à quatre pas par image (`CharacterMotionSystem.DefaultMaxStepsPerFrame`).

## Goals / Non-Goals

**Goals:** même résultat après une seconde à 30, 60 et 144 mises à jour par seconde, à la précision du pas près ; rien ne change à 60.

**Non-Goals:** passer le steering en unités physiques, qui obligerait à refaire tous les réglages ; rattraper un gel de plusieurs secondes.

## Decisions

- **D1. Supprimer `Axis` et `AxisManager`.** Les corriger serait entretenir du code que rien n'appelle. Le test `KeyPositionBindingTests` qui utilise `Axis` garde sa partie sur `InputMapping`.
- **D2. Axe de souris (ADR-0589).** Le seuil compare la vitesse, ramenée au déplacement qu'elle ferait en 1/60 s. `Value` reste le déplacement de la mise à jour : sa somme ne dépend pas de la cadence. La molette reste en crans. En pause ou à temps nul, l'axe n'est pas pressé.
- **D3. Physique (ADR-0587).** `MaxSubSteps` passe de 1 à 4, comme les personnages : vitesse juste jusqu'à 15 images par seconde. En dessous, le surplus est encore jeté, pour qu'une image lente n'en crée pas une plus lente. Les contacts des pas d'une même image sont réunis : aujourd'hui le tampon est vidé à chaque pas, et un contact bref du premier pas serait perdu. Écarté : aucun maximum.
- **D4. Saut (ADR-0588).** `JumpMove` reçoit une durée en secondes par une fabrique nommée, `JumpMove.WithDuration`. Le constructeur actuel disparaît : un simple changement de type laisserait un nombre de pas se lire comme des secondes, sans erreur. `Duration` et `ElapsedTime` remplacent `StepCount` et `StepsDone`. La fin est atteinte à la tolérance du pas près, pour qu'une durée de N pas finisse au N-ième.
- **D5. Steering (ADR-0589).** L'agent calcule sa commande par pas de 1/60 s accumulés, quatre au plus, et la garde quand une mise à jour ne contient aucun pas ; la première mise à jour à temps non nul en calcule une tout de suite. Un pas est le calcul d'avant à 60 : vitesse plus force divisée par la masse, limitée. Entre deux pas d'une même mise à jour, l'agent estime la vitesse et la position que la commande donnerait au corps, sans jamais écrire dans le corps ; pas d'estimation sans corps cinématique ou dynamique, ni avec un contrôleur de personnage sans pont physique, ni avec le pont physique en mode force (il intègre déjà la force sur le temps écoulé). `IdleBrakingFactor` est ce qui reste de la vitesse après 1/60 s. En mode vitesse voulue, le pont physique n'écrit la vitesse du corps que dans une mise à jour qui a calculé une commande, pour ne pas effacer une vitesse donnée par le jeu (seconde relecture du 2026-12-31). Écarté (relecture du 2026-12-31) : multiplier la force par `temps × 60`, qui fait osciller un agent sous 60 et change la vitesse d'un personnage avec la cadence.
- **D6. Errance (ADR-0589).** Le tirage se fait par pas de 1/60 s accumulés : aucun, un ou plusieurs par mise à jour, quatre au plus.
- **D7. Démo.** Elle accumule le temps et envoie le nombre entier de ticks, au rythme de 60 par seconde, quatre au plus par mise à jour.
- **D8. Balayage déjà en contact (S05-D14).** Les deux requêtes rendent la position de départ, comme le fait déjà celle qui cherche le contact le plus proche.

## Risks / Trade-offs

- [Un jeu réglé à 30 images par seconde avec une physique au ralenti va deux fois plus vite] → écrit dans l'ADR et le guide ; `MaxSubSteps = 1` redonne l'ancien comportement.
- [Jusqu'à quatre pas de physique dans une image lente] → le coût est borné ; mesure dans la tâche 2.1.
- [La commande d'une mise à jour est calculée avant que le corps bouge et s'applique à toute la mise à jour] → les tests acceptent 0,3 unité ou 5 % d'écart avec 60 sur la distance, et l'écrivent. Exclu : l'instant d'arrivée de `FollowPath` avec le pont physique en mode force (5 s d'écart entre 15 et 60, identiques avant le chantier).
