# Proposal

## Why

Étape 7 de l'[audit des assets](../../../docs/audits/assets-and-packaging-audit.md). Une texture 3D de 2048 × 2048 avec mipmaps prend 21 Mo de mémoire vidéo et se charge en 133 ms. Compressée en BC1, elle prend 2,7 Mo ; prête à lire, elle se charge en 1 à 2 ms (mesures de l'audit, section 9).

Décision de l'auteur : compression pour la 3D seulement, et seulement si l'asset le demande.

## Faits vérifiés (`d7474c7ac`)

- `.texture` porte `generate_mipmaps`, calculé au chargement (ADR-0124). L'Inspector ne montre ni ce réglage ni un autre : il faut modifier le fichier à la main.
- `Texture2DLoader` ne lit pas le DDS. `TextureCubeLoader` lit un DDS à six faces, sans mipmaps, en DXT1, DXT3, DXT5 ou couleurs simples.
- La publication transforme déjà un asset : un effet `.fx` est compilé et son entrée du catalogue change de fichier (`PublishGameFolder.cs`). Ce chemin convient aux textures.
- MonoGame n'a ni BC4, ni BC5, ni BC7. BC1 et BC3 abîment les cartes de normales et les sprites (audit, 7.2).
- Aucune des 72 `.texture` de `Projects` et des démos ne demande de mipmaps.

**Limite importante.** Les images rangées dans un modèle `.glb` ou `.gltf` ne passent pas par une `.texture`. Elles ne profitent donc pas de ce changement : il sert aux modèles statiques et aux matériaux.

## What Changes

- `.texture` accepte `compression`, absent par défaut. Valeur `bc` : l'asset publié est compressé, avec ses mipmaps.
- La publication écrit un DDS, en BC1 si l'image est opaque, en BC3 sinon. Le PNG du projet ne change jamais.
- Le jeu lit ce DDS. L'éditeur et le jeu lancé depuis l'éditeur gardent le PNG.
- L'Inspector d'une `.texture` montre les mipmaps et la compression, et peut afficher l'image compressée pour juger la qualité.
- Nouvelle dépendance, côté outils seulement : **BCnEncoder.Net**, licence MIT ou Unlicense, code géré. Elle n'est pas livrée avec les jeux.

## Hors périmètre

- Sprites, interface, pixel art, cartes de normales, cubemaps, images des `.glb`.
- BC7, sRGB, alpha prémultiplié ; compresser par défaut ou en lot ; mipmaps calculés d'avance sans compression.

## Capabilities

### New Capabilities

- `texture-compression` : demander, publier et lire une texture compressée.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `Texture.cs`, `Texture2DLoader.cs`, lecture de l'en-tête DDS partagée avec `TextureCubeLoader.cs`.
- **Outils** : `EditorAssetJsonSerializer.cs`, `CasaEngine.EditorServices/Publishing/`, `Directory.Packages.props`.
- **Éditeur** : `TextureAssetDocument.cs`, `TextureAssetDocumentPanel.cs`.
- **Format** : une clé facultative. Les fichiers existants ne changent pas, et une ancienne version du moteur l'ignore.
- **Convertisseurs des jeux** : rien d'obligatoire. Ils peuvent écrire la clé pour leurs textures 3D.

## Documentation Impact

- **Engine** : `texture-mipmaps.md` (la compression y trouve sa place), `publishing-a-game.md`.
- **Editor** : `asset-documents.md`.
- **Architecture** : `assets.md`, `game-publishing.md`.
- **Tutorials** : aucun.
- **ADR** : un, numéro à attribuer (compression à la publication, format DDS, dépendance).
- **Screenshots** : Inspector d'une `.texture`, et comparaison avant et après.
- **Examples** : une texture 3D des démos.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, ligne S09 de `docs/documentation-coverage.md`.
