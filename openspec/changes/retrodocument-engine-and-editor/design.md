# Design

## Context

Voir `proposal.md` pour le pourquoi. Les faits qui cadrent la méthode viennent de l'audit `docs/audits/retrodoc-audit.md` et de ses deux annexes (`retrodoc-audit-systems.md`, `retrodoc-audit-existing-docs.md`), mesurés sur `a9ee85c17` le 2026-12-22.

- **Référence de build et de tests** : les deux solutions buildent (0 erreur ; 304 et 449 avertissements) ; 12 079 tests réussis sur 12 080, un échec (`CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, 240 octets alloués pour 0 attendu).
- **Règles de documentation en vigueur** : ADR-0173 (Status : Proposed). Il énumère les dossiers de `docs/`, impose un `README.md` par dossier et l'en-tête `Status` / `Verified against` / `Summary` / `Code`, range les dossiers par nature (« Themes are sections of the README.md, not sub-folders ») et dit qu'un document de `docs/engine`, `docs/editor` ou `docs/decisions` « keeps its path, because code comments cite these paths ». Les audits et les ADR numérotés sont en lecture seule, à une exception près, écrite dans l'ADR : « Replacing the path of a moved document is allowed in both. »
- **Citations des documents existants** : 36 des 114 documents sont cités par du code, 7 par une spec, et 106 par au moins un ADR, un audit ou une spec.
- **Contrôle** : `Tools/check-docs.sh --strict` vérifie l'index de chaque dossier, les liens relatifs (liens d'images compris), les chemins `docs/(engine|editor)/*.md` cités hors de `docs/`, et l'en-tête des seuls dossiers `docs/engine` et `docs/editor`. Un lien cassé dans un audit ou dans un ADR numéroté n'est qu'une information (`INFO-LINK`), pas une violation.
- **OpenSpec** : `openspec validate` refuse un changement sans delta de spec, sauf si `.openspec.yaml` porte `skip_specs: true` (vérifié le 2026-12-22 sur une copie). Ce changement le porte.
- **Captures sans intervention** :
  - l'éditeur lancé avec `--remote` répond à `capture.window` et `capture.viewport`, et `asset.open` n'ouvre que cinq types (`.material`, `.particle`, `.uiscreen`, `.sound`, `.entity`, `CasaEngine.Editor/Remote/EditorRemoteAssets.cs:18`) ;
  - l'éditeur a aussi des options de démarrage `--project`, `--open-asset`, `--activate-panel`, `--screenshot-out`, `--capture-delay` (`CasaEngine.Editor/EditorAutomationOptions.cs:159-412`) ;
  - `CasaEngine.Demos` lit `CASAENGINE_START_DEMO` et `CASAENGINE_CAPTURE_SCREENSHOT_PATH` (`CasaEngine.Demos/DemosGame.cs:273`, `:1174`).

  Ce que chaque voie atteint réellement n'a pas été exécuté pendant l'audit : la tâche 1.10 le mesure.
- **Serveur MCP `casa-editor`** : il ne s'est pas connecté pendant la session d'audit (« Connection closed »). Le CLI `casa-editor` n'a pas été essayé.
- **Agents génériques** : Pilotfish est désinstallé. `CLAUDE.md` (ligne 8), `AGENTS.md` §8 et `openspec/config.yaml` (action `independent-review`) citent encore ses rôles (`scout`, `executor`, `verifier`…).
- **Outils de lecture du code** : Serena est active sur ce worktree (serveur de langage C#). L'index CodeGraph, absent pendant l'audit, a été construit à la demande de l'auteur le 2026-12-22 (3 675 fichiers, 98 663 nœuds) ; `.codegraph/` est ignoré par git.
- **Changement en cours sur le système pilote** : `add-sprite-scale-rotation-tween` (0 tâche faite sur 8) ajoute deux animations à `StaticSpriteComponent`.

## Goals / Non-Goals

**Goals:**

- Que chaque système ait un point d'entrée documenté par catégorie utile, vérifié, avec le niveau de vérification écrit.
- Que le suivi de couverture dise à tout moment ce qui est documenté, vérifié, partiel ou manquant.
- Que la chaîne (skills, agents, contrôle) serve après le chantier, à chaque changement de code.
- Que l'auteur reçoive, par système puis globalement, les défauts, les imitations PSX et les doublons, avec les preuves.

**Non-Goals:**

- Corriger quoi que ce soit dans le code.
- Réécrire les documents existants qui sont justes : un document vérifié et correct reçoit sa ligne `Verification` et rien d'autre.
- Documenter chaque type public : un guide explique l'usage d'un système, pas son API exhaustive.
- Obtenir une capture pour chaque écran : une capture hors d'atteinte est notée, elle ne bloque pas.

## Decisions

### Décisions de l'auteur (verrouillées)

D1 à D17 sont recopiées telles que l'auteur les a arbitrées le 2026-12-22, avant l'audit. D18 à D21 sont ses réponses du même jour aux questions groupées de l'audit. D22 à D25 sont ses réponses du même jour à l'approbation du plan. D26 est sa réponse du 2026-12-23 à la revue du pilote (tâche 3.1).

| Réf | Décision |
|---|---|
| D1 | Le plan du chantier est un seul changement OpenSpec dans `openspec/changes/<id>/`. Une tâche d'arrêt explicite, placée après le pilote, attend la relecture de l'auteur avant la production. |
| D2 | Les trois sessions travaillent dans ce worktree, sur la branche `xcasadio/docs-retrodocumentation-workflow-review`, avancée sur `main` en fast-forward au début de la session 1. |
| D3 | Pilotfish est désinstallé. Agents génériques : `Explore` (intégré) en haiku pour l'exploration, `general-purpose` (intégré) avec un modèle explicite (sonnet ou opus) pour le reste. Une tâche de la session 2 corrige les mentions périmées de Pilotfish dans `CLAUDE.md` et `AGENTS.md` §8. |
| D4 | Les documents existants de `docs/engine/` et `docs/editor/` restent en place par défaut. L'audit propose pour chacun : garder, fusionner dans un guide par système, ou déplacer vers `docs/architecture/`. Rien ne bouge sans l'approbation de la proposition. |
| D5 | `openspec/specs/` porte les exigences (SHALL). Un document explique l'usage et renvoie à la spec quand elle existe, sans recopier ses exigences. Le chantier ne crée ni ne modifie aucune spec. |
| D6 | `Verified against` garde un hash existant : le dernier commit présent au moment de la vérification, jamais le commit à venir. Une cinquième ligne d'en-tête `Verification` donne le niveau : `code`, `build`, `tests`, `demo`, `editor`, `manual check missing`. Un ADR amende ADR-0173. |
| D7 | Captures d'écran : seulement celles que le pilotage distant de l'éditeur atteint. Les autres sont inscrites dans le suivi de couverture comme « capture manuelle à faire », sans bloquer les tâches. |
| D8 | Trois skills : `documentation-write` (avec une référence par catégorie : engine, editor, architecture, tutorial), `documentation-review`, `documentation-lifecycle`. Deux agents : `doc-writer` (sonnet) et `doc-verifier` (opus, lecture seule), chacun avec son jumeau `.github/agents/`. |
| D9 | Une seule référence externe : le skill `doc-check` de Coder (https://github.com/coder/coder/tree/main/.claude/skills/doc-check), lu en session 2 après contrôle de sa licence. |
| D10 | Un passage en français d'un document de `docs/` est traduit seulement quand le chantier modifie ce document. Aucun fichier n'est renommé. |
| D11 | Vérification du code : build et tests de référence en session 1, relancés en vérification finale de la session 3. Chaque système documenté reçoit une revue de code (opus, lecture seule) dont les constats vont dans un audit. Aucun défaut n'est corrigé par ce chantier. |
| D12 | Pas de site documentaire ni de générateur (Zensical, MkDocs, DocFX, Docusaurus, GitHub Pages, générateur d'API, service externe). Pas de référence API exhaustive. GitHub et les liens Markdown relatifs sont le support de lecture. |
| D13 | Audit des imitations PSX. Une feature « non moderne » est une feature ajoutée pour la décompilation de jeux PSX et qui imite le hardware PSX. Fait établi : le code, un commentaire, un document ou un ADR nomme la PSX ou la décompilation. Hypothèse, dans une section séparée à confirmer par l'auteur : un comportement qui y ressemble sans le dire (cadence en frames, virgule fixe, couleurs 15 bits…). |
| D14 | Audit des doublons : doublons de features, et doublons de code au sens de classes ou de traitements qui font deux fois la même chose. |
| D15 | Ces deux audits sont collectés pendant la revue de code de chaque système (même passe opus). En vérification finale, une passe transverse cherche les doublons entre systèmes, puis le coordinateur écrit deux rapports globaux distincts dans `docs/audits/`. Chaque entrée : fichiers, symboles, preuve, systèmes qui en dépendent, et une piste courte séparée des faits (équivalent moderne possible pour une imitation PSX ; lequel garder pour un doublon). La décision reste à l'auteur, rien n'est corrigé. |
| D16 | Périmètre de ces deux audits : `CasaEngine`, `CasaEngine.Editor`, `CasaEngine.EditorServices`, les compilateurs, `CasaEngine.Shaders`, `GizmoTool`, `Tools/`, `CasaEngine.Demos` et `Projects/`. Les sous-modules `MGUI/` et `NvgSharp/` et les tests sont lus comme preuve d'usage, pas audités. |
| D17 | Une feature établie comme imitation du hardware PSX est documentée comme les autres, avec une mention explicite et un lien vers le rapport. Le suivi de couverture porte une colonne pour ce marquage. |
| D18 | Les audits du chantier (audit initial, audits de revue par système, rapports globaux) sont écrits en français. Les guides, les documents d'architecture, les tutoriels et les ADR restent en anglais. |
| D19 | Captures et tutoriels : chaque scénario copie un projet existant de `Projects/` dans un dossier temporaire hors du dépôt, et l'éditeur n'ouvre que cette copie. |
| D20 | Le système pilote est celui des sprites (rendu des sprites et éditeur de sprites). |
| D21 | `CasaEngine.AposShapes` et `CasaEngine.Launcher` entrent dans le périmètre de D16. |
| D22 | Le plan est approuvé sans réserve le 2026-12-22, tel que commité en `b7307aff0` : 93 tâches, 34 systèmes, propositions P1 à P21. |
| D23 | Les trois écarts à la lettre de D13, D7 et D3 sont acceptés : un commentaire qui nomme le jeu ou le moteur d'origine compte comme imitation PSX établie (P6) ; les captures emploient les trois voies sans intervention (P8) ; l'agent de projet `build-ci` fait le build et les tests (P15). |
| D24 | Les 114 documents existants restent en place : aucun n'est déplacé, fusionné ni renommé (P2). |
| D25 | L'ADR de la tâche 1.1 nomme `docs/editor/ui-screen-editor/` comme une exception existante et conservée à la règle « pas de sous-dossier par thème ». |
| D26 | Un défaut de code trouvé pendant la rédaction ou la vérification d'un document, et absent de l'audit de revue du système, est consigné dans cet audit. |

### Exigences de l'auteur

Recopiées de la demande de l'auteur du 2026-12-22. Les skills, les agents, les modèles de document et les règles créés par ce changement les appliquent ; les tâches y renvoient par le nom de leur sous-section.

#### Les quatre catégories

Organisation à plat dans chaque dossier, thèmes en sections du `README.md`, chaque fichier accessible par lien relatif depuis son index, aucun contenu dupliqué entre catégories. `docs/decisions/`, `docs/tasks/` et `docs/audits/` restent en place et ne font pas partie des quatre catégories.

- **Engine** (`docs/engine/`), pour les développeurs qui créent un jeu. Par système présent : objectif, concepts, fonctionnalités, prérequis, configuration, composants nécessaires, cycle de vie visible, utilisation en C#, exemples vérifiés, intégration dans l'éditeur, contraintes, limitations, performance, erreurs fréquentes vérifiables, liens vers tutoriels et architecture.
- **Editor** (`docs/editor/`), pour développeurs, game designers, level designers et artistes. Par outil présent : objectif, prérequis, accès, interface, panneaux, actions, propriétés modifiables, workflow, raccourcis vérifiés, sauvegarde, Undo/Redo, limitations, captures réelles, liens vers le moteur. Libellés réels de l'interface ; aucun menu, bouton, raccourci ou comportement inventé ; pas de description des classes internes.
- **Architecture** (`docs/architecture/`), pour les contributeurs et les agents IA. Solutions et projets, frontière runtime / éditeur, dépendances, responsabilités, points d'entrée, cycles de vie, ordre d'update et de rendu, flux de données, mémoire et ownership, threading, événements, sérialisation, pipeline des assets, erreurs, points d'extension, contraintes de performance, patterns réellement utilisés, ADR associés (référencés, jamais recopiés). Diagrammes Mermaid quand ils aident. Décrire l'existant : aucune nouvelle architecture proposée, aucune intention historique inventée ; si le code montre un fonctionnement sans sa justification, le dire.
- **Tutorials** (`docs/tutorials/`), pour les nouveaux utilisateurs. Par tutoriel : objectif final, difficulté, prérequis, projet ou scène de départ, étapes ordonnées, actions dans l'éditeur, C# nécessaire, résultat attendu, méthode de vérification, captures réelles, liens. Un tutoriel n'existe que si les fonctionnalités nécessaires existent ; préférer les démos existantes aux exemples artificiels.

#### Preuve

- Le code est la source de vérité. Tests, démos, configurations, fichiers projet, formats sérialisés et assets d'exemple servent de preuve complémentaire.
- En-tête : `Status` (`Implemented`, `Partial`, `Design only`), `Verified against`, `Verification`, `Summary`, `Code` (D6). Ne jamais déclarer une vérification non faite.
- Références vers les fichiers et les symboles, sans numéro de ligne quand un nom de symbole suffit.
- Toute contradiction entre sources est écrite explicitement.

#### Revue par système : défauts, imitations PSX, doublons (D11, D13 à D17)

- Elle précède la rédaction du document du même système, et relève trois choses dans la même passe : les défauts de code, les imitations du hardware PSX, les doublons.
- Agent `general-purpose`, modèle opus, contrat en lecture seule : il ne modifie aucun fichier et rend ses constats dans son rapport.
- Critères : correction, et règles de `AGENTS.md` §9 (chemins chauds, état GPU, séparation runtime / éditeur, assets et sérialisation, API publique, erreurs).
- Chaque constat : gravité, fichier, symbole, preuve, faits séparés des hypothèses.
- Imitations PSX : faits établis et hypothèses dans deux sections séparées (D13). La règle « moteur moderne » de `openspec/config.yaml` sert de repère pour les hypothèses.
- Doublons : deux features qui répondent au même besoin, ou deux classes ou traitements qui font la même chose. Preuve attendue : les deux symboles, ce qu'ils font en commun, qui appelle chacun (CodeGraph, Serena).
- Chaque entrée d'imitation PSX ou de doublon suit D15 : fichiers, symboles, preuve, systèmes qui en dépendent, piste courte séparée des faits.
- Le coordinateur écrit un audit par système dans `docs/audits/`, inscrit dans son index, comme les `docs-restructure-verification-t4-*.md` existants. Il a trois parties : défauts, imitations PSX, doublons.
- Les deux rapports globaux sont écrits une seule fois, en fin de chantier, à partir des audits par système et de la passe transverse. Ils restent deux fichiers distincts et renvoient aux audits par système.
- Rien n'est corrigé. Un défaut qui touche un comportement documenté apparaît dans les limitations du document, avec un lien vers l'audit.
- Un document ne porte la mention D17 que pour une imitation établie. Pendant la production elle renvoie à l'audit du système ; une tâche finale la fait pointer sur le rapport global. Une imitation seulement soupçonnée va au suivi de couverture et attend la réponse de l'auteur.

#### Skills et agents (D8)

- `documentation-write` : analyse d'un système ou d'un outil, rédaction selon le modèle de la catégorie, extraction et vérification des exemples, limitations, captures réelles par le pilotage distant, diagrammes Mermaid, maintenance d'un document existant. Les règles communes sont écrites une seule fois.
- `documentation-review` : vérifier chaque affirmation depuis le code, les chemins, les symboles, les exemples, les captures ; détecter fonctionnalités inventées, informations obsolètes, contradictions entre documents ; vérifier index et liens. Verdict : `CONFIRMED`, `REFUTED` ou `INCONCLUSIVE` ; pour chaque erreur : gravité, fichier, affirmation, preuve, correction attendue.
- `documentation-lifecycle` : analyser l'impact documentaire d'une tâche avant, pendant et après ; il sert aussi après la fin du chantier.
- Chaque skill : un `SKILL.md` en français, frontmatter compatible Claude Code, conditions de déclenchement, entrées attendues, workflow, règles de validation, format de sortie, références locales seulement si elles servent.
- `doc-writer` : sonnet, effort medium (high demandé au lancement pour une tâche d'architecture), skills `documentation-write` et `documentation-lifecycle`, écriture limitée aux documents et ressources assignés. C'est lui qui pilote l'éditeur par `casa-editor` dans un périmètre documentaire autorisé.
- `doc-verifier` : opus, effort high, skill `documentation-review`, lecture seule, contexte indépendant de celui du rédacteur ; il ne corrige jamais lui-même.
- Aucun agent ne modifie le moteur, l'éditeur, les dépendances ou la configuration pour contourner un problème documentaire.

#### Cycle de vie permanent

Il vaut pour toute tâche future, après ce chantier.

- **Avant** : identifier les sous-systèmes touchés, lire leurs documents, prévoir les modifications. La section Documentation Impact du plan contient : Engine, Editor, Architecture, Tutorials, ADR, Screenshots, Examples, Documentation validation.
- **Pendant** : l'agent qui implémente tient la liste des changements de comportement, d'usage, d'interface, de limitations, de formats sérialisés, de cycle de vie, et des exemples devenus faux. Il met à jour lui-même un document si le travail est simple et borné ; sinon le coordinateur délègue à `doc-writer`.
- **Après** : repartir du diff réel et non du plan, mettre à jour documents, index, exemples et captures, vérifier, lancer les contrôles, intégrer les documents au commit de la tâche.
- **Matrice d'impact** :
  - Nouvelle fonctionnalité moteur : Engine obligatoire ; Architecture si le mécanisme interne est significatif ; Editor si elle est exposée dans l'éditeur ; Tutorials si un parcours est concerné.
  - Nouvelle fonctionnalité éditeur : Editor obligatoire ; Engine si l'usage du moteur change ; Architecture si les responsabilités internes changent ; Tutorials si une procédure change.
  - Refactoring interne : Architecture si le fonctionnement documenté change ; le reste seulement en cas d'impact réel.
  - Correction de bug : corriger toute affirmation devenue fausse, les limitations et les exemples ; aucune modification artificielle si le document reste exact.
  - Modification d'interface : Editor, captures, raccourcis, procédures, tutoriels concernés.
  - Sérialisation ou format d'asset : Architecture, Engine, Editor si applicable, ADR, migration et compatibilité.
  - API utilisée dans un exemple : corriger les exemples et vérifier leur compilation.
- **Aucun impact** : écrire `Documentation impact: None` avec une justification courte et factuelle. Ne jamais modifier un Markdown pour produire un diff.
- **Fin de tâche** : une tâche n'est pas terminée parce que son code compile. Il faut : implémentation validée, impact documentaire évalué, documents et index à jour, exemples vérifiés, limitations exactes, validations manuelles restantes signalées par le statut 🧪, documents dans le commit de la tâche. Toute dette documentaire apparaît dans le plan ou le suivi de couverture.
- **Niveau de revue selon le risque** : contrôle mécanique pour index et liens ; auto-vérification pour un changement mineur ; relecture sonnet pour une modification bornée ; `doc-verifier` pour les documents complexes, l'architecture et les workflows transverses.
- **Intégration** : modifications ciblées d'`AGENTS.md` (règles communes) et de `CLAUDE.md` (seulement ce qui est propre à Claude Code), sans dupliquer l'un dans l'autre ; règles par chemin existantes réutilisées, jumeaux Copilot maintenus ; les agents de développement existants connaissent le processus sans charger tous les skills documentaires. Les règles globales de l'utilisateur ne sont pas modifiées.

### Propositions du coordinateur (approuvées le 2026-12-22)

Chaque proposition ci-dessous est la mienne. L'auteur les a approuvées avec le plan (D22 à D25). Quand une proposition s'écarte de la lettre d'une décision ou d'une exigence ci-dessus, elle le dit.

**P1. Trente-quatre systèmes canoniques.** L'unité de documentation, de revue et de suivi est le système, numéroté S01 à S34 (`docs/audits/retrodoc-audit.md`, matrice de couverture). Le regroupement vient de l'inventaire du code : 27 systèmes du runtime, 7 de l'éditeur et de l'outillage. *Alternative écartée* : une unité par dossier de code, qui donne plus de 70 unités dont beaucoup trop petites pour un guide.

**P2. Aucun document existant ne bouge.** La décision D4 demande une proposition par document. Ma proposition est la même pour les 114 : garder en place, sans fusion ni déplacement.

- *Ce qui est une contrainte.* 36 documents sont cités par du code et 7 par une spec. Le chantier ne modifie ni le code ni les specs (D5) : déplacer ou fusionner un de ces documents laisserait un chemin faux que rien dans le chantier ne peut corriger. ADR-0173 donne la même raison pour dire qu'un document garde son chemin.
- *Ce qui est un choix.* Pour les autres documents, rien dans le chantier n'empêche un déplacement : ADR-0173 autorise à remplacer le chemin d'un document déplacé dans les audits et dans les ADR, et `check-docs` n'y compte pas un lien cassé comme une violation. Il faudrait toutefois que l'ADR de la tâche 1.1 amende aussi la règle d'ADR-0173 qui dit que ces documents gardent leur chemin. Je propose de ne pas les déplacer non plus, pour ne pas répartir les références d'architecture d'un même système entre deux dossiers selon que du code les cite ou non. Combien des 22 références d'architecture sont libres de toute citation par le code ou par une spec n'a pas été compté.

Chaque document reçoit un rôle (`guide`, `page liée`, `référence d'architecture`, `référence`, `notes de conception`, `journal ou note`), listé dans `docs/audits/retrodoc-audit-existing-docs.md`. *Alternative écartée par l'auteur (D24)* : déplacer vers `docs/architecture/` les références d'architecture que ni le code ni une spec ne citent, en remplaçant leur chemin dans les audits et les ADR ; elle ajoute une tâche de comptage et une tâche de déplacement aux fondations.

**P3. Nouveaux dossiers, et ce que l'ADR de la tâche 1.1 change à ADR-0173.** `docs/architecture/`, `docs/tutorials/` et `docs/images/` ne reçoivent que des fichiers nouveaux. Chacun a son `README.md` qui cite chaque fichier. `docs/images/` a trois sous-dossiers par nature de document, `engine/`, `editor/` et `tutorials/`, sans sous-dossier par système : le nom du fichier porte le système. L'ADR de 1.1 nomme un par un ses six écarts à ADR-0173 :

1. trois dossiers ajoutés à la liste des dossiers de `docs/` ;
2. l'en-tête, aujourd'hui exigé pour `docs/engine` et `docs/editor`, étendu à `docs/architecture` et `docs/tutorials` ;
3. une cinquième ligne d'en-tête, `Verification` (D6) ;
4. les sous-dossiers de `docs/images/`, qui ne contiennent que des images et dont l'index est la table de `docs/images/README.md` ;
5. le suivi de couverture, fichier à la racine de `docs/` (P6) ;
6. `docs/editor/ui-screen-editor/`, sous-dossier par thème qui existe déjà, nommé comme exception conservée (D25).

**P4. Un point d'entrée par système et par catégorie.**

- Guide du moteur : `docs/engine/<slug>.md`. Son contenu est celui de la catégorie Engine des exigences ; il lie les pages existantes du système.
- Guide de l'éditeur : `docs/editor/<slug>-editor.md` pour l'outil d'un système du runtime, `docs/editor/<slug>.md` pour un système de l'éditeur (S28 à S32). Contenu : catégorie Editor.
- Architecture : `docs/architecture/<slug>.md`. Contenu : catégorie Architecture, limitée au système ; il lie les ADR et les références d'architecture existantes. Il n'est écrit que si le système a une structure interne à expliquer : le `doc-writer` le propose, le coordinateur tranche, et le suivi porte `n/a` avec la raison quand il n'y en a pas.
- Tutoriel : `docs/tutorials/<nom>.md`. Contenu : catégorie Tutorials, sur une démo ou un sample existant.

Le guide d'un système est un fichier nouveau, sauf si la lecture complète montre qu'un document existant couvre déjà tout le système : il est alors mis à niveau à sa place et aucun doublon n'est créé. Le tri de l'audit classe sept documents comme `guide` par une règle mécanique (nom et titres) ; plusieurs ne couvrent qu'une partie de leur système (`texture-mipmaps.md`, `lens-flare-component.md`) et resteront des pages liées. Le `<slug>` de chaque système est fixé dans `tasks.md` et repris par le suivi de couverture.

**P5. En-tête à cinq lignes.** Même forme que l'en-tête actuel des documents, avec la ligne `Verification` après `Verified against` :

```markdown
> **Status:** Implemented
> **Verified against:** `a9ee85c17`
> **Verification:** code, build, tests
> **Summary:** …
> **Code:** …
```

- `Verified against` reçoit le SHA court de `HEAD` au moment de la vérification, donc celui du commit qui précède le commit du document.
- Quand un futur changement modifie le code et son document dans le même commit, la ligne s'écrit `Verified against: <sha du parent> + this change`. Le document a alors été vérifié sur l'arbre de travail du changement.
- `Verification` liste, séparées par des virgules, les vérifications réellement faites : `code` (code lu), `build` (solution buildée), `tests` (tests du système lancés), `demo` (démo ou sample lancé), `editor` (outil manipulé par pilotage ou automation). `manual check missing` s'ajoute quand un point du document n'a pu être vérifié par aucune de ces voies ; le document dit lequel dans sa section de limites.

**P6. Suivi de couverture.** Fichier vivant `docs/documentation-coverage.md`, en anglais, cité par `docs/README.md`.

- Un tableau, une ligne par système : identifiant, nom, `slug`, état d'implémentation, guide du moteur, guide de l'éditeur, architecture, tutoriel, niveau de vérification, spec OpenSpec, imitation PSX, audit de revue, captures manuelles à faire, limites connues. Un second tableau, court, porte les documents transverses (P19).
- État d'implémentation : `in use` (des tests ou une démo exercent le système ; un TODO, un corps vide ou un `[Obsolete]` isolé va dans les limites connues), `partial` (une partie de l'API du système lève `NotImplementedException`), `unverified` (ni test ni démo trouvés, ou rien de lancé).
- État d'un document : `verified`, `incomplete`, `outdated`, `missing`, `n/a`.
- Imitation PSX : `established` dès qu'une source nomme la PSX ou la décompilation pour une feature du système (D13), sinon `suspected` s'il existe un soupçon, sinon `none`. Le détail est dans l'audit de revue. *Lecture de D13 approuvée (D23)* : compte comme « nommer la décompilation » un commentaire qui nomme le jeu ou le moteur d'origine sans le mot (« the original engine keeps its positions in 16.16 », `SimulationSpacePolicy.cs:169`).
- La tâche 1.2 l'initialise depuis la matrice de l'audit, avec la table de correspondance écrite dans cette tâche. La ligne d'un système est ensuite mise à jour dans le commit de chacune de ses tâches. L'audit, lui, ne change plus.

**P7. Modèles par catégorie.** Les quatre modèles (engine, editor, architecture, tutorial) sont les fichiers de référence du skill `documentation-write`, dans `.claude/skills/documentation-write/references/`. Chacun reprend les rubriques de sa catégorie dans les exigences. Le pilote les éprouve ; la tâche 2.6 les corrige si besoin, avant l'arrêt.

**P8. Captures et scénarios rejouables.** Une capture va dans `docs/images/<nature>/<slug>-<nom>.png`. `docs/images/README.md` tient une table des captures : fichier, sample copié (D19), commande de lancement, commandes de pilotage, date et commit. Une capture se refait en rejouant sa ligne. Une capture hors d'atteinte est inscrite dans le suivi de couverture comme « capture manuelle à faire », avec ce qu'elle doit montrer.

*Écart à la lettre de D7, approuvé (D23)* : D7 nomme le pilotage distant de l'éditeur. Le code offre deux autres voies sans intervention (options de démarrage de l'éditeur, variables d'environnement de `CasaEngine.Demos`). Elles sont employées aussi, puisque le critère de D7 est qu'un agent atteigne la capture seul.

*Alternative écartée pour l'instant* : un script par capture dans `Tools/` ; le pilote dira si les commandes sont assez stables pour le justifier.

**P9. Adaptations de `Tools/check-docs.sh`.**

- Le contrôle d'en-tête (`NO-HEADER`) s'étend à `docs/architecture/` et `docs/tutorials/`.
- Le contrôle des chemins cités hors de `docs/` (`MISSING-DOC`) s'étend aux deux nouveaux dossiers.
- Un nouveau contrôle, `NO-VERIFICATION`, signale un document dont le bloc d'en-tête (les douze premières lignes, comme pour `NO-HEADER`) n'a pas de ligne `**Verification:**`. Il est derrière une option `--require-verification` pendant la production, puisque les documents la reçoivent système par système ; la tâche 7.2 l'active dans le mode `--strict`.

**P10. Ancrage du cycle de vie.** Le texte complet du cycle de vie (avant, pendant, après, matrice d'impact, fin de tâche, niveaux de revue) est écrit une seule fois, dans le skill `documentation-lifecycle`. Les règles y renvoient :

- `openspec/config.yaml`, `rules.proposal` : toute proposition porte une section « Documentation Impact » à huit rubriques (Engine, Editor, Architecture, Tutorials, ADR, Screenshots, Examples, Documentation validation), ou la ligne `Documentation impact: None` suivie d'une justification courte et factuelle.
- `openspec/config.yaml`, `rules.tasks` : une tâche n'est cochée que si les conditions de « Fin de tâche » sont remplies.
- `openspec/config.yaml`, action `adr-and-docs-check` : elle vérifie aussi que la ligne du système dans le suivi de couverture est à jour.
- `AGENTS.md` §10 et §11 : les quatre catégories, les nouveaux dossiers, l'en-tête à cinq lignes, le suivi, et le renvoi vers le skill. `CLAUDE.md` ne reçoit que ce qui est propre à Claude Code (les deux agents, les trois skills).
- Toute modification d'`openspec/config.yaml` passe par le skill `openspec`.
- Aucun hook ni contrôle CI n'est proposé : `check-docs` reste lancé à la main ou par la tâche.

**P11. `docs/plan-template.md`.** Il reste tel quel : il ne sert plus qu'aux plans ouverts avant OpenSpec.

**P12. Audits de revue.**

- Un fichier par système, `docs/audits/retrodoc-review-<slug>.md`, en français. L'agent de revue est en lecture seule et rend ses constats dans son rapport ; le coordinateur écrit le fichier à partir de ce rapport, sans rien y ajouter ni retrancher sur le fond, puis l'inscrit dans `docs/audits/README.md`. Ensuite, le fichier ne reçoit que des ajouts (D26) : un défaut de code trouvé pendant la rédaction ou la vérification des documents du système y est ajouté par le coordinateur, dans une partie « Défauts ajoutés pendant la vérification des documents », numéroté à la suite des défauts existants, avec la date de l'ajout, le commit lu et la preuve relue dans le code par un agent en lecture seule ; l'en-tête et le décompte sont mis à jour. Les entrées déjà écrites ne sont pas réécrites (la forme de l'ajout est une proposition du coordinateur). Trois parties :
  1. **Défauts de code**. Chaque constat : gravité, fichier, symbole, preuve, faits séparés des hypothèses. Échelle proposée : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).
  2. **Imitations du matériel PSX** : section « établies » (D13) et section « hypothèses, à confirmer par l'auteur ».
  3. **Doublons** : section « constatés à la lecture » et section « candidats ».
- Chaque entrée des parties 2 et 3 suit D15 : fichiers, symboles, preuve (`chemin:ligne` et citation courte), systèmes qui en dépendent, puis une ligne « Piste » séparée des faits.
- Rapports globaux : `docs/audits/retrodoc-psx-imitations.md` et `docs/audits/retrodoc-duplicates.md`, écrits par le coordinateur. Ils reprennent les entrées des audits par système, y renvoient, et ajoutent pour les doublons celles de la passe transverse.

**P13. Features cadencées en frames.** `openspec/config.yaml` porte depuis le 2026-12-22 une décision de l'auteur : tout avance avec le temps écoulé, jamais avec un nombre de frames. Une feature qui avance par frame ou par appel de `Update` est donc relevée dans la partie 2 de l'audit de revue. Elle est « établie » si une source nomme la PSX ou la décompilation, sinon « hypothèse », avec la mention de cette règle.

**P14. Mention d'une imitation PSX dans un document (D17).** Une note en anglais, sur une seule ligne, sous le résumé de la section concernée :

```markdown
> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (<which one>). See [the review](../audits/retrodoc-review-<slug>.md).
```

Pendant la production le lien vise l'audit du système. La tâche 6.4 le fait pointer vers le rapport global. Une imitation seulement soupçonnée n'est pas mentionnée dans le document : elle va au suivi de couverture.

**P15. Agents et modèles.**

| Travail | Agent | Modèle |
|---|---|---|
| Recherche et lecture large | `Explore` | haiku |
| Rédaction d'un document, pilotage de l'éditeur pour les captures | `doc-writer` | sonnet, effort medium (high pour l'architecture) |
| Vérification d'un document, lecture seule | `doc-verifier` | opus, effort high |
| Revue de code d'un système et passe transverse, lecture seule ; CodeGraph pour la structure et les appelants, Serena pour les références C# | `general-purpose` | opus |
| Édition mécanique (liens, en-têtes) | `general-purpose` | sonnet |
| Build et tests | `build-ci` | sonnet |

Aucun sous-agent ne tourne sur Fable ni n'hérite du modèle du coordinateur. Si un modèle n'est pas disponible, la tâche passe en ⚠️. Le coordinateur garde les arbitrages, l'écriture des audits de revue et des rapports globaux, la tenue de `tasks.md` et du suivi, et les commits.

*Écart à la lettre de D3, approuvé (D23)* : D3 nomme `general-purpose` pour tout ce qui n'est pas de l'exploration. L'agent de projet `build-ci`, qui existe déjà et déclare son modèle, fait le build et les tests de la tâche 7.1, comme pour la référence de la session 1.

**P16. Déroulé d'un système.** Les exigences listent la production par catégorie (moteur par système, éditeur par outil, architecture par sous-système, tutoriels). Je propose de la découper par système, toutes catégories ensemble, parce que la revue d'un système précède sa documentation et que ses documents se lient entre eux. Deux tâches par système :

1. *Revue* : un agent opus lit le code du système (fiche de l'annexe `retrodoc-audit-systems.md` comme point de départ, les tests et les sous-modules comme preuve d'usage) et rend son rapport ; le coordinateur écrit l'audit de revue.
2. *Documentation* : `doc-writer` met à niveau ou écrit les documents des catégories prévues par le suivi, lève les passages « Unverified » du système, traduit ce qu'il modifie (D10), fait les captures atteignables (D7). `doc-verifier` contrôle ensuite chaque affirmation contre le code et rend un verdict ; il ne corrige rien lui-même : le `doc-writer` corrige, ou la réserve est écrite dans le document. Le suivi de couverture est mis à jour.

Le pilote suit le même déroulé, découpé plus finement pour éprouver chaque modèle séparément.

**P17. Systèmes revus sans guide.** S27 (utilitaires du socle) et S34 (outillage du dépôt) reçoivent une revue limitée aux imitations PSX et aux doublons, sans document. Les 32 autres systèmes sont documentés : le pilote, puis 31 en production.

**P18. Tutoriels proposés.** Treize tutoriels, chacun appuyé sur une démo ou un sample qui existe : première scène en code ; premier monde dans l'éditeur ; sprites ; carte de tuiles ; animation 2D ; matériaux ; personnage skinné ; particules ; cutscene ; écran d'UI ; son et mixeur ; personnage sur un maillage de marche ; sauvegarde de partie. Le suivi dit pour chaque système lequel s'applique, ou `n/a`.

**P19. Documents transverses.** Trois documents n'appartiennent à aucun système :

- `overview.md` dans `docs/architecture/` : solutions et projets, frontière runtime / éditeur, dépendances entre projets, carte des systèmes ;
- `overview.md` dans `docs/engine/` : présentation générale du moteur, comment builder et lancer une démo, carte des guides ;
- `core-concepts.md` dans `docs/engine/` : concepts fondamentaux (projet, monde, entité, composant, asset, boucle update / draw).

Je propose de les écrire à la fin de la production (tâches 4.63 à 4.65) et non au début, parce qu'ils lient les guides de tous les systèmes. Aucun de ces trois noms n'est pris aujourd'hui.

**P20. Règles par chemin et agents existants.** Aucune règle par chemin n'est créée. Un paragraphe court « Documentation » (évaluer l'impact documentaire, skill `documentation-lifecycle`, sinon `Documentation impact: None`) est ajouté à trois règles existantes et à leurs jumeaux de `.github/instructions/` : `csharp-monogame` (tout fichier `.cs`), `rendering` (les shaders ne sont pas des `.cs`) et `samples` (`Projects/` contient des données). Une ligne de renvoi au même skill est ajoutée à cinq agents de projet et à leurs jumeaux : `build-ci`, `editor-mgui`, `gameplay-samples`, `physics-integration`, `rendering-pipeline`. L'agent et la règle `mgui-framework` ne sont pas touchés : leur code est dans le sous-module `MGUI/`, qui a ses propres règles.

**P21. Rattachement des éléments que l'inventaire n'a placés nulle part.** L'annexe des systèmes liste des éléments sans système. Je propose ce rattachement, fait d'après les noms et les dossiers ; la revue du système le confirme à la lecture ou signale l'élément comme mal placé, et la passe transverse 6.1 liste ce qui reste hors de toute revue.

| Élément | Système proposé |
|---|---|
| `DepthSortable2DComponent`, `Renderer2DComponent` | S15 |
| `RenderProjectionComponent` | S03 |
| `Line3dRendererComponent` | S10 |
| `ObjCollisionMeshImporter`, `CasaEngine.EditorServices/Physics/` | S05 |
| `RiggedModelToStaticModelConverter`, `CasaEngine.EditorServices/StaticModels/` | S13 |
| `CasaEngine.EditorServices/Materials/` | S12 |
| `CasaEngine.EditorServices/Particles/` | S19 |
| `CasaEngine.EditorServices/Textures/`, `AssetPreview/` | S09 |
| `CasaEngine.EditorServices/Audio/` | S20 |
| `CasaEngine.EditorServices/Cutscenes/` | S22 |
| `CasaEngine.EditorServices/ScreenEditor/` | S24 |
| `CasaEngine.EditorServices/PlayMode/` | S30 |
| `CasaEngine.EditorServices/History/`, `EditorProjectSession.cs` ; `CasaEngine.Editor/Styling/`, `Diagnostics/`, `Controls/ContextualPanels/` | S28 |
| `EditorWorldWriter.cs`, `EditorEntityWriter.cs` ; `CasaEngine.Editor/Runtime/` (`DebugTools/AxisComponent.cs`, `Overlays/`, `Rendering/`) | S29 |
| `Core/Design/`, `Core/Inspection/`, `Core/Randomization/`, `Core/Text/`, `Core/Time/`, `Framework/Debug/`, fichiers racine du socle | S27 (déjà dans le périmètre de sa fiche) |
| `Licences/` à la racine du dépôt (textes de licence) | aucun : ce dossier n'est pas dans la liste de D16 et ne contient pas de code |
| `CasaEngine.Compiler/` et `CasaEngine.DotNetCompiler/`, fichiers non lus | S07, sauf `CasaEngine.Compiler/Dialogue/` en S23 |

## Risks / Trade-offs

- [La production documente 31 systèmes et en revoit 33, ce qui dépasse ce qu'une session tient d'une traite] → `tasks.md` porte un statut par tâche et chaque tâche se termine par un commit : la session 3 reprend à la première tâche ⏳.
- [Les modèles du pilote se révèlent mal taillés pour d'autres systèmes] → la tâche d'arrêt laisse l'auteur corriger avant la production ; un écart découvert ensuite passe la tâche en ⚠️, il ne se contourne pas.
- [Le classement des 80 documents de `docs/engine/` vient de leurs en-têtes et de leurs titres] → la tâche de chaque système confirme le rôle de ses documents à la lecture complète ; un rôle qui change est noté dans le suivi.
- [Une revue en lecture seule rapporte un faux défaut] → chaque entrée porte sa preuve (`chemin:ligne`, citation) ; l'auteur tranche, rien n'est corrigé.
- [Le coordinateur déforme un constat en recopiant le rapport de revue dans l'audit] → il recopie les entrées sans les reformuler sur le fond, et la validation de la tâche compare le nombre d'entrées du rapport et du fichier.
- [Les inventaires de l'audit ne couvrent pas tout le code : chaque exploration liste ce qu'elle n'a pas ouvert] → la revue d'un système part de la fiche de l'annexe mais relit le dossier entier ; la passe transverse 6.1 cherche ce qui n'est rattaché à aucun système.
- [Le serveur MCP `casa-editor` ne se connecte pas, ou un sample ne s'ouvre pas en copie] → la tâche 1.10 le mesure avant le pilote ; faute de pilotage, les captures de l'éditeur deviennent des « captures manuelles à faire » (D7) et la valeur `editor` n'est pas écrite dans `Verification`.
- [Le changement `add-sprite-scale-rotation-tween` modifie le système pilote pendant le chantier] → les documents du pilote décrivent le code du commit cité par `Verified against` ; ce changement, quand il sera appliqué, mettra à jour les documents selon le cycle de vie (P10).
- [Une entrée d'audit de revue n'est pas réécrite une fois commitée, donc une erreur y reste] → une correction s'écrit dans le rapport global, qui cite l'entrée corrigée. Un défaut nouveau, lui, s'ajoute à l'audit (D26).
- [`NO-VERIFICATION` casserait `check-docs --strict` tant que tous les documents n'ont pas leur ligne] → option séparée jusqu'à la tâche 7.2 (P9).
- [`check-docs --strict` est lent : 28 minutes le 2026-12-22 sur cette machine, chargée par d'autres sessions] → il est lancé une fois par tâche, en arrière-plan, et son résultat est lu avant le commit ; l'option `--only` du script limite les contrôles par fichier quand la tâche ne touche que quelques documents.
- [Le plan cite des documents qui n'existent pas encore, ce que `check-docs` signale (`MISSING-DOC`)] → un document à créer est cité par son nom puis son dossier, jamais par son chemin complet (convention écrite dans `tasks.md`).

## Migration Plan

Aucune migration de code ni de données. L'ordre des tâches est l'ordre de mise en place : fondations, pilote, arrêt, production, revues sans guide, rapports globaux, vérification finale. Retour arrière : chaque tâche est un commit sur la branche du chantier ; rien n'est poussé ni fusionné sans demande de l'auteur.

## Open Questions

Ces questions ne changent ni l'approche ni le découpage des tâches.

- **Q1.** Tranchée le 2026-12-22 (D25) : l'ADR de la tâche 1.1 nomme `docs/editor/ui-screen-editor/` comme exception conservée.
- **Q2.** `docs/editor/README.md` décrit `editor-inspector.md` comme « Partial » alors que son en-tête dit « Implemented ». La tâche du système S28 tranchera par le code ; si le code ne tranche pas, la question reviendra à l'auteur.
- **Q3.** Le test en échec de la référence est consigné, pas corrigé. L'auteur veut-il le traiter hors de ce chantier avant la vérification finale, qui compare les résultats ?
- **Q4.** Les copies utilisateur des règles (`~/.claude/`, `~/.codex/`) ne sont pas modifiées par ce chantier. Si elles citent encore des rôles de Pilotfish, la correction revient à l'auteur.
