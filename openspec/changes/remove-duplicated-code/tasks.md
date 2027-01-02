Branche `refactor/remove-duplicated-code`, depuis un `main` qui contient `fix-small-wrong-results` et `remove-dead-code-and-misleading-text`. **Plan à approuver par l'auteur avant tout code.**

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : relire les lieux cités sur le `main` du jour ; supprimer les copies dans le même commit ; les deux solutions compilent ; tests ciblés verts ; `git diff --stat` retire plus de lignes qu'il n'en ajoute ; ce fichier dans le commit. Une différence de comportement non prévue par `design.md` arrête la tâche (⚠️).

Tâches MGUI : règles du sous-module, commit dans MGUI, puis commit ici qui met à jour la référence et ce fichier.

## 1. Éditeur

- [x] ✅ 1.1 Un seul parcours d'entités pour les trois collecteurs de la vue (D2).
  Validation : tests des collecteurs, un test par type (entité enfant, composant seul, caméra exclue, particule non sélectionnée). Commit : `refactor(editor): share the entity walk of the overlay collectors`.
  Note : ajout public `EditorEntityOverlayCollector<TItem>` (`CasaEngine.Editor`), la classe de base des trois collecteurs, publique parce qu'ils le sont ; son constructeur interdit d'en dériver hors de l'assembly.
- [x] ✅ 1.2 Un seul squelette de création d'asset et une seule lecture de matériau dans `GameEditor`.
  Validation : tests de création (nom déjà pris, dossier absent, échec d'écriture). Commit : `refactor(editor): create every asset file through one helper`.
- [x] ✅ 1.3 Clés d'Animation2D : recherche, tri, affichage et écriture écrits une fois pour tous les types.
  Validation : tests d'Animation2D, fichier écrit identique. Commit : `refactor(editor): handle animation keyframes once for every type`.
  Correction hors plan, demandée par l'auteur (2027-01-01) : donner à une clé le temps d'une clé placée après elle supprimait la mauvaise (bug ancien, présent avant le regroupement). La clé déplacée remplace celle qui occupe ce temps, aucune autre n'est perdue, une annulation rend l'état d'origine (position, visibilité, ordre, retournement, rotation). Les clés de sprite ne changent pas : les deux restent au même temps.
- [x] ✅ 1.4 Commandes à distance et types de composants ajoutables : une seule garde, un seul ajout.
  Validation : tests `Editor.Remote`, mêmes messages d'erreur. Commit : `refactor(remote): share the guards of the editing commands`.
- [x] ✅ 1.5 Propriété à choix, hôtes de vues d'inspecteur, boutons et textes d'état des panneaux ; chaque bouton garde sa largeur.
  Validation : tests `Editor.Inspector`, captures des panneaux avant et après. Commit : `refactor(editor): share the small controls of the asset panels`.
  Note : boutons (16 panneaux), textes d'état et hôtes de vues réunis ; la propriété à choix et les boutons de VisualEffectAssetInspectorPanel/ParticleAssetInspectorPanel ne sont pas touchés (fichiers de feat/finish-trails) ; mêmes valeurs de propriétés qu'avant. Captures du 2027-01-01, éditeur de `39b38e836` et de `9e47ed446` sur les mêmes copies de projets d'exemple, même script d'entrées : les 16 panneaux touchés et les vues d'inspecteur sont identiques au pixel près, hors identifiant tiré au hasard d'un mixeur créé pendant l'essai et curseur de saisie clignotant. Les textes d'état déclenchés par une action et les vues vides n'ont pas été joués.
- [x] ✅ 1.6 File d'attente et cycle de rendu communs aux miniatures de particules et de sprites.
  Validation : tests des miniatures, images identiques. Commit : `refactor(editor): share the queue of the scene thumbnails`.
  Après relecture : tests de la file (attente du dessin, réussite, fermeture) et de l'avertissement de chemin absolu de l'aperçu d'écran.
  Note : file et cycle réunis dans SceneThumbnailQueue ; préparation de scène, vue et encodage inchangés ; images comparées le 2027-01-01 : les 18 miniatures de particules et les miniatures de sprites visibles sont identiques au pixel près avant et après.

## 2. Moteur et services d'édition

- [x] ✅ 2.1 Durées par `Stopwatch.GetElapsedTime` ; `SteeringPerformanceDiagnostics.GetElapsedMilliseconds` reste publique.
  Validation : tests de diagnostic, aucune allocation. Commit : `refactor: measure elapsed time with the .NET helper`.
  Après relecture : `Line3dRendererComponent` utilise aussi `Stopwatch.GetElapsedTime`.
  Note : ParticleSystemComponent.cs garde sa copie (fichier modifié par feat/finish-trails).
- [x] ✅ 2.2 Un seul écrivain JSON des vecteurs, quaternions et couleurs dans `EditorServices` (D1, D5).
  Validation : texte complet identique pour chaque type de fichier touché. Commit : `refactor(serialization): write vectors and colors in one place`.
  Note : SaveVector3 et SaveColor (objet r,g,b,a) réunis dans JsonValueWriter ; les formes différentes (couleurs en tableau, Vector4) restent ; les écrivains de VisualEffect et de particules gardent leurs copies (feat/finish-trails).
- [x] ✅ 2.3 Découpage et pixel blanc des calques, retournement des tuiles, générateurs de cubes d'environnement.
  Validation : tests des calques, des tuiles et de l'éclairage, tests graphiques à l'image identique. Commit : `refactor(rendering): share the scissor, tile flip and cube helpers`.
  Note : EffectQuadComponent garde son chargement de texture (il ne charge que si besoin : différence réelle, 5 tests rouges sinon) ; NormalizeCubemapSize du panorama garde ses valeurs 256/1024 ; ajout public TileCellFlagsExtensions.ToSpriteEffects.
- [x] ✅ 2.4 Petites aides identiques : `IsFinite(Vector3)`, `Clamp01` des courbes, `AxisIndexOf` du même contrat, chemin relatif au projet, chemin du XAML d'un écran, enfants des actions de cutscene (lire d'abord les trois copies de `CutsceneActionCatalog.cs:150` et `CutsceneDirector.cs:915,969`).
  Le repli sur Y de `CharacterControllerComponent.cs:853` reste. Validation : tests de chaque système touché. Commit : `refactor: remove the copies of six small helpers`.
  Note : IsFinite : VisualEffectValidator et VisualEffectRuntime gardent leur copie (feat/finish-trails) ; enfants de cutscene : CutsceneLoadFidelity et CutsceneActionCatalog non touchés (feat/cutscene-movement-editing), CutsceneDirector réuni sur CutsceneValidator ; XAML d'écran : le panneau d'aperçu prend la recherche du runtime, avec ses messages et son avertissement de chemin absolu ; ajout public MathUtils.IsFinite(Vector3). Les nouveaux messages et l'avertissement de chemin absolu sont acceptés par l'auteur (2027-01-01, design.md D7).

