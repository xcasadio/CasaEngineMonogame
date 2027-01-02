# Proposal

## Why

Dans l'éditeur de cutscenes, un déplacement se règle à l'aveugle : on tape des positions en nombres, on rejoue, on corrige. Un virage souple n'est pas exprimable sans beaucoup de clés. L'auteur a approuvé les conclusions de l'analyse du 2027-01-01 et demande le plan de ses trois premières étapes.

Faits vus dans le code, au commit `bd1227060` :

- Les points de `FollowPath` ne sont pas des propriétés de l'Inspector (`CasaEngine.EditorServices/Cutscenes/CutsceneActionPropertyEditor.cs:307-312`). L'action est créée sans point (`CutsceneActionCatalog.cs:122`) alors que le validateur en exige un (`CasaEngine/Framework/Cutscenes/CutsceneValidator.cs:845-848`) : elle naît invalide et ne se répare que dans le fichier.
- La timeline montre `FollowPath` et `AnimateTransform` comme une barre pleine, sans leurs points ni leurs clés (`CutsceneTimelineProjection.cs`, `PlaceDeclared`).
- L'aperçu est créé sans sélection, sans gizmo et sans surcouche (`CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs`, `CreateDocumentWithPreview`).
- `FollowPath` est linéaire entre ses points et tourne d'un coup à chaque segment (`CutsceneActionCoroutineFactory.cs`, `FollowPathDrive.PositionAt` et `Orient`). Les courbes d'`AnimateTransform` donnent une seule part du chemin à tous les axes (`CasaEngine/Framework/Effects/EffectTrack.cs`, `EvaluateCore`) : le trajet entre deux clés est toujours droit.

## What Changes

Trois phases, chacune livrable et essayable seule.

- **Phase 1, voir et modifier les clés.** Points de `FollowPath` dans l'Inspector ; points et clés visibles et glissables dans la timeline ; une action `FollowPath` ajoutée part avec deux points valides. Format inchangé.
- **Phase 2, trajectoire dans l'aperçu.** Trajet dessiné dans l'aperçu de la cutscene, avec des repères de temps ; points déplaçables au gizmo ; point ajouté d'un clic au sol ; clé ajoutée à la tête de lecture ; clic sur une entité pour trouver l'action qui la déplace. `FollowPath`, et la position d'`AnimateTransform`. Format inchangé.
- **Phase 3, chemin courbe et vitesse.** `FollowPath` reçoit trois champs facultatifs : `shape`, `ease`, `turn_seconds`. Une commande de l'éditeur répartit les heures pour une vitesse régulière. Les pistes d'`AnimateTransform` reçoivent la courbe `smooth`, qui passe une clé sans s'arrêter ni la dépasser.
- **API publique additive** : une interface de base pour les poignées de vue qui n'appartiennent pas à un composant. Les fournisseurs existants ne changent pas de source ; un plugin déjà compilé doit être recompilé.

Aucune rupture de format : un fichier existant se lit, se joue et s'enregistre à l'identique, et un convertisseur qui écrit des cutscenes n'a rien à changer.

**À signaler** : un moteur antérieur à ce changement ignore sans message les trois nouveaux champs de `FollowPath`, joue le chemin en lignes droites, et son éditeur les efface à l'enregistrement. Il refuse avec une erreur la courbe `smooth`. Un jeu met donc son moteur à jour avant de s'en servir.

### Hors périmètre

- Courbe de vitesse dessinée (étape 4) et outils de caméra, dont le rail en asset `.spline` (étape 5) : changements séparés, à écrire après celui-ci.
- Éditeur de courbes par axe, clé automatique, calques, fantômes, enregistrement en direct, sélection de plusieurs clés.
- Poignées de rotation et d'échelle d'`AnimateTransform` : ces pistes restent éditées dans l'Inspector et la timeline.
- Points relatifs au départ du personnage : les points de `FollowPath` restent en coordonnées du monde.
- Courbe `smooth` dans les fichiers `.vfx` (`design.md`, D9).

## Capabilities

### New Capabilities

- `cutscene-movement-editing` : voir et modifier les points et les clés d'un déplacement de cutscene, dans l'Inspector, la timeline et l'aperçu.
- `cutscene-movement-paths` : forme, vitesse et virage d'un déplacement joué par une cutscene.

### Modified Capabilities

Aucune. Les exigences actuelles de `FollowPath` et d'`AnimateTransform` ne sont pas encore dans `openspec/specs/` : elles vivent dans les changements non archivés `add-cutscene-timed-path-action` et `add-entity-transform-track`. Ce changement ajoute à côté, et leurs règles restent vraies quand les nouveaux champs sont absents.

## Impact

- **Runtime** (`CasaEngine`) : `Framework/Cutscenes/` (`FollowPathCutsceneActionData`, `CutsceneActionCoroutineFactory`, `CutsceneValidator`, `Serialization/CutsceneAssetJsonSerializer`, un fichier nouveau pour le trajet), `Framework/Effects/` (`EffectTrack`, `Serialization/VisualEffectAssetJsonSerializer`).
- **Services d'édition** (`CasaEngine.EditorServices`) : `Cutscenes/`, `Effects/EffectTrackEditing`, `ViewportHandles/`.
- **Éditeur** (`CasaEngine.Editor`) : `Controls/Cutscene*`, `Controls/Cutscenes/`, `Controls/EffectTrackRows`, `Controls/WorldViewportPanel`, `ViewportHandles/`, `Runtime/CutscenePreviewSession`, `Runtime/EditorViewportGizmoController`, `Runtime/Overlays/`. Aucune modification prévue de `GameEditor.cs`.
- **Sample** : `Projects/WalkMeshSample`.
- Aucune dépendance nouvelle. Aucun sous-module touché.

## Documentation Impact

- **Engine** : `docs/engine/cutscenes.md` (champs de `FollowPath`, courbe `smooth`, moteur antérieur).
- **Editor** : `docs/editor/cutscene-editor.md` (points, clés, trajectoire, gestes) ; `docs/editor/cutscene-editor-design-notes.md` (retirer ce qui est fait, garder le reste).
- **Architecture** : `docs/architecture/cutscenes.md` (trajet partagé par le jeu et l'éditeur, brouillon pendant le geste) ; `docs/architecture/viewport-component-handles.md` (interface de base, vues d'aperçu).
- **Tutorials** : `docs/tutorials/cutscene.md` (une marche avec un virage).
- **ADR** : ADR-0638, écrite en `Proposed` avec ce plan, acceptée à l'approbation ; note dans ADR-0401 inutile, 0638 la cite et la complète.
- **Screenshots** : `docs/images/editor/`, points dans la timeline et trajectoire dans l'aperçu, inscrites dans `docs/images/README.md`.
- **Examples** : une cutscene à chemin courbe dans `Projects/WalkMeshSample`, citée par son README.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, `openspec validate --all`, ligne S22 de `docs/documentation-coverage.md`.
