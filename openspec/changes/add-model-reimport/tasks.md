Plan écrit sur `integration/audit-majors` (`34e10cce8`), approuvé par l'auteur le 2026-12-25. L'exécution commence quand `integration/audit-majors` est fusionnée et envoyée dans `main`, sur une branche dédiée créée depuis `main`. Si les lignes citées ont bougé, les relire d'abord.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Règles de chaque tâche : écrire le test et le voir rouge, coder, le voir vert ; builder `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` ; mettre à jour les documents cités, leur en-tête, `docs/documentation-coverage.md` et ce fichier dans le même commit. Tests ciblés seulement ; fichiers d'essai dans un dossier temporaire du test. Tests graphiques en série. Tailles : M = plusieurs fichiers, L = un système. L'ordre est dans « Ordre et parallèle ».

## 1. Base

- [x] ✅ 1.1 Retenir la source et les produits d'un import (M), D1. Test : `ImportSourceStoreTests`, importer un modèle écrit le suivi ; renommer le modèle garde le lien ; `AssetInfos.json` a les mêmes clés qu'avant ; fichier abîmé ou de version plus récente jamais réécrit ; import annulé puis rétabli : le lien marche. Docs : `docs/architecture/assets.md`, ADR-0513 et index. Commit : `feat(assets): remember the source of an imported model`
- [x] ✅ 1.2 Remplacer un groupe de fichiers, tout ou rien (M), D4 et D5. Test : `FileReplacementTests`, trois fichiers dont le dernier est tenu ouvert : tout est remis à l'octet près ; `AssetInfos.json` tenu : pareil ; annuler et rétablir à l'octet près ; fichier changé entre-temps : refus qui le nomme. Docs : `docs/architecture/assets.md`. Commit : `feat(assets): replace a set of files all or nothing`

### Corrections après la relecture de 1.1 et 1.2 (2026-12-25)

Rapport : `revue-model-reimport-20261225.md`. Un commit par ligne.

- [x] ✅ 1.3 Contenu anormal de `ImportSources.json` (B1) : l'import réussit avec un avertissement, le fichier n'est jamais réécrit ; une source listée deux fois à l'identique est gardée une fois. Commit : `fix(assets): refuse abnormal import source files instead of failing the import`
- [x] ✅ 1.4 Chemin d'origine et git : ligne `import-sources.editor.json*`, répétée après une règle `!` ; `.gitignore` non UTF-8 : chemin non enregistré. Commit : `fix(assets): keep the original path out of git in every gitignore`
- [x] ✅ 1.5 Remplacement : liste des copies, annulation refusée si l'enregistrement a changé, copies effacées après un refus, racine avec séparateur final. Commit : `fix(assets): harden the replacement of a set of files`
- [x] ✅ 1.6 Empreinte des fichiers texte du moteur indépendante des fins de ligne. Commit : `fix(assets): hash engine text files without their line endings`
- [x] ✅ 1.7 Produit créé ou réutilisé dans le suivi. Commit : `feat(assets): record whether an import created each product`
- [x] ✅ 1.8 Copies de `.editor-trash/reimport` ignorées par git. Commit : `fix(assets): keep the reimport copies out of git`

## 2. Calcul du réimport

- [x] ✅ 2.1 Modèle statique (L), D2. Séparer « construire » et « écrire » dans `EditorAssetImportService`. Test : `StaticModelReimportTests`, géométrie changée, identifiants gardés ; matière retouchée gardée et l'autre mise à jour ; matière choisie gardée ; partie ajoutée : numéros des autres inchangés ; image insérée avant une autre : pas d'échange ; matière disparue : fichier gardé ; sans suivi : toutes les matières gardées. Tous les tests d'import existants verts sans modification. Docs : `docs/architecture/models.md`, ADR-0514 et index. Commit : `feat(assets): compute the reimport of a static model`
- [x] ✅ 2.2 Modèle animé (L), D2 et D3. Test : `RiggedModelReimportTests`, mouvement changé et événements gardés ; clip ajouté, renommé, disparu lisible, disparu illisible ; os renommé ; son sur un os disparu : refus ; source `.dae` : même `.glb` converti ; statique devenu animé : refus ; `.gltf` animé qui cite un `.bin` ou une image à part : `.glb` autonome mis à jour, même identifiant ; seul le `.bin` a changé : le modèle est mis à jour ; ancien `.model` dont la géométrie est la copie `.gltf` : désigne le `.glb`, qui se charge, et garde son identifiant ; un autre `.glb` du même nom n'est pas écrasé ; fichier cité absent ou tronqué : refus qui le nomme, sans écriture. Chaque résultat accepté se charge avec `SkinnedMesh.Initialize`. Docs : `docs/architecture/models.md`, `docs/engine/models.md`. Commit : `feat(assets): compute the reimport of a rigged model`

