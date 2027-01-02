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
- [x] ✅ 0.3 (S) Relire et essayer `MGGraphView` avec 30 puis 60 nœuds dans un panneau d'essai non livré (D12). Noter ici les mesures, les défauts et l'effet sur l'étape 3.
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

- [x] ✅ 1.7 (S) Ramener à la borne la plus proche une valeur hors des bornes d'un type de projet, avec un avertissement (O2).
  - Tests : matériau, valeur par objet, bornes resserrées après la lecture ; un avertissement par matériau et par réglage. Seuls les réglages `Float` ont des bornes.
  - Documentation : `material-definitions.md`.
  - Commit : `fix(materials): clamp an out of bounds value instead of ignoring it`
  - Relecture du 2027-01-02, défaut 1 : des bornes resserrées pendant que le matériau ouvert a des modifications effaçaient la valeur. Elle est maintenant ramenée à la borne (test rouge, puis vert).
  - Relecture du 2027-01-02, défaut 2 : NaN et les infinis passaient les bornes. Une valeur de matériau, d'objet ou donnée par code est ignorée avec un avertissement ; un `.matdef` qui en porte un dans `default`, `min` ou `max` est refusé comme les autres erreurs du fichier (9 tests rouges, puis verts).
  - Relecture du 2027-01-02, défaut 3 : l'avertissement d'une valeur par objet nomme maintenant le composant et son entité, une fois par composant (2 tests rouges, puis verts).
- [x] ✅ 3.0 (M) MGUI, avant l'écran des nœuds (O1) : garder dans l'élément la forme intérieure et la découpe arrondie, ne rien calculer pour un pinceau nul, dessiner le bord de `MGRectangle` sans créer de pinceau, borner le cache global de `MGBoxGeometryBuilder`.
  - D'abord mesurer que le cache grossit quand la vue se déplace. Rendu identique au pixel près. Puis remesurer 30 et 60 nœuds en Release : 0 octet au repos, 2 ms et 4 ms ; seuil manqué : arrêt et chiffres.
  - Tests : MGUI ; cache borné, 0 octet, mêmes pixels.
  - Commit : MGUI (branche dédiée, ADR MGUI 0076 si une décision le demande), puis `chore(mgui): update the box geometry cache`
  - Fait le 2027-01-02 : MGUI `f3dab6a8` (branche `perf/graph-draw-allocations`), ADR MGUI 0076. Le cache grossissait bien : de 65 à 11 327 entrées (30 nœuds) et de 125 à 23 143 (60 nœuds) après 200 pas de déplacement ; il est maintenant vidé à 4096. Deux causes d'allocation s'ajoutaient à celles de la relecture : `MGOverlayPanel` retriait ses enfants à chaque dessin (976 octets même sans nœud).
  - Éditeur en Release, mêmes machine et panneau d'essai qu'en 0.3 (panneau temporaire, non livré), autres lots actifs :

    | Nœuds | Octets par image au repos, avant → après | Temps par image, médiane après (étendue des relevés) | Seuil |
    | --- | --- | --- | --- |
    | 30 | 119 776 → 0 | 1,9 ms (1,7 à 2,8) | 2 ms |
    | 60 | 238 576 → 0 | 3,9 ms (3,4 à 4,9) | 4 ms |

  - Le temps n'a pas changé : en alternant les deux binaires, avant et après se recouvrent. Les seuils tiennent en médiane, avec très peu de marge, et un relevé sous charge est monté à 7 ms. Rendu identique au pixel près à 30 et à 60 nœuds (0 pixel différent).
  - Le 2027-01-02, le coordinateur confirme le seuil comme tenu à la médiane et demande de poursuivre : la marge faible (30 nœuds : 1,9 ms pour 2 ms ; 60 nœuds : 3,9 ms pour 4 ms) et les relevés hauts (2,8 ms, 4,9 ms, 7 ms sous charge) restent à surveiller.
  - Tests : MGUI 6008 réussis (trois passages), éditeur, Content Browser et UI de CasaEngine 5974 réussis, les deux solutions construites.

