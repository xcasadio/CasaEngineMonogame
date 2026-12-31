## Why

Treize points des lots A et B du bilan de la rétrodocumentation : un monde, une entité ou un composant perd un réglage, garde celui d'avant, ou ne suit pas un changement fait en jeu. L'auteur a accepté les lots le 2026-12-31.

## What Changes

Faits relus au `c8050e70e` :

- **Masse** : rendre un corps statique met à 0 la masse saisie, et la sauvegarde l'écrit (S05-D4, `CasaEngine/Framework/Application/Components/Physics/PhysicsWorld.cs:91`).
- **État désactivé** : une entité désactivée est enregistrée sans cette information (S02-D18, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:164`). Décision de l'auteur : l'enregistrer. Aucune commande de l'éditeur ne désactive une entité aujourd'hui : une case « Enabled » est ajoutée à Entity Details (décision du même jour).
- **Caméra** : enregistrer un monde écrit la taille de la fenêtre de l'éditeur à la place de celle du fichier (S15-D32, même fichier, `:704`).
- **Particules** : le composant impose sa boucle à l'effet (S19-D7, `ParticleSystemComponent.cs:395`). Décision de l'auteur : l'effet décide, sauf réglage explicite sur le composant. Un émetteur désactivé émet quand même, et « Always Visible » n'a aucun effet (S19-D8).
- **Monde relu** : il garde le mode de jeu et le joueur de départ du fichier d'avant (S02-D12, `World.cs:2138`). Le pas de déplacement reste aussi, mais c'est la règle de l'ADR-0268 : il n'est pas changé. Vidé, il garde les anciens contrôleurs (S02-D13, `World.cs:431`).
- **Mode de jeu** : après un redémarrage, un objectif rempli le reste ; un mode annulé reste abonné (S02-D15, `GameplayModeRunner.cs:86`).
- **Politiques** : un composant ajouté sous un autre pendant le jeu ne change pas le classement de l'entité (S02-D23, `SceneComponent.cs`).
- **Physique cochée en jeu** : `SimulatePhysics` ne crée ni ne retire le corps ; un ragdoll préparé éteint ne tombe pas (S05-D11, `PhysicsBaseComponent.cs:64`).
- **Carte de tuiles** : déplacée en jeu, elle laisse ses murs à l'ancienne place (S17-D9, `TileMapComponent.cs:1448`). Décision de l'auteur : elle emmène ses collisions.
- **Coroutines** : le bloc `finally` d'une coroutine arrêtée attend la mise à jour suivante, qui peut ne jamais venir (S07-D1, `CoroutineManager.cs:81`).
- **`WaitForSeconds` rendu deux fois** : il n'attend plus la seconde fois (S07-D5, `WaitForSeconds.cs:26`). Décision de l'auteur du 2026-12-31 : il attend de nouveau ; il a étendu la règle à `WaitForSecondsRealtime` et `WaitForFrames` après la relecture.

**Ce changement attend la fusion de `feat/visibility-index`**, qui modifie `World.cs`, `Entity.cs`, `SceneComponent.cs`, `EntityPolicies.cs` et `PhysicsBaseComponent.cs`. Cette branche ne corrige aucun des points ci-dessus. `xcasadio/editor-script-unload` touche aussi `World.cs`, sans les traiter.

Hors périmètre : S05-D14, dans `follow-elapsed-time-everywhere`, qui modifie le même fichier du moteur physique.

## Capabilities

### New Capabilities

- `world-and-entity-state` : ce qu'un monde et une entité enregistrent, relisent et remettent à zéro.
- `particle-playback` : boucle, émetteur désactivé et visibilité d'un effet de particules.
- `physics-bodies` : corps d'un composant ou d'une carte quand un réglage ou une position change.
- `coroutines` : arrêt d'une coroutine et attente réutilisée.

### Modified Capabilities

Aucune.

## Impact

- Code : `CasaEngine` (monde, entité, composants, particules, coroutines, modes de jeu), `CasaEngine.EditorServices` (`EditorEntityJsonSerializer`), `CasaEngine.Editor` (`EntityDetailsPanel`, aperçu et vignette de particules).
- API publique : `ParticleSystemComponent.Looping` (`bool`) est remplacé par `LoopingOverride` (`bool?`). Sans `[Obsolete]`, selon la demande de l'auteur. Aucun projet trouvé n'utilise ce composant.
- Formats, additifs :

| Champ | Écrit | Ancien fichier |
|---|---|---|
| `is_enabled` (entité) | seulement à `false` | sans le champ : activée, résultat identique |
| `looping_override` (particules) | seulement si réglé ; `looping` n'est plus écrit | `looping: false` : reste sans boucle, identique. `looping: true` : l'effet décide |
| `mass` | la valeur saisie | un 0 déjà écrit reste 0 : la masse perdue ne revient pas |
| `viewport` | la taille du fichier | identique |

- **Différence voulue** : `looping: true` était écrit par défaut dans tous les fichiers. Un émetteur réglé « sans boucle » dans son effet se répétait ; il jouera une fois. Un émetteur en boucle ne change pas.
- **Autre différence** : une entité désactivée par un script au chargement de l'éditeur, puis enregistrée, revient désactivée.
- Projets existants, recherche en lecture seule : aucun fichier d'asset avec un composant de particules, aucun mode de jeu à objectifs.

## Documentation Impact

- Engine : `docs/engine/world-and-entities.md`, `component-persistence.md`, `particles.md`, `physics-and-collision.md`, `tilemaps.md`, `gameplay-mode.md`, `scripting-and-coroutines.md`, `cameras-and-views.md`.
- Editor : `docs/editor/world-and-entities-editor.md`, `particles-editor.md`.
- Architecture : `docs/architecture/world-and-entities.md`, `particles.md`, `physics-and-collision.md`, `tilemaps.md`, `scripting-and-coroutines.md`.
- Tutorials : `docs/tutorials/particles.md`, `docs/tutorials/sprites.md` (elle décrit le constat S15-D32).
- ADR : 0583 (état désactivé), 0584 (boucle, émetteur désactivé, toujours visible), 0585 (corps d'une carte déplacée et physique cochée en jeu), 0586 (arrêt d'une coroutine).
- Screenshots : inspecteur du composant de particules, si la page en montre une.
- Examples : `CasaEngine.Demos/Demos/ParticleSystemDemo.cs`, `DebugToolsDemo.cs`.
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`.
