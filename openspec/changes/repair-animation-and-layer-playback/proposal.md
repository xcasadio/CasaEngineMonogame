## Why

Six points du lot B du bilan de la rétrodocumentation donnent en jeu une animation, un son, un calque ou une police faux, sans message. L'auteur a accepté le lot le 2026-12-31.

## What Changes

Faits relus au `c8050e70e` :

- **Root motion** : à chaque tour d'un clip en boucle, le déplacement calculé ramène le personnage en arrière (S14-D24, `CasaEngine/Framework/Animations/AnimationController.cs:662`). Le calcul soustrait deux positions sans tenir compte du tour. Le graphe d'animation passe par le même calcul.
- **Couches** : un clip joué sur une couche ne lance ni ses événements ni ses sons (S14-D26, `AnimationController.cs:1050`, appelé pour le seul état courant). Décision de l'auteur du 2026-12-31 : il les lance.
- **PingPong** : le type est proposé et enregistré, mais le clip se joue une fois puis s'arrête (S16-D10, `CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs:63`). Décision de l'auteur : le réaliser.
- **Animations 2D de même nom** : demander la seconde laisse jouer la première (S16-D9, `AnimatedSpriteComponent.cs:134`).
- **Polices de même famille** : libérer l'une retire aussi l'autre des textes (S23-D15, `CasaEngine/Framework/UI/UIFontRegistry.cs:136`).
- ⚠️ **Calques de décor dessinés deux fois** quand deux mises à jour précèdent un dessin (S18-D3, `ScrollingLayerComponent.cs:63`, `CellularLayerComponent.cs`). Sans réponse de l'auteur.

Hors périmètre : la règle d'un événement placé à 0 s. Pour les clips 3D, elle est décidée (il ne part pas) et vaut aussi pour les couches. En 2D, elle attend l'auteur sur `xcasadio/animation2d-event-at-zero`.

Branche voisine : `xcasadio/animation2d-event-at-zero` modifie `Animation2dCompositionSampler.cs`, le fichier de PingPong. Elle ne réalise pas PingPong. La tâche PingPong se fait après sa fusion ou son abandon.

## Capabilities

### New Capabilities

- `skeletal-animation-playback` : root motion d'un clip en boucle, événements et sons des couches.
- `backdrop-layers` : dessin des calques de décor.
- `ui-fonts` : polices fournies aux textes de l'interface.

### Modified Capabilities

- `animation2d` : type PingPong, et choix d'une animation par elle-même et non par son nom.

## Impact

- Code : `CasaEngine` (`AnimationController`, `AnimationLayer`, `Animation2dCompositionSampler`, `AnimatedSpriteComponent`, `UIFontRegistry`, trois composants de calques), `CasaEngine.Editor` (transport de l'animation 2D).
- Formats : aucun champ nouveau. `PingPong` est déjà une valeur du fichier. Un `.anim2d` qui l'utilise jouait une fois : il fera l'aller-retour.
- Projets existants, recherche en lecture seule dans les dépôts qui utilisent le moteur : aucun `.anim2d` en PingPong ; aucun usage du pont de root motion. Un projet utilise les calques de décor, en pas variable : une seule mise à jour par dessin, donc aucune différence.
- Un clip joué en couche et qui porte un son devient audible.

## Documentation Impact

- Engine : `docs/engine/skeletal-animation.md`, `skinned-mesh-animation.md`, `animation2d.md`, `dialogue-and-fonts.md`, `scrolling-layers.md`, `cellular-layers.md`, `effect-quads.md`.
- Editor : `docs/editor/animation2d_editor_casaengine.md`.
- Architecture : `docs/architecture/skeletal-animation.md`, `animation2d.md`, `backdrop-layers-and-screen-effects.md`.
- Tutorials : aucun.
- ADR : 0579 (root motion en boucle et événements des couches), 0580 (PingPong), 0581 (soumission des calques, seulement si l'auteur accepte S18-D3).
- Screenshots : aucune.
- Examples : `CasaEngine.Demos`, démo de fondu d'animation (message « UpperBody/Peak »).
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`.
