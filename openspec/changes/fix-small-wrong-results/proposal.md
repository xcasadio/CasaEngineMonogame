## Why

Lot I du bilan de la rétrodocumentation : de petits résultats faux, chacun rare ou peu visible. Le lot garde ceux qui peuvent tromper l'auteur ou un joueur et abandonne les autres.

## What Changes

Faits relus au `d7474c7ac`.

Jeu et monde :

- Vider un monde s'arrête à la première entité dont la fin lève une erreur (S02-D14, `World.ClearEntitiesCore`) : les suivantes restent. Demander un composant à une entité ne regarde pas les composants de sa liste (S02-D11, `Entity.GetComponent`).
- La caméra de départ est cherchée seulement parmi les entités racines, et une caméra inactive est acceptée (S03-D17, `DefaultRuntimeViewBootstrapper.cs:51`).
- `SetWorldToLoad(null)` est accepté, puis le jeu échoue à l'image suivante (S01-D17, `GameManager.cs:860`).
- Un message différé dont le destinataire est parti est perdu sans trace (S26-D4, `WorldMessageBus.cs:100`), et l'erreur d'un message sans expéditeur parle d'un nombre (S26-D7).
- La recherche de chemin sur grille peut rendre un chemin trop long quand un coût est inférieur à 1 (S25-D21, `GridPathfinder2D`). Un chemin introuvable en cinématique n'est pas écrit au journal (S22-D6, `CutsceneActionCoroutineFactory.cs:85`).

Animation, modèles et textes :

- Un événement d'animation part dans l'éditeur alors que les notifications de jeu sont coupées (S14-D25, `SkinnedMeshComponent.cs:2086`). Chaque pause réapplique les contraintes sur la pose (S14-D12, `SkinnedMeshAnimationRuntime.cs:472`). L'axe Z est dessiné à l'envers (S14-D13).
- La boîte d'un modèle animé contient toujours l'origine (S13-D8, `GltfRiggedModelReader.BuildBounds`).
- Un sprite animé coupé par la politique du monde coupe aussi ses composants enfants (S16-D22, `AnimatedSpriteComponent.cs:242`).
- Un nom de personnage qui contient un caractère de mise en forme casse l'affichage du dialogue (S23-D13, `DialogueScreen.cs:1483`).
- La texture orange de remplacement n'a pas de petites tailles remplies (S01-D12, `CasaEngineGame.cs:976`).

Éditeur, outils et démos :

- Quand l'éditeur plante dans un dossier protégé, l'échec d'écriture du rapport cache l'erreur d'origine (S28-D16, `CasaEngine.Editor/Program.cs`). Les accents du compilateur de shaders sont perdus (S12-D11, `ProcessLauncher.cs`).
- L'éditeur lit peut-être le clavier quand sa fenêtre n'est pas active (S28-D14, `GameEditor.cs:459`) : le réglage est volontaire, l'effet réel est à vérifier.
- Démos : monde chargé deux fois (S01-D25), lampe grise avec une sauvegarde abîmée (S08-D4), contenu cherché dans le dossier courant (S33-D2, `DemosGame.cs:124`), animation changée à chaque image (S33-D5).

Abandon proposé, aucun cas réel connu ou aucun appelant : S02-D20, S02-D24, S03-D9, S03-D13, S04-D13, S05-D9, S05-D15, S05-D16, S05-D19, S06-D4, S06-D8, S10-D13, S10-D16, S13-D9, S13-D12, S14-D11, S17-D13, S17-D19, S18-D6, S21-D1, S23-D8, S23-D16, S24-D11, S24-D13, S24-D18, S26-D8. **S19-D10** est déjà couvert par `sort-particle-effects-with-translucent-objects`.

## Capabilities

### New Capabilities

- `runtime-result-accuracy` : résultats rendus par le monde, l'animation et les outils.

### Modified Capabilities

Aucune.

## Impact

Fichiers du moteur dispersés, peu de lignes chacun. Aucun format d'asset. `AnimatedSpriteComponent.cs` et `CutsceneActionCoroutineFactory.cs` sont aussi touchés par `report-invalid-files` : faire ce changement après lui. `GltfRiggedModelReader.cs` et `SkinnedMeshAnimationRuntime.cs` sont touchés par `feature/skinned-pbr`, branche de l'auteur non fusionnée.

## Documentation Impact

- Engine : `docs/engine/world-and-entities.md`, `cameras-and-views.md`, `skeletal-animation.md`, `ai-navigation.md`.
- Editor : aucun, sauf `docs/editor/editor-shell.md` pour le rapport de plantage.
- Architecture : aucun.
- Tutorials : aucun.
- ADR : aucune.
- Screenshots : aucune.
- Examples : `SandBoxGame`, `SaveGameDemo` et la démo de carte.
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`.
