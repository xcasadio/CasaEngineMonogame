# Tasks

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée créée depuis `main`. **Plan approuvé par l'auteur le 2026-12-23**, avec toutes les options recommandées. Exécution sur la branche `xcasadio/directional-sprites`, partie de `xcasadio/battle-engine-plans` (consigne du coordinateur du 2026-12-23).

Tests : ciblés par classe ou dossier pendant les tâches ; suite complète une seule fois, à la fin, par `Tools/test-resources/run-test-groups.sh` (AGENTS.md §6). Relecture finale par un agent `general-purpose` (modèle opus) : aucun agent `verifier` n'est installé.

**Dépendance :** ce changement commence quand `add-billboard-animated-sprites` est implémenté et relu. L'auteur a demandé le 2026-12-23 d'enchaîner les deux changements sans archivage.

Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.

## 1. Asset

- [x] ✅ 1.1 Créer `DirectionalAnimation2dData`, son extension, son chargement et son écriture dans `EditorAssetJsonSerializer` (design, décision 1). Validation : tests d'aller-retour et un test par cas refusé ; builds moteur et éditeur.
  - Fait. `DirectionalAnimation2dDataLoader` lève une `InvalidDataException` qui nomme le fichier, le jeu et la direction ; un identifiant qui ne désigne pas un `.anim2d` est refusé comme absent. `Load` accepte un jeu incohérent (liste vide, angles en double), que l'éditeur doit pouvoir ouvrir et réparer ; `CollectErrors` donne les raisons du refus. Le projet de tests, qui référence le moteur et l'éditeur, se construit sans erreur ; 89 tests ciblés verts ; contrôle négatif : égalité des angles et écriture de `flip_x` faussées, 5 tests rouges.

## 2. Choix de la direction

- [x] ✅ 2.1 Écrire la mesure de l'angle et le choix de la direction (design, décision 4). Validation : tests pour 1, 4, 5 et 8 directions, passage par 0°, égalité, entité tournée, caméra au-dessus, caméra orthographique et axe vertical +Z ; aucune allocation.
  - Fait. `DirectionalSpriteView` : `ComputeAngleDegrees` et `SelectDirection` (depuis 4.2 : `DirectionalAnimation2dAngles.FindNearest`), sur `ViewBasis.GetHorizontalDirection` et `World.VerticalAxis`. L'avant vient d'une matrice monde et non de `SceneComponent.Forward`, qui est faux pour un composant enfant d'un parent tourné (`SceneComponent.Orientation` additionne les quaternions, hors périmètre). 35 tests ciblés verts ; contrôle négatif : signe de l'angle, égalité et caméra orthographique faussés, tests rouges.

## 3. Composant

- [x] ✅ 3.1 Déclarer et lancer les jeux de directions dans `AnimatedSpriteComponent` (design, décisions 2 et 7), avec lecture et écriture de `directional_animations`. Validation : tests du lancement par nom, des noms en double, du clonage, du changement de monde et du fichier existant inchangé.
  - Fait. `DirectionalAnimation2d` (jeu et animations de ses directions, sans état de lecture), `AddDirectionalAnimation` pour un jeu créé par code, `DirectionalAnimations`, `CurrentDirectionalAnimation`, `DirectionalAnimationAssetIds`. Lancer seule l'animation qui est aussi la première direction du jeu en cours est un changement : elle repart du début. 183 tests ciblés verts (sprites animés, `.anim2d`, sérialisation) ; contrôle négatif : raccourci du même nom, noms en double, références d'assets, clonage et écriture faussés, tests rouges.
- [x] ✅ 3.2 Afficher la direction choisie pour chaque vue (design, décision 3). Validation : tests d'un tour de caméra sans relance ni événement répété, de deux vues dans la même image, de durées différentes, des collisions stables, de l'horloge logique et de l'absence d'allocation.
  - Fait. `SampleDisplayedState` choisit la direction pour les deux chemins de dessin. La première direction montre l'échantillonneur de la logique ; les autres ont le leur. Une boucle plus courte s'arrête juste avant sa durée, car les clés posées à la durée d'une boucle ne se montrent jamais. Le tri des parties allouait un délégué à chaque échantillonnage : corrigé dans `Animation2dCompositionRuntimeState`. 185 tests ciblés verts ; contrôle négatif : tri, borne de durée, pose du parent et avertissement unique faussés, tests rouges.
