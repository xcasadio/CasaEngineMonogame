# Plan agent IA — Restructuration des documents

Plan d'exécution du chantier demandé par l'auteur le 2026-11-29 : rendre `docs/` (qui absorbe l'ancien dossier `ai-agent/`, D10) lisible par un agent IA sans lire les fichiers en entier.
Les décisions D1 → D14 ci-dessous ont été arbitrées avec l'auteur les 2026-11-29 et 2026-11-30 : **ce plan les applique, il ne les rediscute pas**.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Un agent trouve une information en lisant le `README.md` du dossier, puis un seul fichier court.
Le chantier livre : un index par dossier, des plans terminés réduits à un résumé, les décisions gardées en ADR, et une documentation du moteur et de l'éditeur vérifiée contre le code.

## État vérifié du dépôt (2026-11-29, `main` à `98ac0f57`)

Les chemins ci-dessous sont ceux d'après le déplacement de T0.0 : à `98ac0f57`, `docs/tasks`, `docs/tasks/archive` et `docs/audits` étaient `ai-agent/tasks`, `ai-agent/tasks/archive` et `ai-agent/audits`, `docs/tasks/README.md` était `ai-agent/README.md` et `docs/plan-template.md` était `ai-agent/plan-template.md`.

Mesures faites avec `fd -e md -d 1 . <dossier> -x wc -l` et `-x cat | wc -c`.

| Dossier | Fichiers `.md` | Lignes | Octets | Fichiers > 300 lignes |
|---|---|---|---|---|
| `docs/engine` | 59 | 18 004 | 885 753 | 14 |
| `docs/editor` | 18 | 6 202 | 256 006 | 6 |
| `docs/editor/ui-screen-editor` | 5 | 838 | non mesuré | 1 |
| `docs/decisions` | 164 | 6 839 | 843 282 | 0 |
| `docs/audits` | 26 | 7 430 | 623 968 | 8 |
| `docs/tasks` | 87 | 31 917 | 3 436 137 | 39 |
| `docs/tasks/archive` | 73 | 28 549 | 2 547 943 | 46 |

- Index existants : `docs/README.md` (135 lignes, 20 017 octets), `docs/decisions/README.md` (182 lignes, 30 497 octets), `docs/tasks/README.md` (200 lignes, **96 670 octets**).
- La colonne « Reste à faire » du tableau de `docs/tasks/README.md` porte des restes qui ne sont pas des statuts de tâche (« reste le push », « validation de l'ADR par l'auteur », « non fusionné ») et qui ne sont écrits nulle part ailleurs.
- Aucun `README.md` dans `docs/engine`, `docs/editor`, `docs/tasks`, `docs/tasks/archive`, `docs/audits` (`fd -i README.md docs ai-agent` à `98ac0f57`).
- Des chemins de `docs/engine` et `docs/editor` sont cités hors des documents : `AGENTS.md`, `README.md`, des `README.md` de `Projects/`, `Tools/automation-smokes.sh`, et des commentaires de plus de 25 fichiers `.cs` (`rg -c 'docs/(engine|editor)/' -g '!docs/**' -g '!ai-agent/**'`). Un chemin de document existant ne doit donc pas changer (P2).
- 144 fichiers de `docs/` citent `docs/tasks` ; 122 fichiers de l'ancien `ai-agent/` citent `docs/engine` ou `docs/editor`. Des fichiers de code, un `.csproj` et un `.sh` citent aussi des plans de `docs/tasks/` (relevé du relecteur du plan).
- 8 fichiers de `docs/tasks` (hors `archive/`) portent déjà `[ARCHIVE]`.
- `docs/audits/editor-remote-control-2-baseline/` contient 24 fichiers `.txt` et un `README.md`.
- Modèles déclarés par les rôles (`~/.claude/agents`, `.claude/agents`) : `scout` et `Explore` haiku ; `executor`, `mech-executor`, `rendering-pipeline`, `editor-mgui`, `mgui-framework`, `physics-integration`, `gameplay-samples`, `build-ci` sonnet ; `verifier`, `plan-verifier` opus.
- Arbre de travail : `.vscode/settings.json` et `Projects/SampleProject/.casaeditor/viewport.editor.json` non suivis, à l'auteur, jamais indexés.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Un plan terminé est réduit à un résumé ; git garde la version complète. |
| D2 | Les audits de `docs/audits/` restent en lecture seule. |
| D3 | La documentation de `docs/engine` et `docs/editor` est vérifiée contre le code, pas seulement réorganisée. |
| D4 | `MGUI/docs` et `NvgSharp` sont hors périmètre. |
| D5 | Les index s'appellent `README.md`. |
| D6 | Ni `revise.md` ni `trace.md`. |
| D7 | Le travail est délégué à des sous-agents, chacun sur le modèle de son rôle : haiku pour lire et chercher, sonnet pour éditer, opus pour vérifier. |
| D8 | Exécution autonome (mode `AUTO`) demandée par l'auteur le 2026-11-29, sans relecture préalable du plan. Ni push ni merge. |
| D9 | Pas de limite de taille de fichier (auteur, 2026-11-30, « on oublie la limite de taille puis exécute »). Les propositions P1, P8 et P9, le découpage de P2, la liste d'exemptions, T2.3, T3.3 et O6 sont retirés. Aucun fichier n'est découpé ni compacté pour sa taille. |
| D10 | Le dossier `ai-agent/` disparaît, tout va dans `docs/` : `docs/tasks/`, `docs/tasks/archive/`, `docs/audits/`, `docs/plan-template.md` (auteur, 2026-11-30). L'ancien `ai-agent/README.md` devient `docs/tasks/README.md`, réparti en T2.1. |
| D11 | Les règles de niveau utilisateur (`~/.claude/rules/agent-workflow.instructions.md`, `~/.claude/skills/plan`, `~/.codex/AGENTS.md`) disent aussi `docs/tasks/` (auteur, 2026-11-30). Elles sont hors dépôt, donc hors commit. |
| D14 | Intégrer `origin/main` (47 commits absents du `main` local, découverts à la fusion) et renuméroter les ADR du chantier qui entrent en collision avec ADR-0165 à ADR-0172 créées à distance (auteur, 2026-11-30, « Oui, intègre »). |
| D13 | Décisions de plans terminés sans ADR : une ADR par plan (auteur, 2026-11-30, « Une ADR par plan »). Lève le blocage de T3.2 et tranche O10. |
| D12 | Les chemins `ai-agent/...` cités dans le code (commentaires `.cs`, `.xaml`, `.csproj`, `.sh`) sont corrigés par remplacement mécanique, sans autre changement, build lancé (auteur, 2026-11-30). |

## Points à valider par l'auteur

Arbitrages proposés par l'agent. En mode `AUTO` ils sont appliqués tels quels ; chacun est réversible par git.

| Réf | Proposition |
|---|---|
| P2 | Aucun document de `docs/engine`, `docs/editor` ni `docs/decisions` ne change de chemin. Pas de sous-dossier par thème : les thèmes sont des sections du `README.md`. |
| P10 | Le remplacement mécanique d'un chemin déplacé (`ai-agent/...`, plan passé dans `archive/`) est fait partout, ADR existantes et audits compris : c'est un chemin, pas le contenu de la décision ou de l'audit. |
| P3 | Chaque document de `docs/engine` et `docs/editor` commence par un bloc fixe : `Status` (`Implemented`, `Partial`, `Design only`), `Verified against` (commit), `Summary` (3 lignes au plus), `Code` (types ou chemins d'entrée). |
| P4 | Ce qu'un document décrit et que le code ne contient pas n'est pas supprimé : il part dans un voisin `<nom>-design-notes.md`, marqué `Design only`. Le document principal ne décrit que ce qui existe. |
| P5 | Résumé d'un plan terminé, une quarantaine de lignes : sujet, dates, branche, commits de fusion, ADR produites, résultat, **restes à faire et points ouverts recopiés** (ceux du plan et ceux de sa ligne du tableau), et la commande `git show <sha>:<chemin>` qui rend la version complète. |
| P6 | Un plan de `docs/tasks/` n'est « terminé » que si une source le dit (toutes les tâches ✅, ou « terminé », « archivé », « plan à archiver ») **et** que ni le plan ni sa ligne du tableau ne nomme de travail restant (tâche 🧪 ou ⚠️, recette, fusion, push, ADR à valider). Tout désaccord entre les deux sources, et tout reste nommé, envoie le plan dans O1 : il reste intact. Les plans déjà dans `archive/` sont terminés par leur emplacement ; leurs restes sont recopiés dans le résumé. |
| P7 | Une décision d'un plan terminé qui n'a pas d'ADR et qui porte sur l'architecture, un format, une API publique ou un backend reçoit une ADR `Proposed`, avec le plan pour `Source`. Les décisions de pure conduite de chantier (branche, mode, ordre) ne deviennent pas des ADR. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/docs-restructure`**, créée depuis `main`. Ne jamais committer sur `main`. Ne jamais pousser.
- **Une seule tâche à la fois**, statut mis à jour dans ce fichier, **un commit par tâche** (un commit par lot pour les tâches à lots), message en anglais `type(area): summary`.
- **Ne rien inventer.** Une phrase de documentation n'est gardée que si le code lu la confirme. Un désaccord que le code ne tranche pas va dans « Points ouverts », le passage est marqué `Unverified`, il n'est ni corrigé ni supprimé.
- **Aucun fichier de code n'est modifié**, sauf `Tools/check-docs.sh` (créé en T0.1) et les chemins de documents cités en commentaire (D12, P10), par remplacement mécanique. Une tâche qui touche un fichier de code lance le build de `CasaEngine.MonoGame.sln`.
- **Jamais indexer** les deux fichiers non suivis de l'auteur ; `git add` fichier par fichier.
- **Audits** : aucun fichier existant de `docs/audits/` n'est modifié hors chemins (P10), `editor-remote-control-2-baseline/README.md` compris. De nouveaux rapports peuvent y être ajoutés.
- **ADR** : aucune ADR existante n'est modifiée hors chemins (P10). Une ADR créée par ce chantier peut être corrigée tant qu'elle est `Proposed` et que la branche n'est pas fusionnée.
- **Sous-agents (D7).** Un seul agent écrit à la fois dans le dépôt. `scout` (haiku) pour les relevés ; `mech-executor` (sonnet) pour les éditions entièrement spécifiées ; `executor` ou l'agent de domaine (sonnet) pour la vérification contre le code et la réécriture ; `verifier` (opus) aux points de contrôle ci-dessous. La session principale garde le tri, les ADR, l'intégration et le jugement final.
- **Points de contrôle et arrêts.** Trois contrôles par `verifier` : après le premier lot de T3.1, après T4.1 (gabarit de la phase 4), et en clôture (T5.1). Un verdict REFUTED suspend la phase : le défaut est corrigé sur tout ce qui est déjà produit (un lot est refait depuis son `sha` de référence), puis **un seul** nouveau contrôle neuf. Un second REFUTED passe la tâche en ⚠️, arrête la phase, et les phases qui en dépendent ne démarrent pas. Un contrôle mécanique en échec (script, comptes) arrête le lot en cours de la même façon.
- **Budget.** T3.1 : 25 lots au plus, un passage de `scout` par lot pour les plans sans tableau `D`. Phase 4 : un passage d'agent par domaine, une passe de correction au plus par domaine. `verifier` : les trois contrôles prévus et un recontrôle chacun, soit six appels au plus. Budget épuisé : la tâche reste ⏳ ou 🧪 avec la raison, le chantier s'arrête proprement.
- **Langue** : ce plan et les `README.md` de `docs/tasks`, `docs/tasks/archive` et `docs/audits` en français ; documents de `docs/engine`, `docs/editor`, ADR et commits en anglais. Les documents existants ne sont pas traduits.
- **Mode `AUTO`** : travail réversible dans le périmètre approuvé seulement ; un point qui demande l'auteur n'arrête que la tâche concernée, les tâches indépendantes continuent.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked (définitions dans `docs/plan-template.md`).

## Validation globale

- `python -I Tools/check_docs.py --strict` rend 0 : aucun dossier sans `README.md`, aucun fichier absent de son index, aucun lien relatif cassé, et **chaque chemin `docs/(engine|editor)/….md` cité hors de `docs/` existe**.
- Hors de `docs/`, `ai-agent/`, `Tools/check-docs.sh`, `AGENTS.md`, `.claude/` et `.github/`, `git diff main` ne contient que des lignes où un chemin de document est remplacé (D12) ; `rg -c 'ai-agent/' -g '!docs/**' -g '!MGUI/**' -g '!NvgSharp/**'` ne rend rien et le dossier `ai-agent/` n'existe plus.
- Restes à faire : pour chaque ligne du tableau de `ai-agent/README.md` à `98ac0f57`, le texte de sa cellule « Reste à faire » se retrouve par `rg -F` (recherche littérale) dans le rapport de tri de T1.1.
- Essai de lecture par un `scout` neuf : cinq questions tirées de domaines différents, chacune résolue avec l'index du dossier et un seul fichier.

---

## Phase 0 — Déplacement, outil de contrôle et règles

### ✅ T0.0 — `ai-agent/` déplacé dans `docs/` (D10, D11, D12)

- Objectif : plus de dossier `ai-agent/` ; tous les chemins cités suivent.
- Étapes : `git mv` des quatre éléments ; remplacement mécanique de `ai-agent/tasks`, `ai-agent/audits`, `ai-agent/plan-template.md`, `ai-agent/README.md` dans tous les fichiers suivis du dépôt (sous-modules exclus) ; liens relatifs raccourcis (`../../docs/` → `../`) ; `AGENTS.md` §11, `docs/README.md` ; règles de niveau utilisateur (D11).
- Validation : `Tools/check-docs.sh` avant et après, aucun lien cassé nouveau ; build de `CasaEngine.MonoGame.sln`.
- Commit : `refactor(docs): move ai-agent into docs`

### ✅ T0.1 — Script de contrôle `Tools/check-docs.sh`

- Objectif : un contrôle déterministe, relancé après chaque tâche.
- Fichiers : `Tools/check-docs.sh`, `docs/audits/docs-restructure-baseline.md`.
- Étapes :
  1. Écrire le script (bash, `fd`, `rg`, `wc`), avec ces contrôles : `README.md` présent dans chaque dossier de `docs/` ; chaque `.md` indexé, c'est-à-dire cité par le `README.md` de son dossier ; liens relatifs résolus ; mesure des tailles (fichiers, lignes, octets par dossier, pour information, sans seuil) ; existence de chaque chemin `docs/(engine|editor)/….md` cité hors des documents ; bloc d'en-tête P3 (`Status` et `Verified against`) sur chaque `.md` de `docs/engine` et `docs/editor` hors `README.md`. Sortie triée ; `--strict` rend un code non nul à la moindre violation. Le contrôle d'en-tête P3 se désactive par `--no-header` : il ne peut passer qu'en fin de phase 4. `--only <fichiers>` borne les contrôles par fichier à la liste donnée.
  2. Écrire la mesure de départ dans le rapport de référence.
- Validation : le script, lancé sur un export propre de `98ac0f57` (`git archive 98ac0f57 docs ai-agent` déplié dans un dossier jetable hors du dépôt), rend les nombres de fichiers et de lignes du tableau « État vérifié » ; tout écart est un échec (les octets dépendent des fins de ligne de l'extraction et ne sont pas comparés). Essais sur un dossier jetable hors du dépôt, chacun devant donner le résultat dit : fichier cité par le `README.md` → indexé ; fichier cité nulle part → erreur ; chemin cité inexistant → erreur ; fichier sans en-tête P3 → erreur.
- Commit : `chore(docs): add the documentation layout check script`

### ✅ T0.2 — ADR et règles

- Objectif : la règle écrite avant d'être appliquée.
- Fichiers : nouvelle ADR `Proposed` dans `docs/decisions/` (numéro libre suivant, skill `adr`) ; `AGENTS.md` §3 (étape 2 : où inscrire un plan), §10 et §11 ; `docs/plan-template.md` (commentaire d'en-tête, et clôture par le résumé P5) ; `.claude/skills/plan/SKILL.md` (étapes d'inscription et de clôture) ; toute autre règle par chemin ou skill de `.claude/rules`, `.claude/skills`, `.github/instructions` qui décrit l'ancienne organisation, jumeaux compris. Les règles de niveau utilisateur (`~/.claude`) ne sont pas touchées.
- Règle écrite : un plan s'inscrit dans `docs/tasks/README.md`, un plan archivé dans `docs/tasks/archive/README.md`, un audit dans `docs/audits/README.md`.
- Validation : `rg -n "ai-agent" AGENTS.md CLAUDE.md docs/plan-template.md .claude .github` ne rend rien ; chaque fichier jumeau de `.claude/` et `.github/` touché est identique à l'autre sur les lignes modifiées ; script de T0.1 sans nouveau lien cassé.
- Commit : `docs(decisions): record the documentation layout rules`

## Phase 1 — Tri des plans, avant tout changement d'index

### ✅ T1.1 — Tri des plans et sauvegarde des restes à faire

- Objectif : classer les 87 plans de `docs/tasks/` en terminé, actif, à trancher (P6), et garder mot pour mot chaque cellule « Reste à faire » du tableau avant que T2.1 ne le raccourcisse.
- Fichiers : `docs/audits/docs-restructure-plan-triage.md` (rapport d'audit).
- Étapes : un script extrait chaque ligne du tableau et recopie sa cellule entière ; `scout` par lots relève pour chaque plan les statuts de ses tâches et les mentions de clôture ; la session principale classe. Les « à trancher » vont dans O1 et ne sont plus touchés.
- Validation : une ligne par plan de `tasks/` avec la preuve citée ; le nombre de cellules recopiées égale le nombre de lignes du tableau compté à part sur `git show 98ac0f57:docs/tasks/README.md` ; le contrôle « Restes à faire » de la validation globale passe ; aucun plan classé « terminé » n'a de reste nommé.
- Commit : `docs(tasks): triage the task plans and keep their remaining work`

## Phase 2 — Index par dossier

### ✅ T2.1 — Index de `docs/tasks`, `docs/tasks/archive`, `docs/audits`

- Objectif : `docs/tasks/README.md` court, et un `README.md` dans `tasks/`, `tasks/archive/`, `audits/`.
- Étapes : répartir le contenu actuel de `docs/tasks/README.md` ; une ligne courte par fichier (sujet, état en quelques mots, renvoi au rapport de tri pour le détail des restes).
- Validation : script, zéro manque d'index pour ces trois dossiers.
- Commit : `docs(tasks): split the index into one README per folder`

### ✅ T2.2 — Index de `docs/`

- Objectif : `docs/README.md` réduit à la table des dossiers ; `docs/engine/README.md` et `docs/editor/README.md` par thème, une ligne par fichier.
- Étapes : chaque section de thème de ces deux index porte la référence de sa tâche de phase 4 (T4.1 à T4.11) ; chaque fichier est rangé dans une seule section. Ces sections sont la répartition des fichiers entre les tâches de la phase 4. `docs/editor/ui-screen-editor/README.md` existe déjà : il est complété s'il ne cite pas ses quatre voisins.
- Validation : script (`--no-header`) ; le nombre de fichiers cités par les index égale `fd -e md . docs/engine docs/editor | wc -l` moins les `README.md` ; aucun fichier cité dans deux sections.
- Commit : `docs(index): add one README per documentation folder`

Les index sont tenus à jour par chaque tâche des phases 3 et 4 qui ajoute ou déplace un fichier.

## Phase 3 — Plans

### ✅ T3.1 — Couverture des décisions et résumés, par lots

- Objectif : pour chaque plan terminé (les 73 de `archive/` et les « terminé » de T1.1), les décisions et les restes relevés dans un rapport, puis le plan réduit (D1, P5). Portée de la preuve : pour un plan qui a un tableau de décisions `D<n>`, le compte est prouvé ligne à ligne ; pour un plan sans ce tableau (40 des 73 de `archive/` à `98ac0f57`), le relevé est fait par lecture, contrôlé par une seconde lecture indépendante, et reste « au mieux, récupérable par `git show` » : ces plans sont marqués `sans tableau D` dans le rapport et listés dans O7.
- Fichiers : `docs/audits/docs-restructure-decision-coverage-<nn>.md` (un par lot), les plans du lot, leur déplacement vers `archive/` s'ils sont dans `tasks/`, les liens Markdown qui les citent, les `README.md` concernés.
- Étapes, par lot de 300 000 octets au plus, un `executor` à la fois :
  1. Noter le commit courant (`sha` de référence du lot).
  2. Pour chaque plan, une section du rapport : une ligne par décision verrouillée et par décision prise en route, avec l'ADR qui la porte (`rg` du nom du plan et des termes dans `docs/decisions`) ou, sans ADR, son texte complet ; puis les restes à faire et points ouverts du plan.
  3. Remplacer le plan par son résumé P5 ; déplacer vers `archive/` si besoin et corriger les liens Markdown.
- Validation, par lot : chaque plan du lot a sa section ; pour chaque plan `sans tableau D`, un `scout` neuf, avant la réduction, lit l'original et la section du rapport et rend « rien d'omis » ou la liste des décisions et restes omis, que l'`executor` ajoute avant de réduire (résultat écrit dans la section) ; table de comptes où, pour chaque plan, le nombre de décisions verrouillées de l'original (`git show <sha>:<chemin> | rg -c '^\| D[0-9]+'`) égale le nombre de lignes « D » de sa section ; script sans lien cassé. Après le premier lot : contrôle `verifier` sur trois plans tirés au sort, originaux contre résumés et rapport (règle « Points de contrôle et arrêts »).
- Commit, par lot : `docs(tasks): reduce finished plans to summaries (batch <nn>)`
- Note de validation (2026-11-30) : 79 plans réduits en 10 lots (le plan du lot 11 a rejoint le lot 10), référence `8db18fc9`. `docs/tasks/archive` passe de 2 547 943 à environ 261 000 octets. Comptes de lignes `D` égaux pour chaque plan (deux écarts de script expliqués : une ligne `D3b`, deux décisions hors tableau relevées en plus). Lot 01 contrôlé par un `verifier` : CONFIRMED, quatre avis P3 et P4 non corrigés (résumé de `asset-handles-tasks.md` moins complet que son rapport sur trois éléments hors périmètre). Seconde lecture des 40 plans sans tableau `D` : compléments ajoutés en fin de chaque rapport de couverture.

### ✅ T3.2 — ADR des décisions sans ADR (P7)

- Objectif : chaque décision d'architecture, de format, d'API ou de backend relevée sans ADR en T3.1 a une ADR `Proposed`.
- Étapes : la session principale trie les rapports de couverture ; regroupement par thème admis ; `Source` = chemin du plan et `sha` de référence ; `docs/decisions/README.md` mis à jour.
- Validation : chaque ligne « sans ADR » des rapports porte soit un numéro d'ADR, soit le motif « conduite de chantier ».
- Note de validation (2026-11-30) : 74 ADR `Proposed`, ADR-0174 à ADR-0247 (`docs/decisions/NNNN-backfill-<plan>.md`), une par plan qui avait des lignes `SANS ADR (architecture/format/API/backend)`, soit 518 lignes reprises, une puce par ligne, en anglais. Les lignes `SANS ADR (conduite de chantier)` ne sont pas reprises ; cinq plans n'avaient aucune ligne à reprendre. Chaque rapport de couverture porte une section « ADR de rattrapage » qui relie plan et ADR. Contrôle par script sur les 74 fichiers (références égales et dans l'ordre), puis par un `verifier` : CONFIRMED (exhaustivité sur les 74, fidélité sur huit ADR comparées ligne à ligne aux rapports et aux plans d'origine), trois avis P4 de formulation non corrigés (ADR-0189, ADR-0203). Chaque ADR dit que la tenue de la décision dans le code n'a pas été vérifiée.
- Commit : `docs(decisions): backfill decisions taken in finished plans`
- Blocage (2026-11-30), levé par D13 : les dix rapports de couverture relèvent environ 520 lignes `SANS ADR (architecture/format/API/backend)`, dont beaucoup sont des noms exacts d'API ou des décisions de plans jamais exécutés. Les transformer toutes en ADR dépasse P7 tel qu'il était pensé ; le choix revient à l'auteur (O10). Rien n'est perdu : chaque décision est dans son rapport de couverture.

## Phase 4 — Documentation vérifiée contre le code (D3)

Une tâche par domaine, indépendante des autres. Procédure commune, par l'agent de domaine ou un `executor` :

1. Pour chaque fichier : relever les affirmations vérifiables (types, membres, clés de format, comportements, chemins) et chercher chacune dans le code (`codegraph_explore`, Serena, `rg`).
2. Corriger ce que le code contredit ; déplacer ce que le code ne contient pas vers `<nom>-design-notes.md` (P4) ; marquer `Unverified` ce que le code ne tranche pas et l'ajouter aux points ouverts.
3. Retirer l'historique (journaux datés, récits d'étapes, « avant / après ») ; une décision trouvée là sans ADR est relevée pour une ADR `Proposed`.
4. Poser le bloc d'en-tête P3 ; mettre à jour le `README.md` du dossier.
5. Rendre un relevé : par fichier, affirmations confirmées, corrigées, déplacées, non vérifiées.

Les fichiers d'une tâche sont ceux de sa section dans `docs/engine/README.md` ou `docs/editor/README.md` (T2.2) ; le tableau ci-dessous ne donne que le thème.

Validation de chaque tâche : `python -I Tools/check_docs.py --strict --only <fichiers de la section et leurs nouveaux voisins>` rend 0 (liens, index et en-tête P3 contrôlés sur ces seuls fichiers) ; le relevé de l'étape 5 couvre chaque fichier de la section. En fin de phase, `--strict` complet rend 0 : un fichier resté hors de toute tâche est signalé par l'absence d'en-tête. Contrôle `verifier` après T4.1, sur le gabarit (règle « Points de contrôle et arrêts ») : les domaines suivants ne démarrent qu'après son verdict.

| Tâche | Domaine | Agent |
|---|---|---|
| ✅ T4.1 | Animation (`animation-*`, `skinned-mesh-animation`, `animation2d-composed-format-v1`) | `executor` |
| ✅ T4.2 | Rendu, materials, shaders, lumière, ombres, PBR, couleur, environnement | `rendering-pipeline` |
| ✅ T4.3 | Rendu 2D, caméras, sprites, effets d'écran, couches | `rendering-pipeline` |
| ✅ T4.4 | Tilemaps, particules, vidéo | `executor` |
| ✅ T4.5 | Physique et collision | `physics-integration` |
| ✅ T4.6 | Gameplay et scripting (mode, règle d'exécution du monde, bus de messages, coroutines, cutscenes, dialogues, navigation, input, possession) | `executor` |
| ✅ T4.7 | Audio (moteur ; les panneaux audio de l'éditeur sont en T4.9) | `executor` |
| ✅ T4.8 | Ressources, sauvegardes, persistance des composants, démos, UI runtime et backend MGUI | `executor` |
| ✅ T4.9 | Éditeur : shell, historique, input, viewport, préférences, pilotage, panneaux, Play | `editor-mgui` |
| ✅ T4.10 | Éditeur : timeline, animation 2D, graphes | `editor-mgui` |
| ✅ T4.11 | UI Screen Editor | `editor-mgui` |

Commit de chaque tâche : `docs(<domaine>): verify against the code`

## Phase 5 — Clôture

### ✅ T5.1 — Contrôle global

- Étapes : « Validation globale » en entier ; `verifier` neuf sur l'ensemble ; listes O1, O3 et O5 écrites dans ce plan ou dans un rapport d'audit cité.
- Note de validation (2026-11-30) :
  - `bash Tools/check-docs.sh --strict` rend 0 violation. Limites du script, connues : il ne contrôle pas les liens des fichiers de `docs/audits/` (lecture seule, 8 liens cassés dans les cellules recopiées mot pour mot du rapport de tri) ni les ancres `#...` ; un lien qui sort du dépôt est signalé `INFO-OUTSIDE` sans être compté (un cas, `bound-screens-tasks.md`, déjà présent avant le chantier).
  - Hors de `docs/`, le diff contre `main` ne contient que des remplacements de chemins de documents (commentaires de code, un `.csproj`, un `.sh`) ; `CasaEngine.MonoGame.sln` builde à 0 erreur. Le dossier `ai-agent/` n'existe plus.
  - Les 120 cellules « Reste à faire » de l'ancien index sont mot pour mot dans [docs-restructure-plan-triage.md](../audits/docs-restructure-plan-triage.md).
  - Essai de lecture par un `scout` neuf : 5 questions sur 6 résolues avec l'index du dossier et un seul fichier. Échec partiel sur un plan archivé : l'agent a cherché `asset-handles-tasks` dans l'index des plans actifs et a pris le plan de suite au nom voisin, sans ouvrir `archive/README.md`.
  - Contrôle final par un `verifier` neuf : A (arborescence), B (code intact), C (script), D (plans réduits, les 79 contrôlés sur les lignes `D`), E (restes), F (index, les 104 documents) et H (statuts du plan) confirmés. G (documents contre code, environ 70 affirmations sur dix documents) réfuté pour une phrase fausse de `gameplay-mode.md` sur la priorité de deux clés JSON ; corrigée, recontrôle CONFIRMED.
  - Phase 4 : 82 documents d'origine vérifiés, 22 fichiers `-design-notes.md` créés ; statuts des 104 fichiers : 59 `Implemented`, 21 `Partial`, 24 `Design only`. Les agents ont vérifié par lecture du code, sans rien exécuter ; les parties non lues sont listées dans chaque rapport `docs/audits/docs-restructure-verification-t4-<n>.md`.
  - Listes des points ouverts : O1 dans le rapport de tri (32 plans « à trancher ») ; O3 dans [docs-restructure-unverified.md](../audits/docs-restructure-unverified.md) (62 passages) ; O5 traité : les citations de plans archivés sous leur ancien chemin sont corrigées partout, sauf dans le rapport de tri (figé) et dans `pbr-rendering-tasks.md` (deux lignes qui racontent le déplacement).
  - Ce plan n'est pas archivé : les points ouverts O1, O2, O3, O11 et O12 attendent l'auteur.
- Commit : `docs(plan): close the documentation restructure`

---

## Phase 6 — Intégration d'`origin/main` (D14)

### ✅ T6.1 — Fusion d'`origin/main`, renumérotation des ADR, plans et documents venus de la fusion
- Objectif : `main` local contient le chantier et les 47 commits d'`origin/main` (`160c8566`), sans numéro d'ADR en double ni fichier sous `ai-agent/`.
- Étapes : renuméroter les 75 ADR du chantier (+8 : ADR-0165 → ADR-0173, ADR-0166…0239 → ADR-0174…0247) avec toutes leurs citations ; fusionner `origin/main` ; ranger les six plans ajoutés à distance dans `docs/tasks/` et son index ; reporter les ajouts distants dans les trois documents en conflit ; vérifier contre le code les passages ajoutés à distance.
- Note de validation (2026-11-30) : renumérotation par script (172 fichiers, 75 renommages, index des ADR : 247 numéros, croissants, sans doublon) ; fusion `4b947e4c`, 12 conflits résolus à la main ; six plans rangés dans `docs/tasks/` (deux `actif`, quatre `à trancher`, non réduits en résumé) ; `dotnet build CasaEngine.MonoGame.sln` : 0 erreur ; neuf documents de `docs/engine/` vérifiés par lecture du code (un entier, `triangle-collision-field.md`, et les passages ajoutés à distance de huit autres), rapport [docs-restructure-verification-t4-12.md](../audits/docs-restructure-verification-t4-12.md) : deux corrections de fond, tournures d'historique retirées, aucun passage non vérifiable ; tests non lancés ; `bash Tools/check-docs.sh --strict` : 0 violation.
- Commits : `docs(decisions): renumber the restructure ADRs after origin/main took 0165 to 0172`, `merge: integrate origin/main into the documentation restructure`, `docs(engine): verify the documents changed by origin/main`

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Plans de `docs/tasks/` dont l'état ne se lit pas sans ambiguïté ou qui nomment un reste : liste dans le rapport de tri, à trancher par l'auteur. | T1.1 |
| O2 | ADR `Proposed` créées par ce chantier : à accepter ou refuser par l'auteur. | T0.2, T3.2, T4.x |
| O3 | Passages marqués `Unverified` : liste à produire. | T4.x |
| O4 | `AGENTS.md` §5 demande des documents de `docs/` en anglais ; `docs/README.md` et plusieurs documents sont en français. Traduction non faite ici. | — |
| O7 | Plans réduits sans tableau de décisions `D<n>` : relevé par lecture et seconde lecture, non prouvé par un compte ; liste dans les rapports de couverture. | T3.1 |
| O10 | Tranché par D13 le 2026-11-30. T3.2 : environ 520 décisions de plans terminés sont relevées sans ADR, nature architecture, format, API ou backend (`rg 'SANS ADR \(arch' docs/audits/docs-restructure-decision-coverage-*.md`). Lesquelles deviennent des ADR : toutes, regroupées par plan ; seulement celles que l'auteur désigne ; ou aucune, les rapports de couverture faisant foi ? | T3.2 |
| O11 | Défaut de code possible, trouvé par lecture pendant T4.10, non exécuté et non corrigé (hors périmètre) : l'instantané d'annulation de l'éditeur Animation2D (`SerializeAnimationData` dans `Animation2dAssetInspectorPanel.cs`) n'écrit pas `collision_keyframes` ; elles seraient perdues après la première modification annulable. Détail dans `docs/audits/docs-restructure-verification-t4-10.md`. | T4.10 |
| O12 | Décisions gardées dans les documents mais sans ADR, relevées en phase 4 (section « Decisions without ADR » de chaque rapport `docs-restructure-verification-t4-<n>.md`) : à transformer en ADR ou non, avec O10. | T4.x |
| O5 | Un plan déplacé vers `archive/` voit ses citations corrigées partout par remplacement mécanique (P10, D12). Les citations déjà périmées avant ce chantier sont listées, pas devinées. | T3.1 |
| O8 | Le sous-module `MGUI` (hors périmètre, D4) cite des chemins `ai-agent/...` de ce dépôt dans ses ADR et plans : périmés depuis T0.0, à corriger dans le dépôt MGUI. | T0.0 |
| O9 | Des plans gardent le mot `ai-agent` en prose (récit de chantier) : non réécrit. | T0.0 |

## Hors périmètre

- `MGUI/docs`, `NvgSharp`, les `README.md` de `Projects/` et des sous-projets.
- Toute modification de code ou de test autre que le remplacement d'un chemin de document cité (D12).
- La traduction des documents et le renommage des fichiers existants.
- La réécriture des audits et des ADR existantes.
- Le push et le merge dans `main`.
