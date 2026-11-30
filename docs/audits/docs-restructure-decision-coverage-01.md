# Restructuration des documents : couverture des décisions, lot 01

Rapport de T3.1 ([docs-restructure-tasks.md](../tasks/docs-restructure-tasks.md)), référence `8db18fc9`.

| Plan | Tableau D | Décisions D dans le plan | Lignes D relevées | Décisions en route | Sans ADR |
|---|---|---|---|---|---|
| `CasaEngine_architecture_audit_tasks.md` | non | 0 | 0 | 5 | 5 (dont 1 architecture/format/API/backend) |
| `CasaEngine_architecture_refactor_tasks.md` | non | 0 | 0 | 8 | 8 (dont 8 architecture/format/API/backend) |
| `SCREEN_EDITOR_IMPLEMENTATION_TASKS.md` | non | 0 | 0 | 13 | 8 (dont 7 architecture/format/API/backend) |
| `ai-guidelines-tasks.md` | oui | 13 | 13 | 16 | 13 (dont 1 architecture/format/API/backend) |
| `architecture-editor-refacto-tasks.md` | non | 0 | 0 | 14 | 14 (dont 12 architecture/format/API/backend) |
| `asset-handles-tasks.md` | oui | 10 | 10 | 12 | 10 (dont 6 architecture/format/API/backend) |
| `audio-stereo-voices-mute-tasks.md` | oui | 4 | 4 | 6 | 5 (dont 2 architecture/format/API/backend) |
| `audit-verify-editor-ingame-separation.md` | non | 0 | 0 | 6 | 6 (dont 2 architecture/format/API/backend) |
| `casaengine-folder-hierarchy-audit-tasks.md` | non | 0 | 0 | 3 | 3 (dont 0 architecture/format/API/backend) |
| `casaengine-folder-hierarchy-refactor-tasks.md` | non | 0 | 0 | 13 | 4 (dont 2 architecture/format/API/backend) |
| `casaengine-material-architecture-refactor-tasks.md` | non | 0 | 0 | 6 | 6 (dont 3 architecture/format/API/backend) |
| `content-browser.md` | non | 0 | 0 | 10 | 10 (dont 8 architecture/format/API/backend) |
| `coroutines-v1-implementation-plan.md` | non | 0 | 0 | 11 | 2 (dont 1 architecture/format/API/backend) |

