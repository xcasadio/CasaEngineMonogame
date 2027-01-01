## Why

Le même code existe à plusieurs endroits, dans le moteur, l'éditeur et MGUI. Une correction faite d'un côté manque de l'autre : c'est arrivé au découpage et à l'état de la carte graphique du dessin d'interface. L'auteur demande d'enlever ces copies.

## What Changes

Faits relus sur `main` 32b6742fe et MGUI 8a6b440f, plus 39810855. `CF` = `CasaEngine/Framework`, `ED` = `CasaEngine.Editor`, `ES` = `CasaEngine.EditorServices`. Les lignes gagnées sont des estimations.

**Éditeur, environ 900 lignes**

- Trois collecteurs d'icônes et de traits de la vue (`ED/Runtime/Overlays/Editor{Light,Particle,Camera}OverlayCollector.cs`) : même parcours des entités.
- `ED/GameEditor.cs` : création de sons, mixeurs, particules (6095, 6220, 6302, 6393) et flipbooks (`GameEditor.TextureFlipbooks.cs:277`) sur un même squelette ; `TryLoadMaterialAsset` (9036) identique à `MaterialAssetInspectorPanel.cs:943`.
- `ED/Controls/Animation2dAssetInspectorPanel.cs` : recherche, tri et affichage écrits une fois par type de clé (1030-1050, 1590-1680, 2942-2994) ; même chose pour l'écriture (`ES/EditorAssetJsonSerializer.cs:448-530`).
- Commandes à distance : `RequireEditable` en quatre copies, ajout de composant en deux, `RequireSavedParent` en deux.
- Propriété à choix de l'inspecteur (`VisualEffectAssetInspectorPanel.cs:3237`, `Inspector/PreviewJointProperty.cs:62`), miniatures de particules et de sprites, boutons et textes d'état des panneaux.

**Moteur et services d'édition, environ 400 lignes**

- Durée en millisecondes en huit copies privées ou publiques, alors que .NET fournit `Stopwatch.GetElapsedTime`.
- Écriture JSON des vecteurs et couleurs dans `ES`, neuf écrivains.
- Découpage des calques (`EffectQuadComponent.cs:186`, `CellularLayerComponent.cs:295`, `ScrollingLayerComponent.cs:358`), retournement des tuiles (quatre copies), générateurs de cubes d'environnement, `IsFinite(Vector3)` en neuf copies, `GetRelativeProjectPath`, `AxisIndexOf`, chemin du XAML d'un écran (`UIScreenLoader.cs:153`, `UIScreenPreviewPanel.cs:1502`), enfants des actions de cutscene.

**MGUI, environ 600 lignes**

- Navigation au focus : `MGDesktop.cs:242,289,340,671` recopie `UIFocusNavigationService.cs:766,813,728,744`. Les tests de la manette vérifient la copie de `MGDesktop`, que la production n'utilise pas ; `FocusInputPolicy.cs:32` utilise sa copie du clavier.
- `MouseTracker.cs:244-455`, damier et bord des contrôles de couleur, `MGContextMenu.cs:794-885`, sélection et traits de `MGGrid` et `MGUniformGrid`, trois petites fonctions des deux mises en page de texte.

**Moteur de dessin d'interface, environ 2 500 lignes (décision Q1)**

- `CF/UI/Backend/MonoGame/` recopie la transaction de dessin, les tables d'états, la réserve de cibles, le découpage et le cache de textures de `MGUI/MGUI.MonoGame.Integration/`. Les tables d'états et la réserve sont identiques ; le reste a divergé (`design.md`, D3).
- **BREAKING**, soumis à l'accord de l'auteur : retrait de `CasaDrawTransaction`, `IShapeRenderer2D`, `CasaLegacyShapeRenderer2D`, `CasaBackendAdapterRegistry`, `CasaMonoGameImageResource`, `CasaMonoGameRenderTarget`, des options `CreateShapeRenderer`, `ConfigureAdapters` et `CreateAposShapeRendererFactory`, et du projet `CasaEngine.AposShapes`, qu'aucune solution ne contient. `CasaDesktopRuntime`, `CasaMonoGameBackendBootstrap`, `CasaGameRenderHost` et `CasaUIAssetProvider` restent.

**Tests, environ 1 200 lignes**

- Racine du dépôt retrouvée par une cinquantaine de copies, accès par réflexion à un champ ou une propriété par plus de soixante, petits lecteurs de texte de shaders.

Les autres retraits sont privés ou internes, sauf `SteeringPerformanceDiagnostics.GetElapsedMilliseconds`, publique et utilisée hors du dépôt : elle reste et appelle .NET.

Hors périmètre :

- Code mort : changement `remove-dead-code-and-misleading-text`. Défauts : `fix-small-wrong-results`.
- Surcharges `AddMesh` des deux composants de rendu de maillages : elles se transmettent l'appel sans recopier de logique, et les changer casse une API publique.
- Ressemblances voulues, listées en D6 de `design.md`.

## Capabilities

### New Capabilities

Aucune.

### Modified Capabilities

Aucune : les comportements spécifiés restent. Le seul comportement corrigé est celui de MGUI utilisé sans le moteur (découpage d'une vue qui ne commence pas à 0, 0).

## Impact

- Code : les fichiers cités, `CasaEngine.Tests`, sous-module MGUI.
- Dépendances : si Q1 est acceptée, `CasaEngine.csproj` référence `MGUI.MonoGame.LegacyRenderer`. Aucun nouveau paquet : `MonoGame.Extended` arrive déjà par `MGUI.Core` et `MGUI.Shared`. `Apos.Shapes` sort de `Directory.Packages.props`.
- Ordre : après `fix-small-wrong-results` et `remove-dead-code-and-misleading-text` ; après la fusion de MGUI 39810855 pour le dessin ; le groupe 6 après le chantier d'édition des déplacements de cutscene.

## Documentation Impact

- Engine : `docs/engine/casaengine-mgui-backend.md`, `docs/engine/casaengine-mgui-backend-extensibility.md`.
- Editor : aucun, l'interface ne change pas.
- Architecture : aucun document ne décrit les aides privées fusionnées ; à revérifier sur le diff de chaque tâche.
- Tutorials : aucun.
- ADR : 0639 (moteur), qui remplace la partie Apos.Shapes de l'ADR-0017 ; 0071 (MGUI), découpage dans le repère de la vue. Écrites dans les tâches 4.2 et 4.3.
- Screenshots : aucune, les images doivent rester identiques.
- Examples : aucun.
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`, ligne du système dans `docs/documentation-coverage.md`.
