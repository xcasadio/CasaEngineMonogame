# Plan agent IA — Flux d'écrans piloté par les données (E1) — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/data-driven-screen-flow-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-03.md).

- **Sujet** : un projet sans DLL ouvre un écran XAML, lie un bouton à une action et change de monde par ses seules données (commandes dans l'enveloppe `.uiscreen`, `FirstScreenName` consommé).
- **Période** : approuvé et terminé le 2026-10-31.
- **Branche** : `chantier/data-driven-screen-flow` (depuis `main` `92d8e847`).
- **Fusion** : fusionné dans `main` le 2026-10-31 à la demande de l'auteur, sans push (d'après le rapport de tri `docs-restructure-plan-triage.md`) ; le plan note la branche fusionnée à sa demande, sans push.
- **ADR produites** : [ADR-0078](../../decisions/0078-ui-screens-declare-commands-in-data.md) (amende ADR-0035 et ADR-0038).
- **Documents** : [data-driven-screens.md](../../engine/data-driven-screens.md).

## Résultat

Champs optionnels `ui_commands`, `is_modal`, `default_focus` dans `UIScreenAsset` (`UIScreenCommandData`), classe scellée `DataDrivenScreen` et `UIScreenActionContext` exécutant les actions `open_screen`, `close_screen`, `change_world`, `play_sound`, `quit`, `GameManager.OpenFirstScreen` pour `FirstScreenName`, descripteur `CommandName` dans `UIPropertyRegistry`, sample `Projects/SampleProject` sans DLL. Smoke sur le Launcher réel (souris, clavier, popup modal, changement de monde, Quit) ; quatre passages de vérification, le dernier CONFIRMED. Dernier total de tests noté : `CasaEngine.Tests` 4470/4470.

## Décisions

- D1 : ne rien inventer ; sans ADR (conduite de chantier). D2, D3 : zéro DLL et moteur générique, navigation et autres tranches reportées ; ADR-0078.
- P1 à P4 : champs de l'enveloppe, cinq actions, erreur au chargement, `FirstScreenName` une fois après le premier `WorldLoaded` ; ADR-0078.
- O1 à O4 (tranchés le 2026-10-31) : pas d'écran à l'entrée d'un autre monde, fondu final reporté à E4, éditeur sans ouverture du premier écran, clic hors sommet ignoré ; ADR-0078.
- O5, O6, O7 : manette et focus visuel en 🧪, pas d'analyse dédiée, ne pas créer les types de la PR 7 de `ui-integration.md` ; sans ADR (conduite de chantier).
- E1, E2, E6 : vérifications (ordre XAML insuffisant, `default_focus`), amendement d'ADR-0035 et ADR-0038, corrections de focus et de fermeture ; ADR-0078.
- E3 à E5 : noms exacts des API, détails d'exécution et de validation, défauts du smoke (modal remis devant, sample) ; sans ADR (architecture/format/API/backend).
- E7, E8 : clôture et méthode de test ; sans ADR (conduite de chantier).

## Restes à faire et points ouverts

- O5 : manette non testée ; visuel du focus visible seulement en mode navigation ; Entrée juste après le lancement exige d'activer la fenêtre.
- Non vérifiés : la scène de `DefaultWorld` (T0.1), la ligne `CommandName` de l'inspecteur dans l'éditeur lancé (T2.1), le son après fermeture d'un écran (non écouté, T2.3).
- Limite T1.1 : une entrée mal formée n'est pas réécrite par une sauvegarde de l'enveloppe.
- Avis laissés en l'état : focus tenu par une fenêtre enfant ou un menu contextuel de la fenêtre fermée non libéré ; `DefaultFocusElement` avant l'historique du focus avec un effet de sortie ; cas `IsTopmost` sans test propre ; deux écrans ouverts dans la même image.
- Constats : appel de `OpenFirstScreen` dans `UpdateWorld` prouvé par le smoke seulement ; gel sous un modal non testé ; `DataDrivenScreen` repoussé après `Hide` échoue tard (usage interdit documenté) ; `open_screen` refuse une enveloppe `.screen` ; `ScreenStack` retire une fenêtre sans prévenir MGUI (hors périmètre) ; message de commit du troisième correctif contenant une affirmation fausse ; avertissement `DockClose` antérieur au chantier.
- Limites acceptées : pas d'attente dans une liste d'actions, pas d'écran à l'entrée d'un monde, actions en JSON manuel sans panneau d'éditeur.
- Hors périmètre : E2 à E4, conditions, sauvegarde, intro, panneau d'actions ; tout contenu propre à un jeu dans le moteur.
