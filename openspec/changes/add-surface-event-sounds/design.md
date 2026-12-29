# Design

## Context

Voir `proposal.md` (Why) pour le besoin. État du moteur à `main` = `503aa99ef`, vu dans le code (chemins relatifs à `CasaEngine/` sauf mention).

- **Son d'un événement (ADR-0444).** Côté runtime, `AnimationEventSound(Guid SoundAssetId, float Volume, string BoneName, bool Follow, string Group)` avec `JointIndex` et `SoundAsset` en `init` (`Framework/Animations/AnimationEventSound.cs:17-29`), porté par `AnimationEventKeyframe.Sound`. Côté fichier, `AnimationEventSoundAsset` (`Framework/Assets/Animations/AnimationClipAsset.cs:63-68`), clés `sound`, `sound_asset_id`, `volume`, `bone`, `follow`, `group` (`Framework/Assets/Animations/AnimationEventAssetJsonSerializer.cs:8-13`). Conversion et validation par clip dans `AnimationAssetDataConverter` (`:69`, `:102-110`, `:165-171`) ; recopie au reciblage par `RetargetProcessor` (`Framework/Animations/RetargetProcessor.cs:179`, `sound with { … }`).
- **Lecteur.** `AnimationEventSoundPlayer` est construit depuis les clips du runtime (`Framework/Scene/Entities/Components/AnimationEventSoundPlayer.cs:66-102`) : il collecte les sons distincts **par référence** et les groupes. `Enqueue` (`:117-140`) dédoublonne par référence et par groupe. `Flush` (`:148-187`) résout le service audio, ne joue rien sans service, entité désactivée ou politique `IsEditorPreview`, puis `Play` (`:240-282`) lit `sound.SoundAsset`, la position (os ou racine) et joue par `PlaySoundAt`. `Preload` (`:190-206`) précharge `SoundAsset` de chaque son distinct. Le composant appelle `Flush` à la fin de `Update`, `DriveAnimation` et `AdvanceAnimation` (`Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:717`, `:1207`, `:1300`) et `Enqueue` à chaque franchissement (`:1667`) ; le lecteur n'existe que si un clip porte un son (`:1593-1598`).
- **Format du sol.** `CollisionMeshTriangle` porte `SurfaceTag` (« Free surface identifier, or null ») et `Flags` (« The engine gives them no meaning ») (`Engine/Physics/CollisionMeshTriangle.cs:62-66`). Le `.collisionMesh` range les tags dans sa table de chaînes, un index u16 par triangle, `0xFFFF` = aucun (`Engine/Physics/CollisionTriangleMeshFormat.cs:16-18`, `:53`, `:199-213`). L'importeur OBJ donne aux faces le tag du dernier `usemtl` (`CasaEngine.EditorServices/Physics/ObjCollisionMeshImporter.cs:28`, `:99-121`, test `CasaEngine.Tests/EditorServices/Physics/ObjCollisionMeshImporterTests.cs:87-105`). La grille de hauteurs porte un tag par cellule (`Engine/Physics/HeightGridCollisionField.cs:162-164`).
- **Lecture du sol.** `ICollisionField.TrySampleGround(in Vector3, float maxDropDistance, out GroundSample)` (`Engine/Physics/ICollisionField.cs:95`) : O(1) et sans allocation par contrat (`:72-74`). `GroundSample.SurfaceTag` et `TriangleId` (`:55-62`). Pour le champ de triangles, seuls les plans à la hauteur du point ou en dessous, dans `maxDropDistance`, comptent, le plus proche gagne (`docs/engine/walk-mesh.md`, section du champ) : deux étages superposés donnent celui juste sous le point. Le monde porte un champ, `World.CollisionField` (`Framework/Scene/World/World.cs:120`), non sérialisé.
- **Sol du contrôleur.** `CharacterControllerComponent.LastContact` (`Framework/Scene/Entities/Components/CharacterControllerComponent.cs:161`) est une `readonly struct` (`CharacterControllerContactReport.cs:34`) dont `GroundSurfaceTag` vaut, « as of the last `Update` », le tag du coin le plus haut de l'empreinte sur le chemin de champ, et `null` sur le chemin de balayage (`CharacterControllerContactReport.cs:146-153`). Le mode marche met le tag du triangle courant (`CharacterControllerComponent.WalkMesh.cs:380`, `:493`). `SetGroundInfo` le pose (`CharacterControllerComponent.cs:750-754`).
- **Ordre dans la mise à jour du monde.** `World.Update` appelle `RuntimeSystems.Update(frameTime)` (`Framework/Scene/World/World.cs:1094`), qui appelle `CharacterMotion.Update(frameTime)` (`Framework/Scene/World/WorldRuntimeSystems.cs:210`), avant la boucle des entités qui appelle `entity.Update` (`World.cs:1119`). Lecture du code, à confirmer par un test (tâche 1.1) : le sol lu par le lecteur dans `SkinnedMeshComponent.Update` est celui que le contrôleur a calculé dans la même mise à jour du monde.
- **Physique.** `PhysicsDefinition` n'a ni matériau ni tag de surface (`Engine/Physics/PhysicsDefinition.cs:7-31`) ; le balayage du contrôleur rend un tag `null`.
- **Recherche de composant.** `Entity.GetComponent<T>()` parcourt l'arbre des composants de scène par une fonction locale statique (`Framework/Scene/Entities/Entity.cs:1071-1090`) : pas de closure. Son absence d'allocation n'est pas mesurée (tâche 2.1).
- **Éditeur.** Le document `.skeletonAnim` décrit le son d'un événement par `DescribeEventSound(AnimationEventSoundAsset)` (`CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs:353-367`). L'éditeur 2D recopie `Sound` entier (`Animation2dAssetInspectorPanel.cs:2101`, `:2185`).

