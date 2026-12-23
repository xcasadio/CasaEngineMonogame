# Design

## Context

Motivation : `proposal.md`. Exigences : `specs/splines` et `specs/spline-assets`.

Dans ce document, **E** est ce dépôt (commit `b903bb613`) et **G** le dépôt RacingGame, premier consommateur.

Faits relevés dans le code :

- **Chargement.** `AssetContentManager.Acquire<T>(id)` rend une instance partagée et comptée (`CasaEngine/Framework/Assets/AssetContentManager.cs:70`). `Replace` change l'instance cachée, mais les détenteurs gardent l'ancienne (`:140`). Un asset que personne ne tient est libéré au changement de monde (`GameManager.cs:140`).
- **Chargeurs.** `AssetLoader<T>` journalise l'erreur et rend `null` (`AssetLoader.cs:23`). `CameraTrackAssetLoader` lève une `InvalidDataException` qui nomme le fichier et le champ : c'est le modèle suivi ici.
- **Écriture.** Elle appartient aux services d'édition : `EditorAssetWriterService.SaveAsset` et un cas par type dans `EditorAssetJsonSerializer.TrySerialize`.
- **Composants.** `[SerializedProperty]` accepte un `Guid` mais aucune liste (`SerializedProperties.cs:43-47`). Un `SceneComponent` sans cas propre est écrit par le cas général, suivi de ses propriétés marquées (`EditorEntityJsonSerializer.cs:441`).
- **Play dans l'éditeur.** Le monde joué est chargé dans le même `CasaEngineGame` que le monde édité (`EditorPlaySessionController.cs:58`). Il partage donc les mêmes instances d'assets (déduit du code, non exécuté).

Usage actuel de la courbe dans G, `RacingGame.Gameplay/Track/RaceTrackLayout.cs` :

- Les points bruts sont copiés (`:454`), modifiés par le jeu, puis échantillonnés en boucle fermée par `Vector3.CatmullRom(p1, p2, p3, p4, iteration / (float)n)` (`:475`).
- Les largeurs ne sont **pas** des valeurs par point. Ce sont des repères `(position, échelle)` libres, lus dans l'ordre par proximité avec la route calculée (`:697-710`).
- Les tunnels, palmiers et lanternes sont eux aussi des repères `(type, position)` libres et ordonnés. Leurs plages ne sont calculées qu'ensuite (`:931-991`).

Mesures faites avec MonoGame 3.8.5.1 et Newtonsoft.Json 13, hors du moteur :

- **L'aller-retour habituel des `float` n'est pas exact.** Le `float` de bits `0x15AE43FD` s'écrit `7.038531E-26`. Newtonsoft le relit en `double`, et la conversion en `float` donne `0x15AE43FE`. C'est le chemin de `JsonHelper.GetSingle` (`JsonHelper.cs:29`) et de `Save(Vector3)` (`EditorJsonSaveHelper.cs:53`). Écrit comme `double` élargi (`7.038530691851209E-26`), il est relu exactement. Le zéro négatif survit (`-0.0`).
- **`Vector3.CatmullRom` n'atteint pas toujours le point d'arrivée.** Sur 20 000 tirages, le résultat à `t = 0` est toujours le point de départ, mais à `t = 1` il diffère du point d'arrivée dans 7 561 cas.

## Goals / Non-Goals

**Goals**

- Un contrat public précis, sur lequel `add-viewport-component-handles` et `convert-tracks-to-splines` peuvent coder.
- Une évaluation Catmull-Rom et un fichier exacts au bit près.
- Un seul chemin de notification, valable en jeu et dans l'éditeur, par scrutation ou par événement.
- Aucune allocation en lecture.

**Non-Goals**

- Interface d'éditeur, annulation, sélection, poignées.
- Repère complet le long de la courbe (vecteur « haut », torsion). Un roulis est un canal que le consommateur interprète.
- Point de la courbe le plus proche d'une position. Aucun consommateur connu n'en a besoin dans le moteur ; l'ajout resterait additif.
- Génération de maillage, déformation, échantillons précalculés dans le fichier.
- Accès depuis plusieurs threads à la même instance (décision 8).

