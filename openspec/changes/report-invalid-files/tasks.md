Branche `fix/truthful-remote-and-invalid-files`, depuis `plan/retrodoc-d-to-i`, partagée avec `make-remote-answers-truthful`. **Plan approuvé par l'auteur le 2027-01-01.** ▶ : faisable tout de suite, seule, sans décision.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : relire les points sur le `main` du jour ; un test rouge par point, avec un fichier invalide écrit par le test ; les deux solutions compilent ; tests du système verts ; documents, ligne de couverture et ce fichier dans le commit.

## 1. Contenu perdu

- [x] ✅ 1.1 ▶ Refuser un émetteur invalide, et corriger le message de version des particules et des dialogues (S19-D2, S19-D18, S23-D5, D1).
  Fichiers : `ParticleEffectAssetJsonSerializer.cs`, `DialogueAssetJsonSerializer.cs`. Docs : `particles.md`, `dialogue-and-fonts.md`. Commit : `fix(assets): refuse an invalid particle emitter instead of dropping it`.
- [x] ✅ 1.2 Refuser les valeurs inconnues et les propriétés non publiques (S09-D15, S06-D6, S09-D23, D2, D3).
  Fichiers : `JsonHelper.cs`, `SerializedProperties.cs`, `CharacterControllerSettings.cs`. Test rouge : `SerializedPropertiesTests`, options multiples comprises. Docs : `component-persistence.md`, ADR et index. Commit : `fix(serialization): refuse unknown enum values and non-public properties`.
  Fait (ADR-0625) : `GetEnum` refuse aussi, pour l'état du personnage (`CharacterControllerStateSnapshot.cs`, cité par S06-D6). Vérifié en lecture seule sur `D:/development/repo` le 2027-01-01 : aucun fichier d'asset ni script ne serait refusé.
- [x] ✅ 1.3 Importer les groupes Tiled (S17-D14, S17-D15, D4, Q1).
  Fichiers : `TiledMapImporter.cs`. Test rouge : groupe, groupe dans un groupe, calque d'objets, tuile sans `gid`, en JSON et en XML. Docs : `tilemaps.md`, `tilemaps-editor.md`. Commit : `feat(tilemap): import the layers of a Tiled group`.
  Fait le 2027-01-01. Écart avec D4, accord du coordinateur : les calques d'objets restent importés (ceux de premier niveau l'étaient déjà), ceux des groupes compris, avec un avertissement unique. Les tests XML et JSON sont dans `TiledMapGroupImportTests.cs`.

## 2. Erreur locale

- [x] ✅ 2.1 Démarrer l'entité sans son animation (S16-D7, S16-D11, D5) ; un second chargement ne double plus la liste.
  Fichiers : `AnimatedSpriteComponent.cs`. Commit : `fix(animation2d): start an entity whose animation file is missing`.
  Fait le 2027-01-01 : les clés absentes `color`, `sprite_effect` et `animations` sont nommées par un avertissement et prennent leur défaut (S16-D11).
- [x] ✅ 2.2 Garder un son dont un réglage est invalide, et ne plus relire un son illisible (S20-D2, S20-D4, D5).
  Fichiers : `SoundAsset.cs`, `AssetContentManagerAudioClipProvider.cs`. Docs : `audio.md`. Commit : `fix(audio): keep a sound that has one invalid setting`.
  Fait le 2027-01-01 : un son illisible est relu quand la date de son fichier change.
- [x] ✅ 2.3 Écrire une erreur de shader une seule fois (S12-D2, D5).
  Fichiers : `ShaderVariantLibrary.cs`. Commit : `fix(shaders): log a failed variant once`.
  Fait le 2027-01-01 : test graphique `ShaderVariantLibraryFailureLogGpuTests`.

## 3. Messages

- [x] ✅ 3.1 Projet et mode de jeu (S01-D9, S01-D18, S02-D5, D6), nom de fichier sans dossier compris.
  Fichiers : `ProjectSettingsHelper.cs`, `GameplayModeAsset.cs`. Commit : `fix(project): name the missing key of a project file`.
  Fait : les cinq clés obligatoires du projet et `mode_class_name` sont nommées avec le fichier ou le mode ; un fichier nommé sans dossier donne le dossier courant. Une clé présente avec `null` reste acceptée.
- [x] ✅ 3.2 Assets (S09-D11, S09-D13, S17-D7, S17-D12, S23-D10, S24-D22, D6) ; la texture en cube refusée est libérée.
  Fichiers : `TextureCubeLoader.cs`, `AssetContentManager.cs`, `TileMapComponent.cs`, `TileSetData.cs`, `BitmapFontLoader.cs`, `UIScreenLoader.cs`. Docs : `assets.md`. Commit : `fix(assets): name the file and the field in the loading errors`.
  Fait : cube map, conversion de type, numéro de tuile en double, forme de collision non rectangulaire (une fois par tuile), police abîmée et `source_xaml_file`. La libération de la texture en cube refusée n'a pas de test : rien ne permet de l'observer.
- [x] ✅ 3.3 Dialogue et cinématique (S23-D6, S23-D7, S22-D9, D7).
  Fichiers : `YarnDialogueRunner.cs`, `CutsceneActionCoroutineFactory.cs`. Commit : `fix(dialogue): log an unknown node and a missing text`.
  Fait : un nœud inconnu et une ligne sans texte sont écrits une fois au journal avec le nom du dialogue. `ExitOnInput` rattrape toute exception (sauf mémoire épuisée) : pas de test, l'action demande un jeu en marche.

## 4. Fin

- [x] ✅ 4.1 Essai joué par l'agent, sur une copie de `Projects/SampleProject` dans `E:/temp-ai` : import d'une carte Tiled groupée faite pour l'essai, entité sans son animation, son au volume mal écrit. Captures de la carte et du journal.
  Fait le 2027-01-01 sur une copie : carte groupée affichée (trois calques, calque d'objets gardé, avertissements d'import), entité `ghost` démarrée sans son animation, volume `"loud"` signalé. L'éditeur n'a pas de commande d'import : la carte est importée par `EditorAssetImportService.ImportTiledMap`, hors de l'éditeur. Captures `essai-lotf-*.png`.
- [x] ✅ 4.2 Relecture indépendante, suite complète par groupes sous le chien de garde, `openspec validate --all`, `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the invalid files`.
  Fait le 2027-01-01 : relecture Opus « REFUTED » (sept points), corrigés ; 5599 tests ciblés verts, `openspec validate --all` 113/0, `check_docs.py --strict` 0. La suite complète n'est pas lancée (consigne du coordinateur).
  `SoundEmitterComponent.Load` (S20-D13) traite depuis, à la demande du coordinateur : un réglage invalide prend son défaut, avec un avertissement.
  Restes : une valeur de projet mal typée nomme le fichier, pas toujours le champ ; non testés : libération de la texture en cube, `ExitOnInput`, filtres des aperçus de l'éditeur, avertissement de forme de tuile par tileset.

## Points ouverts

- Q1, répondue le 2027-01-01 : oui. Les calques groupés de Tiled sont importés à plat, sous le nom « Groupe/Calque ».