### Comparaison avec les moteurs de référence

| Moteur | Ce qui couvre le besoin | Source (pages lues) |
|---|---|---|
| Unreal | Un Physical Material s'assigne à un Material (collision complexe), à la Simple Collision d'un Static Mesh, aux corps d'un Physics Asset, ou par « Phys Material Override » d'un composant ; une trace en collision simple rend le Physical Material du mesh, en collision complexe celui du Material. 62 Surface Types, nommés librement, rangés dans `DefaultEngine.ini`. La page ne donne pas d'exemple de pas. | https://dev.epicgames.com/documentation/en-us/unreal-engine/physical-materials-user-guide-for-unreal-engine, https://dev.epicgames.com/documentation/en-us/unreal-engine/physical-materials-in-unreal-engine |
| Unity | `PhysicsMaterial` : « describes how to handle colliding objects (friction, bounciness) » ; propriétés `bounciness`, `dynamicFriction`, `staticFriction`, `bounceCombine`, `frictionCombine`, aucune identité de surface ni son. Un son par sol relève d'un script du jeu. | https://docs.unity.com/en-us/engine/current/script-reference/unityengine/physicsmaterial |
| Godot | `RayCast3D` rend le collider touché (`get_collider`, « not guaranteed to be a CollisionObject3D »), la forme (`get_collider_shape`), l'index de face (`get_collision_face_index`, -1 hors `ConcavePolygonShape3D`) et le point ; aucune identité de surface : le jeu la tire du collider ou de la face. | https://docs.godotengine.org/en/stable/classes/class_raycast3d.html |

Non lu : aucune page officielle d'Unreal décrivant un AnimNotify de pas qui lit le Surface Type par trace n'a été lue ; ce montage, courant, n'est pas cité comme fait. La page des AnimNotify lue pour ADR-0444 décrit le notify « Sound » sans surface.

Lecture : les trois moteurs posent l'identité de surface sur la géométrie touchée (Unreal) ou la laissent au jeu (Unity, Godot). Dans ce moteur, la géométrie du sol porte déjà un tag (le champ), et le contrôleur le connaît sans trace : c'est l'équivalent du Surface Type, sans rayon.

## Goals / Non-Goals

**Goals**

- Un événement de clip choisit son son selon le tag de surface du sol sous l'entité, avec un son par défaut, sans code de jeu.
- Identité de surface = le `SurfaceTag` existant ; aucun nouveau format de sol.
- Aucune allocation au franchissement ni au `Flush` ; aucun fichier lu au franchissement.
- Les fichiers d'ADR-0444 et ADR-0445 se lisent, se jouent et se réécrivent à l'identique.

**Non-Goals**

- Tag de surface sur les colliders bepu, sur `PhysicsDefinition` ou sur un matériau de rendu (Q4).
- Asset partagé surface → son (Q3).
- Volume, hauteur ou os propres à une surface (Q5).
- Lecture des sons `.anim2d`, édition des événements 3D, écoute dans l'aperçu de `.skeletonAnim`.
- Signification moteur des `Flags` d'un triangle (Q1).

