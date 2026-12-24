# Plan agent IA — Un pas bloqué sur le champ de cellules avance jusqu'au contact — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/field-move-to-contact-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-05.md).

- **Sujet** : sur le champ de cellules, un pas horizontal bloqué avance jusqu'au contact au lieu d'être rejeté en entier (part moteur de la tranche E19.a2 d'un projet consommateur).
- **Période** : 2026-09-29 (approuvé et exécuté), recette en jeu validée le 2026-10-01
- **Branche** : `chantier/field-move-to-contact` (depuis `main` `a550859f`)
- **Fusion** : mergé dans `main` par l'auteur le 2026-10-01, `74e97293` (source : rapport de tri) ; le plan lui-même ne cite pas de commit de fusion
- **ADR produites** : [ADR-0045](../../decisions/0045-a-blocked-field-step-advances-to-contact.md) (précise ADR-0006)
- **Documents** : [collision-2d-3d-architecture.md](../../engine/collision-2d-3d-architecture.md), [character-controller-features.md](../../engine/character-controller-features.md)

## Résultat

T0.1 `d51089f5`, T1.1 `62ac8431`, T1.2 `25f8385c`, toutes ✅. `AdvanceBlockedAxisToContact` dans `CharacterControllerComponent` fait une bisection sur la position de la racine (24 itérations, pré-test d'1 ULP, contrôle final) ; `ResolveFootprint` expose le décalage de la fixture ; docs XML de `CharacterControllerContactReport` reformulées. 20 tests ajoutés ou changés dans `CharacterControllerFieldAwareMoverTests`, `CasaEngine.Tests` 2375/2375, verifier frais CONFIRMED (P4 seulement). Cabine de la carte 390 validée en jeu par l'auteur.

## Décisions

- D1 à D4, P1, P3, P5 : avance jusqu'au contact sans marge, ordre des axes gardé sans glissement, sens de `H1Curtailed` / `H2Curtailed`, pas de drapeau « bloqué » côté moteur, bisection sur la racine, portée à tous les appelants, limites 1 ULP et 1e-3 px ; ADR-0045.
- P2, P4, E1, E2, E3 : ADR en anglais, branche, paragraphes de doc en français, borne de grille `BitIncrement(120)`, marin 12 corrigé côté DLL ; sans ADR (conduite de chantier).

## Restes à faire et points ouverts

- P4 de clôture non corrigés : garde finale d'`AdvanceBlockedAxisToContact` jamais active ; bisection supposant le blocage monotone (obstacle fin plus étroit que le pas, limite non écrite dans l'ADR-0045) ; reste de moins de 1e-3 px abandonné (P5).
- O2 : debug draw et sample de `AGENTS.md` non faits (correction d'un comportement existant), non tranché par un relecteur.
- Hors périmètre : glissement le long d'un mur (tranche E19.h du parent), `ICollisionField`, balayage rigide, `SkinWidth`, `StepHeight` ; tests et traces du projet consommateur re-mesurés dans E19.a2 du parent.
- Diagonale dans un coin encore différente de l'original jusqu'à E19.h.
- Archivage : seul reste noté après le merge.