## Contrat public

Espace de noms `CasaEngine.Framework.Splines`, sauf mention contraire. Ces noms sont la référence des autres changements.

```csharp
public enum SplineInterpolation { Linear, CatmullRom, Bezier }
public enum SplineChannelInterpolation { Step, Linear, CatmullRom }
public enum SplineChangeKind { Preview, Committed, Cancelled }

// Tangents are offsets from Position, read by Bezier only.
public readonly record struct SplinePoint(Vector3 Position, Vector3 TangentIn, Vector3 TangentOut)
{
    public SplinePoint(Vector3 position);
}

// Segment in [0, SegmentCount), T in [0, 1].
public readonly record struct SplineLocation(int Segment, float T);
public readonly record struct SplineRange(string Name, SplineLocation Start, SplineLocation End);
public readonly record struct SplineMarker(string Name, Vector3 Position, float Value);

// Read-only view: only the Spline changes it.
public sealed class SplineChannel
{
    public string Name { get; }
    public float DefaultValue { get; }
    public SplineChannelInterpolation Interpolation { get; }
    public int ValueCount { get; }                  // always PointCount
    public float GetValue(int pointIndex);
}

public delegate void SplineChangedHandler(Spline spline, SplineChangeKind kind);

public sealed partial class Spline
{
    public Spline();                                // open, CatmullRom, no point

    // Shape
    public SplineInterpolation Interpolation { get; set; }
    public bool Closed { get; set; }
    public int PointCount { get; }
    public int SegmentCount { get; }
    public SplinePoint GetPoint(int index);
    public void SetPoint(int index, SplinePoint point);
    public void SetPointPosition(int index, Vector3 position);
    public void AddPoint(SplinePoint point);        // InsertPoint(PointCount, point)
    public void InsertPoint(int index, SplinePoint point);
    public void RemovePoint(int index);
    public int SplitSegment(int segment, float t);  // t in (0, 1); returns the index of the new point
    public void ComputeSmoothTangents();            // Bezier tangents that reproduce the Catmull-Rom shape

    // Evaluation, local space
    public Vector3 EvaluatePosition(int segment, float t);
    public Vector3 EvaluatePosition(SplineLocation location);
    public Vector3 EvaluateDerivative(SplineLocation location);     // per unit of T
    public bool TryEvaluateDirection(SplineLocation location, out Vector3 direction);

    // Arc length, local space
    public float Length { get; }
    public float GetSegmentLength(int segment);
    public SplineLocation GetLocationAtDistance(float distance);
    public float GetDistanceAtLocation(SplineLocation location);

    // Channels: unique names, ordinal comparison
    public int ChannelCount { get; }
    public SplineChannel GetChannel(int channelIndex);
    public int FindChannel(string name);            // -1 when absent
    public int AddChannel(string name, float defaultValue,
        SplineChannelInterpolation interpolation = SplineChannelInterpolation.Linear);
    public void RemoveChannelAt(int channelIndex);
    public void RenameChannel(int channelIndex, string name);
    public void SetChannelInterpolation(int channelIndex, SplineChannelInterpolation interpolation);
    public void SetChannelValue(int channelIndex, int pointIndex, float value);
    public float EvaluateChannel(int channelIndex, SplineLocation location);

    // Ranges and markers: ordered lists, names may repeat
    public int RangeCount { get; }
    public SplineRange GetRange(int rangeIndex);
    public void AddRange(SplineRange range);
    public void SetRange(int rangeIndex, SplineRange range);
    public void RemoveRangeAt(int rangeIndex);
    public bool IsInRange(int rangeIndex, SplineLocation location);

    public int MarkerCount { get; }
    public SplineMarker GetMarker(int markerIndex);
    public void AddMarker(SplineMarker marker);
    public void SetMarker(int markerIndex, SplineMarker marker);
    public void RemoveMarkerAt(int markerIndex);

    // Change tracking
    public int Revision { get; }
    public bool IsEditing { get; }
    public event SplineChangedHandler Changed;
    public SplineEditSession BeginEdit();

    // Values
    public Spline Clone();                          // same content, no listener, no session
    public void CopyFrom(Spline other);             // one change
    public bool ContentEquals(Spline other);        // bit for bit
}

public sealed class SplineEditSession : IDisposable
{
    public Spline Spline { get; }
    public bool IsOpen { get; }
    public void Commit();
    public void Cancel();
    public void Dispose();                          // cancels when still open
}

public sealed class SplineAsset : ObjectBase
{
    public Spline Spline { get; }                   // never null, never replaced
    public static SplineAsset LoadFromFile(string fileName);
    public static SplineAsset Parse(string json, string name);
}

// CasaEngine.Framework.Assets.Loaders
public sealed class SplineAssetLoader : IAssetLoader { }

// CasaEngine.Framework.Scene.Entities.Components
[DisplayName("Spline")]
public class SplineComponent : SceneComponent
{
    [SerializedProperty("spline_asset_id")]
    public Guid SplineAssetId { get; set; }

    [Browsable(false)] public Spline Spline { get; }                // RuntimeSpline, else the asset's, else null
    [Browsable(false)] public Spline RuntimeSpline { get; set; }    // not serialized, takes precedence
    [Browsable(false)] public int Revision { get; }                 // moves on a change and on a replacement
    [Browsable(false)] public bool IsEditing { get; }
    public event Action<SplineComponent, SplineChangeKind> SplineChanged;

    public Vector3 EvaluateWorldPosition(SplineLocation location);
    public bool TryEvaluateWorldDirection(SplineLocation location, out Vector3 direction);
}
```