- [x] ✅ 3.3 Dessiner le miroir de la composition et calculer les limites (design, décisions 5 et 6). Validation : tests des positions, rotations, images et coins en miroir ; test qui compare les limites à toutes les images de toutes les directions.
  - Fait, avec deux précisions portées au design : le miroir d'un rectangle tient compte de l'origine de son image, et celui d'une partie à coins garde ses coins de texture. Les limites sont un cube autour de la sphère qui contient toutes les images ; le rayon est calculé à la première demande, puis de nouveau si une image est rechargée. 200 tests ciblés verts ; contrôle négatif : origine, fenêtre des coins, clés parcourues et cisaillement faussés, tests rouges.

## 4. Éditeur

- [x] ✅ 4.1 Créer le document d'édition : création depuis le navigateur d'assets, liste des directions, erreurs, annulation. Validation : tests des commandes d'édition et de l'enregistrement ; build éditeur.
  - Fait. `DirectionalAnimation2dAssetInspectorPanel` : liste des directions (ajout, ordre, retrait, angle, animation, miroir) dans l'inspecteur, erreurs du jeu dans l'onglet et dans l'inspecteur, chaque commande étant une entrée de l'historique. Un jeu refusé par le moteur s'enregistre quand même, avec un avertissement, pour pouvoir le construire en plusieurs fois. Une direction ajoutée prend le milieu du plus grand écart entre les angles. Les points d'entrée de `GameEditor` sont dans `GameEditor.DirectionalAnimation2d.cs`. Le projet de tests, qui référence l'éditeur, se construit sans erreur ; 17 tests ciblés verts ; contrôle négatif : erreurs non rafraîchies, filtre des animations, angle proposé et restauration d'un instantané faussés, 11 tests rouges.
- [x] ✅ 4.2 Ajouter l'aperçu animé avec curseur d'angle, et le choix des jeux dans l'inspecteur du composant. Validation : tests du changement d'angle sans retour au début ; contrôle visuel noté. La tâche reste 🧪 tant que l'auteur ne l'a pas vu.
  - Validé par l'auteur le 2026-12-23 (« sprites directionnels OK »), après la demande d'essai de `DirectionalWorldSample.json` et de l'aperçu de l'éditeur.
  - Fait. `DirectionalAnimation2dPreview` : la caméra de l'aperçu reste fixe et l'entité tourne sous elle, donc c'est le moteur qui choisit la direction ; changer l'angle ou modifier le jeu garde l'instant de lecture. L'aperçu se refait quand un `.anim2d` ou un `.sprite` est enregistré. `AnimatedSpriteComponentEditor` : une ligne par jeu et une ligne d'ajout ; un jeu que le composant ne peut pas charger est refusé et la raison est écrite dans le journal. Le choix de la direction est passé de `DirectionalSpriteView` à `DirectionalAnimation2dAngles.FindNearest`, public, pour que l'éditeur nomme la direction montrée. 171 tests ciblés verts ; contrôle négatif : sens de l'angle, retour au début, retour après un refus et filtre du sélecteur faussés, 7 tests rouges.
  - Repris après la relecture finale : en pause, l'aperçu revenait à la première image dès que son monde était refait (onglet activé, modification, enregistrement d'un sprite), car le chargement du monde remet le composant au début. L'aperçu le remet maintenant à son instant ; test ajouté, rouge sans le correctif. Aussi : entrée de catalogue retirée si le catalogue ne peut pas être écrit, saisie en cours abandonnée par Reload, ligne d'état après l'ouverture. Document ouvert dans l'éditeur par automation : aperçu, liste et erreurs affichés.

## 5. Sample et documentation

