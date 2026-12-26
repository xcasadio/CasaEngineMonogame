# Tasks

Plan approuvé par l'auteur le 2026-12-26. Écrit sur `bc04140d8`, relu sur `d58f1fe2b`. Branche : `refactor/separate-saving`. Avant le code, y fusionner `main` avec les trois corrections et le nouveau contrôle des documents cités dans [design.md](design.md), « Chantiers voisins ». Si les lignes citées ont bougé, les relire d'abord.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Règles communes :

- Une tâche = un commit, avec ses tests, ses documents et ce fichier.
- Builder `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln`, puis lancer les tests ciblés du dossier cité et `RuntimeWriteRuleTests`.
- **Déplacement** (lots 3 à 5) : suivre D2. Écrire d'abord le texte de référence, le voir vert ; déplacer sans autre changement ; le voir vert ; retirer les lignes de la liste des écarts ; compléter la table des noms de l'ADR de 1.1.
- **Autre tâche** : écrire le test, le voir rouge, coder, le voir vert.
- ADR réservés : 0527 (1.1, complété par 2.2, 2.3 et chaque déplacement), 0528 (6.1, complété par 6.2 et 6.3), 0529 (7.1, complété par 7.2, 7.3 et 7.4). Les autres tâches n'en écrivent pas. 0530 est pris par `chore/fast-docs-check` : pour un besoin nouveau, demander un numéro.
- Tailles : S = quelques fichiers, M = plusieurs fichiers, L = une grosse part de travail.

## 1. Règle écrite et garde-fou

- [x] ✅ 1.1 Écrire la règle (S). ADR-0527 (D5) : les six exceptions, dont les instantanés du contrôleur de personnage, et les trois conditions des exports de débogage ; ADR-0233 remplacé, ADR-0044 complété ; `AGENTS.md` §9.9 ; `docs/architecture/overview.md`. Validation : `python Tools/check_docs.py --strict`. Commit : `docs(decisions): the runtime loads and the editor saves`
- [x] ✅ 1.2 Test garde-fou (M, après 1.1), D1. Test : `CasaEngine.Tests/Architecture/RuntimeWriteRuleTests.cs` ; le voir rouge avec une fonction `Save(JObject)` d'essai, puis avec une exception sans code. `perf.export` est déjà dans `main` : `MeasurementTools.Export` et `DebugOutputFolder.NewFile` entrent dans les exceptions, attendues seulement si `CASAENGINE_DEBUG_TOOLS` est défini. Les écarts restants sont inscrits avec leur numéro de tâche. Commit : `test(architecture): refuse a new save function in the runtime`
  - Fait (2026-12-26) : 101 écarts inscrits (2.1 : 1, 3.1 : 2, 4.1 : 1, 4.2 : 9, 4.3 : 15, 4.4 : 13, 4.5 : 4, 4.6 : 6, 5.1 : 24, 5.3 : 15, 5.4 : 11). Rouge vu avec une fonction `Save(JObject)` d'essai dans le runtime, puis avec une exception sans code. 2.2 et 2.3 n'ont aucune ligne : leur code à retirer n'écrit rien dans le runtime. `EffectLoader` et `Texture2DLoader` ouvrent leur `FileStream` sans `FileAccess` : inscrits dans les exceptions comme lectures.

## 2. Code mort

- [x] ✅ 2.1 Retirer `MaterialBase.SaveRenderStates` et `EditorAssetWriterService.SaveSkeletonAnimationFromRiggedModel` (S, après 1.2). Refaire la recherche d'appelants. Test : garde-fou et tests `Rendering` et `EditorServices`. Commit : `refactor(assets): remove two save functions nobody calls`
- [x] ✅ 2.2 Retirer l'écriture des anciens matériaux `LitDiffuseMaterial` et `UnlitTextureMaterial` (S). Leur chargement reste. Test : un ancien fichier se charge toujours ; `SaveAsset` refuse ces types avec un message clair. Commit : `refactor(materials): stop writing the old material documents`
- [x] ✅ 2.3 Retirer `StaticSpriteComponent.SpriteEffect` (S, après la fusion de `fix/component-settings-leftovers`). Test : l'inspecteur ne montre plus ce réglage ; retirer sa ligne de `NotSaved` dans `ComponentSettingsRoundTripTests`, qui échoue sinon. Docs : `docs/engine/sprites.md`, `docs/architecture/sprites.md`. Commit : `refactor(sprites): remove a setting that did nothing`

