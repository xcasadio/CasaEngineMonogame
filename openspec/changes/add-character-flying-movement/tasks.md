# Tasks

Chaque tâche est un commit qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt).

Plan approuvé par l'auteur le 2026-12-23 ; ses réponses sont dans `proposal.md`.

Branche dédiée créée depuis `main`. Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests ciblés : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~CharacterController|FullyQualifiedName~CharacterMotion"`, plus le filtre de la tâche. Les tests existants ne sont pas modifiés.

## 1. Mode, réglages et mouvement libre

- [x] ✅ 1.1 Ajouter le mode, les réglages de vol et leur chargement (design, décisions 1 et 4), et écrire l'ADR avec son index. Validation : nouveaux tests des défauts, des valeurs refusées, du mode inconnu et d'un fichier sans clé de vol ; tests ciblés et build du moteur verts ; `check-docs` sans violation sur l'ADR.
  - Commit : `feat(character): add the movement mode and the flying settings`
- [x] ✅ 1.2 Ajouter l'intention 3D, l'accélération exacte, les deux arrêts, l'état `Flying` et les transitions (décisions 2, 3, 5 et 9). Mettre à jour `character-motion.md` et `character-controller-features.md`. Validation : nouveau `CharacterControllerFlyingTests.cs`, qui couvre les scénarios de mode, d'intention, d'accélération et d'arrêt, l'égalité à 30, 60 et 144 mises à jour par seconde, et l'absence d'allocation ; tests ciblés et build verts.
  - Commit : `feat(character): fly with a three-dimensional intent`
- [x] ✅ 1.3 Ajouter l'esquive 3D à direction fixe, son annulation et sa vitesse de sortie (décisions 3 à 5). Mettre à jour les mêmes guides. Validation : tests des scénarios d'esquive, de la fin au milieu d'une mise à jour, de la même distance aux trois cadences, et d'une trajectoire courbe faite par l'intention, identique au pas fixe ; tests existants de l'esquive au sol verts.
  - Commit : `feat(character): dash in three dimensions while flying`

## 2. Collisions et état

- [x] ✅ 2.1 Écrire la boucle de collision du vol, `ContactNormal` et le message sur le champ de collision (décisions 6 à 8). Documenter dans les guides et dans `docs/architecture/character-motion.md`. Validation, avec le vrai moteur physique :
  - mur, sol, plafond, pente, arête et coin aigu ; mur mince à grande vitesse ;
  - contact signalé à chaque mise à jour à 144 par seconde, et arrêt à la marge près aux trois cadences ;
  - corps incliné, sonde d'obstacles, vol au-dessus du vide avec un champ de collision ;
  - aucune allocation ; tests ciblés et build verts.
  - Commit : `feat(character): resolve collisions while flying`
- [x] ✅ 2.2 Compléter les données d'animation et les instantanés (décision 9), avec leur documentation. Validation : tests des données en montée, en esquive et en marche ; aller-retour d'un état capturé pendant une esquive ; lecture d'un ancien instantané ; tests ciblés et build verts.
  - Commit : `feat(character): expose the flying state to animations and snapshots`

## 3. Éditeur

- [x] ✅ 3.1 Enregistrer le mode et les réglages de vol, sans écrire les défauts (décision 4). Validation : `CharacterControllerComponentSerializationTests` étendu : aller-retour, et aucune clé de vol dans le contrôleur de `WalkMeshWorld.world` relu puis enregistré ; builds des deux solutions.
  - Commit : `feat(editor): save the flying settings of a character controller`
- [ ] 🧪 3.2 Ajouter la section d'Inspecteur (décision 10), avec sa page et sa capture. Validation : tests d'une modification, de son annulation et d'une valeur refusée ; build de l'éditeur ; ouverture d'une copie temporaire de `WalkMeshSample`. Reste 🧪 tant que l'auteur ne l'a pas vue.
  - Commit : `feat(editor): edit the character controller settings in the inspector`

## 4. Démo

- [ ] 🧪 4.1 Créer `FlyingCharacterDemo`, ses commandes et sa ligne dans `demos-and-samples.md` (décision 11). Reprendre ses extraits dans `character-motion.md`. Validation : build ; démo lancée une fois, avec une capture relue. Reste 🧪 jusqu'à l'essai de l'auteur, au clavier et à la manette.
  - Commit : `feat(demos): add the flying character demo`

## 5. Intégration

- [ ] 🧪 5.1 Contrôler l'ensemble. Validation, avec les résultats notés sous la tâche :
  - builds des deux solutions ; `WalkMeshSample` et les démos `TriangleCollisionFieldDemo` et `PlayerInputDemo` lancés une fois ;
  - suite de tests par groupes avec `Tools/test-resources/run-test-groups.sh`, sans autre `testhost` en cours ;
  - `bash Tools/check-docs.sh --strict` et `openspec validate --all` ; ligne S06 de `docs/documentation-coverage.md` à jour ;
  - revue du code par un agent indépendant, et des guides par `doc-verifier`.
  - Commit : `docs(character): record the validation of the flying mode`
  - Résultats du 2026-12-23, sur la branche fusionnée avec `origin/main` `a7607c40b` (`d74d0fab8`) :
    - Builds : les deux solutions, code de sortie 0. Tests ciblés (personnage, éditeurs de composants, démos) : 636 réussis.
    - Suite complète : 34 groupes, 14207 tests réussis, 0 échec, puis arrêtée après le groupe `Time` à la demande du coordinateur. **`UI` et `Video` n'ont pas tourné ici** : la suite complète se fait une seule fois, sur la branche commune `ce-union`. La tâche reste 🧪 pour cette raison. Le dossier `Diagnostics` ne contient aucun test.
    - Avant la fusion : `TriangleCollisionFieldDemo` (marche automatique) et `PlayerInputDemo` lancées, captures relues ; `WalkMeshSample` lancé dix secondes sur une copie, journal sans erreur, image non regardée ; cycle de toutes les démos, `result=PASS`, 0 erreur.
    - `openspec validate --all` : 14 réussis. `check-docs.sh` n'a pas été lancé (trop lent, consigne de l'auteur) : contrôle ciblé des liens et des chemins des documents touchés, 0 erreur.
    - Revue du code (agent indépendant, deux passes) : un contact oblique se perdait pendant quelques mises à jour, corrigé (`4a6e5bea9`, `60094b11c`) avec des tests ; les corrections de la seconde passe n'ont pas été relues par un tiers. Limites gardées et documentées dans `character-motion.md` : deux murs à la fois, sonde d'obstacles pendant un glissement, mode changé depuis un événement, marge loin de l'origine.
    - Revue des guides (`doc-verifier`) : le texte sur le vol confirmé, sept points corrigés, dont le nombre de démos (60 enregistrées, 47 au catalogue ; les 13 manquantes sont antérieures à ce changement).

## Workflow follow-up

- Essai de l'auteur (tâches 3.2 et 4.1), puis passage de l'ADR à `Accepted`.
- Fusion et archivage sur demande de l'auteur.
- Ensuite, `add-battle-flight` peut lever son blocage sur ce changement.
