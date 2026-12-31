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
- **D5. Steering (ADR-0589).** La force est multipliée par `temps × 60`, puis la vitesse est limitée comme aujourd'hui. À 60 par seconde, le facteur vaut 1.
- **D6. Errance (ADR-0589).** Le tirage se fait par pas de 1/60 s accumulés : aucun, un ou plusieurs par mise à jour, quatre au plus.
- **D7. Démo.** Elle accumule le temps et envoie le nombre entier de ticks, au rythme de 60 par seconde.
- **D8. Balayage déjà en contact (S05-D14).** Les deux requêtes rendent la position de départ, comme le fait déjà celle qui cherche le contact le plus proche.

## Risks / Trade-offs

- [Un jeu réglé à 30 images par seconde avec une physique au ralenti va deux fois plus vite] → écrit dans l'ADR et le guide ; `MaxSubSteps = 1` redonne l'ancien comportement.
- [Jusqu'à quatre pas de physique dans une image lente] → le coût est borné ; mesure dans la tâche 2.1.
- [Le facteur du steering n'est exact que pour une force constante] → un test accepte un petit écart entre 30 et 144 mises à jour, et l'écrit.
