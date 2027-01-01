# Design

Voir `proposal.md` pour les faits, le tri « première version » ou « plus tard », et les questions. Les numéros G renvoient à [l'audit](../../../docs/audits/gizmo-audit.md).

## Goals / Non-Goals

**Goals :** un résultat qui ne dépend que de l'appui et du pointeur ; une seule description des poignées pour les dessiner et les attraper ; un calcul testé sans carte graphique ; aucun moment sans gizmo.

**Non-Goals :** une bibliothèque réutilisable hors de l'éditeur ; une interface ou un service ; les fonctions marquées « plus tard ».

## Decisions

### D1. Quatre pièces dans `CasaEngine.Editor/Runtime/TransformGizmo/` (ADR-0598)

| Fichier | Rôle | Carte graphique |
|---|---|---|
| `GizmoGesture.cs` (et `GizmoTranslation`, `GizmoRotation`, `GizmoScaling`, `GizmoSnap`) | Poses de départ, rayon d'appui, rayon courant → nouvelles poses | Non |
| `GizmoLayout.cs` | Place des poignées en pixels ; poignée sous le pointeur | Non |
| `GizmoReadout.cs` | Texte et repères du geste en cours, place du texte | Non |
| `GizmoRenderer.cs`, `SelectionBracketRenderer.cs` | Dessin | Oui |
| `TransformGizmo.cs` | Mode, espace, pivot, accrochage, objets tenus, survol, geste en cours : **un seul endroit** | Non |

- Le contrôleur garde l'historique, les poignées de composant et le choix des objets. Il appelle `TransformGizmo` et n'a plus de copie du mode ni de l'espace.
- Les objets sont des `ITransformableObject`. L'interface jumelle et l'adaptateur disparaissent.
- Le gizmo reçoit les objets choisis. Il ne choisit rien.
- Espace de noms : `CasaEngine.Editor.Runtime.TransformGizmos`.

*Écarté* : garder `GizmoTool` et le corriger, ou le déplacer d'abord (options A et B de l'audit).

### D2. Tout part de l'appui (ADR-0596)

`GizmoGesture` garde à l'appui : les poses, le pivot, les axes, la caméra et le rayon. À chaque image, il recalcule les poses depuis cet état. Pas de temps, pas de somme. Changer d'espace, de pivot ou d'accrochage pendant un geste vaut pour le suivant ; les touches de mode sont ignorées (G10).

**Précision (Maj).** Appuyer ou relâcher Maj pendant un geste pose un nouveau point de départ, pour le pointeur et pour la valeur appliquée, accrochage compris : sans saut. La suite avance dix fois moins vite, et les pas se comptent depuis cette valeur. C'est le seul état ajouté.

**Déplacer.** `GizmoDragPlane` sert tel quel, limites de 10, 20 et 5 degrés comprises (ADR-0433). La poignée centrale utilise le plan perpendiculaire au regard, passant par le gizmo.

**Tourner.**

| Anneau vu | Calcul |
|---|---|
| À 20 degrés ou plus de sa tranche | Angle du pointeur autour du centre, sur le plan de l'anneau |
| Plus près de la tranche | Distance du pointeur le long de l'anneau à l'écran, divisée par son rayon |

- Le choix se fait à l'appui et tient jusqu'au relâchement. L'objet suit donc la main, vue de devant ou de derrière.
- Plusieurs tours comptent : on suit le plus court écart avec l'angle précédent. *Limite* : un saut de plus d'un demi-tour en une image est lu dans l'autre sens.
- À moins de 10 pixels du centre, l'angle ne change pas : il y serait instable.
- L'anneau extérieur tourne autour de la ligne de la caméra au gizmo, prise à l'appui.
- En Local, les anneaux suivent le premier objet choisi, comme les axes du déplacement (Q3).

**Mettre à l'échelle.**

- Toujours sur les axes du premier objet, quel que soit l'espace ; les boutons World et Local sont grisés.
- Facteur = 1 + distance parcourue sur l'axe ÷ longueur de l'axe à l'appui. Même geste à l'écran, même facteur, à toute distance.
- Poignée centrale et mode de la touche 4 : même facteur partout ; en 2D, X et Y seulement.
- Le sens suit la poignée tirée. Poignée centrale : vers le haut et la droite, l'objet grandit. Axe, aussi dans le mode de la touche 4 : l'objet grandit quand la main s'éloigne le long de cet axe, quelle que soit sa direction à l'écran. Carré dans ce mode : la moyenne de ses deux axes.
- Le facteur ne descend pas sous 0,01 : ni zéro ni changement de signe. Une échelle de départ négative garde donc son signe (G4).
- Une échelle de départ nulle, laissée par l'ancien outil par exemple, prend la valeur « facteur − 1 », jamais négative : l'objet se rouvre.
- Plusieurs objets : chacun change selon ses propres axes, et sa place s'écarte du pivot du même facteur, sur les axes du gizmo.

