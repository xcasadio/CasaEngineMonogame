Branche `refactor/remove-dead-code`, depuis `main` après la fusion des autres changements issus du bilan, worktree séparé. **Plan à approuver par l'auteur avant tout code.** ▶ : faisable tout de suite, seule, sans décision.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : relire les points sur le `main` du jour ; les deux solutions compilent ; tests des systèmes touchés verts ; ce fichier dans le commit.

## 1. Textes

- [x] ✅ 1.1 ▶ Corriger les documents faux et `AGENTS.md`.
  Fichiers : les quatre documents de `proposal.md`. Contrôle : `check_docs.py --strict`. Commit : `docs: correct four statements the code no longer matches`.
  Fait : relu sur `main` 48f0779c1 : les entités enfants sont enregistrées (phrases retirées) ; dans `sprites.md` D7 et D3 sont corrigés (phrases retirées, le reste gardé). `AGENTS.md` ne cite plus `GizmoTool` : rien à y changer.
- [x] ✅ 1.2 ▶ Corriger les commentaires et les textes des démos.
  Fichiers : ceux des points cités, aucune ligne de code. Commit : `docs(code): correct misleading comments and demo texts`.
  Fait : points relus sur le code du jour. S24-D25 déjà corrigé (le commentaire de `ScreenStack.Update` dit « topmost »). S33-D6, S33-D11 et le cadre jamais dessiné de S03-D18 sont du code ou de la configuration : faits avec la tâche 2.1. Pages qui citaient les défauts corrigés mises à jour.

## 2. Code

- [x] ✅ 2.1 ▶ Retirer les méthodes privées sans appelant et les directives `#if !FINAL` (D1, D3).
  Fichiers : les deux panneaux d'assets et les neuf blocs. Commit : `refactor: remove unused private methods and dead directives`.
  Fait : Fait : quatre méthodes du plan retirées, avec `ResolveSelectedLaneTargetPartId` qui ne servait plus qu'à `AddAnimationEvent`, et les neuf blocs (la branche `#else` de `CasaEngineGame` part avec eux). Avec elles : `TileMapDemo.LoadSprites` (S33-D6), le cadre jamais dessiné de `RenderToTextureDemo` (S03-D18) et la règle de copie des images `PsxBackdropLayers` (S33-D11 ; les fichiers sont gardés). Gardé et signalé : `SpriteAssetInspectorPanel.SaveLoadedAsset`, lui aussi sans appelant, que le plan ne cite pas. 168 tests ciblés verts.
- [x] ✅ 2.2 Retirer les types et membres sans usage (D1, D2, Q1).
  Fichiers : ceux de `proposal.md`, et les pages qui les citent. Commit : `refactor!: remove unused public types`.
  Fait : Fait : retirés `BackBufferHost`, `InputConfigurations`, `Win32WindowInputSource`, `EventCollisionArgs`, `EnvironmentLightingResolver`, `AnimationData`, `AutoTileSetData`, `AutoTileTileSetData`, `CursorLoader` et `KeyboardManager.KeyToString`. Noms cherchés dans le dépôt (code, fichiers de contenu, XAML, documents) et, en lecture seule, dans les jeux. Quatre éléments gardés, voir Q2. 864 tests ciblés verts.

## 3. Fin

- [x] ✅ 3.1 Essai joué par l'agent : l'éditeur sur une copie de `Projects/SampleProject` et le menu des démos s'ouvrent, journal sans erreur, captures.
  Fait : Fait : éditeur ouvert sur une copie de `SampleProject` (monde chargé, 7 entités, journal sans erreur), menu des démos et démos `Tile map`, `Render-to-texture`, `Material system`, `Loading a model` et `Skinned tint and blend` lancées (sortie 0, journal sans erreur). Captures et journal : `E:/temp-ai/CasaEngineMonogame/loth-trial-20270101`.
- [x] ✅ 3.2 Relecture indépendante, suite complète par groupes sous le chien de garde, `openspec validate --all`, `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the dead code removal`.
  Fait : relecture indépendante acceptée par le coordinateur le 2027-01-01, avec deux restes corrigés dans ce commit (commentaire de `CasaDrawTransaction`, page de couverture, mise à jour aussi pour le lot I). Branche `integration/day-lot-4` : suite complète par groupes sous le chien de garde, MGUI 5949 et moteur 25227 réussis, aucun échec ni test ignoré ; `openspec validate --all` 124/124, `check_docs.py --strict` 0.

## Points ouverts

- Q1. Supprimer les types et membres publics sans usage dans ce dépôt, sans période de transition ? Conseil : oui, après une recherche de leur nom dans les jeux de l'auteur, par lui ou par leur coordinateur.
- Q2. Gardés à la tâche 2.2, contre la liste de `proposal.md`, parce que le code du jour ne permet pas de les retirer sans risque :
  - `GameExtension` : ses méthodes `GetGameComponent`, `GetService`, `RemoveGameComponent` et `RemoveService` sont appelées dans le moteur, l'éditeur, les démos et les exemples. Seuls `GetDrawableGameComponent`, `EnableAllGameComponent`, `SetEnableGameComponent`, `SetVisibleAllDrawableGameComponent` et `SetVisibleDrawableGameComponent` n'ont pas d'appelant ; le plan ne les cite pas.
  - `RenderTargetHost` : un test de rendu (`RenderTargetScaleGpuTests`) s'en sert pour une vue hébergée.
  - `TexturePresenter` : utilisé hors du dépôt par `Game-AI-by-Example-src-master/CasaEngine.AISamples/Game1.cs` ; le test garde donc la classe du moteur.
  - `RenderPassType.OverlayPass` : `SceneDepthShaderCoverageTests` fixe les valeurs numériques de `ShadowPass` et `SceneDepthPass` (D2).
