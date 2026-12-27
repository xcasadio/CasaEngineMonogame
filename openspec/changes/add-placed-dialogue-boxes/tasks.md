# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Taille : S petite, M moyenne.

- **En attente d'approbation.** Les sept choix de « Points ouverts » (`design.md`) sont à trancher avant 1.1.
- **Builds** : `CasaEngine.Editor.MonoGame.sln` à chaque tâche de code ; aussi `CasaEngine.MonoGame.sln` pour 1.1, 1.7, 4.1 et 4.2.
- **Test rouge d'abord.** Tests ciblés : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`. Suite complète en 4.2 seulement.
- **Documentation** : dans le commit de la tâche.

Ordre : 1.1 à 1.7, puis 2.1 et 2.2, puis 3.1 et 3.2, puis 4.1 et 4.2. 1.2 et 1.5 ne dépendent d'aucune autre.

## 1. Runtime

- [ ] ⏳ 1.1 Séparer gel et blocage dans la pile, et choisir l'écran qui reçoit les touches (M ; D2, D3). Tests : écran non modal qui laisse vivre ceux du dessous ; écran modal inchangé ; écran sans attente de touches sauté pour Submit, les directions, la suspension et `DataDrivenScreen` ; tests actuels de la pile et du routeur inchangés. Docs : `ui-screens` (guide et architecture). Commit : `feat(ui): let a screen stay open without freezing the ones below`
- [ ] ⏳ 1.2 Placer la boîte dans un rectangle (S ; D1). Tests : trois tailles de fenêtre avec et sans `ScaleUI` ; rectangle hors de l'écran ramené dedans ; texte trop haut ; rectangle et ancrage refusés ; place sans réglage inchangée. Docs : guide du dialogue. Commit : `feat(dialogue): place a box in a rectangle of the design resolution`
- [ ] ⏳ 1.3 Ouvrir plusieurs boîtes vivantes (M ; D2, D3). `Modal`, `ReceivesInput`, focus des choix. Tests : deux frappes simultanées ; une pression n'agit que sur une boîte ; touches rendues à la fermeture ; animation d'une boîte sans attente ; choix dans une boîte et ligne dans une autre ; clic. Commit : `feat(dialogue): keep several boxes alive with one that takes the keys`
- [ ] ⏳ 1.4 Bloquer ou laisser le joueur (M ; D4). `BlocksPlayer`, manette, pression consommée. Tests : clavier, souris et manette coupés ou libres ; même touche pour continuer et agir, au clavier et à la manette, lue une seule fois ; action de nouveau lue après relâchement ; écran modal inchangé. Docs : `input` (guide et architecture). Commit : `feat(input): let a dialogue box block the player or hide the press it used`
- [ ] ⏳ 1.5 Lire et mettre en forme les valeurs (S ; D5). Balise, `DialogueValues`, formats, refus. Tests : espace gardé après la balise au début, au milieu et avant une ponctuation ; arrondi, négatif, 59,9 s, plus de 99 minutes ; format et `digits` invalides ; résultats identiques sous une culture à virgule. Commit : `feat(dialogue): read named live values in a line`
- [ ] ⏳ 1.6 Montrer les valeurs sans bouger la boîte (M ; D5). Largeur réservée, frappe. Tests : taille et retours à la ligne constants de 0 au maximum avec une police proportionnelle ; décompte pendant la frappe ; dépassement ; nom inconnu ; aucune allocation quand le texte affiché ne change pas. Docs : guide et architecture du dialogue. Commit : `feat(dialogue): refresh live values without restarting or resizing the line`
- [ ] ⏳ 1.7 Donner les boîtes au monde (M ; D6). `World.DialogueBoxes`, options, `Opening`. Tests : ligne suivante au même nom ; fermeture au changement de monde ; `YarnDialogueRunner` sur une boîte ; aucune vue de jeu ; ouverture et fermeture depuis un script pendant une mise à jour. Note dans ADR-0022. Commit : `feat(dialogue): open named dialogue boxes from the world`

## 2. Cutscenes

- [ ] ⏳ 2.1 Lire, valider et enregistrer les deux actions (M ; D7, D9). Tests : aller-retour ; défauts non écrits ; fichiers actuels identiques à l'octet ; `text` avec `dialogue` ; place incomplète ; taille nulle ; ligne absente du `.dialogue` ; balise invalide. Commit : `feat(cutscenes): describe dialogue boxes`
- [ ] ⏳ 2.2 Jouer les deux actions (M ; D7). Tests : attente et fin immédiate ; deux boîtes en `Parallel` ; arrêt, échec, `ExitOnInput` et changement de monde ferment les boîtes de la lecture et elles seules ; nom déjà pris ; horloge du monde et horloge pilotée. Docs : guides moteur et architecture des cutscenes. Commit : `feat(cutscenes): show and close dialogue boxes`

## 3. Éditeur

- [ ] ⏳ 3.1 Modifier les deux actions (M ; D8). Catalogue, Inspector, résumé, frise. Tests : création, édition, annulation et rétablissement ; passage d'un texte direct à une ligne d'asset ; barre et repère. Commit : `feat(editor): edit the dialogue boxes of a cutscene`
- [ ] ⏳ 3.2 Montrer les boîtes dans l'aperçu (M ; D8). Vérifier d'abord que l'UI de la vue d'aperçu est dessinée ; sinon ⚠️. Tests : `Continue` ; tête de lecture déplacée après deux répliques qui attendent ; boîtes fermées à `Stop` et à la fermeture du document ; résolution de référence. Docs : guide de l'éditeur, une capture. Commit : `feat(editor): preview the dialogue boxes of a cutscene`

## 4. Exemple et fin

- [ ] ⏳ 4.1 Ajouter la démo (M). `CasaEngine.Demos`, catégorie UI : un personnage marche ; une cutscene ouvre deux boîtes placées, l'une avec un décompte ; un script ouvre une troisième boîte avec un choix ; une touche bloque ou libère le joueur. Clavier et manette. Docs : pages des démos, une capture. Commit : `feat(demos): add placed dialogue boxes with a running clock`
- [ ] ⏳ 4.2 Valider l'ensemble (S). Deux solutions, suite complète par groupes sous le chien de garde, `openspec validate add-placed-dialogue-boxes --strict`, `python -I Tools/check_docs.py --strict`, lignes S22 à S24 de la couverture, relecture indépendante. 🧪 tant que l'essai de l'auteur manque. Commit : `docs(openspec): record the validation of the dialogue boxes`

### Essai de l'auteur

1. Lancer la démo : les deux boîtes écrivent ensemble, le décompte avance, aucune boîte ne change de taille.
2. Marcher pendant ce temps, puis bloquer le joueur : il s'arrête, au clavier comme à la manette.
3. Continuer : une seule boîte avance, et le personnage ne réagit pas à cette pression.
4. Agrandir la fenêtre : les boîtes gardent leur place dans l'image.
5. Dans l'éditeur, ouvrir la cutscene de la démo, déplacer la tête de lecture après la dernière réplique, puis lancer `Play` et utiliser `Continue`.
