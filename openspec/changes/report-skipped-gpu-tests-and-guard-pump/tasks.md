# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche `chantier/test-host-extras`, créée depuis `main` (`e1f4dbe54`).

Périmètre demandé par l'auteur le 2026-12-23 et transmis par le coordinateur. Tests ciblés seulement, sous le chien de garde ; la validation finale par suite complète est décidée par le coordinateur.

- [x] ✅ 1.1 Cause dans le nom affiché d'un test graphique ignoré (design D1, D2), avec ses tests et `docs/architecture/test-resource-safety.md`. Validation : build de `CasaEngine.Tests` ; tests de `MissingDevice` ; périphérique indisponible (`SDL_VIDEODRIVER=dummy`) : la sortie par défaut de `dotnet test` montre la cause, pour un `GpuFact` et un `GpuTheory`, sans échec ; un filtre sans test graphique ne crée toujours aucune fenêtre (objets USER relevés).
  - Fait : `MissingDevice` et `GpuTestSkip`, communs aux deux cas de test. `MissingDeviceTests` : 4 réussis, 1 objet USER et 0 objet GDI au maximum pour ce processus, découverte de l'assembly comprise.
  - Périphérique indisponible (`SDL_VIDEODRIVER=dummy`), sortie par défaut : `UI.Backend` 66 ignorés sur 66, `Particles` 26 sur 26 (théories comprises, une ligne par jeu de données), la cause dans chaque nom, 0 échec. `--list-tests` montre les noms simples. La raison complète est dans le `.trx` et avec `verbosity=detailed`, pas avec `normal`.
  - Limite : la cause « Windows is out of window objects » n'est vérifiée que par test unitaire, pour ne pas remplir la session de la machine.
- [x] ✅ 1.2 Test de garde de la file de messages (design D3), avec le document. Validation : le test passe ; contrôle négatif : pompe retirée (modification locale non commitée), il échoue, sous le chien de garde.
  - Fait : `GpuDeviceHostWindowTests`, 1 réussi en 232 ms, 14 objets USER au maximum.
  - Contrôle négatif, appel à `PumpSdlEvents` retiré : le test échoue (« The idle GPU test thread did not read its message queue in 10000 ms »), alors que les deux tests de `GpuDeviceHostResourceTests` passent encore. 15 objets USER au maximum, aucun arrêt du chien de garde. Modification retirée.
- [x] ✅ 1.3 Validation d'ensemble : groupe `UI.Backend` sous le chien de garde, build des deux solutions, `openspec validate --all`, contrôle des documents, commit de référence du document.
  - Fait à `5b979dbe4` : groupe `UI.Backend` sous le chien de garde, 70 réussis, 0 échec, 0 ignoré, 15 objets USER au maximum. `CasaEngine.Editor.MonoGame.sln` et `CasaEngine.MonoGame.sln` : 0 erreur. `openspec validate --all` : 11 réussis. Port Python de `Tools/check-docs.sh --strict` : 0 violation.
  - La ligne citée dans le document vient d'une exécution en français : seul le mot « Ignoré » y est traduit.
  - Suite complète non lancée : le coordinateur décide de la validation finale.

## Workflow follow-up

- `MGUI.Tests` a sa propre copie de l'hôte, avec les deux mêmes manques : raison brute dans le seul message d'ignorance, et aucun test de la pompe. À porter dans le sous-module si l'auteur le demande.
- `openspec archive report-skipped-gpu-tests-and-guard-pump` après la fusion.

## Points ouverts

Aucun.