Extension : `Constants.FileNameExtensions.Spline = ".spline"`. Type de catalogue, déduit de l'extension : `spline`.

**Erreurs.** Un index hors limites, un paramètre hors de `[0, 1]` ou une évaluation sans segment lèvent `ArgumentOutOfRangeException`. Une valeur non finie, un nom vide ou un canal en double lèvent `ArgumentException`. Une session déjà ouverte, ou une modification faite depuis `Changed`, lèvent `InvalidOperationException`. La courbe est inchangée dans tous ces cas.

### Format `.spline`

```json
{
  "id": "5f0c7f0e-6f0b-4a53-9a3e-0b8d4f5a1c22",
  "name": "patrol",
  "interpolation": "catmull_rom",
  "closed": true,
  "points": [
    { "position": { "x": 1593.86609, "y": 943.755737, "z": 102.217514 } },
    { "position": { "x": 1325.83545, "y": 832.348, "z": 53.6925468 } },
    {
      "position": { "x": 1195.86243, "y": 693.090454, "z": 32.3657455 },
      "tangent_in": { "x": -10.0, "y": 0.0, "z": 0.0 },
      "tangent_out": { "x": 10.0, "y": 0.0, "z": 0.0 }
    }
  ],
  "channels": [
    { "name": "width", "default": 1.0, "interpolation": "linear", "values": [ 1.0, 1.5, 1.0 ] }
  ],
  "ranges": [
    { "name": "covered", "start": { "segment": 0, "t": 0.25 }, "end": { "segment": 1, "t": 0.5 } }
  ],
  "markers": [
    { "name": "width", "position": { "x": 1098.04626, "y": 485.563965, "z": 44.23577 }, "value": 1.8 }
  ]
}
```

| Champ | Absent | Valeurs |
|---|---|---|
| `id`, `name`, `points` | erreur | `points` peut être vide |
| `interpolation` | `catmull_rom` | `linear`, `catmull_rom`, `bezier` |
| `closed` | `false` | booléen |
| `tangent_in`, `tangent_out` | zéro | décalages depuis `position` |
| `channels`, `ranges`, `markers` | liste vide | ordre conservé |
| `channels[].default` | `0` | nombre fini |
| `channels[].interpolation` | `linear` | `step`, `linear`, `catmull_rom` |
| `markers[].value` | `0` | nombre fini |

