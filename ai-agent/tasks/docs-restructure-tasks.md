# Plan agent IA — Restructuration des documents

Plan d'exécution du chantier demandé par l'auteur le 2026-11-29 : rendre `docs/` et `ai-agent/` lisibles par un agent IA sans lire les fichiers en entier.
Les décisions D1 → D8 ci-dessous ont été arbitrées avec l'auteur le 2026-11-29 : **ce plan les applique, il ne les rediscute pas**.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Un agent trouve une information en lisant le `README.md` du dossier, puis un seul fichier court.
Le chantier livre : un index par dossier, des fichiers bornés en taille, des plans terminés réduits à un résumé, les décisions gardées en ADR, et une documentation du moteur et de l'éditeur vérifiée contre le code.

## État vérifié du dépôt (2026-11-29, `main` à `98ac0f57`)

Mesures faites avec `fd -e md -d 1 . <dossier> -x wc -l` et `-x cat | wc -c`.

| Dossier | Fichiers `.md` | Lignes | Octets | Fichiers > 300 lignes |
|---|---|---|---|---|
| `docs/engine` | 59 | 18 004 | 885 753 | 14 |
| `docs/editor` | 18 | 6 202 | 256 006 | 6 |
| `docs/editor/ui-screen-editor` | 5 | 838 | non mesuré | 1 |
| `docs/decisions` | 164 | 6 839 | 843 282 | 0 |
| `ai-agent/audits` | 26 | 7 430 | 623 968 | 8 |
| `ai-agent/tasks` | 87 | 31 917 | 3 436 137 | 39 |
| `ai-agent/tasks/archive` | 73 | 28 549 | 2 547 943 | 46 |

- Index existants : `docs/README.md` (135 lignes, 20 017 octets), `docs/decisions/README.md` (182 lignes, 30 497 octets), `ai-agent/README.md` (200 lignes, **96 670 octets**). Le nombre de lignes ne borne donc pas le coût de lecture : ce plan borne aussi les octets (P1).
- La colonne « Reste à faire » du tableau de `ai-agent/README.md` porte des restes qui ne sont pas des statuts de tâche (« reste le push », « validation de l'ADR par l'auteur », « non fusionné ») et qui ne sont écrits nulle part ailleurs.
- Aucun `README.md` dans `docs/engine`, `docs/editor`, `ai-agent/tasks`, `ai-agent/tasks/archive`, `ai-agent/audits` (`fd -i README.md docs ai-agent`).
- Des chemins de `docs/engine` et `docs/editor` sont cités hors des documents : `AGENTS.md`, `README.md`, des `README.md` de `Projects/`, `Tools/automation-smokes.sh`, et des commentaires de plus de 25 fichiers `.cs` (`rg -c 'docs/(engine|editor)/' -g '!docs/**' -g '!ai-agent/**'`). Un chemin de document existant ne doit donc pas changer (P2).
- 144 fichiers de `docs/` citent `ai-agent/tasks` ; 122 fichiers de `ai-agent/` citent `docs/engine` ou `docs/editor`. Des fichiers de code, un `.csproj` et un `.sh` citent aussi des plans de `ai-agent/tasks/` (relevé du relecteur du plan).
- 8 fichiers de `ai-agent/tasks` (hors `archive/`) portent déjà `[ARCHIVE]`.
- `ai-agent/audits/editor-remote-control-2-baseline/` contient 24 fichiers `.txt` et un `README.md`.
- Modèles déclarés par les rôles (`~/.claude/agents`, `.claude/agents`) : `scout` et `Explore` haiku ; `executor`, `mech-executor`, `rendering-pipeline`, `editor-mgui`, `mgui-framework`, `physics-integration`, `gameplay-samples`, `build-ci` sonnet ; `verifier`, `plan-verifier` opus.
- Arbre de travail : `.vscode/settings.json` et `Projects/SampleProject/.casaeditor/viewport.editor.json` non suivis, à l'auteur, jamais indexés.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Un plan terminé est réduit à un résumé ; git garde la version complète. |
| D2 | Les audits de `ai-agent/audits/` restent en lecture seule et sont exemptés de la limite de taille. |
| D3 | La documentation de `docs/engine` et `docs/editor` est vérifiée contre le code, pas seulement réorganisée. |
| D4 | `MGUI/docs` et `NvgSharp` sont hors périmètre. |
| D5 | Les index s'appellent `README.md`. |
| D6 | Ni `revise.md` ni `trace.md`. |
| D7 | Le travail est délégué à des sous-agents, chacun sur le modèle de son rôle : haiku pour lire et chercher, sonnet pour éditer, opus pour vérifier. |
| D8 | Exécution autonome (mode `AUTO`) demandée par l'auteur le 2026-11-29, sans relecture préalable du plan. Ni push ni merge. |

