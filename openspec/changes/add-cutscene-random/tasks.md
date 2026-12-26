# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Taille : S petite, M moyenne.

- **Approbation** : en attente. Aucun code avant l'accord de l'auteur sur `design.md`, Points ouverts.
- **Builds** : `CasaEngine.Editor.MonoGame.sln` à chaque tâche de code ; aussi `CasaEngine.MonoGame.sln` pour 1.1, 1.3, 3.1 et 3.2.
- **Test rouge d'abord.** Tests ciblés : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`. Suite complète en 3.2 seulement.
- **Documentation** : dans le commit de la tâche.

Ordre : 1.1 à 1.3, puis 2.1 à 2.3, puis 3.1 et 3.2.

## 1. Runtime

- [ ] ⏳ 1.1 Partager le tirage sans état (S ; D4). Déplacer la fonction de `ScreenTransitionGeometry.Draw` dans `CasaEngine/Core/Randomization/`, appelée par les deux. Tests : valeurs égales à celles d'avant sur une table fixée, répartition uniforme. Commit : `refactor(core): share the stateless seeded draw`
- [ ] ⏳ 1.2 Lire, valider et enregistrer les données (M ; D1, D2, D3, D7, D8). `RandomChoice`, `weight`, `random_extra_seconds` : données, chargeur, validateur, écriture, fidélité de chargement, listes d'enfants du directeur et du validateur. Tests : aller-retour, défauts non écrits, fichiers actuels identiques à l'octet, chaque erreur de D7, références manquantes dans une branche non tirée. ADR `Proposed` (numéro à demander) et index. Commit : `feat(cutscenes): describe random choices and varying delays`
- [ ] ⏳ 1.3 Jouer le hasard (M ; D4, D5, D6). Exécution, `RandomSeed`, `PlayRandomSeed`. Tests : même graine et mêmes tirages à 30, 60 et 144 mises à jour par seconde et sur une horloge pilotée ; deux boucles en `Parallel` sans influence ; deux directeurs indépendants ; graine neuve à chaque lecture ; fréquences selon les poids sur 10 000 tirages à graine fixe ; poids 0 jamais tiré ; durée dans les bornes ; arrêt, échec et `ExitOnInput` dans une branche ; aucune allocation par tirage. Docs : guides moteur et architecture. Commit : `feat(cutscenes): play random choices and varying delays from a seed`

## 2. Éditeur

- [ ] ⏳ 2.1 Modifier l'arbre et les propriétés (M ; D2, D11). Catalogue, menu, résumé, Inspector, enveloppe, dégroupage, placement, étirement. Tests : poids conservé par déplacement, copie, enveloppe, annulation et rétablissement ; refus du dégroupage ; `At` déplacé sans changer l'écart. Commit : `feat(editor): edit random cutscene branches and delays`
- [ ] ⏳ 2.2 Garder la graine de l'aperçu (S ; D9). Session, compagnes, ligne d'état, `--cutscene-preview-seed`. Tests : mêmes tirages après un déplacement en avant et en arrière, un recul d'une image et une modification ; tirage neuf à `Play` et `Restart`. Commit : `feat(editor): keep the random draws of the preview when seeking`
- [ ] ⏳ 2.3 Montrer les tirages sur la frise (M ; D10). Projection, plage, branches estompées, « ≈ ». Tests : durées et branche égales à celles d'une lecture de même graine, `Repeat` fini et sans fin, choix imbriqués, cutscene sans hasard inchangée. Docs : guide de l'éditeur, une capture. Commit : `feat(editor): show the random draws on the cutscene timeline`

## 3. Exemple et fin

- [ ] ⏳ 3.1 Ajouter l'exemple (S). `Projects/SpriteCutsceneSample` : `Cutscenes/random.cutscene` et `RandomWorld.world`, un disque lumineux qui clignote et un anneau qui passe à des moments variables. Tests de données ; exemple joué dans l'aperçu ; README. Commit : `feat(samples): add a cutscene with random branches and delays`
- [ ] ⏳ 3.2 Valider l'ensemble (S). Deux solutions, suite complète par groupes sous le chien de garde, `openspec validate add-cutscene-random --strict`, `python -I Tools/check_docs.py --strict`, relecture indépendante. 🧪 tant que l'essai de l'auteur manque. Commit : `docs(openspec): record the validation of the random cutscenes`

### Essai de l'auteur

1. Ouvrir `random.cutscene`, lancer `Play` : le clignotement est irrégulier et la tête de lecture passe sur les barres.
2. Revenir en arrière puis avancer : les mêmes tirages reviennent. `Restart` en donne d'autres.
3. Mettre un poids à 0, enregistrer, rouvrir : la branche ne passe plus.