- [x] ✅ 2.4 Retirer aussi la lecture des anciens matériaux (S, après 4.2 ; réponse de l'auteur du 2026-12-26). Test : un ancien fichier est refusé par un message qui le nomme, dans le jeu et dans l'éditeur. Commit : `refactor(materials): stop reading the old material documents`
  - Fait (2026-12-26) : les deux `Load`, `MaterialBase.Load` et son interface `ISerializable`, qui ne servaient qu'à eux, sont retirés ; les classes restent. Les tests de lecture de l'ancien format sont retirés ; la règle du carrelage de détail invalide est testée sur la propriété.

## 3. Fichier de projet

- [x] ✅ 3.1 Déplacer `ProjectSettingsHelper.Save` dans `EditorServices` (M, après 1.2). 58 appels de tests dans 17 fichiers. Les clés `Debug*` et `VSyncEnabled`, aujourd'hui sous `#if !FINAL`, restent écrites. Test : texte de référence d'un projet qui remplit tous les réglages, et d'un projet par défaut. Docs : `docs/architecture/application-and-game-loop.md`, `docs/engine/application-and-game-loop.md`. Commit : `refactor(project): write the project file from the editor services`
  - Fait (2026-12-26) : le texte de référence (`ProjectSettingsJsonWriterTests`, deux fichiers de `EditorServices/Fixtures`) vert avant et après le déplacement, rouge avec la clé `ProjectName` retirée. L'écriture est `CasaEngine.EditorServices/Configuration/ProjectSettingsJsonWriter`. Les trois lignes de la liste des écarts sont retirées. Les outils externes qui appelaient `ProjectSettingsHelper.Save` ne compilent plus : rupture acceptée.

## 4. Petites fonctions d'écriture

Déplacements, chacun après 1.2.

- [x] ✅ 4.1 Dialogues (S). Tests `Dialogue`. Commit : `refactor(dialogue): write dialogues from the editor services`
  - Fait (2026-12-26) : texte de référence (`DialogueAssetJsonWriterTests`) vert avant et après le déplacement, rouge avec la clé `start_node` retirée. L'écriture est `CasaEngine.EditorServices/Dialogue/DialogueAssetJsonWriter` ; la ligne de la liste des écarts est retirée.
- [x] ✅ 4.2 Matériaux : asset, valeurs, instance, remplacement par partie (M, après la fusion de `fix/component-settings-leftovers`). Appelants : sérialiseurs de l'éditeur, `MaterialAssetInspectorPanel`, `EditorRemoteMaterialCommands`. Tests `Rendering` et `EditorServices`. Commit : `refactor(materials): write materials from the editor services`
  - Fait (2026-12-26) : texte de référence (`MaterialJsonWriterTests`, trois fichiers de `EditorServices/Fixtures`) vert avant et après. Les quatre écritures sont dans `CasaEngine.EditorServices/Materials/`. Les neuf lignes de la liste des écarts sont retirées.
- [x] ✅ 4.3 Animation : clips, squelettes, modèles animés, événements et fonctions communes (M). Le réimport les écrit par `EditorAssetJsonSerializer` : ses tests restent verts sans changement. Tests ciblés en plus : `RiggedModelReimportTests`. Tests `Animation` et `Assets`. Commit : `refactor(animation): write animation assets from the editor services`
  - Fait (2026-12-26) : texte de référence (`AnimationJsonWriterTests`) vert avant et après. Les écritures sont dans `CasaEngine.EditorServices/Animations/` ; les clés partagées restent dans le moteur, en `internal`. Les quinze lignes de la liste des écarts sont retirées.
- [x] ✅ 4.4 Environnement du monde : brouillard, profondeur, couleurs, ombres et écriture du monde (M). Les `Save` d'instance deviennent des fonctions de l'éditeur. Test : texte de référence d'un monde complet. Commit : `refactor(environment): write the world environment from the editor services`
  - Fait (2026-12-26) : l'écriture est `CasaEngine.EditorServices/Rendering/WorldEnvironmentJsonWriter`. Texte de référence d'un monde complet, ciel et atmosphère compris, et d'un monde par défaut (`WorldEnvironmentWriterReferenceTests`) : vert avant et après, rouge avec la clé `fog.density` retirée. Le ciel et l'atmosphère restent écrits par le moteur jusqu'à 4.5, qui reprend leurs cinq lignes du garde-fou, parce que `EnvironmentAssetJsonSerializer.Save` les appelle (décision du coordinateur, 2026-12-26).
- [x] ✅ 4.5 Ciel, atmosphère, `EnvironmentAsset` et profils de retarget (S, après 4.4). Tests aller-retour par `SaveAsset`. Commit : `refactor(assets): write environment and retarget assets from the editor services`
  - Fait (2026-12-26) : les écritures sont `ProceduralSkySettingsJsonWriter`, `PhysicalAtmosphereSettingsJsonWriter` et `EnvironmentAssetJsonWriter` dans `CasaEngine.EditorServices/Rendering/`, et `RetargetProfileAssetJsonWriter` dans `CasaEngine.EditorServices/Animations/`. `SaveAsset` écrit maintenant les environnements et les profils de retarget (`EnvironmentAndRetargetSaveAssetTests`, rouge avant). Textes de référence (`EnvironmentAndRetargetWriterReferenceTests`, et ceux du monde de 4.4) verts avant et après, rouges avec une clé retirée. Cinq lignes de ciel et d'atmosphère reprises de 4.4.
- [x] ✅ 4.6 Morphs de modèle et flipbook de texture (S, après 4.2, pour `EditorEntityJsonSerializer`). Tests des modèles statiques et du flipbook. Commit : `refactor(models): write morphs and texture flipbooks from the editor services`
  - Fait (2026-12-26) : texte de référence (`ModelJsonWriterTests`) vert avant et après. Les écritures sont `StaticMorphJsonWriter` (`EditorServices/StaticModels/`) et `SkinnedMeshTextureFlipbookJsonWriter` (`EditorServices/Animations/`). Les six lignes de la liste des écarts sont retirées.

## 5. Grosses fonctions d'écriture

- [x] ✅ 5.1 Particules (L, après 1.2). Garder l'écriture avec les identifiants d'éditeur, utilisée par l'historique. Tests `Particles` et `EditorServices`. Commit : `refactor(particles): write particle effects from the editor services`
  - Fait (2026-12-26) : l'écriture, avec sa forme à identifiants d'éditeur utilisée par l'historique, est `CasaEngine.EditorServices/Particles/ParticleEffectAssetJsonWriter`. Textes de référence (`ParticleEffectWriterReferenceTests` : un effet qui remplit tous les champs, et la forme de l'historique) verts avant et après, rouges avec une clé retirée. Les numéros de version et les tables de noms lus au chargement restent dans le moteur, en `internal`. `WriteVersion` reste aussi dans le moteur, parce que le chargement et `MigrateToCurrent` convertissent un ancien document avec : sa ligne passe des écarts aux exceptions « conversion d'un ancien document » du garde-fou.
