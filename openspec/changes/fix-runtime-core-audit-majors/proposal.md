## Why

La relecture du 2026-12-25 a confirmé vingt-neuf défauts majeurs du cœur du moteur, hors imports (traités par `fix-editor-file-safety`). Les plus gênants cachent une erreur, la répètent à chaque image ou ferment le jeu. Vingt-six sont planifiés, trois sont écartés avec leur raison.

Tout ce qui suit est lu dans le code de `56f758009`. Rien n'a été buildé, testé ni lancé pour ce plan : les effets visibles sont déduits du code.

## What Changes

| Défaut | Fait vérifié | Ce qui change |
|---|---|---|
| S01-D5 | `CasaEngineGame.cs:1209-1212` avale toute erreur de dessin ; l'arrêt du Play écrit dans `GameEditor.cs:12593-12602` n'est donc jamais atteint | le Play s'arrête ; ailleurs, le dessin continue et l'erreur est écrite une fois |
| S01-D3 | `GameManager.cs:334, 345, 350` : le monde est vidé avant de savoir si le suivant existe, et le nom faux reste en attente | le monde courant est gardé, le nom faux oublié, l'erreur levée |
| S02-D6 | `EntityAssetEditorPanel.cs:251-289`, `GameEditor.cs:6898-6903` : entité illisible, aucun message | un message donne le fichier et la cause |
| S01-D4 | `CasaEngineGame.cs:1000, 1012-1015, 1030-1035, 1153-1157` : listes et tris recréés à chaque image | listes conservées, même ordre |
| S01-D2 | `GameManager.cs:833-845` : `SetWorldToLoad(World)` est immédiat, mais la doc de `:897` et ADR-0293 le disent différé | documentation corrigée, code inchangé |
| S10-D5 | `ViewTransparentQueue.cs:51-59` : une position invalide lève et arrête le rendu de l'image | l'objet est sauté, avec un avertissement |
| S10-D4 | `ShadowPass.cs:44-49, 166-194` : échec de création muet, réessayé à chaque image | un avertissement, pas de nouvel essai à la même taille |
| S10-D1 | `RenderPipeline.cs:369, 384-386` : requêtes LINQ à chaque image | boucles et liste conservée |
| S10-D2 | `RenderPipeline.cs:43, 480, 1326, 1489-1508` : une seule cible, recréée quand deux vues n'ont pas la même taille | une cible gardée par taille |
| S09-D1 | `JsonHelper.cs` : une clé absente donne « Value cannot be null » | le message nomme la clé et l'objet |
| S02-D5 | `World.cs:1877, 1884`, `Entity.cs:1588-1597`, `SceneComponent.cs:1208, 1218`, `EntityReference.cs:21-37`, `PlayerStartupSettings.cs:21-31` : clés lues sans contrôle | valeur par défaut et avertissement, ou refus qui nomme la clé |
| S09-D3 | `AssetCatalog.cs:27, 50-58, 89-92, 132` : identifiant en double peu clair ; `asset_infos` qui n'est pas une liste donne un catalogue vide | erreur qui nomme le fichier et les deux assets |
| S02-D4 | reste de `0edad9e94` : `World.cs:1697` crée un `BoundingFrustum` par vue | volume réutilisé, comme à `:1755` |
| S11-D17 | `PanoramaEnvironmentGenerator.cs:66-70` : image absente, échec retenu sans message | un avertissement |
| S03-D5 | `Camera2dComponent.cs:42, 129-130`, `PerspectiveCameraComponent.cs:151, 511`, `OrbitCameraComponent.cs:157-160`, `CameraComponent.cs:257-258` | valeur corrigée comme aujourd'hui, avec un avertissement |
| S10-D6 | `ShadowSettings.cs:206-300, 424-470`, `ColorPipelineSettings.cs:202` et suite | même règle |
| S11-D2 | `WorldEnvironmentSettings.cs:120-210` : un bloc de mauvaise forme est ignoré | un avertissement nomme le bloc |
| S03-D3 | `BackBufferPresenter.cs` : bandes jamais dessinées ; seul un test le construit | supprimé, avec `PresentMode` |
| S03-D4 | `DebugOverlay.cs:93-118` : douze à quatorze textes par vue et par image | textes refaits deux fois par seconde |
| S11-D1 | `SkyBackgroundViewPipeline.cs:118-120, 160-165` : états graphiques non remis | états remis |
| S04-D3 | `PlayerInput.cs:175-183` : avec une manette branchée, une action lit le clavier pris par l'interface ; elle lit toujours la souris prise par l'interface | cette touche et ce clic sont ignorés |
| S04-D4 | `InputMappingManager.cs:53-61` : trois recherches par lecture d'action | une seule |
| S04-D5 | `InputMapping.cs:121-131`, `KeyButton.cs:62-68` : erreur sans le nom de l'action | l'erreur nomme l'action et la clé |
| S05-D2 | `BepuPhysicsEngine.cs:206-210` : Dynamic sans masse, corps immobile sans message | avertissement ; l'éditeur propose une masse de 1 |
| S05-D3 | `PhysicsBaseComponent.cs:380-381, 460, 550` : erreurs sans nom d'objet | l'entité et le composant sont nommés |
| S07-D13 | `EditorProjectAuthoringService.cs:129-202` : erreur avalée en Release | l'erreur s'affiche |

