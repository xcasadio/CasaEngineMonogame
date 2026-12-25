# Design

## Context

Les constats ont été lus à `5ad7c518a`.

- `AnimatedSpriteComponent.DrawComposedAnimation` (`AnimatedSpriteComponent.cs:519`) place chaque partie avec `Position.X`, `Position.Y`, l'échelle et un Z commun. Une partie à coins passe par `DrawCornerQuad`, donc `SpriteRendererComponent.DrawPsxQuad`, qui ne prend que des coins 2D.
- Les surcharges de `SpriteRendererComponent.DrawSprite` avec transformation du monde (`SpriteRendererComponent.cs:1490`) ne prennent ni retournement ni rotation de partie.
- Sans clé de tri, le rendu trie par le Z de la matrice de chaque entrée, puis par `DrawOrder`, puis par ordre d'envoi (`SpriteRendererComponent.cs:803`).
- Le rendu des sprites élimine les faces vues de dos (`SpriteRendererComponent.cs:372`).
- `World.CurrentRenderFrame` donne la vue, la projection et la position de la caméra pendant le dessin.
- L'axe vertical du monde vient de la règle d'espace physique, sinon c'est +Y (`CutsceneActionCoroutineFactory.cs:2271`, ADR-0303).

## Goals / Non-Goals

**Goals:**

- Un réglage simple, le même pour les deux composants.
- Aucun changement de rendu pour les projets existants.
- Aucune allocation pendant le dessin.

**Non-Goals:**

- Remplacer le tri 2D existant.
- Trier parfaitement des sprites transparents qui se croisent.

## Decisions

### 1. Un seul réglage, quatre modes

