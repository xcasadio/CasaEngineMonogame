Branche `refactor/remove-duplicated-code`, depuis un `main` qui contient `fix-small-wrong-results` et `remove-dead-code-and-misleading-text`. **Plan à approuver par l'auteur avant tout code.**

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : relire les lieux cités sur le `main` du jour ; supprimer les copies dans le même commit ; les deux solutions compilent ; tests ciblés verts ; `git diff --stat` retire plus de lignes qu'il n'en ajoute ; ce fichier dans le commit. Une différence de comportement non prévue par `design.md` arrête la tâche (⚠️).

Tâches MGUI : règles du sous-module, commit dans MGUI, puis commit ici qui met à jour la référence et ce fichier.

## 1. Éditeur

- [ ] ⏳ 1.1 Un seul parcours d'entités pour les trois collecteurs de la vue (D2).
  Validation : tests des collecteurs, un test par type (entité enfant, composant seul, caméra exclue, particule non sélectionnée). Commit : `refactor(editor): share the entity walk of the overlay collectors`.
- [ ] ⏳ 1.2 Un seul squelette de création d'asset et une seule lecture de matériau dans `GameEditor`.
  Validation : tests de création (nom déjà pris, dossier absent, échec d'écriture). Commit : `refactor(editor): create every asset file through one helper`.
- [ ] ⏳ 1.3 Clés d'Animation2D : recherche, tri, affichage et écriture écrits une fois pour tous les types.
  Validation : tests d'Animation2D, fichier écrit identique. Commit : `refactor(editor): handle animation keyframes once for every type`.
- [ ] ⏳ 1.4 Commandes à distance et types de composants ajoutables : une seule garde, un seul ajout.
  Validation : tests `Editor.Remote`, mêmes messages d'erreur. Commit : `refactor(remote): share the guards of the editing commands`.
- [ ] ⏳ 1.5 Propriété à choix, hôtes de vues d'inspecteur, boutons et textes d'état des panneaux ; chaque bouton garde sa largeur.
  Validation : tests `Editor.Inspector`, captures des panneaux avant et après. Commit : `refactor(editor): share the small controls of the asset panels`.
- [ ] ⏳ 1.6 File d'attente et cycle de rendu communs aux miniatures de particules et de sprites.
  Validation : tests des miniatures, images identiques. Commit : `refactor(editor): share the queue of the scene thumbnails`.

## 2. Moteur et services d'édition

- [ ] ⏳ 2.1 Durées par `Stopwatch.GetElapsedTime` ; `SteeringPerformanceDiagnostics.GetElapsedMilliseconds` reste publique.
  Validation : tests de diagnostic, aucune allocation. Commit : `refactor: measure elapsed time with the .NET helper`.
- [ ] ⏳ 2.2 Un seul écrivain JSON des vecteurs, quaternions et couleurs dans `EditorServices` (D1, D5).
  Validation : texte complet identique pour chaque type de fichier touché. Commit : `refactor(serialization): write vectors and colors in one place`.
- [ ] ⏳ 2.3 Découpage et pixel blanc des calques, retournement des tuiles, générateurs de cubes d'environnement.
  Validation : tests des calques, des tuiles et de l'éclairage, tests graphiques à l'image identique. Commit : `refactor(rendering): share the scissor, tile flip and cube helpers`.
- [ ] ⏳ 2.4 Petites aides identiques : `IsFinite(Vector3)`, `Clamp01` des courbes, `AxisIndexOf` du même contrat, chemin relatif au projet, chemin du XAML d'un écran, enfants des actions de cutscene (lire d'abord les trois copies de `CutsceneActionCatalog.cs:150` et `CutsceneDirector.cs:915,969`).
  Le repli sur Y de `CharacterControllerComponent.cs:853` reste. Validation : tests de chaque système touché. Commit : `refactor: remove the copies of six small helpers`.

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
- [x] ✅ 4.2 MGUI : découpage dans le repère de la vue ; ADR 0071 de MGUI.
  Validation : test d'une vue décalée, rouge avant ; pixels identiques pour une vue en 0, 0. Commit MGUI : `fix(rendering): clip in the space of the view`.
  Fait : MGUI `04be13f5` et ADR MGUI 0071 ; test d'une vue décalée rouge avant (2 échecs sur 3, la vue en 0, 0 passait), vert après ; tests Integration, Architecture et Rendering de MGUI verts (2594).