## Decisions

### D1. Identité de surface : le `SurfaceTag` du sol

La surface est le `SurfaceTag` texte du triangle (ou de la cellule) du champ sous l'entité. C'est déjà une donnée du format, de l'importeur OBJ et des échantillons (`CollisionMeshTriangle.cs:62-63`, `GroundSample.SurfaceTag`). Un projet qui part d'autres données (bits de drapeaux, matériaux) écrit le tag dans son convertisseur ou son importeur : ce mapping n'entre pas dans le moteur. Les `Flags` gardent l'absence de sens moteur.

Alternative écartée : un filtre moteur « bit de drapeau → tag » au chargement, comme `MarkFallbackTrianglesFromFlags` (`docs/engine/triangle-collision-field.md`). Il donnerait un sens moteur à des drapeaux libres et doublerait une identité qui existe déjà (Q1).

### D2. Format : `surfaces` dans le `sound` d'un événement

```json
"sound": {
  "sound_asset_id": "<id du pas par défaut>",
  "bone": "LeftFoot",
  "group": "feet",
  "surfaces": [
    { "surface": "wood", "sound_asset_id": "<id du pas sur bois>" },
    { "surface": "grass", "sound_asset_id": "<id du pas sur herbe>" }
  ]
}
```

- `surfaces` : tableau optionnel, non écrit s'il est vide ; ordre conservé à l'écriture.
- Une entrée : `surface` (texte non vide, requis) et `sound_asset_id` (requis, non vide). Aucune autre clé dans ce changement (Q5).
- `sound_asset_id` du `sound` reste requis et sert de son par défaut (Q2). `volume`, `bone`, `follow`, `group` s'appliquent à l'entrée choisie comme au défaut.
- Types : `AnimationEventSurfaceSoundAsset(string Surface, Guid SoundAssetId)` et une propriété `init` `Surfaces` (`IReadOnlyList`, vide par défaut) sur `AnimationEventSoundAsset` ; côté runtime, `AnimationEventSurfaceSound(string Surface, Guid SoundAssetId)` avec `SoundAsset` en `init`, et `AnimationEventSound.Surfaces` (tableau, vide par défaut). Les constructeurs positionnels ne changent pas (ADR-0444 D3).
- Partagé avec `.anim2d` : la clé est lue et réécrite, pas jouée (comme `sound`, ADR-0444).
- Dans un `.model` (`animation_events`, ADR-0445), la clé est la même : même sérialiseur.

### D3. Validation

- Erreur de format (lecture du fichier) : `surfaces` qui n'est pas un tableau, entrée qui n'est pas un objet, `surface` ou `sound_asset_id` du mauvais type ou illisible.
- Erreur du clip (création, message qui nomme le clip, l'événement et la clé, comme ADR-0444 D4) : `surface` vide ou blanc, `sound_asset_id` vide, deux entrées de même `surface` comparée sans casse.
- Valeur facultative du `sound` mal typée (`volume`, `follow`, `bone`, `group`) : valeur par défaut et avertissement qui nomme l'asset, l'événement et la clé (ADR-0500, décision de l'auteur du 2026-12-26).
- Un `.sound` d'entrée introuvable : journalisé une fois au chargement, comme le défaut (ADR-0444 D5) ; l'entrée joue alors **rien**, elle ne retombe pas sur le défaut (Q6).

### D4. Lecture de la surface au moment du son, sans rayon

Au `Flush`, pour chaque son en file qui a des `surfaces`, le lecteur prend le tag, une seule fois par `Flush` :

1. **Contrôleur.** Si l'entité a un `CharacterControllerComponent` et que `LastContact.IsGrounded` est vrai, le tag est `LastContact.GroundSurfaceTag` (peut être `null`, par exemple sur le chemin de balayage). Le contrôleur est la source de vérité de son sol (triangle courant du mode marche, coin d'empreinte du chemin de champ) : relire le champ sous la racine pourrait donner un autre triangle au bord d'une arête ou entre deux étages.
2. **Champ du monde.** Sinon, si `World.CollisionField` existe : `TrySampleGround` à la position monde de la racine de l'entité relevée d'une petite marge le long de l'axe haut, avec une distance de chute bornée (Q7). Le tag de l'échantillon trouvé est pris. Cela couvre une entité sans contrôleur (posée, menée par une cinématique ou par `DriveAnimation`).
3. **Rien.** Sinon, aucun tag.

Puis : l'entrée dont `surface` est égale au tag (sans casse, comme les groupes d'ADR-0444 D8, Q8) est jouée ; sans tag ou sans entrée correspondante, le son par défaut part.