- [x] ✅ 3.1 (M) Ajouter à MGUI les quatre points de D11, et les correctifs trouvés en 0.3. Commit dans le sous-module, puis mise à jour de la référence.
  - Dépend de : 0.3, 2.5, 3.0.
  - Fichiers : `MGUI/MGUI.Core/UI/MGGraphControls.cs`, `MGUI/MGUI.Core/UI/Graph/`.
  - Tests : suite `Graph` de MGUI, comportement par défaut inchangé, un test par ajout. Guide `graph-view-v1-guide.md` à jour.
  - Commit : `feat(graph): let a host supply type rules and history` (MGUI), `chore(mgui): update the graph control` (ici)
  - Fait le 2027-01-02 : MGUI `72e31f06` (branche `feat/graph-host-hooks`, sur celle de 3.0), ADR MGUI 0078 (numéro 0077 à l'origine, déjà pris par les curseurs ; `3dbf7c09`). La bordure d'erreur d'un nœud, utile à 3.4, est ajoutée par `db79a601`. Les quatre ajouts de D11, plus un cinquième nécessaire à 3.2 : un nœud marqué permanent (le nœud `surface`) ne se supprime ni ne se copie. L'annulation d'un débranchement ne revalide plus le fil. Les couleurs de grille et de fil vues en 0.3 se règlent dans l'éditeur (3.2), pas dans MGUI.
  - Tests : MGUI `Graph` 131 réussis, `Architecture` 2446 réussis ; les deux solutions construites.
- [x] ✅ 3.2 (L) Ouvrir, créer et enregistrer un graphe comme document : palette des 20 nœuds, commentaires, copier-coller, historique de l'éditeur, question à la fermeture, lecture seule (D11).
  - Dépend de : 3.1.
  - Fichiers : `CasaEngine.Editor/Controls/MaterialGraphPanel.cs` et `GameEditor.MaterialGraph.cs`, nouveaux ; menu du Content Browser.
  - Ctrl+Z, voir O1 : le graphe ne doit annuler que dans son document ; test rouge d'abord, vert après.
  - Fichiers partagés (O3) : quand l'enregistrement refuse de générer, proposer dans l'écran « Générer ses propres fichiers », qui vide les deux identifiants du graphe ouvert et enregistre. Cela suffit quand la copie a un autre nom ou un autre dossier ; pour le nom repris d'un graphe renommé, seul un autre nom convient.
  - Tests : scénario « Annulation du graphe » pour chaque geste ; raccourcis de l'éditeur non pris ; deux graphes ouverts ; ouvrir sans modifier n'écrit rien.
  - Documentation : nouveau guide `material-graph-editor.md` dans `docs/editor/`, index ; `docs/editor/graph_node_architecture_recommendation.md` et ses notes.
  - Commit : `feat(editor): edit material graphs`
  - Fait le 2027-01-02. Ctrl+Z : test rouge (« Expected 2, Actual 1 »), puis vert ; vu dans l'éditeur, une frappe n'annule que le graphe, le renommage d'entité fait avant reste. La grille et les fils sont atténués. Un graphe renommé, déplacé ou supprimé pendant qu'il est ouvert n'est pas suivi : son enregistrement est refusé. La valeur par défaut d'une entrée non branchée ne s'affiche pas avant 3.3.
  - Non essayé dans l'éditeur : création par le menu du dossier, coller, commentaires, questions après enregistrement et à la fermeture.
- [x] ✅ 3.3 (M) Inspector du nœud choisi et de la surface : valeurs, nom, bornes et défaut d'un réglage, filtrage d'une texture, mode de surface.
  - Dépend de : 3.2.
  - Tests : une entrée par modification ; texte en cours validé avant d'enregistrer ; renommer garde les valeurs des matériaux.
  - Documentation : `material-graph-editor.md`.
  - Commit : `feat(editor): edit the values of a material graph node`
  - Fait le 2027-01-02. Sans sélection, l'Inspector montre la surface. La clé d'un réglage est montrée mais ne change jamais. Vu dans l'éditeur : un nom saisi sans Entrée est enregistré par Ctrl+S. La liste « Surface » est tronquée à la largeur par défaut de la colonne. Des bornes qui excluent la valeur par défaut ne sont signalées qu'à l'enregistrement, jusqu'aux erreurs de 3.4.
- [x] ✅ 3.3b Corrections de la relecture de 3.1 et 3.2 (neuf défauts, tests rouges avant).
  - Fait le 2027-01-02 : `512086d9b` (défauts 1 et 2), puis le commit suivant (3 à 7 et 9) ; MGUI `f4cc44d7` (7) et `3dbf7c09` (8). Vu dans l'éditeur, sur une copie : la question d'un graphe changé sur le disque (No laisse le fichier), celle des fichiers générés après la fermeture de l'onglet et en quittant (Yes les remplace ; quitter s'arrête une fois). Sans test automatique : la question après fermeture, l'arrêt du quitter, la boîte d'un graphe renommé.