- [x] ✅ 4.3 MGUI : rendre les ressources de dessin du `MainRenderer` utilisables sans ses entrées ni sa liste de vues. Moteur : ADR 0639 et sa ligne d'index, statut de l'ADR-0017 mis à jour.
  Validation : tests MGUI, exemples MGUI lancés. Commit MGUI : `refactor(rendering): let a host use the renderer with its own input`.
  Fait : MGUI `b25025a6`, `MainRenderer.CreateForDrawingOnly` (aucun abonnement à l'hôte, aucune entrée lue), ADR MGUI 0073, ADR 0639. Tests Integration, Architecture et Rendering de MGUI : 2598 verts et un échec du test nouveau, corrigé, puis sa classe verte (16). Exemples MGUI lancés : la fenêtre s'ouvre et dessine.
  Pour 4.4 : le moteur donne au renderer son moteur de texte ; `IUIRenderContext.Renderer` sera le `MainRenderer` et non `CasaDesktopRuntime` (aucune lecture dans MGUI).
- [ ] ⏳ 4.4 Moteur : `CasaDesktopRuntime` dessine avec MGUI ; retrait de la transaction, des tables d'états, de la réserve, du découpage, du cache de textures et du registre copiés.
  Les tests de propriété du dessin et les deux documents du moteur suivent. Validation : pixels de 4.1 identiques, aucune allocation, éditeur et démo d'interface lancés. Commit : `refactor(ui)!: draw with the transaction of MGUI`.
- [ ] ⏳ 4.5 Retrait d'`IShapeRenderer2D`, de ses options et de `CasaEngine.AposShapes`, après une recherche dans les projets qui utilisent le moteur.
  Validation : les deux solutions, `check_docs.py --strict`. Commit : `refactor(ui)!: remove the unused shape renderer contract`.

## 5. Tests

- [ ] ⏳ 5.1 Une aide pour la racine du dépôt, avec les deux messages et repères actuels réunis.
  Validation : tests touchés, même nombre de tests découverts. Commit : `test: find the repository root in one place`.
- [ ] ⏳ 5.2 Une aide pour les champs et propriétés lus par réflexion, une pour le texte des shaders.
  Validation : idem. Commit : `test: share the reflection and shader text helpers`.

## 6. Après l'édition des déplacements de cutscene

- [ ] ⏳ 6.1 Dépôt d'une particule, suppression d'entités et chemins (`WorldViewportPanel.cs:2278,2284,2368,2432`, `EntitiesPanel.cs:946,1036`, `EditorWorldOperations.cs:131,328`), police des règles de la timeline.
  Validation : tests de la vue, des entités, du pilotage à distance et de la timeline ; une seule entrée d'annulation par geste. Commit : `refactor(editor): share the drop and delete operations of the world`.

## 7. Fin

- [ ] ⏳ 7.1 Essai joué par l'agent, avec captures : éditeur sur une copie du projet d'exemple, menu des démos, exemples MGUI ; journaux sans erreur.
- [ ] ⏳ 7.2 Relecture indépendante, suites complètes par groupes sous le chien de garde, `openspec validate --all`, `check_docs.py --strict`, lignes réellement gagnées notées ici.
  Commit : `docs(openspec): record the validation of the duplicate removal`.

## Points ouverts

- Constat Depth24 (relecture du 2027-01-01, non corrigé). Sur une cible sans pochoir (`Depth24` ou `None`), un découpage arrondi choisit quand même la stratégie pochoir et ne découpe rien, ni le coin arrondi ni même le rectangle englobant : essai jetable avec la transaction du moteur, sur une AMD Radeon RX 9060 XT (en `Depth24Stencil8`, il découpe). Cause : les capacités du résolveur sont des constantes (`CasaClipManager`, `ClipManager` de MGUI), le tampon réel n'est jamais regardé. MGUI n'a pas été essayé. Les cibles de l'interface dans le monde (`WorldUIComponent`, `RenderTargetSurface`) sont demandées en `Depth24`.
- Défauts faibles notés, non corrigés. Au retour d'une cible temporaire, le viewport et le rectangle de découpage ne sont pas rétablis, des deux côtés : dans une vue décalée, la suite de la transaction se dessine depuis 0, 0. `GridSelectionClickTests` vérifie que la sélection reste, pas quelles cellules sont surlignées selon le mode.
- Q1. Le moteur dessine-t-il son interface avec la transaction de MGUI, en retirant `CasaDrawTransaction`, le contrat de formes et le projet Apos.Shapes inutilisé ? Conseil : oui, en dernier et par étapes. Sans cet accord, le groupe 4 se limite à la tâche 4.2, les autres groupes ne changent pas.
