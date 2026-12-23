# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche `fix/testhost-user-object-leak` de CasaEngine, créée depuis `origin/main` ; branche de MGUI créée depuis `origin/develop`.

Règle de tout le chantier : aucune suite complète en un seul processus ; les tests se lancent par groupe d'espace de noms, un à la fois, sans parallélisation, sous le chien de garde réglé à 2 000 objets USER ; aucune relance automatique ; un arrêt par le chien de garde passe la tâche en ⚠️.

## 1. Outillage de diagnostic et analyse de cause

- [x] ✅ 1.1 Ajouter `Tools/test-resources/watchdog.ps1` et `Tools/test-resources/run-test-groups.sh` (design D5), et écrire `docs/audits/testhost-user-object-exhaustion.md` (analyse de cause, tests touchés, mesures d'avant le correctif, expérience de preuve, hypothèses non établies) avec sa ligne dans `docs/audits/README.md`. Validation : le lanceur, sur le code non corrigé, reproduit pour `CasaEngine.Tests` (filtre sans test, `Core`) et `MGUI.Tests` (filtre sans test) des maxima du même ordre que ceux de `proposal.md`, notés sous la tâche ; contrôle des règles de `Tools/check-docs.sh` sur les deux fichiers de `docs/`.
  - Fait : `watchdog.ps1` (colonne mémoire privée ajoutée), `run-test-groups.sh`, et `summarize-samples.py` qui résume un fichier de relevés. Sur le code non corrigé : 824 (`CasaEngine.Tests`, aucun test), 972 (`Core`), 195 (`MGUI.Tests`, aucun test), contre 878, 956 et 177 dans `proposal.md`.
  - `Tools/check-docs.sh` complet non lancé (plus d'une heure) : contrôle ciblé des deux fichiers, liens et index, sans violation.
- [x] ✅ 1.2 Journal de ressources par test, sur demande, dans `CasaEngine.Tests/Diagnostics/` (design D5). Validation : build de `CasaEngine.Tests` ; groupe `Core` lancé avec la demande : le CSV contient 23 lignes ; lancé sans : aucun fichier ; les deux résultats notés sous la tâche.
  - Fait : `CasaEngine.Tests/Diagnostics/ResourceLogTestFramework.cs`, framework xunit déclaré au niveau de l'assembly, activé par la variable `CASAENGINE_TEST_RESOURCE_LOG` (chemin du CSV). L'API d'extension de xunit 2.9.3 convient, pas de repli. Groupe `Core` avec la variable : 23 lignes pour 23 tests (plus l'en-tête) ; sans : aucun fichier, 23 tests réussis.
  - Limite : les compteurs sont ceux du processus ; l'écart par test n'a de sens que sans parallélisation.

## 2. Correctif de CasaEngine.Tests

- [x] ✅ 2.1 Pompe d'événements SDL sur le thread des tests GPU (design D1) et test de non-régression du repos (design D6). Validation : build ; groupes `Core`, `Physics`, `Rendering`, `Video` et `UI` sous le lanceur, sans arrêt du chien de garde, maxima notés sous la tâche à côté des valeurs d'avant ; contrôle négatif : pompe désactivée, le test de non-régression échoue.
  - Fait, avec un écart de design (D1 bis) : la pompe seule a laissé le groupe `UI` monter à 2 245 (arrêt du chien de garde, 198 tests passés) parce qu'un travail long occupe le thread. Cause trouvée par mesure : le pilote de manettes « raw input » de SDL. L'hôte pose `SDL_JOYSTICK_RAWINPUT=0` ; la pompe reste.
  - Maxima d'objets USER avec les deux barrières (avant → après) : aucun test 878 → 14 ; `Core` 956 → 14 ; `Physics` 2 213 tué → 14 (733 tests) ; `Rendering` 14 (2 163 tests, 20 s) ; `Video` 18 (372 tests) ; `UI` 18 (809 tests, 43 s). Aucun arrêt du chien de garde.
  - Tests de non-régression : `GpuDeviceHostResourceTests`, repos et thread occupé, 2 sur 2. Contrôles négatifs : sans les deux barrières, processus arrêté par le chien de garde ; sans la désactivation du pilote (pompe active), le test du thread occupé échoue (27 → 1 263 en 1 s).
  - Relevé hors sujet, non traité : mémoire privée du `testhost` jusqu'à 3 965 Mo pendant le groupe `UI`.
- [x] ✅ 2.2 Création du périphérique au premier test graphique et ignorance à l'exécution (design D2). Validation : build ; filtre sans test graphique : maximum d'objets USER noté, et relevé des fenêtres du processus sans fenêtre SDL ; groupe `Rendering` : même nombre de tests réussis qu'avant (2 163) ; essai du périphérique indisponible (création forcée en échec, modification locale non commitée) : les tests graphiques sont rapportés ignorés avec la raison.
  - Fait : voie (b) du design. La voie (a) est écartée par essai : xunit 2.9.3 rapporte en échec une exception dont le message commence par `$XunitDynamicSkip$`. `GpuFact` et `GpuTheory` (ce dernier vit dans `CasaEngine.Tests/Video/WorldVideoHarness.cs`) passent par des découvreurs dont le cas de test sonde le périphérique à l'exécution ; `GpuDeviceHost.Invoke` crée le périphérique à son premier appel.
  - Mesures : filtre sans test et `Core` : 1 objet USER et 0 objet GDI au maximum (avant : 878 et 956, puis 14 après la tâche 2.1), donc aucune fenêtre ; `Rendering` 2 163 réussis, `Video` 372 réussis, maxima 14 et 18.
  - Périphérique indisponible (échec forcé, modification locale retirée) : `Video` 208 réussis et 164 ignorés sur 372, `UI.Backend` 65 ignorés sur 65, aucun échec.
- [x] ✅ 2.3 Libération du jeu de test à la fin du processus, attente bornée (design D3). Validation : build ; groupes `Rendering` et `Video` : code de sortie 0 et durée de processus comparable à celle de la tâche 2.2, notée.
  - Fait : sur `ProcessExit`, la file est fermée et le thread GPU libère le jeu, attente bornée à 2 s. Vérifié par un marqueur temporaire retiré avant le commit : libération en 4 ms dans les processus de `Rendering` et de `Video` ; rien dans celui de `Core`, où l'hôte n'est jamais construit. Codes de sortie 0 ; durées : `Rendering` 19 s (20 s en 2.2), `Video` 6 s (7 s).
- [x] ✅ 2.4 Traits `Category=Graphics` et `Category=NativeWindow` portés par `GpuFactAttribute` et `GpuTheoryAttribute` (design D4). Validation : build ; `dotnet test --filter "Category=Graphics" --list-tests` liste les tests graphiques ; un groupe lancé avec `Category!=Graphics` ne crée aucune fenêtre, mesure notée.
  - Fait : les deux cas de test graphiques ajoutent les traits dans `Initialize` (plus simple que `ITraitAttribute`, même effet pour le filtre). `--filter "Category=Graphics" --list-tests` : 656 tests sur 14 935. Lanceur étendu par `TEST_EXTRA_FILTER`.
  - Mesures : `Rendering` avec `Category!=Graphics` : 1 789 réussis, 1 objet USER au maximum ; avec `Category=Graphics` : 374 réussis, 14 (1 789 + 374 = 2 163). `Video` : 208 et 164 (372), maxima 5 et 14.
- [x] ✅ 2.5 ADR dans `docs/decisions/` (pompe, création paresseuse, catégories, politique de suite complète) avec sa ligne d'index, et `docs/architecture/test-resource-safety.md` avec sa ligne dans `docs/architecture/README.md` ; ligne de `docs/documentation-coverage.md` si un système du suivi est concerné, sinon justification notée. Validation : chaque commande citée a été lancée telle quelle ; contrôle des règles de `Tools/check-docs.sh` sur les fichiers changés.
  - Fait : ADR-0390 (`Proposed`) et `docs/architecture/test-resource-safety.md`, lignes d'index ajoutées. Pas de ligne dans `docs/documentation-coverage.md` : le suivi liste les 34 systèmes du moteur et de l'éditeur, les tests n'en sont pas un.
  - Commandes du document lancées telles quelles : liste `Category=Graphics` (656), lanceur sur `Core` et `Physics` (code 0, 1 objet USER), résumé des relevés, journal par test (24 lignes) ; les deux filtres simples ont été lancés par le lanceur avec `--no-build`. Contrôle ciblé des règles de `Tools/check-docs.sh` sur les fichiers changés : sans violation.

## 3. Correctif de MGUI.Tests (sous-module)

- [x] ✅ 3.1 Dans MGUI : pompe d'événements SDL et attente bornée dans `MGUI.Tests/Integration/GpuDeviceHost.cs`, création paresseuse et traits comme en 2.2 et 2.4, test de non-régression du repos. Validation : build de `MGUI.Tests` ; filtre sans test et groupe `Integration` sous le lanceur, sans arrêt du chien de garde (avant : 2 052 en 2 s), maxima notés ; contrôle négatif du test de non-régression.
  - Fait : branche MGUI `xcasadio/gpu-test-host-leak` depuis `origin/develop` (`15a00ef0`). Même correctif que 2.1 à 2.4 (désactivation du pilote, pompe avec attente bornée, création paresseuse, libération à la sortie, traits), plus `GpuDeviceHostResourceTests`.
  - Mesures : filtre sans test 195 → 1 objet USER ; `Integration` 2 052 tué après 36 tests → 15 au maximum, 103 tests réussis en 72 s. `Category=Graphics` : 63 tests. Contrôle négatif (pilote laissé actif, pompe active) : le test du thread occupé échoue (17 → 1 265 en 1 s).
- [x] ✅ 3.2 Dans MGUI : ADR dans `MGUI/Docs/decisions/` avec sa ligne d'index, et règle de tests dans les règles de MGUI (design D7). Validation : l'ADR est dans l'index.
  - Fait : MGUI ADR-0049 (`Proposed`) dans l'index ; section « Test runs and native resources » dans `MGUI/.github/copilot-instructions.md`.
- [x] ✅ 3.3 Fusionner la branche MGUI dans une branche de `develop` (`--no-ff`) et monter le pointeur du sous-module. Validation : `git submodule status` montre le commit ; `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` buildent sans erreur.
  - Fait : fusion `7b501b25` sur la branche MGUI `xcasadio/develop-gpu-test-host-leak`, partie de `origin/develop` ; pointeur monté. `CasaEngine.MonoGame.sln` : 0 erreur, 389 avertissements ; `CasaEngine.Editor.MonoGame.sln` : 0 erreur, 481 avertissements.
  - Les mises à jour de ce fichier pour 3.1 et 3.2 sont dans le commit de 3.3 : leurs commits de code sont dans MGUI (`b24c5286`, `8c78d8e8`).

## 4. Règles des agents

- [x] ✅ 4.1 Sous-section de tests dans `AGENTS.md` §6 (design D7), même règle en court dans `.claude/agents/build-ci.md` et `.github/agents/build-ci.agent.md`. Validation : les commandes citées ont été lancées telles quelles ; les deux fichiers jumeaux portent le même texte.
  - Fait : sous-section « Lancer les tests sans épuiser la machine » d'`AGENTS.md` §6 (`CLAUDE.md` l'importe, rien à y changer) ; même ligne dans les deux fichiers de l'agent `build-ci`. Les deux commandes citées ont été lancées telles quelles aux tâches 2.4 et 2.5.
  - Non fait, hors périmètre (design Q2) : les règles globales de l'auteur.

