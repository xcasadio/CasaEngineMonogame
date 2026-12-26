# Plan agent IA — Conformité de `PsxSpu` aux captures SPU — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/psx-spu-capture-conformance-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-09.md).

- **Sujet** : remplacer par des comportements mesurés sur des captures SPU publiées (MIT) plusieurs lectures `AMBIGUOUS (psx-spx)` de `PsxSpu` : prédicteur ADPCM, shifts 13 à 15, départ à `KeyOn`, arrondi gaussien, décroissance ADSR, seuil de decay, première marche d'enveloppe.
- **Période** : 2026-11-01 (décisions, plan, vérification indépendante) au 2026-11-07 (recette et fusion).
- **Branche** : `chantier/psx-spu-capture-conformance` depuis `main`.
- **Fusion** : fusionnée dans `main` le 2026-11-07 (`main` à `d8f120aa`) ; selon le rapport de tri, avec le `main` distant (`chantier/main-integration`). Non précisé dans le plan : poussée.
- **ADR produites** : [ADR-0084](../../decisions/0084-the-software-spu-follows-published-captures.md) (amende ADR-0058 et ADR-0061).
- **Documents** : `psx-spu.md` (référence, écarts levés, limites ; supprimé avec la puce, ADR-0540 : `git show 9d3c4f92e:docs/engine/psx-spu.md`) ; `docs/tasks/audio-modern-tasks.md` (O19) mis à jour.

## Résultat

Les sept tâches (T0.1, T1.1 à T1.3, T2.1, T2.2, T3.1) sont ✅. `PsxSpu` et `PsxGaussianInterpolator` suivent les captures : 27 captures exactes sur 27, 39 tables ENVX sur 39 sans échec (0 contrôle sur 690), contre 17 tables au départ. `dotnet test` 4763/4763 en fin de chantier, deux `.sln` à 0 erreur. Effet audible : une voix au mot ADSR `1FC0000F` passe de 7FFFh à 3FFFh (-6 dB), acceptée par l'auteur à l'écoute d'`AudioDemo` le 2026-11-07. Vérification indépendante : aucun défaut ; `PsxSpuCaptureRulesTests.cs` ajouté.

## Décisions

- D1 à D3 : écarts corrigés dans le moteur, référence nugget (MIT) et psx-spx sans copie de code, interpolation cubique par défaut ; ADR-0084 (D3 : ADR-0062).
- D4 : moteur générique, aucun nom ni exemple tiré d'un jeu ; sans ADR.
- P1, P3 à P6 : pas de captures dans le moteur, historique du décodeur à zéro, shifts 13 à 15 étendus, sweeps inchangés, `flag_end_mute` et ENDX en limites ; ADR-0084.
- P2 : branche dédiée depuis `main` ; sans ADR.
- E1, E2, E6 : correctifs prouvés par captures, effet de -6 dB, réserves sur la référence ; ADR-0084.
- E3 : table des marques `AMBIGUOUS` levées ou conservées ; sans ADR.
- E4, E5, E7, E8 : règles d'exécution, validation globale, suites de la vérification indépendante, URL psx-spx corrigées ; sans ADR.

## Restes à faire et points ouverts

- Aucune tâche non ✅ ; O1 fermé.
- Limites acceptées : historique du décodeur à zéro à `KeyOn`, sweeps de volume arrondis vers zéro, `flag_end_mute` coupé 8 trames après la capture, moment d'ENDX non prouvé, marques `AMBIGUOUS` conservées hors captures (`PsxSpu.cs:298`, `:412`, `:458`, `:501`, `:652`, `PsxSpuInterpolation.cs:65`).
- Hors périmètre : réverbe, volume principal, entrées CD, IRQ, capture, sweeps de volume ; changement de l'interpolation par défaut, table de Gauss ou captures livrées ; pilote ou séquenceur.
