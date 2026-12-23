# Revue du système S27 — Utilitaires du socle

- Date : 2026-12-23
- Commit lu : `b196e18da`
- Objet : audit de revue du système S27, Utilitaires du socle, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 5.1). Revue limitée aux imitations du matériel PSX et aux doublons : ce système ne reçoit pas de guide.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S27 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Revue limitée (tâche 5.1) : seules les imitations PSX et les doublons sont cherchés. Le périmètre de la fiche S27 compte 63 fichiers `.cs` (décompte `fd -e cs` sur les douze dossiers de la ligne « Périmètre »). `Core/Logging/` (S01) et `Core/Serialization/` (S09, `retrodoc-audit-systems.md:37`) sont hors périmètre.

**Recherche PSX sur tout le périmètre** : `rg -n -i "psx|playstation|decomp|original (game|engine)|fixed.?point|4096|16\.16|4\.12|20\.12|alundra|frame|0x1000|>> ?12|<< ?12|>> ?16|sintable|sin_table|lookup"`, puis `rg -n ">>|<<|\bshort\b|\bushort\b|0x[0-9A-Fa-f]+|\bsbyte\b|Sin\(|Cos\(|tick|Tick"` sur les 63 fichiers.

**Lu en entier** :
- `CasaEngine/Core/Time/FrameTime.cs` (53), `Core/Time/GameTimeHelper.cs` (25)
- `CasaEngine/Core/Randomization/RandomExtension.cs` (88)
- `CasaEngine/Core/Math/Extensions/MathUtils.cs` (27), `Geometry3D.cs` (224), `QuaternionExtension.cs` (50), `MatrixExtensions.cs` (129)
- `CasaEngine/Core/Math/Geometry/RayHelper.cs` (39)
- `CasaEngine/Core/Text/NumericFormatExtensions.cs` (47)
- `CasaEngine/Core/Collections/IPriorityQueue.cs` (28), `UniquePriorityQueue.cs` (59)
- `CasaEngine/Core/Design/EventArgs.cs` (36)
- `CasaEngine/Engine/Geometry/Box.cs` (82), `Shape3d.cs` (20), `Shape3dType.cs` (10), `ShapeLoader.cs` (44)
- `CasaEngine/Engine/Primitives/2D/LinePrimitive.cs` (9)
- Hors périmètre, comme preuve d'usage : `GizmoTool/GizmoRay.cs` (41) ; `MGUI/MGUI.Shared/Helpers/EventArgs.cs` (34).

**Lu en partie** :
- `Core/Collections/PriorityQueue.cs` (374) : lignes 1-60 et 355-374. `IndexedPriorityQueue.cs` (308) : lignes 1-40, plus les signatures `Enqueue` (90), `Dequeue` (109), `ChangePriority` (181).
- `Core/Packing/SimpleRectanglePacker.cs` (94) : 1-40 ; `ArevaloRectanglePacker.cs` (416) : 20-64 ; `CygonRectanglePacker.cs` (311) : 22-44 ; `RectanglePacker.cs` (80) : signatures `Pack` (49) et `TryPack` (64).
- `Core/Math/Geometry/LineHelper.cs` (252) : lignes 30-145, et les signatures et délégations des lignes 190-252.
- `Core/Math/Size.cs` (58) : 1-20 ; `Size2F.cs` (64) : 1-15.
- `Core/Inspection/InspectorRangeAttribute.cs` (31) : 1-12.
- `Engine/Geometry/Cone.cs` (71) : 1-30.
- `Engine/Primitives/3D/BoxPrimitive.cs` (80) : 1-40 ; `GeometricPrimitive.cs` (83) : 1-36 ; `ConePrimitive.cs`, `CapsulePrimitive.cs`, `SpherePrimitive.cs` : les lignes de boucle et d'angle seulement (sortie de `rg`).
- `Engine/Primitives/2D/Primitive2D.cs` (185) : lignes 1-40 et les signatures publiques et protégées.
- Signatures publiques seulement (`rg "public static"`) : `Geometry2D.cs`, `BoundingBoxHelper.cs`, `BoundingSphereExtensions.cs`.

