# Proposal

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## Why

Un flipbook de texture fait cligner les yeux d'un modèle à squelette. Il ne sait pas montrer une image choisie : un personnage ne peut ni prendre un air surpris, ni fermer les yeux pour dormir, ni ouvrir la bouche. Le jeu peut arrêter la suite, mais seulement sur l'image où elle se trouve.

Aucune action de cutscene n'agit sur un flipbook, et l'inspecteur n'en montre rien : les données s'écrivent à la main dans le fichier du monde.

Unity et Godot nomment des images ou des suites d'images et changent celle qui est montrée ; Unreal anime le paramètre de matériau qui choisit la case (citations dans `design.md`).

### Faits vérifiés (sur `origin/main` `f65e42c5a`)

- `SkinnedMeshTextureFlipbook.cs` : une définition a une région `Source` et au moins une image `Frames`, chacune avec une durée strictement positive. Elle est immuable.
- `SkinnedMeshComponent` offre `PlayTextureFlipbook`, `StopTextureFlipbook` (reste sur l'image courante), `RestartTextureFlipbook` et `GetTextureFlipbookFrame`. Aucune méthode ne choisit l'image.
- Le moteur de rendu ne lit que le rectangle de l'image à montrer (`ISkinnedMeshTextureRegionSource.TryGetTextureFlipbookRegion`). Montrer une autre image ne demande donc **aucun changement de shader ni de `SkinnedMeshRendererComponent`**.
- Un maillage prend le **premier** flipbook dont le nom de texture est le sien. Un second flipbook sur le même nom n'est jamais montré, sans message.
- `DrawHold` consomme un tirage même quand l'attente est de 0. Tous les flipbooks d'un composant partagent un générateur (ADR-0451).
- `texture_flipbooks` est gardé à l'enregistrement (`SkinnedMeshTextureFlipbookJsonWriter`), mais `TextureFlipbooks` et `TextureFlipbookSeed` sont `[Browsable(false)]`. L'inspecteur d'un `SkinnedMeshComponent` est `TransformComponentEditor`, sans section propre.
- `AddTextureFlipbook` ne compare pas le nom de texture au modèle. L'`InvalidDataException` part plus tard, quand les flipbooks sont liés aux maillages : à l'entrée dans le monde ou dans `Update`.
- Ajouter un flipbook ou vider la liste défait ce lien, que seuls ces deux endroits refont. Un monde ouvert sans jouer n'a pas de mise à jour continue trouvée dans le code : un modèle modifié y perdrait son flipbook à l'écran.
- Une entité placée depuis un `.entity` n'enregistre dans le monde que son nom, son activation et sa transformation (`EditorEntityJsonSerializer.SaveEntityReference`). Une entité écrite dans le monde porte toute sa liste de flipbooks.
- Un modèle rechargé (ADR-0515) ou changé garde l'état de ses flipbooks : seul le lien est refait.
- Un arrêt de cutscene n'applique aucun état final (`docs/engine/cutscenes.md`). L'aperçu se déplace dans le temps en rejouant depuis le début (ADR-0138).
- Les valeurs de matériau d'un modèle dessiné sur une horloge de rendu sont gardées par pas (ADR-0378). La région d'un flipbook ne l'est pas : elle est lue dans l'état logique.

**Aucun changement ouvert ne couvre ce besoin.** `add-mesh-texture-flipbook-and-bone-attachment` a créé les flipbooks ; il ne lui reste que la recette de sa démo.

## What Changes

- Un flipbook peut déclarer des **images nommées** (`images`), à côté de la suite `frames`.
- `ShowTextureFlipbookImage(index, name)` montre une image et la tient. `PlayTextureFlipbook` et `RestartTextureFlipbook` reprennent la suite.
- `frames` devient facultatif quand `images` est donné : une bouche a des images, et aucune suite.
- Une action de cutscene `SetTextureFlipbook` montre une image nommée ou reprend la suite, sur une entité ou un `$role`.
- Un **asset partagé** `.textureFlipbooks` porte la liste des flipbooks. Un modèle le cite, au lieu de répéter la liste dans chaque monde (O5).
- Un document de l'éditeur modifie cet asset : région, suite, attente, images nommées, avec une vignette par image. L'inspecteur du modèle choisit l'asset, l'ouvre et règle la graine.
- Un fichier existant est lu, joué et enregistré comme avant.

### Hors périmètre

- Citer un `.sprite` au lieu d'un rectangle (O3).
- Plusieurs régions sur un même matériau : limite de l'ADR-0450, inchangée.
- Une image placée dans un clip d'animation : un événement d'animation prévient déjà le jeu, qui appelle la méthode.
- Un fondu entre deux images, et les formes (`morph targets`).
- Les modèles statiques.
- Modifier dans l'inspecteur une liste écrite dans le monde : elle reste lue, jouée et enregistrée, et un bouton en fait un asset.

## Capabilities

### New Capabilities

- `held-flipbook-image` : images nommées d'un flipbook de texture, tenue et reprise, action de cutscene, asset partagé, édition.

### Modified Capabilities

Aucune. L'action est ajoutée par sa propre exigence, comme le prévoit `split-cutscene-action-type-list`.

## Impact

- **Runtime** : `SkinnedMeshTextureFlipbook.cs`, `SkinnedMeshTextureFlipbookJsonSerializer.cs`, `SkinnedMeshComponent.cs`, `SkinnedMeshRenderPose.cs`, un état de rendu voisin de `SkinnedFadeRenderState` ; l'asset, son chargeur, son extension et `AssetLoaderRegistry.cs` ; pour l'action, `CutsceneActionTypes.cs`, une classe neuve, `CutsceneActionCoroutineFactory.cs`, `CutsceneRoles.cs`, `CutsceneValidator.cs`, `CutsceneDirector.cs`, `CutsceneAssetJsonSerializer.cs`.
- **Éditeur** : `SkinnedMeshTextureFlipbookJsonWriter.cs`, l'écriture et le document de l'asset, son entrée dans le navigateur de contenu, un `SkinnedMeshComponentEditor` neuf ; pour l'action, le catalogue, les propriétés, le résumé, l'écriture, le document en lecture seule et la timeline de `CasaEngine.EditorServices/Cutscenes`.
- **Format** : une clé facultative `images`, et `frames` facultatif quand elle est là. Un type d'action, un type d'asset et une clé `texture_flipbooks_asset_id` de plus. Aucune version ne change. Un moteur plus ancien refuse un flipbook sans `frames` et l'action neuve ; il ignore la référence à l'asset, donc ne joue pas ses flipbooks.
- **API publique** : ajouts seulement. `Frames` peut désormais être vide, et `GetTextureFlipbookFrame` rendre -1, pour un flipbook qui n'a que des images.
- **Fichiers existants** : aucun à convertir.
- **Autre travail ouvert** : la branche `feat/skinned-lighting-plan` (`add-skinned-unlit-material`, `add-lighting-layers`) prévoit aussi de modifier `SkinnedMeshComponent.cs`. Voir « Croisement » dans `design.md`.

## Documentation Impact

- **Engine** : `docs/engine/skinned-mesh-animation.md` (section des flipbooks), `docs/engine/cutscenes.md` et `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` (action), `docs/engine/render-interpolation.md` (image tenue par pas).
- **Editor** : `docs/editor/cutscene-editor.md` (champs de l'action), une page pour le document de l'asset, `docs/editor/editor-inspector.md` (section du modèle).
- **Architecture** : aucun changement.
- **Tutorials** : aucun changement.
- **ADR** : ADR-0610 (images tenues) et ADR-0611 (asset partagé), `Proposed`, écrites avec ce plan ; elles complètent les ADR-0425, 0450 et 0451.
- **Screenshots** : une capture de la démo et une du document de l'asset.
- **Examples** : la démo des flipbooks existante est étendue (tâche 4.1), décrite dans `docs/engine/demos-and-samples.md`.
- **Documentation validation** : `docs/documentation-coverage.md` et `python -I Tools/check_docs.py --strict`.
