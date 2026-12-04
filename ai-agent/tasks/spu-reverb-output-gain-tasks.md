# Plan agent IA — Gain de sortie de la réverbe du SPU logiciel

Plan d'exécution d'une correction de `PsxSpuReverb`, relevée par une revue en lecture seule du 2026-11-30 (dans le projet
qui utilise le SPU pour rendre sa musique hors ligne). La décision D1 ci-dessous a été arbitrée avec l'auteur le
2026-11-30 : **ce plan l'applique, il ne la rediscute pas**.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Rendre à la sortie de la réverbe son gain : la partie humide sort aujourd'hui à la moitié de son niveau (−6,02 dB, à toutes
les fréquences). Le chantier livre la correction, ses tests, la mise à jour de `docs/engine/psx-spu.md` et un ADR. Il ne
touche ni la formule de la réverbe, ni les coefficients du FIR, ni le reste du SPU.

## État vérifié du dépôt (2026-11-30)

- **La cause.** `PsxSpuReverb.Process` (`CasaEngine/Framework/Audio/Psx/PsxSpuReverb.cs:91-102`) :
  - il calcule la formule une trame de 44 100 Hz sur deux ;
  - il écrit sa sortie dans l'historique `_outLeft`/`_outRight`, et 0 sur l'autre trame ;
  - il filtre cet historique par `Fir`, qui divise par 8000h (`:108-124`), la même division qu'à l'entrée.
  - Les coefficients par défaut (`PsxSpuDefaultReverbFir.cs:18-50`) somment à 32 768 : gain 1 en continu. Un signal où un échantillon sur deux vaut 0 sort donc à 0,5.
  - Calcul fait sur la table par défaut :
    - la phase où l'échantillon tombe sur le tap central ne voit que lui (16 382 / 32 768) ;
    - l'autre phase voit les taps pairs (16 386 / 32 768) ;
    - les deux font 0,5, sans image ajoutée. Le défaut est un niveau, pas un timbre.
- **Ce qui est déjà écrit.**
  - Le commentaire de `PsxSpuReverb.cs:104-107` dit « no gain compensation ».
  - ADR-0058 (`docs/decisions/0058-a-software-playstation-spu-hosted-by-the-software-audio-backend.md:48-49`) et `docs/engine/psx-spu.md:100-105` disent : « may come out about half as loud as on the console (output FIR gain not compensated) ».
  - Le point O19 et D26 d'`ai-agent/tasks/audio-modern-tasks.md:170` disent que les lectures ambiguës se jugent par une écoute comparée à un enregistrement de la console.