Une énumération publique `SpriteOrientationMode`, partagée par les deux composants. `Planar` garde le chemin de dessin actuel du sprite animé, intact. Le défaut est `World` pour les deux composants (décision de l'auteur du 2026-12-25, ADR-0484).

Alternatives écartées :

- un composant « billboard » séparé qui tourne l'entité : il modifierait la pose du jeu, et ne marcherait qu'avec une seule caméra ;
- un booléen : il ne couvre pas le mode debout.

Règle moderne : c'est le réglage de Godot (`billboard` désactivé, activé, axe Y).

### 2. Le calcul se fait au dessin, par vue

Une fonction pure et partagée reçoit la position et l'échelle du composant, la vue et l'axe vertical, et rend la matrice du plan. Les deux composants l'appellent dans `Draw`, avec `World.CurrentRenderFrame`.

- `FaceCamera` : axes droite et haut de la vue, comme les particules.
- `FaceCameraUpright` : haut = axe vertical du monde ; normale = direction inverse du regard, projetée à l'horizontale. Si cette projection est nulle, on projette le haut de la caméra. Le sens dépend du côté : opposé au haut de l'écran vu d'en haut, dans son sens vu d'en bas. C'est la limite d'une caméra qui bascule vers la verticale, donc sans saut.

La direction du regard est utilisée, pas la position de la caméra : le sprite reste parallèle à l'écran (question 1).

La règle de l'axe vertical est aujourd'hui dans une classe des cinématiques. Elle est déplacée dans un endroit commun, sans changer son résultat.

### 3. Les parties passent par une matrice complète

Le rendu reçoit des surcharges ajoutées, pas de surcharge modifiée :

- un sprite avec matrice, retournement, clé de tri ou Z de tri explicite, et ordre de dessin ;
- un quadrilatère à quatre coins 3D, avec les mêmes informations de tri.

Pour chaque partie, la matrice est : rotation et position de la partie, puis échelle, puis plan du sprite.

Précisions trouvées en lisant le code (2026-12-23) :

- Le dessin actuel tourne l'image autour de son centre, pas de son origine. Les nouvelles surcharges reçoivent donc la position et la rotation de la partie, et appliquent la même règle, pour qu'une partie garde la même place dans les quatre modes.
- Le shader de `DrawPsxQuad` suppose une projection orthographique : il lit le nombre de pixels par unité dans la projection. Avec une caméra perspective, il lirait de mauvais texels. Le quadrilatère 3D passe donc par le shader normal des sprites. Il est dessiné des deux côtés, car des coins en miroir inversent le sens de la face.

### 4. Tri et profondeur des parties

Dans un plan tourné, chaque partie a son propre Z : le tri actuel mélangerait les parties. Toutes les parties d'un sprite partagent donc le Z du composant comme valeur de tri ; `DrawOrder` et l'ordre d'envoi décident ensuite.

Le tri ne suffit pas. Deux parties dans le même plan ont presque la même profondeur, et l'arrondi peut les faire scintiller. Chaque partie est donc avancée d'un très petit pas vers le devant du sprite, selon son rang. Ce pas suit la distance à la caméra, pour rester utile de près comme de loin. Sa valeur est fixée par un test sur la carte graphique (tâche 2.2), pas choisie ici.

Réalisation (2026-12-23, `SpriteDepthStep`) :

- La partie avance le long des lignes de vue, par une réduction centrée sur la caméra. Son image à l'écran ne bouge donc pas du tout ; seule sa profondeur change. En orthographique, c'est une translation vers la caméra.
- Le pas est le plus grand de deux valeurs : 16 pas d'un tampon de profondeur 24 bits à la distance du sprite, calculés d'après la projection, et 2^-20 de la plus grande coordonnée du monde.
- La distance utilisée est celle de l'origine du sprite à la caméra, au moins égale au plan proche. Elle n'est pas mesurée selon l'axe de vue : un panneau posé à côté de la caméra peut avoir son origine dans le plan de la caméra, et le pas devenait alors infini (trouvé par la relecture indépendante, 2026-12-23).
- Limites : avec un plan proche très petit, le pas atteint plusieurs unités pour un sprite lointain (2,4 par partie à 500 unités, plan proche à 0,1). Un sprite en mode `World` très long, dont l'origine est tout près de la caméra, a un pas trop court pour son extrémité lointaine.
- Un premier essai sur carte graphique a montré un défaut loin de l'origine du monde : l'arrondi du produit `World × ViewProj`, fait dans le shader, dépassait le pas. Les parties et les quadrilatères 3D sont donc donnés au shader dans l'espace de la vue (`InViewSpace`). Les autres entrées gardent leur chemin.
- Les coins d'une partie à coins suivent la convention de données de l'ADR-0068 : la fenêtre d'un axe en miroir est nommée un texel plus tôt. Le décalage de texture vaut donc 1 sur un axe en miroir et 0 sinon (`SpriteOrientation.ComputeCornerTexelOffset`).
- En mode `World`, une face vue de dos n'est pas dessinée. Le renderer dessine un quadrilatère des deux côtés, donc le composant ne l'envoie pas dans ce cas.
- Dans les deux modes face à la caméra, aucune face n'est éliminée. Une caméra très plongeante voit de dos un sprite debout placé en bas de l'image : il disparaîtrait sinon (trouvé par le test des limites, tâche 2.4).

Avec un `DepthSortable2DComponent`, la clé de tri existante est gardée : `BuildComposedAnimationBaseSortKey` et `BuildPartSortKey` ne changent pas.

### 5. Limites indépendantes de la caméra

Les limites servent à décider si une entité est visible, avant de connaître la vue. Dans les modes face à la caméra, elles sont une boîte autour d'une sphère centrée sur le composant ; son rayon va jusqu'au coin le plus éloigné. Un peu trop grandes, jamais trop petites.

### 6. La pose du jeu ne change pas

L'orientation affichée n'est écrite nulle part. Collisions, attaches et scripts gardent la pose de l'entité. Un enfant d'un sprite face à la caméra ne tourne donc pas avec lui.

En mode face à la caméra, l'orientation du composant est ignorée. L'action `RotateSprite`, prévue par `add-sprite-scale-rotation-tween`, n'y aura pas d'effet visible. La documentation le dira.

### 7. Format et éditeur

Clé `orientation_mode`, écrite par `EditorEntityJsonSerializer` seulement si elle diffère de la valeur par défaut. L'inspecteur gère déjà les énumérations (`CasaEngine.Editor/Runtime/EditorPropertyRules.cs:48`) ; la tâche 3.1 le confirme pour ces composants.

### 8. ADR

Un ADR, numéro libre au moment de l'écriture, statut `Proposed`, pour les décisions 1, 2, 4 et 6. Il complète l'ADR-0151 sans le remplacer.

## Risks / Trade-offs

- **Scintillement entre parties** → pas de profondeur mesuré par un test à plusieurs distances.
- **Sprites transparents mal triés sous une caméra tournée** → limite déjà connue des sprites orientés ; elle reste documentée.
- **Régression du rendu 2D** → le mode `Planar` garde son code ; les tests existants doivent passer sans modification. Depuis le 2026-12-25, ce mode se demande : les fichiers et le code du dépôt qui en dépendaient le nomment.
- **Le mode debout paraît aplati vu de haut** → effet normal ; la documentation conseille `FaceCamera` pour ce cas.

## Migration Plan

Aucune migration. Les fichiers existants se chargent et se réécrivent à l'identique.

## Open Questions

Voir « Questions pour l'auteur » dans `proposal.md`.
