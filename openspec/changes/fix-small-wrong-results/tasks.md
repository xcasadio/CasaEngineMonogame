Branche `fix/small-wrong-results`, depuis `main` après la fusion de `report-invalid-files`, worktree séparé. **Plan à approuver par l'auteur avant tout code.** ▶ : faisable tout de suite, seule, sans décision.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : relire les points sur le `main` du jour ; un test rouge par point ; les deux solutions compilent ; tests du système verts ; documents cités, ligne de couverture et ce fichier dans le commit.

## 1. Moteur

- [x] ✅ 1.1 Monde et composants (S02-D14, S02-D11, S01-D17, D1, D2).
  Fichiers : `World.cs`, `Entity.cs`, `GameManager.cs`. Docs : `world-and-entities.md`. Commit : `fix(world): clear every entity and find the listed components`.
  Fait : trois tests rouges puis verts. `GetComponent` regarde aussi sous les composants de scène de la liste ; `SetWorldToLoad(World)` refuse null à l'appel.
- [x] ✅ 1.2 Caméra de départ (S03-D17, D3).
  Fichiers : `DefaultRuntimeViewBootstrapper.cs`. Docs : `cameras-and-views.md`. Commit : `fix(cameras): start with an active camera, children included`.
  Fait : une caméra active seulement, racines d'abord puis enfants (`ActiveCameraSearch`). Sans caméra active, une caméra par défaut est créée, avec l'avertissement existant « No camera found », que les démos cherchent.
- [x] ✅ 1.3 Messages et chemins (S26-D4, S26-D7, S22-D6, S25-D21, D5).
  Fichiers : `WorldMessageBus.cs`, `Message.cs`, `CutsceneActionCoroutineFactory.cs`, `GridPathfinder2D.cs`. Docs : `ai-navigation.md`. Commit : `fix(ai): log lost messages and return the cheapest path`.
  Fait : message différé perdu écrit au journal avec son type et son destinataire ; erreur d'identifiant vide en mots ; estimation multipliée par le plus petit coût de la grille (au plus 1) ; tout échec de `NavigateTo` écrit au journal.
- [x] ✅ 1.4 ▶ Événement d'animation coupé avec les notifications (S14-D25).
  Fichiers : `SkinnedMeshComponent.cs`. Docs : `skeletal-animation.md`. Commit : `fix(animation): hold the event when gameplay notifications are off`.
  Fait : l'événement n'est plus levé quand la politique coupe les notifications ; le son de l'événement part toujours.
- [x] ✅ 1.5 Pose en pause, axe Z et boîte d'un modèle animé (S14-D12, S14-D13, S13-D8, D4).
  Fichiers : `SkinnedMeshAnimationRuntime.cs`, `GltfRiggedModelReader.cs`, dessin des axes. Commit : `fix(animation): keep the paused pose and the model bounds exact`.
  Fait : mesure faite par test : dix pauses sans mise à jour déplaçaient la pose, point gardé ; `PauseAnimation` et `ResumeAnimation` ne rejouent plus les contraintes. Un début de fondu les rejoue encore une fois jusqu'à la mise à jour suivante (noté dans le guide).
- [x] ✅ 1.6 ▶ Nom de personnage affiché tel quel (S23-D13).
  Fichiers : `DialogueScreen.cs`. Commit : `fix(dialogue): show the speaker name as written`.
  Fait : le nom de l'orateur est échappé ; le texte de la réplique reste lu comme du balisage (noté dans le guide).
- [x] ✅ 1.7 Sprite coupé et texture de remplacement (S16-D22, S01-D12).
  Fichiers : `AnimatedSpriteComponent.cs`, `CasaEngineGame.cs`. Commit : `fix(sprites): update the children of a stopped animated sprite`.
  Fait : les enfants d'un sprite coupé sont mis à jour ; la texture de remplacement n'a plus qu'un niveau.
