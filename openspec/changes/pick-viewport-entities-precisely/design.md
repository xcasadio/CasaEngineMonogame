# Design

Voir `proposal.md` pour les décisions de l'auteur et les faits.

## Goals / Non-Goals

**Goals :** ce que l'on voit sous le pointeur est ce que l'on choisit ; tout ce qui se choisissait par un repère se choisit encore ; un seul calcul de la liste des objets sous le pointeur pour le clic, Ctrl, Alt et la répétition.

**Non-Goals :** précision au pixel ; dessiner des identifiants (option F de l'audit, écartée).

## Decisions

### D1. Ce qui est testé (ADR-0592)

`ViewportEntityPicker` parcourt les entités et leurs enfants, avec la règle des entités cachées ; une entité désactivée et ce qui est sous elle sont écartés, icônes comprises (S3, décision de l'auteur). Pour chacune, il garde la distance la plus proche parmi ses composants, et rend la liste triée du plus proche au plus loin. À distance égale, l'ordre du rendu décide (relecture S1) : un sprite avant ce qui n'en est pas un, puis la clé de tri 2D, le translucide sur l'opaque, le plus grand `DrawOrder`, et enfin le dernier du monde d'abord (approximation : le rendu tient l'ordre d'envoi de son index spatial). Un sprite est testé sur son plan, sans épaisseur ; un sprite animé, dans le plan XY où le rendu le dessine. La règle de tri est celle du rendu, partagée (`SpriteDrawSort.Compare`). Les sprites translucides devant le premier objet opaque, qui n'écrivent pas la profondeur, se rangent entre eux dans cet ordre quelle que soit leur distance (vérification N1).

| Composant | Testé | Forme ou boîte |
|---|---|---|
| Modèle statique et ses parties | Triangles au repos, côté dessiné seulement | **Forme** |
| Maillage animé | Boîtes des os, dans la pose du moment | **Boîtes** qui suivent la pose |
| Sprite, sprite animé | Rectangle sur son plan ; un sprite tourné vers la caméra, sur le plan qui lui fait face (le dépôt de material, sans caméra, garde le cube) | **Rectangle**, coins transparents compris |
| Carte de tuiles | Boîte de la carte entière | **Boîte**, cases vides comprises |
| Particules, vidéo, traînée, rayon | Boîte de monde | **Boîte** |
| Entité qui ne dessine rien : lumière, caméra, volume, corps physique, son, spline, départ de joueur, entité vide, asset absent | Boîte de chacun de ses composants de scène | **Boîte** de repère |

- **Une boîte de repère ne compte que si l'entité ne dessine rien.** Sinon la boîte d'une racine simple, qui entoure ses maillages, remettrait le défaut. Une lumière posée sous un maillage se choisit donc par son icône, ou par le maillage.
- « Dessine » se décide sur le contenu : un modèle, un maillage animé ou un sprite sans asset ne dessine rien et garde son repère. `EditorDrawnBounds` reçoit cette question ; elle connaît déjà la plupart des cas (`HasNothingToDraw`), pas un modèle ni un maillage animé sans asset.
- **Une boîte qui contient l'origine du rayon est ignorée.** Un volume se choisit donc de dehors, ou par la hiérarchie. Une pièce en triangles reste touchée à son mur, derrière ses meubles.
- Le clic choisit toujours la racine de l'entité touchée.

*Limites écrites dans les guides* : les coins vides d'un sprite, surtout tourné, et d'une carte, comme les pixels transparents d'un modèle (feuillage), prennent le clic ; une carte placée devant d'autres objets les cache. Recliquer passe derrière.

### D2. Qui prend le clic

L'ordre reste : poignée du gizmo, poignée de composant, puis la liste. Les icônes touchées sont en tête de cette liste, la plus proche d'abord, puis les entités ; une entité n'y est qu'une fois.

### D3. Ce que fait chaque clic

| Clic | Effet |
|---|---|
| Simple | Le premier de la liste remplace la sélection ; liste vide : la sélection se vide |
| Simple, répété au même endroit | Le suivant de la liste (D4) |
| Ctrl, ou Maj en 3D | **Inchangé, sur décision de l'auteur** : ajoute le premier objet pas encore choisi. Sur un objet choisi, ajoute donc celui de derrière ; ne retire jamais. Une icône touchée prend le clic, même déjà choisie, comme aujourd'hui |
| Alt, vues 2D | Retire le premier objet **choisi** de la liste, icône comprise ; rien de choisi dessous : aucun effet |
| Ctrl et Alt, vues 2D | Alt l'emporte |

*Refusé par l'auteur le 2026-12-31* : Ctrl+clic qui retire un objet choisi, comme Stride. L'ADR-0592 l'inscrit, pour que le sujet ne revienne pas comme un défaut.

### D4. « Recliquer au même endroit »

`ViewportClickCycle`, sans objet graphique, garde le point du premier clic de la série, la caméra de ce clic et l'objet donné.

**Le clic passe derrière si tout est vrai :**

- c'est un clic simple, à moins du seuil de glisser (préférence, 4 pixels) **du premier clic de la série**, donc sans dérive ;
- la vue et la projection n'ont pas changé ;
- l'objet donné par le clic précédent est encore le seul choisi, et il est encore dans la liste.

La liste est recalculée à chaque clic. Le suivant de l'objet est choisi ; après le dernier, retour au premier. Avec un seul objet dessous, la sélection ne bouge pas, et un sous-composant tenu le reste.

**La série repart du plus proche** après un clic ailleurs, un mouvement de caméra, un clic avec Ctrl, Maj ou Alt, un déplacement au gizmo, Échap, un choix dans la hiérarchie, une suppression ou un autre monde. Aucun délai : deux clics lents et deux clics rapides font la même chose.

| Cohabitation | Règle |
|---|---|
| Double-clic | Le viewport n'en a pas : deux clics rapides sont deux clics, le second passe derrière. Celui de la hiérarchie ne change pas |
| Glisser du gizmo | Une poignée sous le pointeur prend l'appui, donc pas de passage derrière (Q1). Un geste, même annulé, termine la série |
| Glisser de la caméra en 3D | Au-delà du seuil ce n'est pas un clic ; la caméra bougée termine la série |
| Vues 2D | Le choix se fait à l'appui : appuyer sur un objet déjà choisi, hors d'une poignée, passe derrière |

### D5. Où vit le code

Le choix est dans `CasaEngine.Editor/Runtime`, qui connaît le monde. `Gizmo` garde la sélection et la modifie sur demande (`Clear`, `AddToSelection`, `RemoveFromSelection`) ; `SelectEntities` et `PickObject` sont supprimés. Le rayon vient de `GizmoRay`, celui des poignées. Une seule annonce de sélection par clic, comme aujourd'hui.

## Risks / Trade-offs

- **Un objet cliquable qui ne l'est plus** : le plus grand risque. Un test par sorte de composant de scène, trouvée par réflexion : une entité qui n'a que lui doit être choisie par un clic en son centre. Un composant ajouté plus tard sans règle fait échouer ce test.
- **Un modèle à une seule face vu de dos** n'est plus choisi, comme il n'est pas dessiné.
- **Temps d'un clic** : boîtes d'abord, triangles ensuite. Limite : 16 ms à 10 000 entités, et sur le plus gros modèle du dépôt, en Debug ; au-delà, la tâche passe en ⚠️. La mesure est faite à la main.
- **Le dépôt de material** partage `EditorDrawnBounds` et `StaticModelPartPicker` : ses réponses ne changent pas, ses tests restent verts.

## Ordre avec les autres chantiers

Dernier des trois, après l'archive de `remove-viewport-selection-pool`. Aucun fichier de code commun avec `fix/protect-editor-documents`, `fix/repair-editor-script-builds` ni `repair-world-and-entity-state` ; seulement l'index des ADR et la table de couverture.
