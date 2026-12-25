Plan écrit sur `56f758009`. À exécuter sur une branche dédiée créée depuis `main`, après approbation de l'auteur, et après `fix-audit-leftovers` (voie D) et `remove-unused-ai-code` (voies C et F).

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Règles de chaque tâche : écrire le test et le voir rouge, corriger, le voir vert ; builder `CasaEngine.MonoGame.sln`, et aussi `CasaEngine.Editor.MonoGame.sln` pour les voies D et G ; mettre à jour les documents cités, leur en-tête, la ligne du système dans `docs/documentation-coverage.md` et ce fichier dans le même commit. Tests ciblés seulement (`dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter ...`).

Les voies A à H sont parallélisables : aucun fichier commun, sauf `tasks.md` et `docs/documentation-coverage.md`, sur des lignes distinctes. Dans une voie, suivre l'ordre.

## 1. Voie A : cutscenes

- [ ] ⏳ 1.1 S22-D1 et S22-D2, valeurs mal écrites (M). Test : `CutsceneAssetJsonSerializerTests`, `blend_mode` inconnu et valeur du mauvais type pour chaque action citée : chargement sans exception, erreur de validation qui nomme la clé ; clés absentes : valeurs par défaut inchangées. Docs : `docs/editor/cutscene-editor.md`, `docs/engine/cutscenes.md`. Commit : `fix(cutscenes): report a malformed value of an action by its key`

## 2. Voie B : dialogues

- [ ] ⏳ 2.1 S23-D1 et S23-D3, erreurs Yarn visibles (S, dépend de Q1). Test : `YarnDialogueRunnerTests` et `YarnLineTextParserTests` : un choix écrit une erreur, un balisage faux un avertissement avec le texte de la ligne, une commande sans gestionnaire un avertissement. Docs : `docs/engine/dialogue-and-fonts.md`, `docs/engine/yarn_spinner_integration.md`, `docs/architecture/dialogue-and-fonts.md`. Commit : `fix(dialogue): log the choices, markup and commands the runner cannot handle`
- [ ] ⏳ 2.2 S23-D2, propriétaire de `DialogueService` (S). Pas de test : documentation seule. Docs : note datée dans ADR-0022, `docs/engine/dialogue-and-fonts.md` : le jeu crée le service et le ferme au changement de monde. Commit : `docs(dialogue): state that the game owns the dialogue service`

## 3. Voie C : messages du monde

- [ ] ⏳ 3.1 S26-D1, messages différés livrés par le monde (M). Test : nouveau `WorldDelayedMessageTests` : livré une fois à l'échéance, pas avant ; monde en pause : pas livré ; délai demandé après `Clear` : respecté ; récepteur qui renvoie un message différé : pas de boucle. Docs : ADR nouveau, `docs/engine/ai-decision.md`, `docs/engine/world-message-bus-migration-notes.md`. Commit : `fix(world): deliver the delayed messages from the world update`

## 4. Voie D : éditeur

- [ ] ⏳ 4.1 S24-D9, écran illisible (S). Test : JSON cassé, puis `source_xaml_file` absent : un avertissement qui nomme le fichier. Docs : `docs/editor/ui-screens-editor.md`. Commit : `fix(editor): say why a UI screen does not open`
- [ ] ⏳ 4.2 S28-D10, projets récents (S). Test : dossiers temporaires, même liste depuis deux dossiers courants ; ancien fichier repris et conservé ; écriture impossible : avertissement. Docs : `docs/editor/editor-shell.md`, `docs/architecture/editor-shell.md`. Commit : `fix(editor): keep the recent projects with the user preferences`
- [ ] ⏳ 4.3 S24-D3 et S24-D4, export PNG et résolution de l'aperçu (M, dépend de Q2). Test `[GpuFact]`, en série : cadre décalé dans une fenêtre, l'image contient le cadre ; fichier plus long remplacé en entier. S24-D4 : texte de la spec seul, relu contre `UIScreenPreviewPanel`. Docs : `docs/editor/ui-screens-editor.md`. Contrôle visuel par l'auteur. Commit : `fix(editor): export the preview frame of a UI screen`
- [ ] ⏳ 4.4 S28-D15, options de lancement (M). Test : `EditorAutomationOptionsTests` et `EditorAutomationOutcomeTests` : option inconnue, valeur absente ou illisible : avertissement ; code 1 seulement en automatisation. Docs : `docs/editor/editor-shell.md`, `docs/architecture/editor-shell.md`, `docs/editor/editor-remote-control.md`. Commit : `fix(editor): report the start options it cannot read`
- [ ] ⏳ 4.5 S28-D20, copie et collage muets (S). Test : l'écriture dans le presse-papiers passée en délégué qui lève : un avertissement ; contenu collé invalide : un avertissement. Docs : `docs/architecture/editor-shell.md`. Commit : `fix(editor): warn when a copy or a paste fails`
- [ ] ⏳ 4.6 S28-D19, S28-D24 et S28-D25, allocations de la timeline (S). Test : `AllocationWindow` sur les textes de la règle et sur le survol : zéro après le premier passage ; tests `Timeline*Tests` verts. Docs : `docs/architecture/editor-shell.md`. Commit : `perf(editor): stop allocating while a timeline is drawn or hovered`