### Écartés, confirmés par l'auteur le 2026-12-25

| Défaut | Raison |
|---|---|
| S01-D6, rechargement à chaud dans `CasaEngineGame.cs:1422-1573` | réponse de l'auteur : il reste dans le moteur pour l'instant. Aucun effet visible, méthodes publiques à déplacer |
| S04-D2, manette commune à tous les joueurs (`InputMapping.cs:63-64`) | réponse de l'auteur : plus tard. Sans effet à un seul joueur ; il faut d'abord décider comment une manette est attribuée |
| S02-D7, enfant ajouté à deux parents (`Entity.cs:972-1008`) | aucun appel fautif trouvé. Une exception pourrait arrêter un jeu qui marche aujourd'hui |

Plan approuvé par l'auteur le 2026-12-25. Ses réponses :

- erreur de dessin : arrêter le Play ; ailleurs, continuer et l'écrire une seule fois ;
- donnée fausse : avertir une fois, refuser seulement ce qui ne peut pas marcher ;
- valeur hors limites : corrigée comme aujourd'hui, avec un avertissement ;
- Dynamic sans masse : avertir, garder immobile, proposer 1 dans l'éditeur ;
- clavier pris par l'interface : ignoré par les actions du jeu dès maintenant ; même règle pour un clic pris par l'interface ;
- `SetWorldToLoad(World)` reste immédiat, la documentation est corrigée ;
- `BackBufferPresenter` est supprimé, sans `[Obsolete]`.

Vérification faite en lecture seule le 2026-12-25 : aucun projet de jeu connu, sur ses branches de travail, n'utilise `BackBufferPresenter` ni `PresentMode`.

**Hors périmètre**

- S09-D26 et S09-D27 : `fix-editor-file-safety`.
- S10-D3, déjà corrigé par `75eda2c1e`.
- La clé mal écrite `hud_classClass` : elle reste lue, le format ne change pas.
- La lecture de tous les autres formats par les nouvelles méthodes de `JsonHelper`.

## Capabilities

### New Capabilities

- `world-loading` : monde introuvable.
- `draw-errors` : erreur pendant le dessin.
- `data-loading` : clés absentes, valeurs fausses, catalogue abîmé.
- `camera-views` : textes de mise au point.
- `input-actions` : actions, clavier et souris pris par l'interface.
- `physics-bodies` : corps dynamique sans masse, erreurs nommées.
- `render-robustness` : objets invalides, ombres, cibles, états.
- `project-creation` : échec de création d'un projet.

`world-loading` et `camera-views` sont aussi ajoutées par `fix-audit-leftovers`, `project-creation` par `fix-editor-data-loss`, non archivés. Les exigences d'ici portent des noms différents.

### Modified Capabilities

Aucune.

## Impact

- Runtime : application, monde et entités, caméras, entrées, physique, catalogue, rendu, environnement.
- Éditeur : `GameEditor`, `EntityAssetEditorPanel`, `PhysicsComponentEditor`, `EditorProjectAuthoringService`.
- API publique retirée : `BackBufferPresenter` et `PresentMode`. API ajoutée : une option de `GameplayExecutionPolicy`.
- Aucun format d'asset modifié. Un fichier valide se charge comme avant.
- Comportement changé : un fichier auquel manque une clé facultative se charge, avec un avertissement, au lieu d'être refusé.

## Documentation Impact

- Engine : `application-and-game-loop.md`, `world-and-entities.md`, `assets.md`, `cameras-and-views.md`, `environment-and-sky.md`, `shadow-settings.md`, `color-pipeline.md`, `render-pipeline.md`, `input.md`, `player-input.md`, `physics-and-collision.md` (dans `docs/engine/`).
- Editor : `play-in-editor.md`, `world-and-entities-editor.md`, `scripting-and-coroutines-editor.md` (dans `docs/editor/`).
- Architecture : `application-and-game-loop.md`, `play-in-editor-guide.md`, `world-and-entities.md`, `assets.md`, `cameras-and-views.md`, `environment-and-sky.md`, `render-pipeline.md`, `input.md`, `physics-and-collision.md`, `scripting-and-coroutines.md` (dans `docs/architecture/`).
- Tutorials : aucun prévu ; relire `first-world-in-the-editor.md` après 6.1.
- ADR : trois nouveaux (erreur de dessin ; donnée fausse ; retrait de `BackBufferPresenter`) et une note datée dans ADR-0293.
- Screenshots : aucune.
- Examples : aucun nouveau ; lancer `SplitScreenDemo` et `MaterialDemo`.
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`, lignes S01, S02, S03, S04, S05, S07, S09, S10 et S11 de `docs/documentation-coverage.md`.
