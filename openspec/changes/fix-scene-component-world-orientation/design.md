# Design

## Context

Voir `proposal.md`, « Why », pour le défaut et ses preuves. Points du code qui fixent l'approche (`main` = `e4fa920bb`) :

- `LocalTransform.Orientation` garde la valeur écrite telle quelle (`CasaEngine/Core/Math/LocalTransform.cs:48-62`) ; la matrice locale est `échelle × rotation × translation` (`:105-118`), en vecteurs lignes (XNA).
- Les matrices du monde composent `locale × parent × espace de l'entité parente` (`SceneComponent.cs:35-75`). `WorldMatrixNoScale` n'utilise que des matrices sans échelle (`LocalMatrixNoScale`, puis `Parent.WorldMatrixNoScale` et `ParentSpaceComponent.WorldMatrixNoScale`, `:39`, `:62-75`) : sa partie 3 × 3 est une rotation pure, à l'arrondi près.
- `BoneAttachmentComponent` surcharge les matrices du monde pour y mettre l'os (`BoneAttachmentComponent.cs:82-89`) mais pas `Orientation`, qui n'est pas virtuelle : son orientation du monde ignore l'os aujourd'hui (remarque (4) de la revue de `add-mesh-texture-flipbook-and-bone-attachment`, tâche 5.1).
- `AudioScenePose` lit déjà la pose par `WorldMatrixNoScale` pour éviter ce défaut (`AudioScenePose.cs:9-11`).

## Goals / Non-Goals

**Goals:**

- `Orientation` cohérente avec `WorldMatrixNoScale` sous un parent, attache d'os comprise ; mutateur inverse de l'accesseur.
- Aucun changement, bit à bit, pour un composant sans parent ni espace d'entité parente.

**Non-Goals:**

- `Position` et `Scale`, qui additionnent ou multiplient composante par composante sans composer les rotations (`SceneComponent.cs:97-131`, `:169-203`) : même famille de défaut, voir Q1.
- L'espace de l'entité parente appliqué deux fois à un composant imbriqué sous la racine d'une entité enfant (`ToWorldWithScale` : la matrice du parent contient déjà cet espace, puis il est multiplié encore, `SceneComponent.cs:48-56` ; écrit dans `AudioScenePose.cs:14-15`) : voir Q2. L'accesseur corrigé suit `WorldMatrixNoScale` et hérite donc de ce défaut tant qu'il n'est pas corrigé, ce qui garde l'orientation lue égale à celle du dessin.
- Rendre `Orientation` virtuelle.

## Decisions

### 1. Chemin exact sans parent

Si `Parent == null` et `Owner?.ParentSpaceComponent == null` : lecture `LocalOrientation`, écriture `LocalOrientation = value`, comme aujourd'hui. Tous les appelants recensés visent la racine d'une entité (`proposal.md`, « Impact ») : leurs tests à égalité exacte restent valides sans parent.

### 2. Lecture par la matrice du monde sans échelle

Sinon, `Orientation` = `Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(WorldMatrixNoScale))`. Passer par la matrice virtuelle donne la même orientation que le dessin, os compris pour une attache, sans dupliquer la composition.

- Alternative : composer les quaternions (`Concatenate` des orientations des parents). Écartée : elle ignore la surcharge des matrices de l'attache d'os et refait en double la chaîne des matrices.

### 3. Écriture relative au repère parent