L'écrivain suit l'ordre de l'exemple. Il écrit toujours `interpolation`, `closed`, `default`, `interpolation` de canal et `value`. Il omet une tangente dont tous les bits sont nuls, ainsi que les trois listes quand elles sont vides. Une clé inconnue est ignorée à la lecture et n'est pas réécrite.

## Decisions

1. **`Spline` est séparée de `SplineAsset`.** `Spline` porte les données et les calculs. `SplineAsset` n'ajoute que l'identité de `ObjectBase`. Une courbe peut ainsi exister sans fichier, être copiée pour un thread de travail ou pour l'historique, et se tester seule. Godot (`Curve3D`) et Unity (`Spline`) font la même séparation (audit des moteurs).
   - *Alternative :* un composant qui porte la courbe, comme Unreal. Écartée par la décision 2 de l'auteur.

2. **Trois modes.**
   - `CatmullRom` appelle directement `Vector3.CatmullRom`, sans réécrire la formule. C'est la seule façon simple de garantir les mêmes bits.
   - `Linear` sert aux chemins de patrouille et aux tracés anguleux.
   - `Bezier` permet une droite suivie d'un virage, que Catmull-Rom uniforme ne sait pas faire sans points en plus. Les trois moteurs étudiés le proposent.
   - Les genres de tangentes (alignées, brisées) sont une règle de geste : ils appartiennent à l'outil d'édition, pas au format.
   - Le mode vaut pour toute la courbe. Un mode par point resterait un ajout possible.

3. **Une position sur la courbe est `(segment, t)`, jamais un seul nombre.** `segment + t` dans un `float` perd des bits de `t`, donc l'exactitude. `t` est passé tel quel. À `t = 1`, le résultat brut de MonoGame est rendu, sans correction : un consommateur qui veut le point exact lit `(segment + 1, 0)`. C'est écrit dans la doc XML.
   - Bouts d'une courbe ouverte : le voisin manquant est le point d'extrémité répété.

4. **Trois sortes de données libres, dont des marqueurs.** L'auteur a demandé des points bruts et des données libres, avec pour exemples des canaux (largeur) et des plages (tunnels). Les fichiers du premier consommateur contiennent autre chose : des repères à position libre, lus dans l'ordre (Context). Les convertir en valeurs par point ou en plages perdrait leur position exacte, donc l'identité au bit près exigée par la décision 4 de l'auteur. Les marqueurs les portent sans perte.
   - Les canaux et les plages restent la forme naturelle pour une nouvelle courbe.
   - Le moteur n'interprète aucun nom.
   - *Alternative :* laisser les repères dans un second asset du jeu. Écartée : une courbe et ses repères se modifient et s'annulent ensemble.

5. **Règle de déplacement des plages.** Insérer un point partage un segment ; en retirer un fusionne deux segments.
   - `SplitSegment(s, t)` : une borne à `(s, u)` devient `(s, u / t)` si `u < t`, sinon `(s + 1, (u - t) / (1 - t))`. Les segments suivants sont décalés de 1.
   - `InsertPoint` applique la même règle avec `t = 0,5`, car la place du nouveau point sur l'ancien segment n'est pas connue. Les canaux du nouveau point prennent la valeur évaluée à cet endroit.
   - `RemovePoint` fait l'inverse : `(s, u / 2)` et `(s, 0,5 + u / 2)`.
   - Au bout d'une courbe ouverte, ajouter un point ne partage rien et copie les canaux du point voisin. En retirer un ramène à la nouvelle extrémité les bornes du segment supprimé.
   - Sur une courbe fermée, insérer à l'index 0 ou à `PointCount` partage le segment de jonction.
   - Ouvrir une courbe fermée ramène à `(dernier segment, 1)` les bornes du segment de jonction.
   - En Bézier, `SplitSegment` conserve la forme (de Casteljau, voisins compris). En Catmull-Rom, elle change légèrement la forme : le document le dit.

6. **Longueur d'arc par table de cordes.** 64 cordes par segment, cumul en `double`, interpolation linéaire dans une corde. La table est construite à la première demande et refaite quand la révision change ; ses tableaux sont réutilisés. Rien n'est écrit dans le fichier.
   - Tolérance visée et testée : 1e-4 en relatif, contre une référence de 4 096 cordes par segment.
   - La longueur est dans l'espace local. Avec une échelle non uniforme sur le composant, elle ne vaut pas la longueur dans le monde.

