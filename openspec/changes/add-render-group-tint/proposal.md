# Proposal

## Why

Un jeu assombrit ou colore souvent tout son décor pendant une action, puis le rend intact : les personnages, les effets et l'interface gardent leurs couleurs. Unity le fait avec une propriété globale de shader, Unreal avec une Material Parameter Collection, Godot avec un paramètre global de shader ; dans les trois, une séquence anime la valeur.

CasaEngine ne l'offre pas. La teinte existe seulement par composant de modèle à squelette (ADR-0295, ADR-0296). Un modèle statique n'en a aucune, et rien n'adresse un groupe d'entités.

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

### Faits vérifiés (`b59012862`)

- `SkinnedMeshComponent.Draw` transmet `BaseTintColor` et `BaseTintAmount`, pris au pas dessiné quand une horloge de rendu existe (`CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:668-717`, ADR-0378).
- `StaticModelSubMeshComponent.Draw` n'envoie aucune teinte (`CasaEngine/Framework/Scene/Entities/Components/StaticModelSubMeshComponent.cs:85`). Les groupes instanciés ont pour clé le tampon de sommets, le matériau, la réception d'ombre et la transformation d'UV (`CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs`, phase 9).
- `CameraOccluderComponent` est le modèle d'un composant marqueur : il s'enregistre dans un système de `WorldRuntimeSystems` (`CameraOccluderComponent.cs:166-187`). Il n'atteint pas les entités enfants (ADR-0394).
- Aucune notion de groupe, d'étiquette ou de couche n'existe sur `Entity`.
- Le format `.vfx` est en version 10. Ses éléments sont `mesh`, `particles`, `bound_meshes` et `trail` (`CasaEngine/Framework/Effects/VisualEffectAsset.cs`, `VisualEffectElements.cs`).
- `CutsceneDirector.RaiseEnded` s'exécute à la fin, à l'échec, à l'arrêt, avant une lecture de remplacement et à `World.Clear`.

### Hypothèse à lever par un test

- La couleur de sommet interpolée (`COLOR0`) garde une valeur au-dessus de 1 sous OpenGL et DirectX. Sinon `LitForward.fx` transporte la teinte par un `TEXCOORD` (tâche 1.4).

## What Changes

- **Composant « Render Group »** : il donne un nom de groupe aux modèles d'une entité et de ses enfants.
- **Teinte par groupe** : `WorldRuntimeSystems.RenderGroups` garde les contributions de chaque groupe. Retirer une contribution rend l'état d'origine, même après un arrêt.
- **Modèles statiques** : `UnlitTexture.fx`, `LitForward.fx` et `LitPbr.fx` appliquent la teinte avec la loi d'ADR-0296. Les modèles à squelette la composent avec la leur, sans changement de shader.
- **Élément `group_tint` du `.vfx`** : deux pistes séparées, `tint_color` et `tint_amount`. Le format passe à la version 11.
- **Action de cutscene `TintGroup`** : couleur, quantité ou les deux, en secondes ; une nouvelle cible repart de la valeur courante.
- **Éditeur** : composant, élément, action, timeline, annulation, enregistrement et aperçu.
- **Démo, documentation et ADR-0436** (`Proposed`).

Aucun changement incompatible : sans marqueur ni contribution, l'image est identique au bit près.

### Hors périmètre

- Cacher ou rendre transparent un groupe entier. Le composant et le système portent un nom général pour l'accueillir plus tard.
- Teinter les sprites, les tuiles, les particules, les rubans, les modèles d'effet, le ciel, les lumières, l'interface et la vidéo.
- Éteindre la lumière ajoutée (spéculaire, émission, réflexion) : comme dans ADR-0296, la teinte ne touche que la modulation.
- Une entité dans plusieurs groupes à la fois.
- Un aplat de couleur : à la quantité 1, la texture module encore la couleur cible (loi d'ADR-0296).

## Capabilities

### New Capabilities

- `render-group-tint` : marqueur, contributions, rendu, élément `.vfx`, action de cutscene.

### Modified Capabilities

- `cutscene-actions` : le type `TintGroup` rejoint le jeu d'actions reconnues.

## Impact

- **Runtime** : nouveau dossier `CasaEngine/Framework/Scene/RenderGroups/`, nouveau `RenderGroupComponent`, `WorldRuntimeSystems.cs`, `StaticModelSubMeshComponent.cs`, `SkinnedMeshComponent.cs`, `StaticMeshRendererComponent.cs`, `RenderItem.cs`, `RenderPass.cs`, `InstanceBatcher.cs`, `ShaderParameterNames.cs`, trois shaders et un nouveau `GroupTint.fxh`.
- **Effets** : `VisualEffectAsset.cs`, `VisualEffectElements.cs`, `VisualEffectRuntime.cs`, `VisualEffectValidator.cs`, `Serialization/VisualEffectAssetJsonSerializer.cs`.
- **Cutscenes** : nouvelle classe de données, sérialiseur, validateur, fabrique de coroutines, `CutsceneDirector.cs`.
- **Éditeur** : `CasaEngine.EditorServices/Effects/`, `CasaEngine.EditorServices/Cutscenes/`, `CasaEngine.Editor/Controls/VisualEffect*.cs`.
- `Entity.cs` n'est pas modifié. Aucune nouvelle dépendance.

## Documentation Impact

- **Engine** : nouvelle page `docs/engine/render-groups.md` et son index ; `visual-effects.md`, `cutscenes.md`, `cutscene_commandes_sequentielles_async_coroutine.md`, `render-interpolation.md`, `materials-and-shaders.md`.
- **Editor** : `docs/editor/cutscene-editor.md` ; la section de l'éditeur de `docs/engine/visual-effects.md`.
- **Architecture** : `docs/architecture/materials-and-shaders.md` (constante de teinte et clé d'instanciation).
- **Tutorials** : aucun ; la page moteur porte l'exemple.
- **ADR** : ADR-0436, `Proposed`, et l'index.
- **Screenshots** : la démo avant, pendant et après la teinte.
- **Examples** : la démo « Render group tint ».
- **Documentation validation** : `bash Tools/check-docs.sh --strict` ; lignes S12, S13 et S22 de `docs/documentation-coverage.md`.