## 3. MGUI

- [x] ✅ 3.1 Navigation au focus : garder `UIFocusNavigationService`, retirer les copies de `MGDesktop`, diriger les tests et `FocusInputPolicy` vers le code gardé.
  Validation : tests de focus et de manette. Commit MGUI : `refactor(input): keep one copy of the focus navigation`.
  Fait : MGUI `de029d41`, tests Focus, Input et Architecture verts (3123).
- [x] ✅ 3.2 Dictionnaires de `MouseTracker` et abonnements de `MGContextMenu`.
  Validation : tests de souris et de menus (ajout, retrait, remplacement, déplacement). Commit MGUI : `refactor(input): build the mouse tables and the menu links once`.
  Fait : MGUI `e1e54481` (tests d'ajout, retrait, remplacement et déplacement ajoutés) et `aee389cf` (ligne épinglée par l'inventaire des écritures).
- [x] ✅ 3.3 Damier (cinq copies) et bord des contrôles de couleur ; le bord d'un pixel de `MGColorField` reste d'un pixel.
  Validation : pixels identiques des contrôles de couleur. Commit MGUI : `refactor(color): draw the checkerboard and the border in one place`.
  Fait : MGUI `2ab8d958`, mêmes pixels avant et après (capture GPU temporaire de chaque méthode des cinq contrôles) ; le bord de `MGColorPreview`, différent (épaisseur nulle possible), reste.