## 5. Voie E : interface du moteur

- [ ] ⏳ 5.1 S24-D8, image introuvable (S). Test : `CasaUIAssetProviderTests`, deux demandes du même nom : un seul avertissement. Docs : `docs/engine/casaengine-mgui-backend.md`. Commit : `fix(ui): warn once for a UI image that does not load`
- [ ] ⏳ 5.2 S24-D6, recherche de vue (S). Test : `ViewRenderHostTests`, `AllocationWindow` : zéro. Docs : aucune, vérifier le diff. Commit : `perf(ui): look for the view without a closure`
- [ ] ⏳ 5.3 S24-D7, allocations au dessin (M). Test `[GpuFact]`, en série : `DesktopFrameGpuAllocationTests` étendu au dégradé, au cercle en primitives, à l'ellipse et au masque ; pixels de référence inchangés. Docs : `docs/engine/casaengine-mgui-backend.md`. Commit : `perf(ui): reuse the draw settings and the point buffers`

## 6. Voie F : voisinage des agents

- [ ] ⏳ 6.1 S25-D11 et S25-D12, allocations du voisinage (S). Test : dans `CasaEngine.Tests/AI/Navigation`, `AllocationWindow` : zéro à la deuxième mise à jour avec des agents ; voisins trouvés inchangés, cellule vidée comprise. Docs : `docs/engine/ai-navigation.md`, `docs/architecture/ai-navigation.md`. Commit : `perf(ai): reuse the neighbour lists of the steering agents`

## 7. Voie G : gizmo

- [ ] ⏳ 7.1 S29-D6, états graphiques rendus (S). Test `[GpuFact]`, en série : les trois états après `Draw` sont ceux d'avant. Docs : `docs/architecture/world-editing.md`. Commit : `fix(gizmo): restore the graphics states after the draw`

## 8. Voie H : projet d'exemple

- [ ] ⏳ 8.1 S33-D3, bloc inutile de `SandBoxGame.Draw` (S). Pas de test : aucun projet de test ne couvre ce programme ; le lancer une fois. Docs : `docs/engine/demos-and-samples.md`. Commit : `chore(samples): remove the unused effect drawing of SandBoxGame`

## 9. Validation finale unique

- [ ] ⏳ 9.1 Une fois toutes les voies réunies : build des deux solutions ; suite complète par groupes sous le chien de garde (`Tools/test-resources/run-test-groups.sh`, graphiques en série, aucun autre `testhost` en cours) ; `openspec validate --all` ; `bash Tools/check-docs.sh --strict` ; relecture indépendante. Commit : `docs(openspec): record the validation of the editor and UI majors`

## Points ouverts

- Q1, S23-D1 : après l'erreur sur un choix Yarn, laisser la boîte ouverte, ou arrêter aussi le dialogue ? Conseil : arrêter ; sinon le dialogue attend une réponse que personne ne peut donner. Sans réponse : signaler seulement.
- Q2, S24-D3 : quand le zoom ou le défilement cache une partie de l'écran, exporter la partie visible avec un avertissement, ou l'écran entier ? Conseil : la partie visible avec un avertissement ; l'écran entier demande un second dessin, plus long à faire.
- Écartés S24-D5 et S29-D7 : d'accord pour les laisser ? Conseil : oui, tant qu'aucune mesure ne montre une gêne.
- Numéro de l'ADR de 3.1 : à prendre au moment du commit, d'autres changements en demandent un.