- [x] ✅ 3.4 (M) Aperçu, Apply, forme de l'aperçu, erreurs sur les nœuds, code généré en lecture seule, compteur et limites, avertissement d'ombre (D9, D10, D13). Apply automatique seulement si 0.2 l'autorise.
  - Dépend de : 3.3.
  - Fichiers : `MaterialGraphPanel.cs`, `MaterialPreviewViewport.cs`, `MaterialAssetInspectorPanel.cs` (forme).
  - Tests : scénarios « Aperçu », « Erreur montrée sur le nœud », « Limites de coût », « Ombre annoncée » ; compilation terminée après la fermeture ignorée ; deux Apply rapprochés gardent le dernier.
  - Documentation : `material-graph-editor.md`, `docs/editor/materials-and-shaders-editor.md`.
  - Commit : `feat(editor): preview a material graph with its errors and cost`
  - Fait le 2027-01-02. Apply automatique : 500 ms après le dernier changement, activé à l'ouverture, désactivable. La forme est aussi au choix dans le document d'un matériau ; cube et plan sont réduits à la taille de la sphère, ils débordaient de la vue. Vu dans l'éditeur, sur une copie : aperçu, valeur changée, cube, code, erreur de type sur le nœud, liste des formes du matériau. Non essayés dans l'éditeur : Apply avec l'automatique coupé, plan, erreur du compilateur.
  - Validation : les deux solutions 0 erreur, `openspec validate --all` 130/130, `check_docs.py --strict` 0. Tests ciblés : un premier passage a donné 10089 réussis et 1 rouge (`Assert.ThrowsAny`, type d'exception), dont le nom n'a pas été gardé ; le second passage, avec journal détaillé, donne 10090 sur 10090. Le test intermittent n'est pas identifié.
- [x] ✅ 3.4b Corrections de la relecture de 3.4 (`revue-graphe-34-2027-01-02.md`).
  - Fait le 2027-01-02, après la fusion de `main` (lot 8, MGUI `140f9ae5`). Défauts 1 à 4 : l'Apply automatique ne valide plus le texte en cours de frappe ; un graphe impossible à compiler garde la demande jusqu'à sa correction ; les erreurs de validation ne sont plus gardées comme erreurs du compilateur ; une copie de même nom dans un autre dossier se voit proposer ses fichiers. Mineurs 5 à 8 : rien n'est écrit si le graphe a été renommé pendant la compilation ; une compilation plus ancienne ne remplace plus l'aperçu ; l'aperçu ne garde que deux effets (sans test : il faut un appareil graphique) ; « Replace them? » a `No` par défaut (sans test, vu dans l'éditeur en 3.7). Tests ajoutés pour les anciens défauts 5 (la boîte) et 6 (la question après la fermeture). 6 tests rouges avant, verts après ; `MaterialGraph` : 223/223.
