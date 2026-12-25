# Proposal

## Why

Quand un personnage, un script ou un écran se comporte mal, l'auteur doit ajouter du code pour voir ce qui se passe. Le moteur sait déjà dessiner ou décrire beaucoup de choses, mais rien ne les réunit dans un jeu en marche. Ce lot les rend visibles, à l'écran et pour un agent.

Source : lot 6 de l'étude [debug-tools-study.md](../../../docs/audits/debug-tools-study.md), approuvée le 2026-12-25 (T31 à T36).

### Ce que l'on pourra faire

- Allumer d'un clic les volumes physiques, les chemins de navigation, les squelettes, les occulteurs de caméra et le découpage de l'espace.
- Depuis un script, dessiner une ligne, une sphère ou un texte dans le monde, pour quelques secondes, et le filtrer par catégorie.
- Parcourir les entités du jeu en marche, ou cliquer dans l'image pour en choisir une, et lire ses valeurs.
- Voir l'état d'un personnage au-dessus de lui : au sol ou non, vitesse, animation en cours.
- Lire les coroutines et les cutscenes en cours.
- Pointer un élément d'interface et savoir d'où viennent sa taille et ses couleurs, et qui a le focus.

### Faits vérifiés dans le code (`583a82b86`)

- **Les dessins existent, dispersés** : `World.DisplaySpacePartitioning` et `World.DisplayCameraOccluders`, `SkeletonDebugVisualizer` (appelé par deux démos seulement), `NavigationDebugDraw3D` et `2D` (appelés par leurs seuls tests).
- **Le mode du débogage physique est fixé** (`CasaEngine/Framework/Application/Components/Physics/PhysicsDebugViewRendererComponent.cs`, `LoadContent`).
- **Au-delà de 5 000 lignes, le surplus disparaît sans avertissement** (`CasaEngine/Framework/Application/Components/Line3dRendererComponent.cs:35`, `:101`). Une ligne ne vit qu'une image, dans la première vue dessinée.
- **L'état d'un personnage se lit déjà par code** (`CharacterControllerComponent.DebugSnapshot`), comme les coroutines (`CoroutineManager.GetActiveCoroutines`) et les cutscenes (`CutsceneDirector.GetDebugSnapshot`). Les deux derniers allouent.
- **La lecture des entités est dans l'éditeur** (`CasaEngine.Editor/Remote/EditorRemoteReadCommands.cs`), avec la règle des propriétés modifiables (`CasaEngine.Editor/Runtime/EditorPropertyRules.cs`).
- **MGUI sait expliquer un élément** : `UIToolingService.HitTest`, `CaptureElementDebugView` et `CaptureDesktopSnapshot` (`MGUI/MGUI.Core/Tooling/`). Rien ne l'utilise en jeu.

## What Changes

- **Outils `draw.*`** pour les dessins existants, et le choix du mode physique.
- **`DebugDraw`**, une API publique pour les scripts : formes et texte, durée, catégorie, visible à travers les murs ou non. Sans effet dans un jeu publié.
- **Lignes** : plus de perte silencieuse ; le surplus est dessiné en plusieurs lots, jusqu'à une limite haute affichée.
- **Inspecteur d'entités** dans le menu en jeu et dans le panneau de l'éditeur, avec choix par clic dans l'image.
- **Lecture à distance** des entités d'un jeu seul, avec les commandes `world.entities` et `entity.get` de l'éditeur.
- **Outils `inspect.*` et `ui.*`** : état au-dessus de l'entité choisie, coroutines, cutscene, interface.

**Hors périmètre :** son en direct (T37), retour en arrière (T38), triche (T39) ; créer ou supprimer une entité en jeu ; enregistrer une valeur changée en jeu ; déboguer un script pas à pas ; formes 2D (lot 8) ; changer MGUI.

## Capabilities

### New Capabilities

- `debug-drawing` : dessins de débogage du moteur et des scripts.
- `game-inspection` : entités, scripts, cutscenes et interface d'un jeu en marche.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `Framework/DebugTools/`, `CasaEngineGame.DebugTools.cs`, `Line3dRendererComponent`, `PhysicsDebugViewRendererComponent`, `World.Draw`.
- **Éditeur** : `EditorPropertyRules` passe dans le moteur, l'éditeur la lit par `CasaEngine.EditorServices` ; `DebugToolsDockPanel`.
- **Accès distant** : deux commandes de lecture pour un jeu seul, et une d'écriture selon la question 1.
- Une API publique ajoutée, aucune retirée. Aucun format, aucune dépendance.

## Documentation Impact

- **Engine** : `debug-tools.md` (« Draw from a script », « Inspect a running game »), `physics-and-collision.md`, `ai-navigation.md`, `skeletal-animation.md`, un renvoi chacun.
- **Editor** : `play-in-editor.md`, `editor-remote-control.md`.
- **Architecture** : `debug-tools.md`, `remote-control-and-automation.md`.
- **Tutorials** : aucun.
- **ADR** : 0510 et 0511.
- **Screenshots** : dessins d'un script, inspecteur d'entités, inspecteur d'interface, dans `docs/images/engine/`.
- **Examples** : `DebugToolsDemo` ; l'extrait `DebugDraw` du guide en vient.
- **Documentation validation** : `bash Tools/check-docs.sh --strict`, `doc-verifier`, lignes S02, S05, S14, S25, S32 et S37 de `docs/documentation-coverage.md`.

## Questions à l'auteur

1. **Pouvoir changer une valeur d'une entité pendant la partie ?** Par exemple régler la vitesse d'un personnage sans relancer. *Conseil : oui, en essai seulement* : la valeur disparaît à la fin de la partie, n'est jamais enregistrée, et seules les propriétés déjà modifiables dans l'éditeur le sont. Sinon, l'inspecteur est en lecture seule et la tâche 3.4 disparaît. Ne bloque que 3.4.
