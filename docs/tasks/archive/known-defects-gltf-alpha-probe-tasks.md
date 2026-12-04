# [ARCHIVE] Plan agent IA — Deux défauts connus : alpha d'un matériau glTF opaque, sonde de réflexion qui échoue à chaque image — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/known-defects-gltf-alpha-probe-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-05.md).

- **Sujet** : un matériau glTF de mode alpha `OPAQUE` est importé opaque ; une sonde de réflexion référencée par identifiant d'asset n'alloue plus rien par image et un asset qui échoue n'est tenté et journalisé qu'une fois.
- **Période** : 2026-11-17
- **Branche** : `chantier/known-defects-gltf-alpha-probe` (depuis `chantier/pbr-ggx-back-facing` `8a3933b36`)
- **Fusion** : fusionné dans `main` par `e8d65a6fa` et poussé le 2026-11-17 (source : rapport de tri) ; le plan lui-même ne cite que l'ouverture O1, décision de l'auteur
- **ADR produites** : aucune (D4)
- **Documents** : [pbr-rendering.md](../../engine/pbr-rendering.md)

## Résultat

T0, T1, T2, T2b, T3 sont ✅. T1 : `ResolveImportedBaseColor` dans `EditorAssetImportService` (condition `StaticModelAlphaMode.Opaque`, utilisée par `CreateLitPbrMaterial` et `CreateLitDiffuseMaterial`), tests dans `EditorAssetImportMaterialTemplateTests`. T2 et T2b : `FailedIdsByManager`, `HasFailed`, `RememberFailure` dans `AcquiredAssetHandleCache` et `GeneratedAssetHandleCache`, `CreateGeneratedCubemapAssetId` sans allocation, `BuildCubemap` dans `PanoramaEnvironmentGenerator`, tests dans `ReflectionProbeFailedAssetTests`. Suite complète 6406 lancés, 6398 verts, seuls les 8 échecs GPU connus ; vérification indépendante CONFIRMED après correction de trois constats ; `pbrdemo.sh` inchangé (`54e406a1dde8c171`).

## Décisions

- D1 à D3b, E2, E3, E4 : correction d'alpha à l'import (pas au rendu) pour les deux gabarits, échec de sonde retenu par gestionnaire d'assets, identifiant du cube sans allocation, panorama absent du catalogue non retenu ; sans ADR (architecture/format/API/backend), jugé sans ADR par D4.
- D4, E1, E5 à E8 : pas d'ADR, branche empilée, doc corrigée, tests rouges d'abord, 8 échecs GPU tolérés, clôture ; sans ADR (conduite de chantier).

## Restes à faire et points ouverts

- O2 : commentaire XML de `GeneratedAssetHandleCache.cs` (lignes 18 à 20) encore faux sur la reprise d'un échec retenu, à corriger au prochain changement du fichier.
- O3 : aucune scène réelle avec une sonde référencée par identifiant d'asset lancée, preuve par tests unitaires seulement.
- O1 : remontée dans `main` et push, faits selon le rapport de tri (`e8d65a6fa`).
- Remarque sans changement : `EnvironmentResolver.Resolve` appelle `GetOrCreateCubemap` et `IsLinearPanorama` à chaque échec du cache d'environnement de la vue.
