# Design

## Context

Motivation : voir `proposal.md`, « Why ». Décisions déjà prises par l'auteur (2027-01-01) : trajet dessiné dans l'aperçu de la cutscene ; `FollowPath` amélioré, pas de nouvelle action ; champs facultatifs, non écrits à leur valeur par défaut ; format en version 2 ; points en coordonnées du monde ; étapes 4 et 5 dans des changements séparés.

Contraintes relues dans le code au commit `bd1227060` :

- **L'aperçu rejoue à chaque modification.** `CutsceneAssetInspectorPanel.RaiseDocumentChanged` appelle `RestartPreviewAfterChange`. En pause, c'est un `SeekPreview` vers la même heure. `CutscenePreviewSession.Launch` recharge alors le monde et joue une **copie** de l'asset. Les entités de l'aperçu changent donc d'identité à chaque modification.
- **Tout changement d'historique du document passe par là** : `OnHistoryChanged` appelle `RaiseDocumentChanged`. Une commande exécutée donne un rejeu.
- **Deux repères.** `FollowPath` écrit `Position` en coordonnées du monde. `AnimateTransform` ajoute un décalage à la **position locale de départ**, lue au début de l'action, dans les axes de l'entité ou du parent (`CutsceneTransformAnimation.Write`).
- **Poignées.** `ViewportHandleRules.AreHandlesAvailable` les refuse dès que la vue montre un autre monde que celui édité. `IViewportHandleTarget.Component`, `ViewportHandleSelection` et `EditorHandleOverlayCollector` les rattachent à un `EntityComponent`.
- **Bord droit.** Il écrit `seconds` et refuse de passer sous le dernier point (`CutsceneActionDuration.GetResizeRefusal`). La barre d'`AnimateTransform` n'a pas de bord actif : sa durée est l'heure de sa dernière clé.
- **`EffectTrack` est partagé** avec les `.vfx` : même lecture (`VisualEffectAssetJsonSerializer.LoadTrack`), même écriture, mêmes lignes d'Inspector (`EffectTrackRows`). `EffectTrackInterpolations.TryParse` parcourt toutes les valeurs de l'énumération : une valeur ajoutée serait acceptée partout sans autre changement.
- **L'échelle compte sur des courbes sans dépassement** : `CutsceneTransformAnimation.TryCreate` ne vérifie que les clés, parce que « every curve stays between the values of its two keys ».
- **Le Catmull-Rom des splines est uniforme** (`Vector3.CatmullRom`, bits garantis par ADR-0404) : avec des points inégalement espacés il dépasse et peut former une boucle.
- **Contrôleur de personnage** : `FollowPathDrive` le suspend, appelle `Teleport`, puis réécrit la position entière. La hauteur vient du chemin seul.

## Goals / Non-Goals

**Goals:**

- Ce que l'aperçu dessine et ce que le jeu joue viennent du même calcul.
- Un geste à la souris ne touche au document qu'au relâchement.
- Un fichier sans les nouveaux champs garde son mouvement au bit près et son contenu à l'octet près.

**Non-Goals:**

- Généraliser les poignées à toutes les vues d'aperçu.
- Changer le calcul des splines, ou relier `FollowPath` à un asset `.spline`.
- Redessiner la timeline générique.

## Decisions

### D1. Une commande pour les points, par remplacement complet