- [x] ✅ 1.8 Indice de joueur hors plage (reste de S02-D5, noté au lot F).
  Fichiers : `PlayerStartComponent.cs`. Commit : `fix(world): keep the first player for an unknown player index`.
  Fait : un indice hors de `PlayerIndex` ou illisible garde le premier joueur, avec un avertissement.
- [x] ✅ 1.9 Valeur de projet mal typée : nommer la clé (reste du lot F).
  Fichiers : `ProjectSettingsHelper.cs`. Commit : `fix(project): name the setting that has a wrong value`.
  Fait : une valeur mal typée est refusée en nommant le fichier, la clé et la valeur ; un réglage facultatif à `null` prend son défaut.

## 2. Éditeur, outils et démos

- [x] ✅ 2.1 ▶ Garder l'erreur d'origine d'un plantage (S28-D16, D7).
  Fichiers : `CasaEngine.Editor/Program.cs`. Docs : `docs/editor/editor-shell.md`. Commit : `fix(editor): keep the original error of a crash`.
  Fait : `EditorCrashReport` écrit le rapport, dans `%APPDATA%/CasaEngine` si le premier chemin refuse ; l'erreur d'origine est toujours relancée.
- [ ] 🧪 2.2 Accents du compilateur de shaders et clavier hors focus (S12-D11, S28-D14, D6).
  Fichiers : `ProcessLauncher.cs`, et `GameEditor.cs` seulement si l'essai montre un effet. Commit : `fix(shaders): read the compiler output with its accents`.
  Fait : les accents sont déjà corrigés sur `main` (`7f21b57c3`, testé par `ProcessOutputAccentTests`). Clavier : lu dans le code de MonoGame 3.8.4, `Keyboard.GetState` ne connaît que les touches reçues par la fenêtre, donc aucun changement ; l'essai à deux fenêtres reste à faire par l'auteur (le clavier de l'auteur n'est pas utilisé par l'agent).
- [x] ✅ 2.3 Démos (S01-D25, S08-D4, S33-D2, S33-D5).
  Fichiers : `SandBoxGame.cs`, `SaveGameDemo.cs`, `DemosGame.cs`, `PlayerComponent.cs`. Chaque démo est lancée une fois. Commit : `fix(demos): correct four small demo mistakes`.
  Fait : les quatre programmes lancés une fois, `DemosGame` depuis un autre dossier. La touche tenue de la démo de carte n'a pas été jouée (pas de clavier) : corrigée d'après le code.

## 3. Fin

- [x] ✅ 3.1 Essai joué par l'agent : les quatre démos, un modèle décalé en bord d'écran, dix pauses d'un personnage contraint, un nom avec crochets. Captures avant et après.
  Fait : captures avant et après dans `E:/temp-ai/CasaEngineMonogame/loti-trial-20270101/shots` : lampe avec une sauvegarde abîmée (grise, puis verte), orateur `[b]Ana\` (cassé, puis tel quel), SandBoxGame (identique), démo de carte (après seulement). Dix pauses et boîte décalée : mesurées par les tests, sans capture ; la boîte ne sert pas au découpage des modèles animés (boîtes par os), un bord d'écran n'y montrerait rien.
- [x] ✅ 3.2 Relecture indépendante, suite complète par groupes sous le chien de garde, `openspec validate --all`, `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the small fixes`.
  Fait : relecture indépendante (opus) REFUTED sur un nettoyage de monde incomplet, des documents périmés, la caméra de Play de l'éditeur et une marge de test, tous corrigés. Non changés : une caméra activée dans `OnBeginPlay` n'est plus prise au démarrage (D3) ; un second `NavigateTo` parallèle peut ajouter une ligne « Cancelled » au journal. `openspec validate --all` 118/0, `check_docs.py --strict` 0. Pas de suite complète (règle du lot) : 12531 tests ciblés, un échec corrigé puis 1983/1983 sur Application et Scene.

## Points ouverts

- Q1, répondue le 2027-01-01 : oui, les abandons de `proposal.md` sont acceptés.
