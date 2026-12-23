# Proposal

## Why

La documentation de CasaEngine décrit le moteur et l'éditeur par morceaux, et rien ne dit quels systèmes sont couverts ni à quel niveau chaque document a été vérifié. L'audit du 2026-12-22 (`docs/audits/retrodoc-audit.md`) le mesure sur `a9ee85c17` :

- 114 documents existent (80 dans `docs/engine/`, 34 dans `docs/editor/`), pour 34 systèmes relevés dans le code. Cinq systèmes n'ont aucun document, et le tri de l'audit ne classe que 7 documents comme guide d'entrée de leur système, d'après leur nom et leurs titres.
- L'en-tête des documents donne un commit (`Verified against`), mais pas la façon dont le document a été vérifié : lecture du code, build, tests, démo lancée ou éditeur manipulé.
- 61 marqueurs « Unverified » restent dans 25 documents, et 50 documents contiennent encore du français alors que `docs/` est en anglais.
- `docs/` n'a ni dossier de tutoriels ni dossier d'architecture, et rien ne relie un changement de code au document qui le décrit, au-delà d'une règle générale d'`AGENTS.md` §10.

L'auteur veut aussi profiter de la lecture du code, système par système, pour obtenir trois constats qu'il n'a pas aujourd'hui : les défauts de code, les features qui imitent le matériel de la PlayStation parce qu'elles viennent de la décompilation de jeux PSX, et les doublons de features ou de code.

## What Changes

- **Quatre catégories de documents** : guides du moteur (`docs/engine/`), guides de l'éditeur (`docs/editor/`), documents d'architecture (`docs/architecture/`, nouveau) et tutoriels (`docs/tutorials/`, nouveau). Les captures d'écran vont dans `docs/images/` (nouveau).
- **Un suivi de couverture** (`docs/documentation-coverage.md`, nouveau) : une ligne par système, avec l'état de chaque catégorie, le niveau de vérification, la spec OpenSpec associée et le marquage PSX.
- **Un en-tête à cinq lignes** : la ligne `Verification` s'ajoute à `Status`, `Verified against`, `Summary` et `Code`. Un ADR amende ADR-0173 pour cette ligne, pour la règle de `Verified against` et pour les nouveaux dossiers.
- **Les documents existants restent à leur place** : aucun n'est déplacé, fusionné ni renommé. Chacun reçoit un rôle (guide, page liée, référence d'architecture, référence, notes de conception, journal ou note) et les nouveaux documents les lient. C'est la proposition de l'audit pour la décision D4, approuvée par l'auteur le 2026-12-22 (voir `design.md`, P2 et D24). Elle est une contrainte pour les 36 documents cités par du code et les 7 cités par une spec, et un choix pour les autres.
- **Un cycle de vie permanent** : trois skills (`documentation-write`, `documentation-review`, `documentation-lifecycle`) et deux agents (`doc-writer`, `doc-verifier`), plus une règle dans `openspec/config.yaml` et `AGENTS.md` : tout changement futur déclare son effet sur la documentation.
- **Un système pilote, les sprites**, documenté et revu de bout en bout. Une tâche d'arrêt suit : la production ne commence qu'après la revue du pilote par l'auteur.
- **La production** : 31 autres systèmes documentés, un par un, avec la même chaîne ; deux systèmes revus sans guide (utilitaires du socle, outillage du dépôt) ; trois documents transverses (vue d'ensemble de l'architecture, présentation générale du moteur, concepts fondamentaux).
- **Une revue de code par système** (modèle opus, lecture seule), que le coordinateur consigne dans un audit par système en trois parties : défauts, imitations PSX, doublons.
- **Deux rapports globaux distincts** dans `docs/audits/` : les imitations du matériel PSX, et les doublons de features et de code, après une passe transverse entre systèmes.
- **Une vérification finale** : build et tests relancés et comparés à la référence du 2026-12-22, contrôles `check-docs` et `openspec validate`.
- **Le nettoyage des mentions périmées de Pilotfish** dans `CLAUDE.md`, `AGENTS.md` §8 et `openspec/config.yaml`.

Rien de ce que les revues trouvent n'est corrigé par ce chantier : tout est consigné, et l'auteur décide.

## Capabilities

### New Capabilities

Aucune.

### Modified Capabilities

Aucune. Le changement ne modifie aucun comportement du moteur ni de l'éditeur : il déclare `skip_specs: true` dans `.openspec.yaml`. Les specs de `openspec/specs/` gardent les exigences ; un document explique l'usage et lie la spec sans la recopier (décision D5).

## Impact

**Dans le périmètre**

- `docs/` : nouveaux dossiers `architecture/`, `tutorials/`, `images/` ; nouveaux documents dans `engine/` et `editor/` ; en-tête et contenu des documents existants mis à niveau ; nouveaux audits dans `audits/` ; un ADR dans `decisions/` ; le suivi `documentation-coverage.md` ; index (`README.md`) de chaque dossier touché.
- Outillage de documentation : `Tools/check-docs.sh` (nouveaux dossiers, ligne `Verification`).
- Règles et outillage des agents : `.claude/skills/documentation-*`, `.claude/agents/doc-writer.md` et `doc-verifier.md` avec leurs jumeaux de `.github/agents/`, `AGENTS.md`, `CLAUDE.md`, `openspec/config.yaml` ; un paragraphe de renvoi dans trois règles par chemin et cinq agents de projet existants, avec leurs jumeaux (voir `design.md`, P20).

**Hors périmètre**

- Le code du moteur, de l'éditeur, des démos, des projets d'exemple et des tests : aucune ligne n'est modifiée. Un défaut, une imitation PSX ou un doublon est consigné, jamais corrigé.
- Les API publiques et les formats sérialisés.
- Les specs de `openspec/specs/` : ni créées ni modifiées.
- Les sous-modules `MGUI/` et `NvgSharp/` : lus comme preuve d'usage, ni documentés ni audités.
- La configuration utilisateur (`~/.claude/`, `~/.codex/`).
- Tout site ou générateur de documentation (Zensical, MkDocs, DocFX, Docusaurus, GitHub Pages, générateur d'API, service externe) et toute référence d'API exhaustive.
- Les projets de travail de l'auteur : l'éditeur n'ouvre que des copies temporaires des projets de `Projects/`, hors du dépôt.
- Le déplacement, la fusion ou le renommage d'un document existant.

**Dépendances**

- Aucune nouvelle dépendance de build ni d'exécution.
- Une seule référence externe est lue, après vérification de sa licence : le skill `doc-check` du dépôt Coder (décision D9).

**Origine du besoin**

Le besoin vient de l'auteur (demandes des 2026-12-22, décisions D1 à D21 de `design.md`). Il ne vient pas de `dbz-legends-decomp`.

**Faits et limites de l'audit**

Les chiffres ci-dessus viennent de l'audit, dont les annexes disent pour chaque inventaire ce qui a été lu et ce qui ne l'a pas été. Les documents de `docs/engine/` n'ont été lus que par leur en-tête et leurs titres : leur classement est une estimation, que la tâche de chaque système confirme à la lecture complète.