- [x] ✅ 3.4 Sélection et traits de `MGGrid` et `MGUniformGrid` ; propriétés publiques inchangées.
  Validation : tests des grilles, pixels identiques. Commit MGUI : `refactor(grid): share the selection and the grid lines`.
  Fait : MGUI `3606dfec`, mêmes pixels avant et après (capture GPU temporaire des deux grilles), tests de clic ajoutés ; les propriétés publiques restent déclarées dans chaque grille.
- [x] ✅ 3.5 `GetWordLength`, `AppendOriginalIndices`, `GrownLength` partagées par les mises en page de texte.
  Validation : tests de texte et d'allocation. Commit MGUI : `refactor(text): share three helpers of the text layouts`.
  Fait : MGUI `8acf2e43`, tests de texte et d'allocation verts ; `DerivedDrawSettingsCacheTests.AChangeThatWasDerivedBefore_AllocatesNothing` (non touché) a mesuré 528 octets une fois dans un lot mêlé et passe seul.

## 4. Dessin d'interface : une seule transaction (Q1, MGUI 39810855 fusionné)

- [x] ✅ 4.1 Garder les pixels de référence du bureau représentatif (D4), sans changer le dessin.
  Validation : test vert deux fois de suite sur la même machine. Commit : `test(ui): pin the pixels of a representative desktop`.
  Fait : `UiRepresentativeDesktopPixelsGpuTests` (vue décalée, textes, formes, découpages rectangle et pochoir imbriqués, triangles texturés, image, opacité, transformation), verte deux fois sur la AMD Radeon RX 9060 XT. Le masque n'est pas dessiné : le résolveur ne le choisit que si le périphérique se déclare sans pochoir, ce qui n'arrive jamais (capacités constantes, voir le constat Depth24 des points ouverts).
  Complété après relecture : ellipses, textures tournées et retournées, modes de mélange additif, non prémultiplié et opaque, échantillonnage linéaire borné et répété, texte ombré, effet, cible temporaire, enregistrés sur l'ancien dessin (`CasaDrawTransaction`), verts deux fois.
  Défaut 2 de la relecture : MGUI garde les réglages d'un dégradé (`DerivedDrawSettingsCache.WithSampler`) ; test rouge avant (60 000 o pour 500 dégradés), vert après.
  Défaut 3 de la relecture : MGUI rend les échantillonneurs 0 à 2 ; test rouge avant, vert après ; ADR 0069 de MGUI à jour. La ligne « État de la carte » de D3 est donc dépassée : MGUI rend l'état comme le moteur.
  Mélange soustractif ajouté à la référence (défaut 5 de la relecture de 4.3), enregistré sur l'ancien dessin, vert deux fois.
- [x] ✅ 4.2 MGUI : découpage dans le repère de la vue ; ADR 0071 de MGUI.
  Validation : test d'une vue décalée, rouge avant ; pixels identiques pour une vue en 0, 0. Commit MGUI : `fix(rendering): clip in the space of the view`.
  Fait : MGUI `04be13f5` et ADR MGUI 0071 ; test d'une vue décalée rouge avant (2 échecs sur 3, la vue en 0, 0 passait), vert après ; tests Integration, Architecture et Rendering de MGUI verts (2594).
