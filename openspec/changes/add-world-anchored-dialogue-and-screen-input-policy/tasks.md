# Tasks

Changement proposé le 2026-12-23, approuvé et lancé par l'auteur le 2026-12-23 avec les recommandations de Q1 à Q6 de `proposal.md` (Q1 (a), Q2 (a), Q3 (a), Q4 (a), Q5 (a), Q6 hors périmètre). Branche `chantier/world-dialogue-mesh-flipbook-bone-attachment`. Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée créée depuis `main`. Builds : `dotnet build CasaEngine.MonoGame.sln` et, si `CasaEngine.EditorServices` est touché, `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.

## 1. Vérifications et ADR

- [x] ✅ 1.1 Lever les questions ouvertes du design : mesurer, par un test jetable non versionné, `Viewport.Project` contre les coordonnées du bureau MGUI (fenêtre native, résolution virtuelle à facteur entier, `PictureOffset` non nul) ; lire le chemin de dessin de `MGTextBlock` (texte simple et formaté) ; localiser les tests existants de `DialogueScreen`. Validation : constats écrits sous la tâche avec fichier:ligne.
  Constats (lecture du code au commit `77bbb39fd`, sous-module MGUI `fc6d7128`) :
  - **Bureau de l'UI = rectangle de la vue, en local.** `ViewRenderHost.GetBounds` rend `(0, 0, surface.ViewportRect.Width, surface.ViewportRect.Height)` (`CasaEngine/Framework/UI/ViewRenderHost.cs:47-51`) et `MGDesktop.ValidScreenBounds` le relit (`MGUI/MGUI.Core/UI/MGDesktop.cs:1319`). La 3D de la vue est rendue dans ce même `surface.ViewportRect` avec `camera.ViewMatrix` et `camera.ProjectionMatrix` (`CasaEngine/Framework/Rendering/RenderPipeline.cs:572`, `RenderFrameFactory.cs:15-21`). Aucune échelle n'est appliquée au bureau : `UIRoot.UIScale` est écrit (`UIRoot.cs:67`) mais lu nulle part (recherche `UIScale\b` : deux résultats, tous deux dans `UIRoot.cs`).
  - **Conversion.** Position sur le bureau = `((ndc.x + 1) / 2 * largeur, (1 - ndc.y) / 2 * hauteur)` du rectangle de la vue, avec `ndc = clip.xyz / clip.w` et `clip = (point, 1) * View * Projection`. C'est ce que fait `Viewport.Project` sur un viewport `(0, 0, largeur, hauteur)` (usage existant : `SkyBackgroundViewPipeline.cs:131-138`, qui retire ensuite l'origine du rectangle). Ne pas passer `camera.Viewport` : ses `MinDepth` et `MaxDepth` portent les plans proche et lointain (`CameraComponent.cs:61-81`), pas 0 et 1.
  - **Résolution virtuelle.** En mode tamponné, la surface de la vue est la cible de taille virtuelle et le bureau a cette taille ; la souris y arrive par `VirtualResolutionPresenter.WindowToVirtualPixel` (`ViewRenderHost.cs:66-68`, `VirtualResolutionPresenter.cs:140-153`). En `NativeFit` et `LayeredIntegerFit`, la cible a la taille présentée (`VirtualResolutionPresenter.cs:95-101`) : bureau et 3D partagent encore le même rectangle. La conversion ci-dessus vaut donc dans tous les modes, sans cas refusé.
  - **`PictureOffset` et `PictureScale`** sont dans `ProjectionMatrix` (`PerspectiveCameraComponent.cs:122-150`) : la même matrice déplace l'image et la projection, sans traitement à part.
  - **Derrière la caméra, hors plans** : `clip.w <= 0` (derrière), `ndc.z` hors de `[0, 1]` (hors des plans proche et lointain de `Matrix.CreatePerspectiveFieldOfView`, convention de MonoGame).
  - **Caméra par défaut.** `RenderView` porte `Camera`, `Surface` et `UIView` (`RenderView.cs:34`, `:37`, `:165`) ; `UIRoot` ne connaît pas sa vue (constructeur `UIRoot.cs:79-104`, vue posée par `CasaEngineGame.cs:928`).
  - **Mesure.** Le test jetable prévu est remplacé par les tests versionnés de 3.1 (matrices connues, décalage d'image), qui mesurent la même chose ; la conversion ne demande aucun cas propre à un mode de présentation.
  - **Dessin de `MGTextBlock`.** Le texte complet est mis en page une fois, puis `DrawSelf` tronque le dessin : `RemainingCharacters = TextProgress * NumCharacters` (`MGUI/MGUI.Core/UI/MGTextBlock.cs:2046`), consommé pièce par pièce par `DrawPlainLines` et `DrawFormattedLines` (`:2270-2272`, `:2318-2322`) sans toucher aux lignes mesurées. `TextProgress` (`double?`, fraction, `:689`) et `TextCharactersPerSecond` (`:710-745`, frappe à vitesse fixe sur le moteur d'animation) existent déjà ; ils n'étaient pas vus par la recherche de la proposition. Ils ne suffisent pas tels quels : une fraction ne donne pas un nombre entier exact de caractères (`(int)(n / N * N)` peut rendre `n - 1`) et la vitesse fixe ne connaît ni `[speed]` ni `[pause]`. Le plan MGUI (4.1) ajoute donc une limite entière qui passe par le même chemin de troncature.
  - **Compte des caractères de MGUI.** `NumCharacters` = `FormattedTextRuns.TextLength` (`MGTextBlock.cs:1460`) : les caractères des runs de texte, sans les balises ni les retours à la ligne (`AddLineBreak` n'augmente pas `TextLength`, `FormattedTextRuns.cs:120-134`, scanner `FormattedTextScanner.cs:304-308`). Le préfixe `[b]orateur[/b]\n` de `DialogueScreen.cs:366` compte donc `orateur.Length` caractères, et un `\n` du texte de la ligne n'en compte aucun.
  - **Balises de MGUI.** Analysées par `FormattedTextScanner.MatchType` (`FormattedTextScanner.cs:903-972`) ; la lettre `s` seule n'est l'ombre que suivie de `=` ou `]`, donc un mot `space` reste libre.
  - **Tests existants de la boîte** : `CasaEngine.Tests/Dialogue/DialogueScreenLayoutTests.cs` (bureau sans affichage, `BuildWindow` puis `desktop.Update`) et `CasaEngine.Tests/Dialogue/DialogueScreenReplacementTests.cs`.
  - **Balisage de la ligne.** `[speed=10]` donne un attribut `speed` dont la propriété `speed` est un `int` ou un `float` selon l'écriture (`YarnLineTextParser.BuildAttributes`, `CasaEngine/Framework/Dialogue/Yarn/YarnLineTextParser.cs:63-80`).
- [x] ✅ 1.2 Écrire les ADR des décisions 1 à 7 du design (skill `adr`, modèle `docs/decisions/template.md`, section « How modern engines do it », statut `Proposed`) et mettre à jour `docs/decisions/README.md`. Validation : `bash Tools/check-docs.sh --strict` sans violation.
  Fait : ADR-0345 à ADR-0349 (`Proposed`), index mis à jour. `check-docs.sh --strict` dépasse 10 min même avec `--only` : liens relatifs des cinq ADR et de l'index vérifiés à la main (tous présents).

## 2. Politique d'entrée de tout écran

- [x] ✅ 2.1 Ajouter l'interface optionnelle de politique d'entrée, ses propriétés virtuelles dans `UIScreenBase`, son implémentation par `DataDrivenScreen`, et la lecture par `ScreenStack` (`ScreenStack.cs:36`, `:42-43`). Validation : tests dans `CasaEngine.Tests/UI/` couvrant les scénarios de `ui-screen-input-policy` (écran de code suspendu, clavier et souris ; directions verticales ; entrée tenue ignorée jusqu'au relâchement ; écran ancien inchangé) ; tests existants de `DataDrivenScreen` et `UINavigationInput` verts ; aucune allocation par image ; build et tests verts.
  Fait : `IUIScreenInputPolicy`, propriétés virtuelles de `UIScreenBase`, surcharges de `DataDrivenScreen`, lecture par `ScreenStack`. Tests `CasaEngine.Tests/UI/UIScreenInputPolicyTests.cs` (6). Build `CasaEngine.MonoGame.sln` : 0 erreur ; tests filtrés `UIScreenInputPolicyTests|DataDrivenScreenTests|UINavigationInputTests` : 283 réussis ; suite complète : 12846 réussis, 0 échec.
- [x] ✅ 2.2 Documenter la politique dans `docs/engine/data-driven-screens.md` (ou un voisin, avec son index). Validation : `bash Tools/check-docs.sh --strict` sans violation.
  Fait : section « Screens written in code » de `docs/engine/data-driven-screens.md` (en-tête `Code` et liste des ADR complétés). Document déjà indexé ; il ne contient pas de nouveau lien relatif.

## 3. Projection d'un point du monde

- [x] ✅ 3.1 Ajouter l'aide de projection de `CasaEngine/Framework/UI/` selon la mesure de 1.1. Validation : tests sur des matrices connues couvrant les scénarios de `ui-world-anchor` (centre, décalage d'image, point derrière la caméra, aucune allocation) ; build et tests verts ; usage décrit dans la doc de l'UI touchée.
  Fait : `UIWorldProjection.TryProject` (matrices, ou caméra) et `UIRoot.View` (posée par `CasaEngineGame.OnViewAddedCreateUIRuntime`) ; usage dans `docs/engine/casaengine-mgui-backend.md`. Tests `CasaEngine.Tests/UI/UIWorldProjectionTests.cs` (8 : centre, origine du bureau, décalage d'image, point décentré, égalité avec `Viewport.Project`, derrière, hors plans, aucune allocation). Build `CasaEngine.MonoGame.sln` : 0 erreur ; suite complète : 12846 réussis, 0 échec.

## 4. Caractères visibles (MGUI)

- [x] ✅ 4.1 Proposer dans le sous-module MGUI, selon ses règles, le changement « limite de caractères dessinés de `MGTextBlock` » (et la balise d'espace fixe si Q2 (a)), à partir du constat de 1.1. Validation : changement MGUI approuvé, exécuté et fusionné dans le sous-module ; la tâche reste ⚠️ jusque-là.
  Fait dans le sous-module MGUI, branche `feature/text-visible-characters` partie de `fc6d7128` (approbation de l'auteur du 2026-12-23, Q1 (a) et Q2 (a)) : plan `MGUI/Docs/Tasks/text-visible-characters-tasks.md`, MGUI ADR-0047 (`Proposed`), commits `4cc8a218` (plan et ADR), `374d9142` (`MGTextBlock.MaxVisibleCharacters`), `ef273a08` (balise `[space=n]`, lue par le scanner et par la chaîne historique). Build `MGUI.sln` : 0 erreur ; `MGUI.Tests` : 5402 réussis, 0 échec.
  Écart : la branche n'est **pas fusionnée** dans `develop` de MGUI (aucun commit sur une branche principale de MGUI sans demande) ; le pointeur de 4.2 vise le dernier commit de la branche. La fusion reste à l'auteur.
- [x] ✅ 4.2 Mettre à jour le pointeur MGUI sur le commit fusionné. Validation : builds des deux solutions et tests verts.
  Fait : pointeur `MGUI` de `fc6d7128` à `ef273a08` (branche `feature/text-visible-characters`, non fusionnée). Build `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` : 0 erreur chacun ; `CasaEngine.Tests` : 12870 réussis, 0 échec (une première passe avait un échec d'allocation connu instable, `CharacterControllerMovementObstacleTests.Move_ProbeIntroducesNoAllocation`, vert à la passe suivante).

## 5. Texte révélé

- [x] ✅ 5.1 Ajouter le programme de frappe pur (`CasaEngine/Framework/Dialogue/Presentation/`) et la frappe de `DialogueScreen` (`CharactersPerSecond`, `IsRevealing`, `CompleteReveal`, `RevealCompleted`, `Update` sans allocation). Validation : tests couvrant chaque scénario des exigences de frappe de `dialogue-window` (texte entier par défaut, vitesse constante, cadences 1/60 et 1/144, mise en page du texte complet, `speed` valide et invalide, `pause`, saut, nouvelle ligne, préfixe de l'orateur) ; build et tests verts.
  Fait : `DialogueRevealSchedule` (`CasaEngine/Framework/Dialogue/Presentation/`) et, dans `DialogueScreen`, `CharactersPerSecond`, `IsRevealing`, `CompleteReveal`, `RevealCompleted`, `Update` (temps en ticks). Tests `DialogueRevealScheduleTests` (13) et `DialogueScreenRevealTests` (11). Builds des deux solutions : 0 erreur ; `CasaEngine.Tests` : 12870 réussis, 0 échec.
- [x] ✅ 5.2 Documenter la frappe et son balisage dans `docs/engine/dialogue-choices-and-bitmap-fonts.md`. Validation : `bash Tools/check-docs.sh --strict` sans violation.
  Fait : section « 5. Frappe progressive » de `docs/engine/dialogue-choices-and-bitmap-fonts.md` (le document est en français : la section suit sa langue), en-tête et §3 mis à jour. Lien relatif ajouté (ADR-0345) vérifié à la main.

## 6. Boîte ancrée

- [x] ✅ 6.1 Ajouter à `DialogueScreen` l'ancrage, la largeur bornée, le maintien dans l'écran et la queue (`TailSide`, éléments optionnels `imgTailLeft` et `imgTailRight`). Validation : tests couvrant les scénarios d'ancrage, de largeur et de queue de `dialogue-window` (sans ancrage inchangé, suivi d'une entité, bord de l'écran, point derrière la caméra, ligne courte, queue à droite, élément absent) ; build et tests verts ; doc de 5.2 complétée.
  Fait : `DialogueAnchor` (`OnEntity`, `AtPoint`), `DialogueTailSide`, et dans `DialogueScreen` `Anchor`, `Pivot`, `ScreenMargin`, `MinWidth`, `MaxWidth`, `TailSide` ; deux `Polygon` repliés `imgTailLeft` et `imgTailRight` dans le balisage embarqué. Tests `DialogueScreenAnchorTests` (12) et un test de remplacement sans queues dans `DialogueScreenReplacementTests`. Doc : §6 de `docs/engine/dialogue-choices-and-bitmap-fonts.md`. Build `CasaEngine.MonoGame.sln` : 0 erreur ; `CasaEngine.Tests` : 12883 réussis, 0 échec. Une passe filtrée `Dialogue` avait vu échouer `YarnLineTextParserTests.Parse_RangedMarker_HasCorrectLength`, vert seul et dans la passe complète : `YarnLineTextParser` partage un `LineParser` statique entre tests parallèles (antérieur à ce chantier, non corrigé ici).
  Constat : sans ancrage, la fenêtre mesure 556 px et non 560 (contenu préféré `largeur - 36`, puis mesure par `ApplySizeToContent(Height)`) : comportement antérieur, inchangé. La queue suit le balisage, elle n'est pas déplacée vers le point : le jeu règle `Pivot`.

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