Pourquoi pas un rayon dans la physique : les colliders bepu ne portent aucun tag (`PhysicsDefinition.cs:7-31`) ; un rayon ne trouverait rien à associer. Le champ est échantillonné en O(1) sans allocation par contrat, alors qu'un rayon physique par pas n'a pas de garantie mesurée ici. Le point lu est la racine, pas l'os du son : un pied entre deux triangles ne change pas le son d'un pas à l'autre, et la racine est ce que suivent le contrôleur et le mode marche (Q9).

Choisir au `Flush` et non à `Enqueue` garde l'ordre d'ADR-0444 D6 (son après la pose de la mise à jour) et lit le sol de cette mise à jour : le contrôleur avance avant la boucle des entités (`World.cs:1094`, `WorldRuntimeSystems.cs:210`, `World.cs:1119`), à confirmer par la tâche 1.1.

### D5. Groupes, file et sons distincts inchangés

- La file, le dédoublonnage et les groupes restent ceux de l'`AnimationEventSound` (référence, groupe) : le choix de surface se fait dans `Play`, il ne crée pas de nouvelle entrée de file.
- Le constructeur du lecteur collecte aussi les `SoundAsset` des entrées de `surfaces` pour `Preload` ; un son d'événement qui n'a que des `surfaces` nécessite toujours un défaut (D2).
- `HasSounds` reste vrai dès qu'un événement porte un `sound`.

### D6. Détention

Les `.sound` des entrées sont acquis par le `.skeletonAnim` (ou par le `SkinnedMesh` pour `animation_events`) qui les cite, et rendus avec lui, comme le défaut (ADR-0444 D5, ADR-0445). Un même `.sound` cité deux fois est acquis une fois par identifiant distinct, comme aujourd'hui pour le défaut : c'est la règle existante d'`AnimationClipLoader`, constatée à la tâche 1.3 et gardée (ADR-0545).

### D7. Allocations

- Au franchissement : aucune (inchangé, `Enqueue` ne touche pas aux surfaces).
- Au `Flush` : `GetComponent<CharacterControllerComponent>()` (parcours sans closure), lecture d'une `readonly struct`, au plus un `TrySampleGround` (contrat sans allocation), une boucle `for` sur un tableau précalculé et `string.Equals(..., OrdinalIgnoreCase)`. Mesurée par test (`AllocationWindow.Start()`, comme les tests d'ADR-0444). Si `GetComponent` alloue, le lecteur garde la référence du contrôleur, invalidée quand l'entité change de composants (décision à la tâche 2.1, sans nouvelle API publique).

### D8. Aperçu de l'éditeur

- Monde à politique `IsEditorPreview` : rien n'est joué, comme aujourd'hui (ADR-0444 D11) ; aucune lecture de sol n'est faite.
- Aperçu de cinématique avec hôte d'effets (ADR-0142, ADR-0444) : même règle que le jeu ; le monde d'aperçu a le champ et les contrôleurs qu'il a, sinon le défaut part.
- Document `.skeletonAnim` : une ligne en lecture seule par surface sous l'événement, `on <surface>` puis le nom du `.sound` (ou l'id) (décision de l'auteur du 2026-12-26 : dans le texte de l'événement, la liste était coupée à la largeur par défaut). Pas d'édition, pas d'écoute.

### D9. Compatibilité

- Un `sound` sans `surfaces` : lecture, jeu et réécriture identiques (test d'aller-retour à l'octet près sur un fichier d'ADR-0444 et un `.model` d'ADR-0445).
- Aucune exigence d'ADR-0444 ni d'ADR-0445 ne change ; ADR-0545 complète ADR-0444, ADR-0546 complète la description du tag de sol.

## Risks / Trade-offs

