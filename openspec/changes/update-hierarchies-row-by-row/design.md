# Design

Voir `proposal.md` pour les faits et les mesures.

## Goals / Non-Goals

**Goals :** le travail d'un événement dépend du nombre de lignes changées, pas de la taille du monde ; rien de visible ne change ; le même code sert les deux hiérarchies là où il est identique.

**Non-Goals :** virtualiser l'arbre ; changer l'ordre des entités ; un modèle d'arbre générique pour tous les panneaux.

## Cible et preuve

À 1 000 entités, Debug, panneau affiché, coût ajouté à une image sans changement :

| Geste | Travail du panneau | Avec la mise en page | Mesuré avant le travail |
|---|---:|---:|---:|
| Une entité ajoutée | < 0,5 ms | **environ 1,1 ms** (ajustée, voir ci-dessous) | 0,8 ms en maquette, sans les icônes |
| Une entité retirée, n'importe où | < 0,5 ms | 11 à 14 ms pour la première (ajustée, voir ci-dessous) ; < 10 ms ailleurs | 59 à 64 ms |
| Un nom changé | < 0,1 ms | < 1 ms | 0,2 à 0,5 ms |
| 160 retirées et 160 ajoutées, même frame | < 60 ms | < 80 ms | 340 ms et plus |

- **Cibles ajustées (auteur, 2026-12-31, réponse à Q2)** : à 1 000 entités, le retrait de la première ligne (11 à 14 ms, au lieu de < 10) et l'ajout d'une ligne (environ 1,1 ms, au lieu de < 1) sont acceptés.
- **Mesure** : le banc hors dépôt de l'audit, étendu, deux passages à la main, écrits dans la tâche 4.1. La maquette n'a pas d'icônes de ligne ; la mesure finale les ajoute. Cible manquée : la tâche passe en ⚠️ avec les chiffres.
- **Preuve dans les tests : des comptes, jamais du temps.** À 1 000 entités, un ajout construit une ligne et n'en reconstruit aucune autre ; un retrait n'en construit aucune ; les autres lignes sont les mêmes objets. Dans MGUI, le retrait de la première ligne ne recalcule aucune des suivantes.

## Decisions

### D1. Comparer l'état, pas rejouer les événements (ADR-0590)

Un événement note l'entité ; `Update` traite les notes une fois, dans cet ordre :

1. **retraits** : la ligne de chaque entité sortie part, avec ses descendantes ;
2. **ajouts**, dans l'ordre des entrées : une ligne par entité encore dans le monde. Une entité sortie puis rentrée dans la même frame perd sa ligne et en reçoit une à la fin, comme dans le monde ;
3. **noms et visibilité** : seul le texte ou l'opacité change.

Une entité entrée et sortie dans la même frame, comme un élément d'effet visuel, ne crée aucune ligne. Le monde lève un événement par membre d'un groupe, parent d'abord (`World.NotifyEntityAddedRecursive`) : une ligne est créée par entité, et une ligne déjà là n'est pas refaite.

*Écarté* : appliquer chaque événement tout de suite. 160 entités donneraient 160 mises à jour du résumé et de la sélection, et un effet bref créerait des lignes pour rien.

### D2. Ce qui reste comme avant

- **Ordre** : celui du monde et de `Entity.Children`. Sans filtre, une entrée est toujours à la fin. Avec un filtre, la ligne est insérée après la dernière ligne sœur qui la précède dans le monde.
- **Sélection** : la ligne choisie n'est touchée que si son entité part ou si la sélection change. Une sélection demandée pendant que des notes attendent est appliquée après elles, comme aujourd'hui. Une entité sans ligne vide la sélection de l'arbre ; elle ne le reconstruit plus.
- **Nœuds ouverts** : gardés par la ligne, et par identifiant pour une entité qui revient.
- **Filtre** : une entité qui entre, sort ou change de nom fait relire sa branche seulement : elle, ses parents, ses enfants. Un parent apparaît ou disparaît avec son dernier enfant trouvé.
- **Défilement** : la position en pixels reste. L'arbre ne défile vers la sélection que lorsqu'elle change. Une ligne retirée au-dessus de la vue fait donc monter les suivantes, comme aujourd'hui.
- **Nom grisé** : aujourd'hui toute reconstruction relit la visibilité. Le traitement des notes relit donc l'opacité de toutes les lignes, un test par ligne, sans allocation. Une visibilité changée par le code du jeu se voit, comme aujourd'hui, au prochain changement de l'arbre.
- **Résumé** : le nombre vient de l'ensemble des entités suivies, pas d'un nouveau parcours.

