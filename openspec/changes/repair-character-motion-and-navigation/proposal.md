## Why

Sept points du lot B du bilan de la rétrodocumentation : un personnage traverse un mur, garde un mauvais mode, ou une cinématique attend pour toujours. L'auteur a accepté le lot le 2026-12-31.

## What Changes

Faits relus au `c8050e70e` :

- **Walk mesh et root motion** : le déplacement passe par le test de collision général, jamais par le walk mesh ; il peut sortir de la surface (S06-D1, `CharacterControllerRootMotionBridgeComponent.cs`, `CharacterControllerComponent.cs:488`). Décision de l'auteur du 2026-12-31 : il respecte les bords.
- **Monde où Z est vers le haut** : le plan horizontal est figé à X et Z dans le dash, les pilotes de déplacement, le pont de steering et la vitesse d'animation (S06-D2, `CharacterControllerComponent.cs:451`, `CharacterControllerMoveToDriverComponent.cs:141`, `CharacterControllerNavigationDriverComponent.cs:146`, `CharacterControllerLocomotionAnimationData.cs`). `GetMotionAxes` existe déjà et donne les bons axes.
- **Mode du personnage** : deux ordres qui se chevauchent mémorisent le mode du premier ordre et non celui du joueur (S06-D3, `CharacterMotionSystem.cs:622` ; S25-D17, `CharacterControllerNavigationDriverComponent.cs:235`).
- **Dash sur un walk mesh** : `RequestDash` répond oui, rien ne se passe, et le dash peut partir plus tard (S06-D9, `CharacterControllerComponent.cs:464`).
- **Obstacles** : une caisse déplacée est toujours évitée à son ancienne place (S25-D16, `UniformGridSteeringSpatialIndex.cs:262`).
- **Navigation annulée** : l'agent reste « en chemin », et une cinématique sans délai attend toujours (S25-D19, `NavigationAgentComponent.cs:115`, `CutsceneActionCoroutineFactory.cs:3716`). Un chemin introuvable a le même effet.

Hors périmètre : un dash réalisé sur walk mesh ; les comportements par image du saut et du steering, traités par `follow-elapsed-time-everywhere`.

Aucune branche en cours ne traite ces points.

## Capabilities

### New Capabilities

- `character-motion` : déplacements demandés à un personnage, sur walk mesh ou non, et mode rendu à la fin.
- `ai-navigation` : fin d'un déplacement de navigation et position des obstacles.

### Modified Capabilities

Aucune.

## Impact

- Code : `CasaEngine` seulement. Aucun format, aucun champ enregistré.
- Projets existants, recherche en lecture seule : aucun n'utilise le pont de root motion, `RequestDash` ni l'agent de navigation. Un jeu qui comptait sur un MoveTo laissant le mode Cutscene verrait le mode du joueur revenir.
- Dans un monde où Y est vers le haut, les directions ne changent pas.

## Documentation Impact

- Engine : `docs/engine/character-motion.md`, `character-controller-features.md`, `walk-mesh.md`, `ai-navigation.md`, `cutscenes.md`.
- Editor : aucun.
- Architecture : `docs/architecture/character-motion.md`, `ai-navigation.md`.
- Tutorials : `docs/tutorials/character-on-a-walk-mesh.md` si elle parle du dash.
- ADR : 0582 (root motion sur un walk mesh, dash refusé).
- Screenshots : aucune.
- Examples : `Projects/WalkMeshSample`.
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`.
