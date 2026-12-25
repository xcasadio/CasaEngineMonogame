# Design

## Décisions

1. **Attacher avant d'écrire, et seulement ce qui change.** `SetVisible` attache la visibilité de l'entité à l'horloge du directeur, puis écrit `IsVisible`. L'état d'avant est donc capturé, et le changement se dessine au pas, avec les poses, les teintes et les effets du même directeur. La transformation et les poses ne sont attachées que par les actions qui les changent : une entité que le jeu déplace à chaque image garde sa place dessinée. Un geste qui suit reprend la visibilité déjà attachée avec ses deux pas. Une fois le dernier pas atteint, si aucun autre ne vient, la visibilité logique est dessinée. Sans horloge, rien ne change. Une entité déjà sur une autre horloge la garde.
2. **Une source tient un masquage.** Comme une teinte : `Hide(group, clock)` rend une poignée, `Show(handle)` retire ce masquage et lui seul. Un groupe est caché tant qu'une source le cache. Rien n'est écrit sur les membres, donc rien n'est à restaurer.
3. **La règle de dessin.** Une entité est dessinée si elle est visible dans sa hiérarchie **et** si son groupe n'est pas caché. Un membre que le jeu cache reste caché quand le groupe revient, même s'il a été caché pendant le masquage. L'appartenance est lue au dessin : un membre arrivé pendant le masquage est caché.
4. **Les enfants suivent leur propre groupe.** Un parent caché par son groupe n'arrête pas le parcours : un enfant sorti du groupe par un marqueur vide reste dessiné. Une entité cachée par `IsVisible` cache toujours tout son sous-arbre.
5. **Ce qui est caché.** Tout ce que l'entité dessine, ses ombres et ses lumières, comme avec `IsVisible` (ADR-0256). La logique, l'animation, la physique et le son continuent. `OnVisibilityChanged` et `IsVisibleInHierarchy` ne changent pas.
6. **Un masquage par lecture et par groupe.** `visible: false` deux fois de suite ne compte qu'une fois ; `visible: true` retire le masquage de cette lecture. Il ne montre pas un groupe caché par une autre source.
7. **Fin de lecture.** La fin normale rend le groupe après le dessin du dernier pas ; un arrêt, un échec, un remplacement et `World.Clear` le rendent à l'image suivante. Le directeur n'a pas de saut dans le temps : passer une cutscene, c'est l'arrêter ou la remplacer.
8. **Une vue d'édition** qui dessine les entités cachées dessine aussi les groupes cachés.

## Écarté

- Écrire `IsVisible` sur chaque membre et le restaurer : un membre arrivé pendant le masquage serait oublié, et deux sources se rendraient mutuellement un état périmé.
- Une teinte de quantité nulle ou une opacité nulle : l'ombre et le coût du dessin resteraient.
- Laisser le groupe caché après la lecture, comme `SetVisible` sur une entité : un arrêt laisserait un monde sans décor. Le jeu qui le veut tient son propre masquage.

- Attacher toute la racine, comme un geste : une entité que le jeu déplace à 60 images par seconde se fige, prend un pas de retard, puis saute au détachement.

## Risques

- Pendant que la visibilité d'une entité est attachée, un changement de visibilité fait par le jeu attend le pas suivant, puis se dessine un pas plus tard, comme pour une entité visée par un geste : presque deux pas de retard au plus (67 à 117 ms mesurées à 15 pas par seconde). Ce retard cesse avec la lecture.
- Le clic, les icônes et la liste des entités de l'éditeur lisent `IsVisible` et ignorent un groupe caché. Une interface attachée au monde ne suit pas le groupe, comme elle ne suit pas `IsVisible`.
- Une lumière rangée sous le décor s'éteint avec lui. Un marqueur vide l'en sort.
