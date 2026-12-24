# Proposal

> Règle de l'auteur : « Toutes decission doit suivre cette regle : il faut implementer le jeu et les featurs comme si on le faisait dans un moteur de jeu moderne (unity, unreal, godot). On ne recréé pas le fonctionnement de la PSX et on ne rajoutes pas d'exception de feature qui ne sont pas dites 'moderne' dans le moteur et on ne contourne pas le features du moteur dans la DLL gameplay. »

## Why

Un élément `mesh` d'un effet `.vfx` ne sait pas animer librement ses coordonnées de texture. Il ne connaît que `flipbook`, qui montre les cases d'une planche à un rythme constant (`VisualEffectMeshFlipbook.FramesPerSecond`). On ne peut donc ni faire défiler une texture, ni changer de case à des instants choisis.

Vérifié dans le code (`b0c683740`) :

- `VisualEffectProperty` n'a aucune propriété de texture (`CasaEngine/Framework/Effects/VisualEffectElements.cs`) ;
- le lecteur n'écrit `StaticModelEffectDraw.UvTransform` que dans `ApplyFlipbook` (`VisualEffectRuntime.cs:1513`) ;
- le dessin applique déjà cette valeur, échelle puis décalage, à chaque emplacement texturé du modèle (`StaticEffectMaterial.Bind`, `UnlitTexture.fx:157`).

Le besoin vient du dépôt dbz-legends-decomp (changement `add-battle-super-scenes`, décision 5, manque 3) : des images qui changent à un rythme variable et des coordonnées qui glissent. Il est formulé ici de façon générique.

C'est courant dans un moteur moderne (pages officielles lues le 2026-12-23) :

- **Unity** : [`Material.mainTextureOffset`](https://docs.unity3d.com/ScriptReference/Material-mainTextureOffset.html), dont l'exemple fait défiler une texture ; le nœud [Tiling And Offset](https://docs.unity3d.com/Packages/com.unity.shadergraph@17.0/manual/Tiling-And-Offset-Node.html) sert aux « scrolling textures over Time » ;
- **Unreal** : l'expression [Panner](https://dev.epicgames.com/documentation/en-us/unreal-engine/coordinates-material-expressions-in-unreal-engine) donne des coordonnées « that can be used to create panning, or moving, textures » ;
- **Godot** : [`BaseMaterial3D.uv1_offset` et `uv1_scale`](https://docs.godotengine.org/en/stable/classes/class_basematerial3d.html), propriétés animables.

## What Changes

- **Deux pistes** sur un élément `mesh` : `uv_offset` et `uv_scale`, chacune avec des clés `{ "x", "y" }`. Formule : `uv × uv_scale + uv_offset`.
- **Saut sans interpolation** : oui. C'est le mode `"interpolation": "step"` que toute piste a déjà. Une clé par changement d'image donne un rythme variable.
- **Avec `flipbook`** : les pistes agissent à l'intérieur de la case, puis `flipbook` choisit la case. Les deux restent permis ensemble.
- **Nouvelle sorte de piste** à deux nombres : `EffectTrackKind.Vector2`.
- **Format** : `.vfx` version 11, écrite seulement si une de ces pistes existe. Les autres fichiers gardent leur version et leurs octets.
- **Validation** : pistes refusées hors d'un élément `mesh` et sous une version plus ancienne, avec le chemin de la clé.
- **Éditeur d'effets** : boutons d'ajout, clés à deux champs, frise chronologique, annulation.
- **Exemple** : un effet dans `Projects/SkinnedAnimationSample`.

Hors périmètre :

- les couleurs et formes par sommet (`add-effect-mesh-vertex-tracks`), en attente d'une mesure du jeu ;
- une interpolation différente pour chaque clé (question 2) ;
- une piste qui porte directement un numéro de case (question 3) ;
- la rotation des coordonnées de texture ;
- ces pistes sur `particles`, `bound_meshes` et `trail` ;
- le convertisseur DBZ, qui les utilisera dans son propre dépôt.

## Capabilities

### New Capabilities

- `effect-mesh-uv-tracks` : le décalage et l'échelle de texture animés d'un élément `mesh` d'un effet.

### Modified Capabilities

Aucune : aucune spec de `openspec/specs/` ne décrit les effets. Leur comportement actuel est dans `docs/engine/visual-effects.md`.

## Impact

- **Runtime** (`CasaEngine/Framework/Effects/`) : `EffectTrack`, `VisualEffectElements`, `VisualEffectAsset`, `VisualEffectRuntime`, `Serialization/VisualEffectAssetJsonSerializer`. Le validateur est piloté par la table des propriétés et devrait rester inchangé.
- **Éditeur** : `VisualEffectAssetEditing.GetDefaultValue` (`CasaEngine.EditorServices`), `VisualEffectAssetInspectorPanel.BuildKey` (`CasaEngine.Editor`).
- **Exemple** : `Tools/generate-mesh-motion-sample.py`, `Projects/SkinnedAnimationSample`.
- Aucun shader modifié, aucune dépendance, aucun changement d'API incompatible. Un moteur plus ancien refuse un fichier en version 11.

## Documentation Impact

- **Engine** : `docs/engine/visual-effects.md` (table des pistes, section dédiée, lien avec `flipbook`, éditeur, limites), `docs/engine/demos-check-notes.md` (exemple).
- **Editor** : la section « Editor » de `docs/engine/visual-effects.md` ; aucun guide des effets dans `docs/editor/`.
- **Architecture** : aucun ; le chemin piste, lecteur, dessin reste le même.
- **Tutorials** : aucun ; aucun tutoriel ne traite des effets `.vfx`.
- **ADR** : un nouvel ADR, statut `Proposed`, numéro provisoire.
- **Screenshots** : aucune dans le dépôt.
- **Examples** : `Effects/MeshUvTracks.vfx` et le README de `Projects/SkinnedAnimationSample`.
- **Documentation validation** : contrôle ciblé des liens et des en-têtes des fichiers modifiés ; `Tools/check-docs.sh` est très lent et se lancera sur la branche commune.

## Questions

1. **Combinaison avec `flipbook`.** Recommandé : composer, pistes dans la case puis choix de la case, comme Godot. Autre choix : refuser les deux ensemble.
2. **Faut-il une interpolation par clé ?** Recommandé : non, pas dans ce changement. Aujourd'hui elle vaut pour toute la piste, comme dans Godot ; Unity et Unreal la règlent par clé. Une piste qui doit glisser puis sauter s'écrit avec deux clés très proches. Si le besoin se confirme, il concerne toutes les pistes, donc un changement à part.
3. **Faut-il une piste « numéro de case » ?** Recommandé : non. `uv_scale` constant et `uv_offset` en `step` donnent le même résultat avec un seul mécanisme.

## Après la fusion de `main` (2026-12-24)

`main` avait ajouté en parallèle la piste `uv_offset` en version 12, sans flipbook (ADR-0414). Elle est gardée telle quelle ; ce changement ajoute `uv_scale` et `uv_offset` avec un flipbook, en version 13 (ADR-0476). Là où la proposition, la conception ou les tâches disent version 11, lire version 13.