- [x] ✅ 5.2 `EffectAssetDemo` lit des fichiers fournis au lieu de les écrire (M). Test : les fichiers se chargent et sont valides ; lancer la démo, comparer une capture avant et après. Commit : `refactor(demos): ship the effects of the effect asset demo`
  - Fait (2026-12-26) : les trois `.vfx`, écrits par la démo avant le changement, sont dans `CasaEngine.Demos/Content/Effects/` (ligne retirée de `.gitignore`) ; test `DemoEffectFilesTests`. Capture à l'étape 7 avant et après : journal identique ; les seuls pixels différents sont dans la zone des deux personnages animés, comme entre deux captures du même code.
- [x] ✅ 5.3 Effets visuels (L, après 5.2). La correspondance des pistes reste partagée avec les cutscenes. Tests `Effects`. Commit : `refactor(effects): write visual effects from the editor services`
  - Fait (2026-12-26) : texte de référence `visual-effects.json` (les 104 clés écrites) vert avant et après. `SaveTrack`, `SaveKeyValue` et `SaveVector3` restent dans le moteur jusqu'à 5.4, car l'écriture des cutscenes, encore dans le moteur, les appelle ; leurs trois lignes du garde-fou passent sous 5.4. `LoadEffect` d'`EffectAssetDemo` lit par `JsonHelper.ParseObject` depuis la fusion de `fix/shapes-and-date-texts-2`.
