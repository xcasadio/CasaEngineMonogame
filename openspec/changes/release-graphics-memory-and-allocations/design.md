## Context

Voir `proposal.md`. `RenderTargetPool.TrimFree` existe déjà mais n'est pas utilisé pendant la session. Une texture libérée alors qu'un dessin l'utilise encore provoque une erreur : la libération attend donc la fin de l'image.

## Goals / Non-Goals

**Goals:** la mémoire graphique cesse de grossir après un redimensionnement ou un changement de ciel ; plus d'allocation dans les trois chemins cités.

**Non-Goals:** réduire la mémoire d'une scène fixe ; revoir la gestion des assets.

## Decisions

- **D1. Mesure d'abord.** La tâche 1.1 compte les surfaces et les ciels vivants, et leur taille calculée, avant et après chaque correction. Les limites de D2 et D3 viennent de cette mesure.
- **D2. Surfaces (ADR, numéro à attribuer).** Une surface libre qui n'a pas servi depuis un court délai est libérée, en temps écoulé et non en nombre d'images. Une surface demandée à chaque image n'est jamais libérée. Écarté : libérer aussitôt, ce qui recréerait les surfaces temporaires à chaque image.
- **D3. Ciels (même ADR).** Seuls les derniers ciels créés sont gardés, avec une petite limite fixe. Un ciel encore affiché n'est jamais libéré, même au-delà de la limite. Les cubes des panoramas du projet ne comptent pas (auteur, après relecture, 2027-01-01). Dépend de Q1.
- **D4. Audio.** La place est rendue quelle que soit l'erreur ; l'erreur garde son chemin actuel.
- **D5. Allocations.** Le texte est calculé quand le matériau change. Les gardes d'état deviennent des valeurs sans allocation, et l'état est toujours restauré, même après une erreur.
- **D6. Modèles.** Réponse à Q2 (auteur, 2027-01-01) : les tampons sont libérés à la collecte (ADR-0637). Texte d'origine : si la mesure montre que la mémoire redescend seule en moins d'une minute, le point est retiré. Sinon, la tâche passe en ⚠️ avec la mesure : libérer un tampon partagé demande de savoir qui s'en sert.

## Risks / Trade-offs

- [Libérer une surface encore utilisée] → seules les surfaces rendues au stock sont visées ; test graphique avec dix redimensionnements et un dessin après chacun.
- [Un cycle jour et nuit recrée ses ciels à chaque tour] → la création a déjà lieu aujourd'hui au premier tour ; la mesure dit si son coût se voit.
