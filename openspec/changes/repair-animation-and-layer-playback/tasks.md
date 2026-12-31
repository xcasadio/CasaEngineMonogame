Branche `fix/repair-animation-and-layer-playback`, depuis `main`, worktree séparé. Plan non approuvé : aucun code avant l'accord de l'auteur.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : test rouge d'abord ; `CasaEngine.MonoGame.sln` compile, et la solution de l'éditeur si elle est touchée ; aucune allocation dans la lecture ; documents, index, couverture et ce fichier dans le commit.

## 1. Animation squelettique

- [ ] ⏳ 1.1 Déplacement de la racine à travers la boucle, pour un clip et un fondu (S14-D24, D1).
  Fichiers : `AnimationController.cs`. Test rouge : `Animation/AnimationControllerTests` (trois tours, cadences 30 et 120, deux tours et demi, rotation, fondu). Docs : `docs/engine/skeletal-animation.md`, ADR-0579 et index. Commit : `fix(animation): keep the root motion going across the loop`.
- [ ] ⏳ 1.2 La même règle pour un graphe d'animation (S14-D24, D1).
  Fichiers : `AnimationController.cs`, `AnimationClipNode.cs`, nœuds de mélange. Test rouge : `Animation/AnimationGraphNodeTests`. Docs : même page. Commit : `fix(animation): keep the root motion of a graph going across the loop`.
- [ ] ⏳ 1.3 Événements et sons des couches (S14-D26, D2).
  Fichiers : `AnimationController.cs`, `AnimationLayer.cs`. Test rouge : `AnimationControllerTests`, `AnimationEventSoundPlaybackTests` (couche désactivée, en pause, poids nul, abonné qui change la couche). Docs : `docs/engine/skinned-mesh-animation.md`, architecture. Sample : la démo de fondu montre « UpperBody/Peak ». Commit : `feat(animation): raise the events and sounds of a layer`.

## 2. Animation 2D

- [ ] ⏳ 2.1 Choisir une animation par elle-même (S16-D9, D4).
  Fichiers : `AnimatedSpriteComponent.cs`. Test rouge : nouveau `Animation/AnimatedSpriteSameNameTests.cs`. Docs : `docs/engine/animation2d.md`. Commit : `fix(animation2d): play the requested animation when names are equal`.
- [ ] ⏳ 2.2 Réaliser PingPong (S16-D10, D3). Après la fusion ou l'abandon de `xcasadio/animation2d-event-at-zero`.
  Fichiers : `Animation2dCompositionSampler.cs`, `AnimatedSpriteComponent.cs` (horloge logique), `Animation2dAssetInspectorPanel.cs` (transport). Test rouge : nouveau `Animation/Animation2dPingPongTests.cs`, `Editor/Animation2dTransportTests`. Docs : `docs/engine/animation2d.md`, `docs/editor/animation2d_editor_casaengine.md`, ADR-0580 et index. Commit : `feat(animation2d): play PingPong back and forth`.

## 3. Polices et calques

- [ ] ⏳ 3.1 Garder l'autre police de la même famille (S23-D15, D5).
  Fichiers : `UIFontRegistry.cs`. Test rouge : `UI/UIFontRegistryTests`. Docs : `docs/engine/dialogue-and-fonts.md`. Commit : `fix(ui): keep a held font when another of its family is freed`.
- [ ] ⚠️ 3.2 Soumettre les calques et les quads d'effet une fois par image (S18-D3, D6). Attend la réponse de l'auteur.
  Fichiers : `ScrollingLayerComponent.cs`, `CellularLayerComponent.cs`, `EffectQuadComponent.cs`. Test rouge : tests de soumission de `Rendering/ScrollingLayers`, `Rendering/CellularLayers` et des quads, deux mises à jour puis un dessin. Docs : `scrolling-layers.md`, `cellular-layers.md`, `effect-quads.md`, ADR-0581. Commit : `fix(rendering): submit the backdrop layers once per drawn frame`.

## 4. Fin

- [ ] ⏳ 4.1 Relecture indépendante, suite complète par groupes sous le chien de garde, tests graphiques en série, `openspec validate --all`, `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the animation playback`.
- [ ] ⏳ 4.2 🧪 Essai de l'auteur, dix minutes : démo de fondu, coup en couche avec son message ; marche en root motion sur plusieurs tours ; un `.anim2d` passé en PingPong, dans l'éditeur puis en Play.

## Points ouverts

- ⚠️ S18-D3, question à l'auteur : dessiner un calque une seule fois par image ? Conseil : oui. Sans réponse, la tâche 3.2 et la capacité `backdrop-layers` sont retirées.
- ⚠️ PingPong, question à l'auteur : l'aller-retour se répète-t-il sans fin ? Conseil : oui. Un seul aller-retour changerait la tâche 2.2.