- [x] ✅ 5.4 Cutscenes (L, après 5.3, car elles écrivent des pistes d'effet). 113 appels de tests dans 52 fichiers. Test : une cutscene avec tous les types d'action du catalogue. Commit : `refactor(cutscenes): write cutscenes from the editor services`
  - Fait (2026-12-26) : texte de référence `cutscene-actions.json` (tous les types du catalogue, les 109 clés écrites) vert avant et après. `CutsceneJsonWriterTests` échoue si un type d'action manque à la référence ; un type ajouté à la référence sans son écriture y perd ses clés. L'écriture des pistes (`SaveTrack`) est dans `VisualEffectAssetJsonWriter` ; les noms de leurs champs sont des constantes du moteur, lues et écrites par les mêmes.

## 6. Écriture sûre et chemin unique

- [x] ✅ 6.1 Brique « écrire à côté, puis échanger », tirée de `FileReplacement` qui l'utilise aussitôt (M, après 1.2 et la fusion de `fix/reimport-backup-cleanup`), D3. `ImportSourceStore.Write`, qui a sa propre copie de cette règle, l'utilise aussi. Le suffixe provisoire finit par `.tmp`, que le Content Browser ignore déjà ; `.reimport-tmp` n'y est pas ignoré. Test : `SafeFileWriteTests`, échec pendant l'écriture, fichier tenu ouvert, fichier en lecture seule, nouveau fichier : ancien contenu intact et aucun reste ; `FileReplacementTests` et `ImportSourceStoreTests` verts, avec le nouveau suffixe dans les deux recherches de restes de `FileReplacementTests`, sans quoi elles ne prouvent plus rien. Docs : ADR-0528, `docs/architecture/assets.md`. Commit : `feat(assets): write a file beside the old one then exchange them`
  - Fait (2026-12-26) : classe interne `SafeFileWrite` (suffixe `.<guid>.tmp`, contenu forcé sur le disque), utilisée par `FileReplacement` et `ImportSourceStore` ; `SafeFileWriteTests` (6 tests, 3 rouges sans le nettoyage) ; ADR-0528. Les deux recherches de restes de `FileReplacementTests` portent sur `*.tmp`, seul changement de ses tests.
- [x] ✅ 6.2 L'utiliser pour `SaveAsset`, `SaveDocument`, le catalogue, le fichier de projet, les maillages de collision et le XAML des écrans (M, après 3.1, 6.1 et la fusion de `fix/import-continues-after-failure`). Test : arrêt simulé sur chacun ; annulation d'un import, complet ou partiel, toujours juste ; Content Browser et écran ouverts sans faux signal ; fichier provisoire invisible. Docs : `docs/editor/assets-editor.md`. Commit : `fix(assets): keep the old file when a save is interrupted`
  - Fait (2026-12-26) : les cinq écritures passent par `SafeFileWrite` ; `InterruptedSaveTests` (5 tests, rouges avant). Le remplacement d'un fichier tenu par un autre programme lève `IOException`, comme l'écriture sur place, car la sauvegarde d'écran ne rattrape qu'elle. Content Browser : son observateur ne fait que relire les dossiers ; écran : il compare les octets. Non rejoué dans l'éditeur lancé.
- [x] ✅ 6.3 Entrée commune pour un contenu prêt ; pistes de caméra, écrans et restauration de la corbeille y passent (M, après 6.2), D4, E1 et E2. Le réimport garde son écriture et son rechargement groupés, sans annonce par fichier (Q10), mais prend ici ses octets (`EditorAssetImportService.Reimport.cs`, `Serialize`, copie de `SaveDocument`). Test : contenu inchangé à l'octet près, annonce reçue une fois, aucune en cas d'échec. Commit : `refactor(editor): write camera tracks and screens through the asset writer`
- [x] ✅ 6.4 Matériaux par le même chemin : inspecteur et création à distance (S, après 4.2 et 6.3), E3. Test : création à distance annoncée ; refus si le fichier existe ; catalogue inchangé en cas d'échec. Commit : `refactor(materials): save every material through the asset writer`
  - Fait (2026-12-26) : `material.create` réserve le fichier puis l'écrit par `SaveAsset` ; l'inspecteur passait déjà par `SaveDocument`. Test d'annonce et d'échec du catalogue.
- [x] ✅ 6.5 Remplacer la lecture par nom de champs privés par des membres `internal` (S, après la fusion de `fix/component-settings-leftovers`), E5 : `Texture`, `World`, `StaticSpriteComponent`. Garder la règle de `sprite_asset_id` (ADR-0524). Test : aller-retour des trois ; le sprite en attente de chargement garde son nom et son identifiant. Commit : `refactor(assets): read what is saved without reflection`
  - Fait (2026-12-26) : `Texture.ImageAssetId` (existant), `World.EntityReferences` et `StaticSpriteComponent.LoadedSpriteData`, membres `internal` ; règle de `sprite_asset_id` inchangée. `SavedPrivateStateRoundTripTests` (3 tests), verts avant et après le changement.
- [x] ✅ 6.6 Un seul document `.texture` pour l'import, le réimport et le panneau (S, après 6.2 et la fusion de `fix/import-continues-after-failure`), E6. `CreateTextureWrapperDocument` a deux appelants : l'import et le réimport. Test : le fichier importé et le fichier réimporté sont identiques avant et après ; `StaticModelReimportTests` verts. Coordonner avec 4.1 d'`add-model-reimport` (réimport d'une image), si elle est ouverte. Commit : `refactor(textures): build the texture document in one place`
  - Fait (2026-12-26) : le contenu après `id` et `name` est écrit par `EditorAssetJsonSerializer.SaveTextureContent`, pour le panneau, l'import et le réimport ; `TextureDocumentTests` ; `StaticModelReimportTests` verts. La 4.1 d'`add-model-reimport` est ouverte mais non commencée.