`FollowPathEditing` (services d'édition) calcule une nouvelle liste ; `SetFollowPathPointsCommand` garde l'ancienne et la nouvelle, avec `seconds`. C'est le modèle de `EffectTrackEditing` et `SetCutsceneActionTracksCommand`. `FollowPathPoint` est modifiable : la commande garde des copies.

Règles communes à l'Inspector, à la timeline et à l'aperçu : heures strictement croissantes et positives, au moins un point, `seconds` remonté à l'heure du dernier point s'il devient trop court. Une valeur tapée hors ordre est refusée ; un glissement est borné entre ses voisines, à 1/60 s au moins.

Alternative écartée : une commande par champ. Il en faudrait cinq, et un déplacement qui change aussi `seconds` donnerait deux entrées.

### D2. État de départ d'un `FollowPath`

`CutsceneActionCatalog` crée deux points : 0 s à l'origine et 1 s un mètre plus loin sur l'axe X, seul axe horizontal des vues 2D et 3D à la fois. L'entité n'est pas connue à ce moment, donc sa place non plus. Une commande « Start at the entity » décale tout le chemin, avec la pose mesurée par D5.

Alternative écartée : placer les points en silence quand l'entité est choisie. Un changement caché, dur à annuler et faux si l'entité est remplacée plus tard.

### D3. Lignes de clés de la timeline

- `CutsceneTimelineProjection` produit, pour le premier tour seulement, la liste des clés : action, sorte (`points`, `position`, `rotation`, `scale`), index, heure.
- `CutsceneTimelinePanel` ajoute une ligne par entité et par sorte, sous la ligne de l'entité. Un bouton « Keys » de la barre les masque ; il est actif au départ et son état dure le temps de la session.
- Les lignes ne dépendent pas de la sélection : la hauteur de la timeline ne saute pas quand on clique.
- L'identité d'une clé vient de l'action, de la sorte et de l'index, pour survivre à une reconstruction.
- La clé choisie est un état du document (`CutsceneAssetInspectorPanel`), lu par l'Inspector, la timeline et l'aperçu.
- Le bord droit ne change pas de sens. Son message, qui renvoie au fichier, dit désormais de déplacer le dernier point.

Alternatives écartées : losanges sur la barre (illisibles à faible zoom, et en conflit avec le glissement de la barre) ; lignes de la seule action choisie (la hauteur change sous le pointeur).

### D4. Poignées sans composant

Une interface publique `IViewportHandleContent` reçoit tous les membres d'`IViewportHandleTarget` sauf `Component`. `IViewportHandleTarget` en hérite et garde `Component`. Les fournisseurs se recompilent sans changer leur source. `ViewportHandleEditSession`, la sélection et le dessin travaillent sur l'interface de base et reconnaissent une cible par référence.

L'aperçu d'une cutscene a son propre contrôleur de poignées et sa propre sélection, sans passer par `ViewportHandleSelection.Current`, qui appartient au World Viewport. `AreHandlesAvailable` reçoit un paramètre de plus : les poignées d'un aperçu ne sont permises que si la vue a déclaré sa propre source, et jamais par la caméra du monde. Les autres aperçus ne déclarent rien et ne changent pas.

Alternatives écartées : rendre `Component` nullable (chaque fournisseur existant recevrait un avertissement ou une erreur) ; donner la racine de l'entité de l'aperçu comme composant (elle meurt à chaque rejeu, et n'existe pas quand un rôle n'est pas lié) ; un second gizmo réservé aux cutscenes (deux systèmes à maintenir).

### D5. Brouillon pendant le geste, pose de départ mesurée

- **Brouillon.** La cible garde une copie des points. `MoveHandle` modifie cette copie et change `Version` : le trajet suit le pointeur, l'asset et l'aperçu ne bougent pas. À la validation, l'historique reçoit une entrée, et l'aperçu rejoue une fois. Après le rejeu, la cible relit le document ; la clé choisie, état du document, reste choisie.
- **Pose de départ.** `CutsceneDirector.ActionStarted` est émis **avant** l'exécution de l'action. `CutscenePreviewSession.OnActionStarted` peut donc lire, sans rien ajouter au runtime, la position du monde, la position locale, l'orientation locale et l'échelle de l'entité, et les ranger par action d'origine. Ces poses sont oubliées à chaque changement du document et remesurées par le rejeu.
- **Sans pose mesurée**, rien n'est dessiné pour `AnimateTransform`. Un bouton amène l'aperçu au début de l'action. Dessiner d'après la pose du monde au repos serait faux dès qu'une action précédente déplace l'entité.
- **Repère d'`AnimateTransform`.** Point du monde = transformation du parent appliquée à (départ local + décalage dans les axes choisis). Le geste applique l'inverse. Un parent qui bouge est pris à l'heure affichée. Une piste avec `scale_by`, `min` ou `max` n'est pas déplaçable : l'inverse n'existe pas toujours.

### D6. Ajouter au sol

Le clic reprend `EditorDropPlacement.InSpace`, `Standing` et `InPlane`, déjà utilisés pour poser un asset. L'entité est posée par le bas de sa boîte ; sans entité résolue, le point est celui de la surface. Hors de portée, rien n'est ajouté : contrairement à la pose d'un asset, un point placé en l'air serait une erreur difficile à voir. Le mode reste actif jusqu'à Échap ou au bouton.

« Add key at playhead » insère sur le trajet, à l'heure affichée. Pour `AnimateTransform`, `EffectTrackEditing.TryAddKeyAt` le fait déjà.

**Réglages inconnus d'un point (M-3, décision de l'auteur du 2027-01-01).** La protection de l'enregistrement vaut point par point : modifier ou supprimer un point lève la sienne, les autres restent. L'annulation la rétablit. Une liste qui ne correspond pas aux points un pour un reste protégée en bloc, levée par toute modification de la liste.