Sinon, soit `F` le repère dans lequel la matrice locale est multipliée : `F = Invert(LocalMatrixNoScale) × WorldMatrixNoScale` (pour une attache, il contient l'os). La rotation locale écrite est celle de `M(Normalize(value)) × Invert(F)` (partie rotation), normalisée (constat de la revue indépendante de 3.1 : un quaternion non unitaire écrit sous un parent ne donnait pas une rotation). L'ordre de composition des quaternions de MonoGame n'est pas supposé : le calcul se fait en matrices, et le test de reproduction fixe le résultat par comparaison avec `WorldMatrixNoScale`.

- Alternative : garder la forme actuelle en corrigeant seulement l'accesseur. Écartée : le mutateur multiplie aujourd'hui `value` par l'inverse des orientations des parents dans un ordre dont la justesse n'est pas établie pour des rotations qui ne commutent pas, et l'attache d'os n'y est pas.

### 4. Test de reproduction d'abord

Le premier commit de code ajoute les tests des scénarios de `scene-component-transform` ; ceux sous un parent échouent sur le code actuel (attendu : la somme des quaternions n'est pas unitaire ; relire après écrire ne rend pas la valeur). Le constat d'échec est noté sous la tâche, puis la correction suit dans la tâche suivante.

ADR-0404 (accesseur d'orientation du monde défini par la matrice du monde sans échelle, chemin exact sans parent).

## Risks / Trade-offs

- [Un code utilisateur s'est calé sur la valeur fausse sous un parent] → le changement est une correction ; il est signalé comme changement de comportement dans le rapport et l'ADR.
- [Inspector] → non concerné : il exclut `Orientation` et édite `LocalTransform.Orientation` (`TransformComponentEditor.cs:13-21`, `:49-56`), constat de la tâche 1.1 qui corrige `proposal.md`, « Impact ».
- [Gizmo de l'éditeur] → il lit et écrit `Orientation` (`GizmoTransformableAdapter.cs:30-31`) et l'annulation réécrit l'orientation du monde relue (`EditorViewportGizmoController.cs:676`, `:689`) : la rotation d'un composant imbriqué (sélectionné depuis l'arbre des composants, pas par un clic dans la vue) et de la racine d'une entité enfant devient juste ; l'annulation restaure à l'arrondi près sous un parent. À vérifier en 2.2.
- [Lumière sous un parent] → `LightComponent.Direction` est `Forward` (`LightComponent.cs:66`) : la direction d'une lumière sous un parent tourné change, donc son éclairage (constat de 1.1).
- [Arrondi : `Normalize(CreateFromRotationMatrix(...))` ne rend pas bit à bit une valeur écrite] → seulement sous un parent ; la spec demande une tolérance et accepte `-Q`.
- [Coût : deux inversions de matrice à l'écriture sous un parent] → structures sur la pile, aucune allocation ; l'écriture est faite à chaque image par certains appelants (`CharacterControllerComponent.WalkMesh.cs:461`, `CutsceneActionCoroutineFactory.cs:599`, `CharacterControllerRootMotionBridgeComponent.cs:93`), pour un coût négligeable.

## Migration Plan

Aucun format touché. Retour arrière : rétablir les deux corps de l'accesseur.

## Open Questions

Réponses de l'auteur du 2026-12-23 (approbation et lancement) : les recommandations sont retenues. Q1 : `Position` et `Scale` hors de ce changement, changement séparé. Q2 : l'espace de l'entité parente appliqué deux fois hors de ce changement, changement séparé. Q3 : tolérance 1e-5 par composante, en comparant `Q` ou `-Q`.

| Réf | Question | Recommandation |
|---|---|---|
| Q1 | Corriger aussi `Position` et `Scale` (mêmes additions sans composition) dans ce changement ? | **Non, changement séparé** : `Position` a beaucoup plus d'appelants (placement, physique, audio, collisions) ; l'évaluer à part, par la même méthode (chemin exact sans parent, matrice du monde sinon). Le noter dans l'ADR et la doc. |
| Q2 | Corriger l'espace de l'entité parente appliqué deux fois à un composant imbriqué sous la racine d'une entité enfant ? | **Changement séparé**, avant Q1 : il change les matrices du monde, donc le dessin ; ce changement-ci suit les matrices telles qu'elles sont. |
| Q3 | Tolérance des tests sous un parent. | **1e-5** par composante sur la rotation (en comparant `Q` ou `-Q`), comme les tests de quaternions existants à 5 décimales (`CharacterControllerRootMotionBridgeTests.cs:38-41`). |