- [x] ✅ 4.3 MGUI : rendre les ressources de dessin du `MainRenderer` utilisables sans ses entrées ni sa liste de vues. Moteur : ADR 0639 et sa ligne d'index, statut de l'ADR-0017 mis à jour.
  Validation : tests MGUI, exemples MGUI lancés. Commit MGUI : `refactor(rendering): let a host use the renderer with its own input`.
  Fait : MGUI `b25025a6`, `MainRenderer.CreateForDrawingOnly` (aucun abonnement à l'hôte, aucune entrée lue), ADR MGUI 0073, ADR 0639. Tests Integration, Architecture et Rendering de MGUI : 2598 verts et un échec du test nouveau, corrigé, puis sa classe verte (16). Exemples MGUI lancés : la fenêtre s'ouvre et dessine.
  Pour 4.4 : le moteur donne au renderer son moteur de texte ; `IUIRenderContext.Renderer` sera le `MainRenderer` et non `CasaDesktopRuntime` (aucune lecture dans MGUI).
  Décision de l'auteur (2027-01-01) : le moteur référence `MGUI.MonoGame.LegacyRenderer`, qui compile `MainRenderer` ; interdiction du test levée pour ce projet seulement, ADR 0639 à jour. Aucune licence à ajouter : l'entrée MGUI de `PublishLicences` couvre ses assemblys.
- [x] ✅ 4.4 Moteur : `CasaDesktopRuntime` dessine avec MGUI ; retrait de la transaction, des tables d'états, de la réserve, du découpage, du cache de textures et du registre copiés.
  Les tests de propriété du dessin et les deux documents du moteur suivent. Validation : pixels de 4.1 identiques, aucune allocation, éditeur et démo d'interface lancés. Commit : `refactor(ui)!: draw with the transaction of MGUI`.
  Fait : le moteur dessine avec le `MainRenderer` de MGUI (`CasaMonoGameImageResource` dérive de `MonoGameImageResource`, le moteur de texte est celui du renderer). Trois différences portées d'abord dans MGUI, chacune avec son test rouge avant : `62dae779` (`Order`), `215725ba` (`PreviousSettings`), `a0f24a9f` (aucune allocation) ; puis `InternalsVisibleTo` pour les tests du moteur. Empreinte de 4.1 inchangée, tests d'allocation verts, 2157 tests ciblés du moteur et 2601 de MGUI verts. Démos `UIOverlayDemo` (seul le chronomètre diffère) et `WorldSpaceUIDemo` (identique) comparées à l'état d'avant ; éditeur lancé sur une copie de `PixelUiSample`. `IShapeRenderer2D` et ses options sont retirés ; le projet `CasaEngine.AposShapes` suit dans un commit séparé (Q2).
- [x] ✅ 4.5 Retrait d'`IShapeRenderer2D`, de ses options et de `CasaEngine.AposShapes`, après une recherche dans les projets qui utilisent le moteur.
  Validation : les deux solutions, `check_docs.py --strict`. Commit : `refactor(ui)!: remove the unused shape renderer contract`.
  Fait (ordre changé, Q2) : le contrat, `CreateShapeRenderer` et ses options sont partis avec 4.4 ; ce commit retire `CasaEngine.AposShapes`, son `InternalsVisibleTo` et la version du paquet `Apos.Shapes`. Aucune solution ne le citait et aucune licence du dépôt ne le nomme. Recherche textuelle dans `D:/development/repo` : outre la copie du moteur `CasaEngineMotion`, un projet extérieur utilise encore `CasaMonoGameRenderTarget` ; son remplacement est `MonoGameRenderTarget` (MGUI). Les deux solutions compilent, `check_docs.py --strict` sans violation.

## 5. Tests

- [x] ✅ 5.1 Une aide pour la racine du dépôt, avec les deux messages et repères actuels réunis.
  Validation : tests touchés, même nombre de tests découverts. Commit : `test: find the repository root in one place`.
  Fait : `TestRepository.FindRoot()` (dossier contenant l'un des deux `.sln`) remplace les parcours de dossiers ; même nombre de tests découverts avant et après (25441), 1790 tests des classes touchées verts. Les fichiers de particules et d'effets visuels qui ont leur propre copie ne sont pas touchés (feat/particle-module-stack) ; `LegacyCameraEntityDataTests.FindRepositoryRoot` reste pour eux, en une ligne : à retirer avec ces copies.
- [x] ✅ 5.2 Une aide pour les champs et propriétés lus par réflexion, une pour le texte des shaders.
  Validation : idem. Commit : `test: share the reflection and shader text helpers`.
  Fait : `TestReflection` remplace les méthodes privées génériques de lecture et d'écriture de champs et de propriétés, `TestShaderText` les lecteurs de sources des shaders (texte rendu avec des fins de ligne `\n`). Restent : les aides `internal` partagées entre fichiers, celles qui remontent les classes de base ou rendent un `FieldInfo`, les lectures écrites dans un test, et les fichiers de particules et d'effets visuels. Même nombre de tests découverts (25441), 2081 tests des classes touchées verts.

## 6. Après l'édition des déplacements de cutscene

- [x] ✅ 6.1 Dépôt d'une particule, suppression d'entités et chemins (`WorldViewportPanel.cs:2278,2284,2368,2432`, `EntitiesPanel.cs:946,1036`, `EditorWorldOperations.cs:131,328`), police des règles de la timeline.
  Validation : tests de la vue, des entités, du pilotage à distance et de la timeline ; une seule entrée d'annulation par geste. Commit : `refactor(editor): share the drop and delete operations of the world`.
  Fait : le dépôt d'une particule passe par `EditorWorldOperations.DropParticleAsset`, la suppression par `EditorWorldOperations.DeleteEntities` (déplacée depuis la vue ; `DeleteEntity` l'appelle), la recherche d'un asset par `EditorAssetLookup` et la police par `TimelineLabelFont`. Tests de l'éditeur et des timelines : 4533 verts. La troisième copie de la recherche d'asset, dans `GameEditor` (automatisation, messages d'erreur propres), n'était pas citée et reste.