**Non lus, sauf par la recherche PSX** : `DensePool.cs`, `RectangleF.cs`, `DualQuaternion.cs`, `LocalTransform.cs`, `OutOfSpaceException.cs`, la famille `Shape2d` (7 fichiers), `Sphere.cs`, `Capsule.cs`, `Cylinder.cs`, `Shape3dCompound.cs`, `TorusPrimitive.cs`, `TeapotPrimitive.cs`, `BezierPrimitive.cs`, `PlanePrimitive.cs`, `CylinderPrimitive.cs`, `PrimitiveEffectParameterNames.cs`, `InspectorStepAttribute.cs`, `InspectorAdvancedAttribute.cs`, `Framework/Common/ObjectBase.cs`, `Framework/Debug/OctreeVisualizer.cs`.

## 1. Défauts de code

Revue limitée (tâche 5.1) : les défauts de code de ce système ne sont pas recherchés.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. Aucun des 63 fichiers ne nomme la PSX, la PlayStation, un jeu d'origine, le moteur d'origine ou la décompilation (les deux recherches `rg` de « Périmètre lu »). Les seuls résultats sur `decomp` sont les faux positifs de la fiche : `LineHelper.cs:34` (« From Eric Jordan's convex decomposition library »), `LineHelper.cs:89` (« From Mark Bayazit's convex decomposition algorithm ») et `MatrixExtensions.cs:11` (`DecomposeYawPitchRoll`, d'après « 'Euler Angle Formulas' by David Eberly », ligne 13). La mention « Original code by Javier Arevalo » (`ArevaloRectanglePacker.cs:23`) désigne l'auteur de l'algorithme d'empaquetage, pas un jeu.

### 2.2 Hypothèses, à confirmer par l'auteur

Aucune relevée à la lecture. Ce qui a été cherché :
- Virgule fixe, angles sur 4096 unités, tables de sinus : aucun décalage de bits ni constante hexadécimale dans le périmètre. Les angles des primitives viennent de `Math.Sin` et `Math.Cos` sur des radians en flottant (`GeometricPrimitive.cs:30-32`, `SpherePrimitive.cs:31-41`, `CapsulePrimitive.cs:53-63`, `ConePrimitive.cs:54-56`). Les seuls `ushort` sont les indices de `Primitive2D` (`Primitive2D.cs:9, 77-82`), c'est-à-dire des indices de tampon GPU.
- Générateur aléatoire copié d'un jeu : `RandomExtension` enveloppe `System.Random`, avec la graine `Environment.TickCount` (`RandomExtension.cs:9`) et `random.Next()` / `NextDouble()` (lignes 38, 41).
- Temps compté en frames : `FrameTime` donne le temps écoulé en secondes, `GameTime.ElapsedGameTime.Ticks / TimeSpan.TicksPerSecond` (`GameTimeHelper.cs:19`), multiplié par `timeScale` (`FrameTime.cs:47`). `FrameIndex` (ligne 33) est un compteur qui est transmis, pas une durée. Son seul usage relevé (les coroutines « au frame suivant ») est déjà traité ailleurs : `retrodoc-review-scripting-and-coroutines.md:182` et `retrodoc-review-application-and-game-loop.md:284`.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — `PriorityQueue<T>` et `UniquePriorityQueue<T>` du dépôt, et `System.Collections.Generic.PriorityQueue<TElement, TPriority>`
- Fichiers et symboles : A = `CasaEngine/Core/Collections/PriorityQueue.cs:13` (`PriorityQueue<T> : IPriorityQueue<T>`) et `UniquePriorityQueue.cs:15` (sa sous-classe) ; B = la file de .NET.
- Preuve : le code lui-même désigne la file de .NET comme remplaçante, avec `[Obsolete("Use System.Collections.Generic.PriorityQueue<TElement, TPriority> for regular priority queues. Use IndexedPriorityQueue<T> only when priorities must be mutable.")]` (`PriorityQueue.cs:12`), `IPriorityQueue.cs:7` et `UniquePriorityQueue.cs:14`. `PriorityQueue.Clone` fait `throw new NotImplementedException();` (`PriorityQueue.cs:370-372`).
- Ce qu'ils font en commun : un tas binaire ordonné par un comparateur. A est « based in the great PriorityQueue implementation from BenDi at CodeProject » (`PriorityQueue.cs:7-8`).
- Qui appelle chacun (`rg` sur les `.cs` hors `bin/` et `obj/`) :
  - A : aucun appelant de production. Seul `CasaEngine.Tests/Core/Collections/CollectionBehaviorTests.cs:64, 81` crée une `UniquePriorityQueue<Message>`. `rg "IPriorityQueue<"` ne trouve que la déclaration de `PriorityQueue.cs:13`.
  - B : `GridPathfinder2D.cs:55` (`var open = new PriorityQueue<int, float>();`).
- Déjà cité : `retrodoc-review-ai-decision.md:309-313` (C1, `UniquePriorityQueue<Message>` avec `MessageComparer`).
- Systèmes qui en dépendent : aucun pour A en dehors des tests ; S25 pour B.
- Piste : A est mort et déjà marqué obsolète. Le supprimer demande seulement de réécrire le test.

### X2 — Trois empaqueteurs de rectangles sur un même contrat, sans appelant de production
- Fichiers et symboles : `ArevaloRectanglePacker.TryPack` (`ArevaloRectanglePacker.cs:117`), `CygonRectanglePacker.TryPack` (`CygonRectanglePacker.cs:85`), `SimpleRectanglePacker.TryPack` (`SimpleRectanglePacker.cs:43`). Les trois redéfinissent `public abstract bool TryPack(` (`RectanglePacker.cs:64`).
- Preuve : `public class ArevaloRectanglePacker : RectanglePacker` (65), `public class CygonRectanglePacker : RectanglePacker` (44), `public class SimpleRectanglePacker : RectanglePacker` (28). Les quatre fichiers portent l'en-tête « Nuclex Framework » (ligne 2). Simple est « Simplified packer for rectangles which don't vary greatly in size » (`SimpleRectanglePacker.cs:21`) ; Cygon place chaque rectangle « as low as possible » grâce à une silhouette (`CygonRectanglePacker.cs:30-38`).
- Ce qu'ils font en commun : placer des rectangles dans une zone fixe. Ce sont trois algorithmes d'une même bibliothèque, avec des compromis différents.
- Qui appelle chacun (`rg "ArevaloRectanglePacker|CygonRectanglePacker|SimpleRectanglePacker|Core\.Packing"`) : seulement `CasaEngine.Tests/Packing/*RectanglePackerTests.cs` (lignes 11 à 36 de chacun) et `RectanglePackerTestBase.cs`. Rien dans `CasaEngine/`, l'éditeur, `CasaEngine.EditorServices/` ni `Projects/`. `rg -i "shelf|skyline|maxrects|guillotine|binpack|AtlasPack|PackRect"` ne trouve pas d'autre empaqueteur dans le dépôt.
- Systèmes qui en dépendent : aucun en dehors des tests.
- Piste : soit en garder un seul pour un futur atlas, soit supprimer le dossier. C'est un choix de l'auteur (le dossier `Licences/` n'a pas été ouvert, voir « Limites de lecture »).

### X3 — Lancer de rayon depuis l'écran : `RayHelper` et `GizmoRay`, deux copies ligne à ligne
- Fichiers et symboles : A = `CasaEngine/Core/Math/Geometry/RayHelper.CalculateRayFromScreenCoordinate` (`RayHelper.cs:18-39`) ; B = `GizmoTool/GizmoRay.FromScreen` (`GizmoRay.cs:19-40`).
- Preuve : les corps sont identiques, de `float clipX = (pos.X - viewport.X) / viewport.Width * 2f - 1f;` (A:20, B:21) à `UnprojectToViewSpace(clipX, clipY, 0.5f, in inverseProjection)` (A:25, B:26) et `UnprojectToViewSpace` (A:35-39, B:36-40). B le dit lui-même : « as CasaEngine's `RayHelper.CalculateRayFromScreenCoordinate` computes it (GizmoTool does not reference CasaEngine) » (`GizmoRay.cs:7-8`). Le `.csproj` de `GizmoTool` ne déclare que deux `PackageReference` et aucune `ProjectReference` (`rg`).
- Qui appelle chacun (`rg`) : A, `ViewManager.cs:307` (`ViewToWorldRay`) et `InfiniteFarPlaneTests.cs:94-131` ; B, `Gizmo.cs:1275` et `GizmoRayTests.cs:49, 65`.
- Déjà cité : le défaut du décalage de viewport dans A, `retrodoc-review-cameras-and-views.md:171-173`. Il est recopié dans B (`GizmoRay.cs:21-22`).
- Systèmes qui en dépendent : S03 (A) ; S29 (B).
- Piste : la copie est voulue (frontière de projet). Toute correction de A doit être reportée dans B ; les deux tests en gardent l'équivalence.

### X4 — Deux extractions d'angles d'Euler : `QuaternionExtension.GetYawPitchRoll` et `MatrixExtensions.DecomposeYawPitchRoll`
- Fichiers et symboles : A = `QuaternionExtension.cs:7-50` ; B = `MatrixExtensions.cs:11-44`.
- Preuve :
  - A transforme `Vector3.Forward` et `Vector3.Up` par le quaternion, appelle `Geometry3D.AngleTo(new Vector3(), forward)` (ligne 13), traite trois cas particuliers (lignes 31-47) et rend `new Vector3(rotationaxes.Y, rotationaxes.X, rotationaxes.Z)` (49).
  - B lit les termes de la matrice : `pitch = MathF.Asin(-matrix.M32); yaw = MathF.Atan2(matrix.M31, matrix.M33); roll = MathF.Atan2(matrix.M12, matrix.M22);` (40-42), « Factor as Ry Rx Rz » (14).
- Ce qu'ils font en commun : rendre lacet, tangage et roulis d'une rotation, par deux méthodes différentes.
- Qui appelle chacun : A, `TransformComponentEditor.cs:54` (`SceneComponent.LocalTransform.Orientation.GetYawPitchRoll()`). B, aucun appelant : `rg "DecomposeYawPitchRoll"` et Serena `find_referencing_symbols` rendent un résultat vide.
- Déjà cité : `retrodoc-review-world-editing.md:320-326` (C1, deux conversions d'Euler dans l'Inspector) ; le commentaire `TransformComponentEditor.cs:55` (« GetYawPitchRoll does not read the identity back as zero (O13) »).
- Systèmes qui en dépendent : S29 par A ; aucun par B.
- Piste : B est la formule fermée réciproque de `Quaternion.CreateFromYawPitchRoll` (ordre Ry Rx Rz). Il pourrait remplacer A pour corriger O13. Cela reste à vérifier par un test d'aller-retour.

### X5 — Rotation entre deux vecteurs : `GetQuaternionBetweenVectors` / `GetRotationMatrixBetweenVectors` et `TryGetRotationBetween`
- Fichiers et symboles : `Geometry3D.GetRotationMatrixBetweenVectors` (51, 64), `Geometry3D.GetQuaternionBetweenVectors` (75, 87) et `Geometry3D.TryGetRotationBetween` (92-133), dans le même fichier.
- Preuve :
  - Les deux premières calculent l'axe `Vector3.Cross(vec1, vec2)` sans le normaliser, puis `CreateFromAxisAngle(axis, GetAngleBetweenVectors(axis, vec1, vec2))` (lignes 53-54, 66, 77-78, 89). L'angle vient de `MathF.Acos(Vector3.Dot(vec1, vec2))`, sans normalisation ni bornage (42).
  - La troisième normalise les deux vecteurs, borne le produit scalaire (`MathHelper.Clamp(..., -1f, 1f)`, 108) et traite les vecteurs colinéaires et opposés (110-126).
- Ce qu'ils font en commun : la rotation qui amène un vecteur sur un autre.
- Qui appelle chacun : aucun appelant hors de `Geometry3D.cs` pour les trois (`rg "GetQuaternionBetweenVectors|GetRotationMatrixBetweenVectors|TryGetRotationBetween"`, où ne sortent que les lignes 51-92 du fichier).
- Systèmes qui en dépendent : aucun relevé.
- Piste : seule la troisième est robuste ; les deux premières (héritées, d'après le commentaire « road sign generation », ligne 25) pourraient disparaître.

### X6 — `MathUtils.NearEqual` et `MathUtils.WithinEpsilon`
- Fichiers et symboles : `MathUtils.cs:15-16` et `MathUtils.cs:23-27`.
- Preuve : `=> MathF.Abs(a - b) <= epsilon;` contre `float num = a - b; return ((-epsilon <= num) && (num <= epsilon));`. C'est le même prédicat ; seul `NearEqual` a une valeur par défaut, `Epsilon`.
- Qui appelle chacun (`rg "WithinEpsilon|NearEqual\("`) : `NearEqual` dans `RectangleF.cs:193-196`, `LineHelper.cs:101` et `QuaternionExtension.cs:14, 19` ; `WithinEpsilon` n'a aucun appelant.
- Systèmes qui en dépendent : S27 seulement.
- Piste : `WithinEpsilon` est redondant.

### X7 — `LineHelper` : trois intersections de segments 2D, et une classe sans appelant
- Fichiers et symboles : `LineHelper.LineIntersect2` (`LineHelper.cs:39`, d'Eric Jordan, ligne 34), `LineHelper.LineIntersect(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2)` (90, de Mark Bayazit, ligne 89), et `LineHelper.LineIntersect(ref ..., bool firstIsSegment, bool secondIsSegment, out Vector2 point)` (126). Les surcharges des lignes 195, 210 et 225 délèguent à cette dernière.
- Preuve :
  - `LineIntersect2` : sortie rapide par boîtes englobantes, puis `ua`, `ub`, `denom` (lignes 58-83).
  - Bayazit : `a1 * b2 - a2 * b1` avec `MathUtils.NearEqual(det, 0)` (lignes 93-101).
  - La troisième : `float denom = (a * b) - (c * d);` avec un test de parallélisme par `MathUtils.Epsilon` (lignes 139-142).
- Ce qu'ils font en commun : le point d'intersection de deux droites ou segments.
- Qui appelle chacun : `rg -w "LineHelper"` sur les `.cs` ne trouve que la déclaration (`LineHelper.cs:5`). Hors du fichier, aucune des méthodes n'a d'appelant ; dans le fichier, seule `LineSegmentVerticesIntersect` (238) appelle la troisième variante.
- Systèmes qui en dépendent : aucun relevé.
- Piste : code de décomposition convexe importé et inutilisé. Il peut être retiré ou ramené à une seule variante.

### 3.2 Candidats

### C1 — Familles `EventArgs<...>` homonymes : `CasaEngine.Core.Design` et `MGUI.Shared.Helpers`
- Fichiers et symboles : A = `CasaEngine/Core/Design/EventArgs.cs:3, 13, 25` (`EventArgs<T>`, `<T, TU>`, `<T, TU, TV>`, propriétés `Value`, `Value2`, `Value3`) ; B = `MGUI/MGUI.Shared/Helpers/EventArgs.cs:9, 23` (`EventArgs<TObject, TProperty>` et `EventArgs<TProperty>`, propriétés `PreviousValue` et `NewValue`).
- Preuve : les deux familles dérivent de `EventArgs` et portent le même nom générique. Un même fichier de l'éditeur emploie les deux : `ContentBrowserPanel.cs:712` qualifie `MGUI.Shared.Helpers.EventArgs<string>`, tandis que `ContentBrowserPanel.cs:1531` emploie `EventArgs<AssetInfo, string>` de A, via `using CasaEngine.Core.Design;` (ligne 7).
- Ce qu'ils font en commun : transporter des valeurs dans un événement. Le sens diffère : A porte des valeurs libres, B un « avant / après ».
- Qui appelle chacun : A, seulement `EditorAssetCatalogService.cs:13, 68, 75` (la forme à deux paramètres) et `ContentBrowserPanel.cs:1531`. `rg -l "using CasaEngine\.Core\.Design|Core\.Design\.EventArgs"` ne trouve que ces deux fichiers ; les formes à un et trois paramètres n'ont aucun appelant relevé. B, de nombreux gestionnaires de l'éditeur (par exemple `GameEditor.cs:8247`, `EntitiesPanel.cs:254`).
- Systèmes qui en dépendent : S09 ou S31 (renommage d'asset) pour A ; l'UI de l'éditeur pour B.
- Piste : l'homonymie oblige à qualifier les noms. A pourrait se réduire à un type nommé pour son seul usage (`AssetRenamed`).

### C2 — `Primitive2D` / `LinePrimitive` et `Line2dRenderer`
- Fichiers et symboles : A = `CasaEngine/Engine/Primitives/2D/Primitive2D.cs:6` (abstraite, `Draw(Effect)` ligne 122, `Draw(Matrix world, Matrix view, Matrix projection, Color color)` ligne 150) et `LinePrimitive.cs:5` ; B = `CasaEngine/Framework/Rendering/Draw2D/Line2DRenderer.cs:6` (`Line2dRenderer`).
- Preuve : le constructeur de `LinePrimitive` est vide (`public LinePrimitive(GraphicsDevice graphicsDevice_) { }`, `LinePrimitive.cs:7-9`) : il n'ajoute aucun sommet. Serena `find_referencing_symbols` sur `Primitive2D` ne rend que `LinePrimitive` ; `rg "\bPrimitive2D\b|\bLinePrimitive\b|PrimitiveEffectParameterNames"` hors du dossier ne trouve rien.
- Qui appelle chacun : A, personne ; B, `Renderer2DComponent.cs:71` (`private readonly Line2dRenderer _line2dRenderer = new();`).
- Systèmes qui en dépendent : aucun pour A ; S15 pour B.
- Faits manquants : le corps de `Line2dRenderer` n'est pas lu. Le doublon de rôle (dessiner des lignes 2D) se déduit des noms et reste à confirmer.
- Piste : A est un reste inachevé, candidat à la suppression.

### C3 — `Geometry3D.PerspectiveTransform` et `RayHelper.UnprojectToViewSpace`
- Fichiers et symboles : `Geometry3D.cs:211-224` et `RayHelper.cs:35-39`.
- Preuve : A calcule `w = position.X * matrix.M14 + ... + matrix.M44`, puis `x * winv`, et ainsi de suite ; B fait `Vector4.Transform(new Vector4(clipX, clipY, clipZ, 1f), inverseProjection)` puis `/ point.W`. Les deux font la même transformation homogène suivie de la division perspective.
- Qui appelle chacun : A, aucun appelant (`rg "PerspectiveTransform"` ne sort que la déclaration) ; B, privé, appelé par `CalculateRayFromScreenCoordinate` (`RayHelper.cs:24-25`).
- Systèmes qui en dépendent : S03 pour B.
- Piste : A est mort. C'est le seul recouvrement entre `Geometry3D` et `RayHelper` (voir point 4.4).

## 4. Réponses aux points de la fiche S27

1. **Doublon candidat « trois files de priorité »** : confirmé en partie, voir X1.
   - `PriorityQueue<T>` et `UniquePriorityQueue<T>` doublent la file de .NET, ce que disent leurs propres `[Obsolete]`. Ils n'ont aucun appelant de production : `rg` trouve seulement les tests `CollectionBehaviorTests.cs:64, 81`.
   - `IndexedPriorityQueue<T>` est écarté comme doublon : ses priorités sont modifiables (`ChangePriority`, `IndexedPriorityQueue.cs:181`), ce que la file de .NET n'offre pas. Les messages `[Obsolete]` le désignent comme l'outil à garder pour ce besoin. Ses appelants sont `AStarSearch.cs:21, 105` et `DijkstraSearch.cs:17, 99` (`rg`), déjà relevés par `retrodoc-review-ai-navigation.md:391-396, 492`.
2. **Doublon candidat « trois empaqueteurs »** : confirmé, voir X2. Les trois n'ont que les tests de `CasaEngine.Tests/Packing/` comme appelants (`rg`).
3. **Doublon candidat `Box` / `BoxPrimitive`, et de même `Sphere`, `Capsule`, `Cylinder`, `Cone`** : écarté. Le rôle est différent.
   - `Engine/Geometry/*` est la description de données d'une forme de collision : `Shape3d : ObjectBase` avec `Type` et `BoundingBox` (`Shape3d.cs:5-9`), chargée depuis le JSON (`ShapeLoader.LoadShape3d`, `ShapeLoader.cs:27-44` ; `Box.Load`, `Box.cs:73-81`). Elle est consommée par la physique : `ColliderFixture(Shape3d shape)` (`ColliderFixture.cs:18, 32, 60`) et `BepuShapeCache.cs:7-10, 65-68`. Elle est écrite par `EditorEntityJsonSerializer.SaveShape3d` (ligne 183).
   - `Engine/Primitives/3D/*` génère des maillages (`GeometricPrimitive` remplit `List<VertexPositionNormalTexture> Vertices` et `List<uint> Indices`, `GeometricPrimitive.cs:8-9`). Ils sont consommés par `StaticModel.CreateFromPrimitive` (`StaticModel.cs:38`), `ArrowComponent.cs:23-24`, `MaterialPreviewViewport.cs:7` et une trentaine de démos (`rg -l`).
   - `Collision3dBasicDemo.cs` emploie les deux côte à côte : `StaticModel.CreateFromPrimitive(new BoxPrimitive(50, 1, 50))` (85) pour le dessin, `new ColliderFixture(new Box())` (96) pour la collision.
   - Constat annexe : `Engine/Geometry/Cone` n'a aucun consommateur. Il est absent de `ShapeLoader.LoadShape3d` (`ShapeLoader.cs:31-39`, où seuls `Compound`, `Box`, `Capsule`, `Cylinder` et `Sphere` sont traités, alors que `Shape3dType.Cone` existe, `Shape3dType.cs:10`), de `SaveShape3d` et de `BepuShapeCache`. Par `rg`, seule sa propre déclaration l'instancie (`Cone.cs:17, 23`).
4. **Doublon candidat `Geometry3D` / `RayHelper`** : écarté pour l'essentiel. `Geometry3D` ne contient aucun calcul de rayon : il traite des angles, des rotations entre vecteurs, des distances, `Truncate` et `PerspectiveTransform` (signatures, `Geometry3D.cs:7-211`). Le seul recouvrement est la division perspective, voir C3. Le vrai doublon de `RayHelper` est `GizmoRay`, voir X3.
5. **Marqueurs « Fonctionnalité partielle »** :
   - `PriorityQueue.cs:372` : le `NotImplementedException` est dans `public object Clone()` (`PriorityQueue.cs:370-372`), exigé par `ICloneable` dans `IPriorityQueue<T>` (`IPriorityQueue.cs:8`). Il est sans effet tant que la classe n'a pas d'appelant (X1).
   - Les trois `[Obsolete]` : confirmés (`IPriorityQueue.cs:7`, `PriorityQueue.cs:12`, `UniquePriorityQueue.cs:14`).
6. **Mentions PSX établies (« rien »)** : confirmé. Les faux positifs `LineHelper.cs` et `MatrixExtensions.cs` sont confirmés comme faux positifs, avec en plus `LineHelper.cs:89` et `ArevaloRectanglePacker.cs:23` (« Original code »), qui ne désignent pas un jeu. Voir 2.1.
7. **Soupçons d'imitation PSX (« rien »)** : confirmé après une recherche dédiée (virgule fixe, 4096, tables de sinus, générateur aléatoire, temps en frames). Voir 2.2.
8. **Limite « `EventArgs<T>` masque `System.EventArgs` »** : confirmé, et précisé par C1. L'homonymie existe aussi avec `MGUI.Shared.Helpers.EventArgs<...>`, d'où les noms qualifiés dans `ContentBrowserPanel.cs:712`.
9. **Limite « origine et licence de `Core/Packing` »** : l'en-tête « Nuclex Framework ... IBM Common Public License » est confirmé (`SimpleRectanglePacker.cs:1-17`) ; le même en-tête ouvre les cinq fichiers (ligne 2, `rg`). Le dossier `Licences/` n'est pas ouvert, la question reste ouverte.

## 5. Rattachements (P21)

- `CasaEngine/Engine/Geometry/` (formes `Shape2d` et `Shape3d`) : son seul consommateur de production est la physique et la collision (`ColliderFixture.cs:18`, `BepuShapeCache.cs:7-10`, `SimulationSpacePolicy.cs`, `PhysicsQueryShape.cs`, d'après `rg -l`). Il irait mieux dans S05.
- `CasaEngine/Engine/Primitives/3D/` : consommé par `StaticModel.CreateFromPrimitive` (`StaticModel.cs:38`). Il irait mieux dans S13 ou S10.
- `CasaEngine/Framework/Debug/OctreeVisualizer.cs` : son seul appelant est `OctreeWorldSpatialIndex.cs:65` (`rg`). Il irait mieux dans S02, avec l'index spatial du monde. La fiche note que E1 le range aussi dans les caméras.
- `GizmoRay` (S29) : c'est une copie volontaire de `RayHelper` (X3) ; rien à déplacer, la frontière de projet l'impose.

## 6. Limites de lecture

- Revue limitée : partie 1 non faite. Défauts bloquants évidents vus en lisant, sans entrée D :
  - `RandomExtension.Choose` (`RandomExtension.cs:20-35`) : il appelle `NextInt32(0, values.Length)`, qui inclut la borne haute (`% (max - min + 1)`, ligne 41). L'index peut donc valoir `values.Length`, ce qui lève une `IndexOutOfRangeException`. `rg "\.Choose\("` ne trouve aucun appelant dans CasaEngine (seulement `MGMessageBox.Choose` de MGUI, sans rapport) : le défaut est latent.
  - `Cone.BoundingBox` (`Cone.cs:14-15`) : `new Vector3(Radius, 0, Radius), new Vector3(Radius, Length, Radius)` donne une boîte d'épaisseur nulle en X et en Z (le minimum devrait être `-Radius`). Le résultat est faux, mais `Cone` n'a aucun consommateur (point 4.3).
- `Line2dRenderer` n'est pas lu (C2 reste candidat).
- `DensePool` : non lu. `rg -l "DensePool"` ne trouve que sa déclaration et deux fichiers de test. C'est un constat d'absence d'appelant de production, pas un doublon.
- Non lus : `DualQuaternion`, `LocalTransform`, `RectangleF`, la famille `Shape2d`, `BoundingBoxHelper` et `BoundingSphereExtensions` au-delà de leurs signatures, `ObjectBase`, `OctreeVisualizer`, les primitives `Torus`, `Teapot`, `Bezier`, `Plane` et `Cylinder`. Ils n'ont été parcourus que par les motifs PSX. `LocalTransform` (classe, scène) et `BoneTransform` (`record struct`, `Framework/Animations/BoneTransform.cs:5`) portent tous deux translation, rotation et échelle ; ils ne sont pas comparés.
- Les absences d'appelant reposent sur `rg` sur les `.cs` hors `bin/` et `obj/`, plus Serena pour `DecomposeYawPitchRoll` et `Primitive2D`. La réflexion ou un appel depuis un script de projet non compilé n'est pas exclu.
- `Licences/` à la racine n'est pas ouvert.

## 7. Décompte

- D : non recherchés (revue limitée)
- P : 0
- H : 0
- X : 7 (X1 à X7)
- C : 3 (C1 à C3)
