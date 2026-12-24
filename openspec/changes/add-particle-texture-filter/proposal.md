# Proposal

**Statut : plan écrit et approuvé le 2026-12-23, sous le mandat de l'auteur.**

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

## Why

Les particules sont toujours dessinées avec un filtrage lissé, alors que les sprites le sont avec un filtrage net. Dans un jeu en pixel art, une particule agrandie devient floue à côté des sprites. Aucun réglage ne permet de choisir.

### Faits vérifiés (commit `97bcd3295`)

- `ParticleRendererComponent` impose `SamplerState.LinearClamp` avant les quads, et de nouveau après un maillage (`CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs:342` et `:381`). `SpriteRendererComponent` impose `PointClamp` (`:389`).
- Les quads voisins de même état sont dessinés ensemble (`HasSameRenderState`, `:501`) : mélange, profondeur et texture.
- Une particule en maillage prend le filtrage du matériau de son modèle (`:454`).
- Une texture porte déjà un filtrage préféré (`Texture.PreferredSamplerState`, `AnisotropicWrap` par défaut), lu seulement pour un modèle sans matériau (`StaticModelMaterialResolver.cs:28` et `:53`). Les particules et les sprites l'ignorent.
- Les traînées d'effet (`EffectTrailComponent`) passent par le même renderer, avec leurs propres paquets.
- Le format écrit la plus petite version qui contient les clés utilisées ; la version courante est 7 (`ParticleEffectAsset.cs:12`).

### Ce que font les autres moteurs (documentations officielles lues le 2026-12-23)

- **Unity** : [FilterMode](https://docs.unity.com/en-us/engine/current/script-reference/unityengine/filtermode), `Point`, `Bilinear` ou `Trilinear`, réglé sur la texture.
- **Unreal** : [`filter`](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/Texture2D), réglé sur la texture.
- **Godot** : `texture_filter`, réglé sur le [matériau](https://docs.godotengine.org/en/stable/classes/class_basematerial3d.html) (`TEXTURE_FILTER_NEAREST`, `TEXTURE_FILTER_LINEAR`…), donc sur ce qui dessine.

## What Changes

- Un réglage `TextureFilter` (clé `texture_filter`, valeurs `Linear` et `Point`) dans le module de rendu d'un émetteur, `Linear` par défaut.
- Le réglage est dans l'éditeur de particules et dans son pilotage à distance.
- Avec `Linear`, le rendu et les fichiers ne changent pas.
- Tests, démo, documentation, ADR.

### Hors périmètre

- L'usage du filtrage préféré de la texture par les particules ou les sprites.
- Les mipmaps, l'anisotropie et le mode de répétition.
- Les traînées d'effet, qui restent lissées, et les maillages, réglés par leur matériau.

## Capabilities

### New Capabilities

- `particle-texture-filter` : choix du filtrage de la texture d'une particule.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `ParticleRendererModule`, `ParticleRenderPacket` et son extracteur, `ParticleRendererComponent`, `ParticleEffectAssetJsonSerializer`.
- **Éditeur** : `ParticleAssetInspectorPanel`, `EditorRemoteParticleCommands`.
- Aucun shader modifié, aucune dépendance externe. Indépendant de `add-animated-sprite-blending`.

## Documentation Impact

- **Engine** : `docs/engine/particles.md` et `docs/engine/particle-system-features.md`.
- **Editor** : `docs/editor/particles-editor.md`.
- **Architecture** : `docs/architecture/particles.md`, une phrase sur les groupes de dessin.
- **Tutorials**, **Screenshots** : aucun.
- **ADR** : un ADR, numéro libre au moment de l'écriture, statut `Proposed`.
- **Examples** : la démo de particules existante, `ParticleSystemDemo`.
- **Documentation validation** : contrôle ciblé des liens ; ligne S19 de `docs/documentation-coverage.md`.

## Questions

**Réponse du 2026-12-23 : les deux recommandations sont retenues** (réglage sur l'émetteur ; version 8 écrite seulement avec `Point`).

1. **Où placer le réglage ?** Recommandation : sur l'émetteur, comme le matériau de Godot. Unity et Unreal le placent sur la texture, mais lire ici le filtrage préféré de la texture changerait le rendu des effets existants, puisque son défaut est `AnisotropicWrap` et non `LinearClamp`.
2. **Faut-il une nouvelle version du format ?** Recommandation : oui, version 8, écrite seulement quand `Point` est utilisé. Un moteur plus ancien refuse alors le fichier au lieu de le dessiner flou sans rien dire, comme pour les quatre derniers ajouts.

## Après la fusion de `main` (2026-12-24)

`main` avait pris la version 8 du format de particules. La clé `texture_filter` est en version 9 (ADR-0472). Là où la proposition, la conception ou les tâches disent version 8, lire version 9.
