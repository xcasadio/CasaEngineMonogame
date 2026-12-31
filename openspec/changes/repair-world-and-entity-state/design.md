## Context

Voir `proposal.md`. Les numéros de ligne changeront avec `feat/visibility-index` : relire chaque point après la fusion. Une entité placée depuis un asset n'enregistre dans le monde que son nom et sa position ; tout autre changement est refusé avec un message.

## Goals / Non-Goals

**Goals:** enregistrer puis relire rend le même monde ; un changement fait en jeu est suivi par les corps et les politiques.

**Non-Goals:** enregistrer toutes les modifications d'une entité placée depuis un asset ; déplacer une carte de tuiles à chaque image à faible coût ; pousser les corps voisins comme un corps cinématique.

## Decisions

- **D1. Masse.** `AddStaticObject` passe une copie de la définition, de masse nulle. L'appelant garde la sienne. Le contournement de l'éditeur (`PhysicsComponentEditor`, masse 1 au retour en dynamique) ne sert plus que pour une masse nulle.
- **D2. État désactivé (ADR-0583).** Même règle que `is_visible` : écrit à `false` seulement. Pour une entité placée depuis un asset, l'état de l'instance va dans l'enveloppe de la référence, à côté du nom et de la position ; sans cela, l'enregistrement serait refusé. Le Play part de ce que le monde enregistrerait : une entité désactivée le reste en Play.
- **D3. Case « Enabled »** dans Entity Details, avec annulation (acceptée par l'auteur le 2026-12-31). Sans elle, seul du code peut désactiver une entité.
- **D4. Caméra.** La caméra garde la taille lue dans son fichier et c'est elle qui est enregistrée. Une caméra créée dans l'éditeur écrit la taille courante une fois, puis la garde. Les plans proche et lointain restent enregistrés comme aujourd'hui.
- **D5. Boucle (ADR-0584).** `LoopingOverride` vaut `null`, vrai ou faux. Clé nouvelle, comme `is_looped_override` des sprites : réutiliser `looping` ne permettrait pas de distinguer un vrai choisi d'un vrai écrit par défaut. L'inspecteur montre « From effect », « Loop », « Once ».
- **D6. Émetteur désactivé (ADR-0584).** Il garde sa place, pour que les numéros des sous-émetteurs ne bougent pas, mais n'émet rien, même appelé par un autre émetteur.
- **D7. Always Visible (ADR-0584 ; choix A du coordinateur, 2026-12-31).** L'entité reste dans l'index spatial, donc les requêtes la rendent toujours, et le monde la dessine aussi dans chaque vue, une seule fois. Le composant se signale au monde, à chaque mise à jour : le réglage changé en jeu est suivi, un effet porté par une entité enfant compte, et il n'y a pas de parcours ni d'allocation quand aucun effet n'est toujours visible. La liste de l'ADR-0573 n'est pas utilisée : elle sort l'entité de l'index.
- **D8. Monde relu.** Un mode de jeu ou un joueur de départ absent du fichier revient à sa valeur d'un monde neuf. `Clear` retire aussi les contrôleurs. Exception (choix B du coordinateur, 2026-12-31) : `character_motion_fixed_step` garde la règle de l'ADR-0268 (« un monde sans la clé garde la valeur posée par le code »). Conséquence assumée : un monde relu dans le même objet peut garder le pas du fichier précédent.
- **D9. Mode de jeu.** `GameplayObjective` reçoit une remise à zéro virtuelle. `ObjectiveGameplayMode` l'appelle au redémarrage, et retire ses abonnements à l'annulation comme à l'arrêt.
- **D10. Politiques.** Ajouter ou retirer un composant enfant, à toute profondeur, invalide le cache de l'entité, comme `Entity.AddComponent`.
- **D11. Physique cochée en jeu (ADR-0585).** Le changement de `SimulatePhysics` crée ou retire le corps, hors du pas de physique ; pendant un pas, il est appliqué à sa fin. Un corps créé reprend la vitesse demandée.
- **D12. Carte déplacée (ADR-0585).** Quand la position, la rotation ou l'échelle de la carte ou d'un parent change, les corps de tuiles sont replacés avant le pas de physique suivant, une fois par mise à jour. Ils restent statiques : un corps posé dessus n'est pas emporté. Un changement d'échelle refait les corps.
- **D13. Arrêt d'une coroutine (ADR-0586).** `finally` s'exécute pendant l'appel à l'arrêt. Une coroutine qui s'arrête elle-même le fait à son prochain retour au gestionnaire, dans la même mise à jour. Une erreur dans `finally` est journalisée et n'empêche pas les autres arrêts. L'emplacement n'est rendu qu'après le parcours en cours.
- **D14. Attentes réutilisées (acceptées par l'auteur le 2026-12-31).** Une fois finie, une `WaitForSeconds`, `WaitForSecondsRealtime` ou `WaitForFrames` reprend sa durée ou son compte ; abandonnée en route, elle garde ce qui restait. Partagée par deux coroutines au même moment, elle reste fausse : c'est écrit dans le guide. `WaitUntil` et `WaitWhile` n'ont pas d'état.

## Risks / Trade-offs

- [Une grande carte déplacée à chaque image coûte cher] → mesure sur une carte de mille corps dans la tâche, limite écrite dans le guide.
- [`finally` s'exécute plus tôt qu'avant] → un `finally` qui lit l'état du monde le lit à l'instant de l'arrêt ; écrit dans l'ADR.
- [La branche attendue tarde] → les tâches 1.1, 3.1, 3.2, 4.3 et 4.4 ne touchent pas ses fichiers et peuvent commencer avant.
