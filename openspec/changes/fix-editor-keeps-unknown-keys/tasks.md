# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche `fix/editor-keeps-unknown-keys`, créée depuis `origin/main` (`56f758009`).

Aucune tâche ne commence avant l'accord de l'auteur et ses réponses aux questions Q1 à Q3 de `design.md`.

**Règle moderne** : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

**Validation commune**, non répétée : `dotnet build CasaEngine.Editor.MonoGame.sln` (et `CasaEngine.MonoGame.sln` quand le runtime est touché) ; les tests ciblés par `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"` ; les contrôles de `Tools/check-docs.sh --strict` quand un document change. Chaque test nouveau est lancé une fois avant le correctif, et son échec est noté sous la tâche.

**Pour chaque format activé**, trois preuves dans son test : une clé inconnue à chaque objet survit ; un fichier écrit par l'éditeur se réenregistre à l'octet près ; une valeur changée ou remise à son défaut est bien écrite ou retirée.

## 1. Socle

- [ ] ⏳ 1.1 Fusion à trois versions, sans interface ni fichier : objets, listes, valeurs réécrites, noms retirés, liste des données gardées et des pertes (décisions 1, 2, 3 et 5). Commit : `feat(editor): merge a saved document with the file it replaces`.
  - Tests : `SavedDocumentMergeTests`, un cas par ligne du tableau de la décision 5, plus les règles des décisions 1 à 3.
- [ ] ⏳ 1.2 L'aiguillage des formats devient une table : modèle, extension, chargement jetable, sérialisation (décision 7). Même sortie qu'avant. Commit : `refactor(editor): describe each asset format by its reader and its writer`.
  - Tests : chaque type accepté avant l'est encore ; la sortie est identique sur les fichiers des démos.
- [ ] ⏳ 1.3 `SaveDocument` lit le fichier, fusionne, relit le résultat et refuse une perte par une exception (décisions 4 et 8). Actif pour les formats dont la ligne a son chargement jetable ; aucun à ce stade. Commit : `feat(editor): keep unknown data in the shared asset writer`.
  - Tests : fichier absent, illisible, sans donnée inconnue (mêmes octets) ; perte refusée sans toucher au fichier ; commentaire JSON signalé au journal.
  - Docs : `docs/architecture/assets.md`.

## 2. Mondes, entités et scripts

- [ ] ⏳ 2.1 Mondes, entités, composants et références d'entité ; `updates_enabled` écrite quand elle est posée (décisions 3 et 6). Commit : `fix(editor): keep unknown keys of worlds and entities`.
  - Tests : tous les types de composant ; `coordinates` et `initial_coordinates` ne reviennent pas après un déplacement ; composant de type introuvable inchangé (ADR-0119).
  - Docs : `docs/engine/world-and-entities.md` (dont la ligne 283, fausse pour les entités enfants), `docs/editor/world-editing.md`, `docs/editor/world-and-entities-editor.md`.
- [ ] ⏳ 2.2 Copie, effacement et annulation après un enregistrement (décision 5). Commit : `fix(editor): unknown data follows a copied or restored entity`.
  - Tests : dupliquer depuis le panneau et à distance ; effacer, enregistrer, annuler, enregistrer.
- [ ] ⏳ 2.3 État des scripts et composants de jeu : script jetable, clés non écrites gardées et annoncées (décision 6). Commit : `fix(editor): keep and report script keys the script does not write`.
  - Tests : clé lue et non écrite, clé inconnue, classe introuvable, classe changée, création qui échoue ; un seul avertissement par session.
  - Docs : `docs/editor/scripting-and-coroutines-editor.md`.
- [ ] ⏳ 2.4 Rechargement du code d'un jeu : `ReloadedWorldKeeper` fusionne au moment de la capture, tant que l'ancien code est chargé. Commit : `fix(editor): keep unknown world data across a code reload`.
  - Tests : capture, rechargement, enregistrement ; monde en attente enregistré sans avoir été rouvert.

## 3. Effets, particules et écrans

- [ ] ⏳ 3.1 Effets visuels. Commit : `fix(vfx): keep unknown keys of visual effects on save`.
  - Tests : tous les types d'élément ; annulation par instantané ; valeur d'énumération refusée gardée, puis modifiée.
- [ ] ⏳ 3.2 Particules. Commit : `fix(particles): keep unknown keys of particle effects on save`.
  - Tests : émetteurs déplacés, effacés, dupliqués ; enregistrement à distance.
  - Docs : `docs/editor/particles-editor.md`.
- [ ] ⏳ 3.3 Écrans (`.uiscreen`), avec l'écriture des attaches déjà fidèle. Commit : `fix(screen-editor): keep unknown keys of a screen on save`.
  - Docs : `docs/editor/ui-screens-editor.md`.

## 4. Autres formats

- [ ] ⏳ 4.1 Cutscenes : clés inconnues gardées, action de type inconnu intacte selon la réponse à Q3, refus réduits à ce que la fusion ne garde pas (décision 9). Commit : `fix(cutscenes): keep unknown keys and unknown actions on save`.
  - Tests : tous les types d'action ; fichier de version 1 converti sans retour des anciennes clés ; copie d'une action inconnue toujours refusée.
  - Docs : `docs/editor/cutscene-editor.md`, `docs/architecture/cutscenes.md`.
- [ ] ⏳ 4.2 Matériaux, textures, modèles, squelettes, clips, sprites, animations 2D, tuiles, sons, mixeurs, splines, modes de jeu, touches. Commit : `fix(assets): keep unknown keys of the remaining asset formats`.
  - Tests : anciens noms de matériau ; durée mesurée sur un grand `.skeletonAnim`, notée ici.
  - Docs : `docs/editor/asset-documents.md`, `docs/editor/assets-editor.md`.
- [ ] ⏳ 4.3 Catalogue et fichier de projet : lecture rapide d'abord pour le catalogue, lecture des réglages séparée de ses effets (décision 7). Commit : `fix(project): keep unknown keys of the catalog and the project file`.
  - Tests : durée d'un enregistrement de 12 000 entrées, avec et sans clé inconnue, notée ici ; tests `ProjectSettings*` inchangés.

## 5. Dire avant d'écrire

- [ ] ⏳ 5.1 Question Oui / Non avant l'enregistrement, pour enregistrer, tout enregistrer, fermer et quitter (décision 8). Commit : `feat(editor): ask before a save loses unknown data`.
  - Tests : la règle des questions, sans interface, comme `ScreenOverwriteQuestionsTests`. Capture de la question par l'éditeur lui-même.
- [ ] ⏳ 5.2 Pilotage à distance : refus avec une erreur ; `project.save` regarde tous les documents (D15). Commit : `fix(remote): project.save reports every document it did not write`.
  - Tests : perte inévitable, cutscene refusée, monde refusé ; le fichier ne change pas.
  - Docs : `docs/editor/editor-remote-control.md`, et la limite D15 de `docs/editor/cutscene-editor.md`.

## 6. Garde-fous et fin

- [ ] ⏳ 6.1 Tests généraux (décision 10), revue des documents cités par la proposition et de `docs/documentation-coverage.md`. Commit : `test(editor): fail when a writer loses an unknown key`.
  - Tests : preuve qu'un format sans exemple, un sérialiseur qui perd une clé et une écriture directe font chacun échouer le test.
  - Vérification dans l'éditeur, par pilotage à distance : un monde, un effet et un écran avec une clé inconnue, modifiés et enregistrés.
