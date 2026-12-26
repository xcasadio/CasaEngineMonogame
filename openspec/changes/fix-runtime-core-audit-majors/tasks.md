Plan écrit sur `93f59cb71` (code identique à `56f758009`). Approuvé par l'auteur le 2026-12-25. À exécuter sur une branche dédiée créée depuis `main`, après `fix-audit-leftovers` et `fix-editor-file-safety`.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Règles de chaque tâche : écrire le test et le voir rouge, corriger, le voir vert ; builder `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` ; mettre à jour les documents cités, leur en-tête, la ligne du système dans `docs/documentation-coverage.md` et ce fichier dans le même commit. Tests ciblés seulement (`dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter ...`).

Les voies A à G sont parallélisables : aucun fichier commun, sauf `tasks.md`, `docs/documentation-coverage.md` et l'index des ADR, sur des lignes distinctes. Dans une voie, suivre l'ordre. Seule attente entre elles : 4.2 et 4.3 après 3.1. Tailles : S = quelques lignes, M = plusieurs fichiers.

## 1. Voie A : application et ouverture

- [ ] 🧪 1.1 S01-D5, erreur pendant le dessin (M). Test : `GameplayExecutionPolicyTests`, l'option n'est allumée que pour le Play ; un composant qui lève à chaque dessin : hors Play, une seule erreur au journal après dix images ; en Play, l'exception sort et les portées de rendu sont fermées. Docs : `docs/engine/application-and-game-loop.md`, `docs/architecture/application-and-game-loop.md`, `docs/editor/play-in-editor.md`, `docs/architecture/play-in-editor-guide.md`, ADR et index. Contrôle manuel : un script qui lève dans `Draw` arrête le Play. Commit : `fix(application): stop play on a draw error and log it once elsewhere`
- [x] ✅ 1.2 S01-D3, monde introuvable (S). Test : `GameManagerWorldLoadTests`, nom inconnu : exception avec le nom, monde courant non vidé, plus de nom en attente, mise à jour suivante sans erreur. Docs : `docs/engine/application-and-game-loop.md`, `docs/architecture/application-and-game-loop.md`. Commit : `fix(application): keep the current world when the requested one is unknown`
- [x] ✅ 1.3 S02-D6, entité illisible (S). Test : `EntityAssetEditorPanel.TryLoadAsset`, marques de conflit git, puis bloc de composants absent : `false`, fichier et cause. Docs : `docs/editor/world-and-entities-editor.md`. Commit : `fix(editor): say why an entity does not open`
- [x] ✅ 1.4 S01-D4, listes de chaque image (S). Test : ordre de composants de même `DrawOrder` inchangé ; `AllocationWindow` sur le tri : zéro après le premier passage. Docs : `docs/architecture/application-and-game-loop.md`. Commit : `perf(application): reuse the lists of the update and draw loops`
- [x] ✅ 1.5 S01-D2, monde donné par objet (S). Pas de test : documentation seule. Docs : commentaire de `GameManager.ResumeWorld`, note datée dans ADR-0293, `docs/engine/application-and-game-loop.md`. Commit : `docs(application): state that SetWorldToLoad(World) is immediate`

## 2. Voie B : rendu

- [x] ✅ 2.1 S10-D5, objet transparent à position invalide (S). Test : `ViewTransparentQueueTests`, une profondeur `NaN` entre deux valides : les deux valides sont dessinées, un seul avertissement sur plusieurs images. Docs : `docs/engine/render-pipeline.md`, `docs/architecture/render-pipeline.md`. Commit : `fix(rendering): skip a transparent mesh with an invalid position`
- [x] ✅ 2.2 S10-D4, texture d'ombre refusée (S). Test : création injectée qui lève : un avertissement avec la taille, un seul essai pour la même taille, nouvel essai pour une autre. Docs : les mêmes. Commit : `fix(rendering): report a shadow map that cannot be created`
- [x] ✅ 2.3 S10-D1, requêtes de `Render` (S). Test : `AllocationWindow` sur le choix et l'ordre des vues : zéro ; vues vers une cible avant les vues d'écran, comme aujourd'hui. Docs : `docs/architecture/render-pipeline.md`. Commit : `perf(rendering): order the views without allocating`
- [x] ✅ 2.4 S10-D2, écran partagé inégal avec ombres (S/M). Test `[GpuFact]`, en série : deux vues d'un pixel d'écart sur plusieurs images : deux cibles créées en tout ; taille abandonnée : cible libérée. Docs : les deux de 2.1. Lancer `SplitScreenDemo`. Commit : `perf(rendering): keep one scene target per view size`