- [x] ✅ 3.5 (S) **Tools > Regenerate material graphs** et message à l'ouverture (D8).
  - Dépend de : 3.4.
  - Tests : scénario « Gabarit plus récent » ; fichier modifié à la main laissé et nommé ; bilan affiché.
  - Documentation : `material-graph-editor.md`.
  - Fait le 2027-01-02. `MaterialGraphRegeneration` (EditorServices) compile hors du fil du jeu et écrit comme un enregistrement ; seuls les graphes d'un gabarit plus ancien sont refaits. Un fichier généré modifié à la main est gardé et nommé dans le bilan, sans question. 5 tests ; `MaterialGraph` : 228/228. La boîte à l'ouverture et la commande du menu sont essayées dans l'éditeur en 3.7.
  - Commit : `feat(editor): regenerate material graphs on demand`
- [x] ✅ 3.6 (M) Commandes à distance du graphe (D15).
  - Dépend de : 3.4.
  - Fichiers : `CasaEngine.Editor/Remote/`.
  - Tests : chaque commande, ses refus et son annulation ; scénario « Construire le bouclier ».
  - Documentation : `docs/editor/editor-remote-control.md`.
  - Fait le 2027-01-02. Neuf commandes `material_graph.*`. `history.undo`/`.redo` acceptent en plus le fichier `.materialgraph` comme `context` : un graphe n'a pas d'identifiant d'asset, et le guide disait à tort (3.2) qu'elles l'annulaient déjà. `material_graph.save` ne pose aucune question et rend les fichiers gardés ou refusés. 4 tests (bouclier construit de zéro, annulation, refus, erreurs) ; `MaterialGraph` et `Remote` : 927/927 au second passage, le premier ayant échoué sur le seul compte de commandes (76 → 85).
  - Commit : `feat(remote): edit material graphs`
- [x] ✅ 3.7 (M) Essayer et expliquer : bouclier construit de zéro par rejeu d'entrées, trois variantes, une erreur corrigée, annulation complète, publication. Tutoriel et captures.
  - Dépend de : 3.5, 3.6.
  - Documentation : nouveau tutoriel `material-graph.md` dans `docs/tutorials/`, captures et leur table, ligne S12, `check_docs --strict`, relecture indépendante.
  - Fait le 2027-01-02, dans l'éditeur, sur une copie : 16 blocs et 20 liens par rejeu d'entrées, erreur de bornes corrigée, Apply avec l'automatique coupé, forme plan, annulation complète puis rétablissement, trois matériaux, publication. Non rejoués : les menus (le rejeu ne les ouvre pas : commandes à distance et ligne de commande à la place). Aucune erreur du compilateur n'a pu être provoquée depuis un graphe (582 instructions compilent). La relecture indépendante reste celle du coordinateur.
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

Réponses du 2027-01-02, après les étapes 1 et 2 (captures acceptées) :

- O1 : une petite tâche MGUI (3.0) avant l'écran des nœuds, qui garde dans l'élément la forme intérieure et la découpe arrondie et borne le cache global. Seuil de temps relevé à 4 ms pour 60 nœuds (2 ms pour 30), 0 octet par image au repos.
- O2 : une valeur hors des bornes est ramenée à la borne la plus proche, avec un avertissement qui nomme le fichier, le réglage, la valeur lue et la valeur retenue, pour le matériau comme pour les valeurs par objet.

  **Suite complète.** Lot jour 8 (`integration/day-lot-8`, `714da9676`, MGUI `140f9ae5`), 2027-01-02 : suite complète par groupes sous le chien de garde, MGUI 6089 tests réussis (24 groupes), moteur 26065 réussis et 1 mesure non lancée (43 groupes), aucun échec. Les tâches encore ouvertes le restent.

  **Suite complète.** Lot jour 9 (`integration/day-lot-9`, `2cbe37f33`, MGUI `0421eae0d`), 2027-01-02 : suite complète par groupes sous le chien de garde, MGUI 6135 tests réussis (24 groupes), moteur 26197 réussis et 1 mesure non lancée (43 groupes), aucun échec. Les tâches encore ouvertes le restent.

## Points ouverts

