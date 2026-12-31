# Proposal

## Why

Le gizmo est l'outil qui déplace, tourne et met à l'échelle les objets dans le viewport. [L'audit du 2026-12-31](../../../docs/audits/gizmo-audit.md) y a trouvé 24 défauts, dont 8 majeurs : l'angle d'une rotation dépend des images par seconde, des poignées invisibles prennent le clic, l'échelle aplatit un objet en miroir. Le déplacement est sain. Le reste est faux dans son principe, et `GizmoTool` n'a plus de raison d'être un projet à part.

Décision de l'auteur, le même jour : supprimer `GizmoTool` et recréer le gizmo dans `CasaEngine.Editor`, avec les sept conseils de l'audit.

### Un gizmo moderne est-il différent ?

Oui, sur quatre points, vus dans le code public d'ImGuizmo, im3d, transform-gizmo, Stride, O3DE et Godot (liens dans la section 5 de l'audit) :

1. **Le calcul part de l'appui.** Le résultat dépend de l'endroit où est la souris, pas du trajet ni du temps.
2. **Sa taille à l'écran ne change pas**, que l'objet soit près ou loin.
3. **On tourne en suivant un anneau** autour de l'objet, avec l'angle montré par un secteur.
4. **Ce que l'on voit est ce que l'on attrape** : traits épais, poignée mise en valeur, zone de prise autour du dessin.

Le nôtre ne fait que le premier, et seulement pour le déplacement.

### Ce que l'on verra

- **Déplacer** : comme aujourd'hui, avec une poignée centrale qui déplace face à la caméra.
- **Tourner** : des anneaux complets autour de l'objet, un anneau extérieur face à la caméra, l'angle en couleur. En vue 2D, un seul anneau.
- **Échelle** : en proportion de la taille de départ, sur les axes de l'objet ; le cube central garde les proportions ; un miroir reste un miroir.
- **Barre d'outils** : accrochage, pas, grille et pivot, visibles et réglables.
- **Pendant le geste** : une ligne pointillée depuis l'ancienne place et la distance, l'angle dessiné et écrit, ou le facteur d'échelle, près de la souris. Tout disparaît à la fin.

Maquette montrée à l'auteur : `gizmo-maquette-20261231.html` (hors du dépôt).

## What Changes

- **Création** du gizmo dans `CasaEngine.Editor/Runtime/TransformGizmo/` : calcul, poignées et dessin séparés.
- **Suppression** du projet `GizmoTool` et de `TransformGizmoComponent`, sans `[Obsolete]` (**rupture d'API publique acceptée par l'auteur**).
- **Correction** des défauts G1 à G14 et G16 à G24. G15 est corrigé par `remove-viewport-selection-pool`.
- **Préférences** : un bloc `gizmo` s'ajoute au fichier de l'utilisateur ; les fichiers existants se lisent sans changement.

### Première version ou plus tard

L'auteur a accepté, le 2026-12-31, la poignée centrale, l'anneau extérieur, le secteur et les informations pendant le geste. Le reste du tri suit l'avis du coordinateur, sans désaccord ; trois précisions sont marquées †.

| Fonction | Quand | Coût | Risque |
|---|---|---|---|
| Poignée centrale : déplacer face à la caméra, échelle uniforme | **Première version** | Faible | Moyen † : elle est là où l'on clique pour passer à l'objet derrière (Q1) |
| Anneau extérieur, face à la caméra | **Première version** | Faible : le même calcul avec un autre axe | Faible. Absent en 2D, où il ferait double emploi avec Z |
| Secteur coloré de l'angle | **Première version** | Faible | Faible |
| Informations pendant le geste : ligne et distance, angle, facteur | **Première version** | Moyen : trois textes, leur place, les repères de pas | Faible |
| Traits épais et lisses, poignée entière au survol, les autres atténuées pendant le geste | **Première version** | Moyen : c'est l'essentiel du nouveau dessin | Moyen : à voir dans les deux chaînes de couleur |
| Axe estompé quand il pointe vers la caméra | **Première version** | Faible | Moyen † : ADR-0433 le veut utilisable à tous les angles. Il garde 35 % d'opacité et une zone de prise autour de la poignée centrale |
| Arrière des anneaux atténué | **Première version** | Faible | Faible † : atténué et non masqué, l'avant passe d'abord ; un anneau garde ainsi toute sa longueur |
| Taille constante en pixels, réglable | **Première version** | Faible | Faible |
| Mode combiné : déplacer, tourner et échelle ensemble | Plus tard | Moyen : placer trois familles de poignées sans qu'elles se gênent | Moyen : plus d'erreurs de prise |
| Saisie d'une valeur au clavier | Plus tard | Moyen | Moyen : la touche 4 choisit déjà un mode |
| Duplication en glissant | Plus tard | Moyen : une création et un déplacement dans une seule entrée d'historique | Élevé : Alt et Ctrl ont déjà un rôle au clic |
| Accrochage aux surfaces et aux sommets | Plus tard | Élevé | Élevé : demande le choix précis de `pick-viewport-entities-precisely` et une recherche de sommets |