- [x] ✅ 5.1 Ajouter à `Projects/OrientedSpriteSample` un personnage à plusieurs directions, dont un miroir, avec une caméra qui tourne et une entité qui tourne. Les images sont créées pour le sample, sans ressource d'un jeu existant. Validation : test de chargement des données ; sample lancé ; présence ou absence de clignotement notée (question 3). La tâche reste 🧪 tant que l'auteur ne l'a pas vu.
  - Validé par l'auteur le 2026-12-23 (« sprites directionnels OK »), après la demande d'essai de `DirectionalWorldSample.json` et de l'aperçu de l'éditeur.
  - Fait. `DirectionalWorldSample.json` : deux personnages à huit directions pour cinq dessins (trois miroirs), une caméra qui tourne, un personnage qui tourne (`TurningEntity`). Chaque personnage regarde un cube, pour vérifier la vue d'un coup d'œil. Un sprite animé ne dessine pas ses enfants (D16 de la revue animation2d, hors périmètre) : le sprite et le cube sont donc sous un même parent. 26 tests de données verts ; contrôle négatif : angle en double, pixel et cube déplacés, 4 tests rouges. Sample lancé : 16 captures en vingt secondes, vues et miroirs justes.
  - Clignotement : un tour de caméra montre chaque vue une seule fois (test), donc pas d'aller-retour quand l'angle avance toujours dans le même sens. Une caméra qui tremble exactement sur une limite peut faire alterner deux vues (limite documentée).
- [x] ✅ 5.2 Écrire la page du format et de la lecture dans `docs/engine/`, celle de l'éditeur dans `docs/editor/`, et mettre à jour les index. Écrire l'ADR (skill `adr`, statut `Proposed`). Validation : liens et index vérifiés sur les fichiers touchés. `Tools/check-docs.sh` dépasse une heure sur cette machine : le lancer seulement avec l'accord de l'auteur.
  - Fait. `docs/engine/directional-animations.md`, `docs/editor/directional-animations-editor.md` (avec une capture), ADR-0392 (`Proposed`, puis `Accepted` après la validation de l'auteur), index, suivi de couverture et pages voisines. Contrôle ciblé, sans `Tools/check-docs.sh` : tous les liens et ancres des documents touchés résolus, sections des modèles présentes et dans l'ordre, chaque nouveau fichier dans son index. Chaque affirmation des deux guides et de l'ADR relue contre le code par un agent indépendant ; ses trois corrections sont faites.

## 6. Intégration

- [x] ✅ 6.1 Lancer les deux builds, toute la suite de tests et `openspec validate --all`, puis faire vérifier le changement par l'agent `verifier`. Validation : sorties et verdict notés ici.
  - Fait le 2026-12-23, sur `85c1b6c5c`. `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` : 0 erreur. Suite complète par groupes sous le verrou et le chien de garde : 36 groupes, 15 303 tests verts, 0 échec, 0 ignoré ; pic de 18 objets USER et 16 GDI. Le script rend 1, car le groupe `Diagnostics` ne contient aucun test (un seul fichier d'aide). `openspec validate --all` : 13 sur 13.
  - Relecture indépendante (`general-purpose`, opus), en lecture seule : CONFIRMED, avec deux corrections demandées (aperçu en pause, phrase du guide sur un jeu enregistré), faites ; second passage sur les corrections : CONFIRMED.
  - Restes mineurs, non corrigés : si le catalogue ne peut pas être écrit pendant une création, le navigateur d'assets peut montrer l'entrée jusqu'à son rafraîchissement ; le retrait de l'entrée de catalogue, l'abandon d'une saisie par Reload et le câblage de `GameEditor` n'ont pas de test. Un asset enregistré n'est pas relu par un monde ouvert, comme pour un `.anim2d` (documenté).

## Workflow follow-up

- Fait le 2026-12-23 : recette de l'auteur sur le sample et l'éditeur.
- Fait le 2026-12-23 : passage de l'ADR de `Proposed` à `Accepted` après la recette.
