# Plan agent IA — Gestes d'entité dans les cutscenes — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show e0893f1f8:docs/tasks/sequence-entity-gestures-tasks.md`.

- **Sujet** : gestes génériques d'une séquence d'action réutilisable (une attaque) : jouer un clip à squelette, tourner une entité vers une autre, l'approcher jusqu'à une distance, la décaler, la ramener à sa pose de départ, jouer un son à sa position. Suite de [sequence-roles-events-tasks.md](../sequence-roles-events-tasks.md) (ADR-0302).
- **Période** : 2026-12-11.
- **Branche** : `chantier/sequence-entity-gestures`, depuis `chantier/sequence-roles-events` à `c6e1ad2d4`, dix-huit commits (`64c071f59` à `e0893f1f8`) et la clôture.
- **Fusion** : en avance rapide dans `main` (de `4fc3be37`), avec la branche du plan précédent qu'elle contient, sur demande de l'auteur du 2026-12-11. Non poussée.
- **ADR produites** : [ADR-0303](../../decisions/0303-cutscenes-drive-entity-gestures.md), acceptée par l'auteur le 2026-12-11.
- **Documents** : [cutscene_commandes_sequentielles_async_coroutine.md](../../engine/cutscene_commandes_sequentielles_async_coroutine.md) (section « Entity gestures »), [cutscene-editor.md](../../editor/cutscene-editor.md) (section « Entity gestures »).

## Résultat

Neuf tâches ✅. Nouvelles actions `PlayClip`, `FaceEntity`, `MoveRelative`, `MoveBy`, `RestoreTransform`, et champ `entity` de `PlaySound`. Paramètres de lecture nommés : `Play(asset, roles, parameters)`. Compteur `SkinnedMeshComponent.AnimationPlayGeneration`, pour qu'un `PlayClip` en `wait: "end"` ne bloque jamais. Éditeur : document en lecture seule, fidélité, durées déclarées redimensionnables, barre de `PlayClip` à la durée du clip (`CutsceneClipDurations`), rôles suivis dans `toward`, paramètre manquant nommé par l'aperçu. Démo `CutsceneGesturesDemo`.

Vérification neuve **CONFIRMED** sur `ede19049b`. Avis A1 et A2 corrigés dans `0b60d1bf3`, avec une seconde vérification neuve CONFIRMED. Suite complète : 11 667 tests verts. Recette de l'auteur (démo et quatre contrôles dans l'éditeur) : « recette OK ».

## Décisions

- D1 à D5 : gestes génériques, ajouts seulement, unités secondes/mètres/degrés, valeur finale exacte, calcul dans le monde et pose locale rendue par `RestoreTransform`, une image de retard sur `Wait` (ADR-0303).
- P1 à P8 = (a) :
  - composant racine qui joue le clip ;
  - le clip continue quand la lecture est arrêtée ;
  - paramètres de lecture ;
  - rotation autour de l'axe vertical du monde, avant en −Z ;
  - pose relevée au `Play` pour chaque rôle ;
  - son à la position de départ ;
  - barre de clip à la durée du clip divisée par la vitesse ;
  - refus d'un geste sur un corps dynamique ou un `CharacterControllerComponent`.

## Restes à faire et points ouverts

- O6 : `SceneComponent.Orientation` additionne les quaternions du parent au lieu de les composer (défaut antérieur). Les gestes ne sont justes que pour une entité sans parent. À corriger dans un changement à part.
- A3 : une entité rattachée à une autre entité n'est pas trouvée par une cutscene (règle existante).
- Notes P4 : une vitesse NaN augmente le compteur à chaque affectation ; `PauseAnimation` l'augmente même si le clip est déjà en pause.
- Limites documentées :
  - `hold: false` se comporte comme `true` ;
  - la `speed` de `PlayClip` reste sur le composant ;
  - le son ne suit pas l'entité.
- Hors périmètre, à venir dans des plans ultérieurs :
  - lignes de timeline par rôle, barre de clip redimensionnée en vitesse, aperçu dans un monde de démonstration ;
  - effets attachés à un os, caméra de combat, `WaitSignal` ;
  - arbitrage entre deux lectures qui animent la même entité.