- **Sol d'une mise à jour antérieure.** Si un contrôleur n'est pas avancé dans la même mise à jour (pas fixe sans pas ce tour-là), `LastContact` est celui du dernier pas : au pire un pas de retard, sans effet audible attendu.
- **Chemin de balayage sans tag.** Une entité qui marche sur des colliders physiques entend toujours le défaut (Q4).
- **Tag par racine.** Un pied posé sur une autre surface que la racine prend le son de la racine (Q9).
- **Partage des clips d'un glTF (ADR-0445).** Depuis ADR-0492, chaque modèle garde ses propres clips : les `surfaces` venues d'`animation_events` ne passent plus aux autres modèles de la même géométrie.
- **Casse.** Les tags d'un OBJ gardent leur casse ; la comparaison sans casse confond `Wood` et `wood` (Q8).

## Migration Plan

Aucune migration : clé additive, valeur par défaut vide. Un projet ajoute des tags à son sol (OBJ `usemtl`, ou son convertisseur) et des `surfaces` à ses événements.

## Open Questions

Chaque question porte une recommandation. **Réponse de l'auteur du 2026-12-23** : « recommandations OK, plan sons par surface approuvé et lancé » : les onze recommandations sont retenues telles quelles (Q1 à Q11), et ce changement est approuvé et lancé.

1. **Q1. Bits de drapeaux.** Le moteur doit-il savoir convertir un bit des `Flags` d'un triangle en tag (filtre au chargement), ou le convertisseur du projet écrit-il le tag ? *Recommandation :* le convertisseur écrit le `SurfaceTag` ; le moteur ne donne pas de sens aux `Flags` (D1).
2. **Q2. Défaut requis.** Le `sound_asset_id` du `sound` reste-t-il requis quand `surfaces` est présent, ou peut-on déclarer « silence hors des surfaces listées » ? *Recommandation :* requis, comme ADR-0444 ; un silence voulu se fait par un `.sound` muet ou en ne mettant pas de `sound`.
3. **Q3. Table partagée.** Les entrées vivent-elles dans chaque événement (ce changement) ou dans un asset partagé surface → son cité par les événements (équivalent d'une table de données de pas) ? *Recommandation :* dans l'événement pour ce changement ; un asset partagé est un changement suivant si la répétition gêne.
4. **Q4. Colliders physiques.** Faut-il, dans ce changement, un tag de surface sur `PhysicsDefinition` et dans le balayage du contrôleur, comme le Physical Material d'Unreal ? *Recommandation :* non ; hors périmètre, documenté dans ADR-0546 comme suite.
5. **Q5. Réglages par surface.** Une entrée peut-elle surcharger `volume` (ou d'autres clés) ? *Recommandation :* non ; la variété passe par le `.sound` de l'entrée (variantes, plages), comme ADR-0444 D1.
6. **Q6. Son d'entrée non chargé.** Une entrée dont le `.sound` n'a pas pu être chargé joue-t-elle le défaut ou rien ? *Recommandation :* rien, journalisé une fois au chargement, comme un défaut non chargé (ADR-0444 D11) : pas de son trompeur.
7. **Q7. Échantillon du champ.** Marge au-dessus de la racine et distance de chute de l'échantillon pour une entité sans contrôleur : constantes du moteur (par exemple la marge d'acquisition du mode marche, `AcquireProbeMargin = 1e-3`, `CharacterControllerComponent.WalkMesh.cs:46`, et une chute fixe), ou réglage par composant ? *Recommandation :* constantes internes documentées (marge 1e-3, chute 0,5 unité du monde), sans nouvelle API ; un réglage viendra si un cas le demande.
8. **Q8. Casse.** Comparer `surface` et le tag sans casse ? *Recommandation :* sans casse, comme les groupes d'ADR-0444 ; deux entrées qui ne diffèrent que par la casse sont refusées (D3).
9. **Q9. Point lu.** La surface est-elle lue sous la racine de l'entité ou sous l'os du son ? *Recommandation :* sous la racine (D4) ; lire sous l'os demanderait un échantillon par son et contredirait le triangle courant du contrôleur.
10. **Q10. Échantillon même avec contrôleur non au sol.** Un contrôleur qui n'est pas au sol (saut) : défaut, ou échantillon du champ ? *Recommandation :* défaut ; le contrôleur dit qu'il n'y a pas de sol sous lui.
11. **Q11. Sample.** Ajouter le sol à deux tags et deux soldats dans `Projects/SkinnedAnimationSample` (qui a déjà les pas de `Soldier_Walk`), plutôt que dans `Projects/WalkMeshSample` (personnages en sprites) ? *Recommandation :* `SkinnedAnimationSample`, soldats posés sans contrôleur sur deux zones (chemin du champ) ; le chemin du contrôleur est couvert par les tests.
