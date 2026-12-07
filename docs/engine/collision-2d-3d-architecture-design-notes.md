# Architecture collision 2D / 2.5D / 3D — design notes

> **Status:** Design only
> **Verified against:** `fd3ea29c`
> **Summary:** Proposals of the collision architecture that the code does not contain: world presets, an `ISimulationSpacePolicy` interface with a matrix render transform, disc and hull lowering of 2D shapes, a Convex2D optimisation and a tile-backed collision field.
> **Code:** none; the built part is described in [collision-2d-3d-architecture.md](collision-2d-3d-architecture.md)

Ces éléments étaient décrits dans le document d'architecture mais n'existent pas dans le code
(`CasaEngine/Engine/Physics/`, vérifié). Ce sont des propositions, pas des API.

## Presets de monde

Un monde choisirait un preset — des données, pas du code :

| Preset | Politique d'espace | Flags | Gravité monde | Notes |
|---|---|---|---|---|
| `Full3d` | `Identity3d` | dynamique complète, CCD | `(0, -9.81, 0)` | comportement par défaut |
| `Planar2d` | `Planar2d(XY, extrusion 1)` | dynamique complète | `(0, -g, 0)` | platformer physiqué ; corps verrouillés au plan par défaut |
| `TopDownElevation` | `TopDownElevation` | `CollisionsOnly` | `Vector3.Zero` | ARPG 2.5D ; gravité et frottement gérés par le gameplay sur l'axe d'élévation ; tout en ghost objects + champs |

`PhysicsEngineSettings` s'étendrait (additivement) : table de canaux et profils chargés depuis les
données du projet. Aujourd'hui : aucun preset ni type de preset n'existe ; la politique est choisie
par monde (`World.SpacePolicyName`) mais gravité et flags sont globaux, et la table de canaux se
remplit par code. `PhysicsEngineFlags.CollisionsOnly` n'est lu par aucun code du moteur.

## Interface `ISimulationSpacePolicy`

Forme conceptuelle proposée ; le code a une classe `SimulationSpacePolicy` à méthodes virtuelles :

```csharp
// nom possible : ISimulationSpacePolicy — forme conceptuelle
public interface ISimulationSpacePolicy
{
    void ApplyDefaultConstraints(PhysicsDefinition definition);
    Shape3d Lower(Shape2d shape);

    // pose de rendu dérivée de la pose logique (identité par défaut)
    Matrix DeriveRenderTransform(in Vector3 logicalPosition, in Quaternion logicalRotation);
}
```

Dans le code, la dérivation de rendu est `DeriveRenderPosition(Vector3)` (translation seule), pas une
matrice, et `Planar2d(plan, extrusion)` n'a pas de paramètre de plan : le plan XY est codé en dur
dans `Planar2dSimulationSpacePolicy`, l'extrusion est `ExtrusionDepth` sur la classe de base.
Intégration long terme évoquée : projeter la pose de rendu dans le pipeline lui-même (aujourd'hui,
c'est `RenderProjectionComponent` qui s'en charge).

## Abaissement des formes 2D

Proposé : `Rectangle → Box(w, h, profondeur d'extrusion)`, `Circle → Cylinder` sur l'axe normal au
plan, `Polygone → hull extrudé` (v2). Dans le code, seuls le rectangle (`Box`) et le cercle (`Sphere`)
sont abaissés ; ligne, polygone et compound lèvent `NotSupportedException`. L'abaissement du cercle en
disque (cylindre) et du polygone en hull extrudé n'est pas construit.

## Pipeline Convex2D

Le pipeline 2D convexe d'un backend pourrait revenir un jour comme optimisation interne de la
politique planaire, jamais comme API. Aucun code n'y correspond.

## Champ adossé à la TileMap

Piste : `TileCollisionManager` deviendrait un détail d'implémentation d'un `ICollisionField` adossé à
la TileMap. Aujourd'hui `TileCollisionManager` est un `ICollideableComponent` par corps statique de
tuile, et les données de tuiles ne portent aucune hauteur de sol par cellule.

## Extensions de `HeightGridCollisionField` non livrées

- normales de pente par cellule (tout échantillon rapporte `Up`) ;
- tolérance vers le haut dans l'intervalle d'acceptation du sol (un sol strictement au-dessus du point
  d'échantillonnage n'est jamais rapporté).

## Pas de glissement le long d'un mur

Le mover avance jusqu'au contact sur un axe bloqué (ADR-0045) mais ne glisse pas le long d'un mur
quand un seul coin touche : une marche en diagonale contre un coin diffère encore du comportement
d'origine du jeu porté.

## Scènes de validation de généricité

Trois scènes de démo, aucune spécifique à un jeu, avaient été proposées :

```text
- un platformer Planar2d (corps dynamiques verrouillés au plan) ;
- une scène top-down à élévation : un pont, une entité dessus, une entité dessous ;
- une scène 3D existante, strictement inchangée (politique Identity3d).
```

Existent aujourd'hui : `TopDownElevationDemo` et `Collision2dBasicDemo` (`CasaEngine.Demos/Demos/`).
`TopDownElevationDemo` ne contient pas de scène de pont (aucun terme `bridge`/`pont` dans le fichier).
