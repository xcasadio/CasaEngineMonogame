## Why

Lot H du bilan de la rétrodocumentation. Du code que rien n'utilise et des textes faux trompent ceux qui lisent le dépôt, auteur et agents compris. Aucun joueur ne voit la différence : ce changement passe en dernier.

## What Changes

Faits relus au `d7474c7ac`, recherche de texte dans tout le dépôt.

Textes faux, sans effet sur le code :

- `docs/editor/world-and-entities-editor.md:11` et `docs/architecture/world-and-entities.md:240` disent que les entités enfants ne sont pas enregistrées ; `docs/engine/sprites.md:214,217` décrit deux défauts corrigés ; `AGENTS.md` §6 cite encore `GizmoTool`, supprimé.
- Commentaires faux ou en français : S01-D27, S04-D16, S19-D11, S21-D3, S24-D17, S24-D25, S29-D27, S30-D12, S16-D20 ; `GameEditor.Remote.cs:589` dit que les sons n'ont pas d'historique.
- Textes de démos : S33-D6, S33-D7, S33-D9, S33-D10, S33-D11.

Code sans appelant en production :

- Éditeur : `SaveLoadedAsset`, `ReloadLoadedAsset` et `AddAnimationEvent` dans `Animation2dAssetInspectorPanel`, `ReloadLoadedAsset` dans `SpriteAssetInspectorPanel`.
- Moteur, types : `GameExtension`, `BackBufferHost`, `RenderTargetHost`, `InputConfigurations`, `Win32WindowInputSource`, `EventCollisionArgs`, `EnvironmentLightingResolver`, `AnimationData`, `AutoTileSetData`, `AutoTileTileSetData`, et `CursorLoader` (interne). `TexturePresenter` sert seulement à un test (`ScreenFeedbackWindowGpuTests.cs:397`), qui recevrait sa propre classe.
- Moteur, membres : la méthode `KeyboardManager.KeyToString` et la valeur `OverlayPass` (`RenderPass.cs:22`).
- Neuf blocs `#if !FINAL`, dont deux dans les tests, pour un symbole jamais défini.

**BREAKING** : supprimer un type public peut casser un jeu qui l'utilise hors de ce dépôt. Accord de l'auteur demandé (Q1).

Hors périmètre : `ValidateStatePerView` est lu (`RenderPipeline.cs:837`), il reste ; `IRenderPipeline3D` et les deux méthodes de débogage qui lèvent une erreur font partie d'une interface en service, les retirer n'apporte rien. S03-D18 et S12-D25 : à relire avec la tâche 1.2, corrigés seulement si le commentaire est encore faux.

## Capabilities

### New Capabilities

Aucune : aucun comportement ne change.

### Modified Capabilities

Aucune.

## Impact

Beaucoup de fichiers, peu de lignes : à faire quand les autres changements issus du bilan sont fusionnés. La branche `refactor/remove-obsolete-members` supprime d'autres types ; vérifier d'abord qu'elle est fusionnée.

## Documentation Impact

- Engine : `docs/engine/sprites.md`, et toute page qui cite un type supprimé.
- Editor : `docs/editor/world-and-entities-editor.md`.
- Architecture : `docs/architecture/world-and-entities.md`.
- Tutorials : aucun.
- ADR : aucune ; la règle « ce qui est remplacé est supprimé » existe déjà (`AGENTS.md` §9.8).
- Screenshots : aucune.
- Examples : textes des démos.
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`.