## 3. Dans l'éditeur

- [x] ✅ 3.1 Recharger un modèle en place (L), D6. Relever d'abord tous les détenteurs. Test : `ModelReloadGpuTests`, un modèle statique et un animé dans un monde, une particule et un effet : tous montrent la nouvelle instance ; placement et matières choisies inchangés ; anciennes poignées à zéro. Docs : `docs/architecture/models.md`, ADR-0515 et index. Commit : `feat(models): reload a model where it is used`
- [ ] 🧪 3.2 « Reimport » et « Reimport From... » (L, après 1.1 à 3.1), D5, D7, D9. Test : `ContentBrowserReimportTests`, menu présent sur le modèle et sa source, absent sur une matière ; Play et document non enregistré : refus sans écriture ; une entrée d'historique, annuler et rétablir rechargent ; rechargement en échec : fichiers remis ; source inchangée : aucun historique. Essai sur une copie de `Projects/SkinnedAnimationSample`. Docs : `docs/editor/assets-editor.md`, `content-browser.md`, `models-editor.md`, `docs/tutorials/skinned-character.md`. 🧪 contrôle à l'écran par l'auteur. Commit : `feat(editor): reimport a model from its source`
- [ ] 🧪 3.3 Glisser un fichier du même nom (M, après 3.2), D8. Test : `ContentBrowserImportConflictTests`, les trois réponses ; trois fichiers dont deux en conflit : une question ; `Import File...` pareil ; pendant le Play : `Replace` refusé. Docs : `docs/editor/content-browser.md`, `assets-editor.md`. 🧪 contrôle à l'écran par l'auteur. Commit : `feat(editor): ask before importing a model that is already there`
- [x] ✅ 3.4 `asset.reimport` et MCP (M, après 3.2, parallèle à 3.3), D10. Test : `EditorRemoteAssetCommandsTests` et `EditorMcpServerTests`, résumé, Play, source inconnue, aucun chemin dans la réponse, annulation et rétablissement avec `content_browser`, outil visible par MCP. Docs : `docs/editor/editor-remote-control.md`, `docs/architecture/remote-control-and-automation.md`. Commit : `feat(remote): reimport a model`

**Première livraison ici** : les modèles sont complets. La suite peut attendre.

## 4. Autres types

- [ ] ⏳ 4.1 Image seule (M). Test : même identifiant, sprite et matière montrent la nouvelle image, `.texture` inchangé, annulation. Docs : `docs/editor/assets-editor.md`. Commit : `feat(editor): reimport an image`
- [ ] ⏳ 4.2 Son (M). Test : `.sound` inchangé à l'octet près, nouveau contenu joué, voix en cours arrêtée sans erreur, annulation. Docs : `docs/editor/assets-editor.md`, `audio-editor.md`. Commit : `feat(editor): reimport a sound file`
- [ ] ⏳ 4.3 Carte Tiled (L, après 4.1). Test : carte changée et identifiants gardés ; `.tileset` retouché gardé et signalé ; `.tileset` gardé qui ne convient plus : refus ; jeu de tuiles ajouté et retiré ; annulation. Docs : `docs/editor/tilemaps-editor.md`, `assets-editor.md`. Commit : `feat(editor): reimport a tiled map`

## 5. Validation

- [ ] ⏳ 5.1 À la fin de la première livraison, puis de la suite : build des deux solutions ; suite complète par groupes sous le chien de garde, sans autre `testhost` ; `openspec validate --all` ; `python -I Tools/check_docs.py --strict` ; relecture indépendante du code et des documents. Commit : `docs(openspec): record the validation of the model reimport`
  - Première livraison, validation technique le 2026-12-26 à `40cf619ee` (MGUI `68e40592`) : build des deux solutions, de `CasaEngine.Tests` et de `MGUI.Tests` sans erreur ; suite complète du moteur par groupes sous le chien de garde, 20807 tests sur 20807, `Diagnostics` vide ; tests MGUI non relancés, MGUI identique au lot `5809d9e02` (5601 sur 5601) ; `openspec validate --all` 61 sur 61 ; `bash Tools/check-docs.sh --strict` 0 violation. La relecture indépendante n'est pas attestée ici. Restent les contrôles à l'écran de 3.2 et 3.3, puis la suite (4.1 à 4.3), d'où la case non cochée.

