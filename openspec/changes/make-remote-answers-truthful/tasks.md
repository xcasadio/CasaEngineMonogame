Branche `fix/truthful-remote-and-invalid-files`, depuis `plan/retrodoc-d-to-i` (avec `report-invalid-files`). **Plan approuvé par l'auteur le 2027-01-01.** ▶ : faisable tout de suite, seule, sans décision.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : relire le point sur le `main` du jour ; test rouge d'abord ; `CasaEngine.Editor.MonoGame.sln` compile ; tests `Editor.Remote.` et `Remote.` verts ; `docs/editor/editor-remote-control.md`, la ligne du système dans `docs/documentation-coverage.md` et ce fichier dans le commit.

## 1. Réponses fausses

- [x] ✅ 1.1 ▶ Faire échouer `project.save` quand un document reste modifié (S22-D15, D1).
  Fichiers : `GameEditor.Remote.cs`. Test rouge : cinématique, matériau et son refusés. Commit : `fix(remote): fail project.save when a document was not saved`.
- [x] ✅ 1.2 ▶ Refuser les arguments inconnus (S32-D11, D2).
  Fichiers : `RemoteDispatcher.cs`, `RemoteCommandRegistry.cs`, `EditorRemoteReadCommands.cs`. Test rouge : `EditorRemoteDispatcherTests`, et un test qui compare arguments lus et schémas. Commit : `fix(remote): refuse unknown arguments of the editor commands`.
- [x] ✅ 1.3 Transmettre le délai du client (S32-D7, D3).
  Fichiers : `RemoteMessages.cs`, `CliApp.cs`, client MCP, hôte distant. Test rouge : `CasaEditorCliTests`, `RemoteProtocolTests`, `EditorRemoteServerTests` (champ absent compris). Docs : aussi la page d'architecture, ADR et index. Commit : `fix(remote): never run a command its client gave up on`.
- [x] ✅ 1.4 Garder le même éditeur (S32-D10, D4, Q1).
  Fichiers : `EditorConnection.cs`. Test rouge : `EditorMcpServerTests`, deux éditeurs puis fermeture du premier. Docs : même ADR. Commit : `fix(mcp): keep the editor of the session until it closes`.

## 2. Particules, sons, matériaux

- [x] ✅ 2.1 ▶ Dire les échecs des particules (S19-D6, S32-D14, D5).
  Fichiers : `ParticleAssetInspectorPanel.cs`, `EditorRemoteParticleCommands.cs`. Test rouge : `EditorRemoteParticleCommandsTests`. Commit : `fix(remote): report the particle values and files that failed`.
- [x] ✅ 2.2 Ouvrir les trois réglages (S19-D16, S20-D10, S12-D22, D6).
  Fichiers : commandes de particules, de sons et de matériaux. Test rouge : les trois classes de tests, annulation comprise. Commit : `feat(remote): set simulation space, unlimited distance and cube textures`.

## 3. Fin

- [x] ✅ 3.1 Essai joué par l'agent, sur une copie de `Projects/SampleProject` dans `E:/temp-ai` : deux éditeurs ouverts, `entity.create` avec `parent`, sauvegarde d'un son dont le fichier est verrouillé, commande plus longue que `--timeout`. Journal des réponses et captures gardés pour l'auteur.
  Joué le 2027-01-01 sur deux copies de `SampleProject` : `entity.create` avec `parent` refusé ; `project.save` en échec avec le fichier du son en lecture seule ; `--timeout 2` sur un `input.replay` de 600 images : sortie 4, « had started and may still complete » ; le serveur MCP garde le premier éditeur, puis dit qu'il s'est fermé. Non joué : une commande jetée avant d'avoir commencé (couverte par les tests) et le reflet en cube (pas de `.dds` dans ce projet).
- [x] ✅ 3.2 Relecture indépendante, suite complète par groupes sous le chien de garde, `openspec validate --all`, `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the remote answers`.
  Fait le 2027-01-01. Relecture indépendante (agent en lecture seule) : six défauts, dont le serveur MCP qui annonçait un éditeur absent alors qu'il était occupé et un fichier non créable rendu en erreur interne ; corrigés, tests rouges avant pour le MCP, le code de sortie 1 de la limite de l'éditeur, la création de fichier et le message de fermeture ; 784 tests de la télécommande verts. `openspec validate --all` et `check_docs.py --strict` sans violation. Pas de suite complète, sur consigne du coordinateur.

## Points ouverts

- Q1, répondue le 2027-01-01 : oui. Le serveur garde le premier éditeur jusqu'à sa fermeture, puis le dit.
