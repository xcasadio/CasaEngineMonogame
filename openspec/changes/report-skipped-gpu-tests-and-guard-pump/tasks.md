# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche `chantier/test-host-extras`, créée depuis `main` (`e1f4dbe54`).

Périmètre demandé par l'auteur le 2026-12-23 et transmis par le coordinateur. Tests ciblés seulement, sous le chien de garde ; la validation finale par suite complète est décidée par le coordinateur.

- [ ] ⏳ 1.1 Cause dans le nom affiché d'un test graphique ignoré (design D1, D2), avec ses tests et `docs/architecture/test-resource-safety.md`. Validation : build de `CasaEngine.Tests` ; tests de `MissingDevice` ; périphérique indisponible (`SDL_VIDEODRIVER=dummy`) : la sortie par défaut de `dotnet test` montre la cause, pour un `GpuFact` et un `GpuTheory`, sans échec ; un filtre sans test graphique ne crée toujours aucune fenêtre (objets USER relevés).
- [ ] ⏳ 1.2 Test de garde de la file de messages (design D3), avec le document. Validation : le test passe ; contrôle négatif : pompe retirée (modification locale non commitée), il échoue, sous le chien de garde.
- [ ] ⏳ 1.3 Validation d'ensemble : groupe `UI.Backend` sous le chien de garde, build des deux solutions, `openspec validate --all`, contrôle des documents, commit de référence du document.

## Points ouverts

Aucun.