### D7. Forme `Smooth`

Calculée une fois au début de l'action dans un type public du runtime, `CutscenePath`, que l'éditeur utilise aussi pour dessiner.

- **Plan horizontal** : Catmull-Rom **centripète**, qui ne forme ni boucle ni pointe dans un segment. Converti en tangentes de Bézier et rangé dans un `Spline` en mode `Bezier` : sa table de distances et son évaluation sans allocation servent telles quelles.
- **Hauteur** (axe vertical du monde) : pentes bornées pour que la courbe reste monotone sur chaque segment. Un personnage ne passe pas sous deux points posés au sol.
- **Points confondus** : un seul point dans la courbe, et une attente entre leurs deux heures.

Le trajet horizontal peut encore s'écarter de la ligne droite entre deux points, donc frôler un mur. C'est ce qui le rend souple, et l'aperçu le montre.

Alternatives écartées : `SplineInterpolation.CatmullRom` (uniforme, boucles) ; courbe monotone sur les trois axes (virages aplatis et dépendants de l'orientation du monde).

### D8. Vitesse : l'heure des points fait foi

La distance parcourue est une courbe cubique monotone du temps qui passe par l'heure et la distance de chaque point. Elle ne recule pas et n'a pas de saut de vitesse. `ease` met à zéro la pente du départ, de l'arrivée, ou des deux ; sinon la pente d'un bout est celle de son segment. À l'heure exacte d'un point, la position du point est rendue telle quelle. Avec `Linear` et `None`, le calcul actuel est gardé sans changement.

La « vitesse régulière » est une **commande** qui récrit les heures intermédiaires selon les distances, pas un champ. Un champ contredirait les heures et les événements des points.

L'étape 4 pourra ajouter une pente facultative par point sans changer cette règle.

### D9. Courbe `smooth`, refusée dans les `.vfx`

`EffectTrack` calcule, par composante, une cubique monotone entre les clés. Un segment voisin d'une autre courbe ne compte pas : la pente au bord d'une suite de segments `smooth` est celle du segment du bord. La promesse « entre les deux clés » reste vraie, donc le contrôle de l'échelle aussi.

`VisualEffectAssetJsonSerializer.LoadTrack` reçoit les courbes permises : `.cutscene` accepte `smooth`, `.vfx` la refuse avec son message habituel. `EffectTrackRows` prend la même liste de son hôte, et le validateur des effets refuse une piste construite par code.

Raison : `.vfx` a son propre numéro de version, qui monte quand ses courbes changent (`UsesKeyCurves`, version 11). L'ouvrir demande une version et des essais d'effets qui n'aident aucun déplacement. Le calcul étant commun, ce sera une petite tâche plus tard.

### D10. Virage progressif sans mémoire

L'orientation à une heure est la moyenne de la direction du trajet sur la fenêtre `turn_seconds` centrée sur cette heure, angles déroulés par le plus court. Les sommes cumulées sont préparées au début de l'action. Un demi-tour exact tourne toujours du même côté. Pendant une attente, la direction gardée est celle d'avant.

Alternative écartée : un amortissement d'une mise à jour à l'autre. Le résultat dépendrait de la cadence, et aller à un instant ne redonnerait pas la même pose.

### D11. Chemins chauds

Toutes les tables sont faites au début de l'action. Les mises à jour ne font que des lectures et deux recherches par curseur. Dans l'éditeur, lignes et poignées sont refaites seulement quand `Version`, l'action choisie ou la pose de départ change, comme le fait déjà `EditorHandleOverlayCollector`. Les repères de temps sont tous les 0,1 s, au plus 200 par trajet : au-delà, l'intervalle double.

### D12. Base de code et ordre

- **Coder sur `main` après la fusion de `integration/day-lot-3`** (au moment du plan : `bf106b7fd`). Ce lot modifie `WorldViewportPanel.cs`, touché par la phase 2, et deux lignes de `CutsceneActionCoroutineFactory.cs`, touché par la phase 3.
- `fix/save-shortcut-in-text-field` (`7cfd8c6a4`) n'y est pas encore et modifie aussi `WorldViewportPanel.cs`, `EditorDropPlacement.cs` et `GameEditor.cs`. La phase 2 attend sa fusion.
- `GameEditor.cs` : aucune modification prévue. S'il en faut une, elle se limite à un branchement.
- Timeline 2D : `fix/timeline-direct-drag` (`f40a3f1f1`, déjà dans le lot 3) ne touche que `Animation2dAssetInspectorPanel.cs`, pas la timeline générique. Aucun conflit de fichier attendu.
- La phase 1 et le runtime de la phase 3 (3.1 à 3.4) peuvent commencer dès que le lot 3 est dans `main`.

```
1.1 ──┬─ 1.2 ─────────┐
      └─ 1.3 ─ 1.4 ───┴─ 1.5 ─┐
2.1 ──────────────────────────┴─ 2.2 ─ 2.3 ─ 2.4 ─ 2.5 ─ 2.6 ─┐
3.1 ─ 3.2 ─ 3.3 ──┐                                            │
3.4 ──────────────┴────────────────────────────────────────────┴─ 3.5 ─ 3.6 ─ 4.1
```

Trois voies peuvent avancer ensemble, chacune dans son worktree : l'éditeur (1.x), les poignées (2.1), le runtime (3.1 à 3.4). 1.2 et 1.4 touchent toutes deux `CutsceneAssetInspectorPanel.cs` pour la clé choisie : cet état est ajouté en 1.1, avant la séparation. Une seule voie lance des tests graphiques à la fois.

## Risks / Trade-offs

- [Le rejeu d'une longue cutscene après chaque geste peut durer] → un seul rejeu par geste ; trajet et poignées restent visibles pendant le rejeu, puisqu'ils viennent du document.
- [La pose de départ peut changer entre deux rejeux, avec une action aléatoire ou un `MoveTo` avant] → elle est remesurée à chaque rejeu, et l'aperçu garde sa graine aléatoire.
- [Une courbe dessinée qui diffère de celle jouée] → un seul calcul, `CutscenePath`, et un test qui compare les deux.
- [Un moteur plus ancien ignore `shape`, `ease` et `turn_seconds`] → écrit dans la documentation et l'ADR.
- [Recompilation des plugins qui fournissent des poignées] → signalée dans l'ADR et le rapport ; un test garde un fournisseur d'exemple inchangé (`RailHandleExample`).
- [Une marche souple sur un sol en pente : la hauteur ne suit pas le relief entre deux points] → limite documentée, comme pour un chemin droit ; ajouter un point.
- [Le clip de marche garde sa vitesse pendant une accélération, donc les pieds glissent] → limite documentée ; hors périmètre.

## Migration Plan

Rien à migrer. Chaque phase se fusionne seule. Retour arrière : les phases 1 et 2 ne laissent aucune trace dans les fichiers ; après la phase 3, un fichier qui utilise les nouveaux champs redevient un chemin droit dans un moteur antérieur.