## Points ouverts

Aucun.

## Corrections après la relecture de 8af617f81 (REFUTED)

- ✅ B1. Les documents ouverts suivent un réimport, une annulation et un rétablissement : matières relues et historique vidé, images des aperçus et des textures redécodées, texte en cours de saisie compté comme une modification.
- ✅ B2. Une étape d'historique refusée reste en place, dans l'éditeur et à distance (ADR-0523).
- ✅ B3. La boîte de message défile quand les notes sont nombreuses ; toutes les notes vont dans les logs.
- ✅ B4. Un fichier déposé sous une autre casse pose la question.
- ✅ 5 à 9. Remise en échec, chemins masqués, homonymes déposés ensemble, copie du projet déposée, `geometry_asset_id` anormal.
- ✅ 10. Une étape d'historique refusée pour de bon peut être oubliée depuis l'éditeur (ADR-0523).
- ✅ 11. Un `.glb` converti retouché puis réécrit est nommé dans les notes.

## Réponses de l'auteur (2026-12-25)

- **Q1. Une matière jamais retouchée suit-elle le logiciel 3D ?** Oui. Une matière retouchée dans l'éditeur reste comme elle est (D2, tâche 2.1).
- **Q2. Le chemin du fichier d'origine reste-t-il seulement sur son PC ?** Oui. Il va dans `.casaeditor/import-sources.editor.json`, jamais dans `ImportSources.json` ; un autre PC demande le fichier une fois (D1, tâche 1.1).

## Ordre et parallèle

| Étape | Tâches | Attend | En parallèle |
|---|---|---|---|
| 0 | envoi de `integration/audit-majors` dans `main`, puis de `fix/gltf-missing-buffer` (ADR-0517) | | rien ne commence avant le premier ; 2.1 et 2.2 attendent aussi le second, qui change le même service d'import |
| 1 | 1.1, 1.2, 3.1 | étape 0 | oui, les trois : suivi, écriture des fichiers, rechargement |
| 2 | 2.1 | 1.1, `fix/gltf-missing-buffer` | oui, avec 1.2 et 3.1 si elles ne sont pas finies |
| 3 | 2.2 | 2.1 | non avec 2.1 : même service d'import |
| 4 | 3.2 | 1.1, 1.2, 2.1, 2.2, 3.1 | non : elle réunit tout |
| 5 | 3.3, 3.4 | 3.2 | oui, les deux |
| 6 | 5.1, première livraison | 3.3, 3.4 | non |
| 7 | 4.1, 4.2 | étape 6 | calcul et tests oui ; branchement dans le menu et `GameEditor.cs` l'une après l'autre |
| 8 | 4.3 | 4.1 | oui, avec 4.2, même réserve |
| 9 | 5.1, suite | 4.1 à 4.3 | non |

- Chemin le plus long de la première livraison : 1.1, 2.1, 2.2, 3.2, puis 3.3 ou 3.4, puis 5.1.
- En parallèle, chaque tâche a son worktree et sa branche. Ce fichier, les index et `docs/architecture/assets.md` ou `models.md` sont touchés par plusieurs tâches : fusionner une tâche à la fois.
- Une seule exécution de tests graphiques à la fois sur la machine, donc 3.1 ne partage pas ce moment avec une autre tâche.
- Pas d'autre chantier en même temps sur `GameEditor.cs` ou `ContentBrowserPanel` pendant 3.1 à 3.4.

## Constat à part, traité : `.gltf` animé sans son `.bin`

L'import copiait seulement le `.gltf`, et le modèle animé ne se chargeait pas. L'auteur a décidé le 2026-12-25 qu'il est converti en un `.glb` autonome à l'import : ADR-0517, branche `fix/gltf-missing-buffer` (`4a3001491`), en relecture. Un modèle déjà importé garde sa géométrie cassée jusqu'au réimport, qui la répare (2.2).