## 7. Fin

- [x] ✅ 7.1 Essai joué par l'agent, avec captures : éditeur sur une copie du projet d'exemple, menu des démos, exemples MGUI ; journaux sans erreur.
  Fait (2027-01-02), sur `refactor/remove-duplicated-code-end` : éditeur sur une copie de `SampleProject` piloté par `input.replay` : particule déposée sur la hiérarchie et sur la vue (ajout puis remplacement), modèle déposé, suppression depuis la hiérarchie et suppression de deux entités depuis la vue, chaque geste annulé en une entrée ; timeline de particules (règle et noms de pistes dessinés) ; journal de l'éditeur sans erreur ni exception, préférences de l'auteur non modifiées. Menu des démos, `UIOverlayDemo`, `WorldSpaceUIDemo` (panneau blanc, identique avant le chantier) et exemples MGUI : ouverts et dessinés, journaux sans erreur.
  Observé, non lié au chantier : quand l'éditeur est lancé avec une option d'automatisation, la sélection de la hiérarchie n'atteint pas la vue et inversement (`OnViewportSelectedEntityChanged` sort tôt, et `RefreshWorldSelectionViews` n'appelle pas `ShowSelection`). L'essai ne prouve donc pas la synchronisation de la sélection entre les deux panneaux.

**Lignes retirées par tout le chantier** (lignes de code nettes des commits du chantier, documents et artefacts OpenSpec exclus) : **6172**. Code produit du moteur et de l'éditeur : 4485 (+1361, -5846). Tests du moteur : 1841 (+2190, -4031). Code de MGUI : 364 (+528, -892). Tests de MGUI : 518 ajoutées (+548, -30).
- [ ] ⏳ 7.2 Relecture indépendante, suites complètes par groupes sous le chien de garde, `openspec validate --all`, `check_docs.py --strict`, lignes réellement gagnées notées ici.
  Commit : `docs(openspec): record the validation of the duplicate removal`.
  **Tâches 1.1 à 4.2, lot jour 5 :** Suite complète du lot jour 5 (`integration/day-lot-5`, `c5f60d1e6`, MGUI `04be13f5`) le 2027-01-01, par groupes sous le chien de garde : MGUI 5973 tests réussis (24 groupes), moteur 25447 (43 groupes), aucun échec ni test ignoré ; les deux solutions 0 erreur, `openspec validate --all` 126/126, `check_docs.py --strict` 0. La tâche reste ouverte : les groupes 4 (fin), 5 et 6 restent à faire.
  **Tâches 1.1 à 4.5, lot jour 6 :** Suite complète du lot jour 6 (`integration/day-lot-6`, `b91a9ea68`, MGUI `13ba663b`) le 2027-01-02, par groupes sous le chien de garde : MGUI 6002 tests réussis (24 groupes), moteur 25562 (43 groupes), aucun échec ni test ignoré ; les deux solutions 0 erreur, `openspec validate --all` 127/127, `check_docs.py --strict` 0. Relecture du dessin commun acceptée. La tâche reste ouverte : les groupes 5, 6 et la tâche 7.1 restent à faire.
  **Suite complète.** Lot jour 7 (`integration/day-lot-7`, `d161c091a`, MGUI `13ba663b`), 2027-01-02 : suite complète par groupes sous le chien de garde, MGUI 6002 tests réussis (24 groupes), moteur 25928 réussis et 1 mesure non lancée (43 groupes), aucun échec ; les deux solutions 0 erreur, `openspec validate --all` 130/130, `check_docs.py --strict` 0. La tâche reste ouverte.

