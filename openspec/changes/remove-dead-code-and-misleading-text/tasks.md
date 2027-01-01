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
- [ ] ⏳ 2.2 Retirer les types et membres sans usage (D1, D2, Q1).
  Fichiers : ceux de `proposal.md`, et les pages qui les citent. Commit : `refactor!: remove unused public types`.

## 3. Fin

- [ ] ⏳ 3.1 Essai joué par l'agent : l'éditeur sur une copie de `Projects/SampleProject` et le menu des démos s'ouvrent, journal sans erreur, captures.
- [ ] ⏳ 3.2 Relecture indépendante, suite complète par groupes sous le chien de garde, `openspec validate --all`, `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the dead code removal`.

## Points ouverts

- Q1. Supprimer les types et membres publics sans usage dans ce dépôt, sans période de transition ? Conseil : oui, après une recherche de leur nom dans les jeux de l'auteur, par lui ou par leur coordinateur.
