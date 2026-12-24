# Plan agent IA — Adoption d'OpenSpec 2 dans CasaEngineMonogame

Plan d'amorçage d'OpenSpec dans ce dépôt, issu de l'analyse des écrans de menu d'un projet consommateur (session du 2026-12-22 : inventaire des animations des écrans de titre et de sélection, et liste des manques de l'éditeur).
Les décisions D1 → D7 ci-dessous ont été arbitrées avec l'auteur le 2026-12-22 : **ce plan les applique, il ne les rediscute pas**.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Rendre ce dépôt prêt à planifier ses évolutions du moteur et de l'éditeur avec OpenSpec 2 :

- CLI installé ;
- `openspec/` initialisé, avec les skills liés pour Claude Code, Codex et Copilot ;
- `openspec/config.yaml` qui reprend les règles d'`AGENTS.md` (statuts, un commit par tâche, build et tests, ADR) ;
- règles des agents mises à jour ;
- specs de base qui décrivent l'existant touché par les menus d'un projet consommateur ;
- un premier changement proposé, pour valider le circuit complet.

Ce plan ne livre aucune évolution du moteur : le premier changement s'arrête à sa proposition.

## État vérifié du dépôt (2026-12-22)

- **OpenSpec.** La dernière version publiée est la 2.4.2 du 2026-12-21 (`npm view @fission-ai/openspec version`). Il n'existe pas de version 3. Le paquet demande Node ≥ 22.20.0 (`npm view … engines`) ; la machine a Node v26.8.2 et npm 11.19.1.
- **Ce que fait la V2.** OpenSpec 2.0 installe uniquement des skills, une seule fois dans `.agents/skills/`, avec un lien vers le dossier `skills/` de chaque outil. Sous Windows, il faut `git config --global core.symlinks true` et le mode développeur pour créer ces liens ; sinon chaque lien devient une copie ([CHANGELOG 2.0.0](https://github.com/Fission-AI/OpenSpec/blob/main/CHANGELOG.md)).
- **Options de `openspec init` en 2.4.2** (lues avec `npx @fission-ai/openspec@2.4.2 init --help`) : `--tools`, `--language`, `--force`, `--profile`, `--no-animation`, `--copilot-cloud` et `--no-copilot-cloud`, `--scope global|project`. Les identifiants d'outils `claude`, `codex` et `github-copilot` existent.
- **Machine.**
  - `git config --get core.symlinks` renvoie `false`.
  - La valeur `AllowDevelopmentWithoutDevLicense` de `HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock` est vide, donc le mode développeur n'est pas activé.
- **Dépôt.**
  - Il est public : `https://api.github.com/repos/xcasadio/CasaEngineMonogame` répond 200 sans authentification.
  - Il n'a pas encore de `openspec/` ni de `.agents/` (`fd -d 2 -i openspec`, `ls .agents`).
  - `.claude/skills/` est suivi par git et contient `adr`, `feature-workflow`, `mgui-control-scaffold`, `new-sample-template`, `physics-backend-adapter`, `plan`, `render-pass-scaffold` et `shader-variant-workflow`.
  - `AGENTS.md` §3 rend le plan `docs/tasks/<sujet>-tasks.md` obligatoire, et `AGENTS.md` §5 met les documents de `docs/` en anglais. `.claude/skills/plan/SKILL.md` renvoie à `docs/tasks/` et `plan-template`.
- **Arbre de travail.** Ce plan s'exécute dans le worktree `.claude/worktrees/openspec-adoption`, sur la branche `openspec-adoption` créée depuis `main` (99903019a). Le checkout principal a des modifications de l'auteur qui ne sont pas concernées : `Projects/SampleProject/AssetInfos.json`, `.vscode/settings.json`, plusieurs `.casaeditor/` et les fichiers `PC7000_00.*`. Ne jamais les indexer.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | OpenSpec version 2 (2.4.2), puisqu'aucune version 3 n'existe. |
| D2 | Deux `openspec/` indépendants, sans store. Celui de ce dépôt couvre les évolutions du moteur et de l'éditeur. Les menus et le convertisseur du projet consommateur vivent dans son dépôt, qui a son propre `openspec/` (plan `docs/tasks/openspec-adoption-tasks.md` de ce dépôt-là). |
| D3 | Coordination entre les deux dépôts. Un changement du projet consommateur cite dans son `proposal.md` l'identifiant du changement CasaEngine dont il dépend, et la tâche concernée de ce projet reste ⚠️ tant que ce changement n'est pas archivé. Le besoin est formulé de façon générique ici, sans rien de propre à ce projet dans le moteur. |
| D4 | Pour les nouveaux chantiers, un changement OpenSpec remplace le plan `docs/tasks/` et le skill `plan`. Les plans existants de `docs/tasks/` restent où ils sont. |
| D5 | Les artefacts OpenSpec sont écrits en français. |
| D6 | Skills liés, pas copiés : le mode développeur Windows et `core.symlinks` sont des prérequis. |
| D7 | Outils : Claude Code, Codex et GitHub Copilot. |
| D8 | Tous les artefacts OpenSpec sont en français, `specs/` compris (P1 tranché par l'auteur le 2026-12-22). |
| D9 | `--no-copilot-cloud` : seuls les skills locaux de Copilot sont installés, pas les fichiers de l'agent Copilot cloud (P2, 2026-12-22). |
| D10 | Seules les règles du dépôt sont mises à jour (`AGENTS.md`, `docs/tasks/README.md`, skill `plan` du dépôt). Les règles globales de l'auteur restent inchangées (P3, 2026-12-22). |
| D11 | Pour commencer, les specs de base se limitent aux cinq capacités de T2.1 à T2.5 (P4, 2026-12-22). |
| D12 | D6 est amendé : OpenSpec 2.4.2 écrit toujours des copies pour `.claude/skills/` sous Windows, et ces copies sont acceptées (O4, 2026-12-22). Elles sont régénérées par `openspec update` et ne se modifient pas à la main. |
| D13 | Télémétrie d'OpenSpec coupée sur la machine (2026-12-22). |

## Règles d'exécution pour l'agent

- **Branche dédiée `openspec-adoption`**, créée depuis `main`, dans le worktree `.claude/worktrees/openspec-adoption`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute option du CLI, toute clé de `config.yaml`, tout comportement décrit dans une spec existe dans la doc officielle d'OpenSpec (URL citée) ou dans le code du dépôt (fichier:ligne). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build** : aucune tâche de ce plan ne touche de code C#. Si l'une en touche quand même, `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` sont obligatoires, avec les tests `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- **Validation OpenSpec** : `openspec validate` après toute modification de `openspec/`.
- Si une vérification manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan et les artefacts OpenSpec en français (D5) ; code, messages de commit et ADR en anglais.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `openspec --version` affiche `2.4.2`.
- `openspec validate` passe sans erreur sur les specs et les changements.
- `git ls-files -s .claude/skills` montre les skills OpenSpec en mode `120000` (lien symbolique), et non en fichiers ordinaires.
- Dans une nouvelle session Claude Code, `/openspec-explore` est proposé. Les skills apparaissent aussi dans Codex et dans Copilot.
- `openspec instructions apply` restitue les règles de `config.yaml` (statuts, commit par tâche, build et tests).

---

## Phase 0 — Prérequis machine (communs aux deux dépôts)

### ✅ T0.1 — Activer les liens symboliques (action de l'auteur)

- Objectif : permettre à git et à OpenSpec de créer des liens symboliques sans droits administrateur (D6).
- Fichiers : aucun dans le dépôt. Ce sont des réglages de la machine.
- Étapes :
  1. **L'auteur** active le mode développeur (Paramètres Windows → Système → Pour les développeurs → Mode développeur). Cette opération demande des droits administrateur.
  2. **L'auteur** lance `git config --global core.symlinks true`. C'est une modification de sa configuration git globale ; l'agent ne la fait pas à sa place.
- Validation :
  - `git config --get core.symlinks` renvoie `true`.
  - `New-Item -ItemType SymbolicLink -Path $env:TEMP\oslink -Target $env:TEMP` réussit sans élévation (supprimer le lien ensuite).
- Commit : `docs(openspec): record the symlink prerequisites as done`
- Note (2026-12-22) : mode développeur activé par l'auteur (`AllowDevelopmentWithoutDevLicense` = 1) ; `core.symlinks=true` global posé par l'auteur. Les deux dépôts avaient `core.symlinks=false` dans leur `.git/config`, qui l'emportait : passé à `true` par l'agent (`git config core.symlinks true`) dans CasaEngineMonogame et le dépôt du projet consommateur. `New-Item -ItemType SymbolicLink` réussit sans élévation.

### ✅ T0.2 — Installer le CLI OpenSpec 2.4.2

- Objectif : avoir la commande `openspec` sur la machine.
- Fichiers : aucun dans le dépôt.
- Étapes :
  1. `npm install -g @fission-ai/openspec@2.4.2` (version figée, et non `@latest`, pour que les deux dépôts aient la même).
- Validation : `openspec --version` affiche `2.4.2`.
- Commit : `docs(openspec): record the OpenSpec CLI install`
- Note (2026-12-22) : `npm install -g @fission-ai/openspec@2.4.2` a ajouté 66 paquets ; `openspec --version` affiche `2.4.2`. Fait avant T0.1, qui n'en dépend pas et attend le mode développeur.

---

## Phase 1 — Initialisation et règles

### ✅ T1.1 — Lancer `openspec init`

- Objectif : créer `openspec/`, `.agents/skills/` et les liens par outil.
- Fichiers : `openspec/` et `.agents/skills/` (créés), plus les liens ajoutés sous `.claude/skills/` et sous les dossiers Codex et Copilot. La liste exacte est relevée après exécution.
- Étapes :
  1. Lire la doc de `--language` pour connaître la valeur attendue (O1).
  2. `openspec init --tools claude,codex,github-copilot --scope project --language <valeur O1> --no-copilot-cloud --no-animation` (pour `--no-copilot-cloud`, voir P2).
  3. `git status --short` : relever chaque fichier créé ou modifié. Vérifier qu'aucun skill existant de `.claude/skills/` n'a été modifié.
  4. Vérifier que les liens sont de vrais liens (`git ls-files -s` après `git add`, mode `120000`).
- Validation : `openspec validate` passe ; `git ls-files -s` montre les liens en mode `120000`.
- Commit : `chore(openspec): initialize OpenSpec 2.4.2 for Claude Code, Codex and Copilot`
- Note (2026-12-22), débloquée par D12 :
  - `openspec init --tools claude,codex,github-copilot --scope project --language "French (fr-FR)" --no-copilot-cloud --no-animation .` a réussi. Il a créé `openspec/config.yaml` (avec la langue, `githubCopilot.cloudAgent: false` et `skillsScope: project`), `openspec/specs/`, `openspec/changes/archive/`, 7 skills dans `.agents/skills/`, et 7 dossiers `.claude/skills/openspec*`. Les huit skills existants n'ont pas été touchés.
  - Les dossiers `.claude/skills/openspec*` sont des copies complètes, pas des liens, alors que le mode développeur est actif et que Node crée des liens sans erreur. La cause est dans `@fission-ai/openspec/dist/core/shared/shared-skill-install.js` (vers la ligne 124) : la condition `dir === shared || tool === 'eve' || process.platform === 'win32'` écrit une copie. Sous Windows, OpenSpec 2.4.2 ne lie donc jamais les skills ; c'est voulu, ce n'est pas un échec.
  - Codex et Copilot lisent directement `.agents/skills/` : seul Claude Code reçoit une copie.
  - Validation : `openspec validate --all` répond « No items found to validate. » (aucune spec ni aucun changement pour l'instant). Fichiers indexés un par un. Télémétrie d'OpenSpec coupée sur la machine (`openspec config set telemetry.enabled false`, D13).

### ✅ T1.2 — Écrire `openspec/config.yaml`

- Objectif : faire porter à chaque artefact OpenSpec les règles d'`AGENTS.md`, sans les recopier en entier.
- Fichiers : `openspec/config.yaml`.
- Étapes :
  1. Lire la doc officielle du format : contexte, règles par artefact, guidance d'apply et d'archive, `lifecycle:` (O2). Citer les URL dans la note de validation.
  2. **Contexte** : moteur C# / MonoGame avec un runtime et un éditeur ; MGUI et NvgSharp sont des sous-modules ; renvoi vers `AGENTS.md` pour les principes.
  3. **Règles pour `proposal`** : questions groupées avant la proposition ; ne rien inventer ; faits séparés des hypothèses ; périmètre et hors-périmètre explicites.
  4. **Règles pour `tasks`** :
     - icônes ⏳ 🚧 🧪 ✅ ⚠️ ;
     - une tâche, un commit qui inclut la mise à jour de `tasks.md`, message `type(area): summary` ;
     - les commandes de build et de tests ;
     - arrêt sur ⚠️ avec la question écrite.
  5. **Règles pour `design`** : toute décision d'architecture, de format de sérialisation ou d'API publique donne un ADR dans `docs/decisions/` (skill `adr`).
  6. **Actions de cycle de vie** : à la fin de l'apply, build, tests et revue ; avant l'archive, vérification des ADR et de la doc. Seuls les crochets documentés sont utilisés.
- Validation : `openspec validate` passe ; `openspec lifecycle` liste les actions déclarées ; `openspec instructions apply` restitue les règles des tâches.
- Commit : `chore(openspec): configure project context, artifact rules and lifecycle actions`
- Note (2026-12-22) :
  - Format pris dans la doc officielle (O2).
  - Le contexte garde les trois lignes de langue écrites par `init`.
  - Règles écrites pour `proposal`, `specs`, `design` et `tasks`, plus des consignes pour `apply` et `archive`.
  - Actions de cycle de vie : `build-and-test` (auto) et `independent-review` (suggest) sur `change.apply.completed`, `adr-and-docs-check` (auto) sur `change.archive.before`.
  - Piège relevé : un élément de liste YAML qui contient « : » (fréquent en français) devient un objet, et OpenSpec ignore alors toutes les règles de l'artefact en n'affichant qu'un avertissement. Tous les éléments de `rules` et d'`operations` sont donc entre guillemets.
  - Validation : `openspec validate --all` passe (config/lifecycle) ; `openspec lifecycle actions` liste les trois actions ; `openspec update --dry-run --json` ne montre aucun avertissement et aucun changement.
  - `openspec instructions apply` demande un changement existant : ce contrôle est reporté à T3.1.

### ✅ T1.3 — Mettre à jour les règles des agents

- Objectif : que les agents sachent qu'un nouveau chantier se planifie en changement OpenSpec (D4), en français (D5).
- Fichiers : `AGENTS.md` (§3 workflow, §5 langue, §11 organisation des documents) ; `docs/tasks/README.md` (une phrase : les nouveaux chantiers sont dans `openspec/changes/`) ; `.claude/skills/plan/SKILL.md` si P3 = (a).
- Étapes :
  1. §3 : quand le dépôt a `openspec/`, le plan d'un nouveau chantier est un changement OpenSpec (`/openspec-propose`). Les statuts, l'approbation et le commit par tâche restent les mêmes.
  2. §5 : les artefacts OpenSpec sont en français.
  3. §11 : ajouter `openspec/` à l'organisation des documents.
  4. Relire `.github/instructions/` et `.claude/rules/` : aucun ne cite `docs/tasks` (vérifié avec `rg`), donc rien à y changer.
- Validation : `rg -n "openspec" AGENTS.md docs/tasks/README.md` montre les ajouts ; il ne reste aucune contradiction entre `AGENTS.md` §3 et `config.yaml`.
- Commit : `docs(agents): make OpenSpec changes the plan format for new work`
- Note (2026-12-22) :
  - `AGENTS.md` : §3 a un paragraphe « Nouveaux chantiers : OpenSpec », §5 met les artefacts OpenSpec en français, §11 ajoute `openspec/`.
  - `docs/tasks/README.md` renvoie vers `openspec/changes/`. Le skill `plan` du dépôt renvoie vers `openspec-propose` pour les nouveaux chantiers.
  - Les règles globales ne sont pas modifiées (D10).
  - `bash Tools/check-docs.sh --strict`, même avec `--only`, tournait encore au bout de plus de 10 minutes sans rien afficher (arrêté). Je l'ai remplacé par une vérification à la main : tous les liens relatifs des quatre fichiers modifiés existent, et le plan est cité dans l'index. Relancé ensuite en arrière-plan avec `--strict --only docs/tasks/README.md docs/tasks/openspec-adoption-tasks.md` : `# violations: 0`, sortie 0, mais il a mis 29 minutes.

---

## Phase 2 — Specs de base de l'existant

Chaque spec ne décrit que des comportements vus dans le code, avec le fichier source cité. Une affirmation non vérifiée n'est pas écrite. Les noms de capacités sont une proposition (P4).

### ✅ T2.1 — Spec `cutscene-actions`

- Objectif : décrire les actions de cinématique existantes et leurs paramètres (Wait, MoveTo, MoveSprite, TintSprite, ShowSprite, HideSprite, Repeat, At, ExitOnInput, WaitFrames, FadeScreenFrames, OpenScreen, ChangeWorld…).
- Sources : `CutsceneActionTypes.cs` et les classes d'actions (chemins relevés avec `fd`).
- Étapes :
  1. Relever chaque action, ses paramètres et son unité (secondes, frames, vitesse).
  2. Écrire les exigences et les scénarios.
- Validation : `openspec validate` ; chaque exigence cite son fichier source.
- Commit : `docs(openspec): add the baseline spec of cutscene actions`
- Note (2026-12-22) : 18 exigences, rédigée par un agent (sonnet) à partir du code et des docs « Implemented » ; chaque exigence cite sa source ; relue par la session principale ; `openspec validate --all` passe (seulement des avertissements « requirement text is very long »). Vérifié : CutsceneActionTypes.cs liste 32 types (et non 33), aucun n'anime l'échelle ni la rotation. Non écrits faute de lecture du runtime : sémantique d'arrêt de MoveTo/NavigateTo, cas d'échec, valeur par défaut du blend_mode de FadeScreen.

### ✅ T2.2 — Spec `ui-screen-commands`

- Objectif : décrire les commandes d'écran UI (OpenScreen, CloseScreen, ChangeWorld, PlaySound, Quit, FadeScreen, WaitFade) et le format `.uiscreen`.
- Sources : `UIScreenActionType` et son exécution.
- Validation : `openspec validate`.
- Commit : `docs(openspec): add the baseline spec of UI screen commands`
- Note (2026-12-22) : 12 exigences, rédigée par un agent (sonnet) à partir du code et des docs « Implemented » ; chaque exigence cite sa source ; relue par la session principale ; `openspec validate --all` passe (seulement des avertissements « requirement text is very long »). Vérifié : la restriction avant wait_fade (DataDrivenScreen.cs:536, CheckWaits). Non écrits : autres champs de l'enveloppe .uiscreen (is_modal, focus_wrap, focus_markers, fonts, default_focus), navigation clavier et manette, effet exact d'OpenScreen et CloseScreen sur la pile d'écrans.

### ✅ T2.3 — Spec `screen-editor`

- Objectif : décrire ce que l'éditeur d'écrans sait faire aujourd'hui, avec ses limites (pas d'édition des animations).
- Sources : `CasaEngine.EditorServices/ScreenEditor`.
- Validation : `openspec validate`.
- Commit : `docs(openspec): add the baseline spec of the screen editor`
- Note (2026-12-22) : 14 exigences, rédigée par un agent (sonnet) à partir du code et des docs « Implemented » ; chaque exigence cite sa source ; relue par la session principale ; `openspec validate --all` passe (seulement des avertissements « requirement text is very long »). Les docs ne disent rien d'explicite sur l'édition des animations ou des ui_commands : non écrit (architecture.md est Partial, seules ses parties confirmées sont reprises).

### ✅ T2.4 — Spec `animation2d`

- Objectif : décrire les pistes d'Animation2d (Sprite, Position, Visible, DrawOrder, FlipX, FlipY, Rotation, Corners) et leur interpolation.
- Sources : les types Animation2d du runtime.
- Validation : `openspec validate`.
- Commit : `docs(openspec): add the baseline spec of 2D animation`
- Note (2026-12-22) : 17 exigences, rédigée par un agent (sonnet) à partir du code et des docs « Implemented » ; chaque exigence cite sa source ; relue par la session principale ; `openspec validate --all` passe (seulement des avertissements « requirement text is very long »). Vérifié : l'interpolation Step est la seule valeur de l'enum (Animation2dTrackData.cs:19) et le sampler lève NotSupportedException pour toute autre (Animation2dCompositionSampler.cs:218). AnimationType.PingPong existe mais le sampler ne distingue que Loop et non-Loop : omis.

### ✅ T2.5 — Spec `sprite-rendering`

- Objectif : décrire `StaticSpriteComponent` (Color, ColorScale, BlendMode, DrawOrder, Translucent, SpriteEffect) et les modes `SpriteBlendMode`.
- Sources : `StaticSpriteComponent`, `SpriteBlendMode`.
- Validation : `openspec validate`.
- Commit : `docs(openspec): add the baseline spec of sprite rendering`
- Note (2026-12-22) : 14 exigences, rédigée par un agent (sonnet) à partir du code et des docs « Implemented » ; chaque exigence cite sa source ; relue par la session principale ; `openspec validate --all` passe (seulement des avertissements « requirement text is very long »). Vérifié : SpritePsxSemiTransparency.Mode3 = 4 (back + front/4) ; color_scale de 0 à 2 et screen_texel_snap (StaticSpriteComponent.cs:409-421). Écart relevé : docs/engine/static-sprite-component.md ne cite pas la clé screen_texel_snap que le code lit (doc non modifiée, hors périmètre).

---

## Phase 3 — Essai du circuit

### 🧪 T3.1 — Proposer le premier changement (sans l'implémenter)

- Objectif : valider le circuit complet (`/openspec-propose` → revue de l'auteur) sur un vrai besoin, le premier manque de l'analyse : l'échelle et la rotation animées des sprites dans les cinématiques.
- Fichiers : `openspec/changes/add-sprite-scale-rotation-tween/` (`proposal.md`, `design.md`, `tasks.md`, deltas de specs).
- Étapes :
  1. `/openspec-propose add-sprite-scale-rotation-tween`, avec les questions groupées posées à l'auteur avant d'écrire.
  2. `openspec validate add-sprite-scale-rotation-tween`.
  3. Soumettre la proposition à l'auteur. **Aucune implémentation dans ce plan.**
- Validation : `openspec validate` passe ; `openspec status --change add-sprite-scale-rotation-tween` montre les artefacts complets.
- Commit : `docs(openspec): propose animated sprite scale and rotation in cutscenes`
- Note (2026-12-22) :
  - Questions posées à l'auteur et tranchées : un seul changement ; `scale_x` et `scale_y` ; paires secondes et frames ; interpolation linéaire ; pas de pivot par action, l'`Origin` de l'asset fait pivot (le rendu et les collisions l'utilisent déjà) ; éditeur et sample inclus.
  - Artefacts écrits : `proposal.md`, `design.md`, `tasks.md` (11 tâches en 5 groupes, statuts à icônes devant la case à cocher) et le delta `specs/cutscene-actions/spec.md` (2 exigences modifiées, 1 retirée, 7 ajoutées).
  - Validation : `openspec validate add-sprite-scale-rotation-tween` passe. Un seul avertissement de longueur, sur une exigence MODIFIED recopiée en entier comme l'exige OpenSpec. `openspec status` affiche les 4 artefacts complets. `openspec instructions apply --json` restitue le contexte, les 5 consignes d'apply et les actions `build-and-test` et `independent-review` (contrôle reporté de T1.2).
  - Révision (2026-12-22) : l'auteur décide que tous les composants fonctionnent par le temps et non par le nombre de frames. Les variantes `ScaleSpriteFrames` et `RotateSpriteFrames` sont retirées : il reste `ScaleSprite` et `RotateSprite` (34 types au lieu de 36), avec une exigence « Animations pilotées par le temps ». Le principe est ajouté aux règles `design` de `openspec/config.yaml`. `openspec validate` passe.
  - 🧪 : en attente de la revue de la proposition par l'auteur.

---

## Points à valider (arbitrages proposés par l'agent)

| Réf | Proposition | Alternative |
|---|---|---|
| P1 | ✅ Tranché (a) le 2026-12-22 : voir D8. | — |
| P2 | ✅ Tranché (a) le 2026-12-22 : voir D9. | — |
| P3 | ✅ Tranché (a) le 2026-12-22 : voir D10. | — |
| P4 | ✅ Tranché (a) le 2026-12-22 : voir D11. | — |

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | ✅ Résolu : `--language "French (fr-FR)"` ([multi-language.md](https://github.com/Fission-AI/OpenSpec/blob/main/docs/multi-language.md)). Les titres de structure et les mots-clés SHALL/MUST restent en anglais, parce que la validation en dépend. Question d'origine : valeur attendue par `openspec init --language` (`French`, `fr` ou autre) : à lire dans la doc officielle avant T1.1. | T1.1 |
| O2 | ✅ Résolu : clés `schema`, `context`, `rules.<artefact>`, `operations.apply|archive.guidance` ([customization.md](https://github.com/Fission-AI/OpenSpec/blob/main/docs/customization.md)) ; `lifecycle.actions` et `lifecycle.triggers` avec `on`, `action` et `mode: auto|suggest` ([lifecycle-actions.md](https://github.com/Fission-AI/OpenSpec/blob/main/docs-lab/customize/lifecycle-actions.md)). Question d'origine : format exact de `config.yaml` (clés de contexte, de règles et `lifecycle:`) : à lire dans la doc officielle ([Customize](https://openspec.dev/docs/customize)) avant T1.2. | T1.2 |
| O3 | Les liens créés par OpenSpec sous `.claude/skills/` cohabitent avec les huit skills suivis par git : vérifier en T1.1 qu'aucun n'est touché. | T1.1 |
| O4 | ✅ Résolu le 2026-12-22 : copies acceptées (D12). | T1.1 |

## Hors périmètre

- Toute évolution du moteur ou de l'éditeur : elles passeront chacune par un changement OpenSpec approuvé.
- Les stores et les presets OpenSpec. Un preset pourrait plus tard partager la configuration entre les deux dépôts.
- La migration des plans existants de `docs/tasks/` vers OpenSpec.
- Le push et le merge sur `main`.