## 7. Anciennes clés

- [x] ✅ 7.1 `lane_id` (S). ADR-0529. L'historique du panneau (`Animation2dAssetInspectorPanel.cs:3391`) ajoute la clé à la main : ce contournement disparaît. Test : aller-retour d'une piste dont la voie diffère de la partie ; un fichier courant ne change pas. Docs : `docs/architecture/animation2d.md`, `docs/editor/animation2d_editor_casaengine.md`, `docs/engine/animation2d.md`, `docs/engine/animation2d-composed-format-v1.md`. Commit : `fix(animation2d): keep the lane of a track when saving`
  - Fait (2026-12-26) : `lane_id` écrite seulement quand elle diffère de la partie ; le rajout à la main dans le panneau est retiré ; `Animation2dTrackLaneSaveTests` rouge puis vert ; ADR-0529.
- [x] ✅ 7.2 `updates_enabled` (S, après 7.1). Test : un avertissement par entité au chargement, valeur appliquée comme avant. Docs : `docs/architecture/world-and-entities.md`, `docs/engine/world-and-entities.md`. Commit : `fix(scene): warn about the old updates_enabled key`
  - Fait (2026-12-26) : un avertissement par entité qui a la clé, valeur appliquée comme avant ; `EntityOldUpdatesEnabledKeyTests` rouge puis vert. Après relecture : le message donne l'ancienne valeur, le réglage et la valeur à choisir ; la copie du Play perd la valeur comme avant, car la garder demanderait d'écrire du nouveau dans le monde.
- [x] ✅ 7.3 `view_distance` (S, après 7.1). Ne plus lire la clé non plus : `CameraComponent.Load` avertit quand elle manque, et chaque nouveau fichier donnerait un avertissement. Test : clé absente du nouveau fichier ; nouveau fichier chargé sans avertissement ; ancien fichier chargé avec la même distance. `CameraLoadWarningTests` et `PerspectiveCameraComponentTests` changent. Docs : `cameras-and-views.md` (engine et architecture), `docs/engine/perspective-camera-component.md`, `docs/tutorials/sprites.md`. Commit : `refactor(cameras): stop saving a value that is always recomputed`
  - Fait (2026-12-26) : clé ni écrite ni lue ; `CameraLoadWarningTests` et `PerspectiveCameraComponentTests` rouges puis verts. Mesure de 7.1 à 7.3 sur 392 `.anim2d`, 43 `.world` (116 entités inline) et 15 `.entity` de `Projects/` et `CasaEngine.Demos/Content`, chargés puis réécrits avant et après : seule différence, 34 clés `view_distance` retirées (34 dans les sources) ; aucune `lane_id`, aucune `updates_enabled`, aucun avertissement en plus ou en moins. Les fichiers du dépôt ne sont pas réécrits.
