Plan écrit sur `integration/audit-majors` (`34e10cce8`), à approuver par l'auteur. À exécuter sur une branche dédiée créée depuis `main` après la fusion de `integration/audit-majors`. Si les lignes citées ont bougé, les relire d'abord.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Règles de chaque tâche : écrire le test et le voir rouge, coder, le voir vert ; builder `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` ; mettre à jour les documents cités, leur en-tête, `docs/documentation-coverage.md` et ce fichier dans le même commit. Tests ciblés seulement ; fichiers d'essai dans un dossier temporaire du test. Tests graphiques en série. Tailles : M = plusieurs fichiers, L = un système. Les tâches se suivent, sauf indication.

## 1. Base

- [ ] ⏳ 1.1 Retenir la source et les produits d'un import (M), D1. Test : `ImportSourceStoreTests`, importer un modèle écrit le suivi ; renommer le modèle garde le lien ; `AssetInfos.json` a les mêmes clés qu'avant ; fichier abîmé ou de version plus récente jamais réécrit ; import annulé puis rétabli : le lien marche. Docs : `docs/architecture/assets.md`, ADR-0513 et index. Commit : `feat(assets): remember the source of an imported model`
- [ ] ⏳ 1.2 Remplacer un groupe de fichiers, tout ou rien (M), D4 et D5. Test : `FileReplacementTests`, trois fichiers dont le dernier est tenu ouvert : tout est remis à l'octet près ; `AssetInfos.json` tenu : pareil ; annuler et rétablir à l'octet près ; fichier changé entre-temps : refus qui le nomme. Docs : `docs/architecture/assets.md`. Commit : `feat(assets): replace a set of files all or nothing`

## 2. Calcul du réimport

- [ ] ⏳ 2.1 Modèle statique (L), D2. Séparer « construire » et « écrire » dans `EditorAssetImportService`. Test : `StaticModelReimportTests`, géométrie changée, identifiants gardés ; matière retouchée gardée et l'autre mise à jour ; matière choisie gardée ; partie ajoutée : numéros des autres inchangés ; image insérée avant une autre : pas d'échange ; matière disparue : fichier gardé ; sans suivi : toutes les matières gardées. Tous les tests d'import existants verts sans modification. Docs : `docs/architecture/models.md`, ADR-0514 et index. Commit : `feat(assets): compute the reimport of a static model`
- [ ] ⏳ 2.2 Modèle animé (L), D2 et D3. Test : `RiggedModelReimportTests`, mouvement changé et événements gardés ; clip ajouté, renommé, disparu lisible, disparu illisible ; os renommé ; son sur un os disparu : refus ; source `.dae` : même `.glb` converti ; statique devenu animé : refus. Chaque résultat accepté se charge avec `SkinnedMesh.Initialize`. Docs : `docs/architecture/models.md`, `docs/engine/models.md`. Commit : `feat(assets): compute the reimport of a rigged model`

## 3. Dans l'éditeur

- [ ] ⏳ 3.1 Recharger un modèle en place (L), D6. Relever d'abord tous les détenteurs. Test : `ModelReloadGpuTests`, un modèle statique et un animé dans un monde, une particule et un effet : tous montrent la nouvelle instance ; placement et matières choisies inchangés ; anciennes poignées à zéro. Docs : `docs/architecture/models.md`, ADR-0515 et index. Commit : `feat(models): reload a model where it is used`
- [ ] ⏳ 3.2 « Reimport » et « Reimport From... » (L, après 1.1 à 3.1), D5, D7, D9. Test : `ContentBrowserReimportTests`, menu présent sur le modèle et sa source, absent sur une matière ; Play et document non enregistré : refus sans écriture ; une entrée d'historique, annuler et rétablir rechargent ; rechargement en échec : fichiers remis ; source inchangée : aucun historique. Essai sur une copie de `Projects/SkinnedAnimationSample`. Docs : `docs/editor/assets-editor.md`, `content-browser.md`, `models-editor.md`, `docs/tutorials/skinned-character.md`. 🧪 contrôle à l'écran par l'auteur. Commit : `feat(editor): reimport a model from its source`
- [ ] ⏳ 3.3 Glisser un fichier du même nom (M, après 3.2), D8. Test : `ContentBrowserImportConflictTests`, les trois réponses ; trois fichiers dont deux en conflit : une question ; `Import File...` pareil ; pendant le Play : `Replace` refusé. Docs : `docs/editor/content-browser.md`, `assets-editor.md`. 🧪 contrôle à l'écran par l'auteur. Commit : `feat(editor): ask before importing a model that is already there`
- [ ] ⏳ 3.4 `asset.reimport` et MCP (M, après 3.2, parallèle à 3.3), D10. Test : `EditorRemoteAssetCommandsTests` et `EditorMcpServerTests`, résumé, Play, source inconnue, aucun chemin dans la réponse, annulation et rétablissement avec `content_browser`, outil visible par MCP. Docs : `docs/editor/editor-remote-control.md`, `docs/architecture/remote-control-and-automation.md`. Commit : `feat(remote): reimport a model`

**Première livraison ici** : les modèles sont complets. La suite peut attendre.

## 4. Autres types

- [ ] ⏳ 4.1 Image seule (M). Test : même identifiant, sprite et matière montrent la nouvelle image, `.texture` inchangé, annulation. Docs : `docs/editor/assets-editor.md`. Commit : `feat(editor): reimport an image`
- [ ] ⏳ 4.2 Son (M). Test : `.sound` inchangé à l'octet près, nouveau contenu joué, voix en cours arrêtée sans erreur, annulation. Docs : `docs/editor/assets-editor.md`, `audio-editor.md`. Commit : `feat(editor): reimport a sound file`
- [ ] ⏳ 4.3 Carte Tiled (L, après 4.1). Test : carte changée et identifiants gardés ; `.tileset` retouché gardé et signalé ; `.tileset` gardé qui ne convient plus : refus ; jeu de tuiles ajouté et retiré ; annulation. Docs : `docs/editor/tilemaps-editor.md`, `assets-editor.md`. Commit : `feat(editor): reimport a tiled map`

## 5. Validation

- [ ] ⏳ 5.1 À la fin de la première livraison, puis de la suite : build des deux solutions ; suite complète par groupes sous le chien de garde, sans autre `testhost` ; `openspec validate --all` ; `bash Tools/check-docs.sh --strict` ; relecture indépendante du code et des documents. Commit : `docs(openspec): record the validation of the model reimport`

## Points ouverts

- **Q1. Une matière que tu n'as jamais retouchée doit-elle suivre ton logiciel 3D ?** Exemple : tu changes le rouge du manteau dans le `.glb`. Conseil : oui. Une matière retouchée dans l'éditeur reste comme tu l'as faite. Si non : aucune matière existante ne change jamais (2.1 plus simple). Le plan est écrit avec « oui ».
- **Q2. Le chemin de ton fichier d'origine peut-il rester seulement sur ton PC ?** Exemple : `D:\Art\hero.glb`. Conseil : oui. Tes dossiers ne partent pas dans le dépôt, et sur un autre PC l'éditeur demande le fichier une fois. Si non : le chemin va dans `ImportSources.json` avec le reste (1.1). Le plan est écrit avec « oui ».