**Accrocher.** Par défaut, le résultat va au pas le plus proche compté depuis le départ : une distance, un angle, un facteur (décision de l'auteur, 2027-01-01 ; un demi-pas s'éloigne de zéro, et un facteur ne s'arrondit jamais à zéro). Avec la grille, pour un déplacement en espace World, c'est la place du gizmo qui tombe sur un multiple du pas, et les autres objets gardent leur écart. Un axe ne s'accroche qu'une fois déplacé d'au moins un demi-pas depuis l'appui (ou le dernier changement de Maj) ; sinon il garde sa valeur. La poignée centrale ne pousse donc pas l'objet en profondeur, et le premier pixel d'un axe ne le fait pas reculer vers la ligne voisine. En Local, la grille est sans effet et son bouton est grisé. Maj divise aussi le pas par dix, comme aujourd'hui.

**Sous un parent en miroir** (G14). Si les échelles des parents ont la même grandeur et un nombre impair de signes moins, la rotation écrite est convertie dans le repère du parent pour que l'objet *dessiné* tourne dans le sens demandé. Partout ailleurs, l'écriture passe par `SceneComponent.Orientation`, règle inchangée (ADR-0428, 0432, 0547). Un parent étiré inégalement n'a pas de réponse exacte : limite écrite dans le guide.

### D3. Une seule description, en pixels (ADR-0597)

`GizmoLayout` projette le gizmo et donne des formes 2D : traits épais, pointes, carrés, arcs, cubes. Le dessin les remplit ; la prise mesure la distance du pointeur à ces mêmes formes. Dessin et prise ne peuvent plus diverger (G3, G6).

**Taille.** 100 pixels par axe par défaut, réglable de 50 à 200. La longueur dans le monde vient de la profondeur dans la vue et de la projection, perspective ou orthographique (G7). Une vue de moins de quatre fois cette taille en hauteur réduit la longueur en proportion (axes, anneaux, carrés) ; l'épaisseur des traits, le centre et la largeur des têtes ne changent pas (décision de l'auteur, 2027-01-01). Rien n'est dessiné ni attrapé si le gizmo est derrière la caméra. Une caméra à matrice identité est valable (G18).

**Prise**, pour la taille de 100 pixels :

| Poignée | Zone |
|---|---|
| Centre | 8 pixels |
| Axe et sa pointe | 6 pixels autour du dessin |
| Carré de plan | Le carré, et 4 pixels autour |
| Anneau | 6 pixels autour de la ligne |

Priorité : centre, puis la plus proche. À égalité, la plus proche de la caméra. L'avant d'un anneau passe avant l'arrière.

**Utilisable à tous les angles** (ADR-0433). Deux cas se recouvrent à l'écran, et sont tranchés ainsi :

- *Axe pointé vers la caméra* : sa pointe est un disque de 8 pixels sous la poignée centrale. Il se prend dans la couronne de 8 à 14 pixels.
- *Carré vu par la tranche* (moins de 10 degrés) : il peut se confondre avec un axe. Sur sa longueur, le carré gagne ; l'axe garde le reste.

**Survol.** Il est lu avec le pointeur de l'image en cours, avant la caméra, et s'efface quand le pointeur quitte la vue. ADR-0089 acceptait un retard d'une image comme limite ; elle disparaît (G11). L'ordre de l'ADR reste : poignée d'abord, caméra ensuite.

### D4. Le dessin

- Tout est en triangles 2D, avec une frange transparente d'un pixel : bords lisses sans changer la cible de rendu. Des cartes graphiques différentes donnent donc une image proche.
- Un tableau de sommets réservé une fois, un appel pour les poignées et un pour les crochets. Formes rangées de la plus loin à la plus proche (G21). États du `GraphicsDevice` rendus.
- Effet : `Shaders/DebugPrimitiveColor`, couleurs non prémultipliées.

| État | Aspect |
|---|---|
| Repos | Rouge, vert, bleu adoucis ; centre gris clair |
| Survol | La poignée entière en jaune |
| Geste | La poignée tenue en jaune, les autres à 25 % ; informations de D5 |
| Axe à moins de 25 degrés du regard | Opacité qui descend jusqu'à 35 % à 8 degrés |
| Arrière d'un anneau | 30 % ; un anneau vu de face reste entier |