## 3. Voie C : données

- [x] ✅ 3.1 S09-D1, clé nommée (M). Test : nouveau `JsonHelperNamedReadTests` dans `Serialization` : clé absente, mauvais type, énumération hors liste, pour les deux formes ; `Texture` sans `sampler_state` puis sans `texture_asset_id`. Docs : `docs/engine/assets.md`, `docs/architecture/assets.md`, ADR et index. Commit : `fix(serialization): name the key of a missing or wrong value`
- [x] ✅ 3.2 S02-D5, monde, entité et composants (M). Test : dans `Scene`, chaque clé citée absente : défaut et avertissement avec l'entité et la clé, ou refus nommé ; `DefaultWorld.world` se charge ; fichiers valides : aucun avertissement. Docs : `docs/engine/world-and-entities.md`, `docs/architecture/world-and-entities.md`. Commit : `fix(world): name the entity and the key of a bad world file`
- [x] ✅ 3.3 S09-D3, catalogue abîmé (S). Test : `AssetCatalogTests`, entrée en double identique : une seule, un avertissement ; identifiant partagé par deux assets : erreur avec le fichier et les deux noms ; `asset_infos` objet : erreur. Docs : les deux de 3.1. Commit : `fix(assets): explain a damaged asset catalog`
- [x] ✅ 3.4 S02-D4, volume de vue (S). Test : `AllocationWindow`, choix des entités visibles : zéro après le premier passage, mêmes entités. Docs : `docs/architecture/world-and-entities.md`. Commit : `perf(world): reuse the view frustum`

## 4. Voie D : vues, réglages et ciel

- [x] ✅ 4.1 S11-D17, panorama absent (S). Test : `PanoramaEnvironmentGeneratorTests`, fichier absent demandé plusieurs fois : un avertissement avec le chemin. Docs : `docs/engine/environment-and-sky.md`, `docs/architecture/environment-and-sky.md`. Commit : `fix(rendering): warn about a missing sky panorama`
- [x] ✅ 4.2 S03-D5, réglages de caméra (S, après 3.1). Test : `Camera2dComponentTests`, `PerspectiveCameraComponentTests` et `OrbitCameraComponentTests`, valeur hors limites : même correction qu'avant et un avertissement ; valeur valide : aucun. Docs : `docs/engine/cameras-and-views.md`, `docs/architecture/cameras-and-views.md`. Commit : `fix(cameras): warn about a camera value out of range`
- [x] ✅ 4.3 S10-D6 et S11-D2, ombres, couleurs et environnement (M, après 3.1). Test : `ShadowSettingsTests` et un test du bloc `environment` : mode inconnu, exposition négative, `"shadows": true` : le monde se charge, un avertissement avec le bloc et la clé. Docs : `docs/engine/shadow-settings.md`, `docs/engine/color-pipeline.md`, les deux de 4.1. Commit : `fix(rendering): warn about a wrong environment setting`
- [x] ✅ 4.4 S03-D3, suppression de `BackBufferPresenter` et de `PresentMode` (S). Refaire d'abord la recherche dans les projets de jeu, en lecture seule. Test : `ScreenFeedbackWindowGpuTests` vert avec un présentateur du test ; pas de test rouge possible pour une suppression. Docs : les deux de 4.2, `cref` de `IViewPresenter`, ADR et index. Commit : `refactor(rendering): remove the unused back buffer presenter`
- [x] ✅ 4.5 S03-D4, affichage de mise au point (S). Test : `AllocationWindow` entre deux rafraîchissements : zéro ; textes refaits après 0,5 s. Docs : les deux de 4.2. Lancer `SplitScreenDemo`. Commit : `perf(rendering): refresh the debug overlay text twice a second`
- [x] ✅ 4.6 S11-D1, états du ciel (S). Test : `SkyBackgroundViewPipelineGpuTests`, `[GpuFact]`, en série : mêmes états avant et après. Docs : les deux de 4.1. Lancer `MaterialDemo`. Commit : `fix(rendering): restore the device states after the sky gradient`

