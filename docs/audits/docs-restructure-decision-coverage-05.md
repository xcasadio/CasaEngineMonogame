# Restructuration des documents : couverture des décisions, lot 05

Rapport de T3.1 ([docs-restructure-tasks.md](../tasks/docs-restructure-tasks.md)), référence `8db18fc9`.

| Plan | Tableau D | Décisions D dans le plan | Lignes D relevées | Décisions en route | Sans ADR |
|---|---|---|---|---|---|
| `entity-asset-remote-tasks.md` | oui | 8 | 8 | 31 | 20 (dont 6 architecture/format/API/backend) |
| `field-move-to-contact-tasks.md` | oui | 4 | 4 | 8 | 5 (dont 0 architecture/format/API/backend) |
| `forward-lighting-shadows-plan.md` | non | 0 | 0 | 11 | 11 (dont 9 architecture/format/API/backend) |
| `iris-fix-integration-tasks.md` | oui | 3 | 3 | 4 | 7 (dont 0 architecture/format/API/backend) |
| `known-defects-gltf-alpha-probe-tasks.md` | oui | 5 | 5 | 8 | 13 (dont 7 architecture/format/API/backend) |
| `light-component-editor-visualization-tasks.md` | non | 0 | 0 | 9 | 9 (dont 7 architecture/format/API/backend) |
| `light-component-implementation-plan.md` | non | 0 | 0 | 9 | 9 (dont 7 architecture/format/API/backend) |
| `material-inspector-stability-plan.md` | non | 0 | 0 | 5 | 5 (dont 4 architecture/format/API/backend) |
| `material-preview-physics-isolation-plan.md` | non | 0 | 0 | 4 | 4 (dont 2 architecture/format/API/backend) |
| `material-shader-deep-audit-tasks.md` | non | 0 | 0 | 15 | 14 (dont 13 architecture/format/API/backend) |
| `material-system-modernization-tasks.md` | non | 0 | 0 | 10 | 8 (dont 7 architecture/format/API/backend) |

Notes de lecture : pour les plans à tableau D, « Décisions en route » compte les lignes relevées en plus de D (P, S3, E) ; « Sans ADR » compte toutes les lignes sans ADR, D comprises (pour `entity-asset-remote-tasks.md`, P6 est comptée une fois, avec sa part sans ADR). Le triage ne contient de section que pour `entity-asset-remote-tasks.md`, `field-move-to-contact-tasks.md`, `iris-fix-integration-tasks.md` et `known-defects-gltf-alpha-probe-tasks.md`.

## `entity-asset-remote-tasks.md`

