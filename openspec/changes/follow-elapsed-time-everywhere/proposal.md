## Why

Sept comportements avancent encore par image ou par appel, contre la règle de l'auteur du 2026-12-22 (`openspec/config.yaml`) : tout avance avec le temps écoulé. L'auteur a demandé de les corriger le 2026-12-31.

## What Changes

Faits relus au `c8050e70e` :

- **Axes d'entrée** (S04-H1, S04-H2) : `Axis` lisse sur un nombre de mises à jour. `Axis` et `AxisManager` sont du code mort : `InputComponent.cs:17` tient une liste privée que rien ne peut remplir. Ils sont supprimés, ce qui règle aussi S04-D6. Reste `InputMapping.cs:78` : un axe de souris est « pressé » selon le déplacement par mise à jour, donc selon la cadence.
- **Physique** (S05-H2) : au-delà d'un pas de 1/60 s par image, le temps est jeté (`CasaEngine/Engine/Physics/PhysicsEngineSettings.cs:10`, `BepuPhysicsEngine.cs:725`). Sous 60 images par seconde, les corps ralentissent.
- **Saut** (S06-H1) : `JumpMove` compte des appels (`CasaEngine/Framework/Scene/CharacterMotion/JumpMove.cs`).
- **Démo des calques** (S18-H3) : `CasaEngine.Demos/Demos/Layers2dDemo.cs:250` défile d'un pixel et d'un tick par mise à jour.
- **Steering** (S25-H1, S25-H2) : la force est ajoutée à la vitesse une fois par mise à jour (`SteeringAgentComponent.cs:540`) ; l'errance change de direction selon la cadence (`WanderSteeringBehaviorRuntime.cs:29`).
- **Voisin, même fichier que la physique** (S05-D14, lot B) : un balayage qui part déjà en contact rend l'origine du monde comme point de contact (`BepuPhysicsEngine.cs:565`).

Hors périmètre : lissage nouveau des axes ; interpolation des corps entre deux pas.

Branches voisines : une branche d'intégration du moteur (celle d'ADR-0483) et les branches de réglage des touches modifient `InputMapping.cs`. Elles ne traitent pas ces points. La tâche 1.2 se fait après elles si leur fusion est proche.

## Capabilities

### New Capabilities

- `elapsed-time-playback` : résultats qui ne dépendent pas de la cadence des mises à jour (physique, saut, steering, axes de souris).
- `physics-queries` : résultat d'un balayage de forme.

### Modified Capabilities

Aucune.

## Impact

- API publique, ruptures sans `[Obsolete]` selon la demande de l'auteur : `Axis` et `AxisManager` supprimés ; constructeur de `JumpMove` remplacé ; `InputMapping.Update` reçoit le temps écoulé.
- Formats : aucun.

**Effet ressenti dans un jeu** (recherche en lecture seule dans les projets qui utilisent le moteur) :

| Comportement | À 60 mises à jour par seconde | À une autre cadence | Projets concernés |
|---|---|---|---|
| Physique | identique | sous 60 : vitesse juste, donc deux fois plus rapide qu'aujourd'hui à 30 | tous ceux qui ont des corps dynamiques |
| Saut | identique si la durée vaut pas × 1/60 s | à pas fixe : identique si la durée vaut pas × durée du pas ; en pas variable : durée constante | un projet a deux endroits à adapter, sinon il ne compile plus |
| Steering | identique | au-dessus de 60 : moins vif qu'aujourd'hui ; en dessous : plus vif | aucun |
| Errance | mêmes réglages, tirages un peu différents | même allure partout | aucun |
| Axe de souris « pressé » | identique | même vitesse de main demandée partout | aucun |
| Démo des calques | identique | même défilement partout | aucun |

## Documentation Impact

- Engine : `docs/engine/input.md`, `physics-and-collision.md`, `character-motion.md`, `walk-mesh.md`, `ai-navigation.md`, `scrolling-layers.md`.
- Editor : aucun.
- Architecture : `docs/architecture/input.md`, `physics-and-collision.md`, `character-motion.md`, `ai-navigation.md`.
- Tutorials : `docs/tutorials/character-on-a-walk-mesh.md` si elle montre `JumpMove`.
- ADR : 0587 (pas de physique rattrapés), 0588 (durée d'un saut), 0589 (référence de 60 par seconde pour le steering et les axes de souris).
- Screenshots : aucune.
- Examples : `Layers2dDemo`, `Projects/CasaEngine.WalkMeshSample`.
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`.
