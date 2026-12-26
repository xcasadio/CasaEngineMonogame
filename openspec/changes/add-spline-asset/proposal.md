# Proposal

## Why

CasaEngine n'a pas de courbe 3D réutilisable. Ce qui s'en approche ne convient pas :

- `CameraTrackAsset` est scellé, immuable et indexé par image de vidéo (`CasaEngine/Framework/Scene/Cameras/CameraTrackAsset.cs:9-23`, `:97`) ;
- `FloatCurve` est une courbe scalaire de particules (`CasaEngine/Framework/Particles/Authoring/FloatCurve.cs:6`).

Un chemin, un rail de caméra, une clôture ou une route doivent donc être codés à la main dans chaque jeu, sans édition possible.

Le besoin vient du dépôt RacingGame, changement `convert-tracks-to-splines` (décisions de l'auteur du 2026-12-23) : la courbe est un asset réutilisable du moteur, placé dans un monde par un composant. Elle porte des points de contrôle bruts et des données libres. Le calcul propre au jeu reste dans le jeu. Rien dans ce changement ne parle de route.

## What Changes

- **Courbe `Spline`** : points de contrôle, ouverte ou fermée, trois modes (linéaire, Catmull-Rom, Bézier). En Catmull-Rom, la position est bit à bit celle de `Vector3.CatmullRom` de MonoGame.
- **Longueur d'arc** : longueur totale, et passage d'une distance à une position sur la courbe et inversement.
- **Données libres** :
  - des canaux nommés (une valeur par point) ;
  - des plages nommées (un début et une fin sur la courbe) ;
  - des marqueurs nommés (une position libre et une valeur), nécessaires à la conversion exacte du premier consommateur (design, décision 4).
- **Révision et notification** : un compteur de révision, un événement de changement, et une session d'édition qui distingue l'aperçu, la validation et l'annulation.
- **Asset `.spline`** : format JSON, chargeur runtime, écriture par les services d'édition. Chaque `float` est relu avec exactement les mêmes bits.
- **Composant `SplineComponent`** : place un asset `.spline`, ou une courbe créée par code, dans un monde, et relaie ses changements.
- **Démo** `SplineDemo` dans `CasaEngine.Demos`, guides et deux ADR (0404, 0405).

Aucun changement incompatible : tout est ajouté. Aucun format ni aucune API existante ne change.

**Hors périmètre :**

- toute interface d'éditeur : poignées, outil de courbe, icône et création depuis le Content Browser (changement `add-viewport-component-handles`, ou registres de `add-project-plugins`) ;
- la génération de maillage le long d'une courbe ;
- la conversion de pistes et tout ce qui est propre à une route ;
- la correction de l'écriture des `float` des autres assets (design, Risks).

## Capabilities

### New Capabilities

- `splines` : la courbe elle-même. Points, modes, évaluation, longueur d'arc, canaux, plages, marqueurs, révision, notification et session d'édition.
- `spline-assets` : l'asset `.spline` (format, vérification au chargement, aller-retour exact) et son placement dans un monde par un composant.

### Modified Capabilities

Aucune.

## Impact

- **Runtime (`CasaEngine`)** :
  - nouveau dossier `CasaEngine/Framework/Splines/` ;
  - `Assets/Loaders/SplineAssetLoader.cs` et `Scene/Entities/Components/SplineComponent.cs` ;
  - une constante dans `Constants.cs`, une ligne dans `AssetLoaderRegistry.cs`.
- **Services d'édition (`CasaEngine.EditorServices`)** : un écrivain JSON, un cas dans `EditorAssetJsonSerializer.cs`, une extension dans `AssetPreviewClassifier.cs`.
- **Éditeur (`CasaEngine.Editor`)** : aucun fichier. Le composant apparaît dans Add Component par la découverte existante (`EntityDetailsPanel.cs`, `BuildAddableComponentTypes`).
- **Tests** : nouveau dossier `CasaEngine.Tests/Splines/`.
- **Démo** : `CasaEngine.Demos/Demos/SplineDemo.cs`, un fichier `.spline`, deux actions d'entrée.
- **Dépendances** : aucune nouvelle.
- **Changements qui en dépendent** : `add-viewport-component-handles` (ce dépôt) et `convert-tracks-to-splines` (RacingGame). Les noms à utiliser sont dans `design.md`, section « Contrat public ».

## Documentation Impact

- **Engine** : nouveau `docs/engine/splines.md` ; ligne `.spline` dans `docs/engine/assets.md` ; `SplineDemo` dans `docs/engine/demos-and-samples.md` ; index `docs/engine/README.md`.
- **Editor** : aucun, pas d'interface ajoutée. Le guide de l'outil de courbe appartient à `add-viewport-component-handles`.
- **Architecture** : nouveau `docs/architecture/splines.md` (session d'édition, caches, partage de l'instance, écriture exacte des `float`) et son index.
- **Tutorials** : aucun. Un parcours n'a de sens qu'avec l'outil d'édition.
- **ADR** : ADR-0404 (modèle et format) et ADR-0405 (révision, session d'édition, partage par le composant).
- **Screenshots** : une capture de `SplineDemo` dans `docs/images/engine/`.
- **Examples** : les extraits C# et JSON du guide sont repris de la démo et des tests, qui sont exécutés.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, puis agent `doc-verifier` sur les deux nouveaux documents. Nouvelle ligne de système dans `docs/documentation-coverage.md`.