- Tableau de décisions `D<n>` : oui (8 lignes : D1 à D4 verrouillées, D5 à D8 ajoutées après la clôture)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | Périmètre « Complet avec création » : ouvrir un `.entity`, le lire avec composants et propriétés, modifier une propriété, ajouter et retirer un composant, annuler et rétablir, enregistrer, créer un asset `.entity` par son nom. | ADR-0145 |
| D2 | Forme « Nouvelle famille » : commandes `entity_asset.*`, `asset.open` accepte un `.entity`, les commandes existantes ne changent pas de contrat. | ADR-0145 |
| D3 | Branche « Avancer main d'abord » : fait le 2026-11-19 sans push (`main` du moteur à `1ed32d862`, `remaster` du jeu à `433a09e`) ; la branche du chantier part de `main`. | SANS ADR (conduite de chantier) |
| D4 | Mode `AUTO` une fois le plan approuvé : commits sur les branches du chantier seulement ; ni push, ni avance de `main`, `master` ou `remaster`, ni suppression hors de ce que le plan nomme. | SANS ADR (conduite de chantier) |
| D5 | ADR-0145 : « Corriger, rester Proposed » (fait, O4). | SANS ADR (conduite de chantier) |
| D6 | Création avec un dossier écrit avec `..` : « Refuser « .. » » ; fait par T1.4 du plan `origin-main-integration-2-tasks.md` (`b47f0a552`), étendu aux segments vides ou finissant par un point ou une espace (O6). | SANS ADR (architecture/format/API/backend) (changement de comportement des quatre commandes de création ; ADR-0145 ne le mentionne pas) |
| D7 | Fusion : « Avancer et pousser » ; avance locale faite, push bloqué (O7), puis `origin/main` intégré par `origin-main-integration-2-tasks.md`, dont le push est la dernière étape (sa T4.2). | SANS ADR (conduite de chantier) |
| D8 | Archivage du plan : « Après les suites » ; archivé le 2026-11-19 par le dernier commit du plan d'intégration. | SANS ADR (conduite de chantier) |
| P1 | Commandes dans `CasaEngine.Editor/Remote/EditorRemoteEntityAssetCommands.cs` : `entity_asset.create {name, folder}` → `{asset_id, file}` ; `get {asset}` (lecture seule, ouvre le panneau) → `{asset_id, file, modified, entity: {id, name, components}}` ; `set_property {asset, component_id, property, value}` → `{changed}` ; `add_component {asset, type, parent_component_id?}` → `{component_id, placement}` ; `remove_component {asset, component_id}` → `{removed}` (`destructive`) ; `save {asset}` → `{saved, written}`. `asset` = id de catalogue ou fichier relatif, résolu par `EditorRemoteAssets.Resolve` avec le type `entity`. | ADR-0145 |
| P2 | Une entité par asset, pas d'argument `entity_id` ; un `component_id` hors de l'entité est refusé (`not_found`). | ADR-0145 |
| P3 | Commandes existantes, ajouts sans changement de contrat : `asset.open` accepte `entity` ; `panel.list` rend le genre `entity` ; `panel.close` ferme un panneau d'entité non modifié et refuse un modifié (`unsaved_changes`) ; `history.undo` et `history.redo` acceptent l'id d'un asset `.entity` dont le panneau est ouvert. Descriptions et messages complétés. | ADR-0145 |
| P4 | Automatisation inchangée : `--open-asset` d'un `.entity` garde la route de l'éditeur ; `TryOpenAutomationAsset` prend un prédicat propre limité à `material`, `particle`, `uiscreen`, `sound` ; `Tools/automation-smokes.sh` ne change pas de chemin. | ADR-0145 |
| P5 | Éditions par `EditorWorldOperations` avec le contexte d'historique du panneau, une entrée par édition (aucune si valeur inchangée), refusées en Play (`play_mode_active`), mêmes filtres que pour un monde ; composant ajouté nommé par `EditorComponentNames.CreateUniqueName`, sélection du panneau suit l'édition. | ADR-0145 |
| P6 | Création d'un asset `.entity` vide, dans l'ordre `Prepare`, réservation `FileMode.CreateNew`, écriture par `EditorAssetWriterService.SaveAsset`, entrée de catalogue, catalogue enregistré ; sur toute exception après la réservation, entrée retirée et fichier supprimé ; `EditorRemoteEntityAssets.Create` statique avec délégués ; non annulable. | ADR-0145 (asset vide, ordre, nettoyage) ; `EditorRemoteEntityAssets.Create` et ses délégués : SANS ADR (architecture/format/API/backend) |
| P7 | `entity_asset.save` enregistre par le panneau et garde sa règle : `written` vrai seulement si le panneau était modifié ; ouverture et lecture ne rechargent jamais un panneau ouvert. | ADR-0145 |
| P8 | `IEditorRemoteHost` gagne `GetEntityAsset(assetId)`, `GetEntityAssetLoadedFile(assetId)`, `IsEntityAssetModified(assetId)`, `SelectEntityAssetComponent(assetId, component)`, `CreateEntityAsset(file, out assetId, out error)` ; nouveau `CasaEngine.Editor/Remote/EditorRemoteEntityAssets.cs` ; `RemoteTestHost` étendu ; aucun changement dans `Tools/`, `EntityAssetEditorPanel`, `EditorWorldOperations`. | SANS ADR (architecture/format/API/backend) |
| P9 | Tests dans `CasaEngine.Tests/Editor/Remote/` ; ce que les tests unitaires ne couvrent pas (panneau réel) est prouvé dans l'éditeur lancé (T2.2) par empreinte et date du fichier. | SANS ADR (conduite de chantier) |
| P10 | Copies hors dépôt créées puis supprimées par le plan (`sample/`, `rgce/`, `verif/` sous `<scratchpad>/entity-asset-remote/`) ; scripts et sorties dans `artifacts/entity-asset-remote/` du dépôt du jeu ; rien écrit dans `Projects/` ni `%LOCALAPPDATA%/CasaEngine/RacingGameCasaEngine/` ; jonctions d'essai vers un dossier jetable, retirées seules par `cmd /c rmdir` sans `/s`. | SANS ADR (conduite de chantier) |
| P11 | Documents : `docs/editor/editor-remote-control.md`, ADR-0145 `Proposed`, ligne du plan dans `docs/tasks/README.md`. | SANS ADR (conduite de chantier) |
| P12 | Tranche du jeu M9 (plan `rgce-worlds-as-assets-tasks.md` de RacingGame, branche `chantier/rgce-worlds-as-assets`) : pointeur `CasaEngine` sur le commit contre lequel M9 tourne ; règle du pointeur (commits suivants limités à `ai-agent/`, ` M CasaEngine` attendu) ; écart de fichier rapporté tel quel. | SANS ADR (conduite de chantier) |
| P13 | Le panneau tient le fichier résolu : fonction pure `EditorRemoteEntityAssets.IsLoadedFile` (chemin chargé ni nul, ni absolu, ni avec `..`, égal au chemin résolu, sans casse), appliquée à chaque commande `entity_asset.*`, à `OpenAsset` d'un `.entity` et à `TryGetAssetHistoryContext` (qui exige aussi une entrée `.entity` du catalogue) ; un panneau sans onglet n'est pas ouvert. | ADR-0145 |
| P14 | Toute la famille `entity_asset.*`, `get` compris, et `asset.open` d'un `.entity` sont refusés en Play (`play_mode_active`) ; `get` reste `readOnly` (le drapeau dit que le projet n'est pas modifié ; l'ouverture exécute du code du projet). | ADR-0145 |
| P15 | « Contrat » d'une commande existante = nom, noms/types/`required`/`additionalProperties` du schéma, drapeaux `readOnly` et `destructive`, champs de réponse, raisons de refus ; descriptions exclues. Seuls changements de comportement admis : `asset.open` ouvre un `.entity` (et le refuse en Play), `panel.list` genre `entity`, `panel.close` ferme un panneau non modifié, `history.*` accepte l'id d'un `.entity` ouvert. Référence : `commands-before.json`. | ADR-0145 |
| S3-1 | (P2, introduit) Le contrôle « le panneau tient le fichier résolu » ne couvrait que `save` : FIX par P13 appliquée à toute la famille et à l'hôte ; résidu : même schéma pour `material.save`, `particle.save`, `sound.save`, hors périmètre. | ADR-0145 |
| S3-2 | (P2) `history.undo` et `history.redo` atteignaient un panneau d'entité par son seul id : FIX par P13 (`TryGetAssetHistoryContext`). | ADR-0145 |
| S3-3 | (P2, procédure) Jonction d'essai sans cible nommée, suppression récursive des copies : FIX par P10. | SANS ADR (conduite de chantier) |
| S3-4 | (P3) Annulation de la création limitée à deux types d'exception : FIX par P6 (ordre écriture puis catalogue, annulation sur toute exception, test par délégués) ; résidus écrits dans l'ADR (arrêt entre deux gestes, enregistrement du catalogue qui échoue) ; le modèle de `sound.create` et `particle.create` n'est pas modifié. | ADR-0145 |
| S3-5 | (P3) Refus absents des essais (dossier `..`/absolu/lien, Play, `asset.open` hors catalogue, `history.redo` sans panneau, contenu non entité, entrée de catalogue hors projet, empreinte de toute la copie) : FIX par T1.2, T1.3, T2.2. | SANS ADR (conduite de chantier) |
| S3-6 | (P4) Panneau d'entité sans onglet tenu pour ouvert : FIX par P13 et T1.1. | ADR-0145 |
| S3-7 | (P4) Ouvrir un `.entity` fait tourner du code du projet, `entity_asset.get` lecture seule non refusée en Play : FIX par P14, phrase dans l'ADR et la documentation. | ADR-0145 |
| S3-8 | (P4) `entity_asset.save` et l'écriture après réservation suivent les liens (`File.CreateText`), liens physiques, course contrôle/usage, `project.save` sans ces contrôles : DEFER, résidus acceptés par l'ADR-0093. | ADR-0145 |
| S3-9 | (P4) Historique du panneau partagé avec l'auteur, fermer un panneau non modifié efface son historique : FIX par la documentation (T2.1). | ADR-0145 |
| S3-10 | (P4, M9) Les empreintes de `%LOCALAPPDATA%/CasaEngine/` incluent `editor-remote/<pid>.json` : dossier `editor-remote/` exclu de la comparaison, jamais copié. | SANS ADR (conduite de chantier) |
| E1 | T1.1, durcissements de l'exécuteur gardés : `IsLoadedFile` rend faux sans lever pour un chemin non normalisable ; dans `OpenAsset`, un panneau d'entité enregistré sous l'id (avec ou sans onglet) doit tenir le fichier résolu avant l'ouverture, et un id de panneau d'entité n'est jamais rendu pour l'un des quatre autres types. | ADR-0145 (règle P13) |
| E2 | T1.3, durcissement de l'aide commune : après `TryGetAssetHistoryContext`, elle exige `context.Kind == EditorHistoryContextKind.Entity`, sinon `failed`, pour qu'aucune édition d'entité n'entre dans l'historique d'un autre panneau. | SANS ADR (architecture/format/API/backend) |
| E3 | T3.1 / O3 : le fichier `PlayerCar.entity` enregistré par l'éditeur diffère de celui de l'outil par huit valeurs du `local_transform` de `BodyVisual` (posées par `LegacyCarVisualComponent` à l'initialisation dans le monde d'aperçu) ; écart admis par l'auteur le 2026-11-19 (« Ok pour ta recommandation »), le fichier de l'outil reste la référence, rien ne change. | SANS ADR (conduite de chantier) |
| E4 | O5 : le panneau d'un `.entity` enregistre l'entité telle que son initialisation l'a laissée ; comportement existant, aucune correction, aucune décision de l'auteur sur le comportement du panneau. | SANS ADR (architecture/format/API/backend) |
| E5 | Avis A1 de la vérification (P3, hérité) : `entity_asset.create` avec `Entities/../Entities` réussit et catalogue un chemin non normalisé (cause dans `EditorRemoteAssetCreation.Prepare`, partagée) : DEFER, ensuite traité par D6. | SANS ADR (architecture/format/API/backend) |
| E6 | Avis A2 : le répartiteur n'applique pas `additionalProperties: false` à l'exécution (comportement existant de toutes les commandes) : DEFER. Avis A3 : la note de M9 corrigée (rotation non rendue par `entity_asset.get`) : FIX. Avis A4 : un contrôle de `m9_run.py` compare le fichier à lui-même : rapporté. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- O1 (valider P1 à P15) : fait, approbation du 2026-11-19. O2 levé en T2.2, O3 clos (écart admis), O4 fait (D5), O6 fait (D6). T0.1 à T4.1 toutes ✅.
- O5 : comportement du panneau (enregistre l'état après initialisation dans le monde d'aperçu), rien décidé, laissé à l'auteur.
- O7 : push bloqué (`origin/main` a reçu 197 commits d'ailleurs) ; intégration d'`origin/main` confiée au plan `origin-main-integration-2-tasks.md`, dont le push est la dernière étape (sa T4.2) ; la parité du jeu (banc) est à rejouer après intégration.
- R3 (risque non traité) : une édition faite à la main dans l'inspecteur sans entrée d'historique laisserait le panneau « non modifié », donc fermable par `panel.close` ; comportement de l'inspecteur existant, non relu.
- Manques relevés, non corrigés : `OnEditorAssetSaved` sans branche `.entity` (l'enregistrement d'un `.entity` ne rafraîchit pas les mondes ouverts qui le référencent) ; `EditorEntityWriter.SaveEntity` sans appelant dans le moteur ; `component.add` ne nomme pas le composant ajouté.
- Hors périmètre : entités enfants d'un asset, renommage de l'entité ou de l'asset, suppression d'un asset, script de l'entité (`script_class_name`) et politiques ; autres types d'assets (sprites, animations, TileMaps, mixeurs audio, modèles) et docking ; résidus acceptés de l'ADR-0093 (liens physiques, course entre contrôle et usage, écritures de `project.save`) ; résidu S3-1 : même schéma d'id de panneau pour `material.save`, `particle.save`, `sound.save`.
- Non couvert par la vérification : panneau sans onglet (lecture du code seulement) ; valeur numérique hors bornes dans l'éditeur lancé (tests unitaires seulement) ; liens physiques et course ; jeu lancé avec un `PlayerCar.entity` enregistré par l'éditeur.
- Test signalé : `EditorRemoteServerTests.NetworkRedirectorClient_IsDroppedWithoutAnAnswer("127.0.0.1")` a échoué une fois sur cinq chez l'exécuteur en lancement filtré (test de tube nommé sensible au temps, sans rapport avec les fichiers touchés).
- Acceptation de l'ADR-0145, fusion dans `main`, push, archivage : décisions de l'auteur (l'ADR est `Accepted`, le plan archivé le 2026-11-19, push dans le plan d'intégration).

## `field-move-to-contact-tasks.md`

- Tableau de décisions `D<n>` : oui (4 lignes)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | Sur le champ de cellules (`World.CollisionField`), un pas bloqué sur un axe avance jusqu'à la position la plus lointaine non bloquée, sans marge sur la grille (D-E19-8 du plan parent). | ADR-0045 |
| D2 | L'ordre des axes est gardé (h1, puis h2 depuis la position avancée) ; le glissement de l'original le long d'un mur quand un seul coin touche (`didAdjustForObstacle`) n'est pas porté (D-E19-9, tranche E19.h du parent). | ADR-0045 |
| D3 | `H1Curtailed` et `H2Curtailed` signifient « le pas demandé a été raccourci sur cet axe », qu'il reste nul ou non ; la signature ne change pas, la documentation est reformulée (D-E19-11). | ADR-0045 |
| D4 | Le moteur ne calcule pas de drapeau « bloqué » pour le jeu ; la DLL garde sa règle (manque de déplacement de plus de 0,01 px), qui lève ce drapeau un tick plus tôt que l'original ; l'écart est consigné côté parent (D-E19-10). | ADR-0045 |
| P1 | Algorithme : bisection par axe sur la position candidate de la racine (`racine + axe × montant × t`, centre recalculé comme `ResolveFootprint`), t dans [0 ; 1], 24 itérations fixes, sans allocation ; le pas entier est testé en premier ; pré-test d'1 ULP (`MathF.BitIncrement` / `MathF.BitDecrement`) qui garde le montant à 0 pour une entité qui pousse un mur ; contrôle final qui recule d'1 ULP si bloqué ; `ResolveFootprint` expose le décalage de la fixture ; méthode privée `AdvanceBlockedAxisToContact` à paramètres explicites, sans lambda. | ADR-0045 |
| P2 | ADR-0045, en anglais, qui précise ADR-0006 sans la remplacer ; source : C5 de `docs/plan-e3-collisions.md` et D-E19-8. | SANS ADR (conduite de chantier) (c'est la production de l'ADR elle-même) |
| P3 | Le changement vaut pour tous les appelants de `MoveWithCollisions` avec un champ (`Move` et les deux appels de `Update`) ; sur le chemin de `Update`, la vitesse recalculée (`actual / dt`) garde une valeur partielle à l'image du contact. | ADR-0045 |
| P4 | Branche `chantier/field-move-to-contact`, créée depuis `main` dans le checkout du sous-module en T0.1 après approbation ; la modification de `CasaEngine.Launcher/Program.cs` de l'auteur suit le changement de branche sans être indexée. | SANS ADR (conduite de chantier) |
| P5 | Limites acceptées écrites dans l'ADR : le balayage rigide abandonne une avance résiduelle de moins de 1e-3 px, un pas demandé de moins de 1e-3 px n'est jamais testé contre le champ ; contact exact à 1 ULP ou 1e-3 px près. | ADR-0045 |
| E1 | T1.2 : les deux paragraphes ajoutés à `docs/engine/collision-2d-3d-architecture.md` et `docs/engine/character-controller-features.md` restent en français (exception limitée à ces deux paragraphes à la règle « docs en anglais », pour ne pas mélanger les langues d'un même document). | SANS ADR (conduite de chantier) |
| E2 | T1.1, constat de mesure : au bord de la grille, la borne lointaine étant exclusive d'un ULP, le dernier flottant libre est `BitIncrement(120)` et non 120 ; test écrit en conséquence. | SANS ADR (conduite de chantier) |
| E3 | Effet de bord, le marin 12 de la carte 389 : corrigé côté DLL par la tranche parent E19.a3, sans changer le moteur. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- T0.1, T1.1 et T1.2 sont ✅. O1 (signaler tout test hors `CharacterControllerFieldAwareMoverTests` qui change de résultat) : aucun ne l'a fait (note de T1.1). O2 (debug draw et sample demandés par `AGENTS.md` pour une nouvelle fonction de collision, le chantier corrigeant un comportement existant) : non tranché par un relecteur, aucun arrêt noté.
- P4 de la vérification de clôture, signalés et non corrigés : (1) le contrôle final d'`AdvanceBlockedAxisToContact` ne peut jamais reculer (il recalcule le centre avec le même décalage que la recherche), garde morte décrite comme active ; (2) la bisection suppose le blocage monotone le long du pas : un pas plus long qu'un obstacle fin plus la largeur de l'empreinte (environ 45 px en x) pourrait le traverser, inatteignable avec les pas d'Alundra (2,44 px au plus), limite non écrite dans l'ADR-0045 ; (3) un reste de moins de 1e-3 px est abandonné par le balayage (limite acceptée P5).
- Hors périmètre : glissement le long d'un mur quand un seul coin touche (D2, tranche E19.h du parent) ; modification d'`ICollisionField`, du balayage rigide, de `SkinWidth`, de `StepHeight` ; tests, traces de référence et commentaires du portage Alundra que le contact fait bouger, re-mesurés dans la tranche E19.a2 du parent après le déplacement du pointeur.
- Reste noté dans le plan : le merge par l'auteur (moteur d'abord, puis le parent dont le pointeur vise ce chantier), puis l'archivage. Le triage indique le merge dans `main` par l'auteur le 2026-10-01 (`74e97293`) ; il ne reste que l'archivage.
- Un diagonal dans un coin diffère encore de l'original jusqu'à l'étape E19.h (ADR-0045, conséquences).

## `forward-lighting-shadows-plan.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | `LightComponent.CastShadows` vaut `false` par défaut (scènes existantes compatibles, pas de coût GPU surprise). | SANS ADR (architecture/format/API/backend) |
| E2 | Les composants rendus (`PrimitiveComponent`, `StaticModelComponent`, `SkinnedMeshComponent`) ont `CastShadows = true` et `ReceiveShadows = true` par défaut, la clé JSON absente retombant sur `true` ; `StaticModelSubMeshComponent` hérite des flags du parent et ne les sérialise pas. | SANS ADR (architecture/format/API/backend) |
| E3 | Règle effective d'un draw call : `effectiveCastShadows = component.CastShadows && material.CastShadows`, `effectiveReceiveShadows = component.ReceiveShadows && material.ReceiveShadows`. | SANS ADR (architecture/format/API/backend) |
| E4 | V1 : shadow map 2D de lumière directionnelle d'abord, spot ensuite, point plus tard ; l'ambient et l'environnement ne sont pas ombrés, seule la lumière directe est atténuée. | SANS ADR (architecture/format/API/backend) |
| E5 | `LightingContext` devient un simple conteneur de lumières visibles (tableaux, comptes, ambient, scoring local, add/copy/clear) ; le binding GPU passe par `ForwardLightBinder` (`CasaEngine.Framework.Rendering.Shaders`, `Bind(ShaderWrapper, LightingContext?, RenderStats?)`) possédé par `ShaderBindCache` ; `EnvironmentShaderBinder.Bind` reste séparé, appelé après les lumières ; slots inactifs mis à zéro. | SANS ADR (architecture/format/API/backend) |
| E6 | Clés JSON `cast_shadows` (lumière, défaut `false`) et `cast_shadows` / `receive_shadows` (composants rendus, défaut `true`) ; champ `bool CastShadows` des structs `DirectionalLight`, `PointLight`, `SpotLight` avec paramètre optionnel `castShadows = false` ; case `Cast Shadows` dans `LightComponentEditor` avec undo/redo. | SANS ADR (architecture/format/API/backend) |
| E7 | Modèle runtime des shadows dans `CasaEngine.Framework.Rendering.Shadows` : `ShadowSettings` (résolution, depth bias, normal bias, distance max, enabled), `ShadowLight`, `ForwardShadowResources`, champ optionnel `RenderContext.Shadows` ; réglages directionnels V1 (`Enabled`, `Resolution`, `DepthBias`, `NormalBias`, `MaxDistance`) exposés aussi dans les world settings de l'éditeur et la sérialisation de scène. | SANS ADR (architecture/format/API/backend) |
| E8 | `ShadowPass` (`RenderPassType.ShadowPass`) inséré avant `SkyPass` dans `ForwardRenderPipeline`, lumières directionnelles avec `CastShadows`, `RenderItem` à `EffectiveCastShadows`, files transparentes exclues en V1, shader depth-only (`ShadowDepth.fx`), état GPU sauvegardé et restauré ; `LitForward.fx` échantillonne la shadow map pour la lumière directe avec un PCF simple et borné, repli exact sans shadow map ; `skinEffect.fx` reçoit les mêmes bindings et une technique depth-only skinned (palettes `Bones` et `BonesDualQuaternion`). | SANS ADR (architecture/format/API/backend) |
| E9 | Tâche 03 : propagation des flags jusqu'au `RenderItem` (`ComponentCastShadows` / `ComponentReceiveShadows` ou flags effectifs, `EffectiveCastShadows`, `EffectiveReceiveShadows`) sans changer le rendu visible ; surcharges `AddMesh(...)` avec `castShadows` et `receiveShadows` par défaut `true`. | SANS ADR (architecture/format/API/backend) |
| E10 | Validation visuelle de la tâche 09 sur `SkinnedMeshDemo` plutôt qu'une nouvelle scène lourde en assets : trois colonnes (réception normale, `ReceiveShadows = false`, `CastShadows = false` côté caster) ; capture par `CASAENGINE_START_DEMO = 'Skinned mesh demo'` dans `CasaEngine.Demos/artifacts/validation/skinned-shadow-demo.png` ; la définition finale ajoute une démo statique dédiée. | SANS ADR (conduite de chantier) |
| E11 | Conduite : un commit atomique par tâche incluant la mise à jour de statut, aucune tâche suivante avant validation et commit, pas de commande git destructive, aucune allocation évitable dans les chemins chauds. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Aucun point ouvert nommé ; les 10 tâches (01 à 10) sont ✅. Le triage ne contient pas de section pour ce plan.
- Limites V1 écrites en tâche 10 : ombres directionnelles forward seulement ; pas d'ombre sur l'ambient ni l'environnement ; point et spot shadows différées ; transparent exclu du `ShadowPass` (tâche 06, étape 5).
- Le plan n'indique ni date, ni branche, ni commit de fusion.

## `iris-fix-integration-tasks.md`

- Tableau de décisions `D<n>` : oui (3 lignes)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | Fusionner les correctifs des iris et des sphères dans `main`, sans push. | SANS ADR (conduite de chantier) |
| D2 | Conserver le socle d'import et la transparence validés ; exclure les évolutions UV, morphs et le nouveau rendu PBR de cette fusion. | SANS ADR (conduite de chantier) |
| D3 | Conserver le chantier complet, ses modifications locales et son plan sur `feature/skinned-pbr`. | SANS ADR (conduite de chantier) |
| E1 | T1.1 : la suite complète a révélé deux assertions textuelles devenues obsolètes (appel du helper de couverture et signature du pipeline) ; seules ces assertions ont été adaptées. | SANS ADR (conduite de chantier) |
| E2 | T1.1 : l'instrumentation provisoire de cadrage de caméra des démos (Loading, IK, personnage PBR) est retirée avant les builds finaux ; aucun correctif de caméra n'est livré. | SANS ADR (conduite de chantier) |
| E3 | T1.1 : les erreurs glTF préexistantes des trois GLB sont conservées selon la décision antérieure de l'auteur ; aucune réparation de géométrie n'est ajoutée. | SANS ADR (conduite de chantier) |
| E4 | T2.1 : la branche corrective `fix/iris-and-ibl-integration`, issue de `main`, est fusionnée par avance rapide sur le commit de clôture, sans commit de code sur `main` ; `feature/skinned-pbr` (`62417869`), `fix/skinned-model-eyes` (`5f441017`) et les trois stashes préexistants restent inchangés. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Aucun point ouvert (« Aucun arbitrage supplémentaire identifié ») ; T0.1, T1.1 et T2.1 sont ✅.
- Réserves consignées en T1.1 : Loading et IK ont encore produit des captures de démarrage vides (symptôme déjà signalé avant l'intégration, aucun correctif de caméra livré) ; erreurs glTF préexistantes des trois GLB conservées.
- Hors périmètre : reprise du PBR importé, des UV, des morphs, des sondes ou du clear coat (chantier suspendu sur `feature/skinned-pbr`, T3.2 en 🧪 avec ses validations manquantes) ; push, suppression de branches ou de stashes, modifications de l'auteur.
- Le triage ne nomme pas d'autre reste (aucun push).

## `known-defects-gltf-alpha-probe-tasks.md`

- Tableau de décisions `D<n>` : oui (5 lignes : D1, D2, D3, D3b, D4)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | Défaut 1 corrigé à l'import, pas au rendu : pour un matériau de mode `Opaque`, l'importeur écrit `base_color` avec un alpha de 1 ; la règle de rendu « alpha de couleur sous 255 = transparent » ne change pas (des matériaux écrits à la main peuvent en dépendre) ; `Mask` et `Blend` gardent l'alpha du facteur. | SANS ADR (architecture/format/API/backend) (le plan juge, par D4, qu'aucun ADR n'est nécessaire) |
| D2 | D1 s'applique à `CreateLitPbrMaterial` et à `CreateLitDiffuseMaterial` (qui écrit `DiffuseColor` avec son alpha) ; condition `importedMaterial.AlphaMode == StaticModelAlphaMode.Opaque`, jamais la file de présentation (file du chemin `lit-diffuse` issue d'indices hérités). | SANS ADR (architecture/format/API/backend) |
| D3 | Défaut 2 : un identifiant dont l'acquisition a levé une exception est retenu, par gestionnaire d'assets, à côté du cache des poignées ; les résolutions suivantes rendent `null` sans réessayer ni journaliser ; échec journalisé une fois ; un identifiant absent du catalogue n'est pas retenu. | SANS ADR (architecture/format/API/backend) |
| D3b | Chemin du panorama : identifiant du cube généré calculé sans allocation (tampon sur la pile), identique octet pour octet à l'ancien ; un échec (fichier absent ou exception à la création) est retenu par gestionnaire d'assets pour cet identifiant, l'exception journalisée une fois, le fichier absent non journalisé ; limite : un panorama corrigé sur disque n'est repris qu'au redémarrage du jeu ou de l'éditeur (le gestionnaire d'assets n'est créé qu'une fois) ; un panorama absent du catalogue n'est pas retenu. | SANS ADR (architecture/format/API/backend) |
| D4 | Pas de nouvel ADR : deux corrections de défauts, sans changement de format ni d'API publique ; doc mise à jour là où le comportement est décrit. | SANS ADR (conduite de chantier) |
| E1 | Branche `chantier/known-defects-gltf-alpha-probe` créée depuis `chantier/pbr-ggx-back-facing` (`8a3933b36`) et non depuis `main` (le sous-module du jeu est extrait sur cette branche, les trois branches du chantier RacingGame sont empilées ainsi) ; le pointeur du jeu n'est pas avancé ; le jeu n'est ni construit ni lancé tant que le sous-module est sur cette branche. | SANS ADR (conduite de chantier) |
| E2 | T2 : `AcquiredAssetHandleCache<T>` et `GeneratedAssetHandleCache<T>` gagnent un second `ConditionalWeakTable` par gestionnaire d'assets (`FailedIdsByManager`, un `HashSet<Guid>`) avec `HasFailed` et `RememberFailure` ; `EnvironmentAssetLookup.TryLoadAsset` consulte `HasFailed` après le cache des poignées et avant le catalogue ; `CreateGeneratedCubemapAssetId` écrit ses octets sur la pile (`stackalloc`, `TryWriteBytes`) ; fonction de test d'identifiants gardée par des valeurs en dur. | SANS ADR (architecture/format/API/backend) |
| E3 | T2b, F1 (P2) : la création du cube (lambda et `Acquire`) passe dans `BuildCubemap` de `PanoramaEnvironmentGenerator.GetOrCreateCubemap`, appelée seulement après l'échec du cache et du contrôle `HasFailed`, pour qu'un cube en cache n'alloue plus rien (40 octets par appel avant). | SANS ADR (architecture/format/API/backend) |
| E4 | T2b, F2 (P3, introduit par T2) : un panorama absent du catalogue n'est plus retenu comme un échec ; seuls un panorama catalogué dont le fichier manque ou dont la création lève sont retenus. | SANS ADR (architecture/format/API/backend) |
| E5 | T2b, F3 (P3) : la doc et D3b disaient « à la recréation du gestionnaire d'assets » ; corrigé en « au redémarrage du jeu ou de l'éditeur » (un échec retenu dure toute la session), code inchangé. | SANS ADR (conduite de chantier) |
| E6 | Méthode : chaque correction commence par un test qui échoue sur le code d'avant (sortie gardée), sans GPU ; journal observé par `Logs.AddLogger` et `Logs.Close` ; tests écrits sans membre nouveau pour compiler sur les sources d'avant. | SANS ADR (conduite de chantier) |
| E7 | Tolérance : 8 échecs de tests GPU connus sur ce PC (`IblCubeGeneratorGpuTests` × 1, `DrawTransactionRearmGpuTests` × 1, `DesktopFrameGpuAllocationTests` × 6), tout autre échec est un arrêt. | SANS ADR (conduite de chantier) |
| E8 | T3 : clôture par la session principale après la vérification indépendante ; le dépôt du moteur est remis sur `chantier/pbr-ggx-back-facing` ; `pbrdemo.sh` par défaut : empreinte `54e406a1dde8c171` inchangée. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- T0, T1, T2, T2b, T3 sont ✅.
- O1 : remontée de la branche dans `main` et push, décision de l'auteur. Le triage indique : fusionné dans `main` par `e8d65a6fa` et poussé le 2026-11-17, « Rien ne reste ».
- O2 (P3, non corrigé pour ne pas changer le code vérifié) : le commentaire XML de `CasaEngine/Framework/Rendering/Environment/GeneratedAssetHandleCache.cs` (lignes 18 à 20) dit encore qu'un échec retenu est repris « when the manager is recreated, for example when the project is reloaded » ; faux dans l'éditeur ; à corriger avec le prochain changement de ce fichier.
- O3 : aucune scène réelle avec une sonde référencée par identifiant d'asset n'a été lancée (le contenu livré n'en a pas), preuve par tests unitaires seulement.
- Remarque sans changement : `EnvironmentResolver.Resolve` appelle `PanoramaEnvironmentGenerator.GetOrCreateCubemap` et `IsLinearPanorama` (qui construit un chemin de fichier) à chaque échec du cache d'environnement de la vue, pas à chaque image ; non modifié.

## `light-component-editor-visualization-tasks.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | La fonction est strictement éditeur : elle ne modifie ni le rendu runtime, ni la sérialisation des worlds, ni l'éclairage de `LightingContext` ; couche editor-only sous `CasaEngine.Editor/Runtime/Overlays/`, jamais exposée au runtime normal, `CasaEngine` ne dépend pas de ces classes. | SANS ADR (architecture/format/API/backend) |
| E2 | Icône billboard par type, mapping strict : `Spot` vers `cone.png`, `Point` vers `lightbulb.png`, `Directional` vers `sun.png` ; ajout de `EditorIcons.Cone` et `EditorIcons.Sun` (chargés par `Prefix + "cone"` et `Prefix + "sun"`), entrées `Content.mgcb` pour `icons/png-white/cone.png` et `sun.png` ; fallback visuel discret si une texture manque, sans exception pendant le draw. | SANS ADR (architecture/format/API/backend) |
| E3 | Billboard : projection par la caméra (`Viewport.Project` ou équivalent), taille constante en pixels (22 à 28 px), lumières derrière la caméra ou hors viewport ignorées, dessiné après le monde et les gizmos mais avant la composition MGUI (via `OverlayViewPipeline.RenderUIOverlayAction`, en chaînant toute action déjà présente) ; pas de hit-test sur les icônes dans ce plan. | SANS ADR (architecture/format/API/backend) |
| E4 | Helpers filaires d'une lumière sélectionnée : `Point` sphère de rayon `Range` ; `Spot` cône de longueur `Range`, rayon de base `Range * tan(OuterConeAngleRadians)`, orienté selon `Direction` ; `Directional` 3 flèches parallèles espacées perpendiculairement à `Direction`, longueur constante éditeur ; `Range <= 0` ignoré pour point et spot ; couleur dérivée de `LightComponent.Color` avec une luminosité minimale ; line-list 3D sur `DebugPrimitiveColor` ou l'effect debug du gizmo, sommets unitaires précalculés, buffers réutilisés. | SANS ADR (architecture/format/API/backend) |
| E5 | Sélection : une entité sélectionnée marque tous ses `LightComponent` pour les helpers ; un `LightComponent` sélectionné directement est prioritaire même si l'entité en possède plusieurs ; le gizmo de transformation garde son comportement ; API viewport explicite (`SetSelectedComponent(EntityComponent?)` ou équivalent) ; un composant non-light sélectionné garde au minimum les billboards visibles. | SANS ADR (architecture/format/API/backend) |
| E6 | Collecte : `EditorLightOverlayCollector` et `EditorLightOverlayItem` ; une entrée par `LightComponent` actif du `World` actif (owner, composant, type, position, direction, range, angles, couleur, statut sélectionné), liste interne réutilisée avec `Clear()`, sans LINQ ni allocation par frame. | SANS ADR (architecture/format/API/backend) |
| E7 | Restauration d'état GPU : tout rendu `SpriteBatch`, line-list ou changement d'état restaure le `GraphicsDevice` par `GraphicsStateGuard` ou un guard équivalent (`BlendState`, `DepthStencilState`, `RasterizerState`, viewport, scissor) ; ne jamais remplacer silencieusement une action d'overlay existante. | SANS ADR (architecture/format/API/backend) |
| E8 | Conduite : une tâche à la fois, un commit compilable par tâche mettant à jour le plan, hash de commit obligatoire pour passer en ✅, aucun nouveau code WPF, aucune dépendance lourde ; validation par build `dotnet build .\CasaEngine.Editor.MonoGame.sln -nologo -p:WarningLevel=0` et test `--filter FullyQualifiedName~LightOverlay`, smoke manuel dans le viewport avec les 3 types de lumières. | SANS ADR (conduite de chantier) |
| E9 | LIGHTVIS-006 : tests statiques sur `EditorIcons` (`Lightbulb`, `Cone`, `Sun`), sur les entrées de `Content.mgcb`, sur le mapping `LightType` vers icône, sur la logique de sélection ; checklist manuelle consolidée dans `docs/audits/editor-final-smoke-checklist.md`, section « Validation 2 - Overlays LightComponent ». | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- LIGHTVIS-001 à 006 sont ✅ ; commits réalisés : `02afbc11`, `b5da2bb4`, `849d2ded`, `6e2a3ca3`, `269841b0`. État restant noté sous une tâche pourtant ✅ : le commit de LIGHTVIS-006 (`test(editor): cover light viewport overlays`) est resté « a renseigner apres commit final » (hash jamais écrit).
- Smoke test visuel : validé manuellement dans la session (Point, Spot, Directional) ; tests `LightOverlay` : 5 passés, build éditeur OK.
- Aucun point ouvert nommé ; le triage ne contient pas de section pour ce plan.
- Le plan n'indique ni date, ni branche, ni commit de fusion.

## `light-component-implementation-plan.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | `LightComponent` dérive de `SceneComponent` avec un paramètre public `LightType` (`Directional`, `Point`, `Spot`) ; composant d'authoring, le rendu manipule des données converties ou extraites. | SANS ADR (architecture/format/API/backend) |
| E2 | Le `RenderPipeline` ne référence jamais `LightComponent` (règle 12) : il ne consomme qu'une abstraction de rendu (`IRenderLightSource`, `ILightRuntimeProvider` ou `IWorldLightCollector`, noms « du style » proposés par le plan), un collecteur et un `LightingContext` de rendu ; `LightComponent` s'adapte à l'abstraction ; le collecteur fusionne la lumière de scène avec l'ambient de l'environnement. | SANS ADR (architecture/format/API/backend) |
| E3 | Portée V1 minimale : `LightType Type`, `Color Color`, `float Intensity`, `float Range` (point et spot), angles de spot (`InnerAngle` / `OuterAngle` ou angle unique) ; la direction vient de l'orientation du `SceneComponent` (pas de champ redondant), position utilisée par point et spot. | SANS ADR (architecture/format/API/backend) |
| E4 | Caps fixes côté shader pour éviter les allocations et garder un binding déterministe ; au-delà du cap, priorisation claire et documentée ; slots inactifs remis à zéro explicitement ; nombre borné de directional, point et spot dans `LightingContext`, structures réutilisables sans allocation par frame. | SANS ADR (architecture/format/API/backend) |
| E5 | Sérialisation par le chemin existant `CasaEngine.EditorServices.EditorEntityJsonSerializer` et `Load(JObject)` ; noms de champs JSON stables et explicites ; coordonnées du `SceneComponent` prises en charge par le chemin existant. | SANS ADR (architecture/format/API/backend) |
| E6 | Éditeur : auto-découverte de `EntityDetailsPanel` (`Add Component`) et `GenericComponentEditor` d'abord ; un `LightComponentEditor` spécifique seulement s'il faut masquer ou montrer des champs selon `LightType` ou rafraîchir le viewport plus finement ; modifications par l'historique éditeur quand c'est possible. | SANS ADR (architecture/format/API/backend) |
| E7 | Suppression complète des lumières hardcodées du chemin runtime normal : rig de `EnvironmentLightingResolver`, `DefaultLighting` de `StaticMeshRendererComponent` et `SkinnedMeshRendererComponent`, `MaterialDemo` ; les previews et démos qui ont besoin d'éclairage se donnent une vraie source explicite. | SANS ADR (architecture/format/API/backend) |
| E8 | Conduite : une tâche à la fois dans l'ordre LIGHT-001 à 010, un commit compilable par tâche mettant à jour le plan, builds de validation par tâche (runtime, éditeur, démos), pas d'allocation évitable dans les chemins chauds, état GPU restauré. | SANS ADR (conduite de chantier) |
| E9 | Clôture (LIGHT-010) : documentation courte, smoke automatisé exécuté sur « Material system demo », capture validée dans `ai-agent/material-demo-lightcomponent-smoke.png`. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Aucun : LIGHT-001 à LIGHT-010 sont ✅ ; le plan n'a ni section de points ouverts ni triage.
- Risques écrits, non résolus par le plan : `LightingContext` sans support point et spot au départ (touche aussi shaders et paramètres), previews éditeur et démos qui peuvent devenir noires sans les repères hardcodés, collecte sans LINQ ni listes allouées par frame, slots inactifs à remettre à zéro.
- Le plan n'indique ni date, ni branche, ni commit de fusion.

## `material-inspector-stability-plan.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | Les contrôles de propriété de `MaterialAssetInspectorPanel` sont construits une seule fois par asset chargé ; le reconstruction complète des rows à chaque changement de valeur est supprimée. | SANS ADR (architecture/format/API/backend) |
| E2 | Des bindings d'éditeurs stables encapsulent `MGCheckBox`, `MGSlider`, `NumericField`, `ColorEditor`, `Vector3Editor`, `AssetSelector`, `MGComboBox` et `MGTextBox` pour mettre à jour une valeur sans reboucle ni perte d'état. | SANS ADR (architecture/format/API/backend) |
| E3 | Seule la propriété modifiée est rafraîchie (badge, bouton Reset, texte de source, preview via `MaterialPreviewViewport`), sans reconstruire l'arbre UI complet. | SANS ADR (architecture/format/API/backend) |
| E4 | Un save initié par l'inspector ne recharge plus le panel depuis le disque (`EditorAssetWriterService`, `Game1`, `CasaEngineGame`), et le scan global des dépendances de materials est remplacé par un index réutilisable, `MaterialDependencyIndex` (`CasaEngine/Framework/Materials/MaterialDependencyIndex.cs`). | SANS ADR (architecture/format/API/backend) |
| E5 | Conduite : une tâche à la fois, un commit compilable par tâche mettant à jour le plan, validation minimale `dotnet build CasaEngine.Editor.MonoGame.sln -c Debug --no-restore` et smoke éditeur ciblé si un workflow visible change. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Les cinq tâches sont ✅. État restant noté sous la dernière tâche pourtant ✅ : `dotnet build CasaEngine.Editor.MonoGame.sln -c Debug --no-restore` passe, mais `CasaEngine.Tests` reste bloqué par des erreurs préexistantes dans `CasaEngine.Tests/Editor/MaterialEditorWorkspaceTests.cs` ; le plan ne dit pas si le smoke d'ouverture d'un material a été exécuté (seul le build est noté).
- Aucun point ouvert nommé ; le triage ne contient pas de section pour ce plan.
- Le plan n'indique ni date, ni branche, ni commit de fusion.

## `material-preview-physics-isolation-plan.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | Le contexte physique est rattaché au world : `IPhysicsWorldContext` et `PhysicsWorldContext` portent un `PhysicsEngine` dédié à chaque world ; `World.LoadContent()` alloue son contexte via `PhysicsEngineComponent`, `World.Clear()` le libère après le teardown des entités ; `PhysicsEngineComponent` devient un registre de contextes par world avec compatibilité legacy sur le world courant ; les consommateurs runtime (`PhysicsBaseComponent`, sprites 2D, tilemap, navigation) résolvent la physique depuis `world.PhysicsWorldContext` et non plus depuis `world.Game.GetGameComponent<PhysicsEngineComponent>()`. Conséquence : le world principal, le material preview world et le fallback editor preview world ont des backends physiques distincts. | SANS ADR (architecture/format/API/backend) |
| E2 | Le debug physique est dessiné par vue : `PhysicsDebugViewRendererComponent` n'injecte plus ses lignes dans une phase `Draw()` globale ; `RenderPipeline` expose un hook `BeforeViewRender` exécuté dans le passage de la vue en cours, branché par `CasaEngineGame` sur `PhysicsDebugViewRendererComponent.RenderForView(view)`, qui ajoute les lignes du `DynamicsWorld` du world de la vue à la queue `Line3dRendererComponent` avant le flush de cette vue. | SANS ADR (architecture/format/API/backend) |
| E3 | Validation par diagnostics éditeur : les diagnostics exportent `World viewport state` et `Material preview state` avec le world de debug physique de chaque vue ; smoke par l'automatisation de `CasaEngine.Editor` sur `Projects/SampleProject/SampleProject.json` avec ouverture de `NewLitDiffuseMaterial.material`. | SANS ADR (conduite de chantier) |
| E4 | Conduite : une tâche à la fois, un commit compilable par tâche mettant à jour le plan, validation minimale `dotnet build CasaEngine.Editor.MonoGame.sln -c Debug --no-restore` et smoke d'ouverture d'un material. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Aucun : les quatre tâches sont ✅ ; le plan n'a pas de points ouverts et le triage ne contient pas de section pour lui.
- Résultat du smoke noté dans `ai-agent/material-preview-smoke.txt` : `World viewport state -> Physics debug world: DefaultWorld`, `Material preview state -> Preview world: MaterialPreviewWorld`, `Physics isolated from main world: True`, `Physics debug world: MaterialPreviewWorld`.
- Le plan n'indique ni date, ni branche, ni commit de fusion.

## `material-shader-deep-audit-tasks.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | T01.01 : matrice des sources de vérité material/shader (`MaterialAsset`, `CompiledMaterial`, `MaterialBase`, `RenderItem`, `MaterialPropertyBlock`, `ShaderVariantLibrary`, `ShaderWrapper`, `MaterialCache`, `MaterialAuthoringAssetCache`, avec pour chaque information critique sa source de vérité réelle) consignée dans une note d'audit (ADR-0012 gèle la matrice de `docs/engine/materials-sources-of-truth.md`, sans citer ce plan). | ADR-0012 (les quatre écarts « Current gaps » de l'ADR sont laissés ouverts par l'ADR ; ce plan les traite en T02 et T03 sans qu'une ADR n'enregistre leur résolution) |
| E2 | Le hot reload material de l'éditeur (`EditorAssetWriterService.AssetSaved` vers `Game1.OnEditorAssetSaved` vers `CasaEngineGame.ReloadMaterialAsset`, avec `MaterialCache`, `MaterialAuthoringAssetCache` et invalidation des vues) est un contrat architectural de premier rang : il ne doit pas être dégradé par la refonte, il reste mesurable et fiable ; validation : modifier un paramètre dans l'éditeur, vérifier la preview, le runtime rechargé et les vues invalidées sans rechargement manuel du projet. | SANS ADR (architecture/format/API/backend) |
| E3 | Cible finale sans chemin legacy actif : `Material` multi-texture, `MaterialLoader`, `LegacyMaterialAssetAdapter`, doubles chargeurs `.material` migrés puis supprimés (T04.02) ; une compatibilité transitoire n'est acceptable que si une tâche suivante la supprime explicitement. | SANS ADR (architecture/format/API/backend) |
| E4 | Aucune nouvelle fonctionnalité de rendu et plus aucun renderer ou composant runtime n'utilisent `Microsoft.Xna.Framework.Graphics.BasicEffect` : migration de `DebugGridComponent`, `Line3dRendererComponent`, `PrimitiveBatch`, `Primitive2D` vers des effects CasaEngine ; évaluer si `axisComponent.fx` est renommé et généralisé en shader utilitaire partagé de primitives colorées 3D (T05.04). | SANS ADR (architecture/format/API/backend) |
| E5 | Modèle de lumières forward scalable : disparition de `MaxDirectionalLights = 3` et des slots `DirLight0..2` et de la construction `float3x3(...)` de `Lighting.fxh` ; nombre actif dynamique (`activeCount`), plafond configurable supérieur à 3, extensible vers du forward+ ou clustered ; plafond propre et explicite si MonoGame ou mgfxc empêchent un nombre libre (T05.03). | SANS ADR (architecture/format/API/backend) |
| E6 | T02.01 : un même `ShaderWrapper` partagé entre plusieurs `ShaderVariantKey` ne doit pas réutiliser une technique obsolète sur un cache hit ; `ShaderVariantLibrary` réapplique la technique demandée de façon déterministe, avec test de régression d'abord. | SANS ADR (architecture/format/API/backend) |
| E7 | T02.02 : contrat ou descripteur stable de capacités du material, lisible par le renderer, consulté d'abord par `RenderFeatureResolver` et `EffectiveShaderResolver`, avec repli legacy si nécessaire. | SANS ADR (architecture/format/API/backend) |
| E8 | T02.03 et T02.04 : `MaterialCompiler` et `MaterialInstancePropertyBlockMapper` extensibles par définition au lieu d'un `switch` sur `definition.Id` ; `MaterialDefinitionRegistry` ouvert (définitions built-in extraites du mécanisme, API d'enregistrement explicite pour définitions et services associés) ; sort de `TryGetByRuntimeType` (conserver, remplacer ou supprimer) laissé à décider à l'exécution ; propagation du hot reload préservée. | SANS ADR (architecture/format/API/backend) |
| E9 | T03.01 : `RenderItem` (ou un objet associé) porte une référence stable vers les données compilées utiles au draw (`shader`, `features`, `queue`, `textures`, `states`), sans dupliquer ces informations dans plusieurs champs dérivés ; hot reload maintenu pendant la migration. | SANS ADR (architecture/format/API/backend) |
| E10 | T03.02 : `CompiledMaterial` doit représenter complètement l'état reflection ou cubemap chargé par le runtime (aujourd'hui `reflection_texture` stocké à `null` dans `BuildResolvedTextures`) ; à décider : normaliser par sémantique ou par un type de ressource compilée plus riche. | SANS ADR (architecture/format/API/backend) |
| E11 | T03.03 : statuer sur le rôle de `MaterialBase.GetFeatures(...)`, `CompiledMaterial.Features`, `RenderFeatureResolver` et des property blocks, puis supprimer ou déprécier les APIs redondantes non consommées. | SANS ADR (architecture/format/API/backend) |
| E12 | T04.01 : le renderer skinned (`SkinnedMeshRendererComponent`, qui hardcode `skinEffect`, ses états et ses defaults) réutilise les mêmes services de résolution shader, features et états que le rendu statique, ou le plan formalise pourquoi le skinned reste une voie séparée. | SANS ADR (architecture/format/API/backend) |
| E13 | T05.01bis, T05.02, T05.05, T05.06 : `basicEffect.fx` renommé `LitForward.fx` (ids, alias, docs, tests) ; politique canonique de variantes (`ShaderVariantLibrary.BuildTechniqueName(...)` couvre `NormalMap`, `Reflection`, `VertexColor`, `Instanced` ou documente pourquoi non) ; shaders utilitaires à rôle explicite (`SpriteBatch.fx`, `DebugPrimitiveColor.fx`, `DebugSolidColor.fx`, `DebugAxis.fx` éventuel) sortis du périmètre de l'architecture materials ; convention de nommage proposée : shaders materials en PascalCase sémantique (`LitForward.fx`, `UnlitTexture.fx`, `SkinnedLit.fx`), shaders debug avec préfixe `Debug`, shaders 2D ou blit à rôle explicite (`SpriteBatch.fx`, `BlitTexture.fx`), includes partagés avec suffixe `Common` ou rôle explicite (`LightingCommon.fxh`, `VertexStructures.fxh`, `ShaderMacros.fxh`). | SANS ADR (architecture/format/API/backend) |
| E14 | T06.01 : parsing des diagnostics `mgfxc` de `CasaEngine.Shaders/ShaderCompiler.ProcessErrorsAndWarnings(...)` corrigé (regex et index de groupes incohérents), logique testable sans lancer `mgfxc`. | SANS ADR (architecture/format/API/backend) |
| E15 | Conduite : une tâche à la fois, commit entre chaque tâche avec mise à jour du statut, une hypothèse fausse après relecture du code est documentée et la tâche close sans refactor forcé, tests ciblés dans `CasaEngine.Tests` pour la logique pure, au moins un test de non-régression par bug corrigé, validation visuelle de la démo ou du renderer le plus proche, build `dotnet build CasaEngine.Editor.MonoGame.sln -c Debug --no-restore` ; ordre recommandé : Phase 1, T02.01, T02.02 à T02.04, Phase 3, Phase 4, Phase 5, Phase 6. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Les 23 tâches (T01.01 à T01.04, T02.01 à T02.04, T03.01 à T03.03, T04.01, T04.02, T05.01, T05.01bis, T05.02 à T05.06, T06.01 à T06.03) sont ✅ ; le plan n'écrit aucune note de validation par tâche, aucun hash de commit, aucune date, aucune branche et aucun commit de fusion ; le triage ne contient pas de section pour ce plan.
- Issues non écrites dans le plan (« à décider » à l'exécution, résultat non précisé dans le plan) : sort de `TryGetByRuntimeType` (E8), forme de la représentation de la reflection compilée (E10), rôle retenu pour `GetFeatures(...)` (E11), skinned aligné ou voie séparée formalisée (E12), plafond de lumières retenu (E5), nom final et sort de `axisComponent.fx` (E4, E13), clarification du rôle des deux chargeurs `.material` (supprimés par T04.02 selon E3).
- Écart à signaler : ADR-0012 liste comme ouverts quatre écarts (descripteur compilé unique dans le draw path, recouvrement `GetFeatures()` et `RenderFeatureResolver`, recouvrement `ShaderVariantLibrary` et `SelectTechnique(...)`, reflection dans `CompiledMaterial.Textures`) que les tâches T02 à T03 de ce plan traitent ; aucune ADR n'enregistre leur résolution.
- Documents de même sujet existant dans `docs/engine` (le plan ne nomme que `docs/engine/materials-workflow.md`, T06.03) : `materials-sources-of-truth.md`, `material-hot-reload-flow.md`, `shader-naming-convention.md`, et dans `docs/audits` : `material-shader-class-audit.md` ; le lien de provenance avec ce plan n'est pas écrit dans le plan.

## `material-system-modernization-tasks.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | Shader variants branchés dans le chemin de rendu normal : `EffectiveShaderResolver` détermine le shader effectif même si `ShaderAssetId` est vide, avec fallbacks stables pour `LitDiffuseMaterial` et `UnlitTextureMaterial` ; `legacyShader` n'est plus le chemin principal ; alias de techniques déclarés pour `basicEffect` et `UnlitTexture`, avec repli si une permutation manque. | SANS ADR (architecture/format/API/backend) |
| E2 | Features runtime calculées par un `RenderFeatureResolver` unique (matériau + mesh + chemin de draw) : `ShaderFeature` complété (`Transparent`, couvrant `NormalMap`, `AlphaTest`, `Skinned`, `Instanced`, `VertexColor`) ; features du matériau (`BaseColorTexture`, `NormalMap`, `Emissive`, `AlphaTest`, `Transparent`) structurelles sans mélanger les valeurs artistiques ; `Skinned`, `Instanced`, `VertexColor` remontés des données de draw réelles, un matériau seul ne déclare pas des features qui appartiennent au mesh ou à la passe ; branché dans `StaticMeshRendererComponent` et la voie skinned. | SANS ADR (architecture/format/API/backend) |
| E3 | `RenderStats` réelles par vue : stats qui survivent au `Flush()` local et accessibles au pipeline de vue, `OpaqueItems`, `TransparentItems` et `TextureBinds` alimentés (en plus de `EffectBinds` et `StateChanges`), affichage dans `DebugOverlay` (draw calls, effect binds, texture binds, state changes, compteurs opaques et transparents), lisible en split-screen ; validation sur `SplitScreenDemo` ou `ViewManagerSandbox`. | SANS ADR (architecture/format/API/backend) |
| E4 | Séparation authoring / runtime : `MaterialDefinition` et `MaterialPropertyDefinition` (groupes, types, flags, défauts, métadonnées éditoriales), `MaterialValue` typée (`Float`, `Int`, `Bool`, `Color`, `Vector`, `Texture`, `Enum`, sans dictionnaires `string -> object` pour l'authoring), `MaterialAsset` (`DefinitionId`, valeurs persistantes, parent éventuel, options structurelles, render states encadrés), `CompiledMaterial` (shader effectif, permutation, textures résolues, états préparés), `MaterialCompiler` minimal pour `LitDiffuse` et `UnlitTexture`, `MaterialCache` avec invalidation. | ADR-0012 (rôles gelés des types : `MaterialDefinition`, `MaterialAsset`, `MaterialCompiler` canoniques, `CompiledMaterial` transitoire, `MaterialCache` cache) |
| E5 | Migration sans casser la compatibilité : format de sérialisation de `MaterialAsset` dans `.material`, lisible et stable ; adaptateur legacy `.material` vers `MaterialAsset` (les anciens JSON `MaterialBase` restent lisibles) ; `MaterialAsset` compilé vers les matériaux runtime actuels pour que le renderer actuel les consomme ; l'import de static model crée des `MaterialAsset` au lieu de `LitDiffuseMaterial`, en conservant les GUID et le workflow du content browser. | SANS ADR (architecture/format/API/backend) |
| E6 | Éditeur : registre de définitions de propriétés pour générer l'UI (groupes `Surface`, `Normals`, `PBR`, `Emission`, `UV`, `Advanced`), inspecteur MGUI généré sans inspecteur par classe runtime, marqueurs d'override et reset par propriété (héritage parent et enfant), hot reload par invalidation du `MaterialCache` à la sauvegarde ou au rechargement, preview minimal (sphère, cube, plan) avec un preset de lumière simple. | SANS ADR (architecture/format/API/backend) |
| E7 | Overrides par objet : `MaterialInstanceData` distinct de l'asset, mappé vers `MaterialPropertyBlock` au runtime (conservé comme outil runtime transitoire et performant, pas de duplication d'assets pour des changements par entité) ; `StaticModelComponent` porte les overrides par slot (`SlotName` / `SlotIndex` stables) sur l'asset ou l'instance authoring, avec compatibilité de réimport et avertissements utiles pour les orphelins. | ADR-0012 (`MaterialInstanceData` et `MaterialPropertyBlock` canoniques) |
| E8 | T08.00 : résolution centralisée des états de pipeline liés à la transparence, cohérence authoring et runtime entre `MaterialAsset`, queue de rendu, blend state, depth state et variantes texturées ou non, propriété `AffectsTransparency` corrigée là où elle ne respectait pas l'architecture. | SANS ADR (architecture/format/API/backend) |
| E9 | Ne pas confondre variant de material (asset parent et enfant), variant de shader (permutation de technique) et override par objet rendu ; garder `MaterialPropertyBlock` comme outil runtime même avec `MaterialInstanceData` au-dessus. | SANS ADR (architecture/format/API/backend) |
| E10 | Conduite : ne pas réécrire tout le renderer d'un coup, migration compatible à chaque tâche, ne pas brancher l'éditeur sur des types authoring instables (stabiliser d'abord `MaterialAsset` et `CompiledMaterial`), préserver assets et démos existants ; une tâche à la fois avec build borné `dotnet build CasaEngine.Editor.MonoGame.sln -c Debug --no-restore`, tests filtrés, un commit par tâche incluant le plan ; ordre des phases 1 à 8. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Les tâches des huit phases (T01.01 à T08.04, soit 38 tâches) sont ✅ ; le plan n'écrit ni notes de validation par tâche, ni hash de commit, ni date, ni branche, ni commit de fusion ; le triage ne contient pas de section pour ce plan. Aucun point ouvert nommé.
- Risques écrits, non résolus par le plan : casser le rendu existant en branchant trop tôt les variants, mélanger feature flags, valeurs artistiques et render states, faire entrer l'éditeur trop tôt, perdre la compatibilité avec les `.material` existants, faire fuiter des objets runtime ou GPU dans les assets éditoriaux.
- Documents : le plan demande en T03.04 de documenter la démo de référence des stats et en T08.03 le workflow materials ; il ne nomme pas les fichiers (document voisin existant : `docs/engine/materials-workflow.md`, rapprochement non écrit dans le plan).


## Seconde lecture des plans `sans tableau D`

Lecture indépendante des sept plans sans tableau de décisions, originaux contre sections ci-dessus. Numéros de ligne de l'original (`git show 8db18fc9:docs/tasks/archive/<fichier>`). Rien d'omis pour `forward-lighting-shadows-plan.md`, `material-inspector-stability-plan.md` et `material-preview-physics-isolation-plan.md`. Les décisions d'architecture, de format, d'API et de backend des sept plans sont couvertes. Compléments relevés (critères d'acceptation, tâches de test et de démo) :

- `light-component-editor-visualization-tasks.md`, L103 : « Changer `LightComponent.Type` dans l'inspector change l'icône sans redémarrer l'éditeur. » L106 : « Les helpers suivent les changements de `Range`, d'angles de spot, de position et d'orientation. » L107 : « Les overlays ne cassent pas le gizmo transform, la grille, l'axe ni la composition MGUI. »
- `light-component-implementation-plan.md`, L61 : « Un utilisateur peut ajouter un `LightComponent` depuis l'éditeur, changer son type entre `Directional`, `Point`, `Spot`, sauvegarder puis recharger sans perte. » L63 : « Les matériaux lit forward utilisent les trois familles de lumières au runtime. » L171 : « changer `Type` entre `Directional`, `Point`, `Spot` ne casse pas l'inspector ». L221 : « le cache de lumière reste cohérent quand le world ou l'environnement changent ».
- `material-shader-deep-audit-tasks.md`, L113 (T01.02) : « Pour chaque classe, la marquer comme `active`, `migration target`, `transition`, `suspect dead code` ou `a optimiser`. » L122 (T01.03) : « Faire un inventaire `fichier effect -> consumers C# -> type de shader -> utilitaire ou material-facing -> risque si suppression/refactor`. » L133 (T01.04, question ouverte) : « Vérifier si les changements de code shader eux-mêmes disposent d'un chemin de refresh cohérent ou s'il manque une stratégie séparée. » L266-269 (T05.01) : « Vérifier systématiquement les permutations des shaders materials » ; « Ajouter des tests ou une validation de chargement pour éviter les régressions silencieuses. » L290 (T05.02) : « Réduire la dépendance au `SelectTechnique(...)` impératif dans les classes material quand c'est possible. » L300 (T05.03) : « strategie de culling forward raisonnable ». L367-369 (T06.02) : « Ajouter des checks ou smoke tests bornés sur le hot reload editor/runtime pour les régressions les plus critiques. » ; « Ajouter au moins un test de non-régression par bug ou fragilité corrigée dans les phases précédentes. »
- `material-system-modernization-tasks.md`, L55 : « Une demo permet de verifier visuellement variants, transparence, stats et overrides ». L142-145 (T02.06) : « Cadrer le comportement attendu de `RenderFeatureResolver`. » ; « Cadrer le mapping variant -> technique. » L184-187 (T03.04) : « Verifier visuellement que les stats changent quand on change vue, materiaux ou transparence. » ; « Documenter la demo de reference pour les futures regressions. » L297-300 (T05.05) : « Garantir que le nouveau loader ne casse pas les `.material` existants. » L417-419 (T08.01) : « Ajouter un cas visible `AlphaTest` / `Transparent` / `NormalMap`. » L427-430 (T08.02) : « Rendre evidente l'utilite des `RenderStats` en split-screen ou multi-view. » ; « Donner un scenario de regression simple. »

## ADR de rattrapage

Décision de l'auteur du 2026-11-30 : une ADR `Proposed` par plan reprend ses lignes `SANS ADR (architecture/format/API/backend)`. Les lignes `SANS ADR (conduite de chantier)` ne deviennent pas des ADR.

| Plan | ADR | Lignes reprises |
|---|---|---|
| `entity-asset-remote-tasks.md` | [ADR-0205](../decisions/0205-backfill-entity-asset-remote.md) | 6 |
| `forward-lighting-shadows-plan.md` | [ADR-0206](../decisions/0206-backfill-forward-lighting-shadows.md) | 9 |
| `known-defects-gltf-alpha-probe-tasks.md` | [ADR-0207](../decisions/0207-backfill-known-defects-gltf-alpha-probe.md) | 7 |
| `light-component-editor-visualization-tasks.md` | [ADR-0208](../decisions/0208-backfill-light-component-editor-visualization.md) | 7 |
| `light-component-implementation-plan.md` | [ADR-0209](../decisions/0209-backfill-light-component.md) | 7 |
| `material-inspector-stability-plan.md` | [ADR-0210](../decisions/0210-backfill-material-inspector-stability.md) | 4 |
| `material-preview-physics-isolation-plan.md` | [ADR-0211](../decisions/0211-backfill-material-preview-physics-isolation.md) | 2 |
| `material-shader-deep-audit-tasks.md` | [ADR-0212](../decisions/0212-backfill-material-shader-deep-audit.md) | 13 |
| `material-system-modernization-tasks.md` | [ADR-0213](../decisions/0213-backfill-material-system-modernization.md) | 7 |
