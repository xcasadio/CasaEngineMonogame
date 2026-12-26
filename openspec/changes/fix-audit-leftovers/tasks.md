Plan écrit sur `56f758009`. À exécuter sur une branche dédiée créée depuis `main`, après approbation de l'auteur.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Règles de chaque tâche : écrire le test et le voir rouge, corriger, le voir vert ; builder `CasaEngine.MonoGame.sln`, et aussi `CasaEngine.Editor.MonoGame.sln` pour les voies D, G et I ; mettre à jour les documents cités, leur en-tête, la ligne du système dans `docs/documentation-coverage.md` et ce fichier dans le même commit. Tests ciblés seulement (`dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter ...`).

Les voies A à I sont parallélisables : aucun fichier commun, sauf `tasks.md` et `docs/documentation-coverage.md`, sur des lignes distinctes. Dans une voie, suivre l'ordre.

## 1. Voie A : monde en attente

- [x] ✅ 1.1 S01-D1, le dernier monde demandé gagne. Test : `GameManagerResumeWorldTests`, un nom en attente puis un monde donné : `PendingWorldToLoad` vide. Docs : `docs/engine/application-and-game-loop.md`. Commit : `fix(application): forget the pending world name when a world is given`

## 2. Voie B : vues

- [x] ✅ 2.1 S03-D1, plus de quatre vues en écran partagé (dépend de Q1). Test : `ViewLayoutAreaTests`, cinq vues : exception claire, aucune vue modifiée. Docs : `docs/engine/cameras-and-views.md`. Commit : `fix(rendering): refuse more than four split screen views with a clear error`
- [x] ✅ 2.2 S03-D2, échelle de rendu stable. Test `[GpuFact]`, en série : plusieurs dessins à 0,5 gardent la même taille ; échelle 1 inchangée. Docs : `docs/engine/cameras-and-views.md`, `docs/architecture/cameras-and-views.md`. Commit : `fix(rendering): keep the requested size of a scaled render target`

## 3. Voie C : entrée

- [x] ✅ 3.1 S04-D1, molette et changement de cible. Test : `InputRouterTests`, molette tournée hors de la vue puis retour : delta nul ; même cas pour le repli. Docs : `docs/engine/input.md`, `docs/architecture/input.md`. Commit : `fix(input): forget the wheel state of a target the pointer left`

## 4. Voie D : volumes de collision

- [x] ✅ 4.1 S05-D1, axe vertical négatif. Test : grille de hauteurs en `-UnitY`, rouge avant ; `+UnitY` inchangé. Docs : `docs/engine/physics-and-collision.md`, `docs/architecture/physics-and-collision.md`. Commit : `fix(physics): honour a negative up axis in the height grid`
- [x] ✅ 4.2 S15-D27, profil de collision inconnu. Test : à côté de `SimulationSpaceLoweringTests`, profil absent : corps `Trigger`, un avertissement qui nomme le profil. Docs : les deux documents de 4.1, `docs/architecture/sprites.md`. Commit : `fix(physics): fall back to the trigger profile when a sprite names an unknown one`
- [ ] 🧪 4.3 S15-D1, cercle dessiné par l'éditeur. Test : centre dessiné égal au centre physique. Docs : `docs/editor/sprites-editor.md`, `docs/architecture/sprites.md`. Contrôle visuel par l'auteur. Commit : `fix(editor): draw the collision circle of a sprite where its body is`

## 5. Voie E : catalogue d'assets

- [x] ✅ 5.1 S09-D2, homonymes. Test : `AssetCatalogTests`, supprimer puis renommer un des deux homonymes : l'autre reste trouvé par son nom. Docs : `docs/engine/assets.md`. Commit : `fix(assets): keep the name of a homonym when an asset is removed or renamed`

## 6. Voie F : environnement

- [ ] 🧪 6.1 S11-D14, cubemap linéaire. Test `[GpuFact]`, en série, avec un petit `.hdr` temporaire : les deux drapeaux sont vrais. Docs : `docs/engine/environment-and-sky.md`. Contrôle visuel par l'auteur. Commit : `fix(rendering): tell the shaders that an hdr environment is linear`

## 7. Voie G : animation squelettique

- [x] ✅ 7.1 S14-D1, couches sous un graphe et par `Advance`. Test : `AnimationControllerTests`, temps de la couche dans les deux cas. Docs : `docs/engine/skeletal-animation.md`, `docs/architecture/skeletal-animation.md`. Commit : `fix(animation): advance the layers under a graph and with Advance`
- [x] ✅ 7.2 S14-D2, fondu en pause. Test : `AnimationControllerTests`, pause : poids du fondu fixe ; clip source terminé : le fondu continue. Docs : les mêmes. Commit : `fix(animation): stop the cross fade while the controller is paused`
- [ ] 🧪 7.3 S14-D4, déplacement racine de l'aperçu. Test : fonction pure, demi-tour puis quart de tour. Docs : `docs/editor/skeletal-animation-editor.md`. Contrôle visuel par l'auteur. Commit : `fix(editor): move the previewed character the way it faces`
- [ ] 🧪 7.4 S14-D3, événements de l'aperçu (dépend de Q2). Test : `AnimationClipPreviewPanelTests`, événement franchi, boucle comprise. Docs : `docs/editor/skeletal-animation-editor.md`. Commit : `fix(editor): show the events the clip preview plays`

