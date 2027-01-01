Branche `fix/repair-animation-and-layer-playback`, depuis `main`, worktree séparé. Plan approuvé par l'auteur le 2026-12-31 (« d'accord partout, lance le plan de correction des bugs »).

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : test rouge d'abord ; `CasaEngine.MonoGame.sln` compile, et la solution de l'éditeur si elle est touchée ; aucune allocation dans la lecture ; documents, index, couverture et ce fichier dans le commit.

## 1. Animation squelettique

- [x] ✅ 1.1 Déplacement de la racine à travers la boucle, pour un clip et un fondu (S14-D24, D1).
  Fichiers : `AnimationController.cs`. Test rouge : `Animation/AnimationControllerTests` (trois tours, cadences 30 et 120, deux tours et demi, rotation, fondu). Docs : `docs/engine/skeletal-animation.md`, ADR-0579 et index. Commit : `fix(animation): keep the root motion going across the loop`.
- [x] ✅ 1.2 La même règle pour un graphe d'animation (S14-D24, D1).
  Fichiers : `AnimationController.cs`, `AnimationClipNode.cs`, nœuds de mélange. Test rouge : `Animation/AnimationGraphNodeTests`. Docs : même page. Commit : `fix(animation): keep the root motion of a graph going across the loop`.
- [x] ✅ 1.3 Événements et sons des couches (S14-D26, D2).
  Fichiers : `AnimationController.cs`, `AnimationLayer.cs`. Test rouge : `AnimationControllerTests`, `AnimationEventSoundPlaybackTests` (couche désactivée, en pause, poids nul, abonné qui change la couche). Docs : `docs/engine/skinned-mesh-animation.md`, architecture. Sample : la démo de fondu montre « UpperBody/Peak ». Commit : `feat(animation): raise the events and sounds of a layer`.

## 2. Animation 2D

- [x] ✅ 2.1 Choisir une animation par elle-même (S16-D9, D4).
  Fichiers : `AnimatedSpriteComponent.cs`. Test rouge : nouveau `Animation/AnimatedSpriteSameNameTests.cs`. Docs : `docs/engine/animation2d.md`. Commit : `fix(animation2d): play the requested animation when names are equal`.
- [ ] ⏳ 2.2 Réaliser PingPong (S16-D10, D3). Proposé le 2027-01-01 : ne plus attendre `xcasadio/animation2d-event-at-zero` (voir « Points ouverts »).
  Fichiers : `Animation2dCompositionSampler.cs`, `AnimatedSpriteComponent.cs` (horloge logique), `Animation2dAssetInspectorPanel.cs` (transport). Test rouge : nouveau `Animation/Animation2dPingPongTests.cs`, `Editor/Animation2dTransportTests`. Docs : `docs/engine/animation2d.md`, `docs/editor/animation2d_editor_casaengine.md`, ADR-0580 et index. Commit : `feat(animation2d): play PingPong back and forth`.

## 3. Polices et calques

- [x] ✅ 3.1 Garder l'autre police de la même famille (S23-D15, D5).
  Fichiers : `UIFontRegistry.cs`. Test rouge : `UI/UIFontRegistryTests`. Docs : `docs/engine/dialogue-and-fonts.md`. Commit : `fix(ui): keep a held font when another of its family is freed`.
- [x] ✅ 3.2 Soumettre les calques et les quads d'effet une fois par image (S18-D3, D6).
  Fichiers : `ScrollingLayerComponent.cs`, `CellularLayerComponent.cs`, `EffectQuadComponent.cs`. Test rouge : tests de soumission de `Rendering/ScrollingLayers`, `Rendering/CellularLayers` et des quads, deux mises à jour puis un dessin. Docs : `scrolling-layers.md`, `cellular-layers.md`, `effect-quads.md`, ADR-0581. Commit : `fix(rendering): submit the backdrop layers once per drawn frame`.

## 4. Fin

- [x] ✅ 4.1 Relecture indépendante, suite complète par groupes sous le chien de garde, tests graphiques en série, `openspec validate --all`, `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the animation playback`.
  Fait le 2026-12-31 : suite complète sur `14d3ea601`, 42 groupes sous le chien de garde, tests graphiques compris et en série : 23291 réussis, 1 échec, 1 ignoré (total 23293), sans arrêt du chien de garde ni relance. L'échec (`AllocationWindowGuardTests`, fenêtre d'allocation de `CharacterControllerRootMotionBridgeTests`) est corrigé dans `dbc646820`, qui ne change que ce test ; relancés ensuite, seuls les groupes `AllocationWindowGuardTests` (2 réussis) et `Physics` (978 réussis). Pas de nouvelle suite complète (décision du coordinateur). `openspec validate --all` et `check_docs.py --strict` sans erreur. Relecture indépendante : menée sous le coordinateur, non refaite par l'agent qui a lancé ces contrôles.
- [ ] ⏳ 4.2 🧪 Essai de l'auteur, dix minutes : démo de fondu, coup en couche avec son message ; marche en root motion sur plusieurs tours ; un `.anim2d` passé en PingPong, dans l'éditeur puis en Play.
  Au 2026-12-31, le geste 12 (coup en couche) est OK ; la marche en root motion sur plusieurs tours et le `.anim2d` en PingPong n'ont pas été essayés (PingPong est la tâche 2.2, encore ouverte), la tâche reste ouverte.

## Restes

- `ScreenEffectComponent` met encore le voile sous l'interface en file à chaque `Update` : même défaut que S18-D3, petite tâche à part avec son test.
- Lecture à l'envers : les événements ne partent qu'aux images de boucle, parfois deux fois (état courant et couches). Test ignoré dans `AnimationRootMotionChangeTests`.
- Une couche `Override` qui couvre la racine, ou une couche `Additive` qui l'anime, remet la mesure sur la pose, retour de boucle compris.

## Points ouverts

- **PingPong sans attendre la branche (2.2).** Au 2027-01-01, `xcasadio/animation2d-event-at-zero` n'est pas dans `main` (`d7474c7ac`). Son correctif tient en un commit, `d74579341`, et ne change que les événements placés à 0 s. Tout le reste de PingPong peut avancer : images, retour, signal de boucle, événements après 0 s, transport de l'éditeur. Conseil : faire 2.2 avec la règle actuelle (un événement à 0 s ne part pas), puis reprendre `d74579341` à part si l'auteur veut cette règle ; il part alors une fois par période, au retour à 0 s.
- Réponses de l'auteur du 2026-12-31 : un calque est dessiné une seule fois par image (S18-D3) ; PingPong fait l'aller-retour sans fin.