## 5. Validation d'ensemble

- [x] ✅ 5.1 Tous les groupes d'espace de noms de `CasaEngine.Tests` puis de `MGUI.Tests`, un à la fois sous le lanceur, avec relevé de la mémoire du processus (design D1, limite connue). Validation : aucun arrêt du chien de garde ; somme des tests égale au total d'avant (15 059 et 5 408) ou écart expliqué ; table des maxima par groupe ajoutée à `docs/audits/testhost-user-object-exhaustion.md` ; `openspec validate --all`.
  - Fait, à CasaEngine `b7ea8ca12` et MGUI `b33cb5ff` : `CasaEngine.Tests`, 36 groupes, 15 061 réussis, 0 échec, 0 ignoré (15 059 avant, plus les deux tests de non-régression), maximum de 18 objets USER ; `MGUI.Tests`, 23 groupes, 5 410 réussis (5 408 plus deux), maximum de 15. Aucun arrêt du chien de garde. Tables par groupe dans la partie 8 de l'analyse de cause. `openspec validate --all` : sans échec.
  - Mémoire (design D1, limite connue) : jusqu'à 6 Go de mémoire privée dans certains groupes, non mesurée avant le correctif ; le pilote désactivé, aucun événement d'entrée n'est mis en file. Consigné comme observation, pas de tâche `PollEvent` ajoutée.
  - Revue indépendante (agent opus, 2026-12-23) : REFUTED sur l'outillage, hôte GPU jugé sain. Trois défauts bloquants corrigés dans `b7ea8ca12` (handle de processus fermé après un GC, chien de garde qui visait aussi les worktrees voisins, lanceur sans contrôle du chien de garde), plus le contrôle des paramètres d'un fait rendu au découvreur et les limites des tests de non-régression écrites. Vérifié par quatre lancements du lanceur : normal (0), chien de garde absent (3), seuil dépassé (2), groupe vide (1). Pas de seconde revue après correction.
  - Limite relevée par la revue, documentée et non corrigée : un test non graphique qui toucherait `Threading` de MonoGame avant le premier test graphique du processus ferait ignorer les tests graphiques ; aucun groupe ne rapporte de test ignoré.

## Workflow follow-up

- Revue de l'auteur ; push de MGUI `develop` et fusion dans `main` sur sa demande seulement.
- Apport du correctif aux autres worktrees (design Q3).
- `openspec archive fix-testhost-user-object-leak` après la fusion.
