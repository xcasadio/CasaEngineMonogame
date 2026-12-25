Plan écrit sur `93f59cb71` (code identique à `56f758009`). Approuvé par l'auteur le 2026-12-25. À exécuter sur une branche dédiée créée depuis `main`, avant les trois autres changements de la même relecture (répartition en lots : `ordre-execution.md`). La tâche 3.2 attend `remove-unused-ai-code`.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Règles de chaque tâche : écrire le test et le voir rouge, corriger, le voir vert ; builder `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` ; mettre à jour les documents cités, leur en-tête, la ligne du système dans `docs/documentation-coverage.md` et ce fichier dans le même commit. Tests ciblés seulement (`dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter ...`), fichiers d'essai dans un dossier temporaire du test.

Les voies A, B et C sont parallélisables : aucun fichier commun, sauf `tasks.md` et `docs/documentation-coverage.md`, sur des lignes distinctes. Dans une voie, suivre l'ordre. Tailles : S = quelques lignes, M = plusieurs fichiers.

## 1. Voie A : import

- [ ] ⏳ 1.1 S09-D26, import Tiled sans écrasement (M). Test : `EditorAssetImportServiceTests`, deux cartes du même dossier avec un jeu `terrain` différent, puis `level.tmj` à côté de `level.tmx` : premiers fichiers inchangés à l'octet près, copies numérotées ; même contenu : aucun fichier ajouté ; entrée de catalogue sans fichier : identifiant repris. Docs : `docs/editor/assets-editor.md`, `docs/editor/tilemaps-editor.md`, `docs/architecture/assets.md`. Commit : `fix(assets): number a tiled import that would overwrite another map`
- [ ] ⏳ 1.2 S09-D27, image intégrée et `.staticModel` (S). Test : `StaticModelImportEmbeddedImageTests`, `hero.glb` après `hero.gltf` : image et modèle présents inchangés, copies numérotées ; même contenu : réutilisé ; `TiledMapContentImportTests` vert. Docs : `docs/editor/assets-editor.md`, `docs/architecture/assets.md`. Commit : `fix(assets): number a model import that would overwrite another file`

## 2. Voie B : Content Browser

- [ ] 🧪 2.1 S31-D24, clic droit en vue Details (S). Test : `DetailViewTests`, une ligne choisie, clic droit sur une autre : le menu vise la ligne pointée ; clic droit hors d'une ligne : menu du dossier. Docs : `docs/editor/content-browser.md`. Contrôle manuel par l'auteur. Commit : `fix(editor): open the context menu of the row under the pointer`
- [x] ✅ 2.2 S31-D5, déplacement ou copie tout ou rien (M). Test : `FileOperationServiceTests`, trois éléments dont le deuxième est tenu ouvert : déplacement défait, copies supprimées, catalogue inchangé, message qui nomme le fichier ; un fichier déjà présent à la destination n'est jamais supprimé. Docs : `docs/editor/content-browser.md`. Commit : `fix(editor): undo a move or a copy that fails halfway` Relecture du lot 1 (2026-12-25), M1 corrigé : un renommage, un déplacement, leur annulation et leur rétablissement laissent fichiers et catalogue inchangés quand AssetInfos.json est tenu par un autre programme. M2 corrigé : une copie, un import ou la création d'un asset dont le catalogue ne peut pas être enregistré ne laisse ni fichier ni entrée. m1 corrigé : la copie défaite d'un fichier en lecture seule est supprimée, la source garde son attribut.
- [x] ✅ 2.3 S31-D21, touche Suppr sur la racine (S). Test : à côté de `ContentBrowserWarningTests`, Suppr sur la racine : aucune question, aucun fichier touché ; sur un sous-dossier : la question est posée. Docs : `docs/editor/content-browser.md`. Commit : `fix(editor): ignore the delete key on the root folder`
- [ ] 🧪 2.4 S31-D4, vignettes retirées du cache (M). Test : `ThumbnailCacheTests`, limite basse dépassée : l'élément ne tient plus l'image libérée, une nouvelle demande la recrée. Docs : `docs/editor/content-browser.md`. Contrôle visuel par l'auteur, dans un dossier de plus de 500 images. Commit : `fix(editor): forget a thumbnail before its texture is released`
- [x] ✅ 2.5 S31-D9, erreurs signalées (S). Test : `ThumbnailCacheTests` et `FileSystemScannerTests`, image illisible demandée trois fois et dossier refusé : un avertissement chacun, avec le chemin. Docs : `docs/editor/content-browser.md`. Commit : `fix(editor): warn once about a file the content browser cannot read`
- [x] ✅ 2.6 S31-D3, écran d'UI renommé (S). Test : `OpenAssetPathFollowTests`, renommer puis déplacer l'écran ouvert, enregistrer : le nouveau fichier est écrit, l'ancien n'est pas recréé ; supprimé : enregistrement refusé, onglet ouvert. Docs : `docs/editor/ui-screens-editor.md`, `docs/editor/content-browser.md`. Commit : `fix(editor): save an open UI screen to its renamed file` Relecture du lot 1 (2026-12-25), B1 corrigé : un écran qui ne s'est pas ouvert, puis déplacé avec son XAML, est relu à son nouveau chemin au lieu de faire tomber l'éditeur. M3 corrigé : le XAML enregistré est celui que le `.uiscreen` désigne à son nouvel emplacement, pas un fichier resté ou remis à l'ancien.