## 5. Voie E : entrées

- [x] ✅ 5.1 S04-D3 et S04-D4, clavier et souris pris par l'interface (M). Test : `PlayerInputTests`, manette branchée et clavier pris : la touche ne déclenche rien, le bouton de la manette oui ; clic sur l'interface, avec puis sans manette : l'action liée à la souris ne part pas ; clic hors de l'interface : elle part ; affichage plein écran non cliquable : elle part ; prise terminée, touche ou bouton tenu : pas de nouvel appui ; joueur sans vue attribuée : inchangé ; une recherche par lecture. Docs : `docs/engine/player-input.md`, `docs/engine/input.md`, `docs/architecture/input.md`. Commit : `fix(input): ignore the captured keyboard and mouse in the actions of a player`
- [x] ✅ 5.2 S04-D5, fichier d'actions (S). Test : dans `Input`, touche inconnue et clé absente : le message nomme l'action, la clé et la valeur. Docs : `docs/engine/input.md`. Commit : `fix(input): name the action of a wrong binding`

## 6. Voie F : physique

- [x] ✅ 6.1 S05-D2, Dynamic sans masse (S). Test : dans `Physics`, corps immobile comme avant et un avertissement avec l'entité ; dans `Editor`, passage à Dynamic : masse 1, une annulation rend les deux valeurs, une masse déjà donnée ne change pas. Docs : `docs/engine/physics-and-collision.md`, `docs/architecture/physics-and-collision.md`. Commit : `fix(physics): warn about a dynamic body without mass`
- [x] ✅ 6.2 S05-D3, erreurs nommées (S). Test : deux profils, forme absente, bloc `physics_definition` absent : message avec l'entité et le composant. Docs : les mêmes. Commit : `fix(physics): name the entity of a wrong collision component`

## 7. Voie G : création de projet

- [x] ✅ 7.1 S07-D13, erreur avalée en Release (S). Test : `EditorProjectAuthoringServiceTests`, dossier impossible à créer : l'exception sort. Le défaut n'existe qu'en Release : lancer ce test avec `-c Release`, rouge avant. Docs : `docs/editor/scripting-and-coroutines-editor.md`, `docs/architecture/scripting-and-coroutines.md`. Commit : `fix(editor): show why a project cannot be created in release`

## 8. Validation finale unique

- [ ] ⏳ 8.1 Une fois toutes les voies réunies : build des deux solutions ; suite complète par groupes sous le chien de garde (`Tools/test-resources/run-test-groups.sh`, un groupe par dossier de `CasaEngine.Tests`, graphiques en série, aucun autre `testhost` en cours) ; `openspec validate --all` ; `python -I Tools/check_docs.py --strict` ; relecture indépendante. Commit : `docs(openspec): record the validation of the runtime core majors`

## Points ouverts

- 5.1, affichage plein écran non cliquable : **réponse A** (auteur, 2026-12-25) : tout élément sous la souris prend le clic ; un affichage décoratif porte `IsHitTestVisible="False"`, documenté dans `player-input.md` et `ui-screens.md`. Aucun jeu d'actions des démos et des samples ne lie la souris : aucun affichage à marquer.
- Q1, clic pris par l'interface : **ignoré par les actions du jeu, comme le clavier** (auteur, 2026-12-25), dans 5.1.
- Écartés S01-D6, S04-D2 et S02-D7 : confirmés par l'auteur le 2026-12-25.
- Voie E : la branche `436f4d624`, non fusionnée au 2026-12-25, réécrit `PlayerInput.GetButtonState` (`ReadAction`) et change `InputMapping` : à la fusion, appliquer le filtre de 5.1 (`InputMapping.Read`) dans sa lecture, y compris pour les actions par joueur et les séquences.
- Numéros des ADR de 1.1, 3.1 et 4.4 : à prendre au moment du commit, d'autres changements et une branche non fusionnée en réservent aussi.
- Résolu (coordinateur, 2026-12-25) : `DefaultWorld.world`, sans `id` ni `name`, reçoit un identifiant neuf (absent du catalogue des démos), le nom `DefaultWorld` et `script_class_name: null`, au format des autres mondes ; son bloc `asset` est retiré. La règle « identifiant absent refusé » reste, testée. Seul fichier `.world` du dépôt sans identifiant.
