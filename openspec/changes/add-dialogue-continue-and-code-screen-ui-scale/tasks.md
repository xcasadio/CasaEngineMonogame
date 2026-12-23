# Tasks

Changement proposé le 2026-12-23, en attente de l'approbation et du lancement de l'auteur, avec les réponses aux questions O1 à O9 de `design.md` (les specs suivent les recommandations). Branche `chantier/dialogue-continue-and-ui-scale`, créée depuis `main` = `59e3f0065`. Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Builds : `dotnet build CasaEngine.MonoGame.sln` et, si `CasaEngine.EditorServices` est touché, `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.

## 1. Vérifications et ADR

- [ ] ⏳ 1.1 Lever les points non mesurés : (1) confirmer par un test (vue modale non enregistrée, entrée de repli posée) que le jeu reçoit un clavier vide (`InputRouter.cs:179-185`, `InputComponent.cs:79-83`) ; (2) lister les écrans dérivés de `XamlUIScreenBase` montrés par les 10 projets `ScaleUI` et ceux qui lisent déjà `Submit` ou les mêmes touches (O1, O7) ; (3) lire l'effet de `MGDesktop.EffectiveDpiScale` sur le dessin (O4) ; (4) vérifier que `UINavigationInput` suspendu n'appelle pas `SubmitOrCancelPressed` (O9). Validation : constats écrits sous la tâche avec fichier:ligne ; commit `docs(openspec): record the checks of the dialogue continue and UI scale change`.
- [ ] ⏳ 1.2 Écrire ADR-0364 (action « continuer » de la boîte de dialogue, options (a) et (b), décisions 1 à 4) et ADR-0365 (échelle de conception de tout écran, décisions 5 et 6), modèle `docs/decisions/template.md`, section « How modern engines do it » relue dans une documentation officielle citée, statut `Proposed` ; index `docs/decisions/README.md`. Validation : `bash Tools/check-docs.sh --strict` (ou liens vérifiés à la main s'il dépasse le temps, écrit sous la tâche) ; commit `docs(decisions): propose the dialogue continue action and the design scale of every screen`.

## 2. Échelle de conception de tout écran

- [ ] ⏳ 2.1 `UIRoot` reçoit la résolution de conception (source de `GameManager.DesignResolutionOf`) et calcule le facteur dans `RunFrame` avant `NotifyScreenBounds` ; `XamlUIScreenBase` expose le facteur, un rappel de changement et le choix de le suivre (O7) ; un écran qui le suit applique `MGWindow.Scale` et sa position en pixels de conception, refuse une fenêtre placée par alignement. `DataDrivenScreen` lit la même source, comportement inchangé. Validation : tests `CasaEngine.Tests/UI/` couvrant les scénarios de `ui-screen-design-scale` (vue en couches k = 3, sans `ScaleUI`, fenêtre agrandie, écran de code à la conception, écran existant inchangé, écran gelé informé) ; tests existants `DataDrivenScreen*` verts ; aucune allocation par image ; build et tests verts ; commit `feat(ui): give every screen the design scale of its view`.
- [ ] ⏳ 2.2 `DialogueScreen` suit l'échelle : bornes, marge, placement sans ancrage, pivot, queue et animation en pixels de conception ; échelle dessinée = facteur × échelle du balisage (O8). Validation : tests `CasaEngine.Tests/Dialogue/` (scénarios « Boîte de dialogue à l'échelle de conception » : ancrée à 3, facteur 1 inchangé, remplacement à 2) ; tests `DialogueScreen*` existants verts ; build et tests verts ; commit `feat(dialogue): draw the dialogue box at the design scale`.
- [ ] ⏳ 2.3 Documenter l'échelle de tout écran dans `docs/engine/data-driven-screens.md` (section des écrans écrits en code) et le §6 de `docs/engine/dialogue-choices-and-bitmap-fonts.md`. Validation : `bash Tools/check-docs.sh --strict` ; commit `docs(engine): describe the design scale of screens written in code`.

## 3. Action « continuer » de la boîte

- [ ] ⏳ 3.1 Variante du crochet de `UINavigationInput` qui reçoit l'action (O6) ; dans `UIRoot`, vidéos d'abord puis écran du dessus qui accepte « continuer » (interface optionnelle) ; dans `DialogueScreen`, `ContinueOnSubmit` (défaut selon O1), `ContinueRequested`, `Closed`, règle de la décision 2. Validation : tests couvrant chaque scénario de `dialogue-continue-input` sauf la démo et la boîte non modale (frappe, ligne entière avec et sans abonné, choix, animation, écran qui n'est pas au-dessus, désactivation, fermeture animée et immédiate, un appui tenu compté une fois) par `UIRoot.RunFrame` et des états injectés ; test existant du saut des vidéos vert ; aucune allocation par appui ; build et tests verts ; commit `feat(dialogue): let the dialogue box continue on the UI submit action`.
- [ ] ⏳ 3.2 Seulement si O2 confirme le besoin : `IsModal` réglable à la construction, vrai par défaut ; non modale, pas de consommation de `Submit`. Validation : tests des scénarios « Boîte non modale en option » ; build et tests verts ; commit `feat(dialogue): allow a non-modal dialogue box`. Sinon, tâche retirée avec la raison écrite.
- [ ] ⏳ 3.3 Selon O5 : aide de liaison avec `YarnDialogueRunner` (suite sur `ContinueRequested`, fermeture à l'arrêt). Validation : tests dans `CasaEngine.Tests/Dialogue/` ; build et tests verts ; commit `feat(dialogue): bind the dialogue box to the Yarn runner`.
- [ ] ⏳ 3.4 Documenter l'action « continuer », le signal de fermeture et la limite sans mapping d'UI (O3) dans `docs/engine/dialogue-choices-and-bitmap-fonts.md` (§8 corrigé : la démo ne lit plus les périphériques). Validation : `bash Tools/check-docs.sh --strict` ; commit `docs(engine): describe the dialogue continue action`.

## 4. Démo

- [ ] ⏳ 4.1 `WorldDialogueDemo` : mapping d'UI qui lie `Submit`, plus aucune lecture des périphériques pour la bulle ; une vue `LayeredIntegerFit` avec `ScaleUI` (démo existante étendue ou projet d'exemple) montre la bulle à l'échelle du décor à deux tailles de fenêtre. Validation : démo lancée, observations notées (frappe terminée, ligne suivante, fermeture, échelle à deux tailles) ; reste 🧪 jusqu'à la recette de l'auteur ; commit `feat(demos): drive the dialogue bubble through the UI submit action`.

## 5. Intégration

- [ ] ⏳ 5.1 Builds complets des deux solutions, suite de tests complète, `openspec validate --all`, revue par l'agent `verifier` (action `independent-review`). Validation : sorties et verdict notés sous la tâche ; commit `docs(openspec): record the integration of the dialogue continue and UI scale change`.

## Workflow follow-up

- Recette de l'auteur sur la démo (4.1 en 🧪 jusque-là).
- ADR-0364 et ADR-0365 de `Proposed` à `Accepted` après la recette.
- `openspec archive add-dialogue-continue-and-code-screen-ui-scale` après la fusion, après celui de `add-world-anchored-dialogue-and-screen-input-policy`.
