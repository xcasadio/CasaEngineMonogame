## Why

Lot E du bilan de la rétrodocumentation. En redimensionnant une fenêtre, ou avec un ciel qui change sans cesse, la mémoire graphique grossit jusqu'à la fermeture. Sur une longue session, l'éditeur ou le jeu peut ralentir ou s'arrêter, avec du travail non enregistré.

## What Changes

Faits relus au `d7474c7ac` :

- Une surface de rendu est gardée pour chaque taille traversée, et libérée seulement à la fermeture (S03-D6, `RenderTargetPool.cs`, `RenderTargetSurface.ReplaceTarget` ; `GameEditor.cs:647`, `CasaEngineGame.cs:1496`). Estimation non mesurée : environ 11,5 Mo par surface en 1600×900, donc de l'ordre d'un gigaoctet pour cent tailles.
- Chaque réglage de ciel crée des textures gardées pour toujours (S11-D4, `GeneratedAssetHandleCache`) : un cycle jour et nuit grossit sans limite.
- Une erreur de lecture audio imprévue ne rend pas sa place : après assez d'erreurs, plus aucun son ne part (S20-D3, `MonoGameAudioBackend.cs:134`).
- Trois allocations à chaque image : un texte assemblé par matériau (S12-D1, `LitDiffuseMaterial`) et deux gardes d'état graphique (S13-D4, `SkinnedMeshRendererComponent.DrawShadowCasters` ; S03-D14, `RenderPipeline.cs:538`).
- Les tampons d'un modèle déchargé attendent le ramasse-miettes (S13-D5) : effet réel inconnu, à mesurer.

Abandon proposé : S15-D15, S10-D10, S01-D13 (ils demandent un second jeu dans le même processus, ce que l'éditeur ne fait jamais) ; S03-D7, S01-D15, S24-D14, S12-D15, S11-D8, S11-D11, S15-D12 (quelques octets, ou une seule fois par session).

## Capabilities

### New Capabilities

- `graphics-memory` : ce que le moteur garde en mémoire graphique pendant une session.

### Modified Capabilities

Aucune.

## Impact

Rendu, ciel et audio du moteur. Aucun format d'asset. `SkinnedMeshRendererComponent.cs` est aussi touché par `feature/skinned-pbr`, et la génération du ciel par `fix/ibl-irradiance-seams`, deux branches de l'auteur non fusionnées. Aucun fichier commun avec les autres changements issus de ce bilan, sauf `remove-dead-code-and-misleading-text`, à faire en dernier.

## Documentation Impact

- Engine : `docs/engine/environment-and-sky.md`, `render-pipeline.md`.
- Editor : aucun.
- Architecture : `docs/architecture/render-pipeline.md`, `environment-and-sky.md`.
- Tutorials : aucun.
- ADR : une, numéro à attribuer (limites des surfaces et des ciels gardés).
- Screenshots : aucune.
- Examples : aucun.
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`.