## 3. Voie C : réglages enregistrés

- [ ] ⏳ 3.1 S13-D16, mode de déformation d'un modèle animé (S). Test : aller-retour dans `CasaEngine.Tests/Serialization`, `DualQuaternion` est gardé ; valeur par défaut : aucune clé écrite. Docs : `docs/engine/models.md`, `docs/architecture/models.md`. Commit : `fix(editor): save the skinning mode of a skinned mesh`
- [ ] ⏳ 3.2 S25-D15, obstacles, murs et agents (M). Test : aller-retour des sept composants avec des valeurs non par défaut, puis `Clone` ; fichier sans ces clés : valeurs par défaut. Docs : `docs/engine/ai-navigation.md`, `docs/engine/component-persistence.md`, `docs/architecture/ai-navigation.md`, ADR et index `docs/decisions/README.md`. Commit : `fix(ai): save the settings of the steering and navigation components`
- [ ] ⏳ 3.3 S25-D15, champs manquants de l'inspecteur (M, après 3.2). Test : dans `CasaEngine.Tests/Editor`, l'inspecteur montre les deux extrémités d'un mur, les sept réglages d'un agent de déplacement et la requête d'un agent de navigation ; pour chacun, une annulation rend l'ancienne valeur, puis enregistrer et recharger garde la nouvelle ; commande à distance : un `Vector2` se lit et s'écrit, une valeur de mauvaise forme est refusée. L'obstacle montre déjà son rayon : un test le garde. Docs : `docs/editor/editor-inspector.md`, `docs/editor/editor-remote-control.md`, `docs/engine/ai-navigation.md`. Contrôle visuel par l'auteur. Commit : `feat(editor): edit the ends of a wall and the settings of an agent`

## 4. Validation finale unique

- [ ] ⏳ 4.1 Une fois toutes les voies réunies : build des deux solutions ; suite complète par groupes sous le chien de garde (`Tools/test-resources/run-test-groups.sh`, un groupe par dossier de `CasaEngine.Tests`, graphiques en série, aucun autre `testhost` en cours) ; `openspec validate --all` ; `bash Tools/check-docs.sh --strict` ; relecture indépendante. Commit : `docs(openspec): record the validation of the editor file safety`

## Points ouverts

- Q1, champs manquants de l'inspecteur : **oui** (auteur, 2026-12-25), c'est la tâche 3.3. L'obstacle n'a pas ce manque.
- Numéro de l'ADR de 3.2 : à prendre au moment du commit, d'autres changements en demandent un.
