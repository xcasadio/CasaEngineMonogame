# Plan agent IA — Fichiers de guidage des agents IA (AGENTS.md, CLAUDE.md, .github, .claude, ADR) — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/ai-guidelines-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-01.md).

- **Sujet** : faire d'`AGENTS.md` la source unique des règles des agents IA, créer les mécanismes Claude Code (règles, agents, skills, hooks) et introduire les ADR avec rétro-remplissage.
- **Période** : 2026-09-06
- **Branche** : `ai-guidelines`
- **Fusion** : fusionnée dans `main` à la demande de l'auteur (le plan ne cite pas de commit de fusion)
- **ADR produites** : [ADR-0030](../../decisions/0030-agents-md-single-source-and-tooling-layout.md), [ADR-0031](../../decisions/0031-ai-agent-working-rules.md), [ADR-0032](../../decisions/0032-language-policy-and-adr-practice.md), plus 29 ADR de rétro-remplissage ADR-0001 à ADR-0029 (index : [docs/decisions/README.md](../../decisions/README.md))
- **Documents** : [plan-template.md](../../plan-template.md), [analysis-ai-agent-files.md](../../audits/analysis-ai-agent-files.md), [analysis-decisions-inventory.md](../../audits/analysis-decisions-inventory.md), [docs/decisions/README.md](../../decisions/README.md)

## Résultat

27 tâches ✅. `AGENTS.md` réécrit (143 lignes) avec table de correspondance, `CLAUDE.md` et `.github/copilot-instructions.md` réduits à des pointeurs, 6 règles par chemin jumelles (`.github/instructions/` et `.claude/rules/`), 6 agents jumeaux, 8 skills dans `.claude/skills/` dont `plan` et `adr`, `.claude/settings.json` (deny du push, `CLAUDE_CODE_SUBAGENT_MODEL = sonnet`), hook `.claude/hooks/block-commit-on-main.ps1`, `docs/decisions/` avec 32 ADR, index et docs périmées corrigés, `docs/engine/animation2d-composed-format-v1.md` écrit. Chargement vérifié par l'auteur dans Claude Code et Copilot.

## Décisions

- D1 à D13 : outils cibles, source unique, commit par tâche, questions groupées, plan dès plus d'un commit, ADR, `.github`, Claude Code, langue, index, branche, sous-modules hors périmètre, ne rien inventer ; ADR-0030, 0031 ou 0032 pour D1 à D9 et D13, sans ADR pour D10, D11, D12.
- P1 à P12 : P4 (sous-agents), P5 (ADR), P9 à P11 couverts par ADR-0030 à 0032 ; P1, P2, P3, P6, P7, P8, P12 sans ADR.
- E1 à E4 : champ `tools` omis, regroupement en 32 ADR (ADR-0032), plans réconciliés non archivés, audit en lecture seule non corrigé ; E2 couvert par ADR-0032, les autres sans ADR.

## Restes à faire et points ouverts

- O1 et O3 : règles du `CLAUDE.md` global de l'auteur (skill `baton-dispatch` introuvable, bornage des questions), hors dépôt.
- O2 : traduction des 49 docs françaises de `docs/`, plan séparé non démarré.
- O5 : commentaire périmé `CasaEngine.Editor/GameEditor.cs:264` (`CasaGameRenderHost<Game1>`), tâche C# séparée.
- Risques : règles et agents en double exemplaire, hook limité à l'outil Bash de Claude Code, `Core.Parsing` et `Core.Threading` « not found » (ADR-0029).