- [x] ✅ 7.4 `schema_version` des particules, effets et dialogues (S, après 4.1, 5.1 et 5.3). Documenter que seule `version` est lue ; continuer à écrire la clé, pour ne pas changer les fichiers. Commit : `docs(assets): say which version key is read`
  - Fait (2026-12-26) : dit dans les guides des particules et des effets, l'architecture des particules et ADR-0529 ; les documents des dialogues le disaient déjà. Aucun code changé.

## 8. Mode de jeu

- [x] ✅ 8.1 Écriture de `GameplayModeAsset` (S, après 1.2), D6. Test : aller-retour ; classe vide. Docs : `docs/engine/assets.md`. Commit : `feat(gameplay): save a gameplay mode from the editor`
  - Fait (2026-12-26) : `EditorAssetJsonSerializer` écrit les clés de base et `mode_class_name` ; `GameplayModeAssetRoundTripTests` (classe renseignée et vide), rouges avant puis verts. La création dans le Content Browser reste 8.2.
- [ ] 🧪 8.2 Création dans le Content Browser et choix de la classe (M, après 8.1, 6.2 et la fusion de `fix/import-continues-after-failure`), Q6. Test : création, annulation, échec sans entrée de catalogue. Vérifier dans l'éditeur lancé ; 🧪 contrôle à l'écran par l'auteur. Docs : guide du monde, une capture. Commit : `feat(editor): create a gameplay mode`
  - Fait (2026-12-26) : **Create Gameplay Mode** sur un dossier (chemin commun `SaveNewAssetFile`, historique du Content Browser), ligne `Mode Class` dans l'inspecteur du monde, écrite avec le projet comme le pion par défaut. `GameplayModeAuthoringTests` et `NewAssetFileCreationTests`, écrits après le code et vus rouges en neutralisant la création et la ligne. Essai dans un éditeur réel sur une copie de `PluginSample`, par un pilote temporaire non committé (la télécommande n'a ni cette création ni les propriétés du monde) : mode créé, classe choisie, projet enregistré, mode démarré en Play et dans le jeu seul. Reste : contrôle à l'écran par l'auteur, à la souris.

## 9. Tests manquants

- [x] ✅ 9.1 Aller-retour des cartes et jeux de tuiles, tous champs remplis (S, après 1.2), T1. Commit : `test(tilemap): save and reload every field of maps and tile sets`
  - Écrit (2026-12-26) : `CasaEngine.Tests/TileMap/TileAssetsRoundTripTests.cs`, par `EditorAssetWriterService.SaveAsset` et `AssetContentManager`, vert pour tous les champs des cartes et des jeux de tuiles avec des formes de collision rectangle et cercle. Deux écarts trouvés, non corrigés, en attente de l'auteur : voir Q11 et Q12 dans « Points ouverts ». Impact documentaire : aucun (tests seuls).
- [x] ✅ 9.2 Aller-retour des lumières, systèmes de particules, départs de joueur et ponts du contrôleur, T2. Rien à faire : `ComponentSettingsRoundTripTests` (`cee2308f7`, dans `main`) enregistre et relit chaque réglage modifiable de chaque composant, et tous les champs écrits de ces composants sont modifiables. Vérifié à nouveau (2026-12-26) : lumière, système de particules, départ de joueur et les cinq ponts ; test vert.

Un écart trouvé par ces tests devient une question, pas une correction silencieuse.

## 10. Validation finale

- [ ] 🧪 10.1 Liste des écarts restants vide ; builds des deux solutions ; suite complète par groupes sous le chien de garde, sans autre `testhost` ; `EffectAssetDemo` lancée ; monde, matériau, particule, effet, cutscene et écran enregistrés dans l'éditeur ; `openspec validate --all` ; `python Tools/check_docs.py --strict` ; relecture indépendante ; recherche des tutoriels touchés. Commit : `docs(openspec): record the validation of the saving separation`
  - Fait (2026-12-26), sur `3fce19174` : liste `Remaining` du garde-fou vide ; builds des deux solutions et de `CasaEngine.Tests` sans erreur ; lanceur publié sans les outils de débogage (`Tools/publish-launcher.sh`), ses preuves passent ; suite complète du moteur par groupes sous le chien de garde, 21318 réussis, 0 échec (`Diagnostics` vide, connu) ; `EffectAssetDemo` lancée, ses trois fichiers d'effet sont lus et le journal ne contient ni erreur ni avertissement ; `openspec validate --all` 66/66 ; `python -I Tools/check_docs.py --strict` 0 violation ; numéros d'ADR uniques ; relectures indépendantes faites et leurs corrections fusionnées.
  - Tutoriels (2026-12-26) : aucun à modifier ; aucun n'appelle une fonction d'écriture retirée, `sprites.md` dit déjà le retrait de `view_distance`, `save-game.md` porte sur la sauvegarde de partie, inchangée.
  - 🧪 À voir par l'auteur : monde, matériau, particule, effet, cutscene et écran enregistrés dans l'éditeur (essai préparé par une autre session) ; `EffectAssetDemo` à l'œil, une seule capture a été faite.

