## Why

Lot F du bilan de la rétrodocumentation. Un fichier abîmé ou mal écrit est parfois accepté en silence, et son contenu disparaît à l'enregistrement suivant. Dans d'autres cas l'erreur ne dit ni quel fichier ni quel champ est en cause.

## What Changes

Faits relus au `d7474c7ac`.

Contenu perdu sans un mot :

- Un émetteur de particules invalide est sauté, donc effacé à l'enregistrement suivant (S19-D2, `ParticleEffectAssetJsonSerializer.cs:48`).
- Les calques rangés dans un groupe Tiled sont sautés à l'import (S17-D14, `TiledMapImporter.cs:211`) ; les calques d'objets placés dans un groupe aussi. En XML, une tuile sans `gid` fait échouer tout l'import (S17-D15, `:905`).
- Une valeur numérique inconnue est acceptée pour un choix dans une liste (S09-D15, `JsonHelper.GetEnum` et `SerializedProperties.ReadValue` ; S06-D6, `CharacterControllerSettings.cs:242`).
- Une propriété marquée pour l'enregistrement mais non publique n'est jamais enregistrée, sans message (S09-D23, `SerializedProperties.cs`).

Une seule erreur bloque trop :

- Un `.anim2d` absent empêche l'entité entière de démarrer (S16-D7, `AnimatedSpriteComponent.cs:209`).
- Un volume mal écrit rend tout le son illisible (S20-D2, `SoundAsset.cs:278`). Un son illisible est relu sur le disque à chaque lecture (S20-D4, `AssetContentManagerAudioClipProvider.cs:42`).
- Une erreur de shader est écrite au journal à chaque dessin (S12-D2, `ShaderVariantLibrary.cs:303`).

Message absent ou qui ne nomme pas le fichier ou le champ : projet (S01-D9, S01-D18, `ProjectSettingsHelper.cs:22,30-50`) ; mode de jeu (S02-D5, `GameplayModeAsset.cs:25`) ; sprite animé (S16-D11, `AnimatedSpriteComponent.cs:1197`) ; jeu de tuiles (S17-D12, `TileSetData.AddTile`) ; collision de tuile (S17-D7, `TileMapComponent.cs:1850`) ; texture en cube (S09-D11, `TextureCubeLoader.cs`) ; asset demandé avec un mauvais type (S09-D13, `AssetContentManager.cs:193`) ; police (S23-D10, `BitmapFontLoader.cs:34`) ; écran (S24-D22, `UIScreenLoader.cs:147`) ; version de particules ou de dialogue (S19-D18, S23-D5) ; nœud et texte de dialogue (S23-D6, S23-D7, `YarnDialogueRunner.cs:111,272`) ; action de cinématique (S22-D9, `CutsceneActionCoroutineFactory.cs:3577`).

Hors périmètre, abandon proposé : **S14-D14, S14-D16, S04-D12, S06-D5** (mauvais usage possible seulement depuis le code, sans cas connu) et **S01-D23** (le mode numérique est une écriture valide).

## Capabilities

### New Capabilities

- `invalid-file-reporting` : ce que le moteur fait d'un fichier invalide.

### Modified Capabilities

Aucune.

## Impact

Lecteurs d'assets du moteur et import Tiled. Aucun champ renommé, aucun fichier valide réécrit. **Changement de comportement :** un fichier qui contient un numéro inconnu, ou une propriété marquée non publique, est désormais refusé avec un message.

Fichiers voisins : le chantier de la musique Ogg touche la lecture des sons ; faire la tâche 2.2 après sa fusion ou relire le conflit. Aucun fichier commun avec `make-remote-answers-truthful` ni `fix-everyday-editor-annoyances`.

## Documentation Impact

- Engine : `docs/engine/assets.md`, `component-persistence.md`, `tilemaps.md`, `particles.md`, `audio.md`, `dialogue-and-fonts.md`.
- Editor : `docs/editor/tilemaps-editor.md` (groupes Tiled).
- Architecture : `docs/architecture/assets.md`.
- Tutorials : aucun.
- ADR : une, numéro à attribuer (valeurs de liste inconnues et propriétés non publiques refusées).
- Screenshots : aucune.
- Examples : aucun.
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`.