- **Références lues.**
  - **psx-spx**, « SPU Reverb Buffer Resampling » (https://psx-spx.consoledev.net/soundprocessingunitspu/), donne les taps mais aucun gain pour la sortie.
  - **L'émulateur pcsx-redux**, dans la branche du fork de l'auteur `xcasadio/spu-wav-capture`, `src/spu/reverb.cc:77-85` et `:105-115` :
    - en sortie, les 39 taps se partagent entre les deux phases : 4000h seul d'un côté, 16 382 de l'autre ;
    - il divise donc la sortie par 4000h, et l'entrée par 8000h.
  - **DuckStation**, `src/core/spu.cpp`, `ProcessReverb`, selon la revue : son FIR de sortie se décale de 14.
  - **Lecture seule.** Rien de ces codes n'est copié.
- **Tests existants.** `CasaEngine.Tests/Audio/Psx/PsxSpuReverbTests.cs` (386 lignes) recalcule la formule dans un modèle à part. Ce modèle filtre l'entrée et la sortie par le même `Filter`, qui divise par 8000h (`:131-143`, `:202-206`). Il reproduit donc le défaut, comme `psx-spu.md:100-103` le prévoit.
- **Branche.** Le sous-module est extrait sur `chantier/skinned-vertex-colour-step-animation` (`65e902c4`, un commit de documentation devant `main`), le travail d'une autre session. `main` = `origin/main` = `fbf4a233` (`git rev-parse`). Deux dossiers `Projects/*/.casaeditor/` non suivis appartiennent à l'auteur : ne pas les indexer.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Corriger le gain de la sortie de la réverbe (réponse de l'auteur du 2026-11-30 : « Oui, la réverbe »). |

## Points à valider

| Réf | Proposition |
|---|---|
| P1 | **Forme de la correction.** La sortie garde l'historique à zéros intercalés, mais son filtrage divise par 4000h au lieu de 8000h (gain 2, le facteur d'un suréchantillonnage par 2). L'entrée garde 8000h. Avec la table par défaut, les deux phases donnent 0,99988 et 1,00012. Autre choix, écarté : filtrer en deux phases sans zéros, comme pcsx-redux ; même gain, plus de code changé. |
| P2 | **Tests.** D'abord un test rouge, indépendant du modèle : un échantillon constant à l'entrée de la sortie donne, une fois le filtre amorcé, la même valeur à ±1 près. Ensuite le modèle de `PsxSpuReverbTests` filtre sa sortie avec 4000h, et les tests existants repassent. |
| P3 | **Documentation.** Un nouvel ADR, « the reverb output resampling has a gain of two ». Il complète ADR-0058, dont la phrase sur le niveau devient fausse. Il cite psx-spx et la raison du facteur 2. ADR-0058 reçoit une ligne qui renvoie au nouvel ADR. `docs/engine/psx-spu.md:100-105` retire la conséquence « about half as loud ». |
| P5 | **D26 d'`audio-modern-tasks.md`.** D26 veut que les lectures ambiguës se jugent par une écoute comparée à un enregistrement de la console. Ici, le facteur 2 ne se lit pas : il se calcule, puisqu'un signal dont un échantillon sur deux vaut 0 sort à 0,5 d'un filtre de gain 1, et deux émulateurs en tiennent compte. La correction se fait sans enregistrement ; l'écoute reste à l'auteur. |
| P4 | **Branche.** `chantier/spu-reverb-output-gain`, créée depuis `main` (`fbf4a233`), dans un worktree à part, `git worktree add`, pour ne pas changer la branche extraite par l'autre session. Build et tests se font dans ce worktree. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/spu-reverb-output-gain`**, créée depuis `main` dans un worktree séparé (P4). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build obligatoire** (`dotnet build CasaEngine.MonoGame.sln`) et **tests** (`dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`) avant tout ✅.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, messages de commit, `docs/` et ADR en anglais.
- Rappel moteur : `Process` est un chemin chaud, sans allocation (le test `RenderDoesNotAllocateWithTheReverbRunning` le garde).

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : toute la suite passe, avec le nouveau test.
- Démo audio (« Audio demo », mode stress, touche G) : elle démarre le SPU avec la réverbe et doit tourner sans erreur. L'écoute du niveau de la réverbe reste à l'auteur (D26 d'`audio-modern-tasks.md`).

---

## Phase 1 — Gain de sortie

### ✅ T1.1 — Sortie de la réverbe au gain 2, avec ses tests

- Objectif : la partie humide sort à son niveau (P1), prouvé par un test qui ne dépend pas du modèle (P2).
- Fichiers : `CasaEngine/Framework/Audio/Psx/PsxSpuReverb.cs`, `CasaEngine.Tests/Audio/Psx/PsxSpuReverbTests.cs`.
- Étapes :
  1. Écrire le test du gain de sortie et le voir échouer (0,5 au lieu de 1).
  2. Dans `PsxSpuReverb`, un filtrage de sortie qui divise par 4000h, avec saturation à 16 bits comme aujourd'hui ; l'entrée inchangée. Mettre à jour le commentaire de `:104-107` et celui de la classe.
  3. Le modèle de `PsxSpuReverbTests` filtre sa sortie avec 4000h ; les tests existants repassent.
- Validation : build 0 erreur ; suite de tests complète verte ; le nouveau test rouge avant l'étape 2, vert après.
- Commit : `fix(audio): restore the gain of the SPU reverb output resampling`
- Note (2026-11-30) :
  - **Le test rouge d'abord.** `OutputResamplingKeepsTheLevelOfTheFormulaOutput` tient la sortie de la formule constante à 16 383. Avant la correction, la sortie valait 8 192 ; après, elle égale 16 383 à ±2 près.
  - **La correction.** `Fir` prend son décalage : 15 en entrée, 14 en sortie.
  - **Le modèle des tests** filtre sa sortie avec 14 : les deux tests qui comparent au modèle repassent à l'échantillon près.
  - **Une tolérance doublée.** Le test des volumes négatifs compare une sortie à son image : l'écart toléré passe de 2 à 4. L'arrondi par plancher de chaque produit laisse une unité, que le filtre de sortie, de gain 2, double ; l'écart relevé était de 3.
  - **Validation.** `dotnet build CasaEngine.MonoGame.sln` : 0 erreur, aucun avertissement dans les fichiers touchés. `dotnet test` : 8 808 réussis, 0 échec.
  - **Démo audio non lancée.** Les règles du projet qui pilote ce chantier n'autorisent qu'un seul lancement de fenêtre : la démo reste à l'auteur.

### ✅ T1.2 — ADR et documentation

- Objectif : la décision et ses raisons sont écrites (P3).
- Fichiers : `docs/decisions/<numéro libre>-the-reverb-output-resampling-has-a-gain-of-two.md`, `docs/decisions/README.md`, `docs/decisions/0058-…md` (une ligne de renvoi), `docs/engine/psx-spu.md`.
- Étapes :
  1. Écrire l'ADR avec le skill `adr` : contexte (le calcul de l'état vérifié), décision, références lues, conséquences (toute réverbe rendue par le SPU double sa partie humide).
  2. Renvoi depuis ADR-0058 ; retirer « about half as loud » de `psx-spu.md`.
- Validation : liens relus ; build inchangé.
- Commit : `docs(audio): record the gain of the SPU reverb output resampling`
- Note (2026-11-30) :
  - **ADR-0160**, « The reverb output resampling has a gain of two », est écrit et indexé. Le numéro est libre sur toutes les branches locales. (Numéro d'avant la renumérotation du 2026-12-04 : ADR-0160 est devenue ADR-0263.)
  - **Les renvois.** ADR-0058 reçoit son renvoi dans son statut et dans l'index ; son texte n'est pas réécrit.
  - **`docs/engine/psx-spu.md`.** La conséquence « about half as loud » est retirée, et le gain ne figure plus parmi les points ouverts de psx-spx. La ligne « Decisions: see ADR-0263 » est ajoutée.
  - **Vérification D-23.** Aucun nom de jeu ni de projet n'apparaît dans les fichiers du chantier : `rg -i` sur le motif large, aucun résultat.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Le merge dans `main` est fait le 2026-11-30, sur l'accord de l'auteur (« Oui, fusionne »). La mise à jour du pointeur du sous-module dans le projet qui l'utilise reste sa décision. | après T1.2 |

## Hors périmètre

- Les coefficients du FIR (formule par défaut, ADR-0062) et la forme de la formule.
- L'alternance gauche/droite et les saturations intermédiaires de la formule : écarts réels mais inaudibles, selon la même revue.
- Le rééchantillonnage du mixeur logiciel vers 48 kHz (interpolation à 4 points sans filtre) : autre sujet.
- Une comparaison à un enregistrement de la console.