## Ordre et parallèle

| Étape | Tâches | En parallèle |
|---|---|---|
| 0 | Fusion dans `main` des trois corrections en cours et de `chore/fast-docs-check`, puis de `main` ici | |
| 1 | 1.1, puis 1.2 | non : tout le reste s'appuie sur le garde-fou |
| 2 | 2.1, 2.2, 2.3 | non : petites, à la suite |
| 3 | 3.1 | oui, avec 9.1 |
| 4 | Voie A : 4.1, 4.4, 4.5 · Voie B : 4.2, 4.3, 4.6 | oui, deux voies |
| 5 | Voie A : 5.1 · Voie B : 5.2, 5.3, 5.4 | oui, deux voies |
| 6 | 6.1, 6.2, 6.3, 6.4, puis 6.6 | à la suite ; 6.5 et 8.1 peuvent se faire à côté |
| 7 | 7.1, 7.2, 7.3, 7.4 | oui, avec 8.2 |
| 8 | 10.1 | non |

- Fichiers partagés par les deux voies :

  | Fichier | Voie A | Voie B |
  |---|---|---|
  | `CasaEngine.Tests/Architecture/RuntimeWriteRuleTests.cs`, table d'ADR-0527, ce fichier | toutes | toutes |
  | `docs/architecture/assets.md`, `docs/architecture/overview.md` (liste des `Save` du runtime), `docs/documentation-coverage.md` | toutes | toutes |
  | `EditorAssetJsonSerializer.cs` | 4.5, 5.1 | 4.2, 4.3, 4.6, 5.3, 5.4 |
  | `EditorEntityJsonSerializer.cs` | 4.4 | 4.2, 4.6 |

  Les conflits y sont de quelques lignes ; fusionner une voie à la fois. Aucune écriture d'une voie n'en appelle une de l'autre.
- 6.1 peut avancer dès 1.2 et la fusion de `fix/reimport-backup-cleanup`, sans attendre les lots 4 et 5.
- Chemin le plus long probable : 1.1, 1.2, 5.2, 5.3, 5.4, puis 10.1.

## Réponses de l'auteur (2026-12-26)

Plan approuvé par l'auteur le 2026-12-26, avec les neuf conseils suivis sans changement. Q10, posée après la relecture sur `d58f1fe2b`, a reçu sa réponse le même jour.

| Question | Réponse | Tâche |
|---|---|---|
| Q1. Voie d'une piste d'animation 2D (`lane_id`) | L'enregistrer seulement quand elle diffère de la partie animée. | 7.1 |
| Q2. Ancien réglage `updates_enabled` | Continuer à le lire, et avertir en nommant le réglage actuel. | 7.2 |
| Q3. Les deux anciens matériaux (D3) | Ni écrits ni lus (réponse du 2026-12-26, qui remplace « les anciens fichiers se chargent toujours »). | 2.2 |
| Q4. Réglage `SpriteEffect` du sprite fixe (D4) | Le retirer. Celui du sprite animé reste. | 2.3 |
| Q5. Distance de vue de la caméra (`view_distance`, D5) | Ne plus l'enregistrer. | 7.3 |
| Q6. Mode de jeu | Création par clic droit dans un dossier, classe choisie dans l'inspecteur du monde, comme le pion par défaut. Pas de nouveau panneau. | 8.2 |
| Q7. Démo des effets | Fournir les fichiers tout prêts. | 5.2 |
| Q8. Assets d'environnement et de retarget | Garder leur écriture, branchée sur l'enregistrement commun, sans nouvel écran. | 4.5 |
| Q9. `Save` des instantanés du contrôleur de personnage (R10) | Le garder : sixième exception nommée. | 1.1, 1.2 |
| Q10. Annonce « fichier enregistré » pendant un réimport | Non : le réimport garde son rechargement groupé, sans annonce `AssetSaved` par fichier. | 6.3 |