7. **Une révision, un événement, une session** (ADR-0392).
   - `Revision` augmente à chaque modification effective, et aussi à la validation et à l'annulation d'une session qui a modifié la courbe. Sans cela, un lecteur qui a construit un aperçu à la révision r ne saurait pas que l'aperçu est terminé.
   - `BeginEdit` garde une copie du contenu. `Cancel` la remet, `Commit` la jette. `Dispose` sans validation annule : un geste interrompu par une exception ne laisse pas une courbe à moitié modifiée.
   - Un geste qui revient à son point de départ puis valide signale quand même `Committed`, parce que des aperçus ont été construits. L'éditeur compare avec `ContentEquals` pour décider s'il ajoute une entrée d'historique.
   - L'événement part après la mise à jour complète de l'état. Il peut partir plusieurs fois par image : il sert à lever un drapeau, jamais à reconstruire sur place.
   - *Alternative :* deux événements, ou une révision validée distincte. Écartées : le couple `Revision` et `IsEditing` suffit à un lecteur par scrutation.

   Règle pour un consommateur, valable en jeu et dans l'éditeur (corrigée après la revue du 2026-12-23 : le lecteur retient que sa dernière construction était un aperçu, car une session fermée sans modification ne change pas la révision) :

   ```csharp
   public override void Update(float elapsedTime)
   {
       if (_spline.Revision != _builtRevision || (_builtAsPreview && !_spline.IsEditing))
       {
           _builtRevision = _spline.Revision;
           _builtAsPreview = _spline.IsEditing;
           if (_builtAsPreview) BuildPreview(_spline.Spline); else BuildAll(_spline.Spline);
       }
   }
   ```

8. **Fil d'exécution.** Une `Spline` se lit et se modifie sur le thread du jeu : ses tables sont construites à la lecture. Un calcul en tâche de fond travaille sur `Clone()`.

9. **Écriture exacte des `float`** (ADR-0391). Pour chaque valeur, l'écrivain prend le texte le plus court du `float`. S'il est relu avec les mêmes bits en passant par `double`, il est gardé ; sinon la valeur est écrite comme `double` élargi. Le fichier reste lisible, et tout lecteur JSON qui passe par `double` relit les bons bits.
   - Le lecteur vérifie que le nombre est fini après conversion en `float`.
   - *Alternative :* lire les nombres comme du texte. Écartée : elle demande un lecteur JSON à part, et les outils externes resteraient inexacts.
   - *Alternative :* corriger l'écriture commune à tous les assets. Hors périmètre (Risks).

10. **Le composant partage l'asset, il ne le copie pas.** Tous les composants d'un même asset voient la même `Spline`, donc une édition se voit partout.
    - Le composant s'abonne dans `InitializeWithWorld` et se désabonne dans `Detach`. Son abonnement suit la courbe effective quand `SplineAssetId` ou `RuntimeSpline` change.
    - Une copie du composant garde `SplineAssetId` et la référence `RuntimeSpline`, sans abonnement jusqu'à son entrée dans un monde.
    - Un asset absent ou invalide est journalisé une fois, avec l'entité et l'identifiant. Il ne lève pas, car l'identifiant peut être changé en direct dans l'Inspector.
    - Sa boîte englobe la courbe échantillonnée, et `DrawsContent` vaut `false`, comme les autres composants qui ne dessinent rien (`LightComponent.cs:98`).
    - Il ne dessine rien : la démo et l'outil d'édition tracent leurs propres lignes.

11. **`.spline` est un format du moteur pour l'aperçu de fichiers.** `AssetPreviewClassifier` l'ajoute à sa liste, sinon l'éditeur l'ouvrirait comme du texte. C'est la seule modification côté outils en dehors de l'écriture.

## Points d'appui pour les autres changements

**`add-viewport-component-handles`**

