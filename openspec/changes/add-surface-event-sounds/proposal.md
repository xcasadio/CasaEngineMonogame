# Proposal

## Why

Besoin générique venu d'un projet consommateur (ADR-0448) : un personnage qui marche doit faire entendre un pas différent selon le sol sous lui (bois, pierre, herbe), sans code de jeu. Les moteurs modernes le font par une identité de surface portée par la géométrie du sol, que l'événement de pas consulte au moment où il est franchi : Physical Material et Surface Type dans Unreal, et dans Unity ou Godot un système de pas écrit par le jeu qui lit le collider touché (voir `design.md`, comparaison). Depuis ADR-0444 et ADR-0445, un événement de clip joue un seul `.sound`, quel que soit le sol.

Faits vérifiés à `main` = `503aa99ef` (chemins relatifs à `CasaEngine/` sauf mention) :

- Un événement porte au plus un son : `AnimationEventSound(SoundAssetId, Volume, BoneName, Follow, Group)` (`Framework/Animations/AnimationEventSound.cs:17-29`), écrit sous la clé `sound` (`Framework/Assets/Animations/AnimationEventAssetJsonSerializer.cs:8-13`) et joué par `AnimationEventSoundPlayer.Play` (`Framework/Scene/Entities/Components/AnimationEventSoundPlayer.cs:240-282`) après le rafraîchissement de la pose (`Flush`, `:148-187`).
- Le sol a déjà une identité de surface : chaque triangle d'un `.collisionMesh` porte un `SurfaceTag` texte libre, à côté de `Flags` auxquels le moteur ne donne aucun sens (`Engine/Physics/CollisionMeshTriangle.cs:62-66`, table de chaînes du format : `Engine/Physics/CollisionTriangleMeshFormat.cs:16-18`). L'importeur OBJ le remplit depuis `usemtl` (`CasaEngine.EditorServices/Physics/ObjCollisionMeshImporter.cs:28`, `:99-121`) ; la grille de hauteurs le porte par cellule (`Engine/Physics/HeightGridCollisionField.cs:162-164`).
- Le contrôleur de personnage connaît déjà le tag du sol sous lui : `CharacterControllerComponent.LastContact.GroundSurfaceTag` (`Framework/Scene/Entities/Components/CharacterControllerComponent.cs:161`, `:750-754` ; `CharacterControllerContactReport.cs:146-153`), rempli par le mode marche sur le triangle courant (`CharacterControllerComponent.WalkMesh.cs:380`, `:493`) et par le chemin de champ (`CharacterControllerComponent.cs:1717-1759`). Le chemin de balayage physique (colliders bepu) n'a pas de tag : il rend toujours `null` (`CharacterControllerContactReport.cs:149-151`).
- Les corps physiques n'ont pas de matériau de surface : `PhysicsDefinition` ne porte que frottement, restitution, amortissements, masse et profil (`Engine/Physics/PhysicsDefinition.cs:7-31`).

## What Changes

- Le son d'un événement (`sound`) peut porter une liste optionnelle `surfaces` : chaque entrée associe un tag de surface à un `.sound`. Le `sound_asset_id` existant reste le son par défaut, requis comme aujourd'hui ; `volume`, `bone`, `follow` et `group` restent communs à toutes les entrées.
- Au moment où le son part (`Flush`), le moteur lit la surface du sol sous l'entité : le tag du sol du contrôleur de personnage de l'entité s'il est au sol, sinon un échantillon du champ de collision du monde (`World.CollisionField`) sous la racine de l'entité. Le tag choisit l'entrée de `surfaces` ; sans tag, ou sans entrée pour ce tag, le son par défaut part.
- L'identité de surface reste le `SurfaceTag` existant du sol. Aucun changement du format `.collisionMesh`. Un convertisseur qui part de bits de drapeaux écrit le tag lui-même ; les `Flags` gardent l'absence de sens que le moteur leur donne (Q1).
- Les `.sound` des entrées sont acquis, rendus et préchargés comme le son par défaut (ADR-0444 D5).
- Le document `.skeletonAnim` de l'éditeur montre, en lecture seule, les entrées de surface d'un son d'événement.
- Aucun changement **BREAKING** : un événement sans `surfaces` se lit, se joue et se réécrit comme avant ; l'API publique ne gagne que des membres.