## Points ouverts

Les tâches 9.1 et 9.2 sont faites ; l'auteur a accepté les deux conseils le 2026-12-26 ; la correction se fait à part, hors de ce plan (branche `fix/shapes-and-date-texts`).

- **Q11. Formes de collision d'une tuile autres que rectangle et cercle** (9.1). En cause : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:274` (`SaveShape2d`), qui n'écrit que `shape_type` pour une ligne, un polygone ou une forme composée ; appelée pour les tuiles (`EditorAssetJsonSerializer.cs:1128`) et les sprites (`EditorAssetJsonSerializer.cs:535`). Au rechargement (`CasaEngine/Engine/Geometry/ShapeLoader.cs:8`), la ligne (`ShapeLine.cs:60`) et le polygone (`ShapePolygone.cs:88`) échouent ; la forme composée revient vide (`Shape2dCompound.cs:6`, sans `Load`). Rien dans l'éditeur ne crée ces formes (l'import Tiled ne fait que des rectangles) : seul un fichier écrit à la main ou du code les produit. Conseil : dans une tâche à part, écrire la ligne et le polygone avec les clés que le moteur lit déjà, et refuser d'enregistrer une forme composée avec un message clair.
- **Q12. Texte en forme de date** (9.1). Une valeur comme `2026-12-26T10:00:00` dans `custom_properties` revient `26/12/2026 10:00:00` (le format dépend du code qui lit la valeur, et ici de la machine). En cause : `CasaEngine/Framework/Assets/AssetLoader.cs:13`, `JObject.Parse`, qui transforme ce texte en date. Chemins de lecture, lus dans le code (seul le cas d'une carte a été exécuté) :
  - touchés : tout asset lu par `AssetLoader`, mondes et entités compris (`AssetLoaderRegistry.cs:57` et `:66`) ; les chargeurs de `CasaEngine/Framework/Assets/Loaders/` (par exemple `MaterialAssetLoader.cs:16`, `CutsceneAssetLoader.cs:16`, `DialogueAssetLoader.cs:16`) ; le fichier de projet (`CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs:24`) ; des lectures de l'éditeur par `JObject.Parse` (dont le réimport) ;
  - non touchés : le catalogue (`AssetCatalog.cs`, `Utf8JsonReader`), la sauvegarde de partie (`JsonSaveGameArchive.cs:144`, `DateParseHandling.None`), les données typées (`TypedDataSchemaRegistry.cs:128`) et les splines (`SplineAsset.cs:35`).
  - Fichiers existants (recherche du 2026-12-26 sous `D:/development/repo`, en lecture seule, hors `.git`, `node_modules`, `bin`, `obj`) : aucun texte de cette forme dans un dossier de projet (contenant un `AssetInfos.json`), ni dans un fichier à extension d'asset CasaEngine. Des `.json` hors projet en contiennent (surtout `RacingGame` et `AlundraToolkit`) ; leur lecture n'a pas été vérifiée.
  - Conseil : dans une correction à part, lire sans conversion de date (`DateParseHandling.None`) par une fonction commune aux chargeurs et au fichier de projet, avec son test.

En attente de l'auteur, posées par la relecture du 2026-12-26 (aucune ne bloque les tâches suivantes) :

- **Anciens matériaux (2.2, Q3).** « Les anciens fichiers se chargent toujours » n'est vrai que des deux fonctions `Load` : aucun chargeur ne les appelle, l'éditeur et le jeu refusent un tel fichier, comme avant ce plan. Recherche du 2026-12-26 sous `D:/development/repo`, en lecture seule : aucun fichier de ces deux types (les 3678 `.material` ont tous un `definition_id`) et aucun appel de leur `Load` hors des tests. `Load` est gardé en attendant la réponse.
- **`EffectLoader` et `Texture2DLoader` (1.2), réglé.** L'auteur a accepté le 2026-12-26 : les deux chargeurs ouvrent leur fichier avec `FileAccess.Read` et `FileShare.Read`. Un fichier en lecture seule se charge, et le garde-fou voit une écriture ajoutée dans ces méthodes (`ReadOnlyOpenLoaderTests`, `RuntimeWriteRuleTests`).