## `CasaEngine_architecture_audit_tasks.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | L'audit ne modifie pas l'architecture et ne casse pas le moteur (« Ne pas refactorer dans cette phase », section Contraintes et Règles de travail) : il audite, documente les écarts, puis génère des tâches de refactor. | SANS ADR (conduite de chantier) |
| E2 | Livrables : `docs/audits/CasaEngine_architecture_audit_report.md` (résumé exécutif, architecture observée, capacité d'intégration UI, écarts, risques, points forts, priorités, verdict Conforme / Partiellement conforme / Non conforme) et `docs/tasks/archive/CasaEngine_architecture_refactor_tasks.md`, ce dernier créé seulement si des modifications sont réellement nécessaires. | SANS ADR (conduite de chantier) |
| E3 | Architecture cible à vérifier : le moteur héberge un runtime UI externe ou semi-externe et distingue Screen (navigation), View (instance UI runtime) et Surface (cible de rendu), avec pipeline de composition explicite, routage d'input avec focus et mode modal, plusieurs vues, split-screen, world-space UI et panneaux d'éditeur ; modèle visé : `UIScreen`, `UIViewHost`, `UIView`, `UISurface`, `UIInputRouter`, `UICompositionService` (tâche 6.3). | SANS ADR (architecture/format/API/backend) |
| E4 | Chaque écart est classé bloquant / important / amélioration souhaitable, avec problème, impact, classes concernées, direction de refactor (tâche 9.1 et 9.2). | SANS ADR (conduite de chantier) |
| E5 | Format du fichier de refactor : petites tâches atomiques `CASA-ARCH-nnn` (contexte, objectif, fichiers, modification attendue, critères d'acceptation, dépendances). | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Aucun. Les neuf phases (tâches 1.1 à 9.3) sont des consignes d'audit sans statut dans le plan ; le plan de refactor produit est entièrement ✅ (voir la section suivante). Le triage ne contient pas de section pour ce plan.

## `CasaEngine_architecture_refactor_tasks.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | CASA-ARCH-001 : le runtime UI concret n'est plus choisi en dur dans `CasaEngineGame` ; la factory (`IUIViewRuntimeFactory`) est injectée depuis le composition root, MGUI restant le défaut. | SANS ADR (architecture/format/API/backend) |
| E2 | CASA-ARCH-002 : chemin standard joueur → vue → `UIView` (`AssignedViewId` de `PlayerController` synchronisé, `UIView` de la vue récupérable explicitement). | SANS ADR (architecture/format/API/backend) |
| E3 | CASA-ARCH-003 : chemin de vérité unique pour le dispatch clavier/souris par vue, runtime et éditeur, via `InputRouter` ; pas de logique concurrente de sélection de providers dans l'éditeur. | SANS ADR (architecture/format/API/backend) |
| E4 | CASA-ARCH-004 : contrat moteur unique de focus, capture et modalité (`KeyboardFocusViewId`, `ModalViewId`, `InputCaptureView`), règles de priorité explicites dans le code. | SANS ADR (architecture/format/API/backend) |
| E5 | CASA-ARCH-005 : chaîne world-space UI de bout en bout (`WorldUIComponent` : `UIView` rendue dans une `RenderTarget2D`, texture affichée dans le monde, état GPU restauré). | SANS ADR (architecture/format/API/backend) |
| E6 | CASA-ARCH-006 : accès gameplay standard à la `UIView` d'une vue, d'un joueur ou d'un panneau précis, fin du `FirstOrDefault(v => v.UIView != null)` dans les démos. | SANS ADR (architecture/format/API/backend) |
| E7 | CASA-ARCH-007 : navigation d'écrans (`GameScreenManager`) comme service runtime commun, avec au moins un cas réel (RPGDemo). | SANS ADR (architecture/format/API/backend) |
| E8 | CASA-ARCH-008 : contexte de services explicite passé aux factories et services UI critiques, pour réduire la dépendance aux statics moteur, compatible avec l'existant pendant la transition. | SANS ADR (architecture/format/API/backend) |

### Restes à faire et points ouverts

- Aucun. CASA-ARCH-001 à 008 sont toutes ✅ (statut « Terminé »). Le triage ne contient pas de section pour ce plan.

## `SCREEN_EDITOR_IMPLEMENTATION_TASKS.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | Ne pas éditer les instances runtime MGUI comme source de vérité : un document model dédié (`UIScreenDocument`, `UIScreenNode`, `UIScreenPropertyValue`) sans dépendance MGUI runtime. | ADR-0016 |
| E2 | La sérialisation XAML reste le format principal (parser `UIScreenXamlParser`, serializer `UIScreenXamlSerializer` déterministe, round-trip testé). | ADR-0016 |
| E3 | Preview runtime reconstruite entièrement depuis le document à chaque changement en v1 (3.3). | ADR-0016 |
| E4 | État d'édition centralisé dans `UIScreenEditorSession` (asset, document, dirty, sélection, preview), accès dispersés interdits (4.1). | ADR-0016 |
| E5 | Couches : Screen Asset, Screen Document Model, XAML Serializer/Parser, Runtime Preview Adapter, Editor Services, Editor UI (0.3) ; responsabilités Document / Runtime Preview / Editor UI / Serialization / Commands préservées. | SANS ADR (architecture/format/API/backend) |
| E6 | Nouveau type d'asset `UIScreenAsset` (1.1) ; asset UI screen intégré au système d'assets. | SANS ADR (architecture/format/API/backend) |
| E7 | Sélection par `DocumentNodeId` via `UIScreenSelectionService`, partagée hiérarchie, inspector, preview (5.1). | SANS ADR (architecture/format/API/backend) |
| E8 | Inspector piloté par descripteurs de propriétés (nom, catégorie, type, défaut, éditable) plutôt que codé contrôle par contrôle (6.1). | SANS ADR (architecture/format/API/backend) |
| E9 | Registre central des contrôles éditables et règles d'insertion par parent (7.1, 7.4). | SANS ADR (architecture/format/API/backend) |
| E10 | Toutes les modifications (propriétés, add/remove/reparent) passent par une pile de commandes execute/undo/redo stockée dans la session (8.1 à 8.3). | SANS ADR (architecture/format/API/backend) |
| E11 | Mode design-time explicite (flag global) et données mockées pour la preview (11.1, 11.2). | SANS ADR (architecture/format/API/backend) |
| E12 | Conduite : une tâche à la fois, un commit par tâche (certaines tâches groupées dans un commit : 4.1-4.2, 7.1-7.4, 8.1-8.4, 9.3+9.4, 10.1+10.2, 10.3+10.4), plan tenu à jour, tâches imprévues dans « Tâches découvertes ». | SANS ADR (conduite de chantier) |
| E13 | Le backlog post-v1 (preview incrémentale, bindings/styles/resources avancés, drag and drop avancé, templates réutilisables) est écrit dans `SCREEN_EDITOR_REFACTOR_TASKS.md` (12.3), hors du plan. | ADR-0016 (reports hors v1) |

### Restes à faire et points ouverts

- Aucun reste dans le plan : toutes les tâches 0.1 à 12.3 sont 🟢 ; la section « Tâches découvertes » est restée un gabarit vide (statut ⚪, « à compléter »).
- Suite suivie ailleurs : backlog post-v1 dans `docs/tasks/SCREEN_EDITOR_REFACTOR_TASKS.md` (actif dans `docs/tasks/README.md`). Le triage ne contient pas de section pour ce plan.

## `ai-guidelines-tasks.md`

- Tableau de décisions `D<n>` : oui (13 lignes)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | Outils cibles : Claude Code, GitHub Copilot (VS Code et agent cloud), tout outil lisant `AGENTS.md`. | ADR-0030 |
| D2 | Source unique = `AGENTS.md` en français ; `CLAUDE.md` = `@AGENTS.md` plus section « Claude Code » ; `.github/copilot-instructions.md` réduit à un pointeur ; pas d'APM. | ADR-0030 |
| D3 | L'agent committe seul après chaque tâche ; branche dédiée par chantier, jamais de commit sur `main` ; jamais de push sans demande. | ADR-0031 |
| D4 | Questions groupées au moment du plan, exécution autonome, arrêt et question sur blocage ⚠️. | ADR-0031 |
| D5 | Plan obligatoire dès plus d'un commit, dans `docs/tasks/`, modèle `docs/plan-template.md`, mise à jour du plan dans le commit de la tâche. | ADR-0031 |
| D6 | ADR dans `docs/decisions/`, un fichier par décision, format court en anglais, rétro-remplissage, audits en lecture seule. | ADR-0032 |
| D7 | `.github` : supprimer les fichiers dont le chantier est livré (`agents/engine-developer.md`), mettre à jour les autres. | ADR-0030 |
| D8 | Claude Code : tout ce qui est documenté (`.claude/settings.json`, `rules/`, `agents/`, `skills/`, hooks), pas de `.claude/commands/`. | ADR-0030 |
| D9 | Langue : français pour `AGENTS.md`, règles, agents, skills, plans ; anglais pour code, commits, docs de `docs/`, ADR ; traduction des 49 docs françaises dans un plan séparé. | ADR-0032 |
| D10 | Dérives d'index et docs périmées de l'audit corrigées dans ce chantier ; audits non modifiés. | SANS ADR (conduite de chantier) |
| D11 | Branche `ai-guidelines`, créée depuis `main`. | SANS ADR (conduite de chantier) |
| D12 | Sous-modules `MGUI/` et `NvgSharp/` hors périmètre. | SANS ADR (conduite de chantier) |
| D13 | Ne rien inventer : toute règle vient d'un fichier du dépôt, d'une réponse de l'auteur ou d'une doc officielle citée, sinon ⚠️ et question. | ADR-0031 |
| P1 | Build obligatoire avant ✅ (sinon 🧪 avec la raison) ; nommer les deux solutions `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln`. | SANS ADR (conduite de chantier) |
| P2 | Pas de rupture d'API publique sans demande explicite ; si inévitable, `[Obsolete]` ou surcharge, et signaler dans le rapport. | SANS ADR (architecture/format/API/backend) |
| P3 | Sample ou démo minimal obligatoire pour toute feature visible non triviale. | SANS ADR (conduite de chantier) |
| P4 | Délégation : conditions du dépôt reformulées avec les rôles globaux ; un agent sur Fable ne lance jamais un sous-agent héritant de Fable ; modèle explicite (haiku lecture, sonnet exécution, opus revue) ; agents de projet `model: sonnet` ; filet `CLAUDE_CODE_SUBAGENT_MODEL = "sonnet"` dans `.claude/settings.json`. | ADR-0031 |
| P5 | ADR : un fichier par décision, regroupement par thématique possible, nommage `NNNN-short-title.md` à quatre chiffres, index `docs/decisions/README.md`, statuts Proposed / Accepted / Superseded / Deprecated. | ADR-0032 |
| P6 | Écrire `docs/engine/animation2d-composed-format-v1.md` depuis le code (T5.4). | SANS ADR (conduite de chantier) |
| P7 | Réconciliation bornée des plans périmés `ui-integration.md` et `static-model-import-tasks.md` (T5.5). | SANS ADR (conduite de chantier) |
| P8 | Hook PowerShell `PreToolUse` (matcher `Bash`, sans filtre `if`) interdisant le commit sur `main` et `git push`, plus `permissions.deny` pour le push. | SANS ADR (conduite de chantier) |
| P9 | `.github/copilot-instructions.md` gardé comme pointeur de quelques lignes vers `AGENTS.md`. | ADR-0030 |
| P10 | Les 6 skills déplacés vers `.claude/skills/`, `.github/skills/` supprimé. | ADR-0030 |
| P11 | `.claude/agents/` miroir des 6 agents Copilot, `tools` traduits. | ADR-0030 |
| P12 | Format canonique des plans : titre `# Plan agent IA — <sujet>`, identifiants `T<phase>.<n>`, gabarit de tâche à cinq rubriques, sections ordonnées (T1.1). | SANS ADR (conduite de chantier) |
| E1 | O4 (T2.3) : champ `tools` des agents Copilot omis (liste d'identifiants non documentée par VS Code ; doc GitHub : omission = tous les outils). | SANS ADR (conduite de chantier) |
| E2 | T4.3 : regroupement par thématique, 32 fichiers ADR pour environ 190 décisions ; exclusions motivées (recommandations non tranchées, tâches de refactor, décisions de processus d'un chantier, questions ouvertes). | ADR-0032 (P5) |
| E3 | T5.5 : aucun des deux plans réconciliés n'est archivé (travail restant réel). | SANS ADR (conduite de chantier) |
| E4 | T5.3 : le constat `[dec-24]` ne corrige aucun fichier, le fichier en désaccord étant un audit en lecture seule. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Aucune tâche non ✅ : T0.1, T1.1 à T1.3, T2.1 à T2.6, T3.1, T3.2, T4.1 à T4.9, T5.1 à T5.5, T6.1 sont ✅ ; les critères 1 et 2 de T6.1 ont été vérifiés par l'auteur le 2026-09-06.
- O1 : le `CLAUDE.md` global de l'auteur cite un skill `baton-dispatch` introuvable `[rac-35]` ; hors dépôt, signalé seulement.
- O2 : traduction des 49 docs françaises de `docs/` en anglais, plan séparé ultérieur (D9) ; non démarrée selon l'ADR-0032.
- O3 : le `CLAUDE.md` global borne les questions posées à l'utilisateur `[rac-28]` et ne définit aucun statut de plan `[rac-32]` ; hors dépôt, signalé seulement.
- O4 : champ `tools` des agents Copilot omis, l'auteur peut restreindre plus tard avec des identifiants relevés dans VS Code (tranché en T2.3, voir E1).
- O5 : commentaire de code périmé `CasaEngine.Editor/GameEditor.cs:264` (`CasaGameRenderHost<Game1>`), correction C# à faire dans une tâche séparée.
- Risques consignés en T6.1 : règles par chemin et agents en deux exemplaires (`.github/` et `.claude/`) ; le hook ne couvre que l'outil Bash de Claude Code ; statuts d'implémentation des ADR rétro-remplis vérifiés par échantillon ; `Core.Parsing` et `Core.Threading` (ADR-0029) restent « not found ».

## `architecture-editor-refacto-tasks.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | Périmètre : `CasaEngine`, `CasaEngine.Editor`, `CasaEngine.EditorServices`, `CasaEngine.Launcher`, `CasaEngine.Demos`, `Projects/SandBoxGame`, `Editor` si nécessaire ; `CasaEngine.EditorUI` explicitement exclu ; pas de grand rewrite horizontal, formats de fichiers et comportements utilisateur conservés. | SANS ADR (conduite de chantier) |
| E2 | `CasaEngine` = runtime seul : chargement et lecture des assets, boucle de jeu, rendu, input, gameplay, physique, contrats runtime neutres. Interdits : référence directe à `GizmoTools`, services de création/suppression/renommage d'assets, sauvegarde authoring de `World`, `Entity`, `Material`, `AssetInfo`, état de session éditeur (`ProjectFileOpened`, sélection, layout, état gizmo). | SANS ADR (architecture/format/API/backend) |
| E3 | `CasaEngine.EditorServices` = couche authoring : project authoring, asset catalog mutable, writers et serializers éditeur, adaptation des objets runtime pour gizmos et sélection, état de session éditeur. Règle clé : tout ce qui sert à créer, sauver, renommer, supprimer, réimporter, sélectionner ou manipuler pour l'édition vit ici. | SANS ADR (architecture/format/API/backend) |
| E4 | `CasaEngine.Editor` = composition root éditeur : orchestration UI et panneaux, binding avec `EditorServices`, intégration `GizmoTools`, commandes utilisateur. | SANS ADR (architecture/format/API/backend) |
| E5 | `CasaEngine.EditorServices` est le projet de destination par défaut ; un nouveau projet d'authoring n'est créé que si `EditorServices` devient objectivement trop large ou crée une dépendance cyclique non résoluble (notes pour l'agent). | SANS ADR (architecture/format/API/backend) |
| E6 | ARCH-EDIT-002 : `CasaEngine.csproj` ne référence plus `GizmoTools` ; `ITransformableObject` reste la seule frontière côté moteur, l'adaptation gizmo se fait côté éditeur. | SANS ADR (architecture/format/API/backend) |
| E7 | ARCH-EDIT-003 : sélection et mutations éditeur sortent de `World` (vocabulaire « WithEditor » supprimé du runtime), via une façade éditeur dédiée. | SANS ADR (architecture/format/API/backend) |
| E8 | ARCH-EDIT-004 et 005 : `AssetCatalog` devient un registre runtime en lecture (`Load`, `Get`, `GetByFileName`, `AssetInfos`, éventuellement `IsLoaded`) ; `EditorAssetCatalogService` possède `Add`, `Remove`, `Rename`, `Save`, `Clear`, suppression disque et événements ; `AssetContentManager` devient un chargeur/cache runtime pur sans abonnement aux mutations. | SANS ADR (architecture/format/API/backend) |
| E9 | ARCH-EDIT-006 : `ProjectSettingsHelper` et `ProjectSettings` runtime seuls ; `ProjectFileOpened` quitte `ProjectSettings` et l'état du projet ouvert passe à `EditorProjectAuthoringService` ou à une session éditeur dédiée. | SANS ADR (architecture/format/API/backend) |
| E10 | ARCH-EDIT-007 à 009 : la sauvegarde authoring de `World`, `Entity`, composants, assets, materials et graphiques sort du runtime vers des serializers éditeur (`EditorWorldWriter`, `EditorEntityWriter`, `EditorEntityJsonSerializer`, `EditorAssetJsonSerializer`, `EditorJsonSaveHelper`) ; direction de dépendance : l'éditeur sérialise, le runtime charge ; `JsonSaveExtensions.Editor.cs` exclu de `CasaEngine.csproj`. | SANS ADR (architecture/format/API/backend) |
| E11 | Compatibilité des formats `.world`, `.entity`, `AssetInfos.json` et des assets existants conservée. | SANS ADR (architecture/format/API/backend) |
| E12 | Une API `Save` qui sert à une vraie persistance runtime est conservée, renommée ou documentée clairement pour ne plus être confondue avec la sauvegarde d'assets. | SANS ADR (architecture/format/API/backend) |
| E13 | ARCH-EDIT-010 à 012 : les `#if EDITOR` du runtime partagé sont remplacés par des services ou policies (`GameplayExecutionPolicy`, `EngineRuntimeContext`) ; `IGameplayProxy.Save` retiré du contrat ; `EditorServices`, `Editor` et `SimpleEditor` ne définissent plus `EDITOR`. | SANS ADR (architecture/format/API/backend) |
| E14 | Conduite : une tâche à la fois, un commit par tâche, statut avant et après, validations ciblées et bornées, statut ⛔ avec description du blocage ; ordre : dépendances d'abord, puis authoring, puis derniers `#if EDITOR`. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- ARCH-EDIT-001 reste ⬜ (À faire) : sortir `GizmoComponent`, `AxisComponent`, `GridComponent` (`CasaEngine/Framework/Game/Components/Editor/`) vers `CasaEngine.EditorServices` ou `CasaEngine.Editor`, plus aucun namespace `Framework.Game.Components.Editor` dans `CasaEngine` ; validation `dotnet build CasaEngine.Editor/CasaEngine.Editor.csproj -c Debug`.
- ARCH-EDIT-002 à 012 sont ✅ (état noté le 2026-03-20 par le plan). Aucun point ouvert nommé ; le triage ne contient pas de section pour ce plan.

## `asset-handles-tasks.md`

- Tableau de décisions `D<n>` : oui (10 lignes)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | Une seule instance par id de ressource pour tout le jeu ; les catégories deviennent à terme des portées propriétaires au-dessus de ce cache unique. | ADR-0036 |
| D2 | Le XAML désigne une police par son nom de famille (`FontFamily="font3"`), résolu par le registre du jeu. | ADR-0036 |
| D3 | Une interface qui survit aux changements de monde est un chantier séparé. | ADR-0036 |
| D4 | Pas de portée « Session » : handles comptés et libération différée, les détenteurs sont les objets qui utilisent la ressource. | ADR-0036 |
| D5 | Libération des ressources à 0 au tout début de chaque changement de monde, avant le `Clear` de l'ancien, plus `CollectUnreferenced()` explicite. | ADR-0036 |
| D6 | Le jeu charge la police par l'API du moteur seulement quand un objet qui l'utilise existe : jamais au lancement ni à l'écran titre. | SANS ADR (conduite de chantier) |
| D7 | Les portées par carte sont un chantier séparé. | ADR-0036 |
| D8 | MGUI gagne `RemoveStaticFont`, sur une branche créée depuis `fbd6280` (`develop`) ; la référence enregistrée ici avance d'autant. | ADR-0036 |
| D9 | Pas de démo moteur : la preuve visible est la recette en jeu du portage Alundra (tranche D5.f du plan parent). | ADR-0036 |
| D10 | L'écran qui utilise une police la prend à sa construction et la rend à sa destruction. | SANS ADR (conduite de chantier) |
| P1 | `Load<T>(id)` en catégorie par défaut avec `cache: true` partage l'instance d'`Acquire<T>` et l'épingle (jamais collectée) ; les autres catégories, `cache: false` et `LoadFromFile` inchangés. | ADR-0036 |
| P2 | `Unload(category)` et `UnloadAll()` ne libèrent jamais une ressource qui a encore des handles vivants. | ADR-0036 |
| P3 | `CollectUnreferenced()` boucle jusqu'à point fixe (une dépendance rendue par une ressource libérée l'est dans le même appel) et rend le nombre de ressources libérées. | SANS ADR (architecture/format/API/backend) |
| P4 | La collecte du début de changement de monde couvre `SetWorldToLoad(string)` et `SetWorldToLoad(World)`, jamais `RestoreWorld`. | SANS ADR (architecture/format/API/backend) |
| P5 | Le registre pousse dans un moteur de texte nouvellement attaché les seules polices tenues ; une police en attente reprise est repoussée dans les moteurs attachés ; une police collectée en est retirée. | SANS ADR (architecture/format/API/backend) |
| P6 | Une page de `.fnt` se résout relativement au dossier du `.fnt`, séparateurs du catalogue (`\`), par `RuntimeContext.ResolveAssetInfoByFileName` ; page introuvable = exception qui nomme le `.fnt` et la page. | ADR-0036 |
| P7 | `RemoveStaticFont` empêche les résolutions futures mais ne touche pas un `MGTextBlock` qui a déjà résolu la police ; contrat : qui affiche une police la tient. | SANS ADR (architecture/format/API/backend) |
| P8 | Deux entrées au rapport des manques MGUI : G5 (pas d'API pour retirer une police, fermé par T1.1) et G6 (`FontFamily` inconnu ignoré sans message, consigné non corrigé). | ADR-0036 |
| E1 | T2.1 : `Acquire<Entity>` lève une exception (une entité s'instancie à chaque usage) ; une entrée épinglée sans bail retirée par `Unload` perd aussi ses entrées de nom. | SANS ADR (architecture/format/API/backend) |
| E2 | T2.2 : la condition de collecte est `HasPendingWorldLoad` (existante) ; un constructeur interne de `GameManager` reçoit le gestionnaire de ressources pour le rendre testable sans `CasaEngineGame`. | SANS ADR (architecture/format/API/backend) |
| E3 | T3.1 et T3.2 : la construction de la texture et de la police et l'attachement par `UIRoot` exigent un `GraphicsDevice` ou un runtime MonoGame, non testés en unitaire, prouvés par la recette D5.f. | SANS ADR (conduite de chantier) |
| E4 | Clôture : quatre remarques P4 (A1 à A4) reportées, merge de `chantier/asset-handles` laissé à l'auteur (O2). | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Aucune tâche non ✅ : T0.1, T1.1, T1.2, T2.1, T2.2, T3.1, T3.2, T4.1 sont ✅.
- O2 : le merge de `chantier/asset-handles`, ici et dans MGUI, et celui de la branche MGUI dans `develop`, restent une décision de l'auteur ; la recette en jeu D6 du plan parent reste à l'auteur (triage).
- A1 (P4) : le journal du harnais lit la famille déclarée, ce sont les captures qui prouvent le rendu.
- A2 (P4) : deux polices de même `face` se retirent l'une l'autre à la libération ; cas inexistant aujourd'hui.
- A3 (P4) : `Unload("default")` laisse une page de police en attente jusqu'à la collecte suivante ; `Unload` n'est appelé nulle part.
- A4 (P4) : `Texture.Dispose` libère une `Texture2D` partagée, antérieur au chantier et hors du chemin des polices.
- Hors périmètre nommés : portées par carte et migration des appelants de `Load<T>` vers des handles (D7), interface survivant aux changements de monde (D3) et crochet de destruction dans `IUIScreen`, chargement asynchrone et multi-thread, correction de G6, démo moteur (D9).
- Échec préexistant hors périmètre signalé : `EditorControlTemplateAssetLoadingTests.EditorThemeAsset_Disables_Docking_Accent_Bars` (`Collapsed` attendu, `Hidden` obtenu).
- Suite : [asset-handles-migration-tasks.md](../tasks/asset-handles-migration-tasks.md) (plan actif, d'après le triage).

## `audio-stereo-voices-mute-tasks.md`

- Tableau de décisions `D<n>` : oui (4 lignes)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | Voix stéréo logicielle : le moteur garde les échantillons mono et nourrit une voix stéréo en flux, gains G/D appliqués à l'échantillon. | ADR-0039 |
| D2 | Fréquence d'origine dans 8 000 à 48 000 Hz, sinon rééchantillonnage entier ; tampons d'environ 20 ms, file cible de 3, au plus 3 tampons par voix et par `Update`. | ADR-0039 |
| D3 | `MonoGameAudioClip` garde le PCM 16 bits des WAV mono chargés par `SoundEffectLoader`. | ADR-0039 |
| D4 | Son coupé = `ProjectSettings.IsAudioMuted`, écrit seulement s'il est vrai, appliqué au bus `Master` par le runtime à la construction d'`AudioSystemComponent` et par un abonné de l'éditeur à `ProjectLoaded` ; pas d'interface. | ADR-0040 |
| E1 | Mutations en vrai : chaque mutation listée remplace un extrait de production, builde, lance le filtre de tests, rend le fichier à l'octet et doit faire tomber au moins un test. | SANS ADR (conduite de chantier) |
| E2 | T2, P2 corrigé : l'unique arrondi se fait après le gain, en double précision (les lectures rendent un `double`). | ADR-0039 |
| E3 | T2 : le repli du chargeur ne capture plus que `NotSupportedException` et `InvalidDataException` (AGENTS.md §9.10). | SANS ADR (architecture/format/API/backend) |
| E4 | T3 : l'abonné lit l'instance de l'émetteur de `ProjectLoaded`, `GameSettings.ProjectSettings` (`FromGlobals` enveloppe la même) ; le setter `IsMuted` met à jour les deux instances si elles diffèrent. | SANS ADR (architecture/format/API/backend) |
| E5 | T3 : l'absence de test de nullité sur `AudioSystemComponent` dans `GameEditor` reclassée P4 (scénario inatteignable) ; test ajouté par cohérence. | SANS ADR (conduite de chantier) |
| E6 | Clôture : remarques O1 (P3) et O2 (P4) du vérificateur reportées. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Aucune tâche non ✅ : T1, T2, T3 sont ✅ (T3 validé en direct par l'auteur le 2026-09-26, recette T5.3 du plan parent).
- O1 (P3, reporté) : `GetVoiceStereoGains` interroge seulement l'entrée du mélangeur sans demander au service si la voix vit encore ; après `Stop`, `StopAll` ou `StopVoicesOwnedBy` il rend encore `true` et les anciens gains jusqu'au `Update` suivant, après `Dispose` pour toujours ; correctif possible : tester `AudioService.IsAlive` dans `GetVoiceStereoGains` et `SetVoiceStereoGains`, avec un test avant `Update` et après `Dispose`.
- O2 (P4, reporté) : dans une session d'éditeur normale, `EditorProjectAudioMuteSync` s'abonne pendant le premier `ProjectLoaded` et manque cet événement (comportement juste, le constructeur d'`AudioSystemComponent` applique le réglage) ; la phrase « à chaque `ProjectLoaded` » est un peu inexacte.
- Hors périmètre : points de boucle, pitch sur les voix stéréo, enveloppes ADSR, 3D ; interface pour le son coupé, persistance des volumes de bus ; changement de MGUI.
- Triage : O1 (P3) et O2 (P4) reportés, consommateur plan parent `docs/plan-audio-mix-exact-muet.md` (T1.1 à T1.4).

## `audit-verify-editor-ingame-separation.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | L'audit ne refactore pas (« Do not perform large refactors during this audit task ») : il inspecte le code et produit un fichier d'actions de suivi pour un futur agent ; changements non fonctionnels seulement s'ils sont nécessaires à l'audit. | SANS ADR (conduite de chantier) |
| E2 | Livrable unique : `docs/audits/editor-runtime-separation-audit-report.md`, structure imposée (résumé, projets, racines de composition, inventaire des `#if EDITOR`, constats par catégorie, sévérités, architecture cible, liste d'actions, stratégie de commit, risques, annexe). | SANS ADR (conduite de chantier) |
| E3 | Définition de la bonne séparation : côté runtime, chargement des assets, exécution du monde, rendu, gameplay, UI runtime, chargement/sérialisation runtime ; côté éditeur, authoring, sauvegarde, import/réimport, inspecteurs, gizmos, outils de viewport, panneaux, métadonnées, undo/redo, commandes, outils de base d'assets ; préférer projets/assemblies séparés, interfaces, services, objets nuls, implémentations éditeur explicites ; éviter l'éditeur dans les classes runtime, les `#if EDITOR` partout, les classes mêlant load/save/edit, les références runtime vers éditeur. | SANS ADR (architecture/format/API/backend) |
| E4 | Sévérités : Critical (isolation runtime bloquée ou direction de dépendance fausse), High, Medium, Low, plus une catégorie par constat (Build/configuration, Project structure, Asset pipeline, Rendering, UI, Serialization, Services/DI, Input, Tooling, Naming/organization). | SANS ADR (conduite de chantier) |
| E5 | Architecture cible pragmatique et incrémentale, sans réécriture : séparation runtime/éditeur, projets partagés, responsabilités déplacées vers des assemblies éditeur, interfaces de service, `#if` restants acceptables, racines de composition séparées. | SANS ADR (architecture/format/API/backend) |
| E6 | Stratégie pour le futur agent : un commit par petite tâche ; ordre : nettoyage des dépendances, séparation des racines de composition, extraction de l'écriture d'assets, extraction de services éditeur, retrait des `#if EDITOR` inutiles, validation ; la direction de dépendance est nettoyée avant les déplacements de comportement ; changements risqués isolés dans des commits dédiés. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Aucun. Le plan est un cahier des charges d'audit (tâches 1 à 14) sans statut par tâche. Le triage ne contient pas de section pour ce plan.

## `casaengine-folder-hierarchy-audit-tasks.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | L'audit de `CasaEngine/Core`, `Engine`, `Framework` ne refactore pas le code ; les constats sont reliés à des dossiers et fichiers réels et le rapport doit être exploitable par un futur agent de refactor. | SANS ADR (conduite de chantier) |
| E2 | Livrables : `docs/audits/CasaEngine_folder_hierarchy_audit_report.md` et `docs/tasks/archive/casaengine-folder-hierarchy-refactor-tasks.md` ; la phase suivante est un refactor piloté par backlog. | SANS ADR (conduite de chantier) |
| E3 | Axes de contrôle : noms de dossiers ambigus (`Helpers`, `Game`, `GameFramework`, `Graphics`, `GUI`, `Debugger`, `Graphics2D`) ou peu homogènes (`Maths`, `Parser`, `Reinforcement Learning`), dossier contre namespace, classes à la racine de `Framework`, dépendances montantes `Core -> Engine -> Framework`. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Aucun. Les huit éléments du statut d'exécution sont ✅ Done ; le triage ne contient pas de section pour ce plan.

## `casaengine-folder-hierarchy-refactor-tasks.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | Règles de travail : une sous-tâche par commit, pas de rupture d'API sans compatibilité, la solution compile entre deux sous-phases, commencer par les corrections de structure sans impact fonctionnel. | SANS ADR (conduite de chantier) |
| E2 | Ordre conseillé : HIER-001, 002, 003, 004, 005, 007, 006, 008, 009, 010, 011. | SANS ADR (conduite de chantier) |
| E3 | HIER-001 : plus aucune dépendance montante `Engine -> Framework` ; `Engine/Primitives2D/Primitive2D.cs` utilise des noms de paramètres d'effet locaux (`PrimitiveEffectParameterNames`). | ADR-0028 |
| E4 | HIER-002 : les tests `Packing` quittent `CasaEngine/Core/Packing` pour `CasaEngine.Tests/Packing`, anciens namespaces `CasaEngineCommon.Packing` supprimés. | SANS ADR (architecture/format/API/backend) |
| E5 | HIER-003 : dossiers et namespaces alignés, compatibilité des namespaces conservés documentée dans `docs/audits/CasaEngine_folder_hierarchy_namespace_compatibility.md`. | ADR-0029 |
| E6 | HIER-004 : `Framework/Game` vers `Application`, `GameFramework` vers `Gameplay`, `GUI` vers `UI`, `Debugger` vers `Debug`. | ADR-0029 |
| E7 | HIER-005 : dans `Core`, `Maths` vers `Math`, `Parser` vers `Parsing`, `Log` vers `Logging`, `MultiThreading` vers `Threading`, `Helpers` éclaté en catégories puis supprimé. | ADR-0029 |
| E8 | HIER-006 : `Framework/Materials` segmenté en `Authoring`, `Compilation`, `Definitions`, `Runtime`, `Serialization`. | ADR-0029 |
| E9 | HIER-007 : `Graphics` vers `Rendering/Models`, `Graphics/Shapes` vers `Rendering/Geometry`, `Graphics2D` vers `Rendering/Draw2D` ; `Rendering` garde pipeline, vues, surfaces, passes, shaders. | ADR-0029 |
| E10 | HIER-008 : `ObjectBase.cs` vers `Framework/Common`, `Constants.cs` vers `Framework/Configuration`, `Project` vers `Framework/Configuration/Project`. | ADR-0029 |
| E11 | HIER-009 : modules IA non centraux regroupés sous `AI/Algorithms`, `Reinforcement Learning` renommé `ReinforcementLearning` ; `Messaging`, `Navigation`, `Pathfinding`, `StateMachines` restent côté runtime. | SANS ADR (architecture/format/API/backend) |
| E12 | HIER-010 : `World`, `Transform`, `SpacePartitioning`, `Entities` regroupés sous `Framework/Scene`, `Octree` sous `Framework/Scene/Spatial/Octree`. | ADR-0029 |
| E13 | HIER-011 : le split par assemblies (`CasaEngine.Core`, `Engine`, `Runtime`) est évalué dans `docs/audits/CasaEngine_layering_project_split_evaluation.md` mais pas exécuté, pour séparer la réorganisation de dossiers d'un chantier MSBuild plus risqué. | ADR-0028 |

### Restes à faire et points ouverts

- Aucun. HIER-001 à HIER-011 sont ✅ Done. Le split par assemblies (HIER-011) est volontairement différé, voir ADR-0028 ; le triage ne contient pas de section pour ce plan.

## `casaengine-material-architecture-refactor-tasks.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | Le plan, exploratoire, n'est plus la source de vérité du backlog ; il est conservé comme note d'orientation long terme, toute nouvelle tâche d'architecture repart de l'état final documenté (`docs/engine/materials-workflow.md`) ; une partie importante a été livrée par `material-shader-deep-audit-tasks.md` (contrat de capacités, registre extensible, compilation extensible, draw path compilé) et `material-system-modernization-tasks.md` (migration authoring/runtime, intégration éditeur/runtime). | SANS ADR (conduite de chantier) |
| E2 | Objectif d'architecture : remplacer les checks de type par un contrat de capacités et de sémantiques material, rendre le registre de définitions de materials extensible, introduire un descripteur runtime stable entre l'authoring et le draw path, en gardant la compatibilité avec le pipeline actuel pendant la migration. | SANS ADR (architecture/format/API/backend) |
| E3 | Toute modification du moteur est accompagnée d'une démo dans `CasaEngine.Demos` et de tests dans `CasaEngine.Tests`. | SANS ADR (conduite de chantier) |
| E4 | Pas de rupture brutale d'API : adaptateurs, fallbacks ou chemins de compatibilité ; les nouvelles abstractions sont neutres vis-à-vis de RacingGame et n'encodent aucun indice ni heuristique de contenu spécifique. | SANS ADR (architecture/format/API/backend) |
| E5 | Conduite : une tâche à la fois, un commit entre chaque tâche avec la mise à jour du statut, statuts `⏳ Todo`, `🚧 In progress`, `✅ Done`, `🧪 Needs testing`, `⚠️ Blocked` ; validation minimale par tâche (build `CasaEngine.Editor.MonoGame.sln`, build des démos, tests bornés par filtre). | SANS ADR (conduite de chantier) |
| E6 | Ordre en quatre phases : 1 contrat de capacités et sémantiques, 2 remplacement progressif des checks de type dans le renderer (`RenderFeatureResolver`, `EffectiveShaderResolver`, politique de technique côté shader), 3 registre extensible (`MaterialCompiler` pluggable par définition, éditeur consommant le registre), 4 descripteur runtime stable (produit par `MaterialCompiler`, consommé par les resolvers et le draw path statique). | SANS ADR (architecture/format/API/backend) |

### Restes à faire et points ouverts

- Les 18 tâches du plan sont restées ⏳ dans ce plan : T01.01, T01.02, T01.03, T01.04 (contrat de sémantiques et de capacités, adaptation de `LitDiffuseMaterial`, `UnlitTextureMaterial`, `Material`, démo) ; T02.01, T02.02, T02.03, T02.04 (`RenderFeatureResolver`, `EffectiveShaderResolver`, politique de technique, démo) ; T03.01, T03.02, T03.03, T03.04, T03.05 (registre extensible, `MaterialCompiler` pluggable, éditeur, démo et tests) ; T04.01, T04.02, T04.03, T04.04, T04.05 (descripteur runtime stable, compilation, resolvers, draw path statique, tests). Selon l'en-tête du plan, une partie importante de ce contenu est livrée par les deux plans archivés cités en E1 ; le plan ne dit pas tâche par tâche lesquelles.
- Le triage ne contient pas de section pour ce plan.

## `content-browser.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | Le Content Browser (inspiré d'Unity et d'Unreal) est implémenté dans le moteur de jeu avec les contrôles MGUI existants, pas dans MGUI lui-même. | SANS ADR (architecture/format/API/backend) |
| E2 | Correspondance des contrôles : arborescence `MGTreeView`, grille `MGUniformGrid` + `MGImage` + `MGTextBlock`, liste détaillée `MGListView<T>`, séparateur `MGGrid` + `MGGridSplitter`, recherche `MGTextBox`, menus `MGContextMenu`, infobulles `MGToolTip`, layout `MGDockPanel`. | SANS ADR (architecture/format/API/backend) |
| E3 | Prérequis : les tâches de `update-mgui.md` (framework drag-and-drop, navigation clavier TreeView/ListBox/ListView, tri des colonnes de `ListView`) sont complétées avant ce plan. | SANS ADR (conduite de chantier) |
| E4 | Composés à la main côté moteur : breadcrumb (`MGStackPanel` + `MGButton`), renommage en place (overlay `MGTextBox`), vue tuiles par `MGUniformGrid` faute de WrapPanel. | SANS ADR (architecture/format/API/backend) |
| E5 | Structure `ContentBrowser/` (Models, Views, Controls, DragDrop, Services) ; modèle `ContentItem` (`INotifyPropertyChanged`, type déduit de l'extension, enum `ContentItemType`) ; interface commune `IContentView` implémentée par `GridView` et `DetailView`. | SANS ADR (architecture/format/API/backend) |
| E6 | Drag-and-drop par `MGElement.DoDragDrop` : effet `Move` par défaut, `Copy` avec Ctrl, interdiction de déposer un dossier dans lui-même ou dans un sous-dossier, et au même emplacement. | SANS ADR (architecture/format/API/backend) |
| E7 | Opérations fichiers par `FileOperationService` (créer, supprimer, renommer, déplacer, copier, importer) avec mise à jour du modèle, erreurs en fenêtre `MGWindow` modale, `FileSystemWatcher` pour les changements externes. | SANS ADR (architecture/format/API/backend) |
| E8 | Cache de thumbnails `ThumbnailCache` : LRU d'environ 500 entrées, chargement asynchrone avec placeholder, thumbnails de 128x128 pour les textures, chargement paresseux des éléments visibles, invalidation par `FileSystemWatcher`. | SANS ADR (architecture/format/API/backend) |
| E9 | API publique : `ContentBrowserConfig`, `ContentBrowserEvents` (`FileSelected`, `FileOpened`, `FileDeleted`, `FileRenamed`, `FileMoved`, `SelectionChanged`) et extension des menus contextuels par `RegisterContextMenuExtension`. | SANS ADR (architecture/format/API/backend) |
| E10 | Conduite : l'agent commite après chaque tâche complétée, 16 tâches ordonnées par dépendances. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Aucun. Les tâches 1 à 16 sont toutes ✅ ; le triage ne contient pas de section pour ce plan.
- Remarque de cohérence interne du plan : la tâche 10 crée `ContentBrowser/DragDrop/ContentDragHandler.cs` alors que le schéma d'architecture final nomme `DragDropManager.cs`.
- `update-mgui.md`, cité comme prérequis, n'est présent ni dans `docs/tasks/` ni dans `docs/tasks/archive/`.

## `coroutines-v1-implementation-plan.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | Coroutines V1 attachées au `World` : un `CoroutineManager` par monde, coroutines de gameplay détruites avec leur `World` (section « Decisions V1 validees » de `docs/engine/coroutines_specifications.md`). | ADR-0021 |
| E2 | `FrameTime` (`DeltaTime`, `UnscaledDeltaTime`, `TotalTime`, `UnscaledTotalTime`, `TimeScale`, `FrameIndex`) remplace le `float elapsedTime` ; `World.Update(float)` reste compatible et délègue vers `World.Update(FrameTime)`. | ADR-0021 |
| E3 | Pause par `TimeScale = 0` : `WaitForSeconds` ne progresse pas, `WaitForSecondsRealtime` progresse. | ADR-0021 |
| E4 | Ownership : arrêt des coroutines d'une entité sur `Entity.Destroy()` et au retrait effectif du `World`, d'un composant sur `Detach()`, du monde sur `World.Clear()`. | ADR-0021 |
| E5 | `CoroutineHandle` structuré (`ManagerId`, `Slot`, `Generation`), handle obsolète jamais confondu avec une nouvelle coroutine. | ADR-0021 |
| E6 | `yield return CoroutineHandle` attend la coroutine ciblée (même manager seulement) ; handle terminé ou arrêté reprend immédiatement ; handle invalide = avertissement ou exception selon le mode debug. | ADR-0021 |
| E7 | Exception dans une coroutine : journalisée avec nom et owner, arrête seulement la coroutine fautive ; mode debug strict configurable. | ADR-0021 |
| E8 | Phase unique `Update` en V1. | ADR-0021 |
| E9 | API de debug (`CoroutineDebugInfo`, `GetActiveCoroutines()`) sans fenêtre éditeur obligatoire. | ADR-0021 |
| E10 | Adaptations au code existant : chemin réel `CasaEngine/Framework/Scripting/Coroutines` (pas de projet `CasaEngine.Framework` séparé), composants = `EntityComponent`, `World.Update(float)` conservé. | SANS ADR (architecture/format/API/backend) |
| E11 | Conduite : mise à jour du statut après chaque tâche, commit séparé par tâche, changements non liés du workspace exclus, un test ciblé par tranche de code, build de solution avant de finir. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Aucun. Les tâches 1 à 7 sont toutes ✅ ; le plan ne nomme aucun point ouvert ; le triage ne contient pas de section pour ce plan.

## Seconde lecture des plans `sans tableau D`

Lecture indépendante des dix plans sans tableau de décisions, originaux contre sections ci-dessus. Les numéros de ligne sont ceux de l'original (`git show 8db18fc9:docs/tasks/archive/<fichier>`). Rien d'omis pour `CasaEngine_architecture_refactor_tasks.md`, `audit-verify-editor-ingame-separation.md`, `casaengine-folder-hierarchy-audit-tasks.md` et `casaengine-folder-hierarchy-refactor-tasks.md`. Aucune tâche non terminée omise. Compléments relevés :

- `CasaEngine_architecture_audit_tasks.md`, L87-93 : la cible « hébergement d'un runtime UI » liste timing, input brut, viewport, render targets, textures et fonts, ordre de composition, services d'éditeur. L109-113 : types de surfaces visés, backbuffer principal, viewport de caméra, render target, panneau d'éditeur, texture monde 3D.
- `SCREEN_EDITOR_IMPLEMENTATION_TASKS.md`, L17 : « faire coexister le futur éditeur avec l'éditeur CasaEngine existant ». L90 : « définir les dépendances autorisées entre couches ». L771 : « Ne pas coupler l'éditeur à un seul screen concret. » L106 : « prévoir l'extensibilité pour thème / résolution preview / ressources ». L379 : « permettre extensibilité par type de contrôle ».
- `architecture-editor-refacto-tasks.md`, L312 (ARCH-EDIT-008, état du 2026-03-20) : « les surfaces publiques restantes jettent une exception explicite quand elles sont appelées hors de `CasaEngine.EditorServices` ».
- `casaengine-material-architecture-refactor-tasks.md`, L196-197 (T04.01) : « Introduire un objet runtime stable portant shader effectif, features, textures par semantique, constantes material et render states. » et « Eviter qu'il soit trop couple a un shader unique ou a une classe material concrete. »
- `content-browser.md`, L417 : « Supporter les icônes personnalisées via `ContentBrowserConfig` ». L56-58 : `FileSystemScanner.cs`, `ContentItem ScanDirectory(string rootPath)`, `void Refresh(ContentItem directory)`. L376-381 : champs de `ContentBrowserConfig`, `ExcludedExtensions`, `ExcludedDirectories`, `ThumbnailSize`, `DefaultViewMode`, `ShowHiddenFiles`.
- `coroutines-v1-implementation-plan.md`, L53-56 : `FrameTime` dans `CasaEngine.Core.Time`, fabriques depuis `GameTime` et depuis `float elapsedTime`, helpers de `GameTimeHelper` conservés. L69-73 : `CoroutineUpdateContext`, `ICoroutineManager`, `StartCoroutine`, `StopCoroutine`, `StopAllCoroutines`, `IsRunning`, fin naturelle, `yield return null`. L86-91 : `ICoroutineInstruction`, `WaitForFrames`, `WaitUntil`, `WaitWhile`. L127 : « Ajouter nommage via overload ou setter selon compatibilité minimale. »

## ADR de rattrapage

Décision de l'auteur du 2026-11-30 : une ADR `Proposed` par plan reprend ses lignes `SANS ADR (architecture/format/API/backend)`. Les lignes `SANS ADR (conduite de chantier)` ne deviennent pas des ADR.

| Plan | ADR | Lignes reprises |
|---|---|---|
| `CasaEngine_architecture_audit_tasks.md` | [ADR-0166](../decisions/0166-backfill-casaengine-architecture-audit.md) | 1 |
| `CasaEngine_architecture_refactor_tasks.md` | [ADR-0167](../decisions/0167-backfill-casaengine-architecture-refactor.md) | 8 |
| `SCREEN_EDITOR_IMPLEMENTATION_TASKS.md` | [ADR-0168](../decisions/0168-backfill-screen-editor-implementation.md) | 7 |
| `ai-guidelines-tasks.md` | [ADR-0169](../decisions/0169-backfill-ai-guidelines.md) | 1 |
| `architecture-editor-refacto-tasks.md` | [ADR-0170](../decisions/0170-backfill-architecture-editor-refacto.md) | 12 |
| `asset-handles-tasks.md` | [ADR-0171](../decisions/0171-backfill-asset-handles.md) | 6 |
| `audio-stereo-voices-mute-tasks.md` | [ADR-0172](../decisions/0172-backfill-audio-stereo-voices-mute.md) | 2 |
| `audit-verify-editor-ingame-separation.md` | [ADR-0173](../decisions/0173-backfill-audit-verify-editor-ingame-separation.md) | 2 |
| `casaengine-folder-hierarchy-refactor-tasks.md` | [ADR-0174](../decisions/0174-backfill-casaengine-folder-hierarchy-refactor.md) | 2 |
| `casaengine-material-architecture-refactor-tasks.md` | [ADR-0175](../decisions/0175-backfill-casaengine-material-architecture-refactor.md) | 3 |
| `content-browser.md` | [ADR-0176](../decisions/0176-backfill-content-browser.md) | 8 |
| `coroutines-v1-implementation-plan.md` | [ADR-0177](../decisions/0177-backfill-coroutines-v1.md) | 1 |