Hors périmètre (documenté, non implémenté) : un tag de surface sur les colliders physiques et le balayage physique (Q4) ; un asset partagé de table surface → son (Q3) ; un volume ou une hauteur par surface (Q5) ; la lecture des sons d'événements `.anim2d` (inchangé depuis ADR-0444) ; l'édition des événements 3D dans l'éditeur.

## Capabilities

### New Capabilities

- `ground-surface` : identité de surface du sol (tag d'un triangle ou d'une cellule de champ) et sa lecture sous une entité, par le contrôleur de personnage ou par le champ de collision du monde.

### Modified Capabilities

- `skeletal-animation-events` : capacité créée par le changement en cours `add-animation-event-sounds` (pas encore archivé dans `openspec/specs/`). Ce changement y ajoute deux exigences : sons par surface d'un événement, et choix du son selon la surface au franchissement. Les exigences de ce changement sont écrites en `ADDED`, sans modifier celles d'ADR-0444.

## Impact

- Services d'édition (`CasaEngine.EditorServices`) : `Animations/AnimationEventAssetJsonWriter.cs` (écriture de `surfaces`, ADR-0527).
- Runtime (`CasaEngine`) : `Framework/Animations/AnimationEventSound.cs`, `Framework/Assets/Animations/AnimationClipAsset.cs` (`AnimationEventSoundAsset`), `AnimationEventAssetJsonSerializer.cs`, `AnimationAssetDataConverter.cs`, `Framework/Assets/Loaders/AnimationClipLoader.cs`, `Framework/Rendering/Models/SkinnedMesh.cs` (détention des sons d'`animation_events`), `Framework/Animations/RetargetProcessor.cs` (recopie), `Framework/Scene/Entities/Components/AnimationEventSoundPlayer.cs`.
- Éditeur (`CasaEngine.Editor`) : `Controls/AnimationClipPreviewPanel.cs` (description en lecture seule). L'éditeur 2D recopie déjà `Sound` entier (`Animation2dAssetInspectorPanel.cs:2101`, `:2185`).
- Tests : `CasaEngine.Tests/Animation/` (données, chargement, lecture), `CasaEngine.Tests/Physics/` (lecture du tag sous une entité).
- Sample : `Projects/SkinnedAnimationSample` (sol à deux tags, deux soldats qui marchent sur place, pas différents ; Q11).
- Documentation : `docs/engine/skinned-mesh-animation.md`, `docs/engine/walk-mesh.md`, `docs/engine/audio-system.md`, `docs/documentation-coverage.md`, ADR-0536 et ADR-0537.
- Aucune dépendance nouvelle.

## Documentation Impact

- **Engine** : `docs/engine/skinned-mesh-animation.md` (clé `surfaces`, choix du son, cas sans surface) ; `docs/engine/walk-mesh.md` (le tag de surface sert aux sons d'événement) ; `docs/engine/audio-system.md` (renvoi).
- **Editor** : aucun guide nouveau ; la ligne de description du son dans le document `.skeletonAnim` est citée dans `docs/engine/skinned-mesh-animation.md` si elle y est déjà décrite, sinon aucune page.
- **Architecture** : aucune ; l'ordre « contrôleur avant entités » est déjà celui de `World.Update`.
- **Tutorials** : aucun.
- **ADR** : ADR-0536 (sons d'un événement par surface : format, choix, repli), ADR-0537 (identité de surface du sol : le `SurfaceTag`, lu sous l'entité par le contrôleur puis par le champ).
- **Screenshots** : aucune.
- **Examples** : `Projects/SkinnedAnimationSample` et son `README.md`.
- **Documentation validation** : `bash Tools/check-docs.sh --strict` ; index de `docs/decisions/README.md` ; ligne des systèmes animation et walk mesh dans `docs/documentation-coverage.md`.
