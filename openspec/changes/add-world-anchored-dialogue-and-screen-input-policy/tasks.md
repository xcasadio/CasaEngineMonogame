# Tasks

Changement proposé le 2026-12-23, en attente de l'approbation de l'auteur (points Q1 à Q6 de `proposal.md`). Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée créée depuis `main`. Builds : `dotnet build CasaEngine.MonoGame.sln` et, si `CasaEngine.EditorServices` est touché, `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.

## 1. Vérifications et ADR

- [ ] ⏳ 1.1 Lever les questions ouvertes du design : mesurer, par un test jetable non versionné, `Viewport.Project` contre les coordonnées du bureau MGUI (fenêtre native, résolution virtuelle à facteur entier, `PictureOffset` non nul) ; lire le chemin de dessin de `MGTextBlock` (texte simple et formaté) ; localiser les tests existants de `DialogueScreen`. Validation : constats écrits sous la tâche avec fichier:ligne.
- [ ] ⏳ 1.2 Écrire les ADR des décisions 1 à 7 du design (skill `adr`, modèle `docs/decisions/template.md`, section « How modern engines do it », statut `Proposed`) et mettre à jour `docs/decisions/README.md`. Validation : `bash Tools/check-docs.sh --strict` sans violation.

## 2. Politique d'entrée de tout écran

- [ ] ⏳ 2.1 Ajouter l'interface optionnelle de politique d'entrée, ses propriétés virtuelles dans `UIScreenBase`, son implémentation par `DataDrivenScreen`, et la lecture par `ScreenStack` (`ScreenStack.cs:36`, `:42-43`). Validation : tests dans `CasaEngine.Tests/UI/` couvrant les scénarios de `ui-screen-input-policy` (écran de code suspendu, clavier et souris ; directions verticales ; entrée tenue ignorée jusqu'au relâchement ; écran ancien inchangé) ; tests existants de `DataDrivenScreen` et `UINavigationInput` verts ; aucune allocation par image ; build et tests verts.
- [ ] ⏳ 2.2 Documenter la politique dans `docs/engine/data-driven-screens.md` (ou un voisin, avec son index). Validation : `bash Tools/check-docs.sh --strict` sans violation.

## 3. Projection d'un point du monde

- [ ] ⏳ 3.1 Ajouter l'aide de projection de `CasaEngine/Framework/UI/` selon la mesure de 1.1. Validation : tests sur des matrices connues couvrant les scénarios de `ui-world-anchor` (centre, décalage d'image, point derrière la caméra, aucune allocation) ; build et tests verts ; usage décrit dans la doc de l'UI touchée.

## 4. Caractères visibles (MGUI)

- [ ] ⏳ 4.1 Proposer dans le sous-module MGUI, selon ses règles, le changement « limite de caractères dessinés de `MGTextBlock` » (et la balise d'espace fixe si Q2 (a)), à partir du constat de 1.1. Validation : changement MGUI approuvé, exécuté et fusionné dans le sous-module ; la tâche reste ⚠️ jusque-là.
- [ ] ⏳ 4.2 Mettre à jour le pointeur MGUI sur le commit fusionné. Validation : builds des deux solutions et tests verts.

## 5. Texte révélé

- [ ] ⏳ 5.1 Ajouter le programme de frappe pur (`CasaEngine/Framework/Dialogue/Presentation/`) et la frappe de `DialogueScreen` (`CharactersPerSecond`, `IsRevealing`, `CompleteReveal`, `RevealCompleted`, `Update` sans allocation). Validation : tests couvrant chaque scénario des exigences de frappe de `dialogue-window` (texte entier par défaut, vitesse constante, cadences 1/60 et 1/144, mise en page du texte complet, `speed` valide et invalide, `pause`, saut, nouvelle ligne, préfixe de l'orateur) ; build et tests verts.
- [ ] ⏳ 5.2 Documenter la frappe et son balisage dans `docs/engine/dialogue-choices-and-bitmap-fonts.md`. Validation : `bash Tools/check-docs.sh --strict` sans violation.

## 6. Boîte ancrée

- [ ] ⏳ 6.1 Ajouter à `DialogueScreen` l'ancrage, la largeur bornée, le maintien dans l'écran et la queue (`TailSide`, éléments optionnels `imgTailLeft` et `imgTailRight`). Validation : tests couvrant les scénarios d'ancrage, de largeur et de queue de `dialogue-window` (sans ancrage inchangé, suivi d'une entité, bord de l'écran, point derrière la caméra, ligne courte, queue à droite, élément absent) ; build et tests verts ; doc de 5.2 complétée.

## 7. Ouverture et fermeture animées

- [ ] ⏳ 7.1 Ajouter les animations d'ouverture et de fermeture et la suspension de la navigation pendant celles-ci (par 2.1). Validation : tests des scénarios d'animation de `dialogue-window` (valeurs à mi-chemin et finales, frappe après l'ouverture, fermeture différée, appui ignoré pendant l'ouverture, aucune animation par défaut) ; build et tests verts ; doc de 5.2 complétée.

## 8. Démo

- [ ] ⏳ 8.1 Démo dans `CasaEngine.Demos/Demos/` (nouvelle, ou `UIOverlayDemo.cs` étendue) : personnage qui marche, bulle ancrée au-dessus de lui avec queue, police bitmap, frappe avec `[speed]` et `[pause]`, saut de la frappe, ouverture et fermeture animées, écran de code à navigation verticale suspendu pendant une animation. Validation : démo lancée une fois, observations notées ; reste 🧪 jusqu'à la recette de l'auteur.

## 9. Intégration

- [ ] ⏳ 9.1 Builds complets des deux solutions, suite de tests complète, `openspec validate --all`, revue par l'agent `verifier` (action `independent-review`). Validation : sorties et verdict notés sous la tâche.

## Workflow follow-up

- Recette de l'auteur sur la démo (8.1 en 🧪 jusque-là).
- Passage des ADR de `Proposed` à `Accepted` après la recette.
- `openspec archive add-world-anchored-dialogue-and-screen-input-policy` après la fusion.