Le pivot, l'accrochage et ses pas dans la barre d'outils sont aussi en première version (Q6 et Q7 de l'audit).

**Hors périmètre :** les fonctions « plus tard » ; ce qu'un clic choisit ; espace du parent ; toute écriture du runtime, sauf un commentaire qui cite GizmoTools.

### Faits relus dans le code (`b30b2012f`)

- `GizmoTool/`, `TransformGizmoComponent.cs`, `EditorViewportGizmoController.cs`, `WorldViewportPanel.cs` et les tests `Gizmo*` sont identiques à la version auditée (`git diff efed95ba1 b30b2012f`).
- `GizmoRay.FromScreen` et `RayHelper.CalculateRayFromScreenCoordinate` font le même calcul, ligne à ligne : `GizmoRay` disparaît.
- `GizmoDragPlane` est `internal` et `GizmoTools.csproj` n'ouvre ses types à aucun projet : l'éditeur ne peut pas encore l'appeler.
- `MonoGameBasicEffectUsageTests` interdit `BasicEffect` dans l'éditeur. L'effet `Shaders/DebugPrimitiveColor` prend une couleur par sommet, transparence comprise.
- Les crochets blancs autour des objets choisis sont dessinés par `Gizmo.DrawSelectionBox` : ils doivent survivre à la suppression.
- Le panneau a déjà un calque de texte au-dessus de la vue : `_viewportOverlay`, avec le nom de la cible d'un dépôt et celui de la caméra de l'aperçu (texte blanc sur fond noir translucide, `CreateCameraPreviewLabel`). Les deux vues qui ont un gizmo l'ont. MGUI sait déplacer un élément au dessin sans refaire la mise en page (`RenderTransform`, ADR-0006 de MGUI).
- `EditorPreferencesStore` met de côté un fichier d'une version plus récente avant de l'écrire (nouveau depuis l'audit). Le numéro de version reste 1 : ajouter des clés ne le change pas.

## Capabilities

### New Capabilities

- `editor-transform-gizmo` : ce que le gizmo montre, ce que l'on attrape et ce qu'un geste donne.

### Modified Capabilities

Aucune. `editor-gizmo-gestures` et `viewport-component-handles` restent vraies telles quelles ; leurs scénarios sont rejoués.

## Impact

- **Éditeur** : `CasaEngine.Editor` (`Runtime/TransformGizmo/`, `EditorViewportGizmoController.cs`, `EditorViewportGizmoInput.cs`, `WorldViewportPanel.cs`, préférences), `CasaEngine.Editor.csproj`, `CasaEngine.Editor.MonoGame.sln`.
- **Supprimé** : `GizmoTool/`, `Runtime/DebugTools/TransformGizmoComponent.cs`, `GizmoTransformableAdapter.cs`.
- **Runtime** : le commentaire de `ITransformableObject`. **MGUI, formats d'assets et de monde** : aucun changement.
- **Règles d'agents** : `AGENTS.md` §6, `.claude/rules/editor-mgui.md` et son jumeau.

## Questions pour l'auteur

- **Q1.** La poignée centrale est au milieu de l'objet, là où l'on reclique pour choisir l'objet derrière. Garder la règle déjà donnée, « une poignée sous la souris a la priorité » ? **Conseil : oui.** La poignée est petite (6 pixels de rayon, 8 pour la prise) : il suffit de cliquer à côté. L'autre choix, laisser passer un clic sans mouvement, ne marcherait qu'en 3D, car la vue 2D choisit à l'appui.
- **Q2.** La touche 4 donne aujourd'hui un mode où toute poignée d'échelle garde les proportions. Le cube central fait la même chose. Garder la touche ? **Conseil : oui**, c'est un choix déjà validé et il ne coûte presque rien.
- **Q3.** En espace Local, tourner autour des axes de l'objet, et non plus du monde ? **Conseil : oui**, c'est ce que le bouton « Local » annonce déjà.

**Réponses de l'auteur (2026-12-31)** : oui aux trois. Plan approuvé.

- **Q1** : la poignée centrale garde la priorité.
- **Q2** : la touche 4 reste.
- **Q3** : en espace Local, les anneaux suivent les axes de l'objet.
- **Pas de départ** : ceux d'aujourd'hui, 5 unités, 30 degrés et 0,5. Les valeurs de la maquette (0,5, 15 degrés, 0,1) ne sont que des exemples.

## Documentation Impact

- **Engine** : `overview.md` (liste des projets).
- **Editor** : `world-editing.md` (gizmo, accrochage, pivot, limites), `editor-2d-viewport.md` (taille, anneau Z), `viewport-component-handles.md` (poignée centrale), `viewport-camera-controls.md` (touches) ; bloc `gizmo` dans le document des préférences, à trouver par `rg "editor.preferences.json" docs`.
- **Architecture** : `overview.md`, `world-editing.md`, `input.md`.
- **Tutorials** : `first-world-in-the-editor.md`, à relire ; il cite le gizmo.
- **ADR** : 0595 à 0598.
- **Screenshots** : `world-editing-main-window.png` et `viewport-component-handles-point.png` montrent l'ancien gizmo, à refaire ; une image par mode à ajouter.
- **Examples** : aucun. La fonction est propre à l'éditeur ; l'essai se fait sur une copie de projet.
- **Documentation validation** : `python -I Tools/check_docs.py --strict` ; ligne et section S29 de `docs/documentation-coverage.md`.