### D3. La hiérarchie d'un asset agit tout de suite

Elle n'a pas d'appel par frame et un geste y touche peu d'entités. Chaque événement change donc sa ligne aussitôt. `SetEditorPanel` avec le même document et la même racine ne refait que la sélection ; une racine rechargée reconstruit.

*Écarté* : un seul code pour les deux panneaux. Ils n'ont pas les mêmes lignes, ni filtre, ni monde. Seuls les pas communs qui sortent identiques des deux tâches seront partagés.

### D4. MGUI : insérer, et décaler au lieu de recalculer (ADR dans MGUI)

- `InsertItem(int index, MGTreeViewItem item)` sur l'arbre et sur la ligne ; `AddItem` devient l'insertion à la fin. La liste des lignes visibles est marquée périmée et refaite à la lecture : elle est juste après un retrait, et 160 ajouts ne la refont qu'une fois.
- `MGStackPanel` : un enfant dont la mise en page est valide et dont la place garde la même taille est **décalé**, lui et son contenu, par `OnWindowMoved`, le chemin du déplacement de fenêtre, que `MGGrid` et `MGContextMenu` complètent déjà. Dans tous les autres cas, et dès qu'une transition de mise en page est en usage sur le bureau (ADR-0011 de MGUI), le calcul complet reste.
- `OnLayoutUpdated` n'est pas levé par un décalage, comme pour une fenêtre déplacée ; `OnLayoutBoundsChanged` l'est.

*Écarté* : changer le seul arbre. Il est fait de `MGStackPanel` ; un second calcul de place dans l'arbre ferait doublon.

## Risks / Trade-offs

- **Le décalage touche tous les écrans.** Test par comparaison : le même arbre, décalé puis recalculé de zéro, a les mêmes rectangles pour chaque élément, avec chaque sorte d'élément qui complète `OnWindowMoved`. Suite MGUI et tests d'écran du moteur avant l'essai.
- **Abonnés de `OnLayoutUpdated`** (12 lignes trouvées, essais et exemples compris) : la tâche 1.2 les relit un par un ; celui qui dépend de la position écoute `OnLayoutBoundsChanged` ou garde le calcul complet.
- **Une ligne oubliée** : après une suite tirée au hasard d'ajouts, retraits, renommages, changements de parent et filtres, un test compare l'arbre à celui d'une reconstruction complète.
- **Retour arrière** : le bouton Refresh reconstruit toujours tout.

## Ordre avec les autres chantiers

| Chantier | Fichiers communs | Ordre |
|---|---|---|
| `fix/protect-editor-documents` (en cours) | `GameEditor.cs`, `docs/decisions/README.md`, `docs/documentation-coverage.md` | **Le fusionner d'abord** : il change beaucoup `GameEditor.cs`, ce plan une ligne |
| `fix/repair-editor-script-builds` (en cours) | `docs/decisions/README.md` | Libre |
| `repair-world-and-entity-state` (à venir) | `docs/editor/world-and-entities-editor.md`, table de couverture, index des ADR. Pas de code commun : sa case « Enabled » est dans `EntityDetailsPanel.cs` | En parallèle possible ; le second relit les documents |
| `remove-viewport-selection-pool`, `pick-viewport-entities-precisely` | La même ligne de `GameEditor.cs` avec le premier, `world-editing.md` | Après celui-ci |

Aucun des deux chantiers en cours ne change la référence de MGUI (vérifié le 2026-12-31).