### D5. Les informations pendant le geste

Demande de l'auteur du 2026-12-31, détails acceptés le même jour.

| Geste | Dessin | Texte |
|---|---|---|
| Tirer un axe | Petit cercle à l'ancienne place, ligne pointillée jusqu'à la nouvelle | `+2.50`, signe selon l'axe |
| Tirer un plan ou le centre | Les mêmes | `X +2.00  Y -0.50`, puis la distance `2.06` dessous ; trois axes pour le centre en 3D |
| Tourner | Secteur depuis la direction de l'appui | `+35.0°` |
| Tourner de plus d'un tour | Disque entier très clair, et le secteur du reste | Le total : `+410.0°`, `-725.0°` |
| Échelle | La poignée suit le facteur | `x1.25`, le facteur de l'axe tiré ; un seul en uniforme ; `X x1.25  Y x1.10` sur un carré |

- **Nombres.** Deux décimales pour une distance ou un facteur, une pour un angle. Point décimal, culture invariable, quelle que soit la langue de Windows. Les distances sont en unités du moteur, sans suffixe ; en 2D, une unité vaut un pixel du jeu. Une valeur arrondie à zéro s'écrit sans signe.
- **Repère des axes.** World : axes du monde. Local : axes du premier objet.
- **Signe d'un angle.** Positif dans le sens de la main droite autour de l'axe ; pour l'anneau extérieur et la vue 2D, positif dans le sens inverse des aiguilles d'une montre à l'écran.
- **Plusieurs objets.** Un seul texte et un seul repère, ceux du gizmo : l'écart, l'angle et le facteur sont communs.
- **Accrochage.** La valeur écrite est celle appliquée. Des traits marquent les pas : sur la ligne et l'axe tirés, autour de l'anneau. On montre 10 pas de chaque côté de la valeur, et aucun s'ils sont à moins de 6 pixels l'un de l'autre. Avec la grille, le texte reste l'écart depuis le départ ; les traits sont ceux de la grille.
- **Place.** À 16 pixels sous le pointeur et à sa droite. L'étiquette essaie dans l'ordre : bas droite, bas gauche, haut droite, haut gauche. La première qui tient dans la vue sans couvrir la poignée tenue ni le repère de départ est prise ; sinon la première qui tient, ramenée dans la vue. Elle garde sa place tant qu'elle convient, pour ne pas sauter.
- **Lisible partout.** Texte blanc, taille 13, sur fond noir translucide à bord clair. La ligne et les repères sont blancs avec un contour sombre. Taille constante, sans lien avec le zoom ni avec la taille du gizmo.
- **Système.** Un `MGTextBlock` dans `_viewportOverlay`, sans analyse de balises, sur le modèle de `CreateCameraPreviewLabel`. Pas de nouveau système de texte. Il suit la souris par `RenderTransform`, sans mise en page.
- **Sans allocation** quand la valeur montrée ne change pas : on compare les nombres arrondis, puis on écrit le texte. Une valeur qui change alloue sa chaîne.
- **Fin.** Relâchement, Échap ou toute autre annulation (ADR-0441) enlève tout dans la même image. Un geste en pause, pointeur sorti d'une vue 2D, garde le dessin ; l'étiquette attend au bord de la vue.
- **Plusieurs vues.** Les informations sont dans la vue où l'on tire. Les autres montrent l'objet bouger.
- **Poignées de composant.** Mêmes informations : elles utilisent le même gizmo.

### D6. Réglages (ADR-0599)

| Réglage | Où | Gardé |
|---|---|---|
| Taille ; pas de déplacement, d'angle et d'échelle | Préférences, bloc `gizmo` ; les pas aussi dans la barre | Fichier de l'utilisateur |
| Accrochage, grille, pivot, mode, espace | Barre d'outils | Par vue, le temps de la session, comme aujourd'hui |

Pas proposés : 0,1 · 0,25 · 0,5 · 1 · 5 · 10 · 50 unités ; 1 · 5 · 10 · 15 · 30 · 45 · 90 degrés ; 0,1 · 0,25 · 0,5 pour l'échelle. Les valeurs de départ restent 5, 30 et 0,5. I et P restent, et la barre montre l'effet ; O, P et I sont ignorées avec Ctrl, 4 aussi (G19). ADR-0599 l'inscrit.