- Déplacer : `using var session = spline.BeginEdit()` au début du geste, `SetPointPosition` pendant, `Commit` au relâchement, `Cancel` sur Échap.
- Historique : `Clone()` avant et après, puis `CopyFrom` pour annuler et rétablir. Rien n'est à ajouter si `ContentEquals` est vrai.
- Insérer : `SplitSegment(segment, 0.5f)` pose le point sur la courbe ; `AddPoint` prolonge une courbe ouverte.
- Permission : la courbe n'a pas de nombre minimal de points. Avec un index valide, insérer, retirer, ouvrir et fermer sont toujours permis ; il n'y a donc pas de question « est-ce permis ? ». Un minimum éventuel est un choix de l'outil.
- Tangentes : elles ne comptent que si `Interpolation` vaut `Bezier`. La courbe ne lie pas les deux côtés d'un point : aligner l'autre tangente est un choix de l'outil.
- Play : l'instance de l'asset est bien celle de l'éditeur. Un jeu qui modifie sa courbe passe par `RuntimeSpline` (Risks).
- Coordonnées : les points sont dans l'espace local du composant ; le passage au monde est `SplineComponent.WorldMatrixWithScale`.
- Enregistrer : `EditorAssetWriterService.SaveAsset(asset.FileName, asset)`. L'éditeur doit tenir un `AssetHandle<SplineAsset>` tant que des modifications ne sont pas enregistrées, sinon un changement de monde peut les libérer.
- Relire un fichier changé sur le disque : charger une copie, puis `CopyFrom` sur l'instance partagée, plutôt que `Replace`.

**`convert-tracks-to-splines`**

- Points bruts dans `points`, repères de largeur et de route dans `markers`, dans l'ordre du fichier d'origine. Une valeur passe du XML au `float`, puis par `Spline` et l'écrivain. Recopier le texte décimal ne garantit pas les bits.
- Le solveur lit `GetPoint` et `GetMarker` et garde ses propres étapes. Il peut appeler `EvaluatePosition` sur une `Spline` de travail, ou continuer d'appeler `Vector3.CatmullRom` : les bits sont les mêmes.
- Les points d'origine ont Z vers le haut. S'ils sont gardés tels quels, une rotation de -90° autour de X sur le composant les affiche à l'endroit (`(x, y, z)` devient `(x, z, -y)`, comme `RaceTrackSpace.ConvertLegacyPoint`). Le choix appartient à ce changement-là.

## Risks / Trade-offs

- **Un script qui modifie l'asset partagé pendant le Play modifie aussi la courbe éditée** (Context). → `RuntimeSpline` et `Clone()` sont la voie documentée, dans le guide et la doc XML.
- **Un abonnement oublié à `Spline.Changed` garde l'abonné en mémoire, y compris un contexte de plugin.** → Le composant se désabonne dans `Detach`, avec un test ; le guide recommande la scrutation de `Revision`.
- **Une session jamais fermée bloque toute nouvelle session.** → `Dispose` annule ; le contrat demande `using` ou une fermeture dans la fin de geste.
- **Le reste du moteur écrit toujours ses `float` de façon non exacte dans de rares cas** (mesure du Context). → Noté dans `docs/architecture/splines.md` comme limite connue. Changer l'écriture commune toucherait tous les formats et demande son propre changement.
- **Une très longue courbe a une grande table** : 64 valeurs par segment, soit 5 696 pour 89 points. → Négligeable, et construite seulement si la longueur est demandée.
- **Une mise à jour future de MonoGame pourrait changer `Vector3.CatmullRom`.** → Un test compare à des bits figés, pas seulement à l'appel direct.
- **Fichiers partagés avec les autres changements en cours** : `AssetLoaderRegistry.cs`, `Constants.cs`, `docs/decisions/README.md` et les index de `docs/`. → Une ligne par fichier, conflits simples ; aucune API d'un autre changement n'est supposée.

## Migration Plan

Rien à migrer : aucun fichier existant n'utilise ce format. Retour arrière : annuler les commits du changement ; un monde qui contient un `SplineComponent` serait alors gardé comme composant non résolu (ADR-0119).

## Points ouverts

Aucun.
