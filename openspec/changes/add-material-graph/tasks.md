# Tasks

**Plan approuvé par l'auteur le 2027-01-01. Aucun code avant la fusion de `cutscene-movement-editing`.**

Branche : `feat/material-graph`, depuis `48f0779c1`, à mettre à jour avec `main` avant 0.1.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked. Une tâche, un commit, qui contient la mise à jour de ce fichier et les documents cités. Après chaque tâche de code : build des solutions touchées et tests ciblés. Tests graphiques en série. Essais : sur une copie de projet hors du dépôt, sans la souris ni les préférences de l'auteur, captures regardées.

Tailles : S petite, M moyenne, L grande.

## 0. Preuve (arrêt si 0.2 échoue)

- [x] ✅ 0.1 (M) Écrire le gabarit Unlit pour modèles statiques et le remplir à la main : équivalent d'`UnlitTexture`, puis surface lourde (D1, D4, D5).
  - Fichiers : `CasaEngine.EditorServices/MaterialGraphs/Templates/`, tests.
  - Tests : image identique dans chaque cas de D1 (`[GpuFact]`) ; `sampler_state` réellement appliqué sous OpenGL ; les deux surfaces compilent.
  - Documentation : aucune, rien n'est encore utilisable.
  - Commit : `feat(materials): add the unlit surface template`
  - Fait : `MaterialGraphs/MaterialSurfaceTemplate.cs` et `Templates/UnlitStaticMesh.fxtemplate`. Les quinze cas comparés à `UnlitTexture` ne diffèrent d'aucun pixel ; le filtrage écrit dans le `.fx` l'emporte sur celui du matériau sous OpenGL.
  - Précision apportée à D5 : en Masked, le découpage lit `OpacityMask × Alpha` (l'opacité du matériau), comme `UnlitTexture` quand un matériau s'efface ; sans cela le cas « test alpha, effacé » diffère.
- [x] ✅ 0.2 (S) Mesurer et décider. Ajouter le compteur d'instructions et la mesure du temps, à lancer à la main ; noter ici machine, chiffres et verdict de chaque ligne de D1. Un seuil manqué : ⚠️, question dans « Points ouverts », arrêt complet.
  - Dépend de : 0.1. Machine au repos, aucune suite en cours.
  - Fichiers : `CasaEngine.Shaders/` (compteur), tests, ce fichier.
  - Tests : même compte pour deux compilations ; compte exact sur un petit GLSL écrit pour le test.
  - Commit : `test(materials): measure the surface template against its limits`
  - Mesures du 2027-01-02, AMD Ryzen 9 9900X, Windows 11, charge processeur 9 % au départ (23 % à la fin, d'autres lots sur la machine), compilateur `mgfxc` lancé par `dotnet <dll>`. À relancer : `CASAENGINE_MEASURE_SURFACE=1` et le filtre `MeasureTheTemplate`.

    | Ligne de D1 | Mesure | Limite | Verdict |
    | --- | --- | --- | --- |
    | Compilation de la surface lourde, 10 fois après chauffe | médiane 0,28 s, maximum 0,30 s | 5 s et 10 s | passe |
    | Instructions, surface équivalente | 118 contre 124 pour `Unlit_Textured` | 136 (+10 %) | passe |
    | Instructions, surface lourde | 242 | 384 | passe |
    | Image, quinze cas | 0 pixel différent | 0 | passe |

    La médiane sous 1,5 s autorise l'Apply automatique (D9).
- [ ] ⚠️ 0.3 (S) Relire et essayer `MGGraphView` avec 30 puis 60 nœuds dans un panneau d'essai non livré (D12). Noter ici les mesures, les défauts et l'effet sur l'étape 3.
  - Dépend de : 0.2 réussie.
  - Tests : suite `Graph` de MGUI ; allocation et temps par image mesurés ; rejeu d'entrées et captures.
  - Commit : `docs(openspec): record the trial of the graph control`
  - Essai du 2027-01-02, même machine, MGUI `13ba663b`, éditeur 1600 × 900, panneau d'essai temporaire (non livré, retiré), nœuds à deux entrées et une sortie reliés en chaîne. Suite `Graph` de MGUI : 122 tests passés. Temps : processeur de `Update` + `Draw` de l'élément (moyenne, Release) ; le GPU n'est pas mesuré.

    | Nœuds visibles | Temps par image | Octets alloués par image au repos | Seuil D12 |
    | --- | --- | --- | --- |
    | 0 (témoin) | 0,03 ms | 976 | - |
    | 30 | 1,9 à 2,1 ms | 119 776 | 2 ms : à la limite ; 0 octet : dépassé |
    | 60 | 3,9 à 4,1 ms | 238 576 | 2 ms et 0 octet : dépassés |

    En Debug : 3,6 ms et 8,4 ms. Les octets viennent du dessin (`Update` n'alloue rien) et ne viennent pas des fils. En Debug, à 60 nœuds, des coins droits à la place des coins arrondis font passer de 238 576 à 58 864 octets et de 8,4 à 6,3 ms : le dessin d'un bord arrondi de MGUI (`MGBoxGeometryBuilder.Build`) reconstruit ses tableaux à chaque image. Les 59 Ko restants sont dans le dessin ordinaire des éléments de MGUI. Après un zoom avant (25 nœuds visibles sur 30), le coût baisse : seuls les nœuds visibles comptent.
  - Fonctionne : zoom à la molette, déplacement au bouton du milieu, tirage d'un fil vers le vide avec palette filtrée par type, palette au clic droit et création d'un nœud, suppression, annulation avec Ctrl+Z.
  - Défauts relevés :
    - Ctrl+Z avec le graphe sous le clavier annule dans le graphe **et** dans l'historique de l'éditeur : un renommage d'entité fait avant a été défait par la même frappe. L'éditeur lit le clavier à chaque image (`TryGetHistoryShortcut`, `CasaEngine.Editor/GameEditor.cs`) sans savoir que le graphe a pris la frappe. Défaut localisé, à corriger avec 3.2, où le graphe prend l'historique de l'éditeur.
    - Avec le thème de l'éditeur, la grille et les fils sont d'un blanc très vif, et les fils qui remontent font de larges boucles.
  - Lecture du code : les quatre points de D11 sont confirmés (règles de types instanciées en dur, historique propre au contrôle, aucune commande de propriété de nœud).
  - Effet sur l'étape 3 : aucun défaut de conception vu ; le budget de D12 n'est pas tenu, la décision est dans « Points ouverts ».

## 1. Réglages de matériau sans C#

- [x] ✅ 1.1 (M) Lire, valider et enregistrer les types de projet : `.matdef`, chargement à la demande par le registre, clés ignorées avec avertissement (D2, D3).
  - Dépend de : 0.2 réussie.
  - Fichiers : `Framework/Materials/Definitions/`, `Serialization/MaterialAssetJsonSerializer.cs`, `Constants.cs` ; écriture dans `CasaEngine.EditorServices/Materials/`.
  - Tests : scénarios « Fichier de définition », « Matériaux existants inchangés », « Réglage retiré ou changé de type » ; zéro réglage ; changement de projet ; aller-retour.
  - Documentation : nouveau guide `material-definitions.md` dans `docs/engine/`, index.
  - Commit : `feat(materials): define a material type in a project file`
  - Fait le 2027-01-02. Les 24 `.material` de `Projects/`, lus puis réécrits avant et après le changement, donnent les mêmes octets.
  - Deux points que D2 et D3 ne disaient pas : une valeur hors des bornes d'un type de projet est ignorée comme une valeur du mauvais type ; un réglage sans `default` vaut 0 ramené dans les bornes, `false`, blanc, le vecteur nul ou aucune texture.
  - Le mode de surface (`MaterialSurfaceMode`) passe du gabarit au runtime, qui en a besoin.
- [x] ✅ 1.2 (M) Dessiner ces matériaux : `ParameterMaterial`, mode de surface, temps du monde, textures vides, filtrage, valeurs par objet (D5, D6).
  - Dépend de : 1.1.
  - Fichiers : `Framework/Materials/Runtime/`, `Compilation/MaterialCompiler.cs`, `MaterialRenderStateResolver.cs`, `MaterialInstancePropertyBlockMapper.cs`, `Framework/Rendering/Draw/`, `StaticMeshRendererComponent.cs`.
  - Tests : scénarios « Mode de surface », « Valeurs isolées », « Valeur par objet », « Temps du monde » ; images des matériaux intégrés inchangées ; zéro allocation par dessin.
  - Documentation : `material-definitions.md`, `docs/engine/materials-and-shaders.md`, `docs/architecture/materials-and-shaders.md`.
  - Commit : `feat(materials): draw the materials of a project type`
  - Fait le 2027-01-02. Tests GPU avec un `.fx` écrit à la main : deux matériaux dans les deux ordres, valeur par objet, temps du monde, filtrage rendu au dessin suivant (rouge sans la restauration), `Bind` sans allocation. `CasaEngine.Tests.Rendering` et les tests du gabarit : 3183 passés, dont les images des matériaux intégrés.
  - Choix d'écriture : le filtrage de chaque emplacement est gardé avant un effet propre à un matériau et rétabli après, au lieu d'oublier l'état de `RenderStateCache` ; un paramètre d'effet d'une autre forme que le réglage n'est pas écrit et un avertissement le dit ; un effet écrit à la main sans les noms de technique est dessiné avec sa première technique.
- [x] ✅ 1.3 (M) Recharger dans l'éditeur un `.matdef` modifié et un `.fx` ou `.matdef` ajouté, sans rouvrir le projet ; garder la dernière définition valide.
  - Dépend de : 1.2.
  - Fichiers : `EditorProjectEffectService.cs`, `ProjectEffectSet.cs`, `MaterialDependencyIndex.cs`, `CasaEngineGame.cs`.
  - Tests : scénarios « Réglage ajouté » et « Fichier cassé » ; effet ajouté puis retiré ; matériaux enfants redessinés.
  - Documentation : `docs/engine/material-hot-reload-flow.md`, `docs/engine/project-effect-cache.md`, dont la limite sur un effet ajouté.
  - Commit : `feat(editor): reload project material types`
  - Fait, tests verts. L'attente de `mgfxc` est bornée à 2 minutes (`ProcessLauncher.DefaultRunTimeout`, motif de `CasaEngine.Processes`).
  - Essayé le 2027-01-02 dans l'éditeur, sur une copie de l'exemple de 1.6 : réglage ajouté au `.matdef`, sa ligne apparaît sans réouverture ; fichier cassé, erreur au journal et dernière définition gardée.
- [x] ✅ 1.4 (M) Éditer et créer : lignes de l'Inspector dans l'ordre du fichier, états fixés par le type en lecture seule, temps qui avance dans l'aperçu, « Create Material » sur un `.matdef`, `material.create` et `material.set_render_states` (D15).
  - Dépend de : 1.3.
  - Fichiers : `MaterialDefinitionEditorRegistry.cs`, `MaterialAssetInspectorPanel.cs`, `MaterialPreviewViewport.cs`, menu du Content Browser, `EditorRemoteMaterialCommands.cs`.
  - Tests : lignes, bornes, annulation, enregistrement ; création sans écraser un fichier ; refus à distance ; `cast_shadows` à la création (D13).
  - Documentation : `docs/editor/materials-and-shaders-editor.md`, `docs/editor/content-browser.md`, `docs/editor/editor-remote-control.md`.
  - Commit : `feat(editor): create and edit materials of a project type`
  - Fait, tests verts. Les états fixés par le type sont écrits sous le nom de la définition (« Set by the type »), sans ligne modifiable.
  - Essayé le 2027-01-02 dans l'éditeur, sur la copie : lignes de l'Inspector, aperçu animé, « Create Material » sur `Bands.matdef`.
- [x] ✅ 1.5 (S) Publier et suivre les dépendances (D14). Les deux extensions sont déclarées dès maintenant.
  - Dépend de : 1.1.
  - Fichiers : `PublishExclusions.cs`, `AssetFileFormats.cs`.
  - Tests : contenu du dossier publié, catalogue sans graphe, avertissement à la suppression d'un `.matdef` utilisé.
  - Documentation : `docs/engine/publishing-a-game.md`.
  - Commit : `feat(publishing): ship project material types`
- [x] ✅ 1.6 (S) Créer `Projects/MaterialGraphSample` avec un `.fx` écrit à la main, son `.matdef` et trois matériaux. L'essayer dans l'éditeur et publié.
  - Dépend de : 1.4, 1.5.
  - Tests : chargement de l'exemple ; essai complet, captures ; jeu publié lancé.
  - Documentation : README de l'exemple, `docs/engine/materials-workflow.md`, `docs/engine/materials-sources-of-truth.md`, ligne S12, `check_docs --strict`.
  - Commit : `docs(materials): demonstrate materials without code`
  - Essai du 2027-01-02, sur une copie : éditeur et Play, puis publication. Le jeu publié affiche les trois matériaux et les bandes bougent ; il porte `Bands.mgfxc`, ni `Bands.fx` ni `.materialgraph`. Dans l'éditeur, hors Play, le temps du monde n'avance pas : les bandes ne bougent qu'en Play et dans l'aperçu.

**Point de livraison** : l'étape 1 sert seule.

## 2. Traducteur, sans écran

- [x] ✅ 2.1 (M) Modèle du graphe, lecture et écriture de `.materialgraph`, lecture seule d'un fichier inconnu (D7).
  - Dépend de : 1.2.
  - Fichiers : `CasaEngine.EditorServices/MaterialGraphs/`.
  - Tests : scénarios « Fichier du graphe » ; culture française ; un fichier par erreur.
  - Documentation : nouveau guide `material-graphs.md` dans `docs/engine/`, avec le format, index.
  - Commit : `feat(materials): read and write material graphs`
  - Fait. Un nœud `number`, `color` ou `texture` est un réglage ; `texture` porte aussi son filtrage (`filter`, `wrap`).
- [x] ✅ 2.2 (M) Décrire les 20 types de nœuds une seule fois (ports, types, défauts, libellés) et valider un graphe : liaisons, boucles, limites (D7, D10).
  - Dépend de : 2.1.
  - Tests : table de toutes les liaisons permises et refusées ; boucle ; 16 et 17 textures ; nœud non relié non compté.
  - Commit : `feat(materials): describe and validate material graph nodes`
  - Fait. Les nœuds de calcul prennent le type de ce qui les alimente ; `combine` a trois sorties (`vector2`, `vector3`, `color`). La clé d'un réglage est un nom de code (elle entre dans le nom du paramètre).
- [x] ✅ 2.3 (L) Traduire en `.fx` et `.matdef` : ordre stable, gabarit recopié, lignes nommées, correspondance entre ligne et nœud (D8).
  - Dépend de : 2.2.
  - Tests : fichiers de référence pour chaque nœud et pour les deux graphes de l'exemple ; mêmes octets en culture française ; scénario « Contrôle automatique » ; image de chaque nœud comparée à une valeur calculée (`[GpuFact]`) ; graphe équivalent à `UnlitTexture` identique au pixel.
  - Documentation : `docs/architecture/materials-and-shaders.md`, liste des nœuds dans `material-graphs.md`.
  - Commit : `feat(materials): generate an effect from a material graph`
- [x] ✅ 2.4 (M) Enregistrer sans risque : compiler d'abord, empreintes, fichier modifié à la main, gabarit ancien, erreur ramenée au nœud, coût (D8 à D10).
  - Dépend de : 2.3.
  - Tests : chaque ligne du tableau de D8 ; scénarios « Enregistrement sûr » et « Ligne fautive » ; erreur dans le gabarit ; coût égal à celui de 0.2.
  - Commit : `feat(materials): save a material graph with its generated files`
  - Fait. La première moitié (`MaterialGraphBuild`, compilation) ne touche rien du projet et peut tourner hors du fil du jeu ; la seconde (`MaterialGraphFiles`) écrit. `CasaEngine.EditorServices` référence désormais `CasaEngine.Shaders`. La question à l'auteur avant d'écraser et le message d'un gabarit ancien sont des écrans de l'étape 3 : le service rend la liste des fichiers et la réponse.
- [x] ✅ 2.5 (S) Ajouter à l'exemple le bouclier (trois matériaux) et la dissolution, sous forme de fichiers.
  - Dépend de : 2.4.
  - Tests : les fichiers générés du dépôt sont ceux que le traducteur produit ; trois variantes pour une compilation ; captures.
  - Documentation : README de l'exemple, limite des ombres.
  - Commit : `feat(samples): add a shield and a dissolve material graph`
  - Fait. `GraphWorld.world` : trois boucliers (un seul effet) et une dissolution ; `MaterialWorld` est inchangé. Les ombres de ces quatre matériaux sont coupées. Essayé le 2027-01-02 sur une copie de l'exemple, en édition, en Play et dans l'aperçu de matériau ; Le jeu publié a été essayé le 2027-01-02 sur une copie avec `GraphWorld` en premier monde : il porte `Shield.mgfxc`, `Dissolve.mgfxc` et les deux `.matdef`, ni `.fx`, ni `.materialgraph`, ni `mgfxc` ; trois boucliers de trois couleurs pour un seul effet, dissolution trouée et visible des deux côtés (comparée à la même publication avec `two_sided` à faux) ; le bruit bouge entre deux captures ; aucun avertissement au journal ; `MaterialWorld` s'affiche toujours.

**Point de livraison** : un graphe écrit en JSON, ou par un agent, fonctionne.

## 3. Éditeur

- [ ] ⏳ 3.1 (M) Ajouter à MGUI les quatre points de D11, et les correctifs trouvés en 0.3. Commit dans le sous-module, puis mise à jour de la référence.
  - Dépend de : 0.3, 2.5.
  - Fichiers : `MGUI/MGUI.Core/UI/MGGraphControls.cs`, `MGUI/MGUI.Core/UI/Graph/`.
  - Tests : suite `Graph` de MGUI, comportement par défaut inchangé, un test par ajout. Guide `graph-view-v1-guide.md` à jour.
  - Commit : `feat(graph): let a host supply type rules and history` (MGUI), `chore(mgui): update the graph control` (ici)
- [ ] ⏳ 3.2 (L) Ouvrir, créer et enregistrer un graphe comme document : palette des 20 nœuds, commentaires, copier-coller, historique de l'éditeur, question à la fermeture, lecture seule (D11).
  - Dépend de : 3.1.
  - Fichiers : `CasaEngine.Editor/Controls/MaterialGraphPanel.cs` et `GameEditor.MaterialGraph.cs`, nouveaux ; menu du Content Browser.
  - Ctrl+Z, voir O1 : le graphe ne doit annuler que dans son document ; test rouge d'abord, vert après.
  - Fichiers partagés (O3) : quand l'enregistrement refuse de générer, proposer dans l'écran « Générer ses propres fichiers », qui vide les deux identifiants du graphe ouvert et enregistre. Cela suffit quand la copie a un autre nom ou un autre dossier ; pour le nom repris d'un graphe renommé, seul un autre nom convient.
  - Tests : scénario « Annulation du graphe » pour chaque geste ; raccourcis de l'éditeur non pris ; deux graphes ouverts ; ouvrir sans modifier n'écrit rien.
  - Documentation : nouveau guide `material-graph-editor.md` dans `docs/editor/`, index ; `docs/editor/graph_node_architecture_recommendation.md` et ses notes.
  - Commit : `feat(editor): edit material graphs`
- [ ] ⏳ 3.3 (M) Inspector du nœud choisi et de la surface : valeurs, nom, bornes et défaut d'un réglage, filtrage d'une texture, mode de surface.
  - Dépend de : 3.2.
  - Tests : une entrée par modification ; texte en cours validé avant d'enregistrer ; renommer garde les valeurs des matériaux.
  - Documentation : `material-graph-editor.md`.
  - Commit : `feat(editor): edit the values of a material graph node`
- [ ] ⏳ 3.4 (M) Aperçu, Apply, forme de l'aperçu, erreurs sur les nœuds, code généré en lecture seule, compteur et limites, avertissement d'ombre (D9, D10, D13). Apply automatique seulement si 0.2 l'autorise.
  - Dépend de : 3.3.
  - Fichiers : `MaterialGraphPanel.cs`, `MaterialPreviewViewport.cs`, `MaterialAssetInspectorPanel.cs` (forme).
  - Tests : scénarios « Aperçu », « Erreur montrée sur le nœud », « Limites de coût », « Ombre annoncée » ; compilation terminée après la fermeture ignorée ; deux Apply rapprochés gardent le dernier.
  - Documentation : `material-graph-editor.md`, `docs/editor/materials-and-shaders-editor.md`.
  - Commit : `feat(editor): preview a material graph with its errors and cost`
- [ ] ⏳ 3.5 (S) **Tools > Regenerate material graphs** et message à l'ouverture (D8).
  - Dépend de : 3.4.
  - Tests : scénario « Gabarit plus récent » ; fichier modifié à la main laissé et nommé ; bilan affiché.
  - Documentation : `material-graph-editor.md`.
  - Commit : `feat(editor): regenerate material graphs on demand`
- [ ] ⏳ 3.6 (M) Commandes à distance du graphe (D15).
  - Dépend de : 3.4.
  - Fichiers : `CasaEngine.Editor/Remote/`.
  - Tests : chaque commande, ses refus et son annulation ; scénario « Construire le bouclier ».
  - Documentation : `docs/editor/editor-remote-control.md`.
  - Commit : `feat(remote): edit material graphs`
- [ ] ⏳ 3.7 (M) Essayer et expliquer : bouclier construit de zéro par rejeu d'entrées, trois variantes, une erreur corrigée, annulation complète, publication. Tutoriel et captures.
  - Dépend de : 3.5, 3.6.
  - Documentation : nouveau tutoriel `material-graph.md` dans `docs/tutorials/`, captures et leur table, ligne S12, `check_docs --strict`, relecture indépendante.
  - Commit : `docs(materials): teach the material graph`

## 4. Validation

- [ ] ⏳ 4.1 (S) Build des deux solutions ; suite complète par groupes sous le chien de garde ; tests de MGUI ; revue indépendante du code ; `openspec validate --all`. Noter les résultats ici.
  - Dépend de : toutes.
  - Commit : `docs(openspec): record the validation of the material graph`
  **Suite complète.** Lot jour 7 (`integration/day-lot-7`, `d161c091a`, MGUI `13ba663b`), 2027-01-02 : suite complète par groupes sous le chien de garde, MGUI 6002 tests réussis (24 groupes), moteur 25928 réussis et 1 mesure non lancée (43 groupes), aucun échec ; les deux solutions 0 erreur, `openspec validate --all` 130/130, `check_docs.py --strict` 0. La tâche reste ouverte : les étapes 3 et suivantes ne sont pas faites.

## Décisions de l'auteur

Plan approuvé le 2027-01-01, avec ces quatre réponses :

1. À l'étape 1, le `.matdef` s'écrit à la main. Aucun écran dédié.
2. Un gabarit plus récent ne régénère les graphes que sur demande (D8, tâche 3.5), jamais à l'ouverture du projet.
3. Seuils d'arrêt de l'étape 0 : ceux de D1, dont 5 s de compilation en médiane, +10 % d'instructions et un seul pixel différent.
4. Dans un groupe teinté, la teinte multiplie la couleur du graphe (D5).

## Points ouverts

- O1 (0.3, D12) : `MGGraphView` alloue 3 960 octets par nœud visible et par image au repos (à 30 comme à 60 nœuds), et coûte environ 2 ms pour 30 nœuds, 4 ms pour 60 (Release, moyenne). Le seuil de D12 (0 octet, 2 ms) est dépassé.
  - Cause, à la lecture (relecture du 2027-01-02, non confirmée par une mesure) : `MGBoxGeometryBuilder.Build` a déjà un cache ; ce sont `BuildInteriorFillGeometry`, sans cache, appelé à chaque image pour le fond, la couche du dessus et la découpe arrondie d'un nœud, la copie des points de cette découpe, et deux pinceaux créés par `MGRectangle.DrawSelf` pour les pastilles. Le texte de l'essai ci-dessus, qui accuse `Build`, est faux.
  - À confirmer aussi : le cache global de `Build` n'a pas de limite et sa clé contient la position ; déplacer la vue y ajouterait des entrées sans fin (`CachedGeometryCount` à mesurer pendant un déplacement). À corriger avant 3.2 quelle que soit la réponse.
  - Avis du relecteur (`E:/temp-ai/CasaEngineMonogame/revue-material-graph-etape0-2027-01-02.md`) : (a), une tâche MGUI avant 3.2 qui garde dans l'élément la forme intérieure et la découpe arrondie, ne calcule rien quand le pinceau est nul, dessine le bord de `MGRectangle` sans créer de pinceau et limite le cache global ; garder 0 octet comme but, relever le temps à 4 ms pour 60 nœuds et garder 2 ms pour 30 ; remesurer en Release. La suppression des allocations ne suffira sans doute pas à ramener 60 nœuds à 2 ms.
  - Au choix de l'auteur : (a) ce correctif ; (b) accepter le coût et relever les seuils ; (c) autre. Aucun code MGUI avant sa réponse ; 0.3 et 3.1 restent bloquées. Les étapes 1 et 2 ne sont pas bloquées (D12).
  - Pour 3.2, quelle que soit la réponse : Ctrl+Z avec le graphe sous le clavier annule aussi dans l'éditeur (`TryGetHistoryShortcut`, `CasaEngine.Editor/GameEditor.cs`). Commencer par un test rouge.
- O2 (relecture de l'étape 1) : une valeur hors des bornes d'un type de projet est-elle ignorée (le défaut s'applique, comme aujourd'hui, et l'enregistrement suivant la perd) ou ramenée à la borne la plus proche (avis du relecteur) ? Posée à l'auteur par le coordinateur ; le code n'a pas changé. Les valeurs par objet suivent la même règle : hors bornes, elles sont ignorées et la valeur du matériau s'applique. Ne bloque pas l'étape 2.

- O3 (2.4) : réglé après la relecture de l'étape 2. La copie d'un `.materialgraph` dans le Content Browser vide les deux identifiants ; quand deux graphes du projet nomment les mêmes fichiers générés, l'enregistrement écrit le `.materialgraph` et refuse le `.fx` et le `.matdef`, avec un message propre à la copie et un autre au nom repris d'un graphe renommé (« Enregistrement sûr », sans exception).

## Relecture de l'étape 2

Les neuf défauts de la relecture du 2027-01-02 sont corrigés : copie d'un graphe (1), identifiants repris des fichiers voisins catalogués (2), clé inconnue refusée (3), fichier plus récent ouvert en lecture seule (4), nombres non finis (5), clé finissant par un saut de ligne (6), couple `.matdef` et `.fx` (7), graphe compilé et graphe écrit identiques (8), tableaux d'un effet et référence dans `overview.md` (9).

Relecture des corrections : le `.materialgraph` est écrit même quand la génération est refusée (le travail en cours n'est plus perdu), et un voisin illisible faute de droits n'arrête plus l'enregistrement.

## Workflow follow-up

- Après 4.1, l'auteur essaie et juge. S'il continue, ordre conseillé : ombres (4), éclairage (5), nœud de code (6), modèles animés (7), particules ; un changement chacun.
- Archivage après son accord.