## Points à valider par l'auteur

Arbitrages proposés par l'agent. En mode `AUTO` ils sont appliqués tels quels ; chacun est réversible par git.

| Réf | Proposition |
|---|---|
| P1 | Limite d'un fichier : **300 lignes et 20 000 octets**. S'applique à `docs/engine`, `docs/editor`, tous les `README.md` et `index-*.md`, les plans de `ai-agent/tasks` et de `archive/`. Un fichier que ce chantier n'a pas le droit de réduire est inscrit avec son motif dans la liste d'exemptions `Tools/check-docs.exemptions` : ADR existante au-dessus de la limite (immuable), plan de O1 (intact), plan actif encore au-dessus après P8. Chaque inscription est reportée dans O6. |
| P2 | Un document découpé garde son chemin : le fichier d'origine devient le résumé, et ses parties sont des fichiers voisins `<nom>-<partie>.md`, listés sous lui dans l'index. Aucun déplacement de dossier dans `docs/`. |
| P3 | Chaque document de `docs/engine` et `docs/editor` commence par un bloc fixe : `Status` (`Implemented`, `Partial`, `Design only`), `Verified against` (commit), `Summary` (3 lignes au plus), `Code` (types ou chemins d'entrée). |
| P4 | Ce qu'un document décrit et que le code ne contient pas n'est pas supprimé : il part dans un voisin `<nom>-design-notes.md`, marqué `Design only`. Le document principal ne décrit que ce qui existe. |
| P5 | Résumé d'un plan terminé, 40 lignes au plus : sujet, dates, branche, commits de fusion, ADR produites, résultat, **restes à faire et points ouverts recopiés** (ceux du plan et ceux de sa ligne du tableau), et la commande `git show <sha>:<chemin>` qui rend la version complète. |
| P6 | Un plan de `ai-agent/tasks/` n'est « terminé » que si une source le dit (toutes les tâches ✅, ou « terminé », « archivé », « plan à archiver ») **et** que ni le plan ni sa ligne du tableau ne nomme de travail restant (tâche 🧪 ou ⚠️, recette, fusion, push, ADR à valider). Tout désaccord entre les deux sources, et tout reste nommé, envoie le plan dans O1 : il reste intact. Les plans déjà dans `archive/` sont terminés par leur emplacement ; leurs restes sont recopiés dans le résumé. |
| P7 | Une décision d'un plan terminé qui n'a pas d'ADR et qui porte sur l'architecture, un format, une API publique ou un backend reçoit une ADR `Proposed`, avec le plan pour `Source`. Les décisions de pure conduite de chantier (branche, mode, ordre) ne deviennent pas des ADR. |
| P8 | Un plan actif qui dépasse la limite est borné sans rien perdre du travail restant : ses tâches ✅ passent en une ligne chacune, les tâches non terminées restent entières. |
| P9 | L'index des ADR est découpé par thème : `docs/decisions/README.md` garde les règles et une table des thèmes, chaque thème a son fichier `index-<thème>.md`. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/docs-restructure`**, créée depuis `main`. Ne jamais committer sur `main`. Ne jamais pousser.
- **Une seule tâche à la fois**, statut mis à jour dans ce fichier, **un commit par tâche** (un commit par lot pour les tâches à lots), message en anglais `type(area): summary`.
- **Ne rien inventer.** Une phrase de documentation n'est gardée que si le code lu la confirme. Un désaccord que le code ne tranche pas va dans « Points ouverts », le passage est marqué `Unverified`, il n'est ni corrigé ni supprimé.
- **Aucun fichier de code n'est modifié**, sauf `Tools/check-docs.sh` et sa liste `Tools/check-docs.exemptions` (créés en T0.1 ; la liste est complétée par les tâches qui inscrivent une exemption). Pas de build ni de tests à lancer : le chantier ne touche pas au code compilé.
- **Jamais indexer** les deux fichiers non suivis de l'auteur ; `git add` fichier par fichier.
- **Audits** : aucun fichier existant de `ai-agent/audits/` n'est modifié, `editor-remote-control-2-baseline/README.md` compris. De nouveaux rapports peuvent y être ajoutés.
- **ADR** : aucune ADR existante n'est modifiée. Une ADR créée par ce chantier peut être corrigée tant qu'elle est `Proposed` et que la branche n'est pas fusionnée.
- **Sous-agents (D7).** Un seul agent écrit à la fois dans le dépôt. `scout` (haiku) pour les relevés ; `mech-executor` (sonnet) pour les éditions entièrement spécifiées ; `executor` ou l'agent de domaine (sonnet) pour la vérification contre le code et la réécriture ; `verifier` (opus) aux points de contrôle ci-dessous. La session principale garde le tri, les ADR, l'intégration et le jugement final.
- **Points de contrôle et arrêts.** Trois contrôles par `verifier` : après le premier lot de T3.1, après T4.1 (gabarit de la phase 4), et en clôture (T5.1). Un verdict REFUTED suspend la phase : le défaut est corrigé sur tout ce qui est déjà produit (un lot est refait depuis son `sha` de référence), puis **un seul** nouveau contrôle neuf. Un second REFUTED passe la tâche en ⚠️, arrête la phase, et les phases qui en dépendent ne démarrent pas. Un contrôle mécanique en échec (script, comptes) arrête le lot en cours de la même façon.
- **Budget.** T3.1 : 25 lots au plus, un passage de `scout` par lot pour les plans sans tableau `D`. Phase 4 : un passage d'agent par domaine, une passe de correction au plus par domaine. `verifier` : les trois contrôles prévus et un recontrôle chacun, soit six appels au plus. Budget épuisé : la tâche reste ⏳ ou 🧪 avec la raison, le chantier s'arrête proprement.
- **Langue** : ce plan et les `README.md` de `ai-agent/` en français ; documents de `docs/`, ADR et commits en anglais. Les documents existants ne sont pas traduits.
- **Mode `AUTO`** : travail réversible dans le périmètre approuvé seulement ; un point qui demande l'auteur n'arrête que la tâche concernée, les tâches indépendantes continuent.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked (définitions dans `ai-agent/plan-template.md`).

## Validation globale

- `bash Tools/check-docs.sh --strict` rend 0 : aucun dossier sans `README.md`, aucun fichier absent de son index, aucun lien relatif cassé, aucun fichier du périmètre au-dessus de la limite hors exemptions écrites, et **chaque chemin `docs/(engine|editor)/….md` cité hors de `docs/` et `ai-agent/` existe**.
- `git diff --stat main -- . ':!docs' ':!ai-agent' ':!Tools/check-docs.sh' ':!Tools/check-docs.exemptions' ':!AGENTS.md' ':!.claude/rules' ':!.claude/skills' ':!.github/instructions'` : vide.
- Restes à faire : pour chaque ligne du tableau de `ai-agent/README.md` à `98ac0f57`, le texte de sa cellule « Reste à faire » se retrouve par `rg -F` (recherche littérale) dans le rapport de tri de T1.1.
- Essai de lecture par un `scout` neuf : cinq questions tirées de domaines différents, chacune résolue avec l'index du dossier et un seul fichier.

---

## Phase 0 — Outil de contrôle et règles

### ⏳ T0.1 — Script de contrôle `Tools/check-docs.sh`

- Objectif : un contrôle déterministe, relancé après chaque tâche.
- Fichiers : `Tools/check-docs.sh`, `Tools/check-docs.exemptions`, `ai-agent/audits/docs-restructure-baseline.md`.
- Étapes :
  1. Écrire le script (bash, `fd`, `rg`, `wc`), avec ces contrôles : `README.md` présent dans chaque dossier de `docs/` et `ai-agent/` ; chaque `.md` indexé, c'est-à-dire cité par le `README.md` de son dossier ou par un `index-*.md` que ce `README.md` cite ; liens relatifs résolus ; limite P1, hors audits (D2) et hors fichiers de `Tools/check-docs.exemptions` (une ligne `chemin<TAB>motif`, motif obligatoire) ; existence de chaque chemin `docs/(engine|editor)/….md` cité hors des documents ; bloc d'en-tête P3 (`Status` et `Verified against`) sur chaque `.md` de `docs/engine` et `docs/editor` hors `README.md`. Sortie triée ; `--strict` rend un code non nul à la moindre violation. Le contrôle d'en-tête P3 se désactive par `--no-header` : il ne peut passer qu'en fin de phase 4. `--only <fichiers>` borne les contrôles par fichier à la liste donnée.
  2. Créer `Tools/check-docs.exemptions` avec une seule ligne : ce plan (au-dessus de 20 000 octets, plan actif, retiré de la liste quand il est réduit à son résumé).
  3. Écrire la mesure de départ dans le rapport de référence.
- Validation : le script, lancé sur un export propre de `98ac0f57` (`git archive 98ac0f57 docs ai-agent` déplié dans un dossier jetable hors du dépôt), rend exactement les nombres de fichiers, de lignes et d'octets du tableau « État vérifié » ; tout écart est un échec. Essais sur un dossier jetable hors du dépôt, chacun devant donner le résultat dit : fichier cité seulement par un `index-*.md` lié au `README.md` → indexé ; fichier cité nulle part → erreur ; fichier trop gros inscrit avec motif → accepté ; trop gros non inscrit → erreur ; chemin cité inexistant → erreur ; fichier sans en-tête P3 → erreur.
- Commit : `chore(docs): add the documentation layout check script`

### ⏳ T0.2 — ADR et règles

- Objectif : la règle écrite avant d'être appliquée.
- Fichiers : nouvelle ADR `Proposed` dans `docs/decisions/` (numéro libre suivant, skill `adr`) ; `AGENTS.md` §3 (étape 2 : où inscrire un plan), §10 et §11 ; `ai-agent/plan-template.md` (commentaire d'en-tête, et clôture par le résumé P5) ; `.claude/skills/plan/SKILL.md` (étapes d'inscription et de clôture) ; toute autre règle par chemin ou skill de `.claude/rules`, `.claude/skills`, `.github/instructions` qui décrit l'ancienne organisation, jumeaux compris. Les règles de niveau utilisateur (`~/.claude`) ne sont pas touchées.
- Règle écrite : un plan s'inscrit dans `ai-agent/tasks/README.md`, un plan archivé dans `ai-agent/tasks/archive/README.md` ; `ai-agent/README.md` ne porte plus de tableau de plans.
- Validation : `rg -n "ai-agent/README|docs/README|tableau" AGENTS.md ai-agent/plan-template.md .claude .github` ne rend plus aucune ligne qui demande d'ajouter ou de mettre à jour un plan dans le tableau de `ai-agent/README.md` ; chaque fichier jumeau de `.claude/` et `.github/` touché est identique à l'autre sur les lignes modifiées ; script de T0.1 sans nouveau lien cassé.
- Commit : `docs(decisions): record the documentation layout and size rules`

## Phase 1 — Tri des plans, avant tout changement d'index

### ⏳ T1.1 — Tri des plans et sauvegarde des restes à faire

- Objectif : classer les 87 plans de `ai-agent/tasks/` en terminé, actif, à trancher (P6), et garder mot pour mot chaque cellule « Reste à faire » du tableau avant que T2.1 ne le raccourcisse.
- Fichiers : `ai-agent/audits/docs-restructure-plan-triage.md` (rapport d'audit, exempté de la limite), `Tools/check-docs.exemptions` (plans de O1 au-dessus de la limite, motif « O1, intact »).
- Étapes : un script extrait chaque ligne du tableau et recopie sa cellule entière ; `scout` par lots relève pour chaque plan les statuts de ses tâches et les mentions de clôture ; la session principale classe. Les « à trancher » vont dans O1 et ne sont plus touchés.
- Validation : une ligne par plan de `tasks/` avec la preuve citée ; le nombre de cellules recopiées égale le nombre de lignes du tableau compté à part sur `git show 98ac0f57:ai-agent/README.md` ; le contrôle « Restes à faire » de la validation globale passe ; aucun plan classé « terminé » n'a de reste nommé.
- Commit : `docs(ai-agent): triage the task plans and keep their remaining work`

## Phase 2 — Index par dossier

### ⏳ T2.1 — Index de `ai-agent/`

- Objectif : `ai-agent/README.md` court, et un `README.md` dans `tasks/`, `tasks/archive/`, `audits/`.
- Étapes : répartir le contenu actuel de `ai-agent/README.md` ; une ligne par fichier, 200 caractères au plus (sujet, état en quelques mots, renvoi au rapport de tri pour le détail des restes).
- Validation : script, zéro manque d'index pour `ai-agent/` ; chaque `README.md` sous la limite P1.
- Commit : `docs(ai-agent): split the index into one README per folder`

### ⏳ T2.2 — Index de `docs/`

- Objectif : `docs/README.md` réduit à la table des dossiers ; `docs/engine/README.md` et `docs/editor/README.md` par thème, une ligne par fichier.
- Étapes : chaque section de thème de ces deux index porte la référence de sa tâche de phase 4 (T4.1 à T4.11) ; chaque fichier est rangé dans une seule section. Ces sections sont la répartition des fichiers entre les tâches de la phase 4. `docs/editor/ui-screen-editor/README.md` existe déjà : il est complété s'il ne cite pas ses quatre voisins.
- Validation : script (`--no-header`) ; le nombre de fichiers cités par les index égale `fd -e md . docs/engine docs/editor | wc -l` moins les `README.md` ; aucun fichier cité dans deux sections.
- Commit : `docs(index): add one README per documentation folder`

### ⏳ T2.3 — Index des ADR par thème (P9)

- Objectif : `docs/decisions/README.md` sous la limite ; un `index-<thème>.md` par thème, chaque ADR dans un seul thème.
- Validation : `fd -e md -d 1 '^[0-9]{4}-' docs/decisions | wc -l` égal au nombre de lignes d'ADR dans les index de thème ; script (`--no-header`) sans manque d'index pour `docs/decisions`.
- Commit : `docs(decisions): split the index by topic`

Les index sont tenus à jour par chaque tâche des phases 3 et 4 qui ajoute, déplace ou découpe un fichier.

## Phase 3 — Plans

### ⏳ T3.1 — Couverture des décisions et résumés, par lots

- Objectif : pour chaque plan terminé (les 73 de `archive/` et les « terminé » de T1.1), les décisions et les restes relevés dans un rapport, puis le plan réduit (D1, P5). Portée de la preuve : pour un plan qui a un tableau de décisions `D<n>`, le compte est prouvé ligne à ligne ; pour un plan sans ce tableau (40 des 73 de `archive/` à `98ac0f57`), le relevé est fait par lecture, contrôlé par une seconde lecture indépendante, et reste « au mieux, récupérable par `git show` » : ces plans sont marqués `sans tableau D` dans le rapport et listés dans O7.
- Fichiers : `ai-agent/audits/docs-restructure-decision-coverage-<nn>.md` (un par lot), les plans du lot, leur déplacement vers `archive/` s'ils sont dans `tasks/`, les liens Markdown qui les citent, les `README.md` concernés.
- Étapes, par lot de 300 000 octets au plus, un `executor` à la fois :
  1. Noter le commit courant (`sha` de référence du lot).
  2. Pour chaque plan, une section du rapport : une ligne par décision verrouillée et par décision prise en route, avec l'ADR qui la porte (`rg` du nom du plan et des termes dans `docs/decisions`) ou, sans ADR, son texte complet ; puis les restes à faire et points ouverts du plan.
  3. Remplacer le plan par son résumé P5 ; déplacer vers `archive/` si besoin et corriger les liens Markdown.
- Validation, par lot : chaque plan du lot a sa section ; pour chaque plan `sans tableau D`, un `scout` neuf, avant la réduction, lit l'original et la section du rapport et rend « rien d'omis » ou la liste des décisions et restes omis, que l'`executor` ajoute avant de réduire (résultat écrit dans la section) ; table de comptes où, pour chaque plan, le nombre de décisions verrouillées de l'original (`git show <sha>:<chemin> | rg -c '^\| D[0-9]+'`) égale le nombre de lignes « D » de sa section ; script sans lien cassé ; chaque plan du lot sous la limite. Après le premier lot : contrôle `verifier` sur trois plans tirés au sort, originaux contre résumés et rapport (règle « Points de contrôle et arrêts »).
- Commit, par lot : `docs(ai-agent): reduce finished plans to summaries (batch <nn>)`

### ⏳ T3.2 — ADR des décisions sans ADR (P7)

- Objectif : chaque décision d'architecture, de format, d'API ou de backend relevée sans ADR en T3.1 a une ADR `Proposed`.
- Étapes : la session principale trie les rapports de couverture ; regroupement par thème admis ; `Source` = chemin du plan et `sha` de référence ; index de thème mis à jour.
- Validation : chaque ligne « sans ADR » des rapports porte soit un numéro d'ADR, soit le motif « conduite de chantier ».
- Commit : `docs(decisions): backfill decisions taken in finished plans`

### ⏳ T3.3 — Plans actifs sous la limite (P8)

- Objectif : les plans « actif » de T1.1 passent sous la limite sans perdre de travail restant. Les plans de O1 ne sont pas touchés.
- Validation : script ; pour chaque plan, les titres de tâches non ✅ avant et après sont identiques (`rg '^### (⏳|🚧|🧪|⚠️)'` sur les deux versions) et la section « Points ouverts » est inchangée.
- Commit : `docs(ai-agent): compact the finished tasks of active plans`

## Phase 4 — Documentation vérifiée contre le code (D3)

Une tâche par domaine, indépendante des autres. Procédure commune, par l'agent de domaine ou un `executor` :

1. Pour chaque fichier : relever les affirmations vérifiables (types, membres, clés de format, comportements, chemins) et chercher chacune dans le code (`codegraph_explore`, Serena, `rg`).
2. Corriger ce que le code contredit ; déplacer ce que le code ne contient pas vers `<nom>-design-notes.md` (P4) ; marquer `Unverified` ce que le code ne tranche pas et l'ajouter aux points ouverts.
3. Retirer l'historique (journaux datés, récits d'étapes, « avant / après ») ; une décision trouvée là sans ADR est relevée pour une ADR `Proposed`.
4. Poser le bloc d'en-tête P3 ; découper selon P2 tout fichier au-dessus de la limite ; mettre à jour le `README.md` du dossier.
5. Rendre un relevé : par fichier, affirmations confirmées, corrigées, déplacées, non vérifiées.

Les fichiers d'une tâche sont ceux de sa section dans `docs/engine/README.md` ou `docs/editor/README.md` (T2.2) ; le tableau ci-dessous ne donne que le thème.

Validation de chaque tâche : `bash Tools/check-docs.sh --strict --only <fichiers de la section et leurs nouveaux voisins>` rend 0 (limite, liens, index et en-tête P3 contrôlés sur ces seuls fichiers ; les fichiers trop gros des domaines suivants ne font pas échouer la tâche) ; le relevé de l'étape 5 couvre chaque fichier de la section. En fin de phase, `--strict` complet rend 0 : un fichier resté hors de toute tâche est signalé par l'absence d'en-tête. Contrôle `verifier` après T4.1, sur le gabarit (règle « Points de contrôle et arrêts ») : les domaines suivants ne démarrent qu'après son verdict.

| Tâche | Domaine | Agent |
|---|---|---|
| ⏳ T4.1 | Animation (`animation-*`, `skinned-mesh-animation`, `animation2d-composed-format-v1`) | `executor` |
| ⏳ T4.2 | Rendu, materials, shaders, lumière, ombres, PBR, couleur, environnement | `rendering-pipeline` |
| ⏳ T4.3 | Rendu 2D, caméras, sprites, effets d'écran, couches | `rendering-pipeline` |
| ⏳ T4.4 | Tilemaps, particules, vidéo | `executor` |
| ⏳ T4.5 | Physique et collision | `physics-integration` |
| ⏳ T4.6 | Gameplay et scripting (mode, règle d'exécution du monde, bus de messages, coroutines, cutscenes, dialogues, navigation, input, possession) | `executor` |
| ⏳ T4.7 | Audio (moteur ; les panneaux audio de l'éditeur sont en T4.9) | `executor` |
| ⏳ T4.8 | Ressources, sauvegardes, persistance des composants, démos, UI runtime et backend MGUI | `executor` |
| ⏳ T4.9 | Éditeur : shell, historique, input, viewport, préférences, pilotage, panneaux, Play | `editor-mgui` |
| ⏳ T4.10 | Éditeur : timeline, animation 2D, graphes | `editor-mgui` |
| ⏳ T4.11 | UI Screen Editor | `editor-mgui` |

Commit de chaque tâche : `docs(<domaine>): verify against the code and bound file sizes`

## Phase 5 — Clôture

### ⏳ T5.1 — Contrôle global

- Étapes : « Validation globale » en entier ; `verifier` neuf sur l'ensemble ; listes O1, O3 et O5 écrites dans ce plan ou dans un rapport d'audit cité.
- Commit : `docs(plan): close the documentation restructure`

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Plans de `ai-agent/tasks/` dont l'état ne se lit pas sans ambiguïté ou qui nomment un reste : liste dans le rapport de tri, à trancher par l'auteur. | T1.1 |
| O2 | ADR `Proposed` créées par ce chantier : à accepter ou refuser par l'auteur. | T0.2, T3.2, T4.x |
| O3 | Passages marqués `Unverified` : liste à produire. | T4.x |
| O4 | `AGENTS.md` §5 demande des documents de `docs/` en anglais ; `docs/README.md` et plusieurs documents sont en français. Traduction non faite ici. | — |
| O6 | Fichiers inscrits dans `Tools/check-docs.exemptions`, avec leur motif : à réduire ou à accepter par l'auteur. | T0.1, T1.1, T3.3 |
| O7 | Plans réduits sans tableau de décisions `D<n>` : relevé par lecture et seconde lecture, non prouvé par un compte ; liste dans les rapports de couverture. | T3.1 |
| O5 | Un plan déplacé vers `archive/` laisse des citations périmées de son ancien chemin dans des ADR (immuables) et dans du code, un `.csproj` et un `.sh` (hors périmètre). Liste à produire ; défaut déjà présent pour les plans archivés avant ce chantier. | T3.1 |

## Hors périmètre

- `MGUI/docs`, `NvgSharp`, les `README.md` de `Projects/` et des sous-projets.
- Toute modification de code, de commentaire de code ou de test, y compris pour corriger un chemin de plan cité (O5).
- La traduction des documents et le renommage des fichiers existants.
- La réécriture des audits et des ADR existantes.
- Le push et le merge dans `main`.