## 8. Voie H : cartes de tuiles

- [x] ✅ 8.1 S17-D2, tuile cassable d'un autre tileset. Test : deux tilesets, tuile cassable du second. Docs : `docs/engine/tilemaps.md`. Commit : `fix(tilemap): look for a breakable tile in its own tileset`
- [x] ✅ 8.2 S17-D3, tuile automatique dans un calque à tri dynamique (dépend de Q3). Test : `TileMapComponentDynamicSortedLayerTests`, plusieurs dessins : aucune exception, un seul avertissement. Docs : `docs/engine/tilemaps.md`. Commit : `fix(tilemap): survive an auto tile in a dynamically sorted layer`

## 9. Voie I : éditeur et automatisation

- [x] ✅ 9.1 S28-D3, historique d'un document `Animation2d` fermé. Test : unitaire avec `UninitializedGameEditor`, ou `--document-undo-smoke` étendu à ce document. Docs : `docs/editor/editor-shell.md`. Commit : `fix(editor): drop the history of a closed 2d animation document`
- [x] ✅ 9.2 S32-D1 et S28-D5, code de sortie (dépend de Q4). Test : `EditorAutomationOutcomeTests`, chaque famille d'étape échouée donne 1, un échec suivi de plus de 256 lignes donne 1, un parcours normal donne 0. Docs : `docs/editor/editor-remote-control.md`, `docs/architecture/remote-control-and-automation.md`, `docs/architecture/editor-shell.md`, ADR et index `docs/decisions/README.md`. Commit : `fix(editor): report every failed automation step in the exit code` — ADR-0480 et son index écrits après la relecture, avec la correction du play smoke et du délai
- [x] ✅ 9.3 S32-D2, fichier d'un son rendu. Test : empreinte du fichier avant et après `--document-undo-smoke`, sur une copie de projet sous `E:/temp-ai`. Docs : `docs/editor/editor-remote-control.md`. Commit : `fix(editor): restore the sound file after the document undo smoke run`

## 10. Validation finale unique

- [ ] 🧪 10.1 Une fois toutes les voies réunies : build des deux solutions ; suite complète par groupes sous le chien de garde (`Tools/test-resources/run-test-groups.sh`, un groupe par dossier de `CasaEngine.Tests`, graphiques en série, aucun autre `testhost` en cours) ; `openspec validate --all` ; `python -I Tools/check_docs.py --strict` ; relecture indépendante. Commit : `docs(openspec): record the validation of the audit leftovers`

Validation : 2026-12-25, sur `78b44469c` (`integration/audit-leftovers` ; `origin/main` `56f758009` inclus). Les deux solutions compilent. Suite complète par `Tools/test-resources/run-test-groups.sh`, 39 groupes : 19649 réussis, 0 échec, 0 ignoré ; le groupe `Diagnostics` n'a aucun test. Aucun arrêt par le chien de garde (pics : 18 objets USER, 17 GDI). Référence 19537 (`2e6d58e79`), écart +112 : +51 venus d'`origin/main` (action `SetVisible`, dont 2 cas pilotés par le catalogue des actions) ; +61 de `fix-audit-leftovers` et `remove-unused-ai-code` (68 cas ajoutés, dont 7 sur les types et rayons retirés, moins 7 cas de l'ancien code de sortie remplacés). Le retrait de l'IA n'a supprimé aucun test. `openspec validate --all` passe ; contrôle des documents avec `--strict` : 0 violation, par la version rapide du script (`check_docs_fast.py`), pas par `Tools/check-docs.sh`. Reste en 🧪 : les corrections faites après la relecture (`e75a3b4e9`, `639ec53d9`, `d545e1ab6`) n'ont pas eu de relecture indépendante.

## Points ouverts

- Q1, S03-D1 : exception claire au-delà de quatre vues, ou grille plus grande ? Conseil : l'exception ; la grille est une fonction nouvelle.
- Q2, S14-D3 : corriger l'aperçu seul, ou faire émettre les événements par les graphes, ce qui change ADR-0444 et le jeu ? Conseil : l'aperçu seul.
- Q3, S17-D3 : ne pas dessiner la tuile automatique, avec un avertissement, ou dessiner ses quatre quarts avec la même clé de tri ? Conseil : l'avertissement, plus petit et sans risque ; la tuile reste invisible dans ce calque.
- Q4, S32-D1 : toute étape demandée et non faite donne le code 1, panneau inconnu compris ? Conseil : oui. Un test actuel, qui attend 0 pour un panneau inconnu, change.
- Q5, S09-D2 : ajouter aussi la recherche par nom et type ? Conseil : pas maintenant, c'est une nouvelle API.
- Réponses de l'auteur (2026-12-25), plan approuvé avec tous les conseils ci-dessus, sans aucun `[Obsolete]` (ce qui est inutile est supprimé) : Q1 = erreur claire au-delà de quatre vues ; Q2 = corriger l'aperçu seul ; Q3 = la tuile automatique est ignorée avec un avertissement ; Q4 = toute étape demandée et non faite donne le code 1 ; Q5 = pas de recherche par nom et type.
- Numéro de l'ADR de 9.2 : à prendre au moment du commit. Le prochain libre sur `origin/main` est 0464, mais une branche d'union non fusionnée utilise déjà 0464 à 0483, et le changement `remove-unused-ai-code` en demande un aussi.