La barre est déjà longue : les réglages du gizmo (accrochage, grille, pas, pivot) ont une **seconde rangée** ; les outils et les contrôles de Play restent sur la première, entièrement visibles à 1600×900 et dans une fenêtre de 1 280 pixels de large (décision du coordinateur, 2027-01-01, en l'absence de l'auteur, qui jugera sur capture ; choix réversible).

## Choix validés à garder

Section 6 de l'audit. Chaque ligne est une exigence de la spec et a son test.

| Choix | Test |
|---|---|
| Déplacement aux angles rasants, limites 10, 20, 5 (ADR-0433) | `GizmoGrazingAngleTests`, porté sur `GizmoGesture` |
| Poignées visibles et utilisables à tous les angles | `GizmoLayoutTests`, tous les angles par pas |
| Un geste, une entrée ; annulations (ADR-0441) | `GizmoGestureCancelGpuTests` |
| Poignées de composant : déplacement seul (ADR-0398) | `HandleDragGpuTests`, `ViewportHandleInputTests` |
| W, E, R, 4 ; bouton droit ; Suppr une fois (ADR-0089) | `EditorViewportGizmoInputTests`, `GizmoDeleteKeyTests`, `GizmoDeleteOnReleaseTests` |
| Rayon sans plan lointain (ADR-0121) | `InfiniteFarPlaneTests`, plus les cas de `GizmoRayTests` portés sur `RayHelper` |
| Poses de monde (ADR-0428, 0432, 0547) ; composant imbriqué | `GizmoNestedComponentRotationTests`, appelé sur le vrai calcul |
| Parent et enfant choisis : le parent seul | `GizmoParentChildGpuTests` |
| 2D : X, Y et XY | `GizmoLayoutTests` |
| Rien pendant le pilotage (ADR-0276) ; axe du haut sans effet (ADR-0273) | `GizmoControllerTests`, nouveau |
| La poignée passe avant la sélection ; Ctrl+clic ne retire pas | `ViewportClickSelectionTests`, de `pick-viewport-entities-precisely` |

## Ordre et bascule

```text
main ── remove-viewport-selection-pool ── pick-viewport-entities-precisely ─┐
  │                                                                         ├─ 2.1 → 2.2 bascule → 2.3 suppression → 3.x → 4.x
  └─ 1.1 → 1.6 (fichiers nouveaux, autre worktree) ─────────────────────────┘
```

- **Les deux changements de sélection restent tels quels et passent d'abord.** Ils retirent la sélection du gizmo : il y a moins à recréer.
- **1.1 à 1.6 en parallèle** : fichiers nouveaux seulement, plus une ligne dans `GizmoTools.csproj`. Aucun fichier commun avec eux, sauf l'index des ADR et la table de couverture.
- **Point de bascule : 2.2.** Condition d'entrée : `pick-viewport-entities-precisely` fusionné et `main` repris dans la branche. Jusque-là, l'ancien gizmo sert. Un seul `git revert` y ramène.
- **2.3 supprime** dans la même branche : `main` ne reçoit jamais deux gizmos utilisables.
- `ViewportEntityPicker` prendra son rayon à `GizmoRay` selon le plan approuvé ; 2.2 le fait passer à `RayHelper`, au résultat identique.
- Base attendue : `main` après la fusion de `integration/hierarchy-rows` (`b30b2012f`).

## Risks / Trade-offs

- **La sensation change** : rotation et échelle n'ont plus la même vitesse. C'est voulu, et seul l'essai de l'auteur (4.3) peut le juger.
- **Une régression du déplacement** : les tests d'angles rasants passent sur l'ancien et le nouveau avant la bascule.
- **Tests liés aux champs privés** : 2.1 les fait passer par le contrôleur, contre l'ancien gizmo, avant tout changement.
- **Couleurs** : la vue a deux chaînes, d'affichage et linéaire (ADR-0106). La transparence est juste dans les deux (1.6). En linéaire, le tonemapping de la vue décale les couleurs à l'écran, comme pour la grille : écart accepté par l'auteur le 2026-12-31.
- **Coordonnées lointaines** : les pas perdus à 1 000 000 d'unités (G17) disparaissent en partie. La limite du type `float` reste : 0,06 unité à cette distance.
- **Un objet à zéro** ne peut plus être créé par le gizmo, seulement par l'Inspector.

## Migration Plan

Aucun fichier de projet à convertir. Un plugin d'éditeur qui citerait `GizmoTools` ne compilerait plus ; aucun dans ce dépôt. Les autres dépôts n'ont pas été lus.