- O1 (0.3, D12) : réglé, voir « Réponses de l'auteur ». Analyse : relecture `E:/temp-ai/CasaEngineMonogame/revue-material-graph-etape0-2027-01-02.md`.
- O2 (relecture de l'étape 1) : réglé, voir « Réponses de l'auteur ».
- O3 (2.4) : réglé après la relecture de l'étape 2. La copie d'un `.materialgraph` dans le Content Browser vide les deux identifiants ; quand deux graphes du projet nomment les mêmes fichiers générés, l'enregistrement écrit le `.materialgraph` et refuse le `.fx` et le `.matdef`, avec un message propre à la copie et un autre au nom repris d'un graphe renommé (« Enregistrement sûr », sans exception).

## Relecture de l'étape 2

Les neuf défauts de la relecture du 2027-01-02 sont corrigés : copie d'un graphe (1), identifiants repris des fichiers voisins catalogués (2), clé inconnue refusée (3), fichier plus récent ouvert en lecture seule (4), nombres non finis (5), clé finissant par un saut de ligne (6), couple `.matdef` et `.fx` (7), graphe compilé et graphe écrit identiques (8), tableaux d'un effet et référence dans `overview.md` (9).

Relecture des corrections : le `.materialgraph` est écrit même quand la génération est refusée (le travail en cours n'est plus perdu), et un voisin illisible faute de droits n'arrête plus l'enregistrement.

## Workflow follow-up

- Relecture du lot 8, à faire plus tard dans une tâche MGUI à part, avec comparaison de pixels : arrondir l'en-tête d'un nœud et se passer du stencil (environ 35 % de temps en moins à la mesure).
- Le plafond de 4096 formes du cache de dessin de MGUI est global (ADR MGUI 0076) : une image qui en demanderait plus viderait le cache en boucle. Un graphe de 60 nœuds en demande 125.
- Après 4.1, l'auteur essaie et juge. S'il continue, ordre conseillé : ombres (4), éclairage (5), nœud de code (6), modèles animés (7), particules ; un changement chacun.
- Archivage après son accord.

## Lots 9 et 10 (2027-01-02)

- Fait : un graphe neuf entre au catalogue ; renommé pendant qu'il est ouvert, il s'enregistre dans son nouveau fichier ; Entrée valide un nom du Content Browser ; Ctrl+S remet à jour les fichiers générés d'un graphe non modifié ; « Preview out of date » ; les blocs qu'un agrandissement du panneau fait entrer à l'écran sont dessinés (MGUI) ; exemple commenté ; tutoriel rejoué (étapes 1 à 13 dans l'éditeur, 14 en ligne de commande). Un second fil sur une entrée remplace le premier (décision de l'auteur, `spec.md`).
- Le test du renommage bloquait le processus de test : 18 tests de la classe du panneau ne tournaient pas alors que le bilan disait « Réussi ». Corrigé ; 1537 tests ciblés sur 1537, passage « Completed ».
- Relecture de fin : un onglet dont le fichier ne peut plus être suivi n'est plus celui d'un graphe recréé au même nom (il reste ouvert avec ses changements) ; tout enregistrement refusé s'affiche dans une boîte.
- Mineurs de la même relecture : effet non généré après un enregistrement affiché dans une boîte, nom collé avec son saut de ligne gardé, fichiers d'une copie reconnus quand l'original a été renommé ailleurs, tests ajoutés. 1544 tests ciblés sur 1544, passage « Completed ».
- Documentation de la même relecture : étape 12 et commentaires du tutoriel, en-tête et comportements du guide de l'éditeur, ligne S12 de la couverture. `check_docs --strict` : 0 ; `openspec validate --all` : 131 sur 131.
- Suite de la relecture : Entrée en mode Insert n'enlève plus de caractère, plus de deuxième boîte après « No », onglets de même nom distingués (« (deleted) », dossier), réponse `errors` de `material_graph.save` testée. 1505 tests ciblés non graphiques sur 1505. L'onglet non rouvert avec le projet reste en l'état.