## Points ouverts

- Tranché (auteur, 2027-01-01) : le retrait de `CasaDesktopRuntime.SpriteBatch`, `PrimitiveBatch` et `ClearDisposedCircleTextures`, et le passage de `ScrollMarker` de champ à propriété, sont acceptés ; l'ADR 0639 le dit.
- Défaut ancien, noté à la relecture de 4.4 et 4.5 (2027-01-01), non corrigé : les ressources GPU du renderer d'une vue (`SpriteBatch`, effet, textures, cibles de rendu) ne sont pas libérées à sa fermeture (`UIRoot.Dispose`, `MainRenderer`).
- Constat Depth24 (relecture du 2027-01-01, non corrigé). Sur une cible sans pochoir (`Depth24` ou `None`), un découpage arrondi choisit quand même la stratégie pochoir et ne découpe rien, ni le coin arrondi ni même le rectangle englobant : essai jetable avec la transaction du moteur, sur une AMD Radeon RX 9060 XT (en `Depth24Stencil8`, il découpe). Cause : les capacités du résolveur sont des constantes (`CasaClipManager`, `ClipManager` de MGUI), le tampon réel n'est jamais regardé. MGUI n'a pas été essayé. Les cibles de l'interface dans le monde (`WorldUIComponent`, `RenderTargetSurface`) sont demandées en `Depth24`. Corrigé, accord de l'auteur du 2027-01-01 : `Depth24Stencil8` demandé là où l'interface est dessinée (fenêtres du jeu, de l'éditeur et des exemples MGUI, `RenderTargetSurface` et `RenderTargetHost` par défaut, interface dans le monde, captures de l'éditeur et export PNG) ; test de découpe arrondie rouge avant, vert après. La stratégie ne change pas selon la cible : sur une cible sans pochoir que demande un code extérieur, rien n'est découpé. Les cibles temporaires de la réserve restent en `Depth24`.
- Défauts faibles notés, non corrigés. Au retour d'une cible temporaire, le viewport et le rectangle de découpage ne sont pas rétablis, des deux côtés : dans une vue décalée, la suite de la transaction se dessine depuis 0, 0. `GridSelectionClickTests` vérifie que la sélection reste, pas quelles cellules sont surlignées selon le mode.
- Q3, tranchée (coordinateur, 2027-01-01 : porter les trois comportements dans MGUI, design D3) : le portage compile et le bureau de référence garde ses pixels, mais la transaction de MGUI diffère de celle du moteur sur trois points que les tests du moteur voient. (a) `StrokeAndFillPolygon` ignore le sens de parcours donné (`Order`) et le recalcule : contours intérieurs différents (`StrokePolygonGpuTests`) ; aucun appelant du produit ne le donne. (b) `PreviousSettings` vaut null au départ et après réarmement, le moteur donnait `DrawSettings.Default`. (c) `StrokeCircle` et `StrokeEllipse` en primitives et le découpage par masque allouent (2112, 280 et 552 octets mesurés, zéro dans le moteur).
- Q2, tranchée (coordinateur, 2027-01-01) : oui. Ces retraits sont déjà dans le plan approuvé et l'ADR 0639, seul l'ordre change : 4.4 retire `IShapeRenderer2D`, `CasaLegacyShapeRenderer2D` et `CreateShapeRenderer`, puis un commit séparé retire `CasaEngine.AposShapes` et ce qui le cite ; arrêt pour relecture avant le reste de 4.5.
- Q1. Le moteur dessine-t-il son interface avec la transaction de MGUI, en retirant `CasaDrawTransaction`, le contrat de formes et le projet Apos.Shapes inutilisé ? Conseil : oui, en dernier et par étapes. Sans cet accord, le groupe 4 se limite à la tâche 4.2, les autres groupes ne changent pas.
