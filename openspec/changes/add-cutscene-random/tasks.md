# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Taille : S petite, M moyenne.

- **Approuvé le 2026-12-26**, réserves R1 à R7 écrites dans `design.md`.
- **Builds** : `CasaEngine.Editor.MonoGame.sln` à chaque tâche de code ; aussi `CasaEngine.MonoGame.sln` pour 1.1, 1.3, 3.1 et 3.2.
- **Test rouge d'abord.** Tests ciblés : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`. Suite complète en 3.2 seulement.
- **Documentation** : dans le commit de la tâche.

Ordre : 1.1 à 1.3, puis 2.1 à 2.3, puis 3.1 et 3.2.

## 1. Runtime

- [x] ✅ 1.1 Partager le tirage sans état (S ; D4). Déplacer la fonction de `ScreenTransitionGeometry.Draw` dans `CasaEngine/Core/Randomization/`, appelée par les deux. Tests : valeurs égales à celles d'avant sur une table fixée, répartition uniforme. Commit : `refactor(core): share the stateless seeded draw`
- [x] ✅ 1.2 Lire, valider et enregistrer les données (M ; D1, D2, D3, D7, D8). `RandomChoice`, `weight`, `random_extra_seconds` : données, chargeur, validateur, écriture, fidélité de chargement, listes d'enfants du directeur et du validateur. Tests : aller-retour, défauts non écrits, fichiers actuels identiques à l'octet, chaque erreur de D7, références manquantes dans une branche non tirée, `"weight": "abc"` signalé, boucle sans fin sur un `Parallel` d'`Event` acceptée. ADR-0544 `Proposed` et index. Commit : `feat(cutscenes): describe random choices and varying delays`
- [x] ✅ 1.3 Jouer le hasard (M ; D4, D5, D6). Exécution, `RandomSeed`, `PlayRandomSeed`. Tests : même graine et mêmes tirages à 30, 60 et 144 mises à jour par seconde et sur une horloge pilotée ; deux boucles en `Parallel` sans influence ; deux directeurs indépendants ; graine neuve à chaque lecture ; fréquences selon les poids sur 10 000 tirages à graine fixe ; poids 0 jamais tiré ; durée dans les bornes ; arrêt, échec et `ExitOnInput` dans une branche ; `Play` appelé depuis `ActionStarted` d'une action à hasard ; boucle sans fin sur un `Parallel` d'`Event` jouée sur l'horloge du monde ; aucune allocation par tirage. Docs : guides moteur et architecture. Commit : `feat(cutscenes): play random choices and varying delays from a seed`

## 2. Éditeur

- [x] ✅ 2.1 Modifier l'arbre et les propriétés (M ; D2, D11). Catalogue, menu, résumé, Inspector, enveloppe, dégroupage, placement, étirement. Tests : poids conservé par déplacement, copie, enveloppe, annulation et rétablissement ; refus du dégroupage ; `At` déplacé sans changer l'écart ; règles de placement, d'aimantation et de `Wait` avec un `RandomChoice`. Commit : `feat(editor): edit random cutscene branches and delays`
- [x] ✅ 2.2 Garder la graine de l'aperçu (S ; D9). Session, compagnes, chemin de `Restart` séparé. Tests : mêmes tirages après `Play`, un déplacement en avant et en arrière, un recul d'une image, une reprise depuis l'instant 0 et une modification pendant la lecture ; graine suivante à `Restart`. Commit : `feat(editor): keep the random draws of the preview when seeking`
- [x] ✅ 2.3 Montrer les tirages sur la frise (M ; D10). Projection, plage, branches estompées, tête de lecture, ligne d'état. Tests : durées et branche égales à celles d'une lecture de même graine ; branches non tirées exclues de la durée, de la boucle, du trajet des sprites et de l'aimantation ; `MapPlayTime` sans repli quand la boucle a du hasard ; choix imbriqués ; cutscene sans hasard inchangée. Docs : guide de l'éditeur, une capture. Commit : `feat(editor): show the random draws on the cutscene timeline`

## 3. Exemple et fin

- [x] ✅ 3.1 Ajouter l'exemple (S). `Projects/SpriteCutsceneSample` : `Cutscenes/random.cutscene` et `RandomWorld.world`, un disque lumineux qui clignote et un anneau qui passe à des moments variables. Tests de données ; exemple joué dans l'aperçu ; README. Commit : `feat(samples): add a cutscene with random branches and delays`
- [ ] 🧪 3.2 Valider l'ensemble (S). Deux solutions, suite complète par groupes sous le chien de garde, `openspec validate add-cutscene-random --strict`, `python -I Tools/check_docs.py --strict`, relecture indépendante. 🧪 tant que l'essai de l'auteur manque. Commit : `docs(openspec): record the validation of the random cutscenes`
  - Fait le 2026-12-26 : deux solutions sans erreur ; suite complète au commit `031af0589`, 21721 tests réussis, 0 échec, 42 groupes ; `openspec validate --strict` et `check_docs.py --strict` sans erreur ; relecture indépendante, quatre défauts mineurs corrigés dans `031af0589` ; `origin/main` n'avait pas avancé.
  - Seconde relecture indépendante, approuvée avec quatre réserves, traitées : tests du câblage de l'éditeur (bouton `Restart`, modification pendant la lecture, étirement d'un `Wait` variable, ligne d'état après le premier tour), chacun vu en échec sur le code cassé ; somme d'un délai variable bornée ; en-têtes des quatre documents. Suite complète non relancée après ces corrections, seulement les tests ciblés.
  - Manque : l'essai de l'auteur ci-dessous. Aucun clic réel à la souris : les tests appellent la commande du bouton `Restart`.

### Essai de l'auteur

1. Ouvrir `random.cutscene`, lancer `Play` : le clignotement est irrégulier. Pendant le premier tour, la tête de lecture passe sur les barres ; ensuite elle attend à la fin du tour.
2. Revenir en arrière puis avancer : les mêmes tirages reviennent. `Restart` en donne d'autres.
3. Mettre un poids à 0, enregistrer, rouvrir : la branche ne passe plus.
